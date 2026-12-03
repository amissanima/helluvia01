using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.Graphics.CameraModifiers;
using Terraria.ModLoader;
using Terraria.Utilities;
using helluvia01.Content.Items;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Projectiles;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Particles
{
    public static class ShotEffects
    
    {
        // Перегрузка для локального выстрела и сетевых пакетов (берет профиль из оружия в руках)
        public static void OnShot(Player player, Vector2 muzzle, Vector2 direction)
        {
            if (player.HeldItem?.ModItem is ICustomFireWeapon weapon)
                OnShot(player, weapon.FireProfile, muzzle, direction);
        }

        public static void OnShot(Player player, WeaponFireProfile profile, Vector2 muzzle, Vector2 direction)
        {
            if (Main.dedServ || profile == null)
                return;

            Vector2? ejectPos = profile.EjectionOffset.HasValue
                ? profile.GetWorldPoint(player, direction, profile.EjectionOffset.Value)
                : null;

            if (profile.FireSound.HasValue)
                SoundEngine.PlaySound(profile.FireSound.Value, muzzle);

            player.GetModPlayer<RecoilPlayer>().Start(direction);
            ModContent.GetInstance<ShotVisualSystem>().EmitShot(player, profile, muzzle, direction, ejectPos);

            if (player.whoAmI == Main.myPlayer && profile.ScreenShakeStrength > 0f)
            {
                Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                    muzzle,
                    -direction,
                    profile.ScreenShakeStrength,
                    profile.ScreenShakeSpeed,
                    profile.ScreenShakeFrames,
                    uniqueIdentity: profile.Identity
                ));
            }
        }

        public static void OnReady(Player player, WeaponFireProfile profile = null)
        {
            if (Main.dedServ || player.whoAmI != Main.myPlayer)
                return;

            // Если профиль не передан явно (например, из сетевого пакета), берем из текущего оружия в руках
            profile ??= (player.HeldItem?.ModItem as ICustomFireWeapon)?.FireProfile;

            if (profile?.ReadySound != null)
                SoundEngine.PlaySound(profile.ReadySound.Value);
        }
    }

   [Autoload(Side = ModSide.Client)]
    public sealed class ShotVisualSystem : ModSystem

    {
        private class Particle
        {
            public Vector2 Center, Velocity;
            public float Angle, Spin, Gravity;
            public int Age, Life;
            public bool IsAdditive;

            public Action<Particle> UpdateBehavior;
            public Action<Particle, SpriteBatch, Vector2, float> DrawBehavior;
        }

        private const int ParticleLimit = 480;
        private readonly List<Particle> particles = new(ParticleLimit);
        private readonly UnifiedRandom random = new(Environment.TickCount);
        private readonly TrailPass trails = new();
        private static float mangaAlpha;
        private static float mangaPulse;

        public override void Load()
        {
            On_Main.DrawPlayers_AfterProjectiles += DrawParticlesAfterPlayers;
        }

        public override void Unload()
        {
            On_Main.DrawPlayers_AfterProjectiles -= DrawParticlesAfterPlayers;
            Main.QueueMainThreadAction(() =>
            {
                trails.Dispose();
                InkCrushBlend.Dispose();
            });
        }

        public override void OnWorldUnload() => particles.Clear();

        private static readonly BlendState InkCrushBlend = new()
        {
            ColorSourceBlend = Blend.SourceAlpha,
            ColorDestinationBlend = Blend.One,
            ColorBlendFunction = BlendFunction.ReverseSubtract,
            AlphaSourceBlend = Blend.Zero,
            AlphaDestinationBlend = Blend.One,
            AlphaBlendFunction = BlendFunction.Add
        };

        private void DrawParticlesAfterPlayers(On_Main.orig_DrawPlayers_AfterProjectiles orig, Main self)
        {
            UpdateAndDrawMangaWorldPass();

            // Далее Terraria рисует игрока, Regulators, клонов и частицы поверх манга-фона в полном цвете
            orig(self);

            DrawParticles();
        }

        private void UpdateAndDrawMangaWorldPass()
        {
            Player local = Main.LocalPlayer;
            bool overchargedActive = local is { active: true }
                && local.TryGetModPlayer(out DeadeyePlayer dp)
                && dp.IsOvercharged
                && (dp.IsFiring || dp.IsAiming);

            float targetAlpha = overchargedActive ? 1f : 0f;
            mangaAlpha = MathHelper.Lerp(mangaAlpha, targetAlpha, overchargedActive ? 0.32f : 0.14f);
            mangaPulse *= 0.86f;

            if (mangaAlpha <= 0.01f)
                return;

            float a = mangaAlpha;
            Texture2D pixel = TextureAssets.MagicPixel.Value;
            Rectangle fullScreen = new(0, 0, Main.screenWidth, Main.screenHeight);
            SpriteBatch batch = Main.spriteBatch;

            using var bindings = new WorldDrawBindings(Main.instance.GraphicsDevice, saveBuffers: true);

            // 1. Обесцвечивание мира (уводим цвета в нейтральную серую базу)
            batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
                DepthStencilState.None, RasterizerState.CullNone);
            batch.Draw(pixel, fullScreen, new Color(128, 128, 128) * (0.64f * a));
            batch.End();

            // 2. Провал теней в глубокую чёрную тушь (ReverseSubtract)
            batch.Begin(SpriteSortMode.Deferred, InkCrushBlend, SamplerState.PointClamp,
                DepthStencilState.None, RasterizerState.CullNone);
            batch.Draw(pixel, fullScreen, new Color(86, 86, 86) * a);
            batch.End();

            // 3. Высветление бликов до белой манга-бумаги + линии фокуса (Additive)
            batch.Begin(SpriteSortMode.Deferred, BlendState.Additive, SamplerState.LinearClamp,
                DepthStencilState.None, RasterizerState.CullNone);

            batch.Draw(pixel, fullScreen, new Color(145, 145, 145) * (a + mangaPulse * 0.25f));

            // Радиальные манга-линии фокуса (Speedlines) от краёв экрана к игроку
            Vector2 focusScreen = local.Center - Main.screenPosition;
            float maxDist = MathF.Sqrt(Main.screenWidth * Main.screenWidth + Main.screenHeight * Main.screenHeight);
            int lineCount = 56;
            uint seed = (uint)(Main.GameUpdateCount / 2);

            for (int i = 0; i < lineCount; i++)
            {
                seed = seed * 1664525u + 1013904223u;
                float angle = (MathHelper.TwoPi * i / lineCount) + ((seed & 0xFF) / 255f - 0.5f) * 0.06f;
                float innerRadius = MathHelper.Lerp(210f, 360f, ((seed >> 8) & 0xFF) / 255f) - mangaPulse * 45f;
                float thickness = MathHelper.Lerp(1.2f, 3.4f, ((seed >> 16) & 0xFF) / 255f);

                Vector2 dir = angle.ToRotationVector2();
                Vector2 start = focusScreen + dir * innerRadius;
                Vector2 end = focusScreen + dir * maxDist;
                DrawAdditiveLine(batch, pixel, start, end, thickness, Color.White * (0.28f * a));
            }

            batch.End();

            // 4. Растровый манга-скринтон (полутоновые точки по краям кадра)
            batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
                DepthStencilState.None, RasterizerState.CullNone);

            const int step = 12;
            Vector2 screenCenter = new(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);
            float maxR = screenCenter.Length();

            for (int y = 0; y < Main.screenHeight; y += step)
            {
                int rowShift = ((y / step) % 2) * (step / 2);
                for (int x = rowShift; x < Main.screenWidth; x += step)
                {
                    float edgeFactor = Vector2.Distance(new Vector2(x, y), screenCenter) / maxR;
                    if (edgeFactor < 0.48f)
                        continue;

                    float dotAlpha = Math.Clamp((edgeFactor - 0.48f) * 1.4f, 0f, 0.55f) * a;
                    batch.Draw(pixel, new Rectangle(x, y, 2, 2), Color.Black * dotAlpha);
                }
            }

            batch.End();
        }

        internal static void TriggerMangaShotPulse() => mangaPulse = 1f;

        public override void PostDrawTiles()
        {
            trails.Draw();
        }

        private void DrawParticles()
        {
            if (particles.Count == 0)
                return;

            using var bindings = new WorldDrawBindings(Main.instance.GraphicsDevice, saveBuffers: true);
            SpriteBatch batch = Main.spriteBatch;
            bool hasAdditive = false;

            // 1. Обычный проход (гильзы, дым)
            batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, DepthStencilState.None,
                RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);
            try
            {
                foreach (Particle p in particles)
                {
                    if (p.IsAdditive)
                    {
                        hasAdditive = true;
                        continue;
                    }

                    Vector2 screenPos = p.Center - Main.screenPosition;
                    float progress = (float)p.Age / p.Life;
                    p.DrawBehavior?.Invoke(p, batch, screenPos, progress);
                }
            }
            finally
            {
                batch.End();
            }

            // 2. Световой проход Additive (вспышки выстрелов, анаморфные блики, ударные волны, искры)
            if (!hasAdditive)
                return;

            batch.Begin(SpriteSortMode.Deferred, BlendState.Additive, SamplerState.LinearClamp, DepthStencilState.None,
                RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);
            try
            {
                foreach (Particle p in particles)
                {
                    if (!p.IsAdditive)
                        continue;

                    Vector2 screenPos = p.Center - Main.screenPosition;
                    float progress = (float)p.Age / p.Life;
                    p.DrawBehavior?.Invoke(p, batch, screenPos, progress);
                }
            }
            finally
            {
                batch.End();
            }
        }

        internal void EmitShot(Player player, WeaponFireProfile profile, Vector2 muzzle, Vector2 aim, Vector2? shellPos)
        {
            if (profile.FlashTexture is { IsLoaded: true })
            {
                Vector2 normal = new(-aim.Y, aim.X);
                float baseAngle = aim.ToRotation();

                for (int i = 0; i < profile.FlashCount; i++)
                {
                    float yShift = profile.FlashSpreadY > 0f
                        ? random.NextFloat(-profile.FlashSpreadY, profile.FlashSpreadY)
                        : 0f;

                    Vector2 flashPos = muzzle + normal * yShift;
                    SpawnFlash(flashPos, baseAngle, profile.FlashTexture.Value, profile.FlashLightColor, profile.FlashScale, profile);
                }

                SpawnMuzzleShockAndFlare(muzzle, baseAngle, profile.FlashLightColor, profile.FlashScale, profile);
            }

            if (profile.ShellTexture is { IsLoaded: true } && shellPos.HasValue)
            {
                float side = aim.X < 0 ? -1f : 1f;
                Vector2 eject = new(-side * random.NextFloat(1.5f, 3f), -player.gravDir * random.NextFloat(2.8f, 4.2f));
                SpawnShell(shellPos.Value, eject + player.velocity * 0.25f, aim.ToRotation(), side * 0.25f, player.gravDir, profile.ShellTexture.Value, profile.ShellScale);
            }

            if (profile.SmokeTexture is { IsLoaded: true })
            {
                Vector2 smokeOrigin = muzzle + aim * profile.SmokeForwardOffset;
                int minLife = Math.Max(1, profile.SmokeLifeMin);
                int maxLife = Math.Max(minLife + 1, profile.SmokeLifeMax);

                for (int i = 0; i < profile.SmokeCount; i++)
                {
                    Vector2 drift = aim.RotatedBy(random.NextFloat(-0.30f, 0.30f)) * random.NextFloat(0.5f, 2.6f);
                    SpawnSmoke(
                        smokeOrigin + drift * (i + 1),
                        drift,
                        random.Next(minLife, maxLife),
                        player.gravDir,
                        profile.SmokeTexture.Value,
                        profile.SmokeScale
                    );
                }
            }
        }

        internal void EmitImpact(Projectile pellet, WeaponFireProfile? profile = null, Color? overrideColor = null)
        {
            Vector2 travelDir = (pellet.velocity.LengthSquared() > 0.01f ? pellet.velocity : pellet.oldVelocity)
                .SafeNormalize(Vector2.UnitX);

            EmitBackExitSparks(pellet.Center, travelDir, profile, overrideColor);
        }

        internal void EmitBackExitSparks(Vector2 hitPos, Vector2 travelDir, WeaponFireProfile? profile = null, Color? overrideColor = null)
        {
            if (Main.dedServ)
                return;

            if (profile is { EnableImpactSparks: false })
                return;

            Color color = overrideColor ?? profile?.ImpactSparkColor ?? new Color(255, 200, 70);
            int count = Math.Max(0, profile?.ImpactSparkCount ?? 9);
            float exitOffset = profile?.ImpactExitOffset ?? 14f;
            float spread = Math.Max(0f, profile?.ImpactSparkSpread ?? 0.38f);
            float speedMin = profile?.ImpactSparkSpeedMin ?? 9.5f;
            float speedMax = Math.Max(speedMin, profile?.ImpactSparkSpeedMax ?? 21f);
            int lifeMin = Math.Max(1, profile?.ImpactSparkLifeMin ?? 9);
            int lifeMax = Math.Max(lifeMin + 1, profile?.ImpactSparkLifeMax ?? 15);

            Vector2 forward = travelDir.SafeNormalize(Vector2.UnitX);
            Vector2 exitPos = hitPos + forward * exitOffset;

            SpawnExitFlash(exitPos, forward.ToRotation(), color, profile);

            for (int i = 0; i < count; i++)
            {
                float angleOffset = random.NextFloat(-spread, spread);
                float speed = random.NextFloat(speedMin, speedMax);
                Vector2 velocity = forward.RotatedBy(angleOffset) * speed;
                SpawnSpark(exitPos + random.NextVector2Circular(3f, 3f), velocity, random.Next(lifeMin, lifeMax), color, profile);
            }
        }

        private void SpawnExitFlash(Vector2 pos, float angle, Color color, WeaponFireProfile? profile = null)
        {
            float flashLen = profile?.ImpactExitFlashLength ?? 45f;
            float flashThick = profile?.ImpactExitFlashThickness ?? 4.2f;
            float crossLen = profile?.ImpactExitFlashCrossLength ?? 11f;

            if (flashLen <= 0f && crossLen <= 0f)
                return;

            AddParticle(new Particle
            {
                Center = pos,
                Angle = angle,
                Life = 4,
                IsAdditive = true,
                DrawBehavior = (p, batch, screenPos, t) =>
                {
                    float fade = 1f - t;
                    Texture2D pixel = TextureAssets.MagicPixel.Value;
                    Vector2 dir = p.Angle.ToRotationVector2();
                    Vector2 norm = new(-dir.Y, dir.X);

                    if (flashLen > 0f)
                    {
                        float currentLen = flashLen * (0.65f + 0.55f * t);
                        DrawAdditiveLine(batch, pixel, screenPos - dir * 8f, screenPos + dir * currentLen,
                            flashThick * fade, AdditiveTint(color, fade * 1.35f));
                        DrawAdditiveLine(batch, pixel, screenPos - dir * 4f, screenPos + dir * (currentLen * 0.72f),
                            flashThick * 0.45f * fade, AdditiveTint(Color.White, fade * 1.45f));
                    }

                    if (crossLen > 0f)
                    {
                        DrawAdditiveLine(batch, pixel, screenPos - norm * crossLen, screenPos + norm * crossLen,
                            flashThick * 0.58f * fade, AdditiveTint(Color.White, fade * 1.15f));
                    }
                }
            });
        }

        internal void EmitMuzzleFlash(Vector2 pos, float angle, Texture2D texture, Vector3 lightColor,
            float scale = 1f, bool includeShockAndFlare = true, WeaponFireProfile profile = null)
        {
            if (Main.dedServ || texture == null)
                return;

            SpawnFlash(pos, angle, texture, lightColor, scale, profile);

            if (includeShockAndFlare)
                SpawnMuzzleShockAndFlare(pos, angle, lightColor, scale, profile);
        }

        private static Color AdditiveTint(Color color, float intensity)
        {
            float k = Math.Clamp(intensity, 0f, 1.5f);
            return new Color(
                (byte)Math.Min(255, color.R * k),
                (byte)Math.Min(255, color.G * k),
                (byte)Math.Min(255, color.B * k),
                255
            );
        }
        private void SpawnFlash(Vector2 pos, float angle, Texture2D texture, Vector3 lightColor,
            float scale = 1f, WeaponFireProfile profile = null)
        {
            SpriteEffects flip = random.NextBool() ? SpriteEffects.None : SpriteEffects.FlipVertically;
            float angleJitter = random.NextFloat(-0.05f, 0.05f);
            float scaleJitter = random.NextFloat(0.95f, 1.18f);

            float baseStretchX = profile?.FlashStretchX ?? 2.55f;
            float baseStretchY = profile?.FlashStretchY ?? 0.95f;
            float coreScale = profile?.FlashCoreScale ?? 0.80f;
            float intensity = profile?.FlashIntensity ?? 1.35f;
            int life = Math.Max(1, profile?.FlashLifeTicks ?? 7);

            float maxComp = Math.Max(0.01f, Math.Max(lightColor.X, Math.Max(lightColor.Y, lightColor.Z)));
            Color midTint = new(lightColor / maxComp);
            Color hotCore = Color.Lerp(Color.White, midTint, 0.2f);
            Color tailTint = new Color((byte)(midTint.R * 0.9f), (byte)(midTint.G * 0.28f), (byte)(midTint.B * 0.18f));

            Vector2 origin = new(0f, texture.Height * 0.5f);

            AddParticle(new Particle
            {
                Center = pos,
                Angle = angle + angleJitter,
                Life = life,
                IsAdditive = true,
                UpdateBehavior = p =>
                    Lighting.AddLight(p.Center, lightColor * (intensity * 1.15f) * (1f - (float)p.Age / p.Life)),
                DrawBehavior = (p, batch, screenPos, t) =>
                {
                    float fade = MathF.Pow(1f - t, 1.15f);

                    float ease = 1f - MathF.Pow(1f - t, 2.2f);
                    float stretchX = MathHelper.Lerp(baseStretchX, baseStretchX * 0.42f, ease) * scale * scaleJitter;
                    float stretchY = MathHelper.Lerp(baseStretchY, baseStretchY * 1.72f, ease) * scale * scaleJitter;
                    Vector2 vecScale = new(stretchX, stretchY);

                    Color mainCol = t < 0.35f
                        ? Color.Lerp(hotCore, midTint, t / 0.35f)
                        : Color.Lerp(midTint, tailTint, (t - 0.35f) / 0.65f);

                    batch.Draw(texture, screenPos, null, AdditiveTint(mainCol, fade * (intensity * 0.85f)), p.Angle,
                        origin, vecScale * 1.18f, flip, 0f);

                    batch.Draw(texture, screenPos, null, AdditiveTint(mainCol, fade * intensity), p.Angle,
                        origin, vecScale, flip, 0f);

                    if (t < 0.6f && coreScale > 0f)
                    {
                        float coreAlpha = 1f - t / 0.6f;
                        batch.Draw(texture, screenPos, null, AdditiveTint(Color.White, coreAlpha * (intensity * 1.05f)), p.Angle,
                            origin, vecScale * new Vector2(coreScale, coreScale * 0.9f), flip, 0f);
                    }
                }
            });
        }
        private void SpawnMuzzleShockAndFlare(Vector2 pos, float angle, Vector3 lightColor,
            float scale, WeaponFireProfile profile = null)
        {
            bool enableFlare = profile?.EnableMuzzleFlare ?? true;
            bool enableShock = profile?.EnableMuzzleShockwave ?? true;
            if (!enableFlare && !enableShock)
                return;

            float crossLenBase = profile?.FlareCrossLength ?? 52f;
            float forwardLenBase = profile?.FlareForwardLength ?? 68f;
            float flareThickBase = profile?.FlareThickness ?? 5.5f;

            float startRadius = profile?.ShockwaveStartRadius ?? 14f;
            float expandRadius = profile?.ShockwaveExpandRadius ?? 38f;
            float aspectX = profile?.ShockwaveAspectX ?? 0.38f;
            float travelDist = profile?.ShockwaveTravelDistance ?? 30f;
            float shockThickBase = profile?.ShockwaveThickness ?? 3.6f;
            int life = Math.Max(1, profile?.ShockwaveLifeTicks ?? 8);

            float maxComp = Math.Max(0.01f, Math.Max(lightColor.X, Math.Max(lightColor.Y, lightColor.Z)));
            Color tint = new(lightColor / maxComp);

            AddParticle(new Particle
            {
                Center = pos,
                Angle = angle,
                Life = life,
                IsAdditive = true,
                DrawBehavior = (p, batch, screenPos, t) =>
                {
                    Texture2D pixel = TextureAssets.MagicPixel.Value;
                    Vector2 forward = p.Angle.ToRotationVector2();
                    Vector2 normal = new(-forward.Y, forward.X);
                    float sizeMult = Math.Max(0.65f, scale);

                    if (enableFlare && t < 0.5f)
                    {
                        float flareAlpha = 1f - t / 0.5f;
                        float crossHalfLen = (crossLenBase + crossLenBase * 0.5f * flareAlpha) * sizeMult;
                        float forwardLen = (forwardLenBase + forwardLenBase * 0.5f * flareAlpha) * sizeMult;
                        float thick = flareThickBase * flareAlpha;

                        DrawAdditiveLine(batch, pixel, screenPos - normal * crossHalfLen, screenPos + normal * crossHalfLen,
                            thick, AdditiveTint(tint, flareAlpha * 1.1f));
                        DrawAdditiveLine(batch, pixel, screenPos - normal * (crossHalfLen * 0.65f), screenPos + normal * (crossHalfLen * 0.65f),
                            thick * 0.45f, AdditiveTint(Color.White, flareAlpha * 1.3f));

                        DrawAdditiveLine(batch, pixel, screenPos, screenPos + forward * forwardLen,
                            thick * 1.15f, AdditiveTint(tint, flareAlpha * 1.1f));
                        DrawAdditiveLine(batch, pixel, screenPos, screenPos + forward * (forwardLen * 0.75f),
                            thick * 0.5f, AdditiveTint(Color.White, flareAlpha * 1.35f));
                    }

                    if (enableShock)
                    {
                        float ringProgress = 1f - MathF.Pow(1f - t, 2.2f);
                        float ringAlpha = (1f - t) * 1.15f;
                        Vector2 ringCenter = screenPos + forward * (10f + ringProgress * travelDist * scale);
                        float radiusY = (startRadius + ringProgress * expandRadius) * sizeMult;
                        float radiusX = radiusY * aspectX;
                        float lineThick = shockThickBase * (1f - t * 0.45f);

                        const int segs = 28;
                        Vector2 prev = Vector2.Zero;
                        for (int s = 0; s <= segs; s++)
                        {
                            float a = MathHelper.TwoPi * s / segs;
                            Vector2 local = new(MathF.Cos(a) * radiusX, MathF.Sin(a) * radiusY);
                            Vector2 pt = ringCenter + forward * local.X + normal * local.Y;
                            if (s > 0)
                            {
                                DrawAdditiveLine(batch, pixel, prev, pt, lineThick, AdditiveTint(tint, ringAlpha));
                                DrawAdditiveLine(batch, pixel, prev, pt, lineThick * 0.4f, AdditiveTint(Color.White, ringAlpha * 0.85f));
                            }
                            prev = pt;
                        }
                    }
                }
            });
        }

        private static void DrawAdditiveLine(SpriteBatch sb, Texture2D pixel, Vector2 start, Vector2 end, float thickness, Color color)
        {
            Vector2 diff = end - start;
            float len = diff.Length();
            if (len < 0.5f)
                return;

            sb.Draw(pixel, start, new Rectangle(0, 0, 1, 1), color,
                diff.ToRotation(), new Vector2(0f, 0.5f), new Vector2(len, thickness),
                SpriteEffects.None, 0f);
        }

        private void SpawnShell(Vector2 pos, Vector2 vel, float angle, float spin, float grav, Texture2D texture, float scale = 0.85f)
        {
            AddParticle(new Particle
            {
                Center = pos,
                Velocity = vel,
                Angle = angle,
                Spin = spin,
                Gravity = grav,
                Life = 80,
                UpdateBehavior = p =>
                {
                    p.Velocity.Y += 0.26f * p.Gravity;
                    Vector2 step = Collision.TileCollision(p.Center - new Vector2(2f), p.Velocity, 4, 4, gravDir: (int)p.Gravity);
                    p.Center += step;
                    if (step.X != p.Velocity.X) p.Velocity.X *= -0.4f;
                    if (step.Y != p.Velocity.Y)
                    {
                        p.Velocity.Y = Math.Abs(p.Velocity.Y) > 0.9f ? -0.35f * p.Velocity.Y : 0f;
                        p.Velocity.X *= 0.70f;
                        p.Spin *= 0.64f;
                    }
                },
                DrawBehavior = (p, batch, screenPos, t) =>
                {
                    float fade = 1f - t;
                    Color light = Lighting.GetColor(p.Center.ToTileCoordinates());
                    batch.Draw(texture, screenPos, null, light * Math.Min(1f, fade * 5f), p.Angle,
                        texture.Size() * 0.5f, scale, SpriteEffects.None, 0f);
                }
            });
        }

        private void SpawnSmoke(Vector2 pos, Vector2 vel, int life, float grav, Texture2D texture, float scale = 0.22f)
        {
            AddParticle(new Particle
            {
                Center = pos,
                Velocity = vel,
                Angle = random.NextFloat(MathHelper.TwoPi),
                Spin = random.NextFloat(-0.07f, 0.07f),
                Gravity = grav,
                Life = life,
                UpdateBehavior = p =>
                {
                    p.Velocity *= 0.92f;
                    p.Velocity.Y -= 0.048f * p.Gravity;
                    p.Center += p.Velocity;
                },
                DrawBehavior = (p, batch, screenPos, t) =>
                {
                    float fade = 1f - t;
                    batch.Draw(texture, screenPos, null, new Color(160, 147, 148) * (0.49f * fade),
                        p.Angle, texture.Size() * 0.5f, scale * (1f + 1.9f * t), SpriteEffects.None, 0f);
                }
            });
        }

        private void SpawnSpark(Vector2 pos, Vector2 vel, int life, Color color, WeaponFireProfile? profile = null)
        {
            float drag = profile?.ImpactSparkDrag ?? 0.91f;
            float gravity = profile?.ImpactSparkGravity ?? 0.10f;
            float baseLen = profile?.ImpactSparkBaseLength ?? 8f;
            float velScale = profile?.ImpactSparkVelocityLengthScale ?? 2.55f;
            float baseThick = profile?.ImpactSparkThickness ?? 3.2f;
            float coreScale = profile?.ImpactSparkCoreScale ?? 0.82f;
            float glowScale = profile?.ImpactSparkGlowScale ?? 2.1f;

            AddParticle(new Particle
            {
                Center = pos,
                Velocity = vel,
                Angle = vel.ToRotation(),
                Life = life,
                IsAdditive = true,
                UpdateBehavior = p =>
                {
                    p.Velocity *= drag;
                    p.Velocity.Y += gravity;
                    p.Center += p.Velocity;
                    p.Angle = p.Velocity.ToRotation();
                },
                DrawBehavior = (p, batch, screenPos, t) =>
                {
                    float fade = MathF.Pow(1f - t, 0.85f);
                    Texture2D pixel = TextureAssets.MagicPixel.Value;
                    float len = baseLen + p.Velocity.Length() * velScale;
                    float thick = baseThick * fade;
                    Vector2 origin = new(1f, 0.5f);

                    if (glowScale > 0f)
                    {
                        batch.Draw(pixel, screenPos, new Rectangle(0, 0, 1, 1),
                            AdditiveTint(color, fade * 0.65f), p.Angle, origin,
                            new Vector2(len * 1.15f, thick * glowScale), SpriteEffects.None, 0f);
                    }

                    batch.Draw(pixel, screenPos, new Rectangle(0, 0, 1, 1),
                        AdditiveTint(color, fade * 1.45f), p.Angle, origin,
                        new Vector2(len, thick), SpriteEffects.None, 0f);

                    if (coreScale > 0f)
                    {
                        batch.Draw(pixel, screenPos, new Rectangle(0, 0, 1, 1),
                            AdditiveTint(Color.White, fade * 1.5f), p.Angle, origin,
                            new Vector2(len * coreScale, thick * 0.62f), SpriteEffects.None, 0f);
                    }
                }
            });
        }

        private void AddParticle(Particle p)
        {
            if (particles.Count < ParticleLimit)
                particles.Add(p);
        }

        public override void PostUpdateDusts()
        {
            for (int i = particles.Count - 1; i >= 0; i--)
            {
                Particle p = particles[i];
                if (++p.Age >= p.Life)
                {
                    particles.RemoveAt(i);
                    continue;
                }

                p.UpdateBehavior?.Invoke(p);
                p.Angle += p.Spin;
            }
        }
    }
    internal sealed class TrailPass : IDisposable
    {
        private const int TriangleVertices = 3;
        private const int QuadVertices = 6;
        private const int BatchQuads = 512;
        private readonly VertexPositionColorTexture[] vertices = new VertexPositionColorTexture[BatchQuads * QuadVertices];
        private Vector2[] points = new Vector2[64];
        private float[] distances = new float[64];
        private BasicEffect effect;

        public void Dispose() => effect?.Dispose();

        public void Draw()
        {
            GraphicsDevice device = Main.instance.GraphicsDevice;
            int count = 0;
            bool began = false;
            WorldDrawBindings saved = default;

            Texture2D currentTexture = null;
            BlendState currentBlend = null;

            try
            {
                foreach (Projectile proj in Main.ActiveProjectiles)
                {
                    if (proj.ModProjectile is not ITrailProjectile trailProj)
                        continue;

                    TrailSettings settings = trailProj.TrailSettings;
                    if (!(settings.MaxLength > 0f))
                        continue;

                    ReadOnlyMemory<Vector2>? custom = trailProj.TrailPoints;
                    if (custom.HasValue && custom.Value.Length < 2)
                        continue;
                    Vector2 head = custom.HasValue ? custom.Value.Span[0] : proj.Center;
                    Vector2 offset = head - Main.Camera.Center;
                    if (Math.Abs(offset.X) > Main.screenWidth + settings.MaxLength ||
                        Math.Abs(offset.Y) > Main.screenHeight + settings.MaxLength)
                        continue;

                    var asset = settings.Texture ?? (settings.TexturePath == null ? null : EffectDrawing.Texture(settings.TexturePath));
                    if (asset == null || !asset.IsLoaded)
                        continue;
                    ReadOnlySpan<Vector2> history = custom.HasValue ? custom.Value.Span.Slice(1) : proj.oldPos;
                    int size = BuildPath(head, history, custom.HasValue ? Vector2.Zero : proj.Size * .5f,
                        settings.MaxLength, projectileHistory: !custom.HasValue);
                    if (size < 2) continue;

                    if (!began)
                    {
                        saved = new WorldDrawBindings(device, saveBuffers: false);
                        began = true;
                        effect ??= new BasicEffect(device) { TextureEnabled = true, VertexColorEnabled = true };
                        Viewport view = device.Viewport;
                        effect.World = Main.GameViewMatrix.TransformationMatrix;
                        effect.Projection = Matrix.CreateOrthographicOffCenter(0, view.Width, view.Height, 0, 0, 1);
                        device.DepthStencilState = DepthStencilState.None;
                        device.RasterizerState = RasterizerState.CullNone;
                        device.SamplerStates[0] = SamplerState.LinearClamp;
                    }

                    Texture2D tex = asset.Value;
                    BlendState blend = settings.EffectiveBlendState;

                    if (currentTexture != tex || currentBlend != blend)
                    {
                        Flush(device, ref count);
                        currentTexture = tex;
                        currentBlend = blend;

                        // Premultiplied emission uses One/One via AlphaBlend with zero vertex alpha.
                        device.BlendState = currentBlend == BlendState.Additive ? BlendState.AlphaBlend : currentBlend;
                        effect.Texture = currentTexture;
                        effect.CurrentTechnique.Passes[0].Apply();
                    }

                    AppendRibbon(device, size, settings, ref count);
                }
                Flush(device, ref count);
            }
            finally
            {
                if (began)
                    saved.Dispose();
            }
        }

        private int BuildPath(Vector2 head, ReadOnlySpan<Vector2> history, Vector2 offset, float maxLength, bool projectileHistory)
        {
            if (!float.IsFinite(head.X) || !float.IsFinite(head.Y)) return 0;
            if (points.Length <= history.Length)
            {
                int capacity = Math.Max(points.Length * 2, history.Length + 1);
                points = new Vector2[capacity];
                distances = new float[capacity];
            }
            points[0] = head;
            distances[0] = 0f;
            int size = 1;

            foreach (Vector2 sample in history)
            {
                if (projectileHistory && sample == Vector2.Zero)
                    break;

                int last = size - 1;
                Vector2 delta = sample + offset - points[last];
                float length = delta.Length();
                if (length < .015f)
                    continue;
                if (!float.IsFinite(length) || (projectileHistory && length > maxLength))
                    break;

                float step = Math.Min(length, maxLength - distances[last]);
                points[size] = points[last] + delta * (step / length);
                distances[size++] = distances[last] + step;
                if (step < length || distances[size - 1] >= maxLength)
                    break;
            }
            return size;
        }

        private void AppendRibbon(GraphicsDevice device, int size, in TrailSettings settings, ref int count)
        {
            VertexPositionColorTexture prevL = default, prevR = default;
            Vector2 incoming = (points[1] - points[0]).SafeNormalize(Vector2.UnitX);
            for (int i = 0; i < size; i++)
            {
                Vector2 outgoing = i + 1 < size ? (points[i + 1] - points[i]).SafeNormalize(incoming) : incoming;
                // Bisect unit segment directions so an uneven sampling rate does not tilt the join.
                Vector2 tangent = (incoming + outgoing).SafeNormalize(outgoing);
                float joinScale = 1f / Math.Max(.5f, Vector2.Dot(tangent, outgoing));
                incoming = outgoing;

                float u = distances[i] / distances[size - 1];
                float remaining = 1f - u;
                float radius = settings.RadiusAt?.Invoke(u, points[i]) ?? settings.HeadRadius * remaining;
                Vector2 normal = new Vector2(-tangent.Y, tangent.X) * (Math.Max(0f, radius) * joinScale);
                Color tint = settings.ColorAt == null ? Color.Lerp(settings.TailColor, settings.HeadColor, remaining) * remaining
                    : EffectDrawing.Surface(settings.ColorAt(u, points[i]), 1f);
                if (settings.Opacity is float opacity)
                    tint *= Math.Clamp(opacity, 0f, 1f);
                if (settings.EffectiveBlendState == BlendState.Additive)
                    tint.A = 0;

                Vector2 screen = points[i] - Main.screenPosition;
                VertexPositionColorTexture nextL = new(new Vector3(screen + normal, 0f), tint, new Vector2(u, 0f));
                VertexPositionColorTexture nextR = new(new Vector3(screen - normal, 0f), tint, new Vector2(u, 1f));

                if (i > 0)
                {
                    if (count == vertices.Length)
                        Flush(device, ref count);
                    vertices[count++] = prevL;
                    vertices[count++] = prevR;
                    vertices[count++] = nextL;
                    vertices[count++] = nextL;
                    vertices[count++] = prevR;
                    vertices[count++] = nextR;
                }
                prevL = nextL;
                prevR = nextR;
            }
        }

        private void Flush(GraphicsDevice device, ref int count)
        {
            if (count != 0)
                device.DrawUserPrimitives(PrimitiveType.TriangleList, vertices, 0, count / TriangleVertices);
            count = 0;
        }
    }

    internal readonly struct WorldDrawBindings : IDisposable
    {
        private readonly GraphicsDevice device;
        private readonly BlendState blend;
        private readonly DepthStencilState depth;
        private readonly RasterizerState rasterizer;
        private readonly SamplerState sampler;
        private readonly Texture texture;
        private readonly VertexBufferBinding[] vertices;
        private readonly IndexBuffer indices;

        internal WorldDrawBindings(GraphicsDevice device, bool saveBuffers)
        {
            this.device = device;
            blend = device.BlendState;
            depth = device.DepthStencilState;
            rasterizer = device.RasterizerState;
            sampler = device.SamplerStates[0];
            texture = device.Textures[0];
            vertices = saveBuffers ? device.GetVertexBuffers() : null;
            indices = device.Indices;
        }

        public void Dispose()
        {
            device.BlendState = blend;
            device.DepthStencilState = depth;
            device.RasterizerState = rasterizer;
            device.SamplerStates[0] = sampler;
            device.Textures[0] = texture;
            if (vertices != null)
            {
                device.SetVertexBuffers(vertices);
                device.Indices = indices;
            }
        }
    }
}

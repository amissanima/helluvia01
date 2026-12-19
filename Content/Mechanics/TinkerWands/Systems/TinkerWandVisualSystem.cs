#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.TinkerWands.Items;
using helluvia01.Content.Mechanics.TinkerWands.Engine;
using helluvia01.Content.Mechanics.Perks.WandSynergy;
using helluvia01.Content.Particles;
using Terraria.Graphics.CameraModifiers;
using helluvia01.Content.Graphics;

namespace helluvia01.Content.Mechanics.TinkerWands.Systems
{
    public class TinkerWandVisualSystem : ModSystem
    {
        private enum TransientKind : byte
        {
            CastPortal,
            BlinkRift,
            TriggerBurst,
            ExplosionBurst,
            BlackHoleCollapse,
            PactSigil
        }

        private struct TransientEffect
        {
            public TransientKind Kind;
            public Vector2 PosA;
            public Vector2 PosB;
            public float Rotation;
            public float Radius;
            public Color AccentColor;
            public byte PactIndex;
            public int Age;
            public int MaxAge;
        }

        private static readonly List<TransientEffect> _effects = new(64);
        private static uint _lastUpdateFrame;
        private static uint _lastPostPulseFrame;
        private static uint _lastCameraPunchFrame;
        private static readonly uint[,] _nextPactTime = new uint[Main.maxPlayers, WandPactInk.Count];
        private static uint _pactFrame;
        private static int _pactsThisFrame;

        // All local wand effects share one boss query per update, including multicast/Larpa.
        private static uint _bossFrame = uint.MaxValue;
        private static bool _hasBoss;
        private static bool BossSceneActive()
        {
            if (_bossFrame != Main.GameUpdateCount)
            {
                _bossFrame = Main.GameUpdateCount;
                _hasBoss = false;
                foreach (NPC npc in Main.ActiveNPCs)
                    if (npc.boss) { _hasBoss = true; break; }
            }
            return _hasBoss;
        }

        private static bool TryConsumePostPulseCooldown(uint minGapTicks = 12)
        {
            if (BossSceneActive() || Main.GameUpdateCount - _lastPostPulseFrame < minGapTicks)
                return false;
            _lastPostPulseFrame = Main.GameUpdateCount;
            return true;
        }

        private static void PunchCamera(Vector2 worldPos, Vector2 dir, float strength, float vibration, int frames)
        {
            if (Main.dedServ || BossSceneActive() || Main.GameUpdateCount - _lastCameraPunchFrame < 6)
                return;

            _lastCameraPunchFrame = Main.GameUpdateCount;
            Vector2 safeDir = dir.LengthSquared() > 0.001f ? Vector2.Normalize(dir) : Vector2.UnitY;
            Main.instance.CameraModifiers.Add(
                new PunchCameraModifier(worldPos, safeDir, strength, vibration, frames, 1400f, "TinkerWands")
            );
        }

        public override void Load()
        {
            if (!Main.dedServ)
                On_Main.DrawProjectiles += OnDrawProjectiles;
        }

        public override void Unload()
        {
            if (!Main.dedServ)
                On_Main.DrawProjectiles -= OnDrawProjectiles;

            _effects.Clear();
        }

        public override void OnWorldUnload()
        {
            _effects.Clear();
            Array.Clear(_nextPactTime);
            _pactFrame = 0;
            _pactsThisFrame = 0;
        }

        internal static void SpawnPactSigils(Projectile projectile, WandPactMark pactMarks, Vector2 launchDirection)
        {
            if (Main.dedServ || pactMarks == WandPactMark.None || (uint)projectile.owner >= Main.maxPlayers) return;
            uint frame = Main.GameUpdateCount;
            if (frame != _pactFrame) { _pactFrame = frame; _pactsThisFrame = 0; }

            // Burst siblings and subsequent steering packets must not build a second effect stack.
            for (int i = WandPactInk.Count - 1, emitted = 0; i >= 0 && emitted < 2 && _pactsThisFrame < 8; i--)
            {
                if (((int)pactMarks & (1 << i)) == 0 || frame < _nextPactTime[projectile.owner, i]) continue;
                _nextPactTime[projectile.owner, i] = frame + 11;
                _pactsThisFrame++;
                AddEffect(new TransientEffect
                {
                    Kind = TransientKind.PactSigil,
                    PosA = projectile.Center - launchDirection * emitted * 10f,
                    Rotation = launchDirection.ToRotation(),
                    Radius = emitted == 0 ? 20f : 12f,
                    PactIndex = (byte)i,
                    MaxAge = WandPactInk.Duration
                });
                emitted++;
            }
        }

        public static void SpawnCastPortal(Vector2 muzzleWorld, float aimAngle, Color wandAccent, float radiusPx = 36f)
        {
            if (Main.dedServ)
                return;

            AddEffect(new TransientEffect
            {
                Kind = TransientKind.CastPortal,
                PosA = muzzleWorld,
                Rotation = aimAngle,
                Radius = radiusPx,
                AccentColor = wandAccent,
                MaxAge = 12
            });
        }

        public static void SpawnNollaBlinkRift(Vector2 fromWorld, Vector2 toWorld)
        {
            if (Main.dedServ)
                return;

            AddEffect(new TransientEffect
            {
                Kind = TransientKind.BlinkRift,
                PosA = fromWorld,
                PosB = toWorld,
                MaxAge = 18
            });

            EffectDrawing.SpawnParallaxNeedleWave(toWorld, 18, 10f, 24f, new Color(85, 255, 200), Color.White, drag: 0.86f, minLife: 16, maxLife: 26, lengthScale: 0.88f);

            float blinkAngle = (toWorld - fromWorld).SafeNormalize(Vector2.UnitX).ToRotation();
            if (TryConsumePostPulseCooldown(8))
            {
                ScreenPostProcessSystem.TriggerFisheye(toWorld, strength: -0.24f, radius: 0.72f, decay: 0.16f);
                ScreenPostProcessSystem.TriggerPixelSort(toWorld, strength: 0.65f, angle: blinkAngle, threshold: 0.24f, streakLength: 0.11f, decay: 0.22f);
            }
            PunchCamera(toWorld, blinkAngle.ToRotationVector2(), 4.5f, 10f, 8);
        }

        public static void SpawnTriggerBurst(Vector2 worldPos, float aimAngle, Color accent)
        {
            if (Main.dedServ)
                return;

            AddEffect(new TransientEffect
            {
                Kind = TransientKind.TriggerBurst,
                PosA = worldPos,
                Rotation = aimAngle,
                Radius = 46f,
                AccentColor = accent,
                MaxAge = 14
            });

            EffectDrawing.SpawnParallaxNeedleWave(worldPos, 10, 8f, 18f, accent, Color.White, drag: 0.87f, minLife: 14, maxLife: 24, lengthScale: 0.72f);
        }

        public static void SpawnExplosionBurst(Vector2 worldPos, float radiusPx, Color primaryColor, bool overloaded = false)
        {
            if (Main.dedServ)
                return;

            AddEffect(new TransientEffect
            {
                Kind = TransientKind.ExplosionBurst,
                PosA = worldPos,
                Radius = overloaded ? radiusPx * 1.32f : radiusPx,
                AccentColor = primaryColor,
                MaxAge = overloaded ? 24 : 20
            });

            EffectDrawing.SpawnParallaxNeedleWave(worldPos, overloaded ? 24 : 16, 12f, 28f, primaryColor, new Color(255, 245, 200), drag: 0.86f, minLife: 18, maxLife: 30, lengthScale: overloaded ? 1.15f : 0.92f);

            if (overloaded && TryConsumePostPulseCooldown(14))
            {
                ScreenPostProcessSystem.TriggerFisheye(worldPos, strength: -0.22f, radius: 0.68f, decay: 0.15f);
                ScreenPostProcessSystem.TriggerPixelSort(worldPos, strength: 0.72f, angle: Main.rand.NextFloat(-0.6f, 0.6f), threshold: 0.22f, streakLength: 0.14f, decay: 0.18f);
                ScreenPostProcessSystem.RequestSoftScreenFlash(primaryColor, peakAlpha: 0.12f, fadeInTicks: 1, fadeOutTicks: 10, worldCenter: worldPos);
                PunchCamera(worldPos, Main.rand.NextVector2Unit(), 6.5f, 11f, 10);
            }
        }

        public static void SpawnBlackHoleImplosion(Vector2 worldPos, bool wasAccelerating)
        {
            if (Main.dedServ)
                return;

            AddEffect(new TransientEffect
            {
                Kind = TransientKind.BlackHoleCollapse,
                PosA = worldPos,
                Radius = wasAccelerating ? 360f : 230f,
                AccentColor = new Color(185, 70, 255),
                MaxAge = 28
            });

            EffectDrawing.SpawnHoleCollapseLasers(worldPos, wasAccelerating ? 16 : 9, 150f, wasAccelerating ? 360f : 240f, 18, 28);
            EffectDrawing.SpawnParallaxNeedleWave(worldPos, 32, 14f, 32f, new Color(185, 70, 255), Color.White, drag: 0.87f, minLife: 22, maxLife: 36, lengthScale: 1.22f);

            if (Vector2.DistanceSquared(worldPos, Main.LocalPlayer.Center) <= 1600f * 1600f && TryConsumePostPulseCooldown(14))
            {
                ScreenPostProcessSystem.TriggerFisheye(worldPos, strength: wasAccelerating ? -0.46f : -0.28f, radius: 0.95f, decay: 0.11f);
                ScreenPostProcessSystem.TriggerPixelSort(worldPos, strength: 0.88f, angle: -0.35f, threshold: 0.18f, streakLength: 0.18f, decay: 0.14f);
                ScreenPostProcessSystem.RequestSoftScreenFlash(new Color(175, 65, 255), peakAlpha: 0.24f, fadeInTicks: 2, fadeOutTicks: 16, worldCenter: worldPos);
                PunchCamera(worldPos, Vector2.UnitY, wasAccelerating ? 13f : 8f, 12f, 16);
            }
        }
        public static void OnBlackHoleTick(Vector2 worldPos, float speedRatio, bool isAccelerating)
        {
            if (Main.dedServ || Main.LocalPlayer == null || !Main.LocalPlayer.active || BossSceneActive())
                return;

            float distSq = Vector2.DistanceSquared(worldPos, Main.LocalPlayer.Center);
            if (distSq > 1150f * 1150f)
                return;

            float proximity = 1f - Math.Clamp(MathF.Sqrt(distSq) / 1150f, 0f, 1f);
            float warpStrength = (isAccelerating ? 0.62f : 0.36f) * (0.35f + 0.65f * proximity);

            ScreenPostProcessSystem.RequestFocusWarp(
                worldCenter: worldPos,
                strength: warpStrength,
                powerScale: isAccelerating ? 0.34f + speedRatio * 0.12f : 0.22f,
                maxRadius: isAccelerating ? 0.36f : 0.25f,
                chroma: isAccelerating ? 0.0075f : 0.0045f,
                rise: 0.45f,
                fall: 0.16f
            );
        }
        public static void OnOmegaSawbladeReturnTrigger(Vector2 worldPos, Vector2 toOwnerDir)
        {
            if (Main.dedServ || BossSceneActive())
                return;

            float ang = toOwnerDir.SafeNormalize(Vector2.UnitX).ToRotation();
            ScreenPostProcessSystem.TriggerFisheye(worldPos, strength: -0.38f, radius: 0.88f, decay: 0.12f);
            ScreenPostProcessSystem.TriggerPixelSort(worldPos, strength: 0.92f, angle: ang, threshold: 0.16f, streakLength: 0.20f, decay: 0.14f);
            ScreenPostProcessSystem.RequestSoftScreenFlash(new Color(235, 22, 48), peakAlpha: 0.22f, fadeInTicks: 1, fadeOutTicks: 14, worldCenter: worldPos);
            PunchCamera(worldPos, toOwnerDir, 10f, 14f, 14);
        }
        public static void OnOmegaSawbladeReturnTick(Vector2 worldPos, Vector2 ownerPos)
        {
            if (Main.dedServ || BossSceneActive())
                return;

            float dist = Vector2.Distance(worldPos, ownerPos);
            float danger = 1f - Math.Clamp(dist / 650f, 0f, 1f);

            ScreenPostProcessSystem.RequestFocusWarp(
                worldCenter: worldPos,
                strength: 0.32f + danger * 0.55f,
                powerScale: 0.20f + danger * 0.18f,
                maxRadius: 0.28f + danger * 0.10f,
                chroma: 0.005f + danger * 0.006f,
                rise: 0.55f,
                fall: 0.18f
            );
        }
        public static void OnOmegaSawbladeSelfHit(Vector2 ownerPos)
        {
            if (Main.dedServ || BossSceneActive())
                return;

            ScreenPostProcessSystem.TriggerNuclearBw(ownerPos, strength: 1.0f, contrast: 5.2f, flashBoost: 0.28f, decay: 0.15f);
            ScreenPostProcessSystem.TriggerPixelSort(ownerPos, strength: 1.0f, angle: Main.rand.NextFloat(-0.5f, 0.5f), threshold: 0.12f, streakLength: 0.26f, decay: 0.12f);
            ScreenPostProcessSystem.RequestSoftScreenFlash(new Color(255, 18, 42), peakAlpha: 0.45f, fadeInTicks: 1, fadeOutTicks: 22, worldCenter: ownerPos);
            PunchCamera(ownerPos, Vector2.UnitY, 18f, 16f, 22);
        }

        public static void OnLuminousDrillCast(Vector2 startWorld, float angle, bool isPingPong)
        {
            if (Main.dedServ || !isPingPong)
                return;

            if (TryConsumePostPulseCooldown(10))
            {
                ScreenPostProcessSystem.TriggerPixelSort(startWorld, strength: 0.62f, angle: angle, threshold: 0.24f, streakLength: 0.13f, decay: 0.20f);
                ScreenPostProcessSystem.RequestSoftScreenFlash(new Color(65, 240, 255), peakAlpha: 0.11f, fadeInTicks: 1, fadeOutTicks: 8, worldCenter: startWorld);
            }
            PunchCamera(startWorld, -angle.ToRotationVector2(), 5.5f, 12f, 7);
        }

        public static void OnBloodToPowerCast(Vector2 playerCenter, float sacrificeRatio)
        {
            if (Main.dedServ || !TryConsumePostPulseCooldown(14))
                return;

            float power = Math.Clamp(sacrificeRatio / 0.25f, 0.35f, 1f);
            ScreenPostProcessSystem.TriggerFisheye(playerCenter, strength: -0.18f * power, radius: 0.62f, decay: 0.16f);
            ScreenPostProcessSystem.RequestSoftScreenFlash(new Color(210, 14, 42), peakAlpha: 0.16f * power, fadeInTicks: 1, fadeOutTicks: 12, worldCenter: playerCenter);
        }

        private static void AddEffect(TransientEffect fx)
        {
            if (_effects.Count >= 64)
                _effects.RemoveAt(0);
            _effects.Add(fx);
        }

        private static void OnDrawProjectiles(On_Main.orig_DrawProjectiles orig, Main self)
        {
            EffectDrawing.BeginWandDrawPass();
            orig(self);

            if (Main.dedServ || Main.gameMenu || (_effects.Count == 0 && Main.LocalPlayer?.HeldItem?.ModItem is not NoitaWandBase))
                return;

            bool step = _lastUpdateFrame != Main.GameUpdateCount && !Main.gamePaused;
            if (step)
                _lastUpdateFrame = Main.GameUpdateCount;

            SpriteBatch sb = Main.spriteBatch;
            sb.Begin(
                SpriteSortMode.Deferred,
                BlendState.AlphaBlend,
                SamplerState.LinearClamp,
                DepthStencilState.None,
                Main.Rasterizer,
                null,
                Main.GameViewMatrix.TransformationMatrix
            );

            Rectangle viewport = _effects.Count == 0 ? Rectangle.Empty : EffectDrawing.GetFullViewportRect(Main.GameViewMatrix.TransformationMatrix, 48);
            viewport.Offset(Main.screenPosition.ToPoint());
            for (int i = _effects.Count - 1; i >= 0; i--)
            {
                TransientEffect fx = _effects[i];
                float t = fx.Age / (float)Math.Max(1, fx.MaxAge);

                if (t >= 1f)
                {
                    _effects.RemoveAt(i);
                    continue;
                }

                Vector2 end = fx.Kind == TransientKind.BlinkRift ? fx.PosB : fx.PosA;
                float pad = Math.Max(128f, fx.Radius * 2f);
                Rectangle footprint = new((int)(Math.Min(fx.PosA.X, end.X) - pad), (int)(Math.Min(fx.PosA.Y, end.Y) - pad),
                    (int)(Math.Abs(end.X - fx.PosA.X) + 2f * pad), (int)(Math.Abs(end.Y - fx.PosA.Y) + 2f * pad));
                if (viewport.Intersects(footprint))
                    DrawTransient(sb, fx, t);

                if (step)
                {
                    fx.Age++;
                    _effects[i] = fx;
                }
            }

            DrawHeldWandHud(sb);

            sb.End();
        }

        private static void DrawTransient(SpriteBatch sb, in TransientEffect fx, float t)
        {
            float time = Main.GlobalTimeWrappedHourly;

            switch (fx.Kind)
            {
                case TransientKind.CastPortal:
                {
                    float fade = MathF.Pow(1f - t, 1.35f);
                    float r = fx.Radius * MathHelper.Lerp(0.7f, 1.25f, t);
                    Vector2 screenPos = fx.PosA - Main.screenPosition;
                    EffectDrawing.DrawPerspectiveAlchemicalCircle(
                        sb, screenPos, r, fx.Rotation, time * 7f,
                        opacity: fade,
                        darkColor: new Color(10, 2, 16),
                        primaryColor: fx.AccentColor,
                        coreColor: Color.White,
                        foreshorten: 0.38f,
                        flashProgress: 1f - t,
                        isFrontRing: false
                    );
                    break;
                }

                case TransientKind.BlinkRift:
                    EffectDrawing.DrawNoitaBlinkRift(sb, fx.PosA, fx.PosB, t);
                    break;

                case TransientKind.PactSigil:
                    WandPactInk.Draw(sb, fx.PosA - Main.screenPosition, fx.Rotation, fx.Radius, fx.PactIndex, t);
                    break;

                case TransientKind.TriggerBurst:
                {
                    float fade = MathF.Pow(1f - t, 1.3f);
                    Vector2 screenPos = fx.PosA - Main.screenPosition;
                    EffectDrawing.DrawOccultPentagramSeal(
                        sb, screenPos,
                        radiusPx: fx.Radius * MathHelper.Lerp(0.45f, 1.35f, t),
                        aimRotation: fx.Rotation,
                        spinRotation: time * 6f,
                        opacity: fade,
                        darkColor: new Color(14, 2, 18),
                        crimsonColor: fx.AccentColor,
                        coreColor: Color.White,
                        flashProgress: 1f - t,
                        profile: EffectDrawing.OccultSealProfile.JudasShot
                    );
                    break;
                }

                case TransientKind.ExplosionBurst:
                    EffectDrawing.DrawNoitaExplosionBurst(sb, fx.PosA, fx.Radius, t, fx.AccentColor);
                    break;

                case TransientKind.BlackHoleCollapse:
                {
                    float fade = MathF.Sin((1f - t) * MathHelper.PiOver2);
                    EffectDrawing.DrawUniverseCollapse(
                        worldCenter: fx.PosA,
                        diameterPx: fx.Radius * MathHelper.Lerp(0.55f, 1.35f, t),
                        phase: MathHelper.Lerp(0.48f, 1.0f, t),
                        stageScale: 1.25f,
                        tint: Color.White * fade
                    );
                    EffectDrawing.DrawNoitaExplosionBurst(sb, fx.PosA, fx.Radius * 0.42f, t, fx.AccentColor);
                    break;
                }
            }
        }

        /// <summary>
        /// Компактная боевая полоска внутренней маны и перезарядки жезла прямо под персонажем.
        /// </summary>
        private static void DrawHeldWandHud(SpriteBatch sb)
        {
            Player player = Main.LocalPlayer;
            if (player == null || !player.active || player.dead)
                return;

            if (player.HeldItem?.ModItem is not NoitaWandBase wand)
                return;

            wand.EnsureInitialized();
            var engine = wand.Engine;
            if (engine == null || engine.Stats.ManaMax <= 0f)
                return;

            float manaRatio = Math.Clamp(engine.CurrentMana / engine.Stats.ManaMax, 0f, 1f);
            Vector2 barCenter = player.Bottom + new Vector2(0f, 14f) - Main.screenPosition;

            const int width = 52;
            const int height = 5;
            Rectangle bgRect = new((int)(barCenter.X - width * 0.5f) - 1, (int)barCenter.Y - 1, width + 2, height + 2);
            Rectangle fillRect = new((int)(barCenter.X - width * 0.5f), (int)barCenter.Y, (int)(width * manaRatio), height);

            Texture2D pixel = TextureAssets.MagicPixel.Value;
            Color manaCol = Color.Lerp(new Color(255, 65, 95), wand.WandAccentColor, manaRatio);

            sb.Draw(pixel, bgRect, new Color(8, 4, 14, 210));
            if (fillRect.Width > 0)
                sb.Draw(pixel, fillRect, manaCol);

            // Полоска перезарядки (Recharge / Cast Delay), если КД ощутимый
            if (engine.CooldownTicks > 2)
            {
                float maxCd = Math.Max(1f, engine.LastAppliedCooldownTicks);
                float cdRatio = Math.Clamp(engine.CooldownTicks / maxCd, 0f, 1f);
                Rectangle cdRect = new((int)(barCenter.X - width * 0.5f), (int)barCenter.Y + height + 2, (int)(width * cdRatio), 2);
                sb.Draw(pixel, cdRect, new Color(255, 205, 95, 220));
            }
        }
    }
}
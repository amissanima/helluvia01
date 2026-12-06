#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Projectiles;

public sealed class SolarRiftDash : ModProjectile
{
    private const string Art = "helluvia01/Content/Assets/SolarisExecutioner/";
    public override string Texture => Art + "SolarisExecutioner";

    private const int DashDuration = 14;
    private const int RiftLingeringTicks = 22; // Сколько тиков длинный разрез остаётся в воздухе после рывка
    private const float BaseDashSpeed = 28f;
    private const int CooldownTicks = 240;

    private Player Owner => Main.player[Projectile.owner];
    private bool Empowered => Projectile.ai[0] >= 1f;
    private int ItemType => (int)Projectile.ai[1];
    private MeleeWeaponProfile? Profile => MeleeWeaponProfile.For(ItemType);

    private int age;
    private bool dashFinished;
    private Vector2 startPos;
    private Vector2 endPos;
    private Vector2 dashDir;
    private readonly List<Vector2> afterimages = new();

    public override void SetDefaults()
    {
        Projectile.width = 48;
        Projectile.height = 48;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.hide = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 20;
    }

    public override void DrawBehind(int index, List<int> behindNPCsAndTiles, List<int> behindNPCs,
        List<int> behindProjectiles, List<int> overPlayers, List<int> overWiresUI)
    {
        overPlayers.Add(index);
    }

    public override bool? CanDamage() => !dashFinished ? null : false;

    public override void AI()
    {
        if (age == 0)
        {
            if (!Owner.active || Owner.dead || Owner.CCed)
            {
                Projectile.Kill();
                return;
            }

            dashDir = Projectile.velocity.SafeNormalize(Vector2.UnitX * Owner.direction);
            Owner.ChangeDir(dashDir.X >= 0f ? 1 : -1);
            startPos = Owner.MountedCenter;
            endPos = startPos;
            Projectile.timeLeft = DashDuration + RiftLingeringTicks + 4;

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item74 with { Pitch = 0.35f, Volume = 0.85f }, Owner.Center);
                Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                    Owner.Center, dashDir, Empowered ? 5.5f : 3.5f, 8f, 10, 600f));
            }
        }

        age++;

        // Фаза 1: Сам рывок игрока и вспарывание пространства
        if (!dashFinished)
        {
            if (!Owner.active || Owner.dead || Owner.CCed || age > DashDuration)
            {
                dashFinished = true;
                if (Owner.active)
                {
                    Owner.velocity *= 0.42f;
                    Owner.GetModPlayer<MeleeComboPlayer>().SetSpinCooldown(CooldownTicks);
                }
            }
            else
            {
                float speed = BaseDashSpeed * (Empowered ? 1.25f : 1f);
                Owner.velocity = dashDir * speed;
                Owner.immune = true;
                Owner.immuneTime = Math.Max(Owner.immuneTime, 8);
                Owner.fallStart = (int)(Owner.position.Y / 16f);
                Owner.itemAnimation = 2;
                Owner.itemTime = 2;

                float armRot = dashDir.ToRotation() - MathHelper.PiOver2;
                Owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, armRot);
                Owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.Full, armRot);

                endPos = Owner.MountedCenter;
                Projectile.Center = endPos;
                Projectile.rotation = dashDir.ToRotation();

                afterimages.Add(endPos);
                if (afterimages.Count > 8)
                    afterimages.RemoveAt(0);

                // Вдоль длинного разреза закладываем чистые огненные звёздные взрывы (без обсидиана)
                if (Projectile.owner == Main.myPlayer && (age == 3 || age == 6 || age == 9 || age == 12))
                {
                    bool isFinalStar = age == 12 && Empowered;
                    int starDamage = (int)MathF.Round(Projectile.damage * (Empowered ? 1.15f : 0.78f));
                    int delay = 14 + (age / 3) * 3; // Цепная волна детонации от начала к концу рывка

                    Projectile.NewProjectile(
                        Projectile.GetSource_FromThis(),
                        endPos,
                        Vector2.Zero,
                        ModContent.ProjectileType<SolarFlameStarBurst>(),
                        starDamage,
                        Projectile.knockBack * 1.1f,
                        Projectile.owner,
                        ai0: Empowered ? 1f : 0f,
                        ai1: delay + (isFinalStar ? 1000f : 0f)
                    );
                }
            }
        }
        else if (afterimages.Count > 0)
        {
            afterimages.RemoveAt(0);
        }

        // Свет и угли вдоль всего длинного разреза
        if (!Main.dedServ)
        {
            float lingerT = dashFinished
                ? 1f - MathHelper.Clamp((age - DashDuration) / (float)RiftLingeringTicks, 0f, 1f)
                : 1f;

            Vector2 mid = (startPos + endPos) * 0.5f;
            Lighting.AddLight(mid, new Vector3(1.15f, 0.75f, 0.2f) * lingerT);

            if (Main.rand.NextBool(dashFinished ? 2 : 1))
            {
                float along = Main.rand.NextFloat();
                Vector2 samplePos = Vector2.Lerp(startPos, endPos, along);
                Vector2 perp = new(-dashDir.Y, dashDir.X);
                Vector2 pos = samplePos + perp * Main.rand.NextFloat(-14f, 14f);
                Vector2 vel = perp * Main.rand.NextFloat(-2.5f, 2.5f) - dashDir * Main.rand.NextFloat(1f, 4f);
                Dust d = Dust.NewDustPerfect(pos, DustID.GoldFlame, vel, Alpha: 60, Scale: 1.3f * lingerT);
                d.noGravity = true;
            }
        }

        if (age > DashDuration + RiftLingeringTicks)
            Projectile.Kill();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(BuffID.Daybreak, Empowered ? 240 : 120);
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        var profile = Profile;
        var bladeStyle = profile?.BladeGlowStyle ?? EffectDrawing.GlowPresets.SolarisBlade;

        // 1. Отрисовка длинного обсидианово-огненного разреза на всю дистанцию рывка
        Vector2 riftVec = endPos - startPos;
        float riftLength = riftVec.Length();
        if (riftLength > 8f)
        {
            Texture2D dashRift = EffectDrawing.Texture(Art + "SolarisDashRift").Value;
            Texture2D dashRiftGlow = EffectDrawing.Texture(Art + "SolarisDashRiftGlow").Value;

            float lingerFade = dashFinished
                ? 1f - MathHelper.Clamp((age - DashDuration) / (float)RiftLingeringTicks, 0f, 1f)
                : 1f;
            float openEase = MathHelper.Clamp(age / 4f, 0f, 1f);
            float thicknessMult = openEase * (0.25f + 0.75f * lingerFade) * (Empowered ? 1.25f : 1.0f);

            Vector2 midScreen = (startPos + endPos) * 0.5f - Main.screenPosition;
            float rot = riftVec.ToRotation();
            Vector2 origin = dashRift.Size() * 0.5f;

            var riftBaseStyle = EffectDrawing.GlowPresets.SolarisRift;
            bool hasShader = !string.IsNullOrEmpty(riftBaseStyle.ShaderKey) &&
                             Terraria.Graphics.Shaders.GameShaders.Misc.ContainsKey(riftBaseStyle.ShaderKey);

            // Если работает HLSL-шейдер, берём чуть большую высоту полотна (135 px) под гауссовский ореол;
            // если срабатывает фолбэк через SoftBloomCircle — компактные 76 px.
            float targetHeight = hasShader ? 135f : 76f;
            Vector2 scale = new(
                (riftLength + 42f) / dashRift.Width,
                (targetHeight / dashRift.Height) * thicknessMult
            );
            var activeRiftStyle = riftBaseStyle with
            {
                Intensity = riftBaseStyle.Intensity * (Empowered ? 1.15f : 0.90f)
            };

            if (hasShader)
            {
                // Шейдер SolarRiftShader сам объединяет текстуру разреза и многослойный блум
                EffectDrawing.DrawGlowOnly(
                    dashRift, midScreen, origin, rot, scale,
                    activeRiftStyle, lingerFade, SpriteEffects.None, (startPos + endPos) * 0.5f);
            }
            else
            {
                EffectDrawing.DrawWithGlow(
                    dashRift, dashRiftGlow, midScreen, origin, rot, scale,
                    Color.White, activeRiftStyle, lingerFade, SpriteEffects.None, (startPos + endPos) * 0.5f);
            }
        }

        // 2. Отрисовка клинка в руках игрока и его остаточных силуэтов во время рывка
        if (!dashFinished)
        {
            Main.instance.LoadItem(ItemType);
            Texture2D blade = TextureAssets.Item[ItemType].Value;

            float bladeScale = (profile?.Scale ?? 0.54f) * Owner.GetAdjustedItemScale(Owner.HeldItem);
            Vector2 grip = profile?.Grip ?? new Vector2(42, 126);
            bool flip = dashDir.X < 0f;
            if (flip)
                grip.Y = blade.Height - grip.Y;

            float bladeRot = dashDir.ToRotation() + ((flip ? 1 : -1) * (profile?.TipAngle ?? -0.71f));
            SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;

            for (int i = 0; i < afterimages.Count; i++)
            {
                float t = (i + 1) / (float)(afterimages.Count + 1);
                Vector2 pos = afterimages[i] - Main.screenPosition;
                Main.EntitySpriteDraw(blade, pos, null,
                    EffectDrawing.Emission(bladeStyle.PrimaryColor, t * 0.50f),
                    bladeRot, grip, bladeScale * (0.85f + 0.15f * t), fx, 0f);
            }

            Vector2 handPos = Owner.MountedCenter - Main.screenPosition;
            Texture2D? glowTex = profile?.BladeGlowTexture is string glowPath
                ? EffectDrawing.Texture(glowPath).Value
                : null;

            EffectDrawing.DrawWithGlow(
                blade, glowTex, handPos, grip, bladeRot, new Vector2(bladeScale),
                lightColor, bladeStyle, Empowered ? 1.10f : 0.85f, fx);
        }

        return false;
    }
}

/// <summary>
/// Чистый огненный звездообразный взрыв без обсидиана, вспыхивающий вдоль длинного разреза рывка.
/// </summary>
public sealed class SolarFlameStarBurst : ModProjectile
{
    private const string Art = "helluvia01/Content/Assets/SolarisExecutioner/";
    public override string Texture => Art + "SolarisStarGlow";

    private const int BurstDuration = 16;

    private bool Empowered => Projectile.ai[0] >= 1f;
    private int DetonateDelay => ((int)Projectile.ai[1]) % 1000;
    private bool IsMegaStar => Projectile.ai[1] >= 1000f;

    private int timer;
    private bool detonated;

    public override void SetDefaults()
    {
        Projectile.width = 16;
        Projectile.height = 16;
        Projectile.friendly = false;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = 60;
    }

    public override bool? CanDamage() => detonated && timer <= DetonateDelay + 3 ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (!detonated)
            return false;

        float radius = (Empowered ? 125f : 92f) * (IsMegaStar ? 1.3f : 1f);
        float dist = Vector2.Distance(Projectile.Center, targetHitbox.ClosestPointInRect(Projectile.Center));
        return dist <= radius;
    }

    public override void AI()
    {
        timer++;
        int delay = Math.Max(1, DetonateDelay);

        if (timer == delay && !detonated)
        {
            detonated = true;
            Projectile.friendly = true;
            Projectile.rotation = Main.rand.NextFloat(MathHelper.TwoPi);

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item74 with { Pitch = 0.55f, Volume = 0.65f }, Projectile.Center);
                Lighting.AddLight(Projectile.Center, new Vector3(1.3f, 0.85f, 0.25f));

                int count = IsMegaStar ? 22 : 12;
                for (int i = 0; i < count; i++)
                {
                    float ang = MathHelper.TwoPi * i / count;
                    Vector2 vel = ang.ToRotationVector2() * Main.rand.NextFloat(4f, IsMegaStar ? 12f : 8.5f);
                    Dust d = Dust.NewDustPerfect(Projectile.Center, DustID.GoldFlame, vel, Alpha: 40, Scale: 1.45f);
                    d.noGravity = true;
                }
            }
        }

        if (timer > delay + BurstDuration)
            Projectile.Kill();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(BuffID.Daybreak, Empowered ? 240 : 120);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Texture2D starGlow = EffectDrawing.Texture(Art + "SolarisStarGlow").Value;
        Vector2 pos = Projectile.Center - Main.screenPosition;
        Vector2 origin = starGlow.Size() * 0.5f;
        int delay = Math.Max(1, DetonateDelay);

        var style = EffectDrawing.GlowPresets.SolarisCrescent;

        // До взрыва: яркая точка-искра чистого солнечного огня, набухающая на линии разреза
        // До взрыва: яркая точка-искра чистого солнечного огня, набухающая на линии разреза
        if (!detonated)
        {
            float t = MathHelper.Clamp(timer / (float)delay, 0f, 1f);
            float seedScale = (38f / Math.Max(starGlow.Width, starGlow.Height)) * (0.25f + 0.85f * t * t);
            float seedRot = timer * 0.14f;
            float seedAlpha = MathHelper.Clamp(t * 1.4f, 0f, 1f);

            EffectDrawing.DrawProceduralGlow(
                starGlow, pos, origin, seedRot, new Vector2(seedScale),
                style, seedAlpha, SpriteEffects.None, Projectile.Center);
            return false;
        }

        // Взрыв: чистое солнечное пламя без обсидиана (основная звезда + скрещённая лучевая вспышка + горячее белое ядро)
        float blastT = MathHelper.Clamp((timer - delay) / (float)BurstDuration, 0f, 1f);
        float alpha = 1f - blastT * blastT;
        float expand = 0.55f + 1.05f * (1f - MathF.Pow(1f - blastT, 2.2f));
        float mult = (Empowered ? 1.25f : 1.0f) * (IsMegaStar ? 1.32f : 1.0f);

        float baseScale = (135f / Math.Max(starGlow.Width, starGlow.Height)) * expand * mult;
        float rot = Projectile.rotation + blastT * 0.35f;

        var burstStyle = EffectDrawing.GlowPresets.SolarisCrescent;

        // 1. Ярко-золотая внешняя пламенная звезда
        EffectDrawing.DrawProceduralGlow(
            starGlow, pos, origin, rot, new Vector2(baseScale),
            style with { Spread = 0.30f }, 1.15f * alpha, SpriteEffects.None, Projectile.Center);

        // 2. Вторая звезда, повёрнутая на 45°
        EffectDrawing.DrawProceduralGlow(
            starGlow, pos, origin, rot + MathHelper.PiOver4, new Vector2(baseScale * 0.82f),
            style with
            {
                PrimaryColor = Color.Lerp(style.PrimaryColor, Color.White, 0.25f),
                Spread = 0.25f
            },
            0.95f * alpha, SpriteEffects.None, Projectile.Center);

        // 3. Ослепительное бело-золотое ядро в центре
        Main.EntitySpriteDraw(starGlow, pos, null,
            EffectDrawing.Emission(new Color(255, 252, 220), 1.1f * alpha),
            -rot, origin, baseScale * 0.52f, SpriteEffects.None, 0f);

        return false;
    }
}
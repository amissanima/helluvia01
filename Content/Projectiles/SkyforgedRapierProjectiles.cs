#nullable enable
using System;
using helluvia01.Content.Items.Weapons.Melee;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Projectiles;

/// <summary>
/// Сверхбыстрый колющий выпад ЛКМ Skyforged Rapier (5 вариаций высоты и длины!):
/// 0: высокий быстрый укол | 1: низкий подрезной укол | 2: длинный прямой выпад |
/// 3: скоростной средне-верхний укол | 4: дальний пробивающий гранд-выпад (+20% урона, +8 ArmorPen).
/// Каждое попадание получает +1 плоского урона за КАЖДУЮ метку на цели (до +100) и вешает +1 метку!
/// </summary>
public sealed class SkyforgedRapierThrustHoldout : ModProjectile
{
    public override string Texture => SkyforgedRapier.AssetPath;

    private static readonly Color SkySteelDark = new(18, 36, 62);
    private static readonly Color SkyCyan = new(76, 226, 255);
    private static readonly Color WingGold = new(255, 214, 102);
    private static readonly Color WindWhite = new(245, 253, 255);

    private int ComboStep => (int)Projectile.ai[0]; // 0..4
    private int ItemType => (int)Projectile.ai[1];
    private int DurationTicks => Math.Max(6, (int)Projectile.ai[2]);

    private int _age;
    private int _facing = 1;
    private float _thrustAngle;
    private float _heightOffsetPx;
    private float _maxReachPx;
    private float _currentExtendPx;

    private const float RapierScale = 0.44f;
    private float BladeLength => 267f * RapierScale;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 550;

    public override void SetDefaults()
    {
        Projectile.width = 28;
        Projectile.height = 28;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = 12;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage()
    {
        float t = _age / (float)DurationTicks;
        return (t >= 0.14f && t <= 0.84f) ? null : false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        Vector2 dir = _thrustAngle.ToRotationVector2();
        Vector2 perp = new(-dir.Y, dir.X);
        Vector2 originWorld = owner.MountedCenter + perp * _heightOffsetPx;
        Vector2 tipWorld = originWorld + dir * (_maxReachPx * 1.06f);
        float contact = 0f;
        return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), originWorld, tipWorld, 26f, ref contact);
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        // +1 плоского урона за КАЖДУЮ активную метку на этом враге (до +100)!
        int marks = SkyforgedMarkGlobalNPC.GetEffectiveMarks(target, Projectile.owner);
        if (marks > 0)
            modifiers.FlatBonusDamage += marks;

        if (ComboStep == 4)
        {
            modifiers.SourceDamage *= 1.20f;
            modifiers.ArmorPenetration += 8;
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        int newMarks = SkyforgedMarkGlobalNPC.AddMarks(target, Projectile.owner, amount: 1);
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);

        if (!Main.dedServ)
        {
            Color glow = newMarks >= 75 ? WingGold : SkyCyan;
            EffectDrawing.SpawnParallaxNeedleWave(
                target.Center, hit.Crit ? 10 : 6, 8f, 24f, glow, WindWhite, 0.89f, 6, 12, 0.90f,
                coneAngle: _thrustAngle, coneSpread: 0.72f
            );
            ParticleSystem.SpawnBurst(
                newMarks >= 50 ? EffectDrawing.SkyforgedGoldSparkParticle : EffectDrawing.SkyforgedWindNeedleParticle,
                target.Center, hit.Crit ? 5 : 3, 3f, 10f, 0.55f, 1.0f
            );
        }
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed || owner.HeldItem.type != ItemType)
        {
            Projectile.Kill();
            return;
        }

        if (_age == 0)
        {
            float baseAim = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction).ToRotation();
            _facing = MathF.Cos(baseAim) >= 0f ? 1 : -1;
            Projectile.timeLeft = DurationTicks;

            // Разная высота, лёгкий наклон и разная длина выпада на каждом шаге комбо!
            switch (ComboStep)
            {
                case 0:
                    _thrustAngle = baseAim - 0.085f * _facing;
                    _heightOffsetPx = -12f * _facing;
                    _maxReachPx = 148f;
                    break;
                case 1:
                    _thrustAngle = baseAim + 0.095f * _facing;
                    _heightOffsetPx = 11f * _facing;
                    _maxReachPx = 142f;
                    break;
                case 2:
                    _thrustAngle = baseAim;
                    _heightOffsetPx = -2f * _facing;
                    _maxReachPx = 178f;
                    break;
                case 3:
                    _thrustAngle = baseAim - 0.055f * _facing;
                    _heightOffsetPx = -8f * _facing;
                    _maxReachPx = 158f;
                    break;
                default:
                    _thrustAngle = baseAim + 0.025f * _facing;
                    _heightOffsetPx = 2f * _facing;
                    _maxReachPx = 204f; // Длинный пронзающий гранд-укол!
                    break;
            }

            if (!Main.dedServ)
            {
                float pitch = 0.52f + ComboStep * 0.08f;
                SoundEngine.PlaySound(SoundID.Item1 with { Pitch = pitch, Volume = 0.58f }, owner.MountedCenter);
            }
        }

        _age++;
        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        float thrustCurve = t < 0.42f
            ? 1f - MathF.Pow(1f - (t / 0.42f), 2.8f)
            : 1f - MathF.Pow((t - 0.42f) / 0.58f, 1.45f);

        float maxExtend = MathF.Max(18f, _maxReachPx - BladeLength);
        _currentExtendPx = MathHelper.Lerp(-8f, maxExtend, thrustCurve);

        owner.ChangeDir(_facing);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        Vector2 dir = _thrustAngle.ToRotationVector2();
        Vector2 perp = new(-dir.Y, dir.X);
        Projectile.Center = owner.MountedCenter + perp * _heightOffsetPx + dir * _currentExtendPx;
        Projectile.rotation = _thrustAngle;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _thrustAngle - MathHelper.PiOver2);

        if (!Main.dedServ && _age == 3)
        {
            Vector2 tipWorld = owner.MountedCenter + perp * _heightOffsetPx + dir * _maxReachPx;
            ParticleSystem.Spawn(
                ComboStep == 4 ? EffectDrawing.SkyforgedGoldSparkParticle : EffectDrawing.SkyforgedWindNeedleParticle,
                tipWorld,
                dir * Main.rand.NextFloat(7f, 13f) + Main.rand.NextVector2Circular(1.5f, 1.5f),
                scaleMult: Main.rand.NextFloat(0.60f, 1.0f),
                lifetimeOverride: 10
            );
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        Player owner = Main.player[Projectile.owner];
        Texture2D tex = TextureAssets.Item[ItemType].Value;
        Texture2D glowTex = EffectDrawing.Texture(SkyforgedRapier.GlowAssetPath).Value;

        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        float env = MathF.Sin(t * MathHelper.Pi);
        Vector2 dir = _thrustAngle.ToRotationVector2();
        Vector2 perp = new(-dir.Y, dir.X);

        Vector2 rootWorld = owner.MountedCenter + perp * _heightOffsetPx + dir * 14f;
        Vector2 tipWorld = owner.MountedCenter + perp * _heightOffsetPx + dir * (_maxReachPx * (0.72f + 0.34f * env));
        Color accentCol = ComboStep == 4 ? WingGold : SkyCyan;

        // 1. Изящный тонкий ветряной шлейф-игла вдоль траектории укола
        Span<Vector2> pts = stackalloc Vector2[7];
        for (int i = 0; i < pts.Length; i++)
            pts[i] = Vector2.Lerp(rootWorld, tipWorld, i / (float)(pts.Length - 1));

        EffectDrawing.DrawCurvedRibbonMesh(
            worldPoints: pts,
            maxWidthPx: (ComboStep == 4 ? 22f : 15f) * env,
            darkColor: SkySteelDark,
            primaryColor: accentCol,
            coreColor: WindWhite,
            scrollSpeed: 10.5f,
            turbulence: 0.45f,
            opacity: 0.94f * env
        );

        // 2. Острый блик-искра прокола на острие
        Texture2D star = EffectDrawing.PointedStarRay;
        Vector2 starOrig = star.Size() * 0.5f;
        Vector2 tipScreen = tipWorld - Main.screenPosition;
        float flareLen = (ComboStep == 4 ? 135f : 92f) * env;

        Main.spriteBatch.Draw(star, tipScreen, null, EffectDrawing.Emission(accentCol, 0.92f * env),
            _thrustAngle, starOrig, new Vector2(flareLen / star.Width, 6.2f / star.Height), SpriteEffects.None, 0f);
        Main.spriteBatch.Draw(star, tipScreen, null, EffectDrawing.Emission(WindWhite, 0.98f * env),
            _thrustAngle, starOrig, new Vector2((flareLen * 0.72f) / star.Width, 2.8f / star.Height), SpriteEffects.None, 0f);

        if (ComboStep == 4)
        {
            EffectDrawing.Draw3DGyroscopeQuad(
                Main.spriteBatch,
                EffectDrawing.SoftShockwaveRing,
                owner.MountedCenter + dir * 72f,
                radiusPx: 28f + 24f * t,
                spinZ: Main.GlobalTimeWrappedHourly * 5f,
                pitchX: 0f,
                yawY: 1.18f,
                rollAfterZ: _thrustAngle,
                tint: WingGold * (0.80f * env),
                additive: true
            );
        }

        // 3. Сама рапира + циановая glow-маска
        bool flip = _facing < 0;
        Vector2 origin = new(53f, flip ? (tex.Height - 187f) : 187f);
        const float tipAngle = -0.7625f;
        float drawRot = _thrustAngle + (flip ? tipAngle : -tipAngle);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
        Vector2 screenPos = Projectile.Center - Main.screenPosition;

        Main.EntitySpriteDraw(tex, screenPos, null, lightColor, drawRot, origin, RapierScale, fx);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(SkyCyan, 1.55f), drawRot, origin, RapierScale, fx);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(WindWhite, 0.75f * env), drawRot, origin, RapierScale, fx);

        return false;
    }
}

/// <summary>
/// ПКМ Skyforged Rapier (2 заряда, 4с):
/// Мощный резкий направленный дэш-выпад по WASD (~285px), пробивающий всех врагов на линии
/// на 240% урона (+ бонус меток) и мгновенно вешающий +5 меток!
/// </summary>
public sealed class SkyforgedRapierDashHoldout : ModProjectile
{
    public override string Texture => SkyforgedRapier.AssetPath;

    private const int DashTicks = 9;
    private const int RecoveryTicks = 6;
    private const int TotalTicks = DashTicks + RecoveryTicks;
    private const float DashDistancePx = 285f;
    private const int TrailCap = 12;

    private static readonly Color SkySteelDark = new(18, 36, 62);
    private static readonly Color SkyCyan = new(76, 226, 255);
    private static readonly Color WingGold = new(255, 214, 102);
    private static readonly Color WindWhite = new(245, 253, 255);

    private static readonly EffectDrawing.MinaBossPalette SkyGalePalette = new(
        ObsidianVoid: SkySteelDark,
        DeepViolet: new Color(28, 76, 128),
        ArcaneViolet: SkyCyan,
        AmuletRuby: WingGold,
        AmuletGold: WindWhite,
        EyeAmber: WingGold,
        HotCore: WindWhite
    );

    private readonly Vector2[] _dashTrail = new Vector2[TrailCap];
    private int _dashTrailCount;

    private int ItemType => (int)Projectile.ai[0];
    private int _age;
    private int _facing = 1;
    private Vector2 _dashDir = Vector2.UnitX;
    private float _dashAngle;
    private Vector2 _dashStartWorld;

    private const float RapierScale = 0.48f;
    private float BladeLength => 267f * RapierScale;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1000;

    public override void SetDefaults()
    {
        Projectile.width = 44;
        Projectile.height = 44;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = TotalTicks;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage() => _age <= DashTicks + 1 ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        Vector2 start = owner.MountedCenter - _dashDir * 24f;
        Vector2 end = owner.MountedCenter + _dashDir * (BladeLength + 64f);
        float contact = 0f;
        return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), start, end, 48f, ref contact);
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        int marks = SkyforgedMarkGlobalNPC.GetEffectiveMarks(target, Projectile.owner);
        if (marks > 0)
            modifiers.FlatBonusDamage += marks;

        modifiers.SourceDamage *= 2.40f;
        modifiers.ArmorPenetration += 14;
        modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        SkyforgedMarkGlobalNPC.AddMarks(target, Projectile.owner, amount: 5);
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);

        if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, 18, 10f, 36f, WingGold, WindWhite, 0.89f, 8, 17, 1.28f, coneAngle: _dashAngle, coneSpread: 0.90f);
            ParticleSystem.SpawnBurst(EffectDrawing.SkyforgedGoldSparkParticle, target.Center, 12, 4f, 15f, 0.70f, 1.35f);
        }
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed)
        {
            Projectile.Kill();
            return;
        }

        if (_age == 0)
        {
            _dashDir = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction);
            _dashAngle = _dashDir.ToRotation();
            _facing = _dashDir.X >= 0f ? 1 : -1;
            _dashStartWorld = owner.MountedCenter;

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.45f, Volume = 0.92f }, owner.MountedCenter);
                EffectDrawing.SpawnParallaxNeedleWave(_dashStartWorld, 18, 10f, 34f, SkyCyan, WindWhite, 0.89f, 8, 16, 1.25f, coneAngle: _dashAngle + MathHelper.Pi, coneSpread: 0.95f);
                ParticleSystem.SpawnBurst(EffectDrawing.SkyforgedGoldSparkParticle, _dashStartWorld, 10, 3.5f, 13f, 0.65f, 1.25f);
            }
        }

        _age++;
        Projectile.timeLeft = Math.Max(1, TotalTicks - _age + 1);
        owner.ChangeDir(_facing);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        if (_age <= DashTicks)
        {
            float stepPx = DashDistancePx / DashTicks;
            var moveRes = MeleeMotionHelper.SafeStepMove(owner, _dashDir * stepPx, fallThroughPlatforms: true, stopOnFirstCollision: false, zeroBlockedVelocity: true);
            owner.velocity = new Vector2(moveRes.HitWallX ? 0f : _dashDir.X * 8.0f, moveRes.HitWallY ? 0f : _dashDir.Y * 8.0f);
            owner.immune = true;
            owner.immuneTime = Math.Max(owner.immuneTime, 5);

            int keep = Math.Min(_dashTrailCount, TrailCap - 1);
            for (int i = keep; i > 0; i--)
                _dashTrail[i] = _dashTrail[i - 1];
            _dashTrail[0] = owner.MountedCenter;
            _dashTrailCount = keep + 1;

            if (!Main.dedServ)
            {
                ParticleSystem.Spawn(
                    _age % 2 == 0 ? EffectDrawing.SkyforgedGoldSparkParticle : EffectDrawing.SkyforgedWindNeedleParticle,
                    owner.MountedCenter + Main.rand.NextVector2Circular(12f, 14f),
                    -_dashDir * Main.rand.NextFloat(6f, 13f),
                    scaleMult: Main.rand.NextFloat(0.70f, 1.20f),
                    lifetimeOverride: 13
                );
            }
        }
        else
        {
            owner.velocity *= 0.82f;
        }

        float extend = _age <= DashTicks ? 34f : MathHelper.Lerp(34f, 6f, (_age - DashTicks) / (float)RecoveryTicks);
        Projectile.Center = owner.MountedCenter + _dashDir * extend;
        Projectile.rotation = _dashAngle;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _dashAngle - MathHelper.PiOver2);

        if (_age >= TotalTicks)
            Projectile.Kill();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        Texture2D tex = TextureAssets.Item[ItemType].Value;
        Texture2D glowTex = EffectDrawing.Texture(SkyforgedRapier.GlowAssetPath).Value;
        float fade = _age <= DashTicks ? 1f : 1f - ((_age - DashTicks) / (float)RecoveryTicks);

        // 1. Стартовый портал воздушного рывка
        if (_age < 16)
        {
            EffectDrawing.DrawMinaDashLaunchPortal(
                Main.spriteBatch,
                worldOrigin: _dashStartWorld,
                dashAngle: _dashAngle,
                progress: _age / 16f,
                seed: Projectile.identity * 4.7f,
                isSuddenStrike: false,
                palette: SkyGalePalette
            );
        }

        // 2. Стремительный ветряной шлейф рывка + кольцо скорости
        if (_dashTrailCount >= 2)
        {
            EffectDrawing.DrawSeamlessTaperedTrailMesh(
                Main.spriteBatch,
                headWorld: _dashTrail[0],
                trailWorld: _dashTrail.AsSpan(0, _dashTrailCount),
                maxWidthPx: 38f * fade,
                darkOutlineColor: SkySteelDark,
                primaryGlowColor: SkyCyan,
                coreGlowColor: WindWhite,
                opacity: 0.90f * fade,
                darkAlpha: 0.45f
            );
        }

        EffectDrawing.Draw3DGyroscopeQuad(
            Main.spriteBatch,
            EffectDrawing.SoftShockwaveRing,
            Projectile.Center + _dashDir * 44f,
            radiusPx: 42f + 22f * (1f - fade),
            spinZ: Main.GlobalTimeWrappedHourly * 6f,
            pitchX: 0f,
            yawY: 1.18f,
            rollAfterZ: _dashAngle,
            tint: WingGold * (0.85f * fade),
            additive: true
        );

        EffectDrawing.DrawSharpCrossFlare(
            screenPos: (Projectile.Center + _dashDir * (BladeLength * 0.98f)) - Main.screenPosition,
            forwardRotation: _dashAngle,
            progress: MathHelper.Clamp(_age / (float)TotalTicks, 0f, 1f),
            maxLengthPx: 230f,
            maxThicknessPx: 18f,
            darkColor: SkySteelDark,
            glowColor: SkyCyan,
            coreColor: WindWhite,
            opacity: fade,
            crossRatio: 0.35f
        );

        // 3. Сама рапира + сияющая циано-белая glow-маска
        bool flip = _facing < 0;
        Vector2 origin = new(53f, flip ? (tex.Height - 187f) : 187f);
        const float tipAngle = -0.7625f;
        float drawRot = _dashAngle + (flip ? tipAngle : -tipAngle);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
        Vector2 screenPos = Projectile.Center - Main.screenPosition;

        Main.EntitySpriteDraw(tex, screenPos, null, Color.White, drawRot, origin, RapierScale, fx);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(SkyCyan, 1.85f), drawRot, origin, RapierScale, fx);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(WindWhite, 0.92f * fade), drawRot, origin, RapierScale, fx);

        return false;
    }
}

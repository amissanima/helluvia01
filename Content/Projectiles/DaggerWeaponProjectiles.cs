#nullable enable
using System;
using helluvia01.Content.DamageClasses;
using helluvia01.Content.Items;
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
/// Переработанное 6-шаговое драйвовое ЛКМ-комбо подкласса парных Кинжалов:
/// 0: Резкий восходящий диагональный разрез + теневой шлейф (EaseOutExpo);
/// 1: Встречный нисходящий разрез + пронзающий дальний выпад (~215px) с кольцом ускорения;
/// 2: Синхронный перекрёстный X-разруб обоими кинжалами + вспышка перекрестия;
/// 3: Широкий 2.5D горизонтальный парный прокрут;
/// 4: Двойной дальний колющий выпад-залп (~225px, два параллельных луча-укола);
/// 5: Стремительный 360° багровый вихрь-финишер!
/// Каждый шаг оставляет инерционный после-шлейф через DaggerTrailAfterglowSystem!
/// </summary>
public sealed class DaggerLmbSlashHoldout : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    private int ComboStep => (int)Projectile.ai[0]; // 0..5
    private int SourceItemType => (int)Projectile.ai[1];
    private int DurationTicks => Math.Max(7, (int)Projectile.ai[2]);

    private int _age;
    private int _facing = 1;
    private float _aimAngle;
    private float _angleA;
    private float _angleB;
    private float _startAngleA;
    private float _startAngleB;
    private float _thrustExtendPx;
    private float _thrustHeightOff;

    private bool HasLongThrust => ComboStep == 1 || ComboStep == 4;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 750;

    public override void SetDefaults()
    {
        Projectile.width = 48;
        Projectile.height = 48;
        Projectile.friendly = true;
        Projectile.DamageType = ModContent.GetInstance<DaggerDamageClass>();
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = 14;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage()
    {
        float t = _age / (float)DurationTicks;
        return (t >= 0.08f && t <= 0.88f) ? null : false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        CustomDaggerWeapon? weapon = CustomDaggerWeapon.InstanceFor(SourceItemType);
        DaggerProfile cfg = weapon?.Dagger ?? new DaggerProfile();

        Vector2 dir = _aimAngle.ToRotationVector2();
        Vector2 perp = new(-dir.Y, dir.X);

        if (ComboStep == 5)
        {
            float r = cfg.LmbReachPx * 1.24f;
            Vector2 near360 = Vector2.Clamp(owner.MountedCenter, targetHitbox.TopLeft(), targetHitbox.BottomRight());
            return Vector2.DistanceSquared(near360, owner.MountedCenter) <= r * r;
        }

        Vector2 stormCenter = owner.MountedCenter + dir * (cfg.LmbReachPx * 0.56f);
        float stormRad = cfg.LmbReachPx * (ComboStep == 3 ? 0.88f : 0.78f);
        Vector2 nearStorm = Vector2.Clamp(stormCenter, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        if (Vector2.DistanceSquared(nearStorm, stormCenter) <= stormRad * stormRad)
            return true;

        if (HasLongThrust)
        {
            float reach = cfg.LmbLongThrustReachPx * (ComboStep == 4 ? 1.12f : 1.04f);
            Vector2 root = owner.MountedCenter + perp * _thrustHeightOff;
            Vector2 tip = root + dir * reach;
            float contact = 0f;
            if (Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), root, tip, 46f, ref contact))
                return true;
        }

        return false;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= ComboStep switch
        {
            1 => 1.15f,
            2 => 1.12f,
            4 => 1.24f,
            5 => 1.28f,
            _ => 1.00f
        };
        if (HasLongThrust || ComboStep == 5)
            modifiers.ArmorPenetration += 8;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, SourceItemType);

        if (!Main.dedServ)
        {
            CustomDaggerWeapon? weapon = CustomDaggerWeapon.InstanceFor(SourceItemType);
            DaggerProfile cfg = weapon?.Dagger ?? new DaggerProfile();
            EffectDrawing.SpawnParallaxNeedleWave(
                target.Center, hit.Crit ? 14 : 8, 8f, 28f, cfg.ResolvedPrimary, cfg.ResolvedCore,
                0.89f, 6, 13, 1.05f, coneAngle: _aimAngle, coneSpread: 1.05f
            );
            ParticleSystem.SpawnBurst(EffectDrawing.SanguineWhiteStarParticle, target.Center, hit.Crit ? 7 : 4, 3f, 12f, 0.65f, 1.18f);
        }
    }

    public override void OnKill(int timeLeft)
    {
        if (Main.dedServ || _age < 3)
            return;

        Player owner = Main.player[Projectile.owner];
        if (!owner.active)
            return;

        CustomDaggerWeapon? weapon = CustomDaggerWeapon.InstanceFor(SourceItemType);
        DaggerProfile cfg = weapon?.Dagger ?? new DaggerProfile();
        Vector2 aimDir = _aimAngle.ToRotationVector2();
        float r = cfg.LmbReachPx * (ComboStep == 5 ? 1.22f : 1.12f);

        // Оставляем горячий после-шлейф, который плавно смешивается со следующим ударом комбо!
        if (ComboStep == 0 || ComboStep == 1)
        {
            int sDir = ComboStep == 0 ? _facing : -_facing;
            float pRot = _aimAngle + (ComboStep == 0 ? 0.52f : -0.52f) * _facing;
            DaggerTrailAfterglowSystem.Emit(
                Projectile.owner, owner.MountedCenter + aimDir * 14f, aimDir * 14f,
                r, _angleA, sDir * 0.14f, sDir, 2.85f, pRot, 0.62f,
                0.78f, 0.35f, Projectile.identity * 4.3f,
                cfg.ResolvedDark, cfg.ResolvedPrimary, cfg.ResolvedCore, maxAge: 10
            );
        }
        else if (ComboStep == 2)
        {
            DaggerTrailAfterglowSystem.Emit(
                Projectile.owner, owner.MountedCenter + aimDir * 16f, aimDir * 16f,
                r * 1.04f, _angleA, _facing * 0.14f, _facing, 2.95f, _aimAngle + 0.64f * _facing, 0.56f,
                0.80f, 0.38f, Projectile.identity * 5.3f,
                cfg.ResolvedDark, cfg.ResolvedPrimary, cfg.ResolvedCore, maxAge: 11
            );
            DaggerTrailAfterglowSystem.Emit(
                Projectile.owner, owner.MountedCenter + aimDir * 16f, aimDir * 16f,
                r * 0.98f, _angleB, -_facing * 0.14f, -_facing, 2.95f, _aimAngle - 0.64f * _facing, 0.56f,
                0.76f, 0.34f, Projectile.identity * 8.1f,
                cfg.ResolvedDark, cfg.ResolvedPrimary, cfg.ResolvedCore, maxAge: 11
            );
        }
        else if (ComboStep == 3 || ComboStep == 5)
        {
            float sy = ComboStep == 3 ? 0.42f : 0.78f;
            float arc = ComboStep == 5 ? 5.20f : 3.60f;
            DaggerTrailAfterglowSystem.Emit(
                Projectile.owner, owner.MountedCenter, Vector2.Zero,
                r, _angleA, _facing * 0.16f, _facing, arc, ComboStep == 3 ? _aimAngle : 0f, sy,
                0.82f, 0.42f, Projectile.identity * 6.7f,
                cfg.ResolvedDark, cfg.ResolvedPrimary, cfg.ResolvedCore, maxAge: 12
            );
        }
    }

    private static float EaseOutExpo(float x) => x >= 1f ? 1f : 1f - MathF.Pow(2f, -9f * x);

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed || owner.HeldItem.type != SourceItemType)
        {
            Projectile.Kill();
            return;
        }

        CustomDaggerWeapon? weapon = CustomDaggerWeapon.InstanceFor(SourceItemType);
        DaggerProfile cfg = weapon?.Dagger ?? new DaggerProfile();

        if (_age == 0)
        {
            _aimAngle = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction).ToRotation();
            _facing = MathF.Cos(_aimAngle) >= 0f ? 1 : -1;
            Projectile.timeLeft = DurationTicks;
            _thrustHeightOff = ComboStep == 1 ? -10f * _facing : 6f * _facing;

            _startAngleA = ComboStep switch
            {
                0 => _aimAngle - 1.75f * _facing,
                1 => _aimAngle + 1.75f * _facing,
                2 => _aimAngle - 1.85f * _facing,
                3 => _aimAngle - 2.15f * _facing,
                4 => _aimAngle,
                _ => _aimAngle - 1.25f * _facing
            };
            _startAngleB = ComboStep switch
            {
                2 => _aimAngle + 1.85f * _facing,
                3 => _aimAngle + 2.15f * _facing,
                5 => _startAngleA + MathHelper.Pi,
                _ => _aimAngle
            };

            if (!Main.dedServ)
            {
                float pitch = ComboStep switch { 0 => 0.46f, 1 => 0.34f, 2 => 0.58f, 3 => 0.24f, 4 => 0.42f, _ => 0.64f };
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = pitch, Volume = 0.72f }, owner.MountedCenter);
            }
        }

        _age++;
        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        float snapEase = EaseOutExpo(t);

        switch (ComboStep)
        {
            case 0: // Стремительный широкий разрез 1 + обратный клинок готов
                _angleA = _startAngleA + 3.45f * snapEase * _facing;
                _angleB = _aimAngle + 2.35f * _facing;
                _thrustExtendPx = 14f;
                break;

            case 1: // Встречный разрез + длинный прокол вперёд (~215px)!
                _angleA = _startAngleA - 3.45f * snapEase * _facing;
                _angleB = _aimAngle;
                _thrustExtendPx = MathHelper.Lerp(10f, 96f, t < 0.40f ? EaseOutExpo(t / 0.40f) : 1f - ((t - 0.40f) / 0.60f));
                break;

            case 2: // Синхронный парный X-разруб обоими кинжалами!
                _angleA = _startAngleA + 3.70f * snapEase * _facing;
                _angleB = _startAngleB - 3.70f * snapEase * _facing;
                _thrustExtendPx = 18f;
                break;

            case 3: // Широкий 2.5D горизонтальный парный срыв!
                _angleA = _startAngleA + 4.20f * snapEase * _facing;
                _angleB = _startAngleB - 4.20f * snapEase * _facing;
                _thrustExtendPx = 16f;
                break;

            case 4: // Двойной дальний колющий выпад-залп (~225px)!
                _angleA = _aimAngle - 0.06f * _facing;
                _angleB = _aimAngle + 0.06f * _facing;
                _thrustExtendPx = MathHelper.Lerp(14f, 108f, t < 0.42f ? EaseOutExpo(t / 0.42f) : 1f - ((t - 0.42f) / 0.58f));
                break;

            default: // 5: 360° багровый вихрь обоими клинками!
                _angleA = _startAngleA + MathHelper.TwoPi * 1.15f * snapEase * _facing;
                _angleB = _angleA + MathHelper.Pi;
                _thrustExtendPx = 16f;
                break;
        }

        owner.ChangeDir(_facing);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;
        owner.GetModPlayer<DaggerPlayer>().NotifyActiveAttack(14);
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _angleA - MathHelper.PiOver2);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.Full, _angleB - MathHelper.PiOver2);

        Projectile.Center = owner.MountedCenter + _aimAngle.ToRotationVector2() * 14f;
        Projectile.rotation = _aimAngle;

        if (!Main.dedServ)
        {
            Vector2 dir = _aimAngle.ToRotationVector2();
            for (int k = 0; k < 2; k++)
            {
                float rad = HasLongThrust ? Main.rand.NextFloat(70f, cfg.LmbLongThrustReachPx) : Main.rand.NextFloat(64f, cfg.LmbReachPx * 1.20f);
                Vector2 p = owner.MountedCenter + (ComboStep == 5 ? _angleA.ToRotationVector2() : dir).RotatedByRandom(0.55f) * rad;
                ParticleSystem.Spawn(
                    k == 0 ? EffectDrawing.SanguineCrimsonNeedleParticle : EffectDrawing.SanguineWhiteStarParticle,
                    p,
                    dir * Main.rand.NextFloat(7f, 15f) + Main.rand.NextVector2Circular(3.2f, 3.2f),
                    scaleMult: Main.rand.NextFloat(0.60f, 1.12f),
                    lifetimeOverride: 11
                );
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        CustomDaggerWeapon? weapon = CustomDaggerWeapon.InstanceFor(SourceItemType);
        DaggerProfile cfg = weapon?.Dagger ?? new DaggerProfile();
        MeleeWeaponProfile? mp = weapon?.Profile;

        Player owner = Main.player[Projectile.owner];
        Texture2D tex = TextureAssets.Item[SourceItemType].Value;
        Texture2D? glowTex = !string.IsNullOrEmpty(mp?.BladeGlowTexture)
            ? EffectDrawing.Texture(mp.BladeGlowTexture).Value
            : null;

        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        float env = MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp(t / 0.16f, 0f, 1f)) * (1f - MathF.Pow(MathHelper.Clamp((t - 0.65f) / 0.35f, 0f, 1f), 1.8f));
        Vector2 pivot = owner.MountedCenter;
        Vector2 aimDir = _aimAngle.ToRotationVector2();
        Vector2 perp = new(-aimDir.Y, aimDir.X);
        float visualBladeLen = (mp?.Length ?? 260f) * cfg.DaggerVisualScale;
        float sweepR = cfg.LmbReachPx * 1.14f;

        if (ComboStep == 0 || ComboStep == 1)
        {
            int sDir = ComboStep == 0 ? _facing : -_facing;
            float planeRot = _aimAngle + (ComboStep == 0 ? 0.52f : -0.52f) * _facing;
            float swept = Math.Clamp(MathF.Abs(_angleA - _startAngleA), 0.45f, 3.10f);

            // Яркий двухслойный драйвовый шлейф!
            EffectDrawing.DrawCrimsonShadowSweep(
                Main.spriteBatch, pivot + aimDir * 14f, sweepR, _angleA, sDir, swept,
                planeRot, 0.62f, env, 0.42f, Projectile.identity * 4.3f + ComboStep * 7.1f,
                cfg.ResolvedDark, cfg.ResolvedPrimary, cfg.ResolvedCore
            );
            EffectDrawing.DrawCrimsonShadowSweep(
                Main.spriteBatch, pivot + aimDir * 14f, sweepR * 1.03f, _angleA, sDir, swept * 0.72f,
                planeRot, 0.62f, env * 0.85f, 0.10f, Projectile.identity * 9.1f,
                cfg.ResolvedPrimary, cfg.ResolvedCore, cfg.ResolvedCore
            );

            if (ComboStep == 1)
            {
                Vector2 tRoot = pivot + perp * _thrustHeightOff + aimDir * (_thrustExtendPx + visualBladeLen * 0.35f);
                Vector2 tTip = pivot + perp * _thrustHeightOff + aimDir * (cfg.LmbLongThrustReachPx * (0.76f + 0.28f * env));
                DrawRazorThrustGlint(tRoot, tTip, _aimAngle, cfg, env, widthMult: 1.35f);
                EffectDrawing.Draw3DGyroscopeQuad(
                    Main.spriteBatch, EffectDrawing.SoftShockwaveRing, pivot + aimDir * 44f,
                    radiusPx: 26f + 22f * t, spinZ: t * 5f, pitchX: 0f, yawY: 1.18f, rollAfterZ: _aimAngle,
                    tint: cfg.ResolvedPrimary * (0.85f * env), additive: true
                );
            }

            DrawDaggerHand(tex, glowTex, mp, cfg, pivot + _angleA.ToRotationVector2() * 14f, _angleA, sDir, lightColor, env);
            if (ComboStep == 1)
                DrawDaggerHand(tex, glowTex, mp, cfg, pivot + perp * _thrustHeightOff + aimDir * _thrustExtendPx, _aimAngle, _facing, lightColor, env);
        }
        else if (ComboStep == 2)
        {
            // Синхронный перекрёстный X-разруб обоими кинжалами + мощный CrossFlare!
            float swept = Math.Clamp(MathF.Abs(_angleA - _startAngleA), 0.45f, 3.25f);
            EffectDrawing.DrawCrimsonShadowSweep(
                Main.spriteBatch, pivot + aimDir * 16f, sweepR * 1.06f, _angleA, _facing, swept,
                _aimAngle + 0.64f * _facing, 0.56f, env, 0.42f, Projectile.identity * 5.3f,
                cfg.ResolvedDark, cfg.ResolvedPrimary, cfg.ResolvedCore
            );
            EffectDrawing.DrawCrimsonShadowSweep(
                Main.spriteBatch, pivot + aimDir * 16f, sweepR, _angleB, -_facing, swept,
                _aimAngle - 0.64f * _facing, 0.56f, env * 0.96f, 0.38f, Projectile.identity * 8.1f,
                cfg.ResolvedDark, cfg.ResolvedPrimary, cfg.ResolvedCore
            );
            EffectDrawing.DrawSharpCrossFlare(
                screenPos: (pivot + aimDir * (sweepR * 0.72f)) - Main.screenPosition,
                forwardRotation: _aimAngle + 0.64f,
                progress: t,
                maxLengthPx: 240f,
                maxThicknessPx: 18f,
                darkColor: cfg.ResolvedDark,
                glowColor: cfg.ResolvedPrimary,
                coreColor: cfg.ResolvedCore,
                opacity: env,
                crossRatio: 0.94f
            );

            DrawDaggerHand(tex, glowTex, mp, cfg, pivot + _angleA.ToRotationVector2() * 14f, _angleA, _facing, lightColor, env);
            DrawDaggerHand(tex, glowTex, mp, cfg, pivot + _angleB.ToRotationVector2() * 14f, _angleB, -_facing, lightColor, env);
        }
        else if (ComboStep == 3)
        {
            // Широкий 2.5D горизонтальный парный срыв!
            float swept = Math.Clamp(MathF.Abs(_angleA - _startAngleA), 0.50f, 3.75f);
            EffectDrawing.DrawCrimsonShadowSweep(
                Main.spriteBatch, pivot, sweepR * 1.14f, _angleA, _facing, swept,
                _aimAngle, 0.42f, env, 0.48f, Projectile.identity * 6.1f,
                cfg.ResolvedDark, cfg.ResolvedPrimary, cfg.ResolvedCore
            );
            EffectDrawing.DrawCrimsonShadowSweep(
                Main.spriteBatch, pivot, sweepR * 1.02f, _angleB, -_facing, swept * 0.92f,
                _aimAngle, 0.42f, env * 0.90f, 0.32f, Projectile.identity * 9.7f,
                cfg.ResolvedDark, cfg.ResolvedPrimary, cfg.ResolvedCore
            );

            DrawDaggerHand(tex, glowTex, mp, cfg, pivot + _angleA.ToRotationVector2() * 14f, _angleA, _facing, lightColor, env);
            DrawDaggerHand(tex, glowTex, mp, cfg, pivot + _angleB.ToRotationVector2() * 14f, _angleB, -_facing, lightColor, env);
        }
        else if (ComboStep == 4)
        {
            // ДВОЙНОЙ ДАЛЬНИЙ КОЛЮЩИЙ ВЫПАД-ЗАЛП (~225px, 2 параллельных сверхострых прокола + 3D-кольцо)!
            float reach = cfg.LmbLongThrustReachPx * 1.12f * (0.76f + 0.28f * env);
            for (int s = -1; s <= 1; s += 2)
            {
                Vector2 off = perp * (s * 12f);
                Vector2 r0 = pivot + off + aimDir * 24f;
                Vector2 r1 = pivot + off + aimDir * reach;
                DrawRazorThrustGlint(r0, r1, _aimAngle + s * 0.035f, cfg, env, widthMult: 1.45f);
            }
            EffectDrawing.Draw3DGyroscopeQuad(
                Main.spriteBatch, EffectDrawing.SoftShockwaveRing, pivot + aimDir * 52f,
                radiusPx: 32f + 28f * t, spinZ: t * 6f, pitchX: 0f, yawY: 1.18f, rollAfterZ: _aimAngle,
                tint: cfg.ResolvedCore * (0.90f * env), additive: true
            );

            DrawDaggerHand(tex, glowTex, mp, cfg, pivot + perp * -11f + aimDir * _thrustExtendPx, _angleA, _facing, lightColor, env);
            DrawDaggerHand(tex, glowTex, mp, cfg, pivot + perp * 11f + aimDir * (_thrustExtendPx * 0.88f), _angleB, _facing, lightColor, env);
        }
        else
        {
            // 5: 360° БАГРОВЫЙ ВИХРЬ-ФИНИШЕР ОБОИМИ КЛИНКАМИ!
            float swept = Math.Clamp(MathF.Abs(_angleA - _startAngleA), 0.65f, 5.60f);
            EffectDrawing.DrawCrimsonShadowSweep(
                Main.spriteBatch, pivot, sweepR * 1.22f, _angleA, _facing, swept,
                0f, 0.78f, env, 0.48f, Projectile.identity * 7.3f,
                cfg.ResolvedDark, cfg.ResolvedPrimary, cfg.ResolvedCore
            );
            EffectDrawing.DrawCrimsonShadowSweep(
                Main.spriteBatch, pivot, sweepR * 1.14f, _angleB, _facing, swept * 0.92f,
                0f, 0.78f, env * 0.94f, 0.36f, Projectile.identity * 12.1f,
                cfg.ResolvedDark, cfg.ResolvedPrimary, cfg.ResolvedCore
            );

            DrawDaggerHand(tex, glowTex, mp, cfg, pivot + _angleA.ToRotationVector2() * 16f, _angleA, _facing, lightColor, env);
            DrawDaggerHand(tex, glowTex, mp, cfg, pivot + _angleB.ToRotationVector2() * 16f, _angleB, _facing, lightColor, env);
        }

        return false;
    }

    private static void DrawRazorThrustGlint(Vector2 rootWorld, Vector2 tipWorld, float angle, DaggerProfile cfg, float env, float widthMult = 1.0f)
    {
        float len = Vector2.Distance(rootWorld, tipWorld);
        if (len < 8f)
            return;

        Texture2D star = EffectDrawing.PointedStarRay;
        Vector2 starOrig = star.Size() * 0.5f;
        Vector2 midScreen = Vector2.Lerp(rootWorld, tipWorld, 0.52f) - Main.screenPosition;
        Vector2 tipScreen = tipWorld - Main.screenPosition;

        Main.spriteBatch.Draw(star, midScreen, null, EffectDrawing.Emission(cfg.ResolvedPrimary, 0.94f * env),
            angle, starOrig, new Vector2(len / star.Width, (12.0f * widthMult) / star.Height), SpriteEffects.None, 0f);
        Main.spriteBatch.Draw(star, midScreen, null, EffectDrawing.Emission(cfg.ResolvedCore, 0.98f * env),
            angle, starOrig, new Vector2((len * 0.90f) / star.Width, (4.4f * widthMult) / star.Height), SpriteEffects.None, 0f);
        Main.spriteBatch.Draw(star, tipScreen, null, EffectDrawing.Emission(cfg.ResolvedCore, 0.88f * env),
            angle + MathHelper.PiOver2, starOrig, new Vector2((48f * env) / star.Width, 2.6f / star.Height), SpriteEffects.None, 0f);
    }

    private static void DrawDaggerHand(
        Texture2D tex,
        Texture2D? glowTex,
        MeleeWeaponProfile? mp,
        DaggerProfile cfg,
        Vector2 worldPos,
        float angle,
        int dir,
        Color lightColor,
        float env)
    {
        bool flip = dir < 0;
        Vector2 grip = mp?.Grip ?? new Vector2(60f, 189f);
        float tipAngle = mp?.TipAngle ?? -0.7800f;
        Vector2 origin = new(grip.X, flip ? (tex.Height - grip.Y) : grip.Y);
        float drawRot = angle + (flip ? tipAngle : -tipAngle);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
        Vector2 screenPos = worldPos - Main.screenPosition;

        Main.EntitySpriteDraw(tex, screenPos, null, lightColor, drawRot, origin, cfg.DaggerVisualScale, fx);
        if (glowTex != null)
        {
            Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(cfg.ResolvedPrimary, 1.75f), drawRot, origin, cfg.DaggerVisualScale, fx);
            Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(cfg.ResolvedCore, 0.85f * env), drawRot, origin, cfg.DaggerVisualScale, fx);
        }
    }
}

public sealed class DaggerThrownProjectile : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    private const int TrailCap = 14;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;

    private enum DaggerState
    {
        Flying = 0,
        LodgedNpc = 1,
        Returning = 2
    }

    private DaggerState _state = DaggerState.Flying;
    private int _lodgedNpc = -1;
    private Vector2 _lodgedOffset;
    private int _stateAge;
    private int _tickTimer;
    private float _pentagramRot;
    private float _pulse01;

    public int SourceItemType => (int)Projectile.ai[0];
    private int DaggerSlotIndex => (int)Projectile.ai[1]; // 0 или 1
    public bool IsLodgedInNpc => _state == DaggerState.LodgedNpc;
    public int LodgedNpcIndex => _lodgedNpc;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1200;

    public override void SetDefaults()
    {
        Projectile.width = 16;
        Projectile.height = 16;
        Projectile.friendly = true;
        Projectile.DamageType = ModContent.GetInstance<DaggerDamageClass>();
        Projectile.penetrate = -1;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.extraUpdates = 1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = 180;
    }

    public override bool? CanDamage() => _state == DaggerState.Flying ? null : false;

    public void ConsumeForShadowExecution() => Projectile.Kill();

    private void BeginReturn()
    {
        if (_state == DaggerState.Returning)
            return;

        _state = DaggerState.Returning;
        _lodgedNpc = -1;
        _stateAge = 0;
        Projectile.tileCollide = false;
    }

    // Попал в тайл -> СРАЗУ возвращается к игроку!
    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        if (_state == DaggerState.Flying)
        {
            BeginReturn();
            Projectile.velocity = -oldVelocity * 0.45f;

            if (!Main.dedServ)
            {
                CustomDaggerWeapon? weapon = CustomDaggerWeapon.InstanceFor(SourceItemType);
                DaggerProfile cfg = weapon?.Dagger ?? new DaggerProfile();
                SoundEngine.PlaySound(SoundID.Dig with { Pitch = 0.35f, Volume = 0.65f }, Projectile.Center);
                EffectDrawing.SpawnParallaxNeedleWave(
                    Projectile.Center, 10, 6f, 18f, cfg.ResolvedPrimary, cfg.ResolvedCore, 0.89f, 6, 12, 0.90f,
                    coneAngle: oldVelocity.ToRotation() + MathHelper.Pi, coneSpread: 1.1f
                );
            }
        }
        return false;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, SourceItemType);

        if (_state == DaggerState.Flying && target.active && target.life > 0)
        {
            _state = DaggerState.LodgedNpc;
            _lodgedNpc = target.whoAmI;
            Vector2 rawOff = Projectile.Center - target.Center;
            // Если 2-й кинжал вонзился в того же врага, слегка разводим их для читаемого силуэта
            if (DaggerSlotIndex == 1)
                rawOff += new Vector2(12f, -10f);

            _lodgedOffset = Vector2.Clamp(
                rawOff,
                new Vector2(-target.width * 0.36f, -target.height * 0.36f),
                new Vector2(target.width * 0.36f, target.height * 0.36f)
            );
            _stateAge = 0;
            _tickTimer = 6;
            _pulse01 = 1f;
            Projectile.velocity = Vector2.Zero;
            Projectile.tileCollide = false;

            if (!Main.dedServ)
            {
                CustomDaggerWeapon? weapon = CustomDaggerWeapon.InstanceFor(SourceItemType);
                DaggerProfile cfg = weapon?.Dagger ?? new DaggerProfile();
                SoundEngine.PlaySound(SoundID.Item29 with { Pitch = DaggerSlotIndex == 1 ? 0.15f : -0.15f, Volume = 0.78f }, target.Center);
                EffectDrawing.SpawnParallaxNeedleWave(target.Center, 16, 8f, 26f, cfg.ResolvedPrimary, cfg.ResolvedCore, 0.89f, 8, 16, 1.15f);
                ParticleSystem.SpawnBurst(EffectDrawing.SanguineWhiteStarParticle, target.Center, 10, 3.5f, 12f, 0.65f, 1.25f);
            }
        }
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead)
        {
            Projectile.Kill();
            return;
        }

        CustomDaggerWeapon? weapon = CustomDaggerWeapon.InstanceFor(SourceItemType);
        DaggerProfile cfg = weapon?.Dagger ?? new DaggerProfile();

        if (_state == DaggerState.Flying && _stateAge == 0)
            Projectile.velocity *= 0.5f;

        _stateAge++;
        if (_pulse01 > 0f)
            _pulse01 = Math.Max(0f, _pulse01 - 0.03f);
        _pentagramRot += DaggerSlotIndex == 1 ? -0.028f : 0.024f;

        if (owner.HeldItem.type != SourceItemType && _state != DaggerState.Returning)
            BeginReturn();

        if (_state != DaggerState.Returning && !DaggerPlayer.IsWithinPlayerScreen(owner, Projectile.Center, extraMarginPx: 24f))
            BeginReturn();

        if (_state == DaggerState.Flying)
        {
            Projectile.timeLeft = 120;
            Projectile.velocity.Y = MathF.Min(14f, Projectile.velocity.Y + cfg.ThrowGravity * 0.25f);
            if (Projectile.velocity.LengthSquared() > 0.16f)
                Projectile.rotation = Projectile.velocity.ToRotation();

            int keep = Math.Min(_trailCount, TrailCap - 1);
            for (int i = keep; i > 0; i--)
                _trail[i] = _trail[i - 1];
            _trail[0] = Projectile.Center;
            _trailCount = keep + 1;

            if (!Main.dedServ && _stateAge % 3 == 0)
            {
                Lighting.AddLight(Projectile.Center, new Vector3(0.95f, 0.16f, 0.28f));
                ParticleSystem.Spawn(
                    EffectDrawing.SanguineCrimsonNeedleParticle,
                    Projectile.Center,
                    -Projectile.velocity * 0.25f + Main.rand.NextVector2Circular(1.5f, 1.5f),
                    scaleMult: 0.65f,
                    lifetimeOverride: 11
                );
            }
            return;
        }

        if (_state == DaggerState.LodgedNpc)
        {
            Projectile.timeLeft = 120;
            if (_lodgedNpc < 0 || _lodgedNpc >= Main.maxNPCs || _stateAge >= cfg.MaxNpcStickTicks * 2)
            {
                BeginReturn();
                return;
            }

            NPC target = Main.npc[_lodgedNpc];
            if (!target.active || target.friendly || target.dontTakeDamage || target.life <= 0)
            {
                BeginReturn();
                return;
            }

            Projectile.Center = target.Center + _lodgedOffset;
            owner.GetModPlayer<DaggerPlayer>().ReportLodgedNpcBuff(cfg.LodgedMoveSpeedBonus, cfg.LodgedLifeRegenPerSec);

            _tickTimer++;
            if (_tickTimer >= cfg.LodgedTickInterval * 2)
            {
                _tickTimer = 0;
                _pulse01 = 1f;

                if (Projectile.owner == Main.myPlayer)
                {
                    DamageClass dotClass = weapon?.LodgedTickDamageType ?? ModContent.GetInstance<DaggerDamageClass>();
                    // Если 2 кинжала сидят в одном враге, каждый тикает аккуратно (суммарно ~1.15x вместо перекоса)
                    int sameCount = owner.GetModPlayer<DaggerPlayer>().CountLodgedOnSameNpc(SourceItemType, _lodgedNpc);
                    float scale = sameCount >= 2 ? 0.65f : 1.0f;
                    int tickDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * cfg.LodgedTickDamageMultiplier * scale));
                    int critChance = (int)owner.GetTotalCritChance(dotClass);
                    bool crit = Main.rand.Next(100) < critChance;
                    int hitDir = target.Center.X >= owner.Center.X ? 1 : -1;
                    owner.ApplyDamageToNPC(target, tickDmg, 0.25f, hitDir, crit, dotClass);
                }

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item103 with { Pitch = 0.35f, Volume = 0.24f }, Projectile.Center);
                    ParticleSystem.SpawnBurst(EffectDrawing.SanguineCrimsonNeedleParticle, Projectile.Center, 3, 3f, 9f, 0.60f, 1.0f);
                }
            }

            if (!Main.dedServ && _stateAge % 8 == 0)
            {
                Lighting.AddLight(Projectile.Center, new Vector3(0.95f, 0.14f, 0.28f));
                float a = Main.rand.NextFloat(MathHelper.TwoPi);
                Vector2 rim = Projectile.Center + a.ToRotationVector2() * cfg.PentagramRadiusPx;
                ParticleSystem.Spawn(
                    Main.rand.NextBool(3) ? EffectDrawing.SanguineWhiteStarParticle : EffectDrawing.SanguineShadowWispParticle,
                    rim,
                    (Projectile.Center - rim).SafeNormalize(Vector2.Zero) * 2.2f,
                    scaleMult: 0.65f,
                    lifetimeOverride: 14
                );
            }
            return;
        }

        // Возврат к игроку (ускоренный при попадании в тайл или выходе за экран!)
        Projectile.timeLeft = 60;
        Vector2 toOwner = owner.MountedCenter - Projectile.Center;
        float dist = toOwner.Length();
        if (dist <= 32f)
        {
            Projectile.Kill();
            return;
        }

        Vector2 dir = toOwner / dist;
        Projectile.velocity = Vector2.Lerp(Projectile.velocity, dir * 20f, 0.32f);
        Projectile.rotation += 0.42f;

        int keepR = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keepR; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = Projectile.Center;
        _trailCount = keepR + 1;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        CustomDaggerWeapon? weapon = CustomDaggerWeapon.InstanceFor(SourceItemType);
        DaggerProfile cfg = weapon?.Dagger ?? new DaggerProfile();
        MeleeWeaponProfile? mp = weapon?.Profile;

        Texture2D tex = TextureAssets.Item[SourceItemType].Value;
        Texture2D? glowTex = !string.IsNullOrEmpty(mp?.BladeGlowTexture)
            ? EffectDrawing.Texture(mp.BladeGlowTexture).Value
            : null;

        if ((_state == DaggerState.Flying || _state == DaggerState.Returning) && _trailCount >= 2)
        {
            EffectDrawing.DrawSeamlessTaperedTrailMesh(
                Main.spriteBatch,
                headWorld: Projectile.Center,
                trailWorld: _trail.AsSpan(0, _trailCount),
                maxWidthPx: 14f,
                darkOutlineColor: cfg.ResolvedDark,
                primaryGlowColor: cfg.ResolvedPrimary,
                coreGlowColor: cfg.ResolvedCore,
                opacity: 0.90f,
                darkAlpha: 0.55f
            );
        }

        if (_state == DaggerState.LodgedNpc)
        {
            float appear = MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp(_stateAge / 14f, 0f, 1f));
            float radiusBoost = DaggerSlotIndex == 1 ? 1.24f : 1.0f;
            EffectDrawing.DrawOccultPentagram(
                Main.spriteBatch,
                worldCenter: Projectile.Center,
                radiusPx: cfg.PentagramRadiusPx * radiusBoost * appear,
                rotation: _pentagramRot,
                darkColor: cfg.ResolvedDark,
                primaryColor: cfg.ResolvedPrimary,
                coreColor: cfg.ResolvedCore,
                opacity: 0.95f * appear,
                pulse01: _pulse01
            );
        }

        bool flip = MathF.Cos(Projectile.rotation) < 0f;
        float tipAngle = mp?.TipAngle ?? -0.7800f;
        Vector2 origin = tex.Size() * 0.5f;
        float drawRot = Projectile.rotation + (flip ? tipAngle : -tipAngle);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
        Vector2 screenPos = Projectile.Center - Main.screenPosition;

        Main.EntitySpriteDraw(tex, screenPos, null, lightColor, drawRot, origin, cfg.DaggerVisualScale, fx);
        if (glowTex != null)
        {
            Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(cfg.ResolvedPrimary, 1.65f + 0.65f * _pulse01), drawRot, origin, cfg.DaggerVisualScale, fx);
            Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(cfg.ResolvedCore, 0.55f + 0.65f * _pulse01), drawRot, origin, cfg.DaggerVisualScale, fx);
        }

        return false;
    }
}

/// <summary>
/// ТЕНЕВАЯ КАЗНЬ ПАРНЫХ КИНЖАЛОВ (ЛКМ по 1 или 2 воткнутым кинжалам):
/// - Если цели 2 (SecondTargetNpc >= 0): игрок совершает 2 последовательных теневых прыжка и два 120° вертикальных удара!
/// - Если оба кинжала на 1 цели (IsDoubleDamageSingle): наносит ДВОЙНОЙ УРОН (2.0x) парным 120° разрубом!
/// - Остановка строго на ~150px от цели; КД 8с (4с при Graze + сохранение неуязвимости на ударе)!
/// </summary>
public sealed class DaggerShadowExecutionHoldout : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    private const int TrailCap = 14;
    private readonly Vector2[] _dashTrail = new Vector2[TrailCap];
    private int _dashTrailCount;

    private static readonly EffectDrawing.MinaBossPalette CrimsonShadowPalette = new(
        ObsidianVoid: new Color(12, 2, 8),
        DeepViolet: new Color(88, 6, 22),
        ArcaneViolet: new Color(216, 18, 48),
        AmuletRuby: new Color(255, 58, 92),
        AmuletGold: Color.White,
        EyeAmber: new Color(255, 198, 208),
        HotCore: Color.White
    );

    private enum ExecPhase
    {
        ShadowFlight = 0,
        VerticalSlash120 = 1
    }

    private int SourceItemType => (int)Projectile.ai[0];
    private int FirstTargetNpcIndex => (int)Projectile.ai[1];
    private int Flags => (int)Projectile.ai[2];
    private bool IsGraze => (Flags & 1) != 0;
    private bool IsDoubleDamageSingle => (Flags & 2) != 0;

    private int _activeTargetNpc = -1;
    private int _secondTargetNpc = -1;
    private bool _onSecondJump;

    private ExecPhase _phase = ExecPhase.ShadowFlight;
    private int _phaseTicks;
    private int _facing = 1;
    private int _approachSide = -1;
    private Vector2 _launchStartWorld;
    private int _launchPortalAge;
    private Vector2 _targetWorld;
    private float _flightAngle;
    private float _startSlashAngle;
    private float _slashAngle;
    private int _slashDuration = 16;
    private bool _strikeDelivered;

    public void ConfigureSecondTarget(int secondNpcWhoAmI)
    {
        _secondTargetNpc = secondNpcWhoAmI;
    }

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1400;

    public override void SetDefaults()
    {
        Projectile.width = 56;
        Projectile.height = 56;
        Projectile.friendly = true;
        Projectile.DamageType = ModContent.GetInstance<DaggerDamageClass>();
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = 60;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage()
    {
        if (_phase != ExecPhase.VerticalSlash120)
            return false;

        float t = _phaseTicks / (float)Math.Max(1, _slashDuration);
        return (t >= 0.12f && t <= 0.78f) ? null : false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (_phase != ExecPhase.VerticalSlash120)
            return false;

        Player owner = Main.player[Projectile.owner];
        CustomDaggerWeapon? weapon = CustomDaggerWeapon.InstanceFor(SourceItemType);
        DaggerProfile cfg = weapon?.Dagger ?? new DaggerProfile();

        Vector2 dir = _slashAngle.ToRotationVector2();
        float contact = 0f;
        return Collision.CheckAABBvLineCollision(
            targetHitbox.TopLeft(),
            targetHitbox.Size(),
            owner.MountedCenter - dir * 18f,
            owner.MountedCenter + dir * (cfg.ExecutionSlashLengthPx * 1.15f),
            80f,
            ref contact
        );
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        CustomDaggerWeapon? weapon = CustomDaggerWeapon.InstanceFor(SourceItemType);
        DaggerProfile cfg = weapon?.Dagger ?? new DaggerProfile();
        float doubleMult = IsDoubleDamageSingle ? 2.0f : 1.0f;
        modifiers.SourceDamage *= cfg.ExecutionDamageMultiplier * doubleMult * (IsGraze ? 1.15f : 1.0f);
        modifiers.ArmorPenetration += 16;
        modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, SourceItemType);
    }

    public override void OnKill(int timeLeft)
    {
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
        {
            var dp = owner.GetModPlayer<DaggerPlayer>();
            if (!IsGraze)
                dp.SetShadowForm(active: false, invulnerable: false);
            else
                dp.SetShadowForm(active: false, invulnerable: true, holdTicks: 2);
        }
    }

    private Vector2 ResolveCurrentTargetPos(Player owner)
    {
        if (_activeTargetNpc >= 0 && _activeTargetNpc < Main.maxNPCs)
        {
            NPC npc = Main.npc[_activeTargetNpc];
            if (npc.active && !npc.friendly && npc.life > 0)
            {
                _targetWorld = npc.Center;
                return _targetWorld;
            }
        }
        return _targetWorld != Vector2.Zero ? _targetWorld : (owner.MountedCenter + new Vector2(_facing * 150f, 0f));
    }

    private Vector2 ResolveStandoffPoint(Player owner, Vector2 targetWorld, float standoffPx)
    {
        return MeleeMotionHelper.FindSafeStandoffPosition(owner, targetWorld, _approachSide, standoffPx);
    }

    private void BeginFlightToNpc(Player owner, int npcWhoAmI, DaggerProfile cfg)
    {
        _activeTargetNpc = npcWhoAmI;
        _phase = ExecPhase.ShadowFlight;
        _phaseTicks = 0;
        _strikeDelivered = false;
        _dashTrailCount = 0;
        _launchStartWorld = owner.MountedCenter;
        _launchPortalAge = 0;

        _targetWorld = ResolveCurrentTargetPos(owner);
        _approachSide = owner.MountedCenter.X <= _targetWorld.X ? -1 : 1;
        _facing = -_approachSide;

        Vector2 standoff = ResolveStandoffPoint(owner, _targetWorld, cfg.ExecutionStandoffPx);
        _flightAngle = (standoff - owner.MountedCenter).SafeNormalize(new Vector2(_facing, 0f)).ToRotation();
        _slashDuration = IsGraze ? 11 : 15;
        Projectile.ResetLocalNPCHitImmunity();

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item71 with { Pitch = IsGraze ? 0.55f : (_onSecondJump ? 0.42f : 0.25f), Volume = 0.92f }, owner.MountedCenter);
            EffectDrawing.SpawnParallaxNeedleWave(
                _launchStartWorld, 20, 10f, 34f, cfg.ResolvedPrimary, cfg.ResolvedCore,
                0.89f, 8, 16, 1.25f, coneAngle: _flightAngle + MathHelper.Pi, coneSpread: 1.0f
            );
        }
    }

    private bool HasValidSecondTarget()
    {
        return !_onSecondJump && _secondTargetNpc >= 0 && _secondTargetNpc < Main.maxNPCs
            && Main.npc[_secondTargetNpc].active
            && !Main.npc[_secondTargetNpc].friendly
            && !Main.npc[_secondTargetNpc].dontTakeDamage
            && Main.npc[_secondTargetNpc].life > 0;
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed)
        {
            Projectile.Kill();
            return;
        }

        CustomDaggerWeapon? weapon = CustomDaggerWeapon.InstanceFor(SourceItemType);
        DaggerProfile cfg = weapon?.Dagger ?? new DaggerProfile();
        var dp = owner.GetModPlayer<DaggerPlayer>();

        Projectile.timeLeft = 6;
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;
        owner.GetModPlayer<DaggerPlayer>().NotifyActiveAttack(14);
        _launchPortalAge++;

        if (_activeTargetNpc < 0 && _phase == ExecPhase.ShadowFlight && _phaseTicks == 0)
            BeginFlightToNpc(owner, FirstTargetNpcIndex, cfg);

        _phaseTicks++;

        // ФАЗА 1: НЕУЯЗВИМЫЙ ПРОЛЁТ В ОБЛИКЕ ТЕНИ НА ~150PX ОТ ЦЕЛИ
        if (_phase == ExecPhase.ShadowFlight)
        {
            dp.SetShadowForm(active: true, invulnerable: true, holdTicks: 4);

            Vector2 targetCenter = ResolveCurrentTargetPos(owner);
            Vector2 standoffWorld = ResolveStandoffPoint(owner, targetCenter, cfg.ExecutionStandoffPx);
            Vector2 toStandoff = standoffWorld - owner.MountedCenter;
            float dist = toStandoff.Length();
            float speed = IsGraze ? cfg.GrazeShadowFlightSpeed : cfg.ShadowFlightSpeed;

            if (dist > 4f)
                _flightAngle = toStandoff.ToRotation();

            _facing = targetCenter.X >= standoffWorld.X ? 1 : -1;
            owner.ChangeDir(_facing);

            float step = MathF.Min(dist, speed);
            Vector2 move = toStandoff.SafeNormalize(Vector2.Zero) * step;
            var moveRes = MeleeMotionHelper.SafeStepMove(owner, move, fallThroughPlatforms: true, stopOnFirstCollision: false, zeroBlockedVelocity: true);
            owner.velocity = new Vector2(moveRes.HitWallX ? 0f : move.X * 0.18f, moveRes.HitWallY ? 0f : move.Y * 0.18f);
            Projectile.Center = owner.MountedCenter;

            int keep = Math.Min(_dashTrailCount, TrailCap - 1);
            for (int i = keep; i > 0; i--)
                _dashTrail[i] = _dashTrail[i - 1];
            _dashTrail[0] = owner.MountedCenter;
            _dashTrailCount = keep + 1;

            if (!Main.dedServ)
            {
                ParticleSystem.Spawn(
                    _phaseTicks % 2 == 0 ? EffectDrawing.SanguineShadowWispParticle : EffectDrawing.SanguineCrimsonNeedleParticle,
                    owner.MountedCenter + Main.rand.NextVector2Circular(12f, 16f),
                    -move * 0.20f + Main.rand.NextVector2Circular(2.5f, 2.5f),
                    scaleMult: Main.rand.NextFloat(0.85f, 1.45f),
                    lifetimeOverride: 15
                );
            }

            if (dist <= 28f || _phaseTicks >= (IsGraze ? 10 : 14) || moveRes.ActualDelta.LengthSquared() < 1.5f)
            {
                // Без телепорта сквозь стены — мягко доводим микрошагами до standoffWorld если путь свободен
                MeleeMotionHelper.SafeStepMove(owner, standoffWorld - owner.MountedCenter, fallThroughPlatforms: true, stopOnFirstCollision: true, zeroBlockedVelocity: true);

                _facing = targetCenter.X >= owner.MountedCenter.X ? 1 : -1;
                float forward = _facing > 0 ? 0f : MathHelper.Pi;
                _startSlashAngle = forward + (-1.36f) * _facing;
                _slashAngle = _startSlashAngle;

                _phase = ExecPhase.VerticalSlash120;
                _phaseTicks = 0;
                owner.velocity = new Vector2(-_facing * 1.8f, -2.2f);
                owner.fallStart = (int)(owner.position.Y / 16f);

                if (!Main.dedServ)
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.25f, Volume = 1.0f }, owner.MountedCenter);
            }
            return;
        }

        // ФАЗА 2: НЕОТВРАТИМЫЙ 120° ВЕРТИКАЛЬНЫЙ РАЗРУБ (+ 2-й ПРЫЖОК ПРИ 2 РАЗНЫХ ЦЕЛЯХ!)
        float t = MathHelper.Clamp(_phaseTicks / (float)Math.Max(1, _slashDuration), 0f, 1f);
        float cutEase = MathHelper.Clamp(t / 0.66f, 0f, 1f);
        float curved = 1f - MathF.Pow(1f - cutEase, 2.85f);

        float forwardAng = _facing > 0 ? 0f : MathHelper.Pi;
        const float startOff = -1.36f;
        float endOff = startOff + cfg.ExecutionArcRadians;
        _slashAngle = forwardAng + MathHelper.Lerp(startOff, endOff, curved) * _facing;

        owner.ChangeDir(_facing);
        owner.velocity *= 0.88f;
        Projectile.Center = owner.MountedCenter;
        Projectile.rotation = _slashAngle;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _slashAngle - MathHelper.PiOver2);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, _slashAngle - MathHelper.PiOver2 - 0.14f * _facing);

        int strikeTick = IsGraze ? 3 : 4;
        if (!_strikeDelivered && _phaseTicks == strikeTick)
        {
            _strikeDelivered = true;
            bool willChainSecond = HasValidSecondTarget();

            if (IsGraze || willChainSecond)
            {
                dp.GrantPostStrikeGrazeInvuln(_slashDuration - _phaseTicks + (IsGraze ? cfg.GrazePostStrikeInvulnTicks : 6));
            }
            else
            {
                dp.SetShadowForm(active: false, invulnerable: false);
            }

            Vector2 impactPos = ResolveCurrentTargetPos(owner);

            if (Projectile.owner == Main.myPlayer && _activeTargetNpc >= 0 && _activeTargetNpc < Main.maxNPCs)
            {
                NPC target = Main.npc[_activeTargetNpc];
                if (target.active && !target.friendly && !target.dontTakeDamage && target.life > 0)
                {
                    float doubleMult = IsDoubleDamageSingle ? 2.0f : 1.0f;
                    int execDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * cfg.ExecutionDamageMultiplier * doubleMult * (IsGraze ? 1.15f : 1.0f)));
                    owner.ApplyDamageToNPC(target, execDmg, Projectile.knockBack * 1.6f, _facing, crit: true, ModContent.GetInstance<DaggerDamageClass>());
                    Projectile.localNPCImmunity[target.whoAmI] = -1;
                    impactPos = target.Center;

                    if (IsDoubleDamageSingle && !Main.dedServ)
                        CombatText.NewText(target.Hitbox, cfg.ResolvedCore, "TWIN EXECUTION ×2!", dramatic: true);
                }
            }

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item14 with { Pitch = IsDoubleDamageSingle ? 0.05f : 0.20f, Volume = 0.85f }, impactPos);
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.35f, Volume = 0.95f }, impactPos);

                int burstBoost = IsDoubleDamageSingle ? 12 : 0;
                EffectDrawing.SpawnParallaxNeedleWave(impactPos, 30 + burstBoost, 12f, 46f, cfg.ResolvedPrimary, cfg.ResolvedCore, 0.89f, 10, 20, IsDoubleDamageSingle ? 1.62f : 1.48f);
                EffectDrawing.SpawnParallaxNeedleWave(impactPos, 20, 9f, 34f, cfg.ResolvedDark, cfg.ResolvedPrimary, 0.89f, 9, 18, 1.30f);
                ParticleSystem.SpawnBurst(EffectDrawing.SanguineWhiteStarParticle, impactPos, 24 + burstBoost, 4.5f, 18f, 0.80f, 1.65f);
                ParticleSystem.SpawnBurst(EffectDrawing.SanguineCrimsonNeedleParticle, impactPos, 26 + burstBoost, 6.0f, 20f, 0.75f, 1.50f);
                ParticleSystem.SpawnBurst(EffectDrawing.SanguineShadowWispParticle, impactPos, 14, 2.5f, 10f, 0.85f, 1.60f);

                if (Projectile.owner == Main.myPlayer)
                {
                    Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                        impactPos, new Vector2(_facing * 0.45f, 0.88f), IsDoubleDamageSingle ? 8.2f : (IsGraze ? 7.5f : 6.2f), 10f, 11, 950f
                    ));
                }
            }
        }
        else if (IsGraze)
        {
            dp.SetShadowForm(active: _phaseTicks < _slashDuration - 2, invulnerable: true, holdTicks: 4);
        }

        if (!Main.dedServ && _phaseTicks <= _slashDuration - 3)
        {
            Vector2 arcPt = owner.MountedCenter + _slashAngle.ToRotationVector2() * (cfg.ExecutionSlashLengthPx * Main.rand.NextFloat(0.68f, 1.05f));
            ParticleSystem.Spawn(
                Main.rand.NextBool(2) ? EffectDrawing.SanguineWhiteStarParticle : EffectDrawing.SanguineCrimsonNeedleParticle,
                arcPt,
                new Vector2(-MathF.Sin(_slashAngle), MathF.Cos(_slashAngle)) * _facing * Main.rand.NextFloat(6f, 14f),
                scaleMult: Main.rand.NextFloat(0.75f, 1.35f),
                lifetimeOverride: 15
            );
        }

        // Если пора перейти ко ВТОРОМУ прыжку (2 разные цели!) — запускаем сразу после пика первого удара!
        if (_strikeDelivered && HasValidSecondTarget() && _phaseTicks >= strikeTick + 4)
        {
            _onSecondJump = true;
            BeginFlightToNpc(owner, _secondTargetNpc, cfg);
            return;
        }

        if (_phaseTicks >= _slashDuration)
            Projectile.Kill();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        CustomDaggerWeapon? weapon = CustomDaggerWeapon.InstanceFor(SourceItemType);
        DaggerProfile cfg = weapon?.Dagger ?? new DaggerProfile();
        MeleeWeaponProfile? mp = weapon?.Profile;
        Player owner = Main.player[Projectile.owner];

        if (_launchPortalAge < 22)
        {
            EffectDrawing.DrawMinaDashLaunchPortal(
                Main.spriteBatch,
                worldOrigin: _launchStartWorld,
                dashAngle: _flightAngle,
                progress: _launchPortalAge / 22f,
                seed: Projectile.identity * 4.1f + (_onSecondJump ? 13.7f : 0f),
                isSuddenStrike: IsGraze || IsDoubleDamageSingle,
                palette: CrimsonShadowPalette
            );
        }

        if (_dashTrailCount >= 2)
        {
            float trailFade = _phase == ExecPhase.ShadowFlight
                ? 1f
                : Math.Max(0f, 1f - (_phaseTicks / (float)Math.Max(1, _slashDuration)));
            if (trailFade > 0.02f)
            {
                EffectDrawing.DrawSeamlessTaperedTrailMesh(
                    Main.spriteBatch,
                    headWorld: _dashTrail[0],
                    trailWorld: _dashTrail.AsSpan(0, _dashTrailCount),
                    maxWidthPx: (IsGraze || IsDoubleDamageSingle) ? 46f : 38f,
                    darkOutlineColor: cfg.ResolvedDark,
                    primaryGlowColor: cfg.ResolvedPrimary,
                    coreGlowColor: cfg.ResolvedCore,
                    opacity: 0.92f * trailFade,
                    darkAlpha: 0.72f
                );
            }
        }

        if (_phase == ExecPhase.ShadowFlight)
        {
            EffectDrawing.DrawShadowWraithAfterimage(
                Main.spriteBatch,
                owner.MountedCenter,
                _flightAngle,
                cfg.ResolvedDark,
                cfg.ResolvedPrimary,
                cfg.ResolvedCore,
                opacity: 0.96f
            );
            return false;
        }

        float t = MathHelper.Clamp(_phaseTicks / (float)Math.Max(1, _slashDuration), 0f, 1f);
        float fade = t < 0.58f ? 1f : 1f - ((t - 0.58f) / 0.42f);
        float slashLen = cfg.ExecutionSlashLengthPx * (IsDoubleDamageSingle ? 1.24f : (IsGraze ? 1.12f : 1.0f));
        float swept = Math.Clamp(MathF.Abs(MathHelper.WrapAngle(_slashAngle - _startSlashAngle)), 0.45f, cfg.ExecutionArcRadians);

        EffectDrawing.DrawCrimsonShadowSweep(
            Main.spriteBatch,
            pivotWorld: owner.MountedCenter,
            radiusPx: slashLen * 1.15f,
            currentAngle: _slashAngle,
            swingDirection: _facing,
            arcLengthRadians: swept,
            ellipseRotation: 0f,
            scaleY: 1.0f,
            opacity: fade,
            innerStrength: 0.34f,
            seed: Projectile.identity * 4.9f,
            voidColor: cfg.ResolvedDark,
            crimsonColor: cfg.ResolvedPrimary,
            coreColor: cfg.ResolvedCore
        );

        // При двойной казни по одной цели — второй параллельный сияющий дуговой разрез!
        if (IsDoubleDamageSingle)
        {
            EffectDrawing.DrawCrimsonShadowSweep(
                Main.spriteBatch,
                pivotWorld: owner.MountedCenter + new Vector2(_facing * 12f, -8f),
                radiusPx: slashLen * 1.06f,
                currentAngle: _slashAngle - 0.14f * _facing,
                swingDirection: _facing,
                arcLengthRadians: swept * 0.92f,
                ellipseRotation: 0f,
                scaleY: 0.94f,
                opacity: fade * 0.92f,
                innerStrength: 0.25f,
                seed: Projectile.identity * 9.7f,
                voidColor: cfg.ResolvedDark,
                crimsonColor: cfg.ResolvedCore,
                coreColor: cfg.ResolvedPrimary
            );
        }

        if (_strikeDelivered)
        {
            float impT = MathHelper.Clamp((_phaseTicks - (IsGraze ? 3 : 4)) / (float)Math.Max(1, _slashDuration - 3), 0f, 1f);
            EffectDrawing.DrawSharpCrossFlare(
                screenPos: _targetWorld - Main.screenPosition,
                forwardRotation: _slashAngle,
                progress: impT,
                maxLengthPx: IsDoubleDamageSingle ? 360f : (IsGraze ? 320f : 265f),
                maxThicknessPx: IsDoubleDamageSingle ? 28f : (IsGraze ? 26f : 22f),
                darkColor: cfg.ResolvedDark,
                glowColor: cfg.ResolvedPrimary,
                coreColor: cfg.ResolvedCore,
                opacity: 1f - impT * impT,
                crossRatio: IsDoubleDamageSingle ? 0.85f : 0.52f
            );
        }

        Texture2D tex = TextureAssets.Item[SourceItemType].Value;
        Texture2D? glowTex = !string.IsNullOrEmpty(mp?.BladeGlowTexture)
            ? EffectDrawing.Texture(mp.BladeGlowTexture).Value
            : null;

        bool flip = _facing < 0;
        Vector2 grip = mp?.Grip ?? new Vector2(60f, 189f);
        float tipAngle = mp?.TipAngle ?? -0.7800f;
        Vector2 origin = new(grip.X, flip ? (tex.Height - grip.Y) : grip.Y);
        float drawRot = _slashAngle + (flip ? tipAngle : -tipAngle);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
        Vector2 screenPos = owner.MountedCenter - Main.screenPosition;
        float handScale = cfg.DaggerVisualScale * 1.15f;

        Main.EntitySpriteDraw(tex, screenPos, null, Color.White, drawRot, origin, handScale, fx);
        if (glowTex != null)
        {
            Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(cfg.ResolvedPrimary, 2.0f), drawRot, origin, handScale, fx);
            Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(cfg.ResolvedCore, 1.10f * fade), drawRot, origin, handScale, fx);
        }

        return false;
    }
}

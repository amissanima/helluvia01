#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Items;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Projectiles.Weapons;

/// <summary>
/// Ультимативный разряд God of Lightning:
/// - Бьёт объёмной параллаксной сине-белой молнией от лука и Z-глубины в точку прицела;
/// - Магнитится к ближайшей цели рядом с курсором;
/// - При полном заряде (2с) поражает ВСЕХ врагов в радиусе 800px цепной молнией на 60% урона
///   и устраивает AAA-штормовой взрыв (куча частиц, молний, вспышка, свет, PixelSort)!
/// </summary>
public sealed class GodOfLightningStrike : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private readonly List<Vector2> _chainTargetsWorld = new(24);
    private Vector2 _muzzleStartWorld;
    private Vector2 _impactWorld;
    private Vector2 _spawnCameraCenter;
    private bool _initialized;
    private bool _isFullCharge;
    private int _age;
    private int _maxLife = 34;
    private float _seed;

    private Vector2 AimCursorWorld => new(Projectile.ai[0], Projectile.ai[1]);
    private int SourceItemType => Math.Abs((int)Projectile.ai[2]);
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 3800;
    }

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 36;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => false;

    public override void AI()
    {
        if (!_initialized)
            InitializeStrike();

        _age++;

        if (!Main.dedServ)
        {
            float p = Math.Clamp(_age / (float)_maxLife, 0f, 1f);
            float fade = MathF.Pow(1f - p, 1.35f);
            Vector3 stormLight = new Vector3(0.65f, 1.35f, 2.25f) * (_isFullCharge ? 1.45f : 0.85f) * fade;
            Lighting.AddLight(_impactWorld, stormLight);

            // Яркий свет вдоль всего основного разряда и цепных узлов
            for (int i = 0; i <= 5; i++)
                Lighting.AddLight(Vector2.Lerp(_muzzleStartWorld, _impactWorld, i / 5f), stormLight * 0.65f);

            int maxLights = Math.Min(_chainTargetsWorld.Count, 8);
            for (int i = 0; i < maxLights; i++)
                Lighting.AddLight(_chainTargetsWorld[i], stormLight * 0.72f);
        }
    }

    private void InitializeStrike()
    {
        _initialized = true;
        _isFullCharge = Projectile.ai[2] > 0f;
        _seed = Projectile.identity * 29.13f + Main.GameUpdateCount * 0.17f;
        _spawnCameraCenter = Main.screenPosition + new Vector2(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);

        BowWeaponProfile? prof = Profile;
        LightningBowChargeProfile cfg = prof?.LightningCharge ?? new LightningBowChargeProfile();
        _maxLife = _isFullCharge ? cfg.StrikeDurationTicks : Math.Max(16, cfg.StrikeDurationTicks / 2);
        Projectile.timeLeft = _maxLife;

        Player owner = Main.player[Projectile.owner];
        Vector2 aimDir = Projectile.velocity.SafeNormalize(new Vector2(owner.active ? owner.direction : 1, 0f));
        _muzzleStartWorld = owner.active && !owner.dead
            ? CustomBowWeapon.GetPlayerVisualAnchor(owner) + aimDir * (prof?.MuzzleForwardOffset ?? 24f)
            : Projectile.Center;

        // Ограничиваем точку удара максимальным ренджем
        Vector2 cursor = AimCursorWorld;
        Vector2 toCursor = cursor - _muzzleStartWorld;
        if (toCursor.LengthSquared() > cfg.MaxStrikeRangePx * cfg.MaxStrikeRangePx)
            cursor = _muzzleStartWorld + toCursor.SafeNormalize(aimDir) * cfg.MaxStrikeRangePx;

        // Магнит к ближайшей цели рядом с точкой прицела!
        NPC? primaryTarget = FindNearestEnemy(cursor, cfg.MagnetRadiusPx);
        _impactWorld = primaryTarget != null ? primaryTarget.Center : cursor;
        Projectile.Center = _impactWorld;

        _chainTargetsWorld.Clear();
        int primaryWhoAmI = primaryTarget?.whoAmI ?? -1;

        // Наносим урон основной цели и цепной молнией ВСЕМ целям в радиусе 800px (60% урона)!
        if (Projectile.owner == Main.myPlayer && owner.active)
        {
            int critChance = (int)owner.GetTotalCritChance(DamageClass.Ranged);
            int chainDamage = Math.Max(1, (int)MathF.Round(Projectile.damage * cfg.ChainDamageRatio));
            float chainRadius = _isFullCharge ? cfg.ChainRadiusPx : cfg.ChainRadiusPx * 0.42f;
            float chainRadiusSq = chainRadius * chainRadius;

            if (primaryTarget != null)
            {
                bool crit = Main.rand.Next(100) < critChance;
                int hitDir = primaryTarget.Center.X >= _muzzleStartWorld.X ? 1 : -1;
                owner.ApplyDamageToNPC(primaryTarget, Projectile.damage, Projectile.knockBack, hitDir, crit, DamageClass.Ranged);
            }

            // Бьём ВСЕХ остальных врагов в радиусе 800px цепной молнией на 60% урона!
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                if (i == primaryWhoAmI)
                    continue;

                NPC npc = Main.npc[i];
                if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0 || !npc.CanBeChasedBy())
                    continue;

                Vector2 closest = Vector2.Clamp(_impactWorld, npc.Hitbox.TopLeft(), npc.Hitbox.BottomRight());
                if (Vector2.DistanceSquared(_impactWorld, closest) > chainRadiusSq)
                    continue;

                bool crit = Main.rand.Next(100) < critChance;
                int hitDir = npc.Center.X >= _impactWorld.X ? 1 : -1;
                owner.ApplyDamageToNPC(npc, chainDamage, Projectile.knockBack * 0.55f, hitDir, crit, DamageClass.Ranged);
                _chainTargetsWorld.Add(npc.Center);
            }
        }

        if (Main.dedServ)
            return;

        // AAA звуковой и визуальный взрыв молнии!
        float screenScale = prof?.ScreenEffectScale ?? 1.0f;
        float strikeAngle = (_impactWorld - _muzzleStartWorld).ToRotation();

        if (_isFullCharge)
        {
            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.20f, Volume = 1.0f }, _impactWorld);
            SoundEngine.PlaySound(SoundID.Thunder with { Pitch = 0.08f, Volume = 0.95f }, _impactWorld);
            SoundEngine.PlaySound(SoundID.Item14 with { Pitch = 0.25f, Volume = 0.85f }, _impactWorld);

            // Массивный штормовой выброс частиц + ParallaxNeedle (синий + ослепительно белый!)
            EffectDrawing.SpawnParallaxNeedleWave(
                _impactWorld,
                count: 58,
                minSpeed: 18f,
                maxSpeed: 58f,
                glowColor: new Color(56, 178, 255),
                coreColor: Color.White,
                drag: 0.90f,
                minLife: 14,
                maxLife: 28,
                lengthScale: 1.75f
            );
            EffectDrawing.SpawnParallaxNeedleWave(
                _impactWorld,
                count: 26,
                minSpeed: 24f,
                maxSpeed: 68f,
                glowColor: new Color(185, 240, 255),
                coreColor: Color.White,
                drag: 0.92f,
                minLife: 10,
                maxLife: 20,
                lengthScale: 2.0f
            );

            ParticleSystem.SpawnBurst(EffectDrawing.StormStarParticle, _impactWorld, 20, 4f, 17f, 1.35f, 2.55f);
            ParticleSystem.SpawnBurst(EffectDrawing.StormNeedleParticle, _impactWorld, 34, 8f, 26f, 1.15f, 2.05f);
            ParticleSystem.SpawnBurst(EffectDrawing.StormOrbParticle, _impactWorld, 16, 3f, 13f, 1.1f, 2.1f);
            ParticleSystem.Spawn(EffectDrawing.StormRingParticle, _impactWorld, Vector2.Zero, scaleMult: 2.6f, lifetimeOverride: 18);

            // Вспышки на каждой поражённой цепью цели
            for (int i = 0; i < _chainTargetsWorld.Count; i++)
            {
                Vector2 cPos = _chainTargetsWorld[i];
                ParticleSystem.SpawnBurst(EffectDrawing.StormStarParticle, cPos, 6, 2.5f, 9f, 0.95f, 1.65f);
                ParticleSystem.SpawnBurst(EffectDrawing.StormNeedleParticle, cPos, 10, 5f, 15f, 0.85f, 1.4f);
            }

            // Отдача и дульная вспышка на луке
            EffectDrawing.SpawnParallaxNeedleWave(
                _muzzleStartWorld,
                count: 22,
                minSpeed: 12f,
                maxSpeed: 34f,
                glowColor: new Color(64, 188, 255),
                coreColor: Color.White,
                drag: 0.90f,
                minLife: 9,
                maxLife: 18,
                lengthScale: 1.35f,
                coneAngle: strikeAngle + MathHelper.Pi,
                coneSpread: 1.05f
            );

            // Все AAA-экранные эффекты — строго через WeaponScreenEffectSystem!
            WeaponScreenEffectSystem.TriggerImpactFrame(owner, _impactWorld, ticks: 3, withDesaturate: false, item: owner.HeldItem, weaponBaseScale: screenScale);
            WeaponScreenEffectSystem.RequestSoftScreenFlash(owner, new Color(110, 212, 255), peakAlpha: 0.30f, fadeInTicks: 1, fadeOutTicks: 13, worldCenter: _impactWorld, item: owner.HeldItem, weaponBaseScale: screenScale);
            WeaponScreenEffectSystem.TriggerFisheye(owner, _impactWorld, strength: -0.58f, radius: 0.96f, decay: 0.14f, item: owner.HeldItem, weaponBaseScale: screenScale);
            WeaponScreenEffectSystem.TriggerPixelSort(owner, _impactWorld, strength: 0.90f, angle: strikeAngle, threshold: 0.10f, streakLength: 0.30f, decay: 0.15f, item: owner.HeldItem, weaponBaseScale: screenScale);
            WeaponScreenEffectSystem.AddCameraPunch(owner, _impactWorld, strikeAngle.ToRotationVector2(), strength: 13.5f, vibrationCycles: 12f, frames: 16, distanceFalloff: 1800f, uniqueId: "GodOfLightningBlast", item: owner.HeldItem, weaponBaseScale: screenScale);
        }
        else
        {
            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.28f, Volume = 0.72f }, _impactWorld);
            EffectDrawing.SpawnParallaxNeedleWave(_impactWorld, 18, 10f, 30f, new Color(64, 188, 255), Color.White, 0.89f, 9, 16, 1.2f);
            ParticleSystem.SpawnBurst(EffectDrawing.StormNeedleParticle, _impactWorld, 12, 4f, 14f, 0.85f, 1.35f);
            WeaponScreenEffectSystem.TriggerFisheye(owner, _impactWorld, strength: -0.18f, radius: 0.45f, decay: 0.20f, item: owner.HeldItem, weaponBaseScale: screenScale);
        }
    }

    private static NPC? FindNearestEnemy(Vector2 point, float maxRadius)
    {
        NPC? best = null;
        float bestDistSq = maxRadius * maxRadius;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0 || !npc.CanBeChasedBy())
                continue;

            Vector2 closest = Vector2.Clamp(point, npc.Hitbox.TopLeft(), npc.Hitbox.BottomRight());
            float dSq = Vector2.DistanceSquared(point, closest);
            if (dSq < bestDistSq)
            {
                bestDistSq = dSq;
                best = npc;
            }
        }

        return best;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (!_initialized)
            return false;

        float p = Math.Clamp(_age / (float)_maxLife, 0f, 1f);
        EffectDrawing.DrawGodOfLightningStrike(
            sb: Main.spriteBatch,
            muzzleWorld: _muzzleStartWorld,
            impactWorld: _impactWorld,
            chainTargetsWorld: _chainTargetsWorld,
            parallaxAnchorWorld: _spawnCameraCenter,
            lifeProgress: p,
            isFullCharge: _isFullCharge,
            seed: _seed,
            ageTicks: _age,
            transformMatrix: Main.GameViewMatrix.TransformationMatrix
        );

        return false;
    }
}

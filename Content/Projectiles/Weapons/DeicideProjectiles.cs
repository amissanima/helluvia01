#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Buffs;
using helluvia01.Content.DamageClasses;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Projectiles.Weapons;

/// <summary>
/// Алый молниевый выстрел Deicide (Удары 7 и 8, либо ранний финишер после Удара 3):
/// компактный тайловый хитбокс 24×24 (не цепляет склоны земли) + непрерывный 68px swept-чек врагов!
/// </summary>
public sealed class DeicidePlasmaBlast : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private const int TrailCap = 16;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;
    private float _seed;
    private bool _init;
    private bool _detonated;
    private Vector2 _prevCenter;
    private bool _hasPrevCenter;

    private bool IsFullComboCrit => Projectile.ai[0] > 0.5f;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2000;
    }

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.penetrate = 3;
        Projectile.timeLeft = 75;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.extraUpdates = 2;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 10;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Rectangle expanded = projHitbox;
        expanded.Inflate(20, 20);
        if (expanded.Intersects(targetHitbox))
            return true;
        if (_hasPrevCenter && SweptCollisionHelper.CheckSegmentHitbox(_prevCenter, Projectile.Center, 68f, targetHitbox))
            return true;
        return false;
    }

    public override void AI()
    {
        _prevCenter = Projectile.Center;
        _hasPrevCenter = true;

        if (!_init)
        {
            _init = true;
            _seed = Projectile.identity * 19.7f + 3.1f;
        }

        if (Projectile.velocity.LengthSquared() > 0.5f)
            Projectile.rotation = Projectile.velocity.ToRotation();

        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = Projectile.Center;
        _trailCount = keep + 1;

        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, new Vector3(1.42f, 0.10f, 0.16f));
            if (Main.rand.NextBool(2))
            {
                ParticleSystem.Spawn(
                    Main.rand.NextBool(2) ? EffectDrawing.DeicidePlasmaSparkParticle : EffectDrawing.DeicideVoidEmberParticle,
                    Projectile.Center + Main.rand.NextVector2Circular(16f, 16f),
                    -Projectile.velocity * 0.14f + Main.rand.NextVector2Circular(3.2f, 3.2f),
                    scaleMult: Main.rand.NextFloat(0.75f, 1.45f),
                    lifetimeOverride: 14
                );
            }
        }
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (IsFullComboCrit)
            modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (!Main.dedServ)
            EffectDrawing.SpawnDeicideSlashHit(target.Center, Projectile.rotation);

        if (Projectile.penetrate <= 1)
            Detonate(target.Center, target.whoAmI);
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        Detonate(Projectile.Center, -1);
        return true;
    }

    public override void OnKill(int timeLeft)
    {
        Detonate(Projectile.Center, -1);
    }

    private void Detonate(Vector2 epicenter, int directHitNpc)
    {
        if (_detonated)
            return;
        _detonated = true;

        const float radius = 425f;
        const float radiusSq = radius * radius;
        Player owner = Main.player[Projectile.owner];

        if (Projectile.owner == Main.myPlayer && owner.active)
        {
            int blastDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 1.15f));
            int critChance = (int)owner.GetTotalCritChance<OccultDamageClass>();
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                if (i == directHitNpc) continue;
                NPC npc = Main.npc[i];
                if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                    continue;
                Vector2 closest = Vector2.Clamp(epicenter, npc.Hitbox.TopLeft(), npc.Hitbox.BottomRight());
                if (Vector2.DistanceSquared(epicenter, closest) > radiusSq)
                    continue;

                bool crit = IsFullComboCrit || Main.rand.Next(100) < critChance;
                int hitDir = npc.Center.X >= epicenter.X ? 1 : -1;
                owner.ApplyDamageToNPC(npc, blastDmg, Projectile.knockBack * 1.4f, hitDir, crit, ModContent.GetInstance<OccultDamageClass>());
            }
        }

        if (Main.dedServ)
            return;

        SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.30f, Volume = 0.96f }, epicenter);
        SoundEngine.PlaySound(SoundID.DD2_ExplosiveTrapExplode with { Pitch = -0.15f, Volume = 0.88f }, epicenter);
        EffectDrawing.SpawnDeicidePlasmaDetonation(epicenter, radius);

        if (Projectile.owner == Main.myPlayer && owner.active)
        {
            WeaponScreenEffectSystem.TriggerFisheye(owner, epicenter, -0.28f, 0.78f, 0.16f, owner.HeldItem, 1.0f);
            WeaponScreenEffectSystem.TriggerPixelSort(owner, epicenter, 0.56f, Projectile.rotation, 0.10f, 0.22f, 0.16f, owner.HeldItem, 1.0f);
            WeaponScreenEffectSystem.AddCameraPunch(owner, epicenter, -Projectile.rotation.ToRotationVector2(), 7.8f, 11f, 8, 1500f, "DeicideBlast", owner.HeldItem, 1.0f);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        EffectDrawing.DrawDeicideCrimsonLightningShot(
            Main.spriteBatch,
            _trail.AsSpan(0, _trailCount),
            Projectile.Center,
            Projectile.rotation,
            scale: 1.25f,
            _seed,
            Main.GameViewMatrix.TransformationMatrix
        );
        return false;
    }
}

/// <summary>
/// Быстрые 360°-стрелы Deicide (Удар 10A):
/// - Автоматически наводятся к ближайшему врагу по своей траектории (с приоритетом целей по курсу полёта!);
/// - При попадании взрываются (175px) и накладывают Чёрное Пламя на 5 сек (высокий DOT со скейлом от RangedDamage)!
/// </summary>
public sealed class DeicideRapid360Bolt : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private const int TrailCap = 12;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;
    private int _age;
    private float _seed;
    private bool _init;
    private bool _exploded;
    private Vector2 _prevCenter;
    private bool _hasPrevCenter;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1800;
    }

    public override void SetDefaults()
    {
        Projectile.width = 22;
        Projectile.height = 22;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.penetrate = 1;
        Projectile.timeLeft = 105;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.extraUpdates = 2;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 10;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (projHitbox.Intersects(targetHitbox))
            return true;
        if (_hasPrevCenter && SweptCollisionHelper.CheckSegmentHitbox(_prevCenter, Projectile.Center, 45f, targetHitbox))
            return true;
        return false;
    }

    public override void AI()
    {
        _prevCenter = Projectile.Center;
        _hasPrevCenter = true;

        if (!_init)
        {
            _init = true;
            _seed = Projectile.identity * 23.1f + 5.7f;
        }

        _age++;

        // После короткого веерного разлёта (4 подшага) авто-наводится на ближайшего врага по своей траектории!
        if (_age >= 4 && Projectile.velocity.LengthSquared() > 4f)
        {
            NPC? target = FindTrajectoryPriorityTarget(Projectile.Center, Projectile.velocity, maxRangePx: 1280f);
            if (target != null)
            {
                float spd = MathHelper.Clamp(Projectile.velocity.Length() * 1.022f, 24f, 35f);
                Vector2 curDir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
                Vector2 desiredDir = (target.Center - Projectile.Center).SafeNormalize(curDir);
                float turnLerp = _age < 16 ? 0.14f : 0.22f;
                Projectile.velocity = Vector2.Lerp(curDir, desiredDir, turnLerp).SafeNormalize(desiredDir) * spd;
            }
        }

        if (Projectile.velocity.LengthSquared() > 0.5f)
            Projectile.rotation = Projectile.velocity.ToRotation();

        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = Projectile.Center;
        _trailCount = keep + 1;

        if (!Main.dedServ)
            Lighting.AddLight(Projectile.Center, new Vector3(1.20f, 0.08f, 0.14f));
    }

    private static NPC? FindTrajectoryPriorityTarget(Vector2 origin, Vector2 velocity, float maxRangePx)
    {
        Vector2 fwd = velocity.SafeNormalize(Vector2.UnitX);
        float maxSq = maxRangePx * maxRangePx;
        float bestScore = float.MaxValue;
        NPC? best = null;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                continue;
            if (NPCID.Sets.CountsAsCritter[npc.type])
                continue;

            Vector2 toNpc = npc.Center - origin;
            float dSq = toNpc.LengthSquared();
            if (dSq > maxSq || dSq < 1f)
                continue;

            float dist = MathF.Sqrt(dSq);
            float dot = Vector2.Dot(fwd, toNpc / dist); // +1 строго по курсу траектории!
            // Цели прямо по траектории получают огромный приоритет (weight 0.35), сбоку ~1.1, позади ~2.2
            float alignWeight = 1.65f - 1.30f * Math.Clamp(dot, -0.5f, 1f);
            float score = dist * alignWeight;

            if (score < bestScore)
            {
                bestScore = score;
                best = npc;
            }
        }

        return best;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Player owner = Main.player[Projectile.owner];
        DeicideBlackFlameGlobalNPC.ApplyBlackFlame(target, owner, durationTicks: 300); // 5.0 сек Чёрного Пламени!
        ExplodeBlackFlame(target.Center, target.whoAmI);
    }

    private void ExplodeBlackFlame(Vector2 epicenter, int directHitNpc)
    {
        if (_exploded)
            return;
        _exploded = true;

        const float blastRadius = 175f;
        const float rSq = blastRadius * blastRadius;
        Player owner = Main.player[Projectile.owner];

        if (Projectile.owner == Main.myPlayer && owner.active)
        {
            int splashDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 0.85f));
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                if (i == directHitNpc) continue;
                NPC npc = Main.npc[i];
                if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                    continue;
                Vector2 closest = Vector2.Clamp(epicenter, npc.Hitbox.TopLeft(), npc.Hitbox.BottomRight());
                if (Vector2.DistanceSquared(epicenter, closest) > rSq)
                    continue;

                int hitDir = npc.Center.X >= epicenter.X ? 1 : -1;
                owner.ApplyDamageToNPC(npc, splashDmg, Projectile.knockBack * 0.8f, hitDir, crit: true, ModContent.GetInstance<OccultDamageClass>());
                DeicideBlackFlameGlobalNPC.ApplyBlackFlame(npc, owner, durationTicks: 300); // 5.0 сек Чёрного Пламени!
            }
        }

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item74 with { Pitch = 0.18f, Volume = 0.65f }, epicenter);
            EffectDrawing.SpawnDeicideBlackFlamePop(epicenter, blastRadius);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        EffectDrawing.DrawDeicideCrimsonLightningShot(
            Main.spriteBatch,
            _trail.AsSpan(0, _trailCount),
            Projectile.Center,
            Projectile.rotation,
            scale: 0.90f,
            _seed,
            Main.GameViewMatrix.TransformationMatrix
        );
        return false;
    }
}

/// <summary>
/// ФИНАЛЬНЫЙ ВЫСТРЕЛ ВПЕРЁД С МОЩНОЙ ЭНЕРГИЕЙ СМЕРТИ НА ПОЛ-ЭКРАНА (Удар 10B!):
/// - 1940px × 525px объёмный луч с кастомным шейдером чёрных молний, новой 2.5D-печатью и выраженным центральным крестом;
/// - После завершения луча лук взрывается ГИГАНТСКОЙ ало-багровой звездой с чёрными молниями вверх, вниз и по бокам НА ВЕСЬ ЭКРАН!
/// </summary>
public sealed class DeicideDeathCataclysmBeam : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private const int TotalTicks = 38;
    private const float BeamLengthPx = 1940f;
    private const float VisualHalfScreenWidthPx = 525f;
    private const float HitWidthPx = 388f;

    private int _age;
    private float _aimAngle;
    private float _seed;
    private bool _triggeredPostStar;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 3600;
    }

    public override void SetDefaults()
    {
        Projectile.width = 64;
        Projectile.height = 64;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = TotalTicks;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => false;

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead)
        {
            Projectile.Kill();
            return;
        }

        if (_age == 0)
        {
            _seed = Projectile.identity * 31.3f + 7.1f;
            _aimAngle = Projectile.velocity.SafeNormalize(new Vector2(owner.direction, 0f)).ToRotation();
            Projectile.timeLeft = TotalTicks;

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.35f, Volume = 1.0f }, Projectile.Center);
                SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.40f, Volume = 1.0f }, Projectile.Center);
                SoundEngine.PlaySound(SoundID.DD2_ExplosiveTrapExplode with { Pitch = -0.25f, Volume = 1.0f }, Projectile.Center);
                EffectDrawing.SpawnDeicideDeathCataclysmBurst(Projectile.Center, _aimAngle);
            }
        }

        _age++;

        Vector2 dir = _aimAngle.ToRotationVector2();
        Vector2 startWorld = Projectile.Center;
        Vector2 endWorld = startWorld + dir * BeamLengthPx;

        if (_age <= 30 && (_age == 1 || _age % 5 == 0) && Projectile.owner == Main.myPlayer)
        {
            int tickDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * (_age == 1 ? 1.85f : 0.95f)));
            float dummy = 0f;

            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                    continue;
                if (!Collision.CheckAABBvLineCollision(npc.position, npc.Size, startWorld, endWorld, HitWidthPx, ref dummy))
                    continue;

                int penBonus = (int)MathF.Round(npc.defense * 0.25f);
                int hitDir = dir.X >= 0f ? 1 : -1;
                owner.ApplyDamageToNPC(npc, tickDmg + penBonus, Projectile.knockBack * 1.4f, hitDir, crit: true, ModContent.GetInstance<OccultDamageClass>());

                if (!Main.dedServ)
                    EffectDrawing.SpawnDeicideSlashHit(npc.Center, _aimAngle);
            }
        }

        if (!Main.dedServ && _age % 2 == 0)
        {
            Vector2 perp = new(-dir.Y, dir.X);
            for (int k = 0; k < 4; k++)
            {
                float frac = Main.rand.NextFloat(0.05f, 0.92f);
                float lat = Main.rand.NextFloat(-VisualHalfScreenWidthPx * 0.42f, VisualHalfScreenWidthPx * 0.42f);
                Vector2 pt = Vector2.Lerp(startWorld, endWorld, frac) + perp * lat;
                ParticleSystem.Spawn(
                    k % 2 == 0 ? EffectDrawing.DeicidePlasmaSparkParticle : EffectDrawing.DeicideVoidEmberParticle,
                    pt,
                    dir * Main.rand.NextFloat(10f, 24f) + perp * Main.rand.NextFloat(-4f, 4f),
                    scaleMult: Main.rand.NextFloat(0.85f, 1.75f),
                    lifetimeOverride: 16
                );
            }
        }

        // ПОСЛЕ ЛАЗЕРА ЛУК ВЗРЫВАЕТСЯ АЛО-БАГРОВОЙ ЗВЕЗДОЙ С ЧЁРНЫМИ МОЛНИЯМИ ВВЕРХ, ВНИЗ И ПО БОКАМ НА ВЕСЬ ЭКРАН!
        if (!_triggeredPostStar && _age >= TotalTicks - 4)
        {
            _triggeredPostStar = true;
            TriggerPostBeamFullScreenStar(owner);
        }
    }

    private void TriggerPostBeamFullScreenStar(Player owner)
    {
        Vector2 starCenter = owner.MountedCenter;

        if (Projectile.owner == Main.myPlayer && owner.active)
        {
            int starDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 2.45f));
            const float coreRadiusSq = 460f * 460f;
            Vector2 hA = starCenter - new Vector2(1550f, 0f);
            Vector2 hB = starCenter + new Vector2(1550f, 0f);
            Vector2 vA = starCenter - new Vector2(0f, 1150f);
            Vector2 vB = starCenter + new Vector2(0f, 1150f);

            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                    continue;

                Vector2 closest = Vector2.Clamp(starCenter, npc.Hitbox.TopLeft(), npc.Hitbox.BottomRight());
                float dDummy = 0f;
                bool hitStar = Vector2.DistanceSquared(starCenter, closest) <= coreRadiusSq
                    || Collision.CheckAABBvLineCollision(npc.position, npc.Size, hA, hB, 175f, ref dDummy)
                    || Collision.CheckAABBvLineCollision(npc.position, npc.Size, vA, vB, 175f, ref dDummy);

                if (!hitStar)
                    continue;

                int penBonus = (int)MathF.Round(npc.defense * 0.25f);
                int hitDir = npc.Center.X >= starCenter.X ? 1 : -1;
                owner.ApplyDamageToNPC(npc, starDmg + penBonus, Projectile.knockBack * 1.8f, hitDir, crit: true, ModContent.GetInstance<OccultDamageClass>());
                DeicideBlackFlameGlobalNPC.ApplyBlackFlame(npc, owner, durationTicks: 300);
            }
        }

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.20f, Volume = 1.0f }, starCenter);
            SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.35f, Volume = 1.0f }, starCenter);
            SoundEngine.PlaySound(SoundID.DD2_ExplosiveTrapExplode with { Pitch = -0.18f, Volume = 1.0f }, starCenter);
            EffectDrawing.SpawnDeicideFullScreenStarBurst(starCenter, followOwner: owner.whoAmI);

            if (owner.whoAmI == Main.myPlayer)
            {
                WeaponScreenEffectSystem.TriggerImpactFrame(owner, starCenter, ticks: 3, withDesaturate: true, item: owner.HeldItem, weaponBaseScale: 1.0f);
                WeaponScreenEffectSystem.TriggerFisheye(owner, starCenter, -0.50f, 0.94f, 0.14f, owner.HeldItem, 1.0f);
                WeaponScreenEffectSystem.TriggerPixelSort(owner, starCenter, 0.88f, 0f, 0.10f, 0.30f, 0.16f, owner.HeldItem, 1.0f);
                WeaponScreenEffectSystem.AddCameraPunch(owner, starCenter, Vector2.Zero, 15.5f, 13f, 13, 2200f, "DeicideStarFinale", owner.HeldItem, 1.0f);
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        float lifeP = Math.Clamp(_age / (float)TotalTicks, 0f, 1f);
        EffectDrawing.DrawDeicideDeathCataclysmBeam(
            Main.spriteBatch,
            Projectile.Center,
            _aimAngle,
            BeamLengthPx,
            VisualHalfScreenWidthPx,
            lifeP,
            _seed,
            Main.GameViewMatrix.TransformationMatrix
        );
        return false;
    }
}

/// <summary>
/// Полная 10-ударная серия ЛКМ для Deicide:
/// 1 (Phase 0): Пронзающий выпад вперёд меч-лучом (750px);
/// 2 (Phase 1a): Вертикальный высокий разрез сверху вниз;
/// 3 (Phase 1b): Крутой диагональный 3D-разрез под углом (отпускание ЛКМ здесь -> внеочередной алый выстрел!);
/// 4 (Phase 2): ОГРОМНЫЙ круговой 360° разрез строго на персонаже (радиус 560px, 2x!);
/// 5 (Phase 3a): Строго горизонтальный 360° разрез вокруг персонажа;
/// 6 (Phase 3b): Строго горизонтальный 360° разрез в обратную сторону;
/// 7–8 (Phase 4–5): Два зеркальных алых молниевых выстрела (425px) с сильным отбросом назад;
/// 9 (Phase 6): ГИГАНТСКАЯ 360° 3D-сфера порезов строго на персонаже (радиус 640px, 2x!);
/// 10 (Phase 7): 12 авто-наводящихся 360° стрел (взрыв + 5с Чёрное Пламя со скейлом от RangedDamage) ->
///               полуэкранный луч Энергии Смерти -> пост-лазерная ало-багровая звезда с чёрными молниями на весь экран!
/// </summary>
public sealed class DeicideComboHoldout : ModProjectile
{
    public override string Texture => Items.Weapons.Deicide.AssetPath;

    private int _phase;
    private int _phaseTick;
    private bool _didFullCombo;
    private float _aimAngle;
    private float _bowRot;
    private float _bowScaleX = 0.50f;
    private float _bowScaleY = 0.50f;
    private Vector2 _bowWorldPos;
    private float _slashArcLocalAngle;
    private float _slashArcDir = 1f;
    private float _slashArcOpacity;
    private float _slashArcRadius = 155f;
    private float _slashArcTilt = 0.72f;
    private float _slashArcSpan = 2.6f;
    private bool _slashArcStrictlyHorizontal;
    private float _slashArcCustomPlaneRot = float.NaN;
    private float _slashArcMaxWidth = 48f;
    private float _orbCharge01;
    private bool _orbIsDeathFinale;
    private Vector2 _orbWorldPos;
    private float _seed;

    private readonly HashSet<int> _hitThisSubStrike = new();

    private int SourceItemType => (int)Projectile.ai[2];
    private MeleeWeaponProfile? Profile => MeleeWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2800;
    }

    public override void SetDefaults()
    {
        Projectile.width = 40;
        Projectile.height = 40;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 2;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => false;

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.noItems || owner.CCed || owner.HeldItem.type != SourceItemType)
        {
            Projectile.Kill();
            return;
        }

        if (_phase == 0 && _phaseTick == 0)
        {
            _seed = Projectile.identity * 27.3f + 2.9f;
            _aimAngle = Projectile.velocity.SafeNormalize(new Vector2(owner.direction, 0f)).ToRotation();
        }

        _phaseTick++;
        _slashArcOpacity = 0f;
        _slashArcStrictlyHorizontal = false;
        _slashArcCustomPlaneRot = float.NaN;
        _slashArcMaxWidth = 48f;
        _orbCharge01 = 0f;
        _orbIsDeathFinale = false;

        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;
        Projectile.timeLeft = 2;
        Projectile.Center = owner.MountedCenter;

        bool lmbHeld = owner.whoAmI == Main.myPlayer && Main.mouseLeft;

        switch (_phase)
        {
            case 0:
                UpdatePhase0_SwordBeamLunge(owner, lmbHeld);
                break;
            case 1:
                UpdatePhase1_VerticalAndAngledSweeps(owner, lmbHeld);
                break;
            case 2:
                UpdatePhase2_Circular360Attack(owner, lmbHeld);
                break;
            case 3:
                UpdatePhase3_DualStrictlyHorizontal360(owner, lmbHeld);
                break;
            case 4:
                UpdatePhase4_CrimsonLightningBlast(owner, mirrored: false, lmbHeld);
                break;
            case 5:
                UpdatePhase4_CrimsonLightningBlast(owner, mirrored: true, lmbHeld);
                break;
            case 6:
                UpdatePhase6_SphereOf3DSlashes(owner, lmbHeld);
                break;
            case 7:
                UpdatePhase7_Rapid360AndDeathCataclysm(owner);
                break;
            default:
                Projectile.Kill();
                break;
        }

        Vector2 aimDir = _aimAngle.ToRotationVector2();
        owner.ChangeDir(aimDir.X >= 0f ? 1 : -1);
        owner.itemRotation = MathF.Atan2(aimDir.Y * owner.direction, aimDir.X * owner.direction);

        float armRot = _bowRot - MathHelper.PiOver2;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, armRot);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, armRot - 0.16f * owner.direction);
    }

    private void UpdateAimToCursor(Player owner, float lerp = 1f)
    {
        if (owner.whoAmI != Main.myPlayer)
            return;
        Vector2 toCursor = Main.MouseWorld - owner.MountedCenter;
        if (toCursor.LengthSquared() > 8f)
            _aimAngle = lerp >= 0.99f ? toCursor.ToRotation() : _aimAngle.AngleLerp(toCursor.ToRotation(), lerp);
        Vector2 d = _aimAngle.ToRotationVector2();
        owner.ChangeDir(d.X >= 0f ? 1 : -1);
    }

    // =========================================================================
    // УДАР 1: Пронзающий выпад меч-лучом на 750px вперёд!
    // =========================================================================
    private void UpdatePhase0_SwordBeamLunge(Player owner, bool lmbHeld)
    {
        const int chargeTicks = 8;
        const int totalTicks = 17;

        if (_phaseTick <= chargeTicks)
        {
            UpdateAimToCursor(owner, 0.72f);
            Vector2 dir = _aimAngle.ToRotationVector2();
            float c01 = _phaseTick / (float)chargeTicks;

            _bowRot = _aimAngle;
            _bowScaleX = 0.48f;
            _bowScaleY = 0.48f;
            _bowWorldPos = owner.MountedCenter + dir * MathHelper.Lerp(18f, 6f, c01);

            if (_phaseTick == 1 && !Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item15 with { Pitch = -0.15f, Volume = 0.80f }, _bowWorldPos);
        }
        else
        {
            Vector2 dir = _aimAngle.ToRotationVector2();
            float lungeT = Math.Clamp((_phaseTick - chargeTicks) / (float)(totalTicks - chargeTicks), 0f, 1f);
            float thrustEase = MathF.Sin(lungeT * MathHelper.Pi);

            if (_phaseTick == chargeTicks + 1)
            {
                _hitThisSubStrike.Clear();
                if (!owner.mount.Active)
                {
                    owner.velocity = dir * 18.5f;
                    if (owner.velocity.Y > 4f) owner.velocity.Y = 4f;
                }
                owner.SetImmuneTimeForAllTypes(12);

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.10f, Volume = 0.96f }, owner.Center);
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.18f, Volume = 0.90f }, owner.Center);
                    EffectDrawing.SpawnDeicidePiercingSwordBeam(owner.MountedCenter + dir * 56f, _aimAngle, lengthPx: 750f);
                    if (owner.whoAmI == Main.myPlayer)
                        WeaponScreenEffectSystem.AddCameraPunch(owner, owner.Center, dir, 7.6f, 11f, 8, 1300f, "DeicideSwordBeam", owner.HeldItem, 1.0f);
                }
            }

            _bowRot = _aimAngle;
            _bowScaleX = 0.58f + 0.16f * thrustEase;
            _bowScaleY = 0.48f * (1f - 0.18f * thrustEase);
            _bowWorldPos = owner.MountedCenter + dir * (22f + 46f * thrustEase);

            if (lungeT <= 0.72f)
            {
                Vector2 start = owner.MountedCenter;
                Vector2 end = owner.MountedCenter + dir * 750f;
                ApplyMeleeLineHit(owner, start, end, 120f, dmgMult: 1.40f, kbMult: 1.25f, hitAngle: _aimAngle);
            }
        }

        if (_phaseTick >= totalTicks)
        {
            if (lmbHeld)
            {
                _phase = 1;
                _phaseTick = 0;
                _hitThisSubStrike.Clear();
                UpdateAimToCursor(owner, 1f);
            }
            else
            {
                Projectile.Kill();
            }
        }
    }

    // =========================================================================
    // УДАРЫ 2 И 3:
    // - Удар 2: ВЕРТИКАЛЬНЫЙ высокий разрез сверху вниз (полная высота в плоскости экрана!);
    // - Удар 3: ДИАГОНАЛЬНЫЙ разрез ПОД УГЛОМ снизу вверх (под ~42° в 3D-перспективе)!
    // =========================================================================
    private void UpdatePhase1_VerticalAndAngledSweeps(Player owner, bool lmbHeld)
    {
        const int halfTicks = 11;
        const int totalTicks = halfTicks * 2;
        bool isThirdAngled = _phaseTick > halfTicks;
        int localTick = isThirdAngled ? (_phaseTick - halfTicks) : _phaseTick;
        float t = Math.Clamp(localTick / (float)halfTicks, 0f, 1f);

        if (localTick == 1)
        {
            _hitThisSubStrike.Clear();
            UpdateAimToCursor(owner, 1f);
            Vector2 pullDir = _aimAngle.ToRotationVector2();
            if (!owner.mount.Active)
                owner.velocity = Vector2.Lerp(owner.velocity, pullDir * 11.5f, 0.72f);

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = isThirdAngled ? 0.14f : -0.06f, Volume = 0.92f }, owner.Center);
                if (owner.whoAmI == Main.myPlayer)
                    WeaponScreenEffectSystem.AddCameraPunch(owner, owner.Center, pullDir, 5.2f, 10f, 6, 1000f, isThirdAngled ? "DeicideDiag" : "DeicideVert", owner.HeldItem, 1.0f);
            }
        }

        float ease = 1f - MathF.Pow(1f - t, 2.4f);

        if (!isThirdAngled)
        {
            // УДАР 2: ВЕРТИКАЛЬНЫЙ разрез сверху вниз в плоскости экрана (НЕ сплющен по Y!)
            float dirSign = owner.direction; // +1 (право): от -120° (верх) через 0° (вперёд) к +120° (низ)
            float sweepStart = _aimAngle - dirSign * 2.12f;
            float sweepEnd = _aimAngle + dirSign * 2.12f;
            float curAngle = MathHelper.Lerp(sweepStart, sweepEnd, ease);

            _bowRot = curAngle;
            _bowScaleX = 0.54f;
            _bowScaleY = 0.54f;
            _bowWorldPos = owner.MountedCenter + new Vector2(MathF.Cos(curAngle) * 60f, MathF.Sin(curAngle) * 58f);

            _slashArcLocalAngle = curAngle;
            _slashArcDir = dirSign;
            _slashArcRadius = 278f;
            _slashArcTilt = 0.08f; // Почти идеальная вертикальная дуга сверху вниз!
            _slashArcSpan = 2.70f;
            _slashArcStrictlyHorizontal = false;
            _slashArcCustomPlaneRot = 0f;
            _slashArcMaxWidth = 54f;
            _slashArcOpacity = MathF.Sin(t * MathHelper.Pi) * 0.98f;
        }
        else
        {
            // УДАР 3: ДИАГОНАЛЬНЫЙ разрез ПОД УГЛОМ снизу вверх (~42° 3D-наклон!)
            float dirSign = -owner.direction; // Снизу вверх в обратную сторону!
            float diagPlaneRot = owner.direction * -0.74f; // ~42° диагональный угол разреза!
            float localAim = MathHelper.WrapAngle(_aimAngle - diagPlaneRot);
            float sweepStart = localAim - dirSign * 2.12f;
            float sweepEnd = localAim + dirSign * 2.12f;
            float curLocal = MathHelper.Lerp(sweepStart, sweepEnd, ease);

            const float tiltY = 0.34f; // Умеренный объёмный 3D-наклон под углом!
            Vector2 ell = new Vector2(MathF.Cos(curLocal) * 62f, MathF.Sin(curLocal) * 62f * (1f - tiltY)).RotatedBy(diagPlaneRot);
            _bowRot = curLocal + diagPlaneRot;
            _bowScaleX = 0.54f;
            _bowScaleY = -0.44f;
            _bowWorldPos = owner.MountedCenter + ell;

            _slashArcLocalAngle = curLocal;
            _slashArcDir = dirSign;
            _slashArcRadius = 285f;
            _slashArcTilt = tiltY;
            _slashArcSpan = 2.75f;
            _slashArcStrictlyHorizontal = false;
            _slashArcCustomPlaneRot = diagPlaneRot;
            _slashArcMaxWidth = 54f;
            _slashArcOpacity = MathF.Sin(t * MathHelper.Pi) * 0.98f;
        }

        if (t >= 0.10f && t <= 0.88f)
        {
            Vector2 fwd = _aimAngle.ToRotationVector2();
            ApplyMeleeArcHit(owner, owner.MountedCenter + fwd * 28f, 295f, _aimAngle, halfConeRad: 1.65f, dmgMult: 1.18f, kbMult: 0.95f);
        }

        if (_phaseTick >= totalTicks)
        {
            _hitThisSubStrike.Clear();
            UpdateAimToCursor(owner, 1f);

            if (lmbHeld)
            {
                _phase = 2; // -> Удар 4 (ОГРОМНЫЙ 360° круговой разрез на персонаже!)
                _phaseTick = 0;
            }
            else
            {
                _didFullCombo = false;
                _phase = 4;
                _phaseTick = 0;
            }
        }
    }

    // =========================================================================
    // УДАР 4: ОГРОМНЫЙ 360° круговой разрез СТРОГО НА ПЕРСОНАЖЕ (радиус x2 = 560px!)
    // =========================================================================
    private void UpdatePhase2_Circular360Attack(Player owner, bool lmbHeld)
    {
        const int totalTicks = 16;
        float t = Math.Clamp(_phaseTick / (float)totalTicks, 0f, 1f);

        if (_phaseTick == 1)
        {
            _hitThisSubStrike.Clear();
            UpdateAimToCursor(owner, 1f);
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.25f, Volume = 0.98f }, owner.Center);
                SoundEngine.PlaySound(SoundID.Item74 with { Pitch = 0.08f, Volume = 0.88f }, owner.Center);
                EffectDrawing.SpawnDeicideCircular360Burst(owner.MountedCenter, 560f, followOwner: owner.whoAmI, fullCircle2D: true);
                if (owner.whoAmI == Main.myPlayer)
                    WeaponScreenEffectSystem.AddCameraPunch(owner, owner.Center, Vector2.Zero, 7.4f, 11f, 8, 1350f, "Deicide360", owner.HeldItem, 1.0f);
            }
        }

        float ease = 1f - MathF.Pow(1f - t, 2.2f);
        float dirSign = owner.direction;
        float curAngle = _aimAngle + dirSign * (ease * MathHelper.TwoPi * 1.18f);

        _bowRot = curAngle;
        _bowScaleX = 0.62f;
        _bowScaleY = 0.56f;
        _bowWorldPos = owner.MountedCenter + new Vector2(MathF.Cos(curAngle) * 72f, MathF.Sin(curAngle) * 68f);

        // Полный выразительный 360° круг в плоскости экрана (НЕ сплющен в полоску — идеально заметен!)
        _slashArcLocalAngle = curAngle;
        _slashArcDir = dirSign;
        _slashArcRadius = 560f;
        _slashArcTilt = 0.06f;
        _slashArcSpan = 4.6f;
        _slashArcStrictlyHorizontal = false;
        _slashArcCustomPlaneRot = 0f;
        _slashArcMaxWidth = 66f;
        _slashArcOpacity = MathF.Sin(t * MathHelper.Pi) * 1.0f;

        if (t >= 0.06f && t <= 0.90f)
            ApplyMeleeRadiusHit(owner, owner.MountedCenter, 575f, dmgMult: 1.50f, kbMult: 1.20f);

        if (_phaseTick >= totalTicks)
        {
            _hitThisSubStrike.Clear();
            UpdateAimToCursor(owner, 1f);
            if (lmbHeld)
            {
                _phase = 3; // -> УДАРЫ 5 И 6 (строго горизонтальные 360° туда-обратно!)
                _phaseTick = 0;
            }
            else
            {
                Projectile.Kill();
            }
        }
    }

    // =========================================================================
    // УДАРЫ 5 И 6: Строго горизонтальные 360° разрезы вокруг персонажа туда и обратно!
    // =========================================================================
    private void UpdatePhase3_DualStrictlyHorizontal360(Player owner, bool lmbHeld)
    {
        const int halfTicks = 12;
        const int totalTicks = halfTicks * 2;
        bool isSixthReverse = _phaseTick > halfTicks;
        int localTick = isSixthReverse ? (_phaseTick - halfTicks) : _phaseTick;
        float t = Math.Clamp(localTick / (float)halfTicks, 0f, 1f);

        if (localTick == 1)
        {
            _hitThisSubStrike.Clear();
            UpdateAimToCursor(owner, 1f);
            Vector2 fwd = _aimAngle.ToRotationVector2();
            if (!owner.mount.Active)
                owner.velocity = Vector2.Lerp(owner.velocity, new Vector2(fwd.X * 9.5f, owner.velocity.Y * 0.45f), 0.65f);

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = isSixthReverse ? 0.16f : -0.14f, Volume = 0.96f }, owner.Center);
                SoundEngine.PlaySound(SoundID.Item74 with { Pitch = isSixthReverse ? 0.22f : 0.04f, Volume = 0.72f }, owner.Center);
                EffectDrawing.SpawnDeicideCircular360Burst(owner.MountedCenter, isSixthReverse ? 345f : 330f, followOwner: owner.whoAmI, fullCircle2D: false);
                if (owner.whoAmI == Main.myPlayer)
                    WeaponScreenEffectSystem.AddCameraPunch(owner, owner.Center, new Vector2(isSixthReverse ? -owner.direction : owner.direction, 0f), 6.4f, 11f, 7, 1250f, isSixthReverse ? "DeicideH360B" : "DeicideH360A", owner.HeldItem, 1.0f);
            }
        }

        float ease = 1f - MathF.Pow(1f - t, 2.35f);
        float dirSign = (isSixthReverse ? -1f : 1f) * owner.direction;
        float baseStart = isSixthReverse ? MathHelper.Pi : 0f;
        float curAngle = baseStart + dirSign * (ease * MathHelper.TwoPi * 1.12f);

        _bowRot = curAngle;
        _bowScaleX = 0.62f;
        _bowScaleY = 0.22f * (isSixthReverse ? -1f : 1f);
        _bowWorldPos = owner.MountedCenter + new Vector2(MathF.Cos(curAngle) * 68f, MathF.Sin(curAngle) * 14f);

        _slashArcLocalAngle = curAngle;
        _slashArcDir = dirSign;
        _slashArcRadius = isSixthReverse ? 345f : 330f;
        _slashArcTilt = 0.80f;
        _slashArcSpan = 4.5f;
        _slashArcStrictlyHorizontal = true;
        _slashArcMaxWidth = 54f;
        _slashArcOpacity = MathF.Sin(t * MathHelper.Pi) * 1.0f;

        if (t >= 0.08f && t <= 0.88f)
            ApplyMeleeRadiusHit(owner, owner.MountedCenter, isSixthReverse ? 355f : 340f, dmgMult: isSixthReverse ? 1.55f : 1.48f, kbMult: 1.20f);

        if (_phaseTick >= totalTicks)
        {
            _hitThisSubStrike.Clear();
            UpdateAimToCursor(owner, 1f);
            if (lmbHeld)
            {
                _didFullCombo = true;
                _phase = 4; // -> Удар 7 (1-й алый молниевый выстрел!)
                _phaseTick = 0;
            }
            else
            {
                Projectile.Kill();
            }
        }
    }

    // =========================================================================
    // УДАРЫ 7 И 8: Алые выстрелы с молнией + СИЛЬНЫЙ ОТБРОС НАЗАД!
    // =========================================================================
    private void UpdatePhase4_CrimsonLightningBlast(Player owner, bool mirrored, bool lmbHeld)
    {
        const int fireTick = 4;
        const int totalTicks = 13;

        if (_phaseTick < fireTick)
        {
            UpdateAimToCursor(owner, 0.82f);
            Vector2 dir = _aimAngle.ToRotationVector2();
            float c01 = _phaseTick / (float)fireTick;
            _bowRot = _aimAngle + (mirrored ? owner.direction * 0.18f : 0f);
            _bowScaleX = 0.52f;
            _bowScaleY = mirrored ? -0.52f : 0.52f;
            _bowWorldPos = owner.MountedCenter + dir * 16f;
            _orbCharge01 = 0.48f + 0.52f * c01;
            _orbIsDeathFinale = false;
            _orbWorldPos = _bowWorldPos + dir * 24f;
            return;
        }

        Vector2 fireDir = _aimAngle.ToRotationVector2();
        float afterT = Math.Clamp((_phaseTick - fireTick) / (float)(totalTicks - fireTick), 0f, 1f);

        if (_phaseTick == fireTick)
        {
            Vector2 muzzle = owner.MountedCenter + fireDir * 36f;
            if (owner.whoAmI == Main.myPlayer)
            {
                int blastDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * (_didFullCombo ? 2.05f : 1.55f)));
                Projectile.NewProjectile(
                    Projectile.GetSource_FromThis(),
                    muzzle,
                    fireDir * 30f,
                    ModContent.ProjectileType<DeicidePlasmaBlast>(),
                    blastDmg,
                    Projectile.knockBack * 1.6f,
                    owner.whoAmI,
                    ai0: _didFullCombo ? 1f : 0f,
                    ai1: mirrored ? 1f : 0f,
                    ai2: SourceItemType
                );
            }

            if (!owner.mount.Active)
            {
                Vector2 recoilVel = -fireDir * (mirrored ? 15.5f : 17.5f);
                if (owner.velocity.Y == 0f && recoilVel.Y >= -1.5f)
                    recoilVel.Y = -4.0f;
                owner.velocity = recoilVel;
                owner.fallStart = (int)(owner.position.Y / 16f);
            }

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item74 with { Pitch = mirrored ? -0.15f : -0.30f, Volume = 1.0f }, muzzle);
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = mirrored ? 0.15f : -0.10f, Volume = 0.90f }, muzzle);
                EffectDrawing.SpawnDeicideRecoilMuzzle(muzzle, _aimAngle);

                if (owner.whoAmI == Main.myPlayer)
                {
                    WeaponScreenEffectSystem.TriggerFisheye(owner, muzzle, -0.30f, 0.78f, 0.16f, owner.HeldItem, 1.0f);
                    WeaponScreenEffectSystem.TriggerPixelSort(owner, muzzle, 0.62f, _aimAngle, 0.10f, 0.22f, 0.16f, owner.HeldItem, 1.0f);
                    WeaponScreenEffectSystem.AddCameraPunch(owner, muzzle, -fireDir, 9.6f, 12f, 9, 1500f, mirrored ? "DeicideRecoilMirror" : "DeicideRecoilBlast", owner.HeldItem, 1.0f);
                }
            }
        }

        float kickBack = MathF.Sin(afterT * MathHelper.Pi) * 18f;
        _bowRot = _aimAngle + (mirrored ? 1f : -1f) * owner.direction * 0.28f * (1f - afterT);
        _bowScaleX = 0.52f;
        _bowScaleY = mirrored ? -0.52f : 0.52f;
        _bowWorldPos = owner.MountedCenter + fireDir * (14f - kickBack);

        if (_phaseTick >= totalTicks)
        {
            _hitThisSubStrike.Clear();
            UpdateAimToCursor(owner, 1f);

            if (!mirrored && _didFullCombo && lmbHeld)
            {
                _phase = 5;
                _phaseTick = 0;
            }
            else if (mirrored && lmbHeld)
            {
                _phase = 6;
                _phaseTick = 0;
            }
            else
            {
                Projectile.Kill();
            }
        }
    }

    // =========================================================================
    // УДАР 9: ГИГАНТСКАЯ 360° 3D-сфера порезов СТРОГО НА ПЕРСОНАЖЕ (радиус x2 = 640px!)
    // =========================================================================
    private void UpdatePhase6_SphereOf3DSlashes(Player owner, bool lmbHeld)
    {
        const int totalTicks = 15;
        float t = Math.Clamp(_phaseTick / (float)totalTicks, 0f, 1f);
        Vector2 dir = _aimAngle.ToRotationVector2();
        Vector2 sphereCenter = owner.MountedCenter; // СТРОГО НА ПЕРСОНАЖЕ (0 смещения)!

        if (_phaseTick == 1)
        {
            _hitThisSubStrike.Clear();
            if (owner.whoAmI == Main.myPlayer)
            {
                const float sphereR = 640f; // В 2 раза больше!
                const float rSq = sphereR * sphereR;
                int sphereDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 2.50f));
                for (int i = 0; i < Main.maxNPCs; i++)
                {
                    NPC npc = Main.npc[i];
                    if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                        continue;
                    Vector2 closest = Vector2.Clamp(sphereCenter, npc.Hitbox.TopLeft(), npc.Hitbox.BottomRight());
                    if (Vector2.DistanceSquared(sphereCenter, closest) > rSq)
                        continue;

                    int hitDir = npc.Center.X >= sphereCenter.X ? 1 : -1;
                    owner.ApplyDamageToNPC(npc, sphereDmg, Projectile.knockBack * 1.4f, hitDir, crit: true, ModContent.GetInstance<OccultDamageClass>());
                }
            }

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.35f, Volume = 1.0f }, sphereCenter);
                SoundEngine.PlaySound(SoundID.Item74 with { Pitch = 0.05f, Volume = 0.96f }, sphereCenter);
                EffectDrawing.SpawnDeicide3DSlashSphere(sphereCenter, 640f, followOwner: owner.whoAmI);

                if (owner.whoAmI == Main.myPlayer)
                {
                    WeaponScreenEffectSystem.TriggerFisheye(owner, sphereCenter, -0.38f, 0.86f, 0.15f, owner.HeldItem, 1.0f);
                    WeaponScreenEffectSystem.TriggerPixelSort(owner, sphereCenter, 0.72f, _aimAngle, 0.10f, 0.25f, 0.16f, owner.HeldItem, 1.0f);
                    WeaponScreenEffectSystem.AddCameraPunch(owner, sphereCenter, Vector2.Zero, 10.5f, 12f, 10, 1700f, "Deicide3DSphere", owner.HeldItem, 1.0f);
                }
            }
        }

        _bowRot = _aimAngle + owner.direction * t * 1.4f;
        _bowScaleX = 0.54f;
        _bowScaleY = 0.54f;
        _bowWorldPos = owner.MountedCenter + dir * 20f;

        if (_phaseTick >= totalTicks)
        {
            _hitThisSubStrike.Clear();
            UpdateAimToCursor(owner, 1f);
            if (lmbHeld)
            {
                _phase = 7;
                _phaseTick = 0;
            }
            else
            {
                Projectile.Kill();
            }
        }
    }

    // =========================================================================
    // УДАР 10 (ФИНАЛ):
    // 10A: 12 авто-наводящихся 360° стрел (взрыв + 5с Чёрное Пламя с RangedDamage DOT!)
    // 10B: Полуэкранный луч Энергии Смерти -> пост-лазерная звезда на весь экран!
    // =========================================================================
    private void UpdatePhase7_Rapid360AndDeathCataclysm(Player owner)
    {
        const int barrageEndTick = 15;
        const int finaleFireTick = 24;
        const int totalTicks = 36;

        if (_phaseTick <= barrageEndTick)
        {
            float p = _phaseTick / (float)barrageEndTick;
            float spinAng = _aimAngle + owner.direction * p * MathHelper.TwoPi * 2f;
            _bowRot = spinAng;
            _bowScaleX = 0.58f;
            _bowScaleY = 0.36f;
            _bowWorldPos = owner.MountedCenter + new Vector2(MathF.Cos(spinAng) * 34f, MathF.Sin(spinAng) * 18f);

            _slashArcLocalAngle = spinAng;
            _slashArcDir = owner.direction;
            _slashArcRadius = 210f;
            _slashArcTilt = 0.58f;
            _slashArcSpan = 3.4f;
            _slashArcStrictlyHorizontal = true;
            _slashArcMaxWidth = 44f;
            _slashArcOpacity = 0.78f;

            if (_phaseTick == 1 || _phaseTick == 4 || _phaseTick == 7 || _phaseTick == 10 || _phaseTick == 13 || _phaseTick == 15)
            {
                int volleyIndex = Math.Min(5, (_phaseTick - 1) / 3 + (_phaseTick == 15 ? 1 : 0));
                float baseA = _aimAngle + volleyIndex * (MathHelper.Pi / 6f);

                if (owner.whoAmI == Main.myPlayer)
                {
                    int rapidDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 1.18f));
                    int boltType = ModContent.ProjectileType<DeicideRapid360Bolt>();

                    for (int side = 0; side < 2; side++)
                    {
                        float a = baseA + side * MathHelper.Pi;
                        Vector2 shotDir = a.ToRotationVector2();
                        Projectile.NewProjectile(
                            Projectile.GetSource_FromThis(),
                            owner.MountedCenter + shotDir * 30f,
                            shotDir * 27f,
                            boltType,
                            rapidDmg,
                            Projectile.knockBack * 0.9f,
                            owner.whoAmI,
                            ai0: 0f,
                            ai1: 0f,
                            ai2: SourceItemType
                        );
                    }
                }

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.15f + volleyIndex * 0.06f, Volume = 0.80f }, owner.Center);
                    SoundEngine.PlaySound(SoundID.Item74 with { Pitch = 0.25f, Volume = 0.55f }, owner.Center);
                    if (owner.whoAmI == Main.myPlayer)
                        WeaponScreenEffectSystem.AddCameraPunch(owner, owner.Center, baseA.ToRotationVector2(), 3.6f, 9f, 5, 1100f, "Deicide360Rapid", owner.HeldItem, 1.0f);
                }
            }
            return;
        }

        if (_phaseTick < finaleFireTick)
        {
            UpdateAimToCursor(owner, 0.85f);
            Vector2 dir = _aimAngle.ToRotationVector2();
            float c01 = (_phaseTick - barrageEndTick) / (float)(finaleFireTick - barrageEndTick);

            _bowRot = _aimAngle;
            _bowScaleX = 0.56f + 0.08f * c01;
            _bowScaleY = 0.56f;
            _bowWorldPos = owner.MountedCenter + dir * MathHelper.Lerp(22f, 10f, c01);

            _orbCharge01 = 0.35f + 0.65f * c01;
            _orbIsDeathFinale = true;
            _orbWorldPos = _bowWorldPos + dir * 28f;

            if (_phaseTick == barrageEndTick + 1 && !Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item15 with { Pitch = -0.35f, Volume = 0.95f }, _orbWorldPos);
            return;
        }

        Vector2 fireDir = _aimAngle.ToRotationVector2();
        float afterT = Math.Clamp((_phaseTick - finaleFireTick) / (float)(totalTicks - finaleFireTick), 0f, 1f);

        if (_phaseTick == finaleFireTick)
        {
            Vector2 muzzle = owner.MountedCenter + fireDir * 36f;
            if (owner.whoAmI == Main.myPlayer)
            {
                int cataclysmDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 2.25f));
                Projectile.NewProjectile(
                    Projectile.GetSource_FromThis(),
                    muzzle,
                    fireDir,
                    ModContent.ProjectileType<DeicideDeathCataclysmBeam>(),
                    cataclysmDmg,
                    Projectile.knockBack * 2.2f,
                    owner.whoAmI,
                    ai0: 0f,
                    ai1: 0f,
                    ai2: SourceItemType
                );
            }

            if (!owner.mount.Active)
            {
                Vector2 heavyRecoil = -fireDir * 21f;
                if (owner.velocity.Y == 0f && heavyRecoil.Y >= -1.5f)
                    heavyRecoil.Y = -5.2f;
                owner.velocity = heavyRecoil;
                owner.fallStart = (int)(owner.position.Y / 16f);
            }

            if (!Main.dedServ && owner.whoAmI == Main.myPlayer)
            {
                WeaponScreenEffectSystem.TriggerImpactFrame(owner, muzzle, ticks: 3, withDesaturate: true, item: owner.HeldItem, weaponBaseScale: 1.0f);
                WeaponScreenEffectSystem.TriggerFisheye(owner, muzzle, -0.46f, 0.92f, 0.14f, owner.HeldItem, 1.0f);
                WeaponScreenEffectSystem.TriggerPixelSort(owner, muzzle, 0.85f, _aimAngle, 0.10f, 0.30f, 0.16f, owner.HeldItem, 1.0f);
                WeaponScreenEffectSystem.AddCameraPunch(owner, muzzle, -fireDir, 14.5f, 13f, 13, 2100f, "DeicideDeathFinale", owner.HeldItem, 1.0f);
            }
        }

        float kickBack = MathF.Sin(afterT * MathHelper.Pi) * 24f;
        _bowRot = _aimAngle - owner.direction * 0.36f * (1f - afterT);
        _bowScaleX = 0.56f;
        _bowScaleY = 0.56f;
        _bowWorldPos = owner.MountedCenter + fireDir * (14f - kickBack);

        if (_phaseTick >= totalTicks)
            Projectile.Kill();
    }

    private void ApplyMeleeLineHit(Player owner, Vector2 a, Vector2 b, float widthPx, float dmgMult, float kbMult, float hitAngle)
    {
        if (owner.whoAmI != Main.myPlayer)
            return;

        int dmg = Math.Max(1, (int)MathF.Round(Projectile.damage * dmgMult));
        int critChance = (int)owner.GetTotalCritChance<OccultDamageClass>();
        float dummy = 0f;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            if (_hitThisSubStrike.Contains(i)) continue;
            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                continue;
            if (!Collision.CheckAABBvLineCollision(npc.position, npc.Size, a, b, widthPx, ref dummy))
                continue;

            _hitThisSubStrike.Add(i);
            bool crit = Main.rand.Next(100) < critChance;
            int hitDir = npc.Center.X >= owner.Center.X ? 1 : -1;
            owner.ApplyDamageToNPC(npc, dmg, Projectile.knockBack * kbMult, hitDir, crit, ModContent.GetInstance<OccultDamageClass>());
            if (!Main.dedServ)
                EffectDrawing.SpawnDeicideSlashHit(npc.Center, hitAngle);
        }
    }

    private void ApplyMeleeArcHit(Player owner, Vector2 center, float radiusPx, float aimAngle, float halfConeRad, float dmgMult, float kbMult)
    {
        if (owner.whoAmI != Main.myPlayer)
            return;

        float rSq = radiusPx * radiusPx;
        int dmg = Math.Max(1, (int)MathF.Round(Projectile.damage * dmgMult));
        int critChance = (int)owner.GetTotalCritChance<OccultDamageClass>();

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            if (_hitThisSubStrike.Contains(i)) continue;
            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                continue;

            Vector2 closest = Vector2.Clamp(center, npc.Hitbox.TopLeft(), npc.Hitbox.BottomRight());
            if (Vector2.DistanceSquared(center, closest) > rSq)
                continue;

            float angToNpc = (npc.Center - center).ToRotation();
            if (MathF.Abs(MathHelper.WrapAngle(angToNpc - aimAngle)) > halfConeRad)
                continue;

            _hitThisSubStrike.Add(i);
            bool crit = Main.rand.Next(100) < critChance;
            int hitDir = npc.Center.X >= owner.Center.X ? 1 : -1;
            owner.ApplyDamageToNPC(npc, dmg, Projectile.knockBack * kbMult, hitDir, crit, ModContent.GetInstance<OccultDamageClass>());
            if (!Main.dedServ)
                EffectDrawing.SpawnDeicideSlashHit(npc.Center, _slashArcLocalAngle);
        }
    }

    private void ApplyMeleeRadiusHit(Player owner, Vector2 center, float radiusPx, float dmgMult, float kbMult)
    {
        if (owner.whoAmI != Main.myPlayer)
            return;

        float rSq = radiusPx * radiusPx;
        int dmg = Math.Max(1, (int)MathF.Round(Projectile.damage * dmgMult));
        int critChance = (int)owner.GetTotalCritChance<OccultDamageClass>();

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            if (_hitThisSubStrike.Contains(i)) continue;
            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                continue;

            Vector2 closest = Vector2.Clamp(center, npc.Hitbox.TopLeft(), npc.Hitbox.BottomRight());
            if (Vector2.DistanceSquared(center, closest) > rSq)
                continue;

            _hitThisSubStrike.Add(i);
            bool crit = Main.rand.Next(100) < critChance;
            int hitDir = npc.Center.X >= owner.Center.X ? 1 : -1;
            owner.ApplyDamageToNPC(npc, dmg, Projectile.knockBack * kbMult, hitDir, crit, ModContent.GetInstance<OccultDamageClass>());
            if (!Main.dedServ)
                EffectDrawing.SpawnDeicideSlashHit(npc.Center, (npc.Center - center).ToRotation());
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active)
            return false;

        MeleeWeaponProfile? prof = Profile;
        Texture2D bowTex = TextureAssets.Item[SourceItemType].Value;
        Vector2 origin = prof?.Grip ?? new Vector2(bowTex.Width * 0.46f, bowTex.Height * 0.50f);
        SpriteEffects fx = owner.direction < 0 ? SpriteEffects.FlipVertically : SpriteEffects.None;
        if (fx == SpriteEffects.FlipVertically)
            origin.Y = bowTex.Height - origin.Y;

        if (_slashArcOpacity > 0.02f)
        {
            EffectDrawing.DrawDeicide3DSlashArc(
                Main.spriteBatch,
                owner.MountedCenter,
                _aimAngle,
                _slashArcLocalAngle,
                _slashArcDir,
                _slashArcRadius,
                _slashArcTilt,
                _slashArcSpan,
                _slashArcOpacity,
                _seed,
                strictlyHorizontal: _slashArcStrictlyHorizontal,
                maxWidthPx: _slashArcMaxWidth,
                customPlaneRot: _slashArcCustomPlaneRot,
                transformMatrix: Main.GameViewMatrix.TransformationMatrix
            );
        }

        Vector2 screenPos = _bowWorldPos - Main.screenPosition;
        if (_bowScaleY < 0f)
        {
            fx = fx == SpriteEffects.None ? SpriteEffects.FlipVertically : SpriteEffects.None;
            origin.Y = bowTex.Height - origin.Y;
        }
        Vector2 scale2D = new(MathF.Abs(_bowScaleX), MathF.Abs(_bowScaleY));
        Main.EntitySpriteDraw(bowTex, screenPos, null, lightColor, _bowRot, origin, scale2D, fx, 0);

        if (!string.IsNullOrEmpty(prof?.BladeGlowTexture) && ModContent.HasAsset(prof.BladeGlowTexture))
        {
            Texture2D glowTex = ModContent.Request<Texture2D>(prof.BladeGlowTexture, AssetRequestMode.ImmediateLoad).Value;
            float pulse = 0.88f + 0.12f * MathF.Sin(Main.GlobalTimeWrappedHourly * 14f);
            Main.EntitySpriteDraw(glowTex, screenPos, null, Color.White * pulse, _bowRot, origin, scale2D, fx, 0);
        }

        if (_orbCharge01 > 0.02f)
        {
            EffectDrawing.DrawDeicideCrimsonCharge(
                Main.spriteBatch,
                _orbWorldPos,
                _aimAngle,
                _orbCharge01,
                _orbIsDeathFinale,
                _seed,
                Main.GameViewMatrix.TransformationMatrix
            );
        }

        return false;
    }
}

/// <summary>
/// ПКМ Deicide: персонаж резко ускоряется и летит по траектории движения курсора (~2.0 сек = 120 тиков),
/// крутясь в горизонтальной 3D-плоскости вокруг своей оси и разрезая всё на пути! КД 12 сек!
/// </summary>
public sealed class DeicideCursorVortex : ModProjectile
{
    public override string Texture => Items.Weapons.Deicide.AssetPath;

    private const int DurationTicks = 120;
    private const int CooldownTicks = 720;
    private const int TrailCap = 18;
    private readonly Vector2[] _flightTrail = new Vector2[TrailCap];
    private int _trailCount;

    private int _age;
    private float _spinAngle;
    private Vector2 _flightVelocity;
    private float _seed;

    private int SourceItemType => (int)Projectile.ai[2];
    private MeleeWeaponProfile? Profile => MeleeWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2200;
    }

    public override void SetDefaults()
    {
        Projectile.width = 48;
        Projectile.height = 48;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = DurationTicks;
        Projectile.hide = true;
    }

    public override void DrawBehind(int index, List<int> behindNPCsAndTiles, List<int> behindNPCs,
        List<int> behindProjectiles, List<int> overPlayers, List<int> overWiresUI)
    {
        overPlayers.Add(index);
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => false;

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.noItems || owner.CCed || owner.HeldItem.type != SourceItemType)
        {
            Projectile.Kill();
            return;
        }

        if (_age == 0)
        {
            _seed = Projectile.identity * 31.1f + 4.3f;
            Projectile.timeLeft = DurationTicks;
            Vector2 startDir = Projectile.velocity.SafeNormalize(new Vector2(owner.direction, 0f));
            _flightVelocity = startDir * 24f;
            owner.RemoveAllGrapplingHooks();
            owner.mount?.Dismount(owner);

            if (owner.whoAmI == Main.myPlayer)
            {
                int resolvedCd = OccultWeaponCooldownSystem.ResolveCooldownTicks(
                    owner,
                    owner.HeldItem,
                    CooldownTicks,
                    Items.Weapons.Deicide.VortexCooldownKey
                );
                owner.GetModPlayer<OccultCooldownPlayer>().StartCooldown(
                    Items.Weapons.Deicide.VortexCooldownKey,
                    resolvedCd,
                    readyLabel: "DEICIDE VORTEX",
                    readyColor: new Color(255, 68, 68),
                    readySound: SoundID.Item74 with { Pitch = 0.20f, Volume = 0.80f }
                );
            }

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.25f, Volume = 1.0f }, owner.Center);
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.05f, Volume = 0.85f }, owner.Center);
                EffectDrawing.SpawnDeicideVortexBurst(owner.MountedCenter, 218f);
                if (owner.whoAmI == Main.myPlayer)
                {
                    WeaponScreenEffectSystem.TriggerFisheye(owner, owner.Center, -0.34f, 0.82f, 0.16f, owner.HeldItem, 1.0f);
                    WeaponScreenEffectSystem.AddCameraPunch(owner, owner.Center, startDir, 8.5f, 11f, 9, 1400f, "DeicideVortexStart", owner.HeldItem, 1.0f);
                }
            }
        }

        _age++;
        _spinAngle += 0.51f;

        if (owner.whoAmI == Main.myPlayer)
        {
            Vector2 toCursor = Main.MouseWorld - owner.Center;
            float dist = toCursor.Length();
            if (dist > 14f)
            {
                float targetSpeed = MathHelper.Lerp(14f, 25.5f, Math.Clamp(dist / 220f, 0f, 1f));
                Vector2 desiredVel = (toCursor / dist) * targetSpeed;
                _flightVelocity = Vector2.Lerp(_flightVelocity, desiredVel, 0.22f);
            }
            else
            {
                _flightVelocity *= 0.90f;
            }
        }

        owner.gravity = 0f;
        owner.noFallDmg = true;
        owner.fallStart = (int)(owner.position.Y / 16f);
        owner.velocity = _flightVelocity;
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;
        owner.ChangeDir(MathF.Cos(_spinAngle) >= 0f ? 1 : -1);

        Projectile.Center = owner.MountedCenter;

        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _flightTrail[i] = _flightTrail[i - 1];
        _flightTrail[0] = owner.MountedCenter;
        _trailCount = keep + 1;

        if (_age % 4 == 0 && owner.whoAmI == Main.myPlayer)
        {
            const float radius = 232f;
            const float radiusSq = radius * radius;
            int tickDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 0.72f));
            int critChance = (int)owner.GetTotalCritChance<OccultDamageClass>();

            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                    continue;
                Vector2 closest = Vector2.Clamp(owner.MountedCenter, npc.Hitbox.TopLeft(), npc.Hitbox.BottomRight());
                if (Vector2.DistanceSquared(owner.MountedCenter, closest) > radiusSq)
                    continue;

                bool crit = Main.rand.Next(100) < critChance;
                int hitDir = npc.Center.X >= owner.Center.X ? 1 : -1;
                owner.ApplyDamageToNPC(npc, tickDmg, Projectile.knockBack * 0.45f, hitDir, crit, ModContent.GetInstance<OccultDamageClass>());

                if (!Main.dedServ)
                    EffectDrawing.SpawnDeicideSlashHit(npc.Center, _spinAngle);
            }
        }

        if (!Main.dedServ)
        {
            Lighting.AddLight(owner.MountedCenter, new Vector3(1.35f, 0.10f, 0.16f));
            if (_age % 10 == 0)
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.05f + Main.rand.NextFloat(-0.15f, 0.20f), Volume = 0.65f }, owner.Center);

            if (_age % 2 == 0)
            {
                Vector2 rim = owner.MountedCenter + _spinAngle.ToRotationVector2() * 95f;
                ParticleSystem.Spawn(
                    Main.rand.NextBool(2) ? EffectDrawing.DeicidePlasmaSparkParticle : EffectDrawing.DeicideVoidEmberParticle,
                    rim,
                    -_flightVelocity * 0.25f + Main.rand.NextVector2Circular(4f, 4f),
                    scaleMult: Main.rand.NextFloat(0.70f, 1.35f),
                    lifetimeOverride: 14
                );
            }
        }

        if (Projectile.timeLeft == 1 && !Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item74 with { Pitch = 0.10f, Volume = 0.85f }, owner.Center);
            EffectDrawing.SpawnDeicideVortexBurst(owner.MountedCenter, 244f);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active)
            return false;

        MeleeWeaponProfile? prof = Profile;
        Texture2D bowTex = TextureAssets.Item[SourceItemType].Value;
        Texture2D? glowTex = (!string.IsNullOrEmpty(prof?.BladeGlowTexture) && ModContent.HasAsset(prof.BladeGlowTexture))
            ? ModContent.Request<Texture2D>(prof.BladeGlowTexture, AssetRequestMode.ImmediateLoad).Value
            : null;

        float lifeP = Math.Clamp(_age / (float)DurationTicks, 0f, 1f);

        EffectDrawing.DrawDeicideCursorVortex(
            Main.spriteBatch,
            owner.MountedCenter,
            _flightTrail.AsSpan(0, _trailCount),
            bowTex,
            glowTex,
            _spinAngle,
            lifeP,
            _seed,
            Main.GameViewMatrix.TransformationMatrix
        );
        return false;
    }
}

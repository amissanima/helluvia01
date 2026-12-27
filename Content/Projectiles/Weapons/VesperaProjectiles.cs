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
using helluvia01.Content.Items;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Projectiles.Weapons;

/// <summary>
/// Парящее готическое витражное зеркало арбалета Vespera (ПКМ, до 3 штук, живёт 10с):
/// само плавно поворачивается в сторону ближайшего врага (приоритет боссам!).
/// </summary>
public sealed class VesperaMirrorProjectile : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private int _age;
    private float _facingAngle;
    private float _reflectFlash;
    private float _seed;

    public float FacingAngle => _facingAngle;
    public int MirrorOrder => (int)Projectile.ai[0];
    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1600;
    }

    public override void SetDefaults()
    {
        Projectile.width = 40;
        Projectile.height = 68;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 600;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
    }

    public override bool? CanDamage() => false;

    public void TriggerReflectFlash(float outAngle)
    {
        _reflectFlash = 1.0f;
        _facingAngle = outAngle;
        if (!Main.dedServ)
            EffectDrawing.SpawnVesperaMirrorReflect(Projectile.Center, outAngle);
    }

    public override void AI()
    {
        VesperaProfile cfg = Profile?.Vespera ?? new VesperaProfile();
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead)
        {
            Projectile.Kill();
            return;
        }

        if (_age == 0)
        {
            _seed = Projectile.identity * 21.7f + 3.3f;
            _facingAngle = Projectile.ai[1];
            EnforceMirrorCap(Projectile.owner, cfg.MaxMirrors);
        }

        // Зеркала больше НЕ исчезают со временем! Живут бесконечно до сброса зажатием ПКМ или замены!
        Projectile.timeLeft = 60;
        _age++;
        Projectile.velocity = Vector2.Zero;
        if (_reflectFlash > 0f)
            _reflectFlash = MathF.Max(0f, _reflectFlash - 0.08f);

        NPC? target = SightbreakerTargetPlayer.FindBossPriorityRicochetTarget(Projectile.Center, cfg.MirrorTargetSearchPx);
        if (target != null)
        {
            float desired = (target.Center - Projectile.Center).ToRotation();
            _facingAngle = _facingAngle.AngleLerp(desired, 0.16f);
        }

        if (!Main.dedServ)
            Lighting.AddLight(Projectile.Center, new Vector3(0.32f, 0.65f, 1.05f));
    }

    private void EnforceMirrorCap(int owner, int maxMirrors)
    {
        int count = 0;
        int oldestIdx = -1;
        int highestAge = -1;

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (!p.active || p.owner != owner || p.type != Type) continue;
            count++;
            if (i != Projectile.whoAmI && p.ModProjectile is VesperaMirrorProjectile vm && vm._age > highestAge)
            {
                highestAge = vm._age;
                oldestIdx = i;
            }
        }

        if (count > maxMirrors && oldestIdx >= 0)
            Main.projectile[oldestIdx].Kill();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        float open01 = MathHelper.SmoothStep(0f, 1f, Math.Clamp(_age / 10f, 0f, 1f));

        EffectDrawing.DrawVesperaMirror(
            Main.spriteBatch,
            Projectile.Center,
            _facingAngle,
            open01,
            _reflectFlash,
            MirrorOrder,
            _seed,
            Main.GameViewMatrix.TransformationMatrix
        );
        return false;
    }
}

/// <summary>
/// Осколок витражного стекла, разлетающийся веером из 6 штук после каскада через 3 зеркала Vespera!
/// </summary>
public sealed class VesperaGlassShard : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private const int TrailCap = 8;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;
    private int _age;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1000;
    }

    public override void SetDefaults()
    {
        Projectile.width = 12;
        Projectile.height = 12;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 110;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.extraUpdates = 1;
    }

    public override void AI()
    {
        _age++;
        if (_age >= 6)
        {
            NPC? target = SightbreakerTargetPlayer.FindBossPriorityRicochetTarget(Projectile.Center, 680f);
            if (target != null)
            {
                float spd = MathF.Max(18f, Projectile.velocity.Length());
                Vector2 desired = (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitX) * spd;
                Projectile.velocity = Vector2.Lerp(Projectile.velocity, desired, 0.16f);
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
            Lighting.AddLight(Projectile.Center, new Vector3(0.32f, 0.68f, 1.05f));
    }

    public override bool PreDraw(ref Color lightColor)
    {
        EffectDrawing.DrawVesperaBolt(
            Main.spriteBatch,
            _trail.AsSpan(0, _trailCount),
            Projectile.Center,
            Projectile.rotation,
            isGlassShard: true,
            Main.GameViewMatrix.TransformationMatrix
        );
        return false;
    }
}

/// <summary>
/// Лунный болт арбалета Vespera (ЛКМ):
/// - Сам по себе — быстрый пробивной болт с сапфирово-серебряным шлейфом;
/// - Пролетая сквозь своё Витражное Зеркало, мгновенно запускает КАСКАДНОЕ ОТРАЖЕНИЕ через ВСЕ
///   установленные зеркала по очереди (+35% урона и +15 пробития брони за каждое зеркало!),
///   а после 3-го зеркала — 100% КРИТ + Соборный Лунный Взрыв + 6 наводящихся осколков витража!
/// </summary>
public sealed class VesperaMoonBolt : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private const int TrailCap = 12;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;
    private static readonly List<VesperaMirrorProjectile> _mirrorScratch = new(4);
    private static readonly HashSet<int> _segmentHitScratch = new();

    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1400;
    }

    public override void SetDefaults()
    {
        Projectile.width = 16;
        Projectile.height = 16;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 180;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.extraUpdates = 1;
    }

    public override void AI()
    {
        if (Projectile.velocity.LengthSquared() > 0.5f)
            Projectile.rotation = Projectile.velocity.ToRotation();

        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = Projectile.Center;
        _trailCount = keep + 1;

        if (!Main.dedServ)
            Lighting.AddLight(Projectile.Center, new Vector3(0.36f, 0.72f, 1.12f));

        // Проверка пролёта сквозь любое своё Витражное Зеркало -> каскадный лунный луч!
        if (Projectile.owner == Main.myPlayer)
        {
            VesperaProfile cfg = Profile?.Vespera ?? new VesperaProfile();
            int mirrorType = ModContent.ProjectileType<VesperaMirrorProjectile>();
            float rSq = cfg.MirrorHitRadiusPx * cfg.MirrorHitRadiusPx;

            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile p = Main.projectile[i];
                if (!p.active || p.owner != Projectile.owner || p.type != mirrorType)
                    continue;
                if (Vector2.DistanceSquared(Projectile.Center, p.Center) <= rSq
                    && p.ModProjectile is VesperaMirrorProjectile firstMirror)
                {
                    ExecuteMirrorCascade(firstMirror, cfg);
                    Projectile.Kill();
                    return;
                }
            }
        }
    }

    private void ExecuteMirrorCascade(VesperaMirrorProjectile firstMirror, VesperaProfile cfg)
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active)
            return;

        // 1. Строим цепочку всех живых зеркал игрока, начиная с поражённого (жадный ближайший сосед)
        _mirrorScratch.Clear();
        _mirrorScratch.Add(firstMirror);

        int mirrorType = ModContent.ProjectileType<VesperaMirrorProjectile>();
        var remaining = new List<VesperaMirrorProjectile>(3);
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (!p.active || p.owner != Projectile.owner || p.type != mirrorType) continue;
            if (p.ModProjectile is VesperaMirrorProjectile m && m != firstMirror)
                remaining.Add(m);
        }

        Vector2 curPos = firstMirror.Projectile.Center;
        while (remaining.Count > 0)
        {
            int bestIdx = 0;
            float bestSq = float.MaxValue;
            for (int k = 0; k < remaining.Count; k++)
            {
                float dSq = Vector2.DistanceSquared(curPos, remaining[k].Projectile.Center);
                if (dSq < bestSq)
                {
                    bestSq = dSq;
                    bestIdx = k;
                }
            }
            VesperaMirrorProjectile next = remaining[bestIdx];
            _mirrorScratch.Add(next);
            curPos = next.Projectile.Center;
            remaining.RemoveAt(bestIdx);
        }

        int totalMirrors = _mirrorScratch.Count;
        bool isRichCascade = totalMirrors >= 3;
        int baseDmg = Math.Max(1, Projectile.damage);
        int baseCrit = (int)owner.GetTotalCritChance(DamageClass.Ranged);

        // 2. Рисуем и наносим урон по всем межзеркальным сегментам (+5% урона, +5% крита, +3% крит-урона за каждое зеркало!)
        for (int m = 0; m < totalMirrors - 1; m++)
        {
            Vector2 a = _mirrorScratch[m].Projectile.Center;
            Vector2 b = _mirrorScratch[m + 1].Projectile.Center;
            float segAngle = (b - a).ToRotation();
            _mirrorScratch[m].TriggerReflectFlash(segAngle);

            int bounceStep = m + 1;
            int segDmg = Math.Max(1, (int)MathF.Round(baseDmg * (1f + bounceStep * cfg.DamageBonusPerMirror)));
            int segCritChance = Math.Clamp(baseCrit + bounceStep * cfg.CritChanceBonusPerMirror, 0, 100);
            float segCritDmgMult = 1f + bounceStep * cfg.CritDamageBonusPerMirror;

            DealBeamSegmentDamage(owner, a, b, cfg.FinalBeamHitWidthPx, segDmg, segCritChance, segCritDmgMult);
            if (!Main.dedServ)
                EffectDrawing.SpawnVesperaBeamSegment(a, b, bounceStep, isRichCascade);
        }

        // 3. Финальный выстрел с ПОСЛЕДНЕГО зеркала -> в ближайшего врага (приоритет боссам!) или по углу зеркала!
        VesperaMirrorProjectile lastMirror = _mirrorScratch[totalMirrors - 1];
        Vector2 lastPos = lastMirror.Projectile.Center;
        NPC? finalTarget = SightbreakerTargetPlayer.FindBossPriorityRicochetTarget(lastPos, cfg.MirrorTargetSearchPx);

        Vector2 finalEnd;
        if (finalTarget != null)
            finalEnd = finalTarget.Center;
        else
            finalEnd = lastPos + lastMirror.FacingAngle.ToRotationVector2() * 760f;

        float finalAngle = (finalEnd - lastPos).SafeNormalize(Vector2.UnitX).ToRotation();
        lastMirror.TriggerReflectFlash(finalAngle);

        int finalDmg = Math.Max(1, (int)MathF.Round(baseDmg * (1f + totalMirrors * cfg.DamageBonusPerMirror)));
        int finalCritChance = Math.Clamp(baseCrit + totalMirrors * cfg.CritChanceBonusPerMirror, 0, 100);
        float finalCritDmgMult = 1f + totalMirrors * cfg.CritDamageBonusPerMirror;

        DealBeamSegmentDamage(owner, lastPos, finalEnd, cfg.FinalBeamHitWidthPx * (isRichCascade ? 1.30f : 1f), finalDmg, finalCritChance, finalCritDmgMult);
        if (!Main.dedServ)
        {
            EffectDrawing.SpawnVesperaBeamSegment(lastPos, finalEnd, totalMirrors, isRichCascade);
            SoundEngine.PlaySound(SoundID.Item27 with { Pitch = 0.10f + totalMirrors * 0.14f, Volume = 0.88f }, lastPos);
            SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.20f + totalMirrors * 0.12f, Volume = 0.78f }, finalEnd);
        }

        // 4. Если прошли все 3 зеркала -> 100% КРИТ Лунный Витражный Взрыв + 6 наводящихся осколков витража!
        if (isRichCascade)
        {
            float rSq = cfg.FullShatterRadiusPx * cfg.FullShatterRadiusPx;
            int blastDmg = Math.Max(1, (int)MathF.Round(finalDmg * cfg.FullShatterDamageMult));
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                    continue;
                Vector2 closest = Vector2.Clamp(finalEnd, npc.Hitbox.TopLeft(), npc.Hitbox.BottomRight());
                if (Vector2.DistanceSquared(finalEnd, closest) <= rSq)
                {
                    int hitDir = npc.Center.X >= finalEnd.X ? 1 : -1;
                    bool bCrit = Main.rand.Next(100) < finalCritChance;
                    int bDmg = bCrit ? Math.Max(1, (int)MathF.Round(blastDmg * finalCritDmgMult)) : blastDmg;
                    owner.ApplyDamageToNPC(npc, bDmg, Projectile.knockBack * 1.2f, hitDir, bCrit, DamageClass.Ranged);
                }
            }

            int shardType = ModContent.ProjectileType<VesperaGlassShard>();
            int shardDmg = Math.Max(1, (int)MathF.Round(finalDmg * cfg.FullShardDamageRatio));
            int count = Math.Max(3, cfg.FullShardCount);
            for (int k = 0; k < count; k++)
            {
                float a = finalAngle + (MathHelper.TwoPi * k / count) + Main.rand.NextFloat(-0.18f, 0.18f);
                Projectile.NewProjectile(
                    Projectile.GetSource_FromThis(),
                    finalEnd,
                    a.ToRotationVector2() * 19f,
                    shardType,
                    shardDmg,
                    Projectile.knockBack * 0.45f,
                    owner.whoAmI
                );
            }

            if (!Main.dedServ)
            {
                EffectDrawing.SpawnVesperaCathedralShatter(finalEnd, cfg.FullShatterRadiusPx);
                float sScale = Profile?.ScreenEffectScale ?? 0.90f;
                WeaponScreenEffectSystem.TriggerFisheye(owner, finalEnd, -0.22f, 0.65f, 0.18f, owner.HeldItem, sScale);
                WeaponScreenEffectSystem.AddCameraPunch(owner, finalEnd, finalAngle.ToRotationVector2(), 6.0f, 10f, 8, 1200f, "VesperaCathedral", owner.HeldItem, sScale);
            }
        }
    }

    private void DealBeamSegmentDamage(Player owner, Vector2 a, Vector2 b, float widthPx, int damage, int critChance, float critDmgMult)
    {
        _segmentHitScratch.Clear();
        float dummy = 0f;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                continue;
            if (!Collision.CheckAABBvLineCollision(npc.position, npc.Size, a, b, widthPx, ref dummy))
                continue;
            if (!_segmentHitScratch.Add(i))
                continue;

            bool crit = Main.rand.Next(100) < critChance;
            int hitDir = npc.Center.X >= a.X ? 1 : -1;
            int finalHitDmg = crit ? Math.Max(1, (int)MathF.Round(damage * critDmgMult)) : damage;
            owner.ApplyDamageToNPC(npc, finalHitDmg, Projectile.knockBack, hitDir, crit, DamageClass.Ranged);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        EffectDrawing.DrawVesperaBolt(
            Main.spriteBatch,
            _trail.AsSpan(0, _trailCount),
            Projectile.Center,
            Projectile.rotation,
            isGlassShard: false,
            Main.GameViewMatrix.TransformationMatrix
        );
        return false;
    }
}

/// <summary>
/// Холдаут витражного арбалета Vespera:
/// - ЛКМ (ai0 == 0): 0.68с (41 тик) -> списывает 1 болт -> лунный болт VesperaMoonBolt;
/// - ПКМ (ai0 == 1): мгновенная (10 тиков) установка готического сапфирового зеркала в курсор (КД 1.5с, до 3 зеркал)!
/// </summary>
public sealed class VesperaHoldout : ModProjectile
{
    public override string Texture => Items.Weapons.Vespera.AssetPath;

    private int _ticks;
    private bool _fired;
    private int _recoveryTicks;
    private float _aimAngle;
    private float _recoilVisual;

    private bool IsMirrorCast => Projectile.ai[0] > 0.5f;
    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1600;
    }

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Ranged;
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

        BowWeaponProfile? prof = Profile;
        VesperaProfile cfg = prof?.Vespera ?? new VesperaProfile();
        int reqTicks = BowChargeSpeedSystem.ResolveChargeTicks(owner, cfg.LmbDrawTicks, prof, isRmb: false);

        if (_ticks == 0)
        {
            _aimAngle = Projectile.velocity.SafeNormalize(new Vector2(owner.direction, 0f)).ToRotation();
            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Unlock with { Pitch = IsMirrorCast ? 0.45f : 0.15f, Volume = 0.48f }, owner.Center);
        }

        if (!_fired && owner.whoAmI == Main.myPlayer)
        {
            Vector2 anchor = CustomBowWeapon.GetPlayerVisualAnchor(owner);
            Vector2 toCursor = Main.MouseWorld - anchor;
            if (toCursor.LengthSquared() > 4f)
                _aimAngle = toCursor.ToRotation();
        }

        Vector2 aimDir = _aimAngle.ToRotationVector2();
        owner.ChangeDir(aimDir.X >= 0f ? 1 : -1);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;
        owner.itemRotation = MathF.Atan2(aimDir.Y * owner.direction, aimDir.X * owner.direction);

        float armRot = _aimAngle - MathHelper.PiOver2;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, armRot);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, armRot - 0.16f * owner.direction);

        _recoilVisual *= 0.72f;
        Projectile.Center = CustomBowWeapon.GetPlayerVisualAnchor(owner) + aimDir * (14f - _recoilVisual);
        Projectile.rotation = _aimAngle;
        Projectile.timeLeft = 2;

        if (_fired)
        {
            _recoveryTicks--;
            if (_recoveryTicks <= 0)
                Projectile.Kill();
            return;
        }

        _ticks++;
        if (_ticks >= reqTicks)
        {
            FireMoonBolt(owner, cfg, prof);

            _fired = true;
            _recoveryTicks = IsMirrorCast ? 4 : 6;
            return;
        }

        if (!IsMirrorCast)
        {
            bool lmbHeld = owner.whoAmI == Main.myPlayer ? (Main.mouseLeft || owner.channel) : owner.channel;
            if (!lmbHeld)
                Projectile.Kill();
        }
    }

    private void FireMoonBolt(Player owner, VesperaProfile cfg, BowWeaponProfile? prof)
    {
        Vector2 aimDir = _aimAngle.ToRotationVector2();
        Vector2 muzzle = CustomBowWeapon.GetPlayerVisualAnchor(owner) + aimDir * (prof?.MuzzleForwardOffset ?? 28f);

        if (owner.whoAmI == Main.myPlayer)
        {
            int finalDamage = Projectile.damage;
            float finalKb = Projectile.knockBack;

            CrossbowPlayer cbPlayer = owner.GetModPlayer<CrossbowPlayer>();
            bool foundAmmo;
            cbPlayer.AllowBoltConsumptionNow = true;
            try
            {
                foundAmmo = owner.PickAmmo(
                    owner.HeldItem,
                    out _,
                    out _,
                    out int pickedDamage,
                    out float pickedKb,
                    out _,
                    dontConsume: false
                );
                if (foundAmmo)
                {
                    finalDamage = Math.Max(1, pickedDamage);
                    finalKb = pickedKb;
                }
            }
            finally
            {
                cbPlayer.AllowBoltConsumptionNow = false;
            }

            if (!foundAmmo)
                return;

            Projectile.NewProjectile(
                Projectile.GetSource_FromThis(),
                muzzle,
                aimDir * cfg.BoltSpeed,
                ModContent.ProjectileType<VesperaMoonBolt>(),
                finalDamage,
                finalKb,
                owner.whoAmI,
                ai0: 0f,
                ai1: 0f,
                ai2: SourceItemType
            );
        }

        _recoilVisual = 8.0f;
        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item5 with { Pitch = 0.22f, Volume = 0.82f }, muzzle);
            EffectDrawing.SpawnVesperaMuzzleShot(muzzle, _aimAngle);
            if (owner.whoAmI == Main.myPlayer)
                WeaponScreenEffectSystem.AddCameraPunch(owner, muzzle, -aimDir, 2.8f, 9f, 6, 850f, "VesperaShot", owner.HeldItem, prof?.ScreenEffectScale ?? 0.90f);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active)
            return false;

        BowWeaponProfile? prof = Profile;
        VesperaProfile cfg = prof?.Vespera ?? new VesperaProfile();
        Texture2D tex = TextureAssets.Item[SourceItemType].Value;
        float scale = prof?.Scale ?? 0.40f;
        Vector2 origin = tex.Size() * 0.5f;
        Vector2 screenPos = Projectile.Center - Main.screenPosition;
        SpriteEffects fx = owner.direction < 0 ? SpriteEffects.FlipVertically : SpriteEffects.None;

        Main.EntitySpriteDraw(tex, screenPos, null, lightColor, _aimAngle, origin, scale, fx, 0);

        if (!string.IsNullOrEmpty(prof?.BladeGlowTexture) && ModContent.HasAsset(prof.BladeGlowTexture))
        {
            Texture2D glowTex = ModContent.Request<Texture2D>(prof.BladeGlowTexture, AssetRequestMode.ImmediateLoad).Value;
            float pulse = 0.88f + 0.12f * MathF.Sin(Main.GlobalTimeWrappedHourly * 9f);
            Main.EntitySpriteDraw(glowTex, screenPos, null, Color.White * pulse, _aimAngle, origin, scale, fx, 0);
        }

        if (!_fired && !IsMirrorCast)
        {
            int reqTicks = BowChargeSpeedSystem.ResolveChargeTicks(owner, cfg.LmbDrawTicks, prof, isRmb: false);
            float c01 = Math.Clamp(_ticks / (float)Math.Max(1, reqTicks), 0f, 1f);
            EffectDrawing.DrawVesperaDrawVfx(Main.spriteBatch, Projectile.Center, _aimAngle, c01);
        }

        return false;
    }
}

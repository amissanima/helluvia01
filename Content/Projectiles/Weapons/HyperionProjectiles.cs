#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Projectiles.Weapons;

/// <summary>
/// Призма-Реле лука Hyperion (ПКМ):
/// - Пока зажат ПКМ: игрок вращает телеграф реле прямо в сторону курсора; при отпускании направление фиксируется!
/// - При попадании стрелы ЛКМ в реле: реле стреляет мощным хитскан-лазером по телеграфу (+100% урона от ЛКМ = 2.0x);
/// - Если этот хитскан-лазер попадает в ЕЩЁ ОДНО реле — то мгновенно переизлучает лазер по своему телеграфу,
///   добавляя ещё +100% урона (3.0x / 4.0x!) и ГАРАНТИРОВАННЫЙ 100% КРИТ!
/// </summary>
public sealed class HyperionVortexRelay : ModProjectile
{
    public override string Texture => "helluvia01/Content/Assets/Items/Weapons/HyperionRelay";

    private int _age;
    private int _maxAge = 720;
    private bool _aimLocked;
    private float _aimAngle;
    private float _pulse01;
    private int _retriggerCooldown;
    private float _seed;
    private bool _linkedToAnotherRelay;
    private float _telegraphPreviewLen = 900f;

    public bool IsAimLocked => _aimLocked;
    public float AimAngle => _aimAngle;
    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2400;
    }

    public override void SetDefaults()
    {
        Projectile.width = 56;
        Projectile.height = 56;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 720;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => false;

    /// <summary>
    /// Запускает хитскан-лазер по направлению телеграфа с рекурсивной цепочкой в другие реле!
    /// </summary>
    public void FireHitscanChainLaser(Player owner, int baseLmbDamage, float knockback, int chainHop, HashSet<int> visitedRelayIndices, HyperionProfile cfg)
    {
        if (_retriggerCooldown > 0 || visitedRelayIndices.Contains(Projectile.whoAmI))
            return;

        visitedRelayIndices.Add(Projectile.whoAmI);
        _retriggerCooldown = Math.Max(6, cfg.RelayRetriggerCooldownTicks);
        _pulse01 = 1.0f;

        Vector2 dir = _aimAngle.ToRotationVector2();
        Vector2 startWorld = Projectile.Center + dir * 28f;
        Vector2 maxEnd = ResolveTileEnd(startWorld, dir, cfg.LaserRangePx);

        int nextRelayIdx = -1;
        float bestRelayDist = Vector2.Distance(startWorld, maxEnd);
        int relayType = Type;

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            if (i == Projectile.whoAmI || visitedRelayIndices.Contains(i)) continue;
            Projectile cand = Main.projectile[i];
            if (!cand.active || cand.owner != Projectile.owner || cand.type != relayType) continue;
            if (cand.ModProjectile is not HyperionVortexRelay otherRelay || otherRelay._retriggerCooldown > 0) continue;

            float dummy = 0f;
            if (!Collision.CheckAABBvLineCollision(cand.Center - new Vector2(36f, 36f), new Vector2(72f, 72f), startWorld, maxEnd, cfg.LaserHitWidthPx, ref dummy))
                continue;

            float d = Vector2.Distance(startWorld, cand.Center);
            if (d < bestRelayDist)
            {
                bestRelayDist = d;
                nextRelayIdx = i;
            }
        }

        Vector2 actualEnd = nextRelayIdx >= 0 ? Main.projectile[nextRelayIdx].Center : maxEnd;

        float totalMult = 1f + cfg.FirstRelayDamageBonus + chainHop * cfg.ChainRelayBonusPerHop;
        int laserDmg = Math.Max(1, (int)MathF.Round(baseLmbDamage * totalMult));
        bool guaranteedCrit = chainHop >= 1;
        int critChance = (int)owner.GetTotalCritChance(DamageClass.Ranged);

        if (owner.whoAmI == Main.myPlayer)
        {
            float dummy = 0f;
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                    continue;
                if (!Collision.CheckAABBvLineCollision(npc.position, npc.Size, startWorld, actualEnd, cfg.LaserHitWidthPx, ref dummy))
                    continue;

                bool crit = guaranteedCrit || Main.rand.Next(100) < critChance;
                int hitDir = dir.X >= 0f ? 1 : -1;
                owner.ApplyDamageToNPC(npc, laserDmg, knockback * (1.15f + 0.25f * chainHop), hitDir, crit, DamageClass.Ranged);
            }
        }

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = Math.Min(0.85f, 0.35f + chainHop * 0.22f), Volume = 0.88f }, startWorld);
            EffectDrawing.SpawnHyperionPrismaticLaser(startWorld, actualEnd, _aimAngle, chainHop);
            if (owner.whoAmI == Main.myPlayer)
            {
                WeaponScreenEffectSystem.AddCameraPunch(owner, startWorld, -dir, 4.4f + chainHop * 1.8f, 10f, 7, 1300f, "HyperionLaser", owner.HeldItem, 0.96f);
                if (guaranteedCrit)
                    WeaponScreenEffectSystem.TriggerFisheye(owner, actualEnd, -0.22f, 0.72f, 0.16f, owner.HeldItem, 0.96f);
            }
        }

        if (nextRelayIdx >= 0 && Main.projectile[nextRelayIdx].ModProjectile is HyperionVortexRelay nextRelay)
            nextRelay.FireHitscanChainLaser(owner, baseLmbDamage, knockback, chainHop + 1, visitedRelayIndices, cfg);
    }

    private static Vector2 ResolveTileEnd(Vector2 start, Vector2 dir, float maxLenPx)
    {
        const float step = 16f;
        int steps = (int)(maxLenPx / step);
        Vector2 cur = start;
        for (int i = 1; i <= steps; i++)
        {
            Vector2 next = start + dir * (i * step);
            Point tile = next.ToTileCoordinates();
            if (WorldGen.InWorld(tile.X, tile.Y, 2) && WorldGen.SolidTile(tile.X, tile.Y))
                return next;
            cur = next;
        }
        return cur;
    }

    public override void AI()
    {
        HyperionProfile cfg = Profile?.Hyperion ?? new HyperionProfile();
        Player owner = Main.player[Projectile.owner];

        if (_age == 0)
        {
            _seed = Projectile.identity * 27.3f + 4.9f;
            _maxAge = Math.Max(120, cfg.RelayDurationTicks);
            Projectile.timeLeft = _maxAge;
            _aimAngle = Projectile.ai[0];
            _aimLocked = false;
            _pulse01 = 1.0f;
            EnforceRelayCap(Projectile.owner, cfg.MaxActiveRelays);
        }

        _age++;
        if (_retriggerCooldown > 0) _retriggerCooldown--;
        _pulse01 = MathF.Max(0f, _pulse01 - 0.08f);

        if (!_aimLocked)
        {
            bool rmbStillHeld = owner.active && !owner.dead && owner.whoAmI == Main.myPlayer
                && Main.mouseRight && !owner.mouseInterface && !Main.mapFullscreen;

            if (rmbStillHeld)
            {
                Vector2 toMouse = Main.MouseWorld - Projectile.Center;
                if (toMouse.LengthSquared() > 18f * 18f)
                    _aimAngle = toMouse.ToRotation();
            }
            else
            {
                _aimLocked = true;
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item91 with { Pitch = 0.55f, Volume = 0.72f }, Projectile.Center);
                    EffectDrawing.SpawnHyperionRelayDeploy(Projectile.Center, _aimAngle);
                }
            }
        }

        Vector2 dir = _aimAngle.ToRotationVector2();
        Vector2 startW = Projectile.Center + dir * 28f;
        Vector2 endW = startW + dir * 1150f;
        _linkedToAnotherRelay = false;
        _telegraphPreviewLen = 1150f;

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            if (i == Projectile.whoAmI) continue;
            Projectile other = Main.projectile[i];
            if (!other.active || other.owner != Projectile.owner || other.type != Type) continue;
            float dummy = 0f;
            if (Collision.CheckAABBvLineCollision(other.Center - new Vector2(36f, 36f), new Vector2(72f, 72f), startW, endW, 44f, ref dummy))
            {
                float d = Vector2.Distance(startW, other.Center);
                if (d < _telegraphPreviewLen)
                {
                    _telegraphPreviewLen = d;
                    _linkedToAnotherRelay = true;
                }
            }
        }

        if (!Main.dedServ && _age % 8 == 0)
        {
            ParticleSystem.Spawn(
                EffectDrawing.HyperionVortexSparkParticle,
                Projectile.Center + Main.rand.NextVector2Circular(22f, 22f),
                dir * 1.4f + Main.rand.NextVector2Circular(1.0f, 1.0f),
                scaleMult: Main.rand.NextFloat(0.45f, 0.85f),
                lifetimeOverride: 14
            );
        }
    }

    private void EnforceRelayCap(int owner, int maxRelays)
    {
        int count = 0;
        int oldestIdx = -1;
        int lowestTime = int.MaxValue;
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (!p.active || p.owner != owner || p.type != Type) continue;
            count++;
            if (i != Projectile.whoAmI && p.timeLeft < lowestTime)
            {
                lowestTime = p.timeLeft;
                oldestIdx = i;
            }
        }
        if (count > maxRelays && oldestIdx >= 0)
            Main.projectile[oldestIdx].Kill();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        float open01 = MathHelper.SmoothStep(0f, 1f, Math.Clamp(_age / 10f, 0f, 1f))
            * MathHelper.SmoothStep(0f, 1f, Math.Clamp(Projectile.timeLeft / 20f, 0f, 1f));
        EffectDrawing.DrawHyperionPrismRelay(
            Main.spriteBatch,
            Projectile.Center,
            _aimAngle,
            _telegraphPreviewLen,
            isAimingNow: !_aimLocked,
            isLinkedToAnotherRelay: _linkedToAnotherRelay,
            open01,
            _pulse01,
            _seed
        );
        return false;
    }
}

/// <summary>
/// Гиперзвуковая бирюзовая плазменная стрела Hyperion (ЛКМ):
/// - Компактный хитбокс (12×12 / 16×16 Тахионное Копьё с перецентрированием);
/// - При попадании в любое Призма-Реле мгновенно запускает хитскан-лазер по телеграфу реле!
/// </summary>
public sealed class HyperionTachyonArrow : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private const int TrailCap = 14;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;

    private Vector2 _prevCenter;
    private bool _hasPrev;
    private bool _configured;
    private bool IsTachyon => Projectile.ai[0] > 0.5f;
    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1800;
    }

    public override void SetDefaults()
    {
        Projectile.width = 12;
        Projectile.height = 12;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.arrow = true;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 180;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.extraUpdates = 2;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 10;
    }

    public override void AI()
    {
        if (!_configured)
        {
            _configured = true;
            _prevCenter = Projectile.Center;
            if (IsTachyon)
            {
                Vector2 oldC = Projectile.Center;
                Projectile.width = 16;
                Projectile.height = 16;
                Projectile.Center = oldC;
                Projectile.penetrate = 4;
                Projectile.extraUpdates = 3;
            }
        }

        if (!_hasPrev)
        {
            _hasPrev = true;
            _prevCenter = Projectile.Center;
        }

        if (Projectile.velocity.LengthSquared() > 0.5f)
            Projectile.rotation = Projectile.velocity.ToRotation();

        if (Projectile.owner == Main.myPlayer)
        {
            Player owner = Main.player[Projectile.owner];
            HyperionProfile cfg = Profile?.Hyperion ?? new HyperionProfile();
            int relayType = ModContent.ProjectileType<HyperionVortexRelay>();
            float hitRSq = cfg.RelayHitRadiusPx * cfg.RelayHitRadiusPx;
            Vector2 ab = Projectile.Center - _prevCenter;
            float abLenSq = ab.LengthSquared();

            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile r = Main.projectile[i];
                if (!r.active || r.owner != Projectile.owner || r.type != relayType)
                    continue;
                if (r.ModProjectile is not HyperionVortexRelay relay || !relay.IsAimLocked)
                    continue;

                float t = abLenSq > 0.001f ? Math.Clamp(Vector2.Dot(r.Center - _prevCenter, ab) / abLenSq, 0f, 1f) : 0f;
                Vector2 closest = _prevCenter + ab * t;
                if (Vector2.DistanceSquared(r.Center, closest) > hitRSq)
                    continue;

                var visited = new HashSet<int>();
                relay.FireHitscanChainLaser(owner, Projectile.damage, Projectile.knockBack, chainHop: 0, visited, cfg);
                Projectile.Kill();
                return;
            }
        }

        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = Projectile.Center;
        _trailCount = keep + 1;
        _prevCenter = Projectile.Center;

        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, IsTachyon ? new Vector3(0.45f, 1.32f, 1.35f) : new Vector3(0.32f, 0.98f, 1.05f));
            if (IsTachyon && Main.rand.NextBool(2))
            {
                ParticleSystem.Spawn(
                    EffectDrawing.HyperionCyanNeedleParticle,
                    Projectile.Center + Main.rand.NextVector2Circular(8f, 8f),
                    -Projectile.velocity * 0.14f,
                    scaleMult: Main.rand.NextFloat(0.55f, 1.15f),
                    lifetimeOverride: 10
                );
            }
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (!Main.dedServ)
            EffectDrawing.SpawnHyperionHitSpark(target.Center, Projectile.rotation, IsTachyon);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        EffectDrawing.DrawHyperionArrow(
            Main.spriteBatch,
            _trail.AsSpan(0, _trailCount),
            Projectile.Center,
            Projectile.rotation,
            IsTachyon,
            Main.GameViewMatrix.TransformationMatrix
        );
        return false;
    }
}

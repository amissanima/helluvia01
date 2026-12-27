#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.DamageClasses;
using helluvia01.Content.Graphics;
using helluvia01.Content.Items;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Projectiles.Weapons;

public sealed class CrimsonRevenantBolt : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private const int ExpandTicks = 3;
    private const int ActiveDamageEndTick = 4;
    private const int MuzzleFollowEndTick = 3;

    private Vector2 _beamStart;
    private float _beamAngle;
    private float _beamLength;
    private bool _hitTile;
    private int _age;
    private int _maxLife = 22;
    private int _lockedTargetType;
    private bool _initialized;
    private bool _spawnedEndBurst;
    private float _seed;

    private int LockedNpcIndex => (int)Projectile.ai[0] - 1;
    private bool IsEmpoweredLock => Projectile.ai[0] > 0.5f;
    private int SourceItemType => (int)Projectile.ai[2];

    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2400;
        ProjectileID.Sets.CultistIsResistantTo[Type] = false;
    }

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.penetrate = -1;
        Projectile.timeLeft = 22;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage() =>
        _initialized && _age >= 1 && _age <= ActiveDamageEndTick ? null : false;

    public override bool? CanHitNPC(NPC target)
    {
        if (IsEmpoweredLock && TryGetValidLockedTarget(out NPC? locked) && locked != null)
            return target.whoAmI == locked.whoAmI ? null : false;

        return null;
    }

    private bool TryGetValidLockedTarget(out NPC? target)
    {
        target = null;
        int idx = LockedNpcIndex;
        if ((uint)idx >= Main.maxNPCs)
            return false;

        NPC candidate = Main.npc[idx];
        if (!candidate.active || candidate.friendly || candidate.dontTakeDamage || candidate.life <= 0)
            return false;

        if (_lockedTargetType > 0 && candidate.type != _lockedTargetType)
            return false;

        target = candidate;
        return true;
    }

    private Vector2 ComputeCurrentMuzzle(Player owner, Vector2 aimDir)
    {
        if (!owner.active || owner.dead)
            return Projectile.Center;

        Vector2 anchor = CustomBowWeapon.GetPlayerVisualAnchor(owner);
        float muzzleOffset = Profile?.MuzzleForwardOffset ?? 22f;
        Vector2 muzzle = anchor + aimDir * muzzleOffset;
        return Collision.CanHitLine(anchor, 1, 1, muzzle, 1, 1) ? muzzle : anchor;
    }

    private void InitializeBeam()
    {
        _initialized = true;
        _seed = Projectile.identity * 17.37f + 3.1f;
        _lockedTargetType = (int)Projectile.ai[1];

        BowWeaponProfile? cfg = Profile;
        _maxLife = IsEmpoweredLock
            ? (cfg?.EmpoweredBeamDurationTicks ?? 28)
            : (cfg?.BeamDurationTicks ?? 22);
        Projectile.timeLeft = _maxLife;

        Player owner = Main.player[Projectile.owner];
        Vector2 aimDir = Projectile.velocity.SafeNormalize(new Vector2(owner.active ? owner.direction : 1, 0f));
        _beamAngle = aimDir.ToRotation();
        _beamStart = ComputeCurrentMuzzle(owner, aimDir);
        Projectile.Center = _beamStart;
        Projectile.rotation = _beamAngle;

        float maxRange = cfg?.BeamRangePx ?? 880f;
        if (IsEmpoweredLock && TryGetValidLockedTarget(out NPC? locked) && locked != null)
        {
            Vector2 toTarget = locked.Center - _beamStart;
            float dist = toTarget.Length();
            if (dist > 4f)
            {
                aimDir = toTarget / dist;
                _beamAngle = aimDir.ToRotation();
                _beamStart = ComputeCurrentMuzzle(owner, aimDir);
                Projectile.Center = _beamStart;
                Projectile.rotation = _beamAngle;
                dist = Vector2.Distance(_beamStart, locked.Center);
            }

            _beamLength = Math.Clamp(dist + 210f, 320f, MathF.Max(maxRange, dist + 210f));
            _hitTile = false;
        }
        else
        {
            _beamLength = RaycastBeamLength(_beamStart, aimDir, maxRange, out _hitTile);
        }
    }

    private static float RaycastBeamLength(Vector2 start, Vector2 dir, float maxRange, out bool hitTile)
    {
        hitTile = false;
        const float coarseStep = 10f;
        float traveled = 0f;

        while (traveled < maxRange)
        {
            traveled = MathF.Min(maxRange, traveled + coarseStep);
            Vector2 probe = start + dir * traveled;
            if (Collision.SolidCollision(probe - new Vector2(3f, 3f), 6, 6))
            {
                float fine = MathF.Max(0f, traveled - coarseStep);
                while (fine < traveled)
                {
                    fine += 2f;
                    Vector2 fineProbe = start + dir * fine;
                    if (Collision.SolidCollision(fineProbe - new Vector2(2f, 2f), 4, 4))
                    {
                        hitTile = true;
                        return MathF.Max(28f, fine);
                    }
                }

                hitTile = true;
                return MathF.Max(28f, traveled);
            }
        }

        return maxRange;
    }

    private float GetExpandProgress()
    {
        float raw = Math.Clamp(_age / (float)ExpandTicks, 0f, 1f);
        return 1f - MathF.Pow(1f - raw, 3.0f);
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (!_initialized || _beamLength <= 4f)
            return false;

        float reach = _beamLength * GetExpandProgress();
        Vector2 end = _beamStart + _beamAngle.ToRotationVector2() * reach;
        float hitWidth = IsEmpoweredLock
            ? (Profile?.EmpoweredBeamHitWidthPx ?? 46f)
            : (Profile?.BeamHitWidthPx ?? 32f);

        float collisionPoint = 0f;
        return Collision.CheckAABBvLineCollision(
            targetHitbox.TopLeft(),
            targetHitbox.Size(),
            _beamStart,
            end,
            hitWidth,
            ref collisionPoint
        );
    }

    public override void AI()
    {
        if (!_initialized)
            InitializeBeam();

        _age++;
        Player owner = Main.player[Projectile.owner];

        if (_age <= MuzzleFollowEndTick && owner.active && !owner.dead)
        {
            if (IsEmpoweredLock && TryGetValidLockedTarget(out NPC? locked) && locked != null)
            {
                Vector2 anchor = CustomBowWeapon.GetPlayerVisualAnchor(owner);
                Vector2 lockDir = (locked.Center - anchor).SafeNormalize(_beamAngle.ToRotationVector2());
                _beamAngle = lockDir.ToRotation();
                _beamStart = ComputeCurrentMuzzle(owner, lockDir);
                float dist = Vector2.Distance(_beamStart, locked.Center);
                float maxRange = Profile?.BeamRangePx ?? 880f;
                _beamLength = Math.Clamp(dist + 210f, 320f, MathF.Max(maxRange, dist + 210f));
            }
            else
            {
                Vector2 dir = _beamAngle.ToRotationVector2();
                _beamStart = ComputeCurrentMuzzle(owner, dir);
            }

            Projectile.Center = _beamStart;
            Projectile.rotation = _beamAngle;
        }

        if (Main.dedServ)
            return;

        float p = Math.Clamp(_age / (float)_maxLife, 0f, 1f);
        float expand = GetExpandProgress();
        float fade = p < 0.22f ? 1f : MathF.Pow(1f - (p - 0.22f) / 0.78f, 1.35f);
        Vector2 forward = _beamAngle.ToRotationVector2();
        Vector2 perp = new(-forward.Y, forward.X);

        if (!_spawnedEndBurst && expand >= 0.96f)
        {
            _spawnedEndBurst = true;
            Vector2 endPos = _beamStart + forward * _beamLength;
            if (_hitTile)
            {
                EffectDrawing.SpawnCrimsonRevenantImpact(endPos, _beamAngle, empowered: IsEmpoweredLock);
                EffectDrawing.SpawnParallaxNeedleWave(
                    endPos,
                    count: 14,
                    minSpeed: 8f,
                    maxSpeed: 22f,
                    glowColor: Profile?.PrimaryColor ?? new Color(238, 18, 48),
                    coreColor: Profile?.CoreColor ?? new Color(255, 234, 240),
                    drag: 0.88f,
                    minLife: 8,
                    maxLife: 16,
                    lengthScale: 1.0f,
                    coneAngle: _beamAngle + MathHelper.Pi,
                    coneSpread: 1.35f
                );
                ParticleSystem.SpawnBurst(ParticlePresets.AbyssAsh, endPos, 8, 2f, 8f, 0.85f, 1.3f);
            }
        }

        Vector3 lightColor = (IsEmpoweredLock
            ? new Vector3(1.50f, 0.24f, 0.30f)
            : (Profile?.BladeLight ?? new Vector3(1.20f, 0.14f, 0.24f))) * fade;

        if (fade > 0.05f)
        {
            float liveLen = _beamLength * expand;
            const int lightSteps = 8;
            for (int i = 0; i <= lightSteps; i++)
            {
                float frac = i / (float)lightSteps;
                Lighting.AddLight(_beamStart + forward * (liveLen * frac), lightColor * (1.1f - frac * 0.45f));
            }
        }

        if (_age >= 2 && _age <= _maxLife - 4)
        {
            int count = IsEmpoweredLock ? 4 : 2;
            float liveLen = _beamLength * expand;
            for (int i = 0; i < count; i++)
            {
                float u = Main.rand.NextFloat(0.05f, 0.96f);
                float sideSpan = (IsEmpoweredLock ? 20f : 14f) * (1f - u * 0.65f);
                Vector2 pos = _beamStart + forward * (liveLen * u) + perp * Main.rand.NextFloat(-sideSpan, sideSpan);
                Vector2 vel = forward * Main.rand.NextFloat(2.5f, 8.5f)
                    + perp * Main.rand.NextFloat(-2.4f, 2.4f);

                ParticleSystem.Spawn(
                    Main.rand.NextBool(2) ? ParticlePresets.AbyssAsh : ParticlePresets.CrimsonNeedle,
                    pos,
                    vel,
                    scaleMult: Main.rand.NextFloat(0.70f, IsEmpoweredLock ? 1.35f : 1.05f) * fade,
                    lifetimeOverride: Main.rand.Next(10, 18)
                );
            }
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Player owner = Main.player[Projectile.owner];
        RevenantMarkProfile markCfg = Profile?.RevenantMark ?? new RevenantMarkProfile();
        CrimsonRevenantMarkGlobalNPC mark = target.GetGlobalNPC<CrimsonRevenantMarkGlobalNPC>();

        bool isExecutionThirdHit = IsEmpoweredLock
            && (target.whoAmI == LockedNpcIndex || mark.GetStacks(Projectile.owner) >= markCfg.StacksBeforeHoming);

        if (isExecutionThirdHit)
        {
            mark.ConsumeStacks(Projectile.owner);
            mark.ArmExecutionKillBlast(Projectile.owner, damageDone, markCfg);
            mark.TryDetonateImmediately(target, owner, damageDone, markCfg);

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.15f, Volume = 0.95f }, target.Center);
                EffectDrawing.SpawnCrimsonRevenantImpact(target.Center, _beamAngle, empowered: true);
                EffectDrawing.SpawnParallaxNeedleWave(
                    target.Center,
                    count: 26,
                    minSpeed: 12f,
                    maxSpeed: 34f,
                    glowColor: new Color(242, 20, 52),
                    coreColor: new Color(255, 214, 128),
                    drag: 0.90f,
                    minLife: 12,
                    maxLife: 22,
                    lengthScale: 1.45f,
                    coneAngle: _beamAngle,
                    coneSpread: 1.15f
                );
                ParticleSystem.SpawnBurst(ParticlePresets.CrimsonStar, target.Center, 12, 3f, 12f, 1.35f, 2.2f);
                ParticleSystem.SpawnBurst(ParticlePresets.AbyssAsh, target.Center, 12, 2f, 10f, 1.1f, 1.8f);

                if (Projectile.owner == Main.myPlayer)
                    WeaponScreenEffectSystem.TriggerFisheye(owner, target.Center, strength: 0.34f, radius: 0.62f, decay: 0.17f, item: owner.HeldItem, weaponBaseScale: Profile?.ScreenEffectScale ?? 1f);
            }
        }
        else
        {
            mark.AddStack(target, Projectile.owner, markCfg);

            if (!Main.dedServ)
            {
                EffectDrawing.SpawnCrimsonRevenantImpact(target.Center, _beamAngle, empowered: false);
                ParticleSystem.SpawnBurst(ParticlePresets.CrimsonNeedle, target.Center, 10, 4f, 12f, 0.85f, 1.35f);
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (!_initialized || _beamLength <= 4f)
            return false;

        BowWeaponProfile? cfg = Profile;
        float progress = Math.Clamp(_age / (float)_maxLife, 0f, 1f);
        float expand = GetExpandProgress();

        EffectDrawing.DrawCrimsonRevenantFullBeam(
            sb: Main.spriteBatch,
            startWorld: _beamStart,
            beamAngle: _beamAngle,
            fullLengthPx: _beamLength,
            expandProgress: expand,
            lifeProgress: progress,
            empowered: IsEmpoweredLock,
            seed: _seed,
            ageTicks: _age,
            darkColor: cfg?.DarkColor ?? new Color(8, 1, 6),
            primaryColor: cfg?.PrimaryColor ?? new Color(238, 18, 48),
            accentColor: cfg?.AccentColor ?? new Color(255, 182, 68),
            coreColor: cfg?.CoreColor ?? new Color(255, 234, 240),
            visualScale: cfg?.BeamVisualScale ?? 0.85f,
            transformMatrix: Main.GameViewMatrix.TransformationMatrix
        );

        return false;
    }
}

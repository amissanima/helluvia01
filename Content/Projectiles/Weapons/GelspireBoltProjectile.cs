#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Projectiles.Weapons;

/// <summary>
/// Упругий гель-болт арбалета Gelspire:
/// - Рикошетит до 6 раз (+2!) от блоков и врагов, агрессивно отдавая приоритет мобам в прямой видимости;
/// - Каждый рикошет ускоряет болт, меняет шлейф (алый <-> фиолетовый) и добавляет +22% урона (до +132% на 6-м отскоке!);
/// - Пролетая сквозь Гель-Призму (ПКМ), расщепляется на 3 заряженных рикошетящих болта!
/// </summary>
public sealed class GelspireBoltProjectile : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private const int TrailCap = 12;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;

    private int _bounces;
    private int _baseDamage;
    private int _lastHitNpc = -1;
    private int _retargetDelayTicks;
    private bool _initialized;

    private bool AlreadySplit => Projectile.ai[1] > 0.5f;
    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1200;
    }

    public override void SetDefaults()
    {
        Projectile.width = 12;
        Projectile.height = 12;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 260;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.extraUpdates = 1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 10;
    }

    public override void AI()
    {
        GelspireProfile cfg = Profile?.Gelspire ?? new GelspireProfile();

        if (!_initialized)
        {
            _initialized = true;
            _baseDamage = Math.Max(1, Projectile.damage);
            _bounces = Math.Clamp((int)MathF.Round(Projectile.ai[0]), 0, cfg.MaxBounces);
            ApplyBounceDamageScale();
        }

        if (_retargetDelayTicks > 0)
            _retargetDelayTicks--;

        // После отскока — лёгкое донаведение на приоритетного моба в прямой видимости, чтобы болт не улетал в пустоту!
        if (_bounces > 0 && _retargetDelayTicks == 0 && Projectile.velocity.LengthSquared() > 4f)
        {
            NPC? mob = FindBestMobBounceTarget(_lastHitNpc, Projectile.Center, cfg.BounceHomingRadiusPx, requireLineOfSight: true);
            if (mob != null)
            {
                float spd = Projectile.velocity.Length();
                Vector2 curDir = Projectile.velocity / spd;
                Vector2 desiredDir = (mob.Center - Projectile.Center).SafeNormalize(curDir);
                Projectile.velocity = Vector2.Lerp(curDir, desiredDir, 0.10f).SafeNormalize(desiredDir) * spd;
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
        {
            bool isRuby = (_bounces % 2 == 0);
            Lighting.AddLight(Projectile.Center, isRuby ? new Vector3(0.95f, 0.22f, 0.45f) : new Vector3(0.68f, 0.24f, 1.0f));
        }

        if (!AlreadySplit && Projectile.owner == Main.myPlayer)
        {
            int prismType = ModContent.ProjectileType<GelspirePrismProjectile>();
            float splitR = cfg.PrismSplitRadiusPx;
            float splitRSq = splitR * splitR;

            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile p = Main.projectile[i];
                if (!p.active || p.owner != Projectile.owner || p.type != prismType)
                    continue;
                if (Vector2.DistanceSquared(Projectile.Center, p.Center) <= splitRSq
                    && p.ModProjectile is GelspirePrismProjectile prism && prism.IsDeployed)
                {
                    prism.SplitIncomingBolt(Projectile.velocity, _baseDamage, Projectile.knockBack);
                    Projectile.Kill();
                    return;
                }
            }
        }
    }

    private void ApplyBounceDamageScale()
    {
        GelspireProfile cfg = Profile?.Gelspire ?? new GelspireProfile();
        float mult = 1f + _bounces * cfg.DamageBonusPerBounce;
        Projectile.damage = Math.Max(1, (int)MathF.Round(_baseDamage * mult));
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        GelspireProfile cfg = Profile?.Gelspire ?? new GelspireProfile();
        if (_bounces >= cfg.MaxBounces)
        {
            SpawnBounceVfx(target.Center, Projectile.rotation);
            Projectile.Kill();
            return;
        }

        _bounces++;
        _lastHitNpc = target.whoAmI;
        ApplyBounceDamageScale();

        float newSpeed = MathF.Min(36f, Projectile.velocity.Length() * cfg.SpeedMultPerBounce);
        NPC? nextTarget = FindBestMobBounceTarget(target.whoAmI, target.Center, cfg.BounceHomingRadiusPx, requireLineOfSight: false);

        if (nextTarget != null)
        {
            Vector2 dir = (nextTarget.Center - Projectile.Center).SafeNormalize(Vector2.UnitX);
            Projectile.velocity = dir * newSpeed;
            _retargetDelayTicks = 2;
        }
        else
        {
            // Если других мобов нет — короткий отскок в сторону, после 10 тиков сможет докрутить обратно в цель
            float bounceAng = Projectile.velocity.ToRotation() + MathHelper.Pi + Main.rand.NextFloat(-0.75f, 0.75f);
            Projectile.velocity = bounceAng.ToRotationVector2() * newSpeed;
            _lastHitNpc = -1;
            _retargetDelayTicks = 12;
        }

        Projectile.timeLeft = Math.Max(Projectile.timeLeft, 105);
        SpawnBounceVfx(Projectile.Center, Projectile.velocity.ToRotation());
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        GelspireProfile cfg = Profile?.Gelspire ?? new GelspireProfile();
        if (_bounces >= cfg.MaxBounces)
        {
            SpawnBounceVfx(Projectile.Center, oldVelocity.ToRotation());
            return true;
        }

        _bounces++;
        _lastHitNpc = -1;
        ApplyBounceDamageScale();

        Vector2 reflected = oldVelocity;
        if (MathF.Abs(Projectile.velocity.X - oldVelocity.X) > 0.1f)
            reflected.X = -oldVelocity.X;
        if (MathF.Abs(Projectile.velocity.Y - oldVelocity.Y) > 0.1f)
            reflected.Y = -oldVelocity.Y;

        float newSpeed = MathF.Min(36f, reflected.Length() * cfg.SpeedMultPerBounce);
        Vector2 baseDir = reflected.SafeNormalize(Vector2.UnitX);

        // Приоритет на мобов при отскоке от стены: с прямой видимостью — чёткий довод в моба!
        NPC? nearLos = FindBestMobBounceTarget(-1, Projectile.Center, cfg.BounceHomingRadiusPx, requireLineOfSight: true);
        if (nearLos != null)
        {
            baseDir = (nearLos.Center - Projectile.Center).SafeNormalize(baseDir);
        }
        else
        {
            NPC? nearAny = FindBestMobBounceTarget(-1, Projectile.Center, cfg.BounceHomingRadiusPx, requireLineOfSight: false);
            if (nearAny != null)
            {
                Vector2 toNpc = (nearAny.Center - Projectile.Center).SafeNormalize(baseDir);
                baseDir = Vector2.Lerp(baseDir, toNpc, 0.72f).SafeNormalize(baseDir);
            }
        }

        Projectile.velocity = baseDir * newSpeed;
        Projectile.timeLeft = Math.Max(Projectile.timeLeft, 105);
        _retargetDelayTicks = 2;
        SpawnBounceVfx(Projectile.Center, Projectile.velocity.ToRotation());
        return false;
    }

    /// <summary>
    /// Приоритетный поиск мобов: исключает безвредных существ, сильно предпочитает цели в прямой видимости
    /// и отдаёт приоритет обычным мобам перед боссами (но свободно бьёт босса, если рядом нет мобов).
    /// </summary>
    internal static NPC? FindBestMobBounceTarget(int excludeNpc, Vector2 origin, float maxRangePx, bool requireLineOfSight)
    {
        float maxSq = maxRangePx * maxRangePx;
        float bestScore = float.MaxValue;
        NPC? best = null;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            if (i == excludeNpc) continue;
            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                continue;
            if (NPCID.Sets.CountsAsCritter[npc.type])
                continue;

            float dSq = Vector2.DistanceSquared(origin, npc.Center);
            if (dSq > maxSq)
                continue;

            bool hasLos = Collision.CanHitLine(origin, 4, 4, npc.position, npc.width, npc.height);
            if (requireLineOfSight && !hasLos)
                continue;

            // Приоритет на мобов (!boss) и цели в прямой видимости
            float mobWeight = npc.boss ? 1.45f : 0.72f;
            float losWeight = hasLos ? 0.50f : 1.00f;
            float score = dSq * mobWeight * losWeight;

            if (score < bestScore)
            {
                bestScore = score;
                best = npc;
            }
        }
        return best;
    }

    private void SpawnBounceVfx(Vector2 pos, float angle)
    {
        if (Main.dedServ)
            return;

        bool isRuby = (_bounces % 2 == 0);
        SoundEngine.PlaySound(SoundID.Item56 with { Pitch = -0.15f + Math.Min(_bounces, 6) * 0.12f, Volume = 0.65f }, pos);
        EffectDrawing.SpawnGelspireBounceRing(pos, angle, isRuby, _bounces);
        ParticleSystem.SpawnBurst(
            isRuby ? EffectDrawing.GelspireRubyGelParticle : EffectDrawing.GelspireVioletGelParticle,
            pos, 6 + _bounces * 2, 2.5f, 11f, 0.7f, 1.3f
        );
    }

    public override bool PreDraw(ref Color lightColor)
    {
        EffectDrawing.DrawGelspireBolt(
            Main.spriteBatch,
            _trail.AsSpan(0, _trailCount),
            Projectile.Center,
            Projectile.rotation,
            _bounces,
            AlreadySplit,
            Main.GameViewMatrix.TransformationMatrix
        );
        return false;
    }
}

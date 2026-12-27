#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Buffs;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Projectiles.Weapons;

/// <summary>
/// Огненный параболический магма-фаербол арбалета Pyroclast (3D-шейдер MinaCosmicPlanet.fxb):
/// - При касании тайлов или врагов взрывается (400px ЛКМ / 200px ПКМ), вешает HellfireIncinerationDebuff
///   и оставляет на 2.0 сек остаточную магмовую зону (PyroclastMagmaZone), наносящую 100% урона одного взрыва!
/// </summary>
public sealed class PyroclastMagmaFireball : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private const int TrailCap = 22;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;

    private int _age;
    private float _seed;
    private bool _detonated;

    private bool IsRmbReduced => Projectile.ai[0] > 0.5f;
    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1600;
    }

    public override void SetDefaults()
    {
        Projectile.width = 28;
        Projectile.height = 28;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 240;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = false;
    }

    public override void AI()
    {
        PyroclastProfile cfg = Profile?.Pyroclast ?? new PyroclastProfile();
        if (_age == 0)
            _seed = Projectile.identity * 17.3f + 3.1f;

        _age++;

        Projectile.velocity.Y = MathF.Min(26f, Projectile.velocity.Y + cfg.FireballGravity);
        if (Projectile.velocity.LengthSquared() > 0.5f)
            Projectile.rotation = Projectile.velocity.ToRotation();

        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = Projectile.Center;
        _trailCount = keep + 1;

        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, new Vector3(1.35f, 0.45f, 0.12f));
            if (_age % 2 == 0)
            {
                ParticleSystem.Spawn(
                    EffectDrawing.TartarusEmberParticle,
                    Projectile.Center + Main.rand.NextVector2Circular(12f, 12f),
                    -Projectile.velocity * 0.18f + Main.rand.NextVector2Circular(2.2f, 2.2f),
                    scaleMult: Main.rand.NextFloat(0.85f, 1.55f),
                    lifetimeOverride: 16
                );

                Dust d = Dust.NewDustPerfect(
                    Projectile.Center + Main.rand.NextVector2Circular(10f, 10f),
                    DustID.Torch,
                    -Projectile.velocity * 0.14f + Main.rand.NextVector2Circular(1.8f, 1.8f),
                    Scale: Main.rand.NextFloat(1.3f, 2.1f)
                );
                d.noGravity = true;
            }
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone) => Detonate(target.whoAmI);
    public override bool OnTileCollide(Vector2 oldVelocity) { Detonate(-1); return true; }
    public override void OnKill(int timeLeft) => Detonate(-1);

    private void Detonate(int directHitNpc)
    {
        if (_detonated)
            return;
        _detonated = true;

        BowWeaponProfile? prof = Profile;
        PyroclastProfile cfg = prof?.Pyroclast ?? new PyroclastProfile();
        Player owner = Main.player[Projectile.owner];

        float radius = IsRmbReduced ? cfg.RmbExplosionRadiusPx : cfg.LmbExplosionRadiusPx;
        float radiusSq = radius * radius;
        Vector2 epic = Projectile.Center;
        int debuffType = ModContent.BuffType<HellfireIncinerationDebuff>();

        if (directHitNpc >= 0 && directHitNpc < Main.maxNPCs && Main.npc[directHitNpc].active)
            Main.npc[directHitNpc].AddBuff(debuffType, cfg.HellfireDebuffTicks);

        if (Projectile.owner == Main.myPlayer && owner.active)
        {
            int critChance = (int)owner.GetTotalCritChance(DamageClass.Ranged);
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                if (i == directHitNpc)
                    continue;

                NPC npc = Main.npc[i];
                if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                    continue;

                Vector2 closest = Vector2.Clamp(epic, npc.Hitbox.TopLeft(), npc.Hitbox.BottomRight());
                if (Vector2.DistanceSquared(epic, closest) > radiusSq)
                    continue;

                bool crit = Main.rand.Next(100) < critChance;
                int hitDir = npc.Center.X >= epic.X ? 1 : -1;
                owner.ApplyDamageToNPC(npc, Projectile.damage, Projectile.knockBack * 1.25f, hitDir, crit, DamageClass.Ranged);
                npc.AddBuff(debuffType, cfg.HellfireDebuffTicks);
            }

            // Остаточная горящая зона на 2.0 сек — суммарно наносит 100% урона одного взрыва!
            Projectile.NewProjectile(
                Projectile.GetSource_FromThis(),
                epic,
                Vector2.Zero,
                ModContent.ProjectileType<PyroclastMagmaZone>(),
                Projectile.damage,
                0f,
                Projectile.owner,
                ai0: radius,
                ai1: 0f,
                ai2: SourceItemType
            );
        }

        if (Main.dedServ)
            return;

        SoundEngine.PlaySound(SoundID.Item14 with { Pitch = IsRmbReduced ? -0.10f : -0.35f, Volume = IsRmbReduced ? 0.85f : 1.0f }, epic);
        SoundEngine.PlaySound(SoundID.DD2_ExplosiveTrapExplode with { Pitch = IsRmbReduced ? -0.05f : -0.25f, Volume = IsRmbReduced ? 0.78f : 0.95f }, epic);

        EffectDrawing.SpawnPyroclastExplosionVfx(epic, radius);

        EffectDrawing.SpawnParallaxNeedleWave(
            epic, count: IsRmbReduced ? 18 : 34, minSpeed: 12f, maxSpeed: IsRmbReduced ? 34f : 48f,
            glowColor: new Color(255, 84, 18), coreColor: new Color(255, 232, 138),
            drag: 0.90f, minLife: 10, maxLife: 22, lengthScale: IsRmbReduced ? 1.15f : 1.55f
        );
        ParticleSystem.SpawnBurst(EffectDrawing.TartarusEmberParticle, epic, IsRmbReduced ? 16 : 28, 4f, 18f, 1.0f, 2.2f);

        if (Projectile.owner == Main.myPlayer && owner.active)
        {
            float sScale = prof?.ScreenEffectScale ?? 1f;
            float power = IsRmbReduced ? 0.62f : 1.0f;
            WeaponScreenEffectSystem.TriggerFisheye(owner, epic, -0.34f * power, 0.80f * power, 0.16f, owner.HeldItem, sScale);
            WeaponScreenEffectSystem.TriggerPixelSort(owner, epic, 0.48f * power, -MathHelper.PiOver2, 0.12f, 0.22f, 0.18f, owner.HeldItem, sScale);
            WeaponScreenEffectSystem.AddCameraPunch(owner, epic, -Vector2.UnitY, 9.5f * power, 11f, 11, 1500f, "PyroclastBlast", owner.HeldItem, sScale);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        float diam = IsRmbReduced ? 56f : 74f;
        EffectDrawing.DrawPyroclastFireballTrailAndBody(
            Main.spriteBatch,
            _trail.AsSpan(0, _trailCount),
            Projectile.Center,
            diam,
            _seed,
            Main.GameViewMatrix.TransformationMatrix
        );
        return false;
    }
}

/// <summary>
/// Остаточная раскалённая магмовая зона Pyroclast после взрыва (живёт ровно 2.0 сек = 120 тиков):
/// за 10 тиков (каждые 12 тиков) наносит суммарно 100% урона одного взрыва всем врагам в радиусе зоны!
/// </summary>
public sealed class PyroclastMagmaZone : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private int _age;
    private int _maxAge = 120;
    private float _seed;

    private float ZoneRadiusPx => Math.Clamp(Projectile.ai[0], 100f, 520f);
    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1600;
    }

    public override void SetDefaults()
    {
        Projectile.width = 40;
        Projectile.height = 40;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 120;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => false;

    public override void AI()
    {
        PyroclastProfile cfg = Profile?.Pyroclast ?? new PyroclastProfile();
        if (_age == 0)
        {
            _seed = Projectile.identity * 23.7f + 5.1f;
            _maxAge = Math.Max(24, cfg.LingeringZoneDurationTicks); // 120 тиков = 2.0 сек!
            Projectile.timeLeft = _maxAge;
        }

        _age++;

        int interval = Math.Max(4, cfg.LingeringZoneTickInterval); // 12 тиков -> ровно 10 тиков за 120 тиков!
        int totalTicksCount = Math.Max(1, _maxAge / interval);

        if (_age % interval == 0 && Projectile.owner == Main.myPlayer)
        {
            Player owner = Main.player[Projectile.owner];
            if (owner.active)
            {
                float r = ZoneRadiusPx;
                float rSq = r * r;
                int perTickDmg = Math.Max(1, (int)MathF.Round((Projectile.damage * cfg.LingeringZoneTotalDamageRatio) / totalTicksCount));
                int critChance = (int)owner.GetTotalCritChance(DamageClass.Ranged);
                int debuffType = ModContent.BuffType<HellfireIncinerationDebuff>();

                for (int i = 0; i < Main.maxNPCs; i++)
                {
                    NPC npc = Main.npc[i];
                    if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                        continue;

                    Vector2 closest = Vector2.Clamp(Projectile.Center, npc.Hitbox.TopLeft(), npc.Hitbox.BottomRight());
                    if (Vector2.DistanceSquared(Projectile.Center, closest) > rSq)
                        continue;

                    bool crit = Main.rand.Next(100) < critChance;
                    int hitDir = npc.Center.X >= Projectile.Center.X ? 1 : -1;
                    owner.ApplyDamageToNPC(npc, perTickDmg, 0.25f, hitDir, crit, DamageClass.Ranged);
                    npc.AddBuff(debuffType, Math.Max(90, cfg.HellfireDebuffTicks / 2));
                }
            }
        }

        if (!Main.dedServ)
        {
            float lifeP = Math.Clamp(_age / (float)_maxAge, 0f, 1f);
            float fade = MathHelper.SmoothStep(0f, 1f, Math.Clamp((1f - lifeP) / 0.22f, 0f, 1f));
            Lighting.AddLight(Projectile.Center, new Vector3(1.10f, 0.34f, 0.08f) * fade);

            if (_age % 2 == 0)
            {
                float r = ZoneRadiusPx;
                Vector2 pt = Projectile.Center + Main.rand.NextVector2Circular(r * 0.92f, r * 0.92f);
                ParticleSystem.Spawn(
                    Main.rand.NextBool(3) ? EffectDrawing.UmbralDarkWispParticle : EffectDrawing.TartarusEmberParticle,
                    pt,
                    new Vector2(Main.rand.NextFloat(-1.4f, 1.4f), Main.rand.NextFloat(-4.8f, -1.5f)),
                    scaleMult: Main.rand.NextFloat(0.65f, 1.35f),
                    lifetimeOverride: Main.rand.Next(14, 24)
                );
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        float lifeP = Math.Clamp(_age / (float)Math.Max(1, _maxAge), 0f, 1f);
        EffectDrawing.DrawPyroclastLingeringZone(
            Main.spriteBatch,
            Projectile.Center,
            ZoneRadiusPx,
            lifeP,
            _seed,
            Main.GameViewMatrix.TransformationMatrix
        );
        return false;
    }
}

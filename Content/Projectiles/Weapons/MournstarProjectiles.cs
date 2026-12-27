#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.DamageClasses;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Projectiles.Weapons;

/// <summary>
/// Стрелы лука Mournstar:
/// - ai[0] == 0: Красная стрела ЛКМ (+1 к числу N; прямой урон лишь 30% -> без решения уравнения лук слабый!);
/// - ai[0] == 1: Фиолетовая стрела ПКМ (×2 к числу N; прямой урон лишь 30%);
/// - ai[0] == 2: Триединое Эхо — 6 самонаводящихся копий пустоты (при идеальной детонации T, делящегося на 3)!
/// </summary>
public sealed class MournstarDyingStarSpike : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private const int TrailCap = 14;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;
    private float _seed;
    private int _age;
    private bool _init;

    private byte Variant => (byte)Math.Clamp((int)MathF.Round(Projectile.ai[0]), 0, 2);
    private int FullWeaponDamage => Math.Max(1, (int)MathF.Round(Projectile.ai[1]));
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
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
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
        if (!_init)
        {
            _init = true;
            _seed = Projectile.identity * 21.3f + 4.1f;
            if (Variant == 2)
            {
                Projectile.penetrate = 1;
                Projectile.tileCollide = false;
                Projectile.extraUpdates = 1;
                Projectile.timeLeft = 140;
            }
        }

        _age++;

        if (Variant == 2 && _age >= 8)
        {
            NPC? target = SightbreakerTargetPlayer.FindBossPriorityRicochetTarget(Projectile.Center, 1420f);
            if (target != null)
            {
                float spd = MathHelper.Clamp(Projectile.velocity.Length() * 1.038f, 16f, 35f);
                Vector2 desired = (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitX);
                Vector2 cur = Projectile.velocity.SafeNormalize(Vector2.UnitX);
                Projectile.velocity = Vector2.Lerp(cur, desired, 0.16f).SafeNormalize(desired) * spd;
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
            Lighting.AddLight(Projectile.Center, Variant == 0 ? new Vector3(1.15f, 0.14f, 0.36f) : new Vector3(0.85f, 0.22f, 1.32f));
            if (_age % 3 == 0)
            {
                ParticleSystem.Spawn(
                    Variant == 0 ? EffectDrawing.MournstarCrimsonSparkParticle : EffectDrawing.MournstarVioletShardParticle,
                    Projectile.Center + Main.rand.NextVector2Circular(8f, 8f),
                    -Projectile.velocity * 0.12f,
                    scaleMult: Main.rand.NextFloat(0.55f, 1.05f),
                    lifetimeOverride: 11
                );
            }
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MournstarProfile cfg = Profile?.Mournstar ?? new MournstarProfile();

        if (Variant < 2 && Projectile.owner == Main.myPlayer && target.TryGetGlobalNPC(out MournstarGravityGlobalNPC mg))
        {
            bool isPurple = Variant == 1;
            int refDmg = FullWeaponDamage > 1 ? FullWeaponDamage : Projectile.damage;
            mg.ApplyOperation(target, Projectile.owner, isPurple, refDmg, cfg);
        }

        if (!Main.dedServ)
            EffectDrawing.SpawnMournstarArrowHit(target.Center, Projectile.rotation, Variant > 0);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        EffectDrawing.DrawMournstarArrow(
            Main.spriteBatch,
            _trail.AsSpan(0, _trailCount),
            Projectile.Center,
            Projectile.rotation,
            Variant,
            _seed,
            Main.GameViewMatrix.TransformationMatrix
        );
        return false;
    }
}

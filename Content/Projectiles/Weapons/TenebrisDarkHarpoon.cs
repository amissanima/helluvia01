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
/// Сверхмощный сгусток тёмной энергии в форме гарпуна с абсурдно длинными шипами (ПКМ Tenebris Harpoon).
/// Пронзает врагов насквозь с огромной скоростью, сотрясая экран и оставляя разломы.
/// </summary>
public sealed class TenebrisDarkHarpoon : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private const int TrailCap = 18;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;
    private int _age;
    private float _seed;
    private bool _burstOnKill;

    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2400;
    }

    public override void SetDefaults()
    {
        Projectile.width = 48;
        Projectile.height = 48;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 80;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.extraUpdates = 1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 12;
    }

    public override void AI()
    {
        if (_age == 0)
        {
            _seed = Projectile.identity * 27.3f + 2.9f;
            Projectile.rotation = Projectile.velocity.SafeNormalize(Vector2.UnitX).ToRotation();
        }

        _age++;
        if (Projectile.velocity.LengthSquared() > 1f)
            Projectile.rotation = Projectile.velocity.ToRotation();

        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = Projectile.Center;
        _trailCount = keep + 1;

        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, new Vector3(0.32f, 0.85f, 1.55f));
            Vector2 backDir = -Projectile.rotation.ToRotationVector2();
            if (_age % 2 == 0)
            {
                ParticleSystem.Spawn(
                    Main.rand.NextBool(2) ? EffectDrawing.TenebrisDarkNeedleParticle : EffectDrawing.TenebrisVoidWispParticle,
                    Projectile.Center + Main.rand.NextVector2Circular(24f, 24f),
                    backDir * Main.rand.NextFloat(6f, 16f) + Main.rand.NextVector2Circular(3f, 3f),
                    scaleMult: Main.rand.NextFloat(1.0f, 1.85f),
                    lifetimeOverride: Main.rand.Next(10, 18)
                );
            }
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Main.dedServ)
            return;

        Player owner = Main.player[Projectile.owner];
        float screenScale = Profile?.ScreenEffectScale ?? 1f;
        float angle = Projectile.rotation;

        SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.18f, Volume = 0.92f }, target.Center);
        EffectDrawing.SpawnTenebrisHarpoonImpact(target.Center, angle);

        EffectDrawing.SpawnParallaxNeedleWave(
            target.Center,
            count: 28,
            minSpeed: 14f,
            maxSpeed: 46f,
            glowColor: new Color(24, 128, 255),
            coreColor: Color.White,
            drag: 0.90f,
            minLife: 10,
            maxLife: 22,
            lengthScale: 1.65f,
            coneAngle: angle,
            coneSpread: 1.05f
        );

        ParticleSystem.SpawnBurst(EffectDrawing.TenebrisVoidWispParticle, target.Center, 14, 3f, 14f, 1.1f, 2.0f);
        ParticleSystem.SpawnBurst(EffectDrawing.StormStarParticle, target.Center, 8, 3f, 11f, 1.2f, 2.0f);

        if (!_burstOnKill && Projectile.owner == Main.myPlayer && owner.active)
        {
            _burstOnKill = true;
            WeaponScreenEffectSystem.TriggerFisheye(owner, target.Center, -0.34f, 0.72f, 0.17f, owner.HeldItem, screenScale);
            WeaponScreenEffectSystem.TriggerPixelSort(owner, target.Center, 0.52f, angle, 0.12f, 0.22f, 0.19f, owner.HeldItem, screenScale);
            WeaponScreenEffectSystem.AddCameraPunch(owner, target.Center, angle.ToRotationVector2(), 8.5f, 11f, 10, 1300f, "TenebrisHarpoonHit", owner.HeldItem, screenScale);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        TenebrisHarpoonProfile cfg = Profile?.TenebrisHarpoon ?? new TenebrisHarpoonProfile();
        EffectDrawing.DrawTenebrisDarkHarpoon(
            Main.spriteBatch,
            _trail.AsSpan(0, _trailCount),
            Projectile.Center,
            Projectile.rotation,
            cfg.HarpoonBarbLengthPx,
            _seed,
            _age,
            Main.GameViewMatrix.TransformationMatrix
        );
        return false;
    }
}

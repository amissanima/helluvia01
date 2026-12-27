#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Projectiles.Weapons;

/// <summary>
/// Маленький серебряный осколок лука Argentveil (50% урона):
/// рикошетит слегка назад от места столкновения и падает вниз под гравитацией!
/// </summary>
public sealed class ArgentveilSilverShard : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private const int TrailCap = 8;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1000;
    }

    public override void SetDefaults()
    {
        Projectile.width = 10;
        Projectile.height = 10;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 80;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 16;
    }

    public override void AI()
    {
        Projectile.velocity.Y = MathF.Min(16f, Projectile.velocity.Y + 0.34f);
        Projectile.velocity.X *= 0.985f;
        if (Projectile.velocity.LengthSquared() > 0.5f)
            Projectile.rotation = Projectile.velocity.ToRotation();

        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = Projectile.Center;
        _trailCount = keep + 1;

        if (!Main.dedServ)
            Lighting.AddLight(Projectile.Center, new Vector3(0.55f, 0.72f, 0.95f));
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (!Main.dedServ)
            EffectDrawing.SpawnArgentveilHitSpark(target.Center, Projectile.rotation);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        EffectDrawing.DrawArgentveilArrow(
            Main.spriteBatch,
            _trail.AsSpan(0, _trailCount),
            Projectile.Center,
            Projectile.rotation,
            isPhantomShot: false,
            isSmallShard: true,
            Main.GameViewMatrix.TransformationMatrix
        );
        return false;
    }
}

/// <summary>
/// Сверхбыстрый сквозной стальной/серебряный снаряд лука Argentveil:
/// - Пробивает всех врагов насквозь;
/// - При попадании раскалывается на 2 маленьких серебряных осколка, рикошетящих слегка назад и падающих вниз (50% урона)!
/// </summary>
public sealed class ArgentveilSilverArrow : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

    private const int TrailCap = 12;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;

    private bool IsPhantomShot => Projectile.ai[0] > 0.5f;
    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1600;
    }

    public override void SetDefaults()
    {
        Projectile.width = 12;
        Projectile.height = 12;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.arrow = true;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 180;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.extraUpdates = 2;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 14;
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
        {
            Lighting.AddLight(Projectile.Center, IsPhantomShot ? new Vector3(0.85f, 0.98f, 1.32f) : new Vector3(0.65f, 0.82f, 1.08f));
            if (Main.rand.NextBool(IsPhantomShot ? 2 : 4))
            {
                ParticleSystem.Spawn(
                    EffectDrawing.ArgentveilSilverSparkParticle,
                    Projectile.Center + Main.rand.NextVector2Circular(5f, 5f),
                    -Projectile.velocity * 0.10f,
                    scaleMult: Main.rand.NextFloat(0.45f, 0.85f),
                    lifetimeOverride: 11
                );
            }
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        ArgentveilProfile cfg = Profile?.Argentveil ?? new ArgentveilProfile();

        if (Projectile.owner == Main.myPlayer)
        {
            Vector2 backDir = -Projectile.velocity.SafeNormalize(Vector2.UnitX);
            int shardDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * cfg.ShardDamageRatio));
            int shardType = ModContent.ProjectileType<ArgentveilSilverShard>();

            for (int s = -1; s <= 1; s += 2)
            {
                Vector2 shardVel = backDir.RotatedBy(s * Main.rand.NextFloat(0.32f, 0.62f)) * Main.rand.NextFloat(4.8f, 7.6f);
                shardVel.Y -= Main.rand.NextFloat(3.4f, 5.4f);
                Projectile.NewProjectile(
                    Projectile.GetSource_FromThis(),
                    target.Center + backDir * 10f,
                    shardVel,
                    shardType,
                    shardDmg,
                    Projectile.knockBack * 0.45f,
                    Projectile.owner
                );
            }
        }

        if (!Main.dedServ)
            EffectDrawing.SpawnArgentveilHitSpark(target.Center, Projectile.rotation);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        EffectDrawing.DrawArgentveilArrow(
            Main.spriteBatch,
            _trail.AsSpan(0, _trailCount),
            Projectile.Center,
            Projectile.rotation,
            IsPhantomShot,
            isSmallShard: false,
            Main.GameViewMatrix.TransformationMatrix
        );
        return false;
    }
}

/// <summary>
/// Грациозный серебряный фантом-лучник:
/// натягивает лук и выпускает сквозную стрелу в ближайшего врага с +35% урона игрока!
/// </summary>
public sealed class ArgentveilPhantomArcher : ModProjectile
{
    public override string Texture => Items.Weapons.Argentveil.AssetPath;

    private const int DrawTicks = 9;
    private const int FadeOutTicks = 12;

    private int _age;
    private bool _fired;
    private float _aimAngle;
    private float _seed;

    private int Facing => Projectile.ai[0] < 0f ? -1 : 1;
    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1600;
    }

    public override void SetDefaults()
    {
        Projectile.width = 28;
        Projectile.height = 42;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = DrawTicks + FadeOutTicks + 2;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => false;

    public override void AI()
    {
        ArgentveilProfile cfg = Profile?.Argentveil ?? new ArgentveilProfile();

        if (_age == 0)
        {
            _seed = Projectile.identity * 19.7f + 2.3f;
            _aimAngle = Projectile.velocity.SafeNormalize(new Vector2(Facing, 0f)).ToRotation();
        }

        _age++;

        NPC? target = SightbreakerTargetPlayer.FindBossPriorityRicochetTarget(Projectile.Center, cfg.PhantomSearchRadiusPx);
        if (target != null)
            _aimAngle = (target.Center - Projectile.Center).ToRotation();

        if (!_fired && _age >= DrawTicks)
        {
            _fired = true;
            Vector2 dir = _aimAngle.ToRotationVector2();
            Vector2 muzzle = Projectile.Center + dir * 24f;

            if (Projectile.owner == Main.myPlayer)
            {
                Projectile.NewProjectile(
                    Projectile.GetSource_FromThis(),
                    muzzle,
                    dir * (cfg.ArrowSpeed * 1.15f),
                    ModContent.ProjectileType<ArgentveilSilverArrow>(),
                    Projectile.damage,
                    Projectile.knockBack,
                    Projectile.owner,
                    ai0: 1f,
                    ai1: 0f,
                    ai2: SourceItemType
                );
            }

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item5 with { Pitch = 0.50f, Volume = 0.78f }, muzzle);
                EffectDrawing.SpawnArgentveilMuzzle(muzzle, _aimAngle, isPhantom: true);
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        BowWeaponProfile? prof = Profile;
        Texture2D bowTex = TextureAssets.Item[SourceItemType].Value;
        Texture2D? glowTex = (!string.IsNullOrEmpty(prof?.BladeGlowTexture) && ModContent.HasAsset(prof.BladeGlowTexture))
            ? ModContent.Request<Texture2D>(prof.BladeGlowTexture, AssetRequestMode.ImmediateLoad).Value
            : null;

        float drawP = Math.Clamp(_age / (float)DrawTicks, 0f, 1f);
        float alpha = _age <= DrawTicks
            ? MathHelper.SmoothStep(0.35f, 1f, drawP)
            : Math.Clamp(1f - (_age - DrawTicks) / (float)FadeOutTicks, 0f, 1f);
        int facing = MathF.Cos(_aimAngle) >= 0f ? 1 : -1;

        EffectDrawing.DrawArgentveilPhantomVisual(
            Main.spriteBatch,
            Projectile.Center,
            bowTex,
            glowTex,
            _aimAngle,
            facing,
            _fired ? 1f : drawP,
            alpha,
            _seed,
            Main.GameViewMatrix.TransformationMatrix
        );
        return false;
    }
}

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
using helluvia01.Content.Items.Ammo;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Projectiles.Weapons;

/// <summary>
/// Базовый сверхбыстрый снаряд болта для под-класса арбалетов (extraUpdates = 2, плоская траектория, чёткий шлейф).
/// </summary>
public abstract class CustomCrossbowBoltProjectile : ModProjectile
{
    private const int TrailCap = 12;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;
    protected int _age;

    protected virtual string? GlowTexturePath => null;
    protected virtual Color StreakPrimaryColor => new(195, 212, 232);
    protected virtual Color StreakCoreColor => Color.White;
    protected virtual Vector3 LightRgb => new(0.22f, 0.26f, 0.32f);
    protected virtual float GravityStartTick => 48f;
    protected virtual float GravityPerTick => 0.065f;
    protected virtual float BoltVisualScale => 0.46f;
    protected virtual int BaseArmorPenetration => 0;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1200;
    }

    public override void SetDefaults()
    {
        Projectile.width = 14;
        Projectile.height = 14;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 240;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.extraUpdates = 2; // Сверхбыстрый арбалетный болт!
        Projectile.ArmorPenetration = BaseArmorPenetration;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 10;
    }

    public override void AI()
    {
        _age++;

        if (GravityPerTick > 0f && _age > GravityStartTick)
            Projectile.velocity.Y = MathF.Min(24f, Projectile.velocity.Y + GravityPerTick);

        if (Projectile.velocity.LengthSquared() > 0.5f)
            Projectile.rotation = Projectile.velocity.ToRotation();

        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = Projectile.Center;
        _trailCount = keep + 1;

        if (!Main.dedServ)
        {
            if (LightRgb.LengthSquared() > 0.01f)
                Lighting.AddLight(Projectile.Center, LightRgb);
            OnBoltTrailTick();
        }
    }

    protected virtual void OnBoltTrailTick() { }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (!Main.dedServ)
            SpawnImpactVfx(target.Center, Projectile.rotation);
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Dig with { Pitch = 0.25f, Volume = 0.48f }, Projectile.Center);
            SpawnImpactVfx(Projectile.Center, oldVelocity.ToRotation());
        }
        return true;
    }

    protected virtual void SpawnImpactVfx(Vector2 pos, float angle)
    {
        EffectDrawing.SpawnParallaxNeedleWave(
            pos, 6, 6f, 18f,
            StreakPrimaryColor, StreakCoreColor, 0.88f, 6, 12, 0.72f,
            coneAngle: angle + MathHelper.Pi, coneSpread: 1.05f
        );
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Texture2D tex = TextureAssets.Projectile[Type].Value;
        Texture2D? glowTex = !string.IsNullOrEmpty(GlowTexturePath) && ModContent.HasAsset(GlowTexturePath)
            ? ModContent.Request<Texture2D>(GlowTexturePath, AssetRequestMode.ImmediateLoad).Value
            : null;

        EffectDrawing.DrawCrossbowBoltVisual(
            Main.spriteBatch,
            tex,
            glowTex,
            _trail.AsSpan(0, _trailCount),
            Projectile.Center,
            Projectile.rotation,
            BoltVisualScale,
            lightColor,
            StreakPrimaryColor,
            StreakCoreColor
        );
        return false;
    }
}

public sealed class IronBoltProjectile : CustomCrossbowBoltProjectile
{
    public override string Texture => IronBolt.AssetPath;
    protected override int BaseArmorPenetration => 5;
    protected override Color StreakPrimaryColor => new(168, 184, 206);
    protected override Color StreakCoreColor => new(242, 248, 255);
    protected override Vector3 LightRgb => new(0.14f, 0.16f, 0.20f);
}

public sealed class FlamingBoltProjectile : CustomCrossbowBoltProjectile
{
    public override string Texture => FlamingBolt.AssetPath;
    protected override string GlowTexturePath => FlamingBolt.GlowAssetPath;
    protected override Color StreakPrimaryColor => new(255, 96, 22);
    protected override Color StreakCoreColor => new(255, 228, 148);
    protected override Vector3 LightRgb => new(0.92f, 0.36f, 0.08f);

    protected override void OnBoltTrailTick()
    {
        if (_age % 3 == 0)
        {
            Dust d = Dust.NewDustPerfect(
                Projectile.Center + Main.rand.NextVector2Circular(4f, 4f),
                DustID.Torch,
                -Projectile.velocity * 0.12f + Main.rand.NextVector2Circular(1.2f, 1.2f),
                Scale: Main.rand.NextFloat(0.95f, 1.45f)
            );
            d.noGravity = true;
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        base.OnHitNPC(target, hit, damageDone);
        target.AddBuff(BuffID.OnFire, 300);

        // Небольшая огненная вспышка 48px при попадании
        if (Projectile.owner == Main.myPlayer)
        {
            Player owner = Main.player[Projectile.owner];
            int splashDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 0.40f));
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                if (i == target.whoAmI) continue;
                NPC n = Main.npc[i];
                if (!n.active || n.friendly || n.dontTakeDamage || n.life <= 0) continue;
                if (Vector2.DistanceSquared(target.Center, n.Center) <= 52f * 52f)
                {
                    owner.ApplyDamageToNPC(n, splashDmg, 1.5f, n.Center.X >= target.Center.X ? 1 : -1, false, DamageClass.Ranged);
                    n.AddBuff(BuffID.OnFire, 180);
                }
            }
        }
    }

    protected override void SpawnImpactVfx(Vector2 pos, float angle)
    {
        base.SpawnImpactVfx(pos, angle);
        ParticleSystem.SpawnBurst(EffectDrawing.TartarusEmberParticle, pos, 8, 2.5f, 9f, 0.8f, 1.35f);
    }
}

public sealed class FrostburnBoltProjectile : CustomCrossbowBoltProjectile
{
    public override string Texture => FrostburnBolt.AssetPath;
    protected override string GlowTexturePath => FrostburnBolt.GlowAssetPath;
    protected override Color StreakPrimaryColor => new(88, 214, 255);
    protected override Color StreakCoreColor => new(238, 252, 255);
    protected override Vector3 LightRgb => new(0.24f, 0.72f, 1.05f);

    protected override void OnBoltTrailTick()
    {
        if (_age % 3 == 0)
        {
            Dust d = Dust.NewDustPerfect(
                Projectile.Center + Main.rand.NextVector2Circular(4f, 4f),
                DustID.IceTorch,
                -Projectile.velocity * 0.12f + Main.rand.NextVector2Circular(1.2f, 1.2f),
                Scale: Main.rand.NextFloat(0.95f, 1.45f)
            );
            d.noGravity = true;
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        base.OnHitNPC(target, hit, damageDone);
        target.AddBuff(BuffID.Frostburn, 360);
    }

    protected override void SpawnImpactVfx(Vector2 pos, float angle)
    {
        base.SpawnImpactVfx(pos, angle);
        ParticleSystem.SpawnBurst(EffectDrawing.StormStarParticle, pos, 8, 2.5f, 9.5f, 0.75f, 1.3f);
    }
}

public sealed class UnholyBoltProjectile : CustomCrossbowBoltProjectile
{
    public override string Texture => UnholyBolt.AssetPath;
    protected override string GlowTexturePath => UnholyBolt.GlowAssetPath;
    protected override Color StreakPrimaryColor => new(164, 56, 245);
    protected override Color StreakCoreColor => new(238, 208, 255);
    protected override Vector3 LightRgb => new(0.55f, 0.18f, 0.88f);
    protected override int BaseArmorPenetration => 4;

    public override void SetDefaults()
    {
        base.SetDefaults();
        Projectile.penetrate = 3; // Пронзает до 3 врагов, как Unholy Arrow!
    }

    protected override void OnBoltTrailTick()
    {
        if (_age % 3 == 0)
        {
            Dust d = Dust.NewDustPerfect(
                Projectile.Center + Main.rand.NextVector2Circular(4f, 4f),
                DustID.Shadowflame,
                -Projectile.velocity * 0.10f + Main.rand.NextVector2Circular(1.1f, 1.1f),
                Scale: Main.rand.NextFloat(0.90f, 1.35f)
            );
            d.noGravity = true;
        }
    }
}

public sealed class JestersBoltProjectile : CustomCrossbowBoltProjectile
{
    public override string Texture => JestersBolt.AssetPath;
    protected override string GlowTexturePath => JestersBolt.GlowAssetPath;
    protected override Color StreakPrimaryColor => new(255, 212, 92);
    protected override Color StreakCoreColor => Color.White;
    protected override Vector3 LightRgb => new(1.05f, 0.88f, 0.36f);
    protected override float GravityPerTick => 0f; // Невесомый звёздный полёт!

    public override void SetDefaults()
    {
        base.SetDefaults();
        Projectile.penetrate = -1; // Бесконечное пробитие, как у Jester's Arrow!
        Projectile.timeLeft = 180;
    }

    protected override void OnBoltTrailTick()
    {
        if (_age % 3 == 0)
        {
            Dust d = Dust.NewDustPerfect(
                Projectile.Center + Main.rand.NextVector2Circular(6f, 6f),
                DustID.YellowStarDust,
                -Projectile.velocity * 0.10f + Main.rand.NextVector2Circular(1.4f, 1.4f),
                Scale: Main.rand.NextFloat(0.9f, 1.35f)
            );
            d.noGravity = true;
        }
    }

    protected override void SpawnImpactVfx(Vector2 pos, float angle)
    {
        base.SpawnImpactVfx(pos, angle);
        EffectDrawing.DrawSharpCrossFlare(pos - Main.screenPosition, angle, 0.12f, 92f, 7f, new Color(45, 28, 8), new Color(255, 216, 98), Color.White, 0.85f, 0.72f);
    }
}


public sealed class SingularityBoltProjectile : CustomCrossbowBoltProjectile
{
    public override string Texture => SingularityBolt.AssetPath;
    protected override string GlowTexturePath => SingularityBolt.GlowAssetPath;
    protected override Color StreakPrimaryColor => new(248, 42, 62);
    protected override Color StreakCoreColor => new(255, 232, 152);
    protected override Vector3 LightRgb => new(1.25f, 0.36f, 0.22f);
    protected override float GravityPerTick => 0f;
    protected override int BaseArmorPenetration => 25;
    protected override float BoltVisualScale => 0.50f;

    public override void SetDefaults()
    {
        base.SetDefaults();
        Projectile.penetrate = 3;
        Projectile.extraUpdates = 3;
        Projectile.timeLeft = 220;
    }

    protected override void OnBoltTrailTick()
    {
        if (_age % 2 == 0)
        {
            ParticleSystem.Spawn(
                Main.rand.NextBool(2) ? EffectDrawing.TartarusEmberParticle : EffectDrawing.UmbralDarkWispParticle,
                Projectile.Center + Main.rand.NextVector2Circular(5f, 5f),
                -Projectile.velocity * 0.12f + Main.rand.NextVector2Circular(1.8f, 1.8f),
                scaleMult: Main.rand.NextFloat(0.75f, 1.35f),
                lifetimeOverride: 10
            );
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        base.OnHitNPC(target, hit, damageDone);

        if (Projectile.owner == Main.myPlayer)
        {
            Player owner = Main.player[Projectile.owner];
            int blastDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 0.65f));
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                if (i == target.whoAmI) continue;
                NPC n = Main.npc[i];
                if (!n.active || n.friendly || n.dontTakeDamage || n.life <= 0) continue;
                if (Vector2.DistanceSquared(target.Center, n.Center) <= 135f * 135f)
                    owner.ApplyDamageToNPC(n, blastDmg, 4f, n.Center.X >= target.Center.X ? 1 : -1, false, DamageClass.Ranged);
            }
        }
    }

    protected override void SpawnImpactVfx(Vector2 pos, float angle)
    {
        EffectDrawing.SpawnEschatonMicroCollapse(pos, angle);
        EffectDrawing.SpawnParallaxNeedleWave(
            pos, 16, 10f, 34f,
            new Color(248, 36, 58), new Color(255, 228, 148), 0.89f, 8, 16, 1.15f
        );
        ParticleSystem.SpawnBurst(EffectDrawing.TartarusEmberParticle, pos, 10, 3f, 12f, 0.9f, 1.6f);
    }
}

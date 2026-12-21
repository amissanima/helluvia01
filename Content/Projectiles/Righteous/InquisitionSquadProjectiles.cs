#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Buffs.Righteous;
using helluvia01.Content.Mechanics.Righteousness;
using helluvia01.Content.NPCs.Righteous;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Projectiles.Righteous;

public sealed class AzureRetaliationBoltProjectile : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.HallowStar}";
    private float CorruptionRatio => Math.Clamp(Projectile.ai[0], 0f, 1f);

    public override void SetDefaults()
    {
        Projectile.width = 18;
        Projectile.height = 18;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.tileCollide = false;
        Projectile.timeLeft = 150;
    }

    public override void AI()
    {
        Projectile.rotation = Projectile.velocity.ToRotation();
        Lighting.AddLight(Projectile.Center, 0.35f, 0.78f, 1.0f);

        if (Projectile.ai[1]++ < 40f)
        {
            Player target = Main.player[Player.FindClosest(Projectile.position, Projectile.width, Projectile.height)];
            if (target.active && !target.dead)
            {
                float speed = Projectile.velocity.Length();
                Vector2 desired = (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitX) * speed;
                Projectile.velocity = Vector2.Lerp(Projectile.velocity, desired, 0.045f);
            }
        }
    }

    public override void OnHitPlayer(Player target, Player.HurtInfo info) =>
        AzurePunisherNpcBase.ApplyRighteousDebuffs(target, CorruptionRatio, baseBrandTicks: 180);

    public override bool PreDraw(ref Color lightColor)
    {
        EffectDrawing.DrawAzureSpear(Main.spriteBatch, Projectile.Center, Projectile.rotation, 0.90f);
        return false;
    }
}

public sealed class AzureBulwarkSlamProjectile : ModProjectile
{
    public const float SlamRadiusPx = 155f;
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.RainbowCrystalExplosion}";
    private float CorruptionRatio => Math.Clamp(Projectile.ai[0], 0f, 1f);

    public override void SetDefaults()
    {
        Projectile.width = (int)(SlamRadiusPx * 2f);
        Projectile.height = (int)(SlamRadiusPx * 2f);
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.timeLeft = 18;
    }

    public override bool CanHitPlayer(Player target) =>
        Vector2.DistanceSquared(Projectile.Center, target.Center) <= SlamRadiusPx * SlamRadiusPx;

    public override void OnHitPlayer(Player target, Player.HurtInfo info) =>
        AzurePunisherNpcBase.ApplyRighteousDebuffs(target, CorruptionRatio, baseBrandTicks: 180, baseShackleTicks: 180);

    public override bool PreDraw(ref Color lightColor)
    {
        float progress = 1f - Projectile.timeLeft / 18f;
        EffectDrawing.DrawAzureVerdictSigil(Main.spriteBatch, Projectile.Center, SlamRadiusPx, 1f, progress);
        return false;
    }
}

public sealed class AzureInquisitorBoltProjectile : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.SkyFracture}";
    private float CorruptionRatio => Math.Clamp(Projectile.ai[0], 0f, 1f);

    public override void SetDefaults()
    {
        Projectile.width = 16;
        Projectile.height = 16;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.tileCollide = false;
        Projectile.timeLeft = 110;
    }

    public override void AI()
    {
        Projectile.rotation = Projectile.velocity.ToRotation();
        Lighting.AddLight(Projectile.Center, 0.45f, 0.82f, 1.0f);
    }

    public override void OnHitPlayer(Player target, Player.HurtInfo info) =>
        AzurePunisherNpcBase.ApplyRighteousDebuffs(target, CorruptionRatio, baseBrandTicks: 330, baseShackleTicks: 240);

    public override bool PreDraw(ref Color lightColor)
    {
        EffectDrawing.DrawAzureSpear(Main.spriteBatch, Projectile.Center, Projectile.rotation, 1.15f);
        return false;
    }
}

public sealed class AzureAlchemicalPhialProjectile : ModProjectile
{
    public const float BlastRadiusPx = 128f;
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.ToxicFlask}";
    private float FallbackCorruption => Math.Clamp(Projectile.ai[0], 0f, 1f);

    public override void SetDefaults()
    {
        Projectile.width = 18;
        Projectile.height = 18;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.tileCollide = true;
        Projectile.timeLeft = 58;
    }

    public override void AI()
    {
        Projectile.velocity.Y += 0.24f;
        Projectile.rotation += 0.18f * MathF.Sign(Projectile.velocity.X);
        Lighting.AddLight(Projectile.Center, 0.30f, 0.85f, 0.95f);
    }

    public override void OnKill(int timeLeft)
    {
        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Shatter with { Pitch = 0.2f, Volume = 1.0f }, Projectile.Center);
            for (int i = 0; i < 24; i++)
            {
                Vector2 v = Main.rand.NextVector2Circular(6.5f, 6.5f);
                Dust d = Dust.NewDustPerfect(Projectile.Center, DustID.DungeonSpirit, v, Alpha: 90, Scale: 1.35f);
                d.noGravity = true;
            }
        }

        float radSq = BlastRadiusPx * BlastRadiusPx;
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player p = Main.player[i];
            if (!p.active || p.dead || Vector2.DistanceSquared(Projectile.Center, p.Center) > radSq)
                continue;

            float c = p.TryGetModPlayer(out RighteousnessPlayer rp) ? rp.CorruptionRatio : FallbackCorruption;
            ApplyCorruptionScaledPhialEffect(p, c);
        }
    }

    private static void ApplyCorruptionScaledPhialEffect(Player target, float corruptionRatio)
    {
        if (corruptionRatio >= 0.94f)
        {
            target.AddBuff(ModContent.BuffType<AzureStuporDebuff>(), 82);
            target.AddBuff(ModContent.BuffType<AzureBlindnessDebuff>(), 240);
        }
        else if (corruptionRatio >= 0.69f)
        {
            target.AddBuff(ModContent.BuffType<AzurePolymorphDebuff>(), 156);
        }
        else if (corruptionRatio >= 0.39f)
        {
            target.AddBuff(ModContent.BuffType<AzureDisarmDebuff>(), 144);
            target.AddBuff(ModContent.BuffType<AzureBlindnessDebuff>(), 120);
        }
        else
        {
            target.AddBuff(ModContent.BuffType<AzureBlindnessDebuff>(), 180);
        }
    }
}

#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Graphics;
using helluvia01.Content.NPCs.Righteous;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Projectiles.Righteous;

public sealed class AzureJudicatorSpearProjectile : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.SkyFracture}";
    private float CorruptionRatio => Math.Clamp(Projectile.ai[0], 0f, 1f);

    public override void SetDefaults()
    {
        Projectile.width = 18;
        Projectile.height = 18;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 135;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
    }

    public override void AI()
    {
        Projectile.ai[1]++;
        if (Projectile.ai[1] > 18f)
            Projectile.tileCollide = true;

        Projectile.rotation = Projectile.velocity.ToRotation();
        Lighting.AddLight(Projectile.Center, 0.22f, 0.62f, 0.95f);

        if (!Main.dedServ && Main.rand.NextBool(3))
        {
            Dust d = Dust.NewDustPerfect(Projectile.Center, DustID.DungeonSpirit, -Projectile.velocity * 0.15f, Alpha: 100, Scale: 0.9f);
            d.noGravity = true;
        }
    }

    public override void OnHitPlayer(Player target, Player.HurtInfo info) =>
        AzurePunisherNpcBase.ApplyRighteousDebuffs(target, CorruptionRatio, baseBrandTicks: 210);

    public override bool PreDraw(ref Color lightColor)
    {
        EffectDrawing.DrawAzureSpear(Main.spriteBatch, Projectile.Center, Projectile.rotation, 1f);
        return false;
    }
}

public sealed class AzureVerdictSigilProjectile : ModProjectile
{
    public const int TelegraphTicks = 52;
    public const int DetonationTicks = 18;
    public const float RadiusPx = 96f;

    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.RainbowCrystalExplosion}";

    private float CorruptionRatio => Math.Clamp(Projectile.ai[0], 0f, 1f);
    private int Age => (int)Projectile.ai[1];
    private bool IsDetonating => Age >= TelegraphTicks;

    public override void SetDefaults()
    {
        Projectile.width = (int)(RadiusPx * 2f);
        Projectile.height = (int)(RadiusPx * 2f);
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = TelegraphTicks + DetonationTicks;
    }

    public override bool CanHitPlayer(Player target) =>
        IsDetonating && Vector2.DistanceSquared(Projectile.Center, target.Center) <= RadiusPx * RadiusPx;

    public override void AI()
    {
        Projectile.ai[1]++;
        Lighting.AddLight(Projectile.Center, 0.35f, 0.78f, 1.0f);

        if (Age == TelegraphTicks && !Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.35f, Volume = 0.95f }, Projectile.Center);
            if (Vector2.DistanceSquared(Main.LocalPlayer.Center, Projectile.Center) <= 900f * 900f)
            {
                ScreenPostProcessSystem.RequestSoftScreenFlash(
                    new Color(140, 232, 255),
                    peakAlpha: 0.16f + 0.14f * CorruptionRatio,
                    fadeInTicks: 1,
                    fadeOutTicks: 14,
                    worldCenter: Projectile.Center
                );
            }
        }
    }

    public override void OnHitPlayer(Player target, Player.HurtInfo info) =>
        AzurePunisherNpcBase.ApplyRighteousDebuffs(target, CorruptionRatio, baseBrandTicks: 240, baseShackleTicks: 240);

    public override bool PreDraw(ref Color lightColor)
    {
        float telegraph = Math.Clamp(Age / (float)TelegraphTicks, 0f, 1f);
        float blast = IsDetonating ? Math.Clamp((Age - TelegraphTicks) / (float)DetonationTicks, 0f, 1f) : 0f;
        EffectDrawing.DrawAzureVerdictSigil(Main.spriteBatch, Projectile.Center, RadiusPx, telegraph, blast);
        return false;
    }
}

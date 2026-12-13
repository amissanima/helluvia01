#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Accessories;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Projectiles.Accessories;

public sealed class WeepingVeilTear : ModProjectile
{
    private static WeepingVeilHealingProfile Config => WeepingVeilProfile.Default.Healing;
    private int age;
    private int targetIndex = -1;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.TrailCacheLength[Type] = 9;
        ProjectileID.Sets.TrailingMode[Type] = 0;
    }

    public override void SetDefaults()
    {
        Projectile.width = 10; Projectile.height = 12;
        Projectile.friendly = true; Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Generic;
        Projectile.penetrate = 1; Projectile.timeLeft = Config.TearLifetime;
        Projectile.tileCollide = true; Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true; Projectile.localNPCHitCooldown = 10;
    }

    private bool Valid(NPC npc) => npc.active && npc.CanBeChasedBy(Projectile) &&
        Vector2.DistanceSquared(npc.Center, Projectile.Center) <= Config.TearSearchRadius * Config.TearSearchRadius &&
        Collision.CanHitLine(Projectile.position, Projectile.width, Projectile.height, npc.position, npc.width, npc.height);

    private int FindTarget()
    {
        float best = Config.TearSearchRadius * Config.TearSearchRadius;
        int target = -1;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (!Valid(npc)) continue;
            float d = Vector2.DistanceSquared(npc.Center, Projectile.Center);
            if (d < best) { best = d; target = npc.whoAmI; }
        }
        return target;
    }

    public override bool? CanDamage() => age >= 15 ? null : false;

    public override void AI()
    {
        age++;
        if ((uint)Projectile.owner >= Main.maxPlayers || !Main.player[Projectile.owner].active || Main.player[Projectile.owner].dead)
        { if (Projectile.owner == Main.myPlayer || Main.netMode == NetmodeID.SinglePlayer) Projectile.Kill(); return; }
        if (age < 15)
        {
            Projectile.velocity *= 0.95f;
        }
        else
        {
            if (age == 15 || age % 8 == 0) targetIndex = FindTarget();
            if ((uint)targetIndex < Main.maxNPCs && Valid(Main.npc[targetIndex]))
            {
                NPC target = Main.npc[targetIndex];
                Vector2 desired = (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitY) * Config.TearSpeed;
                Projectile.velocity = Vector2.Lerp(Projectile.velocity, desired, 0.15f);
            }
            else
            {
                // No target: a brief, graceful orbit, then the natural lifetime ends.
                Player owner = Main.player[Projectile.owner];
                float angle = Projectile.ai[1] / Math.Max(1f, Projectile.ai[2]) * MathHelper.TwoPi + age * 0.045f;
                Vector2 anchor = owner.MountedCenter + new Vector2(MathF.Cos(angle) * 26f, MathF.Sin(angle) * 16f - 19f * owner.gravDir);
                Vector2 desired = (anchor - Projectile.Center) * 0.12f;
                if (desired.LengthSquared() > 36f) desired = desired.SafeNormalize(Vector2.Zero) * 6f;
                Projectile.velocity = Vector2.Lerp(Projectile.velocity, desired, 0.12f);
            }
        }
        // The small droplet is drawn with its pointed end along travel.
        if (Projectile.velocity.LengthSquared() > 0.04f) Projectile.rotation = Projectile.velocity.ToRotation() + MathHelper.PiOver2;
        if (!Main.dedServ) Lighting.AddLight(Projectile.Center, new Vector3(0.09f, 0.14f, 0.20f));
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        SpriteBatch sb = Main.spriteBatch;
        Texture2D tex = EffectDrawing.Texture("helluvia01/Content/Projectiles/Accessories/WeepingVeilTear").Value;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        Vector2 pos = Projectile.Center - Main.screenPosition;
        float opacity = Math.Clamp(age / 7f, 0f, 1f) * Math.Clamp(Projectile.timeLeft / 20f, 0f, 1f);
        Color pearl = new(208, 229, 248);
        for (int i = Projectile.oldPos.Length - 1; i >= 0; i--)
        {
            Vector2 old = Projectile.oldPos[i];
            if (old == Vector2.Zero) continue;
            float k = 1f - i / (float)Projectile.oldPos.Length;
            sb.Draw(diamond, old + Projectile.Size * 0.5f - Main.screenPosition, null,
                EffectDrawing.Emission(pearl, k * k * opacity * 0.15f), Projectile.rotation - MathHelper.PiOver2,
                diamond.Size() * 0.5f, new Vector2((4f + 7f * k) / diamond.Width, (1f + k) / diamond.Height), SpriteEffects.None, 0f);
        }
        sb.Draw(bloom, pos, null, EffectDrawing.Emission(pearl, opacity * 0.15f), 0f,
            bloom.Size() * 0.5f, 21f / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(tex, pos, null, EffectDrawing.Surface(Color.Lerp(lightColor, Color.White, 0.7f), opacity),
            Projectile.rotation, tex.Size() * 0.5f, 13f / tex.Height, SpriteEffects.None, 0f);
        return false;
    }

    public override void OnKill(int timeLeft)
    {
        if (Main.dedServ) return;
        // DustID.GemDiamond exists in tML 1.4.4. Purely local visual; no damage or extra projectiles.
        for (int i = 0; i < 5; i++)
        {
            int d = Dust.NewDust(Projectile.position, Projectile.width, Projectile.height, DustID.GemDiamond,
                0f, 0f, 120, new Color(211, 227, 247), 0.65f);
            Main.dust[d].noGravity = true;
            Main.dust[d].velocity *= 0.45f;
        }
    }
}

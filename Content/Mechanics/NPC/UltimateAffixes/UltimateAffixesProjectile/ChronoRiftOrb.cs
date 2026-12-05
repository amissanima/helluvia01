using System;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Affixes;

public class ChronoRiftOrb : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    // ai[0]: 0 = обычный снаряд / разлом, 1 = замороженная в стазисе сфера (рисует нить прицела)
    public bool IsFrozenInStasis
    {
        get => Projectile.ai[0] == 1f;
        set => Projectile.ai[0] = value ? 1f : 0f;
    }

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.TrailCacheLength[Projectile.type] = 10;
        ProjectileID.Sets.TrailingMode[Projectile.type] = 2;
    }

    public override void SetDefaults()
    {
        Projectile.width = 20;
        Projectile.height = 20;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 240;
        Projectile.alpha = 255;
    }

    public override void AI()
    {
        if (Projectile.velocity.LengthSquared() > 0.1f)
            Projectile.rotation = Projectile.velocity.ToRotation();
        else
            Projectile.rotation += 0.08f;

        if (Main.netMode != NetmodeID.Server && Main.rand.NextBool(3))
        {
            Dust d = Dust.NewDustPerfect(
                Projectile.Center + Main.rand.NextVector2Circular(8f, 8f),
                DustID.UltraBrightTorch,
                -Projectile.velocity * 0.15f,
                Scale: 1.0f
            );
            d.noGravity = true;
        }
    }

    public override void OnHitPlayer(Player target, Player.HurtInfo info)
    {
        target.AddBuff(BuffID.Slow, 180);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        var style = EffectDrawing.GlowPresets.ChronoStasis;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D ribbon = EffectDrawing.SoftBeamRibbon;
        Vector2 bloomOrigin = bloom.Size() * 0.5f;
        Vector2 centerScreen = Projectile.Center - Main.screenPosition;

        // 1. Если сфера заморожена во времени — рисуем тонкую телеграфную нить прицеливания на ближайшего игрока
        if (IsFrozenInStasis)
        {
            Player target = Main.player[Player.FindClosest(Projectile.Center, 1, 1)];
            if (target.active && !target.dead)
            {
                Vector2 toPlayer = target.Center - Projectile.Center;
                float dist = Math.Min(toPlayer.Length(), 900f);
                float aimRot = toPlayer.ToRotation();
                float pulseAlpha = 0.35f + MathF.Sin(Main.GlobalTimeWrappedHourly * 28f) * 0.15f;

                Main.EntitySpriteDraw(
                    ribbon,
                    centerScreen,
                    null,
                    EffectDrawing.Emission(style.PrimaryColor, pulseAlpha),
                    aimRot,
                    new Vector2(0f, ribbon.Height * 0.5f),
                    new Vector2(dist / ribbon.Width, 6f / ribbon.Height),
                    SpriteEffects.None,
                    0f
                );
            }
        }

        // 2. Светящийся шлейф при полёте
        for (int i = 1; i < Projectile.oldPos.Length; i++)
        {
            if (Projectile.oldPos[i] == Vector2.Zero)
                continue;

            float progress = 1f - (i / (float)Projectile.oldPos.Length);
            Vector2 trailPos = Projectile.oldPos[i] + Projectile.Size * 0.5f - Main.screenPosition;

            Main.EntitySpriteDraw(
                bloom,
                trailPos,
                null,
                EffectDrawing.Emission(Color.Lerp(style.SecondaryColor, style.PrimaryColor, progress), 0.45f * progress),
                0f,
                bloomOrigin,
                new Vector2(0.22f * progress),
                SpriteEffects.None,
                0f
            );
        }

        // 3. Основная светящаяся сфера времени
        float scale = IsFrozenInStasis ? 0.32f : 0.26f;
        EffectDrawing.DrawGlowOnly(
            bloom,
            centerScreen,
            bloomOrigin,
            Main.GlobalTimeWrappedHourly * 5f,
            new Vector2(scale),
            style,
            opacity: 1.0f,
            worldPosForLight: Projectile.Center
        );

        return false;
    }
}
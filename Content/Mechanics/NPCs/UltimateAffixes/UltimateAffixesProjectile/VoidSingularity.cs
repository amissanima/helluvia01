using System;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Affixes;

public class VoidSingularity : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    // ai[0]: 0 = гравитационная чёрная дыра, 1 = теневой осколок-кристалл
    public bool IsShard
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
        Projectile.width = 22;
        Projectile.height = 22;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 200;
        Projectile.alpha = 255;
    }

    public override void AI()
    {
        if (IsShard)
        {
            if (Projectile.velocity.LengthSquared() > 0.05f)
                Projectile.rotation = Projectile.velocity.ToRotation();

            if (Main.netMode != NetmodeID.Server && Main.rand.NextBool(3))
            {
                Dust d = Dust.NewDustPerfect(Projectile.Center, DustID.Shadowflame, -Projectile.velocity * 0.15f, Scale: 1.05f);
                d.noGravity = true;
            }
            return;
        }

        // Режим гравитационной чёрной дыры
        Projectile.velocity *= 0.93f;
        Projectile.rotation += 0.09f;

        if (Main.netMode != NetmodeID.Server)
        {
            Player localPlayer = Main.LocalPlayer;
            if (localPlayer.active && !localPlayer.dead)
            {
                Vector2 toHole = Projectile.Center - localPlayer.Center;
                float dist = toHole.Length();
                if (dist > 36f && dist < 420f)
                {
                    float pullStrength = (1f - dist / 420f) * 0.48f;
                    localPlayer.velocity += toHole.SafeNormalize(Vector2.Zero) * pullStrength;
                }
            }

            // Частицы закручиваются по спирали в горизонт событий
            if (Main.rand.NextBool(1))
            {
                float angle = Main.rand.NextFloat(MathHelper.TwoPi);
                float radius = Main.rand.NextFloat(65f, 150f);
                Vector2 offset = angle.ToRotationVector2() * radius;
                Vector2 tangent = offset.RotatedBy(MathHelper.PiOver2).SafeNormalize(Vector2.Zero) * 3.5f;
                Vector2 inward = -offset * 0.065f;

                Dust d = Dust.NewDustPerfect(Projectile.Center + offset, DustID.Shadowflame, inward + tangent, Scale: 1.45f);
                d.noGravity = true;
            }
        }
    }

    public override void OnKill(int timeLeft)
    {
        if (IsShard)
            return;

        if (Main.netMode != NetmodeID.Server)
            SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.35f }, Projectile.Center);

        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            for (int i = 0; i < 8; i++)
            {
                float angle = MathHelper.TwoPi / 8f * i + Projectile.rotation;
                int p = Projectile.NewProjectile(
                    Projectile.GetSource_FromThis(),
                    Projectile.Center,
                    angle.ToRotationVector2() * 9.5f,
                    Type,
                    (int)(Projectile.damage * 0.85f),
                    2f,
                    Main.myPlayer,
                    ai0: 1f
                );

                if (Main.projectile.IndexInRange(p))
                {
                    Main.projectile[p].timeLeft = 150;
                    Main.projectile[p].netUpdate = true;
                }
            }
        }
    }

    public override void OnHitPlayer(Player target, Player.HurtInfo info)
    {
        target.AddBuff(BuffID.ShadowFlame, 240);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        var style = EffectDrawing.GlowPresets.VoidEclipse;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D shardTex = EffectDrawing.SoftDiamondShard;
        Vector2 bloomOrigin = bloom.Size() * 0.5f;
        Vector2 centerScreen = Projectile.Center - Main.screenPosition;

        if (IsShard)
        {
            Vector2 shardOrigin = new Vector2(shardTex.Width * 0.65f, shardTex.Height * 0.5f);

            // 1. Светящийся шлейф из уменьшающихся кристаллов позади снаряда
            for (int i = 1; i < Projectile.oldPos.Length; i++)
            {
                if (Projectile.oldPos[i] == Vector2.Zero)
                    continue;

                float progress = 1f - (i / (float)Projectile.oldPos.Length);
                Vector2 trailPos = Projectile.oldPos[i] + Projectile.Size * 0.5f - Main.screenPosition;

                Main.EntitySpriteDraw(
                    shardTex,
                    trailPos,
                    null,
                    EffectDrawing.Emission(style.SecondaryColor, 0.45f * progress),
                    Projectile.oldRot[i],
                    shardOrigin,
                    new Vector2(0.75f * progress, 0.65f * progress),
                    SpriteEffects.None,
                    0f
                );
            }

            // 2. Тёмно-фиолетовое тело острого кристалла (основа)
            Main.EntitySpriteDraw(
                shardTex,
                centerScreen,
                null,
                EffectDrawing.Surface(new Color(45, 10, 95), 0.95f),
                Projectile.rotation,
                shardOrigin,
                new Vector2(0.72f, 0.68f),
                SpriteEffects.None,
                0f
            );

            // 3. Многослойный Glow поверх кристалла через EffectDrawing.DrawProceduralGlow
            EffectDrawing.DrawProceduralGlow(
                shardTex,
                centerScreen,
                shardOrigin,
                Projectile.rotation,
                new Vector2(0.72f, 0.68f),
                style,
                opacity: 1.0f,
                worldPosForLight: Projectile.Center
            );

            return false;
        }

        // --- ЧЁРНАЯ ДЫРА С ВОРТЕКСОМ И ШИРОКИМ ГОРИЗОНТОМ СОБЫТИЙ ---
        Texture2D vortex = EffectDrawing.SoftVortexSwirl;
        Vector2 vortexOrigin = vortex.Size() * 0.5f;

        float fadeIn = Math.Min(1f, (200 - Projectile.timeLeft) / 22f);
        float fadeOut = Math.Min(1f, Projectile.timeLeft / 22f);
        float scale = fadeIn * fadeOut;

        // 1. Внешний мягкий ультрафиолетовый ореол
        Main.EntitySpriteDraw(
            bloom,
            centerScreen,
            null,
            EffectDrawing.Emission(style.SecondaryColor, 0.9f * scale),
            0f,
            bloomOrigin,
            new Vector2(1.45f * scale),
            SpriteEffects.None,
            0f
        );

        // 2. Внешний медленный спиральный водоворот (глубокий пурпурный)
        Main.EntitySpriteDraw(
            vortex,
            centerScreen,
            null,
            EffectDrawing.Emission(style.PrimaryColor, 0.95f * scale),
            Projectile.rotation * 1.4f,
            vortexOrigin,
            new Vector2(1.25f * scale),
            SpriteEffects.None,
            0f
        );

        // 3. Внутренний быстрый спиральный поток (яркий бело-сиреневый у самого края дыры)
        Main.EntitySpriteDraw(
            vortex,
            centerScreen,
            null,
            EffectDrawing.Emission(Color.Lerp(style.PrimaryColor, Color.White, 0.5f), 1.05f * scale),
            Projectile.rotation * 2.5f + 0.8f,
            vortexOrigin,
            new Vector2(0.82f * scale),
            SpriteEffects.None,
            0f
        );

        // 4. Глубокий горизонт событий (перекрывает центр спирали, оставляя затягивающийся вихрь)
        Main.EntitySpriteDraw(
            bloom,
            centerScreen,
            null,
            new Color(10, 2, 24, 248) * scale,
            0f,
            bloomOrigin,
            new Vector2(0.46f * scale),
            SpriteEffects.None,
            0f
        );

        Main.EntitySpriteDraw(
            bloom,
            centerScreen,
            null,
            new Color(0, 0, 0, 255) * scale,
            0f,
            bloomOrigin,
            new Vector2(0.35f * scale),
            SpriteEffects.None,
            0f
        );

        return false;
    }
}
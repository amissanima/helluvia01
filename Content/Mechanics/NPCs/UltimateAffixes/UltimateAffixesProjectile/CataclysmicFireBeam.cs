using System;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Affixes;

public class CataclysmicFireBeam : ModProjectile
{
    private const float MaxBeamLength = 1200f;
    private const float BeamDuration = 50f;

    public override string Texture => "Terraria/Images/MagicPixel";

    private int OwnerNpcIndex => (int)Projectile.ai[0];
    private float BeamAngle => Projectile.ai[1];
    private float BeamLength
    {
        get => Projectile.localAI[0];
        set => Projectile.localAI[0] = value;
    }

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = (int)BeamDuration;
        Projectile.alpha = 255;
    }

    public override void AI()
    {
        if (Main.npc.IndexInRange(OwnerNpcIndex) && Main.npc[OwnerNpcIndex].active)
        {
            Projectile.Center = Main.npc[OwnerNpcIndex].Center;
        }
        else
        {
            Projectile.Kill();
            return;
        }

        Projectile.velocity = BeamAngle.ToRotationVector2();
        Projectile.rotation = BeamAngle;

        float progress = 1f - (Projectile.timeLeft / BeamDuration);
        float widthScale = progress < 0.15f
            ? MathHelper.Lerp(0.1f, 1f, progress / 0.15f)
            : (progress > 0.8f ? MathHelper.Lerp(1f, 0f, (progress - 0.8f) / 0.2f) : 1f);

        Projectile.scale = widthScale;

        float[] samples = new float[3];
        Collision.LaserScan(Projectile.Center, Projectile.velocity, 16f * Projectile.scale, MaxBeamLength, samples);
        BeamLength = (samples[0] + samples[1] + samples[2]) / 3f;

        if (Main.netMode != NetmodeID.Server)
        {
            DelegateMethods.v3_1 = new Vector3(1.2f, 0.45f, 0.12f) * Projectile.scale;
            Utils.PlotTileLine(Projectile.Center, Projectile.Center + Projectile.velocity * BeamLength, 24f, DelegateMethods.CastLight);

            Vector2 endPoint = Projectile.Center + Projectile.velocity * BeamLength;
            for (int i = 0; i < 3; i++)
            {
                Dust endDust = Dust.NewDustPerfect(endPoint, DustID.SolarFlare, Main.rand.NextVector2Circular(5f, 5f), Scale: 1.8f * Projectile.scale);
                endDust.noGravity = true;
            }

            if (Main.rand.NextBool(2))
            {
                float randDist = Main.rand.NextFloat(0f, BeamLength);
                Vector2 sideOffset = Projectile.velocity.RotatedBy(MathHelper.PiOver2) * Main.rand.NextFloat(-14f, 14f) * Projectile.scale;
                Dust lineDust = Dust.NewDustPerfect(Projectile.Center + Projectile.velocity * randDist + sideOffset, DustID.Torch, Projectile.velocity * 4f, Scale: 1.5f);
                lineDust.noGravity = true;
            }
        }
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (Projectile.scale < 0.35f)
            return false;

        float collisionPoint = 0f;
        Vector2 start = Projectile.Center;
        Vector2 end = start + Projectile.velocity * BeamLength;
        return Collision.CheckAABBvLineCollision(
            targetHitbox.TopLeft(),
            targetHitbox.Size(),
            start,
            end,
            34f * Projectile.scale,
            ref collisionPoint
        );
    }

    public override void OnHitPlayer(Player target, Player.HurtInfo info)
    {
        target.AddBuff(BuffID.OnFire3, 300);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (BeamLength <= 0f)
            return false;

        var style = EffectDrawing.GlowPresets.CataclysmicBeam;
        Texture2D ribbon = EffectDrawing.SoftBeamRibbon;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;

        Vector2 startWorld = Projectile.Center;
        Vector2 endWorld = startWorld + Projectile.velocity * BeamLength;
        Vector2 startScreen = startWorld - Main.screenPosition;
        Vector2 endScreen = endWorld - Main.screenPosition;

        float pulse = 1f + MathF.Sin(Main.GlobalTimeWrappedHourly * style.PulseSpeed) * style.PulseAmplitude;
        float intensity = style.Intensity * Projectile.scale;
        Vector2 ribbonOrigin = new Vector2(0f, ribbon.Height * 0.5f);

        // 1. Широчайший мягкий красно-багряный ореол (дымчатый блум по всей длине луча)
        Main.EntitySpriteDraw(
            ribbon,
            startScreen,
            null,
            EffectDrawing.Emission(style.SecondaryColor, 0.75f * intensity),
            Projectile.rotation,
            ribbonOrigin,
            new Vector2(BeamLength / ribbon.Width, (150f * Projectile.scale * pulse) / ribbon.Height),
            SpriteEffects.None,
            0f
        );

        // 2. Средний ярко-оранжевый плазменный слой
        Main.EntitySpriteDraw(
            ribbon,
            startScreen,
            null,
            EffectDrawing.Emission(style.PrimaryColor, 1.05f * intensity),
            Projectile.rotation,
            ribbonOrigin,
            new Vector2(BeamLength / ribbon.Width, (72f * Projectile.scale * pulse) / ribbon.Height),
            SpriteEffects.None,
            0f
        );

        // 3. Раскалённое бело-золотое ядро в центре луча (тоже с мягкими краями!)
        Color coreColor = Color.Lerp(style.PrimaryColor, Color.White, style.CoreWhiteness);
        Main.EntitySpriteDraw(
            ribbon,
            startScreen,
            null,
            EffectDrawing.Emission(coreColor, 1.25f * intensity),
            Projectile.rotation,
            ribbonOrigin,
            new Vector2(BeamLength / ribbon.Width, (28f * Projectile.scale) / ribbon.Height),
            SpriteEffects.None,
            0f
        );

        // 4. Бегущие вдоль луча световые сгустки-импульсы (как у Phantasmal Deathray)
        Vector2 bloomOrigin = bloom.Size() * 0.5f;
        float flowOffset = (Main.GlobalTimeWrappedHourly * 900f) % 140f;
        for (float dist = flowOffset; dist < BeamLength; dist += 140f)
        {
            Vector2 nodePos = startScreen + Projectile.velocity * dist;
            Main.EntitySpriteDraw(
                bloom,
                nodePos,
                null,
                EffectDrawing.Emission(Color.Lerp(style.PrimaryColor, Color.White, 0.45f), 0.7f * intensity),
                Projectile.rotation,
                bloomOrigin,
                new Vector2(0.32f, 0.16f) * Projectile.scale,
                SpriteEffects.None,
                0f
            );
        }

        // 5. Мощные световые сферы в начале луча и в точке удара о блоки
        float flareRot = Main.GlobalTimeWrappedHourly * 4f;
        EffectDrawing.DrawGlowOnly(
            bloom,
            startScreen,
            bloomOrigin,
            flareRot,
            new Vector2(0.55f * Projectile.scale),
            style,
            opacity: 1.15f,
            worldPosForLight: startWorld
        );

        EffectDrawing.DrawGlowOnly(
            bloom,
            endScreen,
            bloomOrigin,
            -flareRot,
            new Vector2(0.45f * Projectile.scale),
            style,
            opacity: 1.0f,
            worldPosForLight: endWorld
        );

        return false;
    }
}
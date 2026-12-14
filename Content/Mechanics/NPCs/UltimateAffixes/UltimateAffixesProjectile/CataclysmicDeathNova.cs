using System;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Affixes;

public class CataclysmicDeathNova : ModProjectile
{
    private const int FuseTicks = 120;         // 2.0 секунды зарядки
    private const int BlastTicks = 34;         // ~0.56 секунды визуальной ударной волны после взрыва
    private const float BlastRadius = 340f;    // Радиус поражения 340 px (диаметр 680 px)

    public override string Texture => "Terraria/Images/MagicPixel";

    private bool HasDetonated
    {
        get => Projectile.localAI[0] == 1f;
        set => Projectile.localAI[0] = value ? 1f : 0f;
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
        Projectile.timeLeft = FuseTicks + BlastTicks;
        Projectile.alpha = 255;
    }

    public override bool? CanDamage() => false;

    public override void AI()
    {
        Projectile.velocity = Vector2.Zero;

        // --- ФАЗА 1: 2 СЕКУНДЫ НАГНЕТАНИЯ ЭНЕРГИИ ---
        if (Projectile.timeLeft > BlastTicks)
        {
            int fuseRemaining = Projectile.timeLeft - BlastTicks;
            float progress = 1f - (fuseRemaining / (float)FuseTicks); // 0 -> 1

            if (Main.netMode != NetmodeID.Server)
            {
                Lighting.AddLight(Projectile.Center, 1.4f * (0.4f + progress), 0.45f * (0.4f + progress), 0.1f);

                if (fuseRemaining is 48 or 32 or 18 or 8)
                    SoundEngine.PlaySound(SoundID.Item15 with { Pitch = 0.2f + progress * 0.6f, Volume = 0.75f }, Projectile.Center);

                int dustCount = progress > 0.6f ? 4 : 2;
                for (int i = 0; i < dustCount; i++)
                {
                    float angle = Main.rand.NextFloat(MathHelper.TwoPi);
                    float dist = MathHelper.Lerp(BlastRadius, 24f, progress * 0.65f) + Main.rand.NextFloat(-16f, 16f);
                    Vector2 pos = Projectile.Center + angle.ToRotationVector2() * dist;
                    Vector2 vel = (Projectile.Center - pos).SafeNormalize(Vector2.Zero) * (3.5f + progress * 5f);

                    Dust d = Dust.NewDustPerfect(pos, DustID.SolarFlare, vel, Scale: 1.2f + progress * 1.1f);
                    d.noGravity = true;
                }
            }
            return;
        }

        // --- МОМЕНТ ДЕТОНАЦИИ (СРАБАТЫВАЕТ ОДИН РАЗ) ---
        if (!HasDetonated)
        {
            HasDetonated = true;
            TriggerExplosion();
        }

        // --- ФАЗА 2: ПОСЛЕ ВЗРЫВА (ЗАТУХАЮЩЕЕ СВЕЧЕНИЕ НА ПОЛ-ЭКРАНА) ---
        if (Main.netMode != NetmodeID.Server)
        {
            float blastFade = Projectile.timeLeft / (float)BlastTicks;
            Lighting.AddLight(Projectile.Center, 2.2f * blastFade, 0.95f * blastFade, 0.35f * blastFade);
        }
    }

    private void TriggerExplosion()
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            for (int i = 0; i < Main.maxPlayers; i++)
            {
                Player p = Main.player[i];
                if (!p.active || p.dead)
                    continue;

                float dist = Vector2.Distance(Projectile.Center, p.Center);
                if (dist <= BlastRadius)
                {
                    int hitDir = p.Center.X >= Projectile.Center.X ? 1 : -1;
                    p.Hurt(
                        Terraria.DataStructures.PlayerDeathReason.ByProjectile(-1, Projectile.whoAmI),
                        Projectile.damage,
                        hitDir,
                        dodgeable: true
                    );
                    p.AddBuff(BuffID.OnFire3, 360);
                }
            }

            for (int i = 0; i < 12; i++)
            {
                float angle = MathHelper.TwoPi / 12f * i;
                int proj = Projectile.NewProjectile(
                    Projectile.GetSource_FromThis(),
                    Projectile.Center,
                    angle.ToRotationVector2() * 11.5f,
                    ProjectileID.InfernoHostileBolt,
                    (int)(Projectile.damage * 0.65f),
                    3f,
                    Main.myPlayer
                );

                if (Main.projectile.IndexInRange(proj))
                {
                    Main.projectile[proj].hostile = true;
                    Main.projectile[proj].friendly = false;
                    Main.projectile[proj].netUpdate = true;
                }
            }
        }

        if (Main.netMode != NetmodeID.Server)
        {
            SoundEngine.PlaySound(SoundID.Item14 with { Volume = 1.3f, Pitch = -0.3f }, Projectile.Center);
            SoundEngine.PlaySound(SoundID.DD2_ExplosiveTrapExplode with { Volume = 1.15f }, Projectile.Center);

            if (Vector2.Distance(Main.LocalPlayer.Center, Projectile.Center) < 1200f)
            {
                PunchCameraModifier shake = new(
                    Projectile.Center,
                    Main.rand.NextVector2CircularEdge(1f, 1f),
                    20f,
                    9f,
                    35,
                    1100f,
                    nameof(CataclysmicDeathNova)
                );
                Main.instance.CameraModifiers.Add(shake);
            }

            for (int i = 0; i < 100; i++)
            {
                float angle = MathHelper.TwoPi / 100f * i;
                Vector2 dir = angle.ToRotationVector2();
                Dust ring = Dust.NewDustPerfect(Projectile.Center + dir * 24f, DustID.SolarFlare, dir * Main.rand.NextFloat(12f, 26f), Scale: 2.7f);
                ring.noGravity = true;
            }

            for (int i = 0; i < 65; i++)
            {
                Vector2 vel = Main.rand.NextVector2Circular(18f, 18f);
                Dust core = Dust.NewDustPerfect(Projectile.Center, DustID.Torch, vel, Scale: 2.9f);
                core.noGravity = true;
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        var style = EffectDrawing.GlowPresets.CataclysmicBeam;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D shard = EffectDrawing.SoftDiamondShard;
        Vector2 bloomOrigin = bloom.Size() * 0.5f;
        Vector2 shardCenterOrigin = new Vector2(shard.Width * 0.5f, shard.Height * 0.5f);
        Vector2 centerScreen = Projectile.Center - Main.screenPosition;

        // =========================================================================
        // ОТРИСОВКА ФАЗЫ 2: МОЩНЫЙ ВЗРЫВ СВЕРХНОВОЙ НА ПОЛ-ЭКРАНА (34 ТИКА)
        // =========================================================================
        if (Projectile.timeLeft <= BlastTicks)
        {
            float blastProgress = 1f - (Projectile.timeLeft / (float)BlastTicks); // 0 -> 1
            float easeOut = 1f - MathF.Pow(1f - blastProgress, 3f); // Мгновенный рывок в начале, плавное торможение
            float fade = MathF.Pow(1f - blastProgress, 1.4f);

            // 1. Гигантский огненный шар / купол взрыва (до 980 px в диаметре!)
            float domeDiameter = MathHelper.Lerp(180f, 980f, easeOut);
            Main.EntitySpriteDraw(
                bloom,
                centerScreen,
                null,
                EffectDrawing.Emission(style.SecondaryColor, 1.15f * fade),
                0f,
                bloomOrigin,
                new Vector2(domeDiameter / bloom.Width),
                SpriteEffects.None,
                0f
            );

            // 2. Внутренний раскалённый золотой шар
            float innerDome = MathHelper.Lerp(120f, 640f, easeOut);
            Main.EntitySpriteDraw(
                bloom,
                centerScreen,
                null,
                EffectDrawing.Emission(style.PrimaryColor, 1.35f * fade),
                0f,
                bloomOrigin,
                new Vector2(innerDome / bloom.Width),
                SpriteEffects.None,
                0f
            );

            // 3. Слепящая белая вспышка в первые 12 кадров взрыва
            if (blastProgress < 0.45f)
            {
                float flashAlpha = (1f - blastProgress / 0.45f) * 1.5f;
                float flashSize = MathHelper.Lerp(260f, 720f, blastProgress / 0.45f);
                Main.EntitySpriteDraw(
                    bloom,
                    centerScreen,
                    null,
                    EffectDrawing.Emission(Color.White, flashAlpha),
                    0f,
                    bloomOrigin,
                    new Vector2(flashSize / bloom.Width),
                    SpriteEffects.None,
                    0f
                );
            }

            // 4. Двойная ударная волна (кольца, расходящиеся до 460 px радиуса = 920 px диаметр)
            float outerWaveRadius = MathHelper.Lerp(40f, 460f, easeOut);
            DrawWarningRing(shard, shardCenterOrigin, centerScreen, outerWaveRadius, 36f * fade + 6f, Color.Lerp(style.PrimaryColor, Color.White, 0.4f), 1.3f * fade, blastProgress * 0.8f);

            float secondWaveRadius = MathHelper.Lerp(20f, 340f, easeOut);
            DrawWarningRing(shard, shardCenterOrigin, centerScreen, secondWaveRadius, 24f * fade + 4f, style.SecondaryColor, 1.05f * fade, -blastProgress * 1.2f);

            // 5. 16 разлетающихся солнечных протуберанцев (лучей взрыва)
            for (int i = 0; i < 16; i++)
            {
                float angle = MathHelper.TwoPi / 16f * i + (i % 2 == 0 ? 0.08f : -0.08f);
                float dist = MathHelper.Lerp(45f, 360f, easeOut);
                float rayLen = MathHelper.Lerp(140f, 320f, easeOut);
                float rayThick = (i % 2 == 0 ? 26f : 16f) * fade + 4f;

                Vector2 rayPos = centerScreen + angle.ToRotationVector2() * dist;
                Color rayColor = i % 2 == 0 ? Color.Lerp(style.PrimaryColor, Color.White, 0.45f) : style.PrimaryColor;

                Main.EntitySpriteDraw(
                    shard,
                    rayPos,
                    null,
                    EffectDrawing.Emission(rayColor, 1.15f * fade),
                    angle,
                    shardCenterOrigin,
                    new Vector2(rayLen / shard.Width, rayThick / shard.Height),
                    SpriteEffects.None,
                    0f
                );
            }

            return false;
        }

        // =========================================================================
        // ОТРИСОВКА ФАЗЫ 1: 2 СЕКУНДЫ ЗАРЯДКИ И СЖИМАЮЩЕЕСЯ КОЛЬЦО
        // =========================================================================
        int fuseLeft = Projectile.timeLeft - BlastTicks;
        float progress = 1f - (fuseLeft / (float)FuseTicks); // 0 -> 1
        float pulse = 1f + MathF.Sin(progress * progress * 45f) * 0.12f;

        Main.EntitySpriteDraw(
            bloom,
            centerScreen,
            null,
            EffectDrawing.Emission(style.SecondaryColor, (0.30f + progress * 0.35f) * pulse),
            0f,
            bloomOrigin,
            new Vector2((BlastRadius * 2.1f) / bloom.Width),
            SpriteEffects.None,
            0f
        );

        DrawWarningRing(shard, shardCenterOrigin, centerScreen, BlastRadius, 12f, style.SecondaryColor, 0.45f + progress * 0.45f, progress * 1.5f);

        float innerRadius = MathHelper.Lerp(BlastRadius, 28f, progress);
        DrawWarningRing(shard, shardCenterOrigin, centerScreen, innerRadius, 16f + progress * 8f, style.PrimaryColor, 0.55f + progress * 0.45f, -progress * 2.5f);

        float rot = Main.GlobalTimeWrappedHourly * (1.8f + progress * 7f);
        float mainFlareLen = (110f + progress * 240f) * pulse;
        float subFlareLen = (65f + progress * 140f) * pulse;

        for (int i = 0; i < 4; i++)
        {
            float armRot = rot + MathHelper.PiOver2 * i;
            Main.EntitySpriteDraw(
                shard,
                centerScreen,
                null,
                EffectDrawing.Emission(Color.Lerp(style.PrimaryColor, Color.White, 0.35f + progress * 0.45f), 0.95f),
                armRot,
                shardCenterOrigin,
                new Vector2(mainFlareLen / shard.Width, (18f + progress * 14f) / shard.Height),
                SpriteEffects.None,
                0f
            );
        }

        for (int i = 0; i < 4; i++)
        {
            float armRot = rot + MathHelper.PiOver4 + MathHelper.PiOver2 * i;
            Main.EntitySpriteDraw(
                shard,
                centerScreen,
                null,
                EffectDrawing.Emission(style.PrimaryColor, 0.65f + progress * 0.3f),
                armRot,
                shardCenterOrigin,
                new Vector2(subFlareLen / shard.Width, (12f + progress * 8f) / shard.Height),
                SpriteEffects.None,
                0f
            );
        }

        EffectDrawing.DrawGlowOnly(
            bloom,
            centerScreen,
            bloomOrigin,
            -rot,
            new Vector2((0.32f + progress * 0.58f) * pulse),
            style,
            opacity: 0.95f + progress * 0.35f,
            worldPosForLight: Projectile.Center
        );

        return false;
    }

    private static void DrawWarningRing(
        Texture2D shard,
        Vector2 origin,
        Vector2 centerScreen,
        float radius,
        float thickness,
        Color color,
        float intensity,
        float rotOffset)
    {
        const int segments = 36;
        float segmentLength = (MathHelper.TwoPi * radius / segments) * 1.45f;

        for (int i = 0; i < segments; i++)
        {
            float angle = MathHelper.TwoPi / segments * i + rotOffset;
            Vector2 pos = centerScreen + angle.ToRotationVector2() * radius;
            Main.EntitySpriteDraw(
                shard,
                pos,
                null,
                EffectDrawing.Emission(color, intensity),
                angle + MathHelper.PiOver2,
                origin,
                new Vector2(segmentLength / shard.Width, thickness / shard.Height),
                SpriteEffects.None,
                0f
            );
        }
    }
}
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
    private const int FuseTicks = 120;         // Ровно 2 секунды до взрыва
    private const float BlastRadius = 340f;    // Радиус 340 px (диаметр 680 px — пол-экрана)

    public override string Texture => "Terraria/Images/MagicPixel";

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = FuseTicks;
        Projectile.alpha = 255;
    }

    // Пока идёт отсчёт 2 секунд — урона нет (только нагнетание энергии)
    public override bool? CanDamage() => false;

    public override void AI()
    {
        Projectile.velocity = Vector2.Zero;

        float progress = 1f - (Projectile.timeLeft / (float)FuseTicks); // 0 -> 1

        if (Main.netMode != NetmodeID.Server)
        {
            Lighting.AddLight(Projectile.Center, 1.4f * (0.4f + progress), 0.45f * (0.4f + progress), 0.1f);

            // Нарастающий тикающий звук на последних 0.8 сек
            if (Projectile.timeLeft is 48 or 32 or 18 or 8)
                SoundEngine.PlaySound(SoundID.Item15 with { Pitch = 0.2f + progress * 0.6f, Volume = 0.75f }, Projectile.Center);

            // Стягивающиеся к центру солнечные искры с границы будущего взрыва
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
    }

    public override void OnKill(int timeLeft)
    {
        // --- 1. СЕРВЕР / СИНГЛ: НАНОСИМ ЧЕСТНЫЙ УРОН ПО КРУГУ И ВЫБРАСЫВАЕМ ОСКОЛКИ ---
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

            // Кольцо из 12 огненных осколков для добивания по краям экрана
            for (int i = 0; i < 12; i++)
            {
                float angle = MathHelper.TwoPi / 12f * i;
                int proj = Projectile.NewProjectile(
                    Projectile.GetSource_FromThis(),
                    Projectile.Center,
                    angle.ToRotationVector2() * 11f,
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

        // --- 2. КЛИЕНТ: ВЗРЫВ, ТРЯСКА КАМЕРЫ И ОГНЕННЫЙ ШТОРМ ЧАСТИЦ ---
        if (Main.netMode != NetmodeID.Server)
        {
            SoundEngine.PlaySound(SoundID.Item14 with { Volume = 1.25f, Pitch = -0.25f }, Projectile.Center);
            SoundEngine.PlaySound(SoundID.DD2_ExplosiveTrapExplode with { Volume = 1.1f }, Projectile.Center);

            // Тряска камеры, если игрок рядом
            if (Vector2.Distance(Main.LocalPlayer.Center, Projectile.Center) < 1100f)
            {
                PunchCameraModifier shake = new(
                    Projectile.Center,
                    Main.rand.NextVector2CircularEdge(1f, 1f),
                    16f,
                    8f,
                    30,
                    1000f,
                    nameof(CataclysmicDeathNova)
                );
                Main.instance.CameraModifiers.Add(shake);
            }

            // Мощное кольцо пламени по всему радиусу BlastRadius
            for (int i = 0; i < 90; i++)
            {
                float angle = MathHelper.TwoPi / 90f * i;
                Vector2 dir = angle.ToRotationVector2();
                Dust ring = Dust.NewDustPerfect(Projectile.Center + dir * 20f, DustID.SolarFlare, dir * Main.rand.NextFloat(10f, 22f), Scale: 2.6f);
                ring.noGravity = true;
            }

            for (int i = 0; i < 60; i++)
            {
                Vector2 vel = Main.rand.NextVector2Circular(16f, 16f);
                Dust core = Dust.NewDustPerfect(Projectile.Center, DustID.Torch, vel, Scale: 2.8f);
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
        // Центр ромба для симметричного заострения с обоих концов
        Vector2 shardCenterOrigin = new Vector2(shard.Width * 0.5f, shard.Height * 0.5f);
        Vector2 centerScreen = Projectile.Center - Main.screenPosition;

        float progress = 1f - (Projectile.timeLeft / (float)FuseTicks); // 0 -> 1
        float pulse = 1f + MathF.Sin(progress * progress * 45f) * 0.12f;

        // 1. Мягкая фоновая подсветка опасной зоны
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

        // 2. Чёткий светящийся контур границы взрыва (радиус 340 px) + сжимающееся внутреннее кольцо
        DrawWarningRing(shard, shardCenterOrigin, centerScreen, BlastRadius, 12f, style.SecondaryColor, 0.45f + progress * 0.45f, progress * 1.5f);

        float innerRadius = MathHelper.Lerp(BlastRadius, 28f, progress);
        DrawWarningRing(shard, shardCenterOrigin, centerScreen, innerRadius, 16f + progress * 8f, style.PrimaryColor, 0.55f + progress * 0.45f, -progress * 2.5f);

        // 3. Острые солнечные лучи-блики (вместо обрубленных палок!)
        float rot = Main.GlobalTimeWrappedHourly * (1.8f + progress * 7f);
        float mainFlareLen = (110f + progress * 240f) * pulse;
        float subFlareLen = (65f + progress * 140f) * pulse;

        // 4 главных длинных луча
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

        // 4 диагональных коротких луча для объёмной 8-лучевой звезды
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

        // 4. Раскалённое ядро в точной точке смерти босса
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
        const int segments = 32;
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
                angle + MathHelper.PiOver2, // По касательной к окружности
                origin,
                new Vector2(segmentLength / shard.Width, thickness / shard.Height),
                SpriteEffects.None,
                0f
            );
        }
    }
}
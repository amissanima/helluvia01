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
using helluvia01.Content.Buffs;
using helluvia01.Content.Mechanics.Orbs;
using helluvia01.Content.Graphics;
using static helluvia01.Content.NPCs.Bosses.MestarienMestari.ConclaveSawbladeWallProjectile;
using helluvia01.Content.Particles;

namespace helluvia01.Content.NPCs.Bosses.MestarienMestari;

/// <summary>
/// 0. Служебный VFX-прожектайл для отрисовки мгновенных событий (разлом при разрушении Death Orb, молния Blood Orb) строго в PreDraw.
/// ai[0]: 0 = DimensionalTear (ai[1] = rotation), 1 = CrimsonLightning (ai[1] = 1f если миррор Xaeph's Mirror, velocity = endWorldPos).
/// </summary>
public sealed class GrandMasterTransientVfx : ModProjectile
{
    
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.ShadowBeamHostile}";
    public enum GrandMasterCastWord : byte
    {
        Pierce = 0,
        Cleave = 1,
        Void = 2,
        Ignite = 3,
        Corona = 4,
        Seal = 5,
        Blind = 6,
        Astrolabe = 7
    }
    private int MaxLife => (int)Projectile.ai[0] switch
    {
        2 => 42,
        3 => 34,
        4 => Projectile.ai[1] >= 400f ? 54 : 38,
        5 => 24,
        6 => 36,
        7 => 38,
        8 => 42,
        9 => 22,
        10 => 22, // Агрессивный контакт с BloodOrb + HDLightningCluster
        11 => 28, // Большой ответный HDLightning
        _ => 22
    };

    private static (string text, Color glow, Color core) ResolveCastWord(GrandMasterCastWord word) => word switch
{
    GrandMasterCastWord.Cleave    => ("CLEAVE ",    new Color(178, 14, 48), new Color(255, 185, 202)),
    GrandMasterCastWord.Void      => ("VOID ",      new Color(155, 18, 64), new Color(235, 195, 255)),
    GrandMasterCastWord.Ignite    => ("IGNITE ",    new Color(186, 20, 38), new Color(255, 205, 165)),
    GrandMasterCastWord.Corona    => ("CORONA ",    new Color(195, 16, 42), new Color(255, 212, 145)),
    GrandMasterCastWord.Seal      => ("SEAL ",      new Color(172, 12, 46), new Color(255, 195, 165)),
    GrandMasterCastWord.Blind     => ("BLIND ",     new Color(168, 22, 54), new Color(245, 232, 238)),
    GrandMasterCastWord.Astrolabe => ("ASTROLABE ", new Color(185, 14, 44), new Color(255, 210, 138)),
    _                             => ("PIERCE ",    new Color(176, 16, 56), new Color(255, 190, 215))
};


    public static void SpawnFireballLaunchRecoil(Terraria.DataStructures.IEntitySource source, Vector2 worldPos, float launchRotation, float scale = 1f)
        => Spawn(source, worldPos, new Vector2(launchRotation + MathHelper.Pi, 0f), 9f, scale, 22);
    public static void SpawnOrbShatter(Terraria.DataStructures.IEntitySource source, Vector2 worldPos)
        => Spawn(source, worldPos, Vector2.Zero, 5f, 0f, 24);

    public static void SpawnDimensionalTear(Terraria.DataStructures.IEntitySource source, Vector2 worldPos, float rotation)
        => Spawn(source, worldPos, Vector2.Zero, 0f, rotation, 22);

    public static void SpawnLightningBeam(Terraria.DataStructures.IEntitySource source, Vector2 startWorld, Vector2 endWorld, bool mirrored)
        => Spawn(source, startWorld, endWorld, 1f, mirrored ? 1f : 0f, 22);

    public static void SpawnBlackHoleBurst(Terraria.DataStructures.IEntitySource source, Vector2 worldPos, float scale = 1f)
    => Spawn(source, worldPos, Vector2.Zero, 2f, scale, 42);

    public static void SpawnArcaneCastBurst(Terraria.DataStructures.IEntitySource source, Vector2 worldPos, float aimRotation, float scale = 1f, GrandMasterCastWord word = GrandMasterCastWord.Pierce)
        => Spawn(source, worldPos, new Vector2(aimRotation, (float)word), 6f, scale, 36);

    public static void SpawnBlackHoleSpawn(Terraria.DataStructures.IEntitySource source, Vector2 worldPos, float scale = 1f)
        => Spawn(source, worldPos, new Vector2(Main.rand.NextFloat(MathHelper.TwoPi), (float)GrandMasterCastWord.Void), 7f, scale, 38);

    public static void SpawnRunicCastHalo(Terraria.DataStructures.IEntitySource source, Vector2 worldPos, GrandMasterCastWord word, float radiusPx = 88f, float rotation = 0f)
        => Spawn(source, worldPos, new Vector2(rotation, (float)word), 8f, radiusPx, 42);

    public static void SpawnHexDetonation(Terraria.DataStructures.IEntitySource source, Vector2 worldPos, float radiusPx)
        => Spawn(source, worldPos, Vector2.Zero, 3f, radiusPx, 34);

    public static void SpawnFireballBlast(Terraria.DataStructures.IEntitySource source, Vector2 worldPos, float radiusPx)
        => Spawn(source, worldPos, Vector2.Zero, 4f, radiusPx, radiusPx >= 400f ? 54 : 38);

    public static void SpawnBloodOrbImpact(Terraria.DataStructures.IEntitySource source, Vector2 worldPos, float hitAngle, bool mirrored)
        => Spawn(source, worldPos, new Vector2(hitAngle, mirrored ? 1f : 0f), 10f, 1f, 22);

    public static void SpawnHeavyBloodLightning(Terraria.DataStructures.IEntitySource source, Vector2 startWorld, Vector2 endWorld, bool mirrored)
        => Spawn(source, startWorld, endWorld, 11f, mirrored ? 1f : 0f, 28);

    private static void Spawn(Terraria.DataStructures.IEntitySource source, Vector2 pos, Vector2 vel, float mode, float param, int life)
    {
        int idx = Projectile.NewProjectile(source, pos, vel, ModContent.ProjectileType<GrandMasterTransientVfx>(), 0, 0f, Main.myPlayer, mode, param);
        if (idx >= 0 && idx < Main.maxProjectiles)
            Main.projectile[idx].timeLeft = life;
    }

    public override void SetDefaults()
    {
        Projectile.width = 4;
        Projectile.height = 4;
        Projectile.hostile = false;
        Projectile.friendly = false;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 22;
    }

    public override bool ShouldUpdatePosition() => false;
    public override void AI()
    {
        // Мощный взрывной MotionBlur + RadialBlur после детонации огромного фаербола
        if ((int)Projectile.ai[0] == 4 && Projectile.ai[1] >= 400f && !Main.dedServ)
        {
            int elapsed = MaxLife - Projectile.timeLeft;
            if (elapsed < 30)
            {
                float fade = MathF.Pow(1f - elapsed / 30f, 1.4f);
                Player local = Main.LocalPlayer;
                Vector2 playerPos = local.active ? local.Center : Projectile.Center;
                Vector2 radialDir = (playerPos - Projectile.Center).SafeNormalize(Vector2.UnitX);

                ScreenPostProcessSystem.RequestNineLivesPostProcess(new NineLivesPostProcessParams
                {
                    Active = true,
                    PlayerWorldCenter = Projectile.Center,
                    VelocityUv = radialDir * (0.022f * fade),
                    ReverseFisheyeStrength = 0f,
                    MotionBlurStrength = 0.62f * fade,
                    RadialBlurStrength = 0.48f * fade,
                    FogDensity = 0f,
                    FogTurbulence = 0f,
                    FogClearRadius = 1f,
                    FogDarkColor = Color.Black,
                    FogScatterColor = Color.Black
                });
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        SpriteBatch sb = Main.spriteBatch;
        Vector2 screenPos = Projectile.Center - Main.screenPosition;
        float progress = Math.Clamp(1f - Projectile.timeLeft / (float)MaxLife, 0f, 1f);
        float easeOut = 1f - MathF.Pow(1f - progress, 2.6f);
        float fade = MathF.Pow(1f - progress, 1.35f);
        Texture2D ring = EffectDrawing.SoftShockwaveRing;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Color obsidian = new(10, 2, 8);
        Color white = new(255, 250, 248);

        switch ((int)Projectile.ai[0])
        {
            case 0: // DimensionalTear
                EffectDrawing.DrawDimensionalTear(
                    Projectile.Center, Projectile.ai[1], 140f, 46f,
                    MathF.Sin(progress * MathHelper.Pi), Projectile.whoAmI * 1.37f,
                    new Color(10, 2, 16), new Color(155, 45, 225), new Color(255, 205, 70), 1.15f);
                break;

            case 1: // CrimsonLightning
                EffectDrawing.DrawCrimsonLightning(
                    Projectile.Center, Projectile.velocity, progress, Projectile.whoAmI * 3.13f,
                    1.15f, false, Projectile.ai[1] > 0.5f ? new Color(115, 235, 255) : Color.White);
                break;

            case 2: // BlackHoleBurst — увеличен под раздутую чёрную дыру
            {
                float s = Projectile.ai[1] > 0f ? Projectile.ai[1] : 1f;
                Color cyan = new(115, 235, 255);
                Color violet = new(165, 42, 235);
                Color crimson = new(245, 22, 58);

                float flash = MathF.Pow(1f - progress, 1.9f);
                float baseDiam = MathHelper.Lerp(64f, 590f * s, easeOut);
                sb.Draw(bloom, screenPos, null, EffectDrawing.Surface(obsidian, 0.94f * fade), 0f, bloom.Size() * 0.5f, (baseDiam * 0.88f) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(bloom, screenPos, null, EffectDrawing.Emission(violet, 0.78f * fade), 0f, bloom.Size() * 0.5f, (baseDiam * 1.15f) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(bloom, screenPos, null, EffectDrawing.Emission(cyan, 0.96f * flash), 0f, bloom.Size() * 0.5f, (baseDiam * 0.76f) / bloom.Width, SpriteEffects.None, 0f);

                for (int w = 0; w < 3; w++)
                {
                    float wT = Math.Clamp((progress - w * 0.08f) / 0.92f, 0f, 1f);
                    if (wT <= 0f) continue;
                    float wEase = 1f - MathF.Pow(1f - wT, 2.5f);
                    float wFade = MathF.Pow(1f - wT, 1.25f);
                    float wDiam = MathHelper.Lerp(56f, (420f + w * 120f) * s, wEase);
                    Color wCol = w == 0 ? cyan : (w == 1 ? violet : crimson);

                    sb.Draw(ring, screenPos, null, EffectDrawing.Surface(obsidian, 0.78f * wFade), w, ring.Size() * 0.5f, (wDiam * 1.05f) / ring.Width, SpriteEffects.None, 0f);
                    sb.Draw(ring, screenPos, null, EffectDrawing.Emission(wCol, 1.0f * wFade), progress * (2.6f - w), ring.Size() * 0.5f, wDiam / ring.Width, SpriteEffects.None, 0f);
                }

                EffectDrawing.DrawSapphireRays(sb, screenPos, 500f * s * easeOut, progress * 1.7f, violet, cyan, white, fade * 1.55f, rayDensity: 1.55f);
                EffectDrawing.DrawSharpCrossFlare(screenPos, progress * 0.9f, progress, 470f * s, 36f * s, obsidian, crimson, white, fade, crossRatio: 0.85f);
                EffectDrawing.DrawRunicArc(sb, screenPos, "COLLAPSE ", MathHelper.Lerp(68f, 225f * s, easeOut), -progress * 1.5f, 30f * s, 4.8f, obsidian, cyan, white, fade * 0.92f);
                break;
            }

            case 3: // HexDetonation
            {
                float r = Math.Max(70f, Projectile.ai[1]);
                Color violet = new(155, 45, 225);
                Color crimson = new(245, 22, 58);
                Color gold = new(255, 205, 70);

                // Вспышка ядра
                float flashEnv = MathF.Pow(1f - progress, 2.2f);
                sb.Draw(bloom, screenPos, null, EffectDrawing.Emission(crimson, 0.78f * flashEnv), 0f, bloom.Size() * 0.5f, (r * 2.8f) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(bloom, screenPos, null, EffectDrawing.Emission(white, 0.90f * flashEnv), 0f, bloom.Size() * 0.5f, (r * 1.25f) / bloom.Width, SpriteEffects.None, 0f);

                // 3 расходящиеся ударные волны
                for (int w = 0; w < 3; w++)
                {
                    float wDiam = MathHelper.Lerp(r * 0.35f, r * (2.65f + w * 0.45f), MathF.Pow(easeOut, 0.85f + w * 0.15f));
                    Color wCol = w == 0 ? crimson : (w == 1 ? violet : gold);
                    sb.Draw(ring, screenPos, null, EffectDrawing.Surface(obsidian, 0.65f * fade), w, ring.Size() * 0.5f, (wDiam * 1.04f) / ring.Width, SpriteEffects.None, 0f);
                    sb.Draw(ring, screenPos, null, EffectDrawing.Emission(wCol, (0.95f - w * 0.18f) * fade), -progress * 2f + w, ring.Size() * 0.5f, wDiam / ring.Width, SpriteEffects.None, 0f);
                }

                // Выгорающее руническое кольцо + радиальные лучи + резкий крест
                Texture2D rune = EffectDrawing.DemonicRuneRing;
                float runeDiam = MathHelper.Lerp(r * 1.7f, r * 2.25f, easeOut);
                sb.Draw(rune, screenPos, null, EffectDrawing.Emission(crimson, 0.85f * fade), progress * 0.9f, rune.Size() * 0.5f, runeDiam / rune.Width, SpriteEffects.None, 0f);

                EffectDrawing.DrawSapphireRays(sb, screenPos, r * 3.1f * easeOut, -progress * 1.1f, obsidian, violet, white, fade * 1.35f, rayDensity: 1.5f);
                EffectDrawing.DrawSharpCrossFlare(screenPos, MathHelper.PiOver4, progress, r * 3.0f, 26f, obsidian, crimson, white, fade, crossRatio: 1.0f);
                break;
            }

            case 4: // FireballBlast
            {
                float r = Math.Max(140f, Projectile.ai[1]);
                Color deepRed = new(145, 14, 24);
                Color magma = new(255, 88, 26);
                Color gold = new(255, 210, 75);

                float coreEnv = MathF.Pow(1f - progress, 1.9f);
                sb.Draw(bloom, screenPos, null, EffectDrawing.Emission(deepRed, 0.85f * fade), 0f, bloom.Size() * 0.5f, (r * 3.1f * easeOut) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(bloom, screenPos, null, EffectDrawing.Emission(magma, 0.92f * coreEnv), 0f, bloom.Size() * 0.5f, (r * 2.1f * easeOut) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(bloom, screenPos, null, EffectDrawing.Emission(white, 1.0f * coreEnv * coreEnv), 0f, bloom.Size() * 0.5f, (r * 1.1f) / bloom.Width, SpriteEffects.None, 0f);

                for (int w = 0; w < 3; w++)
                {
                    float wT = Math.Clamp((progress - w * 0.08f) / 0.92f, 0f, 1f);
                    if (wT <= 0f) continue;
                    float wEase = 1f - MathF.Pow(1f - wT, 2.4f);
                    float wFade = MathF.Pow(1f - wT, 1.3f);
                    float wDiam = MathHelper.Lerp(32f, r * (2.6f + w * 0.5f), wEase);
                    Color wCol = w == 0 ? gold : (w == 1 ? magma : new Color(245, 22, 58));

                    sb.Draw(ring, screenPos, null, EffectDrawing.Surface(obsidian, 0.72f * wFade), w, ring.Size() * 0.5f, (wDiam * 1.05f) / ring.Width, SpriteEffects.None, 0f);
                    sb.Draw(ring, screenPos, null, EffectDrawing.Emission(wCol, 0.98f * wFade), progress * 1.8f, ring.Size() * 0.5f, wDiam / ring.Width, SpriteEffects.None, 0f);
                }

                EffectDrawing.DrawSapphireRays(sb, screenPos, r * 3.4f * easeOut, progress * 1.4f, deepRed, magma, white, fade * 1.45f, rayDensity: 1.7f);
                EffectDrawing.DrawSharpCrossFlare(screenPos, 0f, progress, r * 3.2f, 32f, obsidian, magma, white, fade, crossRatio: 0.95f);
                if (r >= 400f)
                {
                    EffectDrawing.DrawSapphireRays(sb, screenPos, r * 5.2f * easeOut, -progress * 2.4f, deepRed, gold, white, fade * 2.35f, rayDensity: 2.45f, coreRadius: 0.14f);
                    EffectDrawing.DrawSapphireRays(sb, screenPos, r * 4.4f * easeOut, progress * 1.9f + MathHelper.PiOver4, magma, new Color(245, 22, 58), white, fade * 1.95f, rayDensity: 2.15f, coreRadius: 0.18f);
                    EffectDrawing.DrawSharpCrossFlare(screenPos, MathHelper.PiOver4, progress, r * 4.4f, 48f, obsidian, gold, white, fade, crossRatio: 0.92f);
                }
                break;
            }
            case 5: // OrbShatter: CrossFlare + HDLightningCluster
            {
                Color violet = new(172, 58, 245);
                Color gold = new(255, 210, 85);
                float time = Main.GlobalTimeWrappedHourly;

                EffectDrawing.DrawSharpCrossFlare(
                    screenPos: screenPos,
                    forwardRotation: Projectile.whoAmI * 0.7f + progress * 0.35f,
                    progress: progress,
                    maxLengthPx: 210f,
                    maxThicknessPx: 22f,
                    darkColor: obsidian,
                    glowColor: violet,
                    coreColor: white,
                    opacity: fade,
                    crossRatio: 0.82f
                );

                for (int k = 0; k < 5; k++)
                {
                    float ang = Projectile.whoAmI + k * (MathHelper.TwoPi / 5f);
                    Vector2 endScreen = screenPos + ang.ToRotationVector2() * MathHelper.Lerp(32f, 128f, easeOut);
                    EffectDrawing.DrawUltraHDLightningCluster(
                        sb: sb,
                        startScreenPos: screenPos,
                        endScreenPos: endScreen,
                        time: time + k * 0.17f,
                        opacity: fade * 0.95f,
                        darkColor: obsidian,
                        crimsonColor: k % 2 == 0 ? violet : gold,
                        coreColor: white,
                        sagPx: 0f
                    );
                }
                break;
            }
            case 6: // ArcaneCastBurst — контрастная и крупная вспышка + руны
            {
                float rot = Projectile.velocity.X;
                float s = Projectile.ai[1] > 0f ? Projectile.ai[1] : 1f;
                var (wordText, glowCol, coreCol) = ResolveCastWord((GrandMasterCastWord)(int)Projectile.velocity.Y);
                Color deepViolet = new(96, 18, 185);
                float flash = MathF.Pow(1f - progress, 2.0f);

                // Обсидиановая подложка, чтобы вспышка читалась поверх красной печати босса
                sb.Draw(bloom, screenPos, null, EffectDrawing.Surface(obsidian, 0.88f * fade),
                    0f, bloom.Size() * 0.5f, (240f * s * (0.65f + 0.4f * easeOut)) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(bloom, screenPos, null, EffectDrawing.Emission(deepViolet, 0.95f * fade),
                    0f, bloom.Size() * 0.5f, (250f * s * (0.65f + 0.45f * easeOut)) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(bloom, screenPos, null, EffectDrawing.Emission(coreCol, 1.0f * flash),
                    0f, bloom.Size() * 0.5f, (130f * s) / bloom.Width, SpriteEffects.None, 0f);

                // Две встречные ударные волны
                sb.Draw(ring, screenPos, null, EffectDrawing.Emission(glowCol, 1.0f * fade),
                    rot, ring.Size() * 0.5f, MathHelper.Lerp(22f, 235f * s, easeOut) / ring.Width, SpriteEffects.None, 0f);
                sb.Draw(ring, screenPos, null, EffectDrawing.Emission(coreCol, 0.92f * flash),
                    -rot, ring.Size() * 0.5f, MathHelper.Lerp(14f, 155f * s, easeOut) / ring.Width, SpriteEffects.None, 0f);

                EffectDrawing.DrawSapphireRays(sb, screenPos, 300f * s * (0.45f + 0.65f * easeOut), rot + progress * 1.4f,
                    deepViolet, glowCol, coreCol, 1.65f * fade, rayDensity: 1.45f, coreRadius: 0.16f);

                EffectDrawing.DrawSharpCrossFlare(screenPos, rot, progress, 315f * s, 30f * s,
                    obsidian, glowCol, white, fade, crossRatio: 0.78f);

                float runeAlpha = Math.Clamp(progress / 0.14f, 0f, 1f) * MathF.Pow(1f - progress, 0.85f);
                EffectDrawing.DrawRunicArc(sb, screenPos, wordText, MathHelper.Lerp(68f, 168f * s, easeOut),
                    rot + progress * 1.15f, 30f * s, 4.4f, obsidian, glowCol, coreCol, runeAlpha, outwardRaysIntensity: 0.72f);
                break;
            }
            case 7: // BlackHoleSpawn — имплозия + shockwave при появлении чёрной дыры
            {
                float rot = Projectile.velocity.X;
                float s = Projectile.ai[1] > 0f ? Projectile.ai[1] : 1f;
                Color cyan = new(115, 235, 255);
                Color violet = new(168, 46, 240);
                float flash = MathF.Pow(1f - progress, 2.0f);

                sb.Draw(bloom, screenPos, null, EffectDrawing.Surface(obsidian, 0.95f * fade),
                    0f, bloom.Size() * 0.5f, (210f * s) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(bloom, screenPos, null, EffectDrawing.Emission(cyan, 0.92f * flash),
                    0f, bloom.Size() * 0.5f, (115f * s) / bloom.Width, SpriteEffects.None, 0f);

                // Схлопывающееся внутрь кольцо + расходящийся shockwave
                sb.Draw(ring, screenPos, null, EffectDrawing.Emission(violet, 0.95f * fade),
                    -rot - progress * 3f, ring.Size() * 0.5f, MathHelper.Lerp(210f * s, 26f, easeOut) / ring.Width, SpriteEffects.None, 0f);
                sb.Draw(ring, screenPos, null, EffectDrawing.Emission(cyan, 1.0f * fade),
                    rot + progress * 2.2f, ring.Size() * 0.5f, MathHelper.Lerp(18f, 250f * s, easeOut) / ring.Width, SpriteEffects.None, 0f);

                EffectDrawing.DrawSapphireRays(sb, screenPos, 245f * s * easeOut, -progress * 2.1f, violet, cyan, white, 1.35f * fade, rayDensity: 1.35f);
                EffectDrawing.DrawSharpCrossFlare(screenPos, rot, progress, 240f * s, 24f * s, obsidian, cyan, white, fade, crossRatio: 0.90f);
                EffectDrawing.DrawRunicArc(sb, screenPos, "VOID ", MathHelper.Lerp(96f * s, 52f * s, easeOut),
                    rot + progress * 2.4f, 20f * s, 3.2f, obsidian, new Color(165, 18, 58), white, fade);
                break;
            }
            case 8: // RunicCastHalo — чёткое бордовое кольцо рун с внешними RadialRays
            {
                float rot = Projectile.velocity.X;
                float targetR = Math.Max(105f, Projectile.ai[1]);
                var (wordText, glowCol, coreCol) = ResolveCastWord((GrandMasterCastWord)(int)Projectile.velocity.Y);
                float curR = MathHelper.Lerp(targetR * 0.56f, targetR * 1.15f, easeOut);
                float glyphSize = Math.Clamp(targetR * 0.27f, 24f, 38f);
                float runeAlpha = Math.Clamp(progress / 0.14f, 0f, 1f) * MathF.Pow(1f - progress, 0.82f);

                sb.Draw(ring, screenPos, null, EffectDrawing.Emission(glowCol, 0.72f * runeAlpha),
                    rot, ring.Size() * 0.5f, (curR * 2.08f) / ring.Width, SpriteEffects.None, 0f);
                EffectDrawing.DrawRunicArc(sb, screenPos, wordText, curR, rot + progress * 1.1f,
                    glyphSize, 4.2f, obsidian, glowCol, coreCol, runeAlpha, outwardRaysIntensity: 0.78f);
                break;
            }
            case 9: // FireballLaunchRecoil — направленная волна и веер игл против вектора полёта
            {
                float backRot = Projectile.velocity.X;
                Vector2 backDir = backRot.ToRotationVector2();
                float s = Projectile.ai[1] > 0f ? Projectile.ai[1] : 1f;
                Texture2D needle = EffectDrawing.ElongatedNeedleRay;
                Vector2 needleOrigin = new(0f, needle.Height * 0.5f);

                Color crimson = new(225, 26, 36);
                Color magma = new(255, 118, 28);
                Color core = new(255, 248, 212);
                float flash = MathF.Pow(1f - progress, 2.2f);

                // Вспышка в точке отрыва
                sb.Draw(bloom, screenPos, null, EffectDrawing.Emission(magma, 0.92f * fade),
                    0f, bloom.Size() * 0.5f, (175f * s * (0.55f + 0.5f * easeOut)) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(bloom, screenPos, null, EffectDrawing.Emission(core, 1.0f * flash),
                    0f, bloom.Size() * 0.5f, (96f * s) / bloom.Width, SpriteEffects.None, 0f);

                // 2 сплющенных в перспективе кольца ударной волны, откатывающихся назад
                for (int w = 0; w < 2; w++)
                {
                    float wT = Math.Clamp((progress - w * 0.10f) / 0.90f, 0f, 1f);
                    if (wT <= 0f) continue;
                    float wEase = 1f - MathF.Pow(1f - wT, 2.4f);
                    float wFade = MathF.Pow(1f - wT, 1.25f);

                    Vector2 wavePos = screenPos + backDir * MathHelper.Lerp(6f, (88f + w * 46f) * s, wEase);
                    float heightPx = MathHelper.Lerp(42f, (215f + w * 45f) * s, wEase);
                    float widthPx = heightPx * MathHelper.Lerp(0.42f, 0.24f, wEase);
                    Color wCol = w == 0 ? core : magma;

                    sb.Draw(ring, wavePos, null, EffectDrawing.Emission(crimson, 0.78f * wFade),
                        backRot, ring.Size() * 0.5f, new Vector2((widthPx * 1.18f) / ring.Width, (heightPx * 1.08f) / ring.Height), SpriteEffects.None, 0f);
                    sb.Draw(ring, wavePos, null, EffectDrawing.Emission(wCol, 0.98f * wFade),
                        backRot, ring.Size() * 0.5f, new Vector2(widthPx / ring.Width, heightPx / ring.Height), SpriteEffects.None, 0f);
                }
                

                // Конус острых игл, выстреливающих строго назад
                const int rayCount = 11;
                for (int i = 0; i < rayCount; i++)
                {
                    float t = i / (float)(rayCount - 1) - 0.5f; // -0.5..0.5
                    float jitter = MathF.Sin(Projectile.whoAmI * 7.3f + i * 4.1f) * 0.08f;
                    float ang = backRot + t * 1.18f + jitter;
                    float travel = MathHelper.Lerp(8f, (155f + (i % 3) * 42f) * s, easeOut) * (1f - MathF.Abs(t) * 0.45f);
                    float len = MathHelper.Lerp(92f, 24f, progress) * s;
                    float thick = MathHelper.Lerp(9.5f, 2.2f, progress) * s;
                    Vector2 pos = screenPos + ang.ToRotationVector2() * travel;

                    sb.Draw(needle, pos, null, EffectDrawing.Emission(magma, 0.90f * fade),
                        ang, needleOrigin, new Vector2(len / needle.Width, (thick * 1.9f) / needle.Height), SpriteEffects.None, 0f);
                    sb.Draw(needle, pos, null, EffectDrawing.Emission(core, 0.96f * fade),
                        ang, needleOrigin, new Vector2((len * 0.78f) / needle.Width, (thick * 0.65f) / needle.Height), SpriteEffects.None, 0f);
                }

                // Поперечный блик отдачи
                EffectDrawing.DrawSharpCrossFlare(screenPos, backRot, progress, 230f * s, 22f * s, obsidian, magma, core, fade, crossRatio: 0.85f);
                break;
            }
            case 10: // BloodOrbImpact — агрессивный контакт + радиальный HDLightningCluster
            {
                float hitRot = Projectile.velocity.X;
                bool mirrored = Projectile.velocity.Y > 0.5f;
                float time = Main.GlobalTimeWrappedHourly;
                float flash = MathF.Pow(1f - progress, 2.2f);

                Color primary = mirrored ? new Color(65, 215, 255) : new Color(245, 22, 58);
                Color core = mirrored ? new Color(235, 252, 255) : new Color(255, 220, 226);

                sb.Draw(bloom, screenPos, null, EffectDrawing.Surface(obsidian, 0.92f * fade),
                    0f, bloom.Size() * 0.5f, (195f * (0.6f + 0.5f * easeOut)) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(bloom, screenPos, null, EffectDrawing.Emission(primary, 0.95f * flash),
                    0f, bloom.Size() * 0.5f, (165f * (0.7f + 0.4f * easeOut)) / bloom.Width, SpriteEffects.None, 0f);

                // Двойная ударная волна от контакта
                sb.Draw(ring, screenPos, null, EffectDrawing.Surface(obsidian, 0.80f * fade),
                    hitRot, ring.Size() * 0.5f, MathHelper.Lerp(26f, 215f, easeOut) / ring.Width, SpriteEffects.None, 0f);
                sb.Draw(ring, screenPos, null, EffectDrawing.Emission(primary, 1.0f * fade),
                    -hitRot, ring.Size() * 0.5f, MathHelper.Lerp(20f, 195f, easeOut) / ring.Width, SpriteEffects.None, 0f);
                sb.Draw(ring, screenPos, null, EffectDrawing.Emission(core, 0.95f * flash),
                    hitRot, ring.Size() * 0.5f, MathHelper.Lerp(12f, 125f, easeOut) / ring.Width, SpriteEffects.None, 0f);

                EffectDrawing.DrawSharpCrossFlare(screenPos, hitRot, progress, 240f, 26f, obsidian, primary, core, fade, crossRatio: 0.72f);

                // 6 кластеров HD-молний во все стороны от сферы
                for (int k = 0; k < 6; k++)
                {
                    float ang = hitRot + k * (MathHelper.TwoPi / 6f) + MathF.Sin(Projectile.whoAmI + k * 2.3f) * 0.22f;
                    float reach = MathHelper.Lerp(38f, 148f + (k % 2) * 34f, easeOut);
                    Vector2 endScreen = screenPos + ang.ToRotationVector2() * reach;

                    EffectDrawing.DrawUltraHDLightningCluster(
                        sb: sb,
                        startScreenPos: screenPos,
                        endScreenPos: endScreen,
                        time: time + k * 0.19f,
                        opacity: fade,
                        darkColor: obsidian,
                        crimsonColor: primary,
                        coreColor: core,
                        sagPx: 0f
                    );
                }
                break;
            }
            case 11: // HeavyBloodLightning — мощный ответный разряд HD-молнии
            {
                bool mirrored = Projectile.ai[1] > 0.5f;
                float time = Main.GlobalTimeWrappedHourly;
                Vector2 endWorld = Projectile.velocity;
                Vector2 endScreen = endWorld - Main.screenPosition;
                Color primary = mirrored ? new Color(85, 225, 255) : new Color(245, 22, 58);
                Color core = mirrored ? new Color(235, 252, 255) : new Color(255, 232, 236);

                // Основной толстый ствол + два параллельных HD-кластера
                EffectDrawing.DrawCrimsonLightning(Projectile.Center, endWorld, progress, Projectile.whoAmI * 4.17f, 1.85f, false, core);
                for (int c = 0; c < 2; c++)
                {
                    EffectDrawing.DrawUltraHDLightningCluster(
                        sb: sb,
                        startScreenPos: screenPos,
                        endScreenPos: endScreen,
                        time: time * 1.4f + c * 0.31f,
                        opacity: fade * 1.05f,
                        darkColor: obsidian,
                        crimsonColor: primary,
                        coreColor: core,
                        sagPx: c == 0 ? 0f : 14f
                    );
                }

                // Вспышка в точке удара
                float flash = MathF.Pow(1f - progress, 1.8f);
                sb.Draw(bloom, endScreen, null, EffectDrawing.Emission(primary, 0.95f * flash),
                    0f, bloom.Size() * 0.5f, MathHelper.Lerp(70f, 220f, easeOut) / bloom.Width, SpriteEffects.None, 0f);
                EffectDrawing.DrawSharpCrossFlare(endScreen, progress * 1.2f, progress, 260f, 30f, obsidian, primary, core, fade, crossRatio: 0.9f);
                break;
            }
        }

        return false;
    }
}

/// <summary>
/// 1. Защитные фиолетово-золотые сферы (Death Orbs). Пока жива хотя бы одна — босс получает 98% DR.
/// </summary>
public sealed class GrandMasterDeathOrb : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.ShadowBeamHostile}";

    private int _hitCooldown;
    private float _hitFlash;

    private int HitsTaken => (int)Projectile.ai[2];

    private int ResolveMaxHits()
    {
        int ownerIndex = (int)Projectile.ai[0];
        if (ownerIndex >= 0 && ownerIndex < Main.maxNPCs && Main.npc[ownerIndex].active
            && Main.npc[ownerIndex].ModNPC is MestarienMestari boss)
        {
            return 1 + boss.OrbProfile.OrbCount / 3;
        }
        return 1;
    }

    public override bool CanHitPlayer(Player target) => false;

    public override void SetDefaults()
    {
        Projectile.width = 46;
        Projectile.height = 46;
        Projectile.hostile = false;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.hide = true;
        Projectile.timeLeft = 18000;
    }

    public override void DrawBehind(
        int index,
        System.Collections.Generic.List<int> behindNPCsAndTiles,
        System.Collections.Generic.List<int> behindNPCs,
        System.Collections.Generic.List<int> behindProjectiles,
        System.Collections.Generic.List<int> overPlayers,
        System.Collections.Generic.List<int> overWiresUI)
    {
        behindNPCs.Add(index);
    }

    private static bool IsAoeProjectile(Projectile p)
    {
        // Крупные взрывы, ауры, волны, широкие кливы
        if (Math.Max(p.width, p.height) > 96)
            return true;

        // Стоячие или почти неподвижные пробивающие зоны (облака, вспышки взрыва, поля урона)
        if (p.penetrate == -1 && p.velocity.LengthSquared() < 4f)
            return true;

        return false;
    }

    public override void AI()
    {
        int ownerIndex = (int)Projectile.ai[0];
        if (ownerIndex < 0 || ownerIndex >= Main.maxNPCs || !Main.npc[ownerIndex].active || Main.npc[ownerIndex].ModNPC is not MestarienMestari boss)
        {
            Projectile.Kill();
            return;
        }

        if (_hitCooldown > 0)
            _hitCooldown--;
        if (_hitFlash > 0f)
            _hitFlash = Math.Max(0f, _hitFlash - 0.10f);

        int slot = (int)Projectile.ai[1];
        int total = Math.Max(1, boss.OrbProfile.DeathOrbCount);

        // В 2.55 раза быстрее базовой орбиты
        float angle = boss.OrbitalAngle * 2.55f + slot * (MathHelper.TwoPi / total);
        Projectile.Center = boss.NPC.Center + new Vector2(MathF.Cos(angle) * 210f, MathF.Sin(angle) * 168f);
        Projectile.rotation += 0.14f;

        if (_hitCooldown > 0)
            return;

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (!p.active || !p.friendly || p.hostile || p.damage <= 0 || !p.Hitbox.Intersects(Projectile.Hitbox))
                continue;

            if (IsAoeProjectile(p))
                continue;

            if (p.usesLocalNPCImmunity && p.localNPCImmunity[ownerIndex] != 0)
                continue;

            if (p.penetrate > 0)
            {
                p.penetrate--;
                if (p.penetrate == 0)
                    p.Kill();
            }

            _hitCooldown = 8;
            _hitFlash = 1f;
            Projectile.ai[2] += 1f;
            Projectile.netUpdate = true;

            int maxHits = ResolveMaxHits();
            if (HitsTaken >= maxHits)
            {
                boss.NotifyDeathOrbShattered(Projectile.Center);
                Projectile.Kill();
                return;
            }

            // Отдача и треск щита на промежуточных попаданиях
            float dmgRatio = HitsTaken / (float)maxHits;
            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item27 with { Pitch = -0.15f + dmgRatio * 0.65f, Volume = 0.85f }, Projectile.Center);

            EffectDrawing.SpawnParallaxNeedleWave(
                Projectile.Center, 8, 5f, 12f,
                new Color(162, 48, 238), new Color(255, 220, 110), lengthScale: 0.72f
            );
            MestarienMestari.PulseCamera(Projectile.Center, Vector2.UnitY, 3.5f, 9f, 6);
            break;
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        SpriteBatch sb = Main.spriteBatch;
        Vector2 pos = Projectile.Center - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;

        if (_hitFlash > 0.01f)
            pos += Main.rand.NextVector2Circular(5f * _hitFlash, 5f * _hitFlash);

        int ownerIndex = (int)Projectile.ai[0];
        if (ownerIndex >= 0 && ownerIndex < Main.maxNPCs && Main.npc[ownerIndex].active)
        {
            EffectDrawing.DrawVoidSlackTether(
                sb: sb,
                startScreen: Main.npc[ownerIndex].Center - Main.screenPosition,
                endScreen: pos,
                time: time,
                opacity: 0.78f,
                darkColor: new Color(10, 2, 16),
                crimsonColor: new Color(155, 45, 225),
                sagPx: 22f
            );
        }

        int maxHits = ResolveMaxHits();
        float dmgRatio = HitsTaken / (float)maxHits;
        float pulse = 0.5f + 0.5f * MathF.Sin(time * (6.4f + dmgRatio * 8f) + Projectile.ai[1] * 2.1f);
        float sphereDiam = 58f + pulse * 4f + _hitFlash * 10f;
        float charge = Math.Clamp(0.24f + dmgRatio * 0.45f + _hitFlash * 0.55f, 0f, 1f);

        Color crustColor  = new(10, 2, 18);
        Color violetColor = Color.Lerp(new Color(162, 48, 238), new Color(255, 110, 210), _hitFlash * 0.65f);
        Color goldCore    = new(255, 212, 85);

        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D shock = EffectDrawing.SoftShockwaveRing;
        Texture2D hex   = EffectDrawing.CursedHexSeal;
        Texture2D star  = EffectDrawing.SoftSharpDiamond;

        sb.Draw(bloom, pos, null, EffectDrawing.Surface(crustColor, 0.90f),
            0f, bloom.Size() * 0.5f, (sphereDiam * 1.42f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, pos, null, EffectDrawing.Emission(violetColor, 0.58f + pulse * 0.18f + _hitFlash * 0.45f),
            0f, bloom.Size() * 0.5f, (sphereDiam * 1.60f) / bloom.Width, SpriteEffects.None, 0f);

        EffectDrawing.DrawSolarPlanetSphere(
            sb: sb,
            worldCenter: Projectile.Center,
            diameterPx: sphereDiam,
            charge: charge,
            seed: Projectile.whoAmI * 4.31f,
            crustColor: crustColor,
            magmaColor: violetColor,
            coreColor: goldCore,
            opacity: 1f
        );

        sb.Draw(shock, pos, null, EffectDrawing.Emission(goldCore, 0.72f + pulse * 0.22f),
            -Projectile.rotation * 1.3f, shock.Size() * 0.5f, (sphereDiam * 1.18f) / shock.Width, SpriteEffects.None, 0f);
        sb.Draw(hex, pos, null, EffectDrawing.Emission(goldCore, 0.92f),
            Projectile.rotation, hex.Size() * 0.5f, (sphereDiam * 1.48f) / hex.Width, SpriteEffects.None, 0f);

        // Индикатор оставшихся хитов (золотые узлы по периметру)
        int left = Math.Max(0, maxHits - HitsTaken);
        float pipRadius = sphereDiam * 0.78f;
        for (int p = 0; p < left; p++)
        {
            float a = -Projectile.rotation * 1.6f + p * (MathHelper.TwoPi / maxHits);
            Vector2 pipPos = pos + a.ToRotationVector2() * pipRadius;
            sb.Draw(star, pipPos, null, EffectDrawing.Emission(goldCore, 0.95f),
                a, star.Size() * 0.5f, new Vector2(14f / star.Width, 8f / star.Height), SpriteEffects.None, 0f);
        }

        return false;
    }
}

/// <summary>
/// 2. Неуязвимые багровые сферы возмездия (Blood Orbs).
/// Попадание игрока запускает контр-разряд (или преломляется в босса при наличии Xaeph's Mirror).
/// </summary>
public sealed class GrandMasterBloodOrb : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.ShadowBeamHostile}";

    private int _retaliationCooldown;
    private int _retaliationCount;

    public override void SetDefaults()
    {
        Projectile.width = 48;
        Projectile.height = 48;
        Projectile.hostile = false;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.hide = true;
        Projectile.timeLeft = 18000;
    }

    public override bool CanHitPlayer(Player target) => false;

    public override void DrawBehind(
        int index,
        System.Collections.Generic.List<int> behindNPCsAndTiles,
        System.Collections.Generic.List<int> behindNPCs,
        System.Collections.Generic.List<int> behindProjectiles,
        System.Collections.Generic.List<int> overPlayers,
        System.Collections.Generic.List<int> overWiresUI)
    {
        behindNPCs.Add(index);
    }

    public override void AI()
    {
        int ownerIndex = (int)Projectile.ai[0];
        if (ownerIndex < 0 || ownerIndex >= Main.maxNPCs || !Main.npc[ownerIndex].active || Main.npc[ownerIndex].ModNPC is not MestarienMestari boss)
        {
            Projectile.Kill();
            return;
        }

        if (_retaliationCooldown > 0)
            _retaliationCooldown--;

        int slot = (int)Projectile.ai[1];
        int total = Math.Max(1, boss.OrbProfile.BloodOrbCount);
        float angle = -boss.OrbitalAngle * 1.15f + slot * (MathHelper.TwoPi / total);

        Projectile.Center = boss.NPC.Center + new Vector2(MathF.Cos(angle) * 285f, MathF.Sin(angle) * 225f);
        Projectile.rotation -= 0.055f;

        if (_retaliationCooldown > 0)
            return;

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (!p.active || !p.friendly || p.hostile || p.damage <= 0 || !p.Hitbox.Intersects(Projectile.Hitbox))
                continue;

            Player ownerPlayer = Main.player[p.owner];
            if (!ownerPlayer.active || ownerPlayer.dead)
                continue;

            _retaliationCooldown = 18;
            _retaliationCount++;
            float hitAngle = (p.Center - Projectile.Center).SafeNormalize(Vector2.UnitX).ToRotation();

            if (p.penetrate > 0)
            {
                p.penetrate--;
                if (p.penetrate == 0)
                    p.Kill();
            }

            bool mirrored = boss.CovenantState.HasXaephsMirror;
            int orbCount = boss.OrbProfile.OrbCount;
            int triggerThreshold = Math.Max(2, 8 - orbCount / 3); // 8 попаданий, -1 за каждые 3 Axiom
            bool triggerEyeBarrage = _retaliationCount >= triggerThreshold;
            if (triggerEyeBarrage)
                _retaliationCount = 0;

            // Агрессивный эффект контакта на каждый удар
            Color contactGlow = mirrored ? new Color(85, 225, 255) : new Color(245, 22, 58);
            Color contactCore = mirrored ? new Color(235, 252, 255) : new Color(255, 232, 236);
            EffectDrawing.SpawnParallaxNeedleWave(Projectile.Center, triggerEyeBarrage ? 24 : 16, 8f, 20f, contactGlow, contactCore, lengthScale: 1.05f);
            MestarienMestari.PulseCamera(Projectile.Center, hitAngle.ToRotationVector2(), triggerEyeBarrage ? 10f : 5.5f, 11f, triggerEyeBarrage ? 14 : 8);

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = triggerEyeBarrage ? -0.25f : 0.15f, Volume = triggerEyeBarrage ? 1.05f : 0.85f }, Projectile.Center);
                for (int d = 0; d < 14; d++)
                {
                    Vector2 vel = Main.rand.NextVector2Unit() * Main.rand.NextFloat(5f, 14f);
                    Dust dust = Dust.NewDustPerfect(Projectile.Center, mirrored ? DustID.Electric : DustID.CrimsonTorch, vel, Alpha: 30, Scale: Main.rand.NextFloat(1.4f, 2.3f));
                    dust.noGravity = true;
                }
            }

            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                // Кластер HD-молний и шоквейв вокруг самой сферы
                GrandMasterTransientVfx.SpawnBloodOrbImpact(Projectile.GetSource_FromThis(), Projectile.Center, hitAngle, mirrored);

                if (mirrored)
                {
                    if (triggerEyeBarrage)
                        GrandMasterTransientVfx.SpawnHeavyBloodLightning(Projectile.GetSource_FromThis(), Projectile.Center, boss.NPC.Center, mirrored: true);
                    else
                        GrandMasterTransientVfx.SpawnLightningBeam(Projectile.GetSource_FromThis(), Projectile.Center, boss.NPC.Center, mirrored: true);

                    float mult = triggerEyeBarrage ? 1.85f : 1.35f;
                    boss.NPC.SimpleStrikeNPC((int)(p.damage * mult), 0, crit: true, noPlayerInteraction: false);
                }
                else
                {
                    // Веер кроваво-красных ArcaneNeedle (ai0: 1f)
                    Vector2 baseDir = (ownerPlayer.Center - Projectile.Center).SafeNormalize(Vector2.UnitY);
                    int fanCount = boss.OrbProfile.BloodOrbRetaliationCount;
                    float spread = fanCount switch
                    {
                        <= 1 => 0f,
                        3    => 0.46f,
                        5    => 0.68f,
                        _    => 0.86f
                    };
                    int needleType = ModContent.ProjectileType<GrandMasterArcaneNeedle>();

                    for (int k = 0; k < fanCount; k++)
                    {
                        float ang = fanCount == 1
                            ? 0f
                            : MathHelper.Lerp(-spread * 0.5f, spread * 0.5f, k / (float)(fanCount - 1));

                        Projectile.NewProjectile(
                            Projectile.GetSource_FromThis(),
                            Projectile.Center,
                            baseDir.RotatedBy(ang) * 14.5f,
                            needleType,
                            Projectile.damage,
                            0f,
                            Main.myPlayer,
                            ai0: 1f // Кроваво-красный режим
                        );
                    }

                    // На пороговом попадании: 6 + 1 за каждые 2 Axiom наводящихся глаз с лазерами и молниями
                    if (triggerEyeBarrage)
                    {
                        int eyeCount = 6 + orbCount / 2;
                        int eyeType = ModContent.ProjectileType<ConclaveWatcherEyeProjectile>();
                        float startAngle = Main.rand.NextFloat(MathHelper.TwoPi);

                        for (int k = 0; k < eyeCount; k++)
                        {
                            float ang = startAngle + k * (MathHelper.TwoPi / eyeCount);
                            Vector2 eyePos = ownerPlayer.Center + ang.ToRotationVector2() * Main.rand.NextFloat(470f, 540f);
                            Vector2 aimDir = (ownerPlayer.Center - eyePos).SafeNormalize(Vector2.UnitY);

                            Projectile.NewProjectile(
                                Projectile.GetSource_FromThis(),
                                eyePos,
                                aimDir,
                                eyeType,
                                Projectile.damage,
                                0f,
                                Main.myPlayer,
                                ai0: ownerPlayer.whoAmI,
                                ai1: 0f,              // Режим 0: наводится на игрока -> фиксируется -> лазер + CrimsonLightning + HD-молнии
                                ai2: k == 0 ? 0f : 1f // Звук и камера только от первого глаза
                            );
                        }
                    }
                }
            }

            if (!mirrored && ownerPlayer.whoAmI == Main.myPlayer)
                ownerPlayer.GetModPlayer<BloodDebtPlayer>().AddStack(ownerPlayer);

            break;
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        SpriteBatch sb = Main.spriteBatch;
        Vector2 pos = Projectile.Center - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;
        bool mirrored = false;

        float hitFlash = _retaliationCooldown / 18f;
        if (hitFlash > 0.01f)
            pos += Main.rand.NextVector2Circular(4.5f * hitFlash, 4.5f * hitFlash);

        int ownerIndex = (int)Projectile.ai[0];
        if (ownerIndex >= 0 && ownerIndex < Main.maxNPCs && Main.npc[ownerIndex].active)
        {
            Vector2 bossScreen = Main.npc[ownerIndex].Center - Main.screenPosition;
            if (Main.npc[ownerIndex].ModNPC is MestarienMestari boss)
                mirrored = boss.CovenantState.HasXaephsMirror;

            Asset<Texture2D> linkAsset = EffectDrawing.Texture(EffectDrawing.ChainLinkSpritePath);
            if (linkAsset.IsLoaded)
            {
                EffectDrawing.DrawChainTether(
                    sb: sb,
                    linkTex: linkAsset.Value,
                    startScreen: bossScreen,
                    endScreen: pos,
                    time: time,
                    sagPx: 16f,
                    scale: 0.72f,
                    crimsonGlowColor: mirrored ? new Color(115, 235, 255) : new Color(195, 18, 48),
                    opacity: 0.85f
                );
            }
            else
            {
                EffectDrawing.DrawVoidSlackTether(sb, bossScreen, pos, time, 0.8f, new Color(10, 2, 6), new Color(195, 18, 48), 16f);
            }
        }

        float pulse = 0.5f + 0.5f * MathF.Sin(time * 5.2f + Projectile.ai[1] * 1.7f);
        float charge = Math.Clamp(0.18f + pulse * 0.14f + hitFlash * 0.75f, 0f, 1f);
        float sphereDiam = MathHelper.Lerp(68f, 84f, hitFlash) + pulse * 4f;

        Color crustColor = mirrored ? new Color(6, 12, 26) : new Color(16, 2, 6);
        Color magmaColor = mirrored ? new Color(48, 190, 255) : new Color(225, 18, 46);
        Color coreColor  = mirrored ? new Color(235, 252, 255) : new Color(255, 210, 218);

        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D ring = EffectDrawing.DemonicRuneRing;

        // 1. Тёмная подложка и корона
        sb.Draw(bloom, pos, null, EffectDrawing.Surface(crustColor, 0.92f),
            0f, bloom.Size() * 0.5f, (sphereDiam * 1.48f) / bloom.Width, SpriteEffects.None, 0f);

        EffectDrawing.DrawSapphireRays(
            sb: sb,
            screenPos: pos,
            diameterPx: sphereDiam * (1.85f + hitFlash * 0.65f),
            rotation: -time * 0.95f + Projectile.whoAmI,
            outerColor: crustColor,
            innerColor: magmaColor,
            coreColor: coreColor,
            intensity: 0.65f + hitFlash * 0.75f,
            rayDensity: 1.15f,
            coreRadius: 0.24f
        );

        // 2. Задняя полусфера фейк-3D молний (за шаром)
        float cageTime = time * (1f + hitFlash * 1.4f);
        EffectDrawing.DrawSphericalLightningCage(
            sb, pos, sphereDiam * 0.56f, cageTime, Projectile.whoAmI * 2.3f,
            frontHalf: false, crustColor, magmaColor, coreColor,
            arcCount: 4, opacity: 0.85f + hitFlash * 0.25f, thicknessPx: 2.5f + hitFlash * 1.4f
        );

        // 3. Фейк-3D кровавая сфера
        EffectDrawing.DrawSolarPlanetSphere(
            sb: sb,
            worldCenter: Projectile.Center,
            diameterPx: sphereDiam,
            charge: charge,
            seed: Projectile.whoAmI * 3.17f,
            crustColor: crustColor,
            magmaColor: magmaColor,
            coreColor: coreColor,
            opacity: 1f
        );

        // 4. Передняя полусфера фейк-3D молний (поверх шара)
        EffectDrawing.DrawSphericalLightningCage(
            sb, pos, sphereDiam * 0.56f, cageTime, Projectile.whoAmI * 2.3f,
            frontHalf: true, crustColor, magmaColor, coreColor,
            arcCount: 4, opacity: 0.92f + hitFlash * 0.25f, thicknessPx: 2.7f + hitFlash * 1.5f
        );

        // 5. Руническое кольцо вокруг сферы
        sb.Draw(ring, pos, null, EffectDrawing.Emission(magmaColor, 0.82f + hitFlash * 0.35f),
            Projectile.rotation, ring.Size() * 0.5f, (sphereDiam * 1.68f) / ring.Width, SpriteEffects.None, 0f);

        return false;
    }
}

/// <summary>
/// Сжимающаяся пентаграмма.
/// ai[2] == 0: большая периодическая (медленнее, шире, вешает Hex + урон).
/// ai[2] == 1: быстрая из серии 8 штук, оставляющей след за игроком.
/// </summary>
public sealed class ClosingHexCircleProjectile : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.ShadowBeamHostile}";

    private bool IsTrail => Projectile.ai[2] > 0.5f;
    private int DurationTicks => IsTrail ? 58 : 135;

    private float GetStartRadius()
    {
        float mult = Projectile.ai[1] > 0f ? Projectile.ai[1] : 1f;
        return (IsTrail ? 145f : 420f) * mult;
    }

    private float GetBlastRadius()
    {
        float mult = Projectile.ai[1] > 0f ? Projectile.ai[1] : 1f;
        return (IsTrail ? 92f : 155f) * mult;
    }

    public override void SetDefaults()
    {
        Projectile.width = 32;
        Projectile.height = 32;
        Projectile.hostile = false;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 135;
    }

    public override void AI()
    {
        if (Projectile.localAI[0] == 0f)
        {
            Projectile.localAI[0] = 1f;
            Projectile.timeLeft = DurationTicks;
        }

        float progress = 1f - Projectile.timeLeft / (float)DurationTicks;
        if (!IsTrail)
        {
            MestarienMestari.RequestScreenPostProcess(
                focusWorldPos: Projectile.Center,
                focusWarp: progress * 0.42f,
                fisheye: 0f,
                edgeDepth: progress * progress * 0.32f,
                desaturate: 0f,
                volumetricFog: 0f,
                blindspot: progress * 0.22f
            );
        }
        if (Projectile.timeLeft == 1)
        {
            float blastRadius = GetBlastRadius();

            if (!Main.dedServ)
                SoundEngine.PlaySound(IsTrail ? SoundID.Item74 : SoundID.Item103, Projectile.Center);

            EffectDrawing.SpawnParallaxNeedleWave(
                Projectile.Center,
                count: IsTrail ? 22 : 44,
                minSpeed: IsTrail ? 8f : 11f,
                maxSpeed: IsTrail ? 18f : 28f,
                glowColor: new Color(168, 48, 240),
                coreColor: new Color(246, 232, 255),
                drag: 0.88f,
                minLife: 24,
                maxLife: 42,
                lengthScale: IsTrail ? 0.95f : 1.38f
            );
            EffectDrawing.SpawnParallaxNeedleWave(
                Projectile.Center,
                count: IsTrail ? 10 : 20,
                minSpeed: IsTrail ? 5f : 7f,
                maxSpeed: IsTrail ? 13f : 19f,
                glowColor: new Color(245, 26, 78),
                coreColor: new Color(255, 220, 130),
                drag: 0.86f,
                minLife: 20,
                maxLife: 34,
                lengthScale: IsTrail ? 0.72f : 1.05f
            );

            if (!Main.dedServ && !IsTrail)
                ScreenPostProcessSystem.RequestSoftScreenFlash(new Color(185, 35, 195), peakAlpha: 0.22f, fadeInTicks: 2, fadeOutTicks: 16, worldCenter: Projectile.Center);

            if (Main.netMode != NetmodeID.MultiplayerClient)
                GrandMasterTransientVfx.SpawnHexDetonation(Projectile.GetSource_FromThis(), Projectile.Center, blastRadius);

            for (int i = 0; i < Main.maxPlayers; i++)
            {
                Player p = Main.player[i];
                if (!p.active || p.dead || Vector2.Distance(p.Center, Projectile.Center) > blastRadius)
                    continue;

                p.AddBuff(ModContent.BuffType<GrandMasterHexDebuff>(), IsTrail ? 210 : 360);
                if (Projectile.damage > 0 && p.whoAmI == Main.myPlayer)
                {
                    p.Hurt(
                        Terraria.DataStructures.PlayerDeathReason.ByProjectile(p.whoAmI, Projectile.whoAmI),
                        Projectile.damage * 2,
                        Math.Sign(p.Center.X - Projectile.Center.X)
                    );
                }
            }
            if (!Main.dedServ)
            {
                int dustCount = IsTrail ? 18 : 38;
                for (int i = 0; i < dustCount; i++)
                {
                    Vector2 dir = Main.rand.NextVector2Unit();
                    float spd = Main.rand.NextFloat(4f, IsTrail ? 12f : 18f);
                    int dustType = i % 3 == 0 ? DustID.CrimsonTorch : DustID.PurpleTorch;
                    Dust d = Dust.NewDustPerfect(
                        Projectile.Center + dir * Main.rand.NextFloat(4f, blastRadius * 0.35f),
                        dustType,
                        dir * spd,
                        Alpha: 60,
                        Scale: Main.rand.NextFloat(1.35f, IsTrail ? 2.1f : 2.7f)
                    );
                    d.noGravity = true;
                }

                ScreenPostProcessSystem.RequestFocusWarp(
                    worldCenter: Projectile.Center,
                    strength: IsTrail ? 0.45f : 0.88f,
                    powerScale: IsTrail ? 0.22f : 0.34f,
                    maxRadius: IsTrail ? 0.24f : 0.42f,
                    chroma: IsTrail ? 0.004f : 0.0075f,
                    rise: 0.85f,
                    fall: 0.075f
                );
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        float progress = Math.Clamp(1f - Projectile.timeLeft / (float)DurationTicks, 0f, 1f);
        float currentRadius = MathHelper.Lerp(GetStartRadius(), GetBlastRadius(), MathF.Pow(progress, 0.82f));
        float blastR = GetBlastRadius();
        Vector2 pos = Projectile.Center - Main.screenPosition;
        Color color = Color.Lerp(new Color(155, 45, 225), new Color(245, 22, 58), progress);


        float rayIntensity = MathF.Pow(progress, 1.35f) * (IsTrail ? 0.58f : 0.90f);
        if (rayIntensity > 0.02f)
        {
            Texture2D bloom = EffectDrawing.SoftBloomCircle;
            float rayDiam = MathHelper.Lerp(blastR * 1.9f, blastR * 3.1f, progress);

            Main.spriteBatch.Draw(
                bloom, pos, null,
                EffectDrawing.Emission(new Color(125, 28, 205), 0.32f * rayIntensity),
                0f, bloom.Size() * 0.5f, (rayDiam * 0.82f) / bloom.Width,
                SpriteEffects.None, 0f
            );

            EffectDrawing.DrawSapphireRays(
                sb: Main.spriteBatch,
                screenPos: pos,
                diameterPx: rayDiam,
                rotation: -progress * 1.45f + Projectile.whoAmI * 0.5f,
                outerColor: new Color(96, 20, 172),
                innerColor: color,
                coreColor: new Color(255, 225, 245),
                intensity: rayIntensity,
                rayDensity: IsTrail ? 0.95f : 1.25f,
                coreRadius: 0.18f
            );
        }
        Texture2D shock = EffectDrawing.SoftShockwaveRing;
        Main.spriteBatch.Draw(
            shock, pos, null,
            EffectDrawing.Emission(color, 0.28f + 0.55f * progress),
            0f, shock.Size() * 0.5f, (blastR * 2f) / shock.Width,
            SpriteEffects.None, 0f
        );

        EffectDrawing.DrawDemonicHexSeal(
            sb: Main.spriteBatch,
            screenCenter: pos,
            radiusPx: currentRadius,
            rotation: progress * (IsTrail ? 4.2f : 2.8f),
            intensity: 0.72f + progress * 0.28f,
            primaryColor: color,
            accentColor: new Color(255, 205, 70),
            blackOuterRing: false,
            includePentagram: false,
            transformMatrix: Main.GameViewMatrix.TransformationMatrix
        );

        Texture2D ring = EffectDrawing.DemonicRuneRing;
        float scale = (currentRadius * 2f) / ring.Width;
        Main.spriteBatch.Draw(ring, pos, null, EffectDrawing.Emission(color, 0.75f + progress * 0.45f), -progress * 2.4f, ring.Size() * 0.5f, scale, SpriteEffects.None, 0f);
        return false;
    }
}

/// <summary>
/// Нестабильная чёрная дыра: крупный аккреционный диск, локальный space warp и взрывной распад на веер ускоряющихся игл.
/// </summary>
public sealed class PhasingDuplicatingSphere : ModProjectile
{
    private const int OrbitTotalLife = 360; // 6 секунд
    
    private bool IsPlayerOrbitMode => Projectile.ai[1] > 0.5f;
    private int OrbitTargetIndex => (int)Projectile.ai[1] - 1;
    private int OrbitSlot => (int)Projectile.ai[2];
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.ShadowBeamHostile}";

    private const int TotalLife = 108;
    private int OrbCount => (int)Math.Clamp(Projectile.ai[0], 0f, 12f);

    public const int CornerVolleyTotalLife = 480; // 8 секунд
    public const int BallisticTotalLife = 600;    // 10 секунд

    private bool IsCornerVolleyMode => Projectile.ai[1] < -0.5f && Projectile.ai[1] > -900f;
    private bool IsBottomBallisticMode => Projectile.ai[1] <= -900f;
    private int AnchoredTargetIndex => IsBottomBallisticMode
        ? (int)(-Projectile.ai[1] - 1001f)
        : (int)(-Projectile.ai[1] - 1f);
    private int AnchoredSlot => (int)Projectile.ai[2];
    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1600;
    }

    public static Vector2 GetCornerOffset(int cornerSlot) => cornerSlot switch
    {
        0 => new Vector2(-780f, -410f), // Top-Left
        1 => new Vector2(780f, -410f),  // Top-Right
        2 => new Vector2(-780f, 410f),  // Bottom-Left
        _ => new Vector2(780f, 410f)    // Bottom-Right
    };

    public static Vector2 GetBottomOffset(int slot) => slot switch
    {
        0 => new Vector2(-560f, 425f),  // Bottom-Left
        1 => new Vector2(0f, 435f),     // Bottom-Center
        _ => new Vector2(560f, 425f)    // Bottom-Right
    };

    public static void SpawnCornerVolley(Terraria.DataStructures.IEntitySource source, Vector2 pos, int targetWhoAmI, int cornerSlot, int orbCount, int damage)
    {
        Projectile.NewProjectile(source, pos, Vector2.Zero, ModContent.ProjectileType<PhasingDuplicatingSphere>(),
            damage, 0f, Main.myPlayer, ai0: orbCount, ai1: -(targetWhoAmI + 1), ai2: cornerSlot);
    }

    public static void SpawnBottomBallistic(Terraria.DataStructures.IEntitySource source, Vector2 pos, int targetWhoAmI, int bottomSlot, int orbCount, int damage)
    {
        Projectile.NewProjectile(source, pos, Vector2.Zero, ModContent.ProjectileType<PhasingDuplicatingSphere>(),
            damage, 0f, Main.myPlayer, ai0: orbCount, ai1: -(targetWhoAmI + 1001), ai2: bottomSlot);
    }

    public override void SetDefaults()
    {
        Projectile.width = 36;
        Projectile.height = 36;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = TotalLife;
    }

    public override void AI()
    {
        if (IsPlayerOrbitMode)
        {
            RunPlayerOrbitAI();
            return;
        }
        if (IsCornerVolleyMode)
        {
            RunCornerVolleyAI();
            return;
        }
        if (IsBottomBallisticMode)
        {
            RunBottomBallisticAI();
            return;
        }
        float swellT = Math.Clamp((72f - Projectile.timeLeft) / 60f, 0f, 1f);
        Projectile.rotation += 0.26f + swellT * 0.30f;
        

        // Растущее искажение пространства под чёрной дырой по мере приближения взрыва
        if (!Main.dedServ)
        {
            float warpCurve = swellT * swellT;
            ScreenPostProcessSystem.RequestFocusWarp(
                worldCenter: Projectile.Center,
                strength: 0.42f + warpCurve * 0.98f,
                powerScale: MathHelper.Lerp(0.20f, 0.52f, warpCurve),
                maxRadius: MathHelper.Lerp(0.20f, 0.48f, warpCurve),
                chroma: MathHelper.Lerp(0.003f, 0.0095f, warpCurve),
                rise: 0.38f,
                fall: 0.09f
            );
        }
        // Локальное мягкое притяжение только в последнюю секунду перед взрывом
        if (swellT > 0f && Projectile.timeLeft > 12)
        {
            float pullRadius = 205f + OrbCount * 5f;
            float maxPull = MathHelper.Lerp(0.30f, 0.46f, OrbCount / 12f) * swellT;

            for (int i = 0; i < Main.maxPlayers; i++)
            {
                Player p = Main.player[i];
                if (!p.active || p.dead)
                    continue;

                Vector2 toCenter = Projectile.Center - p.Center;
                float dist = toCenter.Length();
                if (dist > 28f && dist < pullRadius)
                {
                    float falloff = 1f - dist / pullRadius;
                    p.velocity += (toCenter / dist) * (maxPull * falloff);
                }
            }

            // Тонкие втягивающиеся пылинки для читаемости радиуса притяжения
            if (!Main.dedServ && Main.rand.NextBool(2))
            {
                Vector2 offset = Main.rand.NextVector2CircularEdge(pullRadius, pullRadius) * Main.rand.NextFloat(0.65f, 1f);
                Vector2 vel = (-offset).SafeNormalize(Vector2.Zero) * Main.rand.NextFloat(4.5f, 8.5f);
                Dust d = Dust.NewDustPerfect(Projectile.Center + offset, DustID.PurpleTorch, vel, Alpha: 90, Scale: 1.05f);
                d.noGravity = true;
            }
        }

        if (Projectile.timeLeft <= 38 && Projectile.timeLeft > 12)
        {
            Projectile.velocity *= 0.88f;
        }
        else if (Projectile.timeLeft == 12)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                Vector2 baseDir = Projectile.velocity.SafeNormalize(Vector2.UnitY);
                int needleCount = 5 + OrbCount / 4;
                for (int i = 0; i < needleCount; i++)
                {
                    float spread = MathHelper.Lerp(-0.82f, 0.82f, i / (float)(needleCount - 1));
                    Projectile.NewProjectile(
                        Projectile.GetSource_FromThis(),
                        Projectile.Center,
                        baseDir.RotatedBy(spread) * 11.2f,
                        ModContent.ProjectileType<GrandMasterArcaneNeedle>(),
                        Projectile.damage,
                        0f,
                        Main.myPlayer
                    );
                }

                GrandMasterTransientVfx.SpawnBlackHoleBurst(Projectile.GetSource_FromThis(), Projectile.Center, scale: 1.50f + OrbCount * 0.03f);
            }

            // Двойная волна игл + лазеры схлопывания + искры
            EffectDrawing.SpawnParallaxNeedleWave(Projectile.Center, 22, 8f, 19f, new Color(115, 235, 255), new Color(255, 252, 250), lengthScale: 1.05f);
            EffectDrawing.SpawnParallaxNeedleWave(Projectile.Center, 14, 5f, 13f, new Color(175, 58, 255), new Color(245, 22, 58), lengthScale: 0.85f);
            EffectDrawing.SpawnHoleCollapseLasers(Projectile.Center, 10 + OrbCount / 4, 150f, 360f, minLife: 20, maxLife: 32);
            MestarienMestari.PulseCamera(Projectile.Center, Vector2.UnitY, 7.5f, 11f, 13);

            if (!Main.dedServ)
            {
                ScreenPostProcessSystem.RequestFocusWarp(Projectile.Center, strength: 1.35f, powerScale: 0.55f, maxRadius: 0.52f, chroma: 0.011f, rise: 0.85f, fall: 0.07f);
                ScreenPostProcessSystem.TriggerFisheye(Projectile.Center, strength: -0.28f, radius: 0.62f, decay: 0.11f);
                SoundEngine.PlaySound(SoundID.Item105 with { Pitch = -0.35f, Volume = 0.88f }, Projectile.Center);

                for (int i = 0; i < 24; i++)
                {
                    Vector2 dir = Main.rand.NextVector2Unit();
                    Dust d = Dust.NewDustPerfect(
                        Projectile.Center + dir * Main.rand.NextFloat(6f, 24f),
                        i % 2 == 0 ? DustID.PurpleTorch : DustID.Electric,
                        dir * Main.rand.NextFloat(5f, 14f),
                        Alpha: 40,
                        Scale: Main.rand.NextFloat(1.3f, 2.2f)
                    );
                    d.noGravity = true;
                }
            }

            Projectile.Kill();
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        SpriteBatch sb = Main.spriteBatch;
        Vector2 screenPos = Projectile.Center - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;
        float total = IsCornerVolleyMode ? CornerVolleyTotalLife
            : (IsBottomBallisticMode ? BallisticTotalLife
            : (IsPlayerOrbitMode ? OrbitTotalLife : TotalLife));
        float lifeT = 1f - Projectile.timeLeft / total;
        float spawnEase = MathHelper.SmoothStep(0f, 1f, Math.Clamp(lifeT / 0.12f, 0f, 1f))
            * MathHelper.SmoothStep(0f, 1f, Math.Clamp(Projectile.timeLeft / 18f, 0f, 1f));
        float chargeT = IsCornerVolleyMode
            ? Math.Clamp((((CornerVolleyTotalLife - Projectile.timeLeft) % 44) - 28) / 16f, 0f, 1f)
            : (IsPlayerOrbitMode
                ? Math.Clamp((((OrbitTotalLife - Projectile.timeLeft) % 90) - 68) / 22f, 0f, 1f)
                : (Projectile.timeLeft <= 38 ? 1f - Projectile.timeLeft / 38f : 0f));
        float pulse = 1f + MathF.Sin(time * (14f + chargeT * 28f)) * (0.04f + chargeT * 0.08f);
        float swellT = (IsPlayerOrbitMode || IsCornerVolleyMode || IsBottomBallisticMode)
            ? 0f
            : Math.Clamp((72f - Projectile.timeLeft) / 60f, 0f, 1f);
        float swellMult = MathHelper.Lerp(1f, 1.72f, swellT * swellT);
        float baseDiam = (132f + OrbCount * 3f) * spawnEase * pulse * swellMult;

        Color pitchBlack = new(4, 0, 8);
        Color violet = new(155, 45, 225);
        Color cyan = new(115, 235, 255);
        Color crimson = new(245, 22, 58);
        Color white = new(255, 252, 250);

        // 1. Быстрый шейдерный вихрь аккреции
        EffectDrawing.DrawAccretionVortex(
            worldCenter: Projectile.Center,
            diameterPx: baseDiam * 1.52f,
            intensity: 1.10f + chargeT * 0.45f,
            suctionSpeed: 5.8f + chargeT * 3.8f,
            darkColor: pitchBlack,
            primaryColor: Color.Lerp(violet, crimson, chargeT),
            coreColor: cyan
        );

        // 2. Быстро втягивающиеся спиральные рукава
        EffectDrawing.DrawVortexSuctionArms(
            sb: sb,
            centerScreen: screenPos,
            time: time * (3.6f + chargeT * 2.4f) + Projectile.whoAmI,
            armCount: 5,
            outerRadiusPx: baseDiam * 0.78f,
            innerRadiusPx: baseDiam * 0.16f,
            twistRadians: 2.8f,
            maxThicknessPx: 6.2f,
            darkColor: pitchBlack,
            glowColor: violet,
            coreColor: cyan,
            opacity: 0.90f * spawnEase
        );

        // 3. Активно вращающийся двойной аккреционный диск
        Texture2D swirl = EffectDrawing.SoftVortexSwirl;
        Texture2D ring = EffectDrawing.SoftShockwaveRing;
        float fastDiskRot = Projectile.rotation * 1.35f;
        sb.Draw(swirl, screenPos, null, EffectDrawing.Emission(violet, 0.88f), fastDiskRot, swirl.Size() * 0.5f, new Vector2((baseDiam * 1.62f) / swirl.Width, (baseDiam * 0.52f) / swirl.Height), SpriteEffects.None, 0f);
        sb.Draw(ring, screenPos, null, EffectDrawing.Emission(cyan, 0.92f), -fastDiskRot * 0.85f, ring.Size() * 0.5f, new Vector2((baseDiam * 1.48f) / ring.Width, (baseDiam * 0.44f) / ring.Height), SpriteEffects.None, 0f);

        // 4. Фотонный обод и абсолютно чёрный горизонт событий
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        float coreDiam = baseDiam * (0.52f - chargeT * 0.10f);
        sb.Draw(ring, screenPos, null, EffectDrawing.Emission(Color.Lerp(cyan, white, chargeT), 0.95f), Projectile.rotation, ring.Size() * 0.5f, (coreDiam * 1.20f) / ring.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, screenPos, null, EffectDrawing.Surface(pitchBlack, 1.0f), 0f, bloom.Size() * 0.5f, coreDiam / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, screenPos, null, EffectDrawing.Surface(pitchBlack, 1.0f), 0f, bloom.Size() * 0.5f, (coreDiam * 0.72f) / bloom.Width, SpriteEffects.None, 0f);

        return false;
    }
    private void RunPlayerOrbitAI()
    {
        if (Projectile.localAI[0] == 0f)
        {
            Projectile.localAI[0] = 1f;
            Projectile.timeLeft = OrbitTotalLife;
        }

        int targetIdx = OrbitTargetIndex;
        if (targetIdx < 0 || targetIdx >= Main.maxPlayers || !Main.player[targetIdx].active || Main.player[targetIdx].dead)
        {
            Projectile.Kill();
            return;
        }

        Player target = Main.player[targetIdx];
        int age = OrbitTotalLife - Projectile.timeLeft;
        float orbitRadius = MathHelper.Lerp(660f, 515f, Math.Clamp(age / 32f, 0f, 1f));
        float angle = age * 0.036f + OrbitSlot * (MathHelper.TwoPi / 5f);
        Vector2 desiredPos = target.Center + angle.ToRotationVector2() * orbitRadius;

        Projectile.Center = Vector2.Lerp(Projectile.Center, desiredPos, age < 25 ? 0.14f : 0.24f);
        Projectile.velocity = Vector2.Zero;
        Projectile.rotation += 0.34f;

        // Лёгкий локальный warp перед выстрелом (интервал 90 тиков = 1.5 сек)
        int shotCycle = age % 90;
        bool aboutToFire = age >= 60 && shotCycle >= 68;

        if (!Main.dedServ && aboutToFire)
        {
            float charge = (shotCycle - 68) / 22f;
            ScreenPostProcessSystem.RequestFocusWarp(
                worldCenter: Projectile.Center,
                strength: 0.32f + charge * 0.48f,
                powerScale: 0.22f,
                maxRadius: 0.24f,
                chroma: 0.004f,
                rise: 0.45f,
                fall: 0.12f
            );
        }

        // Выстрел ArcaneNeedle каждые 1.5 секунды (90, 180, 270 и финальный на 355 тике)
        if ((age >= 90 && age <= 270 && age % 90 == 0) || age == OrbitTotalLife - 5)
        {
            Vector2 aimDir = (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitY);

            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                GrandMasterTransientVfx.SpawnArcaneCastBurst(
                    Projectile.GetSource_FromThis(),
                    Projectile.Center,
                    aimDir.ToRotation(),
                    scale: 0.78f,
                    word: GrandMasterTransientVfx.GrandMasterCastWord.Void
                );

                Projectile.NewProjectile(
                    Projectile.GetSource_FromThis(),
                    Projectile.Center,
                    aimDir * 12.2f,
                    ModContent.ProjectileType<GrandMasterArcaneNeedle>(),
                    Projectile.damage,
                    0f,
                    Main.myPlayer
                );
            }

            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item105 with { Pitch = 0.25f, Volume = 0.65f }, Projectile.Center);
        }

        // Чистое схлопывание по истечении 6 секунд
        if (Projectile.timeLeft == 1)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient)
                GrandMasterTransientVfx.SpawnBlackHoleBurst(Projectile.GetSource_FromThis(), Projectile.Center, scale: 0.85f);

            EffectDrawing.SpawnParallaxNeedleWave(Projectile.Center, 12, 6f, 14f, new Color(115, 235, 255), new Color(255, 252, 250), lengthScale: 0.78f);
        }
    }
    private void RunCornerVolleyAI()
    {
        if (Projectile.localAI[0] == 0f)
        {
            Projectile.localAI[0] = 1f;
            Projectile.timeLeft = CornerVolleyTotalLife;
        }

        int targetIdx = AnchoredTargetIndex;
        if (targetIdx < 0 || targetIdx >= Main.maxPlayers || !Main.player[targetIdx].active || Main.player[targetIdx].dead)
        {
            Projectile.Kill();
            return;
        }

        Player target = Main.player[targetIdx];
        int age = CornerVolleyTotalLife - Projectile.timeLeft;
        Vector2 desiredPos = target.Center + GetCornerOffset(AnchoredSlot);
        Projectile.Center = Vector2.Lerp(Projectile.Center, desiredPos, age < 20 ? 0.24f : 0.34f);
        Projectile.velocity = Vector2.Zero;
        Projectile.rotation += 0.36f;

        const int fireInterval = 44; // Было 20 — теперь честный ритм с паузой между залпами
        int fireStart = 40 + AnchoredSlot * 11;

        if (age >= fireStart && age <= CornerVolleyTotalLife - 24 && (age - fireStart) % fireInterval == 0)
        {
            Vector2 predictedPos = target.Center + Vector2.Clamp(target.velocity * 14f, new Vector2(-160f), new Vector2(160f));
            Vector2 toPlayer = (predictedPos - Projectile.Center).SafeNormalize(Vector2.UnitY);
            float baseAngle = toPlayer.ToRotation() + Main.rand.NextFloat(-0.24f, 0.24f);
            int fanCount = 4 + OrbCount; // Уменьшено на 2 (было 8 + OrbCount)
            const float totalSpread = 1.62f;
            float speed = 4.2f + OrbCount * 0.06f; // Было 6.0f + OrbCount * 0.08f

            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                int needleType = ModContent.ProjectileType<GrandMasterArcaneNeedle>();
                GrandMasterTransientVfx.SpawnArcaneCastBurst(
                    Projectile.GetSource_FromThis(),
                    Projectile.Center,
                    baseAngle,
                    scale: 0.96f,
                    word: GrandMasterTransientVfx.GrandMasterCastWord.Void
                );

                for (int i = 0; i < fanCount; i++)
                {
                    float t = fanCount == 1 ? 0.5f : i / (float)(fanCount - 1);
                    float ang = baseAngle + MathHelper.Lerp(-totalSpread * 0.5f, totalSpread * 0.5f, t);
                    Projectile.NewProjectile(
                        Projectile.GetSource_FromThis(),
                        Projectile.Center,
                        ang.ToRotationVector2() * speed,
                        needleType,
                        Projectile.damage,
                        0f,
                        Main.myPlayer,
                        ai0: 3f // Медленный веер угловых чёрных дыр
                    );
                }
            }

            // Партиклы и эффекты выброса веера из чёрной дыры
            EffectDrawing.SpawnParallaxNeedleWave(
                epicenterWorld: Projectile.Center,
                count: 14,
                minSpeed: 9f,
                maxSpeed: 24f,
                glowColor: new Color(115, 235, 255),
                coreColor: new Color(255, 252, 250),
                drag: 0.89f,
                minLife: 14,
                maxLife: 24,
                lengthScale: 1.05f,
                coneAngle: baseAngle,
                coneSpread: totalSpread * 0.95f
            );
            EffectDrawing.SpawnParallaxNeedleWave(
                epicenterWorld: Projectile.Center,
                count: 8,
                minSpeed: 5f,
                maxSpeed: 14f,
                glowColor: new Color(172, 52, 245),
                coreColor: new Color(245, 22, 58),
                drag: 0.88f,
                minLife: 12,
                maxLife: 20,
                lengthScale: 0.82f
            );

            if (!Main.dedServ)
            {
                ScreenPostProcessSystem.RequestFocusWarp(
                    worldCenter: Projectile.Center,
                    strength: 0.68f,
                    powerScale: 0.30f,
                    maxRadius: 0.32f,
                    chroma: 0.007f,
                    rise: 0.85f,
                    fall: 0.14f
                );
                SoundEngine.PlaySound(SoundID.Item105 with { Pitch = 0.18f, Volume = 0.62f }, Projectile.Center);

                for (int d = 0; d < 14; d++)
                {
                    Vector2 dir = baseAngle.ToRotationVector2().RotatedByRandom(totalSpread * 0.65f);
                    Dust dust = Dust.NewDustPerfect(
                        Projectile.Center + dir * Main.rand.NextFloat(8f, 26f),
                        d % 2 == 0 ? DustID.PurpleTorch : DustID.Electric,
                        dir * Main.rand.NextFloat(6f, 16f),
                        Alpha: 30,
                        Scale: Main.rand.NextFloat(1.35f, 2.25f)
                    );
                    dust.noGravity = true;
                }
            }
        }

        if (Projectile.timeLeft == 1)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient)
                GrandMasterTransientVfx.SpawnBlackHoleBurst(Projectile.GetSource_FromThis(), Projectile.Center, scale: 0.90f);
            EffectDrawing.SpawnParallaxNeedleWave(Projectile.Center, 14, 6f, 15f, new Color(115, 235, 255), new Color(255, 252, 250), lengthScale: 0.85f);
        }
    }

    private void RunBottomBallisticAI()
    {
        if (Projectile.localAI[0] == 0f)
        {
            Projectile.localAI[0] = 1f;
            Projectile.timeLeft = BallisticTotalLife;
        }

        int targetIdx = AnchoredTargetIndex;
        if (targetIdx < 0 || targetIdx >= Main.maxPlayers || !Main.player[targetIdx].active || Main.player[targetIdx].dead)
        {
            Projectile.Kill();
            return;
        }

        Player target = Main.player[targetIdx];
        int age = BallisticTotalLife - Projectile.timeLeft;
        Vector2 desiredPos = target.Center + GetBottomOffset(AnchoredSlot);
        Projectile.Center = Vector2.Lerp(Projectile.Center, desiredPos, age < 20 ? 0.24f : 0.34f);
        Projectile.velocity = Vector2.Zero;
        Projectile.rotation += 0.44f;

        int interval = Math.Max(4, 8 - OrbCount / 3);
        if (age >= 32 && age <= BallisticTotalLife - 35 && (age + AnchoredSlot * 2) % interval == 0)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                int needleType = ModContent.ProjectileType<GrandMasterArcaneNeedle>();
                int burst = (OrbCount >= 6 && Main.rand.NextBool(3)) ? 2 : 1;

                for (int b = 0; b < burst; b++)
                {
                    // Слегка смещаем горизонтальный разброс в сторону игрока, чтобы нельзя было отсидеться сбоку
                    float biasX = MathHelper.Clamp((target.Center.X - Projectile.Center.X) * 0.009f, -4.5f, 4.5f);
                    float vx = biasX + Main.rand.NextFloat(-7.8f, 7.8f);
                    float vy = Main.rand.NextFloat(-22.5f, -14.8f);
                    float gravity = Main.rand.NextFloat(0.22f, 0.30f);

                    Projectile.NewProjectile(
                        Projectile.GetSource_FromThis(),
                        Projectile.Center + new Vector2(Main.rand.NextFloat(-18f, 18f), -10f),
                        new Vector2(vx, vy),
                        needleType,
                        Projectile.damage,
                        0f,
                        Main.myPlayer,
                        ai0: 2f,      // Режим баллистического дождя
                        ai1: 0f,
                        ai2: gravity  // Индивидуальная гравитация для разнообразия дуг
                    );
                }
            }

            if (!Main.dedServ && AnchoredSlot == 1 && age % (interval * 2) == 0)
                SoundEngine.PlaySound(SoundID.Item105 with { Pitch = 0.45f, Volume = 0.42f }, Projectile.Center);
        }

        if (Projectile.timeLeft == 1)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient)
                GrandMasterTransientVfx.SpawnBlackHoleBurst(Projectile.GetSource_FromThis(), Projectile.Center, scale: 0.95f);
            EffectDrawing.SpawnParallaxNeedleWave(Projectile.Center, 16, 7f, 16f, new Color(255, 205, 70), Color.White, lengthScale: 0.90f);
        }
    }
}

/// <summary>
/// 5. Призматический узел преломления (открывается при 2+ Axiom Orbs).
/// </summary>
public sealed class RefractedPrismNode : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.ShadowBeamHostile}";

    public override void SetDefaults()
    {
        Projectile.width = 28;
        Projectile.height = 28;
        Projectile.hostile = false;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 90;
    }

    public override void AI()
    {
        Projectile.rotation += 0.08f;

        if (Projectile.timeLeft == 20)
        {
            int targetIdx = (int)Projectile.ai[0];
            Player target = targetIdx >= 0 && targetIdx < Main.maxPlayers ? Main.player[targetIdx] : Main.player[0];

            if (Main.netMode != NetmodeID.MultiplayerClient && target.active)
            {
                Vector2 dir = (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitY);
                for (int i = -1; i <= 1; i += 2)
                    Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center, dir.RotatedBy(i * 0.14f) * 14f, ModContent.ProjectileType<GrandMasterArcaneNeedle>(), Projectile.damage, 0f, Main.myPlayer);
            }

            EffectDrawing.SpawnParallaxNeedleWave(Projectile.Center, 8, 6f, 12f, new Color(115, 235, 255), new Color(255, 252, 250));
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Vector2 pos = Projectile.Center - Main.screenPosition;
        Texture2D diamond = EffectDrawing.SoftSharpDiamond;

        if (Projectile.timeLeft <= 20)
        {
            float fade = Projectile.timeLeft / 20f;
            EffectDrawing.DrawSapphireRays(Main.spriteBatch, pos, 140f, Projectile.rotation, new Color(115, 235, 255), new Color(245, 22, 58), new Color(255, 252, 250), fade * 1.2f);
        }

        Main.spriteBatch.Draw(diamond, pos, null, EffectDrawing.Emission(new Color(115, 235, 255), 1.15f), Projectile.rotation, diamond.Size() * 0.5f, 0.65f, SpriteEffects.None, 0f);
        return false;
    }
}

/// <summary>
/// 6. Столбы алхимического растворения (открываются при 4+ Axiom Orbs или Lucifash's Carnage).
/// Позиция Projectile.Center — основание столба; луч тянется вверх на 960px.
/// </summary>
public sealed class AlchemicalDelugePillar : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.ShadowBeamHostile}";

    private const float PillarHeight = 960f;

    public override void SetDefaults()
    {
        Projectile.width = 48;
        Projectile.height = 48;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 240;
    }

    public override bool CanHitPlayer(Player target) => Projectile.timeLeft < 195;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Rectangle beamRect = new((int)(Projectile.Center.X - 24f), (int)(Projectile.Center.Y - PillarHeight), 48, (int)PillarHeight);
        return beamRect.Intersects(targetHitbox);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        float intensity = Projectile.timeLeft > 195 ? 0.28f : 1.05f;
        EffectDrawing.DrawGodRayPillar(
            worldBasePos: Projectile.Center,
            heightPx: PillarHeight,
            baseWidthPx: 54f,
            directionAngle: -MathHelper.PiOver2,
            spreadAngle: 0.08f,
            rayDensity: 12f,
            darkColor: new Color(12, 2, 5),
            primaryColor: new Color(195, 18, 48),
            coreColor: new Color(255, 200, 210),
            intensity: intensity
        );
        return false;
    }
}

/// <summary>
/// 7. Кровавые хлысты (Blood Tentacle Lash) на базе шейдерной ленты EffectDrawing.DrawCurvedRibbonMesh.
/// </summary>
public sealed class BloodTentacleWhipProjectile : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.ShadowBeamHostile}";

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 55;
    }

    public override bool ShouldUpdatePosition() => false;

    private float GetReachProgress() => Projectile.timeLeft > 35
        ? 0.14f
        : MathF.Sin((1f - Projectile.timeLeft / 35f) * MathF.PI);

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (Projectile.timeLeft > 35)
            return false;

        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        Vector2 tip = Projectile.Center + dir * (520f * GetReachProgress());
        float collisionPoint = 0f;
        return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), Projectile.Center, tip, 22f, ref collisionPoint);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        const int pointCount = 12;
        Span<Vector2> curve = stackalloc Vector2[pointCount];

        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        Vector2 normal = new(-dir.Y, dir.X);
        float reach = 520f * GetReachProgress();
        float time = Main.GlobalTimeWrappedHourly * 14f + Projectile.ai[0];
        bool telegraph = Projectile.timeLeft > 35;

        for (int i = 0; i < pointCount; i++)
        {
            float u = i / (float)(pointCount - 1);
            float wave = MathF.Sin(u * 9f - time) * (telegraph ? 6f : 26f) * MathF.Sin(u * MathHelper.Pi);
            curve[i] = Projectile.Center + dir * (reach * u) + normal * wave;
        }

        EffectDrawing.DrawCurvedRibbonMesh(
            worldPoints: curve,
            maxWidthPx: telegraph ? 10f : 28f,
            darkColor: new Color(10, 2, 6),
            primaryColor: new Color(195, 18, 48),
            coreColor: new Color(255, 195, 205),
            scrollSpeed: 3.2f,
            turbulence: 0.9f,
            opacity: telegraph ? 0.45f : 0.96f
        );

        return false;
    }
}

/// 8. Узел ультимативной атаки SAUVAN YDIN (алхимическое Ядро Жезла в стиле Noita):
/// цепочка молний -> крест разломов SeraphicRiftSlash -> быстрый каскад из 10 колец ArcaneNeedle со смещением.
/// </summary>
public sealed class SauvanYdinTriggerNode : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.ShadowBeamHostile}";

    private const int TotalLife = 284;
    private const int VolleyRings = 10;
    private const int VolleyInterval = 16; // +8 тиков задержки между выпусками колец
    private const int VolleyStartTimeLeft = 169; // Старт залпа ровно на 115-м тике, как и раньше

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1600;
    }

    public override void SetDefaults()
    {
        Projectile.width = 48;
        Projectile.height = 48;
        Projectile.hostile = false;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = TotalLife;
    }

    public override void AI()
    {
        Projectile.velocity *= 0.95f;
        Projectile.rotation += 0.065f;

        int elapsed = TotalLife - Projectile.timeLeft;

        if (elapsed == 1 && !Main.dedServ)
        {
            ScreenPostProcessSystem.TriggerPixelSort(
                worldCenter: Projectile.Center,
                strength: 0.62f,
                angle: 0f,
                threshold: 0.18f,
                streakLength: 0.13f,
                decay: 0.18f
            );
        }

        if (elapsed == 70)
            MestarienMestari.PulseCamera(Projectile.Center, Vector2.UnitY, 12f, 12f, 18);

        if (elapsed == 115)
            MestarienMestari.PulseCamera(Projectile.Center, Vector2.UnitX, 14f, 12f, 20);

        // 10 быстрых колец ArcaneNeedle подряд с небольшим спиральным смещением
        int ticksIntoVolley = VolleyStartTimeLeft - Projectile.timeLeft;
        if (ticksIntoVolley >= 0 && ticksIntoVolley < VolleyRings * VolleyInterval && ticksIntoVolley % VolleyInterval == 0)
        {
            int ringIdx = ticksIntoVolley / VolleyInterval;
            bool recursiveCascade = Projectile.ai[0] > 0.5f;
            bool hereticBonus = Projectile.ai[1] > 0.5f;

            int needlesPerRing = (recursiveCascade ? 14 : 11) + (hereticBonus ? 2 : 0);
            float angleShift = ringIdx * 0.13f;
            float speed = (recursiveCascade ? 11.8f : 10.2f) + ringIdx * 0.25f;

            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                int needleType = ModContent.ProjectileType<GrandMasterArcaneNeedle>();
                for (int i = 0; i < needlesPerRing; i++)
                {
                    float angle = angleShift + i * (MathHelper.TwoPi / needlesPerRing);
                    Vector2 dir = angle.ToRotationVector2();
                    Projectile.NewProjectile(
                        Projectile.GetSource_FromThis(),
                        Projectile.Center + dir * 28f,
                        dir * speed,
                        needleType,
                        Projectile.damage,
                        0f,
                        Main.myPlayer
                    );
                }
            }

            if (ringIdx % 2 == 0)
                EffectDrawing.SpawnParallaxNeedleWave(Projectile.Center, 12, 8f, 17f, new Color(255, 205, 70), new Color(255, 252, 250), lengthScale: 0.95f);

            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item105 with { Pitch = -0.15f + ringIdx * 0.06f, Volume = 0.72f }, Projectile.Center);
        }

        Lighting.AddLight(Projectile.Center, new Vector3(1.25f, 0.88f, 0.28f));
    }

    public override bool PreDraw(ref Color lightColor)
    {
        SpriteBatch sb = Main.spriteBatch;
        Vector2 screenCenter = Projectile.Center - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;

        int elapsed = TotalLife - Projectile.timeLeft;
        float appear = Math.Clamp(elapsed / 20f, 0f, 1f);
        float disappear = Math.Clamp(Projectile.timeLeft / 22f, 0f, 1f);
        float alpha = appear * disappear;
        float chargeT = Math.Clamp(elapsed / (float)(TotalLife - VolleyStartTimeLeft), 0f, 1f);

        Color obsidian = new(14, 4, 10);
        Color crimson = new(235, 28, 62);
        Color alchemyGold = new(255, 202, 68);
        Color coreWhite = new(255, 252, 235);

        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D runeRing = EffectDrawing.DemonicRuneRing;
        Texture2D shock = EffectDrawing.SoftShockwaveRing;

        // 1. Фаза радиальных молний (timeLeft 125..90)
        if (elapsed >= 70 && elapsed < 105)
        {
            float boltAlpha = 1f - (elapsed - 70) / 35f;
            for (int i = 0; i < 8; i++)
            {
                float angle = i * MathHelper.PiOver4 + Projectile.rotation * 0.5f;
                Vector2 endScreen = screenCenter + angle.ToRotationVector2() * 380f;
                EffectDrawing.DrawUltraHDLightningCluster(sb, screenCenter, endScreen, time, boltAlpha, obsidian, alchemyGold, coreWhite, sagPx: 0f);
            }
        }

        // 2. Фаза сдвоенного разреза арены (timeLeft 85..45)
        if (elapsed >= 110 && elapsed < 150)
        {
            float riftProgress = (elapsed - 110) / 40f;
            EffectDrawing.DrawSeraphicRiftSlash(screenCenter, 0f, riftProgress, 1280f, 110f, obsidian, alchemyGold, crimson, coreWhite, 1.3f);
            EffectDrawing.DrawSeraphicRiftSlash(screenCenter, MathHelper.PiOver2, riftProgress, 1280f, 110f, obsidian, alchemyGold, crimson, coreWhite, 1.3f);
        }

        // 3. Алхимическое Ядро Жезла (Sauvan Ydin) в стиле Noita
        float coreDiam = MathHelper.Lerp(54f, 82f, chargeT) * appear * (0.94f + 0.06f * MathF.Sin(time * 16f));

        sb.Draw(bloom, screenCenter, null, EffectDrawing.Surface(obsidian, 0.92f * alpha),
            0f, bloom.Size() * 0.5f, (coreDiam * 2.2f) / bloom.Width, SpriteEffects.None, 0f);

        EffectDrawing.DrawSapphireRays(
            sb, screenCenter, coreDiam * 3.4f, time * 1.15f,
            crimson, alchemyGold, coreWhite, (0.95f + chargeT * 0.55f) * alpha, rayDensity: 1.35f, coreRadius: 0.18f
        );

        // Вращающаяся золотая печать-астролябия
        EffectDrawing.DrawDemonicHexSeal(
            sb, screenCenter, radiusPx: coreDiam * 1.18f, rotation: Projectile.rotation * 1.2f,
            intensity: 0.90f * alpha, primaryColor: alchemyGold, accentColor: crimson,
            blackOuterRing: false, includePentagram: true, transformMatrix: Main.GameViewMatrix.TransformationMatrix
        );

        sb.Draw(runeRing, screenCenter, null, EffectDrawing.Emission(alchemyGold, 0.90f * alpha),
            -Projectile.rotation * 1.5f, runeRing.Size() * 0.5f, (coreDiam * 2.15f) / runeRing.Width, SpriteEffects.None, 0f);

        // Задняя полусфера молний -> 3D-сфера ядра -> передняя полусфера молний
        EffectDrawing.DrawSphericalLightningCage(
            sb, screenCenter, coreDiam * 0.62f, time * 1.4f, Projectile.whoAmI * 2.7f,
            frontHalf: false, obsidian, alchemyGold, coreWhite, arcCount: 4, opacity: 0.90f * alpha, thicknessPx: 2.6f
        );

        EffectDrawing.DrawSolarPlanetSphere(
            sb, Projectile.Center, coreDiam, Math.Clamp(0.35f + chargeT * 0.55f, 0f, 1f),
            Projectile.whoAmI * 3.9f, obsidian, alchemyGold, coreWhite, alpha
        );

        EffectDrawing.DrawSphericalLightningCage(
            sb, screenCenter, coreDiam * 0.62f, time * 1.4f, Projectile.whoAmI * 2.7f,
            frontHalf: true, obsidian, crimson, coreWhite, arcCount: 4, opacity: 0.95f * alpha, thicknessPx: 2.6f
        );

        // Внешнее кольцо-обод и руническое слово SAUVAN YDIN
        sb.Draw(shock, screenCenter, null, EffectDrawing.Emission(coreWhite, 0.85f * alpha),
            Projectile.rotation, shock.Size() * 0.5f, (coreDiam * 1.45f) / shock.Width, SpriteEffects.None, 0f);

        EffectDrawing.DrawRunicArc(
            sb, screenCenter, "SAUVAN YDIN ", coreDiam * 1.42f, -time * 1.25f,
            18f, 3.0f, obsidian, alchemyGold, coreWhite, 0.92f * alpha
        );

        return false;
    }
}


/// 9. Оккультные глаза Конклава для обеих фаз Ultimate2_ThousandEyes.
/// ai[0] = target player whoAmI
/// ai[1] = режим: 0 = Фаза 1 обычный, 1 = Фаза 1 Grand Gaze, 2 = Фаза 2 левый багровый (сетка), 3 = Фаза 2 правый кислотный (сетка)
/// ai[2] = 0 (источник звука/постпроцесса) / 1 (без дублирования звука)
public sealed class ConclaveWatcherEyeProjectile : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.ShadowBeamHostile}";

    private const float BeamLength = 2650f;

    private int Mode => (int)Projectile.ai[1];
    private bool IsGrandGaze => Mode == 1;
    private bool IsCorridorGridMode => Mode == 2 || Mode == 3;
    private bool IsLatticeVerdict => Mode == 4 || Mode == 5;
    private bool IsFastLimiter => Mode == 6 || Mode == 7;
    private bool IsGreenSide => Mode == 3 || Mode == 5 || Mode == 7;
    private bool IsSoundAnchor => Projectile.ai[2] < 0.5f;

    private int TotalLife => Mode switch
    {
        1 => 126,
        2 or 3 => 86,
        4 or 5 => 62,
        6 or 7 => 66,
        _ => 106
    };

    private int FireDuration => Mode switch
    {
        1 => 24,
        2 or 3 => 18,
        4 or 5 => 16,
        6 or 7 => 16,
        _ => 22
    };

    private int LockBeforeFire => Mode switch
    {
        1 => 36,
        2 or 3 => 24,
        4 or 5 => 46,
        6 or 7 => 20,
        _ => 30
    };

    private int FireStartElapsed => TotalLife - FireDuration;
    private int Elapsed => TotalLife - Projectile.timeLeft;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2200;
    }

    public override void SetDefaults()
    {
        Projectile.width = 32;
        Projectile.height = 32;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 122;
    }

    public override bool ShouldUpdatePosition() => false;

    public override void AI()
    {
        if (Projectile.localAI[0] == 0f)
        {
            Projectile.localAI[0] = 1f;
            Projectile.timeLeft = TotalLife;
            Projectile.rotation = Projectile.velocity.SafeNormalize(Vector2.UnitX).ToRotation();

            if (IsCorridorGridMode)
            {
                int targetIdx = (int)Projectile.ai[0];
                float targetY = (targetIdx >= 0 && targetIdx < Main.maxPlayers && Main.player[targetIdx].active)
                    ? Main.player[targetIdx].Center.Y
                    : Projectile.Center.Y;
                Projectile.localAI[1] = Projectile.Center.Y - targetY;
            }
        }

        int e = Elapsed;
        int fireStart = FireStartElapsed;
        int lockStart = fireStart - LockBeforeFire;

        // Глаза коридорной сетки: не мешают уклоняться в карман (±260px), но подтягиваются, если игрок улетает вверх/вниз
        // Фаза 2: глаза полностью следуют за игроком по Y (1:1) до момента фиксации прицела (lockStart)
        if (IsCorridorGridMode && e < lockStart)
        {
            int targetIdx = (int)Projectile.ai[0];
            if (targetIdx >= 0 && targetIdx < Main.maxPlayers && Main.player[targetIdx].active && !Main.player[targetIdx].dead)
                Projectile.Center = new Vector2(Projectile.Center.X, Main.player[targetIdx].Center.Y + Projectile.localAI[1]);
        }
        if (Mode == 0 && e < lockStart)
        {
            int targetIdx = (int)Projectile.ai[0];
            if (targetIdx >= 0 && targetIdx < Main.maxPlayers && Main.player[targetIdx].active && !Main.player[targetIdx].dead)
            {
                float desired = (Main.player[targetIdx].Center - Projectile.Center).ToRotation();
                float delta = MathHelper.WrapAngle(desired - Projectile.rotation);
                Projectile.rotation = MathHelper.WrapAngle(Projectile.rotation + MathHelper.Clamp(delta, -0.028f, 0.028f));
            }
        }

        // Щелчок фиксации прицела
        if (e == lockStart && IsSoundAnchor && !Main.dedServ)
            SoundEngine.PlaySound(SoundID.Item29 with { Pitch = IsCorridorGridMode ? 0.65f : 0.50f, Volume = 0.60f }, Projectile.Center);

        // Момент выстрела
        if (e == fireStart)
        {
            Vector2 dir = Projectile.rotation.ToRotationVector2();
            Vector2 backDir = -dir;
            Color waveGlow = IsGreenSide ? new Color(44, 238, 48) : new Color(245, 22, 58);
            Color waveCore = IsGreenSide ? new Color(226, 255, 178) : new Color(255, 225, 232);

            EffectDrawing.SpawnParallaxNeedleWave(
                Projectile.Center, IsGrandGaze ? 16 : 10, 9f, 22f,
                waveGlow, waveCore, lengthScale: 0.95f
            );

            // Обратно летящие партиклы отдачи (конусом строго назад от выстрела)
            if (!Main.dedServ)
            {
                int recoilDust = IsGrandGaze ? 16 : 11;
                int dustPrimary = IsGreenSide ? DustID.CursedTorch : DustID.CrimsonTorch;
                int dustAccent = IsGreenSide ? DustID.GreenTorch : DustID.GoldFlame;
                for (int k = 0; k < recoilDust; k++)
                {
                    Vector2 vel = backDir.RotatedByRandom(0.75f) * Main.rand.NextFloat(8f, 21f);
                    Dust d = Dust.NewDustPerfect(
                        Projectile.Center + backDir * 8f,
                        k % 3 == 0 ? dustAccent : dustPrimary,
                        vel,
                        Alpha: 25,
                        Scale: Main.rand.NextFloat(1.35f, 2.25f)
                    );
                    d.noGravity = true;
                }
            }

            if (IsSoundAnchor)
            {
                MestarienMestari.PulseCamera(Projectile.Center, dir, IsGrandGaze ? 13f : 8f, 12f, IsGrandGaze ? 16 : 10);

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(
                        SoundID.Item122 with { Pitch = IsGrandGaze ? -0.30f : (IsCorridorGridMode ? 0.22f : 0.05f), Volume = IsGrandGaze ? 1.05f : 0.82f },
                        Main.LocalPlayer.Center
                    );
                    if (IsLatticeVerdict)
                    {
                        Vector2 focus = Main.LocalPlayer.Center;
                        ScreenPostProcessSystem.TriggerPureInvert(6);
                        ScreenPostProcessSystem.TriggerNuclearBw(focus, strength: 0.95f, contrast: 5.0f, flashBoost: 0.42f, decay: 0.22f);
                        ScreenPostProcessSystem.TriggerPixelSort(focus, strength: 0.96f, angle: Projectile.rotation, threshold: 0.18f, streakLength: 0.17f, decay: 0.22f);
                        ScreenPostProcessSystem.TriggerFisheye(focus, strength: -0.46f, radius: 1.12f, decay: 0.10f);
                    }
                    // Фаза 1: более агрессивный ЧБ + PixelSort во время каждого выстрела
                    if (!IsCorridorGridMode && !IsLatticeVerdict && !IsFastLimiter)
                    {
                        Vector2 focus = Main.LocalPlayer.Center;
                        ScreenPostProcessSystem.TriggerNuclearBw(
                            worldCenter: focus,
                            strength: IsGrandGaze ? 1.0f : 0.92f,
                            contrast: IsGrandGaze ? 5.4f : 4.6f,
                            flashBoost: IsGrandGaze ? 0.45f : 0.34f,
                            decay: 0.20f
                        );
                        ScreenPostProcessSystem.TriggerPixelSort(
                            worldCenter: focus,
                            strength: IsGrandGaze ? 0.92f : 0.72f,
                            angle: Projectile.rotation,
                            threshold: 0.24f,
                            streakLength: IsGrandGaze ? 0.145f : 0.110f,
                            decay: 0.20f
                        );

                        if (IsGrandGaze)
                            ScreenPostProcessSystem.TriggerFisheye(focus, strength: -0.44f, radius: 1.12f, decay: 0.09f);
                    }
                }
            }
        }

        Vector3 light = IsGreenSide ? new Vector3(0.22f, 1.05f, 0.24f) : new Vector3(1.05f, 0.12f, 0.26f);
        Lighting.AddLight(Projectile.Center, light);
    }

    public override bool CanHitPlayer(Player target) => Projectile.timeLeft <= FireDuration && Projectile.timeLeft > 4;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (Projectile.timeLeft > FireDuration || Projectile.timeLeft <= 4)
            return false;

        Vector2 end = Projectile.Center + Projectile.rotation.ToRotationVector2() * BeamLength;
        float point = 0f;
        // Уменьшенный честный хитбокс
        float width = Mode switch
        {
            1 => 20f,
            2 or 3 => 8f,
            4 or 5 => 13f,
            6 or 7 => 15f,
            _ => 15f
        };
        return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), Projectile.Center, end, width, ref point);
    }
    public override bool PreDraw(ref Color lightColor)
    {
        if (MestarienScenePass.IsDrawingColored)
            return false;

        DrawEyeVisual(Main.spriteBatch);
        return false;
    }

    internal void DrawEyeVisual(SpriteBatch sb)
    {
        DrawConclaveRay(sb, Projectile.Center, Projectile.rotation, Projectile.whoAmI,
            Elapsed, FireStartElapsed, FireDuration, LockBeforeFire, Projectile.timeLeft, Mode, true);
    }

    // Shared by the watcher and Mina's red ward. Only the watcher draws the eye.
    internal static void DrawConclaveRay(SpriteBatch sb, Vector2 origin, float rotation, int seed,
        int e, int fireStart, int FireDuration, int LockBeforeFire, int timeLeft, int Mode, bool drawEye)
    {
        bool IsGrandGaze = Mode == 1;
        bool IsCorridorGridMode = Mode is 2 or 3;
        bool IsFastLimiter = Mode is 6 or 7;
        bool IsGreenSide = Mode is 3 or 5 or 7;
        Vector2 startScreen = origin - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;

        bool firing = e >= fireStart;
        bool locked = e >= fireStart - LockBeforeFire;

        float open = e < 14
            ? MathHelper.SmoothStep(0f, 1f, e / 14f)
            : (timeLeft < 10 ? timeLeft / 10f : 1f);
        float chargeT = firing ? 1f : Math.Clamp(e / (float)fireStart, 0f, 1f);

        Color obsidian = IsGreenSide ? new(6, 22, 8) : new(12, 2, 8);
        Color primary  = IsGreenSide ? new(44, 238, 48) : new(238, 22, 56);
        Color accent   = IsGreenSide ? new(175, 255, 112) : new(255, 198, 82);
        Color core     = IsGreenSide ? new(236, 255, 218) : new(255, 240, 242);

        Vector2 dir = rotation.ToRotationVector2();
        Vector2 endWorld = origin + dir * BeamLength;
        Vector2 endScreen = endWorld - Main.screenPosition;

        // 1. Телеграф траектории
        if (!firing)
        {
            float pulse = locked ? (0.78f + 0.22f * MathF.Sin(time * 42f)) : 0.65f;
            Texture2D ray = EffectDrawing.ElongatedNeedleRay;
            Vector2 rayOrigin = new(0f, ray.Height * 0.5f);

            if (!IsCorridorGridMode && !IsFastLimiter)
            {
                EffectDrawing.DrawVoidSlackTether(
                    sb, startScreen, endScreen, time,
                    opacity: (0.24f + 0.30f * chargeT) * open,
                    darkColor: obsidian, crimsonColor: primary, sagPx: 0f
                );
            }

            float lineThick = locked ? MathHelper.Lerp(5.5f, 11.5f, chargeT) : 4.0f;
            sb.Draw(ray, startScreen, null, EffectDrawing.Emission(locked ? accent : primary, (0.34f + 0.56f * chargeT) * pulse * open),
                rotation, rayOrigin, new Vector2(BeamLength / ray.Width, lineThick / ray.Height), SpriteEffects.None, 0f);
            if (locked)
            {
                sb.Draw(ray, startScreen, null, EffectDrawing.Emission(core, 0.85f * pulse * open),
                    rotation, rayOrigin, new Vector2(BeamLength / ray.Width, (lineThick * 0.34f) / ray.Height), SpriteEffects.None, 0f);
            }
        }
        // 2. Выстрел: fake-3D цилиндр + молния
        else
        {
            float fireProgress = (e - fireStart) / (float)FireDuration;
            float beamAlpha = MathF.Pow(1f - fireProgress, 0.78f);
            float baseW = Mode switch
            {
                1 => 34f,
                2 or 3 => 22f,
                4 or 5 => 24f,
                6 or 7 => 24f,
                _ => 24f
            };
            float beamWidth = baseW * (1f - fireProgress * 0.35f);

            EffectDrawing.DrawAlchemicalBeam(
                sb: sb,
                startWorld: origin,
                directionAngle: rotation,
                lengthPx: BeamLength,
                widthPx: beamWidth,
                time: time,
                seed: seed * 2.37f,
                darkColor: obsidian,
                primaryColor: primary,
                coreColor: core,
                opacity: beamAlpha,
                scrollSpeed: 9.2f,
                drawNozzleBloom: false
            );

            if (!IsGreenSide)
            {
                EffectDrawing.DrawCrimsonLightning(
                    origin, endWorld, fireProgress, seed * 2.17f,
                    intensity: (IsGrandGaze ? 1.35f : 1.05f) * beamAlpha, blackMode: false, tint: core
                );
            }

            EffectDrawing.DrawUltraHDLightningCluster(
                sb, startScreen, endScreen, time * 1.5f + seed,
                opacity: beamAlpha * 0.85f, darkColor: obsidian, crimsonColor: accent, coreColor: core, sagPx: 0f
            );

            EffectDrawing.DrawSharpCrossFlare(
                startScreen, rotation, fireProgress,
                maxLengthPx: IsGrandGaze ? 210f : 150f, maxThicknessPx: IsGrandGaze ? 20f : 15f,
                darkColor: obsidian, glowColor: primary, coreColor: core, opacity: beamAlpha, crossRatio: 0.75f
            );
            // Вспышка + расходящийся shockwave + глифы в момент выстрела
            Texture2D bloom = EffectDrawing.SoftBloomCircle;
            Texture2D shock = EffectDrawing.SoftShockwaveRing;
            float flashEnv = MathF.Pow(1f - fireProgress, 2.0f);
            float waveEase = 1f - MathF.Pow(1f - fireProgress, 2.5f);

            sb.Draw(bloom, startScreen, null, EffectDrawing.Emission(primary, 0.95f * flashEnv),
                0f, bloom.Size() * 0.5f, MathHelper.Lerp(90f, 260f, waveEase) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(bloom, startScreen, null, EffectDrawing.Emission(core, 1.0f * flashEnv * flashEnv),
                0f, bloom.Size() * 0.5f, MathHelper.Lerp(50f, 140f, waveEase) / bloom.Width, SpriteEffects.None, 0f);

            sb.Draw(shock, startScreen, null, EffectDrawing.Emission(accent, 0.96f * beamAlpha),
                rotation, shock.Size() * 0.5f, MathHelper.Lerp(32f, 215f, waveEase) / shock.Width, SpriteEffects.None, 0f);

            EffectDrawing.DrawRunicArc(
                sb, startScreen, IsGreenSide ? "REND " : "GAZE ",
                MathHelper.Lerp(46f, 128f, waveEase),
                rotation + fireProgress * 1.4f,
                18f, 3.2f, obsidian, primary, core, beamAlpha * 0.92f,
                outwardRaysIntensity: 0.55f
            );
        }

        if (!drawEye) return;
        // 3. Оккультный глаз поверх начала луча
        float eyeSize = (IsGrandGaze ? 76f : (IsCorridorGridMode ? 58f : 62f)) * (firing ? 1.10f : 1f);
        EffectDrawing.DrawOccultWatcherEye(
            sb, startScreen, eyeSize, rotation,
            openProgress: open, chargeProgress: locked ? 1f : chargeT * 0.65f,
            opacity: open, darkColor: obsidian, crimsonColor: primary, goldColor: accent, coreColor: core
        );

        if (IsGrandGaze && !firing)
        {
            EffectDrawing.DrawRunicArc(
                sb, startScreen, "WITNESS ", eyeSize * 0.95f,
                time * 1.8f + seed, 15f, 2.8f,
                obsidian, primary, accent, 0.85f * open, outwardRaysIntensity: 0.55f
            );
        }
    }
}

/// <summary>
/// Массивная вертикальная стена-лазер для 2-й фазы Ultimate2_ThousandEyes.
/// ai[0] = target player whoAmI, ai[1] = side (-1 = левая багровая, +1 = правая зелёная), ai[2] = corridorCenterX.
/// </summary>
/// <summary>
/// Массивная стена-лазер для Фазы 2 (вертикальный коридор 10с) и Акта 3.1 (быстрый поворот 3с + слияние в Око).
/// ai[0] = target player whoAmI, ai[1] = side (-1 = левая багровая, +1 = правая зелёная), ai[2] = corridorCenterX.
/// </summary>
public sealed class ConclaveCorridorWallProjectile : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.ShadowBeamHostile}";

    public const int SlideTicks = 55;
    public const int ActiveDuration = 600;      // 10 сек вертикального коридора
    public const int SpinPrepareTicks = 24;     // 0.4 сек предупреждение + фиксация оси
    public const int SpinDuration = 180;        // Ровно 3 секунды быстрого вращения
    public const int CollapseTicks = 24;        // Схлопывание стен в центр (рождение Ока)

    public const int SpinStartElapsed = SlideTicks + ActiveDuration;                // 655
    public const int SpinActiveStartElapsed = SpinStartElapsed + SpinPrepareTicks;  // 679
    public const int CollapseStartElapsed = SpinActiveStartElapsed + SpinDuration;  // 859
    public const int TotalLife = CollapseStartElapsed + CollapseTicks;              // 883

    public const float CorridorHalfWidth = 145f;
    public const float SpinCorridorHalfWidth = 172f; // Чуть просторнее для честного полёта при быстром вращении
    private const float WallWidth = 224f;
    private const float WallHalfWidth = WallWidth * 0.5f;
    private const float StartOffset = 900f;
    private const float BeamHeight = 4900f;

    private int Elapsed => TotalLife - Projectile.timeLeft;
    private float Side => Projectile.ai[1] < 0f ? -1f : 1f;
    private bool IsGreenWall => Side > 0f;
    private float CorridorCenterX => Projectile.ai[2];

    // Общая формула угла коридора — используется и стенами, и спавнером глаз в MestarienMestari.cs
   // Общая формула угла коридора — используется и стенами, и спавнером глаз, и шейдером ЧБ-маски
    public static float ComputeCorridorAngle(int elapsed)
    {
        if (elapsed < SpinActiveStartElapsed)
            return 0f;

        int spinTick = Math.Min(elapsed - SpinActiveStartElapsed, SpinDuration);
        float t = spinTick / (float)SpinDuration;
        // Быстрый разгон в начале, высокий стабильный темп (~215° за 3 секунды)
        float ease = t < 0.16f
            ? (t * t) / 0.32f
            : (0.08f + (t - 0.16f) * 1.095f);
        return ease * (MathHelper.Pi * 1.22f);
    }

    public static float ComputeCorridorCenterOffset(int elapsed)
    {
        float baseFinal = CorridorHalfWidth + WallHalfWidth;
        float spinFinal = SpinCorridorHalfWidth + WallHalfWidth;

        if (elapsed < SlideTicks)
            return MathHelper.Lerp(StartOffset, baseFinal, MathHelper.SmoothStep(0f, 1f, elapsed / (float)SlideTicks));

        if (elapsed < SpinStartElapsed)
            return baseFinal;

        if (elapsed < SpinActiveStartElapsed)
            return MathHelper.Lerp(baseFinal, spinFinal, MathHelper.SmoothStep(0f, 1f, (elapsed - SpinStartElapsed) / (float)SpinPrepareTicks));

        if (elapsed < CollapseStartElapsed)
            return spinFinal;

        float cT = (elapsed - CollapseStartElapsed) / (float)CollapseTicks;
        return MathHelper.Lerp(spinFinal, 0f, cT * cT);
    }

    public static float ComputeCorridorSafeHalfWidth(int elapsed)
        => Math.Max(0f, ComputeCorridorCenterOffset(elapsed) - WallHalfWidth);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 5600;
    }

    public override void SetDefaults()
    {
        Projectile.width = 48;
        Projectile.height = 48;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = TotalLife;
    }

    public override bool ShouldUpdatePosition() => false;

    private float GetCurrentCenterOffset() => ComputeCorridorCenterOffset(Elapsed);

    private Vector2 GetPivotPos()
    {
        float y = Projectile.localAI[1] > 0.5f ? Projectile.localAI[0] : Projectile.Center.Y;
        return new Vector2(CorridorCenterX, y);
    }
    private Vector2 GetBeamAxisShift(int e, Vector2 pivot, Vector2 axisDir)
    {
        int targetIdx = (int)Projectile.ai[0];
        Player? focus = (!Main.dedServ && Main.LocalPlayer.active && !Main.LocalPlayer.dead)
            ? Main.LocalPlayer
            : (targetIdx >= 0 && targetIdx < Main.maxPlayers && Main.player[targetIdx].active ? Main.player[targetIdx] : null);

        if (focus is null)
            return Vector2.Zero;

        float along = Vector2.Dot(focus.Center - pivot, axisDir);

        // На фазе схлопывания в Око плавно возвращаем центр луча обратно в pivot
        if (e >= CollapseStartElapsed)
        {
            float cT = Math.Clamp((e - CollapseStartElapsed) / (float)CollapseTicks, 0f, 1f);
            along *= 1f - cT * cT;
        }

        return axisDir * along;
    }

    public override void AI()
    {
        int e = Elapsed;

        if (e < SpinStartElapsed)
        {
            int targetIdx = (int)Projectile.ai[0];
            if (targetIdx >= 0 && targetIdx < Main.maxPlayers && Main.player[targetIdx].active && !Main.player[targetIdx].dead)
                Projectile.localAI[0] = Main.player[targetIdx].Center.Y;
            else if (Projectile.localAI[1] < 0.5f)
                Projectile.localAI[0] = Projectile.Center.Y;

            Projectile.localAI[1] = 1f;
        }

        Vector2 pivot = GetPivotPos();
        float corridorAngle = ComputeCorridorAngle(e);
        Vector2 wallNormal = new(MathF.Cos(corridorAngle), MathF.Sin(corridorAngle));
        Vector2 axisDir = new(MathF.Sin(corridorAngle), -MathF.Cos(corridorAngle));
        float curOffset = GetCurrentCenterOffset();

        Projectile.Center = pivot + wallNormal * (Side * curOffset);
        Projectile.rotation = corridorAngle;

        // 1. Во время стартового сдвижения мягко заводим игрока внутрь коридора
        if (e < SlideTicks)
        {
            float innerLimit = curOffset - WallHalfWidth - 18f;
            for (int i = 0; i < Main.maxPlayers; i++)
            {
                Player p = Main.player[i];
                if (!p.active || p.dead) continue;
                float dx = p.Center.X - CorridorCenterX;
                if (Side < 0f && dx < -innerLimit && dx > -1600f)
                {
                    p.Center = new Vector2(MathHelper.Lerp(p.Center.X, CorridorCenterX - innerLimit + 10f, 0.22f), p.Center.Y);
                    if (p.velocity.X < 0f) p.velocity.X *= 0.7f;
                }
                else if (Side > 0f && dx > innerLimit && dx < 1600f)
                {
                    p.Center = new Vector2(MathHelper.Lerp(p.Center.X, CorridorCenterX + innerLimit - 10f, 0.22f), p.Center.Y);
                    if (p.velocity.X > 0f) p.velocity.X *= 0.7f;
                }
            }
        }
        // 1b. Выход за пределы центральной ЧБ-зоны (включая фазу вращения и телепорты) -> мгновенная смерть
        if (Side < 0f && e >= SlideTicks + 4 && e < CollapseStartElapsed)
        {
            float safeHalfWidth = curOffset - WallHalfWidth;
            for (int i = 0; i < Main.maxPlayers; i++)
            {
                Player p = Main.player[i];
                if (!p.active || p.dead)
                    continue;

                Vector2 rel = p.Center - pivot;
                if (rel.LengthSquared() > 5400f * 5400f)
                    continue;

                float signedDist = Vector2.Dot(rel, wallNormal);
                if (MathF.Abs(signedDist) > safeHalfWidth + 6f)
                {
                    if (p.whoAmI == Main.myPlayer)
                    {
                        ScreenPostProcessSystem.TriggerPureInvert(14);
                        p.KillMe(
                            Terraria.DataStructures.PlayerDeathReason.ByCustomReason(
                                Terraria.Localization.NetworkText.FromLiteral($"{p.name} left the Conclave Corridor.")
                            ),
                            9999.0,
                            0
                        );
                    }
                }
            }
        }

        // 2. Во время схлопывания в центр — мягко отталкиваем игрока на радиус 235px, чтобы Око не заспавнилось в нём
        if (e >= CollapseStartElapsed && Side < 0f)
        {
            if (!Main.dedServ)
            {
                float cT = (e - CollapseStartElapsed) / (float)CollapseTicks;
                float curve = cT * cT;
                ScreenPostProcessSystem.RequestFocusWarp(
                    worldCenter: pivot,
                    strength: MathHelper.Lerp(0.90f, 2.85f, curve),
                    powerScale: MathHelper.Lerp(0.40f, 0.80f, curve),
                    maxRadius: MathHelper.Lerp(0.48f, 0.90f, curve),
                    chroma: MathHelper.Lerp(0.008f, 0.025f, curve),
                    rise: 0.92f,
                    fall: 0.08f
                );
            }

            for (int i = 0; i < Main.maxPlayers; i++)
            {
                Player p = Main.player[i];
                if (!p.active || p.dead) continue;
                Vector2 fromPivot = p.Center - pivot;
                float dist = fromPivot.Length();
                if (dist < 235f)
                {
                    Vector2 pushDir = dist > 4f ? fromPivot / dist : Vector2.UnitY;
                    p.velocity += pushDir * 1.45f;
                }
            }
        }

        // Ключевые звуковые/камерные акценты (только от левой стены)
        if (Side < 0f)
        {
            if (e == SlideTicks)
            {
                MestarienMestari.PulseCamera(Projectile.Center, Vector2.UnitX, 13f, 12f, 16);
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Roar with { Pitch = 0.1f, Volume = 0.85f }, Main.LocalPlayer.Center);
                    SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.35f, Volume = 1.0f }, Main.LocalPlayer.Center);
                    ScreenPostProcessSystem.TriggerFisheye(Main.LocalPlayer.Center, strength: -0.38f, radius: 1.15f, decay: 0.10f);
                }
            }
            else if (e == 195 || e == 440)
            {
                if (!Main.dedServ)
                    SoundEngine.PlaySound(SoundID.Item103 with { Pitch = 0.55f, Volume = 0.72f }, Main.LocalPlayer.Center);
            }
            else if (e == SpinStartElapsed)
            {
                MestarienMestari.PulseCamera(pivot, Vector2.UnitY, 15f, 14f, 18);
                if (!Main.dedServ)
                    SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.25f, Volume = 1.05f }, Main.LocalPlayer.Center);
            }
            else if (e == SpinActiveStartElapsed || e == SpinActiveStartElapsed + 7 || e == SpinActiveStartElapsed + 14)
            {
                if (!Main.dedServ)
                {
                    float flickAngle = (e == SpinActiveStartElapsed + 7) ? -0.45f : 0.45f;
                    ScreenPostProcessSystem.TriggerNuclearBw(
                        worldCenter: Main.LocalPlayer.Center,
                        strength: 1.0f,
                        contrast: 9.0f,
                        flashBoost: 0.20f,
                        decay: 0.50f
                    );
                    ScreenPostProcessSystem.TriggerPixelSort(
                        worldCenter: Main.LocalPlayer.Center,
                        strength: 0.96f,
                        angle: flickAngle,
                        threshold: 0.14f,
                        streakLength: 0.22f,
                        decay: 0.50f
                    );
                }
            }
            else if (e == CollapseStartElapsed)
            {
                MestarienMestari.PulseCamera(pivot, Vector2.UnitX, 14f, 14f, 20);
                if (!Main.dedServ)
                    SoundEngine.PlaySound(SoundID.Item105 with { Pitch = -0.45f, Volume = 1.05f }, pivot);
            }
        }

        // Частицы вдоль активных стен (корректно повернутые под corridorAngle)
        if (!Main.dedServ && e >= SlideTicks && e < CollapseStartElapsed)
        {
            Vector2 beamCenter = Projectile.Center + GetBeamAxisShift(e, pivot, axisDir);
            int dustType = IsGreenWall ? DustID.CursedTorch : DustID.CrimsonTorch;
            for (int k = 0; k < 2; k++)
            {
                Vector2 pos = beamCenter
                    + wallNormal * Main.rand.NextFloat(-WallHalfWidth * 0.85f, WallHalfWidth * 0.85f)
                    + axisDir * Main.rand.NextFloat(-560f, 560f);
                Vector2 vel = axisDir * Main.rand.NextFloat(14f, 24f) - wallNormal * (Side * Main.rand.NextFloat(0.5f, 2.2f));
                Dust d = Dust.NewDustPerfect(pos, dustType, vel, Alpha: 35, Scale: Main.rand.NextFloat(1.3f, 2.2f));
                d.noGravity = true;
            }

            // Куча ParallaxNeedle строго во внешнюю сторону (от пространства с игроком)
            Vector2 outwardDir = wallNormal * Side;
            float outwardAngle = outwardDir.ToRotation();
            Color needleGlow = IsGreenWall ? new Color(44, 238, 48) : new Color(245, 22, 58);
            Color needleCore = IsGreenWall ? new Color(226, 255, 178) : new Color(255, 224, 230);

            for (int n = 0; n < 2; n++)
            {
                Vector2 spawnPos = beamCenter
                    + outwardDir * (WallHalfWidth * 0.55f)
                    + axisDir * Main.rand.NextFloat(-580f, 580f);

                EffectDrawing.SpawnParallaxNeedleWave(
                    epicenterWorld: spawnPos,
                    count: 3,
                    minSpeed: 10f,
                    maxSpeed: 26f,
                    glowColor: needleGlow,
                    coreColor: needleCore,
                    drag: 0.90f,
                    minLife: 16,
                    maxLife: 28,
                    lengthScale: 1.05f,
                    coneAngle: outwardAngle,
                    coneSpread: 1.05f
                );
            }
        }
    }

    public override bool CanHitPlayer(Player target) => Elapsed >= SlideTicks && Elapsed < CollapseStartElapsed;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        int e = Elapsed;
        if (e < SlideTicks || e >= CollapseStartElapsed)
            return false;

        Vector2 pivot = GetPivotPos();
        float corridorAngle = ComputeCorridorAngle(e);
        Vector2 wallNormal = new(MathF.Cos(corridorAngle), MathF.Sin(corridorAngle));
        Vector2 axisDir = new(MathF.Sin(corridorAngle), -MathF.Cos(corridorAngle));

        Vector2 pCenter = targetHitbox.Center.ToVector2();
        Vector2 rel = pCenter - pivot;

        float signedDist = Vector2.Dot(rel, wallNormal);
        if (MathF.Abs(signedDist) > 1650f)
            return false;

        float pRadius = Math.Min(targetHitbox.Width, targetHitbox.Height) * 0.42f;
        float safeHalfWidth = GetCurrentCenterOffset() - WallHalfWidth;

        return Side < 0f
            ? (signedDist - pRadius) < -safeHalfWidth
            : (signedDist + pRadius) > safeHalfWidth;
    }

    public override void OnHitPlayer(Player target, Player.HurtInfo info)
    {
        target.AddBuff(IsGreenWall ? BuffID.Venom : BuffID.OnFire3, 180);
    }

    public override bool PreDraw(ref Color lightColor)
{
    if (MestarienScenePass.IsDrawingColored)
        return false;

    DrawWallVisual(Main.spriteBatch);
    return false;
}

    internal void DrawWallVisual(SpriteBatch sb)
    {
        float time = Main.GlobalTimeWrappedHourly;
        int e = Elapsed;

        float appear = Math.Clamp(e / 16f, 0f, 1f);
        float disappear = e >= CollapseStartElapsed
            ? 1f - MathF.Pow((e - CollapseStartElapsed) / (float)CollapseTicks, 2.2f)
            : 1f;
        float alpha = appear * disappear;
        if (alpha <= 0.01f)
            return;

        Color dark    = IsGreenWall ? new(6, 26, 8)     : new(22, 2, 8);
        Color primary = IsGreenWall ? new(44, 238, 48)  : new(235, 22, 56);
        Color core    = IsGreenWall ? new(226, 255, 172): new(255, 224, 230);

        bool armed = e >= SlideTicks && e < CollapseStartElapsed;
        float collapseT = e >= CollapseStartElapsed
            ? Math.Clamp((e - CollapseStartElapsed) / (float)CollapseTicks, 0f, 1f)
            : 0f;
        float collapseEase = collapseT * collapseT * collapseT;

        float currentBeamHeight = MathHelper.Lerp(BeamHeight, 36f, collapseEase);
        float widthScale = armed
            ? (0.96f + 0.04f * MathF.Sin(time * 24f))
            : (e < SlideTicks
                ? MathHelper.Lerp(0.35f, 0.85f, e / (float)SlideTicks)
                : MathHelper.Lerp(1f, 0.16f, collapseT * collapseT));

        float corridorAngle = ComputeCorridorAngle(e);
        Vector2 wallNormal = new(MathF.Cos(corridorAngle), MathF.Sin(corridorAngle));
        Vector2 axisDir = new(MathF.Sin(corridorAngle), -MathF.Cos(corridorAngle));
        float beamDirAngle = axisDir.ToRotation();

        Vector2 pivotWorld = GetPivotPos();
        Vector2 beamCenterWorld = Projectile.Center + GetBeamAxisShift(e, pivotWorld, axisDir);
        Vector2 startWorld = beamCenterWorld - axisDir * (currentBeamHeight * 0.5f);

        // 1. Основной массивный fake-3D цилиндр (под любым углом поворота)
        EffectDrawing.DrawAlchemicalBeam(
            sb: sb,
            startWorld: startWorld,
            directionAngle: beamDirAngle,
            lengthPx: currentBeamHeight,
            widthPx: WallWidth * widthScale,
            time: time,
            seed: Projectile.whoAmI * 4.13f,
            darkColor: dark,
            primaryColor: primary,
            coreColor: core,
            opacity: armed ? alpha : alpha * 0.70f,
            scrollSpeed: armed ? 8.6f : 4.6f,
            drawNozzleBloom: false
        );

        // 2. Плавный рассеивающийся свет ПОВЕРХ белого ЧБ (AlphaBlend Surface) + Emission для тёмного коридора
        Vector2 outwardDir = wallNormal * Side;
        Texture2D ribbonTex = EffectDrawing.SoftBeamRibbon;
        Texture2D bloomTex = EffectDrawing.SoftBloomCircle;

        ReadOnlySpan<(float pushMult, float widthMult, float surfAlpha)> surfaceLayers =
        [
            (0.18f, 1.55f, 0.42f),
            (0.62f, 2.25f, 0.30f),
            (1.22f, 3.10f, 0.19f),
            (1.95f, 4.10f, 0.10f)
        ];

        for (int layer = 0; layer < surfaceLayers.Length; layer++)
        {
            var (pushMult, widthMult, surfAlpha) = surfaceLayers[layer];
            float pushOut = WallHalfWidth * pushMult;
            float spreadW = WallWidth * widthMult;
            float a = (armed ? surfAlpha : surfAlpha * 0.48f) * alpha;
            Vector2 glowPos = (beamCenterWorld + outwardDir * pushOut) - Main.screenPosition;

            sb.Draw(ribbonTex, glowPos, null, EffectDrawing.Surface(primary, a),
                beamDirAngle, ribbonTex.Size() * 0.5f,
                new Vector2(currentBeamHeight / ribbonTex.Width, spreadW / ribbonTex.Height), SpriteEffects.None, 0f);

            sb.Draw(ribbonTex, glowPos, null, EffectDrawing.Emission(primary, a * 0.65f),
                beamDirAngle, ribbonTex.Size() * 0.5f,
                new Vector2(currentBeamHeight / ribbonTex.Width, spreadW / ribbonTex.Height), SpriteEffects.None, 0f);
        }

        for (int b = 0; b < 6; b++)
        {
            float along = ((b / 5f) - 0.5f) * 1250f + MathF.Sin(time * 2.2f + b * 1.9f) * 35f;
            Vector2 glowPos = (beamCenterWorld + outwardDir * (WallHalfWidth * 1.15f) + axisDir * along) - Main.screenPosition;
            sb.Draw(bloomTex, glowPos, null, EffectDrawing.Surface(primary, (armed ? 0.22f : 0.10f) * alpha),
                0f, bloomTex.Size() * 0.5f, (WallWidth * 3.8f) / bloomTex.Width, SpriteEffects.None, 0f);
            sb.Draw(bloomTex, glowPos, null, EffectDrawing.Emission(primary, (armed ? 0.18f : 0.08f) * alpha),
                0f, bloomTex.Size() * 0.5f, (WallWidth * 3.1f) / bloomTex.Width, SpriteEffects.None, 0f);
        }

        // 2b. Вспыхивающие глаза в пространстве за стенами (9 на каждую сторону; 1-й раз белые, 2-й раз чёрные на бело-сером фоне)
        int burstIndex = (e >= 195 && e < 243) ? 0 : ((e >= 440 && e < 488) ? 1 : -1);
        if (burstIndex >= 0)
        {
            int local = e - (burstIndex == 0 ? 195 : 440);
            float flicker = local switch
            {
                < 9  => Math.Clamp(local / 2f, 0f, 1f),
                < 14 => 0f,
                < 26 => 1f,
                < 31 => 0f,
                < 44 => 1f,
                _    => Math.Clamp((48 - local) / 4f, 0f, 1f)
            };

            if (flicker > 0.02f)
            {
                bool isInvertedSecondBurst = burstIndex == 1;

                if (isInvertedSecondBurst)
                {
                    Texture2D pixel = TextureAssets.MagicPixel.Value;
                    const float outerFillWidth = 1800f;
                    Vector2 outerFillCenter = (beamCenterWorld + outwardDir * (WallHalfWidth + outerFillWidth * 0.5f)) - Main.screenPosition;

                    sb.Draw(
                        pixel,
                        outerFillCenter,
                        new Rectangle(0, 0, 1, 1),
                        new Color(224, 224, 230) * (0.95f * flicker * alpha),
                        beamDirAngle,
                        new Vector2(0.5f, 0.5f),
                        new Vector2(currentBeamHeight, outerFillWidth),
                        SpriteEffects.None,
                        0f
                    );

                    for (int g = 0; g < 3; g++)
                    {
                        float bandDist = WallHalfWidth + 160f + g * 280f;
                        float bandW = 240f + g * 120f;
                        Vector2 bandPos = (beamCenterWorld + outwardDir * bandDist) - Main.screenPosition;
                        Color bandCol = g % 2 == 0 ? new Color(138, 138, 146) : Color.White;
                        sb.Draw(
                            ribbonTex,
                            bandPos,
                            null,
                            EffectDrawing.Surface(bandCol, (g % 2 == 0 ? 0.55f : 0.65f) * flicker * alpha),
                            beamDirAngle,
                            ribbonTex.Size() * 0.5f,
                            new Vector2(currentBeamHeight / ribbonTex.Width, bandW / ribbonTex.Height),
                            SpriteEffects.None,
                            0f
                        );
                    }
                }

                const int eyesPerSide = 9;
                Color eyeDark = new(6, 4, 10);
                Color eyeSilver = new(215, 230, 255);
                Texture2D diamondTex = EffectDrawing.SoftSharpDiamond;
                Texture2D ringTex = EffectDrawing.SoftShockwaveRing;

                for (int i = 0; i < eyesPerSide; i++)
                {
                    float seed = (burstIndex + 1) * 37.3f + (Side < 0f ? 11.7f : 73.1f) + i * 19.9f;
                    float hOut = MathF.Sin(seed * 12.9898f) * 43758.5453f;
                    hOut -= MathF.Floor(hOut);
                    float hY = MathF.Sin((seed + 5.1f) * 78.233f) * 43758.5453f;
                    hY -= MathF.Floor(hY);
                    float hSize = MathF.Sin((seed + 9.7f) * 39.425f) * 43758.5453f;
                    hSize -= MathF.Floor(hSize);

                    if ((local + i) % 17 == 10)
                        continue;

                    float outDist = WallHalfWidth + 115f + hOut * 440f;
                    float alongY = MathHelper.Lerp(-460f, 460f, (i + 0.5f) / eyesPerSide) + (hY - 0.5f) * 70f;
                    Vector2 eyeWorld = beamCenterWorld + outwardDir * outDist + axisDir * alongY;
                    Vector2 eyeScreen = eyeWorld - Main.screenPosition;
                    float lookAng = (pivotWorld - eyeWorld).ToRotation();
                    float eyeSize = MathHelper.Lerp(60f, 102f, hSize);

                    if (!isInvertedSecondBurst)
                    {
                        EffectDrawing.DrawOccultWatcherEye(
                            sb: sb,
                            screenCenter: eyeScreen,
                            sizePx: eyeSize,
                            lookAngle: lookAng,
                            openProgress: flicker,
                            chargeProgress: 0.92f,
                            opacity: 0.95f * flicker * alpha,
                            darkColor: eyeDark,
                            crimsonColor: Color.White,
                            goldColor: eyeSilver,
                            coreColor: Color.White
                        );
                    }
                    else
                    {
                        float eyeAlpha = 0.98f * flicker * alpha;
                        Vector2 lookDir = lookAng.ToRotationVector2();
                        Vector2 pupilScreen = eyeScreen + lookDir * (eyeSize * 0.10f);

                        sb.Draw(bloomTex, eyeScreen, null, EffectDrawing.Surface(new Color(45, 45, 52), 0.55f * eyeAlpha),
                            0f, bloomTex.Size() * 0.5f, (eyeSize * 1.45f) / bloomTex.Width, SpriteEffects.None, 0f);

                        sb.Draw(diamondTex, eyeScreen, null, EffectDrawing.Surface(Color.Black, eyeAlpha),
                            0f, diamondTex.Size() * 0.5f, new Vector2((eyeSize * 1.28f) / diamondTex.Width, (eyeSize * 0.58f * flicker) / diamondTex.Height), SpriteEffects.None, 0f);

                        sb.Draw(diamondTex, eyeScreen, null, EffectDrawing.Surface(new Color(205, 205, 212), eyeAlpha),
                            0f, diamondTex.Size() * 0.5f, new Vector2((eyeSize * 0.96f) / diamondTex.Width, (eyeSize * 0.36f * flicker) / diamondTex.Height), SpriteEffects.None, 0f);

                        sb.Draw(bloomTex, pupilScreen, null, EffectDrawing.Surface(Color.Black, eyeAlpha),
                            0f, bloomTex.Size() * 0.5f, (eyeSize * 0.42f) / bloomTex.Width, SpriteEffects.None, 0f);
                        sb.Draw(diamondTex, pupilScreen, null, EffectDrawing.Surface(Color.Black, eyeAlpha),
                            MathHelper.PiOver2, diamondTex.Size() * 0.5f, new Vector2((eyeSize * 0.44f * flicker) / diamondTex.Width, (eyeSize * 0.14f) / diamondTex.Height), SpriteEffects.None, 0f);

                        sb.Draw(ringTex, pupilScreen, null, EffectDrawing.Surface(new Color(32, 32, 38), 0.85f * eyeAlpha),
                            time * 2.2f + i, ringTex.Size() * 0.5f, (eyeSize * 0.48f) / ringTex.Width, SpriteEffects.None, 0f);
                    }
                }
            }
        }

        // 3. Острая внутренняя кромка коридора из HD-молний
        Vector2 innerCenterWorld = beamCenterWorld - outwardDir * WallHalfWidth;
        Vector2 topEdgeScreen = (innerCenterWorld + axisDir * 1150f) - Main.screenPosition;
        Vector2 botEdgeScreen = (innerCenterWorld - axisDir * 1150f) - Main.screenPosition;

        EffectDrawing.DrawUltraHDLightningCluster(
            sb: sb,
            startScreenPos: topEdgeScreen,
            endScreenPos: botEdgeScreen,
            time: time * 1.25f + (IsGreenWall ? 1.7f : 0f),
            opacity: (armed ? 0.90f : 0.45f) * alpha,
            darkColor: dark,
            crimsonColor: primary,
            coreColor: core,
            sagPx: 0f
        );

        // 4. Вихрь схлопывания стен в точку рождения Ока
        if (e >= CollapseStartElapsed && Side < 0f)
        {
            Vector2 pivotScreen = pivotWorld - Main.screenPosition;
            float vortexDiam = MathHelper.Lerp(160f, 520f, collapseT) * (1f - collapseEase * 0.35f);

            EffectDrawing.DrawAccretionVortex(
                worldCenter: pivotWorld,
                diameterPx: vortexDiam,
                intensity: 1.45f + collapseT * 0.85f,
                suctionSpeed: 7.5f + collapseT * 6.5f,
                darkColor: new Color(8, 2, 12),
                primaryColor: new Color(235, 22, 56),
                coreColor: new Color(44, 238, 48)
            );

            EffectDrawing.DrawVortexSuctionArms(
                sb: sb,
                centerScreen: pivotScreen,
                time: time * 6.5f,
                armCount: 6,
                outerRadiusPx: MathHelper.Lerp(420f, 65f, collapseT),
                innerRadiusPx: 18f,
                twistRadians: 3.4f,
                maxThicknessPx: 9.5f,
                darkColor: new Color(8, 2, 12),
                glowColor: new Color(235, 22, 56),
                coreColor: new Color(226, 255, 178),
                opacity: 0.95f * (1f - collapseEase * 0.4f)
            );
        }
    }
}
/// <summary>
/// Акт 3.2 ультимейта: колоссальное Око Конклава в точке слияния стен.
/// 4 массивных fake-3D луча (2 багровых + 2 кислотных): 2 сек быстро влево -> резкий срыв -> 2 сек быстро вправо -> закрытие века.
/// ai[0] = target player whoAmI, ai[1] = startCrossAngle, ai[2] = orbCount.
/// </summary>
public sealed class ConclaveGrandEyeProjectile : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.ShadowBeamHostile}";

    public const int OpenTicks = 34;          // Раскрытие Ока + телеграф стартового креста
    public const int LeftSpinTicks = 120;     // 2.0 секунды быстрого вращения ВЛЕВО
    public const int ReverseSnapTicks = 14;   // Резкий стоп-кадр / предупреждение смены стороны
    public const int RightSpinTicks = 120;    // 2.0 секунды быстрого вращения ВПРАВО
    public const int CloseTicks = 18;         // Захлопывание века
    public const int OpenInvertTicks = 6;
    private const float BeamWidth = 76f; // Было 64f — под новый масштаб Ока

    public const int FireStartElapsed = OpenTicks;
    public const int ReverseStartElapsed = FireStartElapsed + LeftSpinTicks;
    public const int RightStartElapsed = ReverseStartElapsed + ReverseSnapTicks;
    public const int CloseStartElapsed = RightStartElapsed + RightSpinTicks;
    public const int TotalLife = CloseStartElapsed + CloseTicks; // 306 тиков (~5.1 сек)

    private const float BeamLength = 2200f;

    private int Elapsed => TotalLife - Projectile.timeLeft;
    private float OrbBonus => Math.Clamp(Projectile.ai[2] / 12f, 0f, 1f);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2800;
    }

    public override void SetDefaults()
    {
        Projectile.width = 96;
        Projectile.height = 96;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = TotalLife;
    }

    public override bool ShouldUpdatePosition() => false;

    public override void AI()
    {
        if (Projectile.localAI[0] == 0f)
        {
            Projectile.localAI[0] = 1f;
            Projectile.rotation = Projectile.ai[1];
        }

        int e = Elapsed;

        // 1. Вспышка раскрытия Ока
        if (e == 1)
        {
            MestarienMestari.PulseCamera(Projectile.Center, Vector2.UnitY, 26f, 16f, 28);

            // Огромный взрыв ParallaxNeedle в разные стороны (двойная волна)
            EffectDrawing.SpawnParallaxNeedleWave(Projectile.Center, 46, 11f, 32f, new Color(245, 22, 58), Color.White, drag: 0.91f, minLife: 22, maxLife: 38, lengthScale: 1.45f);
            EffectDrawing.SpawnParallaxNeedleWave(Projectile.Center, 34, 8f, 24f, new Color(44, 238, 48), new Color(255, 240, 185), drag: 0.90f, minLife: 20, maxLife: 34, lengthScale: 1.25f);

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.35f, Volume = 1.2f }, Projectile.Center);
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.40f, Volume = 1.15f }, Projectile.Center);
                SoundEngine.PlaySound(SoundID.Roar with { Pitch = -0.25f, Volume = 1.1f }, Projectile.Center);

                ScreenPostProcessSystem.TriggerNuclearBw(
                    worldCenter: Projectile.Center,
                    strength: 1.0f,
                    contrast: 6.2f,
                    flashBoost: 0.65f,
                    decay: 0.08f
                );
                ScreenPostProcessSystem.TriggerPixelSort(
                    worldCenter: Projectile.Center,
                    strength: 1.0f,
                    angle: Projectile.rotation,
                    threshold: 0.12f,
                    streakLength: 0.24f,
                    decay: 0.09f
                );
                ScreenPostProcessSystem.TriggerFisheye(Projectile.Center, strength: -0.58f, radius: 1.22f, decay: 0.08f);
                ScreenPostProcessSystem.RequestSoftScreenFlash(Color.White, peakAlpha: 0.65f, fadeInTicks: 2, fadeOutTicks: 22, worldCenter: Projectile.Center);
            }
        }
        // Полностью убираем агрессивный warp ровно в кадр завершения стартового инверта
        if (e == OpenInvertTicks && !Main.dedServ)
        {
            ScreenPostProcessSystem.RequestFocusWarp(
                worldCenter: Projectile.Center,
                strength: 0f,
                powerScale: 0f,
                maxRadius: 0f,
                chroma: 0f,
                rise: 1f,
                fall: 1f
            );
        }

        // 2. Зажигание 4 лучей — взрыв белых ParallaxNeedle во все стороны и старт вращения ВЛЕВО
        if (e == FireStartElapsed)
        {
            MestarienMestari.PulseCamera(Projectile.Center, Vector2.UnitX, 15f, 13f, 16);
            EffectDrawing.SpawnParallaxNeedleWave(
                Projectile.Center, 54, 13f, 38f,
                Color.White, new Color(235, 245, 255),
                drag: 0.91f, minLife: 22, maxLife: 38, lengthScale: 1.55f
            );
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.35f, Volume = 1.15f }, Main.LocalPlayer.Center);
                ScreenPostProcessSystem.RequestSoftScreenFlash(Color.White, peakAlpha: 0.42f, fadeInTicks: 2, fadeOutTicks: 18, worldCenter: Projectile.Center);
            }
        }

        // 3. Вращение ВЛЕВО (2 секунды: старт медленнее, плавный разгон до полной скорости)
        if (e >= FireStartElapsed && e < ReverseStartElapsed)
        {
            float t = Math.Clamp((e - FireStartElapsed) / 78f, 0f, 1f);
            float ramp = MathHelper.Lerp(0.38f, 1.0f, MathHelper.SmoothStep(0f, 1f, t));
            float maxSpeed = MathHelper.Lerp(0.0245f, 0.0285f, OrbBonus);
            Projectile.rotation -= maxSpeed * ramp;
        }
        // 4. Резкий тормоз и предупреждение смены стороны
        else if (e == ReverseStartElapsed)
        {
            MestarienMestari.PulseCamera(Projectile.Center, Vector2.UnitY, 16f, 15f, 14);
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.25f, Volume = 1.1f }, Main.LocalPlayer.Center);
                ScreenPostProcessSystem.TriggerPureInvert(16);
                ScreenPostProcessSystem.TriggerPixelSort(Main.LocalPlayer.Center, strength: 0.96f, angle: Projectile.rotation, threshold: 0.16f, streakLength: 0.19f, decay: 0.16f);
                ScreenPostProcessSystem.TriggerFisheye(Projectile.Center, strength: -0.58f, radius: 1.20f, decay: 0.10f);
            }
        }
        // 5. Резкий срыв и вращение ВПРАВО (2 секунды)
        else if (e >= RightStartElapsed && e < CloseStartElapsed)
        {
            if (e == RightStartElapsed)
            {
                MestarienMestari.PulseCamera(Projectile.Center, Vector2.UnitX, 14f, 13f, 14);
                EffectDrawing.SpawnParallaxNeedleWave(Projectile.Center, 22, 10f, 25f, new Color(245, 22, 58), new Color(255, 232, 175), lengthScale: 1.2f);
                if (!Main.dedServ)
                    SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.2f, Volume = 1.05f }, Main.LocalPlayer.Center);
            }

            float t = Math.Clamp((e - RightStartElapsed) / 68f, 0f, 1f);
            float ramp = MathHelper.Lerp(0.42f, 1.0f, MathHelper.SmoothStep(0f, 1f, t));
            float maxSpeed = MathHelper.Lerp(0.0265f, 0.0305f, OrbBonus);
            Projectile.rotation += maxSpeed * ramp;
        }
        // 6. Захлопывание века -> взрывной переход к Приговору Решётки
        else if (e == CloseStartElapsed)
        {
            MestarienMestari.PulseCamera(Projectile.Center, Vector2.UnitY, 18f, 15f, 18);
            EffectDrawing.SpawnParallaxNeedleWave(Projectile.Center, 32, 12f, 28f, new Color(245, 22, 58), Color.White, lengthScale: 1.35f);

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item105 with { Pitch = -0.35f, Volume = 1.1f }, Main.LocalPlayer.Center);
                ScreenPostProcessSystem.TriggerPureInvert(20);
                ScreenPostProcessSystem.TriggerPixelSort(Main.LocalPlayer.Center, strength: 1.0f, angle: 0f, threshold: 0.14f, streakLength: 0.20f, decay: 0.14f);
            }

            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                int count = 10;
                int needleType = ModContent.ProjectileType<GrandMasterArcaneNeedle>();
                for (int i = 0; i < count; i++)
                {
                    float ang = Projectile.rotation + i * (MathHelper.TwoPi / count);
                    Vector2 dir = ang.ToRotationVector2();
                    Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center + dir * 48f, dir * 11.5f, needleType, Projectile.damage, 0f, Main.myPlayer);
                }
            }
        }

        // Частицы вдоль активных 4 лучей
        if (!Main.dedServ && e >= FireStartElapsed && e < CloseStartElapsed)
        {
            if (e % 3 == 0)
            {
                for (int k = 0; k < 4; k++)
                {
                    float ang = Projectile.rotation + k * MathHelper.PiOver2;
                    Vector2 dir = ang.ToRotationVector2();
                    bool green = k % 2 == 1;
                    Vector2 spawnPos = Projectile.Center + dir * Main.rand.NextFloat(120f, 760f);

                    EffectDrawing.SpawnParallaxNeedleWave(
                        epicenterWorld: spawnPos,
                        count: 2,
                        minSpeed: 9f,
                        maxSpeed: 22f,
                        glowColor: green ? new Color(44, 238, 48) : new Color(245, 22, 58),
                        coreColor: Color.White,
                        drag: 0.89f,
                        minLife: 14,
                        maxLife: 24,
                        lengthScale: 1.0f,
                        coneAngle: ang,
                        coneSpread: 0.85f
                    );
                }
            }
            for (int k = 0; k < 4; k++)
            {
                float ang = Projectile.rotation + k * MathHelper.PiOver2;
                Vector2 dir = ang.ToRotationVector2();
                bool green = k % 2 == 1;
                Vector2 pos = Projectile.Center + dir * Main.rand.NextFloat(80f, 820f) + new Vector2(-dir.Y, dir.X) * Main.rand.NextFloat(-24f, 24f);
                Dust d = Dust.NewDustPerfect(pos, green ? DustID.CursedTorch : DustID.CrimsonTorch, dir * Main.rand.NextFloat(18f, 30f), Alpha: 30, Scale: Main.rand.NextFloat(1.4f, 2.2f));
                d.noGravity = true;
            }
        }

        Lighting.AddLight(Projectile.Center, new Vector3(1.4f, 0.35f, 0.45f));
    }

    public override bool CanHitPlayer(Player target) => Elapsed >= FireStartElapsed + 4 && Elapsed < CloseStartElapsed;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        int e = Elapsed;
        if (e < FireStartElapsed + 4 || e >= CloseStartElapsed)
            return false;

        // Само ядро гигантского глаза
        if (Vector2.Distance(targetHitbox.Center.ToVector2(), Projectile.Center) < 92f)
            return true;

        for (int k = 0; k < 4; k++)
        {
            float ang = Projectile.rotation + k * MathHelper.PiOver2;
            Vector2 end = Projectile.Center + ang.ToRotationVector2() * BeamLength;
            float cp = 0f;
            if (Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), Projectile.Center, end, 34f, ref cp))
                return true;
        }
        return false;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        SpriteBatch sb = Main.spriteBatch;
        Vector2 screenCenter = Projectile.Center - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;
        int e = Elapsed;

        float open = e < OpenTicks
            ? MathHelper.SmoothStep(0f, 1f, e / (float)(OpenTicks - 6))
            : (e >= CloseStartElapsed ? 1f - (e - CloseStartElapsed) / (float)CloseTicks : 1f);
        float alpha = Math.Clamp(open * 1.15f, 0f, 1f);
        if (alpha <= 0.01f)
            return false;

        bool firing = e >= FireStartElapsed && e < CloseStartElapsed;
        bool reversing = e >= ReverseStartElapsed && e < RightStartElapsed;

        Color obsidian = new(12, 2, 10);
        Color crimson = new(238, 22, 56);
        Color acidGreen = new(44, 238, 48);
        Color moltenGold = new(255, 202, 72);
        Color coreWhite = new(255, 248, 240);

        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D runeRing = EffectDrawing.DemonicRuneRing;
        Texture2D shock = EffectDrawing.SoftShockwaveRing;
        Texture2D ray = EffectDrawing.ElongatedNeedleRay;

        // 1. Огромный алхимический круг за Оком
        float sealRadius = MathHelper.Lerp(155f, 325f, open);
        sb.Draw(bloom, screenCenter, null, EffectDrawing.Surface(obsidian, 0.92f * alpha),
            0f, bloom.Size() * 0.5f, (sealRadius * 2.5f) / bloom.Width, SpriteEffects.None, 0f);
        EffectDrawing.DrawAccretionVortex(
            worldCenter: Projectile.Center,
            diameterPx: sealRadius * 2.25f,
            intensity: (reversing ? 1.55f : 1.05f) * alpha,
            suctionSpeed: reversing ? 7.5f : 4.2f,
            darkColor: obsidian,
            primaryColor: reversing ? coreWhite : crimson,
            coreColor: moltenGold
        );

        EffectDrawing.DrawSapphireRays(
            sb, screenCenter, sealRadius * 3.5f, Projectile.rotation * 0.7f,
            crimson, reversing ? coreWhite : moltenGold, coreWhite,
            (reversing ? 1.85f : 1.25f) * alpha, rayDensity: 1.45f, coreRadius: 0.18f
        );

        EffectDrawing.DrawDemonicHexSeal(
            sb, screenCenter, sealRadius, Projectile.rotation * 0.85f,
            intensity: 0.95f * alpha, primaryColor: reversing ? coreWhite : crimson, accentColor: moltenGold,
            blackOuterRing: false, includePentagram: true, transformMatrix: Main.GameViewMatrix.TransformationMatrix
        );

        sb.Draw(runeRing, screenCenter, null, EffectDrawing.Emission(moltenGold, 0.90f * alpha),
            -Projectile.rotation * 1.2f, runeRing.Size() * 0.5f, (sealRadius * 2.15f) / runeRing.Width, SpriteEffects.None, 0f);

        EffectDrawing.DrawRunicArc(
            sb, screenCenter, "ALL SEEING ", sealRadius * 1.18f,
            -time * 1.35f, 30f, 4.8f, obsidian, crimson, moltenGold, 0.94f * alpha, outwardRaysIntensity: 0.85f
        );

        // 2. Телеграф креста (0..33 тики)
        if (e < FireStartElapsed)
        {
            float t = e / (float)FireStartElapsed;
            float pulse = 0.70f + 0.30f * MathF.Sin(time * (16f + t * 32f));
            Vector2 rayOrigin = new(0f, ray.Height * 0.5f);

            for (int k = 0; k < 4; k++)
            {
                float ang = Projectile.rotation + k * MathHelper.PiOver2;
                Color col = k % 2 == 1 ? acidGreen : crimson;
                sb.Draw(ray, screenCenter, null, EffectDrawing.Emission(col, (0.35f + 0.60f * t) * pulse),
                    ang, rayOrigin, new Vector2(BeamLength / ray.Width, MathHelper.Lerp(10f, 32f, t * t) / ray.Height), SpriteEffects.None, 0f);
                sb.Draw(ray, screenCenter, null, EffectDrawing.Emission(coreWhite, (0.45f + 0.55f * t) * pulse),
                    ang, rayOrigin, new Vector2(BeamLength / ray.Width, MathHelper.Lerp(3f, 9f, t * t) / ray.Height), SpriteEffects.None, 0f);
            }
        }

        // 3. 4 массивных вращающихся fake-3D луча (чередование багрового и кислотного)
        if (firing)
        {
            float igniteEase = Math.Clamp((e - FireStartElapsed) / 8f, 0f, 1f);
            float snapPulse = reversing ? (0.76f + 0.24f * MathF.Sin(time * 52f)) : 1f;
            float curWidth = BeamWidth * igniteEase * snapPulse;

            

            for (int k = 0; k < 4; k++)
            {
                float ang = Projectile.rotation + k * MathHelper.PiOver2;
                bool green = k % 2 == 1;
                Color dark = green ? new(6, 26, 8) : new(20, 2, 8);
                Color primary = green ? acidGreen : crimson;
                Color core = green ? new(230, 255, 185) : new(255, 232, 236);

                EffectDrawing.DrawAlchemicalBeam(
                    sb: sb,
                    startWorld: Projectile.Center,
                    directionAngle: ang,
                    lengthPx: BeamLength,
                    widthPx: curWidth,
                    time: time,
                    seed: Projectile.whoAmI * 3.1f + k * 2.4f,
                    darkColor: dark,
                    primaryColor: primary,
                    coreColor: core,
                    opacity: alpha,
                    scrollSpeed: reversing ? 4.5f : 10.5f,
                    drawNozzleBloom: false
                );

                Vector2 endScreen = (Projectile.Center + ang.ToRotationVector2() * 1150f) - Main.screenPosition;
                EffectDrawing.DrawUltraHDLightningCluster(
                    sb, screenCenter, endScreen, time * 1.7f + k * 0.9f,
                    opacity: 0.85f * alpha, darkColor: dark, crimsonColor: reversing ? coreWhite : moltenGold, coreColor: core, sagPx: 0f
                );
            }
        }

        // 4. Колоссальное Око Конклава ПОВЕРХ начал всех 4 лучей
        int targetIdx = (int)Projectile.ai[0];
        float lookAng = (targetIdx >= 0 && targetIdx < Main.maxPlayers && Main.player[targetIdx].active)
            ? (Main.player[targetIdx].Center - Projectile.Center).ToRotation()
            : Projectile.rotation;

        float eyeSize = 420f * (reversing ? 1.14f : (1f + 0.035f * MathF.Sin(time * 18f)));
        EffectDrawing.DrawOccultWatcherEye(
            sb, screenCenter, eyeSize, lookAng,
            openProgress: open,
            chargeProgress: reversing ? 1f : (firing ? 0.85f : open * 0.7f),
            opacity: alpha,
            darkColor: obsidian,
            crimsonColor: reversing ? coreWhite : crimson,
            goldColor: moltenGold,
            coreColor: coreWhite
        );

        // Вспышка смены направления на зрачке
        if (reversing)
        {
            float revT = (e - ReverseStartElapsed) / (float)ReverseSnapTicks;
            sb.Draw(shock, screenCenter, null, EffectDrawing.Emission(coreWhite, (1f - revT) * 0.98f),
                Projectile.rotation, shock.Size() * 0.5f, MathHelper.Lerp(60f, 420f, revT) / shock.Width, SpriteEffects.None, 0f);
        }
        // Тройной ударный Shockwave от эпицентра взрыва при рождении Ока
        if (e < 34)
        {
            float blastT = e / 34f;
            for (int w = 0; w < 3; w++)
            {
                float wT = Math.Clamp((blastT - w * 0.10f) / 0.90f, 0f, 1f);
                if (wT <= 0f) continue;
                float wEase = 1f - MathF.Pow(1f - wT, 2.6f);
                float wFade = MathF.Pow(1f - wT, 1.35f);
                float diam = MathHelper.Lerp(90f, 1180f + w * 240f, wEase);
                Color col = w == 0 ? coreWhite : (w == 1 ? crimson : acidGreen);

                sb.Draw(shock, screenCenter, null, EffectDrawing.Emission(col, 0.96f * wFade),
                    Projectile.rotation + w, shock.Size() * 0.5f, diam / shock.Width, SpriteEffects.None, 0f);
            }
        }

        return false;
    }
}

/// <summary>
/// 10. Призрачные проекции босса в скрытой Фазе 2.5 (открывается при 6+ Axiom Orbs).
/// </summary>
public sealed class SunkenConclaveCloneProjectile : ModProjectile
{
    public override string Texture => "helluvia01/Content/Assets/NPCs/Bosses/MestarienMestari";

    public override void SetDefaults()
    {
        Projectile.width = 96;
        Projectile.height = 160;
        Projectile.hostile = false;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 840;
    }

    public override void AI()
    {
        int ownerIndex = (int)Projectile.ai[0];
        if (ownerIndex < 0 || ownerIndex >= Main.maxNPCs || !Main.npc[ownerIndex].active)
        {
            Projectile.Kill();
            return;
        }

        NPC boss = Main.npc[ownerIndex];
        float side = Projectile.ai[1];
        Vector2 targetPos = boss.Center + new Vector2(side * 460f, 180f + MathF.Sin(Projectile.timeLeft * 0.05f) * 90f);
        Projectile.Center = Vector2.Lerp(Projectile.Center, targetPos, 0.12f);

        if (Projectile.timeLeft % 75 == 35 && Main.netMode != NetmodeID.MultiplayerClient)
        {
            Player target = Main.player[boss.target];
            if (target.active)
            {
                Vector2 dir = (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitY);
                Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center, dir * 12f, ModContent.ProjectileType<GrandMasterArcaneNeedle>(), Projectile.damage, 0f, Main.myPlayer);
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Texture2D tex = TextureAssets.Projectile[Type].Value;
        int frameCount = Main.npcFrameCount[ModContent.NPCType<MestarienMestari>()];
        Rectangle frame = new(0, 0, tex.Width, tex.Height / Math.Max(1, frameCount));
        Vector2 origin = frame.Size() * 0.5f;

        EffectDrawing.DrawErosionDissolve(
            texture: tex,
            screenPos: Projectile.Center - Main.screenPosition,
            sourceRect: frame,
            baseTint: new Color(155, 45, 225) * 0.65f,
            rotation: 0f,
            origin: origin,
            scale: new Vector2(GrandMasterVisualProfile.Default.DrawScale),
            dissolveProgress: 0.42f,
            edgeColor: new Color(245, 22, 58),
            coreColor: new Color(255, 252, 250),
            noiseScale: 48f,
            effects: Projectile.ai[1] < 0 ? SpriteEffects.None : SpriteEffects.FlipHorizontally
        );

        return false;
    }
}
public sealed class GrandMasterArcaneNeedle : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.ShadowBeamHostile}";
   private bool IsCrimsonRetaliation => (int)MathF.Round(Projectile.ai[0]) == 1;
    private bool IsBallisticRain => (int)MathF.Round(Projectile.ai[0]) == 2;
    private bool IsCornerSlowVolley => (int)MathF.Round(Projectile.ai[0]) == 3;
    private bool _grazed;
    private const int HoverLaunchTick = 44; // ~0.73 сек левитации за боссом перед одновременным залпом
    private bool IsBossArcHover => Projectile.ai[1] > 0.5f;
    private int HoverBossIndex => (int)Projectile.ai[1] - 1;
    

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.TrailCacheLength[Type] = 10;
        ProjectileID.Sets.TrailingMode[Type] = 2;
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1200;
    }

    public override void SetDefaults()
    {
        Projectile.width = 22;
        Projectile.height = 22;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = 1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 240;
    }

    public override void AI()
    {
        if (Projectile.localAI[1] <= 0f)
        {
            float baseSpeed = Math.Max(4f, Projectile.velocity.Length());
            Projectile.localAI[1] = baseSpeed;
            Projectile.velocity = Projectile.velocity.SafeNormalize(Vector2.UnitX) * (baseSpeed * 0.28f);
        }
        if (IsCornerSlowVolley && Projectile.localAI[0] == 0f)
        {
            Vector2 c = Projectile.Center;
            Projectile.width = 15;
            Projectile.height = 15;
            Projectile.Center = c;
            Projectile.timeLeft = 360;
        }
        if (IsBallisticRain)
        {
            if (Projectile.localAI[0] == 0f)
            {
                Vector2 c = Projectile.Center;
                Projectile.width = 12;
                Projectile.height = 12;
                Projectile.Center = c;
                Projectile.timeLeft = 280;
            }

            Projectile.localAI[0]++;
            float gravity = Projectile.ai[2] > 0.04f ? Projectile.ai[2] : 0.13f;
            Projectile.velocity.Y = Math.Min(9.6f, Projectile.velocity.Y + gravity);
            Projectile.rotation = Projectile.velocity.ToRotation();

            if (!Main.dedServ && ((int)Projectile.localAI[0] + Projectile.whoAmI) % 12 == 0)
            {
                EffectDrawing.SpawnParallaxNeedleWave(
                    epicenterWorld: Projectile.Center,
                    count: 1,
                    minSpeed: 1.2f,
                    maxSpeed: 3.4f,
                    glowColor: new Color(255, 132, 38),
                    coreColor: new Color(255, 245, 210),
                    drag: 0.85f,
                    minLife: 9,
                    maxLife: 14,
                    lengthScale: 0.28f
                );
            }
            return;
        }
        if (IsBossArcHover)
        {
            Projectile.localAI[0]++;
            int hoverAge = (int)Projectile.localAI[0];
            int bossIdx = HoverBossIndex;

            if (bossIdx < 0 || bossIdx >= Main.maxNPCs || !Main.npc[bossIdx].active)
            {
                Projectile.Kill();
                return;
            }

            NPC boss = Main.npc[bossIdx];
            Player target = Main.player[boss.target];
            Vector2 toTarget = (target.active && !target.dead)
                ? (target.Center - boss.Center).SafeNormalize(Vector2.UnitY)
                : Vector2.UnitY;

            // Дуга за спиной босса: противоположно игроку + смещение по ai[2] (-1..+1)
            float behindAngle = toTarget.ToRotation() + MathHelper.Pi + Projectile.ai[2] * 1.15f;
            float arcRadius = 155f + MathF.Sin(hoverAge * 0.14f + Projectile.ai[2] * 3f) * 8f;
            Vector2 hoverPos = boss.Center + behindAngle.ToRotationVector2() * arcRadius;

            if (hoverAge < HoverLaunchTick)
            {
                Projectile.Center = Vector2.Lerp(Projectile.Center, hoverPos, 0.28f);
                Projectile.velocity = Vector2.Zero;
                if (target.active && !target.dead)
                    Projectile.rotation = (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitX).ToRotation();
                return;
            }

            // Одновременный срыв всей дуги в направление игрока
            Vector2 launchDir = (target.active && !target.dead)
                ? (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitX)
                : Projectile.rotation.ToRotationVector2();

            Projectile.ai[1] = 0f;         // Переходим в обычный режим ускоряющегося полёта
            Projectile.localAI[0] = 14f;   // Сразу в фазу рывка без повторной паузы
            Projectile.velocity = launchDir * (Projectile.localAI[1] * 0.65f);
            Projectile.rotation = launchDir.ToRotation();
            Projectile.netUpdate = true;

            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item105 with { Pitch = 0.35f, Volume = 0.55f }, Projectile.Center);
            return;
        }

        Projectile.localAI[0]++;
        float age = Projectile.localAI[0];
        float baseSpd = Projectile.localAI[1];
        float startSpeed = baseSpd * (IsCornerSlowVolley ? 0.30f : 0.28f);
        float surgeSpeed = baseSpd * (IsCornerSlowVolley ? 0.80f : 1.85f);
        float maxDriveSpeed = baseSpd * (IsCornerSlowVolley ? 0.94f : 2.95f);

        float currentSpeed;
        if (age <= 14f)
        {
            // Короткое окно на считывание направления
            currentSpeed = startSpeed;
        }
        else if (age <= 40f)
        {
            // Резкий рывок со старта
            float surgeT = (age - 14f) / 26f;
            currentSpeed = MathHelper.Lerp(startSpeed, surgeSpeed, surgeT * surgeT);
        }
        else
        {
            // Постоянный добор скорости до конца полёта
            float driveT = Math.Clamp((age - 40f) / 95f, 0f, 1f);
            currentSpeed = MathHelper.Lerp(surgeSpeed, maxDriveSpeed, driveT);
        }

        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        Projectile.velocity = dir * currentSpeed;
        Projectile.rotation = dir.ToRotation();
        Color waveGlow = IsCrimsonRetaliation ? new Color(245, 22, 58) : new Color(185, 72, 255);
        Color waveCore = IsCrimsonRetaliation ? new Color(255, 224, 228) : new Color(245, 228, 255);
        if (!Main.dedServ)
        {
            // Короткий выброс игл в момент перехода в рывок
            if ((int)age == 15)
            {
          
                EffectDrawing.SpawnParallaxNeedleWave(
                    epicenterWorld: Projectile.Center,
                    count: 3,
                    minSpeed: 3.5f,
                    maxSpeed: 7.5f,
                    glowColor: waveGlow,
                    coreColor: waveCore,
                    drag: 0.86f,
                    minLife: 12,
                    maxLife: 19,
                    lengthScale: 0.42f
                );
            }
            // Периодически срывающиеся со снаряда иглы во время быстрого полёта
            else if (age > 18f && ((int)age + Projectile.whoAmI * 3) % 9 == 0)
            {
                EffectDrawing.SpawnParallaxNeedleWave(
                    epicenterWorld: Projectile.Center - dir * 18f,
                    count: 1,
                    minSpeed: 2.2f,
                    maxSpeed: 5.4f,
                    glowColor: waveGlow,
                    coreColor: waveCore,
                    drag: 0.85f,
                    minLife: 11,
                    maxLife: 18,
                    lengthScale: 0.38f
                );
            }
        }

        if (!_grazed && Main.netMode != NetmodeID.Server)
        {
            Player local = Main.LocalPlayer;
            if (local.active && !local.dead && !Projectile.Hitbox.Intersects(local.Hitbox))
            {
                if (Vector2.DistanceSquared(local.Center, Projectile.Center) < 82f * 82f
                    && MestarienMestari.HasAnyPerk(local, "TunnelOfZealotryPerk", "TheMidasPact", "EdictOfZeroFrameMercyPerk", "GolgothasCadencePerk", "MarionetteOfThePaleHandPerk"))
                {
                    _grazed = true;
                    var orbPlayer = local.GetModPlayer<AxiomOrbPlayer>();
                    orbPlayer.ArcaneGrazeTimer = 180;
                    orbPlayer.ArcaneGrazeBonusDamage = Math.Min(0.28f, orbPlayer.ArcaneGrazeBonusDamage + 0.07f);
                }
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        SpriteBatch sb = Main.spriteBatch;
        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        Texture2D star = EffectDrawing.PointedStarRay;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D ring = EffectDrawing.SoftShockwaveRing;

        Vector2 diamondOrigin = diamond.Size() * 0.5f;

        bool crimson = IsCrimsonRetaliation;
        bool ballistic = IsBallisticRain;
        Color obsidian     = ballistic ? new(18, 4, 2)      : (crimson ? new(14, 2, 6)     : new(10, 2, 16));
        Color deepViolet   = ballistic ? new(188, 38, 18)   : (crimson ? new(135, 10, 26)  : new(96, 20, 172));
        Color brightViolet = ballistic ? new(255, 148, 36)  : (crimson ? new(245, 22, 58)  : new(188, 76, 255));
        Color lavenderCore = ballistic ? new(255, 248, 218) : (crimson ? new(255, 225, 228): new(246, 232, 255));

        float age = Projectile.localAI[0];
        float spawnT = Math.Clamp(age / 14f, 0f, 1f);
        float spawnEase = 1f - MathF.Pow(1f - spawnT, 3f);

        float baseSpd = Math.Max(4f, Projectile.localAI[1]);
        float normSpeed = Math.Clamp(Projectile.velocity.Length() / (baseSpd * 2.2f), 0.18f, 1f);

        Vector2 headPos = Projectile.Center - Main.screenPosition;
       float visualScale = ballistic ? 0.56f : (IsCornerSlowVolley ? 0.70f : 1f);
        float bodyLen = MathHelper.Lerp(64f, 148f, normSpeed) * MathHelper.Lerp(0.25f, 1f, spawnEase) * visualScale;
        float bodyThick = MathHelper.Lerp(32f, 22f, normSpeed) * MathHelper.Lerp(0.35f, 1f, spawnEase) * visualScale;
        // 0. Красная линия траектории (ярко читается на задержке 0..14 и плавно гаснет при разгоне до 36 тика)
        if (age < 166f && !ballistic && !IsCornerSlowVolley)
        {
            float lineFadeIn = Math.Clamp(age / 5f, 0f, 1f);
            float surgeFade = (IsBossArcHover || age <= 14f) ? 1f : 1f - Math.Clamp((age - 14f) / 22f, 0f, 1f);
            float lineAlpha = lineFadeIn * surgeFade * surgeFade;

            if (lineAlpha > 0.01f)
            {
                Texture2D ray = EffectDrawing.ElongatedNeedleRay;
                Vector2 rayOrigin = new(0f, ray.Height * 0.5f);
                float lineLength = MathHelper.Lerp(320f, 1350f, spawnEase);
                float lineThick = MathHelper.Lerp(6.5f, 2.0f, 1f - surgeFade);

                sb.Draw(
                    ray,
                    headPos,
                    null,
                    EffectDrawing.Emission(new Color(245, 22, 58), 0.55f * lineAlpha),
                    Projectile.rotation,
                    rayOrigin,
                    new Vector2(lineLength / ray.Width, (lineThick * 2.1f) / ray.Height),
                    SpriteEffects.None,
                    0f
                );
                sb.Draw(
                    ray,
                    headPos,
                    null,
                    EffectDrawing.Emission(new Color(255, 165, 175), 0.78f * lineAlpha),
                    Projectile.rotation,
                    rayOrigin,
                    new Vector2(lineLength / ray.Width, lineThick / ray.Height),
                    SpriteEffects.None,
                    0f
                );
            }
        }

        // 1. Эффект материализации при появлении (0..14 тиков)
        if (spawnT < 1f)
        {
            float popFade = 1f - spawnT;
            float ringDiam = MathHelper.Lerp(78f, 14f, spawnEase);
            sb.Draw(ring, headPos, null, EffectDrawing.Emission(brightViolet, 0.90f * popFade),
                Projectile.rotation, ring.Size() * 0.5f, ringDiam / ring.Width, SpriteEffects.None, 0f);
            EffectDrawing.DrawSharpCrossFlare(
                screenPos: headPos,
                forwardRotation: Projectile.rotation,
                progress: spawnT,
                maxLengthPx: 92f,
                maxThicknessPx: 14f,
                darkColor: obsidian,
                glowColor: brightViolet,
                coreColor: lavenderCore,
                opacity: popFade,
                crossRatio: 0.78f
            );
        }

        // 2. Сужающийся обсидианово-фиолетовый шлейф
        for (int i = Projectile.oldPos.Length - 1; i >= 1; i--)
        {
            if (Projectile.oldPos[i] == Vector2.Zero)
                continue;

            float t = 1f - i / (float)Projectile.oldPos.Length;
            Vector2 trailPos = Projectile.oldPos[i] + Projectile.Size * 0.5f - Main.screenPosition;
            float len = MathHelper.Lerp(30f, 98f, t) * Math.Max(0.4f, normSpeed) * spawnEase * visualScale;
            float thick = MathHelper.Lerp(5f, 24f, t) * spawnEase * visualScale;

            sb.Draw(diamond, trailPos, null, EffectDrawing.Surface(obsidian, 0.60f * t * t),
                Projectile.oldRot[i], diamondOrigin, new Vector2((len * 1.06f) / diamond.Width, (thick * 1.35f) / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, trailPos, null, EffectDrawing.Emission(deepViolet, 0.58f * t * t),
                Projectile.oldRot[i], diamondOrigin, new Vector2(len / diamond.Width, thick / diamond.Height), SpriteEffects.None, 0f);
        }

        // 3. Ромбовидное тело дротика
        Vector2 bodyScale = new(bodyLen / diamond.Width, bodyThick / diamond.Height);

        sb.Draw(bloom, headPos, null, EffectDrawing.Emission(deepViolet, 0.58f * spawnEase), 0f, bloom.Size() * 0.5f, (80f * visualScale) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(diamond, headPos, null, EffectDrawing.Surface(obsidian, 0.96f * spawnEase), Projectile.rotation, diamondOrigin, bodyScale * new Vector2(1.12f, 1.62f), SpriteEffects.None, 0f);
        sb.Draw(diamond, headPos, null, EffectDrawing.Emission(brightViolet, 1.0f * spawnEase), Projectile.rotation, diamondOrigin, bodyScale, SpriteEffects.None, 0f);
        sb.Draw(diamond, headPos, null, EffectDrawing.Surface(obsidian, 0.62f * spawnEase), Projectile.rotation, diamondOrigin, bodyScale * new Vector2(0.84f, 0.56f), SpriteEffects.None, 0f);
        sb.Draw(diamond, headPos, null, EffectDrawing.Emission(lavenderCore, 0.98f * spawnEase), Projectile.rotation, diamondOrigin, bodyScale * new Vector2(0.74f, 0.30f), SpriteEffects.None, 0f);

        // 4. Поперечная искра на «гарде»
        float glintScale = MathHelper.Lerp(1.3f, 0.85f, normSpeed) * spawnEase * visualScale;
        sb.Draw(star, headPos, null, EffectDrawing.Emission(brightViolet, 0.92f), Projectile.rotation + MathHelper.PiOver2,
            star.Size() * 0.5f, new Vector2((54f * glintScale) / star.Width, (14f * glintScale) / star.Height), SpriteEffects.None, 0f);
        sb.Draw(star, headPos, null, EffectDrawing.Emission(lavenderCore, 0.88f), Projectile.rotation + MathHelper.PiOver2,
            star.Size() * 0.5f, new Vector2((34f * glintScale) / star.Width, (6f * glintScale) / star.Height), SpriteEffects.None, 0f);

        return false;
    }
}
/// <summary>
/// Noita-фаербол с ограниченной скоростью доворота (можно обмансить) и таймером детонации.
/// Взрыв вызывает ударную волну, локальный warp и обратный fisheye.
/// </summary>
public sealed class GrandMasterAlchemicalFireball : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.ShadowBeamHostile}";
    private bool IsColossal => Projectile.ai[2] >= 100f;
    private int TelegraphTicks => IsColossal ? 115 : (IsCircleScatter ? 55 : 80);
    private bool IsCircleScatter => Projectile.ai[1] < 0f;
    private float BlastRadius => IsColossal ? 485f : (IsCircleScatter ? 195f : 262f);
    private float OrbRatio => Math.Clamp((IsColossal ? Projectile.ai[2] - 100f : Projectile.ai[2]) / 12f, 0f, 1f);
    private int SpawnChargeTicks => IsColossal ? 52 : (IsCircleScatter ? 12 : 34);
    private const float ColossalSafeHalfAngle = 0.38f; // ~±22° (44° чистый клин)
    private float _safeWedgeAngle;
    private bool _safeWedgeLocked;
    
    private Vector2 _launchVelocity;
    private bool _launched;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.TrailCacheLength[Type] = 11;
        ProjectileID.Sets.TrailingMode[Type] = 2;
    }

    public override void SetDefaults()
    {
        Projectile.width = 42;
        Projectile.height = 42;
        Projectile.hostile = false;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 180;
    }

    public override void AI()
    {
        if (Projectile.localAI[0] == 0f)
        {
            Projectile.localAI[0] = 1f;
            int rawFuse = (int)MathF.Abs(Projectile.ai[1]);
            Projectile.timeLeft = rawFuse > 20 ? rawFuse : 145;
            
        }
        if (!_launched)
        {
            if (_launchVelocity == Vector2.Zero)
                _launchVelocity = Projectile.velocity;

            Projectile.localAI[1]++;
            int chargeTicks = SpawnChargeTicks;
            Projectile.velocity = Vector2.Zero;
            Projectile.rotation += 0.24f;

            // Слетающиеся к центру искры
            if (!Main.dedServ)
            {
                int dustPerTick = IsCircleScatter ? 1 : 3;
                float pullR = IsCircleScatter ? 88f : 138f;
                for (int i = 0; i < dustPerTick; i++)
                {
                    Vector2 offset = Main.rand.NextVector2CircularEdge(pullR, pullR) * Main.rand.NextFloat(0.65f, 1.1f);
                    int type = Main.rand.NextBool(3) ? DustID.CrimsonTorch : DustID.Torch;
                    Dust d = Dust.NewDustPerfect(Projectile.Center + offset, type, -offset / 11f, Alpha: 40, Scale: Main.rand.NextFloat(1.3f, 2.2f));
                    d.noGravity = true;
                }
            }

            // Очищаем кэш шлейфа, пока шар заряжается на месте
            Array.Clear(Projectile.oldPos);

            if (Projectile.localAI[1] >= chargeTicks)
            {
                _launched = true;
                Projectile.velocity = _launchVelocity;
                float launchRot = _launchVelocity.SafeNormalize(Vector2.UnitY).ToRotation();
                Vector2 backDir = -_launchVelocity.SafeNormalize(Vector2.UnitY);

                if (Main.netMode != NetmodeID.MultiplayerClient)
                {
                    GrandMasterTransientVfx.SpawnFireballLaunchRecoil(
                        Projectile.GetSource_FromThis(),
                        Projectile.Center,
                        launchRot,
                        scale: IsCircleScatter ? 0.68f : 1.08f
                    );
                }

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item74 with { Pitch = IsCircleScatter ? 0.3f : -0.1f, Volume = 0.9f }, Projectile.Center);
                    int burstDust = IsCircleScatter ? 10 : 28;
                    for (int i = 0; i < burstDust; i++)
                    {
                        Vector2 dir = backDir.RotatedByRandom(0.72f);
                        float spd = Main.rand.NextFloat(5.5f, IsCircleScatter ? 12f : 19f);
                        int type = i % 3 == 0 ? DustID.GoldFlame : DustID.Torch;
                        Dust d = Dust.NewDustPerfect(Projectile.Center, type, dir * spd, Alpha: 30, Scale: Main.rand.NextFloat(1.5f, 2.6f));
                        d.noGravity = true;
                    }
                }

                if (!IsCircleScatter)
                    MestarienMestari.PulseCamera(Projectile.Center, backDir, 6f, 9f, 10);
            }
            // Плотный гравитационный warp под огромным фаерболом — стягивает пространство вокруг себя
        if (IsColossal && !Main.dedServ)
        {
            float chargeRamp = Projectile.timeLeft <= TelegraphTicks
                ? 1f - Projectile.timeLeft / (float)TelegraphTicks
                : 0f;
            float curve = chargeRamp * chargeRamp;
            ScreenPostProcessSystem.RequestFocusWarp(
                worldCenter: Projectile.Center,
                strength: MathHelper.Lerp(0.24f, 0.58f, curve),
                powerScale: MathHelper.Lerp(0.14f, 0.28f, curve),
                maxRadius: MathHelper.Lerp(0.24f, 0.40f, curve),
                chroma: MathHelper.Lerp(0.0025f, 0.006f, curve),
                rise: 0.35f,
                fall: 0.12f
            );
        }

            return;
        }
        // Плотный гравитационный warp под огромным фаерболом — стягивает пространство вокруг себя
        if (IsColossal && !Main.dedServ)
        {
            float chargeRamp = Projectile.timeLeft <= TelegraphTicks
                ? 1f - Projectile.timeLeft / (float)TelegraphTicks
                : 0f;
            float curve = chargeRamp * chargeRamp;
            ScreenPostProcessSystem.RequestFocusWarp(
                worldCenter: Projectile.Center,
                strength: MathHelper.Lerp(0.24f, 0.58f, curve),
                powerScale: MathHelper.Lerp(0.14f, 0.28f, curve),
                maxRadius: MathHelper.Lerp(0.24f, 0.40f, curve),
                chroma: MathHelper.Lerp(0.0025f, 0.006f, curve),
                rise: 0.35f,
                fall: 0.12f
            );
        }

        Projectile.rotation += 0.18f;
        bool telegraphing = Projectile.timeLeft <= TelegraphTicks;
        if (IsColossal && telegraphing && !_safeWedgeLocked)
        {
            _safeWedgeLocked = true;
            int tIdx = (int)Projectile.ai[0];
            float toPlayerAng = (tIdx >= 0 && tIdx < Main.maxPlayers && Main.player[tIdx].active)
                ? (Main.player[tIdx].Center - Projectile.Center).ToRotation()
                : Main.rand.NextFloat(MathHelper.TwoPi);
            // Смещаем на 35..65° в случайную сторону от игрока — всегда достижимо, но требует маневра
            float sideSign = Main.rand.NextBool() ? 1f : -1f;
            _safeWedgeAngle = MathHelper.WrapAngle(toPlayerAng + sideSign * Main.rand.NextFloat(0.62f, 1.15f));
        }


        if (IsCircleScatter)
        {
            Projectile.velocity *= 0.93f;
        }
        else if (!telegraphing)
        {
            
            int targetIdx = (int)Projectile.ai[0];
            if (targetIdx >= 0 && targetIdx < Main.maxPlayers)
            {
                Player target = Main.player[targetIdx];
                if (target.active && !target.dead)
                {
                    Vector2 toTarget = target.Center - Projectile.Center;
                    if (toTarget.Length() > 95f)
                    {
                        float desiredAngle = toTarget.ToRotation();
                        float currentAngle = Projectile.velocity.ToRotation();
                        float maxTurn = MathHelper.Lerp(0.056f, 0.082f, OrbRatio) * (IsColossal ? 0.62f : 1f);
                        float delta = MathHelper.Clamp(MathHelper.WrapAngle(desiredAngle - currentAngle), -maxTurn, maxTurn);
                        float targetSpeed = MathHelper.Lerp(11.8f, 14.5f, OrbRatio) * (IsColossal ? 0.78f : 1f);
                        float speed = MathHelper.Lerp(Projectile.velocity.Length(), targetSpeed, 0.06f);
                        
                        Projectile.velocity = (currentAngle + delta).ToRotationVector2() * speed;
                    }
                }
            }
        }
        else
        {
            Projectile.velocity *= 0.91f;
        }

        if (!Main.dedServ)
        {
            Dust d = Dust.NewDustPerfect(
                Projectile.Center + Main.rand.NextVector2Circular(18f, 18f),
                Main.rand.NextBool() ? DustID.Torch : DustID.CrimsonTorch,
                -Projectile.velocity * 0.28f,
                Scale: Main.rand.NextFloat(1.6f, 2.5f)
            );
            d.noGravity = true;
        }

        Lighting.AddLight(Projectile.Center, new Vector3(1.35f, 0.48f, 0.18f));

        if (Projectile.timeLeft == 1)
            Detonate();
    }

    private void Detonate()
    {
        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.32f, Volume = 1.15f }, Projectile.Center);
            ScreenPostProcessSystem.RequestWorldSpaceWarp(Projectile.Center, strength: IsColossal ? 1.35f : 0.85f, powerScale: IsColossal ? 0.46f : 0.30f, maxRadius: IsColossal ? 0.92f : 0.68f, chroma: IsColossal ? 0.012f : 0.007f);
            ScreenPostProcessSystem.TriggerFisheye(Projectile.Center, strength: IsColossal ? -0.52f : -0.36f, radius: IsColossal ? 1.12f : 0.90f, decay: IsColossal ? 0.08f : 0.10f);
            ScreenPostProcessSystem.RequestSoftScreenFlash(new Color(255, 110, 38), peakAlpha: IsColossal ? 0.52f : 0.36f, fadeInTicks: 2, fadeOutTicks: IsColossal ? 30 : 22, worldCenter: Projectile.Center);
            ScreenPostProcessSystem.AddScorchCrack(Projectile.Center, scale: IsColossal ? 3.2f : 1.75f);
            if (IsColossal)
            {
                ScreenPostProcessSystem.TriggerNuclearBw(
                    worldCenter: Projectile.Center,
                    strength: 1.0f,
                    contrast: 6.4f,
                    flashBoost: 0.34f,
                    decay: 0.08f
                );
                ScreenPostProcessSystem.TriggerPixelSort(
                    worldCenter: Projectile.Center,
                    strength: 1.0f,
                    angle: Main.rand.NextFloat(-0.45f, 0.45f),
                    threshold: 0.10f,
                    streakLength: 0.30f,
                    decay: 0.08f
                );
            }
        }

        EffectDrawing.SpawnParallaxNeedleWave(Projectile.Center, IsColossal ? 52 : 28, 11f, IsColossal ? 34f : 25f, new Color(255, 110, 30), new Color(255, 248, 220), lengthScale: IsColossal ? 1.75f : 1.35f);
        MestarienMestari.PulseCamera(Projectile.Center, Vector2.UnitY, IsColossal ? 25f : 17f, 15f, IsColossal ? 34 : 24);

      if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            GrandMasterTransientVfx.SpawnFireballBlast(Projectile.GetSource_FromThis(), Projectile.Center, BlastRadius);

            if (IsCircleScatter)
            {
                int miniCount = Projectile.ai[2] >= 8f ? 3 : 2;
                for (int i = 0; i < miniCount; i++)
                {
                    Vector2 popDir = (i * (MathHelper.TwoPi / miniCount) + Projectile.rotation).ToRotationVector2();
                    Projectile.NewProjectile(
                        Projectile.GetSource_FromThis(),
                        Projectile.Center,
                        popDir * 6.5f,
                        ModContent.ProjectileType<GrandMasterMiniFireball>(),
                        Math.Max(18, (int)(Projectile.damage * 0.85f)),
                        0f,
                        Main.myPlayer,
                        ai0: Projectile.ai[0],
                        ai1: Projectile.ai[2]
                    );
                }
            }
        }

        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player p = Main.player[i];
            if (!p.active || p.dead || Vector2.Distance(p.Center, Projectile.Center) > BlastRadius)
                continue;

            // Внутри безопасного сектора ColossalFireball урон не проходит
            if (IsColossal && _safeWedgeLocked)
            {
                float playerAng = (p.Center - Projectile.Center).ToRotation();
                if (MathF.Abs(MathHelper.WrapAngle(playerAng - _safeWedgeAngle)) <= ColossalSafeHalfAngle)
                    continue;
            }

            if (p.whoAmI == Main.myPlayer)
            {
                p.Hurt(
                    Terraria.DataStructures.PlayerDeathReason.ByProjectile(p.whoAmI, Projectile.whoAmI),
                    Projectile.damage * 2,
                    Math.Sign(p.Center.X - Projectile.Center.X)
                );
                p.AddBuff(BuffID.OnFire3, 240);
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        SpriteBatch sb = Main.spriteBatch;
        Vector2 screenPos = Projectile.Center - Main.screenPosition;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        float time = Main.GlobalTimeWrappedHourly;

        Color crust = new(34, 4, 8);
        Color crimson = new(225, 26, 36);
        Color magma = new(255, 112, 24);
        Color core = new(255, 248, 212);

        int teleTicks = TelegraphTicks;
        float chargeT = Projectile.timeLeft <= teleTicks ? 1f - Projectile.timeLeft / (float)teleTicks : 0f;
        float baseDiam = IsColossal ? 235f : (IsCircleScatter ? 92f : 118f);
        float swell = 1f + chargeT * 0.42f;
        float spawnT = _launched ? 1f : Math.Clamp(Projectile.localAI[1] / SpawnChargeTicks, 0f, 1f);
        float spawnEase = 1f - MathF.Pow(1f - spawnT, 2.4f);
        float currentDiam = baseDiam * swell * MathHelper.Lerp(0.08f, 1f, spawnEase);

        // 1. Плавный кометный хвост пламени (сужается по всей длине и гаснет при торможении)
        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        Texture2D swirl = EffectDrawing.SoftVortexSwirl;
        float speedFade = Math.Clamp(Projectile.velocity.Length() / 6.5f, 0f, 1f);
        Vector2 halfSize = Projectile.Size * 0.5f;

        if (speedFade > 0.02f)
        {
            int count = Projectile.oldPos.Length;
            for (int i = count - 1; i >= 1; i--)
            {
                if (Projectile.oldPos[i] == Vector2.Zero)
                    continue;

                float t = 1f - i / (float)count; // 0 = кончик хвоста, 1 = у самой планеты
                float widthT = MathF.Pow(t, 1.35f);
                float alphaT = t * t * speedFade;

                Vector2 prevWorld = Projectile.oldPos[i - 1] == Vector2.Zero
                    ? Projectile.Center
                    : Projectile.oldPos[i - 1] + halfSize;
                Vector2 curWorld = Projectile.oldPos[i] + halfSize;
                Vector2 delta = prevWorld - curWorld;
                float segLen = delta.Length();
                float rot = segLen > 0.1f ? delta.ToRotation() : Projectile.velocity.ToRotation();
                Vector2 drawPos = curWorld - Main.screenPosition;

                Color outerCol = Color.Lerp(crimson, magma, t);

                // Мягкий внешний факел
                sb.Draw(
                    bloom,
                    drawPos,
                    null,
                    EffectDrawing.Emission(outerCol, 0.42f * alphaT),
                    0f,
                    bloom.Size() * 0.5f,
                    (currentDiam * 1.08f * widthT) / bloom.Width,
                    SpriteEffects.None,
                    0f
                );

                // Редкие завихрения плазмы внутри шлейфа
                if (i % 2 == 0)
                {
                    sb.Draw(
                        swirl,
                        drawPos,
                        null,
                        EffectDrawing.Emission(magma, 0.34f * alphaT),
                        time * 6f + i * 0.7f,
                        swirl.Size() * 0.5f,
                        (currentDiam * 0.78f * widthT) / swirl.Width,
                        SpriteEffects.None,
                        0f
                    );
                }

                // Острый внутренний язык пламени, вытянутый вдоль движения
                if (segLen > 0.5f)
                {
                    float stretch = Math.Max(segLen * 3.2f, currentDiam * 0.38f * widthT);
                    float thick = currentDiam * 0.46f * widthT;
                    sb.Draw(
                        diamond,
                        drawPos,
                        null,
                        EffectDrawing.Emission(Color.Lerp(magma, core, t * t), 0.58f * alphaT),
                        rot,
                        diamond.Size() * 0.5f,
                        new Vector2(stretch / diamond.Width, thick / diamond.Height),
                        SpriteEffects.None,
                        0f
                    );
                }
            }
        }

        // 2. Длинный читаемый телеграф зоны взрыва
        if (chargeT > 0f)
        {
            float fillDiam = BlastRadius * 2f * chargeT;
            sb.Draw(bloom, screenPos, null, EffectDrawing.Emission(crimson, 0.20f + 0.26f * chargeT),
                0f, bloom.Size() * 0.5f, fillDiam / bloom.Width, SpriteEffects.None, 0f);

            EffectDrawing.DrawExactHazardRing(
                sb: sb,
                worldCenter: Projectile.Center,
                radiusPx: BlastRadius,
                halfThicknessPx: 4.5f,
                rotation: Projectile.rotation * 0.35f,
                alpha: 0.48f + 0.48f * chargeT,
                armed: chargeT > 0.78f,
                darkColor: crust,
                primaryColor: magma,
                accentColor: core
            );

            EffectDrawing.DrawExactHazardRing(
                sb: sb,
                worldCenter: Projectile.Center,
                radiusPx: Math.Max(8f, BlastRadius * chargeT),
                halfThicknessPx: 2.8f,
                rotation: -Projectile.rotation * 0.5f,
                alpha: 0.35f + 0.55f * chargeT,
                armed: false,
                darkColor: crust,
                primaryColor: core,
                accentColor: magma
            );
            if (IsColossal && _safeWedgeLocked)
            {
                Texture2D ray = EffectDrawing.ElongatedNeedleRay;
                Vector2 rayOrigin = new(0f, ray.Height * 0.5f);
                Color safeCyan = new(95, 235, 255);
                Color safeWhite = new(235, 252, 255);
                float wedgePulse = 0.78f + 0.22f * MathF.Sin(time * 24f);

                // Две резкие голубо-белые границы безопасного сектора от центра до края взрыва
                for (int s = -1; s <= 1; s += 2)
                {
                    float edgeAng = _safeWedgeAngle + s * ColossalSafeHalfAngle;
                    sb.Draw(ray, screenPos, null, EffectDrawing.Emission(safeCyan, (0.55f + 0.45f * chargeT) * wedgePulse),
                        edgeAng, rayOrigin, new Vector2(BlastRadius / ray.Width, 14f / ray.Height), SpriteEffects.None, 0f);
                    sb.Draw(ray, screenPos, null, EffectDrawing.Emission(safeWhite, 0.95f * wedgePulse),
                        edgeAng, rayOrigin, new Vector2(BlastRadius / ray.Width, 4.5f / ray.Height), SpriteEffects.None, 0f);
                }

                // Мягкая голубая подсветка внутри безопасного клина (3 веерных луча)
                for (int f = -1; f <= 1; f++)
                {
                    float fillAng = _safeWedgeAngle + f * (ColossalSafeHalfAngle * 0.48f);
                    sb.Draw(ray, screenPos, null, EffectDrawing.Emission(safeCyan, (0.16f + 0.14f * chargeT) * wedgePulse),
                        fillAng, rayOrigin, new Vector2(BlastRadius / ray.Width, (BlastRadius * 0.28f) / ray.Height), SpriteEffects.None, 0f);
                }

                EffectDrawing.DrawRunicArc(
                    sb: sb,
                    screenCenter: screenPos,
                    word: "SAFE ",
                    radiusPx: BlastRadius * 0.62f,
                    centerAngle: _safeWedgeAngle,
                    glyphSizePx: 22f,
                    thicknessPx: 3.4f,
                    darkColor: new Color(6, 18, 32),
                    glowColor: safeCyan,
                    coreColor: safeWhite,
                    opacity: (0.65f + 0.35f * chargeT) * wedgePulse
                );
            }
        }
        // 2b. Стягивание пространства под огромным фаерболом
        if (IsColossal)
        {
            EffectDrawing.DrawAccretionVortex(
                worldCenter: Projectile.Center,
                diameterPx: currentDiam * (1.85f + chargeT * 0.55f),
                intensity: 1.35f + chargeT * 0.85f,
                suctionSpeed: 6.4f + chargeT * 6.5f,
                darkColor: crust,
                primaryColor: crimson,
                coreColor: magma
            );

            EffectDrawing.DrawVortexSuctionArms(
                sb: sb,
                centerScreen: screenPos,
                time: time * (4.5f + chargeT * 4.5f) + Projectile.whoAmI,
                armCount: 6,
                outerRadiusPx: currentDiam * (1.15f + chargeT * 0.35f),
                innerRadiusPx: currentDiam * 0.25f,
                twistRadians: 3.1f,
                maxThicknessPx: 9.5f,
                darkColor: crust,
                glowColor: magma,
                coreColor: core,
                opacity: 0.92f
            );
        }

        // 3. RadialRays солнечной короны за планетой
        EffectDrawing.DrawSapphireRays(
            sb: sb,
            screenPos: screenPos,
            diameterPx: currentDiam * (2.35f + chargeT * 0.85f),
            rotation: time * 1.15f + Projectile.whoAmI,
            outerColor: crimson,
            innerColor: magma,
            coreColor: core,
            intensity: 0.92f + chargeT * 0.65f,
            rayDensity: 1.35f,
            coreRadius: 0.22f
        );

        // 4. Круглая пылающая планета (SolarPlanetFireball.fx)
        EffectDrawing.DrawSolarPlanetSphere(
            sb: sb,
            worldCenter: Projectile.Center,
            diameterPx: currentDiam,
            charge: chargeT,
            seed: Projectile.whoAmI * 2.71f,
            crustColor: crust,
            magmaColor: magma,
            coreColor: core,
            opacity: 1f
        );
        if (!_launched)
        {
            Texture2D ring = EffectDrawing.SoftShockwaveRing;
            Texture2D needle = EffectDrawing.ElongatedNeedleRay;
            Vector2 needleOrigin = new(0f, needle.Height * 0.5f);
            float implosionFade = MathF.Sin(spawnT * MathHelper.Pi);

            float ringDiam = MathHelper.Lerp(baseDiam * 2.45f, baseDiam * 0.55f, spawnEase);
            sb.Draw(ring, screenPos, null, EffectDrawing.Emission(magma, 0.88f * implosionFade),
                -time * 4f, ring.Size() * 0.5f, ringDiam / ring.Width, SpriteEffects.None, 0f);

            int needleCount = IsCircleScatter ? 6 : 12;
            for (int i = 0; i < needleCount; i++)
            {
                float phase = (spawnT * 1.45f + i / (float)needleCount) % 1f;
                float ang = i * (MathHelper.TwoPi / needleCount) + Projectile.whoAmI * 1.3f + time * 1.4f;
                float dist = MathHelper.Lerp(baseDiam * 1.65f, 10f, phase * phase);
                Vector2 pos = screenPos + ang.ToRotationVector2() * dist;
                float inwardRot = ang + MathHelper.Pi;
                float nAlpha = MathF.Sin(phase * MathHelper.Pi) * (0.5f + 0.5f * spawnT);

                sb.Draw(needle, pos, null, EffectDrawing.Emission(magma, 0.92f * nAlpha),
                    inwardRot, needleOrigin, new Vector2(58f / needle.Width, 9f / needle.Height), SpriteEffects.None, 0f);
                sb.Draw(needle, pos, null, EffectDrawing.Emission(core, 0.95f * nAlpha),
                    inwardRot, needleOrigin, new Vector2(40f / needle.Width, 3.8f / needle.Height), SpriteEffects.None, 0f);
            }
        }

        return false;
    }
}
/// <summary>
/// Малый фаербол из атаки FireballCircle: быстро наводится 22 тика, затем фиксирует вектор и срывается в рывок.
/// Если игрок двигается — пролетает мимо; если стоит или идёт медленно — накрывает.
/// </summary>
public sealed class GrandMasterMiniFireball : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.ShadowBeamHostile}";

    private const int LockTicks = 22;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.TrailCacheLength[Type] = 20;
        ProjectileID.Sets.TrailingMode[Type] = 2;
    }

    public override void SetDefaults()
    {
        Projectile.width = 18;
        Projectile.height = 18;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = 1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 170;
    }

    public override void AI()
    {
        Projectile.localAI[0]++;
        int age = (int)Projectile.localAI[0];
        float orbRatio = Math.Clamp(Projectile.ai[1] / 12f, 0f, 1f);

        if (age < LockTicks)
        {
            Projectile.velocity *= 0.86f;
            int targetIdx = (int)Projectile.ai[0];
            if (targetIdx >= 0 && targetIdx < Main.maxPlayers && Main.player[targetIdx].active)
            {
                Vector2 toTarget = (Main.player[targetIdx].Center - Projectile.Center).SafeNormalize(Vector2.UnitX);
                Projectile.rotation = toTarget.ToRotation();
            }
        }
        else if (age == LockTicks)
        {
            Vector2 dir = Projectile.rotation.ToRotationVector2();
            float dashSpeed = MathHelper.Lerp(24.5f, 29.5f, orbRatio);
            Projectile.velocity = dir * dashSpeed;

            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item20 with { Pitch = 0.45f, Volume = 0.65f }, Projectile.Center);
        }
        else
        {
            Projectile.rotation = Projectile.velocity.ToRotation();
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        SpriteBatch sb = Main.spriteBatch;
        Vector2 screenPos = Projectile.Center - Main.screenPosition;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        Color crimson = new(240, 32, 42);
        Color magma = new(255, 132, 32);
        Color core = new(255, 250, 220);

        bool locked = Projectile.localAI[0] >= LockTicks;

        for (int i = Projectile.oldPos.Length - 1; i >= 1; i--)
        {
            if (Projectile.oldPos[i] == Vector2.Zero)
                continue;
            float t = 1f - i / (float)Projectile.oldPos.Length;
            Vector2 pos = Projectile.oldPos[i] + Projectile.Size * 0.5f - Main.screenPosition;
            sb.Draw(bloom, pos, null, EffectDrawing.Emission(Color.Lerp(crimson, magma, t), 0.58f * t * t),
                0f, bloom.Size() * 0.5f, (34f * t) / bloom.Width, SpriteEffects.None, 0f);
        }

        // Короткая линия прицеливания перед рывком
        if (!locked)
        {
            Vector2 endScreen = screenPos + Projectile.rotation.ToRotationVector2() * 140f;
            Vector2 diff = endScreen - screenPos;
            sb.Draw(diamond, (screenPos + endScreen) * 0.5f, null, EffectDrawing.Emission(magma, 0.32f),
                Projectile.rotation, diamond.Size() * 0.5f, new Vector2(diff.Length() / diamond.Width, 3f / diamond.Height), SpriteEffects.None, 0f);
        }

        float len = locked ? 58f : 30f;
        float thick = locked ? 18f : 24f;
        sb.Draw(bloom, screenPos, null, EffectDrawing.Emission(crimson, 0.85f), 0f, bloom.Size() * 0.5f, 46f / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(diamond, screenPos, null, EffectDrawing.Emission(magma, 0.98f), Projectile.rotation, diamond.Size() * 0.5f, new Vector2(len / diamond.Width, thick / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, screenPos, null, EffectDrawing.Emission(core, 1.0f), Projectile.rotation, diamond.Size() * 0.5f, new Vector2((len * 0.65f) / diamond.Width, (thick * 0.42f) / diamond.Height), SpriteEffects.None, 0f);
        return false;
    }
}

/// <summary>
/// Концентрическое алхимическое кольцо перехода во 2-ю фазу.
/// Наносит урон только при касании самого обода (внутри коридора между кольцами безопасно).
/// ai[0] = boss whoAmI, ai[1] = radiusPx, ai[2] = ring index (0..3).
/// </summary>
public sealed class AlchemicalHazardRingProjectile : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.ShadowBeamHostile}";

    private const int TotalDuration = 900; // 15 секунд
    private const int TelegraphTicks = 60;
    private const float RingHalfThickness = 15f;

    public override void SetDefaults()
    {
        Projectile.width = 16;
        Projectile.height = 16;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = TotalDuration;
    }

    public override void AI()
    {
        int ownerIdx = (int)Projectile.ai[0];
        if (ownerIdx < 0 || ownerIdx >= Main.maxNPCs || !Main.npc[ownerIdx].active)
        {
            Projectile.Kill();
            return;
        }

        Projectile.Center = Main.npc[ownerIdx].Center;
        float dir = ((int)Projectile.ai[2] % 2 == 0) ? 1f : -1f;
        Projectile.rotation += dir * (0.016f - Projectile.ai[2] * 0.002f);
    }

    public override bool CanHitPlayer(Player target)
    {
        int elapsed = TotalDuration - Projectile.timeLeft;
        return elapsed >= TelegraphTicks && Projectile.timeLeft > 20;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Vector2 playerCenter = targetHitbox.Center.ToVector2();
        float playerRadius = Math.Min(targetHitbox.Width, targetHitbox.Height) * 0.42f;
        float dist = Vector2.Distance(playerCenter, Projectile.Center);
        float radius = Projectile.ai[1];

        return MathF.Abs(dist - radius) <= RingHalfThickness + playerRadius;
    }
    public override bool PreDraw(ref Color lightColor)
    {
        // Когда активен цветной слой поверх ЧБ, пропускаем обычный рендер, чтобы не рисовать кольцо дважды
        if (MestarienScenePass.IsDrawingColored)
            return false;

        DrawRingVisual(Main.spriteBatch, Main.GameViewMatrix.TransformationMatrix);
        return false;
    }
internal void DrawRingVisual(SpriteBatch sb, Matrix transformMatrix)
    {
        int elapsed = TotalDuration - Projectile.timeLeft;
        float appear = Math.Clamp(elapsed / (float)TelegraphTicks, 0f, 1f);
        float disappear = Math.Clamp(Projectile.timeLeft / 25f, 0f, 1f);
        bool armed = elapsed >= TelegraphTicks;
        float armFlash = armed ? MathF.Pow(Math.Clamp(1f - (elapsed - TelegraphTicks) / 22f, 0f, 1f), 1.8f) : 0f;

        float radius = Projectile.ai[1];
        int ringIdx = (int)Projectile.ai[2];
        Vector2 screenCenter = Projectile.Center - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;

        Color dark = new(12, 2, 10);
        Color primary = armed ? new Color(245, 22, 58) : new Color(175, 58, 235);
        Color accent = armed ? new Color(255, 205, 70) : new Color(235, 195, 255);
        Color white = new(255, 252, 250);
        float alpha = (armed ? 0.96f : MathHelper.Lerp(0.22f, 0.68f, appear)) * disappear;
        
        if (ringIdx == 3)
        {
            Player lp = Main.LocalPlayer;
            Vector2? playerPos = (lp != null && lp.active && !lp.dead) ? lp.Center : null;
            EffectDrawing.DrawOuterVoidBoundary(
                sb: sb,
                worldCenter: Projectile.Center,
                outerRadiusPx: radius,
                ringHalfThicknessPx: RingHalfThickness,
                rotation: Projectile.rotation,
                alpha: alpha,
                armed: armed,
                localPlayerWorld: playerPos,
                transformMatrix: transformMatrix
            );
        }
        if (ringIdx < 3) // На 4-м кольце уже работают лучи смертельной границы DrawOuterVoidBoundary
        {
            float ringSoftness = MathHelper.Lerp(0.88f, 0.54f, ringIdx / 2f);
            EffectDrawing.DrawRingOutwardRays(
                sb: sb,
                worldCenter: Projectile.Center,
                radiusPx: radius,
                halfThicknessPx: RingHalfThickness,
                rotation: Projectile.rotation,
                intensity: alpha * ringSoftness * (armed ? 1f : 0.65f),
                outerColor: primary,
                innerColor: accent,
                transformMatrix: transformMatrix
            );
        }

        // 1. Основная полоса 1:1 к хитбоксу
        EffectDrawing.DrawExactHazardRing(
            sb: sb,
            worldCenter: Projectile.Center,
            radiusPx: radius,
            halfThicknessPx: RingHalfThickness,
            rotation: Projectile.rotation,
            alpha: alpha,
            armed: armed,
            darkColor: dark,
            primaryColor: Color.Lerp(primary, white, armFlash * 0.45f),
            accentColor: accent,
            transformMatrix: transformMatrix
        );

        // 2. Тонкие контр-вращающиеся окантовки строго по границам хитбокса
        if (armed)
        {
            float rimPulse = 0.72f + 0.28f * MathF.Sin(time * 7f + ringIdx * 1.4f);
            EffectDrawing.DrawExactHazardRing(sb, Projectile.Center, radius + RingHalfThickness, 2.2f, -Projectile.rotation * 1.6f, alpha * rimPulse, true, dark, accent, white, transformMatrix);
            EffectDrawing.DrawExactHazardRing(sb, Projectile.Center, Math.Max(8f, radius - RingHalfThickness), 2.2f, -Projectile.rotation * 1.6f, alpha * rimPulse, true, dark, accent, white, transformMatrix);
        }

        // 3. Вспышка защёлкивания в момент активации кольца
        if (armFlash > 0.02f)
        {
            float expandOffset = (1f - armFlash) * 28f;
            EffectDrawing.DrawExactHazardRing(sb, Projectile.Center, radius + expandOffset, 5f * armFlash, Projectile.rotation, armFlash * 0.9f, true, dark, white, accent, transformMatrix);
        }

        // 4. Орбитальные звёзды-узлы и оккультные глифы строго по осевой линии кольца
        int nodeCount = 4 + ringIdx * 2;
        for (int i = 0; i < nodeCount; i++)
        {
            float nodeAngle = Projectile.rotation + i * (MathHelper.TwoPi / nodeCount);
            Vector2 nodeScreen = screenCenter + nodeAngle.ToRotationVector2() * radius;
            float pulse = 0.85f + 0.15f * MathF.Sin(time * 9f + i * 1.3f + ringIdx);

            EffectDrawing.DrawBlackCrimsonStar(
                sb: sb,
                screenCenter: nodeScreen,
                rotation: nodeAngle,
                mainLengthPx: (armed ? 34f : 20f) * pulse,
                crossLengthPx: (armed ? 20f : 12f) * pulse,
                thicknessPx: armed ? 4.4f : 2.8f,
                intensity: alpha,
                outerGlowColor: primary,
                rimColor: armed ? accent : primary
            );

            float glyphAngle = nodeAngle + MathHelper.Pi / nodeCount;
            Texture2D? glyphTex = EffectDrawing.GetOccultGlyph(i + ringIdx);
            if (glyphTex != null)
            {
                Vector2 glyphScreen = screenCenter + glyphAngle.ToRotationVector2() * radius;
                sb.Draw(
                    glyphTex,
                    glyphScreen,
                    null,
                    EffectDrawing.Emission(accent, alpha * (armed ? 0.82f : 0.45f)),
                    glyphAngle + MathHelper.PiOver2,
                    glyphTex.Size() * 0.5f,
                    0.46f,
                    SpriteEffects.None,
                    0f
                );
            }
        }
    }
   
}
/// <summary>
/// Медленная бело-обсидиановая сфера ослепления в духе Noita.
/// При попадании вешает GrandMasterBlindingDebuff (~2.1–2.6 сек сильного Blindspot).
/// </summary>
public sealed class GrandMasterBlindingOrb : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.ShadowBeamHostile}";

    private float OrbRatio => Math.Clamp(Projectile.ai[1] / 12f, 0f, 1f);

    public override void SetDefaults()
    {
        Projectile.width = 36;
        Projectile.height = 36;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = 1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 220;
    }

    public override void AI()
    {
        Projectile.rotation += 0.08f;

        int targetIdx = (int)Projectile.ai[0];
        if (targetIdx >= 0 && targetIdx < Main.maxPlayers)
        {
            Player target = Main.player[targetIdx];
            if (target.active && !target.dead)
            {
                float desired = (target.Center - Projectile.Center).ToRotation();
                float current = Projectile.velocity.ToRotation();
                float maxTurn = MathHelper.Lerp(0.017f, 0.024f, OrbRatio);
                float nextAngle = current + MathHelper.Clamp(MathHelper.WrapAngle(desired - current), -maxTurn, maxTurn);
                float targetSpeed = MathHelper.Lerp(5.8f, 7.0f, OrbRatio);
                Projectile.velocity = nextAngle.ToRotationVector2() * MathHelper.Lerp(Projectile.velocity.Length(), targetSpeed, 0.04f);
            }
        }

        Lighting.AddLight(Projectile.Center, new Vector3(0.85f, 0.85f, 0.92f));
    }

    public override void OnHitPlayer(Player target, Player.HurtInfo info)
    {
        int blindTicks = (int)MathHelper.Lerp(125f, 155f, OrbRatio);
        target.AddBuff(ModContent.BuffType<GrandMasterBlindingDebuff>(), blindTicks);

        if (!Main.dedServ && target.whoAmI == Main.myPlayer)
        {
            ScreenPostProcessSystem.RequestSoftScreenFlash(Color.White, peakAlpha: 0.48f, fadeInTicks: 2, fadeOutTicks: 24, worldCenter: Projectile.Center);
            SoundEngine.PlaySound(SoundID.Item123 with { Pitch = 0.3f, Volume = 0.85f }, Projectile.Center);
        }

        EffectDrawing.SpawnParallaxNeedleWave(Projectile.Center, 16, 7f, 16f, Color.White, new Color(185, 195, 220), lengthScale: 0.95f);
        Projectile.Kill();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        SpriteBatch sb = Main.spriteBatch;
        Vector2 screenPos = Projectile.Center - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;
        float fade = Math.Clamp(Projectile.timeLeft / 20f, 0f, 1f);
        float pulse = 1f + 0.08f * MathF.Sin(time * 10f + Projectile.whoAmI);
        float diam = 82f * pulse;

        Color obsidian = new(8, 8, 12);
        Color paleSilver = new(205, 212, 232);
        Color pureWhite = new(255, 255, 255);

        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D ring = EffectDrawing.SoftShockwaveRing;
        Texture2D star = EffectDrawing.PointedStarRay;

        EffectDrawing.DrawSapphireRays(sb, screenPos, diam * 1.95f, time * 0.9f, obsidian, paleSilver, pureWhite, 0.72f * fade, rayDensity: 1.15f);
        sb.Draw(bloom, screenPos, null, EffectDrawing.Emission(pureWhite, 0.78f * fade), 0f, bloom.Size() * 0.5f, (diam * 1.12f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, screenPos, null, EffectDrawing.Surface(obsidian, 0.96f * fade), 0f, bloom.Size() * 0.5f, (diam * 0.62f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(ring, screenPos, null, EffectDrawing.Emission(pureWhite, 0.92f * fade), Projectile.rotation, ring.Size() * 0.5f, (diam * 0.84f) / ring.Width, SpriteEffects.None, 0f);

        // Вертикальная «зрачковая» искра в центре сферы
        sb.Draw(star, screenPos, null, EffectDrawing.Emission(pureWhite, 0.95f * fade), MathHelper.PiOver2, star.Size() * 0.5f, new Vector2((diam * 0.74f) / star.Width, (diam * 0.16f) / star.Height), SpriteEffects.None, 0f);
        return false;
    }
}
public sealed class GrandMasterTentacleRingProjectile : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.ShadowBeamHostile}";
    public const int TotalDuration = 455;
    private const int ShootOutEnd = 25;
    private const int DragInEnd = 70;
    private const int HoldEnd = 430;
    private const float OffscreenRadius = 1360f;
    private const float ArenaRadius = 740f;
    private const float RingHalfThickness = 15f;

    private int ArmCount => Projectile.ai[1] >= 6f ? 5 : 4;
    private int Elapsed => TotalDuration - Projectile.timeLeft;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2400;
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
        Projectile.timeLeft = TotalDuration;
    }

    private float GetCurrentRadius()
    {
        int e = Elapsed;
        if (e <= ShootOutEnd)
            return OffscreenRadius;
        if (e <= DragInEnd)
        {
            float t = (e - ShootOutEnd) / (float)(DragInEnd - ShootOutEnd);
            return MathHelper.SmoothStep(OffscreenRadius, ArenaRadius, t);
        }
        if (e <= HoldEnd)
            return ArenaRadius;

        float outT = (e - HoldEnd) / (float)(TotalDuration - HoldEnd);
        return MathHelper.Lerp(ArenaRadius, ArenaRadius + 160f, outT * outT);
    }

    private float GetTentacleReach()
    {
        int e = Elapsed;
        if (e < ShootOutEnd)
        {
            float t = e / (float)ShootOutEnd;
            return MathHelper.Lerp(48f, OffscreenRadius, 1f - MathF.Pow(1f - t, 3f));
        }
        if (e > HoldEnd)
        {
            float t = (e - HoldEnd) / (float)(TotalDuration - HoldEnd);
            return MathHelper.Lerp(ArenaRadius, 30f, t * t);
        }
        return GetCurrentRadius();
    }

    public override void AI()
    {
        int ownerIdx = (int)Projectile.ai[0];
        if (ownerIdx < 0 || ownerIdx >= Main.maxNPCs || !Main.npc[ownerIdx].active || Main.npc[ownerIdx].ModNPC is not MestarienMestari boss)
        {
            Projectile.Kill();
            return;
        }

        Projectile.Center = boss.NPC.Center;
        int e = Elapsed;

        // Момент захвата кольца за экраном
        if (e == ShootOutEnd)
        {
            MestarienMestari.PulseCamera(Projectile.Center, Vector2.UnitY, 10f, 11f, 14);
            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item119 with { Pitch = -0.35f, Volume = 0.95f }, Projectile.Center);
        }

        // Момент фиксации арены: принудительно запускаем 5 орбитальных чёрных дыр
        if (e == DragInEnd)
        {
            MestarienMestari.PulseCamera(Projectile.Center, Vector2.UnitY, 13f, 12f, 18);
            if (!Main.dedServ)
            {
                ScreenPostProcessSystem.RequestFocusWarp(Projectile.Center, strength: 0.78f, powerScale: 0.34f, maxRadius: 0.62f, chroma: 0.007f, rise: 0.85f, fall: 0.08f);
                SoundEngine.PlaySound(SoundID.Roar with { Pitch = 0.25f, Volume = 0.8f }, Projectile.Center);
            }

            Player target = Main.player[boss.NPC.target];
            if (target.active && !target.dead)
                boss.ForceTriggerOrbitingBlackHoles(target);
        }

        // Мягкое затягивание игрока внутрь кольца, пока его выдвигают из-за экрана
        float curRadius = GetCurrentRadius();
        if (e >= ShootOutEnd && e < DragInEnd)
        {
            float safeLimit = curRadius - 42f;
            for (int i = 0; i < Main.maxPlayers; i++)
            {
                Player p = Main.player[i];
                if (!p.active || p.dead)
                    continue;
                Vector2 toP = p.Center - Projectile.Center;
                float dist = toP.Length();
                if (dist > safeLimit && dist < 2400f)
                {
                    Vector2 dir = toP / dist;
                    p.Center = Vector2.Lerp(p.Center, Projectile.Center + dir * (safeLimit - 12f), 0.22f);
                }
            }
        }
        // Строгое наказание за выход за пределы арены с щупальцами (мгновенная смерть)
        if (e >= DragInEnd + 24 && e <= HoldEnd)
        {
            for (int i = 0; i < Main.maxPlayers; i++)
            {
                Player p = Main.player[i];
                if (!p.active || p.dead)
                    continue;

                float dist = Vector2.Distance(p.Center, Projectile.Center);
                if (dist > curRadius + 24f && dist < 4200f && p.whoAmI == Main.myPlayer)
                {
                    ScreenPostProcessSystem.TriggerPureInvert(12);
                    p.KillMe(
                        Terraria.DataStructures.PlayerDeathReason.ByCustomReason(
                            Terraria.Localization.NetworkText.FromLiteral($"{p.name} was devoured outside the Flesh Ring.")
                        ),
                        9999.0,
                        0
                    );
                }
            }
        }

        // Вращение щупалец вместе с кольцом (плавный разгон после DragInEnd)
        if (e >= DragInEnd && e <= HoldEnd)
        {
            float ramp = Math.Clamp((e - DragInEnd) / 38f, 0f, 1f);
            float dir = Projectile.ai[2] >= 0f ? 1f : -1f;
            float speed = boss.OrbProfile.TentacleRingRotationSpeed;
            Projectile.rotation += dir * speed * ramp;

            // Хаотичные AlchemicalFireball из босса во время удержания
            int fbInterval = Projectile.ai[1] >= 6f ? 62 : 76;
            if ((e - DragInEnd) >= 30 && (e - DragInEnd) % fbInterval == 0)
            {
                Player target = Main.player[boss.NPC.target];
                if (target.active && !target.dead)
                    boss.FireChaoticArenaFireballs(target);
            }
        }
        // Плотный поток ParallaxNeedle строго наружу от внешнего обода кольца
        if (!Main.dedServ && e >= ShootOutEnd && e <= HoldEnd)
        {
            bool armed = e >= DragInEnd + 24;
            Color needleGlow = armed ? new Color(235, 20, 52) : new Color(165, 42, 195);
            Color needleCore = armed ? new Color(255, 218, 165) : new Color(242, 212, 255);
            int burstCount = armed ? 4 : 2;
            float spawnRadius = curRadius + RingHalfThickness * 0.75f;

            for (int n = 0; n < burstCount; n++)
            {
                float outAngle = Main.rand.NextFloat(MathHelper.TwoPi);
                Vector2 outDir = outAngle.ToRotationVector2();
                Vector2 spawnPos = Projectile.Center + outDir * spawnRadius;

                EffectDrawing.SpawnParallaxNeedleWave(
                    epicenterWorld: spawnPos,
                    count: armed ? 3 : 2,
                    minSpeed: 10f,
                    maxSpeed: 26f,
                    glowColor: needleGlow,
                    coreColor: needleCore,
                    drag: 0.90f,
                    minLife: 16,
                    maxLife: 28,
                    lengthScale: 1.05f,
                    coneAngle: outAngle,
                    coneSpread: 0.95f
                );
            }
        }
    }

    public override bool CanHitPlayer(Player target)
    {
        return Elapsed >= DragInEnd + 24 && Elapsed <= HoldEnd;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float radius = GetCurrentRadius();
        Vector2 pCenter = targetHitbox.Center.ToVector2();
        float pRadius = Math.Min(targetHitbox.Width, targetHitbox.Height) * 0.42f;
        float dist = Vector2.Distance(pCenter, Projectile.Center);

        // 1. Урон от обода И от всей зоны BlackFog за пределами кольца
        if (dist >= radius - RingHalfThickness - pRadius)
            return true;

        // 2. Урон от вращающихся щупалец (проверка по дуге)
        int arms = ArmCount;
        float time = Main.GlobalTimeWrappedHourly;
        const int steps = 8;
        Span<Vector2> pts = stackalloc Vector2[steps];

        for (int a = 0; a < arms; a++)
        {
            BuildArmCurve(a, arms, radius, time, pts);
            for (int s = 0; s < steps - 1; s++)
            {
                float cp = 0f;
                if (Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), pts[s], pts[s + 1], 18f, ref cp))
                    return true;
            }
        }

        return false;
    }

    private void BuildArmCurve(int armIndex, int totalArms, float reach, float time, Span<Vector2> output)
    {
        float angle = Projectile.rotation + armIndex * (MathHelper.TwoPi / totalArms);
        Vector2 dir = angle.ToRotationVector2();
        Vector2 normal = new(-dir.Y, dir.X);
        float swayAmp = Elapsed < DragInEnd ? 28f : 18f;

        for (int i = 0; i < output.Length; i++)
        {
            float u = i / (float)(output.Length - 1);
            float wave = MathF.Sin(u * MathHelper.TwoPi * 1.15f - time * 5.2f + armIndex * 1.9f) * swayAmp * MathF.Sin(u * MathHelper.Pi);
            output[i] = Projectile.Center + dir * (reach * u) + normal * wave;
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        SpriteBatch sb = Main.spriteBatch;
        float time = Main.GlobalTimeWrappedHourly;
        int e = Elapsed;
        float radius = GetCurrentRadius();
        float reach = GetTentacleReach();
        bool armed = e >= DragInEnd + 24 && e <= HoldEnd;
        float fade = e > HoldEnd ? 1f - (e - HoldEnd) / (float)(TotalDuration - HoldEnd) : 1f;

        Color dark = new(12, 2, 10);
        Color primary = armed ? new Color(235, 20, 52) : new Color(165, 42, 195);
        Color accent = armed ? new Color(255, 195, 95) : new Color(235, 185, 255);

        // 1. Внешний HazardCircle (появляется, как только щупальца дотянулись и потянули его)
        if (e >= ShootOutEnd)
        {
            float ringAlpha = Math.Clamp((e - ShootOutEnd) / 18f, 0f, 1f) * fade;
            Player lp = Main.LocalPlayer;
            Vector2? playerPos = (lp != null && lp.active && !lp.dead) ? lp.Center : null;

            EffectDrawing.DrawOuterVoidBoundary(
                sb: sb,
                worldCenter: Projectile.Center,
                outerRadiusPx: radius,
                ringHalfThicknessPx: RingHalfThickness,
                rotation: Projectile.rotation,
                alpha: ringAlpha,
                armed: armed,
                localPlayerWorld: playerPos,
                transformMatrix: Main.GameViewMatrix.TransformationMatrix
            );
            // Мягкий рассеянный свет строго наружу от обода (смещён на ~0.46 ширины, чтобы не затекать внутрь арены)
            Texture2D ribbonTex = EffectDrawing.SoftBeamRibbon;
            Texture2D bloomTex = EffectDrawing.SoftBloomCircle;
            const int glowSegments = 24;

            for (int layer = 0; layer < 3; layer++)
            {
                float spreadW = 140f + layer * 135f;
                float layerR = radius + RingHalfThickness + spreadW * 0.46f + layer * 28f;
                float segLen = (MathHelper.TwoPi * layerR / glowSegments) * 1.38f;
                float layerAlpha = (armed ? 0.30f : 0.15f) * (1f - layer * 0.26f) * ringAlpha;

                for (int s = 0; s < glowSegments; s++)
                {
                    float ang = Projectile.rotation * 0.35f + s * (MathHelper.TwoPi / glowSegments);
                    Vector2 outDir = ang.ToRotationVector2();
                    Vector2 glowPos = (Projectile.Center + outDir * layerR) - Main.screenPosition;

                    sb.Draw(
                        ribbonTex,
                        glowPos,
                        null,
                        EffectDrawing.Emission(primary, layerAlpha),
                        ang + MathHelper.PiOver2,
                        ribbonTex.Size() * 0.5f,
                        new Vector2(segLen / ribbonTex.Width, spreadW / ribbonTex.Height),
                        SpriteEffects.None,
                        0f
                    );
                }
            }

            const int bloomNodes = 12;
            float bloomDiam = 380f;
            float bloomR = radius + RingHalfThickness + bloomDiam * 0.45f;
            for (int b = 0; b < bloomNodes; b++)
            {
                float ang = -Projectile.rotation * 0.25f + b * (MathHelper.TwoPi / bloomNodes);
                float pulseOffset = MathF.Sin(time * 2.4f + b * 1.7f) * 18f;
                Vector2 glowPos = (Projectile.Center + ang.ToRotationVector2() * (bloomR + pulseOffset)) - Main.screenPosition;

                sb.Draw(
                    bloomTex,
                    glowPos,
                    null,
                    EffectDrawing.Emission(primary, (armed ? 0.22f : 0.11f) * ringAlpha),
                    0f,
                    bloomTex.Size() * 0.5f,
                    bloomDiam / bloomTex.Width,
                    SpriteEffects.None,
                    0f
                );
            }

            EffectDrawing.DrawRingOutwardRays(
                sb, Projectile.Center, radius, RingHalfThickness, Projectile.rotation,
                ringAlpha * (armed ? 0.85f : 0.48f), primary, accent, Main.GameViewMatrix.TransformationMatrix
            );
            EffectDrawing.DrawExactHazardRing(
                sb, Projectile.Center, radius, RingHalfThickness, Projectile.rotation,
                ringAlpha, armed, dark, primary, accent, Main.GameViewMatrix.TransformationMatrix
            );
        }

        // 2. Детализированные щупальца из плоти, вцепившиеся в кольцо
        int arms = ArmCount;
        const int curvePts = 14;
        Span<Vector2> curve = stackalloc Vector2[curvePts];

        for (int a = 0; a < arms; a++)
        {
            BuildArmCurve(a, arms, reach, time, curve);
            EffectDrawing.DrawFleshTentacle(
                sb: sb,
                worldPoints: curve,
                baseWidthPx: 30f,
                tipWidthPx: 14f,
                time: time,
                seed: Projectile.whoAmI * 1.7f + a * 3.1f,
                opacity: fade,
                drawLatchClaw: e >= ShootOutEnd && e <= HoldEnd
            );
        }

        return false;
    }
}
public sealed class GrandMasterRiftTentacleAttack : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.ShadowBeamHostile}";

    private const int TotalLife = 146;
    private const int TelegraphEnd = 62;
    private const int AimLockBeforeStrike = 20;
    private const int TentacleCount = 3;
    private const float MaxReach = 540f;
    private const float FanSpreadRad = 0.58f; // ~33° между щупальцами -> гарантированный карман >120px

    private int DelayTicks => (int)Math.Max(0f, Projectile.ai[1]);
    private int Elapsed => TotalLife - Projectile.timeLeft - DelayTicks;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1400;
    }

    public override void SetDefaults()
    {
        Projectile.width = 32;
        Projectile.height = 32;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = TotalLife;
    }

    public override bool ShouldUpdatePosition() => false;

    public override void AI()
    {
        int e = Elapsed;
        if (e < 0)
            return;

        int targetIdx = (int)Projectile.ai[0];
        Player target = (targetIdx >= 0 && targetIdx < Main.maxPlayers) ? Main.player[targetIdx] : Main.player[0];

        // Фиксируем прицел заранее (за 14 тиков до удара), чтобы игрок видел точные безопасные карманы
        if (e < TelegraphEnd - AimLockBeforeStrike && target.active && !target.dead)
        {
            float desired = (target.Center - Projectile.Center).ToRotation();
            Projectile.rotation = MathHelper.WrapAngle(Projectile.rotation + MathHelper.Clamp(MathHelper.WrapAngle(desired - Projectile.rotation), -0.045f, 0.045f));
        }

        if (!Main.dedServ && e <= TelegraphEnd + 16)
        {
            float t = MathF.Sin(Math.Clamp(e / (float)(TelegraphEnd + 16), 0f, 1f) * MathHelper.Pi);
            ScreenPostProcessSystem.RequestFocusWarp(Projectile.Center, 0.55f * t, 0.28f, 0.30f, 0.006f, 0.5f, 0.1f);
        }

        // Звук и выброс игл в момент вылета каждого из 3 щупалец
        for (int k = 0; k < TentacleCount; k++)
        {
            if (e == TelegraphEnd + k * 7)
            {
                if (!Main.dedServ)
                    SoundEngine.PlaySound(SoundID.Item152 with { Pitch = -0.2f + k * 0.14f, Volume = 0.9f }, Projectile.Center);

                EffectDrawing.SpawnParallaxNeedleWave(
                    Projectile.Center, 10, 7f, 16f,
                    new Color(225, 22, 52), new Color(255, 225, 232), lengthScale: 0.85f
                );
            }
        }
        // Небольшой PixelSort в момент исчезновения щупалец / закрытия разлома
        if (!Main.dedServ && e == TelegraphEnd + (TentacleCount - 1) * 7 + 44)
        {
            ScreenPostProcessSystem.TriggerPixelSort(
                worldCenter: Projectile.Center,
                strength: 0.48f,
                angle: Projectile.rotation,
                threshold: 0.18f,
                streakLength: 0.10f,
                decay: 0.25f
            );
        }
    }

    private float GetArmProgress(int armIdx)
    {
        int local = Elapsed - (TelegraphEnd + armIdx * 7);
        if (local <= 0 || local >= 46)
            return 0f;

        // Быстрый хлёсткий удар вперёд (14 тиков) и втягивание обратно (32 тика)
        if (local < 14)
        {
            float t = local / 14f;
            return 1f - MathF.Pow(1f - t, 3f);
        }
        float backT = (local - 14) / 32f;
        return 1f - backT * backT;
    }

    private void BuildStrikeCurve(int armIdx, float progress, float time, Span<Vector2> pts)
    {
        float fan = (armIdx - 1) * FanSpreadRad;
        float aim = Projectile.rotation + fan;
        Vector2 dir = aim.ToRotationVector2();
        Vector2 normal = new(-dir.Y, dir.X);
        float reach = MaxReach * progress;

        for (int i = 0; i < pts.Length; i++)
        {
            float u = i / (float)(pts.Length - 1);
            float whip = MathF.Sin(u * 5.5f - time * 14f + armIdx * 2.1f) * 12f * MathF.Sin(u * MathHelper.Pi) * progress;
            pts[i] = Projectile.Center + dir * (reach * u) + normal * whip;
        }
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float time = Main.GlobalTimeWrappedHourly;
        const int segs = 10;
        Span<Vector2> pts = stackalloc Vector2[segs];

        for (int k = 0; k < TentacleCount; k++)
        {
            float p = GetArmProgress(k);
            if (p < 0.28f)
                continue;

            BuildStrikeCurve(k, p, time, pts);
            for (int s = 1; s < segs - 2; s++)
            {
                float cp = 0f;
                if (Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), pts[s], pts[s + 1], 11f, ref cp))
                    return true;
            }
        }
        return false;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Elapsed < 0) return false;
        SpriteBatch sb = Main.spriteBatch;
        Vector2 screenCenter = Projectile.Center - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;
        int e = Elapsed;

        float open = e < 20
            ? e / 20f
            : (Projectile.timeLeft < 20 ? Projectile.timeLeft / 20f : 1f);
        float riftAngle = Projectile.rotation + MathHelper.PiOver2;
        

        Color obsidian = new(10, 2, 10);
        Color crimson = new(228, 22, 54);
        Color core = new(255, 228, 232);

        // 1. Кинематографичное свечение, лучи и руническая дуга разлома
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D ring = EffectDrawing.SoftShockwaveRing;
        

        sb.Draw(bloom, screenCenter, null, EffectDrawing.Surface(obsidian, 0.90f * open),
            0f, bloom.Size() * 0.5f, (260f * open) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, screenCenter, null, EffectDrawing.Emission(crimson, 0.85f * open),
            0f, bloom.Size() * 0.5f, (290f * open) / bloom.Width, SpriteEffects.None, 0f);

        EffectDrawing.DrawSapphireRays(
            sb, screenCenter, 340f * open, time * 1.1f + Projectile.whoAmI,
            obsidian, crimson, core, 1.35f * open, rayDensity: 1.5f, coreRadius: 0.18f
        );

        EffectDrawing.DrawRunicArc(
            sb, screenCenter, "REND ", MathHelper.Lerp(65f, 118f, open),
            -time * 1.4f, 22f, 3.6f, obsidian, crimson, core, open * 0.92f
        );

        // Тонкий телеграф направления выпада до удара
          if (e < TelegraphEnd)
        {
            float teleAlpha = MathF.Sin((e / (float)TelegraphEnd) * MathHelper.Pi);
            Texture2D ray = EffectDrawing.ElongatedNeedleRay;
            for (int k = -1; k <= 1; k++)
            {
                sb.Draw(ray, screenCenter, null, EffectDrawing.Emission(crimson, 0.52f * teleAlpha),
                    Projectile.rotation + k * FanSpreadRad, new Vector2(0f, ray.Height * 0.5f),
                    new Vector2(MaxReach / ray.Width, 8f / ray.Height), SpriteEffects.None, 0f);
            }
        }

        // 2. Пространственный разлом
        EffectDrawing.DrawDimensionalTear(
            worldCenter: Projectile.Center,
            rotation: riftAngle,
            lengthPx: 260f,
            widthPx: 92f,
            openProgress: open,
            seed: Projectile.whoAmI * 2.13f,
            abyssColor: obsidian,
            nebulaColor: new Color(155, 16, 42),
            rimColor: core,
            intensity: 1.35f
        );

        // 3. Вылетающие из разлома щупальца из плоти
        const int curvePts = 12;
        Span<Vector2> curve = stackalloc Vector2[curvePts];
        for (int k = 0; k < TentacleCount; k++)
        {
            float p = GetArmProgress(k);
            if (p <= 0.02f)
                continue;

            BuildStrikeCurve(k, p, time, curve);
            EffectDrawing.DrawFleshTentacle(
                sb, curve, baseWidthPx: 28f, tipWidthPx: 11f,
                time: time * 1.25f, seed: Projectile.whoAmI + k * 4.3f,
                opacity: Math.Clamp(p * 2.5f, 0f, 1f), drawLatchClaw: true
            );
        }

        // Вспышка ударной волны при открытии
        if (e < 22)
        {
            float wT = e / 22f;
            sb.Draw(ring, screenCenter, null, EffectDrawing.Emission(core, (1f - wT) * 0.95f),
                riftAngle, ring.Size() * 0.5f, MathHelper.Lerp(30f, 240f, wT) / ring.Width, SpriteEffects.None, 0f);
        }

        return false;
    }
}
public sealed class GrandMasterAcidCircleProjectile : ModProjectile
{
    
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.ShadowBeamHostile}";

    private const int TotalLife = 176;
    private const int ChargeTicks = 72;  // 1.2 сек накопления
    private const int PourEndTick = 152; // ~1.33 сек потока
    private const float StreamWidth = 38f; // При шаге 100px остаётся честный коридор ~62px
    private const float WrapHalfWidth = 1300f;

    private int Elapsed => TotalLife - Projectile.timeLeft;
    private static float MaxStreamHeight => (Main.dedServ ? 1080f : Math.Max(1080f, Main.screenHeight)) + 600f;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2200;
    }

    public override void SetDefaults()
    {
        Projectile.width = 40;
        Projectile.height = 40;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = TotalLife;
    }

    public override bool ShouldUpdatePosition() => false;

    private float GetCurrentStreamLength()
    {
        int e = Elapsed;
        if (e < ChargeTicks)
            return 0f;
        if (e < ChargeTicks + 12)
        {
            float t = (e - ChargeTicks) / 12f;
            return MaxStreamHeight * (1f - MathF.Pow(1f - t, 3f));
        }
        return MaxStreamHeight;
    }

    public override void AI()
    {
        int targetIdx = (int)Projectile.ai[0];
        if (targetIdx >= 0 && targetIdx < Main.maxPlayers && Main.player[targetIdx].active && !Main.player[targetIdx].dead)
        {
            Player target = Main.player[targetIdx];

            // Крепим круг к нижней кромке экрана игрока; при побеге вбок — переносим на край экрана с шагом 100px
            float yOffset = Main.dedServ ? 500f : Math.Max(460f, Main.screenHeight * 0.5f - 36f);
            float dx = Projectile.Center.X - target.Center.X;
            if (dx > WrapHalfWidth)
                Projectile.Center = new Vector2(Projectile.Center.X - WrapHalfWidth * 2f, target.Center.Y + yOffset);
            else if (dx < -WrapHalfWidth)
                Projectile.Center = new Vector2(Projectile.Center.X + WrapHalfWidth * 2f, target.Center.Y + yOffset);
            else
                Projectile.Center = new Vector2(Projectile.Center.X, target.Center.Y + yOffset);
        }

        int e = Elapsed;
        float chargeT = Math.Clamp(e / (float)ChargeTicks, 0f, 1f);
        Projectile.rotation += 0.05f + chargeT * 0.14f;

        if (!Main.dedServ)
        {
            // 1. Зарядка (0..2 сек): втягивающиеся зелёные частицы энергии
            if (e < ChargeTicks)
            {
                if (Main.rand.NextBool(e > 70 ? 2 : 4))
                {
                    Vector2 offset = Main.rand.NextVector2CircularEdge(56f, 56f) * (1.2f - chargeT * 0.5f);
                    Dust d = Dust.NewDustPerfect(
                        Projectile.Center + offset,
                        Main.rand.NextBool() ? DustID.CursedTorch : DustID.GreenTorch,
                        -offset / 10f,
                        Alpha: 40,
                        Scale: Main.rand.NextFloat(1.0f, 1.65f)
                    );
                    d.noGravity = true;
                }
            }
            // 2. Момент прорыва струи вверх
            else if (e == ChargeTicks)
            {
                if ((int)Projectile.ai[1] == 0)
                {
                    SoundEngine.PlaySound(SoundID.Item21 with { Pitch = -0.35f, Volume = 1.0f }, Projectile.Center);
                    MestarienMestari.PulseCamera(Projectile.Center, -Vector2.UnitY, 9f, 12f, 14);
                }

                for (int k = 0; k < 6; k++)
                {
                    Dust d = Dust.NewDustPerfect(
                        Projectile.Center + new Vector2(Main.rand.NextFloat(-18f, 18f), 0f),
                        DustID.CursedTorch,
                        new Vector2(Main.rand.NextFloat(-3.5f, 3.5f), Main.rand.NextFloat(-24f, -12f)),
                        Alpha: 25,
                        Scale: Main.rand.NextFloat(1.5f, 2.3f)
                    );
                    d.noGravity = true;
                }
            }
            // 3. Активный поток: множество зелёных партиклов вверх, имитирующих бешеное течение воды
            else if (e < PourEndTick)
            {
                float len = GetCurrentStreamLength();
                // 3 быстрые струи партиклов каждый тик на видимых в экране кругах
                if (MathF.Abs(Projectile.Center.X - (Main.screenPosition.X + Main.screenWidth * 0.5f)) < Main.screenWidth * 0.65f)
                {
                    for (int p = 0; p < 3; p++)
                    {
                        float yUp = Main.rand.NextFloat(0f, Math.Min(len, Main.screenHeight + 180f));
                        float xSpread = Main.rand.NextFloat(-StreamWidth * 0.52f, StreamWidth * 0.52f);
                        int dustType = p == 0 ? DustID.CursedTorch : (p == 1 ? DustID.GreenTorch : DustID.TerraBlade);
                        Vector2 vel = new(Main.rand.NextFloat(-1.6f, 1.6f), Main.rand.NextFloat(-28f, -15f));

                        Dust d = Dust.NewDustPerfect(
                            Projectile.Center + new Vector2(xSpread, -yUp),
                            dustType,
                            vel,
                            Alpha: 30,
                            Scale: Main.rand.NextFloat(1.1f, 1.95f)
                        );
                        d.noGravity = true;
                    }

                    // Брызги у основания круга
                    if (Main.rand.NextBool(2))
                    {
                        Dust splash = Dust.NewDustPerfect(
                            Projectile.Center + new Vector2(Main.rand.NextFloat(-16f, 16f), 0f),
                            DustID.GreenTorch,
                            new Vector2(Main.rand.NextFloat(-4.5f, 4.5f), Main.rand.NextFloat(-9f, -4f)),
                            Alpha: 40,
                            Scale: Main.rand.NextFloat(1.1f, 1.7f)
                        );
                        splash.noGravity = true;
                    }
                }
            }
        }

        Lighting.AddLight(Projectile.Center, new Vector3(0.25f, 1.05f, 0.20f));
    }

    public override bool CanHitPlayer(Player target) => Elapsed >= ChargeTicks + 5 && Elapsed <= PourEndTick;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float len = GetCurrentStreamLength();
        if (len <= 10f)
            return false;

        Rectangle acidRect = new(
            (int)(Projectile.Center.X - StreamWidth * 0.42f),
            (int)(Projectile.Center.Y - len),
            (int)(StreamWidth * 0.84f),
            (int)len
        );
        return acidRect.Intersects(targetHitbox);
    }

    public override void OnHitPlayer(Player target, Player.HurtInfo info)
    {
        target.AddBuff(BuffID.Venom, 180);
        target.AddBuff(BuffID.Ichor, 180);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        SpriteBatch sb = Main.spriteBatch;
        Vector2 screenPos = Projectile.Center - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;
        int e = Elapsed;

        float appear = Math.Clamp(e / 18f, 0f, 1f);
        float disappear = e > PourEndTick ? 1f - (e - PourEndTick) / (float)(TotalLife - PourEndTick) : 1f;
        float alpha = appear * disappear;
        float chargeT = Math.Clamp(e / (float)ChargeTicks, 0f, 1f);

        Color darkEdge = new(6, 26, 8);
        Color acidGreen = new(48, 242, 52);
        Color limeCore = new(224, 255, 162);

        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D ring = EffectDrawing.DemonicRuneRing;
        Texture2D shock = EffectDrawing.SoftShockwaveRing;
        Texture2D ray = EffectDrawing.ElongatedNeedleRay;

        // 1. Визуал накопления энергии (0..2 сек): сжимающееся кольцо + нарастающий прицел вверх
        if (e < ChargeTicks)
        {
            float teleLen = MaxStreamHeight;
            float pulse = 0.75f + 0.25f * MathF.Sin(time * (10f + chargeT * 24f));
            float lineW = MathHelper.Lerp(3f, 16f, chargeT * chargeT);

            sb.Draw(ray, screenPos, null, EffectDrawing.Emission(acidGreen, (0.18f + 0.55f * chargeT) * pulse),
                -MathHelper.PiOver2, new Vector2(0f, ray.Height * 0.5f),
                new Vector2(teleLen / ray.Width, lineW / ray.Height), SpriteEffects.None, 0f);

            // Сжимающееся энергетическое кольцо к центру круга
            float shrinkDiam = MathHelper.Lerp(96f, 24f, chargeT * chargeT);
            sb.Draw(shock, screenPos, null, EffectDrawing.Emission(limeCore, 0.75f * chargeT),
                -time * 5f, shock.Size() * 0.5f, shrinkDiam / shock.Width, SpriteEffects.None, 0f);
        }

        // 2. Шейдерный столп кислоты ВВЕРХ на экран + 600px
        float len = GetCurrentStreamLength();
        if (len > 4f)
        {
            EffectDrawing.DrawAlchemicalAcidColumn(
                sb, Projectile.Center, len, StreamWidth * alpha, time, Projectile.whoAmI * 1.73f, alpha
            );
        }

        // 3. Маленький алхимический круг-сопло внизу экрана
        float circleR = MathHelper.Lerp(26f, 36f, chargeT) * appear;
        sb.Draw(bloom, screenPos, null, EffectDrawing.Surface(darkEdge, 0.92f * alpha),
            0f, bloom.Size() * 0.5f, new Vector2((circleR * 2.6f) / bloom.Width, (circleR * 1.25f) / bloom.Height), SpriteEffects.None, 0f);
        sb.Draw(bloom, screenPos, null, EffectDrawing.Emission(acidGreen, (0.65f + 0.35f * chargeT) * alpha),
            0f, bloom.Size() * 0.5f, new Vector2((circleR * 2.2f) / bloom.Width, (circleR * 1.05f) / bloom.Height), SpriteEffects.None, 0f);

        sb.Draw(ring, screenPos, null, EffectDrawing.Emission(limeCore, 0.92f * alpha),
            Projectile.rotation, ring.Size() * 0.5f, new Vector2((circleR * 2.1f) / ring.Width, (circleR * 0.95f) / ring.Height), SpriteEffects.None, 0f);
        sb.Draw(shock, screenPos, null, EffectDrawing.Emission(acidGreen, 0.85f * alpha),
            -Projectile.rotation * 1.4f, shock.Size() * 0.5f, new Vector2((circleR * 1.6f) / shock.Width, (circleR * 0.75f) / shock.Height), SpriteEffects.None, 0f);

        return false;
    }
}
public sealed class GrandMasterPolymorphOrb : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.ShadowBeamHostile}";

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.TrailCacheLength[Type] = 12;
        ProjectileID.Sets.TrailingMode[Type] = 2;
    }

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = 1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 210;
    }

    public override bool CanHitPlayer(Player target)
    {
        if (target.dashDelay < 0)
            return false;

        return base.CanHitPlayer(target);
    }

    public override void AI()
    {
        Projectile.rotation += 0.12f;

        int targetIdx = (int)Projectile.ai[0];
        if (targetIdx >= 0 && targetIdx < Main.maxPlayers)
        {
            Player target = Main.player[targetIdx];
            if (target.active && !target.dead)
            {
                Vector2 toTarget = target.Center - Projectile.Center;
                if (toTarget.LengthSquared() > 135f * 135f)
                {
                    float desired = toTarget.ToRotation();
                    float current = Projectile.velocity.ToRotation();
                    float maxTurn = MathHelper.Lerp(0.020f, 0.031f, Math.Clamp(Projectile.ai[1] / 12f, 0f, 1f));
                    float next = current + MathHelper.Clamp(MathHelper.WrapAngle(desired - current), -maxTurn, maxTurn);
                    float speed = MathHelper.Lerp(Projectile.velocity.Length(), 7.8f, 0.045f);
                    Projectile.velocity = next.ToRotationVector2() * speed;
                }
            }
        }

        if (!Main.dedServ && Main.rand.NextBool(2))
        {
            Dust d = Dust.NewDustPerfect(
                Projectile.Center + Main.rand.NextVector2Circular(14f, 14f),
                DustID.PinkTorch,
                -Projectile.velocity * 0.2f,
                Alpha: 50,
                Scale: Main.rand.NextFloat(1.2f, 1.9f)
            );
            d.noGravity = true;
        }

        Lighting.AddLight(Projectile.Center, new Vector3(0.95f, 0.25f, 1.15f));
    }

    public override void OnHitPlayer(Player target, Player.HurtInfo info)
    {
        int duration = 270; // 4.5 секунды
        target.AddBuff(ModContent.BuffType<GrandMasterPolymorphDebuff>(), duration);

        if (!Main.dedServ && target.whoAmI == Main.myPlayer)
        {
            ScreenPostProcessSystem.RequestSoftScreenFlash(new Color(224, 68, 255), peakAlpha: 0.42f, fadeInTicks: 2, fadeOutTicks: 20, worldCenter: Projectile.Center);
            SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.45f, Volume = 0.9f }, Projectile.Center);
        }

        EffectDrawing.SpawnParallaxNeedleWave(Projectile.Center, 18, 7f, 16f, new Color(224, 68, 255), new Color(255, 232, 255), lengthScale: 0.95f);
        Projectile.Kill();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        SpriteBatch sb = Main.spriteBatch;
        Vector2 screenPos = Projectile.Center - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;
        float fade = Math.Clamp(Projectile.timeLeft / 20f, 0f, 1f);
        float diam = 64f + 5f * MathF.Sin(time * 9f);

        Color crust = new(24, 4, 38);
        Color polyMagenta = new(224, 64, 255);
        Color core = new(255, 234, 255);

        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D ring = EffectDrawing.SoftShockwaveRing;

        // Хвост полиморфина
        for (int i = Projectile.oldPos.Length - 1; i >= 1; i--)
        {
            if (Projectile.oldPos[i] == Vector2.Zero)
                continue;
            float t = 1f - i / (float)Projectile.oldPos.Length;
            Vector2 p = Projectile.oldPos[i] + Projectile.Size * 0.5f - Main.screenPosition;
            sb.Draw(bloom, p, null, EffectDrawing.Emission(polyMagenta, 0.52f * t * t * fade),
                0f, bloom.Size() * 0.5f, (diam * 0.95f * t) / bloom.Width, SpriteEffects.None, 0f);
        }

        EffectDrawing.DrawSapphireRays(sb, screenPos, diam * 2.15f, -time * 1.4f, crust, polyMagenta, core, 0.92f * fade, rayDensity: 1.2f);
        EffectDrawing.DrawSolarPlanetSphere(sb, Projectile.Center, diam, 0.42f, Projectile.whoAmI * 5.1f, crust, polyMagenta, core, fade);

        sb.Draw(ring, screenPos, null, EffectDrawing.Emission(core, 0.90f * fade),
            Projectile.rotation, ring.Size() * 0.5f, (diam * 1.25f) / ring.Width, SpriteEffects.None, 0f);
        EffectDrawing.DrawRunicArc(sb, screenPos, "MORPH ", diam * 0.92f, time * 2.1f, 15f, 2.6f, crust, polyMagenta, core, 0.85f * fade);

        return false;
    }
}
public sealed class GrandMasterAlchemicalFlamePillar : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.ShadowBeamHostile}";

    private const int TotalLife = 96;
    private const int ChargeTicks = 46; // Быстрее кислоты (~0.76 сек)
    private const int ActiveEndTick = 80;
    private const float BeamLength = 2600f;
    private const float BeamWidth = 40f;

    private int Elapsed => TotalLife - Projectile.timeLeft;
    private float BeamAngle => Projectile.ai[0];
    private bool IsSoundAnchor => Projectile.ai[1] < 0.5f;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2800;
    }

    public override void SetDefaults()
    {
        Projectile.width = 32;
        Projectile.height = 32;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = TotalLife;
    }

    public override bool ShouldUpdatePosition() => false;

    private float GetCurrentBeamLength()
    {
        int e = Elapsed;
        if (e < ChargeTicks)
            return 0f;
        if (e < ChargeTicks + 8)
        {
            float t = (e - ChargeTicks) / 8f;
            return BeamLength * (1f - MathF.Pow(1f - t, 3f));
        }
        return BeamLength;
    }

    public override void AI()
    {
        int e = Elapsed;
        Vector2 dir = BeamAngle.ToRotationVector2();
        Vector2 perp = new(-dir.Y, dir.X);

        if (!Main.dedServ)
        {
            if (e == ChargeTicks && IsSoundAnchor)
            {
                SoundEngine.PlaySound(SoundID.Item74 with { Pitch = 0.25f, Volume = 0.95f }, Main.LocalPlayer.Center);
                MestarienMestari.PulseCamera(Main.LocalPlayer.Center, dir, 7.5f, 11f, 10);

                   
            }
            
            else if (e >= ChargeTicks && e < ActiveEndTick)
            {
                // Плотные сине-фиолетовые частицы пламени вдоль диагонали в пределах экрана
                Vector2 camCenter = Main.screenPosition + new Vector2(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);
                float projOnLine = Math.Clamp(Vector2.Dot(camCenter - Projectile.Center, dir), 0f, BeamLength);
                Vector2 nearPoint = Projectile.Center + dir * projOnLine;

                if (Vector2.DistanceSquared(nearPoint, camCenter) < 1100f * 1100f)
                {
                    for (int k = 0; k < 2; k++)
                    {
                        float along = Math.Clamp(projOnLine + Main.rand.NextFloat(-680f, 680f), 0f, GetCurrentBeamLength());
                        Vector2 spawnPos = Projectile.Center + dir * along + perp * Main.rand.NextFloat(-BeamWidth * 0.45f, BeamWidth * 0.45f);
                        int dustType = k == 0 ? DustID.BlueTorch : DustID.PurpleTorch;
                        Dust d = Dust.NewDustPerfect(spawnPos, dustType, dir * Main.rand.NextFloat(16f, 26f), Alpha: 30, Scale: Main.rand.NextFloat(1.25f, 2.0f));
                        d.noGravity = true;
                    }
                }
            }
        }
    }

    public override bool CanHitPlayer(Player target) => Elapsed >= ChargeTicks + 4 && Elapsed <= ActiveEndTick;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float len = GetCurrentBeamLength();
        if (len <= 10f)
            return false;

        Vector2 end = Projectile.Center + BeamAngle.ToRotationVector2() * len;
        float cp = 0f;
        return Collision.CheckAABBvLineCollision(
            targetHitbox.TopLeft(), targetHitbox.Size(),
            Projectile.Center, end, BeamWidth * 0.74f, ref cp
        );
    }

    public override void OnHitPlayer(Player target, Player.HurtInfo info)
    {
        target.AddBuff(BuffID.ShadowFlame, 180);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        SpriteBatch sb = Main.spriteBatch;
        Vector2 startScreen = Projectile.Center - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;
        int e = Elapsed;

        float appear = Math.Clamp(e / 10f, 0f, 1f);
        float disappear = e > ActiveEndTick ? 1f - (e - ActiveEndTick) / (float)(TotalLife - ActiveEndTick) : 1f;
        float alpha = appear * disappear;

        Color darkIndigo = new(10, 6, 36);
        Color flameViolet = new(108, 66, 255);
        Color electricCore = new(212, 232, 255);

        // 1. Чёткий луч траектории удара на фазе зарядки
        if (e < ChargeTicks)
        {
            float t = e / (float)ChargeTicks;
            float flash = 0.72f + 0.28f * MathF.Sin(time * (14f + t * 28f));
            Texture2D ray = EffectDrawing.ElongatedNeedleRay;
            Vector2 rayOrigin = new(0f, ray.Height * 0.5f);

            sb.Draw(ray, startScreen, null, EffectDrawing.Emission(flameViolet, (0.28f + 0.58f * t) * flash * appear),
                BeamAngle, rayOrigin, new Vector2(BeamLength / ray.Width, MathHelper.Lerp(6f, 22f, t * t) / ray.Height), SpriteEffects.None, 0f);
            sb.Draw(ray, startScreen, null, EffectDrawing.Emission(electricCore, (0.35f + 0.65f * t) * flash * appear),
                BeamAngle, rayOrigin, new Vector2(BeamLength / ray.Width, MathHelper.Lerp(2f, 7f, t * t) / ray.Height), SpriteEffects.None, 0f);
        }

        // 2. Диагональный столп алхимического пламени через общий шейдер AlchemicalAcidBeam
        float len = GetCurrentBeamLength();
        if (len > 4f)
        {
            EffectDrawing.DrawAlchemicalBeam(
                sb: sb,
                startWorld: Projectile.Center,
                directionAngle: BeamAngle,
                lengthPx: len,
                widthPx: BeamWidth * alpha,
                time: time,
                seed: Projectile.whoAmI * 2.31f,
                darkColor: darkIndigo,
                primaryColor: flameViolet,
                coreColor: electricCore,
                opacity: alpha,
                scrollSpeed: 7.4f,
                drawNozzleBloom: false
            );
        }

        return false;
    }
}
/// <summary>
/// Массивный огненный fake-3D лазер с 2.5D алхимическим кругом, забирающий угол экрана на 4 секунды.
/// ai[0] = target player whoAmI, ai[1] = cornerId (0=TL, 1=BR, 2=TR, 3=BL), ai[2] = laneIndex (0=внутренний, 1=угловой).
/// </summary>
public sealed class GrandMasterCornerFlameLaser : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.ShadowBeamHostile}";

    private const int ChargeTicks = 56;
    private const int ActiveDuration = 240; // Ровно 4 секунды
    private const int ActiveEndTick = ChargeTicks + ActiveDuration;
    private const int TotalLife = ActiveEndTick + 22;

    private const float BeamLength = 1450f;
    private const float BeamWidth = 148f;
    private const float DiagAngle = 0.62f;

    private int Elapsed => TotalLife - Projectile.timeLeft;
    private int CornerId => (int)Projectile.ai[1];
    private int LaneIndex => (int)Projectile.ai[2];
    private bool IsSoundAnchor => CornerId % 2 == 0 && LaneIndex == 0;

    private float GetBeamAngle() => CornerId switch
    {
        0 => -DiagAngle,                  // Top-Left -> вправо-вверх
        1 => MathHelper.Pi - DiagAngle,   // Bottom-Right -> влево-вниз
        2 => -MathHelper.Pi + DiagAngle,  // Top-Right -> влево-вверх
        _ => DiagAngle                    // Bottom-Left -> вправо-вниз
    };

    private Vector2 GetScreenOffset()
    {
        const float edgeX = 880f;
        float edgeY = LaneIndex == 0 ? 220f : 405f;
        return CornerId switch
        {
            0 => new Vector2(-edgeX, -edgeY),
            1 => new Vector2(edgeX, edgeY),
            2 => new Vector2(edgeX, -edgeY),
            _ => new Vector2(-edgeX, edgeY)
        };
    }

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2600;
    }

    public override void SetDefaults()
    {
        Projectile.width = 48;
        Projectile.height = 48;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = TotalLife;
    }

    public override bool ShouldUpdatePosition() => false;

    private float GetCurrentBeamLength()
    {
        int e = Elapsed;
        if (e < ChargeTicks)
            return 0f;
        if (e < ChargeTicks + 10)
        {
            float t = (e - ChargeTicks) / 10f;
            return BeamLength * (1f - MathF.Pow(1f - t, 3f));
        }
        return BeamLength;
    }

    public override void AI()
    {
        int targetIdx = (int)Projectile.ai[0];
        if (targetIdx >= 0 && targetIdx < Main.maxPlayers && Main.player[targetIdx].active && !Main.player[targetIdx].dead)
            Projectile.Center = Main.player[targetIdx].Center + GetScreenOffset();

        int e = Elapsed;
        float angle = GetBeamAngle();
        Vector2 dir = angle.ToRotationVector2();
        Vector2 perp = new(-dir.Y, dir.X);
        Projectile.rotation += (CornerId % 2 == 0 ? 1f : -1f) * (e >= ChargeTicks ? 0.095f : 0.045f);

        if (Main.dedServ)
            return;

        if (IsSoundAnchor && targetIdx >= 0 && targetIdx < Main.maxPlayers && Main.player[targetIdx].active)
            {
                Vector2 focus = Main.player[targetIdx].Center;
                if (e >= ChargeTicks && e <= ActiveEndTick)
                {
                    float ramp = Math.Clamp((e - ChargeTicks) / 14f, 0f, 1f);
                    float strength = e < ChargeTicks + 12 ? -0.52f : MathHelper.Lerp(-0.18f, -0.34f, ramp);
                    ScreenPostProcessSystem.TriggerFisheye(focus, strength: strength, radius: 1.18f, decay: 0.085f);
                }
            }

        if (e < ChargeTicks)
        {
            // Втягивание огненных искр в 2.5D-портал во время телеграфа
            if (Main.rand.NextBool(2))
            {
                Vector2 offset = Main.rand.NextVector2CircularEdge(92f, 92f);
                Dust d = Dust.NewDustPerfect(
                    Projectile.Center + offset,
                    Main.rand.NextBool() ? DustID.Torch : DustID.GoldFlame,
                    -offset / 11f,
                    Alpha: 30,
                    Scale: Main.rand.NextFloat(1.3f, 2.2f)
                );
                d.noGravity = true;
            }
        }
        else if (e == ChargeTicks)
        {
            EffectDrawing.SpawnParallaxNeedleWave(
                Projectile.Center, 14, 9f, 22f,
                new Color(255, 108, 22), new Color(255, 246, 200), lengthScale: 1.15f
            );

            if (IsSoundAnchor)
            {
                SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.35f, Volume = 1.1f }, Main.LocalPlayer.Center);
                SoundEngine.PlaySound(SoundID.Roar with { Pitch = 0.15f, Volume = 0.65f }, Main.LocalPlayer.Center);
                MestarienMestari.PulseCamera(Main.LocalPlayer.Center, dir, 13f, 12f, 18);
                ScreenPostProcessSystem.RequestSoftScreenFlash(new Color(255, 118, 28), peakAlpha: 0.24f, fadeInTicks: 2, fadeOutTicks: 18);
            }
        }
        else if (e < ActiveEndTick)
        {
            // Плотный поток раскалённых искр вдоль массивного луча
            float len = GetCurrentBeamLength();
            for (int k = 0; k < 3; k++)
            {
                float along = Main.rand.NextFloat(0f, Math.Min(len, 920f));
                float side = Main.rand.NextFloat(-BeamWidth * 0.48f, BeamWidth * 0.48f);
                Vector2 spawnPos = Projectile.Center + dir * along + perp * side;
                int dustType = k == 0 ? DustID.SolarFlare : (k == 1 ? DustID.GoldFlame : DustID.Torch);

                Dust d = Dust.NewDustPerfect(
                    spawnPos, dustType,
                    dir * Main.rand.NextFloat(22f, 36f) + perp * Main.rand.NextFloat(-2f, 2f),
                    Alpha: 25,
                    Scale: Main.rand.NextFloat(1.4f, 2.5f)
                );
                d.noGravity = true;
            }
        }

        Lighting.AddLight(Projectile.Center, new Vector3(1.35f, 0.52f, 0.12f));
    }

    public override bool CanHitPlayer(Player target) => Elapsed >= ChargeTicks + 5 && Elapsed <= ActiveEndTick;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float len = GetCurrentBeamLength();
        if (len <= 10f)
            return false;

        Vector2 end = Projectile.Center + GetBeamAngle().ToRotationVector2() * len;
        float cp = 0f;
        return Collision.CheckAABBvLineCollision(
            targetHitbox.TopLeft(), targetHitbox.Size(),
            Projectile.Center, end, BeamWidth * 0.88f, ref cp
        );
    }

    public override void OnHitPlayer(Player target, Player.HurtInfo info)
    {
        target.AddBuff(BuffID.OnFire3, 240);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        SpriteBatch sb = Main.spriteBatch;
        Vector2 startScreen = Projectile.Center - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;
        int e = Elapsed;

        float angle = GetBeamAngle();
        Vector2 dir = angle.ToRotationVector2();
        Vector2 perp = new(-dir.Y, dir.X);

        float appear = Math.Clamp(e / 16f, 0f, 1f);
        float disappear = e > ActiveEndTick ? 1f - (e - ActiveEndTick) / (float)(TotalLife - ActiveEndTick) : 1f;
        float alpha = appear * disappear;

        Color darkEmber = new(42, 5, 2);
        Color solarOrange = new(255, 96, 18);
        Color moltenGold = new(255, 206, 72);
        Color whiteCore = new(255, 250, 218);

        float portalRadius = MathHelper.Lerp(62f, 108f, appear) * (e >= ChargeTicks ? (1.06f + 0.04f * MathF.Sin(time * 22f)) : 1f);
        float ignitionFlash = (e >= ChargeTicks && e < ChargeTicks + 18)
            ? 1f - (e - ChargeTicks) / 18f
            : 0f;

        // 1. Телеграф точной ширины массивного луча (границы коридора + ось)
        if (e < ChargeTicks)
        {
            float teleT = e / (float)ChargeTicks;
            float pulse = 0.72f + 0.28f * MathF.Sin(time * (12f + teleT * 26f));
            Texture2D ray = EffectDrawing.ElongatedNeedleRay;
            Vector2 rayOrigin = new(0f, ray.Height * 0.5f);

            // Мягкая внутренняя заливка зоны поражения
            sb.Draw(ray, startScreen, null, EffectDrawing.Emission(solarOrange, (0.12f + 0.22f * teleT) * pulse),
                angle, rayOrigin, new Vector2(BeamLength / ray.Width, (BeamWidth * 1.15f) / ray.Height), SpriteEffects.None, 0f);

            // Две острые направляющие по границам хитбокса
            float halfW = BeamWidth * 0.44f;
            for (int side = -1; side <= 1; side += 2)
            {
                sb.Draw(ray, startScreen + perp * (side * halfW), null, EffectDrawing.Emission(moltenGold, (0.35f + 0.55f * teleT) * pulse),
                    angle, rayOrigin, new Vector2(BeamLength / ray.Width, 5.5f / ray.Height), SpriteEffects.None, 0f);
            }

            // Центральный луч прицела
            sb.Draw(ray, startScreen, null, EffectDrawing.Emission(whiteCore, (0.28f + 0.62f * teleT) * pulse),
                angle, rayOrigin, new Vector2(BeamLength / ray.Width, MathHelper.Lerp(3f, 14f, teleT * teleT) / ray.Height), SpriteEffects.None, 0f);
        }

        float len = GetCurrentBeamLength();
        float widthScale = e > ActiveEndTick
            ? disappear * disappear
            : (e < ChargeTicks + 8 ? MathHelper.Lerp(0.45f, 1f, (e - ChargeTicks) / 8f) : 1f);

        if (len > 4f)
        {
            EffectDrawing.DrawAlchemicalBeam(
                sb: sb,
                startWorld: Projectile.Center + dir * 6f,
                directionAngle: angle,
                lengthPx: len,
                widthPx: BeamWidth * widthScale,
                time: time,
                seed: Projectile.whoAmI * 3.17f,
                darkColor: darkEmber,
                primaryColor: solarOrange,
                coreColor: whiteCore,
                opacity: alpha,
                scrollSpeed: 8.6f,
                drawNozzleBloom: false
            );
        }

        // 3. ПОВЕРХ начала луча: густой bloom + RadialRays + полный 2.5D алхимический круг (полностью прячет стык)
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        sb.Draw(bloom, startScreen, null, EffectDrawing.Emission(solarOrange, 0.92f * alpha),
            0f, bloom.Size() * 0.5f, (portalRadius * 3.4f) / bloom.Width, SpriteEffects.None, 0f);

        EffectDrawing.DrawSapphireRays(
            sb: sb,
            screenPos: startScreen,
            diameterPx: portalRadius * 4.2f,
            rotation: time * 1.4f + Projectile.whoAmI,
            outerColor: darkEmber,
            innerColor: solarOrange,
            coreColor: whiteCore,
            intensity: (e >= ChargeTicks ? 1.55f : 0.85f) * alpha,
            rayDensity: 1.45f,
            coreRadius: 0.20f
        );

        EffectDrawing.DrawPerspectiveAlchemicalCircle(
            sb: sb,
            screenCenter: startScreen,
            radiusPx: portalRadius,
            aimRotation: angle,
            spinRotation: Projectile.rotation,
            opacity: alpha,
            darkColor: darkEmber,
            primaryColor: solarOrange,
            coreColor: moltenGold,
            foreshorten: 0.36f,
            flashProgress: ignitionFlash,
            isFrontRing: false
        );

        if (len > 4f)
        {
            EffectDrawing.DrawPerspectiveAlchemicalCircle(
                sb: sb,
                screenCenter: startScreen + dir * 24f,
                radiusPx: portalRadius * 0.86f * widthScale,
                aimRotation: angle,
                spinRotation: -Projectile.rotation,
                opacity: alpha,
                darkColor: darkEmber,
                primaryColor: moltenGold,
                coreColor: whiteCore,
                foreshorten: 0.36f,
                flashProgress: 0f,
                isFrontRing: true
            );
        }

        return false;
    }
}
/// <summary>
/// Зацикленный вертикальный лазер Фазы 3: выезжает от края экрана к центру и возвращается обратно.
/// ai[0] = target player whoAmI, ai[1] = side (-1 = левый багровый, +1 = правый кислотный), ai[2] = anchorX, velocity.X = speedMultiplier.
/// </summary>
public sealed class ConclaveSweepingLaserProjectile : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.ShadowBeamHostile}";

    public const float OffscreenOffsetX = 940f;
    private const float EdgeOffsetX = 840f;
    private const float CenterStopOffsetX = 46f;
    private const float BeamWidth = 142f;
    private const float BeamHalfWidth = BeamWidth * 0.5f;
    private const float BeamHeight = 2500f;

    private const int TelegraphTicks = 28;
    private const int CenterHoldTicks = 18;
    private const int ExitFadeTicks = 16;

    private float Side => Projectile.ai[1] < 0f ? -1f : 1f;
    private bool IsGreenSide => Side > 0f;
    private float AnchorX => Projectile.ai[2];
    private float SpeedMult => Projectile.localAI[1] > 0.1f ? Projectile.localAI[1] : 1f;
    private int SweepHalfTicks => Math.Max(75, (int)MathF.Round(132f / SpeedMult));
    private int TotalLife => TelegraphTicks + SweepHalfTicks + CenterHoldTicks + SweepHalfTicks + ExitFadeTicks;
    private int Elapsed => TotalLife - Projectile.timeLeft;

    public static int ComputeTotalLife(float speedMult)
    {
        int half = Math.Max(75, (int)MathF.Round(132f / Math.Max(0.5f, speedMult)));
        return TelegraphTicks + half + CenterHoldTicks + half + ExitFadeTicks;
    }

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2800;
    }

    public override void SetDefaults()
    {
        Projectile.width = 48;
        Projectile.height = 48;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 360;
    }

    public override bool ShouldUpdatePosition() => false;

    public static void DismissAllActive()
    {
        int type = ModContent.ProjectileType<ConclaveSweepingLaserProjectile>();
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.type == type && p.timeLeft > ExitFadeTicks)
            {
                p.timeLeft = ExitFadeTicks;
                p.netUpdate = true;
            }
        }
    }

    private float ComputeCurrentOffsetX()
    {
        int e = Elapsed;
        int half = SweepHalfTicks;
        int inwardEnd = TelegraphTicks + half;
        int holdEnd = inwardEnd + CenterHoldTicks;
        int outwardEnd = holdEnd + half;

        if (e < TelegraphTicks)
        {
            float t = e / (float)TelegraphTicks;
            return MathHelper.Lerp(OffscreenOffsetX, EdgeOffsetX, MathHelper.SmoothStep(0f, 1f, t));
        }
        if (e < inwardEnd)
        {
            float t = (e - TelegraphTicks) / (float)half;
            float smooth = 0.5f - 0.5f * MathF.Cos(t * MathHelper.Pi);
            return MathHelper.Lerp(EdgeOffsetX, CenterStopOffsetX, smooth);
        }
        if (e < holdEnd)
            return CenterStopOffsetX;

        if (e < outwardEnd)
        {
            float t = (e - holdEnd) / (float)half;
            float smooth = 0.5f - 0.5f * MathF.Cos(t * MathHelper.Pi);
            return MathHelper.Lerp(CenterStopOffsetX, EdgeOffsetX, smooth);
        }

        float fadeT = (e - outwardEnd) / (float)ExitFadeTicks;
        return MathHelper.Lerp(EdgeOffsetX, OffscreenOffsetX, fadeT * fadeT);
    }

    public override void AI()
    {
        if (Projectile.localAI[0] == 0f)
        {
            Projectile.localAI[0] = 1f;
            Projectile.localAI[1] = Projectile.velocity.X > 0.1f ? Projectile.velocity.X : 1f;
            Projectile.velocity = Vector2.Zero;
            Projectile.timeLeft = TotalLife;
        }

        int targetIdx = (int)Projectile.ai[0];
        float trackY = (targetIdx >= 0 && targetIdx < Main.maxPlayers && Main.player[targetIdx].active)
            ? Main.player[targetIdx].Center.Y
            : Projectile.Center.Y;

        float offsetX = ComputeCurrentOffsetX();
        Projectile.Center = new Vector2(AnchorX + Side * offsetX, trackY);

        int e = Elapsed;
        if (e == TelegraphTicks && !Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item74 with { Pitch = IsGreenSide ? 0.15f : -0.15f, Volume = 0.85f }, Main.LocalPlayer.Center);
            MestarienMestari.PulseCamera(Projectile.Center, new Vector2(-Side, 0f), 7f, 11f, 10);
        }

        // Выброс ParallaxNeedle строго наружу от игровой зоны (в сторону края экрана)
        if (!Main.dedServ && e >= TelegraphTicks && e < TotalLife - ExitFadeTicks)
        {
            Vector2 outwardDir = new(Side, 0f);
            float outwardAngle = outwardDir.ToRotation();
            Color glow = IsGreenSide ? new Color(44, 238, 48) : new Color(245, 22, 58);
            Color core = IsGreenSide ? new Color(226, 255, 178) : new Color(255, 224, 230);

            Vector2 spawnPos = Projectile.Center + new Vector2(Side * BeamHalfWidth * 0.55f, Main.rand.NextFloat(-540f, 540f));
            EffectDrawing.SpawnParallaxNeedleWave(
                epicenterWorld: spawnPos,
                count: 2,
                minSpeed: 10f,
                maxSpeed: 24f,
                glowColor: glow,
                coreColor: core,
                drag: 0.90f,
                minLife: 14,
                maxLife: 24,
                lengthScale: 0.98f,
                coneAngle: outwardAngle,
                coneSpread: 0.95f
            );
        }
    }

    public override bool CanHitPlayer(Player target) => Elapsed >= TelegraphTicks && Elapsed < TotalLife - ExitFadeTicks;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (Elapsed < TelegraphTicks || Elapsed >= TotalLife - ExitFadeTicks)
            return false;

        Rectangle beamRect = new(
            (int)(Projectile.Center.X - BeamHalfWidth * 0.82f),
            (int)(Projectile.Center.Y - BeamHeight * 0.5f),
            (int)(BeamWidth * 0.82f),
            (int)BeamHeight
        );
        return beamRect.Intersects(targetHitbox);
    }

    public override void OnHitPlayer(Player target, Player.HurtInfo info)
    {
        target.AddBuff(IsGreenSide ? BuffID.Venom : BuffID.OnFire3, 180);
    }

   public override bool PreDraw(ref Color lightColor)
    {
        if (MestarienScenePass.IsDrawingColored)
            return false;

        DrawBeamVisual(Main.spriteBatch);
        return false;
    }

    internal void DrawBeamVisual(SpriteBatch sb)
    {
        float time = Main.GlobalTimeWrappedHourly;
        int e = Elapsed;

        float appear = Math.Clamp(e / 14f, 0f, 1f);
        float disappear = Math.Clamp(Projectile.timeLeft / (float)ExitFadeTicks, 0f, 1f);
        float alpha = appear * disappear;
        if (alpha <= 0.01f)
            return;

        bool armed = e >= TelegraphTicks && e < TotalLife - ExitFadeTicks;
        Color dark    = IsGreenSide ? new(6, 26, 8)      : new(22, 2, 8);
        Color primary = IsGreenSide ? new(44, 238, 48)   : new(235, 22, 56);
        Color core    = IsGreenSide ? new(226, 255, 172) : new(255, 224, 230);

        float widthScale = armed
            ? (0.96f + 0.04f * MathF.Sin(time * 22f))
            : MathHelper.Lerp(0.32f, 0.85f, Math.Clamp(e / (float)TelegraphTicks, 0f, 1f));

        Vector2 startWorld = Projectile.Center + new Vector2(0f, BeamHeight * 0.5f);

        EffectDrawing.DrawAlchemicalBeam(
            sb: sb,
            startWorld: startWorld,
            directionAngle: -MathHelper.PiOver2,
            lengthPx: BeamHeight,
            widthPx: BeamWidth * widthScale,
            time: time,
            seed: Projectile.whoAmI * 3.71f,
            darkColor: dark,
            primaryColor: primary,
            coreColor: core,
            opacity: armed ? alpha : alpha * 0.65f,
            scrollSpeed: armed ? 8.2f : 4.2f,
            drawNozzleBloom: false
        );

        // Мягкий рассеивающийся свет наружу (в сторону края экрана)
        Texture2D ribbonTex = EffectDrawing.SoftBeamRibbon;
        for (int layer = 0; layer < 3; layer++)
        {
            float pushOut = BeamHalfWidth * (0.45f + layer * 0.72f);
            float spreadW = BeamWidth * (1.15f + layer * 1.05f);
            float layerAlpha = (armed ? 0.30f : 0.14f) * (1f - layer * 0.26f) * alpha;
            Vector2 glowPos = (Projectile.Center + new Vector2(Side * pushOut, 0f)) - Main.screenPosition;

            sb.Draw(ribbonTex, glowPos, null, EffectDrawing.Emission(primary, layerAlpha),
                -MathHelper.PiOver2, ribbonTex.Size() * 0.5f,
                new Vector2(BeamHeight / ribbonTex.Width, spreadW / ribbonTex.Height), SpriteEffects.None, 0f);
        }

        // Острая внутренняя кромка из HD-молний
        float innerX = Projectile.Center.X - Side * BeamHalfWidth * 0.88f;
        Vector2 topScreen = new Vector2(innerX, Projectile.Center.Y - 680f) - Main.screenPosition;
        Vector2 botScreen = new Vector2(innerX, Projectile.Center.Y + 680f) - Main.screenPosition;
        EffectDrawing.DrawUltraHDLightningCluster(
            sb, topScreen, botScreen, time * 1.25f + (IsGreenSide ? 1.5f : 0f),
            opacity: (armed ? 0.90f : 0.42f) * alpha, darkColor: dark, crimsonColor: primary, coreColor: core, sagPx: 0f
        );

    }
}

/// <summary>
/// Безопасный алхимический круг Фазы 3 (механика Arbiter of Ash):
/// мягкий рассеянный свет и radialRays идут строго НАРУЖУ, не попадая внутрь;
/// при детонации взрывная огненная стена с параллакс-эффектом уничтожает всё ЗА пределами круга.
/// ai[0] = target player whoAmI, ai[1] = safeRadiusPx, ai[2] = sequenceIndex (0..4).
/// </summary>
public sealed class ArbiterSafeZoneCircleProjectile : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.ShadowBeamHostile}";

    public const int TelegraphTicks = 96; // 1.6 сек на считывание и перелёт
    public const int BlastTicks = 36;     // Длительность параллакс-взрыва
    public const int ChainStepTicks = 86; // Шаг появления следующих кругов из 5 (следующий виден чуть до взрыва текущего)
    private const int TotalLife = TelegraphTicks + BlastTicks;
    private const float RingHalfThickness = 5.5f;

    private float SafeRadius => Math.Max(32f, Projectile.ai[1]);
    private bool IsCorridorFinale => Projectile.ai[2] >= 10f;
    private int SequenceIndex => (int)Projectile.ai[2] % 10;
    private int Elapsed => TotalLife - Projectile.timeLeft;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 3000;
    }

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.hostile = false; // Урон наносим вручную инверсной проверкой (снаружи круга)
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = TotalLife;
    }

    public override bool ShouldUpdatePosition() => false;

    public override void AI()
    {
        int e = Elapsed;
        Projectile.rotation += e < TelegraphTicks ? 0.032f : 0.085f;

        if (e == 1 && !Main.dedServ)
            SoundEngine.PlaySound(SoundID.Item29 with { Pitch = -0.15f + SequenceIndex * 0.09f, Volume = 0.85f }, Projectile.Center);

        // Втягивающиеся к внешнему ободу искры во время телеграфа (снаружи -> к границе, внутрь не залетают)
        if (!Main.dedServ && e < TelegraphTicks && Main.rand.NextBool(2))
        {
            float ang = Main.rand.NextFloat(MathHelper.TwoPi);
            Vector2 outDir = ang.ToRotationVector2();
            float r = SafeRadius + Main.rand.NextFloat(16f, 95f);
            Dust d = Dust.NewDustPerfect(
                Projectile.Center + outDir * r,
                Main.rand.NextBool() ? DustID.Torch : DustID.GoldFlame,
                outDir * Main.rand.NextFloat(3.5f, 8.5f),
                Alpha: 35,
                Scale: Main.rand.NextFloat(1.2f, 2.0f)
            );
            d.noGravity = true;
        }

        // Момент детонации: всё за пределами SafeRadius выжигается
        if (e == TelegraphTicks)
        {
            TriggerOutsideDetonation();
        }

        // В первые 10 тиков взрыва продолжаем кидать параллакс-частицы от кромки в экран
        if (!Main.dedServ && e >= TelegraphTicks && e < TelegraphTicks + 12)
        {
            for (int k = 0; k < 14; k++)
            {
                float ang = Main.rand.NextFloat(MathHelper.TwoPi);
                Vector2 dir = ang.ToRotationVector2();
                int dustType = k % 3 == 0 ? DustID.SolarFlare : (k % 3 == 1 ? DustID.GoldFlame : DustID.Torch);
                Dust d = Dust.NewDustPerfect(
                    Projectile.Center + dir * (SafeRadius + Main.rand.NextFloat(6f, 45f)),
                    dustType,
                    dir * Main.rand.NextFloat(24f, 48f),
                    Alpha: 20,
                    Scale: Main.rand.NextFloat(1.9f, 3.3f)
                );
                d.noGravity = true;
            }
        }
        // Мощный взрывной MotionBlur + RadialBlur (для финала коридора — втягивание экрана внутрь пентаграммы)
        int blurWindow = IsCorridorFinale ? 30 : 24;
        if (!Main.dedServ && e >= TelegraphTicks && e < TelegraphTicks + blurWindow)
        {
            float mbFade = MathF.Pow(1f - (e - TelegraphTicks) / (float)blurWindow, 1.30f);
            Player local = Main.LocalPlayer;
            Vector2 radialDir = ((local.active ? local.Center : Projectile.Center) - Projectile.Center).SafeNormalize(Vector2.UnitY);

            ScreenPostProcessSystem.RequestNineLivesPostProcess(new NineLivesPostProcessParams
            {
                Active = true,
                PlayerWorldCenter = Projectile.Center,
                VelocityUv = (IsCorridorFinale ? -radialDir : radialDir) * (0.024f * mbFade),
                ReverseFisheyeStrength = IsCorridorFinale ? -0.62f * mbFade : 0f,
                MotionBlurStrength = (IsCorridorFinale ? 0.48f : 0.58f) * mbFade,
                RadialBlurStrength = (IsCorridorFinale ? 0.82f : 0.42f) * mbFade,
                FogDensity = 0f,
                FogTurbulence = 0f,
                FogClearRadius = 1f,
                FogDarkColor = Color.Black,
                FogScatterColor = Color.Black
            });
        }

        Lighting.AddLight(Projectile.Center, new Vector3(1.25f, 0.55f, 0.16f));
    }

    private void TriggerOutsideDetonation()
    {
        float safeR = SafeRadius;
        MestarienMestari.PulseCamera(Projectile.Center, Vector2.UnitY, 30f, 16f, 32);

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.30f + SequenceIndex * 0.06f, Volume = 1.20f }, Projectile.Center);
            SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.20f + SequenceIndex * 0.07f, Volume = 1.10f }, Projectile.Center);

            if (IsCorridorFinale)
            {
                // Экран втягивается в центральную пентаграмму + жёсткий ЧБ + агрессивный PixelSort
                ScreenPostProcessSystem.RequestWorldSpaceWarp(
                    worldCenter: Projectile.Center,
                    strength: 1.95f,
                    powerScale: 0.58f,
                    maxRadius: 1.18f,
                    chroma: 0.016f,
                    rise: 0.95f,
                    fall: 0.055f
                );
                ScreenPostProcessSystem.TriggerFisheye(Projectile.Center, strength: -0.74f, radius: 1.35f, decay: 0.06f);
                ScreenPostProcessSystem.TriggerNuclearBw(
                    worldCenter: Projectile.Center,
                    strength: 1.0f,
                    contrast: 14.0f,
                    flashBoost: 0.0f,
                    decay: 0.06f
                );
                ScreenPostProcessSystem.TriggerPixelSort(
                    worldCenter: Projectile.Center,
                    strength: 1.0f,
                    angle: Projectile.rotation,
                    threshold: 0.07f,
                    streakLength: 0.35f,
                    decay: 0.065f
                );
                ScreenPostProcessSystem.RequestSoftScreenFlash(Color.White, peakAlpha: 0.45f, fadeInTicks: 2, fadeOutTicks: 24, worldCenter: Projectile.Center);
            }
            else
            {
                ScreenPostProcessSystem.TriggerNuclearBw(
                    worldCenter: Projectile.Center,
                    strength: 1.0f,
                    contrast: 10.5f,
                    flashBoost: 0.0f,
                    decay: 0.10f
                );
                ScreenPostProcessSystem.TriggerFisheye(Projectile.Center, strength: 0.48f, radius: 1.25f, decay: 0.085f);
                ScreenPostProcessSystem.TriggerPixelSort(
                    worldCenter: Projectile.Center,
                    strength: 1.0f,
                    angle: Projectile.rotation,
                    threshold: 0.11f,
                    streakLength: 0.28f,
                    decay: 0.10f
                );
                ScreenPostProcessSystem.RequestSoftScreenFlash(new Color(255, 118, 28), peakAlpha: 0.42f, fadeInTicks: 2, fadeOutTicks: 22, worldCenter: Projectile.Center);
            }
        }

        // 1. Инверсная проверка урона: всё за пределами круга получает сокрушительный удар
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player p = Main.player[i];
            if (!p.active || p.dead)
                continue;

            float dist = Vector2.Distance(p.Center, Projectile.Center);
            if (dist > 2800f)
                continue;

            // +6px мягкого допуска на самой кромке кольца
            if (dist > safeR + 6f)
            {
                if (p.whoAmI == Main.myPlayer)
                {
                    p.AddBuff(BuffID.OnFire3, 300);
                    p.Hurt(
                        Terraria.DataStructures.PlayerDeathReason.ByCustomReason(
                            Terraria.Localization.NetworkText.FromLiteral($"{p.name} was consumed outside the Conclave Sigil.")
                        ),
                        Projectile.damage * 3,
                        Math.Sign(p.Center.X - Projectile.Center.X)
                    );
                }
            }
        }

        // 2. Мощный параллакс-выброс ParallaxNeedle по всему периметру строго НАРУЖУ
        const int emitterCount = 12;
        for (int s = 0; s < emitterCount; s++)
        {
            float ang = s * (MathHelper.TwoPi / emitterCount) + Projectile.rotation;
            Vector2 dir = ang.ToRotationVector2();
            Vector2 rimPos = Projectile.Center + dir * (safeR + 10f);

            EffectDrawing.SpawnParallaxNeedleWave(
                epicenterWorld: rimPos,
                count: 5,
                minSpeed: 18f,
                maxSpeed: 46f,
                glowColor: new Color(255, 112, 24),
                coreColor: new Color(255, 248, 212),
                drag: 0.93f,
                minLife: 18,
                maxLife: 32,
                lengthScale: 1.75f,
                coneAngle: ang,
                coneSpread: 0.55f
            );
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (MestarienScenePass.IsDrawingColored)
            return false;

        DrawCircleVisual(Main.spriteBatch);
        return false;
    }

    internal void DrawCircleVisual(SpriteBatch sb)
    {
        Vector2 screenCenter = Projectile.Center - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;
        int e = Elapsed;
        float r = SafeRadius;

        Color darkEmber = new(32, 6, 4);
        Color crimsonFlame = new(235, 42, 22);
        Color solarOrange = new(255, 128, 28);
        Color moltenGold = new(255, 216, 84);
        Color whiteCore = new(255, 250, 224);

        Texture2D ribbonTex = EffectDrawing.SoftBeamRibbon;
        Texture2D bloomTex = EffectDrawing.SoftBloomCircle;
        Texture2D needleTex = EffectDrawing.ElongatedNeedleRay;
        Texture2D starTex = EffectDrawing.PointedStarRay;

        // =====================================================================
        // ФАЗА 1: ТЕЛЕГРАФ (0..TelegraphTicks - 1)
        // Мягкий рассеянный свет и radialRays идут строго НАРУЖУ (внутри чисто)
        // =====================================================================
        if (e < TelegraphTicks)
        {
            float t = e / (float)TelegraphTicks;
            float appear = Math.Clamp(e / 14f, 0f, 1f);
            float urgentPulse = 0.80f + 0.20f * MathF.Sin(time * (10f + t * 28f));

            // 1. Мягкие рассеивающиеся слои света строго СНАРУЖИ от кромки (не затекают внутрь)
            const int glowSegments = 20;
            for (int layer = 0; layer < 3; layer++)
            {
                float spreadW = 72f + layer * 84f;
                float layerR = r + RingHalfThickness + spreadW * 0.48f + layer * 16f;
                float segLen = (MathHelper.TwoPi * layerR / glowSegments) * 1.40f;
                float layerAlpha = (0.24f + 0.16f * t) * (1f - layer * 0.28f) * appear;

                for (int s = 0; s < glowSegments; s++)
                {
                    float ang = Projectile.rotation * 0.5f + s * (MathHelper.TwoPi / glowSegments);
                    Vector2 glowPos = screenCenter + ang.ToRotationVector2() * layerR;
                    sb.Draw(
                        ribbonTex, glowPos, null, EffectDrawing.Emission(solarOrange, layerAlpha),
                        ang + MathHelper.PiOver2, ribbonTex.Size() * 0.5f,
                        new Vector2(segLen / ribbonTex.Width, spreadW / ribbonTex.Height),
                        SpriteEffects.None, 0f
                    );
                }
            }
            // 1b. Мягкие внешние облака рассеянного света строго СНАРУЖИ от кромки
            const int outerBlooms = 10;
            float bloomDiam = 240f;
            float bloomR = r + RingHalfThickness + bloomDiam * 0.48f;
            for (int b = 0; b < outerBlooms; b++)
            {
                float ang = -Projectile.rotation * 0.4f + b * (MathHelper.TwoPi / outerBlooms);
                Vector2 bPos = screenCenter + ang.ToRotationVector2() * bloomR;
                sb.Draw(
                    bloomTex, bPos, null,
                    EffectDrawing.Emission(crimsonFlame, (0.18f + 0.14f * t) * appear),
                    0f, bloomTex.Size() * 0.5f, bloomDiam / bloomTex.Width,
                    SpriteEffects.None, 0f
                );
            }

            // 2b. Алхимическая печать и руническое кольцо по контуру безопасной зоны
            Texture2D runeRingTex = EffectDrawing.DemonicRuneRing;
            EffectDrawing.DrawDemonicHexSeal(
                sb: sb,
                screenCenter: screenCenter,
                radiusPx: r,
                rotation: Projectile.rotation * 1.15f,
                intensity: (0.48f + 0.40f * t) * appear,
                primaryColor: solarOrange,
                accentColor: moltenGold,
                blackOuterRing: false,
                includePentagram: true,
                transformMatrix: Main.GameViewMatrix.TransformationMatrix
            );
            sb.Draw(
                runeRingTex,
                screenCenter,
                null,
                EffectDrawing.Emission(moltenGold, (0.55f + 0.40f * t) * appear),
                -Projectile.rotation * 1.45f,
                runeRingTex.Size() * 0.5f,
                ((r + RingHalfThickness) * 2.08f) / runeRingTex.Width,
                SpriteEffects.None,
                0f
            );

            // 2. Внешние radialRays, расходящиеся от кромки наружу
            EffectDrawing.DrawRingOutwardRays(
                sb: sb,
                worldCenter: Projectile.Center,
                radiusPx: r,
                halfThicknessPx: RingHalfThickness,
                rotation: Projectile.rotation,
                intensity: (0.45f + 0.55f * t) * appear,
                outerColor: crimsonFlame,
                innerColor: moltenGold,
                transformMatrix: Main.GameViewMatrix.TransformationMatrix
            );

            // 3. Чёткая 1:1 граница безопасной зоны + сжимающееся к ней кольцо таймера
            EffectDrawing.DrawExactHazardRing(
                sb, Projectile.Center, r, RingHalfThickness, Projectile.rotation,
                alpha: (0.75f + 0.25f * t) * appear * urgentPulse,
                armed: t > 0.72f,
                darkColor: darkEmber, primaryColor: solarOrange, accentColor: whiteCore
            );

            // Внешнее сжимающееся кольцо-таймер (сходится точно к безопасной границе в момент взрыва)
            float countdownR = MathHelper.Lerp(r + 145f, r, t * t);
            EffectDrawing.DrawExactHazardRing(
                sb, Projectile.Center, countdownR, 3.0f, -Projectile.rotation * 1.4f,
                alpha: (0.35f + 0.65f * t) * appear,
                armed: false,
                darkColor: darkEmber, primaryColor: moltenGold, accentColor: whiteCore
            );

            EffectDrawing.DrawRunicArc(
                sb: sb,
                screenCenter: screenCenter,
                word: "ASH ",
                radiusPx: r + 24f,
                centerAngle: -time * 1.6f + SequenceIndex,
                glyphSizePx: 16f,
                thicknessPx: 2.8f,
                darkColor: darkEmber,
                glowColor: solarOrange,
                coreColor: moltenGold,
                opacity: 0.78f * appear
            );
            return;
        }

        DrawArbiterBlast(sb, Projectile, r, e - TelegraphTicks, IsCorridorFinale, false);
    }

    internal static void DrawArbiterBlast(SpriteBatch sb, Projectile source, float r, int blastAge, bool vortex, bool ruby)
    {
        Vector2 screenCenter = source.Center - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;
        Color darkEmber = new(32, 6, 4);
        Color crimsonFlame = ruby ? new Color(218, 5, 39) : new Color(235, 42, 22);
        Color solarOrange = ruby ? new Color(255, 50, 81) : new Color(255, 128, 28);
        Color moltenGold = ruby ? new Color(255, 203, 216) : new Color(255, 216, 84);
        Color whiteCore = new(255, 250, 224);
        Texture2D ribbonTex = EffectDrawing.SoftBeamRibbon;
        Texture2D bloomTex = EffectDrawing.SoftBloomCircle;
        Texture2D needleTex = EffectDrawing.ElongatedNeedleRay;
        Texture2D starTex = EffectDrawing.PointedStarRay;
        float reach = ruby ? Math.Max(1f, (new Vector2(Main.screenWidth, Main.screenHeight) / Main.GameViewMatrix.Zoom).Length() / 2100f) : 1f;
        // =====================================================================
        // ФАЗА 2: ПАРАЛЛАКС-ВЗРЫВ НАРУЖУ (языки пламени летят от кромки в экран)
        // Внутри безопасного круга — спокойный чистый центр ("глаз бури")
        // =====================================================================
        float blastT = Math.Clamp(blastAge / (float)BlastTicks, 0f, 1f);
        float blastEase = 1f - MathF.Pow(1f - blastT, 2.8f);
        float blastFade = MathF.Pow(1f - blastT, 1.35f);
        Vector2 needleOrigin = new(0f, needleTex.Height * 0.5f);
        Vector2 ribbonOrigin = new(0f, ribbonTex.Height * 0.5f);

        // 3 слоя параллакса: от задней плазменной стены до передних раскалённых языков, ускоряющихся в камеру
        const int rayCount = 36;
        for (int layer = 0; layer < 3; layer++)
        {
            float parallaxSpeed = 1f + layer * 0.95f;
            float startDist = r + MathHelper.Lerp(0f, 220f * parallaxSpeed, blastT * blastT);
            float rayLength = reach * MathHelper.Lerp(1450f, 2100f, blastEase) * (0.85f + layer * 0.25f);
            float baseThick = (layer == 0 ? 155f : (layer == 1 ? 86f : 34f)) * MathHelper.Lerp(1.35f, 0.45f, blastT);
            Color col = layer == 0 ? crimsonFlame : (layer == 1 ? solarOrange : whiteCore);
            float layerAlpha = (layer == 0 ? 0.78f : (layer == 1 ? 0.92f : 0.98f)) * blastFade;
            Texture2D tex = layer == 0 ? ribbonTex : needleTex;
            Vector2 origin = layer == 0 ? ribbonOrigin : needleOrigin;

            for (int i = 0; i < rayCount; i++)
            {
                float jitter = MathF.Sin(source.whoAmI * 5.3f + i * 3.7f + layer * 2.1f) * 0.045f;
                float ang = i * (MathHelper.TwoPi / rayCount) + layer * 0.085f + jitter;
                Vector2 dir = ang.ToRotationVector2();
                float radialJitter = (0.78f + 0.44f * MathF.Abs(MathF.Sin(i * 4.3f + layer * 1.9f)));
                Vector2 rayStart = screenCenter + dir * (startDist + (i % 3) * 12f * layer);

                sb.Draw(
                    tex,
                    rayStart,
                    null,
                    EffectDrawing.Emission(col, layerAlpha * radialJitter),
                    ang,
                    origin,
                    new Vector2(rayLength / tex.Width, (baseThick * radialJitter) / tex.Height),
                    SpriteEffects.None,
                    0f
                );
            }
        }

        // Летящие "в экран" раскалённые сгустки пламени (увеличиваются и ускоряются по мере удаления от круга)
        const int embersCount = 24;
        for (int k = 0; k < embersCount; k++)
        {
            float seed = source.whoAmI * 7.1f + k * 2.91f;
            float ang = k * (MathHelper.TwoPi / embersCount) + MathF.Sin(seed) * 0.14f;
            float depthMult = 0.65f + (k % 4) * 0.42f;
            float travel = r + 18f + MathF.Pow(blastT, 0.75f) * 1280f * depthMult;
            float perspectiveScale = (28f + blastT * 115f * depthMult);
            Vector2 pos = screenCenter + ang.ToRotationVector2() * travel;

            sb.Draw(
                starTex,
                pos,
                null,
                EffectDrawing.Emission(k % 2 == 0 ? moltenGold : whiteCore, 0.90f * blastFade),
                ang,
                starTex.Size() * 0.5f,
                new Vector2((perspectiveScale * 2.8f) / starTex.Width, (perspectiveScale * 0.55f) / starTex.Height),
                SpriteEffects.None,
                0f
            );
            sb.Draw(
                bloomTex,
                pos,
                null,
                EffectDrawing.Emission(solarOrange, 0.45f * blastFade),
                0f,
                bloomTex.Size() * 0.5f,
                (perspectiveScale * 1.45f) / bloomTex.Width,
                SpriteEffects.None,
                0f
            );
        }
        if (vortex)
        {
            EffectDrawing.DrawAccretionVortex(
                worldCenter: source.Center,
                diameterPx: MathHelper.Lerp(r * 6.5f, r * 1.4f, blastEase),
                intensity: 1.85f * blastFade,
                suctionSpeed: 10.5f,
                darkColor: darkEmber,
                primaryColor: solarOrange,
                coreColor: whiteCore
            );
            EffectDrawing.DrawVortexSuctionArms(
                sb: sb,
                centerScreen: screenCenter,
                time: time * 8.0f,
                armCount: 8,
                outerRadiusPx: MathHelper.Lerp(620f, r, blastEase),
                innerRadiusPx: r * 0.45f,
                twistRadians: 3.6f,
                maxThicknessPx: 11f,
                darkColor: darkEmber,
                glowColor: solarOrange,
                coreColor: whiteCore,
                opacity: 0.96f * blastFade
            );
        }

        // Обод безопасной зоны остаётся резким поверх взрыва, чтобы чётко выделять "глаз бури"
        EffectDrawing.DrawExactHazardRing(
            sb, source.Center, r, RingHalfThickness * 1.4f, source.rotation,
            alpha: blastFade, armed: true,
            darkColor: darkEmber, primaryColor: whiteCore, accentColor: moltenGold
        );

    }

}
/// <summary>
/// Верхний алхимический портал Фазы 3: выстреливает вверх малые пилы плотным V-фонтаном,
/// падающим по всему центральному коридору, + брызги крови и оранжевые искры ParallaxNeedle.
/// ai[0] = target player whoAmI, ai[1] = slot (0..2), ai[2] = orbCount.
/// </summary>
public sealed class AlchemicalBallisticPortalProjectile : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.ShadowBeamHostile}";

    public const int TotalLife = 600; // 10 секунд

    private int TargetIndex => (int)Projectile.ai[0];
    private int Slot => (int)Projectile.ai[1];
    private int OrbCount => (int)Math.Clamp(Projectile.ai[2], 0f, 12f);
    private int Elapsed => TotalLife - Projectile.timeLeft;

    public static Vector2 GetTopOffset(int slot) => slot switch
    {
        0 => new Vector2(-270f, -355f),
        1 => new Vector2(0f, -375f),
        _ => new Vector2(270f, -355f)
    };

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1800;
    }

    public override void SetDefaults()
    {
        Projectile.width = 40;
        Projectile.height = 40;
        Projectile.hostile = false;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = TotalLife;
    }

    public override bool ShouldUpdatePosition() => false;

    public override void AI()
    {
        int targetIdx = TargetIndex;
        if (targetIdx < 0 || targetIdx >= Main.maxPlayers || !Main.player[targetIdx].active || Main.player[targetIdx].dead)
        {
            Projectile.Kill();
            return;
        }

        Player target = Main.player[targetIdx];
        int e = Elapsed;

        if (Projectile.localAI[1] < 0.5f)
        {
            Projectile.localAI[0] = target.Center.X + GetTopOffset(Slot).X;
            Projectile.localAI[1] = 1f;
        }

        Vector2 desired = new(Projectile.localAI[0], target.Center.Y + GetTopOffset(Slot).Y);
        Projectile.Center = Vector2.Lerp(Projectile.Center, desired, e < 20 ? 0.28f : 0.32f);
        Projectile.rotation += (Slot % 2 == 0 ? 1f : -1f) * 0.085f;

        if (Projectile.localAI[2] > 0f)
            Projectile.localAI[2] = Math.Max(0f, Projectile.localAI[2] - 0.14f);

        // Постоянный поток ParallaxNeedle-игл из верхних порталов (без крови)
        if (!Main.dedServ && e >= 14 && Projectile.timeLeft > 14 && (e + Slot) % 2 == 0)
        {
            Vector2 spawnPos = Projectile.Center + new Vector2(Main.rand.NextFloat(-56f, 56f), Main.rand.NextFloat(-6f, 6f));
            EffectDrawing.SpawnParallaxNeedleWave(
                epicenterWorld: spawnPos,
                count: 3,
                minSpeed: 8f,
                maxSpeed: 22f,
                glowColor: Main.rand.NextBool() ? new Color(255, 118, 22) : new Color(245, 22, 58),
                coreColor: new Color(255, 244, 198),
                drag: 0.90f,
                minLife: 12,
                maxLife: 22,
                lengthScale: 0.85f,
                coneAngle: -MathHelper.PiOver2,
                coneSpread: 1.75f
            );
        }

        int interval = Math.Max(28, 40 - OrbCount / 2);
        if (e >= 36 && e <= TotalLife - 35 && (e + Slot * 11) % interval == 0)
        {
            Projectile.localAI[2] = 1f;

            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                int miniSawType = ModContent.ProjectileType<ConclaveMiniSawbladeProjectile>();
                int shotIdx = (e - 36) / interval;
                float wing = ((shotIdx + Slot) % 2 == 0) ? -1f : 1f;
                float inwardBias = Slot == 0 ? 0.95f : (Slot == 2 ? -0.95f : 0f);

                float vx = inwardBias + wing * Main.rand.NextFloat(0.65f, 2.85f);
                float vy = Main.rand.NextFloat(-7.6f, -4.8f);
                float gravity = Main.rand.NextFloat(0.14f, 0.19f);

                Projectile.NewProjectile(
                    Projectile.GetSource_FromThis(),
                    Projectile.Center + new Vector2(wing * Main.rand.NextFloat(6f, 20f), -10f),
                    new Vector2(vx, vy),
                    miniSawType,
                    Projectile.damage,
                    0f,
                    Main.myPlayer,
                    ai0: gravity
                );
            }

            if (!Main.dedServ)
            {
                EffectDrawing.SpawnParallaxNeedleWave(
                    epicenterWorld: Projectile.Center + new Vector2(0f, -8f),
                    count: 14,
                    minSpeed: 10f,
                    maxSpeed: 28f,
                    glowColor: new Color(255, 132, 24),
                    coreColor: new Color(255, 248, 212),
                    drag: 0.90f,
                    minLife: 14,
                    maxLife: 24,
                    lengthScale: 1.05f,
                    coneAngle: -MathHelper.PiOver2,
                    coneSpread: 1.65f
                );
                EffectDrawing.SpawnParallaxNeedleWave(
                    epicenterWorld: Projectile.Center,
                    count: 8,
                    minSpeed: 6f,
                    maxSpeed: 17f,
                    glowColor: new Color(238, 24, 56),
                    coreColor: new Color(255, 224, 230),
                    drag: 0.88f,
                    minLife: 12,
                    maxLife: 20,
                    lengthScale: 0.85f
                );

                if (Slot == 1 && e % (interval * 2) == 0)
                    SoundEngine.PlaySound(SoundID.Item105 with { Pitch = 0.48f, Volume = 0.42f }, Projectile.Center);
            }
        }

        Lighting.AddLight(Projectile.Center, new Vector3(1.15f, 0.36f, 0.20f));
    }

    public override bool PreDraw(ref Color lightColor)
    {
        SpriteBatch sb = Main.spriteBatch;
        Vector2 screenCenter = Projectile.Center - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;

        float appear = Math.Clamp(Elapsed / 22f, 0f, 1f);
        float disappear = Math.Clamp(Projectile.timeLeft / 24f, 0f, 1f);
        float alpha = appear * disappear;
        if (alpha <= 0.01f)
            return false;

        float flash = Projectile.localAI[2];
        float portalR = MathHelper.Lerp(32f, 94f, appear) * (1f + flash * 0.14f);

        Color dark = new(24, 4, 8);
        Color crimson = new(238, 28, 52);
        Color gold = new(255, 202, 68);
        Color core = new(255, 248, 224);

        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D rune = EffectDrawing.DemonicRuneRing;

        sb.Draw(bloom, screenCenter, null, EffectDrawing.Surface(dark, 0.90f * alpha),
            0f, bloom.Size() * 0.5f, new Vector2((portalR * 2.8f) / bloom.Width, (portalR * 1.35f) / bloom.Height), SpriteEffects.None, 0f);
        sb.Draw(bloom, screenCenter, null, EffectDrawing.Emission(crimson, (0.62f + flash * 0.35f) * alpha),
            0f, bloom.Size() * 0.5f, new Vector2((portalR * 2.4f) / bloom.Width, (portalR * 1.15f) / bloom.Height), SpriteEffects.None, 0f);

        EffectDrawing.DrawSapphireRays(
            sb, screenCenter, portalR * (3.2f + flash * 0.9f), time * 1.4f + Slot,
            crimson, gold, core, (0.75f + flash * 0.65f) * alpha, rayDensity: 1.35f, coreRadius: 0.18f
        );

        // Двойной 2.5D алхимический круг, развёрнутый соплом ВВЕРХ под V-выброс
        EffectDrawing.DrawPerspectiveAlchemicalCircle(
            sb: sb,
            screenCenter: screenCenter,
            radiusPx: portalR,
            aimRotation: -MathHelper.PiOver2,
            spinRotation: Projectile.rotation,
            opacity: alpha,
            darkColor: dark,
            primaryColor: crimson,
            coreColor: gold,
            foreshorten: 0.34f,
            flashProgress: flash,
            isFrontRing: false
        );

        EffectDrawing.DrawPerspectiveAlchemicalCircle(
            sb: sb,
            screenCenter: screenCenter + new Vector2(0f, -18f),
            radiusPx: portalR * 0.72f,
            aimRotation: -MathHelper.PiOver2,
            spinRotation: -Projectile.rotation * 1.45f,
            opacity: alpha * 0.92f,
            darkColor: dark,
            primaryColor: gold,
            coreColor: core,
            foreshorten: 0.34f,
            flashProgress: flash * 0.6f,
            isFrontRing: true
        );

        sb.Draw(rune, screenCenter, null, EffectDrawing.Emission(gold, (0.65f + flash * 0.35f) * alpha),
            Projectile.rotation * 1.2f, rune.Size() * 0.5f,
            new Vector2((portalR * 2.1f) / rune.Width, (portalR * 0.76f) / rune.Height), SpriteEffects.None, 0f);

        return false;
    }
}
/// Колоссальная циркулярная пила из нижнего угла экрана (PNG-спрайт).
/// Смыкается с противоположной пилой снизу по центру (нет места внизу), поочерёдно смещается к центру,
/// алхимический круг вогнан внутрь на заклёпочный обод (0.76*R), летят оранжевые ParallaxNeedle-искры и много крови.
/// ai[0] = target player whoAmI, ai[1] = side (-1 = левая, +1 = правая), ai[2] = anchorX, velocity.X = orbCount.
public sealed class ConclaveSawbladeWallProjectile : ModProjectile
{
    public override string Texture => "helluvia01/Content/Assets/Projectiles/ConclaveColossalSawblade";

    public const int TotalLife = 600;
    public const float OffscreenOffsetX = 1650f;
    private const int SlideInTicks = 36;
    private const int SlideOutTicks = 26;

    // Плавный ритм поочерёдного заезда ровно до центра (левая -> правая -> левая -> правая)
    private const int SurgeStartTick = SlideInTicks + 12;
    private const int SurgeCycleTicks = 140;
    private const int SurgeTelegraphTicks = 24;
    private const int SurgePushEndTick = 74;  // 50 тиков плавного выезда
    private const int SurgeHoldEndTick = 90;  // 16 тиков паузы на центре, затем 50 тиков плавного отката

    private float Side => Projectile.ai[1] < 0f ? -1f : 1f;
    private float AnchorX => Projectile.ai[2];
    private float OrbRatio => Math.Clamp(Projectile.localAI[1] / 12f, 0f, 1f);

    // Выпирают из нижних углов: снизу по центру места нет, на уровне игрока чистый коридор с выпадами влево/вправо
    private float SawRadius => MathHelper.Lerp(820f, 860f, OrbRatio);
    private float TargetOffsetX => MathHelper.Lerp(975f, 945f, OrbRatio);
    private float TargetOffsetY => MathHelper.Lerp(540f, 515f, OrbRatio);
    private float InwardSurgePx
    {
        get
        {
            float reachAtPlayerY = MathF.Sqrt(Math.Max(1f, SawRadius * SawRadius - TargetOffsetY * TargetOffsetY));
            return Math.Max(120f, TargetOffsetX - reachAtPlayerY);
        }
    }
    private int Elapsed => TotalLife - Projectile.timeLeft;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 3600;
    }

    public override void SetDefaults()
    {
        Projectile.width = 96;
        Projectile.height = 96;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = TotalLife;
    }

    public override bool ShouldUpdatePosition() => false;

    private bool IsSurgeTelegraphing(int e)
    {
        if (e < SurgeStartTick || Projectile.timeLeft <= SlideOutTicks + 18)
            return false;

        int cycle = (e - SurgeStartTick) / SurgeCycleTicks;
        bool myTurn = (cycle % 2 == 0) ? Side < 0f : Side > 0f;
        int local = (e - SurgeStartTick) % SurgeCycleTicks;
        return myTurn && local < SurgeTelegraphTicks;
    }

    private float GetInwardSurgeOffset(int e)
    {
        if (e < SurgeStartTick || Projectile.timeLeft <= SlideOutTicks + 18)
            return 0f;

        int cycle = (e - SurgeStartTick) / SurgeCycleTicks;
        bool myTurn = (cycle % 2 == 0) ? Side < 0f : Side > 0f;
        if (!myTurn)
            return 0f;

        int local = (e - SurgeStartTick) % SurgeCycleTicks;
        if (local < SurgeTelegraphTicks)
            return 0f;
        if (local < SurgePushEndTick)
        {
            float t = (local - SurgeTelegraphTicks) / (float)(SurgePushEndTick - SurgeTelegraphTicks);
            float ease = 0.5f - 0.5f * MathF.Cos(t * MathHelper.Pi);
            return InwardSurgePx * ease;
        }
        if (local < SurgeHoldEndTick)
            return InwardSurgePx;

        float backT = (local - SurgeHoldEndTick) / (float)(SurgeCycleTicks - SurgeHoldEndTick);
        float backEase = 0.5f - 0.5f * MathF.Cos(backT * MathHelper.Pi);
        return InwardSurgePx * (1f - backEase);
    }

    private Vector2 GetCurrentCenterOffset()
    {
        int e = Elapsed;
        float surge = GetInwardSurgeOffset(e);
        float tx = TargetOffsetX - surge;
        float ty = TargetOffsetY;

        if (e < SlideInTicks)
        {
            float t = MathHelper.SmoothStep(0f, 1f, e / (float)SlideInTicks);
            return new Vector2(
                MathHelper.Lerp(OffscreenOffsetX, TargetOffsetX, t),
                MathHelper.Lerp(TargetOffsetY + 380f, TargetOffsetY, t)
            );
        }

        if (Projectile.timeLeft <= SlideOutTicks)
        {
            float outT = 1f - Projectile.timeLeft / (float)SlideOutTicks;
            float ease = outT * outT;
            return new Vector2(
                MathHelper.Lerp(tx, OffscreenOffsetX, ease),
                MathHelper.Lerp(ty, TargetOffsetY + 380f, ease)
            );
        }

        return new Vector2(tx, ty);
    }

    public override void AI()
    {
        if (Projectile.localAI[0] == 0f)
        {
            Projectile.localAI[0] = 1f;
            Projectile.localAI[1] = Projectile.velocity.X;
            Projectile.velocity = Vector2.Zero;
        }

        int targetIdx = (int)Projectile.ai[0];
        float desiredBaseY = (targetIdx >= 0 && targetIdx < Main.maxPlayers && Main.player[targetIdx].active)
            ? Main.player[targetIdx].Center.Y
            : Projectile.Center.Y - TargetOffsetY;

        if (Projectile.localAI[2] == 0f)
            Projectile.localAI[2] = desiredBaseY;
        else
            Projectile.localAI[2] = MathHelper.Lerp(Projectile.localAI[2], desiredBaseY, 0.22f);

        int e = Elapsed;
        bool telegraphing = IsSurgeTelegraphing(e);
        float surgePx = GetInwardSurgeOffset(e);
        Vector2 off = GetCurrentCenterOffset();
        Vector2 rumble = telegraphing ? Main.rand.NextVector2Circular(6f, 6f) : Vector2.Zero;

        Projectile.Center = new Vector2(AnchorX + Side * off.X, Projectile.localAI[2] + off.Y) + rumble;

        float spinSpeed = 0.046f + (telegraphing ? 0.025f : 0f) + (surgePx / Math.Max(1f, InwardSurgePx)) * 0.032f;
        Projectile.rotation += (Side < 0f ? 1f : -1f) * spinSpeed;

        float radius = SawRadius;

        if (e >= SurgeStartTick && Projectile.timeLeft > SlideOutTicks + 18)
        {
            int cycle = (e - SurgeStartTick) / SurgeCycleTicks;
            bool myTurn = (cycle % 2 == 0) ? Side < 0f : Side > 0f;
            int local = (e - SurgeStartTick) % SurgeCycleTicks;

            if (myTurn && local == 0 && !Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item22 with { Pitch = -0.18f, Volume = 0.95f }, Main.LocalPlayer.Center);
            else if (myTurn && local == SurgeTelegraphTicks && !Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item23 with { Pitch = -0.35f, Volume = 1.0f }, Main.LocalPlayer.Center);
                MestarienMestari.PulseCamera(Main.LocalPlayer.Center, new Vector2(-Side, 0f), 7f, 11f, 10);
            }
        }

        // Во время выезда мягко выталкиваем игрока вверх/в центр
        if (e < SlideInTicks)
        {
            float pushRadius = radius + 38f;
            for (int i = 0; i < Main.maxPlayers; i++)
            {
                Player p = Main.player[i];
                if (!p.active || p.dead) continue;
                Vector2 fromCenter = p.Center - Projectile.Center;
                float dist = fromCenter.Length();
                if (dist < pushRadius)
                {
                    Vector2 pushDir = dist > 4f ? fromCenter / dist : new Vector2(-Side, -1f).SafeNormalize(Vector2.UnitY);
                    p.Center = Vector2.Lerp(p.Center, Projectile.Center + pushDir * (pushRadius + 14f), 0.25f);
                }
            }
        }

        if (e == SlideInTicks && Side < 0f && !Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item22 with { Pitch = -0.45f, Volume = 1.10f }, Main.LocalPlayer.Center);
            MestarienMestari.PulseCamera(Main.LocalPlayer.Center, Vector2.UnitY, 10f, 12f, 14);
        }

        // Оранжевые ParallaxNeedle-искры + плотные брызги крови вдоль видимой дуги пилы
        if (!Main.dedServ && e >= 10 && Projectile.timeLeft > 10)
        {
            if (Side < 0f && e % 26 == 0)
                SoundEngine.PlaySound(SoundID.Item23 with { Pitch = -0.35f, Volume = 0.45f }, Main.LocalPlayer.Center);

            // Видимая дуга из нижнего угла: левая (-1.38..-0.08), правая (-Pi + 0.08..-Pi + 1.38)
            float minArc = Side < 0f ? -1.38f : -MathHelper.Pi + 0.08f;
            float maxArc = Side < 0f ? -0.08f : -MathHelper.Pi + 1.38f;
            float spinSign = Side < 0f ? 1f : -1f;

            // 1. Много брызг крови с зубьев по касательной
            int bloodCount = telegraphing ? 16 : 11;
            for (int k = 0; k < bloodCount; k++)
            {
                float arcAng = Main.rand.NextFloat(minArc, maxArc);
                Vector2 dir = arcAng.ToRotationVector2();
                Vector2 tangent = new Vector2(-dir.Y, dir.X) * spinSign;
                Vector2 bloodVel = tangent * Main.rand.NextFloat(8f, 22f) + dir * Main.rand.NextFloat(3.5f, 10.5f);

                Dust blood = Dust.NewDustPerfect(
                    Projectile.Center + dir * (radius * Main.rand.NextFloat(0.91f, 0.99f)),
                    DustID.Blood,
                    bloodVel,
                    Alpha: 15,
                    Scale: Main.rand.NextFloat(1.45f, 2.55f)
                );
                blood.noGravity = false;
            }

            // 2. Оранжевые ParallaxNeedle-искры каждый тик
            int sparkBursts = telegraphing ? 3 : 2;
            for (int s = 0; s < sparkBursts; s++)
            {
                float arcAng = Main.rand.NextFloat(minArc, maxArc);
                Vector2 dir = arcAng.ToRotationVector2();
                Vector2 tangent = new Vector2(-dir.Y, dir.X) * spinSign;
                Vector2 edgePos = Projectile.Center + dir * (radius * 0.96f);

                EffectDrawing.SpawnParallaxNeedleWave(
                    epicenterWorld: edgePos,
                    count: telegraphing ? 4 : 3,
                    minSpeed: 14f,
                    maxSpeed: 32f,
                    glowColor: new Color(255, 118, 18),
                    coreColor: new Color(255, 232, 148),
                    drag: 0.90f,
                    minLife: 11,
                    maxLife: 20,
                    lengthScale: 0.92f,
                    coneAngle: tangent.ToRotation(),
                    coneSpread: 0.65f
                );
            }
        }
    }

    public override bool CanHitPlayer(Player target) => Elapsed >= SlideInTicks && Projectile.timeLeft > SlideOutTicks;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (Elapsed < SlideInTicks || Projectile.timeLeft <= SlideOutTicks)
            return false;

        Vector2 pCenter = targetHitbox.Center.ToVector2();
        float pRadius = Math.Min(targetHitbox.Width, targetHitbox.Height) * 0.40f;
        float hitDist = SawRadius * 0.92f + pRadius;

        if (Side < 0f && pCenter.X < Projectile.Center.X)
            return true;
        if (Side > 0f && pCenter.X > Projectile.Center.X)
            return true;

        return Vector2.DistanceSquared(pCenter, Projectile.Center) <= hitDist * hitDist;
    }

    public override void OnHitPlayer(Player target, Player.HurtInfo info)
    {
        target.AddBuff(BuffID.Bleeding, 240);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        SpriteBatch sb = Main.spriteBatch;
        int e = Elapsed;
        float appear = Math.Clamp(e / 16f, 0f, 1f);
        float disappear = Math.Clamp(Projectile.timeLeft / (float)SlideOutTicks, 0f, 1f);
        float alpha = appear * disappear;
        if (alpha <= 0.01f)
            return false;

        Vector2 sawScreen = Projectile.Center - Main.screenPosition;
        float radius = SawRadius;
        float spin = Projectile.rotation;
        bool telegraphing = IsSurgeTelegraphing(e);
        float surgeNorm = GetInwardSurgeOffset(e) / Math.Max(1f, InwardSurgePx);

        Texture2D sawTex = TextureAssets.Projectile[Type].Value;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D shock = EffectDrawing.SoftShockwaveRing;

        Color obsidian = new(14, 4, 8);
        Color bloodRim = new(235, 24, 52);
        Color sparkOrange = new(255, 138, 32);
        Color whiteHot = new(255, 248, 232);

        // 1. Тёмная подложка за диском
        sb.Draw(bloom, sawScreen, null, EffectDrawing.Surface(obsidian, 0.82f * alpha),
            0f, bloom.Size() * 0.5f, (radius * 2.12f) / bloom.Width, SpriteEffects.None, 0f);

        // 2. Основной PNG-спрайт огромной пилы
        float spriteScale = (radius * 2.04f) / sawTex.Width;
        SpriteEffects fx = Side < 0f ? SpriteEffects.None : SpriteEffects.FlipHorizontally;
        Color bodyTint = Color.Lerp(Color.White, new Color(255, 175, 175), telegraphing ? 0.35f : surgeNorm * 0.2f) * alpha;

        sb.Draw(
            sawTex,
            sawScreen,
            null,
            bodyTint,
            spin,
            sawTex.Size() * 0.5f,
            spriteScale,
            fx,
            0f
        );

        // 3. Алхимический круг строго по внутреннему заклёпочному ободу диска (0.71 * R)
        float innerRingRadius = radius * 0.71f;
        float glowBoost = 0.50f + (telegraphing ? 0.38f : 0f) + surgeNorm * 0.22f;

        sb.Draw(shock, sawScreen, null, EffectDrawing.Emission(telegraphing ? sparkOrange : bloodRim, glowBoost * alpha),
            spin, shock.Size() * 0.5f, (innerRingRadius * 2.02f) / shock.Width, SpriteEffects.None, 0f);

        EffectDrawing.DrawExactHazardRing(
            sb: sb,
            worldCenter: Projectile.Center,
            radiusPx: innerRingRadius,
            halfThicknessPx: telegraphing ? 8.5f : 5.5f,
            rotation: spin,
            alpha: (telegraphing ? 0.96f : 0.76f) * alpha,
            armed: Elapsed >= SlideInTicks,
            darkColor: obsidian,
            primaryColor: telegraphing ? sparkOrange : bloodRim,
            accentColor: whiteHot,
            transformMatrix: Main.GameViewMatrix.TransformationMatrix
        );

        return false;
    }
}
/// <summary>
/// Малая циркулярная пила-снаряд (PNG-спрайт), вылетающая вверх V-фонтаном из верхних порталов и падающая вниз.
/// ai[0] = gravity.
/// </summary>
public sealed class ConclaveMiniSawbladeProjectile : ModProjectile
{
    public override string Texture => "helluvia01/Content/Assets/Projectiles/ConclaveMiniSawblade";

    private const float VisualDiameter = 44f;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.TrailCacheLength[Type] = 7;
        ProjectileID.Sets.TrailingMode[Type] = 2;
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1200;
    }

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = 1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 280;
    }

    public override void AI()
    {
        Projectile.localAI[0]++;
        float gravity = Projectile.ai[0] > 0.04f ? Projectile.ai[0] : 0.16f;
        Projectile.velocity.Y = Math.Min(10.2f, Projectile.velocity.Y + gravity);

        float spinDir = Projectile.velocity.X >= 0f ? 1f : -1f;
        Projectile.rotation += spinDir * 0.32f;

        if (!Main.dedServ)
        {
            // Брызги крови с летящей малой пилы
            if (((int)Projectile.localAI[0] + Projectile.whoAmI) % 3 == 0)
            {
                Dust blood = Dust.NewDustPerfect(
                    Projectile.Center + Main.rand.NextVector2Circular(12f, 12f),
                    DustID.Blood,
                    -Projectile.velocity * 0.18f + Main.rand.NextVector2Circular(1.8f, 1.8f),
                    Alpha: 25,
                    Scale: Main.rand.NextFloat(1.05f, 1.65f)
                );
                blood.noGravity = false;
            }

            // Редкие оранжевые искры ParallaxNeedle
            if (((int)Projectile.localAI[0] + Projectile.whoAmI * 3) % 10 == 0)
            {
                EffectDrawing.SpawnParallaxNeedleWave(
                    epicenterWorld: Projectile.Center,
                    count: 1,
                    minSpeed: 3f,
                    maxSpeed: 8f,
                    glowColor: new Color(255, 118, 18),
                    coreColor: new Color(255, 232, 148),
                    drag: 0.86f,
                    minLife: 8,
                    maxLife: 14,
                    lengthScale: 0.42f
                );
            }
        }

        Lighting.AddLight(Projectile.Center, new Vector3(0.85f, 0.16f, 0.22f));
    }

    public override void OnHitPlayer(Player target, Player.HurtInfo info)
    {
        target.AddBuff(BuffID.Bleeding, 180);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        SpriteBatch sb = Main.spriteBatch;
        Texture2D sawTex = TextureAssets.Projectile[Type].Value;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;

        Vector2 screenPos = Projectile.Center - Main.screenPosition;
        float appear = Math.Clamp(Projectile.localAI[0] / 8f, 0f, 1f);
        float fade = appear * Math.Clamp(Projectile.timeLeft / 14f, 0f, 1f);
        float scale = (VisualDiameter / sawTex.Width) * MathHelper.Lerp(0.35f, 1f, appear);
        SpriteEffects fx = Projectile.velocity.X >= 0f ? SpriteEffects.None : SpriteEffects.FlipHorizontally;

        Color crimsonGlow = new(235, 22, 52);

        for (int i = Projectile.oldPos.Length - 1; i >= 1; i--)
        {
            if (Projectile.oldPos[i] == Vector2.Zero)
                continue;
            float t = 1f - i / (float)Projectile.oldPos.Length;
            Vector2 pos = Projectile.oldPos[i] + Projectile.Size * 0.5f - Main.screenPosition;
            sb.Draw(
                sawTex,
                pos,
                null,
                EffectDrawing.Emission(crimsonGlow, 0.36f * t * t * fade),
                Projectile.oldRot[i],
                sawTex.Size() * 0.5f,
                scale * (0.78f + 0.22f * t),
                fx,
                0f
            );
        }

        sb.Draw(
            bloom,
            screenPos,
            null,
            EffectDrawing.Emission(crimsonGlow, 0.58f * fade),
            0f,
            bloom.Size() * 0.5f,
            (VisualDiameter * 1.55f) / bloom.Width,
            SpriteEffects.None,
            0f
        );

        sb.Draw(
            sawTex,
            screenPos,
            null,
            Color.White * fade,
            Projectile.rotation,
            sawTex.Size() * 0.5f,
            scale,
            fx,
            0f
        );

        return false;
    }
}
public sealed class ConclaveHorizontalLaserWallProjectile : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.ShadowBeamHostile}";

    public const int IntroSoloTicks = 36;      // 0..35: только чёрный экран и зелёный игрок-звезда (зум 150% -> 100%)
    public const int SlideInTicks = 24;        // 36..59: заезд верхнего/нижнего лазеров
    public const int StarsStartElapsed = IntroSoloTicks + SlideInTicks; // 60 (ровно 1.0 сек)
    public const int StarBarrageTicks = 720;   // 12 секунд потока встречных звёзд
    public const int LatticePhaseTicks = 168;  // 3 волны Приговора Решётки
    public const int ArbiterFinaleTicks = 112; // Финальный Arbiter-круг в центральной пентаграмме
    public const int FadeOutTicks = 26;

    public const int LatticeStartElapsed = StarsStartElapsed + StarBarrageTicks;     // 780
    public const int ArbiterStartElapsed = LatticeStartElapsed + LatticePhaseTicks;  // 948
    public const int FadeStartElapsed = ArbiterStartElapsed + ArbiterFinaleTicks;    // 1060
    public const int TotalLife = FadeStartElapsed + FadeOutTicks;

    public const float SafeHalfHeight = 250f;
    private const float WallThickness = 160f;
    private const float WallHalfThickness = WallThickness * 0.5f;
    private const float StartOffsetY = 740f;
    private const float BeamLength = 2600f;
    private const float ScreenEdgeHalfW = 910f;

    private float Side => Projectile.ai[0] < 0f ? -1f : 1f;
    public bool IsLeadWall => Side < 0f;
    public Vector2 ArenaCenter => new(Projectile.ai[1], Projectile.ai[2]);
    public bool IsCameraAnchor => Side < 0f && Elapsed < TotalLife - 4;
    public bool ShouldSnapCamera => Side < 0f && Elapsed <= 3;

    // 2 серии резкого мелькания в абсолютный белый (на ~4-й и ~8.5-й секунде звёздного дождя)
    public float WhiteoutStrength
    {
        get
        {
            int e = Elapsed;
            int local = (e >= 281 && e < 329) ? (e - 281)
                : ((e >= 561 && e < 609) ? (e - 561) : -1);
            if (local < 0)
                return 0f;

            // Резкий двойной/тройной impact-flicker: белый -> чёрный провал -> белый -> провал -> белый
            return local switch
            {
                < 8  => 1f,
                < 13 => 0f,
                < 28 => 1f,
                < 33 => 0f,
                < 45 => 1f,
                _    => 0f
            };
        }
    }

    public bool IsWhiteoutActive => WhiteoutStrength > 0.5f;
    private int OrbCount => (int)Math.Clamp(Projectile.localAI[1], 0f, 12f);
    private int Elapsed => TotalLife - Projectile.timeLeft;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 3000;
    }

    public override void SetDefaults()
    {
        Projectile.width = 48;
        Projectile.height = 48;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = TotalLife;
    }

    public override bool ShouldUpdatePosition() => false;

    private float GetCurrentCenterOffsetY()
    {
        float targetOffset = SafeHalfHeight + WallHalfThickness;
        int e = Elapsed;

        if (e < IntroSoloTicks)
            return StartOffsetY + 260f;

        if (e < StarsStartElapsed)
            return MathHelper.Lerp(StartOffsetY, targetOffset, MathHelper.SmoothStep(0f, 1f, (e - IntroSoloTicks) / (float)SlideInTicks));

        if (e >= FadeStartElapsed)
        {
            float outT = (e - FadeStartElapsed) / (float)FadeOutTicks;
            return MathHelper.Lerp(targetOffset, StartOffsetY, outT * outT);
        }

        return targetOffset;
    }

    public override void AI()
    {
        if (Projectile.localAI[0] == 0f)
        {
            Projectile.localAI[0] = 1f;
            Projectile.localAI[1] = Projectile.velocity.X;
            Projectile.velocity = Vector2.Zero;
        }

        int e = Elapsed;
        Vector2 center = ArenaCenter;
        float offsetY = GetCurrentCenterOffsetY();
        float safeHalfH = Math.Max(0f, offsetY - WallHalfThickness);

        Projectile.Center = new Vector2(center.X, center.Y + Side * offsetY);

        // Ведущая стена (верхняя) отвечает за ЧБ-маску, границы экрана и спавн встречных звёзд
        if (Side < 0f)
        {
            float maskAlpha = Math.Clamp(e / 16f, 0f, 1f) * Math.Clamp(Projectile.timeLeft / (float)FadeOutTicks, 0f, 1f);

            if (!Main.dedServ)
            {
                if (e == 281 || e == 561)
                {
                    SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.35f, Volume = 0.90f }, center);
                    MestarienMestari.PulseCamera(center, Vector2.UnitX, 11f, 14f, 10);
                    ScreenPostProcessSystem.TriggerPixelSort(
                        worldCenter: center,
                        strength: 0.92f,
                        angle: 0f,
                        threshold: 0.14f,
                        streakLength: 0.20f,
                        decay: 0.28f
                    );
                }
            // Обратный Fisheye + мягкий красный туман по краям + MotionBlur от движения игрока
                Player local = Main.LocalPlayer;
                Vector2 vel = local.active ? local.velocity : Vector2.Zero;
                float speedFactor = Math.Clamp(vel.Length() / 13f, 0f, 1.35f);
                Vector2 velUv = Vector2.Clamp(vel * 0.0011f, new Vector2(-0.022f), new Vector2(0.022f));
                float fisheyePulse = -0.34f - 0.06f * MathF.Sin(e * 0.075f);
                ScreenPostProcessSystem.RequestVolumetricFog(VolumetricFogParams.Create(
                    worldCenter: center,
                    density: 0.62f * maskAlpha,
                    darkColor: new Color(28, 2, 10),
                    scatterColor: new Color(195, 18, 48),
                    turbulence: 0.95f,
                    clearRadius: 0.28f,
                    underMaskedBw: true
                ));

                // ScreenPostProcessSystem.RequestNineLivesPostProcess(new NineLivesPostProcessParams
                // {
                //     Active = true,
                //     PlayerWorldCenter = center,
                //     VelocityUv = velUv,
                //     ReverseFisheyeStrength = fisheyePulse * maskAlpha,
                //     MotionBlurStrength = (0.04f + speedFactor * 0.22f) * maskAlpha,
                //     RadialBlurStrength = (0.02f + speedFactor * 0.05f) * maskAlpha,
                //     FogDensity = 0f,
                //     FogTurbulence = 0.95f,
                //     FogClearRadius = 0.36f,
                //     FogDarkColor = new Color(28, 2, 10),
                //     FogScatterColor = new Color(185, 16, 48)
                // });

                // Ритмичный горизонтальный PixelSort (растягивает летящие звёзды в кометы)
                if (e >= StarsStartElapsed + 60 && e < LatticeStartElapsed - 20 && (e - StarsStartElapsed) % 140 == 0)
                {
                    ScreenPostProcessSystem.TriggerPixelSort(
                        worldCenter: center,
                        strength: 0.88f,
                        angle: 0f,
                        threshold: 0.16f,
                        streakLength: 0.18f,
                        decay: 0.22f
                    );
                    MestarienMestari.PulseCamera(center, Vector2.UnitX, 7f, 12f, 8);
                }

                // Ударный переход к 3 волнам Решётки
                if (e == LatticeStartElapsed)
                {
                    ScreenPostProcessSystem.TriggerPureInvert(8);
                    ScreenPostProcessSystem.TriggerPixelSort(center, strength: 1.0f, angle: 0f, threshold: 0.12f, streakLength: 0.24f, decay: 0.14f);
                    ScreenPostProcessSystem.RequestSoftScreenFlash(Color.White, peakAlpha: 0.42f, fadeInTicks: 2, fadeOutTicks: 18, worldCenter: center);
                    MestarienMestari.PulseCamera(center, Vector2.UnitY, 18f, 15f, 18);
                }

                // Разноцветные фоновые скоростные иглы (speedlines) с левой и правой кромки экрана
                if (e >= StarsStartElapsed && e < FadeStartElapsed && e % 3 == 0)
                {
                    float edgeSide = (e / 3) % 2 == 0 ? -1f : 1f;
                    var (_, brightCol, coreCol) = ConclaveCrimsonStarProjectile.GetStarPalette(Main.rand.Next(6));
                    Vector2 edgePos = new(center.X + edgeSide * 930f, center.Y + Main.rand.NextFloat(-SafeHalfHeight + 24f, SafeHalfHeight - 24f));

                    EffectDrawing.SpawnParallaxNeedleWave(
                        epicenterWorld: edgePos,
                        count: 2,
                        minSpeed: 16f,
                        maxSpeed: 34f,
                        glowColor: brightCol,
                        coreColor: coreCol,
                        drag: 0.94f,
                        minLife: 14,
                        maxLife: 24,
                        lengthScale: 1.25f,
                        coneAngle: edgeSide < 0f ? 0f : MathHelper.Pi,
                        coneSpread: 0.18f
                    );
                }
            }
            if (e == LatticeStartElapsed)
            {
                int starType = ModContent.ProjectileType<ConclaveCrimsonStarProjectile>();
                for (int i = 0; i < Main.maxProjectiles; i++)
                {
                    Projectile p = Main.projectile[i];
                    if (p.active && p.type == starType)
                        p.Kill();
                }
            }

            // 2. Строго удерживаем игрока внутри коридора по X и Y (лазеры непроходимы, обход = смерть)
            if (e < FadeStartElapsed)
            {
                float clampX = (Main.dedServ ? 900f : Math.Min(ScreenEdgeHalfW, Main.screenWidth * 0.5f)) - 34f;
                float hardLimitY = Math.Max(32f, safeHalfH - 14f);

                for (int i = 0; i < Main.maxPlayers; i++)
                {
                    Player p = Main.player[i];
                    if (!p.active || p.dead || Vector2.Distance(p.Center, center) > 2800f)
                        continue;

                    if (p.Center.X < center.X - clampX)
                    {
                        p.Center = new Vector2(center.X - clampX, p.Center.Y);
                        if (p.velocity.X < 0f) p.velocity.X = 0f;
                    }
                    else if (p.Center.X > center.X + clampX)
                    {
                        p.Center = new Vector2(center.X + clampX, p.Center.Y);
                        if (p.velocity.X > 0f) p.velocity.X = 0f;
                    }

                    float relY = p.Center.Y - center.Y;

                    // Во время заезда стен мягко заводим игрока внутрь коридора
                    if (e < StarsStartElapsed)
                    {
                        if (MathF.Abs(relY) > hardLimitY - 24f)
                        {
                            float targetY = center.Y + MathF.Sign(relY) * (hardLimitY - 28f);
                            p.Center = new Vector2(p.Center.X, MathHelper.Lerp(p.Center.Y, targetY, 0.24f));
                            p.velocity.Y *= 0.7f;
                        }
                        continue;
                    }

                    // Прорыв / телепорт за пределы коридора -> мгновенная казнь
                    if (MathF.Abs(relY) > safeHalfH + 56f)
                    {
                        if (p.whoAmI == Main.myPlayer)
                        {
                            ScreenPostProcessSystem.TriggerPureInvert(14);
                            p.KillMe(
                                Terraria.DataStructures.PlayerDeathReason.ByCustomReason(
                                    Terraria.Localization.NetworkText.FromLiteral($"{p.name} crossed the Sovereign Axis.")
                                ),
                                9999.0,
                                0
                            );
                        }
                        continue;
                    }

                    // Физическая стена лазера: жёстко отбивает обратно в коридор + наносит ожог
                    if (MathF.Abs(relY) > hardLimitY)
                    {
                        float sign = MathF.Sign(relY);
                        p.Center = new Vector2(p.Center.X, center.Y + sign * hardLimitY);
                        p.RemoveAllGrapplingHooks();
                        if (p.velocity.Y * sign > 0f)
                            p.velocity.Y = 0f;
                        p.velocity.Y -= sign * 8.5f;

                        if (p.whoAmI == Main.myPlayer)
                        {
                            p.AddBuff(BuffID.OnFire3, 180);
                            p.Hurt(
                                Terraria.DataStructures.PlayerDeathReason.ByProjectile(p.whoAmI, Projectile.whoAmI),
                                Projectile.damage * 2,
                                0
                            );
                        }
                    }
                }
            }

            if (e == StarsStartElapsed)
            {
                MestarienMestari.PulseCamera(center, Vector2.UnitY, 12f, 12f, 14);
                if (!Main.dedServ)
                    SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.30f, Volume = 1.0f }, center);
            }

            // 3. Поток встречных красных звёзд с левого и правого края (ровно 12 секунд)
            int starInterval = Math.Max(14, 20 - OrbCount / 3);
            if (e >= StarsStartElapsed && e < LatticeStartElapsed - 10 && (e - StarsStartElapsed) % starInterval == 0
                && Main.netMode != NetmodeID.MultiplayerClient)
            {
                float speedBase = MathHelper.Lerp(6.2f, 8.6f, OrbCount / 12f);
                int starType = ModContent.ProjectileType<ConclaveCrimsonStarProjectile>();
                int starDamage = Math.Max(20, (int)(Projectile.damage * 0.85f));
                float spawnHalfW = 970f;
                float minY = center.Y - (SafeHalfHeight - 36f);
                float maxY = center.Y + (SafeHalfHeight - 36f);

                // Левая и правая звезда на разнесённых высотах, чтобы оставлять честные проходы в полёте
                float leftY = Main.rand.NextFloat(minY, maxY);
                float rightY = Main.rand.NextFloat(minY, maxY);
                if (MathF.Abs(leftY - rightY) < 62f)
                    rightY = center.Y - (leftY - center.Y);
                int leftPal = Main.rand.Next(6);
                int rightPal = (leftPal + 1 + Main.rand.Next(5)) % 6; // Всегда разный цвет у встречной пары

                Projectile.NewProjectile(
                    Projectile.GetSource_FromThis(),
                    new Vector2(center.X - spawnHalfW, leftY),
                    new Vector2(speedBase * Main.rand.NextFloat(0.92f, 1.14f), 0f),
                    starType, starDamage, 0f, Main.myPlayer,
                    ai0: center.X, ai1: spawnHalfW + 80f, ai2: leftPal * 10f + Main.rand.NextFloat(0.88f, 1.24f)
                );

                Projectile.NewProjectile(
                    Projectile.GetSource_FromThis(),
                    new Vector2(center.X + spawnHalfW, rightY),
                    new Vector2(-speedBase * Main.rand.NextFloat(0.92f, 1.14f), 0f),
                    starType, starDamage, 0f, Main.myPlayer,
                    ai0: center.X, ai1: spawnHalfW + 80f, ai2: rightPal * 10f + Main.rand.NextFloat(0.88f, 1.24f)
                );

                if (OrbCount >= 6 && ((e - StarsStartElapsed) / starInterval) % 3 == 0)
                {
                    float extraSide = ((e - StarsStartElapsed) / starInterval) % 2 == 0 ? -1f : 1f;
                    float extraY = MathHelper.Lerp(minY, maxY, Main.rand.NextFloat());
                    int extraPal = Main.rand.Next(6);
                    Projectile.NewProjectile(
                        Projectile.GetSource_FromThis(),
                        new Vector2(center.X + extraSide * spawnHalfW, extraY),
                        new Vector2(-extraSide * speedBase * 0.88f, 0f),
                        starType, starDamage, 0f, Main.myPlayer,
                        ai0: center.X, ai1: spawnHalfW + 80f, ai2: extraPal * 10f + 0.92f
                    );
                }
            }
        }

        // Выброс ParallaxNeedle строго наружу от лазеров (вверх от верхнего, вниз от нижнего)
        if (!Main.dedServ && e >= StarsStartElapsed && e < FadeStartElapsed)
        {
            Vector2 outDir = new(0f, Side);
            float outAngle = outDir.ToRotation();
            Vector2 spawnPos = Projectile.Center + new Vector2(Main.rand.NextFloat(-880f, 880f), Side * WallHalfThickness * 0.55f);

            EffectDrawing.SpawnParallaxNeedleWave(
                epicenterWorld: spawnPos,
                count: 3,
                minSpeed: 10f,
                maxSpeed: 26f,
                glowColor: new Color(245, 22, 58),
                coreColor: new Color(255, 226, 232),
                drag: 0.90f,
                minLife: 16,
                maxLife: 26,
                lengthScale: 1.05f,
                coneAngle: outAngle,
                coneSpread: 1.05f
            );
        }
    }

    public override bool CanHitPlayer(Player target) => Elapsed >= StarsStartElapsed && Elapsed < FadeStartElapsed;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (Elapsed < StarsStartElapsed || Elapsed >= FadeStartElapsed)
            return false;

        float safeHalfH = Math.Max(0f, GetCurrentCenterOffsetY() - WallHalfThickness);
        Vector2 pCenter = targetHitbox.Center.ToVector2();
        float pRadius = Math.Min(targetHitbox.Width, targetHitbox.Height) * 0.42f;
        float relY = pCenter.Y - ArenaCenter.Y;

        return Side < 0f
            ? (relY - pRadius) < -safeHalfH
            : (relY + pRadius) > safeHalfH;
    }

    public override void OnHitPlayer(Player target, Player.HurtInfo info)
    {
        target.AddBuff(BuffID.OnFire3, 180);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (MestarienScenePass.IsDrawingColored)
            return false;

        DrawWallVisual(Main.spriteBatch);
        return false;
    }
    internal void DrawCorridorBackdrop(SpriteBatch sb)
    {
        if (Side >= 0f)
            return;

        int e = Elapsed;
        float appear = Math.Clamp(e / 16f, 0f, 1f);
        float disappear = e >= FadeStartElapsed
            ? 1f - MathF.Pow((e - FadeStartElapsed) / (float)FadeOutTicks, 2f)
            : 1f;
        float alpha = appear * disappear;
        if (alpha <= 0.01f)
            return;

        float safeHalfH = Math.Max(40f, GetCurrentCenterOffsetY() - WallHalfThickness);
        float corridorHeight = safeHalfH * 2f + 16f;
        float time = Main.GlobalTimeWrappedHourly;
        bool whiteout = IsWhiteoutActive;

        Vector2 arenaScreen = ArenaCenter - Main.screenPosition;
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Rectangle pixelRect = new(0, 0, 1, 1);
        Texture2D runeRing = EffectDrawing.DemonicRuneRing;
        Texture2D shockRing = EffectDrawing.SoftShockwaveRing;
        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        // Первые 0.6с (зум 150% -> 100%): чистый чёрный экран и только зелёный игрок-звезда по центру
        if (e < IntroSoloTicks)
        {
            float soloAlpha = Math.Clamp(e / 5f, 0f, 1f);
            sb.Draw(
                pixel, arenaScreen, pixelRect, Color.Black * soloAlpha,
                0f, new Vector2(0.5f, 0.5f), new Vector2(3600f, 2400f),
                SpriteEffects.None, 0f
            );
            return;
        }

        // 1. Абсолютная чернота (#000000) или абсолютный белый (#FFFFFF) ровно внутри коридора
        Color voidColor = whiteout ? Color.White : Color.Black;
        sb.Draw(
            pixel,
            arenaScreen,
            pixelRect,
            voidColor * alpha,
            0f,
            new Vector2(0.5f, 0.5f),
            new Vector2(BeamLength, corridorHeight),
            SpriteEffects.None,
            0f
        );

        // 2. Глубинный параллакс-дождь из оккультных глифов (3 слоя глубины, встречные потоки)
        const float spanW = 2160f;
        for (int layer = 0; layer < 3; layer++)
        {
            int count = layer == 0 ? 15 : (layer == 1 ? 11 : 8);
            float dirX = (layer % 2 == 0) ? 1f : -1f;
            float speedPxPerSec = layer == 0 ? 68f : (layer == 1 ? 142f : 245f);
            float glyphScale = layer == 0 ? 0.34f : (layer == 1 ? 0.52f : 0.74f);

            for (int g = 0; g < count; g++)
            {
                Texture2D? glyphTex = EffectDrawing.GetOccultGlyph(layer * 13 + g);
                if (glyphTex == null)
                    continue;

                float seed = layer * 41.7f + g * 17.3f + 3.1f;
                float hX = MathF.Sin(seed * 12.9898f) * 43758.5453f;
                hX -= MathF.Floor(hX);
                float hY = MathF.Sin((seed + 5.3f) * 78.233f) * 43758.5453f;
                hY -= MathF.Floor(hY);
                float hRot = MathF.Sin((seed + 9.1f) * 39.425f) * 43758.5453f;
                hRot -= MathF.Floor(hRot);

                float travel = ((hX * spanW + time * speedPxPerSec * dirX) % spanW + spanW) % spanW;
                float localX = travel - spanW * 0.5f;
                float localY = MathHelper.Lerp(-safeHalfH + 22f, safeHalfH - 22f, hY);
                Vector2 glyphPos = arenaScreen + new Vector2(localX, localY);
                float rot = hRot * MathHelper.TwoPi + time * (0.28f + layer * 0.22f) * dirX;

                if (!whiteout)
                {
                    Color tint = layer == 2 ? new Color(225, 42, 72) : new Color(165, 24, 52);
                    float layerOpacity = (0.07f + layer * 0.045f) * alpha;
                    sb.Draw(
                        glyphTex, glyphPos, null,
                        EffectDrawing.Emission(tint, layerOpacity),
                        rot, glyphTex.Size() * 0.5f, glyphScale,
                        SpriteEffects.None, 0f
                    );
                }
                else
                {
                    // На белой вспышке глифы резко проявляются чёрными чернилами с глубиной контраста
                    float inkOpacity = (0.28f + layer * 0.24f) * alpha;
                    sb.Draw(
                        glyphTex, glyphPos, null,
                        EffectDrawing.Surface(Color.Black, inkOpacity),
                        rot, glyphTex.Size() * 0.5f, glyphScale * 1.08f,
                        SpriteEffects.None, 0f
                    );
                }
            }
        }

        // 3. Скрытая вращающаяся печать-астролябия: еле видна в темноте, резко проявляется чёрными чернилами на вспышке
        float sealPulse = 0.90f + 0.10f * MathF.Sin(time * 4.5f);
        float sealDiam = safeHalfH * 1.85f;

        if (!whiteout)
        {
            sb.Draw(runeRing, arenaScreen, null, EffectDrawing.Emission(new Color(185, 18, 46), 0.16f * sealPulse * alpha),
                time * 0.42f, runeRing.Size() * 0.5f, sealDiam / runeRing.Width, SpriteEffects.None, 0f);
            sb.Draw(shockRing, arenaScreen, null, EffectDrawing.Emission(new Color(220, 155, 62), 0.10f * sealPulse * alpha),
                -time * 0.65f, shockRing.Size() * 0.5f, (sealDiam * 0.72f) / shockRing.Width, SpriteEffects.None, 0f);

            EffectDrawing.DrawRunicArc(
                sb: sb,
                screenCenter: arenaScreen,
                word: "SOVEREIGN AXIS ",
                radiusPx: safeHalfH * 0.86f,
                centerAngle: -time * 0.55f,
                glyphSizePx: 20f,
                thicknessPx: 3.0f,
                darkColor: Color.Black,
                glowColor: new Color(185, 22, 48),
                coreColor: new Color(255, 195, 128),
                opacity: 0.18f * alpha
            );
        }
        else
        {
            sb.Draw(runeRing, arenaScreen, null, EffectDrawing.Surface(Color.Black, 0.90f * alpha),
                time * 0.42f, runeRing.Size() * 0.5f, sealDiam / runeRing.Width, SpriteEffects.None, 0f);
            sb.Draw(shockRing, arenaScreen, null, EffectDrawing.Surface(new Color(24, 24, 30), 0.72f * alpha),
                -time * 0.65f, shockRing.Size() * 0.5f, (sealDiam * 0.72f) / shockRing.Width, SpriteEffects.None, 0f);

            EffectDrawing.DrawRunicArc(
                sb: sb,
                screenCenter: arenaScreen,
                word: "SOVEREIGN AXIS ",
                radiusPx: safeHalfH * 0.86f,
                centerAngle: -time * 0.55f,
                glyphSizePx: 20f,
                thicknessPx: 3.2f,
                darkColor: Color.Black,
                glowColor: Color.Black,
                coreColor: new Color(36, 36, 42),
                opacity: 0.94f * alpha
            );
        }

        // 4. Струна горизонта событий ровно по оси Y = ArenaCenter.Y
        if (!whiteout)
        {
            // В темноте: тончайшая белая нить с мягким багровым ореолом
            sb.Draw(
                pixel, arenaScreen, pixelRect,
                EffectDrawing.Emission(new Color(220, 28, 62), 0.24f * alpha),
                0f, new Vector2(0.5f, 0.5f), new Vector2(BeamLength, 7f),
                SpriteEffects.None, 0f
            );
            sb.Draw(
                pixel, arenaScreen, pixelRect,
                EffectDrawing.Emission(Color.White, 0.58f * alpha),
                0f, new Vector2(0.5f, 0.5f), new Vector2(BeamLength, 1.5f),
                SpriteEffects.None, 0f
            );

            // Реальные зеркальные отблески на струне от пролетающих рядом звёзд
            int starType = ModContent.ProjectileType<ConclaveCrimsonStarProjectile>();
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile p = Main.projectile[i];
                if (!p.active || p.type != starType)
                    continue;

                float dy = MathF.Abs(p.Center.Y - ArenaCenter.Y);
                if (dy > safeHalfH)
                    continue;

                float proximity = 1f - dy / safeHalfH;
                float glintAlpha = (0.14f + 0.58f * proximity * proximity) * alpha;
                var (_, starBright, starCore) = ConclaveCrimsonStarProjectile.GetStarPalette((int)MathF.Floor(p.ai[2] / 10f));
                Vector2 glintPos = new Vector2(p.Center.X, ArenaCenter.Y) - Main.screenPosition;

                float hLen = MathHelper.Lerp(36f, 128f, proximity);
                float vLen = MathHelper.Lerp(10f, 34f, proximity);
                sb.Draw(diamond, glintPos, null, EffectDrawing.Emission(starBright, glintAlpha),
                    0f, diamond.Size() * 0.5f, new Vector2(hLen / diamond.Width, 6.5f / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(diamond, glintPos, null, EffectDrawing.Emission(starCore, glintAlpha * 0.95f),
                    MathHelper.PiOver2, diamond.Size() * 0.5f, new Vector2(vLen / diamond.Width, 3.2f / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(bloom, glintPos, null, EffectDrawing.Emission(starBright, glintAlpha * 0.45f),
                    0f, bloom.Size() * 0.5f, (26f + 28f * proximity) / bloom.Width, SpriteEffects.None, 0f);
            }
        }
        else
        {
            // На белой вспышке: струна чернеет и рвётся резким зигзагом через весь экран
            const int segments = 26;
            const float totalW = 2080f;
            float startX = arenaScreen.X - totalW * 0.5f;
            float stepX = totalW / segments;
            int crackTick = e / 2; // Обновляется каждые 2 тика для живого треска

            Vector2 prevPt = new(startX, arenaScreen.Y);
            for (int s = 1; s <= segments; s++)
            {
                float x = startX + s * stepX;
                float y = arenaScreen.Y;
                if (s < segments)
                {
                    float h = MathF.Sin((crackTick * 19.7f + s * 11.3f) * 43.1f) * 43758.5453f;
                    h -= MathF.Floor(h);
                    float jagged = (h - 0.5f) * 2f;
                    float amp = (s % 4 == 0) ? 54f : 26f;
                    y += jagged * amp;
                }

                Vector2 nextPt = new(x, y);
                Vector2 diff = nextPt - prevPt;
                float segLen = diff.Length();
                if (segLen > 0.5f)
                {
                    float segRot = diff.ToRotation();
                    Vector2 mid = (prevPt + nextPt) * 0.5f;

                    // Лёгкое тёмно-серое эхо разлома + резкая чёрная трещина
                    sb.Draw(diamond, mid + new Vector2(0f, 3f), null, EffectDrawing.Surface(new Color(45, 45, 52), 0.45f * alpha),
                        segRot, diamond.Size() * 0.5f, new Vector2((segLen * 1.20f) / diamond.Width, 11f / diamond.Height), SpriteEffects.None, 0f);
                    sb.Draw(diamond, mid, null, EffectDrawing.Surface(Color.Black, 0.98f * alpha),
                        segRot, diamond.Size() * 0.5f, new Vector2((segLen * 1.15f) / diamond.Width, 5.2f / diamond.Height), SpriteEffects.None, 0f);
                }

                prevPt = nextPt;
            }
        }
    }

    internal void DrawWallVisual(SpriteBatch sb)
    {
        
        float time = Main.GlobalTimeWrappedHourly;
        int e = Elapsed;
        if (e < IntroSoloTicks)
            return;

        float appear = Math.Clamp((e - IntroSoloTicks) / 14f, 0f, 1f);
        float disappear = e >= FadeStartElapsed
            ? 1f - MathF.Pow((e - FadeStartElapsed) / (float)FadeOutTicks, 2f)
            : 1f;
        float alpha = appear * disappear;
        if (alpha <= 0.01f)
            return;

        bool armed = e >= StarsStartElapsed && e < FadeStartElapsed;
        Color dark = new(22, 2, 8);
        Color primary = new(238, 22, 56);
        Color core = new(255, 226, 232);

        float widthScale = armed
            ? (0.96f + 0.04f * MathF.Sin(time * 24f))
            : MathHelper.Lerp(0.35f, 0.88f, Math.Clamp(e / (float)StarsStartElapsed, 0f, 1f));

        Vector2 startWorld = Projectile.Center + new Vector2(-BeamLength * 0.5f, 0f);

        // 1. Горизонтальный массивный fake-3D алхимический лазер
        EffectDrawing.DrawAlchemicalBeam(
            sb: sb,
            startWorld: startWorld,
            directionAngle: 0f,
            lengthPx: BeamLength,
            widthPx: WallThickness * widthScale,
            time: time,
            seed: Projectile.whoAmI * 4.37f,
            darkColor: dark,
            primaryColor: primary,
            coreColor: core,
            opacity: armed ? alpha : alpha * 0.72f,
            scrollSpeed: armed ? 8.8f : 4.5f,
            drawNozzleBloom: false
        );

        // 2. Сильное мягкое рассеивающееся свечение СТРОГО НАРУЖУ от лазера (не попадает внутрь коридора)
        Texture2D ribbonTex = EffectDrawing.SoftBeamRibbon;
        Texture2D bloomTex = EffectDrawing.SoftBloomCircle;
        Vector2 outwardDir = new(0f, Side);

        for (int layer = 0; layer < 4; layer++)
        {
            float spreadH = WallThickness * (1.15f + layer * 1.15f);
            float pushOut = WallHalfThickness + spreadH * 0.48f + layer * 22f;
            float layerAlpha = (armed ? 0.42f : 0.18f) * (1f - layer * 0.22f) * alpha;
            Vector2 glowPos = (Projectile.Center + outwardDir * pushOut) - Main.screenPosition;

            sb.Draw(
                ribbonTex,
                glowPos,
                null,
                EffectDrawing.Emission(primary, layerAlpha),
                0f,
                ribbonTex.Size() * 0.5f,
                new Vector2(BeamLength / ribbonTex.Width, spreadH / ribbonTex.Height),
                SpriteEffects.None,
                0f
            );
        }

        for (int b = 0; b < 7; b++)
        {
            float alongX = ((b / 6f) - 0.5f) * 1850f + MathF.Sin(time * 2.1f + b * 1.7f) * 40f;
            float bloomDiam = WallThickness * 3.4f;
            Vector2 glowPos = (Projectile.Center + new Vector2(alongX, Side * (WallHalfThickness + bloomDiam * 0.46f))) - Main.screenPosition;
            sb.Draw(
                bloomTex,
                glowPos,
                null,
                EffectDrawing.Emission(primary, (armed ? 0.28f : 0.12f) * alpha),
                0f,
                bloomTex.Size() * 0.5f,
                bloomDiam / bloomTex.Width,
                SpriteEffects.None,
                0f
            );
        }

        // 3. Резкая внутренняя кромка лазера из HD-молний
        float innerY = Projectile.Center.Y - Side * WallHalfThickness;
        Vector2 leftInner = new Vector2(ArenaCenter.X - 960f, innerY) - Main.screenPosition;
        Vector2 rightInner = new Vector2(ArenaCenter.X + 960f, innerY) - Main.screenPosition;
        EffectDrawing.DrawUltraHDLightningCluster(
            sb, leftInner, rightInner, time * 1.35f + (Side > 0f ? 1.8f : 0f),
            opacity: (armed ? 0.92f : 0.45f) * alpha,
            darkColor: dark, crimsonColor: primary, coreColor: core, sagPx: 0f
        );

        // 4. Переливающийся мягкий бегущий свет по левому и правому краю экрана (откуда вылетают звёзды)
        if (Side < 0f)
        {
            float safeHalfH = Math.Max(40f, GetCurrentCenterOffsetY() - WallHalfThickness);
            float corridorHeight = safeHalfH * 2f;
            float halfW = Main.dedServ ? ScreenEdgeHalfW : Math.Min(ScreenEdgeHalfW, Main.screenWidth * 0.5f);

            Color shimmerA = new(245, 22, 58);
            Color shimmerB = new(255, 118, 68);
            Color shimmerC = new(255, 212, 145);

            for (int edge = -1; edge <= 1; edge += 2)
            {
                float edgeX = ArenaCenter.X + edge * (halfW - 4f);
                Vector2 edgeCenterScreen = new Vector2(edgeX, ArenaCenter.Y) - Main.screenPosition;

                // Базовые мягкие переливающиеся полосы вдоль кромки экрана
                for (int layer = 0; layer < 2; layer++)
                {
                    float pulse = 0.5f + 0.5f * MathF.Sin(time * (3.2f + layer * 1.6f) + edge * 1.4f);
                    Color tint = Color.Lerp(shimmerA, shimmerB, pulse);
                    float bandW = 95f + layer * 115f;
                    Vector2 drawPos = edgeCenterScreen + new Vector2(-edge * (bandW * 0.22f), 0f);

                    sb.Draw(
                        ribbonTex,
                        drawPos,
                        null,
                        EffectDrawing.Emission(tint, (0.36f - layer * 0.12f) * alpha),
                        MathHelper.PiOver2,
                        ribbonTex.Size() * 0.5f,
                        new Vector2(corridorHeight / ribbonTex.Width, bandW / ribbonTex.Height),
                        SpriteEffects.None,
                        0f
                    );
                }
              

                // Бегущие вверх-вниз переливающиеся волны света (6 волн на сторону)
                const int flowNodes = 6;
                for (int n = 0; n < flowNodes; n++)
                {
                    float flowDir = edge < 0 ? 1f : -1f;
                    float phase = ((time * 0.48f * flowDir + n / (float)flowNodes) % 1f + 1f) % 1f;
                    float yPos = MathHelper.Lerp(-safeHalfH, safeHalfH, phase);
                    float env = MathF.Sin(phase * MathHelper.Pi);
                    float shimmerT = 0.5f + 0.5f * MathF.Sin(time * 5.5f + n * 2.1f + edge);
                    Color nodeCol = Color.Lerp(shimmerA, Color.Lerp(shimmerB, shimmerC, shimmerT), env);

                    Vector2 nodeScreen = new Vector2(edgeX - edge * 18f, ArenaCenter.Y + yPos) - Main.screenPosition;
                    float nodeW = 140f + 65f * shimmerT;
                    float nodeH = 220f + 70f * env;

                    sb.Draw(
                        bloomTex,
                        nodeScreen,
                        null,
                        EffectDrawing.Emission(nodeCol, 0.42f * env * alpha),
                        0f,
                        bloomTex.Size() * 0.5f,
                        new Vector2(nodeW / bloomTex.Width, nodeH / bloomTex.Height),
                        SpriteEffects.None,
                        0f
                    );
                }
                
            }
             
        }
    }
}

/// <summary>
/// Красная 4-лучевая звезда сцены с фиксированной камерой:
/// вылетает с левого/правого края, пересекает ядрёный ЧБ-коридор в полном красном цвете с мягким свечением.
/// ai[0] = arenaCenterX, ai[1] = despawnHalfWidth, ai[2] = visualScale.
/// </summary>
public sealed class ConclaveCrimsonStarProjectile : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.ShadowBeamHostile}";

    private int PaletteIndex => (int)MathF.Floor(Projectile.ai[2] / 10f) % 6;
    private float VisualScale
    {
        get
        {
            float raw = Projectile.ai[2] % 10f;
            return raw > 0.2f ? raw : 1f;
        }
    }

    public static (Color deep, Color bright, Color core) GetStarPalette(int index) => ((index % 6 + 6) % 6) switch
    {
        1 => (new Color(205, 108, 14), new Color(255, 202, 48),  new Color(255, 248, 208)), // Расплавленное золото
        2 => (new Color(108, 22, 188), new Color(188, 68, 255),  new Color(242, 224, 255)), // Королевский фиолетовый
        3 => (new Color(22, 92, 220),  new Color(72, 198, 255),  new Color(224, 248, 255)), // Лазурный сапфир
        4 => (new Color(178, 18, 108), new Color(255, 56, 172),  new Color(255, 224, 244)), // Неоновая маджента
        5 => (new Color(192, 42, 12),  new Color(255, 114, 28),  new Color(255, 238, 204)), // Солнечный оранжевый
        _ => (new Color(188, 12, 38),  new Color(255, 28, 62),   new Color(255, 224, 230))  // Артериальный багровый
    };

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.TrailCacheLength[Type] = 8;
        ProjectileID.Sets.TrailingMode[Type] = 2;
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1600;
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
        Projectile.timeLeft = 420;
    }

    public override void AI()
    {
        Projectile.localAI[0]++;
        Projectile.rotation += Math.Sign(Projectile.velocity.X) * 0.045f;

        float maxHalfW = Projectile.ai[1] > 100f ? Projectile.ai[1] : 1050f;
        if (Projectile.localAI[0] > 15f && MathF.Abs(Projectile.Center.X - Projectile.ai[0]) > maxHalfW)
            Projectile.Kill();

        var (_, brightCol, _) = GetStarPalette(PaletteIndex);

        if (!Main.dedServ && ((int)Projectile.localAI[0] + Projectile.whoAmI) % 6 == 0)
        {
            int dustId = PaletteIndex switch
            {
                1 => DustID.GoldFlame,
                2 => DustID.PurpleTorch,
                3 => DustID.Electric,
                4 => DustID.PinkTorch,
                5 => DustID.SolarFlare,
                _ => DustID.CrimsonTorch
            };
            Dust d = Dust.NewDustPerfect(
                Projectile.Center + Main.rand.NextVector2Circular(10f, 10f),
                dustId,
                -Projectile.velocity * 0.16f,
                Alpha: 45,
                Scale: Main.rand.NextFloat(1.0f, 1.55f)
            );
            d.noGravity = true;
        }

        Lighting.AddLight(Projectile.Center, brightCol.ToVector3() * 1.15f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (MestarienScenePass.IsDrawingColored)
            return false;

        DrawStarVisual(Main.spriteBatch);
        return false;
    }

    internal void DrawStarVisual(SpriteBatch sb, bool invertToBlack = false)
    {
        Vector2 screenPos = Projectile.Center - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;
        float scale = VisualScale;
        float appear = Math.Clamp(Projectile.localAI[0] / 8f, 0f, 1f);
        float fade = appear * Math.Clamp(Projectile.timeLeft / 12f, 0f, 1f);
        float pulse = 0.92f + 0.08f * MathF.Sin(time * 12f + Projectile.whoAmI);

        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D starRay = EffectDrawing.PointedStarRay;

        // Режим белой вспышки: все звёзды мгновенно превращаются в абсолютно чёрные чернильные звёзды
        if (invertToBlack)
        {
            for (int i = Projectile.oldPos.Length - 1; i >= 1; i--)
            {
                if (Projectile.oldPos[i] == Vector2.Zero)
                    continue;
                float t = 1f - i / (float)Projectile.oldPos.Length;
                Vector2 pos = Projectile.oldPos[i] + Projectile.Size * 0.5f - Main.screenPosition;
                sb.Draw(
                    bloom, pos, null,
                    EffectDrawing.Surface(new Color(20, 20, 24), 0.36f * t * t * fade),
                    0f, bloom.Size() * 0.5f, (36f * scale * t) / bloom.Width,
                    SpriteEffects.None, 0f
                );
            }

            float rayLen = 58f * scale * pulse;
            float rayThick = 14.5f * scale;
            sb.Draw(bloom, screenPos, null, EffectDrawing.Surface(Color.Black, 0.92f * fade),
                0f, bloom.Size() * 0.5f, (32f * scale * pulse) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(starRay, screenPos, null, EffectDrawing.Surface(Color.Black, 1.0f * fade),
                Projectile.rotation, starRay.Size() * 0.5f, new Vector2(rayLen / starRay.Width, rayThick / starRay.Height), SpriteEffects.None, 0f);
            sb.Draw(starRay, screenPos, null, EffectDrawing.Surface(Color.Black, 1.0f * fade),
                Projectile.rotation + MathHelper.PiOver2, starRay.Size() * 0.5f, new Vector2(rayLen / starRay.Width, rayThick / starRay.Height), SpriteEffects.None, 0f);
            return;
        }

        Color obsidian = new(16, 2, 6);
        var (deepCrimson, brightScarlet, hotCore) = GetStarPalette(PaletteIndex);

        // 1. Мягкий цветной шлейф движения
        for (int i = Projectile.oldPos.Length - 1; i >= 1; i--)
        {
            if (Projectile.oldPos[i] == Vector2.Zero)
                continue;
            float t = 1f - i / (float)Projectile.oldPos.Length;
            Vector2 pos = Projectile.oldPos[i] + Projectile.Size * 0.5f - Main.screenPosition;
            sb.Draw(
                bloom, pos, null,
                EffectDrawing.Emission(deepCrimson, 0.45f * t * t * fade),
                0f, bloom.Size() * 0.5f, (44f * scale * t) / bloom.Width,
                SpriteEffects.None, 0f
            );
        }

        // 2. Многослойное мягкое свечение на абсолютно чёрном фоне
        sb.Draw(bloom, screenPos, null, EffectDrawing.Emission(deepCrimson, 0.62f * fade),
            0f, bloom.Size() * 0.5f, (112f * scale * pulse) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, screenPos, null, EffectDrawing.Emission(brightScarlet, 0.85f * fade),
            0f, bloom.Size() * 0.5f, (66f * scale * pulse) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, screenPos, null, EffectDrawing.Surface(obsidian, 0.72f * fade),
            0f, bloom.Size() * 0.5f, (26f * scale) / bloom.Width, SpriteEffects.None, 0f);

        // 3. Острая 4-лучевая звезда
        EffectDrawing.DrawBlackCrimsonStar(
            sb: sb,
            screenCenter: screenPos,
            rotation: Projectile.rotation,
            mainLengthPx: 48f * scale * pulse,
            crossLengthPx: 48f * scale * pulse,
            thicknessPx: 6.8f * scale,
            intensity: 1.0f * fade,
            outerGlowColor: brightScarlet,
            rimColor: hotCore
        );

        // 4. Яркий внутренний крест-блик
        float flareLen = 40f * scale * pulse;
        float flareThick = 9.5f * scale;
        sb.Draw(starRay, screenPos, null, EffectDrawing.Emission(hotCore, 0.92f * fade),
            Projectile.rotation, starRay.Size() * 0.5f, new Vector2(flareLen / starRay.Width, flareThick / starRay.Height), SpriteEffects.None, 0f);
        sb.Draw(starRay, screenPos, null, EffectDrawing.Emission(hotCore, 0.92f * fade),
            Projectile.rotation + MathHelper.PiOver2, starRay.Size() * 0.5f, new Vector2(flareLen / starRay.Width, flareThick / starRay.Height), SpriteEffects.None, 0f);
    }
}
/// <summary>
/// Финальная гигантская пила атаки с пилами:
/// открывается 2.5D алхимический круг сверху по центру, пока боковые пилы уходят,
/// и сразу после их исчезновения огромная пила срывается вниз по центру экрана.
/// ai[0] = target player whoAmI, ai[1] = anchorX, ai[2] = orbCount.
/// </summary>
public sealed class ConclaveCenterDropSawProjectile : ModProjectile
{
    public override string Texture => "helluvia01/Content/Assets/Projectiles/ConclaveColossalSawblade";

    public const int TelegraphTicks = 44;      // Совпадает с уходом боковых пил
    public const int DropTicks = 42;           // Стремительное падение через центр экрана
    public const int FadeTicks = 10;
    public const int PostTelegraphTicks = DropTicks + FadeTicks; // 52
    public const int TotalLife = TelegraphTicks + PostTelegraphTicks; // 96

    private const float SawRadius = 235f;

    private int Elapsed => TotalLife - Projectile.timeLeft;
    private float AnchorX => Projectile.ai[1];

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2800;
    }

    public override void SetDefaults()
    {
        Projectile.width = 96;
        Projectile.height = 96;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = TotalLife;
    }

    public override bool ShouldUpdatePosition() => false;

    public override void AI()
    {
        int e = Elapsed;
        int targetIdx = (int)Projectile.ai[0];

        if (Projectile.localAI[0] == 0f)
        {
            Projectile.localAI[0] = 1f;
            float baseY = (targetIdx >= 0 && targetIdx < Main.maxPlayers && Main.player[targetIdx].active)
                ? Main.player[targetIdx].Center.Y
                : Projectile.Center.Y + 430f;
            Projectile.localAI[1] = baseY - 460f; // Y верхнего портала
            Projectile.Center = new Vector2(AnchorX, Projectile.localAI[1]);

            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item22 with { Pitch = -0.35f, Volume = 1.10f }, Projectile.Center);
        }

        float portalY = Projectile.localAI[1];

        if (e < TelegraphTicks)
        {
            // Пока боковые пилы уходят, портал плавно держит верх экрана и заряжается
            if (e < TelegraphTicks - 12 && targetIdx >= 0 && targetIdx < Main.maxPlayers && Main.player[targetIdx].active)
            {
                portalY = MathHelper.Lerp(portalY, Main.player[targetIdx].Center.Y - 460f, 0.14f);
                Projectile.localAI[1] = portalY;
            }

            Projectile.Center = new Vector2(AnchorX, portalY);
            Projectile.rotation += 0.14f;

            if (!Main.dedServ && e % 2 == 0)
            {
                EffectDrawing.SpawnParallaxNeedleWave(
                    epicenterWorld: new Vector2(AnchorX + Main.rand.NextFloat(-120f, 120f), portalY),
                    count: 3,
                    minSpeed: 8f,
                    maxSpeed: 22f,
                    glowColor: new Color(255, 118, 18),
                    coreColor: new Color(255, 240, 185),
                    drag: 0.90f,
                    minLife: 10,
                    maxLife: 18,
                    lengthScale: 0.85f,
                    coneAngle: MathHelper.PiOver2,
                    coneSpread: 1.15f
                );
            }
        }
        else
        {
            // Момент срыва огромной пилы вниз ровно по центру
            if (e == TelegraphTicks)
            {
                MestarienMestari.PulseCamera(Projectile.Center, Vector2.UnitY, 20f, 15f, 22);
                EffectDrawing.SpawnParallaxNeedleWave(
                    Projectile.Center, 28, 12f, 34f,
                    new Color(255, 118, 18), new Color(255, 248, 212),
                    drag: 0.91f, minLife: 16, maxLife: 28, lengthScale: 1.35f,
                    coneAngle: MathHelper.PiOver2, coneSpread: 1.45f
                );

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.35f, Volume = 1.15f }, Main.LocalPlayer.Center);
                    SoundEngine.PlaySound(SoundID.Item23 with { Pitch = -0.45f, Volume = 1.15f }, Main.LocalPlayer.Center);
                    ScreenPostProcessSystem.TriggerFisheye(Projectile.Center, strength: -0.34f, radius: 1.05f, decay: 0.10f);
                }
            }

            float dropT = Math.Clamp((e - TelegraphTicks) / (float)DropTicks, 0f, 1f);
            float ease = MathF.Pow(dropT, 1.35f);
            float curY = MathHelper.Lerp(portalY - 40f, portalY + 1380f, ease);
            Projectile.Center = new Vector2(AnchorX, curY);
            Projectile.rotation += 0.24f;

            // Плотный след из оранжевых искр ParallaxNeedle и брызг крови при падении
            if (!Main.dedServ && Projectile.timeLeft > FadeTicks)
            {
                for (int k = 0; k < 10; k++)
                {
                    Vector2 edge = Main.rand.NextVector2CircularEdge(SawRadius * 0.92f, SawRadius * 0.92f);
                    Dust blood = Dust.NewDustPerfect(
                        Projectile.Center + edge,
                        DustID.Blood,
                        new Vector2(edge.X * 0.05f, Main.rand.NextFloat(-12f, -3f)),
                        Alpha: 18,
                        Scale: Main.rand.NextFloat(1.4f, 2.3f)
                    );
                    blood.noGravity = false;
                }

                EffectDrawing.SpawnParallaxNeedleWave(
                    epicenterWorld: Projectile.Center + new Vector2(Main.rand.NextFloat(-SawRadius * 0.7f, SawRadius * 0.7f), -SawRadius * 0.35f),
                    count: 4,
                    minSpeed: 10f,
                    maxSpeed: 28f,
                    glowColor: new Color(255, 118, 18),
                    coreColor: new Color(255, 240, 185),
                    drag: 0.90f,
                    minLife: 10,
                    maxLife: 18,
                    lengthScale: 0.95f,
                    coneAngle: -MathHelper.PiOver2,
                    coneSpread: 1.25f
                );
            }
        }

        Lighting.AddLight(Projectile.Center, new Vector3(1.3f, 0.28f, 0.22f));
    }

    public override bool CanHitPlayer(Player target) => Elapsed >= TelegraphTicks && Projectile.timeLeft > FadeTicks;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (Elapsed < TelegraphTicks || Projectile.timeLeft <= FadeTicks)
            return false;

        Vector2 pCenter = targetHitbox.Center.ToVector2();
        float pRadius = Math.Min(targetHitbox.Width, targetHitbox.Height) * 0.40f;
        float hitDist = SawRadius * 0.92f + pRadius;
        return Vector2.DistanceSquared(pCenter, Projectile.Center) <= hitDist * hitDist;
    }

    public override void OnHitPlayer(Player target, Player.HurtInfo info)
    {
        target.AddBuff(BuffID.Bleeding, 240);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        SpriteBatch sb = Main.spriteBatch;
        float time = Main.GlobalTimeWrappedHourly;
        int e = Elapsed;

        Vector2 portalWorld = new(AnchorX, Projectile.localAI[1]);
        Vector2 portalScreen = portalWorld - Main.screenPosition;
        Vector2 sawScreen = Projectile.Center - Main.screenPosition;

        Color obsidian = new(16, 4, 8);
        Color crimson = new(238, 24, 52);
        Color orange = new(255, 128, 28);
        Color gold = new(255, 212, 78);
        Color whiteHot = new(255, 248, 232);

        Texture2D ray = EffectDrawing.ElongatedNeedleRay;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D shock = EffectDrawing.SoftShockwaveRing;
        Texture2D sawTex = TextureAssets.Projectile[Type].Value;

        // 1. Вертикальный телеграф полосы падения (пока заряжается)
        if (e < TelegraphTicks)
        {
            float t = e / (float)TelegraphTicks;
            float pulse = 0.72f + 0.28f * MathF.Sin(time * (16f + t * 28f));
            Vector2 rayOrigin = new(0f, ray.Height * 0.5f);
            float colLen = 1400f;

            sb.Draw(ray, portalScreen, null, EffectDrawing.Emission(crimson, (0.14f + 0.26f * t) * pulse),
                MathHelper.PiOver2, rayOrigin, new Vector2(colLen / ray.Width, (SawRadius * 1.90f) / ray.Height), SpriteEffects.None, 0f);

            for (int side = -1; side <= 1; side += 2)
            {
                sb.Draw(ray, portalScreen + new Vector2(side * SawRadius * 0.92f, 0f), null,
                    EffectDrawing.Emission(gold, (0.40f + 0.55f * t) * pulse),
                    MathHelper.PiOver2, rayOrigin, new Vector2(colLen / ray.Width, 6.5f / ray.Height), SpriteEffects.None, 0f);
            }
        }

        // 2. Огромная пила (выдвигается из портала в последние 12 тиков телеграфа и падает вниз)
        if (e >= TelegraphTicks - 12)
        {
            float emerge = Math.Clamp((e - (TelegraphTicks - 12)) / 12f, 0f, 1f);
            float fade = Math.Clamp(Projectile.timeLeft / (float)FadeTicks, 0f, 1f);
            float alpha = emerge * fade;
            float spriteScale = (SawRadius * 2.04f) / sawTex.Width * MathHelper.Lerp(0.55f, 1f, emerge);

            sb.Draw(bloom, sawScreen, null, EffectDrawing.Surface(obsidian, 0.84f * alpha),
                0f, bloom.Size() * 0.5f, (SawRadius * 2.18f) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(sawTex, sawScreen, null, Color.White * alpha,
                Projectile.rotation, sawTex.Size() * 0.5f, spriteScale, SpriteEffects.None, 0f);

            float innerR = SawRadius * 0.71f * MathHelper.Lerp(0.55f, 1f, emerge);
            sb.Draw(shock, sawScreen, null, EffectDrawing.Emission(orange, 0.72f * alpha),
                Projectile.rotation, shock.Size() * 0.5f, (innerR * 2.02f) / shock.Width, SpriteEffects.None, 0f);
            EffectDrawing.DrawExactHazardRing(
                sb, Projectile.Center, innerR, 6.0f, Projectile.rotation,
                0.85f * alpha, e >= TelegraphTicks, obsidian, crimson, whiteHot,
                Main.GameViewMatrix.TransformationMatrix
            );
        }

        // 3. 2.5D алхимический круг-портал сверху по центру (живёт во время телеграфа и гаснет после вылета пилы)
        float portalAlpha = e < TelegraphTicks
            ? Math.Clamp(e / 14f, 0f, 1f)
            : Math.Clamp(1f - (e - TelegraphTicks) / 22f, 0f, 1f);

        if (portalAlpha > 0.01f)
        {
            float portalR = MathHelper.Lerp(90f, 245f, Math.Clamp(e / 18f, 0f, 1f));
            float flash = e >= TelegraphTicks ? Math.Clamp(1f - (e - TelegraphTicks) / 14f, 0f, 1f) : 0f;

            EffectDrawing.DrawPerspectiveAlchemicalCircle(
                sb: sb,
                screenCenter: portalScreen,
                radiusPx: portalR,
                aimRotation: MathHelper.PiOver2,
                spinRotation: time * 2.2f,
                opacity: portalAlpha,
                darkColor: obsidian,
                primaryColor: crimson,
                coreColor: gold,
                foreshorten: 0.34f,
                flashProgress: flash,
                isFrontRing: false
            );
            EffectDrawing.DrawPerspectiveAlchemicalCircle(
                sb: sb,
                screenCenter: portalScreen + new Vector2(0f, 22f),
                radiusPx: portalR * 0.76f,
                aimRotation: MathHelper.PiOver2,
                spinRotation: -time * 2.8f,
                opacity: portalAlpha * 0.92f,
                darkColor: obsidian,
                primaryColor: orange,
                coreColor: whiteHot,
                foreshorten: 0.34f,
                flashProgress: flash * 0.7f,
                isFrontRing: true
            );
        }

        return false;
    }
}
/// <summary>
/// Новая атака Фазы 1: неподвижный глаз с телеграфом, сильный луч (0.5с держит линию),
/// затем 2.0с кончик луча плавно поворачивается за игроком вверх/вниз и исчезает.
/// ai[0] = target player whoAmI, ai[1] = orbCount.
/// </summary>
public sealed class GrandMasterTrackingEyeBeamProjectile : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.ShadowBeamHostile}";

    private const int AimTrackTicks = 24;
    private const int LockTelegraphTicks = 22;
    private const int HoldBeamTicks = 26;
    private const int SweepFollowTicks = 132;
    private const int FadeTicks = 18;

    private const int FireStartElapsed = AimTrackTicks + LockTelegraphTicks;          // 46
    private const int SweepStartElapsed = FireStartElapsed + HoldBeamTicks;           // 72
    private const int FadeStartElapsed = SweepStartElapsed + SweepFollowTicks;        // 204
    public const int TotalLife = FadeStartElapsed + FadeTicks;                        // 222

    private const float BeamLength = 2500f;
    private const float BeamWidth = 78f;       // Жирный мощный луч
    private const float BeamHitboxWidth = 34f; // Честный, но плотный хитбокс под новую толщину

    private MestariCueGate _cinematicAudio;

    private int Elapsed => TotalLife - Projectile.timeLeft;
    private float OrbRatio => Math.Clamp(Projectile.ai[1] / 12f, 0f, 1f);
    private int BossIndex => (int)Projectile.ai[2];

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2800;
    }

    public override void SetDefaults()
    {
        Projectile.width = 64;
        Projectile.height = 64;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = TotalLife;
    }

    public override bool ShouldUpdatePosition() => false;

    public override void AI()
    {
        int bossIdx = BossIndex;
        if (bossIdx < 0 || bossIdx >= Main.maxNPCs || !Main.npc[bossIdx].active)
        {
            Projectile.Kill();
            return;
        }

        // Начало лазера строго в центре самого босса
        NPC boss = Main.npc[bossIdx];
        Projectile.Center = boss.Center;

        if (Projectile.localAI[0] == 0f)
        {
            Projectile.localAI[0] = 1f;
            Projectile.rotation = Projectile.velocity.SafeNormalize(Vector2.UnitX).ToRotation();
            Projectile.velocity = Vector2.Zero;
        }

        int e = Elapsed;
        int targetIdx = (int)Projectile.ai[0];
        Player? target = (targetIdx >= 0 && targetIdx < Main.maxPlayers && Main.player[targetIdx].active && !Main.player[targetIdx].dead)
            ? Main.player[targetIdx]
            : null;

        // 1. Первичная наводка и втягивание энергии в ядро внутри босса
        if (e < AimTrackTicks && target is not null)
        {
            float desired = (target.Center - Projectile.Center).ToRotation();
            float delta = MathHelper.WrapAngle(desired - Projectile.rotation);
            Projectile.rotation = MathHelper.WrapAngle(Projectile.rotation + MathHelper.Clamp(delta, -0.048f, 0.048f));
        }

        if (!Main.dedServ && e < FireStartElapsed)
        {
            float chargeT = e / (float)FireStartElapsed;
            ScreenPostProcessSystem.RequestFocusWarp(
                worldCenter: Projectile.Center,
                strength: 0.22f + chargeT * chargeT * 0.72f,
                powerScale: 0.22f + chargeT * 0.16f,
                maxRadius: 0.26f + chargeT * 0.14f,
                chroma: 0.003f + chargeT * 0.006f,
                rise: 0.55f,
                fall: 0.12f
            );

            for (int k = 0; k < 2; k++)
            {
                Vector2 off = Main.rand.NextVector2CircularEdge(165f, 165f) * (1.15f - chargeT * 0.45f);
                Dust d = Dust.NewDustPerfect(
                    Projectile.Center + off,
                    k == 0 ? DustID.CrimsonTorch : DustID.GoldFlame,
                    -off / 11f,
                    Alpha: 25,
                    Scale: Main.rand.NextFloat(1.3f, 2.2f)
                );
                d.noGravity = true;
            }
        }

        MestariAudio.Play(ref _cinematicAudio, MestariCue.LaserLock, e, AimTrackTicks, Projectile.Center, grace: 2);
        MestariAudio.Play(ref _cinematicAudio, MestariCue.LaserDischarge, e, FireStartElapsed, Projectile.Center, grace: 2);

        // 2. Момент выстрела: тяжелейшая отдача назад + волна + вспышка
        if (e == FireStartElapsed)
        {
            Vector2 dir = Projectile.rotation.ToRotationVector2();
            Vector2 backDir = -dir;
            float backAngle = Projectile.rotation + MathHelper.Pi;

            // Лёгкий физический толчок самого босса назад от отдачи
            boss.velocity += backDir * 9.5f;

            MestarienMestari.PulseCamera(Projectile.Center, backDir, 22f, 15f, 22);

            // Мощный конус ParallaxNeedle строго в обратную траекторию от луча
            EffectDrawing.SpawnParallaxNeedleWave(
                Projectile.Center, 36, 16f, 42f,
                new Color(245, 22, 58), new Color(255, 242, 210),
                drag: 0.90f, minLife: 16, maxLife: 30, lengthScale: 1.55f,
                coneAngle: backAngle, coneSpread: 1.05f
            );
            EffectDrawing.SpawnParallaxNeedleWave(
                Projectile.Center, 22, 12f, 30f,
                new Color(255, 198, 68), Color.White,
                drag: 0.89f, minLife: 14, maxLife: 24, lengthScale: 1.25f,
                coneAngle: backAngle, coneSpread: 1.35f
            );

            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                GrandMasterTransientVfx.SpawnFireballLaunchRecoil(
                    Projectile.GetSource_FromThis(),
                    Projectile.Center,
                    Projectile.rotation,
                    scale: 1.55f
                );
            }

            if (!Main.dedServ)
            {
                ScreenPostProcessSystem.TriggerFisheye(Projectile.Center, strength: -0.46f, radius: 1.18f, decay: 0.09f);
                ScreenPostProcessSystem.TriggerNuclearBw(Projectile.Center, strength: 0.88f, contrast: 5.8f, flashBoost: 0.34f, decay: 0.18f);
                ScreenPostProcessSystem.TriggerPixelSort(Projectile.Center, strength: 0.92f, angle: Projectile.rotation, threshold: 0.14f, streakLength: 0.22f, decay: 0.16f);
                ScreenPostProcessSystem.RequestSoftScreenFlash(new Color(245, 28, 58), peakAlpha: 0.34f, fadeInTicks: 2, fadeOutTicks: 18, worldCenter: Projectile.Center);

                for (int k = 0; k < 34; k++)
                {
                    Vector2 vel = backDir.RotatedByRandom(0.95f) * Main.rand.NextFloat(12f, 32f);
                    int dustType = k % 3 == 0 ? DustID.GoldFlame : (k % 3 == 1 ? DustID.SolarFlare : DustID.CrimsonTorch);
                    Dust d = Dust.NewDustPerfect(
                        Projectile.Center + backDir * Main.rand.NextFloat(4f, 24f),
                        dustType, vel, Alpha: 20, Scale: Main.rand.NextFloat(1.6f, 2.8f)
                    );
                    d.noGravity = true;
                }
            }
        }

        // 3. Постоянная угловая скорость поворота (вдали быстро, при сближении с боссом легко обойти)
        if (e >= SweepStartElapsed && e < FadeStartElapsed && target is not null)
        {
            if (e == SweepStartElapsed && !Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item74 with { Pitch = 0.12f, Volume = 0.90f }, Projectile.Center);

            float ramp = MathHelper.Lerp(0.45f, 1f, Math.Clamp((e - SweepStartElapsed) / 16f, 0f, 1f));
            float maxAngularTurn = MathHelper.Lerp(0.0135f, 0.0175f, OrbRatio) * ramp;

            float desired = (target.Center - Projectile.Center).ToRotation();
            float delta = MathHelper.WrapAngle(desired - Projectile.rotation);
            Projectile.rotation = MathHelper.WrapAngle(Projectile.rotation + MathHelper.Clamp(delta, -maxAngularTurn, maxAngularTurn));
        }

        // 4. Непрерывный реактивный выхлоп отдачи назад + искры вдоль луча на всём протяжении выстрела
        if (!Main.dedServ && e >= FireStartElapsed && e < FadeStartElapsed)
        {
            Vector2 dir = Projectile.rotation.ToRotationVector2();
            Vector2 perp = new(-dir.Y, dir.X);
            Vector2 backDir = -dir;
            float backAngle = Projectile.rotation + MathHelper.Pi;

            if ((e - FireStartElapsed) % 5 == 0)
                MestarienMestari.PulseCamera(Projectile.Center, backDir, 3.6f, 11f, 6);

            // Постоянный шквал ParallaxNeedle, вылетающий строго назад от луча (визуал реактивной отдачи)
            if (e % 2 == 0)
            {
                EffectDrawing.SpawnParallaxNeedleWave(
                    epicenterWorld: Projectile.Center + backDir * 14f,
                    count: 5,
                    minSpeed: 15f,
                    maxSpeed: 36f,
                    glowColor: e % 4 == 0 ? new Color(255, 198, 68) : new Color(245, 22, 58),
                    coreColor: new Color(255, 246, 224),
                    drag: 0.90f,
                    minLife: 12,
                    maxLife: 22,
                    lengthScale: 1.25f,
                    coneAngle: backAngle,
                    coneSpread: 0.92f
                );
            }

            // Плотные брызги искр отдачи за спиной босса
            for (int k = 0; k < 4; k++)
            {
                Vector2 vel = backDir.RotatedByRandom(0.82f) * Main.rand.NextFloat(11f, 26f);
                Dust d = Dust.NewDustPerfect(
                    Projectile.Center + backDir * Main.rand.NextFloat(6f, 24f) + perp * Main.rand.NextFloat(-22f, 22f),
                    k == 0 ? DustID.GoldFlame : DustID.CrimsonTorch,
                    vel, Alpha: 25, Scale: Main.rand.NextFloat(1.4f, 2.3f)
                );
                d.noGravity = true;
            }

            // Поток искр вперёд вдоль самого луча
            for (int k = 0; k < 3; k++)
            {
                Vector2 spawnPos = Projectile.Center + dir * Main.rand.NextFloat(70f, 1050f) + perp * Main.rand.NextFloat(-BeamWidth * 0.42f, BeamWidth * 0.42f);
                Dust d = Dust.NewDustPerfect(
                    spawnPos,
                    k == 0 ? DustID.GoldFlame : DustID.CrimsonTorch,
                    dir * Main.rand.NextFloat(22f, 36f),
                    Alpha: 25, Scale: Main.rand.NextFloat(1.4f, 2.2f)
                );
                d.noGravity = true;
            }
        }

        Lighting.AddLight(Projectile.Center, new Vector3(1.45f, 0.22f, 0.34f));
    }

    public override bool CanHitPlayer(Player target) => Elapsed >= FireStartElapsed + 3 && Elapsed < FadeStartElapsed;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (Elapsed < FireStartElapsed + 3 || Elapsed >= FadeStartElapsed)
            return false;

        Vector2 end = Projectile.Center + Projectile.rotation.ToRotationVector2() * BeamLength;
        float cp = 0f;
        return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), Projectile.Center, end, BeamHitboxWidth, ref cp);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        SpriteBatch sb = Main.spriteBatch;
        Vector2 startScreen = Projectile.Center - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;
        int e = Elapsed;

        float open = e < 12
            ? MathHelper.SmoothStep(0f, 1f, e / 12f)
            : (e >= FadeStartElapsed ? 1f - (e - FadeStartElapsed) / (float)FadeTicks : 1f);
        if (open <= 0.01f)
            return false;

        bool firing = e >= FireStartElapsed;
        bool locked = e >= AimTrackTicks;
        bool sweeping = e >= SweepStartElapsed && e < FadeStartElapsed;
        float chargeT = firing ? 1f : Math.Clamp(e / (float)FireStartElapsed, 0f, 1f);

        Color obsidian = new(16, 2, 8);
        Color deepCrimson = new(178, 12, 36);
        Color primary = new(245, 22, 56);
        Color gold = new(255, 202, 74);
        Color core = new(255, 248, 242);

        Vector2 dir = Projectile.rotation.ToRotationVector2();
        Vector2 perp = new(-dir.Y, dir.X);
        Vector2 backDir = -dir;
        float backAngle = Projectile.rotation + MathHelper.Pi;
        Vector2 endWorld = Projectile.Center + dir * BeamLength;
        Vector2 endScreen = endWorld - Main.screenPosition;

        Texture2D ray = EffectDrawing.ElongatedNeedleRay;
        Texture2D ribbon = EffectDrawing.SoftBeamRibbon;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D shock = EffectDrawing.SoftShockwaveRing;
        Vector2 rayOrigin = new(0f, ray.Height * 0.5f);

        // 1. Телеграф точной ширины жирного луча (заливка коридора + 2 рельсы + центр)
        if (!firing)
        {
            float pulse = locked ? (0.76f + 0.24f * MathF.Sin(time * 44f)) : 0.68f;
            float halfW = BeamHitboxWidth * 0.55f;

            sb.Draw(ribbon, startScreen, null, EffectDrawing.Emission(primary, (0.10f + 0.22f * chargeT) * pulse * open),
                Projectile.rotation, new Vector2(0f, ribbon.Height * 0.5f),
                new Vector2(BeamLength / ribbon.Width, (BeamWidth * 0.95f) / ribbon.Height), SpriteEffects.None, 0f);

            for (int side = -1; side <= 1; side += 2)
            {
                sb.Draw(ray, startScreen + perp * (side * halfW), null, EffectDrawing.Emission(locked ? gold : primary, (0.40f + 0.55f * chargeT) * pulse * open),
                    Projectile.rotation, rayOrigin, new Vector2(BeamLength / ray.Width, 6.5f / ray.Height), SpriteEffects.None, 0f);
            }

            float centerThick = locked ? MathHelper.Lerp(8f, 20f, (e - AimTrackTicks) / (float)LockTelegraphTicks) : 5.5f;
            sb.Draw(ray, startScreen, null, EffectDrawing.Emission(core, (0.35f + 0.65f * chargeT) * pulse * open),
                Projectile.rotation, rayOrigin, new Vector2(BeamLength / ray.Width, centerThick / ray.Height), SpriteEffects.None, 0f);
        }
        // 2. Активный жирный двухслойный луч + реактивный факел отдачи назад
        else
        {
            int fireElapsed = e - FireStartElapsed;
            float ignite = Math.Clamp(fireElapsed / 6f, 0f, 1f);
            float fade = e >= FadeStartElapsed ? 1f - (e - FadeStartElapsed) / (float)FadeTicks : 1f;
            float beamAlpha = ignite * fade;
            float breath = 0.95f + 0.05f * MathF.Sin(time * 34f);
            float curW = BeamWidth * ignite * (0.42f + 0.58f * fade) * breath;
            float recoilFlash = Math.Clamp(1f - fireElapsed / 18f, 0f, 1f);

            // 2a. Реактивный конус отдачи ЗА спиной босса (откатывающиеся кольца + выхлопные языки)
            for (int r = 0; r < 3; r++)
            {
                float phase = ((time * 3.8f + r / 3f) % 1f);
                float backDist = MathHelper.Lerp(16f, 195f, phase);
                float rHeight = MathHelper.Lerp(64f, 190f, phase) * fade;
                float rWidth = rHeight * 0.30f;
                float rAlpha = MathF.Sin(phase * MathHelper.Pi) * 0.78f * beamAlpha;
                Vector2 ringPos = startScreen + backDir * backDist;

                sb.Draw(shock, ringPos, null, EffectDrawing.Emission(r == 0 ? gold : primary, rAlpha),
                    backAngle, shock.Size() * 0.5f, new Vector2(rWidth / shock.Width, rHeight / shock.Height), SpriteEffects.None, 0f);
            }

            for (int k = -2; k <= 2; k++)
            {
                float exhaustAng = backAngle + k * 0.24f + MathF.Sin(time * 28f + k * 2.1f) * 0.05f;
                float exhaustLen = MathHelper.Lerp(260f, 150f, MathF.Abs(k) / 2f) * (0.85f + 0.15f * MathF.Sin(time * 32f + k)) * ignite;
                float exhaustThick = (k == 0 ? 34f : 18f) * fade;
                sb.Draw(ray, startScreen + backDir * 8f, null, EffectDrawing.Emission(k == 0 ? gold : primary, 0.72f * beamAlpha),
                    exhaustAng, rayOrigin, new Vector2(exhaustLen / ray.Width, exhaustThick / ray.Height), SpriteEffects.None, 0f);
                sb.Draw(ray, startScreen + backDir * 8f, null, EffectDrawing.Emission(core, 0.85f * beamAlpha),
                    exhaustAng, rayOrigin, new Vector2((exhaustLen * 0.65f) / ray.Width, (exhaustThick * 0.36f) / ray.Height), SpriteEffects.None, 0f);
            }

            // 2b. Широкое мягкое внешнее сияние вокруг самого луча
            sb.Draw(ribbon, startScreen, null, EffectDrawing.Emission(primary, 0.36f * beamAlpha),
                Projectile.rotation, new Vector2(0f, ribbon.Height * 0.5f),
                new Vector2(BeamLength / ribbon.Width, (curW * 2.55f) / ribbon.Height), SpriteEffects.None, 0f);

            // 2c. Основной жирный fake-3D цилиндр + ослепительный внутренний стержень
            EffectDrawing.DrawAlchemicalBeam(
                sb: sb,
                startWorld: Projectile.Center,
                directionAngle: Projectile.rotation,
                lengthPx: BeamLength,
                widthPx: curW,
                time: time,
                seed: Projectile.whoAmI * 2.19f,
                darkColor: obsidian,
                primaryColor: primary,
                coreColor: core,
                opacity: beamAlpha,
                scrollSpeed: sweeping ? 12.8f : 10.2f,
                drawNozzleBloom: false
            );

            EffectDrawing.DrawAlchemicalBeam(
                sb: sb,
                startWorld: Projectile.Center,
                directionAngle: Projectile.rotation,
                lengthPx: BeamLength,
                widthPx: curW * 0.42f,
                time: time * 1.35f,
                seed: Projectile.whoAmI * 5.71f,
                darkColor: primary,
                primaryColor: gold,
                coreColor: core,
                opacity: beamAlpha * 0.92f,
                scrollSpeed: 15.5f,
                drawNozzleBloom: false
            );

            // 2d. Шейдерная багровая молния + двойной HD-кластер по кромкам жирного луча
            float boltCycle = ((fireElapsed % 14) / 14f) * 0.55f;
            EffectDrawing.DrawCrimsonLightning(
                Projectile.Center, endWorld, boltCycle, Projectile.whoAmI + (fireElapsed / 14) * 3.17f,
                intensity: 1.45f * beamAlpha, blackMode: false, tint: core
            );

            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 edgeShift = perp * (side * curW * 0.38f);
                EffectDrawing.DrawUltraHDLightningCluster(
                    sb, startScreen + edgeShift, endScreen + edgeShift,
                    time * 1.75f + side * 0.9f,
                    opacity: 0.88f * beamAlpha, darkColor: obsidian,
                    crimsonColor: sweeping ? gold : primary, coreColor: core, sagPx: 0f
                );
            }

            if (recoilFlash > 0.02f)
            {
                EffectDrawing.DrawSharpCrossFlare(
                    startScreen, Projectile.rotation, 1f - recoilFlash,
                    maxLengthPx: 380f, maxThicknessPx: 36f,
                    darkColor: obsidian, glowColor: primary, coreColor: core, opacity: recoilFlash, crossRatio: 0.85f
                );
            }
        }

        // 3. ЖИРНОЕ ПЫЛАЮЩЕЕ ЯДРО ВНУТРИ БОССА + 2.5D алхимические кольца-ускорители
        float corePulse = 1f + 0.06f * MathF.Sin(time * 26f);
        float coreDiam = (firing ? 116f : MathHelper.Lerp(46f, 94f, chargeT)) * open * corePulse;
        float portalR = MathHelper.Lerp(64f, 118f, firing ? 1f : chargeT) * open;
        float flashProg = firing ? Math.Clamp(1f - (e - FireStartElapsed) / 16f, 0f, 1f) : 0f;

        sb.Draw(bloom, startScreen, null, EffectDrawing.Surface(obsidian, 0.92f * open),
            0f, bloom.Size() * 0.5f, (coreDiam * 2.15f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, startScreen, null, EffectDrawing.Emission(primary, (firing ? 0.96f : 0.65f) * open),
            0f, bloom.Size() * 0.5f, (coreDiam * 2.85f) / bloom.Width, SpriteEffects.None, 0f);

        EffectDrawing.DrawAccretionVortex(
            worldCenter: Projectile.Center,
            diameterPx: coreDiam * 2.35f,
            intensity: (firing ? 1.65f : 0.95f) * open,
            suctionSpeed: firing ? 10.5f : 5.5f,
            darkColor: obsidian, primaryColor: primary, coreColor: gold
        );

        EffectDrawing.DrawSapphireRays(
            sb, startScreen, coreDiam * 3.8f, time * (firing ? 2.2f : 1.1f) + Projectile.whoAmI,
            deepCrimson, firing ? gold : primary, core,
            (firing ? 1.85f : 0.95f) * open, rayDensity: 1.65f, coreRadius: 0.16f
        );

        // Заднее 2.5D кольцо-ускоритель
        EffectDrawing.DrawPerspectiveAlchemicalCircle(
            sb, startScreen, portalR, Projectile.rotation, time * 3.0f, open,
            obsidian, primary, gold, foreshorten: 0.36f, flashProgress: flashProg, isFrontRing: false
        );

        // Само плотное пылающее ядро в центре босса
        EffectDrawing.DrawSolarPlanetSphere(
            sb: sb,
            worldCenter: Projectile.Center,
            diameterPx: coreDiam,
            charge: firing ? 0.92f : chargeT * 0.65f,
            seed: Projectile.whoAmI * 4.17f,
            crustColor: obsidian,
            magmaColor: firing ? gold : primary,
            coreColor: core,
            opacity: open
        );

        // Оккультный глаз в сердцевине ядра
        float eyeSize = (firing ? 96f : 80f) * corePulse;
        EffectDrawing.DrawOccultWatcherEye(
            sb, startScreen, eyeSize, Projectile.rotation,
            openProgress: open, chargeProgress: locked ? 1f : chargeT * 0.7f,
            opacity: open, darkColor: obsidian, crimsonColor: primary, goldColor: gold, coreColor: core
        );

        // Переднее 2.5D кольцо-сопло, из которого рвётся луч
        if (firing)
        {
            EffectDrawing.DrawPerspectiveAlchemicalCircle(
                sb, startScreen + dir * 34f, portalR * 0.88f, Projectile.rotation, -time * 3.8f, open,
                obsidian, gold, core, foreshorten: 0.36f, flashProgress: flashProg * 0.7f, isFrontRing: true
            );
        }

        return false;
    }
}
/// <summary>
/// Атака Фазы 1 (Sanctum Nova): жирный пылающий центр с разлётом партиклов EffectDrawing на 360°,
/// мощными рассеивающимися лучами энергии и 6 радиальными лазерами, крутящимися ВЛЕВО 2 секунды.
/// ai[0] = boss whoAmI, ai[1] = startAngle, ai[2] = orbCount.
/// </summary>
public sealed class GrandMasterSanctumNovaLasersProjectile : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.ShadowBeamHostile}";

    private const int TelegraphTicks = 16;
    private const int SpinTicks = 120; // Ровно 2.0 секунды вращения влево
    private const int FadeTicks = 16;
    public const int TotalLife = TelegraphTicks + SpinTicks + FadeTicks; // 152

    private const int BeamCount = 6;
    private const float BeamLength = 1950f;
    private const float BeamWidth = 42f; // Усилено под жирный центр

    private int Elapsed => TotalLife - Projectile.timeLeft;
    private int BossIndex => (int)Projectile.ai[0];
    private float OrbRatio => Math.Clamp(Projectile.ai[2] / 12f, 0f, 1f);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2800;
    }

    public override void SetDefaults()
    {
        Projectile.width = 64;
        Projectile.height = 64;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = TotalLife;
    }

    public override bool ShouldUpdatePosition() => false;

    public override void AI()
    {
        int bossIdx = BossIndex;
        if (bossIdx < 0 || bossIdx >= Main.maxNPCs || !Main.npc[bossIdx].active)
        {
            Projectile.Kill();
            return;
        }

        Projectile.Center = Main.npc[bossIdx].Center;

        if (Projectile.localAI[0] == 0f)
        {
            Projectile.localAI[0] = 1f;
            Projectile.rotation = Projectile.ai[1];
        }

        int e = Elapsed;

        if (e == TelegraphTicks)
        {
            MestarienMestari.PulseCamera(Projectile.Center, Vector2.UnitY, 18f, 14f, 18);

            // Мощнейший 360° выброс партиклов из EffectDrawing во все стороны
            EffectDrawing.SpawnParallaxNeedleWave(
                Projectile.Center, 48, 13f, 38f,
                new Color(245, 22, 58), Color.White,
                drag: 0.90f, minLife: 18, maxLife: 32, lengthScale: 1.50f
            );
            EffectDrawing.SpawnParallaxNeedleWave(
                Projectile.Center, 28, 9f, 28f,
                new Color(255, 202, 72), new Color(255, 248, 224),
                drag: 0.90f, minLife: 16, maxLife: 28, lengthScale: 1.25f
            );
            EffectDrawing.SpawnHoleCollapseLasers(Projectile.Center, 14, 180f, 440f, minLife: 18, maxLife: 30);

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.28f, Volume = 1.20f }, Projectile.Center);
                SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.20f, Volume = 1.05f }, Projectile.Center);
                ScreenPostProcessSystem.TriggerFisheye(Projectile.Center, strength: -0.44f, radius: 1.15f, decay: 0.10f);
                ScreenPostProcessSystem.TriggerNuclearBw(Projectile.Center, strength: 0.78f, contrast: 5.4f, flashBoost: 0.28f, decay: 0.20f);
                ScreenPostProcessSystem.TriggerPixelSort(Projectile.Center, strength: 0.78f, angle: 0f, threshold: 0.16f, streakLength: 0.18f, decay: 0.18f);
            }
        }

        // Небыстрое вращение ВЛЕВО (против часовой стрелки) ровно 2 секунды
        if (e >= TelegraphTicks && e < TelegraphTicks + SpinTicks)
        {
            float ramp = MathHelper.SmoothStep(0f, 1f, Math.Clamp((e - TelegraphTicks) / 22f, 0f, 1f));
            float spinSpeed = MathHelper.Lerp(0.0115f, 0.0145f, OrbRatio);
            Projectile.rotation -= spinSpeed * ramp;

            if (!Main.dedServ)
            {
                // Непрерывный разлёт игл EffectDrawing во все стороны от жирного центра
                if (e % 2 == 0)
                {
                    EffectDrawing.SpawnParallaxNeedleWave(
                        epicenterWorld: Projectile.Center,
                        count: 5,
                        minSpeed: 12f,
                        maxSpeed: 32f,
                        glowColor: e % 4 == 0 ? new Color(255, 202, 72) : new Color(245, 22, 58),
                        coreColor: new Color(255, 246, 228),
                        drag: 0.90f,
                        minLife: 14,
                        maxLife: 26,
                        lengthScale: 1.22f
                    );
                }

                // Периодические всплески радиальных лучей-разрывов из ядра
                if ((e - TelegraphTicks) % 14 == 0)
                    EffectDrawing.SpawnHoleCollapseLasers(Projectile.Center, 4, 150f, 340f, minLife: 14, maxLife: 22);

                if (e % 3 == 0)
                {
                    for (int k = 0; k < BeamCount; k++)
                    {
                        float ang = Projectile.rotation + k * (MathHelper.TwoPi / BeamCount);
                        Vector2 dir = ang.ToRotationVector2();
                        Vector2 pos = Projectile.Center + dir * Main.rand.NextFloat(110f, 820f);
                        Dust d = Dust.NewDustPerfect(pos, k % 2 == 0 ? DustID.CrimsonTorch : DustID.GoldFlame, dir * Main.rand.NextFloat(14f, 26f), Alpha: 25, Scale: 1.65f);
                        d.noGravity = true;
                    }
                }
            }
        }

        Lighting.AddLight(Projectile.Center, new Vector3(1.55f, 0.28f, 0.36f));
    }

    public override bool CanHitPlayer(Player target) => Elapsed >= TelegraphTicks + 2 && Elapsed < TelegraphTicks + SpinTicks;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (Elapsed < TelegraphTicks + 2 || Elapsed >= TelegraphTicks + SpinTicks)
            return false;

        // Само пылающее ядро в центре
        if (Vector2.Distance(targetHitbox.Center.ToVector2(), Projectile.Center) < 76f)
            return true;

        for (int k = 0; k < BeamCount; k++)
        {
            float ang = Projectile.rotation + k * (MathHelper.TwoPi / BeamCount);
            Vector2 end = Projectile.Center + ang.ToRotationVector2() * BeamLength;
            float cp = 0f;
            if (Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), Projectile.Center, end, 22f, ref cp))
                return true;
        }
        return false;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        SpriteBatch sb = Main.spriteBatch;
        Vector2 screenCenter = Projectile.Center - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;
        int e = Elapsed;

        bool firing = e >= TelegraphTicks;
        float appear = Math.Clamp(e / 10f, 0f, 1f);
        float fadeOut = e >= TelegraphTicks + SpinTicks
            ? Math.Clamp(1f - (e - TelegraphTicks - SpinTicks) / (float)FadeTicks, 0f, 1f)
            : 1f;
        float alpha = appear * fadeOut;
        if (alpha <= 0.01f)
            return false;

        Color obsidian = new(14, 2, 8);
        Color deepCrimson = new(175, 12, 36);
        Color crimson = new(245, 22, 56);
        Color gold = new(255, 202, 74);
        Color core = new(255, 248, 240);

        Texture2D ray = EffectDrawing.ElongatedNeedleRay;
        Texture2D ribbon = EffectDrawing.SoftBeamRibbon;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D shock = EffectDrawing.SoftShockwaveRing;
        Texture2D runeRing = EffectDrawing.DemonicRuneRing;
        Vector2 rayOrigin = new(0f, ray.Height * 0.5f);

        float pulse = 0.94f + 0.06f * MathF.Sin(time * 22f);
        float coreDiam = (firing ? 152f : MathHelper.Lerp(68f, 126f, e / (float)TelegraphTicks)) * pulse;
        float coreRadius = coreDiam * 0.5f;

        // =====================================================================
        // 1. МОЩНЫЕ РАССЕИВАЮЩИЕСЯ ЛУЧИ ЭНЕРГИИ ВО ВСЕ СТОРОНЫ ОТ ЯДРА
        // =====================================================================
        EffectDrawing.DrawRingOutwardRays(
            sb: sb,
            worldCenter: Projectile.Center,
            radiusPx: coreRadius * 1.15f,
            halfThicknessPx: 12f,
            rotation: Projectile.rotation * 0.85f,
            intensity: (firing ? 1.45f : 0.75f) * alpha,
            outerColor: crimson,
            innerColor: gold,
            transformMatrix: Main.GameViewMatrix.TransformationMatrix
        );

        // 18 длинных мягких рассеивающихся конусов света от внешней кромки центра
        const int diffuseRayCount = 18;
        for (int r = 0; r < diffuseRayCount; r++)
        {
            float ang = -Projectile.rotation * 0.55f + r * (MathHelper.TwoPi / diffuseRayCount);
            float shimmer = 0.72f + 0.28f * MathF.Sin(time * 5.6f + r * 1.9f);
            float rayLen = (r % 2 == 0 ? 640f : 420f) * shimmer * (firing ? 1f : 0.65f);
            float rayThick = (r % 2 == 0 ? 78f : 48f) * shimmer;
            Vector2 edgePos = screenCenter + ang.ToRotationVector2() * (coreRadius * 0.82f);

            sb.Draw(ray, edgePos, null, EffectDrawing.Emission(deepCrimson, (firing ? 0.42f : 0.24f) * shimmer * alpha),
                ang, rayOrigin, new Vector2(rayLen / ray.Width, (rayThick * 1.65f) / ray.Height), SpriteEffects.None, 0f);
            sb.Draw(ray, edgePos, null, EffectDrawing.Emission(crimson, (firing ? 0.48f : 0.28f) * shimmer * alpha),
                ang, rayOrigin, new Vector2((rayLen * 0.82f) / ray.Width, rayThick / ray.Height), SpriteEffects.None, 0f);
            sb.Draw(ray, edgePos, null, EffectDrawing.Emission(gold, (firing ? 0.40f : 0.22f) * shimmer * alpha),
                ang, rayOrigin, new Vector2((rayLen * 0.54f) / ray.Width, (rayThick * 0.38f) / ray.Height), SpriteEffects.None, 0f);
        }

        // Двойные встречные RadialRays за ядром
        EffectDrawing.DrawSapphireRays(
            sb, screenCenter, coreDiam * 3.9f, time * 1.6f + Projectile.whoAmI,
            deepCrimson, crimson, core, (firing ? 1.85f : 1.0f) * alpha, rayDensity: 1.75f, coreRadius: 0.16f
        );
        EffectDrawing.DrawSapphireRays(
            sb, screenCenter, coreDiam * 3.1f, -time * 1.2f,
            crimson, gold, core, (firing ? 1.45f : 0.75f) * alpha, rayDensity: 1.35f, coreRadius: 0.20f
        );

        // =====================================================================
        // 2. 6 ВРАЩАЮЩИХСЯ ВЛЕВО ЛАЗЕРОВ (под жирным центром)
        // =====================================================================
        for (int k = 0; k < BeamCount; k++)
        {
            float ang = Projectile.rotation + k * (MathHelper.TwoPi / BeamCount);
            Vector2 dir = ang.ToRotationVector2();

            if (!firing)
            {
                float t = e / (float)TelegraphTicks;
                float telePulse = 0.72f + 0.28f * MathF.Sin(time * 44f);
                sb.Draw(ray, screenCenter, null, EffectDrawing.Emission(crimson, (0.35f + 0.60f * t) * telePulse),
                    ang, rayOrigin, new Vector2(BeamLength / ray.Width, MathHelper.Lerp(6f, 20f, t * t) / ray.Height), SpriteEffects.None, 0f);
                sb.Draw(ray, screenCenter, null, EffectDrawing.Emission(core, (0.45f + 0.55f * t) * telePulse),
                    ang, rayOrigin, new Vector2(BeamLength / ray.Width, MathHelper.Lerp(2f, 7f, t * t) / ray.Height), SpriteEffects.None, 0f);
            }
            else
            {
                float ignite = Math.Clamp((e - TelegraphTicks) / 6f, 0f, 1f);
                float beamAlpha = ignite * fadeOut;
                float curW = BeamWidth * ignite * (0.45f + 0.55f * fadeOut);

                // Мягкий рассеивающийся ореол вдоль каждого из 6 лучей
                sb.Draw(ribbon, screenCenter, null, EffectDrawing.Emission(crimson, 0.26f * beamAlpha),
                    ang, new Vector2(0f, ribbon.Height * 0.5f),
                    new Vector2(BeamLength / ribbon.Width, (curW * 2.35f) / ribbon.Height), SpriteEffects.None, 0f);

                EffectDrawing.DrawAlchemicalBeam(
                    sb: sb,
                    startWorld: Projectile.Center,
                    directionAngle: ang,
                    lengthPx: BeamLength,
                    widthPx: curW,
                    time: time,
                    seed: Projectile.whoAmI * 2.13f + k * 3.7f,
                    darkColor: obsidian,
                    primaryColor: crimson,
                    coreColor: core,
                    opacity: beamAlpha,
                    scrollSpeed: 10.6f,
                    drawNozzleBloom: false
                );

                Vector2 endScreen = (Projectile.Center + dir * 1100f) - Main.screenPosition;
                EffectDrawing.DrawUltraHDLightningCluster(
                    sb, screenCenter, endScreen, time * 1.6f + k * 0.7f,
                    opacity: 0.84f * beamAlpha, darkColor: obsidian, crimsonColor: gold, coreColor: core, sagPx: 0f
                );
            }
        }

        // =====================================================================
        // 3. ЖИРНЫЙ ПЫЛАЮЩИЙ 3D-ЦЕНТР ПОВЕРХ НАЧАЛ ВСЕХ 6 ЛУЧЕЙ
        // =====================================================================
        sb.Draw(bloom, screenCenter, null, EffectDrawing.Surface(obsidian, 0.94f * alpha),
            0f, bloom.Size() * 0.5f, (coreDiam * 1.95f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, screenCenter, null, EffectDrawing.Emission(crimson, 0.88f * alpha),
            0f, bloom.Size() * 0.5f, (coreDiam * 2.55f) / bloom.Width, SpriteEffects.None, 0f);

        EffectDrawing.DrawAccretionVortex(
            worldCenter: Projectile.Center,
            diameterPx: coreDiam * 2.05f,
            intensity: (firing ? 1.55f : 0.95f) * alpha,
            suctionSpeed: firing ? 8.5f : 4.5f,
            darkColor: obsidian, primaryColor: crimson, coreColor: gold
        );

        EffectDrawing.DrawDemonicHexSeal(
            sb, screenCenter, radiusPx: coreDiam * 1.18f, rotation: Projectile.rotation,
            intensity: 0.92f * alpha, primaryColor: crimson, accentColor: gold,
            blackOuterRing: false, includePentagram: true, transformMatrix: Main.GameViewMatrix.TransformationMatrix
        );

        sb.Draw(runeRing, screenCenter, null, EffectDrawing.Emission(gold, 0.92f * alpha),
            -Projectile.rotation * 1.4f, runeRing.Size() * 0.5f, (coreDiam * 2.15f) / runeRing.Width, SpriteEffects.None, 0f);

        // Задняя полусфера 3D-молний -> жирная 3D-сфера ядра -> передняя полусфера 3D-молний
        EffectDrawing.DrawSphericalLightningCage(
            sb, screenCenter, coreRadius * 1.16f, time * 1.6f, Projectile.whoAmI * 2.3f,
            frontHalf: false, obsidian, gold, core, arcCount: 5, opacity: 0.92f * alpha, thicknessPx: 3.2f
        );

        EffectDrawing.DrawSolarPlanetSphere(
            sb: sb,
            worldCenter: Projectile.Center,
            diameterPx: coreDiam,
            charge: firing ? 0.90f : 0.45f,
            seed: Projectile.whoAmI * 3.71f,
            crustColor: obsidian,
            magmaColor: crimson,
            coreColor: core,
            opacity: alpha
        );

        EffectDrawing.DrawSphericalLightningCage(
            sb, screenCenter, coreRadius * 1.16f, time * 1.6f, Projectile.whoAmI * 2.3f,
            frontHalf: true, obsidian, crimson, core, arcCount: 5, opacity: 0.96f * alpha, thicknessPx: 3.2f
        );

        // Пульсирующие ударные волны, расходящиеся от ядра каждые ~22 тика
        if (firing)
        {
            for (int w = 0; w < 2; w++)
            {
                float waveT = ((e - TelegraphTicks + w * 11) % 22) / 22f;
                float waveEase = 1f - MathF.Pow(1f - waveT, 2.2f);
                float waveFade = MathF.Pow(1f - waveT, 1.3f) * alpha;
                float waveDiam = MathHelper.Lerp(coreDiam * 0.85f, coreDiam * 3.35f, waveEase);

                sb.Draw(shock, screenCenter, null, EffectDrawing.Emission(w == 0 ? gold : crimson, 0.85f * waveFade),
                    Projectile.rotation + w, shock.Size() * 0.5f, waveDiam / shock.Width, SpriteEffects.None, 0f);
            }

            float blastT = Math.Clamp((e - TelegraphTicks) / 20f, 0f, 1f);
            if (blastT < 1f)
            {
                EffectDrawing.DrawSharpCrossFlare(
                    screenCenter, Projectile.rotation, blastT,
                    maxLengthPx: 460f, maxThicknessPx: 38f,
                    darkColor: obsidian, glowColor: gold, coreColor: core, opacity: 1f - blastT, crossRatio: 0.92f
                );
            }
        }

        return false;
    }
}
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
using helluvia01.Content.Particles;
using helluvia01.Content.Graphics;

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
        4 => 38,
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
        GrandMasterCastWord.Cleave => ("CLEAVE ", new Color(235, 32, 88), new Color(255, 225, 238)),
        GrandMasterCastWord.Void => ("VOID ", new Color(115, 235, 255), new Color(242, 248, 255)),
        GrandMasterCastWord.Ignite => ("IGNITE ", new Color(255, 112, 24), new Color(255, 248, 212)),
        GrandMasterCastWord.Corona => ("CORONA  ", new Color(245, 42, 36), new Color(255, 232, 165)),
        GrandMasterCastWord.Seal => ("SEAL ", new Color(245, 22, 58), new Color(255, 205, 115)),
        GrandMasterCastWord.Blind => ("BLIND ", new Color(210, 218, 238), Color.White),
        GrandMasterCastWord.Astrolabe => ("ASTROLABE  ", new Color(245, 22, 58), new Color(255, 220, 120)),
        _ => ("PIERCE ", new Color(198, 86, 255), new Color(248, 232, 255))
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
        => Spawn(source, worldPos, Vector2.Zero, 4f, radiusPx, 38);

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

                EffectDrawing.DrawRunicArc(sb, screenPos, wordText, MathHelper.Lerp(48f, 145f * s, easeOut),
                    rot + progress * 1.2f, 26f * s, 4.2f, obsidian, glowCol, coreCol, fade * 0.95f);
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
                    rot + progress * 2.4f, 20f * s, 3.2f, obsidian, cyan, white, fade);
                break;
            }
            case 8: // RunicCastHalo — универсальное кольцо рунических слов для остальных кастов
            {
                float rot = Projectile.velocity.X;
                float targetR = Projectile.ai[1] > 0f ? Projectile.ai[1] : 88f;
                var (wordText, glowCol, coreCol) = ResolveCastWord((GrandMasterCastWord)(int)Projectile.velocity.Y);
                float curR = MathHelper.Lerp(targetR * 0.48f, targetR * 1.08f, easeOut);
                float glyphSize = Math.Clamp(targetR * 0.22f, 16f, 34f);

                sb.Draw(ring, screenPos, null, EffectDrawing.Emission(glowCol, 0.52f * fade),
                    rot, ring.Size() * 0.5f, (curR * 2f) / ring.Width, SpriteEffects.None, 0f);
                EffectDrawing.DrawRunicArc(sb, screenPos, wordText, curR, rot + progress * 1.15f,
                    glyphSize, 3.0f, obsidian, glowCol, coreCol, fade * 0.95f);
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

    private const int MaxHits = 5;
    private int _hitCooldown;
    private float _hitFlash;

    private int HitsTaken => (int)Projectile.ai[2];
    private int HitsRemaining => Math.Max(0, MaxHits - HitsTaken);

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

            if (HitsTaken >= MaxHits)
            {
                boss.NotifyDeathOrbShattered(Projectile.Center);
                Projectile.Kill();
                return;
            }

            // Отдача и треск щита на 1..4 попадании
            float dmgRatio = HitsTaken / (float)MaxHits;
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

        float dmgRatio = HitsTaken / (float)MaxHits;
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

        // Индикатор оставшихся хитов (5 золотых узлов по периметру)
        int left = HitsRemaining;
        float pipRadius = sphereDiam * 0.78f;
        for (int p = 0; p < left; p++)
        {
            float a = -Projectile.rotation * 1.6f + p * (MathHelper.TwoPi / MaxHits);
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
            bool triggerHeavyLightning = _retaliationCount % 3 == 0;

            // Агрессивный эффект контакта на каждый удар
            Color contactGlow = mirrored ? new Color(85, 225, 255) : new Color(245, 22, 58);
            Color contactCore = mirrored ? new Color(235, 252, 255) : new Color(255, 232, 236);
            EffectDrawing.SpawnParallaxNeedleWave(Projectile.Center, 16, 8f, 20f, contactGlow, contactCore, lengthScale: 1.05f);
            MestarienMestari.PulseCamera(Projectile.Center, hitAngle.ToRotationVector2(), triggerHeavyLightning ? 10f : 5.5f, 11f, triggerHeavyLightning ? 14 : 8);

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = triggerHeavyLightning ? -0.25f : 0.15f, Volume = triggerHeavyLightning ? 1.05f : 0.85f }, Projectile.Center);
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
                    if (triggerHeavyLightning)
                        GrandMasterTransientVfx.SpawnHeavyBloodLightning(Projectile.GetSource_FromThis(), Projectile.Center, boss.NPC.Center, mirrored: true);
                    else
                        GrandMasterTransientVfx.SpawnLightningBeam(Projectile.GetSource_FromThis(), Projectile.Center, boss.NPC.Center, mirrored: true);

                    float mult = triggerHeavyLightning ? 1.85f : 1.35f;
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

                    // Каждый 3-й хит — мощный ответный HDLightning прямо в игрока
                    if (triggerHeavyLightning)
                    {
                        GrandMasterTransientVfx.SpawnHeavyBloodLightning(Projectile.GetSource_FromThis(), Projectile.Center, ownerPlayer.Center, mirrored: false);
                        if (ownerPlayer.whoAmI == Main.myPlayer)
                        {
                            ownerPlayer.Hurt(
                                Terraria.DataStructures.PlayerDeathReason.ByProjectile(ownerPlayer.whoAmI, Projectile.whoAmI),
                                Projectile.damage * 2,
                                Math.Sign(ownerPlayer.Center.X - Projectile.Center.X)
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
                if (!Main.dedServ)
                {
                    ScreenPostProcessSystem.RequestFocusWarp(
                        worldCenter: Projectile.Center,
                        strength: IsTrail ? 0.45f : 0.88f,
                        powerScale: IsTrail ? 0.22f : 0.34f,
                        maxRadius: IsTrail ? 0.24f : 0.42f,
                        chroma: IsTrail ? 0.004f : 0.0075f,
                        rise: 0.85f,
                        fall: 0.075f
                    );

                    if (!IsTrail)
                        ScreenPostProcessSystem.RequestSoftScreenFlash(new Color(185, 35, 195), peakAlpha: 0.22f, fadeInTicks: 2, fadeOutTicks: 16, worldCenter: Projectile.Center);
                }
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
        float total = IsPlayerOrbitMode ? OrbitTotalLife : TotalLife;
        float lifeT = 1f - Projectile.timeLeft / total;
        float spawnEase = MathHelper.SmoothStep(0f, 1f, Math.Clamp(lifeT / 0.16f, 0f, 1f));
        float chargeT = IsPlayerOrbitMode
            ? Math.Clamp((((OrbitTotalLife - Projectile.timeLeft) % 60) - 38) / 22f, 0f, 1f)
            : (Projectile.timeLeft <= 38 ? 1f - Projectile.timeLeft / 38f : 0f);
        float pulse = 1f + MathF.Sin(time * (14f + chargeT * 28f)) * (0.04f + chargeT * 0.08f);
        float swellT = IsPlayerOrbitMode ? 0f : Math.Clamp((72f - Projectile.timeLeft) / 60f, 0f, 1f);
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
float orbitRadius = MathHelper.Lerp(590f, 435f, Math.Clamp(age / 32f, 0f, 1f));
        float angle = age * 0.036f + OrbitSlot * (MathHelper.TwoPi / 5f);
        Vector2 desiredPos = target.Center + angle.ToRotationVector2() * orbitRadius;

        Projectile.Center = Vector2.Lerp(Projectile.Center, desiredPos, age < 25 ? 0.14f : 0.24f);
        Projectile.velocity = Vector2.Zero;
        Projectile.rotation += 0.34f;

        // Лёгкий локальный warp от орбитальной чёрной дыры
        int shotCycle = age % 60;
        bool aboutToFire = age >= 30 && shotCycle >= 38;

        if (!Main.dedServ && aboutToFire)
        {
            float charge = (shotCycle - 38) / 22f;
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

        // Выстрел ArcaneNeedle каждые 2 секунды (на 120, 240 и 355 тике)
        if ((age >= 60 && age <= 300 && age % 60 == 0) || age == OrbitTotalLife - 5)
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

/// <summary>
/// 8. Узел ультимативной атаки SAUVAN YDIN (цепочка молний -> крест разломов SeraphicRiftSlash -> веер).
/// </summary>
public sealed class SauvanYdinTriggerNode : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.ShadowBeamHostile}";

    public override void SetDefaults()
    {
        Projectile.width = 44;
        Projectile.height = 44;
        Projectile.hostile = false;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 180;
    }

    public override void AI()
    {
        Projectile.velocity *= 0.96f;
        Projectile.rotation += 0.10f;

        if (Projectile.timeLeft == 110)
            MestarienMestari.PulseCamera(Projectile.Center, Vector2.UnitY, 12f, 12f, 18);

        if (Projectile.timeLeft == 60)
        {
            bool recursiveCascade = Projectile.ai[0] > 0.5f;
            bool hereticBonus = Projectile.ai[1] > 0.5f;
            int volleyCount = (recursiveCascade ? 28 : 20) + (hereticBonus ? 6 : 0);

            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                for (int i = 0; i < volleyCount; i++)
                {
                    float angle = i * (MathHelper.TwoPi / volleyCount);
                    Vector2 vel = angle.ToRotationVector2() * (recursiveCascade ? 12.5f : 10.5f);
                    int projType = (recursiveCascade && i % 4 == 0)
                        ? ModContent.ProjectileType<PhasingDuplicatingSphere>()
                        : ModContent.ProjectileType<GrandMasterArcaneNeedle>();

                    Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center, vel, projType, Projectile.damage, 0f, Main.myPlayer);
                }
            }

            EffectDrawing.SpawnParallaxNeedleWave(Projectile.Center, 24, 10f, 19f, new Color(255, 205, 70), new Color(255, 252, 250));
            MestarienMestari.PulseCamera(Projectile.Center, Vector2.UnitX, 14f, 12f, 20);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        SpriteBatch sb = Main.spriteBatch;
        Vector2 screenCenter = Projectile.Center - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;

        // Фаза радиальных молний (timeLeft 110..80)
        if (Projectile.timeLeft <= 110 && Projectile.timeLeft > 80)
        {
            float alpha = (Projectile.timeLeft - 80) / 30f;
            for (int i = 0; i < 8; i++)
            {
                float angle = i * MathHelper.PiOver4 + Projectile.rotation * 0.5f;
                Vector2 endScreen = screenCenter + angle.ToRotationVector2() * 380f;
                EffectDrawing.DrawUltraHDLightningCluster(sb, screenCenter, endScreen, time, alpha, new Color(10, 2, 6), new Color(255, 205, 70), new Color(255, 252, 250), sagPx: 0f);
            }
        }

        // Фаза сдвоенного разреза арены (timeLeft 60..20)
        if (Projectile.timeLeft <= 60 && Projectile.timeLeft > 20)
        {
            float riftProgress = 1f - (Projectile.timeLeft - 20) / 40f;
            EffectDrawing.DrawSeraphicRiftSlash(screenCenter, 0f, riftProgress, 1280f, 110f, new Color(10, 2, 6), new Color(255, 205, 70), new Color(245, 22, 58), new Color(255, 252, 250), 1.3f);
            EffectDrawing.DrawSeraphicRiftSlash(screenCenter, MathHelper.PiOver2, riftProgress, 1280f, 110f, new Color(10, 2, 6), new Color(255, 205, 70), new Color(245, 22, 58), new Color(255, 252, 250), 1.3f);
        }

        Texture2D star = EffectDrawing.PointedStarRay;
        sb.Draw(star, screenCenter, null, EffectDrawing.Emission(new Color(255, 205, 70), 1.3f), Projectile.rotation, star.Size() * 0.5f, 1.1f, SpriteEffects.None, 0f);
        return false;
    }
}

/// <summary>
/// 9. Оккультные глаза периметра для ульты Conclave of a Thousand Eyes.
/// </summary>
public sealed class ConclaveWatcherEyeProjectile : ModProjectile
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
        Projectile.timeLeft = 75;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (Projectile.timeLeft > 22)
            return false;

        Vector2 end = Projectile.Center + Projectile.velocity * 1250f;
        float point = 0f;
        return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), Projectile.Center, end, 18f, ref point);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Vector2 endWorld = Projectile.Center + Projectile.velocity * 1250f;

        if (Projectile.timeLeft <= 22)
        {
            float progress = 1f - Projectile.timeLeft / 22f;
            EffectDrawing.DrawCrimsonLightning(Projectile.Center, endWorld, progress, Projectile.whoAmI * 2.17f, intensity: 1.35f, blackMode: false);
        }
        else
        {
            EffectDrawing.DrawVoidSlackTether(
                sb: Main.spriteBatch,
                startScreen: Projectile.Center - Main.screenPosition,
                endScreen: endWorld - Main.screenPosition,
                time: Main.GlobalTimeWrappedHourly,
                opacity: 0.42f,
                darkColor: new Color(10, 2, 6),
                crimsonColor: new Color(245, 22, 58),
                sagPx: 0f
            );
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
            scale: new Vector2(2.0f),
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
    private bool IsCrimsonRetaliation => Projectile.ai[0] > 0.5f;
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
        float startSpeed = baseSpd * 0.28f;
        float surgeSpeed = baseSpd * 1.85f;
        float maxDriveSpeed = baseSpd * 2.95f;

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
        Color obsidian     = crimson ? new(14, 2, 6)     : new(10, 2, 16);
        Color deepViolet   = crimson ? new(135, 10, 26)  : new(96, 20, 172);
        Color brightViolet = crimson ? new(245, 22, 58)  : new(188, 76, 255);
        Color lavenderCore = crimson ? new(255, 225, 228): new(246, 232, 255);

        float age = Projectile.localAI[0];
        float spawnT = Math.Clamp(age / 14f, 0f, 1f);
        float spawnEase = 1f - MathF.Pow(1f - spawnT, 3f);

        float baseSpd = Math.Max(4f, Projectile.localAI[1]);
        float normSpeed = Math.Clamp(Projectile.velocity.Length() / (baseSpd * 2.2f), 0.18f, 1f);

        Vector2 headPos = Projectile.Center - Main.screenPosition;
        float bodyLen = MathHelper.Lerp(64f, 148f, normSpeed) * MathHelper.Lerp(0.25f, 1f, spawnEase);
        float bodyThick = MathHelper.Lerp(32f, 22f, normSpeed) * MathHelper.Lerp(0.35f, 1f, spawnEase);
        // 0. Красная линия траектории (ярко читается на задержке 0..14 и плавно гаснет при разгоне до 36 тика)
        if (age < 166f)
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
            float len = MathHelper.Lerp(30f, 98f, t) * Math.Max(0.4f, normSpeed) * spawnEase;
            float thick = MathHelper.Lerp(5f, 24f, t) * spawnEase;

            sb.Draw(diamond, trailPos, null, EffectDrawing.Surface(obsidian, 0.60f * t * t),
                Projectile.oldRot[i], diamondOrigin, new Vector2((len * 1.06f) / diamond.Width, (thick * 1.35f) / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, trailPos, null, EffectDrawing.Emission(deepViolet, 0.58f * t * t),
                Projectile.oldRot[i], diamondOrigin, new Vector2(len / diamond.Width, thick / diamond.Height), SpriteEffects.None, 0f);
        }

        // 3. Ромбовидное тело дротика
        Vector2 bodyScale = new(bodyLen / diamond.Width, bodyThick / diamond.Height);

        sb.Draw(bloom, headPos, null, EffectDrawing.Emission(deepViolet, 0.58f * spawnEase), 0f, bloom.Size() * 0.5f, 80f / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(diamond, headPos, null, EffectDrawing.Surface(obsidian, 0.96f * spawnEase), Projectile.rotation, diamondOrigin, bodyScale * new Vector2(1.12f, 1.62f), SpriteEffects.None, 0f);
        sb.Draw(diamond, headPos, null, EffectDrawing.Emission(brightViolet, 1.0f * spawnEase), Projectile.rotation, diamondOrigin, bodyScale, SpriteEffects.None, 0f);
        sb.Draw(diamond, headPos, null, EffectDrawing.Surface(obsidian, 0.62f * spawnEase), Projectile.rotation, diamondOrigin, bodyScale * new Vector2(0.84f, 0.56f), SpriteEffects.None, 0f);
        sb.Draw(diamond, headPos, null, EffectDrawing.Emission(lavenderCore, 0.98f * spawnEase), Projectile.rotation, diamondOrigin, bodyScale * new Vector2(0.74f, 0.30f), SpriteEffects.None, 0f);

        // 4. Поперечная искра на «гарде»
        float glintScale = MathHelper.Lerp(1.3f, 0.85f, normSpeed) * spawnEase;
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
    private int TelegraphTicks => IsCircleScatter ? 55 : 80; // ~1.33 сек на реакцию для обычных фаерболов
    private bool IsCircleScatter => Projectile.ai[1] < 0f;
    private float BlastRadius => IsCircleScatter ? 195f : 262f;
    private float OrbRatio => Math.Clamp(Projectile.ai[2] / 12f, 0f, 1f);
    private int SpawnChargeTicks => IsCircleScatter ? 12 : 34;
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
        Projectile.hostile = true;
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

            return;
        }

        Projectile.rotation += 0.18f;
        bool telegraphing = Projectile.timeLeft <= TelegraphTicks;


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
                        float maxTurn = MathHelper.Lerp(0.056f, 0.082f, OrbRatio);
                        float delta = MathHelper.Clamp(MathHelper.WrapAngle(desiredAngle - currentAngle), -maxTurn, maxTurn);
                        float targetSpeed = MathHelper.Lerp(11.8f, 14.5f, OrbRatio);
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
            ScreenPostProcessSystem.RequestWorldSpaceWarp(Projectile.Center, strength: 0.85f, powerScale: 0.30f, maxRadius: 0.68f, chroma: 0.007f);
            ScreenPostProcessSystem.TriggerFisheye(Projectile.Center, strength: -0.56f, radius: 1.02f, decay: 0.08f);
            ScreenPostProcessSystem.RequestSoftScreenFlash(new Color(255, 110, 38), peakAlpha: 0.36f, fadeInTicks: 2, fadeOutTicks: 22, worldCenter: Projectile.Center);
            ScreenPostProcessSystem.AddScorchCrack(Projectile.Center, scale: 1.75f);
        }

        EffectDrawing.SpawnParallaxNeedleWave(Projectile.Center, 28, 11f, 25f, new Color(255, 110, 30), new Color(255, 248, 220), lengthScale: 1.35f);
        MestarienMestari.PulseCamera(Projectile.Center, Vector2.UnitY, 17f, 14f, 24);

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
        float baseDiam = IsCircleScatter ? 92f : 118f;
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
    private const int TelegraphEnd = 42;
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
    }

    public override bool CanHitPlayer(Player target)
    {
        return Elapsed >= DragInEnd + 24 && Elapsed <= HoldEnd;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (Elapsed < TelegraphEnd) return false;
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

    private const int TotalLife = 126;
    private const int TelegraphEnd = 42;
    private const int AimLockBeforeStrike = 14;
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
            if (p < 0.18f)
                continue;

            BuildStrikeCurve(k, p, time, pts);
            for (int s = 0; s < segs - 1; s++)
            {
                float cp = 0f;
                if (Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), pts[s], pts[s + 1], 22f, ref cp))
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
        Projectile.width = 34;
        Projectile.height = 34;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = 1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 240;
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
                float desired = (target.Center - Projectile.Center).ToRotation();
                float current = Projectile.velocity.ToRotation();
                float maxTurn = MathHelper.Lerp(0.032f, 0.048f, Math.Clamp(Projectile.ai[1] / 12f, 0f, 1f));
                float next = current + MathHelper.Clamp(MathHelper.WrapAngle(desired - current), -maxTurn, maxTurn);
                float speed = MathHelper.Lerp(Projectile.velocity.Length(), 9.2f, 0.05f);
                Projectile.velocity = next.ToRotationVector2() * speed;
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

        // 2. Задняя часть 2.5D алхимического круга-портала на краю экрана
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

        // 3. Массивный огненный fake-3D цилиндр
        float len = GetCurrentBeamLength();
        if (len > 4f)
        {
            float widthScale = e > ActiveEndTick
                ? disappear * disappear
                : (e < ChargeTicks + 8 ? MathHelper.Lerp(0.45f, 1f, (e - ChargeTicks) / 8f) : 1f);

            EffectDrawing.DrawAlchemicalBeam(
                sb: sb,
                startWorld: Projectile.Center,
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
                drawNozzleBloom: true
            );

            // 4. Переднее 2.5D фокусирующее кольцо поверх ствола (создаёт объём выхода луча из портала)
            EffectDrawing.DrawPerspectiveAlchemicalCircle(
                sb: sb,
                screenCenter: startScreen + dir * 28f,
                radiusPx: portalRadius * widthScale,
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
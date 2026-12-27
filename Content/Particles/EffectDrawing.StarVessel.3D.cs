#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;

namespace helluvia01.Content.Particles;

/// <summary>
/// Усиленный 3D-движок и объёмный параллакс для Фазы 2 The Zero Axiom (сапфир + изумруд + бриллиантовый белый):
///  - Гигантский глубокий 3D-куб пространства (Stage 1) + полноэкранные летящие 3D-решётки лазеров;
///  - 3D warp-частицы глубины для ощущения драйва и скорости;
///  - Глубокий 3D Z-туннель с объёмно-залитыми полыми рамками, плитами, спиралями, крестами и золотыми Z-кольцами;
///  - Быстрая сортировка и GPU BasicEffect рендер 140+ 3D-параллакс кубов (сапфир, изумруд, золото и глубокие белые кубы);
///  - Глубокие Z-силуэты игл и объёмные 3D-лазеры с параллакс-шторой.
/// </summary>
public static partial class EffectDrawing
{
    public readonly record struct ParallaxCubeDrawItem(
        Vector2 AnchorWorld,
        float DepthZ,
        float HalfSizePx,
        float Yaw,
        float Pitch,
        float Roll,
        byte ColorMode, // 0 = Sapphire, 1 = Emerald, 2 = Imperial Gold (Parryable), 3 = Deep Pristine White
        float Alpha,
        float GlowPulse01
    );

    public enum TunnelObstacleKind : byte
    {
        SpiralTurbine = 0,
        InvertedRectFrame = 1,
        TiltedMonolithSlab = 2,
        RotatingCross = 3,
        GoldenParryRing = 4
    }

    private static readonly Vector3[] UnitCubeVerts =
    [
        new(-1f, -1f, -1f), new( 1f, -1f, -1f), new( 1f,  1f, -1f), new(-1f,  1f, -1f),
        new(-1f, -1f,  1f), new( 1f, -1f,  1f), new( 1f,  1f,  1f), new(-1f,  1f,  1f)
    ];

    private static readonly (int A, int B, int C, int D)[] UnitCubeQuads =
    [
        (4, 5, 6, 7), // Front (+Z)
        (1, 0, 3, 2), // Back (-Z)
        (0, 4, 7, 3), // Left (-X)
        (5, 1, 2, 6), // Right (+X)
        (0, 1, 5, 4), // Top (-Y)
        (3, 7, 6, 2)  // Bottom (+Y)
    ];

    private static readonly (int A, int B)[] UnitCubeEdges =
    [
        (0, 1), (1, 2), (2, 3), (3, 0),
        (4, 5), (5, 6), (6, 7), (7, 4),
        (0, 4), (1, 5), (2, 6), (3, 7)
    ];

    private struct BatchTri3D
    {
        public Vector2 P0, P1, P2;
        public float DepthZ;
        public Color C0, C1, C2;
    }

    private const int MaxBatch3DTris = 4096;
    private static readonly BatchTri3D[] _triBatch3D = new BatchTri3D[MaxBatch3DTris];
    private static readonly VertexPositionColor[] _gpuVerts3D = new VertexPositionColor[MaxBatch3DTris * 3];
    private static readonly int[] _cubeSortIdx = new int[256];

    /// <summary>
    /// Единая 3D-перспективная проекция с живым параллаксом от позиции игрока:
    /// Z = 1.0 — плоскость боя игрока (1:1); Z > 1.0 — глубже за ареной; Z < 1.0 — ближе к экрану/камере.
    /// </summary>
    public static Vector2 Project3DParallaxWorld(
        Vector2 anchorWorld,
        float depthZ,
        Vector2 vanishingCenterWorld,
        Vector2 playerOffsetNorm,
        float parallaxStrengthPx = 115f)
    {
        float safeZ = Math.Max(0.16f, depthZ);
        float invZ = 1f / safeZ;
        Vector2 parallaxShift = -playerOffsetNorm * ((invZ - 1f) * parallaxStrengthPx);
        return vanishingCenterWorld + (anchorWorld - vanishingCenterWorld) * invZ + parallaxShift;
    }

    private static void Flush3DGlassTriangles(GraphicsDevice gd, int triCount, bool alreadySorted = false)
    {
        if (triCount <= 0)
            return;

        try
        {
            if (!alreadySorted && triCount > 1)
            {
                for (int i = 1; i < triCount; i++)
                {
                    BatchTri3D key = _triBatch3D[i];
                    int j = i - 1;
                    while (j >= 0 && _triBatch3D[j].DepthZ < key.DepthZ)
                    {
                        _triBatch3D[j + 1] = _triBatch3D[j];
                        j--;
                    }
                    _triBatch3D[j + 1] = key;
                }
            }

            int v = 0;
            for (int i = 0; i < triCount; i++)
            {
                ref readonly BatchTri3D t = ref _triBatch3D[i];
                _gpuVerts3D[v++] = new VertexPositionColor(new Vector3(t.P0, 0f), t.C0);
                _gpuVerts3D[v++] = new VertexPositionColor(new Vector3(t.P1, 0f), t.C1);
                _gpuVerts3D[v++] = new VertexPositionColor(new Vector3(t.P2, 0f), t.C2);
            }

            Viewport vp = gd.Viewport;
            BasicEffect meshFx = EnsureAxiomMeshEffect(gd);
            meshFx.World = ActiveStarVesselMatrix;
            meshFx.View = Matrix.Identity;
            meshFx.Projection = Matrix.CreateOrthographicOffCenter(0f, vp.Width, vp.Height, 0f, -1f, 1f);

            gd.BlendState = BlendState.AlphaBlend;
            gd.DepthStencilState = DepthStencilState.None;
            gd.RasterizerState = RasterizerState.CullNone;

            foreach (EffectPass pass in meshFx.CurrentTechnique.Passes)
            {
                pass.Apply();
                gd.DrawUserPrimitives(PrimitiveType.TriangleList, _gpuVerts3D, 0, triCount);
            }
        }
        catch
        {
        }
    }

    // =========================================================================
    // 0. 3D WARP-ЗВЁЗДЫ / ИСКРЫ ГЛУБИНЫ (ДРАЙВ И ПОЛЁТ СКВОЗЬ ПРОСТРАНСТВО)
    // =========================================================================

    public static void Draw3DDepthWarpParticles(
        SpriteBatch sb,
        Rectangle arenaWorld,
        Vector2 vanishingWorld,
        Vector2 playerOffsetNorm,
        float intensity01,
        float speedScale = 1.0f)
    {
        float inten = Math.Clamp(intensity01, 0f, 1f);
        if (Main.dedServ || inten <= 0.01f || arenaWorld.IsEmpty)
            return;

        float time = Main.GlobalTimeWrappedHourly * (0.68f * speedScale);
        Color sapphire = new(44, 174, 255);
        Color emerald  = new(42, 245, 158);
        Color iceWhite = new(226, 248, 255);

        const int count = 42;
        for (int i = 0; i < count; i++)
        {
            float h1 = Hash01(i * 19.7f + 2.3f);
            float h2 = Hash01(i * 37.1f + 8.9f);
            float h3 = Hash01(i * 53.3f + 4.1f);
            float cyc = (time * (0.65f + h3 * 0.70f) + h1) % 1f;

            float zHead = 5.4f * MathF.Pow(0.28f / 5.4f, cyc);
            float zTail = zHead * 1.24f;
            float fade = MathF.Sin(cyc * MathHelper.Pi) * inten;
            if (fade <= 0.02f)
                continue;

            // Расставляем по внешнему периметру (центр не засоряем!)
            float ang = h2 * MathHelper.TwoPi;
            float rad = MathHelper.Lerp(0.32f, 0.78f, h3);
            Vector2 anchor = vanishingWorld + new Vector2(MathF.Cos(ang) * arenaWorld.Width * rad, MathF.Sin(ang) * arenaWorld.Height * rad);

            Vector2 pHead = Project3DParallaxWorld(anchor, zHead, vanishingWorld, playerOffsetNorm, 130f) - Main.screenPosition;
            Vector2 pTail = Project3DParallaxWorld(anchor, zTail, vanishingWorld, playerOffsetNorm, 130f) - Main.screenPosition;

            Color col = (i % 5 == 0) ? iceWhite : ((i % 2 == 0) ? sapphire : emerald);
            float thick = Math.Clamp(1.4f / Math.Max(0.35f, zHead), 1.0f, 3.6f);
            DrawCrispLine(sb, pTail, pHead, thick, Emission(col, 0.42f * fade));
        }
    }

    // =========================================================================
    // 1. ГИГАНТСКИЙ ГЛУБОКИЙ 3D-КУБ ПРОСТРАНСТВА + ПОЛНОЭКРАННАЯ 3D-РЕШЁТКА ЛАЗЕРОВ
    // =========================================================================

    /// <summary>
    /// Рисует иллюзию нахождения внутри гигантского глубокого 3D-куба на весь экран (Z = 1.0 .. 6.2),
    /// с 4 угловыми рёбрами, стеновыми линиями, уходящими в глубину рамками и светящейся задней гранью!
    /// </summary>
    public static void DrawGiantDeepCubeSpace(
        SpriteBatch sb,
        Rectangle arenaWorld,
        Vector2 playerOffsetNorm,
        float intensity01,
        float pulseFlash01 = 0f)
    {
        float inten = Math.Clamp(intensity01, 0f, 1f);
        if (Main.dedServ || inten <= 0.01f || arenaWorld.IsEmpty)
            return;

        Vector2 van = arenaWorld.Center.ToVector2();
        float time = Main.GlobalTimeWrappedHourly;

        Span<Vector2> corners = stackalloc Vector2[4];
        corners[0] = new Vector2(arenaWorld.Left,  arenaWorld.Top);
        corners[1] = new Vector2(arenaWorld.Right, arenaWorld.Top);
        corners[2] = new Vector2(arenaWorld.Right, arenaWorld.Bottom);
        corners[3] = new Vector2(arenaWorld.Left,  arenaWorld.Bottom);

        Color sapphire = new(32, 152, 255);
        Color emerald  = new(28, 236, 146);
        Color bright   = Color.Lerp(new Color(172, 236, 255), Color.White, pulseFlash01 * 0.65f);

        const float maxDepthZ = 6.2f;

        // 1. Светящаяся задняя грань гигантского куба на Z = 6.2 (из неё рождаются летящие решётки!)
        Span<Vector2> farPts = stackalloc Vector2[4];
        for (int c = 0; c < 4; c++)
            farPts[c] = Project3DParallaxWorld(corners[c], maxDepthZ, van, playerOffsetNorm, 145f) - Main.screenPosition;

        Vector2 farCenter = (farPts[0] + farPts[2]) * 0.5f;
        Texture2D bloom = SoftBloomCircle;
        sb.Draw(bloom, farCenter, null, Emission(sapphire, (0.28f + 0.20f * pulseFlash01) * inten),
            0f, bloom.Size() * 0.5f, 320f / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, farCenter, null, Emission(emerald, (0.20f + 0.16f * pulseFlash01) * inten),
            0f, bloom.Size() * 0.5f, 170f / bloom.Width, SpriteEffects.None, 0f);

        for (int c = 0; c < 4; c++)
            DrawCrispLine(sb, farPts[c], farPts[(c + 1) & 3], 1.8f, Emission(bright, (0.48f + 0.30f * pulseFlash01) * inten));

        // 2. 4 главных угловых ребра куба + продольные рёбра стен/пола/потолка, уходящие в бесконечную глубину!
        for (int c = 0; c < 4; c++)
        {
            Vector2 nearPt = Project3DParallaxWorld(corners[c], 0.90f, van, playerOffsetNorm, 145f) - Main.screenPosition;
            Color railCol = (c % 2 == 0) ? sapphire : emerald;
            DrawCrispLine(sb, farPts[c], nearPt, 4.2f, Emission(railCol, 0.22f * inten));
            DrawCrispLine(sb, farPts[c], nearPt, 1.5f, Emission(bright, 0.54f * inten));
        }

        // Продольные чертёжные линии по полу, потолку и боковым стенам гигантского куба
        const int sideDivs = 3;
        Color wallGuideCol = Emission(sapphire, 0.15f * inten);
        for (int d = 1; d < sideDivs; d++)
        {
            float frac = d / (float)sideDivs;
            // Верхняя и нижняя стены
            float wx = MathHelper.Lerp(arenaWorld.Left, arenaWorld.Right, frac);
            DrawCrispLine(sb, Project3DParallaxWorld(new Vector2(wx, arenaWorld.Top), maxDepthZ, van, playerOffsetNorm, 145f) - Main.screenPosition,
                              Project3DParallaxWorld(new Vector2(wx, arenaWorld.Top), 0.90f, van, playerOffsetNorm, 145f) - Main.screenPosition, 1.1f, wallGuideCol);
            DrawCrispLine(sb, Project3DParallaxWorld(new Vector2(wx, arenaWorld.Bottom), maxDepthZ, van, playerOffsetNorm, 145f) - Main.screenPosition,
                              Project3DParallaxWorld(new Vector2(wx, arenaWorld.Bottom), 0.90f, van, playerOffsetNorm, 145f) - Main.screenPosition, 1.1f, wallGuideCol);
            // Левая и правая стены
            float wy = MathHelper.Lerp(arenaWorld.Top, arenaWorld.Bottom, frac);
            DrawCrispLine(sb, Project3DParallaxWorld(new Vector2(arenaWorld.Left, wy), maxDepthZ, van, playerOffsetNorm, 145f) - Main.screenPosition,
                              Project3DParallaxWorld(new Vector2(arenaWorld.Left, wy), 0.90f, van, playerOffsetNorm, 145f) - Main.screenPosition, 1.1f, wallGuideCol);
            DrawCrispLine(sb, Project3DParallaxWorld(new Vector2(arenaWorld.Right, wy), maxDepthZ, van, playerOffsetNorm, 145f) - Main.screenPosition,
                              Project3DParallaxWorld(new Vector2(arenaWorld.Right, wy), 0.90f, van, playerOffsetNorm, 145f) - Main.screenPosition, 1.1f, wallGuideCol);
        }

        // 3. Медленно наплывающие сечения-рамки гигантского куба (подчёркивают масштаб пространства!)
        const int depthSlices = 8;
        Span<Vector2> sPts = stackalloc Vector2[4];
        for (int s = 0; s < depthSlices; s++)
        {
            float cyc = (time * 0.28f + s / (float)depthSlices) % 1f;
            float z = maxDepthZ * MathF.Pow(0.72f / maxDepthZ, cyc);
            float sliceFade = MathF.Sin(cyc * MathHelper.Pi) * (0.28f + 0.16f * pulseFlash01) * inten;
            if (sliceFade <= 0.015f)
                continue;

            Color sCol = (s % 2 == 0) ? sapphire : emerald;
            for (int c = 0; c < 4; c++)
                sPts[c] = Project3DParallaxWorld(corners[c], z, van, playerOffsetNorm, 145f) - Main.screenPosition;

            for (int c = 0; c < 4; c++)
                DrawCrispLine(sb, sPts[c], sPts[(c + 1) & 3], 1.3f, Emission(sCol, sliceFade));
        }
    }

    /// <summary>
    /// Полноэкранная летящая из глубокого куба 3D-параллакс решётка лазеров:
    /// поддерживает обычную (0°) и наклонную (±38°/45°) ориентацию, видна издалека (Z=5.4) и накрывает 100% экрана!
    /// </summary>
    public static void Draw3DParallaxLaserGrid(
        SpriteBatch sb,
        Rectangle arenaWorld,
        ReadOnlySpan<float> localOffsetsX,
        ReadOnlySpan<float> localOffsetsY,
        float rotationRad,
        float depthZ,
        float spawnZ,
        float fireFlash01,
        bool isEmeraldVariant,
        Vector2 playerOffsetNorm)
    {
        if (Main.dedServ || depthZ <= 0.16f)
            return;

        Vector2 van = arenaWorld.Center.ToVector2();
        float nearness = Math.Clamp(1f - MathF.Abs(depthZ - 1.0f) * 0.42f, 0.16f, 1.0f);
        float fadeOut = depthZ < 0.92f ? Math.Clamp((depthZ - 0.22f) / 0.70f, 0f, 1f) : 1f;
        float fadeIn  = Math.Clamp((spawnZ - depthZ) / 0.65f, 0.22f, 1f);
        float alpha   = fadeIn * fadeOut;
        if (alpha <= 0.01f)
            return;

        Color outer = isEmeraldVariant ? new Color(18, 226, 128) : new Color(28, 138, 255);
        Color mid   = isEmeraldVariant ? new Color(138, 255, 202) : new Color(134, 218, 255);
        Color rail  = isEmeraldVariant ? new Color(196, 255, 228) : new Color(198, 240, 255);

        bool tilted = MathF.Abs(rotationRad) > 0.01f;
        Vector2 ax = rotationRad.ToRotationVector2();
        Vector2 ay = (rotationRad + MathHelper.PiOver2).ToRotationVector2();
        float spanHalfW = tilted ? MathF.Sqrt(arenaWorld.Width * arenaWorld.Width + arenaWorld.Height * arenaWorld.Height) * 0.54f : arenaWorld.Width * 0.5f;
        float spanHalfH = tilted ? spanHalfW : arenaWorld.Height * 0.5f;

        Vector2 GridPointWorld(float lx, float ly) => van + ax * lx + ay * ly;

        // 1. Полноэкранный телеграф на плоскости игрока Z = 1.0
        if (depthZ > 1.03f && depthZ < 2.8f)
        {
            float teleProgress = 1f - Math.Clamp((depthZ - 1.0f) / 1.8f, 0f, 1f);
            float teleA = MathHelper.Lerp(0.08f, 0.48f, teleProgress * teleProgress) * alpha;
            Color teleCol = Emission(mid, teleA);

            for (int i = 0; i < localOffsetsX.Length; i++)
            {
                Vector2 a = GridPointWorld(localOffsetsX[i], -spanHalfH) - Main.screenPosition;
                Vector2 b = GridPointWorld(localOffsetsX[i],  spanHalfH) - Main.screenPosition;
                DrawCrispLine(sb, a, b, 1.5f, teleCol);
            }
            for (int j = 0; j < localOffsetsY.Length; j++)
            {
                Vector2 a = GridPointWorld(-spanHalfW, localOffsetsY[j]) - Main.screenPosition;
                Vector2 b = GridPointWorld( spanHalfW, localOffsetsY[j]) - Main.screenPosition;
                DrawCrispLine(sb, a, b, 1.5f, teleCol);
            }
        }

        // 2. Внешняя рамка летящей решётки (при 0° скользит по стенам куба, при наклоне — вращающийся ромб-рамка!)
        float scale = 1f / Math.Max(0.20f, depthZ);
        float tailZ = depthZ + 0.42f;
        float beamHalfW = Math.Clamp((4.6f + fireFlash01 * 8.0f) * scale, 1.8f, 24f);
        float beamInt = Math.Clamp((0.36f + nearness * 0.52f + fireFlash01 * 0.55f) * alpha, 0f, 1f);

        Span<Vector2> frameW = stackalloc Vector2[4];
        float fw = tilted ? arenaWorld.Width * 0.56f : arenaWorld.Width * 0.5f;
        float fh = tilted ? arenaWorld.Height * 0.62f : arenaWorld.Height * 0.5f;
        frameW[0] = GridPointWorld(-fw, -fh);
        frameW[1] = GridPointWorld( fw, -fh);
        frameW[2] = GridPointWorld( fw,  fh);
        frameW[3] = GridPointWorld(-fw,  fh);

        Span<Vector2> frameF = stackalloc Vector2[4];
        Span<Vector2> frameB = stackalloc Vector2[4];
        for (int c = 0; c < 4; c++)
        {
            frameF[c] = Project3DParallaxWorld(frameW[c], depthZ, van, playerOffsetNorm, 145f) - Main.screenPosition;
            frameB[c] = Project3DParallaxWorld(frameW[c], tailZ,  van, playerOffsetNorm, 145f) - Main.screenPosition;
        }
        for (int c = 0; c < 4; c++)
        {
            int next = (c + 1) & 3;
            DrawCrispLine(sb, frameB[c], frameF[c], Math.Max(1.3f, beamHalfW * 0.62f), Emission(outer, 0.52f * beamInt));
            DrawCrispLine(sb, frameF[c], frameF[next], Math.Max(1.8f, beamHalfW * 0.90f), Emission(mid, 0.76f * beamInt));
        }

        // 3. Все линии решётки (обычной или наклонной!) на глубине depthZ
        for (int i = 0; i < localOffsetsX.Length; i++)
        {
            Vector2 wA = GridPointWorld(localOffsetsX[i], -spanHalfH);
            Vector2 wB = GridPointWorld(localOffsetsX[i],  spanHalfH);
            Vector2 pA = Project3DParallaxWorld(wA, depthZ, van, playerOffsetNorm, 145f) - Main.screenPosition;
            Vector2 pB = Project3DParallaxWorld(wB, depthZ, van, playerOffsetNorm, 145f) - Main.screenPosition;

            if (fireFlash01 > 0.05f)
            {
                DrawHighDetailPlasmaBeamCore(sb, pA, pB, beamHalfW, outer, mid, rail, beamInt, seed: i * 2.1f, drawHelixAndSparks: true);
            }
            else
            {
                Vector2 tA = Project3DParallaxWorld(wA, tailZ, van, playerOffsetNorm, 145f) - Main.screenPosition;
                Vector2 tB = Project3DParallaxWorld(wB, tailZ, van, playerOffsetNorm, 145f) - Main.screenPosition;
                DrawCrispLine(sb, tA, tB, Math.Max(1.1f, beamHalfW * 0.48f), Emission(outer, 0.24f * alpha));
                DrawCrispLine(sb, pA, pB, beamHalfW * 2.2f, Emission(outer, 0.34f * beamInt));
                DrawCrispLine(sb, pA, pB, beamHalfW * 0.88f, Emission(mid, 0.92f * beamInt));
            }
        }

        for (int j = 0; j < localOffsetsY.Length; j++)
        {
            Vector2 wA = GridPointWorld(-spanHalfW, localOffsetsY[j]);
            Vector2 wB = GridPointWorld( spanHalfW, localOffsetsY[j]);
            Vector2 pA = Project3DParallaxWorld(wA, depthZ, van, playerOffsetNorm, 145f) - Main.screenPosition;
            Vector2 pB = Project3DParallaxWorld(wB, depthZ, van, playerOffsetNorm, 145f) - Main.screenPosition;

            if (fireFlash01 > 0.05f)
            {
                DrawHighDetailPlasmaBeamCore(sb, pA, pB, beamHalfW, outer, mid, rail, beamInt, seed: 7.3f + j * 2.1f, drawHelixAndSparks: true);
            }
            else
            {
                Vector2 tA = Project3DParallaxWorld(wA, tailZ, van, playerOffsetNorm, 145f) - Main.screenPosition;
                Vector2 tB = Project3DParallaxWorld(wB, tailZ, van, playerOffsetNorm, 145f) - Main.screenPosition;
                DrawCrispLine(sb, tA, tB, Math.Max(1.1f, beamHalfW * 0.48f), Emission(outer, 0.24f * alpha));
                DrawCrispLine(sb, pA, pB, beamHalfW * 2.2f, Emission(outer, 0.34f * beamInt));
                DrawCrispLine(sb, pA, pB, beamHalfW * 0.88f, Emission(mid, 0.92f * beamInt));
            }
        }

        // 4. Светящиеся 3D-узлы на каждом пересечении решётки + рёбра глубины
        Texture2D bloom = SoftBloomCircle;
        Texture2D diamond = SoftSharpDiamond;
        Vector2 dOrig = diamond.Size() * 0.5f;

        for (int i = 0; i < localOffsetsX.Length; i++)
        {
            for (int j = 0; j < localOffsetsY.Length; j++)
            {
                Vector2 nodeW = GridPointWorld(localOffsetsX[i], localOffsetsY[j]);
                Vector2 pNode = Project3DParallaxWorld(nodeW, depthZ, van, playerOffsetNorm, 145f) - Main.screenPosition;
                Vector2 tNode = Project3DParallaxWorld(nodeW, tailZ,  van, playerOffsetNorm, 145f) - Main.screenPosition;

                DrawCrispLine(sb, tNode, pNode, Math.Max(1.1f, 2.3f * scale), Emission(mid, 0.46f * beamInt));
                float flareSz = Math.Clamp((17f + fireFlash01 * 32f) * scale, 6f, 60f);
                sb.Draw(bloom, pNode, null, Emission(outer, 0.52f * beamInt), 0f, bloom.Size() * 0.5f, flareSz / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(diamond, pNode, null, Emission(Color.White, 0.92f * beamInt), rotationRad + MathHelper.PiOver4, dOrig,
                    new Vector2((flareSz * 0.55f) / diamond.Width, (flareSz * 0.55f) / diamond.Height), SpriteEffects.None, 0f);
            }
        }
    }

    // =========================================================================
    // 2. ГЛУБОКИЙ 3D Z-ТУННЕЛЬ И ОБЪЁМНЫЕ 3D-ПРЕПЯТСТВИЯ (ЭТАП 3)
    // =========================================================================

    public static void Draw3DDepthTunnelBackdrop(
        SpriteBatch sb,
        Vector2 tunnelCenterWorld,
        Vector2 tunnelHalfExtentsPx,
        float tunnelRotationRad,
        float intensity01,
        Vector2 playerOffsetNorm)
    {
        float inten = Math.Clamp(intensity01, 0f, 1f);
        if (Main.dedServ || inten <= 0.01f)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Vector2 vanCenter = tunnelCenterWorld;

        Vector2 ax = tunnelRotationRad.ToRotationVector2();
        Vector2 ay = (tunnelRotationRad + MathHelper.PiOver2).ToRotationVector2();

        Span<Vector2> localCorners = stackalloc Vector2[4];
        localCorners[0] = -ax * tunnelHalfExtentsPx.X - ay * tunnelHalfExtentsPx.Y;
        localCorners[1] =  ax * tunnelHalfExtentsPx.X - ay * tunnelHalfExtentsPx.Y;
        localCorners[2] =  ax * tunnelHalfExtentsPx.X + ay * tunnelHalfExtentsPx.Y;
        localCorners[3] = -ax * tunnelHalfExtentsPx.X + ay * tunnelHalfExtentsPx.Y;

        Color sapphire = new(34, 152, 255);
        Color emerald  = new(32, 238, 146);

        Vector2 farPortal = Project3DParallaxWorld(vanCenter, 4.6f, vanCenter, playerOffsetNorm, 145f) - Main.screenPosition;
        Texture2D bloom = SoftBloomCircle;
        sb.Draw(bloom, farPortal, null, Emission(sapphire, 0.42f * inten), 0f, bloom.Size() * 0.5f, 300f / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, farPortal, null, Emission(emerald, 0.36f * inten), 0f, bloom.Size() * 0.5f, 150f / bloom.Width, SpriteEffects.None, 0f);

        for (int c = 0; c < 4; c++)
        {
            Vector2 pNear = Project3DParallaxWorld(vanCenter + localCorners[c], 0.92f, vanCenter, playerOffsetNorm, 145f) - Main.screenPosition;
            Vector2 pFar  = Project3DParallaxWorld(vanCenter + localCorners[c], 4.80f, vanCenter, playerOffsetNorm, 145f) - Main.screenPosition;
            Color railCol = (c % 2 == 0) ? sapphire : emerald;
            DrawCrispLine(sb, pFar, pNear, 4.0f, Emission(railCol, 0.26f * inten));
            DrawCrispLine(sb, pFar, pNear, 1.6f, Emission(Color.Lerp(railCol, Color.White, 0.45f), 0.72f * inten));
        }

        const int ringCount = 12;
        for (int r = 0; r < ringCount; r++)
        {
            float cyc = (time * 1.15f + r / (float)ringCount) % 1f;
            float z = 4.8f * MathF.Pow(0.46f / 4.8f, cyc);
            float ringFade = MathF.Sin(cyc * MathHelper.Pi) * inten;
            if (ringFade <= 0.02f)
                continue;

            Color ringCol = Color.Lerp(sapphire, emerald, (r % 2 == 0) ? 0.15f : 0.85f);
            float thick = Math.Clamp(1.7f / Math.Max(0.35f, z), 1.0f, 4.4f);

            Span<Vector2> pts = stackalloc Vector2[4];
            for (int c = 0; c < 4; c++)
                pts[c] = Project3DParallaxWorld(vanCenter + localCorners[c], z, vanCenter, playerOffsetNorm, 145f) - Main.screenPosition;

            for (int c = 0; c < 4; c++)
            {
                Vector2 p0 = pts[c];
                Vector2 p1 = pts[(c + 1) & 3];
                DrawCrispLine(sb, p0, p1, thick + 3.2f, Emission(ringCol, 0.18f * ringFade));
                DrawCrispLine(sb, p0, p1, thick, Emission(Color.Lerp(ringCol, Color.White, 0.35f), 0.68f * ringFade));
            }
        }
    }

    public static void Draw3DExtrudedTunnelObstacle(
        SpriteBatch sb,
        TunnelObstacleKind kind,
        Vector2 anchorWorld,
        Vector2 halfExtentsPx,
        float rotationRad,
        float depthZ,
        float spawnZ,
        byte colorMode, // 0 = Sapphire, 1 = Emerald, 2 = Imperial Gold (Parryable)
        Vector2 tunnelCenterWorld,
        Vector2 playerOffsetNorm,
        float parryFade01 = 1f)
    {
        if (Main.dedServ || depthZ <= 0.18f || parryFade01 <= 0.01f)
            return;

        float fadeIn = Math.Clamp((spawnZ - depthZ) / 0.55f, 0f, 1f);
        float fadeOut = depthZ < 0.90f ? Math.Clamp((depthZ - 0.22f) / 0.68f, 0f, 1f) : 1f;
        float alpha = fadeIn * fadeOut * parryFade01;
        if (alpha <= 0.01f)
            return;

        Color primary = colorMode switch
        {
            1 => new Color(30, 238, 142),
            2 => new Color(255, 212, 76),
            _ => new Color(36, 152, 255)
        };
        Color bright = colorMode switch
        {
            1 => new Color(204, 255, 228),
            2 => new Color(255, 250, 222),
            _ => new Color(202, 244, 255)
        };

        bool inImpact = depthZ >= 0.86f && depthZ <= 1.16f;
        float impactBoost = inImpact ? 1.0f : Math.Clamp(1f - MathF.Abs(depthZ - 1f) * 0.65f, 0.20f, 0.85f);
        float zFront = depthZ;
        float zBack  = depthZ + 0.28f;

        Vector2 Proj(Vector2 wPt, float z) =>
            Project3DParallaxWorld(wPt, z, tunnelCenterWorld, playerOffsetNorm, 145f) - Main.screenPosition;

        // 1. Чертёжный телеграф на плоскости боя Z = 1.0 (только когда объект приближается ближе Z < 2.2, чтобы не засорять плотный трафик!)
        if (depthZ > 1.06f && depthZ < 2.25f)
        {
            float teleProgress = 1f - Math.Clamp((depthZ - 1.0f) / 1.25f, 0f, 1f);
            float teleA = MathHelper.Lerp(0.08f, 0.46f, teleProgress * teleProgress) * alpha;
            Vector2 cPlane = anchorWorld - Main.screenPosition;

            if (kind == TunnelObstacleKind.GoldenParryRing)
            {
                DrawCrispRectOutline(sb, cPlane, new Vector2(halfExtentsPx.X), rotationRad, 1.8f, Emission(primary, teleA * 1.15f));
            }
            else if (kind == TunnelObstacleKind.TiltedMonolithSlab)
            {
                DrawCrispRectOutline(sb, cPlane, halfExtentsPx, rotationRad, 1.6f, Emission(primary, teleA));
            }
            else if (kind == TunnelObstacleKind.InvertedRectFrame)
            {
                // Телеграф безопасного внутреннего окна пролёта!
                DrawCrispRectOutline(sb, cPlane, halfExtentsPx * 0.62f, rotationRad, 1.5f, Emission(bright, teleA * 0.85f));
            }
            else if (kind == TunnelObstacleKind.RotatingCross)
            {
                Vector2 u = rotationRad.ToRotationVector2() * halfExtentsPx.X;
                Vector2 v = (rotationRad + MathHelper.PiOver2).ToRotationVector2() * halfExtentsPx.X;
                DrawCrispLine(sb, cPlane - u, cPlane + u, 1.5f, Emission(primary, teleA));
                DrawCrispLine(sb, cPlane - v, cPlane + v, 1.5f, Emission(primary, teleA));
            }
            else if (kind == TunnelObstacleKind.SpiralTurbine)
            {
                for (int a = 0; a < 3; a++)
                {
                    float ang = rotationRad + a * (MathHelper.TwoPi / 3f);
                    DrawCrispLine(sb, cPlane, cPlane + ang.ToRotationVector2() * halfExtentsPx.X, 1.5f, Emission(primary, teleA));
                }
            }
        }

        float frontThick = Math.Clamp((inImpact ? 4.4f : 2.6f) / Math.Max(0.32f, zFront), 1.6f, 9.0f);
        float backThick  = Math.Max(1.1f, frontThick * 0.52f);

        if (kind == TunnelObstacleKind.GoldenParryRing)
        {
            // Объёмный 3D ЗОЛОТОЙ КВАДРАТ ДЛЯ ПАРИРОВАНИЯ в окне пролёта!
            float halfSq = halfExtentsPx.X;
            Vector2 ax = rotationRad.ToRotationVector2() * halfSq;
            Vector2 ay = (rotationRad + MathHelper.PiOver2).ToRotationVector2() * halfSq;

            Span<Vector2> sqW = stackalloc Vector2[4];
            sqW[0] = anchorWorld - ax - ay;
            sqW[1] = anchorWorld + ax - ay;
            sqW[2] = anchorWorld + ax + ay;
            sqW[3] = anchorWorld - ax + ay;

            Span<Vector2> sqF = stackalloc Vector2[4];
            Span<Vector2> sqB = stackalloc Vector2[4];
            for (int i = 0; i < 4; i++)
            {
                sqF[i] = Proj(sqW[i], zFront);
                sqB[i] = Proj(sqW[i], zBack);
            }

            // Полупрозрачная золотая заливка квадрата (чётко видно: пробей Пробелом!)
            Color sqFill = primary * ((inImpact ? 0.40f : 0.24f) * alpha);
            Color sqEdge = bright * ((inImpact ? 0.52f : 0.32f) * alpha);
            _triBatch3D[0] = new BatchTri3D { P0 = sqF[0], P1 = sqF[1], P2 = sqF[2], DepthZ = zFront, C0 = sqEdge, C1 = sqFill, C2 = sqEdge };
            _triBatch3D[1] = new BatchTri3D { P0 = sqF[0], P1 = sqF[2], P2 = sqF[3], DepthZ = zFront, C0 = sqEdge, C1 = sqEdge, C2 = sqFill };
            sb.End();
            Flush3DGlassTriangles(Main.graphics.GraphicsDevice, 2, alreadySorted: true);
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None, Main.Rasterizer, null, ActiveStarVesselMatrix);

            for (int i = 0; i < 4; i++)
            {
                int next = (i + 1) & 3;
                DrawCrispLine(sb, sqB[i], sqB[next], backThick, Emission(primary, 0.48f * alpha));
                DrawCrispLine(sb, sqB[i], sqF[i], backThick * 1.15f, Emission(primary, 0.65f * alpha));
                DrawCrispLine(sb, sqF[i], sqF[next], frontThick + 5.0f, Emission(primary, 0.38f * impactBoost * alpha));
                DrawCrispLine(sb, sqF[i], sqF[next], frontThick, Emission(inImpact ? Color.White : bright, 0.98f * alpha));
            }
            // Внутренний золотой X-крест и сияющий центр (моментально считывается как парируемый квадрат!)
            DrawCrispLine(sb, sqF[0], sqF[2], Math.Max(1.4f, frontThick * 0.55f), Emission(bright, 0.62f * alpha));
            DrawCrispLine(sb, sqF[1], sqF[3], Math.Max(1.4f, frontThick * 0.55f), Emission(bright, 0.62f * alpha));
            return;
        }

        if (kind is TunnelObstacleKind.InvertedRectFrame or TunnelObstacleKind.TiltedMonolithSlab)
        {
            Vector2 ax = rotationRad.ToRotationVector2() * halfExtentsPx.X;
            Vector2 ay = (rotationRad + MathHelper.PiOver2).ToRotationVector2() * halfExtentsPx.Y;

            Span<Vector2> wCorners = stackalloc Vector2[4];
            wCorners[0] = anchorWorld - ax - ay;
            wCorners[1] = anchorWorld + ax - ay;
            wCorners[2] = anchorWorld + ax + ay;
            wCorners[3] = anchorWorld - ax + ay;

            Span<Vector2> fPts = stackalloc Vector2[4];
            Span<Vector2> bPts = stackalloc Vector2[4];
            for (int i = 0; i < 4; i++)
            {
                fPts[i] = Proj(wCorners[i], zFront);
                bPts[i] = Proj(wCorners[i], zBack);
            }

            if (kind == TunnelObstacleKind.TiltedMonolithSlab)
            {
                // Сплошная 3D-плита с полупрозрачной плазменной заливкой и боковой 3D-толщиной!
                Color fillDark = Color.Lerp(Color.Black, primary, 0.38f) * (0.72f * alpha);
                Color fillLit  = Color.Lerp(primary, bright, inImpact ? 0.58f : 0.28f) * (0.82f * alpha);
                _triBatch3D[0] = new BatchTri3D { P0 = fPts[0], P1 = fPts[1], P2 = fPts[2], DepthZ = zFront, C0 = fillLit, C1 = fillDark, C2 = fillLit };
                _triBatch3D[1] = new BatchTri3D { P0 = fPts[0], P1 = fPts[2], P2 = fPts[3], DepthZ = zFront, C0 = fillLit, C1 = fillLit, C2 = fillDark };
                sb.End();
                Flush3DGlassTriangles(Main.graphics.GraphicsDevice, 2, alreadySorted: true);
                sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None, Main.Rasterizer, null, ActiveStarVesselMatrix);
            }
            else
            {
                // Полая 3D-рамка для пролёта сквозь неё: заливаем полупрозрачной энергией 4 полосы САМОЙ РАМКИ (центр остаётся кристально пустым!)
                const float innerScale = 0.62f;
                Span<Vector2> inPts = stackalloc Vector2[4];
                for (int i = 0; i < 4; i++)
                    inPts[i] = Proj(anchorWorld + (wCorners[i] - anchorWorld) * innerScale, zFront);

                Color rimOuterC = primary * (0.42f * alpha);
                Color rimInnerC = Color.Lerp(primary, bright, inImpact ? 0.65f : 0.32f) * (0.64f * alpha);
                int tc = 0;
                for (int i = 0; i < 4; i++)
                {
                    int next = (i + 1) & 3;
                    _triBatch3D[tc++] = new BatchTri3D { P0 = fPts[i], P1 = fPts[next], P2 = inPts[next], DepthZ = zFront, C0 = rimOuterC, C1 = rimOuterC, C2 = rimInnerC };
                    _triBatch3D[tc++] = new BatchTri3D { P0 = fPts[i], P1 = inPts[next], P2 = inPts[i],   DepthZ = zFront, C0 = rimOuterC, C1 = rimInnerC, C2 = rimInnerC };
                }
                sb.End();
                Flush3DGlassTriangles(Main.graphics.GraphicsDevice, tc, alreadySorted: true);
                sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None, Main.Rasterizer, null, ActiveStarVesselMatrix);

                for (int i = 0; i < 4; i++)
                {
                    int next = (i + 1) & 3;
                    DrawCrispLine(sb, inPts[i], inPts[next], frontThick * 0.90f, Emission(inImpact ? Color.White : bright, 0.96f * alpha));
                }
            }

            for (int i = 0; i < 4; i++)
            {
                int next = (i + 1) & 3;
                DrawCrispLine(sb, bPts[i], bPts[next], backThick, Emission(primary, 0.42f * alpha));
                DrawCrispLine(sb, bPts[i], fPts[i], backThick * 1.15f, Emission(primary, 0.58f * alpha));
            }
            for (int i = 0; i < 4; i++)
            {
                int next = (i + 1) & 3;
                DrawCrispLine(sb, fPts[i], fPts[next], frontThick + 5.0f, Emission(primary, 0.30f * impactBoost * alpha));
                DrawCrispLine(sb, fPts[i], fPts[next], frontThick, Emission(inImpact ? Color.White : bright, 0.96f * alpha));
            }
            return;
        }

        if (kind == TunnelObstacleKind.RotatingCross)
        {
            Vector2 cF = Proj(anchorWorld, zFront);
            Vector2 cB = Proj(anchorWorld, zBack);
            for (int arm = 0; arm < 4; arm++)
            {
                float ang = rotationRad + arm * MathHelper.PiOver2;
                Vector2 tipW = anchorWorld + ang.ToRotationVector2() * halfExtentsPx.X;
                Vector2 tipF = Proj(tipW, zFront);
                Vector2 tipB = Proj(tipW, zBack);

                DrawCrispLine(sb, cB, tipB, backThick, Emission(primary, 0.40f * alpha));
                DrawCrispLine(sb, tipB, tipF, backThick * 1.1f, Emission(primary, 0.58f * alpha));
                DrawCrispLine(sb, cF, tipF, frontThick + 6.5f, Emission(primary, 0.34f * impactBoost * alpha));
                DrawCrispLine(sb, cF, tipF, frontThick * 1.25f, Emission(inImpact ? Color.White : bright, 0.98f * alpha));
            }
            return;
        }

        if (kind == TunnelObstacleKind.SpiralTurbine)
        {
            const int arms = 3;
            const int segs = 7;
            for (int arm = 0; arm < arms; arm++)
            {
                float baseAng = rotationRad + arm * (MathHelper.TwoPi / arms);
                Vector2 prevF = Proj(anchorWorld, zFront);
                Vector2 prevB = Proj(anchorWorld, zBack);

                for (int s = 1; s <= segs; s++)
                {
                    float frac = s / (float)segs;
                    float rad = frac * halfExtentsPx.X;
                    float twistAng = baseAng + frac * 1.18f;
                    Vector2 wPt = anchorWorld + twistAng.ToRotationVector2() * rad;
                    Vector2 curF = Proj(wPt, zFront);
                    Vector2 curB = Proj(wPt, zBack);

                    DrawCrispLine(sb, prevB, curB, backThick, Emission(primary, 0.38f * alpha));
                    if (s % 2 == 0 || s == segs)
                        DrawCrispLine(sb, curB, curF, backThick, Emission(primary, 0.52f * alpha));
                    DrawCrispLine(sb, prevF, curF, frontThick + 5.5f, Emission(primary, 0.32f * impactBoost * alpha));
                    DrawCrispLine(sb, prevF, curF, frontThick * 1.15f, Emission(inImpact ? Color.White : bright, 0.96f * alpha));

                    prevF = curF;
                    prevB = curB;
                }
            }
        }
    }

    // =========================================================================
    // 3. НАСТОЯЩИЕ 3D-ПАРАЛЛАКС КУБЫ (САПФИР, ИЗУМРУД, ЗОЛОТО + ГЛУБОКИЕ БЕЛЫЕ КУБЫ!)
    // =========================================================================

    public static void Draw3DParallaxCubeField(
        SpriteBatch sb,
        ReadOnlySpan<ParallaxCubeDrawItem> cubes,
        Vector2 vanishingCenterWorld,
        Vector2 playerOffsetNorm)
    {
        if (Main.dedServ || cubes.Length == 0)
            return;

        int nCubes = Math.Min(cubes.Length, _cubeSortIdx.Length);
        for (int i = 0; i < nCubes; i++)
            _cubeSortIdx[i] = i;

        // Быстрая сортировка кубов от дальних к ближним (в 1000x быстрее по-треугольной сортировки!)
        for (int i = 1; i < nCubes; i++)
        {
            int idx = _cubeSortIdx[i];
            float keyZ = cubes[idx].DepthZ;
            int j = i - 1;
            while (j >= 0 && cubes[_cubeSortIdx[j]].DepthZ < keyZ)
            {
                _cubeSortIdx[j + 1] = _cubeSortIdx[j];
                j--;
            }
            _cubeSortIdx[j + 1] = idx;
        }

        Vector3 lightKey = Vector3.Normalize(new Vector3(-0.45f, -0.62f, 0.65f));
        int triCount = 0;

        Span<Vector3> rotV = stackalloc Vector3[8];
        Span<Vector2> projV = stackalloc Vector2[8];

        // 1. Заполняем GPU-буфер граней уже в строгом порядке от дальних кубов к ближним
        for (int s = 0; s < nCubes; s++)
        {
            ref readonly ParallaxCubeDrawItem cube = ref cubes[_cubeSortIdx[s]];
            if (cube.Alpha <= 0.01f || cube.DepthZ <= 0.16f)
                continue;

            float safeZ = Math.Max(0.18f, cube.DepthZ);
            float invZ = 1f / safeZ;
            Vector2 centerScreen = Project3DParallaxWorld(cube.AnchorWorld, safeZ, vanishingCenterWorld, playerOffsetNorm, 145f) - Main.screenPosition;
            float scaledHalf = cube.HalfSizePx * invZ;

            Matrix rotM = Matrix.CreateFromYawPitchRoll(cube.Yaw, cube.Pitch, cube.Roll);
            for (int i = 0; i < 8; i++)
            {
                Vector3 rv = Vector3.Transform(UnitCubeVerts[i], rotM);
                rotV[i] = rv;
                float localPersp = 1f / (1f - rv.Z * 0.24f);
                projV[i] = centerScreen + new Vector2(rv.X, rv.Y) * (scaledHalf * localPersp);
            }

            Color darkC = cube.ColorMode switch
            {
                1 => new Color(4, 34, 20),
                2 => new Color(56, 34, 4),
                3 => new Color(36, 46, 66),
                4 => new Color(10, 74, 16),   // Хилящий парируемый лаймово-зелёный 3D-куб!
                _ => new Color(6, 18, 54)
            };
            Color midC = cube.ColorMode switch
            {
                1 => new Color(24, 234, 136),
                2 => new Color(255, 198, 56),
                3 => new Color(214, 228, 248),
                4 => new Color(76, 255, 96),
                _ => new Color(32, 146, 255)
            };
            Color hotC = cube.ColorMode switch
            {
                1 => new Color(204, 255, 228),
                2 => new Color(255, 250, 220),
                3 => Color.White,
                4 => new Color(236, 255, 228),
                _ => new Color(204, 244, 255)
            };

            float depthDim = MathHelper.Lerp(0.42f, 1.0f, Math.Clamp(invZ, 0.2f, 1.0f));
            // Сначала задние грани этого куба, потом передние -> 100% чистая стеклянная прозрачность!
            for (int pass = 0; pass < 2; pass++)
            {
                for (int q = 0; q < 6; q++)
                {
                    if (triCount + 2 > MaxBatch3DTris)
                        break;

                    var (ia, ib, ic, id) = UnitCubeQuads[q];
                    Vector3 va = rotV[ia], vb = rotV[ib], vc = rotV[ic], vd = rotV[id];
                    Vector3 n = Vector3.Normalize(Vector3.Cross(vb - va, vc - va));
                    bool frontFacing = n.Z > -0.10f;
                    if ((pass == 0 && frontFacing) || (pass == 1 && !frontFacing))
                        continue;

                    float ndl = Math.Clamp(Vector3.Dot(n, lightKey) * 0.5f + 0.5f, 0f, 1f);
                    float fresnel = MathF.Pow(1f - Math.Clamp(MathF.Abs(n.Z), 0f, 1f), 1.8f);

                    Color fBase = Color.Lerp(darkC, midC, (0.30f + 0.54f * ndl) * depthDim);
                    Color fEdge = Color.Lerp(fBase, hotC, Math.Clamp(fresnel * 0.65f + cube.GlowPulse01 * 0.42f, 0f, 1f));
                    float fAlpha = (frontFacing ? (cube.ColorMode == 3 ? 0.46f : 0.68f) : 0.20f) * cube.Alpha;

                    _triBatch3D[triCount++] = new BatchTri3D
                    {
                        P0 = projV[ia], P1 = projV[ib], P2 = projV[ic],
                        DepthZ = safeZ,
                        C0 = fEdge * fAlpha, C1 = fBase * fAlpha, C2 = fEdge * fAlpha
                    };
                    _triBatch3D[triCount++] = new BatchTri3D
                    {
                        P0 = projV[ia], P1 = projV[ic], P2 = projV[id],
                        DepthZ = safeZ,
                        C0 = fEdge * fAlpha, C1 = fEdge * fAlpha, C2 = fBase * fAlpha
                    };
                }
            }
        }

        if (triCount > 0)
        {
            sb.End();
            Flush3DGlassTriangles(Main.graphics.GraphicsDevice, triCount, alreadySorted: true);
            sb.Begin(
                SpriteSortMode.Deferred,
                BlendState.AlphaBlend,
                SamplerState.LinearClamp,
                DepthStencilState.None,
                Main.Rasterizer,
                null,
                ActiveStarVesselMatrix
            );
        }

        // 2. Светящиеся 3D-рёбра, ядро и ореол каждого куба
        Texture2D bloom = SoftBloomCircle;
        Texture2D diamond = SoftSharpDiamond;
        Vector2 dOrig = diamond.Size() * 0.5f;

        for (int s = 0; s < nCubes; s++)
        {
            ref readonly ParallaxCubeDrawItem cube = ref cubes[_cubeSortIdx[s]];
            if (cube.Alpha <= 0.01f || cube.DepthZ <= 0.16f)
                continue;

            float safeZ = Math.Max(0.18f, cube.DepthZ);
            float invZ = 1f / safeZ;
            Vector2 centerScreen = Project3DParallaxWorld(cube.AnchorWorld, safeZ, vanishingCenterWorld, playerOffsetNorm, 145f) - Main.screenPosition;
            float scaledHalf = cube.HalfSizePx * invZ;

            Matrix rotM = Matrix.CreateFromYawPitchRoll(cube.Yaw, cube.Pitch, cube.Roll);
            for (int i = 0; i < 8; i++)
            {
                Vector3 rv = Vector3.Transform(UnitCubeVerts[i], rotM);
                rotV[i] = rv;
                float localPersp = 1f / (1f - rv.Z * 0.24f);
                projV[i] = centerScreen + new Vector2(rv.X, rv.Y) * (scaledHalf * localPersp);
            }

            Color primary = cube.ColorMode switch
            {
                1 => new Color(32, 240, 146),
                2 => new Color(255, 214, 82),
                3 => new Color(216, 232, 255),
                4 => new Color(76, 255, 102),
                _ => new Color(42, 162, 255)
            };
            Color bright = cube.ColorMode switch
            {
                1 => new Color(214, 255, 232),
                2 => new Color(255, 252, 224),
                3 => Color.White,
                4 => new Color(236, 255, 228),
                _ => new Color(214, 248, 255)
            };

            bool inPlane = safeZ >= 0.84f && safeZ <= 1.20f;
            float edgeThick = Math.Clamp((inPlane ? 2.4f : 1.4f) * invZ, 0.9f, 5.2f);

            sb.Draw(bloom, centerScreen, null, Emission(primary, (0.24f + 0.28f * cube.GlowPulse01) * cube.Alpha),
                0f, bloom.Size() * 0.5f, (scaledHalf * 2.5f) / bloom.Width, SpriteEffects.None, 0f);
            if (cube.ColorMode != 3 || scaledHalf > 10f)
            {
                sb.Draw(diamond, centerScreen, null, Emission(bright, (0.58f + 0.30f * cube.GlowPulse01) * cube.Alpha),
                    cube.Yaw, dOrig, new Vector2((scaledHalf * 0.68f) / diamond.Width, (scaledHalf * 0.68f) / diamond.Height), SpriteEffects.None, 0f);
            }

            for (int e = 0; e < 12; e++)
            {
                var (ia, ib) = UnitCubeEdges[e];
                float avgZ = (rotV[ia].Z + rotV[ib].Z) * 0.5f;
                bool isFront = avgZ >= 0f;
                Color eCol = isFront ? Color.Lerp(primary, bright, inPlane ? 0.72f : 0.45f) : primary;
                float eAlpha = (isFront ? 0.92f : 0.34f) * cube.Alpha;
                DrawCrispLine(sb, projV[ia], projV[ib], isFront ? edgeThick : edgeThick * 0.72f, Emission(eCol, eAlpha));
            }
        }
    }

    // =========================================================================
    // 4. ГЛУБОКИЙ Z-СИЛУЭТ ИГЛЫ (АТАКА 2)
    // =========================================================================

    public static void Draw3DDepthSilhouetteNeedle(
        SpriteBatch sb,
        Vector2 projectedWorld,
        float rotation,
        float lengthPx,
        float widthPx,
        byte colorMode, // 0 = Sapphire, 1 = Emerald, 2 = Imperial Gold
        float silhouetteBlend01,
        float alpha)
    {
        if (Main.dedServ || alpha <= 0.01f)
            return;

        Vector2 pos = projectedWorld - Main.screenPosition;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D bloom = SoftBloomCircle;
        Vector2 dOrig = diamond.Size() * 0.5f;

        Color rimCol = colorMode switch
        {
            1 => new Color(36, 245, 152),
            2 => new Color(255, 214, 84),
            3 => new Color(84, 255, 104),
            _ => new Color(46, 168, 255)
        };
        Color silhouetteBody = colorMode switch
        {
            1 => new Color(4, 24, 16),
            2 => new Color(34, 22, 4),
            3 => new Color(8, 52, 14),
            _ => new Color(5, 14, 38)
        };

        float sil = Math.Clamp(silhouetteBlend01, 0f, 1f);
        sb.Draw(bloom, pos, null, Emission(rimCol, (0.14f + 0.18f * (1f - sil)) * alpha),
            rotation, bloom.Size() * 0.5f, new Vector2((lengthPx * 1.45f) / bloom.Width, (widthPx * 2.4f) / bloom.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, pos, null, Emission(rimCol, (0.46f + 0.34f * (1f - sil)) * alpha),
            rotation, dOrig, new Vector2((lengthPx * 1.12f) / diamond.Width, (widthPx * 1.18f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, pos, null, Surface(silhouetteBody, (0.94f * sil + 0.15f) * alpha),
            rotation, dOrig, new Vector2((lengthPx * 0.92f) / diamond.Width, (widthPx * 0.78f) / diamond.Height), SpriteEffects.None, 0f);
    }

    // =========================================================================
    // 5. ЧИСТЫЙ БРИТВЕННЫЙ 3D ПОСТОЯННЫЙ ЛАЗЕР БЕЗ ШТОРНЫХ АРТЕФАКТОВ (АТАКА 3)
    // =========================================================================

    public static void Draw3DPersistentParallaxLaser(
        SpriteBatch sb,
        Vector2 startWorld,
        Vector2 endWorld,
        float telegraph01,
        float fireAlpha01,
        float halfWidthPx,
        bool isEmeraldVariant,
        Vector2 vanishingCenterWorld,
        Vector2 playerOffsetNorm,
        float seed)
    {
        if (Main.dedServ)
            return;

        Color outer = isEmeraldVariant ? new Color(18, 224, 130) : new Color(28, 142, 255);
        Color mid   = isEmeraldVariant ? new Color(124, 255, 198) : new Color(128, 214, 255);
        Color rail  = isEmeraldVariant ? new Color(198, 255, 232) : new Color(202, 242, 255);

        Vector2 aFront = startWorld - Main.screenPosition;
        Vector2 bFront = endWorld - Main.screenPosition;
        Vector2 delta = bFront - aFront;
        float len = delta.Length();
        if (len <= 2f)
            return;

        float rot = delta.ToRotation();
        Vector2 dir = delta / len;
        Vector2 perp = new(-dir.Y, dir.X);

        // Чистый 3D-параллакс дубликат луча на глубине Z = 1.46 (параллельный сдвиг без угловатой трапеции!)
        Vector2 parallaxOffset = -playerOffsetNorm * 34f;
        Vector2 aDeep = aFront + parallaxOffset;
        Vector2 bDeep = bFront + parallaxOffset;

        if (fireAlpha01 > 0.01f)
        {
            float f = Math.Clamp(fireAlpha01, 0f, 1f);
            float w = halfWidthPx * 2f;
            float time = Main.GlobalTimeWrappedHourly;
            float pulse = 0.92f + 0.08f * MathF.Sin(time * 20f + seed * 3.1f);

            // 1. Деликатный 3D-глубинный эхо-луч позади (чистый параллакс даже при 120+ лучах!)
            DrawCrispLine(sb, aDeep, bDeep, Math.Max(1.3f, w * 0.36f), Emission(outer, 0.15f * f));

            // 2. Ультра-чистая оптическая корона (не сливается в пересвет при 120+ одновременных лучах!)
            Texture2D ribbon = SoftBeamRibbon;
            Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);
            sb.Draw(ribbon, aFront, null, Emission(outer, 0.14f * f),
                rot, ribOrig, new Vector2(len / ribbon.Width, (w * 1.80f * pulse) / ribbon.Height), SpriteEffects.None, 0f);

            // 3. Чёткий неоновый стержень + парные тонкие рельсы + бритвенно-белая сердцевина
            float railOff = halfWidthPx * 1.08f;
            DrawCrispLine(sb, aFront + perp * railOff, bFront + perp * railOff, 1.1f, Emission(rail, 0.42f * f));
            DrawCrispLine(sb, aFront - perp * railOff, bFront - perp * railOff, 1.1f, Emission(rail, 0.42f * f));
            DrawCrispLine(sb, aFront, bFront, w * 0.78f, Surface(mid, 0.92f * f));
            DrawCrispLine(sb, aFront, bFront, w * 0.36f, Emission(Color.White, 0.98f * f));

            // 4. Редкий бегущий световой импульс вдоль луча
            Texture2D diamond = SoftSharpDiamond;
            float cyc = (time * 1.45f + seed * 0.29f) % 1f;
            Vector2 sp = Vector2.Lerp(aFront, bFront, cyc);
            float spFade = MathF.Sin(cyc * MathHelper.Pi) * f;
            sb.Draw(diamond, sp, null, Emission(Color.White, 0.72f * spFade),
                rot, diamond.Size() * 0.5f, new Vector2(26f / diamond.Width, (w * 0.55f) / diamond.Height), SpriteEffects.None, 0f);
            return;
        }

        if (telegraph01 > 0.01f)
        {
            float t = Math.Clamp(telegraph01, 0f, 1f);
            float snap = t * t;
            Color teleCol = Color.Lerp(outer, Color.White, snap);

            // Чёткий 3D-телеграф, сходящийся из глубинной линии к боевой
            Vector2 aApproach = Vector2.Lerp(aDeep, aFront, snap);
            Vector2 bApproach = Vector2.Lerp(bDeep, bFront, snap);
            DrawCrispLine(sb, aApproach, bApproach, MathHelper.Lerp(1.2f, 2.8f, snap), Emission(outer, 0.42f * t));
            DrawCrispLine(sb, aFront, bFront, MathHelper.Lerp(1.5f, 3.8f, snap), Emission(teleCol, MathHelper.Lerp(0.32f, 0.96f, t)));

            float railSpread = MathHelper.Lerp(halfWidthPx * 2.2f, halfWidthPx * 0.92f, t);
            DrawCrispLine(sb, aFront + perp * railSpread, bFront + perp * railSpread, 1.1f, Emission(mid, 0.46f * t));
            DrawCrispLine(sb, aFront - perp * railSpread, bFront - perp * railSpread, 1.1f, Emission(mid, 0.46f * t));
        }
    }

    // =========================================================================
    // 6. ЯРКИЙ БЛИК ОСТРИЯ ИГЛЫ, ВЫРОВНЯВШЕЙСЯ В ЭКРАН (АТАКА 2)
    // =========================================================================

    public static void Draw3DHeadOnNeedleTipFlare(SpriteBatch sb, Vector2 tipWorld, float intensity01, byte colorMode, float scale)
    {
        float inten = Math.Clamp(intensity01, 0f, 1f);
        if (Main.dedServ || inten <= 0.02f)
            return;

        Vector2 pos = tipWorld - Main.screenPosition;
        Color tint = colorMode switch
        {
            1 => new Color(72, 255, 174),
            2 => new Color(255, 224, 108),
            3 => new Color(92, 255, 114),
            _ => new Color(78, 198, 255)
        };

        Texture2D bloom = SoftBloomCircle;
        Texture2D ray = PointedStarRay;
        float rSz = Math.Clamp(22f * scale, 10f, 52f);

        sb.Draw(bloom, pos, null, Emission(tint, 0.55f * inten), 0f, bloom.Size() * 0.5f, rSz / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(ray, pos, null, Emission(Color.White, 0.85f * inten), 0f, ray.Size() * 0.5f, new Vector2((rSz * 1.45f) / ray.Width, (3.2f * scale) / ray.Height), SpriteEffects.None, 0f);
        sb.Draw(ray, pos, null, Emission(tint, 0.78f * inten), MathHelper.PiOver2, ray.Size() * 0.5f, new Vector2((rSz * 1.15f) / ray.Width, (2.8f * scale) / ray.Height), SpriteEffects.None, 0f);
    }

    // =========================================================================
    // 7. ХИЛЯЩИЙ ПРОЖЕКТАЙЛ ДЛЯ ПАРИРОВАНИЯ (+8% HP!)
    // =========================================================================

    public static void DrawAxiomHealOrb(SpriteBatch sb, Vector2 worldCenter, float radiusPx, float alpha, bool isPhase2)
    {
        if (Main.dedServ || alpha <= 0.01f)
            return;

        Vector2 pos = worldCenter - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;
        float pulse = 0.92f + 0.08f * MathF.Sin(time * 9.0f);

        // В Фазе 1 — сочный лаймово-изумрудный + золотое кольцо парирования;
        // В Фазе 2 — контрастный неоново-розовый/лаймово-золотой + огромный чёткий символ «+»!
        Color lifeMain = isPhase2 ? new Color(255, 122, 214) : new Color(64, 255, 148);
        Color lifeCore = new(244, 255, 246);
        Color parryGold = new(255, 220, 96);

        Texture2D bloom = SoftBloomCircle;
        Texture2D ring = SoftShockwaveRing;
        Texture2D diamond = SoftSharpDiamond;
        Vector2 dOrig = diamond.Size() * 0.5f;

        // 1. Внешнее свечение жизни + вращающееся золотое кольцо парирования (сигнал: ЖМИ ПРОБЕЛ!)
        sb.Draw(bloom, pos, null, Emission(lifeMain, 0.48f * alpha), 0f, bloom.Size() * 0.5f, (radiusPx * 3.6f * pulse) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(ring, pos, null, Emission(parryGold, 0.72f * alpha), time * 3.2f, ring.Size() * 0.5f, (radiusPx * 2.55f * pulse) / ring.Width, SpriteEffects.None, 0f);
        DrawCrispCircleOutline(sb, pos, radiusPx * 1.32f * pulse, 28, 2.2f, Emission(parryGold, 0.95f * alpha));
        DrawCrispRectOutline(sb, pos, new Vector2(radiusPx * 1.05f), time * -2.2f + MathHelper.PiOver4, 1.8f, Emission(lifeMain, 0.90f * alpha));

        // 2. Тёмная подложка внутри, чтобы символ «+» читался мгновенно на любом фоне
        sb.Draw(bloom, pos, null, Surface(new Color(8, 24, 16), 0.92f * alpha), 0f, bloom.Size() * 0.5f, (radiusPx * 1.75f) / bloom.Width, SpriteEffects.None, 0f);

        // 3. Яркий чёткий медицинский крест «+» в самом центре!
        float crossHalf = radiusPx * 0.64f;
        float crossThick = Math.Max(3.6f, radiusPx * 0.28f);
        DrawCrispLine(sb, pos - new Vector2(crossHalf, 0f), pos + new Vector2(crossHalf, 0f), crossThick + 3.0f, Emission(lifeMain, 0.75f * alpha));
        DrawCrispLine(sb, pos - new Vector2(0f, crossHalf), pos + new Vector2(0f, crossHalf), crossThick + 3.0f, Emission(lifeMain, 0.75f * alpha));
        DrawCrispLine(sb, pos - new Vector2(crossHalf, 0f), pos + new Vector2(crossHalf, 0f), crossThick, Emission(lifeCore, 0.98f * alpha));
        DrawCrispLine(sb, pos - new Vector2(0f, crossHalf), pos + new Vector2(0f, crossHalf), crossThick, Emission(lifeCore, 0.98f * alpha));

        // 4. 3 орбитальных огонька-искры вокруг шара
        for (int i = 0; i < 3; i++)
        {
            float ang = time * 3.8f + i * (MathHelper.TwoPi / 3f);
            Vector2 sp = pos + ang.ToRotationVector2() * (radiusPx * 1.62f);
            sb.Draw(diamond, sp, null, Emission(i == 0 ? parryGold : lifeCore, 0.92f * alpha),
                ang + MathHelper.PiOver2, dOrig, new Vector2(11f / diamond.Width, 4.2f / diamond.Height), SpriteEffects.None, 0f);
        }
    }

    // =========================================================================
    // 8. ВЫСОКОКОНТРАСТНЫЕ BULLET-HELL ПРИМИТИВЫ ФАЗЫ 2 (СФЕРЫ, 3D-БОКЕ, TWIN-BAR ||, ТРЕЗУБЦЫ)
    // =========================================================================

    /// <summary>
    /// Сочная высококонтрастная bullet-hell сфера (как в эталонных аркадных клипах):
    /// плотное ослепительно-белое ядро + яркий насыщенный неоновый обод (Сапфир / Изумруд / Золото / Хил) + ореол.
    /// </summary>
    public static void DrawPhase2BulletOrb(
        SpriteBatch sb,
        Vector2 worldCenter,
        float radiusPx,
        byte colorMode,
        float alpha = 1f)
    {
        if (Main.dedServ || alpha <= 0.01f || radiusPx <= 1f)
            return;

        Vector2 pos = worldCenter - Main.screenPosition;
        Color outer = colorMode switch
        {
            1 => new Color(26, 245, 148),
            2 => new Color(255, 212, 70),
            3 => new Color(76, 255, 104),
            _ => new Color(38, 162, 255)
        };
        Color mid = colorMode switch
        {
            1 => new Color(178, 255, 222),
            2 => new Color(255, 244, 178),
            3 => new Color(204, 255, 206),
            _ => new Color(176, 238, 255)
        };

        Texture2D bloom = SoftBloomCircle;
        Vector2 bOrig = bloom.Size() * 0.5f;

        // 1. Внешний светящийся ореол
        sb.Draw(bloom, pos, null, Emission(outer, 0.46f * alpha), 0f, bOrig, (radiusPx * 3.85f) / bloom.Width, SpriteEffects.None, 0f);
        // 2. Плотный цветной диск тела сферы (без пустой чёрной дырки внутри!)
        sb.Draw(bloom, pos, null, Surface(outer, 0.96f * alpha), 0f, bOrig, (radiusPx * 2.38f) / bloom.Width, SpriteEffects.None, 0f);
        // 3. Толстый чёткий неоновый ободок
        DrawCrispCircleOutline(sb, pos, radiusPx * 0.94f, 20, Math.Max(2.2f, radiusPx * 0.25f), Emission(outer, 0.98f * alpha));
        // 4. Яркое внутреннее сияние + плотное чисто-белое ядро (65% диаметра шара)
        sb.Draw(bloom, pos, null, Emission(mid, 0.94f * alpha), 0f, bOrig, (radiusPx * 1.72f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, pos, null, Surface(Color.White, 0.98f * alpha), 0f, bOrig, (radiusPx * 1.24f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, pos, null, Emission(Color.White, 1.0f * alpha), 0f, bOrig, (radiusPx * 1.12f) / bloom.Width, SpriteEffects.None, 0f);
    }

    /// <summary>
    /// Крупный полупрозрачный 3D bokeh-шар переднего плана (эффект глубины резкости и пролёта у камеры, клип 1: 0:06–0:08).
    /// </summary>
    public static void DrawPhase2BokehOrb3D(
        SpriteBatch sb,
        Vector2 worldCenter,
        float radiusPx,
        byte colorMode,
        float alpha = 1f)
    {
        if (Main.dedServ || alpha <= 0.01f || radiusPx <= 4f)
            return;

        Vector2 pos = worldCenter - Main.screenPosition;
        Color rim = colorMode == 1 ? new Color(42, 245, 162) : new Color(56, 178, 255);
        Color tint = colorMode == 1 ? new Color(12, 46, 32) : new Color(14, 34, 62);

        Texture2D bloom = SoftBloomCircle;
        Texture2D ring = SoftShockwaveRing;
        Vector2 bOrig = bloom.Size() * 0.5f;

        // Сочное 3D-боке глубины резкости: полупрозрачный диск + мягкий светящийся обод (кадры 0:06.0 / 0:08.0 / 0:09.75!)
        sb.Draw(bloom, pos, null, Emission(rim, 0.26f * alpha), 0f, bOrig, (radiusPx * 3.2f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, pos, null, Surface(tint, 0.50f * alpha), 0f, bOrig, (radiusPx * 2.05f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(ring, pos, null, Emission(rim, 0.62f * alpha), 0f, ring.Size() * 0.5f, (radiusPx * 2.28f) / ring.Width, SpriteEffects.None, 0f);
        DrawCrispCircleOutline(sb, pos, radiusPx * 0.95f, 28, Math.Clamp(radiusPx * 0.11f, 2.4f, 6.2f), Emission(rim, 0.68f * alpha));
    }
}

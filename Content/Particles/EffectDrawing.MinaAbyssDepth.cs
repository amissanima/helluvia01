#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public readonly record struct AbyssDepthLaserSnapshot(
        Vector2 TargetWorld,
        bool IsHorizontal,
        float DepthZ,
        float SpawnDepthZ,
        float PlaneFlash01,
        float Seed,
        byte ColorKind // 0 = Crimson, 1 = Azure, 2 = Ruby-Gold
    );

    private readonly struct Phase2StarNode
    {
        public readonly Vector2 NormPos;
        public readonly float Phase;
        public readonly float TwinkleSpeed;
        public readonly float SizeScale;
        public readonly byte ColorKind; // 0 = Red, 1 = White, 2 = Azure
        public readonly int ParentIdx;

        public Phase2StarNode(Vector2 normPos, float phase, float twinkleSpeed, float sizeScale, byte colorKind, int parentIdx)
        {
            NormPos = normPos;
            Phase = phase;
            TwinkleSpeed = twinkleSpeed;
            SizeScale = sizeScale;
            ColorKind = colorKind;
            ParentIdx = parentIdx;
        }
    }

    private readonly struct Phase2GlyphNode
    {
        public readonly Vector2 NormPos;
        public readonly float Phase;
        public readonly float Scale;
        public readonly byte BaseGlyph;
        public readonly byte ColorKind;

        public Phase2GlyphNode(Vector2 normPos, float phase, float scale, byte baseGlyph, byte colorKind)
        {
            NormPos = normPos;
            Phase = phase;
            Scale = scale;
            BaseGlyph = baseGlyph;
            ColorKind = colorKind;
        }
    }

    private const int Phase2ConstellationLayerCount = 8;
    private const int Phase2StarsPerLayer = 44;
    private const int Phase2GlyphLayerCount = 4;
    private const int Phase2GlyphsPerLayer = 28;

    // Непрерывный Z-диапазон 2-й фазы:
    // z = 1.0 -> плоскость игрока (точное совпадение мировых координат и хитбокса!)
    // z > 1.0 -> глубь бездны позади игрока (8 слоёв созвездий, 4 слоя глифов, подлетающие лазеры)
    // z < 1.0 -> ближний план, пролетающий прямо в лицо камере!
    internal const float Phase2AbyssZMin = 0.28f;
    internal const float Phase2AbyssZMax = 3.88f;
    internal const float Phase2AbyssZSpan = Phase2AbyssZMax - Phase2AbyssZMin; // 3.60

    private static Phase2StarNode[,]? _p2Stars;
    private static Phase2GlyphNode[,]? _p2Glyphs;

    private static void EnsurePhase2AbyssField()
    {
        if (_p2Stars != null && _p2Glyphs != null)
            return;

        var stars = new Phase2StarNode[Phase2ConstellationLayerCount, Phase2StarsPerLayer];
        var tempPos = new Vector2[Phase2StarsPerLayer];

        for (int layer = 0; layer < Phase2ConstellationLayerCount; layer++)
        {
            for (int i = 0; i < Phase2StarsPerLayer; i++)
            {
                float s = layer * 137.3f + i * 29.1f + 3.7f;
                tempPos[i] = new Vector2(Hash01(s + 1.1f), Hash01(s + 4.9f));
            }

            for (int i = 0; i < Phase2StarsPerLayer; i++)
            {
                int best = -1;
                float bestDistSq = 0.20f * 0.20f;
                for (int j = 0; j < i; j++)
                {
                    Vector2 d = tempPos[j] - tempPos[i];
                    float ds = d.LengthSquared();
                    if (ds > 0.032f * 0.032f && ds < bestDistSq)
                    {
                        bestDistSq = ds;
                        best = j;
                    }
                }

                float s = layer * 137.3f + i * 29.1f + 3.7f;
                float phase = Hash01(s + 9.3f) * MathHelper.TwoPi;
                float speed = 1.4f + Hash01(s + 13.7f) * 2.6f;
                float scale = 0.72f + Hash01(s + 17.5f) * 0.72f;

                byte colKind = ((layer * 2 + i) % 3) switch
                {
                    0 => (byte)0, // Crimson Red
                    1 => (byte)1, // Starlight White
                    _ => (byte)2  // Electric Azure
                };

                stars[layer, i] = new Phase2StarNode(tempPos[i], phase, speed, scale, colKind, best);
            }
        }

        var glyphs = new Phase2GlyphNode[Phase2GlyphLayerCount, Phase2GlyphsPerLayer];
        int glyphLibCount = AbyssGlyphs.Length;
        for (int layer = 0; layer < Phase2GlyphLayerCount; layer++)
        {
            for (int i = 0; i < Phase2GlyphsPerLayer; i++)
            {
                float s = layer * 211.7f + i * 43.3f + 7.1f;
                Vector2 pos = new(Hash01(s + 2.3f), Hash01(s + 8.7f));
                float phase = Hash01(s + 14.1f) * MathHelper.TwoPi;
                float scale = 0.85f + Hash01(s + 19.9f) * 0.75f;
                byte baseGlyph = (byte)((layer * 3 + i) % glyphLibCount);
                byte colKind = ((layer + i) % 3) switch
                {
                    0 => (byte)0,
                    1 => (byte)2,
                    _ => (byte)1
                };
                glyphs[layer, i] = new Phase2GlyphNode(pos, phase, scale, baseGlyph, colKind);
            }
        }

        _p2Stars = stars;
        _p2Glyphs = glyphs;
    }

    private static Color GetPhase2PaletteColor(byte colorKind, float depthNorm01) => colorKind switch
    {
        0 => Color.Lerp(new Color(168, 14, 46), new Color(255, 32, 72), depthNorm01),
        2 => Color.Lerp(new Color(38, 128, 224), new Color(102, 226, 255), depthNorm01),
        _ => Color.Lerp(new Color(186, 198, 224), new Color(252, 252, 255), depthNorm01)
    };

    private static float WrapPhase2Depth(float z)
    {
        float shifted = (z - Phase2AbyssZMin) % Phase2AbyssZSpan;
        if (shifted < 0f) shifted += Phase2AbyssZSpan;
        return Phase2AbyssZMin + shifted;
    }

    private static float DepthVisibilityEnvelope(float z)
    {
        float farFade = MathHelper.SmoothStep(0f, 1f, Math.Clamp((Phase2AbyssZMax - z) / 0.72f, 0f, 1f));
        float nearFade = MathHelper.SmoothStep(0f, 1f, Math.Clamp((z - Phase2AbyssZMin) / 0.36f, 0f, 1f));
        return farFade * nearFade;
    }

    private readonly struct DepthRenderItem
    {
        public readonly float Z;
        public readonly byte Kind; // 0 = ConstellationLayer, 1 = GlyphLayer, 2 = ZLaser
        public readonly int Index;

        public DepthRenderItem(float z, byte kind, int index)
        {
            Z = z;
            Kind = kind;
            Index = index;
        }
    }

    public static void DrawPhase2AbyssBackground(
        SpriteBatch sb,
        float opacity,
        float fallOffsetZ,
        float fallSpeed01,
        ReadOnlySpan<AbyssDepthLaserSnapshot> lasers,
        int viewportWidth,
        int viewportHeight)
    {
        if (Main.dedServ || opacity <= 0.01f || viewportWidth <= 0 || viewportHeight <= 0)
            return;

        EnsurePhase2AbyssField();
        float op = Math.Clamp(opacity, 0f, 1f);
        float fallBoost = Math.Clamp(fallSpeed01, 0f, 1.5f);
        float time = Main.GlobalTimeWrappedHourly;

        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Texture2D bloom = SoftBloomCircle;

        sb.Draw(pixel, new Rectangle(0, 0, viewportWidth, viewportHeight), Color.Black * op);

        Vector2 vpSize = new(viewportWidth, viewportHeight);
        Vector2 vpCenter = vpSize * 0.5f;

        if (fallBoost > 0.02f)
        {
            float maxDim = Math.Max(viewportWidth, viewportHeight);
            float pulse = 0.85f + 0.15f * MathF.Sin(time * 6.5f);
            sb.Draw(bloom, vpCenter, null, Emission(new Color(48, 12, 54), 0.24f * Math.Min(1f, fallBoost) * pulse * op),
                0f, bloom.Size() * 0.5f, (maxDim * 0.68f) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(bloom, vpCenter, null, Emission(new Color(20, 74, 140), 0.18f * Math.Min(1f, fallBoost) * pulse * op),
                0f, bloom.Size() * 0.5f, (maxDim * 0.38f) / bloom.Width, SpriteEffects.None, 0f);
        }

        const int maxLaserItems = 64;
        Span<DepthRenderItem> items = stackalloc DepthRenderItem[Phase2ConstellationLayerCount + Phase2GlyphLayerCount + maxLaserItems];
        int count = 0;

        for (int l = 0; l < Phase2ConstellationLayerCount; l++)
        {
            float baseZ = Phase2AbyssZMin + 0.62f + l * (Phase2AbyssZSpan / Phase2ConstellationLayerCount);
            float z = WrapPhase2Depth(baseZ - fallOffsetZ);
            if (z > 1.05f)
                items[count++] = new DepthRenderItem(z, 0, l);
        }

        for (int g = 0; g < Phase2GlyphLayerCount; g++)
        {
            float baseZ = Phase2AbyssZMin + 0.84f + g * (Phase2AbyssZSpan / Phase2GlyphLayerCount);
            float z = WrapPhase2Depth(baseZ - fallOffsetZ);
            if (z > 1.05f)
                items[count++] = new DepthRenderItem(z, 1, g);
        }

        int laserCap = Math.Min(lasers.Length, maxLaserItems);
        for (int i = 0; i < laserCap; i++)
        {
            if (lasers[i].DepthZ > 1.05f)
                items[count++] = new DepthRenderItem(lasers[i].DepthZ, 2, i);
        }

        SortDepthItemsBackToFront(items[..count]);

        Vector2 screenSize = new(Main.screenWidth, Main.screenHeight);
        Vector2 pad = (vpSize - screenSize) * 0.5f;
        Matrix view = Main.GameViewMatrix.TransformationMatrix;

        for (int i = 0; i < count; i++)
        {
            ref readonly DepthRenderItem it = ref items[i];
            if (it.Kind == 0)
                DrawPhase2ConstellationLayer(sb, it.Index, it.Z, vpCenter, vpSize, op, fallBoost, time);
            else if (it.Kind == 1)
                DrawPhase2GlyphLayer(sb, it.Index, it.Z, vpCenter, vpSize, op, fallBoost, time);
            else
                DrawPhase2DepthLaser(sb, in lasers[it.Index], vpCenter, vpSize, view, pad, op, time);
        }
    }

    public static void DrawPhase2AbyssForeground(
        SpriteBatch sb,
        float opacity,
        float fallOffsetZ,
        float fallSpeed01,
        ReadOnlySpan<AbyssDepthLaserSnapshot> lasers,
        int canvasWidth,
        int canvasHeight)
    {
        if (Main.dedServ || opacity <= 0.01f || canvasWidth <= 0 || canvasHeight <= 0)
            return;

        EnsurePhase2AbyssField();
        float op = Math.Clamp(opacity, 0f, 1f);
        float fallBoost = Math.Clamp(fallSpeed01, 0f, 1.5f);
        float time = Main.GlobalTimeWrappedHourly;

        const int maxLaserItems = 64;
        Span<DepthRenderItem> items = stackalloc DepthRenderItem[Phase2ConstellationLayerCount + Phase2GlyphLayerCount + maxLaserItems];
        int count = 0;

        if (fallBoost > 0.02f)
        {
            for (int l = 0; l < Phase2ConstellationLayerCount; l++)
            {
                float baseZ = Phase2AbyssZMin + 0.62f + l * (Phase2AbyssZSpan / Phase2ConstellationLayerCount);
                float z = WrapPhase2Depth(baseZ - fallOffsetZ);
                if (z <= 1.05f)
                    items[count++] = new DepthRenderItem(z, 0, l);
            }

            for (int g = 0; g < Phase2GlyphLayerCount; g++)
            {
                float baseZ = Phase2AbyssZMin + 0.84f + g * (Phase2AbyssZSpan / Phase2GlyphLayerCount);
                float z = WrapPhase2Depth(baseZ - fallOffsetZ);
                if (z <= 1.05f)
                    items[count++] = new DepthRenderItem(z, 1, g);
            }
        }

        int laserCap = Math.Min(lasers.Length, maxLaserItems);
        for (int i = 0; i < laserCap; i++)
        {
            if (lasers[i].DepthZ <= 1.05f)
                items[count++] = new DepthRenderItem(lasers[i].DepthZ, 2, i);
        }

        if (count == 0)
            return;

        SortDepthItemsBackToFront(items[..count]);

        Vector2 canvasSize = new(canvasWidth, canvasHeight);
        Vector2 canvasCenter = canvasSize * 0.5f;
        Vector2 screenSize = new(Main.screenWidth, Main.screenHeight);
        Vector2 pad = (canvasSize - screenSize) * 0.5f;
        Matrix view = Main.GameViewMatrix.TransformationMatrix;

        for (int i = 0; i < count; i++)
        {
            ref readonly DepthRenderItem it = ref items[i];
            if (it.Kind == 0)
                DrawPhase2ConstellationLayer(sb, it.Index, it.Z, canvasCenter, canvasSize, op * Math.Min(1f, fallBoost * 1.4f), fallBoost, time);
            else if (it.Kind == 1)
                DrawPhase2GlyphLayer(sb, it.Index, it.Z, canvasCenter, canvasSize, op * Math.Min(1f, fallBoost * 1.35f), fallBoost, time);
            else
                DrawPhase2DepthLaser(sb, in lasers[it.Index], canvasCenter, canvasSize, view, pad, op, time);
        }

        // Искры пересечения (Cross-Flare) в местах визуального перекрестия вертикальных и горизонтальных лучей у плоскости игрока!
        DrawPhase2LaserIntersections(sb, lasers[..laserCap], canvasCenter, canvasSize, view, pad, op, time);
    }

    private static void SortDepthItemsBackToFront(Span<DepthRenderItem> items)
    {
        for (int i = 1; i < items.Length; i++)
        {
            DepthRenderItem key = items[i];
            int j = i - 1;
            while (j >= 0 && items[j].Z < key.Z)
            {
                items[j + 1] = items[j];
                j--;
            }
            items[j + 1] = key;
        }
    }

    /// <summary>
    /// Честная 3D-перспективная проекция узла космоса:
    /// параллакс камеры НЕ умножается на 1/z до зацикливания, поэтому при падении (уменьшении z)
    /// все звёзды, созвездия и глифы летят СТРОГО РАДИАЛЬНО ИЗ ЦЕНТРА В ЭКРАН без бокового сноса,
    /// а при движении игрока всё равно дают идеальный многослойный параллакс (Δcam / z)!
    /// </summary>
    private static Vector2 ProjectFieldNode(Vector2 normPos, float z, Vector2 vpCenter, Vector2 vpSize, Vector2 camCenter, float time, float phase)
    {
        const float baseCamScale = 0.62f; // Константа, НЕ зависит от z!
        float driftX = MathF.Sin(time * 0.22f + phase) * 0.008f;
        float driftY = MathF.Cos(time * 0.18f + phase) * 0.006f;

        float tileW = Math.Max(2200f, vpSize.X * 2.90f);
        float tileH = Math.Max(1400f, vpSize.Y * 2.90f);

        float ux = (normPos.X - (camCenter.X * baseCamScale) / tileW + driftX) % 1f;
        if (ux < 0f) ux += 1f;
        float uy = (normPos.Y - (camCenter.Y * baseCamScale) / tileH + driftY) % 1f;
        if (uy < 0f) uy += 1f;

        // В 3D-пространстве точка зафиксирована на (rel3D.X, rel3D.Y, z) относительно оси камеры:
        // при падении (z падает) она летит строго от vpCenter наружу прямо на зрителя!
        Vector2 rel3D = new((ux - 0.5f) * tileW, (uy - 0.5f) * tileH);
        return vpCenter + rel3D / Math.Max(0.22f, z);
    }

    private static void DrawPhase2ConstellationLayer(
        SpriteBatch sb,
        int layerIdx,
        float z,
        Vector2 vpCenter,
        Vector2 vpSize,
        float opacity,
        float fallBoost,
        float time)
    {
        float env = DepthVisibilityEnvelope(z);
        if (env <= 0.01f)
            return;

        float depthNorm = Math.Clamp(1f - (z - Phase2AbyssZMin) / Phase2AbyssZSpan, 0f, 1f);
        float invZ = 1f / Math.Max(0.30f, z);
        float layerAlpha = env * MathHelper.Lerp(0.32f, 0.96f, MathF.Pow(depthNorm, 0.85f)) * opacity;
        if (layerAlpha <= 0.015f)
            return;

        var stars = _p2Stars!;
        Vector2 camCenter = Main.screenPosition + new Vector2(Main.screenWidth, Main.screenHeight) * 0.5f;
        Texture2D ribbon = SoftBeamRibbon;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D bloom = SoftBloomCircle;
        Texture2D needle = ElongatedNeedleRay;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);
        Vector2 diamOrig = diamond.Size() * 0.5f;
        Vector2 bloomOrig = bloom.Size() * 0.5f;
        Vector2 needleOrig = new(0f, needle.Height * 0.5f);

        Span<Vector2> screenPos = stackalloc Vector2[Phase2StarsPerLayer];
        Span<bool> onScreen = stackalloc bool[Phase2StarsPerLayer];

        const float margin = 240f;
        for (int i = 0; i < Phase2StarsPerLayer; i++)
        {
            ref readonly Phase2StarNode n = ref stars[layerIdx, i];
            Vector2 sc = ProjectFieldNode(n.NormPos, z, vpCenter, vpSize, camCenter, time, n.Phase);
            screenPos[i] = sc;
            onScreen[i] = sc.X >= -margin && sc.X <= vpSize.X + margin && sc.Y >= -margin && sc.Y <= vpSize.Y + margin;
        }

        float maxLinkLen = 460f * Math.Clamp(invZ, 0.32f, 2.2f);
        for (int i = 0; i < Phase2StarsPerLayer; i++)
        {
            ref readonly Phase2StarNode n = ref stars[layerIdx, i];
            int pIdx = n.ParentIdx;
            if (pIdx < 0 || (!onScreen[i] && !onScreen[pIdx]))
                continue;

            Vector2 a = screenPos[pIdx];
            Vector2 b = screenPos[i];
            Vector2 delta = b - a;
            float len = delta.Length();
            if (len < 6f || len > maxLinkLen)
                continue;

            float rot = delta.ToRotation();
            float shimmer = 0.78f + 0.22f * MathF.Sin(time * 2.1f + n.Phase);
            Color lineCol = GetPhase2PaletteColor(n.ColorKind, depthNorm);
            float w = Math.Clamp(1.85f * invZ, 0.85f, 4.6f);
            float aLine = layerAlpha * shimmer;

            sb.Draw(ribbon, a, null, Emission(lineCol, 0.36f * aLine),
                rot, ribOrig, new Vector2(len / ribbon.Width, (w * 3.6f) / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(ribbon, a, null, Emission(Color.Lerp(lineCol, Color.White, 0.65f), 0.72f * aLine),
                rot, ribOrig, new Vector2(len / ribbon.Width, (w * 0.95f) / ribbon.Height), SpriteEffects.None, 0f);
        }

        for (int i = 0; i < Phase2StarsPerLayer; i++)
        {
            if (!onScreen[i]) continue;
            ref readonly Phase2StarNode n = ref stars[layerIdx, i];
            Vector2 sc = screenPos[i];

            float twinkle = 0.56f + 0.44f * (0.5f + 0.5f * MathF.Sin(time * n.TwinkleSpeed + n.Phase));
            float a = Math.Clamp(layerAlpha * twinkle, 0f, 1f);
            float sz = Math.Clamp(13.5f * n.SizeScale * invZ, 3.2f, 46f) * (0.86f + 0.14f * twinkle);
            Color col = GetPhase2PaletteColor(n.ColorKind, depthNorm);
            Color core = Color.Lerp(col, Color.White, 0.82f);

            sb.Draw(bloom, sc, null, Emission(col, 0.30f * a),
                0f, bloomOrig, (sz * 2.3f) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(diamond, sc, null, Emission(col, 0.94f * a),
                0f, diamOrig, new Vector2((sz * 1.45f) / diamond.Width, (sz * 0.22f) / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, sc, null, Emission(col, 0.94f * a),
                MathHelper.PiOver2, diamOrig, new Vector2((sz * 1.45f) / diamond.Width, (sz * 0.22f) / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, sc, null, Emission(core, 0.98f * a),
                0f, diamOrig, new Vector2((sz * 0.76f) / diamond.Width, (sz * 0.12f) / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, sc, null, Emission(core, 0.98f * a),
                MathHelper.PiOver2, diamOrig, new Vector2((sz * 0.76f) / diamond.Width, (sz * 0.12f) / diamond.Height), SpriteEffects.None, 0f);

            if (fallBoost > 0.08f)
            {
                Vector2 radial = sc - vpCenter;
                float rDist = radial.Length();
                if (rDist > 16f)
                {
                    float rAng = radial.ToRotation();
                    float streakLen = Math.Clamp((rDist * 0.19f + 22f) * fallBoost * invZ, 10f, 195f);
                    float streakThick = Math.Clamp(sz * 0.24f, 1.4f, 6.2f);
                    sb.Draw(needle, sc, null, Emission(col, 0.48f * fallBoost * a),
                        rAng + MathHelper.Pi, needleOrig, new Vector2(streakLen / needle.Width, streakThick / needle.Height), SpriteEffects.None, 0f);
                }
            }
        }
    }

    private static void DrawPhase2GlyphLayer(
        SpriteBatch sb,
        int layerIdx,
        float z,
        Vector2 vpCenter,
        Vector2 vpSize,
        float opacity,
        float fallBoost,
        float time)
    {
        float env = DepthVisibilityEnvelope(z);
        if (env <= 0.01f)
            return;

        float depthNorm = Math.Clamp(1f - (z - Phase2AbyssZMin) / Phase2AbyssZSpan, 0f, 1f);
        float deepness = 1f - depthNorm;
        float invZ = 1f / Math.Max(0.30f, z);
        float layerAlpha = env * MathHelper.Lerp(0.34f, 0.92f, MathF.Pow(depthNorm, 0.78f)) * opacity;
        if (layerAlpha <= 0.015f)
            return;

        var glyphs = _p2Glyphs!;
        int libCount = AbyssGlyphs.Length;
        Vector2 camCenter = Main.screenPosition + new Vector2(Main.screenWidth, Main.screenHeight) * 0.5f;
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Texture2D bloom = SoftBloomCircle;
        Vector2 bloomOrig = bloom.Size() * 0.5f;

        float baseCharRate = MathHelper.Lerp(0.75f, 3.85f, MathF.Pow(deepness, 1.15f)) * (1f + 0.35f * fallBoost);

        const float margin = 180f;
        for (int i = 0; i < Phase2GlyphsPerLayer; i++)
        {
            ref readonly Phase2GlyphNode g = ref glyphs[layerIdx, i];
            Vector2 sc = ProjectFieldNode(g.NormPos, z, vpCenter, vpSize, camCenter, time, g.Phase);
            if (sc.X < -margin || sc.X > vpSize.X + margin || sc.Y < -margin || sc.Y > vpSize.Y + margin)
                continue;

            float nodeRate = baseCharRate * (0.78f + 0.44f * Hash01(layerIdx * 31.7f + i * 17.3f));
            float clock = time * nodeRate + g.Phase * 3.7f;
            int stepIdx = (int)MathF.Floor(clock);
            float stepFrac = clock - stepIdx;

            int glyphIdx = ((g.BaseGlyph + stepIdx + (int)(Hash01(stepIdx * 13.1f + i * 7.3f) * libCount)) % libCount + libCount) % libCount;
            float flipGlint = stepFrac < 0.22f ? (1f - stepFrac / 0.22f) : 0f;

            float twinkle = 0.66f + 0.34f * MathF.Sin(time * 1.9f + g.Phase);
            float a = Math.Clamp(layerAlpha * (twinkle + 0.28f * flipGlint), 0f, 1f);
            Color baseCol = GetPhase2PaletteColor(g.ColorKind, depthNorm);
            Color col = Color.Lerp(baseCol, Color.White, flipGlint * 0.52f);

            float glyphScale = Math.Clamp(2.35f * g.Scale * invZ, 0.55f, 8.2f) * (1f + 0.09f * flipGlint);
            float rot = MathF.Sin(time * 0.42f + g.Phase) * 0.22f;
            float cRot = MathF.Cos(rot), sRot = MathF.Sin(rot);
            float strokeW = Math.Clamp(1.65f * invZ, 1.0f, 5.2f);

            if (depthNorm > 0.25f || flipGlint > 0.1f)
            {
                sb.Draw(bloom, sc, null, Emission(col, (0.20f + 0.16f * flipGlint) * a),
                    0f, bloomOrig, (24f * glyphScale) / bloom.Width, SpriteEffects.None, 0f);
            }

            Vector4[] strokes = AbyssGlyphs[glyphIdx];
            for (int s = 0; s < strokes.Length; s++)
            {
                Vector4 seg = strokes[s];
                Vector2 p0 = sc + new Vector2(seg.X * cRot - seg.Y * sRot, seg.X * sRot + seg.Y * cRot) * glyphScale;
                Vector2 p1 = sc + new Vector2(seg.Z * cRot - seg.W * sRot, seg.Z * sRot + seg.W * cRot) * glyphScale;
                Vector2 d = p1 - p0;
                float len = d.Length();
                if (len < 0.5f) continue;

                float segRot = d.ToRotation();
                sb.Draw(pixel, p0, new Rectangle(0, 0, 1, 1), Emission(col, 0.88f * a),
                    segRot, new Vector2(0f, 0.5f), new Vector2(len, strokeW), SpriteEffects.None, 0f);
                if (depthNorm > 0.35f)
                {
                    sb.Draw(pixel, p0, new Rectangle(0, 0, 1, 1), Emission(Color.White, (0.42f + 0.36f * flipGlint) * a),
                        segRot, new Vector2(0f, 0.5f), new Vector2(len, strokeW * 0.42f), SpriteEffects.None, 0f);
                }
            }
        }
    }

    /// <summary>
    /// TRIPLE-A Глубинный полноэкранный Z-лазер:
    /// 1) Живой шейдерный плазменный поток (`DrawAlchemicalBeam`) с обсидиановым контрастом;
    /// 2) Объёмная 2.5D-цепочка цилиндрических колец-воротников, бегущих вдоль ствола;
    /// 3) Закрученная двойная спираль энергии (Double-Helix) с 3D-перекрытием глубины;
    /// 4) Постоянный электрический треск созвездий (`DrawUltraHDLightning`) + взрывной разряд на z=1.0;
    /// 5) Хроматическая кромка, бегущие звёздные узлы и сияющие плазменные сопла на краях экрана!
    /// </summary>
    private static void DrawPhase2DepthLaser(
        SpriteBatch sb,
        in AbyssDepthLaserSnapshot laser,
        Vector2 canvasCenter,
        Vector2 canvasSize,
        Matrix view,
        Vector2 pad,
        float opacity,
        float time)
    {
        float z = laser.DepthZ;
        if (z <= 0.16f || z >= laser.SpawnDepthZ + 0.05f)
            return;

        Vector2 targetCanvas = Vector2.Transform(laser.TargetWorld - Main.screenPosition, view) + pad;
        Vector2 relFromCenter = targetCanvas - canvasCenter;
        Vector2 projected = canvasCenter + relFromCenter / z;

        float spawnFade = MathHelper.SmoothStep(0f, 1f, Math.Clamp((laser.SpawnDepthZ - z) / 0.65f, 0f, 1f));
        float passOutFade = z < 0.88f
            ? MathHelper.SmoothStep(0f, 1f, Math.Clamp((z - 0.20f) / 0.64f, 0f, 1f))
            : 1f;
        float approachIntensity = MathHelper.SmoothStep(0.30f, 1.0f, Math.Clamp(1.15f / Math.Max(0.72f, z), 0f, 1f));
        float alpha = spawnFade * passOutFade * opacity;
        if (alpha <= 0.015f)
            return;

        float planeProximity = Math.Clamp(1f - MathF.Abs(z - 1.0f) / 0.17f, 0f, 1f);
        float planePeak = Math.Max(planeProximity * planeProximity, laser.PlaneFlash01);

        float invZ = 1f / Math.Max(0.24f, z);
        float coreWidth = 34f * invZ * (1f + 0.36f * planePeak);
        float auraWidth = coreWidth * MathHelper.Lerp(2.65f, 3.60f, planePeak);

        Color darkInk = new(12, 2, 18);
        Color primary, secondary, accentFringe;
        if (laser.ColorKind == 1)
        {
            // Лазурно-серафический горизонтальный лазер
            primary = new Color(46, 208, 255);
            secondary = new Color(134, 92, 255);
            accentFringe = new Color(188, 246, 255);
        }
        else if (laser.ColorKind == 2)
        {
            // Пылающий рубиново-золотой вертикальный лазер
            primary = new Color(255, 28, 86);
            secondary = new Color(255, 198, 96);
            accentFringe = new Color(138, 232, 255);
        }
        else
        {
            // Артериальный алый вертикальный лазер
            primary = new Color(255, 18, 56);
            secondary = new Color(255, 114, 152);
            accentFringe = new Color(255, 214, 128);
        }

        Color coreCol = Color.Lerp(primary, Color.White, MathHelper.SmoothStep(0.20f, 1.0f, approachIntensity + 0.40f * planePeak));

        Texture2D ribbon = SoftBeamRibbon;
        Texture2D needle = ElongatedNeedleRay;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D shock = SoftShockwaveRing;
        Texture2D bloom = SoftBloomCircle;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);
        Vector2 needleOrig = new(0f, needle.Height * 0.5f);
        Vector2 diamOrig = diamond.Size() * 0.5f;
        Vector2 shockOrig = shock.Size() * 0.5f;
        Vector2 bloomOrig = bloom.Size() * 0.5f;

        Vector2 start, end;
        float beamAngle, beamLen;
        if (!laser.IsHorizontal)
        {
            if (projected.X < -auraWidth - 96f || projected.X > canvasSize.X + auraWidth + 96f)
                return;
            start = new Vector2(projected.X, -64f);
            end = new Vector2(projected.X, canvasSize.Y + 64f);
            beamAngle = MathHelper.PiOver2;
            beamLen = canvasSize.Y + 128f;
        }
        else
        {
            if (projected.Y < -auraWidth - 96f || projected.Y > canvasSize.Y + auraWidth + 96f)
                return;
            start = new Vector2(-64f, projected.Y);
            end = new Vector2(canvasSize.X + 64f, projected.Y);
            beamAngle = 0f;
            beamLen = canvasSize.X + 128f;
        }

        Vector2 dir = beamAngle.ToRotationVector2();
        Vector2 perp = new(-dir.Y, dir.X);
        float shimmer = 0.88f + 0.12f * MathF.Sin(time * (18f + 16f * planePeak) + laser.Seed);
        float aMain = Math.Clamp(alpha * approachIntensity * shimmer, 0f, 1f);

        // 1. Внешняя объёмная корона + хроматическая окантовка по краям ствола
        sb.Draw(ribbon, start, null, Emission(primary, (0.34f + 0.42f * planePeak) * aMain),
            beamAngle, ribOrig, new Vector2(beamLen / ribbon.Width, auraWidth / ribbon.Height), SpriteEffects.None, 0f);
        sb.Draw(ribbon, start + perp * (coreWidth * 0.34f), null, Emission(accentFringe, (0.26f + 0.24f * planePeak) * aMain),
            beamAngle, ribOrig, new Vector2(beamLen / ribbon.Width, (coreWidth * 0.55f) / ribbon.Height), SpriteEffects.None, 0f);
        sb.Draw(ribbon, start - perp * (coreWidth * 0.34f), null, Emission(secondary, (0.26f + 0.24f * planePeak) * aMain),
            beamAngle, ribOrig, new Vector2(beamLen / ribbon.Width, (coreWidth * 0.55f) / ribbon.Height), SpriteEffects.None, 0f);

        // 2. Живой шейдерный плазменный поток (`DrawAlchemicalBeam`) — настоящий AAA-объём и турбулентность!
        if (z <= 3.35f)
        {
            float shaderW = Math.Clamp(coreWidth * 0.82f, 5f, 92f);
            DrawAlchemicalBeam(
                sb: sb,
                startWorld: start + Main.screenPosition,
                directionAngle: beamAngle,
                lengthPx: beamLen,
                widthPx: shaderW,
                time: time,
                seed: laser.Seed,
                darkColor: darkInk,
                primaryColor: primary,
                coreColor: Color.Lerp(secondary, Color.White, 0.55f + 0.45f * planePeak),
                opacity: Math.Clamp(aMain * 0.96f, 0f, 1f),
                scrollSpeed: 13.5f + 7.5f * planePeak,
                drawNozzleBloom: false,
                transformMatrix: Matrix.Identity
            );
            // Гарантированно возвращаем батч в наш режим Matrix.Identity
            sb.End();
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, RasterizerState.CullNone, null, Matrix.Identity);
        }

        // 3. Ослепительное бело-горячее ядро (усиливается по мере подлёта к z = 1.0)
        float coreVis = MathHelper.SmoothStep(0f, 1f, Math.Clamp((3.1f - z) / 2.0f, 0f, 1f));
        if (coreVis > 0.02f)
        {
            sb.Draw(ribbon, start, null, Emission(secondary, (0.64f + 0.30f * planePeak) * coreVis * alpha),
                beamAngle, ribOrig, new Vector2(beamLen / ribbon.Width, (coreWidth * 0.52f) / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(ribbon, start, null, Emission(coreCol, (0.86f + 0.14f * planePeak) * coreVis * alpha),
                beamAngle, ribOrig, new Vector2(beamLen / ribbon.Width, (coreWidth * (0.24f + 0.24f * planePeak)) / ribbon.Height), SpriteEffects.None, 0f);
        }

        // 4. Бегущие вдоль ствола 2.5D-кольца энергии (создают объёмный цилиндр!)
        if (z <= 2.95f)
        {
            int ringCount = z > 1.8f ? 5 : 8;
            float ringAlpha = MathHelper.SmoothStep(0f, 1f, Math.Clamp((2.95f - z) / 1.4f, 0f, 1f)) * aMain;
            float ringFlow = (laser.IsHorizontal ? 760f : 680f) * (1f + 0.45f * planePeak);
            for (int r = 0; r < ringCount; r++)
            {
                float travel = ((time * ringFlow + r * (beamLen / ringCount) + laser.Seed * 37f) % beamLen);
                float u = travel / beamLen;
                float rFade = MathF.Sin(u * MathHelper.Pi) * ringAlpha;
                if (rFade <= 0.02f) continue;

                float diam = coreWidth * (1.85f + 0.55f * planePeak);
                Vector2 rPos = start + dir * travel;
                Vector2 scale25D = new((diam * 0.28f) / shock.Width, diam / shock.Height);
                Color rCol = (r & 1) == 0 ? accentFringe : secondary;

                sb.Draw(shock, rPos, null, Emission(rCol, 0.84f * rFade),
                    beamAngle, shockOrig, scale25D, SpriteEffects.None, 0f);
                sb.Draw(shock, rPos, null, Emission(Color.White, 0.65f * rFade),
                    beamAngle, shockOrig, scale25D * 0.88f, SpriteEffects.None, 0f);
            }
        }

        // 5. Двойная спираль энергии (Double-Helix), обвивающая луч по всей длине!
        if (z <= 2.65f)
        {
            float helixAlpha = MathHelper.SmoothStep(0f, 1f, Math.Clamp((2.65f - z) / 1.15f, 0f, 1f)) * aMain;
            float helixRadius = coreWidth * (0.64f + 0.24f * planePeak);
            const int segs = 22;
            float segStep = beamLen / segs;

            for (int strand = 0; strand < 2; strand++)
            {
                float phaseOff = strand * MathHelper.Pi + laser.Seed;
                Color strandCol = strand == 0 ? secondary : accentFringe;
                Vector2 prev = start;

                for (int s = 0; s <= segs; s++)
                {
                    float dist = s * segStep;
                    float phi = dist * (0.022f / Math.Max(0.45f, invZ * 0.7f)) - time * (16.5f + 8f * planePeak) + phaseOff;
                    float sinPhi = MathF.Sin(phi);
                    float depth = 0.5f + 0.5f * MathF.Cos(phi);
                    Vector2 cur = start + dir * dist + perp * (sinPhi * helixRadius);

                    if (s > 0)
                    {
                        Vector2 d = cur - prev;
                        float l = d.Length();
                        if (l > 0.5f)
                        {
                            float rot = d.ToRotation();
                            float sa = MathHelper.Lerp(0.18f, 0.88f, depth) * helixAlpha;
                            float sw = Math.Clamp(coreWidth * MathHelper.Lerp(0.10f, 0.26f, depth), 1.6f, 14f);
                            sb.Draw(ribbon, prev, null, Emission(strandCol, sa * 0.82f),
                                rot, ribOrig, new Vector2(l / ribbon.Width, sw / ribbon.Height), SpriteEffects.None, 0f);
                            if (depth > 0.55f)
                            {
                                sb.Draw(ribbon, prev, null, Emission(Color.White, sa * 0.76f),
                                    rot, ribOrig, new Vector2(l / ribbon.Width, (sw * 0.36f) / ribbon.Height), SpriteEffects.None, 0f);
                            }
                        }
                    }
                    prev = cur;
                }
            }
        }

        // 6. Постоянный искрящийся разряд вдоль луча (усиливается и ветвится при z ~ 1.0!)
        if (z <= 2.55f)
        {
            float boltPresence = MathHelper.SmoothStep(0f, 1f, Math.Clamp((2.55f - z) / 1.25f, 0f, 1f));
            float boltOp = Math.Clamp((0.46f * boltPresence + 0.54f * planePeak) * alpha, 0f, 1f);
            float boltThick = Math.Clamp((1.35f + 1.85f * planePeak) * Math.Min(1.6f, invZ), 1.2f, 5.2f);
            float boltDisp = Math.Clamp((9f + 18f * planePeak) * Math.Min(1.5f, invZ), 6f, 38f);

            DrawUltraHDLightning(
                sb: sb,
                startScreenPos: start,
                endScreenPos: end,
                seed: MathF.Floor(time * (22f + 10f * planePeak)) * 2.7f + laser.Seed * 11.3f,
                thicknessPx: boltThick,
                maxDisplacementPx: boltDisp,
                opacity: boltOp,
                darkShadowColor: darkInk,
                primaryGlowColor: planePeak > 0.25f ? accentFringe : primary,
                coreColor: Color.White,
                spawnBranches: planePeak > 0.30f
            );
        }

        // 7. Бегущие звёздные узлы (созвездный почерк Мины!)
        int nodeCount = z > 2.0f ? 3 : 6;
        for (int n = 0; n < nodeCount; n++)
        {
            float u = ((n + 0.5f) / nodeCount + time * (0.48f + 0.32f * invZ) + laser.Seed * 0.13f) % 1f;
            Vector2 np = start + dir * (beamLen * u);
            float nf = MathF.Sin(u * MathHelper.Pi) * aMain;
            float nSize = Math.Clamp(26f * invZ * (1f + 0.55f * planePeak), 7f, 78f);

            sb.Draw(bloom, np, null, Emission(primary, 0.38f * nf),
                0f, bloomOrig, (nSize * 1.45f) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(diamond, np, null, Emission(accentFringe, 0.90f * nf),
                beamAngle, diamOrig, new Vector2((nSize * 1.55f) / diamond.Width, (nSize * 0.22f) / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, np, null, Emission(Color.White, 0.98f * nf),
                beamAngle + MathHelper.PiOver2, diamOrig, new Vector2((nSize * 0.92f) / diamond.Width, (nSize * 0.14f) / diamond.Height), SpriteEffects.None, 0f);
        }

        // 8. Сияющие 8-лучевые плазменные сопла на краях экрана (раскрываются при приближении к z = 1.0!)
        float nozzleVis = MathHelper.SmoothStep(0f, 1f, Math.Clamp((2.3f - z) / 1.3f, 0f, 1f)) * alpha;
        if (nozzleVis > 0.04f)
        {
            Vector2 edgeA = !laser.IsHorizontal ? new Vector2(projected.X, 14f) : new Vector2(14f, projected.Y);
            Vector2 edgeB = !laser.IsHorizontal ? new Vector2(projected.X, canvasSize.Y - 14f) : new Vector2(canvasSize.X - 14f, projected.Y);
            float flareLen = Math.Clamp((58f + 98f * planePeak) * Math.Min(1.5f, invZ), 28f, 185f);
            float flareThick = Math.Clamp((6.5f + 10.5f * planePeak) * Math.Min(1.4f, invZ), 3.5f, 22f);

            for (int e = 0; e < 2; e++)
            {
                Vector2 ep = e == 0 ? edgeA : edgeB;
                sb.Draw(bloom, ep, null, Emission(primary, (0.45f + 0.40f * planePeak) * nozzleVis),
                    0f, bloomOrig, (flareLen * 1.25f) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(diamond, ep, null, Emission(accentFringe, 0.92f * nozzleVis),
                    beamAngle + MathHelper.PiOver2, diamOrig, new Vector2(flareLen / diamond.Width, flareThick / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(diamond, ep, null, Emission(Color.White, 0.98f * nozzleVis),
                    beamAngle + MathHelper.PiOver2, diamOrig, new Vector2((flareLen * 0.72f) / diamond.Width, (flareThick * 0.44f) / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(diamond, ep, null, Emission(Color.White, 0.84f * nozzleVis),
                    beamAngle, diamOrig, new Vector2((flareLen * 0.65f) / diamond.Width, (flareThick * 0.38f) / diamond.Height), SpriteEffects.None, 0f);
            }
        }

        // 9. При пробитии плоскости игрока (z ~ 1.0): ослепительные перпендикулярные искры-блики
        if (planePeak > 0.18f)
        {
            float sparkSpan = Math.Clamp(115f * planePeak * invZ, 44f, 195f);
            for (int k = 0; k < 4; k++)
            {
                float u = (k + 0.5f) / 4f;
                Vector2 sp = start + dir * (beamLen * u);
                sb.Draw(needle, sp, null, Emission(Color.White, 0.72f * planePeak * alpha),
                    beamAngle + MathHelper.PiOver2, needleOrig, new Vector2(sparkSpan / needle.Width, (7f * planePeak) / needle.Height), SpriteEffects.None, 0f);
                sb.Draw(needle, sp, null, Emission(Color.White, 0.72f * planePeak * alpha),
                    beamAngle - MathHelper.PiOver2, needleOrig, new Vector2(sparkSpan / needle.Width, (7f * planePeak) / needle.Height), SpriteEffects.None, 0f);
            }
        }
    }

    /// <summary>
    /// Яркие звёздные искры в точках пересечения вертикальных и горизонтальных Z-лазеров,
    /// когда оба проходят рядом с плоскостью игрока — подчёркивает объёмную 3D-решётку!
    /// </summary>
    private static void DrawPhase2LaserIntersections(
        SpriteBatch sb,
        ReadOnlySpan<AbyssDepthLaserSnapshot> lasers,
        Vector2 canvasCenter,
        Vector2 canvasSize,
        Matrix view,
        Vector2 pad,
        float opacity,
        float time)
    {
        if (lasers.Length < 2)
            return;

        Texture2D diamond = SoftSharpDiamond;
        Texture2D bloom = SoftBloomCircle;
        Vector2 diamOrig = diamond.Size() * 0.5f;
        Vector2 bloomOrig = bloom.Size() * 0.5f;

        for (int v = 0; v < lasers.Length; v++)
        {
            ref readonly AbyssDepthLaserSnapshot vl = ref lasers[v];
            if (vl.IsHorizontal || vl.DepthZ > 1.38f || vl.DepthZ < 0.42f) continue;

            float vx = canvasCenter.X + (Vector2.Transform(vl.TargetWorld - Main.screenPosition, view).X + pad.X - canvasCenter.X) / vl.DepthZ;
            if (vx < 0f || vx > canvasSize.X) continue;

            for (int h = 0; h < lasers.Length; h++)
            {
                ref readonly AbyssDepthLaserSnapshot hl = ref lasers[h];
                if (!hl.IsHorizontal || hl.DepthZ > 1.38f || hl.DepthZ < 0.42f) continue;
                if (MathF.Abs(vl.DepthZ - hl.DepthZ) > 0.36f) continue;

                float hy = canvasCenter.Y + (Vector2.Transform(hl.TargetWorld - Main.screenPosition, view).Y + pad.Y - canvasCenter.Y) / hl.DepthZ;
                if (hy < 0f || hy > canvasSize.Y) continue;

                float zMatch = 1f - MathF.Abs(vl.DepthZ - hl.DepthZ) / 0.36f;
                float a = Math.Clamp(zMatch * opacity, 0f, 1f);
                if (a <= 0.08f) continue;

                Vector2 pt = new(vx, hy);
                float sz = 44f + 38f * zMatch;
                float spin = time * 2.2f + v + h;

                sb.Draw(bloom, pt, null, Emission(new Color(188, 224, 255), 0.55f * a),
                    0f, bloomOrig, (sz * 1.45f) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(diamond, pt, null, Emission(new Color(255, 198, 128), 0.90f * a),
                    spin, diamOrig, new Vector2(sz / diamond.Width, (sz * 0.16f) / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(diamond, pt, null, Emission(new Color(255, 198, 128), 0.90f * a),
                    spin + MathHelper.PiOver2, diamOrig, new Vector2(sz / diamond.Width, (sz * 0.16f) / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(diamond, pt, null, Emission(Color.White, 0.98f * a),
                    0f, diamOrig, new Vector2((sz * 0.72f) / diamond.Width, (sz * 0.10f) / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(diamond, pt, null, Emission(Color.White, 0.98f * a),
                    MathHelper.PiOver2, diamOrig, new Vector2((sz * 0.72f) / diamond.Width, (sz * 0.10f) / diamond.Height), SpriteEffects.None, 0f);
            }
        }
    }
}

#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public sealed record MinaVoidWardPalette(
        Color PitchBlack,
        Color DeepAbyss,
        Color VoidViolet,
        Color AbyssCrimson,
        Color RimLilac,
        Color PureWhite
    )
    {
        public static MinaVoidWardPalette Default { get; } = new(
            PitchBlack: new Color(2, 1, 5),
            DeepAbyss: new Color(20, 4, 34),
            VoidViolet: new Color(148, 42, 240),
            AbyssCrimson: new Color(245, 20, 56),
            RimLilac: new Color(206, 158, 255),
            PureWhite: new Color(252, 248, 255)
        );
    }

    public sealed record MinaIvoryWardPalette(
        Color SlateShadow,
        Color ColdSteel,
        Color SeraphAzure,
        Color IvoryGold,
        Color PureWhite
    )
    {
        public static MinaIvoryWardPalette Default { get; } = new(
            SlateShadow: new Color(24, 30, 50),
            ColdSteel: new Color(128, 152, 206),
            SeraphAzure: new Color(148, 228, 255),
            IvoryGold: new Color(255, 224, 146),
            PureWhite: new Color(255, 253, 250)
        );
    }

    private static readonly Vector4[][] AbyssGlyphs =
    [
        [new(-6, 5, 0, -7), new(0, -7, 6, 5), new(6, 5, -6, 5), new(0, -2, 0, 8)],
        [new(-6, -5, 6, -5), new(6, -5, 0, 7), new(0, 7, -6, -5), new(-5, 0, 5, 0)],
        [new(-6, 0, 0, -6), new(0, -6, 6, 0), new(6, 0, 0, 6), new(0, 6, -6, 0), new(0, -2, 0, 2)],
        [new(0, -8, 0, 8), new(-5, -4, 5, -4), new(-4, 2, 4, 2), new(-3, -8, 3, -8)],
        [new(-5, -6, 5, 6), new(5, -6, -5, 6), new(-5, -6, 5, -6), new(-5, 6, 5, 6)],
        [new(-5, -7, -5, 7), new(-5, -1, 5, -7), new(-5, 2, 5, -3), new(5, -7, 5, 6)],
        [new(5, -6, -2, -6), new(-2, -6, -6, 0), new(-6, 0, -2, 6), new(-2, 6, 5, 6), new(-2, 0, 4, 0)],
        [new(-6, -2, 0, -7), new(0, -7, 6, -2), new(-6, 4, 0, -1), new(0, -1, 6, 4), new(0, 2, 0, 8)],
        [new(-6, -6, 6, 6), new(6, -6, -6, 6), new(0, -8, 0, 8), new(-6, 0, 6, 0)],
        [new(-5, -6, 0, 0), new(5, -6, 0, 0), new(0, 0, 0, 8), new(-4, 4, 4, 4)]
    ];

    private struct AbyssDepthNode
    {
        public Vector2 NormPos;
        public float Depth;
        public float Scale;
        public float Phase;
        public float Speed;
        public byte GlyphIdx;
        public bool IsRed;
        public bool IsStar;
    }

    private static readonly AbyssDepthNode[] _abyssNodes = new AbyssDepthNode[210];
    private static readonly int[] _constellationParent = new int[210];
    private static readonly float[] _constellationOrder = new float[210];
    private static bool _abyssNodesReady;
    private static bool _checkedVoidConeFx, _checkedVoidFlameFx;
    private static Effect? _voidConeFx, _voidFlameFx;

    private static void EnsureAbyssNodes()
    {
        if (_abyssNodesReady) return;
        _abyssNodesReady = true;
        ReadOnlySpan<float> depthTiers = [0.06f, 0.16f, 0.29f, 0.46f, 0.68f];
        for (int i = 0; i < _abyssNodes.Length; i++)
        {
            int tier = i % depthTiers.Length;
            float depth = depthTiers[tier] + Hash01(i * 13.7f + 1.3f) * 0.05f;
            bool isStar = (i % 5) < 2;
            _abyssNodes[i] = new AbyssDepthNode
            {
                NormPos = new Vector2(Hash01(i * 19.3f + 4.1f), Hash01(i * 37.9f + 2.7f)),
                Depth = depth,
                Scale = MathHelper.Lerp(0.46f, 2.95f, depth) * (0.78f + Hash01(i * 7.3f) * 0.44f),
                Phase = Hash01(i * 29.1f + 0.9f) * MathHelper.TwoPi,
                Speed = 1.8f + Hash01(i * 41.7f + 5.2f) * 4.8f,
                GlyphIdx = (byte)(i % AbyssGlyphs.Length),
                IsRed = (i % 3) != 0,
                IsStar = isStar
            };
        }

        // Предрасчитываем граф созвездий: каждый узел соединяется с ближайшим соседом в близком слое глубины!
        for (int i = 0; i < _abyssNodes.Length; i++)
        {
            _constellationParent[i] = -1;
            _constellationOrder[i] = Math.Clamp(Vector2.Distance(_abyssNodes[i].NormPos, new Vector2(0.5f, 0.5f)) * 1.45f, 0f, 0.82f);

            float bestDistSq = 0.032f; // Макс. дистанция линии созвездия в нормализованных координатах экрана
            for (int j = 0; j < _abyssNodes.Length; j++)
            {
                if (i == j) continue;
                if (MathF.Abs(_abyssNodes[i].Depth - _abyssNodes[j].Depth) > 0.16f) continue;

                // Выбираем только соседей ближе к центру, чтобы созвездия красиво текли волной от центра к краям!
                float dToCenterI = Vector2.DistanceSquared(_abyssNodes[i].NormPos, new Vector2(0.5f, 0.5f));
                float dToCenterJ = Vector2.DistanceSquared(_abyssNodes[j].NormPos, new Vector2(0.5f, 0.5f));
                if (dToCenterJ >= dToCenterI) continue;

                float dSq = Vector2.DistanceSquared(_abyssNodes[i].NormPos, _abyssNodes[j].NormPos);
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    _constellationParent[i] = j;
                }
            }
        }
    }

    private static Effect? GetVoidConeEffect()
    {
        if (!_checkedVoidConeFx)
        {
            _checkedVoidConeFx = true;
            const string path = "helluvia01/Content/Effects/MinaVoidCone";
            if (ModContent.FileExists(path + ".fxb"))
                _voidConeFx = GetShader(path);
        }
        return _voidConeFx is { IsDisposed: false } fx ? fx : null;
    }

    private static Effect? GetVoidFlameEffect()
    {
        if (!_checkedVoidFlameFx)
        {
            _checkedVoidFlameFx = true;
            const string path = "helluvia01/Content/Effects/MinaVoidFlame";
            if (ModContent.FileExists(path + ".fxb"))
                _voidFlameFx = GetShader(path);
        }
        return _voidFlameFx is { IsDisposed: false } fx ? fx : null;
    }

    internal static bool HasVoidConeShader => GetVoidConeEffect() != null;

    // =========================================================================
    // 1. BLACK WARD: ABYSS DEPTH GLYPHS -> RED/WHITE STARS -> CONSTELLATION THREADS
    //    Can render into an isolated off-screen RT for Abyss-Only PixelSort!
    // =========================================================================

    public static void DrawMinaVoidAbyssElements(
        SpriteBatch sb,
        Vector2 originWorld,
        float coneAngle,
        float safeHalfSpread,
        float abyssAlpha,
        float morphProgress,
        float constellationProgress,
        float flashPulse,
        MinaVoidWardPalette? palette = null)
    {
        if (Main.dedServ || abyssAlpha <= 0.01f)
            return;

        EnsureAbyssNodes();
        MinaVoidWardPalette p = palette ?? MinaVoidWardPalette.Default;
        float time = Main.GlobalTimeWrappedHourly;

        Rectangle bounds = GetFullViewportRect(minPaddingPx: 260);
        float spanW = Math.Max(1f, bounds.Width);
        float spanH = Math.Max(1f, bounds.Height);
        Vector2 cam = Main.screenPosition;
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D bloom = SoftBloomCircle;
        Texture2D ribbon = SoftBeamRibbon;

        float morph = Math.Clamp(morphProgress, 0f, 1f);
        float constell = Math.Clamp(constellationProgress, 0f, 1f);

        Span<Vector2> screenPositions = stackalloc Vector2[_abyssNodes.Length];
        Span<bool> visibleFlags = stackalloc bool[_abyssNodes.Length];

        // Проход 1: вычисляем позиции всех узлов в 5 слоях глубины и отсекаем безопасный конус
        for (int i = 0; i < _abyssNodes.Length; i++)
        {
            ref readonly AbyssDepthNode n = ref _abyssNodes[i];
            float driftX = MathF.Sin(time * 0.45f * n.Depth + n.Phase) * (18f * n.Depth);
            float driftY = MathF.Cos(time * 0.35f * n.Depth + n.Phase) * (14f * n.Depth);
            float sx = bounds.X + (((n.NormPos.X * spanW - cam.X * n.Depth + driftX) % spanW + spanW) % spanW);
            float sy = bounds.Y + (((n.NormPos.Y * spanH - cam.Y * n.Depth + driftY) % spanH + spanH) % spanH);

            Vector2 sc = new(sx, sy);
            screenPositions[i] = sc;

            Vector2 rel = (sc + cam) - originWorld;
            float dist = rel.Length();
            bool insideSafeCone = dist > 30f && MathF.Abs(MathHelper.WrapAngle(rel.ToRotation() - coneAngle)) < safeHalfSpread + 0.055f;
            visibleFlags[i] = !insideSafeCone;
        }

        // Проход 2: плавно текущие ЛИНИИ СОЗВЕЗДИЙ между превратившимися звёздами (constell > 0)!
        if (constell > 0.005f)
        {
            Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);
            for (int i = 0; i < _abyssNodes.Length; i++)
            {
                if (!visibleFlags[i]) continue;
                int parent = _constellationParent[i];
                if (parent < 0 || !visibleFlags[parent]) continue;

                Vector2 a = screenPositions[parent];
                Vector2 b = screenPositions[i];
                Vector2 delta = b - a;
                float len = delta.Length();
                // Не тянем линию через границу wrap-around экрана или через безопасный конус!
                if (len < 6f || len > 420f) continue;

                Vector2 midWorld = ((a + b) * 0.5f) + cam;
                Vector2 midRel = midWorld - originWorld;
                if (midRel.Length() > 30f && MathF.Abs(MathHelper.WrapAngle(midRel.ToRotation() - coneAngle)) < safeHalfSpread + 0.04f)
                    continue;

                float startT = _constellationOrder[i] * 0.65f;
                float reach = Math.Clamp((constell - startT) / 0.34f, 0f, 1f);
                if (reach <= 0.01f) continue;

                float drawLen = len * reach;
                float ang = delta.ToRotation();
                ref readonly AbyssDepthNode n = ref _abyssNodes[i];
                float depthAlpha = MathHelper.Lerp(0.30f, 0.96f, (n.Depth - 0.05f) / 0.68f) * abyssAlpha;
                Color lineCol = n.IsRed ? p.AbyssCrimson : p.PureWhite;
                Color coreCol = n.IsRed ? new Color(255, 195, 208) : p.PureWhite;

                float w = MathHelper.Lerp(1.6f, 4.2f, n.Depth);
                sb.Draw(ribbon, a, null, Emission(lineCol, 0.42f * depthAlpha),
                    ang, ribOrig, new Vector2(drawLen / ribbon.Width, (w * 3.8f) / ribbon.Height), SpriteEffects.None, 0f);
                sb.Draw(ribbon, a, null, Emission(coreCol, 0.88f * depthAlpha),
                    ang, ribOrig, new Vector2(drawLen / ribbon.Width, (w * 1.15f) / ribbon.Height), SpriteEffects.None, 0f);

                // Бегущая искра на острие растущей нити созвездия!
                if (reach < 0.99f)
                {
                    Vector2 tip = a + delta * reach;
                    DrawSharpCrossFlare(tip, ang, 0.16f, 34f * n.Scale * 0.65f, 3.8f,
                        p.PitchBlack, lineCol, p.PureWhite, depthAlpha, 0.62f);
                }
            }
        }

        // Проход 3: сами Глифы, красиво превращающиеся в КРАСНЫЕ и БЕЛЫЕ звёзды!
        for (int i = 0; i < _abyssNodes.Length; i++)
        {
            if (!visibleFlags[i]) continue;
            ref readonly AbyssDepthNode n = ref _abyssNodes[i];
            Vector2 screenPos = screenPositions[i];

            float twinkle = 0.42f + 0.58f * (0.5f + 0.5f * MathF.Sin(time * n.Speed + n.Phase));
            float depthLight = MathHelper.Lerp(0.26f, 1.0f, (n.Depth - 0.05f) / 0.68f);
            float alpha = abyssAlpha * twinkle * depthLight * (1f + flashPulse * 0.65f);
            if (alpha <= 0.03f) continue;

            Color col = n.IsRed ? p.AbyssCrimson : p.PureWhite;
            Color coreCol = n.IsRed ? new Color(255, 190, 205) : p.PureWhite;

            // Постепенная волна превращения от центра к краям экрана
            float localMorph = morph <= 0f ? 0f : Math.Clamp((morph - _constellationOrder[i] * 0.48f) / 0.52f, 0f, 1f);
            float morphEase = MathHelper.SmoothStep(0f, 1f, localMorph);
            float morphFlash = MathF.Sin(localMorph * MathHelper.Pi);

            // A) Фаза Глифа (сворачивается и вспыхивает при превращении в звезду)
            if (!n.IsStar && morphEase < 0.96f)
            {
                float glyphFade = (1f - morphEase) * alpha;
                float glyphScale = n.Scale * 1.90f * MathHelper.Lerp(1.0f, 0.22f, morphEase);
                float glyphRot = MathF.Sin(time * 0.6f + n.Phase) * 0.22f + morphEase * 1.85f;
                float cRot = MathF.Cos(glyphRot), sRot = MathF.Sin(glyphRot);
                Vector4[] strokes = AbyssGlyphs[n.GlyphIdx];

                if (n.Depth > 0.22f)
                {
                    sb.Draw(bloom, screenPos, null, Emission(col, 0.28f * glyphFade),
                        0f, bloom.Size() * 0.5f, (28f * glyphScale) / bloom.Width, SpriteEffects.None, 0f);
                }

                float strokeW = Math.Clamp(1.35f * n.Scale, 1.2f, 3.8f);
                for (int s = 0; s < strokes.Length; s++)
                {
                    Vector4 seg = strokes[s];
                    Vector2 a = screenPos + new Vector2(seg.X * cRot - seg.Y * sRot, seg.X * sRot + seg.Y * cRot) * glyphScale;
                    Vector2 b = screenPos + new Vector2(seg.Z * cRot - seg.W * sRot, seg.Z * sRot + seg.W * cRot) * glyphScale;
                    Vector2 d = b - a;
                    float len = d.Length();
                    if (len < 0.5f) continue;

                    float rot = d.ToRotation();
                    sb.Draw(pixel, a, new Rectangle(0, 0, 1, 1), Emission(col, 0.92f * glyphFade),
                        rot, new Vector2(0f, 0.5f), new Vector2(len, strokeW), SpriteEffects.None, 0f);
                    if (n.Depth > 0.30f)
                    {
                        sb.Draw(pixel, a, new Rectangle(0, 0, 1, 1), Emission(coreCol, 0.60f * glyphFade),
                            rot, new Vector2(0f, 0.5f), new Vector2(len, strokeW * 0.45f), SpriteEffects.None, 0f);
                    }
                }
            }

            // B) Вспышка в момент трансформации глифа -> звезды
            if (!n.IsStar && morphFlash > 0.05f)
            {
                float ringDiam = MathHelper.Lerp(10f, 52f * n.Scale, localMorph);
                sb.Draw(SoftShockwaveRing, screenPos, null, Emission(col, 0.72f * morphFlash * alpha),
                    time * 2f + n.Phase, SoftShockwaveRing.Size() * 0.5f, ringDiam / SoftShockwaveRing.Width, SpriteEffects.None, 0f);
            }

            // C) Звезда (существующая либо рождённая из глифа!)
            float starAppear = n.IsStar ? 1f : morphEase;
            if (starAppear > 0.04f)
            {
                float starBoost = n.IsStar ? (1f + 0.35f * morphEase) : (1.15f + 0.45f * morphFlash);
                float size = 13.5f * n.Scale * starAppear * starBoost * (0.78f + 0.32f * twinkle);
                float starAlpha = alpha * starAppear;

                sb.Draw(bloom, screenPos, null, Emission(col, (0.36f + 0.25f * morphFlash) * starAlpha),
                    0f, bloom.Size() * 0.5f, (size * 2.25f) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(diamond, screenPos, null, Emission(col, 0.96f * starAlpha),
                    0f, diamond.Size() * 0.5f, new Vector2((size * 1.45f) / diamond.Width, (size * 0.24f) / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(diamond, screenPos, null, Emission(col, 0.96f * starAlpha),
                    MathHelper.PiOver2, diamond.Size() * 0.5f, new Vector2((size * 1.45f) / diamond.Width, (size * 0.24f) / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(diamond, screenPos, null, Emission(coreCol, 0.96f * starAlpha),
                    0f, diamond.Size() * 0.5f, new Vector2((size * 0.92f) / diamond.Width, (size * 0.13f) / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(diamond, screenPos, null, Emission(coreCol, 0.96f * starAlpha),
                    MathHelper.PiOver2, diamond.Size() * 0.5f, new Vector2((size * 0.92f) / diamond.Width, (size * 0.13f) / diamond.Height), SpriteEffects.None, 0f);
            }
        }
    }

    // =========================================================================
    // 2. BLACK WARD: SAFE-CONE COMPOSITE + VOLUMETRIC 3D LASERS + AAA BLACK FLAME
    // =========================================================================

    public static void DrawMinaVoidConeAbyss(
        SpriteBatch sb,
        Vector2 originWorld,
        float coneAngle,
        float safeHalfSpread,
        float beamLengthPx,
        float abyssOpacity,
        float telegraphCharge,
        bool firing,
        bool isRotatingFinale,
        float fireFade,
        float morphProgress,
        float constellationProgress,
        float flashPulse,
        float seed,
        Matrix targetTransform,
        int canvasWidth,
        int canvasHeight,
        Texture2D? preSortedAbyssTexture = null,
        MinaVoidWardPalette? palette = null)
    {
        if (Main.dedServ) return;

        MinaVoidWardPalette p = palette ?? MinaVoidWardPalette.Default;
        float time = Main.GlobalTimeWrappedHourly;
        Vector2 originScreen = originWorld - Main.screenPosition;
        Texture2D pixel = TextureAssets.MagicPixel.Value;

        // ---------------------------------------------------------------------
        // СЛОЙ 1: ЧЁРНАЯ БЕЗДНА + PIXEL-SORTED ГЛИФЫ/ЗВЁЗДЫ СТРОГО ВНЕ КОНУСА
        // (внутри конуса 0% затронутых пикселей!)
        // ---------------------------------------------------------------------
        float voidAlpha = Math.Clamp(abyssOpacity, 0f, 1f);
        if (voidAlpha > 0.01f)
        {
            Effect? coneFx = GetVoidConeEffect();
            if (coneFx != null && canvasWidth > 0 && canvasHeight > 0)
            {
                bool hasPreSorted = preSortedAbyssTexture != null && !preSortedAbyssTexture.IsDisposed;
                Vector2 canvasOrigin = Vector2.Transform(originScreen, targetTransform);
                coneFx.Parameters["uCanvasSize"]?.SetValue(new Vector2(canvasWidth, canvasHeight));
                coneFx.Parameters["uOrigin"]?.SetValue(canvasOrigin);
                coneFx.Parameters["uConeAngle"]?.SetValue(coneAngle);
                coneFx.Parameters["uHalfSpread"]?.SetValue(safeHalfSpread);
                coneFx.Parameters["uTime"]?.SetValue(time);
                coneFx.Parameters["uOpacity"]?.SetValue(voidAlpha);
                coneFx.Parameters["uFlameSpeed"]?.SetValue(isRotatingFinale ? 10.5f : 8.4f);
                coneFx.Parameters["uFlash"]?.SetValue(flashPulse);
                coneFx.Parameters["uHasAbyssTex"]?.SetValue(hasPreSorted ? 1.0f : 0.0f);

                sb.End();
                sb.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.LinearClamp,
                    DepthStencilState.None, RasterizerState.CullNone, coneFx, Matrix.Identity);
                sb.Draw(hasPreSorted ? preSortedAbyssTexture! : pixel, new Rectangle(0, 0, canvasWidth, canvasHeight), Color.White);
                sb.End();
                sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                    DepthStencilState.None, Main.Rasterizer, null, targetTransform);

                if (!hasPreSorted)
                {
                    DrawMinaVoidAbyssElements(sb, originWorld, coneAngle, safeHalfSpread,
                        voidAlpha, morphProgress, constellationProgress, flashPulse, p);
                }
            }
            else
            {
                DrawExactExteriorBlackMask(sb, originScreen, coneAngle, safeHalfSpread, voidAlpha * 0.975f);
                DrawMinaVoidAbyssElements(sb, originWorld, coneAngle, safeHalfSpread,
                    voidAlpha, morphProgress, constellationProgress, flashPulse, p);
            }
        }

        // ---------------------------------------------------------------------
        // СЛОЙ 2: ОБЪЁМНЫЕ 3D DEATHIUM-ЛАЗЕРЫ + ААА ЧЁРНЫЙ БЫСТРО БЕГУЩИЙ ОГОНЬ НАРУЖУ!
        // Рисуются ПОСЛЕ пиксель-сортированной бездны -> 100% чёткие!
        // ---------------------------------------------------------------------
        Texture2D ray = ElongatedNeedleRay;
        Vector2 rayOrig = new(0f, ray.Height * 0.5f);

        for (int side = -1; side <= 1; side += 2)
        {
            float curSpread = firing
                ? safeHalfSpread
                : MathHelper.Lerp(safeHalfSpread + 0.52f, safeHalfSpread, MathHelper.SmoothStep(0f, 1f, telegraphCharge));
            float ang = coneAngle + side * curSpread;
            Vector2 dir = ang.ToRotationVector2();
            Vector2 outwardNormal = side < 0 ? new Vector2(dir.Y, -dir.X) : new Vector2(-dir.Y, dir.X);
            Vector2 endWorld = originWorld + dir * beamLengthPx;
            Vector2 endScreen = endWorld - Main.screenPosition;

            if (!firing)
            {
                float pulse = 0.70f + 0.30f * MathF.Sin(time * (28f + telegraphCharge * 24f));
                float thick = MathHelper.Lerp(3.5f, 13f, telegraphCharge);

                DrawVoidSlackTether(sb, originScreen, endScreen, time,
                    opacity: 0.35f + 0.45f * telegraphCharge,
                    darkColor: p.PitchBlack, crimsonColor: p.AbyssCrimson, sagPx: 0f);

                Texture2D ribbon = SoftBeamRibbon;
                sb.Draw(ribbon, originScreen + outwardNormal * 20f, null, Surface(Color.Black, 0.65f * telegraphCharge),
                    ang, new Vector2(0f, ribbon.Height * 0.5f),
                    new Vector2(beamLengthPx / ribbon.Width, 48f / ribbon.Height), SpriteEffects.None, 0f);

                sb.Draw(ray, originScreen, null, Emission(p.AbyssCrimson, (0.48f + 0.52f * telegraphCharge) * pulse),
                    ang, rayOrig, new Vector2(beamLengthPx / ray.Width, thick / ray.Height), SpriteEffects.None, 0f);
                sb.Draw(ray, originScreen, null, Emission(p.PureWhite, (0.42f + 0.58f * telegraphCharge) * pulse),
                    ang, rayOrig, new Vector2(beamLengthPx / ray.Width, (thick * 0.36f) / ray.Height), SpriteEffects.None, 0f);
            }
            else
            {
                float volShift = (isRotatingFinale ? 22f : 18f) * fireFade;
                Vector2 beamCenterWorld = originWorld + dir * 20f + outwardNormal * volShift;
                Vector2 beamCenterScreen = beamCenterWorld - Main.screenPosition;

                // 2a. ОБЪЁМНЫЙ 3D-ЦИЛИНДР ПЛАЗМЫ
                DrawAlchemicalBeam(
                    sb: sb,
                    startWorld: beamCenterWorld,
                    directionAngle: ang,
                    lengthPx: beamLengthPx,
                    widthPx: (isRotatingFinale ? 64f : 54f) * fireFade,
                    time: time,
                    seed: seed + side * 4.13f,
                    darkColor: p.PitchBlack,
                    primaryColor: p.AbyssCrimson,
                    coreColor: p.PureWhite,
                    opacity: 0.96f * fireFade,
                    scrollSpeed: isRotatingFinale ? 15.5f : 12.5f,
                    drawNozzleBloom: false,
                    transformMatrix: targetTransform
                );

                // 2b. Турбулентная обсидианово-фиолетовая оболочка
                Span<Vector2> pts = stackalloc Vector2[10];
                for (int i = 0; i < pts.Length; i++)
                {
                    float u = i / (float)(pts.Length - 1);
                    float wave = MathF.Sin(u * 12f - time * 22f + side * 1.7f) * 5.5f * fireFade;
                    pts[i] = beamCenterWorld + dir * (beamLengthPx * u) + outwardNormal * (4f + MathF.Abs(wave));
                }

                DrawCurvedRibbonMesh(
                    worldPoints: pts,
                    maxWidthPx: (isRotatingFinale ? 40f : 32f) * fireFade,
                    darkColor: p.PitchBlack,
                    primaryColor: p.VoidViolet,
                    coreColor: p.AbyssCrimson,
                    scrollSpeed: 13.0f,
                    turbulence: 1.05f,
                    opacity: 0.88f * fireFade,
                    taperStart: false,
                    taperEnd: true,
                    transformMatrix: targetTransform
                );

                // 2c. AAA ЧЁРНЫЙ БЫСТРО ГОРЯЩИЙ ОГОНЬ С БАГРОВО-БЕЛОЙ КОНТРАСТНОЙ КОРОНОЙ!
                //     Рисуется ПОВЕРХ внешней половины лазера (сдвинут наружу на volShift * 0.55f),
                //     поэтому чёрные языки пламени буквально «обгрызают» горящий край луча и рвутся в бездну!
                DrawOutwardBlackFlameStrip(
                    sb, originScreen + outwardNormal * (volShift * 0.55f), ang, side, outwardNormal, beamLengthPx,
                    fireFade, time, seed + side * 3.7f, isRotatingFinale, targetTransform, p
                );

                // 2d. 3D-спираль энергии + летящие 2.5D-кольца объёма
                DrawVolumetricBeamHelixAndRings(
                    sb, beamCenterScreen, ang, dir, outwardNormal, beamLengthPx,
                    beamRadiusPx: (isRotatingFinale ? 30f : 24f) * fireFade,
                    fireFade: fireFade,
                    time: time,
                    seed: seed + side * 9.1f,
                    primary: p.AbyssCrimson,
                    accent: p.VoidViolet,
                    core: p.PureWhite,
                    dark: p.PitchBlack
                );

                // 2e. Односторонние молнии Бездны (строго наружу)
                DrawOutwardAbyssLightning(
                    sb, originScreen + dir * 24f, ang, dir, outwardNormal,
                    beamLengthPx: Math.Min(beamLengthPx, 1750f),
                    baseOffsetPx: volShift + 12f,
                    maxOutwardDispPx: isRotatingFinale ? 96f : 74f,
                    fireFade: fireFade,
                    time: time,
                    seed: seed + side * 17.3f,
                    p: p
                );

                // 2f. 2.5D-сопло прорыва у сферы
                Vector2 nozzleScreen = originScreen + dir * 26f + outwardNormal * (volShift * 0.45f);
                DrawPerspectiveAlchemicalCircle(
                    sb: sb,
                    screenCenter: nozzleScreen,
                    radiusPx: (isRotatingFinale ? 54f : 42f) * fireFade,
                    aimRotation: ang,
                    spinRotation: time * (side * 6.5f),
                    opacity: 0.92f * fireFade,
                    darkColor: p.PitchBlack,
                    primaryColor: p.AbyssCrimson,
                    coreColor: p.PureWhite,
                    foreshorten: 0.32f,
                    flashProgress: flashPulse * 0.7f,
                    isFrontRing: true
                );

                // 2g. Чёткая режущая кромка границы хитбокса
                sb.Draw(ray, originScreen + dir * 16f, null, Surface(p.PitchBlack, 0.85f * fireFade),
                    ang, rayOrig, new Vector2(beamLengthPx / ray.Width, (12f * fireFade) / ray.Height), SpriteEffects.None, 0f);
                sb.Draw(ray, originScreen + dir * 16f, null, Emission(p.AbyssCrimson, 0.96f * fireFade),
                    ang, rayOrig, new Vector2(beamLengthPx / ray.Width, (8.5f * fireFade) / ray.Height), SpriteEffects.None, 0f);
                sb.Draw(ray, originScreen + dir * 16f, null, Emission(p.PureWhite, 0.98f * fireFade),
                    ang, rayOrig, new Vector2(beamLengthPx / ray.Width, (3.6f * fireFade) / ray.Height), SpriteEffects.None, 0f);
            }
        }

        // Разлом и вихрь под Чёрной сферой
        DrawDimensionalTear(
            worldCenter: originWorld,
            rotation: coneAngle + MathHelper.PiOver2,
            lengthPx: firing ? (isRotatingFinale ? 220f : 170f) : MathHelper.Lerp(56f, 125f, telegraphCharge),
            widthPx: firing ? 48f * fireFade : 26f,
            openProgress: firing ? fireFade : Math.Clamp(telegraphCharge * 1.3f, 0.25f, 1f),
            seed: seed,
            abyssColor: p.PitchBlack,
            nebulaColor: p.DeepAbyss,
            rimColor: p.AbyssCrimson,
            intensity: firing ? 1.35f * fireFade : 0.95f,
            transformMatrix: targetTransform
        );

        if (firing)
        {
            DrawAccretionVortex(
                worldCenter: originWorld,
                diameterPx: isRotatingFinale ? 210f : 155f,
                intensity: 1.15f * fireFade,
                suctionSpeed: isRotatingFinale ? 8.2f : 6.0f,
                darkColor: p.PitchBlack,
                primaryColor: p.VoidViolet,
                coreColor: p.AbyssCrimson,
                transformMatrix: targetTransform
            );
        }
    }

    private static void DrawVolumetricBeamHelixAndRings(
        SpriteBatch sb,
        Vector2 startScreen,
        float rayAngle,
        Vector2 dir,
        Vector2 perp,
        float beamLengthPx,
        float beamRadiusPx,
        float fireFade,
        float time,
        float seed,
        Color primary,
        Color accent,
        Color core,
        Color dark)
    {
        Texture2D shock = SoftShockwaveRing;
        Texture2D ribbon = SoftBeamRibbon;
        Vector2 shockOrig = shock.Size() * 0.5f;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);

        const int ringCount = 9;
        float visibleLen = Math.Min(beamLengthPx, 1750f);
        float flowSpeed = 1080f;
        for (int i = 0; i < ringCount; i++)
        {
            float travel = ((time * flowSpeed + i * (visibleLen / ringCount) + seed * 41f) % visibleLen);
            float u = travel / visibleLen;
            float fade = MathHelper.SmoothStep(0f, 1f, Math.Clamp(u / 0.06f, 0f, 1f))
                * MathHelper.SmoothStep(0f, 1f, Math.Clamp((1f - u) / 0.14f, 0f, 1f)) * fireFade;
            if (fade <= 0.02f) continue;

            float diam = beamRadiusPx * (2.55f + 0.55f * MathF.Sin(u * 14f + seed));
            Vector2 pos = startScreen + dir * travel;
            Vector2 scale25D = new((diam * 0.28f) / shock.Width, diam / shock.Height);

            sb.Draw(shock, pos, null, Surface(dark, 0.72f * fade),
                rayAngle, shockOrig, scale25D * 1.12f, SpriteEffects.None, 0f);
            sb.Draw(shock, pos, null, Emission(i % 2 == 0 ? primary : accent, 0.92f * fade),
                rayAngle, shockOrig, scale25D, SpriteEffects.None, 0f);
            sb.Draw(shock, pos, null, Emission(core, 0.65f * fade),
                rayAngle, shockOrig, scale25D * 0.90f, SpriteEffects.None, 0f);
        }

        const int segs = 28;
        float segStep = visibleLen / segs;
        for (int strand = 0; strand < 2; strand++)
        {
            float phaseOffset = strand * MathHelper.Pi + seed;
            Color strandCol = strand == 0 ? primary : accent;
            Vector2 prev = startScreen;

            for (int s = 0; s <= segs; s++)
            {
                float dist = s * segStep;
                float phi = dist * 0.026f - time * 18.5f + phaseOffset;
                float sinPhi = MathF.Sin(phi);
                float depth = 0.5f + 0.5f * MathF.Cos(phi);

                Vector2 cur = startScreen + dir * dist + perp * (sinPhi * beamRadiusPx * 0.95f);
                if (s > 0)
                {
                    Vector2 delta = cur - prev;
                    float len = delta.Length();
                    if (len > 0.5f)
                    {
                        float rot = delta.ToRotation();
                        float alpha = MathHelper.Lerp(0.24f, 0.96f, depth) * fireFade;
                        float width = MathHelper.Lerp(4.0f, 11.5f, depth) * fireFade;

                        sb.Draw(ribbon, prev, null, Emission(strandCol, alpha * 0.85f),
                            rot, ribOrig, new Vector2(len / ribbon.Width, width / ribbon.Height), SpriteEffects.None, 0f);
                        if (depth > 0.52f)
                        {
                            sb.Draw(ribbon, prev, null, Emission(core, alpha * 0.88f),
                                rot, ribOrig, new Vector2(len / ribbon.Width, (width * 0.38f) / ribbon.Height), SpriteEffects.None, 0f);
                        }
                    }
                }
                prev = cur;
            }
        }
    }

    private static void DrawOutwardAbyssLightning(
        SpriteBatch sb,
        Vector2 startScreen,
        float rayAngle,
        Vector2 dir,
        Vector2 outwardNormal,
        float beamLengthPx,
        float baseOffsetPx,
        float maxOutwardDispPx,
        float fireFade,
        float time,
        float seed,
        MinaVoidWardPalette p)
    {
        Texture2D ribbon = SoftBeamRibbon;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);
        float snapTick = MathF.Floor(time * 24f);

        for (int bolt = 0; bolt < 2; bolt++)
        {
            const int nodes = 18;
            float stepLen = beamLengthPx / nodes;
            Vector2 prev = startScreen + outwardNormal * baseOffsetPx;

            for (int i = 1; i <= nodes; i++)
            {
                float h1 = Hash01(snapTick * 13.7f + i * 29.3f + bolt * 71.1f + seed);
                float h2 = Hash01(snapTick * 7.1f + i * 43.9f + bolt * 19.7f + seed);
                float outPush = baseOffsetPx + (0.14f + 0.86f * h1 * h1) * maxOutwardDispPx;
                float alongJitter = (h2 - 0.5f) * stepLen * 0.32f;
                Vector2 cur = startScreen + dir * (i * stepLen + alongJitter) + outwardNormal * outPush;

                DrawOutwardBoltSeg(sb, ribbon, ribOrig, prev, cur, bolt == 0 ? 5.2f : 3.4f, fireFade,
                    p.PitchBlack, bolt == 0 ? p.AbyssCrimson : p.VoidViolet, p.PureWhite);

                if (bolt == 0 && i % 4 == 2 && h2 > 0.35f)
                {
                    Vector2 branchTip = cur + dir * (stepLen * 0.55f) + outwardNormal * (maxOutwardDispPx * (0.45f + 0.55f * h1));
                    DrawOutwardBoltSeg(sb, ribbon, ribOrig, cur, branchTip, 2.8f, fireFade * 0.85f,
                        p.PitchBlack, p.AbyssCrimson, p.PureWhite);
                }

                prev = cur;
            }
        }
    }

    private static void DrawOutwardBoltSeg(
        SpriteBatch sb, Texture2D ribbon, Vector2 ribOrig,
        Vector2 a, Vector2 b, float width, float alpha,
        Color dark, Color glow, Color core)
    {
        Vector2 d = b - a;
        float len = d.Length();
        if (len < 0.5f) return;
        float rot = d.ToRotation();
        sb.Draw(ribbon, a, null, Surface(dark, 0.85f * alpha), rot, ribOrig,
            new Vector2(len / ribbon.Width, (width * 2.1f) / ribbon.Height), SpriteEffects.None, 0f);
        sb.Draw(ribbon, a, null, Emission(glow, 0.96f * alpha), rot, ribOrig,
            new Vector2(len / ribbon.Width, (width * 1.45f) / ribbon.Height), SpriteEffects.None, 0f);
        sb.Draw(ribbon, a, null, Emission(core, 0.95f * alpha), rot, ribOrig,
            new Vector2(len / ribbon.Width, (width * 0.52f) / ribbon.Height), SpriteEffects.None, 0f);
    }

    private static void DrawExactExteriorBlackMask(SpriteBatch sb, Vector2 originScreen, float coneAngle, float halfSpread, float alpha)
    {
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Color black = Color.Black * alpha;
        const float span = 4200f;

        sb.Draw(pixel, originScreen, new Rectangle(0, 0, 1, 1), black,
            coneAngle + MathHelper.Pi, new Vector2(0f, 0.5f), new Vector2(span, span * 2f), SpriteEffects.None, 0f);

        float angLeft = coneAngle - halfSpread;
        sb.Draw(pixel, originScreen, new Rectangle(0, 0, 1, 1), black,
            angLeft, new Vector2(0f, 1f), new Vector2(span, span), SpriteEffects.None, 0f);

        float angRight = coneAngle + halfSpread;
        sb.Draw(pixel, originScreen, new Rectangle(0, 0, 1, 1), black,
            angRight, new Vector2(0f, 0f), new Vector2(span, span), SpriteEffects.None, 0f);
    }

    private static void DrawOutwardBlackFlameStrip(
        SpriteBatch sb,
        Vector2 originScreen,
        float rayAngle,
        int side,
        Vector2 outwardNormal,
        float beamLengthPx,
        float fireFade,
        float time,
        float seed,
        bool isRotatingFinale,
        Matrix targetTransform,
        MinaVoidWardPalette p)
    {
        float flameWidth = isRotatingFinale ? 265f : 225f;
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Vector2 dir = rayAngle.ToRotationVector2();
        Vector2 startScreen = originScreen + dir * 18f;

        // 1. AAA HLSL-шейдер MinaVoidFlame.fxb (чёрные языки огня, вырезанные из пылающей багрово-белой короны!)
        Effect? flameFx = GetVoidFlameEffect();
        if (flameFx != null)
        {
            flameFx.Parameters["uTime"]?.SetValue(time);
            flameFx.Parameters["uSpeed"]?.SetValue(isRotatingFinale ? 16.5f : 13.0f);
            flameFx.Parameters["uOpacity"]?.SetValue(fireFade);
            flameFx.Parameters["uSeed"]?.SetValue(seed);
            flameFx.Parameters["uSide"]?.SetValue((float)side);

            sb.End();
            sb.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, Main.Rasterizer, flameFx, targetTransform);

            Vector2 pivot = side > 0 ? new Vector2(0f, 0f) : new Vector2(0f, pixel.Height);
            Vector2 scale = new(beamLengthPx / pixel.Width, flameWidth / pixel.Height);
            sb.Draw(pixel, startScreen, null, Color.White, rayAngle, pivot, scale, SpriteEffects.None, 0f);

            sb.End();
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, Main.Rasterizer, null, targetTransform);
        }

        // 2. Поверх (или как fallback) добавляем быстрые 3D-языки чёрного огня с раскалённым белым/алым контуром,
        //    чтобы динамика пламени читалась бешенно чётко даже на самой чёрной бездне!
        Texture2D diamond = SoftSharpDiamond;
        const int tongueCount = 32;
        float visibleLen = Math.Min(beamLengthPx, 1850f);
        float scrollRate = isRotatingFinale ? 1480f : 1180f;
        for (int i = 0; i < tongueCount; i++)
        {
            float travel = ((time * scrollRate + i * (visibleLen / tongueCount) + seed * 43f) % visibleLen);
            float h = Hash01(i * 19.3f + seed);
            float h2 = Hash01(i * 31.7f + seed);
            float flicker = 0.78f + 0.22f * MathF.Sin(time * 26f + i * 2.3f);
            float tongueLen = MathHelper.Lerp(115f, 260f, h) * fireFade * flicker;
            float tongueW = MathHelper.Lerp(36f, 88f, h2) * fireFade;
            float lickAngle = rayAngle + side * MathHelper.Lerp(0.18f, 0.54f, h);

            Vector2 root = startScreen + dir * travel + outwardNormal * (4f + 14f * h2);
            // Раскалённый багрово-фиолетовый контур
            sb.Draw(diamond, root, null, Emission(i % 2 == 0 ? p.AbyssCrimson : p.VoidViolet, 0.88f * fireFade),
                lickAngle, new Vector2(0f, diamond.Height * 0.5f),
                new Vector2((tongueLen * 1.14f) / diamond.Width, (tongueW * 1.24f) / diamond.Height), SpriteEffects.None, 0f);
            // Тонкая бело-горячая кромка
            sb.Draw(diamond, root, null, Emission(p.PureWhite, 0.55f * fireFade),
                lickAngle, new Vector2(0f, diamond.Height * 0.5f),
                new Vector2((tongueLen * 1.05f) / diamond.Width, (tongueW * 1.08f) / diamond.Height), SpriteEffects.None, 0f);
            // Плотный угольно-чёрный язык пламени строго внутри сияющей короны!
            sb.Draw(diamond, root, null, Surface(Color.Black, 0.99f * fireFade),
                lickAngle, new Vector2(0f, diamond.Height * 0.5f),
                new Vector2((tongueLen * 0.92f) / diamond.Width, (tongueW * 0.82f) / diamond.Height), SpriteEffects.None, 0f);
        }
    }

    // =========================================================================
    // 3. WHITE WARD (IVORY / PRISM / SERAPHIC VERDICT)
    // =========================================================================

    public static void DrawMinaIvoryHorizonBackdrop(SpriteBatch sb, float intensity, MinaIvoryWardPalette? palette = null)
    {
        if (Main.dedServ || intensity <= 0.01f)
            return;

        MinaIvoryWardPalette p = palette ?? MinaIvoryWardPalette.Default;
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Rectangle bounds = GetFullViewportRect(minPaddingPx: Math.Max(64, Main.offScreenRange));

        sb.Draw(pixel, bounds, new Rectangle(0, 0, 1, 1), Color.Lerp(Color.Black, p.SlateShadow, 0.48f) * Math.Clamp(intensity * 0.90f, 0f, 0.90f));

        Texture2D bloom = SoftBloomCircle;
        Vector2 center = new(bounds.X + bounds.Width * 0.5f, bounds.Y + bounds.Height * 0.5f);
        float maxDim = Math.Max(bounds.Width, bounds.Height) * 1.05f;
        sb.Draw(bloom, center, null, Emission(p.ColdSteel, 0.24f * intensity),
            0f, bloom.Size() * 0.5f, maxDim / bloom.Width, SpriteEffects.None, 0f);
    }

    public static void DrawMinaIvoryRayCross(
        SpriteBatch sb,
        Vector2 originWorld,
        float baseAngle,
        int rayCount,
        float beamLengthPx,
        float beamHalfWidthPx,
        float chargeT,
        bool locked,
        bool firing,
        float fireFade,
        float seed,
        Matrix? transformMatrix = null,
        MinaIvoryWardPalette? palette = null)
    {
        if (Main.dedServ || rayCount <= 0)
            return;

        MinaIvoryWardPalette p = palette ?? MinaIvoryWardPalette.Default;
        float time = Main.GlobalTimeWrappedHourly;
        Vector2 startScreen = originWorld - Main.screenPosition;
        Texture2D ribbon = SoftBeamRibbon;
        Texture2D ray = ElongatedNeedleRay;
        Vector2 rayOrig = new(0f, ray.Height * 0.5f);

        for (int i = 0; i < rayCount; i++)
        {
            float ang = baseAngle + i * (MathHelper.TwoPi / rayCount);
            Vector2 dir = ang.ToRotationVector2();
            Vector2 perp = new(-dir.Y, dir.X);
            Vector2 endWorld = originWorld + dir * beamLengthPx;

            if (!firing)
            {
                float pulse = locked ? (0.76f + 0.24f * MathF.Sin(time * 48f)) : 0.68f;
                float fillAlpha = (locked ? MathHelper.Lerp(0.18f, 0.38f, chargeT) : 0.14f) * pulse;

                sb.Draw(ribbon, startScreen, null, Emission(p.SeraphAzure, fillAlpha),
                    ang, new Vector2(0f, ribbon.Height * 0.5f),
                    new Vector2(beamLengthPx / ribbon.Width, (beamHalfWidthPx * 2.0f) / ribbon.Height), SpriteEffects.None, 0f);

                float railThick = locked ? 8.0f : 4.2f;
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector2 railStart = startScreen + perp * (s * beamHalfWidthPx);
                    sb.Draw(ray, railStart, null, Emission(locked ? p.PureWhite : p.IvoryGold, (0.55f + 0.45f * chargeT) * pulse),
                        ang, rayOrig, new Vector2(beamLengthPx / ray.Width, railThick / ray.Height), SpriteEffects.None, 0f);
                }

                if (locked)
                {
                    float inward = beamHalfWidthPx * (1f - chargeT);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        sb.Draw(ray, startScreen + perp * (s * inward), null, Emission(p.IvoryGold, 0.88f * chargeT),
                            ang, rayOrig, new Vector2(beamLengthPx / ray.Width, 4.8f / ray.Height), SpriteEffects.None, 0f);
                    }
                }
            }
            else
            {
                float shaderWidth = (beamHalfWidthPx * 2.2f / 1.42f) * fireFade;
                DrawAlchemicalBeam(
                    sb: sb,
                    startWorld: originWorld,
                    directionAngle: ang,
                    lengthPx: beamLengthPx,
                    widthPx: Math.Max(8f, shaderWidth),
                    time: time,
                    seed: seed + i * 2.13f,
                    darkColor: p.SlateShadow,
                    primaryColor: i % 2 == 0 ? p.SeraphAzure : p.IvoryGold,
                    coreColor: p.PureWhite,
                    opacity: fireFade,
                    scrollSpeed: 13.5f,
                    drawNozzleBloom: false,
                    transformMatrix: transformMatrix
                );

                DrawVolumetricBeamHelixAndRings(
                    sb, startScreen + dir * 24f, ang, dir, perp, beamLengthPx,
                    beamRadiusPx: beamHalfWidthPx * 1.05f * fireFade,
                    fireFade: fireFade * 0.88f,
                    time: time,
                    seed: seed + i * 7.7f,
                    primary: i % 2 == 0 ? p.SeraphAzure : p.IvoryGold,
                    accent: p.IvoryGold,
                    core: p.PureWhite,
                    dark: p.SlateShadow
                );

                sb.Draw(ray, startScreen, null, Emission(p.PureWhite, 0.98f * fireFade),
                    ang, rayOrig, new Vector2(beamLengthPx / ray.Width, Math.Max(4f, beamHalfWidthPx * 0.78f * fireFade) / ray.Height), SpriteEffects.None, 0f);

                if (i % 2 == 0)
                {
                    DrawUltraHDLightning(
                        sb: sb,
                        startScreenPos: startScreen,
                        endScreenPos: endWorld - Main.screenPosition,
                        seed: MathF.Floor(time * 28f) * 3.1f + seed + i * 11f,
                        thicknessPx: 3.8f * fireFade,
                        maxDisplacementPx: 20f,
                        opacity: 0.92f * fireFade,
                        darkShadowColor: p.SlateShadow,
                        primaryGlowColor: p.SeraphAzure,
                        coreColor: p.PureWhite,
                        spawnBranches: true
                    );
                }
            }
        }

        Texture2D runeRing = SeraphicRuneRing;
        float ringDiam = firing ? MathHelper.Lerp(160f, 260f, 1f - fireFade) : MathHelper.Lerp(78f, 148f, chargeT);
        float ringAlpha = firing ? fireFade : Math.Clamp(0.45f + chargeT * 0.55f, 0f, 1f);
        sb.Draw(runeRing, startScreen, null, Surface(p.SlateShadow, 0.70f * ringAlpha),
            time * 1.6f, runeRing.Size() * 0.5f, (ringDiam * 1.04f) / runeRing.Width, SpriteEffects.None, 0f);
        sb.Draw(runeRing, startScreen, null, Emission(p.SeraphAzure, 0.94f * ringAlpha),
            time * 1.6f, runeRing.Size() * 0.5f, ringDiam / runeRing.Width, SpriteEffects.None, 0f);
        sb.Draw(runeRing, startScreen, null, Emission(p.IvoryGold, 0.80f * ringAlpha),
            -time * 2.1f, runeRing.Size() * 0.5f, (ringDiam * 0.74f) / runeRing.Width, SpriteEffects.None, 0f);

        if (firing)
        {
            DrawSharpCrossFlare(
                startScreen, baseAngle, 1f - fireFade,
                maxLengthPx: 360f, maxThicknessPx: 30f * fireFade,
                darkColor: p.SlateShadow, glowColor: p.SeraphAzure, coreColor: p.PureWhite,
                opacity: fireFade, crossRatio: 0.85f
            );
        }
    }

    public static void DrawMinaIvoryVerdictLine(
        SpriteBatch sb,
        Vector2 startWorld,
        float angle,
        float lengthPx,
        float halfWidthPx,
        float chargeT,
        bool firing,
        float fireFade,
        float seed,
        Matrix? transformMatrix = null,
        MinaIvoryWardPalette? palette = null)
    {
        if (Main.dedServ)
            return;

        MinaIvoryWardPalette p = palette ?? MinaIvoryWardPalette.Default;
        Vector2 startScreen = startWorld - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;
        Texture2D ray = ElongatedNeedleRay;
        Vector2 rayOrig = new(0f, ray.Height * 0.5f);

        if (!firing)
        {
            float pulse = 0.72f + 0.28f * MathF.Sin(time * (24f + chargeT * 30f));
            float thick = MathHelper.Lerp(3.2f, halfWidthPx * 1.20f, chargeT * chargeT);
            sb.Draw(ray, startScreen, null, Emission(p.SeraphAzure, (0.35f + 0.58f * chargeT) * pulse),
                angle, rayOrig, new Vector2(lengthPx / ray.Width, thick / ray.Height), SpriteEffects.None, 0f);
            sb.Draw(ray, startScreen, null, Emission(p.PureWhite, 0.86f * chargeT * pulse),
                angle, rayOrig, new Vector2(lengthPx / ray.Width, (thick * 0.34f) / ray.Height), SpriteEffects.None, 0f);
        }
        else
        {
            DrawAlchemicalBeam(
                sb: sb,
                startWorld: startWorld,
                directionAngle: angle,
                lengthPx: lengthPx,
                widthPx: Math.Max(10f, (halfWidthPx * 2.2f / 1.42f) * fireFade),
                time: time,
                seed: seed,
                darkColor: p.SlateShadow,
                primaryColor: p.SeraphAzure,
                coreColor: p.PureWhite,
                opacity: fireFade,
                scrollSpeed: 14.0f,
                drawNozzleBloom: false,
                transformMatrix: transformMatrix
            );
        }
    }

    // =========================================================================
    // 4. RUBY SKY: COSMIC LIQUID-VOID INK SHADER (Goozma-inspired blue-cosmic edge)
    // =========================================================================

    private static bool _checkedCosmicInkFx;
    private static Effect? _cosmicInkFx;

    private static Effect? GetCosmicInkEffect()
    {
        if (!_checkedCosmicInkFx)
        {
            _checkedCosmicInkFx = true;
            const string path = "helluvia01/Content/Effects/MinaCosmicInk";
            if (ModContent.FileExists(path + ".fxb"))
                _cosmicInkFx = GetShader(path);
        }
        return _cosmicInkFx is { IsDisposed: false } fx ? fx : null;
    }

    /// <summary>
    /// Рисует живую чёрную космическую субстанцию с органической деформацией и
    /// сине-космическим переливанием по кромке (MinaCosmicInk.fxb) в DrawRubySky.
    /// Возвращает false, если .fxb ещё не скомпилирован (в этом случае работает штатный fallback).
    /// </summary>
    internal static bool DrawMinaCosmicInkSky(
        SpriteBatch sb,
        Vector2 originViewportPx,
        float radiusPx,
        float rimStrength,
        float opacity,
        int viewportWidth,
        int viewportHeight)
    {
        if (Main.dedServ || viewportWidth <= 0 || viewportHeight <= 0)
            return false;

        Effect? fx = GetCosmicInkEffect();
        if (fx == null)
            return false;

        fx.Parameters["uCanvasSize"]?.SetValue(new Vector2(viewportWidth, viewportHeight));
        fx.Parameters["uOrigin"]?.SetValue(originViewportPx);
        fx.Parameters["uCameraPos"]?.SetValue(Main.screenPosition);
        fx.Parameters["uRadius"]?.SetValue(Math.Max(0f, radiusPx));
        fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
        fx.Parameters["uRimStrength"]?.SetValue(Math.Clamp(rimStrength, 0f, 1f));
        fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));

        Texture2D pixel = TextureAssets.MagicPixel.Value;

        sb.End();
        sb.Begin(
            SpriteSortMode.Immediate,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            fx,
            Matrix.Identity
        );
        sb.Draw(pixel, new Rectangle(0, 0, viewportWidth, viewportHeight), Color.White);
        sb.End();
        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            Main.Rasterizer,
            null,
            Matrix.Identity
        );
        return true;
    }


    // =========================================================================
    // 5. RUBY CONSTELLATION: 3D-DEPTH FILAMENTS & AAA CELESTIAL CRIMSON STARS
    // =========================================================================

    internal static void DrawMinaDepthFilament(
        SpriteBatch sb,
        Vector2 a,
        Vector2 b,
        float depthA,
        float depthB,
        float arcBow,
        float arcDepthDip,
        float reach,
        float phase,
        float alpha,
        float midpointBend = 0f)
    {
        if (Main.dedServ || alpha <= 0.01f || reach <= 0.005f)
            return;

        Vector2 chord = b - a;
        float straightLen = chord.Length();
        if (straightLen < 2f)
            return;

        Vector2 dir = chord / straightLen;
        Vector2 perp = new(-dir.Y, dir.X);
        float bowPx = Math.Clamp(straightLen * 0.085f, 8f, 44f) * arcBow;
        Vector2 ctrl = (a + b) * 0.5f + perp * (bowPx + 2f * midpointBend);

        Texture2D ribbon = SoftBeamRibbon;
        Texture2D bloom = SoftBloomCircle;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);
        float time = Main.GlobalTimeWrappedHourly;

        Color deepCosmosTint = new(64, 12, 58);
        Color midRuby = new(235, 22, 68);
        Color nearRose = new(255, 168, 198);
        Color pureCore = new(255, 246, 250);

        const int segments = 12;
        float maxU = Math.Clamp(reach, 0f, 1f);

        static Vector2 EvalQuad(Vector2 p0, Vector2 p1, Vector2 p2, float u)
        {
            float inv = 1f - u;
            return inv * inv * p0 + 2f * inv * u * p1 + u * u * p2;
        }

        Vector2 prevPt = a;
        for (int s = 1; s <= segments; s++)
        {
            float u0 = ((s - 1) / (float)segments) * maxU;
            float u1 = (s / (float)segments) * maxU;
            float uMid = (u0 + u1) * 0.5f;

            Vector2 curPt = EvalQuad(a, ctrl, b, u1);
            Vector2 seg = curPt - prevPt;
            float segLen = seg.Length();
            if (segLen > 0.35f)
            {
                float z = Math.Clamp(
                    MathHelper.Lerp(depthA, depthB, uMid) + arcDepthDip * MathF.Sin(uMid * MathHelper.Pi),
                    0.08f, 1.15f
                );
                float zNorm = Math.Clamp((z - 0.08f) / 1.07f, 0f, 1f);
                float zEase = zNorm * zNorm;

                float rot = seg.ToRotation();
                float shimmer = 0.88f + 0.12f * MathF.Sin(time * 4.4f + phase + uMid * 6f);
                float depthAlpha = MathHelper.Lerp(0.18f, 1.0f, MathF.Pow(zNorm, 1.15f)) * alpha * shimmer;

                Color outerCol = Color.Lerp(deepCosmosTint, midRuby, zNorm);
                Color midCol = Color.Lerp(midRuby, nearRose, zEase);

                float outerW = MathHelper.Lerp(14f, 26f, zNorm);
                float midW = MathHelper.Lerp(4.2f, 9.5f, zNorm);
                float coreW = MathHelper.Lerp(1.2f, 3.6f, zEase);

                sb.Draw(ribbon, prevPt, null, Emission(outerCol, 0.24f * depthAlpha),
                    rot, ribOrig, new Vector2((s == segments ? segLen : segLen * 1.12f) / ribbon.Width, outerW / ribbon.Height), SpriteEffects.None, 0f);
                sb.Draw(ribbon, prevPt, null, Emission(midCol, 0.52f * depthAlpha),
                    rot, ribOrig, new Vector2((s == segments ? segLen : segLen * 1.08f) / ribbon.Width, midW / ribbon.Height), SpriteEffects.None, 0f);
                if (zNorm > 0.24f)
                {
                    float corePow = MathHelper.SmoothStep(0.18f, 1.0f, zNorm);
                    sb.Draw(ribbon, prevPt, null, Emission(pureCore, 0.96f * corePow * depthAlpha),
                        rot, ribOrig, new Vector2((s == segments ? segLen : segLen * 1.04f) / ribbon.Width, coreW / ribbon.Height), SpriteEffects.None, 0f);
                }
            }
            prevPt = curPt;
        }

        for (int pIdx = 0; pIdx < 2; pIdx++)
        {
            float beat = (time * (0.72f + pIdx * 0.26f) + phase * 0.31f + pIdx * 0.5f) % 1f;
            float u = beat * maxU;
            Vector2 glintPos = EvalQuad(a, ctrl, b, u);
            Vector2 nextPos = EvalQuad(a, ctrl, b, Math.Min(1f, u + 0.02f));
            float glintRot = (nextPos - glintPos).SafeNormalize(dir).ToRotation();

            float z = Math.Clamp(
                MathHelper.Lerp(depthA, depthB, u) + arcDepthDip * MathF.Sin(u * MathHelper.Pi),
                0.08f, 1.15f
            );
            float zNorm = Math.Clamp((z - 0.08f) / 1.07f, 0f, 1f);
            float glintAlpha = MathF.Sin(beat * MathHelper.Pi) * MathHelper.Lerp(0.25f, 0.92f, zNorm) * alpha;
            float glintLen = MathHelper.Lerp(32f, 92f, zNorm);
            float glintThick = MathHelper.Lerp(4.5f, 11f, zNorm);

            sb.Draw(bloom, glintPos, null, Emission(Color.Lerp(midRuby, pureCore, zNorm), glintAlpha),
                glintRot, bloom.Size() * 0.5f, new Vector2(glintLen / bloom.Width, glintThick / bloom.Height), SpriteEffects.None, 0f);
        }

        if (reach < 0.99f)
        {
            float tipZ = Math.Clamp(MathHelper.Lerp(depthA, depthB, maxU) + arcDepthDip * MathF.Sin(maxU * MathHelper.Pi), 0.15f, 1.1f);
            Vector2 tipPrev = EvalQuad(a, ctrl, b, Math.Max(0f, maxU - 0.03f));
            float tipAng = (prevPt - tipPrev).SafeNormalize(dir).ToRotation();
            DrawSharpCrossFlare(prevPt, tipAng, 0.16f, 26f + 32f * tipZ, 2.5f + 3.2f * tipZ,
                new Color(34, 0, 7), midRuby, pureCore, alpha * MathHelper.Lerp(0.45f, 1f, tipZ), 0.55f);
        }
    }

    internal static void DrawMinaCosmicStar(
        SpriteBatch sb,
        Vector2 screenCenter,
        float depth,
        float pulse,
        float ignitionFlash,
        bool lit,
        float phase,
        float time,
        float scaleMult = 1f,
        float waveLightBoost = 0f,
        float centerHeat = 0f)
    {
        if (Main.dedServ)
            return;

        float d = Math.Clamp(depth, 0.12f, 1.0f);
        float d2 = d * d;
        float heat = Math.Clamp(centerHeat, 0f, 1f);
        float heat2 = heat * heat;
        float flash = Math.Clamp(ignitionFlash + waveLightBoost * 0.55f + heat * 0.85f, 0f, 1.55f);
        float wBoost = Math.Clamp(waveLightBoost, 0f, 1f);

        Texture2D bloom = SoftBloomCircle;
        Texture2D starRay = PointedStarRay;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D shock = SoftShockwaveRing;
        Vector2 bloomOrig = bloom.Size() * 0.5f;
        Vector2 rayOrig = starRay.Size() * 0.5f;
        Vector2 diamOrig = diamond.Size() * 0.5f;
        Vector2 shockOrig = shock.Size() * 0.5f;

        Color cosmicShadow = new(24, 8, 52);
        Color deepCrimson = new(138, 10, 42);
        Color vividRuby = new(252, 22, 58);
        Color scorchingFlame = new(255, 110, 68);
        Color warmAmber = new(255, 188, 118);
        Color warmRose = new(255, 138, 170);
        Color pearlCore = new(255, 246, 250);

        Color baseTint = Color.Lerp(deepCrimson, vividRuby, d);
        if (wBoost > 0.05f)
            baseTint = Color.Lerp(baseTint, warmAmber, wBoost * 0.32f);
        if (lit)
            baseTint = Color.Lerp(baseTint, warmRose, 0.52f + 0.35f * Math.Min(1f, flash));
        if (heat > 0.01f)
            baseTint = Color.Lerp(baseTint, Color.Lerp(scorchingFlame, warmAmber, heat), heat * 0.72f);

        Color innerTint = lit
            ? Color.Lerp(warmRose, pearlCore, Math.Clamp(0.76f + heat * 0.24f, 0f, 1f))
            : Color.Lerp(vividRuby, pearlCore, Math.Clamp(0.38f + 0.45f * d + 0.25f * wBoost + heat * 0.55f, 0f, 1f));

        float sizeScale = MathHelper.Lerp(0.50f, 1.44f, d) * scaleMult * (1f + 0.34f * Math.Min(1f, flash) + 0.48f * heat2);
        float depthOpacity = Math.Clamp(MathHelper.Lerp(0.46f, 1.0f, MathF.Sqrt(d)) * (1f + 0.32f * wBoost + 0.45f * heat), 0f, 1f);
        float breath = 0.86f + 0.26f * pulse + 0.22f * wBoost + 0.28f * heat;

        float nebulaDiam = (48f + 24f * pulse + 34f * flash + 64f * heat2) * sizeScale;
        sb.Draw(bloom, screenCenter, null, Emission(cosmicShadow, 0.55f * depthOpacity * (1f - heat * 0.5f)),
            0f, bloomOrig, (nebulaDiam * 1.52f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, screenCenter, null, Emission(baseTint, Math.Min(1f, (0.38f + 0.26f * pulse + 0.42f * flash + 0.45f * heat) * depthOpacity)),
            0f, bloomOrig, nebulaDiam / bloom.Width, SpriteEffects.None, 0f);

        if (heat > 0.06f)
        {
            sb.Draw(bloom, screenCenter, null, Emission(warmAmber, 0.72f * heat),
                0f, bloomOrig, (nebulaDiam * 0.82f) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(bloom, screenCenter, null, Emission(Color.White, 0.88f * heat2),
                0f, bloomOrig, (nebulaDiam * 0.46f) / bloom.Width, SpriteEffects.None, 0f);
        }

        if (d > 0.36f || flash > 0.08f || heat > 0.12f)
        {
            float ringStrength = Math.Clamp((d - 0.30f) / 0.70f + flash * 0.8f + heat * 0.9f, 0f, 1f);
            float tiltAngle = phase * 0.7f + time * ((d > 0.65f ? 0.45f : -0.32f) + heat * 2.8f);
            float ringDiam = (24f + 10f * pulse + 22f * flash + 20f * heat) * sizeScale;
            float ringRatio = 0.36f + 0.14f * MathF.Sin(time * (1.4f + heat * 4f) + phase);
            Vector2 ringScale = new(ringDiam / shock.Width, (ringDiam * ringRatio) / shock.Height);

            sb.Draw(shock, screenCenter, null, Emission(baseTint, 0.72f * ringStrength * depthOpacity),
                tiltAngle, shockOrig, ringScale * 1.08f, SpriteEffects.None, 0f);
            sb.Draw(shock, screenCenter, null, Emission(Color.Lerp(innerTint, Color.White, heat), (0.52f + 0.42f * heat) * ringStrength * depthOpacity),
                tiltAngle, shockOrig, ringScale * 0.94f, SpriteEffects.None, 0f);

            if (d > 0.62f)
            {
                float cTilt = MathF.Cos(tiltAngle), sTilt = MathF.Sin(tiltAngle);
                for (int m = 0; m < 2; m++)
                {
                    float orbA = time * (2.6f + m * 0.8f + heat * 5f) + phase + m * MathHelper.Pi;
                    Vector2 local = new(MathF.Cos(orbA) * ringDiam * 0.42f, MathF.Sin(orbA) * ringDiam * 0.42f * ringRatio);
                    Vector2 motePos = screenCenter + new Vector2(local.X * cTilt - local.Y * sTilt, local.X * sTilt + local.Y * cTilt);
                    float moteSize = (4.4f + 2.4f * pulse + 3.5f * heat) * d;
                    sb.Draw(bloom, motePos, null, Emission(pearlCore, Math.Min(1f, (0.84f + 0.25f * heat) * depthOpacity)),
                        0f, bloomOrig, moteSize / bloom.Width, SpriteEffects.None, 0f);
                }
            }
        }

        sb.Draw(bloom, screenCenter, null, Surface(Color.Black, 0.54f * depthOpacity * (1f - heat * 0.65f)),
            0f, bloomOrig, (18f * sizeScale) / bloom.Width, SpriteEffects.None, 0f);

        float diagSpan = (28f + 22f * pulse + 26f * flash + 48f * heat2) * sizeScale * breath;
        float diagThick = (3.4f + 2.0f * pulse + 2.2f * flash + 3.8f * heat) * sizeScale;
        float diagRotOffset = MathF.Sin(time * 0.9f + phase) * 0.08f + heat * 0.35f;

        for (int k = 0; k < 2; k++)
        {
            float ang = MathHelper.PiOver4 + k * MathHelper.PiOver2 + diagRotOffset;
            sb.Draw(diamond, screenCenter, null, Emission(baseTint, Math.Min(1f, (0.72f + 0.28f * heat) * depthOpacity)),
                ang, diamOrig, new Vector2(diagSpan / diamond.Width, (diagThick * 1.45f) / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, screenCenter, null, Emission(Color.Lerp(innerTint, Color.White, heat), Math.Min(1f, (0.58f + 0.42f * heat) * depthOpacity)),
                ang, diamOrig, new Vector2((diagSpan * 0.78f) / diamond.Width, (diagThick * 0.56f) / diamond.Height), SpriteEffects.None, 0f);
        }

        float mainSpan = (58f + 50f * pulse + 58f * flash + 92f * heat2) * sizeScale * breath;
        float mainThick = (7.0f + 3.8f * pulse + 5.0f * flash + 6.5f * heat) * sizeScale;

        for (int axis = 0; axis < 2; axis++)
        {
            float ang = axis * MathHelper.PiOver2;
            float axisLen = axis == 1 ? mainSpan * (1.06f + 0.14f * d) : mainSpan;

            sb.Draw(starRay, screenCenter, null, Emission(baseTint, Math.Min(1f, (0.94f + 0.25f * flash) * depthOpacity)),
                ang, rayOrig, new Vector2(axisLen / starRay.Width, (mainThick * 1.42f) / starRay.Height), SpriteEffects.None, 0f);
            sb.Draw(starRay, screenCenter, null, Emission(innerTint, Math.Min(1f, (0.88f + 0.30f * flash) * depthOpacity)),
                ang, rayOrig, new Vector2((axisLen * 0.84f) / starRay.Width, (mainThick * 0.62f) / starRay.Height), SpriteEffects.None, 0f);
            if (d > 0.38f || lit || wBoost > 0.2f || heat > 0.10f)
            {
                sb.Draw(starRay, screenCenter, null, Emission(Color.White, Math.Min(1f, (0.76f + 0.28f * d2 + 0.30f * flash + 0.45f * heat) * depthOpacity)),
                    ang, rayOrig, new Vector2((axisLen * MathHelper.Lerp(0.50f, 0.78f, heat)) / starRay.Width, (mainThick * MathHelper.Lerp(0.26f, 0.44f, heat)) / starRay.Height), SpriteEffects.None, 0f);
            }
        }

        if (heat > 0.32f)
        {
            float flareT = (heat - 0.32f) / 0.68f;
            DrawSharpCrossFlare(
                screenPos: screenCenter,
                forwardRotation: phase + time * 1.4f,
                progress: 0.15f,
                maxLengthPx: MathHelper.Lerp(45f, 165f, flareT) * scaleMult,
                maxThicknessPx: MathHelper.Lerp(4f, 13f, flareT) * scaleMult,
                darkColor: new Color(24, 2, 8),
                glowColor: Color.Lerp(vividRuby, warmAmber, flareT),
                coreColor: Color.White,
                opacity: flareT * 0.92f,
                crossRatio: 0.75f
            );
        }

        float coreDiam = (8.8f + 4.8f * pulse + 8.5f * flash + 14f * heat2) * MathHelper.Lerp(0.72f, 1.24f, d) * scaleMult;
        sb.Draw(bloom, screenCenter, null, Emission(Color.Lerp(lit ? pearlCore : innerTint, Color.White, heat), 1.0f * depthOpacity),
            0f, bloomOrig, (coreDiam * (1.68f + 0.65f * heat)) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, screenCenter, null, Emission(Color.White, Math.Min(1f, (0.90f + 0.10f * d + 0.25f * heat) * depthOpacity)),
            0f, bloomOrig, (coreDiam * (1f + 0.38f * heat)) / bloom.Width, SpriteEffects.None, 0f);
    }

    // =========================================================================
    // 6. DYNAMIC ATMOSPHERIC LIGHTING: COLOR POOLS + GLOW PULSATIONS
    // =========================================================================

    internal static void DrawMinaCosmicAtmosphereLighting(
        SpriteBatch sb,
        Vector2 coreWorld,
        int ageTicks,
        float intensity)
    {
        if (Main.dedServ || intensity <= 0.01f)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Vector2 origin = coreWorld - Main.screenPosition;
        float span = (new Vector2(Main.screenWidth, Main.screenHeight) / Main.GameViewMatrix.Zoom).Length();

        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Vector2 bloomOrig = bloom.Size() * 0.5f;
        Vector2 shockOrig = shock.Size() * 0.5f;

        Color deepSapphire = new(34, 92, 235);
        Color vividRuby = new(246, 22, 58);
        Color warmAmber = new(255, 168, 96);

        for (int z = 0; z < 4; z++)
        {
            float zAng = z * MathHelper.PiOver2 + 0.42f + time * (z % 2 == 0 ? 0.14f : -0.11f);
            float zBreath = 0.45f + 0.55f * (0.5f + 0.5f * MathF.Sin(time * (1.2f + z * 0.35f) + z * 1.8f));
            Vector2 poolPos = origin + zAng.ToRotationVector2() * (span * 0.28f);
            Color poolCol = (z % 2 == 0) ? vividRuby : deepSapphire;
            sb.Draw(bloom, poolPos, null, Emission(poolCol, 0.17f * zBreath * intensity),
                0f, bloomOrig, (span * 0.62f) / bloom.Width, SpriteEffects.None, 0f);
        }

        // Keep the traveling pulse separate from the rim-anchored shaft pass.
        const float wavePeriod = 132f;
        float waveT = (ageTicks % wavePeriod) / wavePeriod;
        if (waveT > 0.01f && waveT < 0.85f)
        {
            float wNorm = waveT / 0.85f;
            float wEase = 1f - MathF.Pow(1f - wNorm, 1.85f);
            float wFade = MathF.Sin(wNorm * MathHelper.Pi) * (1f - wNorm * 0.35f) * intensity;
            float waveDiam = MathHelper.Lerp(120f, span * 1.45f, wEase);

            sb.Draw(shock, origin, null, Emission(vividRuby, 0.32f * wFade),
                time * 0.4f, shockOrig, (waveDiam * 1.04f) / shock.Width, SpriteEffects.None, 0f);
            sb.Draw(shock, origin, null, Emission(warmAmber, 0.24f * wFade),
                -time * 0.5f, shockOrig, waveDiam / shock.Width, SpriteEffects.None, 0f);
        }
    }

    internal static float EvaluateCosmicLightWave(int ageTicks, float distFromCorePx, float screenSpanPx)
    {
        const float wavePeriod = 132f;
        float waveT = (ageTicks % wavePeriod) / wavePeriod;
        if (waveT <= 0.01f || waveT >= 0.85f) return 0f;

        float wNorm = waveT / 0.85f;
        float wEase = 1f - MathF.Pow(1f - wNorm, 1.85f);
        float waveRadius = MathHelper.Lerp(60f, screenSpanPx * 0.725f, wEase);
        float delta = MathF.Abs(distFromCorePx - waveRadius);
        float band = Math.Clamp(1f - delta / 190f, 0f, 1f);
        return band * band * MathF.Sin(wNorm * MathHelper.Pi);
    }

    // =========================================================================
    // 7. COLLAPSING-STAR SUPERNOVA: HALF-SCREEN CROSSFLARE -> SNAP IMPLOSION -> COSMIC DETONATION!
    // =========================================================================

    internal static void DrawMinaStarCollapsePreExplosion(
        SpriteBatch sb,
        Vector2 coreWorld,
        float preProgress,
        Matrix transformMatrix)
    {
        if (Main.dedServ || preProgress <= 0f || preProgress >= 1f)
            return;

        float t = Math.Clamp(preProgress, 0f, 1f);
        float time = Main.GlobalTimeWrappedHourly;
        Vector2 origin = coreWorld - Main.screenPosition;
        float screenSpan = (new Vector2(Main.screenWidth, Main.screenHeight) / Main.GameViewMatrix.Zoom).Length();
        float halfScreenLen = Math.Clamp(screenSpan * 0.56f, 640f, 1450f);

        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D starRay = PointedStarRay;
        Vector2 bloomOrig = bloom.Size() * 0.5f;
        Vector2 shockOrig = shock.Size() * 0.5f;
        Vector2 starOrig = starRay.Size() * 0.5f;

        Color obsidian = new(10, 1, 6);
        Color ruby = new(248, 18, 52);
        Color solarGold = new(255, 202, 108);
        Color cosmicCyan = new(92, 218, 255);
        Color whiteHot = new(255, 250, 252);

        const float split = 0.72f;
        bool snappingIn = t >= split;

        float flareFactor;
        float implosionT = 0f;
        if (!snappingIn)
        {
            float swellT = t / split;
            flareFactor = MathHelper.SmoothStep(0.08f, 1.0f, MathF.Pow(swellT, 0.78f));
        }
        else
        {
            implosionT = (t - split) / (1f - split);
            flareFactor = MathF.Pow(1f - implosionT, 3.1f);
        }

        DrawAccretionVortex(
            worldCenter: coreWorld,
            diameterPx: MathHelper.Lerp(180f, 440f, flareFactor),
            intensity: snappingIn ? MathHelper.Lerp(1.65f, 0.45f, implosionT) : MathHelper.Lerp(0.55f, 1.65f, t / split),
            suctionSpeed: snappingIn ? 14.5f : (4.5f + 7.5f * (t / split)),
            darkColor: obsidian,
            primaryColor: ruby,
            coreColor: whiteHot,
            transformMatrix: transformMatrix
        );

        DrawUniverseCollapse(
            worldCenter: coreWorld,
            diameterPx: snappingIn ? MathHelper.Lerp(420f, 75f, implosionT * implosionT) : MathHelper.Lerp(130f, 420f, flareFactor),
            phase: snappingIn ? MathHelper.Lerp(0.32f, 0.50f, implosionT) : MathHelper.Lerp(0.04f, 0.32f, t / split),
            stageScale: snappingIn ? MathHelper.Lerp(1.35f, 0.75f, implosionT) : (0.95f + 0.45f * flareFactor),
            tint: Color.Lerp(ruby, whiteHot, snappingIn ? implosionT : flareFactor * 0.55f),
            transformMatrix: transformMatrix
        );

        DrawSapphireRays(
            sb, origin,
            diameterPx: Math.Max(48f, halfScreenLen * 1.15f * flareFactor),
            rotation: time * (snappingIn ? 5.2f : 1.9f),
            outerColor: new Color(22, 10, 62),
            innerColor: ruby,
            coreColor: solarGold,
            intensity: Math.Clamp(0.45f + 1.35f * flareFactor, 0f, 1.85f),
            rayDensity: 1.45f,
            coreRadius: 0.12f,
            transformMatrix: transformMatrix
        );

        float gyroR = snappingIn ? MathHelper.Lerp(260f, 14f, implosionT * implosionT) : MathHelper.Lerp(95f, 260f, flareFactor);
        Draw3DGyroscopeQuad(
            sb, SeraphicRuneRing, coreWorld,
            radiusPx: gyroR,
            spinZ: time * (snappingIn ? 7.5f : 2.8f),
            pitchX: 0.65f + time * 1.1f,
            yawY: MathF.Sin(time * 2.2f) * 0.75f,
            rollAfterZ: time * 0.6f,
            tint: Color.Lerp(ruby, cosmicCyan, 0.35f) * (0.85f * Math.Max(0.25f, flareFactor)),
            additive: true, transformMatrix: transformMatrix, passes: 2
        );

        float curLen = Math.Max(18f, halfScreenLen * flareFactor);
        float curThick = Math.Max(3.5f, (snappingIn ? 52f : 44f) * MathF.Sqrt(Math.Max(0.01f, flareFactor)));
        float flareAlpha = snappingIn ? Math.Clamp(1.15f - implosionT * 0.35f, 0.35f, 1f) : Math.Clamp(0.35f + flareFactor * 0.75f, 0f, 1f);

        sb.Draw(bloom, origin, null, Emission(ruby, 0.55f * flareFactor),
            0f, bloomOrig, (curLen * 0.52f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, origin, null, Emission(cosmicCyan, 0.28f * flareFactor),
            0f, bloomOrig, (curLen * 0.38f) / bloom.Width, SpriteEffects.None, 0f);

        for (int axis = 0; axis < 2; axis++)
        {
            float ang = axis * MathHelper.PiOver2;
            float spanAxis = axis == 0 ? curLen * 1.12f : curLen * 0.96f;
            sb.Draw(starRay, origin, null, Emission(ruby, 0.94f * flareAlpha),
                ang, starOrig, new Vector2(spanAxis / starRay.Width, (curThick * 1.45f) / starRay.Height), SpriteEffects.None, 0f);
            sb.Draw(starRay, origin, null, Emission(solarGold, 0.90f * flareAlpha),
                ang, starOrig, new Vector2((spanAxis * 0.84f) / starRay.Width, (curThick * 0.76f) / starRay.Height), SpriteEffects.None, 0f);
            sb.Draw(starRay, origin, null, Emission(whiteHot, 1.0f * flareAlpha),
                ang, starOrig, new Vector2((spanAxis * 0.68f) / starRay.Width, (curThick * 0.36f) / starRay.Height), SpriteEffects.None, 0f);
        }

        DrawSharpCrossFlare(
            screenPos: origin,
            forwardRotation: MathHelper.PiOver4,
            progress: 0.14f,
            maxLengthPx: curLen * 0.68f,
            maxThicknessPx: curThick * 0.58f,
            darkColor: obsidian,
            glowColor: cosmicCyan,
            coreColor: whiteHot,
            opacity: flareAlpha * 0.88f,
            crossRatio: 0.92f
        );

        if (snappingIn)
        {
            DrawVortexSuctionArms(
                sb, origin, time * 11f, armCount: 10,
                outerRadiusPx: MathHelper.Lerp(halfScreenLen * 0.55f, 22f, implosionT),
                innerRadiusPx: 6f, twistRadians: 3.4f, maxThicknessPx: 9.5f * (1f - implosionT * 0.4f),
                darkColor: obsidian, glowColor: ruby, coreColor: whiteHot, opacity: 0.95f
            );

            for (int r = 0; r < 2; r++)
            {
                float rt = Math.Clamp(implosionT * 1.25f - r * 0.18f, 0f, 1f);
                float ringD = MathHelper.Lerp(halfScreenLen * 0.85f, 14f, rt * rt);
                sb.Draw(shock, origin, null, Emission(r == 0 ? whiteHot : cosmicCyan, 0.92f * MathF.Sin(rt * MathHelper.Pi)),
                    time * 4f + r, shockOrig, ringD / shock.Width, SpriteEffects.None, 0f);
            }

            float pinch = MathHelper.SmoothStep(0f, 1f, Math.Clamp((implosionT - 0.55f) / 0.45f, 0f, 1f));
            if (pinch > 0.02f)
            {
                float coreD = MathHelper.Lerp(68f, 22f, pinch);
                sb.Draw(bloom, origin, null, Surface(Color.Black, 0.98f * pinch),
                    0f, bloomOrig, (coreD * 1.4f) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(shock, origin, null, Emission(whiteHot, 1.0f * pinch),
                    0f, shockOrig, (coreD * 1.35f) / shock.Width, SpriteEffects.None, 0f);
                sb.Draw(bloom, origin, null, Emission(whiteHot, 1.0f * pinch),
                    0f, bloomOrig, (coreD * 0.65f) / bloom.Width, SpriteEffects.None, 0f);
            }
        }
    }

    internal static void DrawMinaStarCollapseSupernova(
        SpriteBatch sb,
        Vector2 coreWorld,
        float blastProgress,
        float seed,
        Matrix transformMatrix)
    {
        if (Main.dedServ || blastProgress < 0f || blastProgress >= 1f)
            return;

        float p = Math.Clamp(blastProgress, 0f, 1f);
        float time = Main.GlobalTimeWrappedHourly;
        Vector2 origin = coreWorld - Main.screenPosition;
        float screenSpan = (new Vector2(Main.screenWidth, Main.screenHeight) / Main.GameViewMatrix.Zoom).Length();

        float burstEase = 1f - MathF.Pow(1f - Math.Clamp(p / 0.34f, 0f, 1f), 3.2f);
        float fade = MathF.Pow(1f - p, 1.18f);
        float earlyFlash = Math.Clamp(1f - p * 3.2f, 0f, 1f);
        if (fade <= 0.008f) return;

        Color obsidian = new(8, 1, 10);
        Color deepCrimson = new(142, 8, 36);
        Color arterialRuby = new(252, 20, 56);
        Color solarGold = new(255, 206, 98);
        Color cosmicCyan = new(78, 214, 255);
        Color royalViolet = new(168, 52, 255);
        Color whiteHot = new(255, 250, 252);

        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D starRay = PointedStarRay;
        Vector2 bloomOrig = bloom.Size() * 0.5f;
        Vector2 shockOrig = shock.Size() * 0.5f;
        Vector2 starOrig = starRay.Size() * 0.5f;

        DrawUniverseCollapse(
            worldCenter: coreWorld,
            diameterPx: MathHelper.Lerp(260f, screenSpan * 1.38f, burstEase),
            phase: MathHelper.Lerp(0.50f, 0.99f, p),
            stageScale: 1.92f,
            tint: Color.Lerp(whiteHot, arterialRuby, p * 0.65f) * fade,
            transformMatrix: transformMatrix
        );

        for (int r = 0; r < 2; r++)
        {
            DrawDimensionalTear(
                worldCenter: coreWorld,
                rotation: r * MathHelper.PiOver2 + 0.14f,
                lengthPx: MathHelper.Lerp(240f, screenSpan * 0.82f, burstEase),
                widthPx: MathHelper.Lerp(145f, 34f, p) * fade,
                openProgress: fade,
                seed: seed + r * 4.7f,
                abyssColor: obsidian,
                nebulaColor: r == 0 ? arterialRuby : royalViolet,
                rimColor: r == 0 ? solarGold : cosmicCyan,
                intensity: 1.65f * fade,
                transformMatrix: transformMatrix
            );
        }

        DrawAccretionVortex(
            worldCenter: coreWorld,
            diameterPx: MathHelper.Lerp(220f, screenSpan * 0.85f, burstEase),
            intensity: 1.70f * fade,
            suctionSpeed: -7.5f,
            darkColor: obsidian,
            primaryColor: arterialRuby,
            coreColor: solarGold,
            transformMatrix: transformMatrix
        );

        DrawSapphireRays(
            sb, origin,
            diameterPx: MathHelper.Lerp(320f, screenSpan * 1.95f, burstEase),
            rotation: time * 1.35f + seed,
            outerColor: deepCrimson,
            innerColor: arterialRuby,
            coreColor: whiteHot,
            intensity: 1.95f * fade,
            rayDensity: 1.85f,
            coreRadius: 0.12f,
            transformMatrix: transformMatrix
        );
        DrawSapphireRays(
            sb, origin,
            diameterPx: MathHelper.Lerp(260f, screenSpan * 1.55f, burstEase),
            rotation: -time * 1.85f - seed,
            outerColor: royalViolet,
            innerColor: cosmicCyan,
            coreColor: whiteHot,
            intensity: 1.35f * fade,
            rayDensity: 1.55f,
            coreRadius: 0.15f,
            transformMatrix: transformMatrix
        );
        DrawSapphireRays(
            sb, origin,
            diameterPx: MathHelper.Lerp(180f, screenSpan * 1.15f, burstEase),
            rotation: time * 2.6f,
            outerColor: arterialRuby,
            innerColor: solarGold,
            coreColor: whiteHot,
            intensity: 1.45f * (0.45f + 0.55f * earlyFlash) * fade,
            rayDensity: 2.10f,
            coreRadius: 0.10f,
            transformMatrix: transformMatrix
        );

        for (int g = 0; g < 8; g++)
        {
            float gAng = g * MathHelper.PiOver4 + 0.20f + p * (g % 2 == 0 ? 0.18f : -0.18f);
            DrawGodRayPillar(
                worldBasePos: coreWorld,
                heightPx: MathHelper.Lerp(260f, screenSpan * 0.95f, burstEase),
                baseWidthPx: MathHelper.Lerp(165f, 48f, p) * fade,
                directionAngle: gAng,
                spreadAngle: 0.34f,
                rayDensity: 14f,
                darkColor: obsidian,
                primaryColor: g % 2 == 0 ? arterialRuby : (g % 4 == 1 ? cosmicCyan : solarGold),
                coreColor: whiteHot,
                intensity: 1.15f * fade,
                transformMatrix: transformMatrix
            );
        }

        float shellR = MathHelper.Lerp(90f, screenSpan * 0.46f, burstEase);
        Draw3DGyroscopeQuad(
            sb, SeraphicRuneRing, coreWorld,
            radiusPx: shellR,
            spinZ: time * 2.4f, pitchX: 0.92f + p * 0.8f, yawY: 0.45f, rollAfterZ: 0.32f,
            tint: solarGold * (0.85f * fade), additive: true, transformMatrix: transformMatrix, passes: 2
        );
        Draw3DGyroscopeQuad(
            sb, DemonicRuneRing, coreWorld,
            radiusPx: shellR * 0.82f,
            spinZ: -time * 3.1f, pitchX: -0.68f, yawY: 0.88f + p * 0.9f, rollAfterZ: -0.54f,
            tint: arterialRuby * (0.90f * fade), additive: true, transformMatrix: transformMatrix, passes: 1
        );
        Draw3DGyroscopeQuad(
            sb, SoftVortexSwirl, coreWorld,
            radiusPx: shellR * 1.18f,
            spinZ: time * 3.8f, pitchX: 1.18f, yawY: -0.35f, rollAfterZ: 0.18f,
            tint: cosmicCyan * (0.58f * fade), additive: true, transformMatrix: transformMatrix, passes: 1
        );

        DrawSeraphicRiftSlash(
            screenCenter: origin, rotation: 0f, progress: p,
            lengthPx: screenSpan * 1.25f, thicknessPx: 145f * fade,
            darkColor: obsidian, primaryColor: arterialRuby, secondaryColor: solarGold, coreColor: whiteHot,
            intensity: 1.55f * fade
        );
        DrawSeraphicRiftSlash(
            screenCenter: origin, rotation: MathHelper.PiOver2, progress: p,
            lengthPx: screenSpan * 1.08f, thicknessPx: 120f * fade,
            darkColor: obsidian, primaryColor: cosmicCyan, secondaryColor: royalViolet, coreColor: whiteHot,
            intensity: 1.35f * fade
        );

        ReadOnlySpan<Color> waveCols = [whiteHot, arterialRuby, solarGold, cosmicCyan, royalViolet];
        for (int w = 0; w < 5; w++)
        {
            float delay = w * 0.055f;
            float wt = Math.Clamp((p - delay) / (1f - delay), 0f, 1f);
            if (wt <= 0f || wt >= 1f) continue;

            float wEase = 1f - MathF.Pow(1f - wt, 2.5f);
            float wFade = MathF.Pow(1f - wt, 1.32f);
            float diam = MathHelper.Lerp(60f, screenSpan * (1.58f - w * 0.11f), wEase);
            float ratio = w % 2 == 0 ? 1.0f : (0.72f + 0.22f * wEase);
            float wRot = w * 0.55f + time * (w % 2 == 0 ? 0.8f : -0.9f);

            sb.Draw(shock, origin, null, Surface(obsidian, 0.55f * wFade),
                wRot, shockOrig, new Vector2((diam * 1.06f) / shock.Width, (diam * ratio * 1.06f) / shock.Height), SpriteEffects.None, 0f);
            sb.Draw(shock, origin, null, Emission(waveCols[w], 0.96f * wFade),
                wRot, shockOrig, new Vector2(diam / shock.Width, (diam * ratio) / shock.Height), SpriteEffects.None, 0f);
            sb.Draw(shock, origin, null, Emission(whiteHot, 0.68f * wFade),
                -wRot, shockOrig, new Vector2((diam * 0.94f) / shock.Width, (diam * ratio * 0.94f) / shock.Height), SpriteEffects.None, 0f);
        }

        if (p < 0.72f)
        {
            float boltFade = 1f - p / 0.72f;
            float snap = MathF.Floor(time * 28f);
            DrawSphericalLightningCage(
                sb, origin, MathHelper.Lerp(55f, 340f, burstEase), time * 6.5f, seed,
                frontHalf: true, darkColor: obsidian, glowColor: arterialRuby, coreColor: whiteHot,
                arcCount: 8, opacity: boltFade, thicknessPx: 3.8f
            );

            for (int b = 0; b < 10; b++)
            {
                float bAng = b * (MathHelper.TwoPi / 10f) + MathF.Sin(snap * 1.7f + b) * 0.14f;
                float bLen = MathHelper.Lerp(140f, screenSpan * 0.62f, burstEase) * (0.76f + 0.24f * Hash01(b * 13.7f + seed));
                Vector2 bEnd = origin + bAng.ToRotationVector2() * bLen;

                DrawUltraHDLightning(
                    sb: sb,
                    startScreenPos: origin,
                    endScreenPos: bEnd,
                    seed: snap * 4.7f + b * 23.1f + seed,
                    thicknessPx: (b % 2 == 0 ? 5.8f : 3.6f) * boltFade,
                    maxDisplacementPx: 46f,
                    opacity: 0.95f * boltFade,
                    darkShadowColor: obsidian,
                    primaryGlowColor: b % 3 == 0 ? cosmicCyan : (b % 2 == 0 ? arterialRuby : solarGold),
                    coreColor: whiteHot,
                    spawnBranches: b % 2 == 0
                );
            }
        }

        sb.Draw(bloom, origin, null, Emission(arterialRuby, 0.88f * fade),
            0f, bloomOrig, (MathHelper.Lerp(260f, 680f, burstEase)) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, origin, null, Emission(whiteHot, 0.96f * earlyFlash + 0.35f * fade),
            0f, bloomOrig, (MathHelper.Lerp(160f, 440f, burstEase)) / bloom.Width, SpriteEffects.None, 0f);

        float finalCrossSpan = screenSpan * MathHelper.Lerp(0.85f, 1.35f, burstEase) * (1f - p * 0.35f);
        float finalCrossThick = MathHelper.Lerp(62f, 8f, p) * fade;
        for (int axis = 0; axis < 2; axis++)
        {
            float ang = axis * MathHelper.PiOver2;
            sb.Draw(starRay, origin, null, Emission(axis == 0 ? arterialRuby : cosmicCyan, 0.95f * fade),
                ang, starOrig, new Vector2(finalCrossSpan / starRay.Width, (finalCrossThick * 1.45f) / starRay.Height), SpriteEffects.None, 0f);
            sb.Draw(starRay, origin, null, Emission(whiteHot, 1.0f * fade),
                ang, starOrig, new Vector2((finalCrossSpan * 0.82f) / starRay.Width, (finalCrossThick * 0.45f) / starRay.Height), SpriteEffects.None, 0f);
        }

        DrawSharpCrossFlare(
            screenPos: origin,
            forwardRotation: MathHelper.PiOver4 + p * 0.35f,
            progress: p,
            maxLengthPx: screenSpan * 0.85f,
            maxThicknessPx: 38f * fade,
            darkColor: obsidian,
            glowColor: solarGold,
            coreColor: whiteHot,
            opacity: fade,
            crossRatio: 0.88f
        );
    }

}

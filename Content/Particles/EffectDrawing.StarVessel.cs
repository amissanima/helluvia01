#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.DepthProjection;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public readonly record struct ZeroAxiomRenderSnapshot(
        Vector2 WorldCenter,
        Vector2 TrackedTargetWorld,
        byte BossState,             // 0 = Intro, 1 = AttackWave, 2 = Intermission, 3 = VulnerableBreak
        float StateTimeSec,
        float ParryRatio01,         // 0..1 прогресс к пробою (0/10 -> 10/10)
        float VulnerableRatio01,    // 1..0 остаток окна уязвимости
        float RecoilFlash01,        // 0..1 импульс от полученного парирования
        float CastPulse01,          // 0..1 пульс в момент выстрела / спавна
        float BreakOpen01,          // 0 = собранный монолит, 1 = раскрытый чертёж в разрезе
        float VisualScale = 0.60f,  // Уменьшен на 40% по умолчанию (0.60x)
        bool IsPhase2Palette = false // Фаза 2: свап цветов (босс сапфировый/зелёный, игрок красный)
    );

    public readonly record struct AxiomPlasmaPalette(
        Color Dark,
        Color Mid,
        Color Hot,
        Color Edge)
    {
        public static AxiomPlasmaPalette Crimson { get; } = new(
            Dark: new Color(36, 4, 14),
            Mid: new Color(235, 22, 62),
            Hot: new Color(255, 198, 212),
            Edge: new Color(255, 86, 118)
        );

        public static AxiomPlasmaPalette DeepCrimsonWall { get; } = new(
            Dark: new Color(26, 3, 10),
            Mid: new Color(208, 18, 54),
            Hot: new Color(255, 172, 196),
            Edge: new Color(255, 76, 112)
        );

        public static AxiomPlasmaPalette SteppedRuby { get; } = new(
            Dark: new Color(38, 4, 16),
            Mid: new Color(248, 30, 74),
            Hot: new Color(255, 218, 228),
            Edge: new Color(255, 118, 148)
        );

        public static AxiomPlasmaPalette ImperialGold { get; } = new(
            Dark: new Color(54, 32, 4),
            Mid: new Color(255, 196, 54),
            Hot: new Color(255, 250, 218),
            Edge: new Color(255, 228, 128)
        );

        public static AxiomPlasmaPalette Sapphire { get; } = new(
            Dark: new Color(6, 18, 52),
            Mid: new Color(28, 136, 255),
            Hot: new Color(208, 246, 255),
            Edge: new Color(96, 198, 255)
        );

        public static AxiomPlasmaPalette Emerald { get; } = new(
            Dark: new Color(5, 38, 22),
            Mid: new Color(26, 232, 134),
            Hot: new Color(216, 255, 234),
            Edge: new Color(102, 255, 178)
        );
    }

    // Активная матрица прохода (гарантирует точное совпадение и в PostDrawTiles/UI, и внутри ScreenPostProcessSystem!)
    private static Matrix? _activeStarVesselTransform;
    private static Matrix ActiveStarVesselMatrix => _activeStarVesselTransform ?? Main.GameViewMatrix.TransformationMatrix;

    internal static void PushStarVesselTransform(Matrix transform) => _activeStarVesselTransform = transform;
    internal static void PopStarVesselTransform() => _activeStarVesselTransform = null;

    private static bool _checkedZeroAxiomFx;
    private static Effect? _zeroAxiomFx;

    private static bool _checkedAxiomPlasmaFx;
    private static Effect? _axiomPlasmaFx;

    private static BasicEffect? _axiomMeshEffect;

    private static readonly Vector3[] OctaVertices =
    [
        new(0f, -1.24f, 0f),
        new(0f,  1.24f, 0f),
        new( 1f, 0f, 0f),
        new(-1f, 0f, 0f),
        new(0f, 0f,  1f),
        new(0f, 0f, -1f)
    ];

    private static readonly (int A, int B, int C)[] OctaFaces =
    [
        (0, 4, 2), (0, 2, 5), (0, 5, 3), (0, 3, 4),
        (1, 2, 4), (1, 5, 2), (1, 3, 5), (1, 4, 3)
    ];

    private static readonly (int A, int B)[] OctaEdges =
    [
        (0, 2), (0, 3), (0, 4), (0, 5),
        (1, 2), (1, 3), (1, 4), (1, 5),
        (2, 4), (4, 3), (3, 5), (5, 2)
    ];

    private static readonly Vector3[] InnerTetraVertices =
    [
        new(0f, -1f, 0f),
        new(0.94f, 0.33f, 0f),
        new(-0.47f, 0.33f, 0.82f),
        new(-0.47f, 0.33f, -0.82f)
    ];

    private static readonly (int A, int B, int C)[] InnerTetraFaces =
    [
        (0, 1, 2), (0, 2, 3), (0, 3, 1), (1, 3, 2)
    ];

    private static readonly VertexPositionColor[] _axiomMeshScratch = new VertexPositionColor[96];

    private struct SortedTriFace
    {
        public Vector2 P0, P1, P2;
        public float DepthZ;
        public Color C0, C1, C2;
    }

    private static readonly SortedTriFace[] _faceSortScratch = new SortedTriFace[28];

    private static Effect? GetZeroAxiomCoreEffect()
    {
        if (!_checkedZeroAxiomFx)
        {
            _checkedZeroAxiomFx = true;
            const string path = "helluvia01/Content/Effects/ZeroAxiomCore";
            if (ModContent.FileExists(path + ".fxb"))
                _zeroAxiomFx = GetShader(path);
        }
        return _zeroAxiomFx is { IsDisposed: false } fx ? fx : null;
    }

    internal static Effect? GetAxiomPlasmaFillEffect()
    {
        if (!_checkedAxiomPlasmaFx)
        {
            _checkedAxiomPlasmaFx = true;
            const string path = "helluvia01/Content/Effects/AxiomPlasmaFill";
            if (ModContent.FileExists(path + ".fxb"))
                _axiomPlasmaFx = GetShader(path);
        }
        return _axiomPlasmaFx is { IsDisposed: false } fx ? fx : null;
    }

    private static BasicEffect EnsureAxiomMeshEffect(GraphicsDevice gd)
    {
        if (_axiomMeshEffect is { IsDisposed: false } fx && ReferenceEquals(fx.GraphicsDevice, gd))
            return fx;

        _axiomMeshEffect?.Dispose();
        _axiomMeshEffect = new BasicEffect(gd)
        {
            VertexColorEnabled = true,
            TextureEnabled = false,
            LightingEnabled = false
        };
        return _axiomMeshEffect;
    }

    internal static void ClearStarVesselGraphics()
    {
        _checkedZeroAxiomFx = false;
        _zeroAxiomFx = null;
        _checkedAxiomPlasmaFx = false;
        _axiomPlasmaFx = null;
        BasicEffect? meshFx = _axiomMeshEffect;
        _axiomMeshEffect = null;
        if (meshFx != null)
            Main.QueueMainThreadAction(meshFx.Dispose);
    }

    internal static void DrawCrispLine(SpriteBatch sb, Vector2 a, Vector2 b, float thickness, Color color)
    {
        Vector2 delta = b - a;
        float len = delta.Length();
        if (len <= 0.5f)
            return;

        Texture2D pixel = TextureAssets.MagicPixel.Value;
        sb.Draw(
            pixel,
            a,
            new Rectangle(0, 0, 1, 1),
            color,
            delta.ToRotation(),
            new Vector2(0f, 0.5f),
            new Vector2(len, thickness),
            SpriteEffects.None,
            0f
        );
    }

    internal static void DrawCrispRectOutline(SpriteBatch sb, Vector2 center, Vector2 halfSize, float rotation, float thickness, Color color)
    {
        Vector2 right = rotation.ToRotationVector2() * halfSize.X;
        Vector2 down = (rotation + MathHelper.PiOver2).ToRotationVector2() * halfSize.Y;

        Vector2 tl = center - right - down;
        Vector2 tr = center + right - down;
        Vector2 br = center + right + down;
        Vector2 bl = center - right + down;

        DrawCrispLine(sb, tl, tr, thickness, color);
        DrawCrispLine(sb, tr, br, thickness, color);
        DrawCrispLine(sb, br, bl, thickness, color);
        DrawCrispLine(sb, bl, tl, thickness, color);
    }

    internal static void DrawCrispCircleOutline(SpriteBatch sb, Vector2 center, float radius, int segments, float thickness, Color color)
    {
        if (radius <= 1f)
            return;

        Vector2 prev = center + new Vector2(radius, 0f);
        for (int i = 1; i <= segments; i++)
        {
            float ang = MathHelper.TwoPi * i / segments;
            Vector2 next = center + ang.ToRotationVector2() * radius;
            DrawCrispLine(sb, prev, next, thickness, color);
            prev = next;
        }
    }

    // =========================================================================
    // ПУЛЬСИРУЮЩАЯ БЕЛАЯ РЕШЁТКА НА ВЕСЬ ЭКРАН (0:06 И БАСОВЫЕ УДАРЫ)
    // =========================================================================

    public static void DrawWhitePulseGrid(SpriteBatch sb, Rectangle arenaWorldRect, float intensity01)
    {
        float pulse = Math.Clamp(intensity01, 0f, 1f);
        if (Main.dedServ || pulse <= 0.005f || arenaWorldRect.IsEmpty)
            return;

        Vector2 topLeft = new Vector2(arenaWorldRect.Left, arenaWorldRect.Top) - Main.screenPosition;
        float w = arenaWorldRect.Width;
        float h = arenaWorldRect.Height;
        float cell = 84f;

        // Чёткая белая чертёжная решётка + перекрёстные узлы
        Color lineCol = Emission(new Color(242, 248, 255), 0.72f * pulse);
        Color glowCol = Emission(new Color(205, 224, 255), 0.24f * pulse);
        float lineThick = 1.4f + pulse * 1.6f;

        for (float x = cell * 0.5f; x < w; x += cell)
        {
            Vector2 a = new(topLeft.X + x, topLeft.Y);
            Vector2 b = new(topLeft.X + x, topLeft.Y + h);
            DrawCrispLine(sb, a, b, lineThick + 3.2f, glowCol);
            DrawCrispLine(sb, a, b, lineThick, lineCol);
        }

        for (float y = cell * 0.5f; y < h; y += cell)
        {
            Vector2 a = new(topLeft.X, topLeft.Y + y);
            Vector2 b = new(topLeft.X + w, topLeft.Y + y);
            DrawCrispLine(sb, a, b, lineThick + 3.2f, glowCol);
            DrawCrispLine(sb, a, b, lineThick, lineCol);
        }

        // Короткая белая засветка периметра в пике удара
        if (pulse > 0.35f)
        {
            float rimA = (pulse - 0.35f) / 0.65f;
            DrawCrispRectOutline(sb, topLeft + new Vector2(w, h) * 0.5f, new Vector2(w, h) * 0.5f - new Vector2(6f), 0f, 6f * rimA, Emission(Color.White, 0.68f * rimA));
        }
    }

    // =========================================================================
    // ПЛАЗМЕННЫЕ ЗАЛИВКИ (AxiomPlasmaFill.fxb) И БАТЧ ИГЛ (PlasmaNeedleBatch)
    // =========================================================================

    public static void DrawAxiomPlasmaRect(
        SpriteBatch sb,
        Vector2 screenCenter,
        Vector2 halfSizePx,
        float rotation,
        in AxiomPlasmaPalette palette,
        float seed,
        float pulse01 = 0f,
        float alpha = 1f,
        bool parryChevronMode = false)
    {
        if (Main.dedServ || alpha <= 0.01f || halfSizePx.X <= 0.5f || halfSizePx.Y <= 0.5f)
            return;

        Vector2 fullSize = halfSizePx * 2f;
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Texture2D bloom = SoftBloomCircle;
        Matrix activeMat = ActiveStarVesselMatrix;

        sb.Draw(
            bloom,
            screenCenter,
            null,
            Emission(palette.Mid, (0.18f + 0.14f * pulse01) * alpha),
            rotation,
            bloom.Size() * 0.5f,
            new Vector2((fullSize.X + 34f) / bloom.Width, (fullSize.Y + 34f) / bloom.Height),
            SpriteEffects.None,
            0f
        );

        Effect? fx = GetAxiomPlasmaFillEffect();
        if (fx != null)
        {
            fx.CurrentTechnique = fx.Techniques["PlasmaPanel"];
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uSizePx"]?.SetValue(fullSize);
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uPulse"]?.SetValue(Math.Clamp(pulse01, 0f, 1f));
            fx.Parameters["uAlpha"]?.SetValue(Math.Clamp(alpha, 0f, 1f));
            fx.Parameters["uParryMode"]?.SetValue(parryChevronMode ? 1f : 0f);
            fx.Parameters["uColorDark"]?.SetValue(palette.Dark.ToVector3());
            fx.Parameters["uColorMid"]?.SetValue(palette.Mid.ToVector3());
            fx.Parameters["uColorHot"]?.SetValue(palette.Hot.ToVector3());
            fx.Parameters["uColorEdge"]?.SetValue(palette.Edge.ToVector3());

            sb.End();
            sb.Begin(
                SpriteSortMode.Immediate,
                BlendState.AlphaBlend,
                SamplerState.LinearClamp,
                DepthStencilState.None,
                RasterizerState.CullNone,
                fx,
                activeMat
            );
            sb.Draw(
                pixel,
                screenCenter,
                null,
                Color.White,
                rotation,
                pixel.Size() * 0.5f,
                fullSize / pixel.Size(),
                SpriteEffects.None,
                0f
            );
            sb.End();
            sb.Begin(
                SpriteSortMode.Deferred,
                BlendState.AlphaBlend,
                SamplerState.LinearClamp,
                DepthStencilState.None,
                Main.Rasterizer,
                null,
                activeMat
            );
        }
        else
        {
            float time = Main.GlobalTimeWrappedHourly;
            float shimmer = 0.72f + 0.28f * MathF.Sin(time * 5.2f + seed * 3.1f);
            sb.Draw(pixel, screenCenter, null, Surface(palette.Dark, 0.92f * alpha),
                rotation, pixel.Size() * 0.5f, fullSize / pixel.Size(), SpriteEffects.None, 0f);
            sb.Draw(pixel, screenCenter, null, Emission(palette.Mid, (0.34f * shimmer + 0.16f * pulse01) * alpha),
                rotation, pixel.Size() * 0.5f, (fullSize * new Vector2(0.76f, 0.94f)) / pixel.Size(), SpriteEffects.None, 0f);
            sb.Draw(pixel, screenCenter, null, Emission(palette.Hot, (0.28f * shimmer) * alpha),
                rotation, pixel.Size() * 0.5f, (fullSize * new Vector2(0.24f, 0.90f)) / pixel.Size(), SpriteEffects.None, 0f);
            DrawCrispRectOutline(sb, screenCenter, halfSizePx, rotation, 2.2f, Emission(palette.Edge, 0.96f * alpha));
        }

        // Тонкие плазменные искры энергии с кромок
        float t = Main.GlobalTimeWrappedHourly;
        Vector2 axisX = rotation.ToRotationVector2();
        Vector2 axisY = (rotation + MathHelper.PiOver2).ToRotationVector2();
        int sparkCount = fullSize.Y > 220f ? 3 : 2;
        Texture2D diamond = SoftSharpDiamond;
        Vector2 dOrig = diamond.Size() * 0.5f;

        for (int i = 0; i < sparkCount; i++)
        {
            float cyc = (t * 0.95f + seed * 0.37f + i * 0.41f) % 1f;
            float fade = MathF.Sin(cyc * MathHelper.Pi);
            float side = ((i + (int)seed) % 2 == 0) ? 1f : -1f;
            float along = (Hash01(seed * 7.3f + i * 19.1f) * 2f - 1f) * (halfSizePx.Y * 0.82f);
            float drift = (halfSizePx.X + 3f + cyc * 14f) * side;
            Vector2 spPos = screenCenter + axisX * drift + axisY * along;

            sb.Draw(diamond, spPos, null, Emission(palette.Hot, 0.65f * fade * alpha),
                rotation, dOrig, new Vector2(7f / diamond.Width, 2.4f / diamond.Height), SpriteEffects.None, 0f);
        }
    }

    public static void DrawAxiomPlasmaRing(
        SpriteBatch sb,
        Vector2 screenCenter,
        float outerRadiusPx,
        float innerRadiusPx,
        in AxiomPlasmaPalette palette,
        float seed,
        float pulse01 = 0f,
        float alpha = 1f)
    {
        if (Main.dedServ || alpha <= 0.01f || outerRadiusPx <= 4f)
            return;

        float innerRatio = Math.Clamp(innerRadiusPx / Math.Max(1f, outerRadiusPx), 0.08f, 0.88f);
        Effect? fx = GetAxiomPlasmaFillEffect();
        Matrix activeMat = ActiveStarVesselMatrix;

        if (fx != null)
        {
            float quadDiam = (outerRadiusPx / 0.92f) * 2f;
            Texture2D pixel = TextureAssets.MagicPixel.Value;

            fx.CurrentTechnique = fx.Techniques["PlasmaRing"];
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uSizePx"]?.SetValue(new Vector2(quadDiam, quadDiam));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uPulse"]?.SetValue(Math.Clamp(pulse01, 0f, 1f));
            fx.Parameters["uInnerRatio"]?.SetValue(innerRatio);
            fx.Parameters["uAlpha"]?.SetValue(Math.Clamp(alpha, 0f, 1f));
            fx.Parameters["uColorDark"]?.SetValue(palette.Dark.ToVector3());
            fx.Parameters["uColorMid"]?.SetValue(palette.Mid.ToVector3());
            fx.Parameters["uColorHot"]?.SetValue(palette.Hot.ToVector3());
            fx.Parameters["uColorEdge"]?.SetValue(palette.Edge.ToVector3());

            sb.End();
            sb.Begin(
                SpriteSortMode.Immediate,
                BlendState.AlphaBlend,
                SamplerState.LinearClamp,
                DepthStencilState.None,
                RasterizerState.CullNone,
                fx,
                activeMat
            );
            sb.Draw(
                pixel,
                screenCenter,
                null,
                Color.White,
                0f,
                pixel.Size() * 0.5f,
                new Vector2(quadDiam) / pixel.Size(),
                SpriteEffects.None,
                0f
            );
            sb.End();
            sb.Begin(
                SpriteSortMode.Deferred,
                BlendState.AlphaBlend,
                SamplerState.LinearClamp,
                DepthStencilState.None,
                Main.Rasterizer,
                null,
                activeMat
            );
            return;
        }

        DrawCrispCircleOutline(sb, screenCenter, outerRadiusPx, 40, 4.5f, Emission(palette.Mid, alpha * 0.45f));
        DrawCrispCircleOutline(sb, screenCenter, outerRadiusPx, 40, 2.2f, Emission(palette.Edge, alpha));
        if (innerRadiusPx > 2f)
            DrawCrispCircleOutline(sb, screenCenter, innerRadiusPx, 36, 2.0f, Emission(palette.Hot, alpha * 0.92f));
    }

    /// <summary>
    /// Запускает GPU-батч для ВСЕХ скульптурных плазменных игл (красных, белых и золотых) с поддержкой локального PixelSort.
    /// </summary>
    internal static bool BeginAxiomNeedleBatch(SpriteBatch sb, float localNeedleSort01, bool phase2Palette = false)
    {
        Effect? fx = GetAxiomPlasmaFillEffect();
        if (fx == null)
            return false;

        EffectTechnique? tech = fx.Techniques["PlasmaNeedleBatch"];
        if (tech == null)
            return false;

        fx.CurrentTechnique = tech;
        fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
        fx.Parameters["uNeedleSort"]?.SetValue(Math.Clamp(localNeedleSort01, 0f, 1f));
        fx.Parameters["uPhase2Mode"]?.SetValue(phase2Palette ? 1f : 0f);

        sb.End();
        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            fx,
            ActiveStarVesselMatrix
        );
        return true;
    }

    internal static void EndAxiomNeedleBatch(SpriteBatch sb, bool usedShader)
    {
        if (!usedShader)
            return;

        sb.End();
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

    /// <summary>
    /// Рисует полноценную скульптурную кристаллическую иглу (НЕ треугольник!):
    /// colorMode: 0 = Crimson Plasma, 1 = Pristine White, 2 = Imperial Gold (Parryable).
    /// </summary>
    public static void DrawAxiomSculptedNeedle(
        SpriteBatch sb,
        Vector2 worldCenter,
        float rotation,
        float lengthPx,
        float widthPx,
        byte colorMode,
        float heat01,
        float seed01,
        float alpha = 1f,
        bool shaderBatchActive = false,
        bool phase2Palette = false)
    {
        if (Main.dedServ || alpha <= 0.01f)
            return;

        Vector2 pos = worldCenter - Main.screenPosition;

        if (shaderBatchActive)
        {
            Texture2D pixel = TextureAssets.MagicPixel.Value;
            byte modeByte = colorMode switch
            {
                1 => (byte)85,  // Secondary (White / Emerald)
                2 => (byte)170, // Gold (Parryable)
                3 => (byte)255, // Radiant Life-Green (Healing Parryable +8% HP)
                _ => (byte)0    // Primary (Crimson / Sapphire)
            };
            Color encoded = new(
                (byte)Math.Clamp((int)(heat01 * 255f), 0, 255),
                modeByte,
                (byte)Math.Clamp((int)((seed01 % 1f) * 255f), 0, 255),
                (byte)Math.Clamp((int)(alpha * 255f), 0, 255)
            );
            Vector2 quadSize = new(lengthPx * 1.18f, widthPx * 1.85f);
            sb.Draw(pixel, pos, null, encoded, rotation, pixel.Size() * 0.5f, quadSize / pixel.Size(), SpriteEffects.None, 0f);
            return;
        }

        Color midCol = colorMode switch
        {
            1 => phase2Palette ? Color.Lerp(new Color(22, 226, 128), new Color(96, 255, 178), heat01) : new Color(235, 244, 255),
            2 => new Color(255, 212, 78),
            3 => new Color(72, 255, 96),
            _ => phase2Palette
                ? Color.Lerp(new Color(28, 134, 255), new Color(78, 212, 255), heat01)
                : Color.Lerp(new Color(242, 24, 68), new Color(255, 72, 72), heat01)
        };
        Color hotCol = colorMode switch
        {
            1 => phase2Palette ? new Color(218, 255, 236) : Color.White,
            2 => new Color(255, 252, 224),
            3 => new Color(236, 255, 228),
            _ => phase2Palette ? new Color(212, 248, 255) : new Color(255, 210, 222)
        };
        Color darkCol = colorMode switch
        {
            1 => phase2Palette ? new Color(5, 36, 18) : new Color(56, 68, 92),
            2 => new Color(68, 42, 6),
            3 => new Color(12, 86, 18),
            _ => phase2Palette ? new Color(6, 16, 48) : new Color(36, 4, 14)
        };

        Texture2D diamond = SoftSharpDiamond;
        Texture2D bloom = SoftBloomCircle;
        Vector2 dOrig = diamond.Size() * 0.5f;
        Vector2 fwd = rotation.ToRotationVector2();
        Vector2 side = new(-fwd.Y, fwd.X);

        // Ореол
        sb.Draw(bloom, pos, null, Emission(midCol, 0.34f * alpha),
            rotation, bloom.Size() * 0.5f, new Vector2((lengthPx * 1.35f) / bloom.Width, (widthPx * 2.2f) / bloom.Height), SpriteEffects.None, 0f);

        // Тело иглы (вытянутый ромб + воротник на плече)
        sb.Draw(diamond, pos, null, Surface(darkCol, 0.95f * alpha),
            rotation, dOrig, new Vector2((lengthPx * 1.06f) / diamond.Width, (widthPx * 1.12f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, pos, null, Emission(midCol, 0.94f * alpha),
            rotation, dOrig, new Vector2(lengthPx / diamond.Width, (widthPx * 0.86f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, pos + fwd * (lengthPx * 0.06f), null, Emission(hotCol, 0.96f * alpha),
            rotation, dOrig, new Vector2((lengthPx * 0.78f) / diamond.Width, (widthPx * 0.34f) / diamond.Height), SpriteEffects.None, 0f);

        // Кристаллический узел-воротник на x = -0.18
        Vector2 collarPos = pos - fwd * (lengthPx * 0.10f);
        sb.Draw(diamond, collarPos, null, Emission(hotCol, 0.85f * alpha),
            rotation + MathHelper.PiOver2, dOrig, new Vector2((widthPx * 1.15f) / diamond.Width, (widthPx * 0.42f) / diamond.Height), SpriteEffects.None, 0f);

        // Чёткие грани острия
        Vector2 tip = pos + fwd * (lengthPx * 0.50f);
        Vector2 shoulderA = collarPos + side * (widthPx * 0.44f);
        Vector2 shoulderB = collarPos - side * (widthPx * 0.44f);
        DrawCrispLine(sb, shoulderA, tip, 1.5f, Emission(hotCol, 0.88f * alpha));
        DrawCrispLine(sb, shoulderB, tip, 1.5f, Emission(hotCol, 0.88f * alpha));
    }

    public static void DrawParrySpikeMarker(SpriteBatch sb, Vector2 worldCenter, float alpha = 1f)
    {
        if (Main.dedServ || alpha <= 0.01f)
            return;

        Vector2 pos = worldCenter - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;
        Color gold = new(255, 218, 92);
        Texture2D bloom = SoftBloomCircle;

        sb.Draw(bloom, pos, null, Emission(gold, 0.38f * alpha),
            0f, bloom.Size() * 0.5f, 44f / bloom.Width, SpriteEffects.None, 0f);
        DrawCrispRectOutline(sb, pos, new Vector2(16f, 16f), time * 4.5f, 1.9f, Emission(gold, 0.92f * alpha));
    }

    /// <summary>
    /// Яркий маркер хилящего парируемого снаряда босса (+8% MaxHP при парировании Пробелом):
    /// ярко-зелёное свечение + вращающийся контур + чёткий крест «+».
    /// </summary>
    public static void DrawHealParryNeedleMarker(SpriteBatch sb, Vector2 worldCenter, float alpha = 1f)
    {
        if (Main.dedServ || alpha <= 0.01f)
            return;

        Vector2 pos = worldCenter - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;
        float pulse = 0.92f + 0.08f * MathF.Sin(time * 10f);
        Color limeGreen = new(74, 255, 108);
        Color whiteMint = new(238, 255, 232);
        Texture2D bloom = SoftBloomCircle;

        sb.Draw(bloom, pos, null, Emission(limeGreen, 0.48f * alpha),
            0f, bloom.Size() * 0.5f, (52f * pulse) / bloom.Width, SpriteEffects.None, 0f);
        DrawCrispRectOutline(sb, pos, new Vector2(17f * pulse, 17f * pulse), time * 4.2f, 2.0f, Emission(limeGreen, 0.96f * alpha));
        DrawCrispCircleOutline(sb, pos, 21f * pulse, 20, 1.3f, Emission(whiteMint, 0.70f * alpha));

        // Маленький чёткий «+» поверх снаряда (сразу отличает хил-снаряд от обычной изумрудной иглы в Фазе 2!)
        const float ch = 7.5f;
        DrawCrispLine(sb, pos - new Vector2(ch, 0f), pos + new Vector2(ch, 0f), 2.4f, Emission(whiteMint, 0.96f * alpha));
        DrawCrispLine(sb, pos - new Vector2(0f, ch), pos + new Vector2(0f, ch), 2.4f, Emission(whiteMint, 0.96f * alpha));
    }

    private static void Draw3DAxiomRingHalf(
        SpriteBatch sb,
        Vector2 center,
        float radiusPx,
        Matrix ringRotation,
        float thickness,
        Color baseColor,
        Color highlightColor,
        bool frontHalf,
        bool withTicks,
        float opacity)
    {
        const int segments = 48;
        Vector2 prevScreen = Vector2.Zero;
        float prevZ = 0f;

        for (int i = 0; i <= segments; i++)
        {
            float ang = MathHelper.TwoPi * i / segments;
            Vector3 local = new(MathF.Cos(ang) * radiusPx, MathF.Sin(ang) * radiusPx, 0f);
            Vector3 world3 = Vector3.Transform(local, ringRotation);
            float persp = 1f / (1f - (world3.Z / Math.Max(80f, radiusPx * 2.8f)) * 0.42f);
            Vector2 screen = center + new Vector2(world3.X, world3.Y) * persp;

            if (i > 0)
            {
                float avgZ = (prevZ + world3.Z) * 0.5f;
                bool isFront = avgZ >= 0f;
                if (isFront == frontHalf)
                {
                    float depth01 = Math.Clamp((avgZ / Math.Max(1f, radiusPx)) * 0.5f + 0.5f, 0f, 1f);
                    Color segCol = Color.Lerp(baseColor, highlightColor, depth01 * (frontHalf ? 0.92f : 0.35f));
                    float segAlpha = opacity * (frontHalf ? MathHelper.Lerp(0.58f, 1.0f, depth01) : MathHelper.Lerp(0.18f, 0.42f, depth01));
                    float segThick = thickness * (frontHalf ? MathHelper.Lerp(0.85f, 1.35f, depth01) : 0.72f);

                    DrawCrispLine(sb, prevScreen, screen, segThick, frontHalf ? Emission(segCol, segAlpha) : Surface(segCol, segAlpha));

                    if (withTicks && (i % 4 == 0))
                    {
                        Vector3 outerLocal = new(MathF.Cos(ang) * (radiusPx + 6f), MathF.Sin(ang) * (radiusPx + 6f), 0f);
                        Vector3 outerW = Vector3.Transform(outerLocal, ringRotation);
                        float outerPersp = 1f / (1f - (outerW.Z / Math.Max(80f, radiusPx * 2.8f)) * 0.42f);
                        Vector2 outerScreen = center + new Vector2(outerW.X, outerW.Y) * outerPersp;
                        DrawCrispLine(sb, screen, outerScreen, segThick * 0.75f, Emission(highlightColor, segAlpha * 0.85f));
                    }
                }
            }

            prevScreen = screen;
            prevZ = world3.Z;
        }
    }

    private static void DrawAxiomMeshTriangles(GraphicsDevice gd, int faceCount)
    {
        if (faceCount <= 0)
            return;

        try
        {
            for (int i = 1; i < faceCount; i++)
            {
                SortedTriFace key = _faceSortScratch[i];
                int j = i - 1;
                while (j >= 0 && _faceSortScratch[j].DepthZ > key.DepthZ)
                {
                    _faceSortScratch[j + 1] = _faceSortScratch[j];
                    j--;
                }
                _faceSortScratch[j + 1] = key;
            }

            int vCount = 0;
            for (int i = 0; i < faceCount; i++)
            {
                SortedTriFace f = _faceSortScratch[i];
                _axiomMeshScratch[vCount++] = new VertexPositionColor(new Vector3(f.P0, 0f), f.C0);
                _axiomMeshScratch[vCount++] = new VertexPositionColor(new Vector3(f.P1, 0f), f.C1);
                _axiomMeshScratch[vCount++] = new VertexPositionColor(new Vector3(f.P2, 0f), f.C2);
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
                gd.DrawUserPrimitives(PrimitiveType.TriangleList, _axiomMeshScratch, 0, faceCount);
            }
        }
        catch
        {
        }
    }

    private static void DrawFacetedMonolithBlade(
        SpriteBatch sb,
        Vector2 bladeCenter,
        float rotation,
        float halfLen,
        float halfWid,
        Color darkObsidian,
        Color litCrimsonSlate,
        Color accentGlow,
        Color rimPorcelain,
        float charge01,
        float alpha)
    {
        Vector2 fwd = rotation.ToRotationVector2();
        Vector2 side = new(-fwd.Y, fwd.X);

        Vector2 tipA = bladeCenter + fwd * halfLen;
        Vector2 tipB = bladeCenter - fwd * halfLen;
        Vector2 shoulderA = bladeCenter + fwd * (halfLen * 0.25f) + side * halfWid;
        Vector2 shoulderB = bladeCenter + fwd * (halfLen * 0.25f) - side * halfWid;
        Vector2 waistA = bladeCenter - fwd * (halfLen * 0.42f) + side * (halfWid * 0.72f);
        Vector2 waistB = bladeCenter - fwd * (halfLen * 0.42f) - side * (halfWid * 0.72f);

        Texture2D diamond = SoftSharpDiamond;
        Texture2D bloom = SoftBloomCircle;
        Vector2 dOrig = diamond.Size() * 0.5f;

        sb.Draw(bloom, bladeCenter, null, Emission(accentGlow, 0.28f * alpha),
            rotation, bloom.Size() * 0.5f, new Vector2((halfLen * 2.5f) / bloom.Width, (halfWid * 3.4f) / bloom.Height), SpriteEffects.None, 0f);

        sb.Draw(diamond, bladeCenter, null, Surface(darkObsidian, 0.96f * alpha),
            rotation, dOrig, new Vector2((halfLen * 2.04f) / diamond.Width, (halfWid * 2.15f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, bladeCenter + side * (halfWid * 0.14f), null, Surface(litCrimsonSlate, 0.58f * alpha),
            rotation, dOrig, new Vector2((halfLen * 1.65f) / diamond.Width, (halfWid * 0.95f) / diamond.Height), SpriteEffects.None, 0f);

        float coreGlow = 0.62f + 0.38f * charge01;
        sb.Draw(diamond, bladeCenter, null, Emission(accentGlow, 0.92f * coreGlow * alpha),
            rotation, dOrig, new Vector2((halfLen * 1.48f) / diamond.Width, (halfWid * 0.48f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, bladeCenter, null, Emission(Color.White, 0.80f * coreGlow * alpha),
            rotation, dOrig, new Vector2((halfLen * 0.95f) / diamond.Width, (halfWid * 0.18f) / diamond.Height), SpriteEffects.None, 0f);

        Color edge = Surface(Color.Lerp(rimPorcelain, accentGlow, 0.30f + charge01 * 0.45f), 0.96f * alpha);
        DrawCrispLine(sb, tipA, shoulderA, 1.7f, edge);
        DrawCrispLine(sb, shoulderA, waistA, 1.5f, edge);
        DrawCrispLine(sb, waistA, tipB, 1.4f, edge);
        DrawCrispLine(sb, tipB, waistB, 1.4f, edge);
        DrawCrispLine(sb, waistB, shoulderB, 1.5f, edge);
        DrawCrispLine(sb, shoulderB, tipA, 1.7f, edge);
        DrawCrispLine(sb, shoulderA, shoulderB, 1.1f, Emission(accentGlow, 0.72f * alpha));
    }

    /// <summary>
    /// Монументальный рендер "The Zero Axiom" с единым масштабом (VisualScale = 0.60 -> уменьшен на 40%!).
    /// </summary>
    public static void DrawZeroAxiomBoss(SpriteBatch sb, in ZeroAxiomRenderSnapshot snap)
    {
        if (Main.dedServ)
            return;

        float sc = Math.Clamp(snap.VisualScale, 0.25f, 1.5f);
        Vector2 center = snap.WorldCenter - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;

        Vector2 toTarget = snap.TrackedTargetWorld - snap.WorldCenter;
        float targetDist = toTarget.Length();
        Vector2 lookDir = targetDist > 1f ? toTarget / targetDist : Vector2.UnitY;
        float lookAngle = lookDir.ToRotation();
        float lookStrength = Math.Clamp(targetDist / 480f, 0f, 1f);

        bool vulnerable = snap.BossState == 3;
        float breakOpen = Math.Clamp(snap.BreakOpen01, 0f, 1f);
        float recoil = Math.Clamp(snap.RecoilFlash01, 0f, 1f);
        float castPulse = Math.Clamp(snap.CastPulse01, 0f, 1f);
        float parryProgress = Math.Clamp(snap.ParryRatio01, 0f, 1f);
        float goldMix = Math.Clamp(Math.Max(breakOpen, recoil * 0.88f), 0f, 1f);

        bool p2 = snap.IsPhase2Palette;
        float emShift = 0.5f + 0.5f * MathF.Sin(time * 2.4f);

        Color deepVoid     = p2 ? new(3, 8, 20) : new(12, 2, 6);
        Color obsidian     = p2 ? new(8, 20, 44) : new(26, 5, 13);
        Color deepPrimary  = p2 ? Color.Lerp(new Color(14, 64, 164), new Color(10, 116, 74), emShift * 0.55f) : new(142, 12, 38);
        Color mainPrimary  = p2 ? Color.Lerp(new Color(34, 152, 255), new Color(36, 238, 146), emShift * 0.45f) : new(252, 32, 74);
        Color lightPrimary = p2 ? Color.Lerp(new Color(172, 236, 255), new Color(188, 255, 224), emShift) : new(255, 178, 198);
        Color porcelain    = p2 ? new(232, 252, 255) : new(255, 240, 244);
        Color goldDeep     = new(185, 118, 24);
        Color goldBright   = new(255, 214, 92);
        Color hotCore      = p2 ? new(234, 255, 246) : new(255, 250, 236);

        Color accent      = Color.Lerp(mainPrimary, goldBright, goldMix);
        Color accentDeep  = Color.Lerp(deepPrimary, goldDeep, goldMix);
        Color accentLight = Color.Lerp(lightPrimary, hotCore, goldMix);
        Color rimEdge     = Color.Lerp(porcelain, goldBright, Math.Max(recoil * 0.85f, breakOpen * 0.55f));

        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Texture2D bloom = SoftBloomCircle;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D starRay = PointedStarRay;
        Matrix activeMat = ActiveStarVesselMatrix;

        float breath = 1f + 0.035f * MathF.Sin(time * 3.1f);
        float monolithScale = (MathHelper.Lerp(78f, 66f, breakOpen) + castPulse * 9f + recoil * 5f) * breath * sc;

        // СЛОЙ 0: ШЕЙДЕРНЫЙ СВЕТОВОЙ ОРЕОЛ АЛОЙ ПЛАЗМЫ
        Effect? coreFx = GetZeroAxiomCoreEffect();
        float shaderQuadSize = (530f + breakOpen * 110f + castPulse * 48f) * sc;

        if (coreFx != null)
        {
            coreFx.Parameters["uTime"]?.SetValue(time);
            coreFx.Parameters["uOpacity"]?.SetValue(1.0f);
            coreFx.Parameters["uBreakOpen"]?.SetValue(breakOpen);
            coreFx.Parameters["uRecoil"]?.SetValue(recoil);
            coreFx.Parameters["uCastPulse"]?.SetValue(castPulse);
            coreFx.Parameters["uParryRatio"]?.SetValue(parryProgress);
            coreFx.Parameters["uPhase2Mode"]?.SetValue(p2 ? 1f : 0f);
            coreFx.Parameters["uLookDir"]?.SetValue(lookDir);

            sb.End();
            sb.Begin(
                SpriteSortMode.Immediate,
                BlendState.AlphaBlend,
                SamplerState.LinearClamp,
                DepthStencilState.None,
                RasterizerState.CullNone,
                coreFx,
                activeMat
            );
            sb.Draw(
                pixel,
                center,
                null,
                Color.White,
                0f,
                pixel.Size() * 0.5f,
                new Vector2(shaderQuadSize) / pixel.Size(),
                SpriteEffects.None,
                0f
            );
            sb.End();
            sb.Begin(
                SpriteSortMode.Deferred,
                BlendState.AlphaBlend,
                SamplerState.LinearClamp,
                DepthStencilState.None,
                Main.Rasterizer,
                null,
                activeMat
            );
        }
        else
        {
            sb.Draw(bloom, center, null, Emission(accentDeep, 0.55f + 0.25f * breakOpen),
                0f, bloom.Size() * 0.5f, (shaderQuadSize * 0.92f) / bloom.Width, SpriteEffects.None, 0f);
            DrawSapphireRays(
                sb,
                center,
                diameterPx: (390f + breakOpen * 90f + castPulse * 40f) * sc,
                rotation: time * 0.35f,
                outerColor: accentDeep,
                innerColor: accent,
                coreColor: accentLight,
                intensity: 0.78f + 0.35f * castPulse + 0.30f * breakOpen,
                rayDensity: 1.25f,
                coreRadius: 0.16f
            );
        }

        // Тонкие кристаллические лучи-крест
        float flareLen = (290f + castPulse * 65f + breakOpen * 95f) * sc;
        float flareThick = (14f + castPulse * 6f + recoil * 8f) * sc;
        Vector2 rayOrig = starRay.Size() * 0.5f;
        sb.Draw(starRay, center, null, Emission(accent, 0.58f + 0.30f * breakOpen),
            0f, rayOrig, new Vector2(flareLen / starRay.Width, flareThick / starRay.Height), SpriteEffects.None, 0f);
        sb.Draw(starRay, center, null, Emission(accent, 0.58f + 0.30f * breakOpen),
            MathHelper.PiOver2, rayOrig, new Vector2((flareLen * 1.12f) / starRay.Width, flareThick / starRay.Height), SpriteEffects.None, 0f);
        sb.Draw(starRay, center, null, Emission(accentLight, 0.45f + 0.35f * recoil),
            MathHelper.PiOver4, rayOrig, new Vector2((flareLen * 0.62f) / starRay.Width, (flareThick * 0.55f) / starRay.Height), SpriteEffects.None, 0f);
        sb.Draw(starRay, center, null, Emission(accentLight, 0.45f + 0.35f * recoil),
            -MathHelper.PiOver4, rayOrig, new Vector2((flareLen * 0.62f) / starRay.Width, (flareThick * 0.55f) / starRay.Height), SpriteEffects.None, 0f);

        // Плазменные искры энергии вокруг босса
        Vector2 dOrig = diamond.Size() * 0.5f;
        for (int i = 0; i < 10; i++)
        {
            float cyc = (time * 0.65f + i * 0.193f) % 1f;
            float fade = MathF.Sin(cyc * MathHelper.Pi);
            float ang = i * (MathHelper.TwoPi / 10f) + MathF.Sin(time * 0.8f + i) * 0.25f;
            float dist = MathHelper.Lerp(64f, 195f + breakOpen * 45f, cyc) * sc;
            Vector2 mPos = center + ang.ToRotationVector2() * dist;
            sb.Draw(diamond, mPos, null, Emission(i % 3 == 0 ? accentLight : accent, 0.65f * fade),
                ang, dOrig, new Vector2((10f * sc * (1f - cyc * 0.4f)) / diamond.Width, (3.0f * sc) / diamond.Height), SpriteEffects.None, 0f);
        }

        // СЛОЙ 1: ЗАДНЯЯ ПОЛУСФЕРА 3-Х 3D-КОЛЕЦ ГИРОСКОПА
        float tiltLookX = -lookDir.Y * 0.32f * lookStrength;
        float tiltLookY = lookDir.X * 0.32f * lookStrength;

        Matrix ringMat1 = Matrix.CreateFromYawPitchRoll(time * 0.48f + tiltLookY, 1.05f + tiltLookX, 0.35f);
        Matrix ringMat2 = Matrix.CreateFromYawPitchRoll(-time * 0.36f + tiltLookY, 1.12f - tiltLookX, -0.78f);
        Matrix ringMat3 = Matrix.CreateFromYawPitchRoll(time * 0.24f, 0.42f + tiltLookX * 0.6f, time * 0.18f);

        float r1 = (114f + breakOpen * 32f + castPulse * 6f) * sc;
        float r2 = (142f + breakOpen * 42f + recoil * 10f) * sc;
        float r3 = (172f + breakOpen * 48f) * sc;

        Draw3DAxiomRingHalf(sb, center, r3, ringMat3, 1.5f, accentDeep, accentLight, frontHalf: false, withTicks: true, opacity: 0.78f);
        Draw3DAxiomRingHalf(sb, center, r2, ringMat2, 1.8f, accentDeep, accent, frontHalf: false, withTicks: false, opacity: 0.85f);
        Draw3DAxiomRingHalf(sb, center, r1, ringMat1, 2.0f, accent, porcelain, frontHalf: false, withTicks: false, opacity: 0.90f);

        // СЛОЙ 2: 6 СКУЛЬПТУРНЫХ КРЫЛЬЕВ-МОНОЛИТОВ
        float wingRadius = (MathHelper.Lerp(108f, 174f, breakOpen) + recoil * 18f + castPulse * 8f) * sc;
        float wingOrbit = vulnerable
            ? time * 0.25f
            : time * 0.38f + MathF.Sin(time * 0.7f) * 0.08f;

        for (int i = 0; i < 6; i++)
        {
            float ang = wingOrbit + i * (MathHelper.TwoPi / 6f);
            Vector2 dir = ang.ToRotationVector2();
            bool isMajor = (i % 2 == 0);
            float thisRadius = wingRadius + (isMajor ? 10f : -6f) * sc;
            Vector2 bladePos = center + dir * thisRadius;

            float bladeRot = ang + MathHelper.Lerp(MathHelper.PiOver2, 0f, breakOpen * 0.85f)
                + (isMajor ? 0.14f : -0.14f);

            float halfLen = (isMajor ? 38f : 30f) * sc;
            float halfWid = (isMajor ? 11.5f : 9.0f) * sc;

            float bladeCharge = Math.Clamp(parryProgress * 6f - i, 0f, 1f);
            Color bladeAccent = Color.Lerp(accent, goldBright, Math.Max(goldMix, bladeCharge * 0.78f));

            DrawCrispLine(
                sb,
                center + dir * (monolithScale * 0.62f),
                bladePos - dir * (10f * sc),
                1.2f + breakOpen * 0.9f,
                Emission(bladeAccent, 0.38f + 0.55f * breakOpen + 0.25f * bladeCharge)
            );

            DrawFacetedMonolithBlade(
                sb,
                bladePos,
                bladeRot,
                halfLen,
                halfWid,
                obsidian,
                Color.Lerp(p2 ? new Color(14, 72, 112) : new Color(92, 16, 36), new Color(96, 72, 28), goldMix),
                bladeAccent,
                rimEdge,
                Math.Max(bladeCharge, goldMix),
                vulnerable ? 0.78f : 0.98f
            );
        }

        // СЛОЙ 3: 3D-ОКТАЭДР + ПЛАЗМЕННОЕ СЕРДЦЕ
        float yaw = time * (vulnerable ? 1.55f : 0.62f) + lookDir.X * 0.68f * lookStrength;
        float pitch = 0.24f + MathF.Sin(time * 0.85f) * 0.12f - lookDir.Y * 0.58f * lookStrength;
        float roll = MathF.Sin(time * 0.45f) * 0.08f + recoil * 0.28f * MathF.Sin(time * 38f);
        Matrix octaRot = Matrix.CreateFromYawPitchRoll(yaw, pitch, roll);

        Span<Vector3> worldV = stackalloc Vector3[6];
        Span<Vector2> projV = stackalloc Vector2[6];
        Span<float> depthV = stackalloc float[6];

        for (int i = 0; i < 6; i++)
        {
            Vector3 v = Vector3.Transform(OctaVertices[i], octaRot);
            worldV[i] = v;
            float persp = 1f / (1f - v.Z * 0.26f);
            projV[i] = center + new Vector2(v.X, v.Y) * (monolithScale * persp);
            depthV[i] = v.Z;
        }

        Matrix innerRot = Matrix.CreateFromYawPitchRoll(-time * 1.45f, time * 0.85f, time * 0.5f);
        float innerScale = monolithScale * MathHelper.Lerp(0.48f, 0.60f, breakOpen);
        Span<Vector3> innerW = stackalloc Vector3[4];
        Span<Vector2> innerP = stackalloc Vector2[4];
        for (int i = 0; i < 4; i++)
        {
            Vector3 v = Vector3.Transform(InnerTetraVertices[i], innerRot);
            innerW[i] = v;
            float persp = 1f / (1f - v.Z * 0.26f);
            innerP[i] = center + new Vector2(v.X, v.Y) * (innerScale * persp);
        }

        Vector3 lightKey = Vector3.Normalize(new Vector3(-0.48f, -0.62f, 0.62f));
        Vector3 lightLook = Vector3.Normalize(new Vector3(lookDir.X, lookDir.Y, 0.72f));
        int faceCount = 0;

        float explodePx = (breakOpen * 26f + recoil * 9f) * sc;
        for (int f = 0; f < OctaFaces.Length; f++)
        {
            var (ia, ib, ic) = OctaFaces[f];
            Vector3 a = worldV[ia], b = worldV[ib], c = worldV[ic];
            Vector3 n = Vector3.Normalize(Vector3.Cross(b - a, c - a));
            float avgZ = (a.Z + b.Z + c.Z) / 3f;
            Vector2 faceShift = new Vector2(n.X, n.Y) * explodePx;

            float ndl = Math.Clamp(Vector3.Dot(n, lightKey), 0f, 1f);
            float ndLook = Math.Clamp(Vector3.Dot(n, lightLook), 0f, 1f);
            float fresnel = MathF.Pow(1f - Math.Clamp(MathF.Abs(n.Z), 0f, 1f), 2.0f);
            float plasmaShimmer = 0.5f + 0.5f * MathF.Sin(time * 4.5f + f * 1.7f);

            Color baseFace = Color.Lerp(deepVoid, obsidian, 0.45f + 0.55f * ndl);
            Color litFace = Color.Lerp(baseFace, accentDeep, 0.34f + 0.44f * ndl + 0.22f * ndLook);
            Color rimFace = Color.Lerp(litFace, accent, Math.Clamp(fresnel * 0.85f + plasmaShimmer * 0.22f + recoil * 0.35f, 0f, 1f));
            Color apexCol = Color.Lerp(rimFace, accentLight, Math.Clamp(0.24f + ndl * 0.38f + castPulse * 0.28f, 0f, 1f));

            float faceAlpha = avgZ >= 0f
                ? MathHelper.Lerp(0.88f, 0.36f, breakOpen)
                : MathHelper.Lerp(0.74f, 0.22f, breakOpen);

            _faceSortScratch[faceCount++] = new SortedTriFace
            {
                P0 = projV[ia] + faceShift,
                P1 = projV[ib] + faceShift,
                P2 = projV[ic] + faceShift,
                DepthZ = avgZ * 100f,
                C0 = apexCol * faceAlpha,
                C1 = rimFace * faceAlpha,
                C2 = litFace * faceAlpha
            };
        }

        for (int f = 0; f < InnerTetraFaces.Length; f++)
        {
            var (ia, ib, ic) = InnerTetraFaces[f];
            Vector3 a = innerW[ia], b = innerW[ib], c = innerW[ic];
            Vector3 n = Vector3.Normalize(Vector3.Cross(b - a, c - a));
            float avgZ = (a.Z + b.Z + c.Z) / 3f;
            float lit = Math.Clamp(Vector3.Dot(n, lightKey) * 0.5f + 0.5f, 0f, 1f);

            Color heartCol = Color.Lerp(accent, hotCore, 0.35f + 0.50f * lit + 0.15f * breakOpen);
            float heartAlpha = MathHelper.Lerp(0.68f, 0.96f, breakOpen);

            _faceSortScratch[faceCount++] = new SortedTriFace
            {
                P0 = innerP[ia],
                P1 = innerP[ib],
                P2 = innerP[ic],
                DepthZ = avgZ * 42f,
                C0 = hotCore * heartAlpha,
                C1 = heartCol * heartAlpha,
                C2 = Color.Lerp(accentDeep, heartCol, 0.65f) * heartAlpha
            };
        }

        sb.End();
        DrawAxiomMeshTriangles(Main.graphics.GraphicsDevice, faceCount);
        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            Main.Rasterizer,
            null,
            activeMat
        );

        for (int e = 0; e < OctaEdges.Length; e++)
        {
            var (a, b) = OctaEdges[e];
            float avgZ = (depthV[a] + depthV[b]) * 0.5f;
            if (avgZ >= 0f)
                continue;

            DrawCrispLine(sb, projV[a], projV[b], 1.4f, Emission(accent, 0.45f + 0.25f * breakOpen));
        }

        // ЖИВОЙ СЛЕДЯЩИЙ ЗРАЧОК-ПРИЗМА
        Vector2 pupilOffset = lookDir * (MathHelper.Lerp(17f, 6f, breakOpen) * lookStrength * sc);
        Vector2 pupilCenter = center + pupilOffset;
        float eyeScale = (MathHelper.Lerp(1.0f, 1.48f, breakOpen) + recoil * 0.35f + castPulse * 0.22f) * sc;

        sb.Draw(bloom, pupilCenter, null, Emission(accent, 0.82f + 0.18f * breakOpen),
            0f, bloom.Size() * 0.5f, (86f * eyeScale) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, pupilCenter, null, Emission(hotCore, 0.88f),
            0f, bloom.Size() * 0.5f, (36f * eyeScale) / bloom.Width, SpriteEffects.None, 0f);

        sb.Draw(diamond, pupilCenter, null, Surface(deepVoid, 0.96f),
            lookAngle, dOrig, new Vector2((38f * eyeScale) / diamond.Width, (24f * eyeScale) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, pupilCenter, null, Emission(accent, 0.98f),
            lookAngle, dOrig, new Vector2((32f * eyeScale) / diamond.Width, (18f * eyeScale) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, pupilCenter, null, Emission(hotCore, 1.0f),
            lookAngle, dOrig, new Vector2((18f * eyeScale) / diamond.Width, (8.5f * eyeScale) / diamond.Height), SpriteEffects.None, 0f);

        sb.Draw(starRay, pupilCenter, null, Emission(hotCore, 0.92f),
            lookAngle, rayOrig, new Vector2((68f * eyeScale) / starRay.Width, (6.5f * eyeScale) / starRay.Height), SpriteEffects.None, 0f);
        sb.Draw(starRay, pupilCenter, null, Emission(accentLight, 0.82f),
            lookAngle + MathHelper.PiOver2, rayOrig, new Vector2((44f * eyeScale) / starRay.Width, (5.5f * eyeScale) / starRay.Height), SpriteEffects.None, 0f);

        if (vulnerable)
        {
            float pulseR = (44f + 6f * MathF.Sin(time * 13f)) * sc;
            DrawCrispCircleOutline(sb, center, pulseR, 36, 2.4f, Emission(goldBright, 0.95f));
            DrawCrispCircleOutline(sb, center, pulseR + 9f, 36, 1.3f, Emission(hotCore, 0.55f));
        }

        for (int e = 0; e < OctaEdges.Length; e++)
        {
            var (a, b) = OctaEdges[e];
            float avgZ = (depthV[a] + depthV[b]) * 0.5f;
            if (avgZ < 0f)
                continue;

            float w = MathHelper.Lerp(1.8f, 2.9f, Math.Clamp(avgZ, 0f, 1f)) + recoil * 0.9f;
            DrawCrispLine(sb, projV[a], projV[b], w + 2.8f, Emission(accent, 0.62f));
            DrawCrispLine(sb, projV[a], projV[b], w, Surface(rimEdge, 0.98f));
        }

        for (int i = 0; i < 6; i++)
        {
            if (depthV[i] < -0.15f)
                continue;

            float nodeSz = (depthV[i] > 0.25f ? 11f : 7.5f) * sc;
            sb.Draw(bloom, projV[i], null, Emission(accent, 0.78f),
                0f, bloom.Size() * 0.5f, (nodeSz * 2.8f) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(diamond, projV[i], null, Emission(hotCore, 0.98f),
                0f, dOrig, new Vector2(nodeSz / diamond.Width, nodeSz / diamond.Height), SpriteEffects.None, 0f);
        }

        Draw3DAxiomRingHalf(sb, center, r1, ringMat1, 2.0f, accent, hotCore, frontHalf: true, withTicks: false, opacity: 0.96f);
        Draw3DAxiomRingHalf(sb, center, r2, ringMat2, 1.8f, accentDeep, accentLight, frontHalf: true, withTicks: false, opacity: 0.92f);
        Draw3DAxiomRingHalf(sb, center, r3, ringMat3, 1.6f, accent, porcelain, frontHalf: true, withTicks: true, opacity: 0.85f);

        Matrix[] mats = [ringMat1, ringMat2, ringMat3];
        float[] radii = [r1, r2, r3];
        for (int s = 0; s < 3; s++)
        {
            float satAng = time * (1.85f - s * 0.35f) * (s % 2 == 0 ? 1f : -1f) + s * 2.094f;
            Vector3 satLocal = new(MathF.Cos(satAng) * radii[s], MathF.Sin(satAng) * radii[s], 0f);
            Vector3 satW = Vector3.Transform(satLocal, mats[s]);
            float satPersp = 1f / (1f - (satW.Z / Math.Max(80f, radii[s] * 2.8f)) * 0.42f);
            Vector2 satScreen = center + new Vector2(satW.X, satW.Y) * satPersp;
            float satScale = satPersp * (satW.Z >= 0f ? 1.15f : 0.72f) * sc;

            sb.Draw(bloom, satScreen, null, Emission(accent, 0.72f),
                0f, bloom.Size() * 0.5f, (26f * satScale) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(diamond, satScreen, null, Emission(hotCore, 0.98f),
                satAng, dOrig, new Vector2((16f * satScale) / diamond.Width, (7f * satScale) / diamond.Height), SpriteEffects.None, 0f);
        }

        float pointerR = r3 + 9f * sc;
        Vector2 pTip = center + lookDir * (pointerR + 10f * sc);
        Vector2 pSide = new(-lookDir.Y, lookDir.X);
        Vector2 pLeft = center + lookDir * (pointerR - 3f * sc) + pSide * (7.5f * sc);
        Vector2 pRight = center + lookDir * (pointerR - 3f * sc) - pSide * (7.5f * sc);
        DrawCrispLine(sb, pLeft, pTip, 2.0f, Emission(accentLight, 0.95f));
        DrawCrispLine(sb, pRight, pTip, 2.0f, Emission(accentLight, 0.95f));
    }

    /// <summary>
    /// Стена коридора (гладкий S-коридор или ступенчатый коридор), залитая живой алой плазмой.
    /// </summary>
    public static void DrawLabyrinthWallSegment(
        SpriteBatch sb,
        float worldX,
        float topWorldY,
        float bottomWorldY,
        float halfWidthPx,
        bool isSteppedStyle,
        float seed,
        float alpha = 1f)
    {
        if (Main.dedServ || alpha <= 0.01f || bottomWorldY - topWorldY <= 2f)
            return;

        float sx = worldX - Main.screenPosition.X;
        float sy0 = topWorldY - Main.screenPosition.Y;
        float sy1 = bottomWorldY - Main.screenPosition.Y;
        Vector2 center = new(sx, (sy0 + sy1) * 0.5f);
        Vector2 halfSize = new(halfWidthPx, (sy1 - sy0) * 0.5f);

        AxiomPlasmaPalette pal = isSteppedStyle
            ? AxiomPlasmaPalette.SteppedRuby
            : AxiomPlasmaPalette.DeepCrimsonWall;

        DrawAxiomPlasmaRect(
            sb,
            center,
            halfSize,
            rotation: 0f,
            in pal,
            seed: seed,
            pulse01: isSteppedStyle ? 0.30f : 0.14f,
            alpha: alpha,
            parryChevronMode: false
        );
    }

    public static void DrawLabyrinthParryBarrier(
        SpriteBatch sb,
        float worldX,
        float topWorldY,
        float bottomWorldY,
        float halfWidthPx,
        float splitProgress01,
        float seed,
        float alpha = 1f)
    {
        if (Main.dedServ || alpha <= 0.01f)
            return;

        float sx = worldX - Main.screenPosition.X;
        float sy0 = topWorldY - Main.screenPosition.Y;
        float sy1 = bottomWorldY - Main.screenPosition.Y;
        float midY = (sy0 + sy1) * 0.5f;
        float split = Math.Clamp(splitProgress01, 0f, 1f);
        float gapHalf = split * split * 210f;
        float op = alpha * (1f - split);
        if (op <= 0.01f)
            return;

        AxiomPlasmaPalette goldPal = AxiomPlasmaPalette.ImperialGold;

        void DrawHalf(float yStart, float yEnd, float halfSeed)
        {
            if (yEnd - yStart <= 3f)
                return;
            Vector2 c = new(sx, (yStart + yEnd) * 0.5f);
            Vector2 hs = new(halfWidthPx, (yEnd - yStart) * 0.5f);
            DrawAxiomPlasmaRect(sb, c, hs, 0f, in goldPal, halfSeed, pulse01: 0.65f + split * 0.35f, alpha: op, parryChevronMode: true);
        }

        if (split <= 0.001f)
        {
            DrawHalf(sy0, sy1, seed);
        }
        else
        {
            DrawHalf(sy0 - gapHalf, midY - gapHalf, seed);
            DrawHalf(midY + gapHalf, sy1 + gapHalf, seed + 4.3f);
        }
    }

    public static void DrawSapphireStarVessel(
        SpriteBatch sb,
        Vector2 worldCenter,
        Vector2 velocity,
        float starRadiusPx,
        float hitboxRadiusPx,
        float alpha,
        float parryActive01,
        float parryCooldown01,
        float parryFlash01,
        bool graceActive,
        bool crimsonPlayerMode = false)
    {
        if (Main.dedServ || alpha <= 0.01f)
            return;

        Vector2 screenCenter = worldCenter - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;

        float lean = Math.Clamp(velocity.X * 0.012f, -0.35f, 0.35f);
        float slowSpin = time * 1.35f + lean;

        Color deepSapphire   = crimsonPlayerMode ? new(168, 12, 38) : new(16, 68, 214);
        Color brightSapphire = crimsonPlayerMode ? new(255, 44, 82) : new(62, 182, 255);
        Color iceEdge        = crimsonPlayerMode ? new(255, 214, 222) : new(218, 248, 255);
        Color hitboxGreen    = crimsonPlayerMode ? new(255, 238, 148) : new(56, 255, 126);
        Color hitboxCore     = crimsonPlayerMode ? new(255, 252, 240) : new(220, 255, 228);
        Color parryGold      = new(255, 224, 112);

        float flicker = graceActive ? (0.55f + 0.45f * MathF.Sin(time * 38f)) : 1f;
        float op = Math.Clamp(alpha * flicker, 0f, 1f);

        Texture2D diamond = SoftSharpDiamond;
        Texture2D ring = SoftShockwaveRing;
        Texture2D bloom = SoftBloomCircle;

        sb.Draw(bloom, screenCenter, null, Emission(deepSapphire, 0.48f * op),
            0f, bloom.Size() * 0.5f, (starRadiusPx * 2.9f) / bloom.Width, SpriteEffects.None, 0f);

        Vector2 dOrig = diamond.Size() * 0.5f;
        for (int i = 0; i < 4; i++)
        {
            bool diag = (i & 1) != 0;
            float ang = slowSpin + i * MathHelper.PiOver4;
            float len = starRadiusPx * (diag ? 1.32f : 2.30f);
            float thick = starRadiusPx * (diag ? 0.34f : 0.52f);

            sb.Draw(diamond, screenCenter, null, Surface(deepSapphire, 0.92f * op),
                ang, dOrig, new Vector2(len * 1.08f / diamond.Width, thick * 1.20f / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, screenCenter, null, Emission(brightSapphire, 0.98f * op),
                ang, dOrig, new Vector2(len / diamond.Width, thick * 0.78f / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, screenCenter, null, Emission(iceEdge, 0.78f * op),
                ang, dOrig, new Vector2(len * 0.78f / diamond.Width, thick * 0.30f / diamond.Height), SpriteEffects.None, 0f);
        }

        sb.Draw(bloom, screenCenter, null, Surface(crimsonPlayerMode ? new Color(36, 4, 10) : new Color(4, 26, 12), 0.98f * op),
            0f, bloom.Size() * 0.5f, (hitboxRadiusPx * 2.35f) / bloom.Width, SpriteEffects.None, 0f);
        DrawCrispCircleOutline(sb, screenCenter, hitboxRadiusPx, segments: 20, thickness: 2.1f, Emission(hitboxGreen, op));
        sb.Draw(bloom, screenCenter, null, Emission(hitboxCore, 0.95f * op),
            0f, bloom.Size() * 0.5f, (hitboxRadiusPx * 1.35f) / bloom.Width, SpriteEffects.None, 0f);

        if (parryActive01 > 0.01f)
        {
            float r = MathHelper.Lerp(starRadiusPx * 1.95f, starRadiusPx * 1.35f, parryActive01);
            DrawCrispCircleOutline(sb, screenCenter, r, segments: 28, thickness: 2.6f, Emission(parryGold, parryActive01));
            sb.Draw(ring, screenCenter, null, Emission(iceEdge, 0.62f * parryActive01),
                -time * 5f, ring.Size() * 0.5f, (r * 2.2f) / ring.Width, SpriteEffects.None, 0f);
        }
        else if (parryCooldown01 > 0.01f)
        {
            float r = starRadiusPx * 1.30f;
            int totalSeg = 20;
            int filled = (int)MathF.Ceiling((1f - parryCooldown01) * totalSeg);
            for (int i = 0; i < filled; i++)
            {
                float a0 = -MathHelper.PiOver2 + MathHelper.TwoPi * i / totalSeg;
                float a1 = -MathHelper.PiOver2 + MathHelper.TwoPi * (i + 1) / totalSeg;
                DrawCrispLine(sb, screenCenter + a0.ToRotationVector2() * r, screenCenter + a1.ToRotationVector2() * r,
                    1.5f, Emission(brightSapphire, 0.55f * op));
            }
        }

        if (parryFlash01 > 0.01f)
        {
            float burstR = MathHelper.Lerp(starRadiusPx * 3.6f, starRadiusPx * 1.1f, parryFlash01);
            DrawCrispCircleOutline(sb, screenCenter, burstR, segments: 28, thickness: 3.2f * parryFlash01, Emission(parryGold, parryFlash01));
        }
    }

    public static void DrawAxiomHazardShard(SpriteBatch sb, Vector2 worldCenter, float rotation, float lengthPx, float widthPx, float alpha = 1f)
    {
        DrawAxiomSculptedNeedle(sb, worldCenter, rotation, lengthPx, widthPx, colorMode: 0, heat01: 0.25f, seed01: 0.5f, alpha, shaderBatchActive: false);
    }

    public static void DrawAxiomParryOrb(SpriteBatch sb, Vector2 worldCenter, float radiusPx, bool reflected, float alpha = 1f)
    {
        if (Main.dedServ || alpha <= 0.01f)
            return;

        Vector2 pos = worldCenter - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;

        Color gold = new(255, 214, 88);
        Color whiteHot = new(255, 250, 228);

        Texture2D bloom = SoftBloomCircle;
        Texture2D diamond = SoftSharpDiamond;

        sb.Draw(bloom, pos, null, Emission(gold, (reflected ? 0.90f : 0.58f) * alpha),
            0f, bloom.Size() * 0.5f, (radiusPx * 2.8f) / bloom.Width, SpriteEffects.None, 0f);

        float spin = time * (reflected ? 9f : 3.2f);
        DrawCrispRectOutline(sb, pos, new Vector2(radiusPx * 0.95f), spin, reflected ? 3.0f : 2.2f, Emission(gold, alpha));
        DrawCrispCircleOutline(sb, pos, radiusPx * 1.28f, 24, 1.4f, Emission(whiteHot, 0.78f * alpha));

        Vector2 dOrig = diamond.Size() * 0.5f;
        sb.Draw(diamond, pos, null, Emission(gold, alpha),
            -spin, dOrig, new Vector2((radiusPx * 1.55f) / diamond.Width, (radiusPx * 0.72f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, pos, null, Emission(whiteHot, alpha),
            -spin + MathHelper.PiOver2, dOrig, new Vector2((radiusPx * 1.15f) / diamond.Width, (radiusPx * 0.48f) / diamond.Height), SpriteEffects.None, 0f);
    }

    /// <summary>
    /// Полноэкранная рамка-кромка арены (аккуратный отступ 4px от границ экрана) + шкала парирований по центру сверху.
    /// </summary>
    public static void DrawStarArenaFrame(
        SpriteBatch sb,
        Rectangle arenaWorldRect,
        bool starFormActive,
        bool bossVulnerable,
        int parryProgress,
        int parryTarget,
        float vulnerableRatio,
        float boundaryFlash,
        float parryFlash,
        bool isPhase2Palette = false)
    {
        if (Main.dedServ || arenaWorldRect.IsEmpty)
            return;

        const float inset = 4f;
        Vector2 topLeft = new Vector2(arenaWorldRect.Left + inset, arenaWorldRect.Top + inset) - Main.screenPosition;
        Vector2 size = new(arenaWorldRect.Width - inset * 2f, arenaWorldRect.Height - inset * 2f);
        Vector2 center = topLeft + size * 0.5f;

        Color p2Active = Color.Lerp(new Color(38, 162, 255), new Color(36, 232, 146), 0.5f + 0.5f * MathF.Sin(Main.GlobalTimeWrappedHourly * 2.2f));
        Color frameBase = bossVulnerable
            ? new Color(255, 214, 92)
            : (isPhase2Palette
                ? (starFormActive ? p2Active : new Color(28, 96, 138))
                : (starFormActive ? new Color(232, 42, 82) : new Color(138, 42, 66)));

        Color frameCol = Color.Lerp(frameBase, Color.White, Math.Clamp(boundaryFlash * 0.8f, 0f, 1f));
        float frameAlpha = starFormActive ? 0.68f : 0.38f;

        DrawCrispRectOutline(sb, center, size * 0.5f, 0f, 5.0f + boundaryFlash * 2.5f, Emission(frameCol, 0.18f + boundaryFlash * 0.25f));
        DrawCrispRectOutline(sb, center, size * 0.5f, 0f, 1.8f + boundaryFlash * 1.4f, Surface(frameCol, frameAlpha));

        DrawCompactParryGauge(sb, new Vector2(center.X, topLeft.Y), bossVulnerable, parryProgress, parryTarget, vulnerableRatio, parryFlash, isPhase2Palette);
    }

    public static void DrawDepthObstacle(SpriteBatch sb, DepthObstacle o, Vector2 arenaCenterWorld)
    {
        if (Main.dedServ || !o.Active)
            return;

        AxiomPlasmaPalette pal = o.IsParryable ? AxiomPlasmaPalette.ImperialGold : AxiomPlasmaPalette.Crimson;
        Color primary = pal.Edge;

        if (!o.WasParried && o.DepthZ > 1.0f)
        {
            float progress = 1f - Math.Clamp((o.DepthZ - 1f) / Math.Max(0.1f, o.SpawnZ - 1f), 0f, 1f);
            float teleAlpha = MathHelper.Lerp(0.16f, 0.68f, progress * progress);
            Vector2 planeScreen = o.TargetWorldPos - Main.screenPosition;

            if (o.Shape == DepthObstacleShape.Ring)
            {
                DrawCrispCircleOutline(sb, planeScreen, o.HalfExtents.X, 36, 1.6f, Emission(primary, teleAlpha));
                if (o.HalfExtents.Y > 4f)
                    DrawCrispCircleOutline(sb, planeScreen, o.HalfExtents.Y, 32, 1.3f, Emission(Color.White, teleAlpha * 0.65f));
            }
            else
            {
                DrawCrispRectOutline(sb, planeScreen, o.HalfExtents, o.Rotation, 1.6f, Emission(primary, teleAlpha));
            }
        }

        float safeZ = Math.Max(0.22f, o.DepthZ);
        float scale = 1f / safeZ;
        Vector2 projectedWorld = DepthObstacleSystem.ProjectPoint(o.TargetWorldPos, safeZ, arenaCenterWorld);
        Vector2 projectedScreen = projectedWorld - Main.screenPosition;

        float fadeIn = Math.Clamp((o.SpawnZ - o.DepthZ) / 0.45f, 0f, 1f);
        float passOut = o.DepthZ < 1.0f ? Math.Clamp((o.DepthZ - 0.24f) / 0.76f, 0f, 1f) : 1f;
        float parryFade = o.WasParried ? (1f - o.ParriedFadeTicks / 16f) : 1f;
        float alpha = fadeIn * passOut * parryFade;
        if (alpha <= 0.01f)
            return;

        float impactPulse = o.IsInImpactPlane ? 1f : Math.Clamp(1f - MathF.Abs(o.DepthZ - 1f) * 1.4f, 0f, 0.5f);
        float seed = (o.TargetWorldPos.X * 0.013f + o.TargetWorldPos.Y * 0.019f);

        if (o.Shape == DepthObstacleShape.Ring)
        {
            DrawAxiomPlasmaRing(sb, projectedScreen, o.HalfExtents.X * scale, o.HalfExtents.Y * scale, in pal, seed, impactPulse, alpha);
        }
        else
        {
            DrawAxiomPlasmaRect(sb, projectedScreen, o.HalfExtents * scale, o.Rotation, in pal, seed, impactPulse, alpha, parryChevronMode: o.IsParryable);
        }
    }
}

#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    private const int MaxTrailRawPts = 40;
    private const int MaxTrailSmoothPts = 96;

    private static readonly Vector2[] _trailRawBuf = new Vector2[MaxTrailRawPts];
    private static readonly Vector2[] _trailSmoothBuf = new Vector2[MaxTrailSmoothPts];
    private static readonly VertexPositionColorTexture[] _trailStripVerts = new VertexPositionColorTexture[MaxTrailSmoothPts * 2];

    private static BasicEffect? _seamlessTrailEffect;
    private static Texture2D? _seamlessTrailTex;

    internal static void UnloadProjectileTrailResources()
    {
        if (!Main.dedServ)
        {
            BasicEffect? fx = _seamlessTrailEffect;
            Texture2D? tex = _seamlessTrailTex;
            _seamlessTrailEffect = null;
            _seamlessTrailTex = null;

            if (fx != null || tex != null)
            {
                Main.QueueMainThreadAction(() =>
                {
                    fx?.Dispose();
                    tex?.Dispose();
                });
            }
        }
    }

    private static bool EnsureSeamlessTrailResources(out BasicEffect effect, out Texture2D stripTex)
    {
        GraphicsDevice gd = Main.instance.GraphicsDevice;
        if (_seamlessTrailEffect == null || _seamlessTrailEffect.IsDisposed)
        {
            _seamlessTrailEffect = new BasicEffect(gd)
            {
                VertexColorEnabled = true,
                TextureEnabled = true,
                LightingEnabled = false,
                FogEnabled = false
            };
        }

        if (_seamlessTrailTex == null || _seamlessTrailTex.IsDisposed)
        {
            const int w = 4;
            const int h = 64;
            Texture2D tex = new(gd, w, h, mipMap: false, SurfaceFormat.Color);
            Color[] data = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h;
                float cross = MathF.Sin(v * MathHelper.Pi);
                float a = MathF.Pow(Math.Clamp(cross, 0f, 1f), 1.45f);
                byte ab = (byte)Math.Clamp((int)MathF.Round(a * 255f), 0, 255);
                Color c = new(255, 255, 255, ab);
                for (int x = 0; x < w; x++)
                    data[y * w + x] = c;
            }
            tex.SetData(data);
            _seamlessTrailTex = tex;
        }

        effect = _seamlessTrailEffect;
        stripTex = _seamlessTrailTex;
        return true;
    }

    /// <summary>
    /// Рисует бесшовный, сглаженный (Catmull-Rom) GPU TriangleStrip шлейф снаряда:
    /// - Округло-заострённое начало у головы снаряда (НИКАКОГО плоского прямоугольного стыка!);
    /// - Всегда привязан к headWorld без разрывов даже при extraUpdates = 2/3;
    /// - Плавно заостряется до 0px на конце хвоста.
    /// </summary>
    public static void DrawSeamlessTaperedTrailMesh(
        SpriteBatch sb,
        Vector2 headWorld,
        ReadOnlySpan<Vector2> trailWorld,
        float maxWidthPx,
        Color darkOutlineColor,
        Color primaryGlowColor,
        Color coreGlowColor,
        float opacity = 1f,
        float darkAlpha = 0.65f,
        float widthTaperPower = 1.35f,
        float alphaFadePower = 1.65f,
        float coreWidthRatio = 0.34f,
        float headOverlapPx = 4f,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || maxWidthPx <= 0.5f)
            return;

        int rawCount = 0;
        _trailRawBuf[rawCount++] = headWorld;

        for (int i = 0; i < trailWorld.Length && rawCount < MaxTrailRawPts; i++)
        {
            Vector2 pt = trailWorld[i];
            if (Vector2.DistanceSquared(_trailRawBuf[rawCount - 1], pt) >= 2.25f)
                _trailRawBuf[rawCount++] = pt;
        }

        if (rawCount < 2)
            return;

        // Выносим заострённый кончик меша чуть вперёд к острию наконечника для обтекаемого каплевидного силуэта!
        Vector2 headFwd = (_trailRawBuf[0] - _trailRawBuf[1]).SafeNormalize(Vector2.UnitX);
        float tipLead = MathF.Max(headOverlapPx, maxWidthPx * 0.55f);
        _trailRawBuf[0] += headFwd * tipLead;

        // Сглаживание Catmull-Rom (дополнительная детализация на первом сегменте для идеального скругления головы!)
        int smoothCount = 0;
        int subdivPerSeg = rawCount <= 5 ? 5 : (rawCount <= 12 ? 3 : 2);

        for (int s = 0; s < rawCount - 1; s++)
        {
            Vector2 p0 = _trailRawBuf[Math.Max(0, s - 1)];
            Vector2 p1 = _trailRawBuf[s];
            Vector2 p2 = _trailRawBuf[s + 1];
            Vector2 p3 = _trailRawBuf[Math.Min(rawCount - 1, s + 2)];

            int steps = (s == 0) ? Math.Max(subdivPerSeg, 6) : subdivPerSeg;
            for (int k = 0; k < steps && smoothCount < MaxTrailSmoothPts - 1; k++)
            {
                float t = k / (float)steps;
                _trailSmoothBuf[smoothCount++] = Vector2.CatmullRom(p0, p1, p2, p3, t);
            }
        }
        if (smoothCount < MaxTrailSmoothPts)
            _trailSmoothBuf[smoothCount++] = _trailRawBuf[rawCount - 1];

        if (smoothCount < 2)
            return;

        Span<float> cumDist = stackalloc float[smoothCount];
        cumDist[0] = 0f;
        for (int i = 1; i < smoothCount; i++)
            cumDist[i] = cumDist[i - 1] + Vector2.Distance(_trailSmoothBuf[i - 1], _trailSmoothBuf[i]);

        float totalLen = cumDist[smoothCount - 1];
        if (totalLen < 2f)
            return;

        if (!EnsureSeamlessTrailResources(out BasicEffect effect, out Texture2D stripTex))
            return;

        Matrix activeTransform = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;
        GraphicsDevice gd = Main.instance.GraphicsDevice;
        Viewport vp = gd.Viewport;

        sb.End();

        effect.World = Matrix.Identity;
        effect.View = activeTransform;
        effect.Projection = Matrix.CreateOrthographicOffCenter(0f, vp.Width, vp.Height, 0f, -1f, 1f);
        effect.Texture = stripTex;

        gd.RasterizerState = RasterizerState.CullNone;
        gd.DepthStencilState = DepthStencilState.None;
        gd.SamplerStates[0] = SamplerState.LinearClamp;

        int primCount = (smoothCount - 1) * 2;
        // Длина каплевидно-заострённой передней кромки (плавно скругляет и заостряет стык у наконечника!)
        float headRoundLenPx = MathF.Min(totalLen * 0.32f, MathF.Max(18f, maxWidthPx * 1.85f));

        // Проход 1: Мягкая тёмная подложка
        if (darkAlpha > 0.02f)
        {
            FillTrailStripVertices(
                smoothCount, cumDist, totalLen, headRoundLenPx,
                maxHalfWidthPx: maxWidthPx * 0.66f,
                widthTaperPower: widthTaperPower,
                alphaFadePower: alphaFadePower,
                tint: darkOutlineColor,
                baseAlpha: Math.Clamp(darkAlpha * opacity, 0f, 1f)
            );
            gd.BlendState = BlendState.NonPremultiplied;
            foreach (EffectPass pass in effect.CurrentTechnique.Passes)
            {
                pass.Apply();
                gd.DrawUserPrimitives(PrimitiveType.TriangleStrip, _trailStripVerts, 0, primCount);
            }
        }

        // Проход 2: Основной люминесцентный шлейф
        FillTrailStripVertices(
            smoothCount, cumDist, totalLen, headRoundLenPx,
            maxHalfWidthPx: maxWidthPx * 0.50f,
            widthTaperPower: widthTaperPower,
            alphaFadePower: alphaFadePower,
            tint: primaryGlowColor,
            baseAlpha: Math.Clamp(opacity, 0f, 1f)
        );
        gd.BlendState = BlendState.Additive;
        foreach (EffectPass pass in effect.CurrentTechnique.Passes)
        {
            pass.Apply();
            gd.DrawUserPrimitives(PrimitiveType.TriangleStrip, _trailStripVerts, 0, primCount);
        }

        // Проход 3: Острая раскалённая сердцевина
        if (coreWidthRatio > 0.02f)
        {
            FillTrailStripVertices(
                smoothCount, cumDist, totalLen, headRoundLenPx * 0.85f,
                maxHalfWidthPx: maxWidthPx * 0.50f * Math.Clamp(coreWidthRatio, 0.10f, 0.85f),
                widthTaperPower: widthTaperPower + 0.55f,
                alphaFadePower: alphaFadePower + 0.65f,
                tint: coreGlowColor,
                baseAlpha: Math.Clamp(opacity * 0.92f, 0f, 1f)
            );
            foreach (EffectPass pass in effect.CurrentTechnique.Passes)
            {
                pass.Apply();
                gd.DrawUserPrimitives(PrimitiveType.TriangleStrip, _trailStripVerts, 0, primCount);
            }
        }

        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            activeTransform
        );
    }

    private static void FillTrailStripVertices(
        int count,
        ReadOnlySpan<float> cumDist,
        float totalLen,
        float headRoundLenPx,
        float maxHalfWidthPx,
        float widthTaperPower,
        float alphaFadePower,
        Color tint,
        float baseAlpha)
    {
        float safeHeadLen = MathF.Max(4f, headRoundLenPx);

        for (int i = 0; i < count; i++)
        {
            float distFromHead = cumDist[i];
            float u = Math.Clamp(distFromHead / totalLen, 0f, 1f);
            float invU = 1f - u;

            // Округлое заострение к началу (0px прямо на острие -> плавный подъём по дуге синуса -> хвост в 0px!)
            float h = Math.Clamp(distFromHead / safeHeadLen, 0f, 1f);
            float headWidthEnv = MathF.Pow(MathF.Sin(h * MathHelper.PiOver2), 0.72f);
            float headAlphaEnv = MathF.Pow(h, 0.45f);

            float halfW = maxHalfWidthPx * headWidthEnv * MathF.Pow(invU, widthTaperPower);
            float alpha = baseAlpha * headAlphaEnv * MathF.Pow(invU, alphaFadePower);

            Vector2 prev = _trailSmoothBuf[Math.Max(0, i - 1)];
            Vector2 next = _trailSmoothBuf[Math.Min(count - 1, i + 1)];
            Vector2 tangent = (next - prev).SafeNormalize(Vector2.UnitX);
            Vector2 normal = new(-tangent.Y, tangent.X);

            Vector2 screenPos = _trailSmoothBuf[i] - Main.screenPosition;
            byte ab = (byte)Math.Clamp((int)MathF.Round(alpha * 255f), 0, 255);
            Color vCol = new(tint.R, tint.G, tint.B, ab);

            _trailStripVerts[i * 2] = new VertexPositionColorTexture(
                new Vector3(screenPos - normal * halfW, 0f),
                vCol,
                new Vector2(u, 0f)
            );
            _trailStripVerts[i * 2 + 1] = new VertexPositionColorTexture(
                new Vector3(screenPos + normal * halfW, 0f),
                vCol,
                new Vector2(u, 1f)
            );
        }
    }
}

public sealed class ProjectileTrailResourcesSystem : ModSystem
{
    public override void Unload() => EffectDrawing.UnloadProjectileTrailResources();
}

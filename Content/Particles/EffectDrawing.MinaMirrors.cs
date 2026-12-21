#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public readonly record struct IvoryDashScar(
        Vector2 StartWorld,
        Vector2 EndWorld,
        float Age01,
        bool IsVerticalSlam
    );

    public readonly record struct IvoryLaserSegment(
        Vector2 StartWorld,
        Vector2 EndWorld,
        float Alpha,
        bool TopEndpointIsGap,
        bool BottomEndpointIsGap
    );

    private readonly struct DeepAzureNode
    {
        public readonly Vector2 NormPos;
        public readonly float Depth;
        public readonly float Phase;
        public readonly float Speed;
        public readonly float Scale;

        public DeepAzureNode(Vector2 normPos, float depth, float phase, float speed, float scale)
        {
            NormPos = normPos;
            Depth = depth;
            Phase = phase;
            Speed = speed;
            Scale = scale;
        }
    }

    private static Texture2D? _ivoryCrystalSpikeTex;
    private static Texture2D? _ivoryVolumetricRayTex;
    private static Texture2D? _ivoryTaperedBeamTex;
    private static DeepAzureNode[]? _deepAzureNodes;
    private static int[]? _deepAzureParent;

    private static void EnsureDeepAzureNodes()
    {
        if (_deepAzureNodes != null && _deepAzureParent != null)
            return;

        const int count = 52;
        var nodes = new DeepAzureNode[count];
        var parents = new int[count];

        for (int i = 0; i < count; i++)
        {
            float hx = Hash01(i * 31.7f + 4.3f);
            float hy = Hash01(i * 57.9f + 11.1f);
            float depthLayer = (i % 3) switch
            {
                0 => 0.018f,
                1 => 0.030f,
                _ => 0.042f
            };
            float phase = Hash01(i * 19.3f + 2.7f) * MathHelper.TwoPi;
            float speed = 1.6f + Hash01(i * 41.1f + 8.9f) * 2.4f;
            float scale = 0.65f + Hash01(i * 23.5f + 6.2f) * 0.85f;
            nodes[i] = new DeepAzureNode(new Vector2(hx, hy), depthLayer, phase, speed, scale);
            parents[i] = -1;
        }

        for (int i = 0; i < count; i++)
        {
            int best = -1;
            float bestDistSq = 0.24f * 0.24f;
            for (int j = 0; j < i; j++)
            {
                if (MathF.Abs(nodes[j].Depth - nodes[i].Depth) > 0.014f)
                    continue;
                Vector2 d = nodes[j].NormPos - nodes[i].NormPos;
                float ds = d.LengthSquared();
                if (ds > 0.04f * 0.04f && ds < bestDistSq)
                {
                    bestDistSq = ds;
                    best = j;
                }
            }
            parents[i] = best;
        }

        _deepAzureNodes = nodes;
        _deepAzureParent = parents;
    }

    private static Texture2D IvoryCrystalSpikeTex
    {
        get
        {
            if (_ivoryCrystalSpikeTex is { IsDisposed: false })
                return _ivoryCrystalSpikeTex;

            const int w = 64, h = 96;
            var data = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = y / (float)(h - 1);
                float halfW = (1f - MathF.Pow(v, 0.92f)) * 0.48f;
                for (int x = 0; x < w; x++)
                {
                    float nx = (x / (float)(w - 1)) - 0.5f;
                    float ax = MathF.Abs(nx);
                    float edge = halfW - ax;
                    if (edge <= 0f)
                    {
                        data[x + y * w] = Color.Transparent;
                        continue;
                    }

                    float aa = Math.Clamp(edge * 42f, 0f, 1f);
                    float bevel = nx < 0f ? 1.0f : 0.70f;
                    float ridge = MathF.Exp(-MathF.Pow(ax / Math.Max(0.025f, halfW * 0.24f), 2f));
                    float rim = MathF.Exp(-MathF.Pow(edge / Math.Max(0.025f, halfW * 0.16f), 2f));
                    float tipGlow = MathF.Pow(v, 2.2f);
                    float lum = Math.Clamp(0.46f * bevel + 0.34f * ridge + 0.26f * rim + 0.22f * tipGlow, 0f, 1f);

                    byte c = (byte)Math.Clamp((int)(lum * 255f * aa), 0, 255);
                    byte a = (byte)Math.Clamp((int)(255f * aa), 0, 255);
                    data[x + y * w] = new Color(c, c, c, a);
                }
            }

            _ivoryCrystalSpikeTex = new Texture2D(Main.instance.GraphicsDevice, w, h);
            _ivoryCrystalSpikeTex.SetData(data);
            return _ivoryCrystalSpikeTex;
        }
    }

    /// <summary>
    /// Кэшированная текстура мягкого рассеивающегося луча света (64x128):
    /// плавно и широко исходит прямо от самой кромки рельса (без тёмного зазора и каплевидного сужения)
    /// и нежно растворяется в черноте к y=H.
    /// </summary>
    private static Texture2D IvoryVolumetricRayTex
    {
        get
        {
            if (_ivoryVolumetricRayTex is { IsDisposed: false })
                return _ivoryVolumetricRayTex;

            const int w = 64, h = 128;
            var data = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = y / (float)(h - 1);
                float baseRamp = MathHelper.SmoothStep(0f, 1f, Math.Clamp(v / 0.025f, 0f, 1f));
                float lengthFade = MathF.Pow(1f - v, 2.35f) * MathF.Exp(-v * 1.15f);
                float halfW = MathHelper.Lerp(0.32f, 0.49f, MathF.Pow(v, 0.65f));

                for (int x = 0; x < w; x++)
                {
                    float nx = (x / (float)(w - 1)) - 0.5f;
                    float radial = MathF.Abs(nx) / halfW;
                    if (radial >= 1f)
                    {
                        data[x + y * w] = Color.Transparent;
                        continue;
                    }

                    float across = MathF.Pow(1f - radial * radial, 2.65f);
                    float coreLine = MathF.Exp(-radial * radial * 12.0f) * 0.24f;
                    float lum = Math.Clamp((across * 0.82f + coreLine) * baseRamp * lengthFade, 0f, 1f);

                    byte c = (byte)Math.Clamp((int)(lum * 255f), 0, 255);
                    data[x + y * w] = new Color(c, c, c, c);
                }
            }

            _ivoryVolumetricRayTex = new Texture2D(Main.instance.GraphicsDevice, w, h);
            _ivoryVolumetricRayTex.SetData(data);
            return _ivoryVolumetricRayTex;
        }
    }

    private static Texture2D IvoryTaperedBeamTex
    {
        get
        {
            if (_ivoryTaperedBeamTex is { IsDisposed: false })
                return _ivoryTaperedBeamTex;

            const int w = 256, h = 32;
            var data = new Color[w * h];
            for (int x = 0; x < w; x++)
            {
                float u = x / (float)(w - 1);
                float endTaper = MathHelper.SmoothStep(0f, 1f, Math.Clamp(u / 0.24f, 0f, 1f))
                    * MathHelper.SmoothStep(0f, 1f, Math.Clamp((1f - u) / 0.24f, 0f, 1f));
                float widthTaper = MathF.Pow(MathF.Sin(u * MathHelper.Pi), 0.42f);

                for (int y = 0; y < h; y++)
                {
                    float ny = MathF.Abs((y / (float)(h - 1)) * 2f - 1f);
                    float localNy = ny / Math.Max(0.06f, widthTaper);
                    if (localNy >= 1f)
                    {
                        data[x + y * w] = Color.Transparent;
                        continue;
                    }

                    float across = MathF.Pow(1f - localNy * localNy, 2.1f);
                    float core = MathF.Exp(-localNy * localNy * 14f) * 0.45f;
                    float lum = Math.Clamp((across * 0.80f + core) * endTaper, 0f, 1f);
                    byte c = (byte)Math.Clamp((int)(lum * 255f), 0, 255);
                    data[x + y * w] = new Color(c, c, c, c);
                }
            }

            _ivoryTaperedBeamTex = new Texture2D(Main.instance.GraphicsDevice, w, h);
            _ivoryTaperedBeamTex.SetData(data);
            return _ivoryTaperedBeamTex;
        }
    }

    internal static void DrawIvorySideFog(
        SpriteBatch sb,
        Vector2 viewportOrigin,
        Vector2 viewportSize,
        float leftFogInnerX,
        float rightFogInnerX,
        float opacity,
        float leftAlert,
        float rightAlert,
        float alertY)
    {
        if (Main.dedServ || opacity <= 0.01f || viewportSize.X < 4f || viewportSize.Y < 4f)
            return;

        float op = Math.Clamp(opacity, 0f, 1f);
        float time = Main.GlobalTimeWrappedHourly;
        Rectangle bounds = new(
            (int)MathF.Floor(viewportOrigin.X),
            (int)MathF.Floor(viewportOrigin.Y),
            (int)MathF.Ceiling(viewportSize.X),
            (int)MathF.Ceiling(viewportSize.Y)
        );

        Effect? fx = IvoryEffect;
        EffectTechnique? mirrorTech = null;
        if (fx != null)
        {
            foreach (EffectTechnique tech in fx.Techniques)
            {
                if (tech.Name == "MirrorVeil")
                {
                    mirrorTech = tech;
                    break;
                }
            }
        }

        if (fx != null && mirrorTech != null)
        {
            fx.CurrentTechnique = mirrorTech;
            fx.Parameters["uCanvasSize"]?.SetValue(viewportSize);
            fx.Parameters["uTime"]?.SetValue(time);
            fx.Parameters["uOpacity"]?.SetValue(op);
            fx.Parameters["uPhase"]?.SetValue(alertY - viewportOrigin.Y);
            fx.Parameters["uVeil"]?.SetValue(new Vector4(
                leftFogInnerX - viewportOrigin.X,
                rightFogInnerX - viewportOrigin.X,
                Math.Clamp(leftAlert, 0f, 1f),
                Math.Clamp(rightAlert, 0f, 1f)
            ));

            sb.Begin(
                SpriteSortMode.Immediate,
                BlendState.AlphaBlend,
                SamplerState.LinearClamp,
                DepthStencilState.None,
                RasterizerState.CullNone,
                fx,
                Matrix.Identity
            );
            sb.Draw(TextureAssets.MagicPixel.Value, bounds, Color.White);
            sb.End();
            return;
        }

        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            Matrix.Identity
        );

        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Texture2D bloom = SoftBloomCircle;
        Vector2 bOrig = bloom.Size() * 0.5f;

        int leftW = Math.Max(0, (int)MathF.Round(leftFogInnerX - viewportOrigin.X));
        int rightX = (int)MathF.Round(rightFogInnerX);
        int rightW = Math.Max(0, (int)MathF.Round(viewportOrigin.X + viewportSize.X - rightFogInnerX));

        Color fogDark = new Color(6, 10, 24) * (0.94f * op);
        if (leftW > 0)
            sb.Draw(pixel, new Rectangle(bounds.X, bounds.Y, leftW, bounds.Height), fogDark);
        if (rightW > 0)
            sb.Draw(pixel, new Rectangle(rightX, bounds.Y, rightW, bounds.Height), fogDark);

        if (leftAlert > 0.02f)
        {
            Vector2 p = new(leftFogInnerX, alertY);
            sb.Draw(bloom, p, null, Emission(new Color(255, 24, 62), 0.85f * leftAlert * op),
                0f, bOrig, new Vector2(360f / bloom.Width, 320f / bloom.Height), SpriteEffects.None, 0f);
        }
        if (rightAlert > 0.02f)
        {
            Vector2 p = new(rightFogInnerX, alertY);
            sb.Draw(bloom, p, null, Emission(new Color(255, 24, 62), 0.85f * rightAlert * op),
                0f, bOrig, new Vector2(360f / bloom.Width, 320f / bloom.Height), SpriteEffects.None, 0f);
        }

        sb.End();
    }

    internal static void DrawIvoryAbyssFlash(
        SpriteBatch sb,
        Vector2 playerWorld,
        float ceilingWorld,
        float floorWorld,
        bool fromTop,
        float intensity,
        float heat01,
        Matrix worldToOutput)
    {
        if (Main.dedServ || intensity <= 0.01f)
            return;

        float a = Math.Clamp(intensity, 0f, 1f);
        float heat = Math.Clamp(heat01, 0f, 1f);
        float time = Main.GlobalTimeWrappedHourly;
        float pulse = 0.84f + 0.16f * MathF.Sin(time * (18f + heat * 12f));

        Texture2D bloom = SoftBloomCircle;
        Texture2D ray = ElongatedNeedleRay;
        Vector2 bOrig = bloom.Size() * 0.5f;
        Vector2 rOrig = new(0f, ray.Height * 0.5f);

        float sourceY = fromTop ? (ceilingWorld - 108f) : (floorWorld + 108f);
        float rimY = fromTop ? (ceilingWorld - 24f) : (floorWorld + 24f);

        Vector2 sourceOut = Vector2.Transform(new Vector2(playerWorld.X, sourceY) - Main.screenPosition, worldToOutput);
        Vector2 rimOut = Vector2.Transform(new Vector2(playerWorld.X, rimY) - Main.screenPosition, worldToOutput);
        Vector2 playerOut = Vector2.Transform(playerWorld - Main.screenPosition, worldToOutput);

        Vector2 toPlayer = playerOut - sourceOut;
        float distToPlayer = Math.Max(60f, toPlayer.Length());
        float aimAngle = toPlayer.LengthSquared() > 4f
            ? toPlayer.ToRotation()
            : (fromTop ? MathHelper.PiOver2 : -MathHelper.PiOver2);

        Color deepCrimson = new(220, 12, 46);
        Color hotRuby = new(255, 56, 92);
        Color warmGold = Color.Lerp(new Color(255, 168, 172), new Color(255, 214, 138), heat);

        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            Matrix.Identity
        );

        sb.Draw(bloom, sourceOut, null, Emission(deepCrimson, 0.52f * a * pulse),
            0f, bOrig, new Vector2(720f / bloom.Width, 340f / bloom.Height), SpriteEffects.None, 0f);
        sb.Draw(bloom, Vector2.Lerp(sourceOut, rimOut, 0.45f), null, Emission(hotRuby, 0.46f * a * pulse),
            0f, bOrig, new Vector2(460f / bloom.Width, 230f / bloom.Height), SpriteEffects.None, 0f);
        sb.Draw(bloom, sourceOut, null, Emission(warmGold, 0.28f * a * a * pulse),
            0f, bOrig, new Vector2(220f / bloom.Width, 120f / bloom.Height), SpriteEffects.None, 0f);

        const int rayCount = 13;
        for (int i = 0; i < rayCount; i++)
        {
            float frac = (i / (float)(rayCount - 1)) * 2f - 1f;
            float centerWeight = 1f - 0.58f * frac * frac;
            float sway = MathF.Sin(time * (4.2f + (i % 4) * 1.3f) + i * 1.9f) * 0.045f;
            float rayAngle = aimAngle + frac * 0.68f + sway;

            float waveBreath = 0.72f + 0.28f * MathF.Sin(time * (8.5f + (i % 3) * 2.4f) + i * 2.7f);
            float rayLen = (distToPlayer * (1.28f + 0.35f * centerWeight) + 75f * heat) * waveBreath;
            float rayThick = (46f + 36f * centerWeight + 18f * heat) * (0.75f + 0.25f * a);
            float rayAlpha = (0.14f + 0.24f * centerWeight) * a * waveBreath * pulse;

            Vector2 midShaft = sourceOut + rayAngle.ToRotationVector2() * (rayLen * 0.44f);
            sb.Draw(bloom, midShaft, null, Emission(deepCrimson, rayAlpha * 0.72f),
                rayAngle, bOrig, new Vector2((rayLen * 1.05f) / bloom.Width, (rayThick * 1.45f) / bloom.Height),
                SpriteEffects.None, 0f);

            sb.Draw(ray, sourceOut, null, Emission(hotRuby, rayAlpha * 0.95f),
                rayAngle, rOrig, new Vector2((rayLen * 0.96f) / ray.Width, (rayThick * 0.52f) / ray.Height),
                SpriteEffects.None, 0f);

            if ((i & 1) == 0)
            {
                sb.Draw(ray, sourceOut, null, Emission(warmGold, rayAlpha * 0.55f * a),
                    rayAngle, rOrig, new Vector2((rayLen * 0.72f) / ray.Width, (rayThick * 0.22f) / ray.Height),
                    SpriteEffects.None, 0f);
            }
        }

        sb.End();
    }

    private static void DrawIvoryOutwardScatteringRays(
        SpriteBatch sb,
        float startXWorld,
        float endXWorld,
        float ceilingWorld,
        float floorWorld,
        float heat01,
        float opacity)
    {
        if (opacity <= 0.01f)
            return;

        float heat = Math.Clamp(heat01, 0f, 1f);
        float time = Main.GlobalTimeWrappedHourly;
        Texture2D rayTex = IvoryVolumetricRayTex;
        Vector2 origin = new(rayTex.Width * 0.5f, 0f);

        Color softAzure = new(132, 218, 255);
        Color softPearl = new(246, 250, 255);
        Color softRose = new(255, 132, 168);
        Color softGold = new(255, 218, 162);

        float step = MathHelper.Lerp(108f, 68f, heat);
        float firstX = MathF.Floor(startXWorld / step) * step;

        for (int side = 0; side < 2; side++)
        {
            bool goUp = side == 0;
            float baseRot = goUp ? MathHelper.Pi : 0f;
            float baseY = goUp ? (ceilingWorld - 1f) : (floorWorld + 1f);

            for (float wx = firstX; wx <= endXWorld + step; wx += step)
            {
                int idx = (int)MathF.Round(wx / step);
                float h0 = Hash01(idx * 23.17f + side * 41.3f);
                float h1 = Hash01(idx * 51.43f + side * 13.7f);
                float h2 = Hash01(idx * 11.89f + side * 67.1f);

                float sway = MathF.Sin(time * (0.95f + 1.4f * heat + h2 * 0.8f) + h0 * MathHelper.TwoPi) * 0.14f;
                float fan = (h1 - 0.5f) * 0.24f + sway;
                float breath = 0.62f + 0.38f * (0.5f + 0.5f * MathF.Sin(time * (1.8f + 3.2f * heat) + h1 * MathHelper.TwoPi));

                float len = MathHelper.Lerp(165f, 405f, heat) * (0.68f + 0.56f * h0) * (0.82f + 0.26f * breath);
                float width = MathHelper.Lerp(74f, 148f, heat) * (0.72f + 0.58f * h2);
                float alpha = MathHelper.Lerp(0.14f, 0.32f, heat) * (0.65f + 0.45f * breath) * opacity;

                Color outerTint = (idx % 3 == 0)
                    ? Color.Lerp(softAzure, softGold, heat * 0.68f)
                    : Color.Lerp(softAzure, softRose, heat * 0.62f);

                Vector2 posSc = new Vector2(wx + (h2 - 0.5f) * 28f, baseY) - Main.screenPosition;

                sb.Draw(
                    rayTex, posSc, null, Emission(outerTint, alpha),
                    baseRot + fan, origin,
                    new Vector2(width / rayTex.Width, len / rayTex.Height),
                    SpriteEffects.None, 0f
                );

                if ((idx & 1) == 0)
                {
                    sb.Draw(
                        rayTex, posSc, null, Emission(Color.Lerp(softPearl, outerTint, 0.22f), alpha * 0.72f),
                        baseRot + fan * 0.85f, origin,
                        new Vector2((width * 0.42f) / rayTex.Width, (len * 0.76f) / rayTex.Height),
                        SpriteEffects.None, 0f
                    );
                }
            }
        }
    }

    internal static void DrawIvoryStarLaserBarriers(
        SpriteBatch sb,
        ReadOnlySpan<IvoryLaserSegment> segments,
        float opacity,
        Matrix transformMatrix)
    {
        if (Main.dedServ || opacity <= 0.01f || segments.Length == 0)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Texture2D ribbon = SoftBeamRibbon;
        Texture2D ray = ElongatedNeedleRay;
        Texture2D diamond = SoftSharpDiamond;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);
        Vector2 rayOrig = new(0f, ray.Height * 0.5f);
        Vector2 diamOrig = diamond.Size() * 0.5f;

        Color darkInk = new(16, 4, 22);
        Color astralMagenta = new(242, 26, 98);
        Color laserCrimson = new(255, 22, 62);
        Color starGold = new(255, 218, 128);
        Color starAzure = new(118, 228, 255);
        Color whiteHot = new(255, 250, 254);

        for (int i = 0; i < segments.Length; i++)
        {
            ref readonly IvoryLaserSegment seg = ref segments[i];
            float a = Math.Clamp(seg.Alpha * opacity, 0f, 1f);
            if (a <= 0.015f) continue;

            Vector2 p0 = seg.StartWorld - Main.screenPosition;
            Vector2 p1 = seg.EndWorld - Main.screenPosition;
            Vector2 delta = p1 - p0;
            float len = delta.Length();
            if (len < 6f) continue;

            float rot = delta.ToRotation();
            float pulse = 0.88f + 0.12f * MathF.Sin(time * 16f + i * 2.1f);

            DrawAlchemicalBeam(
                sb, seg.StartWorld, rot, len, 19f * pulse, time, i * 3.7f,
                darkInk, astralMagenta, starGold, a * 0.92f,
                scrollSpeed: 11.5f, drawNozzleBloom: false, transformMatrix: transformMatrix
            );

            sb.Draw(ribbon, p0, null, Emission(laserCrimson, 0.44f * a * pulse),
                rot, ribOrig, new Vector2(len / ribbon.Width, 38f / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(ray, p0, null, Emission(starGold, 0.65f * a),
                rot, rayOrig, new Vector2(len / ray.Width, 5.2f / ray.Height), SpriteEffects.None, 0f);
            sb.Draw(ray, p0, null, Emission(whiteHot, 0.98f * a),
                rot, rayOrig, new Vector2(len / ray.Width, 2.4f / ray.Height), SpriteEffects.None, 0f);

            if (len > 48f)
            {
                DrawUltraHDLightning(
                    sb: sb,
                    startScreenPos: p0,
                    endScreenPos: p1,
                    seed: MathF.Floor(time * 20f) * 2.3f + i * 13.7f,
                    thicknessPx: 1.55f,
                    maxDisplacementPx: 10f,
                    opacity: 0.62f * a,
                    darkShadowColor: darkInk,
                    primaryGlowColor: starAzure,
                    coreColor: whiteHot,
                    spawnBranches: false
                );
            }

            int nodes = Math.Clamp((int)(len / 92f), 1, 5);
            for (int n = 0; n < nodes; n++)
            {
                float u = ((n + 0.5f) / nodes + time * 0.62f) % 1f;
                Vector2 np = Vector2.Lerp(p0, p1, u);
                float nf = MathF.Sin(u * MathHelper.Pi) * a;
                Color nodeCol = (n & 1) == 0 ? starGold : starAzure;
                sb.Draw(diamond, np, null, Emission(nodeCol, 0.90f * nf),
                    rot, diamOrig, new Vector2(20f / diamond.Width, 6.2f / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(diamond, np, null, Emission(whiteHot, 0.96f * nf),
                    rot + MathHelper.PiOver2, diamOrig, new Vector2(13f / diamond.Width, 3.0f / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(ray, np, null, Emission(nodeCol, 0.34f * nf),
                    0f, rayOrig, new Vector2(36f / ray.Width, 2.2f / ray.Height), SpriteEffects.None, 0f);
            }

            void DrawAnchorStar(Vector2 pos, bool isGapEdge)
            {
                if (!isGapEdge)
                {
                    float railPulse = 0.92f + 0.08f * MathF.Sin(time * 11f + i * 1.7f);
                    float hArm = 104f * railPulse;
                    float vArm = 86f * railPulse;
                    float outerT = 11.5f;
                    float innerT = 4.6f;

                    sb.Draw(diamond, pos, null, Emission(Color.White, 0.84f * a),
                        0f, diamOrig, new Vector2(hArm / diamond.Width, outerT / diamond.Height), SpriteEffects.None, 0f);
                    sb.Draw(diamond, pos, null, Emission(Color.White, 0.84f * a),
                        MathHelper.PiOver2, diamOrig, new Vector2(vArm / diamond.Width, outerT / diamond.Height), SpriteEffects.None, 0f);
                    sb.Draw(diamond, pos, null, Emission(Color.White, 1.0f * a),
                        0f, diamOrig, new Vector2((hArm * 0.76f) / diamond.Width, innerT / diamond.Height), SpriteEffects.None, 0f);
                    sb.Draw(diamond, pos, null, Emission(Color.White, 1.0f * a),
                        MathHelper.PiOver2, diamOrig, new Vector2((vArm * 0.76f) / diamond.Width, innerT / diamond.Height), SpriteEffects.None, 0f);

                    sb.Draw(diamond, pos, null, Emission(Color.White, 0.62f * a),
                        MathHelper.PiOver4, diamOrig, new Vector2((vArm * 0.44f) / diamond.Width, 3.2f / diamond.Height), SpriteEffects.None, 0f);
                    sb.Draw(diamond, pos, null, Emission(Color.White, 0.62f * a),
                        -MathHelper.PiOver4, diamOrig, new Vector2((vArm * 0.44f) / diamond.Width, 3.2f / diamond.Height), SpriteEffects.None, 0f);
                    return;
                }

                float sz = 62f;
                float spin = time * 1.65f;
                Color armC = Color.Lerp(starGold, starAzure, 0.42f);

                sb.Draw(diamond, pos, null, Emission(starAzure, 0.78f * a),
                    spin + MathHelper.PiOver4, diamOrig, new Vector2((sz * 0.72f) / diamond.Width, (sz * 0.14f) / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(diamond, pos, null, Emission(starAzure, 0.78f * a),
                    spin - MathHelper.PiOver4, diamOrig, new Vector2((sz * 0.72f) / diamond.Width, (sz * 0.14f) / diamond.Height), SpriteEffects.None, 0f);

                sb.Draw(diamond, pos, null, Emission(armC, 0.98f * a),
                    spin, diamOrig, new Vector2(sz / diamond.Width, (sz * 0.21f) / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(diamond, pos, null, Emission(armC, 0.98f * a),
                    spin + MathHelper.PiOver2, diamOrig, new Vector2(sz / diamond.Width, (sz * 0.21f) / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(diamond, pos, null, Emission(whiteHot, 1.0f * a),
                    spin, diamOrig, new Vector2((sz * 0.66f) / diamond.Width, (sz * 0.10f) / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(diamond, pos, null, Emission(whiteHot, 1.0f * a),
                    spin + MathHelper.PiOver2, diamOrig, new Vector2((sz * 0.66f) / diamond.Width, (sz * 0.10f) / diamond.Height), SpriteEffects.None, 0f);
            }

            DrawAnchorStar(p0, seg.TopEndpointIsGap);
            DrawAnchorStar(p1, seg.BottomEndpointIsGap);
        }
    }

    internal static void DrawIvorySanctumBackground(
        SpriteBatch sb,
        float ceilingWorld,
        float floorWorld,
        float heat01,
        float opacity,
        Matrix worldToViewport)
    {
        if (Main.dedServ || opacity <= 0.01f)
            return;

        float op = Math.Clamp(opacity, 0f, 1f);
        EnsureAbyssNodes();

        sb.End();
        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            worldToViewport
        );

        DrawIvoryCorridorConstellations(sb, ceilingWorld, floorWorld, heat01, op);

        sb.End();
        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            Matrix.Identity
        );
    }

    private static void DrawIvoryCorridorConstellations(
        SpriteBatch sb,
        float ceilingWorld,
        float floorWorld,
        float heat01,
        float opacity)
    {
        float time = Main.GlobalTimeWrappedHourly;
        float heat = Math.Clamp(heat01, 0f, 1f);
        float corridorOp = opacity * MathHelper.Lerp(1.0f, 0.56f, heat);
        Rectangle bounds = GetFullViewportRect(minPaddingPx: 220);
        float spanW = Math.Max(1f, bounds.Width);
        float spanH = Math.Max(1f, bounds.Height);
        Vector2 cam = Main.screenPosition;

        Texture2D ribbon = SoftBeamRibbon;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D bloom = SoftBloomCircle;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);

        Color starAzure = Color.Lerp(new Color(138, 218, 255), new Color(255, 118, 138), heat * 0.35f);
        Color starGold = new(255, 220, 148);
        Color starWhite = new(244, 248, 255);

        int count = _abyssNodes.Length;
        Span<Vector2> pos = stackalloc Vector2[count];
        Span<bool> inside = stackalloc bool[count];

        for (int i = 0; i < count; i++)
        {
            ref readonly AbyssDepthNode n = ref _abyssNodes[i];
            float depth = 0.08f + (n.Depth * 0.52f);
            float driftX = MathF.Sin(time * 0.28f * depth + n.Phase) * (12f * depth);
            float driftY = MathF.Cos(time * 0.22f * depth + n.Phase) * (8f * depth);
            float sx = bounds.X + (((n.NormPos.X * spanW - cam.X * depth + driftX) % spanW + spanW) % spanW);
            float sy = bounds.Y + (((n.NormPos.Y * spanH - cam.Y * depth + driftY) % spanH + spanH) % spanH);

            Vector2 sc = new(sx, sy);
            pos[i] = sc;
            Vector2 w = sc + cam;
            inside[i] = w.Y > ceilingWorld + 10f && w.Y < floorWorld - 10f;
        }

        for (int i = 0; i < count; i++)
        {
            if (!inside[i]) continue;
            int parent = _constellationParent[i];
            if (parent < 0 || !inside[parent]) continue;

            Vector2 a = pos[parent];
            Vector2 b = pos[i];
            Vector2 d = b - a;
            float len = d.Length();
            if (len < 10f || len > 320f) continue;

            ref readonly AbyssDepthNode n = ref _abyssNodes[i];
            float layerAlpha = MathHelper.Lerp(0.14f, 0.44f, n.Depth) * corridorOp;
            float shimmer = 0.80f + 0.20f * MathF.Sin(time * 2.0f + n.Phase);
            Color lineCol = (i % 4 == 0) ? starGold : starAzure;

            float rot = d.ToRotation();
            float w = MathHelper.Lerp(1.0f, 2.0f, n.Depth);
            sb.Draw(ribbon, a, null, Emission(lineCol, 0.30f * layerAlpha * shimmer),
                rot, ribOrig, new Vector2(len / ribbon.Width, (w * 3.0f) / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(ribbon, a, null, Emission(starWhite, 0.48f * layerAlpha * shimmer),
                rot, ribOrig, new Vector2(len / ribbon.Width, (w * 0.8f) / ribbon.Height), SpriteEffects.None, 0f);
        }

        for (int i = 0; i < count; i++)
        {
            if (!inside[i]) continue;
            ref readonly AbyssDepthNode n = ref _abyssNodes[i];
            float twinkle = 0.52f + 0.48f * (0.5f + 0.5f * MathF.Sin(time * (n.Speed * 0.55f) + n.Phase));
            float a = MathHelper.Lerp(0.24f, 0.72f, n.Depth) * twinkle * corridorOp;
            float sz = MathHelper.Lerp(4.0f, 12.5f, n.Depth) * (0.85f + 0.15f * twinkle);
            Color col = (i % 4 == 0) ? starGold : starAzure;

            sb.Draw(bloom, pos[i], null, Emission(col, 0.22f * a),
                0f, bloom.Size() * 0.5f, (sz * 2.0f) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(diamond, pos[i], null, Emission(col, 0.76f * a),
                0f, diamond.Size() * 0.5f, new Vector2((sz * 1.25f) / diamond.Width, (sz * 0.20f) / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, pos[i], null, Emission(col, 0.76f * a),
                MathHelper.PiOver2, diamond.Size() * 0.5f, new Vector2((sz * 1.25f) / diamond.Width, (sz * 0.20f) / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, pos[i], null, Emission(starWhite, 0.82f * a),
                0f, diamond.Size() * 0.5f, new Vector2((sz * 0.65f) / diamond.Width, (sz * 0.11f) / diamond.Height), SpriteEffects.None, 0f);
        }
    }

    private static void DrawIvoryDeepestAzureConstellationLayer(
        SpriteBatch sb,
        float ceilingWorld,
        float floorWorld,
        float heat01,
        float opacity,
        Rectangle bounds,
        Vector2 cam,
        float time)
    {
        EnsureDeepAzureNodes();
        var nodes = _deepAzureNodes!;
        var parents = _deepAzureParent!;

        float heat = Math.Clamp(heat01, 0f, 1f);
        float spanW = Math.Max(1f, bounds.Width);
        float spanH = Math.Max(1f, bounds.Height);

        Texture2D ribbon = SoftBeamRibbon;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D bloom = SoftBloomCircle;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);
        Vector2 diamOrig = diamond.Size() * 0.5f;
        Vector2 bloomOrig = bloom.Size() * 0.5f;

        Color deepAzure = new(44, 138, 242);
        Color brightAzure = new(118, 224, 255);
        Color iceWhite = new(238, 250, 255);

        int count = nodes.Length;
        Span<Vector2> screenPos = stackalloc Vector2[count];
        Span<byte> zone = stackalloc byte[count];
        Span<float> starFlare = stackalloc float[count];

        for (int i = 0; i < count; i++)
        {
            ref readonly DeepAzureNode n = ref nodes[i];
            float driftX = MathF.Sin(time * 0.18f + n.Phase) * (9f * (1f + heat * 1.4f));
            float driftY = MathF.Cos(time * 0.14f + n.Phase) * (7f * (1f + heat * 1.4f));
            float sx = bounds.X + (((n.NormPos.X * spanW - cam.X * n.Depth + driftX) % spanW + spanW) % spanW);
            float sy = bounds.Y + (((n.NormPos.Y * spanH - cam.Y * n.Depth + driftY) % spanH + spanH) % spanH);

            Vector2 sc = new(sx, sy);
            screenPos[i] = sc;
            Vector2 w = sc + cam;

            if (w.Y < ceilingWorld - 10f) zone[i] = 1;
            else if (w.Y > floorWorld + 10f) zone[i] = 2;
            else zone[i] = 0;

            float wave = 0.5f + 0.5f * MathF.Sin(time * (n.Speed * (0.9f + heat * 4.5f)) + n.Phase);
            starFlare[i] = MathF.Pow(wave, MathHelper.Lerp(1.5f, 5.2f, heat));
        }

        for (int i = 0; i < count; i++)
        {
            byte z = zone[i];
            if (z == 0) continue;
            int p = parents[i];
            if (p < 0 || zone[p] != z) continue;

            Vector2 a = screenPos[p];
            Vector2 b = screenPos[i];
            Vector2 d = b - a;
            float len = d.Length();
            if (len < 8f || len > 420f) continue;

            float linkPulse = 0.55f + 0.45f * Math.Max(starFlare[i], starFlare[p]);
            float alpha = MathHelper.Lerp(0.28f, 0.72f, heat) * linkPulse * opacity;
            float ang = d.ToRotation();
            float w = MathHelper.Lerp(1.2f, 2.5f, heat);

            sb.Draw(ribbon, a, null, Emission(deepAzure, 0.48f * alpha),
                ang, ribOrig, new Vector2(len / ribbon.Width, (w * 3.6f) / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(ribbon, a, null, Emission(brightAzure, 0.78f * alpha),
                ang, ribOrig, new Vector2(len / ribbon.Width, (w * 0.95f) / ribbon.Height), SpriteEffects.None, 0f);
        }

        for (int i = 0; i < count; i++)
        {
            if (zone[i] == 0) continue;
            ref readonly DeepAzureNode n = ref nodes[i];
            Vector2 sc = screenPos[i];
            float f = starFlare[i];
            float baseA = (0.34f + 0.48f * f + heat * 0.55f * f) * opacity;
            float alpha = Math.Clamp(baseA, 0f, 1f);
            float sz = (9.5f * n.Scale) * (0.78f + 0.34f * f + 0.92f * f * heat);

            sb.Draw(bloom, sc, null, Emission(deepAzure, Math.Clamp(0.28f * alpha + 0.34f * f * heat, 0f, 1f)),
                0f, bloomOrig, (sz * (2.2f + 1.1f * f * heat)) / bloom.Width, SpriteEffects.None, 0f);

            sb.Draw(diamond, sc, null, Emission(brightAzure, alpha),
                0f, diamOrig, new Vector2((sz * 1.45f) / diamond.Width, (sz * 0.22f) / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, sc, null, Emission(brightAzure, alpha),
                MathHelper.PiOver2, diamOrig, new Vector2((sz * 1.45f) / diamond.Width, (sz * 0.22f) / diamond.Height), SpriteEffects.None, 0f);

            if (heat > 0.22f && f > 0.30f)
            {
                float burstA = Math.Clamp((f - 0.25f) * heat * 1.3f * opacity, 0f, 1f);
                float spin = time * 0.6f + n.Phase;
                sb.Draw(diamond, sc, null, Emission(iceWhite, burstA),
                    spin + MathHelper.PiOver4, diamOrig, new Vector2((sz * 1.15f) / diamond.Width, (sz * 0.14f) / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(diamond, sc, null, Emission(iceWhite, burstA),
                    spin - MathHelper.PiOver4, diamOrig, new Vector2((sz * 1.15f) / diamond.Width, (sz * 0.14f) / diamond.Height), SpriteEffects.None, 0f);
            }

            sb.Draw(diamond, sc, null, Emission(iceWhite, Math.Clamp(alpha * 1.05f, 0f, 1f)),
                0f, diamOrig, new Vector2((sz * 0.72f) / diamond.Width, (sz * 0.12f) / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, sc, null, Emission(iceWhite, Math.Clamp(alpha * 1.05f, 0f, 1f)),
                MathHelper.PiOver2, diamOrig, new Vector2((sz * 0.72f) / diamond.Width, (sz * 0.12f) / diamond.Height), SpriteEffects.None, 0f);
        }
    }

    private static void DrawIvoryOuterAbyssMaskAndParallax(
        SpriteBatch sb,
        float ceilingWorld,
        float floorWorld,
        float heat01,
        float opacity)
    {
        EnsureAbyssNodes();
        float time = Main.GlobalTimeWrappedHourly;
        float heat = Math.Clamp(heat01, 0f, 1f);
        Rectangle bounds = GetFullViewportRect(minPaddingPx: 260);
        float spanW = Math.Max(1f, bounds.Width);
        float spanH = Math.Max(1f, bounds.Height);
        Vector2 cam = Main.screenPosition;

        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Texture2D ribbon = SoftBeamRibbon;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D bloom = SoftBloomCircle;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);
        Vector2 diamOrig = diamond.Size() * 0.5f;
        Vector2 bloomOrig = bloom.Size() * 0.5f;

        float screenLeftW = cam.X - 420f;
        float screenRightW = cam.X + Main.screenWidth / Math.Max(0.5f, Main.GameViewMatrix.Zoom.X) + 420f;
        float bandW = Math.Max(64f, screenRightW - screenLeftW);
        const float outerH = 1800f;

        Vector2 ceilLeftSc = new Vector2(screenLeftW, ceilingWorld) - cam;
        Vector2 floorLeftSc = new Vector2(screenLeftW, floorWorld) - cam;
        Color black = Color.Black * opacity;

        sb.Draw(pixel, new Rectangle(
            (int)MathF.Floor(ceilLeftSc.X),
            (int)MathF.Floor(ceilLeftSc.Y - outerH),
            (int)MathF.Ceiling(bandW),
            (int)outerH), black);

        sb.Draw(pixel, new Rectangle(
            (int)MathF.Floor(floorLeftSc.X),
            (int)MathF.Floor(floorLeftSc.Y),
            (int)MathF.Ceiling(bandW),
            (int)outerH), black);

        DrawIvoryDeepestAzureConstellationLayer(sb, ceilingWorld, floorWorld, heat, opacity, bounds, cam, time);

        Color abyssAzure = Color.Lerp(new Color(122, 206, 255), new Color(255, 138, 92), heat * 0.65f);
        Color abyssCrimson = new(255, 24, 62);
        Color abyssWhite = new(250, 248, 255);

        int count = _abyssNodes.Length;
        Span<Vector2> screenPos = stackalloc Vector2[count];
        Span<byte> zone = stackalloc byte[count];
        float driftMult = 1f + heat * 2.1f;

        for (int i = 0; i < count; i++)
        {
            ref readonly AbyssDepthNode n = ref _abyssNodes[i];
            float driftX = MathF.Sin(time * 0.42f * n.Depth * driftMult + n.Phase) * (18f * n.Depth);
            float driftY = MathF.Cos(time * 0.34f * n.Depth * driftMult + n.Phase) * (14f * n.Depth);
            float sx = bounds.X + (((n.NormPos.X * spanW - cam.X * n.Depth + driftX) % spanW + spanW) % spanW);
            float sy = bounds.Y + (((n.NormPos.Y * spanH - cam.Y * n.Depth + driftY) % spanH + spanH) % spanH);

            Vector2 sc = new(sx, sy);
            screenPos[i] = sc;
            Vector2 w = sc + cam;

            if (w.Y < ceilingWorld - 10f) zone[i] = 1;
            else if (w.Y > floorWorld + 10f) zone[i] = 2;
            else zone[i] = 0;
        }

        for (int i = 0; i < count; i++)
        {
            byte z = zone[i];
            if (z == 0) continue;
            int parent = _constellationParent[i];
            if (parent < 0 || zone[parent] != z) continue;

            Vector2 a = screenPos[parent];
            Vector2 b = screenPos[i];
            Vector2 delta = b - a;
            float len = delta.Length();
            if (len < 8f || len > 380f) continue;

            ref readonly AbyssDepthNode n = ref _abyssNodes[i];
            float pulse = 0.72f + 0.28f * MathF.Sin(time * (2.2f + heat * 10f) + n.Phase);
            float depthAlpha = MathHelper.Lerp(0.28f, 0.94f, (n.Depth - 0.05f) / 0.68f) * pulse * opacity;
            Color lineCol = (n.IsRed || (heat > 0.45f && (i % 3 == 0)))
                ? Color.Lerp(abyssAzure, abyssCrimson, Math.Max(n.IsRed ? 0.65f : 0f, heat))
                : abyssWhite;
            float w = MathHelper.Lerp(1.4f, 3.6f, n.Depth);
            float ang = delta.ToRotation();

            sb.Draw(ribbon, a, null, Emission(lineCol, 0.38f * depthAlpha),
                ang, ribOrig, new Vector2(len / ribbon.Width, (w * 3.4f) / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(ribbon, a, null, Emission(abyssWhite, 0.74f * depthAlpha),
                ang, ribOrig, new Vector2(len / ribbon.Width, (w * 1.0f) / ribbon.Height), SpriteEffects.None, 0f);
        }

        int glyphCount = AbyssGlyphs.Length;
        for (int i = 0; i < count; i++)
        {
            if (zone[i] == 0) continue;
            ref readonly AbyssDepthNode n = ref _abyssNodes[i];
            Vector2 sc = screenPos[i];

            float rawWave = 0.5f + 0.5f * MathF.Sin(time * (n.Speed * (1f + heat * 4.8f)) + n.Phase);
            float sharpFlash = MathF.Pow(rawWave, MathHelper.Lerp(1.5f, 5.8f, heat));
            float depthLight = MathHelper.Lerp(0.26f, 0.96f, (n.Depth - 0.05f) / 0.68f);

            bool heatedRed = n.IsRed || (heat > 0.35f && (i % 2 == 0));
            Color col = heatedRed ? Color.Lerp(abyssAzure, abyssCrimson, Math.Max(n.IsRed ? 0.55f : 0f, heat)) : abyssWhite;

            if (!n.IsStar)
            {
                int glyphIdx = n.GlyphIdx;
                float switchFlick = 0f;
                if (heat > 0.05f && glyphCount > 1)
                {
                    float charRate = MathHelper.Lerp(2.0f, 28.0f, MathF.Pow(heat, 1.35f)) * (0.75f + 0.55f * Hash01(i * 13.7f));
                    float charClock = time * charRate + n.Phase * 11.3f;
                    int stepIdx = (int)MathF.Floor(charClock);
                    float stepFrac = charClock - stepIdx;
                    float chanceGate = MathHelper.Lerp(0.35f, 1.0f, heat);
                    if (Hash01(stepIdx * 19.1f + i * 7.3f) <= chanceGate)
                    {
                        int jump = stepIdx + (int)(Hash01(stepIdx * 3.7f + i * 2.1f) * glyphCount);
                        glyphIdx = ((n.GlyphIdx + jump) % glyphCount + glyphCount) % glyphCount;
                        if (stepFrac < 0.28f)
                            switchFlick = 1f - stepFrac / 0.28f;
                    }
                }

                float twinkle = 0.44f + 0.56f * rawWave + 0.40f * switchFlick * heat;
                float alpha = Math.Clamp(opacity * twinkle * depthLight, 0f, 1f);
                if (alpha <= 0.03f) continue;

                Color glyphCol = Color.Lerp(col, abyssWhite, switchFlick * heat * 0.72f);
                float glyphScale = n.Scale * (1.75f + 0.22f * switchFlick * heat);
                float glyphRot = MathF.Sin(time * (0.55f + heat * 1.1f) + n.Phase) * 0.24f;
                float cRot = MathF.Cos(glyphRot), sRot = MathF.Sin(glyphRot);
                Vector4[] strokes = AbyssGlyphs[glyphIdx];

                if (n.Depth > 0.20f || switchFlick > 0.2f)
                {
                    sb.Draw(bloom, sc, null, Emission(glyphCol, Math.Clamp((0.22f + 0.22f * heat + 0.24f * switchFlick * heat) * alpha, 0f, 1f)),
                        0f, bloomOrig, (26f * glyphScale) / bloom.Width, SpriteEffects.None, 0f);
                }

                float strokeW = Math.Clamp(1.30f * n.Scale * (1f + 0.25f * switchFlick * heat), 1.1f, 3.8f);
                for (int s = 0; s < strokes.Length; s++)
                {
                    Vector4 seg = strokes[s];
                    Vector2 a = sc + new Vector2(seg.X * cRot - seg.Y * sRot, seg.X * sRot + seg.Y * cRot) * glyphScale;
                    Vector2 b = sc + new Vector2(seg.Z * cRot - seg.W * sRot, seg.Z * sRot + seg.W * cRot) * glyphScale;
                    Vector2 d = b - a;
                    float len = d.Length();
                    if (len < 0.5f) continue;

                    float rot = d.ToRotation();
                    sb.Draw(pixel, a, new Rectangle(0, 0, 1, 1), Emission(glyphCol, 0.88f * alpha),
                        rot, new Vector2(0f, 0.5f), new Vector2(len, strokeW), SpriteEffects.None, 0f);
                    if (n.Depth > 0.28f || switchFlick > 0.1f)
                    {
                        sb.Draw(pixel, a, new Rectangle(0, 0, 1, 1), Emission(abyssWhite, Math.Clamp((0.52f + 0.42f * switchFlick * heat) * alpha, 0f, 1f)),
                            rot, new Vector2(0f, 0.5f), new Vector2(len, strokeW * 0.44f), SpriteEffects.None, 0f);
                    }
                }
            }
            else
            {
                float flareBoost = sharpFlash * heat * 1.45f;
                float twinkle = MathHelper.Lerp(0.35f, 1.0f, rawWave) + flareBoost;
                float alpha = Math.Clamp(opacity * twinkle * depthLight, 0f, 1f);
                if (alpha <= 0.03f) continue;

                float size = (12.5f * n.Scale) * (0.76f + 0.34f * rawWave + 1.05f * sharpFlash * heat);
                Color starCol = Color.Lerp(col, abyssWhite, sharpFlash * heat * 0.55f);

                sb.Draw(bloom, sc, null, Emission(starCol, Math.Clamp((0.32f + 0.46f * sharpFlash * heat) * alpha, 0f, 1f)),
                    0f, bloomOrig, (size * (2.2f + 0.9f * sharpFlash * heat)) / bloom.Width, SpriteEffects.None, 0f);

                sb.Draw(diamond, sc, null, Emission(starCol, alpha),
                    0f, diamOrig, new Vector2((size * 1.45f) / diamond.Width, (size * 0.24f) / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(diamond, sc, null, Emission(starCol, alpha),
                    MathHelper.PiOver2, diamOrig, new Vector2((size * 1.45f) / diamond.Width, (size * 0.24f) / diamond.Height), SpriteEffects.None, 0f);

                if (heat > 0.18f && sharpFlash > 0.28f)
                {
                    float burstA = Math.Clamp((sharpFlash - 0.22f) * heat * 1.35f * opacity, 0f, 1f);
                    float spin = time * 1.4f + n.Phase;
                    sb.Draw(diamond, sc, null, Emission(abyssWhite, burstA),
                        spin + MathHelper.PiOver4, diamOrig, new Vector2((size * 1.28f) / diamond.Width, (size * 0.15f) / diamond.Height), SpriteEffects.None, 0f);
                    sb.Draw(diamond, sc, null, Emission(abyssWhite, burstA),
                        spin - MathHelper.PiOver4, diamOrig, new Vector2((size * 1.28f) / diamond.Width, (size * 0.15f) / diamond.Height), SpriteEffects.None, 0f);
                }

                sb.Draw(diamond, sc, null, Emission(abyssWhite, Math.Clamp(alpha * 1.05f, 0f, 1f)),
                    0f, diamOrig, new Vector2((size * 0.82f) / diamond.Width, (size * 0.13f) / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(diamond, sc, null, Emission(abyssWhite, Math.Clamp(alpha * 1.05f, 0f, 1f)),
                    MathHelper.PiOver2, diamOrig, new Vector2((size * 0.82f) / diamond.Width, (size * 0.13f) / diamond.Height), SpriteEffects.None, 0f);
            }
        }
    }

    internal static void DrawIvoryActTransitionSpectacle(
        SpriteBatch sb,
        Vector2 playerWorld,
        float ceilingWorld,
        float floorWorld,
        float transition01,
        Matrix transformMatrix)
    {
        if (Main.dedServ || transition01 <= 0.005f || transition01 >= 0.995f)
            return;

        float t = Math.Clamp(transition01, 0f, 1f);
        float time = Main.GlobalTimeWrappedHourly;
        float env = MathF.Sin(t * MathHelper.Pi);
        float slam = MathHelper.SmoothStep(0f, 1f, Math.Clamp(t / 0.62f, 0f, 1f));

        Color darkInk = new(14, 4, 24);
        Color azure = new(118, 224, 255);
        Color crimson = new(255, 28, 72);
        Color gold = new(255, 214, 122);
        Color white = Color.White;

        float ringR = MathHelper.Lerp(320f, 76f, slam);
        Draw3DGyroscopeQuad(
            sb, SeraphicRuneRing, playerWorld,
            radiusPx: ringR, spinZ: time * 4.2f, pitchX: 0.72f, yawY: 0.35f, rollAfterZ: t * 1.6f,
            tint: Color.Lerp(azure, crimson, slam) * (0.85f * env), additive: true, transformMatrix: transformMatrix, passes: 1
        );
        Draw3DGyroscopeQuad(
            sb, DemonicRuneRing, playerWorld,
            radiusPx: ringR * 0.82f, spinZ: -time * 5.0f, pitchX: -0.64f, yawY: -0.42f, rollAfterZ: -t * 1.8f,
            tint: gold * (0.78f * env), additive: true, transformMatrix: transformMatrix, passes: 1
        );

        float leftScX = playerWorld.X - Main.screenPosition.X - 680f;
        float rightScX = playerWorld.X - Main.screenPosition.X + 680f;
        float ceilScY = ceilingWorld - Main.screenPosition.Y;
        float floorScY = floorWorld - Main.screenPosition.Y;
        float seed = MathF.Floor(time * 28f) * 3.1f;

        DrawUltraHDLightning(sb, new Vector2(leftScX, ceilScY), new Vector2(rightScX, ceilScY),
            seed, 2.8f, 18f * (1f - slam * 0.4f), 0.90f * env, darkInk, Color.Lerp(azure, crimson, slam), white, spawnBranches: true);
        DrawUltraHDLightning(sb, new Vector2(leftScX, floorScY), new Vector2(rightScX, floorScY),
            seed + 19.4f, 2.8f, 18f * (1f - slam * 0.4f), 0.90f * env, darkInk, Color.Lerp(azure, crimson, slam), white, spawnBranches: true);

        if (t > 0.54f && t < 0.88f)
        {
            float slashP = (t - 0.54f) / 0.34f;
            Vector2 midSc = new Vector2(playerWorld.X, (ceilingWorld + floorWorld) * 0.5f) - Main.screenPosition;
            DrawSeraphicRiftSlash(
                screenCenter: midSc, rotation: 0f, progress: slashP,
                lengthPx: 1400f, thicknessPx: 54f * (1f - slashP),
                darkColor: darkInk, primaryColor: azure, secondaryColor: crimson, coreColor: white,
                intensity: 1.25f * (1f - slashP)
            );
        }
    }

    internal static void DrawIvorySanctumStage(
        SpriteBatch sb,
        float leftWorld,
        float rightWorld,
        float ceilingWorld,
        float floorWorld,
        float spikeGrow,
        float spikeHeightPx,
        bool isTunnel,
        bool isReverseLap,
        float heat01,
        float opacity,
        ReadOnlySpan<IvoryDashScar> scars,
        ReadOnlySpan<IvoryLaserSegment> lasers,
        Vector2? gateWorld,
        Vector2? collapsingFakeGateWorld,
        float fakeGateCollapse01,
        float tunnelProgress01,
        Matrix transformMatrix)
    {
        if (Main.dedServ || opacity <= 0.01f)
            return;

        float op = Math.Clamp(opacity, 0f, 1f);
        float heat = Math.Clamp(heat01, 0f, 1f);
        float time = Main.GlobalTimeWrappedHourly;
        var pal = MinaIvoryWardPalette.Default;

        Color abyssDark = new(7, 10, 22);
        Color azure = pal.SeraphAzure;
        Color gold = pal.IvoryGold;
        Color white = pal.PureWhite;
        Color dangerRuby = new(255, 24, 62);
        Color overdriveOrange = new(255, 134, 58);

        Texture2D ribbon = SoftBeamRibbon;
        Texture2D ray = ElongatedNeedleRay;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D shock = SoftShockwaveRing;
        Texture2D bloom = SoftBloomCircle;

        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);
        Vector2 rayOrig = new(0f, ray.Height * 0.5f);
        Vector2 diamOrig = diamond.Size() * 0.5f;
        Vector2 bloomOrig = bloom.Size() * 0.5f;

        float screenLeftW = Main.screenPosition.X - 240f;
        float screenRightW = Main.screenPosition.X + Main.screenWidth / Math.Max(0.5f, Main.GameViewMatrix.Zoom.X) + 240f;
        float visLeftW = Math.Max(leftWorld - 240f, screenLeftW);
        float visRightW = Math.Min(rightWorld + 240f, screenRightW);

        DrawIvoryOuterAbyssMaskAndParallax(sb, ceilingWorld, floorWorld, heat, op);

        float outwardRayPresence = isTunnel ? 1f : Math.Clamp(spikeGrow, 0f, 1f);
        if (outwardRayPresence > 0.02f)
            DrawIvoryOutwardScatteringRays(sb, visLeftW, visRightW, ceilingWorld, floorWorld, heat, outwardRayPresence * op);

        float pillarStep = isTunnel ? 240f : 280f;
        float firstPillar = MathF.Floor(visLeftW / pillarStep) * pillarStep;
        float spanH = Math.Max(40f, floorWorld - ceilingWorld);
        Color pillarCol = Color.Lerp(azure, dangerRuby, heat * 0.78f);

        for (float pxW = firstPillar; pxW <= visRightW + pillarStep; pxW += pillarStep)
        {
            if (pxW < leftWorld - 20f || pxW > rightWorld + 20f) continue;
            float idx = MathF.Round(pxW / pillarStep);
            float shimmer = 0.72f + 0.28f * MathF.Sin(time * (2.2f + heat * 6.5f) + idx * 1.7f);
            Vector2 topSc = new Vector2(pxW, ceilingWorld) - Main.screenPosition;

            sb.Draw(ribbon, topSc, null, Emission(pillarCol, (0.10f + 0.14f * heat) * shimmer * op),
                MathHelper.PiOver2, ribOrig, new Vector2(spanH / ribbon.Width, (26f + 12f * heat) / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(ribbon, topSc, null, Emission(white, (0.13f + 0.10f * heat) * shimmer * op),
                MathHelper.PiOver2, ribOrig, new Vector2(spanH / ribbon.Width, 2.2f / ribbon.Height), SpriteEffects.None, 0f);
        }

        int moteCount = isTunnel ? (16 + (int)(heat * 18)) : 12;
        float visSpan = Math.Max(300f, visRightW - visLeftW);
        float flowDir = isReverseLap ? 1f : -1f;
        float rayAng = isReverseLap ? 0f : MathHelper.Pi;

        for (int i = 0; i < moteCount; i++)
        {
            float baseSpd = isTunnel ? (260f + (i % 5) * 75f) * (1f + heat * 1.55f) : (95f + (i % 4) * 35f);
            float u = ((i * 0.618034f) + flowDir * time * (baseSpd / visSpan)) % 1f;
            if (u < 0f) u += 1f;
            float mx = visLeftW + u * visSpan;
            float my = MathHelper.Lerp(ceilingWorld + 34f, floorWorld - 34f, Hash01(i * 19.3f));
            Vector2 mPos = new Vector2(mx, my) - Main.screenPosition;
            float mAlpha = (0.24f + 0.34f * MathF.Sin(time * (4f + heat * 6f) + i * 2.1f)) * (1f + heat * 0.30f) * op;

            Color mCol = heat > 0.35f
                ? ((i % 3 == 0) ? gold : ((i % 2 == 0) ? dangerRuby : overdriveOrange))
                : ((i % 3 == 0) ? gold : azure);

            float len = (26f + (i % 4) * 12f) * (1f + heat * 1.15f);
            sb.Draw(ray, mPos, null, Emission(mCol, Math.Clamp(mAlpha, 0f, 1f)),
                rayAng, rayOrig, new Vector2(len / ray.Width, (2.4f + 1.4f * heat) / ray.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, mPos, null, Emission(white, Math.Clamp(mAlpha * 0.80f, 0f, 1f)),
                0f, diamOrig, new Vector2(8f / diamond.Width, 2.8f / diamond.Height), SpriteEffects.None, 0f);
        }

        if (isTunnel && isReverseLap && Main.LocalPlayer is { active: true } lpDir)
        {
            float midY = (ceilingWorld + floorWorld) * 0.5f;
            for (int c = 0; c < 4; c++)
            {
                float u = (time * 1.8f + c * 0.25f) % 1f;
                float cx = lpDir.Center.X + 260f - u * 640f;
                float cf = MathF.Sin(u * MathHelper.Pi) * 0.42f * op;
                DrawMinaRefugeChevron(sb, new Vector2(cx, midY) - Main.screenPosition, -Vector2.UnitX, 18f, cf);
            }
        }

        if (!isTunnel && lasers.Length > 0)
            DrawIvoryStarLaserBarriers(sb, lasers, op, transformMatrix);

        Texture2D tapered = IvoryTaperedBeamTex;
        Vector2 taperedOrig = tapered.Size() * 0.5f;
        for (int i = 0; i < scars.Length; i++)
        {
            ref readonly IvoryDashScar sc = ref scars[i];
            float fade = MathF.Pow(1f - Math.Clamp(sc.Age01, 0f, 1f), 1.45f) * op;
            if (fade <= 0.015f) continue;

            Vector2 a = sc.StartWorld - Main.screenPosition;
            Vector2 b = sc.EndWorld - Main.screenPosition;
            Vector2 delta = b - a;
            float rawLen = delta.Length();
            if (rawLen < 10f) continue;

            float ang = delta.ToRotation();
            Vector2 mid = (a + b) * 0.5f;
            float extLen = rawLen + 96f;
            float w = (sc.IsVerticalSlam ? (30f + 10f * heat) : 26f) * (0.45f + 0.55f * fade);

            sb.Draw(tapered, mid, null, Emission(dangerRuby, (0.54f + 0.26f * heat) * fade),
                ang, taperedOrig, new Vector2(extLen / tapered.Width, (w * 2.05f) / tapered.Height), SpriteEffects.None, 0f);
            sb.Draw(tapered, mid, null, Emission(Color.Lerp(azure, gold, heat), 0.62f * fade),
                ang, taperedOrig, new Vector2((extLen * 0.94f) / tapered.Width, (w * 0.96f) / tapered.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, mid, null, Emission(white, 0.96f * fade),
                ang, diamOrig, new Vector2((extLen * 0.88f) / diamond.Width, (w * 0.32f) / diamond.Height), SpriteEffects.None, 0f);

            if (sc.IsVerticalSlam)
            {
                float ease = 1f - MathF.Pow(1f - Math.Clamp(sc.Age01, 0f, 1f), 2.5f);
                float d = MathHelper.Lerp(44f, 235f + 50f * heat, ease);
                Vector2 topHitSc = new Vector2(sc.StartWorld.X, ceilingWorld) - Main.screenPosition;
                Vector2 botHitSc = new Vector2(sc.StartWorld.X, floorWorld) - Main.screenPosition;
                for (int k = 0; k < 2; k++)
                {
                    Vector2 hp = k == 0 ? topHitSc : botHitSc;
                    sb.Draw(shock, hp, null, Emission(Color.Lerp(azure, gold, heat), 0.80f * fade),
                        0f, shock.Size() * 0.5f, new Vector2(d / shock.Width, (d * 0.18f) / shock.Height), SpriteEffects.None, 0f);
                    sb.Draw(shock, hp, null, Emission(dangerRuby, 0.72f * fade),
                        0f, shock.Size() * 0.5f, new Vector2((d * 0.78f) / shock.Width, (d * 0.12f) / shock.Height), SpriteEffects.None, 0f);
                }
            }
        }

        if (collapsingFakeGateWorld.HasValue && fakeGateCollapse01 > 0f && fakeGateCollapse01 < 1f)
            DrawIvoryFakeGateImplosion(sb, collapsingFakeGateWorld.Value, fakeGateCollapse01, time, op, transformMatrix);

        if (isTunnel && gateWorld.HasValue)
            DrawIvoryGate(sb, gateWorld.Value, time, op, isReverseLap ? 1f : heat * 0.4f, transformMatrix);

        if (spikeGrow > 0.02f)
        {
            float armedPulse = spikeGrow >= 0.99f ? (0.82f + 0.18f * MathF.Sin(time * (8.5f + heat * 11f))) : 0.68f;
            DrawIvorySpikeRow(sb, visLeftW, visRightW, ceilingWorld, pointingDown: true,
                heightPx: spikeHeightPx * spikeGrow, armed: spikeGrow >= 0.99f, pulse: armedPulse, heat01: heat, opacity: op);
            DrawIvorySpikeRow(sb, visLeftW, visRightW, floorWorld, pointingDown: false,
                heightPx: spikeHeightPx * spikeGrow, armed: spikeGrow >= 0.99f, pulse: armedPulse, heat01: heat, opacity: op);
        }

        Vector2 ceilLeftSc = new Vector2(visLeftW, ceilingWorld) - Main.screenPosition;
        Vector2 floorLeftSc = new Vector2(visLeftW, floorWorld) - Main.screenPosition;
        float barW = Math.Max(32f, visRightW - visLeftW);
        float railPulse = 0.86f + 0.14f * MathF.Sin(time * (6f + heat * 14f));

        Color trimGlow = spikeGrow > 0.25f
            ? Color.Lerp(Color.Lerp(azure, dangerRuby, spikeGrow * 0.55f), dangerRuby, heat)
            : azure;
        Color midTrim = Color.Lerp(gold, overdriveOrange, heat * 0.65f);

        void DrawEdgeRail(Vector2 sc, float ySign)
        {
            sb.Draw(ribbon, sc + new Vector2(0f, ySign * 2f), null, Emission(trimGlow, (0.54f + 0.36f * heat) * railPulse * op),
                0f, ribOrig, new Vector2(barW / ribbon.Width, (24f + 16f * heat) / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(ribbon, sc, null, Emission(midTrim, (0.64f + 0.28f * heat) * railPulse * op),
                0f, ribOrig, new Vector2(barW / ribbon.Width, (6.5f + 3.5f * heat) / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(ribbon, sc, null, Emission(white, 0.96f * op),
                0f, ribOrig, new Vector2(barW / ribbon.Width, (2.4f + 1.0f * heat) / ribbon.Height), SpriteEffects.None, 0f);
        }

        DrawEdgeRail(ceilLeftSc, 1f);
        DrawEdgeRail(floorLeftSc, -1f);

        if (isTunnel && Main.LocalPlayer is { active: true } lp)
        {
            Vector2 barCenter = new Vector2(lp.Center.X, floorWorld + 44f) - Main.screenPosition;
            const float progW = 280f;
            float filled = Math.Clamp(tunnelProgress01, 0f, 1f);
            Vector2 barLeft = barCenter - new Vector2(progW * 0.5f, 0f);
            Vector2 barRight = barCenter + new Vector2(progW * 0.5f, 0f);
            Vector2 barStart = isReverseLap ? barRight : barLeft;
            Vector2 barEnd = isReverseLap ? barLeft : barRight;
            Vector2 barFill = Vector2.Lerp(barStart, barEnd, filled);
            Color progCol = isReverseLap ? Color.Lerp(dangerRuby, gold, 0.45f) : Color.Lerp(gold, dangerRuby, heat * 0.55f);

            MinaTellStroke(sb, barLeft, barRight, 6.2f, Surface(abyssDark, 0.94f * op));
            MinaTellStroke(sb, barLeft, barRight, 2.2f, Emission(Color.Lerp(azure, dangerRuby, heat), 0.42f * op));
            if (filled > 0.01f)
            {
                MinaTellStroke(sb, barStart, barFill, 4.8f, Emission(progCol, 0.90f * op));
                MinaTellStroke(sb, barStart, barFill, 2.0f, Emission(white, 0.98f * op));
                sb.Draw(diamond, barFill, null, Emission(white, op), 0f, diamOrig, new Vector2(18f / diamond.Width, 8f / diamond.Height), SpriteEffects.None, 0f);
            }
            sb.Draw(bloom, barEnd, null, Emission(progCol, 0.55f * op), 0f, bloomOrig, 24f / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(diamond, barEnd, null, Emission(isReverseLap ? white : gold, op), 0f, diamOrig, new Vector2(18f / diamond.Width, 13f / diamond.Height), SpriteEffects.None, 0f);
        }
    }

    private static void DrawIvoryFakeGateImplosion(
        SpriteBatch sb,
        Vector2 worldCenter,
        float progress01,
        float time,
        float opacity,
        Matrix transformMatrix)
    {
        float p = Math.Clamp(progress01, 0f, 1f);
        Vector2 at = worldCenter - Main.screenPosition;
        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Color obsidian = new(10, 2, 16);
        Color crimson = new(255, 24, 62);
        Color azure = new(118, 224, 255);
        Color gold = new(255, 214, 122);

        if (p < 0.48f)
        {
            float c = p / 0.48f;
            float shrink = MathHelper.Lerp(1.15f, 0.05f, c * c);
            Draw3DGyroscopeQuad(
                sb, DemonicRuneRing, worldCenter,
                radiusPx: 132f * shrink, spinZ: time * 9.5f, pitchX: 0.72f, yawY: 0.40f, rollAfterZ: c * 3f,
                tint: Color.Lerp(azure, crimson, c) * opacity, additive: true, transformMatrix: transformMatrix, passes: 1
            );
            sb.Draw(bloom, at, null, Emission(crimson, 0.85f * opacity), 0f, bloom.Size() * 0.5f, (190f * shrink + 35f) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(bloom, at, null, Surface(obsidian, 0.96f * opacity), 0f, bloom.Size() * 0.5f, (95f * shrink + 12f) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(shock, at, null, Emission(Color.White, 0.95f * opacity), time * 6f, shock.Size() * 0.5f, (180f * shrink + 18f) / shock.Width, SpriteEffects.None, 0f);
        }
        else
        {
            float b = (p - 0.48f) / 0.52f;
            float fade = MathF.Pow(1f - b, 1.35f) * opacity;
            float ringD = MathHelper.Lerp(32f, 440f, 1f - MathF.Pow(1f - b, 2.5f));
            sb.Draw(shock, at, null, Emission(crimson, 0.92f * fade), b * 2f, shock.Size() * 0.5f, ringD / shock.Width, SpriteEffects.None, 0f);
            sb.Draw(shock, at, null, Emission(gold, 0.78f * fade), -b * 2.5f, shock.Size() * 0.5f, (ringD * 0.78f) / shock.Width, SpriteEffects.None, 0f);
            DrawSharpCrossFlare(at, 0f, b, 340f, 26f * fade, obsidian, crimson, Color.White, fade, 0.88f);
            DrawSeraphicRiftSlash(at, 0.52f, b, 360f, 48f * fade, obsidian, crimson, gold, Color.White, 1.25f * fade);
            DrawSeraphicRiftSlash(at, -0.52f, b, 320f, 42f * fade, obsidian, azure, crimson, Color.White, 1.15f * fade);
        }
    }

    private static void DrawIvorySpikeRow(
        SpriteBatch sb,
        float startXWorld,
        float endXWorld,
        float baseYWorld,
        bool pointingDown,
        float heightPx,
        bool armed,
        float pulse,
        float heat01,
        float opacity)
    {
        if (heightPx <= 3f || opacity <= 0.01f)
            return;

        var pal = MinaIvoryWardPalette.Default;
        Texture2D spike = IvoryCrystalSpikeTex;
        Texture2D bloom = SoftBloomCircle;
        Texture2D diamond = SoftSharpDiamond;

        Vector2 baseOrig = new(spike.Width * 0.5f, 0f);
        Vector2 diamOrig = diamond.Size() * 0.5f;

        Color darkCrystal = new(14, 10, 26);
        Color azure = pal.SeraphAzure;
        Color dangerRuby = new(255, 24, 64);
        Color hotGold = new(255, 194, 108);
        Color whiteHot = pal.PureWhite;

        float baseRot = pointingDown ? 0f : MathHelper.Pi;
        float ySign = pointingDown ? 1f : -1f;

        const float step = 28f;
        float firstX = MathF.Floor(startXWorld / step) * step;

        for (int pass = 0; pass < 2; pass++)
        {
            for (float wx = firstX; wx <= endXWorld + step; wx += step)
            {
                int idx = (int)MathF.Round(wx / step);
                bool isBackTooth = (idx & 1) == 1;
                if ((pass == 0) != isBackTooth) continue;

                float hash = Hash01(idx * 17.13f + (pointingDown ? 3.7f : 11.9f));
                float h = heightPx * (isBackTooth ? (0.68f + 0.16f * hash) : (0.94f + 0.18f * hash));
                float w = isBackTooth ? (28f + 8f * hash) : (32f + 10f * hash);
                float lean = (hash - 0.5f) * 0.16f;
                float rot = baseRot + lean;

                Vector2 rootSc = new Vector2(wx, baseYWorld - ySign * 2f) - Main.screenPosition;
                Vector2 dir = new Vector2(-MathF.Sin(rot), MathF.Cos(rot));
                Vector2 tipSc = rootSc + dir * h;
                Vector2 scVec = new(w / spike.Width, h / spike.Height);

                Color rimCol = armed ? Color.Lerp(azure, dangerRuby, Math.Clamp((isBackTooth ? 0.35f : 0.70f) + heat01 * 0.35f, 0f, 1f)) : azure;
                Color innerTint = Color.Lerp(isBackTooth ? azure : Color.Lerp(azure, whiteHot, 0.35f), Color.Lerp(dangerRuby, hotGold, 0.35f), heat01 * 0.85f);

                sb.Draw(spike, rootSc, null, Emission(rimCol, (armed ? (0.62f + 0.30f * heat01) : 0.34f) * pulse * opacity),
                    rot, baseOrig, scVec * new Vector2(1.22f + 0.08f * heat01, 1.08f), SpriteEffects.None, 0f);
                sb.Draw(spike, rootSc, null, Surface(darkCrystal, 0.98f * opacity),
                    rot, baseOrig, scVec, SpriteEffects.None, 0f);
                sb.Draw(spike, rootSc, null, Emission(innerTint, (isBackTooth ? 0.58f : 0.88f) * opacity),
                    rot, baseOrig, scVec * new Vector2(0.76f, 0.94f), SpriteEffects.None, 0f);

                if (!isBackTooth && armed)
                {
                    sb.Draw(bloom, tipSc, null, Emission(dangerRuby, (0.38f + 0.32f * heat01) * pulse * opacity),
                        0f, bloom.Size() * 0.5f, (18f + 8f * heat01) / bloom.Width, SpriteEffects.None, 0f);
                    sb.Draw(diamond, tipSc, null, Emission(Color.Lerp(whiteHot, hotGold, heat01 * 0.4f), 0.92f * pulse * opacity),
                        rot + MathHelper.PiOver2, diamOrig, new Vector2(13f / diamond.Width, 3.4f / diamond.Height), SpriteEffects.None, 0f);
                }
            }
        }
    }

    internal static void DrawIvoryGate(SpriteBatch sb, Vector2 worldCenter, float time, float opacity, float heat01, Matrix transformMatrix)
    {
        if (Main.dedServ || opacity <= 0.01f)
            return;

        var pal = MinaIvoryWardPalette.Default;
        Vector2 at = worldCenter - Main.screenPosition;
        Texture2D bloom = SoftBloomCircle;
        Texture2D flare = SoftSharpDiamond;
        Texture2D ring = SoftShockwaveRing;
        float pulse = 1f + 0.08f * MathF.Sin(time * (5.8f + heat01 * 6f));

        Color primary = Color.Lerp(pal.SeraphAzure, new Color(255, 198, 92), heat01 * 0.65f);
        Color accent = Color.Lerp(pal.IvoryGold, new Color(255, 58, 96), heat01 * 0.45f);

        DrawVortexSuctionArms(
            sb, at, time * (1.8f + heat01 * 1.4f),
            armCount: 6, outerRadiusPx: 165f * pulse, innerRadiusPx: 16f,
            twistRadians: 2.6f, maxThicknessPx: 4.0f,
            darkColor: pal.SlateShadow, glowColor: primary, coreColor: pal.PureWhite,
            opacity: 0.68f * opacity
        );

        Draw3DGyroscopeQuad(
            sb, SeraphicRuneRing, worldCenter,
            radiusPx: 102f * pulse, spinZ: time * (1.35f + heat01 * 1.1f), pitchX: 0.72f, yawY: 0.38f, rollAfterZ: 0.15f,
            tint: primary * (0.88f * opacity), additive: true, transformMatrix: transformMatrix, passes: 1
        );
        Draw3DGyroscopeQuad(
            sb, SeraphicRuneRing, worldCenter,
            radiusPx: 78f * pulse, spinZ: -time * (1.75f + heat01 * 1.2f), pitchX: -0.58f, yawY: -0.45f, rollAfterZ: -0.20f,
            tint: accent * (0.85f * opacity), additive: true, transformMatrix: transformMatrix, passes: 1
        );

        sb.Draw(bloom, at, null, Emission(primary, 0.56f * opacity),
            0f, bloom.Size() * 0.5f, (210f * pulse) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, at, null, Emission(accent, 0.46f * opacity),
            0f, bloom.Size() * 0.5f, (130f * pulse) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(ring, at, null, Emission(pal.PureWhite, 0.88f * opacity),
            time * 1.6f, ring.Size() * 0.5f, (108f * pulse) / ring.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, at, null, Emission(pal.PureWhite, 0.98f * opacity),
            0f, bloom.Size() * 0.5f, (62f * pulse) / bloom.Width, SpriteEffects.None, 0f);

        for (int i = 0; i < 2; i++)
        {
            sb.Draw(flare, at, null, Emission(accent, 0.85f * opacity),
                time * 0.55f + i * MathHelper.PiOver2, flare.Size() * 0.5f,
                new Vector2(128f * pulse, 11f) / flare.Size(), SpriteEffects.None, 0f);
            sb.Draw(flare, at, null, Emission(pal.PureWhite, 0.98f * opacity),
                time * 0.55f + i * MathHelper.PiOver2, flare.Size() * 0.5f,
                new Vector2(88f * pulse, 5.0f) / flare.Size(), SpriteEffects.None, 0f);
        }
    }
}

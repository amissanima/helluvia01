#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public const string HellfireCrescentPath = "helluvia01/Content/Assets/Vfx/HellfireCrescent";
    public const string PrismaticCrescentBladePath = "helluvia01/Content/Assets/Vfx/PrismaticCrescentBlade";
    public const string PrismaticMachConePath = "helluvia01/Content/Assets/Vfx/PrismaticMachCone";

    private static Texture2D? _hellfireCrescentCache;
    private static Texture2D? _prismaticCrescentCache;
    private static Texture2D? _prismaticMachConeCache;

    public static Effect? ToxicAcidGlobShader =>
        GetShader("helluvia01/Content/Effects/ToxicAcidGlob");

    public static Effect? PrismaticCrescentShader =>
        GetShader("helluvia01/Content/Effects/PrismaticCrescent");

    public static Effect? PrismaticCrescentBladeShader =>
        GetShader("helluvia01/Content/Effects/PrismaticCrescentBlade");

    public static Effect? HellfireCrescentShader =>
        GetShader("helluvia01/Content/Effects/HellfireCrescent");

    public static Texture2D? HellfireCrescentTex
    {
        get
        {
            if (Main.dedServ)
                return null;
            if (_hellfireCrescentCache is { IsDisposed: false })
                return _hellfireCrescentCache;
            if (ModContent.HasAsset(HellfireCrescentPath))
                _hellfireCrescentCache = ModContent.Request<Texture2D>(HellfireCrescentPath, AssetRequestMode.ImmediateLoad).Value;
            return _hellfireCrescentCache;
        }
    }

    public static Texture2D? PrismaticCrescentBladeTex
    {
        get
        {
            if (Main.dedServ)
                return null;
            if (_prismaticCrescentCache is { IsDisposed: false })
                return _prismaticCrescentCache;
            if (ModContent.HasAsset(PrismaticCrescentBladePath))
                _prismaticCrescentCache = ModContent.Request<Texture2D>(PrismaticCrescentBladePath, AssetRequestMode.ImmediateLoad).Value;
            return _prismaticCrescentCache;
        }
    }

    public static Texture2D? PrismaticMachConeTex
    {
        get
        {
            if (Main.dedServ)
                return null;
            if (_prismaticMachConeCache is { IsDisposed: false })
                return _prismaticMachConeCache;
            if (ModContent.HasAsset(PrismaticMachConePath))
                _prismaticMachConeCache = ModContent.Request<Texture2D>(PrismaticMachConePath, AssetRequestMode.ImmediateLoad).Value;
            return _prismaticMachConeCache;
        }
    }

    public static readonly ParticleSystemStyle PrismSparkleStarParticle = new()
    {
        Shape = ParticleShape.StarShard,
        DarkColor = new Color(24, 14, 54),
        MainColor = new Color(118, 232, 255),
        CoreColor = Color.White,
        AlignToVelocity = false,
        AngularVelocity = 0.26f,
        BloomHalo = true,
        Lifetime = 20,
        Drag = 0.91f
    };

    public static readonly ParticleSystemStyle PrismRoseFlakeParticle = new()
    {
        Shape = ParticleShape.DiamondFlake,
        DarkColor = new Color(36, 10, 48),
        MainColor = new Color(255, 112, 218),
        CoreColor = new Color(255, 248, 255),
        AlignToVelocity = false,
        AngularVelocity = 0.24f,
        BloomHalo = true,
        Lifetime = 19,
        Drag = 0.91f
    };

    public static readonly ParticleSystemStyle PrismNeedleShardParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(18, 12, 48),
        MainColor = new Color(142, 224, 255),
        CoreColor = Color.White,
        Lifetime = 14,
        Drag = 0.90f,
        StretchBySpeed = 6.0f
    };

    public static Color SamplePrismColor(float phase)
    {
        float r = 0.56f + 0.44f * MathF.Cos(MathHelper.TwoPi * (phase + 0.05f));
        float g = 0.58f + 0.42f * MathF.Cos(MathHelper.TwoPi * (phase + 0.36f));
        float b = 0.68f + 0.34f * MathF.Cos(MathHelper.TwoPi * (phase + 0.68f));
        return new Color(Math.Clamp(r, 0f, 1f), Math.Clamp(g, 0f, 1f), Math.Clamp(b, 0f, 1f));
    }

    /// <summary>
    /// Рисует произвольную 512x512 PNG-текстуру (например, полумесяц) с привязанным ps_3_0 шейдером на s0.
    /// </summary>
    private static void DrawTexturedShaderQuad(
        SpriteBatch sb,
        Texture2D tex,
        Effect? shader,
        Vector2 worldCenter,
        float rotation,
        float widthPx,
        float heightPx,
        Color tint,
        Matrix? transformMatrix = null)
    {
        Matrix activeMatrix = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;
        Vector2 screenCenter = worldCenter - Main.screenPosition;
        Vector2 scale = new(widthPx / tex.Width, heightPx / tex.Height);

        if (shader == null)
        {
            sb.Draw(tex, screenCenter, null, tint, rotation, tex.Size() * 0.5f, scale, SpriteEffects.None, 0f);
            return;
        }

        sb.End();
        sb.Begin(
            SpriteSortMode.Immediate,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            shader,
            activeMatrix
        );

        sb.Draw(tex, screenCenter, null, tint, rotation, tex.Size() * 0.5f, scale, SpriteEffects.None, 0f);

        sb.End();
        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            Main.Rasterizer,
            null,
            activeMatrix
        );
    }

    /// <summary>
    /// Рисует полумесяц чёрно-оранжевого адского огня с широким нежным следом внутри
    /// (512x512 PNG HellfireCrescent + живой шейдер HellfireCrescent.fx; поддерживает 2.5D-сжатие heightRatio!).
    /// </summary>
    public static void DrawHellfireCrescent(
        SpriteBatch sb,
        Vector2 worldCenter,
        float rotation,
        float sizePx,
        float opacity,
        float seed,
        float heat = 0.55f,
        float heightRatio = 1.0f,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || sizePx <= 8f)
            return;

        Texture2D? tex = HellfireCrescentTex;
        if (tex == null)
            return;

        Effect? fx = HellfireCrescentShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uHeat"]?.SetValue(Math.Clamp(heat, 0f, 1.2f));
        }

        float w = sizePx;
        float h = sizePx * Math.Clamp(heightRatio, 0.22f, 1.4f);
        DrawTexturedShaderQuad(sb, tex, fx, worldCenter, rotation, w, h, Color.White * opacity, transformMatrix);
    }

    public static void DrawToxicAcidGlob(
        SpriteBatch sb,
        Vector2 worldCenter,
        float rotation,
        float lengthPx,
        float widthPx,
        float opacity,
        float seed,
        Color darkColor,
        Color acidColor,
        Color coreColor,
        float intensity = 0.85f,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || lengthPx <= 4f)
            return;

        Effect? fx = ToxicAcidGlobShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uMode"]?.SetValue(0f);
            fx.Parameters["uIntensity"]?.SetValue(Math.Clamp(intensity, 0f, 1.5f));
            fx.Parameters["uDarkColor"]?.SetValue(darkColor.ToVector3());
            fx.Parameters["uAcidColor"]?.SetValue(acidColor.ToVector3());
            fx.Parameters["uCoreColor"]?.SetValue(coreColor.ToVector3());

            DrawShaderQuad(sb, fx, worldCenter, rotation, lengthPx, widthPx, transformMatrix);
            return;
        }

        Texture2D orb = SoftBloomCircle;
        Vector2 screen = worldCenter - Main.screenPosition;
        Vector2 orig = orb.Size() * 0.5f;
        sb.Draw(orb, screen, null, Surface(darkColor, 0.90f * opacity), rotation, orig, new Vector2(lengthPx / orb.Width, widthPx / orb.Height), SpriteEffects.None, 0f);
        sb.Draw(orb, screen, null, Emission(acidColor, 0.95f * opacity), rotation, orig, new Vector2((lengthPx * 0.80f) / orb.Width, (widthPx * 0.78f) / orb.Height), SpriteEffects.None, 0f);
        sb.Draw(orb, screen, null, Emission(coreColor, 0.85f * opacity), rotation, orig, new Vector2((lengthPx * 0.45f) / orb.Width, (widthPx * 0.45f) / orb.Height), SpriteEffects.None, 0f);
    }

    public static void DrawToxicAcidCrescent(
        SpriteBatch sb,
        Vector2 worldCenter,
        float rotation,
        float diameterPx,
        float opacity,
        float seed,
        Color darkColor,
        Color acidColor,
        Color coreColor,
        float intensity = 0.95f,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || diameterPx <= 8f)
            return;

        Effect? fx = ToxicAcidGlobShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uIntensity"]?.SetValue(Math.Clamp(intensity, 0f, 1.5f));
            fx.Parameters["uDarkColor"]?.SetValue(darkColor.ToVector3());
            fx.Parameters["uAcidColor"]?.SetValue(acidColor.ToVector3());
            fx.Parameters["uCoreColor"]?.SetValue(coreColor.ToVector3());

            DrawShaderQuad(sb, fx, worldCenter, rotation, diameterPx, diameterPx, transformMatrix);
            return;
        }

        Vector2 fwd = rotation.ToRotationVector2();
        Vector2 pivot = worldCenter - fwd * (diameterPx * 0.34f);
        for (int s = -1; s <= 1; s += 2)
            DrawCrimsonShadowSweep(sb, pivot, diameterPx * 0.52f, rotation, s, 1.15f, 0f, 1.0f, opacity, 0.35f, seed + s * 3.1f, darkColor, acidColor, coreColor, transformMatrix);
    }

    /// <summary>
    /// Рисует изящный призматический полумесяц с бритвенно-заострёнными рогами и мягким сияющим следом
    /// (512x512 PNG PrismaticCrescentBlade + переливающийся шейдер PrismaticCrescent.fx — НОЛЬ прямоугольников!).
    /// </summary>
    public static void DrawPrismaticCrescent(
        SpriteBatch sb,
        Vector2 worldCenter,
        float rotation,
        float diameterPx,
        float opacity,
        float seed,
        float awakened01 = 0f,
        float hueShift = 0f,
        float heightRatio = 1.0f,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || diameterPx <= 8f)
            return;

        Texture2D? tex = PrismaticCrescentBladeTex;
        if (tex == null)
            return;

        Effect? fx = PrismaticCrescentBladeShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uAwakened"]?.SetValue(Math.Clamp(awakened01, 0f, 1f));
            fx.Parameters["uHueShift"]?.SetValue(hueShift);
        }

        float w = diameterPx;
        float h = diameterPx * Math.Clamp(heightRatio, 0.25f, 1.35f);
        DrawTexturedShaderQuad(sb, tex, fx, worldCenter, rotation, w, h, Color.White * opacity, transformMatrix);
    }

    /// <summary>
    /// Рисует бритвенно-заострённый призматический разрез пространства (PrismaticCrescent.fx v2, uMode = 1).
    /// </summary>
    public static void DrawPrismaticSpaceRift(
        SpriteBatch sb,
        Vector2 startWorld,
        Vector2 endWorld,
        float widthPx,
        float opacity,
        float seed,
        float awakened01 = 0f,
        float hueShift = 0f,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f)
            return;

        Vector2 delta = endWorld - startWorld;
        float len = delta.Length();
        if (len < 12f)
            return;

        float rot = delta.ToRotation();
        Vector2 mid = Vector2.Lerp(startWorld, endWorld, 0.5f);

        Effect? fx = PrismaticCrescentShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uAwakened"]?.SetValue(Math.Clamp(awakened01, 0f, 1f));
            fx.Parameters["uHueShift"]?.SetValue(hueShift);

            DrawShaderQuad(sb, fx, mid, rot, len * 1.06f, widthPx, transformMatrix);
            return;
        }

        Color c = SamplePrismColor(Main.GlobalTimeWrappedHourly * 0.8f + hueShift);
        DrawArcanePrismSlash(sb, mid, rot, len * 1.04f, widthPx * 0.72f, opacity, seed, new Color(16, 10, 42), c, Color.White, 7.5f, 9.5f, 0.65f, transformMatrix);
    }

    /// <summary>
    /// Рисует белый слегка призматический аэродинамический конус-трейл от кончика клинка (Prism Odachi RMB dash и будущие рывки).
    /// </summary>
    public static void DrawPrismaticMachCone(
        SpriteBatch sb,
        Vector2 tipWorld,
        float forwardAngle,
        float lengthPx,
        float widthPx,
        float opacity,
        float awakened01 = 0f,
        float hueShift = 0f)
    {
        if (Main.dedServ || opacity <= 0.01f || lengthPx <= 8f)
            return;

        Texture2D? tex = PrismaticMachConeTex;
        if (tex == null)
            return;

        Vector2 fwd = forwardAngle.ToRotationVector2();
        // Вершина конуса в текстуре на x = +0.90 (45% от центра) -> привязываем точно к острию меча!
        Vector2 centerWorld = tipWorld - fwd * (lengthPx * 0.45f);
        Effect? fx = PrismaticCrescentBladeShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity * 0.92f, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(17.3f + hueShift * 13f);
            fx.Parameters["uAwakened"]?.SetValue(Math.Clamp(awakened01, 0f, 1f));
            fx.Parameters["uHueShift"]?.SetValue(hueShift);

            // Рисуем конус через тот же живой радужный шейдер PrismaticCrescentBlade.fx — 100% в цветах crescent!
            DrawTexturedShaderQuad(sb, tex, fx, centerWorld, forwardAngle, lengthPx, widthPx, Color.White * opacity);
            return;
        }

        Vector2 screenCenter = centerWorld - Main.screenPosition;
        Vector2 origin = tex.Size() * 0.5f;
        Vector2 baseScale = new(lengthPx / tex.Width, widthPx / tex.Height);
        Color prismEdge = SamplePrismColor(Main.GlobalTimeWrappedHourly * 1.05f + hueShift);
        sb.Draw(tex, screenCenter, null, Emission(prismEdge, 0.88f * opacity), forwardAngle, origin, baseScale, SpriteEffects.None, 0f);
    }
}

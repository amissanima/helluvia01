#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public static Effect? CrimsonShadowRibbonShader =>
        GetShader("helluvia01/Content/Effects/CrimsonShadowRibbon");

    public static readonly ParticleSystemStyle AcheronShadowSmokeParticle = new()
    {
        Shape = ParticleShape.Orb,
        DarkColor = new Color(5, 1, 7),
        MainColor = new Color(92, 8, 24),
        CoreColor = new Color(218, 28, 56),
        BloomHalo = false,
        Lifetime = 20,
        Drag = 0.92f
    };

    public static readonly ParticleSystemStyle AcheronCrimsonNeedleParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(12, 2, 8),
        MainColor = new Color(235, 22, 54),
        CoreColor = new Color(255, 226, 232),
        Lifetime = 15,
        Drag = 0.90f,
        StretchBySpeed = 5.8f
    };

    public static readonly ParticleSystemStyle OssuaryHellfireWispParticle = new()
    {
        Shape = ParticleShape.Orb,
        DarkColor = new Color(8, 2, 12),
        MainColor = new Color(168, 16, 78),
        CoreColor = new Color(255, 118, 152),
        BloomHalo = false,
        Lifetime = 22,
        Drag = 0.91f
    };

    public static readonly ParticleSystemStyle OssuaryBoneSparkParticle = new()
    {
        Shape = ParticleShape.StarShard,
        DarkColor = new Color(36, 12, 28),
        MainColor = new Color(235, 42, 98),
        CoreColor = new Color(255, 236, 220),
        AlignToVelocity = false,
        AngularVelocity = 0.22f,
        BloomHalo = true,
        Lifetime = 20,
        Drag = 0.91f
    };

    /// <summary>
    /// Рисует полуплотный багрово-теневой 360°/дуговой шейдерный трейл с приглушёнными
    /// внутренними теневыми лентами между игроком и режущей кромкой (CrimsonShadowRibbon.fx).
    /// </summary>
    public static void DrawCrimsonShadowSweep(
        SpriteBatch sb,
        Vector2 pivotWorld,
        float radiusPx,
        float currentAngle,
        int swingDirection,
        float arcLengthRadians,
        float ellipseRotation,
        float scaleY,
        float opacity,
        float innerStrength,
        float seed,
        Color voidColor,
        Color crimsonColor,
        Color coreColor,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || radiusPx <= 8f)
            return;

        Effect? fx = CrimsonShadowRibbonShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uCurrentAngle"]?.SetValue(currentAngle);
            fx.Parameters["uSwingDir"]?.SetValue(swingDirection >= 0 ? 1f : -1f);
            fx.Parameters["uArcLength"]?.SetValue(Math.Clamp(arcLengthRadians, 0.4f, 6.24f));
            fx.Parameters["uEllipseRot"]?.SetValue(ellipseRotation);
            fx.Parameters["uScaleY"]?.SetValue(Math.Clamp(scaleY, 0.18f, 1f));
            fx.Parameters["uInnerStrength"]?.SetValue(Math.Clamp(innerStrength, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uVoidColor"]?.SetValue(voidColor.ToVector3());
            fx.Parameters["uCrimsonColor"]?.SetValue(crimsonColor.ToVector3());
            fx.Parameters["uCoreColor"]?.SetValue(coreColor.ToVector3());

            float diam = radiusPx * 2.06f;
            DrawShaderQuad(sb, fx, pivotWorld, 0f, diam, diam, transformMatrix);
            return;
        }

        // Фоллбек до компиляции .fxb
        var fallbackProfile = new SwingTrailProfile(
            OuterColor: voidColor,
            MidColor: crimsonColor,
            CoreColor: coreColor,
            InnerRadiusRatio: 0.25f,
            OuterRadiusRatio: 1.04f,
            ArcLengthRadians: arcLengthRadians,
            Opacity: opacity * 0.90f
        );
        DrawSwingTrail(
            pivotWorldPos: pivotWorld,
            currentAngle: currentAngle,
            swingDirection: swingDirection,
            bladeLength: radiusPx,
            perspectiveTilt: 1f - scaleY,
            profile: fallbackProfile,
            fadeMultiplier: opacity,
            ellipseRotation: ellipseRotation,
            customTiltScaleY: scaleY
        );
    }
}

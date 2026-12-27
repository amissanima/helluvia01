#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public static Effect? ShadowBladeEruptionShader =>
        GetShader("helluvia01/Content/Effects/ShadowBladeEruption");

    public static readonly ParticleSystemStyle MyceliumSporeStarParticle = new()
    {
        Shape = ParticleShape.StarShard,
        DarkColor = new Color(10, 22, 54),
        MainColor = new Color(46, 178, 255),
        CoreColor = new Color(216, 252, 255),
        AlignToVelocity = false,
        AngularVelocity = 0.20f,
        BloomHalo = true,
        Lifetime = 20,
        Drag = 0.91f
    };

    public static readonly ParticleSystemStyle MyceliumArcNeedleParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(12, 18, 48),
        MainColor = new Color(36, 226, 255),
        CoreColor = Color.White,
        Lifetime = 15,
        Drag = 0.90f,
        StretchBySpeed = 5.5f
    };

    public static readonly ParticleSystemStyle CarnifexShadowWispParticle = new()
    {
        Shape = ParticleShape.Orb,
        DarkColor = new Color(4, 2, 6),
        MainColor = new Color(68, 6, 18),
        CoreColor = new Color(224, 24, 52),
        BloomHalo = false,
        Lifetime = 22,
        Drag = 0.92f
    };

    public static readonly ParticleSystemStyle CarnifexBloodNeedleParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(12, 2, 6),
        MainColor = new Color(235, 22, 48),
        CoreColor = new Color(255, 226, 232),
        Lifetime = 17,
        Drag = 0.90f,
        StretchBySpeed = 5.8f
    };

    /// <summary>
    /// Рисует полупрозрачный чёрный теневой клинок, вырывающийся из земли (ShadowBladeEruption.fx),
    /// + дрожащий красный CrossFlare в основании и вдоль всей центральной оси меча.
    /// </summary>
    public static void DrawShadowBladeEruption(
        SpriteBatch sb,
        Vector2 baseWorld,
        float bladeAngle,
        float lengthPx,
        float widthPx,
        float erupt01,
        float opacity,
        float tremor01,
        float seed,
        Color voidColor,
        Color edgeColor,
        Color coreColor,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || lengthPx <= 8f || widthPx <= 4f)
            return;

        Vector2 dir = bladeAngle.ToRotationVector2();
        Vector2 centerWorld = baseWorld + dir * (lengthPx * 0.50f);
        float time = Main.GlobalTimeWrappedHourly;

        // 1. Основное полупрозрачное чёрное тело клинка (шейдер ShadowBladeEruption.fx)
        Effect? fx = ShadowBladeEruptionShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(time);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uErupt"]?.SetValue(Math.Clamp(erupt01, 0f, 1.15f));
            fx.Parameters["uTremor"]?.SetValue(Math.Clamp(tremor01, 0f, 1.2f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uAspect"]?.SetValue(Math.Clamp(lengthPx / Math.Max(8f, widthPx), 1.6f, 12f));
            fx.Parameters["uVoidColor"]?.SetValue(voidColor.ToVector3());
            fx.Parameters["uEdgeColor"]?.SetValue(edgeColor.ToVector3());
            fx.Parameters["uCoreColor"]?.SetValue(coreColor.ToVector3());

            DrawShaderQuad(sb, fx, centerWorld, bladeAngle, lengthPx, widthPx, transformMatrix);
        }
        else
        {
            // Фоллбек до компиляции .fxb: многослойный полупрозрачный чёрный силуэт
            Texture2D diamond = SoftSharpDiamond;
            Vector2 orig = diamond.Size() * 0.5f;
            float visLen = lengthPx * Math.Clamp(erupt01, 0.05f, 1f);
            Vector2 midScreen = (baseWorld + dir * (visLen * 0.5f)) - Main.screenPosition;
            sb.Draw(diamond, midScreen, null, Surface(voidColor, 0.78f * opacity), bladeAngle, orig,
                new Vector2(visLen / diamond.Width, (widthPx * 0.72f) / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, midScreen, null, Emission(edgeColor, 0.65f * opacity), bladeAngle, orig,
                new Vector2((visLen * 0.92f) / diamond.Width, (widthPx * 0.22f) / diamond.Height), SpriteEffects.None, 0f);
        }

        // 2. Дрожащий красный CrossFlare строго по центру вдоль всего меча + в основании!
        float visLength = lengthPx * Math.Clamp(erupt01, 0.05f, 1f);
        float snap = MathF.Floor(time * 32f);
        Vector2 perp = new(-dir.Y, dir.X);

        // Основание клинка: пульсирующий дрожащий красный CrossFlare
        float baseJitterX = MathF.Sin(snap * 12.7f + seed) * 2.8f * tremor01;
        float baseJitterY = MathF.Cos(snap * 19.3f + seed * 1.7f) * 2.2f * tremor01;
        Vector2 baseFlarePos = (baseWorld + dir * 18f + perp * baseJitterX + dir * baseJitterY) - Main.screenPosition;

        DrawSharpCrossFlare(
            screenPos: baseFlarePos,
            forwardRotation: bladeAngle,
            progress: 0.16f + 0.18f * (1f - opacity),
            maxLengthPx: widthPx * 1.65f,
            maxThicknessPx: 14f,
            darkColor: voidColor,
            glowColor: coreColor,
            coreColor: new Color(255, 224, 230),
            opacity: 0.94f * opacity,
            crossRatio: 0.78f
        );

        // Вдоль всего меча по середине: серия дрожащих красных CrossFlare-узлов + осевой луч
        Texture2D star = PointedStarRay;
        Vector2 starOrig = star.Size() * 0.5f;
        Vector2 spineCenter = (baseWorld + dir * (visLength * 0.48f) + perp * (MathF.Sin(snap * 9.1f + seed) * 2.2f * tremor01)) - Main.screenPosition;
        float spinePulse = 0.82f + 0.18f * MathF.Sin(time * 38f + seed);

        sb.Draw(star, spineCenter, null, Emission(coreColor, 0.92f * opacity * spinePulse),
            bladeAngle, starOrig, new Vector2((visLength * 0.94f) / star.Width, 12.0f / star.Height), SpriteEffects.None, 0f);
        sb.Draw(star, spineCenter, null, Emission(new Color(255, 228, 234), 0.95f * opacity * spinePulse),
            bladeAngle, starOrig, new Vector2((visLength * 0.82f) / star.Width, 4.2f / star.Height), SpriteEffects.None, 0f);

        for (int k = 1; k <= 3; k++)
        {
            float frac = 0.24f * k;
            if (frac > erupt01)
                break;

            float jPerp = MathF.Sin(snap * (11.3f + k * 5.7f) + seed * 2.1f) * 3.4f * tremor01;
            float jAlong = MathF.Cos(snap * (15.1f + k * 4.3f) + seed) * 3.0f * tremor01;
            Vector2 nodeScreen = (baseWorld + dir * (lengthPx * frac + jAlong) + perp * jPerp) - Main.screenPosition;
            float nodeScale = MathHelper.Lerp(1.0f, 0.62f, (k - 1) / 2f);

            DrawSharpCrossFlare(
                screenPos: nodeScreen,
                forwardRotation: bladeAngle,
                progress: 0.18f + 0.22f * (1f - opacity),
                maxLengthPx: widthPx * 1.15f * nodeScale,
                maxThicknessPx: 9.5f * nodeScale,
                darkColor: voidColor,
                glowColor: coreColor,
                coreColor: new Color(255, 226, 232),
                opacity: 0.88f * opacity,
                crossRatio: 0.56f
            );
        }
    }

    /// <summary>
    /// Рисует дрожащую теневую печать-воронку в земле в месте выхода клинка Carnifex:
    /// тёмный пульсирующий овал тени + дрожащее руническое 2.5D-кольцо + багровые теневые трещины.
    /// </summary>
    public static void DrawTremblingShadowSeal(
        SpriteBatch sb,
        Vector2 groundWorld,
        float radiusPx,
        float open01,
        float opacity,
        float seed)
    {
        if (Main.dedServ || opacity <= 0.01f || open01 <= 0.01f)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        float snap = MathF.Floor(time * 30f);
        float jx = MathF.Sin(snap * 17.3f + seed) * 2.6f;
        float jy = MathF.Cos(snap * 23.1f + seed * 1.4f) * 1.4f;
        Vector2 posWorld = groundWorld + new Vector2(jx, jy);
        Vector2 posScreen = posWorld - Main.screenPosition;

        Color pitchVoid = new(4, 1, 6);
        Color darkBlood = new(132, 10, 28);
        Color crimsonCore = new(242, 24, 54);
        Color paleCore = new(255, 214, 222);

        float r = radiusPx * MathHelper.SmoothStep(0.25f, 1.0f, open01);

        // 1. Глубокая дрожащая прореха тени в земле (2.5D-эллипс)
        Texture2D bloom = SoftBloomCircle;
        Vector2 bOrig = bloom.Size() * 0.5f;
        sb.Draw(bloom, posScreen, null, Surface(pitchVoid, 0.92f * opacity), 0f, bOrig,
            new Vector2((r * 2.45f) / bloom.Width, (r * 0.72f) / bloom.Height), SpriteEffects.None, 0f);
        sb.Draw(bloom, posScreen, null, Emission(darkBlood, 0.55f * opacity), 0f, bOrig,
            new Vector2((r * 1.95f) / bloom.Width, (r * 0.52f) / bloom.Height), SpriteEffects.None, 0f);

        // 2. Дрожащий 3D-гироскоп оккультной печати в горизонтальной плоскости земли
        Draw3DGyroscopeQuad(
            sb,
            CelestialOccultSeal,
            posWorld,
            radiusPx: r * 1.08f,
            spinZ: time * 2.6f + seed,
            pitchX: 1.26f,
            yawY: 0f,
            rollAfterZ: 0f,
            tint: crimsonCore * (0.85f * opacity),
            additive: true
        );

        // 3. Внутренняя тонкая дрожащая теневая трещина + лучи из разлома
        Texture2D diamond = SoftSharpDiamond;
        Vector2 dOrig = diamond.Size() * 0.5f;
        for (int i = 0; i < 6; i++)
        {
            float a = seed + i * (MathHelper.TwoPi / 6f) + MathF.Sin(snap * 7.1f + i) * 0.14f;
            Vector2 dir = new(MathF.Cos(a), MathF.Sin(a) * 0.30f);
            float rayLen = r * (0.65f + 0.35f * MathF.Abs(MathF.Sin(snap * 3.7f + i * 2.3f)));
            Vector2 mid = posScreen + dir * (rayLen * 0.55f);
            float rot = dir.ToRotation();

            sb.Draw(diamond, mid, null, Surface(pitchVoid, 0.90f * opacity), rot, dOrig,
                new Vector2(rayLen / diamond.Width, 6.5f / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, mid, null, Emission(crimsonCore, 0.82f * opacity), rot, dOrig,
                new Vector2((rayLen * 0.85f) / diamond.Width, 2.4f / diamond.Height), SpriteEffects.None, 0f);
        }

        sb.Draw(diamond, posScreen, null, Emission(paleCore, 0.88f * opacity), 0f, dOrig,
            new Vector2((r * 1.10f) / diamond.Width, 3.2f / diamond.Height), SpriteEffects.None, 0f);
    }
}

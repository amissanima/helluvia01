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
    public static readonly ParticleSystemStyle TartarusEmberParticle = new()
    {
        Shape = ParticleShape.StarShard,
        DarkColor = new Color(18, 2, 4),
        MainColor = new Color(245, 58, 18),
        CoreColor = new Color(255, 224, 138),
        AlignToVelocity = false,
        AngularVelocity = 0.14f,
        BloomHalo = true,
        Lifetime = 28,
        Drag = 0.94f
    };

    private static readonly OccultSealProfile TartarusChargeSealProfile = new(
        Foreshorten: 0.46f,
        FlashIntensity: 1.45f,
        FlashScaleMult: 1.95f,
        RingThickness: 4.2f,
        PentagramThickness: 3.8f
    );

    private static readonly OccultSealProfile TartarusPillarSealProfile = new(
        Foreshorten: 0.36f,
        FlashIntensity: 1.65f,
        FlashScaleMult: 2.10f,
        RingThickness: 4.8f,
        PentagramThickness: 4.4f
    );

    private static readonly OccultSealProfile TartarusMarkSealProfile = new(
        Foreshorten: 0.96f,
        FlashIntensity: 1.35f,
        FlashScaleMult: 1.65f,
        RingThickness: 3.8f,
        PentagramThickness: 3.6f
    );

    private static bool _checkedTartarusHellfireFx;
    private static Effect? _tartarusHellfireFx;

    private static Effect? GetTartarusHellfireEffect()
    {
        if (!_checkedTartarusHellfireFx)
        {
            _checkedTartarusHellfireFx = true;
            const string path = "helluvia01/Content/Effects/TartarusHellfire";
            if (ModContent.FileExists(path + ".fxb"))
                _tartarusHellfireFx = GetShader(path);
        }
        return _tartarusHellfireFx is { IsDisposed: false } fx ? fx : null;
    }

    private static bool TryDrawTartarusHellfireVolume(
        SpriteBatch sb,
        Vector2 startScreen,
        float axisAngle,
        float lengthPx,
        float visualWidthPx,
        float speed,
        float opacity,
        float seed,
        float tipTaper,
        float heatBoost,
        Matrix view)
    {
        if (Main.dedServ || lengthPx < 10f || visualWidthPx < 8f || opacity <= 0.01f)
            return false;

        Effect? fx = GetTartarusHellfireEffect();
        if (fx == null)
            return false;

        Texture2D pixel = TextureAssets.MagicPixel.Value;
        float aspect = Math.Clamp(lengthPx / MathF.Max(24f, visualWidthPx), 1.8f, 22.0f);

        sb.End();
        fx.CurrentTechnique = fx.Techniques["TartarusHellfire"];
        fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
        fx.Parameters["uSpeed"]?.SetValue(speed);
        fx.Parameters["uOpacity"]?.SetValue(opacity);
        fx.Parameters["uSeed"]?.SetValue(seed);
        fx.Parameters["uAspect"]?.SetValue(aspect);
        fx.Parameters["uTipTaper"]?.SetValue(tipTaper);
        fx.Parameters["uHeat"]?.SetValue(heatBoost);

        sb.Begin(
            SpriteSortMode.Immediate,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            fx,
            view
        );
        sb.Draw(
            pixel,
            startScreen,
            null,
            Color.White,
            axisAngle,
            new Vector2(0f, pixel.Height * 0.5f),
            new Vector2(lengthPx / pixel.Width, visualWidthPx / pixel.Height),
            SpriteEffects.None,
            0f
        );
        sb.End();

        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            view
        );
        return true;
    }

    private static void DrawInfernalPentagramMasterpiece(
        SpriteBatch sb,
        Vector2 screenCenter,
        float radiusPx,
        float aimRotation,
        float spinRotation,
        float opacity,
        float foreshorten,
        float flashProgress,
        OccultSealProfile sealProfile)
    {
        if (Main.dedServ || opacity <= 0.01f || radiusPx < 4f)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        float op = Math.Clamp(opacity, 0f, 1f);

        Color pitchBlack = new(5, 0, 3);
        Color bloodCrimson = new(215, 16, 30);
        Color hellOrange = new(255, 112, 26);
        Color moltenGold = new(255, 220, 128);
        Color whiteHot = new(255, 248, 224);

        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D star = PointedStarRay;

        Vector2 axisAlong = aimRotation.ToRotationVector2();
        Vector2 axisPerp = new(-axisAlong.Y, axisAlong.X);

        Vector2 ProjectRingPoint(float angleRad, float r)
        {
            float ca = MathF.Cos(angleRad);
            float sa = MathF.Sin(angleRad);
            return screenCenter + axisAlong * (ca * r * foreshorten) + axisPerp * (sa * r);
        }

        Vector2 ellipseBloom = new((radiusPx * 2.55f * foreshorten) / bloom.Width, (radiusPx * 2.55f) / bloom.Height);
        sb.Draw(bloom, screenCenter, null, Surface(pitchBlack, 0.78f * op), aimRotation, bloom.Size() * 0.5f, ellipseBloom, SpriteEffects.None, 0f);
        sb.Draw(bloom, screenCenter, null, Emission(bloodCrimson, 0.54f * op), aimRotation, bloom.Size() * 0.5f, ellipseBloom * 1.16f, SpriteEffects.None, 0f);

        Vector2 ringScale = new((radiusPx * 2.16f * foreshorten) / shock.Width, (radiusPx * 2.16f) / shock.Height);
        sb.Draw(shock, screenCenter, null, Surface(pitchBlack, 0.92f * op), aimRotation, shock.Size() * 0.5f, ringScale * 1.07f, SpriteEffects.None, 0f);
        sb.Draw(shock, screenCenter, null, Emission(bloodCrimson, 0.96f * op), aimRotation, shock.Size() * 0.5f, ringScale * 1.01f, SpriteEffects.None, 0f);
        sb.Draw(shock, screenCenter, null, Emission(moltenGold, 0.88f * op), aimRotation, shock.Size() * 0.5f, ringScale * 0.94f, SpriteEffects.None, 0f);
        sb.Draw(shock, screenCenter, null, Emission(hellOrange, 0.72f * op), aimRotation, shock.Size() * 0.5f, ringScale * 0.76f, SpriteEffects.None, 0f);

        DrawOccultPentagramSeal(
            sb: sb,
            screenCenter: screenCenter,
            radiusPx: radiusPx,
            aimRotation: aimRotation,
            spinRotation: spinRotation,
            opacity: op,
            darkColor: pitchBlack,
            crimsonColor: bloodCrimson,
            coreColor: moltenGold,
            flashProgress: flashProgress,
            profile: sealProfile
        );

        Span<Vector2> verts = stackalloc Vector2[5];
        for (int i = 0; i < 5; i++)
        {
            float a = spinRotation + i * (MathHelper.TwoPi / 5f);
            verts[i] = ProjectRingPoint(a, radiusPx * 0.96f);
        }

        float lineScale = Math.Clamp(radiusPx / 64f, 0.65f, 1.85f);
        for (int i = 0; i < 5; i++)
        {
            Vector2 p0 = verts[i];
            Vector2 p1 = verts[(i + 2) % 5];

            DrawBeamSegment(sb, p0, p1, 6.2f * lineScale, Surface(pitchBlack, 0.90f * op));
            DrawBeamSegment(sb, p0, p1, 4.0f * lineScale, Emission(bloodCrimson, 0.96f * op));
            DrawBeamSegment(sb, p0, p1, 2.0f * lineScale, Emission(hellOrange, 0.94f * op));
            DrawBeamSegment(sb, p0, p1, 0.95f * lineScale, Emission(whiteHot, 0.92f * op));
        }

        for (int s = 0; s < 10; s++)
        {
            float a = -spinRotation * 0.65f + s * (MathHelper.TwoPi / 10f);
            Vector2 innerP = ProjectRingPoint(a, radiusPx * 0.98f);
            Vector2 outerP = ProjectRingPoint(a, radiusPx * (s % 2 == 0 ? 1.24f : 1.13f));
            Vector2 d = outerP - innerP;
            float len = d.Length();
            if (len < 1f) continue;

            float ang = d.ToRotation();
            Vector2 mid = (innerP + outerP) * 0.5f;
            float spikeW = (s % 2 == 0 ? 7.0f : 4.2f) * lineScale;

            sb.Draw(diamond, mid, null, Surface(pitchBlack, 0.88f * op), ang, diamond.Size() * 0.5f, new Vector2((len * 1.25f) / diamond.Width, (spikeW * 1.35f) / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, mid, null, Emission(s % 2 == 0 ? hellOrange : bloodCrimson, 0.94f * op), ang, diamond.Size() * 0.5f, new Vector2(len / diamond.Width, spikeW / diamond.Height), SpriteEffects.None, 0f);
        }

        for (int i = 0; i < 5; i++)
        {
            float vPulse = 0.72f + 0.36f * MathF.Sin(time * 12f + i * 1.256f);
            float flareSize = MathHelper.Lerp(18f, 34f, flashProgress) * lineScale * vPulse;
            sb.Draw(bloom, verts[i], null, Emission(hellOrange, 0.65f * op), 0f, bloom.Size() * 0.5f, (flareSize * 1.1f) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(star, verts[i], null, Emission(whiteHot, 0.95f * op), aimRotation, star.Size() * 0.5f, new Vector2(flareSize / star.Width, (3.2f * lineScale) / star.Height), SpriteEffects.None, 0f);
            sb.Draw(star, verts[i], null, Emission(moltenGold, 0.90f * op), aimRotation + MathHelper.PiOver2, star.Size() * 0.5f, new Vector2((flareSize * 0.82f) / star.Width, (2.6f * lineScale) / star.Height), SpriteEffects.None, 0f);
        }
    }

    public static void DrawTartarusPentagramCharge(
        SpriteBatch sb,
        Vector2 bowCenterWorld,
        float aimAngle,
        float charge01,
        bool isDoublePentagramRmb,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        float t = Math.Clamp(charge01, 0f, 1f);
        float ease = 1f - MathF.Pow(1f - t, 2.2f);
        Vector2 fwd = aimAngle.ToRotationVector2();
        Vector2 mainPos = bowCenterWorld - Main.screenPosition + fwd * 28f;

        Color crimson = new(238, 28, 36);
        Color hellOrange = new(255, 118, 28);
        Texture2D ribbon = SoftBeamRibbon;

        float mainR = MathHelper.Lerp(22f, isDoublePentagramRmb ? 72f : 64f, ease);
        DrawInfernalPentagramMasterpiece(
            sb: sb,
            screenCenter: mainPos,
            radiusPx: mainR,
            aimRotation: aimAngle,
            spinRotation: time * (3.8f + 3.6f * t) + seed,
            opacity: MathHelper.Lerp(0.42f, 1.0f, ease),
            foreshorten: 0.46f,
            flashProgress: t,
            sealProfile: TartarusChargeSealProfile
        );

        if (isDoublePentagramRmb)
        {
            float subT = Math.Clamp((t - 0.12f) / 0.88f, 0f, 1f);
            if (subT > 0.01f)
            {
                float subEase = 1f - MathF.Pow(1f - subT, 2.2f);
                Vector2 subPos = mainPos + fwd * MathHelper.Lerp(16f, 48f, subEase);
                float subR = MathHelper.Lerp(12f, 40f, subEase);

                DrawInfernalPentagramMasterpiece(
                    sb: sb,
                    screenCenter: subPos,
                    radiusPx: subR,
                    aimRotation: aimAngle,
                    spinRotation: -time * (6.2f + 4.2f * subT) - seed,
                    opacity: subEase,
                    foreshorten: 0.44f,
                    flashProgress: subT,
                    sealProfile: TartarusChargeSealProfile
                );

                float teleLen = MathHelper.Lerp(180f, 820f, subEase);
                float teleW = MathHelper.Lerp(9.5f, 3.0f, subT);
                sb.Draw(ribbon, subPos, null, Emission(crimson, 0.45f + 0.45f * subT),
                    aimAngle, new Vector2(0f, ribbon.Height * 0.5f), new Vector2(teleLen / ribbon.Width, (teleW * 2.2f) / ribbon.Height), SpriteEffects.None, 0f);
                sb.Draw(ribbon, subPos, null, Emission(hellOrange, 0.65f + 0.35f * subT),
                    aimAngle, new Vector2(0f, ribbon.Height * 0.5f), new Vector2(teleLen / ribbon.Width, teleW / ribbon.Height), SpriteEffects.None, 0f);
            }
        }
    }

    public static void DrawTartarusFlamePillar(
        SpriteBatch sb,
        float pillarWorldX,
        float bottomWorldY,
        float currentTopWorldY,
        float cursorWorldY,
        float pillarWidthPx,
        float lifeAlpha,
        float seed,
        int ageTicks,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || lifeAlpha <= 0.01f)
            return;

        float height = bottomWorldY - currentTopWorldY;
        if (height <= 12f)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;

        Vector2 bottomWorld = new(pillarWorldX, bottomWorldY);
        Vector2 bottomScreen = bottomWorld - Main.screenPosition;
        Vector2 topScreen = new Vector2(pillarWorldX, currentTopWorldY) - Main.screenPosition;
        Vector2 cursorScreen = new Vector2(pillarWorldX, cursorWorldY) - Main.screenPosition;

        Color pitchBlack = new(5, 0, 3);
        Color bloodCrimson = new(215, 16, 28);
        Color hellOrange = new(255, 108, 22);
        Color moltenGold = new(255, 220, 128);

        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D ribbon = SoftBeamRibbon;

        float pulse = 0.94f + 0.06f * MathF.Sin(time * 20f + seed);
        float w = pillarWidthPx * MathHelper.Lerp(0.45f, 1.0f, lifeAlpha) * pulse;
        float eruptFlash = Math.Clamp(1f - ageTicks / 14f, 0f, 1f);
        const float upAngle = -MathHelper.PiOver2;

        sb.Draw(bloom, cursorScreen, null, Emission(bloodCrimson, 0.36f * lifeAlpha),
            0f, bloom.Size() * 0.5f, (w * 3.1f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, topScreen + new Vector2(0f, 40f), null, Emission(hellOrange, 0.32f * lifeAlpha),
            0f, bloom.Size() * 0.5f, (w * 2.4f) / bloom.Width, SpriteEffects.None, 0f);

        float shaderHeight = height + 135f;
        float shaderVisualWidth = w * 2.15f;
        bool drewHellfire = TryDrawTartarusHellfireVolume(
            sb: sb,
            startScreen: bottomScreen,
            axisAngle: upAngle,
            lengthPx: shaderHeight,
            visualWidthPx: shaderVisualWidth,
            speed: 4.5f,
            opacity: lifeAlpha,
            seed: seed,
            tipTaper: 1.0f,
            heatBoost: eruptFlash * 0.85f,
            view: view
        );

        if (!drewHellfire)
        {
            Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);
            sb.Draw(ribbon, bottomScreen, null, Surface(pitchBlack, 0.88f * lifeAlpha), upAngle, ribOrig, new Vector2(height / ribbon.Width, (w * 1.15f) / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(ribbon, bottomScreen, null, Emission(bloodCrimson, 0.96f * lifeAlpha), upAngle, ribOrig, new Vector2(height / ribbon.Width, (w * 0.82f) / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(ribbon, bottomScreen, null, Emission(hellOrange, 0.96f * lifeAlpha), upAngle, ribOrig, new Vector2((height * 0.96f) / ribbon.Width, (w * 0.42f) / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(ribbon, bottomScreen, null, Emission(moltenGold, 0.92f * lifeAlpha), upAngle, ribOrig, new Vector2((height * 0.90f) / ribbon.Width, (w * 0.16f) / ribbon.Height), SpriteEffects.None, 0f);
        }

        Vector2 shockOrig = shock.Size() * 0.5f;
        for (int r = 0; r < 2; r++)
        {
            float rp = (time * 1.95f + r * 0.5f + seed * 0.13f) % 1f;
            float rFade = MathF.Sin(rp * MathHelper.Pi) * 0.68f * lifeAlpha;
            Vector2 rPos = Vector2.Lerp(cursorScreen + new Vector2(0f, 180f), topScreen + new Vector2(0f, 36f), rp);
            float rDiam = MathHelper.Lerp(w * 1.45f, w * 2.15f, rp);
            Vector2 s25 = new((rDiam * 0.30f) / shock.Width, rDiam / shock.Height);
            sb.Draw(shock, rPos, null, Emission(r == 0 ? hellOrange : bloodCrimson, rFade), upAngle, shockOrig, s25, SpriteEffects.None, 0f);
        }

        float mainSealRadius = w * 1.18f * (1f + eruptFlash * 0.28f);
        DrawInfernalPentagramMasterpiece(
            sb: sb,
            screenCenter: cursorScreen,
            radiusPx: mainSealRadius,
            aimRotation: upAngle,
            spinRotation: time * 3.4f + seed,
            opacity: lifeAlpha,
            foreshorten: 0.34f,
            flashProgress: 0.45f + 0.55f * eruptFlash,
            sealProfile: TartarusPillarSealProfile
        );

        Vector2 upperSealPos = cursorScreen + new Vector2(0f, -54f);
        DrawInfernalPentagramMasterpiece(
            sb: sb,
            screenCenter: upperSealPos,
            radiusPx: w * 0.68f,
            aimRotation: upAngle,
            spinRotation: -time * 5.1f - seed,
            opacity: 0.82f * lifeAlpha,
            foreshorten: 0.32f,
            flashProgress: 0.35f + 0.50f * eruptFlash,
            sealProfile: TartarusChargeSealProfile
        );

        if (eruptFlash > 0.04f)
        {
            DrawSharpCrossFlare(
                screenPos: cursorScreen,
                forwardRotation: 0f,
                progress: 1f - eruptFlash,
                maxLengthPx: w * 3.2f,
                maxThicknessPx: 20f,
                darkColor: pitchBlack,
                glowColor: hellOrange,
                coreColor: moltenGold,
                opacity: eruptFlash * lifeAlpha,
                crossRatio: 0.48f
            );
        }
    }

    public static void DrawTartarusFlameLaser(
        SpriteBatch sb,
        Vector2 startWorld,
        Vector2 endWorld,
        float lifeProgress,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || lifeProgress >= 1f)
            return;

        float fade = MathF.Pow(1f - Math.Clamp(lifeProgress, 0f, 1f), 1.32f);
        if (fade <= 0.01f)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;
        Vector2 startScreen = startWorld - Main.screenPosition;
        Vector2 endScreen = endWorld - Main.screenPosition;
        Vector2 delta = endScreen - startScreen;
        float len = delta.Length();
        if (len < 6f)
            return;

        float angle = delta.ToRotation();
        float w = MathHelper.Lerp(118f, 24f, lifeProgress);

        Color pitchBlack = new(5, 0, 3);
        Color crimson = new(242, 26, 36);
        Color hellOrange = new(255, 118, 26);
        Color hotCore = new(255, 232, 168);

        Texture2D ribbon = SoftBeamRibbon;
        Texture2D bloom = SoftBloomCircle;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);

        bool drewHellfire = TryDrawTartarusHellfireVolume(
            sb: sb,
            startScreen: startScreen,
            axisAngle: angle,
            lengthPx: len,
            visualWidthPx: w,
            speed: 9.8f,
            opacity: fade,
            seed: seed,
            tipTaper: 0.22f,
            heatBoost: 0.65f * fade,
            view: view
        );

        if (!drewHellfire)
        {
            sb.Draw(ribbon, startScreen, null, Surface(pitchBlack, 0.85f * fade), angle, ribOrig, new Vector2(len / ribbon.Width, (w * 0.55f) / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(ribbon, startScreen, null, Emission(crimson, 0.98f * fade), angle, ribOrig, new Vector2(len / ribbon.Width, (w * 0.34f) / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(ribbon, startScreen, null, Emission(hellOrange, 0.98f * fade), angle, ribOrig, new Vector2(len / ribbon.Width, (w * 0.16f) / ribbon.Height), SpriteEffects.None, 0f);
        }

        sb.Draw(ribbon, startScreen, null, Emission(hotCore, 0.92f * fade),
            angle, ribOrig, new Vector2(len / ribbon.Width, MathHelper.Lerp(10f, 2f, lifeProgress) / ribbon.Height), SpriteEffects.None, 0f);

        Vector2 fwd = angle.ToRotationVector2();
        DrawInfernalPentagramMasterpiece(sb, startScreen + fwd * 14f, 70f * (0.72f + 0.36f * fade), angle, time * 7.5f + seed, fade, 0.38f, fade, TartarusPillarSealProfile);
        DrawInfernalPentagramMasterpiece(sb, startScreen + fwd * 54f, 40f * (0.72f + 0.36f * fade), angle, -time * 9.5f - seed, fade * 0.9f, 0.36f, fade, TartarusChargeSealProfile);

        DrawSharpCrossFlare(startScreen, angle, lifeProgress, 240f, 18f, pitchBlack, hellOrange, hotCore, fade, 0.72f);

        sb.Draw(bloom, endScreen, null, Emission(hellOrange, 0.82f * fade), 0f, bloom.Size() * 0.5f, 155f / bloom.Width, SpriteEffects.None, 0f);
        DrawSharpCrossFlare(endScreen, angle, lifeProgress, 290f, 20f, pitchBlack, crimson, hotCore, fade, 0.84f);
    }

    public static void DrawTartarusMarkOnNpc(
        SpriteBatch sb,
        NPC npc,
        float fade,
        float popFlash)
    {
        if (Main.dedServ || fade <= 0.01f)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Vector2 center = npc.Center - Main.screenPosition;
        float pop = 1f + popFlash * 0.38f;
        float r = Math.Clamp(MathF.Max(npc.width, npc.height) * 0.56f, 28f, 58f) * pop;

        DrawInfernalPentagramMasterpiece(
            sb: sb,
            screenCenter: center,
            radiusPx: r,
            aimRotation: -MathHelper.PiOver2,
            spinRotation: time * 2.8f,
            opacity: 0.96f * fade,
            foreshorten: 0.96f,
            flashProgress: 0.35f + 0.65f * popFlash,
            sealProfile: TartarusMarkSealProfile
        );
    }

    // =========================================================================
    // 5. ОСТАТОЧНЫЙ ВЗРЫВ ПЕНТАГРАММЫ + ЯЗЫКИ АДСКОГО ОГНЯ В ОСТАЛЬНЫХ МЕЧЕНЫХ!
    // =========================================================================

    private struct TartarusPentagramReleaseVfx
    {
        public bool Active;
        public byte Kind; // 0 = PentagramRelease, 1 = FlameTongue
        public Vector2 WorldPos;
        public Vector2 EndWorldPos;
        public float AimAngle;
        public bool IsDoubleRmb;
        public int Age;
        public int MaxAge;
        public float Seed;
    }

    private const int MaxTartarusReleases = 48;
    private static readonly TartarusPentagramReleaseVfx[] _tartarusReleases = new TartarusPentagramReleaseVfx[MaxTartarusReleases];
    private static int _tartarusReleaseCursor;

    public static void SpawnTartarusPentagramRelease(Vector2 pentagramWorld, float aimAngle, bool isDoubleRmb)
    {
        if (Main.dedServ)
            return;

        _tartarusReleases[_tartarusReleaseCursor] = new TartarusPentagramReleaseVfx
        {
            Active = true,
            Kind = 0,
            WorldPos = pentagramWorld,
            AimAngle = aimAngle,
            IsDoubleRmb = isDoubleRmb,
            Age = 0,
            MaxAge = isDoubleRmb ? 18 : 15,
            Seed = Main.rand.NextFloat(1f, 999f)
        };
        _tartarusReleaseCursor = (_tartarusReleaseCursor + 1) % MaxTartarusReleases;

        ParticleSystem.SpawnBurst(TartarusEmberParticle, pentagramWorld, isDoubleRmb ? 20 : 14, 3.5f, 14f, 0.90f, 1.85f);
        ParticleSystem.SpawnBurst(UmbralDarkWispParticle, pentagramWorld, isDoubleRmb ? 10 : 7, 2.5f, 10f, 0.90f, 1.65f);
        SpawnParallaxNeedleWave(
            epicenterWorld: pentagramWorld,
            count: isDoubleRmb ? 18 : 12,
            minSpeed: 10f,
            maxSpeed: isDoubleRmb ? 32f : 24f,
            glowColor: new Color(245, 58, 18),
            coreColor: new Color(255, 228, 148),
            drag: 0.89f,
            minLife: 8,
            maxLife: 16,
            lengthScale: isDoubleRmb ? 1.25f : 1.05f
        );
    }

    /// <summary>
    /// Извилистый огненный язык адского пламени, выстреливающий из основного столба Tartarus Pyre
    /// прямо во второстепенного меченого врага!
    /// </summary>
    public static void SpawnTartarusFlameTongue(Vector2 pillarOriginWorld, Vector2 targetWorld)
    {
        if (Main.dedServ)
            return;

        _tartarusReleases[_tartarusReleaseCursor] = new TartarusPentagramReleaseVfx
        {
            Active = true,
            Kind = 1,
            WorldPos = pillarOriginWorld,
            EndWorldPos = targetWorld,
            AimAngle = (targetWorld - pillarOriginWorld).ToRotation(),
            IsDoubleRmb = false,
            Age = 0,
            MaxAge = 13,
            Seed = Main.rand.NextFloat(1f, 999f)
        };
        _tartarusReleaseCursor = (_tartarusReleaseCursor + 1) % MaxTartarusReleases;

        ParticleSystem.SpawnBurst(TartarusEmberParticle, targetWorld, 7, 2.5f, 11f, 0.70f, 1.35f);
    }

    internal static void ClearTartarusReleaseVfx() => Array.Clear(_tartarusReleases, 0, _tartarusReleases.Length);

    internal static void UpdateTartarusReleaseVfx()
    {
        if (Main.dedServ)
            return;

        for (int i = 0; i < MaxTartarusReleases; i++)
        {
            if (!_tartarusReleases[i].Active) continue;
            _tartarusReleases[i].Age++;
            if (_tartarusReleases[i].Age >= _tartarusReleases[i].MaxAge)
                _tartarusReleases[i].Active = false;
        }
    }

    internal static void DrawAllTartarusReleaseVfx(SpriteBatch sb)
    {
        if (Main.dedServ)
            return;

        bool anyActive = false;
        for (int i = 0; i < MaxTartarusReleases; i++)
        {
            if (_tartarusReleases[i].Active) { anyActive = true; break; }
        }
        if (!anyActive)
            return;

        Matrix view = Main.GameViewMatrix.TransformationMatrix;
        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            view
        );

        Color pitchBlack = new(8, 1, 4);
        Color crimson = new(242, 32, 24);
        Color hellOrange = new(255, 132, 32);
        Color hotCore = new(255, 244, 198);
        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;

        for (int i = 0; i < MaxTartarusReleases; i++)
        {
            ref readonly TartarusPentagramReleaseVfx v = ref _tartarusReleases[i];
            if (!v.Active) continue;

            float p = Math.Clamp(v.Age / (float)Math.Max(1, v.MaxAge), 0f, 1f);
            float fade = MathF.Pow(1f - p, 1.30f);
            if (fade <= 0.01f) continue;

            float ease = 1f - MathF.Pow(1f - p, 2.35f);

            if (v.Kind == 1)
            {
                // ЯЗЫК АДСКОГО ОГНЯ ИЗ СТОЛБА В ПОМЕЧЕННУЮ ЦЕЛЬ!
                Vector2 delta = v.EndWorldPos - v.WorldPos;
                float len = delta.Length();
                if (len < 8f) continue;

                Vector2 dir = delta / len;
                Vector2 perp = new(-dir.Y, dir.X);
                float bendSign = (v.Seed % 2f) < 1f ? 1f : -1f;
                float archAmp = MathF.Min(78f, len * 0.16f) * bendSign;

                const int segs = 10;
                Span<Vector2> pts = stackalloc Vector2[segs];
                for (int k = 0; k < segs; k++)
                {
                    float u = k / (float)(segs - 1);
                    float sinArch = MathF.Sin(u * MathHelper.Pi) * archAmp;
                    float wave = MathF.Sin(u * MathHelper.TwoPi * 1.6f + v.Seed + p * 8f) * 14f * MathF.Sin(u * MathHelper.Pi);
                    pts[k] = Vector2.Lerp(v.WorldPos, v.EndWorldPos, u) + perp * (sinArch + wave);
                }

                Lighting.AddLight(v.EndWorldPos, new Vector3(1.15f, 0.32f, 0.14f) * fade);
                DrawCurvedRibbonMesh(pts, MathHelper.Lerp(34f, 6f, p), pitchBlack, crimson, hellOrange, scrollSpeed: 10.5f, turbulence: 0.72f, opacity: 0.96f * fade, taperStart: false, taperEnd: true, transformMatrix: view);
                DrawCurvedRibbonMesh(pts, MathHelper.Lerp(15f, 3f, p), crimson, hellOrange, hotCore, scrollSpeed: 13.0f, turbulence: 0.45f, opacity: 0.95f * fade, taperStart: false, taperEnd: true, transformMatrix: view);

                Vector2 endSc = v.EndWorldPos - Main.screenPosition;
                sb.Draw(bloom, endSc, null, Emission(hellOrange, 0.76f * fade), 0f, bloom.Size() * 0.5f, 76f / bloom.Width, SpriteEffects.None, 0f);
                DrawSharpCrossFlare(endSc, v.AimAngle, p, 125f, 11f, pitchBlack, crimson, hotCore, fade, 0.80f);
                continue;
            }

            Vector2 sc = v.WorldPos - Main.screenPosition;
            float baseLen = v.IsDoubleRmb ? 310f : 245f;

            sb.Draw(bloom, sc, null, Emission(crimson, 0.56f * fade), 0f, bloom.Size() * 0.5f, (baseLen * 0.65f * (0.45f + 0.55f * ease)) / bloom.Width, SpriteEffects.None, 0f);
            float ringD = MathHelper.Lerp(42f, v.IsDoubleRmb ? 185f : 148f, ease);
            Vector2 s25 = new((ringD * 0.44f) / shock.Width, ringD / shock.Height);
            sb.Draw(shock, sc, null, Emission(hellOrange, 0.88f * fade), v.AimAngle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);

            DrawSharpCrossFlare(
                screenPos: sc,
                forwardRotation: v.AimAngle,
                progress: p,
                maxLengthPx: baseLen,
                maxThicknessPx: v.IsDoubleRmb ? 22f : 17f,
                darkColor: pitchBlack,
                glowColor: crimson,
                coreColor: hotCore,
                opacity: fade,
                crossRatio: 0.86f
            );
        }

        sb.End();
    }
}

public sealed class TartarusPyreVfxSystem : ModSystem
{
    public override void Load() => On_Main.DrawProjectiles += DrawTartarusAfterProjectiles;
    public override void Unload()
    {
        On_Main.DrawProjectiles -= DrawTartarusAfterProjectiles;
        EffectDrawing.ClearTartarusReleaseVfx();
    }
    public override void ClearWorld() => EffectDrawing.ClearTartarusReleaseVfx();
    public override void PostUpdateProjectiles() => EffectDrawing.UpdateTartarusReleaseVfx();

    private static void DrawTartarusAfterProjectiles(On_Main.orig_DrawProjectiles orig, Main self)
    {
        orig(self);
        if (!Main.dedServ)
            EffectDrawing.DrawAllTartarusReleaseVfx(Main.spriteBatch);
    }
}

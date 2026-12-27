#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using ReLogic.Content;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public static readonly ParticleSystemStyle TidebreakerWaterNeedleParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(6, 22, 42),
        MainColor = new Color(36, 198, 245),
        CoreColor = new Color(224, 252, 255),
        Lifetime = 18,
        Drag = 0.91f,
        StretchBySpeed = 5.2f
    };

    public static readonly ParticleSystemStyle TidebreakerSeaStarParticle = new()
    {
        Shape = ParticleShape.StarShard,
        DarkColor = new Color(8, 28, 48),
        MainColor = new Color(54, 232, 228),
        CoreColor = new Color(238, 254, 255),
        AlignToVelocity = false,
        AngularVelocity = 0.16f,
        BloomHalo = true,
        Lifetime = 22,
        Drag = 0.92f
    };

    public static readonly ParticleSystemStyle BramblethornLeafShardParticle = new()
    {
        Shape = ParticleShape.StarShard,
        DarkColor = new Color(10, 32, 16),
        MainColor = new Color(46, 226, 118),
        CoreColor = new Color(214, 255, 168),
        AlignToVelocity = false,
        AngularVelocity = 0.20f,
        BloomHalo = true,
        Lifetime = 22,
        Drag = 0.92f
    };

    public static readonly ParticleSystemStyle BramblethornSporeNeedleParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(18, 12, 10),
        MainColor = new Color(142, 248, 72),
        CoreColor = new Color(242, 255, 210),
        Lifetime = 17,
        Drag = 0.90f,
        StretchBySpeed = 5.4f
    };

    /// <summary>
    /// Рисует компактную морскую цепь (уменьшена на 50% — scale 0.36f) между startWorld и endWorld.
    /// </summary>
    public static void DrawNauticalChainTether(
        SpriteBatch sb,
        Vector2 startWorld,
        Vector2 endWorld,
        float sagPx,
        float pulse01,
        float opacity = 1f,
        float scale = 0.36f)
    {
        if (Main.dedServ || opacity <= 0.01f)
            return;

        Vector2 startScreen = startWorld - Main.screenPosition;
        Vector2 endScreen = endWorld - Main.screenPosition;
        float dist = Vector2.Distance(startScreen, endScreen);
        if (dist < 3f)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Color seaIronTint = new(118, 164, 184);
        Color abyssInk = new(10, 18, 28);
        Color seaAzure = new(44, 218, 245);
        Color pearlCore = new(228, 252, 255);

        if (ModContent.HasAsset(ChainLinkSpritePath))
        {
            Texture2D linkTex = ModContent.Request<Texture2D>(ChainLinkSpritePath, AssetRequestMode.ImmediateLoad).Value;
            DrawChainTether(
                sb: sb,
                linkTex: linkTex,
                startScreen: startScreen,
                endScreen: endScreen,
                time: time,
                sagPx: sagPx,
                scale: scale,
                overlapRatio: 0.22f,
                tintColor: Color.Lerp(seaIronTint, seaAzure, pulse01 * 0.50f),
                crimsonGlowColor: pulse01 > 0.05f ? seaAzure : new Color(24, 118, 158),
                opacity: opacity,
                maxLinks: 180,
                sway: sagPx > 2f
            );
            return;
        }

        // Процедурные компактные кованые звенья (50% масштаб)
        Texture2D diamond = SoftSharpDiamond;
        Texture2D ring = SoftShockwaveRing;
        Vector2 dOrig = diamond.Size() * 0.5f;
        Vector2 rOrig = ring.Size() * 0.5f;
        float k = scale / 0.36f;

        int links = Math.Clamp((int)(dist / (7.0f * k)), 2, 160);
        for (int i = 0; i < links; i++)
        {
            float t = (i + 0.5f) / links;
            float tPrev = Math.Max(0f, t - 0.04f);
            float tNext = Math.Min(1f, t + 0.04f);

            Vector2 pos = EvaluateVoidTetherPoint(startScreen, endScreen, t, sagPx > 2f ? time : 0f, sagPx);
            Vector2 tan = EvaluateVoidTetherPoint(startScreen, endScreen, tNext, sagPx > 2f ? time : 0f, sagPx)
                - EvaluateVoidTetherPoint(startScreen, endScreen, tPrev, sagPx > 2f ? time : 0f, sagPx);
            float angle = tan.LengthSquared() > 0.001f ? tan.ToRotation() : (endScreen - startScreen).ToRotation();

            if (i % 2 == 0)
            {
                sb.Draw(ring, pos, null, Surface(abyssInk, 0.94f * opacity),
                    angle, rOrig, new Vector2((9.2f * k) / ring.Width, (5.4f * k) / ring.Height), SpriteEffects.None, 0f);
                sb.Draw(ring, pos, null, Surface(seaIronTint, 0.92f * opacity),
                    angle, rOrig, new Vector2((7.6f * k) / ring.Width, (4.0f * k) / ring.Height), SpriteEffects.None, 0f);
            }
            else
            {
                sb.Draw(diamond, pos, null, Surface(abyssInk, 0.94f * opacity),
                    angle, dOrig, new Vector2((7.8f * k) / diamond.Width, (2.8f * k) / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(diamond, pos, null, Surface(seaIronTint, 0.90f * opacity),
                    angle, dOrig, new Vector2((6.2f * k) / diamond.Width, (1.5f * k) / diamond.Height), SpriteEffects.None, 0f);
            }

            if (pulse01 > 0.05f)
            {
                float wave = 0.55f + 0.45f * MathF.Sin(t * 16f - time * 14f);
                sb.Draw(diamond, pos, null, Emission(seaAzure, 0.65f * pulse01 * wave * opacity),
                    angle, dOrig, new Vector2((7.2f * k) / diamond.Width, (2.2f * k) / diamond.Height), SpriteEffects.None, 0f);
                if (wave > 0.75f)
                {
                    sb.Draw(diamond, pos, null, Emission(pearlCore, 0.72f * pulse01 * opacity),
                        angle, dOrig, new Vector2((5.2f * k) / diamond.Width, (1.1f * k) / diamond.Height), SpriteEffects.None, 0f);
                }
            }
        }
    }

    public static void DrawBrambleVineWhipCurve(
        SpriteBatch sb,
        ReadOnlySpan<Vector2> worldPoints,
        float maxWidthPx,
        float time,
        float opacity = 1f)
    {
        if (Main.dedServ || worldPoints.Length < 3 || opacity <= 0.01f)
            return;

        Color ironwoodDark = new(20, 14, 12);
        Color briarCrimson = new(118, 28, 34);
        Color emeraldGlow = new(42, 224, 114);
        Color toxicLime = new(186, 255, 112);

        DrawCurvedRibbonMesh(
            worldPoints: worldPoints,
            maxWidthPx: maxWidthPx,
            darkColor: ironwoodDark,
            primaryColor: emeraldGlow,
            coreColor: toxicLime,
            scrollSpeed: 4.8f,
            turbulence: 1.05f,
            opacity: 0.90f * opacity
        );

        Texture2D diamond = SoftSharpDiamond;
        Vector2 orig = diamond.Size() * 0.5f;

        for (int i = 1; i < worldPoints.Length; i++)
        {
            float u = i / (float)(worldPoints.Length - 1);
            Vector2 p0 = worldPoints[i - 1] - Main.screenPosition;
            Vector2 p1 = worldPoints[i] - Main.screenPosition;
            Vector2 seg = p1 - p0;
            float len = seg.Length();
            if (len < 1f)
                continue;

            float rot = seg.ToRotation();
            Vector2 mid = (p0 + p1) * 0.5f;
            float segThick = MathHelper.Lerp(maxWidthPx * 0.58f, maxWidthPx * 0.24f, u);

            sb.Draw(diamond, mid, null, Surface(ironwoodDark, 0.92f * opacity),
                rot, orig, new Vector2((len * 1.25f) / diamond.Width, (segThick * 1.4f) / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, mid, null, Surface(briarCrimson, 0.85f * opacity),
                rot, orig, new Vector2((len * 1.15f) / diamond.Width, (segThick * 0.85f) / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, mid, null, Emission(emeraldGlow, 0.90f * opacity),
                rot, orig, new Vector2((len * 1.05f) / diamond.Width, (segThick * 0.42f) / diamond.Height), SpriteEffects.None, 0f);

            if (i % 2 == 0 && i < worldPoints.Length - 1)
            {
                float side = (i % 4 == 0) ? 1f : -1f;
                float barbAngle = rot + side * 0.92f;
                float barbLen = MathHelper.Lerp(22f, 12f, u);
                Vector2 barbPos = mid + barbAngle.ToRotationVector2() * (barbLen * 0.42f);

                sb.Draw(diamond, barbPos, null, Surface(ironwoodDark, 0.95f * opacity),
                    barbAngle, orig, new Vector2((barbLen * 1.15f) / diamond.Width, 5.8f / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(diamond, barbPos, null, Emission(emeraldGlow, 0.95f * opacity),
                    barbAngle, orig, new Vector2(barbLen / diamond.Width, 3.5f / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(diamond, barbPos, null, Emission(toxicLime, 0.92f * opacity),
                    barbAngle, orig, new Vector2((barbLen * 0.75f) / diamond.Width, 1.5f / diamond.Height), SpriteEffects.None, 0f);
            }
        }
    }
}

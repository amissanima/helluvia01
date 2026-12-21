#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public sealed record AzureAmbushPalette(
        Color DeepAbyss,
        Color SanctumBlue,
        Color SeraphAzure,
        Color IvoryGold,
        Color PureWhite)
    {
        public static AzureAmbushPalette Default { get; } = new(
            DeepAbyss: new Color(6, 16, 36),
            SanctumBlue: new Color(34, 118, 224),
            SeraphAzure: new Color(115, 226, 255),
            IvoryGold: new Color(255, 226, 148),
            PureWhite: new Color(246, 252, 255)
        );
    }

    public static readonly BurningShockwaveProfile AzurePortalRuptureWave = BurningShockwaveProfile.CosmicAbyss with
    {
        CoreColor = new Color(242, 252, 255),
        MidColor = new Color(115, 226, 255),
        TrailColor = new Color(26, 72, 168),
        StartRadiusPx = 32f,
        MaxRadiusPx = 1150f,
        EdgeThicknessPx = 22f,
        TrailLengthPx = 260f,
        FlowSpeed = 3.0f
    };

    public static void DrawAzureSanctuaryPortal(
        SpriteBatch sb,
        Vector2 worldCenter,
        float openProgress,
        float stabilityGlow,
        Matrix? transformMatrix = null,
        AzureAmbushPalette? palette = null)
    {
        if (Main.dedServ || openProgress <= 0.005f)
            return;

        AzureAmbushPalette pal = palette ?? AzureAmbushPalette.Default;
        float t = Math.Clamp(openProgress, 0f, 1f);
        float time = Main.GlobalTimeWrappedHourly;
        Vector2 screenCenter = worldCenter - Main.screenPosition;

        float breath = 0.94f + 0.06f * MathF.Sin(time * 6.5f);
        float radius = MathHelper.Lerp(18f, 92f, MathHelper.SmoothStep(0f, 1f, t)) * breath;

        Texture2D bloom = SoftBloomCircle;
        Texture2D ring = SoftShockwaveRing;
        Texture2D diamond = SoftSharpDiamond;

        sb.Draw(bloom, screenCenter, null, Surface(pal.DeepAbyss, 0.84f * t),
            0f, bloom.Size() * 0.5f, (radius * 2.9f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, screenCenter, null, Emission(pal.SeraphAzure, (0.48f + 0.22f * stabilityGlow) * t),
            0f, bloom.Size() * 0.5f, (radius * 2.5f) / bloom.Width, SpriteEffects.None, 0f);

        DrawDimensionalTear(
            worldCenter: worldCenter,
            rotation: MathHelper.PiOver2,
            lengthPx: radius * 2.65f,
            widthPx: radius * 1.15f,
            openProgress: t,
            seed: 4.17f,
            abyssColor: pal.DeepAbyss,
            nebulaColor: pal.SanctumBlue,
            rimColor: stabilityGlow > 0.1f ? pal.IvoryGold : pal.SeraphAzure,
            intensity: (1.15f + 0.35f * stabilityGlow) * t,
            transformMatrix: transformMatrix
        );

        DrawAccretionVortex(
            worldCenter: worldCenter,
            diameterPx: radius * 2.15f,
            intensity: 1.05f * t,
            suctionSpeed: stabilityGlow > 0.1f ? 1.1f : 2.3f,
            darkColor: pal.DeepAbyss,
            primaryColor: pal.SeraphAzure,
            coreColor: pal.PureWhite
        );

        DrawSapphireRays(
            sb, screenCenter,
            diameterPx: radius * 2.75f,
            rotation: time * 0.9f,
            outerColor: pal.SanctumBlue,
            innerColor: pal.SeraphAzure,
            coreColor: pal.PureWhite,
            intensity: 0.72f * t,
            rayDensity: 1.15f,
            coreRadius: 0.20f
        );

        for (int i = 0; i < 2; i++)
        {
            float a = time * (i == 0 ? 0.85f : -0.65f) + i * MathHelper.PiOver4;
            float r = radius * (i == 0 ? 1.12f : 1.34f);
            Color rimCol = i == 0 ? pal.SeraphAzure : pal.IvoryGold;
            sb.Draw(ring, screenCenter, null, Emission(rimCol, 0.55f * t),
                a, ring.Size() * 0.5f, new Vector2(r * 1.45f, r * 2.15f) / ring.Size(), SpriteEffects.None, 0f);
        }

        sb.Draw(diamond, screenCenter, null, Emission(pal.PureWhite, 0.92f * t),
            MathHelper.PiOver2, diamond.Size() * 0.5f, new Vector2(radius * 1.15f, radius * 0.24f) / diamond.Size(), SpriteEffects.None, 0f);
    }

    public static void DrawAzureArenaBounds(
        SpriteBatch sb,
        Rectangle arenaWorld,
        Vector2 playerWorld,
        float opacity,
        float bumpFlash,
        AzureAmbushPalette? palette = null)
    {
        if (Main.dedServ || opacity <= 0.005f || arenaWorld.Width <= 0 || arenaWorld.Height <= 0)
            return;

        AzureAmbushPalette pal = palette ?? AzureAmbushPalette.Default;
        float op = Math.Clamp(opacity, 0f, 1f);
        float time = Main.GlobalTimeWrappedHourly;

        Vector2 tl = new Vector2(arenaWorld.Left, arenaWorld.Top) - Main.screenPosition;
        Vector2 tr = new Vector2(arenaWorld.Right, arenaWorld.Top) - Main.screenPosition;
        Vector2 bl = new Vector2(arenaWorld.Left, arenaWorld.Bottom) - Main.screenPosition;
        Vector2 br = new Vector2(arenaWorld.Right, arenaWorld.Bottom) - Main.screenPosition;

        Texture2D ribbon = SoftBeamRibbon;
        Texture2D bloom = SoftBloomCircle;
        Texture2D diamond = SoftSharpDiamond;
        Vector2 ribbonOrig = new(0f, ribbon.Height * 0.5f);

        float pulse = 0.85f + 0.15f * MathF.Sin(time * 5.2f);
        float boost = 1f + 0.55f * Math.Clamp(bumpFlash, 0f, 1f);

        void DrawEdge(Vector2 a, Vector2 b)
        {
            Vector2 delta = b - a;
            float len = delta.Length();
            if (len < 2f) return;

            float rot = MathF.Atan2(delta.Y, delta.X);
            sb.Draw(ribbon, a, null, Surface(pal.DeepAbyss, 0.65f * op), rot, ribbonOrig, new Vector2(len / ribbon.Width, 26f / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(ribbon, a, null, Emission(pal.SanctumBlue, 0.62f * op * pulse * boost), rot, ribbonOrig, new Vector2(len / ribbon.Width, (18f * boost) / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(ribbon, a, null, Emission(pal.SeraphAzure, 0.88f * op * boost), rot, ribbonOrig, new Vector2(len / ribbon.Width, 6.5f / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(ribbon, a, null, Emission(pal.PureWhite, 0.92f * op), rot, ribbonOrig, new Vector2(len / ribbon.Width, 2.2f / ribbon.Height), SpriteEffects.None, 0f);
        }

        DrawEdge(tl, tr);
        DrawEdge(tr, br);
        DrawEdge(br, bl);
        DrawEdge(bl, tl);

        ReadOnlySpan<Vector2> corners = [tl, tr, br, bl];
        for (int i = 0; i < corners.Length; i++)
        {
            Vector2 c = corners[i];
            sb.Draw(bloom, c, null, Emission(pal.SeraphAzure, 0.55f * op * pulse), 0f, bloom.Size() * 0.5f, 62f / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(diamond, c, null, Emission(pal.IvoryGold, 0.90f * op), time * 0.6f + i * MathHelper.PiOver4, diamond.Size() * 0.5f, new Vector2(28f, 10f) / diamond.Size(), SpriteEffects.None, 0f);
        }

        Vector2 pScreen = playerWorld - Main.screenPosition;
        const float proximityThreshold = 135f;

        void DrawProximityFlare(float dist, Vector2 wallPoint, float angle)
        {
            if (dist >= proximityThreshold) return;
            float k = 1f - dist / proximityThreshold;
            float strength = k * k * op * (0.75f + 0.55f * bumpFlash);
            sb.Draw(bloom, wallPoint, null, Emission(pal.SeraphAzure, 0.65f * strength), 0f, bloom.Size() * 0.5f, MathHelper.Lerp(40f, 128f, k) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(diamond, wallPoint, null, Emission(pal.PureWhite, 0.95f * strength), angle, diamond.Size() * 0.5f, new Vector2(MathHelper.Lerp(32f, 118f, k), 8f) / diamond.Size(), SpriteEffects.None, 0f);
        }

        DrawProximityFlare(MathF.Abs(playerWorld.X - arenaWorld.Left), new Vector2(tl.X, pScreen.Y), MathHelper.PiOver2);
        DrawProximityFlare(MathF.Abs(arenaWorld.Right - playerWorld.X), new Vector2(tr.X, pScreen.Y), MathHelper.PiOver2);
        DrawProximityFlare(MathF.Abs(playerWorld.Y - arenaWorld.Top), new Vector2(pScreen.X, tl.Y), 0f);
        DrawProximityFlare(MathF.Abs(arenaWorld.Bottom - playerWorld.Y), new Vector2(pScreen.X, bl.Y), 0f);
    }

    public static void DrawPunisherPhaseAura(SpriteBatch sb, Vector2 worldCenter, float phaseAlpha, Vector2 velocity)
    {
        if (Main.dedServ || phaseAlpha <= 0.01f) return;
        AzureAmbushPalette pal = AzureAmbushPalette.Default;
        Vector2 at = worldCenter - Main.screenPosition;
        Texture2D bloom = SoftBloomCircle;
        Texture2D ring = SoftShockwaveRing;

        float pulse = 0.90f + 0.10f * MathF.Sin(Main.GlobalTimeWrappedHourly * 9f);
        sb.Draw(bloom, at, null, Emission(pal.SeraphAzure, 0.36f * phaseAlpha * pulse), 0f, bloom.Size() * 0.5f, 96f / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(ring, at, null, Emission(pal.IvoryGold, 0.42f * phaseAlpha), velocity.ToRotation(), ring.Size() * 0.5f, new Vector2(54f, 78f) / ring.Size(), SpriteEffects.None, 0f);
    }

    public static void DrawPunisherLungeTelegraph(SpriteBatch sb, Vector2 worldOrigin, float angle, float lengthPx, float progress)
    {
        if (Main.dedServ || progress <= 0.01f) return;
        AzureAmbushPalette pal = AzureAmbushPalette.Default;
        Vector2 start = worldOrigin - Main.screenPosition;
        Texture2D ribbon = SoftBeamRibbon;
        Vector2 orig = new(0f, ribbon.Height * 0.5f);

        float width = MathHelper.Lerp(14f, 3.2f, progress);
        float op = MathHelper.SmoothStep(0f, 1f, Math.Clamp(progress / 0.25f, 0f, 1f));
        Color col = progress > 0.65f ? pal.IvoryGold : pal.SeraphAzure;

        sb.Draw(ribbon, start, null, Emission(col, 0.65f * op), angle, orig, new Vector2(lengthPx / ribbon.Width, width / ribbon.Height), SpriteEffects.None, 0f);
        sb.Draw(ribbon, start, null, Emission(pal.PureWhite, 0.85f * op), angle, orig, new Vector2(lengthPx / ribbon.Width, (width * 0.35f) / ribbon.Height), SpriteEffects.None, 0f);
    }

    public static void DrawAzureSpear(SpriteBatch sb, Vector2 worldCenter, float rotation, float opacity)
    {
        if (Main.dedServ || opacity <= 0.01f) return;
        AzureAmbushPalette pal = AzureAmbushPalette.Default;
        Vector2 at = worldCenter - Main.screenPosition;
        Texture2D bloom = SoftBloomCircle;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D shard = SoftDiamondShard;

        sb.Draw(bloom, at, null, Emission(pal.SanctumBlue, 0.45f * opacity), 0f, bloom.Size() * 0.5f, 44f / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(diamond, at, null, Surface(pal.DeepAbyss, 0.85f * opacity), rotation, diamond.Size() * 0.5f, new Vector2(68f, 15f) / diamond.Size(), SpriteEffects.None, 0f);
        sb.Draw(shard, at, null, Emission(pal.SeraphAzure, 0.95f * opacity), rotation, shard.Size() * 0.5f, new Vector2(64f, 10f) / shard.Size(), SpriteEffects.None, 0f);
        sb.Draw(shard, at, null, Emission(pal.PureWhite, 0.98f * opacity), rotation, shard.Size() * 0.5f, new Vector2(46f, 4.2f) / shard.Size(), SpriteEffects.None, 0f);
    }

    public static void DrawAzureVerdictSigil(SpriteBatch sb, Vector2 worldCenter, float radiusPx, float telegraph01, float blast01)
    {
        if (Main.dedServ) return;
        AzureAmbushPalette pal = AzureAmbushPalette.Default;
        Vector2 at = worldCenter - Main.screenPosition;
        Texture2D ring = SoftShockwaveRing;
        Texture2D bloom = SoftBloomCircle;
        Texture2D ribbon = SoftBeamRibbon;

        if (blast01 <= 0.001f)
        {
            float op = MathHelper.SmoothStep(0f, 1f, Math.Clamp(telegraph01 / 0.20f, 0f, 1f));
            float innerR = MathHelper.Lerp(radiusPx * 0.15f, radiusPx, telegraph01);
            sb.Draw(bloom, at, null, Emission(pal.SanctumBlue, 0.28f * op), 0f, bloom.Size() * 0.5f, (radiusPx * 2.1f) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(ring, at, null, Emission(pal.SeraphAzure, 0.80f * op), telegraph01 * 1.4f, ring.Size() * 0.5f, new Vector2(radiusPx * 2f) / ring.Size(), SpriteEffects.None, 0f);
            sb.Draw(ring, at, null, Emission(pal.IvoryGold, 0.85f * op), -telegraph01 * 2.1f, ring.Size() * 0.5f, new Vector2(innerR * 2f) / ring.Size(), SpriteEffects.None, 0f);
            return;
        }

        float fade = MathF.Pow(1f - blast01, 1.45f);
        float pillarWidth = radiusPx * 1.75f * (0.45f + 0.55f * fade);
        Vector2 pillarOrig = new(0f, ribbon.Height * 0.5f);

        sb.Draw(ribbon, at + new Vector2(0f, 420f), null, Emission(pal.SeraphAzure, 0.82f * fade), -MathHelper.PiOver2, pillarOrig, new Vector2(840f / ribbon.Width, pillarWidth / ribbon.Height), SpriteEffects.None, 0f);
        sb.Draw(ribbon, at + new Vector2(0f, 420f), null, Emission(pal.PureWhite, 0.95f * fade), -MathHelper.PiOver2, pillarOrig, new Vector2(840f / ribbon.Width, (pillarWidth * 0.35f) / ribbon.Height), SpriteEffects.None, 0f);

        DrawSapphireRays(sb, at, radiusPx * 2.4f, blast01 * 2.2f, pal.SanctumBlue, pal.SeraphAzure, pal.PureWhite, intensity: 0.90f * fade, rayDensity: 1.2f, coreRadius: 0.22f);
    }

    public static void DrawPriestResurrectionChannel(SpriteBatch sb, Vector2 priestWorld, Vector2 corpseWorld, float progress01)
    {
        if (Main.dedServ) return;
        AzureAmbushPalette pal = AzureAmbushPalette.Default;
        Vector2 start = priestWorld - Main.screenPosition;
        Vector2 end = corpseWorld - Main.screenPosition;
        float t = Math.Clamp(progress01, 0f, 1f);
        float time = Main.GlobalTimeWrappedHourly;

        DrawBeamSegment(sb, start, end, 14f, Emission(pal.SanctumBlue, 0.55f));
        DrawBeamSegment(sb, start, end, 7.5f, Emission(pal.IvoryGold, 0.90f));
        DrawBeamSegment(sb, start, end, 2.8f, Emission(pal.PureWhite, 0.98f));

        Texture2D ring = SoftShockwaveRing;
        Texture2D bloom = SoftBloomCircle;
        const float outerDiam = 144f;
        float fillDiam = MathHelper.Lerp(18f, outerDiam, t);

        sb.Draw(bloom, end, null, Emission(pal.IvoryGold, 0.35f + 0.35f * t), 0f, bloom.Size() * 0.5f, (outerDiam * 1.4f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(ring, end, null, Emission(pal.SeraphAzure, 0.85f), time * 1.2f, ring.Size() * 0.5f, new Vector2(outerDiam) / ring.Size(), SpriteEffects.None, 0f);
        sb.Draw(ring, end, null, Emission(pal.IvoryGold, 0.95f), -time * 2.2f, ring.Size() * 0.5f, new Vector2(fillDiam) / ring.Size(), SpriteEffects.None, 0f);
    }

    public static void DrawPriestHealTether(SpriteBatch sb, Vector2 priestWorld, Vector2 allyWorld, float fade01)
    {
        if (Main.dedServ || fade01 <= 0.01f) return;
        AzureAmbushPalette pal = AzureAmbushPalette.Default;
        Vector2 a = priestWorld - Main.screenPosition;
        Vector2 b = allyWorld - Main.screenPosition;
        DrawBeamSegment(sb, a, b, 10f * fade01, Emission(pal.IvoryGold, 0.70f * fade01));
        DrawBeamSegment(sb, a, b, 3.5f * fade01, Emission(pal.PureWhite, 0.95f * fade01));
    }

    public static void DrawPriestHolyBlink(SpriteBatch sb, Vector2 fromWorld, Vector2 toWorld, float fade01)
    {
        if (Main.dedServ || fade01 <= 0.01f) return;
        AzureAmbushPalette pal = AzureAmbushPalette.Default;
        Vector2 a = fromWorld - Main.screenPosition;
        Vector2 b = toWorld - Main.screenPosition;
        Texture2D ring = SoftShockwaveRing;
        Texture2D bloom = SoftBloomCircle;

        DrawBeamSegment(sb, a, b, 8f * fade01, Emission(pal.IvoryGold, 0.75f * fade01));
        DrawBeamSegment(sb, a, b, 3f * fade01, Emission(pal.PureWhite, 0.95f * fade01));

        float diam = MathHelper.Lerp(112f, 34f, fade01);
        sb.Draw(bloom, a, null, Emission(pal.SeraphAzure, 0.55f * fade01), 0f, bloom.Size() * 0.5f, diam / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(ring, b, null, Emission(pal.IvoryGold, 0.90f * fade01), fade01 * 2f, ring.Size() * 0.5f, new Vector2(diam) / ring.Size(), SpriteEffects.None, 0f);
    }

    public static void DrawBulwarkMagnetField(SpriteBatch sb, Vector2 bulwarkWorld, float radiusPx, float hitFlash, float chargeRatio)
    {
        if (Main.dedServ) return;
        AzureAmbushPalette pal = AzureAmbushPalette.Default;
        Vector2 at = bulwarkWorld - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;
        Texture2D ring = SoftShockwaveRing;
        Texture2D bloom = SoftBloomCircle;

        float op = 0.26f + 0.32f * hitFlash;
        sb.Draw(ring, at, null, Emission(pal.SeraphAzure, op), time * 0.5f, ring.Size() * 0.5f, new Vector2(radiusPx * 2f) / ring.Size(), SpriteEffects.None, 0f);

        if (chargeRatio > 0.01f)
        {
            float inner = MathHelper.Lerp(42f, 118f, chargeRatio);
            sb.Draw(bloom, at, null, Emission(pal.IvoryGold, 0.25f + 0.35f * chargeRatio), 0f, bloom.Size() * 0.5f, (inner * 1.4f) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(ring, at, null, Emission(pal.IvoryGold, 0.55f + 0.40f * hitFlash), -time * 1.8f, ring.Size() * 0.5f, new Vector2(inner) / ring.Size(), SpriteEffects.None, 0f);
        }
    }

    public static void DrawGuardianAegisShield(SpriteBatch sb, Vector2 worldCenter, float radiusPx, float shieldRatio, bool isSource)
    {
        if (Main.dedServ || shieldRatio <= 0.005f) return;
        AzureAmbushPalette pal = AzureAmbushPalette.Default;
        Vector2 at = worldCenter - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;
        Texture2D ring = SoftShockwaveRing;
        Texture2D bloom = SoftBloomCircle;

        float diam = radiusPx * 2f * (0.95f + 0.05f * MathF.Sin(time * 8f));
        Color col = isSource ? pal.IvoryGold : pal.SeraphAzure;
        sb.Draw(bloom, at, null, Emission(col, 0.34f + 0.22f * shieldRatio), 0f, bloom.Size() * 0.5f, (diam * 1.35f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(ring, at, null, Emission(pal.IvoryGold, 0.92f), time * 1.5f, ring.Size() * 0.5f, new Vector2(diam) / ring.Size(), SpriteEffects.None, 0f);
        sb.Draw(ring, at, null, Emission(pal.PureWhite, 0.78f * shieldRatio), -time * 1.1f, ring.Size() * 0.5f, new Vector2(diam * 0.84f) / ring.Size(), SpriteEffects.None, 0f);
    }

    public static void DrawGuardianRoarLink(SpriteBatch sb, Vector2 bulwarkWorld, Vector2 priestWorld, float shieldRatio)
    {
        if (Main.dedServ || shieldRatio <= 0.005f) return;
        AzureAmbushPalette pal = AzureAmbushPalette.Default;
        Vector2 a = bulwarkWorld - Main.screenPosition;
        Vector2 b = priestWorld - Main.screenPosition;
        DrawBeamSegment(sb, a, b, 11f, Emission(pal.SanctumBlue, 0.42f * shieldRatio));
        DrawBeamSegment(sb, a, b, 5.2f, Emission(pal.IvoryGold, 0.85f * shieldRatio));
        DrawBeamSegment(sb, a, b, 2.0f, Emission(pal.PureWhite, 0.92f));
    }

    public static void DrawWallKickBurst(SpriteBatch sb, Vector2 wallWorld, float fade01)
    {
        if (Main.dedServ || fade01 <= 0.01f) return;
        AzureAmbushPalette pal = AzureAmbushPalette.Default;
        Vector2 at = wallWorld - Main.screenPosition;
        Texture2D ring = SoftShockwaveRing;
        float diam = MathHelper.Lerp(118f, 24f, fade01);
        sb.Draw(ring, at, null, Emission(pal.SeraphAzure, 0.85f * fade01), 0f, ring.Size() * 0.5f, new Vector2(diam * 0.55f, diam) / ring.Size(), SpriteEffects.None, 0f);
    }

    public static void DrawGodGivenCourageAura(SpriteBatch sb, Vector2 worldCenter)
    {
        if (Main.dedServ) return;
        AzureAmbushPalette pal = AzureAmbushPalette.Default;
        Vector2 at = worldCenter - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;
        Texture2D bloom = SoftBloomCircle;
        Texture2D diamond = SoftSharpDiamond;

        sb.Draw(bloom, at, null, Emission(pal.IvoryGold, 0.45f), 0f, bloom.Size() * 0.5f, 74f / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(diamond, at + new Vector2(0f, -34f + MathF.Sin(time * 6f) * 3f), null, Emission(pal.IvoryGold, 0.95f),
            0f, diamond.Size() * 0.5f, new Vector2(22f, 8f) / diamond.Size(), SpriteEffects.None, 0f);
    }
}

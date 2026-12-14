#nullable enable
using System;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.UI.Chat;

namespace helluvia01.Content.Mechanics.Tower.Rendering;

/// Рендерит внешнюю визуальную составляющую башни и предоставляет общий рендер багровых кристаллов.
public static class TowerMonumentRenderer
{
    private static readonly Vector2[] CrystalWorldOffsets =
    {
        new(-760f, 390f),
        new(760f, 390f),
        new(-560f, -270f),
        new(560f, -170f)
    };

    public static void DrawMonumentEffects(
        SpriteBatch sb,
        Point summitTile,
        Point entranceTile,
        Point[] crystalAnchorTiles)
    {
        if (summitTile == Point.Zero || entranceTile == Point.Zero)
            return;

        Vector2 summitWorld = summitTile.ToWorldCoordinates();
        Vector2 entranceWorld = entranceTile.ToWorldCoordinates() + new Vector2(8f, -24f);
        Vector2 monumentMid = Vector2.Lerp(summitWorld, entranceWorld, 0.5f);

        if (Vector2.DistanceSquared(monumentMid, Main.LocalPlayer.Center) > 4600f * 4600f)
            return;

        float time = Main.GlobalTimeWrappedHourly;

        Vector2 apexCrystalWorld = summitWorld + new Vector2(0f, -350f + MathF.Sin(time * 1.6f) * 16f);
        Vector2 vortexCenterWorld = apexCrystalWorld + new Vector2(0f, -65f);

        DrawSummitStormVortex(sb, vortexCenterWorld, time);

        int count = Math.Min(crystalAnchorTiles.Length, CrystalWorldOffsets.Length);
        Span<Vector2> sideCrystalPositions = stackalloc Vector2[4];
        Span<bool> sideCrystalValid = stackalloc bool[4];

        for (int i = 0; i < count; i++)
        {
            if (crystalAnchorTiles[i] == Point.Zero)
                continue;

            Vector2 anchorWorld = crystalAnchorTiles[i].ToWorldCoordinates();
            float bobY = MathF.Sin(time * 1.9f + i * 1.6f) * 20f;
            float swayX = MathF.Cos(time * 1.3f + i * 2.1f) * 10f;
            Vector2 crystalWorld = anchorWorld + CrystalWorldOffsets[i] + new Vector2(swayX, bobY);

            sideCrystalPositions[i] = crystalWorld;
            sideCrystalValid[i] = true;

            DrawCatenaryChain(sb, anchorWorld, crystalWorld, sagPx: 85f + (i < 2 ? 32f : 14f), time, i);

            float scale = i < 2 ? 3.10f : 2.65f;
            DrawCrimsonCrystalCluster(sb, crystalWorld, scale, time + i * 1.3f, shardCount: 8);

            EffectDrawing.DrawUltraHDLightning(
                sb,
                crystalWorld - Main.screenPosition,
                anchorWorld - Main.screenPosition,
                seed: MathF.Floor(time * 18f) + i * 23f,
                thicknessPx: 3.4f,
                maxDisplacementPx: 28f,
                opacity: 0.85f,
                darkShadowColor: new Color(16, 2, 6),
                primaryGlowColor: new Color(235, 22, 54),
                coreColor: new Color(255, 220, 228),
                spawnBranches: true
            );

            for (int r = 0; r < 2; r++)
            {
                float dirSide = (i % 2 == 0) ? MathHelper.Pi : 0f;
                float ang = dirSide + (r == 0 ? -0.55f : 0.55f) + MathF.Sin(time * 3.4f + i + r * 2f) * 0.35f;
                Vector2 skyEnd = crystalWorld + ang.ToRotationVector2() * (240f + 90f * MathF.Sin(time * 4.5f + i * 3f + r));

                EffectDrawing.DrawUltraHDLightning(
                    sb,
                    crystalWorld - Main.screenPosition,
                    skyEnd - Main.screenPosition,
                    seed: MathF.Floor(time * 22f) + i * 41f + r * 13f,
                    thicknessPx: 2.8f,
                    maxDisplacementPx: 26f,
                    opacity: 0.72f,
                    darkShadowColor: new Color(18, 2, 8),
                    primaryGlowColor: new Color(245, 28, 64),
                    coreColor: new Color(255, 215, 225),
                    spawnBranches: true
                );
            }
        }

        if (sideCrystalValid[0] && sideCrystalValid[2])
        {
            EffectDrawing.DrawUltraHDLightning(
                sb,
                sideCrystalPositions[2] - Main.screenPosition,
                sideCrystalPositions[0] - Main.screenPosition,
                seed: MathF.Floor(time * 16f) + 101f,
                thicknessPx: 3.2f,
                maxDisplacementPx: 36f,
                opacity: 0.78f,
                darkShadowColor: new Color(16, 2, 6),
                primaryGlowColor: new Color(235, 24, 58),
                coreColor: new Color(255, 225, 232),
                spawnBranches: true
            );
        }
        if (sideCrystalValid[1] && sideCrystalValid[3])
        {
            EffectDrawing.DrawUltraHDLightning(
                sb,
                sideCrystalPositions[3] - Main.screenPosition,
                sideCrystalPositions[1] - Main.screenPosition,
                seed: MathF.Floor(time * 16f) + 202f,
                thicknessPx: 3.2f,
                maxDisplacementPx: 36f,
                opacity: 0.78f,
                darkShadowColor: new Color(16, 2, 6),
                primaryGlowColor: new Color(235, 24, 58),
                coreColor: new Color(255, 225, 232),
                spawnBranches: true
            );
        }

        DrawCrimsonCrystalCluster(sb, apexCrystalWorld, scale: 6.20f, time * 1.1f, shardCount: 12);

        for (int b = 0; b < 8; b++)
        {
            float baseAngle = -MathHelper.Pi + (b / 7f) * MathHelper.Pi + MathF.Sin(time * 2.8f + b * 1.4f) * 0.22f;
            float boltLength = 340f + 160f * MathF.Sin(time * 3.7f + b * 2.1f);
            Vector2 skyTarget = apexCrystalWorld + baseAngle.ToRotationVector2() * boltLength;

            EffectDrawing.DrawUltraHDLightning(
                sb,
                apexCrystalWorld - Main.screenPosition,
                skyTarget - Main.screenPosition,
                seed: MathF.Floor(time * 20f) + b * 37f,
                thicknessPx: 4.6f,
                maxDisplacementPx: 42f,
                opacity: 0.92f,
                darkShadowColor: new Color(14, 2, 6),
                primaryGlowColor: new Color(245, 24, 58),
                coreColor: new Color(255, 235, 240),
                spawnBranches: true
            );
        }

        for (int i = 0; i < count; i++)
        {
            if (!sideCrystalValid[i])
                continue;

            EffectDrawing.DrawUltraHDLightning(
                sb,
                apexCrystalWorld - Main.screenPosition,
                sideCrystalPositions[i] - Main.screenPosition,
                seed: MathF.Floor(time * 17f) + i * 53f,
                thicknessPx: 3.8f,
                maxDisplacementPx: 38f,
                opacity: 0.86f,
                darkShadowColor: new Color(16, 2, 6),
                primaryGlowColor: new Color(235, 22, 54),
                coreColor: new Color(255, 225, 230),
                spawnBranches: true
            );
        }

        for (int horn = -1; horn <= 1; horn += 2)
        {
            Vector2 hornTip = summitWorld + new Vector2(horn * 96f, -32f);
            EffectDrawing.DrawUltraHDLightning(
                sb,
                apexCrystalWorld - Main.screenPosition,
                hornTip - Main.screenPosition,
                seed: MathF.Floor(time * 22f) + horn * 77f,
                thicknessPx: 4.0f,
                maxDisplacementPx: 26f,
                opacity: 0.95f,
                darkShadowColor: new Color(16, 2, 6),
                primaryGlowColor: new Color(245, 28, 64),
                coreColor: Color.White,
                spawnBranches: true
            );
        }

        DrawCentralEntrancePortal(sb, entranceWorld, time);
    }

    private static void DrawSummitStormVortex(SpriteBatch sb, Vector2 vortexWorld, float time)
    {
        Vector2 screenPos = vortexWorld - Main.screenPosition;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;

        sb.Draw(
            bloom,
            screenPos,
            null,
            new Color(12, 2, 8, 225),
            time * 0.35f,
            bloom.Size() * 0.5f,
            new Vector2(920f / bloom.Width, 320f / bloom.Height),
            SpriteEffects.None,
            0f
        );

        sb.Draw(
            bloom,
            screenPos,
            null,
            EffectDrawing.Emission(new Color(220, 18, 48), 0.65f),
            -time * 0.5f,
            bloom.Size() * 0.5f,
            new Vector2(560f / bloom.Width, 185f / bloom.Height),
            SpriteEffects.None,
            0f
        );

        EffectDrawing.DrawDemonicHexSeal(
            sb,
            screenPos + new Vector2(0f, 65f),
            radiusPx: 145f,
            rotation: time * 0.35f,
            intensity: 0.55f,
            primaryColor: new Color(235, 24, 56),
            accentColor: new Color(255, 195, 75),
            blackOuterRing: false,
            includePentagram: true,
            transformMatrix: Main.GameViewMatrix.TransformationMatrix
        );
    }

    private static void DrawCatenaryChain(SpriteBatch sb, Vector2 startWorld, Vector2 endWorld, float sagPx, float time, int index)
    {
        Texture2D beam = EffectDrawing.SoftBeamRibbon;
        const int links = 28;
        Vector2 prev = startWorld;

        for (int s = 1; s <= links; s++)
        {
            float t = s / (float)links;
            float parabola = 4f * t * (1f - t);
            float windSway = MathF.Sin(time * 2.1f + t * 4f + index) * 8f * parabola;

            Vector2 cur = Vector2.Lerp(startWorld, endWorld, t) + new Vector2(windSway, sagPx * parabola);
            Vector2 delta = cur - prev;
            float len = delta.Length();
            if (len > 0.5f)
            {
                float rot = delta.ToRotation();
                Vector2 midScreen = (prev + cur) * 0.5f - Main.screenPosition;

                sb.Draw(
                    beam,
                    midScreen,
                    null,
                    new Color(20, 14, 22, 245),
                    rot,
                    beam.Size() * 0.5f,
                    new Vector2((len + 5f) / beam.Width, 13.5f / beam.Height),
                    SpriteEffects.None,
                    0f
                );

                sb.Draw(
                    beam,
                    midScreen,
                    null,
                    EffectDrawing.Emission(new Color(185, 22, 46), 0.48f),
                    rot,
                    beam.Size() * 0.5f,
                    new Vector2((len + 2f) / beam.Width, 4.5f / beam.Height),
                    SpriteEffects.None,
                    0f
                );
            }

            prev = cur;
        }
    }

    public static void DrawCrimsonCrystalCluster(
        SpriteBatch sb,
        Vector2 centerWorld,
        float scale,
        float phase,
        int shardCount)
    {
        Vector2 screenPos = centerWorld - Main.screenPosition;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D beam = EffectDrawing.SoftBeamRibbon;

        float pulse = 0.86f + 0.14f * MathF.Sin(phase * 3.0f);

        sb.Draw(
            bloom,
            screenPos,
            null,
            EffectDrawing.Emission(new Color(235, 22, 54), 0.58f * pulse),
            0f,
            bloom.Size() * 0.5f,
            (135f * scale) / bloom.Width,
            SpriteEffects.None,
            0f
        );

        float h = 68f * scale;
        float w = 34f * scale;
        sb.Draw(beam, screenPos, null, new Color(16, 4, 10, 250), MathHelper.PiOver2, beam.Size() * 0.5f, new Vector2(h / beam.Width, w / beam.Height), SpriteEffects.None, 0f);
        sb.Draw(beam, screenPos, null, new Color(195, 16, 46, 245), MathHelper.PiOver2, beam.Size() * 0.5f, new Vector2((h * 0.84f) / beam.Width, (w * 0.74f) / beam.Height), SpriteEffects.None, 0f);
        sb.Draw(beam, screenPos + new Vector2(-3f * scale, -5f * scale), null, EffectDrawing.Emission(new Color(255, 75, 110), 0.92f * pulse), MathHelper.PiOver2, beam.Size() * 0.5f, new Vector2((h * 0.58f) / beam.Width, (w * 0.38f) / beam.Height), SpriteEffects.None, 0f);
        sb.Draw(beam, screenPos, null, EffectDrawing.Emission(new Color(255, 230, 235), 0.98f * pulse), MathHelper.PiOver2, beam.Size() * 0.5f, new Vector2((h * 0.30f) / beam.Width, (w * 0.17f) / beam.Height), SpriteEffects.None, 0f);

        for (int k = 0; k < shardCount; k++)
        {
            float ang = phase * 0.85f + k * (MathHelper.TwoPi / shardCount);
            float orbitRadiusX = (34f + (k % 3) * 10f) * scale;
            float orbitRadiusY = (26f + (k % 2) * 8f) * scale;
            Vector2 shardOffset = new(MathF.Cos(ang) * orbitRadiusX, MathF.Sin(ang * 1.25f) * orbitRadiusY);
            Vector2 shardPos = screenPos + shardOffset;
            float shardScale = (0.24f + 0.07f * (k % 3)) * scale;

            sb.Draw(beam, shardPos, null, new Color(22, 4, 12, 240), MathHelper.PiOver2 + 0.18f * (k - shardCount * 0.5f), beam.Size() * 0.5f, new Vector2((44f * shardScale) / beam.Width, (22f * shardScale) / beam.Height), SpriteEffects.None, 0f);
            sb.Draw(beam, shardPos, null, EffectDrawing.Emission(new Color(245, 32, 68), 0.88f), MathHelper.PiOver2 + 0.18f * (k - shardCount * 0.5f), beam.Size() * 0.5f, new Vector2((30f * shardScale) / beam.Width, (12f * shardScale) / beam.Height), SpriteEffects.None, 0f);
        }
    }

    private static void DrawCentralEntrancePortal(SpriteBatch sb, Vector2 portalCenter, float time)
    {
        EffectDrawing.DrawGodRayPillar(
            worldBasePos: portalCenter + new Vector2(0f, 36f),
            heightPx: 210f,
            baseWidthPx: 74f,
            spreadAngle: 0.24f,
            darkColor: new Color(14, 2, 6),
            primaryColor: new Color(235, 22, 54),
            coreColor: new Color(255, 210, 220),
            intensity: 0.90f
        );

        EffectDrawing.DrawDimensionalTear(
            worldCenter: portalCenter,
            rotation: MathHelper.PiOver2,
            lengthPx: 112f,
            widthPx: 52f,
            openProgress: 0.94f + 0.06f * MathF.Sin(time * 3f),
            seed: 7.4f,
            abyssColor: new Color(6, 1, 10),
            nebulaColor: new Color(175, 16, 46),
            rimColor: new Color(255, 55, 85),
            intensity: 1.22f
        );

        EffectDrawing.DrawDemonicHexSeal(
            sb,
            portalCenter - Main.screenPosition,
            radiusPx: 54f,
            rotation: time * 0.45f,
            intensity: 0.84f,
            primaryColor: new Color(235, 28, 58),
            accentColor: new Color(255, 200, 80),
            blackOuterRing: false,
            includePentagram: true,
            transformMatrix: Main.GameViewMatrix.TransformationMatrix
        );

        if (Vector2.DistanceSquared(portalCenter, Main.LocalPlayer.Center) <= 84f * 84f)
        {
            ChatManager.DrawColorCodedStringWithShadow(
                sb,
                FontAssets.MouseText.Value,
                "ENTER CRIMSON SPIRE [UP / RMB]",
                portalCenter - Main.screenPosition + new Vector2(-108f, -82f),
                new Color(255, 225, 195),
                0f,
                Vector2.Zero,
                new Vector2(0.84f)
            );
        }
    }
}
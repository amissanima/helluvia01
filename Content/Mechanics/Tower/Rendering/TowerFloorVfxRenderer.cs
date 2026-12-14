#nullable enable
using System;
using helluvia01.Content.Graphics;
using helluvia01.Content.Mechanics.Tower.Archetypes;
using helluvia01.Content.Mechanics.Tower.Profiles;
using helluvia01.Content.Mechanics.Tower.Runtime;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.UI.Chat;

namespace helluvia01.Content.Mechanics.Tower.Rendering;

/// Рендерит шейдерные пресеты оформления этажа (кристаллы с молниями, пентаграммы с искажением,
/// объёмные лучи из витражей, разломы Бездны) и парадные порталы в комнате-хабе.
public static class TowerFloorVfxRenderer
{
    public static void DrawFloorVfx(SpriteBatch sb, TowerFloorLayoutData layout, TowerFloorProfile floorProfile)
    {
        if (string.IsNullOrEmpty(layout.ActiveVfxPresetId) ||
            !TowerVfxRegistry.TryGet(layout.ActiveVfxPresetId, out var vfx) ||
            vfx == null)
        {
            return;
        }

        float time = Main.GlobalTimeWrappedHourly;
        Vector2 playerCenter = Main.LocalPlayer.Center;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D beam = EffectDrawing.SoftBeamRibbon;

        // 1. Объёмные лучи (GodRays) и мягкое свечение из церковных витражных окон
        if (vfx.EnableWindowGodRays && layout.StainedGlassHighlights.Count > 0)
        {
            for (int i = 0; i < layout.StainedGlassHighlights.Count; i++)
            {
                Vector2 winWorld = layout.StainedGlassHighlights[i].ToWorldCoordinates();
                if (Vector2.DistanceSquared(winWorld, playerCenter) > 1650f * 1650f)
                    continue;

                float pulse = 0.85f + 0.15f * MathF.Sin(time * 2.1f + i * 1.3f);
                Vector2 screenPos = winWorld - Main.screenPosition;

                sb.Draw(
                    bloom,
                    screenPos,
                    null,
                    EffectDrawing.Emission(vfx.PrimaryColor, vfx.WindowRayIntensity * 0.55f * pulse),
                    0f,
                    bloom.Size() * 0.5f,
                    220f / bloom.Width,
                    SpriteEffects.None,
                    0f
                );

                // Пробивающийся из окна объёмный луч света
                EffectDrawing.DrawGodRayPillar(
                    worldBasePos: winWorld + new Vector2(0f, vfx.WindowRayLengthPx * 0.65f),
                    heightPx: vfx.WindowRayLengthPx,
                    baseWidthPx: 68f,
                    spreadAngle: 0.34f,
                    darkColor: new Color(12, 2, 6),
                    primaryColor: vfx.PrimaryColor,
                    coreColor: vfx.CoreColor,
                    intensity: vfx.WindowRayIntensity * pulse
                );
            }
        }

        // 2. Парящие багровые кристаллы на ярусах с разрядами HD-молний в ближайшие стены/тайлы
        if (vfx.EnableCrystalConduits && layout.VfxCrystalAnchors.Count > 0)
        {
            int count = Math.Min(vfx.MaxCrystalClusters, layout.VfxCrystalAnchors.Count);
            for (int i = 0; i < count; i++)
            {
                Vector2 baseWorld = layout.VfxCrystalAnchors[i].ToWorldCoordinates();
                if (Vector2.DistanceSquared(baseWorld, playerCenter) > 1900f * 1900f)
                    continue;

                Vector2 crystalWorld = baseWorld + new Vector2(
                    MathF.Cos(time * 1.4f + i * 2.1f) * 8f,
                    MathF.Sin(time * 2.2f + i * 1.7f) * 14f
                );

                TowerMonumentRenderer.DrawCrimsonCrystalCluster(
                    sb,
                    crystalWorld,
                    scale: vfx.CrystalScale,
                    phase: time + i * 1.4f,
                    shardCount: 5
                );

                // Бьём HD-молниями в ближайшие стены по бокам от кристалла
                for (int side = -1; side <= 1; side += 2)
                {
                    float boltWave = MathF.Sin(time * 3.1f + i * 2.7f + side);
                    if (boltWave < -0.15f)
                        continue;

                    Vector2 wallTarget = FindNearestSolidWallPoint(crystalWorld, side, maxTiles: 26);
                    EffectDrawing.DrawUltraHDLightning(
                        sb,
                        crystalWorld - Main.screenPosition,
                        wallTarget - Main.screenPosition,
                        seed: MathF.Floor(time * 18f) + i * 31f + side * 7f,
                        thicknessPx: 2.3f,
                        maxDisplacementPx: 22f,
                        opacity: vfx.CrystalLightningOpacity * (0.65f + 0.35f * boltWave),
                        darkShadowColor: new Color(16, 2, 6),
                        primaryGlowColor: vfx.PrimaryColor,
                        coreColor: vfx.CoreColor,
                        spawnBranches: true
                    );
                }
            }
        }

        // 3. Оккультные пентаграммы с радиальными лучами и локальным искажением пространства
        if (vfx.EnablePentagramSanctuaries && layout.VfxPentagramAnchors.Count > 0)
        {
            int count = Math.Min(vfx.MaxPentagrams, layout.VfxPentagramAnchors.Count);
            for (int i = 0; i < count; i++)
            {
                Vector2 sealWorld = layout.VfxPentagramAnchors[i].ToWorldCoordinates();
                float distSq = Vector2.DistanceSquared(sealWorld, playerCenter);
                if (distSq > 1850f * 1850f)
                    continue;

                Vector2 screenPos = sealWorld - Main.screenPosition;
                float pulse = 0.84f + 0.16f * MathF.Sin(time * 2.8f + i * 1.9f);

                // Радиальные лучи (Radial Rays) из центра пентаграммы
                const int rayCount = 8;
                for (int r = 0; r < rayCount; r++)
                {
                    float rayAngle = time * 0.45f + r * (MathHelper.TwoPi / rayCount);
                    float rayLen = vfx.PentagramRadiusPx * (2.2f + 0.45f * MathF.Sin(time * 3.5f + r + i));
                    sb.Draw(
                        beam,
                        screenPos,
                        null,
                        EffectDrawing.Emission(vfx.PrimaryColor, vfx.PentagramRayIntensity * 0.48f * pulse),
                        rayAngle,
                        new Vector2(0f, beam.Height * 0.5f),
                        new Vector2(rayLen / beam.Width, 14f / beam.Height),
                        SpriteEffects.None,
                        0f
                    );
                }

                EffectDrawing.DrawDemonicHexSeal(
                    sb,
                    screenPos,
                    radiusPx: vfx.PentagramRadiusPx,
                    rotation: time * (i % 2 == 0 ? 0.55f : -0.55f),
                    intensity: vfx.PentagramRayIntensity * pulse,
                    primaryColor: vfx.PrimaryColor,
                    accentColor: vfx.AccentColor,
                    blackOuterRing: false,
                    includePentagram: true,
                    transformMatrix: Main.GameViewMatrix.TransformationMatrix
                );

                // Небольшое пространственное искажение при приближении к пентаграмме
                if (vfx.PentagramDistortionStrength > 0.01f && distSq < 540f * 540f)
                {
                    float prox = 1f - MathF.Sqrt(distSq) / 540f;
                    var warp = new ScreenDistortionProfile(
                        EdgeDepth: vfx.PentagramDistortionStrength * prox,
                        BlindspotIntensity: vfx.PentagramDistortionStrength * 0.45f * prox
                    );
                    warp.SubmitTo(sealWorld);
                }
            }
        }

        // 4. Пространственные зеркала-разломы Бездны (glow + radialRays + warp)
        if (vfx.EnableAbyssalRiftMirrors && layout.VfxRiftAnchors.Count > 0)
        {
            int count = Math.Min(vfx.MaxRiftMirrors, layout.VfxRiftAnchors.Count);
            for (int i = 0; i < count; i++)
            {
                Vector2 riftWorld = layout.VfxRiftAnchors[i].ToWorldCoordinates();
                float distSq = Vector2.DistanceSquared(riftWorld, playerCenter);
                if (distSq > 2200f * 2200f)
                    continue;

                Vector2 screenPos = riftWorld - Main.screenPosition;
                float pulse = 0.85f + 0.15f * MathF.Sin(time * 2.8f + i * 1.7f);

                // Мягкий объёмный glow вокруг разлома
                sb.Draw(
                    bloom,
                    screenPos,
                    null,
                    EffectDrawing.Emission(vfx.PrimaryColor, 0.52f * pulse),
                    0f,
                    bloom.Size() * 0.5f,
                    210f / bloom.Width,
                    SpriteEffects.None,
                    0f
                );

                // Радиальные лучи (radialRays) из центра разлома
                const int riftRays = 8;
                for (int r = 0; r < riftRays; r++)
                {
                    float rayAngle = -time * 0.55f + r * (MathHelper.TwoPi / riftRays);
                    float rayLen = 85f + 28f * MathF.Sin(time * 3.2f + r + i);
                    sb.Draw(
                        beam,
                        screenPos,
                        null,
                        EffectDrawing.Emission(vfx.AccentColor, 0.45f * pulse),
                        rayAngle,
                        new Vector2(0f, beam.Height * 0.5f),
                        new Vector2(rayLen / beam.Width, 12f / beam.Height),
                        SpriteEffects.None,
                        0f
                    );
                }

                EffectDrawing.DrawDimensionalTear(
                    worldCenter: riftWorld,
                    rotation: MathHelper.PiOver2 + MathF.Sin(time + i) * 0.08f,
                    lengthPx: 92f,
                    widthPx: 40f,
                    openProgress: 0.92f + 0.08f * MathF.Sin(time * 2.6f + i * 1.5f),
                    seed: 3.7f + i * 2.1f,
                    abyssColor: new Color(6, 1, 10),
                    nebulaColor: vfx.PrimaryColor,
                    rimColor: vfx.AccentColor,
                    intensity: 1.15f
                );

                // Лёгкий warp-эффект при приближении к разлому
                if (distSq < 460f * 460f)
                {
                    float prox = 1f - MathF.Sqrt(distSq) / 460f;
                    var riftWarp = new ScreenDistortionProfile(
                        EdgeDepth: 0.22f * prox,
                        BlindspotIntensity: 0.14f * prox
                    );
                    riftWarp.SubmitTo(riftWorld);
                }
            }
        }

        // 5. Столпы багрового пламени вдоль центрального нефа
        if (vfx.EnableInfernalPillars)
        {
            Vector2 baseWorld = layout.EntryTile.ToWorldCoordinates();
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 pillarWorld = baseWorld + new Vector2(side * 160f, -12f);
                if (Vector2.DistanceSquared(pillarWorld, playerCenter) > 1600f * 1600f)
                    continue;

                EffectDrawing.DrawGodRayPillar(
                    worldBasePos: pillarWorld,
                    heightPx: 230f,
                    baseWidthPx: 48f,
                    spreadAngle: 0.18f,
                    darkColor: new Color(14, 2, 6),
                    primaryColor: vfx.PrimaryColor,
                    coreColor: vfx.CoreColor,
                    intensity: 0.72f
                );
            }
        }
    }

    /// Отрисовывает парадные многослойные шейдерные порталы в комнате-хабе (Выход и Подъём на следующий этаж).
    public static void DrawHubPortals(SpriteBatch sb, TowerFloorLayoutData layout)
    {
        float time = Main.GlobalTimeWrappedHourly;
        Vector2 playerCenter = Main.LocalPlayer.Center;

        // 1. Левый портал хаба: Эвакуация из башни (Багрово-пустотный разлом)
        if (layout.HubEvacuatePortalTile != Point.Zero)
        {
            Vector2 exitCenter = layout.HubEvacuatePortalTile.ToWorldCoordinates() + new Vector2(8f, -28f);
            if (Vector2.DistanceSquared(exitCenter, playerCenter) < 1800f * 1800f)
            {
                DrawSingleHubPortal(
                    sb,
                    exitCenter,
                    time,
                    primaryColor: new Color(220, 28, 68),
                    accentColor: new Color(165, 95, 255),
                    coreColor: new Color(255, 215, 235),
                    promptText: "LEAVE CRIMSON SPIRE [UP / RMB]",
                    isNearby: Vector2.DistanceSquared(exitCenter, playerCenter) <= 78f * 78f
                );
            }
        }

        // 2. Правый портал хаба: Подъём на следующий этаж (Золото-багровый портал вознесения)
        if (layout.HubAscendPortalTile != Point.Zero)
        {
            Vector2 ascendCenter = layout.HubAscendPortalTile.ToWorldCoordinates() + new Vector2(8f, -28f);
            if (Vector2.DistanceSquared(ascendCenter, playerCenter) < 1800f * 1800f)
            {
                int nextFloor = TowerRunSystem.CurrentFloorIndex + 1;
                string label = nextFloor > TowerFloorRegistry.FloorCount
                    ? "CLAIM SPIRE VICTORY [UP / RMB]"
                    : $"ASCEND TO FLOOR {nextFloor} [UP / RMB]";

                DrawSingleHubPortal(
                    sb,
                    ascendCenter,
                    time + 1.7f,
                    primaryColor: new Color(245, 36, 68),
                    accentColor: new Color(255, 210, 80),
                    coreColor: Color.White,
                    promptText: label,
                    isNearby: Vector2.DistanceSquared(ascendCenter, playerCenter) <= 78f * 78f
                );
            }
        }
    }

    private static void DrawSingleHubPortal(
        SpriteBatch sb,
        Vector2 portalCenter,
        float time,
        Color primaryColor,
        Color accentColor,
        Color coreColor,
        string promptText,
        bool isNearby)
    {
        Vector2 screenPos = portalCenter - Main.screenPosition;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D beam = EffectDrawing.SoftBeamRibbon;

        float pulse = 0.88f + 0.12f * MathF.Sin(time * 3.2f);

        // Широкий фоновый ореол
        sb.Draw(
            bloom,
            screenPos,
            null,
            EffectDrawing.Emission(primaryColor, 0.52f * pulse),
            0f,
            bloom.Size() * 0.5f,
            230f / bloom.Width,
            SpriteEffects.None,
            0f
        );

        // Восходящий столб света от постамента
        EffectDrawing.DrawGodRayPillar(
            worldBasePos: portalCenter + new Vector2(0f, 36f),
            heightPx: 210f,
            baseWidthPx: 76f,
            spreadAngle: 0.25f,
            darkColor: new Color(12, 2, 6),
            primaryColor: primaryColor,
            coreColor: coreColor,
            intensity: 0.85f * pulse
        );

        // Вращающиеся радиальные лучи вокруг разлома
        for (int r = 0; r < 6; r++)
        {
            float ang = time * 0.65f + r * (MathHelper.TwoPi / 6f);
            sb.Draw(
                beam,
                screenPos,
                null,
                EffectDrawing.Emission(accentColor, 0.42f * pulse),
                ang,
                new Vector2(0f, beam.Height * 0.5f),
                new Vector2(96f / beam.Width, 12f / beam.Height),
                SpriteEffects.None,
                0f
            );
        }

        // Двойная встречно-вращающаяся гексаграмма
        EffectDrawing.DrawDemonicHexSeal(
            sb,
            screenPos,
            radiusPx: 58f,
            rotation: time * 0.55f,
            intensity: 0.88f,
            primaryColor: primaryColor,
            accentColor: accentColor,
            blackOuterRing: false,
            includePentagram: true,
            transformMatrix: Main.GameViewMatrix.TransformationMatrix
        );

        EffectDrawing.DrawDemonicHexSeal(
            sb,
            screenPos,
            radiusPx: 42f,
            rotation: -time * 0.85f,
            intensity: 0.72f,
            primaryColor: accentColor,
            accentColor: coreColor,
            blackOuterRing: false,
            includePentagram: false,
            transformMatrix: Main.GameViewMatrix.TransformationMatrix
        );

        // Разлом в центре
        EffectDrawing.DrawDimensionalTear(
            worldCenter: portalCenter,
            rotation: MathHelper.PiOver2,
            lengthPx: 108f,
            widthPx: 48f,
            openProgress: 0.94f + 0.06f * MathF.Sin(time * 3.5f),
            seed: 9.2f,
            abyssColor: new Color(6, 1, 10),
            nebulaColor: primaryColor,
            rimColor: accentColor,
            intensity: 1.25f
        );

        // Орбитальные рунические осколки
        for (int s = 0; s < 4; s++)
        {
            float orbitAng = time * 1.4f + s * MathHelper.PiOver2;
            Vector2 shardScreen = screenPos + new Vector2(MathF.Cos(orbitAng) * 52f, MathF.Sin(orbitAng) * 34f);
            sb.Draw(
                beam,
                shardScreen,
                null,
                EffectDrawing.Emission(accentColor, 0.92f),
                orbitAng + MathHelper.PiOver2,
                beam.Size() * 0.5f,
                new Vector2(18f / beam.Width, 7f / beam.Height),
                SpriteEffects.None,
                0f
            );
        }

        if (isNearby)
        {
            Vector2 textSize = FontAssets.MouseText.Value.MeasureString(promptText) * 0.84f;
            ChatManager.DrawColorCodedStringWithShadow(
                sb,
                FontAssets.MouseText.Value,
                promptText,
                screenPos + new Vector2(-textSize.X * 0.5f, -86f),
                new Color(255, 232, 200),
                0f,
                Vector2.Zero,
                new Vector2(0.84f)
            );
        }
    }

    private static Vector2 FindNearestSolidWallPoint(Vector2 originWorld, int dirX, int maxTiles)
    {
        Point start = originWorld.ToTileCoordinates();
        for (int step = 3; step <= maxTiles; step++)
        {
            int tx = start.X + dirX * step;
            if (!WorldGen.InWorld(tx, start.Y, 4))
                break;

            Tile t = Main.tile[tx, start.Y];
            if (t.HasUnactuatedTile && Main.tileSolid[t.TileType])
                return new Vector2(tx * 16f + 8f, start.Y * 16f + 8f);
        }

        return originWorld + new Vector2(dirX * maxTiles * 12f, 0f);
    }
}
#nullable enable
using System;
using helluvia01.Content.Mechanics.Tower.Archetypes;
using helluvia01.Content.Mechanics.Tower.Profiles;
using helluvia01.Content.Mechanics.Tower.Runtime;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Tower.Rendering;

internal static class TowerFloorOverlayRenderer
{
    internal static void Draw(SpriteBatch sb, TowerFloorLayoutData layout, TowerFloorProfile profile)
    {
        TowerInteriorProfile interior = TowerInteriorRegistry.GetOrDefault(profile.InteriorProfileId);
        DrawFloorChainsAndAtmosphere(sb, layout, interior, Main.GameViewMatrix.TransformationMatrix);

        Vector2 gateWorld = layout.ExitGateTile.ToWorldCoordinates();
        if (Vector2.DistanceSquared(gateWorld, Main.LocalPlayer.Center) <= 2200f * 2200f)
        {
            float time = Main.GlobalTimeWrappedHourly;
            bool cleared = TowerRunSystem.IsFloorCleared;

            EffectDrawing.DrawDemonicHexSeal(
                sb,
                gateWorld - Main.screenPosition,
                radiusPx: cleared ? 54f : 44f,
                rotation: time * (cleared ? 1.1f : 0.55f),
                intensity: cleared ? 0.92f : 0.72f,
                primaryColor: cleared ? new Color(115, 235, 255) : new Color(235, 28, 58),
                accentColor: new Color(255, 200, 80),
                blackOuterRing: false,
                includePentagram: true,
                transformMatrix: Main.GameViewMatrix.TransformationMatrix
            );
        }
    }

    internal static void DrawFloorChainsAndAtmosphere(
        SpriteBatch sb,
        TowerFloorLayoutData layout,
        TowerInteriorProfile interior,
        Matrix transformMatrix)
    {
        if (Main.dedServ)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Vector2 playerCenter = Main.LocalPlayer.Center;

        // 1. Короткие подвесы между креплениями в каменном своде
        if (layout.VfxChainAnchors.Count > 0)
        {
            Texture2D linkTex = ModContent.Request<Texture2D>(EffectDrawing.ChainLinkSpritePath).Value;
            for (int i = 0; i < layout.VfxChainAnchors.Count; i++)
            {
                var (startTile, endTile, sagPx) = layout.VfxChainAnchors[i];
                Vector2 startWorld = GetAnchoredStoneFaceWorld(startTile);
                Vector2 endWorld = GetAnchoredStoneFaceWorld(endTile);

                Vector2 ab = endWorld - startWorld;
                float lenSq = ab.LengthSquared();
                float proj = lenSq > 0.001f
                    ? Math.Clamp(Vector2.Dot(playerCenter - startWorld, ab) / lenSq, 0f, 1f)
                    : 0f;
                Vector2 closestWorld = startWorld + ab * proj;

                if (Vector2.DistanceSquared(closestWorld, playerCenter) > 1600f * 1600f)
                    continue;

                EffectDrawing.DrawChainTether(
                    sb,
                    linkTex,
                    startWorld - Main.screenPosition,
                    endWorld - Main.screenPosition,
                    time + i * 0.7f,
                    sagPx: sagPx,
                    scale: 0.22f,
                    overlapRatio: 0.28f,
                    tintColor: new Color(175, 155, 165),
                    crimsonGlowColor: new Color(225, 24, 54),
                    opacity: 0.94f,
                    maxLinks: 650,
                    sway: true
                );
            }
        }
        // 1.5. Редкие оккультные глифы в неигровых каменных массивах по краям этажа
        if (layout.SolidMarginGlyphs.Count > 0)
        {
            EffectDrawing.DrawOccultGlyphField(
                sb,
                layout.SolidMarginGlyphs,
                playerCenter,
                primaryColor: new Color(225, 24, 54),
                secondaryColor: new Color(125, 10, 32),
                intensity: 0.62f
            );
        }

        // 2. Объёмное рассеивание алого света из витражей (по объёму всей оконной ниши и вниз в зал)
        if (interior.GodRayShaftIntensity > 0.01f && layout.WindowGlowPoints.Count > 0)
        {
            Texture2D bloom = EffectDrawing.SoftBloomCircle;
            Vector2 bloomOrigin = bloom.Size() * 0.5f;
            float baseIntensity = Math.Clamp(interior.GodRayShaftIntensity * 0.72f, 0.14f, 0.22f);

            for (int i = 0; i < layout.WindowGlowPoints.Count; i++)
            {
                Vector2 winWorld = layout.WindowGlowPoints[i].ToWorldCoordinates(8f, 8f);
                Vector2 winScreen = winWorld - Main.screenPosition;

                if (winScreen.X < -320f || winScreen.X > Main.screenWidth + 320f ||
                    winScreen.Y < -340f || winScreen.Y > Main.screenHeight + 340f)
                    continue;

                float pulse = 0.92f + 0.08f * MathF.Sin(time * 1.6f + i * 1.25f);
                float alpha = baseIntensity * pulse;

                // Слой 1: полупрозрачный широкий багровый ореол вокруг арки и откосов
                sb.Draw(
                    bloom,
                    winScreen + new Vector2(-8f, 14f),
                    null,
                    EffectDrawing.Emission(new Color(165, 14, 36), alpha * 0.28f),
                    -0.18f,
                    bloomOrigin,
                    new Vector2(310f / bloom.Width, 410f / bloom.Height),
                    SpriteEffects.None,
                    0f
                );

                // Слой 2: лёгкая подсветка внутри самого витража
                sb.Draw(
                    bloom,
                    winScreen + new Vector2(-2f, -4f),
                    null,
                    EffectDrawing.Emission(new Color(220, 28, 54), alpha * 0.24f),
                    0f,
                    bloomOrigin,
                    new Vector2(185f / bloom.Width, 245f / bloom.Height),
                    SpriteEffects.None,
                    0f
                );

                // Слой 3: полупрозрачный объёмный поток света (VolumetricRays.fxb)
                EffectDrawing.DrawGodRayPillar(
                    worldBasePos: winWorld + new Vector2(-6f, -54f),
                    heightPx: 295f,
                    baseWidthPx: 128f,
                    directionAngle: MathHelper.PiOver2 - 0.32f,
                    spreadAngle: 0.78f,
                    rayDensity: 2.6f,
                    darkColor: new Color(10, 1, 3),
                    primaryColor: new Color(175, 16, 38),
                    coreColor: new Color(215, 38, 60),
                    intensity: alpha * 0.34f,
                    transformMatrix: transformMatrix
                );
            }
        }

        // 3. Летающие по всему этажу багровые needle-частицы
        Texture2D needleRibbon = EffectDrawing.SoftBeamRibbon;
        Vector2 camCenter = Main.screenPosition + new Vector2(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);
        for (int p = 0; p < 54; p++)
        {
            float seedX = (p * 197.3f) % 1900f - 950f;
            float seedY = (p * 311.7f) % 1300f - 650f;
            float driftY = ((time * (20f + (p % 5) * 6f) + p * 43f) % 1300f) - 650f;
            float swayX = MathF.Sin(time * (1.35f + (p % 4) * 0.35f) + p) * 32f;

            Vector2 worldPos = new Vector2(camCenter.X + seedX + swayX, camCenter.Y + seedY - driftY);
            Vector2 screenPos = worldPos - Main.screenPosition;
            float needleAlpha = 0.26f + 0.24f * MathF.Sin(time * 3.6f + p * 1.7f);
            float tilt = -0.24f + 0.16f * MathF.Sin(time * 1.8f + p);

            sb.Draw(
                needleRibbon,
                screenPos,
                null,
                EffectDrawing.Emission(new Color(245, 34, 68), needleAlpha),
                tilt,
                needleRibbon.Size() * 0.5f,
                new Vector2(2.2f / needleRibbon.Width, (14f + (p % 3) * 5f) / needleRibbon.Height),
                SpriteEffects.None,
                0f
            );
        }
    }

    private static bool IsSolidTerrainAt(int x, int y)
    {
        if (!WorldGen.InWorld(x, y, 5))
            return true;

        Tile t = Main.tile[x, y];
        return t.HasTile && Main.tileSolid[t.TileType] && !Main.tileSolidTop[t.TileType];
    }

    private static Vector2 GetAnchoredStoneFaceWorld(Point solidTile)
    {
        int x = solidTile.X;
        int y = solidTile.Y;
        float offX = 8f;
        float offY = 8f;

        if (!IsSolidTerrainAt(x, y + 1))
            offY = 13f; // Потолок: 3 px внутри нижней грани камня
        else if (!IsSolidTerrainAt(x, y - 1))
            offY = 3f;  // Пол: 3 px внутри верхней грани камня

        if (!IsSolidTerrainAt(x + 1, y))
            offX = 13f; // Левая стена: 3 px внутри правой грани камня
        else if (!IsSolidTerrainAt(x - 1, y))
            offX = 3f;  // Правая стена: 3 px внутри левой грани камня

        return new Vector2(x * 16f + offX, y * 16f + offY);
    }
}

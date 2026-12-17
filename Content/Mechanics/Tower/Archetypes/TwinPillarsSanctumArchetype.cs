#nullable enable
using System;
using helluvia01.Content.Mechanics.Tower.Profiles;
using helluvia01.Content.Mechanics.Tower.Runtime;
using helluvia01.Content.Particles;
using helluvia01.Content.Tiles.Tower;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.Utilities;

namespace helluvia01.Content.Mechanics.Tower.Archetypes;

/// Архетип 2: Двухколонный соборный зал (центральный неф + 2 боковые галереи, мосты, обелиски и интерьер).
public sealed class TwinPillarsSanctumArchetype : TowerFloorArchetype
{
    public override void CarveFloorGeometry(TowerFloorLayoutData layout, TowerFloorProfile profile, UnifiedRandom rng)
    {
        Rectangle b = layout.TileBounds;
        int solidTile = ModContent.TileType<TowerMonolithTile>();
        int wallType = ModContent.WallType<TowerMonolithWall>();
        int chestTile = ModContent.TileType<TowerRelicChestTile>();
        int sanctumTile = ModContent.TileType<TowerSanctumAltarTile>();
        int gateTile = ModContent.TileType<TowerGateSealTile>();

        const int outerWallThickness = 12;
        int innerLeft = b.Left + outerWallThickness;
        int innerRight = b.Right - outerWallThickness;
        int centerX = (innerLeft + innerRight) / 2;

        int walkableFloorY = b.Bottom - FloorBottomOffset;
        layout.WalkableFloorY = walkableFloorY;
        layout.MinSpawnTileY = b.Top + 14;
        layout.MaxSpawnTileY = walkableFloorY - MinSpawnClearanceAboveFloor;

        int hallHalfWidth = Math.Min(72, (innerRight - innerLeft) / 2 - 8);
        int hallLeft = centerX - hallHalfWidth;
        int hallRight = centerX + hallHalfWidth;

        for (int y = walkableFloorY; y >= b.Top + 2; y--)
        {
            for (int x = hallLeft; x <= hallRight; x++)
            {
                ClearTileKeepWall(x, y, wallType);
            }
        }

        int pillarOffset = 28;
        int pillarWidth = 5;
        int floorHeight = walkableFloorY - (b.Top + 2);

        for (int y = walkableFloorY - 12; y >= b.Top + 18; y--)
        {
            int relY = walkableFloorY - y;
            bool isArchway = (relY % 36) < 12;
            if (isArchway)
                continue;

            for (int dx = 0; dx < pillarWidth; dx++)
            {
                PlaceSolidMonolith(centerX - pillarOffset - dx, y, solidTile, wallType);
                PlaceSolidMonolith(centerX + pillarOffset + dx, y, solidTile, wallType);
            }
        }

        for (int y = walkableFloorY - MinSpawnClearanceAboveFloor; y >= b.Top + 14; y -= 11)
        {
            for (int x = centerX - pillarOffset + 2; x <= centerX + pillarOffset - 2; x++)
            {
                if (Math.Abs(x - centerX) <= 4)
                    continue;

                WorldGen.PlaceTile(x, y, TileID.Platforms, mute: true, forced: true, style: 13);
            }

            for (int x = hallLeft + 3; x <= centerX - pillarOffset - pillarWidth - 2; x++)
            {
                if (Math.Abs(x - (hallLeft + 14)) <= 2)
                    continue;

                WorldGen.PlaceTile(x, y, TileID.Platforms, mute: true, forced: true, style: 13);
            }
            for (int x = centerX + pillarOffset + pillarWidth + 2; x <= hallRight - 3; x++)
            {
                if (Math.Abs(x - (hallRight - 14)) <= 2)
                    continue;

                WorldGen.PlaceTile(x, y, TileID.Platforms, mute: true, forced: true, style: 13);
            }

            layout.SpawnAnchors.Add(new Point(centerX - 15, y - 1));
            layout.SpawnAnchors.Add(new Point(centerX + 15, y - 1));
            layout.SpawnAnchors.Add(new Point(hallLeft + 14, y - 1));
            layout.SpawnAnchors.Add(new Point(hallRight - 14, y - 1));
        }

        layout.HazardObelisks.Add(new Point(centerX, walkableFloorY - (int)(floorHeight * 0.30f)));
        layout.HazardObelisks.Add(new Point(centerX, walkableFloorY - (int)(floorHeight * 0.56f)));
        layout.HazardObelisks.Add(new Point(centerX, walkableFloorY - (int)(floorHeight * 0.80f)));

        bool leftPocket = rng.NextBool();
        if (rng.NextFloat() <= profile.ChestSpawnChance)
        {
            Point chestPos = CarveSidePocket(b, outerWallThickness, walkableFloorY - (int)(floorHeight * 0.45f), leftSide: leftPocket, wallType);
            WorldGen.PlaceTile(chestPos.X, chestPos.Y, chestTile, mute: true, forced: true);
            layout.ChestTiles.Add(chestPos);
        }

        if (profile.HasSanctumAltar)
        {
            Point altarPos = CarveSidePocket(b, outerWallThickness, walkableFloorY - (int)(floorHeight * 0.65f), leftSide: !leftPocket, wallType);
            WorldGen.PlaceTile(altarPos.X, altarPos.Y, sanctumTile, mute: true, forced: true);
            layout.SanctumAltarTile = altarPos;
        }

        layout.EntryTile = new Point(centerX, walkableFloorY);
        layout.ExitGateTile = new Point(centerX, b.Top + 2);

        for (int gx = centerX - 7; gx <= centerX + 7; gx++)
        {
            ClearTileKeepWall(gx, b.Top + 1, wallType);
            ClearTileKeepWall(gx, b.Top + 2, wallType);
            WorldGen.PlaceTile(gx, b.Top + 1, gateTile, mute: true, forced: true);
        }

        // Применяем выбранный пресет оформления интерьера этажа
        TowerInteriorProfile interior = TowerInteriorRegistry.GetOrDefault(profile.InteriorProfileId);
        TowerInteriorDecorator.DecorateFloor(layout, interior, rng, profile.OverrideVfxPresetId);
    }

    public override void UpdateFloor(TowerFloorLayoutData layout, TowerFloorProfile profile, int elapsedFloorTicks)
    {
        if (TowerRunSystem.IsFloorCleared || layout.HazardObelisks.Count < 2)
            return;

        int cycle = elapsedFloorTicks % 210;
        if (cycle != 180)
            return;

        for (int i = 0; i < layout.HazardObelisks.Count - 1; i++)
        {
            Vector2 a = layout.HazardObelisks[i].ToWorldCoordinates();
            Vector2 b = layout.HazardObelisks[i + 1].ToWorldCoordinates();

            for (int p = 0; p < Main.maxPlayers; p++)
            {
                Player plr = Main.player[p];
                if (!plr.active || plr.dead || plr.immune)
                    continue;

                float hitPoint = 0f;
                if (Collision.CheckAABBvLineCollision(plr.position, plr.Size, a, b, 18f, ref hitPoint))
                {
                    int dmg = Math.Max(20, (int)(plr.statLifeMax2 * profile.SpikeDamagePercent));
                    TowerHazardDamage.Apply(plr, dmg, $"{plr.name} was seared by a Spire Resonance Obelisk.");
                }
            }
        }
    }


    public override void DrawFloorOverlay(SpriteBatch sb, TowerFloorLayoutData layout, TowerFloorProfile profile)
    {
        base.DrawFloorOverlay(sb, layout, profile);

        float time = Main.GlobalTimeWrappedHourly;
        bool cleared = TowerRunSystem.IsFloorCleared;

        for (int i = 0; i < layout.HazardObelisks.Count; i++)
        {
            Vector2 obeliskWorld = layout.HazardObelisks[i].ToWorldCoordinates();
            if (Vector2.DistanceSquared(obeliskWorld, Main.LocalPlayer.Center) > 2000f * 2000f)
                continue;

            EffectDrawing.DrawDemonicHexSeal(
                sb,
                obeliskWorld - Main.screenPosition,
                radiusPx: 28f,
                rotation: -time * 0.9f + i,
                intensity: cleared ? 0.30f : 0.85f,
                primaryColor: cleared ? new Color(115, 235, 255) : new Color(245, 24, 58),
                accentColor: new Color(255, 205, 70),
                blackOuterRing: false,
                includePentagram: true,
                transformMatrix: Main.GameViewMatrix.TransformationMatrix
            );

            if (!cleared && i < layout.HazardObelisks.Count - 1)
            {
                Vector2 nextWorld = layout.HazardObelisks[i + 1].ToWorldCoordinates();
                EffectDrawing.DrawUltraHDLightning(
                    sb,
                    obeliskWorld - Main.screenPosition,
                    nextWorld - Main.screenPosition,
                    seed: MathF.Floor(time * 18f) + i * 11f,
                    thicknessPx: 2.2f,
                    maxDisplacementPx: 14f,
                    opacity: 0.55f,
                    darkShadowColor: new Color(16, 2, 6),
                    primaryGlowColor: new Color(235, 22, 54),
                    coreColor: new Color(255, 210, 220),
                    spawnBranches: false
                );
            }
        }
    }
}

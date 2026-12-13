#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Mechanics.Tower.Profiles;
using helluvia01.Content.Particles;
using helluvia01.Content.Tiles.Tower;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.Utilities;

namespace helluvia01.Content.Mechanics.Tower.Archetypes;

public sealed class TowerFloorLayoutData
{
    public int FloorIndex { get; set; }
    public Rectangle TileBounds { get; set; }
    public Point EntryTile { get; set; }
    public Point ExitGateTile { get; set; }
    public Point HubSpawnTile { get; set; }
    public Point? SanctumAltarTile { get; set; }
    public List<Point> ChestTiles { get; } = new();
    public List<Point> SpawnAnchors { get; } = new();
}

public abstract class TowerFloorArchetype : ILoadable
{
    public string Id { get; private set; } = string.Empty;
    public Mod Mod { get; private set; } = null!;

    protected virtual string CustomId => GetType().Name.Replace("Archetype", string.Empty, StringComparison.Ordinal);

    public void Load(Mod mod)
    {
        Mod = mod;
        Id = CustomId;
        TowerArchetypeRegistry.Register(this);
    }

    public virtual void Unload() => TowerArchetypeRegistry.Unregister(this);

    public abstract void CarveFloorGeometry(TowerFloorLayoutData layout, TowerFloorProfile profile, UnifiedRandom rng);
    public virtual void OnFloorEntered(TowerFloorLayoutData layout, TowerFloorProfile profile) { }
    public virtual void UpdateFloor(TowerFloorLayoutData layout, TowerFloorProfile profile, int elapsedFloorTicks) { }
    public virtual void DrawFloorOverlay(SpriteBatch sb, TowerFloorLayoutData layout, TowerFloorProfile profile) { }
}

public static class TowerArchetypeRegistry
{
    private static readonly Dictionary<string, TowerFloorArchetype> _byId = new(StringComparer.OrdinalIgnoreCase);

    internal static void Register(TowerFloorArchetype archetype) => _byId[archetype.Id] = archetype;
    internal static void Unregister(TowerFloorArchetype archetype) => _byId.Remove(archetype.Id);

    public static TowerFloorArchetype GetOrDefault(string id)
    {
        if (_byId.TryGetValue(id, out var found))
            return found;

        foreach (var any in _byId.Values)
            return any;

        throw new InvalidOperationException("No TowerFloorArchetype registered.");
    }
}

public sealed class LinearGauntletArchetype : TowerFloorArchetype
{
    public override void CarveFloorGeometry(TowerFloorLayoutData layout, TowerFloorProfile profile, UnifiedRandom rng)
    {
        Rectangle b = layout.TileBounds;
        int wallType = ModContent.WallType<TowerMonolithWall>();
        int chestTile = ModContent.TileType<TowerRelicChestTile>();
        int sanctumTile = ModContent.TileType<TowerSanctumAltarTile>();
        int gateTile = ModContent.TileType<TowerGateSealTile>();

        const int outerWallThickness = 8;
        int innerLeft = b.Left + outerWallThickness;
        int innerRight = b.Right - outerWallThickness;
        int centerX = (innerLeft + innerRight) / 2;

        // Широкий боевой коридор (~48-56 тайлов в ширину) с плавными S-смещениями
        int corridorHalfWidth = Math.Max(22, (innerRight - innerLeft) / 4);
        int maxSway = Math.Max(12, (innerRight - innerLeft) / 2 - corridorHalfWidth - 18);

        float phase = rng.NextFloat(0f, MathHelper.TwoPi);
        int floorHeight = b.Height;
        int entryCenterX = centerX;
        int exitCenterX = centerX;

        // b.Bottom - 1 и b.Bottom остаются монолитным полом; вырезаем от b.Bottom - 2 вверх
        for (int y = b.Bottom - 2; y >= b.Top + 2; y--)
        {
            float progress = (b.Bottom - 2 - y) / (float)Math.Max(1, floorHeight - 4);
            int sway = (int)MathF.Round(MathF.Sin(progress * MathHelper.Pi * 2.0f + phase) * maxSway);
            int curCenter = Math.Clamp(centerX + sway, innerLeft + corridorHalfWidth, innerRight - corridorHalfWidth);

            if (y == b.Bottom - 2)
                entryCenterX = curCenter;
            if (y == b.Top + 2)
                exitCenterX = curCenter;

            int carveMinX = Math.Max(innerLeft, curCenter - corridorHalfWidth);
            int carveMaxX = Math.Min(innerRight, curCenter + corridorHalfWidth);

            for (int x = carveMinX; x <= carveMaxX; x++)
            {
                ClearTileKeepWall(x, y, wallType);
            }

            // Ярусы платформ каждые 10 тайлов для динамичного вертикального боя
            if ((b.Bottom - 2 - y) % 10 == 0 && y > b.Top + 10 && y < b.Bottom - 8)
            {
                int platLeft = carveMinX + 3;
                int platRight = carveMaxX - 3;
                for (int px = platLeft; px <= platRight; px++)
                {
                    if (Math.Abs(px - curCenter) <= 3 || Math.Abs(px - carveMinX) <= 4 || Math.Abs(px - carveMaxX) <= 4)
                        continue;

                    WorldGen.PlaceTile(px, y, TileID.Platforms, mute: true, forced: true, style: 13);
                }

                layout.SpawnAnchors.Add(new Point(curCenter, y - 3));
            }
        }

        // 2. Боковые карманы-развилки глубиной 18 тайлов под сундуки и Sanctum
        int lowerPocketY = b.Top + (int)(floorHeight * 0.66f);
        int upperPocketY = b.Top + (int)(floorHeight * 0.34f);
        bool leftPocket = rng.NextBool();

        if (rng.NextFloat() <= profile.ChestSpawnChance)
        {
            Point chestPos = CarveSidePocket(b, outerWallThickness, lowerPocketY, leftSide: leftPocket, wallType);
            WorldGen.PlaceTile(chestPos.X, chestPos.Y, chestTile, mute: true, forced: true);
            layout.ChestTiles.Add(chestPos);
        }

        if (profile.HasSanctumAltar)
        {
            Point altarPos = CarveSidePocket(b, outerWallThickness, upperPocketY, leftSide: !leftPocket, wallType);
            WorldGen.PlaceTile(altarPos.X, altarPos.Y, sanctumTile, mute: true, forced: true);
            layout.SanctumAltarTile = altarPos;
        }

        // 3. Точка спавна игрока: ровно над полом b.Bottom - 1 (внутри комнаты!)
        layout.EntryTile = new Point(entryCenterX, b.Bottom - 2);
        layout.ExitGateTile = new Point(exitCenterX, b.Top + 2);

        for (int gx = exitCenterX - 4; gx <= exitCenterX + 4; gx++)
        {
            ClearTileKeepWall(gx, b.Top + 1, wallType);
            ClearTileKeepWall(gx, b.Top + 2, wallType);
            WorldGen.PlaceTile(gx, b.Top + 1, gateTile, mute: true, forced: true);
        }

        if (layout.SpawnAnchors.Count == 0)
            layout.SpawnAnchors.Add(new Point(centerX, b.Top + floorHeight / 2));
    }

    public override void DrawFloorOverlay(SpriteBatch sb, TowerFloorLayoutData layout, TowerFloorProfile profile)
    {
        Vector2 gateWorld = layout.ExitGateTile.ToWorldCoordinates();
        if (Vector2.DistanceSquared(gateWorld, Main.LocalPlayer.Center) > 1800f * 1800f)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        EffectDrawing.DrawDemonicHexSeal(
            sb,
            gateWorld - Main.screenPosition,
            radiusPx: 42f,
            rotation: time * 0.65f,
            intensity: 0.78f,
            primaryColor: new Color(235, 28, 58),
            accentColor: new Color(255, 200, 80),
            blackOuterRing: false,
            includePentagram: true,
            transformMatrix: Main.GameViewMatrix.TransformationMatrix
        );
    }

    private static Point CarveSidePocket(Rectangle bounds, int outerWall, int centerY, bool leftSide, int wallType)
    {
        int startX = leftSide ? bounds.Left + outerWall : bounds.Right - outerWall - 18;
        int endX = startX + 18;
        int topY = Math.Max(bounds.Top + 6, centerY - 5);
        int bottomY = Math.Min(bounds.Bottom - 6, centerY + 4);

        for (int y = topY; y <= bottomY; y++)
        {
            for (int x = startX; x <= endX; x++)
            {
                ClearTileKeepWall(x, y, wallType);
            }
        }

        int targetX = leftSide ? startX + 3 : endX - 3;
        return new Point(targetX, bottomY);
    }

    private static void ClearTileKeepWall(int x, int y, int wallType)
    {
        if (!WorldGen.InWorld(x, y, 5))
            return;

        Tile t = Main.tile[x, y];
        t.ClearTile();
        t.WallType = (ushort)wallType;
    }
}
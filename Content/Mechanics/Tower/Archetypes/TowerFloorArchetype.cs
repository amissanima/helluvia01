#nullable enable
using System;
using helluvia01.Content.Mechanics.Tower.Profiles;
using helluvia01.Content.Mechanics.Tower.Rendering;
using helluvia01.Content.Tiles.Tower;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.Utilities;

namespace helluvia01.Content.Mechanics.Tower.Archetypes;

public abstract class TowerFloorArchetype : ILoadable
{
    public const int FloorBottomOffset = 5;
    public const int MinSpawnClearanceAboveFloor = 9;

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

    public virtual void DrawFloorOverlay(SpriteBatch sb, TowerFloorLayoutData layout, TowerFloorProfile profile)
        => TowerFloorOverlayRenderer.Draw(sb, layout, profile);

    protected static void DrawFloorChainsAndAtmosphere(
        SpriteBatch sb, TowerFloorLayoutData layout, TowerInteriorProfile interior, Matrix transformMatrix) =>
        TowerFloorOverlayRenderer.DrawFloorChainsAndAtmosphere(sb, layout, interior, transformMatrix);

    protected static Point CarveSidePocket(Rectangle bounds, int outerWall, int centerY, bool leftSide, int wallType)
    {
        int startX = leftSide ? bounds.Left + outerWall : bounds.Right - outerWall - 26;
        int endX = startX + 26;
        int topY = Math.Max(bounds.Top + 8, centerY - 6);
        int bottomY = Math.Min(bounds.Bottom - FloorBottomOffset - 4, centerY + 5);

        for (int y = topY; y <= bottomY; y++)
        {
            for (int x = startX; x <= endX; x++)
            {
                ClearTileKeepWall(x, y, wallType);
            }
        }

        int targetX = leftSide ? startX + 4 : endX - 4;
        return new Point(targetX, bottomY);
    }

    protected static void ClearTileKeepWall(int x, int y, int wallType)
    {
        if (!WorldGen.InWorld(x, y, 5))
            return;

        Tile t = Main.tile[x, y];
        t.ClearTile();
        t.WallType = (ushort)wallType;
    }

    protected static void PlaceSolidMonolith(int x, int y, int tileType, int wallType)
    {
        if (!WorldGen.InWorld(x, y, 5))
            return;

        Tile t = Main.tile[x, y];
        t.ClearEverything();
        t.TileType = (ushort)tileType;
        t.HasTile = true;
        t.WallType = (ushort)wallType;
    }

    protected static void SmoothCorridorEdges(int minX, int maxX, int topY, int bottomY)
    {
        int monolithType = ModContent.TileType<TowerMonolithTile>();
        for (int y = topY + 1; y <= bottomY - 1; y++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                if (!WorldGen.InWorld(x, y, 5))
                    continue;

                Tile t = Main.tile[x, y];
                if (!t.HasTile || t.TileType != monolithType)
                    continue;

                bool openLeft = !Main.tile[x - 1, y].HasTile;
                bool openRight = !Main.tile[x + 1, y].HasTile;
                bool openUp = !Main.tile[x, y - 1].HasTile;
                bool openDown = !Main.tile[x, y + 1].HasTile;

                if (openUp && openLeft && !openRight && !openDown)
                    WorldGen.SlopeTile(x, y, (int)SlopeType.SlopeDownLeft);
                else if (openUp && openRight && !openLeft && !openDown)
                    WorldGen.SlopeTile(x, y, (int)SlopeType.SlopeDownRight);
                else if (openDown && openLeft && !openRight && !openUp)
                    WorldGen.SlopeTile(x, y, (int)SlopeType.SlopeUpLeft);
                else if (openDown && openRight && !openLeft && !openUp)
                    WorldGen.SlopeTile(x, y, (int)SlopeType.SlopeUpRight);
            }
        }
    }
}

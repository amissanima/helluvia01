using System;
using SubworldLibrary;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.TinkerWands.Projectiles;

internal static class WandTerrain
{
    // Wand spells excavate ordinary natural terrain, not ores, dungeon bricks, furniture,
    // player-built mechanisms or adventure subworlds. Unknown mod tiles fail closed.
    internal static bool CanEdit => Main.netMode != NetmodeID.MultiplayerClient && SubworldSystem.Current == null;
    internal static bool IsTerrain(int type) => type is TileID.Dirt or TileID.Stone or TileID.Grass or TileID.Mud or
        TileID.JungleGrass or TileID.ClayBlock or TileID.Sand or TileID.Silt or TileID.Slush or TileID.SnowBlock or
        TileID.IceBlock or TileID.Ash or TileID.Sandstone or TileID.HardenedSand;

    private const int TilesPerTick = 256;
    private static ulong tick;
    private static int editsThisTick;

    internal struct Batch
    {
        private bool changed;
        private int left, right, top, bottom;
        public void Carve(int x, int y)
        {
            if (!CanEdit || !WorldGen.InWorld(x, y, 5)) return;
            if (Main.GameUpdateCount != tick) { tick = Main.GameUpdateCount; editsThisTick = 0; }
            if (editsThisTick >= TilesPerTick) return;
            var tile = Main.tile[x, y]; int type = tile.TileType;
            if (!tile.HasTile || !IsTerrain(type) || Main.tileFrameImportant[type] || Main.tileContainer[type] ||
                TileID.Sets.BasicChest[type] || !WorldGen.CanKillTile(x, y)) return;
            // WorldGen.CanKillTile already consults TileLoader.CanKillTile (including GlobalTile vetoes).
            if (!TileLoader.CanExplode(x, y)) return;
            WorldGen.KillTile(x, y, noItem: true);
            if (Main.tile[x, y].HasTile) return;
            editsThisTick++;
            if (!changed) { left = right = x; top = bottom = y; changed = true; }
            else { left = Math.Min(left, x); right = Math.Max(right, x); top = Math.Min(top, y); bottom = Math.Max(bottom, y); }
        }
        public void Sync()
        {
            if (changed && Main.netMode == NetmodeID.Server)
                NetMessage.SendTileSquare(-1, left - 1, top - 1, right - left + 3, bottom - top + 3);
        }
    }
}
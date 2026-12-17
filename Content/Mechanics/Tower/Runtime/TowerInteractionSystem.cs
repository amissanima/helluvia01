#nullable enable
using helluvia01.Content.Mechanics.Tower.Loot;
using helluvia01.Content.Mechanics.Tower.Sanctum;
using helluvia01.Content.Tiles.Tower;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Tower.Runtime;

internal static class TowerInteractionSystem
{
    private static bool CanInteract(int sender, Point tile, int type)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || (uint)sender >= Main.maxPlayers ||
            tile == Point.Zero || !WorldGen.InWorld(tile.X, tile.Y, 1))
            return false;

        Player player = Main.player[sender];
        Tile target = Main.tile[tile.X, tile.Y];
        return player.active && !player.dead && target.HasUnactuatedTile && target.TileType == type &&
            player.InInteractionRange(tile.X, tile.Y, TileReachCheckSettings.Simple);
    }

    // Right click uses normal tile reach. Up uses the same radius as the portal prompt.
    internal static bool CanUsePortal(Player player, Point tile, int type, bool entrance)
    {
        if (tile == Point.Zero || !WorldGen.InWorld(tile.X, tile.Y, 1))
            return false;

        Tile target = Main.tile[tile.X, tile.Y];
        if (!target.HasUnactuatedTile || target.TileType != type)
            return false;

        Vector2 center = tile.ToWorldCoordinates() + new Vector2(8f, entrance ? -12f : -28f);
        float radius = entrance ? 68f : 78f;
        return Vector2.DistanceSquared(center, player.Center) <= radius * radius ||
            player.InInteractionRange(tile.X, tile.Y, TileReachCheckSettings.Simple);
    }

    internal static void TryTriggerSanctum(TowerRunState run, Point tile, int sender)
    {
        if (!TowerRunSystem.IsInTowerSubworld || !run.Floor.Active ||
            run.Floor.Layout?.SanctumAltarTile != tile ||
            !CanInteract(sender, tile, ModContent.TileType<TowerSanctumAltarTile>()) ||
            !run.Floor.UsedSanctums.Add(tile))
            return;

        GrantRandomSanctum(run);
    }

    internal static void GrantRandomSanctum(TowerRunState run)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !run.Floor.Active)
            return;

        if (SanctumRegistry.Blessings.Count > 0)
        {
            var b = SanctumRegistry.Blessings[Main.rand.Next(SanctumRegistry.Blessings.Count)];
            run.GrantModifier(b.Name);
        }
        if (SanctumRegistry.Curses.Count > 0)
        {
            var c = SanctumRegistry.Curses[Main.rand.Next(SanctumRegistry.Curses.Count)];
            run.GrantModifier(c.Name);
        }

        TowerNetHandler.SyncTowerState();
    }

    internal static void TryOpenChest(TowerRunState run, Point tile, int playerWhoAmI)
    {
        if (!TowerRunSystem.IsInTowerSubworld || !run.Floor.Active ||
            run.Floor.Layout?.ChestTiles.Contains(tile) != true ||
            !CanInteract(playerWhoAmI, tile, ModContent.TileType<TowerRelicChestTile>()) ||
            !run.Floor.OpenedChests.Add(tile))
            return;

        int tier = run.Floor.Profile.ChestLootTier;
        float quantity = run.Difficulty.LootQuantityMultiplier;
        foreach (string name in run.Modifiers)
        {
            if (SanctumRegistry.TryGet(name, out var modifier) && modifier != null)
                modifier.ModifyChestLoot(ref quantity);
        }
        var drops = TowerLootRegistry.RollChestLoot(tier, quantity, Main.rand);
        Vector2 worldPos = new(tile.X * 16f + 8f, tile.Y * 16f);

        foreach (var drop in drops)
        {
            var source = new EntitySource_TileInteraction(Main.player[playerWhoAmI], tile.X, tile.Y);
            Item.NewItem(source, worldPos, drop.itemType, drop.stack);
        }
    }
}

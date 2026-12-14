#nullable enable
using System;
using helluvia01.Content.Mechanics.Tower.Archetypes;
using helluvia01.Content.Mechanics.Tower.Generation;
using helluvia01.Content.Mechanics.Tower.Profiles;
using Terraria;
using Terraria.ID;

namespace helluvia01.Content.Mechanics.Tower.Runtime;

internal static class TowerFloorController
{
    // Subworld generation can run before OnEnter. Reuse this layout on entry.
    internal static void BuildOnLoad(TowerRunState run, int width, int height)
    {
        int index = Math.Clamp(run.PendingFloor, 1, TowerFloorRegistry.FloorCount);
        var layout = TowerFloorBuilder.Build(width, height, index, TowerFloorRegistry.GetOrDefault(index));
        run.Floor.Layout = layout;
        Main.spawnTileX = layout.EntryTile.X;
        Main.spawnTileY = layout.EntryTile.Y;
    }

    internal static void Start(TowerRunState run, int index, bool rebuildGeometry)
    {
        if (!TowerRunSystem.IsInTowerSubworld || TowerFloorRegistry.FloorCount == 0)
            return;

        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        TowerTransitionController.MarkEntered();
        TowerFloorState previous = run.Floor;
        index = Math.Clamp(index, 1, TowerFloorRegistry.FloorCount);
        run.PendingFloor = index;
        var floor = new TowerFloorState(index, previous.Layout) { Revision = ++run.LastRevision };
        run.Floor = floor;
        floor.Prepare(run);
        TowerRunSystem.UpdateGate();

        // Hazard selection consumes Main.rand before the optional floor rebuild.
        var profile = floor.Profile;
        TowerHazardEngine.InitializeForFloor(profile, Main.rand);
        ClearEntities(previous);
        if (rebuildGeometry || floor.Layout == null)
        {
            floor.Layout = TowerFloorBuilder.Build(Main.maxTilesX, Main.maxTilesY, index, profile);
            TowerNetHandler.SyncSubworldTilesToClients();
            if (previous.Layout != null)
                MoveLooseItemsToEntry(floor.Layout);
        }

        Main.spawnTileX = floor.Layout.EntryTile.X;
        Main.spawnTileY = floor.Layout.EntryTile.Y;
        TowerArchetypeRegistry.GetOrDefault(profile.ArchetypeId).OnFloorEntered(floor.Layout, profile);
        TowerNetHandler.SyncTowerState(includeLayout: true);
    }

    internal static void Update(TowerRunState run)
    {
        TowerFloorState floor = run.Floor;
        if (Main.netMode == NetmodeID.MultiplayerClient || !floor.Active || floor.Layout is not { } layout)
            return;

        Player? player = FindCombatPlayer();
        if (player == null)
            return;

        if (floor.Phase == TowerFloorPhase.Preparing)
            TowerWaveController.SpawnFirstWave(run, layout, player);

        var profile = floor.Profile;
        TowerArchetypeRegistry.GetOrDefault(profile.ArchetypeId).UpdateFloor(layout, profile, floor.ElapsedTicks);
        if (floor.Cleared)
            return;

        floor.ElapsedTicks++;
        if (--floor.RemainingTicks <= 0)
        {
            TowerTransitionController.ExpireTimer();
            return;
        }

        TowerWaveController.Update(run, layout, player);
        if (floor.Cleared)
            return;

        TowerHazardEngine.UpdateHazards(layout, player);
        if (Main.netMode == NetmodeID.Server)
        {
            int interval = floor.Hazards.Blades.Count > 0 ? 4 : 15;
            if (floor.ElapsedTicks % interval == 0 || floor.LastSentCount != floor.Enemies.Count ||
                floor.Hazards.Dirty)
                TowerNetHandler.SyncTowerState();
        }
    }

    private static Player? FindCombatPlayer()
    {
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player player = Main.player[i];
            if (player.active && !player.dead)
                return player;
        }
        return null;
    }

    internal static void ClearEntities(TowerFloorState floor)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient && TowerRunSystem.IsInTowerSubworld)
            floor.Enemies.Despawn();
    }

    private static void MoveLooseItemsToEntry(TowerFloorLayoutData layout)
    {
        // Rebuilding tiles can bury drops. Keep the actual items and their ownership.
        for (int i = 0; i < Main.maxItems; i++)
        {
            Item item = Main.item[i];
            if (!item.active || item.IsAir)
                continue;

            item.Bottom = layout.EntryTile.ToWorldCoordinates(8f, 16f);
            item.velocity = Microsoft.Xna.Framework.Vector2.Zero;
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.SyncItem, number: i);
        }
    }
}

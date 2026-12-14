#nullable enable
using helluvia01.Content.Graphics;
using helluvia01.Content.Mechanics.Tower.Profiles;
using helluvia01.Content.Mechanics.Tower.Subworlds;
using helluvia01.Content.Particles;
using helluvia01.Content.Tiles.Tower;
using Microsoft.Xna.Framework;
using SubworldLibrary;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using static helluvia01.Content.Mechanics.Tower.Runtime.TowerRunSystem;

namespace helluvia01.Content.Mechanics.Tower.Runtime;

internal static class TowerTransitionController
{
    // These flags must survive both OnWorldUnload and the return trip through LoadWorldData.
    private static bool _wasInTowerSubworld;
    private static bool _pendingOverdueExecution;

    internal static void MarkEntered()
    {
        if (Main.netMode != NetmodeID.Server)
            _wasInTowerSubworld = true;
    }

    internal static void Enter(Player player)
    {
        if (!player.active || player.dead || Main.netMode == NetmodeID.MultiplayerClient || SubworldSystem.Current != null ||
            TowerMonumentBounds.IsEmpty || !TowerInteractionSystem.CanUsePortal(player, OutsideEntranceTile,
                ModContent.TileType<TowerEntrancePortalTile>(), entrance: true))
            return;

        if (Main.netMode == NetmodeID.Server)
        {
            SubworldSystem.MovePlayerToSubworld<CrimsonSpireSubworld>(player.whoAmI);
            return;
        }

        Run.Modifiers.Clear();
        _pendingOverdueExecution = false;
        Run.PendingFloor = 1;
        Run.Floor = new TowerFloorState(1);
        SubworldSystem.Enter<CrimsonSpireSubworld>();
    }

    internal static void Advance(Player player)
    {
        if (!player.active || player.dead || Main.netMode == NetmodeID.MultiplayerClient || !IsInTowerSubworld || !IsFloorCleared ||
            ActiveFloorLayout is not { } layout || !TowerInteractionSystem.CanUsePortal(player,
                layout.HubAscendPortalTile, ModContent.TileType<TowerAscendPortalTile>(), entrance: false))
            return;

        int nextFloor = CurrentFloorIndex + 1;
        if (nextFloor > TowerFloorRegistry.FloorCount)
            Leave(overdue: false);
        else
            GoToFloor(player, nextFloor);
    }

    internal static void GoToFloor(Player player, int floorIndex)
    {
        Run.PendingFloor = floorIndex;
        if (!IsInTowerSubworld)
        {
            SubworldSystem.Enter<CrimsonSpireSubworld>();
            return;
        }

        StartOrEnterFloor(floorIndex);
        if (ActiveFloorLayout is { } layout)
            TeleportGroupOrPlayer(player, GetPlayerStandPosition(layout.EntryTile, player));
    }

    internal static void EnterPendingFloor(Player localPlayer)
    {
        MarkEntered();
        if (Main.netMode == NetmodeID.MultiplayerClient || IsRunActive)
            return;
        StartOrEnterFloor(PendingSubworldFloor, rebuildGeometry: ActiveFloorLayout == null);
        if (ActiveFloorLayout is { } layout && localPlayer is { active: true })
        {
            Vector2 standPos = GetPlayerStandPosition(layout.EntryTile, localPlayer);
            localPlayer.position = standPos;
            localPlayer.velocity = Vector2.Zero;
            localPlayer.fallStart = (int)(standPos.Y / 16f);
        }
    }

    internal static void Evacuate(Player player)
    {
        if (!player.active || player.dead || Main.netMode == NetmodeID.MultiplayerClient || !IsInTowerSubworld || !IsFloorCleared ||
            ActiveFloorLayout is not { } layout || !TowerInteractionSystem.CanUsePortal(player,
                layout.HubEvacuatePortalTile, ModContent.TileType<TowerEvacuatePortalTile>(), entrance: false))
            return;

        Leave(overdue: false);
    }

    internal static void ExpireTimer() => Leave(overdue: true);

    private static void Leave(bool overdue)
    {
        Run.Floor.Phase = TowerFloorPhase.Exiting;
        TowerFloorController.ClearEntities(Run.Floor);
        if (Main.netMode == NetmodeID.Server)
            TowerNetHandler.SendExit(overdue);
        else
            ExitLocal(overdue);
    }

    internal static void ExitLocal(bool overdue)
    {
        if (!SubworldSystem.IsActive<CrimsonSpireSubworld>())
            return;

        _wasInTowerSubworld = true;
        _pendingOverdueExecution = overdue;
        SubworldSystem.Exit();
    }

    private static void TeleportGroupOrPlayer(Player initiator, Vector2 targetTopLeft)
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            initiator.Teleport(targetTopLeft, TeleportationStyleID.DemonConch);
            initiator.velocity = Vector2.Zero;
            return;
        }

        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player plr = Main.player[i];
            if (!plr.active || plr.dead)
                continue;

            plr.Teleport(targetTopLeft, TeleportationStyleID.DemonConch);
            plr.velocity = Vector2.Zero;
            RemoteClient.CheckSection(plr.whoAmI, targetTopLeft);
            NetMessage.SendData(MessageID.TeleportEntity, -1, -1, null, 0, plr.whoAmI, targetTopLeft.X, targetTopLeft.Y, TeleportationStyleID.DemonConch);
        }
    }

    internal static void HandleReturnToMainWorld(Player player)
    {
        if (Main.netMode == NetmodeID.Server || SubworldSystem.Current != null)
            return;

        bool returning = _wasInTowerSubworld;
        _wasInTowerSubworld = false;
        if (returning && OutsideEntranceTile != Point.Zero)
        {
            Vector2 standPos = GetPlayerStandPosition(OutsideEntranceTile, player);
            player.Teleport(standPos, TeleportationStyleID.DemonConch);
            player.velocity = Vector2.Zero;
        }

        if (_pendingOverdueExecution)
        {
            _pendingOverdueExecution = false;

            if (!Main.dedServ && Main.myPlayer == player.whoAmI)
            {
                ScreenPostProcessSystem.TriggerNuclearBw(player.Center, strength: 1.0f, contrast: 4.5f, flashBoost: 0.6f);
                ScreenPostProcessSystem.TriggerPixelSort(player.Center, strength: 0.9f);
                EffectDrawing.SpawnParallaxNeedleWave(player.Center, 36, 12f, 24f, new Color(240, 22, 54), Color.White);
            }

            var reason = PlayerDeathReason.ByCustomReason(NetworkText.FromLiteral(
                $"{player.name} was consumed by the Spire's overdue tithe."));
            player.KillMe(reason, player.statLifeMax2 * 10, 0);
        }
        else if (DebugSpawnAtEntranceOnEnter && !TowerMonumentBounds.IsEmpty && OutsideEntranceTile != Point.Zero)
        {
            Vector2 pos = GetPlayerStandPosition(OutsideEntranceTile, player);
            player.Teleport(pos, TeleportationStyleID.DemonConch);
        }
    }

    internal static void DebugTeleportToEntrance(Player player)
    {
        if (SubworldSystem.IsActive<CrimsonSpireSubworld>())
        {
            SubworldSystem.Exit();
            return;
        }

        if (OutsideEntranceTile == Point.Zero)
            return;

        Vector2 standPos = GetPlayerStandPosition(OutsideEntranceTile, player);
        TeleportGroupOrPlayer(player, standPos);
    }
}

#nullable enable
using System;

namespace helluvia01.Content.Mechanics.Tower.Runtime;

internal static class TowerDebugActions
{
    internal static void ForceClearFloor()
    {
        var floor = TowerRunSystem.Run.Floor;
        floor.Enemies.Despawn(forceKill: true);
        TowerWaveController.Clear(floor);
        TowerNetHandler.SyncTowerState();
    }

    internal static void SetRemainingSeconds(int seconds)
    {
        var floor = TowerRunSystem.Run.Floor;
        floor.RemainingTicks = Math.Max(1, seconds * 60);
        floor.MaxTicks = Math.Max(floor.MaxTicks, floor.RemainingTicks);
        TowerNetHandler.SyncTowerState();
    }
}

#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Mechanics.Tower.Archetypes;
using helluvia01.Content.Mechanics.Tower.Profiles;
using helluvia01.Content.Mechanics.Tower.Sanctum;
using Microsoft.Xna.Framework;

namespace helluvia01.Content.Mechanics.Tower.Runtime;

internal enum TowerFloorPhase
{
    Inactive,
    Preparing,
    Combat,
    Boss,
    Cleared,
    Exiting
}

internal sealed class TowerFloorState
{
    internal TowerFloorState(int index, TowerFloorLayoutData? layout = null)
    {
        Index = index;
        Layout = layout;
    }

    internal int Index { get; }
    internal int Revision { get; init; }
    internal bool BossDefeated { get; set; }
    internal int NextSpawnAttempt { get; set; }
    internal int LastSentCount { get; set; }
    internal int SyncedEnemyCount { get; set; }
    internal int? SyncedTotalWaves { get; set; }
    internal TowerFloorProfile Profile => TowerFloorRegistry.GetOrDefault(Index);
    internal TowerFloorLayoutData? Layout { get; set; }
    internal TowerFloorPhase Phase { get; set; }
    internal bool Active => Phase is not (TowerFloorPhase.Inactive or TowerFloorPhase.Exiting);
    internal bool Cleared => Phase == TowerFloorPhase.Cleared;
    internal int ElapsedTicks { get; set; }
    internal int RemainingTicks { get; set; }
    internal int MaxTicks { get; set; }
    internal int Wave { get; set; }
    internal int TotalWaves => Profile.WaveCount + (Profile.FloorBossNpcType.HasValue ? 1 : 0);

    internal TowerHazardState Hazards { get; } = new();
    internal TowerEnemyTracker Enemies { get; } = new();
    internal HashSet<Point> OpenedChests { get; } = new();
    internal HashSet<Point> UsedSanctums { get; } = new();

    internal void Prepare(TowerRunState run)
    {
        Phase = TowerFloorPhase.Preparing;
        Wave = 1;
        int ticks = (int)(Profile.TimeLimitTicks * run.Difficulty.TimerMultiplier);
        foreach (string name in run.Modifiers)
        {
            if (SanctumRegistry.TryGet(name, out var modifier) && modifier != null)
                modifier.ModifyFloorTimer(ref ticks);
        }

        MaxTicks = Math.Max(15 * 60, ticks);
        RemainingTicks = MaxTicks;
    }

    internal void AddBonusTicks(int ticks)
    {
        if (Active && !Cleared)
            RemainingTicks = Math.Clamp(RemainingTicks + ticks, 0, MaxTicks + 30 * 60);
    }
}

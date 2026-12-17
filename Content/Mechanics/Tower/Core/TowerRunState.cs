#nullable enable
using System.Collections.Generic;
using helluvia01.Content.Mechanics.Tower.Profiles;

namespace helluvia01.Content.Mechanics.Tower.Runtime;

// A run survives floor changes. The return destination belongs to the main world.
internal sealed class TowerRunState
{
    internal string DifficultyId { get; set; } = "Standard";
    internal TowerDifficultyProfile Difficulty => TowerDifficultyRegistry.GetOrDefault(DifficultyId);
    internal List<string> Modifiers { get; } = new();
    internal int LastRevision { get; set; }
    internal int PendingFloor { get; set; } = 1;
    internal TowerFloorState Floor { get; set; } = new(1);

    internal void GrantModifier(string name)
    {
        if (!Modifiers.Contains(name))
            Modifiers.Add(name);
    }
}

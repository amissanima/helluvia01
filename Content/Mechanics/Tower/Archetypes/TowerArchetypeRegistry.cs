#nullable enable
using System;
using System.Collections.Generic;

namespace helluvia01.Content.Mechanics.Tower.Archetypes;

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

#nullable enable
using System.Collections.Generic;
using Terraria;
using Terraria.ID;

namespace helluvia01.Content.Mechanics.Tower.Runtime;

internal sealed class TowerEnemyTracker
{
    // A boss is tracked like a regular enemy, but has no home tier.
    private readonly Dictionary<int, TowerGlobalNPC> _tracked = new();
    private readonly List<int> _indices = new(96);

    internal int Count => _indices.Count;
    internal bool Contains(int index) =>
        _tracked.TryGetValue(index, out var owner) && Main.npc[index].GetGlobalNPC<TowerGlobalNPC>() == owner;

    internal bool TryGetHomeY(int index, out float y)
    {
        float? home = Contains(index) ? _tracked[index].HomeY : null;
        y = home.GetValueOrDefault();
        return home.HasValue;
    }

    internal void Track(int index, float? homeY = null)
    {
        var owner = Main.npc[index].GetGlobalNPC<TowerGlobalNPC>();
        owner.HomeY = homeY;
        owner.Revision = TowerRunSystem.Run.Floor.Revision;
        if (!_tracked.ContainsKey(index))
            _indices.Add(index);
        _tracked[index] = owner;
    }

    internal void Refresh()
    {
        for (int i = _indices.Count - 1; i >= 0; i--)
        {
            int index = _indices[i];
            NPC npc = Main.npc[index];
            if (npc.active && Contains(index))
                npc.timeLeft = 36000;
            else
            {
                _indices.RemoveAt(i);
                _tracked.Remove(index);
            }
        }
    }

    internal void Despawn(bool forceKill = false)
    {
        foreach (int index in _indices)
        {
            NPC npc = Main.npc[index];
            if (!npc.active || !Contains(index))
                continue;

            if (forceKill)
                npc.life = 0;
            npc.active = false;
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.SyncNPC, number: index);
        }
        _indices.Clear();
        _tracked.Clear();
    }
}

#nullable enable
using System.Threading;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace helluvia01.Content.NPCs.Town;

/// <summary>Prevents a delayed ritual from hitting a different NPC reusing the same slot.</summary>
public sealed class WitchTargetStamp : GlobalNPC
{
    public override bool InstancePerEntity => true;
    private static long _counter;
    private long _stamp;
    internal long Stamp => _stamp != 0 ? _stamp : (_stamp = Interlocked.Increment(ref _counter));
    public override void OnSpawn(NPC npc, IEntitySource source) => _stamp = Interlocked.Increment(ref _counter);
}

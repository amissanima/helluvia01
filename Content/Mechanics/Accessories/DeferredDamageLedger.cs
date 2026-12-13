#nullable enable
using System;
namespace helluvia01.Content.Mechanics.Accessories;

/// <summary>Encounter-bound damage reservoir. Stored damage never ticks down.</summary>
public sealed class DeferredDamageLedger
{
    public int Pending { get; private set; }
    public static int Split(int damage, int percent) => damage <= 0 ? 0 : (int)((long)damage * Math.Clamp(percent, 0, 99) / 100);
    public static int Capacity(int maxLife, int percent) => (int)((long)Math.Max(0, maxLife) * Math.Clamp(percent, 0, 100) / 100);
    public static bool CanRescue(int capacity, int pending, int minFreePercent) => capacity > 0 &&
        (long)(capacity - pending) * 100 >= (long)capacity * Math.Clamp(minFreePercent, 1, 100);
    public static bool Overflows(int capacity, int pending, int added) => (long)pending + added > capacity;
    public void Add(int amount)
    {
        if (amount > 0) Pending = (int)Math.Min(int.MaxValue, (long)Pending + amount);
    }
    public void Restore(int pending) => Pending = Math.Max(0, pending);
    public void Clear() => Pending = 0;
}

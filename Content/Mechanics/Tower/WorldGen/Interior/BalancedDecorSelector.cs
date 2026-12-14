#nullable enable
using System;
using System.Collections.Generic;
using Terraria;
using Terraria.Utilities;

namespace helluvia01.Content.Mechanics.Tower.Profiles;

/// Балансировщик спавна декора: гарантирует равномерное появление всех подходящих по габаритам
/// предметов через Deficit Cap (C_i <= C_min + 1) и обратные веса W_i = 1 / (1 + C_i)^2.
public sealed class BalancedDecorSelector
{
    private readonly Dictionary<int, int> _spawnCounts = new();

    public int GetCount(int tileType) => _spawnCounts.TryGetValue(tileType, out int count) ? count : 0;

    public void RecordSpawn(int tileType, int amount = 1)
    {
        _spawnCounts[tileType] = GetCount(tileType) + amount;
    }

    public GothicDecorEntry? PickBalanced(
        GothicDecorEntry[] pool,
        UnifiedRandom rng,
        Func<GothicDecorEntry, bool> canPlace)
    {
        if (pool == null || pool.Length == 0)
            return null;

        List<GothicDecorEntry> valid = new(pool.Length);
        int minCount = int.MaxValue;

        for (int i = 0; i < pool.Length; i++)
        {
            GothicDecorEntry entry = pool[i];
            if (!canPlace(entry))
                continue;

            valid.Add(entry);
            int c = GetCount(entry.TileType);
            if (c < minCount)
                minCount = c;
        }

        if (valid.Count == 0)
            return null;

        List<GothicDecorEntry> balanced = new(valid.Count);
        float totalWeight = 0f;

        for (int i = 0; i < valid.Count; i++)
        {
            GothicDecorEntry entry = valid[i];
            int c = GetCount(entry.TileType);
            if (c > minCount + 1)
                continue;

            balanced.Add(entry);
            float denom = 1f + c;
            totalWeight += 1f / (denom * denom);
        }

        if (balanced.Count == 0)
            return valid[rng.Next(valid.Count)];

        float roll = rng.NextFloat() * totalWeight;
        float accum = 0f;

        for (int i = 0; i < balanced.Count; i++)
        {
            GothicDecorEntry entry = balanced[i];
            float denom = 1f + GetCount(entry.TileType);
            accum += 1f / (denom * denom);
            if (roll <= accum)
                return entry;
        }

        return balanced[^1];
    }
}

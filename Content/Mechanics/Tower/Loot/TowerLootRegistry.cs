#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Items.Currency;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.Utilities;

namespace helluvia01.Content.Mechanics.Tower.Loot;

public sealed record TowerLootEntry(
    int ItemType,
    int MinStack = 1,
    int MaxStack = 1,
    float Weight = 1f,
    int MinLootTier = 1,
    int MaxLootTier = 99,
    Func<bool>? Condition = null
);

public static class TowerLootRegistry
{
    private static readonly List<TowerLootEntry> _entries = new();
    private static bool _defaultsRegistered;

    public static void Register(TowerLootEntry entry) => _entries.Add(entry);

    public static void EnsureDefaults()
    {
        if (_defaultsRegistered)
            return;

        _defaultsRegistered = true;

        // Базовый пул (валюта Helluvia + расходники); сюда легко дописывать кастомный лут через Register(...)
        Register(new TowerLootEntry(ModContent.ItemType<HelluviaSigilItem>(), MinStack: 2, MaxStack: 5, Weight: 2.5f, MinLootTier: 1));
        Register(new TowerLootEntry(ItemID.SuperHealingPotion, MinStack: 3, MaxStack: 6, Weight: 1.5f, MinLootTier: 1));
        Register(new TowerLootEntry(ItemID.LifeforcePotion, MinStack: 1, MaxStack: 2, Weight: 1.0f, MinLootTier: 2));
        Register(new TowerLootEntry(ItemID.WrathPotion, MinStack: 1, MaxStack: 2, Weight: 1.0f, MinLootTier: 2));
    }

    public static List<(int itemType, int stack)> RollChestLoot(int lootTier, float quantityMult, UnifiedRandom rng)
    {
        EnsureDefaults();

        var pool = new List<TowerLootEntry>(_entries.Count);
        float totalWeight = 0f;

        for (int i = 0; i < _entries.Count; i++)
        {
            TowerLootEntry e = _entries[i];
            if (lootTier < e.MinLootTier || lootTier > e.MaxLootTier)
                continue;
            if (e.Condition != null && !e.Condition())
                continue;

            pool.Add(e);
            totalWeight += Math.Max(0.01f, e.Weight);
        }

        int rolls = rng.Next(2, 4);
        var drops = new List<(int, int)>(rolls);

        for (int r = 0; r < rolls && pool.Count > 0; r++)
        {
            float pick = rng.NextFloat(0f, totalWeight);
            float accum = 0f;

            for (int i = 0; i < pool.Count; i++)
            {
                TowerLootEntry e = pool[i];
                accum += Math.Max(0.01f, e.Weight);
                if (pick <= accum)
                {
                    int rawStack = rng.Next(e.MinStack, e.MaxStack + 1);
                    int finalStack = Math.Max(1, (int)MathF.Round(rawStack * quantityMult));
                    drops.Add((e.ItemType, finalStack));
                    break;
                }
            }
        }

        return drops;
    }
}
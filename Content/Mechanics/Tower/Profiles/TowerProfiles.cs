#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Graphics;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Tower.Profiles;

public sealed record TowerEnemyEntry(
    int NpcType,
    float Weight = 1f,
    int MinWave = 1,
    bool CanBeElite = true
);

public sealed record TowerFloorProfile
{
    public required int FloorIndex { get; init; }                  // 1..10 (или выше при расширении)
    public required string CodeName { get; init; }                 // Английское название для HUD ("THE ASHEN NAVE")

    // --- Таймер этажа ---
    public int TimeLimitTicks { get; init; } = 75 * 60;            // Время на этаж (60 тиков = 1 сек)

    // --- Мобы и плотность ---
    public IReadOnlyList<TowerEnemyEntry> EnemyPool { get; init; } = Array.Empty<TowerEnemyEntry>();
    public float MobDensityMultiplier { get; init; } = 1.0f;       // Множитель количества мобов в волне
    public int BaseMobsPerWave { get; init; } = 6;                 // Базовое число врагов на волну
    public int MaxConcurrentMobs { get; init; } = 12;              // Максимум живых врагов одновременно
    public int WaveCount { get; init; } = 2;                       // Количество боевых волн до открытия печати

    // --- Боевые множители (поверх прогрессии мира) ---
    public float MobDamageMultiplier { get; init; } = 1.0f;
    public float MobHealthMultiplier { get; init; } = 1.0f;
    public float MobSpeedMultiplier { get; init; } = 1.0f;
    public float MagicAffixChance { get; init; } = 0.25f;          // Шанс Magic-аффикса (синий)
    public float RareAffixChance { get; init; } = 0.06f;           // Шанс Rare-аффикса (жёлтый)

    // --- Страж / Босс этажа ---
    public int? FloorBossNpcType { get; init; } = null;
    public float BossHealthMultiplier { get; init; } = 1.0f;
    public float BossDamageMultiplier { get; init; } = 1.0f;

    // --- Механика этажа, сундуки и Sanctum ---
    public string ArchetypeId { get; init; } = "LinearGauntlet";   // Ключ механики из TowerArchetypeRegistry
    public bool HasSanctumAltar { get; init; } = false;            // Спавнить ли алтарь Sanctum в боковой нише
    public float ChestSpawnChance { get; init; } = 0.75f;          // Шанс появления кастомного сундука в нише этажа
    public int ChestLootTier { get; init; } = 1;                   // Тир таблицы лута для сундуков этажа
    public float SpikeDamagePercent { get; init; } = 0.18f;        // Урон ловушек этажа (% от MaxHP)
    public ScreenDistortionProfile AmbientDistortion { get; init; } = ScreenDistortionProfile.None;
}

public sealed record TowerDifficultyProfile(
    string Id,
    string DisplayName,
    float TimerMultiplier = 1.0f,
    float MobHealthMultiplier = 1.0f,
    float MobDamageMultiplier = 1.0f,
    float MobDensityMultiplier = 1.0f,
    float BonusRareAffixChance = 0.0f,
    float LootQuantityMultiplier = 1.0f
);

public static class TowerDifficultyRegistry
{
    private static readonly Dictionary<string, TowerDifficultyProfile> _byId = new(StringComparer.OrdinalIgnoreCase);
    private static readonly List<TowerDifficultyProfile> _all = new();

    public static IReadOnlyList<TowerDifficultyProfile> All => _all;

    static TowerDifficultyRegistry()
    {
        Register(new TowerDifficultyProfile(
            Id: "Standard",
            DisplayName: "PILGRIM",
            TimerMultiplier: 1.0f,
            MobHealthMultiplier: 1.0f,
            MobDamageMultiplier: 1.0f,
            MobDensityMultiplier: 1.0f,
            BonusRareAffixChance: 0.0f,
            LootQuantityMultiplier: 1.0f
        ));

        Register(new TowerDifficultyProfile(
            Id: "CalamityEternity",
            DisplayName: "ABYSSAL TITHE",
            TimerMultiplier: 0.90f,
            MobHealthMultiplier: 1.35f,
            MobDamageMultiplier: 1.22f,
            MobDensityMultiplier: 1.25f,
            BonusRareAffixChance: 0.10f,
            LootQuantityMultiplier: 1.35f
        ));

        Register(new TowerDifficultyProfile(
            Id: "Torment",
            DisplayName: "HERETIC TORMENT",
            TimerMultiplier: 0.80f,
            MobHealthMultiplier: 1.75f,
            MobDamageMultiplier: 1.38f,
            MobDensityMultiplier: 1.45f,
            BonusRareAffixChance: 0.20f,
            LootQuantityMultiplier: 1.75f
        ));
    }

    public static void Register(TowerDifficultyProfile profile)
    {
        _byId[profile.Id] = profile;
        int idx = _all.FindIndex(p => string.Equals(p.Id, profile.Id, StringComparison.OrdinalIgnoreCase));
        if (idx >= 0)
            _all[idx] = profile;
        else
            _all.Add(profile);
    }

    public static TowerDifficultyProfile GetOrDefault(string id) =>
        _byId.TryGetValue(id, out var profile) ? profile : _all[0];
}

public static class TowerFloorRegistry
{
    private static readonly Dictionary<int, TowerFloorProfile> _floors = new();
    private static readonly List<TowerFloorProfile> _ordered = new();

    public static IReadOnlyList<TowerFloorProfile> All => _ordered;
    public static int FloorCount => _ordered.Count;

    static TowerFloorRegistry()
    {
        RegisterDefaultFloors();
    }

    public static void Register(TowerFloorProfile profile)
    {
        _floors[profile.FloorIndex] = profile;
        _ordered.Clear();
        _ordered.AddRange(_floors.Values);
        _ordered.Sort((a, b) => a.FloorIndex.CompareTo(b.FloorIndex));
    }

    public static bool TryGet(int floorIndex, out TowerFloorProfile? profile) =>
        _floors.TryGetValue(floorIndex, out profile);

    private static void RegisterDefaultFloors()
    {
        string[] names =
        {
            "THE ASHEN THRESHOLD",
            "GALLERY OF SEVERED VOWS",
            "CRIMSON NAVE",
            "OSSUARY STAIR",
            "CHAPEL OF THE BLEEDING BELL",
            "IRON RELIQUARY",
            "SANCTUM OF THORNED GLASS",
            "SERAPHIC RIFT",
            "APSE OF THE BLACK SUN",
            "THRONE OF THE COVENANT"
        };

        for (int i = 1; i <= 10; i++)
        {
            bool isTopFloor = i == 10;
            bool isMidBossFloor = i % 2 == 0 && !isTopFloor;

            Register(new TowerFloorProfile
            {
                FloorIndex = i,
                CodeName = names[i - 1],
                TimeLimitTicks = (isTopFloor ? 120 : (isMidBossFloor ? 95 : 75)) * 60,
                EnemyPool = new[]
                {
                    new TowerEnemyEntry(NPCID.PossessedArmor, 1.2f, MinWave: 1),
                    new TowerEnemyEntry(NPCID.Wraith, 1.0f, MinWave: 1),
                    new TowerEnemyEntry(NPCID.BoneLee, 0.8f, MinWave: 2, CanBeElite: true),
                    new TowerEnemyEntry(NPCID.Paladin, 0.45f, MinWave: 2, CanBeElite: true)
                },
                MobDensityMultiplier = 1.0f + (i - 1) * 0.08f,
                BaseMobsPerWave = 5 + i / 2,
                MaxConcurrentMobs = 10 + i / 2,
                WaveCount = isTopFloor ? 1 : (i >= 6 ? 3 : 2),
                MobDamageMultiplier = 1.0f + (i - 1) * 0.06f,
                MobHealthMultiplier = 1.0f + (i - 1) * 0.14f,
                MobSpeedMultiplier = 1.0f + (i - 1) * 0.025f,
                MagicAffixChance = Math.Min(0.65f, 0.20f + i * 0.04f),
                RareAffixChance = Math.Min(0.35f, 0.04f + i * 0.025f),
                FloorBossNpcType = isTopFloor ? NPCID.CultistBoss : (isMidBossFloor ? NPCID.SkeletronPrime : null),
                BossHealthMultiplier = 1.15f + i * 0.12f,
                BossDamageMultiplier = 1.05f + i * 0.04f,
                ArchetypeId = "LinearGauntlet",
                HasSanctumAltar = i is 2 or 4 or 6 or 8,
                ChestSpawnChance = i % 2 == 1 ? 0.85f : 0.45f,
                ChestLootTier = 1 + (i - 1) / 3,
                SpikeDamagePercent = 0.16f + i * 0.01f,
                AmbientDistortion = i >= 7
                    ? new ScreenDistortionProfile(Desaturate: 0.12f + (i - 7) * 0.06f, EdgeDepth: 0.18f, BlindspotIntensity: 0.15f + (i - 7) * 0.07f)
                    : new ScreenDistortionProfile(EdgeDepth: 0.08f)
            });
        }
    }
}
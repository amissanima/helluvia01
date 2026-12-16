#nullable enable
using System;
using Microsoft.Xna.Framework;

namespace helluvia01.Content.NPCs.Bosses.MestarienMestari;

/// <summary>
/// Базовые параметры баланса и таймингов Mestarien Mestari под сборку Calamity / Infernum / Eternity.
/// </summary>
public sealed record GrandMasterBalanceProfile
{
    public int BaseMaxLife { get; init; } = 320_000;
    public int BaseDefense { get; init; } = 42;
    public int BaseContactDamage { get; init; } = 95;
    public int BaseProjectileDamage { get; init; } = 110;

    // Снижение входящего урона, пока жива хотя бы одна защитная Death Orb (канон Noita)
    public float WardDamageMultiplier { get; init; } = 0.02f; // 98% DR
    public int BaseWardRebuildTicks { get; init; } = 1200;    // 20 секунд

    // Пороги фаз
    public float Phase2HealthRatio { get; init; } = 0.70f;
    public float Phase2EndHealthRatio { get; init; } = 0.40f;
    public float DesperateHealthRatio { get; init; } = 0.15f;

    // Длительности ключевых механик (в тиках)
    public int IntroDurationTicks { get; init; } = 210;       // 3.5 сек
    public int HexClosingTicks { get; init; } = 120;          // 2.0 сек на выход рывком
    public int HexDebuffDurationTicks { get; init; } = 360;   // 6.0 сек смертельного проклятия
    public int DesperateDurationTicks { get; init; } = 1320;  // 22.0 сек базовой Desperate-фазы
    public int TrueApotheosisTicks { get; init; } = 600;      // +10.0 сек при 11+ Orbs

    public static GrandMasterBalanceProfile Default { get; } = new();
}

/// <summary>
/// Профиль порогового скейла босса от количества открытых Axiom Orbs у игрока.
/// </summary>
public sealed record GrandMasterOrbScaleProfile
{
    public int OrbCount { get; init; }
    public float HealthMultiplier { get; init; }
    public float ProjectileSpeedMultiplier { get; init; }
    public float CooldownMultiplier { get; init; }
    public int DeathOrbCount { get; init; }
    public int BloodOrbCount { get; init; }
    public int WardRebuildTicks { get; init; }
    public float HexRadiusMultiplier { get; init; }
    public bool ReversesOrbDirection { get; init; }
    public bool UnlocksPrismNodes { get; init; }       // 2+ Orbs
    public bool UnlocksCrimsonDeluge { get; init; }    // 4+ Orbs
    public bool UnlocksSunkenConclave { get; init; }   // 6+ Orbs (дополнительная фаза на 35% HP)
    public bool UnlocksRecursiveDivide { get; init; }  // 8+ Orbs (расширение ульты)
    public bool UnlocksSaltApotheosis { get; init; }   // 11+ Orbs (истинный финал Desperate-фазы)
    // Фаза 3: скейл новых атак от количества Axiom Orbs
    public int CornerBlackHoleFanCount => 3 + OrbCount; // 8 (+1 за каждый Axiom)

    // Умеренный скейл скорости вертикальных лазеров (от 0.85x на 0 Axiom до 1.32x на 12 Axiom)
    public float SweepingLaserSpeedMultiplier => MathHelper.Lerp(0.85f, 1.32f, Math.Clamp(OrbCount / 12f, 0f, 1f));

    // Радиус безопасного круга: от 116px на 0 Axiom до 34px на 12 Axiom (~хитбокс игрока + 10px)
    public float ArbiterSafeCircleRadius => MathHelper.Lerp(116f, 34f, Math.Clamp(OrbCount / 12f, 0f, 1f));

    // Интервал выброса баллистических игл из каждой нижней чёрной дыры (в тиках)
    public int BallisticRainIntervalTicks => Math.Max(4, 8 - OrbCount / 3);

    public int BloodOrbRetaliationCount => OrbCount switch
    {
        < 4  => 1, // 0..3 Axiom — одиночный ответный выстрел
        < 8  => 3, // 4..7 Axiom — узкий веер
        < 11 => 5, // 8..10 Axiom — широкий веер
        _    => 7  // 11+ Axiom — полный веер
    };
    // На 0 Axiom — заметно медленнее (0.0085), на 4 Axiom — ровно старая скорость (0.013), дальше ускоряется
    public float TentacleRingRotationSpeed => OrbCount switch
    {
        <= 4 => MathHelper.Lerp(0.0085f, 0.0130f, OrbCount / 4f),
        _    => MathHelper.Lerp(0.0130f, 0.0215f, Math.Clamp((OrbCount - 4) / 8f, 0f, 1f))
    };

    public static GrandMasterOrbScaleProfile FromOrbCount(int orbCount)
    {
        
        int orbs = Math.Max(0, orbCount);
        

        float hpMult = orbs switch
        {
            0 => 1.00f,
            <= 3 => 1.00f + orbs * 0.10f,
            <= 7 => 1.30f + (orbs - 3) * 0.135f,
            <= 10 => 1.84f + (orbs - 7) * 0.14f,
            _ => 2.65f
        };

        float speedMult = orbs switch
        {
            0 => 1.00f,
            <= 3 => 1.04f,
            <= 7 => 1.08f,
            <= 10 => 1.12f,
            _ => 1.16f
        };

        float cdMult = orbs switch
        {
            0 => 1.00f,
            <= 3 => 0.96f,
            <= 7 => 0.90f,
            <= 10 => 0.85f,
            _ => 0.80f
        };

        int pairCount = orbs switch
        {
            <= 3 => 4,
            <= 7 => 5,
            _ => 6
        };

        return new GrandMasterOrbScaleProfile
        {
            OrbCount = orbs,
            HealthMultiplier = hpMult,
            ProjectileSpeedMultiplier = speedMult,
            CooldownMultiplier = cdMult,
            DeathOrbCount = pairCount,
            BloodOrbCount = pairCount,
            WardRebuildTicks = orbs >= 8 ? 900 : 1200,
            HexRadiusMultiplier = orbs >= 4 ? 0.90f : 1.00f,
            ReversesOrbDirection = orbs >= 1,
            UnlocksPrismNodes = orbs >= 2,
            UnlocksCrimsonDeluge = orbs >= 4,
            UnlocksSunkenConclave = orbs >= 6,
            UnlocksRecursiveDivide = orbs >= 8,
            UnlocksSaltApotheosis = orbs >= 11
        };
        
    }
}

/// <summary>
/// Визуальная палитра и параметры рендера босса под эстетику helluvia01.
/// </summary>
public sealed record GrandMasterVisualProfile
{
    public Color ObsidianShadow { get; init; } = new(10, 2, 6);
    public Color ArterialCrimson { get; init; } = new(195, 18, 48);
    public Color ScarletEmission { get; init; } = new(245, 22, 58);
    public Color MoltenGold { get; init; } = new(255, 205, 70);
    public Color SeraphicAzure { get; init; } = new(115, 235, 255);
    public Color BlindingCore { get; init; } = new(255, 252, 250);
    public Color HexViolet { get; init; } = new(155, 45, 225);

    public int FrameWidth { get; init; } = 112;
    public int FrameHeight { get; init; } = 144;
    public int TotalFrames { get; init; } = 12;
    public float DrawScale { get; init; } = 2.0f;

    public static GrandMasterVisualProfile Default { get; } = new();
}

/// <summary>
/// Модификаторы поведения босса при считывании пактов/перков игрока.
/// </summary>
public sealed record GrandMasterCovenantState
{
    public bool HasXaephsMirror { get; init; }
    public bool HasLucifashCarnage { get; init; }
    public bool HasHereticOrFourfold { get; init; }
    public bool HasAngelicPerk { get; init; }
    public bool HasDiabolicalPerk { get; init; }
    public bool HasGlassCannon { get; init; }

    public float OrbitalSpeedBonus => HasLucifashCarnage ? 1.25f : 1.00f;
    public float PlayerMobilityBonus => HasHereticOrFourfold ? 0.15f : 0.00f;
}
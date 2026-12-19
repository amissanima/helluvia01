#nullable enable
using System;
using Microsoft.Xna.Framework;
using helluvia01.Content.Particles;

namespace helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss;

/// <summary>
/// Баланс, пороги фаз и тайминги MinaTheWitchBoss (по образцу GrandMasterBalanceProfile).
/// </summary>
public sealed record MinaBalanceProfile
{
    public int BaseMaxLife { get; init; } = 280_000;
    public int BaseDefense { get; init; } = 38;
    public int BaseContactDamage { get; init; } = 90;
    public int BasePalmStrikeDamage { get; init; } = 135;
    public int BaseProjectileDamage { get; init; } = 105;

    // Снижение урона, пока жива хотя бы одна защитная сфера амулета
    public float WardDamageMultiplier { get; init; } = 0.40f; // 60% DR для базового теста (потом подкрути под разрушаемые сферы)
    public int BaseWardRebuildTicks { get; init; } = 1080; // 18 секунд

    // Пороги фаз
    public float Phase2HealthRatio { get; init; } = 0.70f;
    public float Phase25HealthRatio { get; init; } = 0.35f;
    public float DesperateHealthRatio { get; init; } = 0.15f;

    // Длительности кинематографичных состояний (в тиках)
    public int IntroDurationTicks { get; init; } = 200;
    public int MeditationHellDurationTicks { get; init; } = 420; // 7.0 сек ада вокруг позы медитации
    public int MiniMeditationTicks { get; init; } = 210;
    public int Phase25SchismTicks { get; init; } = 340;
    public int DesperateDurationTicks { get; init; } = 960; // 16.0 сек финала
    public int TrueApotheosisTicks { get; init; } = 480;    // +8.0 сек при 11+ Axiom Orbs

    public bool EnablePolymorphBolt { get; init; } = true;

    public static MinaBalanceProfile Default { get; } = new();
}

/// <summary>
/// Скейл босса от количества открытых Axiom Orbs у игрока (AxiomOrbPlayer).
/// </summary>
public sealed record MinaOrbScaleProfile
{
    public int OrbCount { get; init; }
    public float HealthMultiplier { get; init; }
    public float ProjectileSpeedMultiplier { get; init; }
    public float CooldownMultiplier { get; init; }
    public int AmuletWardCount { get; init; }
    public int PalmComboCount { get; init; }
    public int SparkFanCount { get; init; }
    public int WardRebuildTicks { get; init; }

    public bool UnlocksAxiomPrismNodes { get; init; }   // 2+ Orbs: треугольник лазеров из узлов Axiom
    public bool UnlocksOmegaSawblades { get; init; }    // 4+ Orbs: орбитальные пилы Noita
    public bool UnlocksAxiomSchism { get; init; }       // 6+ Orbs: доп. фаза на 35% HP
    public bool UnlocksRecursiveSplit { get; init; }    // 8+ Orbs: деление звёзд и двойные чёрные дыры
    public bool UnlocksSampoApotheosis { get; init; }   // 11+ Orbs: истинный финал Desperate

    public float DashSpeedMultiplier => MathHelper.Lerp(1.00f, 1.32f, Math.Clamp(OrbCount / 12f, 0f, 1f));
    public float MeditationHazardDensity => MathHelper.Lerp(1.00f, 1.70f, Math.Clamp(OrbCount / 12f, 0f, 1f));

    public static MinaOrbScaleProfile FromOrbCount(int orbCount)
    {
        int orbs = Math.Max(0, orbCount);

        float hpMult = orbs switch
        {
            0 => 1.00f,
            <= 3 => 1.00f + orbs * 0.10f,
            <= 7 => 1.30f + (orbs - 3) * 0.13f,
            <= 10 => 1.82f + (orbs - 7) * 0.14f,
            _ => 2.55f
        };

        float speedMult = orbs switch
        {
            0 => 1.00f,
            <= 3 => 1.05f,
            <= 7 => 1.10f,
            <= 10 => 1.15f,
            _ => 1.20f
        };

        float cdMult = orbs switch
        {
            0 => 1.00f,
            <= 3 => 0.95f,
            <= 7 => 0.88f,
            <= 10 => 0.82f,
            _ => 0.76f
        };

        return new MinaOrbScaleProfile
        {
            OrbCount = orbs,
            HealthMultiplier = hpMult,
            ProjectileSpeedMultiplier = speedMult,
            CooldownMultiplier = cdMult,
            AmuletWardCount = orbs switch { <= 3 => 3, <= 7 => 4, _ => 5 },
            PalmComboCount = orbs switch { <= 3 => 2, <= 9 => 3, _ => 4 },
            SparkFanCount = 6 + Math.Min(orbs, 12) / 2,
            WardRebuildTicks = orbs >= 8 ? 840 : 1080,
            UnlocksAxiomPrismNodes = orbs >= 2,
            UnlocksOmegaSawblades = orbs >= 4,
            UnlocksAxiomSchism = orbs >= 6,
            UnlocksRecursiveSplit = orbs >= 8,
            UnlocksSampoApotheosis = orbs >= 11
        };
    }
}

/// <summary>
/// Настройки 4×4 спрайтшита (16 кадров, все смотрят ВЛЕВО):
/// Ряд 0 (0..3):  Полёт / парение (Hover)
/// Ряд 1 (4..7):  Резкий рывок (Windup -> Launch -> Cruise -> Brake)
/// Ряд 2 (8..11): Рывок с ударом ладонью (Windup -> Charge -> PeakStrike -> Recover)
/// Ряд 3 (12..15): Поза медитации / усиления (LotusEnter -> HandsOpen -> SurgePeak -> Loop)
/// </summary>
public sealed record MinaVisualProfile
{
    public bool UseGrid4x4 { get; init; } = true;
    public int GridColumns { get; init; } = 4;
    public int GridRows { get; init; } = 4;

    // Автоматически подгоняет любой размер PNG (256/512/1024px) к нужной высоте босса в пикселях мира
    public bool AutoFitTargetHeight { get; init; } = true;
    public float TargetWorldHeightPx { get; init; } = 128f;
    public float FixedDrawScale { get; init; } = 1.6f;

    // Нормализованные якоря внутри ОДНОГО кадра (0..1) для лево-ориентированного спрайта
    public Vector2 EyeLeftNormalized { get; init; } = new(0.45f, 0.43f);
    public Vector2 EyeRightNormalized { get; init; } = new(0.55f, 0.43f);
    public Vector2 AmuletNormalized { get; init; } = new(0.50f, 0.62f);
    public Vector2 StrikePalmNormalized { get; init; } = new(0.24f, 0.54f);

    public EffectDrawing.MinaBossPalette Palette { get; init; } = EffectDrawing.MinaBossPalette.Default;

    public static MinaVisualProfile Default { get; } = new();
}

/// <summary>
/// Модификаторы от пактов/перков игрока (по аналогии с GrandMasterCovenantState).
/// </summary>
public sealed record MinaCovenantState
{
    public bool HasXaephsMirror { get; init; }
    public bool HasLucifashCarnage { get; init; }
    public bool HasHereticOrFourfold { get; init; }
    public bool HasAngelicPerk { get; init; }
    public bool HasGlassCannon { get; init; }
    public string? DetectedNoitaPerk { get; init; }

    public float OrbitalSpeedBonus => HasLucifashCarnage ? 1.22f : 1.00f;
}

#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using helluvia01.Content.Mechanics.Perks;

namespace helluvia01.Content.Mechanics.Righteousness;

/// <summary>
/// Симметричные фазы шкалы от -100 (Anathema) до +100 (Exalted).
/// Отрицательные значения — ранг Корапта, положительные — ранг Праведности.
/// </summary>
public enum AlignmentPhase : sbyte
{
    Anathema = -4,      // -100 .. -95
    Apostate = -3,      // -94 .. -70
    Heretic = -2,       // -69 .. -40
    Tainted = -1,       // -39 .. -15
    Unmarked = 0,       // -14 .. +14
    Devout = 1,         // +15 .. +39
    Consecrated = 2,    // +40 .. +69
    Sanctified = 3,     // +70 .. +94
    Exalted = 4         // +95 .. +100
}

/// <summary>
/// Единый центр баланса шкалы. Все числа правятся здесь без поиска по коду.
/// </summary>
public static class RighteousnessConfig
{
    public const float MinValue = -100f;
    public const float MaxValue = 100f;

    /// <summary>Интервал тика накопления шкалы (300 тиков = 5 секунд).</summary>
    public const int DriftIntervalTicks = 300;

    /// <summary>Сколько тиков после удара/атаки оккультным оружием оно считается активным.</summary>
    public const int OccultWeaponActivityWindowTicks = 360;

    /// <summary>Базовые сдвиги шкалы за 1 интервал (5 сек) от редкости перка.</summary>
    public static float GetDefaultPerkDelta(PerkRarity rarity) => rarity switch
    {
        PerkRarity.Profane => -0.08f,     // Почти не влияет, легко перебивается
        PerkRarity.Diabolical => -0.18f,  // "Чистая сделка", слабый дрейф
        PerkRarity.Ascendant => -0.45f,   // Умеренный сдвиг
        PerkRarity.Cataclysmic => -1.25f, // Плотно: 2 перка тяжело перебить, ведут в Anathema
        PerkRarity.Angelic => +0.95f,     // Стабильно даёт праведность
        _ => 0f
    };

    /// <summary>Доп. сдвиг в корапт за интервал при активном использовании оккультного оружия.</summary>
    public const float ActiveOccultWeaponDelta = -0.35f;

    /// <summary>
    /// Сдвиг в корапт за 1 интервал (5 сек) при ношении/использовании вещей с Корраптом 1-го уровня (Tainted).
    /// Вещи 1-го уровня можно свободно носить и использовать — вместо пожирания они начисляют очки коррапта!
    /// </summary>
    public const float Tier1CorruptItemDelta = -0.65f;

    /// <summary>Небольшое мгновенное начисление коррапта при активном использовании оружия 1-го уровня (не чаще раза в 1.5 сек).</summary>
    public const float Tier1CorruptUseImpulse = -0.18f;

    /// <summary>Потолок суммарного дрейфа от вещей 1-го уровня за 1 интервал (если надето сразу несколько).</summary>
    public const float MaxTier1CorruptIntervalDelta = -1.95f;

    /// <summary>Вещи с 1-м уровнем коррапта (Tainted) можно носить и использовать — они не убивают, а начисляют коррапт-поинты.</summary>
    public static bool IsWearableCorruptionGate(AlignmentPhase requiredCorruptPhase) =>
        requiredCorruptPhase == AlignmentPhase.Tainted;

    // Потолки геймплейных модификаторов
    public const float MaxCorruptPriceMultiplier = 2.00f;    // До 2x цен на Anathema
    public const float MinRighteousPriceMultiplier = 0.75f;  // До -25% скидки на Exalted

    public const float MaxCorruptHealPenalty = 0.18f;        // До -18% хила от зелий на Anathema
    public const float MaxRighteousHealBonus = 0.18f;        // До +18% хила от зелий на Exalted

    public const float MaxCorruptSpawnRateBoost = 0.65f;     // До +65% скорости спавна мобов
    public const float MaxRighteousSpawnRateCut = 0.25f;     // До -25% скорости спавна мобов

    public const float MaxCorruptEnemyLifeBonus = 0.22f;     // До +22% HP не-боссов
    public const float MaxCorruptEnemyDamageBonus = 0.15f;   // До +15% урона не-боссов
    public const float MaxRighteousEnemyLifeCut = 0.12f;     // До -12% HP не-боссов
    public const float MaxRighteousEnemyDamageCut = 0.10f;   // До -10% урона не-боссов

    // Риск/награда: тёмный бонус и святая ясность зрения
    public const float ApostateOccultDamageBonus = 0.06f;    // +6% Occult урона на Apostate
    public const float AnathemaOccultDamageBonus = 0.12f;    // +12% Occult урона на Anathema
    public const float MaxRighteousDistortionCut = 0.22f;    // До -22% визуальных искажений на Exalted

    /// <summary>Минимальная фаза святости для прямого входа в Subworld праведников.</summary>
    public const AlignmentPhase DirectSanctuaryAccessPhase = AlignmentPhase.Sanctified;

    public static AlignmentPhase EvaluatePhase(float value) => value switch
    {
        <= -95f => AlignmentPhase.Anathema,
        <= -70f => AlignmentPhase.Apostate,
        <= -40f => AlignmentPhase.Heretic,
        <= -15f => AlignmentPhase.Tainted,
        < 15f => AlignmentPhase.Unmarked,
        < 40f => AlignmentPhase.Devout,
        < 70f => AlignmentPhase.Consecrated,
        < 95f => AlignmentPhase.Sanctified,
        _ => AlignmentPhase.Exalted
    };

    public static string GetPhaseDisplayName(AlignmentPhase phase) => phase switch
    {
        AlignmentPhase.Anathema => "Anathema",
        AlignmentPhase.Apostate => "Apostate",
        AlignmentPhase.Heretic => "Heretic",
        AlignmentPhase.Tainted => "Tainted",
        AlignmentPhase.Unmarked => "Unmarked",
        AlignmentPhase.Devout => "Devout",
        AlignmentPhase.Consecrated => "Consecrated",
        AlignmentPhase.Sanctified => "Sanctified",
        AlignmentPhase.Exalted => "Exalted",
        _ => "Unmarked"
    };

    public static Color GetPhaseColor(AlignmentPhase phase) => phase switch
    {
        AlignmentPhase.Anathema => new Color(235, 24, 58),
        AlignmentPhase.Apostate => new Color(210, 48, 72),
        AlignmentPhase.Heretic => new Color(188, 72, 86),
        AlignmentPhase.Tainted => new Color(166, 98, 108),
        AlignmentPhase.Unmarked => new Color(190, 186, 196),
        AlignmentPhase.Devout => new Color(152, 214, 242),
        AlignmentPhase.Consecrated => new Color(122, 224, 255),
        AlignmentPhase.Sanctified => new Color(160, 238, 255),
        AlignmentPhase.Exalted => new Color(255, 232, 148),
        _ => Color.White
    };
}

// =========================================================================
// КОНТРАКТЫ РАСШИРЕНИЯ ПОД БУДУЩИЙ КОНТЕНТ
// =========================================================================

/// <summary>
/// Реализуй на любом ModItem (оружие, броня или аксессуар), чтобы привязать его к рангу Корапта.
/// - Для 1-го уровня (AlignmentPhase.Tainted): предмет МОЖНО носить и использовать без убийства —
///   он активно начисляет игроку коррапт-поинты.
/// - Для 2+ уровней (Heretic, Apostate, Anathema): при попытке использовать/надеть без нужного ранга
///   предмет сожрёт (убьёт) игрока.
/// </summary>
public interface ICorruptionGatedItem
{
    AlignmentPhase RequiredCorruptionPhase { get; }
    string? DevourDeathReason(Player player) => null;
    void OnDevourPlayer(Player player) { }
    /// <summary>Опциональный множитель начисления коррапта для вещей 1-го уровня (по умолчанию 1.0f).</summary>
    float Tier1CorruptionRateMultiplier => 1.0f;
}

/// <summary>
/// Реализуй на осквернённом оружии/артефакте, который можно сдать в локации праведников (Subworld)
/// для повышения праведности и открытия ангельских наград.
/// </summary>
public interface ISanctuaryOfferingItem
{
    float RighteousnessGain { get; }
    int OfferingTier { get; }
}

/// <summary>
/// Реализуй на ModNPC праведников, с которыми могут взаимодействовать только праведные игроки.
/// </summary>
public interface IRighteousnessGatedNPC
{
    AlignmentPhase MinRequiredPhase { get; }
    string GetRejectionDialogue(Player player, AlignmentPhase currentPhase);
}

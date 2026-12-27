#nullable enable
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using helluvia01.Content.Mechanics.StarVessel;
using helluvia01.Content.Particles;

namespace helluvia01.Content.NPCs.Bosses.SapphireArbiter.Attacks;

/// <summary>
/// Единый хелпер для парируемых снарядов босса:
///  - ColorMode 2 = Золотой парируемый снаряд (+1 шкала, контратака по боссу);
///  - ColorMode 3 = Зелёный хилящий парируемый снаряд (на 40% медленнее -> 0.60x, восстанавливает 8% MaxHP!).
/// Жёсткий лимит: не более 1–2 хилящих снарядов за всю атаку (в фазах без снарядов не появляется).
/// </summary>
internal static class AxiomNeedleParryHelper
{
    public const byte ColorModePrimary   = 0;
    public const byte ColorModeSecondary = 1;
    public const byte ColorModeParryGold = 2;
    public const byte ColorModeParryHeal = 3;

    public const float HealSpeedMult   = 0.60f; // На 40% медленнее обычного снаряда
    public const float HealGravityMult = 0.36f; // 0.60^2 — сохраняет точную геометрию баллистической дуги
    public const float HealMaxHpRatio  = 0.08f; // Восстанавливает ровно 8% MaxHP игрока

    public static bool IsParryableMode(byte colorMode) =>
        colorMode is ColorModeParryGold or ColorModeParryHeal;

    /// <summary>
    /// Превращает парируемый снаряд в зелёный хилящий, строго соблюдая лимит (1–2 раза за атаку).
    /// </summary>
    public static byte RollParryMode(ref int parryIssuedCounter, ref int healsSpawnedThisAttack, int maxHealsPerAttack = 2, int healEvery = 4)
    {
        parryIssuedCounter++;
        if (healsSpawnedThisAttack < maxHealsPerAttack && (parryIssuedCounter % healEvery) == 2)
        {
            healsSpawnedThisAttack++;
            return ColorModeParryHeal;
        }
        return ColorModeParryGold;
    }

    public static StarParryResult CreateParryResult(byte colorMode, Vector2 impactPos, float damageScale = 1.0f)
    {
        bool isHeal = colorMode == ColorModeParryHeal;
        return new StarParryResult(
            Consumed: true,
            ImpactWorldPos: impactPos,
            GaugeGain: 1,
            DamageScale: isHeal ? damageScale * 0.75f : damageScale,
            HealMaxHpRatio: isHeal ? HealMaxHpRatio : 0f
        );
    }

    public static void DrawParryMarker(SpriteBatch sb, byte colorMode, Vector2 worldCenter, float alpha = 1f)
    {
        if (colorMode == ColorModeParryHeal)
            EffectDrawing.DrawHealParryNeedleMarker(sb, worldCenter, alpha);
        else if (colorMode == ColorModeParryGold)
            EffectDrawing.DrawParrySpikeMarker(sb, worldCenter, alpha);
    }
}

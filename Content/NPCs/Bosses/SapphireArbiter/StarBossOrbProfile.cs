#nullable enable
using System;
using Terraria;
using helluvia01.Content.Mechanics.Orbs;

namespace helluvia01.Content.NPCs.Bosses.SapphireArbiter;

/// <summary>
/// Скейлинг босса от собранных Axiom Orbs (скорость, плотность прожектайлов и Z-темп).
/// Базовое требование к открытию босса — 30 парирований.
/// </summary>
public readonly record struct StarBossOrbProfile(
    int OrbCount,
    float ProjectileSpeedMult,
    int BonusProjectileCount,
    float DepthApproachSpeedMult,
    float AttackCadenceMult,
    int ParryTargetCount,
    bool EnableEnhancedPatterns
)
{
    public static StarBossOrbProfile FromPlayer(Player player)
    {
        int orbs = player.TryGetModPlayer(out AxiomOrbPlayer orbPlayer)
            ? orbPlayer.OrbCount
            : 0;
        return FromOrbCount(orbs);
    }

    public static StarBossOrbProfile FromOrbCount(int rawCount)
    {
        int orbs = Math.Clamp(rawCount, 0, AxiomOrbPlayer.MaxSupportedOrbs);
        float t = Math.Clamp(orbs / 11f, 0f, 1f);

        return new StarBossOrbProfile(
            OrbCount: orbs,
            ProjectileSpeedMult: 1f + t * 0.34f,
            BonusProjectileCount: orbs / 3,
            DepthApproachSpeedMult: 1f + t * 0.32f,
            AttackCadenceMult: 1f - t * 0.20f,
            ParryTargetCount: 30, // Чётко 30 парирований для открытия босса
            EnableEnhancedPatterns: orbs >= 4
        );
    }
}

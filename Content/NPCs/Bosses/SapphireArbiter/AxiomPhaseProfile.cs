#nullable enable
using System;

namespace helluvia01.Content.NPCs.Bosses.SapphireArbiter;

public enum AxiomBossPhase : byte
{
    Phase1 = 1,
    Phase2 = 2,
    Phase3 = 3
}

/// <summary>
/// Параметры фаз босса (Фаза 1: 100–65% HP, Фаза 2: 65–30% HP, Фаза 3: &lt;30% HP).
/// Позволяет cleanly масштабировать все атаки и добавлять фазовые паттерны без костылей.
/// </summary>
public readonly record struct AxiomPhaseTuning(
    AxiomBossPhase Phase,
    float SpeedMult,
    float DensityMult,
    float GapTightnessMult,
    int IntermissionTicks
)
{
    public static AxiomBossPhase ResolvePhase(float hpRatio)
    {
        if (hpRatio <= 0.30f) return AxiomBossPhase.Phase3;
        if (hpRatio <= 0.65f) return AxiomBossPhase.Phase2;
        return AxiomBossPhase.Phase1;
    }

    public static AxiomPhaseTuning FromPhase(AxiomBossPhase phase) => phase switch
    {
        AxiomBossPhase.Phase2 => new(
            Phase: AxiomBossPhase.Phase2,
            SpeedMult: 1.09f,
            DensityMult: 1.14f,
            GapTightnessMult: 0.95f,
            IntermissionTicks: 85
        ),
        AxiomBossPhase.Phase3 => new(
            Phase: AxiomBossPhase.Phase3,
            SpeedMult: 1.18f,
            DensityMult: 1.26f,
            GapTightnessMult: 0.90f,
            IntermissionTicks: 70
        ),
        _ => new(
            Phase: AxiomBossPhase.Phase1,
            SpeedMult: 1.00f,
            DensityMult: 1.00f,
            GapTightnessMult: 1.00f,
            IntermissionTicks: 100
        )
    };
}

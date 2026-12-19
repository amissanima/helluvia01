using System;
using System.Collections.Generic;

namespace helluvia01.Content.Mechanics.TinkerWands.Engine;

internal readonly record struct WandGearStats(bool Ordered, bool Fuse, bool Lens, bool Converter, int Mana)
{
    public const int ConversionCost = 12;
    public int GetManaCost(bool damaging) => Converter && damaging && Mana >= ConversionCost ? ConversionCost : 0;

    internal long ApplyCycle(long ticks, long castDelay, bool orderedReload) =>
        Ordered && orderedReload ? Math.Max(castDelay, ticks * 75 / 100) : ticks;

    internal int ApplyShots(List<CompiledShot> shots)
    {
        if (!Fuse && !Lens && !Converter) return 0;
        int cost = GetManaCost(Converter && shots.Exists(HasDamage));
        Apply(shots, false, cost > 0);
        return cost;
    }

    private static bool HasDamage(CompiledShot shot) => shot.Damage > 0 || shot.TriggerPayload.Exists(HasDamage);

    private void Apply(List<CompiledShot> shots, bool payload, bool converted)
    {
        int lanes = 0;
        if (Fuse && !payload)
            foreach (var shot in shots)
                if (shot.Damage > 0) lanes += shot.BurstCount;

        for (int i = 0; i < shots.Count; i++)
        {
            var shot = shots[i];
            Apply(shot.TriggerPayload, true, converted);
            if (shot.Damage <= 0) continue;
            float scale = (Fuse ? (payload ? 1.25f : lanes >= 2 ? 1.12f : 1f) : 1f) * (converted ? 1.22f : 1f);
            shots[i] = shot with
            {
                Damage = Math.Max(1, (int)Math.Round(shot.Damage * scale)),
                CritChanceBonus = shot.CritChanceBonus + (Lens && payload ? 15 : 0)
            };
        }
    }
}

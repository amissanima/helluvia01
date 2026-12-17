#nullable enable
using System;
using helluvia01.Content.Mechanics.Tower.Profiles;
using Terraria.DataStructures;

namespace helluvia01.Content.Mechanics.Tower.Runtime;

// Pass tower policy through the actual spawn, before GlobalNPC.OnSpawn rolls generic affixes.
internal sealed class TowerEnemySource : EntitySource_WorldEvent
{
    private readonly float _rare;
    private readonly float _magic;

    internal TowerEnemySource(TowerEnemyEntry entry, TowerFloorProfile profile, TowerDifficultyProfile difficulty)
        : base("CrimsonSpire")
    {
        if (!entry.CanBeElite)
            return;
        _rare = Math.Clamp(profile.RareAffixChance + difficulty.BonusRareAffixChance, 0f, 1f);
        _magic = Math.Clamp(profile.MagicAffixChance, 0f, 1f - _rare);
    }

    // One mutually exclusive roll. Rare enemies get two different regular affixes.
    internal int AffixCount(float roll) => roll < _rare ? 2 : roll < _rare + _magic ? 1 : 0;
}

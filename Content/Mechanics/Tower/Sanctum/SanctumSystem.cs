#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Graphics;
using helluvia01.Content.Mechanics.Perks;
using helluvia01.Content.UI;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Tower.Sanctum;

public enum SanctumPolarity : byte
{
    Blessing = 0,
    Curse = 1
}

public abstract class SanctumModifierDefinition : ILoadable
{
    public string Name { get; private set; } = string.Empty;
    public Mod Mod { get; private set; } = null!;

    public virtual string DisplayName => Name;
    public virtual SanctumPolarity Polarity => SanctumPolarity.Blessing;
    public virtual string FlavorQuote => string.Empty;
    public virtual IReadOnlyList<string> EffectLines => Array.Empty<string>();

    public void Load(Mod mod)
    {
        Mod = mod;
        Name = GetType().Name;
        SanctumRegistry.Register(this);
    }

    public virtual void Unload() => SanctumRegistry.Unregister(this);

    public virtual void ModifyPlayerStats(Player player, PerkPlayer perkPlayer) { }
    public virtual void ModifyFloorTimer(ref int floorMaxTicks) { }
    public virtual void ModifyChestLoot(ref float multiplier) { }
    public virtual void ModifySpawnedEnemy(NPC npc) { }
    public virtual void OnEnemyKilled(NPC npc, Player killer) { }
    public virtual void ApplyDistortion(ref ScreenDistortionProfile distortion) { }

    public TooltipProfile BuildTooltipProfile(float cardInnerWidth = 274f)
    {
        bool isBlessing = Polarity == SanctumPolarity.Blessing;
        Color primary = isBlessing ? new Color(255, 205, 70) : new Color(220, 22, 54);
        Color dark = isBlessing ? new Color(68, 32, 8) : new Color(36, 4, 12);
        Color highlight = isBlessing ? new Color(255, 246, 195) : new Color(255, 135, 155);

        var entries = new List<TooltipEntry>(EffectLines.Count + 3);
        entries.Add(new TooltipEntry(
            TooltipEntryKind.AbilityHeader,
            _ => isBlessing ? "SANCTUM BLESSING" : "SANCTUM CURSE",
            primary
        ));

        for (int i = 0; i < EffectLines.Count; i++)
        {
            string line = EffectLines[i];
            entries.Add(new TooltipEntry(TooltipEntryKind.Bullet, _ => line, new Color(245, 236, 222)));
        }

        if (!string.IsNullOrWhiteSpace(FlavorQuote))
        {
            string quote = FlavorQuote;
            entries.Add(new TooltipEntry(TooltipEntryKind.Quote, _ => quote, new Color(165, 150, 160)));
        }

        return new TooltipProfile(
            PrimaryColor: primary,
            DarkColor: dark,
            HighlightColor: highlight,
            UseCustomCard: true,
            ShowDivider: true,
            DividerWidth: cardInnerWidth,
            ShowRuneWatermark: true,
            WatermarkSpinSpeed: isBlessing ? 0.25f : 0.45f,
            ShowCornerFlares: true,
            AbilityCardHighlight: true,
            EmberCount: 12,
            ShowTitleLightning: !isBlessing,
            Entries: entries
        );
    }
}

public static class SanctumRegistry
{
    private static readonly Dictionary<string, SanctumModifierDefinition> _byName = new(StringComparer.Ordinal);
    private static readonly List<SanctumModifierDefinition> _blessings = new();
    private static readonly List<SanctumModifierDefinition> _curses = new();

    public static IReadOnlyList<SanctumModifierDefinition> Blessings => _blessings;
    public static IReadOnlyList<SanctumModifierDefinition> Curses => _curses;

    internal static void Register(SanctumModifierDefinition def)
    {
        if (_byName.ContainsKey(def.Name))
            return;

        _byName[def.Name] = def;
        if (def.Polarity == SanctumPolarity.Blessing)
            _blessings.Add(def);
        else
            _curses.Add(def);
    }

    internal static void Unregister(SanctumModifierDefinition def)
    {
        if (_byName.Remove(def.Name))
        {
            _blessings.Remove(def);
            _curses.Remove(def);
        }
    }

    public static bool TryGet(string name, out SanctumModifierDefinition? def) => _byName.TryGetValue(name, out def);
}

// --- Базовый пул благословений и проклятий (шаблон для дальнейшего расширения) ---

public sealed class HourglassOfAshBlessing : SanctumModifierDefinition
{
    public override string DisplayName => "Hourglass of Ash";
    public override SanctumPolarity Polarity => SanctumPolarity.Blessing;
    public override string FlavorQuote => "\"Even cinders fall slower when the spire holds its breath.\"";
    public override IReadOnlyList<string> EffectLines => new[]
    {
        "Grants +20 seconds to every floor timer.",
        "Increases movement speed by 12% inside the Tower."
    };

    public override void ModifyFloorTimer(ref int floorMaxTicks) => floorMaxTicks += 20 * 60;
    public override void ModifyPlayerStats(Player player, PerkPlayer perkPlayer) => player.moveSpeed += 0.12f;
}

public sealed class CrimsonTitheBlessing : SanctumModifierDefinition
{
    public override string DisplayName => "Crimson Tithe";
    public override SanctumPolarity Polarity => SanctumPolarity.Blessing;
    public override string FlavorQuote => "\"Spill enough blood, and the bells forget to toll.\"";
    public override IReadOnlyList<string> EffectLines => new[]
    {
        "Increases all damage by 18% inside the Tower.",
        "Slaying an enemy restores 1.5 seconds to the floor timer."
    };

    public override void ModifyPlayerStats(Player player, PerkPlayer perkPlayer) =>
        player.GetDamage(DamageClass.Generic) *= 1.18f;

    public override void OnEnemyKilled(NPC npc, Player killer) =>
        Runtime.TowerRunSystem.AddBonusFloorTicks(90);
}

public sealed class SuffocatingTempoCurse : SanctumModifierDefinition
{
    public override string DisplayName => "Suffocating Tempo";
    public override SanctumPolarity Polarity => SanctumPolarity.Curse;
    public override string FlavorQuote => "\"The walls lean inward to listen to your pulse.\"";
    public override IReadOnlyList<string> EffectLines => new[]
    {
        "Reduces every floor timer by 15 seconds.",
        "Narrows peripheral vision with encroaching darkness."
    };

    public override void ModifyFloorTimer(ref int floorMaxTicks) =>
        floorMaxTicks = Math.Max(25 * 60, floorMaxTicks - 15 * 60);

    public override void ApplyDistortion(ref ScreenDistortionProfile distortion)
    {
        var curseFog = new ScreenDistortionProfile(BlindspotIntensity: 0.24f, EdgeDepth: 0.16f);
        distortion = ScreenDistortionProfile.Max(in distortion, in curseFog);
    }
}

public sealed class PyrebornFleshCurse : SanctumModifierDefinition
{
    public override string DisplayName => "Pyreborn Flesh";
    public override SanctumPolarity Polarity => SanctumPolarity.Curse;
    public override string FlavorQuote => "\"Every guardian in this spire burns twice as bright.\"";
    public override IReadOnlyList<string> EffectLines => new[]
    {
        "Tower enemies gain +25% maximum life and +15% damage.",
        "Increases custom chest loot quantity by 35%."
    };

    public override void ModifyChestLoot(ref float multiplier) => multiplier *= 1.35f;

    public override void ModifySpawnedEnemy(NPC npc)
    {
        npc.lifeMax = (int)(npc.lifeMax * 1.25f);
        npc.life = npc.lifeMax;
        npc.damage = (int)(npc.damage * 1.15f);
    }
}

#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Perks;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Опциональный контракт для любого будущего PerkDefinition, который влияет на КД способностей оккультного оружия.
/// Достаточно реализовать этот интерфейс на перке — система автоматически применит множитель ко всем оккультным КД.
/// </summary>
public interface IOccultCooldownModifierPerk
{
    /// <summary>Возвращает множитель КД (например, 0.80f = -20% КД, 1.25f = +25% КД).</summary>
    float ModifyOccultCooldownMultiplier(Player player, Item item, string abilityKey, int stacks);
}

/// <summary>
/// Единая точка расчёта КД оккультного оружия с двойным коннектом к системе перков:
/// 1) Через PerkStatPipeline (ключи "OccultWeapons" / abilityKey, статы "CooldownMultiplier" и "CooldownTicks");
/// 2) Через интерфейс IOccultCooldownModifierPerk на любом активном PerkDefinition игрока.
/// </summary>
public static class OccultWeaponCooldownSystem
{
    public const string GlobalPerkKey = "OccultWeapons";
    public const string CooldownMultiplierStat = "CooldownMultiplier";
    public const string CooldownTicksStat = "CooldownTicks";

    public static int ResolveCooldownTicks(Player player, Item item, int baseTicks, string abilityKey)
    {
        if (baseTicks <= 0)
            return 0;

        float mult = PerkStatPipeline.Resolve(player, GlobalPerkKey, CooldownMultiplierStat, 1f);

        if (!string.IsNullOrEmpty(abilityKey))
            mult = PerkStatPipeline.Resolve(player, abilityKey, CooldownMultiplierStat, mult);

        if (player.TryGetModPlayer(out PerkPlayer perkPlayer))
        {
            foreach (var pair in perkPlayer.ActiveStacks)
            {
                if (pair.Value <= 0)
                    continue;

                if (PerkRegistry.TryGet(pair.Key, out PerkDefinition? perk)
                    && perk is IOccultCooldownModifierPerk modPerk)
                {
                    float factor = modPerk.ModifyOccultCooldownMultiplier(player, item, abilityKey, pair.Value);
                    if (float.IsFinite(factor) && factor > 0.05f)
                        mult *= factor;
                }
            }
        }

        float scaledTicks = baseTicks * Math.Clamp(mult, 0.15f, 4.0f);
        scaledTicks = PerkStatPipeline.Resolve(player, GlobalPerkKey, CooldownTicksStat, scaledTicks);

        int minFloor = Math.Min(baseTicks, Math.Max(12, (int)MathF.Round(baseTicks * 0.15f)));
        return Math.Clamp((int)MathF.Round(scaledTicks), minFloor, baseTicks * 4);
    }
}

/// <summary>
/// Хранит и обновляет активные КД способностей оккультного оружия на игроке.
/// </summary>
public sealed class OccultCooldownPlayer : ModPlayer
{
    private sealed class CooldownEntry
    {
        public int Remaining;
        public int Max;
        public string ReadyLabel = string.Empty;
        public Color ReadyColor = new(255, 198, 92);
        public SoundStyle? ReadySound;
    }

    private readonly Dictionary<string, CooldownEntry> _cooldowns = new(StringComparer.Ordinal);

    public bool IsReady(string key) =>
        !_cooldowns.TryGetValue(key, out CooldownEntry? entry) || entry.Remaining <= 0;

    public int GetRemainingTicks(string key) =>
        _cooldowns.TryGetValue(key, out CooldownEntry? entry) ? Math.Max(0, entry.Remaining) : 0;

    public float GetRemainingRatio(string key) =>
        _cooldowns.TryGetValue(key, out CooldownEntry? entry) && entry.Max > 0
            ? Math.Clamp(entry.Remaining / (float)entry.Max, 0f, 1f)
            : 0f;

    public void StartCooldown(
        string key,
        int ticks,
        string? readyLabel = null,
        Color? readyColor = null,
        SoundStyle? readySound = null)
    {
        if (ticks <= 0)
            return;

        if (!_cooldowns.TryGetValue(key, out CooldownEntry? entry))
        {
            entry = new CooldownEntry();
            _cooldowns[key] = entry;
        }

        entry.Remaining = ticks;
        entry.Max = ticks;
        entry.ReadyLabel = readyLabel ?? string.Empty;
        entry.ReadyColor = readyColor ?? new Color(255, 198, 92);
        entry.ReadySound = readySound;
    }

    public override void OnEnterWorld()
    {
        foreach (CooldownEntry entry in _cooldowns.Values)
            entry.Remaining = 0;
    }

    public override void UpdateDead()
    {
        foreach (CooldownEntry entry in _cooldowns.Values)
            entry.Remaining = 0;
    }

    public override void ResetEffects()
    {
        if (_cooldowns.Count == 0)
            return;

        foreach (CooldownEntry entry in _cooldowns.Values)
        {
            if (entry.Remaining <= 0)
                continue;

            entry.Remaining--;
            if (entry.Remaining == 0 && Player.whoAmI == Main.myPlayer && !Main.dedServ)
            {
                SoundStyle sfx = entry.ReadySound ?? (SoundID.MaxMana with { Pitch = 0.25f, Volume = 0.60f });
                SoundEngine.PlaySound(sfx, Player.Center);

                if (!string.IsNullOrEmpty(entry.ReadyLabel))
                    CombatText.NewText(Player.Hitbox, entry.ReadyColor, $"{entry.ReadyLabel} Ready", dramatic: false);
            }
        }
    }
}

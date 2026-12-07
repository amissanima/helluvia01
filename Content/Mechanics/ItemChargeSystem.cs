#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Items;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;

namespace helluvia01.Content.Mechanics;

/// Настройки системы зарядов для любого предмета или способности.
public sealed record ItemChargesProfile(
    int MaxCharges = 3,
    int RechargeTicks = 15 * 60,        // Время восстановления 1 заряда в тиках (60 тиков = 1 сек)
    int UseCooldownTicks = 4 * 60,      // Минимальная задержка между последовательными применениями
    string? PoolKey = null,             // null = индивидуальные заряды для этого предмета; одинаковый ключ = общий пул
    bool RechargeAllAtOnce = false,     // true = восстанавливает сразу все заряды по истечении таймера
    bool RefillOnEnterWorld = true,
    string? ReadyLabel = null,          // Текст всплывающего уведомления (null = название предмета)
    Color? ReadyColor = null,
    SoundStyle? ReadySound = null
)
{
    public string ResolveKey(Item item) =>
        !string.IsNullOrEmpty(PoolKey) ? PoolKey : (item.ModItem?.FullName ?? $"Terraria:{item.type}");
}

public sealed class ChargePoolState
{
    public ItemChargesProfile Profile;
    public int Charges;
    public int RechargeTimer;
    public int CooldownTimer;
    public string FallbackName;

    public ChargePoolState(ItemChargesProfile profile, string fallbackName)
    {
        Profile = profile;
        FallbackName = fallbackName;
        Charges = Math.Max(1, profile.MaxCharges);
    }

    public bool CanUse => Charges > 0 && CooldownTimer <= 0;
    public float RechargeProgress => Profile.RechargeTicks > 0
        ? Math.Clamp(RechargeTimer / (float)Profile.RechargeTicks, 0f, 1f)
        : 1f;
}

public sealed class ItemChargePlayer : ModPlayer
{
    private readonly Dictionary<string, ChargePoolState> _pools = new(StringComparer.Ordinal);

    public ChargePoolState GetOrCreateState(Item item, ItemChargesProfile profile)
    {
        string key = profile.ResolveKey(item);
        if (!_pools.TryGetValue(key, out var state))
        {
            state = new ChargePoolState(profile, item.Name);
            _pools.Add(key, state);
        }
        else
        {
            state.Profile = profile;
            if (!string.IsNullOrEmpty(item.Name))
                state.FallbackName = item.Name;
        }

        return state;
    }

    public bool CanUse(Item item, ItemChargesProfile profile) =>
        GetOrCreateState(item, profile).CanUse;

    public bool TryConsume(Item item, ItemChargesProfile profile)
    {
        var state = GetOrCreateState(item, profile);
        if (!state.CanUse)
            return false;

        state.Charges--;
        state.CooldownTimer = Math.Max(0, profile.UseCooldownTicks);
        return true;
    }

    public void RestoreCharges(Item item, ItemChargesProfile profile, int amount = 1)
    {
        var state = GetOrCreateState(item, profile);
        state.Charges = Math.Clamp(state.Charges + amount, 0, Math.Max(1, profile.MaxCharges));
        if (state.Charges >= profile.MaxCharges)
            state.RechargeTimer = 0;
    }

    public override void OnEnterWorld()
    {
        foreach (var state in _pools.Values)
        {
            if (state.Profile.RefillOnEnterWorld)
            {
                state.Charges = Math.Max(1, state.Profile.MaxCharges);
                state.RechargeTimer = 0;
                state.CooldownTimer = 0;
            }
        }
    }

    public override void ResetEffects()
    {
        if (_pools.Count == 0)
            return;

        foreach (var state in _pools.Values)
        {
            var cfg = state.Profile;
            int max = Math.Max(1, cfg.MaxCharges);

            if (state.CooldownTimer > 0)
                state.CooldownTimer--;

            if (state.Charges < max)
            {
                state.RechargeTimer++;
                if (state.RechargeTimer >= Math.Max(1, cfg.RechargeTicks))
                {
                    state.RechargeTimer = 0;
                    state.Charges = cfg.RechargeAllAtOnce ? max : Math.Min(max, state.Charges + 1);

                    if (Player.whoAmI == Main.myPlayer && !Main.dedServ)
                    {
                        SoundStyle sound = cfg.ReadySound ?? (SoundID.MaxMana with { Pitch = 0.35f, Volume = 0.65f });
                        SoundEngine.PlaySound(sound, Player.Center);

                        string label = cfg.ReadyLabel ?? state.FallbackName;
                        Color color = cfg.ReadyColor ?? new Color(255, 210, 75);
                        CombatText.NewText(Player.Hitbox, color, $"{label} ({state.Charges}/{max})", dramatic: false);
                    }
                }
            }
            else
            {
                state.RechargeTimer = 0;
            }
        }
    }
}
/// <summary>
/// Опциональный интерфейс для обычных ModItem (не наследующих CustomMeleeWeapon),
/// чтобы система автоматически рисовала индикатор зарядов и строки в тултипе.
/// </summary>
public interface IHasItemCharges
{
    ItemChargesProfile? ChargesProfile { get; }
}

public static class ItemChargeHelper
{
    public static ItemChargesProfile? GetProfile(Item item)
    {
        if (item.IsAir || item.ModItem == null)
            return null;

        if (item.ModItem is CustomMeleeWeapon melee)
            return melee.Profile.Charges;

        if (item.ModItem is IHasItemCharges charged)
            return charged.ChargesProfile;

        return null;
    }
}

public sealed class ItemChargeGlobalItem : GlobalItem
{
    public override void ModifyTooltips(Item item, List<TooltipLine> tooltips)
    {
        var profile = ItemChargeHelper.GetProfile(item);
        if (profile == null || Main.LocalPlayer == null || !Main.LocalPlayer.active)
            return;

        var state = Main.LocalPlayer.GetModPlayer<ItemChargePlayer>().GetOrCreateState(item, profile);
        int max = Math.Max(1, profile.MaxCharges);

        string status = state.Charges < max
            ? $"Заряды: {state.Charges}/{max} (восстановление: {(profile.RechargeTicks - state.RechargeTimer) / 60f:0.0}с)"
            : $"Заряды: {state.Charges}/{max}";

        if (state.CooldownTimer > 0)
            status += $" | КД: {state.CooldownTimer / 60f:0.0}с";

        tooltips.Add(new TooltipLine(Mod, "ItemChargesInfo", status)
        {
            OverrideColor = profile.ReadyColor ?? new Color(255, 210, 85)
        });
    }
}

public sealed class ItemChargeHudSystem : ModSystem
{
    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int resourceIndex = layers.FindIndex(layer => layer.Name.Equals("Vanilla: Resource Bars", StringComparison.Ordinal));
        if (resourceIndex == -1)
            return;

        layers.Insert(resourceIndex, new LegacyGameInterfaceLayer(
            "helluvia01: ItemChargePips",
            () =>
            {
                DrawHeldItemCharges();
                return true;
            },
            InterfaceScaleType.Game
        ));
    }

    private static void DrawHeldItemCharges()
    {
        Player player = Main.LocalPlayer;
        if (player == null || !player.active || player.dead)
            return;

        Item held = player.HeldItem;
        var profile = ItemChargeHelper.GetProfile(held);
        if (profile == null)
            return;

        var state = player.GetModPlayer<ItemChargePlayer>().GetOrCreateState(held, profile);
        int max = Math.Max(1, profile.MaxCharges);

        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Color activeColor = profile.ReadyColor ?? new Color(255, 205, 70);
        Color cooldownColor = new(165, 115, 45);
        Color emptyColor = new(32, 16, 10, 190);

        const int pipWidth = 12;
        const int pipHeight = 4;
        const int gap = 3;

        int totalWidth = max * pipWidth + (max - 1) * gap;
        Vector2 basePos = player.Bottom - Main.screenPosition + new Vector2(-totalWidth * 0.5f, 10f);

        for (int i = 0; i < max; i++)
        {
            Rectangle bgRect = new((int)(basePos.X + i * (pipWidth + gap)), (int)basePos.Y, pipWidth, pipHeight);
            Main.spriteBatch.Draw(pixel, new Rectangle(bgRect.X - 1, bgRect.Y - 1, bgRect.Width + 2, bgRect.Height + 2), Color.Black * 0.75f);
            Main.spriteBatch.Draw(pixel, bgRect, emptyColor);

            if (i < state.Charges)
            {
                Color fill = state.CooldownTimer > 0 ? cooldownColor : activeColor;
                Main.spriteBatch.Draw(pixel, bgRect, fill);
            }
            else if (i == state.Charges)
            {
                // Шкала заполнения следующего восстанавливающегося заряда
                int fillW = (int)(pipWidth * state.RechargeProgress);
                if (fillW > 0)
                    Main.spriteBatch.Draw(pixel, new Rectangle(bgRect.X, bgRect.Y, fillW, pipHeight), activeColor * 0.48f);
            }
        }
    }
}
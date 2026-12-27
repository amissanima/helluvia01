#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using helluvia01.Content.Items;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Управляет списанием болтов и защитой от повторного срабатывания ПКМ арбалетов.
/// Заряд ПКМ Arbalest теперь хранится ИНДИВИДУАЛЬНО внутри каждого экземпляра CustomCrossbowWeapon
/// (можно носить хоть 3 арбалета в инвентаре — у каждого свой независимый заряд ПКМ!).
/// </summary>
public sealed class CrossbowPlayer : ModPlayer
{
    public bool AllowBoltConsumptionNow { get; set; }
    public bool RequireRmbReleaseBeforeVolley { get; set; }

    public bool IsBurstPrecharged(Item item) =>
        item?.ModItem is CustomCrossbowWeapon cb && cb.IsBurstPrecharged;

    public bool IsBurstPrecharged(int itemType)
    {
        if (Player.HeldItem.type == itemType && Player.HeldItem.ModItem is CustomCrossbowWeapon heldCb)
            return heldCb.IsBurstPrecharged;

        for (int i = 0; i < Main.InventorySlotsTotal; i++)
        {
            Item inv = Player.inventory[i];
            if (!inv.IsAir && inv.type == itemType && inv.ModItem is CustomCrossbowWeapon cb && cb.IsBurstPrecharged)
                return true;
        }
        return false;
    }

    public void SetBurstPrecharged(Item item, bool value = true)
    {
        if (item?.ModItem is CustomCrossbowWeapon cb)
            cb.IsBurstPrecharged = value;
    }

    public void SetBurstPrecharged(int itemType, bool value = true)
    {
        if (Player.HeldItem.type == itemType && Player.HeldItem.ModItem is CustomCrossbowWeapon heldCb)
            heldCb.IsBurstPrecharged = value;
    }

    public bool ConsumeBurstPrecharge(Item item)
    {
        if (item?.ModItem is CustomCrossbowWeapon cb && cb.IsBurstPrecharged)
        {
            cb.IsBurstPrecharged = false;
            return true;
        }
        return false;
    }

    public bool ConsumeBurstPrecharge(int itemType) =>
        ConsumeBurstPrecharge(Player.HeldItem);

    public override void PostUpdate()
    {
        if (Player.whoAmI == Main.myPlayer && !Main.mouseRight)
            RequireRmbReleaseBeforeVolley = false;
    }

    public override void UpdateDead()
    {
        AllowBoltConsumptionNow = false;
        RequireRmbReleaseBeforeVolley = false;
    }

    public override void OnEnterWorld()
    {
        AllowBoltConsumptionNow = false;
        RequireRmbReleaseBeforeVolley = false;
    }
}

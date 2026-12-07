#nullable enable
using System.Collections.Generic;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Items.Weapons.Melee;

public sealed class StDraxzesDoubleChainsaw : CustomMeleeWeapon
{
    public const string AssetPath = "helluvia01/Content/Assets/StDraxzesDoubleChainsaw/StDraxzesDoubleChainsaw";

    public override string Texture => AssetPath;

    public override MeleeWeaponProfile Profile { get; } = new()
    {
        Texture = AssetPath,
        ItemSize = new Point(322, 180),
        Damage = 145,
        Crit = 12,
        Knockback = 3.5f,
        UseTicks = 15,
        AutoReuse = true,
        Rarity = ItemRarityID.Yellow,
        Value = Item.sellPrice(gold: 18),
        Scale = 0.38f,

        // 3 заряда ПКМ: 1.5 сек (90 тиков) между рывками, 6 сек (360 тиков) на восстановление заряда
        Charges = new ItemChargesProfile(
            MaxCharges: 3,
            RechargeTicks: 6 * 60,      // 6 секунд на восстановление 1 заряда
            UseCooldownTicks: 90,       // 1.5 секунды между рывками
            ReadyLabel: "Рвение Серафима",
            ReadyColor: new Color(255, 225, 120)
        ),

        LaunchEffect = new MeleeStroke.LaunchEffectProfile(
            FlashColor: new Color(255, 220, 110),
            FlashDarkColor: new Color(26, 20, 44),
            FlashCoreColor: new Color(255, 253, 240)
        )
    };

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = true;
    }

    public override void SetDefaults()
    {
        base.SetDefaults();

        Item.DamageType = DamageClass.MeleeNoSpeed;
        Item.useStyle = ItemUseStyleID.Shoot;
        Item.noMelee = true;
        Item.noUseGraphic = true;
        Item.channel = true;
        Item.shoot = ModContent.ProjectileType<StDraxzesChainsawHoldout>();
        Item.shootSpeed = 5f;
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        bool isRightClick = player.altFunctionUse == 2;
        if (isRightClick && Profile.Charges is { } charges)
        {
            if (!player.GetModPlayer<ItemChargePlayer>().TryConsume(Item, charges))
                return false;
        }

        if (player.whoAmI == Main.myPlayer)
        {
            Vector2 aimDir = (Main.MouseWorld - player.MountedCenter).SafeNormalize(Vector2.UnitX * player.direction);
            Projectile.NewProjectile(
                source,
                player.MountedCenter,
                aimDir,
                ModContent.ProjectileType<StDraxzesChainsawHoldout>(),
                damage,
                knockback,
                player.whoAmI,
                ai0: isRightClick ? 1f : 0f,
                ai1: Type
            );
        }

        return false;
    }

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        base.ModifyTooltips(tooltips);

        tooltips.Add(new TooltipLine(Mod, "ChainsawDesc1",
            "Рассекает врагов сдвоенными освящёнными полотнами и накапливает Рвение.")
        {
            OverrideColor = new Color(245, 240, 220)
        });
        tooltips.Add(new TooltipLine(Mod, "ChainsawDesc2",
            "ЛКМ: Непрерывно выпускает серафимские звёздные лучи (при 100% Рвении — усиленный крест).")
        {
            OverrideColor = new Color(255, 220, 115)
        });
        tooltips.Add(new TooltipLine(Mod, "ChainsawDesc3",
            "ПКМ (3 заряда): Серафимский рывок с вгрызанием в цель; во время рывка получаемый урон снижен на 30%.")
        {
            OverrideColor = new Color(175, 230, 255)
        });
    }
}
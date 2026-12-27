#nullable enable
using System.Collections.Generic;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Players;
using helluvia01.Content.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Items.Weapons.Melee;

public sealed class SeraphicWingedSpear : CustomMeleeWeapon
{
    public const string AssetPath = "helluvia01/Content/Assets/SeraphicWingedSpear/SeraphicWingedSpear";

    public override string Texture => AssetPath;

    private int _comboCounter;

    public override MeleeWeaponProfile Profile { get; } = new()
    {
        Texture = AssetPath,
        ItemSize = new Point(256, 256),
        Damage = 1,
        Crit = 14,
        Knockback = 4.5f,
        UseTicks = 16,
        AutoReuse = true,
        Rarity = ItemRarityID.Yellow,
        Value = Item.sellPrice(gold: 16),
        Scale = 0.44f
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
        Item.shoot = ModContent.ProjectileType<SeraphicSpearHoldout>();
        Item.shootSpeed = 10f;
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool CanUseItem(Player player)
    {
        if (player.altFunctionUse == 2)
            return player.GetModPlayer<SeraphicSpearPlayer>().CanToggleUnleash;

        return base.CanUseItem(player);
    }

   public override bool Shoot(
    Player player,
    EntitySource_ItemUse_WithAmmo source,
    Vector2 position,
    Vector2 velocity,
    int type,
    int damage,
    float knockback)
{
    var comboPlayer = player.GetModPlayer<MeleeComboPlayer>();

    // ПКМ: вход/выход из раскрытой стойки (выход возможен только спустя 30 сек)
    if (player.altFunctionUse == 2)
    {
        comboPlayer.ResetCombo();
        player.GetModPlayer<SeraphicSpearPlayer>().ToggleUnleashStance(damage, knockback);
        return false;
    }

    // ЛКМ: комбо из 2 колющих выпадов (0, 1) и 1 горизонтального удара (2)
    if (player.whoAmI == Main.myPlayer)
    {
        Vector2 aimDir = (Main.MouseWorld - player.MountedCenter).SafeNormalize(Vector2.UnitX * player.direction);
        int step = comboPlayer.AdvanceCustomCombo(
            Type,
            comboCount: 3,
            durationTicks: player.itemAnimationMax,
            comboWindowTicks: 30
        );

        Projectile.NewProjectile(
            source,
            player.MountedCenter,
            aimDir,
            ModContent.ProjectileType<SeraphicSpearHoldout>(),
            damage,
            knockback,
            player.whoAmI,
            ai0: step,
            ai1: Type
        );
    }

    return false;
}

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        base.ModifyTooltips(tooltips);

        tooltips.Add(new TooltipLine(Mod, "SpearDesc1",
            "ЛКМ: Серия колющих выпадов и горизонтальный размах. Автоматически призывает до 3 фантомов-ангелов по разным целям.")
        {
            OverrideColor = new Color(245, 240, 220)
        });
        tooltips.Add(new TooltipLine(Mod, "SpearDesc2",
            "ПКМ: Раскрывает копьё, даруя ауру и высвобождая 3 автономных ангелов, атакующих без ЛКМ (в том числе одну цель).")
        {
            OverrideColor = new Color(255, 220, 115)
        });
        tooltips.Add(new TooltipLine(Mod, "SpearDesc3",
            "Получение >50 урона в стойке взрывает одного ангела; гибель последнего ангела убивает владельца. Выход из стойки возможен спустя 30 сек.")
        {
            OverrideColor = new Color(255, 130, 130)
        });
    }
}
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.TinkerWands.Players;

namespace helluvia01.Content.Mechanics.TinkerWands.Gear;

public abstract class WandArmor : ModItem
{
    protected abstract int Defense { get; }
    protected abstract float Damage { get; }
    protected abstract bool Hardmode { get; }
    protected abstract int Bars { get; }

    public override void SetDefaults()
    {
        Item.width = 32;
        Item.height = 32;
        Item.defense = Defense;
        Item.rare = Hardmode ? ItemRarityID.Pink : ItemRarityID.Orange;
        Item.value = Item.sellPrice(gold: Hardmode ? 3 : 1);
    }

    public override void UpdateEquip(Player player) => player.GetDamage<WandDamage>() += Damage;

    public override void AddRecipes()
    {
        if (Hardmode)
        {
            foreach (int bar in new[] { ItemID.MythrilBar, ItemID.OrichalcumBar })
                CreateRecipe().AddIngredient(bar, Bars).AddIngredient(ItemID.SoulofNight, 4)
                    .AddIngredient(ItemID.CrystalShard, 5).AddTile(TileID.MythrilAnvil).Register();
        }
        else
            CreateRecipe().AddIngredient(ItemID.MeteoriteBar, Bars).AddIngredient(ItemID.FallenStar, 2)
                .AddIngredient(ItemID.Silk, 3).AddTile(TileID.Anvils).Register();
    }
}

public abstract class IndexwrightArmor : WandArmor
{
    protected override bool Hardmode => false;
}

[AutoloadEquip(EquipType.Head)]
public sealed class IndexwrightVisor : IndexwrightArmor
{
    protected override int Defense => 4;
    protected override int Bars => 7;
    protected override float Damage => .05f;
    public override bool IsArmorSet(Item head, Item body, Item legs) =>
        body.type == ModContent.ItemType<IndexwrightCoat>() && legs.type == ModContent.ItemType<IndexwrightBoots>();
    public override void UpdateArmorSet(Player player)
    {
        player.setBonus = Language.GetTextValue("Mods.helluvia01.Items.IndexwrightVisor.SetBonus");
        player.GetModPlayer<WandGearPlayer>().Ordered = true;
    }
}

[AutoloadEquip(EquipType.Body)]
public sealed class IndexwrightCoat : IndexwrightArmor
{
    protected override int Defense => 6;
    protected override int Bars => 10;
    protected override float Damage => .06f;
}

[AutoloadEquip(EquipType.Legs)]
public sealed class IndexwrightBoots : IndexwrightArmor
{
    protected override int Defense => 4;
    protected override int Bars => 8;
    protected override float Damage => .04f;
}

public abstract class RelayweaverArmor : WandArmor
{
    protected override bool Hardmode => true;
}

[AutoloadEquip(EquipType.Head)]
public sealed class RelayweaverMask : RelayweaverArmor
{
    protected override int Defense => 7;
    protected override int Bars => 7;
    protected override float Damage => .06f;
    public override bool IsArmorSet(Item head, Item body, Item legs) =>
        body.type == ModContent.ItemType<RelayweaverMantle>() && legs.type == ModContent.ItemType<RelayweaverTreads>();
    public override void UpdateArmorSet(Player player)
    {
        player.setBonus = Language.GetTextValue("Mods.helluvia01.Items.RelayweaverMask.SetBonus");
        player.GetModPlayer<WandGearPlayer>().Fuse = true;
    }
}

[AutoloadEquip(EquipType.Body)]
public sealed class RelayweaverMantle : RelayweaverArmor
{
    protected override int Defense => 9;
    protected override int Bars => 10;
    protected override float Damage => .08f;
}

[AutoloadEquip(EquipType.Legs)]
public sealed class RelayweaverTreads : RelayweaverArmor
{
    protected override int Defense => 6;
    protected override int Bars => 8;
    protected override float Damage => .05f;
}

public sealed class AetherRectifier : ModItem
{
    public override void SetDefaults()
    {
        Item.width = 28;
        Item.height = 28;
        Item.accessory = true;
        Item.rare = ItemRarityID.LightRed;
        Item.value = Item.sellPrice(gold: 2);
    }

    public override void UpdateAccessory(Player player, bool hideVisual) => player.GetModPlayer<WandGearPlayer>().Converter = true;
    public override void AddRecipes() => CreateRecipe().AddIngredient(ItemID.ManaCrystal, 2)
        .AddIngredient(ItemID.CrystalShard, 8).AddIngredient(ItemID.SoulofLight, 5).AddTile(TileID.Anvils).Register();
}

public sealed class FusekeepersLoupe : ModItem
{
    public override void SetDefaults()
    {
        Item.width = 28;
        Item.height = 28;
        Item.accessory = true;
        Item.rare = ItemRarityID.Orange;
        Item.value = Item.sellPrice(gold: 1);
    }

    public override void UpdateAccessory(Player player, bool hideVisual)
    {
        player.GetCritChance<WandDamage>() += 5f;
        player.GetModPlayer<WandGearPlayer>().Lens = true;
    }

    public override void AddRecipes() => CreateRecipe().AddIngredient(ItemID.Lens, 2)
        .AddIngredient(ItemID.MeteoriteBar, 5).AddIngredient(ItemID.Ruby).AddTile(TileID.Anvils).Register();
}

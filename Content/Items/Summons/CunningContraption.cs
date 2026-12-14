#nullable enable
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Items.Summons;

/// <summary>
/// Нерасходуемый предмет призыва Mestarien Mestari (отсылка к загадочному фолианту из Noita).
/// </summary>
public sealed class CunningContraption : ModItem
{
    public override string Texture => "helluvia01/Content/Assets/Items/BossSummons/CunningContraption";
    public override void SetStaticDefaults()
    {
        ItemID.Sets.SortingPriorityBossSpawns[Type] = 13;
    }

    public override void SetDefaults()
    {
        Item.width = 32;
        Item.height = 36;
        Item.maxStack = 1;
        Item.value = 0;
        Item.rare = ItemRarityID.Red;
        Item.useAnimation = 30;
        Item.useTime = 30;
        Item.useStyle = ItemUseStyleID.HoldUp;
        Item.consumable = false;
    }

    public override bool CanUseItem(Player player)
    {
        return !NPC.AnyNPCs(ModContent.NPCType<NPCs.Bosses.MestarienMestari.MestarienMestari>());
    }

    public override bool? UseItem(Player player)
    {
        if (player.whoAmI == Main.myPlayer)
        {
            SoundEngine.PlaySound(SoundID.Roar, player.position);
            int type = ModContent.NPCType<NPCs.Bosses.MestarienMestari.MestarienMestari>();

            if (Main.netMode != NetmodeID.MultiplayerClient)
                NPC.SpawnOnPlayer(player.whoAmI, type);
            else
                NetMessage.SendData(MessageID.SpawnBossUseLicenseStartEvent, number: player.whoAmI, number2: type);
        }

        return true;
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient(ItemID.Ectoplasm, 10)
            .AddIngredient(ItemID.SoulofNight, 12)
            .AddIngredient(ItemID.Glass, 15)
            .AddTile(TileID.MythrilAnvil)
            .Register();
    }
}
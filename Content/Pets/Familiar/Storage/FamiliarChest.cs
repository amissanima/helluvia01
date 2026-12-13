using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.Enums;
using Terraria.GameContent.ObjectInteractions;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ObjectData;

namespace helluvia01.Content.Pets.Familiar;

public sealed class FamiliarChestItem : ModItem
{
    public override string Texture => Mod.Name + "/Content/Pets/Familiar/Storage/FamiliarChestItem";
    public override void SetDefaults()
    {
        Item.DefaultToPlaceableTile(ModContent.TileType<FamiliarChestTile>());
        Item.width = 32; Item.height = 32; Item.rare = ItemRarityID.Blue;
    }
    public override void AddRecipes() => CreateRecipe().AddIngredient(ItemID.Chest)
        .AddIngredient(ItemID.Silk,3).AddIngredient(ItemID.FallenStar,1).AddTile(TileID.WorkBenches).Register();
}

// A real Terraria Chest, with a unique tile ID. The sorting service will never
// target TileID.Containers, other mods' chests, or any of the player's banks.
public sealed class FamiliarChestTile : ModTile
{
    public override string Texture => Mod.Name + "/Content/Pets/Familiar/Storage/FamiliarChestTile";
    public override void SetStaticDefaults()
    {
        Main.tileContainer[Type] = true; Main.tileFrameImportant[Type] = true;
        Main.tileNoAttach[Type] = true; Main.tileLavaDeath[Type] = false;
        TileID.Sets.BasicChest[Type] = true; TileID.Sets.IsAContainer[Type] = true;
        TileID.Sets.DisableSmartCursor[Type] = true; TileID.Sets.AvoidedByNPCs[Type] = true;
        TileID.Sets.InteractibleByNPCs[Type] = true;
        DustType = DustID.WoodFurniture; AdjTiles = new int[] {TileID.Containers};
        VanillaFallbackOnModDeletion = TileID.Containers;
        AddMapEntry(new Color(177,145,116),CreateMapEntryName(),MapName);
        TileObjectData.newTile.CopyFrom(TileObjectData.Style2x2);
        TileObjectData.newTile.Origin = new Point16(0,1);
        TileObjectData.newTile.CoordinateHeights = new[] {16,18};
        TileObjectData.newTile.HookCheckIfCanPlace = new PlacementHook(Chest.FindEmptyChest,-1,0,true);
        TileObjectData.newTile.HookPostPlaceMyPlayer = new PlacementHook(Chest.AfterPlacement_Hook,-1,0,false);
        TileObjectData.newTile.AnchorInvalidTiles = new int[] {TileID.MagicalIceBlock,TileID.Boulder,TileID.BouncyBoulder,TileID.LifeCrystalBoulder,TileID.RollingCactus};
        TileObjectData.newTile.StyleHorizontal = true; TileObjectData.newTile.LavaDeath = false;
        TileObjectData.newTile.AnchorBottom = new AnchorData(AnchorType.SolidTile|AnchorType.SolidWithTop|AnchorType.SolidSide,2,0);
        TileObjectData.addTile(Type);
    }
    public override LocalizedText DefaultContainerName(int frameX,int frameY) => this.GetLocalization("MapEntry");
    public override bool HasSmartInteract(int i,int j,SmartInteractScanSettings settings) => true;
    public override bool IsLockedChest(int i,int j) => false;
    public override bool LockChest(int i,int j,ref short frameXAdjustment,ref bool manual) => false;
    public override bool CanExplode(int i,int j) => false;
    private static Point TopLeft(int i,int j)
    {
        var tile = Main.tile[i,j];
        return new(i - (tile.TileFrameX % 36)/18,j - (tile.TileFrameY % 38)/18);
    }
    public override bool CanKillTile(int i,int j,ref bool blockDamaged)
    {
        var p = TopLeft(i,j); return Chest.CanDestroyChest(p.X,p.Y);
    }
    public override void KillMultiTile(int i,int j,int frameX,int frameY) => Chest.DestroyChest(i,j);
    private static string MapName(string name,int i,int j)
    {
        var p = TopLeft(i,j); int id = Chest.FindChest(p.X,p.Y);
        return id >= 0 && !string.IsNullOrEmpty(Main.chest[id].name) ? name+": "+Main.chest[id].name : name;
    }
    public override bool RightClick(int i,int j)
    {
        var player = Main.LocalPlayer; var p = TopLeft(i,j);
        Main.mouseRightRelease = false;
        player.CloseSign(); player.SetTalkNPC(-1); Main.npcChatCornerItem = 0; Main.npcChatText = "";
        if(Main.editChest) {Main.editChest=false; SoundEngine.PlaySound(SoundID.MenuTick);}
        if(player.editedChestName && player.chest >= 0 && Main.chest[player.chest] != null)
        {
            if(Main.netMode == NetmodeID.MultiplayerClient)
                NetMessage.SendData(MessageID.SyncPlayerChest,text:NetworkText.FromLiteral(Main.chest[player.chest].name),number:player.chest,number2:1f);
            player.editedChestName=false;
        }
        player.GetModPlayer<FamiliarPlayer>().JournalOpen = false;
        if(Main.netMode == NetmodeID.MultiplayerClient)
        {
            if(player.chest>=0 && player.chestX==p.X && player.chestY==p.Y)
            {player.chest=-1; Recipe.FindRecipes(); SoundEngine.PlaySound(SoundID.MenuClose);}
            else {NetMessage.SendData(MessageID.RequestChestOpen,number:p.X,number2:p.Y); Main.stackSplit=600;}
        }
        else
        {
            int id = Chest.FindChest(p.X,p.Y);
            if(id<0) return true;
            Main.stackSplit=600;
            if(player.chest==id) {player.chest=-1; SoundEngine.PlaySound(SoundID.MenuClose);}
            else {SoundEngine.PlaySound(player.chest<0?SoundID.MenuOpen:SoundID.MenuTick); player.OpenChest(p.X,p.Y,id);}
            Recipe.FindRecipes();
        }
        return true;
    }
    public override void MouseOver(int i,int j)
    {
        var p=TopLeft(i,j); int id=Chest.FindChest(p.X,p.Y); var player=Main.LocalPlayer;
        player.noThrow=2; player.cursorItemIconEnabled=true;
        player.cursorItemIconID=ModContent.ItemType<FamiliarChestItem>();
        player.cursorItemIconText=id>=0?Main.chest[id].name:"";
        if(!string.IsNullOrEmpty(player.cursorItemIconText)) player.cursorItemIconID=-1;
    }
}

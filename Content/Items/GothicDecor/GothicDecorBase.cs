using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.DataStructures;
using Terraria.Enums;
using Terraria.ObjectData;

namespace helluvia01.Content.Items.GothicDecor
{
    public enum GothicAnchor { Floor, Ceiling, Wall }

    // Shared placement logic. Each generated class has its own persistent content ID.
    public abstract class GothicDecorTile : ModTile
    {
        protected abstract int Columns { get; }
        protected abstract int Rows { get; }
        protected abstract GothicAnchor Mount { get; }
        protected virtual Vector3 LightColor => Vector3.Zero;
        protected virtual int LightRow => Rows / 2;
        public override string Texture => "helluvia01/Content/Items/GothicDecor/Tiles/" + Name;

        public override void SetStaticDefaults()
        {
            Main.tileFrameImportant[Type] = true;
            Main.tileSolid[Type] = false;
            Main.tileNoAttach[Type] = true;
            Main.tileLavaDeath[Type] = false;
            Main.tileWaterDeath[Type] = false;
            Main.tileLighted[Type] = LightColor != Vector3.Zero;
            DustType = DustID.Obsidian;
            AddMapEntry(new Color(55, 43, 62));

            var data = TileObjectData.newTile;
            data.CopyFrom(TileObjectData.Style1x1);
            data.Width = Columns;
            data.Height = Rows;
            data.CoordinateWidth = 16;
            data.CoordinatePadding = 2;
            data.CoordinateHeights = new int[Rows];
            for (int row = 0; row < Rows; row++) data.CoordinateHeights[row] = 16;
            data.DrawYOffset = 0;
            data.StyleHorizontal = true;
            data.UsesCustomCanPlace = true;
            data.AnchorBottom = AnchorData.Empty;
            data.AnchorTop = AnchorData.Empty;
            data.AnchorLeft = AnchorData.Empty;
            data.AnchorRight = AnchorData.Empty;
            data.AnchorWall = Mount == GothicAnchor.Wall;
            data.LavaDeath = false;
            data.WaterDeath = false;
            data.LavaPlacement = LiquidPlacement.Allowed;
            data.WaterPlacement = LiquidPlacement.Allowed;
            int center = (Columns - 1) / 2;
            switch (Mount)
            {
                case GothicAnchor.Floor:
                    data.Origin = new Point16(center, Rows - 1);
                    data.AnchorBottom = new AnchorData(AnchorType.SolidTile | AnchorType.SolidWithTop | AnchorType.SolidSide, 1, center);
                    break;
                case GothicAnchor.Ceiling:
                    data.Origin = new Point16(center, 0);
                    data.AnchorTop = new AnchorData(AnchorType.SolidTile | AnchorType.SolidSide | AnchorType.SolidBottom, 1, center);
                    break;
                default:
                    data.Origin = new Point16(center, (Rows - 1) / 2);
                    break;
            }
            TileObjectData.addTile(Type);
            // tModLoader automatically resolves the single matching placeable item for drops.
        }

        public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
        {
            Tile tile = Main.tile[i, j];
            if (tile.TileFrameX / 18 != (Columns - 1) / 2 || tile.TileFrameY / 18 != LightRow) return;
            Vector3 color = LightColor;
            r = color.X; g = color.Y; b = color.Z;
        }
    }

    // Standard solid terrain: each placed item occupies exactly one 16x16 tile.
    // The 2x2 texture repeat is selected by world position, not by a multi-tile object.
    public abstract class GothicBuildingTile : ModTile
    {
        protected virtual Vector3 LightColor => Vector3.Zero;
        public override string Texture => "helluvia01/Content/Items/GothicDecor/Tiles/" + Name;

        public override void SetStaticDefaults()
        {
            Main.tileFrameImportant[Type] = false;
            Main.tileSolid[Type] = true;
            Main.tileBlockLight[Type] = true;
            Main.tileNoAttach[Type] = false;
            Main.tileMergeDirt[Type] = false;
            Main.tileLighted[Type] = LightColor != Vector3.Zero;
            Main.tileLavaDeath[Type] = false;
            Main.tileWaterDeath[Type] = false;
            DustType = DustID.Obsidian;
            MineResist = 1f;
            AddMapEntry(new Color(42, 34, 47));
        }

        public override bool TileFrame(int i, int j, ref bool resetFrame, ref bool noBreak)
        {
            Tile tile = Main.tile[i, j];
            tile.TileFrameX = (short)((i & 1) * 18);
            tile.TileFrameY = (short)((j & 1) * 18);
            return false;
        }

        public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
        {
            Vector3 color = LightColor;
            r = color.X; g = color.Y; b = color.Z;
        }
    }

    public abstract class GothicDecorItem<TTile> : ModItem where TTile : ModTile
    {
        public override string Texture => "helluvia01/Content/Items/GothicDecor/Items/" + Name;
        public override void SetStaticDefaults() => Item.ResearchUnlockCount = 1;
        public override void SetDefaults()
        {
            Item.DefaultToPlaceableTile(ModContent.TileType<TTile>());
            Item.width = 32;
            Item.height = 32;
            Item.maxStack = 9999;
            Item.value = 0;
            Item.rare = ItemRarityID.White;
        }
        // Temporary builder-friendly recipe, independent of tower progression.
        public override void AddRecipes() => CreateRecipe().AddIngredient(ItemID.Obsidian, 1).AddTile(TileID.WorkBenches).Register();
    }
}

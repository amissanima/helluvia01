using System;
using helluvia01.Content.Mechanics.Tower.Runtime;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.Enums;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ObjectData;

namespace helluvia01.Content.Items.GothicDecor
{
    public enum GothicAnchor { Floor, Ceiling, Wall }

    public abstract class GothicDecorTile : ModTile
    {
        protected abstract int Columns { get; }
        protected abstract int Rows { get; }
        protected abstract GothicAnchor Mount { get; }
        protected virtual Vector3 LightColor => Vector3.Zero;
        protected virtual int LightRow => Rows / 2;
        public override string Texture => "helluvia01/Content/Items/GothicDecor/Tiles/" + Name;

        // У чётных объектов Origin стоит в левой из двух центральных клеток.
        // В пролётах башни центр рисунка должен лежать ровно на оси этой клетки.
        public override bool PreDraw(int i, int j, SpriteBatch spriteBatch)
        {
            if (Columns % 2 != 0 || !TowerRunSystem.IsRunActive ||
                TowerRunSystem.ActiveFloorLayout is not { UsesBayGrid: true })
                return true;

            Tile tile = Main.tile[i, j];
            DrawCenteredSlice(i, j, spriteBatch, TextureAssets.Tile[Type].Value,
                new Rectangle(tile.TileFrameX, tile.TileFrameY, 16, 16));
            return false;
        }

        protected static void DrawCenteredSlice(int i, int j, SpriteBatch spriteBatch, Texture2D texture, Rectangle src)
        {
            Vector2 offset = Main.drawToScreen ? Vector2.Zero : new Vector2(Main.offScreenRange);
            Vector2 position = new Vector2(i * 16 - 8, j * 16) - Main.screenPosition + offset;
            spriteBatch.Draw(texture, position, src, Lighting.GetColor(i, j));
        }

        public override void SetStaticDefaults()
        {
            bool isWindow = Name.Contains("Window", StringComparison.Ordinal);
            bool isCrimsonLamp = Name.Contains("Lighting", StringComparison.Ordinal)
                                 || Name.Contains("Brazier", StringComparison.Ordinal)
                                 || Name.Contains("Candle", StringComparison.Ordinal);

            Main.tileFrameImportant[Type] = true;
            Main.tileSolid[Type] = false;
            Main.tileNoAttach[Type] = true;
            Main.tileLavaDeath[Type] = false;
            Main.tileWaterDeath[Type] = false;
            Main.tileLighted[Type] = LightColor != Vector3.Zero || isWindow || isCrimsonLamp;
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

            // Снимаем все ограничения опоры для всех декоративных объектов GothicSet:
            // можно ставить друг на друга, на платформы, в воздух и без задних стен
            data.AnchorBottom = AnchorData.Empty;
            data.AnchorTop = AnchorData.Empty;
            data.AnchorLeft = AnchorData.Empty;
            data.AnchorRight = AnchorData.Empty;
            data.AnchorWall = false;
            data.LavaDeath = false;
            data.WaterDeath = false;
            data.LavaPlacement = LiquidPlacement.Allowed;
            data.WaterPlacement = LiquidPlacement.Allowed;

            int center = (Columns - 1) / 2;
            data.Origin = Mount switch
            {
                GothicAnchor.Floor => new Point16(center, Rows - 1),
                GothicAnchor.Ceiling => new Point16(center, 0),
                _ => new Point16(center, (Rows - 1) / 2)
            };

            TileObjectData.addTile(Type);
        }

        public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
        {
            Tile tile = Main.tile[i, j];
            int frameX = tile.TileFrameX / 18;
            int frameY = tile.TileFrameY / 18;

            // Окна: мягкий красный свет в духе Crimson Torch по всей площади витража
            if (Name.Contains("Window", StringComparison.Ordinal))
            {
                if (frameY >= 1 && frameY <= Math.Max(1, Rows - 2))
                {
                    r = 0.86f;
                    g = 0.12f;
                    b = 0.22f;
                }
                return;
            }

            // Фонари, жаровни и свечи: яркий багровый факельный свет от плафона/огня
            if (Name.Contains("Lighting", StringComparison.Ordinal)
                || Name.Contains("Brazier", StringComparison.Ordinal)
                || Name.Contains("Candle", StringComparison.Ordinal))
            {
                int centerCol = (Columns - 1) / 2;
                int bulbStartRow = Mount == GothicAnchor.Ceiling ? Math.Max(1, Rows - 3) : 0;
                int bulbEndRow = Mount == GothicAnchor.Ceiling ? Rows - 1 : Math.Min(Rows - 1, LightRow + 1);

                if (frameX == centerCol && frameY >= bulbStartRow && frameY <= bulbEndRow)
                {
                    float flicker = 0.94f + 0.06f * MathF.Sin(Main.GlobalTimeWrappedHourly * 11f + i * 1.7f + j * 2.3f);
                    r = 1.05f * flicker;
                    g = 0.16f * flicker;
                    b = 0.26f * flicker;
                }
                return;
            }

            if (frameX != (Columns - 1) / 2 || frameY != LightRow)
                return;

            Vector3 color = LightColor;
            r = color.X;
            g = color.Y;
            b = color.Z;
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

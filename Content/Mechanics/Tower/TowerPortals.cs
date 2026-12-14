#nullable enable
using helluvia01.Content.Mechanics.Tower.Runtime;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.Enums;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ObjectData;

namespace helluvia01.Content.Tiles.Tower;

/// Входной портал 3x4 у основания башни (запускает забег с 1-го этажа).
public sealed class TowerEntrancePortalTile : ModTile
{
    public override string Texture => "Terraria/Images/Tiles_" + TileID.LunarMonolith;

    public override void SetStaticDefaults()
    {
        Main.tileSolid[Type] = false;
        Main.tileFrameImportant[Type] = true;
        Main.tileLighted[Type] = true;
        Main.tileNoAttach[Type] = true;

        TileObjectData.newTile.UsesCustomCanPlace = true;
        TileObjectData.newTile.Width = 3;
        TileObjectData.newTile.Height = 4;
        TileObjectData.newTile.CoordinateWidth = 16;
        TileObjectData.newTile.CoordinatePadding = 2;
        TileObjectData.newTile.CoordinateHeights = new[] { 16, 16, 16, 16 };
        TileObjectData.newTile.Origin = new Point16(1, 3);
        TileObjectData.newTile.AnchorBottom = new AnchorData(AnchorType.SolidTile | AnchorType.SolidWithTop, TileObjectData.newTile.Width, 0);
        TileObjectData.addTile(Type);

        AddMapEntry(new Color(235, 28, 58), Language.GetText("Mods.helluvia01.Tiles.TowerEntrancePortalTile.MapEntry"));
    }

    public override bool CanKillTile(int i, int j, ref bool blockDamaged) => false;
    public override bool CanExplode(int i, int j) => false;

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        r = 1.05f;
        g = 0.14f;
        b = 0.28f;
    }

    public override void MouseOver(int i, int j)
    {
        Player player = Main.LocalPlayer;
        player.noThrow = 2;
        player.cursorItemIconEnabled = true;
        player.cursorItemIconID = ItemID.DemonConch;
    }

    public override bool RightClick(int i, int j)
    {
        SoundEngine.PlaySound(SoundID.Item119 with { Pitch = -0.2f }, new Vector2(i * 16f, j * 16f));
        TowerNetHandler.RequestEnterTower(Main.LocalPlayer.whoAmI);
        return true;
    }

    public override bool PreDraw(int i, int j, SpriteBatch spriteBatch) => false;
}

/// Багровый портал 2x3 в хабе этажа — переносит на следующий этаж башни.
public sealed class TowerAscendPortalTile : ModTile
{
    public override string Texture => "Terraria/Images/Tiles_" + TileID.RubyGemspark;

    public override void SetStaticDefaults()
    {
        Main.tileSolid[Type] = false;
        Main.tileFrameImportant[Type] = true;
        Main.tileLighted[Type] = true;
        Main.tileNoAttach[Type] = true;

        TileObjectData.newTile.UsesCustomCanPlace = true;
        TileObjectData.newTile.Width = 2;
        TileObjectData.newTile.Height = 3;
        TileObjectData.newTile.CoordinateWidth = 16;
        TileObjectData.newTile.CoordinatePadding = 2;
        TileObjectData.newTile.CoordinateHeights = new[] { 16, 16, 16 };
        TileObjectData.newTile.Origin = new Point16(0, 2);
        TileObjectData.newTile.AnchorBottom = new AnchorData(AnchorType.SolidTile | AnchorType.SolidWithTop, TileObjectData.newTile.Width, 0);
        TileObjectData.addTile(Type);

        AddMapEntry(new Color(245, 32, 64));
    }

    public override bool CanKillTile(int i, int j, ref bool blockDamaged) => false;
    public override bool CanExplode(int i, int j) => false;

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        r = 0.95f;
        g = 0.14f;
        b = 0.28f;
    }

    public override void MouseOver(int i, int j)
    {
        Player player = Main.LocalPlayer;
        player.noThrow = 2;
        player.cursorItemIconEnabled = true;
        player.cursorItemIconID = ItemID.FragmentSolar;
    }

    public override bool RightClick(int i, int j)
    {
        SoundEngine.PlaySound(SoundID.Item74 with { Pitch = 0.1f }, new Vector2(i * 16f, j * 16f));
        TowerNetHandler.RequestAdvanceNextFloor(Main.LocalPlayer.whoAmI);
        return true;
    }

    public override bool PreDraw(int i, int j, SpriteBatch spriteBatch)
    {
        Tile t = Main.tile[i, j];
        if (t.TileFrameX == 0 && t.TileFrameY == 0)
        {
            Vector2 drawWorldPos = new Vector2((i + 1) * 16f, (j + 3) * 16f) + new Vector2(Main.offScreenRange);
            EffectDrawing.DrawGodRayPillar(
                worldBasePos: drawWorldPos,
                heightPx: 110f,
                baseWidthPx: 36f,
                spreadAngle: 0.24f,
                darkColor: new Color(18, 2, 6),
                primaryColor: new Color(245, 28, 60),
                coreColor: new Color(255, 220, 225),
                intensity: 0.85f,
                transformMatrix: Matrix.Identity
            );
        }
        return false;
    }
}

/// Серафический портал эвакуации 2x3 в хабе этажа — возвращает игрока к основанию башни.
public sealed class TowerEvacuatePortalTile : ModTile
{
    public override string Texture => "Terraria/Images/Tiles_" + TileID.TopazGemspark;

    public override void SetStaticDefaults()
    {
        Main.tileSolid[Type] = false;
        Main.tileFrameImportant[Type] = true;
        Main.tileLighted[Type] = true;
        Main.tileNoAttach[Type] = true;

        TileObjectData.newTile.UsesCustomCanPlace = true;
        TileObjectData.newTile.Width = 2;
        TileObjectData.newTile.Height = 3;
        TileObjectData.newTile.CoordinateWidth = 16;
        TileObjectData.newTile.CoordinatePadding = 2;
        TileObjectData.newTile.CoordinateHeights = new[] { 16, 16, 16 };
        TileObjectData.newTile.Origin = new Point16(0, 2);
        TileObjectData.newTile.AnchorBottom = new AnchorData(AnchorType.SolidTile | AnchorType.SolidWithTop, TileObjectData.newTile.Width, 0);
        TileObjectData.addTile(Type);

        AddMapEntry(new Color(255, 205, 70));
    }

    public override bool CanKillTile(int i, int j, ref bool blockDamaged) => false;
    public override bool CanExplode(int i, int j) => false;

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        r = 0.90f;
        g = 0.68f;
        b = 0.20f;
    }

    public override void MouseOver(int i, int j)
    {
        Player player = Main.LocalPlayer;
        player.noThrow = 2;
        player.cursorItemIconEnabled = true;
        player.cursorItemIconID = ItemID.MagicMirror;
    }

    public override bool RightClick(int i, int j)
    {
        SoundEngine.PlaySound(SoundID.Item6, new Vector2(i * 16f, j * 16f));
        TowerNetHandler.RequestEvacuateTower(Main.LocalPlayer.whoAmI);
        return true;
    }

    public override bool PreDraw(int i, int j, SpriteBatch spriteBatch)
    {
        Tile t = Main.tile[i, j];
        if (t.TileFrameX == 0 && t.TileFrameY == 0)
        {
            Vector2 drawWorldPos = new Vector2((i + 1) * 16f, (j + 3) * 16f) + new Vector2(Main.offScreenRange);
            EffectDrawing.DrawGodRayPillar(
                worldBasePos: drawWorldPos,
                heightPx: 110f,
                baseWidthPx: 36f,
                spreadAngle: 0.24f,
                darkColor: new Color(46, 22, 4),
                primaryColor: new Color(255, 205, 70),
                coreColor: new Color(255, 250, 225),
                intensity: 0.85f,
                transformMatrix: Matrix.Identity
            );
        }
        return false;
    }
}
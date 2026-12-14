#nullable enable
using helluvia01.Content.Mechanics.Tower.Runtime;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace helluvia01.Content.Tiles.Tower;

/// Твёрдый неразрушимый монолит (используется ТОЛЬКО в нижних ~40 тайлах башни и внутри боевых этажей).
public sealed class TowerMonolithTile : ModTile
{
    public override string Texture => "Terraria/Images/Tiles_" + TileID.ObsidianBrick;

    public override void SetStaticDefaults()
    {
        Main.tileSolid[Type] = true;
        Main.tileMergeDirt[Type] = false;
        Main.tileBlockLight[Type] = true;
        Main.tileNoSunLight[Type] = true;

        MineResist = 999f;
        MinPick = 9999;
        DustType = DustID.Obsidian;
        HitSound = SoundID.Tink;

        AddMapEntry(new Color(24, 8, 14), Language.GetText("Mods.helluvia01.Tiles.TowerMonolithTile.MapEntry"));
    }

    public override bool CanKillTile(int i, int j, ref bool blockDamaged) => false;
    public override bool CanExplode(int i, int j) => false;
}

/// Проходимый (БЕЗ коллизии) готический камень для всей верхней части башни (> 40 тайлов от земли).
public sealed class TowerSpireBrickTile : ModTile
{
    public override string Texture => "helluvia01/Content/Items/GothicDecor/Tiles/GothicSet02TilesGothicBrickTile";

    public override void SetStaticDefaults()
    {
        Main.tileSolid[Type] = false;
        Main.tileMergeDirt[Type] = false;
        Main.tileBlockLight[Type] = false;
        Main.tileNoSunLight[Type] = false;

        MineResist = 999f;
        MinPick = 9999;
        DustType = DustID.Obsidian;

        AddMapEntry(new Color(32, 12, 20));
    }

    public override bool TileFrame(int i, int j, ref bool resetFrame, ref bool noBreak)
    {
        Tile tile = Main.tile[i, j];
        tile.TileFrameX = (short)((i & 1) * 18);
        tile.TileFrameY = (short)((j & 1) * 18);
        return false;
    }

    public override bool CanKillTile(int i, int j, ref bool blockDamaged) => false;
    public override bool CanExplode(int i, int j) => false;
}

/// Проходимый (БЕЗ коллизии) камень с багровыми прожилками для верхних ярусов башни (> 40 тайлов от земли).
public sealed class TowerSpireCrackedTile : ModTile
{
    public override string Texture => "helluvia01/Content/Items/GothicDecor/Tiles/GothicSet01TilesCrackedGlowTile";

    public override void SetStaticDefaults()
    {
        Main.tileSolid[Type] = false;
        Main.tileMergeDirt[Type] = false;
        Main.tileBlockLight[Type] = false;
        Main.tileLighted[Type] = true;

        MineResist = 999f;
        MinPick = 9999;
        DustType = DustID.CrimsonTorch;

        AddMapEntry(new Color(64, 14, 24));
    }

    public override bool TileFrame(int i, int j, ref bool resetFrame, ref bool noBreak)
    {
        Tile tile = Main.tile[i, j];
        tile.TileFrameX = (short)((i & 1) * 18);
        tile.TileFrameY = (short)((j & 1) * 18);
        return false;
    }

    public override bool CanKillTile(int i, int j, ref bool blockDamaged) => false;
    public override bool CanExplode(int i, int j) => false;

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        r = 0.22f;
        g = 0.06f;
        b = 0.32f;
    }
}

/// Проходимый (БЕЗ коллизии) светящийся рубиновый витраж для стрельчатых окон и окна-розы башни.
public sealed class TowerStainedGlassTile : ModTile
{
    public override string Texture => "Terraria/Images/Tiles_" + TileID.RubyGemspark;

    public override void SetStaticDefaults()
    {
        Main.tileSolid[Type] = false;
        Main.tileMergeDirt[Type] = false;
        Main.tileBlockLight[Type] = false;
        Main.tileLighted[Type] = true;

        MineResist = 999f;
        MinPick = 9999;
        DustType = DustID.GemRuby;;

        AddMapEntry(new Color(220, 24, 54));
    }

    public override bool CanKillTile(int i, int j, ref bool blockDamaged) => false;
    public override bool CanExplode(int i, int j) => false;

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        r = 0.92f;
        g = 0.10f;
        b = 0.22f;
    }

    public override void PostDraw(int i, int j, SpriteBatch spriteBatch)
    {
        if ((i + j) % 2 != 0)
            return;

        Vector2 screenPos = new Vector2(i * 16f + 8f, j * 16f + 8f) - Main.screenPosition + new Vector2(Main.offScreenRange);
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        spriteBatch.Draw(
            bloom,
            screenPos,
            null,
            EffectDrawing.Emission(new Color(240, 24, 56), 0.22f),
            0f,
            bloom.Size() * 0.5f,
            28f / bloom.Width,
            SpriteEffects.None,
            0f
        );
    }
}

public sealed class TowerMonolithWall : ModWall
{
    public override string Texture => "Terraria/Images/Wall_" + WallID.ObsidianBrick;

    public override void SetStaticDefaults()
    {
        Main.wallHouse[Type] = false;
        DustType = DustID.Obsidian;
        AddMapEntry(new Color(16, 4, 10));
    }

    public override bool CanExplode(int i, int j) => false;
    public override void KillWall(int i, int j, ref bool fail) => fail = true;

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        r = 0.22f;
        g = 0.05f;
        b = 0.09f;
    }
}

public sealed class TowerCrimsonGlassWall : ModWall
{
    public override string Texture => "Terraria/Images/Wall_" + WallID.RedStainedGlass;

    public override void SetStaticDefaults()
    {
        Main.wallHouse[Type] = false;
        DustType = DustID.GemRuby;
        AddMapEntry(new Color(175, 18, 44));
    }

    public override bool CanExplode(int i, int j) => false;
    public override void KillWall(int i, int j, ref bool fail) => fail = true;

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        r = 0.72f;
        g = 0.08f;
        b = 0.18f;
    }
}

public sealed class TowerRelicChestTile : ModTile
{
    public override string Texture => "Terraria/Images/Tiles_" + TileID.Containers;

    public override void SetStaticDefaults()
    {
        Main.tileSolid[Type] = false;
        Main.tileFrameImportant[Type] = true;
        Main.tileNoAttach[Type] = true;
        Main.tileLighted[Type] = true;

        DustType = DustID.CrimsonTorch;
        AddMapEntry(new Color(220, 32, 64), Language.GetText("Mods.helluvia01.Tiles.TowerRelicChestTile.MapEntry"));
    }

    public override bool CanKillTile(int i, int j, ref bool blockDamaged) => false;
    public override bool CanExplode(int i, int j) => false;

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        r = 0.65f;
        g = 0.08f;
        b = 0.16f;
    }

    public override bool RightClick(int i, int j)
    {
        Player player = Main.LocalPlayer;
        SoundEngine.PlaySound(SoundID.Unlock, new Vector2(i * 16f, j * 16f));
        TowerNetHandler.RequestOpenTowerChest(i, j, player.whoAmI);
        return true;
    }

    public override void MouseOver(int i, int j)
    {
        Player player = Main.LocalPlayer;
        player.noThrow = 2;
        player.cursorItemIconEnabled = true;
        player.cursorItemIconID = ItemID.CrimsonChest;
    }

    public override void PostDraw(int i, int j, SpriteBatch spriteBatch)
    {
        Vector2 worldPos = new(i * 16f + 8f, j * 16f + 8f);
        Vector2 screenPos = worldPos - Main.screenPosition + new Vector2(Main.offScreenRange);
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        spriteBatch.Draw(
            bloom,
            screenPos,
            null,
            EffectDrawing.Emission(new Color(235, 28, 58), 0.35f),
            0f,
            bloom.Size() * 0.5f,
            34f / bloom.Width,
            SpriteEffects.None,
            0f
        );
    }
}

public sealed class TowerSanctumAltarTile : ModTile
{
    public override string Texture => "Terraria/Images/Tiles_" + TileID.DemonAltar;

    public override void SetStaticDefaults()
    {
        Main.tileSolid[Type] = false;
        Main.tileFrameImportant[Type] = true;
        Main.tileLighted[Type] = true;
        AddMapEntry(new Color(255, 195, 65), Language.GetText("Mods.helluvia01.Tiles.TowerSanctumAltarTile.MapEntry"));
    }

    public override bool CanKillTile(int i, int j, ref bool blockDamaged) => false;
    public override bool CanExplode(int i, int j) => false;

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        r = 0.85f;
        g = 0.55f;
        b = 0.15f;
    }

    public override bool RightClick(int i, int j)
    {
        TowerNetHandler.RequestTriggerSanctum(i, j, Main.LocalPlayer.whoAmI);
        return true;
    }
}

public sealed class TowerGateSealTile : ModTile
{
    public override string Texture => "Terraria/Images/Tiles_" + TileID.TeamBlockRed;

    public override void SetStaticDefaults()
    {
        Main.tileSolid[Type] = true;
        Main.tileBlockLight[Type] = false;
        AddMapEntry(new Color(235, 22, 54));
    }

    public override bool CanKillTile(int i, int j, ref bool blockDamaged) => false;
    public override bool CanExplode(int i, int j) => false;

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        if (TowerRunSystem.IsFloorCleared)
            return;

        r = 0.85f;
        g = 0.10f;
        b = 0.22f;
    }

    public override bool PreDraw(int i, int j, SpriteBatch spriteBatch)
    {
        if (TowerRunSystem.IsFloorCleared)
            return false;

        Vector2 screenPos = new Vector2(i * 16f + 8f, j * 16f + 8f) - Main.screenPosition + new Vector2(Main.offScreenRange);
        Texture2D beam = EffectDrawing.SoftBeamRibbon;
        float pulse = 0.78f + 0.22f * System.MathF.Sin(Main.GlobalTimeWrappedHourly * 8f + i * 0.7f);

        spriteBatch.Draw(
            beam,
            screenPos,
            null,
            EffectDrawing.Emission(new Color(240, 24, 56), 0.90f * pulse),
            0f,
            beam.Size() * 0.5f,
            new Vector2(18f / beam.Width, 24f / beam.Height),
            SpriteEffects.None,
            0f
        );

        return false;
    }
}

public sealed class TowerProtectionGlobalTile : GlobalTile
{
    public override bool CanKillTile(int i, int j, int type, ref bool blockDamaged) =>
        !TowerRunSystem.IsInsideTowerBounds(i, j);

    public override bool CanExplode(int i, int j, int type) =>
        !TowerRunSystem.IsInsideTowerBounds(i, j);

    public override bool CanPlace(int i, int j, int type) =>
        !TowerRunSystem.IsInsideTowerBounds(i, j);
}
public sealed class TowerSolidCrackedTile : ModTile
{
    public override string Texture => "Terraria/Images/Tiles_" + TileID.CrimtaneBrick;

    public override void SetStaticDefaults()
    {
        Main.tileSolid[Type] = true;
        Main.tileMergeDirt[Type] = false;
        Main.tileBlockLight[Type] = true;
        Main.tileLighted[Type] = true;

        MineResist = 999f;
        MinPick = 9999;
        DustType = DustID.CrimsonTorch;
        HitSound = SoundID.Tink;

        AddMapEntry(new Color(58, 12, 22));
    }

    public override bool CanKillTile(int i, int j, ref bool blockDamaged) => false;
    public override bool CanExplode(int i, int j) => false;

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        r = 0.25f;
        g = 0.03f;
        b = 0.06f;
    }
}
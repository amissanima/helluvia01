#nullable enable
using helluvia01.Content.Mechanics.Tower.Runtime;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace helluvia01.Content.Tiles.Tower;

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

        AddMapEntry(new Color(22, 6, 12), Language.GetText("Mods.helluvia01.Tiles.TowerMonolithTile.MapEntry"));
    }

    public override bool CanKillTile(int i, int j, ref bool blockDamaged) => false;
    public override bool CanExplode(int i, int j) => false;
    public override bool Slope(int i, int j) => false;
}

public sealed class TowerMonolithWall : ModWall
{
    public override string Texture => "Terraria/Images/Wall_" + WallID.ObsidianBrick;

    public override void SetStaticDefaults()
    {
        Main.wallHouse[Type] = false;
        DustType = DustID.Obsidian;
        AddMapEntry(new Color(14, 3, 8));
    }

    public override bool CanExplode(int i, int j) => false;
    public override void KillWall(int i, int j, ref bool fail) => fail = true;
}

/// Периодический кастомный сундук в комнатах башни.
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

        // Запрос на сервер (или локальное открытие в синглплеере) для выдачи лута из TowerLootRegistry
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
        Vector2 worldPos = new Vector2(i * 16f + 8f, j * 16f + 8f);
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

/// Алтарь Sanctum для принятия благословений и проклятий.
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

/// Барьерная печать между этажами (пропускает игрока только после зачистки этажа).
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
}

/// Глобальная защита от разрушения/строительства внутри границ башни для любых инструментов и модов.
public sealed class TowerProtectionGlobalTile : GlobalTile
{
    public override bool CanKillTile(int i, int j, int type, ref bool blockDamaged) =>
        !TowerRunSystem.IsInsideTowerBounds(i, j);

    public override bool CanExplode(int i, int j, int type) =>
        !TowerRunSystem.IsInsideTowerBounds(i, j);

    public override bool CanPlace(int i, int j, int type) =>
        !TowerRunSystem.IsInsideTowerBounds(i, j);
}
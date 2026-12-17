using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework.Graphics;

namespace helluvia01.Content.Mechanics.HolyMountain;

public sealed class HolyMountainStone : ModTile
{
    public override string Texture => "Terraria/Images/Tiles_" + TileID.MarbleBlock;

    public override void SetStaticDefaults()
    {
        Main.tileSolid[Type] = true;
        Main.tileBlockLight[Type] = true;
        Main.tileNoSunLight[Type] = true;
        MineResist = 999f;
        MinPick = 9999;
        AddMapEntry(new Color(170, 158, 136));
    }

    public override bool CanKillTile(int i, int j, ref bool blockDamaged) => false;
    public override bool CanExplode(int i, int j) => false;
    public override bool Slope(int i, int j) => false;
}

public sealed class HolyMountainWall : ModWall
{
    public override string Texture => "Terraria/Images/Wall_" + WallID.MarbleBlock;

    public override void SetStaticDefaults()
    {
        Main.wallHouse[Type] = false;
        AddMapEntry(new Color(86, 78, 63));
    }

    public override bool CanExplode(int i, int j) => false;
    public override void KillWall(int i, int j, ref bool fail) => fail = true;
    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        r = 0.35f;
        g = 0.30f;
        b = 0.22f;
    }
}
public sealed class HolyMountainAzothTile : ModTile
{
    public override string Texture => "Terraria/Images/Tiles_" + TileID.AmethystGemspark;

    public override void SetStaticDefaults()
    {
        Main.tileSolid[Type] = false;
        Main.tileFrameImportant[Type] = true;
        Main.tileNoAttach[Type] = true;
        Main.tileLighted[Type] = true;

        AddMapEntry(new Color(190, 210, 255));
    }

    public override bool CanKillTile(int i, int j, ref bool blockDamaged) => false;
    public override bool CanExplode(int i, int j) => false;

    public override void NearbyEffects(int i, int j, bool closer)
    {
        Lighting.AddLight(new Vector2(i * 16f, j * 16f), 0.40f, 0.46f, 0.62f);
    }

    public override void PostDraw(int i, int j, SpriteBatch spriteBatch)
    {
        Vector2 center = new Vector2(i * 16f + 8f, j * 16f + 8f) - Main.screenPosition + new Vector2(Main.offScreenRange);
        float time = (float)Main.GlobalTimeWrappedHourly;

        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D ringA = EffectDrawing.SeraphicRuneRing;
        Texture2D ringB = EffectDrawing.CalligraphyEnsoRing;
        Texture2D shock = EffectDrawing.SoftShockwaveRing;
        Texture2D beam = EffectDrawing.SoftBeamRibbon;

        // Ядро света
        spriteBatch.Draw(
            bloom,
            center,
            null,
            EffectDrawing.Emission(new Color(220, 235, 255), 0.95f),
            0f,
            bloom.Size() * 0.5f,
            58f / bloom.Width,
            SpriteEffects.None,
            0f
        );

        // Внешний мягкий ореол
        spriteBatch.Draw(
            bloom,
            center,
            null,
            EffectDrawing.Emission(new Color(175, 200, 255), 0.42f),
            0f,
            bloom.Size() * 0.5f,
            92f / bloom.Width,
            SpriteEffects.None,
            0f
        );

        // Большое кольцо
        spriteBatch.Draw(
            ringA,
            center,
            null,
            EffectDrawing.Emission(new Color(230, 220, 185), 0.55f),
            time * 0.38f,
            ringA.Size() * 0.5f,
            98f / ringA.Width,
            SpriteEffects.None,
            0f
        );

        // Внутреннее кольцо
        spriteBatch.Draw(
            ringB,
            center,
            null,
            EffectDrawing.Emission(new Color(210, 235, 255), 0.50f),
            -time * 0.55f,
            ringB.Size() * 0.5f,
            56f / ringB.Width,
            SpriteEffects.None,
            0f
        );

        // Едва заметная пульсация
        float pulseScale = 68f + (float)System.Math.Sin(time * 2.1f) * 6f;
        spriteBatch.Draw(
            shock,
            center,
            null,
            EffectDrawing.Emission(new Color(205, 225, 255), 0.22f),
            0f,
            shock.Size() * 0.5f,
            pulseScale / shock.Width,
            SpriteEffects.None,
            0f
        );

        // Вертикальный мягкий столб
        spriteBatch.Draw(
            beam,
            center,
            null,
            EffectDrawing.Emission(new Color(235, 240, 255), 0.22f),
            MathHelper.PiOver2,
            beam.Size() * 0.5f,
            new Vector2(140f / beam.Width, 0.95f),
            SpriteEffects.None,
            0f
        );
    }
}

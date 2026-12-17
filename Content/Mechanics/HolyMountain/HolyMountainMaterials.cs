using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework.Graphics;

namespace helluvia01.Content.Mechanics.HolyMountain;

public sealed class HolyMountainStone : HolyMountainMasonryTile
{
    protected override int Material => 0;
    protected override Color MapColor => new(126, 116, 85);
}

public sealed class HolyMountainWeatheredStone : HolyMountainMasonryTile
{
    protected override int Material => 1;
    protected override Color MapColor => new(116, 109, 82);
}

public sealed class HolyMountainCornice : HolyMountainMasonryTile
{
    protected override int Material => 2;
    protected override Color MapColor => new(158, 140, 97);
}

public sealed class HolyMountainPillar : HolyMountainMasonryTile
{
    protected override int Material => 3;
    protected override Color MapColor => new(143, 128, 91);
}

public sealed class HolyMountainReliefStone : HolyMountainMasonryTile
{
    protected override int Material => 4;
    protected override Color MapColor => new(143, 126, 85);
}

public sealed class HolyMountainRubbleStone : HolyMountainMasonryTile
{
    protected override int Material => 5;
    protected override Color MapColor => new(109, 100, 77);
}

public sealed class HolyMountainRecessWall : HolyMountainMasonryWall
{
    protected override int Material => 6;
    protected override Color MapColor => new(61, 63, 53);
    protected override Vector3 Ambient => new(0.035f, 0.033f, 0.028f);
}

public sealed class HolyMountainWall : HolyMountainMasonryWall
{
    protected override int Material => 7;
    protected override Color MapColor => new(84, 79, 60);
    protected override Vector3 Ambient => new(0.095f, 0.078f, 0.058f);
}

public sealed class HolyMountainTempleWall : HolyMountainMasonryWall
{
    protected override int Material => 8;
    protected override Color MapColor => new(79, 83, 81);
    protected override Vector3 Ambient => new(0.070f, 0.080f, 0.092f);
}

public sealed class HolyMountainReliefWall : HolyMountainMasonryWall
{
    protected override int Material => 9;
    protected override Color MapColor => new(99, 91, 69);
    protected override Vector3 Ambient => new(0.10f, 0.082f, 0.060f);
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

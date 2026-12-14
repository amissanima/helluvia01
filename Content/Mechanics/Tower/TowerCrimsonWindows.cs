#nullable enable
using helluvia01.Content.Items.GothicDecor;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;

namespace helluvia01.Content.Tiles.Tower;

// Отдельные тайлы башни. Обычные предметы CrimsonDecor сохраняют свои размеры.
public abstract class TowerCrimsonWindowTile : CrimsonDecorTile
{
    protected override GothicAnchor Mount => GothicAnchor.Wall;
    private Texture2D? _glass;

    // Собираем витраж один раз, пропуская межкадровые отступы атласа.
    // Удваиваем пиксели до отрисовки, чтобы фильтр тайлов не размывал переплёт.
    private Texture2D BuildGlass()
    {
        Texture2D atlas = TextureAssets.Tile[Type].Value;
        var source = new Color[atlas.Width * atlas.Height];
        atlas.GetData(source);
        int width = Columns * 16;
        int height = Rows * 16;
        var pixels = new Color[width * height];
        static int Source(int pixel) => pixel / 32 * 18 + pixel % 32 / 2;
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                pixels[y * width + x] = source[Source(y) * atlas.Width + Source(x)];

        var glass = new Texture2D(atlas.GraphicsDevice, width, height);
        glass.SetData(pixels);
        return glass;
    }

    public override void Unload()
    {
        if (_glass is { } glass)
            Main.QueueMainThreadAction(glass.Dispose);
        _glass = null;
    }

    public override bool PreDraw(int i, int j, SpriteBatch spriteBatch)
    {
        Tile tile = Main.tile[i, j];
        if (_glass == null || _glass.IsDisposed)
            _glass = BuildGlass();
        var src = new Rectangle(tile.TileFrameX / 18 * 16, tile.TileFrameY / 18 * 16, 16, 16);
        DrawCenteredSlice(i, j, spriteBatch, _glass, src);
        return false;
    }

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        // Увеличиваем рисунок, сохраняя прежнюю область излучения в центре окна.
        Tile tile = Main.tile[i, j];
        int x = tile.TileFrameX / 18;
        int y = tile.TileFrameY / 18;
        if (x >= Columns / 4 && x < Columns / 4 + Columns / 2 && y >= Rows / 2 - 2 && y < Rows / 2 + 2)
            base.ModifyLight(i, j, ref r, ref g, ref b);
    }
}

public sealed class TowerLancetWindowTile : TowerCrimsonWindowTile
{
    public override string Texture => "helluvia01/Content/Items/GothicDecor/Tiles/" + nameof(CrimsonDecorLancetWindowTile);
    protected override int Columns => 6;
    protected override int Rows => 12;
}

public sealed class TowerRoseWindowTile : TowerCrimsonWindowTile
{
    public override string Texture => "helluvia01/Content/Items/GothicDecor/Tiles/" + nameof(CrimsonDecorRoseWindowTile);
    protected override int Columns => 8;
    protected override int Rows => 8;
}

using Microsoft.Xna.Framework;

namespace helluvia01.Content.Mechanics.HolyMountain;

internal static class HolyMountainLayout
{
    public const int Width = 640;
    public const int Height = 300;

    public const int FloorY = 174;
    public const int CeilingY = 104;

    // Walkable library balconies on either side of the sacred axis.
    public const int GalleryY = 146;
    public const int GalleryLeftStart = 69;
    public const int GalleryLeftEnd = 101; // exclusive
    public const int GalleryRightStart = 126;
    public const int GalleryRightEnd = 161; // exclusive

    public const int PassageWidth = 64;
    public const int PassageHeight = 22;

    public const int GateX = 178 + PassageWidth;

    public static readonly Point Spawn = new(86, FloorY - 1);

    // Левая "священная" комната
    public static readonly Rectangle Sanctuary = new(48, CeilingY - 6, 130, FloorY - CeilingY + 6);

    // Сжатый переход
    public static readonly Rectangle Passage = new(178, FloorY - PassageHeight, PassageWidth, PassageHeight);

    // Правая комната Azoth
    public static readonly Rectangle Work = new(GateX, CeilingY - 34, 166, FloorY - CeilingY + 34);

    public static readonly Point SanctuaryDaisCenter = new(112, FloorY - 1);
    public static readonly Point PassageCenter = new(Passage.Left + Passage.Width / 2, Passage.Top + Passage.Height / 2);
    public static readonly Point AzothAnchor = new(Work.Left + Work.Width / 2, FloorY - 8);
}
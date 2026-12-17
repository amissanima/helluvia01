using Microsoft.Xna.Framework;

namespace helluvia01.Content.Mechanics.HolyMountain;

internal static class HolyMountainLayout
{
    public const int Width = 640;
    public const int Height = 300;
    public const int FloorY = 174;
    public const int CeilingY = 104;
    public const int PassageWidth = 64;
    public const int PassageHeight = 22;
    public const int GateX = 178 + PassageWidth;
    public static readonly Point Spawn = new(80, FloorY - 1);
    public static readonly Rectangle Sanctuary = new(48, CeilingY, 130, FloorY - CeilingY);
    public static readonly Rectangle Passage = new(178, FloorY - PassageHeight, PassageWidth, PassageHeight);
    public static readonly Rectangle Work = new(GateX, CeilingY - 30, 148, FloorY - CeilingY + 30);
}

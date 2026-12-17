using Microsoft.Xna.Framework;

namespace helluvia01.Content.Mechanics.HolyMountain;

internal static class HolyMountainLayout
{
    public const int Width = 640;
    public const int Height = 300;
    public const int FloorY = 174;
    public const int CeilingY = 104;
    public const int GateX = 444;
    public static readonly Point Spawn = new(80, FloorY - 1);
    public static readonly Rectangle Sanctuary = new(48, CeilingY, 130, FloorY - CeilingY);
    public static readonly Rectangle Passage = new(178, CeilingY + 20, 266, FloorY - CeilingY - 20);
    public static readonly Rectangle Work = new(444, CeilingY - 30, 148, FloorY - CeilingY + 30);
}

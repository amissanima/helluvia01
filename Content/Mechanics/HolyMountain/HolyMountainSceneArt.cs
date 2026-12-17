#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.HolyMountain;

// Scene-space props. The art is baked once into transparent pixel sprites, then
// sampled in the wall pass. There are no foreground tiles, anchors or hitboxes.
public sealed class HolyMountainSceneArt : ModSystem
{
    private const int PixelScale = 1;
    private const int LightFloor = 164;
    internal static bool Enabled = true;

    private enum Kind { BrokenColumn, Slab, Books, Urn, Reliquary, Chain, Cloth, Rubble, Mourner, VesselRack, FallenStatue, Bones, Root }
    private readonly record struct Placement(Kind Kind, Rectangle Bounds, bool Flip, Color Tint);
    private static readonly Dictionary<Kind, Texture2D> Textures = new();
    private static readonly Dictionary<Point, List<Placement>> Cells = new();
    private static bool _indexed;

    private static readonly Color Warm = new(239, 235, 216);
    private static readonly Color Cold = new(208, 219, 214);
    private static readonly Color Dark = new(211, 205, 187);
    private static readonly Color Outline = new(58, 56, 49);
    private static readonly Color Shade = new(76, 72, 62);
    private static readonly Color Stone = new(112, 108, 91);
    private static readonly Color Edge = new(143, 137, 112);
    private static readonly Color Ivory = new(151, 143, 121);
    private static readonly Color Brass = new(112, 98, 67);
    private static readonly Color Gold = new(153, 133, 88);
    private static readonly Color Cloth = new(77, 59, 52);

    // Native one-world-pixel art. Positions are independent of the tile grid.
    // Later entries are nearer; pieces may overlap without replacing each other.
    private static void Index()
    {
        if (_indexed)
            return;
        _indexed = true;
        int f = HolyMountainLayout.FloorY;
        int a = HolyMountainLayout.AzothAnchor.X;
        int s = HolyMountainLayout.SanctuaryDaisCenter.X;

        // Sanctuary: an asymmetric archaeological ruin, not a display of furniture.
        Add(Kind.Root, 71, f - 12, 0, 0, false, Dark);
        Add(Kind.Root, 150, f - 19, 0, 0, true, Dark);
        Add(Kind.BrokenColumn, 75, f, 0, 0, false, Dark);
        Add(Kind.FallenStatue, 83, f, -4, 0, true, Dark);
        Add(Kind.Mourner, s - 22, f, 4, 0, false, Warm);
        Add(Kind.Cloth, s - 25, f - 19, 0, 0, false, Dark);
        Add(Kind.Slab, s - 4, f, -6, 0, true, Dark);
        Add(Kind.Books, s - 2, f, 2, 0, false, Warm);
        Add(Kind.Reliquary, s, f - 9, 0, 0, false, Dark);
        Add(Kind.VesselRack, s + 20, f, 5, 0, true, Dark);
        Add(Kind.Chain, s + 28, f - 17, 0, 0, true, Dark);
        Add(Kind.Rubble, 74, f, 0, 0, false, Dark);
        Add(Kind.Bones, 98, f, 5, 0, true, Dark);
        Add(Kind.Rubble, 147, f, 6, 0, true, Warm);
        Add(Kind.Rubble, 153, f, -8, 0, false, Dark);
        Add(Kind.BrokenColumn, 156, f, -6, 0, true, Dark);
        Add(Kind.Bones, 164, f, 3, 0, false, Dark);

        // Bridge: remnants of suspended machinery and small fragments.
        int p = HolyMountainLayout.PassageCenter.X;
        Add(Kind.Chain, p - 8, f - 12, 0, 0, false, Dark);
        Add(Kind.Chain, p - 5, f - 15, 2, 0, true, Dark);
        Add(Kind.Root, p + 6, f - 10, 2, 0, true, Dark);
        Add(Kind.FallenStatue, p + 14, f, 0, 0, true, Dark);
        Add(Kind.Rubble, p - 19, f, 4, 0, false, Dark);
        Add(Kind.Bones, p + 21, f, 0, 0, true, Dark);
        Add(Kind.Root, p - 21, f + 15, 0, 0, false, Dark);
        Add(Kind.Root, p + 19, f + 21, 0, 0, true, Dark);

        // Temple: two eroded guardians, differentiated ground detail.
        Add(Kind.Mourner, a - 49, f, 0, 0, false, Cold);
        Add(Kind.Mourner, a + 49, f, 0, 0, true, Cold);
        Add(Kind.Reliquary, a - 26, f, 0, 0, false, Cold);
        Add(Kind.Slab, a + 27, f, 0, 0, true, Cold);
        Add(Kind.Cloth, a - 37, f - 19, 0, 0, true, Dark);
        Add(Kind.Chain, a + 37, f - 14, 0, 0, false, Dark);
        Add(Kind.Books, a - 23, f, 4, 0, false, Warm);
        Add(Kind.VesselRack, a + 33, f, 0, 0, false, Cold);
        Add(Kind.Rubble, a - 62, f, 0, 0, true, Dark);
        Add(Kind.FallenStatue, a + 60, f, 0, 0, false, Dark);
        Add(Kind.Urn, a - 57, f, 0, 0, false, Dark);

        Add(Kind.Slab, 83, 232, 0, 0, true, Dark);
        Add(Kind.Bones, 88, 232, 0, 0, false, Dark);
        Add(Kind.Books, 110, 232, 0, 0, false, Warm);
        Add(Kind.VesselRack, 137, 232, 0, 0, false, Warm);
    }

    private static (int W, int H) Size(Kind kind) => kind switch
    {
        Kind.BrokenColumn => (62, 156),
        Kind.Slab => (70, 82),
        Kind.Books => (62, 36),
        Kind.Urn => (46, 70),
        Kind.Reliquary => (76, 126),
        Kind.Chain => (22, 116),
        Kind.Cloth => (52, 132),
        Kind.Mourner => (88, 220),
        Kind.VesselRack => (92, 48),
        Kind.FallenStatue => (126, 62),
        Kind.Bones => (64, 19),
        Kind.Root => (46, 94),
        _ => (90, 25)
    };

    private static void Add(Kind kind, int tileX, int bottomTile, int dx, int dy, bool flip, Color tint)
    {
        var (w, h) = Size(kind);
        var bounds = new Rectangle(tileX * 16 + 8 + dx - w * PixelScale / 2, bottomTile * 16 + dy - h * PixelScale,
            w * PixelScale, h * PixelScale);
        // Cell slicing preserves exact native pixels even on odd offsets.
        var prop = new Placement(kind, bounds, flip, tint);
        for (int y = bounds.Top / 16; y <= (bounds.Bottom - 1) / 16; y++)
        for (int x = bounds.Left / 16; x <= (bounds.Right - 1) / 16; x++)
        {
            Point key = new(x, y);
            if (!Cells.TryGetValue(key, out var stack))
                Cells[key] = stack = new List<Placement>(2);
            stack.Add(prop);
        }
    }

    internal static void DrawWallCell(int i, int j, SpriteBatch batch)
    {
        if (!Enabled || Main.dedServ)
            return;
        Index();
        if (!Cells.TryGetValue(new Point(i, j), out var stack))
            return;

        Rectangle cell = new(i * 16, j * 16, 16, 16);
        Vector2 offset = Main.drawToScreen ? Vector2.Zero : new Vector2(Main.offScreenRange);
        Color light = Lighting.GetColor(i, j);
        foreach (Placement prop in stack)
        {
            Rectangle part = Rectangle.Intersect(cell, prop.Bounds);
            if (part.Width <= 0 || part.Height <= 0)
                continue;
            Texture2D tex = GetTexture(prop.Kind);
            int sx = (part.X - prop.Bounds.X) / PixelScale;
            int sy = (part.Y - prop.Bounds.Y) / PixelScale;
            int sw = part.Width / PixelScale;
            int sh = part.Height / PixelScale;
            if (prop.Flip)
                sx = tex.Width - sx - sw;
            Color tint = new(
                Math.Max((int)light.R, LightFloor) * prop.Tint.R / 255,
                Math.Max((int)light.G, LightFloor) * prop.Tint.G / 255,
                Math.Max((int)light.B, LightFloor) * prop.Tint.B / 255);
            batch.Draw(tex, new Vector2(part.X, part.Y) - Main.screenPosition + offset,
                new Rectangle(sx, sy, sw, sh), tint, 0f, Vector2.Zero, PixelScale,
                prop.Flip ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);
        }
    }

    private static Texture2D GetTexture(Kind kind)
    {
        if (Textures.TryGetValue(kind, out var texture))
            return texture;
        var (w, h) = Size(kind);
        var c = new Canvas(w, h);
        switch (kind)
        {
            case Kind.BrokenColumn:
                c.Box(4, 145, 54, 11, Outline);
                c.Box(7, 146, 48, 5, Edge); c.Box(10, 139, 42, 8, Stone);
                c.Poly(Outline, 13,139, 13,21, 19,17, 24,4, 31,12, 38,7, 47,25, 49,139);
                c.Poly(Stone, 15,136, 15,23, 20,20, 25,8, 31,15, 37,11, 45,27, 47,136);
                for (int x = 19; x < 44; x += 8)
                { c.Box(x, 29, 3, 105, Shade); c.Box(x + 3, 29, 2, 105, Edge); }
                c.Box(10, 132, 42, 6, Edge); c.Box(8, 137, 46, 3, Shade);
                c.Line(18, 48, 31, 59, Shade, 2); c.Line(31,59,25,75,Shade,2);
                c.Line(25,75,42,88,Shade,1); c.Line(37,112,47,121,Outline,1);
                break;
            case Kind.Slab:
                c.Poly(Outline, 3,81, 12,18, 18,8, 40,3, 58,17, 65,80);
                c.Poly(Stone, 6,78, 15,19, 21,11, 40,7, 55,19, 62,78);
                c.Poly(Shade, 12,78, 21,23, 39,13, 51,23, 57,78);
                c.Poly(Stone, 15,75, 24,25, 39,16, 48,26, 54,75);
                c.Line(23,25,39,17,Edge,2); c.Line(39,17,48,27,Edge,1);
                c.Line(34,30,31,59,Ivory,1); c.Line(22,45,45,43,Edge,1);
                c.Line(46,28,38,48,Outline,1); c.Line(38,48,48,60,Outline,1);
                c.Box(12, 72, 43, 4, Edge);
                break;
            case Kind.Books:
                Book(c, 3, 25, 47, 10, Cloth); Book(c, 9, 16, 49, 10, Shade);
                Book(c, 2, 7, 42, 10, new Color(58, 70, 65));
                c.Poly(Outline, 43,33, 47,8, 54,8, 59,33);
                c.Poly(Cloth, 45,31, 49,10, 53,10, 57,31);
                c.Line(49,13,55,29,Gold,1);
                break;
            case Kind.Urn:
                c.Box(10, 65, 26, 5, Outline); c.Box(13, 64, 20, 3, Edge);
                c.Poly(Outline, 15,64, 10,56, 5,30, 9,22, 17,19, 17,10, 12,7, 12,3, 34,3, 34,7, 29,10, 29,19, 37,22, 41,30, 36,56, 31,64);
                c.Poly(Stone, 17,62, 12,54, 8,30, 12,24, 20,20, 20,10, 26,10, 26,20, 34,24, 38,30, 34,54, 29,62);
                c.Poly(Edge, 13,30, 19,25, 17,48, 20,58, 14,51);
                c.Box(14, 5, 18, 3, Gold); c.Box(11, 31, 24, 2, Brass);
                c.Box(12, 47, 22, 2, Brass); c.Line(17,38,29,38,Brass,1);
                c.Line(19,40,27,40,Edge,1); c.Line(30,24,25,34,Shade,1);
                c.Line(25,34,31,43,Shade,1);
                break;
            case Kind.Reliquary:
                c.Box(2, 118, 72, 8, Outline); c.Box(5, 118, 66, 4, Edge);
                c.Poly(Outline, 8,117, 8,40, 16,22, 38,2, 60,22, 68,40, 68,117);
                c.Poly(Stone, 11,115, 11,41, 19,24, 38,6, 57,24, 65,41, 65,115);
                c.Poly(Shade, 19,111, 19,43, 25,31, 38,16, 51,31, 57,43, 57,111);
                c.Line(15,40,38,11,Edge,2); c.Line(38,11,61,40,Edge,2);
                c.Box(13, 44, 4, 64, Edge); c.Box(59,44,4,64,Edge);
                c.Box(20,106,36,5,Brass); c.Box(24,101,28,5,Stone);
                c.Poly(Outline,26,84,27,58,32,47,38,43,44,48,49,59,50,84);
                c.Poly(Stone,29,82,30,59,34,49,38,46,42,50,46,60,47,82);
                c.Box(35,53,6,7,Shade); c.Box(34,68,8,3,Edge);
                c.Line(33,70,30,80,Shade,1); c.Line(42,70,45,80,Shade,1);
                c.Line(38,40,38,27,Gold,1); c.Line(30,87,46,87,Gold,1);
                c.Box(10, 112, 56, 4, Edge);
                break;
            case Kind.Chain:
                for (int y = 0; y < 101; y += 10)
                {
                    int x = 7 + (y / 10 % 2) * 2;
                    c.Box(x, y, 8, 13, Outline); c.Box(x + 2, y + 2, 4, 8, Brass);
                    c.Box(x + 3, y + 3, 2, 6, Color.Transparent);
                    c.Box(x + 1, y + 1, 2, 8, Edge);
                }
                c.Diamond(11,108,8,8,Outline); c.Diamond(11,108,6,6,Brass);
                c.Diamond(11,108,3,4,Shade);
                break;
            case Kind.Cloth:
                c.Box(1, 2, 50, 5, Outline); c.Box(2, 2, 48, 2, Brass);
                c.Poly(Outline, 6,6, 46,6, 45,113, 38,124, 30,111, 24,131, 18,114, 9,121);
                c.Poly(Cloth, 8,8, 44,8, 43,112, 38,120, 30,108, 24,126, 18,110, 11,117);
                for (int x = 12; x < 42; x += 8)
                    c.Box(x, 9, 2, 99 - (x % 3) * 5, new Color(100, 62, 50));
                c.Line(13,9,14,109,Brass,1); c.Line(39,9,39,111,Brass,1);
                for(int y=24;y<85;y+=11) { c.Line(20,y,31,y+2,Brass,1); c.Line(24,y+2,26,y+6,Shade,1); }
                c.Poly(Color.Transparent,38,100,44,92,43,113,39,120);
                c.Poly(Color.Transparent,17,109,19,89,22,111,24,127);
                c.Line(11,80,19,89,Outline,1); c.Line(19,89,15,98,Outline,1);
                break;
            case Kind.Mourner:
                // Hooded stone witness: carved drapery, eroded face and collapsed hem.
                c.Poly(Outline,3,218,7,201,12,199,18,156,16,112,25,70,26,43,31,24,44,11,52,9,65,28,69,49,68,70,78,105,77,162,84,204,86,218);
                c.Poly(Stone,9,215,12,203,20,198,23,152,21,113,29,72,31,42,36,25,48,15,53,16,61,31,64,50,63,73,73,108,72,162,79,204,81,215);
                c.Poly(Shade,33,68,31,45,37,33,49,27,58,39,61,55,54,74,42,78);
                c.Poly(Outline,38,62,36,46,42,36,50,32,55,43,57,54,51,67,43,71);
                c.Poly(Stone,42,60,41,47,46,40,51,42,54,53,50,62,45,65);
                c.Box(44,49,2,2,Shade); c.Box(50,48,2,2,Shade);
                c.Line(48,50,47,56,Edge,1); c.Box(46,59,5,1,Shade);
                c.Line(32,42,40,23,Edge,2); c.Line(40,23,48,17,Edge,1);
                c.Line(31,73,25,117,Edge,2); c.Line(25,117,31,151,Shade,2);
                c.Poly(Shade,22,120,29,84,38,79,35,114,41,136,34,168,36,198,24,207);
                c.Poly(Shade,58,79,67,108,62,139,70,168,67,204,76,210,71,159,73,111);
                c.Poly(Edge,35,82,43,93,46,124,41,145,45,168,39,196,41,207,36,198,39,168,36,145,41,124,39,103);
                c.Poly(Edge,56,83,60,106,55,128,59,153,54,179,57,202,53,194,50,179,55,152,50,128,55,105);
                c.Poly(Shade,28,103,38,119,52,120,63,103,62,116,53,133,38,131,28,117);
                c.Poly(Stone,33,114,42,119,48,115,57,119,53,126,43,128,38,124);
                c.Line(42,120,48,125,Edge,1); c.Line(48,118,52,123,Shade,1);
                c.Line(33,157,29,188,Shade,2); c.Line(65,142,62,168,Edge,1);
                c.Line(53,34,59,40,Shade,1); c.Line(59,40,57,58,Shade,1);
                c.Line(24,143,34,151,Outline,1); c.Line(34,151,30,165,Shade,1);
                c.Line(60,175,51,187,Outline,1); c.Line(51,187,55,201,Shade,1);
                c.Box(7,211,74,3,Shade); c.Box(4,215,81,2,Stone);
                break;
            case Kind.FallenStatue:
                Rock(c,2,35,35,27); Rock(c,28,25,40,37); Rock(c,70,39,26,23);
                // Broken face half buried in a horizontal fragment.
                c.Poly(Outline,42,40,46,15,55,6,77,4,89,14,95,34,87,53,60,55);
                c.Poly(Stone,45,39,49,17,57,9,76,7,86,17,92,33,84,50,61,52);
                c.Poly(Shade,48,22,59,12,77,12,87,21,80,24,68,21,58,26);
                c.Poly(Edge,57,24,67,21,73,24,70,36,64,40,59,37);
                c.Line(56,28,63,27,Shade,2); c.Line(75,27,82,29,Shade,2);
                c.Line(69,27,67,36,Shade,1); c.Line(63,43,76,43,Shade,1);
                c.Line(79,9,74,18,Outline,1); c.Line(74,18,81,33,Shade,1);
                Rock(c,92,41,31,21); Rock(c,13,48,25,14);
                break;
            case Kind.VesselRack:
                c.Box(5,37,82,10,Shade); c.Box(6,37,79,2,Stone); c.Box(9,40,74,1,Edge);
                SmallVessel(c,12,7,19,30); SmallVessel(c,37,15,14,22);
                SmallVessel(c,58,1,24,36);
                c.Line(21,14,24,22,Shade,1); c.Line(24,22,20,29,Shade,1);
                c.Line(65,12,73,18,Shade,1); c.Line(73,18,67,25,Shade,1);
                break;
            case Kind.Bones:
                c.Poly(Shade,5,16,6,9,12,4,21,4,26,9,25,14,21,16,21,18,14,18,13,15);
                c.Poly(Ivory,8,13,8,9,13,6,20,6,23,10,22,14,19,15,19,17,15,17,14,14);
                c.Box(11,10,4,3,Shade); c.Box(18,10,3,3,Shade);
                c.Box(16,13,2,2,Shade); c.Box(16,16,1,2,Shade);
                c.Line(28,14,44,8,Ivory,2); c.Box(26,13,3,3,Edge); c.Box(44,7,4,3,Edge);
                c.Line(37,17,57,13,Edge,2); c.Box(56,12,4,3,Stone);
                c.Line(49,16,61,17,Ivory,1);
                break;
            case Kind.Root:
                // Mineral-stained roots and fine broken tendrils.
                for(int b=0;b<6;b++)
                {
                    int x=7+b*6, y=0, len=38+(b*19%54);
                    for(int j=0;j<len;j++)
                    {
                        int xx=x+(int)(MathF.Sin(j*0.13f+b)*3f)+j*(b%3-1)/16;
                        c.Box(xx,y+j,j<15?3:1, j<15?2:1, j%9<2?Stone:Shade);
                        if(j%13==4) c.Line(xx,y+j,xx+(b%2==0?5:-4),y+j+8,Shade,1);
                    }
                }
                break;
            case Kind.Rubble:
                Rock(c, 1, 16, 24, 9); Rock(c, 19, 7, 29, 18);
                Rock(c, 40, 13, 24, 12); Rock(c, 61, 3, 25, 22);
                Rock(c, 10, 20, 12, 5); Rock(c, 50, 20, 14, 5);
                break;
        }
        // Sparse etched pixels on opaque stone only, independent of world RNG.
        c.Weather((int)kind);
        texture = new Texture2D(Main.instance.GraphicsDevice, w, h);
        texture.SetData(c.Pixels);
        Textures.Add(kind, texture);
        return texture;
    }

    private static void SmallVessel(Canvas c, int x, int y, int w, int h)
    {
        int b=y+h, m=x+w/2;
        c.Poly(Shade,x+1,b-1,x+2,y+h/3,m-3,y+h/4,m-3,y+2,m+3,y+2,m+3,y+h/4,x+w-3,y+h/3,x+w-2,b-1);
        c.Poly(Stone,x+3,b-2,x+4,y+h/3,m-2,y+h/4,m-2,y+3,m+2,y+3,m+2,y+h/4,x+w-5,y+h/3,x+w-4,b-2);
        c.Box(m-4,y,8,2,Edge);
        c.Line(x+4,y+h/3,x+5,b-4,Edge,1);
        c.Line(x+5,y+h/2,x+w-5,y+h/2,Brass,1);
        c.Line(x+w-5,y+h/3,x+w-5,b-3,Shade,1);
    }

    private static void Book(Canvas c, int x, int y, int w, int h, Color cover)
    {
        c.Box(x,y,w,h,Outline); c.Box(x+1,y+1,w-2,h-2,cover);
        c.Box(x+5,y+3,w-8,h-5,Ivory); c.Box(x+5,y+4,w-8,1,Stone);
        c.Box(x+1,y+h-2,w-2,1,Brass); c.Box(x+2,y+2,2,h-4,Gold);
    }

    private static void Rock(Canvas c, int x, int y, int w, int h)
    {
        c.Poly(Outline,x,y+h-1,x+2,y+h/3,x+w/3,y,x+w-5,y+2,x+w-1,y+h-1);
        c.Poly(Stone,x+2,y+h-2,x+4,y+h/3+1,x+w/3,y+2,x+w-6,y+4,x+w-3,y+h-2);
        c.Line(x+4,y+h/3+1,x+w/3,y+2,Edge,1);
        c.Line(x+w/3,y+2,x+w-6,y+4,Edge,1);
        c.Line(x+w/2,y+3,x+w/2+3,y+h-2,Shade,1);
    }

    public override void Unload()
    {
        var old = new List<Texture2D>(Textures.Values);
        Textures.Clear();
        Cells.Clear();
        _indexed = false;
        Enabled = true;
        if (old.Count > 0)
            Main.QueueMainThreadAction(() => { foreach (Texture2D texture in old) texture.Dispose(); });
    }

    private sealed class Canvas
    {
        private readonly int _w, _h;
        internal readonly Color[] Pixels;
        internal Canvas(int w, int h) { _w = w; _h = h; Pixels = new Color[w*h]; }
        private void Put(int x, int y, Color color)
        {
            if ((uint)x < (uint)_w && (uint)y < (uint)_h)
                Pixels[x+y*_w] = color;
        }
        internal void Box(int x, int y, int w, int h, Color color)
        {
            for (int j=y;j<y+h;j++) for(int i=x;i<x+w;i++) Put(i,j,color);
        }
        internal void Line(int x0,int y0,int x1,int y1,Color color,int width)
        {
            int n=Math.Max(Math.Abs(x1-x0),Math.Abs(y1-y0));
            for(int i=0;i<=n;i++)
            {
                float t=n==0?0:i/(float)n;
                Box((int)Math.Round(x0+(x1-x0)*t),(int)Math.Round(y0+(y1-y0)*t),width,width,color);
            }
        }
        internal void Diamond(int x,int y,int rx,int ry,Color color) =>
            Poly(color,x,y-ry,x+rx,y,x,y+ry,x-rx,y);
        internal void Poly(Color color, params int[] p)
        {
            int minX=_w,maxX=0,minY=_h,maxY=0;
            for(int i=0;i<p.Length;i+=2)
            { minX=Math.Min(minX,p[i]);maxX=Math.Max(maxX,p[i]);minY=Math.Min(minY,p[i+1]);maxY=Math.Max(maxY,p[i+1]); }
            for(int y=Math.Max(0,minY);y<=Math.Min(_h-1,maxY);y++)
            for(int x=Math.Max(0,minX);x<=Math.Min(_w-1,maxX);x++)
            {
                bool inside=false;
                float px=x+0.5f,py=y+0.5f;
                for(int i=0,j=p.Length-2;i<p.Length;j=i,i+=2)
                {
                    int ax=p[i],ay=p[i+1],bx=p[j],by=p[j+1];
                    if ((ay>py)!=(by>py) && px<(bx-ax)*(py-ay)/(by-ay)+ax) inside=!inside;
                }
                if(inside) Put(x,y,color);
            }
        }
        // Multi-scale surface patina. Every opaque material is treated, not just
        // the flat stone color. Keep the original silhouette and transparency.
        internal void Weather(int seed)
        {
            Color[] source = (Color[])Pixels.Clone();
            for(int y=0;y<_h;y++) for(int x=0;x<_w;x++)
            {
                int i=x+y*_w;
                Color p=source[i];
                if(p.A==0) continue;
                uint fine=Hash(x,y,seed), patch=Hash(x/4,y/6,seed), stain=Hash(x/12,y/19,seed);
                bool north=y==0 || source[i-_w].A==0;
                bool west=x==0 || source[i-1].A==0;
                bool south=y==_h-1 || source[i+_w].A==0;
                bool east=x==_w-1 || source[i+1].A==0;
                int delta=(int)(fine%9)-4+(int)(patch%17)-8+(int)(stain%19)-9;
                if(p==Outline)
                {
                    // No thick black contour: damaged edge blends into the wall.
                    p=Color.Lerp(Shade,Stone,(north||west)?0.29f:0.09f);
                    if((north||west||south||east)&&fine%19==0) { Pixels[i]=Color.Transparent; continue; }
                }
                else
                {
                    if(north||west) delta+=7;
                    if(south||east) delta-=8;
                    if(fine%41==0) delta-=17;
                    if(fine%53==0) delta+=12;
                }
                bool mineral=stain%7==0;
                Pixels[i]=new Color(
                    Math.Clamp(p.R+delta-(mineral?6:0),0,255),
                    Math.Clamp(p.G+delta+(mineral?3:0),0,255),
                    Math.Clamp(p.B+delta-(mineral?2:0),0,255),255);
            }
        }

        private static uint Hash(int x,int y,int seed)
        {
            unchecked
            {
                uint h=(uint)x*374761393u ^ (uint)y*668265263u ^ (uint)(seed+1)*2246822519u;
                h=(h^(h>>13))*1274126177u;
                return h^(h>>16);
            }
        }
    }
}

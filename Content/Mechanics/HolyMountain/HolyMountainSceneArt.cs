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
    private const int PixelScale = 2;
    private const int LightFloor = 146;
    internal static bool Enabled = true;

    private enum Kind { BrokenColumn, Slab, Books, Urn, Reliquary, Chain, Cloth, Rubble }
    private readonly record struct Placement(Kind Kind, Rectangle Bounds, bool Flip, Color Tint);
    private static readonly Dictionary<Kind, Texture2D> Textures = new();
    private static readonly Dictionary<Point, List<Placement>> Cells = new();
    private static bool _indexed;

    private static readonly Color Warm = new(255, 238, 204);
    private static readonly Color Cold = new(207, 220, 229);
    private static readonly Color Dark = new(173, 163, 144);
    private static readonly Color Outline = new(35, 33, 31);
    private static readonly Color Shade = new(65, 59, 49);
    private static readonly Color Stone = new(112, 103, 85);
    private static readonly Color Edge = new(162, 149, 119);
    private static readonly Color Ivory = new(194, 177, 140);
    private static readonly Color Brass = new(149, 110, 60);
    private static readonly Color Gold = new(208, 166, 92);
    private static readonly Color Cloth = new(79, 47, 43);

    // Positions are in world pixels (even coordinates for the native 2x art).
    // Later entries are nearer; pieces may overlap without replacing each other.
    private static void Index()
    {
        if (_indexed)
            return;
        _indexed = true;
        int f = HolyMountainLayout.FloorY;
        int a = HolyMountainLayout.AzothAnchor.X;
        int s = HolyMountainLayout.SanctuaryDaisCenter.X;

        Add(Kind.BrokenColumn, 73, f, 0, -8, false, Dark);
        Add(Kind.BrokenColumn, 153, f, -6, -16, true, Warm);
        Add(Kind.Cloth, s - 23, f - 14, 4, 0, false, Dark);
        Add(Kind.Chain, s + 25, f - 13, 0, 0, true, Dark);
        Add(Kind.Slab, s - 13, f, -6, -4, false, Warm);
        Add(Kind.Reliquary, s, f - 10, 0, 0, false, Warm);
        Add(Kind.Books, s - 7, f, 2, -10, false, Warm);
        Add(Kind.Urn, s + 14, f, 0, -6, true, Warm);
        Add(Kind.Rubble, 70, f, 0, 0, false, Dark);
        Add(Kind.Rubble, 148, f, 6, 0, true, Warm);
        Add(Kind.Rubble, s + 7, f, -4, 0, true, Dark);

        int p = HolyMountainLayout.PassageCenter.X;
        Add(Kind.Chain, p - 7, f - 11, 2, 0, false, Dark);
        Add(Kind.Slab, p + 14, f, 0, -2, true, Dark);
        Add(Kind.Rubble, p - 19, f, 4, 0, false, Dark);

        Add(Kind.BrokenColumn, a - 52, f, 0, -8, false, Cold);
        Add(Kind.BrokenColumn, a + 52, f, 0, -8, true, Cold);
        Add(Kind.Cloth, a - 36, f - 17, 0, 0, false, Cold);
        Add(Kind.Cloth, a + 36, f - 17, 0, 0, true, Cold);
        Add(Kind.Reliquary, a - 19, f - 3, 0, 0, false, Cold);
        Add(Kind.Reliquary, a + 19, f - 3, 0, 0, true, Cold);
        Add(Kind.Books, a - 19, f, 8, 0, false, Warm);
        Add(Kind.Urn, a + 30, f, 4, 0, false, Cold);

        Add(Kind.Slab, 83, 232, 0, 0, true, Dark);
        Add(Kind.Books, 110, 232, 0, 0, false, Warm);
        Add(Kind.Urn, 137, 232, 0, 0, false, Warm);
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
        _ => (90, 25)
    };

    private static void Add(Kind kind, int tileX, int bottomTile, int dx, int dy, bool flip, Color tint)
    {
        var (w, h) = Size(kind);
        var bounds = new Rectangle(tileX * 16 + 8 + dx - w, bottomTile * 16 + dy - h * PixelScale,
            w * PixelScale, h * PixelScale);
        // Bounds X is always even for exact source slicing, even with odd widths.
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
                c.Box(12, 47, 22, 2, Brass); c.Diamond(23,39,5,6,Gold);
                c.Diamond(23,39,3,4,Shade); c.Line(30,24,25,34,Shade,1);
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
                c.Diamond(38,65,13,23,Brass); c.Diamond(38,65,10,19,Outline);
                c.Diamond(38,65,7,14,Gold); c.Diamond(38,65,4,9,Shade);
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
                c.Diamond(26,44,10,20,Brass); c.Diamond(26,44,8,17,Cloth);
                c.Line(26,29,26,60,Gold,1); c.Line(21,44,31,44,Gold,1);
                c.Line(11,80,19,89,Outline,1); c.Line(19,89,15,98,Outline,1);
                break;
            case Kind.Rubble:
                Rock(c, 1, 16, 24, 9); Rock(c, 19, 7, 29, 18);
                Rock(c, 40, 13, 24, 12); Rock(c, 61, 3, 25, 22);
                Rock(c, 10, 20, 12, 5); Rock(c, 50, 20, 14, 5);
                break;
        }
        // Sparse etched pixels on opaque stone only, independent of world RNG.
        c.Weather();
        texture = new Texture2D(Main.instance.GraphicsDevice, w, h);
        texture.SetData(c.Pixels);
        Textures.Add(kind, texture);
        return texture;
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
        internal void Weather()
        {
            for(int y=0;y<_h;y++) for(int x=0;x<_w;x++)
            {
                int i=x+y*_w;
                if(Pixels[i]!=Stone) continue;
                uint h=unchecked((uint)x*374761393u ^ (uint)y*668265263u);
                h=unchecked((h^(h>>13))*1274126177u);
                if(h%43==0) Pixels[i]=Shade;
                else if(h%67==0) Pixels[i]=Edge;
            }
        }
    }
}

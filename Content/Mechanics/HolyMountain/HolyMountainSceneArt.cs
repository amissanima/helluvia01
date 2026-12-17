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
    private const int LightFloor = 66;
    private const int FoundationLightFloor = 48;
    private const int CanopyGapMin = 8;
    private const int RootLightFloor = 105;
    private const int BridgeRailLightFloor = 87;
    private const int CanopyGapVariation = 12;
    private const int SacredAxisClearance = 13;
    private const int MinimumCanopyAir = 4;
    private const int FloorGrowthGap = 9;
    internal static bool Enabled = true;

    private enum Kind { BrokenColumn, Slab, Books, Urn, Reliquary, Chain, Cloth, Rubble, Mourner, VesselRack, FallenStatue, Bones, Root, VineCurtain, RootFan, MossFringe, MossStone, Fern, BrokenCornice, Lichen, Bookcase, ArchiveCabinet, WritingDesk, Chandelier, Candelabrum, CandleCluster, ScrollRack, GalleryRail, GreatRootA, GreatRootB, GreatRootC, FloorRoot, AlchemicalFresco, WornIcon, TornBanner, SideShelf, ArchiveDebris, HiddenShaftDebris, FoundationRoot, FoundationRootB, FoundationRootC, BridgeRail }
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
    private static readonly Color Humus = new(46, 40, 30);
    private static readonly Color MossDark = new(65, 64, 37);
    private static readonly Color MossMid = new(88, 86, 46);
    private static readonly Color MossTip = new(119, 111, 60);
    private static readonly Color DryRoot = new(92, 57, 37);
    private static readonly Color LichenTint = new(225, 217, 193);
    private static readonly Color WoodDark = new(47, 33, 30);
    private static readonly Color Wood = new(83, 53, 40);
    private static readonly Color WoodEdge = new(132, 88, 59);
    private static readonly Color Ink = new(39, 40, 44);
    private static readonly Color Wax = new(166, 151, 112);
    private static readonly Color BarkDark = new(66, 42, 28);
    private static readonly Color Bark = new(110, 72, 44);
    private static readonly Color BarkEdge = new(157, 110, 68);
    private static readonly Color[] BookCovers = { new(102,48,44),new(71,78,78),new(69,57,39),new(52,62,51),new(89,63,73),new(119,82,49) };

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

        // Build the backmost vegetation first. The real cave ceiling, not an
        // assumed rectangular room, determines every hanging attachment.
        IndexCanopy(48, 178, 54, f - 4, s, 17);
        IndexCanopy(178, 242, 76, f - 4, -1000, 29);
        IndexCanopy(242, 408, 54, f - 4, a, 43);
        IndexCanopy(65, 154, 201, 232, -1000, 59);
        IndexCanopy(179, 242, f + 4, 230, -1000, 73);
        IndexFloorGrowth(65, 178, f, s, 91);
        IndexFloorGrowth(178, 242, f, -1000, 103);
        IndexFloorGrowth(242, 408, f, a, 117);
        IndexFloorGrowth(68, 152, 236, -1000, 131);

        IndexRelics(f, s);
        IndexLibrary();
        IndexLargeRoots(f,s,a);

        // Sanctuary: an asymmetric archaeological ruin, not a display of furniture.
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

        // Bridge: fractured rear parapet, monumental roots and sparse relics.
        // The rail is scene art only, never a foreground obstruction.
        int p = HolyMountainLayout.PassageCenter.X;
        Add(Kind.BridgeRail, p - 22, f, 0, 0, false, Warm);
        Add(Kind.BridgeRail, p + 18, f, 0, 0, true, Warm);
        Add(Kind.Chain, p - 8, f - 12, 0, 0, false, Dark);
        Add(Kind.FallenStatue, p + 14, f, 0, 0, true, Dark);
        Add(Kind.Rubble, p - 19, f, 4, 0, false, Dark);
        Add(Kind.Bones, p + 21, f, 0, 0, true, Dark);
        AddAt(Kind.FoundationRoot, (p - 23) * 16 + 8, (f - 1) * 16, false, Warm);
        AddAt(Kind.FoundationRootB, (p + 12) * 16 + 8, (f - 1) * 16, true, Warm);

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

        // Selected stones and remnants of old temple ornament interrupt the
        // long empty stretches. These stay behind characters and the altar.
        Add(Kind.MossStone, 77, f, 2, 0, false, Warm);
        Add(Kind.MossStone, s + 30, f, -3, 0, true, Dark);
        Add(Kind.MossStone, 162, f, 2, 0, false, Dark);
        Add(Kind.MossStone, 185, f, -3, 0, true, Dark);
        Add(Kind.MossStone, a - 67, f, 2, 0, false, Cold);
        Add(Kind.MossStone, a + 64, f, -5, 0, true, Cold);
        Add(Kind.MossStone, 119, 236, 0, 0, true, Dark);
        // Old floating fragments on the sanctuary sides are replaced by the
        // actual gallery architecture and its dark carved railings.
        Add(Kind.BrokenCornice, a - 52, f - 54, 0, 0, false, Cold);
        Add(Kind.BrokenCornice, a + 52, f - 54, 0, 0, true, Cold);
    }

    private static void IndexRelics(int floor, int axis)
    {
        int gallery = HolyMountainLayout.GalleryY;
        // The fresco occupies the wall BELOW the relic, not the luminous ring.
        Add(Kind.AlchemicalFresco, axis, floor - 11, 0, 0, false, Dark);
        Add(Kind.WornIcon, 65, gallery - 3, 0, 0, false, Dark);
        Add(Kind.WornIcon, 164, gallery - 4, 0, 0, true, Dark);
        Add(Kind.TornBanner, 88, gallery - 12, 0, 0, false, Dark);
        Add(Kind.TornBanner, 145, gallery - 13, 0, 0, true, Dark);
        Add(Kind.SideShelf, 70, gallery, 0, 0, false, Dark);
        Add(Kind.SideShelf, 160, gallery, 0, 0, true, Dark);
        Add(Kind.SideShelf, 68, floor, 0, 0, false, Dark);
        Add(Kind.SideShelf, 166, floor, 0, 0, true, Dark);
        foreach (int x in new[] { 73, 95, 129, 151, 167 })
            Add(Kind.ArchiveDebris, x, floor, (x % 7) - 3, 0, x % 2 == 0, Dark);
        foreach (int x in new[] { 75, 97, 131, 154 })
            Add(Kind.ArchiveDebris, x, gallery, 0, 0, x % 2 != 0, Dark);

        // The central sacred axis remains clear; primary roots are anchored
        // to the outer stone shoulders by IndexLargeRoots.

        // The mouth is visually buried, but every platform and air tile is
        // left unchanged. Draw on the back wall so the player is never hidden.
        Add(Kind.HiddenShaftDebris, 59, floor + 5, 0, 0, false, Dark);
        Add(Kind.MossFringe, 59, floor + 8, 0, 0, true, Dark);
        // A few widely separated foundation masses, not a regular curtain.
        foreach (int x in new[] { 76, 150, 270, 382 })
            AddAt(x switch { 76 => Kind.FoundationRootC, 150 => Kind.FoundationRootB, 270 => Kind.FoundationRoot, _ => Kind.FoundationRootC }, x * 16 + 8, (floor + 2) * 16, x % 4 == 2, Warm);
    }

    private static void IndexLibrary()
    {
        int g=HolyMountainLayout.GalleryY;
        int f=HolyMountainLayout.FloorY;
        // Long continuous archive fronts, each with distinct sections.
        Add(Kind.Bookcase,77,g,0,0,false,Warm);
        Add(Kind.ArchiveCabinet,92,g,0,0,false,Warm);
        Add(Kind.ArchiveCabinet,135,g,0,0,true,Warm);
        Add(Kind.Bookcase,151,g,0,0,true,Warm);
        Add(Kind.ScrollRack,75,g,0,0,false,Warm);
        Add(Kind.WritingDesk,94,g,0,0,false,Warm);
        Add(Kind.WritingDesk,136,g,0,0,true,Warm);
        Add(Kind.CandleCluster,153,g,0,0,true,Warm);
        Add(Kind.Candelabrum,98,g,0,0,false,Warm);
        Add(Kind.Candelabrum,129,g,0,0,true,Warm);
        // Low, broken rail ends mark the open galleries without a hitbox.
        Add(Kind.GalleryRail,72,g,0,0,false,Dark);
        Add(Kind.GalleryRail,157,g,0,0,true,Dark);
        AddHangingLamp(84,105,g,0);
        AddHangingLamp(141,105,g,1);
        // Below the balconies, the archive continues in broken workstations.
        Add(Kind.Bookcase,76,f,0,0,true,Dark);
        Add(Kind.ArchiveCabinet,152,f,0,0,false,Dark);
        Add(Kind.WritingDesk,95,f,0,0,false,Warm);
        Add(Kind.WritingDesk,143,f,0,0,true,Warm);
        Add(Kind.Candelabrum,82,f,0,0,true,Warm);
        Add(Kind.CandleCluster,126,f,0,0,false,Warm);
        Add(Kind.ScrollRack,162,f,0,0,true,Dark);
        AddAt(Kind.Chandelier,87*16+8,(g+2)*16,true,Dark);
        AddAt(Kind.Chandelier,144*16+8,(g+2)*16,false,Dark);
    }

    private static void AddHangingLamp(int x,int top,int bottom,int variant)
    {
        for(int y=top;y<bottom-8;y++)
        {
            if(!Solid(x,y-1)||!OpenWall(x,y)) continue;
            AddAt(Kind.Chandelier,x*16+8,y*16,variant!=0,Warm);
            return;
        }
        // The roof may be above the initial search range.
        for(int y=55;y<top;y++)
            if(Solid(x,y-1)&&OpenWall(x,y))
            {
                AddAt(Kind.Chandelier,x*16+8,y*16,variant!=0,Warm);
                return;
            }
    }

    private static void IndexLargeRoots(int f,int sacred,int azoth)
    {
        // Root trunks begin inside the stone, follow the actual perimeter and
        // spread into the rooms. The base of each floor root is buried.
        foreach(int x in new[]{72,91,147,169,185,232,266,385})
        {
            for(int y=56;y<f-10;y++)
            {
                if(!Solid(x,y-1)||!OpenWall(x,y)) continue;
                Kind variant = x switch
                {
                    72 or 185 or 385 => Kind.GreatRootA,
                    91 or 169 or 266 => Kind.GreatRootB,
                    _ => Kind.GreatRootC
                };
                AddAt(variant,x*16+8,y*16-38,(SiteHash(x,701)&1u)==0u,Warm);
                break;
            }
        }
        foreach(int x in new[]{67,96,145,171,189,232,267,390})
            if(Solid(x,f)&&OpenWall(x,f-1))
                Add(Kind.FloorRoot,x,f,0,8,(x%3)==0,LichenTint);
        Add(Kind.FloorRoot,74,HolyMountainLayout.GalleryY,0,6,true,LichenTint);
        Add(Kind.FloorRoot,156,HolyMountainLayout.GalleryY,0,6,false,LichenTint);
        Add(Kind.FloorRoot,88,236,0,6,false,LichenTint);
        Add(Kind.FloorRoot,142,236,0,6,true,LichenTint);
    }

    private static uint SiteHash(int x, int salt)
    {
        unchecked
        {
            uint h=(uint)(x+1)*374761393u ^ (uint)salt*668265263u;
            h=(h^(h>>13))*1274126177u;
            return h^(h>>16);
        }
    }

    private static bool Solid(int x, int y)
    {
        Tile t = Main.tile[x,y];
        return t.HasTile && Main.tileSolid[t.TileType] && !Main.tileSolidTop[t.TileType];
    }

    private static bool OpenWall(int x, int y) =>
        !Main.tile[x,y].HasTile && Main.tile[x,y].WallType != 0;

    private static void IndexCanopy(int left, int right, int top, int bottom, int axis, int salt)
    {
        for(int x=left+2;x<right-2;)
        {
            uint h=SiteHash(x,salt);
            if(Math.Abs(x-axis)>SacredAxisClearance)
            {
                for(int y=top+1;y<bottom-MinimumCanopyAir;y++)
                {
                    if(!Solid(x,y-1) || !OpenWall(x,y))
                        continue;
                    int air=0;
                    while(y+air<bottom && OpenWall(x,y+air)) air++;
                    if(air<MinimumCanopyAir)
                        continue;

                    Kind kind = h % 5 == 0 ? Kind.RootFan : Kind.MossFringe;
                    int height=Size(kind).H;
                    // Use a short moss fringe in tight spaces. A long strand
                    // must fit the free vertical space, not pass through floors.
                    if(height>air*16) kind=Kind.MossFringe;
                    height=Size(kind).H;
                    if(height<=air*16)
                        AddAt(kind,x*16+8,y*16-3,(h&4)!=0,LichenTint);
                    if (kind != Kind.MossFringe)
                        AddAt(Kind.MossFringe,x*16+8+(int)(h%15)-7,y*16-2,(h&8)!=0,Dark);
                    if(h%4==0 && air>=8)
                        AddAt(Kind.Lichen,x*16+8,y*16+46,(h&16)!=0,Dark);
                    break;
                }
            }
            x+=CanopyGapMin+(int)(h%CanopyGapVariation);
        }
    }

    private static void IndexFloorGrowth(int left, int right, int floor, int axis, int salt)
    {
        for(int x=left+2;x<right-2;x+=FloorGrowthGap+(int)(SiteHash(x,salt)%6))
        {
            if(Math.Abs(x-axis)<18) continue;
            uint h=SiteHash(x,salt+5);
            // Only settle on a genuine ledge; never decorate the open shaft
            // as if it were a floor. Allow the pre-existing rubble steps.
            for(int y=floor-3;y<=floor;y++)
            {
                if(!Solid(x,y) || !OpenWall(x,y-1)) continue;
                Kind kind=h%3==0?Kind.MossStone:Kind.Fern;
                Add(kind,x,y,(int)(h%9)-4,0,(h&4)!=0,LichenTint);
                if(h%2==0)
                    Add(Kind.MossFringe,x+1,y,0,0,(h&8)!=0,Dark);
                break;
            }
        }
    }

    private static void AddAt(Kind kind,int centerX,int topY,bool flip,Color tint)
    {
        var (w,h)=Size(kind);
        AddBounds(kind,new Rectangle(centerX-w/2,topY,w,h),flip,tint);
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
        Kind.VineCurtain => (104, 254),
        Kind.RootFan => (138, 174),
        Kind.MossFringe => (94, 34),
        Kind.MossStone => (112, 48),
        Kind.Fern => (64, 33),
        Kind.BrokenCornice => (132, 52),
        Kind.Lichen => (74, 72),
        Kind.Bookcase => (214, 190),
        Kind.ArchiveCabinet => (216, 174),
        Kind.WritingDesk => (142, 86),
        Kind.Chandelier => (128, 144),
        Kind.Candelabrum => (46, 92),
        Kind.CandleCluster => (62, 34),
        Kind.ScrollRack => (78, 108),
        Kind.GalleryRail => (92, 45),
        Kind.GreatRootA => (216, 330),
        Kind.GreatRootB => (304, 188),
        Kind.GreatRootC => (136, 432),
        Kind.FloorRoot => (160, 84),
        Kind.AlchemicalFresco => (410, 248),
        Kind.WornIcon => (92, 132),
        Kind.TornBanner => (92, 172),
        Kind.SideShelf => (108, 176),
        Kind.ArchiveDebris => (128, 38),
        Kind.HiddenShaftDebris => (210, 142),
        Kind.FoundationRoot => (270, 380),
        Kind.FoundationRootB => (338, 210),
        Kind.FoundationRootC => (156, 445),
        Kind.BridgeRail => (224, 54),
        _ => (90, 25)
    };

    private static void Add(Kind kind, int tileX, int bottomTile, int dx, int dy, bool flip, Color tint)
    {
        var (w, h) = Size(kind);
        var bounds = new Rectangle(tileX * 16 + 8 + dx - w * PixelScale / 2, bottomTile * 16 + dy - h * PixelScale,
            w * PixelScale, h * PixelScale);
        AddBounds(kind,bounds,flip,tint);
    }

    private static void AddBounds(Kind kind,Rectangle bounds,bool flip,Color tint)
    {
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

    internal static void DrawWallCell(int i, int j, SpriteBatch batch) => DrawCell(i, j, batch, false);

    internal static void DrawSolidCell(int i, int j, SpriteBatch batch) => DrawCell(i, j, batch, true);

    private static void DrawCell(int i, int j, SpriteBatch batch, bool solid)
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
            bool root = prop.Kind is Kind.GreatRootA or Kind.GreatRootB or Kind.GreatRootC or Kind.FoundationRoot or Kind.FoundationRootB or Kind.FoundationRootC or Kind.FloorRoot;
            // The same root crosses the solid/air seam without a cut at the roof.
            if (solid && !root) continue;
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
            int minimum = root ? RootLightFloor : prop.Kind == Kind.BridgeRail ? BridgeRailLightFloor :
                solid ? FoundationLightFloor : LightFloor;
            Color tint = new(
                Math.Max((int)light.R, minimum) * prop.Tint.R / 255,
                Math.Max((int)light.G, minimum) * prop.Tint.G / 255,
                Math.Max((int)light.B, minimum) * prop.Tint.B / 255);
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
            case Kind.VineCurtain:
                // Dark tendrils in irregular bunches. Sparse leaves and torn
                // tips break up the silhouettes without a bright jungle look.
                for(int b=0;b<13;b++)
                {
                    int x=9+b*7+(int)(SiteHash(b,11)%5);
                    int len=54+(int)(SiteHash(b,13)%195);
                    int prev=x;
                    for(int y=0;y<len;y++)
                    {
                        int xx=x+(int)(MathF.Sin(y*0.045f+b*1.71f)*(4+b%5))+(y*(b%3-1))/45;
                        int width=y<25?3:y<len*0.65f?2:1;
                        c.Line(prev,Math.Max(0,y-1),xx,y,Humus,width+1);
                        c.Line(prev,Math.Max(0,y-1),xx,y,y%11<2?MossMid:DryRoot,width);
                        if(y>8 && y%17==b%17)
                        {
                            int side=((y/17+b)%2==0)?1:-1;
                            Leaf(c,xx,y,side,4+(int)(SiteHash(y,b+4)%5));
                        }
                        if(y>22 && y%49==b)
                            c.Line(xx,y,xx+(b%2==0?8:-8),y+13,MossDark,1);
                        prev=xx;
                    }
                }
                Moss(c,5,2,94,23,19);
                break;
            case Kind.RootFan:
                for(int b=0;b<10;b++)
                {
                    int x=42+b*6,prev=x;
                    int len=48+(int)(SiteHash(b,31)%120);
                    for(int y=0;y<len;y++)
                    {
                        float t=y/(float)len;
                        int xx=x+(int)((b-4.5f)*8*t)+(int)(MathF.Sin(y*0.067f+b)*4);
                        int thick=Math.Max(1,(int)((1-t)*(6-b%3)));
                        c.Line(prev,Math.Max(0,y-1),xx,y,Humus,thick+2);
                        c.Line(prev,Math.Max(0,y-1),xx,y,DryRoot,thick);
                        if(thick>2) c.Line(prev+1,Math.Max(0,y-1),xx+1,y,MossDark,1);
                        if(y%22==b+6) c.Line(xx,y,xx+(b<5?-11:11),y+15,MossDark,1);
                        if(y%31==b+8) Leaf(c,xx,y,b<5?-1:1,5);
                        prev=xx;
                    }
                }
                Moss(c,14,0,110,26,37);
                break;
            case Kind.MossFringe:
                Moss(c,2,1,90,22,41);
                for(int b=0;b<13;b++)
                {
                    int x=4+b*7;
                    int len=5+(int)(SiteHash(b,43)%23);
                    c.Line(x,6,x+(b%3-1)*3,6+len,MossDark,2);
                    if(b%3==0) Leaf(c,x,9,b%2==0?1:-1,4);
                }
                break;
            case Kind.MossStone:
                Rock(c,3,24,44,24); Rock(c,32,9,48,39); Rock(c,74,29,34,19);
                c.Poly(Shade,34,32,38,15,52,9,71,15,77,29,71,37);
                c.Poly(Stone,38,30,42,17,54,12,69,17,74,28,68,34);
                c.Line(43,19,54,15,Edge,1); c.Line(54,15,68,20,Edge,1);
                c.Line(62,15,56,24,Shade,1); c.Line(56,24,63,34,Shade,1);
                Moss(c,7,22,34,13,51); Moss(c,39,9,36,16,53); Moss(c,77,28,29,11,59);
                break;
            case Kind.Fern:
                for(int b=0;b<9;b++)
                {
                    int side=b<4?-1:1;
                    int len=10+(int)(SiteHash(b,61)%18);
                    int xx=32+side*(7+b%4*5);
                    c.Line(32,32,xx,32-len,MossDark,1);
                    for(int y=5;y<len;y+=4)
                    {
                        int px=32+(xx-32)*y/len;
                        Leaf(c,px,32-y,side,3+b%3);
                    }
                }
                Moss(c,14,25,36,8,67);
                break;
            case Kind.BrokenCornice:
                c.Poly(Shade,2,3,125,3,129,16,119,18,121,31,100,32,93,43,76,39,60,50,48,36,24,39,20,24,3,22);
                c.Poly(Stone,4,5,123,5,125,14,116,16,118,29,98,29,92,39,75,36,60,45,49,33,26,36,23,22,5,20);
                c.Box(5,7,118,2,Edge); c.Box(8,13,112,2,Shade);
                for(int x=12;x<118;x+=13)
                {
                    c.Line(x,17,x+5,23,Edge,1);
                    c.Line(x+5,23,x,29,Shade,1);
                }
                c.Line(47,6,51,19,Shade,1); c.Line(51,19,45,30,Shade,1);
                c.Line(92,5,87,18,Shade,1); c.Line(87,18,94,29,Shade,1);
                Moss(c,4,1,47,12,71); Moss(c,78,1,48,10,73);
                break;
            case Kind.Lichen:
                for(int b=0;b<8;b++)
                {
                    int x=7+(int)(SiteHash(b,79)%52);
                    int y=4+(int)(SiteHash(b,83)%56);
                    Moss(c,x,y,10+(b%3)*5,8+b%5,89+b);
                }
                break;
            case Kind.Bookcase:
                Shelf(c,214,190,0);
                break;
            case Kind.ArchiveCabinet:
                Shelf(c,216,174,1);
                break;
            case Kind.WritingDesk:
                // Slanted reading surface, open folio, closed volumes, quill.
                c.Poly(WoodDark,3,34,26,21,116,21,138,35,138,44,3,44);
                c.Poly(Wood,7,33,28,24,113,24,134,33,134,39,7,39);
                c.Box(9,36,124,3,WoodEdge);
                c.Box(12,44,118,9,WoodDark); c.Box(17,45,108,3,Wood);
                for(int x=15;x<=118;x+=103)
                {
                    c.Box(x,48,9,35,WoodDark); c.Box(x+1,48,3,34,Wood);
                    c.Box(x-2,81,14,4,WoodDark);
                }
                c.Box(23,67,96,4,WoodDark); c.Box(25,67,92,1,WoodEdge);
                c.Box(55,47,32,9,Wood); c.Box(68,50,6,2,Brass);
                OpenBook(c,45,15);
                Book(c,10,22,35,8,BookCovers[0]); Book(c,13,15,29,8,BookCovers[1]);
                c.Box(106,25,9,8,Ink); c.Box(107,24,7,2,Brass);
                c.Line(111,25,122,7,Ivory,1);
                Candle(c,127,23,17);
                break;
            case Kind.Chandelier:
                for(int y=0;y<79;y+=8)
                {
                    c.Box(62,y,4,9,WoodDark); c.Box(63,y+1,2,6,Brass);
                    c.Box(64,y+2,1,4,Ink);
                }
                c.Box(60,77,8,34,Ink); c.Box(62,77,3,31,Brass);
                c.Poly(WoodDark,57,83,71,83,73,94,64,106,55,94);
                c.Box(60,86,8,4,Brass);
                for(int side=-1;side<=1;side+=2)
                for(int b=0;b<3;b++)
                {
                    int x=64+side*(17+b*17),y=109-b*8;
                    c.Line(64,105,x-side*9,y+7,WoodDark,3);
                    c.Line(x-side*9,y+7,x,y,Brass,2);
                    c.Box(x-5,y,11,3,Ink); c.Box(x-4,y,9,1,Brass);
                    Candle(c,x,y,10+b%2*4);
                }
                c.Box(57,111,14,4,Brass);
                c.Diamond(64,123,5,9,WoodDark); c.Diamond(64,121,3,5,Brass);
                break;
            case Kind.Candelabrum:
                c.Box(5,87,36,5,WoodDark); c.Box(9,86,28,2,Brass);
                c.Box(20,35,6,53,WoodDark); c.Box(21,35,2,53,Brass);
                for(int side=-1;side<=1;side+=2)
                {
                    int x=23+side*14;
                    c.Line(23,62,x,49,WoodDark,3); c.Line(23,60,x,48,Brass,2);
                    c.Box(x-4,46,9,3,Ink); Candle(c,x,46,17);
                }
                c.Box(18,34,10,3,Brass); Candle(c,23,34,26);
                break;
            case Kind.CandleCluster:
                c.Box(2,30,58,4,WoodDark); c.Box(4,29,54,1,Wood);
                Candle(c,10,30,14); Candle(c,24,30,27); Candle(c,37,30,19); Candle(c,50,30,10);
                break;
            case Kind.ScrollRack:
                c.Box(3,10,72,96,WoodDark); c.Box(7,13,64,88,Ink);
                for(int row=0;row<4;row++)
                {
                    int y=18+row*21;
                    for(int col=0;col<4;col++)
                    {
                        if(SiteHash(row*9+col,211)%7==0) continue;
                        int x=10+col*15;
                        c.Box(x,y+2,12,13,Ivory); c.Box(x,y+2,3,13,Shade);
                        c.Box(x+2,y+4,8,2,Wax); c.Box(x+5,y+3,2,12,BookCovers[row]);
                        c.Box(x+9,y+5,2,7,WoodDark);
                    }
                    c.Box(6,y+16,66,4,Wood); c.Box(6,y+16,66,1,WoodEdge);
                }
                c.Box(3,8,72,4,Wood); c.Box(2,103,74,5,WoodDark);
                break;
            case Kind.GalleryRail:
                c.Box(1,3,90,5,WoodDark); c.Box(2,3,88,1,WoodEdge);
                for(int x=5;x<90;x+=15)
                {
                    c.Box(x,7,5,34,WoodDark); c.Box(x+1,8,1,31,Wood);
                    c.Diamond(x+2,22,4,6,Wood);
                }
                c.Box(1,39,90,5,WoodDark); c.Box(2,39,88,1,WoodEdge);
                break;
            case Kind.AlchemicalFresco:
            {
                Color plaster = new(99, 83, 63);
                Color faded = new(137, 115, 77);
                Color pigment = new(98, 67, 52);
                c.Poly(Shade, 8, 240, 8, 85, 32, 31, 95, 9, 205, 1, 315, 9, 378, 31, 402, 85, 402, 240);
                c.Poly(plaster, 16, 232, 16, 87, 40, 37, 100, 17, 205, 8, 310, 17, 370, 37, 394, 87, 394, 232);
                // A faded sun, lunar arc and branching alchemical tree.
                Ring(c, 205, 72, 38, faded, 2);
                Ring(c, 205, 72, 31, pigment, 1);
                for (int ray = 0; ray < 12; ray++)
                {
                    float angle = ray * MathHelper.TwoPi / 12f;
                    c.Line(205 + (int)(MathF.Cos(angle)*42), 72 + (int)(MathF.Sin(angle)*42),
                        205 + (int)(MathF.Cos(angle)*51), 72 + (int)(MathF.Sin(angle)*51), faded, 2);
                }
                c.Line(205, 208, 205, 113, faded, 5);
                for (int b = 0; b < 4; b++)
                {
                    int by = 132 + b * 18;
                    int reach = 38 + b * 15;
                    foreach (int side in new[] {-1, 1})
                    {
                        c.Line(205, by, 205 + side * reach, by - 20, faded, 3);
                        c.Line(205 + side * reach, by - 20, 205 + side * (reach + 10), by - 35, faded, 2);
                        c.Diamond(205 + side * (reach + 10), by - 36, 8, 12, pigment);
                    }
                }
                foreach(int side in new[]{-1,1})
                {
                    int cx=205+side*134;
                    Ring(c,cx,104,25,faded,2);
                    c.Line(cx-17,104,cx+17,104,pigment,2);
                    c.Line(cx,87,cx,121,pigment,2);
                    SmallVessel(c,cx-20,169,40,47);
                }
                c.Box(28,219,354,3,faded);
                // Large missing flakes and fractures reveal the masonry below.
                for(int k=0;k<55;k++)
                {
                    int px=12+(int)(SiteHash(k,401)%383);
                    int py=12+(int)(SiteHash(k,409)%224);
                    int radius=2+(int)(SiteHash(k,419)%12);
                    c.Poly(Color.Transparent,px-radius,py,px,py-radius,px+radius,py-2,px+radius/2,py+radius);
                }
                c.Line(54,41,82,97,Shade,2); c.Line(82,97,70,133,Shade,2);
                c.Line(337,24,318,80,Shade,2); c.Line(318,80,354,132,Shade,1);
                break;
            }
            case Kind.WornIcon:
            {
                c.Box(3,3,w-6,h-6,WoodDark);
                c.Box(7,7,w-14,h-14,Brass);
                c.Box(11,11,w-22,h-22,new Color(87,72,57));
                Ring(c,w/2,40,19,Gold,2);
                c.Diamond(w/2,70,25,42,Cloth);
                c.Diamond(w/2,43,12,16,Ivory);
                c.Line(17,19,40,55,Shade,2);
                c.Poly(Color.Transparent,0,0,27,0,10,18,0,33);
                c.Poly(Color.Transparent,w,h,w-29,h,w-10,h-22);
                break;
            }
            case Kind.TornBanner:
            {
                Color fadedRed = new(83,45,39);
                c.Box(2,2,w-4,5,WoodDark);
                c.Poly(fadedRed,8,8,w-8,8,w-13,144,w-25,132,w-36,168,w-49,140,w-63,158,12,132);
                c.Line(17,10,20,131,Brass,2); c.Line(w-18,10,w-22,130,Brass,2);
                c.Diamond(w/2,66,22,32,Gold); c.Diamond(w/2,66,17,26,fadedRed);
                c.Line(w/2,44,w/2,88,Brass,2);
                c.Poly(Color.Transparent,32,112,43,125,38,147,28,134);
                break;
            }
            case Kind.SideShelf:
            {
                // A narrow perspective face with a recessed vanishing side.
                c.Poly(WoodDark,3,23,68,3,105,20,105,174,68,159,3,174);
                c.Poly(Wood,5,25,66,7,66,155,5,171);
                c.Poly(Ink,12,31,59,16,59,147,12,159);
                c.Poly(new Color(51,36,30),69,8,102,23,102,169,69,154);
                for(int row=0;row<4;row++)
                {
                    int by=61+row*31;
                    c.Poly(WoodEdge,8,by,65,by-15,65,by-11,8,by+5);
                    for(int k=0;k<5;k++)
                    {
                        int bx=13+k*9;
                        int bh=12+(int)(SiteHash(row*5+k,431)%14);
                        int bottom=by-k*2-2;
                        if(SiteHash(row*5+k,433)%5!=0) Book(c,bx,bottom-bh,8,bh,BookCovers[(row+k)%BookCovers.Length]);
                    }
                }
                c.Line(69,8,69,156,WoodEdge,2);
                break;
            }
            case Kind.ArchiveDebris:
            {
                Rock(c,4,22,28,15); Rock(c,88,23,36,14);
                Book(c,29,21,29,10,BookCovers[0]);
                c.Poly(Wax,47,29,65,19,85,22,75,35,50,36);
                c.Line(52,28,75,25,Shade,1);
                c.Line(15,34,45,11,WoodDark,5);
                c.Poly(Stone,96,19,104,9,118,12,108,23);
                Candle(c,82,35,10);
                break;
            }
            case Kind.HiddenShaftDebris:
            {
                for(int k=0;k<14;k++)
                {
                    int px=(int)(SiteHash(k,443)%175);
                    int py=25+(int)(SiteHash(k,449)%88);
                    Rock(c,px,py,22+(int)(SiteHash(k,457)%27),13+(int)(SiteHash(k,461)%20));
                }
                c.Line(10,108,188,31,WoodDark,10); c.Line(10,106,188,29,Wood,4);
                c.Line(34,25,171,125,WoodDark,8);
                for(int k=0;k<5;k++) Book(c,24+k*30,96+k%2*12,26,13,BookCovers[k]);
                Moss(c,15,72,177,50,463);
                break;
            }
            case Kind.FoundationRoot:
                DrawRoot(c, (158,-12,36),(153,40,35),(137,88,30),(104,135,26),(82,195,20),(86,255,14),(59,306,7),(33,345,1));
                DrawRoot(c, (139,79,23),(171,113,20),(195,161,16),(202,218,10),(231,260,3));
                DrawRoot(c, (102,140,18),(61,156,13),(34,194,8),(12,217,1));
                DrawRoot(c, (86,241,10),(116,276,8),(120,323,3),(138,350,1));
                DrawRoot(c, (154,37,17),(193,54,13),(230,39,8),(261,58,1));
                Moss(c,118,4,72,27,257);
                break;
            case Kind.GreatRootA:
                // One load-bearing trunk splits into irregular tapered masses.
                // Both root shoulders start inside the ceiling masonry.
                DrawRoot(c, (104,-12,41),(106,30,42),(91,77,35),(65,119,28),(63,173,21),(39,222,13),(43,265,7),(20,297,1));
                DrawRoot(c, (92,67,25),(125,99,24),(150,151,17),(145,205,10),(175,245,5),(183,283,1));
                DrawRoot(c, (66,126,15),(29,148,12),(17,184,6),(3,205,1));
                DrawRoot(c, (143,149,13),(180,160,9),(205,187,4),(210,218,1));
                DrawRoot(c, (65,190,12),(92,222,8),(88,261,3),(105,277,1));
                Moss(c,68,0,83,25,257);
                break;
            case Kind.GreatRootB:
                // A low, broad root fan: a thick crown, spreading limbs
                // and numerous short tapering feeders.
                DrawRoot(c,(152,-15,64),(151,21,60),(128,45,48),(90,59,35),(52,78,22),(13,105,5),(1,118,1));
                DrawRoot(c,(151,19,44),(185,41,40),(219,56,31),(251,79,20),(289,103,6),(302,125,1));
                DrawRoot(c,(136,42,30),(138,77,25),(121,112,15),(127,151,6),(106,183,1));
                DrawRoot(c,(87,60,20),(81,94,16),(58,121,8),(53,155,1));
                DrawRoot(c,(52,79,13),(24,88,9),(8,103,1));
                DrawRoot(c,(217,57,23),(207,94,17),(235,127,8),(245,166,1));
                DrawRoot(c,(253,81,14),(276,63,8),(301,73,1));
                DrawRoot(c,(133,83,12),(161,108,9),(169,147,3),(186,168,1));
                Moss(c,96,0,106,28,271);
                break;
            case Kind.GreatRootC:
                // Long, thin, twisted taproot: almost no crown spread.
                DrawRoot(c,(68,-14,37),(65,28,34),(85,74,30),(78,120,26),(47,169,23),(51,218,18),(83,267,14),(70,317,10),(93,366,5),(84,429,1));
                DrawRoot(c,(80,79,15),(112,112,12),(129,147,5),(135,184,1));
                DrawRoot(c,(50,169,13),(23,208,10),(13,257,5),(1,288,1));
                DrawRoot(c,(82,267,10),(112,294,8),(123,339,3),(120,375,1));
                DrawRoot(c,(72,314,7),(38,349,5),(29,385,1));
                Moss(c,42,0,55,19,283);
                break;
            case Kind.FoundationRootB:
                // Stone-spanning horizontal buttress with short rootlets.
                DrawRoot(c,(169,-16,66),(168,21,62),(139,48,51),(91,65,38),(48,86,23),(14,119,5),(1,130,1));
                DrawRoot(c,(166,22,47),(211,45,40),(255,51,32),(303,82,19),(335,97,1));
                DrawRoot(c,(100,62,25),(87,101,20),(62,141,12),(70,195,1));
                DrawRoot(c,(150,46,25),(153,92,20),(177,125,12),(169,205,1));
                DrawRoot(c,(250,55,21),(229,105,15),(253,147,8),(270,181,1));
                DrawRoot(c,(302,82,12),(310,117,6),(335,153,1));
                Moss(c,112,2,112,30,293);
                break;
            case Kind.FoundationRootC:
                // Narrow, deep root threaded through the foundation.
                DrawRoot(c,(78,-15,48),(85,34,44),(62,81,38),(54,135,31),(91,184,26),(100,232,21),(70,288,16),(51,339,11),(73,390,6),(61,442,1));
                DrawRoot(c,(64,81,20),(30,122,14),(12,178,7),(3,218,1));
                DrawRoot(c,(93,183,16),(130,213,12),(148,265,5),(154,302,1));
                DrawRoot(c,(71,289,10),(99,325,7),(112,381,3),(109,416,1));
                Moss(c,47,0,65,24,307);
                break;
            case Kind.FloorRoot:
                DrawRoot(c, (8,88,26),(30,68,23),(53,38,19),(81,28,15),(110,43,11),(140,67,6),(157,76,1));
                DrawRoot(c, (53,40,13),(77,57,10),(100,75,6),(126,83,1));
                DrawRoot(c, (81,30,10),(99,15,6),(115,19,1));
                Moss(c,15,62,55,20,263);
                break;
            case Kind.BridgeRail:
                // Fragmented rear parapet; gaps and missing balusters retain
                // the open walkable silhouette of the bridge.
                c.Box(0,43,224,11,Shade);
                c.Box(0,43,224,3,Edge);
                foreach (int x in new[] { 8, 30, 51, 93, 144, 166, 188, 210 })
                {
                    int railHeight = x == 51 || x == 144 ? 18 : 34;
                    c.Box(x-4,44-railHeight,9,railHeight,Outline);
                    c.Box(x-2,45-railHeight,5,railHeight-2,Stone);
                    c.Box(x-2,46-railHeight,2,railHeight-3,Edge);
                }
                c.Poly(Shade,0,4,72,4,62,13,0,13);
                c.Poly(Edge,0,4,72,4,68,7,0,7);
                c.Poly(Shade,139,5,224,5,224,14,151,14);
                c.Poly(Edge,139,5,224,5,224,8,143,8);
                c.Diamond(92,36,5,6,Gold);
                c.Diamond(145,36,5,6,Brass);
                break;
            case Kind.Rubble:
                Rock(c, 1, 16, 24, 9); Rock(c, 19, 7, 29, 18);
                Rock(c, 40, 13, 24, 12); Rock(c, 61, 3, 25, 22);
                Rock(c, 10, 20, 12, 5); Rock(c, 50, 20, 14, 5);
                break;
        }
        if(kind==Kind.BrokenColumn)
        {
            Moss(c,15,20,32,17,97); Moss(c,8,139,43,13,101);
            c.Line(20,96,29,105,Shade,1); c.Line(29,105,25,120,Shade,1);
        }
        else if(kind==Kind.Slab)
        {
            Moss(c,12,69,44,13,107);
            for(int y=30;y<61;y+=6)
                c.Line(27,y,33+(y%3)*3,y+1,Edge,1);
        }
        else if(kind==Kind.FallenStatue)
            Moss(c,28,46,33,12,109);
        // Surface weathering is deterministic and independent of world RNG.
        c.Weather((int)kind);
        texture = new Texture2D(Main.instance.GraphicsDevice, w, h);
        texture.SetData(c.Pixels);
        Textures.Add(kind, texture);
        return texture;
    }

    private static void Ring(Canvas c, int x, int y, int radius, Color color, int width)
    {
        int px=x+radius, py=y;
        for(int i=1;i<=80;i++)
        {
            float a=i*MathHelper.TwoPi/80f;
            int nx=x+(int)(MathF.Cos(a)*radius), ny=y+(int)(MathF.Sin(a)*radius);
            c.Line(px,py,nx,ny,color,width);
            px=nx;py=ny;
        }
    }

    private static void Shelf(Canvas c,int w,int h,int variant)
    {
        c.Box(2,7,w-4,h-7,WoodDark);
        c.Box(8,13,w-16,h-23,Ink);
        c.Box(0,5,w,7,Wood); c.Box(3,3,w-6,2,WoodEdge);
        int bays=3,bayWidth=(w-16)/bays;
        int rows=variant==0?4:3;
        int rowHeight=(h-33)/rows;
        for(int bay=0;bay<bays;bay++)
        {
            int bx=8+bay*bayWidth;
            c.Box(bx,14,6,h-23,WoodDark); c.Box(bx+1,15,2,h-25,WoodEdge);
            for(int row=0;row<rows;row++)
            {
                int bottom=18+(row+1)*rowHeight;
                int x=bx+8;
                while(x<bx+bayWidth-7)
                {
                    uint seed=SiteHash(x+row*173+bay*13,variant+181);
                    int bw=5+(int)(seed%8);
                    if(x+bw>=bx+bayWidth-3) break;
                    int bh=15+(int)(seed%((uint)Math.Max(1,rowHeight-20)));
                    if(seed%9==0) {x+=bw;continue;}
                    Color cover=BookCovers[(int)(seed%(uint)BookCovers.Length)];
                    c.Box(x,bottom-bh,bw,bh,WoodDark);
                    c.Box(x+1,bottom-bh+1,bw-2,bh-2,cover);
                    c.Box(x+1,bottom-bh+3,bw-2,1,Brass);
                    if(bw>=8) c.Box(x+2,bottom-bh+7,bw-4,3,Ivory);
                    c.Box(x+1,bottom-4,bw-2,1,WoodEdge);
                    x+=bw+1;
                }
                c.Box(bx+5,bottom,bayWidth-5,5,WoodDark);
                c.Box(bx+5,bottom,bayWidth-5,1,WoodEdge);
            }
        }
        c.Box(w-9,13,6,h-23,Wood); c.Box(w-8,14,1,h-25,WoodEdge);
        c.Box(2,h-11,w-4,8,WoodDark); c.Box(5,h-11,w-10,2,WoodEdge);
        for(int x=12;x<w-10;x+=bayWidth)
        {
            c.Box(x,0,15,10,WoodDark); c.Box(x+2,1,11,6,Wood);
            c.Diamond(x+7,5,3,3,Brass);
        }
    }

    private static void Candle(Canvas c,int x,int bottom,int height)
    {
        c.Box(x-3,bottom-height,7,height,Shade);
        c.Box(x-2,bottom-height+1,5,height-1,Wax);
        c.Box(x-2,bottom-height+3,1,height/2,Ivory);
        c.Box(x+3,bottom-height+4,1,height/3,Wax);
        c.Box(x,bottom-height-3,1,4,Ink);
        c.Box(x-4,bottom-2,9,2,Shade);
    }

    private static void OpenBook(Canvas c,int x,int y)
    {
        c.Poly(WoodDark,x,y+14,x+2,y+2,x+20,y,x+30,y+4,x+42,y,x+59,y+3,x+60,y+14,x+30,y+18);
        c.Poly(Ivory,x+3,y+12,x+5,y+3,x+20,y+2,x+29,y+6,x+29,y+15);
        c.Poly(Wax,x+31,y+6,x+43,y+2,x+56,y+4,x+57,y+12,x+31,y+15);
        for(int i=0;i<3;i++)
        {
            c.Line(x+8,y+5+i*2,x+24,y+7+i*2,Shade,1);
            c.Line(x+35,y+7+i*2,x+52,y+5+i*2,Shade,1);
        }
        c.Line(x+30,y+5,x+30,y+15,WoodDark,1);
    }

    private static void Leaf(Canvas c,int x,int y,int side,int size)
    {
        c.Line(x,y,x+side*size,y+size/2,MossDark,1);
        c.Poly(MossDark,x+side,y,x+side*(size-1),y-2,x+side*size,y+1,x+side*(size-2),y+4);
        c.Line(x+side*2,y,x+side*(size-1),y+1,MossMid,1);
        if(size>5) c.Box(x+side*(size-2),y,1,1,MossTip);
    }

    // Clustered organic silhouette with bare gaps and dry tips, not uniform noise.
    private static void Moss(Canvas c,int x,int y,int w,int h,int seed)
    {
        for(int j=0;j<h;j+=2) for(int i=0;i<w;i+=2)
        {
            uint grain=SiteHash(i+j*137,seed);
            uint patch=SiteHash(i/4+(j/3)*31,seed+7);
            float nx=(i-(w-1)*0.5f)/Math.Max(1f,w*0.5f);
            float ny=(j-(h-1)*0.5f)/Math.Max(1f,h*0.5f);
            float limit=1.0f-(float)(patch%45)/100f;
            if(nx*nx+ny*ny>limit || grain%17==0) continue;
            Color color=patch%5==0?Humus:grain%11==0?MossTip:grain%3==0?MossMid:MossDark;
            c.Box(x+i,y+j,Math.Min(2,w-i),Math.Min(2,h-j),color);
        }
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

    // Rasterize one continuous tapered polygon, rather than a bundle of
    // uniform-width lines. Offset interior layers give the bark a lit face
    // and a shaded side, while longitudinal cracks follow the actual trunk.
    private static void DrawRoot(Canvas c, params (int X, int Y, int W)[] path)
    {
        RootRibbon(c, path, 1f, 0f, BarkDark);
        RootRibbon(c, path, 0.78f, -1.5f, Bark);
        RootRibbon(c, path, 0.24f, -4f, BarkEdge);
        for (int k = 1; k < path.Length; k++)
        {
            var a = path[k-1];
            var b = path[k];
            if (a.W < 9 || b.W < 5) continue;
            int offset = Math.Max(2, a.W / 5);
            c.Line(a.X+offset,a.Y+3,(a.X+b.X)/2+offset,(a.Y+b.Y)/2,BarkDark,2);
            if (a.W >= 20)
                c.Line(a.X-offset,a.Y+7,(a.X+b.X)/2-offset,(a.Y+b.Y)/2+5,BarkEdge,1);
        }
    }

    private static void RootRibbon(Canvas c, (int X, int Y, int W)[] path,
        float scale, float shift, Color color)
    {
        int n = path.Length;
        int[] polygon = new int[n * 4];
        for (int k = 0; k < n; k++)
        {
            var p = path[k];
            var before = path[Math.Max(0,k-1)];
            var after = path[Math.Min(n-1,k+1)];
            Vector2 direction = new(after.X-before.X,after.Y-before.Y);
            float length = Math.Max(1f,direction.Length());
            Vector2 normal = new(direction.Y/length,-direction.X/length);
            float half = Math.Max(0.5f,p.W*scale*0.5f);
            float offset = shift * Math.Min(1f,p.W/12f);
            int left = k*2, right = (2*n-1-k)*2;
            polygon[left] = (int)Math.Round(p.X+normal.X*(half+offset));
            polygon[left+1] = (int)Math.Round(p.Y+normal.Y*(half+offset));
            polygon[right] = (int)Math.Round(p.X+normal.X*(-half+offset));
            polygon[right+1] = (int)Math.Round(p.Y+normal.Y*(-half+offset));
        }
        c.Poly(color,polygon);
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

    public override void OnWorldUnload()
    {
        Cells.Clear();
        _indexed=false;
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
                bool organic=p==MossDark||p==MossMid||p==MossTip||p==Humus||p==DryRoot||p==BarkDark||p==Bark||p==BarkEdge;
                int delta=organic ? (int)(patch%9)-4+(int)(stain%11)-5 :
                    (int)(fine%9)-4+(int)(patch%17)-8+(int)(stain%19)-9;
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
                    if(!organic && fine%41==0) delta-=17;
                    if(!organic && fine%53==0) delta+=12;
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

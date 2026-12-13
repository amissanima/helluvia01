using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace helluvia01.Content.Pets.Familiar;

internal sealed class FamiliarDiscoveries
{
    internal readonly record struct Entry(Point Tile,bool Chest,string Resource);
    private readonly List<Entry> entries=new();
    public IReadOnlyList<Entry> Entries=>entries;
    public void Clear()=>entries.Clear();
    public void Add(Point tile,bool chest)
    {
        entries.RemoveAll(e=>e.Chest==chest && (chest?e.Tile==tile:Vector2.DistanceSquared(new Vector2(e.Tile.X,e.Tile.Y),new Vector2(tile.X,tile.Y))<64));
        entries.Insert(0,new Entry(tile,chest,chest?FamiliarText.Get("DiscoveryChest"):FamiliarOreRules.Key(Terraria.Main.tile[tile.X,tile.Y].TileType)));
        if(entries.Count>8)entries.RemoveAt(entries.Count-1);
    }
}

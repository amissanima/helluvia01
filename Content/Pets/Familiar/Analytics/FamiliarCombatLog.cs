using System;
using Terraria;

namespace helluvia01.Content.Pets.Familiar;

internal enum FamiliarLogKind : byte { Event, Hit, Critical, Hurt }
internal readonly record struct FamiliarLogEntry(long Id, ulong Seconds, string Text, FamiliarLogKind Kind);
internal sealed class FamiliarCombatLog
{
    internal const int Capacity=160;
    private readonly FamiliarLogEntry[] entries=new FamiliarLogEntry[Capacity];
    private long nextId=1;
    private ulong start;
    internal int Count {get;private set;}
    internal long Newest=>nextId-1;
    internal long Oldest=>Count==0?nextId:nextId-Count;
    internal void Add(string text)=>Add(text,FamiliarLogKind.Event);
    internal void Add(string text,FamiliarLogKind kind)
    {
        ulong now=Main.GameUpdateCount;
        if(start==0||now<start)start=now;
        long id=nextId++;
        entries[(int)((id-1)%Capacity)]=new FamiliarLogEntry(id,(now-start)/60,text,kind);
        Count=Math.Min(Capacity,Count+1);
    }
    internal bool TryGet(long id,out FamiliarLogEntry entry)
    {
        entry=default;
        if(id<Oldest||id>Newest)return false;
        entry=entries[(int)((id-1)%Capacity)];return entry.Id==id;
    }
    internal void Clear(){Array.Clear(entries,0,entries.Length);Count=0;}
    internal void ResetSession(){Clear();nextId=1;start=Main.GameUpdateCount;}
}

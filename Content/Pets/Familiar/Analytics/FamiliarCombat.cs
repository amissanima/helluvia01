using System;
using Terraria;

namespace helluvia01.Content.Pets.Familiar;

// Fixed-size ring; 5 second rolling DPS, including quiet seconds.
internal sealed class FamiliarCombat
{
    private readonly long[] buckets = new long[300];
    private int index;
    private ulong lastTick;
    private long sum;
    public long Damage {get; private set;}
    public long Taken {get; private set;}
    public int Hits {get; private set;}
    public int Critical {get; private set;}
    public float Dps => sum / 5f;
    public float Peak {get; private set;}
    public void Tick()
    {
        ulong now = Main.GameUpdateCount;
        if (lastTick == now) return;
        if (lastTick == 0) {lastTick = now; return;}
        int elapsed = (int)Math.Min((ulong)buckets.Length,now-lastTick);
        for(int i=0;i<elapsed;i++) {index = (index+1)%buckets.Length; sum -= buckets[index]; buckets[index]=0;}
        lastTick=now;
    }
    public void Hit(int damage,bool crit)
    {
        Tick(); buckets[index]+=damage; sum+=damage; Damage+=damage; Hits++; if(crit) Critical++;
        Peak=Math.Max(Peak,Dps);
    }
    public void Hurt(int damage) => Taken+=damage;
    public void Reset() { Array.Clear(buckets,0,buckets.Length); index=0; lastTick=0; sum=Damage=Taken=0; Hits=Critical=0; Peak=0; }
}

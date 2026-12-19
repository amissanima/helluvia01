using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Terraria;
using helluvia01.Content.Mechanics.TinkerWands.Projectiles;

namespace WandPeerProbe;

// CPU wall-clock intervals between actual OnPostDraw callbacks. This includes pacing,
// vsync, driver and scheduler delays. It is neither GPU time nor simulation tick time.
internal static class Stress {
    const int Warm=120, Sample=480, LoadStart=Warm+Sample, LoadMeasure=LoadStart+Warm, End=LoadMeasure+Sample;
    static int tick, lastPhase=-1;
    static long lastDraw;
    static bool started, done;
    internal static bool LoadActive => started && tick>=LoadStart;
    internal static readonly HashSet<NoitaSpellProjectileBase> FromWand = new();
    static readonly string[] Deck={"AddMana","AddMana","AddMana","OrbitLarpa","QuadrupleSpell","TriplicateBolt","TriplicateBolt","Chainsaw"};
    static readonly HashSet<NoitaSpellProjectileBase> seen=new();
    sealed class Window {
        public readonly List<double> intervals=new();
        public readonly List<int> alive=new(), all=new(), castTicks=new();
        public int parents,copies,focusedFrames;
    }
    static readonly Window[] windows={new(),new()};
    static int Phase => tick>=Warm && tick<LoadStart ? 0 : tick>=LoadMeasure && tick<End ? 1 : -1;
    static double Quantile(List<double> values,double q) {
        if(values.Count==0) return 0;
        var a=values.OrderBy(x=>x).ToArray(); double pos=(a.Length-1)*q; int i=(int)pos;
        return a[i]+(a[Math.Min(i+1,a.Length-1)]-a[i])*(pos-i);
    }
    internal static void Draw() {
        if(!started || done) return;
        int phase=Phase; long now=Stopwatch.GetTimestamp();
        if(phase>=0 && phase==lastPhase) {
            windows[phase].intervals.Add((now-lastDraw)*1000.0/Stopwatch.Frequency);
            if(Main.instance.IsActive) windows[phase].focusedFrames++;
        }
        lastDraw=now; lastPhase=phase;
    }
    internal static void Update() {
        if(done) return;
        if(!started) {
            if(!File.Exists(Path.Combine(Probe.Root,"fire"))) return;
            Probe.Equip("WandOfMultitudes",Deck); started=true;
            Probe.Record("stressDeck",new { wand="WandOfMultitudes",deck=Deck,warmupTicks=Warm,sampleTicks=Sample });
        }
        tick++;
        if(tick>=LoadStart && (tick%2)==0) Probe.Press=true;
        int alive=0,all=0,roots=0,copies=0;
        foreach(var p in Main.ActiveProjectiles) {
            all++;
            if(p.owner!=Main.myPlayer || p.ModProjectile is not NoitaSpellProjectileBase np) continue;
            alive++;
            if(np.Shot==null || !seen.Add(np)) continue;
            if(np.Shot.IsLarpaCopy) copies++;
            else if(FromWand.Remove(np) && np.Shot.SpellId.ToString() is ("TriplicateBolt" or "Chainsaw")) roots++;
        }
        int phase=Phase;
        if(phase>=0) {
            var w=windows[phase]; w.alive.Add(alive); w.all.Add(all); w.parents+=roots; w.copies+=copies;
            // No payload modifiers in this deck: each distinct fresh-parent emission tick
            // represents a successful cast, not a control pulse or a cooldown attempt.
            if(roots>0) w.castTicks.Add(tick);
        }
        if(tick==End) {
            foreach(var (w,label) in new[]{(windows[0],"idle"),(windows[1],"load")}) {
                double median=Quantile(w.intervals,.5), p95=Quantile(w.intervals,.95);
                double fps=w.intervals.Count==0 ? 0 : 1000/w.intervals.Average();
                Main.NewText($"{label}: {fps:F1} FPS | {median:F1}/{p95:F1} ms med/p95 | {w.alive.Max()} peak wand projectiles");
                Probe.Record("stressWindow",new { label,meanFPS=fps,medianMs=median,p95Ms=p95,frameMs=w.intervals,focusedFrames=w.focusedFrames,aliveWand=w.alive,aliveAll=w.all,castTicks=w.castTicks,w.parents,w.copies });
            }
        }
        // Capture after timed windows, while still casting. No PNG readback or log writes during sampling.
        if(tick>End+4 && alive>=4) { done=true; Probe.RequestFrame(); }
    }
}

// Fail-safe against other local input sources, including auto-use logic after SetControls.
// Never bypass the item's own CanUseItem in the load window.
public sealed class ReferenceWindowGate : Terraria.ModLoader.GlobalItem {
    public override bool CanUseItem(Terraria.Item item,Terraria.Player player) =>
        Probe.Scenario!="stress" || !Probe.Ready || player!=Main.LocalPlayer ||
        item.ModItem is not helluvia01.Content.Mechanics.TinkerWands.Items.NoitaWandBase || Stress.LoadActive;
}

public sealed class Provenance : Terraria.ModLoader.GlobalProjectile {
    public override void OnSpawn(Projectile projectile, Terraria.DataStructures.IEntitySource source) {
        if(Probe.Scenario=="stress" && Probe.Role=="owner" && Probe.Ready && projectile.owner==Main.myPlayer && projectile.ModProjectile is NoitaSpellProjectileBase np && source is Terraria.DataStructures.EntitySource_ItemUse use && use.Item.ModItem is helluvia01.Content.Mechanics.TinkerWands.Items.NoitaWandBase)
            Stress.FromWand.Add(np);
    }
}

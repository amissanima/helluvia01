using System;
using System.Reflection;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.TinkerWands.Data;
using helluvia01.Content.Mechanics.TinkerWands.Engine;

var asm = Assembly.Load("helluvia01");
const string root = "helluvia01.Content.Mechanics.TinkerWands.";
void Require(bool ok, string message) { if (!ok) throw new Exception(message); }
var type = asm.GetType(root + "WandDamage");
Require(type != null, "Wands need a separate DamageClass");
var dc = (DamageClass)Activator.CreateInstance(type);
var magic = dc.GetModifierInheritance(DamageClass.Magic);
Require(magic.damageInheritance == .6f && magic.critChanceInheritance == .6f && magic.attackSpeedInheritance == 0 && magic.armorPenInheritance == 0 && magic.knockbackInheritance == 0, "Only 60% Magic damage and crit should transfer");
Require(dc.GetModifierInheritance(DamageClass.Generic).damageInheritance == 1 && !dc.GetEffectInheritance(DamageClass.Magic), "Generic transfers; Magic effects do not");
Console.WriteLine("Wand DamageClass hooks passed");
var rules = asm.GetType(root + "Engine.WandGearStats");
Require(rules != null, "Cast gear must have a shared resolver for live and preview");
var manaCost = rules.GetMethod("GetManaCost", BindingFlags.Public | BindingFlags.Instance);
object Create(bool ordered, bool fuse, bool lens, bool converter, int mana) => Activator.CreateInstance(rules, ordered, fuse, lens, converter, mana);
Require((int)manaCost.Invoke(Create(false, false, false, true, 11), new object[] { true }) == 0, "Low mana does not charge");
Require((int)manaCost.Invoke(Create(false, false, false, true, 12), new object[] { true }) == 12, "A damaging cast charges one fixed payment");
Require((int)manaCost.Invoke(Create(false, false, false, true, 200), new object[] { false }) == 0, "Utility casts never charge");
Console.WriteLine("Mana conversion boundaries passed");

var stats = new WandStats("Probe", false, 1, 10, 80, 1000, 0, 4, 0);
var engineType = typeof(WandCastEngine);
var preview = engineType.GetMethod("PreviewCast", BindingFlags.Instance | BindingFlags.NonPublic);
var cast = engineType.GetMethod("TryCast", BindingFlags.Instance | BindingFlags.NonPublic);
var pacts = Activator.CreateInstance(asm.GetType(root + "Engine.WandPactStats"));
WandCastEngine Make(WandStats s, params SpellId[] deck) => new(s, deck);
CastResult Preview(WandCastEngine engine, object gear) => (CastResult)preview.Invoke(engine, new[] { pacts, gear });
CastResult Cast(WandCastEngine engine, object gear)
{
    object[] args = { null, pacts, gear };
    Require((bool)cast.Invoke(engine, args), "Expected successful cast compile");
    return (CastResult)args[0];
}
var wand = Make(stats, SpellId.SparkBoltTrigger, SpellId.SparkBolt);
float reservoir = wand.CurrentMana;
var empty = Create(false, false, false, false, 0);
var gear = Create(true, true, true, true, 12);
var baseline = Preview(wand, empty);
var compared = Preview(wand, gear);
var rootShot = compared.Shots[0];
var childShot = rootShot.TriggerPayload[0];
Require(wand.CurrentMana == reservoir && wand.CooldownTicks == 0, "Preview mutated wand state");
Require(compared.TerrariaManaCost == 12 && compared.AppliedCooldownTicks == baseline.AppliedCooldownTicks * 75 / 100, "Expected one 12-mana conversion plus the ordered reload bonus");
Require(rootShot.Damage == (int)Math.Round(baseline.Shots[0].Damage * 1.22f), "Single root shot receives only the conversion multiplier");
Require(childShot.Damage == (int)Math.Round(baseline.Shots[0].TriggerPayload[0].Damage * (1.25f * 1.22f)), "Trigger child receives each multiplier once");
Require(childShot.CritChanceBonus == baseline.Shots[0].TriggerPayload[0].CritChanceBonus + 15, "Loupe payload crit missing");
var live = Cast(wand, gear);
Require(live.Shots[0].Damage == rootShot.Damage && live.Shots[0].TriggerPayload[0].Damage == childShot.Damage && live.TerrariaManaCost == 12 && wand.CooldownTicks == compared.AppliedCooldownTicks, "Live cast diverged from preview");
var shuffled = Make(stats with { Shuffle = true }, SpellId.SparkBolt, SpellId.SparkBolt);
Require(Preview(shuffled, gear).AppliedCooldownTicks == Preview(shuffled, empty).AppliedCooldownTicks, "Ordered gear affected a shuffled wand");
var volley = Make(stats with { SpellsPerCast = 2 }, SpellId.SparkBolt, SpellId.SparkBolt);
var plainVolley = Preview(volley, empty);
var fuseVolley = Preview(volley, Create(false, true, false, false, 0));
Require(fuseVolley.Shots.Count == 2 && fuseVolley.Shots.TrueForAll(s => s.Damage == (int)Math.Round(plainVolley.Shots[0].Damage * 1.12f)), "Multicast receives the relay bonus");
var utility = Preview(Make(stats, SpellId.SmallTeleportBolt), gear);
Require(utility.Shots.Count == 1 && utility.Shots[0].Damage == 0 && utility.TerrariaManaCost == 0, "Utility cast must not spend Terraria mana");
Console.WriteLine("Real compiler: ordered reload, shuffle negative control, multicast, trigger payloads, and read-only preview passed");

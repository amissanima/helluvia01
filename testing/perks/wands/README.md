# Tinker Wand pact checks

Run `python testing/perks/wands/run.py` from the mod root. It builds the real definitions, cast engine, spell registry, preview playback, shot codec, seal and stat pipeline against a minimal Terraria host. It exercises progression and owned-pact gating, three seal rates (including an external provider), positive and negative deck conditions, read-only playback, and recursive wire reconstruction. It does not exercise tModLoader autoload, networking transport, drawing, hit geometry, or live balance.

## Starting balance

All seven are one-rank Codex pacts. Keep a real Tinker Wand in player inventory when binding. Right-click the wand **in hand or in inventory** to open the editor; the **Next Cast** scene uses the same compiled stats as firing and stamps affected launches, including trigger children. The editor's path is a compressed illustration, not a hitbox preview.

| Pact | Unlock after obtaining a wand | Boon | Toll |
| --- | --- | --- | --- |
| The Primer's Tithe (Profane) | Immediately | First paid primary modifier costs 20% less wand mana | +3 cycle ticks |
| Terminal Proof (Profane) | Eye of Cthulhu | Last damaging primary lane of a completed ordered deck (2+ cards, no wrap) deals +14% | +4 cycle ticks |
| Reliquary of Lots (Ascendant) | Hardmode | Shuffled reload (2+ cards) cuts recharge by 18%, up to 12 ticks, when recharge would set cooldown | +3 cycle ticks |
| Choir of Split Light (Ascendant) | Hardmode | Two distinct eligible bolts in the same primary cast narrow their compiled spread by 30% | Those bolts launch 12% slower |
| Litany of the Live Fuse (Cataclysmic) | Any mechanical boss | Immediate damaging payload of a damaging carrier deals +18% | Carrier deals 12% less |
| The Cinder Hourglass (Cataclysmic) | Plantera | Two distinct paid primary modifiers take 4 ticks off a non-reload eligible bolt cast | Eligible bolts live 18% less |
| The Last Palimpsest (Diabolical) | Moon Lord | First damaging primary lane drawn after a real wrap deals +24% | +8 cycle ticks |

Eligible bolts: Spark, Trigger Spark, Triplicate, Bouncing; Nolla is excluded. A lane is one compiled spell, including its original burst; e.g. repeated copies of Spark do not satisfy Choir. An unaffordable, free, copied, negative-cost or trigger-child modifier does not count as paid. Cinder cannot beat the engine's existing cast floor; Primer still taxes an actually paid modifier even if no projectile was affordable. Terminal never stacks on a wrapped cast. Fuse is evaluated once per existing parent/child edge at cast compile time; a nested damaging carrier receives the incoming boon and pays the outgoing toll before rounding. No pact adds casts, projectiles, or a per-cast packet. The shot's old flag field carries attribution; the existing owner snapshot carries resolved damage, speed, spread and lifetime.

The Seal selects one supported pact. Its toll has 0%, 40% or 60% remaining for Profane, Cataclysmic or Diabolical, respectively; the boon stays active. Ascendant pacts are not sealable. Fractions are attenuated before conversion to whole ticks, lifetime or damage. Changing the seal or removing a pact applies on the next preview/cast, not to shots already emitted or to a cast's pending trigger children.

## Live follow-up

- Bind each through the Codex in a progression-eligible test world, then use an isolated test player. Compare sealed/unsealed cycles or payload hits and the editor's Next Cast scene. Use `[Double, Spark, Triplicate]` for Terminal/Choir, `[Trigger Spark, Trigger Spark, Spark]` for Fuse, `[Speed Up, Damage Plus, Spark, Spark]` for Primer/Cinder, and cast twice with `[Spark, Double, Triplicate]` for a wrap. For Lots, use a long-recharge shuffled chassis with two Spark cards; the second cast reloads.
- For multiplayer, equip/target the Seal on the casting client, then inspect the first nested carrier and child damage on the owner, dedicated server and observing client. Compare unsealed and sealed result, payload count, actual impacts and glyph at launch. Test stacked pacts at close and far zoom; glyphs use the existing wand transient cap plus per-owner throttling and intentionally yield to the projectile's gameplay effects. No runtime balance or frame-time claim is made by the headless tests.

# Existing perk downside and multiplayer audit

Scope: existing rarity definitions and their stateful helpers. The seal leaves a selected perk's boons active; its remaining supported downside is 0% Profane, 40% Cataclysmic, or 60% Diabolical. Apply the scale to the harmful delta, not to a completed multiplier. The seal does not rewind an already resolved hit, refund a past payment, or recall existing projectiles. Integer costs/durations use discrete rounding; a positive damaging pulse may still cost at least 1 HP. Sealing an owner does not shield them from shared hazards spawned by another, unsealed pact owner.

## Coverage

| Perk | Supported toll / unchanged limits |
| --- | --- |
| Bloodied Vanguard | Maximum life. |
| Cinder-Veil Step | Defense and dense dash smoke. The burst projectile still produces local soot; cinders and burst damage are boons. |
| Choir of Severed Nerves | Weapon damage. Armor penetration and attack speed are unchanged. |
| Gilded Ballista | Maximum life and movement speed. |
| Gossamer Shroud | Defense and damage reduction. |
| Hemorrhagic Tempo | Life drain, heartbeat distortion and arterial haze. The tempo meter, local hit particles and ruptures remain. |
| Hollow Vessel | Maximum life, maximum mana and movement speed. |
| Ironclad Reliquary | Movement speed and wing duration. |
| Leaden Censer | Attack speed. |
| Severed Conduit | Maximum mana. |
| Tempered Gale | Per-rank defense and damage reduction. |
| Apostate Virtuoso | Maximum life and defense in the cross-mod oath. |
| Covenant of the Blood Shepherd | Miasma damage and slowing; passive viewport tint. The cloud, collision boundary, harvest and Seraph transformation remain. |
| Fourfold Heresy | Restores a share of positive original-class weapon damage modifiers without weakening Occult pooling. Rotation, damage type conversion and bonuses from pre-existing projectiles are unchanged. This does not restore class-specific effect inheritance for converted items. |
| Glass Cannon | Maximum life, defense and received damage; passive vision distortion. Hurt now shows a local prism fracture instead of a full-screen pixel-sort. |
| Lukki Graft | Untethered wing time and the viewport overlay intensity from the perk profile. Terrain anchor rules and visible appendages remain. |
| Tolling of the Iron Basilica | Use-time delta and tremor/camera intensity. The wave, armor-shattering/shield rules and stagger are unchanged. |
| Vesper of the Shattered Horizon | Close-range outgoing damage loss, incoming vulnerability and narrowing vision. The dead zone remains 320 px; its rune ring still marks it. |
| Zenith Meridian | Own-beam burn and persistent visual distortion. Beam size, damage to enemies and cursor control are unchanged. |
| Cataract of Grace | Passive vision impairment. |
| Covenant of Nine Lives | Negative late-life damage, crit and speed tiers; continuous fog, warp/blur, rays and periodic glitches. The 1 HP rule, compact immunity window, star-ray break/Last Breath mechanics and hit-transition cue remain. |
| Edict of Zero Frame Mercy | Shortens the loss of general or hit-specific immunity; weakens the extra hostile projectile's damage instead of rerolling the extra shot; attenuates passive lens effects. Hit and milestone transition cues remain. |
| False Prophet's Gospel | Ward consumption and damage-event visual impairment. Phantom density stays intact because absorbing the phantoms is also the source of the boon. |
| Golgotha's Cadence | Incoming damage per Crescendo, disarm ticks and failure warp. The active Skill-Check gates the next attack, its needle behavior is unchanged, and a miss still resets the streak. |
| Gospel of Universal Malice | Extra non-boss hostile projectile speed. If several nearby owners contribute, the strongest speed delta wins. Piercing, enemy aggression and infighting are coupled to the boon and remain enabled. |
| Litany of Transmuted Matter | Mutated hostile projectile displacement amplitude and shift-specific distortion; not the roll frequency. The shift envelope and outgoing ichor benefits remain. |
| Lucifash's Endless Carnage | Shared global hooks own spawn rate, hostile area/projectile size and extra hostile shot chance. The spawn cap and outgoing benefits are unchanged. No second attenuation in the definition. |
| Marionette of the Pale Hand | Extra wing drain, stretch drain and wall-crush life drain. Collision and tension feedback remain. |
| Schism of the Judas Twin | Transferred projectile damage. The linked twin and separate hit position remain. |
| Stalker | Unmarked damage vulnerability. Fifth-mark execution and scythe hit geometry remain. |
| The Midas Pact | Negative wealth-to-damage/speed, enemy damage above neutral and permanent coin burn. Recoverable hit spill still buys damage reduction and is unchanged. Shared global hooks own negative coin drops and positive spawn-rate escalation. |
| Triad of Perdition | Blood price, cooldown vulnerability and continuous obscuring distortion. The hit reset and cooldown lengths remain. |
| Tunnel of Zealotry | Reversal blood price and deterministic charge loss; passive tunnel distortion. An unsealed turn works as before. |
| Vessel of Volatile Form | Sheep duration, defense loss and passive distortion. Weapon lock still applies during sheep form; the recovery nova and healing are not scaled down. The local recovery cue is anchored to the actual nova radius. |
| Xaeph's Mirror | Reflected hostile damage and the profile's hit warp. Mirror frequency, geometry, friendly reflection damage, homing and boss bonus remain. |

Ascendant and Angelic have no stated seal percentage, so their hooks were audited but remain unchanged: Concentrated Intent (recoil, speed, glare); Aversion (slow-state debuffs and ash); Unfettered Craft (defense and wild spread); Sanguine Draught (max life, stains and vision); Saving Grace (no explicit toll line, but still requires its save skill check). Shared base definitions and covenants are separate ownership.

## Multiplayer findings and verification boundaries

- A Blood Seraph's gameplay timer previously ran inside the `!Main.dedServ` rendering branch. Expiry, original damage-class restoration and miasma creation now run on either runtime. Miasma HP damage runs on the hurt player's simulation. The existing independently simulated censer/harvest state still needs a dedicated-server/client check; a late join does not reconstruct the full prior ritual history.
- Basilica used local `NPC.StrikeNPC` from the player hit hook without a strike message. The attacking owner now sends the NPC strike in multiplayer; the decorative ring is owner-local. Shield and stagger interactions were not exercised in a live fight.
- False Prophet created phantoms authoritatively but kept the phantom flag and source boss slot on the server instance. Extra AI now carries both, including the no-phantom/no-boss state. This addresses identification, not cross-client consumption/despawn or boss-slot reuse.
- Litany previously sampled and kept wave state only at spawn. The authoritative spawn chooses the wave and writes its displacement amplitude and phase for receivers. Shift activation itself is still per player and existing potion-trigger state was not synchronized by this patch.
- Zenith, Tempo, Marionette, Triad and Zealotry direct life costs use the local player's simulation and existing Terraria life synchronization rather than trusting an observer to apply the same charge. Vanilla NPC/player packet behavior was not exercised in a live session.
- Other follow-ups: Fourfold's archetype/Convergence history, cursor-driven Marionette/Judas/Stalker state, caster-only vision, and Zenith's viewport-derived beam extents have no new end-to-end reconciliation. Dedicated-server, owner/observer and live shader playback were not verified. The test harness's `Players/ModTester.plr` and `Worlds/ModTestWorld.wld` fixtures were absent.

## Running checks

`python -B testing/perks/legacy/test_legacy_perks.py` verifies hook wiring, authority guards and the two VFX entry points. `LegacyHookChecks.csproj` references the real compiled mod and loader (`-p:LoaderDir=<tML dir> -p:ModDll=<DLL>`). Run the built executable/DLL with four positional arguments: loader dir, compiled mod DLL, isolated `.tmod`, disposable save path. The executable checks the Glass Cannon hook with an external downside transform, actual False Prophet and Litany Extra AI round trips, and byte equality between the tested DLL and packaged DLL; it does not claim seal equipment or multiplayer transport was simulated. It also asserts the two reused shader files are present in the package.

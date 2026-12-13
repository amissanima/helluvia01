# Familiar v0.9 — habits and wardrobe

Install on the working v0.8.2 (or newer compatible local base). This patch does not touch the seal, weapons, existing Munchkin body sprites, OIIA.mp3, the hotkey handler, or ore policy.

- Care → Habits & rest: enable/disable new contextual reactions; mark the current grounded cat location. Stay within 160 pixels and stand still for 90 ticks. Work, lantern, explicit wait and combat outrank resting. The mark is session-only and clears on death/world entry.
- Mirror → Accessories: none, bow, flower, star; amber, rose or moon lantern. Three separate transparent overlay sets cover all 38 animated body frames, using the same frame and pivot. The gag intentionally keeps its original art. Cosmetic choices and the habits toggle save in the existing care tag; old saves default to no accessory, amber light and habits enabled. Cosmetics are local only (not synced to other players).
- New contextual dialogue: snow, night, water, lava, waking, butterfly and rest, six lines each per language. The existing ambient/talk/quiet controls still apply. The wake effect uses the current pose and a brief scale pulse; no new body animation.
- Existing combat history retained, no new adventure memories or album.

## In-game smoke test
1. Back up the character (.plr and .tplr) and world (.wld and .twld). Build + Reload, check the version in the journal. Confirm O/Щ, L/Д and K/Л, including after chat and inventory. `/pet keys reset` is unchanged.
2. Open mirror → accessories; cycle all four choices. Observe standing, walking, running, flying, sleeping, petting, left/right turns. Verify lantern colors and world lighting, including point and cursor modes. OIIA should still rotate with the original sound/art. Verify choices after relogging.
3. Mark a resting spot while the cat is standing on a dry floor; close the journal and stand nearby. Walk away, enable lantern, issue wait and summon a boss: cat must leave rest to follow higher-priority requests. Clear the mark; on death or world reload it should not persist. Verify a removed floor is no longer a valid site.
4. Observe snow/night/water/lava reactions in a safe test world; idle a curious/playful cat near a butterfly; wake it after sleep. Toggle habits and ambient dialogue, then quiet mode. A cooldown can suppress an individual line.

No tModLoader compiler/runtime was available in the patch environment. Static source, locale, asset sizes and a representative rendered-frame composite were checked. Test inside Terraria before treating this as a release.

# Familiar v0.9.5 — regression and technical polish

This archive is cumulative from v0.8.2; installing v0.9 first is optional but makes debugging easier. It includes the wardrobe overlays and all v0.9 code.

- Safety/priority: abort pending jobs in combat, text capture, menus/focus loss and OIIA; auto-collection does not run during lantern, wait, manual tasks, ground pickup, cargo delivery, deposit or sort. Preserve carried and fetched stacks on cancellation. Deposit revalidates the actual bag item reference, world pickup revalidates object/type/prefix. Transfer rejects aliased source/destination objects; chest sort rejects duplicate references before committing. The standard chest ID restriction stays in place. These checks do not guarantee safety against arbitrary third-party hooks or a crash between player and world saves.
- Performance: ore policy refresh every 30 ticks instead of every scan tick; reduced tile-scan budget at low autonomy; nearby torch search every 15 tracking ticks plus a full final check; reset movement counters when rescued; avoid redundant garden center scans.
- Compact journal: layouts shrink with available logical UI size down to 55% of normal; labels/icons adjust, FAQ still pages; settings includes center journal button. Extremely tiny logical screen sizes below about 218×233 cannot fully fit the minimum panel. No change to global UI scaling.
- `/pet keys [reset]` included in the help catalogue; FAQ updated. No changes to shortcut processing or assignment defaults.

## Regression test matrix (use disposable character and world copies)
- Inventory: count an exact test stack across inventory, bag, cargo and special chests before/after deposit; test partial stacks, full bag, full storage, cancelled pickup, manually grabbed pickup while cat is en route, blocked terrain, favorite inventory item and hotbar. No automatic transfer should duplicate or delete items.
- Chests: two special chests plus one vanilla chest; sort special chests twice. Confirm stable ordering, counts and untouched normal chest. Break/move destination during task; fill destination midflight; cancel while carrying fetched supplies.
- World actions: try valid/invalid torch placement and a garden; mark a garden then remove supporting planter. Check exactly one supply consumed only after successful placement. Turn autonomy to zero and toggle wait/lantern mid-job. Verify no hidden tile changes while typing or spinning.
- Save/reload: save and exit with cargo, supplies, full bag and cosmetic choices; re-enter world, die, re-summon, swap worlds. Counts/cosmetics should survive; session-only garden/rest coordinates should clear. Repeat in single player with mods enabled; do not assume player and world saves are transactional.
- UI: 1920x1080, 1280x720, windowed, high UI scale; drag to edges and recenter. Check every page, FAQ pagination, buttons, gear slot tooltip and keybindings. Check /pet keys and /pet keys reset. Confirm normal and paused-inventory usage.
- Stress: large number of drops, ore veins and many special chests. Check frame pacing, responsiveness and existing boss analytics. No performance benchmark was run on the game.
- Multiplayer: inventory/world automation remains SP only. Local cosmetics only; no new server transfer system or network synchronization. No harvest feature or Infernum phase internals in this patch.

Validation performed outside the game: lexical delimiter balance of 30 C# source files; exact Russian/English locale-key parity (548 flattened keys); all speech variant keys and literal Get keys; unchanged v0.8.2 hotkey code block; 39 overlay sheets / 114 frame overlays match the original frame sizes; 12,000 randomized transfer/sort model cases and 3,000 layout-bound model cases. These Python models are not executed C# or game integration tests. No compilation or real game performance/save test was possible here.

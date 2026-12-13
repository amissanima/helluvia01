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

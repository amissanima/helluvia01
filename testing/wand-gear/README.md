# Wand gear verification

`dotnet run --project testing/wand-gear/Checks.csproj -p:ModAssembly=C:/scratch/helluvia01.dll` executes the real damage class hooks and cast compiler against an isolated build. It checks partial Magic inheritance, ordered reload and shuffle behavior, multicast, trigger payloads, converter thresholds and preview/live parity. No world is loaded.

`python testing/integration-wands/WandPeerProbeRunner.py --scenario gear --package C:/scratch/profile/Mods/helluvia01.tmod [--fixtures C:/scratch/fixtures]` loads exact package bytes in disposable tML profiles. A casting client equips the Relayweaver set, Aether Rectifier and Fusekeeper's Loupe, then casts a trigger into its payload while the server and a second client observe. The assertions cover real class damage/crit stacking, Magic effect exclusion, localized set bonus, one full-price mana payment despite a mana discount, and identical resolved parent/child damage and crit on all three peers.

## Real client armor motion

From the mod root, with Pillow installed:

```sh
python -B testing/integration-wands/WandPeerProbeRunner.py --scenario armor-motion --single --package "$PACKAGE" --fixtures "$FIXTURES"
```

Pass the exact built `helluvia01.tmod` and a disposable fixture root containing `Worlds/ModTestWorld.wld`. Omit `--fixtures` to generate one. The runner builds a separate probe mod, verifies package bytes in the private profile, and loads the private world; it never equips gear on a real save. Keep the **test window** in the foreground until capture finishes (the client can wait for focus after world load). Do not use the installed game window for this run.

The same flat runway is used for both sets, both Terraria body framings, and both directions. `owner/armor-*-contact.png` groups real backbuffer captures: idle, three distinct grounded walk phases, takeoff, landed idle, and a vanilla broadsword swing. `report.json` records observed texture source rectangles, nontransparent pixels, facing/lighting, and pose differences for the helmet, torso, composite shoulder/arm layers, and leggings. `owner/atlas-*.png` contains the equipped textures read from the same game session. Re-run with the same fixture against the baseline and candidate; the old package is expected to exit nonzero on missing armor cells while still writing captures and measurements. Rigid headgear may use the same trimmed art at different anchors; limb motion requires distinct silhouettes, not merely different texture row indices.

Baseline `profile-final/Mods/helluvia01.tmod` (SHA-256 `bfe1bb76eff937c8c6edc276b1ca767cdd0f6dc8cbe3809f1bf561402db76933`) produced all 56 frames. Both sets used one piece of trimmed helmet artwork across 20 painted cells and one trimmed torso image across the sampled standing and jumping torso cells. Legs and sleeves already changed silhouette through the sampled gait, so this was not a frozen player animation. Both outfits submitted empty back-shoulder cells at `(40,56)` and `(40,168)` in the two framings: 48 failed draw checks, with all other assertions passing. Jump naturally omits shoulder submissions on this package.

`draw_assets.py` is the legacy baseline generator, not a check. It **overwrites** equipped and inventory art; do not run it on revised sprite sources to generate a comparison.

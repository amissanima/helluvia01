# Codex and Palladium Seal: live tML verification

Run these from the Helluvia repository root in Git Bash. `$PACKAGE` must be the absolute path to the **final isolated** `helluvia01.tmod`, not the installed copy. Run the clients sequentially so the single-player capture has enough rendering time.

```sh
FIXTURES='C:/Users/osu33/AppData/Local/hermes/cache/scratch/wand-peers-e22a22f79bf5/fixtures'
python -B testing/perks/live/SealProbeRunner.py --package "$PACKAGE" --fixtures "$FIXTURES" --single --capture
python -B testing/perks/live/SealProbeRunner.py --package "$PACKAGE" --fixtures "$FIXTURES" --single --capture --tabs --ui-scale 1.25
python -B testing/perks/live/SealProbeRunner.py --package "$PACKAGE" --fixtures "$FIXTURES"
```

If the scratch world was pruned, omit `--fixtures` to generate a private world. Its source directory is printed and written as `worldFixture` in `report.json`; reuse that directory on the second invocation. Both runs generate fresh disposable players. `--single --capture` saves `owner/codex.png` only after the gameplay assertions pass. Open it and check that the active Pact mark and text render correctly; the runner verifies the real HUD opens the Codex and validates the PNG dimensions, not its text. To additionally verify the actual card gesture, rerun the final single-client command with `--card X Y`, using the visible centre of **The Midas Pact** from that screenshot, in backbuffer pixels. The runner hovers there for the screenshot, then checks two RMB gestures clear and reselect that same pact. If the HUD icon has moved, `--hud X Y` overrides its left-click coordinate.

`--tabs` presses each rarity tab through the Codex update handler, saves each backbuffer (plus a second Diabolical phase), and records their hashes and pixel measurements in `report.json`. It checks hue in the frame, independent surface/ledger tint, the same Midas record color on All and Diabolical, and motion below the icon and inside the record but not in its outer gutter. Use the captures to review the star silhouette and layering. `--ui-scale` explicitly changes the private client's UI scale and checks the value took effect.

### What is verified

- All participating processes load the same package bytes from isolated profiles. Logs contain their exact package paths, manifest MVIDs, PIDs, world, and net mode. The server is explicitly bound to `127.0.0.1` with UPnP off. No live saves are read or changed; installed dependency bytes and minimal launch preferences are copied read-only.
- The player owns Severed Conduit (Profane), Glass Cannon (Cataclysmic), and The Midas Pact (Diabolical). Ownership is seeded identically on each peer via existing fixture deserialization; the probe does **not** claim to verify perk-acquisition or ownership synchronization.
- Only the owner equips the real accessory and submits seal-selection intents. Server and observer report their own vanilla equipment, pact selection, and resolved toll. Unequipped and vanity-only states cannot seal; unowned pacts cannot be selected. Cycling through the three tiers retains respectively 0%, 40%, and 60% of the selected downside. A previous selection is released; unrelated pacts and ownership are unchanged. Removing the accessory restores the toll without discarding the selection; re-equipping restores its effect; toggling the selected pact clears it.
- Direct policy values are cross-checked against the owner's actual maximum mana, maximum life, and magic weapon damage. The weapon damage check holds both magic and general damage boons constant and measures Midas's neutral point through the same game hook. No mod seal flags or selected IDs are written by the test.

### Baseline / artifacts

Use the installed predecessor as `--package` **without `--capture`** for a red run. Both modes must get as far as loading and joining the real world and report missing Seal API/item as the expected baseline failure. The single-client run also exercises opening the existing Codex, without taking a screenshot. Each invocation prints a `seal-live-*` scratch directory with `report.json`, the per-process events and logs, and any requested final screenshot. Scratch is not a permanent archive. Save the report and final screenshot separately if needed. No production or integration-wands files are changed by this runner.

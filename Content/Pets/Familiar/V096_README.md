# Familiar v0.9.6 — journal and controls

Base: v0.9.5, commit `6f31e99eaf71be0d4cc1185ff0b3d63b94d416f7`. Install over that version; extract to the mod root, then Build + Reload. No save migration is needed. The zoom and combat-log visibility settings are optional new save fields; missing fields use defaults. The log itself is session-only. No item or tile placement behavior is replaced.

## Controls

- Journal header − / + changes preferred zoom from 70% to 160% in 10-point steps. Click the percentage to reset to 100%. The displayed number is the effective zoom, fitted to the screen. The panel and hitboxes scale together. The log is docked to the right on analytics, sources, boss history and test details. Settings → combat log on right hides it when screen space is limited.
- Hover over a button for 550 ms (no click required) to show a contextual tooltip. Leaving or clicking resets the delay. Disabled buttons have explanations as well.
- The right panel shows the last 160 events captured by the same player hit and hurt hooks used by the existing analytics, plus timed test start/end/cancel, completed boss attempts and manual stats reset. Times are elapsed game ticks since joining the world, newest first. Arrow buttons browse older/newer pages; Go live resumes following the newest events. Clear only clears log entries. Boss history and DPS totals are independent. Events from unsupported damage hooks are not captured.
- J (Russian keyboard О) activates the existing manual Place Torch action. It requires an active familiar, available standard torches in the supply slot, an empty cursor and single-player outside boss encounters. LMB selects a tile, RMB cancels. O/L/K remain unchanged. The actual torch binding is shown on the button and in /pet keys. Rebind in Terraria mod controls; /pet keys reset restores O/L/K/J together if necessary.
- OIIA keeps the upright spinning animation and original audio; the speech bubble is suppressed, including stale synced meme speech. Quiet mode and meme toggle still apply.

## In-game test checklist

1. Open journal with O/Щ. Enlarge and shrink using the header, drag the panel, click percentage to reset. Repeat on analytics at different game UI scales/resolutions. Open and close the journal and re-enter the world: preferred zoom and visibility should persist.
2. Hover several navigation, toggle, stepper, disabled and mirror buttons for half a second; move away; verify the tooltip stays inside screen and doesn't trigger actions. Test chest sort button too.
3. Strike a dummy, let an enemy hurt you, run/cancel a timed test, and view analytics. Check that events appear at the right. Generate more than 160 hits; inspect older/newer pages and Go live, clear the log, verify DPS is unaffected. Re-enter world: log should reset, saved boss history should remain.
4. Check J/О with the journal closed, sufficient torches and an empty cursor; select valid tile, invalid tile, cancel, and hold the key. Confirm the standard action consumes only on success. Check O/L/K still work and do not trigger while typing chat. Check remapping and /pet keys.
5. Trigger OIIA: spin and audio should play normally (unless muted); no OIIA text should render. Verify ordinary speech still renders.

Static checks only in the patch authoring environment; no tModLoader compiler or actual game available. Test on a backup world when verifying tile-placement behavior.

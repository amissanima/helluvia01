# Codex checks

`dotnet run --project testing/perks/codex/Checks.csproj` compiles the production input and layout helper into a standalone check. It verifies RMB eligibility/routing, explicit LMB unbind, independent press/hold tracking, and scroll and fit math. Rendering, engine input consumption and multiplayer authority require a tModLoader client.

## Client checks

- Open from the bottom-left crimson HUD cross. The Witch's Altar should use the same layout and show Helluvia prices. LMB inspects; the `+` and `-` buttons bind and unbind (or awaken/sever Heresy). Over the panel, neither action should reach a background inventory slot or use the held item, and scrolling either pane should not change the hotbar slot.
- Start with an equipped Palladium Seal and at least one bound regular pact of each supported rarity. RMB selects, clears the same pact, or switches to another; verify the strip shows the actual target and **100% / 60% / 40%** downside reduction respectively, without changing ranks, Helluvia, or boons. Unequip (or move to vanity), check the saved target is paused, and re-equip. RMB on unbound, Ascendant, Angelic, and Heretic entries should be a no-op.
- Try a small client with non-default Terraria UI scale. Drag the title and resize from the bottom-right corner; confirm the panel stays inside the viewport. Scroll both panes by wheel, track click, and thumb drag. Use a long description to check the record remains legible.
- For a mod-driven client probe, inject clicks before the Codex `UpdateUI` runs, not inside its interface-layer `DrawSelf`. The zoomed HUD click is `(40, Main.screenHeight - 42)` (use `-104` while chat is drawn). `_codexBounds` is in design units; `CodexPanels.Row(i)` maps visible row indices. For a click in Terraria's UI coordinates, multiply by `_codexScale` when set; for backbuffer coordinates, multiply by `Main.UIScale` as well.

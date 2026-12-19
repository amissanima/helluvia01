#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Items;
using helluvia01.Content.Mechanics.Perks;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ReLogic.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI.Chat;
using static helluvia01.Content.UI.CustomTooltipRenderer;

namespace helluvia01.Content.UI;

public sealed partial class PerkSelectionUISystem
{
    private const int RowHeight = 68;
    private const int RowStep = 78;
    private const int TextStep = 21;
    private const float BodyScale = 0.88f;

    private static readonly Color Ivory = new(252, 236, 224);
    private static readonly Color Quiet = new(176, 156, 166);
    private static readonly Color Gold = new(255, 214, 118);
    private static readonly Color InsufficientRed = new(242, 86, 102);
    private static readonly Color Palladium = new(255, 192, 122);
    private static readonly Color ObsidianBlack = new(4, 1, 5);

    private static readonly CodexPalette AllPalette = new(new(215, 28, 56), new(42, 7, 15), new(255, 220, 215));
    private static CodexPalette HereticPalette => new(HereticPrimary, HereticDark, HereticHighlight);

    private static readonly (CodexRarityFilter Filter, string Label)[] Tabs =
    [
        (CodexRarityFilter.All, "ALL"),
        (CodexRarityFilter.Diabolical, "DIABOLICAL"),
        (CodexRarityFilter.Angelic, "ANGELIC"),
        (CodexRarityFilter.Cataclysmic, "CATACLYSMIC"),
        (CodexRarityFilter.Ascendant, "ASCENDANT"),
        (CodexRarityFilter.Profane, "PROFANE"),
        (CodexRarityFilter.Heretic, "HERETIC")
    ];

    private enum Grab { None, Window, Resize, Ledger, Details }
    private enum ControlTone { Neutral, Danger, Gold, Heretic }

    private readonly record struct DetailLine(string Text, Color Color, TooltipEntryKind Kind, bool IsHeaderStart);

    private readonly List<CodexEntry> _codexEntries = new(48);
    private readonly List<DetailLine> _detailLines = new(32);
    private readonly Dictionary<string, float> _rowSelectAnim = new(64);
    private readonly Dictionary<string, float> _rowHoverAnim = new(64);
    private readonly Dictionary<string, TooltipProfile> _titleProfileCache = new(64);
    private readonly CodexPointer _codexPointer = new();

    private CodexRarityFilter _rarityFilter;
    private Rectangle _codexBounds;
    private bool _codexBoundsInitialized;
    private float _codexScale = 1f;
    private string? _inspectedId;
    private TooltipProfile? _inspectedProfile;
    private DynamicSpriteFont? _cachedFancyFont;
    private bool _searchedFancyFont;
    private int _ledgerScroll, _detailScroll;
    private bool _blocksPointer;
    private Grab _grab;
    private Point _grabOffset;

    private bool IsNpcMerchantMode => _codexNpcIndex >= 0;

    private readonly record struct CodexPalette(Color Primary, Color Dark, Color Highlight)
    {
        internal Color Void => Color.Lerp(new Color(9, 4, 11), Dark, 0.20f) * 0.97f;
        internal Color Well => Color.Lerp(new Color(6, 2, 8), Dark, 0.20f) * 0.96f;
        internal Color Plate => Color.Lerp(new Color(14, 5, 12), Dark, 0.40f) * 0.96f;
        internal Color RowBound => Color.Lerp(new Color(12, 4, 10), Dark, 0.46f) * 0.96f;
        internal Color OuterEdge => Color.Lerp(Color.Black, Primary, 0.34f);
        internal Color Line => Color.Lerp(new Color(48, 15, 24), Primary, 0.38f);
        internal (Color Primary, Color Dark, Color Highlight) CardColors => (Primary, Dark, Highlight);
    }

    private readonly record struct CodexEntry(PerkDefinition? Perk, HereticCovenantDefinition? Heresy)
    {
        internal string Id => Perk?.Name ?? Heresy!.Name;
        internal string Title => Perk?.DisplayName ?? Heresy!.DisplayName;
        internal CodexPalette Palette => Perk is { } perk ? RarityPalette(perk.Rarity) : HereticPalette;
        internal CardAmbientStyle AmbientStyle => Perk?.Rarity switch
        {
            PerkRarity.Diabolical => CardAmbientStyle.DiabolicalStars,
            PerkRarity.Profane => CardAmbientStyle.ProfaneEmbers,
            PerkRarity.Cataclysmic => CardAmbientStyle.CataclysmicEmbers,
            PerkRarity.Angelic => CardAmbientStyle.AngelicMotes,
            PerkRarity.Ascendant => CardAmbientStyle.AscendantDust,
            _ => CardAmbientStyle.HereticInferno
        };
    }

    private readonly record struct CodexPanels(Rectangle Bounds, bool MerchantMode)
    {
        internal Rectangle Close => new(Bounds.Right - 42, Bounds.Y + 14, 28, 26);
        internal Rectangle Clear => new(Close.X - 92, Close.Y, 84, Close.Height);
        internal Rectangle Roll => new(Clear.X - 88, Close.Y, 80, Close.Height);
        internal Rectangle Drag => new(Bounds.X + 6, Bounds.Y, Bounds.Width - 230, 56);
        internal Rectangle Resize => new(Bounds.Right - 20, Bounds.Bottom - 20, 20, 20);
        internal Rectangle Seal => new(Bounds.X + 16, Bounds.Y + 61, Bounds.Width - 32, 61);
        internal Rectangle Owned => new(Close.Right - 96, Bounds.Y + 131, 96, 26);
        internal Rectangle Ledger => new(Bounds.X + 16, Bounds.Y + 170, (Bounds.Width - 44) * 46 / 100, Bounds.Height - 217);
        internal Rectangle Details => new(Ledger.Right + 12, Ledger.Y, Bounds.Right - Ledger.Right - 28, Ledger.Height);
        internal Rectangle LedgerTrack => Track(Ledger, 40);
        internal Rectangle DetailTrack => Track(Details, MerchantMode ? 138 : 92);
        internal int LedgerCapacity => Math.Max(1, (LedgerTrack.Height + RowStep - RowHeight) / RowStep);
        internal int DetailCapacity => Math.Max(1, DetailTrack.Height / TextStep);

        internal Rectangle DetailBindButton
        {
            get
            {
                int innerW = Details.Width - 28;
                int btnW = (innerW - 8) / 2;
                return new(Details.X + 14, Details.Y + 95, btnW, 32);
            }
        }

        internal Rectangle DetailUnbindButton
        {
            get
            {
                Rectangle left = DetailBindButton;
                return new(left.Right + 8, left.Y, Details.Right - 14 - (left.Right + 8), left.Height);
            }
        }

        private static Rectangle Track(Rectangle pane, int top) => new(pane.Right - 11, pane.Y + top, 5, Math.Max(20, pane.Height - top - 8));
        internal Rectangle Row(int index) => new(Ledger.X + 10, LedgerTrack.Y + index * RowStep, Ledger.Width - 28, RowHeight);
        internal Rectangle Tab(int index, int count)
        {
            int start = Bounds.X + 16;
            int width = Owned.X - start - 7;
            int left = start + width * index / count;
            return new(left, Owned.Y, start + width * (index + 1) / count - left - 4, Owned.Height);
        }
    }

    public override void Load()
    {
        if (!Main.dedServ)
            On_Main.DrawInterface += DrawInterfaceWithoutCodexClicks;
    }

    public override void Unload()
    {
        if (!Main.dedServ)
            On_Main.DrawInterface -= DrawInterfaceWithoutCodexClicks;
    }

    private void DrawInterfaceWithoutCodexClicks(On_Main.orig_DrawInterface orig, Main self, GameTime gameTime)
    {
        if (!_blocksPointer)
        {
            orig(self, gameTime);
            return;
        }
        bool left = Main.mouseLeft;
        bool right = Main.mouseRight;
        Main.mouseLeft = Main.mouseRight = false;
        try { orig(self, gameTime); }
        finally
        {
            Main.mouseLeft = left;
            Main.mouseRight = right;
        }
    }

    internal void BlockCodexWorldControls(Player player)
    {
        if (!_blocksPointer || player.whoAmI != Main.myPlayer)
            return;
        player.mouseInterface = true;
        player.controlUseItem = false;
        player.controlUseTile = false;
    }

    public void OpenCodexFromNpc(int npcIndex) => OpenCodex(npcIndex);

    private void OpenCodex(int npcIndex)
    {
        _codexOpen = true;
        _codexNpcIndex = npcIndex;
        _grab = Grab.None;
        _ledgerScroll = _detailScroll = 0;
        _inspectedId = null;
        _inspectedProfile = null;
        SoundEngine.PlaySound(SoundID.MenuOpen);
    }

    private void CloseCodex(bool playSound = false)
    {
        _codexOpen = false;
        _codexNpcIndex = -1;
        _grab = Grab.None;
        if (playSound)
            SoundEngine.PlaySound(SoundID.MenuClose);
    }

    private void ResetCodexLayout()
    {
        _blocksPointer = false;
        _codexBoundsInitialized = false;
        _codexPointer.Update(false, false, false);
        _codexEntries.Clear();
        _detailLines.Clear();
        _rowSelectAnim.Clear();
        _rowHoverAnim.Clear();
        _titleProfileCache.Clear();
        _inspectedProfile = null;
        _cachedFancyFont = null;
        _searchedFancyFont = false;
    }

    private DynamicSpriteFont? ResolveFancyTitleFont()
    {
        if (_searchedFancyFont)
            return _cachedFancyFont;

        _searchedFancyFont = true;
        foreach (PerkDefinition perk in PerkRegistry.All)
        {
            TooltipProfile probe = perk.BuildTooltipProfile(0, 240f);
            if (probe.CustomTitleFont != null)
            {
                _cachedFancyFont = probe.CustomTitleFont;
                break;
            }
        }
        return _cachedFancyFont;
    }

    private TooltipProfile GetCachedRowTitleProfile(CodexEntry entry, PerkPlayer perks)
    {
        if (_titleProfileCache.TryGetValue(entry.Id, out TooltipProfile cached))
            return cached;

        TooltipProfile built = entry.Perk is { } perk
            ? perk.BuildTooltipProfile(0, 240f)
            : BuildHereticTooltipProfile(entry.Heresy!, perks, 240f);
        _titleProfileCache[entry.Id] = built;
        return built;
    }

    private static Rectangle GetHudToggleRect() => new(22,
        Math.Max(0, Main.screenHeight - (Main.drawingPlayerChat ? 86 : 24) - HudIconSize), HudIconSize, HudIconSize);

    private Point CodexMouse() => new((int)MathF.Floor(Main.mouseX / _codexScale), (int)MathF.Floor(Main.mouseY / _codexScale));

    private void FitCodex(bool leftDown)
    {
        var (scale, maxWidth, maxHeight) = CodexLayout.Fit(Main.screenWidth, Main.screenHeight);
        _codexScale = scale;
        Point mouse = CodexMouse();
        const int margin = CodexLayout.Margin;
        int width = _codexBoundsInitialized ? _codexBounds.Width : CodexLayout.DefaultWidth;
        int height = _codexBoundsInitialized ? _codexBounds.Height : CodexLayout.DefaultHeight;
        int x = _codexBoundsInitialized ? _codexBounds.X : (maxWidth - Math.Min(width, maxWidth)) / 2 + margin;
        int y = _codexBoundsInitialized ? _codexBounds.Y : (maxHeight - Math.Min(height, maxHeight)) / 2 + margin;
        if (leftDown && _grab == Grab.Window)
        {
            x = mouse.X - _grabOffset.X;
            y = mouse.Y - _grabOffset.Y;
        }
        if (leftDown && _grab == Grab.Resize)
        {
            width = Math.Min(mouse.X - x + _grabOffset.X, maxWidth - x + margin);
            height = Math.Min(mouse.Y - y + _grabOffset.Y, maxHeight - y + margin);
        }
        width = Math.Clamp(width, CodexLayout.MinimumWidth, maxWidth);
        height = Math.Clamp(height, CodexLayout.MinimumHeight, maxHeight);
        _codexBounds = new(Math.Clamp(x, margin, maxWidth - width + margin), Math.Clamp(y, margin, maxHeight - height + margin), width, height);
        _codexBoundsInitialized = true;
    }

    public override void UpdateUI(GameTime gameTime)
    {
        if (Main.dedServ || Main.gameMenu || Main.LocalPlayer is not { active: true } player)
            return;
        var perks = player.GetModPlayer<PerkPlayer>();
        bool available = !perks.HasPendingSelection && !Main.mapFullscreen && !Main.ingameOptionsWindow;
        bool left = Main.mouseLeft;
        if (!left)
            _grab = Grab.None;
        if (_codexOpen && available)
            FitCodex(left);
        Point mouse = CodexMouse();
        bool onPanel = available && _codexOpen && _codexBounds.Contains(mouse);
        bool onToggle = available && !onPanel && GetHudToggleRect().Contains(Main.MouseScreen.ToPoint());
        CodexPointerFrame input = _codexPointer.Update(onPanel || onToggle, left, Main.mouseRight);
        _blocksPointer = input.BlocksPointer;
        if (_blocksPointer)
        {
            player.mouseInterface = true;
            player.noThrow = Math.Max(player.noThrow, 2);
            PlayerInput.LockVanillaMouseScroll("helluvia01: Blood Covenant Codex");
        }
        if (perks.HasPendingSelection || (IsNpcMerchantMode && !MerchantInRange(player)))
            CloseCodex();
        if (!available)
            return;
        if (_codexOpen && Main.keyState.IsKeyDown(Keys.Escape))
        {
            CloseCodex(playSound: true);
            return;
        }
        if (onToggle && input.LeftPressed && !input.RightPressed)
        {
            if (_codexOpen)
                CloseCodex(playSound: true);
            else
            {
                OpenCodex(-1);
                FitCodex(left);
            }
        }
        if (!_codexOpen)
            return;
        UpdateCodexWindow(player, perks, new(_codexBounds, IsNpcMerchantMode), mouse, input, onPanel);
    }

    private bool MerchantInRange(Player player) => _codexNpcIndex < Main.maxNPCs && Main.npc[_codexNpcIndex].active &&
        Vector2.DistanceSquared(player.Center, Main.npc[_codexNpcIndex].Center) <= 320f * 320f;

    private void UpdateCodexWindow(Player player, PerkPlayer perks, CodexPanels panels, Point mouse, CodexPointerFrame input, bool onPanel)
    {
        bool click = onPanel && input.LeftPressed && !input.RightPressed;
        if (click && panels.Close.Contains(mouse))
        {
            CloseCodex(playSound: true);
            return;
        }
        if (click && panels.Drag.Contains(mouse))
        {
            _grab = Grab.Window;
            _grabOffset = mouse - panels.Bounds.Location;
        }
        if (click && panels.Resize.Contains(mouse))
        {
            _grab = Grab.Resize;
            _grabOffset = new(panels.Bounds.Right - mouse.X, panels.Bounds.Bottom - mouse.Y);
        }
        if (click && !IsNpcMerchantMode)
        {
            if (panels.Clear.Contains(mouse) && perks.ActiveStacks.Count > 0)
            {
                perks.ClearPerks();
                SoundEngine.PlaySound(SoundID.MenuClose);
            }
            if (panels.Roll.Contains(mouse) && perks.OpenSelection(3))
            {
                CloseCodex();
                SoundEngine.PlaySound(SoundID.Item119 with { Pitch = -0.25f, Volume = 0.8f });
                return;
            }
        }
        if (click && panels.Owned.Contains(mouse))
        {
            _onlyOwned = !_onlyOwned;
            _ledgerScroll = 0;
            SoundEngine.PlaySound(SoundID.MenuTick);
        }
        for (int i = 0; click && i < Tabs.Length; i++)
        {
            if (!panels.Tab(i, Tabs.Length).Contains(mouse) || _rarityFilter == Tabs[i].Filter)
                continue;
            _rarityFilter = Tabs[i].Filter;
            _ledgerScroll = 0;
            SoundEngine.PlaySound(SoundID.MenuTick);
            break;
        }

        RefreshCodexEntries(perks);

        // Клики по кнопкам [+] BIND / [-] UNBIND внутри правой карточки PACT RECORD в режиме алтаря
        bool handledDetailAction = false;
        if (click && _grab == Grab.None && IsNpcMerchantMode && _inspectedId is not null)
        {
            int idx = _codexEntries.FindIndex(e => e.Id == _inspectedId);
            if (idx >= 0)
            {
                CodexEntry inspected = _codexEntries[idx];
                if (panels.DetailBindButton.Contains(mouse))
                {
                    ChangeBinding(player, perks, inspected, true);
                    handledDetailAction = true;
                }
                else if (panels.DetailUnbindButton.Contains(mouse))
                {
                    ChangeBinding(player, perks, inspected, false);
                    handledDetailAction = true;
                }

                if (handledDetailAction)
                {
                    RefreshCodexEntries(perks);
                    _ledgerScroll = CodexLayout.Scroll(_ledgerScroll, 0, _codexEntries.Count, panels.LedgerCapacity);
                }
            }
        }

        int wheelDelta = PlayerInput.ScrollWheelDeltaForUI;
        int wheel = wheelDelta == 0 ? 0 : Math.Sign(wheelDelta) * Math.Max(1, Math.Abs(wheelDelta) / 120);
        _ledgerScroll = UpdateScroll(panels.LedgerTrack, mouse, click, panels.Ledger.Contains(mouse) ? wheel : 0,
            _ledgerScroll, _codexEntries.Count, panels.LedgerCapacity, Grab.Ledger);

        if (!handledDetailAction && onPanel && _grab == Grab.None && (input.LeftPressed || input.RightPressed))
        {
            for (int i = 0; i < panels.LedgerCapacity && i + _ledgerScroll < _codexEntries.Count; i++)
            {
                Rectangle row = panels.Row(i);
                if (!row.Contains(mouse))
                    continue;
                CodexEntry selected = _codexEntries[i + _ledgerScroll];
                var seal = player.GetModPlayer<PactSealPlayer>();
                var (bind, unbind) = RowButtons(row);
                CodexTarget target = unbind.Contains(mouse) ? CodexTarget.Unbind : bind.Contains(mouse) ? CodexTarget.Bind : CodexTarget.Card;
                var action = CodexInteraction.Resolve(input.LeftPressed, input.RightPressed, target,
                    selected.Perk is not null && input.RightPressed && seal.CanSeal(selected.Id));
                if (action != CodexAction.None)
                    Inspect(selected.Id);
                switch (action)
                {
                    case CodexAction.ToggleSeal:
                        seal.RequestToggleSeal(selected.Id);
                        SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = 0.25f });
                        break;
                    case CodexAction.Bind:
                        ChangeBinding(player, perks, selected, true);
                        break;
                    case CodexAction.Unbind:
                        ChangeBinding(player, perks, selected, false);
                        break;
                }
                if (input.LeftPressed)
                {
                    RefreshCodexEntries(perks);
                    _ledgerScroll = CodexLayout.Scroll(_ledgerScroll, 0, _codexEntries.Count, panels.LedgerCapacity);
                }
                break;
            }
        }

        UpdateRowAnimations(panels, mouse);
        PrepareDetailLines(player, perks, panels);
        _detailScroll = UpdateScroll(panels.DetailTrack, mouse, click, panels.Details.Contains(mouse) ? 3 * wheel : 0,
            _detailScroll, _detailLines.Count, panels.DetailCapacity, Grab.Details);
    }

    private void UpdateRowAnimations(CodexPanels panels, Point mouse)
    {
        for (int i = 0; i < _codexEntries.Count; i++)
        {
            string id = _codexEntries[i].Id;
            bool isSelected = id == _inspectedId;
            bool isHovered = false;

            int visibleIdx = i - _ledgerScroll;
            if (_grab == Grab.None && visibleIdx >= 0 && visibleIdx < panels.LedgerCapacity)
                isHovered = panels.Row(visibleIdx).Contains(mouse);

            float prevSel = _rowSelectAnim.TryGetValue(id, out float s) ? s : 0f;
            float prevHov = _rowHoverAnim.TryGetValue(id, out float h) ? h : 0f;

            _rowSelectAnim[id] = MathHelper.Lerp(prevSel, isSelected ? 1f : 0f, 0.20f);
            _rowHoverAnim[id] = MathHelper.Lerp(prevHov, isHovered ? 1f : 0f, 0.22f);
        }
    }

    private void RefreshCodexEntries(PerkPlayer perks)
    {
        _codexEntries.Clear();
        if (_rarityFilter == CodexRarityFilter.Heretic)
        {
            foreach (var heresy in HereticCovenantRegistry.All)
                if (!_onlyOwned || perks.HasHereticCovenant(heresy.Name))
                    _codexEntries.Add(new(null, heresy));
        }
        else
        {
            foreach (var perk in PerkRegistry.All)
                if (MatchesRarityFilter(perk.Rarity, _rarityFilter) && (!_onlyOwned || perks.GetStacks(perk.Name) > 0))
                    _codexEntries.Add(new(perk, null));
        }
        _codexEntries.Sort((a, b) =>
        {
            int byRarity = Nullable.Compare(b.Perk?.Rarity, a.Perk?.Rarity);
            if (byRarity != 0)
                return byRarity;
            int bound = IsBound(perks, b).CompareTo(IsBound(perks, a));
            return bound != 0 ? bound : StringComparer.Ordinal.Compare(a.Title, b.Title);
        });
        if (!_codexEntries.Exists(e => e.Id == _inspectedId))
            Inspect(_codexEntries.Count == 0 ? null : _codexEntries[0].Id);
    }

    private static bool IsBound(PerkPlayer perks, CodexEntry entry) => entry.Perk is { } perk
        ? perks.GetStacks(perk.Name) > 0 : perks.HasHereticCovenant(entry.Id);

    private void Inspect(string? id)
    {
        if (_inspectedId == id)
            return;
        _inspectedId = id;
        _detailScroll = 0;
    }

    private static (Rectangle Bind, Rectangle Unbind) RowButtons(Rectangle row) =>
        (new(row.Right - 32, row.Y + (row.Height - 26) / 2, 26, 26),
         new(row.Right - 62, row.Y + (row.Height - 26) / 2, 26, 26));

    private static (int OwnedParts, bool AllUnlocked, int BindCost, int UnbindCost) HeresyBinding(
        Player player, PerkPlayer perks, HereticCovenantDefinition heresy)
    {
        int owned = 0, bind = 0, unbind = 0;
        bool unlocked = true;
        foreach (string id in heresy.RequiredPerkNames)
        {
            if (!PerkRegistry.TryGet(id, out var part) || part is null)
            {
                unlocked = false;
                continue;
            }
            unlocked &= part.IsUnlocked(player);
            int stacks = perks.GetStacks(id);
            if (stacks > 0)
            {
                owned++;
                unbind += GetUnbindCost(part.Rarity) * stacks;
            }
            else
                bind += GetBindCost(part.Rarity);
        }
        return (owned, unlocked, bind, unbind);
    }

    private void ChangeBinding(Player player, PerkPlayer perks, CodexEntry entry, bool bind)
    {
        bool changed = false;
        if (entry.Perk is { } perk)
        {
            int stacks = perks.GetStacks(perk.Name);
            bool shift = !IsNpcMerchantMode && (Main.keyState.IsKeyDown(Keys.LeftShift) || Main.keyState.IsKeyDown(Keys.RightShift));
            int cost = bind ? GetBindCost(perk.Rarity) : GetUnbindCost(perk.Rarity);
            if ((bind ? perk.IsUnlocked(player) && stacks < perk.MaxStacks : stacks > 0) &&
                (!IsNpcMerchantMode || TryConsumeHelluvia(player, cost)))
            {
                bool step;
                do
                {
                    step = bind ? perks.TryGrantPerk(perk) : perks.TryRemovePerk(perk);
                    changed |= step;
                }
                while (shift && step);
            }
        }
        else if (entry.Heresy is { } heresy)
        {
            var state = HeresyBinding(player, perks, heresy);
            if ((bind ? state.AllUnlocked && !perks.HasHereticCovenant(heresy.Name) : state.OwnedParts > 0) &&
                (!IsNpcMerchantMode || TryConsumeHelluvia(player, bind ? state.BindCost : state.UnbindCost)))
            {
                foreach (string id in heresy.RequiredPerkNames)
                {
                    if (!PerkRegistry.TryGet(id, out var part) || part is null)
                        continue;
                    if (bind && perks.GetStacks(id) == 0)
                        changed |= perks.TryGrantPerk(part);
                    else if (!bind)
                        while (perks.TryRemovePerk(part))
                            changed = true;
                }
            }
        }
        SoundEngine.PlaySound(changed && IsNpcMerchantMode ? SoundID.Coins : SoundID.MenuTick with
            { Pitch = !changed ? -0.6f : bind ? 0.25f : -0.25f });
    }

    private void PrepareDetailLines(Player player, PerkPlayer perks, CodexPanels panels)
    {
        _detailLines.Clear();
        _inspectedProfile = null;
        if (_inspectedId is null)
            return;

        CodexEntry entry = _codexEntries.Find(e => e.Id == _inspectedId);
        int width = panels.DetailTrack.Left - panels.Details.X - 24;
        var font = FontAssets.MouseText.Value;
        TooltipProfile profile = entry.Perk is { } perk
            ? perk.BuildTooltipProfile(Math.Max(0, perks.GetStacks(perk.Name) - 1), width)
            : BuildHereticTooltipProfile(entry.Heresy!, perks, width);
        _inspectedProfile = profile;

        if (profile.Entries is null)
            return;

        bool inQuote = false;
        foreach (var line in profile.Entries)
        {
            if (line.Kind == TooltipEntryKind.WandSpellGrid)
                continue;

            if (line.Kind == TooltipEntryKind.AbilityHeader && _detailLines.Count > 0)
                _detailLines.Add(new DetailLine(string.Empty, Color.Transparent, TooltipEntryKind.Body, false));

            if (line.Kind == TooltipEntryKind.Quote && !inQuote && _detailLines.Count > 0)
                _detailLines.Add(new DetailLine(string.Empty, Color.Transparent, TooltipEntryKind.Body, false));
            inQuote = line.Kind == TooltipEntryKind.Quote;

            int effectiveWidth = line.Kind switch
            {
                TooltipEntryKind.AbilityHeader => Math.Max(40, width - 24),
                TooltipEntryKind.Bullet => Math.Max(40, width - 10),
                _ => width
            };

            Color defaultCol = line.Kind switch
            {
                TooltipEntryKind.AbilityHeader => profile.PrimaryColor,
                TooltipEntryKind.Quote => Color.Lerp(profile.PrimaryColor, profile.HighlightColor, 0.35f),
                _ => Ivory
            };

            string prefix = line.Kind == TooltipEntryKind.Bullet ? "•  " : string.Empty;
            AddDetail(prefix + line.TextProvider(player), line.Color ?? defaultCol, line.Kind, effectiveWidth, font);
        }
    }

    private void AddDetail(string text, Color color, TooltipEntryKind kind, int width, DynamicSpriteFont font)
    {
        string[] lines = Utils.WordwrapString(text, font, (int)(width / BodyScale), 64, out _);
        bool first = true;
        foreach (string? line in lines)
        {
            if (string.IsNullOrWhiteSpace(line))
                continue;
            _detailLines.Add(new DetailLine(line.TrimEnd(), color, kind, first && kind == TooltipEntryKind.AbilityHeader));
            first = false;
        }
    }

    private int UpdateScroll(Rectangle track, Point mouse, bool click, int wheel, int offset, int total, int capacity, Grab grab)
    {
        offset = CodexLayout.Scroll(offset, _grab == Grab.None ? wheel : 0, total, capacity);
        if (total <= capacity)
        {
            if (_grab == grab)
                _grab = Grab.None;
            return 0;
        }
        int max = total - capacity;
        Rectangle thumb = ScrollThumb(track, offset, max, total, capacity);
        Rectangle hitTrack = new(track.X - 4, track.Y, track.Width + 8, track.Height);
        if (click && _grab == Grab.None && hitTrack.Contains(mouse))
        {
            _grab = grab;
            _grabOffset.Y = mouse.Y >= thumb.Top && mouse.Y < thumb.Bottom ? mouse.Y - thumb.Y : thumb.Height / 2;
        }
        return _grab == grab ? CodexLayout.OffsetFromThumb(mouse.Y - track.Y - _grabOffset.Y, track.Height - thumb.Height, max) : offset;
    }

    private static Rectangle ScrollThumb(Rectangle track, int offset, int max, int total, int capacity)
    {
        int size = Math.Max(20, track.Height * capacity / total);
        int y = track.Y + (int)MathF.Round((track.Height - size) * (offset / (float)max));
        return new(track.X, y, track.Width, size);
    }

    private void DrawCodexWindow(SpriteBatch sb, Player player, PerkPlayer perks)
    {
        if (!_codexBoundsInitialized || Main.mapFullscreen || Main.ingameOptionsWindow)
            return;
        Matrix transform = Matrix.CreateScale(_codexScale) * Main.UIScaleMatrix;
        if (_codexScale == 1f)
        {
            DrawCodex(sb, player, perks, transform, Main.SamplerStateForCursor, sb.GraphicsDevice.RasterizerState);
            return;
        }
        sb.End();
        sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None,
            RasterizerState.CullCounterClockwise, null, transform);
        try { DrawCodex(sb, player, perks, transform, SamplerState.LinearClamp, RasterizerState.CullCounterClockwise); }
        finally
        {
            sb.End();
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None,
                RasterizerState.CullCounterClockwise, null, Main.UIScaleMatrix);
        }
    }

    private void DrawCodex(SpriteBatch sb, Player player, PerkPlayer perks, Matrix transform, SamplerState sampler, RasterizerState rasterizer)
    {
        CodexPanels panels = new(_codexBounds, IsNpcMerchantMode);
        Point mouse = CodexMouse();
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        DynamicSpriteFont font = FontAssets.MouseText.Value;
        DynamicSpriteFont? fancyFont = ResolveFancyTitleFont();
        var seal = player.GetModPlayer<PactSealPlayer>();
        string sealedId = seal.SealedPactId;
        bool equipped = seal.HasEquippedSeal;
        int balance = IsNpcMerchantMode ? CountPlayerHelluvia(player) : 0;

        CodexPalette theme = FilterPalette(_rarityFilter);
        Rectangle panel = panels.Bounds;

        // Внешний оккультный ореол, обсидиановая основа и двойная рамка
        sb.Draw(pixel, new Rectangle(panel.X - 4, panel.Y - 4, panel.Width + 8, panel.Height + 8), Color.Black * 0.88f);
        sb.Draw(pixel, panel, theme.Void);
        DrawRectOutline(sb, pixel, panel, theme.OuterEdge, 2);
        DrawRectOutline(sb, pixel, new Rectangle(panel.X + 2, panel.Y + 2, panel.Width - 4, panel.Height - 4), theme.Primary * 0.90f, 1);

        // Шапка и футер
        Rectangle headerBg = new(panel.X + 4, panel.Y + 4, panel.Width - 8, 52);
        sb.Draw(pixel, headerBg, theme.Plate);
        if (_grab == Grab.Window || panels.Drag.Contains(mouse))
            sb.Draw(pixel, headerBg, theme.Primary * 0.08f);

        sb.Draw(pixel, new Rectangle(panel.X + 4, panel.Bottom - 45, panel.Width - 8, 41), theme.Plate);
        sb.Draw(pixel, new Rectangle(panel.X + 12, panel.Bottom - 45, panel.Width - 24, 1), theme.Line * 0.85f);

        DrawDiamondDivider(sb, panel.Center.X, panel.Y + 56f, panel.Width - 28f, 3.6f, theme.Primary, 0.72f);

        int x = panel.X + 16;

        // В режиме алтаря справа сверху — оформленный баланс Helluvia с анимированной монетой и золото-красным разделителем со звездой
        int rightBoundaryX = panels.Roll.X;
        if (IsNpcMerchantMode)
        {
            Rectangle walletRect = DrawHeaderHelluviaWallet(sb, font, panel, panels.Close, balance);
            rightBoundaryX = walletRect.X - 6;
        }

        int titleWidth = Math.Max(120, rightBoundaryX - x - 12);

        DynamicSpriteFont headerFont = fancyFont ?? FontAssets.DeathText.Value;
        float headerScale = fancyFont != null ? 0.95f : 0.39f;
        Text(sb, headerFont, IsNpcMerchantMode ? "COVENANT ALTAR" : "BLOOD COVENANT CODEX",
            x, panel.Y + (fancyFont != null ? 8 : 9), titleWidth, headerScale, Color.Lerp(Ivory, theme.Highlight, 0.45f));

        int ownedRanks = 0;
        int ownedCount = 0;
        foreach (int stacks in perks.ActiveStacks.Values)
        {
            if (stacks > 0)
            {
                ownedRanks += stacks;
                ownedCount++;
            }
        }

        Text(sb, font, $"BOUND: {ownedCount}  •  RANKS: {ownedRanks}",
            x, panel.Y + 36, titleWidth, 0.78f, Quiet);

        DrawControl(sb, panels.Close, "X", mouse, ControlTone.Danger, theme);
        if (!IsNpcMerchantMode)
        {
            DrawControl(sb, panels.Roll, "TEST ROLL", mouse, ControlTone.Gold, theme);
            DrawControl(sb, panels.Clear, "CLEAR ALL", mouse, ControlTone.Danger, theme, enabled: ownedRanks > 0);
        }

        DrawSeal(sb, panels.Seal, font, seal, equipped, sealedId, theme);

        for (int i = 0; i < Tabs.Length; i++)
        {
            var (filter, label) = Tabs[i];
            DrawTabButton(sb, panels.Tab(i, Tabs.Length), label, mouse, FilterPalette(filter), _rarityFilter == filter);
        }

        DrawControl(
            sb,
            panels.Owned,
            _onlyOwned ? "BOUND: ON" : "BOUND: OFF",
            mouse,
            _onlyOwned ? ControlTone.Danger : ControlTone.Neutral,
            theme,
            selected: _onlyOwned
        );

        DrawDiamondDivider(sb, panel.Center.X, panels.Owned.Bottom + 6f, panel.Width - 36f, 4f, theme.Primary, 0.80f);

        // Левая панель (PACT LEDGER)
        DrawPane(sb, panels.Ledger, "PACT LEDGER", $"{_codexEntries.Count} ENTRIES", theme);
        DrawScroll(sb, panels.LedgerTrack, mouse, _ledgerScroll, _codexEntries.Count, panels.LedgerCapacity, Grab.Ledger, theme);

        if (_codexEntries.Count == 0)
            Text(sb, font, "No Blood Covenants match the active filter.", panels.Ledger.X + 12, panels.Ledger.Y + 50, panels.Ledger.Width - 24, 0.88f, Quiet);

        int selectedVisibleIdx = -1;
        for (int i = 0; i < panels.LedgerCapacity && i + _ledgerScroll < _codexEntries.Count; i++)
        {
            CodexEntry rowEntry = _codexEntries[i + _ledgerScroll];
            if (rowEntry.Id == _inspectedId)
            {
                selectedVisibleIdx = i;
                continue;
            }
            DrawCodexEntry(sb, player, perks, rowEntry, panels.Row(i), mouse, sealedId, equipped, balance, theme, fancyFont);
        }

        if (selectedVisibleIdx >= 0)
        {
            CodexEntry selEntry = _codexEntries[selectedVisibleIdx + _ledgerScroll];
            DrawCodexEntry(sb, player, perks, selEntry, panels.Row(selectedVisibleIdx), mouse, sealedId, equipped, balance, theme, fancyFont);
        }

        // Правая панель — карточка пакта + интерактивная плашка цен алтаря
        DrawDetails(sb, panels, font, player, perks, seal, sealedId, equipped, balance, mouse, theme, fancyFont, transform, sampler, rasterizer);

        Text(sb, font, _rarityFilter == CodexRarityFilter.Heretic
            ? "[LMB] Inspect   [+] Awaken   [-] Sever Components"
            : "[LMB] Inspect   [+] Bind   [-] Unbind   [RMB] Toggle Seal",
            x, panel.Bottom - 41, panel.Width - 48, 0.78f, Ivory);

        string footer = IsNpcMerchantMode
            ? "Spend Helluvia to Bind or Unbind pacts. Palladium Sealing is free."
            : "[Shift] + / - : Max / Clear Ranks";
        Text(sb, font, $"{footer}   •   [Drag Title / Corner] Move & Resize",
            x, panel.Bottom - 22, panel.Width - 48, 0.72f, Quiet);

        DrawResizeGrip(sb, pixel, panels.Resize, theme.Primary, _grab == Grab.Resize || panels.Resize.Contains(mouse));
        DrawWindowCornerFlares(sb, panel, theme.Primary, theme.Highlight);
    }

    // =========================================================================
    // КОШЕЛЁК HELLUVIA СПРАВА СВЕРХУ + ЗОЛОТО-КРАСНЫЙ РАЗДЕЛИТЕЛЬ СО ЗВЕЗДОЙ
    // =========================================================================
    private static Rectangle DrawHeaderHelluviaWallet(SpriteBatch sb, DynamicSpriteFont font, Rectangle panel, Rectangle closeRect, int balance)
    {
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        string countText = balance.ToString();
        const string labelText = "HELLUVIA";

        const float countScale = 1.06f;
        const float labelScale = 0.72f;
        float countW = font.MeasureString(countText).X * countScale;
        float labelW = font.MeasureString(labelText).X * labelScale;

        int coinSlotW = 34;
        int contentW = coinSlotW + (int)MathF.Ceiling(countW) + 7 + (int)MathF.Ceiling(labelW);
        int walletW = Math.Max(164, contentW + 24);
        int walletH = 32;
        Rectangle walletRect = new(closeRect.X - 14 - walletW, panel.Y + 9, walletW, walletH);

        // Обсидианово-золотая плашка с тёмной тенью и контрастной окантовкой
        sb.Draw(pixel, new Rectangle(walletRect.X - 2, walletRect.Y - 1, walletRect.Width + 4, walletRect.Height + 3), Color.Black * 0.70f);
        sb.Draw(pixel, walletRect, Color.Lerp(ObsidianBlack, new Color(56, 24, 10), 0.36f) * 0.96f);
        DrawRectOutline(sb, pixel, walletRect, new Color(175, 114, 34) * 0.85f, 1);
        sb.Draw(pixel, new Rectangle(walletRect.X + 2, walletRect.Y + 1, walletRect.Width - 4, 1), Gold * 0.45f);

        // Анимированная монета с ореолом и звёздным бликом
        Vector2 coinCenter = new(walletRect.X + 21f, walletRect.Center.Y);
        DrawAnimatedHelluviaCoin(sb, coinCenter, 24f, withAuraAndGlint: true);

        // Цифра баланса крупно золотом + подпись HELLUVIA
        float textStartX = walletRect.X + 40f;
        Color numColor = balance > 0 ? Gold : Color.Lerp(Gold, Quiet, 0.45f);
        ChatManager.DrawColorCodedStringWithShadow(
            sb, font, countText,
            new Vector2(textStartX, walletRect.Y + 4f),
            numColor, 0f, Vector2.Zero, new Vector2(countScale)
        );
        ChatManager.DrawColorCodedStringWithShadow(
            sb, font, labelText,
            new Vector2(textStartX + countW + 7f, walletRect.Y + 10f),
            Color.Lerp(Ivory, Gold, 0.40f), 0f, Vector2.Zero, new Vector2(labelScale)
        );

        // Золото-красный разделитель со звездой прямо снизу кошелька
        DrawGoldCrimsonStarDivider(sb, walletRect.Center.X, walletRect.Bottom + 6f, walletRect.Width + 24f);

        return walletRect;
    }

    private static void DrawAnimatedHelluviaCoin(SpriteBatch sb, Vector2 center, float sizePx, bool withAuraAndGlint)
    {
        float time = Main.GlobalTimeWrappedHourly;
        Vector2 drawPos = center;

        if (withAuraAndGlint)
        {
            drawPos.Y += MathF.Sin(time * 3.4f) * (sizePx * 0.055f);
            float pulse = 0.76f + 0.24f * MathF.Sin(time * 4.2f);
            Texture2D bloom = EffectDrawing.SoftBloomCircle;
            sb.Draw(bloom, drawPos, null, EffectDrawing.Emission(new Color(215, 28, 56), 0.34f * pulse),
                0f, bloom.Size() * 0.5f, (sizePx * 1.65f) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(bloom, drawPos, null, EffectDrawing.Emission(Gold, 0.36f * pulse),
                0f, bloom.Size() * 0.5f, (sizePx * 1.15f) / bloom.Width, SpriteEffects.None, 0f);
        }

        // Берёт текущий кадр анимации монеты из HelluviaSigilItem.GetCurrentFrameRect(tex)
        DrawHelluviaCoinIcon(sb, drawPos, sizePx);

        if (withAuraAndGlint)
        {
            float glintWave = MathF.Max(0f, MathF.Sin(time * 2.8f));
            float glint = MathF.Pow(glintWave, 5f);
            if (glint > 0.06f)
            {
                Texture2D star = EffectDrawing.PointedStarRay;
                Vector2 glintPos = drawPos + new Vector2(sizePx * 0.28f, -sizePx * 0.26f);
                float span = (10f + 12f * glint);
                float thick = (2.6f + 2.4f * glint);
                sb.Draw(star, glintPos, null, EffectDrawing.Emission(Gold, 0.95f * glint),
                    0f, star.Size() * 0.5f, new Vector2(span / star.Width, thick / star.Height), SpriteEffects.None, 0f);
                sb.Draw(star, glintPos, null, EffectDrawing.Emission(Color.White, 0.95f * glint),
                    MathHelper.PiOver2, star.Size() * 0.5f, new Vector2(span / star.Width, thick / star.Height), SpriteEffects.None, 0f);
            }
        }
    }

    private static void DrawGoldCrimsonStarDivider(SpriteBatch sb, float centerX, float centerY, float width)
    {
        float time = Main.GlobalTimeWrappedHourly;
        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        Texture2D starRay = EffectDrawing.PointedStarRay;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Vector2 dOrigin = diamond.Size() * 0.5f;
        Vector2 center = new(centerX, centerY);

        Color crimson = new(224, 24, 52);
        Color warmGold = new(255, 206, 92);
        float shimmer = 0.85f + 0.15f * MathF.Sin(time * 4.4f);

        // Тёмная подложка -> багровая внешняя полоса -> золотое ядро
        sb.Draw(diamond, center, null, EffectDrawing.Surface(ObsidianBlack, 0.90f),
            0f, dOrigin, new Vector2((width * 1.02f) / diamond.Width, 6.5f / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, center, null, EffectDrawing.Emission(crimson, 0.95f * shimmer),
            0f, dOrigin, new Vector2(width / diamond.Width, 4.4f / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, center, null, EffectDrawing.Emission(warmGold, 0.95f * shimmer),
            0f, dOrigin, new Vector2((width * 0.72f) / diamond.Width, 2.0f / diamond.Height), SpriteEffects.None, 0f);

        // Золото-красная звезда в центре разделителя
        float starPulse = 0.88f + 0.12f * MathF.Sin(time * 5.2f);
        float starSpan = 22f * starPulse;
        float starThick = 6.2f * starPulse;

        sb.Draw(bloom, center, null, EffectDrawing.Emission(crimson, 0.55f * starPulse),
            0f, bloom.Size() * 0.5f, (18f * starPulse) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(starRay, center, null, EffectDrawing.Emission(warmGold, 1.0f),
            0f, starRay.Size() * 0.5f, new Vector2(starSpan / starRay.Width, starThick / starRay.Height), SpriteEffects.None, 0f);
        sb.Draw(starRay, center, null, EffectDrawing.Emission(warmGold, 1.0f),
            MathHelper.PiOver2, starRay.Size() * 0.5f, new Vector2((starSpan * 0.82f) / starRay.Width, starThick / starRay.Height), SpriteEffects.None, 0f);
    }

    private static CodexPalette RarityPalette(PerkRarity rarity) => rarity switch
    {
        PerkRarity.Diabolical => new(new(246, 28, 52), new(48, 6, 12), new(255, 168, 174)),
        PerkRarity.Profane => new(new(220, 44, 88), new(46, 10, 24), new(255, 184, 206)),
        PerkRarity.Ascendant => new(new(248, 210, 62), new(46, 36, 10), new(255, 244, 160)),
        PerkRarity.Cataclysmic => new(new(255, 96, 30), new(54, 20, 8), new(255, 198, 138)),
        PerkRarity.Angelic => new(new(76, 192, 255), new(10, 28, 50), new(196, 238, 255)),
        _ => AllPalette
    };

    private static CodexPalette FilterPalette(CodexRarityFilter filter) => filter switch
    {
        CodexRarityFilter.Profane => RarityPalette(PerkRarity.Profane),
        CodexRarityFilter.Ascendant => RarityPalette(PerkRarity.Ascendant),
        CodexRarityFilter.Cataclysmic => RarityPalette(PerkRarity.Cataclysmic),
        CodexRarityFilter.Angelic => RarityPalette(PerkRarity.Angelic),
        CodexRarityFilter.Diabolical => RarityPalette(PerkRarity.Diabolical),
        CodexRarityFilter.Heretic => HereticPalette,
        _ => AllPalette
    };

    private static void DrawSeal(SpriteBatch sb, Rectangle rect, DynamicSpriteFont font, PactSealPlayer seal, bool equipped, string id, CodexPalette theme)
    {
        bool hasTarget = id.Length != 0;
        bool active = hasTarget && seal.IsSealed(id);
        Color accent = equipped ? Palladium : theme.Line;
        Texture2D pixel = TextureAssets.MagicPixel.Value;

        Color bg = equipped
            ? Color.Lerp(new Color(14, 6, 11), new Color(56, 32, 16), 0.42f)
            : new Color(10, 4, 9);
        sb.Draw(pixel, rect, bg * 0.96f);
        DrawRectOutline(sb, pixel, rect, equipped ? Palladium * 0.72f : theme.Line, 1);

        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        sb.Draw(
            diamond,
            new Vector2(rect.Left + 2f, rect.Center.Y),
            null,
            EffectDrawing.Emission(accent, equipped ? 0.85f : 0.42f),
            MathHelper.PiOver2,
            diamond.Size() * 0.5f,
            new Vector2((rect.Height * 0.90f) / diamond.Width, 4.2f / diamond.Height),
            SpriteEffects.None,
            0f
        );

        int type = ModContent.ItemType<PalladiumSeal>();
        Main.instance.LoadItem(type);
        Texture2D icon = TextureAssets.Item[type].Value;
        Vector2 iconCenter = new(rect.X + 28, rect.Center.Y);

        if (active)
        {
            float pulse = 0.72f + 0.28f * MathF.Sin(Main.GlobalTimeWrappedHourly * 4.2f);
            Texture2D bloom = EffectDrawing.SoftBloomCircle;
            sb.Draw(bloom, iconCenter, null, EffectDrawing.Emission(Palladium, 0.34f * pulse),
                0f, bloom.Size() * 0.5f, 44f / bloom.Width, SpriteEffects.None, 0f);
        }

        sb.Draw(icon, iconCenter, null, equipped ? Color.White : Quiet * 0.75f,
            0f, icon.Size() * 0.5f, 36f / Math.Max(icon.Width, icon.Height), SpriteEffects.None, 0f);

        if (active)
        {
            float pulse = 0.70f + 0.30f * MathF.Sin(Main.GlobalTimeWrappedHourly * 5.0f);
            DrawCrossFlarePoint(sb, new Vector2(iconCenter.X + 12f, iconCenter.Y - 12f), 20f * pulse, 2.5f, Palladium, Color.White, 0.85f * pulse);
        }

        int x = rect.X + 52;
        int width = rect.Width - 66;
        string title = equipped ? "PALLADIUM SEAL  •  EQUIPPED" : "PALLADIUM SEAL  •  NOT EQUIPPED";
        Text(sb, font, title, x, rect.Y + 5, width, 0.86f, equipped ? Palladium : Quiet);

        string name = hasTarget && PerkRegistry.TryGet(id, out var target) && target is not null ? target.DisplayName : id;
        int percent = active ? (int)MathF.Round((1f - seal.RemainingDownside(id)) * 100f) : 0;
        string summary = active ? $"{name}  •  Negative effects reduced by {percent}%"
            : hasTarget ? $"{name}  •  Selection paused; negatives restored"
            : equipped ? "No pact selected. Right-click an eligible bound pact."
            : "Equip in a functional accessory slot to seal one bound pact.";
        Text(sb, font, summary, x, rect.Y + 23, width, 0.84f, Ivory);
        Text(sb, font, active ? "Benefits unchanged. RMB this pact to clear or another to switch."
            : "Negatives only: Profane 100% / Cataclysmic 60% / Diabolical 40%", x, rect.Y + 42, width, 0.74f, Quiet);
    }

    private static void DrawPane(SpriteBatch sb, Rectangle pane, string title, string info, CodexPalette theme)
    {
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        DynamicSpriteFont font = FontAssets.MouseText.Value;
        sb.Draw(pixel, pane, theme.Well);
        DrawRectOutline(sb, pixel, pane, theme.Line, 1);
        sb.Draw(pixel, new Rectangle(pane.X + 1, pane.Y + 1, pane.Width - 2, 30), theme.Plate);
        DrawDiamondDivider(sb, pane.Center.X, pane.Y + 30.5f, pane.Width - 10f, 2.8f, theme.Primary, 0.62f);
        Text(sb, font, title, pane.X + 11, pane.Y + 7, pane.Width - 24, 0.84f, theme.Highlight);
        if (info.Length != 0)
        {
            int w = (int)(font.MeasureString(info).X * 0.74f) + 1;
            Text(sb, font, info, pane.Right - w - 11, pane.Y + 8, w, 0.74f, Quiet);
        }
    }

    private void DrawCodexEntry(
        SpriteBatch sb,
        Player player,
        PerkPlayer perks,
        CodexEntry entry,
        Rectangle baseRow,
        Point mouse,
        string sealedId,
        bool equipped,
        int balance,
        CodexPalette theme,
        DynamicSpriteFont? fancyFont)
    {
        bool hover = _grab == Grab.None && baseRow.Contains(mouse);
        bool selected = entry.Id == _inspectedId;
        bool sealedTarget = entry.Perk is not null && entry.Id == sealedId;
        bool bound = IsBound(perks, entry);
        bool unlocked = entry.Perk is { } pCheck
            ? pCheck.IsUnlocked(player)
            : HeresyBinding(player, perks, entry.Heresy!).AllUnlocked;

        float selAnim = _rowSelectAnim.TryGetValue(entry.Id, out float sVal) ? sVal : (selected ? 1f : 0f);
        float hovAnim = _rowHoverAnim.TryGetValue(entry.Id, out float hVal) ? hVal : (hover ? 1f : 0f);
        float focus = Math.Max(selAnim, hovAnim * 0.55f);
        float dimMult = unlocked ? 1f : 0.62f;

        int expandX = (int)MathF.Round(4f * selAnim + 1.5f * hovAnim * (1f - selAnim));
        int expandY = (int)MathF.Round(3.5f * selAnim + 1f * hovAnim * (1f - selAnim));
        Rectangle row = new(baseRow.X - expandX, baseRow.Y - expandY, baseRow.Width + expandX * 2, baseRow.Height + expandY * 2);

        Texture2D pixel = TextureAssets.MagicPixel.Value;
        DynamicSpriteFont font = FontAssets.MouseText.Value;
        CodexPalette colors = entry.Palette;

        Color idleBg = bound
            ? colors.RowBound
            : Color.Lerp(new Color(14, 6, 13), colors.Dark, 0.24f) * 0.96f;
        Color selectedBg = ObsidianBlack * 0.99f;
        Color baseBg = Color.Lerp(idleBg, selectedBg, selAnim);

        if (!selected && hover)
            baseBg = Color.Lerp(baseBg, colors.Dark, 0.22f);
        if (sealedTarget && equipped)
            baseBg = Color.Lerp(baseBg, Palladium, 0.06f);

        Color border = sealedTarget
            ? (equipped ? Palladium : Quiet)
            : selected
                ? Color.Lerp(colors.Primary, colors.Highlight, 0.45f)
                : hover
                    ? Color.Lerp(colors.Primary, Color.White, 0.28f)
                    : (bound ? colors.Primary * 0.72f : Color.Lerp(new Color(44, 15, 24), colors.Primary, 0.22f));

        if (selAnim > 0.05f)
            sb.Draw(pixel, new Rectangle(row.X - 3, row.Y - 2, row.Width + 6, row.Height + 5), Color.Black * (0.65f * selAnim));

        sb.Draw(pixel, row, baseBg * dimMult);

        if (selAnim > 0.08f)
        {
            CustomTooltipRenderer.DrawRarityAmbientParticles(
                sb,
                row,
                colors.Primary,
                colors.Highlight,
                entry.AmbientStyle,
                entry.Id.GetHashCode(),
                intensity: selAnim * dimMult * 0.95f
            );
        }

        if (entry.Perk is { } rarityPerk)
            DrawRarityRowAccents(sb, row, rarityPerk.Rarity, colors.Primary, colors.Highlight, bound, hover || selected, dimMult);
        else
            DrawHereticRowAccents(sb, row, bound, hover || selected, dimMult);

        if (sealedTarget && equipped)
            DrawDiamondDivider(sb, row.Center.X, row.Top + 1.5f, row.Width * 0.72f, 2.8f, Palladium, 0.78f);

        DrawRectOutline(sb, pixel, row, border * dimMult, selected ? 2 : 1);

        Vector2 sigilCenter = new(row.X + 38f, row.Center.Y);
        DrawAlchemicalIconHalo(sb, sigilCenter, colors, focus, dimMult);

        int iconSize = (int)MathF.Round(MathHelper.Lerp(44f, 48f, focus));
        Rectangle sigilZone = new((int)(sigilCenter.X - 28f), (int)(sigilCenter.Y - 28f), 56, 56);
        Rectangle art = new((int)(sigilCenter.X - iconSize * 0.5f), (int)(sigilCenter.Y - iconSize * 0.5f), iconSize, iconSize);

        var (bind, unbind) = RowButtons(baseRow);
        bool canBind, canUnbind;

        int textX = row.X + 76;
        int textWidth = unbind.X - textX - 6;
        int statusY = row.Bottom - 26;

        if (entry.Perk is { } perk)
        {
            int stacks = perks.GetStacks(entry.Id);
            DrawPerkSigilIcon(sb, sigilZone, perk, stacks, bound, hovered: false, artBounds: art);
            if (hover && sigilZone.Contains(mouse))
                perk.PreviewVisual(player, Math.Max(1, stacks));

            int bindCost = GetBindCost(perk.Rarity);
            int unbindCost = GetUnbindCost(perk.Rarity);
            bool affordBind = !IsNpcMerchantMode || balance >= bindCost;
            bool affordUnbind = !IsNpcMerchantMode || balance >= unbindCost;
            canBind = unlocked && stacks < perk.MaxStacks && affordBind;
            canUnbind = bound && affordUnbind;

            string rarityTag = perk.Rarity.ToString().ToUpperInvariant();
            if (IsNpcMerchantMode && unlocked && !sealedTarget)
            {
                if (!bound)
                {
                    DrawMerchantRowStatus(sb, font, textX, statusY, textWidth,
                        prefix: $"{rarityTag}  •  ", prefixCol: colors.Primary * (0.86f * dimMult),
                        action1: ("BIND", bindCost, Color.Lerp(Gold, Ivory, 0.25f) * dimMult, (affordBind ? Gold : InsufficientRed) * dimMult),
                        action2: null);
                }
                else if (stacks >= perk.MaxStacks)
                {
                    DrawMerchantRowStatus(sb, font, textX, statusY, textWidth,
                        prefix: $"RANK {stacks}/{perk.MaxStacks}  •  ", prefixCol: colors.Highlight * dimMult,
                        action1: null,
                        action2: ("UNBIND", unbindCost, new Color(242, 162, 174) * dimMult, (affordUnbind ? Gold : InsufficientRed) * dimMult));
                }
                else
                {
                    DrawMerchantRowStatus(sb, font, textX, statusY, textWidth,
                        prefix: $"RANK {stacks}/{perk.MaxStacks}  •  ", prefixCol: colors.Highlight * dimMult,
                        action1: ("BIND", bindCost, Color.Lerp(Gold, Ivory, 0.25f) * dimMult, (affordBind ? Gold : InsufficientRed) * dimMult),
                        action2: ("UNBIND", unbindCost, new Color(242, 162, 174) * dimMult, (affordUnbind ? Gold : InsufficientRed) * dimMult));
                }
            }
            else
            {
                string status = sealedTarget
                    ? (equipped ? $"{rarityTag}  •  SEALED" : $"{rarityTag}  •  SEAL PAUSED")
                    : !unlocked
                        ? $"{rarityTag}  •  LOCKED (TRIAL)"
                        : bound
                            ? $"{rarityTag}  •  RANK {stacks}/{perk.MaxStacks}"
                            : $"{rarityTag}  •  UNBOUND";

                Color statusCol = (sealedTarget
                    ? (equipped ? Palladium : Quiet)
                    : !unlocked
                        ? new Color(145, 170, 192)
                        : (bound ? colors.Highlight : colors.Primary * 0.84f)) * dimMult;

                Text(sb, font, status, textX, statusY, textWidth, 0.74f, statusCol);
            }
        }
        else
        {
            var heresy = entry.Heresy!;
            var state = HeresyBinding(player, perks, heresy);
            DrawHereticSigilIcon(sb, art, heresy, bound, hovered: false);

            bool affordBind = !IsNpcMerchantMode || balance >= state.BindCost;
            bool affordUnbind = !IsNpcMerchantMode || balance >= state.UnbindCost;
            canBind = state.AllUnlocked && !bound && affordBind;
            canUnbind = state.OwnedParts > 0 && affordUnbind;

            if (IsNpcMerchantMode && state.AllUnlocked)
            {
                if (bound)
                {
                    DrawMerchantRowStatus(sb, font, textX, statusY, textWidth,
                        prefix: "AWAKENED  •  ", prefixCol: HereticHighlight * dimMult,
                        action1: null,
                        action2: ("SEVER", state.UnbindCost, new Color(242, 162, 174) * dimMult, (affordUnbind ? Gold : InsufficientRed) * dimMult));
                }
                else
                {
                    DrawMerchantRowStatus(sb, font, textX, statusY, textWidth,
                        prefix: $"HERETIC ({state.OwnedParts}/{heresy.RequiredPerkNames.Count})  •  ", prefixCol: HereticPrimary * (0.90f * dimMult),
                        action1: ("AWAKEN", state.BindCost, HereticHighlight * dimMult, (affordBind ? Gold : InsufficientRed) * dimMult),
                        action2: null);
                }
            }
            else
            {
                string status = !state.AllUnlocked
                    ? $"HERETIC  •  LOCKED ({state.OwnedParts}/{heresy.RequiredPerkNames.Count})"
                    : bound
                        ? $"HERETIC  •  AWAKENED ({state.OwnedParts}/{heresy.RequiredPerkNames.Count})"
                        : $"HERETIC  •  DORMANT ({state.OwnedParts}/{heresy.RequiredPerkNames.Count})";

                Color statusCol = (!state.AllUnlocked
                    ? new Color(145, 170, 192)
                    : (bound ? HereticHighlight : HereticPrimary * 0.84f)) * dimMult;

                Text(sb, font, status, textX, statusY, textWidth, 0.74f, statusCol);
            }
        }

        TooltipProfile rowTitleCfg = GetCachedRowTitleProfile(entry, perks);

        if (selected)
        {
            TooltipProfile compactCfg = rowTitleCfg with
            {
                EmberCount = Math.Min(rowTitleCfg.EmberCount, 6),
                ShowTitleLightning = false
            };
            CustomTooltipRenderer.DrawCardTitle(entry.Title, textX, row.Y + 10, textWidth, compactCfg, scale: 0.86f, fallbackFont: fancyFont);
        }
        else
        {
            DynamicSpriteFont rowFont = rowTitleCfg.CustomTitleFont ?? fancyFont ?? font;
            float rowScale = (rowTitleCfg.CustomTitleFont ?? fancyFont) != null ? 0.80f : 0.92f;
            Color mutedTitle = (bound ? Color.Lerp(colors.Primary, colors.Highlight, 0.55f) : Color.Lerp(colors.Primary, Ivory, 0.56f)) * dimMult;
            Text(sb, rowFont, entry.Title, textX, row.Y + 12, textWidth, rowScale, mutedTitle, ellipsis: true);
        }

        DrawControl(sb, unbind, "-", mouse, ControlTone.Danger, theme, enabled: canUnbind);
        DrawControl(sb, bind, "+", mouse, entry.Heresy is not null ? ControlTone.Heretic : ControlTone.Gold, theme, enabled: canBind);

        if (selAnim > 0.08f)
        {
            Color flarePrimary = sealedTarget && equipped ? Palladium : colors.Primary;
            Color flareHighlight = sealedTarget && equipped ? Color.White : colors.Highlight;
            DrawSelectedRowCrossFlares(sb, row, flarePrimary, flareHighlight, selAnim);
        }
    }

    private static void DrawMerchantRowStatus(
        SpriteBatch sb,
        DynamicSpriteFont font,
        int x,
        int y,
        int maxWidth,
        string prefix,
        Color prefixCol,
        (string Label, int Cost, Color LabelCol, Color CostCol)? action1,
        (string Label, int Cost, Color LabelCol, Color CostCol)? action2)
    {
        if (maxWidth <= 0)
            return;

        const float baseScale = 0.73f;
        const float baseCoin = 14f;
        const string sep = "  •  ";

        float MeasureAction((string Label, int Cost, Color, Color) a, float scale, float coin)
            => font.MeasureString(a.Label).X * scale + 3f + coin + 2f + font.MeasureString(a.Cost.ToString()).X * scale;

        float totalW = font.MeasureString(prefix).X * baseScale;
        if (action1 is { } a1)
            totalW += MeasureAction(a1, baseScale, baseCoin);
        if (action1.HasValue && action2.HasValue)
            totalW += font.MeasureString(sep).X * baseScale;
        if (action2 is { } a2)
            totalW += MeasureAction(a2, baseScale, baseCoin);

        float fit = totalW > maxWidth ? maxWidth / Math.Max(1f, totalW) : 1f;
        float scale = baseScale * fit;
        float coinSize = Math.Max(10f, baseCoin * fit);
        float curX = x;
        float coinCenterY = y + font.LineSpacing * scale * 0.44f;

        void DrawPart(string txt, Color col)
        {
            ChatManager.DrawColorCodedStringWithShadow(sb, font, txt, new Vector2(curX, y), col, 0f, Vector2.Zero, new Vector2(scale));
            curX += font.MeasureString(txt).X * scale;
        }

        void DrawAct((string Label, int Cost, Color LabelCol, Color CostCol) act)
        {
            DrawPart(act.Label, act.LabelCol);
            curX += 3f * fit;
            DrawAnimatedHelluviaCoin(sb, new Vector2(curX + coinSize * 0.5f, coinCenterY), coinSize, withAuraAndGlint: false);
            curX += coinSize + 2f * fit;
            DrawPart(act.Cost.ToString(), act.CostCol);
        }

        DrawPart(prefix, prefixCol);
        if (action1 is { } act1)
            DrawAct(act1);
        if (action1.HasValue && action2.HasValue)
            DrawPart(sep, Quiet * 0.8f);
        if (action2 is { } act2)
            DrawAct(act2);
    }

    private void DrawDetails(
        SpriteBatch sb,
        CodexPanels panels,
        DynamicSpriteFont font,
        Player player,
        PerkPlayer perks,
        PactSealPlayer seal,
        string sealedId,
        bool equipped,
        int balance,
        Point mouse,
        CodexPalette theme,
        DynamicSpriteFont? fancyFont,
        Matrix transform,
        SamplerState sampler,
        RasterizerState rasterizer)
    {
        Rectangle details = panels.Details;
        int x = details.X + 16;
        int width = panels.DetailTrack.Left - x - 8;
        if (_inspectedId is null)
        {
            DrawPane(sb, details, "PACT RECORD", "", theme);
            Text(sb, font, "Choose a pact to read its record.", x, details.Y + 48, width, 0.88f, Quiet);
            return;
        }

        CodexEntry entry = _codexEntries.Find(e => e.Id == _inspectedId);
        CodexPalette colors = entry.Palette;
        TooltipProfile profile = _inspectedProfile ?? GetCachedRowTitleProfile(entry, perks);

        // 1. Чисто чёрная обсидиановая карточка с цветной пентаграммой и живыми эффектами редкости
        CustomTooltipRenderer.DrawPentagramCardPanel(
            sb,
            details,
            colors.CardColors,
            profile.WatermarkSpinSpeed,
            transform,
            sampler,
            rasterizer,
            embedded: true,
            background: ObsidianBlack,
            ambientStyle: entry.AmbientStyle,
            ambientSeed: entry.Id.GetHashCode()
        );

        bool target = entry.Perk is not null && entry.Id == sealedId;
        Color recordHighlight = target && equipped ? Palladium : colors.Highlight;

        // 2. Крупная иконка с вращающимся полым алхимическим кругом + понтовый заголовок
        Vector2 headerIconCenter = new(details.X + 42f, details.Y + 40f);
        DrawAlchemicalIconHalo(sb, headerIconCenter, colors, focus: 1f, alpha: 1f, expandedDiam: 66f);

        Rectangle headerZone = new((int)(headerIconCenter.X - 28f), (int)(headerIconCenter.Y - 28f), 56, 56);
        Rectangle headerArt = new((int)(headerIconCenter.X - 24f), (int)(headerIconCenter.Y - 24f), 48, 48);

        if (entry.Perk is { } detailPerk)
        {
            int stacks = perks.GetStacks(entry.Id);
            DrawPerkSigilIcon(sb, headerZone, detailPerk, stacks, stacks > 0, hovered: false, artBounds: headerArt);
        }
        else if (entry.Heresy is { } detailHeresy)
        {
            DrawHereticSigilIcon(sb, headerArt, detailHeresy, perks.HasHereticCovenant(detailHeresy.Name), hovered: false);
        }

        int titleX = details.X + 82;
        int titleMaxW = Math.Max(60, details.Right - 14 - titleX);
        CustomTooltipRenderer.DrawCardTitle(entry.Title, titleX, details.Y + 13, titleMaxW, profile, scale: 1.0f, fallbackFont: fancyFont);

        string subtitle = (entry.Perk?.Rarity.ToString() ?? "Heretic Covenant").ToUpperInvariant();
        if (target)
            subtitle += equipped ? "  •  SEALED BY PALLADIUM" : "  •  PALLADIUM SEAL PAUSED";
        else if (entry.Perk is not null && equipped && seal.CanSeal(entry.Id))
            subtitle += "  •  RMB TO SEAL";

        Text(sb, font, subtitle, titleX, details.Y + 47, titleMaxW, 0.76f, recordHighlight);

        // 3. Нативный разделитель карточек с центральным кристаллом PointedStarRay
        CustomTooltipRenderer.DrawCardDivider(details.X + 14, details.Y + 67, details.Width - 28f, profile, hasCenterDiamond: true);

        // 4. В режиме алтаря — чёткая интерактивная панель покупки / отвязки с анимированными монетами
        if (IsNpcMerchantMode)
        {
            DrawDetailAltarTributeBar(sb, font, player, perks, entry, panels, balance, mouse);
            DrawDiamondDivider(sb, details.Center.X, panels.DetailBindButton.Bottom + 5f, details.Width - 36f, 2.4f, colors.Primary, 0.45f);
        }

        DrawScroll(sb, panels.DetailTrack, mouse, _detailScroll, _detailLines.Count, panels.DetailCapacity, Grab.Details, colors);

        // 5. Текст Boon / Toll с нативным декором | + HEADER и цитат из CustomTooltipRenderer
        for (int i = 0; i < panels.DetailCapacity && _detailScroll + i < _detailLines.Count; i++)
        {
            DetailLine dl = _detailLines[_detailScroll + i];
            if (dl.Text.Length == 0)
                continue;

            int lineY = panels.DetailTrack.Y + i * TextStep;
            if (dl.IsHeaderStart)
            {
                CustomTooltipRenderer.DrawCardAbilityHeader(x, lineY, width, profile);
                Text(sb, font, dl.Text, x + 22, lineY, Math.Max(20, width - 22), BodyScale, dl.Color);
            }
            else if (dl.Kind == TooltipEntryKind.Quote)
            {
                CustomTooltipRenderer.DrawCardQuoteDecor(x, lineY, profile);
                Text(sb, font, dl.Text, x + 2, lineY, width - 2, BodyScale, dl.Color);
            }
            else
            {
                int textX = dl.Kind == TooltipEntryKind.Bullet ? x + 6 : x;
                Text(sb, font, dl.Text, textX, lineY, width - (textX - x), BodyScale, dl.Color);
            }
        }
    }

    private void DrawDetailAltarTributeBar(
        SpriteBatch sb,
        DynamicSpriteFont font,
        Player player,
        PerkPlayer perks,
        CodexEntry entry,
        CodexPanels panels,
        int balance,
        Point mouse)
    {
        string bindLabel;
        int? bindCost = null;
        bool bindEnabled;
        bool bindAffordable = true;

        string unbindLabel;
        int? unbindCost = null;
        bool unbindEnabled;
        bool unbindAffordable = true;

        ControlTone bindTone = entry.Heresy is not null ? ControlTone.Heretic : ControlTone.Gold;

        if (entry.Perk is { } perk)
        {
            int stacks = perks.GetStacks(perk.Name);
            bool unlocked = perk.IsUnlocked(player);
            int bCost = GetBindCost(perk.Rarity);
            int uCost = GetUnbindCost(perk.Rarity);

            if (!unlocked)
            {
                bindLabel = "TRIAL LOCKED";
                bindEnabled = false;
            }
            else if (stacks >= perk.MaxStacks)
            {
                bindLabel = $"MAX RANK ({stacks}/{perk.MaxStacks})";
                bindEnabled = false;
            }
            else
            {
                bindLabel = stacks > 0 ? "[+] UPGRADE" : "[+] BIND";
                bindCost = bCost;
                bindAffordable = balance >= bCost;
                bindEnabled = bindAffordable;
            }

            if (stacks <= 0)
            {
                unbindLabel = "NOT BOUND";
                unbindEnabled = false;
            }
            else
            {
                unbindLabel = "[-] UNBIND";
                unbindCost = uCost;
                unbindAffordable = balance >= uCost;
                unbindEnabled = unbindAffordable;
            }
        }
        else
        {
            var heresy = entry.Heresy!;
            bool awakened = perks.HasHereticCovenant(heresy.Name);
            var state = HeresyBinding(player, perks, heresy);

            if (!state.AllUnlocked)
            {
                bindLabel = "TRIAL LOCKED";
                bindEnabled = false;
            }
            else if (awakened)
            {
                bindLabel = "AWAKENED";
                bindEnabled = false;
            }
            else
            {
                bindLabel = "[+] AWAKEN";
                bindCost = state.BindCost;
                bindAffordable = balance >= state.BindCost;
                bindEnabled = bindAffordable;
            }

            if (state.OwnedParts <= 0)
            {
                unbindLabel = "DORMANT";
                unbindEnabled = false;
            }
            else
            {
                unbindLabel = "[-] SEVER";
                unbindCost = state.UnbindCost;
                unbindAffordable = balance >= state.UnbindCost;
                unbindEnabled = unbindAffordable;
            }
        }

        DrawAltarTributeButton(sb, font, panels.DetailBindButton, bindLabel, bindCost, bindTone, bindEnabled, bindAffordable, mouse);
        DrawAltarTributeButton(sb, font, panels.DetailUnbindButton, unbindLabel, unbindCost, ControlTone.Danger, unbindEnabled, unbindAffordable, mouse);
    }

    private void DrawAltarTributeButton(
        SpriteBatch sb,
        DynamicSpriteFont font,
        Rectangle rect,
        string label,
        int? cost,
        ControlTone tone,
        bool enabled,
        bool affordable,
        Point mouse)
    {
        bool hover = enabled && _grab == Grab.None && rect.Contains(mouse);
        Texture2D pixel = TextureAssets.MagicPixel.Value;

        // Если цена есть, но не хватает монет — кнопка остаётся читаемой (0.72), а не «мертвой»
        float alpha = enabled ? 1f : (cost.HasValue ? 0.72f : 0.42f);

        (Color idleBg, Color hoverBg, Color idleBorder, Color hoverBorder, Color labelCol) = tone switch
        {
            ControlTone.Danger => (
                new Color(34, 7, 15),
                new Color(116, 18, 36),
                new Color(148, 28, 48),
                new Color(255, 130, 148),
                new Color(248, 178, 188)
            ),
            ControlTone.Heretic => (
                new Color(38, 15, 8),
                new Color(128, 54, 16),
                HereticPrimary * 0.85f,
                HereticHighlight,
                HereticHighlight
            ),
            _ => (
                new Color(38, 24, 8),
                new Color(114, 76, 18),
                new Color(184, 132, 40),
                new Color(255, 226, 122),
                new Color(255, 224, 136)
            )
        };

        sb.Draw(pixel, rect, (hover ? hoverBg : idleBg) * (0.96f * alpha));
        DrawRectOutline(sb, pixel, rect, (hover ? hoverBorder : idleBorder) * alpha, hover ? 2 : 1);

        if (cost is not { } amount)
        {
            Text(sb, font, label, rect.X + 6, rect.Y + 7, rect.Width - 12, 0.78f, labelCol * alpha, center: true);
            return;
        }

        string costStr = amount.ToString();
        const float baseScale = 0.80f;
        const float baseCoin = 17f;
        float availW = rect.Width - 16f;

        float labelW = font.MeasureString(label).X * baseScale;
        float costW = font.MeasureString(costStr).X * baseScale;
        float totalW = labelW + 10f + baseCoin + 4f + costW;
        float fit = totalW > availW ? availW / Math.Max(1f, totalW) : 1f;

        float scale = baseScale * fit;
        float coinSize = Math.Max(12f, baseCoin * fit);
        float drawTotalW = (labelW + 10f + costW) * fit + coinSize + 4f * fit;

        float curX = rect.X + (rect.Width - drawTotalW) * 0.5f;
        float textY = rect.Y + (rect.Height - font.LineSpacing * scale) * 0.5f + 1f;

        ChatManager.DrawColorCodedStringWithShadow(
            sb, font, label,
            new Vector2(curX, textY),
            (hover ? Color.White : labelCol) * alpha,
            0f, Vector2.Zero, new Vector2(scale)
        );
        curX += font.MeasureString(label).X * scale + 10f * fit;

        DrawAnimatedHelluviaCoin(sb, new Vector2(curX + coinSize * 0.5f, rect.Center.Y), coinSize, withAuraAndGlint: false);
        curX += coinSize + 4f * fit;

        Color priceColor = affordable ? (hover ? Color.White : Gold) : InsufficientRed;
        ChatManager.DrawColorCodedStringWithShadow(
            sb, font, costStr,
            new Vector2(curX, textY),
            priceColor * (affordable ? 1f : 0.95f),
            0f, Vector2.Zero, new Vector2(scale)
        );
    }

    // =========================================================================
    // ПОЛЫЙ АЛХИМИЧЕСКИЙ КРУГ С ГЛИФАМИ, CROSSFLARE И КЛИНКОВЫЕ РАЗДЕЛИТЕЛИ
    // =========================================================================
    private static void DrawAlchemicalIconHalo(
        SpriteBatch sb,
        Vector2 center,
        CodexPalette colors,
        float focus,
        float alpha,
        float expandedDiam = 68f)
    {
        float time = Main.GlobalTimeWrappedHourly;
        Texture2D runeRing = EffectDrawing.SeraphicRuneRing;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Vector2 ringOrigin = runeRing.Size() * 0.5f;

        float ringDiam = MathHelper.Lerp(46f, expandedDiam, focus);
        float ringScale = ringDiam / runeRing.Width;
        float spin = time * MathHelper.Lerp(0.22f, 1.10f, focus);

        sb.Draw(
            bloom,
            center,
            null,
            EffectDrawing.Emission(colors.Primary, MathHelper.Lerp(0.14f, 0.34f, focus) * alpha),
            0f,
            bloom.Size() * 0.5f,
            (ringDiam * 1.12f) / bloom.Width,
            SpriteEffects.None,
            0f
        );

        sb.Draw(
            runeRing,
            center,
            null,
            EffectDrawing.Emission(Color.Lerp(colors.Primary, colors.Highlight, 0.28f * focus), MathHelper.Lerp(0.32f, 0.92f, focus) * alpha),
            spin,
            ringOrigin,
            ringScale,
            SpriteEffects.None,
            0f
        );

        if (focus > 0.08f)
        {
            sb.Draw(
                runeRing,
                center,
                null,
                EffectDrawing.Emission(colors.Highlight, 0.38f * focus * alpha),
                -spin * 0.72f,
                ringOrigin,
                ringScale * 0.85f,
                SpriteEffects.None,
                0f
            );
        }
    }

    private static void DrawCrossFlarePoint(SpriteBatch sb, Vector2 pos, float length, float thickness, Color primary, Color highlight, float strength)
    {
        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Vector2 dOrigin = diamond.Size() * 0.5f;
        Color coreWhite = Color.Lerp(highlight, Color.White, 0.78f);

        sb.Draw(bloom, pos, null, EffectDrawing.Emission(primary, 0.40f * strength),
            0f, bloom.Size() * 0.5f, (length * 0.85f) / bloom.Width, SpriteEffects.None, 0f);
        DrawSharpCrossRay(sb, diamond, dOrigin, pos, 0f, length, thickness, ObsidianBlack, primary, coreWhite, strength);
        DrawSharpCrossRay(sb, diamond, dOrigin, pos, MathHelper.PiOver2, length * 0.94f, thickness, ObsidianBlack, primary, coreWhite, strength);
    }

    private static void DrawSelectedRowCrossFlares(SpriteBatch sb, Rectangle rowRect, Color primary, Color highlight, float strength)
    {
        float time = Main.GlobalTimeWrappedHourly;
        Vector2[] corners =
        [
            new(rowRect.Left + 1f, rowRect.Top + 1f),
            new(rowRect.Right - 1f, rowRect.Top + 1f),
            new(rowRect.Left + 1f, rowRect.Bottom - 1f),
            new(rowRect.Right - 1f, rowRect.Bottom - 1f)
        ];

        for (int i = 0; i < corners.Length; i++)
        {
            float pulse = 0.78f + 0.22f * MathF.Sin(time * 4.2f + i * 1.57f);
            DrawCrossFlarePoint(sb, corners[i], 28f * pulse * strength, 3.0f, primary, highlight, 0.95f * pulse * strength);
        }
    }

    private static void DrawWindowCornerFlares(SpriteBatch sb, Rectangle panelRect, Color accentColor, Color highlightColor)
    {
        float time = Main.GlobalTimeWrappedHourly;
        Vector2[] corners =
        [
            new(panelRect.Left + 2f, panelRect.Top + 2f),
            new(panelRect.Right - 2f, panelRect.Top + 2f),
            new(panelRect.Left + 2f, panelRect.Bottom - 2f),
            new(panelRect.Right - 2f, panelRect.Bottom - 2f)
        ];

        for (int i = 0; i < corners.Length; i++)
        {
            float phase = 0.72f + 0.28f * MathF.Sin(time * 3.2f + i * 1.57f);
            DrawCrossFlarePoint(sb, corners[i], 34f * phase, 3.4f, accentColor, highlightColor, 0.90f * phase);
        }
    }

    private void DrawScroll(SpriteBatch sb, Rectangle track, Point mouse, int offset, int total, int capacity, Grab grab, CodexPalette theme)
    {
        if (total <= capacity)
            return;

        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Rectangle hitTrack = new(track.X - 4, track.Y, track.Width + 8, track.Height);
        bool active = _grab == grab || hitTrack.Contains(mouse);

        sb.Draw(pixel, track, ObsidianBlack * 0.65f);
        DrawRectOutline(sb, pixel, track, theme.Line * (active ? 0.70f : 0.35f), 1);

        Color thumbCol = active
            ? Color.Lerp(theme.Primary, Color.White, 0.35f)
            : theme.Primary * 0.52f;
        sb.Draw(pixel, ScrollThumb(track, offset, total - capacity, total, capacity), thumbCol);
    }

    private void DrawTabButton(SpriteBatch sb, Rectangle rect, string label, Point mouse, CodexPalette tabPalette, bool active)
    {
        bool hover = _grab == Grab.None && rect.Contains(mouse);
        Texture2D pixel = TextureAssets.MagicPixel.Value;

        Color bg = active
            ? Color.Lerp(Color.Black, tabPalette.Primary, 0.34f)
            : (hover ? new Color(34, 12, 20) : new Color(16, 5, 11));
        Color border = active
            ? tabPalette.Primary
            : (hover ? tabPalette.Primary * 0.78f : new Color(72, 18, 30));

        sb.Draw(pixel, rect, bg * 0.96f);
        DrawRectOutline(sb, pixel, rect, border, active ? 2 : 1);

        if (active)
            DrawDiamondDivider(sb, rect.Center.X, rect.Bottom - 1.5f, rect.Width * 0.86f, 2.8f, tabPalette.Highlight, 0.82f);

        Color textCol = active
            ? Color.White
            : Color.Lerp(tabPalette.Primary, Color.White, hover ? 0.55f : 0.34f);

        Text(sb, FontAssets.MouseText.Value, label, rect.X + 4, rect.Y + 5, rect.Width - 8, 0.72f, textCol, center: true);
    }

    private void DrawControl(SpriteBatch sb, Rectangle rect, string label, Point mouse, ControlTone tone, CodexPalette theme, bool selected = false, bool enabled = true)
    {
        bool hover = enabled && _grab == Grab.None && rect.Contains(mouse);
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        float alpha = enabled ? 1f : 0.44f;

        (Color idleBg, Color hoverBg, Color idleBorder, Color hoverBorder, Color textCol) = tone switch
        {
            ControlTone.Danger => (
                selected ? new Color(85, 14, 28) : new Color(36, 7, 15),
                new Color(132, 18, 38),
                selected ? new Color(255, 125, 145) : new Color(138, 22, 42),
                new Color(255, 130, 148),
                selected ? new Color(255, 225, 230) : new Color(238, 165, 178)
            ),
            ControlTone.Gold => (
                new Color(40, 26, 8),
                new Color(118, 80, 18),
                new Color(176, 128, 38),
                new Color(255, 226, 122),
                new Color(255, 218, 118)
            ),
            ControlTone.Heretic => (
                new Color(38, 16, 9),
                new Color(132, 58, 18),
                HereticPrimary * 0.80f,
                HereticHighlight,
                HereticHighlight
            ),
            _ => (
                new Color(18, 6, 12),
                Color.Lerp(theme.Plate, theme.Primary, 0.24f),
                new Color(74, 18, 30),
                theme.Primary,
                new Color(185, 168, 174)
            )
        };

        sb.Draw(pixel, rect, (hover ? hoverBg : idleBg) * (0.96f * alpha));
        DrawRectOutline(sb, pixel, rect, (hover ? hoverBorder : idleBorder) * alpha, selected ? 2 : 1);

        Text(sb, FontAssets.MouseText.Value, label, rect.X + 3, rect.Y + 4, rect.Width - 6, 0.80f,
            (hover ? Color.White : textCol) * alpha, center: true);
    }

    private static void DrawDiamondDivider(SpriteBatch sb, float centerX, float centerY, float width, float height, Color color, float alpha)
    {
        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        sb.Draw(
            diamond,
            new Vector2(centerX, centerY),
            null,
            EffectDrawing.Emission(color, alpha),
            0f,
            diamond.Size() * 0.5f,
            new Vector2(width / diamond.Width, height / diamond.Height),
            SpriteEffects.None,
            0f
        );
    }

    private static void DrawRarityRowAccents(
        SpriteBatch sb,
        Rectangle cellRect,
        PerkRarity rarity,
        Color rarityCol,
        Color highlightCol,
        bool owned,
        bool emphasized,
        float dimMult)
    {
        if (!owned && !emphasized)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Vector2 dOrigin = diamond.Size() * 0.5f;
        float strength = (emphasized ? 0.88f : 0.48f) * dimMult;

        switch (rarity)
        {
            case PerkRarity.Diabolical:
            {
                float pulse = 0.65f + 0.35f * MathF.Sin(time * 6.5f + cellRect.Y * 0.05f);
                DrawDiamondDivider(sb, cellRect.Center.X, cellRect.Bottom - 2f, cellRect.Width * 0.82f, 3.8f, rarityCol, 0.72f * strength * pulse);
                break;
            }
            case PerkRarity.Angelic:
            {
                sb.Draw(
                    bloom,
                    new Vector2(cellRect.X + 38f, cellRect.Center.Y),
                    null,
                    EffectDrawing.Emission(rarityCol, 0.24f * strength),
                    0f,
                    bloom.Size() * 0.5f,
                    78f / bloom.Width,
                    SpriteEffects.None,
                    0f
                );
                DrawDiamondDivider(sb, cellRect.Center.X, cellRect.Top + 2f, cellRect.Width * 0.74f, 3.0f, highlightCol, 0.65f * strength);
                break;
            }
            case PerkRarity.Cataclysmic:
            {
                float flicker = 0.60f + 0.40f * MathF.Sin(time * 9.5f + cellRect.Y * 0.04f);
                sb.Draw(
                    diamond,
                    new Vector2(cellRect.Left + 2f, cellRect.Center.Y),
                    null,
                    EffectDrawing.Emission(rarityCol, 0.78f * strength * flicker),
                    MathHelper.PiOver2,
                    dOrigin,
                    new Vector2((cellRect.Height * 0.86f) / diamond.Width, 4.4f / diamond.Height),
                    SpriteEffects.None,
                    0f
                );
                break;
            }
            case PerkRarity.Ascendant:
            {
                float shimmer = 0.70f + 0.30f * MathF.Sin(time * 3.8f);
                DrawDiamondDivider(sb, cellRect.Center.X, cellRect.Top + 2f, cellRect.Width * 0.72f, 3.0f, highlightCol, 0.62f * strength * shimmer);
                break;
            }
            default:
            {
                sb.Draw(
                    diamond,
                    new Vector2(cellRect.Left + 2f, cellRect.Center.Y),
                    null,
                    EffectDrawing.Emission(rarityCol, 0.52f * strength),
                    MathHelper.PiOver2,
                    dOrigin,
                    new Vector2((cellRect.Height * 0.72f) / diamond.Width, 3.2f / diamond.Height),
                    SpriteEffects.None,
                    0f
                );
                break;
            }
        }
    }

    private static void DrawHereticRowAccents(SpriteBatch sb, Rectangle cellRect, bool awakened, bool emphasized, float dimMult)
    {
        if (!awakened && !emphasized)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        float pulse = 0.72f + 0.28f * MathF.Sin(time * 5.2f + cellRect.Y * 0.04f);
        float strength = (emphasized ? 0.88f : 0.56f) * dimMult;

        DrawDiamondDivider(sb, cellRect.Center.X, cellRect.Top + 2f, cellRect.Width * 0.80f, 3.4f, HereticHighlight, 0.65f * strength * pulse);
        DrawDiamondDivider(sb, cellRect.Center.X, cellRect.Bottom - 2f, cellRect.Width * 0.80f, 3.4f, HereticPrimary, 0.68f * strength * pulse);
    }

    private static void Text(SpriteBatch sb, DynamicSpriteFont font, string text, int x, int y, int width,
        float scale, Color color, bool center = false, bool ellipsis = false)
    {
        if (width <= 0 || text.Length == 0)
            return;
        float measured = font.MeasureString(text).X;
        if (ellipsis && measured * scale > width)
        {
            const string dots = "...";
            while (text.Length > 0 && font.MeasureString(text + dots).X * scale > width)
                text = text[..^1].TrimEnd();
            text += dots;
            measured = font.MeasureString(text).X;
        }
        scale = Math.Min(scale, width / Math.Max(1f, measured));
        var pos = new Vector2(x + (center ? (width - measured * scale) * 0.5f : 0), y);
        ChatManager.DrawColorCodedStringWithShadow(sb, font, text, pos, color, 0f, Vector2.Zero, new Vector2(scale));
    }
}

public sealed class CodexPointerPlayer : ModPlayer
{
    public override void SetControls() => ModContent.GetInstance<PerkSelectionUISystem>().BlockCodexWorldControls(Player);
}
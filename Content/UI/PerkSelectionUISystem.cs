#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Graphics;
using helluvia01.Content.Items.Currency;
using helluvia01.Content.Mechanics.Perks;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;
using Terraria.UI.Chat;

namespace helluvia01.Content.UI;

public sealed partial class PerkSelectionUISystem : ModSystem
{
    private enum CodexRarityFilter : byte
    {
        All = 0,
        Diabolical = 1,
        Angelic = 2,
        Cataclysmic = 3,
        Ascendant = 4,
        Profane = 5,
        Heretic = 6
    }

    private const int CardWidth = 316;
    private const int CardHeight = 435;
    private const int CardGap = 28;

    private const int HudIconSize = 36;
    private const int HudIconGap = 8;

    private const int CodexMinWidth = 650;
    private const int CodexMinHeight = 360;

    private static readonly Color HereticPrimary = new(242, 114, 42);
    private static readonly Color HereticDark = new(56, 12, 16);
    private static readonly Color HereticHighlight = new(255, 224, 148);

    private readonly float[] _hoverAnim = new float[6];
    private float _openAnim;

    private bool _codexOpen;
    private int _codexNpcIndex = -1; // >= 0: открыт через NPC (оплата валютой Helluvia), -1: свободный режим HUD
    private bool _onlyOwned;
    private bool _waitMouseReleaseBeforePick;
    private readonly List<PerkDefinition> _sortedBuffer = new(32);
    private readonly List<HereticCovenantDefinition> _hereticBuffer = new(16);

    public override void OnWorldUnload()
    {
        Array.Clear(_hoverAnim, 0, _hoverAnim.Length);
        _openAnim = 0f;
        CloseCodex();
        ResetCodexLayout();
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int mouseTextIndex = layers.FindIndex(layer => layer.Name.Equals("Vanilla: Mouse Text", StringComparison.Ordinal));
        if (mouseTextIndex == -1)
            return;

        layers.Insert(mouseTextIndex, new LegacyGameInterfaceLayer(
            "helluvia01: Covenant HUD & Codex",
            delegate
            {
                DrawAllPerkInterfaces(Main.spriteBatch);
                return true;
            },
            InterfaceScaleType.UI
        ));
    }

    private void DrawAllPerkInterfaces(SpriteBatch sb)
    {
        if (Main.dedServ || Main.gameMenu)
            return;

        Player player = Main.LocalPlayer;
        if (player == null || !player.active)
            return;

        PerkPlayer perkPlayer = player.GetModPlayer<PerkPlayer>();

        if (!perkPlayer.HasPendingSelection)
        {
            DrawBottomLeftHud(sb, player, perkPlayer);
            if (_codexOpen)
                DrawCodexWindow(sb, player, perkPlayer);
        }

        if (perkPlayer.HasPendingSelection)
        {
            CloseCodex(playSound: false);
            DrawPerkSelection(sb, player, perkPlayer);
        }
        else
        {
            _openAnim = 0f;
            _waitMouseReleaseBeforePick = true;
            Array.Clear(_hoverAnim, 0, _hoverAnim.Length);
        }
    }

    // =========================================================================
    // ЭКОНОМИКА ВАЛЮТЫ HELLUVIA ДЛЯ РЕЖИМА ТОРГОВЦА NPC
    // =========================================================================
    private static int GetBindCost(PerkRarity rarity) => rarity switch
    {
        PerkRarity.Profane => 2,
        PerkRarity.Ascendant => 4,
        PerkRarity.Cataclysmic => 6,
        PerkRarity.Angelic => 8,
        PerkRarity.Diabolical => 10,
        _ => 2
    };

    private static int GetUnbindCost(PerkRarity rarity) => Math.Max(1, GetBindCost(rarity) / 2);

    private static int CountPlayerHelluvia(Player player)
    {
        int itemType = ModContent.ItemType<HelluviaSigilItem>();
        int total = CountInArray(player.inventory, itemType, 58);
        total += CountInArray(player.bank.item, itemType, player.bank.item.Length);
        total += CountInArray(player.bank2.item, itemType, player.bank2.item.Length);
        total += CountInArray(player.bank3.item, itemType, player.bank3.item.Length);
        total += CountInArray(player.bank4.item, itemType, player.bank4.item.Length);
        return total;
    }

    private static int CountInArray(Item[] items, int itemType, int limit)
    {
        int count = 0;
        int len = Math.Min(items.Length, limit);
        for (int i = 0; i < len; i++)
        {
            Item it = items[i];
            if (!it.IsAir && it.type == itemType && it.stack > 0)
                count += it.stack;
        }
        return count;
    }

    private static bool TryConsumeHelluvia(Player player, int amount)
    {
        if (amount <= 0)
            return true;

        if (CountPlayerHelluvia(player) < amount)
            return false;

        int remaining = amount;
        int itemType = ModContent.ItemType<HelluviaSigilItem>();

        remaining -= ConsumeFromArray(player.inventory, itemType, 58, remaining);
        if (remaining > 0) remaining -= ConsumeFromArray(player.bank.item, itemType, player.bank.item.Length, remaining);
        if (remaining > 0) remaining -= ConsumeFromArray(player.bank2.item, itemType, player.bank2.item.Length, remaining);
        if (remaining > 0) remaining -= ConsumeFromArray(player.bank3.item, itemType, player.bank3.item.Length, remaining);
        if (remaining > 0) remaining -= ConsumeFromArray(player.bank4.item, itemType, player.bank4.item.Length, remaining);

        return remaining <= 0;
    }

    private static int ConsumeFromArray(Item[] items, int itemType, int limit, int needed)
    {
        int consumed = 0;
        int len = Math.Min(items.Length, limit);
        for (int i = 0; i < len && consumed < needed; i++)
        {
            Item it = items[i];
            if (it.IsAir || it.type != itemType || it.stack <= 0)
                continue;

            int take = Math.Min(it.stack, needed - consumed);
            it.stack -= take;
            consumed += take;
            if (it.stack <= 0)
                it.TurnToAir();
        }
        return consumed;
    }

    // =========================================================================
    // 1. ЛЕВЫЙ НИЖНИЙ HUD АКТИВНЫХ ПЕРКОВ И HERETIC COVENANTS
    // =========================================================================
    private void DrawBottomLeftHud(SpriteBatch sb, Player player, PerkPlayer perkPlayer)
    {
        Point mouse = Main.MouseScreen.ToPoint();
        int rowY = GetHudToggleRect().Y;
        int cursorX = 22;

        _sortedBuffer.Clear();
        foreach (var pair in perkPlayer.ActiveStacks)
        {
            if (pair.Value > 0 && PerkRegistry.TryGet(pair.Key, out var perk) && perk != null)
                _sortedBuffer.Add(perk);
        }

        _sortedBuffer.Sort((a, b) =>
        {
            int byRarity = b.Rarity.CompareTo(a.Rarity);
            return byRarity != 0 ? byRarity : string.Compare(a.DisplayName, b.DisplayName, StringComparison.Ordinal);
        });

        _hereticBuffer.Clear();
        IReadOnlyList<HereticCovenantDefinition> allHeretic = HereticCovenantRegistry.All;
        for (int i = 0; i < allHeretic.Count; i++)
        {
            if (perkPlayer.HasHereticCovenant(allHeretic[i].Name))
                _hereticBuffer.Add(allHeretic[i]);
        }

        Rectangle toggleRect = GetHudToggleRect();
        bool toggleHover = toggleRect.Contains(mouse) && (!_codexOpen || !_codexBounds.Contains(CodexMouse()));
        if (toggleHover)
            player.mouseInterface = true;

        DrawCodexToggleButton(sb, toggleRect, _sortedBuffer.Count, toggleHover, _codexOpen);

        cursorX += HudIconSize + HudIconGap + 4;

        PerkDefinition? hoveredHudPerk = null;
        HereticCovenantDefinition? hoveredHudCovenant = null;
        Rectangle hoveredHudRect = Rectangle.Empty;

        for (int i = 0; i < _sortedBuffer.Count; i++)
        {
            PerkDefinition perk = _sortedBuffer[i];
            int stacks = perkPlayer.GetStacks(perk.Name);
            Rectangle iconRect = new(cursorX, rowY, HudIconSize, HudIconSize);

            bool hovered = iconRect.Contains(mouse);
            if (hovered)
            {
                player.mouseInterface = true;
                hoveredHudPerk = perk;
                hoveredHudCovenant = null;
                hoveredHudRect = iconRect;
            }

            DrawPerkSigilIcon(sb, iconRect, perk, stacks, owned: true, hovered: hovered);
            cursorX += HudIconSize + HudIconGap;
        }

        if (_hereticBuffer.Count > 0)
        {
            if (_sortedBuffer.Count > 0)
            {
                Texture2D pixel = TextureAssets.MagicPixel.Value;
                sb.Draw(pixel, new Rectangle(cursorX, rowY + 4, 2, HudIconSize - 8), HereticPrimary * 0.7f);
                cursorX += 8;
            }

            for (int i = 0; i < _hereticBuffer.Count; i++)
            {
                HereticCovenantDefinition cov = _hereticBuffer[i];
                Rectangle iconRect = new(cursorX, rowY, HudIconSize, HudIconSize);

                bool hovered = iconRect.Contains(mouse);
                if (hovered)
                {
                    player.mouseInterface = true;
                    hoveredHudCovenant = cov;
                    hoveredHudPerk = null;
                    hoveredHudRect = iconRect;
                }

                DrawHereticSigilIcon(sb, iconRect, cov, awakened: true, hovered: hovered);
                cursorX += HudIconSize + HudIconGap;
            }
        }

        if (!_codexOpen)
        {
            if (hoveredHudPerk != null)
            {
                int stacks = perkPlayer.GetStacks(hoveredHudPerk.Name);
                int previewStacks = Math.Max(0, stacks - 1);
                TooltipProfile profile = hoveredHudPerk.BuildTooltipProfile(previewStacks, CardWidth - 36f);

                int dynamicH = CustomTooltipRenderer.MeasureCardHeight(hoveredHudPerk.DisplayName, profile, CardWidth, CardHeight);
                int cardX = Math.Clamp(hoveredHudRect.X, 16, Math.Max(16, Main.screenWidth - CardWidth - 16));
                int cardY = Math.Max(16, hoveredHudRect.Y - dynamicH - 12);
                Rectangle cardRect = new(cardX, cardY, CardWidth, dynamicH);

                CustomTooltipRenderer.DrawCustomCard(cardRect, hoveredHudPerk.DisplayName, profile, hoverGlow: 0.75f);
            }
            else if (hoveredHudCovenant != null)
            {
                TooltipProfile profile = BuildHereticTooltipProfile(hoveredHudCovenant, perkPlayer, CardWidth - 36f);
                int dynamicH = CustomTooltipRenderer.MeasureCardHeight(hoveredHudCovenant.DisplayName, profile, CardWidth, CardHeight);
                int cardX = Math.Clamp(hoveredHudRect.X, 16, Math.Max(16, Main.screenWidth - CardWidth - 16));
                int cardY = Math.Max(16, hoveredHudRect.Y - dynamicH - 12);
                Rectangle cardRect = new(cardX, cardY, CardWidth, dynamicH);

                CustomTooltipRenderer.DrawCustomCard(cardRect, hoveredHudCovenant.DisplayName, profile, hoverGlow: 0.85f);
            }
        }
    }

    private static TooltipProfile BuildHereticTooltipProfile(HereticCovenantDefinition cov, PerkPlayer perkPlayer, float cardInnerWidth)
    {
        bool awakened = perkPlayer.HasHereticCovenant(cov.Name);
        IReadOnlyList<string> reqs = cov.RequiredPerkNames;
        var entries = new List<TooltipEntry>(reqs.Count + 6);

        int boundCount = 0;
        for (int i = 0; i < reqs.Count; i++)
        {
            if (perkPlayer.GetStacks(reqs[i]) > 0)
                boundCount++;
        }

        entries.Add(new TooltipEntry(
            TooltipEntryKind.Body,
            _ => awakened
                ? $"Status: AWAKENED ({boundCount}/{reqs.Count})"
                : $"Status: DORMANT ({boundCount}/{reqs.Count} Bound)",
            awakened ? HereticHighlight : new Color(185, 165, 170)
        ));

        entries.Add(new TooltipEntry(
            TooltipEntryKind.AbilityHeader,
            _ => "REQUIRED COVENANTS",
            new Color(235, 78, 92)
        ));

        for (int i = 0; i < reqs.Count; i++)
        {
            string reqName = reqs[i];
            bool isBound = perkPlayer.GetStacks(reqName) > 0;
            string reqTitle = PerkRegistry.TryGet(reqName, out var reqPerk) && reqPerk != null
                ? reqPerk.DisplayName
                : reqName;

            string line = isBound ? $"{reqTitle} [BOUND]" : $"{reqTitle} [MISSING]";
            Color lineCol = isBound ? new Color(255, 220, 125) : new Color(210, 125, 135);

            entries.Add(new TooltipEntry(
                TooltipEntryKind.Bullet,
                _ => line,
                lineCol
            ));
        }

        if (!string.IsNullOrWhiteSpace(cov.Summary))
        {
            string summary = cov.Summary;
            entries.Add(new TooltipEntry(
                TooltipEntryKind.AbilityHeader,
                _ => "HERETIC SYNERGY",
                HereticPrimary
            ));
            entries.Add(new TooltipEntry(
                TooltipEntryKind.Bullet,
                _ => summary,
                new Color(248, 236, 218)
            ));
        }

        return new TooltipProfile(
            PrimaryColor: HereticPrimary,
            DarkColor: HereticDark,
            HighlightColor: HereticHighlight,
            UseCustomCard: true,
            ShowDivider: true,
            DividerWidth: cardInnerWidth,
            ShowRuneWatermark: true,
            WatermarkSpinSpeed: 0.44f,
            ShowCornerFlares: true,
            AbilityCardHighlight: true,
            EmberCount: awakened ? 16 : 10,
            ShowTitleLightning: awakened,
            Entries: entries,
            HeaderIcon: cov.Icon
        );
    }

    // =========================================================================
    // 3. МОДАЛЬНОЕ ОКНО ВЫБОРА ИЗ 3 ПЕРКОВ
    // =========================================================================
    private void DrawPerkSelection(SpriteBatch sb, Player player, PerkPlayer perkPlayer)
    {
        IReadOnlyList<PerkDefinition> choices = perkPlayer.PendingChoices;
        int count = choices.Count;
        if (count == 0)
            return;

        _openAnim = MathHelper.Lerp(_openAnim, 1f, 0.16f);

        if (_waitMouseReleaseBeforePick && !Main.mouseLeft)
            _waitMouseReleaseBeforePick = false;

        bool canConfirmChoice = !_waitMouseReleaseBeforePick && _openAnim >= 0.65f;

        Texture2D pixel = TextureAssets.MagicPixel.Value;
        sb.Draw(
            pixel,
            new Rectangle(0, 0, Main.screenWidth, Main.screenHeight),
            Color.Black * (0.48f * _openAnim)
        );

        int totalWidth = count * CardWidth + (count - 1) * CardGap;
        int startX = (Main.screenWidth - totalWidth) / 2;
        int baseY = (Main.screenHeight - CardHeight) / 2 + 24;

        TooltipProfile[] profiles = new TooltipProfile[count];
        int[] dynamicHeights = new int[count];
        int[] cardTops = new int[count];
        int minCardTopY = baseY;

        for (int i = 0; i < count; i++)
        {
            PerkDefinition perk = choices[i];
            int currentStacks = perkPlayer.GetStacks(perk.Name);
            profiles[i] = perk.BuildTooltipProfile(currentStacks, CardWidth - 36f);
            dynamicHeights[i] = CustomTooltipRenderer.MeasureCardHeight(perk.DisplayName, profiles[i], CardWidth, CardHeight);

            int yAdjust = (dynamicHeights[i] - CardHeight) / 2;
            int topY = Math.Max(68, baseY - yAdjust);
            cardTops[i] = topY;

            if (topY < minCardTopY)
                minCardTopY = topY;
        }

        Point mouse = Main.MouseScreen.ToPoint();
        ScreenDistortionProfile previewDistortion = ScreenDistortionProfile.None;

        for (int i = 0; i < count; i++)
        {
            PerkDefinition perk = choices[i];
            int currentStacks = perkPlayer.GetStacks(perk.Name);
            int cardX = startX + i * (CardWidth + CardGap);
            int dynamicH = dynamicHeights[i];
            int topY = cardTops[i];

            Rectangle hitRect = new(cardX, topY, CardWidth, dynamicH);

            bool hovered = hitRect.Contains(mouse);
            if (hovered)
            {
                player.mouseInterface = true;
                perk.PreviewVisual(player, currentStacks + 1);
            }

            float targetHover = hovered ? 1f : 0f;
            if (i < _hoverAnim.Length)
                _hoverAnim[i] = MathHelper.Lerp(_hoverAnim[i], targetHover, 0.18f);

            float hoverVal = i < _hoverAnim.Length ? _hoverAnim[i] : 0f;

            int slideOffset = (int)((1f - _openAnim) * 28f - hoverVal * 10f);
            Rectangle drawRect = new(cardX, topY + slideOffset, CardWidth, dynamicH);

            CustomTooltipRenderer.DrawCustomCard(
                bounds: drawRect,
                title: perk.DisplayName,
                cfg: profiles[i],
                hoverGlow: hoverVal
            );

            if (hoverVal > 0.02f)
            {
                ScreenDistortionProfile targetDistortion = perk.GetDistortion(player, currentStacks + 1);
                ScreenDistortionProfile scaled = targetDistortion.Scale(hoverVal * 0.75f);
                previewDistortion = ScreenDistortionProfile.Max(in previewDistortion, in scaled);
            }

            if (canConfirmChoice && hovered && Main.mouseLeft && Main.mouseLeftRelease)
            {
                if (perkPlayer.ConfirmChoice(i))
                {
                    SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.25f, Volume = 0.85f }, player.Center);

                    (Color flashColor, float peakAlpha, int fadeOut) = GetRarityFlashStyle(perk.Rarity);
                    ScreenPostProcessSystem.RequestSoftScreenFlash(
                        color: flashColor,
                        peakAlpha: peakAlpha,
                        fadeInTicks: 3,
                        fadeOutTicks: fadeOut,
                        worldCenter: player.Center
                    );

                    Array.Clear(_hoverAnim, 0, _hoverAnim.Length);
                    _openAnim = 0f;
                    return;
                }
            }
        }

        float headerY = Math.Max(26f, minCardTopY - 38f);
        DrawSelectionHeader(sb, Main.screenWidth * 0.5f, headerY, _openAnim);

        if (!previewDistortion.IsEmpty)
        {
            previewDistortion.SubmitTo(player.MountedCenter);
        }
    }

    // =========================================================================
    // ВСПОМОГАТЕЛЬНАЯ ОТРИСОВКА СИГИЛОВ, ЭФФЕКТОВ РЕДКОСТЕЙ И УГЛОВЫХ CROSSFLARE
    // =========================================================================
    private static bool MatchesRarityFilter(PerkRarity rarity, CodexRarityFilter filter) => filter switch
    {
        CodexRarityFilter.Diabolical => rarity == PerkRarity.Diabolical,
        CodexRarityFilter.Angelic => rarity == PerkRarity.Angelic,
        CodexRarityFilter.Cataclysmic => rarity == PerkRarity.Cataclysmic,
        CodexRarityFilter.Ascendant => rarity == PerkRarity.Ascendant,
        CodexRarityFilter.Profane => rarity == PerkRarity.Profane,
        _ => true
    };

    private static (Color color, float peakAlpha, int fadeOutTicks) GetRarityFlashStyle(PerkRarity rarity) => rarity switch
    {
        PerkRarity.Ascendant => (new Color(255, 200, 68), 0.34f, 24),
        PerkRarity.Cataclysmic => (new Color(255, 72, 38), 0.42f, 28),
        PerkRarity.Angelic => (new Color(115, 226, 255), 0.36f, 26),
        PerkRarity.Diabolical => (new Color(238, 18, 64), 0.48f, 34),
        _ => (new Color(198, 42, 64), 0.28f, 20)
    };

    private static void DrawResizeGrip(SpriteBatch sb, Texture2D pixel, Rectangle gripRect, Color accentColor, bool highlighted)
    {
        Color lineCol = (highlighted ? Color.Lerp(accentColor, Color.White, 0.45f) : accentColor * 0.65f);
        for (int i = 0; i < 3; i++)
        {
            int offset = 4 + i * 4;
            for (int step = 0; step < offset; step++)
            {
                int px = gripRect.Right - 3 - step;
                int py = gripRect.Bottom - 3 - (offset - step);
                sb.Draw(pixel, new Rectangle(px, py, 2, 2), lineCol);
            }
        }
    }

    private static void DrawHereticSigilIcon(SpriteBatch sb, Rectangle rect, HereticCovenantDefinition cov, bool awakened, bool hovered)
    {
        DrawSigil(sb, rect, cov.Icon?.Value, cov.DisplayName, (HereticPrimary, HereticDark, HereticHighlight), awakened, hovered);
    }

    private static void DrawPerkSigilIcon(SpriteBatch sb, Rectangle rect, PerkDefinition perk, int stacks, bool owned, bool hovered, Rectangle? artBounds = null)
    {
        var colors = PerkDefinition.GetRarityColors(perk.Rarity);
        DrawSigil(sb, artBounds ?? rect, perk.Icon?.Value, perk.DisplayName, colors, owned, hovered);

        if (owned && (stacks > 1 || perk.MaxStacks > 1))
        {
            string rank = ToRoman(stacks);
            DynamicSpriteFont font = FontAssets.MouseText.Value;
            Vector2 size = font.MeasureString(rank) * 0.68f;
            ChatManager.DrawColorCodedStringWithShadow(
                sb, font, rank, new Vector2(rect.Right - size.X - 3f, rect.Bottom - size.Y + 2f),
                colors.highlight, 0f, Vector2.Zero, new Vector2(0.68f)
            );
        }
    }

    private static void DrawSigil(SpriteBatch sb, Rectangle rect, Texture2D? icon, string name,
        (Color primary, Color dark, Color highlight) colors, bool active, bool hovered)
    {
        if (hovered && rect.Contains(Main.MouseScreen.ToPoint()))
            EffectDrawing.DrawPerkIconPentagram(sb, rect, colors.primary, colors.dark, colors.highlight);

        Vector2 center = rect.Center.ToVector2();
        float opacity = active || hovered ? 1f : 0.75f;
        if (icon != null)
        {
            float scale = Math.Min((float)rect.Width / icon.Width, (float)rect.Height / icon.Height);
            sb.Draw(icon, center, null, Color.White * opacity, 0f, icon.Size() * 0.5f, scale, SpriteEffects.None, 0f);
            return;
        }

        string initial = string.IsNullOrEmpty(name) ? "?" : name.Substring(0, 1).ToUpperInvariant();
        DynamicSpriteFont font = FontAssets.MouseText.Value;
        ChatManager.DrawColorCodedStringWithShadow(sb, font, initial, center, colors.highlight * opacity,
            0f, font.MeasureString(initial) * 0.5f, Vector2.One);
    }
    private static void DrawHelluviaCoinIcon(SpriteBatch sb, Vector2 center, float sizePx)
    {
        int itemType = ModContent.ItemType<HelluviaSigilItem>();
        Main.instance.LoadItem(itemType);

        Texture2D tex = TextureAssets.Item[itemType].Value;
        Rectangle frameRect = HelluviaSigilItem.GetCurrentFrameRect(tex);
        float scale = sizePx / Math.Max(frameRect.Width, frameRect.Height);

        sb.Draw(
            tex,
            center,
            frameRect,
            Color.White,
            0f,
            frameRect.Size() * 0.5f,
            scale,
            SpriteEffects.None,
            0f
        );
    }

    private static void DrawCodexToggleButton(SpriteBatch sb, Rectangle rect, int activeCount, bool hovered, bool isOpen)
    {
        float time = Main.GlobalTimeWrappedHourly;
        Vector2 crossCenter = new(rect.Center.X, rect.Center.Y);

        float glintWave = MathF.Max(0f, MathF.Sin(time * 2.4f));
        float glint = MathF.Pow(glintWave, 6f);
        if (hovered || isOpen)
            glint = Math.Max(glint, isOpen ? 0.95f : 0.75f);

        float flareStrength = 0.35f + 0.65f * glint;
        const float crossMaxLengthPx = 30f;

        Color crimsonGlow = new(220, 18, 42);
        Color goldGlow = new(255, 205, 75);

        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        sb.Draw(
            bloom,
            crossCenter,
            null,
            EffectDrawing.Emission(crimsonGlow, 0.42f * flareStrength),
            0f,
            bloom.Size() * 0.5f,
            (crossMaxLengthPx * 0.95f * (0.65f + 0.35f * glint)) / bloom.Width,
            SpriteEffects.None,
            0f
        );

        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        Vector2 diamondOrigin = diamond.Size() * 0.5f;

        float horizLen = crossMaxLengthPx * (0.58f + 0.42f * glint);
        float horizThick = 4.6f + 2.4f * glint;
        float vertLen = crossMaxLengthPx * 1.12f * (0.58f + 0.42f * glint);
        float vertThick = 4.0f + 2.0f * glint;

        Color darkInk = new(18, 2, 6);
        Color flareColor = Color.Lerp(crimsonGlow, goldGlow, 0.35f + 0.65f * glint);
        Color coreColor = new(255, 245, 235);

        DrawSharpCrossRay(sb, diamond, diamondOrigin, crossCenter, 0f, horizLen, horizThick, darkInk, flareColor, coreColor, flareStrength);
        DrawSharpCrossRay(sb, diamond, diamondOrigin, crossCenter, MathHelper.PiOver2, vertLen, vertThick, darkInk, flareColor, coreColor, flareStrength * 0.94f);

        if (activeCount > 0)
        {
            DynamicSpriteFont font = FontAssets.MouseText.Value;
            string countText = activeCount.ToString();
            Vector2 countSize = font.MeasureString(countText) * 0.68f;
            ChatManager.DrawColorCodedStringWithShadow(
                sb,
                font,
                countText,
                new Vector2(rect.Right - countSize.X - 1f, rect.Bottom - countSize.Y + 2f),
                new Color(255, 235, 195),
                0f,
                Vector2.Zero,
                new Vector2(0.68f)
            );
        }
    }

    private static void DrawSharpCrossRay(
        SpriteBatch sb,
        Texture2D diamond,
        Vector2 origin,
        Vector2 center,
        float rotation,
        float length,
        float thickness,
        Color darkInk,
        Color flareColor,
        Color coreColor,
        float strength)
    {
        sb.Draw(diamond, center, null, EffectDrawing.Surface(darkInk, 0.85f * strength),
            rotation, origin, new Vector2((length * 1.16f) / diamond.Width, (thickness * 1.45f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, center, null, EffectDrawing.Emission(flareColor, 0.95f * strength),
            rotation, origin, new Vector2(length / diamond.Width, thickness / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, center, null, EffectDrawing.Emission(coreColor, 0.95f * strength),
            rotation, origin, new Vector2((length * 0.68f) / diamond.Width, (thickness * 0.36f) / diamond.Height), SpriteEffects.None, 0f);
    }

    private static void DrawSelectionHeader(SpriteBatch sb, float centerX, float centerY, float alpha)
    {
        const string headerText = "CHOOSE A BLOOD COVENANT";
        DynamicSpriteFont font = FontAssets.DeathText.Value;
        const float scale = 0.52f;

        Vector2 size = font.MeasureString(headerText) * scale;
        Vector2 pos = new(centerX - size.X * 0.5f, centerY - size.Y * 0.5f);

        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        sb.Draw(
            diamond,
            new Vector2(centerX, centerY + size.Y * 0.35f),
            null,
            EffectDrawing.Emission(new Color(215, 22, 46), 0.75f * alpha),
            0f,
            diamond.Size() * 0.5f,
            new Vector2((size.X * 1.45f) / diamond.Width, 6f / diamond.Height),
            SpriteEffects.None,
            0f
        );

        ChatManager.DrawColorCodedStringWithShadow(
            sb,
            font,
            headerText,
            pos,
            new Color(255, 225, 220) * alpha,
            0f,
            Vector2.Zero,
            new Vector2(scale)
        );
    }

    private static void DrawRectOutline(SpriteBatch sb, Texture2D pixel, Rectangle r, Color color, int thickness)
    {
        sb.Draw(pixel, new Rectangle(r.X, r.Y, r.Width, thickness), color);
        sb.Draw(pixel, new Rectangle(r.X, r.Bottom - thickness, r.Width, thickness), color);
        sb.Draw(pixel, new Rectangle(r.X, r.Y, thickness, r.Height), color);
        sb.Draw(pixel, new Rectangle(r.Right - thickness, r.Y, thickness, r.Height), color);
    }

    private static string ToRoman(int value) => value switch
    {
        1 => "I",
        2 => "II",
        3 => "III",
        4 => "IV",
        5 => "V",
        _ => value.ToString()
    };
}

#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using Terraria.UI;
using helluvia01.Content.Mechanics.Righteousness;

namespace helluvia01.Content.UI;

public sealed class RighteousnessUISystem : ModSystem
{
    private const int BarWidth = 176;
    private const int BarHeight = 10;
    private const int PanelPadX = 10;
    private const int PanelPadY = 8;

    private float _displayValue;

    public override void OnWorldUnload() => _displayValue = 0f;

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int mouseTextIndex = layers.FindIndex(l => l.Name.Equals("Vanilla: Mouse Text", StringComparison.Ordinal));
        if (mouseTextIndex == -1)
            return;

        layers.Insert(mouseTextIndex, new LegacyGameInterfaceLayer(
            "helluvia01: Righteousness Bar",
            delegate
            {
                DrawBar(Main.spriteBatch);
                return true;
            },
            InterfaceScaleType.UI
        ));
    }

    private void DrawBar(SpriteBatch sb)
    {
        if (Main.dedServ || Main.gameMenu || Main.hideUI)
            return;

        Player player = Main.LocalPlayer;
        if (player == null || !player.active || !player.TryGetModPlayer(out RighteousnessPlayer rp))
            return;

        _displayValue = MathHelper.Lerp(_displayValue, rp.Value, 0.12f);

        int panelWidth = BarWidth + PanelPadX * 2;
        int panelHeight = 42;
        int x = 22;
        int y = Main.screenHeight - 104;

        Rectangle panel = new(x, y, panelWidth, panelHeight);
        Rectangle barBg = new(x + PanelPadX, y + panelHeight - BarHeight - PanelPadY, BarWidth, BarHeight);

        Texture2D pixel = TextureAssets.MagicPixel.Value;
        AlignmentPhase phase = rp.Phase;
        Color accent = RighteousnessConfig.GetPhaseColor(phase);

        sb.Draw(pixel, panel, new Color(10, 6, 12) * 0.86f);
        DrawBorder(sb, pixel, panel, Color.Lerp(new Color(44, 34, 48), accent, 0.45f));

        DynamicSpriteFont font = FontAssets.MouseText.Value;
        string phaseTitle = RighteousnessConfig.GetPhaseDisplayName(phase).ToUpperInvariant();
        string driftGlyph = rp.LastDriftPerInterval switch
        {
            <= -1.0f => "<<",
            < -0.02f => "<",
            >= 0.8f => ">>",
            > 0.02f => ">",
            _ => ""
        };

        Utils.DrawBorderStringFourWay(sb, font, phaseTitle, x + PanelPadX, y + 5, accent, Color.Black, Vector2.Zero, 0.72f);

        if (!string.IsNullOrEmpty(driftGlyph))
        {
            Color driftCol = rp.LastDriftPerInterval < 0f ? new Color(240, 68, 92) : new Color(130, 232, 255);
            Vector2 glyphSize = font.MeasureString(driftGlyph) * 0.72f;
            Utils.DrawBorderStringFourWay(
                sb, font, driftGlyph,
                panel.Right - PanelPadX - glyphSize.X, y + 5,
                driftCol, Color.Black, Vector2.Zero, 0.72f
            );
        }

        sb.Draw(pixel, barBg, new Color(24, 18, 28));

        int centerX = barBg.X + barBg.Width / 2;
        float norm = Math.Clamp(_displayValue / 100f, -1f, 1f);
        int fillW = (int)MathF.Round(MathF.Abs(norm) * (barBg.Width / 2f));

        if (fillW > 0)
        {
            Rectangle fillRect = norm < 0f
                ? new Rectangle(centerX - fillW, barBg.Y, fillW, barBg.Height)
                : new Rectangle(centerX, barBg.Y, fillW, barBg.Height);

            sb.Draw(pixel, fillRect, accent);
        }

        sb.Draw(pixel, new Rectangle(centerX - 1, barBg.Y - 1, 2, barBg.Height + 2), new Color(235, 228, 240) * 0.85f);

        if (panel.Contains(Main.MouseScreen.ToPoint()))
        {
            Main.LocalPlayer.mouseInterface = true;
            string healPct = $"{(rp.PotionHealMultiplier - 1f) * 100f:+0;-0;0}%";
            string pricePct = $"{rp.PriceMultiplier:0.00}x";
            string extraLine = rp.OccultDamageBonus > 0f
                ? $"\nOccult Damage: +{rp.OccultDamageBonus * 100f:0}%"
                : rp.DistortionMultiplier < 0.995f
                    ? $"\nSensory Distortion: {(rp.DistortionMultiplier - 1f) * 100f:0}%"
                    : string.Empty;

            string sanctuaryLine = rp.CanEnterSanctuary ? "\nSanctuary Access: Unlocked" : string.Empty;

            Main.instance.MouseText(
                $"{RighteousnessConfig.GetPhaseDisplayName(phase)} ({rp.Value:+0.0;-0.0;0.0})\n" +
                $"NPC Prices: {pricePct} | Healing Potions: {healPct}" +
                extraLine +
                sanctuaryLine
            );
        }
    }

    private static void DrawBorder(SpriteBatch sb, Texture2D pixel, Rectangle r, Color c)
    {
        sb.Draw(pixel, new Rectangle(r.X, r.Y, r.Width, 1), c);
        sb.Draw(pixel, new Rectangle(r.X, r.Bottom - 1, r.Width, 1), c);
        sb.Draw(pixel, new Rectangle(r.X, r.Y, 1, r.Height), c);
        sb.Draw(pixel, new Rectangle(r.Right - 1, r.Y, 1, r.Height), c);
    }
}

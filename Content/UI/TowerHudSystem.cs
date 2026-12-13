#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Mechanics.Tower.Profiles;
using helluvia01.Content.Mechanics.Tower.Runtime;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using Terraria.UI;
using Terraria.UI.Chat;

namespace helluvia01.Content.UI;

public sealed class TowerHudSystem : ModSystem
{
    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int index = layers.FindIndex(l => l.Name.Equals("Vanilla: Mouse Text", StringComparison.Ordinal));
        if (index == -1)
            return;

        layers.Insert(index, new LegacyGameInterfaceLayer(
            "helluvia01: Crimson Spire HUD",
            delegate
            {
                DrawTowerHud(Main.spriteBatch);
                return true;
            },
            InterfaceScaleType.UI
        ));
    }

    private static void DrawTowerHud(SpriteBatch sb)
    {
        if (Main.dedServ || Main.gameMenu || !TowerRunSystem.IsRunActive)
            return;

        Player player = Main.LocalPlayer;
        if (player == null || !player.active || !player.GetModPlayer<TowerPlayer>().IsInTower)
            return;

        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        DynamicSpriteFont font = FontAssets.MouseText.Value;

        int perkHudY = (Main.drawingPlayerChat ? Main.screenHeight - 86 : Main.screenHeight - 24) - 36;
        Rectangle panel = new(22, perkHudY - 66, 310, 56);

        float remainRatio = Math.Clamp(TowerRunSystem.RemainingFloorTicks / (float)Math.Max(1, TowerRunSystem.MaxFloorTicks), 0f, 1f);
        bool criticalTime = TowerRunSystem.RemainingFloorTicks <= 15 * 60 && !TowerRunSystem.IsFloorCleared;
        Color accent = criticalTime ? new Color(245, 22, 54) : new Color(255, 195, 68);

        sb.Draw(pixel, panel, new Color(10, 2, 6) * 0.90f);
        sb.Draw(pixel, new Rectangle(panel.X, panel.Y, panel.Width, 1), accent * 0.85f);
        sb.Draw(pixel, new Rectangle(panel.X, panel.Bottom - 1, panel.Width, 1), accent * 0.85f);

        string floorName = TowerFloorRegistry.TryGet(TowerRunSystem.CurrentFloorIndex, out var prof) && prof != null
            ? $"FLOOR {prof.FloorIndex}: {prof.CodeName}"
            : $"FLOOR {TowerRunSystem.CurrentFloorIndex}";

        ChatManager.DrawColorCodedStringWithShadow(
            sb, font, floorName,
            new Vector2(panel.X + 10f, panel.Y + 7f),
            new Color(245, 232, 220),
            0f, Vector2.Zero, new Vector2(0.74f)
        );

        int totalSeconds = Math.Max(0, TowerRunSystem.RemainingFloorTicks / 60);
        string timerText = TowerRunSystem.IsFloorCleared
            ? "SEAL BROKEN"
            : $"{totalSeconds / 60:00}:{totalSeconds % 60:00}";

        Vector2 timerSize = font.MeasureString(timerText) * 0.86f;
        ChatManager.DrawColorCodedStringWithShadow(
            sb, font, timerText,
            new Vector2(panel.Right - 10f - timerSize.X, panel.Y + 6f),
            TowerRunSystem.IsFloorCleared ? new Color(115, 235, 255) : accent,
            0f, Vector2.Zero, new Vector2(0.86f)
        );

        // Полоска оставшегося времени этажа
        Rectangle barBg = new(panel.X + 10, panel.Y + 32, panel.Width - 20, 6);
        sb.Draw(pixel, barBg, new Color(28, 6, 12));
        sb.Draw(pixel, new Rectangle(barBg.X, barBg.Y, (int)(barBg.Width * remainRatio), barBg.Height), accent);

        string subText = $"WAVE {TowerRunSystem.CurrentWave}  •  SANCTUM MODIFIERS: {TowerRunSystem.ActiveSanctumModifiers.Count}";
        ChatManager.DrawColorCodedStringWithShadow(
            sb, font, subText,
            new Vector2(panel.X + 10f, panel.Y + 41f),
            new Color(175, 160, 168),
            0f, Vector2.Zero, new Vector2(0.64f)
        );

        sb.Draw(
            diamond,
            new Vector2(panel.Center.X, panel.Bottom),
            null,
            EffectDrawing.Emission(accent, 0.7f),
            0f,
            diamond.Size() * 0.5f,
            new Vector2(panel.Width / (float)diamond.Width, 3f / diamond.Height),
            SpriteEffects.None,
            0f
        );
    }
}
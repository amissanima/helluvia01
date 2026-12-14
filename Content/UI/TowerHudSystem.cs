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
        if (!TowerRunSystem.IsInTowerSubworld || !TowerRunSystem.IsRunActive)
            return;

        DynamicSpriteFont font = FontAssets.MouseText.Value;
        Texture2D pixel = TextureAssets.MagicPixel.Value;

        string floorName = TowerFloorRegistry.TryGet(TowerRunSystem.CurrentFloorIndex, out var profile) && profile != null
            ? profile.CodeName
            : "CRIMSON SPIRE";

        string titleText = $"FLOOR {TowerRunSystem.CurrentFloorIndex}  •  {floorName}";
        string sealText = TowerRunSystem.IsFloorCleared ? "SEAL BROKEN" : "SEAL INTACT";

        Vector2 titleScale = new(0.84f);
        Vector2 sealScale = new(0.76f);
        Vector2 titleSize = font.MeasureString(titleText) * titleScale;
        Vector2 sealSize = font.MeasureString(sealText) * sealScale;

        int panelWidth = Math.Max(360, (int)MathF.Ceiling(titleSize.X + sealSize.X + 48f));
        const int panelHeight = 78;
        Rectangle panel = new(24, Main.screenHeight - panelHeight - 24, panelWidth, panelHeight);

        // Тёмная готическая подложка и багровая рамка
        sb.Draw(pixel, panel, new Color(10, 3, 7, 215));
        DrawRectBorder(sb, pixel, panel, new Color(165, 20, 46, 230), 1);

        // 1. Верхняя строка: название этажа слева и статус печати справа (без наложения)
        ChatManager.DrawColorCodedStringWithShadow(
            sb,
            font,
            titleText,
            new Vector2(panel.X + 14f, panel.Y + 10f),
            new Color(255, 226, 200),
            0f,
            Vector2.Zero,
            titleScale
        );

        Color sealColor = TowerRunSystem.IsFloorCleared ? new Color(115, 235, 255) : new Color(245, 45, 75);
        float sealX = panel.Right - 14f - sealSize.X;

        ChatManager.DrawColorCodedStringWithShadow(
            sb,
            font,
            sealText,
            new Vector2(sealX, panel.Y + 12f),
            sealColor,
            0f,
            Vector2.Zero,
            sealScale
        );

        // 2. Полоса таймера этажа
        Rectangle barBg = new(panel.X + 14, panel.Y + 34, panel.Width - 28, 16);
        sb.Draw(pixel, barBg, new Color(22, 5, 10, 235));

        float ratio = TowerRunSystem.MaxFloorTicks > 0
            ? Math.Clamp(TowerRunSystem.RemainingFloorTicks / (float)TowerRunSystem.MaxFloorTicks, 0f, 1f)
            : 0f;

        float remSeconds = Math.Max(0f, TowerRunSystem.RemainingFloorTicks / 60f);
        bool urgent = !TowerRunSystem.IsFloorCleared && remSeconds <= 15f;
        float pulse = urgent ? (0.75f + 0.25f * MathF.Sin(Main.GlobalTimeWrappedHourly * 14f)) : 1f;

        int fillW = (int)MathF.Round((barBg.Width - 2) * ratio);
        if (fillW > 0)
        {
            Rectangle barFill = new(barBg.X + 1, barBg.Y + 1, fillW, barBg.Height - 2);
            Color fillColor = TowerRunSystem.IsFloorCleared
                ? new Color(75, 195, 225)
                : new Color((byte)(215 * pulse), (byte)(22 * pulse), (byte)(52 * pulse));

            sb.Draw(pixel, barFill, fillColor);
        }

        DrawRectBorder(sb, pixel, barBg, new Color(110, 16, 34, 220), 1);

        int mins = (int)(remSeconds / 60f);
        float secs = remSeconds - mins * 60f;
        string timerText = TowerRunSystem.IsFloorCleared ? "CLEARED" : $"{mins:00}:{secs:00.0}";
        Vector2 timerScale = new(0.72f);
        Vector2 timerSize = font.MeasureString(timerText) * timerScale;

        ChatManager.DrawColorCodedStringWithShadow(
            sb,
            font,
            timerText,
            new Vector2(barBg.Center.X - timerSize.X * 0.5f, barBg.Y + 1f),
            new Color(255, 240, 235),
            0f,
            Vector2.Zero,
            timerScale
        );

        // 3. Нижняя строка: волны, оставшиеся враги и активные сделки Sanctum
        string subText = TowerRunSystem.IsFloorCleared
            ? $"ASCEND TO HUB  •  SANCTUM: {TowerRunSystem.ActiveSanctumModifiers.Count}"
            : $"WAVE {TowerRunSystem.CurrentWave}/{TowerRunSystem.TotalWavesOnFloor}  •  FOES: {TowerRunSystem.AliveEnemiesCount}  •  SANCTUM: {TowerRunSystem.ActiveSanctumModifiers.Count}";

        ChatManager.DrawColorCodedStringWithShadow(
            sb,
            font,
            subText,
            new Vector2(panel.X + 14f, panel.Y + 54f),
            new Color(215, 185, 175),
            0f,
            Vector2.Zero,
            new Vector2(0.74f)
        );
    }

    private static void DrawRectBorder(SpriteBatch sb, Texture2D pixel, Rectangle rect, Color color, int thickness)
    {
        sb.Draw(pixel, new Rectangle(rect.X, rect.Y, rect.Width, thickness), color);
        sb.Draw(pixel, new Rectangle(rect.X, rect.Bottom - thickness, rect.Width, thickness), color);
        sb.Draw(pixel, new Rectangle(rect.X, rect.Y, thickness, rect.Height), color);
        sb.Draw(pixel, new Rectangle(rect.Right - thickness, rect.Y, thickness, rect.Height), color);
    }
}
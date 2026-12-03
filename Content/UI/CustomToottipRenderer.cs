#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using Terraria.UI.Chat;

namespace helluvia01.Content.UI;

public static class CustomTooltipRenderer
{
    private const string DividerLineName = "ProfileDivider";

    private const string TopDividerName = "ProfileDividerTop";
    private const string BottomDividerName = "ProfileDividerBottom";

    public static void ModifyTooltips(Mod mod, List<TooltipLine> tooltips, TooltipProfile cfg)
    {
        if (!cfg.ShowDivider)
            return;

        int loreIndex = tooltips.FindIndex(t => t.Mod == "Terraria" && t.Name == "Tooltip0");
        if (loreIndex != -1)
        {
            tooltips.Insert(loreIndex + 1, new TooltipLine(mod, TopDividerName, " ")
            {
                OverrideColor = Color.Transparent
            });

            // Добавляем второй разделитель в самый конец описания
            tooltips.Add(new TooltipLine(mod, BottomDividerName, " ")
            {
                OverrideColor = Color.Transparent
            });
        }
    }

    public static bool PreDrawLine(Mod mod, DrawableTooltipLine line, TooltipProfile cfg, ref int yOffset)
    {
        if (line.Mod == "Terraria" && line.Name == "ItemName")
        {
            DrawAnimatedTitle(line, cfg);
            return false;
        }

        if (line.Mod == mod.Name && (line.Name == TopDividerName || line.Name == BottomDividerName))
        {
            DrawDivider(line, cfg, hasCenterDiamond: line.Name == TopDividerName);
            yOffset = -6;
            return false;
        }

        if (!string.IsNullOrEmpty(cfg.AbilityMarker) && line.Text.Contains(cfg.AbilityMarker))
        {
            Vector2 pos = new(line.X, line.Y);
            var snippets = ChatManager.ParseMessage(line.Text, line.Color).ToArray();
            ChatManager.ConvertNormalSnippets(snippets);

            // Переливающаяся багровая подсветка заголовка способности
            float time = Main.GlobalTimeWrappedHourly;
            float wave = 0.5f + 0.5f * MathF.Sin(time * 4.5f + line.Y * 0.08f);
            Color glow = Color.Lerp(cfg.PrimaryColor, cfg.HighlightColor, wave) * (0.28f + 0.14f * wave);

            ChatManager.DrawColorCodedString(Main.spriteBatch, line.Font, snippets,
                pos + new Vector2(0f, 1f), glow,
                line.Rotation, line.Origin, line.BaseScale, out _, line.MaxWidth);
            ChatManager.DrawColorCodedString(Main.spriteBatch, line.Font, snippets,
                pos + new Vector2(1f, 0f), glow * 0.7f,
                line.Rotation, line.Origin, line.BaseScale, out _, line.MaxWidth);
        }

        return true;
    }

    private static void DrawAnimatedTitle(DrawableTooltipLine line, TooltipProfile cfg)
    {
        SpriteBatch sb = Main.spriteBatch;
        DynamicSpriteFont font = line.Font;
        string text = line.Text;
        Vector2 basePos = new(line.X, line.Y);
        float time = Main.GlobalTimeWrappedHourly;

        Color auraColor = cfg.AuraColor ?? cfg.PrimaryColor;
        Color outlineColor = cfg.OutlineColor ?? Color.Lerp(Color.Black, cfg.DarkColor, 0.25f);

        sb.End();
        sb.Begin(SpriteSortMode.Deferred, BlendState.Additive, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, Main.UIScaleMatrix);

        float auraPulse = 0.45f + 0.25f * MathF.Sin(time * 5f);
        for (int d = 0; d < 4; d++)
        {
            Vector2 offset = (MathHelper.PiOver2 * d + time * 1.5f).ToRotationVector2() * 2.2f;
            ChatManager.DrawColorCodedString(sb, font, text, basePos + offset,
                auraColor * auraPulse, line.Rotation, line.Origin, line.BaseScale);
        }

        if (cfg.EmberCount > 0)
        {
            Texture2D pixel = TextureAssets.MagicPixel.Value;
            float textWidth = Math.Max(20f, font.MeasureString(text).X * line.BaseScale.X);

            for (int i = 0; i < cfg.EmberCount; i++)
            {
                float phase = i * 1.37f;
                float speed = 1.2f + (i % 4) * 0.25f;
                float scale = 1.6f + (i % 3) * 0.35f;
                float life = (time * speed + phase) % 1f;
                float alpha = MathF.Sin(life * MathHelper.Pi) * 0.85f;

                float baseX = ((i + 0.5f) / cfg.EmberCount) * textWidth;
                float x = basePos.X + baseX + MathF.Sin(time * 3f + phase) * 4.5f;
                float y = basePos.Y + 18f - life * 18f;

                Color emberCol = Color.Lerp(cfg.PrimaryColor, cfg.HighlightColor, 1f - life) * alpha;
                sb.Draw(pixel, new Vector2(x, y), new Rectangle(0, 0, 1, 1), emberCol,
                    MathHelper.PiOver4, new Vector2(0.5f), scale, SpriteEffects.None, 0f);
            }
        }

        sb.End();
        sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, Main.UIScaleMatrix);

        float cursorX = basePos.X;
        for (int i = 0; i < text.Length; i++)
        {
            string ch = text[i].ToString();
            float charWidth = font.MeasureString(ch).X * line.BaseScale.X;

            float wave = MathF.Sin(time * cfg.WaveSpeed - i * 0.42f);
            Color charColor = wave < 0f
                ? Color.Lerp(cfg.PrimaryColor, cfg.DarkColor, -wave * 0.75f)
                : Color.Lerp(cfg.PrimaryColor, cfg.HighlightColor, MathF.Pow(wave, 1.6f));

            float bobY = cfg.BobAmplitude > 0f
                ? MathF.Sin(time * (cfg.WaveSpeed + 0.4f) - i * 0.55f) * cfg.BobAmplitude
                : 0f;
            Vector2 charPos = new(cursorX, basePos.Y + bobY);

            sb.DrawString(font, ch, charPos + new Vector2(-1.5f, 0f), outlineColor, line.Rotation, line.Origin, line.BaseScale, SpriteEffects.None, 0f);
            sb.DrawString(font, ch, charPos + new Vector2(1.5f, 0f), outlineColor, line.Rotation, line.Origin, line.BaseScale, SpriteEffects.None, 0f);
            sb.DrawString(font, ch, charPos + new Vector2(0f, -1.5f), outlineColor, line.Rotation, line.Origin, line.BaseScale, SpriteEffects.None, 0f);
            sb.DrawString(font, ch, charPos + new Vector2(0f, 1.5f), outlineColor, line.Rotation, line.Origin, line.BaseScale, SpriteEffects.None, 0f);

            sb.DrawString(font, ch, charPos, charColor, line.Rotation, line.Origin, line.BaseScale, SpriteEffects.None, 0f);
            cursorX += charWidth;
        }
    }

    private static void DrawDivider(DrawableTooltipLine line, TooltipProfile cfg, bool hasCenterDiamond)
    {
        SpriteBatch sb = Main.spriteBatch;
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        float time = Main.GlobalTimeWrappedHourly;

        float width = cfg.DividerWidth;
        float centerX = line.X + width * 0.5f;
        float y = line.Y + 6f;

        const int segments = 48;
        float segWidth = width / segments;
        for (int i = 0; i < segments; i++)
        {
            float t = i / (float)(segments - 1);
            float edgeFade = MathF.Sin(t * MathHelper.Pi);
            float shimmer = 0.75f + 0.25f * MathF.Sin(time * 4f - MathF.Abs(t - 0.5f) * 10f);
            Color col = Color.Lerp(cfg.DarkColor, cfg.PrimaryColor, edgeFade) * (edgeFade * shimmer);

            sb.Draw(pixel, new Vector2(line.X + i * segWidth, y), new Rectangle(0, 0, 1, 1),
                col, 0f, Vector2.Zero, new Vector2(segWidth + 0.5f, 2f), SpriteEffects.None, 0f);
        }

        if (hasCenterDiamond)
        {
            float diamondPulse = 5.5f + 1.2f * MathF.Sin(time * 5f);
            sb.Draw(pixel, new Vector2(centerX, y + 1f), new Rectangle(0, 0, 1, 1),
                cfg.HighlightColor, MathHelper.PiOver4, new Vector2(0.5f), diamondPulse, SpriteEffects.None, 0f);
        }
    }
}
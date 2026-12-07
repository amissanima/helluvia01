#nullable enable
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using helluvia01.Content.Particles;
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
    private const string TopDividerName = "ProfileDividerTop";
    private const string BottomDividerName = "ProfileDividerBottom";

    private static float _activeCardInnerWidth;

    private static readonly RasterizerState ScissorRasterizer = new()
    {
        CullMode = CullMode.None,
        ScissorTestEnable = true
    };

    public static void ModifyTooltips(Mod mod, List<TooltipLine> tooltips, TooltipProfile cfg)
    {
        if (!cfg.ShowDivider)
            return;

        int loreIndex = tooltips.FindIndex(t => t.Name == "Tooltip0");
        if (loreIndex == -1)
            loreIndex = tooltips.FindLastIndex(t => t.Mod == "Terraria");

        if (loreIndex != -1)
        {
            tooltips.Insert(loreIndex + 1, new TooltipLine(mod, TopDividerName, " ")
            {
                OverrideColor = Color.Transparent
            });

            tooltips.Add(new TooltipLine(mod, BottomDividerName, " ")
            {
                OverrideColor = Color.Transparent
            });
        }
    }

    public static bool PreDrawTooltip(ModItem item, ReadOnlyCollection<TooltipLine> lines, TooltipProfile cfg, ref int x, ref int y)
    {
        if (!cfg.UseCustomCard || lines.Count == 0)
            return true;

        DynamicSpriteFont font = FontAssets.MouseText.Value;
        const float padX = 18f;
        const float padTop = 12f;
        const float padBottom = 14f;

        float maxWidth = cfg.ShowDivider ? cfg.DividerWidth : 220f;
        float totalHeight = 0f;

        for (int i = 0; i < lines.Count; i++)
        {
            TooltipLine line = lines[i];
            if (!line.Visible)
                continue;

            if (line.Mod == item.Mod.Name && (line.Name == TopDividerName || line.Name == BottomDividerName))
            {
                totalHeight += 18f;
                continue;
            }

            Vector2 size = ChatManager.GetStringSize(font, line.Text, Vector2.One);
            if (size.X > maxWidth)
                maxWidth = size.X;
            totalHeight += size.Y + 2f;
        }

        _activeCardInnerWidth = maxWidth;
        float boxW = maxWidth + padX * 2f;
        float boxH = totalHeight + padTop + padBottom;

        if (x - padX + boxW > Main.screenWidth - 8)
            x = (int)(Main.screenWidth - 8 - boxW + padX);
        if (y - padTop + boxH > Main.screenHeight - 8)
            y = (int)(Main.screenHeight - 8 - boxH + padTop);
        if (x < (int)padX + 8)
            x = (int)padX + 8;
        if (y < (int)padTop + 8)
            y = (int)padTop + 8;

        Rectangle boxRect = new((int)(x - padX), (int)(y - padTop), (int)boxW, (int)boxH);
        DrawRelicCardPanel(boxRect, cfg);

        int cursorY = y;
        for (int i = 0; i < lines.Count; i++)
        {
            TooltipLine line = lines[i];
            if (!line.Visible)
                continue;

            Color baseColor = line.OverrideColor ?? Color.White;
            if (line.Name == "ItemName" && line.OverrideColor == null)
                baseColor = cfg.PrimaryColor;

            DrawableTooltipLine drawable = new(line, i, x, cursorY, baseColor);
            int yOffset = 0;

            if (item.PreDrawTooltipLine(drawable, ref yOffset))
            {
                string renderText = drawable.Text;
                // Убираем текстовый глиф маркера "◈", так как поверх него уже нарисован светящийся кристалл
                if (!string.IsNullOrEmpty(cfg.AbilityMarker) && renderText.StartsWith(cfg.AbilityMarker, StringComparison.Ordinal))
                    renderText = "  " + renderText[cfg.AbilityMarker.Length..];

                var snippets = ChatManager.ParseMessage(renderText, drawable.Color).ToArray();
                ChatManager.ConvertNormalSnippets(snippets);
                ChatManager.DrawColorCodedStringWithShadow(
                    Main.spriteBatch,
                    drawable.Font,
                    snippets,
                    new Vector2(drawable.X, drawable.Y),
                    0f,
                    drawable.Origin,
                    drawable.BaseScale,
                    out _,
                    drawable.MaxWidth
                );
            }

            item.PostDrawTooltipLine(drawable);

            Vector2 lineSize = ChatManager.GetStringSize(font, line.Text, Vector2.One);
            cursorY += (int)(lineSize.Y + 2f) + yOffset;
        }

        return false;
    }

    private static void DrawRelicCardPanel(Rectangle rect, TooltipProfile cfg)
    {
        SpriteBatch sb = Main.spriteBatch;
        GraphicsDevice gd = Main.graphics.GraphicsDevice;
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        float time = Main.GlobalTimeWrappedHourly;

        Color bgDeep = cfg.CardBackground ?? Color.Lerp(new Color(8, 4, 10), cfg.DarkColor, 0.42f) * 0.95f;
        Color outerShadow = Color.Black * 0.75f;

        sb.Draw(pixel, new Rectangle(rect.X - 3, rect.Y - 3, rect.Width + 6, rect.Height + 6), outerShadow);
        sb.Draw(pixel, rect, bgDeep);

        sb.End();

        Rectangle prevScissor = gd.ScissorRectangle;
        Vector2 topLeftScreen = Vector2.Transform(new Vector2(rect.X, rect.Y), Main.UIScaleMatrix);
        Vector2 bottomRightScreen = Vector2.Transform(new Vector2(rect.Right, rect.Bottom), Main.UIScaleMatrix);

        Rectangle scissor = new(
            (int)topLeftScreen.X,
            (int)topLeftScreen.Y,
            Math.Max(1, (int)(bottomRightScreen.X - topLeftScreen.X)),
            Math.Max(1, (int)(bottomRightScreen.Y - topLeftScreen.Y))
        );
        scissor = Rectangle.Intersect(scissor, gd.Viewport.Bounds);
        if (scissor.Width < 1) scissor.Width = 1;
        if (scissor.Height < 1) scissor.Height = 1;

        gd.ScissorRectangle = scissor;
        sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, ScissorRasterizer, null, Main.UIScaleMatrix);

        Vector2 center = new(rect.Center.X, rect.Center.Y);

        sb.Draw(
            bloom,
            new Vector2(center.X, rect.Y + 18f),
            null,
            EffectDrawing.Emission(cfg.PrimaryColor, 0.24f),
            0f,
            bloom.Size() * 0.5f,
            new Vector2((rect.Width * 1.15f) / bloom.Width, 95f / bloom.Height),
            SpriteEffects.None,
            0f
        );

        sb.Draw(
            bloom,
            new Vector2(center.X, rect.Bottom - 10f),
            null,
            EffectDrawing.Emission(cfg.DarkColor, 0.35f),
            0f,
            bloom.Size() * 0.5f,
            new Vector2((rect.Width * 1.1f) / bloom.Width, 70f / bloom.Height),
            SpriteEffects.None,
            0f
        );

        if (cfg.ShowRuneWatermark)
        {
            Texture2D runeRing = EffectDrawing.SeraphicRuneRing;
            float ringDiam = Math.Min(rect.Width, rect.Height) * 0.92f;
            float ringScale = ringDiam / runeRing.Width;
            float spin = time * cfg.WatermarkSpinSpeed;

            sb.Draw(
                runeRing,
                center,
                null,
                EffectDrawing.Emission(cfg.PrimaryColor, 0.085f),
                spin,
                runeRing.Size() * 0.5f,
                ringScale,
                SpriteEffects.None,
                0f
            );

            sb.Draw(
                runeRing,
                center,
                null,
                EffectDrawing.Emission(cfg.HighlightColor, 0.055f),
                -spin * 0.65f,
                runeRing.Size() * 0.5f,
                ringScale * 0.72f,
                SpriteEffects.None,
                0f
            );
        }

        for (int i = 0; i < 12; i++)
        {
            float seed = i * 2.13f;
            float life = (time * (0.28f + (i % 3) * 0.09f) + seed) % 1f;
            float alpha = MathF.Sin(life * MathHelper.Pi) * 0.24f;
            float px = rect.X + 14f + ((i * 53 + (int)(MathF.Sin(time + seed) * 14f)) % Math.Max(20, rect.Width - 28));
            float py = rect.Bottom - 8f - life * (rect.Height - 16f);
            float pSize = (6f + (i % 3) * 3f) / bloom.Width;

            sb.Draw(bloom, new Vector2(px, py), null, EffectDrawing.Emission(cfg.PrimaryColor, alpha),
                0f, bloom.Size() * 0.5f, pSize, SpriteEffects.None, 0f);
        }

        sb.End();
        gd.ScissorRectangle = prevScissor;
        sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, Main.UIScaleMatrix);

        Color borderDark = Color.Lerp(Color.Black, cfg.DarkColor, 0.85f);
        Color borderMain = Color.Lerp(cfg.DarkColor, cfg.PrimaryColor, 0.78f);

        DrawRectOutline(sb, pixel, rect, borderDark, 2);
        Rectangle innerRect = new(rect.X + 2, rect.Y + 2, rect.Width - 4, rect.Height - 4);
        DrawRectOutline(sb, pixel, innerRect, borderMain, 1);

        float runnerT = 0.5f + 0.5f * MathF.Sin(time * 2.4f);
        float runnerX = MathHelper.Lerp(rect.X + 28f, rect.Right - 28f, runnerT);
        float streakW = Math.Min(180f, rect.Width * 0.42f);

        sb.Draw(diamond, new Vector2(runnerX, rect.Y + 2f), null, EffectDrawing.Emission(cfg.HighlightColor, 0.75f),
            0f, diamond.Size() * 0.5f, new Vector2(streakW / diamond.Width, 6f / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, new Vector2(rect.Right - (runnerX - rect.X), rect.Bottom - 2f), null, EffectDrawing.Emission(cfg.PrimaryColor, 0.65f),
            0f, diamond.Size() * 0.5f, new Vector2(streakW / diamond.Width, 6f / diamond.Height), SpriteEffects.None, 0f);

        if (cfg.ShowCornerFlares)
        {
            Vector2[] corners =
            {
                new(rect.X + 2f, rect.Y + 2f),
                new(rect.Right - 2f, rect.Y + 2f),
                new(rect.X + 2f, rect.Bottom - 2f),
                new(rect.Right - 2f, rect.Bottom - 2f)
            };

            float cornerPulse = 0.85f + 0.15f * MathF.Sin(time * 4.5f);
            for (int c = 0; c < corners.Length; c++)
            {
                Vector2 cp = corners[c];
                sb.Draw(diamond, cp, null, EffectDrawing.Emission(cfg.PrimaryColor, 0.85f * cornerPulse),
                    0f, diamond.Size() * 0.5f, new Vector2(22f / diamond.Width, 4.5f / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(diamond, cp, null, EffectDrawing.Emission(cfg.PrimaryColor, 0.85f * cornerPulse),
                    MathHelper.PiOver2, diamond.Size() * 0.5f, new Vector2(22f / diamond.Width, 4.5f / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(bloom, cp, null, EffectDrawing.Emission(cfg.HighlightColor, 0.9f * cornerPulse),
                    0f, bloom.Size() * 0.5f, 8f / bloom.Width, SpriteEffects.None, 0f);
            }
        }
    }

    private static void DrawRectOutline(SpriteBatch sb, Texture2D pixel, Rectangle r, Color color, int thickness)
    {
        sb.Draw(pixel, new Rectangle(r.X, r.Y, r.Width, thickness), color);
        sb.Draw(pixel, new Rectangle(r.X, r.Bottom - thickness, r.Width, thickness), color);
        sb.Draw(pixel, new Rectangle(r.X, r.Y, thickness, r.Height), color);
        sb.Draw(pixel, new Rectangle(r.Right - thickness, r.Y, thickness, r.Height), color);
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
            yOffset = -4;
            return false;
        }

        if (!string.IsNullOrEmpty(cfg.AbilityMarker) && line.Text.Contains(cfg.AbilityMarker, StringComparison.Ordinal))
        {
            DrawAbilityBlockDecor(line, cfg);
            return true;
        }

        if (!string.IsNullOrEmpty(cfg.QuoteMarker) && line.Text.Contains(cfg.QuoteMarker, StringComparison.Ordinal))
        {
            DrawQuoteDecor(line, cfg);
            return true;
        }

        return true;
    }

    private static void DrawAbilityBlockDecor(DrawableTooltipLine line, TooltipProfile cfg)
    {
        SpriteBatch sb = Main.spriteBatch;
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;

        float time = Main.GlobalTimeWrappedHourly;
        float wave = 0.5f + 0.5f * MathF.Sin(time * 4.2f + line.Y * 0.08f);
        Vector2 blockSize = ChatManager.GetStringSize(line.Font, line.Text, line.BaseScale);
        float cardWidth = Math.Max(_activeCardInnerWidth, cfg.DividerWidth);

        if (cfg.AbilityCardHighlight)
        {
            // Ровная полупрозрачная плашка на всю ширину карточки с плавным затуханием вправо
            float plateW = cardWidth + 8f;
            float plateH = blockSize.Y + 4f;
            const int cols = 24;
            float colW = plateW / cols;

            for (int c = 0; c < cols; c++)
            {
                float t = c / (float)(cols - 1);
                float fade = MathF.Pow(1f - t, 1.35f);
                Color plateCol = Color.Lerp(Color.Black, cfg.DarkColor, 0.72f) * (0.48f * fade);
                sb.Draw(
                    pixel,
                    new Rectangle((int)(line.X - 6f + c * colW), (int)(line.Y - 2f), (int)MathF.Ceiling(colW), (int)plateH),
                    plateCol
                );
            }

            // Вертикальная светящаяся жила слева вдоль блока способности
            Vector2 barCenter = new(line.X - 6f, line.Y + blockSize.Y * 0.5f);
            sb.Draw(
                diamond,
                barCenter,
                null,
                EffectDrawing.Emission(Color.Lerp(cfg.PrimaryColor, cfg.HighlightColor, wave), 0.9f),
                MathHelper.PiOver2,
                diamond.Size() * 0.5f,
                new Vector2((blockSize.Y + 6f) / diamond.Width, 5.5f / diamond.Height),
                SpriteEffects.None,
                0f
            );
        }

        // Светящийся кристалл точно по вертикальному центру первой строки заголовка способности
        float firstLineCenterY = line.Y + line.Font.LineSpacing * line.BaseScale.Y * 0.44f;
        Vector2 gemPos = new(line.X + 5f, firstLineCenterY);
        float gemScale = 1.0f + 0.16f * MathF.Sin(time * 6f + line.Y * 0.1f);

        sb.Draw(bloom, gemPos, null, EffectDrawing.Emission(cfg.PrimaryColor, 0.65f),
            0f, bloom.Size() * 0.5f, (18f * gemScale) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(diamond, gemPos, null, EffectDrawing.Emission(cfg.HighlightColor, 0.95f),
            MathHelper.PiOver4, diamond.Size() * 0.5f, new Vector2((13f * gemScale) / diamond.Width, (5.5f * gemScale) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, gemPos, null, EffectDrawing.Emission(cfg.HighlightColor, 0.95f),
            -MathHelper.PiOver4, diamond.Size() * 0.5f, new Vector2((13f * gemScale) / diamond.Width, (5.5f * gemScale) / diamond.Height), SpriteEffects.None, 0f);
    }

    private static void DrawQuoteDecor(DrawableTooltipLine line, TooltipProfile cfg)
    {
        SpriteBatch sb = Main.spriteBatch;
        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        Vector2 size = ChatManager.GetStringSize(line.Font, line.Text, line.BaseScale);
        float pulse = 0.65f + 0.35f * MathF.Sin(Main.GlobalTimeWrappedHourly * 3f);

        Vector2 barPos = new(line.X - 6f, line.Y + size.Y * 0.5f);
        sb.Draw(
            diamond,
            barPos,
            null,
            EffectDrawing.Emission(cfg.PrimaryColor, 0.72f * pulse),
            MathHelper.PiOver2,
            diamond.Size() * 0.5f,
            new Vector2((size.Y + 4f) / diamond.Width, 4.5f / diamond.Height),
            SpriteEffects.None,
            0f
        );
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
        Vector2 titleSize = font.MeasureString(text) * line.BaseScale;
        Vector2 titleCenter = basePos + titleSize * 0.5f;

        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D diamond = EffectDrawing.SoftSharpDiamond;

        float flarePulse = 0.85f + 0.15f * MathF.Sin(time * 4.5f);
        sb.Draw(
            diamond,
            titleCenter,
            null,
            EffectDrawing.Emission(auraColor, 0.52f * flarePulse),
            0f,
            diamond.Size() * 0.5f,
            new Vector2((titleSize.X * 1.45f) / diamond.Width, (titleSize.Y * 1.2f) / diamond.Height),
            SpriteEffects.None,
            0f
        );

        sb.End();
        sb.Begin(SpriteSortMode.Deferred, BlendState.Additive, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, Main.UIScaleMatrix);

        float auraPulse = 0.52f + 0.25f * MathF.Sin(time * 5f);
        for (int d = 0; d < 4; d++)
        {
            Vector2 offset = (MathHelper.PiOver2 * d + time * 1.5f).ToRotationVector2() * 2.2f;
            ChatManager.DrawColorCodedString(sb, font, text, basePos + offset,
                auraColor * auraPulse, line.Rotation, line.Origin, line.BaseScale);
        }

        if (cfg.EmberCount > 0)
        {
            float textWidth = Math.Max(20f, titleSize.X);
            for (int i = 0; i < cfg.EmberCount; i++)
            {
                float phase = i * 1.37f;
                float speed = 1.05f + (i % 4) * 0.22f;
                float life = (time * speed + phase) % 1f;
                float alpha = MathF.Sin(life * MathHelper.Pi) * 0.9f;

                float baseX = ((i + 0.5f) / cfg.EmberCount) * textWidth;
                float x = basePos.X + baseX + MathF.Sin(time * 3.2f + phase) * 5.5f;
                float y = basePos.Y + titleSize.Y * 0.8f - life * 24f;

                Color emberCol = Color.Lerp(cfg.PrimaryColor, cfg.HighlightColor, 1f - life) * alpha;
                float glowDiam = (9f + (i % 3) * 3f) * (1f - life * 0.4f);

                sb.Draw(bloom, new Vector2(x, y), null, emberCol * 0.7f,
                    0f, bloom.Size() * 0.5f, glowDiam / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(diamond, new Vector2(x, y), null, emberCol,
                    MathHelper.PiOver2, diamond.Size() * 0.5f,
                    new Vector2((glowDiam * 1.2f) / diamond.Width, (glowDiam * 0.35f) / diamond.Height),
                    SpriteEffects.None, 0f);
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

            // Не даём тёмной фазе уходить глубже 38% от PrimaryColor, чтобы название всегда читалось на тёмной карточке
            float wave = MathF.Sin(time * cfg.WaveSpeed - i * 0.42f);
            Color charColor = wave < 0f
                ? Color.Lerp(cfg.PrimaryColor, cfg.DarkColor, -wave * 0.38f)
                : Color.Lerp(cfg.PrimaryColor, cfg.HighlightColor, MathF.Pow(wave, 1.5f));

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
        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        Texture2D starRay = EffectDrawing.PointedStarRay;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        float time = Main.GlobalTimeWrappedHourly;

        // Растягиваем разделитель по реальной внутренней ширине карточки
        float width = Math.Max(_activeCardInnerWidth, cfg.DividerWidth);
        Vector2 center = new(line.X + width * 0.5f, line.Y + 8f);
        float shimmer = 0.85f + 0.15f * MathF.Sin(time * 4.5f);

        sb.Draw(
            diamond,
            center,
            null,
            EffectDrawing.Surface(Color.Lerp(Color.Black, cfg.DarkColor, 0.5f), 0.9f),
            0f,
            diamond.Size() * 0.5f,
            new Vector2((width * 1.02f) / diamond.Width, 9f / diamond.Height),
            SpriteEffects.None,
            0f
        );

        sb.Draw(
            diamond,
            center,
            null,
            EffectDrawing.Emission(cfg.PrimaryColor, 0.95f * shimmer),
            0f,
            diamond.Size() * 0.5f,
            new Vector2(width / diamond.Width, 5.5f / diamond.Height),
            SpriteEffects.None,
            0f
        );

        sb.Draw(
            diamond,
            center,
            null,
            EffectDrawing.Emission(cfg.HighlightColor, 0.9f * shimmer),
            0f,
            diamond.Size() * 0.5f,
            new Vector2((width * 0.86f) / diamond.Width, 2.2f / diamond.Height),
            SpriteEffects.None,
            0f
        );

        if (hasCenterDiamond)
        {
            float pulse = 1.0f + 0.16f * MathF.Sin(time * 5.2f);
            float starSpan = 34f * pulse;
            float starThick = 10f * pulse;

            sb.Draw(bloom, center, null, EffectDrawing.Emission(cfg.PrimaryColor, 0.6f),
                0f, bloom.Size() * 0.5f, (26f * pulse) / bloom.Width, SpriteEffects.None, 0f);

            sb.Draw(starRay, center, null, EffectDrawing.Emission(cfg.HighlightColor, 1.0f),
                0f, starRay.Size() * 0.5f, new Vector2(starSpan / starRay.Width, starThick / starRay.Height), SpriteEffects.None, 0f);
            sb.Draw(starRay, center, null, EffectDrawing.Emission(cfg.HighlightColor, 1.0f),
                MathHelper.PiOver2, starRay.Size() * 0.5f, new Vector2(starSpan / starRay.Width, starThick / starRay.Height), SpriteEffects.None, 0f);
        }
    }
}
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Projectiles;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Mechanics;

public sealed class CrimsonAwakeningHUD : ModSystem
{
    private float widgetAlpha;
    private float hpBarExpand;
    private float smoothedHpRatio = 1f;

    public override void PostDrawInterface(SpriteBatch spriteBatch)
    {
        if (Main.dedServ || Main.gameMenu)
            return;

        Player player = Main.LocalPlayer;
        if (player == null || !player.active || player.dead)
        {
            widgetAlpha = 0f;
            hpBarExpand = 0f;
            return;
        }

        var profile = MeleeWeaponProfile.For(player.HeldItem.type);
        var awakenCfg = profile?.Awakening;
        if (awakenCfg == null)
        {
            widgetAlpha = MathHelper.Lerp(widgetAlpha, 0f, 0.2f);
            if (widgetAlpha < 0.01f)
                return;
        }

        var combo = player.GetModPlayer<MeleeComboPlayer>();
        bool isSpinning = player.ownedProjectileCounts[ModContent.ProjectileType<CrimsonAvengerSpin>()] > 0;

        int maxStacks = Math.Max(1, awakenCfg?.HitsRequired ?? 5);
        int currentStacks = Math.Clamp(combo.AwakenHits, 0, maxStacks);
        bool isAwakened = combo.IsAwakened;
        bool onCooldown = combo.IsSpinOnCooldown;

        // Показываем виджет, если есть стаки пробуждения, идёт вихрь или тикает откат ПКМ
        bool shouldShow = awakenCfg != null && (currentStacks > 0 || isSpinning || onCooldown);
        widgetAlpha = MathHelper.Lerp(widgetAlpha, shouldShow ? 1f : 0f, shouldShow ? 0.22f : 0.14f);
        if (widgetAlpha < 0.01f)
            return;

        // Полоска ХП плавно раскрывается только во время вращения (ПКМ)
        hpBarExpand = MathHelper.Lerp(hpBarExpand, isSpinning ? 1f : 0f, isSpinning ? 0.25f : 0.16f);

        float actualHpRatio = Math.Clamp(player.statLife / (float)Math.Max(1, player.statLifeMax2), 0f, 1f);
        smoothedHpRatio = MathHelper.Lerp(smoothedHpRatio, actualHpRatio, 0.35f);

        // Переводим мировую точку над головой персонажа в координаты интерфейса
        Vector2 worldAnchor = player.Top - new Vector2(0f, 38f * player.gravDir);
        if (player.gravDir < 0f)
            worldAnchor = player.Bottom + new Vector2(0f, 38f);

        Vector2 screenPos = Vector2.Transform(worldAnchor - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix);
        screenPos = screenPos.Floor();

        Texture2D pixel = TextureAssets.MagicPixel.Value;
        float pulse = 0.78f + 0.22f * MathF.Sin(Main.GlobalTimeWrappedHourly * 10f);

        string starPath = profile?.ChargeTexture ?? "helluvia01/Content/Assets/CrimsonAvenger/CrimsonStar";

        // === 1. ВЕРХНИЙ ЯРУС: Сегменты Пробуждения (ромбы) ===
        DrawAwakeningPips(spriteBatch, pixel, starPath, screenPos, currentStacks, maxStacks, isAwakened, isSpinning, pulse, widgetAlpha);

        // === 2. ПОЛОСКА ОТКАТА ПКМ ===
        if (onCooldown && !isSpinning)
        {
            DrawCooldownThread(spriteBatch, pixel, starPath, screenPos + new Vector2(0f, 9f), combo.SpinCooldownRatio, widgetAlpha);
        }

        // === 3. НИЖНИЙ ЯРУС: Полоска крови (ХП) во время Spin ===
        if (hpBarExpand > 0.02f)
        {
            Vector2 hpCenter = screenPos + new Vector2(0f, 14f);
            DrawSpinHealthBar(spriteBatch, pixel, hpCenter, player.statLife, player.statLifeMax2,
                actualHpRatio, smoothedHpRatio, hpBarExpand * widgetAlpha, pulse);
        }
    }

    private static void DrawAwakeningPips(SpriteBatch sb, Texture2D pixel, string starPath, Vector2 center,
    int current, int max, bool isAwakened, bool isSpinning, float pulse, float alpha)
    {
        const float spacing = 12f;
        float totalWidth = (max - 1) * spacing;
        float startX = center.X - totalWidth * 0.5f;

        Color borderDark = new Color(18, 2, 5) * alpha;
        Color emptyFill = new Color(42, 10, 16) * (0.75f * alpha);
        Color activeFill = isAwakened
            ? new Color(255, 45, 70) * alpha
            : new Color(195, 18, 38) * alpha;

        Texture2D? starTex = (isAwakened || isSpinning) ? EffectDrawing.Texture(starPath).Value : null;
        Vector2 starOrigin = starTex != null ? starTex.Size() * 0.5f : Vector2.Zero;

        for (int i = 0; i < max; i++)
        {
            bool filled = i < current;
            float bobY = (isAwakened && filled) ? MathF.Sin(Main.GlobalTimeWrappedHourly * 8f + i * 0.7f) * 1.2f : 0f;
            Vector2 pipPos = new(startX + i * spacing, center.Y + bobY);

            // Внешняя тёмная окантовка ромба
            float outerSize = filled ? (isAwakened ? 8.5f : 7.5f) : 6.5f;
            sb.Draw(pixel, pipPos, new Rectangle(0, 0, 1, 1), borderDark,
                MathHelper.PiOver4, new Vector2(0.5f), outerSize, SpriteEffects.None, 0f);

            // Внутреннее заполнение
            float innerSize = filled ? (isAwakened ? 5.8f : 4.8f) : 4.0f;
            sb.Draw(pixel, pipPos, new Rectangle(0, 0, 1, 1), filled ? activeFill : emptyFill,
                MathHelper.PiOver4, new Vector2(0.5f), innerSize, SpriteEffects.None, 0f);

            // Сияющий CrimsonStar в центре каждого заряженного ромба при Пробуждении
            if (filled && starTex != null)
            {
                float pipPulse = 0.88f + 0.12f * MathF.Sin(Main.GlobalTimeWrappedHourly * 12f + i * 0.9f);
                float baseSize = isAwakened ? 10.5f : 7.5f;
                float starScale = (baseSize * pipPulse) / starTex.Width;
                float starRot = Main.GlobalTimeWrappedHourly * 1.6f + i * 0.35f;

                sb.Draw(starTex, pipPos, null, new Color(235, 30, 55, 0) * alpha,
                    starRot, starOrigin, starScale * 1.25f, SpriteEffects.None, 0f);
                sb.Draw(starTex, pipPos, null, new Color(255, 220, 225, 0) * alpha,
                    starRot, starOrigin, starScale * 0.72f, SpriteEffects.None, 0f);
            }
        }
    }

    private static void DrawCooldownThread(SpriteBatch sb, Texture2D pixel, string starPath,
    Vector2 center, float remainingRatio, float alpha)
    {
        const int width = 54;
        const int height = 3; 
        Rectangle bg = new((int)(center.X - width * 0.5f), (int)center.Y, width, height);

        // Тёмная подложка с лёгкой окантовкой
        sb.Draw(pixel, new Rectangle(bg.X - 1, bg.Y - 1, bg.Width + 2, bg.Height + 2), new Color(14, 2, 4) * (0.9f * alpha));
        sb.Draw(pixel, bg, new Color(36, 6, 12) * (0.85f * alpha));

        float chargeProgress = Math.Clamp(1f - remainingRatio, 0f, 1f);
        int fillW = (int)MathF.Round(width * chargeProgress);
        if (fillW > 0)
        {
            Rectangle fg = new(bg.X, bg.Y, fillW, height);
            sb.Draw(pixel, fg, new Color(210, 24, 46) * alpha);

            // Тонкий верхний блик для объёма полоски
            sb.Draw(pixel, new Rectangle(bg.X, bg.Y, fillW, 1), new Color(255, 130, 145) * (0.5f * alpha));

            // Маленький CrimsonStar на переднем крае заполнения
            Texture2D starTex = EffectDrawing.Texture(starPath).Value;
            Vector2 starPos = new(bg.X + fillW, bg.Y + height * 0.5f);
            Vector2 origin = starTex.Size() * 0.5f;

            float pulse = 0.88f + 0.12f * MathF.Sin(Main.GlobalTimeWrappedHourly * 14f);
            float targetSize = 11f * pulse; // Итоговый размер звезды в пикселях
            float starScale = targetSize / starTex.Width;
            float rot = Main.GlobalTimeWrappedHourly * 2.5f;

            // В AlphaBlend цвет с A = 0 рисуется аддитивно (как свечение)
            sb.Draw(starTex, starPos, null, new Color(235, 30, 55, 0) * alpha,
                rot, origin, starScale * 1.25f, SpriteEffects.None, 0f);
            sb.Draw(starTex, starPos, null, new Color(255, 220, 225, 0) * alpha,
                rot, origin, starScale * 0.75f, SpriteEffects.None, 0f);
        }
    }

    private static void DrawSpinHealthBar(SpriteBatch sb, Texture2D pixel, Vector2 center,
        int currentHp, int maxHp, float actualRatio, float smoothRatio, float alpha, float pulse)
    {
        int fullWidth = 62;
        int width = Math.Max(4, (int)MathF.Round(fullWidth * MathHelper.Clamp(alpha, 0f, 1f)));
        int height = 6;

        // Лёгкая дрожь полоски при критически низком ХП (< 30%)
        Vector2 shake = Vector2.Zero;
        if (actualRatio < 0.30f)
        {
            float intensity = (1f - actualRatio / 0.30f) * 1.6f;
            shake = new Vector2(Main.rand.NextFloat(-intensity, intensity), Main.rand.NextFloat(-intensity, intensity));
        }

        Vector2 pos = center + shake;
        Rectangle outer = new((int)(pos.X - width * 0.5f) - 1, (int)pos.Y - 1, width + 2, height + 2);
        Rectangle inner = new(outer.X + 1, outer.Y + 1, width, height);

        // Тёмная подложка
        sb.Draw(pixel, outer, new Color(16, 2, 5) * (0.92f * alpha));
        sb.Draw(pixel, inner, new Color(45, 8, 14) * (0.85f * alpha));

        // Шлейф недавно потерянного ХП (светло-розовый/белый откат)
        int trailW = (int)MathF.Round(width * Math.Max(actualRatio, smoothRatio));
        if (trailW > 0)
        {
            sb.Draw(pixel, new Rectangle(inner.X, inner.Y, trailW, height),
                new Color(255, 175, 185) * (0.75f * alpha));
        }

        // Основная полоска текущего ХП с цветовой индикацией опасности
        int hpW = (int)MathF.Round(width * actualRatio);
        if (hpW > 0)
        {
            Color hpColor = actualRatio switch
            {
                < 0.25f => Color.Lerp(new Color(235, 20, 40), new Color(255, 220, 225), pulse),
                < 0.50f => new Color(235, 65, 35),
                _ => new Color(205, 18, 42)
            };

            sb.Draw(pixel, new Rectangle(inner.X, inner.Y, hpW, height), hpColor * alpha);

            // Тонкий верхний блик для объёма полоски
            sb.Draw(pixel, new Rectangle(inner.X, inner.Y, hpW, 1), new Color(255, 150, 165) * (0.55f * alpha));
        }

        // Компактное число текущего ХП прямо под полоской
        if (alpha > 0.65f)
        {
            string hpText = $"{Math.Max(0, currentHp)}";
            DynamicSpriteFont font = FontAssets.MouseText.Value;
            const float textScale = 0.68f;
            Vector2 textSize = font.MeasureString(hpText) * textScale;
            Vector2 textPos = new(pos.X - textSize.X * 0.5f, inner.Bottom + 2f);

            Color textColor = actualRatio < 0.25f
                ? new Color(255, 120, 135) * alpha
                : new Color(240, 215, 220) * alpha;

            Utils.DrawBorderStringFourWay(sb, font, hpText, textPos.X, textPos.Y,
                textColor, new Color(18, 2, 5) * alpha, Vector2.Zero, textScale);
        }
    }
}
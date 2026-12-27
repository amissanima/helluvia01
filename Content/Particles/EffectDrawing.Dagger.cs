#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public static readonly ParticleSystemStyle SanguineCrimsonNeedleParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(18, 2, 8),
        MainColor = new Color(238, 22, 54),
        CoreColor = new Color(255, 240, 244),
        Lifetime = 16,
        Drag = 0.90f,
        StretchBySpeed = 5.6f
    };

    public static readonly ParticleSystemStyle SanguineWhiteStarParticle = new()
    {
        Shape = ParticleShape.StarShard,
        DarkColor = new Color(36, 4, 14),
        MainColor = new Color(255, 58, 92),
        CoreColor = Color.White,
        AlignToVelocity = false,
        AngularVelocity = 0.22f,
        BloomHalo = true,
        Lifetime = 20,
        Drag = 0.91f
    };

    public static readonly ParticleSystemStyle SanguineShadowWispParticle = new()
    {
        Shape = ParticleShape.Orb,
        DarkColor = new Color(6, 2, 8),
        MainColor = new Color(138, 10, 32),
        CoreColor = new Color(255, 192, 206),
        BloomHalo = false,
        Lifetime = 18,
        Drag = 0.92f
    };

    /// <summary>
    /// Рисует проработанную оккультную печать (новая текстура CelestialOccultSeal 512x512)
    /// с тёмной подложкой, основным свечением и пульсирующим белым ядром в точке попадания кинжала.
    /// </summary>
    public static void DrawOccultPentagram(
        SpriteBatch sb,
        Vector2 worldCenter,
        float radiusPx,
        float rotation,
        Color darkColor,
        Color primaryColor,
        Color coreColor,
        float opacity = 1f,
        float pulse01 = 0f)
    {
        if (Main.dedServ || opacity <= 0.01f || radiusPx <= 4f)
            return;

        Vector2 centerScreen = worldCenter - Main.screenPosition;
        float r = radiusPx * (1f + 0.14f * pulse01);
        float diam = r * 2.25f;

        Texture2D seal = GetMagicSeal(MagicSealStyle.SeraphicPentagram);
        Texture2D bloom = SoftBloomCircle;
        Vector2 sealOrig = seal.Size() * 0.5f;
        Vector2 bloomOrig = bloom.Size() * 0.5f;

        // 1. Тёмная оккультная подложка (чтобы филигрань печати читалась даже на ярком фоне!)
        sb.Draw(bloom, centerScreen, null, Surface(darkColor, 0.62f * opacity), 0f, bloomOrig, (diam * 1.05f) / bloom.Width, SpriteEffects.None, 0f);

        // 2. Внешняя детализированная печать CelestialOccultSeal + встречное внутреннее эхо
        float baseScale = diam / seal.Width;
        sb.Draw(seal, centerScreen, null, Surface(darkColor, 0.72f * opacity), rotation, sealOrig, baseScale * 1.03f, SpriteEffects.None, 0f);
        sb.Draw(seal, centerScreen, null, Emission(primaryColor, (0.96f + 0.28f * pulse01) * opacity), rotation, sealOrig, baseScale, SpriteEffects.None, 0f);
        sb.Draw(seal, centerScreen, null, Emission(coreColor, (0.58f + 0.34f * pulse01) * opacity), -rotation * 0.65f, sealOrig, baseScale * 0.62f, SpriteEffects.None, 0f);

        // 3. Острый крест-блик в центре печати при тике урона
        if (pulse01 > 0.05f)
        {
            Texture2D star = PointedStarRay;
            Vector2 sOrig = star.Size() * 0.5f;
            float sLen = r * (0.95f + 0.45f * pulse01);
            sb.Draw(star, centerScreen, null, Emission(coreColor, 0.85f * pulse01 * opacity), rotation, sOrig, new Vector2(sLen / star.Width, 3.0f / star.Height), SpriteEffects.None, 0f);
            sb.Draw(star, centerScreen, null, Emission(primaryColor, 0.85f * pulse01 * opacity), rotation + MathHelper.PiOver2, sOrig, new Vector2(sLen / star.Width, 3.0f / star.Height), SpriteEffects.None, 0f);
        }
    }

    public static void DrawShadowWraithAfterimage(
        SpriteBatch sb,
        Vector2 worldCenter,
        float moveAngle,
        Color darkColor,
        Color primaryColor,
        Color coreColor,
        float opacity = 1f)
    {
        if (Main.dedServ || opacity <= 0.01f)
            return;

        Vector2 screen = worldCenter - Main.screenPosition;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D bloom = SoftBloomCircle;
        Vector2 dOrig = diamond.Size() * 0.5f;
        Vector2 bOrig = bloom.Size() * 0.5f;

        sb.Draw(bloom, screen, null, Surface(darkColor, 0.78f * opacity), 0f, bOrig, 64f / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(diamond, screen, null, Surface(darkColor, 0.92f * opacity), moveAngle, dOrig, new Vector2(118f / diamond.Width, 34f / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, screen, null, Emission(primaryColor, 0.88f * opacity), moveAngle, dOrig, new Vector2(104f / diamond.Width, 18f / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, screen, null, Emission(coreColor, 0.94f * opacity), moveAngle, dOrig, new Vector2(78f / diamond.Width, 6.5f / diamond.Height), SpriteEffects.None, 0f);
    }
}

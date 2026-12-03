using System;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Projectiles;

public class CrescentEndFlash : ModProjectile
{
    public override string Texture => "Terraria/Images/Projectile_0";

    private int Timer
    {
        get => (int)Projectile.ai[1];
        set => Projectile.ai[1] = value;
    }

    public override void SetDefaults()
    {
        Projectile.width = 4;
        Projectile.height = 4;
        Projectile.friendly = false;
        Projectile.hostile = false;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 60;
    }

    public override void AI()
    {
        var cfg = MeleeWeaponProfile.For((int)Projectile.ai[0])?.Crescent?.DeathFlash;
        if (cfg == null)
        {
            Projectile.Kill();
            return;
        }

        int duration = Math.Max(4, cfg.Duration);
        if (Timer == 0)
            Projectile.timeLeft = duration + 2;

        Timer++;
        Projectile.rotation += cfg.RotationSpeed;

        if (Timer > duration)
            Projectile.Kill();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        var cfg = MeleeWeaponProfile.For((int)Projectile.ai[0])?.Crescent?.DeathFlash;
        if (cfg == null || string.IsNullOrEmpty(cfg.Texture))
            return false;

        int duration = Math.Max(4, cfg.Duration);
        float progress = MathHelper.Clamp(Timer / (float)duration, 0f, 1f);

        // Фаза 1 (0..0.28): появляется маленьким и резко раскрывается (Cubic Ease-Out)
        float growT = MathHelper.Clamp(progress / 0.28f, 0f, 1f);
        float easeGrow = 1f - MathF.Pow(1f - growT, 3f);

        // Фаза 2 (0.28..1.0): плавно затухает (fadeOut)
        float fadeT = MathHelper.Clamp((progress - 0.28f) / 0.72f, 0f, 1f);
        float alpha = (1f - fadeT * fadeT) * cfg.Opacity;

        Texture2D tex = EffectDrawing.Texture(cfg.Texture).Value;
        Vector2 drawPos = Projectile.Center - Main.screenPosition;
        Vector2 origin = tex.Size() * 0.5f;

        // Нормализация под размер текстуры (~110 px на пике при Scale = 1.0f)
        float targetSize = (14f + 96f * easeGrow) * cfg.Scale;
        float unit = targetSize / tex.Width;

        Color dark = cfg.DarkColor ?? new Color(35, 3, 8);
        Color main = cfg.Color ?? new Color(205, 18, 40);
        Color core = cfg.CoreColor ?? new Color(255, 195, 205);

        // 1. Тёмная багрово-чёрная подложка (читается даже ярким днём)
        Main.EntitySpriteDraw(tex, drawPos, null, EffectDrawing.Surface(dark, 0.90f * alpha),
            Projectile.rotation, origin, unit * 1.12f, SpriteEffects.None);

        // 2. Основное насыщенное свечение
        Main.EntitySpriteDraw(tex, drawPos, null, EffectDrawing.Emission(main, 0.95f * alpha),
            Projectile.rotation, origin, unit, SpriteEffects.None);

        // 3. Яркая сердцевина
        float coreAlpha = alpha * (1f - fadeT * 0.45f);
        Main.EntitySpriteDraw(tex, drawPos, null, EffectDrawing.Emission(core, 0.85f * coreAlpha),
            Projectile.rotation, origin, unit * 0.52f, SpriteEffects.None);

        return false;
    }
}
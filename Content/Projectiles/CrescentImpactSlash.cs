using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Projectiles;

public sealed class CrescentImpactSlash : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    private int ItemType => (int)Projectile.ai[0];
    private int TargetNpcIndex => (int)Projectile.ai[1];
    private ref float SlashLength => ref Projectile.ai[2];

    private Vector2 localOffset;
    private bool initialized;

    public override void SetDefaults()
    {
        Projectile.width = 4;
        Projectile.height = 4;
        Projectile.friendly = false;
        Projectile.hostile = false;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
    }

    public override void AI()
    {
        var cfg = MeleeWeaponProfile.For(ItemType)?.Crescent?.ImpactSlash;
        if (cfg == null || string.IsNullOrEmpty(cfg.Texture))
        {
            Projectile.Kill();
            return;
        }

        int duration = Math.Max(6, cfg.Duration);
        if (!initialized)
        {
            initialized = true;
            Projectile.timeLeft = duration;

            if (TargetNpcIndex >= 0 && TargetNpcIndex < Main.maxNPCs && Main.npc[TargetNpcIndex].active)
                localOffset = Projectile.Center - Main.npc[TargetNpcIndex].Center;
        }

        if (TargetNpcIndex >= 0 && TargetNpcIndex < Main.maxNPCs && Main.npc[TargetNpcIndex].active)
            Projectile.Center = Main.npc[TargetNpcIndex].Center + localOffset;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        var cfg = MeleeWeaponProfile.For(ItemType)?.Crescent?.ImpactSlash;
        if (cfg == null || string.IsNullOrEmpty(cfg.Texture))
            return false;

        int duration = Math.Max(6, cfg.Duration);
        float progress = 1f - MathHelper.Clamp(Projectile.timeLeft / (float)duration, 0f, 1f);

        // 1. Голова разреза стремительно прорезает цель (0.0 -> 0.50)
        float headT = MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp(progress / 0.50f, 0f, 1f));
        // 2. Хвост срывается следом и в конце догоняет голову (0.26 -> 1.0)
        float tailT = MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp((progress - 0.26f) / 0.74f, 0f, 1f));

        float spanRatio = headT - tailT;
        if (spanRatio <= 0.005f)
            return false;

        // Ширина раскрывается на пике прорезания и сжимается в нить при закрытии
        float widthEnvelope = MathF.Sin(MathHelper.Pi * MathF.Pow(progress, 0.85f));
        float currentWidth = cfg.Width * widthEnvelope;
        if (currentWidth <= 0.2f)
            return false;

        Texture2D tex = EffectDrawing.Texture(cfg.Texture).Value;
        float totalLen = SlashLength > 1f ? SlashLength : cfg.Length;
        float currentLen = totalLen * spanRatio;

        Vector2 dir = Projectile.rotation.ToRotationVector2();
        Vector2 startPoint = Projectile.Center - dir * (totalLen * 0.5f);
        Vector2 tailWorld = startPoint + dir * (totalLen * tailT);
        Vector2 drawPos = tailWorld - Main.screenPosition;

        // Левый край PNG привязан к хвосту (X = 0), центр по вертикали (Y = Height * 0.5)
        Vector2 origin = new(0f, tex.Height * 0.5f);
        Vector2 baseScale = new(currentLen / tex.Width, currentWidth / tex.Height);

        float fade = MathHelper.Clamp(widthEnvelope * 1.35f, 0f, 1f);
        Color mainColor = EffectDrawing.Surface(Color.White, 0.96f * fade);
        Color glowColor = EffectDrawing.Emission(cfg.Color ?? new Color(220, 20, 45), 0.65f * fade);

        // 1. Основной цветной спрайт с тёмной каймой
        Main.EntitySpriteDraw(tex, drawPos, null, mainColor,
            Projectile.rotation, origin, baseScale, SpriteEffects.None, 0f);

        // 2. Аддитивное алое свечение поверх сердцевины
        Main.EntitySpriteDraw(tex, drawPos, null, glowColor,
            Projectile.rotation, origin, baseScale * new Vector2(0.98f, 0.85f), SpriteEffects.None, 0f);

        return false;
    }
}
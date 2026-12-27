#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public static readonly ParticleSystemStyle VoltaicPinkNeedleParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(22, 8, 36),
        MainColor = new Color(255, 62, 168),
        CoreColor = new Color(255, 240, 250),
        Lifetime = 16,
        Drag = 0.90f,
        StretchBySpeed = 5.6f
    };

    public static readonly ParticleSystemStyle VoltaicPinkStarParticle = new()
    {
        Shape = ParticleShape.StarShard,
        DarkColor = new Color(30, 8, 44),
        MainColor = new Color(255, 92, 198),
        CoreColor = new Color(255, 246, 252),
        AlignToVelocity = false,
        AngularVelocity = 0.22f,
        BloomHalo = true,
        Lifetime = 20,
        Drag = 0.91f
    };

    public static readonly ParticleSystemStyle SkyforgedWindNeedleParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(18, 38, 66),
        MainColor = new Color(76, 226, 255),
        CoreColor = new Color(245, 253, 255),
        Lifetime = 14,
        Drag = 0.90f,
        StretchBySpeed = 6.0f
    };

    public static readonly ParticleSystemStyle SkyforgedGoldSparkParticle = new()
    {
        Shape = ParticleShape.StarShard,
        DarkColor = new Color(56, 36, 12),
        MainColor = new Color(255, 214, 102),
        CoreColor = Color.White,
        AlignToVelocity = false,
        AngularVelocity = 0.24f,
        BloomHalo = true,
        Lifetime = 18,
        Drag = 0.91f
    };

    /// <summary>
    /// Читает 8-стороннее направление WASD игрока (если клавиши движения не нажаты — возвращает fallbackDir).
    /// Переиспользуется всеми оружиями с WASD-блинками и WASD-рывка́ми (VoltaicJellyspear, SkyforgedRapier и т.д.).
    /// </summary>
    public static Vector2 ResolvePlayerWasdDirection(Player player, Vector2 fallbackDir)
    {
        float x = (player.controlRight ? 1f : 0f) - (player.controlLeft ? 1f : 0f);
        float y = (player.controlDown ? 1f : 0f) - (player.controlUp ? 1f : 0f);
        if (x != 0f || y != 0f)
            return Vector2.Normalize(new Vector2(x, y));

        return fallbackDir.SafeNormalize(new Vector2(player.direction, 0f));
    }
}

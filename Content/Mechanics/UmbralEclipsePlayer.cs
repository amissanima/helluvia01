#nullable enable
using System;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Хранит временную уязвимость игрока (+до 23% получаемого урона), пока он поддерживает ПКМ-меч Umbral Eclipse.
/// Сбрасывается автоматически в ResetEffects() каждый тик.
/// </summary>
public sealed class UmbralEclipsePlayer : ModPlayer
{
    public float IncomingDamagePenalty;

    public void ApplyChannelVulnerability(float ratio)
    {
        IncomingDamagePenalty = MathF.Max(IncomingDamagePenalty, Math.Clamp(ratio, 0f, 0.50f));
    }

    public override void ResetEffects()
    {
        IncomingDamagePenalty = 0f;
    }

    public override void UpdateDead()
    {
        IncomingDamagePenalty = 0f;
    }

    public override void ModifyHurt(ref Player.HurtModifiers modifiers)
    {
        if (IncomingDamagePenalty > 0.001f)
            modifiers.FinalDamage *= (1f + IncomingDamagePenalty);
    }
}

#nullable enable
using System;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Помечает вражеский снаряд, пролетевший сквозь лунного мотылька арбалета Matins:
/// мотылёк жертвует собой, а этот снаряд наносит игроку на 15% меньше урона!
/// </summary>
public sealed class MatinsWeakenedProjectile : GlobalProjectile
{
    public override bool InstancePerEntity => true;

    public bool IsWeakenedByMoth { get; private set; }
    private float _damageReductionRatio = 0.15f;

    public bool TryWeaken(float reductionRatio)
    {
        if (IsWeakenedByMoth)
            return false;
        IsWeakenedByMoth = true;
        _damageReductionRatio = Math.Clamp(reductionRatio, 0.05f, 0.50f);
        return true;
    }

    public override void ModifyHitPlayer(Projectile projectile, Player target, ref Player.HurtModifiers modifiers)
    {
        if (IsWeakenedByMoth)
            modifiers.FinalDamage *= 1f - _damageReductionRatio; // -15% урона!
    }
}

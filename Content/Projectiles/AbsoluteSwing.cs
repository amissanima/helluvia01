using System;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Projectiles;

public sealed class AbsoluteSwing : BladeSwing
{
    public override string Name => nameof(AbsoluteSwing);

    protected override void DrawBlade(Color lightColor)
    {
        float cutPulse = MathF.Sin(MathHelper.Clamp((Progress - Move.Start) / (Move.End - Move.Start), 0f, 1f) * MathHelper.Pi);
        float opening = Stroke switch
        {
            0 => 0.18f * cutPulse,
            1 => 0.48f * cutPulse,
            _ => AbsoluteArt.Ramp(Progress, .18f, .48f) * (1f - AbsoluteArt.Ramp(Progress, .82f, 1f))
        };

        AbsoluteArt.Blade(Projectile.Center, Projectile.rotation, Projectile.scale,
            (float)Main.GameUpdateCount, opening, flip: Handedness < 0);
    }

    protected override void OnAction()
    {
        if (Projectile.owner != Main.myPlayer) return;
        Vector2 center = Owner.MountedCenter;
        if (Stroke == 1)
            center += AimAngle.ToRotationVector2() * EdgeLength * .82f;
        Projectile.NewProjectile(Projectile.GetSource_FromThis(), center, Vector2.Zero,
            ModContent.ProjectileType<AbsoluteAfterstroke>(),
            Projectile.damage, Projectile.knockBack, Projectile.owner, Stroke, AimAngle, Handedness);
    }
}
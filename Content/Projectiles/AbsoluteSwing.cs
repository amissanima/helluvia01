using System;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Projectiles;

public sealed class AbsoluteSwing : BladeSwing
{
    public override string Name => nameof(AbsoluteSwing);
    private float? entryAngle;
    public override void AI()
    {
        var pose = Owner.GetModPlayer<AbsolutePresence>();
        entryAngle ??= pose.BladeAngle;
        base.AI();
        if (Projectile.active)
            pose.RememberSwing(Projectile.rotation, Projectile.scale, Profile.ComboWindowTicks ?? 24);
    }

    protected override float AngleAt(float t)
    {
        if (t >= Move.Start) return base.AngleAt(t);
        float drawn = base.AngleAt(Move.Start);
        return drawn + MathHelper.WrapAngle(entryAngle.GetValueOrDefault() - drawn) *
            (1 - AbsoluteArt.Ramp(t, 0, Move.Start));
    }
    protected override void DrawBlade(Color lightColor)
    {
        float opening = Stroke == 2 ? AbsoluteArt.Ramp(Progress, .22f, .53f) * (1 - AbsoluteArt.Ramp(Progress,.84f,1)) :
            (Stroke + 1) * .22f * MathF.Sin(Progress * MathHelper.Pi);
        AbsoluteArt.Blade(Projectile.Center, Projectile.rotation, Projectile.scale,
            (float)Main.GameUpdateCount, opening);
    }

    protected override void DrawBehindBlade()
    {
        // The rift carries the second stroke's silhouette. Give its opening the full beat.
        float glow = AbsoluteArt.Ramp(Progress, Move.Start, Move.Start + .08f) *
            (1 - AbsoluteArt.Ramp(Progress, Move.End - .08f, Move.End + .12f));
        Vector2 blade = Projectile.rotation.ToRotationVector2();
        AbsoluteArt.Glow(Projectile.Center + blade * EdgeLength * .62f,
            new Vector2(EdgeLength * 1.2f, 45 * Projectile.scale), Projectile.rotation, .48f * glow);
        if (Stroke != 2)
        {
            base.DrawBehindBlade();
            return;
        }
        float sweep = AbsoluteArt.Ramp(Progress, Move.Start, Move.End);
        float arc = AbsoluteArt.Ramp(Progress, Move.Start, Move.Start + .13f) *
            (1 - AbsoluteArt.Ramp(Progress, .52f, .73f));
        if (arc <= 0) return;
        Vector2 center = Owner.MountedCenter + AimAngle.ToRotationVector2() * (28f + 34f * sweep);
        float rot = AimAngle + MathHelper.Lerp(.62f,-.34f,sweep) * Handedness;
        Vector2 size = new Vector2(145 + 100*sweep, 58 + 95*sweep) * Projectile.scale;
        AbsoluteArt.Draw("Slash/Exclusive/Outer", center, size * 1.045f, rot - .018f * Handedness, AbsoluteArt.Gold, arc, emission: true);
        AbsoluteArt.Draw("Slash/Exclusive/Middle", center, size * 1.01f, rot, new(226,210,255), arc);
        AbsoluteArt.Draw("Slash/Exclusive/Core", center, size, rot, Color.White, arc);
    }

    protected override void OnAction()
    {
        if (Projectile.owner != Main.myPlayer) return;
        Vector2 center = Owner.MountedCenter;
        if (Stroke == 1)
            center += AimAngle.ToRotationVector2() * EdgeLength * .82f;
        Projectile.NewProjectile(Projectile.GetSource_FromThis(), center, Vector2.Zero, ModContent.ProjectileType<AbsoluteAfterstroke>(),
            Projectile.damage, Projectile.knockBack, Projectile.owner, Stroke, AimAngle, Handedness);
    }
}

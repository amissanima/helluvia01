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
        {
            pose.RememberSwing(Projectile.rotation, Projectile.scale, Profile.ComboWindowTicks ?? 24);
            pose.Wings = Stroke == 2 ? AbsoluteArt.Ramp(Progress, .15f, .48f) *
                (1 - AbsoluteArt.Ramp(Progress, .69f, .98f)) : 0;
        }
    }
    private float Extension => AbsoluteArt.Ramp(Progress, Move.Start, .49f) *
        (1 - AbsoluteArt.Ramp(Progress, .56f, .85f));
    protected override Player.CompositeArmStretchAmount ArmStretch => Stroke != 1 || Extension > .64f
        ? Player.CompositeArmStretchAmount.Full : Extension > .25f
        ? Player.CompositeArmStretchAmount.ThreeQuarters : Player.CompositeArmStretchAmount.Quarter;

    protected override Vector2 HandAt(float angle)
    {
        Vector2 hand = base.HandAt(angle);
        if (Stroke != 1) return hand;
        float drawBack = AbsoluteArt.Ramp(Progress, 0, Move.Start) * (1 - AbsoluteArt.Ramp(Progress, .56f, .9f));
        return hand + angle.ToRotationVector2() * (5 * Extension - 19 * drawBack * (1 - Extension)) * Projectile.scale;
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
        if (Stroke != 1 && glow > 0)
        {
            for (int i = 1; i <= 4; i++)
            {
                float t = Math.Clamp(Progress - i * .022f, Move.Start, Move.End);
                float angle = AngleAt(t);
                AbsoluteArt.Glow(HandAt(angle) + angle.ToRotationVector2() * EdgeLength * .92f,
                    new Vector2(37, 61) * Projectile.scale, angle, glow * (.25f - .035f * i));
            }
        }
        if (Stroke == 1 || Progress <= Move.Start) return;
        float phase = 2 * AbsoluteArt.Ramp(Progress, Move.Start, Move.End - .035f)
            + AbsoluteArt.Ramp(Progress, Move.End - .035f, Move.End + .12f);
        int frame = (int)phase;
        DrawSlashFrame(frame, 1 - (phase - frame));
        if (frame < 3) DrawSlashFrame(frame + 1, phase - frame);
    }

    private static readonly string[] SlashFrames = { "swing_01_start", "swing_02_extend", "swing_03_peak", "swing_04_fade" };

    private void DrawSlashFrame(int frame, float weight)
    {
        if (weight <= .001f) return;
        var texture = EffectDrawing.Texture(AbsoluteArt.Root + "Slash/" + SlashFrames[frame]).Value;
        float offset = frame is 0 or 2 ? 76 : 0;
        DrawArc(texture, new Vector2(166 + offset, 120), new Vector2(154 + offset, 411),
            407, 0, 1, .58f * weight, Color.White, emission: true);
    }

    protected override void OnAction()
    {
        if (Projectile.owner != Main.myPlayer) return;
        Vector2 center = Stroke == 1 ? Projectile.Center + AimAngle.ToRotationVector2() * EdgeLength * .88f :
            Owner.MountedCenter + AimAngle.ToRotationVector2() * 52;
        Projectile.NewProjectile(Projectile.GetSource_FromThis(), center, Vector2.Zero, ModContent.ProjectileType<AbsoluteAfterstroke>(),
            Projectile.damage, Projectile.knockBack, Projectile.owner, Stroke, AimAngle, Handedness);
    }
}

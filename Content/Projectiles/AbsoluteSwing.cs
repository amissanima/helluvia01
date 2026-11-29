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
    private readonly Vector2[] eyePositions = new Vector2[3];
    public override void AI()
    {
        var pose = Owner.GetModPlayer<AbsolutePresence>();
        entryAngle ??= pose.BladeAngle;
        base.AI();
        if (Projectile.active)
        {
            pose.RememberSwing(Projectile.rotation, Projectile.scale, Profile.ComboWindowTicks ?? 24);
            if (Stroke == 2)
                pose.Wings = AbsoluteArt.Ramp(Progress, .08f, .52f);
        }
    }
    protected override void UpdateEffects()
    {
        base.UpdateEffects();
        if (!Cutting || Stroke == 1) return;
        for (int i = 0; i < eyePositions.Length; i++)
        {
            float t = EyeStart(i);
            if (PreviousProgress >= t || Progress < t) continue;
            float angle = AngleAt(t);
            eyePositions[i] = HandAt(angle) + angle.ToRotationVector2() * EdgeLength * .89f;
        }
        for (int i = 0; i < 4; i++)
        {
            float t = MathHelper.Lerp(Move.Start, Move.End, (i + .5f) / 4);
            if (PreviousProgress >= t || Progress < t) continue;
            float angle = AngleAt(t);
            Vector2 radial = angle.ToRotationVector2();
            Vector2 tangent = new Vector2(-radial.Y, radial.X) * Math.Sign(AngleAt(Move.End) - AngleAt(Move.Start));
            BladeParticles.SwingFeather(HandAt(angle) + radial * EdgeLength * (.80f + .04f * i), tangent, i);
        }
    }
    private float EyeStart(int i) => MathHelper.Lerp(Move.Start, Move.End, .18f + i * .28f);

    private void DrawEyes()
    {
        for (int i = 0; i < eyePositions.Length; i++)
        {
            float age = Progress - EyeStart(i);
            if (age <= 0 || age >= .34f) continue;
            float opacity = AbsoluteArt.Ramp(age, 0, .04f) * (1 - AbsoluteArt.Ramp(age, .24f, .34f));
            float blink = 1 - AbsoluteArt.Ramp(age, .08f, .15f) + AbsoluteArt.Ramp(age, .15f, .22f);
            float tilt = .22f * MathF.Sin(AngleAt(EyeStart(i)));
            AbsoluteArt.Draw(AbsoluteArt.Eyes[(int)MathF.Round(blink * 5)], eyePositions[i], new(34, 23),
                tilt, AbsoluteArt.Ivory, opacity);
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
        DrawEyes();
        float spacing = (Move.End - Move.Start) * .13f;
        float fade = 1 - AbsoluteArt.Ramp(Progress, Move.End, Move.End + .17f);
        if (fade <= 0) return;
        for (int i = SlashLayers.Length - 1; i >= 0; i--)
        {
            float lag = i * spacing;
            if (Progress <= Move.Start + lag) continue;
            var layer = SlashLayers[i];
            var texture = EffectDrawing.Texture(layer.Path).Value;
            DrawArc(texture, new Vector2(166 + layer.Offset, 120), new Vector2(154 + layer.Offset, 411),
                407, lag, 1, layer.Opacity * fade, Color.White, emission: true);
        }
    }

    private const string SlashPath = AbsoluteArt.Root + "Slash/";
    private static readonly (string Path, float Offset, float Opacity)[] SlashLayers = {
        (SlashPath + "swing_01_start", 76, .52f),
        (SlashPath + "swing_02_extend", 0, .30f),
        (SlashPath + "swing_03_peak", 76, .17f),
        (SlashPath + "swing_04_fade", 0, .085f)
    };

    protected override void OnAction()
    {
        if (Projectile.owner != Main.myPlayer) return;
        Vector2 center = Stroke == 1 ? Projectile.Center + AimAngle.ToRotationVector2() * EdgeLength * .88f :
            Owner.MountedCenter + AimAngle.ToRotationVector2() * 52;
        Projectile.NewProjectile(Projectile.GetSource_FromThis(), center, Vector2.Zero, ModContent.ProjectileType<AbsoluteAfterstroke>(),
            Projectile.damage, Projectile.knockBack, Projectile.owner, Stroke, AimAngle, Handedness);
    }
}

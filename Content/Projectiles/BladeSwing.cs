using System;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Projectiles;

public class BladeSwing : MeleeSwingProjectile, ITrailProjectile
{
    // Preserve the registered projectile ID used by existing content and scenarios.
    public override string Name => "SakuraSwing";

    private Vector2[] tipHistory;
    private int tipCount;
    private float tipOpacity;

    private TrailSettings? ActiveTrail => Move.TipTrail ?? Profile.TipTrail;
    public TrailSettings TrailSettings => tipCount >= 2 && ActiveTrail is { } trail
        ? trail with { Opacity = (trail.Opacity ?? 1f) * tipOpacity } : default;
    public ReadOnlyMemory<Vector2>? TrailPoints => tipHistory.AsMemory(0, tipCount);

    private void UpdateTipTrail(in TrailSettings trail)
    {
        if (!Cutting)
        {
            tipOpacity = 1f - MathHelper.Clamp((Progress - Move.End) / .16f, 0f, 1f);
            if (tipOpacity == 0f) tipCount = 0;
            return;
        }

        tipOpacity = 1f;
        tipHistory ??= new Vector2[48];
        float start = Math.Max(PreviousProgress, Move.Start);
        float end = Math.Min(Progress, Move.End);
        float startAngle = AngleAt(start);
        Vector2 startTip = HandAt(startAngle) + startAngle.ToRotationVector2() * EdgeLength;
        if (tipCount == 0 || Vector2.DistanceSquared(tipHistory[0], startTip) > trail.MaxLength * trail.MaxLength)
        {
            tipHistory[0] = startTip;
            tipCount = 1;
        }

        // Subsample a fast cut so a short animation still produces a curved ribbon.
        int steps = Math.Clamp((int)MathF.Ceiling(MathF.Abs(AngleAt(end) - startAngle) / .12f), 1, tipHistory.Length - 1);
        int keep = Math.Min(tipCount, tipHistory.Length - steps);
        Array.Copy(tipHistory, 0, tipHistory, steps, keep);
        for (int i = 0; i < steps; i++)
        {
            float angle = AngleAt(MathHelper.Lerp(end, start, i / (float)steps));
            tipHistory[i] = HandAt(angle) + angle.ToRotationVector2() * EdgeLength;
        }
        tipCount = keep + steps;
    }

    protected override void UpdateEffects()
    {
        if (ActiveTrail is { } trail)
            UpdateTipTrail(trail);
        using var style = BladeParticles.Use(Profile.Particles);
        if (Cutting && Profile.Particles != null)
            EmitSlash();
        float light = Casting ? ChargeIntensity() : TrailIntensity(Progress, 0f);
        if (Profile.BladeLight is Vector3 color)
            Lighting.AddLight(Projectile.Center + Projectile.rotation.ToRotationVector2() * EdgeLength * .82f,
            color * light);
    }

    private static float Ease(float t) => MathHelper.SmoothStep(0f, 1f, Math.Clamp(t, 0f, 1f));

    private void EmitSlash()
    {
        const int groups = 10;
        // Older profiles specify a count per group. SwingCount specifies a budget for the whole cut.
        int perGroup = Math.Clamp(Move.ParticleCount ?? Profile.Particles.SlashCount ?? 1, 0, 60);
        int total = Move.ParticleCount.HasValue ? perGroup * groups :
            Math.Clamp(Profile.Particles.SwingCount ?? perGroup * groups, 0, groups * 60);
        float start = Math.Clamp((PreviousProgress - Move.Start) / (Move.End - Move.Start), 0f, 1f);
        float end = Math.Clamp((Progress - Move.Start) / (Move.End - Move.Start), 0f, 1f);
        for (int i = (int)(start * groups); i < (int)(end * groups); i++)
        {
            int count = (i + 1) * total / groups - i * total / groups;
            if (count == 0) continue;
            float t = Move.Start + (Move.End - Move.Start) * (i + .5f) / groups;
            float angle = AngleAt(t);
            Vector2 blade = angle.ToRotationVector2();
            Vector2 tangent = new Vector2(-blade.Y, blade.X) * Math.Sign(AngleAt(Move.End) - AngleAt(Move.Start));
            Vector2 position = HandAt(angle) + blade * (EdgeLength * Main.rand.NextFloat(.56f, 1f));
            BladeParticles.Slash(position, tangent, count);
        }
    }

    protected override void OnAction()
    {
        if (Profile.Crescent is not { } shot) return;
        Vector2 aim = AimAngle.ToRotationVector2();
        Vector2 tip = HandAt(AimAngle) + aim * EdgeLength;
        if (Projectile.owner == Main.myPlayer)
        {
            // A drawn blade may extend beyond a wall. Start the crescent on the owner's side in that case.
            Vector2 origin = Owner.MountedCenter;
            Vector2 halfBox = new(10f);
            if (Collision.CanHitLine(origin, 1, 1, tip - halfBox, 20, 20) &&
                !Collision.SolidCollision(tip - halfBox, 20, 20))
                origin = tip;
            Projectile.NewProjectile(Projectile.GetSource_FromThis(), origin, aim * (shot.Speed ?? 12f),
                ModContent.ProjectileType<BladeCrescent>(), (int)MathF.Round(Projectile.damage * (shot.DamageMultiplier ?? 1f)),
                Projectile.knockBack, Projectile.owner, ai2: BladeType);
        }
        if (!Main.dedServ)
        {
            using var style = BladeParticles.Use(Profile.Particles);
            if (Profile.Particles != null) BladeParticles.Launch(tip, aim);
            if (shot.LaunchSound is { } sound) SoundEngine.PlaySound(sound, tip);
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone) => MeleeHitEffects.OnHit(Projectile, target, hit, BladeType);

    private float ChargeIntensity() =>
        Ease(Progress / Math.Max(.001f, Move.ActionTime ?? 1f)) * (1f - Ease((Progress - (Move.ActionTime ?? 1f)) / .18f));

    private float TrailIntensity(float t, float lag)
    {
        float time = t - lag;
        float fadeEnd = Stroke == Profile.ComboCount - 1 ? 1f : .92f;
        return Ease((time - Move.Start) / .23f) * (1f - Ease((time - .54f) / (fadeEnd - .54f)));
    }

    protected override void DrawBehindBlade()
    {
        var arcs = Move.Arcs ?? Profile.Arcs;
        if (!(Move.ContactDamage ?? true) || arcs == null) return;
        foreach (var arc in arcs)
        {
            if (arc?.Texture == null) continue;
            var texture = EffectDrawing.Texture(arc.Texture).Value;
            Vector2 top = arc.Top ?? Vector2.Zero;
            Vector2 bottom = arc.Bottom ?? new Vector2(0, texture.Height);
            if (bottom.Y == top.Y) continue;
            DrawArc(texture, top, bottom, Math.Max(1f, arc.Depth ?? texture.Width), arc.Lag ?? 0f,
                arc.Radius ?? 1f, arc.Opacity ?? 1f, arc.Tint ?? Color.White);
        }
    }

    protected override void DrawOverBlade()
    {
        Vector2 blade = Projectile.rotation.ToRotationVector2();
        if (Cutting && Profile.SheenColor is Color sheen && Profile.ChargeTexture is string glintPath)
        {
            // A single reflection sweeps from the heel to the point during the contact window.
            float t = MathHelper.Clamp((Progress - Move.Start) / (Move.End - Move.Start), 0f, 1f);
            float pulse = MathF.Sin(t * MathHelper.Pi);
            Texture2D glint = EffectDrawing.Texture(glintPath).Value;
            Vector2 point = Projectile.Center - Main.screenPosition + blade * (EdgeLength * (.18f + .8f * t));
            float unit = Projectile.scale / glint.Width;
            Main.EntitySpriteDraw(glint, point, null, EffectDrawing.Emission(sheen, .48f * pulse),
                Projectile.rotation, glint.Size() * .5f, new Vector2(46f, 18f) * unit, SpriteEffects.None);
            Main.EntitySpriteDraw(glint, point, null, EffectDrawing.Surface(new Color(255, 231, 215), .88f * pulse),
                Projectile.rotation + MathHelper.PiOver2, glint.Size() * .5f, 16f * unit, SpriteEffects.None);
        }
        if (Casting && Profile.ChargeTexture != null)
        {
            float pulse = ChargeIntensity();
            Texture2D spark = EffectDrawing.Texture(Profile.ChargeTexture).Value;
            Main.EntitySpriteDraw(spark, Projectile.Center + blade * EdgeLength - Main.screenPosition, null,
                EffectDrawing.Emission(Profile.SheenColor ?? new Color(255, 225, 202), .8f * pulse), .5f * Progress, spark.Size() * .5f,
                (5f + 23f * pulse) / spark.Width, SpriteEffects.None);
        }
    }

    protected void DrawArc(Texture2D texture, Vector2 top, Vector2 bottom, float sourceDepth, float lag, float radiusScale,
        float opacity, Color tint, bool emission = false)
    {
        float t = Math.Clamp(Progress - lag, Move.Start, Move.End);
        float leading = AngleAt(t);
        float swept = leading - AngleAt(Move.Start);
        float span = Math.Min(MathF.Abs(swept), 2.55f);
        float strength = TrailIntensity(Progress, lag) * opacity * (Stroke == Profile.ComboCount - 1 ? 1f : .88f);
        if (span < .10f || strength < .015f)
            return;

        // Fit both painted tips to the ends of the swept chord. Its depth grows with the swept angle.
        float half = span * .5f;
        float middle = leading - MathF.CopySign(half, swept);
        Vector2 leadingDirection = leading.ToRotationVector2();
        Vector2 pivot = HandAt(leading) - leadingDirection * 10f;
        float radius = (EdgeLength + 10f) * radiusScale;
        Vector2 topPosition = pivot + (middle - half).ToRotationVector2() * radius;
        float scaleX = radius * (1f - MathF.Cos(half)) / sourceDepth;
        float chord = 2f * radius * MathF.Sin(half);
        float dx = (bottom.X - top.X) * scaleX;
        float dy = MathF.Sqrt(Math.Max(0f, chord * chord - dx * dx));
        float rotation = middle + MathHelper.PiOver2 - MathF.Atan2(dy, dx);
        Main.EntitySpriteDraw(texture, topPosition - Main.screenPosition, null,
            (emission ? EffectDrawing.Emission(tint, strength) : EffectDrawing.Surface(tint, strength)), rotation, top,
            new Vector2(scaleX, dy / (bottom.Y - top.Y)), SpriteEffects.None);
    }
}

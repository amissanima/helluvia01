using System;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using Terraria.ModLoader;
using static helluvia01.Content.Mechanics.MeleeStroke;

namespace helluvia01.Content.Projectiles;

public class BladeSwing : MeleeSwingProjectile, ITrailProjectile
{
    private float launchFlashProgress; // 0 = не активна, > 0 до 1 = идёт анимация
    private Vector2 launchFlashPos;    // Мировая точка, где родился Crescent
    private float launchFlashRot;      // Угол вылета Crescent
    // Preserve the registered projectile ID used by existing content and scenarios.
    public override string Name => "SakuraSwing";

    private Vector2[] tipHistory;
    private int tipCount;
    private float tipOpacity;

    private float launchFlash;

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

    if (launchFlash > 0f)
        launchFlash = MathHelper.Clamp(launchFlash - 0.08f, 0f, 1f);

    using var style = BladeParticles.Use(Profile.Particles);
    if (Cutting && Profile.Particles != null)
        EmitSlash();

    if (!Main.dedServ && Cutting && Profile.SwingDust is { } dustCfg)
        EmitSwingDust(dustCfg);

    float light = Casting ? ChargeIntensity() : TrailIntensity(Progress, 0f);
    if (Profile.BladeLight is Vector3 color)
        Lighting.AddLight(Projectile.Center + Projectile.rotation.ToRotationVector2() * EdgeLength * .82f,
            color * light);
    }

    private void EmitSwingDust(SwingDustProfile cfg)
{
    Vector2 blade = Projectile.rotation.ToRotationVector2();
    Vector2 swingDir = new Vector2(-blade.Y, blade.X) * Math.Sign(AngleAt(Move.End) - AngleAt(Move.Start));

    for (int i = 0; i < cfg.CountPerTick; i++)
    {
        float dist = EdgeLength * Main.rand.NextFloat(cfg.MinBladeRatio, cfg.MaxBladeRatio);
        Vector2 pos = Projectile.Center + blade * dist;
        Vector2 vel = swingDir * Main.rand.NextFloat(cfg.TangentialSpeed * 0.65f, cfg.TangentialSpeed * 1.35f)
            + blade * Main.rand.NextFloat(0.6f, 2.0f);

        bool useSecondary = cfg.SecondaryDustType.HasValue && i == 0;
        int type = useSecondary ? cfg.SecondaryDustType.Value : cfg.PrimaryDustType;

        Dust d = Dust.NewDustPerfect(pos, type, vel, Alpha: 80, Scale: cfg.Scale * Main.rand.NextFloat(0.85f, 1.2f));
        d.noGravity = useSecondary ? cfg.SecondaryNoGravity : cfg.PrimaryNoGravity;
    }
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

        if (Profile.LaunchEffect is { } launch)
        {
            if (launch.FlashScale > 0f)
                launchFlash = 1f;

            if (launch.PunchStrength > 0f && Projectile.owner == Main.myPlayer)
            {
                Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                    tip, aim, launch.PunchStrength, 6f, launch.PunchFrames, 600f
                ));
            }

            if (launch.DustType is int dType && launch.DustCount > 0)
            {
                for (int i = 0; i < launch.DustCount; i++)
                {
                    Vector2 spread = aim.RotatedByRandom(0.55f) * Main.rand.NextFloat(launch.DustSpeed * 0.55f, launch.DustSpeed * 1.45f);
                    Dust d = Dust.NewDustPerfect(tip, dType, spread, Alpha: 60, Scale: launch.DustScale * Main.rand.NextFloat(0.85f, 1.25f));
                    d.noGravity = true;
                }
            }
        }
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
        float depth = arc.Depth ?? texture.Width;

        if (arc.Normalized)
        {
            top *= texture.Size();
            bottom *= texture.Size();
            depth *= texture.Width;
        }

        if (bottom.Y == top.Y) continue;
        DrawArc(texture, top, bottom, Math.Max(1f, depth), arc.Lag ?? 0f,
            arc.Radius ?? 1f, arc.Opacity ?? 1f, arc.Tint ?? Color.White, arc.Emission);
        }
    }

    protected override void DrawOverBlade()
    {
        Vector2 blade = Projectile.rotation.ToRotationVector2();
        if (Cutting && Profile.SheenColor is Color sheen && Profile.ChargeTexture is string glintPath)
        {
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
        if (launchFlash > 0.01f && Profile.LaunchEffect is { FlashScale: > 0f } launch && Profile.ChargeTexture is string starPath)
        {
            Texture2D star = EffectDrawing.Texture(starPath).Value;
            Vector2 tipPos = Projectile.Center + blade * EdgeLength - Main.screenPosition;
            float s = (0.35f + 0.55f * launchFlash) * launch.FlashScale * Projectile.scale;
            Color halo = launch.FlashColor ?? Profile.SheenColor ?? new Color(220, 20, 45);
            Color core = launch.FlashCoreColor ?? new Color(255, 235, 240);

            Main.EntitySpriteDraw(star, tipPos, null, EffectDrawing.Emission(halo, 0.9f * launchFlash),
                Projectile.rotation, star.Size() * 0.5f, new Vector2(s * 1.6f, s * 0.9f), SpriteEffects.None);
            Main.EntitySpriteDraw(star, tipPos, null, EffectDrawing.Emission(core, launchFlash),
                Projectile.rotation + MathHelper.PiOver4, star.Size() * 0.5f, s * 0.7f, SpriteEffects.None);
        }
    }

    private void DrawArc(Texture2D texture, Vector2 top, Vector2 bottom, float sourceDepth, float lag, float radiusScale,
        float opacity, Color tint, bool emission)
    {
        float t = Math.Clamp(Progress - lag, Move.Start, Move.End);
        float leading = AngleAt(t);
        float swept = leading - AngleAt(Move.Start);
        float span = Math.Min(MathF.Abs(swept), 2.55f);
        float strength = TrailIntensity(Progress, lag) * opacity * (Stroke == Profile.ComboCount - 1 ? 1f : .88f);
        if (span < .10f || strength < .015f)
            return;

        float half = span * .5f;
        float middle = leading - MathF.CopySign(half, swept);
        Vector2 leadingDirection = leading.ToRotationVector2();
        Vector2 pivot = HandAt(leading) - leadingDirection * 10f;
        float radius = (EdgeLength + 10f) * radiusScale;

        float scaleX = radius * (1f - MathF.Cos(half)) / sourceDepth;
        float chord = 2f * radius * MathF.Sin(half);
        float dx = (bottom.X - top.X) * scaleX;
        float dy = MathF.Sqrt(Math.Max(0f, chord * chord - dx * dx));
        float slope = MathF.Atan2(dy, dx);
        Color color = emission ? EffectDrawing.Emission(tint, strength) : EffectDrawing.Surface(tint, strength);

        if (swept <= 0f)
        {
            Vector2 topPosition = pivot + (middle - half).ToRotationVector2() * radius;
            float rotation = middle + MathHelper.PiOver2 - slope;
            Main.EntitySpriteDraw(texture, topPosition - Main.screenPosition, null,
                color, rotation, top,
                new Vector2(scaleX, dy / (bottom.Y - top.Y)), SpriteEffects.None);
        }
        else
        {
            Vector2 leadingPosition = pivot + (middle + half).ToRotationVector2() * radius;
            Vector2 flippedTop = new(top.X, texture.Height - top.Y);
            float rotation = middle - MathHelper.PiOver2 + slope;
            Main.EntitySpriteDraw(texture, leadingPosition - Main.screenPosition, null,
                color, rotation, flippedTop,
                new Vector2(scaleX, dy / (bottom.Y - top.Y)), SpriteEffects.FlipVertically);
        }
    }
    
}

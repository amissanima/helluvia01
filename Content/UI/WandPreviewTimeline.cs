using System;
using System.Collections.Generic;
using System.Numerics;
using helluvia01.Content.Mechanics.TinkerWands.Data;
using helluvia01.Content.Mechanics.TinkerWands.Engine;

namespace helluvia01.Content.Mechanics.TinkerWands.UI;

internal enum WandPreviewForm { Bolt, Volley, Orb, Drill, Saw, Rift, Circle, Vortex }

[Flags]
internal enum WandPreviewTraits
{
    None = 0, Accelerates = 1, Waves = 2, Returns = 4, Homes = 8, Heavy = 16,
    Explosive = 32, Trigger = 64, Blink = 128, Field = 256, Orbit = 512
}

internal readonly record struct WandPreviewCue(SpellId Spell, WandPreviewForm Form, WandPreviewTraits Traits,
    int Depth, Vector2 Origin, Vector2 End, float Start, float Impact, WandPactMark Pacts = WandPactMark.None)
{
    public Vector2 PositionAt(float time)
    {
        float t = Math.Clamp((time - Start) / (Impact - Start), 0f, 1f);
        if (t <= 0f || t >= 1f)
            return t <= 0f ? Origin : End;
        float travel = Traits.HasFlag(WandPreviewTraits.Accelerates) ? t * t : t;
        Vector2 p = Vector2.Lerp(Origin, End, travel);
        float envelope = MathF.Sin(t * MathF.PI);
        if (Form == WandPreviewForm.Orb)
            p.Y -= MathF.Abs(MathF.Sin(t * 3f * MathF.PI)) * 11f * envelope;
        if (Traits.HasFlag(WandPreviewTraits.Waves))
            p.Y += MathF.Sin(t * 4f * MathF.PI) * 9f * envelope;
        if (Traits.HasFlag(WandPreviewTraits.Homes))
            p.Y -= 9f * envelope;
        if (Traits.HasFlag(WandPreviewTraits.Returns))
            p.X += (End.X - Origin.X) * 0.85f * envelope;
        return Vector2.Clamp(p, new Vector2(22f, 16f), new Vector2(398f, 72f));
    }
}

// A playback storyboard, not projectile AI. Distances, timing and aim are compressed for readability.
internal sealed class WandPreviewTimeline
{
    public const float Launch = 0.36f;
    public const float ImpactHold = 0.38f;
    public static readonly Vector2 Muzzle = new(34f, 44f);
    public IReadOnlyList<WandPreviewCue> Cues { get; }
    public float Period { get; }
    public int Roots { get; }

    private WandPreviewTimeline(List<WandPreviewCue> cues, int roots, float period)
        => (Cues, Roots, Period) = (cues, roots, period);

    public static WandPreviewTimeline Build(CastResult cast)
    {
        var cues = new List<WandPreviewCue>(cast.PlannedSpawnCount);
        int roots = 0;
        float lastImpact = Launch;
        Add(cast.Shots, Muzzle, Launch, 0);
        return new(cues, roots, Math.Max(1.65f, lastImpact + ImpactHold + 0.42f));

        void Add(IReadOnlyList<CompiledShot> shots, Vector2 origin, float start, int depth)
        {
            int wave = 0, count = 0;
            foreach (var shot in shots)
                count += shot.BurstCount;
            if (depth == 0)
                roots = count;
            foreach (var shot in shots)
            {
                for (int i = 0; i < shot.BurstCount; i++, wave++)
                {
                    var form = FormOf(shot.SpellId);
                    var traits = TraitsOf(shot);
                    float lane = count > 1 ? 2f * wave / (count - 1) - 1f : 0f;
                    float y = lane * (depth == 0 ? 12f : 7f) + lane * Math.Min(9f, shot.SpreadDegrees * 0.6f);
                    if (count == 1 && depth == 0)
                        y = -Math.Min(12f, shot.SpreadDegrees * 0.5f);
                    float speed = Math.Clamp(shot.Speed, 1f, 45f);
                    float range = depth == 0 ? Math.Clamp(100f + speed * 8f, 118f, 270f) : origin.X < 346f ? 74f : -52f;
                    float duration = Math.Clamp(1.24f - speed * 0.019f, 0.43f, 1.05f);
                    if (depth > 0)
                        duration *= 0.64f;
                    if (shot.LifetimeTicks > 0 && shot.LifetimeTicks < 24)
                        duration *= 0.72f;

                    Vector2 from = origin;
                    if (shot.SpawnAtCursor)
                        from = new Vector2(depth == 0 ? 274f : Math.Clamp(origin.X + 38f, 30f, 382f), origin.Y + y * 0.5f);
                    if (form == WandPreviewForm.Circle)
                        range = 0f;
                    else if (form == WandPreviewForm.Drill)
                        range = depth == 0 ? 122f : 52f;
                    else if (form == WandPreviewForm.Saw)
                        range = shot.SpawnAtCursor ? 24f : 39f;
                    if (shot.IsBoomerang)
                        range *= 0.52f;
                    if (shot.IsNolla)
                    {
                        range = shot.SpawnAtCursor ? 0f : 8f;
                        duration = 0.12f;
                    }

                    var end = new Vector2(Math.Clamp(from.X + range, 25f, 395f), Math.Clamp(from.Y + y, 20f, 68f));
                    float impact = start + duration;
                    cues.Add(new(shot.SpellId, form, traits, depth, from, end, start, impact, shot.PactMarks));
                    lastImpact = Math.Max(lastImpact, impact);
                    Add(shot.TriggerPayload, end, impact + 0.045f, depth + 1);
                }
            }
        }
    }

    private static WandPreviewForm FormOf(SpellId id) => id switch
    {
        SpellId.TriplicateBolt => WandPreviewForm.Volley,
        SpellId.BouncingBurst => WandPreviewForm.Orb,
        SpellId.LuminousDrill => WandPreviewForm.Drill,
        SpellId.Chainsaw or SpellId.OmegaSawblade => WandPreviewForm.Saw,
        SpellId.SmallTeleportBolt => WandPreviewForm.Rift,
        SpellId.CircleOfVigour => WandPreviewForm.Circle,
        SpellId.BlackHole => WandPreviewForm.Vortex,
        _ => WandPreviewForm.Bolt
    };

    private static WandPreviewTraits TraitsOf(CompiledShot shot)
    {
        WandPreviewTraits traits = WandPreviewTraits.None;
        if (shot.IsAccelerating) traits |= WandPreviewTraits.Accelerates;
        if (shot.IsSpiralArc || shot.IsPingPong) traits |= WandPreviewTraits.Waves;
        if (shot.IsBoomerang) traits |= WandPreviewTraits.Returns;
        if (shot.IsHoming) traits |= WandPreviewTraits.Homes;
        if (shot.IsHeavyVisual) traits |= WandPreviewTraits.Heavy;
        if (shot.IsExplosive) traits |= WandPreviewTraits.Explosive;
        if (shot.TriggerPayload.Count > 0) traits |= WandPreviewTraits.Trigger;
        if (shot.IsNolla) traits |= WandPreviewTraits.Blink;
        if (shot.DamageFieldStacks > 0) traits |= WandPreviewTraits.Field;
        if (shot.HasOrbitLarpa || shot.HasChaosLarpa) traits |= WandPreviewTraits.Orbit;
        return traits;
    }
}

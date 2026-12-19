using System;
using System.Linq;
using System.Numerics;
using helluvia01.Content.Mechanics.TinkerWands.Data;
using helluvia01.Content.Mechanics.TinkerWands.Engine;
using helluvia01.Content.Mechanics.TinkerWands.UI;
using static helluvia01.Content.Mechanics.TinkerWands.Data.SpellId;

static class Cases
{
    static readonly WandStats Stats = new("Preview checks", false, 1, 10, 10, 250, 12, 26, 0);
    static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }

    static void BurstTriggerTimeline()
    {
        var wand = new WandCastEngine(Stats, new[]{ AddTrigger, TriplicateBolt, BouncingBurst });
        var result = wand.PreviewCast();
        var timeline = WandPreviewTimeline.Build(result);
        var roots = timeline.Cues.Where(c => c.Depth == 0).ToArray();
        var children = timeline.Cues.Where(c => c.Depth == 1).ToArray();
        Check(timeline.Cues.Count == result.PlannedSpawnCount && roots.Length == 3 && children.Length == 3,
            "expand each burst pellet together with its own payload");
        Check(roots.All(c => c.Start == roots[0].Start) && roots.Select(c => c.End.Y).Distinct().Count() == 3,
            "multicast fans out on one beat");
        for (int i = 0; i < roots.Length; i++)
        {
            var parent = roots[i]; var child = children[i];
            Check(parent.Spell == TriplicateBolt && child.Spell == BouncingBurst, "preserve spell identities");
            Check(child.Origin == parent.End && child.Start >= parent.Impact && child.Start <= parent.Impact + .1,
                "payload starts at carrier impact, not the wand");
            Check(parent.PositionAt(parent.Start) == parent.Origin && parent.PositionAt(parent.Impact) == parent.End,
                "flight samples share the origin and impact endpoints");
        }
        Check(timeline.Period > children.Max(c => c.Impact) + .2, "leave visible recovery after the last impact");
    }

    static void ClockSurvivesManaSnapshots()
    {
        var wand = new WandCastEngine(Stats, new[]{ SparkBolt });
        var playback = new WandPreviewPlayback();
        wand.TryConsumeMana(40);
        playback.Update(wand, null, 0f);
        var original = playback.Timeline;
        for (int i = 0; i < 40; i++)
        {
            wand.TickUpdate();
            playback.Update(wand, null, 1f / 60);
        }
        Check(playback.Timeline == original && playback.Time > .65f, "mana snapshots shouldn't rewind an unchanged cast");
        Check(wand.CurrentMana < Stats.ManaMax && wand.CooldownTicks == 0, "playback consumed real cast resources");
        playback.Update(wand, null, original.Period);
        Check(Math.Abs(playback.Time - 40f / 60) < .01f, "playback should loop with smooth time wrap");
    }

    static void RebuildsOnlyForNewScene()
    {
        var wand = new WandCastEngine(Stats, new[]{ SparkBolt, TriplicateBolt });
        var playback = new WandPreviewPlayback();
        playback.Update(wand, null, .5f);
        Check(wand.TryCast(out var actual), "live control cast couldn't advance the deck");
        playback.Update(wand, actual, .016f);
        Check(playback.Timeline.Roots == 3 && playback.Time == 0f, "next deck draw changes the scene immediately");
        wand.ReconfigurePreservingResources(Stats with { Capacity = 16 }, new[]{ BouncingBurst });
        playback.Update(wand, actual, .016f);
        Check(playback.Timeline.Cues.Single().Spell == BouncingBurst && playback.Time == 0f, "deck edit changes the scene immediately");
    }

    static void DistinguishesEmptyFromMana()
    {
        var wand = new WandCastEngine(Stats, new[]{ SparkBolt });
        var playback = new WandPreviewPlayback();
        wand.TryConsumeMana(Stats.ManaMax);
        playback.Update(wand, null, 0f);
        Check(playback.Status == WandPreviewStatus.Mana && playback.Timeline.Cues.Count == 0, "insufficient mana must not show stale projectiles");
        for (int i = 0; i < 40; i++)
        {
            wand.TickUpdate();
            playback.Update(wand, null, 1f / 60);
        }
        Check(playback.Status == WandPreviewStatus.Ready && playback.Timeline.Roots == 1, "live mana recovery should show the cast");
        wand.ReconfigurePreservingResources(Stats with { Capacity = 16 }, new[]{ SpellId.None });
        playback.Update(wand, null, .016f);
        Check(playback.Status == WandPreviewStatus.Empty, "no projectile is not a mana warning");
    }

    static void StageFitsAndClipsWithoutChangingAspect()
    {
        foreach (var size in new[]{ new Vector2(640, 100), new Vector2(250, 190), new Vector2(160, 38) })
        {
            var fit = WandPreviewLayout.Fit(new Vector2(11, 23), size);
            var a = fit.Map(Vector2.Zero);
            var b = fit.Map(WandPreviewLayout.SceneSize);
            Check(a.X >= 11 && a.Y >= 23 && b.X <= 11 + size.X + .001f && b.Y <= 23 + size.Y + .001f,
                "the scene must fit inside the canvas at different aspect ratios");
            Check(Math.Abs((b.X - a.X) / (b.Y - a.Y) - WandPreviewLayout.SceneSize.X / WandPreviewLayout.SceneSize.Y) < .001f,
                "letterbox instead of warping spell silhouettes");
            Vector2 local = new(415, 84), requested = new(60, 40);
            float angle = .63f;
            Vector2 renderSize = fit.ClipStamp(local, requested, angle);
            Check(renderSize.X > 0 && renderSize.X < requested.X * fit.Scale, "oversized edge stamp should shrink to fit");
            var half = renderSize * .5f;
            var extent = new Vector2(MathF.Cos(angle) * half.X + MathF.Sin(angle) * half.Y,
                MathF.Sin(angle) * half.X + MathF.Cos(angle) * half.Y);
            var center = fit.Map(local);
            Check(center.X + extent.X <= b.X + .001f && center.Y + extent.Y <= b.Y + .001f,
                "rotation must not put corners outside the clipping rectangle");
            Check(fit.ClipStamp(new(-1, 8), requested, 0) == Vector2.Zero, "fully outside stamps should not draw");
        }
    }

    static void EditorFitsSlotsPreviewAndFooter()
    {
        foreach (var screen in new[]{ new Vector2(800, 600), new Vector2(1280, 720), new Vector2(570, 484) })
        foreach (int slots in new[]{ 5, 13, 26 })
        {
            var layout = WandPreviewLayout.Editor(screen, slots);
            Check(layout.Rows * layout.Columns >= slots && layout.Columns <= 13, "every spell slot needs a cell");
            Check(layout.Left + layout.Width <= screen.X && layout.Top + layout.Height <= screen.Y, "editor overflows the scaled viewport");
            Check(layout.PreviewTop >= 80 + (layout.Rows - 1) * 50 + 46 &&
                layout.PreviewTop + WandPreviewLayout.PreviewHeight <= layout.Height - 44, "preview overlaps slots or footer");
        }
    }

    static void Main()
    {
        BurstTriggerTimeline();
        ClockSurvivesManaSnapshots();
        RebuildsOnlyForNewScene();
        DistinguishesEmptyFromMana();
        StageFitsAndClipsWithoutChangingAspect();
        EditorFitsSlotsPreviewAndFooter();
        Console.WriteLine("PASS: burst, trigger, mana states, playback clock, clipping and editor layout");
    }
}

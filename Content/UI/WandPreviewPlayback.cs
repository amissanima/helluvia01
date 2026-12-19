using System;
using helluvia01.Content.Mechanics.TinkerWands.Data;
using helluvia01.Content.Mechanics.TinkerWands.Engine;

namespace helluvia01.Content.Mechanics.TinkerWands.UI;

internal enum WandPreviewStatus { Empty, Mana, Ready }

internal sealed class WandPreviewPlayback
{
    private const float ManaSampleInterval = 0.14f;
    private WandCastEngine _engine;
    private WandStats _stats;
    private WandPactStats _pacts;
    private WandGearStats _gear;
    private CastResult _lastCast;
    private float _sampleMana, _untilManaSample;

    public WandPreviewTimeline Timeline { get; private set; }
    public CastResult Snapshot { get; private set; }
    public WandPreviewStatus Status { get; private set; }
    public bool ManaLimited { get; private set; }
    public float Time { get; private set; }

    public void Update(WandCastEngine engine, CastResult lastCast, float elapsed)
        => Update(engine, lastCast, elapsed, default);

    public void Update(WandCastEngine engine, CastResult lastCast, float elapsed, WandPactStats pacts, WandGearStats gear = default)
    {
        _untilManaSample -= elapsed;
        bool wandChanged = !ReferenceEquals(_engine, engine);
        // Wand edits and net loads replace the effective stats record; a cast advances LastCast.
        bool deckChanged = !ReferenceEquals(_stats, engine.Stats) || !ReferenceEquals(_lastCast, lastCast) || _pacts != pacts || _gear != gear;
        if (wandChanged || deckChanged || (_untilManaSample <= 0f && engine.CurrentMana != _sampleMana))
        {
            _engine = engine;
            _stats = engine.Stats;
            _pacts = pacts;
            _gear = gear;
            _lastCast = lastCast;
            _sampleMana = engine.CurrentMana;
            _untilManaSample = ManaSampleInterval;
            Snapshot = engine.PreviewCast(pacts, gear);
            var next = WandPreviewTimeline.Build(Snapshot);
            ManaLimited = Snapshot.Trace.Contains("!Mana(", StringComparison.Ordinal);
            Status = next.Roots > 0 ? WandPreviewStatus.Ready : ManaLimited ? WandPreviewStatus.Mana : WandPreviewStatus.Empty;
            if (wandChanged || !SameScene(Timeline, next))
            {
                Timeline = next;
                Time = 0f;
                return;
            }
        }
        Time = (Time + elapsed) % Timeline.Period;
    }

    private static bool SameScene(WandPreviewTimeline before, WandPreviewTimeline after)
    {
        if (before.Cues.Count != after.Cues.Count)
            return false;
        for (int i = 0; i < before.Cues.Count; i++)
            if (before.Cues[i] != after.Cues[i])
                return false;
        return true;
    }
}

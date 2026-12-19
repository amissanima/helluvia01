using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;

namespace helluvia01.Content.NPCs.Bosses.MestarienMestari;

internal enum MestariCue
{
    Intro,
    LaserLock,
    LaserDischarge,
    Astrolabe,
    Absorption,
    Supernova,
    Rings,
    Corridor,
    GreenSeal,
    Blink,
    GoldWave,
    MazeRelease,
}

// One gate per NPC/projectile instance; never serialized or reset by net correction.
internal struct MestariCueGate
{
    private ushort _played;

    internal bool TryConsume(MestariCue cue, int timer, int trigger, int grace)
    {
        int bit = 1 << (int)cue;
        if (timer < trigger || timer > trigger + grace || (_played & bit) != 0)
            return false;

        _played |= (ushort)bit;
        return true;
    }
}

internal static class MestariAudio
{
    private const string Root = "helluvia01/Content/Sounds/Mestari/";
    private static readonly SoundStyle[] Styles =
    {
        Cue("01_Intro_Ritual", 0.82f),
        Cue("02_Laser_Lock", 0.82f),
        Cue("03_Laser_Discharge", 0.87f),
        Cue("04_Astrolabe_Collapse", 0.82f),
        Cue("05_Salt_Apotheosis_Absorption", 0.82f),
        Cue("06_Death_Supernova", 0.86f),
        Cue("07_Alchemical_Rings", 0.83f),
        Cue("08_Thousand_Eyes_Corridor", 0.84f),
        Cue("09_Green_Seal", 0.85f),
        Cue("10_Dual_Grid_Blink", 0.86f),
        Cue("11_Golden_Transmutation", 0.80f),
        Cue("12_Deathium_Maze_Release", 0.83f),
    };

    private static SoundStyle Cue(string name, float volume) => new(Root + name)
    {
        Volume = volume,
        MaxInstances = 1,
        SoundLimitBehavior = SoundLimitBehavior.IgnoreNew
    };

    // Short grace handles synced timers skipping a tick without replaying old events on join.
    internal static void Play(ref MestariCueGate gate, MestariCue cue, int timer, int trigger,
        Vector2 position, int grace = 5)
    {
        if (Main.dedServ || Main.netMode == NetmodeID.Server || !gate.TryConsume(cue, timer, trigger, grace))
            return;

        Player listener = Main.LocalPlayer;
        if (listener.active && Vector2.DistanceSquared(listener.Center, position) <= 3000f * 3000f)
            SoundEngine.PlaySound(Styles[(int)cue], position);
    }
}

public sealed partial class MestarienMestari
{
    private MestariCueGate _cinematicAudio;
    private bool _canHearSyncedIntro;
}

#nullable enable
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;

namespace helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss;

internal enum MinaCue
{
    Intro,
    SnapDash,
    PalmWindup,
    PalmImpact,
    MeditationStart,
    MeditationBurst,
    AxiomNodeLock,
    BlackHoleCast,
    DesperateStart,
    Supernova
}

internal struct MinaCueGate
{
    private ushort _played;

    internal bool TryConsume(MinaCue cue, int timer, int trigger, int grace)
    {
        int bit = 1 << (int)cue;
        if (timer < trigger || timer > trigger + grace || (_played & bit) != 0)
            return false;

        _played |= (ushort)bit;
        return true;
    }

    internal void Reset(MinaCue cue)
    {
        _played &= (ushort)~(1 << (int)cue);
    }

    internal void ResetAll() => _played = 0;
}

internal static class MinaAudio
{
    internal static void PlayOneShot(MinaCue cue, Vector2 position)
    {
        if (Main.dedServ || Main.netMode == NetmodeID.Server)
            return;

        Player listener = Main.LocalPlayer;
        if (!listener.active || Vector2.DistanceSquared(listener.Center, position) > 3200f * 3200f)
            return;

        SoundStyle style = cue switch
        {
            MinaCue.Intro => SoundID.Item119 with { Pitch = -0.35f, Volume = 1.05f },
            MinaCue.SnapDash => SoundID.Item105 with { Pitch = 0.25f, Volume = 0.90f },
            MinaCue.PalmWindup => SoundID.Item29 with { Pitch = -0.20f, Volume = 0.95f },
            MinaCue.PalmImpact => SoundID.Item122 with { Pitch = -0.32f, Volume = 1.25f },
            MinaCue.MeditationStart => SoundID.Item117 with { Pitch = -0.45f, Volume = 1.15f },
            MinaCue.MeditationBurst => SoundID.Item122 with { Pitch = -0.52f, Volume = 1.25f },
            MinaCue.AxiomNodeLock => SoundID.Item29 with { Pitch = 0.42f, Volume = 0.88f },
            MinaCue.BlackHoleCast => SoundID.Item103 with { Pitch = -0.55f, Volume = 1.05f },
            MinaCue.DesperateStart => SoundID.Roar with { Pitch = 0.28f, Volume = 1.10f },
            MinaCue.Supernova => SoundID.Item14 with { Pitch = -0.55f, Volume = 1.35f },
            _ => SoundID.Item122 with { Volume = 0.90f }
        };

        SoundEngine.PlaySound(style, position);
    }

    internal static void PlayGated(ref MinaCueGate gate, MinaCue cue, int timer, int trigger, Vector2 position, int grace = 5)
    {
        if (gate.TryConsume(cue, timer, trigger, grace))
            PlayOneShot(cue, position);
    }
}

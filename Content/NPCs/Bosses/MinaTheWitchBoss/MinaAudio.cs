#nullable enable
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;

namespace helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss;

internal enum MinaCue
{
    Intro,
    FeintSnap,
    SuddenStrikeLaunch,
    ThroughPierceHit,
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

        switch (cue)
        {
            case MinaCue.FeintSnap:
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.28f, Volume = 0.92f }, position);
                SoundEngine.PlaySound(SoundID.Item105 with { Pitch = 0.35f, Volume = 0.65f }, position);
                break;

            case MinaCue.SuddenStrikeLaunch:
                SoundEngine.PlaySound(SoundID.Item74 with { Pitch = 0.22f, Volume = 1.15f }, position);
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.18f, Volume = 0.98f }, position);
                break;

            case MinaCue.ThroughPierceHit:
                SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.25f, Volume = 1.28f }, position);
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.40f, Volume = 1.18f }, position);
                SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.15f, Volume = 1.08f }, position);
                break;

            case MinaCue.Intro:
                SoundEngine.PlaySound(SoundID.Item119 with { Pitch = -0.35f, Volume = 1.05f }, position);
                break;
            case MinaCue.MeditationStart:
                SoundEngine.PlaySound(SoundID.Item117 with { Pitch = -0.45f, Volume = 1.15f }, position);
                break;
            case MinaCue.MeditationBurst:
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.52f, Volume = 1.25f }, position);
                break;
            case MinaCue.AxiomNodeLock:
                SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.42f, Volume = 0.88f }, position);
                break;
            case MinaCue.BlackHoleCast:
                SoundEngine.PlaySound(SoundID.Item103 with { Pitch = -0.55f, Volume = 1.05f }, position);
                break;
            case MinaCue.DesperateStart:
                SoundEngine.PlaySound(SoundID.Roar with { Pitch = 0.28f, Volume = 1.10f }, position);
                break;
            case MinaCue.Supernova:
                SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.55f, Volume = 1.35f }, position);
                break;
        }
    }

    internal static void PlayGated(ref MinaCueGate gate, MinaCue cue, int timer, int trigger, Vector2 position, int grace = 5)
    {
        if (gate.TryConsume(cue, timer, trigger, grace))
            PlayOneShot(cue, position);
    }
}

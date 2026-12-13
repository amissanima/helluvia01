using System.Collections.Generic;
using System.Collections.Immutable;
using helluvia01.Content.Pets.Core;

namespace helluvia01.Content.Pets.Seal;

public static class SealProfile
{
    public static readonly PetProfile Instance = new("Content/Pets/Seal/Assets",
        new Dictionary<Pose, PetClip>
        {
            [Pose.Idle] = new("Seal_Idle", 64, 48, 7, 10, true, new(32, 40)),
            [Pose.Turn] = new("Seal_Turn", 64, 48, 6, 3, false, new(32, 40)),
            [Pose.HopPrepare] = new("Seal_HopPrepare", 64, 48, 3, 3, false, new(32, 40)),
            [Pose.Hop] = new("Seal_Hop", 64, 48, 6, 3, false, new(32, 40)),
            [Pose.Land] = new("Seal_Land", 64, 48, 6, 3, false, new(32, 40)),
            [Pose.Run] = new("Seal_Run", 64, 48, 7, 6, true, new(32, 40)),
            [Pose.Stop] = new("Seal_Stop", 64, 48, 4, 4, false, new(32, 40)),
            [Pose.Swim] = new("Seal_Swim", 64, 48, 6, 6, true, new(32, 40)),
            [Pose.Sleep] = new("Seal_Sleep", 64, 48, 8, 15, true, new(32, 40)),
            [SealTricks.RollOver] = new("Seal_RollOver", 64, 48, 8, 7, false, new(32, 40)),
            [SealTricks.BellyClap] = new("Seal_BellyClap", 64, 48, 6, 5, false, new(32, 40)),
            [SealTricks.Sneeze] = new("Seal_Sneeze", 64, 48, 5, 5, false, new(32, 40)),
            [Pose.Petted] = new("Seal_Petted", 64, 48, 8, 18, false, new(32, 40)),
            [Pose.Fly] = new("Seal_Fly", 64, 48, 6, 12, true, new(32, 40)),
            [Pose.BubbleBack] = new("Bubble_Back", 80, 80, 1, 1, false, new(40, 40)),
            [Pose.BubbleFront] = new("Bubble_Front", 80, 80, 1, 1, false, new(40, 40)),
            [Pose.Pop] = new("Bubble_Pop", 80, 80, 6, 3, false, new(40, 40)),
            [Pose.Bubble] = new("Particle_Bubble", 14, 14, 1, 1, false, new(7, 7)),
            [Pose.Heart] = new("Particle_Heart", 18, 16, 1, 1, false, new(9, 8)),
            [Pose.Dust] = new("Particle_Dust", 18, 12, 1, 1, false, new(9, 6)),
            [Pose.Splash] = new("Particle_Splash", 22, 16, 1, 1, false, new(11, 8)),
            [Pose.SleepZ] = new("Particle_SleepZ", 14, 14, 1, 1, false, new(7, 7)),
            [Pose.Item] = new("Seal_Item", 44, 32, 1, 1, false, new(22, 16)),
            [Pose.Buff] = new("Seal_Buff", 32, 32, 1, 1, false, new(16, 16)),
            [Pose.Fallback] = new("SealPet", 64, 48, 1, 1, false, new(32, 40)),
        }.ToImmutableDictionary(), new(28, 16), new(), new(Gravity: .24f, Height: 26f),
        new(17, .095f, .52f, 60, 18), new(8, .075f, .30f, 48, 4), new(IdleDelay: 480), new(Scale: .67f, IdleFrame: 0, SleepFrame: 0)
        {
            // These sheets include mirrored drawings. Physics provides the bounce;
            // select one right-facing silhouette per phase, then mirror it once.
            HeldFrames = new Dictionary<Pose, int> {
                [Pose.HopPrepare] = 0,
                [Pose.Land] = 1, [Pose.Stop] = 1, [Pose.Turn] = 0
            }.ToImmutableDictionary()
        }, new(), new SealTricks());
}

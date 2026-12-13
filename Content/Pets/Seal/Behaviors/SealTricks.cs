using Terraria;
using helluvia01.Content.Pets.Core;

namespace helluvia01.Content.Pets.Seal;

internal sealed class SealTricks : IPetBehavior
{
    internal const Pose RollOver = Pose.FirstTrick, BellyClap = RollOver + 1, Sneeze = BellyClap + 1;

    public Pose Choose(in PetContext context) => Main.rand.Next(3) switch
    {
        0 => RollOver, 1 => BellyClap, _ => Sneeze
    };
}


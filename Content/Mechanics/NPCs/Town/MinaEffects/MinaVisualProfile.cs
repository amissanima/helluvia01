using Microsoft.Xna.Framework;
using helluvia01.Content.Mechanics.TinkerWands.Data;

namespace helluvia01.Content.NPCs.Town;

internal static class MinaVisualProfile
{
    internal const float SpriteHeight = 44f * 1.4f;
    internal const float Scale = SpriteHeight / 75f;
    internal const float Near = 78f, Far = 220f, Radius = 46f, Orbit = 57f;
    internal const float Spin = 0.36f, EyeGlow = 0.52f, GemGlow = 0.44f;
    internal static readonly Color Gold = new(255, 178, 55), Ivory = new(255, 244, 192),
        Ruby = new(255, 40, 52), Plum = new(72, 24, 64);
    internal static readonly SpellId[] Icons = { SpellId.SparkBolt, SpellId.CircleOfVigour,
        SpellId.TriplicateBolt, SpellId.BlackHole, SpellId.LuminousDrill, SpellId.AddMana };
    // Eye midpoint, gem center, in unscaled left-facing atlas pixels. Zero hides an occluded gem.
    internal static readonly Vector4[] Anchors = {
        new(26,35,26,56), new(27,31,26,51),
        new(26,35,26,56), new(26,36,26,57), new(26,36,26,57), new(26,35,26,56),
        new(26,34,26,55), new(26,34,26,55), new(26,34,26,55),
        new(26,35,26,56), new(26,36,26,57), new(26,36,26,57), new(26,35,26,56),
        new(26,34,26,55), new(26,34,26,55), new(26,34,26,55),
        new(25,35,26,56), new(27,35,26,55), new(29,35,26,55),
        new(30,37,27,57), new(30,37,27,57), new(30,37,0,0), new(29,37,27,57),
        new(28,35,26,55), new(25,35,26,55), new(26,35,27,55), new(23,35,0,0), new(27,35,27,55)
    };
}

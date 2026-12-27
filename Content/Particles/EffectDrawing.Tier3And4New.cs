#nullable enable
using Microsoft.Xna.Framework;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public static readonly ParticleSystemStyle StarfallAstralStarParticle = new()
    {
        Shape = ParticleShape.StarShard,
        DarkColor = new Color(16, 14, 48),
        MainColor = new Color(64, 212, 255),
        CoreColor = new Color(255, 240, 178),
        AlignToVelocity = false,
        AngularVelocity = 0.22f,
        BloomHalo = true,
        Lifetime = 20,
        Drag = 0.91f
    };

    public static readonly ParticleSystemStyle StarfallNebulaNeedleParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(14, 10, 42),
        MainColor = new Color(168, 84, 255),
        CoreColor = new Color(235, 250, 255),
        Lifetime = 15,
        Drag = 0.90f,
        StretchBySpeed = 5.8f
    };

    public static readonly ParticleSystemStyle GlacialFrostShardParticle = new()
    {
        Shape = ParticleShape.StarShard,
        DarkColor = new Color(14, 34, 62),
        MainColor = new Color(86, 224, 255),
        CoreColor = new Color(242, 253, 255),
        AlignToVelocity = false,
        AngularVelocity = 0.24f,
        BloomHalo = true,
        Lifetime = 19,
        Drag = 0.91f
    };

    public static readonly ParticleSystemStyle GlacialIceNeedleParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(12, 28, 52),
        MainColor = new Color(118, 236, 255),
        CoreColor = Color.White,
        Lifetime = 14,
        Drag = 0.90f,
        StretchBySpeed = 6.0f
    };
}

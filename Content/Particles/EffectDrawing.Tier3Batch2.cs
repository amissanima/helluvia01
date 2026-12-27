#nullable enable
using Microsoft.Xna.Framework;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public static readonly ParticleSystemStyle MonolithCyanNeedleParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(12, 22, 42),
        MainColor = new Color(46, 206, 255),
        CoreColor = new Color(230, 252, 255),
        Lifetime = 15,
        Drag = 0.90f,
        StretchBySpeed = 5.8f
    };

    public static readonly ParticleSystemStyle MonolithGraniteSparkParticle = new()
    {
        Shape = ParticleShape.StarShard,
        DarkColor = new Color(22, 28, 44),
        MainColor = new Color(68, 224, 255),
        CoreColor = new Color(255, 240, 208),
        AlignToVelocity = false,
        AngularVelocity = 0.22f,
        BloomHalo = true,
        Lifetime = 19,
        Drag = 0.91f
    };

    public static readonly ParticleSystemStyle GelatinousEbonianOrbParticle = new()
    {
        Shape = ParticleShape.Orb,
        DarkColor = new Color(24, 6, 44),
        MainColor = new Color(168, 52, 255),
        CoreColor = new Color(238, 208, 255),
        BloomHalo = true,
        Lifetime = 18,
        Drag = 0.91f
    };

    public static readonly ParticleSystemStyle GelatinousCrimulanOrbParticle = new()
    {
        Shape = ParticleShape.Orb,
        DarkColor = new Color(36, 4, 14),
        MainColor = new Color(242, 34, 68),
        CoreColor = new Color(255, 212, 220),
        BloomHalo = true,
        Lifetime = 18,
        Drag = 0.91f
    };

    public static readonly ParticleSystemStyle GelatinousPurifiedNeedleParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(18, 28, 46),
        MainColor = new Color(118, 242, 255),
        CoreColor = Color.White,
        Lifetime = 15,
        Drag = 0.90f,
        StretchBySpeed = 5.6f
    };
}

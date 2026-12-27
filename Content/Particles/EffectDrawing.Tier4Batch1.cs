#nullable enable
using Microsoft.Xna.Framework;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public static readonly ParticleSystemStyle SulphurAcidOrbParticle = new()
    {
        Shape = ParticleShape.Orb,
        DarkColor = new Color(18, 28, 10),
        MainColor = new Color(142, 245, 36),
        CoreColor = new Color(238, 255, 186),
        BloomHalo = true,
        Lifetime = 19,
        Drag = 0.91f
    };

    public static readonly ParticleSystemStyle SulphurSawSparkParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(26, 28, 16),
        MainColor = new Color(188, 255, 62),
        CoreColor = new Color(248, 255, 224),
        Lifetime = 14,
        Drag = 0.89f,
        StretchBySpeed = 5.8f
    };

    public static readonly ParticleSystemStyle PrimordialAshFlameParticle = new()
    {
        Shape = ParticleShape.Orb,
        DarkColor = new Color(8, 2, 4),
        MainColor = new Color(168, 22, 26),
        CoreColor = new Color(255, 138, 28),
        BloomHalo = false,
        Lifetime = 21,
        Drag = 0.92f
    };

    public static readonly ParticleSystemStyle PrimordialEmberSparkParticle = new()
    {
        Shape = ParticleShape.StarShard,
        DarkColor = new Color(24, 4, 8),
        MainColor = new Color(255, 118, 24),
        CoreColor = new Color(255, 242, 198),
        AlignToVelocity = false,
        AngularVelocity = 0.22f,
        BloomHalo = true,
        Lifetime = 19,
        Drag = 0.91f
    };

    public static readonly ParticleSystemStyle BrimstoneFlameNeedleParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(14, 2, 6),
        MainColor = new Color(224, 38, 32),
        CoreColor = new Color(255, 178, 64),
        Lifetime = 15,
        Drag = 0.90f,
        StretchBySpeed = 5.8f
    };
}

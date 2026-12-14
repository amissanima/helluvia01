#nullable enable
using System;
using Microsoft.Xna.Framework;

namespace helluvia01.Content.Mechanics.Equipment;

// All material tuning is here; no graphics resources or item registration in the profile.
public sealed record EquipmentMaterialProfile(Color Low, Color Mid, Color High, float Speed,
    float Opacity, float GlowIntensity, float GlowThreshold, float GlowRadius, bool Erosion = false)
{
    public int FallbackDye { get; init; }
    // Additive light, separate from the diffuse cloth and from the optional GPU pass.
    public float EmissionStrength { get; init; } = 0.18f;
    public float HaloStrength { get; init; } = 0f;
    public float GpuEmissionStrength { get; init; } = 0.25f;
    public bool ReflectiveOnly { get; init; }
    // Use the original albedo rather than white embroidery pixels. Covers every opaque
    // pixel in each equipped part, preserving shadows, texture and the original alpha.
    public bool TexturedSheen { get; init; }
    public float TexturedGpuMix { get; init; } = .08f;
    public float SheenNeutralization { get; init; } = .35f;
    // Diffuse fabric reflection parameters; never adds opacity or light outside the garment.
    public float PaletteStrength { get; init; } = .52f;
    public float ReflectionLift { get; init; } = .065f;
    public const bool Enabled = true;
    public const int RefreshTicks = 3;
    public const int RetainTicks = 120;
    public Color At(float time, int band)
    {
        float phase = time * Speed + band * MathHelper.TwoPi / 3f;
        float w = (MathF.Sin(phase) + 1f) * .5f;
        return w < .5f ? Color.Lerp(Low, Mid, w * 2f) : Color.Lerp(Mid, High, (w - .5f) * 2f);
    }
}

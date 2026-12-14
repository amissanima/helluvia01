#nullable enable
using Microsoft.Xna.Framework;
using helluvia01.Content.Particles;

namespace helluvia01.Content.NPCs.Town;

/// <summary>All witch-specific tuning. No changes to the common NPC or screen-effect pipeline.</summary>
internal static class WitchOccultProfile
{
    public const int LocalCanvas = 160;
    public const int MaxVisibleWitches = 4;
    public const float VisualRange = 1400f;
    public const float EdgeOpacity = 0.26f;
    public const int EdgePixels = 3;
    public const float ErosionProgress = 0.13f;
    public const float ErosionWidth = 0.065f;
    public const float ErosionNoise = 20f;
    public const float GlowDarksIntensity = 0.16f;
    public const float GlowDarksRadius = 2.0f;
    public const float GlowDarksThreshold = 0.40f;
    public const int GlyphPeriod = 148;
    public const int GlyphLifetime = 46;
    public const float GlyphSize = 12f;
    public const float GlyphOpacity = 0.52f;
    public const int PixelPeriod = 271;
    public const int PixelLifetime = 9;
    public const float PixelIntensity = 0.16f;
    public const float PixelStreak = 0.035f;
    public const int MoodPollTicks = 90;
    public const double UnhappyPrice = 1.0;
    public const float FogRadius = 62f;
    public const float FogHeight = 43f;
    public const float FogOpacity = 0.37f;
    public const float FogDensity = 0.47f;
    public const float FogTurbulence = 0.72f;
    public const int CastWindup = 12;
    public const int CastLifetime = 38;
    public const float TargetRange = 650f;
    public const float SealRadius = 24f;
    public const float LightningHeight = 260f;
    public const float RayWidth = 26f;
    public const float PolymorphChance = 0.035f;
    public const int PolymorphCooldownTicks = 600;
    public static readonly Color Ink = new(18, 3, 13);
    public static readonly Color Crimson = new(183, 28, 62);
    public static readonly Color Rose = new(240, 115, 145);
    public static readonly Color Ivory = new(255, 222, 233);
    public static readonly EffectDrawing.OccultSealProfile Seal = new(
        Foreshorten: 0.48f, FlashIntensity: 0.42f, FlashScaleMult: 1.3f,
        RingThickness: 1.4f, PentagramThickness: 1.65f);
}

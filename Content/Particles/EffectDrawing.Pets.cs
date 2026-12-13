using Microsoft.Xna.Framework;
using Terraria;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    // Multipliers for lit, premultiplied companion sprites in the world batch.
    public sealed record CompanionSpritePreset(float Breath = .018f, float Frequency = .09f,
        float BubbleStrain = .07f, float StrainResponse = .2f, float MaxTilt = .24f,
        float RainAngle = .075f, float RockHeight = 1f, float ReferenceRadius = 35f,
        float HeartRise = .7f, float BubbleRise = .55f, float SplashRise = .3f,
        float DustRecoil = .12f, byte HeartTicks = 40, byte StarTicks = 48,
        int StarCount = 3, float StarOrbit = 13f, float StarSize = 11f);
    public sealed record PetWarmthPreset(ushort Duration = 30 * 60, int FadeTicks = 45,
        float Diameter = 84f, float HaloOpacity = .32f)
    {
        public Color Amber { get; init; } = new(255, 149, 56);
        public Color Honey { get; init; } = new(255, 224, 153);
        public float Strength(int remaining) => MathHelper.Clamp(remaining / (float)FadeTicks, 0, 1);
    }
    public static PetWarmthPreset PetWarmth { get; } = new();
    public static void DrawPetWarmth(Vector2 center, int remaining)
    {
        var preset = PetWarmth;
        var bloom = SoftBloomCircle;
        float pulse = .65f + .15f * System.MathF.Sin(Main.GlobalTimeWrappedHourly * 4f);
        DrawCrimsonPulseSprite(bloom, center - Main.screenPosition, bloom.Size() / 2,
            0, preset.Diameter / bloom.Width, Vector2.Zero, pulse, preset.Strength(remaining) * preset.HaloOpacity,
            glowColor: preset.Amber, coreColor: preset.Honey);
    }
    public static CompanionSpritePreset CompanionSprites { get; } = new();
}

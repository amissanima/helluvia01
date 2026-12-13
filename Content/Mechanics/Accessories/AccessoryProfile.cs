#nullable enable
using Microsoft.Xna.Framework;
using helluvia01.Content.UI;

namespace helluvia01.Content.Mechanics.Accessories;

public abstract record AccessoryProfile;
public abstract record AccessoryVisualProfile;

public sealed record GrazeProfile(
    float Margin = 12f,
    int CooldownTicks = 60,
    float MinimumSpeed = 1.5f,
    float MaximumHitboxExtent = 64f,
    float MaximumSampleStep = 100f,
    float TrackingRadius = 400f,
    float SearchRadius = 900f,
    float NominalDpsFraction = 0.28f,
    int MinimumWeaponInterval = 12,
    int MaximumWeaponInterval = 60,
    int MaximumDamage = 20000);

public sealed record MothVisualProfile(
    float WingSpan = 19f,
    float FollowRadius = 34f,
    float MaxSpeed = 18f,
    float Acceleration = 0.14f,
    float Drag = 0.91f,
    float TeleportDistance = 220f,
    float FlutterFrequency = 3f,
    int PerchDelay = 240,
    int DiveTicks = 12,
    float BloomIntensity = 0.13f,
    float DustIntensity = 0.34f,
    int PollenSampleInterval = 5,
    int PollenCount = 5) : AccessoryVisualProfile;

public sealed record NocturnalSilkProfile(GrazeProfile Graze, MothVisualProfile Visual,
    int NeedleDelayTicks = 12, float NeedleSpeed = 22f, int NeedleLifetime = 100) : AccessoryProfile
{
    public static readonly NocturnalSilkProfile Default = new(new(), new());
}

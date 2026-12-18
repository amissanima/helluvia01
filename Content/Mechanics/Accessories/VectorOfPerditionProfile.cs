#nullable enable
using Microsoft.Xna.Framework;

namespace helluvia01.Content.Mechanics.Accessories;

public sealed record VectorDashProfile(
    float DashSpeed = 19.5f,
    int DashDurationTicks = 13,
    int CooldownTicks = 33,               // ~0.55 сек
    int VerticalRamCooldownTicks = 45,    // ~0.75 сек после вертикального тарана
    int RamImmuneTicks = 14,
    int BaseRamDamage = 520,
    int DefenseBonus = 10,
    float WingFlightRestoreFraction = 0.15f,
    int ShatteredShellTicks = 240,
    int ShatteredShellDefensePenalty = 15,
    int HitboxInflation = 10,
    bool AllowDiagonals = true,
    float ExitVelocityRetention = 0.35f,
    bool CanRamEnemies = true,
    bool GrantHellImmunities = true);

public sealed record VectorVisualProfile(
    Color CoreColor,
    Color EdgeColor,
    float BloomIntensity = 0.18f,
    int ReadyPulseTicks = 16,
    int EmberBurstCount = 14,
    bool UseHellTrail = true) : AccessoryVisualProfile
{
    public static readonly VectorVisualProfile Default = new(
        CoreColor: new Color(255, 118, 36),
        EdgeColor: new Color(186, 28, 44),
        UseHellTrail: true);

    public static readonly VectorVisualProfile Ashen = new(
        CoreColor: new Color(215, 92, 62),
        EdgeColor: new Color(142, 24, 38),
        BloomIntensity: 0.10f,
        ReadyPulseTicks: 12,
        EmberBurstCount: 6,
        UseHellTrail: false);
}

public abstract record AxisDashAccessoryProfile(
    VectorDashProfile Dash,
    VectorVisualProfile Visual) : AccessoryProfile;

public sealed record AshenVectorProfile(
    VectorDashProfile Dash,
    VectorVisualProfile Visual) : AxisDashAccessoryProfile(Dash, Visual)
{
    public static readonly AshenVectorProfile Default = new(
        Dash: new VectorDashProfile(
            DashSpeed: 15.5f,
            DashDurationTicks: 10,
            CooldownTicks: 48,            // ~0.80 сек
            VerticalRamCooldownTicks: 48,
            RamImmuneTicks: 0,
            BaseRamDamage: 0,
            DefenseBonus: 2,
            WingFlightRestoreFraction: 0f,
            AllowDiagonals: true,
            ExitVelocityRetention: 0.30f,
            CanRamEnemies: false,
            GrantHellImmunities: false),
        Visual: VectorVisualProfile.Ashen);
}

public sealed record VectorOfPerditionProfile(
    VectorDashProfile Dash,
    VectorVisualProfile Visual) : AxisDashAccessoryProfile(Dash, Visual)
{
    public static readonly VectorOfPerditionProfile Default = new(new(), VectorVisualProfile.Default);
}
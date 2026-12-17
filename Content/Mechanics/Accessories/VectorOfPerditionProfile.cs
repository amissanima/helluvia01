#nullable enable
using Microsoft.Xna.Framework;

namespace helluvia01.Content.Mechanics.Accessories;

public sealed record VectorDashProfile(
    float DashSpeed = 24f,
    int DashDurationTicks = 13,
    int CooldownTicks = 33,               // ~0.55 сек обычный кулдаун
    int VerticalRamCooldownTicks = 45,    // ~0.75 сек после вертикального тарана
    int RamImmuneTicks = 14,              // 14 кадров i-frames при пролёте сквозь врага
    int BaseRamDamage = 520,              // Скейлится от сильнейшего класса (вкл. Барда/Хилера из Ragnarok)
    int DefenseBonus = 10,
    float WingFlightRestoreFraction = 0.15f,
    int ShatteredShellTicks = 240,        // 4 сек
    int ShatteredShellDefensePenalty = 15,
    int HitboxInflation = 10,
    bool AllowDiagonals = true,
    float ExitVelocityRetention = 0.42f);

public sealed record VectorVisualProfile(
    Color CoreColor,
    Color EdgeColor,
    float BloomIntensity = 0.18f,
    int ReadyPulseTicks = 16,
    int EmberBurstCount = 14) : AccessoryVisualProfile
{
    public static readonly VectorVisualProfile Default = new(
        CoreColor: new Color(255, 118, 36),
        EdgeColor: new Color(186, 28, 44));
}

public sealed record VectorOfPerditionProfile(
    VectorDashProfile Dash,
    VectorVisualProfile Visual) : AccessoryProfile
{
    public static readonly VectorOfPerditionProfile Default = new(new(), VectorVisualProfile.Default);
}
#nullable enable
namespace helluvia01.Content.Mechanics.Accessories;

public sealed record DeferredDamageProfile(
    int DeferredPercent = 20,
    int CapacityPercentOfMaxLife = 50, int RescueMinimumFreePercent = 50,
    int OutOfCombatTicks = 600, int ShardCount = 10,
    float ShardSpeed = 17f, float ShardDamagePerCapacity = 0.25f,
    int ShardMaxDamage = 120, int ShardLifetimeTicks = 35,
    int MinimumMaxLife = 101);

public sealed record GlassHeartVisualProfile(
    float HeartSize = 25f, float HeartOffsetX = 29f, float HeartOffsetY = -17f,
    float BobAmplitude = 2.2f, float BloomIntensity = 0.13f,
    int ShardLifetime = 24, int LastHitDisplayTicks = 210,
    int HudRightMargin = 30, int HudBottomMargin = 90,
    int HudWidth = 264, int HudHeight = 126) : AccessoryVisualProfile;

public sealed record GlassHeartProfile(DeferredDamageProfile Damage, GlassHeartVisualProfile Visual) : AccessoryProfile
{
    public static readonly GlassHeartProfile Default = new(new(), new());
}

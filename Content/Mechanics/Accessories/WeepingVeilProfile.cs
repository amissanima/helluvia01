#nullable enable
using System;

namespace helluvia01.Content.Mechanics.Accessories;

public sealed record WeepingVeilHealingProfile(
    int PotionHealingBonusPercent = 15,
    int HealthPerTear = 35,
    int MaximumTears = 6,
    int TearBaseDamage = 50,
    int TearDamageCap = 90,
    int ProcCooldownTicks = 600,
    int TearLifetime = 150,
    float TearSearchRadius = 640f,
    float TearSpeed = 11f);

public sealed record WeepingVeilVisualProfile(
    int Segments = 24,
    float SegmentLength = 2.85f,
    float ClothWidth = 45f,
    float AnchorX = 7f,
    float AnchorY = -15f,
    float Drag = 0.88f,
    float Gravity = 0.18f,
    float Wind = 0.10f,
    int ConstraintIterations = 6,
    float Opacity = 0.76f,
    float ResetDistance = 112f) : AccessoryVisualProfile;

public sealed record WeepingVeilProfile(WeepingVeilHealingProfile Healing, WeepingVeilVisualProfile Visual) : AccessoryProfile
{
    public static readonly WeepingVeilProfile Default = new(new(), new());

    public static int BonusHealing(int baseHealing, int percent) =>
        (int)Math.Clamp((long)Math.Max(0, baseHealing) * Math.Max(0, percent) / 100L, 0L, int.MaxValue);

    public static int TearCount(int actualHealing, WeepingVeilHealingProfile cfg) => actualHealing <= 0 ? 0 :
        (int)Math.Min(Math.Max(0, cfg.MaximumTears), 1L + (actualHealing - 1L) / Math.Max(1, cfg.HealthPerTear));
}

#nullable enable
using Microsoft.Xna.Framework;

namespace helluvia01.Content.Mechanics.Accessories;

/// <summary>
/// Параметры физики крюка DDNet/KoG, пересчитанные с 50 Гц (масштаб 1x) на 60 Гц Terraria (масштаб 1.5x).
/// </summary>
public sealed record KogHookPhysicsProfile(
    float HookLengthPx = 570f,            // 380 * 1.5
    float HookDeadzonePx = 69f,           // 46 * 1.5
    float HookFireSpeed = 100f,           // 80 * 1.5 * (50/60) -> 95 ms до макс. длины
    float HookDragAccel = 3.125f,         // 3.0 * 1.5 * (50/60)^2
    float HookDragSpeed = 18.75f,         // 15.0 * 1.5 * (50/60)
    float DownwardPullFactor = 0.30f,     // DDNet: HookVel.y > 0 -> * 0.3f
    float HorizontalWithInputFactor = 0.95f,
    float HorizontalAgainstInputFactor = 0.75f,
    float AirControlSpeed = 6.25f,        // 5.0 * 1.5 * (50/60)
    float AirControlAccel = 1.5625f,      // 1.5 * 1.5 * (50/60)^2
    float NeutralAirFriction = 0.95816f,  // 0.95^(50/60)
    float MaxPreservedSpeed = 42f,        // Верхний предохранитель от вылета за пределы коллизий
    int HookDurationTicks = 75,           // 1.25 сек (стандарт DDNet/KoG)
    bool EndlessHook = false,             // true = режим Endless Hook (как в зонах KoG)
    bool SpikesAreUnhookable = true,      // Шипы отталкивают крюк как unhookable-тайлы
    bool AllowPlatformHook = false,       // В DDNet/KoG платформы/проходимые тайлы не хукаются
    int BhopGraceTicks = 4,               // Окно сохранения инерции при мгновенном прыжке от пола
    float RaycastStepPx = 4f);

public sealed record KogHookVisualProfile(
    Color ShadowColor,
    Color ChainColor,
    Color CoreColor,
    Color OverspeedColor,
    Color UnhookableColor,
    float ChainWidthPx = 4.2f,
    float HeadSizePx = 18f,
    float BloomIntensity = 0.20f,
    int LatchBurstCount = 8,
    int ImpactFxTicks = 14) : AccessoryVisualProfile
{
    public static readonly KogHookVisualProfile Default = new(
        ShadowColor: new Color(10, 14, 24),
        ChainColor: new Color(72, 198, 255),
        CoreColor: new Color(242, 252, 255),
        OverspeedColor: new Color(255, 206, 92),
        UnhookableColor: new Color(245, 58, 78));
}

public sealed record KogHookProfile(
    KogHookPhysicsProfile Physics,
    KogHookVisualProfile Visual) : AccessoryProfile
{
    public static readonly KogHookProfile Default = new(new(), KogHookVisualProfile.Default);
}
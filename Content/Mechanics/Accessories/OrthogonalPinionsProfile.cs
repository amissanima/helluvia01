#nullable enable
using Microsoft.Xna.Framework;

namespace helluvia01.Content.Mechanics.Accessories;

/// <summary>
/// Параметры абсолютной ортогональной (4-направленной) физики крыльев:
/// мгновенное ускорение, нулевое трение/инерция и полная блокировка диагоналей.
/// </summary>
public sealed record OrthogonalFlightProfile(
    float HorizontalSpeed = 24f,        // ~122 mph по X (влево/вправо)
    float VerticalSpeed = 22f,          // ~112 mph по Y (вверх/вниз, поверх terminal fall speed)
    float OutOfFuelFallSpeed = 14f,     // Чисто вертикальное падение при исчерпании запаса полёта
    int FlyTimeTicks = 360,             // 6.0 секунд активного полёта (сбрасывается при касании земли)
    float HoverFuelDrainPerTick = 0.25f,// Мягкий расход при неподвижном зависании в воздухе
    bool InfiniteFlight = false,        // true = бесконечный полёт даже без Soaring Insignia
    int TurnAudioCooldownTicks = 6,     // Защита от спама звука при быстром переключении осей
    float MaxTrailSegmentDistPx = 180f  // Порог телепорта для сброса шлейфа
);

public sealed record OrthogonalVisualProfile(
    Color ShadowColor,
    Color PrimaryColor,
    Color VerticalColor,
    Color CoreColor,
    float TrailWidthPx = 7.5f,
    int TrailLifetimeTicks = 18,
    int TurnSnapFxTicks = 14,
    float BloomIntensity = 0.20f,
    int SnapBurstCount = 8) : AccessoryVisualProfile
{
    public static readonly OrthogonalVisualProfile Default = new(
        ShadowColor: new Color(10, 14, 26),
        PrimaryColor: new Color(72, 224, 255),
        VerticalColor: new Color(255, 212, 108),
        CoreColor: new Color(246, 253, 255));
}

public sealed record OrthogonalPinionsProfile(
    OrthogonalFlightProfile Flight,
    OrthogonalVisualProfile Visual) : AccessoryProfile
{
    public static readonly OrthogonalPinionsProfile Default = new(new(), OrthogonalVisualProfile.Default);
}

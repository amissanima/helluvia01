#nullable enable
using Microsoft.Xna.Framework;

namespace helluvia01.Content.UI;

public interface ICustomTooltipItem
{
    TooltipProfile? Tooltip { get; }
}

public sealed record TooltipProfile(
    Color PrimaryColor,
    Color DarkColor,
    Color HighlightColor,
    Color? AuraColor = null,
    Color? OutlineColor = null,
    float WaveSpeed = 4.2f,
    float BobAmplitude = 1.0f,
    int EmberCount = 12,
    bool ShowDivider = true,
    float DividerWidth = 340f,
    string? AbilityMarker = "◈",
    // Новые параметры карточки реликвии:
    bool UseCustomCard = true,
    Color? CardBackground = null,
    bool ShowRuneWatermark = true,
    float WatermarkSpinSpeed = 0.28f,
    bool ShowCornerFlares = true,
    bool AbilityCardHighlight = true,
    string? QuoteMarker = "«"
);
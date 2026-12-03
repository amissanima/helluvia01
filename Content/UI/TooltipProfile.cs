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
    float WaveSpeed = 4.8f,
    float BobAmplitude = 0.8f,
    int EmberCount = 6,
    bool ShowDivider = true,
    float DividerWidth = 260f,
    string? AbilityMarker = "❖"
);
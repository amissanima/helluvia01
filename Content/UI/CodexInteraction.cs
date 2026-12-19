using System;

namespace helluvia01.Content.UI;

internal static class CodexLayout
{
    internal const int Margin = 12;
    internal const int MinimumWidth = 560;
    internal const int MinimumHeight = 350;
    internal const int DefaultWidth = 900;
    internal const int DefaultHeight = 570;

    // All panel geometry uses these canvas units; rendering and input share the fit scale.
    internal static (float Scale, int Width, int Height) Fit(int viewportWidth, int viewportHeight)
    {
        float scale = Math.Min(1f, Math.Min(Math.Max(1, viewportWidth) / (float)(MinimumWidth + 2 * Margin),
            Math.Max(1, viewportHeight) / (float)(MinimumHeight + 2 * Margin)));
        return (scale, Math.Max(MinimumWidth, (int)(viewportWidth / scale) - 2 * Margin),
            Math.Max(MinimumHeight, (int)(viewportHeight / scale) - 2 * Margin));
    }

    internal static int Scroll(int offset, int wheelSteps, int itemCount, int capacity) =>
        Math.Clamp(offset - wheelSteps, 0, Math.Max(0, itemCount - capacity));

    internal static int OffsetFromThumb(int position, int travel, int maxOffset) =>
        (int)MathF.Round(Math.Clamp(position / (float)Math.Max(1, travel), 0f, 1f) * maxOffset);
}

internal enum CodexTarget { Outside, Card, Bind, Unbind }
internal enum CodexAction { None, Inspect, Bind, Unbind, ToggleSeal }
internal readonly record struct CodexPointerFrame(bool LeftPressed, bool RightPressed, bool BlocksPointer);

internal sealed class CodexPointer
{
    private bool _leftWasDown, _rightWasDown, _ownsLeft, _ownsRight;

    internal CodexPointerFrame Update(bool inside, bool leftDown, bool rightDown)
    {
        bool leftPressed = inside && leftDown && !_leftWasDown;
        bool rightPressed = inside && rightDown && !_rightWasDown;
        _leftWasDown = leftDown;
        _rightWasDown = rightDown;
        _ownsLeft = leftDown && (_ownsLeft || leftPressed);
        _ownsRight = rightDown && (_ownsRight || rightPressed);
        return new(leftPressed, rightPressed, inside || _ownsLeft || _ownsRight);
    }
}

internal static class CodexInteraction
{
    internal static CodexAction Resolve(bool leftPressed, bool rightPressed, CodexTarget target, bool canSeal)
    {
        if (target == CodexTarget.Outside)
            return CodexAction.None;
        if (rightPressed)
            return canSeal ? CodexAction.ToggleSeal : CodexAction.None;
        if (!leftPressed)
            return CodexAction.None;
        return target switch
        {
            CodexTarget.Bind => CodexAction.Bind,
            CodexTarget.Unbind => CodexAction.Unbind,
            _ => CodexAction.Inspect
        };
    }
}

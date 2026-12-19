using helluvia01.Content.UI;

static void Equal<T>(T expected, T actual, string label)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new InvalidOperationException($"{label}: expected {expected}, got {actual}");
}

Equal(CodexAction.ToggleSeal, CodexInteraction.Resolve(false, true, CodexTarget.Card, true), "Right-click eligible pact");
Equal(CodexAction.None, CodexInteraction.Resolve(false, true, CodexTarget.Card, false), "Right-click ineligible pact or Heresy");
Equal(CodexAction.None, CodexInteraction.Resolve(false, true, CodexTarget.Unbind, false), "Right-click unbind control does not remove a rank");
Equal(CodexAction.ToggleSeal, CodexInteraction.Resolve(true, true, CodexTarget.Unbind, true), "Simultaneous clicks cannot unbind a seal target");
Equal(CodexAction.Unbind, CodexInteraction.Resolve(true, false, CodexTarget.Unbind, true), "Left-click explicit unbind");
Equal(CodexAction.Bind, CodexInteraction.Resolve(true, false, CodexTarget.Bind, true), "Left-click explicit bind");
Equal(CodexAction.Inspect, CodexInteraction.Resolve(true, false, CodexTarget.Card, true), "Left-click row only inspects");
Equal(CodexAction.None, CodexInteraction.Resolve(true, true, CodexTarget.Outside, true), "Outside clicks do not affect a row");
var pointer = new CodexPointer();
var frame = pointer.Update(true, true, false);
Equal(new CodexPointerFrame(true, false, true), frame, "Initial press inside captures world/UI input");
frame = pointer.Update(false, true, false);
Equal(new CodexPointerFrame(false, false, true), frame, "Held left button stays captured outside or after closing");
frame = pointer.Update(false, false, false);
Equal(new CodexPointerFrame(false, false, false), frame, "Release outside clears capture");
frame = pointer.Update(false, false, true);
Equal(new CodexPointerFrame(false, false, false), frame, "A press outside does not start capture");
frame = pointer.Update(true, false, true);
Equal(new CodexPointerFrame(false, false, true), frame, "Entering while holding right does not issue a seal request");
frame = pointer.Update(true, false, false);
Equal(new CodexPointerFrame(false, false, true), frame, "Hover inside locks vanilla wheel even with no buttons down");
frame = pointer.Update(true, false, true);
Equal(new CodexPointerFrame(false, true, true), frame, "Fresh right press inside issues one seal request");
frame = pointer.Update(false, false, true);
Equal(new CodexPointerFrame(false, false, true), frame, "Right press remains captured until released");
var small = CodexLayout.Fit(400, 300);
Equal(true, small.Scale < 1, "Small logical viewports scale down");
Equal(true, small.Width >= CodexLayout.MinimumWidth, "Small viewport keeps panel controls at design width");
Equal(true, small.Height >= CodexLayout.MinimumHeight, "Small viewport keeps both scroll panes usable");
Equal(true, small.Width * small.Scale <= 400 && small.Height * small.Scale <= 300, "Scaled interface remains inside the viewport");
Equal(1f, CodexLayout.Fit(1366, 768).Scale, "Typical viewport honors Terraria scale");
Equal(4, CodexLayout.Scroll(5, 1, 30, 6), "Wheel up moves one row");
Equal(24, CodexLayout.Scroll(23, -3, 30, 6), "Wheel stops at the last complete page");
Equal(0, CodexLayout.Scroll(9, 0, 2, 6), "Filtering clamps an existing offset");
Equal(0, CodexLayout.OffsetFromThumb(-10, 20, 8), "Dragging above the track selects the first row");
Equal(8, CodexLayout.OffsetFromThumb(25, 20, 8), "Dragging below the track selects the last row");
Equal(4, CodexLayout.OffsetFromThumb(10, 20, 8), "Dragging retains the fractional track position");
Console.WriteLine("Codex row actions, pointer ownership, viewport and scrolling passed.");

using Duxel.Core;

// The full Gallery places the slider below several live code samples. Resolve
// its final bounds before starting a sweep, a drag or an idle measurement.
internal sealed class LinuxSliderTarget
{
    private bool _revealRequested;
    private double _settlesAt;

    internal bool TryGetBounds(UiImmediateContext ui, out UiRect bounds)
    {
        bounds = default;
        if (ui.GetTime() < _settlesAt)
            return false;

        var tree = ui.AccessibilityTree ?? throw new InvalidOperationException("Slider verification requires an accessibility tree.");
        var slider = tree.CaptureSnapshot().Elements.Single(element =>
            element.Node.Role == UiAccessibilityRole.Slider && element.Node.Name == "진행률");
        bounds = slider.Node.Bounds;
        if (slider.Node.Offscreen || bounds.Width <= 0 || bounds.Height <= 0)
        {
            if (!_revealRequested)
            {
                if (tree.RequestAction(slider.Node.Id, slider.RuntimeId, UiAccessibilityAction.ScrollIntoView, wait: false)
                    != UiAccessibilityResult.Success)
                    throw new InvalidOperationException("Could not reveal the Gallery slider.");
                _revealRequested = true;
            }
            return false;
        }

        if (!_revealRequested)
            return true;

        // Scrollbar hold and fade depend on elapsed time, not on frame count.
        var motion = new UiScrollbarMotionOptions();
        _settlesAt = ui.GetTime() + motion.HoldSeconds + motion.Exit.DurationSeconds;
        _revealRequested = false;
        return false;
    }
}

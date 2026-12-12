namespace Duxel.Core;

public sealed partial class UiImmediateContext
{
    private OwnedSurfaceCapture? _ownedSurfaceCapture;

    private UiPresentationLayers ActivePresentationLayers => _ownedSurfaceCapture?.Layers ?? _presentationLayers;
    private UiOwnedPopupCapturePolicy ActiveOwnedSurfacePolicy => _ownedSurfaceCapture?.Popup.CapturePolicy ?? UiOwnedPopupCapturePolicy.Inherit;

    internal bool IsCurrentSurfaceCaptureExcluded => ActiveOwnedSurfacePolicy switch
    {
        UiOwnedPopupCapturePolicy.Exclude => true,
        UiOwnedPopupCapturePolicy.Allow => false,
        _ => IsWindowCaptureExcluded
    };

    internal UiOwnedPopupCapturePolicy ResolveOwnedCapturePolicy(UiOwnedPopupCapturePolicy requested, string surface)
    {
        if (requested == UiOwnedPopupCapturePolicy.Inherit ||
            (requested == UiOwnedPopupCapturePolicy.Exclude) == IsCurrentSurfaceCaptureExcluded)
            return UiOwnedPopupCapturePolicy.Inherit;
        if (!HostSupportsOwnedPopupCapturePolicy || !HostSupportsBitmapPopups)
            throw new NotSupportedException($"This platform cannot apply an independent capture policy to {surface}.");
        return requested;
    }

    private sealed record OwnedSurfaceCapture(InteractivePaintCapture Paint, UiPresentationLayers Layers,
        UiOwnedMenuPopup Popup, int Tier, OwnedSurfaceCapture? Parent, UiRect? PreferredBounds);

    private OwnedSurfaceCapture BeginOwnedSurfaceCapture(UiPaintGroup group, string id, UiRect viewport,
        UiOwnedPopupCapturePolicy policy, bool inputEnabled, UiRect? preferredBounds = null)
    {
        var bounds = OwnedMenuPopupBounds(viewport, ContentScale);
        var rasterBounds = LogicalOwnedSurfaceBounds(bounds);
        var capture = BeginInteractivePaintGroup(group, rasterBounds, cropToPaint: true);
        var layers = capture.Binding.OwnedSurfaceLayers ??= new(retainPresentation: false);
        layers.Reset(rasterBounds, _whiteTexture, GetDrawListSharedData(), LayerCache.Lifetime);
        var popup = new UiOwnedMenuPopup(id, bounds, null, null, InputEnabled: inputEnabled,
            BitmapPresentation: true, CapturePolicy: policy);
        return _ownedSurfaceCapture = new(capture, layers, popup, _popupTierDepth, _ownedSurfaceCapture, preferredBounds);
    }

    private void EndOwnedSurfaceCapture(OwnedSurfaceCapture capture, bool completed)
    {
        _ownedSurfaceCapture = capture.Parent;
        EndInteractivePaintGroup(capture.Paint, completed, 1, ownedPopup: capture.Popup,
            ownedSurfaceLayers: capture.Layers, preferredOwnedBounds: capture.PreferredBounds);
    }

    private UiRect LogicalOwnedSurfaceBounds(PlatformPopupBounds bounds) => new(bounds.X / ContentScale, bounds.Y / ContentScale,
        bounds.Width / ContentScale, bounds.Height / ContentScale);

    private (UiRect Logical, PlatformPopupBounds Pixels)? ResolveOwnedSurfaceRaster(IReadOnlyList<UiDrawList> lists,
        UiRect viewport, PlatformPopupBounds viewportPixels, UiRect? preferredBounds)
    {
        UiRect? painted = null;
        foreach (var list in lists)
        {
            if (list.Scene3D is not null)
                return (viewport, viewportPixels);
            foreach (ref readonly var command in list.Commands.AsSpan())
            {
                if (command.ElementCount == 0 && command.ProjectedGlyphs is null && command.Callback is null)
                    continue;
                var clip = command.ClipRect with { X = command.ClipRect.X + command.Translation.X,
                    Y = command.ClipRect.Y + command.Translation.Y };
                var bounds = command.HasBounds && (command.Callback is null || command.ProjectedGlyphs is not null)
                    ? UiDrawListBuilder.GetEffectiveSchedulingBounds(in command) : clip;
                var visible = IntersectRect(viewport, bounds);
                if (visible.Width > 0 && visible.Height > 0)
                    painted = painted is { } accumulated ? UiDrawListBuilder.Union(accumulated, visible) : visible;
            }
        }
        if (painted is not { } content)
            return null;

        // Preserve raster coverage at fractional edges. A settled sheet's extent also
        // keeps the bitmap size stable when the moving edge is clipped during entry.
        var expanded = PadOwnedSurfaceBounds(content);
        if (preferredBounds is { } preferred)
            expanded = UiDrawListBuilder.Union(expanded, preferred);
        var rounded = OwnedMenuPopupBounds(IntersectRect(viewport, expanded), ContentScale);
        var x = Math.Max(rounded.X, viewportPixels.X);
        var y = Math.Max(rounded.Y, viewportPixels.Y);
        var pixels = new PlatformPopupBounds(x, y,
            Math.Min(rounded.X + rounded.Width, viewportPixels.X + viewportPixels.Width) - x,
            Math.Min(rounded.Y + rounded.Height, viewportPixels.Y + viewportPixels.Height) - y);
        return (LogicalOwnedSurfaceBounds(pixels), pixels);
    }

    private UiRect PadOwnedSurfaceBounds(UiRect bounds)
    {
        var padding = 2 / ContentScale;
        return new(bounds.X - padding, bounds.Y - padding, bounds.Width + padding * 2, bounds.Height + padding * 2);
    }

    private void ReplayOwnedSurface(UiPaintGroup group, string id, UiPaintGroup.Binding source, UiRect destination,
        UiRect viewport, UiOwnedPopupCapturePolicy policy, float opacity, UiColor backdrop = default, UiRect? preferredBounds = null)
    {
        var visible = preferredBounds.HasValue || backdrop.Rgba >> 24 != 0 ? viewport : IntersectRect(viewport, destination);
        if (visible.Width <= 0 || visible.Height <= 0)
            return;

        var capture = BeginOwnedSurfaceCapture(group, id, visible, policy, inputEnabled: false, preferredBounds);
        var completed = false;
        try
        {
            if (backdrop.Rgba >> 24 != 0)
                AddRectFilled(viewport, backdrop, _whiteTexture);
            if (opacity > 0)
                CompositeInteractivePaintGroup(source, destination, opacity);
            completed = true;
        }
        finally { EndOwnedSurfaceCapture(capture, completed); }
    }
}

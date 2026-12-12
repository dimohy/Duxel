namespace Duxel.Core;

internal readonly record struct UiOwnedMenuPopup(string MenuId, PlatformPopupBounds Bounds, UiOwnedPopupOutline? Outline,
    UiOwnedPopupShadow? Shadow, UiTextureId Output = default, int Tier = 0,
    UiOwnedPopupBlit? Blit = null, byte Opacity = 255, bool InputEnabled = true, UiOwnedPopupPresentationState? Presentation = null,
    bool BitmapPresentation = false, UiOwnedPopupCapturePolicy CapturePolicy = UiOwnedPopupCapturePolicy.Inherit);

internal enum UiOwnedPopupCapturePolicy { Inherit, Exclude, Allow }

internal interface IPlatformOwnedPopupCaptureHost
{
    bool SupportsOwnedPopupCapturePolicy { get; }
    IPlatformOwnedPopup CreateOwnedPopup(UiOwnedPopupCapturePolicy capturePolicy, bool bitmap, bool inputEnabled);
}

internal readonly record struct UiOwnedPopupBlit(PlatformPopupBounds Source, PlatformPopupBounds Destination);

internal sealed class UiOwnedPopupPresentationState
{
    internal volatile bool Submitted;
}

internal interface IPlatformOwnedPopupMotion
{
    void SetMotion(byte opacity, bool inputEnabled);
}

internal interface IPlatformOwnedPopupMotionHost
{
    bool SupportsPopupMotion { get; }
}

internal interface IPlatformOwnedPopupShape
{
    void SetOutline(UiOwnedPopupOutline? outline);
}

internal interface IPlatformBitmapPopupHost
{
    bool SupportsBitmapPopups { get; }
    IPlatformBitmapPopup CreateBitmapPopup(bool inputEnabled);
}

internal interface IPlatformBitmapPopup : IPlatformOwnedPopup
{
    void UploadPremultipliedBgra(ReadOnlySpan<uint> pixels, byte opacity);
    void SetBitmapInputEnabled(bool enabled);
}

// Geometry is local to the native window and measured in physical pixels.
internal readonly record struct UiOwnedPopupOutline(UiRect Bounds, UiCornerRadii Corners, bool CutCorners, UiPolygon? Polygon)
{
    internal static UiOwnedPopupOutline? Create(UiRoundedSurfaceStyle style, UiRect menu, PlatformPopupBounds window,
        float scale, bool clipRectangle = false)
    {
        var radius = style.FitRadius(menu);
        var corners = style.Corners ?? new(radius, radius, style.RoundBottomCorners ? radius : 0,
            style.RoundBottomCorners ? radius : 0);
        if (style.Polygon is null && corners == default && !clipRectangle)
            return null;
        var local = new UiRect(menu.X * scale - window.X, menu.Y * scale - window.Y, menu.Width * scale, menu.Height * scale);
        return new(local, new(corners.TopLeft * scale, corners.TopRight * scale, corners.BottomRight * scale,
            corners.BottomLeft * scale), style.CutCorners, style.Polygon);
    }

    internal List<PlatformPopupBounds> Rectangles()
    {
        var rectangles = new List<PlatformPopupBounds>();
        var polygon = Polygon;
        var capacity = polygon?.Vertices.Length ?? 0;
        Span<float> crossings = capacity <= UiPolygon.MaximumVertices ? stackalloc float[capacity] : new float[capacity];
        for (var row = Pixel(Bounds.Y); row < Pixel(Bounds.Y + Bounds.Height); row++)
        {
            var y = row + .5f - Bounds.Y;
            if (polygon is not null)
            {
                var edges = polygon.ScanlineCrossings(y / Bounds.Height, crossings);
                for (var pair = 0; pair + 1 < edges.Length; pair += 2)
                    AddSpan(row, Bounds.X + edges[pair] * Bounds.Width, Bounds.X + edges[pair + 1] * Bounds.Width);
            }
            else
            {
                var (left, right) = Corners.RowInsets(y, Bounds.Height, CutCorners);
                AddSpan(row, Bounds.X + left, Bounds.X + Bounds.Width - right);
            }
        }
        return rectangles;

        void AddSpan(int row, float start, float end)
        {
            var left = Pixel(start);
            var width = Pixel(end) - left;
            if (width <= 0)
                return;
            if (polygon is null && rectangles.Count > 0)
            {
                var previous = rectangles[^1];
                if (previous.X == left && previous.Width == width && previous.Y + previous.Height == row)
                {
                    rectangles[^1] = previous with { Height = previous.Height + 1 };
                    return;
                }
            }
            rectangles.Add(new(left, row, width, 1));
        }
    }

    internal static bool Same(UiOwnedPopupOutline? previous, UiOwnedPopupOutline? current)
    {
        if (previous == current)
            return true;
        return previous is { Polygon: { } first } left && current is { Polygon: { } second } right &&
            left.Bounds == right.Bounds && left.Corners == right.Corners && left.CutCorners == right.CutCorners &&
            first.SameOutline(second);
    }

    private static int Pixel(float edge) => checked((int)MathF.Ceiling(edge - .5f));
}

public sealed partial class UiImmediateContext
{
    private List<UiOwnedMenuPopup>? _ownedMenuPopups;
    internal bool HostSupportsOwnedMenuPopups { get; set; }
    internal bool HostSupportsOwnedMenuPopupMotion { get; set; }
    internal bool HostSupportsBitmapPopups { get; set; }
    internal bool HostSupportsOwnedPopupCapturePolicy { get; set; }

    private UiRect ResolveDesktopPopupBoundary(UiRect fallback)
        => HostPopupWorkArea is { Width: > 0, Height: > 0 } workArea ? workArea : fallback;

    private void RemoveOwnedPopup(string id)
    {
        if (_ownedMenuPopups is not { } popups)
            return;
        for (var i = popups.Count - 1; i >= 0; i--)
            if (popups[i].MenuId == id)
            {
                popups.RemoveAt(i);
                return;
            }
    }

    internal UiOwnedMenuPopup[] TakeOwnedMenuPopups()
    {
        if (_ownedMenuPopups is not { Count: > 0 } popups)
            return [];
        var result = popups.ToArray();
        if (result.Length > 1)
            Array.Sort(result, static (left, right) => left.Tier.CompareTo(right.Tier));
        popups.Clear();
        return result;
    }

    internal static PlatformPopupBounds OwnedMenuPopupBounds(UiRect menu, float scale)
    {
        var x = checked((int)MathF.Floor(menu.X * scale));
        var y = checked((int)MathF.Floor(menu.Y * scale));
        var right = checked((int)MathF.Ceiling((menu.X + menu.Width) * scale));
        var bottom = checked((int)MathF.Ceiling((menu.Y + menu.Height) * scale));
        return new(x, y, checked(right - x), checked(bottom - y));
    }
}

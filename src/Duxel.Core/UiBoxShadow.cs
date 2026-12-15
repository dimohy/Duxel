namespace Duxel.Core;

public readonly record struct UiShadowLayer(UiVector2 Offset, float BlurRadius, UiColor Color, float Opacity = 1)
{
    internal float ScaleDelta { get; init; }
    internal float Scale => 1 + ScaleDelta;
    // A positive inset selects the Android penumbra. BlurRadius then denotes
    // its finite outset rather than the CSS Gaussian's blur radius.
    internal float PenumbraInset { get; init; }
    internal float PaintSupport => (PenumbraInset > 0 ? BlurRadius : BlurRadius * 2) + 1;

    internal void Validate()
    {
        if (!float.IsFinite(Offset.X) || !float.IsFinite(Offset.Y) || !float.IsFinite(BlurRadius)
            || BlurRadius < 0 || !float.IsFinite(Opacity) || Opacity < 0 || Opacity > 1
            || !float.IsFinite(ScaleDelta) || ScaleDelta < 0
            || !float.IsFinite(PenumbraInset) || PenumbraInset < 0)
            throw new ArgumentOutOfRangeException(nameof(UiShadowLayer));
    }
    internal bool Visible => Color.Rgba >> 24 != 0 && Opacity > 0;
}

/// <summary>Two outer shadows in front-to-back CSS order. Blur uses sigma = radius / 2.</summary>
public readonly record struct UiBoxShadowOptions(UiShadowLayer First, UiShadowLayer Second = default)
{
    internal bool NeedsLightPosition { get; init; }
    internal bool IsProjected => First.ScaleDelta != 0 || Second.ScaleDelta != 0;

    public void Validate()
    {
        First.Validate();
        Second.Validate();
    }
    public UiRect PaintBounds(UiRect bounds)
    {
        Validate();
        var left = 0f;
        var top = 0f;
        var right = 0f;
        var bottom = 0f;
        void Include(UiShadowLayer layer)
        {
            if (!layer.Visible)
                return;
            var support = layer.PaintSupport;
            var horizontal = support + bounds.Width * layer.ScaleDelta * .5f;
            var vertical = support + bounds.Height * layer.ScaleDelta * .5f;
            left = MathF.Max(left, horizontal - layer.Offset.X);
            right = MathF.Max(right, horizontal + layer.Offset.X);
            top = MathF.Max(top, vertical - layer.Offset.Y);
            bottom = MathF.Max(bottom, vertical + layer.Offset.Y);
        }
        Include(First);
        Include(Second);
        return new(bounds.X - left, bounds.Y - top, bounds.Width + left + right, bounds.Height + top + bottom);
    }
}

public enum UiShadowElevation
{
    Shadow2, Shadow4, Shadow8, Shadow16, Shadow28, Shadow64
}

public static class UiFluentShadow
{
    public static UiBoxShadowOptions Resolve(UiFluentColorScheme scheme, UiShadowElevation elevation)
    {
        if ((uint)scheme > 1 || (uint)elevation > 5)
            throw new ArgumentOutOfRangeException(nameof(elevation));
        var blur = elevation switch
        {
            UiShadowElevation.Shadow2 => 2,
            UiShadowElevation.Shadow4 => 4,
            UiShadowElevation.Shadow8 => 8,
            UiShadowElevation.Shadow16 => 16,
            UiShadowElevation.Shadow28 => 28,
            UiShadowElevation.Shadow64 => 64,
            _ => throw new ArgumentOutOfRangeException(nameof(elevation))
        };
        var dark = scheme == UiFluentColorScheme.Dark;
        return new(new(default, blur >= 28 ? 8 : 2, new(0, 0, 0), dark ? .24f : .12f),
            new(new(0, blur * .5f), blur, new(0, 0, 0), dark ? .28f : .14f));
    }
}

/// <summary>Owns shadow texture leases. Borrow for painting and dispose after its consumers.</summary>
public sealed class UiBoxShadow : IDisposable
{
    private UiBoxShadowOptions _options;
    private readonly record struct ShadowLease(UiShadowRasterSource Source,
        UiRasterTextureCache<UiShadowRasterSource, UiShadowTextureProvider>.Lease Texture);
    private readonly List<ShadowLease> _leases = [];
    private bool _disposed;
    public UiBoxShadow(UiBoxShadowOptions options)
    {
        options.Validate();
        _options = options;
    }
    public UiBoxShadowOptions Options
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _options;
        }
        set
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            value.Validate();
            if (_options == value)
                return;
            _options = value;
        }
    }
    internal UiTextureId Acquire(UiRasterTextureCache<UiShadowRasterSource, UiShadowTextureProvider> cache,
        UiVector2 body, float radius, float resolution, UiBoxShadowOptions options, UiPolygon? polygon, UiCornerRadii? corners, bool cutCorners)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        for (var i = _leases.Count - 1; i >= 0; i--)
        {
            var lease = _leases[i];
            if (lease.Texture.Owner is null)
            {
                _leases.RemoveAt(i);
                continue;
            }
            if (!ReferenceEquals(lease.Texture.Owner, cache))
                continue;
            if (lease.Source.Matches(body, radius, resolution, options, polygon, corners, cutCorners))
                return lease.Texture.Use();
            lease.Texture.Dispose();
            _leases.RemoveAt(i);
        }
        var source = new UiShadowRasterSource(body, radius, resolution, options, polygon, corners, cutCorners);
        var created = cache.Acquire(source, source.Width, source.Height);
        _leases.Add(new(source, created));
        return created.Use();
    }

    private void ReleaseLeases()
    {
        foreach (var lease in _leases)
            lease.Texture.Dispose();
        _leases.Clear();
    }
    public void Dispose()
    {
        if (_disposed)
            return;
        ReleaseLeases();
        _disposed = true;
    }
}

internal readonly struct UiShadowTextureProvider : IUiRasterTextureProvider<UiShadowRasterSource>
{
    public static bool SourceEquals(UiShadowRasterSource left, UiShadowRasterSource right) => left.Matches(right);
    public static long Revision(UiShadowRasterSource source) => 0;
    public static UiTextureUpdate Prepare(UiShadowRasterSource source, int width, int height, UiTextureId texture, UiGpuVectorCamera? camera)
        => source.Rasterize().CreateTextureUpdate(texture, width, height);
}

public readonly partial struct UiControlContext
{
    /// <summary>Paint only. Callers reserve Options.PaintBounds and retain the shadow owner.</summary>
    public void BoxShadow(UiBoxShadow shadow, UiRect bounds, float cornerRadius = 0) =>
        _ui.PaintBoxShadow(shadow, bounds, cornerRadius);

    internal void BoxShadowFittingBudget(UiBoxShadow shadow, UiRect bounds, float cornerRadius,
        UiPolygon? polygon = null, UiCornerRadii? corners = null, float scaleY = 1, bool cutCorners = false) =>
        _ui.PaintBoxShadow(shadow, bounds, cornerRadius, fitBudget: true, polygon, corners, scaleY, cutCorners);

    internal void SoftBoxShadow(UiBoxShadowOptions options, UiRect bounds, float cornerRadius, UiCornerRadii? corners = null,
        bool cutCorners = false)
        => _ui.PaintSoftBoxShadow(options, bounds, cornerRadius, corners, cutCorners);
}

public sealed partial class UiDrawListBuilder
{
    internal void AddSoftBoxShadow(UiBoxShadowOptions shadow, UiRect bounds, UiRect paint, float radius,
        UiTextureId texture, UiRect clip, UiCornerRadii? corners, bool cutCorners)
    {
        if (!IsPresentationPass)
            return;
        var offset = checked((uint)_rectFilledPrimitives.Count);
        var first = shadow.First;
        var second = shadow.Second;
        var layers = new UiRect(first.Offset.X, first.Offset.Y, second.Offset.X, second.Offset.Y);
        _rectFilledPrimitives.Add(new(bounds, ShadowColor(first), corners?.TopLeft ?? radius, first.BlurRadius, ShadowColor(second)));
        // The paired shadow record already has room for the remaining three radii.
        // The sign bits mark the custom contour and whether its corners are cut.
        _rectFilledPrimitives.Add(corners is { } custom
            ? new(layers, new(BitConverter.SingleToUInt32Bits(custom.BottomRight) | (cutCorners ? 0x80000000u : 0u)), second.BlurRadius,
                BitConverter.UInt32BitsToSingle(BitConverter.SingleToUInt32Bits(custom.TopRight) | 0x80000000u),
                new(BitConverter.SingleToUInt32Bits(custom.BottomLeft)))
            : new(layers, default, second.BlurRadius));
        var projected = first.ScaleDelta != 0 || second.ScaleDelta != 0;
        if (projected)
            _rectFilledPrimitives.Add(new(new(first.ScaleDelta, second.ScaleDelta, first.PenumbraInset, 0), default));
        AddRectFilledPrimitiveCommand(Intersect(clip, _currentClipRect), texture, offset, paint,
            (uint)(projected ? UiRectGeometryVariant.ProjectedSoftShadow : UiRectGeometryVariant.SoftShadow), projected ? 3u : 2u);
    }

    private static UiColor ShadowColor(UiShadowLayer layer)
        => new((layer.Color.Rgba & 0xffffffu) | ((uint)MathF.Round((layer.Color.Rgba >> 24) * layer.Opacity) << 24));
}

public sealed partial class UiImmediateContext
{
    private UiRasterTextureCache<UiShadowRasterSource, UiShadowTextureProvider>? _shadowTextureCache;
    private UiDrawListBuilder? _translucentDepthBuilder;
    public UiRasterTextureStatistics ShadowTextureStatistics => _shadowTextureCache?.Statistics ?? default;
    internal void PaintBoxShadow(UiBoxShadow shadow, UiRect bounds, float radius, bool fitBudget = false,
        UiPolygon? polygon = null, UiCornerRadii? corners = null, float scaleY = 1, bool cutCorners = false)
    {
        EnsureNotMeasuring();
        ArgumentNullException.ThrowIfNull(shadow);
        if (!float.IsFinite(bounds.X) || !float.IsFinite(bounds.Y) || !float.IsFinite(bounds.Width)
            || !float.IsFinite(bounds.Height) || bounds.Width < 0 || bounds.Height < 0
            || !float.IsFinite(radius) || radius < 0)
            throw new ArgumentOutOfRangeException(nameof(bounds));
        if (bounds.Width == 0 || bounds.Height == 0 || (!shadow.Options.First.Visible && !shadow.Options.Second.Visible))
            return;
        // Browser renderers already shade rounded boxes in the fragment shader. A high-DPI
        // drawer can exceed the CPU raster budget even when its logical width is only 360.
        if (OperatingSystem.IsBrowser() && polygon is null && scaleY == 1)
        {
            PaintSoftBoxShadow(shadow.Options, bounds, radius, corners, cutCorners);
            return;
        }
        var options = ResolveElevationShadow(shadow.Options, bounds);
        var paint = options.PaintBounds(bounds);
        var target = UiRoundedSurfaceStyle.ScaleVertical(paint, bounds.Y, scaleY);
        var clip = IntersectRect(CurrentClipRect, target);
        if (clip.Width <= 0 || clip.Height <= 0)
            return;
        var resolution = fitBudget ? UiShadowRasterSource.FitResolution(paint, ContentScale) : ContentScale;
        var texture = shadow.Acquire(_shadowTextureCache ??= new(this), new(bounds.Width, bounds.Height), radius, resolution,
            options, polygon, corners, cutCorners);
        var destination = TranslucentAnalyticDestination();
        destination.AddImage(texture, new(target.X, target.Y), new(target.X + target.Width, target.Y + target.Height),
            new(0, 0), new(1, 1), new(255, 255, 255), CurrentClipRect);
        if (!ReferenceEquals(destination, _builder))
            _builder.AppendDeferredFrom(destination);
    }

    internal void PaintSoftBoxShadow(UiBoxShadowOptions options, UiRect bounds, float radius, UiCornerRadii? corners, bool cutCorners = false)
    {
        EnsureNotMeasuring();
        if (!IsPresentationPass || bounds.Width <= 0 || bounds.Height <= 0 ||
            (!options.First.Visible && !options.Second.Visible))
            return;
        options = ResolveElevationShadow(options, bounds);
        var paint = options.PaintBounds(bounds);
        var clip = IntersectRect(CurrentClipRect, paint);
        if (clip.Width <= 0 || clip.Height <= 0)
            return;
        var destination = TranslucentAnalyticDestination();
        destination.AddSoftBoxShadow(options, bounds, paint, MathF.Min(radius, MathF.Min(bounds.Width, bounds.Height) * .5f),
            _whiteTexture, CurrentClipRect, corners?.Fit(new(bounds.Width, bounds.Height)), cutCorners);
        if (!ReferenceEquals(destination, _builder))
            _builder.AppendDeferredFrom(destination);
    }

    private UiDrawListBuilder TranslucentAnalyticDestination()
    {
        if (_builder.LayerScene3D is not { WriteDepth: true } scene)
            return _builder;
        // Soft coverage is translucent material, never an opaque depth-writing sample mask.
        var destination = _translucentDepthBuilder ??= new(CurrentClipRect);
        destination._SetClipRect(CurrentClipRect);
        destination._ResetForNewFrame();
        destination.SetLayerScene3D(scene with { WriteDepth = false });
        destination._SetDrawListSharedData(GetDrawListSharedData());
        return destination;
    }
}

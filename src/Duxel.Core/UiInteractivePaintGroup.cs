namespace Duxel.Core;

public sealed partial class UiImmediateContext
{
    internal Dictionary<UiTextureId, long> TextureContentVersions { get; set; } = [];

    internal static void RecordTextureContentChange(Dictionary<UiTextureId, long> versions, UiTextureUpdate update, long version)
    {
        if (update.Kind == UiTextureUpdateKind.Destroy)
            versions.Remove(update.TextureId);
        else
        {
            versions[update.TextureId] = version;
            if (update.WhitePaintTexture is { } white)
                versions[white] = version;
        }
    }

    private bool CapturedTexturesChanged(UiPaintGroup.Binding binding, UiPaintGroupContent content)
    {
        if (binding.CapturedTextureRevision == TextureContentRevision)
            return false;
        var versions = binding.CapturedTextureVersions;
        if (versions is null || versions.Length != content.TextureDependencies.Count)
            return true;
        for (var i = 0; i < versions.Length; i++)
            if (versions[i] != TextureContentVersions.GetValueOrDefault(content.TextureDependencies[i]))
                return true;
        return false;
    }

    internal long TextureContentRevision
    {
        get; set;
    }

    private readonly record struct InteractivePaintCapture(UiPaintGroup.Binding Binding, UiDrawListBuilder Parent,
        UiPaintGroup.Binding? ParentCapture, UiPaintGroupTextMode ParentTextMode, UiRect Bounds, UiPaintGroupTextMode TextMode);

    internal void PaintInteractiveContent<T>(UiPaintGroup group, UiRect bounds, float opacity, T state, Action<T> paint,
        UiColor? alphaTint = null)
    {
        var visible = IntersectRect(ResolveItemClipRect(), bounds);
        if (!IsPresentationPass || opacity <= 0 || visible.Width <= 0 || visible.Height <= 0)
            return;
        var capture = BeginInteractivePaintGroup(group, visible);
        var completed = false;
        try
        {
            paint(state);
            completed = true;
        }
        finally { EndInteractivePaintGroup(capture, completed, opacity, alphaTint: alphaTint); }
    }

    // Keep the captured text on the framebuffer grid when an animated surface
    // settles. The input and the transform still use the unrounded bounds.
    private UiRect PixelAlignedCaptureBounds(UiRect bounds)
    {
        var scale = ContentScale;
        float x = MathF.Floor(bounds.X * scale), y = MathF.Floor(bounds.Y * scale);
        static float Extent(float pixels, float scale)
        {
            float size = Math.Max(1, pixels) / scale;
            // Paint groups round fractional extents up to a full pixel.
            return (double)size * scale > Math.Max(1, pixels) ? MathF.BitDecrement(size) : size;
        }
        return new(x / scale, y / scale,
            Extent(MathF.Ceiling((bounds.X + bounds.Width) * scale) - x, scale),
            Extent(MathF.Ceiling((bounds.Y + bounds.Height) * scale) - y, scale));
    }

    // Live controls run once at their displayed coordinates; only their paint is captured.
    private InteractivePaintCapture BeginInteractivePaintGroup(UiPaintGroup group, UiRect bounds,
        UiPaintGroupTextMode textMode = UiPaintGroupTextMode.Projected, bool cropToPaint = false)
    {
        if ((uint)textMode > 1) throw new ArgumentOutOfRangeException(nameof(textMode));
        if (cropToPaint)
            UiDrawListBuilder.ValidateBackdropBounds(bounds, 1);
        else
            UiPaintGroupContent.ValidateViewport(bounds, new(ContentScale, ContentScale));
        var binding = group.For(this);
        if (binding.Capturing || binding.LastFrame == TextureFrame)
            throw new InvalidOperationException("An interactive paint group has one capture per owner per frame.");
        var capture = new InteractivePaintCapture(binding, _builder, _capturingPaintGroup, _capturedPaintTextMode, bounds, textMode);
        var builder = PreparePaintGroupBuilder(binding, bounds);
        binding.PendingTextKeys.Clear();
        binding.Capturing = true;
        binding.LastFrame = TextureFrame;
        _builder = builder;
        _capturingPaintGroup = binding;
        _capturedPaintTextMode = textMode;
        return capture;
    }

    private void EndInteractivePaintGroup(InteractivePaintCapture capture, bool completed, float opacity, UiRect? destination = null,
        UiOwnedMenuPopup? ownedPopup = null, UiColor? alphaTint = null, UiPresentationLayers? ownedSurfaceLayers = null,
        UiRect? preferredOwnedBounds = null)
    {
        var binding = capture.Binding;
        _builder = capture.Parent;
        _capturingPaintGroup = capture.ParentCapture;
        _capturedPaintTextMode = capture.ParentTextMode;
        binding.Capturing = false;
        if (!completed)
        {
            binding.Builder!.DiscardDeferred();
            ownedSurfaceLayers?.DiscardUnpublishedDrawing();
            binding.PendingTextKeys.Clear();
            if (binding.DisposeAfterCapture)
                binding.Dispose();
            return;
        }
        var lists = ownedSurfaceLayers is null ? binding.Builder!.Build() : ownedSurfaceLayers.Build(binding.Builder!, null);
        try
        {
            var bounds = capture.Bounds;
            if (ownedSurfaceLayers is not null && ownedPopup is { } owned)
            {
                if (ResolveOwnedSurfaceRaster(lists, bounds, owned.Bounds, preferredOwnedBounds) is not { } raster)
                    return;
                ownedPopup = owned with { Bounds = raster.Pixels };
                bounds = raster.Logical;
            }
            var scale = new UiVector2(ContentScale, ContentScale);
            var previous = binding.Content;
            if (previous is null || CapturedTexturesChanged(binding, previous)
                || previous.TextMode != capture.TextMode || previous.Bounds != bounds || previous.FramebufferScale != scale
                || ownedPopup is { Bounds: var pixels } && (previous.PixelWidth != pixels.Width || previous.PixelHeight != pixels.Height)
                || !SamePaint(previous.DrawLists, lists))
            {
                var next = ownedPopup is { Bounds: var nativeBounds }
                    ? new UiPaintGroupContent(bounds, scale, lists, capture.TextMode, new(nativeBounds.Width, nativeBounds.Height))
                    : new UiPaintGroupContent(bounds, scale, lists, capture.TextMode);
                QueueTextureUpdate(new(UiTextureUpdateKind.RenderPaintGroup, binding.Black, UiTextureFormat.Rgba8Unorm,
                    next.PixelWidth, next.PixelHeight, ReadOnlyMemory<byte>.Empty)
                {
                    PaintGroup = next.Acquire(),
                    WhitePaintTexture = binding.White,
                    IsColorImage = true
                });
                binding.Content = next;
                binding.CapturedTextureVersions = next.TextureDependencies.Select(id => TextureContentVersions.GetValueOrDefault(id)).ToArray();
                previous?.Dispose();
            }
            binding.CapturedTextureRevision = TextureContentRevision;
            ReplaceRetainedTextDependencies(ref binding.TextKeys, ref binding.PendingTextKeys, retain: true);
            if (ownedPopup is { } popup)
                (_ownedMenuPopups ??= []).Add(popup with { Output = binding.Black, Tier = _popupTierDepth });
            else
                CompositeInteractivePaintGroup(binding, destination ?? capture.Bounds, opacity, alphaTint);
        }
        finally
        {
            foreach (var list in lists)
                list.ReleasePooled();
            if (binding.DisposeAfterCapture)
                binding.Dispose();
        }
    }

    private void CompositeInteractivePaintGroup(UiPaintGroup.Binding binding, UiRect destination, float opacity, UiColor? alphaTint = null)
    {
        if (binding.Content is null)
            throw new InvalidOperationException("A paint snapshot must be captured before replay.");
        foreach (var key in binding.TextKeys)
        {
            TrackLayerTextDependency(key);
            _capturingPaintGroup?.PendingTextKeys.Add(key);
        }
        if (alphaTint is { } tint)
        {
            // Projected captures store scalar coverage in the black reference's alpha channel.
            if (opacity != 1)
                tint = new((tint.Rgba & 0x00FFFFFFu) | ((uint)MathF.Round((tint.Rgba >> 24) * opacity) << 24));
            _builder.AddImageRounded(binding.Black, destination, UiImageUvTransform.Identity, tint,
                radius: 0, CurrentClipRect, contentSize: null, tintFromTextureAlpha: true);
        }
        else
            _builder.AddBackdropComposite(binding.Black, binding.White, destination, opacity);
    }

    private static bool SamePaint(IReadOnlyList<UiDrawList> previous, IReadOnlyList<UiDrawList> current)
    {
        if (previous.Count != current.Count)
            return false;
        for (var i = 0; i < previous.Count; i++)
        {
            var a = previous[i];
            var b = current[i];
            if (b.Scene3D is not null || !a.Vertices.AsSpan().SequenceEqual(b.Vertices.AsSpan())
                || !a.Indices.AsSpan().SequenceEqual(b.Indices.AsSpan()) || !a.Commands.AsSpan().SequenceEqual(b.Commands.AsSpan())
                || !SamePrimitives(a.RectFilledPrimitives, b.RectFilledPrimitives)
                || !SamePrimitives(a.CircleFilledPrimitives, b.CircleFilledPrimitives))
                return false;
        }
        return true;
    }

    private static bool SamePrimitives<T>(UiPooledList<T>? a, UiPooledList<T>? b) where T : struct
        => a is null ? b is null : b is not null && a.AsSpan().SequenceEqual(b.AsSpan());
}

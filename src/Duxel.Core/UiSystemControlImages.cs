namespace Duxel.Core;

// A host can supply images of its own standard controls. Duxel retains
// ownership of layout, input, focus, animation and the accessibility tree.
internal enum UiSystemControl
{
    Button, DefaultButton, Checkbox, Radio, Switch, TextField, Stepper, PopUp, ComboBox, SearchField,
    Label, Heading, Segments, Slider, GlassButtonLabel, Drawing, Progress
}

internal interface IUiSystemControlImages
{
    bool TryPaint(UiImmediateContext ui, UiSystemControl part, UiRect bounds, bool dark, bool selected, bool pressed, bool enabled);

    // The caption is a control label, never live input or password contents.
    bool TryPaintCaption(UiImmediateContext ui, UiSystemControl part, UiRect bounds, bool dark, bool selected,
        bool pressed, bool enabled, string caption, float value);
}

// Duxel can keep its own drawing layers separate until the display
// compositor blends them. Unlike a system control, these have no view,
// hit testing, caption semantics or event handling.
internal sealed record UiPaintLayer(UiRect Bounds, UiColor Color, float Radius,
    UiPaintLayer? Below = null, UiSvgRaster? Mask = null, UiRect Source = default,
    float ShadowRadius = 0, float ShadowY = 0, float ShadowOpacity = 0, float ShadowSpread = 0,
    float Opacity = 1, float FillAlpha = -1, bool Circular = false, float StrokeWidth = 0,
    UiRect CapsuleClip = default, bool ExcludeClip = false)
{
    internal float MaskGain { get; init; } = 1;
    internal float MaskBias { get; init; }
    internal float DeviceScale { get; init; } = 1;
    // A masked cast shadow projects beyond the control just like ShadowRadius.
    // Its pixels contribute to damage, but do not extend the control face.
    internal bool IsProjectedShadow { get; init; }
}

// The tagged commands are a complete fallback for readback, clipping,
// transforms and occlusion. A supporting host can replace just this range
// with a system view when the final draw order is known.
internal sealed record UiSystemControlVisual(UiSystemControl Part, UiRect Bounds, bool Dark,
    bool Selected, bool Pressed, bool Enabled, string Title, float Value, int PressedSegment)
{
    // Only the owning builder mutates these while recording the command
    // range. A clipped or unsupported run keeps the entire range on Metal.
    internal UiPaintLayer? Layers { get; set; }
    internal int PendingCaptions { get; set; }
    internal float CaptionScale { get; init; } = 1;
    internal float CaptionEmphasis { get; init; }

    // Live editor bezels expose a window onto the Metal text viewport.
    // Keep its coordinates local so the two painters agree after scrolling.
    internal UiRect EditorViewport => Part switch
    {
        UiSystemControl.TextField => new(5,2,Bounds.Width-10,Bounds.Height-4),
        UiSystemControl.ComboBox => new(5,2,Bounds.Width-33,Bounds.Height-4),
        _ => default
    };

    internal static UiSystemControlVisual? From(object? userData) => userData switch
    {
        UiSystemControlVisual control => control,
        UiBackdropFilterDraw filter => filter.Control,
        _ => null
    };
}

internal readonly ref struct UiSystemControlScope
{
    private readonly UiDrawListBuilder? _builder;
    internal UiSystemControlScope(UiDrawListBuilder builder, UiSystemControlVisual visual)
    {
        _builder = builder;
        builder.PushCommandUserData(visual);
    }
    public void Dispose() => _builder?.PopCommandUserData();
}

public sealed partial class UiDrawListBuilder
{
    internal UiSystemControlVisual? SystemControl => _currentCommandUserData as UiSystemControlVisual;
}

public sealed partial class UiImmediateContext
{
    internal UiSystemControlScope BeginSystemControl(UiSystemControl part, UiRect bounds, bool dark,
        bool selected, bool pressed, bool enabled, string title, float value, int pressedSegment, UiPaintLayer? layers = null, int captions = 0, float captionScale = 1, float captionEmphasis = 0)
    {
        if (!IsPresentationPass || bounds.Width <= 0 || bounds.Height <= 0 ||
            _builder.SystemControl is not null)
            return default;
        // Compare edges directly. Reconstructing the clipped width can
        // introduce a rounding error when the origin is fractional.
        var clip = CurrentClipRect;
        if (bounds.X < clip.X || bounds.Y < clip.Y ||
            bounds.X + bounds.Width > clip.X + clip.Width || bounds.Y + bounds.Height > clip.Y + clip.Height)
            return default;
        return new(_builder, new(part, bounds, dark, selected, pressed, enabled, title, value, pressedSegment)
            { Layers = layers, PendingCaptions = captions, CaptionScale = captionScale, CaptionEmphasis = captionEmphasis });
    }

    internal UiSystemControlScope BeginDisplayLayers(UiRect bounds, UiPaintLayer layers, int captions = 0, float captionScale = 1, float captionEmphasis = 0) =>
        BeginSystemControl(UiSystemControl.Drawing, bounds, false, false, false, false, "", 0, 0, layers, captions, captionScale, captionEmphasis);

    private DirectTextCacheEntry AddCaptionLayer(UiSystemControlVisual visual, DirectTextCacheKey key,
        DirectTextCacheEntry entry, UiVector2 origin, float scale, UiColor ink, UiRect clip)
    {
        if (entry.Width <= 0 || entry.Height <= 0 || entry.TextureFormat != UiTextureFormat.Rgba8Unorm)
            return entry;

        var bounds = new UiRect(origin.X, origin.Y, entry.Width * scale, entry.Height * scale);
        if (bounds.X < clip.X || bounds.Y < clip.Y || bounds.X + bounds.Width > clip.X + clip.Width ||
            bounds.Y + bounds.Height > clip.Y + clip.Height)
            return entry;

        // Reuse the measured, toned run. Once the atlas has taken ownership
        // of the pixels, a cache hit may have only the GPU coordinates left.
        if (entry.CaptionMask is not { } image)
        {
            if (entry.PendingPixels.IsEmpty)
            {
                if (!TryRasterizeDirectText(key, out var run)) return entry;
                try
                {
                    if (run.Width != entry.Width || run.Height != entry.Height) return entry;
                    image = new(entry.Width, entry.Height, run.RgbaPixels.ToArray());
                }
                finally
                {
                    run.PixelOwner?.Dispose();
                }
            }
            else image = new(entry.Width, entry.Height, entry.PendingPixels.ToArray());
            entry = entry with { CaptionMask = image };
            StoreDirectTextEntry(key, entry);
        }

        // Amplify the sampled coverage once. Stacking two copies would
        // brighten fine antialiasing more than the stems of the same letter.
        visual.Layers = new UiPaintLayer(bounds, ink, 0, visual.Layers, image, new(0, 0, image.Width, image.Height))
        {
            MaskGain = 1 + Math.Max(0, visual.CaptionEmphasis),
            MaskBias = Math.Min(0, visual.CaptionEmphasis),
            DeviceScale = ContentScale
        };
        --visual.PendingCaptions;
        return entry;
    }

    // Use the same origin when positioning a caption next to a rasterized control.
    internal static UiRect SnapControlImage(UiRect bounds, float scale) => bounds with
    {
        X = MathF.Round(bounds.X * scale) / scale,
        Y = MathF.Round(bounds.Y * scale) / scale
    };

    // Reuse the context's LRU and texture retirement path. A middle strip can
    // stretch horizontally without changing the radius, icon or edge pixels.
    internal void PaintControlImage(UiImageSource source, UiRect pixels, UiRect bounds, float scale, float left, float right,
        UiColor? tint = null)
    {
        EnsureNotMeasuring();
        // Centered controls can start halfway between pixels. The platform
        // has already rasterized its glyphs at display resolution.
        bounds = SnapControlImage(bounds, scale);
        var clip = IntersectRect(CurrentClipRect,bounds);
        if (clip.Width <= 0 || clip.Height <= 0) return;
        var texture = (_imageTextureCache ??= new(this)).Use(source,source.Width,source.Height);
        // A fractional display scale can use a higher-resolution source.
        // The end caps are measured in points in the destination.
        float density = pixels.Height / bounds.Height;
        if (left + right == 0 || pixels.Width == bounds.Width * density)
        {
            Draw(0,bounds.Width,0,pixels.Width);
            return;
        }

        Draw(0,left,0,left * density);
        Draw(left,bounds.Width-right,left * density,pixels.Width-right * density);
        Draw(bounds.Width-right,bounds.Width,pixels.Width-right * density,pixels.Width);

        void Draw(float x0, float x1, float u0, float u1)
        {
            if (x1 <= x0) return;
            _builder.AddImage(texture,new(bounds.X+x0,bounds.Y),new(bounds.X+x1,bounds.Y+bounds.Height),
                new((pixels.X+u0)/source.Width,pixels.Y/source.Height),
                new((pixels.X+u1)/source.Width,(pixels.Y+pixels.Height)/source.Height),
                tint ?? new(0xffffffff),CurrentClipRect);
        }
    }
}

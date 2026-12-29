using System.Runtime.InteropServices;
using Duxel.Core;
using static Duxel.MacOS.App.MacNative;

namespace Duxel.MacOS.App;

internal static unsafe partial class MacNative
{
    [LibraryImport(Library)]
    internal static partial int dx_control_caption(nint window, int dark, int scale, Cell* cell, char* text,
        int length, float value, byte* rgba);
}

internal sealed unsafe partial class MacPlatformBackend
{
    // AppKit rasterizes the label and bezel together, including fallback glyphs and
    // the selected font weight. The renderer never waits for an AppKit call.
    private readonly record struct Caption(UiSystemControl Kind, int State, bool Dark, int Width, int Height,
        string Title, float Value);
    private sealed class Tile(Caption key, int frame)
    {
        internal readonly Caption Key = key;
        internal int LastUsed = frame;
        internal UiImageSource? Image;
    }

    // AppKit's slider thumb casts a wider shadow than a field or button.
    private static int Bleed(UiSystemControl part) => part == UiSystemControl.Slider ? 24 : 3;
    private const int MaxCaptionPixels = 1024 * 1024;
    private readonly Dictionary<Caption, Tile> _captions = [];
    private readonly Queue<Tile> _queue = [];
    private readonly Queue<(Caption Key, int Frame)> _variants = [];
    private int _pixels;

    bool IUiSystemControlImages.TryPaintCaption(UiImmediateContext ui, UiSystemControl part, UiRect bounds, bool dark,
        bool selected, bool pressed, bool enabled, string caption, float value)
    {
        if (!ui.IsRectVisible(bounds) || bounds.Width is < 1 or > 640 || bounds.Height is < 1 or > 36 || caption.Length > 256 ||
            caption.AsSpan().IndexOfAny('\n', '\r', '\0') >= 0) return false;
        int w = (int)MathF.Ceiling(bounds.Width), h = (int)MathF.Ceiling(bounds.Height);
        int state = (selected ? 1 : 0) + (!enabled ? 4 : pressed ? 2 : 0);
        // A standard check or radio button changes only the indicator. Keep
        // the AppKit label (including kerning and truncation) in one texture
        // per enabled state and draw the indicator from the shared atlas.
        bool separate = part is (UiSystemControl.Checkbox or UiSystemControl.Radio) &&
            bounds.Height == Shapes[(int)part].Height && bounds.Width >= Shapes[(int)part].Width;
        if (separate) state = enabled ? 0 : 4;
        var key = new Caption(part, state, dark, w, h, caption, value);
        int frame = ui.GetFrameCount();
        UiImageSource? image;
        lock (_captions)
        {
            if (_captions.TryGetValue(key, out var tile))
            {
                tile.LastUsed = frame;
                image = tile.Image;
                if (image is null) return false;
            }
            else
            {
                if (_queue.Count >= 24) return false;
                while (_captions.Count >= 128 || _pixels >= MaxCaptionPixels)
                {
                    // Do not repeatedly evict and redraw a visible scrolling list.
                    Tile? oldest = null;
                    foreach (var item in _captions.Values)
                        if (item.Image is not null && frame - item.LastUsed > 2 &&
                            (oldest is null || item.LastUsed < oldest.LastUsed))
                            oldest = item;
                    if (oldest is null) return false;
                    _pixels -= oldest.Image!.Width * oldest.Image.Height;
                    _captions.Remove(oldest.Key);
                }
                tile = new(key, frame);
                _captions.Add(key, tile);
                _queue.Enqueue(tile);
                image = null;
            }
        }
        if (image is null)
        {
            WakeEvents();
            return false;
        }

        int padding = Bleed(part);
        var target = new UiRect(bounds.X - padding, bounds.Y - padding, w + 2 * padding, h + 2 * padding);
        float scale = image.Width / target.Width;
        int skip = 0;
        if (separate)
        {
            int width = Shapes[(int)part].Width;
            var indicator = bounds with { Width = width };
            if (ui.IsRectVisible(indicator) &&
                !((IUiSystemControlImages)this).TryPaint(ui, part, indicator, dark, selected, pressed, enabled))
                return false;
            target = target with { X = bounds.X + width, Width = w + padding - width };
            skip = padding + width;
        }
        ui.PaintControlImage(image, new(skip * scale, 0, image.Width - skip * scale, image.Height), target, scale, 0, 0);
        return true;
    }

    private void InvalidateCaptions()
    {
        lock (_captions)
        {
            _captions.Clear();
            _queue.Clear();
            _variants.Clear();
            _pixels = 0;
        }
    }

    // Never put speculative work in front of visible controls. Prepare the
    // alternative bezels off the render thread, only while the cache has room.
    private void QueueVariants(Tile tile)
    {
        var key = tile.Key;
        if (key.State >= 4 || _variants.Count >= 24) return;
        switch (key.Kind)
        {
            case UiSystemControl.Button:
            case UiSystemControl.DefaultButton:
            case UiSystemControl.PopUp:
                _variants.Enqueue((key with { State = key.State ^ 2 },tile.LastUsed));
                break;
            case UiSystemControl.Segments:
                int count = Math.Min(8,1 + key.Title.AsSpan().Count('\u001f'));
                for (int i = 0; i < count && _variants.Count < 24; ++i)
                    if (i != key.Value) _variants.Enqueue((key with { Value = i },tile.LastUsed));
                break;
        }
    }

    private Tile? NextCaption(int scale)
    {
        if (_queue.TryDequeue(out var visible))
        {
            QueueVariants(visible);
            return visible;
        }
        while (_variants.TryDequeue(out var pending))
        {
            var key = pending.Key;
            int padding = 2 * Bleed(key.Kind);
            int size = (key.Width+padding) * (key.Height+padding) * scale * scale;
            if (_captions.Count >= 96 || _pixels + size > MaxCaptionPixels * 3/4 || _captions.ContainsKey(key))
                continue;
            // These entries are immediately evictable until actually requested.
            var tile = new Tile(key,pending.Frame-3);
            _captions.Add(key,tile);
            return tile;
        }
        return null;
    }

    // Pump owns all calls to AppKit. A bounded batch leaves room for pointer and key events.
    private bool RefreshCaptions(int scale)
    {
        for (int i = 0; i < 8; ++i)
        {
            Tile? tile;
            lock (_captions) tile = NextCaption(scale);
            if (tile is null) return i != 0;
            var key = tile.Key;
            int padding = Bleed(key.Kind);
            var cell = new Cell((int)key.Kind, key.State, padding, padding, key.Width, key.Height);
            int width = (key.Width + 2 * padding) * scale, height = (key.Height + 2 * padding) * scale;
            var bytes = GC.AllocateUninitializedArray<byte>(width * height * 4);
            fixed (byte* output = bytes)
            fixed (char* text = key.Title)
                if (dx_control_caption(_window, key.Dark ? 1 : 0, scale, &cell, text, key.Title.Length, key.Value, output) == 0)
                    throw new InvalidOperationException($"AppKit could not render {key.Kind}.");
            var image = new UiImageSource(new(width, height, bytes));
            lock (_captions)
            {
                tile.Image = image;
                _pixels += width * height;
            }
        }
        WakeEvents();
        return true;
    }
}

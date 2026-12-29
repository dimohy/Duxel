using System.Runtime.InteropServices;
using Duxel.Core;
using static Duxel.MacOS.App.MacNative;

namespace Duxel.MacOS.App;

internal static unsafe partial class MacNative
{
    [StructLayout(LayoutKind.Sequential)]
    internal readonly record struct Cell(int Kind, int State, int X, int Y, int Width, int Height);

    [LibraryImport(Library)]
    internal static partial int dx_control_images(nint window, int dark, int scale, int width, int height,
        Cell* cells, int count, byte* rgba);
}

internal sealed unsafe partial class MacPlatformBackend : IUiSystemControlImages
{
    // Six columns: off/on, pressed off/on, disabled off/on. Stretch only
    // the featureless interior. Include glow and shadow pixels in the image.
    private readonly record struct Shape(int Width, int Height, int Left = 0, int Right = 0, int Bleed = 0);
    private static readonly Shape[] Shapes =
    [
        new(80,24,10,10), new(80,24,10,10), new(16,16), new(16,16), new(54,24,Bleed:4),
        new(80,24,8,8,2), new(20,24), new(80,24,9,28), new(80,24,8,32,2), new(80,24,28,14,2)
    ];
    private const int Pitch = 96, Row = 36, States = 6;
    private static readonly Cell[] Cells = CreateCells();
    private static Cell[] CreateCells()
    {
        var cells = new Cell[Shapes.Length * States];
        for (int i = 0; i < cells.Length; i++)
        {
            int kind = i / States, state = i % States;
            var shape = Shapes[kind];
            cells[i] = new(kind,state,Pitch*state + (Pitch-shape.Width)/2,
                Row*kind + (Row-shape.Height)/2,shape.Width,shape.Height);
        }
        return cells;
    }

    private sealed record Atlas(UiImageSource Source, int Scale);
    private readonly Atlas?[] _images = new Atlas?[2];
    private int _requestedImages;
    private (int Scale, uint Accent, bool Active, int Contrast) _imageKey;

    // The rendering thread never blocks on the main thread. Until the first
    // atlas is ready it can present the same portable controls as other hosts.
    bool IUiSystemControlImages.TryPaint(UiImmediateContext ui, UiSystemControl part, UiRect bounds,
        bool dark, bool selected, bool pressed, bool enabled)
    {
        if ((uint)part >= (uint)Shapes.Length || !ui.IsRectVisible(bounds)) return false;
        var shape = Shapes[(int)part];
        if (bounds.Height != shape.Height || bounds.Width < shape.Left+shape.Right ||
            (shape.Left == 0 && bounds.Width != shape.Width)) return false;
        int scheme = dark ? 1 : 0;
        var atlas = Volatile.Read(ref _images[scheme]);
        if (atlas is null)
        {
            int bit = 1 << scheme;
            if ((Interlocked.Or(ref _requestedImages,bit) & bit) == 0) WakeEvents();
            return false;
        }
        int state = (selected ? 1 : 0) + (!enabled ? 4 : pressed ? 2 : 0);
        var cell = Cells[(int)part*States+state];
        int padding = shape.Bleed, scale = atlas.Scale;
        ui.PaintControlImage(atlas.Source,
            new((cell.X-padding)*scale,(cell.Y-padding)*scale,(cell.Width+2*padding)*scale,(cell.Height+2*padding)*scale),
            new(bounds.X-padding,bounds.Y-padding,bounds.Width+2*padding,bounds.Height+2*padding),scale,
            shape.Left+padding,shape.Right+padding);
        return true;
    }

    // Only Pump may call AppKit. Invalidate on appearance changes, including
    // activation, since inactive controls have a different selection colour.
    private bool RefreshControlImages(in State state)
    {
        var key = (Math.Clamp((int)MathF.Round(state.Scale),1,2), state.Accent, state.Inactive == 0, state.HighContrast);
        int requested = Interlocked.Exchange(ref _requestedImages,0);
        if (_imageKey != key)
        {
            _imageKey = key;
            InvalidateCaptions();
            for (int i = 0; i < _images.Length; i++)
                if (Interlocked.Exchange(ref _images[i],null) is not null) requested |= 1 << i;
        }
        if (_closed) return false;
        bool updated = RefreshCaptions(key.Item1);
        if (requested == 0) return updated;
        int scale = key.Item1, w = Pitch * States * scale, h = Row * Shapes.Length * scale;
        for (int i = 0; i < _images.Length; i++)
        {
            if ((requested & (1 << i)) == 0 || Volatile.Read(ref _images[i]) is not null) continue;
            var bytes = GC.AllocateUninitializedArray<byte>(w*h*4);
            fixed (byte* data = bytes)
            fixed (Cell* cells = Cells)
                if (dx_control_images(_window,i,scale,w,h,cells,Cells.Length,data) == 0)
                    throw new InvalidOperationException("Failed to draw AppKit control images.");
            Volatile.Write(ref _images[i],new(new UiImageSource(new(w,h,bytes)),scale));
        }
        return true;
    }
}

using System.Runtime.InteropServices;
using Duxel.Core;

namespace Duxel.Platform.Linux;

public sealed unsafe partial class LinuxX11PlatformBackend
{
    private bool _popupCompositorWatched, _popupComposited;
    private int _popupCompositorEvent;
    private nuint _popupCompositorSelection;
    private nint _popupArgbVisual;

    private void WatchPopupCompositor()
    {
        if (_popupCompositorWatched)
            return;
        _popupCompositorWatched = true;
        var screen = X11Native.XDefaultScreen(_display);
        try
        {
            if (!SupportsPopupShape() || XShapeQueryVersion(_display, out var major, out var minor) == 0 ||
                (major == 1 && minor < 1) || XRenderQueryExtension(_display, out _, out _) == 0 ||
                XFixesQueryExtension(_display, out var eventBase, out _) == 0)
                return;
            _popupArgbVisual = FindPopupArgbVisual(_display, screen);
            if (_popupArgbVisual == 0)
                return;
            _popupCompositorEvent = eventBase;
            _popupCompositorSelection = X11Native.XInternAtom(_display, $"_NET_WM_CM_S{screen}", 0);
            const int selectionChanges = 1 | 2 | 4;
            XFixesSelectSelectionInput(_display, _window, _popupCompositorSelection, selectionChanges);
            _popupComposited = X11Native.XGetSelectionOwner(_display, _popupCompositorSelection) != 0;
        }
        catch (DllNotFoundException)
        {
            // X11 can run without the optional compositing libraries or a compositor.
            _popupCompositorEvent = 0;
        }
    }

    private void RefreshPopupCompositor()
    {
        var available = X11Native.XGetSelectionOwner(_display, _popupCompositorSelection) != 0;
        if (available == _popupComposited)
            return;
        _popupComposited = available;
        if (_ownedPopups is { } popups)
            foreach (var popup in popups.Values)
            {
                popup.RefreshShadow();
                popup.RefreshBitmapPixels();
            }
        X11Native.XFlush(_display);
    }

    private static nint FindPopupArgbVisual(nint display, int screen)
    {
        var target = new ShadowVisualInfo { Screen = screen, Depth = 32, Class = 4 }; // TrueColor
        var visuals = XGetVisualInfo(display, 2 | 4 | 8, &target, out var count);
        if (visuals == null)
            return 0;
        try
        {
            for (var i = 0; i < count; i++)
            {
                var visual = visuals[i].Visual;
                var format = XRenderFindVisualFormat(display, visual);
                if (format != null && format->Type == 1 && format->Depth == 32 &&
                    format->Red == 16 && format->RedMask == 255 && format->Green == 8 && format->GreenMask == 255 &&
                    format->Blue == 0 && format->BlueMask == 255 && format->Alpha == 24 && format->AlphaMask == 255)
                    return visual;
            }
            return 0;
        }
        finally { _ = X11Native.XFree((nint)visuals); }
    }

    private sealed class OwnedPopupShadowWindow : IDisposable
    {
        private readonly nint _display, _visual;
        private readonly nuint _window, _popup, _colormap;
        internal nuint Window => _window;
        private PlatformPopupBounds _bounds;

        internal OwnedPopupShadowWindow(nint display, nuint root, nuint popup, nint visual)
        {
            (_display, _popup, _visual) = (display, popup, visual);
            _colormap = XCreateColormap(display, root, visual, 0);
            var attributes = new WindowAttributes { ColorMap = _colormap, OverrideRedirect = 1 };
            const int attributesMask = (1 << 1) | (1 << 3) | (1 << 9) | (1 << 13);
            _window = XCreateWindow(display, root, 0, 0, 1, 1, 0, 32, 1, visual, attributesMask, ref attributes);
            if (_window == 0)
            {
                if (_colormap != 0)
                    _ = XFreeColormap(display, _colormap);
                throw new InvalidOperationException("Creating the X11 popup shadow window failed.");
            }
            XShapeCombineRectangles(display, _window, 2, 0, 0, null, 0, 0, 0); // Empty input region.
        }

        internal void Upload(UiOwnedPopupShadow shadow, int rootX, int rootY, PlatformPopupBounds menu)
        {
            var raster = shadow.Rasterize();
            var count = checked(raster.Width * raster.Height);
            var pixels = System.Buffers.ArrayPool<uint>.Shared.Rent(count);
            try
            {
                var bitmap = pixels.AsSpan(0, count);
                UiOwnedPopupShadow.CopyPremultipliedBgra(raster, bitmap);
                _bounds = shadow.Bounds;
                _ = XMoveResizeWindow(_display, _window, rootX + menu.X + _bounds.X, rootY + menu.Y + _bounds.Y,
                    (uint)raster.Width, (uint)raster.Height);
                UploadPopupPixmap(_display, _window, _visual, 32, raster.Width, raster.Height, bitmap);
            }
            finally { System.Buffers.ArrayPool<uint>.Shared.Return(pixels); }
        }

        internal void Move(int x, int y, PlatformPopupBounds menu)
            => _ = XMoveWindow(_display, _window, x + menu.X + _bounds.X, y + menu.Y + _bounds.Y);

        internal void SetVisible(bool visible)
        {
            if (visible)
            {
                var changes = new ShadowWindowChanges { Sibling = _popup, StackMode = 1 }; // Below the opaque menu.
                _ = XConfigureWindow(_display, _window, 32 | 64, ref changes);
                _ = X11Native.XMapWindow(_display, _window);
            }
            else
                _ = XUnmapWindow(_display, _window);
        }

        public void Dispose()
        {
            _ = X11Native.XDestroyWindow(_display, _window);
            _ = XFreeColormap(_display, _colormap);
        }
    }

    private static void UploadPopupPixmap(nint display, nuint window, nint visual, int depth, int width, int height, ReadOnlySpan<uint> bitmap)
    {
        var bytes = checked(width * height * sizeof(uint));
        var pixels = NativeMemory.Alloc((nuint)bytes);
        nint image = 0, gc = 0;
        nuint pixmap = 0;
        try
        {
            bitmap.CopyTo(new(pixels, bytes / sizeof(uint)));
            image = XCreateImage(display, visual, (uint)depth, 2, 0, pixels, (uint)width, (uint)height, 32, width * sizeof(uint));
            if (image == 0)
                throw new InvalidOperationException("Creating the X11 popup image failed.");
            pixmap = XCreatePixmap(display, window, (uint)width, (uint)height, (uint)depth);
            if (pixmap == 0)
                throw new InvalidOperationException("Creating the X11 popup pixmap failed.");
            gc = XCreateGC(display, pixmap, 0, 0);
            if (gc == 0)
                throw new InvalidOperationException("Creating the X11 popup graphics context failed.");
            _ = XPutImage(display, pixmap, gc, image, 0, 0, 0, 0, (uint)width, (uint)height);
            _ = XSetWindowBackgroundPixmap(display, window, pixmap);
            _ = XClearWindow(display, window);
        }
        finally
        {
            if (gc != 0)
                _ = XFreeGC(display, gc);
            if (pixmap != 0)
                _ = XFreePixmap(display, pixmap);
            if (image != 0)
                _ = XDestroyImage(image);
            else
                NativeMemory.Free(pixels);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ShadowVisualInfo
    {
        public nint Visual;
        public nuint Id;
        public int Screen, Depth, Class;
        public nuint RedMask, GreenMask, BlueMask;
        public int ColormapSize, BitsPerRgb;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ShadowRenderFormat
    {
        public nuint Id;
        public int Type, Depth;
        public short Red, RedMask, Green, GreenMask, Blue, BlueMask, Alpha, AlphaMask;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ShadowWindowChanges
    {
        public int X, Y, Width, Height, BorderWidth;
        public nuint Sibling;
        public int StackMode;
    }

    [LibraryImport("libXext.so.6")]
    private static partial int XShapeQueryVersion(nint display, out int major, out int minor);
    [LibraryImport("libXfixes.so.3")]
    private static partial int XFixesQueryExtension(nint display, out int eventBase, out int errorBase);
    [LibraryImport("libXfixes.so.3")]
    private static partial void XFixesSelectSelectionInput(nint display, nuint window, nuint selection, nuint eventMask);
    [LibraryImport("libXrender.so.1")]
    private static partial int XRenderQueryExtension(nint display, out int eventBase, out int errorBase);
    [LibraryImport("libXrender.so.1")]
    private static partial ShadowRenderFormat* XRenderFindVisualFormat(nint display, nint visual);
    [LibraryImport("libX11.so.6")]
    private static partial ShadowVisualInfo* XGetVisualInfo(nint display, nint mask, ShadowVisualInfo* template, out int count);
    [LibraryImport("libX11.so.6")]
    private static partial nuint XCreateColormap(nint display, nuint window, nint visual, int allocation);
    [LibraryImport("libX11.so.6")]
    private static partial int XFreeColormap(nint display, nuint colormap);
    [LibraryImport("libX11.so.6")]
    private static partial nuint XCreateWindow(nint display, nuint parent, int x, int y, uint width, uint height,
        uint borderWidth, int depth, uint windowClass, nint visual, nuint valueMask, ref WindowAttributes attributes);
    [LibraryImport("libX11.so.6")]
    private static partial int XConfigureWindow(nint display, nuint window, uint mask, ref ShadowWindowChanges changes);
    [LibraryImport("libX11.so.6")]
    private static partial nint XCreateImage(nint display, nint visual, uint depth, int format, int offset, void* data,
        uint width, uint height, int pad, int stride);
    [LibraryImport("libX11.so.6")]
    private static partial int XDestroyImage(nint image);
    [LibraryImport("libX11.so.6")]
    private static partial nuint XCreatePixmap(nint display, nuint drawable, uint width, uint height, uint depth);
    [LibraryImport("libX11.so.6")]
    private static partial int XFreePixmap(nint display, nuint pixmap);
    [LibraryImport("libX11.so.6")]
    private static partial nint XCreateGC(nint display, nuint drawable, nuint valueMask, nint values);
    [LibraryImport("libX11.so.6")]
    private static partial int XFreeGC(nint display, nint gc);
    [LibraryImport("libX11.so.6")]
    private static partial int XPutImage(nint display, nuint drawable, nint gc, nint image, int sourceX, int sourceY,
        int destX, int destY, uint width, uint height);
    [LibraryImport("libX11.so.6")]
    private static partial int XSetWindowBackgroundPixmap(nint display, nuint window, nuint pixmap);
    [LibraryImport("libX11.so.6")]
    private static partial int XClearWindow(nint display, nuint window);
}

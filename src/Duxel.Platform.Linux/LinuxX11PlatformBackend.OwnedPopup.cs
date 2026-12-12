using System.Runtime.InteropServices;
using Duxel.Core;

namespace Duxel.Platform.Linux;

public sealed unsafe partial class LinuxX11PlatformBackend : IPlatformOwnedPopupMotionHost, IPlatformBitmapPopupHost
{
    private Dictionary<nuint, OwnedPopup>? _ownedPopups;
    private bool? _supportsPopupShape;
    private bool? _supportsPopupMotion;
    private nuint _popupOpacityAtom, _popupOpacityType;

    bool IPlatformOwnedPopupMotionHost.SupportsPopupMotion
        => _supportsPopupMotion ??= SupportsPopupShape() && XShapeQueryVersion(_display, out var major, out var minor) != 0 &&
            (major > 1 || major == 1 && minor >= 1);

    private void SetPopupOpacity(nuint window, byte opacity)
    {
        if (_popupOpacityAtom == 0)
        {
            _popupOpacityAtom = X11Native.XInternAtom(_display, "_NET_WM_WINDOW_OPACITY", 0);
            _popupOpacityType = X11Native.XInternAtom(_display, "CARDINAL", 0);
        }
        nuint value = opacity * (uint.MaxValue / 255);
        X11Native.XChangeProperty(_display, window, _popupOpacityAtom, _popupOpacityType, 32, 0, (byte*)&value, 1);
    }

    bool IPlatformBitmapPopupHost.SupportsBitmapPopups => ((IPlatformOwnedPopupMotionHost)this).SupportsPopupMotion;
    IPlatformBitmapPopup IPlatformBitmapPopupHost.CreateBitmapPopup(bool inputEnabled) => CreateOwnedPopup(bitmap: true, inputEnabled);
    public IPlatformOwnedPopup CreateOwnedPopup() => CreateOwnedPopup(bitmap: false, inputEnabled: true);

    private OwnedPopup CreateOwnedPopup(bool bitmap, bool inputEnabled)
    {
        CheckOwner();
        var root = X11Native.XDefaultRootWindow(_display);
        nint visual = 0;
        var depth = 0;
        nuint colormap = 0;
        if (bitmap)
        {
            WatchPopupCompositor();
            var screen = X11Native.XDefaultScreen(_display);
            visual = _popupArgbVisual != 0 ? _popupArgbVisual : XDefaultVisual(_display, screen);
            depth = _popupArgbVisual != 0 ? 32 : XDefaultDepth(_display, screen);
            colormap = XCreateColormap(_display, root, visual, 0);
        }
        var attributes = new WindowAttributes { OverrideRedirect = 1, ColorMap = colormap };
        var window = bitmap
            ? XCreateWindow(_display, root, 0, 0, 1, 1, 0, depth, 1, visual, (1 << 1) | (1 << 3) | (1 << 9) | (1 << 13), ref attributes)
            : X11Native.XCreateSimpleWindow(_display, root, 0, 0, 1, 1, 0, 0, 0);
        if (window == 0)
        {
            if (colormap != 0)
                _ = XFreeColormap(_display, colormap);
            throw new InvalidOperationException("Creating an X11 owned popup failed.");
        }
        if (bitmap)
            XShapeCombineRectangles(_display, window, 2, 0, 0, null, 0, 0, 0);
        else
            _ = XChangeWindowAttributes(_display, window, 1 << 9, ref attributes);
        _ = XSetTransientForHint(_display, window, _window);
        var hints = new WindowHints { Flags = 1 };
        _ = XSetWMHints(_display, window, ref hints);
        const int pointerEvents = 4 | 8 | 16 | 32 | 64; // Buttons, crossing and motion
        _ = X11Native.XSelectInput(_display, window, pointerEvents);
        var popupType = X11Native.XInternAtom(_display, "_NET_WM_WINDOW_TYPE_POPUP_MENU", 0);
        X11Native.XChangeProperty(_display, window, X11Native.XInternAtom(_display, "_NET_WM_WINDOW_TYPE", 0),
            X11Native.XInternAtom(_display, "ATOM", 0), 32, 0, (byte*)&popupType, 1);
        var popup = new OwnedPopup(this, root, window, visual, depth, colormap, inputEnabled);
        (_ownedPopups ??= []).Add(window, popup);
        return popup;
    }

    private void DisposeOwnedPopups()
    {
        if (_ownedPopups is { Count: > 0 } popups)
            foreach (var popup in popups.Values.ToArray())
                popup.Dispose();
    }

    private bool SupportsPopupShape()
    {
        if (_supportsPopupShape is { } supported)
            return supported;
        try { supported = XShapeQueryExtension(_display, out _, out _) != 0; }
        catch (DllNotFoundException) { supported = false; }
        _supportsPopupShape = supported;
        return supported;
    }

    private sealed class OwnedPopup(LinuxX11PlatformBackend owner, nuint root, nuint window, nint bitmapVisual, int bitmapDepth,
        nuint bitmapColormap, bool inputEnabled) : IPlatformOwnedPopupShape, IPlatformOwnedPopupShadow, IPlatformOwnedPopupMotion, IPlatformBitmapPopup
    {
        private readonly SurfaceSource _surface = new(owner, window);
        private nuint _window = window;
        private PlatformPopupBounds? _placement;
        private bool _shaped;
        private bool _visible;
        private int _rootX, _rootY;
        private OwnedPopupShadowWindow? _shadow;
        private UiOwnedPopupShadow? _shadowDescription;
        private byte _shadowOpacity = 255;
        private bool _inputEnabled = inputEnabled;
        private uint[] _bitmapPixels = [];
        private PlatformSize _bitmapSize;
        private byte _bitmapOpacity = 255;
        private List<ShapeRectangle>? _bitmapShape;
        public PlatformSize FramebufferSize { get; private set; } = new(1, 1);
        public IReadOnlyList<string> RequiredInstanceExtensions => _surface.RequiredInstanceExtensions;

        public nuint CreateSurface(nuint instanceHandle)
        {
            _ = GetHandle();
            return _surface.CreateSurface(instanceHandle);
        }

        public void Place(PlatformPopupBounds bounds)
        {
            var handle = GetHandle();
            bounds.Validate();
            if (bounds.Width > ushort.MaxValue || bounds.Height > ushort.MaxValue)
                throw new ArgumentOutOfRangeException(nameof(bounds), "X11 popup dimensions exceed the native window geometry.");
            if (X11Native.XTranslateCoordinates(owner._display, owner._window, root, 0, 0, out var x, out var y, out _) == 0)
                throw new InvalidOperationException("Mapping the owned popup to the X11 root failed.");
            _ = XMoveResizeWindow(owner._display, handle, checked(x + bounds.X), checked(y + bounds.Y),
                (uint)bounds.Width, (uint)bounds.Height);
            X11Native.XFlush(owner._display);
            _placement = bounds;
            (_rootX, _rootY) = (x, y);
            FramebufferSize = new(bounds.Width, bounds.Height);
            _shadow?.Move(x, y, bounds);
        }

        internal void MoveWithOwner(int x, int y)
        {
            if (_placement is { } bounds)
            {
                _ = XMoveWindow(owner._display, _window, x + bounds.X, y + bounds.Y);
                (_rootX, _rootY) = (x, y);
                _shadow?.Move(x, y, bounds);
            }
        }

        public void SetVisible(bool visible)
        {
            var handle = GetHandle();
            if (visible)
                X11Native.XMapWindow(owner._display, handle);
            else
                XUnmapWindow(owner._display, handle);
            _visible = visible;
            _shadow?.SetVisible(visible);
            X11Native.XFlush(owner._display);
        }

        public void SetMotion(byte opacity, bool inputEnabled)
        {
            var handle = GetHandle();
            owner.SetPopupOpacity(handle, opacity);
            if (_inputEnabled != inputEnabled)
            {
                if (inputEnabled)
                    XShapeCombineMask(owner._display, handle, 2, 0, 0, 0, 0);
                else
                    XShapeCombineRectangles(owner._display, handle, 2, 0, 0, null, 0, 0, 0);
                _inputEnabled = inputEnabled;
            }
            X11Native.XFlush(owner._display);
        }

        public void UploadPremultipliedBgra(ReadOnlySpan<uint> pixels, byte opacity)
        {
            _ = GetHandle();
            var size = FramebufferSize;
            if (pixels.Length != checked(size.Width * size.Height))
                throw new ArgumentException("The popup bitmap must match its native dimensions.", nameof(pixels));
            if (_bitmapPixels.Length != pixels.Length)
                _bitmapPixels = new uint[pixels.Length];
            pixels.CopyTo(_bitmapPixels);
            _bitmapSize = size;
            _bitmapOpacity = opacity;
            RefreshBitmapPixels();
        }

        public void SetBitmapInputEnabled(bool enabled)
        {
            _ = GetHandle();
            _inputEnabled = enabled;
            UpdateBitmapInputShape();
        }

        internal void RefreshBitmapPixels()
        {
            if (_bitmapPixels.Length == 0 || _bitmapSize != FramebufferSize)
                return;
            var (width, height) = _bitmapSize;
            var argb = owner._popupComposited && bitmapVisual == owner._popupArgbVisual;
            owner.SetPopupOpacity(_window, _bitmapOpacity);
            if (argb)
            {
                SetOutline(null);
                UploadPopupPixmap(owner._display, _window, bitmapVisual, bitmapDepth, width, height, _bitmapPixels);
            }
            else
            {
                UploadShapedBitmap(width, height);
            }
            UpdateBitmapInputShape();
        }

        private void UpdateBitmapInputShape()
        {
            ReadOnlySpan<ShapeRectangle> inputShape = _inputEnabled && _bitmapOpacity != 0 && _bitmapSize == FramebufferSize
                ? BuildBitmapShape(_bitmapSize.Width, _bitmapSize.Height) : default;
            ApplyShape(2, inputShape);
        }

        private ReadOnlySpan<ShapeRectangle> BuildBitmapShape(int width, int height)
        {
            if (width > short.MaxValue || height > short.MaxValue)
                throw new ArgumentOutOfRangeException(nameof(width), "X11 bitmap coordinates exceed the input shape range.");
            var rectangles = _bitmapShape ??= [];
            rectangles.Clear();
            for (var y = 0; y < height; y++)
            {
                var start = -1;
                for (var x = 0; x < width; x++)
                {
                    var alpha = _bitmapPixels[y * width + x] >> 24;
                    if (alpha != 0)
                    {
                        if (start < 0)
                            start = x;
                    }
                    else if (start >= 0)
                    {
                        rectangles.Add(new((short)start, (short)y, (ushort)(x - start), 1));
                        start = -1;
                    }
                }
                if (start >= 0)
                    rectangles.Add(new((short)start, (short)y, (ushort)(width - start), 1));
            }
            return CollectionsMarshal.AsSpan(rectangles);
        }

        private void UploadShapedBitmap(int width, int height)
        {
            ApplyBoundingShape(BuildBitmapShape(width, height));
            var straight = System.Buffers.ArrayPool<uint>.Shared.Rent(_bitmapPixels.Length);
            try
            {
                for (var i = 0; i < _bitmapPixels.Length; i++)
                {
                    var pixel = _bitmapPixels[i];
                    var alpha = pixel >> 24;
                    straight[i] = alpha == 0 ? 0 : MakeOpaque(pixel, alpha);
                }
                UploadPopupPixmap(owner._display, _window, bitmapVisual, bitmapDepth, width, height, straight.AsSpan(0, _bitmapPixels.Length));
            }
            finally { System.Buffers.ArrayPool<uint>.Shared.Return(straight); }

            static uint MakeOpaque(uint pixel, uint alpha)
            {
                uint Unpremultiply(uint channel) => Math.Min(255, (channel * 255 + alpha / 2) / alpha);
                return 0xff000000 | (Unpremultiply((pixel >> 16) & 255) << 16)
                    | (Unpremultiply((pixel >> 8) & 255) << 8) | Unpremultiply(pixel & 255);
            }
        }

        public void SetShadow(UiOwnedPopupShadow? shadow, byte opacity = 255)
        {
            _ = GetHandle();
            var same = UiOwnedPopupShadow.Same(_shadowDescription, shadow);
            _shadowDescription = shadow;
            _shadowOpacity = opacity;
            owner.WatchPopupCompositor();
            if (same && _shadow is { } layer)
            {
                owner.SetPopupOpacity(layer.Window, opacity);
                X11Native.XFlush(owner._display);
                return;
            }
            RefreshShadow();
        }

        internal void RefreshShadow()
        {
            if (_shadowDescription is not { } description || _placement is not { } placement || !owner._popupComposited)
            {
                _shadow?.Dispose();
                _shadow = null;
                return;
            }
            var layer = _shadow ??= new(owner._display, root, _window, owner._popupArgbVisual);
            layer.Upload(description, _rootX, _rootY, placement);
            owner.SetPopupOpacity(layer.Window, _shadowOpacity);
            layer.SetVisible(_visible);
            X11Native.XFlush(owner._display);
        }

        public void SetOutline(UiOwnedPopupOutline? outline)
        {
            var handle = GetHandle();
            if (!owner.SupportsPopupShape())
                return;
            const int shapeBounding = 0, shapeSet = 0;
            if (outline is not { } shape || FramebufferSize.Width > short.MaxValue || FramebufferSize.Height > short.MaxValue)
            {
                if (_shaped)
                {
                    XShapeCombineMask(owner._display, handle, shapeBounding, 0, 0, 0, shapeSet);
                    X11Native.XFlush(owner._display);
                    _shaped = false;
                }
                return;
            }
            var source = shape.Rectangles();
            var rectangles = new ShapeRectangle[source.Count];
            for (var i = 0; i < source.Count; i++)
            {
                var rect = source[i];
                rectangles[i] = new(checked((short)rect.X), checked((short)rect.Y),
                    checked((ushort)rect.Width), checked((ushort)rect.Height));
            }
            ApplyBoundingShape(rectangles);
        }

        private void ApplyBoundingShape(ReadOnlySpan<ShapeRectangle> rectangles)
        {
            ApplyShape(0, rectangles);
            _shaped = true;
        }

        private void ApplyShape(int kind, ReadOnlySpan<ShapeRectangle> rectangles)
        {
            const int shapeSet = 0, shapeUnion = 1, yxBanded = 3;
            // ShapeRectangles has a four-word header and two words per rectangle.
            var batchSize = (int)Math.Min((XMaxRequestSize(owner._display) - 4) / 2, int.MaxValue);
            fixed (ShapeRectangle* data = rectangles)
            {
                var initial = Math.Min(rectangles.Length, batchSize);
                XShapeCombineRectangles(owner._display, _window, kind, 0, 0, data, initial, shapeSet, yxBanded);
                for (var offset = initial; offset < rectangles.Length; offset += batchSize)
                    XShapeCombineRectangles(owner._display, _window, kind, 0, 0, data + offset,
                        Math.Min(rectangles.Length - offset, batchSize), shapeUnion, yxBanded);
            }
            X11Native.XFlush(owner._display);
        }

        public void Dispose()
        {
            if (_window == 0)
                return;
            if (Environment.CurrentManagedThreadId != owner._ownerThread)
                throw new InvalidOperationException("X11 popup operations require the owner window thread.");
            _shadow?.Dispose();
            _shadow = null;
            _surface.Dispose();
            X11Native.XDestroyWindow(owner._display, _window);
            if (bitmapColormap != 0)
                _ = XFreeColormap(owner._display, bitmapColormap);
            X11Native.XFlush(owner._display);
            owner._ownedPopups!.Remove(_window);
            _window = 0;
        }

        private nuint GetHandle()
        {
            owner.CheckOwner();
            ObjectDisposedException.ThrowIf(_window == 0, this);
            return _window;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowAttributes
    {
        internal nuint BackgroundPixmap, BackgroundPixel, BorderPixmap, BorderPixel;
        internal int BitGravity, WindowGravity, BackingStore;
        internal nuint BackingPlanes, BackingPixel;
        internal int SaveUnder;
        internal nint EventMask, DoNotPropagateMask;
        internal int OverrideRedirect;
        internal nuint ColorMap, Cursor;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowHints
    {
        internal nint Flags;
        internal int Input, InitialState;
        internal nuint IconPixmap, IconWindow;
        internal int IconX, IconY;
        internal nuint IconMask, WindowGroup;
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct ShapeRectangle(short X, short Y, ushort Width, ushort Height);

    [LibraryImport("libXext.so.6")]
    private static partial int XShapeQueryExtension(nint display, out int eventBase, out int errorBase);

    [LibraryImport("libXext.so.6")]
    private static partial void XShapeCombineMask(nint display, nuint window, int kind, int x, int y, nuint mask, int operation);

    [LibraryImport("libXext.so.6")]
    private static partial void XShapeCombineRectangles(nint display, nuint window, int kind, int x, int y,
        ShapeRectangle* rectangles, int count, int operation, int ordering);

    [LibraryImport("libX11.so.6")]
    private static partial nint XMaxRequestSize(nint display);

    [LibraryImport("libX11.so.6")]
    private static partial int XChangeWindowAttributes(nint display, nuint window, nuint mask, ref WindowAttributes attributes);
    [LibraryImport("libX11.so.6")]
    private static partial nint XDefaultVisual(nint display, int screen);
    [LibraryImport("libX11.so.6")]
    private static partial int XDefaultDepth(nint display, int screen);
    [LibraryImport("libX11.so.6")]
    private static partial int XSetTransientForHint(nint display, nuint window, nuint owner);
    [LibraryImport("libX11.so.6")]
    private static partial int XSetWMHints(nint display, nuint window, ref WindowHints hints);
    [LibraryImport("libX11.so.6")]
    private static partial int XMoveResizeWindow(nint display, nuint window, int x, int y, uint width, uint height);
    [LibraryImport("libX11.so.6")]
    private static partial int XMoveWindow(nint display, nuint window, int x, int y);
    [LibraryImport("libX11.so.6")]
    private static partial int XUnmapWindow(nint display, nuint window);
}

using System.Runtime.InteropServices;
using Duxel.Core;

namespace Duxel.Platform.Windows;

public sealed partial class WindowsPlatformBackend
{
    private const uint PopupLayeredStyle = 0x00080000;
    private const uint PopupInputTransparent = 0x00000020;
    private const uint LayeredInputTransparent = PopupLayeredStyle | PopupInputTransparent;

    private sealed unsafe class OwnedPopupShadowWindow : IDisposable
    {
        private const uint ShowWindowPosition = 0x0040;
        private readonly nint _popup;
        private readonly nint _handle;
        private PlatformPopupBounds _bounds;
        private UiOwnedPopupShadow? _description;
        private uint[] _pixels = [];

        internal OwnedPopupShadowWindow(WindowsPlatformBackend owner, nint popup, bool excludeFromCapture)
        {
            _popup = popup;
            var windowClass = Marshal.StringToHGlobalUni("STATIC");
            try
            {
                _handle = CreateWindowExW(PopupExtendedStyle | LayeredInputTransparent, windowClass, "",
                    0x80000000, 0, 0, 1, 1, owner._windowHandle, 0, owner._instanceHandle, 0);
                if (_handle == 0)
                    throw new InvalidOperationException($"Creating the owned popup shadow failed: {Marshal.GetLastPInvokeError()}.");
                ApplyOwnedWindowCaptureExclusion(_handle, excludeFromCapture);
            }
            finally { Marshal.FreeHGlobal(windowClass); }
        }

        internal void Upload(UiOwnedPopupShadow shadow, Point origin, PlatformPopupBounds menu, byte opacity)
        {
            if (!UiOwnedPopupShadow.Same(_description, shadow))
            {
                var raster = shadow.Rasterize();
                _pixels = new uint[checked(raster.Width * raster.Height)];
                UiOwnedPopupShadow.CopyPremultipliedBgra(raster, _pixels);
                _description = shadow;
            }
            UploadLayeredBitmap(_handle, ScreenPosition(origin, menu, shadow.Bounds), shadow.Bounds.Width, shadow.Bounds.Height, _pixels, opacity);
            _bounds = shadow.Bounds;
        }

        internal void Move(Point origin, PlatformPopupBounds menu)
        {
            var screen = ScreenPosition(origin, menu, _bounds);
            _ = SetWindowPos(_handle, 0, screen.x, screen.y, 0, 0, SwpNoSize | SwpNoActivate | SwpNoZOrder);
        }

        internal void SetVisible(bool visible)
        {
            if (visible)
            {
                // Both windows belong to the main window. Place the shadow immediately below its menu.
                if (!SetWindowPos(_handle, _popup, 0, 0, 0, 0,
                    SwpNoMove | SwpNoSize | SwpNoActivate | NoOwnerZOrder | ShowWindowPosition))
                    throw new InvalidOperationException("Showing the owned popup shadow failed.");
            }
            else
                _ = ShowWindow(_handle, 0);
        }

        public void Dispose() => _ = DestroyWindow(_handle);

        private static Point ScreenPosition(Point origin, PlatformPopupBounds menu, PlatformPopupBounds shadow)
            => new() { x = checked(origin.x + menu.X + shadow.X), y = checked(origin.y + menu.Y + shadow.Y) };
    }

    private static unsafe void UploadLayeredBitmap(nint window, Point screen, int width, int height, ReadOnlySpan<uint> pixels, byte opacity)
    {
        if (pixels.Length != checked(width * height))
            throw new ArgumentException("The popup bitmap must match its native dimensions.", nameof(pixels));
        var dc = CreateCompatibleDC(0);
        if (dc == 0)
            throw new InvalidOperationException("Creating the popup drawing context failed.");
        nint bitmap = 0, previous = 0;
        try
        {
            var header = new DibHeader { Size = (uint)sizeof(DibHeader), Width = width, Height = -height, Planes = 1, BitCount = 32 };
            bitmap = CreateDIBSection(dc, &header, 0, out var bits, 0, 0);
            if (bitmap == 0 || bits == 0)
                throw new InvalidOperationException("Allocating the popup bitmap failed.");
            pixels.CopyTo(new((void*)bits, pixels.Length));
            previous = SelectObject(dc, bitmap);
            if (previous == 0 || previous == new nint(-1))
                throw new InvalidOperationException("Selecting the popup bitmap failed.");
            var size = new ShadowBitmapSize(width, height);
            var zero = new Point();
            var blend = new ShadowBlend(0, 0, opacity, 1);
            if (!UpdateLayeredWindow(window, 0, &screen, &size, dc, &zero, 0, &blend, 2))
                throw new InvalidOperationException($"Uploading the popup bitmap failed: {Marshal.GetLastPInvokeError()}.");
        }
        finally
        {
            if (previous != 0 && previous != new nint(-1))
                _ = SelectObject(dc, previous);
            if (bitmap != 0)
                _ = DeleteObject(bitmap);
            _ = DeleteDC(dc);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DibHeader
    {
        public uint Size;
        public int Width, Height;
        public ushort Planes, BitCount;
        public uint Compression, SizeImage;
        public int XPixelsPerMeter, YPixelsPerMeter;
        public uint ColorsUsed, ColorsImportant;
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct ShadowBitmapSize(int Width, int Height);

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct ShadowBlend(byte Operation, byte Flags, byte ConstantAlpha, byte Format);

    [LibraryImport("gdi32.dll")]
    private static partial nint CreateCompatibleDC(nint dc);

    [LibraryImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DeleteDC(nint dc);

    [LibraryImport("gdi32.dll")]
    private static unsafe partial nint CreateDIBSection(nint dc, DibHeader* header, uint usage, out nint bits, nint section, uint offset);

    [LibraryImport("gdi32.dll")]
    private static partial nint SelectObject(nint dc, nint graphicsObject);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static unsafe partial bool UpdateLayeredWindow(nint window, nint destinationDc, Point* destination, ShadowBitmapSize* size,
        nint sourceDc, Point* source, uint key, ShadowBlend* blend, uint flags);
}

using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using Duxel.App;
using Duxel.Core;
using Duxel.Metal;
using static Duxel.MacOS.App.MacNative;

namespace Duxel.MacOS.App;

internal static unsafe partial class MacNative
{
    [StructLayout(LayoutKind.Sequential)]
    internal readonly record struct ControlView(int Kind, int State, int Dark, int Segment,
        float X, float Y, float Width, float Height, float Value, int Offset, int Length,
        float TextX, float TextY, float TextWidth, float TextHeight);

    [LibraryImport(Library)]
    internal static partial int dx_control_views(nint window, ControlView* views, int count, char* titles, int length);
}

internal sealed unsafe partial class MacPlatformBackend : IMetalControlPresenter, IDesktopControlTracking
{
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void TrackingInput(Event* events, int count, int inactive);
    private TrackingInput? _tracking;
    private nint _trackingCallback;
    private ExceptionDispatchInfo? _trackingError;

    Action? IDesktopControlTracking.PublishTrackingInput
    {
        set
        {
            _tracking = value is null ? null : (events, count, inactive) =>
            {
                // Never unwind the AppKit tracking loop through a managed exception.
                try
                {
                    ReadInput(new(events, count), inactive != 0);
                    value();
                }
                catch (Exception error) { _trackingError ??= ExceptionDispatchInfo.Capture(error); }
            };
            _trackingCallback = _tracking is null ? 0 : Marshal.GetFunctionPointerForDelegate(_tracking);
        }
    }

    private UiSystemControlVisual[]? _pendingControls;
    private char[] _controlTitles = [];

    // Coalesce requests without blocking Metal on an event or main-thread call.
    void IMetalControlPresenter.ShowControls(UiSystemControlVisual[] controls)
    {
        if (Interlocked.Exchange(ref _pendingControls, controls) is null) WakeEvents();
    }

    private void PresentControls()
    {
        var controls = Interlocked.Exchange(ref _pendingControls, null);
        if (controls is null || _closed) return;
        int length = 0;
        foreach (var item in controls) length += item.Title.Length;
        if (length > _controlTitles.Length) Array.Resize(ref _controlTitles, length);
        var views = stackalloc ControlView[controls.Length];
        int offset = 0;
        for (int i = 0; i < controls.Length; ++i)
        {
            var item = controls[i];
            var b = item.Bounds;
            int state = (item.Selected ? 1 : 0) + (!item.Enabled ? 4 : item.Pressed ? 2 : 0);
            item.Title.AsSpan().CopyTo(_controlTitles.AsSpan(offset));
            var inner = item.EditorViewport;
            views[i] = new((int)item.Part, state, item.Dark ? 1 : 0, item.PressedSegment,
                b.X, b.Y, b.Width, b.Height, item.Value, offset, item.Title.Length,
                inner.X, inner.Y, inner.Width, inner.Height);
            offset += item.Title.Length;
        }
        fixed (char* text = _controlTitles)
            if (dx_control_views(_window, views, controls.Length, text, length) == 0)
                throw new InvalidOperationException("AppKit could not present the requested controls.");
    }
}

using System.Collections.Concurrent;
using Duxel.Core;
using Duxel.Vulkan;

namespace Duxel.App;

internal sealed class DuxelOwnedMenuPopups(IPlatformOwnedPopupHost host, IPlatformEventWakeBackend wake) : IDesktopMenuPopups
{
    private readonly ConcurrentQueue<Action> _platformWork = new();
    private readonly Dictionary<string, Popup> _popups = new(StringComparer.Ordinal);
    private readonly List<string> _inactive = [];
    private readonly HashSet<string> _active = new(StringComparer.Ordinal);
    private string? _retained;

    private sealed class Popup(IPlatformOwnedPopup window, VulkanRendererBackend.OwnedPopupPresentation? presentation,
        VulkanRendererBackend.OwnedPopupBitmap? bitmap, PlatformPopupBounds bounds, UiOwnedPopupOutline? outline,
        UiOwnedPopupShadow? shadow, byte opacity, bool inputEnabled, UiOwnedPopupCapturePolicy capturePolicy)
    {
        internal readonly IPlatformOwnedPopup Window = window;
        internal readonly VulkanRendererBackend.OwnedPopupPresentation? Presentation = presentation;
        internal readonly VulkanRendererBackend.OwnedPopupBitmap? Bitmap = bitmap;
        internal readonly UiOwnedPopupCapturePolicy CapturePolicy = capturePolicy;
        internal PlatformPopupBounds Bounds = bounds;
        internal UiOwnedPopupOutline? Outline = outline;
        internal UiOwnedPopupShadow? Shadow = shadow;
        internal byte Opacity = opacity;
        internal bool InputEnabled = inputEnabled;
        internal bool Visible;
        internal (UiTextureId Output, UiOwnedPopupBlit? Blit, byte Opacity, PlatformSize Size)? BitmapFrame;
    }

    // Native window creation and changes stay on the platform event thread.
    // Vulkan queues and swapchains stay on the render submission thread.
    public void DrainPlatformWork()
    {
        while (_platformWork.TryDequeue(out var action))
            action();
    }

    private T OnPlatformThread<T>(Func<T> action)
    {
        if (host is IPlatformOwnedPopupDispatcher dispatcher)
        {
            T value = default!;
            dispatcher.DispatchOwnedPopupAction(() => value = action());
            return value;
        }
        var result = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        _platformWork.Enqueue(() =>
        {
            try { result.SetResult(action()); }
            catch (Exception error) { result.SetException(error); }
        });
        wake.WakeEvents();
        return result.Task.GetAwaiter().GetResult();
    }

    private void OnPlatformThread(Action action) =>
        OnPlatformThread(() =>
        {
            action();
            return true;
        });

    private IPlatformOwnedPopup CreateWindow(UiOwnedMenuPopup request)
    {
        if (request.CapturePolicy != UiOwnedPopupCapturePolicy.Inherit)
            return ((IPlatformOwnedPopupCaptureHost)host).CreateOwnedPopup(request.CapturePolicy, request.BitmapPresentation, request.InputEnabled);

        return request.BitmapPresentation
            ? ((IPlatformBitmapPopupHost)host).CreateBitmapPopup(request.InputEnabled)
            : host.CreateOwnedPopup();
    }

    public void PrepareFrame(IDesktopRendererBackend backend, ReadOnlySpan<UiOwnedMenuPopup> requests)
    {
        if (requests.IsEmpty && _popups.Count == 0)
            return;

        var renderer = (VulkanRendererBackend)backend;
        _active.Clear();
        var supportsCapturePolicy = host is IPlatformOwnedPopupCaptureHost { SupportsOwnedPopupCapturePolicy: true };
        foreach (var request in requests)
        {
            if (request.CapturePolicy != UiOwnedPopupCapturePolicy.Inherit && !supportsCapturePolicy)
                throw new PlatformNotSupportedException("This platform cannot set an independent capture policy for an owned surface.");
            _active.Add(request.MenuId);
        }
        if (_retained is { } retained && _active.Contains(retained))
            _retained = null;

        _inactive.Clear();
        foreach (var (output, popup) in _popups)
            if (!_active.Contains(output) && _retained != output)
                _inactive.Add(output);
        foreach (var output in _inactive)
        {
            var popup = _popups[output];
            SetVisible(popup, false);
            if (_retained is { } previous)
                ClosePopup(previous);
            _retained = output;
        }

        foreach (var request in requests)
        {
            var bounds = request.Bounds;
            _popups.TryGetValue(request.MenuId, out var popup);
            if (popup is not null && (popup.CapturePolicy != request.CapturePolicy || (popup.Bitmap is not null) != request.BitmapPresentation))
            {
                // Keep the window's affinity fixed for the lifetime of its pixels.
                ClosePopup(request.MenuId);
                popup = null;
            }
            if (popup is null)
            {
                var window = OnPlatformThread(() => CreateWindow(request));
                try
                {
                    OnPlatformThread(() =>
                    {
                        window.Place(bounds);
                        if (request.Outline.HasValue && window is IPlatformOwnedPopupShape shaped)
                            shaped.SetOutline(request.Outline);
                        if (!request.BitmapPresentation && (request.Opacity != 255 || !request.InputEnabled) && window is IPlatformOwnedPopupMotion motion)
                            motion.SetMotion(request.Opacity, request.InputEnabled);
                        if (request.Shadow.HasValue && window is IPlatformOwnedPopupShadow shadowed)
                            shadowed.SetShadow(request.Shadow, request.Opacity);
                    });
                    var presentation = request.BitmapPresentation ? null : renderer.CreateOwnedPopupPresentation(window, request.Output, OnPlatformThread);
                    var bitmap = request.BitmapPresentation ? renderer.CreateOwnedPopupBitmap() : null;
                    _popups.Add(request.MenuId, new(window, presentation, bitmap, bounds, request.Outline, request.Shadow,
                        request.Opacity, request.InputEnabled, request.CapturePolicy));
                }
                catch
                {
                    OnPlatformThread(window.Dispose);
                    throw;
                }
            }
            else
            {
                if (popup.Presentation is { } presentation)
                    presentation.Output = request.Output;
                var move = popup.Bounds != bounds;
                if (popup.Bitmap is not null && (popup.Bounds.Width != bounds.Width || popup.Bounds.Height != bounds.Height))
                    SetVisible(popup, false);
                var reshape = !UiOwnedPopupOutline.Same(popup.Outline, request.Outline)
                    ? popup.Window as IPlatformOwnedPopupShape : null;
                var opacityChanged = popup.Opacity != request.Opacity;
                var inputChanged = popup.InputEnabled != request.InputEnabled;
                var shadow = !UiOwnedPopupShadow.Same(popup.Shadow, request.Shadow) || (opacityChanged && request.Shadow.HasValue)
                    ? popup.Window as IPlatformOwnedPopupShadow : null;
                var motion = popup.Bitmap is null && (opacityChanged || inputChanged)
                    ? popup.Window as IPlatformOwnedPopupMotion : null;
                if (move || reshape is not null || shadow is not null || motion is not null || inputChanged)
                {
                    OnPlatformThread(() =>
                    {
                        if (move)
                            popup.Window.Place(bounds);
                        reshape?.SetOutline(request.Outline);
                        motion?.SetMotion(request.Opacity, request.InputEnabled);
                        if (popup.Bitmap is not null && inputChanged)
                            ((IPlatformBitmapPopup)popup.Window).SetBitmapInputEnabled(request.InputEnabled);
                        shadow?.SetShadow(request.Shadow, request.Opacity);
                    });
                    popup.Bounds = bounds;
                    popup.Outline = request.Outline;
                    popup.Shadow = request.Shadow;
                    popup.Opacity = request.Opacity;
                    popup.InputEnabled = request.InputEnabled;
                }
            }
        }
    }

    public bool TryPresent(ReadOnlySpan<UiOwnedMenuPopup> requests)
    {
        var complete = true;
        foreach (var request in requests)
        {
            var popup = _popups[request.MenuId];
            if (popup.Bitmap is { } bitmap)
            {
                var extent = new PlatformSize(request.Bounds.Width, request.Bounds.Height);
                var ready = bitmap.TryRead(request.Output, extent, out var pixels);
                complete &= ready;
                var bitmapFrame = (request.Output, request.Blit, request.Opacity, extent);
                if (pixels.IsEmpty && popup.BitmapFrame != bitmapFrame)
                    pixels = bitmap.LastPixels(request.Output, extent);
                if (!pixels.IsEmpty)
                {
                    pixels = bitmap.Transform(pixels, extent, request.Blit);
                    OnPlatformThread(() => ((IPlatformBitmapPopup)popup.Window).UploadPremultipliedBgra(pixels.Span, request.Opacity));
                    popup.BitmapFrame = bitmapFrame;
                    SetVisible(popup, true);
                    if (request.Presentation is { } readySignal)
                        readySignal.Submitted = true;
                }
                else if (ready)
                    SetVisible(popup, true);
                continue;
            }

            var presentation = popup.Presentation!;
            if (!popup.Visible && presentation.TryPrepare())
                SetVisible(popup, true);
            if (!popup.Visible || !presentation.TryPresent(request.Blit))
                complete = false;
            else if (request.Presentation is { } readiness)
                readiness.Submitted = true;
        }
        return complete;
    }

    private void SetVisible(Popup popup, bool visible)
    {
        if (popup.Visible == visible)
            return;
        OnPlatformThread(() => popup.Window.SetVisible(visible));
        popup.Visible = visible;
    }

    private void ClosePopup(string id)
    {
        var popup = _popups[id];
        SetVisible(popup, false);
        popup.Presentation?.Dispose();
        popup.Bitmap?.Dispose();
        OnPlatformThread(popup.Window.Dispose);
        _popups.Remove(id);
    }

    public void Dispose()
    {
        foreach (var output in _popups.Keys.ToArray())
            ClosePopup(output);
    }
}

using Duxel.App;
using Duxel.Core;
using Duxel.Gallery;
using Duxel.Platform.Windows;

internal static class WindpostSessionTests
{
    public static void Run(string output)
    {
        Directory.CreateDirectory(output);
        var file = Path.Combine(output, "gallery.png");
        if (File.Exists(file)) throw new IOException("Choose a fresh folder.");
        const int width = 1440, height = 900;
        var session = new DuxelAppSession();
        using var observer = new ObserverScreen(ObserverServices.CreateWindows(), session)
        {
            SelectedPage = WindpostPage.PageTitle
        };
        using var platform = new WindowsPlatformBackend(new()
        {
            Width = width, Height = height, Title = "Duxel Gallery · Windpost 3D", VSync = false,
            EnableOrderedInput = true, FrameInvalidated = session.RequestFrame,
            KeyRepeatSettingsProvider = new WindowsKeyRepeatSettingsProvider(), TrayOptions = new()
        });
        var screen = new OrbitScreen(observer, session, platform, file);
        session.RunCore(new()
        {
            Screen = screen, Design = UiCompiledDesign.Windows11Dark,
            Window = new() { Width = width, Height = height, VSync = false },
            Font = GalleryText.ConfigureFonts(new() { FastStartup = false }),
            Frame = new()
            {
                EnableIdleFrameSkip = true, UseEventDrivenPlatformLoop = true,
                Capture = screen.Capture, IsAnimationActiveProvider = () => !observer.UpdateOnlyOnChange
            }
        }, platform);
        var series = screen.Intervals.Order().ToArray();
        if (series.Length < 60 || screen.MaxError > .02f || screen.Angles < 60 || !screen.Released || !File.Exists(file))
            throw new InvalidOperationException($"Orbit: {series.Length} presents, {screen.Angles} angles, " +
                $"maximum error {screen.MaxError:F3} rad, released={screen.Released}.");
        Console.WriteLine($"PASS Windows Gallery continuous orbit: {screen.Angles} moves, " +
            $"{series.Length} QueuePresent intervals p50={series[series.Length/2]:F2} ms " +
            $"p95={series[(int)(series.Length*.95)]:F2} ms, maximum error {screen.MaxError:F4} rad.");
    }

    private sealed class OrbitScreen(ObserverScreen gallery, DuxelAppSession session,
        WindowsPlatformBackend platform, string file) : UiScreen
    {
        internal DuxelFrameCapture Capture { get; } = new();
        internal List<double> Intervals { get; } = [];
        internal float MaxError;
        internal int Angles;
        internal bool Released;
        private int _frame, _x, _y;
        private float _startX, _startYaw, _lastYaw;
        private ulong _sequence;
        private readonly WindpostPage _page = (WindpostPage)gallery.RenderLabForPage(WindpostPage.PageTitle);

        public override void Render(UiImmediateContext ui)
        {
            gallery.Render(ui);
            if (!ui.IsPresentationPass) return;
            ++_frame;
            if (_frame == 120 && !Capture.Request(image =>
                BrowserPng.Write(file, image.Width, image.Height, image.RgbaPixels)))
                throw new InvalidOperationException("Could not capture the Gallery.");
            if (_frame == 150)
            {
                var title = GalleryText.Format("{0} preview", GalleryText.Get(_page.Title));
                var area = platform.AccessibilityTree.CaptureSnapshot().Elements.Single(element =>
                    element.Node.Role == UiAccessibilityRole.Pane && element.Node.Name == title).Node.Bounds;
                _x = (int)((area.X + area.Width * .5f) * ui.ContentScale);
                _y = (int)((area.Y + area.Height * .5f) * ui.ContentScale);
                Send(0x0200, _x, false);
                Send(0x0201, _x, true);
            }
            if (_frame > 150 && !Released)
            {
                if (ui.IsMouseDown(0))
                {
                    if (_startX == 0)
                    {
                        _startX = ui.GetMousePos().X;
                        _lastYaw = _startYaw = _page.Yaw;
                    }
                    var metrics = ui.GetRendererFrameMetrics();
                    if (_sequence != metrics.PresentationSequence && metrics.PresentationIntervalSeconds > 0)
                        Intervals.Add(metrics.PresentationIntervalSeconds * 1000);
                    _sequence = metrics.PresentationSequence;
                    float expected = _startYaw - .011f * (ui.GetMousePos().X - _startX);
                    MaxError = Math.Max(MaxError, Math.Abs(_page.Yaw - expected));
                    if (_lastYaw != _page.Yaw) Angles++;
                    _lastYaw = _page.Yaw;
                    int step = _frame - 150;
                    if (step <= 240) Send(0x0200, _x + (int)MathF.Round(136 * MathF.Sin(step * MathF.Tau / 120)), true);
                    else Send(0x0202, _x, false);
                }
                else if (_startX > 0)
                {
                    Released = true;
                    session.Exit();
                    return;
                }
            }
            if (_frame > 460) throw new TimeoutException("The native window did not receive the drag.");
            session.RequestFrame();
        }

        private void Send(uint message, int x, bool held)
        {
            if (!PresentationTestPlatform.PostMessage(platform.WindowHandle, message,
                held ? 1u : 0u, (nint)((_y << 16) | (x & 0xffff))))
                throw new InvalidOperationException("Cannot queue input on the Gallery test window.");
        }
    }
}

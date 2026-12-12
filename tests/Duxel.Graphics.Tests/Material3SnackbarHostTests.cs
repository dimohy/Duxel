using System.Buffers.Binary;
using Duxel.Core;
using Duxel.Material3;

internal static class Material3SnackbarHostTests
{
    internal static void Run(Action<bool, string> check)
    {
        const int width = 440;
        const int height = 190;
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Light);
        var state = new Material3SnackbarHostState();
        check(state.CurrentSnackbarData is null, "An empty host does not expose current snackbar data");
        using var host = Material.SnackbarHost(state);
        UiFluentProviderTheme? motionTheme = null;
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);

        byte[] Frame(float dt = 1f / 60, bool snap = false, double minimum = 0, UiInputState? input = null) => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 8);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, height), ui.GetStyle().WindowBg, ui.WhiteTextureId);
            using var scope = ui.BeginFluentProvider(motionTheme);
            host.Render(ui);
        }, input ?? idle, prefersReducedMotion: snap, deltaTime: dt, minimumNotificationDuration: minimum);
        UiColor Pixel(byte[] frame) => new(BinaryPrimitives.ReadUInt32LittleEndian(frame.AsSpan((28 * width + 170) * 4, 4)));
        UiAccessibilityNode? Node(string name) => tree.CaptureSnapshot().Elements.Where(element => element.Node.Name == name)
            .Select(element => (UiAccessibilityNode?)element.Node).FirstOrDefault();

        var backdrop = Pixel(Frame());
        var count = 0;
        state.ShowSnackbar("Opening snackbar", actionLabel: "Undo", onAction: () => count++);
        var first = Pixel(Frame());
        var small = Node("Undo")?.Bounds ?? default;
        var middle = Pixel(Frame(.03f));
        var settled = Pixel(Frame(.6f));
        var button = Node("Undo")?.Bounds ?? default;
        var fill = Material3Theme.LightColors.InverseSurface ?? Material3Theme.LightColors.OnSurface;
        check(first == backdrop && middle != backdrop && middle != fill && settled == fill,
            $"The host fades the new snackbar from zero through partial opacity to full ink ({first.Rgba:X8}, {middle.Rgba:X8}, {settled.Rgba:X8})");
        check(small.Width > 0 && small.Width < button.Width && button.Height == 48,
            $"Live snackbar hit and accessibility bounds follow the scale spring ({small}, {button})");

        var point = new UiVector2(button.X + button.Width / 2, button.Y + button.Height / 2);
        _ = Frame(input: idle with { MousePosition = point, LeftMousePressed = true, LeftMouseDown = true });
        state.Dismiss();
        var exitStart = Pixel(Frame(input: idle with { MousePosition = point, LeftMouseReleased = true }));
        var exitMiddle = Pixel(Frame(.03f));
        var exitEnd = Pixel(Frame(.6f));
        check(exitStart == fill && exitMiddle != fill && exitMiddle != backdrop && exitEnd == backdrop && count == 0 && Node("Undo") is null,
            "Outgoing snackbar pixels fade while its old press and accessible button retire immediately");

        var slow = SpringTheme(100);
        var fast = SpringTheme(9000);
        motionTheme = slow;
        state.ShowSnackbar("Notice", duration: Material3SnackbarDuration.Indefinite);
        _ = Frame();
        var slowOpening = Pixel(Frame(.08f));
        motionTheme = fast;
        var switchOpening = Pixel(Frame(.001f));
        check(slowOpening != backdrop && switchOpening != backdrop && switchOpening != fill && Pixel(Frame(.16f)) == fill,
            "An entering snackbar keeps its current opacity when the theme changes and settles with the new spring");

        motionTheme = slow;
        state.Dismiss();
        _ = Frame();
        var slowClosing = Pixel(Frame(.08f));
        motionTheme = fast;
        var switchClosing = Pixel(Frame(.001f));
        check(slowClosing != fill && switchClosing != fill && switchClosing != backdrop && Pixel(Frame(.16f)) == backdrop,
            "An exiting snackbar continues its fade with the new theme spring");
        motionTheme = null;

        state.ShowSnackbar("Short notice");
        state.ShowSnackbar("Long notice", duration: Material3SnackbarDuration.Long);
        state.ShowSnackbar("Persistent notice", actionLabel: "Apply", onAction: () => count++);
        _ = Frame(snap: true, minimum: 6);
        _ = Frame(4.5f, snap: true, minimum: 6);
        check(Node("Short notice") is not null && Node("Long notice") is null,
            "The current snackbar honors the host's longer accessibility time without starting the next item");
        _ = Frame(1.6f, snap: true, minimum: 6);
        _ = Frame(snap: true, minimum: 6);
        check(Node("Short notice") is null && Node("Long notice") is not null,
            "A short snackbar advances the queue when the adjusted deadline expires");
        _ = Frame(9.5f, snap: true, minimum: 6);
        check(Node("Long notice") is not null, "The long duration applies from the notification's own entrance, even with a queue");
        _ = Frame(.6f, snap: true, minimum: 6);
        _ = Frame(snap: true, minimum: 6);
        _ = Frame(15, snap: true, minimum: 6);
        check(Node("Persistent notice") is not null && Node("Apply") is not null && Node("Long notice") is null,
            "A snackbar with an action stays until the user acts or dismisses it by default");
        state.Dismiss();
        check(Pixel(Frame(snap: true)) == backdrop && Node("Apply") is null,
            "Reduced motion removes the outgoing snackbar and its input immediately");

        using var activeToken = new CancellationTokenSource();
        using var queuedToken = new CancellationTokenSource();
        var wakes = 0;
        Action wake = () => Interlocked.Increment(ref wakes);
        state.ChangeFrameRequest(null, wake);
        var activeRequest = state.ShowSnackbarAsync("Active request", duration: Material3SnackbarDuration.Indefinite,
            cancellationToken: activeToken.Token);
        var queuedRequest = state.ShowSnackbarAsync("Queued request", cancellationToken: queuedToken.Token);
        var actionRequest = state.ShowSnackbarAsync(new Material3SnackbarVisuals("Ready to apply", "Apply queued",
            WithDismissAction: true, ActionOnNewLine: true));
        _ = Frame(snap: true);
        var oldData = state.CurrentSnackbarData;
        check(oldData?.Message == "Active request" && ReferenceEquals(oldData, state.CurrentSnackbarData),
            "Current snackbar data is stable while later requests are queued");
        var beforeQueueCancel = Volatile.Read(ref wakes);
        Task.Run(queuedToken.Cancel).GetAwaiter().GetResult();
        check(Cancelled(queuedRequest, queuedToken.Token) && Node("Active request") is not null
            && Volatile.Read(ref wakes) == beforeQueueCancel,
            "Cancelling a queued request off the UI thread preserves the current snackbar and its timeout");
        Task.Run(activeToken.Cancel).GetAwaiter().GetResult();
        check(Cancelled(activeRequest, activeToken.Token) && Volatile.Read(ref wakes) == beforeQueueCancel + 1,
            "Cancelling the active request off the UI thread wakes the host to display the next request");
        _ = Frame(snap: true);
        oldData!.Dismiss();
        oldData.PerformAction();
        check(Node("Ready to apply") is not null && Node("Active request") is null && Node("Queued request") is null
            && Node("Dismiss notification") is { Role: UiAccessibilityRole.Button },
            "The next async snackbar exposes its default close button and skips the cancelled queued request");
        check(state.CurrentSnackbarData?.Message == "Ready to apply" && !actionRequest.IsCompleted,
            "A cancelled request's data cannot dismiss or act on the new active request");
        Click("Apply queued");
        check(actionRequest.WaitAsync(TimeSpan.FromSeconds(3)).GetAwaiter().GetResult() == Material3SnackbarResult.ActionPerformed,
            "The async result reports the action selected through the rendered snackbar");

        var closeRequest = state.ShowSnackbarAsync("Close this request", withDismissAction: true,
            duration: Material3SnackbarDuration.Indefinite);
        _ = Frame(snap: true);
        Click("Dismiss notification");
        var timedRequest = state.ShowSnackbarAsync("Timed request");
        _ = Frame(snap: true);
        _ = Frame(dt: 4.2f, snap: true);
        check(closeRequest.WaitAsync(TimeSpan.FromSeconds(3)).GetAwaiter().GetResult() == Material3SnackbarResult.Dismissed
            && timedRequest.WaitAsync(TimeSpan.FromSeconds(3)).GetAwaiter().GetResult() == Material3SnackbarResult.Dismissed,
            "Both the rendered close button and host timeout complete an async snackbar as dismissed");

        var alreadyCancelled = state.ShowSnackbarAsync("Never shown", cancellationToken: activeToken.Token);
        _ = Frame(snap: true);
        check(Cancelled(alreadyCancelled, activeToken.Token) && Node("Never shown") is null && state.CurrentSnackbarData is null,
            "A request with a cancelled token never enters the visible snackbar queue");
        state.ChangeFrameRequest(wake, null);

        UiFluentProviderTheme SpringTheme(double stiffness)
        {
            var probe = new ThemeProbe();
            var spring = new Material3SpringSpec(1, stiffness);
            using var scope = Material.MaterialTheme(probe, new()
                { SpringScheme = new(FastSpatial: spring, FastEffects: spring) });
            _ = fixture.Capture(scope.Render);
            return new(probe.Theme);
        }

        void Click(string label)
        {
            var box = (Node(label) ?? throw new InvalidOperationException($"Expected {label} in the snackbar.")).Bounds;
            var pointer = new UiVector2(box.X + box.Width / 2, box.Y + box.Height / 2);
            _ = Frame(snap: true, input: idle with { MousePosition = pointer, LeftMousePressed = true, LeftMouseDown = true });
            _ = Frame(snap: true, input: idle with { MousePosition = pointer, LeftMouseReleased = true });
        }

        static bool Cancelled(Task<Material3SnackbarResult> task, CancellationToken expected)
        {
            try { _ = task.WaitAsync(TimeSpan.FromSeconds(3)).GetAwaiter().GetResult(); }
            catch (OperationCanceledException error) when (error.CancellationToken == expected) { return true; }
            return false;
        }
    }

    private sealed class ThemeProbe : UiControlWidget
    {
        internal UiTheme Theme = default!;
        protected override UiVector2 MeasureContent(UiControlContext context) => new(1, 1);
        protected override void RenderControl(UiImmediateContext ui) => Theme = new UiControlContext(ui).Theme;
    }
}

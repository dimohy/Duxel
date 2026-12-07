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
        using var host = Material.SnackbarHost(state);
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);

        byte[] Frame(float dt = 1f / 60, bool snap = false, double minimum = 0, UiInputState? input = null) => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 8);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, height), ui.GetStyle().WindowBg, ui.WhiteTextureId);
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
    }
}

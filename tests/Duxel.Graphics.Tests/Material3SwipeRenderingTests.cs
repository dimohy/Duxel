using Duxel.Core;
using Duxel.Material3;

internal static class Material3SwipeRenderingTests
{
    internal static void Run(string output, Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(250, 100));
        fixture.Context.SetDesign(Material3Theme.Light);
        var state = new Material3SwipeToDismissBoxState();
        var foreground = new PaintedSlot(new(52, 85, 204), widthFraction: .5f);
        var background = new PaintedSlot(new(184, 55, 42), widthFraction: 1);
        using var box = Dux.SizedBox(Material.SwipeToDismissBox(foreground, background, state, "Transparent card"), width: 200, height: 66);
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);

        void Draw(UiImmediateContext ui)
        {
            ui.EnableRootViewportContentLayout(contentPadding: 10);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, 250, 100), ui.GetStyle().WindowBg, ui.WhiteTextureId);
            box.Render(ui);
        }

        var atRest = fixture.Capture(Draw, idle);
        var backgroundRgb = 0xB8372A;
        var foregroundRgb = 0x3455CC;
        var canvasRgb = Rgb(atRest, 9, 20);
        check(Rgb(atRest, 30, 38) == foregroundRgb && Rgb(atRest, 175, 38) == backgroundRgb,
            "The background is painted behind the transparent half of the stationary card");
        check(background.AllocatedSize == new UiVector2(200, 66) && Rgb(atRest, 210, 38) == canvasRgb &&
            Rgb(atRest, 175, 76) == canvasRgb,
            "The background is constrained to the width and height of the swipe box");
        fixture.WriteCapturePng(Path.Combine(output, "swipe-background-at-rest.png"), atRest);

        var dismiss = state.DismissAsync(Material3SwipeToDismissValue.StartToEnd);
        fixture.Capture(Draw, idle);
        fixture.Context.State.AdvanceTime(.075f);
        var moving = fixture.Capture(Draw, idle);
        check(!dismiss.IsCompleted && Rgb(moving, 30, 38) == backgroundRgb && Rgb(moving, 130, 38) == foregroundRgb &&
            Rgb(moving, 210, 38) == canvasRgb,
            "Swipe motion keeps the background fixed while clipping the translated foreground");
        fixture.WriteCapturePng(Path.Combine(output, "swipe-background-in-motion.png"), moving);

        fixture.Context.State.AdvanceTime(.31f);
        var dismissed = fixture.Capture(Draw, idle);
        check(dismiss.IsCompletedSuccessfully && background.AllocatedSize == new UiVector2(200, 66) &&
            Rgb(dismissed, 30, 38) == backgroundRgb && Rgb(dismissed, 175, 38) == backgroundRgb,
            "A dismissed card leaves the same measured background fully visible");

        box.Options = new(226, 66);
        var resized = fixture.Capture(Draw, idle);
        check(state.RequireOffset() == 226 && !state.IsAnimationRunning && background.AllocatedSize == new UiVector2(226, 66) &&
            Rgb(resized, 230, 38) == backgroundRgb,
            "Resizing a dismissed swipe box updates the anchor without revealing the foreground again");
    }

    private static int Rgb(byte[] pixels, int x, int y)
    {
        var i = (y * 250 + x) * 4;
        return pixels[i] << 16 | pixels[i + 1] << 8 | pixels[i + 2];
    }

    private sealed class PaintedSlot(UiColor color, float widthFraction) : UiControlWidget
    {
        internal UiVector2 AllocatedSize { get; private set; }

        protected override UiVector2 MeasureContent(UiControlContext context) => context.ConstrainToLayout(new(500, 140));

        protected override void RenderControl(UiImmediateContext ui)
        {
            var constraints = new UiControlContext(ui).LayoutConstraints;
            AllocatedSize = new(constraints.MaxWidth, constraints.MaxHeight);
            var origin = ui.GetCursorScreenPos();
            ui.GetWindowDrawList().AddRectFilled(new(origin.X, origin.Y, AllocatedSize.X * widthFraction, AllocatedSize.Y), color,
                ui.WhiteTextureId);
        }
    }
}

using System.Buffers.Binary;
using Duxel.Core;
using Duxel.Material3;

internal static class Material3TooltipMotionTests
{
    internal static void Run(Action<bool, string> check)
    {
        CheckTonalElevation(check);
        const int width = 520;
        const int height = 250;
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        var fill = new UiColor(24, 58, 95);
        var background = new UiColor(237, 235, 239);
        foreach (var expressive in new[] { false, true })
        {
            using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, height));
            using var tree = new UiAccessibilityTree();
            fixture.Context.SetAccessibilityTree(tree);
            fixture.Context.SetDesign(expressive ? Material3Theme.ExpressiveLight : Material3Theme.Light);
            var state = new Material3TooltipState();
            var calls = 0;
            using var content = Material.RichTooltip(Material.Button("Motion anchor", () => { }), Material.Text("Tooltip body"), "Motion tip",
                state, action: Material.TextButton("Tooltip action", () => calls++), options: new(Position: UiPopupPosition.Below,
                    ContainerColor: fill, WithCaret: true, ShadowElevation: 0));
            byte[] Frame(float dt = 1f / 60, UiInputState? input = null, bool reduced = false) => fixture.Capture(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 30);
                ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, height), background, ui.WhiteTextureId);
                content.Render(ui);
            }, input ?? idle, prefersReducedMotion: reduced, deltaTime: dt);
            UiAccessibilityNode? Find(string name) => tree.CaptureSnapshot().Elements.Where(item => item.Node.Name == name)
                .Select(item => (UiAccessibilityNode?)item.Node).FirstOrDefault();
            static UiVector2 Center(UiRect bounds) => new(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
            static UiColor Pixel(byte[] data, UiVector2 point)
                => new(BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(((int)point.Y * width + (int)point.X) * 4, 4)));

            _ = Frame();
            state.Show();
            var start = Frame();
            var initial = Find("Motion tip")?.Bounds ?? default;
            var early = Frame(.04f);
            var partial = Find("Motion tip")?.Bounds ?? default;
            var solid = Frame(.35f);
            var full = Find("Motion tip")?.Bounds ?? default;
            var point = new UiVector2(full.X + full.Width / 2, full.Y + 11);
            check(full.Width > 0 && Math.Abs(initial.Width / full.Width - .8f) < .005f && partial.Width > initial.Width &&
                Pixel(start, point) == background && Pixel(early, point) != background && Pixel(early, point) != fill &&
                Pixel(solid, point) == fill,
                $"The tooltip scales from 80 percent and fades in to the surface color (expressive={expressive}, widths {initial.Width:0.00}/{partial.Width:0.00}/{full.Width:0.00})");

            var fullAction = Find("Tooltip action")?.Bounds ?? default;
            state.Dismiss();
            var leaving = Frame();
            var fading = Frame(.04f);
            check(!state.IsVisible && Find("Tooltip action") is null && Find("Motion tip") is null &&
                Pixel(leaving, point) == fill && Pixel(fading, point) != fill && Pixel(fading, point) != background,
                $"Dismiss retires accessibility immediately while frozen paint fades and shrinks (expressive={expressive})");
            var oldActionPoint = Center(fullAction);
            _ = Frame(.015f, idle with { MousePosition = oldActionPoint, LeftMousePressed = true, LeftMouseDown = true });
            _ = Frame(.015f, idle with { MousePosition = oldActionPoint, LeftMouseReleased = true });
            check(calls == 0, $"The exiting action cannot receive a click (expressive={expressive})");

            state.Show();
            _ = Frame();
            var reversed = Find("Motion tip")?.Bounds ?? default;
            check(reversed.Width > initial.Width && reversed.Width < full.Width,
                $"Reopening continues from the in-flight exit scale (expressive={expressive}, width {reversed.Width:0.00})");
            _ = Frame(.35f);
            state.Dismiss();
            _ = Frame();
            var gone = Frame(.4f);
            check(Pixel(gone, point) == background && Find("Motion tip") is null,
                $"The closing surface is retired after its spring settles (expressive={expressive})");

            state.Show();
            _ = Frame();
            _ = Frame(.025f);
            var scaledAction = Find("Tooltip action")?.Bounds ?? default;
            var scaledActionPoint = Center(scaledAction);
            _ = Frame(0, idle with { MousePosition = scaledActionPoint, LeftMousePressed = true, LeftMouseDown = true });
            _ = Frame(0, idle with { MousePosition = scaledActionPoint, LeftMouseReleased = true });
            check(calls == 1 && scaledAction.Width < fullAction.Width,
                $"The scaled action is clickable at the bounds reported to accessibility (expressive={expressive})");

            state.Dismiss();
            _ = Frame(reduced: true);
            state.Show();
            var instant = Frame(reduced: true);
            check(Pixel(instant, point) == fill && Find("Motion tip")?.Bounds == full,
                $"Reduced motion shows full size and opacity on the first frame (expressive={expressive})");
            state.Dismiss();
            instant = Frame(reduced: true);
            check(Pixel(instant, point) == background && Find("Motion tip") is null,
                $"Reduced motion also removes the tooltip without lingering paint (expressive={expressive})");
        }
    }

    private static void CheckTonalElevation(Action<bool, string> check)
    {
        const int width = 420;
        const int height = 260;
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        var custom = new UiColor(74, 112, 152);
        foreach (var dark in new[] { false, true })
        {
            using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, height));
            using var tree = new UiAccessibilityTree();
            fixture.Context.SetAccessibilityTree(tree);
            fixture.Context.SetDesign(dark ? Material3Theme.Dark : Material3Theme.Light);
            var colors = dark ? Material3Theme.DarkColors : Material3Theme.LightColors;
            var at10 = dark ? new UiColor(44, 40, 54) : new UiColor(235, 226, 243);
            var at12 = dark ? new UiColor(45, 41, 55) : new UiColor(234, 224, 243);

            foreach (var rich in new[] { false, true })
            foreach (var (container, tintEnabled) in new (UiColor?, bool)[]
                { (colors.Surface, true), (colors.Surface, false), (custom, true), (null, true) })
            {
                var probe = new TonalProbe();
                var remaining = new TonalProbe();
                var state = new Material3TooltipState();
                var target = Material.Button("Tonal anchor", () => { });
                var body = Material.Surface(probe, new(TonalElevation: 2), padding: 4);
                var tooltip = rich
                    ? Material.RichTooltip(target, body, "Tonal tip", state, options: new(Position: UiPopupPosition.Below,
                        WithCaret: true, ShadowElevation: 0, ContainerColor: container) { TonalElevation = 6 })
                    : Material.PlainTooltip(target, body, "Tonal tip", state, options: new(Position: UiPopupPosition.Below,
                        WithCaret: true, ShadowElevation: 0, ContainerColor: container) { TonalElevation = 6 });
                using var root = Dux.Column(new UiFlexOptions(Spacing: 104),
                    Material.Surface(Material.TonalElevationScope(tooltip, tintEnabled), new(TonalElevation: 4), padding: 4),
                    Material.Surface(remaining, padding: 4));
                state.Show();
                var data = fixture.Capture(ui =>
                {
                    ui.EnableRootViewportContentLayout(contentPadding: 30);
                    root.Render(ui);
                }, idle, prefersReducedMotion: true);
                var elements = tree.CaptureSnapshot().Elements;
                var bounds = elements.Single(e => e.Node.Name == "Tonal tip").Node.Bounds;
                var anchor = elements.Single(e => e.Node.Name == "Tonal anchor").Node.Bounds;
                UiColor Pixel(UiVector2 point) => new(BinaryPrimitives.ReadUInt32LittleEndian(
                    data.AsSpan(((int)point.Y * width + (int)point.X) * 4, 4)));
                var expectedFill = container == colors.Surface && tintEnabled ? at10
                    : container ?? (rich ? colors.SurfaceContainer : colors.InverseSurface!.Value);
                var fillPoint = new UiVector2(bounds.X + 2, bounds.Y + bounds.Height / 2);
                var caretPoint = new UiVector2(Math.Clamp(anchor.X + anchor.Width / 2, bounds.X + (rich ? 20 : 12),
                    bounds.X + bounds.Width - (rich ? 20 : 12)), bounds.Y - 2);
                check(Pixel(fillPoint) == expectedFill && Pixel(caretPoint) == expectedFill &&
                    Pixel(probe.Center) == (tintEnabled ? at12 : colors.Surface) && Pixel(remaining.Center) == colors.Surface,
                    $"Tonal elevation scopes the tooltip body, caret and nested surface (dark={dark}, rich={rich}, " +
                    $"container={container?.Rgba:X8}, enabled={tintEnabled}, pixels={Pixel(fillPoint).Rgba:X8}/{Pixel(caretPoint).Rgba:X8}/" +
                    $"{Pixel(probe.Center).Rgba:X8}/{Pixel(remaining.Center).Rgba:X8})");
            }
        }
    }

    private sealed class TonalProbe : UiControlWidget
    {
        internal UiVector2 Center { get; private set; }

        protected override UiVector2 MeasureContent(UiControlContext context) => context.LayoutConstraints.Constrain(new(56, 12));

        protected override void RenderControl(UiImmediateContext ui)
        {
            var size = MeasureContent(new(ui));
            var origin = ui.AllocateLayoutBox(size);
            Center = new(origin.X + size.X / 2, origin.Y + size.Y / 2);
            ui.FinishLayoutBox(origin, size);
        }
    }
}

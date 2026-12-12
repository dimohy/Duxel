using System.Buffers.Binary;
using Duxel.Core;
using Duxel.Material3;

internal static class Material3SheetSurfaceRenderingTests
{
    internal static void Run(string output, Action<bool, string> check)
    {
        CheckPredictiveBack(output, check);
        CheckModalOutline(check);
        CheckModalFling(check);
        CheckStandalonePredictiveBack(output, check);
        CheckWindowInsets(output, check);
        CheckOpeningWindowInsets(check);
        CheckNestedWindowInsets(check);
        CheckFocusedEditorWindowInsets(check);
        CheckStandaloneWindowInsets(output, check);
        const int width = 660;
        const int height = 240;
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        var state = new UiState<Material3SheetValue>(Material3SheetValue.Expanded);
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        var custom = new UiColor(218, 237, 247);
        var ink = new UiColor(149, 28, 53);
        var scrim = new UiColor(22, 10, 46, 128);

        UiWidget Standard(Material3SheetSurfaceOptions? options)
            => Material.BottomSheetScaffold(Material.Text("Page"), Material.Text("Sheet content"), state.Binding,
                options: new(Height: 200, PeekHeight: 48, ExpandedHeight: 120,
                    MaxWidth: 300, ShowDragHandle: false, ReducedMotion: true, Surface: options));

        UiWidget Modal(Material3SheetSurfaceOptions? options, UiColor? backdrop = null, bool showScrim = true)
            => Material.ModalBottomSheet("Modal surface", state.Binding,
                Dux.SizedBox(Material.Text("MMMM COLOR"), height: 76), new(MaxWidth: 300,
                    SkipPartiallyExpanded: true, ShowDragHandle: false, ReducedMotion: true, Surface: options, ScrimColor: backdrop)
                    { ShowScrim = showScrim });

        byte[] Capture(UiWidget widget, UiInputState? input = null) => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 8);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, height), ui.GetStyle().WindowBg, ui.WhiteTextureId);
            widget.Render(ui);
        }, input ?? idle);
        UiRect Bounds(string name, UiAccessibilityRole role)
            => tree.CaptureSnapshot().Elements.Single(element => element.Node.Name == name && element.Node.Role == role).Node.Bounds;
        UiColor Pixel(byte[] frame, int x, int y) => new(BinaryPrimitives.ReadUInt32LittleEndian(frame.AsSpan((y * width + x) * 4, 4)));

        using var standard = Standard(null);
        using var flat = Standard(new(TopCornerRadius: 0, ContainerColor: custom, ShadowElevation: 0));
        using var modal = Modal(null);
        using var omittedScrim = Modal(null, scrim, showScrim: false);
        using var paintedModal = Modal(new(TopCornerRadius: 12, ContainerColor: custom, ContentColor: ink), scrim);
        foreach (var dark in new[] { false, true })
        {
            var colors = dark ? Material3Theme.DarkColors : Material3Theme.LightColors;
            fixture.Context.SetDesign(dark ? Material3Theme.Dark : Material3Theme.Light);
            var expected = colors.SurfaceContainerLow ?? colors.SurfaceContainer;
            var reference = Capture(standard);
            var standardBounds = Bounds("Bottom sheet", UiAccessibilityRole.Group);
            var sx = (int)standardBounds.X;
            var sy = (int)standardBounds.Y;
            var bottom = (int)(standardBounds.Y + standardBounds.Height);
            check(Pixel(reference, sx + 150, sy + 35) == expected && Pixel(reference, sx + 2, sy + 2) != expected &&
                Pixel(reference, sx + 2, bottom - 2) == expected,
                $"Standard sheet uses the SurfaceContainerLow token and rounds only the top corners (dark={dark})");
            var square = Capture(flat);
            var corner = Pixel(square, sx + 2, sy + 2);
            var withoutShadow = Pixel(square, sx + 150, sy - 1);
            var withShadow = Pixel(reference, sx + 150, sy - 1);
            check(Bounds("Bottom sheet", UiAccessibilityRole.Group) == standardBounds &&
                corner == custom && withoutShadow == colors.Surface && withShadow != withoutShadow,
                $"Custom square corners and zero elevation change painting without moving the standard anchor " +
                $"(dark={dark}, corner={corner.Rgba:X8}, with shadow={withShadow.Rgba:X8}, without shadow={withoutShadow.Rgba:X8})");

            var defaultModal = Capture(modal);
            var dialog = Bounds("Modal surface", UiAccessibilityRole.Dialog);
            var mx = (int)dialog.X;
            var my = (int)dialog.Y;
            check(Pixel(defaultModal, mx + 155, my + 8) == expected && Pixel(defaultModal, mx + 2, my + 2) != expected &&
                Pixel(defaultModal, mx + 155, my - 1) == Pixel(defaultModal, 14, my - 1),
                $"Modal default uses SurfaceContainerLow and its top token with no platform shadow (dark={dark})");
            var noScrim = Capture(omittedScrim);
            check(Pixel(noScrim, 10, 5) == colors.Surface && Pixel(defaultModal, 10, 5) != colors.Surface &&
                Bounds("Modal surface", UiAccessibilityRole.Dialog) == dialog,
                $"Omitting the modal scrim leaves the page color and sheet bounds intact (dark={dark})");

            var styled = Capture(paintedModal);
            var text = Bounds("MMMM COLOR", UiAccessibilityRole.Label);
            byte Dim(int shift) => (byte)(((byte)(colors.Surface.Rgba >> shift) * 127
                + (byte)(scrim.Rgba >> shift) * 128 + 127) / 255);
            var backdropColor = new UiColor(Dim(0), Dim(8), Dim(16));
            check(Bounds("Modal surface", UiAccessibilityRole.Dialog) == dialog &&
                Pixel(styled, mx + 155, my + 8) == custom && Pixel(styled, mx + 5, my + 5) == custom &&
                Near(Pixel(styled, 14, my - 1), backdropColor, 1),
                $"Custom container, top radius and scrim paint the modal without changing its size (dark={dark})");
            var foundInk = false;
            for (var y = (int)text.Y; y < text.Y + text.Height && y < height; y++)
                for (var x = (int)text.X; x < text.X + text.Width && x < width; x++)
                    foundInk |= Near(Pixel(styled, x, y), ink, 14);
            check(foundInk, $"Plain text inside the modal inherits the supplied content color (dark={dark})");
            fixture.WriteCapturePng(Path.Combine(output, dark ? "sheet-custom-dark.png" : "sheet-custom-light.png"), styled);
        }

        fixture.Context.SetDesign(Material3Theme.Light);
        var cornerStyle = new Material3SheetSurfaceOptions(ContainerColor: custom, ShadowElevation: 8)
        {
            Corners = new(TopStart: new(40), TopEnd: new(40))
        };
        using var roundShadow = Modal(cornerStyle);
        using var cutModalWithShadow = Modal(cornerStyle with { CutCorners = true });
        using var cutFlat = Modal(cornerStyle with { CutCorners = true, ShadowElevation = 0 });
        var roundPixels = Capture(roundShadow);
        var cutPixels = Capture(cutModalWithShadow);
        var cutBounds = Bounds("Modal surface", UiAccessibilityRole.Dialog);
        var cutX = (int)cutBounds.X;
        var cutY = (int)cutBounds.Y;
        var flatPixels = Capture(cutFlat);
        check(Pixel(roundPixels, cutX + 13, cutY + 16) == custom &&
            Pixel(cutPixels, cutX + 13, cutY + 16) != custom && Pixel(cutPixels, cutX + 150, cutY + 10) == custom,
            "The cut-corner modal clips its visible outline at the requested diagonal");
        check(Pixel(cutPixels, cutX + 13, cutY + 16) != Pixel(flatPixels, cutX + 13, cutY + 16) &&
            Pixel(cutPixels, cutX + 150, cutY + 10) == Pixel(flatPixels, cutX + 150, cutY + 10),
            "The cached shadow follows the cut contour rather than the rounded contour at the same size");
        fixture.WriteCapturePng(Path.Combine(output, "sheet-cut-corners.png"), cutPixels);

        using var tonal = Standard(new(ContainerColor: Material3Theme.LightColors.Surface, TonalElevation: 4, ShadowElevation: 0));
        using var untinted = Standard(new(ContainerColor: custom, TonalElevation: 4, ShadowElevation: 0));
        var fill = Capture(tonal);
        var center = Bounds("Bottom sheet", UiAccessibilityRole.Group);
        var cx = (int)(center.X + center.Width / 2);
        var cy = (int)(center.Y + center.Height / 2);
        check(Pixel(fill, cx, cy) == new UiColor(240, 232, 247) && Pixel(Capture(untinted), cx, cy) == custom,
            "Tonal elevation applies the official logarithmic tint to Surface only");

        var childFill = new UiColor(41, 154, 82);
        using var fullContent = Material.BottomSheetScaffold(Material.Text("Page"), new SolidChild(childFill), state.Binding,
            options: new(Height: 200, PeekHeight: 48, ExpandedHeight: 120, MaxWidth: 300, ShowDragHandle: false,
                ReducedMotion: true, Surface: new(ShadowElevation: 0)));
        var roundedContent = Capture(fullContent);
        var clipBounds = Bounds("Bottom sheet", UiAccessibilityRole.Group);
        var left = (int)clipBounds.X;
        var top = (int)clipBounds.Y;
        check(Pixel(roundedContent, left + 2, top + 2) == Material3Theme.LightColors.Surface &&
            Pixel(roundedContent, left + 50, top + 2) == childFill,
            "The GPU rounded clip also clips descendants that paint across the sheet's top edge");

        using var wide = Material.BottomSheetScaffold(Material.Text("Wide scaffold"), Material.Text("Wide sheet"),
            state.Binding, topBar: Dux.SizedBox(height: 32),
            options: new Material3BottomSheetOptions(Height: 200, ExpandedHeight: 100,
                ShowDragHandle: false, ReducedMotion: true, Surface: new(ContainerColor: custom, ShadowElevation: 0)
                {
                    Corners = new(TopStart: new(44))
                }) { ContainerColor = ink, UseFullWidth = true });
        var widePixels = Capture(wide);
        var wideBounds = Bounds("Bottom sheet", UiAccessibilityRole.Group);
        var wx = (int)wideBounds.X;
        var wy = (int)wideBounds.Y;
        check(wideBounds.Width > 640 && Pixel(widePixels, wx + 2, 10) == ink &&
            Pixel(widePixels, wx + 2, wy + 2) == ink && Pixel(widePixels, wx + (int)wideBounds.Width - 3, wy + 2) == custom,
            "Scaffold color fills the top-bar slot and a full-width sheet clips its logical start corner");

        var normal = new UiRect(0, 0, 500, 200);
        var tall = new UiRect(0, 0, 714, 2230);
        var fitted = UiShadowRasterSource.FitResolution(tall, 2);
        check(UiShadowRasterSource.FitResolution(normal, 2) == 2 && fitted < 2
            && (double)MathF.Ceiling(tall.Width * fitted) * MathF.Ceiling(tall.Height * fitted) <= 4 * 1024 * 1024,
            "Large high-DPI shadow rasters fit the renderer budget without reducing ordinary shadow resolution");

        var motion = new UiState<Material3SheetValue>(Material3SheetValue.Hidden);
        using var animated = Material.ModalBottomSheet("Animated scrim", motion.Binding,
            Dux.SizedBox(Material.Text("Motion content"), height: 120),
            new(MaxWidth: 300, Surface: new(ContainerColor: custom), ScrimColor: scrim));
        var uncovered = Pixel(Capture(animated), 10, 5);
        motion.Value = Material3SheetValue.Expanded;
        check(Pixel(Capture(animated), 10, 5) == uncovered, "The modal scrim starts at zero opacity");
        var opening = Capture(animated);
        for (var frame = 0; frame < 2; frame++)
            opening = Capture(animated);
        var progress = 1 - 3 * Math.Exp(-2); // DefaultEffects at three 60 Hz steps.
        UiColor Composite(double opacity)
        {
            var alpha = Math.Round(128 * opacity) / 255;
            byte Mix(int shift) => (byte)Math.Round((byte)(uncovered.Rgba >> shift) * (1 - alpha) + (byte)(scrim.Rgba >> shift) * alpha);
            return new(Mix(0), Mix(8), Mix(16));
        }
        check(Near(Pixel(opening, 10, 5), Composite(progress), 2), "The visible modal scrim follows DefaultEffects on entry");
        for (var frame = 0; frame < 60; frame++)
            Capture(animated);
        motion.Value = Material3SheetValue.Hidden;
        var exitStart = Capture(animated);
        var closing = exitStart;
        for (var frame = 0; frame < 3; frame++)
            closing = Capture(animated);
        check(Near(Pixel(exitStart, 10, 5), Composite(1), 2) &&
            Near(Pixel(closing, 10, 5), Composite(1 - progress), 2),
            "The modal scrim fades with DefaultEffects throughout its exit");
        check(Pixel(exitStart, width / 2, height - 55) == custom && Pixel(closing, width / 2, height - 55) != custom,
            "The modal surface slides offscreen as its separate exit spring progresses");

        for (var kind = 0; kind < 3; kind++)
        {
            const string label = "Overshooting sheet";
            var position = new UiState<Material3SheetValue>(Material3SheetValue.Hidden);
            var marker = new SolidChild(ink);
            var content = Dux.SizedBox(marker, width: 240, height: 112);
            var surface = new Material3SheetSurfaceOptions(ContainerColor: custom, ShadowElevation: 3)
            {
                Corners = kind == 2 ? null : new(TopStart: new(40)),
                Polygon = kind == 2 ? Material3SurfacePolygon.FromVertices(
                    [new(.12f, 0), new(1, 0), new(1, 1), new(0, 1), new(0, .30f)]) : null
            };
            var insets = new Material3SheetContentInsets(Top: 0, Bottom: 14);
            var area = kind == 2 ? UiAccessibilityRole.Dialog : UiAccessibilityRole.Group;
            UiWidget pane = kind switch
            {
                0 => Dux.SizedBox(Material.BottomSheet(content, position.Binding,
                    new(MaxWidth: 280, ShowDragHandle: false, AccessibilityLabel: label, Surface: surface, ContentInsets: insets)),
                    width: 400, height: 208),
                1 => Dux.SizedBox(Material.BottomSheetScaffold(Material.Text("Page"), content, position.Binding,
                    options: new(Height: 208, PeekHeight: 36, ExpandedHeight: 126, MaxWidth: 280, AllowHidden: true,
                        ShowDragHandle: false, AccessibilityLabel: label, Surface: surface, ContentInsets: insets)), width: 400),
                _ => Material.ModalBottomSheet(label, position.Binding, content,
                    new(MaxWidth: 280, SkipPartiallyExpanded: true, ShowDragHandle: false,
                        Surface: surface, ContentInsets: insets)),
            };
            var overshoot = kind == 2 ? 1.36 : 1.65;
            var customMotion = new UiTransitionOptions(.4) { Curve = new(.25, overshoot, .75, overshoot) };
            using var animatedPane = Material.MaterialExpressiveTheme(pane,
                new Material3ExpressiveOptions(Motion: new(customMotion, new(.2, UiAnimationEasing.Linear))));
            Capture(animatedPane);
            position.Value = Material3SheetValue.Expanded;
            Capture(animatedPane);
            var peakTop = float.PositiveInfinity;
            UiRect peakBounds = default, peakMarker = default;
            byte[]? peak = null;
            for (var i = 0; i < 38; i++)
            {
                var frame = Capture(animatedPane);
                var bounds = Bounds(label, area);
                if (bounds.Y < peakTop)
                {
                    peakTop = bounds.Y;
                    peakBounds = bounds;
                    peakMarker = marker.PaintBounds;
                    peak = frame;
                }
            }
            var rest = Bounds(label, area);
            var restMarker = marker.PaintBounds;
            var px = (int)(peakBounds.X + peakBounds.Width / 2);
            var bottomY = (int)MathF.Round(rest.Y + rest.Height) - 2;
            check(peak is not null && peakTop < rest.Y - 15 && Math.Abs(peakBounds.Y + peakBounds.Height - rest.Y - rest.Height) < 1 &&
                Pixel(peak, px, bottomY) == custom,
                $"Sheet {kind} stretches its surface to the bottom while the top passes the expanded anchor (peak={peakBounds}, rest={rest})");
            check(peak is not null && Math.Abs(peakMarker.Width - restMarker.Width) < .01f &&
                Math.Abs(peakMarker.Height - restMarker.Height) < .01f &&
                Math.Abs((restMarker.Y - peakMarker.Y) - (rest.Y - peakBounds.Y)) < 1 &&
                Pixel(peak, (int)(peakMarker.X + peakMarker.Width / 2), (int)(peakMarker.Y + peakMarker.Height / 2)) == ink,
                $"Sheet {kind} keeps child dimensions and moves the child with its top during overshoot ({peakMarker}; {restMarker})");
            var peakX = (int)peakBounds.X;
            var peakY = (int)MathF.Ceiling(peakBounds.Y);
            check(peak is not null && Pixel(peak, peakX + 3, peakY + 3) != ink
                && Pixel(peak, peakX + (int)peakBounds.Width - 4, peakY + 3) == ink,
                $"Sheet {kind} preserves its asymmetric outline during vertical overshoot");
            if (peak is not null)
                fixture.WriteCapturePng(Path.Combine(output, $"sheet-overshoot-{kind}.png"), peak);
        }

        var paneState = new UiState<int>(0);
        using var stack = Dux.SizedBox(Dux.Stack(new UiStackOptions(Fit: UiStackFit.Expand),
            new SolidChild(childFill),
            Material.BottomSheet(Dux.SizedBox(Material.Text("Layered content"), height: 100), paneState.Binding,
                new(MaxWidth: 260, ShowDragHandle: false, ReducedMotion: true, Surface: new(ContainerColor: custom)))),
            width: 530, height: 195);
        var before = Capture(stack);
        paneState.Value = 2;
        var after = Capture(stack);
        check(Pixel(before, 20, 40) == childFill && Pixel(after, 20, 40) == childFill &&
            Pixel(after, 270, 160) == custom && Pixel(after, 270, 205) == Material3Theme.LightColors.Surface,
            "The standalone surface paints above the original background without dimming it or drawing outside the stack");

        var toast = new Material3SnackbarHostState();
        var actions = 0;
        toast.Show("Settings saved", seconds: double.PositiveInfinity, actionLabel: "Undo settings", onAction: () => actions++);
        using var withSnackbar = Dux.SizedBox(Material.BottomSheetScaffold(Material.Text("Page"),
            Material.Text("Sheet content"), state.Binding, snackbarHost: Material.SnackbarHost(toast, reducedMotion: true),
            options: new(Height: 200, PeekHeight: 48, ExpandedHeight: 156, ShowDragHandle: false,
                ReducedMotion: true, Surface: new(ContainerColor: custom, ShadowElevation: 0))), width: 360);
        var snackbarFrame = Capture(withSnackbar);
        var action = Bounds("Undo settings", UiAccessibilityRole.Button);
        var snackbarSurface = Material3Theme.LightColors.InverseSurface ?? Material3Theme.LightColors.OnSurface;
        check(action.Y >= 140 && Pixel(snackbarFrame, (int)(action.X + action.Width / 2), (int)action.Y + 3) == snackbarSurface,
            "The expanded scaffold paints the snackbar above the sheet and keeps its action visible");
        var pointer = new UiVector2(action.X + action.Width / 2, action.Y + action.Height / 2);
        _ = Capture(withSnackbar, idle with { MousePosition = pointer, LeftMouseDown = true, LeftMousePressed = true });
        _ = Capture(withSnackbar, idle with { MousePosition = pointer, LeftMouseReleased = true });
        _ = Capture(withSnackbar);
        check(actions == 1 && !tree.CaptureSnapshot().Elements.Any(e => e.Node.Name == "Undo settings"),
            "The topmost snackbar receives the pointer action once and dismisses");

        using var customGripSheet = Dux.SizedBox(Material.BottomSheet(
            Dux.SizedBox(Material.Text("Room around the handle"), height: 72), paneState.Binding,
            new(MaxWidth: 300, ReducedMotion: true, Surface: new(ContainerColor: custom),
                ContentInsets: new(Left: 20, Top: 14, Right: 20, Bottom: 10)),
            dragHandle: Dux.SizedBox(new SolidChild(ink), width: 86, height: 54)), width: 540, height: 200);
        var customGripFrame = Capture(customGripSheet);
        var handle = Bounds("Close sheet", UiAccessibilityRole.Button);
        var handleX = (int)(handle.X + handle.Width / 2);
        var handleTop = (int)handle.Y;
        check(handle.Height == 54 && Pixel(customGripFrame, handleX, handleTop - 6) == custom &&
            Pixel(customGripFrame, handleX, handleTop + 27) == ink,
            "The visual slot replaces the default mark and leaves the requested top inset above it");
        fixture.WriteCapturePng(Path.Combine(output, "sheet-custom-grip.png"), customGripFrame);

        foreach (var dark in new[] { false, true })
        {
            var design = dark ? Material3Theme.Dark : Material3Theme.Light;
            fixture.Context.SetDesign(design);
            var colors = dark ? Material3Theme.DarkColors : Material3Theme.LightColors;
            var at4 = dark ? new UiColor(37, 34, 45) : new UiColor(240, 232, 247);
            var at10 = dark ? new UiColor(44, 40, 54) : new UiColor(235, 226, 243);
            var at12 = dark ? new UiColor(45, 41, 55) : new UiColor(234, 224, 243);
            UiColor At(byte[] pixels, BackgroundProbe probe) => Pixel(pixels, (int)probe.Center.X, (int)probe.Center.Y);
            UiWidget Surface(UiWidget content, float elevation, UiColor? fill = null, UiColor? text = null)
                => Material.Surface(content, new(ContainerColor: fill, ContentColor: text, TonalElevation: elevation), padding: 5);

            var baseProbe = new BackgroundProbe();
            var innerProbe = new BackgroundProbe();
            var untintedProbe = new BackgroundProbe();
            var restoredProbe = new BackgroundProbe();
            var siblingProbe = new BackgroundProbe();
            using var surfaces = Dux.Row(new UiFlexOptions(Spacing: 10),
                Surface(Dux.Column(new UiFlexOptions(Spacing: 4), baseProbe,
                    Material3Theme.Scope(Surface(innerProbe, 6), design)), 4),
                Surface(Dux.Column(new UiFlexOptions(Spacing: 4), untintedProbe, Surface(restoredProbe, 6)), 4, custom, ink),
                Material.Surface(siblingProbe, padding: 5));
            var layered = Capture(surfaces);
            check(At(layered, baseProbe) == at4 && At(layered, innerProbe) == at10,
                $"A nested surface adds elevation across a nested theme provider (dark={dark})");
            check(At(layered, untintedProbe) == custom && untintedProbe.Foreground == ink && At(layered, restoredProbe) == at10
                && At(layered, siblingProbe) == colors.Surface && siblingProbe.Foreground == colors.OnSurface,
                $"Custom background is unchanged, its content color is scoped, and height still passes to its child (dark={dark})");

            var disabled = new BackgroundProbe();
            var enabled = new BackgroundProbe();
            using var scopes = Surface(Material.TonalElevationScope(Dux.Column(new UiFlexOptions(Spacing: 4),
                Surface(disabled, 6), Material.TonalElevationScope(Surface(enabled, 6), true)), false), 4);
            var withoutTint = Capture(scopes);
            check(At(withoutTint, disabled) == colors.Surface && At(withoutTint, enabled) == at10,
                $"Nested scopes can disable and re-enable tint without erasing inherited elevation (dark={dark})");

            var options = new Material3SheetSurfaceOptions(ContainerColor: colors.Surface, TonalElevation: 6, ShadowElevation: 0);
            var insets = new Material3SheetContentInsets(Top: 16);
            for (var kind = 0; kind < 3; kind++)
            {
                var sheetProbe = new BackgroundProbe();
                var sheetContent = Surface(sheetProbe, 2);
                UiWidget sheet = kind switch
                {
                    0 => Dux.SizedBox(Material.BottomSheet(sheetContent, state.Binding,
                        new(MaxWidth: 300, ShowDragHandle: false, ReducedMotion: true, Surface: options, ContentInsets: insets)),
                        width: 420, height: 180),
                    1 => Dux.SizedBox(Material.BottomSheetScaffold(Material.Text("Page"), sheetContent, state.Binding,
                        options: new(Height: 180, PeekHeight: 24, ExpandedHeight: 82, MaxWidth: 300,
                            ShowDragHandle: false, ReducedMotion: true, Surface: options, ContentInsets: insets)), width: 420),
                    _ => Material.ModalBottomSheet("Modal surface", state.Binding, sheetContent,
                        new(MaxWidth: 300, ShowDragHandle: false, ReducedMotion: true, Surface: options, ContentInsets: insets)),
                };
                using var layeredSheet = Surface(sheet, 4);
                var pixels = Capture(layeredSheet);
                var bounds = kind == 2 ? Bounds("Modal surface", UiAccessibilityRole.Dialog) : Bounds("Bottom sheet", UiAccessibilityRole.Group);
                var sheetColor = Pixel(pixels, (int)(bounds.X + bounds.Width * .75f), (int)bounds.Y + 6);
                check(sheetColor == at10 && At(pixels, sheetProbe) == at12,
                    $"Sheet {kind} inherits and passes on tonal elevation (dark={dark}, fill={sheetColor.Rgba:X8}, " +
                    $"child={At(pixels, sheetProbe).Rgba:X8})");
            }

            fixture.WriteCapturePng(Path.Combine(output, dark ? "nested-surfaces-dark.png" : "nested-surfaces-light.png"), layered);

            var frameColor = new UiColor(211, 79, 96);
            var rounded = new Material3SurfaceOptions(CornerRadius: 24, Border: new(Width: 3, Color: frameColor));
            using var roundSurface = Material.Surface(new SolidChild(childFill), rounded);
            using var shadowedSurface = Material.Surface(new SolidChild(childFill), rounded with { ShadowElevation = 4 });
            var outline = Capture(roundSurface);
            var shadow = Capture(shadowedSurface);
            // The root content origin is (8, 8), and SolidChild measures 300 by 120.
            check(Pixel(outline, 10, 10) == colors.Surface && Pixel(outline, 10, 125) == colors.Surface
                && Pixel(outline, 158, 9) == frameColor && Pixel(outline, 158, 126) == frameColor
                && Pixel(outline, 158, 68) == childFill,
                $"A fully rounded surface clips a full-size child at both ends and paints its border above the content (dark={dark})");
            check(Pixel(outline, 158, 129) == colors.Surface && Pixel(shadow, 158, 129) != colors.Surface
                && Pixel(shadow, 158, 126) == frameColor && Pixel(shadow, 158, 68) == childFill,
                $"Shadow extends outside the rounded surface and leaves its content and outline in place (dark={dark})");
            fixture.WriteCapturePng(Path.Combine(output, dark ? "surface-outline-dark.png" : "surface-outline-light.png"), shadow);

            using var tappable = Material.Surface("폴더의 용량과 자세한 사용 내역 열기", new SolidChild(childFill), () => { }, rounded, padding: 0);
            var rest = Capture(tappable);
            UiInputState Pointer(bool down = false, bool press = false, bool release = false)
                => new(new(82, 64), down, false, press, release, false, false, 0, 0, [], [], default, default);
            _ = Capture(tappable, Pointer());
            var hover = Capture(tappable, Pointer());
            var pressFrame = Capture(tappable, Pointer(down: true, press: true));
            for (var frame = 0; frame < 6; frame++)
                pressFrame = Capture(tappable, Pointer(down: true));
            check(Pixel(hover, 82, 64) != Pixel(rest, 82, 64) && Pixel(pressFrame, 82, 64) != Pixel(hover, 82, 64)
                && Pixel(rest, 10, 10) == Pixel(hover, 10, 10) && Pixel(hover, 10, 10) == Pixel(pressFrame, 10, 10)
                && Pixel(rest, 10, 125) == Pixel(pressFrame, 10, 125),
                $"Hover and press ripple remain inside both rounded edges of a Material surface (dark={dark})");
            var releaseFrame = Capture(tappable, Pointer(release: true));
            for (var frame = 0; frame < 24; frame++)
                releaseFrame = Capture(tappable, Pointer());
            check(Pixel(releaseFrame, 82, 64) == Pixel(hover, 82, 64),
                $"The press ripple releases back to the hover layer (dark={dark})");
            fixture.WriteCapturePng(Path.Combine(output, dark ? "surface-ripple-dark.png" : "surface-ripple-light.png"), pressFrame);

            var source = new UiInteractionSource();
            var sharedClicks = 0;
            using var shared = Material.Surface("External interactions", new SolidChild(childFill),
                () => sharedClicks++, rounded, padding: 0, interactionSource: source);
            var sharedRest = Capture(shared);
            byte[] sharedHover;
            using (source.Begin(UiInteraction.Hover))
            {
                _ = Capture(shared);
                sharedHover = Capture(shared);
            }
            byte[] sharedPress;
            using (source.Begin(UiInteraction.Press))
            {
                sharedPress = Capture(shared);
                for (var frame = 0; frame < 6; frame++)
                    sharedPress = Capture(shared);
            }
            var sharedRelease = Capture(shared);
            for (var frame = 0; frame < 24; frame++)
                sharedRelease = Capture(shared);
            check(Pixel(sharedHover, 158, 68) != Pixel(sharedRest, 158, 68) &&
                Pixel(sharedPress, 158, 68) != Pixel(sharedHover, 158, 68) &&
                Pixel(sharedPress, 10, 10) == Pixel(sharedRest, 10, 10) &&
                Pixel(sharedRelease, 158, 68) == Pixel(sharedRest, 158, 68) && sharedClicks == 0,
                $"A shared source displays external hover and press without moving the pointer or invoking the surface (dark={dark})");

            var polygon = Material3SurfacePolygon.FromVertices(
                [new(0, 0), new(.35f, 0), new(.5f, .45f), new(.65f, 0), new(1, 0), new(1, 1), new(0, 1)]);
            var shaped = new Material3SurfaceOptions(Polygon: polygon, Border: new(Width: 3, Color: frameColor));
            using var notched = Material.Surface("Notched surface", new SolidChild(childFill), () => { }, shaped, padding: 0);
            using var notchedShadow = Material.Surface(new SolidChild(childFill), shaped with { ShadowElevation = 4 });
            var polygonRest = Capture(notched);
            _ = Capture(notched, Pointer());
            var polygonHover = Capture(notched, Pointer());
            var polygonShadow = Capture(notchedShadow);
            check(Pixel(polygonRest, 158, 32) == colors.Surface && Pixel(polygonRest, 158, 68) == childFill &&
                Pixel(polygonRest, 158, 63) == frameColor && Pixel(polygonHover, 158, 32) == colors.Surface &&
                Pixel(polygonHover, 82, 64) != Pixel(polygonRest, 82, 64),
                $"A concave Surface clips children and hover to the same inside stroke (dark={dark})");
            check(Pixel(polygonRest, 158, 55) == colors.Surface && Pixel(polygonShadow, 158, 55) != colors.Surface &&
                Pixel(polygonShadow, 158, 32) == colors.Surface && Pixel(polygonShadow, 158, 68) == childFill,
                $"The surface casts a soft shadow into its concave notch and preserves the outer fill (dark={dark})");
            using var transformedChild = Material.Surface(
                new SolidChild(childFill) { Transform = new(RotationDegrees: 180) }, shaped);
            var transformedPolygon = Capture(transformedChild);
            check(Pixel(transformedPolygon, 158, 32) == colors.Surface &&
                Pixel(transformedPolygon, 158, 68) == childFill && Pixel(transformedPolygon, 158, 63) == frameColor,
                $"The polygon clips a transformed child without rotating the clip with the child (dark={dark})");
            fixture.WriteCapturePng(Path.Combine(output, dark ? "surface-polygon-dark.png" : "surface-polygon-light.png"), polygonShadow);

            var compound = Material3SurfacePolygon.FromPath(
            [
                new(default, [new(new(1, 0)), new(new(1, 1)), new(new(0, 1))]),
                new(new(.4f, .3f), [new(new(.6f, .3f)), new(new(.6f, .7f)), new(new(.4f, .7f))])
            ]);
            using var cut = Material.Surface(new SolidChild(childFill), shaped with { Polygon = compound });
            using var cutShadow = Material.Surface(new SolidChild(childFill), shaped with { Polygon = compound, ShadowElevation = 4 });
            var unshadowedHole = Capture(cut);
            var shadowedHole = Capture(cutShadow);
            var shadowInsideHole = Enumerable.Range(127, 62).Any(x =>
                Pixel(unshadowedHole, x, 68) == colors.Surface && Pixel(shadowedHole, x, 68) != colors.Surface);
            check(Pixel(unshadowedHole, 132, 68) == colors.Surface && shadowInsideHole &&
                Pixel(shadowedHole, 158, 68) == colors.Surface && Pixel(shadowedHole, 100, 68) == childFill &&
                Pixel(shadowedHole, 126, 68) == frameColor,
                $"The shared Surface outline preserves the hole, inner stroke, and soft shadow (dark={dark})");

            var corners = new Material3SurfaceCorners(TopStart: new(Percent: 80), BottomEnd: new(Radius: 36));
            var independent = new Material3SurfaceOptions(Corners: corners, Border: new(Width: 3, Color: frameColor));
            using var asymmetry = Material.Surface(new SolidChild(childFill), independent);
            using var asymmetricShadow = Material.Surface(new SolidChild(childFill), independent with { ShadowElevation = 4 });
            using var mirrored = new UiThemeProvider(Material.Surface(new SolidChild(childFill)
                { Transform = new(RotationDegrees: 180) }, independent), paintBackground: false)
                { Direction = UiFlowDirection.RightToLeft };
            var asymmetricFrame = Capture(asymmetry);
            var shadowFrame = Capture(asymmetricShadow);
            var mirroredFrame = Capture(mirrored);
            check(Pixel(asymmetricFrame, 10, 73) == colors.Surface && Pixel(asymmetricFrame, 158, 9) == frameColor &&
                Pixel(asymmetricFrame, 300, 22) == childFill && Pixel(asymmetricFrame, 300, 122) == colors.Surface &&
                Pixel(asymmetricFrame, 22, 116) == childFill,
                $"An 80-percent corner stays curved past the midpoint and preserves the other corners and outline (dark={dark})");
            check(Pixel(mirroredFrame, 300, 22) == colors.Surface && Pixel(mirroredFrame, 300, 116) == childFill &&
                Pixel(mirroredFrame, 22, 22) == childFill && Pixel(mirroredFrame, 12, 122) == colors.Surface,
                $"RTL mirrors the exact corner outlines on a transformed child (dark={dark})");
            check(Pixel(asymmetricFrame, 34, 35) == colors.Surface && Pixel(shadowFrame, 34, 35) != colors.Surface &&
                Pixel(shadowFrame, 300, 22) == childFill && Pixel(shadowFrame, 158, 9) == frameColor,
                $"The asymmetric shadow follows the curved edge and leaves the interior and border intact (dark={dark})");
            fixture.WriteCapturePng(Path.Combine(output, dark ? "surface-corners-dark.png" : "surface-corners-light.png"), shadowFrame);
        }
    }

    private static void CheckModalFling(Action<bool, string> check)
    {
        const int width = 520, height = 320;
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.ExpressiveLight);
        var tracked = new Material3SheetState();
        var dismissals = 0;
        using var modal = Material.ModalBottomSheet("Fling test", tracked,
            Dux.SizedBox(Material.Text("Tall modal body"), height: 280),
            new(ShowDragHandle: false), onDismiss: () => dismissals++);
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        var clock = 0d;

        void Frame(float elapsed, UiInputState? input = null)
        {
            clock += elapsed;
            fixture.Capture(ui => modal.Render(ui), (input ?? idle) with { EventTimeSeconds = clock }, deltaTime: elapsed);
        }

        float Release(float movementTime)
        {
            tracked.TryShow();
            Frame(.02f);
            Frame(.9f);
            var start = new UiVector2(width / 2, height / 2 + 40);
            var end = start with { Y = start.Y + 104 };
            Frame(.02f, idle with { MousePosition = start, LeftMouseDown = true, LeftMousePressed = true });
            Frame(movementTime, idle with { MousePosition = end, LeftMouseDown = true });
            Frame(.01f, idle with { MousePosition = end, LeftMouseDown = true });
            var dragged = tracked.RequireOffset();
            var previousDismissals = dismissals;
            Frame(.01f, idle with { MousePosition = end, LeftMouseReleased = true });
            check(Math.Abs(tracked.RequireOffset() - dragged) < .01f && Math.Abs(dragged - 264) < .01f &&
                tracked.TargetValue == Material3SheetValue.Hidden && tracked.IsAnimationRunning && dismissals == previousDismissals,
                $"A modal fling starts its exit at the exact release position ({dragged:F2}; {tracked.RequireOffset():F2})");
            Frame(.03f);
            var visible = tracked.RequireOffset();
            Frame(.9f);
            check(tracked.CurrentValue == Material3SheetValue.Hidden && dismissals == previousDismissals + 1,
                "An accepted modal fling reports dismissal once after coming to rest");
            return visible;
        }

        var slow = Release(.2f);
        var fast = Release(.04f);
        check(slow > 264 && fast > slow + 5 && fast < height,
            $"A faster release retains its damped speed in the modal spring ({slow:F2}; {fast:F2})");
    }

    private static void CheckModalOutline(Action<bool, string> check)
    {
        const int width = 640;
        const int height = 480;
        var color = new UiColor(45, 135, 205);
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Light);
        var cut = new Material3SheetSurfaceOptions(ContainerColor: color)
            { Corners = new(TopStart: new(48), TopEnd: new(12)), CutCorners = true };
        var hole = Material3SurfacePolygon.FromPath(
        [
            new(default, [new(new(1, 0)), new(new(1, 1)), new(new(0, 1))]),
            new(new(.65f, .3f), [new(new(.86f, .3f)), new(new(.86f, .36f)), new(new(.65f, .36f))])
        ]);
        var idle = new UiInputState(new(-1, -1), false, false, false, false, false, false, 0, 0, [], [], default, default);
        foreach (var (style, full, rtl, name) in new[]
        {
            (new Material3SheetSurfaceOptions(TopCornerRadius: 28, ContainerColor: color), false, false, "rounded"),
            (cut, false, true, "mirrored cut"),
            (cut, true, false, "full-window cut"),
            (new Material3SheetSurfaceOptions(ContainerColor: color) { Polygon = hole }, true, false, "polygon with a hole")
        })
        {
            var state = new UiState<Material3SheetValue>(Material3SheetValue.Expanded);
            var sheet = Material.ModalBottomSheet("Outlined modal", state.Binding,
                Dux.SizedBox(Material.Text("Content"), height: full ? 680 : 120),
                new(MaxWidth: 380, ReducedMotion: true, ShowDragHandle: false, Surface: style)
                    { UseFullWidth = full });
            using var preview = new UiThemeProvider(sheet, paintBackground: false)
                { Direction = rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.LeftToRight };
            using var latePageControl = Material.Text("Later page content");
            byte[] Capture(UiInputState input) => fixture.Capture(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 0);
                preview.Render(ui);
                latePageControl.Render(ui);
            }, input, prefersReducedMotion: true);
            var pixels = Capture(idle);
            var snapshot = tree.CaptureSnapshot();
            var nodes = snapshot.Elements;
            var dialog = nodes.Single(e => e.Node.Name == "Outlined modal").Node;
            var backdropElement = nodes.Single(e => e.Node.Name == "Close sheet");
            var backdrop = backdropElement.Node;
            check(snapshot.Last == backdrop.Id && backdropElement.Previous == dialog.Id,
                $"The {name} backdrop and modal take precedence over later page content in native point queries");
            var box = dialog.Bounds;
            var outside = style.Polygon is not null ? new UiVector2(box.X + box.Width * .75f, box.Y + box.Height * .33f)
                : new(rtl ? box.X + box.Width - 4 : box.X + 4, box.Y + 4);
            var inside = new UiVector2(box.X + box.Width * .5f, box.Y + 64);
            check(dialog.GetPointGeometry() is { } surface && backdrop.GetPointGeometry() is { } scrim &&
                surface.ContainsPoint(inside.X, inside.Y) && !surface.ContainsPoint(outside.X, outside.Y) &&
                scrim.ContainsPoint(outside.X, outside.Y) && !scrim.ContainsPoint(inside.X, inside.Y) &&
                backdrop.ClickablePoint is { } point && scrim.ContainsPoint(point.X, point.Y),
                $"The {name} modal publishes complementary surface and scrim geometry with a usable click point");
            uint Pixel(UiVector2 point) => BinaryPrimitives.ReadUInt32LittleEndian(
                pixels.AsSpan(((int)point.Y * width + (int)point.X) * 4, 4));
            check(Pixel(inside) == color.Rgba && Pixel(outside) != color.Rgba,
                $"The {name} modal's drawn outline matches its hit positions");
            Click(inside);
            check(state.Value == Material3SheetValue.Expanded, $"The {name} modal remains open when pressing its surface");
            Click(outside);
            check(state.Value == Material3SheetValue.Hidden, $"The {name} modal dismisses through the visible backdrop");

            void Click(UiVector2 point)
            {
                Capture(idle with { MousePosition = point, LeftMouseDown = true, LeftMousePressed = true });
                Capture(idle with { MousePosition = point, LeftMouseReleased = true });
                Capture(idle);
            }
        }
    }

    private static void CheckPredictiveBack(string output, Action<bool, string> check)
    {
        const int width = 520, height = 300;
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Dark);
        var state = new UiState<Material3SheetValue>(Material3SheetValue.Expanded);
        var dismissals = 0;
        var reopenOnDismiss = false;
        var color = new UiColor(100, 66, 145);
        const string title = "Predictive sheet";
        var options = new Material3ModalBottomSheetOptions(MaxWidth: 360, ShowDragHandle: false,
            DismissOnOutside: false, Surface: new(ContainerColor: color)) { AllowMouseBackGesture = true };
        static UiWidget SheetContent() => Dux.Column(new UiFlexOptions(),
            Material.Button("Sheet action", () => { }), Dux.SizedBox(height: 172));
        using var modal = Material.ModalBottomSheet(title, state.Binding, SheetContent(), options, () =>
            {
                dismissals++;
                if (reopenOnDismiss)
                    state.Value = Material3SheetValue.PartiallyExpanded;
            });
        using var disabled = Material.ModalBottomSheet(title, state.Binding, SheetContent(), options with { DismissOnBack = false });
        UiWidget active = modal;
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);

        byte[] Frame(UiInputState? input = null, float elapsed = 1f / 60, bool reducedMotion = false) => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 8);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, height), ui.GetStyle().WindowBg, ui.WhiteTextureId);
            active.Render(ui);
        }, input ?? idle, deltaTime: elapsed, prefersReducedMotion: reducedMotion);
        UiRect Bounds(string name, UiAccessibilityRole role) => tree.CaptureSnapshot().Elements.Single(
            element => element.Node.Name == name && element.Node.Role == role).Node.Bounds;
        UiRect Sheet() => Bounds(title, UiAccessibilityRole.Dialog);
        UiInputState Pointer(float x, bool down, bool press = false, bool release = false, bool touch = false) => idle with
        {
            MousePosition = new(x, height - 30), LeftMouseDown = down, LeftMousePressed = press,
            LeftMouseReleased = release, IsTouchContact = touch
        };
        static bool CloseTo(float x, float y) => MathF.Abs(x - y) < .01f;
        byte[] Settle() { Frame(elapsed: .4f); return Frame(elapsed: .4f); }
        byte[] CommitBack(bool reducedMotion = false)
        {
            Frame(Pointer(4, true, press: true), reducedMotion: reducedMotion);
            Frame(Pointer(150, true), reducedMotion: reducedMotion);
            return Frame(Pointer(150, false, release: true), reducedMotion: reducedMotion);
        }

        Frame();
        Settle();
        var rest = Sheet();
        var action = Bounds("Sheet action", UiAccessibilityRole.Button);
        Frame(Pointer(4, true, press: true));
        var pixels = Frame(Pointer(64, true));
        var preview = Sheet();
        var previewAction = Bounds("Sheet action", UiAccessibilityRole.Button);
        var scale = preview.Width / rest.Width;
        var eased = (float)new UiCubicBezier(.1, .1, 0, 1).Evaluate((64f - 4 - 8) / (width / 4f));
        // AndroidX pivots at the sheet height plus its viewport offset. The viewport clips the lower edge.
        var expectedTop = rest.Y + (rest.Y + rest.Height) * eased * 24 / rest.Height;
        check(preview.Width < rest.Width && preview.Y > rest.Y && CloseTo(preview.X + preview.Width / 2, width / 2f) &&
            CloseTo(rest.Width - preview.Width, eased * 48) && CloseTo(preview.Y, expectedTop),
            $"A modal sheet uses the AndroidX 48×24 shrink distances at the same eased progress ({rest}; {preview})");
        check(CloseTo(previewAction.Width / action.Width, scale) && CloseTo(previewAction.Height / action.Height, scale),
            "A modal sheet's counter-scale preserves the aspect ratio of its live content");
        UiColor Pixel(int x, int y) => new(BinaryPrimitives.ReadUInt32LittleEndian(pixels.AsSpan((y * width + x) * 4, 4)));
        check(Pixel(width / 2, height - 4) == color && Pixel((int)rest.X + 2, height - 4) != color,
            "Vulkan shows the narrower sheet while its fill still reaches the bottom of the viewport");
        fixture.WriteCapturePng(Path.Combine(output, "sheet-predictive-back.png"), pixels);
        Frame(Pointer(64, false, release: true));
        Frame(elapsed: .05f);
        var returning = Sheet();
        var springProgress = new UiSpringCurve(1, 1500).Sample(eased, 0, .05).Position;
        var returnWidth = rest.Width - 48 * (float)springProgress;
        check(CloseTo(returning.Width, returnWidth),
            $"Cancelled modal Back springs from the eased preview at 50ms ({returning.Width:F2}; expected {returnWidth:F2})");
        Settle();
        check(state.Value == Material3SheetValue.Expanded && Sheet() == rest && dismissals == 0,
            "Cancelling a short gesture restores the expanded sheet without changing its binding");

        Frame(Pointer(width - 4, true, press: true, touch: true));
        Frame(Pointer(width - 64, true, touch: true));
        check(Sheet() == preview, "A modal sheet has symmetric geometry for left-edge and right-edge gestures");
        Frame(Pointer(width - 150, true, touch: true));
        Frame(Pointer(width - 150, false, release: true, touch: true));
        Settle();
        var partial = Sheet();
        check(state.Value == Material3SheetValue.PartiallyExpanded && partial.Height == height / 2 && dismissals == 0,
            "Completing Back from Expanded settles at the partial anchor without firing dismissal");

        pixels = CommitBack();
        var exitPainted = Enumerable.Range(height / 2, height / 2).Any(y => Near(Pixel(width / 2, y), color, 2));
        if (!exitPainted)
            fixture.WriteCapturePng(Path.Combine(output, "sheet-predictive-exit.png"), pixels);
        Frame(elapsed: .08f);
        check(state.Value == Material3SheetValue.Hidden && dismissals == 0 && exitPainted,
            $"The modal sheet remains painted on release and delays onDismiss during exit ({state.Value}, {dismissals}, paint: {exitPainted})");
        pixels = Settle();
        check(state.Value == Material3SheetValue.Hidden && dismissals == 1 && Pixel(width / 2, height - 4) != color &&
            !tree.CaptureSnapshot().Elements.Any(element => element.Node.Role == UiAccessibilityRole.Dialog),
            "Completing Back again dismisses once and retires the preview and exit paint");

        state.Value = Material3SheetValue.PartiallyExpanded;
        Settle();
        CommitBack();
        state.Value = Material3SheetValue.PartiallyExpanded;
        Frame(elapsed: .08f);
        Settle();
        check(Sheet() == partial && dismissals == 1,
            "Reopening the modal sheet during exit cancels its pending onDismiss");

        CommitBack();
        Frame(reducedMotion: true);
        check(state.Value == Material3SheetValue.Hidden && dismissals == 2,
            "Turning on reduced motion during exit finishes the modal dismissal once");
        Settle();
        check(dismissals == 2, "A snapped modal exit cannot invoke onDismiss again on later frames");

        state.Value = Material3SheetValue.PartiallyExpanded;
        Frame(reducedMotion: true);
        CommitBack(reducedMotion: true);
        check(state.Value == Material3SheetValue.Hidden && dismissals == 3,
            "An already reduced-motion modal sheet invokes onDismiss without waiting for an exit animation");

        state.Value = Material3SheetValue.PartiallyExpanded;
        Settle();
        state.Value = Material3SheetValue.Hidden;
        Settle();
        check(dismissals == 3, "Changing the modal binding to Hidden does not generate a user dismissal");

        state.Value = Material3SheetValue.PartiallyExpanded;
        Settle();
        CommitBack();
        active = disabled;
        Settle();
        check(dismissals == 3, "Removing the modal sheet during exit releases its pending callback");

        state.Value = Material3SheetValue.Expanded;
        Frame();
        Settle();
        Frame(Pointer(4, true, press: true));
        Frame(Pointer(150, true));
        Frame(Pointer(150, false, release: true));
        Frame(idle with { KeyEvents = [new(UiKey.BrowserBack, true, default)] });
        check(state.Value == Material3SheetValue.Expanded && Sheet() == rest,
            "DismissOnBack disables both the gesture and the back key while preserving the open sheet");

        active = modal;
        state.Value = Material3SheetValue.PartiallyExpanded;
        Settle();
        reopenOnDismiss = true;
        CommitBack();
        Settle();
        Settle();
        check(state.Value == Material3SheetValue.PartiallyExpanded && dismissals == 4 && Sheet() == partial,
            "The completed dismissal callback can reopen the modal after its exit paint is released");
    }

    private static void CheckStandalonePredictiveBack(string output, Action<bool, string> check)
    {
        const int width = 500, height = 360;
        const string title = "Predictive in-page sheet", action = "Sheet action";
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Dark);
        var state = new UiState<Material3SheetValue>(Material3SheetValue.Expanded);
        var modalState = new UiState<Material3SheetValue>(Material3SheetValue.Hidden);
        var dismissals = 0;
        var backgroundClicks = 0;
        var color = new UiColor(100, 66, 145);
        var options = new Material3StandaloneBottomSheetOptions(MaxWidth: 360, ShowDragHandle: false,
            AccessibilityLabel: title, Surface: new(ContainerColor: color));
        UiWidget Create(Material3StandaloneBottomSheetOptions settings) => Dux.SizedBox(
            Dux.Stack(new UiStackOptions(Fit: UiStackFit.Expand),
                Dux.Positioned(Material.Button("Background", () => backgroundClicks++), new(Left: 0, Top: 0, Width: 140)),
                Material.BottomSheet(Dux.Column(new UiFlexOptions(), Material.Button(action, () => { }),
                    Dux.SizedBox(Material.Text("Long content"), height: 220)), state.Binding, settings, () => dismissals++)),
            width: width, height: height);
        using var touchOnly = Create(options);
        using var withMouse = Create(options with { AllowMouseBackGesture = true });
        using var disabled = Create(options with { DismissOnBack = false, AllowMouseBackGesture = true });
        using var modal = Material.ModalBottomSheet("Modal precedence", modalState.Binding, Material.Text("Overlay"),
            new Material3ModalBottomSheetOptions(ShowDragHandle: false, ReducedMotion: true));
        var active = touchOnly;
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        byte[] Frame(UiInputState? input = null, float elapsed = 1f / 60, bool reduced = false) => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 0);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, height), ui.GetStyle().WindowBg, ui.WhiteTextureId);
            active.Render(ui);
            modal.Render(ui);
        }, input ?? idle, deltaTime: elapsed, prefersReducedMotion: reduced);
        UiRect Bounds(string name, UiAccessibilityRole role) => tree.CaptureSnapshot().Elements.SingleOrDefault(
            element => element.Node.Name == name && element.Node.Role == role).Node.Bounds;
        UiRect Sheet() => Bounds(title, UiAccessibilityRole.Group);
        var backKey = idle with { KeyEvents = [new(UiKey.BrowserBack, true, default)] };
        UiInputState Contact(float x, bool down, bool press = false, bool release = false, bool touch = true, float y = 24) => idle with
        {
            MousePosition = new(x, y), LeftMouseDown = down, LeftMousePressed = press,
            LeftMouseReleased = release, IsTouchContact = touch
        };
        void Settle() { Frame(elapsed: .4f); Frame(elapsed: .4f); }
        void Commit(float from, float to, bool touch = true)
        {
            Frame(Contact(from, true, press: true, touch: touch));
            Frame(Contact(to, true, touch: touch));
            Frame(Contact(to, false, release: true, touch: touch));
        }
        static bool NearFloat(float lhs, float rhs) => MathF.Abs(lhs - rhs) < .01f;

        Settle();
        var rest = Sheet();
        var body = Bounds(action, UiAccessibilityRole.Button);
        Frame(Contact(4, true, press: true));
        var pixels = Frame(Contact(64, true));
        var preview = Sheet();
        var previewBody = Bounds(action, UiAccessibilityRole.Button);
        var scale = preview.Width / rest.Width;
        var easedProgress = (rest.Width - preview.Width) / 48;
        check(preview.Width < rest.Width && preview.Y > rest.Y && NearFloat(preview.X + preview.Width / 2, width / 2f) &&
            NearFloat(preview.Y - rest.Y, 24 * easedProgress * height / rest.Height) &&
            NearFloat(preview.Y + preview.Height, height),
            $"Standalone Back uses the AndroidX surface distances ({rest}; {preview})");
        check(NearFloat(previewBody.Width / body.Width, scale) && NearFloat(previewBody.Height / body.Height, scale),
            "Standalone Back preserves the aspect ratio of the live body");
        UiColor Pixel(int x, int y) => new(BinaryPrimitives.ReadUInt32LittleEndian(pixels.AsSpan((y * width + x) * 4, 4)));
        check(Pixel(width / 2, height - 4) == color && Pixel((int)rest.X + 2, height - 4) != color,
            "Vulkan paints the thinner standalone sheet while keeping the bottom edge filled");
        fixture.WriteCapturePng(Path.Combine(output, "standalone-sheet-predictive-back.png"), pixels);
        Frame(Contact(64, false, release: true));
        Settle();
        check(Sheet() == rest && state.Value == Material3SheetValue.Expanded && dismissals == 0 && backgroundClicks == 0,
            "Standalone Back cancel restores its geometry and never presses the background through the edge contact");
        Frame(Contact(10, true, press: true));
        Frame(Contact(10, false, release: true));
        check(backgroundClicks == 1, "A touch tap at the window edge still reaches an uncovered background control");
        Frame(Contact(30, true, press: true, touch: false));
        Frame(Contact(30, false, release: true, touch: false));
        check(backgroundClicks == 2, "An ordinary background click still works while the standalone sheet is open");

        Commit(width - 4, width - 165);
        Settle();
        check(Sheet().Height == height / 2 && state.Value == Material3SheetValue.PartiallyExpanded && dismissals == 0,
            "Standalone Back first collapses an expanded sheet to its partial anchor");
        Frame(backKey);
        check(state.Value == Material3SheetValue.Hidden && dismissals == 0, "The standalone Back key starts its exit without a premature callback");
        Settle();
        check(Sheet() == default && dismissals == 1, "Standalone Back invokes dismissal once when the exit settles");

        state.Value = Material3SheetValue.Expanded;
        Settle();
        Commit(4, 165, touch: false);
        check(state.Value == Material3SheetValue.Expanded, "Mouse edge input requires an explicit standalone Back option");
        active = withMouse;
        Settle();
        Commit(4, 165, touch: false);
        check(state.Value == Material3SheetValue.PartiallyExpanded, "An opted-in mouse edge gesture completes standalone Back");

        state.Value = Material3SheetValue.Expanded;
        active = disabled;
        Settle();
        Commit(4, 165);
        Frame(backKey);
        check(state.Value == Material3SheetValue.Expanded, "DismissOnBack disables standalone keys and gestures");

        active = touchOnly;
        modalState.Value = Material3SheetValue.Expanded;
        Settle();
        Frame(backKey);
        check(modalState.Value == Material3SheetValue.PartiallyExpanded && state.Value == Material3SheetValue.Expanded,
            "A short modal accepts Back at coincident positions without moving the standalone sheet behind it");
        Frame();
        Frame(backKey);
        check(modalState.Value == Material3SheetValue.Hidden && state.Value == Material3SheetValue.Expanded,
            "Back dismisses the modal before affecting the visible standalone sheet behind it");
        Settle();
        Frame(Contact(4, true, press: true), reduced: true);
        Frame(Contact(165, true), reduced: true);
        check(Sheet() == rest, "Reduced motion skips the standalone predictive visual transform");
        Frame(Contact(165, false, release: true), reduced: true);
        check(state.Value == Material3SheetValue.PartiallyExpanded, "Reduced motion preserves standalone Back navigation");
    }

    private static void CheckWindowInsets(string output, Action<bool, string> check)
    {
        var workspace = new UiRect(0, 0, 1024, 768);
        var workArea = new UiRect(0, 26, 1024, 718);
        check(UiWindowInsets.FromWorkArea(new(80, 10, 300, 220), workspace, workArea) == new UiEdgeInsets(0, 16, 0, 0) &&
            UiWindowInsets.FromWorkArea(new(80, -20, 300, 240), workspace, workArea) == default &&
            UiWindowInsets.FromWorkArea(new(80, 540, 300, 220), workspace, workArea) == new UiEdgeInsets(0, 0, 0, 16),
            "X11 work area maps reserved strips to the window edge and excludes a strip inside a spanning window");

        var client = new UiRect(100, 50, 300, 220);
        check(UiWindowInsets.FromInputPane(client, new(60, 200, 520, 200)) == new UiEdgeInsets(0, 0, 0, 70) &&
            UiWindowInsets.FromInputPane(client, new(160, 0, 180, 75)) == new UiEdgeInsets(0, 25, 0, 0),
            "Window input pane converts docked screen rectangles to top and bottom client insets");
        check(UiWindowInsets.FromInputPane(client, new(160, 110, 180, 74)) == default &&
            UiWindowInsets.FromInputPane(client, new(400, 200, 180, 180)) == default &&
            UiWindowInsets.FromInputPane(client, default) == default,
            "Window input pane ignores floating, disjoint and hidden rectangles");

        const int width = 500, height = 360;
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Light);
        var state = new UiState<Material3SheetValue>(Material3SheetValue.Expanded);
        var options = new Material3ModalBottomSheetOptions(MaxWidth: 360, ShowDragHandle: false, ReducedMotion: true);
        const string title = "Window insets";
        const string button = "First control";
        UiWidget MakeSheet(float bodyHeight, Material3ModalBottomSheetOptions settings)
            => Material.ModalBottomSheet(title, state.Binding,
                Dux.Column(new UiFlexOptions(), Material.Button(button, () => { }),
                    Dux.SizedBox(Material.Text("Scrollable content"), height: bodyHeight)), settings);
        using var shortSheet = MakeSheet(20, options);
        using var tallSheet = MakeSheet(420, options);
        using var reset = MakeSheet(420, options with { WindowInsets = new() });
        using var custom = MakeSheet(420, options with { WindowInsets = new(Left: 20, Top: 12) });

        (UiRect Surface, UiRect Button) Render(UiWidget sheet)
        {
            fixture.Capture(ui => sheet.Render(ui));
            var nodes = tree.CaptureSnapshot().Elements;
            return (nodes.Single(node => node.Node.Name == title && node.Node.Role == UiAccessibilityRole.Dialog).Node.Bounds,
                nodes.Single(node => node.Node.Name == button && node.Node.Role == UiAccessibilityRole.Button).Node.Bounds);
        }

        var shortDefault = Render(shortSheet);
        fixture.WindowInsets = new(new(30, 45, 35, 16), new(0, 0, 0, 86));
        var shortInlaid = Render(shortSheet);
        check(shortInlaid.Surface.Y == shortDefault.Surface.Y - 86 &&
            shortInlaid.Surface.Height == shortDefault.Surface.Height + 86 && shortInlaid.Button.X == shortDefault.Button.X,
            $"Modal window insets combine the system bar and keyboard once while preserving horizontal defaults ({shortDefault}; {shortInlaid})");
        check(shortInlaid.Surface.Y >= 45 && shortInlaid.Button.Y == shortDefault.Button.Y - 86,
            "A short modal consumes the top window inset with its existing offset");

        var tallInlaid = Render(tallSheet);
        var tallReset = Render(reset);
        check(tallInlaid.Surface == tallReset.Surface && tallInlaid.Button.Y == tallReset.Button.Y + 45,
            $"The fullscreen modal pads the portion of the top inset it overlaps ({tallInlaid}; {tallReset})");
        var tallCustom = Render(custom);
        check(tallCustom.Button.X == tallReset.Button.X + 20 && tallCustom.Button.Y == tallReset.Button.Y + 12,
            "An explicit C# or YAML inset replaces the host values and supports the side edges");

        state.Value = Material3SheetValue.PartiallyExpanded;
        var partialInlaid = Render(tallSheet);
        var partialReset = Render(reset);
        check(partialInlaid.Surface == partialReset.Surface && partialInlaid.Button.Y == partialReset.Button.Y &&
            partialInlaid.Surface.Height == height / 2 && partialInlaid.Button.Height == partialReset.Button.Height &&
            partialInlaid.Button.Y + partialInlaid.Button.Height <= height - 86,
            $"The partial modal consumes the top inset and preserves its half-height anchor with the keyboard visible ({partialInlaid}; {partialReset})");
        var pixels = fixture.Capture(ui => tallSheet.Render(ui));
        fixture.WriteCapturePng(Path.Combine(output, "sheet-window-insets.png"), pixels);

        fixture.WindowInsets = default;
        state.Value = Material3SheetValue.Expanded;
        check(Render(tallSheet) == tallReset, "Removing live window insets restores the same retained modal layout");
    }

    private static void CheckOpeningWindowInsets(Action<bool, string> check)
    {
        const float topInset = 45;
        const int height = 360;
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(480, height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Light);
        var state = new Material3SheetState(enabledValues: Material3SheetValues.Hidden | Material3SheetValues.Expanded);
        var marker = new SolidChild(new(12, 78, 153));
        using var sheet = Material.ModalBottomSheet("Opening modal with a top inset", state,
            Dux.Column(new UiFlexOptions(), marker, Dux.SizedBox(Material.Text("Tall body"), height: 420)),
            new(ShowDragHandle: false) { WindowInsets = new(Top: topInset) });
        state.TryExpand();

        (float Offset, float BodyY)? clear = null, overlaps = null;
        for (var frame = 0; frame < 90; frame++)
        {
            using var data = fixture.Build(ui => sheet.Render(ui));
            var offset = state.RequireOffset();
            if (offset > topInset + 5 && offset < height - 80)
                clear ??= (offset, marker.PaintBounds.Y);
            if (offset > 2 && offset < topInset - 5)
                overlaps ??= (offset, marker.PaintBounds.Y);
            if (!state.IsAnimationRunning)
                break;
        }

        check(clear is { } below && MathF.Abs(below.BodyY - below.Offset) < 1,
            $"An opening sheet below the top obstruction does not reserve that space again (offset, body Y: {clear})");
        check(overlaps is { } crossing && MathF.Abs(crossing.BodyY - topInset) < 1,
            $"An opening sheet pads only its overlap with the top obstruction (offset, body Y: {overlaps})");
        check(!state.IsAnimationRunning && MathF.Abs(marker.PaintBounds.Y - topInset) < 1,
            $"The fully expanded sheet body stops at the top inset (body Y: {marker.PaintBounds.Y})");
    }

    private static void CheckNestedWindowInsets(Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(480, 360));
        fixture.Context.SetDesign(Material3Theme.Light);
        fixture.WindowInsets = new(new(12, 45, 18, 16), new(0, 0, 0, 86));
        var hostInsets = fixture.WindowInsets.SafeDrawing;
        var state = new UiState<Material3SheetValue>(Material3SheetValue.Expanded);
        var options = new Material3ModalBottomSheetOptions(ShowDragHandle: false, ReducedMotion: true);
        (UiWidget Sheet, Material3ScaffoldPadding Padding) CreateSheet(Func<UiWidget, UiWidget> wrap, float height)
        {
            Material3ScaffoldPadding? result = null;
            var scaffold = Material.Scaffold(padding =>
            {
                result = padding;
                return padding.Apply(Material.Button("Nested action", () => { }));
            }, new Material3ScaffoldOptions(Height: height, ContentWindowInsets: hostInsets));
            return (wrap(scaffold), result!);
        }

        UiWidget Anchored(UiWidget content, Material3ModalBottomSheetOptions settings)
            => Material.ModalBottomSheet("Sheet with a scaffold", state.Binding, content, settings);

        var full = CreateSheet(content => Anchored(content, options), 400);
        var shortSheet = CreateSheet(content => Anchored(content, options), 100);
        var overridden = CreateSheet(content => Anchored(content, options with { WindowInsets = new(Left: 4, Top: 12, Bottom: 32) }), 400);
        var open = new UiState<bool>(true);
        var fixedSheet = CreateSheet(content => Material.ModalBottomSheet("Fixed sheet with a scaffold", open.Binding, content, height: 340), 300);
        using var fullWidget = full.Sheet;
        using var shortWidget = shortSheet.Sheet;
        using var overriddenWidget = overridden.Sheet;
        using var fixedWidget = fixedSheet.Sheet;

        UiEdgeInsets Render((UiWidget Sheet, Material3ScaffoldPadding Padding) scene)
        {
            fixture.Capture(ui =>
            {
                // The sheet is a window-wide overlay. The page's inset consumption does not carry into it.
                using var page = ui.BeginWindowInsetsConsumption(new(6, 8, 9, 10));
                scene.Sheet.Render(ui);
                check(ui.RemainingWindowInsets(hostInsets) == new UiEdgeInsets(6, 37, 9, 76),
                    "Modal inset consumption leaves the owning page's inset scope intact");
            });
            return scene.Padding.Insets;
        }

        var fullPadding = Render(full);
        check(fullPadding == new UiEdgeInsets(12, 0, 18, 0),
            $"Nested scaffold uses only the window edges the expanded sheet has not protected ({fullPadding})");
        var shortPadding = Render(shortSheet);
        check(shortPadding == fullPadding, $"A short modal consumes the top inset it has already passed ({shortPadding})");
        var customPadding = Render(overridden);
        check(customPadding == new UiEdgeInsets(8, 33, 18, 54),
            $"Nested content consumes only the remainder of explicit modal insets ({customPadding})");
        var fixedPadding = Render(fixedSheet);
        check(fixedPadding == fullPadding, $"The fixed-height modal consumes its top and bottom insets for descendants ({fixedPadding})");
    }

    private static void CheckFocusedEditorWindowInsets(Action<bool, string> check)
    {
        const float obstruction = 112;
        const string inputName = "Last note";
        (string Source, UiWindowInsets Insets)[] changes =
        [
            ("screen keyboard", new(new(Bottom: 14), new(Bottom: obstruction))),
            ("desktop work-area reservation", new(new(Bottom: obstruction), default))
        ];
        foreach (var (source, insets) in changes)
        foreach (var fluent in new[] { false, true })
        foreach (var fixedHeight in new[] { false, true })
        {
            using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(500, 360));
            using var tree = new UiAccessibilityTree();
            fixture.Context.SetAccessibilityTree(tree);
            fixture.Context.SetDesign(Material3Theme.Light);
            var note = new UiState<string>(string.Empty);
            var state = new Material3SheetState(Material3SheetValue.Expanded);
            var open = new UiState<bool>(true);
            UiWidget editor = fluent ? Fluent.Input(inputName, note.Binding, 64) : Material.OutlinedTextField(inputName, note.Binding);
            var content = Dux.Column(new UiFlexOptions(),
                Dux.SizedBox(Material.Text("Earlier fields"), height: fixedHeight ? 192 : 280), editor);
            using var sheet = fixedHeight
                ? Material.ModalBottomSheet("Compose a note", open.Binding, content, height: 360)
                : Material.ModalBottomSheet("Compose a note", state, content, new(ShowDragHandle: false, ReducedMotion: true));
            var idle = new UiInputState(new(-1, -1), false, false, false, false, false, false, 0, 0, [], [], default, default);
            void Frame(UiInputState? input = null) => fixture.Capture(ui => sheet.Render(ui), input ?? idle, prefersReducedMotion: true);
            UiAccessibilityElement Editor() => tree.CaptureSnapshot().Elements.Single(e =>
                e.Node.Name == inputName && e.Node.Role == UiAccessibilityRole.Edit);

            Frame();
            var edit = Editor();
            tree.RequestAction(edit.Node.Id, edit.RuntimeId, UiAccessibilityAction.Focus, wait: false);
            Frame();
            var before = Editor().Node;
            fixture.WindowInsets = insets;
            Frame();
            Frame(idle with { CharEvents = [new('x')] });
            var after = Editor().Node;
            var kind = fixedHeight ? "fixed-height" : "stateful";
            check(before.Focused && !before.Offscreen && after.Focused && !after.Offscreen &&
                after.Bounds.Height >= before.Bounds.Height - 1 && after.Bounds.Y + after.Bounds.Height <= 360 - obstruction + 1 &&
                note.Value == "x" && (fixedHeight ? open.Value : state.CurrentValue == Material3SheetValue.Expanded),
                $"A growing {source} reveals the focused {(fluent ? "Fluent 2" : "Material 3")} field in a {kind} modal without ending editing or changing the sheet state ({after.Bounds})");
        }
    }

    private static void CheckStandaloneWindowInsets(string output, Action<bool, string> check)
    {
        const int width = 500, height = 360, keyboardHeight = 150;
        const string title = "In-page sheet", button = "First sheet control", lastButton = "Last sheet control";
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Light);
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        var clicks = 0;
        var state = new UiState<Material3SheetValue>(Material3SheetValue.Expanded);
        var options = new Material3StandaloneBottomSheetOptions(MaxWidth: 360, ShowDragHandle: false, ReducedMotion: true,
            AccessibilityLabel: title, ContentInsets: new(Left: 8, Top: 4, Bottom: 6));
        UiWidget Body(float extent) => Dux.Column(new UiFlexOptions(), Material.Button(button, () => clicks++),
            Dux.SizedBox(Material.Text("Scrollable content"), height: extent), Material.Button(lastButton, () => { }));
        UiWidget Host(float extent, float viewportHeight, Material3StandaloneBottomSheetOptions settings)
            => Dux.SizedBox(Dux.Stack(new UiStackOptions(Fit: UiStackFit.Expand),
                Material.BottomSheet(Body(extent), state.Binding, settings)), width: width, height: viewportHeight);
        using var shortSheet = Host(24, height, options);
        using var insetFreeLayout = Host(24, 200, options);
        using var offsetLayout = Dux.Padding(Host(24, 200, options), new UiEdgeInsets(0, 50, 0, 0));
        using var tallSheet = Host(450, height, options);
        using var reset = Host(450, height, options with { WindowInsets = new() });
        using var custom = Host(450, height, options with { WindowInsets = new(Left: 20, Top: 12, Bottom: 16) });
        var peekState = new UiState<Material3SheetValue>(Material3SheetValue.PartiallyExpanded);
        using var scaffold = Material.BottomSheetScaffold(Material.Text("Page"), Body(450), peekState.Binding,
            options: new(Height: height, PeekHeight: 56, ShowDragHandle: false, ReducedMotion: true, AccessibilityLabel: title));

        byte[] Capture(UiWidget widget, UiInputState? input = null) => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 0);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, height), ui.GetStyle().WindowBg, ui.WhiteTextureId);
            widget.Render(ui);
        }, input ?? idle);
        (UiRect Surface, UiRect Button) Render(UiWidget widget)
        {
            Capture(widget);
            var nodes = tree.CaptureSnapshot().Elements;
            return (nodes.Single(node => node.Node.Name == title && node.Node.Role == UiAccessibilityRole.Group).Node.Bounds,
                nodes.Single(node => node.Node.Name == button && node.Node.Role == UiAccessibilityRole.Button).Node.Bounds);
        }

        var shortDefault = Render(shortSheet);
        var unoccludedLayout = Render(insetFreeLayout);
        var offset = Render(offsetLayout);
        var fixedPeek = Render(scaffold);
        fixture.WindowInsets = new(new(30, 45, 35, 16), new(0, 0, 0, keyboardHeight));
        var shortInlaid = Render(shortSheet);
        check(shortInlaid.Surface.Y == shortDefault.Surface.Y - keyboardHeight &&
            shortInlaid.Surface.Height == shortDefault.Surface.Height + keyboardHeight && shortInlaid.Button.X == shortDefault.Button.X &&
            shortInlaid.Button.Y == shortDefault.Button.Y - keyboardHeight && shortInlaid.Button.Height == shortDefault.Button.Height,
            $"Standalone sheet adds only the larger bottom host inset to its expanded anchor ({shortDefault}; {shortInlaid})");
        check(Render(insetFreeLayout) == unoccludedLayout, "A standalone sheet placed above the keyboard does not duplicate its inset");
        var offsetInlaid = Render(offsetLayout);
        check(offsetInlaid.Surface.Y == offset.Surface.Y - 40 && offsetInlaid.Surface.Height == offset.Surface.Height + 40,
            "A standalone sheet in an offset container consumes only the forty units overlapping the keyboard");
        check(Render(scaffold) == fixedPeek && fixedPeek.Surface.Height == 56,
            "The scaffold keeps its fixed peek height and does not add standalone host insets");

        var noInsets = Render(reset);
        var explicitInsets = Render(custom);
        check(noInsets.Surface == explicitInsets.Surface && explicitInsets.Button.X == noInsets.Button.X + 20 &&
            explicitInsets.Button.Y == noInsets.Button.Y + 12,
            "Standalone explicit window insets replace the host and are applied in addition to content insets");

        state.Value = Material3SheetValue.PartiallyExpanded;
        var partialInlaid = Render(tallSheet);
        var partialReset = Render(reset);
        check(partialInlaid.Surface == partialReset.Surface && partialInlaid.Surface.Height == height / 2 &&
            partialInlaid.Button.Y == partialReset.Button.Y && partialInlaid.Button.Height < partialReset.Button.Height &&
            partialInlaid.Button.Y + partialInlaid.Button.Height <= height - keyboardHeight,
            $"The standalone partial anchor keeps its height and clips body hit targets above the keyboard ({partialInlaid}; {partialReset})");
        fixture.WriteCapturePng(Path.Combine(output, "standalone-sheet-window-insets.png"), Capture(tallSheet));
        var buttonX = partialInlaid.Button.X + partialInlaid.Button.Width / 2;
        var exposedPointer = new UiVector2(buttonX, partialInlaid.Button.Y + 10);
        var obscuredPointer = new UiVector2(buttonX, height - keyboardHeight + 6);
        foreach (var pointer in new[] { exposedPointer, obscuredPointer })
        {
            Capture(tallSheet, idle with { MousePosition = pointer, LeftMouseDown = true, LeftMousePressed = true });
            Capture(tallSheet, idle with { MousePosition = pointer, LeftMouseReleased = true });
        }
        check(clicks == 1, "A standalone control responds only to the pointer in its unobscured portion");
        Capture(tallSheet, idle with { MousePosition = exposedPointer, MouseWheel = -24 });
        Capture(tallSheet);
        var last = tree.CaptureSnapshot().Elements.SingleOrDefault(node => node.Node.Name == lastButton).Node;
        check(last.Id is not null && !last.Offscreen && last.Bounds.Y + last.Bounds.Height <= height - keyboardHeight,
            "A standalone sheet scrolls its last control into the unobscured portion of the partial sheet");

        fixture.WindowInsets = default;
        state.Value = Material3SheetValue.Expanded;
        check(Render(shortSheet) == shortDefault, "Removing a host obstruction restores the retained standalone sheet layout");
    }

    private static bool Near(UiColor actual, UiColor expected, int tolerance)
    {
        for (var shift = 0; shift < 24; shift += 8)
            if (Math.Abs((byte)(actual.Rgba >> shift) - (byte)(expected.Rgba >> shift)) > tolerance)
                return false;
        return true;
    }

    private sealed class SolidChild(UiColor color) : UiControlWidget
    {
        internal UiRect PaintBounds { get; private set; }
        protected override UiVector2 MeasureContent(UiControlContext context)
            => context.LayoutConstraints.Constrain(new(300, 120));

        protected override void RenderControl(UiImmediateContext ui)
        {
            var context = new UiControlContext(ui);
            var size = MeasureContent(context);
            var origin = ui.AllocateLayoutBox(size);
            var bounds = new UiRect(origin.X, origin.Y, size.X, size.Y);
            PaintBounds = ui.AccessibilityTree is { } tree ? UiWidgetAffineLayout.MapBounds(bounds, tree.WidgetCoordinates) : bounds;
            context.Frame(bounds, color, default, 0, 0);
            ui.FinishLayoutBox(origin, size);
        }
    }

    private sealed class BackgroundProbe : UiControlWidget
    {
        internal UiVector2 Center { get; private set; }
        internal UiColor Foreground { get; private set; }

        protected override UiVector2 MeasureContent(UiControlContext context)
            => context.LayoutConstraints.Constrain(new(64, 16));

        protected override void RenderControl(UiImmediateContext ui)
        {
            var context = new UiControlContext(ui);
            var size = MeasureContent(context);
            var origin = ui.AllocateLayoutBox(size);
            Center = new(origin.X + size.X * .5f, origin.Y + size.Y * .5f);
            Foreground = context.Theme.Text;
            ui.FinishLayoutBox(origin, size);
        }
    }
}

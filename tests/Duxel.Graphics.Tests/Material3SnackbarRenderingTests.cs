using System.Buffers.Binary;
using Duxel.Core;
using Duxel.Material3;

internal static class Material3SnackbarRenderingTests
{
    internal static void Run(Action<bool, string> check)
    {
        const int canvasWidth = 680;
        const int canvasHeight = 240;
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(canvasWidth, canvasHeight));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Light);
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        byte[] capture = [];

        UiVector2 Render(UiWidget widget, UiInputState? input = null, bool rtl = false)
        {
            UiVector2 size = default;
            capture = fixture.Capture(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 8);
                ui.GetWindowDrawList().AddRectFilled(new(0, 0, canvasWidth, canvasHeight), ui.GetStyle().WindowBg, ui.WhiteTextureId);
                using var direction = ui.BeginFluentProvider(null, direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.Inherit);
                var context = new UiControlContext(ui);
                size = context.MeasureConstrained(widget, new(0, 664, 0, 224));
                widget.Render(ui);
            }, input ?? idle);
            return size;
        }

        UiRect Find(string name, UiAccessibilityRole role)
            => tree.CaptureSnapshot().Elements.Single(element => element.Node.Name == name && element.Node.Role == role).Node.Bounds;
        UiColor Pixel(int x, int y) => new(BinaryPrimitives.ReadUInt32LittleEndian(capture.AsSpan((y * canvasWidth + x) * 4, 4)));
        UiColor Center(UiRect rect) => Pixel((int)(rect.X + rect.Width / 2), (int)(rect.Y + rect.Height / 2));

        void Click(UiWidget widget, UiRect rect)
        {
            var point = new UiVector2(rect.X + rect.Width / 2, rect.Y + rect.Height / 2);
            _ = Render(widget, idle with { MousePosition = point, LeftMouseDown = true, LeftMousePressed = true });
            _ = Render(widget, idle with { MousePosition = point, LeftMouseReleased = true });
            _ = Render(widget);
        }

        using var single = Material.Snackbar("Saved");
        using var wrapped = Dux.SizedBox(Material.Snackbar("One line\nAnother line", "Undo", () => { }), width: 220);
        check(Render(single) == new UiVector2(600, 48), "The Material snackbar caps its width and reserves 48 units for one line");
        var multiline = Render(wrapped);
        check(multiline == new UiVector2(220, 68), $"An inline snackbar with two lines uses the 68-unit height token ({multiline})");

        var inlineText = new InkProbe(86, 20, new(11, 11));
        var inlineLabel = new InkProbe(62, 24, new(17, 17));
        using var legacyInline = Material.Snackbar(inlineText, inlineLabel);
        check(Render(legacyInline).Y == 48 && inlineText.Bounds.Y + 11 == inlineLabel.Bounds.Y + 17,
            "Legacy inline layout aligns measured baselines of custom message and action slots");

        var twoLineText = new InkProbe(86, 38, new(10, 30));
        var twoLineAction = new InkProbe(62, 24, new(17, 17));
        using var legacyMultiline = Material.Snackbar(twoLineText, twoLineAction);
        check(Render(legacyMultiline).Y == 68 && twoLineText.Bounds.Y + 10 == 38 && twoLineAction.Bounds.Y == 30,
            "Legacy multiline layout aligns the first measured baseline and centers the action in the taller snackbar");

        var separateText = new InkProbe(86, 60, new(18, 56));
        var separateLabel = new InkProbe(62, 24);
        using var legacySeparate = Material.Snackbar(separateText, separateLabel, actionOnNewLine: true);
        check(Render(legacySeparate).Y == 106 && separateText.Bounds.Y + 18 == 38 &&
            separateLabel.Bounds.Y - (separateText.Bounds.Y + 56) == 12,
            "The legacy separate action row reserves exactly 12 units below the last measured baseline");

        var plainMessage = new InkProbe(96, 28);
        var plainAction = new InkProbe(62, 24);
        var plainDismiss = new InkProbe(46, 42);
        using var legacyPlainInline = Material.Snackbar(plainMessage, plainAction, plainDismiss);
        check(Render(legacyPlainInline).Y == 48 && plainMessage.Bounds.Y == 18 &&
            plainAction.Bounds.Y == 8 && plainDismiss.Bounds.Y == 11,
            "The default inline layout top-aligns an action without a baseline and centers the message and dismiss slots");

        var legacyRowMessage = new InkProbe(96, 28);
        var legacyRowAction = new InkProbe(62, 24);
        var legacyRowDismiss = new InkProbe(46, 42);
        using var legacyUnevenRow = Material.Snackbar(legacyRowMessage, legacyRowAction, legacyRowDismiss, actionOnNewLine: true);
        check(Render(legacyUnevenRow).Y == 102 && legacyRowMessage.Bounds.Y == 38 &&
            legacyRowAction.Bounds.Y == 66 && legacyRowDismiss.Bounds.Y == 66,
            "The default separate row starts unequal action slots at its top and honors the baseline-free message inset");

        var updated = new Material3SnackbarOptions { UseUpdatedLayout = true };
        var inlineMessage = new InkProbe(96, 38);
        var inlineAction = new InkProbe(62, 24);
        using var inline = Material.Snackbar(inlineMessage, inlineAction, options: updated);
        check(Render(inline).Y == 66 && inlineMessage.Bounds.Y == 22 && inlineAction.Bounds.Y == 29,
            "The updated inline layout centers both slots with 14 units of vertical message padding");

        var separateMessage = new InkProbe(700, 30);
        var separateAction = new InkProbe(62, 24);
        using var separate = Material.Snackbar(separateMessage, separateAction, actionOnNewLine: true, options: updated);
        check(Render(separate) == new UiVector2(600, 86) && separateMessage.Bounds == new UiRect(24, 22, 568, 30)
            && separateAction.Bounds.Y == 66,
            "The updated separate-button layout pads the message on four sides and leaves four units below the action");

        var updatedRowAction = new InkProbe(62, 24);
        var updatedRowDismiss = new InkProbe(46, 42);
        using var updatedUnevenRow = Material.Snackbar(new InkProbe(96, 28), updatedRowAction, updatedRowDismiss,
            actionOnNewLine: true, options: updated);
        check(Render(updatedUnevenRow).Y == 102 && updatedRowAction.Bounds.Y == 73 && updatedRowDismiss.Bounds.Y == 64,
            "The updated separate row centers unequal action slots vertically");

        var paddedState = new Material3SnackbarHostState();
        paddedState.ShowSnackbar("Saved", duration: Material3SnackbarDuration.Indefinite);
        using var paddedHost = Material.SnackbarHost(paddedState, reducedMotion: true);
        var paddedSize = Render(paddedHost);
        var paddedLabel = Find("Saved", UiAccessibilityRole.Label);
        _ = Render(single);
        var plainLabel = Find("Saved", UiAccessibilityRole.Label);
        check(paddedSize == new UiVector2(624, 72) && paddedLabel.X - plainLabel.X == 12 && paddedLabel.Y - plainLabel.Y == 12,
            "The default host adds a 12-unit outer margin on each side of its snackbar");

        var coloredState = new Material3SnackbarHostState();
        coloredState.ShowSnackbar("Saved", "Restore", () => { });
        var hostedActionColor = new UiColor(227, 207, 19);
        var hostedOptions = new Material3SnackbarOptions(ActionContentColor: new UiColor(225, 70, 16)) { ActionColor = hostedActionColor };
        using var coloredHost = Material.SnackbarHost(coloredState, hostedOptions, reducedMotion: true);
        _ = Render(coloredHost);
        var coloredAction = Find("Restore", UiAccessibilityRole.Button);
        var actionUsesHostColor = false;
        for (var y = (int)coloredAction.Y; y < coloredAction.Y + coloredAction.Height && !actionUsesHostColor; y++)
        for (var x = (int)coloredAction.X; x < coloredAction.X + coloredAction.Width && !actionUsesHostColor; x++)
            actionUsesHostColor = Pixel(x, y) == hostedActionColor;
        check(actionUsesHostColor, "The built-in hosted action uses its own color override");

        var state = new Material3SnackbarHostState();
        var undo = 0;
        state.Show("Previous filters are available", actionOnNewLine: true, seconds: double.PositiveInfinity,
            actionLabel: "Restore", onAction: () => undo++, dismissLabel: "Close notification");
        state.Show("Pending notification", seconds: double.PositiveInfinity);
        using var host = Dux.SizedBox(Material.SnackbarHost(state, reducedMotion: true), width: 260);
        _ = Render(host);
        var label = Find("Previous filters are available", UiAccessibilityRole.Label);
        var action = Find("Restore", UiAccessibilityRole.Button);
        var close = Find("Close notification", UiAccessibilityRole.Button);
        check(action.Y >= label.Y + label.Height && close.Y == action.Y && close.X > action.X && close.Width == 48,
            "The separate action row places the close button after the action with its 48-unit target");
        _ = Render(host, rtl: true);
        var mirroredAction = Find("Restore", UiAccessibilityRole.Button);
        var mirroredClose = Find("Close notification", UiAccessibilityRole.Button);
        check(mirroredClose.X < mirroredAction.X && mirroredClose.Y == close.Y && mirroredClose.Width == close.Width,
            "Right-to-left layout moves the dismiss button to the logical end of the action row");
        _ = Render(host);
        Click(host, close);
        check(undo == 0 && tree.CaptureSnapshot().Elements.Any(e => e.Node.Name == "Pending notification"),
            "Dismissing the current snackbar advances the queue without performing its action");

        var narrowDismissed = 0;
        using var narrow = Dux.SizedBox(Material.Snackbar("Wrapped text", actionOnNewLine: false,
            actionLabel: "An action longer than the entire surface", onAction: () => { },
            dismissLabel: "Dismiss", onDismiss: () => narrowDismissed++), width: 54);
        check(Render(narrow).X == 54 && Find("Dismiss", UiAccessibilityRole.Button).Width <= 54,
            "A narrow snackbar retains its dismiss target without overflowing its parent");
        Click(narrow, Find("Dismiss", UiAccessibilityRole.Button));
        check(narrowDismissed == 1, "A narrow snackbar's retained dismiss button accepts exactly one click");

        var containerColor = new UiColor(12, 35, 58);
        var contentColor = new UiColor(246, 242, 210);
        var actionColor = new UiColor(235, 186, 84);
        var dismissColor = new UiColor(118, 226, 204);
        var messageSlot = new InkProbe(72, 30);
        var actionSlot = new InkProbe(90, 26);
        var dismissSlot = new InkProbe(32, 30);
        var corners = new Material3SurfaceCorners(TopStart: new Material3CornerSize(36));
        using var styled = Dux.SizedBox(Material.Snackbar(messageSlot, actionSlot, dismissSlot, actionOnNewLine: true,
            options: new Material3SnackbarOptions(containerColor, contentColor, actionColor, dismissColor, Corners: corners)), width: 330);
        _ = Render(styled);
        check(Pixel(150, 34) == containerColor && Center(messageSlot.Bounds) == contentColor &&
            Center(actionSlot.Bounds) == actionColor && Center(dismissSlot.Bounds) == dismissColor &&
            actionSlot.Bounds.Y >= messageSlot.Bounds.Y + messageSlot.Bounds.Height,
            "Custom snackbar slots inherit their own colors and lay out at their measured sizes");
        check(Pixel(11, 11) != containerColor && Pixel(334, 11) == containerColor,
            "An asymmetric leading snackbar corner changes its actual silhouette");
        _ = Render(styled, rtl: true);
        check(Pixel(11, 11) == containerColor && Pixel(334, 11) != containerColor && dismissSlot.Bounds.X < actionSlot.Bounds.X,
            "RTL mirrors the custom leading corner and the action slots");

        var actions = 0;
        using var clipped = Dux.SizedBox(Material.Snackbar(new InkProbe(42, 20),
            action: Material.TextButton("Polygon action", () => actions++),
            options: new Material3SnackbarOptions(Polygon: new Material3SurfacePolygon(sides: 4))), width: 360);
        _ = Render(clipped);
        var clippedButton = Find("Polygon action", UiAccessibilityRole.Button);
        Click(clipped, new(clippedButton.X + clippedButton.Width / 2, clippedButton.Y + 3, 0, 0));
        check(actions == 0, "A cut-out corner of a custom snackbar shape cannot activate its action slot");
        Click(clipped, clippedButton);
        check(actions == 1, "The visible area of the same custom action slot accepts a click");

        var queue = new Material3SnackbarHostState();
        var performed = 0;
        Material3SnackbarData? issued = null;
        using var customHost = Dux.SizedBox(Material.SnackbarHost(queue, data =>
        {
            issued ??= data;
            return Material.Snackbar(Material.Text("Custom " + data.Message, Material3TextStyle.BodyMedium),
                action: data.ActionLabel is null ? null : Material.TextButton(data.ActionLabel, data.PerformAction));
        }, new Material3SnackbarOptions(AccessibilityDismissLabel: "Remove current notification"), reducedMotion: true), width: 320);
        queue.ShowSnackbar("First notification", actionLabel: "Act", onAction: () => performed++);
        queue.ShowSnackbar("Next notification", duration: Material3SnackbarDuration.Indefinite);
        _ = Render(customHost);
        var group = tree.CaptureSnapshot().Elements.Single(e => e.Node.Role == UiAccessibilityRole.Group && e.Node.Name == "First notification");
        check(ReferenceEquals(issued, queue.CurrentSnackbarData) && issued?.Visuals.Message == "First notification",
            "A custom host receives the same active data that callers can query");
        var accepted = tree.RequestAction(group.Node.Id, group.RuntimeId, UiAccessibilityAction.Invoke, wait: false);
        _ = Render(customHost);
        _ = Render(customHost);
        issued!.PerformAction();
        issued.Dismiss();
        var stale = tree.RequestAction(group.Node.Id, group.RuntimeId, UiAccessibilityAction.Invoke, wait: false);
        check(group.Node.DismissLabel == "Remove current notification" && group.Node.SupportsInvoke &&
            accepted == UiAccessibilityResult.Success && stale == UiAccessibilityResult.Unavailable && performed == 0 &&
            tree.CaptureSnapshot().Elements.Any(e => e.Node.Role == UiAccessibilityRole.Group && e.Node.Name == "Next notification"),
            "The accessible host surface dismisses a notification without a close button, and stale data cannot dismiss its replacement");
    }

    private sealed class InkProbe(float width, float height, UiTextBaselines baselines = default) : UiControlWidget
    {
        internal UiRect Bounds { get; private set; }
        protected override UiVector2 MeasureContent(UiControlContext context)
        {
            context.SetMeasuredTextBaselines(baselines);
            return new(width, height);
        }
        protected override void RenderControl(UiImmediateContext ui)
        {
            var size = new UiControlContext(ui).LayoutConstraints.Constrain(new(width, height));
            var origin = ui.AllocateLayoutBox(size);
            Bounds = new(origin.X, origin.Y, size.X, size.Y);
            new UiControlContext(ui).Frame(Bounds, ui.GetStyle().Text, default, 0, 0);
            ui.FinishLayoutBox(origin, size);
        }
    }
}

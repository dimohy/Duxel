using Duxel.Core;
using Duxel.Material3;

internal static class Material3TimeDialogTests
{
    internal static void Run(Action<bool, string> check)
    {
        Verify(check, vibrant: false);
        Verify(check, vibrant: true);
        VerifyLayout(check, vibrant: false);
        VerifyLayout(check, vibrant: true);
    }

    private static void Verify(Action<bool, string> check, bool vibrant)
    {
        var variant = vibrant ? "VibrantTimePickerDialog" : "TimePickerDialog";
        using var fixture = new PresentationReuseTests.Fixture(2, false, PresentationTestPlatform.Create(620, 550));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Light);
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        var open = new UiState<bool>(true);
        var mode = new UiState<int>(0);
        var time = new Material3TimePickerState(14, 25, is24Hour: true);
        var confirmCount = 0;
        var dismissRequests = 0;
        var acceptDismiss = false;
        var rtl = false;
        var background = default(UiColor);
        void Confirm()
        {
            if (time.IsInputValid)
            {
                confirmCount++;
                open.Value = false;
            }
        }
        void RequestDismiss()
        {
            dismissRequests++;
            if (acceptDismiss)
                open.Value = false;
        }
        var content = Dux.PageSwitch(mode,
            () => vibrant ? Material.TimeScroll(time, new Material3TimeScrollOptions(), "Wheel hours", "Wheel minutes")
                : Material.TimePicker(time, new Material3TimePickerOptions(Layout: Material3TimePickerLayout.Vertical),
                    "Clock hours", "Clock minutes"),
            () => Material.TimeInput(time, "Edit hours", "Edit minutes"));
        var toggle = vibrant
            ? Material.TimePickerScrollDisplayModeToggle(Material3TimePickerDisplayMode.Scroll, () => mode.Value = 1)
            : Material.TimePickerDisplayModeToggle(Material3TimePickerDisplayMode.Picker, () => mode.Value = 1);
        var cancel = Material.TextButton("Cancel time", () => open.Value = false);
        var apply = Material.TextButton("Apply time", Confirm);
        var options = new Material3TimePickerDialogOptions(MotionEnabled: false, Description: "Time picker help");
        using var dialog = vibrant
            ? Material.VibrantTimePickerDialog(variant, open.Binding, content, apply, cancel, toggle, options, RequestDismiss)
            : Material.TimePickerDialog(variant, open.Binding, content, apply, cancel, toggle,
                Material.TimePickerDialogTitle("Visible title"), options, RequestDismiss);
        void Draw(UiImmediateContext ui)
        {
            ui.EnableRootViewportContentLayout(contentPadding: 0);
            using var direction = ui.BeginFluentProvider(null,
                direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.LeftToRight);
            var context = new UiControlContext(ui);
            var colors = Material3Theme.Colors(context.Theme);
            background = vibrant ? colors.SurfaceContainer : colors.SurfaceContainerHigh ?? colors.SurfaceContainer;
            dialog.Render(ui);
        }
        byte[] Frame(UiInputState? next = null) => fixture.Capture(Draw, next);
        UiAccessibilityElement[] Nodes() => tree.CaptureSnapshot().Elements.ToArray();
        UiAccessibilityElement Find(string name, UiAccessibilityRole? role = null) => Nodes().Single(n =>
            n.Node.Name == name && (role is null || n.Node.Role == role));
        UiAccessibilityElement Surface() => Nodes().Single(n => n.Node.Role == UiAccessibilityRole.Dialog);
        void Send(string name, UiAccessibilityAction action, string? value = null, UiAccessibilityRole? role = null)
        {
            var element = Find(name, role);
            if (tree.RequestAction(element.Node.Id, element.RuntimeId, action, value, wait: false) != UiAccessibilityResult.Success)
                throw new InvalidOperationException($"Could not send {action} to {name}.");
            Frame();
            Frame();
        }
        const string modeButton = "Switch to text input";
        var pixels = Frame();
        var surface = Surface().Node;
        var frame = surface.Bounds;
        var sample = ((int)(frame.Y + 6) * 620 + (int)(frame.X + frame.Width / 2)) * 4;
        check(pixels[sample] == (byte)background.Rgba && pixels[sample + 1] == (byte)(background.Rgba >> 8)
            && pixels[sample + 2] == (byte)(background.Rgba >> 16), variant + " uses its own Material container color");
        check(surface.Name == variant && Nodes().Any(n => n.Node.Name == "Visible title") == !vibrant,
            variant + " publishes a modal dialog name with the expected visible title slot");
        var footer = Find(modeButton).Node.Bounds;
        var final = Find("Apply time").Node.Bounds;
        var secondary = Find("Cancel time").Node.Bounds;
        var padding = vibrant ? 12f : 24f;
        check(footer.X == frame.X + padding && final.X + final.Width == frame.X + frame.Width - padding
            && final.X - secondary.X - secondary.Width == 8 && footer.Y == final.Y,
            variant + " aligns the mode toggle, cancel and confirm to the Material footer");
        rtl = true;
        Frame();
        check(Find(modeButton).Node.Bounds.X > Find("Cancel time").Node.Bounds.X
            && Find("Cancel time").Node.Bounds.X > Find("Apply time").Node.Bounds.X,
            variant + " mirrors logical footer placement in RTL");
        rtl = false;
        Frame();
        if (!vibrant)
        {
            var minute = Nodes().Single(n => n.Node is { Role: UiAccessibilityRole.RadioButton, Name: "Clock minutes" });
            tree.RequestAction(minute.Node.Id, minute.RuntimeId, UiAccessibilityAction.Focus, wait: false);
            Frame();
            Frame(idle with { KeyEvents = [new(UiKey.Enter, true, 0)] });
            Frame(idle with { KeyEvents = [new(UiKey.Enter, false, 0)] });
            check(Find("25").Node.Focused, "Enter on the dialog minute selector focuses the current minute mark");
            Frame(idle with { KeyEvents = [new(UiKey.Tab, true, 0)] });
            check(Find(modeButton, UiAccessibilityRole.Button).Node.Focused,
                "Tab from a 24-hour dialog dial reaches the first footer action");
        }
        Send(modeButton, UiAccessibilityAction.Invoke, role: UiAccessibilityRole.Button);
        check(mode.Value == 1 && Find("Edit hours").Node.Value == "14" && Find("Edit minutes").Node.Value == "25",
            variant + " changes from the picker to text inputs with the same time");
        Send("Edit minutes", UiAccessibilityAction.SetValue, "89");
        Send("Apply time", UiAccessibilityAction.Invoke);
        check(confirmCount == 0 && open.Value && time.Minute == 25 && !time.IsInputValid,
            variant + " caller can keep the dialog open for an invalid draft");
        Send("Edit minutes", UiAccessibilityAction.SetValue, "34");
        Send("Apply time", UiAccessibilityAction.Invoke);
        check(confirmCount == 1 && !open.Value && time.Time == new TimeOnly(14, 34) && dismissRequests == 0,
            variant + " confirms the valid time without reporting an outside dismissal");
        open.Value = true;
        Frame();
        Send("Cancel time", UiAccessibilityAction.Invoke);
        check(!open.Value && dismissRequests == 0 && confirmCount == 1,
            variant + " cancel slot closes without invoking the confirm or outside callback");

        open.Value = true;
        mode.Value = 0;
        Frame();
        var escape = idle with { KeyEvents = [new(UiKey.Escape, true, 0)] };
        Frame(escape);
        check(dismissRequests == 1 && open.Value, variant + " Escape calls the caller's dismissal request and respects a veto");
        Frame(idle with { MousePosition = new(2, 2), LeftMouseDown = true, LeftMousePressed = true });
        acceptDismiss = true;
        Frame(idle with { MousePosition = new(2, 2), LeftMouseReleased = true });
        check(dismissRequests == 2 && !open.Value && Nodes().All(n => n.Node.Role != UiAccessibilityRole.Dialog),
            variant + " outside press and release dismiss the dialog when accepted");
        open.Value = true;
        Frame();
        Frame(idle with { KeyEvents = [new(UiKey.BrowserBack, true, KeyModifiers.None)] });
        check(dismissRequests == 3 && !open.Value && Nodes().All(n => n.Node.Role != UiAccessibilityRole.Dialog),
            variant + " treats the platform Back key as a dismissal request");
    }

    private static void VerifyLayout(Action<bool, string> check, bool vibrant)
    {
        const int width = 620, height = 550;
        var name = vibrant ? "Vibrant time dialog" : "Standard time dialog";
        using var fixture = new PresentationReuseTests.Fixture(2, false, PresentationTestPlatform.CreatePixelSized(width, height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Light);
        var open = new UiState<bool>(true);
        var fill = new UiColor(198, 84, 110);
        var behind = new UiColor(34, 62, 90);
        var content = new LayoutProbe(440, 200);
        var rtl = false;
        var bgInvocations = 0;
        using var background = Material.TextButton("Outside action", () => bgInvocations++);
        using var wide = Create(content, new(MaximumHeight: 420, MotionEnabled: false, ContainerColor: fill)
        {
            Corners = new(TopStart: new(Radius: 64), TopEnd: new(Radius: 0))
        }, () => { });
        UiWidget view = wide;
        byte[] Frame(UiInputState? input = null) => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 0);
            var context = new UiControlContext(ui);
            context.Frame(new(0, 0, width, height), behind, default, 0, 0);
            background.Render(ui);
            using var direction = ui.BeginFluentProvider(null,
                direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.LeftToRight);
            view.Render(ui);
        }, input);
        UiAccessibilityElement Find(string text, UiAccessibilityRole? role = null) => tree.CaptureSnapshot().Elements
            .Single(item => item.Node.Name == text && (role is null || item.Node.Role == role));
        UiRect Bounds(string text) => Find(text).Node.Bounds;
        static UiColor Pixel(byte[] pixels, float x, float y) => new(System.Buffers.Binary.BinaryPrimitives
            .ReadUInt32LittleEndian(pixels.AsSpan(((int)y * width + (int)x) * 4, 4)));
        var pixels = Frame();
        var surface = Find(name, UiAccessibilityRole.Dialog).Node.Bounds;
        var apply = Bounds("Apply a long time value");
        var top = vibrant ? 12 : 16;
        var gap = vibrant ? 24 : 4;
        var bottom = vibrant ? 12 : 8;
        var extra = surface.Height - top - 200 - gap - apply.Height - bottom;
        var applyY = vibrant ? content.Bounds.Y + 200 + gap : surface.Y + surface.Height - 24 - apply.Height;
        check(surface.Width == 488 && surface.Height == 420 && content.Bounds.X == surface.X + 24
            && content.Bounds.Y == surface.Y + top + extra / 2 && apply.Y == applyY,
            $"{name} landscape picker and footer use variant tokens (surface {surface}, picker {content.Bounds}, footer {apply})");
        check(Pixel(pixels, surface.X + 5, surface.Y + 5) != fill
            && Pixel(pixels, surface.X + surface.Width - 5, surface.Y + 5) == fill,
            name + " applies custom fill and the asymmetric logical start corner");
        rtl = true;
        pixels = Frame();
        check(Pixel(pixels, surface.X + 5, surface.Y + 5) == fill
            && Pixel(pixels, surface.X + surface.Width - 5, surface.Y + 5) != fill,
            name + " mirrors asymmetric dialog corners in RTL");
        rtl = false;

        open.Value = false;
        Frame();
        var dismissRequests = 0;
        var confirmations = 0;
        using var compact = Create(new LayoutProbe(200, 215), new(MaxWidth: 154, MaximumHeight: 210,
            DismissOnOutside: false, DismissOnEscape: false, MotionEnabled: false, ContainerColor: fill)
        {
            DismissOnBack = false,
            Polygon = new(vertices: [new(.2f, 0), new(.8f, 0), new(1, .18f), new(1, 1), new(0, 1), new(0, .18f)])
        }, () => dismissRequests++, () => { confirmations++; open.Value = false; });
        view = compact;
        open.Value = true;
        pixels = Frame();
        surface = Find(name, UiAccessibilityRole.Dialog).Node.Bounds;
        check(surface.Width == 154 && surface.Height == 210
            && Pixel(pixels, surface.X + 3, surface.Y + 4) != fill
            && Pixel(pixels, surface.X + surface.Width / 2, surface.Y + 4) == fill,
            name + " respects narrow and short viewport constraints and clips a custom polygon");
        var forced = new UiForcedColorPalette(new(4, 8, 16), new(230, 240, 250), new(110, 120, 130),
            new(10, 90, 180), new(250, 240, 230), new(30, 200, 220), new(20, 30, 40), new(210, 220, 230));
        fixture.Context.SetTheme(forced.Apply(Material3Theme.Light.Theme));
        pixels = Frame();
        check(Pixel(pixels, surface.X + surface.Width / 2, surface.Y + 4) == forced.Canvas,
            name + " prioritizes the system forced palette over a caller's custom fill");
        var idle = new UiInputState(new(-1, -1), false, false, false, false, false, false, 0, 0, [], [], default, default);
        Frame(idle with { KeyEvents = [new(UiKey.Escape, true, KeyModifiers.None), new(UiKey.BrowserBack, true, KeyModifiers.None)] });
        var outside = Bounds("Outside action");
        var point = new UiVector2(outside.X + outside.Width / 2, outside.Y + outside.Height / 2);
        Frame(idle with { MousePosition = point, LeftMouseDown = true, LeftMousePressed = true });
        Frame(idle with { MousePosition = point, LeftMouseReleased = true });
        check(open.Value && dismissRequests == 0 && bgInvocations == 0, name + " can disable outside, Escape and Back dismissal and blocks the underlying button");
        var inside = idle with { MousePosition = new(surface.X + surface.Width / 2, surface.Y + surface.Height / 2), MouseWheel = -40 };
        Frame(inside);
        Frame();
        var confirmButton = Find("Apply a long time value");
        var dismissButton = Bounds("Dismiss a long time value");
        var modeButton = Bounds("Switch input mode");
        var confirm = confirmButton.Node.Bounds;
        check(modeButton.Y < dismissButton.Y && dismissButton.Y < confirm.Y
            && confirm.Width > 0 && confirm.Y + confirm.Height <= surface.Y + surface.Height,
            name + " scrolls its stacked narrow footer into reach without dropping any action");
        var mouse = idle with { MousePosition = new(confirm.X + confirm.Width / 2, confirm.Y + confirm.Height / 2) };
        Frame(mouse with { LeftMousePressed = true, LeftMouseDown = true });
        Frame(mouse with { LeftMouseReleased = true });
        check(!open.Value && confirmations == 1, name + " can confirm with a pointer after scrolling the compact footer");

        UiWidget Create(UiWidget picker, Material3TimePickerDialogOptions options, Action dismissRequest, Action? applyAction = null)
        {
            var confirm = Material.TextButton("Apply a long time value", applyAction ?? (() => { }));
            var dismiss = Material.TextButton("Dismiss a long time value", () => open.Value = false);
            var toggle = Material.IconButton("Switch input mode", Material3Symbol.Keyboard, static () => { });
            return vibrant
                ? Material.VibrantTimePickerDialog(name, open.Binding, picker, confirm, dismiss, toggle, options, dismissRequest)
                : Material.TimePickerDialog(name, open.Binding, picker, confirm, dismiss, toggle, options: options,
                    onDismissRequest: dismissRequest);
        }
    }

    private sealed class LayoutProbe(float width, float height) : UiControlWidget
    {
        public UiRect Bounds { get; private set; }

        protected override UiVector2 MeasureContent(UiControlContext context) => context.ConstrainToLayout(new(width, height));

        protected override void RenderControl(UiImmediateContext ui)
        {
            var size = MeasureContent(new(ui));
            var origin = ui.AllocateLayoutBox(size);
            Bounds = new(origin.X, origin.Y, size.X, size.Y);
            ui.FinishLayoutBox(origin, size);
        }
    }
}

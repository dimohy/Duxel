using Duxel.Core;
using Duxel.Material3;

internal static class Material3WidgetTypographyTests
{
    private static readonly UiInputState Idle = new(new(-100, -100), false, false, false, false, false, false,
        0, 0, [], [], default, default);

    internal static void Run(Action<bool, string> check)
    {
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        context.SetDesign(Material3Theme.Light);
        ControlFontFixture.Configure(context);

        var options = new Material3ThemeOptions(Shapes: new(ExtraSmall: new(12, CutCorners: true)),
            Typography:
            [
                new(Material3TextStyle.LabelLarge, new(20, 28)),
                new(Material3TextStyle.LabelMedium, new(18, 26)),
                new(Material3TextStyle.LabelSmall, new(15, 20)),
                new(Material3TextStyle.TitleSmall, new(22, 29)),
                new(Material3TextStyle.BodyLarge, new(25, 32)),
                new(Material3TextStyle.BodyMedium, new(21, 28)),
                new(Material3TextStyle.HeadlineSmall, new(29, 36))
            ]);
        var probes = new List<(string Path, TypographyProbe Probe, float Font, float Line)>();
        TypographyProbe Probe(string scope, string name, float font, float line)
        {
            var probe = new TypographyProbe();
            probes.Add(($"{scope}/{name}", probe, font, line));
            return probe;
        }

        UiWidget Controls(string scope, bool themed)
        {
            var selected = new UiState<bool>(true);
            return Dux.Column(new UiFlexOptions(Spacing: 2),
                Material.Button("Button", NoAction, new Material3ButtonOptions { Content = Probe(scope, "button", themed ? 20 : 14, themed ? 28 : 20) }),
                Material.AssistChip("Chip", NoAction, new Material3ChipOptions { LabelContent = Probe(scope, "chip", themed ? 20 : 14, themed ? 28 : 20) }),
                Material.ListItem(Probe(scope, "list-headline", themed ? 25 : 16, themed ? 32 : 24),
                    Probe(scope, "list-supporting", themed ? 21 : 14, themed ? 28 : 20), trailing: Probe(scope, "list-trailing", themed ? 15 : 11, themed ? 20 : 16),
                    overlineContent: Probe(scope, "list-overline", themed ? 15 : 11, themed ? 20 : 16)),
                Material.Tab("Tab", selected.Binding, NoAction, textContent: Probe(scope, "tab", themed ? 22 : 14, themed ? 29 : 20)),
                Material.NavigationBarItem("Destination", selected.Binding, NoAction, Dux.SizedBox(width: 24, height: 24),
                    labelContent: Probe(scope, "navigation", themed ? 18 : 12, themed ? 26 : 16)),
                Material.Badge(Probe(scope, "badge", themed ? 15 : 11, themed ? 20 : 16)));
        }

        using var row = Dux.Row(new UiFlexOptions(Spacing: 8),
            Dux.SizedBox(Controls("base", false), width: 270),
            Dux.SizedBox(Material.MaterialTheme(Controls("theme", true), options), width: 270),
            Material.MaterialTheme(Probe("sibling", "plain", 16, 24)));
        Frame(row);

        foreach (var themed in new[] { false, true })
        {
            var scope = themed ? "theme" : "base";
            var expanded = new UiState<bool>(true);
            var item = Material.DropdownMenuItem("one", "Menu item") with
            {
                Slots = new(Label: Probe(scope, "menu", themed ? 20 : 14, themed ? 28 : 20))
            };
            var menu = Material.DropdownMenu("Menu", Material.Button("Open", NoAction), expanded.Binding, [item], _ => { });
            using var entry = themed ? Material.MaterialTheme(menu, options) : Material.MaterialTheme(menu);
            Frame(entry);
            Frame(entry);
        }

        var open = new UiState<bool>(true);
        using var dialog = Material.MaterialTheme(
            Material.AlertDialog("Dialog", open.Binding, Probe("theme", "dialog-action", 20, 28),
                titleContent: Probe("theme", "dialog-title", 29, 36), textContent: Probe("theme", "dialog-text", 21, 28)),
            options);
        Frame(dialog);
        Frame(dialog);

        foreach (var (path, probe, font, line) in probes)
        {
            check(probe.Measured.FontSize == font && probe.Measured.LineHeight == line &&
                probe.Painted.FontSize == font && probe.Painted.LineHeight == line,
                $"Android Material widget role: {path} ({probe.Measured.FontSize}/{probe.Measured.LineHeight};{probe.Painted.FontSize}/{probe.Painted.LineHeight})");
        }

        var shape = new TypographyProbe { CaptureMenuShape = true };
        using var themedShape = Material.MaterialTheme(shape, options);
        Frame(themedShape);
        check(shape.MenuShape is { CutCorners: true, Corners: { TopLeft: 12 } } && shape.ExplicitMenuShape is { CutCorners: false, Radius: 0 },
            "A dropdown uses the current ExtraSmall outline and retains an explicit rectangular outline");

        // The font rasterizer's ink or texture height must not become line
        // spacing. In particular, every slider adds one default text line.
        using var plainText = Material.Text("Threshold");
        using var plainSlider = Material.Slider("Threshold", new UiState<float>(.5f).Binding, 0, 1);
        using var plainButton = Material.Button("Preview", NoAction);
        UiVector2 plainSize = default, themedSize = default, restoredSize = default;
        using var empty = Dux.SizedBox();
        Frame(empty, ui =>
        {
            var limits = new UiBoxConstraints(0, 320, 0, 180);
            var label = plainText.MeasureConstrained(ui, limits);
            var slider = plainSlider.MeasureConstrained(ui, limits with { MaxHeight = float.PositiveInfinity });
            check(label.Y == 20 && slider.Y == 70, $"Default Material text uses the BodyMedium line height ({label.Y}, slider {slider.Y})");
            using var large = Material.Text("Compose", new UiTextDefaults(FontSize: 29, Weight: UiTextWeight.Bold));
            using var fixedLine = Material.Text("Compose", new UiTextDefaults(FontSize: 29, LineHeight: 36));
            var largeSize = large.MeasureConstrained(ui, limits);
            check(MathF.Abs(largeSize.Y - 29 * (20f / 14f)) < .01f,
                $"A custom size keeps the default line-height ratio without clipping descenders ({largeSize.Y})");
            check(fixedLine.MeasureConstrained(ui, limits).Y == 36, "An explicit line height still takes precedence");
            using (ui.BeginFluentProvider(new(shape.Theme)))
                check(plainText.MeasureConstrained(ui, limits).Y == 28, "Default Material text follows the theme's BodyMedium override");
            plainSize = plainButton.MeasureConstrained(ui, limits);
            using (ui.BeginFluentProvider(new(shape.Theme)))
                themedSize = plainButton.MeasureConstrained(ui, limits);
            restoredSize = plainButton.MeasureConstrained(ui, limits);
        });
        check(themedSize.X >= plainSize.X + 10 && restoredSize == plainSize,
            $"A retained string button remeasures under a new role and restores its original size ({plainSize.X}/{themedSize.X}/{restoredSize.X})");

        VerifyPrecisionPointerSizing(check);

        void Frame(UiWidget root, Action<UiImmediateContext>? before = null)
        {
            context.NewFrame(new(1f / 60, new(720, 640), new(1, 1)) { PrefersReducedMotion = true },
                Idle, new(0, 0, 720, 640), UiTextSettings.Default);
            context.Render(new ProbeScreen(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 12);
                before?.Invoke(ui);
                root.Render(ui);
            }));
            using var draw = context.GetDrawData();
        }
    }

    private static void VerifyPrecisionPointerSizing(Action<bool, string> check)
    {
        const int width = 620, height = 450;
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Light);
        var compact = new Material3ThemeOptions { PrecisionPointerSizing = true };
        var standard = new Material3ThemeOptions { PrecisionPointerSizing = false };
        var baseInk = new UiColor(184, 33, 33);
        var compactInk = new UiColor(32, 149, 73);
        var resetInk = new UiColor(28, 73, 187);
        var toggleInk = new UiColor(153, 39, 174);
        var clicks = 0;
        var selection = new UiState<bool>(false);
        var listMark = new TypographyProbe();
        UiWidget Button(string label, UiColor color) => Material.Button(label, () => clicks++,
            new Material3ButtonOptions { Colors = new(Container: color) });
        using var row = Dux.Row(new UiFlexOptions(Spacing: 8),
            Button("Standard", baseInk),
            Material.MaterialTheme(Material.MaterialExpressiveTheme(Dux.Column(new UiFlexOptions(Spacing: 8),
                Button("Pointer", compactInk),
                Material.MaterialTheme(Button("Standard inside pointer", resetInk), standard),
                Material.ToggleButton("Pointer toggle", selection.Binding,
                    new Material3ButtonOptions { Colors = new(Container: toggleInk) }),
                Material.ListItem(NoAction, "Pointer row", leading: listMark,
                    options: new Material3ListItemOptions { VerticalAlignment = Material3ListItemVerticalAlignment.Top }))), compact));

        UiDrawData Frame(IUiView root, UiInputState? input = null, UiInputDevices devices = UiInputDevices.None) => fixture.Build(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, height), ui.GetStyle().WindowBg, ui.WhiteTextureId);
            root.Render(ui);
        }, input ?? Idle, prefersReducedMotion: true, inputDevices: devices);
        UiAccessibilityNode Node(string name, UiAccessibilityRole role) => tree.CaptureSnapshot().Elements
            .Single(item => item.Node.Name == name && item.Node.Role == role).Node;
        static UiRect Face(UiDrawData draw, UiColor ink) => draw.DrawLists.Where(list => list.RectFilledPrimitives is not null)
            .SelectMany(list => list.RectFilledPrimitives!)
            .Single(primitive => primitive.Color == ink && primitive.CornerRadius > 0).Rect;

        using var sizing = Frame(row);
        var baseFace = Face(sizing, baseInk);
        var compactFace = Face(sizing, compactInk);
        var resetFace = Face(sizing, resetInk);
        var toggleFace = Face(sizing, toggleInk);
        check(baseFace.Height == 40 && compactFace.Height == 36 && resetFace.Height == 40 && toggleFace.Height == 40,
            $"Standard, inherited, reset and toggle face heights follow the pointer setting ({baseFace.Height}/{compactFace.Height}/{resetFace.Height}/{toggleFace.Height})");
        var pixels = fixture.Render(sizing);
        UiColor Pixel(float x, float y) => new(System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(
            pixels.AsSpan(((int)y * width + (int)x) * 4, 4)));
        var compactCenter = compactFace.X + compactFace.Width / 2;
        check(Pixel(compactCenter, compactFace.Y + 1) == compactInk && Pixel(compactCenter, compactFace.Y - 1) != compactInk,
            "Vulkan renders the compact face inside its larger accessible target");
        check(listMark.Bounds.Y - Node("Pointer row", UiAccessibilityRole.Button).Bounds.Y == 12,
            "An interactive list slot inherits the 12-DIP precision-pointer inset");
        var target = Node("Pointer", UiAccessibilityRole.Button).Bounds;
        check(target.Height == 48 && compactFace.Y - target.Y == 6,
            "The 36-DIP button keeps the 48-DIP touch target");
        var touch = Idle with { MousePosition = new(compactCenter, target.Y + 2), IsTouchContact = true };
        using (var press = Frame(row, touch with { LeftMouseDown = true, LeftMousePressed = true })) { }
        using (var release = Frame(row, touch with { LeftMouseReleased = true })) { }
        check(clicks == 1, "Touch in the blank target area activates the compact button once");

        var automatic = new Material3ThemeOptions { PointerSizing = Material3PointerSizing.Automatic };
        var adaptiveMenuOpen = new UiState<bool>(true);
        var iconInk = new UiColor(183, 43, 144);
        var adaptiveItem = Material.DropdownMenuItem("adaptive", "Adaptive menu item") with
        {
            Slots = new(Trailing: Material.DropdownMenuTrailingIcon(Material3Symbol.Check, new(Tint: iconInk)))
        };
        using var adaptive = Material.MaterialTheme(Material.MaterialExpressiveTheme(Dux.Column(new UiFlexOptions(Spacing: 8),
            Button("Adaptive button", compactInk),
            Material.DropdownMenu("Adaptive menu", Material.Button("Open adaptive menu", NoAction), adaptiveMenuOpen.Binding,
                [adaptiveItem], _ => { }))), automatic);
        using (var opened = Frame(adaptive)) { }
        foreach (var (devices, buttonHeight, iconSize) in new[]
        {
            (UiInputDevices.None, 40f, 20f),
            (UiInputDevices.Mouse, 40f, 20f),
            (UiInputDevices.Keyboard, 40f, 20f),
            (UiInputDevices.Mouse | UiInputDevices.Keyboard, 36f, 24f),
            (UiInputDevices.Mouse, 40f, 20f)
        })
        {
            using var draw = Frame(adaptive, devices: devices);
            var button = Face(draw, compactInk);
            var item = Node("Adaptive menu item", UiAccessibilityRole.MenuItem).Bounds;
            var iconClip = draw.DrawLists.Where(list => list.Vertices.Any(vertex => vertex.Color == iconInk))
                .SelectMany(list => list.Commands).Select(command => command.ClipRect)
                .Any(clip => MathF.Abs(clip.Width - iconSize) < .1f && MathF.Abs(clip.Height - iconSize) < .1f &&
                    clip.X >= item.X && clip.Y >= item.Y && clip.X + clip.Width <= item.X + item.Width &&
                    clip.Y + clip.Height <= item.Y + item.Height);
            var targetHeight = Node("Adaptive button", UiAccessibilityRole.Button).Bounds.Height;
            check(button.Height == buttonHeight && iconClip && targetHeight == 48,
                $"A retained automatic scope updates the button and open menu when device types change ({devices}, {button.Height}/{iconSize}/{targetHeight}, icon clip={iconClip})");
        }

        var open = new UiState<bool>(true);
        var title = new TypographyProbe();
        using var alert = Material.MaterialExpressiveTheme(Material.AlertDialog("Precision alert", open.Binding,
                Material.TextButton("Confirm", NoAction), titleContent: title, textContent: Material.Text("Body"),
                options: new(new(Width: 300, MotionEnabled: false))),
            new Material3ExpressiveOptions { PrecisionPointerSizing = true });
        using (var alertFrame = Frame(alert)) { }
        var alertBounds = Node("Precision alert", UiAccessibilityRole.AlertDialog).Bounds;
        check(title.Measured.FontSize == 20 && title.Painted.LineHeight == 26 &&
            title.Bounds.X - alertBounds.X == 20 && title.Bounds.Y - alertBounds.Y == 20,
            "An Expressive scope applies the compact alert title and 20-DIP inset");

        foreach (var rtl in new[] { false, true })
        {
            var label = new TypographyProbe();
            var leading = new TypographyProbe();
            var expanded = new UiState<bool>(true);
            var item = Material.DropdownMenuItem("example", "Example", new Material3MenuItemOptions(),
                trailingText: "Ctrl+E") with { Slots = new(Label: label, Leading: leading) };
            using var menu = Material.MaterialTheme(Material.DropdownMenu("Commands", Material.Button("Open", NoAction),
                expanded.Binding, [item], _ => { }), compact);
            if (rtl)
                ((UiThemeProvider)menu).Direction = UiFlowDirection.RightToLeft;
            using (var menuFrame = Frame(menu)) { }
            using (var menuFrame = Frame(menu)) { }
            var gap = rtl ? leading.Bounds.X - label.Bounds.X - label.Bounds.Width
                : label.Bounds.X - leading.Bounds.X - leading.Bounds.Width;
            check(MathF.Abs(gap - 12) < .1f,
                $"The dropdown keeps a 12-DIP gap between the icon and label (RTL={rtl}, gap={gap})");
        }
    }

    private static void NoAction() { }

    private sealed class TypographyProbe : UiControlWidget
    {
        internal UiTextDefaults Measured { get; private set; }
        internal UiTextDefaults Painted { get; private set; }
        internal bool CaptureMenuShape { get; init; }
        internal UiRoundedSurfaceStyle? MenuShape { get; private set; }
        internal UiRoundedSurfaceStyle? ExplicitMenuShape { get; private set; }
        internal UiTheme Theme { get; private set; }
        internal UiRect Bounds { get; private set; }

        protected override UiVector2 MeasureContent(UiControlContext context)
        {
            Measured = context.TextDefaults;
            return context.LayoutConstraints.Constrain(new(24, 14));
        }

        protected override void RenderControl(UiImmediateContext ui)
        {
            var context = new UiControlContext(ui);
            Painted = context.TextDefaults;
            if (CaptureMenuShape)
            {
                Theme = context.Theme;
                var bounds = new UiRect(0, 0, 180, 48);
                MenuShape = Material.ResolveMenuSurface(new(), context, bounds, false).Style;
                ExplicitMenuShape = Material.ResolveMenuSurface(new(CornerRadius: 0), context, bounds, false).Style;
            }
            var size = context.LayoutConstraints.Constrain(new(24, 14));
            var origin = ui.AllocateLayoutBox(size);
            Bounds = new(origin.X, origin.Y, size.X, size.Y);
            ui.FinishLayoutBox(origin, size);
        }
    }

    private sealed class ProbeScreen(Action<UiImmediateContext> render) : UiScreen
    {
        public override void Render(UiImmediateContext ui) => render(ui);
    }
}

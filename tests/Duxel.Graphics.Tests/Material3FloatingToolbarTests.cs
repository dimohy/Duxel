using System.Buffers.Binary;
using Duxel.Core;
using Duxel.Material3;

internal static class Material3FloatingToolbarTests
{
    internal static void Run(string output, Action<bool, string> check)
    {
        const int width = 640, height = 420;
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Light);
        var expanded = new UiState<bool>(true);
        var exploring = new UiState<bool>(false);
        var tool = new UiColor(186, 229, 222);
        var invocations = 0;
        var rtl = false;
        UiWidget Action(string name) => Material.IconButton(name, Material3Symbol.Check, () => invocations++);
        using var surface = Dux.Column(new UiFlexOptions(Spacing: 12, MainAxisSize: UiMainAxisSize.Min),
            Material.HorizontalFloatingToolbar("Side tools", [Action("Primary tool")], expanded.Binding,
                new(Leading: [Action("Leading tool")], Trailing: [Action("Trailing tool")], ContainerColor: tool,
                    TouchExploration: exploring.Binding)),
            Material.HorizontalFloatingToolbar("End FAB tools", [Action("Horizontal action")], expanded.Binding,
                new(FloatingActionButton: Material.FloatingActionButton("End FAB", Material3Symbol.Add, () => invocations++), Vibrant: true)),
            Dux.Row(new UiFlexOptions(Spacing: 16, MainAxisSize: UiMainAxisSize.Min),
                Material.VerticalFloatingToolbar("Vertical side tools", [Action("Middle action")], expanded.Binding,
                    new(Leading: [Action("Bottom tool")], Trailing: [Action("Top tool")])),
                Material.VerticalFloatingToolbar("Top FAB tools", [Action("Vertical action")], expanded.Binding,
                    new(FloatingActionButton: Material.FloatingActionButton("Top FAB", Material3Symbol.More, () => invocations++),
                        FabPosition: Material3FloatingToolbarFabPosition.Start))));
        UiWidget current = surface;
        void Draw(UiImmediateContext ui)
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, height), ui.GetStyle().WindowBg, ui.WhiteTextureId);
            using var direction = ui.BeginFluentProvider(null,
                direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.Inherit);
            current.Render(ui);
        }
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        byte[] Capture(float delta = .016f, bool reduce = false, UiInputState? input = null)
            => fixture.Capture(Draw, input ?? idle, prefersReducedMotion: reduce, deltaTime: delta);
        UiAccessibilityElement Find(string name) => tree.CaptureSnapshot().Elements.SingleOrDefault(item =>
            item.Node.Name == name && !item.Node.Offscreen && item.Node.Role is UiAccessibilityRole.Button or UiAccessibilityRole.Toolbar);
        UiRect Bounds(string name) => Find(name).Node.Bounds;
        bool Visible(string name) => Find(name).Node.Name is not null;
        bool Act(string name, UiAccessibilityAction action)
        {
            var node = Find(name);
            return node.Node.Name is not null &&
                tree.RequestAction(node.Node.Id, node.RuntimeId, action, wait: false) == UiAccessibilityResult.Success;
        }
        bool Parent(string name, string toolbar) => Find(name).Node.ParentId == Find(toolbar).Node.Id;
        static uint Pixel(byte[] image, int x, int y)
            => BinaryPrimitives.ReadUInt32LittleEndian(image.AsSpan((y * width + x) * 4, 4));

        var open = Capture();
        var openSides = Bounds("Side tools");
        var openFab = Bounds("End FAB");
        var openEnd = Bounds("End FAB tools");
        var openTop = Bounds("Top FAB tools");
        var initialLeading = Bounds("Leading tool");
        check(openSides.Height == 64 && openFab is { Width: 56, Height: 56 } &&
            openEnd.Height == 80 && openTop.Width == 80, "Expanded floating toolbar and FAB meet Material dimensions");
        check(initialLeading.X < Bounds("Primary tool").X && Bounds("Primary tool").X < Bounds("Trailing tool").X &&
            Bounds("Top tool").Y < Bounds("Middle action").Y && Bounds("Middle action").Y < Bounds("Bottom tool").Y &&
            Bounds("Top FAB").Y < Bounds("Vertical action").Y && Bounds("Horizontal action").X < openFab.X,
            "Horizontal and vertical floating toolbar action slots and FAB positions are ordered");
        check(Parent("Primary tool", "Side tools") && Parent("End FAB", "End FAB tools") &&
            Find("Vertical side tools").Node.Orientation == UiAccessibilityOrientation.Vertical &&
            Find("Side tools").Node.Expansion == UiAccessibilityExpansionState.Expanded,
            "Floating toolbars expose grouping, orientation and expanded state");
        check(Pixel(open, (int)(openSides.X + openSides.Width * .5f), (int)openSides.Y + 5) == tool.Rgba &&
            Pixel(open, (int)openFab.X + 12, (int)openFab.Y + 24) == Material3Theme.LightColors.TertiaryContainer?.Rgba,
            "A custom toolbar fill and the vibrant FAB palette paint the expected colors");
        fixture.WriteCapturePng(Path.Combine(output, "floating-toolbars-expanded.png"), open);

        check(Act("Leading tool", UiAccessibilityAction.Focus), "Can focus a floating toolbar action");
        Capture();
        check(Find("Leading tool").Node.Focused, "Accessibility focus enters the leading action");
        check(Act("Side tools", UiAccessibilityAction.Collapse), "Floating toolbar exposes a collapse action");
        Capture();
        Capture(.046f);
        check(!expanded.Value && !Visible("Leading tool") && !Visible("Trailing tool") && !Visible("Horizontal action") &&
            Visible("Primary tool") && Visible("End FAB") && Find("Primary tool").Node.Focused,
            "Exiting slots stop accepting input and focus moves to the remaining primary action");
        var inFlight = Bounds("End FAB").Width;
        Capture(.7f);
        var closed = Capture();
        var closedEnd = Bounds("End FAB tools");
        var parkedFab = Bounds("End FAB");
        check(inFlight is > 56 and < 80 && parkedFab is { Width: 80, Height: 80 } &&
            closedEnd.Width == openEnd.Width && closedEnd.Height == openEnd.Height &&
            Bounds("Top FAB tools").Width == openTop.Width && Bounds("Top FAB tools").Height == openTop.Height &&
            Bounds("Side tools").Width < openSides.Width && fixture.Context.State.NextScheduledFrameTimeSeconds is null,
            "FAB animates to 80 DIP, keeps both layout footprints and stops requesting frames");
        fixture.WriteCapturePng(Path.Combine(output, "floating-toolbars-collapsed.png"), closed);
        var middle = Bounds("Middle action");
        var middleInk = 0;
        for (var y = (int)(middle.Y + 12); y < middle.Y + middle.Height - 12; y++)
            for (var x = (int)(middle.X + 12); x < middle.X + middle.Width - 12; x++)
                if (Pixel(closed, x, y) == Material3Theme.LightColors.OnSurface.Rgba)
                    middleInk++;
        check(Visible("Middle action") && !Visible("Top tool") && !Visible("Bottom tool") && middleInk > 0,
            $"The vertical center action stays painted and accessible after both side slots close ({middleInk} ink pixels)");
        check(!Act("Horizontal action", UiAccessibilityAction.Invoke) && Act("End FAB", UiAccessibilityAction.Invoke),
            "Collapsed toolbar acts through the FAB only");
        Capture();
        check(invocations == 1, "Collapsed FAB is still operable");

        check(Act("Side tools", UiAccessibilityAction.Expand), "Floating toolbar exposes an expand action");
        Capture(reduce: true);
        rtl = true;
        Capture(reduce: true);
        check(expanded.Value && Bounds("Leading tool").X > Bounds("Primary tool").X &&
            Bounds("Trailing tool").X < Bounds("Primary tool").X && Bounds("End FAB").X < Bounds("Horizontal action").X &&
            Bounds("Top FAB").Y < Bounds("Vertical action").Y && Bounds("End FAB").Width == 56,
            "Reduced motion snaps open, RTL mirrors horizontal positions and vertical ordering is preserved");

        expanded.Value = false;
        exploring.Value = true;
        Capture(reduce: true);
        check(Visible("Leading tool"), "Touch exploration starts with the toolbar actions exposed");
        check(Act("Side tools", UiAccessibilityAction.Collapse), "Touch exploration offers an explicit collapse action");
        Capture(reduce: true);
        Capture(reduce: true);
        check(!Visible("Leading tool") && Visible("Primary tool"), "Explicit collapse is respected during touch exploration");

        using var narrow = Dux.SizedBox(Material.HorizontalFloatingToolbar("Scrollable toolbar",
            Enumerable.Range(1, 6).Select(i => Action($"Tool {i}")).ToArray(), expanded.Binding,
            new(FloatingActionButton: Material.FloatingActionButton("Scrollable FAB", Material3Symbol.Add, () => invocations++),
                ScrollableActions: true)), width: 192);
        current = narrow;
        expanded.Value = true;
        rtl = false;
        Capture(reduce: true);
        var pane = tree.CaptureSnapshot().Elements.SingleOrDefault(element => element.Node.Scroll is { HorizontallyScrollable: true });
        check(pane.Node.Scroll is { HorizontallyScrollable: true } && Visible("Tool 1") && !Visible("Tool 6"),
            "The constrained actions viewport clips its overflowing actions and exposes scrolling");
        if (pane.Node.Scroll is { HorizontallyScrollable: true })
            tree.RequestScroll(pane.Node.Id, pane.RuntimeId, UiAccessibilityScrollCommand.ByPercent(100, -1), wait: false);
        Capture(reduce: true);
        check(Visible("Tool 6") && !Visible("Tool 1") && Visible("Scrollable FAB"),
            "Scrolling the constrained toolbar reveals its last action while the FAB stays put");

        using var balanced = Dux.Column(new UiFlexOptions(Spacing: 8, MainAxisSize: UiMainAxisSize.Min),
            Material.HorizontalFloatingToolbar("Balanced row", [Material.FilledTonalButton("Apply filter", () => invocations++)],
                expanded.Binding, new(Leading: [Action("Optional action")])),
            Dux.Row(new UiFlexOptions(Spacing: 8, MainAxisSize: UiMainAxisSize.Min),
                Material.VerticalFloatingToolbar("Balanced column", [Material.OutlinedButton("Apply changes", () => invocations++)]),
                Material.HorizontalFloatingToolbar("Square icon row", [Material.FilledIconButton("Square icon", Material3Symbol.Check, () => invocations++)])),
            Material.HorizontalFloatingToolbar("Mixed row", [Action("Mixed icon"), Material.TextButton("Mixed text", () => invocations++)]));
        current = balanced;
        float RightGap(string toolbar, string action)
        {
            var bar = Bounds(toolbar);
            var button = Bounds(action);
            return bar.X + bar.Width - button.X - button.Width;
        }

        var balancedPixels = Capture(reduce: true);
        var vertical = Bounds("Balanced column");
        var verticalButton = Bounds("Apply changes");
        var square = Bounds("Square icon");
        check(RightGap("Balanced row", "Apply filter") == 8 &&
            vertical.Width - verticalButton.Width == 24 && verticalButton.X - vertical.X == 12 &&
            vertical.Height == 64 && Bounds("Square icon row").Width == 64 && square.Width == 48 &&
            Pixel(balancedPixels, (int)square.X + 2, (int)(square.Y + square.Height * .5f)) != Material3Theme.LightColors.Primary.Rgba &&
            Pixel(balancedPixels, (int)square.X + 6, (int)(square.Y + square.Height * .5f)) == Material3Theme.LightColors.Primary.Rgba,
            "Floated text actions use balanced physical insets and a square icon face preserves its 48 DIP hit target");

        float MixedSlack() => Bounds("Mixed row").Width - Bounds("Mixed icon").Width - Bounds("Mixed text").Width;
        var mixedLeftToRight = MixedSlack();
        rtl = true;
        Capture(reduce: true);
        var mixedRightToLeft = MixedSlack();
        var mirrored = Bounds("Mixed text").X < Bounds("Mixed icon").X;
        check(MathF.Abs(mixedLeftToRight - 16) < .01f && MathF.Abs(mixedRightToLeft - 24) < .01f && mirrored,
            $"Balanced padding uses the physical leading face of a mirrored group ({mixedLeftToRight:F2}/{mixedRightToLeft:F2}, mirrored={mirrored})");
        rtl = false;
        Capture(reduce: true);
        expanded.Value = false;
        Capture();
        Capture(.04f);
        var animatedGap = RightGap("Balanced row", "Apply filter");
        Capture(.6f);
        var collapsedPixels = Capture();
        var row = Bounds("Balanced row");
        var rowButton = Bounds("Apply filter");
        check(animatedGap is > 8 and < 12 && RightGap("Balanced row", "Apply filter") == 12 &&
            rowButton.X - row.X == 12 && rowButton.Height == 48 && !Visible("Optional action"),
            "Closing the last side slot animates four DIP of padding onto each physical horizontal side");
        fixture.WriteCapturePng(Path.Combine(output, "floating-toolbar-balanced-padding.png"), collapsedPixels);

        void Click(UiVector2 point)
        {
            Capture(reduce: true, input: idle with { MousePosition = point, LeftMousePressed = true, LeftMouseDown = true });
            Capture(reduce: true, input: idle with { MousePosition = point, LeftMouseReleased = true });
        }
        var previous = invocations;
        Click(new(rowButton.X - 2, rowButton.Y + rowButton.Height * .5f));
        check(invocations == previous, "Balanced padding remains outside the action hit target");
        Click(new(rowButton.X + 2, rowButton.Y + rowButton.Height * .5f));
        check(invocations == previous + 1, "The center action still reacts next to its added padding");

        using var narrowBalanced = Dux.SizedBox(Material.HorizontalFloatingToolbar("Narrow balanced row",
            [Material.TextButton("Short", () => invocations++)], expanded.Binding,
            new(Leading: [Action("Narrow optional action")])), width: 68);
        current = narrowBalanced;
        Capture(reduce: true);
        check(Bounds("Narrow balanced row").Width == 68 && Bounds("Short").Width <= 52 && Visible("Short"),
            "The toolbar bounds constrain the balanced action and its clip in a narrow layout");

        CheckElevation(fixture, output, check, width, height);
        CheckContentColors(output, check);
    }

    private static void CheckElevation(PresentationReuseTests.Fixture fixture, string output,
        Action<bool, string> check, int width, int height)
    {
        var expanded = new UiState<bool>(true);
        var background = new UiColor(255, 255, 255);
        var toolbarColor = new UiColor(165, 211, 214);
        UiWidget Icon(string label) => Material.IconButton(label, Material3Symbol.Check, () => { });
        using var shaped = Material.HorizontalFloatingToolbar("Asymmetric toolbar", [Icon("Center")], expanded.Binding,
            new(Leading: [Icon("Beginning")], ExpandedElevation: 12, CollapsedElevation: 0,
                ContainerColor: toolbarColor, Corners: new(TopStart: new(Radius: 28), BottomEnd: new(Radius: 14))));
        using var withFab = Material.VerticalFloatingToolbar("Toolbar with coordinated elevation", [Icon("Vertical tool")],
            expanded.Binding, new(FloatingActionButton: Material.FloatingActionButton("Vertical FAB", Material3Symbol.Add, () => { }),
                ExpandedElevation: 8, CollapsedElevation: 2, Timing: new(.25f, UiAnimationEasing.Linear)));
        UiWidget current = shaped;
        UiRasterTextureStatistics shadowStats = default;
        void Draw(UiImmediateContext ui)
        {
            ui.EnableRootViewportContentLayout(contentPadding: 32);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, height), background, ui.WhiteTextureId);
            current.Render(ui);
            shadowStats = ui.ShadowTextureStatistics;
        }
        UiDrawData Frame(float delta = .016f, bool reduce = false)
            => fixture.Build(Draw, null, prefersReducedMotion: reduce, deltaTime: delta);
        static IEnumerable<UiRectFilledPrimitive> Shadows(UiDrawData frame)
            => frame.DrawLists.SelectMany(list => list.Commands
                .Where(command => command.PrimitiveDrawMode == (uint)UiRectGeometryVariant.SoftShadow)
                .Select(command => list.RectFilledPrimitives![(int)command.IndexOffset]));
        uint PixelAt(byte[] frame, int x, int y)
            => BinaryPrimitives.ReadUInt32LittleEndian(frame.AsSpan((y * width + x) * 4, 4));

        using var initial = Frame();
        var opened = Shadows(initial).SingleOrDefault();
        var initialUploads = shadowStats.Uploads;
        var image = fixture.Render(initial);
        check(opened is { BorderThickness: 18, CornerRadius: 28 } &&
            PixelAt(image, (int)opened.Rect.X + 4, (int)opened.Rect.Y + 4) != toolbarColor.Rgba &&
            PixelAt(image, (int)opened.Rect.X + 4, (int)opened.Rect.Y + 4) != background.Rgba &&
            PixelAt(image, (int)(opened.Rect.X + opened.Rect.Width) - 4, (int)opened.Rect.Y + 4) == toolbarColor.Rgba,
            "Vulkan paints an asymmetric outline and its shadow with a curved and a square corner");

        expanded.Value = false;
        using (var start = Frame())
            check(Shadows(start).SingleOrDefault().BorderThickness == 18, "Toolbar shadow starts from the displayed elevation on collapse");
        using (var middle = Frame(.04f))
        {
            check(Shadows(middle).SingleOrDefault().BorderThickness is > 0 and < 18 &&
                fixture.Context.State.NextScheduledFrameTimeSeconds.HasValue && shadowStats.Uploads == initialUploads,
                "Custom toolbar shadow animates without uploading a new texture");
            fixture.WriteCapturePng(Path.Combine(output, "floating-toolbar-shadow-in-flight.png"), fixture.Render(middle));
        }
        using (var settled = Frame(.8f))
            check(!Shadows(settled).Any() && fixture.Context.State.NextScheduledFrameTimeSeconds is null,
                "A toolbar with zero resting elevation stops drawing its shadow and scheduling frames");
        expanded.Value = true;
        using (var snapped = Frame(reduce: true))
            check(Shadows(snapped).SingleOrDefault().BorderThickness == 18,
                "Reduced motion immediately restores the expanded toolbar elevation");

        current = withFab;
        using (Frame()) { }
        expanded.Value = false;
        using (Frame()) { }
        using var linked = Frame(.125f);
        var toolbar = Shadows(linked).SingleOrDefault(shadow => shadow.Rect.Width == 64);
        var fabShadow = Shadows(linked).SingleOrDefault(shadow => shadow.Rect.Width > 64);
        var expectedElevation = float.Lerp(2, 8, (80 - fabShadow.Rect.Width) / 24);
        check(fabShadow.Rect.Width is > 56 and < 80 && MathF.Abs(toolbar.BorderThickness - expectedElevation * 1.5f) < .01f,
            "The vertical FAB layout and its separate toolbar shadow share the same animated progress");
    }

    private static void CheckContentColors(string output, Action<bool, string> check)
    {
        const int width = 720, height = 560;
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        var expanded = new UiState<bool>(true);
        var selected = new UiState<bool>(false);
        var surface = new UiColor(25, 72, 64);
        var ink = new UiColor(238, 246, 189);
        var explicitText = new UiColor(240, 127, 159);
        var explicitIcon = (UiIcon)Material.Icon(Material3Symbol.Close);
        explicitIcon.Color = explicitText;
        const Material3Symbol mark = Material3Symbol.Check;
        UiWidget Icon(string label) => Material.IconButton(label, mark, () => { });
        using var toolbars = Dux.Column(new UiFlexOptions(Spacing: 8, MainAxisSize: UiMainAxisSize.Min),
            Material.HorizontalFloatingToolbar("Standard colors", [Icon("Standard action")], expanded.Binding,
                new(Leading: [Icon("Standard leading")], Trailing: [Icon("Standard trailing")])),
            Material.HorizontalFloatingToolbar("Vibrant colors",
                [Icon("Vibrant action"), Material.Text("Vibrant text")], expanded.Binding,
                new(Vibrant: true, FloatingActionButton: Material.FloatingActionButton("Vibrant add", mark, () => { }))),
            Material.HorizontalFloatingToolbar("Explicit colors",
                [Icon("Plain action"), Material.OutlinedIconButton("Outlined action", mark, () => { }),
                 Material.IconToggleButton("Plain toggle", mark, selected.Binding),
                 Material.OutlinedIconToggleButton("Outlined toggle", mark, selected.Binding),
                 Material.FilledIconToggleButton("Filled toggle", mark, selected.Binding),
                 Material.FilledTonalIconToggleButton("Tonal toggle", mark, selected.Binding),
                 Material.TextButton("Text action", () => { }), Material.Text("Inherited label"),
                 Material.ProvideTextStyle(Material.Text("Explicit label"), new UiTextDefaults(Color: explicitText))],
                expanded.Binding, new(ContainerColor: surface, ContentColor: ink)),
            Material.HorizontalFloatingToolbar("FAB custom container",
                [Icon("Separate action")], expanded.Binding,
                new(FabContainerColor: surface, FloatingActionButton: Material.FloatingActionButton("Custom add", mark, () => { }))),
            Material.HorizontalFloatingToolbar("Custom container", [explicitIcon, Icon("Tint fallback")], expanded.Binding,
                new(ContainerColor: Material3Theme.LightColors.PrimaryContainer)));

        var disabled = false;
        byte[] Frame() => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, height), ui.GetStyle().WindowBg, ui.WhiteTextureId);
            ui.BeginDisabled(disabled);
            try { toolbars.Render(ui); }
            finally { ui.EndDisabled(); }
        }, null, prefersReducedMotion: true);
        UiRect Bounds(string name) => tree.CaptureSnapshot().Elements
            .SingleOrDefault(item => !item.Node.Offscreen && item.Node.Name == name).Node.Bounds;
        uint PixelAt(byte[] pixels, int x, int y) =>
            BinaryPrimitives.ReadUInt32LittleEndian(pixels.AsSpan((y * width + x) * 4, 4));
        bool Paints(byte[] pixels, string name, UiColor color, int tolerance = 0)
        {
            var bounds = Bounds(name);
            for (var y = Math.Max(0, (int)bounds.Y); y < Math.Min(height, bounds.Y + bounds.Height); y++)
                for (var x = Math.Max(0, (int)bounds.X); x < Math.Min(width, bounds.X + bounds.Width); x++)
                {
                    var actual = PixelAt(pixels, x, y);
                    if (Math.Abs((int)(actual & 255) - (int)(color.Rgba & 255)) <= tolerance &&
                        Math.Abs((int)((actual >> 8) & 255) - (int)((color.Rgba >> 8) & 255)) <= tolerance &&
                        Math.Abs((int)((actual >> 16) & 255) - (int)((color.Rgba >> 16) & 255)) <= tolerance)
                        return true;
                }
            return false;
        }
        uint Face(byte[] pixels, string name)
        {
            var bounds = Bounds(name);
            return PixelAt(pixels, (int)bounds.X + 8, (int)(bounds.Y + bounds.Height * .5f));
        }

        foreach (var dark in new[] { false, true })
        {
            var colors = dark ? Material3Theme.DarkColors : Material3Theme.LightColors;
            fixture.Context.SetDesign(dark ? Material3Theme.Dark : Material3Theme.Light);
            selected.Value = false;
            var frame = Frame();
            check(Paints(frame, "Standard action", colors.OnSurface) && Paints(frame, "Standard leading", colors.OnSurface)
                && Paints(frame, "Standard trailing", colors.OnSurface) &&
                Paints(frame, "Vibrant action", colors.OnPrimaryContainer) && Paints(frame, "Vibrant text", colors.OnPrimaryContainer, 2),
                $"Toolbar tokens reach ordinary icons and text in every slot (dark={dark})");
            check(Paints(frame, "Vibrant add", colors.OnTertiaryContainer ?? colors.OnPrimaryContainer) &&
                Face(frame, "Vibrant add") == colors.TertiaryContainer?.Rgba &&
                Paints(frame, "Custom add", colors.OnPrimaryContainer) && Face(frame, "Custom add") == surface.Rgba,
                $"A FAB uses its own palette when the toolbar or only the FAB container changes color (dark={dark})");
            check(Paints(frame, "Plain action", ink) && Paints(frame, "Outlined action", ink) &&
                Paints(frame, "Plain toggle", ink) && Paints(frame, "Outlined toggle", ink) &&
                Paints(frame, "Inherited label", ink, 2) && Paints(frame, "Explicit label", explicitText, 2) &&
                Paints(frame, "Text action", colors.Primary, 2),
                $"Explicit toolbar ink reaches undecorated actions while text overrides and button tokens take precedence (dark={dark})");
            check(Paints(frame, "Custom container", explicitText) && Paints(frame, "Tint fallback", colors.OnSurface),
                $"An explicit icon tint wins and a custom background preserves the standard toolbar foreground (dark={dark})");
            check(Face(frame, "Filled toggle") == colors.SurfaceContainer.Rgba &&
                Face(frame, "Tonal toggle") == colors.SecondaryContainer?.Rgba &&
                Paints(frame, "Filled toggle", colors.OnSurfaceVariant ?? colors.OnSurface),
                $"Unselected filled icon toggles use their AndroidX container and ink roles (dark={dark})");

            selected.Value = true;
            frame = Frame();
            check(Face(frame, "Plain toggle") == surface.Rgba && Paints(frame, "Plain toggle", colors.Primary) &&
                Face(frame, "Outlined toggle") == colors.InverseSurface?.Rgba &&
                Paints(frame, "Outlined toggle", colors.InverseOnSurface ?? colors.Surface) &&
                Face(frame, "Filled toggle") == colors.Primary.Rgba &&
                Face(frame, "Tonal toggle") == colors.Secondary?.Rgba,
                $"Selected icon toggles use their own AndroidX tokens even inside a custom toolbar (dark={dark})");
            fixture.WriteCapturePng(Path.Combine(output, $"floating-toolbar-colors-{(dark ? "dark" : "light")}.png"), frame);
        }

        disabled = true;
        var muted = Frame();
        var expected = Material3Theme.Blend(surface, ink, .38f);
        check(Paints(muted, "Plain action", expected, 3) && Paints(muted, "Plain toggle", expected, 3),
            "Disabled icon actions use the toolbar foreground with the Material disabled opacity");
    }
}

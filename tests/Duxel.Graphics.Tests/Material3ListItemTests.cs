using System.Buffers.Binary;
using Duxel.Core;
using Duxel.Material3;

internal static class Material3ListItemTests
{
    private const int Width = 640;
    private const int Height = 280;
    private static readonly UiInputState Idle = new(new(-100, -100), false, false, false, false,
        false, false, 0, 0, [], [], default, default);

    internal static void Run(string output, Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(Width, Height));
        using var tree = new UiAccessibilityTree();
        var longPressEvents = new List<string>();
        tree.AutomationEvent += notification =>
        {
            if (notification.Kind == UiAccessibilityEventKind.LongPressed)
                longPressEvents.Add(notification.Element.Node.Name);
        };
        fixture.Context.SetAccessibilityTree(tree);
        UiWidget? active = null;
        var rtl = false;

        void Draw(UiImmediateContext ui)
        {
            ui.EnableRootViewportContentLayout(contentPadding: 8);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, Width, Height), ui.GetStyle().WindowBg, ui.WhiteTextureId);
            using var direction = ui.BeginFluentProvider(null,
                direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.Inherit);
            active!.Render(ui);
        }

        UiAccessibilityElement Find(string text, UiAccessibilityRole role) => tree.CaptureSnapshot().Elements
            .Single(item => item.Node.Name == text && item.Node.Role == role);

        void Frame(UiInputState? input = null)
        {
            using var frame = fixture.Build(Draw, input ?? Idle);
        }

        void Click(UiVector2 point)
        {
            Frame(Pointer(point, down: true, press: true));
            Frame(Pointer(point, release: true));
        }

        void Invoke(UiAccessibilityElement item, UiAccessibilityAction action)
        {
            var requested = tree.RequestAction(item.Node.Id, item.RuntimeId, action, wait: false);
            if (requested != UiAccessibilityResult.Success)
                throw new InvalidOperationException($"Request {action} for {item.Node.Name} returned {requested}.");
            Frame();
        }

        foreach (var dark in new[] { false, true })
        {
            fixture.Context.SetDesign(dark ? Material3Theme.Dark : Material3Theme.Light);
            CheckActions(dark);
            CheckGroup(dark);
        }
        CheckStateStyles();
        CheckThemeShapes();
        CheckAndroidStateColors();
        CheckAdaptiveLayout();
        CheckWidgetSlots();
        CheckSupportingBaselinesAndTargets();
        CheckElevation();
        CheckSlotTargets();
        CheckStackAndWrapElevation();
        CheckDirectContactTargets();
        CheckTouchFeedback();

        void CheckAndroidStateColors()
        {
            const string label = "List color probe";
            foreach (var dark in new[] { false, true })
            foreach (var segmented in new[] { false, true })
            {
                fixture.Context.SetDesign(dark ? Material3Theme.Dark : Material3Theme.Light);
                var colors = dark ? Material3Theme.DarkColors : Material3Theme.LightColors;
                foreach (var (name, enabled, selected, dragged) in new[]
                {
                    ("rest", true, false, false), ("selected", true, true, false),
                    ("disabled", false, false, false), ("disabled-selected", false, true, false),
                    ("dragged", true, false, true), ("selected-dragged", true, true, true)
                })
                {
                    var headline = new Material3PaletteProbe();
                    var leading = new Material3PaletteProbe();
                    var trailing = new Material3PaletteProbe();
                    var overline = new Material3PaletteProbe();
                    var supporting = new Material3PaletteProbe();
                    var source = new UiInteractionSource();
                    var binding = new UiState<bool>(selected);
                    var options = new Material3ListItemOptions(ReducedMotion: true) { Elevation = new(Dragged: 0) };
                    using var row = segmented
                        ? Material.SegmentedListItem(binding.Binding, headline, label, supporting, leading, trailing, overline,
                            enabled, options, interactionSource: source)
                        : Material.ListItem(binding.Binding, headline, label, supporting, leading, trailing, overline,
                            enabled, options, interactionSource: source);
                    using var drag = dragged ? source.Begin(UiInteraction.Drag) : null;
                    active = row;
                    Frame();
                    using var paint = fixture.Build(Draw, Idle);
                    var bounds = Find(label, UiAccessibilityRole.Checkbox).Node.Bounds;
                    var fill = Material3PaletteProbe.OpaqueFill(paint, bounds);
                    var expectedFill = dragged ? colors.TertiaryContainer!.Value
                        : enabled && selected ? colors.SecondaryContainer!.Value : colors.Surface;
                    var expectedHeadline = !enabled ? Material3Theme.WithOpacity(colors.OnSurface, .38f)
                        : dragged ? colors.OnTertiaryContainer!.Value
                        : selected ? colors.OnSecondaryContainer!.Value : colors.OnSurface;
                    var expectedSlot = enabled && !selected && !dragged ? colors.OnSurfaceVariant!.Value : expectedHeadline;
                    var slots = new[] { leading.Color, trailing.Color, overline.Color, supporting.Color };
                    var kind = segmented ? "segmented" : "list";
                    var scheme = dark ? "dark" : "light";
                    var actual = Material3PaletteProbe.Describe(fill, headline.Color, leading.Color, trailing.Color, overline.Color, supporting.Color);
                    check(fill == expectedFill && headline.Color == expectedHeadline && slots.All(ink => ink == expectedSlot),
                        $"Android list colors {scheme}/{kind}-{name} {actual}");
                }
            }
        }

        void CheckThemeShapes()
        {
            fixture.Context.SetDesign(Material3Theme.Light);
            var inner = new Material3SurfaceCorners(new(14), new(10), new(6), new(4));
            var outer = new Material3SurfaceCorners(new(32), new(28), new(24), new(20));
            var theme = new Material3ThemeOptions(Shapes: new(ExtraSmall: new(Corners: inner, CutCorners: true),
                Medium: new(21, CutCorners: true), Large: new(Corners: outer)));
            var binding = new UiState<bool>(false);
            var source = new UiInteractionSource();
            const string label = "Theme row";
            var options = new Material3ListItemOptions(ContainerColor: new(50, 110, 156), ReducedMotion: true)
            {
                Elevation = new(Dragged: 0)
            };

            void Compare(Material3ListItemPosition? position, Material3ListItemShapes shapes)
            {
                var config = options with { Position = position ?? Material3ListItemPosition.Single };
                UiWidget Row(Material3ListItemOptions itemOptions) => position.HasValue
                    ? Material.SegmentedListItem(binding.Binding, () => { }, label, options: itemOptions, interactionSource: source)
                    : Material.ListItem(binding.Binding, () => { }, label, options: itemOptions, interactionSource: source);
                using var themed = Material.MaterialTheme(Row(config), theme);
                using var explicitOutline = Row(config with { Shapes = shapes });
                foreach (var mirrored in new[] { false, true })
                {
                    rtl = mirrored;
                    active = themed;
                    fixture.Capture(Draw, Idle);
                    var actual = fixture.Capture(Draw, Idle);
                    active = explicitOutline;
                    fixture.Capture(Draw, Idle);
                    var expected = fixture.Capture(Draw, Idle);
                    check(actual.AsSpan().SequenceEqual(expected),
                        $"Theme list silhouette matches the pinned reference (position={position}, state={source.Active}, selected={binding.Value}, RTL={rtl})");
                }
                rtl = false;
            }

            Compare(null, new(Resting: new(Corners: inner, CutCorners: true)));
            Compare(Material3ListItemPosition.Single, new(Resting: new(Corners: outer, CutCorners: true)));
            Compare(Material3ListItemPosition.First, new(Resting: new(Corners: inner with
                { TopStart = outer.TopStart, TopEnd = outer.TopEnd }, CutCorners: true)));
            Compare(Material3ListItemPosition.Middle, new(Resting: new(Corners: inner, CutCorners: true)));
            Compare(Material3ListItemPosition.Last, new(Resting: new(Corners: inner with
                { BottomStart = outer.BottomStart, BottomEnd = outer.BottomEnd }, CutCorners: true)));
            var large = new Material3ListItemShape(Corners: outer);
            using (source.Begin(UiInteraction.Hover))
                Compare(null, new(Hovered: new(21, CutCorners: true)));
            using (source.Begin(UiInteraction.Focus))
                Compare(null, new(Focused: large));
            using (source.Begin(UiInteraction.Drag))
                Compare(null, new(Dragged: large));
            using (source.Begin(UiInteraction.Press))
                Compare(null, new(Pressed: large));
            binding.Value = true;
            Compare(null, new(Selected: large));

            using var overrides = Material.MaterialTheme(Material.ListItem(() => { }, label,
                options: options with { CornerRadius = 0 }), theme);
            active = overrides;
            var pixels = fixture.Capture(Draw, Idle);
            var bounds = Find(label, UiAccessibilityRole.Button).Node.Bounds;
            check(Pixel(pixels, (int)bounds.X + 2, (int)bounds.Y + 2) == options.ContainerColor!.Value.Rgba,
                "A list's explicit square outline takes precedence over the theme's cut corners");

            var clicks = 0;
            using var touch = Material.MaterialTheme(Material.ListItem(() => clicks++, label, options: options), theme);
            active = touch;
            Frame();
            bounds = Find(label, UiAccessibilityRole.Button).Node.Bounds;
            void Tap(UiVector2 point)
            {
                Frame(Pointer(point, down: true, press: true) with { IsTouchContact = true });
                Frame(Pointer(point, release: true) with { IsTouchContact = true });
            }
            Tap(new(bounds.X + 2, bounds.Y + 2));
            var cornerClicks = clicks;
            Tap(Center(bounds));
            check(cornerClicks == 0 && clicks == 1, "A Material list rejects touch within its cut corner and accepts the center");
        }

        void CheckTouchFeedback()
        {
            fixture.Context.SetDesign(Material3Theme.Light);
            rtl = false;
            foreach (var segmented in new[] { false, true })
            {
                const string label = "Touched document";
                var clicks = 0;
                var toggle = new UiState<bool>(false);
                var shape = new Material3ListItemShape(CornerRadius: 20, CutCorners: segmented);
                var options = new Material3ListItemOptions(ContainerColor: new(242, 242, 242))
                {
                    Shapes = new(Resting: shape, Pressed: shape)
                };
                using var row = segmented
                    ? Material.SegmentedListItem(toggle.Binding, label, options: options)
                    : Material.ListItem(() => clicks++, label, options: options);
                active = row;
                var rest = fixture.Capture(Draw, Idle);
                var bounds = Find(label, segmented ? UiAccessibilityRole.Checkbox : UiAccessibilityRole.Button).Node.Bounds;
                var point = new UiVector2(bounds.X + bounds.Width - 35, Center(bounds).Y);
                var touch = Pointer(point, down: true) with { IsTouchContact = true };
                using (fixture.Build(Draw, touch with { LeftMousePressed = true })) { }
                using (var pressed = fixture.Build(Draw, touch, deltaTime: .4f))
                {
                    var waves = Material3RippleRenderingTests.PatternedWaves(pressed);
                    var pixels = fixture.Render(pressed);
                    var cornerX = (int)bounds.X + 1;
                    var cornerY = (int)bounds.Y + 1;
                    check(waves is [var wave] && Math.Abs(wave[0].Rect.X + wave[1].Rect.X - point.X) < .1f &&
                        Pixel(rest, cornerX, cornerY) == Pixel(pixels, cornerX, cornerY) &&
                        Pixel(rest, (int)point.X, (int)point.Y) != Pixel(pixels, (int)point.X, (int)point.Y),
                        $"The patterned list ripple uses the contact position and respects the row outline (segmented={segmented})");
                    fixture.WriteCapturePng(Path.Combine(output, segmented ? "touch-segmented-list-item.png" : "touch-list-item.png"), pixels);
                }
                using (var released = fixture.Build(Draw, touch with { LeftMouseDown = false, LeftMouseReleased = true }))
                    check((segmented ? toggle.Value : clicks == 1) &&
                        Material3RippleRenderingTests.PatternedWaves(released).Length == 1,
                        $"The row activates once and releases its patterned touch ripple (segmented={segmented})");
                using (var settled = fixture.Build(Draw, Idle, deltaTime: .9f))
                    check(Material3RippleRenderingTests.PatternedWaves(settled).Length == 0,
                        $"The list row stops drawing the expired touch ripple (segmented={segmented})");
            }
        }

        void CheckDirectContactTargets()
        {
            const string rowName = "Contact row";
            const string firstName = "First slot action";
            const string secondName = "Second slot action";
            const string trailingName = "End slot action";
            var rowCalls = 0;
            var firstCalls = 0;
            var secondCalls = 0;
            var trailingCalls = 0;
            var small = new Material3IconButtonOptions(Size: Material3ButtonSize.ExtraSmall);
            using var row = Material.ListItem(() => rowCalls++, rowName,
                leading: Dux.Row(new(Spacing: 4, MainAxisSize: UiMainAxisSize.Min) { MirrorInRightToLeft = true },
                    Material.IconButton(firstName, Material3Symbol.Check, () => firstCalls++, small),
                    Material.IconButton(secondName, Material3Symbol.Add, () => secondCalls++, small)),
                trailing: Material.IconButton(trailingName, Material3Symbol.More, () => trailingCalls++, small));
            active = row;
            Frame();
            var first = Find(firstName, UiAccessibilityRole.Button).Node.Bounds;
            var second = Find(secondName, UiAccessibilityRole.Button).Node.Bounds;
            var outside = new UiVector2(first.X - 4, Center(first).Y);
            Click(outside);
            check(rowCalls == 1 && firstCalls == 0, "Mouse clicks in the row padding stay with the row");
            Touch(outside);
            check(rowCalls == 1 && firstCalls == 1 && Find(firstName, UiAccessibilityRole.Button).Node.Bounds == first,
                "Direct contact reaches the compact button outside its layout without expanding its accessibility bounds");
            Touch(new(second.X - 1, Center(second).Y), coalesced: true);
            check(rowCalls == 1 && firstCalls == 1 && secondCalls == 1,
                "A coalesced touch in the shared gap selects the nearer button once");
            Touch(new(second.X + 1, Center(second).Y));
            Touch(new(first.X - 9, Center(first).Y));
            check(rowCalls == 2 && firstCalls == 1 && secondCalls == 2,
                "An exact neighbor hit wins and a contact beyond the minimum target stays with the row");
            rtl = true;
            Frame();
            var trailing = Find(trailingName, UiAccessibilityRole.Button).Node.Bounds;
            Touch(new(trailing.X - 4, Center(trailing).Y));
            check(trailingCalls == 1 && rowCalls == 2, "The end slot reaches the logical outside padding in RTL");
            rtl = false;

            using var mixed = Material.ListItem(() => rowCalls++, "Mixed-height contact row",
                leading: Dux.Row(new(Spacing: 4, MainAxisSize: UiMainAxisSize.Min, CrossAxisAlignment: UiCrossAxisAlignment.Center),
                    Material.IconButton("Short action", Material3Symbol.Check, () => firstCalls++, small),
                    Material.IconButton("Tall action", Material3Symbol.Add, () => secondCalls++)));
            active = mixed;
            Frame();
            var shortBounds = Find("Short action", UiAccessibilityRole.Button).Node.Bounds;
            var tallBounds = Find("Tall action", UiAccessibilityRole.Button).Node.Bounds;
            var closerByDistance = new UiVector2(shortBounds.X + shortBounds.Width + 1, tallBounds.Y + 1);
            var nearerShort = new UiVector2(closerByDistance.X, shortBounds.Y + 4);
            var exactShort = new UiVector2(shortBounds.X + shortBounds.Width - 1, shortBounds.Y + 4);
            Touch(closerByDistance, coalesced: true);
            check(shortBounds.Height == 32 && tallBounds.Height == 40 && secondCalls == 3 && firstCalls == 1 && rowCalls == 2,
                "A touch on the short side of the gap reaches the tall button when its actual bounds are closer");
            Frame(Pointer(closerByDistance, down: true, press: true) with { IsTouchContact = true });
            Frame(Pointer(nearerShort, release: true) with { IsTouchContact = true });
            check(secondCalls == 4 && firstCalls == 1 && rowCalls == 2,
                "The contact stays with the first target when a neighbor becomes closer within the captured target");
            Frame(Pointer(closerByDistance, down: true, press: true) with { IsTouchContact = true });
            Frame(Pointer(exactShort, release: true) with { IsTouchContact = true });
            check(secondCalls == 4 && firstCalls == 1 && rowCalls == 2,
                "Releasing outside the captured target cancels the tap without activating a neighbor");
            Touch(exactShort);
            check(secondCalls == 4 && firstCalls == 2 && rowCalls == 2, "A new exact hit reaches the shorter button");

            void Touch(UiVector2 position, bool coalesced = false)
            {
                if (!coalesced)
                    Frame(Pointer(position, down: true, press: true) with { IsTouchContact = true });
                Frame(Pointer(position, press: coalesced, release: true) with { IsTouchContact = true });
            }
        }

        void CheckSlotTargets()
        {
            fixture.Context.SetDesign(Material3Theme.Light);
            const string rowName = "Compact controls";
            const string iconName = "Leading action";
            const string toggleName = "Trailing toggle";
            var nested = 0;
            var clicked = 0;
            var toggled = new UiState<bool>(false);
            var small = new Material3IconButtonOptions(Size: Material3ButtonSize.ExtraSmall);
            var options = new Material3ListItemOptions(ContentPadding: new(0, 10, 16, 10));
            using var segmented = Material.SegmentedListItem(() => clicked++, rowName,
                leading: Dux.Row(new(MainAxisSize: UiMainAxisSize.Min),
                    Material.IconButton(iconName, Material3Symbol.Check, () => nested++, small)),
                trailing: Material.IconToggleButton(toggleName, Material3Symbol.More, toggled.Binding, small), options: options);
            active = segmented;
            foreach (var direction in new[] { false, true })
            {
                rtl = direction;
                Frame();
                var leading = Find(iconName, UiAccessibilityRole.Button).Node.Bounds;
                var trailing = Find(toggleName, UiAccessibilityRole.Checkbox).Node.Bounds;
                var leadingSize = direction ? 32 : 36;
                var trailingSize = direction ? 36 : 32;
                check(leading.Width == leadingSize && leading.Height == leadingSize &&
                    trailing.Width == trailingSize && trailing.Height == trailingSize &&
                    (direction ? leading.X > trailing.X : leading.X < trailing.X),
                    $"Asymmetric row padding contributes to icon and toggle minimums in logical slot order (RTL={direction}, {leading.Width}/{trailing.Width})");
                var previous = toggled.Value;
                Click(new(leading.X + 1, Center(leading).Y));
                Click(new(trailing.X + trailing.Width - 1, Center(trailing).Y));
                check(nested == (direction ? 2 : 1) && toggled.Value != previous && clicked == 0,
                    $"Slot edge clicks reach each nested control without also invoking the row (RTL={direction})");
            }
            rtl = false;

            using var comparison = Dux.Column(new UiFlexOptions(Spacing: 4),
                Material.ListItem("Classic", leading: Material.IconButton("Classic action", Material3Symbol.Check, static () => { }, small)),
                Material.ListItem(static () => { }, "Interactive",
                    leading: Material.Checkbox("A", toggled.Binding),
                    trailing: Material.IconButton("Explicit target", Material3Symbol.More, static () => { }, small with { MinimumTargetSize = 52 })),
                Material.IconButton("Standalone action", Material3Symbol.Check, static () => { }, small));
            active = comparison;
            Frame();
            var checkbox = Find("A", UiAccessibilityRole.Checkbox).Node.Bounds;
            check(Find("Classic action", UiAccessibilityRole.Button).Node.Bounds.Height == 48 &&
                Find("Standalone action", UiAccessibilityRole.Button).Node.Bounds.Height == 48 &&
                Find("Explicit target", UiAccessibilityRole.Button).Node.Bounds.Height == 52 &&
                checkbox.Height is >= 22 and < 48,
                $"The scoped minimum applies to selection controls, keeps explicit sizes and ends at the slot boundary ({checkbox.Height})");
            var previousChecked = toggled.Value;
            Click(Center(checkbox));
            check(toggled.Value != previousChecked, "The compact checkbox remains interactive inside a clickable row");
        }

        void CheckStackAndWrapElevation()
        {
            const string raisedName = "Raised layer";
            const string laterName = "Later layer";
            var raisedColor = new UiColor(155, 212, 169);
            var laterColor = new UiColor(194, 160, 210);
            foreach (var stack in new[] { false, true })
            {
                var source = new UiInteractionSource();
                var firstClicks = 0;
                var lastClicks = 0;
                var raised = Material.ListItem(() => firstClicks++, raisedName,
                    options: new(ReducedMotion: true)
                    {
                        Elevation = new(Dragged: 8),
                        Colors = new(Dragged: new(Container: raisedColor)),
                    },
                    interactionSource: source);
                var later = Material.ListItem(() => lastClicks++, laterName, options: new(ContainerColor: laterColor));
                using var group = stack
                    ? (UiWidget)Dux.Stack(new(Fit: UiStackFit.Expand),
                        Dux.Positioned(raised, new(Left: 0, Top: 0, Right: 0, Height: 56)),
                        Dux.Positioned(later, new(Left: 0, Top: 24, Right: 0, Height: 56)))
                    : Dux.Wrap(new(RunSpacing: 2), raised, later);
                active = group;
                var before = fixture.Capture(Draw);
                var bounds = Find(laterName, UiAccessibilityRole.Button).Node.Bounds;
                var y = (int)bounds.Y + 8;
                Click(new(360, y));
                using var drag = source.Begin(UiInteraction.Drag);
                Frame();
                var after = fixture.Capture(Draw);
                Click(new(360, y));
                var previous = Pixel(before, 360, y);
                var current = Pixel(after, 360, y);
                // The raised fill is green and the later fill is purple, including during a state layer transition.
                var raisedFillOnTop = ((current >> 8) & 0xff) > ((current >> 16) & 0xff);
                check(previous == laterColor.Rgba && (stack ? raisedFillOnTop : current != previous) &&
                    firstClicks == (stack ? 1 : 0) && lastClicks == (stack ? 1 : 2),
                    $"Raised list paint follows sibling order and overlapping input in {(stack ? "Stack" : "Wrap")} ({previous:x8}/{current:x8}, {firstClicks}/{lastClicks})");
            }
        }

        void CheckElevation()
        {
            fixture.Context.SetDesign(Material3Theme.Light);
            var surface = Material3Theme.LightColors.Surface.Rgba;
            var plain = new ListSlotProbe(22, 32);
            var tinted = new ListSlotProbe(22, 32);
            var raised = new ListSlotProbe(22, 32);
            using var flatRow = Material.ListItem("Flat", "One\nTwo", leading: plain);
            using var tintedRow = Material.ListItem(new Material3ListItemOptions { TonalElevation = 6 }, "Tinted", "One\nTwo", leading: tinted);
            using var shadowRow = Material.ListItem(new Material3ListItemOptions { ShadowElevation = 8 }, "Shadow", "One\nTwo", leading: raised);
            active = flatRow;
            var flatPixels = fixture.Capture(Draw);
            active = tintedRow;
            var tintedPixels = fixture.Capture(Draw);
            active = shadowRow;
            var shadowPixels = fixture.Capture(Draw);
            var flatFill = Pixel(flatPixels, 360, 20);
            var tintFill = Pixel(tintedPixels, 360, 20);
            var raisedFill = Pixel(shadowPixels, 360, 20);
            var plainBelow = Pixel(flatPixels, 360, 99);
            var shadowBelow = Pixel(shadowPixels, 360, 99);
            check(raised.Bounds.Y == 20 && tinted.Bounds.Y == 20 && plain.Bounds.Y == 20 &&
                Pixel(tintedPixels, 9, 9) == tintFill,
                $"Classic elevations preserve the square three-line row and its 12 DIP top inset ({plain.Bounds.Y}, {tinted.Bounds.Y}, {raised.Bounds.Y})");
            check(flatFill == surface && tintFill != surface && raisedFill == surface && shadowBelow != plainBelow,
                $"Classic tonal elevation changes the fill independently of the shadow ({flatFill:x8}/{tintFill:x8}/{raisedFill:x8}, {plainBelow:x8}/{shadowBelow:x8})");

            foreach (var segmented in new[] { false, true })
            {
                var source = new UiInteractionSource();
                const string upperName = "Upper raised row";
                const string lowerName = "Lower ordinary row";
                var clicked = 0;
                var siblingFill = new UiColor(184, 215, 239);
                var options = new Material3ListItemOptions(ReducedMotion: true) { Elevation = new(Dragged: 8) };
                var upper = segmented
                    ? Material.SegmentedListItem(static () => { }, upperName, options: options, interactionSource: source)
                    : Material.ListItem(static () => { }, upperName, options: options, interactionSource: source);
                using var list = Dux.Column(new UiFlexOptions(Spacing: 2), upper,
                    Material.ListItem(() => clicked++, lowerName, options: new(ContainerColor: siblingFill)));
                active = list;
                var resting = fixture.Capture(Draw);
                var lower = Find(lowerName, UiAccessibilityRole.Button);
                var y = (int)lower.Node.Bounds.Y + 2;
                using var drag = source.Begin(UiInteraction.Drag);
                Frame();
                var dragging = fixture.Capture(Draw);
                var before = Pixel(resting, 360, y);
                var after = Pixel(dragging, 360, y);
                var upperElement = Find(upperName, UiAccessibilityRole.Button);
                lower = Find(lowerName, UiAccessibilityRole.Button);
                var inLayoutOrder = upperElement.Next == lower.Node.Id && lower.Previous == upperElement.Node.Id;
                Click(Center(lower.Node.Bounds));
                check(before == siblingFill.Rgba && after != before,
                    $"A dragged row paints its shadow over the following row (segmented={segmented}, {before:x8}/{after:x8})");
                var tab = Idle with { KeyEvents = [new(UiKey.Tab, true, default)] };
                Frame(tab);
                var upperFocused = Find(upperName, UiAccessibilityRole.Button).Node.Focused;
                Frame(tab);
                var lowerFocused = Find(lowerName, UiAccessibilityRole.Button).Node.Focused;
                check(inLayoutOrder && clicked == 1 && upperFocused && lowerFocused,
                    $"Raised paint preserves sibling accessibility, pointer and keyboard order (segmented={segmented}, siblings={inLayoutOrder}, clicks={clicked}, focus={upperFocused}/{lowerFocused})");
            }
        }

        void CheckWidgetSlots()
        {
            fixture.Context.SetDesign(Material3Theme.Light);
            const string rowName = "다운로드 폴더";
            const string visibleHeadline = "다운로드";
            const string childName = "폴더 선택 사항";
            const string detail = "최근 내려받은 문서와 사진";
            const string overline = "최근 활동";
            var primaryInvokes = 0;
            var childInvokes = 0;
            var headlineColor = new UiColor(24, 73, 119);
            var supportColor = new UiColor(132, 43, 26);
            var headlineProbe = new ListSlotProbe(10, 10);
            var overlineProbe = new ListSlotProbe(10, 10);
            var leadingProbe = new ListSlotProbe(20, 20);
            var trailingProbe = new ListSlotProbe(20, 20);
            var supportProbe = new ListSlotProbe(10, 10);
            using var row = Material.ListItem(() => primaryInvokes++,
                Dux.Row(new UiFlexOptions(Spacing: 6), Material.Text(visibleHeadline), headlineProbe, Material.Badge("3")),
                rowName, supportingContent: Dux.Column(new UiFlexOptions(Spacing: 2),
                    Dux.Row(new UiFlexOptions(Spacing: 6), Material.Text(detail), supportProbe),
                    Material.TextButton(childName, () => childInvokes++)),
                leading: leadingProbe, trailing: trailingProbe,
                overlineContent: Dux.Row(new UiFlexOptions(Spacing: 6), Material.Text(overline), overlineProbe),
                options: new() { Colors = new(Resting: new(Headline: headlineColor, Supporting: supportColor)) });
            active = row;
            var pixels = fixture.Capture(Draw);
            var rowAction = Find(rowName, UiAccessibilityRole.Button);
            var childAction = Find(childName, UiAccessibilityRole.Button);
            var title = Find(visibleHeadline, UiAccessibilityRole.Label).Node.Bounds;
            var top = Find(overline, UiAccessibilityRole.Label).Node.Bounds;
            var description = Find(detail, UiAccessibilityRole.Label).Node.Bounds;
            check(top.Y < title.Y && title.Y < description.Y && description.Y < childAction.Node.Bounds.Y &&
                childAction.Node.ParentId == rowAction.Node.Id && rowAction.Node.Bounds.Height >= 88 &&
                leadingProbe.Bounds.X < title.X && trailingProbe.Bounds.X > description.X,
                "Custom Material list content arranges all five slots and exposes the inner action under the named row");
            check(headlineProbe.Defaults.FontSize == 16 && supportProbe.Defaults.FontSize == 14 &&
                overlineProbe.Defaults.FontSize == 11 && leadingProbe.Defaults.FontSize == 16 &&
                trailingProbe.Defaults.FontSize == 11 && headlineProbe.Defaults.Color == headlineColor &&
                supportProbe.Defaults.Color == supportColor &&
                HasInk(pixels, title, headlineColor) && HasInk(pixels, description, supportColor),
                "Custom Material list slots inherit the AndroidX typography tokens and paint their assigned colors");
            fixture.WriteCapturePng(Path.Combine(output, "list-item-widget-slots.png"), pixels);
            Click(Center(childAction.Node.Bounds));
            Invoke(childAction, UiAccessibilityAction.Invoke);
            check(primaryInvokes == 0 && childInvokes == 2,
                "The button inside custom Material list supporting content owns pointer and accessibility activation");
            Click(Center(title));
            Invoke(rowAction, UiAccessibilityAction.Invoke);
            check(primaryInvokes == 2 && childInvokes == 2,
                "The custom Material list row retains its separate pointer and accessibility activation");

            var selected = new UiState<bool>(false);
            var toggled = new UiState<bool>(false);
            using var group = Dux.Column(new UiFlexOptions(Spacing: 2),
                Material.SegmentedListItem(Material.Text("표시 전용"), options: new(Position: Material3ListItemPosition.First)),
                Material.SegmentedListItem(selected.Binding, () => selected.Value = true, Material.Text("행 제목"),
                    "다운로드 선택", options: new(Position: Material3ListItemPosition.Middle)),
                Material.SegmentedListItem(toggled.Binding, Material.Text("표시 설정"),
                    "숨긴 파일", options: new(Position: Material3ListItemPosition.Last)));
            active = group;
            Frame();
            var radio = Find("다운로드 선택", UiAccessibilityRole.RadioButton);
            var checkbox = Find("숨긴 파일", UiAccessibilityRole.Checkbox);
            Invoke(radio, UiAccessibilityAction.Select);
            Invoke(checkbox, UiAccessibilityAction.Toggle);
            check(selected.Value && toggled.Value &&
                Find("표시 전용", UiAccessibilityRole.Label).Node.Bounds.Height > 0 &&
                Find(radio.Node.Name, UiAccessibilityRole.RadioButton).Node.Selected == true &&
                Find(checkbox.Node.Name, UiAccessibilityRole.Checkbox).Node.ToggleState == UiAccessibilityToggleState.On,
                "Custom segmented list content preserves passive rendering, selection and toggle semantics");

            static bool HasInk(byte[] pixels, UiRect bounds, UiColor color)
            {
                for (var y = (int)MathF.Ceiling(bounds.Y); y < MathF.Floor(bounds.Y + bounds.Height); y++)
                    for (var x = (int)MathF.Ceiling(bounds.X); x < MathF.Floor(bounds.X + bounds.Width); x++)
                        if (Pixel(pixels, x, y) == color.Rgba)
                            return true;
                return false;
            }
        }

        void CheckActions(bool dark)
        {
            const string title = "다운로드 폴더 상세 정보";
            var clicked = 0;
            var held = 0;
            var nested = 0;
            var disabled = 0;
            longPressEvents.Clear();
            const string holdLabel = "폴더 작업 표시";
            using var row = Material.ListItem(() => clicked++, title, "최근 항목 확인",
                leading: Material.IconButton("Pin row", Material3Symbol.Check, () => nested++),
                trailing: Material.IconButton("Row options", Material3Symbol.More, () => nested++),
                options: new() { LongClickLabel = holdLabel }, onLongClick: () => held++);
            using var group = Dux.Column(new UiFlexOptions(Spacing: 4), row,
                Material.ListItem(() => disabled++, "Disabled row", enabled: false, onLongClick: () => held++));
            active = group;
            rtl = false;
            var first = fixture.Capture(Draw);
            var rowNode = Find(title, UiAccessibilityRole.Button).Node;
            var point = new UiVector2(rowNode.Bounds.X + rowNode.Bounds.Width / 2, rowNode.Bounds.Y + rowNode.Bounds.Height / 2);
            var leading = Find("Pin row", UiAccessibilityRole.Button).Node.Bounds;
            var trailing = Find("Row options", UiAccessibilityRole.Button).Node.Bounds;
            check(leading.X < point.X && trailing.X > point.X && rowNode.Bounds.Height >= 72,
                $"ListItem reserves two-line height and end slots (dark={dark})");
            fixture.WriteCapturePng(Path.Combine(output, dark ? "list-item-dark.png" : "list-item-light.png"), first);
            Click(Center(trailing));
            check(clicked == 0 && nested == 1 && held == 0,
                $"Clicking the row button does not also click its parent (dark={dark})");
            Click(point);
            check(clicked == 1 && nested == 1 && held == 0,
                $"A short pointer press invokes the row (dark={dark})");

            Frame(Pointer(point, down: true, press: true));
            fixture.Context.State.AdvanceTime(.45f);
            Frame(Pointer(point, down: true));
            check(held == 0, $"The long-click callback waits for the hold deadline (dark={dark})");
            fixture.Context.State.AdvanceTime(.07f);
            Frame(Pointer(point, down: true));
            Frame(Pointer(point, down: true));
            Frame(Pointer(point, release: true));
            check(clicked == 1 && held == 1, $"A long press is delivered once and consumes the release (dark={dark})");

            Frame(Pointer(point, down: true, press: true));
            Frame(Pointer(point with { X = point.X + 35 }, down: true));
            fixture.Context.State.AdvanceTime(.55f);
            Frame(Pointer(point, down: true));
            Frame(Pointer(point with { Y = Height + 15 }, release: true));
            check(held == 1 && clicked == 1, $"Moving a captured press cancels the pending long click (dark={dark})");

            var disabledRow = Find("Disabled row", UiAccessibilityRole.Button).Node;
            var disabledPoint = Center(disabledRow.Bounds);
            Frame(Pointer(disabledPoint, down: true, press: true));
            fixture.Context.State.AdvanceTime(.6f);
            Frame(Pointer(disabledPoint, down: true));
            Frame(Pointer(disabledPoint, release: true));
            check(!disabledRow.Enabled && disabled == 0 && held == 1,
                $"Disabled rows expose no pointer activation or hold (dark={dark})");

            var action = Find(title, UiAccessibilityRole.Button);
            var blocked = Find("Disabled row", UiAccessibilityRole.Button);
            var child = Find("Row options", UiAccessibilityRole.Button);
            check(action.Node.LongPressLabel == holdLabel && child.Node.LongPressLabel is null &&
                tree.RequestAction(child.Node.Id, child.RuntimeId, UiAccessibilityAction.LongPress, wait: false) == UiAccessibilityResult.InvalidOperation,
                $"Only the long-click row exposes its localized accessible action (dark={dark})");
            check(blocked.Node.LongPressLabel is not null &&
                tree.RequestAction(blocked.Node.Id, blocked.RuntimeId, UiAccessibilityAction.LongPress, wait: false) == UiAccessibilityResult.Disabled,
                $"The disabled long-press action rejects accessibility requests (dark={dark})");
            Invoke(action, UiAccessibilityAction.LongPress);
            check(longPressEvents.SequenceEqual(new[] { title, title }) && held == 2 && clicked == 1 && nested == 1,
                $"Pointer and accessibility long presses publish the same event and never invoke the primary action (dark={dark})");
            Invoke(action, UiAccessibilityAction.Invoke);
            check(clicked == 2 && held == 2 && nested == 1, $"The primary Invoke remains independent of LongPress (dark={dark})");

            rtl = true;
            Frame();
            leading = Find("Pin row", UiAccessibilityRole.Button).Node.Bounds;
            trailing = Find("Row options", UiAccessibilityRole.Button).Node.Bounds;
            check(leading.X > trailing.X, $"Leading and trailing row slots exchange sides in RTL (dark={dark})");
            rtl = false;
        }

        void CheckGroup(bool dark)
        {
            var state = new UiState<bool>(false);
            var checkedState = new UiState<bool>(false);
            var selectedHold = 0;
            var checkedHold = 0;
            var normal = new UiColor(72, 122, 142);
            var selected = new UiColor(157, 90, 182);
            Material3ListItemOptions Options(Material3ListItemPosition position) => new(Position: position,
                ContainerColor: normal, SelectedContainerColor: selected, ReducedMotion: true);
            using var list = Dux.Column(new UiFlexOptions(Spacing: 2),
                Material.SegmentedListItem(Options(Material3ListItemPosition.First), "Reports"),
                Material.SegmentedListItem(state.Binding, () => state.Value = true, "다운로드한 목록",
                    options: Options(Material3ListItemPosition.Middle), onLongClick: () => selectedHold++),
                Material.SegmentedListItem(checkedState.Binding, "Include hidden files",
                    options: Options(Material3ListItemPosition.Last), onLongClick: () => checkedHold++));
            active = list;
            var rest = fixture.Capture(Draw);
            var radio = Find("다운로드한 목록", UiAccessibilityRole.RadioButton);
            var toggle = Find("Include hidden files", UiAccessibilityRole.Checkbox);
            var bounds = radio.Node.Bounds;
            var left = (int)bounds.X;
            var top = (int)bounds.Y;
            var end = (int)toggle.Node.Bounds.Y + (int)toggle.Node.Bounds.Height;
            var firstTop = top - 58;
            var bg = Pixel(rest, 2, 2);
            check(Pixel(rest, left + 2, firstTop + 2) == bg && Pixel(rest, left + 2, top + 2) == normal.Rgba &&
                Pixel(rest, left + 2, end - 3) == bg && Pixel(rest, left + 40, top - 1) == bg,
                $"The first, middle and last row use distinct corners and retain the 2-unit gap (dark={dark})");

            Invoke(radio, UiAccessibilityAction.LongPress);
            Invoke(toggle, UiAccessibilityAction.LongPress);
            check(selectedHold == 1 && checkedHold == 1 && !state.Value && !checkedState.Value,
                $"LongPress leaves radio selection and the checkbox binding separate (dark={dark})");
            Invoke(radio, UiAccessibilityAction.Select);
            Invoke(toggle, UiAccessibilityAction.Toggle);
            var changed = fixture.Capture(Draw);
            var axisX = left + 24;
            check(state.Value && checkedState.Value &&
                Find(radio.Node.Name, UiAccessibilityRole.RadioButton).Node.Selected == true &&
                Find(toggle.Node.Name, UiAccessibilityRole.Checkbox).Node.ToggleState == UiAccessibilityToggleState.On &&
                Pixel(changed, axisX, top + 21) == selected.Rgba && Pixel(changed, left + 2, top + 2) == bg,
                $"Selection and toggle update their bound values, colors, and selected corners (dark={dark})");
            fixture.WriteCapturePng(Path.Combine(output, dark ? "segmented-list-dark.png" : "segmented-list-light.png"), changed);
        }

        void CheckStateStyles()
        {
            fixture.Context.SetDesign(Material3Theme.Light);
            const string label = "선택한 폴더의 긴 이름과 최근 활동";
            var selected = new UiState<bool>(false);
            var interactions = new UiInteractionSource();
            var rest = new UiColor(55, 93, 126);
            var selection = new UiColor(140, 71, 135);
            var dragged = new UiColor(232, 159, 74);
            var disabledFill = new UiColor(83, 102, 78);
            var options = new Material3ListItemOptions(ReducedMotion: true)
            {
                Shapes = new(Resting: new(0), Selected: new(Corners: new(TopStart: new(28), BottomEnd: new(28))),
                    Focused: new(24), Hovered: new(0), Dragged: new(28), Pressed: new(0)),
                Colors = new(Resting: new(Container: rest, Headline: new UiColor(255, 255, 255)),
                    Selected: new(Container: selection, Headline: new UiColor(255, 255, 255)),
                    Disabled: new(Container: disabledFill), Dragged: new(Container: dragged)),
                Elevation = new(Dragged: 8),
            };
            using var custom = Material.ListItem(selected.Binding, () => { }, label, "선택한 폴더에 표시되는 보조 정보",
                options: options, interactionSource: interactions);
            using var disabled = Material.ListItem(selected.Binding, () => { }, label, enabled: false, options: options);
            using var animated = Material.ListItem(selected.Binding, () => { }, label,
                options: options with { ReducedMotion = false });
            active = custom;
            byte[] Paint() { fixture.Capture(Draw); return fixture.Capture(Draw); }
            var resting = Paint();
            var background = Pixel(resting, 0, 0);
            var bounds = Find(label, UiAccessibilityRole.RadioButton).Node.Bounds;
            var x = (int)bounds.X;
            var y = (int)bounds.Y;
            var right = (int)(bounds.X + bounds.Width);
            uint StartCorner(byte[] frame) => Pixel(frame, x + 4, y + 4);
            uint EndCorner(byte[] frame) => Pixel(frame, right - 5, y + 4);
            uint Middle(byte[] frame) => Pixel(frame, x + 280, y + 8);
            check(StartCorner(resting) == rest.Rgba && Middle(resting) == rest.Rgba,
                "A custom Material list resting outline and palette paint to the corner");

            using (interactions.Begin(UiInteraction.Hover))
            using (interactions.Begin(UiInteraction.Focus))
                check(StartCorner(Paint()) == background, "Material list focus shape takes precedence over hover");
            selected.Value = true;
            var chosen = Paint();
            check(StartCorner(chosen) == background && EndCorner(chosen) == selection.Rgba && Middle(chosen) == selection.Rgba,
                "The Material list selected palette and asymmetric logical corners paint the row");
            var headline = Find(label, UiAccessibilityRole.Label).Node.Bounds;
            bool HasInk(float left, float rightEdge)
            {
                for (var row = (int)headline.Y; row < headline.Y + headline.Height; row++)
                    for (var column = (int)left; column < rightEdge; column++)
                        if ((Pixel(chosen, column, row) & 0x00FFFFFF) == 0x00FFFFFF)
                            return true;
                return false;
            }
            check(HasInk(headline.X, headline.X + headline.Width / 4) &&
                HasInk(headline.X + headline.Width * .75f, headline.X + headline.Width),
                "The Material list selected outline keeps both ends of the Korean headline visible");
            rtl = true;
            var mirrored = Paint();
            check(StartCorner(mirrored) == selection.Rgba && EndCorner(mirrored) == background,
                "Material list custom selected corners follow RTL reading order");
            rtl = false;

            using (interactions.Begin(UiInteraction.Drag))
            {
                var dragging = Paint();
                var shadow = Pixel(dragging, x + 230, (int)(bounds.Y + bounds.Height + 5));
                check(StartCorner(dragging) != Middle(dragging) && EndCorner(dragging) != Middle(dragging) &&
                    Middle(dragging) != selection.Rgba && shadow != background,
                    "Material list drag uses its own outline, palette and elevation ahead of selection");
                using (interactions.Begin(UiInteraction.Press))
                    check(StartCorner(Paint()) != background && EndCorner(Paint()) != background,
                        "Material list pressed outline takes precedence over the active drag outline");
            }

            active = disabled;
            check(Middle(Paint()) == disabledFill.Rgba, "Material list disabled palette takes precedence over selection");
            active = animated;
            selected.Value = false;
            var before = Middle(Paint());
            selected.Value = true;
            Frame();
            fixture.Context.State.AdvanceTime(.03f);
            var transitioning = Middle(fixture.Capture(Draw));
            fixture.Context.State.AdvanceTime(.5f);
            var after = Middle(fixture.Capture(Draw));
            check(before == rest.Rgba && after == selection.Rgba && transitioning != before && transitioning != after,
                "Material list DefaultEffects transitions the palette through intermediate colors");
            fixture.WriteCapturePng(Path.Combine(output, "list-item-state-palettes.png"), chosen);
        }

        void CheckAdaptiveLayout()
        {
            fixture.Context.SetDesign(Material3Theme.Light);
            const string title = "다운로드";
            const string support = "이 폴더에 최근 내려받은 문서와 이미지가 있습니다";
            var options = new Material3ListItemOptions();
            UiWidget Make(float width, string? detail = null, string? overline = null, ListSlotProbe? leading = null,
                ListSlotProbe? trailing = null, Material3ListItemOptions? style = null, float? height = null)
                => Dux.SizedBox(Material.ListItem(() => { }, title, detail, leading, trailing, overline, options: style ?? options),
                    width: width, height: height);
            UiRect Row(UiWidget widget)
            {
                active = widget;
                fixture.Capture(Draw);
                return Find(title, UiAccessibilityRole.Button).Node.Bounds;
            }
            using var single = Make(450);
            using var annotated = Make(450, overline: "최근 활동");
            using var wide = Make(450, support);
            var leading = new ListSlotProbe(32, 36);
            using var narrow = Make(200, support, leading: leading);
            var wideHeight = Row(wide).Height;
            check(Row(single).Height == 56 && Row(annotated).Height == 72 && wideHeight == 72,
                "Material list row types use the pinned 56 and 72 DIP minimum heights");
            var narrowRow = Row(narrow);
            var detail = Find(support, UiAccessibilityRole.Label).Node.Bounds;
            check(narrowRow.Height >= 88 && detail.Height > 20 && detail.Width <= 124 &&
                leading.Bounds.Y == narrowRow.Y + 10,
                $"Wrapped Korean supporting text uses the 88 DIP minimum and top aligns the leading slot ({narrowRow.Height}; {detail})");
            fixture.WriteCapturePng(Path.Combine(output, "list-item-adaptive-korean.png"), fixture.Capture(Draw));

            var classicLeading = new ListSlotProbe(32, 36);
            using var classic = Dux.SizedBox(Material.ListItem(title, support, leading: classicLeading), width: 200);
            active = classic;
            Frame();
            check(classicLeading.Bounds.Y == 20 && Find(support, UiAccessibilityRole.Label).Node.Bounds.Height > 20,
                "The classic Material list uses twelve DIP top padding for wrapped supporting text");

            var shortSlot = new ListSlotProbe(28, 30);
            var tallSlot = new ListSlotProbe(28, 30);
            var precisionSlot = new ListSlotProbe(28, 30);
            using var shortRow = Make(380, leading: shortSlot, height: 79);
            using var tallRow = Make(380, leading: tallSlot, height: 80);
            using var precision = Make(380, leading: precisionSlot, style: options with { PrecisionPointerSizing = true }, height: 80);
            var shortBounds = Row(shortRow);
            var tallBounds = Row(tallRow);
            var precisionBounds = Row(precision);
            check(shortSlot.Bounds.Y == shortBounds.Y + 24.5f && tallSlot.Bounds.Y == tallBounds.Y + 10 &&
                precisionSlot.Bounds.Y == precisionBounds.Y + 12,
                "The Material list aligns to the top at 80 DIP and honors the precision pointer padding");

            var forcedCenter = new ListSlotProbe(28, 30);
            using var centered = Make(380, leading: forcedCenter, height: 110,
                style: options with { VerticalAlignment = Material3ListItemVerticalAlignment.Center });
            var centerRow = Row(centered);
            check(forcedCenter.Bounds.Y == centerRow.Y + 40, "The Material list explicit center alignment applies to tall rows");

            var busyLeading = new ListSlotProbe(52, 24);
            var busyTrailing = new ListSlotProbe(48, 24);
            var inset = options with { ContentPadding = new(7, 10, 19, 10) };
            using var slots = Make(240, leading: busyLeading, trailing: busyTrailing, style: inset);
            var row = Row(slots);
            var headline = Find(title, UiAccessibilityRole.Label).Node.Bounds;
            check(busyLeading.Bounds.X == row.X + 7 && busyTrailing.Bounds.X + busyTrailing.Bounds.Width == row.X + row.Width - 19 &&
                headline.X == busyLeading.Bounds.X + busyLeading.Bounds.Width + 12 &&
                headline.X + headline.Width <= busyTrailing.Bounds.X - 12,
                "Material list reserves both 12 DIP slot gaps before measuring the headline");
            rtl = true;
            row = Row(slots);
            headline = Find(title, UiAccessibilityRole.Label).Node.Bounds;
            check(busyTrailing.Bounds.X == row.X + 7 && busyLeading.Bounds.X + busyLeading.Bounds.Width == row.X + row.Width - 19 &&
                MathF.Abs(headline.X + headline.Width - (busyLeading.Bounds.X - 12)) < .01f,
                "The Material list mirrors slots and text while preserving explicitly physical padding");
            rtl = false;
        }

        void CheckSupportingBaselinesAndTargets()
        {
            var design = Material3Theme.Light;
            var theme = design.Theme;
            theme.WindowBg = new(13, 27, 43);
            fixture.Context.SetDesign(design with { Theme = theme });
            const string label = "Report item";
            UiWidget CompactLines() => Material.ProvideTextStyle(Material.Text("One\nTwo"), new UiTextDefaults(8, 9));
            foreach (var segmented in new[] { false, true })
            {
                UiWidget Row(UiWidget supporting) => segmented
                    ? Material.SegmentedListItem(static () => { }, Material.Text("Report"), label, supportingContent: supporting)
                    : Material.ListItem(static () => { }, Material.Text("Report"), label, supportingContent: supporting);
                using var visual = Row(new ListSlotProbe(32, 22));
                active = visual;
                Frame();
                var visualHeight = Find(label, UiAccessibilityRole.Button).Node.Bounds.Height;
                using var tight = Row(CompactLines());
                active = tight;
                Frame();
                var compactHeight = Find(label, UiAccessibilityRole.Button).Node.Bounds.Height;
                check(visualHeight == 72 && compactHeight == 88,
                    $"Support uses baseline count instead of height for an arbitrary widget and compact multiline text (segmented={segmented}, {visualHeight}/{compactHeight})");
            }

            foreach (var firstOnly in new[] { false, true })
            {
                var baselines = firstOnly ? new UiTextBaselines(6, null) : new UiTextBaselines(null, 6);
                using var rows = Dux.Column(new UiFlexOptions(Spacing: 2),
                    Material.ListItem(static () => { }, Material.Text("Report"), "Single baseline list",
                        supportingContent: new ListSlotProbe(32, 9, baselines)),
                    Material.SegmentedListItem(static () => { }, Material.Text("Report"), "Single baseline segment",
                        supportingContent: new ListSlotProbe(32, 9, baselines)));
                active = rows;
                Frame();
                var list = Find("Single baseline list", UiAccessibilityRole.Button).Node.Bounds;
                var segment = Find("Single baseline segment", UiAccessibilityRole.Button).Node.Bounds;
                check(list.Height == 88 && segment.Height == 88,
                    $"A supporting widget with one defined baseline uses the three-line height (first only={firstOnly}, {list.Height}/{segment.Height})");
            }

            var classicLeading = new ListSlotProbe(32, 32);
            using var classic = Material.ListItem(Material.Text("Classic report"), supportingContent: CompactLines(), leading: classicLeading);
            active = classic;
            Frame();
            check(classicLeading.Bounds.Y == 20, "Classic rows switch to 12 DIP vertical padding for compact multiline support");

            var targetSize = default(UiVector2);
            var passiveSize = default(UiVector2);
            using var target = Material.ListItem(static () => { }, new ListSlotProbe(2, 4), "Small interactive row");
            using var passive = Material.ListItem(new ListSlotProbe(2, 4), options: new());
            using (fixture.Build(ui =>
            {
                var context = new UiControlContext(ui);
                var limits = new UiBoxConstraints(0, float.PositiveInfinity, 32, 100);
                targetSize = context.MeasureConstrained(target, limits);
                passiveSize = context.MeasureConstrained(passive, limits);
            })) { }
            check(targetSize == new UiVector2(48, 48) && passiveSize == new UiVector2(34, 32),
                $"Only an interactive row enforces the 48 DIP target within loose parent constraints ({targetSize}; {passiveSize})");

            using var ordinarySegment = Material.SegmentedListItem("Segment report");
            active = ordinarySegment;
            var ordinary = fixture.Capture(Draw);
            using var explicitSegment = Material.SegmentedListItem(new Material3ListItemOptions(), "Segment report");
            active = explicitSegment;
            var explicitPixels = fixture.Capture(Draw);
            check(ordinary.AsSpan().SequenceEqual(explicitPixels) && Pixel(ordinary, Width / 2, 20) == Material3Theme.LightColors.Surface.Rgba
                && Pixel(ordinary, 9, 9) == theme.WindowBg.Rgba,
                "The shorthand passive segment paints the same Surface fill and large outer corners as explicit default options");
        }
    }

    private static UiInputState Pointer(UiVector2 point, bool down = false, bool press = false, bool release = false) =>
        Idle with { MousePosition = point, LeftMouseDown = down, LeftMousePressed = press, LeftMouseReleased = release };

    private static UiVector2 Center(UiRect bounds) => new(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);

    private static uint Pixel(byte[] buffer, int x, int y) =>
        BinaryPrimitives.ReadUInt32LittleEndian(buffer.AsSpan((y * Width + x) * 4, 4));

    private sealed class ListSlotProbe(float width, float height, UiTextBaselines baselines = default) : UiControlWidget
    {
        internal UiRect Bounds { get; private set; }
        internal UiTextDefaults Defaults { get; private set; }

        protected override UiVector2 MeasureContent(UiControlContext context)
        {
            if (context.MeasuresTextBaselines)
                context.SetMeasuredTextBaselines(baselines);
            return context.LayoutConstraints.Constrain(new(width, height));
        }

        protected override void RenderControl(UiImmediateContext ui)
        {
            var context = new UiControlContext(ui);
            Defaults = context.TextDefaults;
            var size = MeasureContent(context);
            var origin = ui.AllocateLayoutBox(size);
            Bounds = new(origin.X, origin.Y, size.X, size.Y);
            ui.FinishLayoutBox(origin, size);
        }
    }
}


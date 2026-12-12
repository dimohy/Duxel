using System.Buffers.Binary;
using Duxel.Core;
using Duxel.Material3;

internal static class Material3IconButtonVariantsTests
{
    internal static void Run(string output, Action<bool, string> check)
    {
        const int width = 640, height = 500;
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetDesign(Material3Theme.Light);
        fixture.Context.SetAccessibilityTree(tree);
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        var palette = Material3Theme.LightColors;
        var paper = Material3Theme.Light.Theme.WindowBg;
        var row = new UiFlexOptions(Spacing: 8, MainAxisSize: UiMainAxisSize.Min);
        Material3ButtonSize[] sizes = Enum.GetValues<Material3ButtonSize>();
        Material3IconButtonWidth[] variants = [Material3IconButtonWidth.Narrow, Material3IconButtonWidth.Uniform, Material3IconButtonWidth.Wide];
        int[][] widths = [[28, 32, 48, 64, 104], [32, 40, 56, 96, 136], [40, 52, 72, 128, 184]];
        int[] heights = [32, 40, 56, 96, 136];
        var clicks = 0;
        using var matrix = Dux.Column(row, variants.Select(variant => Dux.Row(row, sizes.Select(size =>
            Material.FilledIconButton($"{variant} {size}", Material3Symbol.Add, () => clicks++,
                new Material3IconButtonOptions(size, variant))).ToArray())).ToArray());
        var source = new UiInteractionSource();
        var selected = new UiState<bool>(false);
        var off = new UiColor(48, 70, 110);
        var on = new UiColor(80, 61, 123);
        var checkedInk = new UiColor(250, 244, 216);
        var options = new Material3IconButtonOptions(Material3ButtonSize.Medium)
        {
            Shapes = new(),
            Colors = new(Container: off, CheckedContainer: on, CheckedContent: checkedInk),
            CheckedSymbol = Material3Symbol.Close,
            InteractionSource = source
        };
        using var states = Dux.Row(row,
            Material.FilledIconToggleButton("Select", Material3Symbol.Add, selected.Binding, options),
            Material.FilledIconToggleButton("Disabled", Material3Symbol.Add, selected.Binding, options with { Enabled = false }),
            Material.OutlinedIconToggleButton("Outline", Material3Symbol.Check, selected.Binding, new Material3IconButtonOptions()
                { ReducedMotion = true, Vibrant = true }),
            Material.FilledIconButton("Custom", Material3Symbol.Add, () => clicks++,
                new Material3IconButtonOptions() { Content = Material.Icon(Material3Symbol.More) }));
        UiWidget active = matrix;

        var frame = Frame();
        for (var v = 0; v < variants.Length; v++)
        for (var s = 0; s < sizes.Length; s++)
        {
            var node = Node($"{variants[v]} {sizes[s]}");
            var ink = FaceSize(frame, node.Bounds, palette.Primary, paper);
            check(node.Role == UiAccessibilityRole.Button && node.Bounds.Width == Math.Max(48, widths[v][s]) &&
                node.Bounds.Height == Math.Max(48, heights[s]) &&
                MathF.Abs(ink.X - widths[v][s]) <= 1 && MathF.Abs(ink.Y - heights[s]) <= 1,
                $"Icon face and target match the {sizes[s]} {variants[v]} tokens ({ink.X} × {ink.Y} DIP)");
        }
        fixture.WriteCapturePng(Path.Combine(output, "material-icon-button-widths.png"), frame);
        var smallest = Node("Narrow ExtraSmall").Bounds;
        Press(new(smallest.X + 2, smallest.Y + smallest.Height / 2));
        check(clicks == 1, "The extra-small narrow icon button activates in the reserved horizontal target inset");

        active = states;
        var resting = Frame();
        var toggle = Node("Select");
        var disabled = Node("Disabled");
        var outline = Node("Outline").Bounds;
        var nearby = new UiVector2(toggle.Bounds.X + toggle.Bounds.Width / 2, toggle.Bounds.Y + toggle.Bounds.Height / 2);
        using (source.Begin(UiInteraction.Press))
        {
            Frame();
            var held = Frame(time: .2f);
            check(At(resting, toggle.Bounds, 5, 5) == paper.Rgba && At(held, toggle.Bounds, 5, 5) != paper.Rgba &&
                !selected.Value && At(held, disabled.Bounds, 5, 5) == At(resting, disabled.Bounds, 5, 5),
                "An external press reshapes the enabled icon toggle, leaving its value and disabled peer unchanged");
        }
        Frame(time: .5f);
        Press(nearby);
        Frame();
        var completed = Frame(time: .45f);
        var changed = Node("Select");
        var inkAtCenter = At(completed, changed.Bounds, 27, 27);
        check(selected.Value && changed.Role == UiAccessibilityRole.Checkbox && changed.Checked == true &&
            changed.Bounds == toggle.Bounds && At(completed, changed.Bounds, 5, 5) == on.Rgba &&
            inkAtCenter == checkedInk.Rgba && At(completed, changed.Bounds, 27, 18) == on.Rgba,
            "Checked icon toggles keep their target and expose the new checked glyph, colors and shape");
        var edge = At(resting, outline, 24, 4);
        check(edge != paper.Rgba && At(resting, outline, 24, 6) == paper.Rgba && At(completed, outline, 24, 4) != edge,
            "The outlined icon toggle shows the vibrant stroke only in its unchecked state");
        Press(new(disabled.Bounds.X + 24, disabled.Bounds.Y + 24));
        check(!Node("Disabled").Enabled && Node("Disabled").Checked == true && selected.Value,
            "A disabled icon toggle still exposes its value and cannot change it");
        check(Node("Custom").SupportsInvoke && !tree.CaptureSnapshot().Elements.Any(element => element.Node.ParentId == Node("Custom").Id),
            "Decorative icon content leaves a single accessible action");
        fixture.WriteCapturePng(Path.Combine(output, "material-icon-button-checked.png"), completed);

        CheckFocusAndPressFeedback();
        CheckCornerReversal();
        CheckStandardFaces();
        CheckThemeOverrides();
        CheckInputAndTargetSizes();

        void CheckThemeOverrides()
        {
            var inherited = new UiColor(26, 105, 155);
            var customInk = new UiColor(210, 54, 110);
            var tertiary = palette.Tertiary!.Value;
            var onTertiary = palette.OnTertiary!.Value;
            var checkedValue = new UiState<bool>(true);
            var overrideRole = new Material3IconButtonOptions
            {
                AnimateShape = false,
                Colors = new(Container: tertiary, CheckedContainer: tertiary)
            };
            using var controls = Material.ProvideTextStyle(Dux.Row(row,
                Material.FilledIconButton("Custom filled", Material3Symbol.Add, () => { }, overrideRole),
                Material.FilledTonalIconButton("Custom tonal", Material3Symbol.Add, () => { }, overrideRole),
                Material.FilledIconToggleButton("Custom checked filled", Material3Symbol.Add, checkedValue.Binding, overrideRole),
                Material.OutlinedIconToggleButton("Custom checked outline", Material3Symbol.Add, checkedValue.Binding, overrideRole),
                Material.FilledTonalIconButton("Unknown container", Material3Symbol.Add, () => { },
                    overrideRole with { Colors = new(Container: off) }),
                Material.IconButton("Disabled with explicit ink", Material3Symbol.Add, () => { },
                    overrideRole with { Enabled = false, Colors = new(Content: customInk) }),
                Material.OutlinedIconButton("Disabled override", Material3Symbol.Add, () => { },
                    overrideRole with { Enabled = false, Colors = new(Content: customInk, DisabledContent: checkedInk) })),
                new UiTextDefaults(Color: inherited));
            active = controls;
            var pixels = Frame();
            foreach (var label in new[] { "Custom filled", "Custom tonal", "Custom checked filled", "Custom checked outline" })
            {
                var bounds = Node(label).Bounds;
                check(NearColor(At(pixels, bounds, 24, 18), onTertiary.Rgba) && NearColor(At(pixels, bounds, 12, 29), tertiary.Rgba),
                    $"{label} resolves the icon color from its assigned Material container role");
            }
            check(NearColor(At(pixels, Node("Unknown container").Bounds, 24, 18), inherited.Rgba),
                "A custom non-palette tonal container uses the inherited icon color");
            check(NearColor(At(pixels, Node("Disabled with explicit ink").Bounds, 24, 18),
                Material3Theme.Blend(paper, customInk, 97 / 255f).Rgba),
                "An explicitly colored standard icon derives its disabled ink at 38 percent");
            check(NearColor(At(pixels, Node("Disabled override").Bounds, 24, 18), checkedInk.Rgba),
                "An explicit disabled ink takes precedence in an outlined icon button");

            var actionOptions = overrideRole with { Colors = new(Content: customInk), Enabled = false };
            using var filled = Material.FilledIconButton("Filled disabled palette", Material3Symbol.Add, () => { }, actionOptions);
            active = filled;
            var filledPixels = Frame();
            var disabledFill = Material3Theme.Blend(paper, palette.OnSurface, 26 / 255f);
            check(NearColor(At(filledPixels, Node("Filled disabled palette").Bounds, 24, 18),
                Material3Theme.Blend(disabledFill, palette.OnSurface, 97 / 255f).Rgba),
                "Filled icons retain the reference disabled palette with custom enabled content");
        }

        void CheckInputAndTargetSizes()
        {
            (string Name, Func<string, Material3Symbol, Action, Material3IconButtonOptions, UiWidget> Action,
                Func<string, Material3Symbol, UiBinding<bool>, Material3IconButtonOptions, UiWidget> Toggle)[] types =
            [
                ("Standard", Material.IconButton, Material.IconToggleButton),
                ("Filled", Material.FilledIconButton, Material.FilledIconToggleButton),
                ("Tonal", Material.FilledTonalIconButton, Material.FilledTonalIconToggleButton),
                ("Outlined", Material.OutlinedIconButton, Material.OutlinedIconToggleButton)
            ];
            var selections = types.Select(_ => new UiState<bool>(false)).ToArray();
            var buttons = new List<UiWidget>();
            var compact = new Material3IconButtonOptions(Material3ButtonSize.ExtraSmall, Material3IconButtonWidth.Narrow)
                { MinimumTargetSize = 0, ReducedMotion = true };
            var largeTarget = compact with { MinimumTargetSize = 64 };
            for (var i = 0; i < types.Length; i++)
            {
                var type = types[i];
                buttons.Add(type.Action(type.Name + " compact action", Material3Symbol.Add, () => clicks++, compact));
                buttons.Add(type.Toggle(type.Name + " wide target toggle", Material3Symbol.Add, selections[i].Binding, largeTarget));
            }
            using var controls = Dux.Row(row, buttons.ToArray());
            active = controls;
            Frame();
            for (var i = 0; i < types.Length; i++)
            {
                var type = types[i];
                var selection = selections[i];
                var action = type.Name + " compact action";
                var toggle = type.Name + " wide target toggle";
                check(Node(action).Bounds is { Width: 28, Height: 32 } &&
                    Node(toggle).Bounds is { Width: 64, Height: 64 },
                    $"{type.Name} icon controls can reserve zero or a larger minimum input target");

                var before = clicks;
                Focus(action);
                Key(UiKey.Space, true);
                var held = clicks;
                Key(UiKey.Space, false);
                check(held == before && clicks == before + 1, $"{type.Name} button activates once on keyboard release");

                Focus(toggle);
                Key(UiKey.Space, true);
                var beforeRelease = selection.Value;
                Key(UiKey.Space, false);
                check(!beforeRelease && selection.Value && Node(toggle).Checked == true, $"{type.Name} toggle reports the keyboard-activated state");

                Key(UiKey.Space, true);
                Key(UiKey.Tab, true, KeyModifiers.Shift);
                Key(UiKey.Tab, false, KeyModifiers.Shift);
                Key(UiKey.Space, false);
                check(selection.Value && clicks == before + 1 && Node(action).Focused,
                    $"{type.Name} cancels the held toggle when focus moves to its neighbor");

                Request(toggle, UiAccessibilityAction.Toggle);
                var afterAccessibility = selection.Value;
                var target = Node(toggle).Bounds;
                Press(new(target.X + 2, target.Y + target.Height / 2));
                check(!afterAccessibility && selection.Value, $"{type.Name} supports the assigned accessibility action and the padded pointer target");
            }

            void Key(UiKey key, bool down, KeyModifiers modifiers = KeyModifiers.None) =>
                Frame(idle with { KeyEvents = [new UiKeyEvent(key, down, modifiers)] });

            void Focus(string label)
            {
                Request(label, UiAccessibilityAction.Focus);
                if (!Node(label).Focused)
                    throw new InvalidOperationException($"Focus did not reach {label}.");
            }

            void Request(string label, UiAccessibilityAction action)
            {
                var item = tree.CaptureSnapshot().Elements.Single(entry => entry.Node.Name == label);
                if (tree.RequestAction(item.Node.Id, item.RuntimeId, action, wait: false) != UiAccessibilityResult.Success)
                    throw new InvalidOperationException($"{label} rejected {action}.");
                Frame();
            }
        }

        void CheckStandardFaces()
        {
            var value = new UiState<bool>(false);
            var inherited = new UiColor(26, 105, 155);
            using var standard = Material.ProvideTextStyle(Dux.Row(row,
                Material.IconButton("Standard icon action", Material3Symbol.Add, () => clicks++),
                Material.FilledIconButton("Standard filled action", Material3Symbol.Add, () => clicks++),
                Material.FilledTonalIconButton("Standard tonal action", Material3Symbol.Add, () => clicks++),
                Material.OutlinedIconButton("Standard outlined action", Material3Symbol.Add, () => clicks++),
                Material.IconToggleButton("Standard icon toggle", Material3Symbol.Add, value.Binding),
                Material.FilledIconToggleButton("Standard filled toggle", Material3Symbol.Add, value.Binding),
                Material.FilledTonalIconToggleButton("Standard tonal toggle", Material3Symbol.Add, value.Binding),
                Material.OutlinedIconToggleButton("Standard outlined toggle", Material3Symbol.Add, value.Binding)),
                new UiTextDefaults(Color: inherited));
            active = standard;
            foreach (var dark in new[] { false, true })
            {
                var design = dark ? Material3Theme.Dark : Material3Theme.Light;
                var colors = dark ? Material3Theme.DarkColors : Material3Theme.LightColors;
                fixture.Context.SetDesign(design);
                value.Value = false;
                var resting = Frame();
                var backdrop = design.Theme.WindowBg;
                var tonal = colors.SecondaryContainer ?? colors.PrimaryContainer;
                var onTonal = colors.OnSecondaryContainer ?? colors.OnPrimaryContainer;
                var inverse = colors.InverseSurface ?? colors.OnSurface;
                var inverseInk = colors.InverseOnSurface ?? colors.Surface;
                var secondary = colors.Secondary ?? colors.Primary;
                var onSecondary = colors.OnSecondary ?? colors.OnPrimary;
                (string Label, UiColor Fill, UiColor Ink, UiColor CheckedFill, UiColor CheckedInk, bool Toggle)[] defaults =
                [
                    ("Standard icon action", backdrop, inherited, backdrop, inherited, false),
                    ("Standard filled action", colors.Primary, colors.OnPrimary, colors.Primary, colors.OnPrimary, false),
                    ("Standard tonal action", tonal, onTonal, tonal, onTonal, false),
                    ("Standard outlined action", backdrop, inherited, backdrop, inherited, false),
                    ("Standard icon toggle", backdrop, inherited, backdrop, colors.Primary, true),
                    ("Standard filled toggle", colors.SurfaceContainer, colors.OnSurfaceVariant ?? colors.OnSurface, colors.Primary, colors.OnPrimary, true),
                    ("Standard tonal toggle", tonal, onTonal, secondary, onSecondary, true),
                    ("Standard outlined toggle", backdrop, inherited, inverse, inverseInk, true)
                ];
                value.Value = true;
                var toggled = Frame();
                foreach (var sample in defaults)
                {
                    var node = Node(sample.Label);
                    var bounds = node.Bounds;
                    check(node.Role == (sample.Toggle ? UiAccessibilityRole.Checkbox : UiAccessibilityRole.Button) &&
                        node.Checked == (sample.Toggle ? true : null) && bounds.Width == 48 && bounds.Height == 48 &&
                        At(resting, bounds, 12, 29) == sample.Fill.Rgba && At(resting, bounds, 24, 24) == sample.Ink.Rgba &&
                        At(toggled, bounds, 12, 29) == sample.CheckedFill.Rgba && At(toggled, bounds, 24, 24) == sample.CheckedInk.Rgba,
                        $"{sample.Label} has the reference palette, target and accessibility state (dark={dark})");
                }
                var filled = Node("Standard filled action").Bounds;
                var outlined = Node("Standard outlined toggle").Bounds;
                var point = new UiVector2(filled.X + 24, filled.Y + 24);
                var contact = idle with { MousePosition = point, LeftMouseDown = true, IsTouchContact = true };
                Frame(contact with { LeftMousePressed = true });
                var pressing = Frame(contact, time: .2f);
                check(At(pressing, filled, 7, 7) == backdrop.Rgba && At(pressing, filled, 12, 29) != colors.Primary.Rgba &&
                    At(toggled, outlined, 7, 7) == backdrop.Rgba && At(toggled, outlined, 24, 4) != inherited.Rgba,
                    $"The default outline stays round through press and selection while the ripple is visible (dark={dark})");
                Frame(contact with { LeftMouseDown = false, LeftMouseReleased = true });
                var disabledFrame = Frame(disabled: true, time: .5f);
                var disabledFill = Material3Theme.Blend(backdrop, colors.OnSurface, 26 / 255f).Rgba;
                var disabledContent = Material3Theme.Blend(backdrop, inherited, 97 / 255f).Rgba;
                var standardIcon = Node("Standard icon action");
                var disabledFillPixel = At(disabledFrame, filled, 12, 29);
                var disabledContentPixel = At(disabledFrame, standardIcon.Bounds, 24, 18);
                check(!standardIcon.Enabled && !Node("Standard filled action").Enabled &&
                    NearColor(disabledFillPixel, disabledFill) && NearColor(disabledContentPixel, disabledContent),
                    $"Disabled default icons use the reference opacity and expose their disabled state (dark={dark}; fill {disabledFillPixel:X8}/{disabledFill:X8}; glyph {disabledContentPixel:X8}/{disabledContent:X8})");
            }
            fixture.Context.SetDesign(Material3Theme.Light);
        }

        void CheckFocusAndPressFeedback()
        {
            var focus = new UiInteractionSource();
            var value = new UiState<bool>(false);
            var feedback = new Material3IconButtonOptions
            {
                InteractionSource = focus,
                Colors = new(Container: off, Content: checkedInk, CheckedContainer: off, CheckedContent: checkedInk)
            };
            (string Label, Func<Material3IconButtonOptions, UiWidget> Create, bool Toggle)[] faces =
            [
                ("Basic action", o => Material.IconButton("Basic action", Material3Symbol.Add, () => clicks++, o), false),
                ("Filled action", o => Material.FilledIconButton("Filled action", Material3Symbol.Add, () => clicks++, o), false),
                ("Tonal action", o => Material.FilledTonalIconButton("Tonal action", Material3Symbol.Add, () => clicks++, o), false),
                ("Outlined action", o => Material.OutlinedIconButton("Outlined action", Material3Symbol.Add, () => clicks++, o), false),
                ("Basic toggle", o => Material.IconToggleButton("Basic toggle", Material3Symbol.Add, value.Binding, o), true),
                ("Filled toggle", o => Material.FilledIconToggleButton("Filled toggle", Material3Symbol.Add, value.Binding, o), true),
                ("Tonal toggle", o => Material.FilledTonalIconToggleButton("Tonal toggle", Material3Symbol.Add, value.Binding, o), true),
                ("Outlined toggle", o => Material.OutlinedIconToggleButton("Outlined toggle", Material3Symbol.Add, value.Binding, o), true)
            ];
            foreach (var (label, create, isToggle) in faces)
            {
                value.Value = false;
                using var face = create(feedback);
                active = face;
                var clean = Frame();
                var bounds = Node(label).Bounds;
                using (focus.Begin(UiInteraction.Focus))
                {
                    Frame();
                    var focused = Frame(time: .2f);
                    var expected = Material3Theme.Blend(off, checkedInk, 26 / 255f).Rgba;
                    check(NearColor(At(focused, bounds, 12, 29), expected), $"{label} paints the default 10 percent focus layer");
                }
                Frame();
                Frame(time: .2f);
                var point = new UiVector2(bounds.X + 12, bounds.Y + 29);
                var priorClicks = clicks;
                var contact = idle with { MousePosition = point, LeftMouseDown = true, IsTouchContact = true };
                Frame(contact with { LeftMousePressed = true });
                var wave = Frame(contact, time: .024f);
                check(At(wave, bounds, 12, 29) != At(clean, bounds, 12, 29) &&
                    At(wave, bounds, 38, 29) == At(clean, bounds, 38, 29) && At(wave, bounds, 1, 1) == paper.Rgba,
                    $"{label} starts the ripple at the off-center contact and clips it to the face");
                Frame(contact with { LeftMouseDown = false, LeftMouseReleased = true });
                var settled = Frame(time: .5f);
                check(At(settled, bounds, 12, 29) == off.Rgba && (isToggle ? value.Value : clicks == priorClicks + 1),
                    $"{label} retires the wave and sends one activation when released");
            }

            using var ring = Material.FilledIconButton("Inset focus", Material3Symbol.Add, () => { }, feedback with
            {
                FocusIndication = Material3IconButtonFocusIndication.InsetRing
            });
            active = ring;
            Frame();
            using var ringFocus = focus.Begin(UiInteraction.Focus);
            Frame();
            var withRing = Frame(time: .4f);
            var ringBounds = Node("Inset focus").Bounds;
            var strokes = Enumerable.Range(4, 7).Select(y => At(withRing, ringBounds, 24, y)).ToArray();
            var interior = At(withRing, ringBounds, 12, 29);
            check(strokes.Any(color => NearColor(color, (palette.Secondary ?? palette.Primary).Rgba, tolerance: 7)) &&
                strokes.Any(color => NearColor(color, (palette.OnSecondary ?? palette.OnPrimary).Rgba, tolerance: 7)) && interior == off.Rgba,
                $"An opt-in inset focus ring shows both strokes and preserves the interior ({string.Join(", ", strokes.Select(color => color.ToString("X8")))}; {interior:X8})");
        }

        void CheckCornerReversal()
        {
            var input = new UiInteractionSource();
            using var face = Material.FilledIconButton("Reversing icon", Material3Symbol.Add, () => { },
                new Material3IconButtonOptions(Material3ButtonSize.Medium)
                {
                    InteractionSource = input, Colors = new(Container: off, Content: checkedInk),
                    Shapes = new(Rest: new(new(28), new(28), new(28), new(28)),
                        Pressed: new(new(4), new(4), new(4), new(4)))
                });
            active = face;
            var rest = Frame();
            var bounds = Node("Reversing icon").Bounds;
            byte[] beforeRelease;
            using (input.Begin(UiInteraction.Press))
            {
                Frame();
                beforeRelease = Frame(time: .028f);
            }
            var release = Frame(time: 0);
            var coasting = Frame(time: .012f);
            var returned = Frame(time: .47f);
            var before = InkEdge(beforeRelease);
            var atRelease = InkEdge(release);
            var after = InkEdge(coasting);
            check(atRelease == before && after < before && InkEdge(returned) == InkEdge(rest),
                $"Reversing the corner spring keeps the contour and its incoming momentum before returning ({before}; {atRelease}; {after})");

            using var differentShape = Material.FilledIconButton("Cut pressed shape", Material3Symbol.Add, () => { },
                new Material3IconButtonOptions(Material3ButtonSize.Medium)
                {
                    InteractionSource = input, Colors = new(Container: off, Content: checkedInk),
                    Shapes = new(Rest: new(new(28), new(28), new(28), new(28)),
                        Pressed: new(new(4), new(4), new(4), new(4))) { PressedKind = Material3ButtonCornerKind.Cut }
                });
            active = differentShape;
            var round = Frame();
            var cutBounds = Node("Cut pressed shape").Bounds;
            using (input.Begin(UiInteraction.Press))
                check(At(round, cutBounds, 4, 4) == paper.Rgba &&
                    At(Frame(time: 0), cutBounds, 4, 4) != paper.Rgba,
                    "An icon button snaps to its cut outline on the first pressed frame");

            int InkEdge(byte[] pixels)
            {
                var threshold = ((off.Rgba & 255) + (paper.Rgba & 255)) / 2;
                return Enumerable.Range(0, 28).First(x => (At(pixels, bounds, x, 3) & 255) < threshold);
            }
        }

        byte[] Frame(UiInputState? input = null, float time = .016f, bool disabled = false) => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, height), ui.GetStyle().WindowBg, ui.WhiteTextureId);
            ui.BeginDisabled(disabled);
            try { active.Render(ui); }
            finally { ui.EndDisabled(); }
        }, input ?? idle, deltaTime: time);

        void Press(UiVector2 point)
        {
            Frame(idle with { MousePosition = point, LeftMousePressed = true, LeftMouseDown = true });
            Frame(idle with { MousePosition = point, LeftMouseReleased = true });
        }

        UiAccessibilityNode Node(string name) => tree.CaptureSnapshot().Elements.Single(entry => entry.Node.Name == name).Node;

        static uint At(byte[] pixels, UiRect box, int x, int y)
            => BinaryPrimitives.ReadUInt32LittleEndian(pixels.AsSpan((((int)box.Y + y) * width + (int)box.X + x) * 4, 4));

        static bool NearColor(uint actual, uint expected, int tolerance = 1)
        {
            for (var shift = 0; shift < 24; shift += 8)
                if (Math.Abs((int)((actual >> shift) & 255) - (int)((expected >> shift) & 255)) > tolerance)
                    return false;
            return true;
        }

        static UiVector2 FaceSize(byte[] pixels, UiRect target, UiColor fill, UiColor background)
        {
            // On the antialiased edge, mark samples with at least half of the face color's coverage.
            var threshold = ((fill.Rgba & 255) + (background.Rgba & 255)) / 2;
            var left = (int)target.Width;
            var right = -1;
            var top = (int)target.Height;
            var bottom = -1;
            for (var y = 0; y < target.Height; y++)
            for (var x = 0; x < target.Width; x++)
            {
                if ((At(pixels, target, x, y) & 255) > threshold)
                    continue;
                left = Math.Min(left, x);
                right = Math.Max(right, x);
                top = Math.Min(top, y);
                bottom = Math.Max(bottom, y);
            }
            return new(right - left + 1, bottom - top + 1);
        }
    }
}

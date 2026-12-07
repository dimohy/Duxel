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

        byte[] Frame(UiInputState? input = null, float time = .016f) => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, height), paper, ui.WhiteTextureId);
            active.Render(ui);
        }, input ?? idle, deltaTime: time);

        void Press(UiVector2 point)
        {
            Frame(idle with { MousePosition = point, LeftMousePressed = true, LeftMouseDown = true });
            Frame(idle with { MousePosition = point, LeftMouseReleased = true });
        }

        UiAccessibilityNode Node(string name) => tree.CaptureSnapshot().Elements.Single(entry => entry.Node.Name == name).Node;

        static uint At(byte[] pixels, UiRect box, int x, int y)
            => BinaryPrimitives.ReadUInt32LittleEndian(pixels.AsSpan((((int)box.Y + y) * width + (int)box.X + x) * 4, 4));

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

using System.Buffers.Binary;
using Duxel.Core;
using Duxel.Material3;

internal static class Material3ToggleButtonSizesTests
{
    internal static void Run(Action<bool, string> check)
    {
        const int width = 560, height = 220;
        const string label = "적용 · Apply";
        var palette = Material3Theme.LightColors;
        var paper = new UiColor(221, 232, 219);
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetDesign(Material3Theme.Light);
        fixture.Context.SetAccessibilityTree(tree);
        (Func<string, UiBinding<bool>, Material3ButtonOptions, UiWidget> Factory, UiColor Off, UiColor On)[] styles =
        [
            (Material.ToggleButton, palette.SurfaceContainer, palette.Primary),
            (Material.ElevatedToggleButton, palette.SurfaceContainerLow!.Value, palette.Primary),
            (Material.FilledTonalToggleButton, palette.SecondaryContainer!.Value, palette.Secondary!.Value),
            (Material.OutlinedToggleButton, paper, palette.InverseSurface!.Value)
        ];
        var sizes = Enum.GetValues<Material3ButtonSize>();
        float[] faceHeights = [32, 40, 56, 96, 136];
        float[] squareRadii = [12, 12, 16, 28, 28];
        for (var style = 0; style < styles.Length; style++)
        for (var index = 0; index < sizes.Length; index++)
        {
            var (factory, off, on) = styles[style];
            var selected = new UiState<bool>(false);
            using var control = factory(label, selected.Binding, new(sizes[index], LeadingIcon: Material3Symbol.Check));
            void Draw(UiImmediateContext ui) => Scene(ui, control);
            using var resting = fixture.Build(Draw, null, prefersReducedMotion: true);
            var initial = Element();
            var bounds = initial.Node.Bounds;
            var px = (int)bounds.X + 8;
            var py = (int)(bounds.Y + bounds.Height * .5f);
            var restingPixels = fixture.Render(resting);
            var action = tree.RequestAction(initial.Node.Id, initial.RuntimeId, UiAccessibilityAction.Toggle, wait: false);
            using var active = fixture.Build(Draw, null, prefersReducedMotion: true);
            var primitive = Fill(active, on);
            check(initial.Node.Role == UiAccessibilityRole.Checkbox && initial.Node.Checked == false && selected.Value &&
                action == UiAccessibilityResult.Success && Element().Node.Checked == true && Element().Node.Bounds == bounds &&
                bounds.Height == Math.Max(48, faceHeights[index]) && Pixel(restingPixels, px, py) == off.Rgba &&
                primitive.Rect.Height == faceHeights[index] && primitive.CornerRadius == squareRadii[index],
                $"Toggle style {style} at {sizes[index]} uses the official palette, face, checked corners and accessibility action");
        }

        var value = new UiState<bool>(false);
        var source = new UiInteractionSource();
        using (var normal = Material.ToggleButton(label, value.Binding, new(Material3ButtonSize.Small, LeadingIcon: Material3Symbol.Add)))
        using (var compact = Material.ToggleButton(label, value.Binding, new(Material3ButtonSize.Small, LeadingIcon: Material3Symbol.Add)
            { PrecisionPointerSizing = true, InteractionSource = source }))
        {
            UiRect wide;
            using (fixture.Build(ui => Scene(ui, normal))) { wide = Element().Node.Bounds; }
            using (var frame = fixture.Build(ui => Scene(ui, compact)))
            {
                var bounds = Element().Node.Bounds;
                check(wide.Width - bounds.Width == 4 && bounds.Height == 48 &&
                    Fill(frame, palette.SurfaceContainer).Rect.Height == 36,
                    "The precision-pointer small toggle uses 12 DIP leading padding and a centered 36 DIP face");
            }
            using var press = source.Begin(UiInteraction.Press);
            using (fixture.Build(ui => Scene(ui, compact))) { }
            using (var frame = fixture.Build(ui => Scene(ui, compact), null, deltaTime: .04f))
                check(Fill(frame, palette.SurfaceContainer).CornerRadius is > 8 and < 18 && !value.Value,
                    "A shared press animates the small toggle towards its pressed outline without activating it");
            using (var frame = fixture.Build(ui => Scene(ui, compact), null, prefersReducedMotion: true))
                check(Fill(frame, palette.SurfaceContainer).CornerRadius == 8,
                    "Reduced motion immediately reaches the pressed toggle corners");
        }

        using (var classic = Material.Button(label, static () => { }))
        {
            void Draw(UiImmediateContext ui) => Scene(ui, classic);
            using (fixture.Build(Draw)) { }
            var rect = Element().Node.Bounds;
            var point = new UiVector2(rect.X + rect.Width / 2, rect.Y + rect.Height / 2);
            var mouse = new UiInputState(point, true, false, true, false, false, false, 0, 0, [], [], default, default);
            using var down = fixture.Build(Draw, mouse, prefersReducedMotion: true);
            check(Fill(down, palette.Primary).CornerRadius == 20,
                "The classic action button keeps its pill outline while held");
            using (fixture.Build(Draw, mouse with { LeftMouseDown = false, LeftMousePressed = false, LeftMouseReleased = true })) { }
        }

        void Scene(UiImmediateContext ui, UiWidget button)
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, height), paper, ui.WhiteTextureId);
            button.Render(ui);
        }

        UiAccessibilityElement Element() => tree.CaptureSnapshot().Elements.Single(x => x.Node.Name == label);

        static UiRectFilledPrimitive Fill(UiDrawData frame, UiColor color) => frame.DrawLists
            .Where(list => list.RectFilledPrimitives is not null).SelectMany(list => list.RectFilledPrimitives!)
            .First(primitive => primitive.Color == color && primitive.Rect.Width > 35 && primitive.Rect.Height >= 32);

        static uint Pixel(byte[] frame, int x, int y) =>
            BinaryPrimitives.ReadUInt32LittleEndian(frame.AsSpan((y * width + x) * 4, 4));
    }
}

using System.Buffers.Binary;
using Duxel.Core;
using Duxel.Material3;

internal static class Material3RippleRenderingTests
{
    internal static void Run(string output, Action<bool, string> check)
    {
        CheckRippleThemes(check);
        RunAndroidSurface(output, check);
        const int width = 500;
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, 160));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        var clicks = 0;
        var selected = new UiState<bool>(false);

        foreach (var dark in new[] { false, true })
        {
            fixture.Context.SetDesign(dark ? Material3Theme.Dark : Material3Theme.Light);
            const string label = "Open the shared folder report";
            var previousClicks = clicks;
            using var button = Material.Button(label, () => clicks++);
            void Draw(UiImmediateContext ui)
            {
                ui.EnableRootViewportContentLayout(contentPadding: 8);
                ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, 120), ui.GetStyle().WindowBg, ui.WhiteTextureId);
                button.Render(ui);
            }
            var rest = fixture.Capture(Draw);
            var bounds = tree.CaptureSnapshot().Elements.Single(x => x.Node.Name == label).Node.Bounds;
            var origin = new UiVector2(bounds.X + 13, bounds.Y + bounds.Height * .5f);
            var opposite = new UiVector2(bounds.X + bounds.Width - 13, origin.Y);

            using (fixture.Build(Draw, Pointer(origin, down: true, pressed: true))) { }
            byte[] early;
            UiRectFilledPrimitive wave;
            using (var frame = fixture.Build(Draw, Pointer(origin, released: true)))
            {
                var waves = Waves(frame);
                if (waves.Length != 1)
                    throw new InvalidOperationException($"Expected one release wave at {origin} in {bounds}, got {waves.Length}. " +
                        $"Activations={clicks - previousClicks}, deadline={fixture.Context.State.NextScheduledFrameTimeSeconds}. " +
                        $"Primitive radii: {string.Join(", ", Primitives(frame).Select(item => item.CornerRadius))}.");
                wave = waves[0];
                early = fixture.Render(frame);
            }
            check(clicks == previousClicks + 1 && Center(wave).X > origin.X && Center(wave).X < origin.X + bounds.Width * .05f &&
                ChannelAlpha(wave.Color) == 26, $"A quick tap shows the full press opacity at its interpolated origin (dark={dark})");
            check(Pixel(early, (int)origin.X, (int)origin.Y - 10) != Pixel(rest, (int)origin.X, (int)origin.Y - 10) &&
                Pixel(early, (int)opposite.X, (int)opposite.Y - 10) == Pixel(rest, (int)opposite.X, (int)opposite.Y - 10) &&
                Pixel(early, (int)bounds.X + 1, (int)bounds.Y + 4) == Pixel(rest, (int)bounds.X + 1, (int)bounds.Y + 4),
                $"The ripple starts at the touch and stays within the pill edge (dark={dark})");
            fixture.WriteCapturePng(Path.Combine(output, dark ? "material-button-ripple-dark.png" : "material-button-ripple-light.png"), early);

            using (fixture.Build(Draw, Pointer(opposite, down: true, pressed: true))) { }
            using (var frame = fixture.Build(Draw, Pointer(opposite, released: true)))
            {
                var waves = Waves(frame);
                check(waves.Length == 2 && Center(waves[0]).X < Center(waves[1]).X && clicks == previousClicks + 2,
                    $"Rapid taps keep both waves and fire one action per tap (dark={dark})");
            }
            for (var i = 0; i < 9; i++)
                using (fixture.Build(Draw)) { }
            using (var frame = fixture.Build(Draw))
                check(Waves(frame).All(item => ChannelAlpha(item.Color) == 26) && Waves(frame).Length == 2,
                    $"Release keeps full opacity until expansion finishes (dark={dark})");
            for (var i = 0; i < 7; i++)
                using (fixture.Build(Draw)) { }
            using (var frame = fixture.Build(Draw))
                check(Waves(frame) is [var first, var second] && ChannelAlpha(first.Color) < 26 && ChannelAlpha(second.Color) < 26 &&
                    Math.Abs(Center(second).X - (bounds.X + bounds.Width * .5f)) < .05f &&
                    Math.Abs((-second.CornerRadius) - (float.Hypot(bounds.Width, bounds.Height - 8) * .5f + 10)) < .05f,
                    $"Completed expansion reaches the center and reference radius before fading (dark={dark})");
            for (var i = 0; i < 12; i++)
                using (fixture.Build(Draw)) { }
            using (var frame = fixture.Build(Draw))
                check(Waves(frame).Length == 0 && fixture.Context.State.NextScheduledFrameTimeSeconds is null,
                    $"The completed ripple returns to event waiting (dark={dark})");
            using (var frame = fixture.Build(Draw, Pointer(origin, down: true, pressed: true), prefersReducedMotion: true))
                check(Waves(frame).Length == 0 && fixture.Context.State.NextScheduledFrameTimeSeconds is null &&
                    Pixel(fixture.Render(frame), (int)origin.X, (int)origin.Y - 10) != Pixel(rest, (int)origin.X, (int)origin.Y - 10),
                    $"Reduced motion uses a static press layer and does not request animation (dark={dark})");
            using (fixture.Build(Draw, Pointer(origin, released: true), prefersReducedMotion: true)) { }
        }

        CheckVariant(Material.FilledIconButton("Add report", Material3Symbol.Add, () => clicks++), "Add report");
        CheckVariant(Material.OutlinedToggleButton("Keep reports", selected.Binding), "Keep reports", () => selected.Value);
        CheckVariant(Material.SmallFloatingActionButton("Select report", Material3Symbol.Check, () => clicks++), "Select report");
        CheckVariant(Material.Surface("Open report", Dux.SizedBox(Material.Text("Open report"), width: 196, height: 32),
            () => clicks++, new(CornerRadius: 18)), "Open report", touch: false);
        CheckActionChip(nameof(Material.AssistChip), Material.AssistChip);
        CheckActionChip(nameof(Material.ElevatedAssistChip), Material.ElevatedAssistChip);
        CheckActionChip(nameof(Material.SuggestionChip), Material.SuggestionChip);
        CheckActionChip(nameof(Material.ElevatedSuggestionChip), Material.ElevatedSuggestionChip);
        CheckSelectionChip(nameof(Material.FilterChip), Material.FilterChip);
        CheckSelectionChip(nameof(Material.ElevatedFilterChip), Material.ElevatedFilterChip);
        CheckSelectionChip(nameof(Material.InputChip), Material.InputChip);
        CheckFabElevation(extended: false);
        CheckFabElevation(extended: true);
        CheckStandardFab(Material.SmallFloatingActionButton, 40, 12, 24);
        CheckStandardFab(Material.FloatingActionButton, 56, 16, 24);
        CheckStandardFab(Material.MediumFloatingActionButton, 80, 20, 28);
        CheckStandardFab(Material.LargeFloatingActionButton, 96, 28, 36);
        CheckToggleFabEffects();
        CheckCustomFab();
        CheckCustomFabSlot();
        CheckFabPolygon();
        CheckTextOnlyFab(Material.ExtendedFloatingActionButton, 80, 56);
        CheckTextOnlyFab(Material.SmallExtendedFloatingActionButton, 56, 56);
        CheckTextOnlyFab(Material.MediumExtendedFloatingActionButton, 80, 80);
        CheckTextOnlyFab(Material.LargeExtendedFloatingActionButton, 96, 96);
        CheckSizedFabContent();
        CheckBaselineFabMotion(rightToLeft: false);
        CheckBaselineFabMotion(rightToLeft: true);
        foreach (var direction in new[] { false, true })
        {
            CheckExpandableFab(Material.SmallExtendedFloatingActionButton, 56, direction);
            CheckExpandableFab(Material.MediumExtendedFloatingActionButton, 80, direction);
            CheckExpandableFab(Material.LargeExtendedFloatingActionButton, 96, direction);
        }
        CheckBaselineFabEntryAlpha();
        CheckExpressiveFabReversal();
        CheckFabMinimumTarget();
        CheckFabVisibility(rightToLeft: false);
        CheckFabVisibility(rightToLeft: true);

        void CheckFabElevation(bool extended)
        {
            const string label = "Create report";
            using var fab = extended
                ? Material.ExtendedFloatingActionButton(label, Material3Symbol.Add, () => clicks++)
                : Material.FloatingActionButton(label, Material3Symbol.Add, () => clicks++);
            void Draw(UiImmediateContext ui)
            {
                ui.EnableRootViewportContentLayout(contentPadding: 22);
                ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, 120), new(215, 216, 227), ui.WhiteTextureId);
                fab.Render(ui);
            }

            using var idle = fixture.Build(Draw);
            var rest = fixture.Render(idle);
            var bounds = tree.CaptureSnapshot().Elements.Single(x => x.Node.Name == label).Node.Bounds;
            var shadow = Shadow(idle);
            var x = (int)(bounds.X + bounds.Width / 2);
            var bottom = (int)(bounds.Y + bounds.Height);
            check(shadow.Rect == bounds && shadow.BorderThickness == 9 &&
                Red(rest, x, bottom + 4) < Red(rest, x, bottom + 12) &&
                Red(rest, x, bottom + 12) < Red(rest, x, bottom + 29),
                $"FAB paints a soft 6 DIP shadow beyond its unchanged hit box (extended={extended})");
            var mouse = Pointer(new(x, bounds.Y + 20)) with { IsTouchContact = false };
            using (fixture.Build(Draw, mouse)) { }
            byte[] hovering;
            using (var halfway = fixture.Build(Draw, mouse, deltaTime: .05f))
                check(Shadow(halfway).BorderThickness is > 9 and < 12 && halfway.TextureUpdates.Count == 0,
                    $"FAB animates elevation without uploading a shadow texture (extended={extended})");
            using (var elevated = fixture.Build(Draw, mouse, deltaTime: .15f))
            {
                hovering = fixture.Render(elevated);
                check(Shadow(elevated).BorderThickness == 12 && Red(hovering, x, bottom + 9) < Red(rest, x, bottom + 9),
                    $"Hover raises FAB shadow elevation to 8 DIP (extended={extended})");
            }
            fixture.WriteCapturePng(Path.Combine(output, $"fab-shadow-hover-{extended}.png"), hovering);
            var previousClicks = clicks;
            using (fixture.Build(Draw, mouse with { LeftMouseDown = true, LeftMousePressed = true })) { }
            using (var held = fixture.Build(Draw, mouse with { LeftMouseDown = true }, deltaTime: .15f))
                check(Shadow(held).BorderThickness == 9 && Waves(held).Length == 1,
                    $"A held FAB returns to 6 DIP and draws a bounded ripple (extended={extended})");
            using (fixture.Build(Draw, mouse with { LeftMouseReleased = true })) { }
            var shadowPoint = new UiVector2(x, bottom + 7);
            using (fixture.Build(Draw, Pointer(shadowPoint, down: true, pressed: true))) { }
            using (var released = fixture.Build(Draw, Pointer(shadowPoint, released: true), prefersReducedMotion: true))
                check(clicks == previousClicks + 1 && Shadow(released).BorderThickness == 9 &&
                    fixture.Context.State.NextScheduledFrameTimeSeconds is null,
                    $"The FAB shadow cannot be clicked and reduced motion settles its elevation (extended={extended})");
        }

        void CheckToggleFabEffects()
        {
            const string label = "Toggle file options";
            var value = new UiState<bool>(false);
            using var toggle = Material.ToggleFloatingActionButton(label, value.Binding, Material3FloatingActionButtonSize.Medium);
            void Draw(UiImmediateContext ui)
            {
                ui.EnableRootViewportContentLayout(contentPadding: 22);
                ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, 120), new(215, 216, 227), ui.WhiteTextureId);
                toggle.Render(ui);
            }

            using var idle = fixture.Build(Draw);
            var bounds = tree.CaptureSnapshot().Elements.Single(x => x.Node.Name == label).Node.Bounds;
            var shadow = Shadow(idle);
            var origin = new UiVector2(bounds.X + bounds.Width / 2, bounds.Y + 12);
            using (fixture.Build(Draw, Pointer(origin, down: true, pressed: true))) { }
            using (fixture.Build(Draw, Pointer(origin, released: true))) { }
            using (var animating = fixture.Build(Draw, null, deltaTime: .06f))
            {
                var moved = Shadow(animating);
                check(moved.Rect.Width is > 56 and < 80 && moved.CornerRadius > shadow.CornerRadius &&
                    moved.BorderThickness == shadow.BorderThickness && animating.TextureUpdates.Count == 0,
                    "Toggle FAB shadow follows the intermediate shape at fixed elevation without texture updates");
            }
            using var settled = fixture.Build(Draw, null, deltaTime: .19f);
            var checkedShadow = Shadow(settled);
            var waves = Waves(settled);
            check(value.Value && checkedShadow.Rect.Width == 56 && checkedShadow.CornerRadius == 28 &&
                checkedShadow.BorderThickness == 9 && waves is [var wave] &&
                MathF.Abs(-wave.CornerRadius - float.Hypot(40, 40)) < .05f,
                "Toggle FAB retains its initial diagonal ripple radius while the checked shadow reshapes");
            check(tree.CaptureSnapshot().Elements.Single(x => x.Node.Name == label).Node.Bounds == bounds,
                "Toggle FAB retains its original accessible bounds when its shadow and ripple animate");
            fixture.WriteCapturePng(Path.Combine(output, "toggle-fab-ripple-shadow.png"), fixture.Render(settled));
        }

        static UiRectFilledPrimitive Shadow(UiDrawData data)
            => data.DrawLists.SelectMany(list => list.Commands
                .Where(command => command.PrimitiveDrawMode == (uint)UiRectGeometryVariant.SoftShadow)
                .Select(command => list.RectFilledPrimitives![(int)command.IndexOffset])).Single();

        static byte Red(byte[] frame, int x, int y) => (byte)Pixel(frame, x, y);

        void CheckStandardFab(Func<string, Material3Symbol, Action, UiWidget> factory, int edge, int radius, int icon)
        {
            const string name = "Primary action button";
            using var button = factory(name, Material3Symbol.Add, () => clicks++);
            foreach (var (design, palette) in new[]
            {
                (Material3Theme.Light, Material3Theme.LightColors), (Material3Theme.Dark, Material3Theme.DarkColors),
                (Material3Theme.ExpressiveLight, Material3Theme.ExpressiveLightColors)
            })
            {
                fixture.Context.SetDesign(design);
                using var frame = fixture.Build(ui =>
                {
                    ui.EnableRootViewportContentLayout(contentPadding: 10);
                    button.Render(ui);
                });
                var item = tree.CaptureSnapshot().Elements.Single(x => x.Node.Name == name);
                var face = Shadow(frame).Rect;
                var artwork = fixture.Render(frame);
                var midX = (int)(face.X + edge * .5f);
                var midY = (int)(face.Y + edge * .5f);
                var horizontalInk = Enumerable.Range((int)face.X, edge).Count(x => Pixel(artwork, x, midY) == palette.OnPrimaryContainer.Rgba);
                check(face.Width == edge && face.Height == edge && item.Node.Role == UiAccessibilityRole.Button &&
                    item.Node.Bounds.Width == Math.Max(48, edge) && item.Node.Bounds.Height == Math.Max(48, edge) &&
                    Shadow(frame).CornerRadius == radius && Pixel(artwork, (int)face.X + 3, midY) == palette.PrimaryContainer.Rgba,
                    $"The {edge} DIP FAB paints the Material theme face and reserves its accessible hit target ({palette.OnPrimaryContainer})");
                check(MathF.Abs(horizontalInk - icon * .6f) < 1.5f && Pixel(artwork, midX, midY) == palette.OnPrimaryContainer.Rgba,
                    $"The {edge} DIP FAB centers its {icon} DIP icon ({horizontalInk} filled pixels)");
            }
            fixture.Context.SetDesign(Material3Theme.Dark);
        }

        void CheckCustomFabSlot()
        {
            const string name = "Wide artwork";
            var inherited = new UiColor(240, 64, 33);
            var custom = new UiColor(31, 82, 104);
            var interactions = new UiInteractionSource();
            using var button = new UiTextDefaultsProvider(
                Material.SmallFloatingActionButton(name, () => clicks++, new(
                    Icon: Dux.SizedBox(Material.Icon(Material3Symbol.Add, 24), width: 82, height: 62),
                    ContainerColor: custom, Elevation: Material3FabElevation.Lowered, InteractionSource: interactions)),
                new(Color: inherited));
            void Draw(UiImmediateContext ui)
            {
                ui.EnableRootViewportContentLayout(contentPadding: 12);
                button.Render(ui);
            }
            using var rest = fixture.Build(Draw);
            var face = Shadow(rest).Rect;
            var center = new UiVector2(face.X + face.Width * .5f, face.Y + face.Height * .5f);
            var pixels = fixture.Render(rest);
            check(face is { Width: 82, Height: 62 } && Shadow(rest).BorderThickness == 1.5f &&
                Pixel(pixels, (int)center.X, (int)center.Y) == inherited.Rgba,
                $"A custom FAB icon can determine the face size and inherits its enclosing content color ({face})");
            using var focus = interactions.Begin(UiInteraction.Focus);
            using var focused = fixture.Build(Draw, null, prefersReducedMotion: true);
            var focusedPixels = fixture.Render(focused);
            check(Pixel(focusedPixels, (int)face.X + 13, (int)center.Y) != Pixel(pixels, (int)face.X + 13, (int)center.Y) &&
                Shadow(focused).BorderThickness == 1.5f,
                "Default FAB focus uses a state layer without raising a lowered FAB");
        }

        void CheckCustomFab()
        {
            const string label = "Create a custom report";
            var source = new UiInteractionSource();
            var surface = new UiColor(27, 83, 103);
            var content = new UiColor(241, 217, 122);
            using var fab = Material.FloatingActionButton(label, () => clicks++, new Material3FabOptions(
                Content: Material.Icon(Material3Symbol.Add, 28), CornerRadius: 26, ContainerColor: surface,
                ContentColor: content, Elevation: new(2, 4, 5, 7), InteractionSource: source));
            void Draw(UiImmediateContext ui)
            {
                ui.EnableRootViewportContentLayout(contentPadding: 22);
                ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, 120), new(201, 206, 220), ui.WhiteTextureId);
                fab.Render(ui);
            }
            using var initial = fixture.Build(Draw);
            var artwork = fixture.Render(initial);
            var button = tree.CaptureSnapshot().Elements.Single(x => x.Node.Name == label);
            var bounds = button.Node.Bounds;
            var x = (int)bounds.X;
            var y = (int)bounds.Y;
            check(Shadow(initial) is { CornerRadius: 26, BorderThickness: 3 } &&
                Pixel(artwork, x + 28, y + 28) == content.Rgba && Pixel(artwork, x + 12, y + 28) == surface.Rgba &&
                Pixel(artwork, x + 1, y + 1) != surface.Rgba,
                "Custom FAB inherits icon color and applies the configured silhouette and resting elevation");
            fixture.WriteCapturePng(Path.Combine(output, "fab-custom-surface.png"), artwork);

            using var hover = source.Begin(UiInteraction.Hover);
            using (var raised = fixture.Build(Draw, null, prefersReducedMotion: true))
                check(Shadow(raised).BorderThickness == 10.5f, "A hoisted hover uses the custom FAB hover elevation");
            using (source.Begin(UiInteraction.Focus))
            {
                using (var focused = fixture.Build(Draw, null, prefersReducedMotion: true))
                    check(Shadow(focused).BorderThickness == 7.5f, "The most recent FAB interaction selects the focus elevation");
                using (source.Begin(UiInteraction.Press))
                using (var pressed = fixture.Build(Draw, null, prefersReducedMotion: true))
                    check(Shadow(pressed).BorderThickness == 6, "An overlapping press changes the custom FAB elevation");
            }
            using (var restored = fixture.Build(Draw, null, prefersReducedMotion: true))
                check(Shadow(restored).BorderThickness == 10.5f, "Releasing overlapping interactions restores the previous FAB elevation");
            var before = clicks;
            var invoked = tree.RequestAction(button.Node.Id, button.RuntimeId, UiAccessibilityAction.Invoke, wait: false);
            using (fixture.Build(Draw)) { }
            check(invoked == UiAccessibilityResult.Success && clicks == before + 1,
                "FAB custom content preserves the stock native button action");
        }

        void CheckTextOnlyFab(Func<string, Action, UiWidget> factory, int minimumWidth, int height)
        {
            const string label = "W";
            using var fab = factory(label, () => clicks++);
            var pixels = fixture.Capture(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 8);
                fab.Render(ui);
            });
            var button = tree.CaptureSnapshot().Elements.Single(x => x.Node.Name == label).Node;
            var bounds = button.Bounds;
            var y = (int)(bounds.Y + height * .5f);
            var x = (int)(bounds.X + minimumWidth * .5f);
            var fill = Pixel(pixels, x - 12, y);
            check(bounds.Width == minimumWidth && bounds.Height == height &&
                Enumerable.Range(x - 9, 19).Any(col => Pixel(pixels, col, y) != fill) &&
                Pixel(pixels, (int)bounds.X + 7, y) == Pixel(pixels, (int)(bounds.X + bounds.Width) - 8, y),
                $"The {minimumWidth}×{height} text-only extended FAB centers its text and preserves its minimum size");
            fixture.WriteCapturePng(Path.Combine(output, $"fab-text-only-{minimumWidth}-{height}.png"), pixels);
        }

        void CheckSizedFabContent()
        {
            const string label = "Styled extended action";
            UiWidget Content() => Dux.SizedBox(Material.Text("Apply"), width: 104, height: 24);
            UiWidget[] buttons =
            [
                Material.ExtendedFloatingActionButton(label + " 1", () => { }, new(Content: Content())),
                Material.SmallExtendedFloatingActionButton(label + " 2", () => { }, new(Content: Content()) { TextOnly = true }),
                Material.MediumExtendedFloatingActionButton(label + " 3", () => { }, new(Content: Content()) { TextOnly = true }),
                Material.LargeExtendedFloatingActionButton(label + " 4", () => { }, new(Content: Content()) { TextOnly = true }),
            ];
            var widths = new float[buttons.Length];
            for (var i = 0; i < buttons.Length; i++)
            {
                using var button = buttons[i];
                fixture.Capture(ui =>
                {
                    ui.EnableRootViewportContentLayout(contentPadding: 0);
                    button.Render(ui);
                });
                widths[i] = tree.CaptureSnapshot().Elements.Single(x => x.Node.Name == $"{label} {i + 1}").Node.Bounds.Width;
            }
            check(widths is [144, 136, 156, 160],
                $"Text content reserves 20, 16, 26 and 28 DIP on each side for the four extended sizes (widths: {string.Join(", ", widths)})");
        }

        void CheckBaselineFabMotion(bool rightToLeft)
        {
            const string label = "Show the complete filter settings";
            var expanded = new UiState<bool>(true);
            using var fab = Material.ExtendedFloatingActionButton(label, () => clicks++,
                new Material3FabOptions(Symbol: Material3Symbol.Add, Content: Dux.SizedBox(Material.Text(label), width: 220, height: 26),
                    Expanded: expanded.Binding));
            void Draw(UiImmediateContext ui)
            {
                ui.EnableRootViewportContentLayout(contentPadding: 12);
                using var direction = ui.BeginFluentProvider(null, direction: rightToLeft ? UiFlowDirection.RightToLeft : UiFlowDirection.Inherit);
                fab.Render(ui);
            }
            float BoundsWidth() => tree.CaptureSnapshot().Elements.Single(x => x.Node.Name == label).Node.Bounds.Width;
            fixture.Capture(Draw);
            var full = BoundsWidth();
            expanded.Value = false;
            fixture.Capture(Draw);
            var onExit = BoundsWidth();
            byte[] mid;
            using (var moving = fixture.Build(Draw, null, deltaTime: .065f))
            {
                var midWidth = BoundsWidth();
                var curve = new UiSpringCurve(.9, 700);
                var expected = 24 + 232 * (float)curve.Sample(1, 0, .065).Position;
                check(full == 292 && onExit == 256 && MathF.Abs(midWidth - expected) < .2f && midWidth > 56,
                    $"Baseline extended FAB switches padding and collapses the label using DefaultSpatial (RTL={rightToLeft}, width={midWidth:F1})");
                mid = fixture.Render(moving);
            }
            fixture.WriteCapturePng(Path.Combine(output, $"fab-baseline-collapse-{rightToLeft}.png"), mid);
            fixture.Capture(Draw, null, deltaTime: .6f);
            var compact = BoundsWidth();
            expanded.Value = true;
            fixture.Capture(Draw);
            var onEntry = BoundsWidth();
            fixture.Capture(Draw, null, deltaTime: .6f);
            check(compact == 56 && onEntry == 80 && BoundsWidth() == full &&
                fixture.Context.State.NextScheduledFrameTimeSeconds is null,
                $"Baseline extended FAB opens at its 80 DIP minimum and returns to event waiting (RTL={rightToLeft})");
        }

        void CheckExpandableFab(Func<string, Action, Material3FabOptions, UiWidget> factory, int edge, bool rightToLeft)
        {
            const string label = "More file actions";
            const string customLabel = "선택한 파일에 적용할 작업";
            var expanded = new UiState<bool>(true);
            using var fab = factory(label, () => clicks++, new Material3FabOptions(
                Icon: Material.Icon(Material3Symbol.More), Content: Material.Text(customLabel),
                ContainerColor: new(86, 61, 114), ContentColor: new(255, 239, 255), Expanded: expanded.Binding));
            using var row = Dux.Row(new UiFlexOptions(Spacing: 18, MainAxisSize: UiMainAxisSize.Min), fab,
                Material.IconButton("Next action", Material3Symbol.Add, () => { }));
            using var layout = Dux.Column(new UiFlexOptions(MainAxisSize: UiMainAxisSize.Min), row);
            var background = new UiColor(218, 219, 229);
            void DrawBackground(UiImmediateContext ui)
            {
                ui.EnableRootViewportContentLayout(contentPadding: 22);
                ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, 160), background, ui.WhiteTextureId);
            }
            void DrawRow(UiImmediateContext ui)
            {
                using var direction = ui.BeginFluentProvider(null, direction: rightToLeft ? UiFlowDirection.RightToLeft : UiFlowDirection.Inherit);
                layout.Render(ui);
            }
            void Draw(UiImmediateContext ui)
            {
                DrawBackground(ui);
                DrawRow(ui);
            }

            UiAccessibilityElement Find(string name) => tree.CaptureSnapshot().Elements.Single(x => x.Node.Name == name);
            var full = fixture.Capture(Draw);
            var wide = Find(label);
            var sibling = Find("Next action").Node.Bounds;
            var nestedName = tree.CaptureSnapshot().Elements.Any(x => x.Node.Name == customLabel);
            var sampleX = (int)(wide.Node.Bounds.X + wide.Node.Bounds.Width / 2);
            var bottom = (int)(wide.Node.Bounds.Y + wide.Node.Bounds.Height);
            var clipped = fixture.Capture(ui =>
            {
                DrawBackground(ui);
                using var clip = new UiControlContext(ui).Clip(new(0, 0, width, bottom + 2));
                DrawRow(ui);
            });
            check(Red(full, sampleX, bottom + 4) < Red(full, sampleX, bottom + 29) &&
                Pixel(clipped, sampleX, bottom + 4) == background.Rgba,
                $"The {edge} DIP extended FAB shadow survives nested flex layouts and respects the inherited clip (RTL={rightToLeft})");
            expanded.Value = false;
            using (fixture.Build(Draw)) { }
            using (var animating = fixture.Build(Draw, null, deltaTime: .035f))
            {
                var changing = Find(label).Node.Bounds;
                check(changing.Width > edge && changing.Width < wide.Node.Bounds.Width && Shadow(animating).Rect == changing,
                    $"The {edge} DIP extended FAB animates the layout and shadow together (RTL={rightToLeft})");
            }
            var collapsed = fixture.Capture(Draw, null, deltaTime: .6f);
            var compact = Find(label);
            check(compact.Node.Bounds.Width == edge && compact.Node.Bounds.Height == edge && compact.RuntimeId == wide.RuntimeId &&
                sibling.X != Find("Next action").Node.Bounds.X && !nestedName,
                $"The {edge} DIP extended FAB collapses to the official size and keeps one accessible name (RTL={rightToLeft})");
            fixture.WriteCapturePng(Path.Combine(output, $"extended-fab-{edge}-expanded-{rightToLeft}.png"), full);
            fixture.WriteCapturePng(Path.Combine(output, $"extended-fab-{edge}-collapsed-{rightToLeft}.png"), collapsed);
            expanded.Value = true;
            using (var instant = fixture.Build(Draw, null, prefersReducedMotion: true))
            {
                var actualWidth = Find(label).Node.Bounds.Width;
                var creates = instant.TextureUpdates.Count(update => update.Kind == UiTextureUpdateKind.RenderPaintGroup);
                var deadline = fixture.Context.State.NextScheduledFrameTimeSeconds;
                check(actualWidth == wide.Node.Bounds.Width && creates == 0 && deadline is null,
                    $"Reduced motion restores the {edge} DIP extended layout in one frame (RTL={rightToLeft}, width={actualWidth}/{wide.Node.Bounds.Width}, paint groups={creates}, deadline={deadline})");
            }
        }

        void CheckBaselineFabEntryAlpha()
        {
            const string label = "Open report details";
            var show = new UiState<bool>(false);
            var fill = new UiColor(20, 25, 40);
            var red = new UiColor(245, 25, 40);
            using var fab = Material.ExtendedFloatingActionButton(label, static () => { }, new(
                Symbol: Material3Symbol.Add, ContainerColor: fill, ContentColor: fill, Expanded: show.Binding,
                Content: Material.Surface(Dux.SizedBox(width: 154, height: 26), new Material3SurfaceOptions(ContainerColor: red))));
            void Draw(UiImmediateContext ui)
            {
                ui.EnableRootViewportContentLayout(contentPadding: 8);
                fab.Render(ui);
            }
            using (fixture.Build(Draw)) { }
            show.Value = true;
            using (fixture.Build(Draw)) { }
            const float elapsed = .05f;
            using var entry = fixture.Build(Draw, null, deltaTime: elapsed);
            var face = Shadow(entry).Rect;
            var actual = Red(fixture.Render(entry), (int)face.X + 60, (int)(face.Y + face.Height * .5f));
            var opacity = 1 + (float)new UiSpringCurve(1, 1600).Sample(-1, 0, elapsed).Position;
            var expected = 20 + (245 - 20) * opacity;
            check(MathF.Abs(actual - expected) <= 3,
                $"Baseline extended FAB enters with the Material DefaultEffects opacity ({actual} vs {expected:F1})");
        }

        void CheckExpressiveFabReversal()
        {
            const string name = "Expressive action";
            fixture.Context.SetDesign(Material3Theme.ExpressiveLight);
            var show = new UiState<bool>(false);
            using var fab = Material.LargeExtendedFloatingActionButton(name, () => show.Value = !show.Value,
                new(Symbol: Material3Symbol.Add, Content: Dux.SizedBox(Material.Text("Save"), width: 140, height: 28), Expanded: show.Binding));
            void Draw(UiImmediateContext ui)
            {
                ui.EnableRootViewportContentLayout(contentPadding: 12);
                fab.Render(ui);
            }
            UiAccessibilityElement Element() => tree.CaptureSnapshot().Elements.Single(item => item.Node.Name == name);
            float CaptureWidth(float seconds = .016f)
            {
                using var frame = fixture.Build(Draw, null, deltaTime: seconds);
                return Shadow(frame).Rect.Width;
            }
            var compact = CaptureWidth();
            var item = Element();
            var action = tree.RequestAction(item.Node.Id, item.RuntimeId, UiAccessibilityAction.Invoke, wait: false);
            var trigger = CaptureWidth();
            var retargeted = CaptureWidth();
            var overshoot = CaptureWidth(.14f);
            var accessibleWidth = Element().Node.Bounds.Width;
            show.Value = false;
            var reversal = CaptureWidth(.001f);
            var contracting = CaptureWidth(.07f);
            var end = CaptureWidth(.85f);
            check(action == UiAccessibilityResult.Success && compact == 96 && trigger == compact && retargeted == compact && overshoot > 244 &&
                MathF.Abs(accessibleWidth - overshoot) < .01f && MathF.Abs(reversal - overshoot) < 2 &&
                contracting < reversal && end == compact && fixture.Context.State.NextScheduledFrameTimeSeconds is null,
                $"The expressive FAB shares its spring width with hit testing and reverses from its current size ({compact}, {trigger}, {retargeted}, {overshoot}, {accessibleWidth}, {reversal}, {contracting}, {end})");
            fixture.Context.SetDesign(Material3Theme.Dark);
        }

        void CheckFabPolygon()
        {
            const string label = "Polygon file action";
            var fill = new UiColor(41, 74, 129);
            using var fab = Material.FloatingActionButton(label, () => { }, new Material3FabOptions(Icon:
                Material.Icon(Material3Symbol.Add), ContainerColor: fill, Elevation: Material3FabElevation.BottomAppBar,
                Polygon: Material3SurfacePolygon.FromVertices([new(0, 0), new(1, 0), new(1, .65f), new(.65f, 1), new(0, 1)])));
            var pixels = fixture.Capture(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 22);
                ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, 120), new(218, 219, 229), ui.WhiteTextureId);
                fab.Render(ui);
            });
            var box = tree.CaptureSnapshot().Elements.Single(x => x.Node.Name == label).Node.Bounds;
            check(Pixel(pixels, (int)box.X + 2, (int)box.Y + 2) == fill.Rgba &&
                Pixel(pixels, (int)(box.X + box.Width) - 2, (int)(box.Y + box.Height) - 2) != fill.Rgba,
                "A custom polygon keeps its square corners and clips the face along the declared outline");
        }

        void CheckFabMinimumTarget()
        {
            const string firstName = "Small touch FAB";
            const string secondName = "Adjacent touch FAB";
            var action = 0;
            var fill = new UiColor(39, 68, 92);
            var background = new UiColor(218, 220, 227);
            using var row = Dux.Row(new UiFlexOptions(MainAxisSize: UiMainAxisSize.Min),
                Material.SmallFloatingActionButton(firstName, () => action = 1,
                    new Material3FabOptions(ContainerColor: fill, Elevation: Material3FabElevation.BottomAppBar)),
                Material.SmallFloatingActionButton(secondName, Material3Symbol.Menu, () => action = 2),
                Material.SmallFloatingActionButton("Unpadded FAB", () => action = 3,
                    new Material3FabOptions { MinimumTargetSize = 0 }),
                Material.ToggleFloatingActionButton("Small custom toggle", new UiState<bool>(false).Binding,
                    new Material3ToggleFabOptions(Unchecked: new(Size: 32), Checked: new(Size: 32), LayoutSize: 32)));
            void Draw(UiImmediateContext ui)
            {
                ui.EnableRootViewportContentLayout(contentPadding: 20);
                ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, 120), background, ui.WhiteTextureId);
                row.Render(ui);
            }
            UiRect Bounds(string name) => tree.CaptureSnapshot().Elements.Single(x => x.Node.Name == name).Node.Bounds;
            var pixels = fixture.Capture(Draw);
            var first = Bounds(firstName);
            var second = Bounds(secondName);
            var centerY = (int)first.Y + 24;
            check(first.Width == 48 && first.Height == 48 && second.X == first.X + 48 &&
                Pixel(pixels, (int)first.X + 2, centerY) == background.Rgba &&
                Pixel(pixels, (int)first.X + 5, centerY) == fill.Rgba,
                "The 40 DIP small FAB face is centered in a 48 DIP target without overlapping the next control");
            var inset = new UiVector2(first.X + 2, centerY);
            using (fixture.Build(Draw, Pointer(inset, down: true, pressed: true))) { }
            using (fixture.Build(Draw, Pointer(inset, released: true))) { }
            check(action == 1, "A touch in the reserved FAB margin invokes only the nearest FAB");
            var neighbor = new UiVector2(second.X + 1, centerY);
            using (fixture.Build(Draw, Pointer(neighbor, down: true, pressed: true))) { }
            using (fixture.Build(Draw, Pointer(neighbor, released: true))) { }
            check(action == 2, "An adjacent FAB receives its own reserved target without taking the preceding touch");
            check(Bounds("Unpadded FAB").Width == 40 && Bounds("Small custom toggle").Width == 48,
                "An explicit zero preserves a compact target and a small toggle reserves the default minimum");
            fixture.WriteCapturePng(Path.Combine(output, "small-fab-target.png"), pixels);
        }

        void CheckFabVisibility(bool rightToLeft)
        {
            const string label = "Animated file action";
            const string sibling = "Next visible action";
            var visible = new UiState<bool>(true);
            var invoked = 0;
            var background = new UiColor(215, 216, 227);
            var ink = new UiColor(217, 48, 56);
            var timing = new Material3FabMotionTiming(1, UiAnimationEasing.Linear);
            using var row = Dux.Row(new UiFlexOptions(Spacing: 12, MainAxisSize: UiMainAxisSize.Min),
                Material.AnimateFloatingActionButton(
                    Material.SmallFloatingActionButton(label, () => invoked++, new Material3FabOptions(
                        Icon: Material.Icon(Material3Symbol.Add), ContainerColor: new(35, 69, 90), ContentColor: ink,
                        Elevation: Material3FabElevation.BottomAppBar)),
                    visible.Binding, new Material3FabVisibilityOptions(new(1, 1), ScaleTiming: timing, AlphaTiming: timing)),
                Material.IconButton(sibling, Material3Symbol.Menu, () => { }));
            void Draw(UiImmediateContext ui)
            {
                ui.EnableRootViewportContentLayout(contentPadding: 22);
                ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, 120), background, ui.WhiteTextureId);
                using var direction = ui.BeginFluentProvider(null, direction: rightToLeft ? UiFlowDirection.RightToLeft : UiFlowDirection.Inherit);
                row.Render(ui);
            }
            UiAccessibilityElement Find(string name) => tree.CaptureSnapshot().Elements.FirstOrDefault(x => x.Node.Name == name);
            using (fixture.Build(Draw)) { }
            var original = Find(label);
            var full = original.Node.Bounds;
            var siblingFull = Find(sibling).Node.Bounds;
            visible.Value = false;
            using (fixture.Build(Draw)) { }
            fixture.Context.State.AdvanceTime(.5f);
            using (var exiting = fixture.Build(Draw, null, deltaTime: 0))
            {
                var pixels = fixture.Render(exiting);
                var attempted = tree.RequestAction(original.Node.Id, original.RuntimeId, UiAccessibilityAction.Invoke, wait: false);
                var originX = rightToLeft ? full.X : full.X + full.Width;
                var centerX = (int)(originX + (rightToLeft ? 1 : -1) * full.Width * .3f);
                var centerY = (int)(full.Y + full.Height * .7f);
                var actual = Red(pixels, centerX, centerY);
                check(Find(label).Node.Name != label && attempted != UiAccessibilityResult.Success &&
                    Find(sibling).Node.Bounds == siblingFull && Math.Abs(actual - (ink.Rgba & 255) * .5 - 107.5) < 3,
                    $"The fading FAB preserves its layout, leaves input, and applies opacity once (RTL={rightToLeft}, red={actual})");
                fixture.WriteCapturePng(Path.Combine(output, $"fab-visibility-exit-{rightToLeft}.png"), pixels);
            }
            fixture.Context.State.AdvanceTime(.6f);
            using (fixture.Build(Draw, null, deltaTime: 0)) { }
            check(Find(sibling).Node.Bounds.X < siblingFull.X && invoked == 0 &&
                fixture.Context.State.NextScheduledFrameTimeSeconds is null,
                $"At zero opacity the FAB releases its layout and stops requesting frames (RTL={rightToLeft})");

            visible.Value = true;
            using (fixture.Build(Draw)) { }
            fixture.Context.State.AdvanceTime(.5f);
            using (var entering = fixture.Build(Draw, null, deltaTime: 0))
            {
                var actual = Find(label).Node.Bounds;
                var anchored = rightToLeft ? actual.X - full.X : actual.X + actual.Width - full.X - full.Width;
                check(actual.Width is > 28 and < 30 && MathF.Abs(anchored) < .03f &&
                    MathF.Abs(actual.Y + actual.Height - full.Y - full.Height) < .03f &&
                    Find(sibling).Node.Bounds == siblingFull,
                    $"The entering FAB scales its reachable bounds about the logical bottom-end origin (RTL={rightToLeft})");
                fixture.Render(entering);
            }
            using (var later = fixture.Build(Draw, null, deltaTime: .08f))
                check(later.TextureUpdates.All(update => update.Kind != UiTextureUpdateKind.RenderPaintGroup),
                    $"A scale-only update reuses the captured FAB paint (RTL={rightToLeft})");
            using (var reduced = fixture.Build(Draw, null, prefersReducedMotion: true))
                check(Find(label).Node.Bounds == full && fixture.Context.State.NextScheduledFrameTimeSeconds is null &&
                    reduced.TextureUpdates.All(update => update.Kind != UiTextureUpdateKind.RenderPaintGroup),
                    $"Reduced motion restores the full FAB in one frame (RTL={rightToLeft})");
        }

        void CheckActionChip(string label, Func<string, Action, UiWidget> create)
            => CheckVariant(create(label, () => clicks++), label);

        void CheckSelectionChip(string label, Func<string, UiBinding<bool>, UiWidget> create)
        {
            var value = new UiState<bool>(false);
            CheckVariant(create(label, value.Binding), label, () => value.Value, UiAccessibilityRole.Checkbox);
        }

        void CheckVariant(UiWidget widget, string label, Func<bool>? toggled = null,
            UiAccessibilityRole role = UiAccessibilityRole.Button, bool touch = true)
        {
            using (widget)
            {
                void Draw(UiImmediateContext ui)
                {
                    ui.EnableRootViewportContentLayout(contentPadding: 8);
                    widget.Render(ui);
                }
                using (fixture.Build(Draw)) { }
                var bounds = tree.CaptureSnapshot().Elements.Single(x => x.Node.Name == label && x.Node.Role == role).Node.Bounds;
                var position = new UiVector2(bounds.X + bounds.Width * .4f, bounds.Y + bounds.Height * .5f);
                var priorClicks = clicks;
                using (fixture.Build(Draw, Pointer(position, down: true, pressed: true) with { IsTouchContact = touch })) { }
                using var release = fixture.Build(Draw, Pointer(position, released: true) with { IsTouchContact = touch });
                check(Waves(release) is [var wave] && Center(wave).X > position.X && (toggled?.Invoke() ?? clicks == priorClicks + 1),
                    $"{label} uses the same bounded press animation and native activation");
            }
        }
    }

    internal static void RunAndroidSurface(string output, Action<bool, string> check)
    {
        const int width = 400;
        const int height = 800;
        var touch = new UiVector2(60, 372);
        foreach (var heldFor in new[] { 32, 499 })
        {
            using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, height));
            fixture.Context.SetDesign(Material3Theme.Light);
            var taps = 0;
            using var widget = Material.Surface("Android reference surface", Dux.SizedBox(width: 124, height: 72),
                () => taps++, new(ContainerColor: new(242, 242, 242), ContentColor: new(0, 0, 0), CornerRadius: 20, ShadowElevation: 8));
            void Draw(UiImmediateContext ui)
            {
                ui.HostDisplayBounds = new(0, 0, width, height);
                ui.EnableRootViewportContentLayout(contentPadding: 0);
                ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, height), new(255, 255, 255), ui.WhiteTextureId);
                ui.SetCursorScreenPos(new(44, 336));
                widget.Render(ui);
            }

            var frames = new Dictionary<int, byte[]>();
            var timings = new SortedSet<int> { 0, 50, 90, 110, 150, 220, 300, 350, 450, 549, 618, 669, 754, 804, 855, 900, heldFor };
            var idle = fixture.Capture(Draw);
            var previous = 0;
            foreach (var time in timings)
            {
                using var frame = fixture.Build(Draw,
                    Pointer(touch, down: time < heldFor, pressed: time == 0, released: time == heldFor),
                    deltaTime: (time - previous) / 1000f);
                previous = time;
                var pixels = fixture.Render(frame);
                frames.Add(time, pixels);
                fixture.WriteCapturePng(Path.Combine(output, $"surface-touch-{heldFor}-{time:D3}.png"), pixels);
            }

            int At(int time, int x, int y) => frames[time][(y * width + x) * 4];
            check(taps == 1 && At(90, 60, 372) < At(90, 149, 372) && At(220, 106, 372) < 230 &&
                  At(220, 45, 337) == idle[(337 * width + 45) * 4],
                $"Surface touch starts at the original contact, expands and stays inside the rounded mask ({heldFor} ms)");
            var fadeSample = heldFor == 32 ? 618 : 669;
            var androidLuma = heldFor == 32 ? 229 : 231;
            check(Math.Abs(At(450, 106, 372) - 221) <= 2 && Math.Abs(At(fadeSample, 106, 372) - androidLuma) <= 4 &&
                  At(900, 106, 372) == 242 && fixture.Context.State.NextScheduledFrameTimeSeconds is null,
                $"Surface touch matches the Android held, fading and settled samples ({heldFor} ms)");
        }

        using var cutFixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, 160));
        using var tree = new UiAccessibilityTree();
        cutFixture.Context.SetAccessibilityTree(tree);
        cutFixture.Context.SetDesign(Material3Theme.Light);
        var activated = 0;
        var fill = new UiColor(96, 141, 184);
        var border = new UiColor(161, 55, 95);
        const string label = "Cut surface outline";
        using var cut = Material.Surface(label, Dux.SizedBox(width: 140, height: 60), () => activated++,
            new(ContainerColor: fill, CornerRadius: 22, Border: new(2, border)) { CutCorners = true });
        void DrawCut(UiImmediateContext ui)
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            cut.Render(ui);
        }
        var cutPixels = cutFixture.Capture(DrawCut);
        var bounds = tree.CaptureSnapshot().Elements.Single(e => e.Node.Name == label).Node.Bounds;
        var x = (int)bounds.X;
        var y = (int)bounds.Y;
        var center = new UiVector2(bounds.X + bounds.Width * .5f, bounds.Y + bounds.Height * .5f);
        uint CutPixel(int column, int row) => BinaryPrimitives.ReadUInt32LittleEndian(cutPixels.AsSpan((row * width + column) * 4, 4));
        check(CutPixel(x + 5, y + 5) != fill.Rgba && CutPixel(x + 21, y + 10) == fill.Rgba &&
            CutPixel((int)center.X, y + 1) == border.Rgba, "A cut Material Surface fills and outlines the same silhouette");
        void Tap(UiVector2 point)
        {
            using (cutFixture.Build(DrawCut, Pointer(point, down: true, pressed: true) with { IsTouchContact = true })) { }
            using (cutFixture.Build(DrawCut, Pointer(point, released: true) with { IsTouchContact = true })) { }
        }
        Tap(new(bounds.X + 3, bounds.Y + 3));
        var cornerActivated = activated;
        Tap(center);
        check(cornerActivated == 0 && activated == 1, "The cut Surface rejects contacts outside its outline and accepts its center");
        cutFixture.WriteCapturePng(Path.Combine(output, "material-surface-cut.png"), cutPixels);
    }

    internal static void CheckRippleThemes(Action<bool, string> check)
    {
        const int width = 500;
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, 120));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Light);
        var source = new UiInteractionSource();
        var clicks = 0;
        var ink = new UiColor(220, 40, 80);
        var inner = new UiColor(30, 170, 130);
        var outer = new UiColor(30, 70, 220);
        var options = new Material3RippleOptions(Color: ink, Focus: Material3RippleFocus.StateLayer,
            PressOpacity: .5f, HoverOpacity: .25f, FocusOpacity: .4f, DragOpacity: .6f);
        var ringOptions = new Material3RippleOptions(Focus: Material3RippleFocus.InsetRing)
        {
            InnerStrokeColor = inner,
            OuterStrokeColor = outer
        };
        var buttonOptions = new Material3IconButtonOptions
        {
            InteractionSource = source,
            FocusIndication = Material3IconButtonFocusIndication.InsetRing
        };
        var rowOptions = new UiFlexOptions(Spacing: 8, MainAxisSize: UiMainAxisSize.Min);
        using var row = Dux.Row(rowOptions,
            Material.RippleTheme(Dux.Row(rowOptions,
                Material.MaterialExpressiveTheme(Icon("Themed", buttonOptions)),
                Material.RippleTheme(Icon("Nested ring", buttonOptions with
                {
                    FocusIndication = Material3IconButtonFocusIndication.StateLayer
                }), ringOptions),
                Icon("Themed again", buttonOptions),
                Material.RippleTheme(Icon("Quiet", buttonOptions), new(Enabled: false))), options),
            Icon("Outside", buttonOptions));

        void Draw(UiImmediateContext ui)
        {
            ui.EnableRootViewportContentLayout(contentPadding: 8);
            row.Render(ui);
        }

        using var idle = fixture.Build(Draw, input: null, prefersReducedMotion: true);
        var pixels = fixture.Render(idle);
        var bounds = tree.CaptureSnapshot().Elements.Where(x => x.Node.Role == UiAccessibilityRole.Button)
            .ToDictionary(x => x.Node.Name, x => x.Node.Bounds);
        bool In(UiRect rect, string name)
        {
            var box = bounds[name];
            return rect.X >= box.X && rect.Y >= box.Y && rect.X + rect.Width <= box.X + box.Width &&
                rect.Y + rect.Height <= box.Y + box.Height;
        }

        foreach (var (interaction, opacity) in new[]
        {
            (UiInteraction.Hover, .25f), (UiInteraction.Focus, .4f), (UiInteraction.Drag, .6f), (UiInteraction.Press, .5f)
        })
        {
            using var active = source.Begin(interaction);
            using var frame = fixture.Build(Draw, input: null, prefersReducedMotion: true);
            var layer = Material3Theme.WithOpacity(ink, opacity);
            var primitives = Primitives(frame).ToArray();
            check(primitives.Any(p => p.Color == layer && In(p.Rect, "Themed")) &&
                primitives.Any(p => p.Color == layer && In(p.Rect, "Themed again")) &&
                primitives.All(p => p.Color != layer || !In(p.Rect, "Quiet") && !In(p.Rect, "Outside")),
                $"RippleTheme applies the scoped {interaction} opacity and restores the enclosing scope");
            if (interaction == UiInteraction.Focus)
            {
                var palette = Material3Theme.Colors(Material3Theme.Light.Theme);
                check(primitives.Any(p => p.BorderColor == outer && In(p.Rect, "Nested ring")) &&
                    primitives.Any(p => p.BorderColor == inner && In(p.Rect, "Nested ring")) &&
                    primitives.Any(p => p.BorderColor == (palette.Secondary ?? palette.Primary) && In(p.Rect, "Outside")) &&
                    !primitives.Any(p => p.BorderThickness > 0 && In(p.Rect, "Quiet")),
                    "A scoped focus mode overrides the icon option, the nested ring uses both colors and disabled feedback hides the ring");
                var focusedPixels = fixture.Render(frame);
                var box = bounds["Themed"];
                check(Pixel(focusedPixels, (int)box.X + 12, (int)box.Y + 29) != Pixel(pixels, (int)box.X + 12, (int)box.Y + 29) &&
                    Pixel(focusedPixels, (int)box.X + 1, (int)box.Y + 1) == Pixel(pixels, (int)box.X + 1, (int)box.Y + 1),
                    "The themed state layer changes the face pixels and stays within the round outline");
            }
        }

        var quiet = bounds["Quiet"];
        var point = new UiVector2(quiet.X + quiet.Width / 2, quiet.Y + quiet.Height / 2);
        using (fixture.Build(Draw, Pointer(point, down: true, pressed: true))) { }
        using (var frame = fixture.Build(Draw, Pointer(point, released: true)))
            check(clicks == 1 && Waves(frame).All(w =>
            {
                var origin = Center(w);
                return origin.X < quiet.X || origin.X >= quiet.X + quiet.Width;
            }), "Disabled ripple feedback leaves the pointer action in place");

        var themed = bounds["Themed"];
        point = new(themed.X + 12, themed.Y + 28);
        using (fixture.Build(Draw, Pointer(point, down: true, pressed: true))) { }
        using (var frame = fixture.Build(Draw, Pointer(point, released: true)))
            check(clicks == 2 && Waves(frame).Any(p => p.Color == Material3Theme.WithOpacity(ink, .5f)),
                "Animated release uses the scoped press color and opacity");

        CheckFocusStrokeGeometry(check);

        UiWidget Icon(string label, Material3IconButtonOptions appearance) =>
            Material.FilledIconButton(label, Material3Symbol.Add, () => clicks++, appearance);
    }

    internal static UiRectFilledPrimitive[][] PatternedWaves(UiDrawData frame) =>
        frame.DrawLists.Concat(frame.TextureUpdates.Where(update => update.PaintGroup is not null)
            .SelectMany(update => update.PaintGroup!.Content.DrawLists))
        .SelectMany(list => list.Commands
            .Where(command => command.PrimitiveDrawMode == (uint)UiRectGeometryVariant.PatternedRipple)
            .SelectMany(command => Enumerable.Range(0, (int)command.PrimitiveInstanceCount)
                .Select(index => list.RectFilledPrimitives!.AsSpan().Slice((int)command.IndexOffset + index * 2, 2).ToArray()))).ToArray();

    private static void CheckFocusStrokeGeometry(Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(500, 120));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Light);
        var focus = new UiInteractionSource();
        var fill = new UiColor(44, 66, 90);
        var inner = new UiColor(242, 184, 70);
        var outer = new UiColor(41, 208, 147);
        var options = new Material3RippleOptions(Focus: Material3RippleFocus.InsetRing)
        {
            OuterStrokeColor = outer, OuterStrokeInset = 1.1f, OuterStrokeWidth = 1.6f,
            InnerStrokeColor = inner, InnerStrokeInset = 6.4f, InnerStrokeWidth = 1.6f
        };
        var polygon = Material3SurfacePolygon.FromVertices(
            [new(.25f, 0), new(.75f, 0), new(1, .25f), new(1, .75f), new(.75f, 1), new(.25f, 1), new(0, .75f), new(0, .25f)]);
        var cut = new Material3IconButtonShapes(Rest: new(TopStart: new(10))) { RestKind = Material3ButtonCornerKind.Cut };
        var uneven = new Material3IconButtonShapes(Rest: new(TopStart: new(10), BottomEnd: new(14)));
        using var row = Dux.Row(new UiFlexOptions(Spacing: 8, MainAxisSize: UiMainAxisSize.Min),
            Material.RippleTheme(Dux.Row(new UiFlexOptions(Spacing: 8, MainAxisSize: UiMainAxisSize.Min),
                Icon("Round"), Icon("Uneven", uneven), Icon("Cut", cut), Icon("Polygon", new() { RestOutline = polygon })), options),
            Material.RippleTheme(Icon("Hairline"),
                options with { OuterStrokeWidth = 0, InnerStrokeInset = 100 }));

        using var requested = focus.Begin(UiInteraction.Focus);
        using var frame = fixture.Build(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 8);
            row.Render(ui);
        }, input: null, prefersReducedMotion: true);
        var pixels = fixture.Render(frame);
        var boxes = tree.CaptureSnapshot().Elements.Where(x => x.Node.Role == UiAccessibilityRole.Button)
            .ToDictionary(x => x.Node.Name, x => x.Node.Bounds);
        foreach (var name in new[] { "Round", "Uneven", "Cut", "Polygon" })
        {
            check(HasColor(name, 23, 5, fill) && HasColor(name, 23, 6, outer) &&
                HasColor(name, 23, 9, fill) && HasColor(name, 23, 11, inner),
                $"Inset focus follows the {name} outline and leaves both the edge and the gap visible");
        }
        foreach (var name in new[] { "Cut", "Polygon" })
            check(HasColor(name, 11, 10, outer) && HasColor(name, 13, 11, fill) && HasColor(name, 15, 13, inner),
                $"Inset focus measures from the diagonal {name} edge, including its original angle");
        check(HasColor("Hairline", 23, 6, outer) && HasColor("Hairline", 23, 7, fill) && HasColor("Hairline", 23, 11, fill),
            "A zero-width stroke uses one pixel and an inset beyond the face paints nothing");

        foreach (var invalid in new[] { options with { OuterStrokeInset = -1 }, options with { InnerStrokeWidth = float.NaN } })
        {
            using var content = Icon("Invalid");
            var rejected = false;
            try { using var invalidTheme = Material.RippleTheme(content, invalid); }
            catch (ArgumentOutOfRangeException) { rejected = true; }
            check(rejected, "RippleTheme rejects a negative inset or non-finite stroke width");
        }

        UiWidget Icon(string name, Material3IconButtonShapes? shape = null) =>
            Material.FilledIconButton(name, Material3Symbol.Add, () => { }, new()
            {
                InteractionSource = focus, Shapes = shape, Colors = new(Container: fill)
            });

        bool HasColor(string name, int x, int y, UiColor expected)
        {
            var box = boxes[name];
            var actual = Pixel(pixels, (int)box.X + x, (int)box.Y + y);
            return Math.Abs((byte)actual - (byte)expected.Rgba) <= 10 &&
                Math.Abs((byte)(actual >> 8) - (byte)(expected.Rgba >> 8)) <= 10 &&
                Math.Abs((byte)(actual >> 16) - (byte)(expected.Rgba >> 16)) <= 10;
        }
    }

    private static UiInputState Pointer(UiVector2 position, bool down = false, bool pressed = false, bool released = false)
        => new UiInputState(position, down, false, pressed, released, false, false, 0, 0, [], [], default, default)
        { IsTouchContact = true };

    private static IEnumerable<UiRectFilledPrimitive> Primitives(UiDrawData data) =>
        data.DrawLists.Where(list => list.RectFilledPrimitives is not null)
            .SelectMany(list => list.RectFilledPrimitives!);

    private static UiRectFilledPrimitive[] Waves(UiDrawData data) =>
        Primitives(data).Where(primitive => primitive.CornerRadius < -10).ToArray();

    private static int ChannelAlpha(UiColor color) => (int)(color.Rgba >> 24);

    private static UiVector2 Center(UiRectFilledPrimitive wave)
        => new(wave.Rect.X + wave.Rect.Width * .5f, wave.Rect.Y + wave.Rect.Height * .5f);

    private static uint Pixel(byte[] frame, int x, int y)
        => BinaryPrimitives.ReadUInt32LittleEndian(frame.AsSpan((y * 500 + x) * 4, 4));
}


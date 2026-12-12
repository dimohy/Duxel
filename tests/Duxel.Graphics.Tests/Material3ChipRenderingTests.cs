using Duxel.Core;
using Duxel.Material3;

internal static class Material3ChipRenderingTests
{
    internal static void Run(Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(360, 96));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Light);
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        UiWidget? active = null;
        var rtl = false;
        void Draw(UiImmediateContext ui)
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            using var direction = ui.BeginFluentProvider(null, direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.Inherit);
            active!.Render(ui);
        }

        UiAccessibilityElement Element() => tree.CaptureSnapshot().Elements.Single(element => element.Node.Name == "Chip");
        var background = new UiColor(39, 76, 125);
        var leading = new UiColor(213, 55, 77);
        var trailing = new UiColor(41, 168, 101);
        var selectedFill = new UiColor(96, 50, 180);
        var disabledFill = new UiColor(77, 85, 97);
        var colors = new Material3ChipColors(Unselected: new(Container: background), Selected: new(Container: selectedFill),
            Disabled: new(Container: disabledFill));

        foreach (var (name, factory, elevated) in new (string, Func<string, Action, Material3ChipOptions, UiWidget>, bool)[]
        {
            ("Assist", Material.AssistChip, false), ("Elevated assist", Material.ElevatedAssistChip, true),
            ("Suggestion", Material.SuggestionChip, false), ("Elevated suggestion", Material.ElevatedSuggestionChip, true),
        })
        {
            var invoked = 0;
            var feedback = new UiInteractionSource();
            using var chip = factory("Chip", () => invoked++, new()
            {
                Colors = colors,
                InteractionSource = feedback,
                LabelContent = Material.Text("Decoration"),
                LeadingIcon = Swatch(leading, 18),
                TrailingIcon = Swatch(trailing, 18),
            });
            active = chip;
            rtl = false;
            using var draw = fixture.Build(Draw, idle);
            var pixels = fixture.Render(draw);
            var node = Element();
            var restColor = Area(pixels, background);
            var inset = elevated ? 8 : 9;
            check(node.Node.Role == UiAccessibilityRole.Button && node.Node.Bounds.Height == 48 &&
                restColor.Height == (elevated ? 32 : 30) && restColor.Y == node.Node.Bounds.Y + inset && HasShadow(draw) == elevated,
                $"{name} chip renders its 32 DIP face in a 48 DIP target with the matching elevation ({restColor}, {node.Node.Bounds})");
            var left = Area(pixels, leading);
            var right = Area(pixels, trailing);
            rtl = true;
            var mirrored = fixture.Capture(Draw, idle);
            check(left.Width == 18 && right.Width == 18 && left.X < right.X &&
                Area(mirrored, leading).X > Area(mirrored, trailing).X,
                $"{name} chip mirrors the two decorative icon slots in the reading direction");
            node = Element();
            var focus = tree.RequestAction(node.Node.Id, node.RuntimeId, UiAccessibilityAction.Focus, wait: false);
            using (fixture.Build(Draw, idle)) { }
            var focusShared = feedback.Active.HasFlag(UiInteraction.Focus);
            var invoke = tree.RequestAction(node.Node.Id, node.RuntimeId, UiAccessibilityAction.Invoke, wait: false);
            using (fixture.Build(Draw, idle)) { }
            check(focus == UiAccessibilityResult.Success && invoke == UiAccessibilityResult.Success &&
                focusShared && invoked == 1 && tree.CaptureSnapshot().Elements.All(x => x.Node.Name is not "Decoration"),
                $"{name} chip shares focus and keeps its decorative label outside the accessible button name");
            using var disabled = factory("Chip", () => invoked++, new(Enabled: false) { Colors = colors });
            active = disabled;
            using var disabledDraw = fixture.Build(Draw, idle);
            var disabledFace = Area(fixture.Render(disabledDraw), disabledFill);
            check(!Element().Node.Enabled && disabledFace.Height == (elevated ? 32 : 30) &&
                !HasShadow(disabledDraw) && invoked == 1, $"{name} chip takes its separate disabled color and elevation ({disabledFace})");
        }

        rtl = false;
        foreach (var (name, factory) in new (string, Func<string, UiBinding<bool>, Material3ChipOptions, UiWidget>)[]
        {
            ("Filter", Material.FilterChip), ("Elevated filter", Material.ElevatedFilterChip), ("Input", Material.InputChip),
        })
        {
            var state = new UiState<bool>(false);
            var avatar = name == "Input" ? Swatch(trailing, 24) : null;
            using var chip = factory("Chip", state.Binding, new()
            {
                Colors = colors,
                Avatar = avatar,
                LeadingIcon = Swatch(leading, 18),
                Shapes = new(Selected: new(Radius: 16)),
            });
            active = chip;
            var before = fixture.Capture(Draw, idle);
            var node = Element();
            var action = tree.RequestAction(node.Node.Id, node.RuntimeId, UiAccessibilityAction.Toggle, wait: false);
            using (fixture.Build(Draw, idle, prefersReducedMotion: true)) { }
            var after = fixture.Capture(Draw, idle);
            check(node.Node.Role == UiAccessibilityRole.Checkbox && action == UiAccessibilityResult.Success &&
                state.Value && Area(after, selectedFill).Height == 32 && node.Node.Bounds == Element().Node.Bounds,
                $"{name} chip updates its accessible checked binding and switches the configured face color");
            var leadingFace = Area(before, leading);
            var avatarFace = Area(before, trailing);
            check(avatar is null ? leadingFace.Width == 18
                : leadingFace.Width == 0 && avatarFace is { Width: >= 22 and <= 24, Height: >= 22 and <= 24 }
                    && !HasColor(before, (int)avatarFace.X + 1, (int)avatarFace.Y + 1, trailing),
                $"{name} chip respects the leading slot and curved avatar precedence ({leadingFace}, {avatarFace})");
        }
        CheckVisibility(check);

        static UiWidget Swatch(UiColor color, float size) =>
            Material.Surface(Dux.SizedBox(width: size, height: size), new Material3SurfaceOptions(ContainerColor: color));

        static bool HasShadow(UiDrawData data)
            => data.DrawLists.Any(list => list.Commands.Any(command => command.PrimitiveDrawMode == (uint)UiRectGeometryVariant.SoftShadow));

        static UiRect Area(byte[] image, UiColor color)
        {
            var left = 360;
            var right = 0;
            var top = 96;
            var bottom = 0;
            for (var y = 0; y < 96; y++)
                for (var x = 0; x < 360; x++)
                {
                    if (!HasColor(image, x, y, color))
                        continue;
                    left = Math.Min(left, x);
                    top = Math.Min(top, y);
                    right = Math.Max(right, x + 1);
                    bottom = Math.Max(bottom, y + 1);
                }
            return left < right && top < bottom ? new(left, top, right - left, bottom - top) : default;
        }

        static bool HasColor(byte[] image, int x, int y, UiColor color)
        {
            var i = 4 * (y * 360 + x);
            return image[i] == (byte)color.Rgba && image[i + 1] == (byte)(color.Rgba >> 8) && image[i + 2] == (byte)(color.Rgba >> 16);
        }
    }

    private static void CheckVisibility(Action<bool, string> check)
    {
        const int width = 360, height = 96;
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        var background = new UiColor(28, 42, 63);
        var red = new UiColor(235, 38, 46);
        var green = new UiColor(28, 213, 45);
        var colors = new Material3ChipColors(Unselected: new(Container: background), Selected: new(Container: background));

        foreach (var (name, factory, expressive) in new (string, Func<string, UiBinding<bool>, Material3ChipOptions, UiWidget>, bool)[]
        {
            ("Filter", Material.FilterChip, false),
            ("Elevated filter", Material.ElevatedFilterChip, true),
            ("Input", Material.InputChip, false),
        })
        foreach (var rtl in new[] { false, true })
        {
            fixture.Context.SetDesign(expressive ? Material3Theme.ExpressiveLight : Material3Theme.Light);
            var show = new UiState<bool>(false);
            var selected = new UiState<bool>(false);
            var redWidget = Swatch(red);
            using var row = Dux.Row(new UiFlexOptions(Spacing: 8, MainAxisSize: UiMainAxisSize.Min),
                factory("Motion", selected.Binding, new()
                {
                    LeadingIcon = name == "Input" ? null : redWidget,
                    Avatar = name == "Input" ? redWidget : null,
                    TrailingIcon = Swatch(green),
                    LeadingContentVisible = show.Binding,
                    TrailingIconVisible = show.Binding,
                    Shapes = expressive ? new() : null,
                    LeadingSpacing = 8,
                    TrailingSpacing = 8,
                    Colors = colors,
                }),
                Material.AssistChip("Next chip", static () => { }));
            void Draw(UiImmediateContext ui)
            {
                ui.EnableRootViewportContentLayout(contentPadding: 8);
                ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, height), new(16, 20, 25), ui.WhiteTextureId);
                using var direction = ui.BeginFluentProvider(null, direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.Inherit);
                row.Render(ui);
            }

            (UiRect Rect, UiRect Peer, byte[] Image) Capture(float seconds = .016f, bool reduced = false)
            {
                using var frame = fixture.Build(Draw, input: null, deltaTime: seconds, prefersReducedMotion: reduced);
                var current = tree.CaptureSnapshot().Elements;
                return (current.Single(item => item.Node.Name == "Motion").Node.Bounds,
                    current.Single(item => item.Node.Name == "Next chip").Node.Bounds, fixture.Render(frame));
            }

            var hidden = Capture();
            show.Value = true;
            var start = Capture();
            var mid = Capture(.04f);
            var redPixels = FindIcon(mid.Image, isRed: true);
            var greenPixels = FindIcon(mid.Image, isRed: false);
            show.Value = false;
            var reversal = Capture(.001f);
            var closing = Capture(.075f);
            var final = Capture(.85f);
            check(hidden.Rect == start.Rect && mid.Rect.Width > start.Rect.Width && mid.Rect.Width < start.Rect.Width + 44 &&
                (mid.Peer.X != hidden.Peer.X || mid.Rect.X != hidden.Rect.X) && mid.Rect.Height == 48,
                $"{name} chip grows its measured width within its row before the icon enter settles (rtl={rtl})");
            check(redPixels.Width is > 0 and < 22 && greenPixels.Width is > 0 and < 22 &&
                redPixels.Strongest is > 70 and < 235 && greenPixels.Strongest is > 70 and < 213 &&
                (redPixels.Left > greenPixels.Left) == rtl &&
                redPixels.Left >= mid.Rect.X && greenPixels.Left >= mid.Rect.X &&
                redPixels.Left + redPixels.Width <= mid.Rect.X + mid.Rect.Width &&
                greenPixels.Left + greenPixels.Width <= mid.Rect.X + mid.Rect.Width,
                $"{name} chip crops and fades both icons at their reading edges (rtl={rtl}, {redPixels}, {greenPixels})");
            check(MathF.Abs(reversal.Rect.Width - mid.Rect.Width) < 2 && closing.Rect.Width < reversal.Rect.Width &&
                final.Rect == hidden.Rect && final.Peer == hidden.Peer &&
                FindIcon(final.Image, isRed: true).Width == 0 && FindIcon(final.Image, isRed: false).Width == 0,
                $"{name} chip reverses from its current width and restores its original layout when hidden (rtl={rtl})");
            show.Value = true;
            var immediate = Capture(reduced: true);
            check(MathF.Abs(immediate.Rect.Width - hidden.Rect.Width - 44) < .01f &&
                FindIcon(immediate.Image, isRed: true).Strongest == 235 &&
                FindIcon(immediate.Image, isRed: false).Strongest == 213 &&
                fixture.Context.State.NextScheduledFrameTimeSeconds is null &&
                tree.CaptureSnapshot().Elements.Count(item => item.Node.Role is UiAccessibilityRole.Button or UiAccessibilityRole.Checkbox) == 2,
                $"{name} chip snaps both icon slots with reduced motion and adds no accessible controls (rtl={rtl})");
        }

        var value = new UiState<bool>(false);
        using var animatedCheck = Material.FilterChip("Check", value.Binding, new() { ShowSelectionIcon = true });
        using var legacyCheck = Material.FilterChip("Check", value.Binding);
        var animatedOff = CheckWidth(animatedCheck);
        var legacyOff = CheckWidth(legacyCheck);
        value.Value = true;
        check(MathF.Abs(CheckWidth(animatedCheck) - animatedOff - 18) < .01f && CheckWidth(legacyCheck) == legacyOff,
            "An explicit checkmark expands its slot with reduced motion and the two-argument factory keeps its reserved width");

        float CheckWidth(UiWidget chip)
        {
            using var frame = fixture.Build(ui =>
            {
                ui.EnableRootViewportContentLayout();
                chip.Render(ui);
            }, input: null, prefersReducedMotion: true);
            return tree.CaptureSnapshot().Elements.Single(item => item.Node.Name == "Check").Node.Bounds.Width;
        }

        static UiWidget Swatch(UiColor color)
            => Material.Surface(Dux.SizedBox(width: 22, height: 22), new Material3SurfaceOptions(ContainerColor: color));

        static (int Left, int Width, int Strongest) FindIcon(byte[] image, bool isRed)
        {
            var left = width;
            var right = 0;
            var strongest = 0;
            for (var y = 12; y < height - 12; y++)
            for (var x = 0; x < width; x++)
            {
                var index = 4 * (y * width + x);
                var r = image[index];
                var g = image[index + 1];
                var b = image[index + 2];
                var channel = isRed ? r : g;
                if (channel < 72 || channel < (isRed ? g : r) + 16 || channel < b + 16)
                    continue;
                left = Math.Min(left, x);
                right = Math.Max(right, x + 1);
                strongest = Math.Max(strongest, channel);
            }
            return left < right ? (left, right - left, strongest) : default;
        }
    }
}

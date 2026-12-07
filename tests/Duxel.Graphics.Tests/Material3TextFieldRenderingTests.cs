using Duxel.Core;
using Duxel.Material3;

internal static class Material3TextFieldRenderingTests
{
    internal static void Run(Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(400, 180));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        var empty = new UiState<string>("");
        var style = new Material3TextFieldOptions(Prefix: "LEFT", Suffix: "RIGHT",
            ExpandedLabelAlignment: Material3TextFieldLabelAlignment.Center,
            MinimizedLabelAlignment: Material3TextFieldLabelAlignment.Center);
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        var backdrop = new UiColor(46, 115, 91);
        const string label = "검색 입력";
        const int width = 302;
        const int padding = 28;

        foreach (var dark in new[] { false, true })
        {
            fixture.Context.SetDesign(dark ? Material3Theme.Dark : Material3Theme.Light);
            using var input = Material.OutlinedTextField(label, empty.Binding, style, width: width, placeholder: "HINT");
            UiWidget fieldWidget = input;
            var disabled = false;

            void Draw(UiImmediateContext ui)
            {
                ui.EnableRootViewportContentLayout(contentPadding: padding);
                ui.GetWindowDrawList().AddRectFilled(new(0, 0, 400, 180), backdrop, ui.WhiteTextureId);
                ui.BeginDisabled(disabled);
                try { fieldWidget.Render(ui); }
                finally { ui.EndDisabled(); }
            }

            UiAccessibilityElement Field() => tree.CaptureSnapshot().Elements.Single(e =>
                e.Node.Role == UiAccessibilityRole.Edit && e.Node.Name == label);

            byte[] Frame(UiInputState? inputState = null, bool hostReducedMotion = false)
            {
                using var data = fixture.Build(Draw, inputState ?? idle, prefersReducedMotion: hostReducedMotion);
                return fixture.Render(data);
            }

            void Focus()
            {
                var field = Field();
                if (tree.RequestAction(field.Node.Id, field.RuntimeId, UiAccessibilityAction.Focus, wait: false) != UiAccessibilityResult.Success)
                    throw new InvalidOperationException("Could not focus the Material input.");
            }

            var rest = Frame();
            var field = Field().Node.Bounds;
            var editingClip = Field().Node.TextLayout!.ClipBounds;
            var top = (int)field.Y;
            var x = (int)field.X;
            var mid = x + width / 2;
            var bg = Pixel(rest, 6, top + 20);
            var restY = LabelTop(rest, mid, top, bg);
            Focus();
            Frame();
            fixture.Context.State.AdvanceTime(.012f);
            var turning = Frame();
            var turningY = LabelTop(turning, mid, top, bg);
            fixture.Context.State.AdvanceTime(.45f);
            var focused = Frame();
            var focusedY = LabelTop(focused, mid, top, bg);
            check(focusedY < top && turningY > focusedY && turningY < restY &&
                Field().Node.TextLayout!.ClipBounds == editingClip,
                $"Text field moves and scales its actual label while retaining the editor viewport (dark={dark}, y={restY}/{turningY}/{focusedY})");

            var outlineX = x + 75;
            var restHoles = CountBackground(rest, mid - 36, mid + 36, top, bg);
            var focusHoles = CountBackground(focused, mid - 36, mid + 36, top, bg);
            check(Pixel(rest, outlineX, top + 18) == bg && Pixel(focused, outlineX, top + 18) == bg &&
                Pixel(rest, outlineX, top) != bg && Pixel(focused, outlineX, top) != bg && focusHoles > restHoles + 8,
                $"The outline and floating notch preserve a custom parent background (dark={dark}, gap={restHoles}/{focusHoles})");
            var restAffix = ContrastSum(rest, new(x + 14, top + 18, 39, 20), bg);
            var duringAffix = ContrastSum(turning, new(x + 14, top + 18, 39, 20), bg);
            var finalAffix = ContrastSum(focused, new(x + 14, top + 18, 39, 20), bg);
            check(restAffix == 0 && duringAffix > 0 && duringAffix < finalAffix &&
                Pixel(rest, outlineX, top) != Pixel(focused, outlineX, top),
                $"The affix fades while focus changes the outline color (dark={dark}, ink={restAffix}/{duringAffix}/{finalAffix})");
            var hintBounds = new UiRect(x + 62, top + 18, 28, 20);
            var duringHint = ContrastSum(turning, hintBounds, bg);
            var finalHint = ContrastSum(focused, hintBounds, bg);
            check(ContrastSum(rest, hintBounds, bg) == 0 && duringHint > 0 && finalHint > duringHint &&
                duringHint * (double)finalAffix < duringAffix * (double)finalHint,
                $"On focus, the placeholder fades in more slowly than the affix (dark={dark}, hint={duringHint}/{finalHint})");

            foreach (var useHost in new[] { false, true })
            {
                using var withoutMotion = Material.OutlinedTextField(label, empty.Binding, style with { ReducedMotion = !useHost },
                    width: width, placeholder: "HINT");
                fieldWidget = withoutMotion;
                Frame(hostReducedMotion: useHost);
                Focus();
                var snapped = Frame(hostReducedMotion: useHost);
                check(LabelTop(snapped, mid, top, bg) == focusedY &&
                    ContrastSum(snapped, new(x + 14, top + 18, 39, 20), bg) == finalAffix,
                    $"Reduced motion puts decorations and the label at their focused endpoints on the first frame (dark={dark}, host={useHost})");
            }

            using var filled = Material.TextField(label, empty.Binding, style, width: width, invalid: true);
            fieldWidget = filled;
            var filledFrame = Frame();
            var filledBounds = Field().Node.Bounds;
            var filledTop = (int)filledBounds.Y;
            var filledBottom = (int)(filledBounds.Y + filledBounds.Height) - 1;
            var trailingX = x + width - 3;
            var filledBackground = Pixel(filledFrame, outlineX, filledTop + 8);
            var errorIndicator = Pixel(filledFrame, outlineX, filledBottom);
            disabled = true;
            var disabledFrame = Frame();
            fixture.Context.State.AdvanceTime(.45f);
            var disabledEnd = Frame();
            check(filledBackground != bg && Pixel(filledFrame, trailingX, filledBottom) == errorIndicator &&
                Pixel(disabledFrame, outlineX, filledBottom) != errorIndicator &&
                Pixel(disabledFrame, outlineX, filledTop + 8) == filledBackground &&
                Pixel(disabledEnd, outlineX, filledTop + 8) == filledBackground,
                $"Standard filled fields snap the disabled indicator and keep the same container role (dark={dark})");

            var invalid = new UiState<bool>(false);
            var value = new UiState<string>("Data");
            var reference = dark ? Material3Theme.DarkColors : Material3Theme.LightColors;
            foreach (var tonalStyle in Enum.GetValues<Material3TextFieldColorStyle>())
            foreach (var filledStyle in new[] { true, false })
            {
                disabled = false;
                invalid.Value = false;
                var tokenOptions = new Material3TextFieldOptions(LabelPosition: Material3TextFieldLabelPosition.Inside,
                    InvalidState: invalid.Binding, ColorStyle: tonalStyle);
                using var tokens = filledStyle
                    ? Material.TextField(label, value.Binding, tokenOptions, width: width)
                    : Material.OutlinedTextField(label, value.Binding, tokenOptions, width: width);
                fieldWidget = tokens;
                var restPixels = Frame(hostReducedMotion: true);
                var bounds = Field().Node.Bounds;
                var atX = (int)bounds.X + width - 10;
                var atY = (int)bounds.Y + 12;
                var strokeY = (int)(bounds.Y + bounds.Height) - 1;
                var tonal = tonalStyle == Material3TextFieldColorStyle.Tonal;
                var fill = tonal ? filledStyle ? reference.SurfaceContainer : reference.OnPrimary
                    : filledStyle ? reference.SurfaceContainerHighest!.Value : backdrop;
                var stroke = tonal ? filledStyle ? fill : reference.OutlineVariant!.Value
                    : filledStyle ? reference.OnSurfaceVariant!.Value : reference.Outline;
                var hovered = Frame(idle with { MousePosition = new(atX, atY) }, hostReducedMotion: true);
                check(Pixel(restPixels, atX, atY) == Rgb(fill) && Pixel(restPixels, atX, strokeY) == Rgb(stroke) &&
                    Pixel(hovered, atX, strokeY) == Rgb(stroke),
                    $"The {tonalStyle} Material field uses its rest colors under the pointer (filled={filledStyle}, dark={dark})");

                Focus();
                var focusedPixels = Frame(hostReducedMotion: true);
                check(Pixel(focusedPixels, atX, atY) == Rgb(fill) && Pixel(focusedPixels, atX, strokeY) == Rgb(tonal ? stroke : reference.Primary),
                    $"The {tonalStyle} Material field paints the AndroidX focus roles (filled={filledStyle}, dark={dark})");

                if (!tonal && filledStyle)
                {
                    using var selection = fixture.Build(Draw, idle with { KeyEvents = [new(UiKey.A, true, KeyModifiers.Ctrl)] });
                    var selectionColor = new UiColor((reference.Primary.Rgba & 0x00FFFFFF) | (102u << 24));
                    check(selection.DrawLists.Any(list => list.RectFilledPrimitives?.Any(rect => rect.Color == selectionColor) == true),
                        $"The Material text selection uses Primary at 40 percent opacity (dark={dark})");
                }

                invalid.Value = true;
                var errorPixels = Frame(hostReducedMotion: true);
                var errorFill = tonal ? reference.ErrorContainer!.Value : fill;
                var errorBorder = tonal && filledStyle ? errorFill : reference.Error!.Value;
                check(Pixel(errorPixels, atX, atY) == Rgb(errorFill) && Pixel(errorPixels, atX, strokeY) == Rgb(errorBorder),
                    $"The {tonalStyle} Material field paints the AndroidX error roles (filled={filledStyle}, dark={dark})");

                disabled = true;
                var disabledPixels = Frame(hostReducedMotion: true);
                var disabledFill = tonal ? Composite(fill, backdrop, 97) : Rgb(fill);
                var disabledStroke = tonal ? filledStyle ? disabledFill : Rgb(stroke)
                    : Composite(reference.OnSurface, fill, filledStyle ? 97 : 31);
                check(NearRgb(Pixel(disabledPixels, atX, atY), disabledFill) && NearRgb(Pixel(disabledPixels, atX, strokeY), disabledStroke),
                    $"The {tonalStyle} Material field paints disabled colors even with an error (filled={filledStyle}, dark={dark})");
            }

            var palette = new Material3TextFieldColors(
                Unfocused: new(Container: new(30, 30, 30), Indicator: new(212, 212, 212)),
                Focused: new(Container: new(210, 210, 210), Indicator: new(92, 92, 92)),
                Error: new(Container: new(190, 60, 50), Indicator: new(238, 84, 48), SupportingText: new(241, 81, 65)),
                Disabled: new(Container: new(64, 65, 66), Indicator: new(115, 115, 115)));
            var styled = new Material3TextFieldOptions(Colors: palette, InvalidState: invalid.Binding);

            foreach (var kind in new[] { "single", "multiline", "secure" })
            {
                disabled = false;
                invalid.Value = false;
                using var colored = kind switch
                {
                    "multiline" => Material.OutlinedTextField(label, value.Binding, styled with { LineLimits = new(2, 2) },
                        width: width, supportingText: "Validation"),
                    "secure" => Material.OutlinedSecureTextField(label, value.Binding, styled, width: width, supportingText: "Validation"),
                    _ => Material.TextField(label, value.Binding, styled, width: width, supportingText: "Validation"),
                };
                fieldWidget = colored;
                var unfocused = Frame();
                var bounds = Field().Node.Bounds;
                var sampleX = (int)bounds.X + width - 10;
                var sampleY = (int)bounds.Y + 12;
                uint Fill(byte[] pixels) => Pixel(pixels, sampleX, sampleY);
                Focus();
                var onset = Frame();
                fixture.Context.State.AdvanceTime(.012f);
                var inFlight = Frame();
                var between = Fill(inFlight);
                check(Fill(unfocused) == 0x1e1e1e && Fill(onset) == Fill(unfocused) && between > 0x1e1e1e && between < 0xd2d2d2,
                    $"A {kind} text field paints its configured focus container through intermediate frames (dark={dark}, pixel={between:X6})");

                invalid.Value = true;
                var retargeted = Frame();
                check(Fill(retargeted) != 0xbe3c32 && Field().Node is { Invalid: true, Focused: true } && value.Value == "Data",
                    $"A {kind} field exposes a bound error while retaining the same edit focus and value (dark={dark})");
                fixture.Context.State.AdvanceTime(.45f);
                check(Fill(Frame()) == 0xbe3c32, $"A {kind} field settles at the error container (dark={dark})");

                invalid.Value = false;
                check(Fill(Frame(hostReducedMotion: true)) == 0xd2d2d2 && !Field().Node.Invalid,
                    $"A {kind} field snaps to the focus palette with reduced motion after clearing a bound error (dark={dark})");
                disabled = invalid.Value = true;
                check(Fill(Frame(hostReducedMotion: true)) == 0x404142,
                    $"A {kind} field selects the disabled palette before the error palette (dark={dark})");
            }

            disabled = false;
            var lensValue = new UiState<string>("AB12345678");
            using var lensField = Material.TextField(label, lensValue.Binding,
                new Material3TextFieldOptions(DisplayGrouping: new(GroupSize: 2, Separator: "-")), width: width);
            fieldWidget = lensField;
            Frame();
            var character = Field().Node.TextLayout!.GetCharacterExtents(4);
            var touch = idle with
            {
                MousePosition = new(character.X + character.Width / 2, character.Y + character.Height / 2),
                IsTouchContact = true,
                LeftMouseDown = true,
                LeftMousePressed = true
            };
            Frame(touch);
            Frame(touch with { LeftMouseDown = false, LeftMousePressed = false, LeftMouseReleased = true });
            var handle = fixture.Context.State.TouchTextSelection.FirstHit;
            var grip = new UiVector2(handle.X + handle.Width / 2, handle.Y + handle.Height / 2);
            Frame(touch with { MousePosition = grip });
            var drag = touch with { MousePosition = grip with { X = grip.X + 20 }, LeftMousePressed = false };
            using (var data = fixture.Build(Draw, drag))
            {
                var lens = data.DrawLists.Select(list => list.Scene3D?.WidgetTransform)
                    .FirstOrDefault(transform => transform?.ToParent.M11 == 1.65f)
                    ?? throw new InvalidOperationException("The touch drag did not submit a Vulkan magnifier.");
                var pixels = fixture.Render(data);
                var inner = lens.ParentClip;
                var left = (int)MathF.Ceiling(inner.X);
                var middle = (int)(inner.X + inner.Width / 2);
                var upper = (int)MathF.Ceiling(inner.Y);
                var surface = Rgb(reference.SurfaceContainerHigh ?? reference.SurfaceContainer);
                var outside = Pixel(pixels, left, upper);
                var inside = Pixel(pixels, middle, upper + 3);
                var ink = ContrastSum(pixels, new(middle - 20, upper + 12, 40, 20), surface);
                check(outside == Rgb(backdrop) && NearRgb(inside, surface) && ink > 500,
                    $"The Vulkan magnifier paints Material colors and enlarged text within rounded edges (dark={dark}, outside={outside:X6}, inside={inside:X6}, ink={ink})");
            }
            using (var outsideLine = fixture.Build(Draw, drag with { MousePosition = grip with { X = 395 } }))
                check(!outsideLine.DrawLists.Any(list => list.Scene3D?.WidgetTransform?.ToParent.M11 == 1.65f),
                    $"The Vulkan magnifier hides when the finger leaves the line (dark={dark})");
            Frame(drag with { LeftMouseDown = false, LeftMouseReleased = true });

            var secret = new UiState<string>("");
            using var secureLensField = Material.OutlinedSecureTextField(label, secret.Binding, width: width);
            fieldWidget = secureLensField;

            (UiRect Lens, byte[] Pixels) CaptureMaskedLens(string password)
            {
                secret.Value = password;
                Frame();
                var bounds = Field().Node.Bounds;
                var held = touch with { MousePosition = new(bounds.X + 48, bounds.Y + bounds.Height / 2) };
                Frame(held);
                fixture.Context.State.AdvanceTime(.55f);
                using var data = fixture.Build(Draw, held with { LeftMousePressed = false });
                var lens = data.DrawLists.Select(list => list.Scene3D?.WidgetTransform)
                    .FirstOrDefault(transform => transform?.ToParent.M11 == 1.65f)
                    ?? throw new InvalidOperationException("The protected input did not submit a Vulkan magnifier.");
                var pixels = fixture.Render(data);
                Frame(held with { LeftMouseDown = false, LeftMousePressed = false, LeftMouseReleased = true });
                return (lens.ParentClip, pixels);
            }

            var firstMask = CaptureMaskedLens("Private example");
            var secondMask = CaptureMaskedLens("New 12345678901");
            var lensArea = firstMask.Lens;
            var same = lensArea == secondMask.Lens;
            var lensLeft = (int)MathF.Ceiling(lensArea.X);
            var lensRight = (int)(lensArea.X + lensArea.Width);
            for (var y = (int)MathF.Ceiling(lensArea.Y); same && y < (int)(lensArea.Y + lensArea.Height); y++)
            {
                var row = (y * 400 + lensLeft) * 4;
                var bytes = (lensRight - lensLeft) * 4;
                same = firstMask.Pixels.AsSpan(row, bytes).SequenceEqual(secondMask.Pixels.AsSpan(row, bytes));
            }
            check(same, $"Different same-length passwords produce identical Vulkan magnifier pixels while masked (dark={dark})");
        }
    }

    private static uint Pixel(byte[] image, int x, int y)
    {
        var offset = (y * 400 + x) * 4;
        return (uint)(image[offset] << 16 | image[offset + 1] << 8 | image[offset + 2]);
    }

    private static uint Rgb(UiColor color) => (color.Rgba & 255) << 16 | color.Rgba & 0xFF00 | (color.Rgba >> 16) & 255;

    private static uint Composite(UiColor foreground, UiColor background, int alpha)
    {
        uint Channel(int shift) => (uint)(((foreground.Rgba >> shift & 255) * alpha + (background.Rgba >> shift & 255) * (255 - alpha) + 127) / 255);
        return Channel(0) << 16 | Channel(8) << 8 | Channel(16);
    }

    private static bool NearRgb(uint actual, uint expected)
        => Math.Abs((byte)actual - (byte)expected) <= 1
            && Math.Abs((byte)(actual >> 8) - (byte)(expected >> 8)) <= 1
            && Math.Abs((byte)(actual >> 16) - (byte)(expected >> 16)) <= 1;

    private static int LabelTop(byte[] image, int center, int top, uint backdrop)
    {
        for (var y = top - 12; y < top + 34; y++)
        {
            // Ignore the top stroke when locating the glyphs.
            if (y == top || y == top + 1)
                continue;
            for (var x = center - 30; x < center + 30; x++)
                if (Pixel(image, x, y) != backdrop)
                    return y;
        }
        return -1;
    }

    private static int CountBackground(byte[] image, int left, int right, int y, uint backdrop)
    {
        var count = 0;
        for (var x = left; x < right; x++)
            if (Pixel(image, x, y) == backdrop)
                count++;
        return count;
    }

    private static int ContrastSum(byte[] image, UiRect area, uint backdrop)
    {
        var sum = 0;
        for (var y = (int)area.Y; y < area.Y + area.Height; y++)
            for (var x = (int)area.X; x < area.X + area.Width; x++)
            {
                var color = Pixel(image, x, y);
                sum += Math.Abs((byte)(color >> 16) - (byte)(backdrop >> 16)) +
                    Math.Abs((byte)(color >> 8) - (byte)(backdrop >> 8)) +
                    Math.Abs((byte)color - (byte)backdrop);
            }
        return sum;
    }
}

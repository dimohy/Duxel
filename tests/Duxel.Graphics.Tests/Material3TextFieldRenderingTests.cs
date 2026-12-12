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
            var focusedClip = Field().Node.TextLayout!.ClipBounds;
            check(focusedY < top && turningY > focusedY && turningY < restY &&
                focusedClip.X > editingClip.X && focusedClip.Width < editingClip.Width &&
                focusedClip.Y == editingClip.Y && focusedClip.Height == editingClip.Height,
                $"Text field moves its label and reserves space for visible affixes (dark={dark}, y={restY}/{turningY}/{focusedY})");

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

            disabled = false;
            fixture.Context.State.ActiveId = null;
            fixture.Context.State.FocusedId = null;
            Frame(hostReducedMotion: true);
            var clipBeforeFocus = Field().Node.TextLayout!.ClipBounds;
            Focus();
            Frame(hostReducedMotion: true);
            var clipAfterFocus = Field().Node.TextLayout!.ClipBounds;
            check(clipBeforeFocus.Y - clipAfterFocus.Y == 8 && clipBeforeFocus.Height == clipAfterFocus.Height,
                $"The filled editor follows the label height without changing its line height (dark={dark})");
            fixture.Context.State.ActiveId = null;
            fixture.Context.State.FocusedId = null;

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
                    .FirstOrDefault(transform => transform?.ToParent.M11 == 1.25f)
                    ?? throw new InvalidOperationException("The touch drag did not submit a Vulkan magnifier.");
                var pixels = fixture.Render(data);
                var inner = lens.ParentClip;
                var left = (int)MathF.Ceiling(inner.X);
                var middle = (int)(inner.X + inner.Width / 2);
                var upper = (int)MathF.Ceiling(inner.Y);
                var surface = Rgb(reference.SurfaceContainerHighest ?? reference.SurfaceContainer);
                var outside = Pixel(pixels, left, upper);
                var inside = Pixel(pixels, middle, upper + 3);
                var ink = ContrastSum(pixels, new(middle - 20, upper + 12, 40, 20), surface);
                check(inner is { Width: 100, Height: 48 } && outside != surface && NearRgb(inside, surface) && ink > 500,
                    $"The Vulkan magnifier paints Material colors and enlarged text within rounded edges (dark={dark}, outside={outside:X6}, inside={inside:X6}, ink={ink})");
            }
            using (var outsideLine = fixture.Build(Draw, drag with { MousePosition = grip with { X = 395 } }))
                check(!outsideLine.DrawLists.Any(list => list.Scene3D?.WidgetTransform?.ToParent.M11 == 1.25f),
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
                    .FirstOrDefault(transform => transform?.ToParent.M11 == 1.25f)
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

        fixture.Context.SetDesign(Material3Theme.Light);
        CheckEnabledState(fixture, tree, idle, check);
        CheckTextScrollState(fixture, tree, idle, check);
        CheckCustomFieldLayout(fixture, tree, idle, check);
        CheckUnlabeledFields(fixture, tree, idle, check);
        CheckSupportingContent(fixture, tree, idle, check);
        CheckInlineContent(fixture, tree, idle, check);
        CheckInlineTypographyColors(fixture, tree, idle, check);
        CheckEditorTypography(fixture, tree, idle, check);
        CheckEditorBrushPrecedence(fixture, tree, idle, check);
        CheckEditorShaping(fixture, tree, idle, check);
        CheckTextLayoutNotifications(fixture, idle, check);
        CheckCompositionHeight(fixture, tree, idle, check);
        CheckCompositionWithoutNativeGeometry(idle, check);
        CheckSingleLineBreaks(idle, check);
        CheckMultilineCarriageReturns(idle, check);
        CheckImeDisplayGrouping(idle, check);
        CheckEditorInteractions(idle, check);
        CheckKeyboardActions(idle, check);
        CheckFocusPreview(fixture, tree, idle, check);
        var labelInk = new UiColor(195, 97, 9);
        var above = new Material3TextFieldOptions(LabelPosition: Material3TextFieldLabelPosition.Above,
            Colors: new(Unfocused: new(Label: labelInk), Focused: new(Label: labelInk)), ReducedMotion: true);
        foreach (var kind in new[] { "filled", "outlined", "secure", "outlined secure" })
        foreach (var rtl in new[] { false, true })
        {
            var value = new UiState<string>("");
            var field = kind switch
            {
                "filled" => Material.TextField("Label", value.Binding, above, width: width),
                "outlined" => Material.OutlinedTextField("Label", value.Binding, above, width: width),
                "secure" => Material.SecureTextField("Label", value.Binding, above, width: width),
                _ => Material.OutlinedSecureTextField("Label", value.Binding, above, width: width)
            };
            using var root = new UiThemeProvider(field) { Direction = rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.LeftToRight };
            using var data = fixture.Build(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: padding);
                root.Render(ui);
            }, idle);
            var left = float.PositiveInfinity;
            var right = float.NegativeInfinity;
            foreach (var list in data.DrawLists)
            foreach (var vertex in list.Vertices.AsSpan())
            {
                if (vertex.Color.Rgba != labelInk.Rgba)
                    continue;
                left = MathF.Min(left, vertex.Position.X);
                right = MathF.Max(right, vertex.Position.X);
            }
            var inset = rtl ? padding + width - right : left - padding;
            check(inset is >= 3 and <= 6,
                $"A {kind} field draws its above label at the Android start inset (RTL={rtl}; ink inset={inset})");
        }
    }

    private static void CheckSingleLineBreaks(UiInputState idle, Action<bool, string> check)
    {
        const string source = "A\r\nB\nC\rD";
        const string displayed = "A\uFEFF B C\uFEFFD";
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        using var tree = new UiAccessibilityTree();
        var clipboard = new LineBreakClipboard();
        var ime = new SingleLineImeTests.Handler();
        context.SetClipboard(clipboard);
        context.SetImeHandler(ime);
        context.SetAccessibilityTree(tree);
        context.SetDesign(Material3Theme.Light);
        ControlFontFixture.Configure(context);

        var value = new UiState<string>(string.Empty);
        var layout = new UiTextInputLayoutState();
        using var input = Material.TextField("Line breaks", value.Binding, new Material3TextFieldOptions
        {
            TextLayoutState = layout,
            InputTransformation = static (in UiTextInputChange edit) => new(edit.ProposedText, edit.ProposedSelection)
        }, width: 280);
        var screen = new EditorInteractionScreen(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            input.Render(ui);
        });
        Frame(idle);
        var node = Find();
        if (tree.RequestAction(node.Node.Id, node.RuntimeId, UiAccessibilityAction.Focus, wait: false) != UiAccessibilityResult.Success)
            throw new InvalidOperationException("Could not focus the line break test field.");
        Frame(idle);
        clipboard.Text = source;
        Shortcut(UiKey.V);
        var pasted = Find().Node;
        var line = layout.Result!.Lines.Single();
        check(value.Value == source && pasted.TextInfo?.Content.Text == displayed && !pasted.Multiline &&
            line.End == source.Length && line.TryGetCaretX(1, out var beforeCr) && line.TryGetCaretX(2, out var afterCr) &&
            line.TryGetCaretX(3, out var afterLf) && MathF.Abs(afterCr - beforeCr) < .01f && afterLf > afterCr,
            "A single-line Material editor preserves pasted CR and LF and projects them into one line with source offsets");

        Shortcut(UiKey.A);
        Shortcut(UiKey.C);
        check(clipboard.Text == displayed, "A single-line Material editor copies the displayed line break projection");

        value.Value = string.Empty;
        Frame(idle);
        ime.Preedit = source;
        Frame(idle);
        check(value.Value.Length == 0 && layout.Result is { DisplayedLength: 8, Lines.Count: 1 } &&
            Find().Node.TextInfo?.Content.Text == string.Empty,
            "Single-line IME preedit projects embedded line breaks and publishes only the committed value");
        ime.Preedit = null;
        ime.Pending = source;
        Frame(idle);
        check(value.Value == source && Find().Node.TextInfo?.Content.Text == displayed,
            "Committing single-line IME input preserves the original line breaks");

        node = Find();
        var rejected = tree.RequestAction(node.Node.Id, node.RuntimeId, UiAccessibilityAction.SetValue, "Q\u0001R", wait: false);
        var accepted = tree.RequestAction(node.Node.Id, node.RuntimeId, UiAccessibilityAction.SetValue, "Q\r\nR", wait: false);
        Frame(idle);
        check(rejected == UiAccessibilityResult.InvalidArgument && accepted == UiAccessibilityResult.Success &&
            value.Value == "Q\r\nR" && Find().Node.TextInfo?.Content.Text == "Q\uFEFF R",
            "Accessibility can set line breaks in a single-line Material editor and still rejects unrelated controls");

        UiAccessibilityElement Find() => tree.CaptureSnapshot().Elements.Single(entry => entry.Node.Name == "Line breaks");
        void Shortcut(UiKey key)
        {
            Frame(idle with { KeyEvents = [new(key, true, KeyModifiers.Ctrl)] });
            Frame(idle with { KeyEvents = [new(key, false, KeyModifiers.Ctrl)] });
        }
        void Frame(UiInputState state)
        {
            context.NewFrame(new(.02f, new(400, 180), new(1, 1)), state, new(0, 0, 400, 180), UiTextSettings.Default);
            context.Render(screen);
            using var draw = context.GetDrawData();
        }
    }

    private sealed class LineBreakClipboard : IUiClipboard
    {
        public string Text { get; set; } = string.Empty;
        public string GetText() => Text;
        public void SetText(string text) => Text = text;
    }

    private static void CheckMultilineCarriageReturns(UiInputState idle, Action<bool, string> check)
    {
        const string source = "A\r\nB\nC\rD";
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        using var tree = new UiAccessibilityTree();
        var clipboard = new LineBreakClipboard { Text = source };
        var ime = new SingleLineImeTests.Handler();
        context.SetClipboard(clipboard);
        context.SetImeHandler(ime);
        context.SetAccessibilityTree(tree);
        context.SetDesign(Material3Theme.Light);
        ControlFontFixture.Configure(context);

        foreach (var styled in new[] { false, true })
        {
            var value = new UiState<string>("");
            var layout = new UiTextInputLayoutState();
            using var input = Material.OutlinedTextField("Typed rows", value.Binding,
                new Material3TextFieldOptions(LineLimits: new(1, 6)) with
                {
                    TextLayoutState = layout,
                    InputTransformation = static (in UiTextInputChange edit) => new(edit.ProposedText, edit.ProposedSelection),
                    DisplayStyling = styled ? static display => display.Length == 0 ? [] :
                        [new(0, 1, new UiTextDefaults { Decoration = UiTextDecoration.Underline })] : null,
                }, width: 260);
            var screen = new EditorInteractionScreen(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 12);
                input.Render(ui);
            });
            Frame(idle);
            var node = Find();
            if (tree.RequestAction(node.Node.Id, node.RuntimeId, UiAccessibilityAction.Focus, wait: false) != UiAccessibilityResult.Success)
                throw new InvalidOperationException("Could not focus the multiline line break test field.");
            Frame(idle);
            clipboard.Text = source;
            Press(UiKey.V, KeyModifiers.Ctrl);
            check(value.Value == source && Find().Node.TextInfo?.Content.Text == source && layout.Result is { DisplayedLength: 8 } &&
                layout.Result.Lines.Select(row => row.Start).SequenceEqual([0, 3, 5]),
                $"Multiline paste preserves CRLF and starts a new row at LF (styled={styled})");
            var accessible = Find().Node.TextLayout!;
            check(accessible.GetRangeExtents(2, 2).X > accessible.GetRangeExtents(1, 1).X,
                $"Accessibility exposes the caret between CR and LF (styled={styled})");
            clipboard.Text = "";
            Press(UiKey.A, KeyModifiers.Ctrl);
            Press(UiKey.C, KeyModifiers.Ctrl);
            check(clipboard.Text == source, $"Multiline copy preserves the source line breaks (styled={styled})");

            value.Value = "A\r\nB";
            Frame(idle);
            node = Find();
            var content = node.Node.TextInfo!.Content;
            if (tree.RequestTextSelection(node.Node.Id, node.RuntimeId,
                new(content, 3, 3, canSetSelection: true, canEditText: true), wait: false) != UiAccessibilityResult.Success)
                throw new InvalidOperationException("Could not place the caret after CRLF.");
            Frame(idle);
            Press(UiKey.Backspace, KeyModifiers.None);
            check(value.Value == "A\rB" && layout.Result!.Lines.Count == 1 &&
                Find().Node.TextInfo?.CaretUtf16 == 2, $"Backspace after CRLF removes only LF (styled={styled})");

            value.Value = "";
            Frame(idle);
            ime.Preedit = source;
            Frame(idle);
            check(value.Value.Length == 0 && Find().Node.TextInfo?.Content.Text == "" &&
                layout.Result is { DisplayedLength: 8, Lines.Count: 3 },
                $"Multiline preedit projects CR without changing the committed source (styled={styled})");
            ime.Preedit = null;
            ime.Pending = source;
            Frame(idle);
            check(value.Value == source && layout.Result is { DisplayedLength: 8, Lines.Count: 3 },
                $"Multiline IME commit keeps CR and LF (styled={styled})");

            UiAccessibilityElement Find() => tree.CaptureSnapshot().Elements.Single(entry => entry.Node.Name == "Typed rows");
            void Press(UiKey key, KeyModifiers modifiers)
            {
                Frame(idle with { KeyEvents = [new(key, true, modifiers)] });
                Frame(idle with { KeyEvents = [new(key, false, modifiers)] });
            }
            void Frame(UiInputState state)
            {
                context.NewFrame(new(.02f, new(400, 230), new(1, 1)), state, new(0, 0, 400, 230), UiTextSettings.Default);
                context.Render(screen);
                using var draw = context.GetDrawData();
            }
        }
    }

    private static void CheckImeDisplayGrouping(UiInputState idle, Action<bool, string> check)
    {
        foreach (var multiline in new[] { false, true })
        foreach (var kind in new[] { "filled", "outlined", "Fluent 2" })
        {
            using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
            using var tree = new UiAccessibilityTree();
            var ime = new SingleLineImeTests.Handler();
            context.SetImeHandler(ime);
            context.SetAccessibilityTree(tree);
            context.SetDesign(Material3Theme.Light);
            ControlFontFixture.Configure(context);

            var value = new UiState<string>("AB12");
            var layout = new UiTextInputLayoutState();
            var options = new Material3TextFieldOptions(LineLimits: multiline ? new(2, 4) : null, DisplayGrouping: new(2))
            {
                TextLayoutState = layout
            };
            const string label = "Grouped IME";
            using UiWidget field = kind switch
            {
                "filled" => Material.TextField(label, value.Binding, options, width: 280),
                "outlined" => Material.OutlinedTextField(label, value.Binding, options, width: 280),
                _ when multiline => Fluent.Textarea(label, value.Binding, 256, 280, 100,
                    new UiMultilineInputOptions { DisplayGrouping = new(2), TextLayoutState = layout }),
                _ => Fluent.Input(label, value.Binding, 256, 280,
                    new UiInputOptions { DisplayGrouping = new(2), TextLayoutState = layout })
            };
            var publishesFormattedText = kind != "Fluent 2";
            var variant = $"{(multiline ? "multiline" : "single-line")} {kind}";
            var screen = new EditorInteractionScreen(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 12);
                field.Render(ui);
            });
            Frame(idle);
            var node = Find();
            if (tree.RequestAction(node.Node.Id, node.RuntimeId, UiAccessibilityAction.Focus, wait: false) != UiAccessibilityResult.Success)
                throw new InvalidOperationException("Could not focus the grouped field.");
            Frame(idle);
            Press(UiKey.Home);
            Press(UiKey.RightArrow);
            ime.Preedit = "XYZ";
            ime.PreeditCaret = 0;
            Frame(idle);
            var first = ime.Caret;
            ime.PreeditCaret = 3;
            Frame(idle);
            var textLayout = Find().Node.TextLayout!;
            check(value.Value == "AB12" && textLayout.Content.Text == (publishesFormattedText ? "AB-12" : "AB12") &&
                layout.Result is { DisplayedLength: 10, Lines.Count: 1 },
                $"Preedit participates in display grouping without committing its value ({variant}, length={layout.Result?.DisplayedLength})");
            var b = textLayout.GetRangeExtents(1, 2);
            var origin = textLayout.GetRangeExtents(0, 0).X;
            var row = layout.Result!.Lines[0];
            check(first.X < ime.Caret.X && b.Width > 0 && row.End == 10 &&
                row.TryGetCaretX(5, out var beforeSeparator) && MathF.Abs(origin + beforeSeparator - ime.Caret.X) <= 2 &&
                row.TryGetCaretX(6, out var startOfB) && MathF.Abs(origin + startOfB - b.X) <= 2,
                $"IME caret lies before the separator and accessibility maps B after it ({variant}, ime={ime.Caret.X}, B={b.X})");
            ime.Preedit = null;
            Frame(idle);
            check(layout.Result?.DisplayedLength == 5 && value.Value == "AB12",
                $"Canceling preedit restores committed grouping ({variant})");
            ime.Preedit = "XYZ";
            Frame(idle);
            ime.Preedit = null;
            ime.Pending = "XYZ";
            Frame(idle);
            check(value.Value == "AXYZB12" && Find().Node.TextInfo?.Content.Text == (publishesFormattedText ? "AX-YZ-B1-2" : "AXYZB12") &&
                layout.Result?.DisplayedLength == 10, $"Committing preedit preserves the displayed grouping and stores raw input ({variant})");

            value.Value = "AB12";
            Frame(idle);
            Press(UiKey.Home);
            Press(UiKey.RightArrow);
            Press(UiKey.LeftArrow, KeyModifiers.Shift);
            ime.Preedit = "XYZ";
            Frame(idle);
            var replaced = Find().Node.TextLayout!;
            var replacingCaret = ime.Caret.X;
            check(value.Value == "AB12" && replaced.Content.Text == (publishesFormattedText ? "AB-12" : "AB12") &&
                layout.Result is { DisplayedLength: 8 } && replaced.GetCharacterExtents(0).Width == 0 &&
                replaced.GetCharacterExtents(1).Width > 0 && MathF.Abs(replaced.GetCharacterExtents(1).X - replacingCaret) <= 2,
                $"Composing over a selection shows the replacement and maps only visible committed geometry ({variant})");
            ime.Preedit = null;
            Frame(idle);
            check(value.Value == "AB12" && layout.Result?.DisplayedLength == 5 &&
                context.State.GetSelection(node.Node.Id) == new UiTextSelection(1, 0) && Find().Node.TextLayout!.GetCharacterExtents(0).Width > 0,
                $"Canceling the replacement restores the reversed selection and character geometry ({variant})");
            ime.Preedit = "XYZ";
            Frame(idle);
            ime.Preedit = null;
            ime.Pending = "XYZ";
            Frame(idle);
            check(value.Value == "XYZB12" && layout.Result?.DisplayedLength == 8 && MathF.Abs(replacingCaret - ime.Caret.X) <= 2,
                $"Committing the replacement changes only the selected span without a caret jump ({variant})");

            UiAccessibilityElement Find() => tree.CaptureSnapshot().Elements.Single(entry => entry.Node.Name == label);
            void Press(UiKey key, KeyModifiers modifier = KeyModifiers.None)
            {
                Frame(idle with { KeyEvents = [new(key, true, modifier)], Modifiers = modifier });
                Frame(idle with { KeyEvents = [new(key, false, modifier)], Modifiers = modifier });
            }
            void Frame(UiInputState state)
            {
                context.NewFrame(new(.02f, new(400, 210), new(1, 1)), state, new(0, 0, 400, 210), UiTextSettings.Default);
                context.Render(screen);
                using var draw = context.GetDrawData();
            }
        }
    }

    private static void CheckCompositionWithoutNativeGeometry(UiInputState idle, Action<bool, string> check)
    {
        foreach (var kind in new[] { "filled", "outlined", "secure", "outlined secure", "Fluent 2" })
        {
            using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
            using var tree = new UiAccessibilityTree();
            context.SetAccessibilityTree(tree);
            var fluent = kind == "Fluent 2";
            context.SetDesign(fluent ? UiCompiledDesign.Windows11 : Material3Theme.Light);
            ControlFontFixture.Configure(context);
            context.SetPlatformTextBackend(new RunOnlyTextBackend());
            var ime = new SingleLineImeTests.Handler();
            context.SetImeHandler(ime);
            var ink = fluent ? new UiColor(36, 36, 36) : new UiColor(132, 21, 163);
            var value = new UiState<string>("AB");
            var isSecure = kind.Contains("secure", StringComparison.Ordinal);
            var options = new Material3TextFieldOptions
            {
                TextStyle = new(FontSize: 18, Color: ink),
                DisplayGrouping = isSecure ? null : new(GroupSize: 1),
                DisplayStyling = isSecure ? null : text => [new(0, text.Length, new(Color: ink))]
            };
            using var field = kind switch
            {
                "filled" => Material.TextField(kind, value.Binding, options, width: 300),
                "outlined" => Material.OutlinedTextField(kind, value.Binding, options, width: 300),
                "secure" => Material.SecureTextField(kind, value.Binding, options, width: 300),
                "Fluent 2" => Fluent.Input(kind, value.Binding, maxLength: 256, width: 300, new UiInputOptions
                {
                    DisplayGrouping = options.DisplayGrouping,
                    DisplayStyling = options.DisplayStyling
                }),
                _ => Material.OutlinedSecureTextField(kind, value.Binding, options, width: 300)
            };
            var screen = new EditorInteractionScreen(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 12);
                field.Render(ui);
            });
            UiDrawData Frame()
            {
                context.NewFrame(new(.016f, new(400, 160), new(1, 1)), idle, new(0, 0, 400, 160), UiTextSettings.Default);
                context.Render(screen);
                return context.GetDrawData();
            }
            UiAccessibilityElement Node() => tree.CaptureSnapshot().Elements.Single(e => e.Node.Name == kind &&
                e.Node.Role == UiAccessibilityRole.Edit);
            using (Frame()) { }
            var id = Node().Node.Id;
            context.State.FocusedId = context.State.ActiveId = id;
            context.State.SetCursor(id, 1);
            context.State.SetSelection(id, new(1, 1));
            ime.Preedit = "H";
            using var draw = Frame();
            var underline = draw.DrawLists.SelectMany(list => list.RectFilledPrimitives is { } rects ? rects.AsSpan().ToArray() : [])
                .Where(rect => rect.Color == ink && rect.Rect.Height == 1 && rect.Rect.Width > 1)
                .Select(rect => rect.Rect).SingleOrDefault();
            var node = Node().Node;
            var bOffset = fluent ? 1 : 2;
            var correctGeometry = isSecure ? node.TextInfo is null && node.TextLayout is null
                : node.TextInfo?.Content.Text == (fluent ? "AB" : "A-B") && node.TextLayout is { } accessible &&
                    accessible.GetRangeExtents(bOffset, bOffset + 1).X > ime.Caret.X;
            check(value.Value == "AB" && ime.Owner == id && correctGeometry &&
                underline is { Width: > 1 } && MathF.Abs(underline.X + underline.Width - ime.Caret.X) <= 1,
                $"Styled {kind} uses one composition layout with matching underline and host caret without native line geometry ({underline}; {ime.Caret})");
        }
    }

    private static void CheckTextLayoutNotifications(PresentationReuseTests.Fixture fixture, UiInputState idle,
        Action<bool, string> check)
    {
        var value = new UiState<string>("AB1234");
        var layouts = new UiTextInputLayoutState();
        var callbacks = 0;
        var notified = 0;
        UiTextInputLayoutResult? seen = null;
        layouts.Changed += result =>
        {
            notified++;
            seen = result;
        };
        var options = new Material3TextFieldOptions(DisplayGrouping: new(GroupSize: 2, Separator: "-"))
        {
            TextLayoutState = layouts,
            OnTextLayout = () =>
            {
                if (ReferenceEquals(layouts.Result, seen))
                    callbacks++;
            },
        };
        using var field = Material.TextField("Layout", value.Binding, options, width: 300);
        Frame(field);
        var first = layouts.Result!;
        Frame(field);
        check(first.DisplayedLength == 8 && first.Lines.Count == 1 && first.Lines[0].End == 8 &&
            first.FirstBaseline > 0 && first.Lines[0].TryGetCaretX(8, out var end) && end > 0 &&
            callbacks == 1 && notified == 1, "A stable editor publishes its projected display layout once, before the action runs");
        value.Value = "AB123499";
        Frame(field);
        check(callbacks == 2 && notified == 2 && layouts.Result!.DisplayedLength == 11 && first.DisplayedLength == 8,
            "An edited value publishes a new immutable layout snapshot");

        var multi = new UiTextInputLayoutState();
        using var multiField = Material.OutlinedTextField("Wrapped layout", new UiState<string>("First\nSecond").Binding,
            new Material3TextFieldOptions(LineLimits: new(1, 3)) { TextLayoutState = multi }, width: 300);
        Frame(multiField);
        check(multi.Result is { Lines.Count: 2 } result &&
            result.Lines[0].End == 5 && result.Lines[1].Start == 6 && result.LastBaseline > result.FirstBaseline,
            "Multiline layout exposes separate visual rows and their baselines");

        var secure = new UiTextInputLayoutState();
        var passwordValue = new UiState<string>("Private");
        using var password = Material.OutlinedSecureTextField("Password layout", passwordValue.Binding,
            new Material3TextFieldOptions(ObfuscationMode: UiTextObfuscationMode.Hidden) { TextLayoutState = secure },
            width: 300, trailingContent: Material.Text("Slot"));
        Frame(password);
        var firstPasswordLayout = secure.Result;
        passwordValue.Value = "WWWWWWW";
        Frame(password);
        check(secure.Result is { DisplayedLength: 7, Lines.Count: 1 } masked && masked.TextSize.X > 0 &&
            firstPasswordLayout is { } firstMaskedLayout && masked.TextSize == firstMaskedLayout.TextSize &&
            masked.Lines[0].Bounds == firstMaskedLayout.Lines[0].Bounds,
            "A secure editor with a child slot publishes the same mask geometry for different passwords of the same length");

        void Frame(UiWidget widget)
        {
            using var frame = fixture.Build(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 16);
                widget.Render(ui);
            }, idle);
        }
    }

    private static void CheckCompositionHeight(PresentationReuseTests.Fixture fixture, UiAccessibilityTree tree,
        UiInputState idle, Action<bool, string> check)
    {
        var ime = new SingleLineImeTests.Handler();
        fixture.Context.SetImeHandler(ime);
        try
        {
            foreach (var label in new[] { "Filled growth", "Outlined growth", "Search growth" })
            {
                var value = new UiState<string>(string.Empty);
                var layouts = new UiTextInputLayoutState();
                var scroll = new UiTextScrollState();
                var limits = new Material3TextFieldLineLimits(1, 3);
                var options = new Material3TextFieldOptions(LineLimits: limits) { TextLayoutState = layouts, ScrollState = scroll };
                var field = label switch
                {
                    "Filled growth" => Material.TextField(label, value.Binding, options, width: 224),
                    "Outlined growth" => Material.OutlinedTextField(label, value.Binding, options, width: 224),
                    _ => Material.SearchInputField(label, value.Binding, width: 224,
                        options: new() { LineLimits = limits, ScrollState = scroll })
                };
                using var column = Dux.Column(new(Spacing: 0, MainAxisSize: UiMainAxisSize.Min), field);
                const string composing = "one\ntwo\nthree";
                ime.Preedit = ime.Pending = null;
                Frame();
                var node = Node();
                if (tree.RequestAction(node.Node.Id, node.RuntimeId, UiAccessibilityAction.Focus, wait: false)
                    != UiAccessibilityResult.Success)
                    throw new InvalidOperationException($"Could not focus {label}.");
                Frame();
                var initial = Node().Node.Bounds.Height;
                ime.Preedit = composing;
                Frame();
                var grown = Node().Node.Bounds.Height;
                check(grown > initial && (label == "Search growth" || layouts.Result is { Lines.Count: 3 })
                    && value.Value.Length == 0 && Node().Node.TextInfo?.Content.Text == string.Empty,
                    label + " grows during IME preedit while accessible and bound text stay uncommitted");
                ime.Preedit = composing + "\nfour\nfive";
                Frame();
                check(Node().Node.Bounds.Height == grown && scroll.MaximumOffset > 0 && scroll.Offset > 0
                    && value.Value.Length == 0, label + " keeps its maximum height and scrolls excess preedit rows");
                ime.Preedit = null;
                Frame();
                check(Node().Node.Bounds.Height == initial && value.Value.Length == 0,
                    label + " returns to its original height when preedit is cancelled");
                ime.Preedit = composing;
                Frame();
                ime.Preedit = null;
                ime.Pending = composing;
                Frame();
                Frame();
                check(Node().Node.Bounds.Height == grown && value.Value == composing,
                    label + " retains the composed height and updates the binding on commit");

                UiAccessibilityElement Node() => tree.CaptureSnapshot().Elements.Single(element => element.Node.Name == label
                    && element.Node.Role is UiAccessibilityRole.Edit or UiAccessibilityRole.SearchBox);
                void Frame()
                {
                    using var frame = fixture.Build(ui =>
                    {
                        ui.EnableRootViewportContentLayout(contentPadding: 12);
                        column.Render(ui);
                    }, idle);
                }
            }
        }
        finally
        {
            fixture.Context.SetImeHandler(null);
        }
    }

    private static void CheckEditorTypography(PresentationReuseTests.Fixture fixture, UiAccessibilityTree tree, UiInputState idle,
        Action<bool, string> check)
    {
        const string label = "Styled editor";
        var foreground = new UiColor(31, 92, 150);
        var value = new UiState<string>("Reference");
        var inherited = new UiTextDefaults(FontSize: 24, LineHeight: 44, Color: new(166, 48, 128));
        var style = new Material3TextFieldTextStyle(FontSize: 30, Weight: UiTextWeight.Bold, LetterSpacing: 1, Color: foreground);
        foreach (var kind in new[] { "filled", "outlined", "secure", "outlined secure", "multiline" })
        {
            var options = new Material3TextFieldOptions(AlwaysMinimized: true, ReducedMotion: true)
            {
                TextStyle = style,
            };
            using var plain = Create(options with { TextStyle = null });
            using var custom = Material.ProvideTextStyle(Create(options), inherited);
            _ = Draw(plain);
            var plainNode = Editor();
            var pixels = Draw(custom);
            var customNode = Editor();
            var password = kind.Contains("secure", StringComparison.Ordinal);
            var color = Rgb(foreground);
            var ink = false;
            for (var y = (int)customNode.Bounds.Y; !ink && y < customNode.Bounds.Y + customNode.Bounds.Height; y++)
                for (var x = (int)customNode.Bounds.X; !ink && x < customNode.Bounds.X + customNode.Bounds.Width; x++)
                    ink = Pixel(pixels, x, y) == color;
            check(ink && customNode.Bounds.Height > plainNode.Bounds.Height &&
                (password ? customNode.IsPassword && customNode.TextLayout is null
                    : customNode.TextLayout!.GetCharacterExtents(0).Width > plainNode.TextLayout!.GetCharacterExtents(0).Width),
                $"The {kind} editor inherits line height, uses its own font and color, and preserves secure text privacy");

            UiWidget Create(Material3TextFieldOptions settings) => kind switch
            {
                "filled" => Material.TextField(label, value.Binding, settings, width: 320),
                "outlined" => Material.OutlinedTextField(label, value.Binding, settings, width: 320),
                "secure" => Material.SecureTextField(label, value.Binding, settings, width: 320),
                "outlined secure" => Material.OutlinedSecureTextField(label, value.Binding, settings, width: 320),
                _ => Material.TextField(label, value.Binding, settings with { LineLimits = new(2, 2) }, width: 320),
            };
        }

        UiAccessibilityNode Editor() => tree.CaptureSnapshot().Elements.Single(e => e.Node.Name == label &&
            e.Node.Role == UiAccessibilityRole.Edit).Node;

        byte[] Draw(UiWidget widget) => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 16);
            widget.Render(ui);
        }, idle);
    }

    private static void CheckEditorBrushPrecedence(PresentationReuseTests.Fixture fixture, UiAccessibilityTree tree,
        UiInputState idle, Action<bool, string> check)
    {
        const string label = "Editor brush precedence";
        var value = new UiState<string>("WWWW WWWW");
        var outerInk = new UiColor(183, 18, 41);
        var editorInk = new UiColor(19, 131, 52);
        var rangeInk = new UiColor(33, 62, 210);
        var outer = new UiTextDefaults(FontSize: 30, Color: outerInk) { Brush = SolidGradient(outerInk) };
        var fieldBrush = SolidGradient(editorInk);
        foreach (var outlined in new[] { false, true })
        {
            var kind = outlined ? "outlined multiline" : "filled single-line";
            var localColor = Draw(new(Color: editorInk));
            check(localColor.HasEditor && !localColor.HasOuter,
                $"An explicit foreground clears the inherited brush in a {kind} Material field ({localColor})");
            var retained = Draw(new() { Brush = fieldBrush }, text =>
                [new(0, text.Length, new(Weight: UiTextWeight.Bold))]);
            check(retained.HasEditor && !retained.HasOuter,
                $"The {kind} editor uses its own brush inside a formatted span without a foreground ({retained})");
            var overridden = Draw(new() { Brush = fieldBrush }, text =>
                [new(0, 4, new(Color: rangeInk))]);
            check(overridden.HasRange && overridden.HasEditor && !overridden.HasOuter,
                $"A solid range clears the {kind} editor brush only for those glyphs ({overridden})");
            var inherited = Draw(new(), text => [new(0, 4, new(Color: rangeInk))]);
            check(inherited.HasRange && inherited.HasOuter && !inherited.HasEditor,
                $"The {kind} editor keeps the enclosing brush outside an explicitly colored range ({inherited})");

            (bool HasOuter, bool HasEditor, bool HasRange) Draw(Material3TextFieldTextStyle style,
                UiTextDisplayStyling? styling = null)
            {
                var options = new Material3TextFieldOptions(AlwaysMinimized: true, ReducedMotion: true)
                {
                    TextStyle = style, DisplayStyling = styling, LineLimits = outlined ? new(2, 2) : null,
                    LabelPosition = Material3TextFieldLabelPosition.None
                };
                using var field = Material.ProvideTextStyle(outlined
                    ? Material.OutlinedTextField(label, value.Binding, options, width: 320)
                    : Material.TextField(label, value.Binding, options, width: 320), outer);
                var pixels = fixture.Capture(ui =>
                {
                    ui.EnableRootViewportContentLayout(contentPadding: 16);
                    field.Render(ui);
                }, idle);
                var bounds = tree.CaptureSnapshot().Elements.Single(e => e.Node.Name == label &&
                    e.Node.Role == UiAccessibilityRole.Edit).Node.Bounds;
                var hasOuter = false;
                var hasEditor = false;
                var hasRange = false;
                for (var y = (int)bounds.Y; y < bounds.Y + bounds.Height; y++)
                for (var x = (int)bounds.X; x < bounds.X + bounds.Width; x++)
                {
                    var pixel = Pixel(pixels, x, y);
                    hasOuter |= pixel == Rgb(outerInk);
                    hasEditor |= pixel == Rgb(editorInk);
                    hasRange |= pixel == Rgb(rangeInk);
                }
                return (hasOuter, hasEditor, hasRange);
            }
        }

        static UiTextBrush SolidGradient(UiColor color) => new(stops: [new(color), new(color)]);
    }

    private static void CheckEditorShaping(PresentationReuseTests.Fixture fixture, UiAccessibilityTree tree, UiInputState idle,
        Action<bool, string> check)
    {
        const string label = "Kerning sample";
        const string text = "AVAVAVAV";
        const string enabled = "'kern' on";
        const string disabled = "'kern' off";
        var state = new UiState<string>(text);
        foreach (var kind in new[] { "filled", "outlined", "multiline filled", "multiline outlined", "secure", "outlined secure" })
        {
            var a = Draw(kind, enabled);
            var b = Draw(kind, disabled);
            check(b.TextSize.X > a.TextSize.X && Caret(a) < Caret(b) && state.Value == text,
                $"{kind} kerning changes both the displayed advance and the caret without editing text ({a.TextSize.X} / {b.TextSize.X})");
            var centered = Draw(kind, disabled, paragraph: new(UiParagraphAlignment.Center, LineHeight: 40));
            var line = centered.Lines[0].Bounds;
            check(line.Height == 40 && MathF.Abs(line.X - (centered.ViewportSize.X - line.Width) / 2) < .05f
                && Caret(centered) > Caret(b) && state.Value == text,
                $"{kind} applies paragraph alignment and height to both the visible line and the caret ({line})");
            if (kind.Contains("secure", StringComparison.Ordinal))
            {
                var masked = Draw(kind, disabled, mask: true);
                var editor = Editor();
                check(masked.TextSize.X != b.TextSize.X && masked.DisplayedLength == text.Length &&
                    editor.IsPassword && editor.Value is null && editor.TextLayout is null,
                    $"{kind} shapes its visible mask without publishing the secure value");
            }
        }

        var scaled = Draw("outlined", disabled, scale: 1.25f);
        var normal = Draw("outlined", disabled);
        check(MathF.Abs(scaled.TextSize.X - 1.25f * normal.TextSize.X) < .5f && Caret(scaled) > Caret(normal),
            "Geometric scaling and OpenType features both reach the same caret geometry");

        fixture.Context.SetDesign(UiCompiledDesign.Windows11Dark);
        try
        {
            var fluentKerned = FluentWidth(enabled);
            var fluentUnkerned = FluentWidth(disabled);
            check(fluentUnkerned > fluentKerned, "Fluent TextField uses the same OpenType shaping for its accessible caret");
            var left = FluentStart(null);
            var right = FluentStart(new(UiParagraphAlignment.Right));
            check(right > left + 100, $"Fluent TextField uses the shared paragraph alignment for accessible character bounds ({left} / {right})");
        }
        finally
        {
            fixture.Context.SetDesign(Material3Theme.Light);
        }

        UiTextInputLayoutResult Draw(string kind, string features, bool mask = false, float scale = 1, UiTextParagraphStyle? paragraph = null)
        {
            var layout = new UiTextInputLayoutState();
            var secure = kind.Contains("secure", StringComparison.Ordinal);
            var options = new Material3TextFieldOptions(AlwaysMinimized: true, ReducedMotion: true)
            {
                TextLayoutState = layout,
                TextStyle = new(FontSize: 24)
                {
                    FontFeatureSettings = features, LocaleList = "en-US",
                    TextGeometricTransform = scale == 1 ? null : new(scale),
                    ParagraphStyle = paragraph,
                },
                ObfuscationMode = secure ? (mask ? UiTextObfuscationMode.Hidden : UiTextObfuscationMode.Visible)
                    : UiTextObfuscationMode.System,
                LineLimits = kind.StartsWith("multiline", StringComparison.Ordinal) ? new(2, 2) : null,
            };
            using var field = kind switch
            {
                "secure" => Material.SecureTextField(label, state.Binding, options, width: 320),
                "outlined secure" => Material.OutlinedSecureTextField(label, state.Binding, options, width: 320),
                "outlined" or "multiline outlined" => Material.OutlinedTextField(label, state.Binding, options, width: 320),
                _ => Material.TextField(label, state.Binding, options, width: 320)
            };
            Capture(field);
            return layout.Result!;
        }

        float FluentWidth(string settings)
        {
            using var field = Fluent.TextField(label, state.Binding, inputOptions: new(Width: 320)
            {
                Shaping = new(settings, "en-US"),
            });
            Capture(field);
            var layout = Editor().TextLayout!;
            return layout.GetCharacterExtents(text.Length - 1).X - layout.GetCharacterExtents(0).X;
        }

        float FluentStart(UiTextParagraphStyle? paragraph)
        {
            using var field = Fluent.TextField(label, state.Binding, inputOptions: new(Width: 320)
            {
                Shaping = new() { ParagraphStyle = paragraph },
            });
            Capture(field);
            return Editor().TextLayout!.GetCharacterExtents(0).X;
        }

        float Caret(UiTextInputLayoutResult result) => result.Lines[0].TryGetCaretX(text.Length - 1, out var x) ? x : float.NaN;
        UiAccessibilityNode Editor() => tree.CaptureSnapshot().Elements.Single(element =>
            element.Node is { Name: label, Role: UiAccessibilityRole.Edit }).Node;
        void Capture(UiWidget field) => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 16);
            field.Render(ui);
        }, idle);
    }

    private static void CheckEnabledState(PresentationReuseTests.Fixture fixture, UiAccessibilityTree tree, UiInputState idle,
        Action<bool, string> check)
    {
        const string label = "Editable value";
        const string actionName = "Field action";
        foreach (var kind in new[] { "filled", "outlined", "multiline filled", "multiline outlined", "secure", "outlined secure" })
        {
            var value = new UiState<string>("AB");
            var enabled = new UiState<bool>(true);
            var options = new Material3TextFieldOptions(ReducedMotion: true) { EnabledState = enabled.Binding };
            var multiline = options with { LineLimits = new(2, 3) };
            var slot = Material.IconButton(actionName, Material3Symbol.Close, () => value.Value = "");
            using var field = kind switch
            {
                "filled" => Material.TextField(label, value.Binding, options, width: 280, trailingContent: slot),
                "outlined" => Material.OutlinedTextField(label, value.Binding, options, width: 280, trailingContent: slot),
                "multiline filled" => Material.TextField(label, value.Binding, multiline, width: 280, trailingContent: slot),
                "multiline outlined" => Material.OutlinedTextField(label, value.Binding, multiline, width: 280, trailingContent: slot),
                "secure" => Material.SecureTextField(label, value.Binding, options, width: 280, trailingContent: slot),
                _ => Material.OutlinedSecureTextField(label, value.Binding, options, width: 280, trailingContent: slot)
            };
            UiAccessibilityElement Find(string name, UiAccessibilityRole role) =>
                tree.CaptureSnapshot().Elements.Single(element => element.Node.Name == name && element.Node.Role == role);
            UiAccessibilityElement Editor() => Find(label, UiAccessibilityRole.Edit);
            void Frame(UiInputState input)
            {
                using var draw = fixture.Build(ui =>
                {
                    ui.EnableRootViewportContentLayout(contentPadding: 12);
                    field.Render(ui);
                }, input);
            }
            void Click(UiRect bounds, float horizontal = .5f)
            {
                var pointer = idle with { MousePosition = new(bounds.X + bounds.Width * horizontal, bounds.Y + bounds.Height / 2) };
                Frame(pointer with { LeftMouseDown = true, LeftMousePressed = true });
                Frame(pointer with { LeftMouseReleased = true });
            }
            void Type(char c) => Frame(idle with { CharEvents = [new(c)] });

            Frame(idle);
            var original = Editor();
            Click(original.Node.Bounds);
            Type('X');
            check(Editor().Node.Focused && value.Value == "ABX", $"The enabled {kind} field accepts an edit");

            enabled.Value = false;
            Type('Z');
            var disabled = Editor();
            var child = Find(actionName, UiAccessibilityRole.Button);
            Click(child.Node.Bounds);
            check(!disabled.Node.Enabled && !disabled.Node.Focused && !child.Node.Enabled
                && disabled.RuntimeId == original.RuntimeId && disabled.Node.Bounds == original.Node.Bounds && value.Value == "ABX",
                $"Disabling the active {kind} field preserves identity, bounds, and value and disables its icon action");

            enabled.Value = true;
            Frame(idle);
            var restored = Editor();
            Click(restored.Node.Bounds, .65f);
            Type('Y');
            check(restored.Node.Enabled && !restored.Node.Focused
                && restored.RuntimeId == original.RuntimeId && Editor().Node.Focused && value.Value == "ABXY",
                $"Re-enabling the {kind} field permits focus and editing again");
        }
    }

    private static void CheckTextScrollState(PresentationReuseTests.Fixture fixture, UiAccessibilityTree tree,
        UiInputState idle, Action<bool, string> check)
    {
        const string label = "Scroll field";
        foreach (var kind in new[] { "filled", "outlined with trailing action", "multiline", "Fluent 2" })
        {
            var multiline = kind == "multiline";
            var text = multiline ? string.Join('\n', Enumerable.Repeat("Project notes", 12))
                : string.Concat(Enumerable.Repeat("Project notes ", 12));
            var value = new UiState<string>(text);
            var scroll = new UiTextScrollState();
            var updates = 0;
            scroll.Changed += () => updates++;
            var options = new Material3TextFieldOptions { ScrollState = scroll };
            scroll.ScrollTo(48);
            using var field = kind switch
            {
                "filled" => Material.TextField(label, value.Binding, options, width: 220),
                "outlined with trailing action" => Material.OutlinedTextField(label, value.Binding, options, width: 220,
                    trailingContent: Material.IconButton("Clear", Material3Symbol.Close, () => value.Value = "")),
                "multiline" => Material.OutlinedTextField(label, value.Binding, options with { LineLimits = new(2, 2) }, width: 220),
                _ => new UiTextFieldWidget(label, value.Binding, inputOptions: new(220) { ScrollState = scroll })
            };

            void Frame(UiInputState input)
            {
                using var draw = fixture.Build(ui =>
                {
                    ui.EnableRootViewportContentLayout(contentPadding: 12);
                    field.Render(ui);
                }, input);
            }
            UiAccessibilityElement Editor() => tree.CaptureSnapshot().Elements.Single(element =>
                element.Node.Role == UiAccessibilityRole.Edit && element.Node.Name == label);

            Frame(idle);
            var offset = scroll.Offset;
            var viewport = scroll.ViewportSize;
            var scrolledText = Editor().Node.TextLayout!.GetCharacterExtents(5);
            scroll.ScrollTo(0);
            Frame(idle);
            var restoredText = Editor().Node.TextLayout!.GetCharacterExtents(5);
            var shift = multiline ? restoredText.Y - scrolledText.Y : restoredText.X - scrolledText.X;
            check(offset == 48 && MathF.Abs(shift - 48) < .01f && updates >= 2 && viewport > 0 &&
                scroll.MaximumOffset > 48 && value.Value == text, $"App-controlled scrolling moves the {kind} viewport without editing text");

            var editor = Editor();
            if (tree.RequestAction(editor.Node.Id, editor.RuntimeId, UiAccessibilityAction.Focus, wait: false) != UiAccessibilityResult.Success)
                throw new InvalidOperationException("Could not focus the scroll fixture.");
            Frame(idle);
            Frame(idle with { KeyEvents = [new(UiKey.End, true, KeyModifiers.Ctrl)], Modifiers = KeyModifiers.Ctrl });
            Frame(idle with { KeyEvents = [new(UiKey.End, false, KeyModifiers.None)] });
            check(scroll.Offset > 0 && scroll.Offset <= scroll.MaximumOffset &&
                Editor().Node.TextInfo!.CaretUtf16 == text.Length && value.Value == text,
                $"Caret navigation publishes the {kind} viewport");

            scroll.ScrollTo(float.MaxValue);
            Frame(idle);
            var clamped = scroll.Offset == scroll.MaximumOffset;
            value.Value = "OK";
            Frame(idle);
            check(clamped && scroll.Offset == 0 && scroll.MaximumOffset == 0,
                $"The {kind} viewport clamps to its live scroll range");
        }

        var state = new UiTextScrollState();
        var first = new UiTextScrollState();
        var otherText = new UiState<string>("Text");
        using var shared = Material.TextField(label, otherText.Binding, new Material3TextFieldOptions { ScrollState = state });
        using var fluent = new UiTextFieldWidget(label, otherText.Binding, inputOptions: new(220) { ScrollState = first });
        void Mount(UiWidget editor)
        {
            using var draw = fixture.Build(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 12);
                editor.Render(ui);
            }, idle);
        }
        Mount(shared);
        Mount(fluent);
        var denied = false;
        try { fluent.InputOptions = fluent.InputOptions with { ScrollState = state }; }
        catch (InvalidOperationException) { denied = true; }
        check(denied && ReferenceEquals(fluent.InputOptions.ScrollState, first), "An occupied scroll state cannot replace an editor's live state");

        var updatesOnReplacement = 0;
        state.Changed += () => updatesOnReplacement++;
        using var replacement = Material.OutlinedTextField(label, otherText.Binding,
            new Material3TextFieldOptions { ScrollState = state }, width: 180);
        shared.Dispose();
        Mount(replacement);
        check(updatesOnReplacement > 0, "A replacement can be built before the previous editor retires, then mount with the same state");
        replacement.Dispose();
        fluent.InputOptions = fluent.InputOptions with { ScrollState = state };
        using var another = Material.OutlinedTextField(label, otherText.Binding,
            new Material3TextFieldOptions { ScrollState = first });
        Mount(another);
        check(ReferenceEquals(fluent.InputOptions.ScrollState, state), "Disposing or rebinding an editor releases its scroll state");
    }

    private static void CheckCustomFieldLayout(PresentationReuseTests.Fixture fixture, UiAccessibilityTree tree,
        UiInputState idle, Action<bool, string> check)
    {
        const string label = "Custom outline";
        const int width = 240;
        const float start = 32, end = 24;
        var fill = new UiColor(64, 157, 100);
        var stroke = new UiColor(108, 37, 178);
        var background = new UiColor(239, 236, 224);
        var colors = new Material3TextFieldStateColors(Container: fill, Indicator: stroke);
        var appearance = new Material3TextFieldOptions(AlwaysMinimized: true, ReducedMotion: true,
            Colors: new(Focused: colors, Unfocused: colors))
        {
            ContentPadding = new(Start: start, Top: 20, End: end, Bottom: 12),
            Corners = new(TopStart: new(Radius: 28), BottomStart: new(Radius: 28)),
        };
        fixture.Context.SetDesign(Material3Theme.Light);
        foreach (var rtl in new[] { false, true })
        foreach (var kind in new[] { "filled", "outlined", "secure", "outlined secure", "multiline" })
        {
            var value = new UiState<string>("XY");
            var viewport = new UiTextScrollState();
            var options = appearance with { ScrollState = viewport, CutCorners = kind.Contains("outlined", StringComparison.Ordinal) };
            using var field = kind switch
            {
                "filled" => Material.TextField(label, value.Binding, options, width: width),
                "outlined" => Material.OutlinedTextField(label, value.Binding, options, width: width),
                "secure" => Material.SecureTextField(label, value.Binding, options, width: width),
                "outlined secure" => Material.OutlinedSecureTextField(label, value.Binding, options, width: width),
                _ => Material.OutlinedTextField(label, value.Binding, options with { LineLimits = new(2, 2) }, width: width)
            };
            using var root = new UiThemeProvider(field, paintBackground: false)
                { Direction = rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.LeftToRight };
            var image = Draw(root);
            var node = Editor();
            var x = (int)node.Bounds.X;
            var y = (int)node.Bounds.Y;
            var bottom = (int)(node.Bounds.Y + node.Bounds.Height) - 1;
            var clippedX = rtl ? x + width - 3 : x + 2;
            var squareX = rtl ? x + 2 : x + width - 3;
            var ink = Pixel(image, x + width / 2, bottom);
            var outside = Pixel(image, x - 3, y + 3);
            var topCorner = Pixel(image, clippedX, y + 3);
            var bottomCorner = Pixel(image, clippedX, bottom - 3);
            var square = Pixel(image, squareX, bottom - 3);
            check(NearRgb(topCorner, outside) && NearRgb(bottomCorner, outside)
                && NearRgb(square, Rgb(fill))
                && NearRgb(ink, Rgb(stroke)),
                $"The {kind} field paints its mirrored outline and clips the stroke (RTL={rtl}, backdrop={outside:X6}, corners={topCorner:X6}/{bottomCorner:X6}/{square:X6}, stroke={ink:X6})");
            var hasPrivateText = kind.Contains("secure", StringComparison.Ordinal);
            var editor = node.TextLayout?.ClipBounds;
            var expectedX = rtl ? end : start;
            check(hasPrivateText
                ? node.IsPassword && node.TextLayout is null && viewport.ViewportSize == width - start - end
                : editor is { } rect && rect.X - node.Bounds.X == expectedX && rect.Width == width - start - end
                    && rect.Y > node.Bounds.Y && (kind != "multiline" || rect.Y + rect.Height == node.Bounds.Y + node.Bounds.Height - 12),
                $"The {kind} field applies logical padding and keeps secure accessibility private (RTL={rtl}, viewport={viewport.ViewportSize})");
        }

        var note = new UiState<string>("XY");
        var icon = Material.IconButton("Action", Material3Symbol.Close, () => {});
        using var decorated = Material.OutlinedTextField(label, note.Binding, appearance, width: width,
            trailingContent: icon);
        Draw(decorated);
        var decoratedNode = Editor();
        check(decoratedNode.TextLayout!.ClipBounds.Width == width - start - 48 - (end - 12),
            "Padding accounts for the inset of an owned trailing icon");

        using var narrow = Material.TextField(label, note.Binding, appearance, width: 26);
        Draw(narrow);
        var narrowNode = Editor();
        check(narrowNode.TextLayout!.ClipBounds.Width is > 0 and <= 26,
            "Oversized insets shrink before consuming a narrow editor's text viewport");

        var polygon = Material3SurfacePolygon.FromVertices([new(.2f, 0), new(1, 0), new(1, 1), new(0, 1)]);
        using var polygonField = Material.TextField(label, note.Binding, appearance with { Corners = null, Polygon = polygon }, width: width);
        var polygonImage = Draw(polygonField);
        var polygonBounds = Editor().Bounds;
        check(Pixel(polygonImage, (int)polygonBounds.X + 2, (int)polygonBounds.Y + 2) == Rgb(background)
            && Pixel(polygonImage, (int)polygonBounds.X + width / 2, (int)polygonBounds.Y + 2) == Rgb(fill),
            "The filled field paints the supplied polygon rather than a rounded rectangle");

        var rejectsInvalidPadding = false;
        try { using var invalid = Material.TextField(label, note.Binding, appearance with { ContentPadding = new(Top: -1) }); }
        catch (ArgumentOutOfRangeException) { rejectsInvalidPadding = true; }
        var rejectsConflictingShape = false;
        try { using var invalid = Material.TextField(label, note.Binding, appearance with { Polygon = polygon }); }
        catch (ArgumentException) { rejectsConflictingShape = true; }
        check(rejectsInvalidPadding && rejectsConflictingShape, "Text field options reject invalid padding and conflicting outlines");

        UiAccessibilityNode Editor() => tree.CaptureSnapshot().Elements.Single(element =>
            element.Node.Name == label && element.Node.Role == UiAccessibilityRole.Edit).Node;

        byte[] Draw(UiWidget widget)
        {
            using var drawn = fixture.Build(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 18);
                ui.GetWindowDrawList().AddRectFilled(new(0, 0, 400, 180), background, ui.WhiteTextureId);
                widget.Render(ui);
            }, idle);
            return fixture.Render(drawn);
        }
    }

    private static void CheckUnlabeledFields(PresentationReuseTests.Fixture fixture, UiAccessibilityTree tree,
        UiInputState idle, Action<bool, string> check)
    {
        const string name = "Preset name";
        const string hint = "Enter preset";
        const int padding = 28;
        const int width = 240;
        var backdrop = new UiColor(46, 115, 91);
        fixture.Context.SetDesign(Material3Theme.Light);

        foreach (var outlined in new[] { false, true })
        foreach (var kind in new[] { "single-line", "multiline", "secure" })
        {
            var empty = new UiState<string>("");
            var options = new Material3TextFieldOptions(LabelPosition: Material3TextFieldLabelPosition.None,
                Prefix: "ID", Suffix: "Hz", ReducedMotion: true)
            {
                LineLimits = kind == "multiline" ? new(2, 2) : null,
            };
            UiWidget Create(string label, string? placeholder, Material3TextFieldOptions appearance)
                => (outlined, kind == "secure") switch
                {
                    (true, true) => Material.OutlinedSecureTextField(label, empty.Binding, appearance, width: width, placeholder: placeholder),
                    (false, true) => Material.SecureTextField(label, empty.Binding, appearance, width: width, placeholder: placeholder),
                    (true, false) => Material.OutlinedTextField(label, empty.Binding, appearance, width: width, placeholder: placeholder),
                    _ => Material.TextField(label, empty.Binding, appearance, width: width, placeholder: placeholder),
                };

            byte[] Draw(UiWidget widget)
            {
                using var frame = fixture.Build(ui =>
                {
                    ui.EnableRootViewportContentLayout(contentPadding: padding);
                    ui.GetWindowDrawList().AddRectFilled(new(0, 0, 400, 180), backdrop, ui.WhiteTextureId);
                    widget.Render(ui);
                }, idle);
                return fixture.Render(frame);
            }

            using var field = Create(name, hint, options);
            var resting = Draw(field);
            var editor = tree.CaptureSnapshot().Elements.Single(element =>
                element.Node.Role == UiAccessibilityRole.Edit && element.Node.Name == name);
            var focus = tree.RequestAction(editor.Node.Id, editor.RuntimeId, UiAccessibilityAction.Focus, wait: false);
            var focused = Draw(field);
            var focusedEditor = tree.CaptureSnapshot().Elements.Single(element => element.Node.Id == editor.Node.Id);
            var label = $"{(outlined ? "outlined" : "filled")} {kind}";
            check(editor.Node.Bounds.Y == padding && focus == UiAccessibilityResult.Success && focusedEditor.Node.Focused,
                $"The unlabeled {label} starts at its allocated top and retains an accessible name and focus");
            if (outlined)
                check(CountBackground(focused, padding + 8, padding + width - 8, padding, Rgb(backdrop)) == 0,
                    $"The focused unlabeled {label} outlines the full upper edge between the corners");

            using var renamed = Create("Different accessible name", hint, options);
            check(Draw(renamed).AsSpan().SequenceEqual(resting), $"The unlabeled {label} never paints its accessible name");
            using var noHint = Create("No hint", null, options);
            using var noAffixes = Create("No affixes", hint, options with { Prefix = null, Suffix = null });
            check(!Draw(noHint).AsSpan().SequenceEqual(resting) && !Draw(noAffixes).AsSpan().SequenceEqual(resting),
                $"The empty, unfocused unlabeled {label} paints the placeholder and affixes");
        }
    }

    private static void CheckSupportingContent(PresentationReuseTests.Fixture fixture, UiAccessibilityTree tree,
        UiInputState idle, Action<bool, string> check)
    {
        const int width = 160;
        const string label = "Field with supporting content";
        const string buttonLabel = "Clear input";
        fixture.Context.SetDesign(Material3Theme.Light);
        var value = new UiState<string>("Value");
        var invalid = new UiState<bool>(false);
        var idleInk = new UiColor(60, 45, 85);
        var errorInk = new UiColor(150, 20, 35);
        var options = new Material3TextFieldOptions(InvalidState: invalid.Binding, Colors: new(
            Unfocused: new(SupportingText: idleInk), Error: new(SupportingText: errorInk)));

        foreach (var kind in new[] { "filled", "outlined", "secure", "outlined secure", "multiline" })
        {
            invalid.Value = false;
            value.Value = "Value";
            var clicks = 0;
            var probe = new SupportingContentProbe();
            var button = Material.TextButton(buttonLabel, () => { clicks++; value.Value = ""; });
            var appearance = options with
            {
                SupportingContent = Dux.Column(new UiFlexOptions(), probe, button),
            };
            using var field = kind switch
            {
                "filled" => Material.TextField(label, value.Binding, appearance, width: width),
                "outlined" => Material.OutlinedTextField(label, value.Binding, appearance, width: width),
                "secure" => Material.SecureTextField(label, value.Binding, appearance, width: width),
                "outlined secure" => Material.OutlinedSecureTextField(label, value.Binding, appearance, width: width),
                _ => Material.OutlinedTextField(label, value.Binding, appearance with { LineLimits = new(2, 2) }, width: width),
            };
            Draw(field);
            var editor = Find(label, UiAccessibilityRole.Edit);
            var action = Find(buttonLabel, UiAccessibilityRole.Button);
            check(editor.Node.Bounds.Width == width && probe.OfferedWidth == width - 32
                && action.Node.Bounds.X == editor.Node.Bounds.X + 16
                && action.Node.Bounds.Y >= editor.Node.Bounds.Y + editor.Node.Bounds.Height + 4,
                $"The {kind} editor gives owned supporting content its padded width below the input");
            check(probe.Defaults.FontSize == 12 && probe.Defaults.LineHeight == 16 && probe.Defaults.Color == idleInk,
                $"The {kind} supporting slot inherits Body Small and the resting color");
            invalid.Value = true;
            Draw(field);
            check(probe.Defaults.Color == errorInk && Find(label, UiAccessibilityRole.Edit).Node.Invalid,
                $"The {kind} supporting slot receives the bound error color");
            var invoke = tree.RequestAction(action.Node.Id, action.RuntimeId, UiAccessibilityAction.Invoke, wait: false);
            Draw(field);
            check(invoke == UiAccessibilityResult.Success && clicks == 1 && value.Value.Length == 0,
                $"The {kind} supporting button retains its own accessible action");
        }

        var rtlButton = Material.TextButton(buttonLabel, () => {});
        using var rtlField = new UiThemeProvider(Material.TextField(label, value.Binding,
            options with { SupportingContent = rtlButton }, width: width), paintBackground: false)
            { Direction = UiFlowDirection.RightToLeft };
        Draw(rtlField);
        var inputBounds = Find(label, UiAccessibilityRole.Edit).Node.Bounds;
        var buttonBounds = Find(buttonLabel, UiAccessibilityRole.Button).Node.Bounds;
        check(buttonBounds.X + buttonBounds.Width == inputBounds.X + inputBounds.Width - 16,
            "The supporting slot insets its logical start in a right-to-left field");

        bool Rejects(Func<UiWidget> create)
        {
            try { using var field = create(); return false; }
            catch (ArgumentException error) when (error.ParamName == "options") { return true; }
        }
        using var duplicate = Material.TextButton(buttonLabel, () => {});
        var conflicted = options with { SupportingContent = duplicate };
        check(Rejects(() => Material.TextField(label, value.Binding, conflicted, supportingText: "Help"))
            && Rejects(() => Material.TextField(label, value.Binding, conflicted, trailingContent: duplicate)),
            "Supporting content rejects a duplicate string or owner before taking ownership");

        void Draw(UiWidget field)
        {
            using var frame = fixture.Build(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 12);
                field.Render(ui);
            }, idle);
        }

        UiAccessibilityElement Find(string name, UiAccessibilityRole role) => tree.CaptureSnapshot().Elements.Single(
            element => element.Node.Name == name && element.Node.Role == role);
    }

    private sealed class SupportingContentProbe : UiControlWidget
    {
        internal float OfferedWidth { get; private set; }
        internal UiTextDefaults Defaults { get; private set; }

        protected override UiVector2 MeasureContent(UiControlContext context)
        {
            OfferedWidth = context.LayoutConstraints.MaxWidth;
            return context.LayoutConstraints.Constrain(new(500, 10));
        }

        protected override void RenderControl(UiImmediateContext ui)
            => Defaults = new UiControlContext(ui).TextDefaults;
    }

    private static void CheckInlineTypographyColors(PresentationReuseTests.Fixture fixture, UiAccessibilityTree tree,
        UiInputState idle, Action<bool, string> check)
    {
        const string name = "Slot typography colors";
        var large = new UiColor(114, 23, 171);
        var small = new UiColor(23, 100, 55);
        var palette = new UiColor(72, 76, 18);
        var state = new Material3TextFieldStateColors(Label: palette, Placeholder: palette, Prefix: palette,
            Suffix: palette, SupportingText: palette);
        var label = new InlineFieldProbe(new(36, 12));
        var hint = new InlineFieldProbe(new(36, 12));
        var prefix = new InlineFieldProbe(new(24, 12));
        var suffix = new InlineFieldProbe(new(24, 12));
        var support = new InlineFieldProbe(new(40, 12));
        var value = new UiState<string>("");
        var options = new Material3TextFieldOptions(Colors: new(Focused: state, Unfocused: state), ReducedMotion: true)
        {
            LabelContent = label, PlaceholderContent = hint, PrefixContent = prefix,
            SuffixContent = suffix, SupportingContent = support,
        };
        using var root = Material.MaterialTheme(Material.OutlinedTextField(name, value.Binding, options, width: 240),
            new(Typography:
            [
                new(Material3TextStyle.BodyLarge, new(Color: large)),
                new(Material3TextStyle.BodySmall, new(Color: small)),
            ]));
        Draw();
        check(label.Ink == large && support.Ink == small && hint.Appearances == 0 && prefix.Appearances == 0,
            "An expanded empty field uses BodyLarge for its label and BodySmall for supporting content");
        var element = tree.CaptureSnapshot().Elements.Single(e => e.Node.Role == UiAccessibilityRole.Edit && e.Node.Name == name);
        var focused = tree.RequestAction(element.Node.Id, element.RuntimeId, UiAccessibilityAction.Focus, wait: false);
        Draw();
        check(focused == UiAccessibilityResult.Success && label.Ink == small && support.Ink == small &&
            hint.Ink == large && prefix.Ink == large && suffix.Ink == large,
            "A focused field applies explicit BodyLarge and BodySmall foregrounds to their decoration slots");

        void Draw() => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 16);
            root.Render(ui);
        }, idle);
    }

    private static void CheckInlineContent(PresentationReuseTests.Fixture fixture, UiAccessibilityTree tree,
        UiInputState idle, Action<bool, string> check)
    {
        const string label = "Inline widget field";
        const string hintName = "Enter a reference";
        var hintInk = new UiColor(30, 65, 90);
        var prefixInk = new UiColor(117, 58, 13);
        var suffixInk = new UiColor(180, 36, 49);
        var style = new Material3TextFieldStateColors(Placeholder: hintInk, Prefix: prefixInk, Suffix: suffixInk);
        fixture.Context.SetDesign(Material3Theme.Light);
        var styleOptions = new Material3TextFieldOptions(LabelPosition: Material3TextFieldLabelPosition.None,
            Prefix: "unused prefix", Suffix: "unused suffix", Colors: new(Focused: style, Unfocused: style), ReducedMotion: true);

        foreach (var kind in new[] { "filled", "outlined", "secure", "outlined secure", "multiline" })
        {
            var value = new UiState<string>("");
            var hint = new InlineFieldProbe(new(46, 42));
            var prefix = new InlineFieldProbe(new(34, 30));
            var suffix = new InlineFieldProbe(new(20, 17));
            var options = styleOptions with { PlaceholderContent = hint, PrefixContent = prefix, SuffixContent = suffix };
            using var field = kind switch
            {
                "filled" => Material.TextField(label, value.Binding, options, width: 220, placeholder: hintName),
                "outlined" => Material.OutlinedTextField(label, value.Binding, options, width: 220, placeholder: hintName),
                "secure" => Material.SecureTextField(label, value.Binding, options, width: 220, placeholder: hintName),
                "outlined secure" => Material.OutlinedSecureTextField(label, value.Binding, options, width: 220, placeholder: hintName),
                _ => Material.OutlinedTextField(label, value.Binding, options with { LineLimits = new(1, 2) },
                    width: 220, placeholder: hintName),
            };
            Draw(field);
            var editor = Editor();
            check(editor.Bounds.Height >= 74 && editor.Hint == hintName
                && hint.Bounds is { Height: 42 } && hint.Ink == hintInk
                && prefix.Bounds is { Height: 30 } && prefix.Ink == prefixInk && suffix.Ink == suffixInk
                && prefix.Bounds.X + prefix.Bounds.Width < hint.Bounds.X && hint.Bounds.X + hint.Bounds.Width < suffix.Bounds.X,
                $"The {kind} input lays out tall hint and affix widgets with their slot colors and accessible hint");
            var appearances = hint.Appearances;
            value.Value = "ABC";
            Draw(field);
            var occupied = Editor().Bounds;
            check(hint.Appearances == appearances && occupied.Height < editor.Bounds.Height
                && occupied.Width == editor.Bounds.Width,
                $"The {kind} input releases the hidden hint's space without changing width");
            value.Value = "";
            Draw(field);
            check(hint.Appearances > appearances && Editor().Bounds == editor.Bounds,
                $"The {kind} input restores the hint's space when cleared");
        }

        var rtlValue = new UiState<string>("");
        var rtlPrefix = new InlineFieldProbe(new(32, 16));
        var rtlSuffix = new InlineFieldProbe(new(20, 16));
        using var rtlRoot = new UiThemeProvider(Material.TextField(label, rtlValue.Binding,
            styleOptions with { PrefixContent = rtlPrefix, SuffixContent = rtlSuffix }, width: 220), paintBackground: false)
            { Direction = UiFlowDirection.RightToLeft };
        Draw(rtlRoot);
        check(rtlPrefix.Bounds.X > rtlSuffix.Bounds.X, "Owned prefix and suffix mirror with the input direction");

        var oversized = new InlineFieldProbe(new(132, 80));
        using var narrow = Material.TextField(label, rtlValue.Binding, styleOptions with { PrefixContent = oversized }, width: 84,
            trailingContent: Material.IconButton("Clear", Material3Symbol.Close, () => { }));
        Draw(narrow);
        check(oversized.Appearances == 0 && Editor().TextLayout?.ClipBounds.Width >= 36 && Editor().Bounds.Height == 56,
            "A narrow field omits oversized affix geometry");

        var progress = new UiState<float>(-1);
        var animatedLabel = new InlineFieldProbe(new(54, 30));
        var animatedHint = new InlineFieldProbe(new(50, 16));
        var animatedPrefix = new InlineFieldProbe(new(32, 16));
        using var animated = Material.OutlinedTextField(label, rtlValue.Binding, new Material3TextFieldOptions
        {
            LabelContent = animatedLabel,
            LabelMinimizedProgress = progress.Binding,
            PlaceholderContent = animatedHint,
            PrefixContent = animatedPrefix,
        }, width: 220);
        Draw(animated);
        var target = tree.CaptureSnapshot().Elements.Single(element => element.Node.Id == Editor().Id);
        var expanded = progress.Value == 0 && animatedHint.Appearances == 0 && animatedPrefix.Appearances == 0;
        var focus = tree.RequestAction(target.Node.Id, target.RuntimeId, UiAccessibilityAction.Focus, wait: false);
        Draw(animated);
        fixture.Context.State.AdvanceTime(.085f);
        Draw(animated);
        check(expanded && focus == UiAccessibilityResult.Success && progress.Value is > 0 and < 1
            && animatedHint.Appearances > 0 && animatedPrefix.Appearances > 0,
            "Hint and affix appear as the published label progress moves");
        check(animatedLabel.Appearances > 0 && Editor().Bounds.Y == 27,
            "A custom outline label reserves half its measured height");

        using var fluentInput = Fluent.Input(label, rtlValue.Binding, 128, 220, new UiInputOptions(Placeholder: hintName));
        Draw(fluentInput);
        var fluentHint = Editor().Hint;
        using var fluentTextarea = Fluent.Textarea(label, rtlValue.Binding, 128, 220, 64,
            new UiMultilineInputOptions { Placeholder = hintName });
        Draw(fluentTextarea);
        check(fluentHint == hintName && Editor().Hint == hintName,
            "The shared input kernels expose placeholder hints for Fluent Input and Textarea as well");

        void Draw(UiWidget field)
        {
            using var frame = fixture.Build(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 12);
                field.Render(ui);
            }, idle);
        }

        UiAccessibilityNode Editor() => tree.CaptureSnapshot().Elements.Single(element =>
            element.Node.Name == label && element.Node.Role == UiAccessibilityRole.Edit).Node;
    }

    private sealed class InlineFieldProbe(UiVector2 size) : UiControlWidget
    {
        internal int Appearances { get; private set; }
        internal UiRect Bounds { get; private set; }
        internal UiColor? Ink { get; private set; }

        protected override UiVector2 MeasureContent(UiControlContext context) => context.LayoutConstraints.Constrain(size);

        protected override void RenderControl(UiImmediateContext ui)
        {
            var origin = ui.AllocateLayoutBox(size);
            Bounds = new(origin.X, origin.Y, size.X, size.Y);
            Ink = new UiControlContext(ui).TextDefaults.Color;
            Appearances++;
            ui.FinishLayoutBox(origin, size);
        }
    }

    private static void CheckKeyboardActions(UiInputState idle, Action<bool, string> check)
    {
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        using var tree = new UiAccessibilityTree();
        var ime = new SingleLineImeTests.Handler();
        context.SetAccessibilityTree(tree);
        context.SetImeHandler(ime);
        context.SetDesign(Material3Theme.Light);
        ControlFontFixture.Configure(context);
        var first = new UiState<string>("");
        var second = new UiState<string>("");
        var notes = new UiState<string>("");
        var actionCount = 0;
        string? valueAtAction = null;
        Action? continueLater = null;
        var next = new UiTextKeyboardOptions(UiTextImeAction.Next, PerformDefaultAction: true)
        {
            KeyboardType = UiTextKeyboardType.Email,
            Capitalization = UiTextKeyboardCapitalization.Words,
            AutoCorrectEnabled = false,
            OnAction = () => { actionCount++; valueAtAction = first.Value; }
        };
        var done = new UiTextKeyboardOptions(UiTextImeAction.Done);
        var previous = new UiTextKeyboardOptions(UiTextImeAction.Previous)
        {
            HandleAction = perform =>
            {
                continueLater = perform;
                perform();
                perform();
            }
        };
        var intercept = new UiTextKeyboardOptions(UiTextImeAction.Next) { OnAction = () => actionCount++ };
        using var root = Dux.Column(new UiFlexOptions(Spacing: 4),
            Material.TextField("First", first.Binding, options: new() { KeyboardOptions = next }),
            Material.OutlinedSecureTextField("Second", second.Binding,
                options: new()
                {
                    KeyboardOptions = done with
                    {
                        KeyboardType = UiTextKeyboardType.Number,
                        Capitalization = UiTextKeyboardCapitalization.Sentences,
                        AutoCorrectEnabled = true
                    }
                }),
            Material.TextField("Previous", second.Binding, options: new() { KeyboardOptions = previous }),
            Material.OutlinedTextField("Intercept", second.Binding, options: new() { KeyboardOptions = intercept }),
            Material.OutlinedTextField("Notes", notes.Binding, options: new(LineLimits: new(2, 3))
                { KeyboardOptions = done with { ShowKeyboardOnFocus = false, KeyboardType = UiTextKeyboardType.Text } }),
            Material.TextField("Read only", second.Binding, options: new() { KeyboardOptions = intercept }, readOnly: true),
            new UiTextFieldWidget("Fluent", second.Binding, inputOptions: new(240)
                { KeyboardOptions = done with { ShowKeyboardOnFocus = true, KeyboardType = UiTextKeyboardType.Phone } }));
        var screen = new EditorInteractionScreen(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 8);
            root.Render(ui);
        });
        void Frame(UiInputState input)
        {
            context.NewFrame(new(1f / 60, new(450, 640), new(1, 1)), input,
                new(0, 0, 450, 640), UiTextSettings.Default);
            context.Render(screen);
            using var draw = context.GetDrawData();
        }
        UiAccessibilityElement Find(string name) => tree.CaptureSnapshot().Elements.Single(element =>
            element.Node.Name == name && element.Node.Role == UiAccessibilityRole.Edit);
        bool Focused(string name) => context.State.FocusedId == Find(name).Node.Id;
        void Focus(string name)
        {
            var node = Find(name);
            if (tree.RequestAction(node.Node.Id, node.RuntimeId, UiAccessibilityAction.Focus, wait: false) != UiAccessibilityResult.Success)
                throw new InvalidOperationException("Could not focus the keyboard action field.");
            Frame(idle);
        }
        var enter = new UiKeyEvent(UiKey.Enter, true, KeyModifiers.None);
        void Press(UiKeyEvent key)
        {
            Frame(idle with { KeyEvents = [key] });
            Frame(idle with { KeyEvents = [key with { IsDown = false }] });
        }

        Frame(idle);
        Focus("First");
        check(ime.KeyboardType == UiTextKeyboardType.Email && ime.KeyboardAction == UiTextImeAction.Next
            && ime.InputHints is { Capitalization: UiTextKeyboardCapitalization.Words, AutoCorrectEnabled: false }
            && ime.KeyboardShows == 1 && ime.ShownInput == ime.Owner,
            "Email focus publishes layout, capitalization and correction hints and asks to show the keyboard once");
        ime.Preedit = "하";
        Press(enter);
        check(Focused("First") && actionCount == 0 && first.Value.Length == 0,
            "The physical Enter is reserved for active IME composition");
        ime.Preedit = null;
        ime.Pending = "한";
        Press(enter);
        check(Focused("First") && actionCount == 0 && first.Value == "한",
            "An Enter sharing the commit frame does not advance focus");
        Press(enter with { IsRepeat = true });
        check(Focused("First") && actionCount == 0, "A repeated Enter does not run the editor action");
        ime.Pending = "글";
        Press(enter with { IsImeAction = true });
        check(Focused("Second") && actionCount == 1 && first.Value == "한글" && valueAtAction == first.Value && ime.Dismissals == 0,
            "Explicit IME Next sees the updated binding and does not activate the next field");
        var secondOwner = ime.Owner;
        check(ime.KeyboardType == UiTextKeyboardType.NumberPassword && ime.KeyboardShows == 2
            && ime.InputHints is { Capitalization: UiTextKeyboardCapitalization.Unspecified, AutoCorrectEnabled: false },
            "Secure numeric focus requests a password layout and suppresses text assistance hints");
        Press(enter);
        check(Focused("Second") && ime.Dismissals == 1 && ime.DismissedInput == secondOwner && ime.Owner == secondOwner,
            "Done requests one keyboard dismissal and preserves the secure editor's IME owner");
        check(ime.KeyboardShows == 2, "Done does not reopen the keyboard while focus stays on the editor");

        Focus("Previous");
        Press(enter);
        continueLater?.Invoke();
        Frame(idle);
        check(Focused("Second") && continueLater is not null && ime.Dismissals == 1,
            "A custom keyboard handler can continue to the previous field once");
        Focus("Intercept");
        Press(enter);
        check(Focused("Intercept") && actionCount == 2, "A custom Next action can intercept focus navigation");
        var previousShows = ime.KeyboardShows;
        Focus("Notes");
        check(ime.KeyboardType == UiTextKeyboardType.Text && ime.KeyboardShows == previousShows,
            "The multiline editor supplies its hint without showing the keyboard on focus when disabled");
        var bounds = Find("Notes").Node.Bounds;
        var tap = idle with { MousePosition = new(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2), IsTouchContact = true };
        Frame(tap with { LeftMousePressed = true, LeftMouseDown = true });
        Frame(tap with { LeftMouseReleased = true });
        check(ime.KeyboardShows == previousShows + 1 && ime.ShownInput == ime.Owner,
            "A direct touch still shows the keyboard when focus alone does not");
        Press(enter);
        check(Focused("Notes") && notes.Value == "\n" && ime.Dismissals == 1,
            "Physical Enter inserts a newline into a multiline Done field");
        Press(enter with { IsImeAction = true });
        check(Focused("Notes") && notes.Value == "\n" && ime.Dismissals == 2,
            "Explicit multiline IME Done requests dismissal without inserting a newline");
        previousShows = ime.KeyboardShows;
        Focus("Read only");
        Press(enter);
        check(Focused("Read only") && actionCount == 2, "A read-only editor cannot run keyboard actions");
        check(ime.Owner is null && ime.KeyboardShows == previousShows,
            "A read-only editor clears the active hint and does not request a keyboard");
        Focus("Fluent");
        check(ime.KeyboardType == UiTextKeyboardType.Phone && ime.KeyboardShows == previousShows + 1 && ime.ShownInput == ime.Owner,
            "Fluent 2 uses the same opt-in show-on-focus behavior and native hint");
        Press(enter);
        check(Focused("Fluent") && ime.Dismissals == 3, "Fluent 2 opt-in uses the same Done action");
    }

    private static void CheckEditorInteractions(UiInputState idle, Action<bool, string> check)
    {
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        using var tree = new UiAccessibilityTree();
        context.SetAccessibilityTree(tree);
        context.SetDesign(Material3Theme.Light);
        ControlFontFixture.Configure(context);
        const string label = "Shared editor";
        const string action = "Editor action";

        foreach (var kind in new[] { "filled", "read-only outlined", "secure", "multiline", "Fluent 2" })
        {
            var source = new UiInteractionSource();
            var value = new UiState<string>("Example");
            var disabled = false;
            var visible = true;
            var clicks = 0;
            var time = 0d;
            var options = new Material3TextFieldOptions(ReducedMotion: true) { InteractionSource = source };
            var field = kind switch
            {
                "filled" => Material.TextField(label, value.Binding, options, width: 240,
                    trailingContent: Material.IconButton(action, Material3Symbol.Close, () => clicks++)),
                "read-only outlined" => Material.OutlinedTextField(label, value.Binding, options, width: 240, readOnly: true),
                "secure" => Material.OutlinedSecureTextField(label, value.Binding, options, width: 240),
                "multiline" => Material.TextField(label, value.Binding, options with { LineLimits = new(2, 2) }, width: 240),
                _ => new UiTextFieldWidget(label, value.Binding, inputOptions: new(240) { InteractionSource = source }),
            };
            using var root = Dux.Column(new UiFlexOptions(Spacing: 12), field, Material.Button("Next field", () => { }));
            var screen = new EditorInteractionScreen(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 12);
                if (!visible)
                    return;
                ui.BeginDisabled(disabled);
                try { root.Render(ui); }
                finally { ui.EndDisabled(); }
            });
            void Frame(UiInputState input, bool inactive = false, float elapsed = 1f / 60)
            {
                time += elapsed;
                context.NewFrame(new(elapsed, new(420, 250), new(1, 1)) { IsWindowInactive = inactive },
                    input with { EventTimeSeconds = time }, new(0, 0, 420, 250), UiTextSettings.Default);
                context.Render(screen);
                using var draw = context.GetDrawData();
            }
            UiAccessibilityElement Find(string name, UiAccessibilityRole role) => tree.CaptureSnapshot().Elements.First(item =>
                item.Node.Name == name && item.Node.Role == role);
            void Focus(UiAccessibilityElement node)
            {
                if (tree.RequestAction(node.Node.Id, node.RuntimeId, UiAccessibilityAction.Focus, wait: false) != UiAccessibilityResult.Success)
                    throw new InvalidOperationException("Could not request editor interaction test focus.");
                Frame(idle);
            }

            Frame(idle);
            var entry = Find(label, UiAccessibilityRole.Edit);
            var bounds = entry.Node.Bounds;
            var pointer = idle with { MousePosition = new(bounds.X + 75, bounds.Y + bounds.Height / 2) };
            Frame(pointer);
            var hover = source.Active;
            Frame(pointer with { LeftMouseDown = true, LeftMousePressed = true });
            var pressed = source.Active;
            Frame(pointer with { LeftMouseReleased = true });
            check(hover == UiInteraction.Hover && pressed == (UiInteraction.Hover | UiInteraction.Press | UiInteraction.Focus)
                && source.Active == (UiInteraction.Hover | UiInteraction.Focus),
                $"The {kind} editor publishes hover, press, release and focus ({hover}/{pressed}/{source.Active})");

            Focus(Find("Next field", UiAccessibilityRole.Button));
            var touch = pointer with { IsTouchContact = true };
            Frame(touch with { LeftMouseDown = true, LeftMousePressed = true });
            var touched = source.Active;
            Frame(touch with { LeftMouseReleased = true });
            var expectedTouch = kind == "Fluent 2" ? UiInteraction.Press | UiInteraction.Focus : UiInteraction.Press;
            check(touched == expectedTouch && source.Active == UiInteraction.Focus,
                $"A touch publishes the {kind} editor's press and focus without hover ({touched}/{source.Active})");
            Frame(idle, elapsed: .35f);
            var secondTouch = touch with { MousePosition = new(bounds.X + 145, touch.MousePosition.Y) };
            Frame(secondTouch with { LeftMouseDown = true, LeftMousePressed = true });
            var retap = source.Active;
            Frame(secondTouch with { LeftMouseReleased = true });
            check(retap == (UiInteraction.Press | UiInteraction.Focus) && source.Active == UiInteraction.Focus,
                $"A second touch retains the {kind} editor's existing focus ({retap}/{source.Active})");

            if (kind == "filled")
            {
                var button = Find(action, UiAccessibilityRole.Button).Node.Bounds;
                var icon = idle with { MousePosition = new(button.X + button.Width / 2, button.Y + button.Height / 2) };
                Frame(icon with { LeftMouseDown = true, LeftMousePressed = true });
                var iconPress = source.Active;
                Frame(icon with { LeftMouseReleased = true });
                check(clicks == 1 && (iconPress & UiInteraction.Press) == 0,
                    "An owned icon action keeps its press separate from the editor");
            }

            Focus(Find(label, UiAccessibilityRole.Edit));
            Frame(pointer, inactive: true);
            check(source.Active == UiInteraction.None, $"Deactivating the host clears the {kind} editor interactions");
            Focus(Find(label, UiAccessibilityRole.Edit));
            disabled = true;
            Frame(pointer);
            check(source.Active == UiInteraction.None, $"Disabling the {kind} editor clears its interactions");
            disabled = false;
            Frame(idle);
            Focus(Find(label, UiAccessibilityRole.Edit));
            using (source.Begin(UiInteraction.Focus))
            {
                visible = false;
                Frame(idle);
                check(source.Active == UiInteraction.Focus, $"Removing the {kind} editor preserves an external focus contribution");
            }
            check(source.Active == UiInteraction.None, $"The removed {kind} editor has no lingering focus contribution");

            if (field is UiTextFieldWidget fluent)
            {
                visible = true;
                Frame(idle);
                Focus(Find(label, UiAccessibilityRole.Edit));
                var replacement = new UiInteractionSource();
                fluent.InputOptions = fluent.InputOptions with { InteractionSource = replacement };
                Frame(idle);
                check(source.Active == UiInteraction.None && replacement.Active == UiInteraction.Focus,
                    "Replacing Fluent 2's source transfers its focused editor contribution");
                root.Dispose();
                check(replacement.Active == UiInteraction.None, "Disposing Fluent 2 clears the replacement source");
            }
        }
    }

    private static void CheckFocusPreview(PresentationReuseTests.Fixture fixture, UiAccessibilityTree tree,
        UiInputState idle, Action<bool, string> check)
    {
        const string label = "Input focus preview";
        var source = new UiInteractionSource();
        var state = new UiState<string>("Preview");
        var rest = new UiColor(107, 175, 105);
        var focus = new UiColor(56, 102, 183);
        var options = new Material3TextFieldOptions(ReducedMotion: true,
            Colors: new(Focused: new(Container: focus), Unfocused: new(Container: rest))) { InteractionSource = source };
        using var field = Material.TextField(label, state.Binding, options, width: 240);
        byte[] Render()
        {
            using var data = fixture.Build(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 12);
                field.Render(ui);
            }, idle);
            return fixture.Render(data);
        }
        UiAccessibilityNode Entry() => tree.CaptureSnapshot().Elements.Single(item =>
            item.Node.Name == label && item.Node.Role == UiAccessibilityRole.Edit).Node;
        var initial = Render();
        var node = Entry();
        var x = (int)node.Bounds.X + 160;
        var y = (int)node.Bounds.Y + 20;
        using (source.Begin(UiInteraction.Focus))
            check(Pixel(Render(), x, y) == Rgb(focus) && !Entry().Focused && state.Value == "Preview",
                "External focus previews the Material appearance without taking editor focus or changing its value");
        check(Pixel(initial, x, y) == Rgb(rest) && Pixel(Render(), x, y) == Rgb(rest) && source.Active == UiInteraction.None,
            "Ending a focus preview restores the resting appearance");
    }

    private sealed class EditorInteractionScreen(Action<UiImmediateContext> draw) : UiScreen
    {
        public override void Render(UiImmediateContext ui) => draw(ui);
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

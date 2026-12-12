using Duxel.Core;
using Duxel.Material3;

internal static class Material3SelectionRenderingTests
{
    internal static void RunMenu(string output, Action<bool, string> check)
    {
        Material3MenuGroupRenderingTests.Run(output, check);
        Material3MenuPlacementTests.Run(check);
        Material3MenuItemRenderingTests.Run(output, check);
    }

    internal static void RunTooltips(Action<bool, string> check)
    {
        Material3RichTooltipTests.Run(check);
        Material3PlainTooltipTests.Run(check);
        Material3TooltipPriorityTests.Run(check);
        Material3TooltipMotionTests.Run(check);
        Material3TooltipShapeTests.Run(check);
        Material3TooltipPathTests.Run(check);
        Material3TooltipPlacementTests.Run(check);
    }

    internal static void Run(string output, Action<bool, string> check)
    {
        Material3ScaffoldTests.Run(check);
        Material3SheetSurfaceRenderingTests.Run(output, check);
        Material3SnackbarRenderingTests.Run(check);
        Material3SnackbarHostTests.Run(check);
        RunTooltips(check);
        Material3RippleRenderingTests.Run(output, check);
        Material3StandaloneSelectionTests.Run(check);
        Material3ChipRenderingTests.Run(check);
        Material3ButtonSizesTests.Run(output, check);
        Material3ToggleButtonSizesTests.Run(check);
        Material3IconButtonVariantsTests.Run(output, check);
        Material3ButtonOutlineTests.Run(output, check);
        Material3SplitFabFeedbackTests.Run(output, check);
        Material3FabMenuTests.Run(check);
        Material3SplitFabFeedbackTests.CheckSplitShadowsAndPadding(output, check);
        Material3ButtonGroupTests.Run(output, check);
        Material3ButtonGroupOverflowTests.Run(output, check);
        Material3FloatingToolbarTests.Run(output, check);
        Material3FloatingToolbarScrollTests.Run(check);
        Material3NavigationRippleRenderingTests.Run(output, check);
        Material3NavigationDestinationTests.Run(output, check);
        Material3AppBarRenderingTests.Run(output, check);
        Material3DismissibleDrawerGestureTests.Run(check);
        Material3ModalDrawerGestureTests.Run(check);
        Material3GroupedRippleRenderingTests.Run(output, check);
        Material3SegmentIconTests.Run(output, check);
        Material3SegmentPolygonTests.Run(output, check);
        Material3SegmentContentTests.Run(output, check);
        Material3ListItemTests.Run(output, check);
        Material3SearchBarTests.Run(output, check);
        Material3CardRenderingTests.Run(output, check);
        Material3ProgressTests.Run(output, check);
        Material3WavyProgressTests.Run(output, check);
        Material3DividerRenderingTests.Run(check);
        Material3BadgeRenderingTests.Run(output, check);
        Material3ScrimRenderingTests.Run(check);
        Material3IconRenderingTests.Run(output, check);
        Material3DragHandleTests.Run(output, check);
        RunMenu(output, check);
        Material3TextFieldRenderingTests.Run(check);
        Material3AutofillRenderingTests.Run(check);
        Material3AutofillSaveTests.Run(check);
        Material3AutofillSuggestionTests.Run(check);
        Material3SwipeRenderingTests.Run(output, check);
        Material3ElevationShadowTests.Run(output, check);
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(660, 220));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        var selected = new UiState<int>(0);
        using var segments = Material.SingleChoiceSegmentedButtonRow("시 / 분", selected.Binding, ["시", "분"], width: 256);
        UiWidget active = segments;
        var rtl = false;
        UiRasterTextureStatistics shadowStats = default;
        const int padding = 12;
        void Draw(UiImmediateContext ui)
        {
            ui.EnableRootViewportContentLayout(contentPadding: padding);
            var size = fixture.FrameInfo.DisplaySize;
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, size.X, size.Y), ui.GetStyle().WindowBg, ui.WhiteTextureId);
            using var direction = ui.BeginFluentProvider(null,
                direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.Inherit);
            active.Render(ui);
            shadowStats = ui.ShadowTextureStatistics;
        }
        UiAccessibilityElement Find(string name, UiAccessibilityRole role)
        {
            UiAccessibilityElement? Visit(string? id)
            {
                while (id is not null && tree.TryGet(id, out var element))
                {
                    if (element.Node.Name == name && element.Node.Role == role)
                        return element;
                    if (Visit(element.FirstChild) is { } child)
                        return child;
                    id = element.Next;
                }
                return null;
            }
            return Visit(tree.Root.First) ?? throw new InvalidOperationException($"Missing {role} named {name}.");
        }
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        foreach (var dark in new[] { false, true })
        {
            fixture.Context.SetDesign(dark ? Material3Theme.Dark : Material3Theme.Light);
            active = segments;
            selected.Value = 0;
            fixture.Context.State.AdvanceTime(.5f);
            var first = fixture.Capture(Draw, idle);
            fixture.Context.State.AdvanceTime(.5f);
            first = fixture.Capture(Draw, idle);
            var right = Find("분", UiAccessibilityRole.RadioButton).Node.Bounds;
            var hover = idle with { MousePosition = new(right.X + right.Width - 3, right.Y + 6) };
            var hovered = fixture.Capture(Draw, hover);
            selected.Value = 1;
            fixture.Capture(Draw, hover);
            fixture.Context.State.AdvanceTime(.07f);
            var transition = fixture.Capture(Draw, hover);
            fixture.Context.State.AdvanceTime(.4f);
            var settled = fixture.Capture(Draw, hover);
            var focused = fixture.Capture(Draw, idle with { KeyEvents = [new(UiKey.Tab, true, KeyModifiers.None)] });
            var totalWidth = right.X + right.Width - padding;
            var shape = new UiRect(padding, right.Y + 4, totalWidth, right.Height - 8);
            var radius = shape.Height / 2;
            var spill = 0;
            for (var y = (int)shape.Y; y < shape.Y + shape.Height; y++)
                for (var x = (int)shape.X; x < shape.X + shape.Width; x++)
                {
                    var dx = x + .5f - Math.Clamp(x + .5f, shape.X + radius, shape.X + shape.Width - radius);
                    var dy = y + .5f - shape.Y - radius;
                    if (dx * dx + dy * dy <= (radius + 1) * (radius + 1))
                        continue;
                    if (Pixel(first, x, y) != Pixel(hovered, x, y) || Pixel(first, x, y) != Pixel(transition, x, y) ||
                        Pixel(first, x, y) != Pixel(settled, x, y) || Pixel(first, x, y) != Pixel(focused, x, y))
                        spill++;
                }
            fixture.WriteCapturePng(Path.Combine(output, dark ? "segments-dark.png" : "segments-light.png"), settled);
            check(spill == 0, $"Segment hover, selected fill, and motion stay inside the same capsule (dark={dark}, outside pixels={spill})");

            const string longLabel = "다운로드한 항목만";
            var downloads = new UiState<bool>(false);
            var history = new UiState<bool>(false);
            using var choices = Material.MultiChoiceSegmentedButtonRow(
                [Material.MultiChoiceSegmentedButton(longLabel, downloads.Binding),
                 Material.MultiChoiceSegmentedButton("알림", new UiState<bool>(false).Binding),
                 Material.MultiChoiceSegmentedButton("최근에 수정한 파일", history.Binding)], width: 414);
            active = choices;
            var uncheckedCapture = fixture.Capture(Draw, idle);
            var leading = Find(longLabel, UiAccessibilityRole.Checkbox).Node.Bounds;
            var trailing = Find("최근에 수정한 파일", UiAccessibilityRole.Checkbox).Node.Bounds;
            downloads.Value = history.Value = true;
            fixture.Capture(Draw, idle);
            fixture.Context.State.AdvanceTime(.08f);
            var multiTransition = fixture.Capture(Draw, idle);
            fixture.Context.State.AdvanceTime(.4f);
            var multiSettled = fixture.Capture(Draw, idle);
            var leftX = (int)leading.X;
            var rightX = (int)(trailing.X + trailing.Width - 1);
            var top = (int)leading.Y + 4;
            var interior = top + (int)leading.Height / 2 - 4;
            fixture.WriteCapturePng(Path.Combine(output, dark ? "multi-choice-dark.png" : "multi-choice-light.png"), multiSettled);
            check(Pixel(uncheckedCapture, leftX + 2, top + 1) == Pixel(multiTransition, leftX + 2, top + 1) &&
                Pixel(uncheckedCapture, rightX - 2, top + 1) == Pixel(multiTransition, rightX - 2, top + 1) &&
                Pixel(multiSettled, leftX + 7, interior) != Pixel(uncheckedCapture, leftX + 7, interior) &&
                Pixel(multiSettled, rightX - 7, interior) != Pixel(uncheckedCapture, rightX - 7, interior),
                $"Both selected Korean segments keep their animated backgrounds inside the outer rounded corners (dark={dark})");

            var styledValue = new UiState<bool>(false);
            var disabledValue = new UiState<bool>(true);
            var styledOptions = new Material3SegmentedButtonOptions(
                Colors: new(Active: new(Container: new UiColor(25, 104, 93), Content: new(255, 255, 255), Border: new(247, 199, 89)),
                    Inactive: new(Container: new UiColor(43, 68, 105), Border: new(127, 180, 235)),
                    DisabledActive: new(Container: new UiColor(113, 73, 125)), DisabledInactive: new(Container: new UiColor(61, 66, 79))),
                Border: new(2), Corners: new(TopStart: new(Radius: 29), BottomStart: new(Radius: 4)),
                ContentPadding: new(16, 8));
            using var styled = Material.MultiChoiceSegmentedButtonRow(
                [Material.MultiChoiceSegmentedButton(longLabel, styledValue.Binding, styledOptions),
                 Material.MultiChoiceSegmentedButton("최근에 수정한 파일", disabledValue.Binding,
                    styledOptions with { Corners = null, CornerRadius = 8 }, enabled: false)], width: 460);
            active = styled;
            var styledOff = fixture.Capture(Draw, idle);
            var custom = Find(longLabel, UiAccessibilityRole.Checkbox).Node.Bounds;
            var disabled = Find("최근에 수정한 파일", UiAccessibilityRole.Checkbox).Node;
            var customX = (int)custom.X;
            var customTop = (int)custom.Y + 4;
            var customRight = (int)(custom.X + custom.Width) - 1;
            var backdropAtCorner = Pixel(styledOff, customX + 2, customTop + 1);
            var swatch = customX + 36;
            var disabledSwatch = (int)disabled.Bounds.X + 32;
            check(Pixel(styledOff, swatch, customTop + 4) == 0x2B4469 &&
                Pixel(styledOff, swatch, customTop + 1) == 0x7FB4EB && !disabled.Enabled &&
                Pixel(styledOff, disabledSwatch, customTop + 4) == 0x71497D,
                $"Styled segments resolve inactive and disabled-active container and border colors (dark={dark})");
            styledValue.Value = true;
            disabledValue.Value = false;
            var cornerHover = idle with { MousePosition = new(customX + 2, customTop + 1) };
            fixture.Capture(Draw, cornerHover);
            fixture.Context.State.AdvanceTime(.08f);
            var customMoving = fixture.Capture(Draw, cornerHover);
            fixture.Context.State.AdvanceTime(.4f);
            fixture.Capture(Draw, idle);
            fixture.Context.State.AdvanceTime(.4f);
            var customOn = fixture.Capture(Draw, idle);
            fixture.WriteCapturePng(Path.Combine(output, dark ? "styled-multi-choice-dark.png" : "styled-multi-choice-light.png"), customOn);
            check(Pixel(customMoving, customX + 2, customTop + 1) == backdropAtCorner &&
                Pixel(customOn, customX + 2, customTop + 1) == backdropAtCorner &&
                Pixel(customOn, swatch, customTop + 4) == 0x19685D &&
                Pixel(customOn, swatch, customTop + 1) == 0xF7C759 &&
                Pixel(customOn, disabledSwatch, customTop + 4) == 0x3D424F,
                $"Customized corners clip hover and animated selection while active and disabled-inactive colors change (dark={dark})");
            var labelCenter = (int)(custom.X + custom.Width / 2);
            var whiteLeft = 0;
            var whiteRight = 0;
            for (var y = customTop + 10; y < customTop + 31; y++)
                for (var x = labelCenter - 34; x <= labelCenter + 59; x++)
                    if (Pixel(customOn, x, y) == 0xFFFFFF)
                    {
                        if (x < labelCenter) whiteLeft++;
                        else whiteRight++;
                    }
            check(whiteLeft > 0 && whiteRight > 0,
                $"The long Korean label paints both sides of its center with the custom selected content color (dark={dark})");
            rtl = true;
            var mirroredSegment = fixture.Capture(Draw, idle);
            var rtlCustom = Find(longLabel, UiAccessibilityRole.Checkbox).Node.Bounds;
            var rtlLeft = (int)rtlCustom.X;
            var rtlRight = (int)(rtlCustom.X + rtlCustom.Width) - 1;
            check(Pixel(customOn, customRight - 3, customTop + 4) == 0x19685D &&
                Pixel(mirroredSegment, rtlLeft + 3, customTop + 4) == 0x19685D &&
                Pixel(mirroredSegment, rtlRight - 2, customTop + 1) == backdropAtCorner,
                $"Explicit logical corners mirror with segment placement in right-to-left layout (dark={dark})");
            rtl = false;

            // The two outlines share one strip. Paint order can change without moving either hit target.
            var seamSelection = new UiState<bool>(false);
            var peerSelection = new UiState<bool>(false);
            var seamInteraction = new UiInteractionSource();
            var seamOptions = new Material3SegmentedButtonOptions(Colors: new(
                Inactive: new(Border: new(198, 72, 56)), Active: new(Border: new(65, 211, 134))), Border: new(4));
            var peerOptions = new Material3SegmentedButtonOptions(Colors: new(Inactive: new(Border: new(68, 112, 222))), Border: new(4));
            using var seam = Material.MultiChoiceSegmentedButtonRow(
                [Material.MultiChoiceSegmentedButton("왼쪽 필터", seamSelection.Binding, seamOptions, reducedMotion: true, interactionSource: seamInteraction),
                 Material.MultiChoiceSegmentedButton("오른쪽 필터", peerSelection.Binding, peerOptions, reducedMotion: true)], width: 256, space: 4);
            active = seam;
            foreach (var mirror in new[] { false, true })
            {
                rtl = mirror;
                seamSelection.Value = false;
                peerSelection.Value = false;
                fixture.Context.State.FocusedId = null;
                var baseline = fixture.Capture(Draw, idle);
                var primarySegment = Find("왼쪽 필터", UiAccessibilityRole.Checkbox).Node.Bounds;
                var peer = Find("오른쪽 필터", UiAccessibilityRole.Checkbox).Node.Bounds;
                var join = (int)(mirror ? primarySegment.X : peer.X);
                var joinY = (int)(primarySegment.Y + 11);
                int AcrossSeam(byte[] frame, uint expected)
                {
                    var matching = 0;
                    for (var x = join - 2; x < join + 2; x++)
                        if (Pixel(frame, x, joinY) == expected)
                            matching++;
                    return matching;
                }
                seamSelection.Value = true;
                var selectedSeam = fixture.Capture(Draw, idle);
                check(AcrossSeam(baseline, 0x4470DE) == 4 && AcrossSeam(selectedSeam, 0x41D386) == 4,
                    $"A 4 px outline overlaps once and selected takes depth in the shared strip (dark={dark}, rtl={rtl})");
                seamSelection.Value = false;
                using (seamInteraction.Begin(UiInteraction.Focus))
                {
                    var focusedSeam = fixture.Capture(Draw, idle);
                    check(AcrossSeam(focusedSeam, 0xC64838) == 4,
                        $"An explicit interaction source changes the outline order without changing selection (dark={dark}, rtl={rtl})");
                }
                var pointer = new UiVector2(mirror ? join + 1 : join - 1, primarySegment.Y + primarySegment.Height / 2);
                var heldSeam = fixture.Capture(Draw, idle with { MousePosition = pointer, LeftMouseDown = true, LeftMousePressed = true });
                check(AcrossSeam(heldSeam, 0xC64838) == 4 && !seamSelection.Value &&
                    Find("왼쪽 필터", UiAccessibilityRole.Checkbox).Node.Bounds == primarySegment &&
                    Find("오른쪽 필터", UiAccessibilityRole.Checkbox).Node.Bounds == peer,
                    $"Press raises the pressed face while preserving independent hit targets (dark={dark}, rtl={rtl})");
                var releasedSeam = fixture.Capture(Draw, idle with { MousePosition = pointer, LeftMouseReleased = true });
                check(seamSelection.Value && !peerSelection.Value && AcrossSeam(releasedSeam, 0x41D386) == 4,
                    $"Releasing inside the shared strip toggles just the segment owning that half (dark={dark}, rtl={rtl})");
                fixture.WriteCapturePng(Path.Combine(output, $"segment-seam-{dark}-{rtl}.png"), releasedSeam);
            }
            rtl = false;

            const string radioLeft = "다운로드한 파일만 표시";
            const string radioRight = "최근에 열어 본 파일";
            var radioSelection = new UiState<string?>("left");
            var radioOptions = new Material3SegmentedButtonOptions(Colors: new(
                Active: new(Container: new(25, 104, 93), Border: new(65, 211, 134), Content: new(255, 255, 255)),
                Inactive: new(Border: new(198, 72, 56)),
                DisabledActive: new(Container: new(113, 73, 125))), Border: new(4), ContentPadding: new(16, 8));
            using var styledRadio = Material.SingleChoiceSegmentedButtonRow("파일 범위", radioSelection.Binding,
                [Material.SegmentedButton("left", radioLeft, radioOptions with { Icon = Material3Symbol.More }),
                 Material.SegmentedButton("right", radioRight, radioOptions with
                 {
                     Colors = radioOptions.Colors! with { Active = new(Container: new(43, 68, 105), Border: new(68, 112, 222)) }
                 }),
                 Material.SegmentedButton("disabled", "아직 사용할 수 없음", radioOptions with { CornerRadius = 12 }, enabled: false)],
                width: 570, space: 4, reducedMotion: true);
            active = styledRadio;
            foreach (var mirror in new[] { false, true })
            {
                rtl = mirror;
                radioSelection.Value = "left";
                fixture.Context.State.FocusedId = null;
                var atLeft = fixture.Capture(Draw, idle);
                var leftRadio = Find(radioLeft, UiAccessibilityRole.RadioButton);
                var rightRadio = Find(radioRight, UiAccessibilityRole.RadioButton);
                var join = (int)(mirror ? leftRadio.Node.Bounds.X : rightRadio.Node.Bounds.X);
                var radioTop = (int)(leftRadio.Node.Bounds.Y + 4);
                var inkStart = (int)leftRadio.Node.Bounds.X + 60;
                var inkCount = 0;
                for (var y = radioTop + 10; y < radioTop + 31; y++)
                    for (var x = inkStart; x < inkStart + 74; x++)
                        if (Pixel(atLeft, x, y) == 0xFFFFFF)
                            inkCount++;
                check(Pixel(atLeft, join - 1, radioTop + 9) == 0x41D386 && inkCount > 10 &&
                    leftRadio.Node.Selected == true && rightRadio.Node.Selected == false,
                    $"The selected radio brings its outline forward and shows Korean label ink beside its icon (dark={dark}, rtl={rtl})");
                var focus = tree.RequestAction(leftRadio.Node.Id, leftRadio.RuntimeId, UiAccessibilityAction.Focus, wait: false);
                fixture.Capture(Draw, idle);
                var atRight = fixture.Capture(Draw, idle with
                {
                    KeyEvents = [new(mirror ? UiKey.LeftArrow : UiKey.RightArrow, true, KeyModifiers.None)]
                });
                var rightSelected = Find(radioRight, UiAccessibilityRole.RadioButton).Node;
                check(focus == UiAccessibilityResult.Success && radioSelection.Value == "right" && rightSelected.Selected == true &&
                    rightSelected.Focused && Find(radioLeft, UiAccessibilityRole.RadioButton).Node.Selected == false &&
                    Pixel(atRight, join - 1, radioTop + 9) == 0x4470DE,
                    $"The reading-direction arrow moves both keyboard focus and the shared outline to the next radio (dark={dark}, rtl={rtl})");
                var disabledRadio = Find("아직 사용할 수 없음", UiAccessibilityRole.RadioButton).Node;
                var disabledPointer = new UiVector2(disabledRadio.Bounds.X + disabledRadio.Bounds.Width / 2,
                    disabledRadio.Bounds.Y + disabledRadio.Bounds.Height / 2);
                fixture.Capture(Draw, idle with { MousePosition = disabledPointer, LeftMousePressed = true, LeftMouseDown = true });
                fixture.Capture(Draw, idle with { MousePosition = disabledPointer, LeftMouseReleased = true });
                check(!disabledRadio.Enabled && radioSelection.Value == "right",
                    $"The styled disabled radio retains its disabled semantics and does not replace the selection (dark={dark}, rtl={rtl})");
                radioSelection.Value = "disabled";
                var atDisabled = fixture.Capture(Draw, idle);
                check(Find("아직 사용할 수 없음", UiAccessibilityRole.RadioButton).Node.Selected == true &&
                    Pixel(atDisabled, (int)disabledRadio.Bounds.X + 32, radioTop + 7) == 0x71497D,
                    $"An externally selected disabled radio uses its disabled-active color (dark={dark}, rtl={rtl})");
                fixture.WriteCapturePng(Path.Combine(output, $"styled-radio-{dark}-{rtl}.png"), atRight);
            }
            rtl = false;

            var fabState = new UiState<bool>(false);
            using var fab = Material.ToggleFloatingActionButton("빠른 작업", fabState.Binding, Material3FloatingActionButtonSize.Medium);
            active = fab;
            var fabClosed = fixture.Capture(Draw, idle);
            var fabBounds = Find("빠른 작업", UiAccessibilityRole.Button).Node.Bounds;
            fabState.Value = true;
            fixture.Capture(Draw, idle);
            fixture.Context.State.AdvanceTime(.08f);
            var fabTransition = fixture.Capture(Draw, idle);
            fixture.Context.State.AdvanceTime(.4f);
            var fabOpened = fixture.Capture(Draw, idle);
            var sampleX = (int)fabBounds.X + 8;
            var sampleY = (int)fabBounds.Y + 35;
            var rightSampleX = (int)(fabBounds.X + fabBounds.Width - 10);
            var blank = Pixel(fabOpened, sampleX, (int)(fabBounds.Y + fabBounds.Height + 32));
            fixture.WriteCapturePng(Path.Combine(output, dark ? "toggle-fab-dark.png" : "toggle-fab-light.png"), fabOpened);
            check(Find("빠른 작업", UiAccessibilityRole.Button).Node.Bounds == fabBounds &&
                Pixel(fabClosed, sampleX, sampleY) != blank && Pixel(fabOpened, sampleX, sampleY) == blank &&
                Pixel(fabClosed, rightSampleX, sampleY) != Pixel(fabTransition, rightSampleX, sampleY) &&
                Pixel(fabOpened, rightSampleX, sampleY) != Pixel(fabClosed, rightSampleX, sampleY),
                $"The expressive FAB shrinks and changes color inside its stable hit target (dark={dark})");

            using var navigation = Material.NavigationBar("대상", new UiState<int>(1).Binding, ["모든 파일", longLabel, "최근 활동"]);
            active = navigation;
            var painted = fixture.Capture(Draw, idle);
            var destination = Find(longLabel, UiAccessibilityRole.Tab).Node.Bounds;
            // Sample below the glyphs at both ends of the label's 12 px inset.
            var yAtFill = (int)(destination.Y + destination.Height / 2 + 14);
            var leftAtLabel = (int)(destination.X + 12);
            var rightAtLabel = (int)(destination.X + destination.Width - 13);
            var centerAtLabel = (int)(destination.X + destination.Width / 2);
            fixture.WriteCapturePng(Path.Combine(output, dark ? "navigation-text-dark.png" : "navigation-text-light.png"), painted);
            var middle = Pixel(painted, centerAtLabel, yAtFill);
            check(middle == Pixel(painted, leftAtLabel, yAtFill) && middle == Pixel(painted, rightAtLabel, yAtFill) &&
                middle != Pixel(painted, centerAtLabel, (int)(destination.Y + 2)),
                $"The selected background includes both ends of the Korean navigation label (dark={dark})");

            using var iconNavigation = Material.NavigationBar("대상", new UiState<string?>("downloaded").Binding,
                [Material.NavigationBarItem("all", "모든 파일", Material3Symbol.Menu),
                 Material.NavigationBarItem("downloaded", longLabel, Material3Symbol.Check),
                 Material.NavigationBarItem("recent", "최근 활동", Material3Symbol.More)]);
            active = iconNavigation;
            var icons = fixture.Capture(Draw, idle);
            var selectedTab = Find(longLabel, UiAccessibilityRole.Tab).Node.Bounds;
            var iconSide = (int)(selectedTab.X + selectedTab.Width / 2 + 24);
            var iconColor = Pixel(icons, iconSide, (int)(selectedTab.Y + 20));
            var labelColor = Pixel(icons, iconSide, (int)(selectedTab.Y + selectedTab.Height - 10));
            var stripColor = Pixel(icons, iconSide, (int)(selectedTab.Y + 2));
            fixture.WriteCapturePng(Path.Combine(output, dark ? "navigation-icons-dark.png" : "navigation-icons-light.png"), icons);
            check(iconColor != stripColor && labelColor != iconColor,
                $"The Material navigation indicator sits behind the icon and leaves the Korean label below it (dark={dark})");

            var page = new UiState<int>(1);
            using var carousel = Material.HorizontalCenteredHeroCarousel("사진 모음", page.Binding,
                [new CarouselPaint(new(200, 40, 20)), new CarouselPaint(new(30, 150, 220)),
                 new CarouselPaint(new(30, 130, 55)), new CarouselPaint(new(190, 120, 40))],
                width: 472, height: 124, itemSpacing: 8, contentPadding: 6);
            active = carousel;
            var carouselStill = fixture.Capture(Draw, idle);
            var clipBackground = Pixel(carouselStill, 11, 74);
            // An interior stop uses the whole 472 px width, with 40 px previews and 8 px gaps.
            check(Pixel(carouselStill, 67, 19) == clipBackground && Pixel(carouselStill, 19, 19) == clipBackground &&
                Pixel(carouselStill, 55, 74) == clipBackground && Pixel(carouselStill, 440, 74) == clipBackground &&
                Pixel(carouselStill, 100, 42) == 0x1E96DC && Pixel(carouselStill, 38, 74) == 0xC82814,
                $"Both the focal item and the narrow preview have rounded masks with transparent gaps (dark={dark})");
            page.Value = 2;
            fixture.Capture(Draw, idle);
            fixture.Context.State.AdvanceTime(.08f);
            var movingCarousel = fixture.Capture(Draw, idle);
            fixture.WriteCapturePng(Path.Combine(output, dark ? "carousel-dark.png" : "carousel-light.png"), movingCarousel);
            check(Pixel(movingCarousel, 11, 74) == clipBackground && Pixel(movingCarousel, 484, 74) == clipBackground &&
                Pixel(movingCarousel, 250, 17) == clipBackground && Pixel(movingCarousel, 250, 130) == clipBackground &&
                Pixel(movingCarousel, 12, 74) == 0xC82814 && Pixel(movingCarousel, 483, 74) == 0xBE7828 &&
                Pixel(carouselStill, 250, 74) == 0x1E96DC && Pixel(movingCarousel, 250, 74) == 0x1E8237,
                $"Animated carousel items fill the viewport sides and keep the cross-axis padding (dark={dark})");

            var swipeValue = new UiState<Material3SwipeToDismissValue>(Material3SwipeToDismissValue.Settled);
            using var swipe = Dux.SizedBox(Material.SwipeToDismissBox(new CarouselPaint(new(30, 90, 220)),
                new CarouselPaint(new(180, 55, 40)), swipeValue.Binding, "카드 닫기"), width: 304, height: 80);
            active = swipe;
            var swipeRest = fixture.Capture(Draw, idle);
            swipeValue.Value = Material3SwipeToDismissValue.StartToEnd;
            fixture.Capture(Draw, idle);
            fixture.Context.State.AdvanceTime(.08f);
            var swipeMoving = fixture.Capture(Draw, idle);
            fixture.WriteCapturePng(Path.Combine(output, dark ? "swipe-dark.png" : "swipe-light.png"), swipeMoving);
            check(Pixel(swipeMoving, 20, 40) != Pixel(swipeRest, 20, 40) && Pixel(swipeMoving, 285, 40) == Pixel(swipeRest, 285, 40) &&
                Pixel(swipeMoving, 8, 40) == Pixel(swipeRest, 8, 40) && Pixel(swipeMoving, 319, 40) == Pixel(swipeRest, 319, 40) &&
                Pixel(swipeMoving, 290, 96) == Pixel(swipeRest, 8, 40),
                $"Swipe motion reveals the background without spilling past the viewport (dark={dark})");

            var refreshing = new UiState<bool>(false);
            using var circularRefresh = Material.PullToRefreshBox(new CarouselPaint(new(70, 105, 130)), refreshing.Binding,
                () => { }, "새로고침", new Material3RefreshIndicatorOptions(MaxDistance: 18),
                height: 142, width: 240, reducedMotion: true, threshold: 18);
            active = circularRefresh;
            var refreshRest = fixture.Capture(Draw, idle);
            refreshing.Value = true;
            var circular = fixture.Capture(Draw, idle);
            fixture.WriteCapturePng(Path.Combine(output, dark ? "refresh-circular-dark.png" : "refresh-circular-light.png"), circular);
            check(Pixel(circular, 132, 8) == Pixel(refreshRest, 132, 8) && Pixel(circular, 132, 16) != Pixel(refreshRest, 132, 16) &&
                Pixel(circular, 96, 16) == Pixel(refreshRest, 96, 16),
                $"Circular refresh stays clipped at the top with a local shadow (dark={dark})");
            using var flatRefresh = Material.PullToRefreshBox(new CarouselPaint(new(70, 105, 130)), refreshing.Binding,
                () => { }, "낮은 새로고침", new Material3RefreshIndicatorOptions(Elevation: 0, MaxDistance: 18),
                height: 142, width: 240, reducedMotion: true, threshold: 18);
            active = flatRefresh;
            var flat = fixture.Capture(Draw, idle);
            check(Pixel(circular, 132, 32) != Pixel(flat, 132, 32) &&
                Pixel(circular, 153, 17) != Pixel(flat, 153, 17) &&
                Pixel(circular, 132, 16) == Pixel(flat, 132, 16),
                $"The default circular shadow softens both the side and the lower edge without changing the face (dark={dark})");

            var beforeExpressive = shadowStats.Uploads;
            using var expressiveRefresh = Material.PullToRefreshBox(new CarouselPaint(new(70, 105, 130)), refreshing.Binding,
                () => { }, "강조형 새로고침", new Material3RefreshIndicatorOptions(MaxDistance: 18),
                height: 142, width: 240, reducedMotion: true, threshold: 18,
                indicatorStyle: Material3RefreshIndicatorStyle.Expressive);
            active = expressiveRefresh;
            var expressive = fixture.Capture(Draw, idle);
            fixture.WriteCapturePng(Path.Combine(output, dark ? "refresh-expressive-dark.png" : "refresh-expressive-light.png"), expressive);
            check(Pixel(expressive, 132, 8) == Pixel(refreshRest, 132, 8) && Pixel(expressive, 132, 16) != Pixel(circular, 132, 16),
                $"The expressive refresh face uses different paint and respects the same viewport clip (dark={dark})");
            check(shadowStats.Uploads == beforeExpressive && Pixel(expressive, 132, 32) == Pixel(flat, 132, 32),
                $"The expressive indicator uses zero default elevation (dark={dark})");

            var appearance = new Material3RefreshIndicatorOptions(Elevation: 6, MaxDistance: 66, Shape: new(sides: 4),
                ContainerColor: new(37, 96, 88), IndicatorColor: new(251, 227, 154));
            using var raisedShape = Material.PullToRefreshBox(new CarouselPaint(new(70, 105, 130)), refreshing.Binding,
                () => { }, "사용자 지정 새로고침", appearance, height: 142, width: 240, reducedMotion: true,
                threshold: 18, indicatorStyle: Material3RefreshIndicatorStyle.Expressive);
            active = raisedShape;
            var raised = fixture.Capture(Draw, idle);
            var shapeBounds = Find("사용자 지정 새로고침", UiAccessibilityRole.ProgressBar).Node.Bounds;
            check(shapeBounds.Y == padding + 66 - 48 && Pixel(raised, 132, 33) == 0x256058 &&
                Pixel(raised, 112, 33) != 0x256058 && Pixel(raised, 132, 54) == 0xFBE39A &&
                Pixel(raised, 132, 80) != Pixel(raised, 175, 80),
                $"Elevation, movement distance, shape, and both custom colors reach the rendered indicator (dark={dark})");
            fixture.WriteCapturePng(Path.Combine(output, dark ? "refresh-custom-shadow-dark.png" : "refresh-custom-shadow-light.png"), raised);
            var cachedUploads = shadowStats.Uploads;
            refreshing.Value = false;
            fixture.Capture(Draw, idle);
            fixture.Capture(Draw, idle with { MousePosition = new(130, 32), LeftMouseDown = true, LeftMousePressed = true });
            var shortPull = idle with { MousePosition = new(130, 56), LeftMouseDown = true };
            fixture.Capture(Draw, shortPull);
            fixture.Capture(Draw, shortPull);
            check(shadowStats.Uploads == cachedUploads &&
                Find("사용자 지정 새로고침", UiAccessibilityRole.ProgressBar).Node.Range?.Value is > 0 and < 1,
                $"Dragging repositions the same shadow texture without a new upload (dark={dark})");
            fixture.Capture(Draw, idle);

            refreshing.Value = true;
            using var clippedContentRefresh = Material.PullToRefreshBox(new CarouselPaint(new(70, 105, 130)), refreshing.Binding,
                () => { }, "직접 그린 새로고침", appearance, indicator: new CarouselPaint(new(228, 111, 81)),
                height: 142, width: 240, reducedMotion: true, threshold: 18);
            active = clippedContentRefresh;
            var paintedContent = fixture.Capture(Draw, idle);
            check(Pixel(paintedContent, 132, 58) == 0xE46F51 && Pixel(paintedContent, 113, 39) != 0xE46F51 &&
                Pixel(paintedContent, 154, 79) != 0xE46F51,
                $"The configured indicator outline clips caller-supplied content (dark={dark})");

            using var sizedRefresh = Material.PullToRefreshBox(new CarouselPaint(new(70, 105, 130)), refreshing.Binding,
                () => { }, "넓은 새로고침", new Material3RefreshIndicatorOptions(Elevation: 0, ContainerColor: new(37, 96, 88))
                { Width = 74, Height = 24 }, indicator: new CarouselPaint(new(228, 111, 81)),
                height: 142, width: 240, threshold: 42);
            active = sizedRefresh;
            var sizedContent = fixture.Capture(Draw, idle);
            check(Pixel(sizedContent, 104, 80) == 0xE46F51 && Pixel(sizedContent, 160, 80) == 0xE46F51 &&
                Pixel(sizedContent, 132, 70) == 0xE46F51 && Pixel(sizedContent, 132, 93) != 0xE46F51 &&
                Pixel(sizedContent, 96, 68) != 0xE46F51 && Pixel(sizedContent, 132, 45) != 0xE46F51,
                $"A 74 by 24 custom indicator clips to its capsule and follows the independent 80-unit travel (dark={dark})");

            using var shortRefresh = Material.PullToRefreshBox(new CarouselPaint(new(70, 105, 130)), refreshing.Binding,
                () => { }, "낮은 새로고침 영역", height: 50, width: 240);
            active = shortRefresh;
            fixture.Capture(Draw, idle);
            var clippedBounds = Find("낮은 새로고침 영역", UiAccessibilityRole.ProgressBar).Node.Bounds;
            check(clippedBounds.Y == padding + 40 && clippedBounds.Width == 40 && clippedBounds.Height == 10,
                $"A short viewport clips the refreshing indicator without moving its 80-unit anchor (dark={dark})");

            using var narrowRefresh = Material.PullToRefreshBox(new CarouselPaint(new(70, 105, 130)), refreshing.Binding,
                () => { }, "좁은 새로고침", height: 142, width: 6, reducedMotion: true, threshold: 18);
            active = narrowRefresh;
            fixture.Capture(Draw, idle);
            check(Find("좁은 새로고침", UiAccessibilityRole.ProgressBar).Node.Busy,
                $"A narrow refresh surface stays operational and accessible (dark={dark})");

            var fadeRefreshing = new UiState<bool>(false);
            var fadeDistance = new UiState<float>(0);
            using var fadeRefresh = Material.PullToRefreshBox(new CarouselPaint(new(70, 105, 130)),
                fadeRefreshing.Binding, () => { }, "새로고침 전환", height: 142, width: 240, distanceFraction: fadeDistance.Binding);
            active = fadeRefresh;
            fixture.Capture(Draw, idle);
            fixture.Capture(Draw, idle with { MousePosition = new(130, 32), LeftMouseDown = true, LeftMousePressed = true });
            var pulledInput = idle with { MousePosition = new(130, 192), LeftMouseDown = true };
            fixture.Capture(Draw, pulledInput);
            var arrow = fixture.Capture(Draw, pulledInput);
            var pullAtThreshold = fadeDistance.Value;
            fadeRefreshing.Value = true;
            fixture.Capture(Draw, idle);
            fixture.Context.State.AdvanceTime(.035f);
            var blend = fixture.Capture(Draw, idle);
            fixture.Context.State.AdvanceTime(.32f);
            var spinner = fixture.Capture(Draw, idle);
            int MarkChanges(byte[] first, byte[] second)
            {
                var count = 0;
                for (var y = 59; y <= 85; y++)
                    for (var x = 118; x <= 146; x++)
                        if (Pixel(first, x, y) != Pixel(second, x, y))
                            count++;
                return count;
            }
            var firstChange = MarkChanges(arrow, blend);
            var secondChange = MarkChanges(blend, spinner);
            check(pullAtThreshold == 1 && fadeDistance.Value == 1 && firstChange > 12 && secondChange > 12 &&
                Pixel(arrow, 132, 56) == Pixel(blend, 132, 56) && Pixel(blend, 132, 56) == Pixel(spinner, 132, 56),
                $"The refresh arrow crossfades to the spinner inside a stable surface (dark={dark}, pixel changes={firstChange}/{secondChange})");
            fixture.Context.State.AdvanceTime(.17f);
            var spinning = fixture.Capture(Draw, idle);
            fixture.WriteCapturePng(Path.Combine(output, dark ? "refresh-rotating-dark.png" : "refresh-rotating-light.png"), spinning);
            check(MarkChanges(spinner, spinning) > 12 && Pixel(spinner, 132, 56) == Pixel(spinning, 132, 56),
                $"Only the refresh mark rotates after the surface has settled (dark={dark})");

            foreach (var indicatorStyle in Enum.GetValues<Material3RefreshIndicatorStyle>())
            {
                var slow = CaptureRefreshMotion(indicatorStyle, 90);
                var fast = CaptureRefreshMotion(indicatorStyle, 6400);
                check(slow.Bounds == fast.Bounds && MarkChanges(slow.Blend, fast.Blend) > 12,
                    $"The {indicatorStyle} refresh crossfade follows the scoped DefaultEffects spring (dark={dark})");
                if (indicatorStyle == Material3RefreshIndicatorStyle.Circular)
                    check(MarkChanges(slow.Arrow, fast.Arrow) > 12,
                        $"The pull arrow opacity follows the scoped DefaultEffects spring at the threshold (dark={dark})");
            }

            (byte[] Arrow, byte[] Blend, UiRect Bounds) CaptureRefreshMotion(Material3RefreshIndicatorStyle indicatorStyle, double stiffness)
            {
                const string label = "Scoped refresh motion";
                var busy = new UiState<bool>(false);
                var body = Material.PullToRefreshBox(new CarouselPaint(new(70, 105, 130)), busy.Binding, () => { },
                    label, height: 142, width: 240, indicatorStyle: indicatorStyle);
                using var scopedRefresh = Material.MaterialTheme(body,
                    new() { SpringScheme = new(DefaultEffects: new(1, stiffness)) });
                active = scopedRefresh;
                fixture.Capture(Draw, idle);
                fixture.Capture(Draw, idle with { MousePosition = new(130, 32), LeftMouseDown = true, LeftMousePressed = true });
                var below = idle with { MousePosition = new(130, 176), LeftMouseDown = true };
                fixture.Capture(Draw, below);
                fixture.Capture(Draw, below);
                fixture.Context.State.AdvanceTime(.2f);
                fixture.Capture(Draw, below);
                var atThreshold = below with { MousePosition = new(130, 192) };
                fixture.Capture(Draw, atThreshold);
                fixture.Context.State.AdvanceTime(.04f);
                var arrowFrame = fixture.Capture(Draw, atThreshold);
                busy.Value = true;
                fixture.Capture(Draw, idle);
                fixture.Context.State.AdvanceTime(.06f);
                var blendFrame = fixture.Capture(Draw, idle);
                return (arrowFrame, blendFrame, Find(label, UiAccessibilityRole.ProgressBar).Node.Bounds);
            }

            var loadingProgress = 0f;
            using var shapedLoading = Material.ContainedLoadingIndicator(() => loadingProgress);
            active = shapedLoading;
            var loadingCircle = fixture.Capture(Draw, idle);
            var loadingBounds = Find("Progress", UiAccessibilityRole.ProgressBar).Node.Bounds;
            var loadingX = (int)(loadingBounds.X + loadingBounds.Width / 2);
            var loadingY = (int)(loadingBounds.Y + loadingBounds.Height / 2);
            var containerY = (int)loadingBounds.Y + 2;
            var loadingInk = Pixel(loadingCircle, loadingX, loadingY);
            int LoadingInkArea(byte[] image, uint? ink = null)
            {
                var count = 0;
                for (var y = (int)loadingBounds.Y; y < loadingBounds.Y + loadingBounds.Height; y++)
                    for (var x = (int)loadingBounds.X; x < loadingBounds.X + loadingBounds.Width; x++)
                        if (Pixel(image, x, y) == (ink ?? loadingInk))
                            count++;
                return count;
            }
            loadingProgress = .5f;
            var loadingMiddle = fixture.Capture(Draw, idle);
            loadingProgress = 1;
            var loadingFlower = fixture.Capture(Draw, idle);
            var circleArea = LoadingInkArea(loadingCircle);
            var middleArea = LoadingInkArea(loadingMiddle);
            var flowerArea = LoadingInkArea(loadingFlower);
            var activeWidth = Enumerable.Range((int)loadingBounds.X, (int)loadingBounds.Width)
                .Count(x => Pixel(loadingCircle, x, loadingY) == loadingInk);
            check(loadingBounds.Width == 48 && loadingBounds.Height == 48 && activeWidth is >= 37 and <= 39,
                $"Contained loading uses the 48-unit container and 38-unit active circle (dark={dark}, active={activeWidth})");
            check(circleArea > middleArea && middleArea > flowerArea && flowerArea > 150 &&
                Pixel(loadingCircle, loadingX, containerY) == Pixel(loadingFlower, loadingX, containerY),
                $"Loading progress morphs through distinct filled shapes with a stationary container (dark={dark}, ink={circleArea}/{middleArea}/{flowerArea})");
            fixture.WriteCapturePng(Path.Combine(output, dark ? "loading-morph-dark.png" : "loading-morph-light.png"), loadingMiddle);

            using var busyLoading = Material.ContainedLoadingIndicator();
            active = busyLoading;
            var loadingStart = fixture.Capture(Draw, idle);
            fixture.Context.State.AdvanceTime(.15f);
            var loadingMoving = fixture.Capture(Draw, idle);
            fixture.Context.State.AdvanceTime(.30f);
            var loadingCookie = fixture.Capture(Draw, idle);
            check(!loadingStart.AsSpan().SequenceEqual(loadingMoving) &&
                !loadingMoving.AsSpan().SequenceEqual(loadingCookie) &&
                Pixel(loadingStart, loadingX, containerY) == Pixel(loadingCookie, loadingX, containerY),
                $"Indeterminate loading morphs and turns inside a stationary container (dark={dark})");
            using var stillLoading = Material.ContainedLoadingIndicator(reducedMotion: true);
            active = stillLoading;
            var loadingStill = fixture.Capture(Draw, idle);
            fixture.Context.State.AdvanceTime(.85f);
            check(loadingStill.AsSpan().SequenceEqual(fixture.Capture(Draw, idle)),
                $"Reduced motion keeps the indeterminate loading mark still (dark={dark})");

            const uint customMark = 0xF4DF92;
            const uint customContainer = 0x245C55;
            Material3SurfacePolygon[] loadingShapes = [new(sides: 3), new(sides: 6), new(sides: 4)];
            var loadingOptions = new Material3ContainedLoadingIndicatorOptions(ContainerColor: new(0x24, 0x5C, 0x55),
                IndicatorColor: new(0xF4, 0xDF, 0x92), ContainerShape: new(sides: 6), Polygons: loadingShapes);
            using var customLoading = Material.ContainedLoadingIndicator(() => loadingProgress, loadingOptions);
            active = customLoading;
            loadingProgress = 0;
            var loadingTriangle = fixture.Capture(Draw, idle);
            loadingProgress = .5f;
            var loadingHexagon = fixture.Capture(Draw, idle);
            loadingProgress = 1;
            var loadingSquare = fixture.Capture(Draw, idle);
            var triangleArea = LoadingInkArea(loadingTriangle, customMark);
            var hexagonArea = LoadingInkArea(loadingHexagon, customMark);
            var squareArea = LoadingInkArea(loadingSquare, customMark);
            check(triangleArea > 120 && triangleArea < squareArea && squareArea < hexagonArea &&
                Find("Progress", UiAccessibilityRole.ProgressBar).Node.Range?.Value == 1,
                $"Custom determinate loading reaches all three polygons, including its last endpoint (dark={dark}, ink={triangleArea}/{hexagonArea}/{squareArea})");
            check(Pixel(loadingTriangle, loadingX, containerY + 2) == customContainer &&
                Pixel(loadingSquare, loadingX, containerY + 2) == customContainer &&
                Pixel(loadingTriangle, padding + 1, padding + 1) == Pixel(loadingTriangle, 8, 8),
                $"Custom loading honors its container color and polygon outline (dark={dark})");
            fixture.WriteCapturePng(Path.Combine(output, dark ? "loading-custom-dark.png" : "loading-custom-light.png"), loadingHexagon);

            // The new pose rotates the vertices. A feature-aware morph should carry the
            // corners around the contour without collapsing the mark in the middle.
            Material3SurfacePolygon[] roundedShapes =
            [
                new(sides: 4) { Rounding = new(.12f, .40f) },
                new(sides: 4, rotationDegrees: -135) { Rounding = new(.12f, .40f) },
            ];
            using var roundedLoading = Material.ContainedLoadingIndicator(() => loadingProgress, loadingOptions with
            {
                Polygons = roundedShapes,
            });
            active = roundedLoading;
            loadingProgress = 0;
            var roundedStart = fixture.Capture(Draw, idle);
            loadingProgress = .5f;
            var roundedMiddle = fixture.Capture(Draw, idle);
            loadingProgress = 1;
            var roundedEnd = fixture.Capture(Draw, idle);
            var roundedStartArea = LoadingInkArea(roundedStart, customMark);
            var roundedMiddleArea = LoadingInkArea(roundedMiddle, customMark);
            var roundedEndArea = LoadingInkArea(roundedEnd, customMark);
            check(roundedStartArea > 150 && roundedMiddleArea > roundedStartArea * .80 &&
                roundedEndArea > roundedStartArea * .90 &&
                !roundedStart.AsSpan().SequenceEqual(roundedMiddle),
                $"Matching rounded corners keeps the mark filled throughout rotation (dark={dark}, ink={roundedStartArea}/{roundedMiddleArea}/{roundedEndArea})");
            fixture.WriteCapturePng(Path.Combine(output, dark ? "loading-rounded-dark.png" : "loading-rounded-light.png"), roundedMiddle);

            var quadratic = Material3SurfacePolygon.FromPath([new(new(.5f, .1f),
            [
                new(new(.9f, .5f), new(.9f, .1f)),
                new(new(.5f, .9f), new(.9f, .9f)),
                new(new(.1f, .5f), new(.1f, .9f)),
                new(new(.5f, .1f), new(.1f, .1f)),
            ])]);
            var cubic = new Material3SurfacePolygon
            {
                Contours = [new(new(.5f, .08f),
                [
                    new(new(.92f, .57f), new(.81f, .08f), new(.92f, .32f)),
                    new(new(.5f, .9f), new(.92f, .79f), new(.71f, .9f)),
                    new(new(.08f, .57f), new(.29f, .9f), new(.08f, .79f)),
                    new(new(.5f, .08f), new(.08f, .32f), new(.19f, .08f)),
                ])],
            };
            using var curvedLoading = Material.ContainedLoadingIndicator(() => loadingProgress,
                loadingOptions with { Polygons = [quadratic, cubic] });
            active = curvedLoading;
            loadingProgress = 0;
            var curveStart = fixture.Capture(Draw, idle);
            loadingProgress = .5f;
            var curveMiddle = fixture.Capture(Draw, idle);
            loadingProgress = 1;
            var curveEnd = fixture.Capture(Draw, idle);
            var curveAreas = new[] { curveStart, curveMiddle, curveEnd }.Select(frame => LoadingInkArea(frame, customMark)).ToArray();
            check(curveAreas.All(area => area > 450) &&
                !curveStart.AsSpan().SequenceEqual(curveMiddle) && !curveMiddle.AsSpan().SequenceEqual(curveEnd) &&
                Pixel(curveMiddle, loadingX, containerY + 2) == customContainer,
                $"Quadratic and cubic outline inputs animate through filled poses with a fixed container (dark={dark}, ink={string.Join('/', curveAreas)})");
            fixture.WriteCapturePng(Path.Combine(output, dark ? "loading-bezier-dark.png" : "loading-bezier-light.png"), curveMiddle);

            var scoop = Material3SurfacePolygon.FromPath([new(new(.1f, .1f),
            [
                new(new(.32f, .1f)), new(new(.32f, .65f)),
                new(new(.68f, .65f), new(.5f, .83f)),
                new(new(.68f, .1f)), new(new(.9f, .1f)), new(new(.9f, .9f)), new(new(.1f, .9f)),
            ])]);
            using var concaveLoading = Material.ContainedLoadingIndicator(() => loadingProgress,
                loadingOptions with { Polygons = [scoop, scoop] });
            active = concaveLoading;
            loadingProgress = 0;
            var withNotch = fixture.Capture(Draw, idle);
            check(Pixel(withNotch, loadingX, loadingY) == customContainer &&
                Pixel(withNotch, loadingX - 10, loadingY) == customMark &&
                Pixel(withNotch, loadingX + 10, loadingY) == customMark,
                $"A concave Bézier outline fills both sides and leaves the notch open (dark={dark})");

            using var customBusy = Material.LoadingIndicator(new Material3LoadingIndicatorOptions(Color: new(0xF4, 0xDF, 0x92),
                Polygons: loadingShapes));
            active = customBusy;
            var customStart = fixture.Capture(Draw, idle);
            fixture.Context.State.AdvanceTime(1.63f);
            var customLoop = fixture.Capture(Draw, idle);
            check(Find("Loading", UiAccessibilityRole.ProgressBar).Node is { Busy: true, Range: null } &&
                LoadingInkArea(customStart, customMark) > 120 && LoadingInkArea(customLoop, customMark) > 120 &&
                Pixel(customLoop, loadingX, containerY) == Pixel(customLoop, 8, 8),
                $"Custom uncontained loading loops to its first polygon and remains accessible (dark={dark})");

            var readProgress = float.NaN;
            using var plainProgress = Material.LoadingIndicator(() => readProgress,
                new Material3LoadingIndicatorOptions { AccessibleLabel = "File transfer" });
            active = plainProgress;
            var invalidProgressFrame = fixture.Capture(Draw, idle);
            var invalidProgress = Find("File transfer", UiAccessibilityRole.ProgressBar).Node;
            readProgress = float.NegativeInfinity;
            var minimumFrame = fixture.Capture(Draw, idle);
            var minimumProgress = Find("File transfer", UiAccessibilityRole.ProgressBar).Node;
            readProgress = float.PositiveInfinity;
            var maximumFrame = fixture.Capture(Draw, idle);
            var maximumProgress = Find("File transfer", UiAccessibilityRole.ProgressBar).Node;
            check(invalidProgress.Bounds.Width == 48 && invalidProgress.Bounds.Height == 48 &&
                invalidProgress.Range?.Value == 0 && minimumProgress.Range?.Value == 0 && maximumProgress.Range?.Value == 1 &&
                !invalidProgress.Busy && invalidProgressFrame.AsSpan().SequenceEqual(minimumFrame) &&
                !minimumFrame.AsSpan().SequenceEqual(maximumFrame),
                $"Plain loading clamps progress and exposes its getter range and name (dark={dark})");

            using var plainStopped = Material.LoadingIndicator(new Material3LoadingIndicatorOptions
            {
                AccessibleLabel = "Waiting for files",
                ReducedMotion = true,
            });
            active = plainStopped;
            var stoppedFrame = fixture.Capture(Draw, idle);
            var stoppedNode = Find("Waiting for files", UiAccessibilityRole.ProgressBar).Node;
            fixture.Context.State.AdvanceTime(.21f);
            check(stoppedNode is { Busy: true, Range: null } && stoppedFrame.AsSpan().SequenceEqual(fixture.Capture(Draw, idle)),
                $"The loading option freezes the shape and retains indeterminate semantics (dark={dark})");
            using var hostStopsMotion = Material.LoadingIndicator();
            active = hostStopsMotion;
            var hostStoppedFrame = fixture.Capture(Draw, idle, prefersReducedMotion: true);
            fixture.Context.State.AdvanceTime(.35f);
            check(hostStoppedFrame.AsSpan().SequenceEqual(stoppedFrame) &&
                hostStoppedFrame.AsSpan().SequenceEqual(fixture.Capture(Draw, idle, prefersReducedMotion: true)),
                $"Both the host preference and explicit option freeze the same loading shape (dark={dark})");

            using var split = Material.SplitButtonLayout("현재 필터 적용", () => { }, "옵션 더 보기", () => { });
            active = split;
            var splitIdle = fixture.Capture(Draw, idle);
            var primary = Find("현재 필터 적용", UiAccessibilityRole.Button).Node.Bounds;
            var secondary = Find("옵션 더 보기", UiAccessibilityRole.Button).Node.Bounds;
            var middleY = (int)(primary.Y + primary.Height / 2);
            var gapX = (int)secondary.X - 1;
            var primaryFillX = (int)primary.X + 9;
            _ = fixture.Capture(Draw, idle with { MousePosition = new(primaryFillX, middleY) });
            var splitHover = fixture.Capture(Draw, idle with { MousePosition = new(primaryFillX, middleY) });
            var splitPressed = fixture.Capture(Draw, idle with
            {
                MousePosition = new(primaryFillX, middleY), LeftMouseDown = true, LeftMousePressed = true,
            });
            var empty = Pixel(splitIdle, 600, middleY);
            var leadingCornerX = (int)primary.X + 1;
            var leadingCornerY = (int)primary.Y + 1;
            check(Pixel(splitIdle, leadingCornerX, leadingCornerY) == empty &&
                Pixel(splitHover, leadingCornerX, leadingCornerY) == empty &&
                Pixel(splitPressed, leadingCornerX, leadingCornerY) == empty &&
                Pixel(splitPressed, gapX, middleY) == empty &&
                Pixel(splitHover, primaryFillX, middleY) != Pixel(splitIdle, primaryFillX, middleY),
                $"Split button hover and press with Korean labels keep the outer corner and gap clear (dark={dark})");
            fixture.WriteCapturePng(Path.Combine(output, dark ? "split-buttons-dark.png" : "split-buttons-light.png"), splitPressed);
            fixture.Capture(Draw, idle with { LeftMouseReleased = true });

            (Material3SplitButtonSize Size, int Height, int Inner)[] splitSizes =
            [
                (Material3SplitButtonSize.ExtraSmall, 32, 4),
                (Material3SplitButtonSize.Small, 40, 4),
                (Material3SplitButtonSize.Medium, 56, 4),
                (Material3SplitButtonSize.Large, 96, 8),
                (Material3SplitButtonSize.ExtraLarge, 136, 12),
            ];
            foreach (var (splitSize, height, inner) in splitSizes)
                foreach (var style in Enum.GetValues<Material3SplitButtonStyle>())
                {
                    var isChecked = new UiState<bool>(false);
                    using var version = Material.SplitButtonLayout("필터 설정 저장", () => { }, "추가 항목 포함",
                        isChecked.Binding, splitSize, style);
                    active = version;
                    var rest = fixture.Capture(Draw, idle);
                    var start = Find("필터 설정 저장", UiAccessibilityRole.Button).Node.Bounds;
                    var end = Find("추가 항목 포함", UiAccessibilityRole.Button).Node.Bounds;
                    var outside = Pixel(rest, 645, padding);
                    var faceTop = (int)(end.Y + (end.Height - height) / 2);
                    var edgeX = (int)end.X + 1;
                    var edgeY = faceTop + inner + 2;
                    var separationX = (int)end.X - 1;
                    var faceCenterY = faceTop + height / 2;
                    var splitFaceX = (int)(start.X + start.Width / 2);
                    check(Pixel(rest, splitFaceX, faceTop) != outside && Pixel(rest, splitFaceX, faceTop + height - 1) != outside,
                        $"Split {splitSize} {style} paints the reference {height}-unit face (dark={dark})");

                    isChecked.Value = true;
                    fixture.Capture(Draw, idle);
                    fixture.Context.State.AdvanceTime(.04f);
                    var animating = fixture.Capture(Draw, idle);
                    fixture.Context.State.AdvanceTime(.4f);
                    var checkedPaint = fixture.Capture(Draw, idle);
                    var gapColor = Pixel(rest, separationX, faceCenterY);
                    var restingCorner = Pixel(rest, edgeX, edgeY);
                    var checkedCorner = Pixel(checkedPaint, edgeX, edgeY);
                    if (style == Material3SplitButtonStyle.Outlined)
                    {
                        // The stroke is centered on the edge. A fractional origin shifts its coverage between pixels.
                        restingCorner = Pixel(rest, edgeX - 1, edgeY) == outside
                            ? restingCorner : Pixel(rest, edgeX - 1, edgeY);
                        checkedCorner = Pixel(checkedPaint, edgeX - 1, edgeY) == outside
                            ? checkedCorner : Pixel(checkedPaint, edgeX - 1, edgeY);
                    }
                    check(restingCorner != checkedCorner &&
                        gapColor == Pixel(animating, separationX, faceCenterY) &&
                        gapColor == Pixel(checkedPaint, separationX, faceCenterY),
                        $"Split {splitSize} {style} checked motion reshapes its inner corner without painting the gap " +
                        $"(dark={dark}, corner {restingCorner} → {checkedCorner}, gap {gapColor})");
                    if (splitSize == Material3SplitButtonSize.Medium && style == Material3SplitButtonStyle.Tonal)
                        fixture.WriteCapturePng(Path.Combine(output, dark ? "split-tonal-checked-dark.png" : "split-tonal-checked-light.png"), checkedPaint);
                }

            var sliderValue = new UiState<float>(50);
            using var sliderWithLabel = Dux.Padding(Dux.SizedBox(Material.Slider("현재 수준", sliderValue.Binding,
                0, 100, step: 1, valueLabel: Material3ValueLabel.OnInteraction), width: 300), new UiEdgeInsets(0, 32, 0, 0));
            active = sliderWithLabel;
            var sliderIdle = fixture.Capture(Draw, idle);
            var sliderBounds = Find("현재 수준", UiAccessibilityRole.Slider).Node.Bounds;
            var thumbX = (int)(sliderBounds.X + sliderBounds.Width / 2);
            var maxX = (int)(sliderBounds.X + sliderBounds.Width - 2);
            var labelY = (int)sliderBounds.Y - 8;
            var thumbPointer = idle with { MousePosition = new(thumbX, sliderBounds.Y + sliderBounds.Height / 2) };
            var hoverLabel = fixture.Capture(Draw, thumbPointer);
            check(Pixel(hoverLabel, thumbX + 9, labelY) != Pixel(sliderIdle, thumbX + 9, labelY),
                $"The value label appears immediately above a hovered thumb (dark={dark})");
            fixture.Capture(Draw, thumbPointer with { LeftMouseDown = true, LeftMousePressed = true });
            var outsidePointer = new UiVector2(sliderBounds.X + sliderBounds.Width + 18, sliderBounds.Y + sliderBounds.Height + 10);
            var dragging = fixture.Capture(Draw, idle with { MousePosition = outsidePointer, LeftMouseDown = true });
            check(sliderValue.Value == 100 && Pixel(dragging, maxX + 9, labelY) != Pixel(sliderIdle, maxX + 9, labelY) &&
                Pixel(dragging, thumbX + 9, labelY) == Pixel(sliderIdle, thumbX + 9, labelY),
                $"The value label follows the captured thumb when the pointer leaves the track (dark={dark})");
            fixture.WriteCapturePng(Path.Combine(output, dark ? "slider-label-drag-dark.png" : "slider-label-drag-light.png"), dragging);
            var released = fixture.Capture(Draw, idle with { MousePosition = outsidePointer, LeftMouseReleased = true });
            check(Pixel(released, maxX + 9, labelY) == Pixel(sliderIdle, maxX + 9, labelY),
                $"Releasing the thumb outside the track clears the label (dark={dark})");
            var maximumPointer = thumbPointer with { MousePosition = new(maxX, thumbPointer.MousePosition.Y) };
            fixture.Capture(Draw, maximumPointer with { LeftMouseDown = true, LeftMousePressed = true });
            var cancelled = fixture.Capture(Draw, idle);
            check(Pixel(cancelled, maxX + 9, labelY) == Pixel(sliderIdle, maxX + 9, labelY),
                $"A pointer cancellation clears the thumb label without a release hit (dark={dark})");

            var rangeValue = new UiState<UiSliderRange>(new(25, 75));
            using var labelledRange = Dux.Padding(Dux.SizedBox(Material.RangeSlider("용량 범위", rangeValue.Binding,
                0, 100, step: 1, valueLabel: Material3ValueLabel.Always, lowerLabel: "라벨 하한", upperLabel: "라벨 상한"), width: 300),
                new UiEdgeInsets(0, 32, 0, 0));
            active = labelledRange;
            var rangeFrame = fixture.Capture(Draw, idle);
            var lower = Find("라벨 하한", UiAccessibilityRole.Slider).Node;
            var upper = Find("라벨 상한", UiAccessibilityRole.Slider).Node;
            var railLeft = lower.Bounds.X + 10;
            var railWidth = upper.Bounds.X + upper.Bounds.Width - railLeft - 10;
            var lowX = (int)(railLeft + railWidth * .25f);
            var highX = (int)(railLeft + railWidth * .75f);
            var above = (int)lower.Bounds.Y - 8;
            var backdrop = Pixel(rangeFrame, 645, above);
            check(Pixel(rangeFrame, lowX + 8, above) != backdrop && Pixel(rangeFrame, highX + 8, above) != backdrop &&
                Pixel(rangeFrame, (lowX + highX) / 2, above) == backdrop &&
                lower.Range is { Value: 25 } && upper.Range is { Value: 75 },
                $"Both persistent range labels align with their own thumb and keep exact numeric semantics (dark={dark})");

            rangeValue.Value = new(15, 65);
            rtl = true;
            var mirroredRange = fixture.Capture(Draw, idle);
            var rtlLower = Find("라벨 하한", UiAccessibilityRole.Slider).Node.Bounds;
            var rtlUpper = Find("라벨 상한", UiAccessibilityRole.Slider).Node.Bounds;
            var rtlRailLeft = rtlUpper.X + 10;
            var rtlRailWidth = rtlLower.X + rtlLower.Width - rtlRailLeft - 10;
            var mirroredLowX = (int)(rtlRailLeft + rtlRailWidth * .85f);
            var mirroredHighX = (int)(rtlRailLeft + rtlRailWidth * .35f);
            var unmirroredLowX = (int)(rtlRailLeft + rtlRailWidth * .15f);
            // Use the upper part of the label, above the slider caption at the unmirrored position.
            var mirroredY = (int)rtlLower.Y - 20;
            var mirroredBackdrop = Pixel(mirroredRange, 8, mirroredY);
            fixture.WriteCapturePng(Path.Combine(output, dark ? "range-labels-rtl-dark.png" : "range-labels-rtl-light.png"), mirroredRange);
            check(rtlLower.X > rtlUpper.X &&
                Pixel(mirroredRange, mirroredLowX + 8, mirroredY) != mirroredBackdrop &&
                Pixel(mirroredRange, mirroredHighX + 8, mirroredY) != mirroredBackdrop &&
                Pixel(mirroredRange, unmirroredLowX + 8, mirroredY) == mirroredBackdrop,
                $"Range labels follow physical thumb positions in right-to-left layout " +
                $"(dark={dark}, lower {rtlLower.X}+{rtlLower.Width}, upper {rtlUpper.X}+{rtlUpper.Width}, " +
                $"labels {mirroredLowX}/{mirroredHighX}, tested row {mirroredY})");
            rtl = false;

            var verticalValue = new UiState<float>(25);
            using var vertical = Dux.Padding(Material.VerticalSlider("세로 값", verticalValue.Binding,
                0, 100, step: 1, valueLabel: Material3ValueLabel.OnInteraction), new UiEdgeInsets(0, 20, 0, 0));
            active = vertical;
            var verticalIdle = fixture.Capture(Draw, idle);
            var verticalBounds = Find("세로 값", UiAccessibilityRole.Slider).Node.Bounds;
            var verticalX = (int)(verticalBounds.X + verticalBounds.Width / 2);
            var verticalY = (int)(verticalBounds.Y + 10 + (verticalBounds.Height - 20) * .25f);
            var verticalHover = fixture.Capture(Draw, idle with { MousePosition = new(verticalX, verticalY) });
            check(Pixel(verticalHover, verticalX + 9, verticalY - 7) != Pixel(verticalIdle, verticalX + 9, verticalY - 7) &&
                Pixel(verticalHover, verticalX + 9, verticalY + 7) == Pixel(verticalIdle, verticalX + 9, verticalY + 7),
                $"The vertical slider positions its value label above the painted thumb (dark={dark})");

            const string appBarTitle = "최근 일치하는 항목";
            using var appBarPage = Dux.SizedBox(Material.ScrollableAppBars(
                Material.MediumTopAppBar(appBarTitle),
                Dux.SizedBox(Material.Text("Scrollable content"), height: 800),
                Material3AppBarScrollMode.EnterAlways, height: 180, reducedMotion: true), width: 360);
            active = appBarPage;
            var expandedBar = fixture.Capture(Draw, idle);
            var viewportBefore = Find("Scroll view", UiAccessibilityRole.Pane).Node.Bounds;
            var expandedTitle = Find(appBarTitle, UiAccessibilityRole.Label).Node.Bounds;
            var scrollPoint = new UiVector2(viewportBefore.X + 120, viewportBefore.Y + 18);
            fixture.Capture(Draw, idle with { MousePosition = scrollPoint, MouseWheel = -1 });
            var compactBar = fixture.Capture(Draw, idle);
            var viewportAfter = Find("Scroll view", UiAccessibilityRole.Pane).Node.Bounds;
            var compactTitle = Find(appBarTitle, UiAccessibilityRole.Label).Node.Bounds;
            var fillX = (int)viewportBefore.X + 2;
            check(viewportBefore.Y - viewportAfter.Y == 48 && compactTitle.Y < expandedTitle.Y &&
                Pixel(compactBar, fillX, padding + 10) != Pixel(expandedBar, fillX, padding + 10),
                $"The medium app bar moves its Korean title and paints the collapsed surface color (dark={dark})");
            fixture.WriteCapturePng(Path.Combine(output, dark ? "appbar-compact-dark.png" : "appbar-compact-light.png"), compactBar);
            fixture.Capture(Draw, idle with { MousePosition = scrollPoint, MouseWheel = 1 });
            var restoredBar = fixture.Capture(Draw, idle);
            check(Find(appBarTitle, UiAccessibilityRole.Label).Node.Bounds == expandedTitle &&
                Pixel(restoredBar, fillX, padding + 10) == Pixel(expandedBar, fillX, padding + 10),
                $"Reversing the wheel restores the title and surface inside the expanded bar (dark={dark})");

            const int barPageHeight = 190;
            using var bottomBarPage = Dux.SizedBox(Material.ScrollableAppBars(Material.TopAppBar("Pinned"),
                Dux.SizedBox(Material.Text("Scrollable content"), height: 800), Material3AppBarScrollMode.Pinned,
                height: barPageHeight, motion: Material3AppBarMotion.SnapOnly,
                bottomBar: Material.BottomAppBar(Material.Button("옵션", static () => { })), hideBottomBarOnScroll: true),
                width: 360);
            active = bottomBarPage;
            var bottomOpen = fixture.Capture(Draw, idle);
            var bottomPane = Find("Scroll view", UiAccessibilityRole.Pane).Node.Bounds;
            var grip = new UiVector2(bottomPane.X + 260, bottomPane.Y + bottomPane.Height + 15);
            var down = new UiVector2(grip.X, grip.Y + 56);
            fixture.Capture(Draw, idle with { MousePosition = grip, LeftMouseDown = true, LeftMousePressed = true });
            fixture.Capture(Draw, idle with { MousePosition = down, LeftMouseDown = true });
            fixture.Capture(Draw, idle with { MousePosition = down, LeftMouseReleased = true });
            fixture.Capture(Draw, idle);
            fixture.Context.State.AdvanceTime(.023f);
            var bottomMoving = fixture.Capture(Draw, idle);
            fixture.Context.State.AdvanceTime(.5f);
            var bottomHidden = fixture.Capture(Draw, idle);
            var pageEnd = padding + barPageHeight;
            var barSampleX = (int)bottomPane.X + 2;
            var overflow = 0;
            for (var y = pageEnd; y < fixture.LastCaptureSize.Height; y++)
                for (var x = padding; x < padding + 360; x++)
                    if (Pixel(bottomMoving, x, y) != Pixel(bottomOpen, x, y))
                        overflow++;
            check(Pixel(bottomOpen, barSampleX, pageEnd - 3) == Pixel(bottomMoving, barSampleX, pageEnd - 3) &&
                Pixel(bottomHidden, barSampleX, pageEnd - 3) != Pixel(bottomMoving, barSampleX, pageEnd - 3) && overflow == 0,
                $"The bottom bar stays clipped while its surface slides out of the viewport (dark={dark}, outside pixels={overflow})");

            const string typographySample = "최근 다운로드 · AVAV e\u0301";
            using var normalText = Material.ProvideTextStyle(Material.Text(typographySample), new UiTextDefaults(16, 24));
            using var spacedText = Material.Text(typographySample, Material3TextStyle.BodyLarge);
            active = normalText;
            var originalText = fixture.Capture(Draw, idle);
            active = spacedText;
            var trackedText = fixture.Capture(Draw, idle);
            var originalInk = RightmostInk(originalText);
            var trackedInk = RightmostInk(trackedText);
            check(originalInk > padding && trackedInk > originalInk + 3,
                $"Material BodyLarge tracking extends the actual Korean and Latin glyph coverage (dark={dark}, {originalInk} → {trackedInk})");

            int RightmostInk(byte[] capture)
            {
                var background = Pixel(capture, 600, padding + 12);
                for (var x = 599; x >= padding; x--)
                    for (var y = padding; y < padding + 40; y++)
                        if (Pixel(capture, x, y) != background)
                            return x;
                return -1;
            }
        }

        uint Pixel(byte[] rgba, int x, int y)
        {
            var offset = (y * fixture.LastCaptureSize.Width + x) * 4;
            return (uint)(rgba[offset] << 16 | rgba[offset + 1] << 8 | rgba[offset + 2]);
        }
    }

    private sealed class CarouselPaint(UiColor color) : UiControlWidget
    {
        protected override UiVector2 MeasureContent(UiControlContext context) => context.ConstrainToLayout(new(200, 100));

        protected override void RenderControl(UiImmediateContext ui)
        {
            var origin = ui.GetCursorScreenPos();
            ui.GetWindowDrawList().AddRectFilled(new(origin.X - 40, origin.Y - 40, 650, 260), color, ui.WhiteTextureId);
        }
    }
}

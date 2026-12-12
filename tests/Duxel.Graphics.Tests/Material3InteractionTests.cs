using System.Globalization;
using System.Runtime.InteropServices;
using Duxel.Core;
using Duxel.Gallery;
using Duxel.Material3;
using Duxel.Platform.Windows;

internal static class Material3InteractionTests
{
    internal static void Run(Action<bool, string> check)
    {
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        using var native = new WindowsAccessibility(0);
        var tree = native.Tree;
        context.SetAccessibilityTree(tree);
        ControlFontFixture.Configure(context);
        var continuous = new UiState<float>(.3f);
        var discrete = new UiState<float>(.3f);
        var range = new UiState<UiSliderRange>(new(.2f, .8f));
        var selected = new UiState<bool>(false);
        var actions = new List<string>();
        using var controls = Dux.Column(new UiFlexOptions(Spacing: 4),
            Material.FilledIconButton("Add filter", Material3Symbol.Add, () => actions.Add("add")),
            Material.FilledIconToggleButton("Enable filter", Material3Symbol.Check, selected.Binding),
            Material.DropdownMenu("Filters", [Material.CheckableDropdownMenuItem("toggle", "Keep filter", selected.Binding),
                Material.DropdownMenuItem("apply", "Apply filters")], actions.Add),
            Material.Slider("Continuous", continuous.Binding, 0, 1, default),
            Material.Slider("Discrete", discrete.Binding, 0, 1, .3f),
            Material.RangeSlider("Range", range.Binding, 0, 1, lowerLabel: "Lower endpoint", upperLabel: "Upper endpoint"));

        UiWidget activeControls = controls;
        var rightToLeft = false;
        var viewportSize = new UiVector2(640, 480);
        Action<UiDrawData>? observeDisplay = null;
        void Frame(UiVector2? pointer = null, bool pressed = false, bool released = false, UiKeyEvent[]? keys = null,
            bool hoverOnly = false, float wheel = 0)
        {
            var input = new UiInputState(pointer ?? new(-100, -100), pointer.HasValue && !released && !hoverOnly, false, pressed, released,
                false, false, wheel, 0, keys ?? [], [], default, default);
            context.NewFrame(new(1f / 60, viewportSize, new(1, 1)), input,
                new(0, 0, viewportSize.X, viewportSize.Y), UiTextSettings.Default);
            context.Render(new Screen(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 8);
                using var direction = ui.BeginFluentProvider(null,
                    direction: rightToLeft ? UiFlowDirection.RightToLeft : UiFlowDirection.Inherit);
                activeControls.Render(ui);
            }));
            using var draw = context.GetDrawData();
            observeDisplay?.Invoke(draw);
        }
        UiAccessibilityElement? TryFind(string name, UiAccessibilityRole role)
        {
            UiAccessibilityElement? Visit(string? id)
            {
                while (id is not null && tree.TryGet(id, out var entry))
                {
                    if (entry.Node.Name == name && entry.Node.Role == role)
                        return entry;
                    if (Visit(entry.FirstChild) is { } child)
                        return child;
                    id = entry.Next;
                }
                return null;
            }
            return Visit(tree.Root.First);
        }
        UiAccessibilityElement Find(string name, UiAccessibilityRole role) =>
            TryFind(name, role) ?? throw new InvalidOperationException($"Missing {role} named {name}.");
        void Click(string name, UiAccessibilityRole role)
        {
            var bounds = Find(name, role).Node.Bounds;
            var point = new UiVector2(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
            Frame(point, pressed: true);
            Frame(point, released: true);
        }
        void SetRange(string name, double value)
        {
            var entry = Find(name, UiAccessibilityRole.Slider);
            check(tree.RequestRangeValue(entry.Node.Id, entry.RuntimeId, value, wait: false) == UiAccessibilityResult.Success,
                $"Material {name} slider accepts {value} via RangeValue");
            Frame();
        }

        Frame();
        Click("Add filter", UiAccessibilityRole.Button);
        check(actions.SequenceEqual(["add"]), "Material icon button preserves its accessible name and activates once on release");
        Click("Enable filter", UiAccessibilityRole.Checkbox);
        check(selected.Value && Find("Enable filter", UiAccessibilityRole.Checkbox).Node.Checked == true,
            "Material icon toggle publishes the changed shared binding");
        Click("Filters", UiAccessibilityRole.Button);
        Click("Keep filter", UiAccessibilityRole.MenuItem);
        check(!selected.Value && Find("Keep filter", UiAccessibilityRole.MenuItem).Node.Checked == false,
            "Material dropdown keeps an opened checkable item synchronized with the icon toggle binding");
        Click("Apply filters", UiAccessibilityRole.MenuItem);
        check(actions.SequenceEqual(["add", "toggle", "apply"]), "Material dropdown invokes each activated item once");

        SetRange("Continuous", .437);
        check(continuous.Value == .437f, "Material continuous slider preserves a fractional value without implicit integral snapping");
        SetRange("Discrete", .92);
        check(MathF.Abs(discrete.Value - .9f) < .00001f, "Material discrete slider selects the nearest interior step");
        SetRange("Discrete", .99);
        check(discrete.Value == 1 && Find("Discrete", UiAccessibilityRole.Slider).Node.Range?.Value == 1,
            "Material discrete slider reaches and publishes an endpoint outside the step grid");

        SetRange("Lower endpoint", .37);
        check(range.Value == new UiSliderRange(.37f, .8f), "Material range slider accessibility edits only the addressed endpoint");
        var lower = Find("Lower endpoint", UiAccessibilityRole.Slider);
        var upper = Find("Upper endpoint", UiAccessibilityRole.Slider);
        check(lower.Node.Range?.Maximum == .8f && upper.Node.Range?.Minimum == .37f &&
            tree.RequestRangeValue(lower.Node.Id, lower.RuntimeId, .95, wait: false) == UiAccessibilityResult.InvalidArgument,
            "Material range slider publishes live opposing-thumb limits and rejects an out-of-range action");
        var left = new UiVector2(lower.Node.Bounds.X + 8, lower.Node.Bounds.Y + lower.Node.Bounds.Height / 2);
        var right = new UiVector2(upper.Node.Bounds.X + upper.Node.Bounds.Width - 8, left.Y);
        Frame(left, pressed: true);
        Frame(right);
        Frame(right, released: true);
        check(range.Value == new UiSliderRange(.8f, .8f), "Material range slider keeps pointer ownership and stops at the other thumb");
        Frame(right, pressed: true);
        Frame(right, released: true);
        check(range.Value.Lower == .8f && range.Value.Upper > .8f, "Material range slider can separate coincident thumbs");

        var calendarSystem = new UiCultureCalendar(CultureInfo.InvariantCulture);
        var startDate = new DateOnly(2026, 12, 7);
        var endDate = new DateOnly(2026, 12, 11);
        var calendarOptions = new UiCalendarOptions(System: calendarSystem, Today: startDate);
        var chosenDate = new UiState<DateOnly?>(null);
        var chosenRange = new UiState<UiCalendarDateRange?>(null);
        using var single = Material.DatePicker("Calendar", chosenDate.Binding, calendarOptions);
        activeControls = single;
        Frame();
        var startName = calendarSystem.FormatFullDate(startDate);
        var endName = calendarSystem.FormatFullDate(endDate);
        Click(startName, UiAccessibilityRole.GridCell);
        check(chosenDate.Value == startDate && Find(startName, UiAccessibilityRole.GridCell).Node.Selected == true,
            "Material date picker commits the clicked day and publishes its selected state");

        using var dates = Material.DateRangePicker("Date range", chosenRange.Binding, calendarOptions);
        activeControls = dates;
        Frame();
        Click(startName, UiAccessibilityRole.GridCell);
        check(chosenRange.Value is null && Find(startName, UiAccessibilityRole.GridCell).Node.Selected == true,
            "Material date range picker publishes a preview until the second day is selected");
        Click(endName, UiAccessibilityRole.GridCell);
        check(chosenRange.Value == new UiCalendarDateRange(startDate, endDate) &&
            Find(endName, UiAccessibilityRole.GridCell).Node.Selected == true,
            "Material date range picker commits both endpoints after the second click");

        var entryValue = new UiState<string>("안녕");
        var decor = new Material3TextFieldOptions(Prefix: "접두 문구", Suffix: "접미 문구",
            LeadingIcon: Material3Symbol.Menu, MinimizedLabelAlignment: Material3TextFieldLabelAlignment.Center);
        var clearClicks = 0;
        using var clearable = Material.OutlinedTextField("검색 입력", entryValue.Binding, decor, width: 320,
            trailingContent: Material.IconButton("검색어 지우기", Material3Symbol.Close, () =>
            {
                clearClicks++;
                entryValue.Value = "";
            }));
        activeControls = clearable;
        Frame();
        var leftToRightField = Find("검색 입력", UiAccessibilityRole.Edit);
        var leftToRightText = leftToRightField.Node.TextLayout!;
        var leftToRightButton = Find("검색어 지우기", UiAccessibilityRole.Button);
        check(leftToRightField.Node.Value == "안녕" && leftToRightText.Content.Text == "안녕" &&
              leftToRightText.ClipBounds.X >= leftToRightField.Node.Bounds.X + 48 &&
              leftToRightText.ClipBounds.X + leftToRightText.ClipBounds.Width <= leftToRightButton.Node.Bounds.X,
            "Material text field separates both decorations and the owned button from editable and accessible text");
        check(tree.RequestAction(leftToRightField.Node.Id, leftToRightField.RuntimeId, UiAccessibilityAction.SetValue,
            "한글 파일", wait: false) == UiAccessibilityResult.Success, "Decorated editor accepts native value replacement");
        Frame();
        check(entryValue.Value == "한글 파일", "Replacing a decorated editor's value updates only its binding");
        Click("검색어 지우기", UiAccessibilityRole.Button);
        check(entryValue.Value == "" && clearClicks == 1, "The owned trailing action clears the value once through the pointer path");

        rightToLeft = true;
        entryValue.Value = "אבג";
        Frame();
        var rightToLeftField = Find("검색 입력", UiAccessibilityRole.Edit);
        var rightToLeftText = rightToLeftField.Node.TextLayout!;
        var rightToLeftButton = Find("검색어 지우기", UiAccessibilityRole.Button);
        var glyphBounds = rightToLeftText.GetRangeExtents(0, 3);
        check(rightToLeftButton.Node.Bounds.X < rightToLeftText.ClipBounds.X &&
              rightToLeftText.ClipBounds.X + rightToLeftText.ClipBounds.Width <=
                  rightToLeftField.Node.Bounds.X + rightToLeftField.Node.Bounds.Width - 48 &&
              MathF.Abs(glyphBounds.X + glyphBounds.Width - rightToLeftText.ClipBounds.X - rightToLeftText.ClipBounds.Width) < 2,
            "RTL fields mirror the icon lanes and align short editable text to its right edge");
        var startCaret = rightToLeftText.GetRangeExtents(0, 0);
        var firstGlyph = rightToLeftText.GetCharacterExtents(0);
        var caretPoint = new UiVector2(MathF.Min(startCaret.X, firstGlyph.X + firstGlyph.Width) - 1,
            glyphBounds.Y + glyphBounds.Height / 2);
        Frame(caretPoint, pressed: true);
        Frame(caretPoint, released: true);
        check(Find("검색 입력", UiAccessibilityRole.Edit).Node.TextInfo?.CaretUtf16 == 0,
            "RTL hit testing places the caret at the visually clicked start of the value");
        rightToLeft = false;

        using var tinyField = Dux.SizedBox(Material.TextField("Narrow field", entryValue.Binding,
            decor with { LabelPosition = Material3TextFieldLabelPosition.Inside, TrailingIcon = Material3Symbol.Close },
            width: 1, placeholder: "Hint"), width: 1, height: 10);
        activeControls = tinyField;
        Frame();
        Click("Narrow field", UiAccessibilityRole.Edit);
        var tinyText = Find("Narrow field", UiAccessibilityRole.Edit).Node.TextLayout!;
        check(tinyText.ClipBounds is { Width: > 0 and <= 1, Height: > 0 and <= 10 },
            "Sub-line field allocations keep a valid bounded paint and caret viewport even with long decorations");

        var notes = new UiState<string>("");
        var leadingClicks = 0;
        using var multiline = Dux.Column(new UiFlexOptions(Spacing: 4),
            Material.OutlinedTextField("편집 메모", notes.Binding,
                new Material3TextFieldOptions(Prefix: "메모", LineLimits: new(2, 3)), width: 320,
                supportingText: "세 줄까지 표시합니다.",
                leadingContent: Material.IconButton("메모 안내", Material3Symbol.Menu, () => leadingClicks++),
                trailingContent: Material.IconButton("메모 지우기", Material3Symbol.Close, () => notes.Value = "")));
        activeControls = multiline;
        Frame();
        var originalNotes = Find("편집 메모", UiAccessibilityRole.Edit);
        var emptyHeight = originalNotes.Node.Bounds.Height;
        check(originalNotes.Node.Multiline && originalNotes.Node.TextLayout!.ClipBounds.Height >= 48 &&
            Find("메모 안내", UiAccessibilityRole.Button).Node.ParentId == originalNotes.Node.Id &&
            Find("메모 지우기", UiAccessibilityRole.Button).Node.ParentId == originalNotes.Node.Id,
            "Material multiline exposes the minimum text viewport and owns both action slots");
        Click("메모 안내", UiAccessibilityRole.Button);
        Click("편집 메모", UiAccessibilityRole.Edit);
        Frame(keys: [new(UiKey.Enter, true, KeyModifiers.None)]);
        check(notes.Value == "\n" && leadingClicks == 1,
            "Material multiline handles Enter and owned button actions independently");
        Frame(keys: [new(UiKey.Enter, false, KeyModifiers.None)]);
        UiAccessibilityElement ReplaceNotes(string text)
        {
            var entry = Find("편집 메모", UiAccessibilityRole.Edit);
            if (tree.RequestAction(entry.Node.Id, entry.RuntimeId, UiAccessibilityAction.SetValue, text, wait: false)
                != UiAccessibilityResult.Success)
                throw new InvalidOperationException("The multiline input rejected an accessibility edit.");
            Frame();
            Frame();
            return Find("편집 메모", UiAccessibilityRole.Edit);
        }
        var wraps = ReplaceNotes("긴 한국어 메모를 한 줄에 입력하면 입력란의 너비에 맞춰 자동으로 줄을 바꾸어 표시합니다.");
        check(wraps.Node.TextLayout!.LineCount >= 2 && wraps.Node.Scroll is not { Offset.X: > 0 },
            "Material multiline wraps Korean by available editor width");
        var atLimit = ReplaceNotes("첫 줄\n둘째 줄\n셋째 줄");
        var cappedHeight = atLimit.Node.Bounds.Height;
        check(cappedHeight > emptyHeight && atLimit.Node.TextLayout!.LineCount == 3 &&
            atLimit.Node.Scroll is not { Content.Y: > 72.1f },
            "Material multiline grows from two to three lines on a native value change");
        var longValue = string.Join('\n', Enumerable.Range(1, 9).Select(i => $"메모 {i}"));
        var overLimit = ReplaceNotes(longValue);
        check(overLimit.Node.Bounds.Height == cappedHeight && overLimit.Node.Scroll is { Content.Y: > 72, Viewport.Y: <= 72 },
            "Text beyond maxLines scrolls vertically without increasing the Material field height");
        Click("편집 메모", UiAccessibilityRole.Edit);
        Frame(keys: [new(UiKey.End, true, KeyModifiers.Ctrl)]);
        var atEnd = Find("편집 메모", UiAccessibilityRole.Edit);
        check(atEnd.Node.TextInfo?.CaretUtf16 == longValue.Length && atEnd.Node.Scroll is { Offset.Y: > 0 },
            "The multiline editor scrolls the final line into view when Ctrl+End moves the caret");
        Frame(keys: [new(UiKey.End, false, KeyModifiers.None)]);
        Click("메모 지우기", UiAccessibilityRole.Button);
        Frame();
        check(notes.Value == "" && Find("편집 메모", UiAccessibilityRole.Edit).Node.Bounds.Height == emptyHeight,
            "Clearing through a child button shrinks the multiline field back to its minimum");

        var fixedNotes = new UiState<string>("첫 줄\n둘째 줄\n셋째 줄\n넷째 줄");
        using var readOnlyNotes = Material.TextField("읽기 전용 메모", fixedNotes.Binding,
            new Material3TextFieldOptions(LineLimits: new(2, 2)), width: 192, readOnly: true);
        activeControls = readOnlyNotes;
        Frame();
        Click("읽기 전용 메모", UiAccessibilityRole.Edit);
        Frame(keys: [new(UiKey.Enter, true, KeyModifiers.None)]);
        var readOnlyField = Find("읽기 전용 메모", UiAccessibilityRole.Edit).Node;
        check(readOnlyField.ReadOnly && readOnlyField.Scroll is { Content.Y: > 48, Viewport.Y: <= 48 } &&
            fixedNotes.Value == "첫 줄\n둘째 줄\n셋째 줄\n넷째 줄",
            "The filled read-only field retains scrolling and rejects Enter");
        Frame(keys: [new(UiKey.Enter, false, KeyModifiers.None)]);

        using var growNotes = Material.OutlinedTextField("늘어나는 메모", fixedNotes.Binding,
            new Material3TextFieldOptions(LineLimits: new()), width: 192);
        activeControls = growNotes;
        Frame();
        var oldExtent = Find("늘어나는 메모", UiAccessibilityRole.Edit).Node.Bounds.Height;
        fixedNotes.Value += "\n다섯째 줄\n여섯째 줄";
        Frame();
        var expanded = Find("늘어나는 메모", UiAccessibilityRole.Edit).Node;
        check(expanded.Bounds.Height > oldExtent && expanded.TextLayout?.LineCount == 6 &&
            expanded.Scroll is not { Offset.Y: > 0 },
            "An unbounded line limit grows again when external binding text changes");

        using var invalidNotes = Material3Theme.Scope(Material.TextField("검사 입력", notes.Binding,
            supportingText: "입력 내용을 확인하세요.", invalid: true), Material3Theme.Light);
        activeControls = invalidNotes;
        UiDrawVertex[] visibleVertices = [];
        observeDisplay = draw => visibleVertices = draw.DrawLists.SelectMany(list => list.Vertices).ToArray();
        Frame();
        var invalidField = Find("검사 입력", UiAccessibilityRole.Edit).Node.Bounds;
        var support = Find("입력 내용을 확인하세요.", UiAccessibilityRole.Label).Node.Bounds;
        var errorInk = Material3Theme.LightColors.Error ?? Material3Theme.LightColors.Primary;
        check(support.Y > invalidField.Y + invalidField.Height && visibleVertices.Any(vertex =>
            vertex.Position.X >= support.X && vertex.Position.X < support.X + support.Width &&
            vertex.Position.Y >= support.Y && vertex.Position.Y < support.Y + support.Height && vertex.Color == errorInk),
            "Invalid Material inputs paint their accessible supporting text in the active error role");
        observeDisplay = null;

        var clipboard = new TestClipboard { Text = "unchanged" };
        context.SetClipboard(clipboard);
        var password = new UiState<string>("example\u00e9\U0001f510");
        using var secure = Material.OutlinedSecureTextField("Password", password.Binding,
            new Material3TextFieldOptions(Prefix: "Key", TrailingIcon: Material3Symbol.Check,
                LabelPosition: Material3TextFieldLabelPosition.Above));
        activeControls = secure;
        Frame();
        var passwordEntry = Find("Password", UiAccessibilityRole.Edit);
        var nativePassword = native.Find(passwordEntry.Node.Id)!;
        nativePassword.GetPropertyValue(30019, out var isPassword);
        check(passwordEntry.Node.IsPassword && isPassword.Data.Boolean != 0 && passwordEntry.Node.Value is null &&
            passwordEntry.Node.TextInfo is null && passwordEntry.Node.TextLayout is null &&
            tree.RequestAction(passwordEntry.Node.Id, passwordEntry.RuntimeId, UiAccessibilityAction.SetValue, "replacement", wait: false)
                == UiAccessibilityResult.InvalidArgument,
            "Material secure field exposes native password semantics without publishing its value, layout or text actions");
        Click("Password", UiAccessibilityRole.Edit);
        Frame(keys: [new(UiKey.A, true, KeyModifiers.Ctrl)]);
        Frame(keys: [new(UiKey.C, true, KeyModifiers.Ctrl)]);
        Frame(keys: [new(UiKey.X, true, KeyModifiers.Ctrl)]);
        check(clipboard.Text == "unchanged" && password.Value == "example\u00e9\U0001f510", "Secure field blocks copy and cut of its selection");
        clipboard.Text = "pasted";
        Frame(keys: [new(UiKey.V, true, KeyModifiers.Ctrl)]);
        Frame(keys: [new(UiKey.Z, true, KeyModifiers.Ctrl)]);
        check(password.Value == "pasted", "Secure field accepts paste without retaining undo history");

        var time = new UiState<int>(13 * 60 + 10);
        using var clock = Material.TimePicker(time.Binding);
        activeControls = clock;
        Frame();
        static UiVector2 Center(UiRect bounds) => new(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
        var outerPoint = Center(Find("3", UiAccessibilityRole.RadioButton).Node.Bounds);
        var innerPoint = Center(Find("18", UiAccessibilityRole.RadioButton).Node.Bounds);
        Frame(outerPoint, pressed: true);
        check(time.Value == 13 * 60 + 10, "Pressing a clock mark alone preserves the current hour");
        Frame(outerPoint, released: true);
        check(time.Value == 3 * 60 + 10 && TryFind("Hours", UiAccessibilityRole.RadioGroup).HasValue,
            $"Releasing on the outer ring commits the hour and briefly keeps the hour face ({time.Value} minutes)");
        for (var frame = 0; frame < 8; frame++)
            Frame();
        check(TryFind("Minutes", UiAccessibilityRole.RadioGroup).HasValue, "A completed hour tap advances to minutes after a short delay");
        Click("Hours", UiAccessibilityRole.RadioButton);
        Frame(outerPoint, pressed: true);
        Frame(innerPoint);
        check(time.Value == 18 * 60 + 10, "Dragging across the inner ring updates the hour before release");
        Frame(innerPoint, released: true);
        Frame();
        var minuteDial = Center(Find("Minutes", UiAccessibilityRole.RadioGroup).Node.Bounds);
        var minuteMark = Center(Find("15", UiAccessibilityRole.RadioButton).Node.Bounds);
        Frame(minuteMark, pressed: true);
        Frame(minuteMark, released: true);
        check(time.Value == 18 * 60 + 15, "Tapping a five-minute mark commits that minute after the hour drag");
        var reach = minuteMark.X - minuteDial.X;
        var (sin, cos) = MathF.SinCos(MathF.Tau * 17 / 60);
        var fineMinute = new UiVector2(minuteDial.X + sin * reach, minuteDial.Y - cos * reach);
        Frame(minuteMark, pressed: true);
        Frame(fineMinute);
        Frame(fineMinute, released: true);
        check(time.Value == 18 * 60 + 17, "A minute drag selects an individual minute between the displayed marks");

        using var timeInput = Material.TimeInput(time.Binding);
        activeControls = timeInput;
        Frame();
        var hours = Find("Hours", UiAccessibilityRole.Edit);
        tree.RequestAction(hours.Node.Id, hours.RuntimeId, UiAccessibilityAction.SetValue, "29", wait: false);
        Frame();
        check(time.Value == 18 * 60 + 17, "Material time input retains the last valid hour while editing an invalid value");
        tree.RequestAction(hours.Node.Id, hours.RuntimeId, UiAccessibilityAction.SetValue, "09", wait: false);
        Frame();
        check(time.Value == 9 * 60 + 17, "Material time input commits a valid hour without changing minutes");

        const string hint = "Show a timed notification";
        using var tooltipLayout = Dux.Padding(Material.PlainTooltip(Material.OutlinedButton("Show a snackbar", () => { }),
            hint, delaySeconds: 0), new UiEdgeInsets(0, 70, 0, 0));
        activeControls = tooltipLayout;
        Frame();
        var targetNode = Find("Show a snackbar", UiAccessibilityRole.Button);
        var target = targetNode.Node.Bounds;
        var tooltipProvider = native.Find(targetNode.Node.Id)!;
        Marshal.ThrowExceptionForHR(tooltipProvider.GetPropertyValue(30013, out var helpText));
        try
        {
            check(targetNode.Node.GetHelpText() == hint && helpText.Type == 8 && Marshal.PtrToStringBSTR(helpText.Data.Pointer) == hint,
                "The string tooltip remains native HelpText before it opens");
        }
        finally { Marshal.ThrowExceptionForHR(UiaNative.VariantClear(ref helpText)); }
        Frame(new(target.X + target.Width / 2, target.Y + target.Height / 2), hoverOnly: true);
        var opened = Find(hint, UiAccessibilityRole.Tooltip);
        check(opened.Node.Bounds is { Width: > 0, Height: > 0 },
            "Hover opens and paints the Material tooltip using its own typography scope");
        check(opened.Node.ParentId == targetNode.Node.Id && targetNode.Node.Tooltip?.SourceId == opened.Node.Id,
            "The open string tooltip is linked to its anchor without changing the anchor name");

        const string richAnchor = "More options";
        const string richAction = "Apply these settings";
        using var richTooltip = Dux.Padding(Material.RichTooltip(richAnchor, "Filter options",
            "Review the filter settings before applying them.", richAction, () => actions.Add("rich")), new UiEdgeInsets(0, 24, 0, 0));
        activeControls = richTooltip;
        Frame();
        var richTarget = Find(richAnchor, UiAccessibilityRole.Button).Node.Bounds;
        var richPointer = new UiVector2(richTarget.X + richTarget.Width / 2, richTarget.Y + richTarget.Height / 2);
        Frame(richPointer, hoverOnly: true);
        for (var i = 0; i < 15; i++)
            Frame(richPointer, hoverOnly: true);
        var richSurface = Find(richAnchor, UiAccessibilityRole.Tooltip).Node.Bounds;
        check(richSurface.Width == 288 && richSurface.Y >= 0 && richSurface.Y + richSurface.Height <= 480,
            "Hover opens the rich Material tooltip at its requested width inside the viewport");
        Click(richAction, UiAccessibilityRole.Button);
        check(actions.Contains("rich"), "The rich Material tooltip action works after moving the pointer into the popup");

        var searchQuery = new UiState<string>("");
        var searchExpanded = new UiState<bool>(false);
        string? submitted = null;
        using var dockedSearch = Material.DockedSearchBar("Filter files", searchQuery.Binding, searchExpanded.Binding,
            Material.Button("First result", () => { }), onSearch: () => submitted = searchQuery.Value);
        activeControls = dockedSearch;
        Frame();
        Click("Filter files", UiAccessibilityRole.SearchBox);
        Frame();
        check(searchExpanded.Value && TryFind("First result", UiAccessibilityRole.Button) is null,
            "Material docked search waits for its enter motion delay before showing results");
        context.State.AdvanceTime(.8f);
        Frame();
        check(searchExpanded.Value && Find("First result", UiAccessibilityRole.Button).Node.Bounds.Width > 0,
            "Material docked search expands its owned results on editor focus");
        var editor = Find("Filter files", UiAccessibilityRole.SearchBox);
        tree.RequestAction(editor.Node.Id, editor.RuntimeId, UiAccessibilityAction.SetValue, "recent", wait: false);
        Frame();
        Frame(keys: [new(UiKey.Enter, true, KeyModifiers.None)]);
        check(submitted == "recent", "Material search Enter submits the current bound query");
        Click("Clear search", UiAccessibilityRole.Button);
        check(searchQuery.Value.Length == 0, "Material search clear resets the query through the shared search editor");
        Click("First result", UiAccessibilityRole.Button);
        Frame(keys: [new(UiKey.Escape, true, KeyModifiers.None)]);
        Frame();
        check(!searchExpanded.Value, "Material docked search closes with Escape while a result has focus");

        var menuOpen = new UiState<bool>(false);
        var destinations = Material.ExposedDropdownMenu([new("root", "Root folder"), new("downloaded", "Downloaded")]);
        var pickedDestination = new UiState<string?>(null);
        using var readonlyMenu = Material.ExposedDropdownMenuBox("Destination", pickedDestination.Binding, destinations,
            expanded: menuOpen.Binding, width: 224);
        activeControls = readonlyMenu;
        Frame();
        menuOpen.Value = true;
        Frame();
        var anchor = Find("Destination", UiAccessibilityRole.ComboBox).Node.Bounds;
        var option = Find("Downloaded", UiAccessibilityRole.Option).Node.Bounds;
        check(option.Width > 0 && option.Width <= anchor.Width && option.Y >= anchor.Y + anchor.Height,
            "Material read-only field opens a width-matched menu below the anchor");
        Click("Downloaded", UiAccessibilityRole.Option);
        check(pickedDestination.Value == "downloaded" && !menuOpen.Value,
            "Material read-only field commits an option and closes the bound menu");

        var typedDestination = new UiState<string>("");
        using var editableMenu = Material.ExposedDropdownMenuBox("Find destination", typedDestination.Binding,
            pickedDestination.Binding, destinations, expanded: menuOpen.Binding, outlined: true);
        activeControls = editableMenu;
        Frame();
        var destinationEditor = Find("Find destination", UiAccessibilityRole.Edit);
        var expansionButton = Find("Show options", UiAccessibilityRole.Button).Node.Bounds;
        var editorBounds = destinationEditor.Node.Bounds;
        check(editorBounds.Height > 0 && editorBounds.X + editorBounds.Width <= expansionButton.X,
            "The Material editable dropdown gives its animated field and arrow separate interaction lanes");
        tree.RequestAction(destinationEditor.Node.Id, destinationEditor.RuntimeId, UiAccessibilityAction.SetValue, "Root", wait: false);
        Frame();
        menuOpen.Value = true;
        Frame();
        check(Find("Root folder", UiAccessibilityRole.Option).Node.Bounds.Width > 0 &&
            Find("Downloaded", UiAccessibilityRole.Option).Node.Offscreen,
            "Material editable field filters its open menu according to the entered text");
        Click("Root folder", UiAccessibilityRole.Option);
        check(pickedDestination.Value == "root" && typedDestination.Value == "Root folder" && !menuOpen.Value,
            "Material editable selection writes both bindings and dismisses its popup");

        using var dropdownPopup = Material.DropdownMenuPopup("Owned popup",
            Material.OutlinedButton("Open filters", () => menuOpen.Value = true), menuOpen.Binding,
            Material.DropdownMenuGroup("Preset actions", Material.DropdownMenuItem("close", "Apply preset")), actions.Add);
        activeControls = dropdownPopup;
        Frame();
        Click("Open filters", UiAccessibilityRole.Button);
        Frame();
        var presetGroup = Find("Preset actions", UiAccessibilityRole.Group);
        var presetAction = Find("Apply preset", UiAccessibilityRole.MenuItem).Node;
        check(presetAction.Bounds.Width > 0 && presetAction.ParentId == presetGroup.Node.Id,
            "A custom anchor opens a Material popup with a named group that owns its menu items");
        Click("Apply preset", UiAccessibilityRole.MenuItem);
        check(actions[^1] == "close" && !menuOpen.Value, "Selecting a custom-anchor popup item invokes its action and dismisses the popup");
        Click("Open filters", UiAccessibilityRole.Button);
        Frame(keys: [new(UiKey.Escape, true, KeyModifiers.None)]);
        check(!menuOpen.Value, "Escape closes the custom-anchor menu through its expanded binding");

        var paneWidth = new UiState<float>(120);
        using var dragHandle = Material.VerticalDragHandle("Pane width", paneWidth.Binding, 80, 240);
        activeControls = dragHandle;
        Frame();
        var handle = Find("Pane width", UiAccessibilityRole.Slider).Node.Bounds;
        var grip = new UiVector2(handle.X + handle.Width / 2, handle.Y + handle.Height / 2);
        Frame(grip, pressed: true);
        check(paneWidth.Value == 120 && handle.Width == 48 && handle.Height == 52,
            "The Material vertical drag handle has a fixed hit area and does not snap when pressed");
        Frame(grip with { X = grip.X + 50, Y = grip.Y + 16 });
        check(paneWidth.Value == 170, "The vertical drag handle follows horizontal displacement outside its bounds");
        Frame(grip);
        check(paneWidth.Value == 120, "Returning to the press coordinate restores the initial pane width");
        var outsideGrip = grip with { X = grip.X - 100 };
        Frame(outsideGrip);
        Frame(outsideGrip, released: true);
        check(paneWidth.Value == 80, "The vertical drag handle clamps to the pane limit and stays there on release");
        Frame(keys: [new(UiKey.RightArrow, true, KeyModifiers.None)]);
        check(paneWidth.Value > 80, "The focused vertical drag handle is operable via the keyboard");
        SetRange("Pane width", 200);
        check(paneWidth.Value == 200, "The vertical drag handle publishes its value through RangeValue");

        var dismissCount = 0;
        var backgroundClicks = 0;
        using var scrim = Dux.SizedBox(Dux.Stack(new UiStackOptions(Fit: UiStackFit.Expand),
            Material.Button("Scrim background", () => backgroundClicks++), Material.Scrim("Dismiss scrim", () => dismissCount++)),
            width: 280, height: 128);
        activeControls = scrim;
        Frame();
        var overlay = Find("Dismiss scrim", UiAccessibilityRole.Button);
        check(overlay.Node.Bounds.Width == 280 && overlay.Node.Bounds.Height == 128,
            "The Material scrim fills its stack and exposes its dismiss label");
        Click("Dismiss scrim", UiAccessibilityRole.Button);
        check(dismissCount == 1 && backgroundClicks == 0, "Clicking the scrim dismisses without activating the underlying action");
        var dismissResult = tree.RequestAction(overlay.Node.Id, overlay.RuntimeId, UiAccessibilityAction.Invoke, wait: false);
        Frame();
        check(dismissResult == UiAccessibilityResult.Success && dismissCount == 2,
            "The scrim is dismissible by assistive technology");

        var firstSegment = new UiState<bool>(false);
        var secondSegment = new UiState<bool>(true);
        var disabledSegment = new UiState<bool>(false);
        using var multiChoice = Material.MultiChoiceSegmentedButtonRow(
            [Material.MultiChoiceSegmentedButton("Downloaded", firstSegment.Binding),
             Material.MultiChoiceSegmentedButton("Recent", secondSegment.Binding),
             Material.MultiChoiceSegmentedButton("Unavailable", disabledSegment.Binding, enabled: false)], width: 330);
        activeControls = multiChoice;
        Frame();
        Click("Downloaded", UiAccessibilityRole.Checkbox);
        check(firstSegment.Value && secondSegment.Value && Find("Downloaded", UiAccessibilityRole.Checkbox).Node.Checked == true,
            "The multi-choice row can select a second segment without clearing the first");
        var recentSegment = Find("Recent", UiAccessibilityRole.Checkbox);
        check(tree.RequestAction(recentSegment.Node.Id, recentSegment.RuntimeId, UiAccessibilityAction.Toggle, wait: false) == UiAccessibilityResult.Success,
            "A multi-choice segment exposes its independent accessibility toggle");
        Frame();
        check(firstSegment.Value && !secondSegment.Value, "Accessibility unchecks only the addressed segment");
        Click("Unavailable", UiAccessibilityRole.Checkbox);
        var disabledEntry = Find("Unavailable", UiAccessibilityRole.Checkbox);
        check(!disabledSegment.Value && !disabledEntry.Node.Enabled &&
            tree.RequestAction(disabledEntry.Node.Id, disabledEntry.RuntimeId, UiAccessibilityAction.Toggle, wait: false) == UiAccessibilityResult.Disabled,
            "A disabled segment rejects both pointer and accessibility activation");
        rightToLeft = true;
        Frame();
        check(Find("Downloaded", UiAccessibilityRole.Checkbox).Node.Bounds.X > Find("Unavailable", UiAccessibilityRole.Checkbox).Node.Bounds.X,
            "The multi-choice segmented row mirrors its visual order in right-to-left layouts");
        rightToLeft = false;

        var standardSheet = new UiState<bool>(false);
        var mainActivations = 0;
        using var sheetScaffold = Material.BottomSheetScaffold(
            Material.Button("Sheet background action", () => mainActivations++),
            Material.Button("Sheet content action", () => standardSheet.Value = false),
            standardSheet.Binding, snackbarHost: Material.Text("Scaffold notice", Material3TextStyle.BodyMedium),
            height: 310, sheetPeekHeight: 48, sheetExpandedHeight: 196, sheetMaxWidth: 360, reducedMotion: true);
        activeControls = sheetScaffold;
        Frame();
        var peekHandle = Find("Expand sheet", UiAccessibilityRole.Button).Node.Bounds;
        var peekNoticeY = Find("Scaffold notice", UiAccessibilityRole.Label).Node.Bounds.Y;
        check(Find("Sheet content action", UiAccessibilityRole.Button).Node.Offscreen,
            "The standard sheet starts at its peek height and clips its content below the fold");
        var sheetGripPoint = new UiVector2(peekHandle.X + peekHandle.Width / 2, peekHandle.Y + peekHandle.Height / 2);
        Frame(sheetGripPoint, pressed: true);
        var raised = sheetGripPoint with { Y = sheetGripPoint.Y - 120 };
        Frame(raised);
        Frame(raised, released: true);
        Frame();
        var expandedHandle = Find("Collapse sheet", UiAccessibilityRole.Button).Node.Bounds;
        check(standardSheet.Value && expandedHandle.Y < peekHandle.Y - 100 && !Find("Sheet content action", UiAccessibilityRole.Button).Node.Offscreen,
            "Dragging the handle expands the standard sheet and exposes its content");
        check(Find("Scaffold notice", UiAccessibilityRole.Label).Node.Bounds.Y == peekNoticeY + 48,
            "The standard scaffold positions the snackbar above the peek and at the bottom when expanded");
        var background = Find("Sheet background action", UiAccessibilityRole.Button).Node.Bounds;
        var sheetTop = Find("Bottom sheet", UiAccessibilityRole.Group).Node.Bounds.Y;
        var exposedBottom = MathF.Min(background.Y + background.Height, sheetTop);
        check(exposedBottom > background.Y, "The expanded standard sheet leaves a visible strip above the sheet surface");
        var exposedBackground = new UiVector2(background.X + background.Width / 2, (background.Y + exposedBottom) / 2);
        Frame(exposedBackground, pressed: true);
        Frame(exposedBackground, released: true);
        check(mainActivations == 1 && standardSheet.Value, "The standard sheet keeps uncovered background controls interactive");
        Click("Collapse sheet", UiAccessibilityRole.Button);
        Frame();
        check(!standardSheet.Value && Find("Expand sheet", UiAccessibilityRole.Button).Node.Bounds.Y == peekHandle.Y,
            "Activating the expanded handle returns the standard sheet to its peek position");

        var nestedExpanded = new UiState<bool>(false);
        var sheetRowClicks = 0;
        var nestedSheetList = Dux.ScrollView(Dux.Column(new UiFlexOptions(Spacing: 0),
            Material.Button("Nested sheet action", () => sheetRowClicks++),
            Dux.SizedBox(Material.Text("Nested sheet items"), height: 250)), new(Height: 110));
        using var nestedSheet = Material.BottomSheetScaffold(Material.Text("Nested sheet background"),
            Dux.Column(new UiFlexOptions(Spacing: 0), nestedSheetList,
                Dux.SizedBox(Material.Text("Additional sheet details"), height: 240)),
            nestedExpanded.Binding, height: 330, sheetPeekHeight: 84, sheetExpandedHeight: 210, sheetMaxWidth: 360,
            reducedMotion: true, expandLabel: "Expand nested sheet", collapseLabel: "Collapse nested sheet");
        activeControls = nestedSheet;
        Frame();
        var collapsedGrip = Find("Expand nested sheet", UiAccessibilityRole.Button).Node.Bounds;
        var nestedViewport = Find("Sheet content", UiAccessibilityRole.Group).Node.Bounds;
        var dragStart = new UiVector2(nestedViewport.X + 165, nestedViewport.Y + 15);
        Frame(dragStart, pressed: true);
        var dragEnd = dragStart with { Y = dragStart.Y - 100 };
        Frame(dragEnd);
        Frame(dragEnd);
        var midwayGrip = Find("Expand nested sheet", UiAccessibilityRole.Button).Node.Bounds.Y;
        check(midwayGrip == collapsedGrip.Y - 100 && nestedSheetList.Offset.Y == 0,
            $"The bottom sheet expands before letting the nested list scroll ({collapsedGrip.Y} to {midwayGrip}, offset {nestedSheetList.Offset.Y})");
        dragEnd = dragStart with { Y = dragStart.Y - 160 };
        Frame(dragEnd);
        Frame(dragEnd);
        check(nestedSheetList.Offset.Y == 34 && !nestedExpanded.Value,
            "The sheet passes only the upward movement left after reaching its expanded anchor");
        Frame(dragEnd, released: true);
        Frame();
        var openGrip = Find("Collapse nested sheet", UiAccessibilityRole.Button).Node.Bounds;
        nestedViewport = Find("Sheet content", UiAccessibilityRole.Group).Node.Bounds;
        dragStart = new(nestedViewport.X + 165, nestedViewport.Y + 30);
        Frame(dragStart, pressed: true);
        dragEnd = dragStart with { Y = dragStart.Y + 20 };
        Frame(dragEnd);
        Frame(dragEnd);
        check(nestedSheetList.Offset.Y == 14 && Find("Collapse nested sheet", UiAccessibilityRole.Button).Node.Bounds.Y == openGrip.Y,
            "A downward sheet drag scrolls the nested list to its start before moving the sheet");
        dragEnd = dragStart with { Y = dragStart.Y + 104 };
        Frame(dragEnd);
        Frame(dragEnd);
        check(nestedSheetList.Offset.Y == 0 && Find("Collapse nested sheet", UiAccessibilityRole.Button).Node.Bounds.Y == openGrip.Y + 70,
            "Only unconsumed downward motion collapses the sheet");
        Frame();
        Frame();
        check(nestedExpanded.Value && Find("Collapse nested sheet", UiAccessibilityRole.Button).Node.Bounds.Y == openGrip.Y,
            "Losing drag capture restores the sheet to its committed anchor");
        Click("Nested sheet action", UiAccessibilityRole.Button);
        check(sheetRowClicks == 1, "A click in the expanded sheet still activates its nested child button");
        Frame(dragStart, pressed: true);
        Frame(dragEnd);
        Frame(dragEnd, released: true);
        Frame();
        check(!nestedExpanded.Value && Find("Expand nested sheet", UiAccessibilityRole.Button).Node.Bounds.Y == collapsedGrip.Y,
            "Releasing a downward nested drag settles the sheet at the peek anchor");

        foreach (var allowSheetSwipe in new[] { true, false })
        {
            var flingSheetExpanded = new UiState<bool>(true);
            var flingConnection = new TestFlingConnection();
            var flingList = new UiScrollView(Dux.SizedBox(Material.Text("Sheet fling list"), height: 240), new(Height: 100))
            { NestedScrollConnection = flingConnection };
            using var flingSheet = Material.BottomSheetScaffold(Material.Text("Fling sheet background"), flingList,
                flingSheetExpanded.Binding, height: 330, sheetPeekHeight: 84, sheetExpandedHeight: 210,
                sheetMaxWidth: 360, sheetSwipeEnabled: allowSheetSwipe);
            activeControls = flingSheet;
            flingList.Offset = new(0, 35);
            Frame();
            var flingViewport = Find("Sheet content", UiAccessibilityRole.Group).Node.Bounds;
            var flingStart = new UiVector2(flingViewport.X + 165, flingViewport.Y + 40);
            var flingEnd = flingStart with { Y = flingStart.Y + 18 };
            Frame(flingStart, pressed: true);
            Frame(flingEnd);
            Frame(flingEnd, released: true);
            check(flingSheetExpanded.Value && flingList.Offset.Y == 17,
                $"The sheet keeps its expanded anchor while the list still owns the fling (swipe={allowSheetSwipe})");
            for (var tick = 0; tick < 12; tick++)
                Frame();
            check(flingList.Offset.Y == 0 && flingConnection.Available < 0 && flingSheetExpanded.Value,
                $"The list reaches its start with velocity left while a sheet already at its anchor stays there (swipe={allowSheetSwipe}, offset={flingList.Offset.Y}, velocity={flingConnection.Available:0.##})");
            Frame(flingStart, pressed: true);
            var pastStart = flingStart with { Y = flingStart.Y + 100 };
            Frame(pastStart);
            Frame(pastStart, released: true);
            check(flingSheetExpanded.Value != allowSheetSwipe,
                $"A drag past the start of the list moves the sheet only when swiping is enabled (swipe={allowSheetSwipe})");
        }

        var fabOpen = new UiState<bool>(false);
        var fabChoices = new UiState<string>("");
        using var fabMenu = Dux.Padding(Material.FloatingActionButtonMenu("FAB quick actions", fabOpen.Binding,
            [Material.FloatingActionButtonMenuItem("archive", "Archive file", Material3Symbol.Add),
             Material.FloatingActionButtonMenuItem("expire", "Expire file", enabled: false)],
            item => fabChoices.Value = item, reducedMotion: true), new UiEdgeInsets(112, 180, 0, 0));
        activeControls = fabMenu;
        Frame();
        Click("FAB quick actions", UiAccessibilityRole.Button);
        Frame();
        var fabTrigger = Find("FAB quick actions", UiAccessibilityRole.Button).Node;
        var fabAction = Find("Archive file", UiAccessibilityRole.MenuItem).Node;
        check(fabOpen.Value && fabTrigger.Checked == true && fabAction.Bounds.Y + fabAction.Bounds.Height < fabTrigger.Bounds.Y,
            "The selected FAB exposes its menu above the same toggle trigger");
        var disabledFabAction = Find("Expire file", UiAccessibilityRole.MenuItem);
        check(!disabledFabAction.Node.Enabled && tree.RequestAction(disabledFabAction.Node.Id, disabledFabAction.RuntimeId,
            UiAccessibilityAction.Invoke, wait: false) == UiAccessibilityResult.Disabled, "A disabled FAB menu item rejects activation");
        Click("FAB quick actions", UiAccessibilityRole.Button);
        Frame();
        check(!fabOpen.Value, "The FAB trigger can close its already-open menu");
        Click("FAB quick actions", UiAccessibilityRole.Button);
        Frame(keys: [new(UiKey.Escape, true, KeyModifiers.None)]);
        Frame();
        check(!fabOpen.Value && Find("FAB quick actions", UiAccessibilityRole.Button).Node.Focused,
            "Escape dismisses the FAB menu and restores focus to its trigger");
        Click("FAB quick actions", UiAccessibilityRole.Button);
        Click("Archive file", UiAccessibilityRole.MenuItem);
        check(!fabOpen.Value && fabChoices.Value == "archive", "Selecting a FAB action commits the binding and closes the menu");

        const UiAccessibilityRole buttonRole = UiAccessibilityRole.Button;
        var inlineOpen = new UiState<bool>(false);
        var inlineActions = new List<string>();
        var outsideClicks = 0;
        UiMenuOption[] inlineOptions =
        [
            Material.FloatingActionButtonMenuItem("all", "All recent files", Material3Symbol.Menu),
            Material.FloatingActionButtonMenuItem("disabled", "Delete files", enabled: false),
            Material.FloatingActionButtonMenuItem("saved", "Saved files", Material3Symbol.Check)
        ];
        using var inline = Dux.Row(new UiFlexOptions(Spacing: 12), Material.Button("Outside inline FAB", () => outsideClicks++),
            Dux.SizedBox(Material.FloatingActionButtonMenu("Inline quick actions", inlineOpen.Binding, inlineOptions,
                inlineActions.Add, button: null, layout: new()), width: 340, height: 285));
        activeControls = inline;
        Frame();
        var closedTrigger = Find("Inline quick actions", buttonRole).Node.Bounds;
        check(TryFind("Saved files", buttonRole) is null, "A closed inline FAB menu has no accessible actions");
        Click("Inline quick actions", buttonRole);
        UiRect? firstRevealed = null;
        var bottomFirst = false;
        for (var frame = 0; frame < 36; frame++)
        {
            Frame();
            if (firstRevealed is null && TryFind("Saved files", buttonRole) is { } bottom)
            {
                firstRevealed = bottom.Node.Bounds;
                bottomFirst = TryFind("All recent files", buttonRole) is null;
            }
        }
        var openedTrigger = Find("Inline quick actions", buttonRole).Node.Bounds;
        var all = Find("All recent files", buttonRole).Node.Bounds;
        var saved = Find("Saved files", buttonRole).Node.Bounds;
        check(bottomFirst && firstRevealed is { } initial && initial.Width < saved.Width,
            $"Inline FAB reveals the action nearest the trigger first and expands its width ({firstRevealed} to {saved})");
        check(closedTrigger == openedTrigger && MathF.Abs((all.X + all.Width) - (saved.X + saved.Width)) < .02f &&
            all.Y < saved.Y && MathF.Abs(openedTrigger.Y - (saved.Y + saved.Height) - 8) < .02f,
            $"The inline FAB keeps the trigger at the bottom and aligns actions to the end ({closedTrigger}, {openedTrigger}, {all}, {saved})");
        Click("Outside inline FAB", buttonRole);
        check(outsideClicks == 1 && inlineOpen.Value, "The inline FAB menu leaves sibling controls interactive");
        var disabled = Find("Delete files", buttonRole);
        check(!disabled.Node.Enabled && tree.RequestAction(disabled.Node.Id, disabled.RuntimeId,
            UiAccessibilityAction.Invoke, wait: false) == UiAccessibilityResult.Disabled, "Inline FAB items preserve their disabled state");
        var triggerElement = Find("Inline quick actions", buttonRole);
        tree.RequestAction(triggerElement.Node.Id, triggerElement.RuntimeId, UiAccessibilityAction.Focus, wait: false);
        Frame();
        Frame(keys: [new(UiKey.DownArrow, true, KeyModifiers.None)]);
        check(Find("All recent files", buttonRole).Node.Focused, "Down Arrow from the inline FAB focuses the first action");
        triggerElement = Find("Inline quick actions", buttonRole);
        tree.RequestAction(triggerElement.Node.Id, triggerElement.RuntimeId, UiAccessibilityAction.Focus, wait: false);
        Frame();
        Frame(keys: [new(UiKey.Tab, true, KeyModifiers.None)]);
        check(Find("All recent files", buttonRole).Node.Focused, "Tab from the inline FAB reaches the first action in declared order");
        Frame(keys: [new(UiKey.Escape, true, KeyModifiers.None)]);
        Frame();
        check(!inlineOpen.Value && TryFind("Saved files", buttonRole) is null &&
            Find("Inline quick actions", buttonRole).Node.Focused,
            "Escape immediately removes the exiting actions from accessibility and restores trigger focus");
        inlineOpen.Value = true;
        for (var frame = 0; frame < 36; frame++) Frame();
        Click("Saved files", buttonRole);
        Frame();
        check(inlineActions.SequenceEqual(["saved"]) && !inlineOpen.Value && TryFind("Saved files", buttonRole) is null,
            "Inline selection invokes the requested action once and retires the exiting action's input");

        var rtlMenuOpen = new UiState<bool>(true);
        using var rtlMenu = Dux.SizedBox(Material.FloatingActionButtonMenu("RTL quick actions", rtlMenuOpen.Binding,
            inlineOptions, inlineActions.Add, button: null, layout: new(UiCrossAxisAlignment.Start, ReducedMotion: true)),
            width: 340, height: 285);
        activeControls = rtlMenu;
        rightToLeft = true;
        Frame();
        all = Find("All recent files", buttonRole).Node.Bounds;
        saved = Find("Saved files", buttonRole).Node.Bounds;
        check(MathF.Abs((all.X + all.Width) - (saved.X + saved.Width)) < .02f,
            "Inline FAB logical start matches the right edge in RTL");
        rtlMenuOpen.Value = false;
        Frame();
        check(TryFind("Saved files", buttonRole) is null, "Reduced motion removes inline FAB actions immediately");
        rightToLeft = false;

        var narrowOpen = new UiState<bool>(true);
        using var narrowInline = Dux.SizedBox(Material.FloatingActionButtonMenu("Short quick actions", narrowOpen.Binding,
            inlineOptions, inlineActions.Add, button: null, layout: new(UiCrossAxisAlignment.Center, ReducedMotion: true)),
            width: 340, height: 180);
        activeControls = narrowInline;
        Frame();
        saved = Find("Saved files", buttonRole).Node.Bounds;
        var narrowTrigger = Find("Short quick actions", buttonRole).Node.Bounds;
        check(Find("All recent files", buttonRole).Node.Offscreen && !Find("Saved files", buttonRole).Node.Offscreen &&
            MathF.Abs((saved.X + saved.Width / 2) - (narrowTrigger.X + narrowTrigger.Width / 2)) < 8,
            "Short inline FAB menus show the nearest action first and center the column beside the scrollbar");
        Frame(new(saved.X + saved.Width / 2, saved.Y + saved.Height / 2), hoverOnly: true, wheel: 4);
        Frame();
        check(!Find("All recent files", buttonRole).Node.Offscreen &&
            Find("Short quick actions", buttonRole).Node.Bounds == narrowTrigger,
            "Wheel input scrolls an overflowing inline FAB menu without moving its trigger");

        var barSelection = new UiState<string>("");
        using var responsiveBar = Dux.SizedBox(Material.AppBarRow("App bar more actions",
            [new("save", "Save item", Material3Symbol.Check), new("repeat", "Repeat action", Material3Symbol.More),
             new("close", "Close item", Material3Symbol.Close)], value => barSelection.Value = value), width: 112);
        activeControls = responsiveBar;
        Frame();
        Click("Save item", UiAccessibilityRole.Button);
        check(barSelection.Value == "save", "The leading app bar command remains actionable when the row overflows");
        Click("App bar more actions", UiAccessibilityRole.Button);
        check(Find("Repeat action", UiAccessibilityRole.MenuItem).Node.Bounds.Y < Find("Close item", UiAccessibilityRole.MenuItem).Node.Bounds.Y,
            "The overflow menu retains the order of hidden actions");
        Click("Repeat action", UiAccessibilityRole.MenuItem);
        check(barSelection.Value == "repeat", "A hidden app bar command shares the inline action handler");
        Click("App bar more actions", UiAccessibilityRole.Button);
        responsiveBar.Options = responsiveBar.Options with { Width = 230 };
        Frame();
        Frame();
        Click("Close item", UiAccessibilityRole.Button);
        check(barSelection.Value == "close", "Resizing to fit all app bar actions dismisses overflow and restores the inline controls");

        using var limitedColumn = Material.AppBarColumn("Column more actions", ["Pin", "Move"], barSelection.Binding,
            maxItemCount: 0, height: 280);
        activeControls = limitedColumn;
        Frame();
        Click("Column more actions", UiAccessibilityRole.Button);
        Click("Move", UiAccessibilityRole.MenuItem);
        check(barSelection.Value == "Move", "A vertical app bar applies its count limit even when every action fits");

        var factories = typeof(Material).GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
            .Where(method => typeof(UiWidget).IsAssignableFrom(method.ReturnType) ||
                method.ReturnType == typeof(Material3ExposedMenu) ||
                method.ReturnType == typeof(UiMenuOption[]) ||
                method.ReturnType == typeof(UiMenuOption) || method.ReturnType == typeof(UiSegmentOption) || method.ReturnType == typeof(UiTabOption))
            .Select(method => method.Name).Append(nameof(Material3Theme)).ToHashSet(StringComparer.Ordinal);
        var examples = MaterialWidgetExamples.All;
        var exampleNames = examples.Select(example => example.Name).ToHashSet(StringComparer.Ordinal);
        var missing = factories.Except(exampleNames).Order().ToArray();
        check(exampleNames.Count == examples.Count && missing.Length == 0,
            "Every public Material widget factory has a distinct Gallery page alongside feature examples" +
            (missing.Length == 0 ? "" : $". Missing {string.Join(", ", missing)}"));
        var helpers = new[] { nameof(Material3Theme), nameof(Material.MaterialTheme), nameof(Material.MaterialExpressiveTheme),
            nameof(Material.RippleTheme), nameof(Material.ProvideTextStyle),
            nameof(Material.TonalElevationScope), nameof(Material.AnimateFloatingActionButton), nameof(Material.CarouselParallaxScrollEffect),
            nameof(Material.ScrollableAppBars), nameof(Material.ScrollableFloatingToolbar), nameof(Material.ConnectTopAppBar),
            nameof(Material.ConnectBottomAppBar), nameof(Material.AppBarScrollView), nameof(Material.ScrollableSearchAppBar),
            nameof(Material.ConnectSearchAppBar), nameof(Material.SearchAppBarScrollView), nameof(Material.ConnectFloatingToolbar),
            nameof(Material.FloatingToolbarScrollView), nameof(Material.TextWithLayout), nameof(Material.TextWithLinks) };
        var counted = examples.Where(example => example.IsWidget).Select(example => example.Name).ToHashSet(StringComparer.Ordinal);
        var expected = factories.Except(helpers).ToArray();
        var unmatched = expected.Except(counted).Concat(counted.Except(expected)).Order().ToArray();
        check(unmatched.Length == 0, "Material widget totals count distinct public controls and omit helper and feature demos" +
            (unmatched.Length == 0 ? "" : $". Mismatched {string.Join(", ", unmatched)}"));
        var dragAdded = GalleryNavigation.MaterialMenuRegisteredAt(nameof(Material.VerticalDragHandle));
        var scrimAdded = GalleryNavigation.MaterialMenuRegisteredAt(nameof(Material.Scrim));
        var buttonAdded = GalleryNavigation.MaterialMenuRegisteredAt(nameof(Material.Button));
        var trailingAdded = GalleryNavigation.MaterialMenuRegisteredAt(nameof(Material.DropdownMenuTrailingIcon));
        check(trailingAdded > GalleryNavigation.MaterialMenuRegisteredAt(nameof(Material.DropdownMenuItem))
            && GalleryNavigation.IsNewMenu(trailingAdded, trailingAdded)
            && !GalleryNavigation.IsNewMenu(buttonAdded, trailingAdded)
            && !GalleryNavigation.IsNewMenu(trailingAdded, trailingAdded.AddDays(7)),
            "Only the new trailing icon page gets a fresh seven-day Gallery badge");
        check(dragAdded == scrimAdded && dragAdded > buttonAdded &&
            !GalleryNavigation.IsNewMenu(dragAdded, dragAdded.AddTicks(-1)) && GalleryNavigation.IsNewMenu(dragAdded, dragAdded) &&
            GalleryNavigation.IsNewMenu(dragAdded, dragAdded.AddDays(7).AddTicks(-1)) &&
            !GalleryNavigation.IsNewMenu(dragAdded, dragAdded.AddDays(7)),
            "The new Material Gallery pages use their own registration time and expire after seven days");
        foreach (var (language, caption) in new[] { (GalleryLanguage.English, "Extra small"), (GalleryLanguage.Korean, "아주 작게") })
        {
            using var locale = GalleryText.Use(language);
            var apply = GalleryText.Get("Apply");
            using var iconPage = new MaterialWidgetPage(examples.Single(example => example.Name == nameof(Material.DropdownMenuTrailingIcon)));
            using var iconViewport = Dux.ScrollView(iconPage.MeasureRoot);
            activeControls = iconViewport;
            Frame();
            foreach (var key in new[] { "Standard sizing", "Precision pointer sizing" })
            {
                var menu = GalleryText.Get(key);
                check(iconPage.Source.Contains(GallerySample.String(menu), StringComparison.Ordinal)
                    && iconPage.Source.Contains("Material.DropdownMenuTrailingIcon", StringComparison.Ordinal),
                    $"The {language} trailing icon example shows its {key} label in source");
                Click(menu, UiAccessibilityRole.Button);
                Click(GalleryText.Get("All files"), UiAccessibilityRole.MenuItem);
            }
            using var page = new MaterialWidgetPage(examples.Single(example => example.Name == nameof(Material.Button)));
            using var buttonViewport = Dux.ScrollView(page.MeasureRoot);
            activeControls = buttonViewport;
            Frame();
            check(Find(caption, UiAccessibilityRole.Button).Node.Bounds.Height == 48 &&
                page.Source.Contains("Material3ButtonSize.ExtraSmall, \"" + caption + "\"", StringComparison.Ordinal) &&
                page.Source.Contains("Material3ButtonOptions", StringComparison.Ordinal),
                $"Material Button preview and source use the same visible label in {language}");

            using var fieldPage = new MaterialWidgetPage(examples.Single(example => example.Name == nameof(Material.TextField)));
            using var fieldViewport = Dux.ScrollView(fieldPage.MeasureRoot);
            activeControls = fieldViewport;
            Frame();
            var tonalLabel = language == GalleryLanguage.Korean ? "톤을 입힌 입력란" : "Tonal input";
            var standardLabel = GalleryText.Get("Search filters");
            var validationLabel = GalleryText.Get("Show validation error");
            check(Find(tonalLabel, UiAccessibilityRole.Edit).Node.Bounds.Width > 0 &&
                fieldPage.Source.Contains("\"" + tonalLabel + "\"", StringComparison.Ordinal) &&
                fieldPage.Source.Contains("Material3TextFieldColorStyle.Tonal", StringComparison.Ordinal),
                $"The Gallery exposes the tonal input and its API in {language}");
            Click(validationLabel, UiAccessibilityRole.Switch);
            Frame();
            check(Find(tonalLabel, UiAccessibilityRole.Edit).Node.Invalid && Find(standardLabel, UiAccessibilityRole.Edit).Node.Invalid,
                $"The two Gallery styles respond to the same validation switch in {language}");

            using var handlePage = new MaterialWidgetPage(examples.Single(example => example.Name == nameof(Material.VerticalDragHandle)));
            using var handleViewport = Dux.ScrollView(handlePage.MeasureRoot);
            activeControls = handleViewport;
            Frame();
            var handleLabel = GalleryText.Get("Resize panes");
            SetRange(handleLabel, 88);
            check(Find(handleLabel, UiAccessibilityRole.Slider).Node.Range?.Value == 88 &&
                Find(GalleryText.Get("Resize panes with the custom handle"), UiAccessibilityRole.Slider).Node.Range?.Value == 144,
                $"The drag handle example lays out both panes at the narrow limit in {language}");

            using var tooltipPage = new MaterialWidgetPage(examples.Single(example => example.Name == nameof(Material.RichTooltip)));
            using var tooltipPageViewport = Dux.ScrollView(tooltipPage.MeasureRoot);
            activeControls = tooltipPageViewport;
            Frame();
            var anchorLabel = GalleryText.Get("More options");
            var bounds = Find(anchorLabel, UiAccessibilityRole.Button).Node.Bounds;
            var pointer = new UiVector2(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
            Frame(pointer, hoverOnly: true);
            for (var i = 0; i < 15; i++)
                Frame(pointer, hoverOnly: true);
            Click(apply, UiAccessibilityRole.Button);
            Frame();
            check(Find(GalleryText.Get("Changes saved"), UiAccessibilityRole.Label).Node.Bounds.Width > 0,
                $"Gallery rich tooltip opens on hover and applies the action in {language}");

            foreach (var name in new[] { nameof(Material.DatePicker), nameof(Material.DateRangePicker), nameof(Material.DatePickerDialog) })
            {
                using var calendarPage = new MaterialWidgetPage(examples.Single(example => example.Name == name));
                var source = calendarPage.Source;
                check(source.Contains("new UiCultureCalendar(System.Globalization.CultureInfo.GetCultureInfo(" +
                        GallerySample.String(GalleryText.RegionalCultureName), StringComparison.Ordinal) &&
                    source.Contains("new Material3DatePickerOptions(Labels: labels, CalendarLabels: new UiCalendarLabels(", StringComparison.Ordinal) &&
                    source.Contains(GallerySample.String(GalleryText.Get("Previous month")), StringComparison.Ordinal) &&
                    source.Contains(GallerySample.String(GalleryText.Get("Expected format: {0}.")), StringComparison.Ordinal) &&
                    !source.Contains(nameof(GalleryCalendarCulture), StringComparison.Ordinal) &&
                    !source.Contains(nameof(GalleryText), StringComparison.Ordinal),
                    $"Gallery {name} source includes public calendar options with {language} labels");
            }
        }

        using var english = GalleryText.Use(GalleryLanguage.English);
        viewportSize = new(960, 900);
        UiRectFilledPrimitive[] frames = [];
        HashSet<UiColor> textColors = [];
        observeDisplay = draw =>
        {
            frames = draw.DrawLists.Where(list => list.RectFilledPrimitives is not null)
                .SelectMany(list => list.RectFilledPrimitives!).ToArray();
            textColors = draw.DrawLists.SelectMany(list => list.Vertices).Select(vertex => vertex.Color).ToHashSet();
        };
        static UiCompiledDesign Global(UiFluentColorScheme mode) =>
            mode == UiFluentColorScheme.Dark ? UiCompiledDesign.Windows11Dark : UiCompiledDesign.Windows11;
        bool PreviewUses(UiFluentColorScheme mode) =>
            frames.Any(frame => frame.Color == (mode == UiFluentColorScheme.Dark ? Material3Theme.Dark : Material3Theme.Light).Theme.WindowBg);
        int ThemeControlCount()
        {
            var labels = new[] { "Follow Gallery theme", "Light theme", "Dark theme" }.Select(GalleryText.Get).ToHashSet();
            return tree.CaptureSnapshot().Elements.Count(element => element.Node.Role == UiAccessibilityRole.Button
                && labels.Contains(element.Node.Name));
        }
        bool CodeUses(UiFluentColorScheme mode)
        {
            var bounds = Find(GalleryText.CodeViewLabels().AccessibleName, UiAccessibilityRole.Edit).Node.Bounds;
            var palette = UiFluentInputPalette.Resolve(mode, UiButtonVisualState.Rest, UiInputAppearance.Outline);
            var keyword = UiStyledTextPalette.Resolve(mode == UiFluentColorScheme.Dark, null, palette.Text, true)
                .Text(new(CodeToken: UiCodeToken.Keyword));
            return bounds.Width > 0 && bounds.Height > 0 && frames.Any(frame => frame.Color == palette.Background &&
                MathF.Abs(frame.Rect.X - bounds.X) < .01f && MathF.Abs(frame.Rect.Width - bounds.Width) < .01f &&
                frame.Rect.Y <= bounds.Y + .01f &&
                frame.Rect.Y + frame.Rect.Height >= bounds.Y + bounds.Height - .01f) && textColors.Contains(keyword);
        }

        foreach (var global in new[] { UiFluentColorScheme.Light, UiFluentColorScheme.Dark })
        {
            context.SetDesign(Global(global));
            using var individual = new MaterialWidgetPage(examples.Single(example => example.Name == nameof(Material.Button)));
            using var individualViewport = Dux.ScrollView(individual.MeasureRoot);
            activeControls = individualViewport;
            Frame();
            check(ThemeControlCount() == 0, "Ordinary Material examples omit the theme comparison buttons");
            check(PreviewUses(global) && CodeUses(global), $"A newly opened Material example and its code start in the Gallery's {global} mode");
            var alternate = global == UiFluentColorScheme.Dark ? UiFluentColorScheme.Light : UiFluentColorScheme.Dark;
            context.State.RequestTheme(Global(alternate).Theme);
            Frame();
            check(PreviewUses(alternate) && CodeUses(alternate), $"The open Material example and its code follow a Gallery switch to {alternate}");
            context.SetDesign(Global(global));
            using var overview = new Material3Page();
            using var overviewViewport = Dux.ScrollView(overview.MeasureRoot);
            activeControls = overviewViewport;
            Frame();
            check(ThemeControlCount() == 0, "The Material overview omits the theme comparison buttons");
            check(PreviewUses(global), $"The Material 3 overview starts in the Gallery's {global} mode");
            context.State.RequestTheme(Global(alternate).Theme);
            Frame();
            check(PreviewUses(alternate) && !PreviewUses(global), $"The open Material 3 overview follows a Gallery switch to {alternate}");

            context.SetDesign(Global(global));
            using var themePage = new MaterialWidgetPage(examples.Single(example => example.Name == nameof(Material3Theme)));
            using var themeViewport = Dux.ScrollView(themePage.MeasureRoot);
            activeControls = themeViewport;
            Frame();
            check(ThemeControlCount() == 3, "The Material theme scope page exposes the comparison buttons");
            check(PreviewUses(global) && !PreviewUses(alternate),
                $"The Material theme scope example uses the Gallery's {global} mode on first paint");
            check(CodeUses(global), $"The Material theme scope example's code uses the Gallery's {global} mode on first paint");
            Click(GalleryText.Get(alternate == UiFluentColorScheme.Dark ? "Dark theme" : "Light theme"), UiAccessibilityRole.Button);
            Frame();
            check(PreviewUses(alternate) && CodeUses(global), $"Only the theme preview changes when the example selects {alternate}");
            context.State.RequestTheme(Global(alternate).Theme);
            Frame();
            check(CodeUses(alternate), $"The open code view updates its background and syntax colors with the Gallery's {alternate} mode");
            context.State.RequestTheme(Global(global).Theme);
            Frame();
            check(PreviewUses(alternate) && CodeUses(global), $"The explicit preview mode persists when Gallery switches to {global}");
            Click(GalleryText.Get("Follow Gallery theme"), UiAccessibilityRole.Button);
            Frame();
            check(PreviewUses(global) && !PreviewUses(alternate) && CodeUses(global),
                $"The preview can return to the Gallery's {global} mode");

            using var expressive = new MaterialWidgetPage(examples.Single(example => example.Name == nameof(Material.MaterialExpressiveTheme)));
            using var expressiveViewport = Dux.ScrollView(expressive.MeasureRoot);
            activeControls = expressiveViewport;
            Frame();
            check(ThemeControlCount() == 3, "The Material expressive theme page exposes the comparison buttons");
            check(Find(GalleryText.Get("Expressive theme"), UiAccessibilityRole.Label).Node.Bounds.Width > 0 &&
                PreviewUses(global) && !PreviewUses(alternate),
                $"Both surfaces of the expressive example start in the Gallery's {global} mode");
            context.State.RequestTheme(Global(alternate).Theme);
            Frame();
            check(PreviewUses(alternate) && !PreviewUses(global),
                $"Both surfaces of the expressive example follow a Gallery switch to {alternate}");
        }

        context.SetDesign(Global(UiFluentColorScheme.Light));
        using var scopePage = new MaterialWidgetPage(examples.Single(example => example.Name == nameof(Material3Theme)));
        using var scopeViewport = Dux.ScrollView(scopePage.MeasureRoot);
        activeControls = scopeViewport;
        Frame();
        var scopeLabel = GalleryText.Get("Use dark theme in this panel");
        Click(scopeLabel, UiAccessibilityRole.Switch);
        Frame();
        check(PreviewUses(UiFluentColorScheme.Light) && PreviewUses(UiFluentColorScheme.Dark) && CodeUses(UiFluentColorScheme.Light),
            "Opting into the dark Material panel leaves the surrounding light preview and source code intact");
        Click(scopeLabel, UiAccessibilityRole.Switch);
        Frame();
        check(!PreviewUses(UiFluentColorScheme.Dark) && CodeUses(UiFluentColorScheme.Light),
            "Turning off the panel override restores the inherited Material theme");
    }

    private sealed class TestClipboard : IUiClipboard
    {
        public string Text { get; set; } = "";
        public string GetText() => Text;
        public void SetText(string text) => Text = text;
    }

    private sealed class TestFlingConnection : IUiNestedScrollConnection
    {
        internal double Available { get; private set; }

        public double OnPostFling(UiScrollAxis axis, double consumedVelocity, double availableVelocity)
        {
            Available = availableVelocity;
            return 0;
        }
    }

    private sealed class Screen(Action<UiImmediateContext> render) : UiScreen
    { public override void Render(UiImmediateContext ui) => render(ui); }
}

using System.Buffers.Binary;
using Duxel.Core;
using Duxel.Fluent2;
using Duxel.Gallery;
using Duxel.Material3;

internal static class Material3MenuItemRenderingTests
{
    private const int Width = 560;
    private const int Height = 520;
    private static readonly UiInputState Idle = new(new(-100, -100), false, false, false, false,
        false, false, 0, 0, [], [], default, default);

    internal static void Run(string output, Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(Width, Height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        foreach (var dark in new[] { false, true })
        {
            var design = dark ? Material3Theme.Dark : Material3Theme.Light;
            var colors = dark ? Material3Theme.DarkColors : Material3Theme.LightColors;
            fixture.Context.SetDesign(design);
            const string label = "다운로드한 보고서와 최근에 수정한 문서";
            const string support = "하위 폴더에 저장된 항목까지 포함합니다";
            var expanded = new UiState<bool>(true);
            var checkedValue = new UiState<bool>(false);
            var disabledValue = new UiState<bool>(true);
            var selection = new UiState<string?>("all");
            var alternatives = new UiMenuRadioGroup("문서 위치", selection.Binding);
            var interaction = new UiInteractionSource();
            var chosen = new UiColor(130, 97, 174);
            var rtl = false;
            var styled = new Material3MenuItemOptions(ContentPadding: new(14, 10, 16, 10),
                Selected: new(Container: chosen, Text: new UiColor(255, 255, 255)),
                SelectedCorners: new(TopStart: new(Radius: 20), TopEnd: new(Radius: 4),
                    BottomStart: new(Radius: 4), BottomEnd: new(Radius: 4)));
            using var menu = Material.DropdownMenuPopup("문서 옵션",
                Material.OutlinedButton("열기", () => expanded.Value = !expanded.Value), expanded.Binding,
                [.. Material.DropdownMenuGroup("파일 유형", new Material3MenuGroupOptions(Position: Material3MenuGroupPosition.Leading, ShadowElevation: 0),
                    Material.CheckableDropdownMenuItem("recent", label, checkedValue.Binding, styled,
                        supportingText: support, interactionSource: interaction),
                    Material.CheckableDropdownMenuItem("temporary", "임시 파일", disabledValue.Binding, enabled: false)),
                 .. Material.DropdownMenuGroup("찾을 위치", new Material3MenuGroupOptions(Position: Material3MenuGroupPosition.Trailing,
                        Color: Material3MenuGroupColor.Vibrant, ShadowElevation: 0),
                    Material.SelectableDropdownMenuItem("all", "모든 폴더", alternatives),
                    Material.SelectableDropdownMenuItem("home", "내 문서", alternatives))], _ => { });

            void Draw(UiImmediateContext ui)
            {
                ui.EnableRootViewportContentLayout(contentPadding: 12);
                ui.GetWindowDrawList().AddRectFilled(new(0, 0, Width, Height), design.Theme.WindowBg, ui.WhiteTextureId);
                using var direction = ui.BeginFluentProvider(null, direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.Inherit);
                menu.Render(ui);
            }
            UiAccessibilityElement Find(string name) => tree.CaptureSnapshot().Elements
                .Single(element => element.Node.Name == name && element.Node.Role == UiAccessibilityRole.MenuItem);
            UiAccessibilityResult Request(string name, UiAccessibilityAction action)
            {
                var item = Find(name);
                return tree.RequestAction(item.Node.Id, item.RuntimeId, action, wait: false);
            }
            fixture.Capture(Draw, Idle);
            fixture.Context.State.AdvanceTime(.3f);
            var start = fixture.Capture(Draw, Idle);
            var checkName = label + " " + support;
            var row = Find(checkName).Node.Bounds;
            var radio = Find("모든 폴더").Node.Bounds;
            var edgeX = (int)row.X + 1;
            var x = (int)(row.X + row.Width - 24);
            var y = (int)(row.Y + row.Height / 2);
            var radioInk = (colors.Tertiary ?? colors.TertiaryContainer ?? colors.SurfaceContainer).Rgba;
            // Select the inner face away from both text and the keyboard focus edge.
            check(row.Height >= 64 && !Find("임시 파일").Node.Enabled && Find("모든 폴더").Node.Selected == true &&
                Pixel(start, (int)(radio.X + radio.Width - 16), (int)(radio.Y + radio.Height / 2)) == radioInk,
                $"A long supporting label is measured and vibrant selection uses the tertiary face (dark={dark})");

            var hover = Idle with { MousePosition = new(row.X + row.Width / 2, row.Y + row.Height / 2) };
            fixture.Capture(Draw, hover);
            fixture.Context.State.AdvanceTime(.2f);
            var hovered = fixture.Capture(Draw, hover);
            check((interaction.Active & UiInteraction.Hover) != 0 && Pixel(hovered, edgeX, y) == Pixel(start, edgeX, y) &&
                Pixel(hovered, x, y) != Pixel(start, x, y),
                $"Hover feedback stays within the inset item face (dark={dark})");
            fixture.Capture(Draw, Idle);
            fixture.Context.State.AdvanceTime(.4f);
            fixture.Capture(Draw, Idle);
            Request("모든 폴더", UiAccessibilityAction.Focus);
            fixture.Capture(Draw, Idle);
            var toggle = Request(checkName, UiAccessibilityAction.Toggle);
            fixture.Capture(Draw, Idle);
            fixture.Context.State.AdvanceTime(.04f);
            var transition = fixture.Capture(Draw, Idle);
            fixture.Context.State.AdvanceTime(.6f);
            var settled = fixture.Capture(Draw, Idle);
            var middle = Pixel(transition, x, y);
            check(toggle == UiAccessibilityResult.Success && checkedValue.Value && expanded.Value &&
                Find(checkName).Node.ToggleState == UiAccessibilityToggleState.On && Find(checkName).Node.Bounds == row &&
                middle != Pixel(start, x, y) && middle != chosen.Rgba && Pixel(settled, x, y) == chosen.Rgba,
                $"A checkbox keeps the menu open as its selected color animates without moving the row (dark={dark}, colors={Pixel(start, x, y):X8}/{middle:X8}/{Pixel(settled, x, y):X8})");
            var leftCorner = (int)row.X + 9;
            var rightCorner = (int)(row.X + row.Width) - 10;
            var top = (int)row.Y + 6;
            check(Pixel(settled, leftCorner, top) != chosen.Rgba && Pixel(settled, rightCorner, top) == chosen.Rgba,
                $"The selected fill follows asymmetric rounded corners (dark={dark})");
            fixture.WriteCapturePng(Path.Combine(output, dark ? "menu-items-dark.png" : "menu-items-light.png"), settled);

            rtl = true;
            var mirrored = fixture.Capture(Draw, Idle);
            var mirroredRow = Find(checkName).Node.Bounds;
            check(Pixel(mirrored, (int)mirroredRow.X + 9, (int)mirroredRow.Y + 6) == chosen.Rgba &&
                Pixel(mirrored, (int)(mirroredRow.X + mirroredRow.Width) - 10, (int)mirroredRow.Y + 6) != chosen.Rgba,
                $"Selected corners mirror in RTL and retain the readable item bounds (dark={dark})");
            var choose = Request("내 문서", UiAccessibilityAction.Select);
            fixture.Capture(Draw, Idle);
            check(choose == UiAccessibilityResult.Success && selection.Value == "home" && !expanded.Value && !interaction.IsActive,
                $"Radio selection preserves menu dismissal and releases item interaction state (dark={dark})");
        }
        RunSlots(fixture, tree, output, check);
        RunExposedSlots(fixture, tree, output, check);
        RunExposedContent(fixture, tree, output, check);
        RunCustomExposedAnchor(fixture, tree, check);
        RunCustomExposedEditor(fixture, tree, check);
        CheckExposedKeyboardBack(fixture, tree, check);
        CheckItemSpacing(fixture, tree, check, fluent: false);
        CheckItemSpacing(fixture, tree, check, fluent: true);
        RunSelectedOutline(fixture, tree, output, check);
        RunThemeOutline(fixture, tree, check);
        RunAndroidStateColors(fixture, tree, check);
        CheckSelectedIconMotion(fixture, tree, output, check);
        RunEmbedded(fixture, tree, output, check);
        RunNestedPopups(fixture, tree, output, check);
        RunPopupMotion(fixture, tree, output, check);
        RunExposedReferenceRendering(output, check);
        RunPopupSurface(fixture, tree, output, check);
        RunDisabledExposedList(fixture, tree, check);
        RunDisabledOnlyMenus(fixture, tree, check);
        RunExposedFieldTypography(fixture, tree, check);
        RunTouchFeedback(fixture, tree, output, check);
        RunLocalizedMenuWidth(fixture, tree, output, check);
        RunAnimatedLocalizedMenuWidth(fixture, tree, output, check);
    }

    private static void RunTouchFeedback(PresentationReuseTests.Fixture fixture, UiAccessibilityTree tree,
        string output, Action<bool, string> check)
    {
        fixture.Context.SetDesign(Material3Theme.Light);
        foreach (var variant in new[] { "plain", "checkable", "exposed" })
        {
            const string name = "Touch option";
            var open = new UiState<bool>(true);
            var selected = new UiState<string?>(null);
            var toggled = new UiState<bool>(false);
            var activations = 0;
            var corners = new Material3CornerSize(20);
            var style = new Material3MenuItemOptions(Corners: new(corners, corners, corners, corners),
                SelectedCorners: new(corners, corners, corners, corners));
            var item = variant == "checkable"
                ? Material.CheckableDropdownMenuItem("touch", name, toggled.Binding, style)
                : Material.DropdownMenuItem("touch", name);
            using var menu = variant == "exposed"
                ? Material.ExposedDropdownMenuBox("Touch field", selected.Binding,
                    Material.ExposedDropdownMenu([new("touch", name)]), open.Binding, width: 200)
                : Material.DropdownMenuPopup("Touch menu", Material.OutlinedButton("Open touch menu", () => { }),
                    open.Binding, [item],
                    value => { if (value == "touch") activations++; });
            void Draw(UiImmediateContext ui)
            {
                ui.EnableRootViewportContentLayout(contentPadding: 16);
                ui.GetWindowDrawList().AddRectFilled(new(0, 0, Width, Height), ui.GetStyle().WindowBg, ui.WhiteTextureId);
                menu.Render(ui);
            }

            fixture.Capture(Draw, Idle);
            var rest = fixture.Capture(Draw, Idle, deltaTime: .5f);
            var row = tree.CaptureSnapshot().Elements.Single(element =>
                element.Node.Name == name && element.Node.Role is UiAccessibilityRole.MenuItem or UiAccessibilityRole.Option).Node.Bounds;
            // Sample the surface above the glyphs. A fully covered pixel in the final
            // letter of "Touch option" hides any ripple painted behind the label.
            var point = new UiVector2(row.X + row.Width - 18, row.Y + row.Height / 4);
            var touch = Idle with { MousePosition = point, IsTouchContact = true, LeftMouseDown = true };
            using (fixture.Build(Draw, touch with { LeftMousePressed = true })) { }
            using (var frame = fixture.Build(Draw, touch, deltaTime: .35f))
            {
                var waves = Material3RippleRenderingTests.PatternedWaves(frame);
                var pixels = fixture.Render(frame);
                var x = (int)point.X;
                var y = (int)point.Y;
                check(waves is [var wave] && wave[0].Rect.Width <= row.Width && wave[0].BorderThickness is > 0 and <= .5f &&
                    Math.Abs(wave[1].Rect.X + wave[0].Rect.X - point.X) < .1f,
                    $"Material {variant} menu starts exactly one patterned touch wave at the contact");
                check(Pixel(rest, x, y) != Pixel(pixels, x, y),
                    $"Material {variant} menu changes the contact at ({x}, {y}) from {Pixel(rest, x, y):X8} to {Pixel(pixels, x, y):X8}");
                check(Pixel(rest, (int)row.X + 1, (int)row.Y - 1) == Pixel(pixels, (int)row.X + 1, (int)row.Y - 1),
                    $"Material {variant} menu clips the patterned wave to its row");
                if (variant == "checkable")
                {
                    var edgeX = (int)row.X + 5;
                    var edgeY = (int)row.Y + 1;
                    check(Pixel(rest, edgeX, edgeY) == Pixel(pixels, edgeX, edgeY),
                        "The checkable menu's rounded corner also clips the patterned touch wave");
                }
                fixture.WriteCapturePng(Path.Combine(output, $"menu-touch-{variant}.png"), pixels);
            }
            using (var release = fixture.Build(Draw, touch with { LeftMouseDown = false, LeftMouseReleased = true }))
            {
                check(variant switch
                {
                    "checkable" => open.Value && toggled.Value && Material3RippleRenderingTests.PatternedWaves(release).Length == 1,
                    "exposed" => !open.Value && selected.Value == "touch",
                    _ => !open.Value && activations == 1
                }, $"Material {variant} menu uses its selection and dismissal policy after releasing a patterned touch");
            }
            if (variant == "checkable")
            {
                using var settled = fixture.Build(Draw, Idle, deltaTime: .9f);
                check(Material3RippleRenderingTests.PatternedWaves(settled).Length == 0 && open.Value && toggled.Value,
                    "A retained checkable menu stops drawing the touch wave after release");
            }
        }
    }

    private sealed class FixedMenuScale : IUiMenuPopupMotion
    {
        internal const float Scale = .94f;
        public UiMenuMotionSample Advance(double time, bool open) => new(Scale, 1, false);
    }

    private static void RunAnimatedLocalizedMenuWidth(PresentationReuseTests.Fixture fixture, UiAccessibilityTree tree,
        string output, Action<bool, string> check)
    {
        var textInk = Material3Theme.DarkColors.OnTertiary!.Value.Rgba;
        foreach (var (language, all, recent, trigger) in new[]
        {
            ("ko", "모든 파일", "최근 활동", "필터 옵션"), ("en", "All files", "Recent activity", "Filter options"),
            ("ja", "すべてのファイル", "最近のアクティビティ", "フィルターのオプション"), ("zh", "所有文件", "最近活动", "筛选选项")
        })
        foreach (var textScale in new[] { 1f, 1.035f, 1.25f, 1.5f, 2f })
        {
            var (naturalPixels, naturalRow) = Render(all, recent, trigger, 112, textScale);
            var (roomyPixels, roomyRow) = Render(all, recent, trigger, 420, textScale);
            var naturalInk = LabelPixels(naturalPixels, naturalRow);
            var roomyInk = LabelPixels(roomyPixels, roomyRow);
            var differentPixels = naturalInk.Count(pixel => !roomyInk.Contains(pixel)) +
                roomyInk.Count(pixel => !naturalInk.Contains(pixel));
            // Subpixel coverage can change a few edge pixels between the two composited surfaces.
            check(naturalInk.Count > 0 && differentPixels <= 3 &&
                MathF.Abs(naturalRow.Height - roomyRow.Height) < .1f,
                $"The localized label paints the same line at natural and roomy widths during menu scaling ({language}, text scale {textScale}: {differentPixels} differing pixels)");
            if (language == "ko" && textScale == 1.035f)
                fixture.WriteCapturePng(Path.Combine(output, "menu-korean-width-animated.png"), naturalPixels);
        }

        HashSet<(int X, int Y)> LabelPixels(byte[] pixels, UiRect row)
        {
            var result = new HashSet<(int, int)>();
            var left = (int)MathF.Ceiling(row.X + 44 * FixedMenuScale.Scale);
            var right = (int)MathF.Floor(row.X + row.Width - 8 * FixedMenuScale.Scale);
            for (var y = (int)MathF.Ceiling(row.Y); y < MathF.Floor(row.Y + row.Height); y++)
                for (var x = left; x < right; x++)
                    if (Pixel(pixels, x, y) == textInk)
                        result.Add((x, y));
            return result;
        }

        (byte[] Pixels, UiRect Row) Render(string all, string recent, string trigger, float minimumWidth, float textScale)
        {
            var expanded = new UiState<bool>(true);
            var selected = new UiState<string?>("recent");
            var group = new UiMenuRadioGroup("Files", selected.Binding);
            var choices = Material.DropdownMenuGroup("Files", new Material3MenuGroupOptions(Color: Material3MenuGroupColor.Vibrant),
                Material.SelectableDropdownMenuItem("all", all, group),
                Material.SelectableDropdownMenuItem("recent", recent, group) with
                { Slots = new(SelectedLeading: Material.Icon(Material3Symbol.Check, 20), Trailing: Material.Badge("3")) });
            using var menu = Material.DropdownMenuPopup(trigger, Material.Button(trigger, () => {}), expanded.Binding,
                choices, _ => {}, new UiMenuOptions(MinimumWidth: minimumWidth, MaximumWidth: 460, ItemHeight: 48, Padding: 8)
                { CreatePopupMotion = static (_, _) => new FixedMenuScale() });
            var pixels = fixture.Capture(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 12);
                ui.GetWindowDrawList().AddRectFilled(new(0, 0, Width, Height),
                    Material3Theme.Dark.Theme.WindowBg, ui.WhiteTextureId);
                menu.Render(ui);
            }, Idle, textSettings: UiTextSettings.Default with { Scale = textScale });
            var row = tree.CaptureSnapshot().Elements.Single(element =>
                element.Node.Role == UiAccessibilityRole.MenuItem && element.Node.Name == recent).Node.Bounds;
            return (pixels, row);
        }
    }

    private static void RunLocalizedMenuWidth(PresentationReuseTests.Fixture fixture, UiAccessibilityTree tree,
        string output, Action<bool, string> check)
    {
        fixture.Context.SetDesign(Material3Theme.Dark);
        var fonts = GalleryText.ConfigureFonts(new());
        fixture.Context.SetDirectTextSecondaryFontPath(fonts.DirectTextSecondaryFontPath);
        fixture.Context.SetTypographyFonts(fonts.Typography);
        foreach (var (language, label) in new[]
        {
            ("ko", "최근 활동"), ("en", "Recent activity"), ("ja", "最近のアクティビティ"), ("zh", "最近活动")
        })
        {
            var (regular, _) = Render(label, null, null);
            var (scrolled, _) = Render(label, 132, 280);
            check(regular.Height == 48 && scrolled.Height == 48,
                $"Localized label, selection check and badge fit one line with and without a scrollbar ({language}: {regular.Width:F3} x {regular.Height:F0}, {scrolled.Width:F3} x {scrolled.Height:F0})");
            var (enlarged, enlargedSurface) = Render(label, null, null, 2);
            var (roomy, _) = Render(label, null, 480, 2);
            check(enlarged.Height == roomy.Height && enlarged.Width == roomy.Width && enlargedSurface.Width <= Width,
                $"The default menu keeps the enlarged localized label and its slots at their natural size ({language}: {enlarged.Width} x {enlarged.Height}, expected {roomy.Width} x {roomy.Height})");
        }
        var (limited, surface) = Render("최근 활동", null, 120);
        check(limited.Height > 48 && surface.Width <= 120,
            "An explicit width limit still constrains the menu and allows its label to wrap");
        var (enlargedLimited, limitedSurface) = Render("最近のアクティビティ", null, 280, 2);
        var (enlargedNatural, _) = Render("最近のアクティビティ", null, null, 2);
        check(enlargedLimited.Height > enlargedNatural.Height && limitedSurface.Width == 280,
            "An explicit maximum still constrains the row when its text is enlarged");

        (UiRect Row, UiRect Surface) Render(string label, float? maximumHeight, float? maximumWidth, float textScale = 1)
        {
            var expanded = new UiState<bool>(true);
            var selected = new UiState<string?>("recent");
            var group = new UiMenuRadioGroup("Files", selected.Binding);
            List<UiMenuOption> rows =
            [
                Material.SelectableDropdownMenuItem("all", "모든 파일", group),
                Material.SelectableDropdownMenuItem("recent", label, group) with
                { Slots = new(SelectedLeading: Material.Icon(Material3Symbol.Check, 20), Trailing: Material.Badge("3")) }
            ];
            if (maximumHeight.HasValue)
                rows.AddRange(Enumerable.Range(0, 8).Select(i => Material.DropdownMenuItem($"extra-{i}", "More")));
            UiMenuOptions? options = maximumWidth.HasValue || maximumHeight.HasValue
                ? new UiMenuOptions(MinimumWidth: 112, MaximumWidth: maximumWidth, ItemHeight: 48, Padding: 8)
                    { MaximumHeight = maximumHeight }
                : null;
            using var menu = Material.DropdownMenuPopup("Filter options", Material.Button("Open", () => {}), expanded.Binding,
                Material.DropdownMenuGroup("Files", new Material3MenuGroupOptions(Color: Material3MenuGroupColor.Vibrant), rows.ToArray()),
                _ => {}, options);
            byte[] Capture() => fixture.Capture(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 12);
                ui.GetWindowDrawList().AddRectFilled(new(0, 0, Width, Height),
                    Material3Theme.Dark.Theme.WindowBg, ui.WhiteTextureId);
                menu.Render(ui);
            }, Idle, prefersReducedMotion: true, textSettings: UiTextSettings.Default with { Scale = textScale });
            Capture();
            var pixels = Capture();
            var elements = tree.CaptureSnapshot().Elements;
            var row = elements.Single(element => element.Node.Role == UiAccessibilityRole.MenuItem && element.Node.Name == label).Node.Bounds;
            var menuBox = elements.Single(element => element.Node.Role == UiAccessibilityRole.Menu).Node.Bounds;
            if (label == "최근 활동" && textScale == 1 && maximumWidth != 120)
                fixture.WriteCapturePng(Path.Combine(output, maximumHeight.HasValue ? "menu-korean-width-scroll.png" : "menu-korean-width.png"), pixels);
            return (row, menuBox);
        }
    }

    private static void RunDisabledExposedList(PresentationReuseTests.Fixture fixture, UiAccessibilityTree tree, Action<bool, string> check)
    {
        foreach (var dark in new[] { false, true })
        {
            var design = dark ? Material3Theme.Dark : Material3Theme.Light;
            var colors = dark ? Material3Theme.DarkColors : Material3Theme.LightColors;
            fixture.Context.SetDesign(design);
            var selected = new UiState<string?>(null);
            var expanded = new UiState<bool>(true);
            const string label = "다운로드한 보고서는 선택할 수 없습니다";
            using var menu = Material.ExposedDropdownMenuBox("Unavailable presets", selected.Binding,
                Material.ExposedDropdownMenu([new("downloads", label, false)]), expanded.Binding, width: 400);
            var pixels = fixture.Capture(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 12);
                ui.GetWindowDrawList().AddRectFilled(new(0, 0, Width, Height), design.Theme.WindowBg, ui.WhiteTextureId);
                menu.Render(ui);
            }, Idle, prefersReducedMotion: true);
            var row = tree.CaptureSnapshot().Elements.Single(entry =>
                entry.Node.Role == UiAccessibilityRole.Option && entry.Node.Name == label).Node;
            var surface = colors.SurfaceContainer.Rgba;
            var limit = ColorDistance(colors.OnSurface.Rgba, surface);
            var ink = 0;
            for (var y = (int)row.Bounds.Y + 8; y < (int)(row.Bounds.Y + row.Bounds.Height) - 8; y++)
                for (var x = (int)row.Bounds.X + 12; x < (int)(row.Bounds.X + row.Bounds.Width) - 12; x++)
                    ink = Math.Max(ink, ColorDistance(Pixel(pixels, x, y), surface));
            check(!row.Enabled && !row.Offscreen && ink > 0 && ink < limit / 2,
                $"The disabled-only exposed list paints readable muted Korean ink in its row (dark={dark}, ink={ink}/{limit})");
        }

        static int ColorDistance(uint first, uint second) =>
            Math.Abs((int)(first & 255) - (int)(second & 255)) +
            Math.Abs((int)((first >> 8) & 255) - (int)((second >> 8) & 255)) +
            Math.Abs((int)((first >> 16) & 255) - (int)((second >> 16) & 255));
    }

    private static void RunDisabledOnlyMenus(PresentationReuseTests.Fixture fixture, UiAccessibilityTree tree,
        Action<bool, string> check)
    {
        fixture.Context.SetDesign(Material3Theme.Light);
        const string label = "Unavailable download";
        foreach (var kind in new[] { "trigger", "standard", "popup", "exposed-read", "exposed-edit" })
        {
            var opened = new UiState<bool>(true);
            var selected = new UiState<string?>(null);
            var checkedValue = new UiState<bool>(true);
            var picked = 0;
            var name = "Disabled options " + kind;
            var options = new Material3MenuPopupOptions();
            UiMenuOption[] rows = [Material.CheckableDropdownMenuItem("downloaded", label, checkedValue.Binding, enabled: false)];
            var exposed = Material.ExposedDropdownMenu([new("downloaded", label, false)]);
            using var menu = kind switch
            {
                "trigger" => Material.DropdownMenu(name, rows, _ => picked++),
                "standard" => Material.DropdownMenu(name, Material.Text("Anchor"), opened.Binding, rows,
                    _ => picked++, options),
                "popup" => Material.DropdownMenuPopup(name, Material.Text("Anchor"), opened.Binding, rows,
                    options, _ => picked++),
                "exposed-read" => Material.ExposedDropdownMenuBox(name, selected.Binding, exposed, opened.Binding),
                _ => Material.ExposedDropdownMenuBox(name, new UiState<string>("").Binding, selected.Binding,
                    exposed, opened.Binding)
            };
            void Frame(UiInputState? input = null)
            {
                using var draw = fixture.Build(ui =>
                {
                    ui.EnableRootViewportContentLayout(contentPadding: 12);
                    menu.Render(ui);
                }, input ?? Idle, prefersReducedMotion: true);
            }
            UiAccessibilityNode FindRow() => tree.CaptureSnapshot().Elements
                .SingleOrDefault(e => e.Node.Name == label && e.Node.Role is UiAccessibilityRole.MenuItem or UiAccessibilityRole.Option).Node;

            Frame();
            if (kind == "trigger")
            {
                var trigger = tree.CaptureSnapshot().Elements.Single(e => e.Node.Name == name);
                if (tree.RequestAction(trigger.Node.Id, trigger.RuntimeId, UiAccessibilityAction.Expand, wait: false) != UiAccessibilityResult.Success)
                    throw new InvalidOperationException("Could not request expansion of the disabled-only trigger menu.");
                Frame();
            }
            Frame();
            var row = FindRow();
            var shown = row.Bounds.Width > 0 && !row.Enabled && !row.Offscreen;
            var center = new UiVector2(row.Bounds.X + row.Bounds.Width / 2, row.Bounds.Y + row.Bounds.Height / 2);
            Frame(Idle with { MousePosition = center, LeftMouseDown = true, LeftMousePressed = true });
            Frame(Idle with { MousePosition = center, LeftMouseReleased = true });
            var remained = FindRow().Bounds.Width > 0 && selected.Value is null && checkedValue.Value && picked == 0;
            var outside = new UiVector2(Width - 16, Height - 16);
            Frame(Idle with { MousePosition = outside, LeftMouseDown = true, LeftMousePressed = true });
            Frame(Idle with { MousePosition = outside, LeftMouseReleased = true });
            Frame();
            var dismissed = FindRow().Bounds.Width == 0 && (kind == "trigger" || !opened.Value);
            check(shown && remained && dismissed,
                $"Android disabled menu behavior {kind} visible={shown} preserved={remained} dismissed={dismissed}");
        }
    }

    private static void RunExposedFieldTypography(PresentationReuseTests.Fixture fixture, UiAccessibilityTree tree,
        Action<bool, string> check)
    {
        fixture.Context.SetDesign(Material3Theme.Light);
        var theme = new Material3ThemeOptions(Typography:
            [new(Material3TextStyle.BodyLarge, new(FontSize: 32, LineHeight: 56))]);
        foreach (var outlined in new[] { false, true })
        {
            (float FieldHeight, float FirstGlyphWidth) Observe(bool scoped)
            {
                var label = $"Exposed editor {outlined}/{scoped}";
                var text = new UiState<string>("WWW");
                var selection = new UiState<string?>(null);
                var field = Material.ExposedDropdownMenuBox(label, text.Binding, selection.Binding,
                    Material.ExposedDropdownMenu([new("one", "One")]), new UiState<bool>(false).Binding,
                    outlined: outlined);
                using var root = scoped ? Material.MaterialTheme(field, theme) : field;
                using var draw = fixture.Build(ui =>
                {
                    ui.EnableRootViewportContentLayout(contentPadding: 12);
                    root.Render(ui);
                }, Idle, prefersReducedMotion: true);
                var elements = tree.CaptureSnapshot().Elements.Where(e => e.Node.Name == label).ToArray();
                var fieldBounds = elements.Single(e => e.Node.Role == UiAccessibilityRole.ComboBox).Node.Bounds;
                var editor = elements.Single(e => e.Node.Role == UiAccessibilityRole.Edit).Node;
                var layout = editor.TextLayout ?? throw new InvalidOperationException("The exposed editor has no published text geometry.");
                return (fieldBounds.Height, layout.GetCharacterExtents(0).Width);
            }
            var baseline = Observe(false);
            var scoped = Observe(true);
            check(baseline.FieldHeight == (outlined ? 64 : 56) && scoped.FieldHeight >= baseline.FieldHeight + 8 &&
                scoped.FirstGlyphWidth > baseline.FirstGlyphWidth * 1.7f,
                $"Exposed menu field uses scoped typography for layout and caret geometry (outlined={outlined}, {baseline} -> {scoped})");
        }
    }

    private static void RunNestedPopups(PresentationReuseTests.Fixture fixture, UiAccessibilityTree tree,
        string output, Action<bool, string> check)
    {
        fixture.Context.SetDesign(Material3Theme.Light);
        var parentOpen = new UiState<bool>(false);
        var childOpen = new UiState<bool>(false);
        var selection = string.Empty;
        var previewCount = 0;
        var placement = new UiPopupPositioning { Position = UiPopupPosition.AfterTop };
        var panel = Fluent.Popover("Inspect preview", Fluent.Button("Refresh preview", () => previewCount++),
            options: new(Width: 170, Positioning: placement));
        using var menu = Material.DropdownMenuPopup("Parent picker",
            Material.Button("Show parent picker", () => parentOpen.Value = !parentOpen.Value), parentOpen.Binding,
            Material.DropdownMenuGroup("Picker controls",
                UiMenuOption.Embedded("secondary", "Secondary picker controls", Material.DropdownMenuPopup("Secondary picker",
                    Material.Button("Show secondary picker", () => childOpen.Value = !childOpen.Value), childOpen.Binding,
                    [Material.DropdownMenuItem("name", "Order by name")], value => selection = value,
                    new UiMenuOptions(140, 48, 8) { ReducedMotion = true, Positioning = placement })),
                UiMenuOption.Embedded("preview", "Preview details", panel),
                Material.DropdownMenuItem("reset", "Reset filters")), _ => { },
            new UiMenuOptions(200, 48, 8) { ReducedMotion = true });

        byte[] Frame(UiInputState? input = null) => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            menu.Render(ui);
        }, input ?? Idle);
        UiAccessibilityElement Find(string name, UiAccessibilityRole role) => tree.CaptureSnapshot().Elements
            .Single(item => item.Node.Name == name && item.Node.Role == role);
        void Action(string name, UiAccessibilityRole role, UiAccessibilityAction action)
        {
            var item = Find(name, role);
            if (tree.RequestAction(item.Node.Id, item.RuntimeId, action, wait: false) != UiAccessibilityResult.Success)
                throw new InvalidOperationException($"Popup action failed: {name} {action}.");
            Frame();
        }
        void Key(UiKey key) => Frame(Idle with { KeyEvents = [new(key, true, KeyModifiers.None)] });
        void Click(UiVector2 position)
        {
            Frame(Idle with { MousePosition = position, LeftMousePressed = true, LeftMouseDown = true });
            Frame(Idle with { MousePosition = position, LeftMouseReleased = true });
        }

        Frame();
        Action("Show parent picker", UiAccessibilityRole.Button, UiAccessibilityAction.Invoke);
        Action("Show secondary picker", UiAccessibilityRole.Button, UiAccessibilityAction.Focus);
        Key(UiKey.Enter);
        check(parentOpen.Value && childOpen.Value && Find("Secondary picker", UiAccessibilityRole.Menu).Node.Bounds.X >
            Find("Parent picker", UiAccessibilityRole.Menu).Node.Bounds.X,
            "An embedded menu opens beside its trigger and the parent menu stays active");
        fixture.WriteCapturePng(Path.Combine(output, "menu-with-nested-popup.png"), Frame());
        Key(UiKey.Escape);
        Frame();
        check(parentOpen.Value && !childOpen.Value && Find("Show secondary picker", UiAccessibilityRole.Button).Node.Focused,
            "Escape closes the embedded menu first and restores its trigger inside the parent");
        Key(UiKey.Enter);
        var choice = Find("Order by name", UiAccessibilityRole.MenuItem).Node.Bounds;
        Click(new(choice.X + choice.Width / 2, choice.Y + choice.Height / 2));
        check(selection == "name" && parentOpen.Value && !childOpen.Value,
            "Clicking an item outside the parent bounds acts on the embedded menu and leaves the parent open");

        Action("Inspect preview", UiAccessibilityRole.Button, UiAccessibilityAction.Invoke);
        var preview = Find("Refresh preview", UiAccessibilityRole.Button).Node.Bounds;
        Click(new(preview.X + preview.Width / 2, preview.Y + preview.Height / 2));
        check(previewCount == 1 && parentOpen.Value && panel.IsOpen,
            "A popover opened from menu content receives a click in its separate surface");
        Key(UiKey.Escape);
        Frame();
        check(parentOpen.Value && !panel.IsOpen && Find("Inspect preview", UiAccessibilityRole.Button).Node.Focused,
            "Escape dismisses the embedded popover and restores focus without dismissing the parent");
        Action("Show secondary picker", UiAccessibilityRole.Button, UiAccessibilityAction.Invoke);
        Click(new(520, 470));
        check(!parentOpen.Value && !childOpen.Value, "Clicking outside the menu hierarchy closes both menus");
    }

    private static void RunPopupSurface(PresentationReuseTests.Fixture fixture, UiAccessibilityTree tree,
        string output, Action<bool, string> check)
    {
        fixture.Context.SetDesign(Material3Theme.Light);
        var colors = Material3Theme.LightColors;
        var canvas = Material3Theme.Light.Theme.WindowBg;
        var fill = new UiColor(101, 133, 173);
        var stroke = new UiColor(147, 72, 102);
        const string label = "Custom menu outline";
        var open = new UiState<bool>(true);
        var activations = 0;
        var polygon = Material3SurfacePolygon.FromVertices([new(0, .5f), new(.2f, 0), new(1, 0), new(1, 1), new(0, 1)]);
        var options = new UiMenuOptions(168, 48, 8) { ReducedMotion = true };
        using var shaped = Material.DropdownMenuPopup(label, Material.Button("Show commands", () => open.Value = true),
            open.Binding, [Material.DropdownMenuItem("save", "Save")], _ => activations++,
            options, new(ContainerColor: fill, ShadowElevation: 0, Border: new(2, stroke), Polygon: polygon));
        var defaultOpen = new UiState<bool>(true);
        var tonalOpen = new UiState<bool>(true);
        var plainOpen = new UiState<bool>(true);
        using var defaultMenu = Material.DropdownMenuPopup(label, Material.Button("Show commands", () => defaultOpen.Value = true),
            defaultOpen.Binding, [Material.DropdownMenuItem("save", "Save")], _ => { }, options);
        using var tonalMenu = Material.DropdownMenuPopup(label, Material.Button("Show commands", () => tonalOpen.Value = true),
            tonalOpen.Binding, [Material.DropdownMenuItem("save", "Save")], _ => { }, options,
            new(ContainerColor: colors.Surface, TonalElevation: 6, ShadowElevation: 0));
        using var plainMenu = Material.DropdownMenuPopup(label, Material.Button("Show commands", () => plainOpen.Value = true),
            plainOpen.Binding, [Material.DropdownMenuItem("save", "Save")], _ => { }, options,
            new(ContainerColor: colors.Surface, ShadowElevation: 0));
        byte[] Capture(UiWidget widget, UiInputState? input = null) => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 24);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, Width, Height), canvas, ui.WhiteTextureId);
            widget.Render(ui);
        }, input ?? Idle, prefersReducedMotion: true);
        UiRect Bounds(UiAccessibilityRole role) => tree.CaptureSnapshot().Elements.Single(item => item.Node.Role == role).Node.Bounds;
        var frame = Capture(shaped);
        var bounds = Bounds(UiAccessibilityRole.Menu);
        var x = (int)bounds.X;
        var y = (int)bounds.Y;
        var right = (int)(bounds.X + bounds.Width);
        var center = (x + right) / 2;
        check(Pixel(frame, x + 3, y + 4) == canvas.Rgba && Pixel(frame, center, y + 1) == stroke.Rgba &&
            Pixel(frame, right - 8, y + 5) == fill.Rgba,
            $"Material menu paints a custom polygon, outline and container color ({Pixel(frame, x + 3, y + 4):x8}, {Pixel(frame, center, y + 1):x8}, {Pixel(frame, right - 8, y + 5):x8})");
        fixture.WriteCapturePng(Path.Combine(output, "menu-custom-surface.png"), frame);
        Capture(shaped, Idle with { MousePosition = new(x + 3, y + 4), LeftMousePressed = true, LeftMouseDown = true });
        check(!open.Value && activations == 0, "A clipped corner inside a menu's rectangular extent dismisses without selecting a row");
        var defaultPixels = Capture(defaultMenu);
        var plainPixels = Capture(plainMenu);
        var tonalPixels = Capture(tonalMenu);
        check(Pixel(defaultPixels, right - 8, y + 5) == colors.SurfaceContainer.Rgba &&
            Pixel(defaultPixels, right, y + 26) != canvas.Rgba && Pixel(plainPixels, right, y + 26) == canvas.Rgba,
            $"The default Material menu uses SurfaceContainer and casts a soft outside shadow ({Pixel(defaultPixels, right - 8, y + 5):x8}, {Pixel(defaultPixels, right, y + 26):x8}, {Pixel(plainPixels, right, y + 26):x8})");
        check(Pixel(plainPixels, right - 8, y + 5) == colors.Surface.Rgba &&
            Pixel(tonalPixels, right - 8, y + 5) != colors.Surface.Rgba,
            "The menu tints the theme surface as tonal elevation increases");

        var value = new UiState<string?>(null);
        var text = new UiState<string>("");
        var exposedOpen = new UiState<bool>(true);
        using var exposed = Material.ExposedDropdownMenuBox("Filter files", text.Binding, value.Binding,
            Material.ExposedDropdownMenu([new("all", "All files"), new("saved", "Saved files")],
                new Material3MenuSurfaceOptions(ContainerColor: fill, ShadowElevation: 0,
                    Corners: new(TopStart: new(Radius: 22), TopEnd: new(Radius: 4)), Border: new(2, stroke)) { CutCorners = true }),
            expanded: exposedOpen.Binding, width: 220);
        frame = Capture(exposed);
        var list = Bounds(UiAccessibilityRole.ListBox);
        check(list.Width == 220 && Pixel(frame, (int)list.X + 3, (int)list.Y + 3) == canvas.Rgba &&
            Pixel(frame, (int)(list.X + list.Width / 2), (int)list.Y + 1) == stroke.Rgba,
            "The editable exposed dropdown applies its custom outline and preserves its anchor width");
        var cut = new UiVector2(list.X + 10, list.Y + 7);
        check(Pixel(frame, (int)cut.X, (int)cut.Y) == canvas.Rgba &&
            Pixel(frame, (int)list.X + 20, (int)list.Y + 7) == fill.Rgba,
            "The exposed menu fill follows the diagonal of its cut corner");
        Capture(exposed, Idle with { MousePosition = cut, LeftMousePressed = true, LeftMouseDown = true });
        check(!exposedOpen.Value && value.Value is null, "A press on the cut corner dismisses the exposed menu");
        fixture.WriteCapturePng(Path.Combine(output, "menu-exposed-surface.png"), frame);
    }

    private static void RunPopupMotion(PresentationReuseTests.Fixture fixture, UiAccessibilityTree tree,
        string output, Action<bool, string> check)
    {
        fixture.Context.SetDesign(Material3Theme.Light);
        var open = new UiState<bool>(false);
        var anchor = new UiRect(110, 100, 60, 36);
        check(UiMenuPopupMotionState.ResolveOrigin(anchor, new(80, 40, 120, 50)) == new System.Numerics.Vector2(140, 90) &&
            UiMenuPopupMotionState.ResolveOrigin(anchor, new(10, 80, 90, 70)) == new System.Numerics.Vector2(100, 118) &&
            UiMenuPopupMotionState.ResolveOrigin(anchor, new(176, 80, 90, 70)) == new System.Numerics.Vector2(176, 118),
            "Menu origin follows the facing edge for above, left and right placements and centers on the overlap");
        const string name = "Menu motion";
        using var menu = Material.DropdownMenuPopup(name, Material.Button("Show animation", () => open.Value = !open.Value),
            open.Binding, [Material.DropdownMenuItem("preview", "Preview document")], _ => { }, new UiMenuOptions(190, 48, 8));
        var backgroundClicks = 0;
        using var backgroundAction = Material.Button("Behind menu", () => backgroundClicks++);
        UiRect? capturedBounds = null;
        byte[] Frame(UiInputState? input = null, bool reduceMotion = false) => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, Width, Height), Material3Theme.Light.Theme.WindowBg, ui.WhiteTextureId);
            menu.Render(ui);
            backgroundAction.Render(ui);
        }, input ?? Idle, observeTextureUploads: updates =>
        {
            foreach (var update in updates)
                if (update.PaintGroup is { Content: var group })
                    capturedBounds = group.Bounds;
        }, prefersReducedMotion: reduceMotion);
        UiAccessibilityNode? FindMenu() => tree.CaptureSnapshot().Elements.Where(item => item.Node.Role == UiAccessibilityRole.Menu && item.Node.Name == name)
            .Select(item => (UiAccessibilityNode?)item.Node).SingleOrDefault();

        var closedPixels = Frame();
        open.Value = true;
        var firstPixels = Frame();
        var first = FindMenu()!.Value.Bounds;
        var rising = Frame();
        var middle = FindMenu()!.Value.Bounds;
        fixture.Context.State.AdvanceTime(.45f);
        var expanded = Frame();
        var final = FindMenu()!.Value.Bounds;
        check(capturedBounds is { } pixels && pixels.X == MathF.Floor(pixels.X) && pixels.Y == MathF.Floor(pixels.Y) &&
            pixels.Width == MathF.Ceiling(pixels.Width) && pixels.Height == MathF.Ceiling(pixels.Height) &&
            pixels.Width > final.Width && pixels.Height > final.Height,
            $"The menu and its shadow share a pixel-aligned capture at rest ({capturedBounds})");
        var x = (int)(final.X + final.Width * .85f);
        var y = (int)(final.Y + final.Height * .38f);
        var background = Pixel(closedPixels, x, y);
        var finishedColor = Pixel(expanded, x, y);
        check(MathF.Abs(first.Y - final.Y) < 1 && MathF.Abs(first.Width / final.Width - .8f) < .02f && middle.Width > first.Width,
            "Material menu grows from 80% around the edge nearest its trigger with transformed accessibility bounds");
        check(background != finishedColor && Pixel(firstPixels, x, y) == background && Pixel(rising, x, y) != background &&
            Pixel(rising, x, y) != finishedColor,
            "Vulkan menu paint fades independently of its opening scale");
        var shadowX = (int)(final.X + final.Width);
        check(Pixel(expanded, shadowX, y) != Pixel(closedPixels, shadowX, y),
            "Material popup animation retains the shadow beyond the menu's layout rectangle");
        fixture.WriteCapturePng(Path.Combine(output, "menu-opening-spring.png"), rising);

        open.Value = false;
        Frame();
        var closing = Frame();
        check(FindMenu() is null && Pixel(closing, x, y) != background && Pixel(closing, x, y) != finishedColor,
            "The menu fades after dismissal while its interactive accessibility tree is gone");
        fixture.WriteCapturePng(Path.Combine(output, "menu-closing-spring.png"), closing);

        open.Value = true;
        Frame();
        var reopened = FindMenu()!.Value.Bounds;
        check(reopened.Width > first.Width + 2 && reopened.Width <= final.Width + 2,
            "Reopening a fading menu continues from the current spring position");
        fixture.Context.State.AdvanceTime(.45f);
        Frame();
        open.Value = false;
        Frame();
        var action = tree.CaptureSnapshot().Elements.Single(item => item.Node.Name == "Behind menu").Node.Bounds;
        var point = new UiVector2(action.X + action.Width / 2, action.Y + action.Height / 2);
        var duringClick = Frame(Idle with { MousePosition = point, LeftMousePressed = true, LeftMouseDown = true });
        Frame(Idle with { MousePosition = point, LeftMouseReleased = true });
        check(backgroundClicks == 1 && Pixel(duringClick, x, y) != background,
            "The closing paint does not intercept a pointer click behind the popup");
        fixture.Context.State.AdvanceTime(.45f);
        var settledBackground = Pixel(Frame(), x, y);
        check(FindMenu() is null && settledBackground == background,
            $"The closing menu releases its frozen paint after settling ({settledBackground:x8} / {background:x8})");

        open.Value = true;
        var withoutMotion = Frame(reduceMotion: true);
        check(FindMenu()!.Value.Bounds == final && Pixel(withoutMotion, x, y) == finishedColor,
            "Host reduced-motion preference displays the final popup on the first frame");
        open.Value = false;
        check(Pixel(Frame(reduceMotion: true), x, y) == background && FindMenu() is null,
            "Host reduced-motion preference removes the popup immediately");
    }

    private static void RunExposedReferenceRendering(string output, Action<bool, string> check)
    {
        const int width = 400, height = 800;
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Light);
        var white = new UiColor(255, 255, 255);
        // Match the density, anchor width, and rows of the Android 16 reference capture.
        foreach (var outlined in new[] { true, false })
        foreach (var editable in new[] { false, true })
        {
            var expanded = new UiState<bool>(false);
            var selected = new UiState<string?>(null);
            var text = new UiState<string>(string.Empty);
            var choices = Material.ExposedDropdownMenu([new("one", "Option 1"), new("two", "Option 2"), new("three", "Option 3")]);
            using var menu = editable
                ? Material.ExposedDropdownMenuBox("Menu anchor", text.Binding, selected.Binding, choices, expanded.Binding, 144, outlined)
                : Material.ExposedDropdownMenuBox("Menu anchor", selected.Binding, choices, expanded.Binding, 144, outlined);
            var name = $"{(outlined ? "outlined" : "filled")}-{(editable ? "editable" : "readonly")}";
            byte[] Frame(float seconds) => fixture.Capture(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 0);
                ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, height), white, ui.WhiteTextureId);
                ui.SetCursorScreenPos(outlined ? new(252, 736) : new(80, 160));
                menu.Render(ui);
            }, Idle, deltaTime: seconds);
            UiRect? MenuBounds() => tree.CaptureSnapshot().Elements.Where(item => item.Node.Role == UiAccessibilityRole.ListBox && !item.Node.Offscreen)
                .Select(item => (UiRect?)item.Node.Bounds).SingleOrDefault();
            void Save(string frame, byte[] pixels) => fixture.WriteCapturePng(Path.Combine(output, $"exposed-{name}-{frame}.png"), pixels);
            var hidden = Frame(1f / 60);
            expanded.Value = true;
            Frame(1f / 60);
            var first = MenuBounds()!.Value;
            var entering = Frame(.05f);
            var middle = MenuBounds()!.Value;
            Save("opening-50", entering);
            var settled = Frame(.4f);
            var final = MenuBounds()!.Value;
            Save("settled", settled);
            expanded.Value = false;
            Frame(1f / 60);
            var leaving = Frame(.05f);
            Save("closing-50", leaving);
            var closed = Frame(.4f);
            var x = (int)(final.X + final.Width * .8f);
            var y = (int)(final.Y + final.Height / 2);
            uint Sample(byte[] pixels, int cx, int cy) => BinaryPrimitives.ReadUInt32LittleEndian(pixels.AsSpan((cy * width + cx) * 4, 4));
            var background = Sample(hidden, x, y);
            var openPaint = Sample(settled, x, y);
            var expected = outlined ? new UiRect(252, 576, 144, 160) : new UiRect(80, 216, 144, 160);
            var firstNearEdge = outlined ? first.Y + first.Height : first.Y;
            var finalNearEdge = outlined ? final.Y + final.Height : final.Y;
            check(final == expected, $"The {name} exposed menu matches the Android reference bounds ({final})");
            check(MathF.Abs(first.Width / final.Width - .8f) < .02f && middle.Width > first.Width && middle.Width < final.Width &&
                MathF.Abs(firstNearEdge - finalNearEdge) < .1f,
                $"The {name} exposed menu starts at 80% and keeps the edge next to the field anchored");
            check(Sample(entering, x, y) != background && Sample(entering, x, y) != openPaint &&
                Sample(leaving, x, y) != background && Sample(leaving, x, y) != openPaint && Sample(closed, x, y) == background && MenuBounds() is null,
                $"The {name} exposed menu fades on opening and closing while releasing its inaccessible exit surface");
            check(Sample(settled, (int)final.X - 1, y) != white.Rgba,
                $"The {name} exposed menu preserves its shadow beyond the left edge");
        }
    }

    private static void RunEmbedded(PresentationReuseTests.Fixture fixture, UiAccessibilityTree tree,
        string output, Action<bool, string> check)
    {
        fixture.Context.SetDesign(Material3Theme.Light);
        var open = new UiState<bool>(false);
        var previews = 0;
        var refreshes = 0;
        var invoked = 0;
        using var menu = Material.DropdownMenuPopup("Group menu", Material.Button("Open group", () => open.Value = !open.Value),
            open.Binding, Material.DropdownMenuGroup("Operations",
                UiMenuOption.Embedded("controls", "Preview controls", Dux.Column(new UiFlexOptions(Spacing: 4),
                    Material.FilledTonalButton("Update preview", () => previews++),
                    Material.FilledTonalButton("Refresh results", () => refreshes++))),
                UiMenuOption.Embedded("disabled", "Unavailable controls",
                    Material.Button("Disabled action", () => invoked++), enabled: false),
                Material.DropdownMenuItem("command", "Save results")), _ => invoked++);
        using var after = Material.Button("After menu", () => { });
        void Draw(UiImmediateContext ui)
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            menu.Render(ui);
            after.Render(ui);
        }
        UiAccessibilityElement Find(string name, UiAccessibilityRole role) => tree.CaptureSnapshot().Elements
            .Single(item => item.Node.Name == name && item.Node.Role == role);
        byte[] Key(UiKey key, KeyModifiers modifiers = KeyModifiers.None)
            => fixture.Capture(Draw, Idle with { KeyEvents = [new(key, true, modifiers)], Modifiers = modifiers });
        void Act(string name, UiAccessibilityRole role, UiAccessibilityAction action)
        {
            var target = Find(name, role);
            tree.RequestAction(target.Node.Id, target.RuntimeId, action, wait: false);
            fixture.Capture(Draw, Idle);
        }

        fixture.Capture(Draw, Idle);
        open.Value = true;
        fixture.Capture(Draw, Idle);
        fixture.Context.State.AdvanceTime(.3f);
        fixture.Capture(Draw, Idle);
        var parent = Find("Preview controls", UiAccessibilityRole.Group).Node;
        var preview = Find("Update preview", UiAccessibilityRole.Button).Node;
        check(parent.ParentId == Find("Operations", UiAccessibilityRole.Group).Node.Id &&
            preview.ParentId == parent.Id && preview.Enabled && !Find("Disabled action", UiAccessibilityRole.Button).Node.Enabled,
            "Interactive menu content keeps its native Button roles under the group and honors disabled state");

        fixture.WriteCapturePng(Path.Combine(output, "menu-interactive-content.png"), Key(UiKey.Tab));
        check(open.Value && Find("Update preview", UiAccessibilityRole.Button).Node.Focused,
            "Tab moves from the menu to its first embedded control while keeping it open");
        Key(UiKey.Enter);
        check(previews == 1 && invoked == 0 && open.Value, "Enter activates the embedded button without invoking a menu command");
        Key(UiKey.Tab);
        check(Find("Refresh results", UiAccessibilityRole.Button).Node.Focused && open.Value,
            "Tab visits the next enabled embedded control");
        Key(UiKey.Tab, KeyModifiers.Shift);
        check(Find("Update preview", UiAccessibilityRole.Button).Node.Focused && open.Value,
            "Shift+Tab visits the previous embedded control");

        var refresh = Find("Refresh results", UiAccessibilityRole.Button).Node.Bounds;
        var pointer = new UiVector2(refresh.X + refresh.Width * .5f, refresh.Y + refresh.Height * .5f);
        fixture.Capture(Draw, Idle with { MousePosition = pointer, LeftMouseDown = true, LeftMousePressed = true });
        fixture.Capture(Draw, Idle with { MousePosition = pointer, LeftMouseReleased = true });
        Act("Update preview", UiAccessibilityRole.Button, UiAccessibilityAction.Invoke);
        check(previews == 2 && refreshes == 1 && invoked == 0 && open.Value,
            "Pointer and accessibility activation of embedded widgets keep the menu and command state intact");
        Act("Refresh results", UiAccessibilityRole.Button, UiAccessibilityAction.Focus);
        Key(UiKey.Tab);
        fixture.Capture(Draw, Idle);
        check(!open.Value && Find("After menu", UiAccessibilityRole.Button).Node.Focused,
            "Tab past the last enabled embedded control closes the menu and visits the next outside control");

        Act("Open group", UiAccessibilityRole.Button, UiAccessibilityAction.Focus);
        Key(UiKey.Enter);
        Key(UiKey.Tab);
        Key(UiKey.Escape);
        fixture.Capture(Draw, Idle);
        check(!open.Value && Find("Open group", UiAccessibilityRole.Button).Node.Focused,
            "Escape from a focused embedded control closes the menu and restores its trigger");
    }

    private static void RunExposedSlots(PresentationReuseTests.Fixture fixture, UiAccessibilityTree tree,
        string output, Action<bool, string> check)
    {
        fixture.Context.SetDesign(Material3Theme.Light);
        const string name = "자료 검색";
        const string archive = "공유한 예전 보고서와 프로젝트 문서";
        var query = new UiState<string>("");
        var selected = new UiState<string>("");
        var expanded = new UiState<bool>(true);
        var leading = new Ink(new(18, 18), new(21, 110, 70));
        var selectedLeading = new Ink(new(24, 18), new(31, 118, 160));
        var supporting = new Ink(new(92, 18), new(81, 70, 130));
        var badge = new Ink(new(36, 18), new(174, 77, 49));
        var draft = new Ink(new(22, 18), new(43, 87, 160));
        var selectedFace = new UiColor(214, 226, 246);
        var selectedLabel = new UiColor(49, 17, 29);
        Material3ExposedMenuItem[] items =
        [
            new("archive", archive)
            {
                Slots = new(Material.Text(archive), supporting, leading, selectedLeading, badge),
                Options = new(Selected: new(Container: selectedFace, Text: selectedLabel), ReducedMotion: true)
            },
            new("draft", "작성 중인 자료") { Slots = new(Trailing: draft) }
        ];
        using var menu = Material.ExposedDropdownMenuBox(name, items, selected.Binding, query.Binding,
            expanded.Binding, width: 200, matchAnchorWidth: false);
        var rtl = false;
        byte[] Frame() => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 16);
            using var direction = ui.BeginFluentProvider(null, direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.Inherit);
            menu.Render(ui);
        }, Idle, prefersReducedMotion: true);
        UiAccessibilityElement Find(string label, UiAccessibilityRole role) => tree.CaptureSnapshot().Elements.Single(item =>
            item.Node.Name == label && item.Node.Role == role);
        bool Painted(byte[] pixels, Ink widget) => widget.Bounds.Width > 0 && widget.Bounds.Height > 0 &&
            Pixel(pixels, (int)(widget.Bounds.X + widget.Bounds.Width * .5f), (int)(widget.Bounds.Y + widget.Bounds.Height * .5f)) == widget.Color.Rgba;

        var normal = Frame();
        var before = Find(archive, UiAccessibilityRole.Option);
        var list = Find(name, UiAccessibilityRole.ListBox).Node.Bounds;
        check(list.Width > 200 && Painted(normal, leading) && Painted(normal, supporting) && Painted(normal, badge)
            && leading.Bounds.X < badge.Bounds.X && supporting.Bounds.Y > before.Node.Bounds.Y + 12,
            "An exposed list measures a Korean label and its owned leading, supporting and trailing slots");
        query.Value = "작성";
        Frame();
        var hidden = Find(archive, UiAccessibilityRole.Option);
        check(hidden.Node.Offscreen && hidden.RuntimeId == before.RuntimeId && !leading.IsDisposed && !badge.IsDisposed,
            "Filtering out an option retains its identity and keeps its slot widgets alive");
        query.Value = "보고서";
        var filtered = Frame();
        var restored = Find(archive, UiAccessibilityRole.Option);
        check(!restored.Node.Offscreen && restored.RuntimeId == before.RuntimeId && Painted(filtered, leading) &&
            Painted(filtered, badge) && Find("작성 중인 자료", UiAccessibilityRole.Option).Node.Offscreen,
            "Filtering by canonical text restores the same row and slot widgets");
        tree.RequestAction(restored.Node.Id, restored.RuntimeId, UiAccessibilityAction.Select, wait: false);
        Frame();
        check(!expanded.Value && selected.Value == "archive" && query.Value == archive,
            "Selecting a custom option updates the value and editor with the canonical text");
        expanded.Value = true;
        var chosen = Frame();
        var row = Find(archive, UiAccessibilityRole.Option).Node;
        var facePixel = Pixel(chosen, (int)(row.Bounds.X + row.Bounds.Width - 10), (int)(row.Bounds.Y + 9));
        bool FocusTintMatches(int shift) => Math.Abs((byte)(facePixel >> shift) -
            (.9f * (byte)(selectedFace.Rgba >> shift) + .1f * (byte)(selectedLabel.Rgba >> shift))) <= 1;
        check(row.Selected == true && Painted(chosen, selectedLeading) && Painted(chosen, badge) &&
            (facePixel == selectedFace.Rgba || FocusTintMatches(0) && FocusTintMatches(8) && FocusTintMatches(16)),
            "The selected exposed row uses its selected slot and Material item surface");
        rtl = true;
        var mirrored = Frame();
        check(Painted(mirrored, selectedLeading) && Painted(mirrored, badge) && selectedLeading.Bounds.X > badge.Bounds.X,
            "Exposed item slots follow the logical direction when the field switches to RTL");
        fixture.WriteCapturePng(Path.Combine(output, "menu-exposed-slots.png"), chosen);
        menu.Dispose();
        check(leading.IsDisposed && selectedLeading.IsDisposed && supporting.IsDisposed && badge.IsDisposed && draft.IsDisposed,
            "Disposing the exposed field retires its visible and filtered slot widgets");
    }

    private static void RunCustomExposedEditor(PresentationReuseTests.Fixture fixture, UiAccessibilityTree tree,
        Action<bool, string> check)
    {
        var text = new UiState<string>("");
        var selected = new UiState<string?>(null);
        var open = new UiState<bool>(true);
        var ime = new SingleLineImeTests.Handler { SuppliesCommittedText = false };
        fixture.Context.SetImeHandler(ime);
        using var widget = Material.ExposedDropdownMenuBox("Folder choices",
            Dux.Row(new UiFlexOptions(Spacing: 8), Material.OutlinedTextField("Search folders", text.Binding),
                Material.OutlinedButton("Show folder choices", () => open.Value = !open.Value)),
            open.Binding, selected.Binding,
            Material.ExposedDropdownMenu([new("all", "All folders"), new("recent", "Recent folders")]),
            editableAnchor: true);
        void Frame(UiInputState? input = null, bool screenReader = false) => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            widget.Render(ui);
        }, input ?? Idle, prefersReducedMotion: true, screenReaderEnabled: screenReader);
        UiAccessibilityElement Find(string name, UiAccessibilityRole role) => tree.CaptureSnapshot().Elements.Single(
            item => item.Node.Name == name && item.Node.Role == role);
        UiAccessibilityElement Editor() => Find("Search folders", UiAccessibilityRole.Edit);
        void Key(UiKey key) => Frame(Idle with { KeyEvents = [new(key, true, KeyModifiers.None)] });
        void Character(char character) => Frame(Idle with { CharEvents = [new(character)] });
        void Click(UiVector2 point, bool screenReader = false)
        {
            Frame(Idle with { MousePosition = point, LeftMouseDown = true, LeftMousePressed = true }, screenReader);
            Frame(Idle with { MousePosition = point, LeftMouseReleased = true }, screenReader);
        }
        Frame();
        Character('r');
        check(open.Value && text.Value == "r" && Editor().Node.Focused,
            "A custom exposed editor can type when the app opens its list programmatically");
        Key(UiKey.Escape);
        text.Value = "";
        Frame();
        var bounds = Editor().Node.Bounds;
        var center = new UiVector2(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
        Click(center);
        Character('r');
        check(open.Value && text.Value == "r" && Editor().Node.Focused &&
            Editor().Node.Expansion == UiAccessibilityExpansionState.Expanded,
            "Custom exposed editor keeps focus and can type after the pointer opens the list");
        ime.Preedit = "한";
        Frame();
        Key(UiKey.DownArrow);
        check(open.Value && text.Value == "r" && Editor().Node.Focused && ime.Owner == Editor().Node.Id,
            "Custom exposed editor keeps an active IME composition while the list is open");
        ime.Preedit = null;
        Key(UiKey.DownArrow);
        var option = Find("Recent folders", UiAccessibilityRole.Option);
        check(option.Node.Focused, "A direction key transfers custom editor focus to the exposed list");
        Key(UiKey.Enter);
        Frame();
        check(!open.Value && selected.Value == "recent" && text.Value == "r" && Editor().Node.Focused,
            "Custom exposed editor selection updates the option binding and returns focus to the editor");
        Character('x');
        check(text.Value == "rx", "The custom exposed editor can type immediately after returning from menu selection");
        Key(UiKey.Enter);
        Frame(Idle with { KeyEvents = [new(UiKey.Enter, true, KeyModifiers.None) { IsRepeat = true }] });
        check(!open.Value && Editor().Node.Focused, "A custom exposed editor keeps the list closed while Enter repeats");
        Frame(Idle with { KeyEvents = [new(UiKey.Enter, false, KeyModifiers.None)] });
        Key(UiKey.Tab);
        check(open.Value && Find("Recent folders", UiAccessibilityRole.Option).Node.Focused,
            "Tab enters an open custom exposed list from the editor");
        Key(UiKey.Escape);
        Frame();
        check(!open.Value && Editor().Node.Focused, "Escape returns focus from a custom exposed list to the editor");
        var editor = Editor();
        tree.RequestAction(editor.Node.Id, editor.RuntimeId, UiAccessibilityAction.Expand, wait: false);
        Frame();
        check(open.Value && Editor().Node.Focused && Editor().Node.SupportsExpand,
            "Accessibility expands a custom editable anchor while retaining editor focus");
        editor = Editor();
        tree.RequestAction(editor.Node.Id, editor.RuntimeId, UiAccessibilityAction.Collapse, wait: false);
        Frame();
        check(!open.Value && Editor().Node.Focused && Editor().Node.Expansion == UiAccessibilityExpansionState.Collapsed,
            "Accessibility collapses the list without moving focus from the custom editor");
        var button = Find("Show folder choices", UiAccessibilityRole.Button).Node.Bounds;
        var buttonCenter = new UiVector2(button.X + button.Width / 2, button.Y + button.Height / 2);
        Click(buttonCenter);
        check(open.Value && Editor().Node.Focused, "A secondary custom exposed button returns keyboard input to the editor");
        Key(UiKey.Escape);
        Click(buttonCenter, screenReader: true);
        check(open.Value && Find("Recent folders", UiAccessibilityRole.Option).Node.Focused,
            "A secondary custom exposed button moves focus into the list for a screen reader");
        Key(UiKey.Escape);
        Click(center);
        ime.Preedit = "한";
        Frame();
        var committedQuery = text.Value;
        var row = Find("All folders", UiAccessibilityRole.Option).Node.Bounds;
        Click(new(row.X + row.Width / 2, row.Y + row.Height / 2));
        Frame();
        check(!open.Value && selected.Value == "all" && text.Value == committedQuery && Editor().Node.Focused &&
            ime.Owner == Editor().Node.Id && ime.DiscardedCompositionFor == ime.Owner && ime.Preedit is null,
            "Selecting a custom exposed option retires the editor's preedit and keeps its committed query and focus");
        Click(center);
        ime.Preedit = "글";
        ime.DiscardedCompositionFor = null;
        Frame();
        var recent = Find("Recent folders", UiAccessibilityRole.Option);
        var request = tree.RequestAction(recent.Node.Id, recent.RuntimeId, UiAccessibilityAction.Select, wait: false);
        Frame();
        check(request == UiAccessibilityResult.Success && !open.Value && selected.Value == "recent" && text.Value == committedQuery &&
            Editor().Node.Focused && ime.DiscardedCompositionFor == Editor().Node.Id && ime.Preedit is null,
            "Selecting a custom exposed option through accessibility also discards preedit without moving focus");
        fixture.Context.SetImeHandler(null);
    }

    private static void CheckExposedKeyboardBack(PresentationReuseTests.Fixture fixture, UiAccessibilityTree tree,
        Action<bool, string> check)
    {
        var previousInsets = fixture.WindowInsets;
        var ime = new SingleLineImeTests.Handler { CanDismissSoftwareKeyboard = true };
        fixture.Context.SetImeHandler(ime);
        try
        {
            foreach (var kind in new[] { "Editable", "Custom", "Read-only" })
            {
                var label = kind + " keyboard Back";
                var open = new UiState<bool>(false);
                var text = new UiState<string>("Local");
                var selected = new UiState<string?>("Local");
                var dismissals = 0;
                var menu = Material.ExposedDropdownMenu([new("Local", "Local"), new("Remote", "Remote")])
                    .WithDismissRequest(() => { dismissals++; open.Value = false; });
                using var widget = kind switch
                {
                    "Custom" => Material.ExposedDropdownMenuBox(label, Material.OutlinedTextField(label, text.Binding),
                        open.Binding, selected.Binding, menu, editableAnchor: true),
                    "Editable" => Material.ExposedDropdownMenuBox(label, text.Binding, selected.Binding, menu, open.Binding),
                    _ => Material.ExposedDropdownMenuBox(label, selected.Binding, menu, open.Binding)
                };
                var keyboard = new UiWindowInsets(default, new(0, 0, 0, 120));
                fixture.WindowInsets = default;
                Frame();
                var initialShows = ime.KeyboardShows;
                Activate(touch: kind != "Read-only");
                if (kind != "Read-only")
                    check(open.Value && ime.KeyboardShows == initialShows + 1 && ime.ShownInput == Anchor().Id,
                        kind + " exposed menu and editor request the software keyboard on the same touch");
                fixture.WindowInsets = keyboard;
                Frame();
                var initial = ime.Dismissals;
                Back();
                if (kind == "Read-only")
                {
                    check(!open.Value && dismissals == 1 && ime.Dismissals == initial,
                        "Read-only exposed menu closes on the first Back without an editor keyboard request");
                    continue;
                }
                check(open.Value && dismissals == 0 && ime.Dismissals == initial + 1 &&
                    Anchor().Focused && ime.DismissedInput == Anchor().Id && text.Value == "Local",
                    kind + " exposed menu gives the first Back to its focused editor keyboard");
                fixture.WindowInsets = default;
                Frame();
                Back();
                check(!open.Value && dismissals == 1 && ime.Dismissals == initial + 1 && Anchor().Focused,
                    kind + " exposed menu closes after the keyboard hides and returns focus to the editor");
                fixture.WindowInsets = keyboard;
                Activate();
                Back();
                check(open.Value && ime.Dismissals == initial + 2 && dismissals == 1,
                    kind + " exposed menu can dismiss the keyboard again after reopening");
                Back();
                check(!open.Value && ime.Dismissals == initial + 2 && dismissals == 2,
                    kind + " exposed menu closes on a second Back if the host leaves the keyboard visible");

                fixture.WindowInsets = default;
                Frame();
                ime.Pending = "한";
                Send(new(UiKey.Enter, true, default));
                Send(new(UiKey.Enter, false, default));
                check(!open.Value && text.Value.Contains('한') && Anchor().Focused,
                    kind + " exposed menu does not toggle on the Enter paired with an IME commit");
                Activate();
                ime.Pending = "글";
                Send(new UiKeyEvent(UiKey.Enter, true, default) { IsImeAction = true });
                check(open.Value && ime.Dismissals == initial + 3 && text.Value.Contains('글') && Anchor().Focused,
                    kind + " exposed menu sends the software Done action to its editor without closing the menu");
                ime.Preedit = "한";
                Frame();
                Activate();
                check(!open.Value && ime.Preedit == "한" && Anchor().Focused,
                    kind + " exposed menu can be dismissed by its anchor without interrupting composition");
                ime.Preedit = null;

                UiAccessibilityNode Anchor() => tree.CaptureSnapshot().Elements.Select(item => item.Node).Single(element =>
                    element.Name == label && element.Role == (kind == "Read-only" ? UiAccessibilityRole.ComboBox : UiAccessibilityRole.Edit));
                void Activate(bool touch = false)
                {
                    var bounds = Anchor().Bounds;
                    var point = new UiVector2(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
                    Frame(Idle with { IsTouchContact = touch, MousePosition = point, LeftMouseDown = true, LeftMousePressed = true });
                    Frame(Idle with { IsTouchContact = touch, MousePosition = point, LeftMouseReleased = true });
                }
                void Back()
                {
                    Send(new(UiKey.BrowserBack, true, default));
                    Send(new(UiKey.BrowserBack, false, default));
                }
                void Send(UiKeyEvent key) => Frame(Idle with { KeyEvents = [key] });
                void Frame(UiInputState? input = null)
                {
                    using var frame = fixture.Build(ui =>
                    {
                        ui.EnableRootViewportContentLayout(contentPadding: 12);
                        widget.Render(ui);
                    }, input ?? Idle);
                }
            }
        }
        finally
        {
            fixture.WindowInsets = previousInsets;
            fixture.Context.SetImeHandler(null);
        }
    }

    private static void RunCustomExposedAnchor(PresentationReuseTests.Fixture fixture, UiAccessibilityTree tree,
        Action<bool, string> check)
    {
        var selected = new UiState<string?>("first");
        var open = new UiState<bool>(false);
        var dismissals = 0;
        var buttonInvocations = 0;
        var acceptDismissal = false;
        var menu = Material.ExposedDropdownMenu([new("first", "First preset"), new("second", "Second preset"),
            new("disabled", "Disabled preset", false)])
            .WithContent(new Material3ExposedMenuContent("heading", Before: "first", Label: "Available presets",
                Content: Material.Text("Available presets", Material3TextStyle.TitleSmall)))
            .WithDismissRequest(() =>
            {
                dismissals++;
                if (acceptDismissal)
                    open.Value = false;
            });
        using var widget = Material.ExposedDropdownMenuBox("Presets",
            Dux.SizedBox(Material.Surface("Show presets",
                Dux.Row(new UiFlexOptions(Spacing: 8), Material.Icon(Material3Symbol.Menu), Material.Text("Presets")),
                () => { buttonInvocations++; open.Value = !open.Value; }), width: 240),
            open.Binding, selected.Binding, menu);
        void Frame(UiInputState? input = null) => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            widget.Render(ui);
        }, input ?? Idle, prefersReducedMotion: true);
        UiAccessibilityElement Find(string name, UiAccessibilityRole role) => tree.CaptureSnapshot().Elements.Single(
            item => item.Node.Name == name && item.Node.Role == role);
        void Key(UiKey key) => Frame(Idle with { KeyEvents = [new(key, true, KeyModifiers.None)] });
        Frame();
        var anchor = Find("Show presets", UiAccessibilityRole.Button);
        bool ExpandOrCollapse(UiAccessibilityAction action)
        {
            var target = Find("Show presets", UiAccessibilityRole.Button);
            var accepted = tree.RequestAction(target.Node.Id, target.RuntimeId, action, wait: false);
            Frame();
            return accepted == UiAccessibilityResult.Success;
        }
        check(anchor.Node.SupportsExpand && anchor.Node.SupportsCollapse && anchor.Node.SupportsInvoke &&
            anchor.Node.Expansion == UiAccessibilityExpansionState.Collapsed && anchor.Node.ControlledElementId is null,
            "A read-only custom exposed surface publishes its collapsed state and its own invoke action");
        var bounds = anchor.Node.Bounds;
        var center = new UiVector2(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
        Frame(Idle with { MousePosition = center, LeftMouseDown = true, LeftMousePressed = true });
        Frame(Idle with { MousePosition = center, LeftMouseReleased = true });
        check(open.Value, "A custom exposed trigger opens the caller-owned expanded binding");
        if (!open.Value)
            return;
        var list = Find("Presets", UiAccessibilityRole.ListBox).Node.Bounds;
        var heading = tree.CaptureSnapshot().Elements.First(item => item.Node.Name == "Available presets").Node.Bounds;
        var first = Find("First preset", UiAccessibilityRole.Option);
        check(list.X == bounds.X && list.Width == bounds.Width && list.Y >= bounds.Y + bounds.Height
            && heading.Y < first.Node.Bounds.Y && first.Node.Selected == true
            && !Find("Disabled preset", UiAccessibilityRole.Option).Node.Enabled,
            "Custom exposed placement matches the anchor width and reuses content order, selected and disabled states");
        Key(UiKey.Escape);
        check(open.Value && dismissals == 1, "The custom exposed dismissal callback can keep the menu open");
        Key(UiKey.DownArrow);
        Key(UiKey.Enter);
        Frame();
        check(!open.Value && selected.Value == "second" && dismissals == 1 &&
            Find("Show presets", UiAccessibilityRole.Button).Node.Focused,
            "Custom exposed keyboard selection commits the value and restores anchor focus without requesting dismissal");
        open.Value = true;
        Frame();
        acceptDismissal = true;
        var outside = new UiVector2(3, 3);
        Frame(Idle with { MousePosition = outside, LeftMousePressed = true, LeftMouseDown = true });
        Frame(Idle with { MousePosition = outside, LeftMouseReleased = true });
        check(!open.Value && dismissals == 2, "Custom exposed outside press closes through the dismissal callback");
        check(ExpandOrCollapse(UiAccessibilityAction.Expand) && open.Value && buttonInvocations == 1 &&
            Find("Show presets", UiAccessibilityRole.Button).Node.ControlledElementId ==
                Find("Presets", UiAccessibilityRole.ListBox).Node.Id,
            "Accessibility opens the custom exposed list without invoking the anchor button and links the list");
        acceptDismissal = false;
        check(ExpandOrCollapse(UiAccessibilityAction.Collapse) && open.Value && dismissals == 3 &&
            Find("Show presets", UiAccessibilityRole.Button).Node.Expansion == UiAccessibilityExpansionState.Expanded,
            "The exposed anchor retains its expanded state when the dismiss callback declines an accessibility collapse");
        acceptDismissal = true;
        check(ExpandOrCollapse(UiAccessibilityAction.Collapse) && !open.Value && dismissals == 4 && buttonInvocations == 1 &&
            Find("Show presets", UiAccessibilityRole.Button).Node is { Focused: true, ControlledElementId: null,
                Expansion: UiAccessibilityExpansionState.Collapsed },
            "Accessibility collapses a read-only custom exposed list and returns focus to the original anchor");
        ExpandOrCollapse(UiAccessibilityAction.Expand);
        var next = Find("First preset", UiAccessibilityRole.Option);
        tree.RequestAction(next.Node.Id, next.RuntimeId, UiAccessibilityAction.Select, wait: false);
        Frame();
        check(!open.Value && selected.Value == "first" && dismissals == 4 &&
            Find("Show presets", UiAccessibilityRole.Button).Node.Focused,
            "Accessibility selects an exposed option, closes the list and restores its custom anchor focus");
    }

    private static void RunExposedContent(PresentationReuseTests.Fixture fixture, UiAccessibilityTree tree,
        string output, Action<bool, string> check)
    {
        var selection = new UiState<string?>(null);
        var query = new UiState<string>("");
        var open = new UiState<bool>(true);
        var heading = new Ink(new(128, 22), new(174, 48, 85));
        var count = 0;
        var dismissRequests = 0;
        var menu = Material.ExposedDropdownMenu([new("first", "First result"), new("second", "Second result")])
            .WithContent(
                new("heading", Before: "first", Label: "Search results", Content: heading),
                new("divider", Before: "second"),
                new("tools", Label: "Result tools", Content: Material.TextButton("Inspect result", () => count++), Interactive: true))
            .WithDismissRequest(() => dismissRequests++);
        using var editable = Material.ExposedDropdownMenuBox("Find a result", query.Binding, selection.Binding, menu,
            open.Binding, width: 180);
        byte[] Frame(UiInputState? input = null) => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            editable.Render(ui);
        }, input ?? Idle, prefersReducedMotion: true);
        UiAccessibilityElement Find(string name, UiAccessibilityRole role) => tree.CaptureSnapshot().Elements.Single(
            item => item.Node.Name == name && item.Node.Role == role);
        void Act(string name, UiAccessibilityRole role, UiAccessibilityAction action)
        {
            var target = Find(name, role);
            tree.RequestAction(target.Node.Id, target.RuntimeId, action, wait: false);
            Frame();
        }
        void Key(UiKey key) => Frame(Idle with { KeyEvents = [new(key, true, KeyModifiers.None)] });

        var initial = Frame();
        var header = Find("Search results", UiAccessibilityRole.Label);
        var first = Find("First result", UiAccessibilityRole.Option);
        var second = Find("Second result", UiAccessibilityRole.Option);
        var group = Find("Result tools", UiAccessibilityRole.Group);
        var button = Find("Inspect result", UiAccessibilityRole.Button);
        check(header.Node.Bounds.Y < first.Node.Bounds.Y && first.Node.Bounds.Y + first.Node.Bounds.Height < second.Node.Bounds.Y
            && second.Node.Bounds.Y < group.Node.Bounds.Y && button.Node.ParentId == group.Node.Id &&
            Pixel(initial, (int)heading.Bounds.X + 4, (int)heading.Bounds.Y + 4) == heading.Color.Rgba,
            "Exposed menu measures and paints an independent heading, divider and interactive row in the requested order");
        fixture.WriteCapturePng(Path.Combine(output, "menu-exposed-content.png"), initial);

        query.Value = "no entries";
        Frame();
        Act("Find a result", UiAccessibilityRole.Edit, UiAccessibilityAction.Focus);
        var empty = Find("No matches", UiAccessibilityRole.Label);
        check(Find("Search results", UiAccessibilityRole.Label).RuntimeId == header.RuntimeId
            && Find("Inspect result", UiAccessibilityRole.Button).RuntimeId == button.RuntimeId
            && empty.Node.Bounds.Y >= Find("Result tools", UiAccessibilityRole.Group).Node.Bounds.Y
            && Find("First result", UiAccessibilityRole.Option).Node.Offscreen
            && Find("Second result", UiAccessibilityRole.Option).Node.Offscreen,
            "No matches appears after retained content, and independent rows keep their accessible identities");
        var pointer = new UiVector2(button.Node.Bounds.X + 12, Find("Inspect result", UiAccessibilityRole.Button).Node.Bounds.Y + 12);
        Frame(Idle with { MousePosition = pointer, LeftMouseDown = true, LeftMousePressed = true });
        Frame(Idle with { MousePosition = pointer, LeftMouseDown = true });
        var heldWithoutActivation = count == 0;
        Frame(Idle with { MousePosition = pointer, LeftMouseReleased = true });
        var releasedOnce = count == 1;
        Act("Inspect result", UiAccessibilityRole.Button, UiAccessibilityAction.Invoke);
        check(heldWithoutActivation && releasedOnce && count == 2 && dismissRequests == 0
            && open.Value && selection.Value is null && query.Value == "no entries",
            "An embedded button keeps a held pointer until release even when the editor is still focused");

        query.Value = "result";
        Frame();
        Act("Find a result", UiAccessibilityRole.Edit, UiAccessibilityAction.Focus);
        Key(UiKey.DownArrow);
        Key(UiKey.DownArrow);
        check(Find("Second result", UiAccessibilityRole.Option).Node.Focused &&
            Find("Second result", UiAccessibilityRole.Option).RuntimeId == second.RuntimeId,
            "Arrow navigation moves from the editor through selectable rows, skipping independent rows");
        Key(UiKey.Enter);
        check(selection.Value == "second" && query.Value == "Second result" && !open.Value,
            "The visible row index resolves to the same canonical value when activated by keyboard");

        open.Value = true;
        Frame();
        Act("Find a result", UiAccessibilityRole.Edit, UiAccessibilityAction.Focus);
        Key(UiKey.Tab);
        Key(UiKey.Enter);
        var sameChoiceClosed = selection.Value == "second" && query.Value == "Second result" && !open.Value;
        Frame(Idle with { KeyEvents = [new(UiKey.Enter, false, KeyModifiers.None)] });
        check(!open.Value, "Releasing the option selection key does not reopen the editor's list");
        Key(UiKey.Enter);
        Frame(Idle with { KeyEvents = [new(UiKey.Enter, false, KeyModifiers.None)] });
        check(sameChoiceClosed && open.Value && Find("Find a result", UiAccessibilityRole.Edit).Node.Focused,
            "Enter from the editor reopens a list after keyboard selection of the same value");

        open.Value = true;
        query.Value = "Second";
        Frame();
        var firstHidden = Find("First result", UiAccessibilityRole.Option).Node.Offscreen;
        Act("First result", UiAccessibilityRole.Option, UiAccessibilityAction.Select);
        check(firstHidden && selection.Value == "first" && query.Value == "First result" && !open.Value,
            $"Accessibility can select a hidden option by its persistent identity despite inserted rows " +
            $"(hidden: {firstHidden}, selected: {selection.Value}, query: {query.Value}, open: {open.Value})");
        editable.Dispose();
        check(heading.IsDisposed, "Disposing the exposed field also retires independent menu content");
    }

    private static void RunSlots(PresentationReuseTests.Fixture fixture, UiAccessibilityTree tree,
        string output, Action<bool, string> check)
    {
        fixture.Context.SetDesign(Material3Theme.Light);
        var open = new UiState<bool>(true);
        var selected = new UiState<bool>(false);
        var leading = new Ink(new(14, 14), new(208, 48, 82));
        var selectedLeading = new Ink(new(22, 18), new(36, 143, 102));
        var supporting = new Ink(new(82, 22), new(30, 105, 193));
        var trailing = new Ink(new(29, 14), new(198, 110, 20));
        var heading = new Ink(new(116, 25), new(127, 86, 210));
        var standaloneSupporting = new Ink(new(78, 20), new(122, 69, 137));
        const string label = "보고서와 문서의 다운로드 위치";
        const string standaloneLabel = "최근에 내려받은 보고서의 저장 위치";
        using var menu = Material.DropdownMenuPopup("상세 메뉴", Material.Button("열기", () => open.Value = !open.Value), open.Binding,
            [.. Material.DropdownMenuGroup("파일 위치",
                UiMenuOption.Decorative("heading", "사용 가능한 위치", heading),
                Material.CheckableDropdownMenuItem("report", label, selected.Binding) with
                {
                    Slots = new(Material.Text(label), supporting, leading, selectedLeading, trailing)
                }), Material.DropdownMenuItem("recent", standaloneLabel) with
                {
                    Slots = new(Material.Text(standaloneLabel), standaloneSupporting,
                        new Ink(new(24, 14), new(30, 105, 193)), Trailing: new Ink(new(29, 14), new(198, 110, 20)))
                }], _ => { });

        var rtl = false;
        void Draw(UiImmediateContext ui)
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            using var direction = ui.BeginFluentProvider(null, direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.Inherit);
            menu.Render(ui);
        }
        UiAccessibilityElement Find(string name) => tree.CaptureSnapshot().Elements.Single(item => item.Node.Name == name);
        bool Painted(byte[] pixels, Ink widget) => widget.Bounds.Width > 0 && widget.Bounds.Height > 0 &&
            Pixel(pixels, (int)(widget.Bounds.X + widget.Bounds.Width / 2), (int)(widget.Bounds.Y + widget.Bounds.Height / 2)) == widget.Color.Rgba;

        fixture.Capture(Draw, Idle);
        fixture.Context.State.AdvanceTime(.3f);
        var normal = fixture.Capture(Draw, Idle);
        var initialRow = Find(label);
        var headingNode = Find("사용 가능한 위치");
        check(Painted(normal, heading) && headingNode.Node.Role == UiAccessibilityRole.Label && !headingNode.Node.Focusable &&
            headingNode.Node.ParentId == Find("파일 위치").Node.Id,
            "A custom group header draws within the group and exposes a non-focusable label");
        check(Painted(normal, supporting) && Painted(normal, leading) && Painted(normal, trailing) &&
            supporting.Bounds.Y > initialRow.Node.Bounds.Y && leading.Bounds.X < trailing.Bounds.X,
            "Custom supporting and trailing widgets paint beside the leading widget and accessible label");
        var labelLineHeight = Material3Typography.GetMetrics(Material3TextStyle.LabelLarge).LineHeight;
        check(supporting.Bounds.Y - initialRow.Node.Bounds.Y >= labelLineHeight * 2,
            "An inherited Korean label wraps to two Material type-scale lines before the supporting widget");
        check(Painted(normal, standaloneSupporting) && standaloneSupporting.Bounds.Y - Find(standaloneLabel).Node.Bounds.Y >= labelLineHeight * 2,
            "A plain Material menu item inherits the same typography and wraps its custom label");

        tree.RequestAction(initialRow.Node.Id, initialRow.RuntimeId, UiAccessibilityAction.Toggle, wait: false);
        var active = fixture.Capture(Draw, Idle);
        check(open.Value && selected.Value && Find(label).Node.Bounds == initialRow.Node.Bounds && Painted(active, selectedLeading),
            "Selection replaces custom leading content without resizing a checkable menu row or dismissing its menu");
        rtl = true;
        var mirrored = fixture.Capture(Draw, Idle);
        check(Painted(mirrored, selectedLeading) && Painted(mirrored, trailing) && selectedLeading.Bounds.X > trailing.Bounds.X,
            "Custom selected-leading and trailing widgets swap logical sides in RTL");
        fixture.WriteCapturePng(Path.Combine(output, "menu-custom-slots.png"), active);

        var oldContent = new Ink(new(22, 22), new(0, 0, 0));
        var keptContent = new Ink(new(22, 22), new(0, 0, 0));
        using var changing = Dux.Menu("Dynamic menu", [new("one", "One") { Slots = new(Label: oldContent, Leading: keptContent) }], _ => { });
        changing.SetItems([new("one", "One") { Slots = new(Trailing: keptContent) }]);
        check(oldContent.IsDisposed && !keptContent.IsDisposed, "Replacing menu content retires removed widgets and keeps reused instances");
        changing.Dispose();
        check(keptContent.IsDisposed, "Disposing the menu retires its remaining slot widgets");
    }

    private sealed class Ink(UiVector2 size, UiColor color) : UiControlWidget
    {
        public UiColor Color => color;
        public UiRect Bounds { get; private set; }
        protected override UiVector2 MeasureContent(UiControlContext context) => context.ConstrainToLayout(size);
        protected override void RenderControl(UiImmediateContext ui)
        {
            var actual = new UiControlContext(ui).ConstrainToLayout(size);
            var origin = ui.AllocateLayoutBox(actual);
            Bounds = new(origin.X, origin.Y, actual.X, actual.Y);
            ui.GetWindowDrawList().AddRectFilled(Bounds, color, ui.WhiteTextureId);
            ui.FinishLayoutBox(origin, actual);
        }
    }

    private static void CheckItemSpacing(PresentationReuseTests.Fixture fixture, UiAccessibilityTree tree,
        Action<bool, string> check, bool fluent)
    {
        fixture.Context.SetDesign(fluent ? Fluent2Theme.Light : Material3Theme.Light);
        var open = new UiState<bool>(true);
        var leading = new Ink(new(20, 12), new(230, 59, 79));
        var label = new Ink(new(52, 14), new(51, 109, 189));
        var trailing = new Ink(new(24, 16), new(12, 130, 81));
        var options = new Material3MenuItemOptions { LeadingSpacing = 19, TrailingSpacing = 27 };
        var slots = new UiMenuItemSlots(Label: label, Leading: leading, Trailing: trailing);
        const string captionText = "최근에 내려받은 파일";
        using var menu = fluent
            ? Fluent.Menu("Slots", Fluent.Button("Anchor", () => open.Value = !open.Value), open.Binding,
                [new UiMenuOption("entry", captionText) { Slots = slots with { LeadingSpacing = 19, TrailingSpacing = 27 } }], _ => { })
            : Material.DropdownMenu("Slots", Material.Text("Anchor"), open.Binding,
                [Material.DropdownMenuItem("entry", captionText, options) with { Slots = slots }], _ => { });
        foreach (var rtl in new[] { false, true })
        {
            fixture.Capture(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 12);
                using var direction = ui.BeginFluentProvider(null, direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.Inherit);
                menu.Render(ui);
            }, Idle, prefersReducedMotion: true);
            var l = leading.Bounds;
            var caption = label.Bounds;
            var t = trailing.Bounds;
            var leadingGap = rtl ? l.X - (caption.X + caption.Width) : caption.X - (l.X + l.Width);
            var trailingGap = rtl ? caption.X - (t.X + t.Width) : t.X - (caption.X + caption.Width);
            var row = tree.CaptureSnapshot().Elements.Single(entry => entry.Node.Name == captionText &&
                entry.Node.Role == UiAccessibilityRole.MenuItem).Node.Bounds;
            check(leadingGap == 19 && trailingGap == 27 && caption.Width >= 52 && row.Width >= 142,
                $"{(fluent ? "Fluent" : "Material")} command spacing is measured with the slots and follows the reading direction (RTL={rtl}, gaps={leadingGap}/{trailingGap})");
        }
    }

    private static void CheckSelectedIconMotion(PresentationReuseTests.Fixture fixture, UiAccessibilityTree tree,
        string output, Action<bool, string> check)
    {
        fixture.Context.SetDesign(Material3Theme.Light);
        var opened = new UiState<bool>(true);
        var selected = new UiState<bool>(false);
        var labelInk = new Ink(new(26, 10), new(44, 36, 180));
        var icon = new Ink(new(20, 16), new(20, 155, 65));
        const string label = "선택한 항목만 표시";
        using var menu = Material.DropdownMenuPopup("Selected icon motion", Material.Text("Anchor"), opened.Binding,
            [Material.CheckableDropdownMenuItem("only", label, selected.Binding) with
            { Slots = new(Label: labelInk, SelectedLeading: icon) }], _ => { });
        var rtl = false;
        byte[] Frame(bool reduced = false, float elapsed = 0) => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, Width, Height),
                Material3Theme.Light.Theme.WindowBg, ui.WhiteTextureId);
            using var direction = ui.BeginFluentProvider(null, direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.Inherit);
            menu.Render(ui);
        }, Idle, prefersReducedMotion: reduced, deltaTime: elapsed);
        Frame();
        var rest = Frame(elapsed: .5f);
        var originalLabelX = labelInk.Bounds.X;
        var row = FindRow();
        selected.Value = true;
        Frame();
        var partial = Frame(elapsed: .045f);
        var movingLabelX = labelInk.Bounds.X;
        var full = Frame(elapsed: .5f);
        var fullLabelX = labelInk.Bounds.X;
        var centerY = (int)(icon.Bounds.Y + icon.Bounds.Height * .5f);
        var sampleX = (int)icon.Bounds.X + 2;
        var background = Pixel(rest, sampleX, centerY);
        var blend = Pixel(partial, sampleX, centerY);
        var green = (blend >> 8) & 255;
        var fullInk = Pixel(full, sampleX, centerY);
        var finalRow = FindRow().Bounds;
        check(originalLabelX < movingLabelX && movingLabelX < fullLabelX &&
            fullInk == icon.Color.Rgba && blend != background && blend != icon.Color.Rgba &&
            green > (blend & 255) + 15 && green > ((blend >> 16) & 255) + 15 &&
            finalRow == row.Bounds,
            $"A selection-only widget opens space and fades without resizing the menu row ({originalLabelX}, {movingLabelX}, {fullLabelX}; " +
            $"ink {background:X8} -> {blend:X8} -> {fullInk:X8}; bounds {row.Bounds} -> {finalRow})");
        fixture.WriteCapturePng(Path.Combine(output, "menu-selected-icon-transition.png"), partial);

        selected.Value = false;
        Frame();
        Frame(elapsed: .045f);
        var closingX = labelInk.Bounds.X;
        selected.Value = true;
        Frame();
        var firstReversalX = labelInk.Bounds.X;
        Frame(elapsed: .5f);
        check(closingX > originalLabelX && closingX < fullLabelX && MathF.Abs(firstReversalX - closingX) < 1 &&
            labelInk.Bounds.X == fullLabelX,
            "Reversing selection retains the current label position before reopening the leading slot");
        rtl = true;
        selected.Value = false;
        Frame(reduced: true);
        var rtlRest = labelInk.Bounds.X + labelInk.Bounds.Width;
        selected.Value = true;
        var rtlFrame = Frame(reduced: true);
        var rtlMark = Pixel(rtlFrame, (int)(icon.Bounds.X + icon.Bounds.Width * .5f), (int)(icon.Bounds.Y + icon.Bounds.Height * .5f));
        var rtlLabelEnd = labelInk.Bounds.X + labelInk.Bounds.Width;
        check(rtlRest > rtlLabelEnd && icon.Bounds.X >= rtlLabelEnd && rtlMark == icon.Color.Rgba,
            "Reduced motion shows the full leading slot immediately and mirrors its position in RTL");
        UiAccessibilityNode FindRow() => tree.CaptureSnapshot().Elements
            .Single(x => x.Node.Name == label && x.Node.Role == UiAccessibilityRole.MenuItem).Node;
    }

    private static void RunAndroidStateColors(PresentationReuseTests.Fixture fixture, UiAccessibilityTree tree, Action<bool, string> check)
    {
        var backdrop = new UiColor(83, 99, 130);
        const string label = "Menu color probe";
        foreach (var dark in new[] { false, true })
        foreach (var variant in Enum.GetValues<Material3MenuGroupColor>())
        {
            var vibrant = variant == Material3MenuGroupColor.Vibrant;
            fixture.Context.SetDesign(dark ? Material3Theme.Dark : Material3Theme.Light);
            var colors = dark ? Material3Theme.DarkColors : Material3Theme.LightColors;
            foreach (var (kind, state, selectable, enabled, selected) in new[]
            {
                ("menu", "rest", true, true, false), ("menu", "selected", true, true, true),
                ("menu", "disabled", true, false, false), ("menu", "disabled-selected", true, false, true),
                ("command", "rest", false, true, false), ("command", "disabled", false, false, false)
            })
            {
                var title = new Material3PaletteProbe();
                var leading = new Material3PaletteProbe();
                var trailing = new Material3PaletteProbe();
                var supporting = new Material3PaletteProbe();
                var options = new Material3MenuItemOptions(Color: variant, ReducedMotion: true);
                var item = selectable
                    ? Material.CheckableDropdownMenuItem("row", label, new UiState<bool>(selected).Binding, options, enabled)
                    : Material.DropdownMenuItem("row", label, options, enabled);
                item = item with { Slots = new(Label: title, Leading: leading, Supporting: supporting, Trailing: trailing) };
                var key = $"{(dark ? "dark" : "light")}/{kind}-{(vibrant ? "vibrant" : "standard")}-{state}";
                using var menu = Material.DropdownMenuPopup(key, Material.Text("Anchor"), new UiState<bool>(true).Binding,
                    [item, Material.DropdownMenuItem("other", "Other")], _ => {}, options: null,
                    surface: new Material3MenuSurfaceOptions(backdrop, ShadowElevation: 0, CornerRadius: 0));
                void Draw(UiImmediateContext ui)
                {
                    ui.EnableRootViewportContentLayout(contentPadding: 12);
                    menu.Render(ui);
                }
                using (fixture.Build(Draw, Idle, prefersReducedMotion: true)) { }
                using var paint = fixture.Build(Draw, Idle, prefersReducedMotion: true);
                var row = tree.CaptureSnapshot().Elements.Single(x => x.Node.Name == label).Node.Bounds;
                var fill = Material3PaletteProbe.OpaqueFill(paint, new UiRect(row.X + 4, row.Y + 2, row.Width - 8, row.Height - 4));
                var baseFill = vibrant ? colors.TertiaryContainer!.Value : selectable ? colors.SurfaceContainerLow!.Value : default;
                var selectedFill = vibrant ? colors.Tertiary!.Value : colors.TertiaryContainer!.Value;
                var normalInk = vibrant ? colors.OnTertiaryContainer!.Value : colors.OnSurface;
                var selectedInk = vibrant ? colors.OnTertiary!.Value : colors.OnTertiaryContainer!.Value;
                var expectedFill = enabled && selected ? selectedFill : baseFill;
                var expectedTitle = !enabled ? Material3Theme.WithOpacity(normalInk, .38f) : selected ? selectedInk : normalInk;
                var expectedSlot = enabled && !selected && !vibrant ? colors.OnSurfaceVariant!.Value : expectedTitle;
                var actual = Material3PaletteProbe.Describe(fill, title.Color, leading.Color, trailing.Color);
                check(fill == expectedFill && title.Color == expectedTitle && supporting.Color == expectedTitle &&
                    leading.Color == expectedSlot && trailing.Color == expectedSlot, $"Android menu colors {key} {actual}");
            }
        }
    }

    private static void RunThemeOutline(PresentationReuseTests.Fixture fixture, UiAccessibilityTree tree, Action<bool, string> check)
    {
        var design = Material3Theme.Light;
        fixture.Context.SetDesign(design);
        var selected = new UiState<bool>(false);
        var opened = new UiState<bool>(true);
        var fill = new UiColor(50, 117, 150);
        var theme = new Material3ThemeOptions(Shapes: new(
            ExtraSmall: new(Corners: new(new(14), new(10), new(6), new(4)), CutCorners: true),
            Medium: new(21, CutCorners: true)));
        foreach (var position in new[] { Material3MenuItemPosition.Standalone, Material3MenuItemPosition.Middle,
            Material3MenuItemPosition.Leading, Material3MenuItemPosition.Trailing })
        {
            foreach (var explicitCorners in new[] { false, true })
            {
                selected.Value = false;
                const string label = "Theme menu row";
                var options = new Material3MenuItemOptions(Position: position, Rest: new(Container: fill),
                    Selected: new(Container: fill), Corners: explicitCorners ? new() : null, ReducedMotion: true);
                using var themeMenu = Material.MaterialTheme(Material.DropdownMenuPopup("Theme menu", Material.Text("Anchor"),
                    opened.Binding, [Material.CheckableDropdownMenuItem("row", label, selected.Binding, options)], _ => {},
                    options: null, surface: new Material3MenuSurfaceOptions(CornerRadius: 0)), theme);
                UiDrawData Paint(UiInputState? input = null) => fixture.Build(ui =>
                {
                    ui.EnableRootViewportContentLayout(contentPadding: 12);
                    themeMenu.Render(ui);
                }, input ?? Idle, prefersReducedMotion: true);
                using var rest = Paint();
                var row = tree.CaptureSnapshot().Elements.Single(x => x.Node.Name == label).Node.Bounds;
                var resting = position switch
                {
                    Material3MenuItemPosition.Leading => new UiRect(12, 12, 4, 4),
                    Material3MenuItemPosition.Trailing => new UiRect(4, 4, 12, 12),
                    _ => new UiRect(14, 10, 6, 4)
                };
                var topLeft = new UiVector2(row.X + 4, row.Y);
                var remaining = MenuShapeMatches(rest, topLeft, resting,
                    cut: position is not (Material3MenuItemPosition.Leading or Material3MenuItemPosition.Trailing));
                selected.Value = true;
                using var chosen = Paint();
                check(remaining != explicitCorners && MenuShapeMatches(chosen, topLeft, new(21, 21, 21, 21), cut: true),
                    $"The menu row uses the theme's cut selection, resolves its resting position and respects explicit corners ({position}, explicit={explicitCorners})");
                if (position == Material3MenuItemPosition.Standalone && !explicitCorners)
                {
                    selected.Value = false;
                    using (Paint()) { }
                    void Tap(UiVector2 point)
                    {
                        var touch = Idle with { MousePosition = point, IsTouchContact = true };
                        using (Paint(touch with { LeftMouseDown = true, LeftMousePressed = true })) { }
                        using (Paint(touch with { LeftMouseReleased = true })) { }
                    }
                    Tap(new(row.X + 6, row.Y + 2));
                    var cornerToggled = selected.Value;
                    selected.Value = false;
                    Tap(new(row.X + row.Width / 2, row.Y + row.Height / 2));
                    check(cornerToggled && selected.Value, "A Material menu row accepts touch in its cut corner and at its center");
                }
            }
        }
    }

    internal static bool MenuShapeMatches(UiDrawData frame, UiVector2 topLeft, UiRect radii, bool cut)
    {
        foreach (var list in frame.DrawLists)
        {
            if (list.RectFilledPrimitives is not { } primitives)
                continue;
            var records = primitives.AsSpan();
            for (var i = 0; i + 1 < records.Length; i++)
            {
                var shape = records[i];
                if (shape.BorderThickness == -8 && shape.CornerRadius == (cut ? 1 : 0) &&
                    MathF.Abs(shape.Rect.X - topLeft.X) < .01f && MathF.Abs(shape.Rect.Y - topLeft.Y) < .01f &&
                    records[i + 1].Rect == radii)
                    return true;
            }
        }
        return false;
    }

    private static void RunSelectedOutline(PresentationReuseTests.Fixture fixture, UiAccessibilityTree tree,
        string output, Action<bool, string> check)
    {
        var checkedValue = new UiState<bool>(false);
        var opened = new UiState<bool>(true);
        var beforeInk = new UiColor(24, 139, 97);
        var afterInk = new UiColor(213, 73, 53);
        var fill = new UiColor(204, 187, 240);
        var options = new Material3MenuItemOptions(Rest: new(Container: fill, Leading: beforeInk),
            Selected: new(Container: fill, Leading: afterInk), ReducedMotion: true)
        {
            Polygon = Material3SurfacePolygon.FromVertices([new(0, 0), new(1, 0), new(1, 1), new(0, 1)]),
            SelectedPolygon = new(sides: 4)
        };
        var mark = UiMenuIcon.Create<SolidMenuMark, SolidMenuMark>();
        using var menu = Material.DropdownMenuPopup("Polygons", Material.Text("Anchor"), opened.Binding,
            [Material.CheckableDropdownMenuItem("state", "State", checkedValue.Binding, options, icon: mark, checkedIcon: mark)],
            _ => {});
        byte[] Frame() => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, Width, Height),
                Material3Theme.Light.Theme.WindowBg, ui.WhiteTextureId);
            menu.Render(ui);
        }, Idle, prefersReducedMotion: true);
        var before = Frame();
        var item = tree.CaptureSnapshot().Elements.Single(x => x.Node.Name == "State").Node.Bounds;
        checkedValue.Value = true;
        var after = Frame();
        (int Count, int PriorPosition) Count(byte[] pixels, UiColor ink)
        {
            var total = 0;
            var priorPosition = 0;
            for (var y = (int)item.Y; y < item.Y + item.Height; y++)
                for (var x = (int)item.X; x < item.X + item.Width; x++)
                    if (Pixel(pixels, x, y) == ink.Rgba)
                    {
                        total++;
                        if (Pixel(before, x, y) == beforeInk.Rgba)
                            priorPosition++;
                    }
            return (total, priorPosition);
        }
        fixture.WriteCapturePng(Path.Combine(output, "menu-polygon-regular.png"), before);
        fixture.WriteCapturePng(Path.Combine(output, "menu-polygon-selected.png"), after);
        var left = (int)item.X + 8;
        var top = (int)item.Y + 4;
        var outer = (int)item.X + 2;
        var right = (int)(item.X + item.Width) - 16;
        var centerY = (int)(item.Y + item.Height / 2);
        var regularCorner = Pixel(before, left, top);
        var selectedCorner = Pixel(after, left, top);
        var regularFace = Pixel(before, right, centerY);
        var selectedFace = Pixel(after, right, centerY);
        check(regularCorner == regularFace && regularCorner != Pixel(before, outer, top) &&
            selectedCorner == Pixel(after, outer, top) && selectedCorner != selectedFace,
            $"A checked command switches from its regular polygon to the supplied selected outline (" +
            $"corner {regularCorner:X8} -> {selectedCorner:X8}, face {regularFace:X8} -> {selectedFace:X8})");
        var selectedIcon = Count(after, afterInk);
        check(Count(before, beforeInk).Count == 100 && selectedIcon is { Count: > 0 } &&
            selectedIcon.Count == selectedIcon.PriorPosition && Count(after, beforeInk).Count == 0,
            "The selected leading icon replaces the ordinary icon in one column");
    }

    private readonly struct SolidMenuMark : IUiButtonIcon
    {
        public static void Paint(UiControlContext context, UiRect bounds, UiColor color, UiButtonInteraction interaction)
            => context.Frame(new(bounds.X + 2, bounds.Y + 5, 10, 10), color, default, 0, 0);
    }

    private static uint Pixel(byte[] frame, int x, int y)
        => BinaryPrimitives.ReadUInt32LittleEndian(frame.AsSpan((y * Width + x) * 4, 4));
}

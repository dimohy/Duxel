using System.Buffers.Binary;
using Duxel.Core;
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
        RunEmbedded(fixture, tree, output, check);
        RunNestedPopups(fixture, tree, output, check);
        RunPopupMotion(fixture, tree, output, check);
        RunPopupSurface(fixture, tree, output, check);
        RunDisabledExposedList(fixture, tree, check);
        RunLocalizedMenuWidth(fixture, tree, output, check);
        RunAnimatedLocalizedMenuWidth(fixture, tree, output, check);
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
                    Corners: new(TopStart: new(Radius: 22), TopEnd: new(Radius: 4)), Border: new(2, stroke))),
            expanded: exposedOpen.Binding, width: 220);
        frame = Capture(exposed);
        var list = Bounds(UiAccessibilityRole.ListBox);
        check(list.Width == 220 && Pixel(frame, (int)list.X + 3, (int)list.Y + 3) == canvas.Rgba &&
            Pixel(frame, (int)(list.X + list.Width / 2), (int)list.Y + 1) == stroke.Rgba,
            "The editable exposed dropdown applies its custom outline and preserves its anchor width");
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
        byte[] Frame(UiInputState? input = null, bool reduceMotion = false) => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, Width, Height), Material3Theme.Light.Theme.WindowBg, ui.WhiteTextureId);
            menu.Render(ui);
            backgroundAction.Render(ui);
        }, input ?? Idle, prefersReducedMotion: reduceMotion);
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

    private static uint Pixel(byte[] frame, int x, int y)
        => BinaryPrimitives.ReadUInt32LittleEndian(frame.AsSpan((y * Width + x) * 4, 4));
}

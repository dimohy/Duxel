using System.Buffers.Binary;
using Duxel.Core;
using Duxel.Material3;

internal static class Material3MenuGroupRenderingTests
{
    private const int Width = 520;
    private const int Height = 360;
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
            var canvas = design.Theme.WindowBg.Rgba;
            fixture.Context.SetDesign(design);
            var source = new UiInteractionSource();
            var expanded = new UiState<bool>(true);
            var selected = "";
            var rtl = false;
            var fill = new UiColor(80, 111, 120);
            var border = new UiColor(198, 98, 60);
            var leading = new Material3MenuGroupOptions(Position: Material3MenuGroupPosition.Leading, ContainerColor: fill,
                ShadowElevation: 0, ContentPadding: new(10, 6, 12, 8),
                Corners: new(TopStart: new(Radius: 24), TopEnd: new(Radius: 4)),
                InactiveCorners: new(TopStart: new(Radius: 4), TopEnd: new(Radius: 4)));
            var trailing = new Material3MenuGroupOptions(Position: Material3MenuGroupPosition.Trailing,
                Color: Material3MenuGroupColor.Vibrant, Border: new(2, border), ContentPadding: new(4, 10));
            using var menu = Material.DropdownMenuPopup("메뉴 그룹",
                Material.OutlinedButton("열기", () => expanded.Value = !expanded.Value), expanded.Binding,
                [.. Material.DropdownMenuGroup("파일 위치", leading, source,
                    Material.DropdownMenuItem("all", "모든 파일"),
                    Material.DropdownMenuItem("saved", "저장한 파일")),
                 .. Material.DropdownMenuGroup("활동", trailing, Material.DropdownMenuItem("recent", "최근 활동"))],
                value => selected = value);
            void Draw(UiImmediateContext ui)
            {
                ui.EnableRootViewportContentLayout(contentPadding: 12);
                ui.GetWindowDrawList().AddRectFilled(new(0, 0, Width, Height), design.Theme.WindowBg, ui.WhiteTextureId);
                using var direction = ui.BeginFluentProvider(null, direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.Inherit);
                menu.Render(ui);
            }
            UiAccessibilityElement Find(string name, UiAccessibilityRole role) => tree.CaptureSnapshot().Elements
                .Single(entry => entry.Node.Name == name && entry.Node.Role == role);
            fixture.Capture(Draw, Idle);
            fixture.Context.State.AdvanceTime(.3f);
            var first = fixture.Capture(Draw, Idle);
            var group = Find("파일 위치", UiAccessibilityRole.Group).Node;
            var firstRow = Find("모든 파일", UiAccessibilityRole.MenuItem).Node;
            var lastRow = Find("저장한 파일", UiAccessibilityRole.MenuItem).Node;
            var second = Find("활동", UiAccessibilityRole.Group).Node.Bounds;
            var bounds = group.Bounds;
            check(firstRow.ParentId == group.Id && firstRow.Bounds.X == bounds.X + 10 && firstRow.Bounds.Y == bounds.Y + 6 &&
                firstRow.Bounds.Width == bounds.Width - 22 && bounds.Y + bounds.Height == lastRow.Bounds.Y + lastRow.Bounds.Height + 8 &&
                second.Y == bounds.Y + bounds.Height + 2,
                $"The menu publishes padded accessible item bounds and the two-unit group gap (dark={dark})");
            var x = (int)bounds.X;
            var y = (int)bounds.Y;
            var center2 = (int)(second.X + second.Width / 2);
            var top2 = (int)second.Y;
            var vibrant = (colors.TertiaryContainer ?? colors.SurfaceContainer).Rgba;
            check(Pixel(first, x + 5, y + 4) == canvas && Pixel(first, (int)(bounds.X + bounds.Width) - 6, y + 4) == fill.Rgba &&
                Pixel(first, center2, top2 + 4) == vibrant && Pixel(first, center2, top2 + 1) == border.Rgba &&
                Pixel(first, (int)second.X - 1, (int)(second.Y + second.Height / 2)) != canvas,
                $"Configured corners, vibrant fill, border and shadow are visible (dark={dark})");
            fixture.WriteCapturePng(Path.Combine(output, dark ? "menu-groups-dark.png" : "menu-groups-light.png"), first);

            var hover = Idle with { MousePosition = new(bounds.X + bounds.Width / 2, bounds.Y + 3) };
            fixture.Capture(Draw, hover);
            check((source.Active & UiInteraction.Hover) != 0, $"Group padding participates in hover (dark={dark})");
            fixture.Capture(Draw, Idle);
            fixture.Context.State.AdvanceTime(.035f);
            var midway = fixture.Capture(Draw, Idle);
            fixture.Context.State.AdvanceTime(.6f);
            var settled = fixture.Capture(Draw, Idle);
            var initialArea = Area(first, x, y, fill.Rgba);
            var middleArea = Area(midway, x, y, fill.Rgba);
            var finalArea = Area(settled, x, y, fill.Rgba);
            check((source.Active & UiInteraction.Hover) == 0 && initialArea < middleArea && middleArea < finalArea &&
                Find("파일 위치", UiAccessibilityRole.Group).Node.Bounds == bounds,
                $"Leaving a group animates to inactive corners without reflow (dark={dark}, pixels={initialArea}/{middleArea}/{finalArea})");

            using (source.Begin(UiInteraction.Hover))
            {
                fixture.Capture(Draw, Idle);
                fixture.Context.State.AdvanceTime(.6f);
                var restored = fixture.Capture(Draw, Idle);
                check(Area(restored, x, y, fill.Rgba) == initialArea,
                    $"An external hover restores the configured group corners (dark={dark})");
            }
            fixture.Capture(Draw, hover);
            var recent = Find("최근 활동", UiAccessibilityRole.MenuItem);
            var invoked = tree.RequestAction(recent.Node.Id, recent.RuntimeId, UiAccessibilityAction.Invoke, wait: false);
            fixture.Capture(Draw, hover);
            check(invoked == UiAccessibilityResult.Success && selected == "recent" && !expanded.Value && !source.IsActive,
                $"Native activation retains menu selection and clears the group's hover on dismissal (dark={dark})");

            rtl = true;
            expanded.Value = true;
            fixture.Capture(Draw, Idle);
            fixture.Context.State.AdvanceTime(.3f);
            var mirrored = fixture.Capture(Draw, Idle);
            var mirror = Find("파일 위치", UiAccessibilityRole.Group).Node.Bounds;
            check(Pixel(mirrored, (int)mirror.X + 5, (int)mirror.Y + 4) == fill.Rgba &&
                Pixel(mirrored, (int)(mirror.X + mirror.Width) - 6, (int)mirror.Y + 4) == canvas,
                $"Reopening resets the hover history and mirrors logical corners in RTL (dark={dark})");
        }
    }

    private static int Area(byte[] frame, int x, int y, uint fill)
    {
        var count = 0;
        for (var row = y; row < y + 20; row++)
            for (var column = x; column < x + 20; column++)
                if (Pixel(frame, column, row) == fill)
                    count++;
        return count;
    }

    private static uint Pixel(byte[] frame, int x, int y)
        => BinaryPrimitives.ReadUInt32LittleEndian(frame.AsSpan((y * Width + x) * 4, 4));
}

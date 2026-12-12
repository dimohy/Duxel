using Duxel.Core;

internal static class SplitViewTests
{
    internal static void Run(Action<bool, string> check)
    {
        var columns = new UiSplitterOptions(UiSplitDirection.Columns, 60, 90, 10, .4f);
        var small = UiSplitLayout.Measure(new(8, 12, 110, 80), .5f, columns);
        check(small.First == new UiRect(8, 12, 40, 80) && small.Grip == new UiRect(48, 12, 10, 80)
            && small.Second == new UiRect(58, 12, 60, 80), "SplitView scales minimums when both panes cannot fit");
        var tiny = UiSplitLayout.Measure(new(0, 0, 4, 200), .25f, columns);
        check(tiny.First.Width == 0 && tiny.Second.Width == 0 && tiny.Grip.Width == 4,
            "SplitView never puts a pane outside a narrow area");
        var invalid = new[] { columns with { MinimumFirst = float.NaN }, columns with { MinimumSecond = -1 },
            columns with { Thickness = 0 }, columns with { ResetRatio = 1.1f }, columns with { KeyboardStep = float.PositiveInfinity } };
        foreach (var option in invalid)
        {
            bool rejected = false;
            try { UiSplitLayout.Measure(new(0, 0, 400, 300), .4f, option); }
            catch (ArgumentOutOfRangeException) { rejected = true; }
            check(rejected, "SplitView rejects invalid layout options");
        }

        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        ControlFontFixture.Configure(context);
        using var tree = new UiAccessibilityTree();
        context.SetAccessibilityTree(tree);
        var ratio = new UiState<float>(.4f);
        var rows = new UiState<float>(.5f);
        using var view = Dux.SizedBox(Dux.SplitView("Column width", ratio.Binding,
            Fluent.Button("Left"), Dux.SplitView("Row height", rows.Binding,
                Fluent.Button("Upper"), Fluent.Button("Lower"), columns with { Direction = UiSplitDirection.Rows }), columns),
            width: 510, height: 310);
        bool disabled = false;
        var idle = new UiInputState(new(-10, -10), false, false, false, false, false, false, 0, 0, [], [], default, default);
        var screen = Dux.Screen(Dux.View(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 0);
            ui.BeginDisabled(disabled);
            try { view.Render(ui); }
            finally { ui.EndDisabled(); }
        }));
        void Frame(UiInputState? input = null)
        {
            context.NewFrame(new(1f / 60, new(600, 400), new(1, 1)), input ?? idle, new(0, 0, 600, 400), UiTextSettings.Default);
            context.Render(screen);
            using var data = context.GetDrawData();
        }
        UiAccessibilityElement Find(string name) => tree.CaptureSnapshot().Elements.Single(e => e.Node.Name == name);
        UiInputState Down(float x, float y) => idle with { MousePosition = new(x, y), LeftMouseDown = true, LeftMousePressed = true };
        UiInputState Up(float x, float y) => idle with { MousePosition = new(x, y), LeftMouseReleased = true };
        Frame();
        Frame();
        var divider = Find("Column width");
        check(divider.Node.Bounds == new UiRect(200, 0, 10, 310) && Find("Row height").Node.Bounds == new UiRect(210, 150, 300, 10),
            "SplitView places nested grips in screen coordinates");
        Frame(Down(202, 60));
        Frame(idle with { LeftMouseDown = true, MousePosition = new(252, 250) });
        check(Find("Left").Node.Bounds.Width == 250 && Find("Upper").Node.Bounds.X == 260,
            "SplitView updates both real child allocations on the drag frame");
        Frame(Up(302, 330));
        Frame();
        check(ratio.Value == .6f && rows.Value == .5f && Find("Column width").Node.Bounds.X == 300,
            "SplitView applies the last pointer delta on release outside the grip");
        Frame(Down(305, 80)); Frame(Up(305, 80));
        Frame(Down(305, 80)); Frame(Up(305, 80));
        check(ratio.Value == .4f, "Double-click restores the preferred split ratio");
        Frame(Down(400, 156)); Frame(Up(400, 126));
        check(rows.Value == .4f && ratio.Value == .4f, "Row split is independent of its parent");
        var grip = Find("Row height");
        check(tree.RequestRangeValue(grip.Node.Id, grip.RuntimeId, 170, wait: false) == UiAccessibilityResult.Success,
            "SplitView exposes its range to assistive technology");
        Frame();
        check(Find("Row height").Node.Bounds.Y == 170, "SplitView accepts a range change");
        disabled = true;
        Frame(Down(207, 98)); Frame(Up(458, 98));
        check(!Find("Column width").Node.Enabled && ratio.Value == .4f, "Disabled pane dividers ignore input");
    }
}

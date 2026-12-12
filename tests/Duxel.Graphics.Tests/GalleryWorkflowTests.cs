using Duxel.Core;
using Duxel.Gallery;
using Duxel.Material3;

internal static class GalleryWorkflowTests
{
    internal static void Run(Action<bool, string> check)
    {
        using var locale = GalleryText.Use(GalleryLanguage.English);
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        ControlFontFixture.Configure(context);
        using var tree = new UiAccessibilityTree();
        context.SetAccessibilityTree(tree);
        using var gallery = new ObserverScreen(ObserverServices.CreateWindows());
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);

        void Frame(UiInputState? input = null)
        {
            context.NewFrame(new(.033f, new(1440, 1100), new(1, 1)), input ?? idle, new(0, 0, 1440, 1100), UiTextSettings.Default);
            context.Render(gallery);
            using var data = context.GetDrawData();
        }

        void Settle(int frames = 2)
        {
            for (var i = 0; i < frames; i++)
                Frame();
        }

        UiAccessibilityNode[] Visible() => tree.CaptureSnapshot().Elements.Select(element => element.Node)
            .Where(node => !node.Offscreen && node.Bounds.Width > 0 && node.Bounds.Height > 0).ToArray();
        bool Seen(string label) => Visible().Any(node => node.Name == label);
        UiAccessibilityNode Find(string name, UiAccessibilityRole? role = null)
        {
            var nodes = Visible();
            var hits = nodes.Where(node => node.Name == name && (role is null || node.Role == role)).ToArray();
            if (hits.Length != 1)
                throw new InvalidOperationException($"Expected one visible {name} ({role}), found {hits.Length}. " +
                    string.Join(", ", (hits.Length == 0 ? nodes : hits).Select(node => $"{node.Role}:{node.Name}")));
            return hits[0];
        }

        void Click(string label, UiAccessibilityRole? role = null)
        {
            var bounds = Find(label, role).Bounds;
            var point = new UiVector2(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
            Frame(idle with { MousePosition = point, LeftMouseDown = true, LeftMousePressed = true });
            Frame(idle with { MousePosition = point, LeftMouseReleased = true });
            Settle();
        }

        void Type(string text) => Frame(idle with { CharEvents = text.Select(character => new UiCharEvent(character)).ToArray() });
        float RowY(string task) => Find(task, UiAccessibilityRole.GridCell).Bounds.Y;
        bool IsTaskSelected(string task)
        {
            var cell = Find(task, UiAccessibilityRole.GridCell);
            return Visible().Single(node => node.Id == cell.ParentId).Selected == true;
        }

        Settle();
        if (!Seen("Project board · Fluent 2"))
            Click("Combined examples", UiAccessibilityRole.Button);
        check(Seen("Project board · Fluent 2") && Seen("Document library · Material 3") && Seen("Moonlake") &&
              !Seen("Moonlake · combined") && !Seen("Selection lists"),
            "combined menu names the three workflows and identifies both widget systems");
        Click("Project board · Fluent 2");
        check(gallery.SelectedPage == ProjectBoardPage.PageTitle && Seen("2 of 7 tasks complete") &&
              Seen("Draft the release notes") && Seen("Prepare the demo data"),
            "board shows the release progress and populated table");
        var firstTask = Find("Draft the release notes", UiAccessibilityRole.GridCell);
        var cells = Visible().Where(node => node.ParentId == firstTask.ParentId &&
            node.Role == UiAccessibilityRole.GridCell && node.Name != "Select row").OrderBy(node => node.Bounds.X).ToArray();
        var headers = new[] { "Task name", "Owner", "Priority", "Status" }.Select(text => Find(text, UiAccessibilityRole.Button)).ToArray();
        check(cells.Length == headers.Length && cells.Zip(headers).All(pair =>
                MathF.Abs(pair.First.Bounds.X - pair.Second.Bounds.X) < .5f &&
                MathF.Abs(pair.First.Bounds.Width - pair.Second.Bounds.Width) < .5f),
            "all four task column headings align with their data cells");

        Click("Verify the Linux build", UiAccessibilityRole.GridCell);
        Click("Task name", UiAccessibilityRole.Button);
        var ascending = RowY("Capture the gallery preview") < RowY("Verify the Linux build");
        check(IsTaskSelected("Verify the Linux build") && ascending, "name sorting reorders the grid and retains selection");
        Click("Task name, ascending", UiAccessibilityRole.Button);
        check(RowY("Capture the gallery preview") > RowY("Verify the Linux build") && IsTaskSelected("Verify the Linux build"),
            "clicking the same header reverses the visible ordering without losing selection");
        Click("Edit selected task", UiAccessibilityRole.Button);
        Settle(14);
        check(Find("Task name", UiAccessibilityRole.Edit).Value == "Verify the Linux build" &&
              Find("Notes", UiAccessibilityRole.Edit).Value == "Run the sample from a clean package cache.",
            "the details drawer loads the selected task and notes after sorting");
        Click("Cancel", UiAccessibilityRole.Button);
        Settle(14);
        Click("Open tasks", UiAccessibilityRole.Tab);
        check(!Seen("Prepare the demo data") && Seen("Verify the Linux build"), "open tasks excludes completed work");
        Click("Find a task", UiAccessibilityRole.SearchBox);
        Type("Linux");
        check(Seen("Verify the Linux build") && !Seen("Draft the release notes") && IsTaskSelected("Verify the Linux build"),
            "search narrows the status filter and keeps the selected task");
        Click("Complete selected task", UiAccessibilityRole.Button);
        check(!Seen("Verify the Linux build") && Seen("No tasks match these filters.") && Seen("3 of 7 tasks complete"),
            "completing a task updates the dashboard and removes it from the open filter");
        Click("Add task", UiAccessibilityRole.Button);
        Settle(14);
        Click("Save task", UiAccessibilityRole.Button);
        check(Seen("Enter a task name before saving.") && !Seen("Record the demo"), "blank task names keep the drawer open and display a validation message");
        Click("Task name", UiAccessibilityRole.Edit);
        Type("Record the demo");
        Click("Notes", UiAccessibilityRole.Edit);
        Type("Use the Linux build.");
        Click("Save task", UiAccessibilityRole.Button);
        Settle(14);
        check(Seen("Record the demo") && Seen("3 of 8 tasks complete"), "saving a new task reveals it even when the previous filter would hide it");
        Click("Record the demo", UiAccessibilityRole.GridCell);
        Click("Edit selected task", UiAccessibilityRole.Button);
        Settle(14);
        check(Find("Notes", UiAccessibilityRole.Edit).Value == "Use the Linux build.", "reopening a newly added task restores the saved notes");
        Click("Cancel", UiAccessibilityRole.Button);
        Settle(14);
        check(gallery.FullImplementationForPage(ProjectBoardPage.PageTitle).Contains("private void SaveTask()", StringComparison.Ordinal),
            "board source includes its actual data and editor behavior");

        Click("Document library · Material 3");
        check(gallery.SelectedPage == DocumentLibraryPage.PageTitle && Seen("Alpine lake weekend") &&
              Seen("2 of 4 trip documents available offline") && Seen("Walking route") && Seen("Expense tracker"),
            "library opens its trip overview and the newest documents");
        Click("Sort documents", UiAccessibilityRole.ComboBox);
        Click("Name A to Z");
        check(Seen("City guide") && Find("City guide", UiAccessibilityRole.Button).Bounds.Y <
              Find("Expense tracker", UiAccessibilityRole.Button).Bounds.Y, "library changes the visible list to name order");
        Click("Trip pack", UiAccessibilityRole.Tab);
        check(!Seen("City guide") && !Seen("Expense tracker") && Seen("Packing checklist"),
            "trip pack shows the selected documents while keeping the chosen sort");
        Click("Prepare trip pack");
        check(Seen("4 of 4 trip documents available offline") && Seen("Undo"), "bulk action makes every packed document available offline");
        Click("Undo", UiAccessibilityRole.Button);
        check(Seen("2 of 4 trip documents available offline"), "bulk undo restores the previous readiness");
        Click("Find a document", UiAccessibilityRole.Edit);
        Type("route");
        check(Seen("Walking route") && !Seen("Packing checklist"), "library search filters the active collection");
        Click("Available offline", UiAccessibilityRole.Checkbox);
        Click("Walking route", UiAccessibilityRole.Button);
        Settle(22);
        Click("Keep available offline", UiAccessibilityRole.Switch);
        Click("Cancel", UiAccessibilityRole.Button);
        Settle(22);
        check(Seen("Walking route"), "cancelling the detail sheet keeps the saved offline setting");
        Click("Walking route", UiAccessibilityRole.Button);
        Settle(22);
        check(Find("Keep available offline", UiAccessibilityRole.Switch).Checked == true &&
              Find("Include in trip pack", UiAccessibilityRole.Switch).Checked == true,
            "opening details again restores the saved offline and trip pack settings");
        Click("Keep available offline", UiAccessibilityRole.Switch);
        Click("Save", UiAccessibilityRole.Button);
        Settle(22);
        check(!Seen("Walking route") && Seen("No documents match these filters.") && Seen("Undo"),
            "saving updates the filtered list and offers undo");
        Click("Undo", UiAccessibilityRole.Button);
        check(Seen("Walking route") && Seen("2 of 4 trip documents available offline"),
            "undo restores the document to its previous offline group");
        Click("Clear filters", UiAccessibilityRole.Button);
        check(Seen("Packing checklist") && !Seen("City guide"), "clearing search and filters keeps the trip pack tab selected");
        check(gallery.FullImplementationForPage(DocumentLibraryPage.PageTitle).Contains("private void PrepareTripPack()", StringComparison.Ordinal),
            "library source includes the actual trip pack operation");
    }

    internal static void CaptureWorkspaces(string directory, Action<bool, string> check)
    {
        using var locale = GalleryText.Use(GalleryLanguage.Korean);
        foreach (var (width, height, label) in new[] { (1440, 1040, "wide"), (800, 980, "narrow") })
        {
            using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, height));
            fixture.Context.SetDesign(width >= 1000 ? UiCompiledDesign.Windows11Dark : UiCompiledDesign.Windows11);
            using var tree = new UiAccessibilityTree();
            fixture.Context.SetAccessibilityTree(tree);
            using var gallery = new ObserverScreen(ObserverServices.CreateWindows());
            foreach (var (page, name) in new[] { (ProjectBoardPage.PageTitle, "project-board"), (DocumentLibraryPage.PageTitle, "document-library") })
            {
                gallery.SelectedPage = page;
                void Draw(UiImmediateContext ui)
                {
                    ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, height), ui.GetStyle().WindowBg);
                    gallery.Render(ui);
                }
                fixture.Capture(Draw);
                var pixels = fixture.Capture(Draw);
                fixture.WriteCapturePng(Path.Combine(directory, $"{name}-{label}.png"), pixels);
                var nodes = tree.CaptureSnapshot().Elements.Select(element => element.Node).Where(node => !node.Offscreen).ToArray();
                var markers = page == ProjectBoardPage.PageTitle
                    ? new[] { "Release checklist", "Add task", "Release tasks" }
                    : new[] { "Alpine lake weekend", "Find a document", "Sort documents" };
                var markersVisible = markers.Select(GalleryText.Get).All(marker => nodes.Any(node => node.Name == marker &&
                    node.Bounds is { Width: > 0, Height: > 0 } bounds && bounds.X >= 0 && bounds.X + bounds.Width <= width + 1));
                check(markersVisible, $"{name}: Korean heading and key controls fit at {width} DIP");
            }
        }
    }

    internal static void RunCarouselOutline(string directory, Action<bool, string> check)
    {
        var border = new UiColor(230, 21, 97);
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(530, 220));
        fixture.Context.SetDesign(Material3Theme.Dark);

        UiWidget Card() => Material.OutlinedCard("Garden path", Material.Text("Evening"),
            new Material3CardOptions(Border: new(2, border)));
        using var outside = Dux.SizedBox(Card(), width: 228, height: 150);
        UiWidget Nested(UiWidget card) => Dux.ScrollView(Dux.Row(new(Spacing: 12, MainAxisSize: UiMainAxisSize.Min),
                Material.HorizontalUncontainedCarousel("Photo collection", new UiState<int>(0).Binding,
                    [card, Material.Card("Forest", Material.Text("Afternoon"))], itemWidth: 228, width: 410, height: 150, itemSpacing: 8,
                    reducedMotion: true),
                Dux.SizedBox(Material.ElevatedCard("Harbor", Material.Text("Recent activity")), width: 260, height: 150)),
                new(UiScrollAxis.Horizontal, Width: 470, Height: 178));
        using var nested = Nested(Card());
        using var previousMask = Nested(Material.CarouselItem(Card(), cornerRadius: 24));

        byte[] Capture(UiWidget widget) => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            widget.Render(ui);
        });
        var control = Capture(outside);
        Capture(previousMask);
        var clipped = Capture(previousMask);
        fixture.WriteCapturePng(Path.Combine(directory, "nested-carousel-previous-mask.png"), clipped);
        Capture(nested);
        var result = Capture(nested);
        fixture.WriteCapturePng(Path.Combine(directory, "nested-carousel-outline.png"), result);
        bool IsBorder(byte[] pixels, int x, int y)
        {
            var index = (y * 530 + x) * 4;
            return pixels[index] == 230 && pixels[index + 1] == 21 && pixels[index + 2] == 97;
        }
        (int Left, int Top, int Right, int Bottom) Bounds(byte[] pixels)
        {
            var left = 530;
            var top = 220;
            var right = 0;
            var bottom = 0;
            for (var y = 0; y < 220; y++)
            for (var x = 0; x < 530; x++)
            {
                if (!IsBorder(pixels, x, y))
                    continue;
                left = Math.Min(left, x);
                top = Math.Min(top, y);
                right = Math.Max(right, x + 1);
                bottom = Math.Max(bottom, y + 1);
            }
            return (left, top, right, bottom);
        }
        int Count(byte[] pixels, (int Left, int Top, int Right, int Bottom) bounds, bool right, bool bottom)
        {
            var xStart = right ? bounds.Right - 20 : bounds.Left;
            var yStart = bottom ? bounds.Bottom - 20 : bounds.Top;
            var count = 0;
            for (var y = yStart; y < yStart + 20; y++)
                for (var x = xStart; x < xStart + 20; x++)
                    if (IsBorder(pixels, x, y))
                        count++;
            return count;
        }
        var controlBounds = Bounds(control);
        var clippedBounds = Bounds(clipped);
        var resultBounds = Bounds(result);
        check(controlBounds.Right - controlBounds.Left >= 200 && clippedBounds.Right - clippedBounds.Left >= 200 &&
              resultBounds.Right - resultBounds.Left >= 200, "the compared carousel cards have two visible side edges");
        foreach (var right in new[] { false, true })
        foreach (var bottom in new[] { false, true })
        {
            var expected = Count(control, controlBounds, right, bottom);
            var before = Count(clipped, clippedBounds, right, bottom);
            var actual = Count(result, resultBounds, right, bottom);
            check(expected > 5 && before < expected - 3 && actual >= expected - 3,
                $"nested carousel {(bottom ? "bottom" : "top")} {(right ? "right" : "left")} corner preserves its stroke ({before} before, {actual} fixed, {expected} standalone pixels)");
        }
    }
}

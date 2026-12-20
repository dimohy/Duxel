using System;
using Duxel.Core;
using Duxel.Gallery;
using static ImmediateSampleSection;

public sealed partial class SampleScreen
{
    private void AddContainers()
    {
        const string navigation = "Menus and navigation", layout = "Layout and tables";
        {
            int action = 0;
            bool guides = false;
            Add(navigation, "BeginMenuBar BeginMainMenuBar BeginMenu MenuItem", Define("Menu commands", ui =>
            {
                if (UseEmbeddedMenuBar ? ui.BeginMenuBar() : ui.BeginMainMenuBar())
                {
                    if (ui.BeginMenu("File"))
                    {
                        if (ui.MenuItem("New")) action++;
                        if (ui.MenuItem("Reset", enabled: action != 0)) action = 0;
                        ui.EndMenu();
                    }
                    if (ui.BeginMenu("View"))
                    {
                        if (ui.MenuItem("Guides", guides)) guides = !guides;
                        ui.EndMenu();
                    }
                    if (UseEmbeddedMenuBar) ui.EndMenuBar();
                    else ui.EndMainMenuBar();
                }
                ui.Value("New", action);
                ui.Value("Guides", guides);
                if (guides) ui.Separator();
            }, () => (UseEmbeddedMenuBar, action, guides), () =>
                $"bool UseEmbeddedMenuBar = {Boolean(UseEmbeddedMenuBar)};\nint action = {action};\nbool guides = {Boolean(guides)};"));
        }
        {
            bool details = true;
            Add(navigation, "CollapsingHeader TreeNode TreeNodeEx TreeNodeV TreeNodeExV TreeNodePush TreePush",
                Define("Trees and sections", ui =>
                {
                    if (ui.CollapsingHeader("Project", UiTreeNodeFlags.DefaultOpen))
                    {
                        if (ui.TreeNode("Assets", true))
                        {
                            if (ui.TreeNodeEx("Images", UiTreeNodeFlags.DefaultOpen))
                            {
                                ui.BulletText("Duxel.png");
                                ui.TreePop();
                            }
                            ui.TreePop();
                        }
                        if (ui.TreeNodeV("Page {0}", 1))
                        {
                            ui.Text("Alpha");
                            ui.TreePop();
                        }
                        if (ui.TreeNodeExV("Page {0}", UiTreeNodeFlags.DefaultOpen, 2))
                        {
                            ui.Text("Beta");
                            ui.TreePop();
                        }
                    }
                    if (ui.TreeNodePush("Settings"))
                    {
                        ui.TreePush("More");
                        ui.Toggle("Details", ref details);
                        ui.TreePop();
                        ui.TreePop();
                    }
                    if (details) ui.Text("Duxel / Assets / Images");
                }, () => details, () => $"bool details = {Boolean(details)};"));
        }
        {
            bool extra = false;
            float scale = .5f;
            int level = 4;
            Add(navigation, "BeginTabBar BeginTabItem TabItemButton SetTabItemClosed", Define("Tabs and actions", ui =>
            {
                if (ui.BeginTabBar("Pages"))
                {
                    if (ui.BeginTabItem("Scale"))
                    {
                        ui.SetNextItemWidth(Math.Min(240, ui.GetContentRegionAvail().X - 70));
                        ui.SliderFloat("Scale", ref scale, 0, 1, .05f, "0.00");
                        ui.EndTabItem();
                    }
                    if (ui.BeginTabItem("Level"))
                    {
                        ui.SetNextItemWidth(Math.Min(240, ui.GetContentRegionAvail().X - 70));
                        ui.SliderInt("Level", ref level, 0, 10);
                        ui.EndTabItem();
                    }
                    if (extra && ui.BeginTabItem("Info"))
                    {
                        ui.Text($"Scale {scale:F2}    Level {level}");
                        ui.EndTabItem();
                    }
                    if (ui.TabItemButton(extra ? "−" : "+"))
                    {
                        extra = !extra;
                        if (!extra) ui.SetTabItemClosed("Info");
                    }
                    ui.EndTabBar();
                }
            }, () => (extra, scale, level), () =>
                $"bool extra = {Boolean(extra)};\nfloat scale = {Number(scale)};\nint level = {level};"));
        }
        {
            int count = 0;
            Add(layout, "BeginGroup BeginRow SameLine Columns NextColumn", Define("Rows and columns", ui =>
            {
                ui.BeginGroup();
                ui.Text("A");
                if (ui.Button("+1")) count++;
                ui.EndGroup();
                ui.SameLine(20);
                ui.BeginGroup();
                ui.Text("B");
                if (ui.Button("+2")) count += 2;
                ui.EndGroup();
                ui.BeginRow();
                if (ui.Button("−1")) count--;
                if (ui.Button(GalleryText.Get("Reset"))) count = 0;
                ui.EndRow();
                ui.Separator();
                ui.Columns(2, true);
                ui.Text("Total");
                ui.NextColumn();
                ui.Text($"{count}");
                ui.Columns(1);
            }, () => count, () => $"int count = {count};"));
        }
        {
            bool open = false;
            int item = 0;
            Add(layout, "BeginChild BeginWindow", Define("Scrolling and windows", ui =>
            {
                if (ui.BeginChild("Items", new(0, ui.GetFrameHeightWithSpacing() * 4), true))
                {
                    for (int i = 0; i < 14; i++)
                        if (ui.Button($"Item {i + 1}")) item = i;
                }
                ui.EndChild();
                ui.Value("Item", item + 1);
                if (ui.Button("BeginWindow"))
                {
                    ui.SetNextWindowSize(new(240, 155));
                    ui.SetWindowOpen("Inspector", true);
                    open = true;
                }
                if (open)
                {
                    ui.BeginWindow("Inspector");
                    ui.Value("Item", item + 1);
                    if (ui.Button(GalleryText.Get("Close"))) open = false;
                    ui.EndWindow();
                    open &= ui.GetWindowOpen("Inspector");
                }
            }, () => (open, item), () => $"bool open = {Boolean(open)};\nint item = {item};"));
        }
        {
            float ratio = .4f;
            Add(layout, "Splitter", Define("Resizable panes", ui =>
            {
                var p = ui.GetCursorScreenPos();
                var area = new UiRect(p.X, p.Y, ui.GetContentRegionAvail().X, 96);
                var split = ui.Splitter("Splitter", area, ref ratio, new(UiSplitDirection.Columns, 58, 58, 12, .4f));
                ui.DrawTextAligned(split.First, $"{ratio:P0}", ui.GetStyle().Text,
                    UiItemHorizontalAlign.Center, UiItemVerticalAlign.InkCenter);
                ui.DrawTextAligned(split.Second, $"{1 - ratio:P0}", ui.GetStyle().Text,
                    UiItemHorizontalAlign.Center, UiItemVerticalAlign.InkCenter);
                ui.Dummy(new(area.Width, area.Height));
                if (ui.Button(GalleryText.Get("Reset"))) ratio = .4f;
            }, () => ratio, () => $"float ratio = {Number(ratio)};"));
        }
        {
            bool[] enabled = [false, false, true, false];
            Add(layout, "BeginTable TableHeadersRowSortable TableGetSortSpecs TableNextRow TableNextColumn",
                Define("Sortable table", ui =>
                {
                    if (ui.BeginTable("Scores", 3, UiTableFlags.Borders | UiTableFlags.RowBg | UiTableFlags.Sortable))
                    {
                        ui.TableSetupColumn("ID");
                        ui.TableSetupColumn("XP");
                        ui.TableSetupColumn("On");
                        ui.TableSetupScrollFreeze(0, 1);
                        ui.TableHeadersRowSortable();
                        Span<int> order = [0, 1, 2, 3];
                        if (ui.TableGetSortSpecs(out int column, out bool ascending))
                        {
                            int Key(int i) => column switch { 1 => 40 - 10 * i, 2 => enabled[i] ? 1 : 0, _ => i };
                            for (int i = 1; i < order.Length; i++)
                                for (int j = i; j > 0 && (Key(order[j - 1]) - Key(order[j])) * (ascending ? 1 : -1) > 0; j--)
                                    (order[j - 1], order[j]) = (order[j], order[j - 1]);
                        }
                        foreach (int i in order)
                        {
                            ui.TableNextRow();
                            ui.Text($"#{i + 1}");
                            ui.TableNextColumn();
                            ui.Text($"{40 - 10 * i}");
                            ui.TableNextColumn();
                            ui.Checkbox($"##row{i}", ref enabled[i]);
                        }
                        ui.EndTable();
                    }
                }, () => (enabled[0], enabled[1], enabled[2], enabled[3]), () =>
                    $"bool[] enabled = {ImmediateSampleSection.Array(enabled, Boolean)};"));
        }
        {
            int headings = 0;
            Add(layout, "TableHeadersRow TableAngledHeadersRow TableHeader TableRowBg TableRowBgAlternating TableCellBg TableRowSeparator",
                Define("Headers and cells", ui =>
                {
                    ui.RadioButton("Row", ref headings, 0);
                    ui.SameLine();
                    ui.RadioButton("Angle", ref headings, 1);
                    ui.SameLine();
                    ui.RadioButton("Cell", ref headings, 2);
                    if (ui.BeginTable("Inventory", 2, UiTableFlags.Borders))
                    {
                        ui.TableSetupColumn("Name");
                        ui.TableSetupColumn("XP");
                        if (headings == 0) ui.TableHeadersRow();
                        else if (headings == 1) ui.TableAngledHeadersRow();
                        else
                        {
                            ui.TableHeader("Name");
                            ui.TableHeader("XP");
                        }
                        ui.TableNextRow();
                        ui.TableRowBg(ui.GetStyle().Header);
                        ui.Text("Alpha");
                        ui.TableNextColumn();
                        ui.Text("100");
                        ui.TableNextRow();
                        ui.TableRowSeparator(ui.GetStyle().Button);
                        ui.Text("Beta");
                        ui.TableNextColumn();
                        ui.TableCellBg(ui.GetStyle().HeaderHovered);
                        ui.Text("75");
                        ui.TableNextRow();
                        ui.TableRowBgAlternating(ui.GetStyle().Header, ui.GetStyle().FrameBg);
                        ui.Text("Gamma");
                        ui.TableNextColumn();
                        ui.Text("50");
                        ui.EndTable();
                    }
                }, () => headings, () => $"int headings = {headings};"));
        }
        {
            int hits = 0;
            Add(layout, "BeginWindowCanvas DrawLayerCardSkeleton DrawLayerCard DrawLayerCardInteractive DrawKeyValueRow DrawTextAligned DrawTextAlignedWithShortCache",
                Define("Canvas and cards", ui =>
                {
                    if (ui.BeginChild("Cards", new(0, 216)))
                    {
                        var canvas = ui.BeginWindowCanvas();
                        var size = new UiVector2(canvas.Width - 12, 62);
                        var style = ui.GetStyle();
                        const UiItemVerticalAlign center = UiItemVerticalAlign.InkCenter;
                        ui.DrawLayerCardSkeleton(canvas, new(6, 4), size, style.Button, out var header, out var body, style.FrameBg);
                        ui.DrawTextAligned(header, "  Skeleton", style.ButtonText, verticalAlign: center);
                        ui.DrawTextAlignedWithShortCache(body, "  Duxel", style.Text, verticalAlign: center);
                        ui.DrawLayerCard(canvas, new(6, 74), size, style.Button, null, out header, out body,
                            out bool hit, style.FrameBg, hitTestId: "A");
                        ui.DrawTextAligned(header, "  Card", style.ButtonText, verticalAlign: center);
                        if (hit) hits++;
                        ui.DrawKeyValueRow(body, "ID", "A", valueColor: style.Text);
                        ui.DrawLayerCardInteractive(canvas, new(6, 144), size, style.Button, null, out header, out body,
                            out var pointer, style.FrameBg, hitTestId: "B");
                        ui.DrawTextAligned(header, "  Interactive", style.ButtonText, verticalAlign: center);
                        if (pointer.Clicked) hits++;
                        ui.DrawKeyValueRow(body, "ID", "B", pointer.Hovered, valueColor: style.Text);
                        ui.EndWindowCanvas();
                    }
                    ui.EndChild();
                    ui.Value("Hits", hits);
                }, () => hits, () => $"int hits = {hits};"));
        }
    }
}

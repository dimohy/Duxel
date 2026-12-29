namespace Duxel.Gallery;

internal sealed record GalleryYamlLesson(string File, string Title, string Hint, string[] Apis)
{
    internal string Read() => GallerySample.LocalizeYaml(GalleryPageSource.ReadAsset(File + ".duxel"));

    private static readonly string[] CommonApis =
    [
        "Widget.Button", "Widget.Checkbox", "Widget.Switch", "Widget.TextField", "Widget.Select",
        "Widget.RadioGroup", "Widget.SegmentedControl", "Widget.Slider", "Widget.ProgressBar", "Widget.Text"
    ];

    // Each entry points to a real .duxel resource, never a generated approximation of a C# call.
    internal static readonly GalleryYamlLesson[] All =
    [
        new("GalleryNote", "A live note", "Start with Column and Button. No imports are needed. Type a note and switch themes.",
            ["Fluent.Button", "Fluent.Input", "Fluent.Text", "Dux.Column", "Widget.Text", "Widget.TextField", "Widget.Button"]),
        new("GallerySettings", "Linked settings", "Set Level to 70 or change step. The slider and progress bar read the same state.",
            ["Fluent.Switch", "Fluent.Checkbox", "Fluent.Slider", "Fluent.ProgressBar", "Fluent.Card", "Fluent.Divider", "Fluent.Badge"]),
        new("GalleryMarkdown", "A formatted label", "Edit the words between ** or change the color. The whole label wraps as one paragraph.",
            ["Dux.MarkdownLabel", "Dux.InlineText"]),
        new("GalleryTextEditor", "Editing a document", "Edit the two fields in the preview. Change the text style or the height in YAML.",
            ["Fluent.TextField", "Fluent.Textarea"]),
        new("GallerySupport", "Reply editor", "Type a draft to see what the callback can read. The C# example keeps separate drafts for each ticket.",
            ["Fluent.Textarea", "Fluent.Button"]),
        new("GalleryChoices", "Shared selection", "Change one choice. Match the item values to keep all three controls in sync.",
            ["Fluent.Dropdown", "Fluent.Combobox", "Fluent.Select"]),
        new("GallerySearch", "Search and tabs", "Add a label to the tab list. Type a query to see the value below it.",
            ["Fluent.SearchBox", "Fluent.TabList"]),
        new("GalleryMenu", "A controlled menu", "Flip the switch to open the menu. Edit choices to change the commands.",
            ["Fluent.Menu", "Dux.Menu"]),
        new("GalleryFlex", "Flexible rows", "Change the padding and flex values. Drag the divider to see which child takes the extra space.",
            ["Dux.Row", "Dux.Padding", "Dux.Expanded", "Dux.Flexible", "Dux.FlexSpacer"]),
        new("GalleryGrid", "Wrap and grid", "Change columns to 1 or 3. Compare the grid with the labels that wrap to fit.",
            ["Dux.Wrap", "Dux.UniformGrid"]),
        new("GalleryScroll", "A scrollable panel", "Increase the height until all the controls fit without scrolling.",
            ["Dux.ScrollView", "Dux.SizedBox"]),
        new("GalleryMotion", "Move a button", "Toggle the switch, then try a different rotation or durationMs.",
            ["Dux.Animate", "Dux.Stack"]),
        new("GalleryYamlComponents", "Connection cards", "Each card has its own pin. The switches below share the connection bindings.",
            ["GalleryYamlComponents"]),
        new("StatusCard", "A reusable component", "Edit the card layout. The gallery supplies sample inputs for the component.",
            ["StatusCard"]),
        new("GalleryMaterialForm", "Material form", "Edit Name and compare the filled and outlined fields. A button reports its callback name.",
            ["Material.TextField", "Material.OutlinedTextField", "Material.Switch", "Material.Text"]),
        new("GalleryMaterialActions", "Material buttons", "Change a label or onClick. Activate buttons to inspect which callback each one invokes.",
            ["Material.Button", "Material.ElevatedButton", "Material.FilledTonalButton", "Material.OutlinedButton", "Material.TextButton", "Material.IconButton", "Material.FloatingActionButton"]),
        new("GalleryMaterialFilters", "Material filters", "Select a chip and watch the checkbox. Give them different bindings to make them independent.",
            ["Material.FilterChip", "Material.ElevatedFilterChip", "Material.Checkbox", "Material.HorizontalDivider", "Material.AssistChip", "Material.SuggestionChip"]),
        new("GalleryMaterialProgress", "Two progress indicators", "Move the slider and compare both indicators. Progress runs from 0 to 1.",
            ["Material.Slider", "Material.LinearProgressIndicator", "Material.CircularProgressIndicator"]),
        new("GalleryMaterialPages", "Tabs and pages", "Switch pages, enter a note and come back. Page numbers start at 0.",
            ["Material.NavigationBar", "Material.PrimaryTabRow", "Dux.PageSwitch"]),
        new("GalleryMaterialCards", "Three card styles", "Compare the three surfaces, then move the switch to another card.",
            ["Material.Card", "Material.ElevatedCard", "Material.OutlinedCard"]),
        new("GalleryMaterialList", "An app bar and list", "Edit the headlines and trailing icon. Activate the first row to see its callback.",
            ["Material.TopAppBar", "Material.ListItem", "Material.Icon", "Material.Badge"]),
        new("GalleryMaterialDate", "Selecting a date", "Select a date to see the stored value. Edit the label to name the field.",
            ["Material.DatePicker"]),
        new("GalleryMaterialTime", "Two time editors", "Change the time in either control. The shared value counts minutes since midnight.",
            ["Material.TimePicker", "Material.TimeInput"]),
        new("MaterialShaderText", "Shader text", "Change the size or stroke. The gallery supplies the shader brush from C#.",
            ["Material.ProvideTextStyle"]),
        new("GalleryOrder", "Café pickup", "Enter a pickup name and select a cup option. Review order shows which callback runs. The C# example calculates the discount and prepares a receipt.",
            ["Material.Button", "Material.OutlinedTextField", "Material.Switch"]),
        new("CustomCarouselViewport", "Nested carousel", "Adjust the item width and drag a card into the outer scrolling area.",
            ["DemoScroll.HorizontalViewport", "Material.HorizontalCenteredHeroCarousel", "Material.HorizontalUncontainedCarousel"]),
        new("CustomVerticalViewport", "Nested scrolling", "Adjust the viewport height and compare the two scroll regions.",
            ["DemoScroll.VerticalViewport", "Material.ScrollableAppBars"]),
        .. CommonApis.Select(static api => new GalleryYamlLesson(
            "GalleryWidget" + api[SharedControlPage.Prefix.Length..], api,
            SharedControlPage.Usage, [api])),
        new("GalleryWidgetThemes", SharedWidgetsPage.PageTitle, "Choose a widget theme above the editor and try changing the controls.", CommonApis),
        .. GlassGallery.All.Select(static entry =>
            new GalleryYamlLesson("GalleryGlass" + entry.Name, entry.Page, entry.Description, entry.Apis)),
        .. DeskGallery.All.Select(static entry =>
            new GalleryYamlLesson("GalleryDesk" + entry.Name, entry.Page, entry.Description, entry.Apis))
    ];

    internal static GalleryYamlLesson? For(string page, IReadOnlyList<string> apis) => page switch
    {
        _ when page.StartsWith(SharedControlPage.Prefix, StringComparison.Ordinal) => All.First(l => l.Title == page),
        SharedWidgetsPage.PageTitle => All.First(l => l.File == "GalleryWidgetThemes"),
        OrderDeskPage.PageTitle => All.First(l => l.File == "GalleryOrder"),
        SupportInboxPage.PageTitle => All.First(l => l.File == "GallerySupport"),
        "위젯 배치" or "Animation" => All.First(l => l.File == "GalleryMotion"),
        "CodeEditor" or "CodeView" => All[0],
        YamlComponentsPage.Title => All.First(l => l.File == "GalleryYamlComponents"),
        "Material 3 / Carousel in a custom viewport" => All.First(l => l.File == "CustomCarouselViewport"),
        "Material 3 / App bar in a custom vertical viewport" => All.First(l => l.File == "CustomVerticalViewport"),
        "Material 3" => All.First(l => l.File == "GalleryMaterialForm"),
        _ => apis.Select(api => All.FirstOrDefault(l => l.Apis.Contains(api))).FirstOrDefault(l => l is not null)
    };
}

using System.Runtime.CompilerServices;
using Duxel.Core;
using Duxel.Material3;
using Duxel.Samples;
using Duxel.Svg;

namespace Duxel.Gallery;

internal static class MaterialWidgetExamples
{
    private const string Actions = "Material buttons and chips";
    private const string Input = "Material input and selection";
    private const string Navigation = "Material navigation and app bars";
    private const string Surfaces = "Material content and surfaces";
    private const string Feedback = "Material feedback and progress";
    private const string Time = "Material date and time";
    private const string Styles = "Material theme and typography";
    private const string ClickDescription = "Activate the control to see its callback update the preview.";
    private const string BindingDescription = "Change the selection and watch the bound value update.";
    private const string NavigationDescription = "Select a destination with the pointer or keyboard.";
    private const string SurfaceDescription = "Compare the content, spacing, and colors in both themes.";
    private const string FieldDescription = "Edit the value and compare the field's resting and focused states.";
    private const string OverlayDescription = "Open the surface and dismiss it with the available controls.";
    private const string DateDescription = "Use the calendar or clock to change the bound date or time.";
    private const string ProgressDescription = "Move the slider to change progress. The second indicator runs without a fixed value.";
    private const string Imports = "using Duxel.Core;\nusing Duxel.Material3;";
    private static readonly UiState<string> ProcessedSelection = new("");

    internal static UiTextProcessingAction[] CreateTextProcessingActions() =>
        [new(GalleryText.Get("Count selected characters"), request =>
            ProcessedSelection.Value = GalleryText.Format("Selected characters: {0}",
                new System.Globalization.StringInfo(request.Text).LengthInTextElements))];

    internal static IUiSmartTextClassificationProvider CreateSmartTextClassifier() =>
        new DemoTextClassification(
            new(GalleryText.Get("Show meeting place"), request => ProcessedSelection.Value = GalleryText.Format("Meeting place: {0}", request.Text)),
            new(GalleryText.Get("Count words in address"), request => ProcessedSelection.Value = GalleryText.Format("Address words: {0}",
                request.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length)));

    internal static IReadOnlyList<MaterialWidgetExample> All { get; } =
    [
        SizedButtonSample(nameof(Material.Button), Material.Button),
        SizedButtonSample(nameof(Material.ElevatedButton), Material.ElevatedButton),
        SizedButtonSample(nameof(Material.FilledTonalButton), Material.FilledTonalButton),
        SizedButtonSample(nameof(Material.OutlinedButton), Material.OutlinedButton),
        SizedButtonSample(nameof(Material.TextButton), Material.TextButton),
        ChipActionSample(nameof(Material.AssistChip), Material.AssistChip),
        ChipActionSample(nameof(Material.ElevatedAssistChip), Material.ElevatedAssistChip),
        ChipActionSample(nameof(Material.SuggestionChip), Material.SuggestionChip),
        ChipActionSample(nameof(Material.ElevatedSuggestionChip), Material.ElevatedSuggestionChip),
        ExpressiveIconActionSample(nameof(Material.IconButton), Material.IconButton),
        ExpressiveIconActionSample(nameof(Material.FilledIconButton), Material.FilledIconButton),
        ExpressiveIconActionSample(nameof(Material.FilledTonalIconButton), Material.FilledTonalIconButton),
        ExpressiveIconActionSample(nameof(Material.OutlinedIconButton), Material.OutlinedIconButton),
        Demo(nameof(Material.FloatingActionButton), Actions, "Compare the standard FAB with a custom shape, colors, and lower elevation.", () =>
        {
            var status = new UiState<string>("");
            return Dux.Column(new UiFlexOptions(Spacing: 20),
                Dux.Row(new UiFlexOptions(Spacing: 24, MainAxisSize: UiMainAxisSize.Min),
                    Material.FloatingActionButton(GalleryText.Get("Apply"), Material3Symbol.Add,
                        () => status.Value = GalleryText.Get("Changes saved")),
                    Material.FloatingActionButton(GalleryText.Get("More options"),
                        () => status.Value = GalleryText.Get("More options"),
                        new Material3FabOptions(Icon: Material.Icon(Material3Symbol.More, 28),
                            Polygon: new(sides: 6), ContainerColor: new(26, 84, 89),
                            ContentColor: new(220, 255, 242), Elevation: Material3FabElevation.Lowered))),
                Material.Text(() => status.Value));
        }),
        Demo(nameof(Material.SmallFloatingActionButton), Actions, "The 40 DIP surface has a 48 DIP target. Press just outside the colored edge.", () =>
        {
            var status = new UiState<string>("");
            return Dux.Column(new UiFlexOptions(Spacing: 16),
                Material.SmallFloatingActionButton(GalleryText.Get("Apply"), Material3Symbol.Add,
                    () => status.Value = GalleryText.Get("Changes saved")),
                Material.Text(() => status.Value));
        }),
        IconActionSample(nameof(Material.MediumFloatingActionButton), Material.MediumFloatingActionButton),
        IconActionSample(nameof(Material.LargeFloatingActionButton), Material.LargeFloatingActionButton),
        Demo(nameof(Material.ExtendedFloatingActionButton), Actions, "Compare a text-only button with one whose label you can hide.", () =>
        {
            var expanded = new UiState<bool>(true);
            var status = new UiState<string>("");
            var interaction = new UiInteractionSource();
            return Material.RippleTheme(Dux.Column(new UiFlexOptions(Spacing: 16),
                Material.Switch(GalleryText.Get("Show FAB label"), expanded.Binding),
                Material.Text(GalleryText.Get("Use Tab or hold either button to compare the two outlines.")),
                Material.ExtendedFloatingActionButton(GalleryText.Get("Apply"),
                    () => status.Value = GalleryText.Get("Changes saved"),
                    new Material3FabOptions(InteractionSource: interaction) { TextOnly = true }),
                Material.ExtendedFloatingActionButton(GalleryText.Get("More options"),
                    () => status.Value = GalleryText.Get("More options"),
                    new Material3FabOptions(Icon: Material.Icon(Material3Symbol.More),
                        Content: Material.Text(GalleryText.Get("More options")),
                        CornerRadius: 28, ContainerColor: new(91, 54, 133),
                        ContentColor: new(255, 241, 255), Expanded: expanded.Binding, InteractionSource: interaction)),
                Material.Text(() => status.Value)), new(Focus: Material3RippleFocus.InsetRing));
        }) with { ApiText = "Material.ExtendedFloatingActionButton · Material3FabOptions · UiInteractionSource" },
        ExtendedFabSample(nameof(Material.SmallExtendedFloatingActionButton), Material.SmallExtendedFloatingActionButton,
            Material.SmallExtendedFloatingActionButton),
        ExtendedFabSample(nameof(Material.MediumExtendedFloatingActionButton), Material.MediumExtendedFloatingActionButton,
            Material.MediumExtendedFloatingActionButton),
        ExtendedFabSample(nameof(Material.LargeExtendedFloatingActionButton), Material.LargeExtendedFloatingActionButton,
            Material.LargeExtendedFloatingActionButton),
        Demo(nameof(Material.AnimateFloatingActionButton), Actions, "Show or hide the FAB to see it scale toward the trailing edge and fade out.", () =>
        {
            var visible = new UiState<bool>(true);
            var status = new UiState<string>("");
            return Dux.Column(new UiFlexOptions(Spacing: 16),
                Material.Switch(GalleryText.Get("Show floating action button"), visible.Binding),
                Material.AnimateFloatingActionButton(
                    Material.SmallFloatingActionButton(GalleryText.Get("Apply"), Material3Symbol.Add,
                        () => status.Value = GalleryText.Get("Changes saved")),
                    visible.Binding, new Material3FabVisibilityOptions(Alignment: new(1, 1))),
                Material.Text(() => status.Value));
        }) with { IsWidget = false },
        Demo(nameof(Material.ToggleFloatingActionButton), Actions, "Press both buttons to compare shape, color, ripple and shadow during the transition.", () =>
        {
            var active = new UiState<bool>(false);
            var custom = new UiState<bool>(false);
            return Dux.Row(new UiFlexOptions(Spacing: 20, MainAxisSize: UiMainAxisSize.Min),
                Material.ToggleFloatingActionButton(GalleryText.Get("Quick actions"), active.Binding, Material3FloatingActionButtonSize.Medium),
                Material.ToggleFloatingActionButton(GalleryText.Get("More options"), custom.Binding,
                    new Material3ToggleFabOptions(
                        Unchecked: new(Size: 76, CornerRadius: 12, ContainerColor: new(27, 76, 104),
                            IconSize: 30, IconColor: new(255, 239, 215), Symbol: Material3Symbol.More),
                        Checked: new(Size: 54, CornerRadius: 26, ContainerColor: new(111, 52, 114),
                            IconSize: 20, IconColor: new(255, 243, 255)),
                        Alignment: new(-1, 1)) { UseAnimatedTarget = true },
                    (progress, frame) => frame with { CornerRadius = frame.CornerRadius + 8 * MathF.Sin(MathF.PI * progress) }));
        }),
        Demo(nameof(Material.FloatingActionButtonMenu), Actions, "Open the inline menu to see the actions appear one by one. Use Down Arrow or Tab to move to the actions.", () =>
        {
            var open = new UiState<bool>(false);
            var last = new UiState<string>("");
            var recent = GalleryText.Get("Recent activity");
            var downloaded = GalleryText.Get("Downloaded only");
            return Dux.Column(new UiFlexOptions(Spacing: 8),
                Material.Surface(Dux.SizedBox(Material.FloatingActionButtonMenu(GalleryText.Get("Quick actions"), open.Binding,
                    entries:
                    [
                        new("all", GalleryText.Get("All files"), Icon: Material.Icon(Material3Symbol.Menu)),
                        new("recent", recent, Material.Text(recent, Material3TextStyle.TitleMediumEmphasized),
                            Dux.Row(new UiFlexOptions(Spacing: 3, MainAxisSize: UiMainAxisSize.Min),
                                Material.Icon(Material3Symbol.More), Material.Badge("3")),
                            ContainerColor: new(28, 78, 107), ContentColor: new(255, 240, 219)),
                        new("downloads", downloaded, Icon: Material.Icon(Material3Symbol.Check))
                    ],
                    onSelect: value => last.Value = value switch { "recent" => recent, "downloads" => downloaded, _ => GalleryText.Get("All files") },
                    layout: new(UiCrossAxisAlignment.End)), width: 350, height: 260)),
                Material.Text(() => last.Value));
        }),
        Demo(nameof(Material.FloatingActionButtonMenuItem), Actions, "Open the button menu and compare the available and disabled actions.", () =>
        {
            var open = new UiState<bool>(false);
            var last = new UiState<string>("");
            return Dux.Column(new UiFlexOptions(Spacing: 8),
                Dux.Padding(Material.FloatingActionButtonMenu(GalleryText.Get("Quick actions"), open.Binding,
                    [Material.FloatingActionButtonMenuItem("add", GalleryText.Get("Apply"), Material3Symbol.Add),
                     Material.FloatingActionButtonMenuItem("reset", GalleryText.Get("Reset"), Material3Symbol.Close, enabled: false)],
                    _ => last.Value = GalleryText.Get("Changes saved"), button: null, layout: new()), new UiEdgeInsets(0, 16, 0, 0)),
                Material.Text(() => last.Value));
        }),
        SizedToggleSample(nameof(Material.ToggleButton), Material.ToggleButton),
        SizedToggleSample(nameof(Material.ElevatedToggleButton), Material.ElevatedToggleButton),
        SizedToggleSample(nameof(Material.FilledTonalToggleButton), Material.FilledTonalToggleButton),
        SizedToggleSample(nameof(Material.OutlinedToggleButton), Material.OutlinedToggleButton),
        IconToggleSample(nameof(Material.IconToggleButton), Material.IconToggleButton),
        IconToggleSample(nameof(Material.FilledIconToggleButton), Material.FilledIconToggleButton),
        IconToggleSample(nameof(Material.FilledTonalIconToggleButton), Material.FilledTonalIconToggleButton),
        IconToggleSample(nameof(Material.OutlinedIconToggleButton), Material.OutlinedIconToggleButton),
        ChipSelectionSample(nameof(Material.InputChip), Material.InputChip, avatar: true),
        ChipSelectionSample(nameof(Material.FilterChip), Material.FilterChip),
        ChipSelectionSample(nameof(Material.ElevatedFilterChip), Material.ElevatedFilterChip),
        Demo(nameof(Material.SplitButtonLayout), Actions,
            "Press either half to see the ripple follow its corners. Both halves support keyboard input.", () =>
        {
            var status = new UiState<string>("");
            var extra = new UiState<bool>(false);
            var interaction = new UiInteractionSource();
            var customized = Material.SplitButtonLayout(GalleryText.Get("Apply preset"),
                () => status.Value = GalleryText.Get("Changes saved"), GalleryText.Get("Include more options"), extra.Binding,
                new Material3SplitButtonOptions(Material3SplitButtonSize.Medium, Material3SplitButtonStyle.Outlined,
                    Leading: new(Shapes: new() { PressedOutline = new(vertices:
                    [
                        new(0, .25f), new(.12f, 0), new(1, 0), new(1, 1), new(.12f, 1), new(0, .75f)
                    ]) }, InteractionSource: interaction, Border: new(2), Symbol: Material3Symbol.Check)
                    { Elevation = new(Resting: 1, Pressed: 4, Focused: 2, Hovered: 3) },
                    Trailing: new(Shapes: new(Rest: new(TopStart: new(Radius: 8), BottomStart: new(Radius: 8)))
                    { RestKind = Material3ButtonCornerKind.Cut, CheckedOutline = new(6, 0) },
                        Colors: new(Container: new UiColor(77, 68, 120), Content: new UiColor(243, 237, 255)),
                        Border: new(0)) { Elevation = new(Resting: 1, Pressed: 2, Hovered: 4) }));
            var resizable = Dux.SizedBox(customized, width: 340);
            var resize = new UiBinding<float>(() => resizable.Options.Width ?? 340,
                value => resizable.Options = resizable.Options with { Width = value });
            (Material3SplitButtonSize Size, string Title)[] sizes =
            [
                (Material3SplitButtonSize.ExtraSmall, "Extra small"),
                (Material3SplitButtonSize.Small, "Small"),
                (Material3SplitButtonSize.Medium, "Medium"),
                (Material3SplitButtonSize.Large, "Large"),
                (Material3SplitButtonSize.ExtraLarge, "Extra large"),
            ];
            (Material3SplitButtonStyle Style, string Title)[] styles =
            [
                (Material3SplitButtonStyle.Filled, "Filled"),
                (Material3SplitButtonStyle.Tonal, "Filled tonal"),
                (Material3SplitButtonStyle.Outlined, "Outlined"),
                (Material3SplitButtonStyle.Elevated, "Elevated"),
            ];
            UiWidget Preview(Material3SplitButtonSize size, Material3SplitButtonStyle style, string title)
            {
                var selected = new UiState<bool>(false);
                return Dux.Column(new UiFlexOptions(Spacing: 3), Material.Text(GalleryText.Get(title), Material3TextStyle.LabelSmall),
                    Material.SplitButtonLayout(GalleryText.Get("Apply"), () => status.Value = GalleryText.Get("Changes saved"),
                        GalleryText.Get("More options"), selected.Binding, size, style));
            }
            var rows = sizes.Select(size => Dux.Column(new UiFlexOptions(Spacing: 6),
                Material.Text(GalleryText.Get(size.Title), Material3TextStyle.TitleSmall),
                Dux.Wrap(new UiWrapOptions(Spacing: 12, RunSpacing: 8),
                    styles.Select(style => Preview(size.Size, style.Style, style.Title)).ToArray())));
            return Dux.Column(new UiFlexOptions(Spacing: 12),
                new UiWidget[]
                {
                    Material.Text(() => status.Value),
                    Material.Slider(GalleryText.Get("Split button width"), resize, 86, 420, 1), resizable,
                    Material.Text(GalleryText.Get("Use Tab to move between halves. Hold the preview button to share its press.")),
                    Material.OutlinedButton(GalleryText.Get("Preview shared press"), () => {}, new Material3ButtonOptions
                    { InteractionSource = interaction }),
                    Material.SplitButtonLayout(GalleryText.Get("Apply preset"), () => status.Value = GalleryText.Get("Changes saved"),
                        GalleryText.Get("More options"), extra.Binding, new Material3SplitButtonOptions(
                            Style: Material3SplitButtonStyle.Tonal,
                            Leading: new() { Content = Dux.SizedBox(Material.Text(GalleryText.Get("Apply preset"),
                                Material3TextStyle.LabelLarge), height: 54) }))
                }.Concat(rows).Append(
                    Material.SplitButtonLayout(GalleryText.Get("Apply"), () => status.Value = GalleryText.Get("Changes saved"),
                        GalleryText.Get("More options"), () => status.Value = GalleryText.Get("Filter options"),
                        Material3SplitButtonSize.Small, Material3SplitButtonStyle.Outlined, trailingEnabled: false)).ToArray());
        }) with { ApiText = "Material.SplitButtonLayout · Material3SplitButtonOptions · Material3SplitButtonPartOptions · Material3SplitButtonShapes · Material3ButtonElevation · UiInteractionSource" },
        Demo(nameof(Material.ButtonGroup), Actions, "Hold a button to see its neighbors compress. Reduce the width to move actions into the menu.", () =>
        {
            var status = new UiState<string>("");
            var downloaded = new UiState<bool>(false);
            var width = new UiState<float>(338);
            var group = Dux.SizedBox(Material.ButtonGroup(GalleryText.Get("More options"),
            [
                new(GalleryText.Get("Apply"), () => status.Value = GalleryText.Get("Changes saved"), Symbol: Material3Symbol.Check),
                new(GalleryText.Get("Reset"), () => status.Value = GalleryText.Get("Reset")),
                new(GalleryText.Get("Downloaded only"), Checked: downloaded.Binding),
                new(GalleryText.Get("Filter options"), () => status.Value = GalleryText.Get("Filter options"), Enabled: false)
            ], new() { HorizontalAlignment = UiMainAxisAlignment.SpaceBetween }), width: width.Value);
            var resize = new UiBinding<float>(() => width.Value, value =>
            {
                width.Value = value;
                group.Options = group.Options with { Width = value };
            });
            return Dux.Column(new UiFlexOptions(Spacing: 14),
                Material.Slider(GalleryText.Get("Button group width"), resize, 126, 670, 1),
                group,
                Material.Text(() => downloaded.Value ? GalleryText.Get("Downloaded only") : ""),
                Material.Text(() => status.Value));
        }),
        Demo(nameof(Material.ConnectedButtonGroup), Actions,
            "Hold a button to see its inner corners change. Choose one view or turn on several filters.", () =>
        {
            var selected = new UiState<string>("all");
            var downloaded = new UiState<bool>(false);
            var hidden = new UiState<bool>(false);
            var narrow = new UiState<bool>(false);
            var views = Dux.SizedBox(Material.ConnectedButtonGroup(GalleryText.Get("More options"),
            [
                new("all", GalleryText.Get("All files")),
                new("downloads", GalleryText.Get("Downloads"), Material3Symbol.Check),
                new("saved", GalleryText.Get("Saved files"))
            ], selected.Binding), width: 560);
            var resize = new UiBinding<bool>(() => narrow.Value, value =>
            {
                narrow.Value = value;
                views.Options = views.Options with { Width = value ? 136 : 560 };
            });
            return Dux.Column(new UiFlexOptions(Spacing: 14),
                Material.Text(GalleryText.Get("Choose one view")),
                Material.Switch(GalleryText.Get("Narrow the group"), resize),
                views,
                Material.Text(GalleryText.Get("Choose one or more filters")),
                Material.ConnectedButtonGroup(GalleryText.Get("More filter actions"),
                [
                    new(GalleryText.Get("Downloaded only"), Checked: downloaded.Binding),
                    new(GalleryText.Get("Show hidden files"), Checked: hidden.Binding),
                    new(GalleryText.Get("Reset"), () => { downloaded.Value = false; hidden.Value = false; })
                ]),
                Material.Text(() => selected.Value switch
                {
                    "downloads" => GalleryText.Get("Downloads"),
                    "saved" => GalleryText.Get("Saved files"),
                    _ => GalleryText.Get("All files")
                }));
        }),

        Demo(nameof(Material.ButtonGroupOverflowButton), Actions,
            "Open the filter menu, change its switch, then widen the group to see the same value in the row.", () =>
        {
            var open = new UiState<bool>(false);
            var narrow = new UiState<bool>(true);
            var downloads = new UiState<bool>(false);
            var status = new UiState<string>("");
            var trigger = Material.ButtonGroupOverflowButton(GalleryText.Get("More filter actions"), open.Binding);
            var menu = Dux.Column(new UiFlexOptions(Spacing: 6, MainAxisSize: UiMainAxisSize.Min),
                Material.Switch(GalleryText.Get("Downloads only in menu"), downloads.Binding),
                Material.TextButton(GalleryText.Get("Done"), () => open.Value = false));
            var row = Dux.SizedBox(Material.ButtonGroup(GalleryText.Get("Filter options"),
            [
                new(GalleryText.Get("Apply"), () => status.Value = GalleryText.Get("Changes saved")),
                new Material3ButtonGroupItem(GalleryText.Get("Downloaded only"),
                    Content: Material.Switch(GalleryText.Get("Downloaded only"), downloads.Binding))
                {
                    MenuContent = menu
                }
            ], new Material3ButtonGroupOptions
            {
                Overflow = new(Trigger: trigger, Expanded: open.Binding,
                    Popup: new(OffsetY: 4), Surface: new(CornerRadius: 12))
            }), width: 240);
            var compact = new UiBinding<bool>(() => narrow.Value, value =>
            {
                narrow.Value = value;
                row.Options = row.Options with { Width = value ? 240 : 600 };
            });
            return Dux.Column(new UiFlexOptions(Spacing: 14),
                Material.Switch(GalleryText.Get("Narrow the group"), compact),
                row,
                Material.Text(() => status.Value));
        }),
        ToggleSample(nameof(Material.Checkbox), Material.Checkbox),
        ToggleSample(nameof(Material.RadioButton), Material.RadioButton),
        Demo(nameof(Material.Switch), Input, BindingDescription, () =>
        {
            var value = new UiState<bool>(false);
            return Dux.Column(new UiFlexOptions(Spacing: 8),
                Material.Switch(GalleryText.Get("Notifications"), value.Binding,
                    new Material3SwitchOptions { ThumbContent = Material.Icon(Material3Symbol.Check, 16) }),
                Material.Text(() => value.Value ? "true" : "false"));
        }) with { ApiText = "Material.Switch · Material3SwitchOptions · Material3SwitchColors · Material3SelectionInteraction" },
        Demo(nameof(Material.TriStateCheckbox), Input, BindingDescription, () =>
        {
            var value = new UiState<bool?>(null);
            return Dux.Column(new UiFlexOptions(Spacing: 8),
                Material.TriStateCheckbox(GalleryText.Get("Downloaded only"), value.Binding, new Material3CheckboxOptions(ModernStyle: true)
                {
                    MarkStroke = new(Width: 2.5f, Cap: Material3StrokeCap.Round)
                    {
                        PathEffects = [new(CornerRadius: 1.5f),
                            new(Stamp: new(new Material3SurfacePolygon(sides: 4), 3f, 3f, 4f, Style: Material3CheckboxStampStyle.Rotate))]
                    },
                    OutlineStroke = new(Cap: Material3StrokeCap.Butt, Dashes: [4, 2])
                }),
                Material.Text(() => value.Value is null ? "null" : value.Value == true ? "true" : "false"));
        }) with { ApiText = "Material.TriStateCheckbox · Material3CheckboxStroke · Material3CheckboxPathEffect · Material3CheckboxStamp" },
        SliderSample(),
        FromSnippet(nameof(Material.SliderTrack), Input, BindingDescription, () =>
        {
            var threshold = new Material3SliderState(.55f, steps: 7);
            var bounds = new Material3RangeSliderState(.25f, .75f, steps: 3);
            return Dux.Column(new UiFlexOptions(Spacing: 8),
                Material.Slider(threshold, GalleryText.Get("Match threshold")),
                Material.SliderTrack(threshold),
                Material.RangeSlider(bounds, GalleryText.Get("Match range")),
                Material.SliderTrack(bounds, new(TrackStyle: Material3SliderTrackStyle.Legacy)),
                Material.SliderTrack(new Material3SliderPositions(.15f, .65f, [0, .15f, .3f, .65f, .9f, 1])));
        }, """
        var threshold = new Material3SliderState(.55f, steps: 7);
        var bounds = new Material3RangeSliderState(.25f, .75f, steps: 3);
        var example = Dux.Column(new UiFlexOptions(Spacing: 8),
            Material.Slider(threshold, GalleryText.Get("Match threshold")),
            Material.SliderTrack(threshold),
            Material.RangeSlider(bounds, GalleryText.Get("Match range")),
            Material.SliderTrack(bounds, new(TrackStyle: Material3SliderTrackStyle.Legacy)),
            Material.SliderTrack(new Material3SliderPositions(.15f, .65f, [0, .15f, .3f, .65f, .9f, 1])));
        """),
        FromSnippet(nameof(Material.SliderThumb), Input, "Drag the slider to see the same interaction compress both handles.", () =>
        {
            var value = new UiState<float>(.5f);
            var interaction = new UiInteractionSource();
            var handle = new Material3SliderThumbOptions(MainAxisSize: 12, CrossAxisSize: 32) { InteractionSource = interaction };
            return Dux.Column(new UiFlexOptions(Spacing: 8),
                Material.Slider(new Material3SliderAppearance { Thumb = Material.SliderThumb(handle) },
                    GalleryText.Get("Custom handle"), value.Binding, 0, 1),
                Dux.Row(new UiFlexOptions(Spacing: 16, CrossAxisAlignment: UiCrossAxisAlignment.Center),
                    Material.SliderThumb(handle with { Vertical = true }),
                    Material.SliderThumb(handle with { Enabled = false })));
        }, """
        var value = new UiState<float>(.5f);
        var interaction = new UiInteractionSource();
        var handle = new Material3SliderThumbOptions(MainAxisSize: 12, CrossAxisSize: 32) { InteractionSource = interaction };
        var example = Dux.Column(new UiFlexOptions(Spacing: 8),
            Material.Slider(new Material3SliderAppearance { Thumb = Material.SliderThumb(handle) },
                GalleryText.Get("Custom handle"), value.Binding, 0, 1),
            Dux.Row(new UiFlexOptions(Spacing: 16, CrossAxisAlignment: UiCrossAxisAlignment.Center),
                Material.SliderThumb(handle with { Vertical = true }),
                Material.SliderThumb(handle with { Enabled = false })));
        """),
        FromSnippet(nameof(Material.VerticalSlider), Input, BindingDescription, () =>
        {
            var value = new UiState<float>(.35f);
            return Dux.Column(new UiFlexOptions(Spacing: 8), Dux.Row(new UiFlexOptions(Spacing: 16),
                Material.VerticalSlider(GalleryText.Get("Minimum at the top"), value.Binding, 0, 1, .05f),
                Material.VerticalSlider(new Material3SliderAppearance
                {
                    Thumb = Material.SliderThumb(new(MainAxisSize: 10, CrossAxisSize: 32, Colors: new(Thumb: new(65, 128, 123)))),
                    Track = Material.VerticalDivider(new Material3DividerOptions(Thickness: 8, Color: new(141, 166, 166)))
                }, GalleryText.Get("Minimum at the bottom"), value.Binding, 0, 1, .05f, topToBottom: false)),
                Material.Text(() => $"{value.Value:P0}"));
        }, """
        var value = new UiState<float>(.35f);
        var example = Dux.Row(new UiFlexOptions(Spacing: 16),
            Material.VerticalSlider(GalleryText.Get("Minimum at the top"), value.Binding, 0, 1, .05f),
            Material.VerticalSlider(new Material3SliderAppearance
            {
                Thumb = Material.SliderThumb(new(MainAxisSize: 10, CrossAxisSize: 32, Colors: new(Thumb: new(65, 128, 123)))),
                Track = Material.VerticalDivider(new Material3DividerOptions(Thickness: 8, Color: new(141, 166, 166)))
            }, GalleryText.Get("Minimum at the bottom"), value.Binding, 0, 1, .05f, topToBottom: false));
        """),
        Demo(nameof(Material.VerticalDragHandle), Input, "Resize the panes by dragging or using the arrow keys. Both handles share their interaction state.", () =>
        {
            var interactions = new UiInteractionSource();
            var styled = new Material3DragHandleOptions(
                Rest: new(Width: 8, Color: new UiColor(114, 101, 180)),
                Pressed: new(Width: 18, Color: new UiColor(31, 115, 133), CornerRadius: 4),
                Dragged: new(Width: 26, Color: new UiColor(175, 85, 50),
                    Polygon: new Material3SurfacePolygon(sides: 4)));
            return Dux.Column(new UiFlexOptions(Spacing: 8),
                Material.Text(GalleryText.Get("Default handle")),
                Panes(GalleryText.Get("Resize panes"), new Material3DragHandleOptions()),
                Material.Text(GalleryText.Get("Custom handle")),
                Panes(GalleryText.Get("Resize panes with the custom handle"), styled),
                Dux.Row(new UiFlexOptions(Spacing: 8, CrossAxisAlignment: UiCrossAxisAlignment.Center),
                    Material.VerticalDragHandle(new(Pressed: new(Width: 16, Height: 54),
                        Dragged: new(Width: 20, Height: 60)), interactions),
                    Material.Text(GalleryText.Get("Handle reflecting the shared drag"))));

            UiWidget Panes(string label, Material3DragHandleOptions options)
            {
                var width = new UiState<float>(144);
                var left = Dux.SizedBox(Material.OutlinedCard(GalleryText.Get("Left pane"),
                    Material.Text(() => $"{width.Value:F0}px")), width: width.Value);
                var splitter = new UiBinding<float>(() => width.Value, value =>
                {
                    width.Value = value;
                    left.Options = left.Options with { Width = value };
                });
                return Dux.Row(new UiFlexOptions(Spacing: 4, CrossAxisAlignment: UiCrossAxisAlignment.Center), left,
                    Material.VerticalDragHandle(label, splitter, options, 88, 240, interactionSource: interactions),
                    Dux.Flexible(Material.FilledTonalButton(GalleryText.Get("Right pane"), () => splitter.Value = 144)));
            }
        }),
        Demo(nameof(Material.RangeSlider), Input, "Drag both range handles and see how their limits follow each other.", () =>
        {
            var range = new UiState<UiSliderRange>(new(.2f, .8f));
            var joined = new Material3RangeSliderState(.5f, .5f, steps: 19);
            var lowerInteraction = new UiInteractionSource();
            var upperInteraction = new UiInteractionSource();
            return Dux.Column(new UiFlexOptions(Spacing: 8),
                Material.RangeSlider(new Material3SliderAppearance(TrackThickness: 12)
                {
                    InteractionSource = lowerInteraction,
                    UpperInteractionSource = upperInteraction,
                    Thumb = Material.SliderThumb(new(MainAxisSize: 10, CrossAxisSize: 32, Colors: new(Thumb: new(151, 68, 116)))),
                    UpperThumb = Material.SliderThumb(new(MainAxisSize: 20, CrossAxisSize: 32, Colors: new(Thumb: new(65, 128, 123))))
                }, GalleryText.Get("Match range"), range.Binding, 0, 1, .05f,
                    lowerLabel: GalleryText.Get("Lower value"), upperLabel: GalleryText.Get("Upper value")),
                Dux.Row(new UiFlexOptions(Spacing: 4),
                    Material.Label(Material.Text(() => $"{range.Value.Lower:P0}"), GalleryText.Get("Lower value"), lowerInteraction),
                    Material.Text("–"),
                    Material.Label(Material.Text(() => $"{range.Value.Upper:P0}"), GalleryText.Get("Upper value"), upperInteraction)),
                Material.RangeSlider(joined, GalleryText.Get("Overlapping handles"),
                    Material3ValueLabel.OnInteraction, GalleryText.Get("Lower value"), GalleryText.Get("Upper value")));
        }),
        FieldSample(nameof(Material.TextField), static (label, value, options, hint, supporting, clear, _) =>
            Material.TextField(label, value, options, width: 320, placeholder: hint, supportingText: supporting, trailingContent: clear)),
        FieldSample(nameof(Material.OutlinedTextField), static (label, value, options, hint, supporting, clear, _) =>
            Material.OutlinedTextField(label, value, options, width: 320, placeholder: hint, supportingText: supporting, trailingContent: clear)),
        FieldSample(nameof(Material.SecureTextField), static (label, value, options, hint, supporting, clear, show) =>
            Material.SecureTextField(label, value, options, width: 320, placeholder: hint, supportingText: supporting,
                trailingContent: clear, showText: show), masked: true),
        FieldSample(nameof(Material.OutlinedSecureTextField), static (label, value, options, hint, supporting, clear, show) =>
            Material.OutlinedSecureTextField(label, value, options, width: 320, placeholder: hint, supportingText: supporting,
                trailingContent: clear, showText: show), masked: true),
        (Demo("Save autofill values", Input, "Enter sample credentials, then submit the form or switch pages to review the save prompt.", () =>
        {
            var user = new UiState<string>("");
            var password = new UiState<string>("");
            var position = new UiState<Material3SheetValue>(Material3SheetValue.Hidden);
            var page = new UiState<int>(0);
            var passwordMode = new UiState<int>(0);
            var provider = DemoTextAutofill.Instance;
            var session = new UiTextAutofillSaveSession(DemoTextAutofill.FormId, provider,
                new(new(DemoTextAutofill.UsernameHint, false), user.Binding),
                new(new(DemoTextAutofill.PasswordHint, true), password.Binding));
            bool HasCredentials() => user.Value.Length > 0 && password.Value.Length > 0;
            void RequestConsent() => position.Value = Material3SheetValue.Expanded;
            session.TrackNavigation(page, 0, RequestConsent, HasCredentials);
            var toolbar = new Material3TextToolbarLabels(GalleryText.Get("Text editing"), GalleryText.Get("Cut"),
                GalleryText.Get("Copy"), GalleryText.Get("Paste"), GalleryText.Get("Select all"), GalleryText.Get("Autofill"));
            Task<bool>? saving = null;
            var sheet = Material.ModalBottomSheet(GalleryText.Get("Save autofill values"), position.Binding,
                Dux.Column(new UiFlexOptions(Spacing: 12),
                    Material.Text(GalleryText.Get("The example keeps these values until the app closes.")),
                    Dux.Row(new UiFlexOptions(Spacing: 8),
                        Material.TextButton(GalleryText.Get("Cancel"), () =>
                        {
                            session.Cancel();
                            position.Value = Material3SheetValue.Hidden;
                        }),
                        Material.Button(GalleryText.Get("Save"), () =>
                        {
                            saving = session.ConfirmAsync().AsTask();
                            position.Value = Material3SheetValue.Hidden;
                        }))),
                new Material3ModalBottomSheetOptions(SkipPartiallyExpanded: true, ShowDragHandle: false)
                { ShowBuiltInHeader = true }, session.Cancel,
                closeLabel: GalleryText.Get("Close"), expandLabel: GalleryText.Get("Expand sheet"));
            UiWidget CreateForm() => Dux.Column(new UiFlexOptions(Spacing: 12),
                Material.OutlinedTextField(GalleryText.Get("Demo username"), user.Binding,
                    new Material3TextFieldOptions(AutofillHint: DemoTextAutofill.UsernameHint, ToolbarLabels: toolbar)
                    {
                        AutofillSuggestionLabel = GalleryText.Get("Use saved username"),
                        KeyboardOptions = new(UiTextImeAction.Next) { ShowKeyboardOnFocus = false },
                    }, width: 320),
                Material.PrimaryTabRow(GalleryText.Get("Password mode"), passwordMode.Binding,
                    [GalleryText.Get("Sign in"), GalleryText.Get("Create password")]),
                Dux.PageSwitch(passwordMode,
                    () => Material.OutlinedSecureTextField(GalleryText.Get("Demo password"), password.Binding,
                        new Material3TextFieldOptions(AutofillHint: DemoTextAutofill.PasswordHint, ToolbarLabels: toolbar)
                        { AutofillSuggestionLabel = GalleryText.Get("Use saved password"), KeyboardOptions = new(UiTextImeAction.Done) }, width: 320),
                    () => Material.OutlinedSecureTextField(GalleryText.Get("New demo password"), password.Binding,
                        new Material3TextFieldOptions(AutofillHint: DemoTextAutofill.NewPasswordHint, ToolbarLabels: toolbar)
                        {
                            GeneratePassword = true,
                            KeyboardOptions = new(UiTextImeAction.Done),
                            AutofillSuggestionLabel = GalleryText.Get("Use a strong password"),
                            PasswordReview = new(GalleryText.Get("Review generated password"), GalleryText.Get("Generated password"),
                                GalleryText.Get("Use password"), GalleryText.Get("Cancel"), GalleryText.Get("Close")),
                        }, width: 320)),
                Dux.Wrap(new UiWrapOptions(Spacing: 8, RunSpacing: 8),
                    Material.OutlinedButton(GalleryText.Get("Use sample values"), () => { user.Value = "duxel-demo"; password.Value = "DEMO-4278"; }),
                    Material.TextButton(GalleryText.Get("Clear"), () => { user.Value = ""; password.Value = ""; }),
                    Material.Button(GalleryText.Get("Submit demo form"), () =>
                    {
                        if (HasCredentials() && session.Commit()) RequestConsent();
                    })));
            return new AutofillSavePreview(session, Dux.Column(new UiFlexOptions(Spacing: 12),
                Material.PrimaryTabRow(GalleryText.Get("Autofill pages"), page.Binding,
                    [GalleryText.Get("Credential form"), GalleryText.Get("Other page")]),
                Dux.PageSwitch(page, CreateForm, () => Material.Text(GalleryText.Get("You left the credential form."))),
                Material.Text(() => saving switch
                {
                    { IsCompletedSuccessfully: true, Result: true } => GalleryText.Get("Save complete"),
                    { IsFaulted: true } => SaveFailure(),
                    _ => GalleryText.Get("Clear and focus a field to see a saved value suggestion.")
                }), sheet));

            string SaveFailure()
            {
                _ = saving!.Exception;
                return GalleryText.Get("Save failed");
            }
        }) with { IsWidget = false, ApiText = "UiTextAutofillSaveSession.TrackNavigation · Dux.PageSwitch · Material3TextFieldOptions.GeneratePassword · Material3PasswordReviewOptions · IUiTextPasswordGenerationProvider" }),
        Demo(nameof(Material.SearchBar), Input, "Enter a query, or use the second search bar to open docked results.", () =>
        {
            var query = new UiState<string>("");
            var submitted = new UiState<string>("");
            var dockedQuery = new UiState<string>("");
            var state = new Material3SearchBarState();
            var label = GalleryText.Get("Search filters");
            var clear = GalleryText.Get("Clear search");
            var appearance = new Material3SurfaceOptions(ShadowElevation: 4,
                Corners: new(TopStart: new(Radius: 16), TopEnd: new(Radius: 8),
                    BottomEnd: new(Radius: 16), BottomStart: new(Radius: 8)));

            return Dux.Column(new UiFlexOptions(Spacing: 12),
                Material.SearchBar(label, query.Binding, () => submitted.Value = query.Value, placeholder: label, clearLabel: clear),
                Material.Text(() => submitted.Value),
                Material.SearchBar(state, Material.SearchInputField(state, label, dockedQuery.Binding, placeholder: label, clearLabel: clear), appearance),
                Material.ExpandedDockedSearchBar(GalleryText.Get("Search results"),
                    Material.SearchInputField(state, label, dockedQuery.Binding, placeholder: label, clearLabel: clear), state,
                    Material.TextButton(GalleryText.Get("Recent activity"), () =>
                    {
                        dockedQuery.Value = GalleryText.Get("Recent activity");
                        state.Collapse();
                    }), closeLabel: GalleryText.Get("Close")));
        }) with { ApiText = "Material.SearchBar · Material3SurfaceOptions · Material3SearchBarState · Material.ExpandedDockedSearchBar" },
        Demo(nameof(Material.SearchInputField), Input, "Compare editable, read-only and disabled fields.", () =>
        {
            var query = new UiState<string>("");
            var code = new UiState<string>("AB123456");
            var notes = new UiState<string>("");
            var submitted = new UiState<string>("");
            var searchInteractions = new UiInteractionSource();
            var multilineScroll = new UiTextScrollState();
            var colors = new Material3TextFieldColors(
                Focused: new(Container: new UiColor(209, 239, 243), Text: new UiColor(15, 53, 63),
                    Placeholder: new UiColor(36, 79, 91), LeadingIcon: new UiColor(16, 100, 114), TrailingIcon: new UiColor(16, 100, 114)),
                Unfocused: new(Container: new UiColor(231, 246, 248), Text: new UiColor(15, 53, 63),
                    Placeholder: new UiColor(36, 79, 91), LeadingIcon: new UiColor(16, 100, 114), TrailingIcon: new UiColor(16, 100, 114)),
                Disabled: new(Container: new UiColor(225, 228, 229), Text: new UiColor(72, 80, 84),
                    Placeholder: new UiColor(72, 80, 84), LeadingIcon: new UiColor(72, 80, 84)),
                Cursor: new UiColor(16, 100, 114), SelectionBackground: new UiColor(173, 217, 226));
            return Dux.Column(new UiFlexOptions(Spacing: 12),
                Material.Label(Material.SearchInputField(GalleryText.Get("Search filters"), query.Binding,
                        placeholder: GalleryText.Get("File name"), clearLabel: GalleryText.Get("Clear search"),
                        options: new(Colors: colors) { InteractionSource = searchInteractions }),
                    GalleryText.Get("Search by file name"), searchInteractions),
                Material.SearchInputField(GalleryText.Get("Read-only search field"), query.Binding,
                    placeholder: GalleryText.Get("Read-only search field"), options: new(Colors: colors, ReadOnly: true)),
                Material.SearchInputField(GalleryText.Get("Disabled search field"), query.Binding,
                    placeholder: GalleryText.Get("Disabled search field"), options: new(Colors: colors, Enabled: false)),
                Material.SearchBar(Material.SearchInputField(GalleryText.Get("Search by reference code"), code.Binding,
                    placeholder: GalleryText.Get("Search by reference code"), options: new Material3SearchInputOptions
                    {
                        LeadingContent = Material.IconButton(GalleryText.Get("Use sample values"), Material3Symbol.Add, () => code.Value = "AB123456"),
                        TrailingContent = Material.IconButton(GalleryText.Get("Clear search"), Material3Symbol.Close, () => code.Value = ""),
                        PrefixContent = Material.Badge("ID"),
                        SuffixContent = Material.Text("PDF", Material3TextStyle.LabelSmall),
                        PlaceholderContent = Material.Text(GalleryText.Get("Search by reference code"), Material3TextStyle.BodySmall),
                        TextStyle = Material3TextStyle.TitleMediumEmphasized,
                        Corners = new(TopStart: new(Radius: 22), TopEnd: new(Radius: 10),
                            BottomEnd: new(Radius: 22), BottomStart: new(Radius: 10)),
                        InputRules = new(UiTextInputCharacters.LettersAndDigits, UiTextInputCase.Uppercase),
                        DisplayGrouping = new(4, "-")
                    })),
                Material.Text(() => GalleryText.Format("Stored query: {0}", code.Value)),
                Material.SearchBar(Material.SearchInputField(GalleryText.Get("Multiline search"), notes.Binding, () => submitted.Value = notes.Value,
                    clearLabel: GalleryText.Get("Clear search"), options: new Material3SearchInputOptions
                    {
                        PlaceholderContent = Material.Text(GalleryText.Get("Enter adds a line. Ctrl+Enter searches."), Material3TextStyle.BodySmall),
                        TextStyle = Material3TextStyle.BodyMedium,
                        Polygon = new(vertices: [new(.04f, 0), new(1, 0), new(1, .78f),
                            new(.96f, 1), new(0, 1), new(0, .22f)]),
                        LineLimits = new(1, 3),
                        KeyboardOptions = new(UiTextImeAction.Search),
                        ScrollState = multilineScroll
                    })),
                Material.TextButton(GalleryText.Get("Scroll to end"), () => multilineScroll.ScrollTo(multilineScroll.MaximumOffset)),
                Material.Text(() => submitted.Value));
        }) with { ApiText = "Material.SearchInputField · Material3SearchInputOptions · Material3TextFieldLineLimits · UiTextKeyboardOptions · UiTextInputRules · UiTextDisplayGrouping · Material3TextFieldColors" },
        Demo(nameof(Material.AppBarWithSearch), Input, "Compare how the search bar and list move in each scroll order.", () =>
        {
            var query = new UiState<string>("");
            var submitted = new UiState<string>("");
            return Dux.Column(new UiFlexOptions(Spacing: 8),
                Dux.Wrap(new(Spacing: 16, RunSpacing: 12),
                    Panel(GalleryText.Get("Standard scroll order"), reverseLayout: false),
                    Panel(GalleryText.Get("Reverse scroll order"), reverseLayout: true)),
                Material.Text(() => submitted.Value));

            UiWidget Panel(string title, bool reverseLayout)
            {
                var label = GalleryText.Get("Search filters");
                var bar = reverseLayout
                    ? Material.AppBarWithSearch(new Material3AppBarWithSearchOptions(Colors: new(
                            SearchBarContainer: new UiColor(229, 244, 247), ScrolledSearchBarContainer: new UiColor(195, 231, 237),
                            AppBarContainer: new UiColor(53, 71, 81), ScrolledAppBarContainer: new UiColor(28, 81, 97),
                            NavigationIcon: new UiColor(234, 250, 254), ActionIcon: new UiColor(234, 250, 254)),
                            ContentPadding: new(4), ShadowElevation: 4, CornerRadius: 14),
                        Material.SearchInputField(label, query.Binding, () => submitted.Value = query.Value,
                            placeholder: label, clearLabel: GalleryText.Get("Clear search"),
                            options: new(Colors: new(Focused: new(Text: new UiColor(13, 49, 60), Placeholder: new UiColor(34, 75, 89),
                                LeadingIcon: new UiColor(16, 89, 106), TrailingIcon: new UiColor(16, 89, 106)),
                                Unfocused: new(Text: new UiColor(13, 49, 60), Placeholder: new UiColor(34, 75, 89),
                                    LeadingIcon: new UiColor(16, 89, 106), TrailingIcon: new UiColor(16, 89, 106))))),
                        Material.IconButton(GalleryText.Get("Clear search"), Material3Symbol.Close, () => query.Value = ""),
                        Material.IconButton(GalleryText.Get("Apply"), Material3Symbol.Check, () => submitted.Value = query.Value))
                    : Material.AppBarWithSearch(label, query.Binding, () => submitted.Value = query.Value,
                        placeholder: label, clearLabel: GalleryText.Get("Clear search"));
                var folders = Enumerable.Range(1, 24)
                    .Select(index => Material.ListItem(GalleryText.Format("Folder {0}", index), GalleryText.Get("Recent activity"))).ToArray();
                return Dux.SizedBox(Dux.Column(new UiFlexOptions(Spacing: 6), Material.Text(title),
                    Material.ScrollableSearchAppBar(bar, Dux.Column(new UiFlexOptions(Spacing: 4), folders),
                        reverseLayout: reverseLayout, height: 300, allowMouseContentDrag: true)), width: 424);
            }
        }) with { ApiText = "Material.AppBarWithSearch · Material3AppBarWithSearchOptions · Material.SearchInputField · Material.ScrollableSearchAppBar · reverseLayout" },
        SearchAppBarScrollSample(nameof(Material.ScrollableSearchAppBar)),
        SearchAppBarScrollSample(nameof(Material.ConnectSearchAppBar)),
        SearchAppBarScrollSample(nameof(Material.SearchAppBarScrollView)),
        SearchResultsSample(nameof(Material.DockedSearchBar), static (label, value, open, results, clear) =>
            Material.MaterialTheme(Material.DockedSearchBar(label, value, open, results, placeholder: label, clearLabel: clear),
                new(Shapes: new(ExtraLarge: new(20, CutCorners: true))))),
        StatefulSearchSample(nameof(Material.ExpandedDockedSearchBar),
            static (label, input, state, results, close) => Material.ExpandedDockedSearchBar(label, input, state,
                popup: new(ClippingEnabled: true), results, surface: new(DividerColor: new UiColor(97, 150, 161), ShadowElevation: 4), closeLabel: close),
            beforeResults: "popup: new(ClippingEnabled: true), ",
            extraArgument: "surface: new(DividerColor: new UiColor(97, 150, 161), ShadowElevation: 4), ",
            extraApi: " · Material3SearchPopupOptions · Material3SearchSurfaceOptions"),
        StatefulSearchSample(nameof(Material.ExpandedDockedSearchBarWithGap),
            static (label, input, state, results, close) => Material.ExpandedDockedSearchBarWithGap(label, input, state,
                popup: new(ClippingEnabled: true, ShowCloseButton: true), results,
                surface: new(ResultsContainerColor: new UiColor(36, 72, 86), ResultsContentColor: new UiColor(242, 252, 255),
                    ShadowElevation: 6) { ResultsShape = new(CornerRadius: 20) { CutCorners = true } }, gap: 8, closeLabel: close),
            beforeResults: "popup: new(ClippingEnabled: true, ShowCloseButton: true), ",
            extraArgument: "surface: new(ResultsContainerColor: new UiColor(36, 72, 86), ResultsContentColor: new UiColor(242, 252, 255), ShadowElevation: 6) { ResultsShape = new(CornerRadius: 20) { CutCorners = true } }, gap: 8, ",
            extraApi: " · Material3SearchPopupOptions · Material3SearchSurfaceOptions · gap"),
        StatefulSearchSample(nameof(Material.ExpandedFullScreenSearchBar),
            static (label, input, state, results, close) => Material.ExpandedFullScreenSearchBar(label, input, state, results,
                window: new(AllowMouseBackGesture: true) { ShowCloseButton = true }, closeLabel: close),
            extraArgument: "window: new(AllowMouseBackGesture: true) { ShowCloseButton = true }, ", extraApi: " · Material3SearchWindowOptions",
            description: "Click the field or press Down to open search, then drag inward from either window edge to preview going back."),
        StatefulSearchSample(nameof(Material.ExpandedFullScreenContainedSearchBar),
            static (label, input, state, results, close) => Material.ExpandedFullScreenContainedSearchBar(label, input, state, results,
                window: new(AllowMouseBackGesture: true) { ShowCloseButton = true, CollapsedShape = new(CornerRadius: 12) }, closeLabel: close),
            extraArgument: "window: new(AllowMouseBackGesture: true) { ShowCloseButton = true, CollapsedShape = new(CornerRadius: 12) }, ",
            extraApi: " · Material3SearchWindowOptions · CollapsedShape",
            description: "Click the field or press Down to open search, then drag inward from either window edge to preview going back."),
        DestinationSample(nameof(Material.SingleChoiceSegmentedButtonRow),
            static (label, selected, labels) => Material.SingleChoiceSegmentedButtonRow(label, selected, labels), Input),
        Demo(nameof(Material.MultiChoiceSegmentedButtonRow), Input, "Choose any combination of filters and watch the ripple stay in the segment you press.", () =>
        {
            var downloaded = new UiState<bool>(true);
            var recent = new UiState<bool>(false);
            var notifications = new UiState<bool>(false);
            var saved = new UiState<bool>(false);
            var styled = new Material3SegmentedButtonOptions(
                Colors: new(Active: new(Container: new UiColor(25, 104, 93), Content: new(255, 255, 255), Border: new(113, 222, 188)),
                    DisabledInactive: new(Border: new(109, 114, 126))),
                Border: new(2), ContentPadding: new(14, 8));
            return Dux.Column(new UiFlexOptions(Spacing: 8),
                Material.MultiChoiceSegmentedButtonRow(
                    [Material.MultiChoiceSegmentedButton(GalleryText.Get("Downloaded only"), downloaded.Binding,
                         styled with
                         {
                             Content = new(Label: Material.TextButton(GalleryText.Get("Save"), () => saved.Value = true))
                             {
                                 InteractiveLabel = true
                             }
                         }),
                     Material.MultiChoiceSegmentedButton(GalleryText.Get("Recent activity"), recent.Binding,
                         styled with
                         {
                             Content = new(Label: Dux.Row(new UiFlexOptions(Spacing: 6, CrossAxisAlignment: UiCrossAxisAlignment.Center),
                                 Material.Text(GalleryText.Get("Recent activity")), Material.Badge("3")))
                             {
                                 InteractiveIcon = true,
                                 Icons = new(
                                     Material.IconButton(GalleryText.Get("Apply"), Material3Symbol.Check, () => saved.Value = true),
                                     Material.IconButton(GalleryText.Get("Clear"), Material3Symbol.Close, () => saved.Value = false))
                             }
                         }),
                     Material.MultiChoiceSegmentedButton(GalleryText.Get("Notifications"), notifications.Binding,
                        styled, enabled: false)],
                    width: 0, space: 2),
                Material.Text(() => GalleryText.Format("Active filters: {0}", (downloaded.Value ? 1 : 0) + (recent.Value ? 1 : 0))),
                Material.Text(() => saved.Value ? GalleryText.Get("Changes saved") : string.Empty));
        }) with { ApiText = "Material.MultiChoiceSegmentedButtonRow · Material3SegmentedButtonContent · Material3SegmentedButtonIconContent" },
        ToggleSample(nameof(Material.MultiChoiceSegmentedButton), static (label, selected) => Material.MultiChoiceSegmentedButton(label, selected)),
        Demo(nameof(Material.SegmentedButton), Input, NavigationDescription, () =>
        {
            var selected = new UiState<string?>("recent");
            var style = new Material3SegmentedButtonOptions(
                Colors: new(Active: new(Container: new UiColor(25, 104, 93), Content: new(255, 255, 255), Border: new(113, 222, 188))),
                Border: new(2), ContentPadding: new(14, 8));
            var polygon = Material3SurfacePolygon.FromPath(
            [
                new(new(.1f, 0),
                    [new(new(1, 0)), new(new(1, 1)), new(new(.1f, 1)), new(new(.1f, 0), new(0, 1), new(0, 0))]),
                new(new(.13f, .5f),
                    [new(new(.19f, .21f), new(.13f, .21f)), new(new(.25f, .5f), new(.25f, .21f)),
                     new(new(.19f, .79f), new(.25f, .79f)), new(new(.13f, .5f), new(.13f, .79f))])
            ]);
            return Material.SingleChoiceSegmentedButtonRow(GalleryText.Get("Material destinations"), selected.Binding,
                [Material.SegmentedButton("recent", GalleryText.Get("Recent activity"),
                    style with
                    {
                        Polygon = polygon,
                        Content = new() { Icons = new(Active: Material.Icon(Material3Symbol.Check, 18)) }
                    }),
                 Material.SegmentedButton("downloaded", GalleryText.Get("Downloaded only"),
                    style with { Content = new(Icon: Material.Icon(Material3Symbol.Menu, 16)), PrecisionPointerSizing = true }),
                 Material.SegmentedButton("disabled", GalleryText.Get("Notifications"), style, enabled: false)],
                width: 540, space: 2);
        }) with { ApiText = "Material.SegmentedButton · Material.SingleChoiceSegmentedButtonRow · Material3SurfacePolygon · Material3SegmentedButtonContent · Material3SegmentedButtonIconContent" },

        TabRowSample(nameof(Material.PrimaryTabRow), static (label, items, selected) => Material.PrimaryTabRow(label, items, selected)),
        TabRowSample(nameof(Material.SecondaryTabRow), static (label, items, selected) => Material.SecondaryTabRow(label, items, selected,
            new Material3TabRowAppearance(ShowDivider: false)
            {
                IndicatorHeight = 5,
                IndicatorLayout = new()
                {
                    Animate = true,
                    Calculate = static request =>
                    {
                        var tab = request.GetTabPosition(request.SelectedIndex);
                        return request.DefaultBounds with { X = tab.Start + (tab.Width - tab.ContentWidth) / 2, Width = tab.ContentWidth };
                    }
                }
            }),
            appearanceSource: """
                new Material3TabRowAppearance(ShowDivider: false)
                {
                    IndicatorHeight = 5,
                    IndicatorLayout = new()
                    {
                        Animate = true,
                        Calculate = static request =>
                        {
                            var tab = request.GetTabPosition(request.SelectedIndex);
                            return request.DefaultBounds with { X = tab.Start + (tab.Width - tab.ContentWidth) / 2, Width = tab.ContentWidth };
                        }
                    }
                }
                """),
        TabRowSample(nameof(Material.PrimaryScrollableTabRow), static (label, items, selected) =>
            Material.PrimaryScrollableTabRow(label, items, selected, GalleryText.Get("Previous tabs"), GalleryText.Get("Next tabs")), scroll: true),
        TabRowSample(nameof(Material.SecondaryScrollableTabRow), static (label, items, selected) =>
            Material.SecondaryScrollableTabRow(label, items, selected, GalleryText.Get("Previous tabs"), GalleryText.Get("Next tabs")), scroll: true),
        NavigationBarSurfaceSample(),
        ShortNavigationBarSurfaceSample(),
        NavigationRailSurfaceSample(),
        DestinationSample(nameof(Material.WideNavigationRail), Material.WideNavigationRail),
        StandaloneTabSample(leading: false),
        StandaloneTabSample(leading: true),
        ConfiguredDestinationSample(nameof(Material.NavigationBarItem), nameof(Material.NavigationBar), Material.NavigationBar),
        ShortDestinationSample(),
        ConfiguredDestinationSample(nameof(Material.NavigationRailItem), nameof(Material.NavigationRail), Material.NavigationRail),
        WideDestinationSample(),
        DrawerDestinationSample(),
        TopBarSample(nameof(Material.TopAppBar), static (title, navigation, actions) => Material.TopAppBar(title, navigation, actions)),
        TopBarSample(nameof(Material.CenterAlignedTopAppBar), static (title, navigation, actions) => Material.CenterAlignedTopAppBar(title, navigation, actions)),
        TopBarSample(nameof(Material.MediumTopAppBar), static (title, navigation, actions) => Material.MediumTopAppBar(title, navigation, actions)),
        Demo(nameof(Material.ScrollableAppBars), Navigation, "Drag or turn the mouse wheel over the inner list. Watch the app bars collapse in order and the outer list pick up the remaining movement.", () =>
        {
            UiWidget BuildPanel(string title, Material3AppBarScrollMode mode, bool hideBottom = false,
                Material3AppBarAnimations? animations = null, bool nested = false, bool reverseLayout = false)
            {
                var top = Material.MediumTopAppBar(title);
                var entries = Enumerable.Range(1, 14).Select(index =>
                    Material.ListItem($"{GalleryText.Get("Recent activity")} {index}", GalleryText.Get("All files"))).ToArray();
                var bottom = hideBottom ? Material.BottomAppBar(Material.Text(GalleryText.Get("All files"))) : null;
                var content = nested
                    ? Dux.Column(new UiFlexOptions(), [
                        Dux.ScrollView(Dux.Column(new UiFlexOptions(), entries[..5]), new(Height: 104)),
                        .. entries[5..]
                    ])
                    : Dux.Column(new UiFlexOptions(), entries);
                return Dux.SizedBox(Material.ScrollableAppBars(top, content,
                    mode, new Material3AppBarScrollOptions { ShareReverseScroll = false }, height: 300, animations: animations,
                    bottomBar: bottom, hideBottomBarOnScroll: hideBottom, allowMouseContentDrag: true, reverseLayout: reverseLayout), width: 310);
            }

            UiWidget ActivityRows(int count) => Dux.Column(new UiFlexOptions(), Enumerable.Range(1, count)
                .Select(index => Material.ListItem($"{GalleryText.Get("Recent activity")} {index}", GalleryText.Get("All files"))).ToArray());
            var innerPage = Material.ScrollableAppBars(Material.MediumTopAppBar(GalleryText.Get("Inner app bar")),
                ActivityRows(6), Material3AppBarScrollMode.ExitUntilCollapsed, height: 220,
                motion: Material3AppBarMotion.None, allowMouseContentDrag: true);
            var nestedPages = Dux.SizedBox(Material.ScrollableAppBars(Material.MediumTopAppBar(GalleryText.Get("Outer app bar")),
                Dux.Column(new UiFlexOptions(Spacing: 8, MainAxisSize: UiMainAxisSize.Min), innerPage, ActivityRows(5)),
                Material3AppBarScrollMode.ExitUntilCollapsed, height: 340, motion: Material3AppBarMotion.None,
                allowMouseContentDrag: true), width: 310);

            var barState = new Material3AppBarState();
            var position = new UiState<float>(0);
            var followList = new UiState<bool>(true);
            var behavior = new Material3AppBarScrollBehavior(Material3AppBarScrollMode.EnterAlways,
                new Material3AppBarScrollOptions(TopState: barState, ContentPosition: position.Binding,
                    TopCanScroll: followList.Binding, BottomCanScroll: followList.Binding));
            var statePanel = Dux.SizedBox(Dux.Column(new UiFlexOptions(Spacing: 8),
                Material.Switch(GalleryText.Get("Move app bars when the list scrolls"), followList.Binding),
                Material.OutlinedButton(GalleryText.Get("Reset"), () =>
                {
                    barState.HeightOffset = 0;
                    behavior.BottomState.HeightOffset = 0;
                    position.Value = 0;
                }),
                Material.ConnectTopAppBar(Material.MediumTopAppBar(GalleryText.Get("Recent activity")), behavior),
                Material.AppBarScrollView(ActivityRows(12), behavior, height: 156, allowMouseContentDrag: true),
                Material.ConnectBottomAppBar(Material.BottomAppBar(Material.Text(GalleryText.Get("All files"))), behavior)), width: 310);

            return Dux.Wrap(new UiWrapOptions(Spacing: 12, RunSpacing: 12),
                BuildPanel(GalleryText.Get("Pinned app bar"), Material3AppBarScrollMode.Pinned, hideBottom: true),
                BuildPanel(GalleryText.Get("Enter always"), Material3AppBarScrollMode.EnterAlways),
                BuildPanel(GalleryText.Get("Reverse list with app bar priority"), Material3AppBarScrollMode.EnterAlways, reverseLayout: true),
                BuildPanel(GalleryText.Get("Exit until collapsed"), Material3AppBarScrollMode.ExitUntilCollapsed),
                BuildPanel(GalleryText.Get("Custom app bar motion"), Material3AppBarScrollMode.EnterAlways, hideBottom: true,
                    animations: new(
                        Top: new(Fling: new(Material3AppBarDecay.Exponential, FrictionMultiplier: 2),
                            Snap: new(Material3AppBarSnap.Tween, DurationSeconds: .65f, Easing: UiAnimationEasing.InOutSine)),
                        Bottom: new(Material3AppBarMotion.SnapOnly, Snap: new(Stiffness: 300, DampingRatio: 1.4f)))),
                BuildPanel(GalleryText.Get("Nested scrolling"), Material3AppBarScrollMode.ExitUntilCollapsed,
                    hideBottom: true, nested: true), nestedPages, statePanel);
        }) with { IsWidget = false, ApiText = "Material.ScrollableAppBars · Material.MediumTopAppBar · Dux.ScrollView" },
        ExternalAppBarSample(nameof(Material.ConnectTopAppBar), includeTop: true, includeBottom: false),
        ExternalAppBarSample(nameof(Material.ConnectBottomAppBar), includeTop: false, includeBottom: true),
        ExternalAppBarSample(nameof(Material.AppBarScrollView), includeTop: true, includeBottom: true),
        CustomVerticalScrollSample(),
        TopBarSample(nameof(Material.LargeTopAppBar), static (title, navigation, actions) => Material.LargeTopAppBar(title, navigation, actions)),
        TopBarSample(nameof(Material.MediumFlexibleTopAppBar), static (title, navigation, actions) =>
            Material.MediumFlexibleTopAppBar(title, GalleryText.Get("Recent activity"), navigation, actions), subtitle: true),
        TopBarSample(nameof(Material.LargeFlexibleTopAppBar), static (title, navigation, actions) =>
            Material.LargeFlexibleTopAppBar(title, GalleryText.Get("Recent activity"), navigation, actions), subtitle: true),
        Demo(nameof(Material.TwoRowsTopAppBar), Navigation, SurfaceDescription, () =>
            Material.ScrollableAppBars(Material.TwoRowsTopAppBar(
                new Material3AppBarTitleContent(Material.Text(GalleryText.Get("Material destinations")),
                    Material.Text(GalleryText.Get("Recent activity"))),
                new Material3AppBarTitleContent(Material.Text(GalleryText.Get("All files")))),
                Dux.SizedBox(Material.Text(GalleryText.Get("All files")), height: 560),
                Material3AppBarScrollMode.ExitUntilCollapsed, height: 260)),
        BottomBarSample(nameof(Material.BottomAppBar), Material.BottomAppBar, static content => Material.BottomAppBar(content)),
        BottomBarSample(nameof(Material.FlexibleBottomAppBar), static (actions, fab) => Material.FlexibleBottomAppBar(actions, fab),
            static content => Material.FlexibleBottomAppBar(content)),
        AdaptiveAppBarSample(nameof(Material.AppBarRow), vertical: false),
        AdaptiveAppBarSample(nameof(Material.AppBarColumn), vertical: true),
        Demo(nameof(Material.AppBarOverflowIndicator), Navigation, "Open the app bar menu to use a control inside it.", () =>
        {
            var selected = new UiState<string>("");
            var pinned = new UiState<bool>(false);
            var menu = new Material3AppBarMenuState();
            Material3AppBarAction[] commands =
            [
                new("apply", GalleryText.Get("Apply"), Material3Symbol.Check),
                new("options", GalleryText.Get("Filter options"))
                {
                    InlineContent = Material.Switch(GalleryText.Get("Filter options"), pinned.Binding),
                    MenuContent = Material.Switch(GalleryText.Get("Filter options"), pinned.Binding)
                },
                new("reset", GalleryText.Get("Reset"), Material3Symbol.Close)
            ];
            var label = GalleryText.Get("More app bar actions");
            return Dux.Column(new UiFlexOptions(Spacing: 8),
                Material.AppBarRow(new(State: menu, Trigger: Material.AppBarOverflowIndicator(label, menu)),
                    label, selected.Binding, commands, maxItemCount: 2),
                Material.TextButton(GalleryText.Get("More options"), menu.Show), Material.Text(() => selected.Value));
        }),
        Demo(nameof(Material.HorizontalFloatingToolbar), Navigation,
            "Collapse both toolbars to compare the actions that stay visible.", () =>
        {
            var expanded = new UiState<bool>(true);
            var accessibilityCollapsed = new UiState<bool>(false);
            var status = new UiState<string>("");
            UiWidget Action(string label, Material3Symbol symbol) =>
                Material.IconButton(GalleryText.Get(label), symbol, () => status.Value = GalleryText.Get(label));
            UiWidget SideToolbar() => Material.HorizontalFloatingToolbar(GalleryText.Get("Toolbar with side actions"),
                [Material.FilledTonalButton(GalleryText.Get("Apply"), () => status.Value = GalleryText.Get("Apply"))],
                expanded.Binding, new Material3FloatingToolbarOptions(
                    Leading: [Action("Reset", Material3Symbol.Close)],
                    Trailing: [Action("More options", Material3Symbol.More)],
                    ExpandedElevation: 6, CollapsedElevation: 2)
                { AccessibilityCollapsed = accessibilityCollapsed.Binding });
            var toolbarHost = new UiPresenceGroupWidget([SideToolbar()], new(ReducedMotion: true));
            var instance = 0;
            return Dux.Column(new UiFlexOptions(Spacing: 12),
                Material.Switch(GalleryText.Get("Expand floating toolbars"), expanded.Binding),
                Material.TextButton(GalleryText.Get("Recreate toolbar"), () => toolbarHost.SetItems(
                    [new((++instance).ToString(System.Globalization.CultureInfo.InvariantCulture), SideToolbar())])),
                toolbarHost,
                Dux.SizedBox(Material.HorizontalFloatingToolbar(GalleryText.Get("Toolbar with FAB"),
                    [Action("Apply", Material3Symbol.Check), Action("Reset", Material3Symbol.Close),
                        Action("More options", Material3Symbol.More), Action("Edit", Material3Symbol.Edit)], expanded.Binding, new(
                        FloatingActionButton: Material.FloatingActionButton(GalleryText.Get("Add"), Material3Symbol.Add,
                            () => status.Value = GalleryText.Get("Add")), Vibrant: true)
                    { Spring = new(Stiffness: 100, DampingRatio: .55f) }), width: 192),
                Material.MaterialExpressiveTheme(Material.HorizontalFloatingToolbar(GalleryText.Get("Toolbar with custom colors"),
                    [Material.Text(GalleryText.Get("Appearance")), Action("Apply", Material3Symbol.Check)], expanded.Binding,
                    new Material3FloatingToolbarOptions(
                        Leading: [Action("Edit", Material3Symbol.Edit), Action("Reset", Material3Symbol.Close)],
                        Trailing: [Action("More options", Material3Symbol.More), Action("Schedule", Material3Symbol.Calendar)],
                        ContainerColor: new UiColor(25, 72, 64), ContentColor: new UiColor(238, 246, 189), ExpandedElevation: 4,
                        Timing: new(.48f) { Curve = new(.2, 0, 0, 1) })
                    {
                        Polygon = Material3SurfacePolygon.FromVertices([new(.15f, 0), new(1, 0), new(1, .72f),
                            new(.85f, 1), new(0, 1), new(0, .28f)])
                    }), spatialDurationSeconds: .48f, effectsDurationSeconds: .22f),
                Material.Text(() => status.Value));
        }),
        Demo(nameof(Material.ScrollableFloatingToolbar), Navigation,
            "Scroll each panel down and back up. Drag the second toolbar toward the edge to hide it.", () =>
        {
            var expanded = new UiState<bool>(true);
            var exit = new Material3FloatingToolbarState();
            var behavior = new Material3FloatingToolbarScrollBehavior();
            var status = new UiState<string>("");
            UiWidget ScrollContent() => Dux.Column(new UiFlexOptions(Spacing: 16),
                Enumerable.Range(1, 24).Select(i => Material.Text(GalleryText.Format("Item {0}", i))).ToArray());
            UiWidget Tool(string label, Material3Symbol symbol) =>
                Material.IconButton(GalleryText.Get(label), symbol, () => status.Value = GalleryText.Get(label));
            return Dux.Column(new UiFlexOptions(Spacing: 12),
                Material.Text(GalleryText.Get("Collapse after scrolling"), Material3TextStyle.TitleSmall),
                Material.ScrollableFloatingToolbar(
                    Material.HorizontalFloatingToolbar(GalleryText.Get("Toolbar with side actions"),
                        [Tool("Apply", Material3Symbol.Check)], expanded.Binding, new(
                            Leading: [Tool("Reset", Material3Symbol.Close)],
                            Trailing: [Tool("More options", Material3Symbol.More)])),
                    ScrollContent(), new(Height: 192, AllowMouseContentDrag: true)),
                Dux.Row(new UiFlexOptions(Spacing: 8, CrossAxisAlignment: UiCrossAxisAlignment.Center),
                    Material.Text(GalleryText.Get("Hide at the bottom edge"), Material3TextStyle.TitleSmall),
                    Material.TextButton(GalleryText.Get("Show toolbar"), () => exit.Offset = 0)),
                Material.ConnectFloatingToolbar(
                    Material.HorizontalFloatingToolbar(GalleryText.Get("Filter options"),
                        [Tool("Apply", Material3Symbol.Check), Tool("Reset", Material3Symbol.Close)]),
                    new UiScrollView(ScrollContent(), new UiScrollOptions { AllowMouseContentDrag = true })
                    {
                        NestedScrollConnection = behavior
                    },
                    behavior, new Material3FloatingToolbarScrollOptions(Height: 192, ExpandCollapse: false,
                        ExitDirection: Material3FloatingToolbarExitDirection.Bottom) { State = exit }),
                Material.Text(() => status.Value));
        }) with { IsWidget = false },
        Demo(nameof(Material.ConnectFloatingToolbar), Navigation,
            "Scroll the existing viewport to move the floating toolbar.", () =>
        {
            var behavior = new Material3FloatingToolbarScrollBehavior();
            var expanded = new UiState<bool>(true);
            var viewport = new UiScrollView(Dux.Column(new UiFlexOptions(Spacing: 12),
                Enumerable.Range(1, 20).Select(i => Material.Text(GalleryText.Format("Item {0}", i))).ToArray()),
                new UiScrollOptions { AllowMouseContentDrag = true }) { NestedScrollConnection = behavior };
            return Material.ConnectFloatingToolbar(
                Material.HorizontalFloatingToolbar(GalleryText.Get("Filter options"),
                    [Material.Text(GalleryText.Get("Downloads"))], expanded.Binding,
                    new(Trailing: [Material.Text(GalleryText.Get("More options"))])),
                viewport, behavior, new(Height: 184));
        }) with { IsWidget = false },
        Demo(nameof(Material.FloatingToolbarScrollView), Navigation,
            "Scroll from the end of the list to see the toolbar respond to a reversed viewport.", () =>
        {
            var behavior = new Material3FloatingToolbarScrollBehavior();
            var expanded = new UiState<bool>(true);
            var content = Dux.Column(new UiFlexOptions(Spacing: 12),
                Enumerable.Range(1, 20).Select(i => Material.Text(GalleryText.Format("Item {0}", i))).ToArray());
            return Material.ConnectFloatingToolbar(
                Material.HorizontalFloatingToolbar(GalleryText.Get("Filter options"),
                    [Material.Text(GalleryText.Get("Downloads"))], expanded.Binding,
                    new(Trailing: [Material.Text(GalleryText.Get("More options"))])),
                Material.FloatingToolbarScrollView(content, behavior, allowMouseContentDrag: true, reverseVertical: true),
                behavior, new(Height: 184));
        }) with { IsWidget = false },
        Demo(nameof(Material.VerticalFloatingToolbar), Navigation,
            "Collapse both toolbars to compare the actions that stay visible.", () =>
        {
            var expanded = new UiState<bool>(true);
            var status = new UiState<string>("");
            UiWidget Action(string label, Material3Symbol symbol) =>
                Material.IconButton(GalleryText.Get(label), symbol, () => status.Value = GalleryText.Get(label));
            return Dux.Column(new UiFlexOptions(Spacing: 12),
                Material.Switch(GalleryText.Get("Expand floating toolbars"), expanded.Binding),
                Dux.Row(new UiFlexOptions(Spacing: 16, MainAxisSize: UiMainAxisSize.Min),
                    Material.VerticalFloatingToolbar(GalleryText.Get("Toolbar with side actions"),
                        [Material.FilledTonalButton(GalleryText.Get("Apply"), () => status.Value = GalleryText.Get("Apply"))], expanded.Binding,
                        new Material3FloatingToolbarOptions(
                            Leading: [Action("Reset", Material3Symbol.Close)],
                            Trailing: [Action("More options", Material3Symbol.More)],
                            ExpandedElevation: 6, CollapsedElevation: 2,
                            Corners: new(TopStart: new(Radius: 26), TopEnd: new(Radius: 12),
                                BottomEnd: new(Radius: 26), BottomStart: new(Radius: 12))) { CutCorners = true }),
                    Dux.SizedBox(Material.VerticalFloatingToolbar(GalleryText.Get("Toolbar with FAB"),
                        [Action("Apply", Material3Symbol.Check), Action("Reset", Material3Symbol.Close),
                            Action("More options", Material3Symbol.More), Action("Edit", Material3Symbol.Edit)], expanded.Binding, new(
                            FloatingActionButton: Material.FloatingActionButton(GalleryText.Get("Add"), Material3Symbol.Add,
                                () => status.Value = GalleryText.Get("Add")), FabPosition: Material3FloatingToolbarFabPosition.Start,
                            Vibrant: true, Timing: new(.24f)
                            {
                                DelaySeconds = .06f,
                                Keyframes = [new(.35f, .2f)],
                                KeyframeInterpolation = UiKeyframeInterpolation.MonotoneSpline,
                                KeyframeValues = UiKeyframeValues.Absolute,
                                Repeat = new(3, UiAnimationRepeatMode.Reverse),
                            })), height: 192)),
                Material.Text(() => status.Value));
        }),
        Demo(nameof(Material.Scaffold), Navigation, "Position the floating action button and show a snackbar.", () =>
        {
            var selected = new UiState<int>((int)Material3FabPosition.End);
            UiWidget Preview(Material3FabPosition position)
            {
                var messages = new Material3SnackbarHostState();
                void Show() => messages.Show(GalleryText.Get("Changes saved"));
                return Material.Scaffold(Material.TextButton(GalleryText.Get("Show a snackbar"), Show),
                    new Material3ScaffoldOptions(Height: 320, FabPosition: position, ContentWindowInsets: new(Left: 12, Right: 20, Bottom: 12)),
                    topBar: Material.TopAppBar(GalleryText.Get("Material destinations")),
                    bottomBar: Material.BottomAppBar(Material.Text(GalleryText.Get("All files"))),
                    snackbarHost: Material.SnackbarHost(messages),
                    floatingAction: Material.FloatingActionButton(GalleryText.Get("Add"), Material3Symbol.Add, Show));
            }
            return Dux.Column(new UiFlexOptions(Spacing: 8),
                Material.SingleChoiceSegmentedButtonRow(GalleryText.Get("Floating action position"), selected.Binding,
                    [GalleryText.Get("Start edge"), GalleryText.Get("Center"), GalleryText.Get("End edge"), GalleryText.Get("Over the bottom bar")]),
                Dux.PageSwitch(selected, () => Preview(Material3FabPosition.Start), () => Preview(Material3FabPosition.Center),
                    () => Preview(Material3FabPosition.End), () => Preview(Material3FabPosition.EndOverlay)));
        }),

        CardSample(nameof(Material.Card), Material.Card, Material.Card, Material.Card),
        CardSample(nameof(Material.ElevatedCard), Material.ElevatedCard, Material.ElevatedCard, Material.ElevatedCard),
        CardSample(nameof(Material.OutlinedCard), Material.OutlinedCard, Material.OutlinedCard, Material.OutlinedCard),
        Demo(nameof(Material.Surface), Surfaces, "Press near the edges to see how the ripple follows each surface outline.", () =>
        {
            var selected = new UiState<bool>(false);
            var checkedState = new UiState<bool>(false);
            var message = new UiState<string>("");
            var interaction = new UiInteractionSource();
            var style = new Material3SurfaceOptions(CornerRadius: 18, Border: new(Width: 1), TonalElevation: 4);
            var hexagon = new Material3SurfacePolygon(sides: 6);
            var notched = Material3SurfacePolygon.FromVertices(
                [new(0, 0), new(.35f, 0), new(.5f, .4f), new(.65f, 0), new(1, 0), new(1, 1), new(0, 1)]);
            var corners = new Material3SurfaceCorners(TopStart: new(Percent: 70), TopEnd: new(Radius: 6),
                BottomEnd: new(Radius: 24), BottomStart: new(Radius: 8));
            UiWidget Rounded(string label, UiFlowDirection direction) =>
                new UiThemeProvider(Material.Surface(label,
                    Dux.SizedBox(Dux.Center(Material.Text(label)), width: 204, height: 56),
                    () => message.Value = label, style with { CornerRadius = 0, Corners = corners, ShadowElevation = 3 }),
                    paintBackground: false) { Direction = direction };
            UiWidget Shaped(string label, Material3SurfacePolygon polygon) =>
                Material.Surface(label, Dux.SizedBox(Dux.Center(Material.Text(label)), width: 150, height: 56),
                    () => message.Value = label, style with { CornerRadius = 0, Polygon = polygon, ShadowElevation = 3 });
            UiWidget Preview(string label) => Material.Surface(
                Dux.Column(new UiFlexOptions(Spacing: 12), Material.Text(label),
                    Material.Surface(Material.Text(GalleryText.Get("Inner surface (+6)")),
                        new Material3SurfaceOptions(TonalElevation: 6, CornerRadius: 12, ShadowElevation: 2), padding: 16)),
                new Material3SurfaceOptions(TonalElevation: 4, CornerRadius: 24, Border: new(Width: 1)), padding: 20);
            return Dux.Column(new UiFlexOptions(Spacing: 12),
                Dux.Wrap(new UiWrapOptions(Spacing: 12, RunSpacing: 8), Preview(GalleryText.Get("Outer surface (+4)")),
                    Material.TonalElevationScope(Preview(GalleryText.Get("Tint disabled")), enabled: false)),
                Dux.Wrap(new UiWrapOptions(Spacing: 12, RunSpacing: 8),
                    Material.Label(
                        Material.Surface(GalleryText.Get("Open folder summary"),
                            Material.Text(GalleryText.Get("Open folder summary")),
                            () => message.Value = GalleryText.Get("Folder summary opened"), style, padding: 12,
                            interactionSource: interaction),
                        GalleryText.Get("Open folder details"), interaction),
                    Material.Surface(GalleryText.Get("Select downloads folder"),
                        Material.Text(() => selected.Value ? GalleryText.Get("Downloads folder selected") : GalleryText.Get("Select downloads folder")),
                        selected.Binding, () => selected.Value = true, style, padding: 12),
                    Material.Surface(GalleryText.Get("Show hidden files"),
                        Material.Text(() => checkedState.Value ? GalleryText.Get("Hidden files shown") : GalleryText.Get("Show hidden files")),
                        checkedState.Binding, style, padding: 12)),
                Dux.Wrap(new UiWrapOptions(Spacing: 12, RunSpacing: 12),
                    Material.Surface(GalleryText.Get("Cut corners"),
                        Dux.SizedBox(Dux.Center(Material.Text(GalleryText.Get("Cut corners"))), width: 150, height: 56),
                        () => message.Value = GalleryText.Get("Cut corners"), style with { CutCorners = true, ShadowElevation = 3 }),
                    Shaped(GalleryText.Get("Hexagonal surface"), hexagon),
                    Shaped(GalleryText.Get("Notched surface"), notched)),
                Dux.Wrap(new UiWrapOptions(Spacing: 12, RunSpacing: 12),
                    Rounded(GalleryText.Get("Corners in left-to-right layout"), UiFlowDirection.LeftToRight),
                    Rounded(GalleryText.Get("Corners in right-to-left layout"), UiFlowDirection.RightToLeft)),
                Material.Text(() => message.Value));
        }),
        Demo(nameof(Material.TonalElevationScope), Surfaces, "Turn tint back on inside a scope that disables it.", () =>
            Material.TonalElevationScope(Material.Surface(Dux.Column(new UiFlexOptions(Spacing: 12),
                Material.Text(GalleryText.Get("Tint disabled")),
                Material.TonalElevationScope(Material.Surface(Material.Text(GalleryText.Get("Tint enabled again")),
                    new Material3SurfaceOptions(TonalElevation: 6), padding: 16), enabled: true)),
                new Material3SurfaceOptions(TonalElevation: 4), padding: 16), enabled: false)) with { IsWidget = false },
        Demo(nameof(Material.SwipeToDismissBox), Surfaces,
            "Swipe in either direction. Reverse before releasing to return to the center, or grab the card while it is moving.", () =>
        {
            var state = new Material3SwipeToDismissBoxState();
            var fraction = new UiState<float>(0);
            var panel = Material.SwipeToDismissBox(
                Dux.Align(Dux.SizedBox(Material.Card(GalleryText.Get("Recent activity"),
                    Material.Text(GalleryText.Get("Swipe or press an arrow key"))), width: 255), new(-1, 0)),
                Material.Surface(Dux.Align(Material.Text(() => fraction.Value >= 0
                    ? GalleryText.Get("Start to end") : GalleryText.Get("End to start")), new(1, 0)),
                    new(TonalElevation: 4), padding: 12),
                state, GalleryText.Get("Swipe preview"), displacementFraction: fraction.Binding,
                keyHint: GalleryText.Get("Use an arrow key to dismiss and Escape to restore."),
                dismissActionLabel: GalleryText.Get("Dismiss card"), restoreActionLabel: GalleryText.Get("Restore card"));
            return Dux.Column(new UiFlexOptions(Spacing: 8), Dux.SizedBox(panel, width: 420),
                Dux.Row(new UiFlexOptions(Spacing: 8),
                    Material.OutlinedButton(GalleryText.Get("Dismiss card"), () => _ = state.DismissAsync(Material3SwipeToDismissValue.StartToEnd)),
                    Material.OutlinedButton(GalleryText.Get("Restore card"), () => _ = state.ResetAsync())),
                Material.Text(() => state.SettledValue == Material3SwipeToDismissValue.Settled
                    ? GalleryText.Format("Swipe displacement {0:P0}", fraction.Value)
                    : GalleryText.Get("Card dismissed")));
        }) with { ApiText = "Material.SwipeToDismissBox · Material3SwipeToDismissBoxState · DismissAsync · ResetAsync" },
        Demo(nameof(Material.PullToRefreshBox), Surfaces,
            "Pull past the top to compare the circular shadow, the flat expressive indicator, and the elevated hexagonal indicator.", () =>
        {
            var refreshing = new UiState<bool>(false);
            var count = new UiState<int>(0);
            var activity = GalleryText.Get("Activity {0}");
            UiWidget Rows(string label, bool nested = false, bool customViewport = false)
            {
                var rows = Enumerable.Range(1, customViewport ? 7 : 12).Select(i =>
                    Material.Card(string.Format(activity, i), Material.Text(GalleryText.Get("Recent activity")))).ToArray();
                var column = new UiFlexOptions(Spacing: 6, CrossAxisAlignment: UiCrossAxisAlignment.Stretch);
                return customViewport
                    ? DemoScrollWidgets.VerticalViewport(label,
                        Dux.ScrollView(Dux.Column(column, rows[..5])),
                        Dux.Column(column, rows[5..]), new UiState<bool>(false).Binding)
                    : nested
                        ? Dux.Column(column, [Dux.ScrollView(Dux.Column(column, rows[..5]), new(Height: 124)), .. rows[5..]])
                        : Dux.Column(column, rows);
            }
            UiWidget Preview(string label, UiWidget content, Material3RefreshIndicatorStyle style = Material3RefreshIndicatorStyle.Expressive,
                bool customViewport = false, Material3RefreshIndicatorOptions? appearance = null)
            {
                var distance = new UiState<float>(0);
                var box = Material.PullToRefreshBox(content, refreshing.Binding, () =>
                {
                    refreshing.Value = true;
                    count.Value++;
                }, label, appearance ?? new(), contentHandlesScroll: customViewport, height: 272, width: 380, distanceFraction: distance.Binding,
                    keyHint: GalleryText.Get("Press Enter to refresh."), indicatorStyle: style);
                return Dux.Column(new UiFlexOptions(Spacing: 6), Material.Text(label), box,
                    Material.Text(() => GalleryText.Format("Pull distance {0:P0}", distance.Value)));
            }
            return Dux.Column(new UiFlexOptions(Spacing: 8), Dux.Wrap(new UiWrapOptions(Spacing: 12, RunSpacing: 12),
                Preview(GalleryText.Get("Circular refresh indicator"), Rows(activity), Material3RefreshIndicatorStyle.Circular),
                Preview(GalleryText.Get("Expressive refresh indicator"), Rows(activity, nested: true)),
                Preview(GalleryText.Get("Custom vertical viewport"), Rows(GalleryText.Get("Custom vertical viewport"), customViewport: true),
                    customViewport: true, appearance: new(Elevation: 6, MaxDistance: 100, Shape: new(sides: 6))
                    { Width = 60, Height = 48 }),
                Preview(GalleryText.Get("Virtual list"), DemoScrollWidgets.RefreshList(activity)),
                Preview(GalleryText.Get("Virtual grid"), DemoScrollWidgets.RefreshGrid(GalleryText.Get("Row {0:N0}, column {1:N0}")))), Material.Text(() =>
                GalleryText.Format("Refresh requests: {0}", count.Value)),
                Material.OutlinedButton(GalleryText.Get("Finish refresh"), () => refreshing.Value = false));
        }) with { ApiText = "Material.PullToRefreshBox · Material3RefreshIndicatorOptions · Dux.VirtualList · Dux.VirtualGrid · distanceFraction" },
        CarouselSample(nameof(Material.HorizontalCenteredHeroCarousel),
            "Drag the carousel to watch each outline and border follow the visible card. Release slowly or quickly to compare which card comes into focus.",
            static (label, selected, cards) => Material.HorizontalCenteredHeroCarousel(label, selected, cards, width: 620,
                height: 220, itemSpacing: 8, directionalPadding: new(Start: 16, Top: 8, End: 28, Bottom: 12)), ""),
        CarouselSample(nameof(Material.HorizontalMultiBrowseCarousel),
            "Swipe slowly to move to an adjacent card. A fast fling can move several cards before snapping.",
            static (label, selected, cards) => Material.HorizontalMultiBrowseCarousel(label, selected, cards, 198, width: 620,
                height: 190, itemSpacing: 8, directionalPadding: new(Start: 16, Top: 8, End: 28, Bottom: 12),
                flingMode: Material3CarouselFlingMode.MultiBrowse,
                motion: new(new(Material3CarouselSnap.Tween, DurationSeconds: .28f),
                    new(Material3CarouselDecay.Exponential, FrictionMultiplier: 1.15f))), "198, ", 190,
            ", flingMode: Material3CarouselFlingMode.MultiBrowse, motion: new(new(Material3CarouselSnap.Tween, DurationSeconds: .28f), new(Material3CarouselDecay.Exponential, FrictionMultiplier: 1.15f))"),
        CarouselSample(nameof(Material.HorizontalUncontainedCarousel),
            "Swipe sideways and release. The cards coast and stop between items, and the outer padding appears at the ends.",
            static (label, selected, cards) => Material.HorizontalUncontainedCarousel(label, selected, cards, 220, width: 620,
                height: 190, itemSpacing: 8, directionalPadding: new(Start: 16, Top: 8, End: 28, Bottom: 12)), "220, ", 190),
        Demo("Nested carousel scroll", Surfaces,
            "Swipe a card quickly and release before the end. The outer view keeps scrolling when the carousel reaches its edge.", () =>
        {
            var selected = new UiState<int>(1);
            var carousel = Material.HorizontalUncontainedCarousel(GalleryText.Get("Photo collection"), selected.Binding,
            [
                Material.Card(GalleryText.Get("Lake panorama"), Material.Text(GalleryText.Get("Morning"))),
                Material.ElevatedCard(GalleryText.Get("Forest"), Material.Text(GalleryText.Get("Afternoon"))),
                Material.OutlinedCard(GalleryText.Get("Garden path"), Material.Text(GalleryText.Get("Evening"))),
            ], itemWidth: 228, width: 410, height: 150, itemSpacing: 8);
            var next = Dux.SizedBox(Material.ElevatedCard(GalleryText.Get("Harbor"),
                Material.Text(GalleryText.Get("Recent activity"))), width: 260, height: 150);
            var outer = Dux.ScrollView(Dux.Row(new UiFlexOptions(Spacing: 12, MainAxisSize: UiMainAxisSize.Min), carousel, next),
                new(UiScrollAxis.Horizontal, Width: 470, Height: 178));
            return Dux.Column(new UiFlexOptions(Spacing: 8, MainAxisSize: UiMainAxisSize.Min), outer,
                Material.Text(() => GalleryText.Format("Outer scroll: {0:0} px", outer.Offset.X)));
        }) with { IsWidget = false, ApiText = "Material.HorizontalUncontainedCarousel · Dux.ScrollView" },
        Demo("Carousel in a vertical scroll view", Surfaces,
            "Drag a card sideways to browse photos, or drag upward to scroll the activity below it. Try the same gestures with a mouse or on a touch screen.", () =>
        {
            var selected = new UiState<int>(1);
            var carousel = Material.HorizontalCenteredHeroCarousel(GalleryText.Get("Photo collection"), selected.Binding,
            [
                Material.Card(GalleryText.Get("Lake panorama"), Material.Text(GalleryText.Get("Morning"))),
                Material.ElevatedCard(GalleryText.Get("Forest"), Material.Text(GalleryText.Get("Afternoon"))),
                Material.OutlinedCard(GalleryText.Get("Garden path"), Material.Text(GalleryText.Get("Evening"))),
            ], width: 480, height: 136, itemSpacing: 8);
            var scrollOptions = new UiScrollOptions(Width: 490, Height: 214) { AllowMouseContentDrag = true };
            return Dux.ScrollView(Dux.Column(new UiFlexOptions(Spacing: 10, MainAxisSize: UiMainAxisSize.Min),
                carousel, Material.Text(GalleryText.Get("Recent activity")),
                Material.Card(GalleryText.Get("Harbor"), Material.Text(GalleryText.Get("Morning"))),
                Material.Card(GalleryText.Get("Night sky"), Material.Text(GalleryText.Get("Evening")))), scrollOptions);
        }) with { IsWidget = false, ApiText = "Material.HorizontalCenteredHeroCarousel · Dux.ScrollView · UiScrollOptions.AllowMouseContentDrag" },
        VirtualCarouselSample(),
        Demo("Carousel with on-demand cards", Surfaces, "Move to the last card in a list of 100,000 items.", () =>
        {
            var state = new Material3CarouselState();
            var source = new Material3CarouselItems(100_000, index =>
                Material.OutlinedCard(GalleryText.Format("Virtual card {0:N0}", index + 1),
                    Material.Text(GalleryText.Get("Recent activity"))));
            return Dux.Column(new UiFlexOptions(Spacing: 8),
                Material.HorizontalCenteredHeroCarousel(GalleryText.Get("Photo collection"), state, source,
                    width: 620, height: 160, itemSpacing: 8),
                Dux.Row(new UiFlexOptions(Spacing: 8),
                    Material.OutlinedButton(GalleryText.Get("Jump to first card"), () => state.ScrollToItem(0)),
                    Material.OutlinedButton(GalleryText.Get("Animate to last card"), () => state.AnimateScrollToItem(source.ItemCount - 1))),
                Material.Text(() => GalleryText.Format("Card {0} of {1}", state.CurrentItem + 1, state.ItemCount)));
        }) with { IsWidget = false, ApiText = "Material.HorizontalCenteredHeroCarousel · Material3CarouselItems · Material3CarouselState" },
        CustomCarouselScrollSample(),
        Demo(nameof(Material.CarouselItem), Surfaces,
            "Swipe between cards to compare curved corners, a polygon, and a square outline.", () =>
        {
            var selected = new UiState<int>(1);
            return Material.HorizontalCenteredHeroCarousel(GalleryText.Get("Photo collection"), selected.Binding,
            [
                Material.CarouselItem(Material.Card(GalleryText.Get("Lake panorama"), Material.Text(GalleryText.Get("Morning"))),
                    border: new(2), corners: new(TopStart: new(Percent: 45), BottomEnd: new(Percent: 45))),
                Material.CarouselItem(Material.ElevatedCard(GalleryText.Get("Forest"), Material.Text(GalleryText.Get("Afternoon"))),
                    border: new(2), polygon: new(sides: 6)),
                Material.CarouselItem(Material.Card(GalleryText.Get("Night sky"), Material.Text(GalleryText.Get("Night"))),
                    cornerRadius: 0, border: new(2)),
            ], width: 520, height: 164, itemSpacing: 8);
        }),
        Demo(nameof(Material.CarouselParallaxScrollEffect), Surfaces,
            "Scroll either example and watch the contents of cards at the edge move at a different speed.", () =>
        {
            UiWidget Card(string name, string caption, float width, float height) =>
                Dux.SizedBox(Material.CarouselParallaxScrollEffect(Material.ElevatedCard(name, Material.Text(caption)),
                    cornerRadius: 18, border: new(1)), width: width, height: height);

            var horizontal = Dux.ScrollView(Dux.Row(new UiFlexOptions(Spacing: 8, MainAxisSize: UiMainAxisSize.Min),
                Card(GalleryText.Get("Lake panorama"), GalleryText.Get("Morning"), 180, 108),
                Card(GalleryText.Get("Forest"), GalleryText.Get("Afternoon"), 128, 108),
                Card(GalleryText.Get("Garden path"), GalleryText.Get("Evening"), 218, 108),
                Card(GalleryText.Get("Harbor"), GalleryText.Get("Morning"), 146, 108)),
                new(UiScrollAxis.Horizontal, Width: 410, Height: 126));
            horizontal.Offset = new(55, 0);
            var vertical = Dux.ScrollView(Dux.Column(new UiFlexOptions(Spacing: 8, MainAxisSize: UiMainAxisSize.Min),
                Card(GalleryText.Get("Lake panorama"), GalleryText.Get("Morning"), 210, 108),
                Card(GalleryText.Get("Forest"), GalleryText.Get("Afternoon"), 210, 104),
                Card(GalleryText.Get("Garden path"), GalleryText.Get("Evening"), 210, 140)),
                new(Width: 232, Height: 192));
            vertical.Offset = new(0, 32);
            return Dux.Wrap(new UiWrapOptions(Spacing: 16, RunSpacing: 12),
                Dux.Column(new UiFlexOptions(Spacing: 6, MainAxisSize: UiMainAxisSize.Min),
                    Material.Text(GalleryText.Get("Horizontal")), horizontal),
                Dux.Column(new UiFlexOptions(Spacing: 6, MainAxisSize: UiMainAxisSize.Min),
                    Material.Text(GalleryText.Get("Vertical")), vertical));
        }) with { IsWidget = false },
        Demo(nameof(Material.HorizontalDivider), Surfaces, SurfaceDescription, () => Dux.SizedBox(
            Dux.Column(new UiFlexOptions(Spacing: 10, MainAxisSize: UiMainAxisSize.Min),
                Material.Text(GalleryText.Get("All files")), Material.HorizontalDivider(),
                Material.Text(GalleryText.Get("Recent activity")),
                Material.HorizontalDivider(new Material3DividerOptions(Length: 180, Thickness: 3, Color: new(101, 140, 186))),
                Material.Text(GalleryText.Get("Downloads")), Material.HorizontalDivider(new Material3DividerOptions(Thickness: 0))),
            width: 330)) with { ApiText = "Material.HorizontalDivider · Material3DividerOptions" },
        Demo(nameof(Material.VerticalDivider), Surfaces, SurfaceDescription, () => Dux.SizedBox(
            Dux.Row(new UiFlexOptions(Spacing: 14, MainAxisSize: UiMainAxisSize.Min, CrossAxisAlignment: UiCrossAxisAlignment.Center),
                Material.Text(GalleryText.Get("All files")), Material.VerticalDivider(),
                Material.Text(GalleryText.Get("Recent activity")),
                Material.VerticalDivider(new Material3DividerOptions(Length: 40, Thickness: 3, Color: new(101, 140, 186))),
                Material.Text(GalleryText.Get("Downloads")), Material.VerticalDivider(new Material3DividerOptions(Thickness: 0))),
            height: 72)) with { ApiText = "Material.VerticalDivider · Material3DividerOptions" },
        Demo(nameof(Material.Badge), Surfaces, SurfaceDescription, () =>
            Dux.Row(new UiFlexOptions(Spacing: 12, CrossAxisAlignment: UiCrossAxisAlignment.Center),
                Material.Badge(), Material.Badge("3"), Material.Badge("99+"),
                Material.Badge(GalleryText.Get("Unread")),
                Material.Badge(Material.Icon(Material3Symbol.Check, 12),
                    new Material3BadgeOptions(ContainerColor: new(52, 102, 86), ContentColor: new(255, 255, 255)))))
            with { ApiText = "Material.Badge · Material3BadgeOptions" },
        Demo(nameof(Material.BadgedBox), Surfaces, SurfaceDescription, () =>
        {
            var showCount = new UiState<bool>(true);
            var example = Material.BadgedBox(Material.OutlinedIconButton(GalleryText.Get("Notifications"),
                Material3Symbol.Menu, () => showCount.Value = !showCount.Value),
                Material.Badge(() => showCount.Value ? "99+" : ""));
            var provider = new UiThemeProvider(Dux.Padding(example, new UiEdgeInsets(18)), paintBackground: false)
            { Direction = UiFlowDirection.LeftToRight };
            return Dux.Column(new UiFlexOptions(Spacing: 8),
                Material.OutlinedButton(GalleryText.Get("Change layout direction"),
                    () => provider.Direction = provider.Direction == UiFlowDirection.LeftToRight
                        ? UiFlowDirection.RightToLeft : UiFlowDirection.LeftToRight), provider,
                Dux.SizedBox(Material.BadgedBox(
                    Material.Icon(Material3Symbol.Check, new Material3IconOptions(ContentDescription: GalleryText.Get("Done")), size: 12),
                    Material.Badge()), width: 32, height: 18),
                Dux.Row(new UiFlexOptions(Spacing: 24, CrossAxisAlignment: UiCrossAxisAlignment.LastBaseline),
                    Material.BadgedBox(Material.Text(GalleryText.Get("Notifications") + "\n" + GalleryText.Get("Recent activity")),
                        Material.Badge("99+")),
                    Material.Text(GalleryText.Get("Settings"), Material3TextStyle.TitleLarge)));
        }) with { ApiText = "Material.BadgedBox · Material.Badge · UiThemeProvider.Direction" },
        Demo(nameof(Material.Icon), Styles, "Compare icons that follow the theme, use a custom tint, or keep the source colors.", () =>
        {
            var green = new UiColor(38, 155, 122);
            var orange = new UiColor(230, 112, 49);
            var changed = new UiState<bool>(false);
            var bitmap = new UiImageSource(new(2, 1, [38, 155, 122, 255, 230, 112, 49, 255]));
            var store = new SvgStore();
            try
            {
                var artwork = store.Load(Path.Combine(AppContext.BaseDirectory, "Assets", "Svg", "markdown-image.svg"));
                return new IconArtworkPreview(store, Dux.Column(new UiFlexOptions(Spacing: 12),
                    Dux.Wrap(new(Spacing: 16, RunSpacing: 8),
                        Material.Icon(Material3Symbol.Add),
                        Material.Icon(Material3Symbol.Check, new Material3IconOptions(GalleryText.Get("Done"), Tint: green), size: 32),
                        Material.Icon(bitmap, new Material3IconOptions(GalleryText.Get("Source colors"), PreserveSourceColors: true), size: 48),
                        Material.Icon(bitmap, new Material3IconOptions(GalleryText.Get("Tinted image"))
                        { TintProvider = () => changed.Value ? green : orange }, size: 48)),
                    Dux.Row(new(Spacing: 16),
                        Material.Icon(artwork, new Material3IconOptions(GalleryText.Get("SVG source colors"), PreserveSourceColors: true), size: 80),
                        Material.Icon(artwork, new Material3IconOptions(GalleryText.Get("Tinted SVG"))
                        { TintProvider = () => changed.Value ? green : orange }, size: 80)),
                    Material.OutlinedButton(GalleryText.Get("Change icon color"), () => changed.Value = !changed.Value)));
            }
            catch
            {
                store.Dispose();
                throw;
            }
        }) with { ApiText = "Material.Icon · Material3IconOptions · UiImageSource · IUiGpuSvgDocument" },
        Demo(nameof(Material.ProvideTextStyle), Styles, "Compare inherited text with an explicitly chosen style.", () =>
            Material.ProvideTextStyle(Dux.Column(new UiFlexOptions(Spacing: 6),
                Material.ProvideTextStyle(Material.Text(GalleryText.Get("Inherited title")),
                    new UiTextDefaults { Decoration = UiTextDecoration.Underline }),
                Material.Text(GalleryText.Get("Nested body text"),
                    new UiTextDefaults(FontSize: 16, LineHeight: 24) { Decoration = UiTextDecoration.LineThrough, BaselineShift = .2f }),
                Material.Text(GalleryText.Get("Explicit caption"), Material3TextStyle.LabelSmall),
                Material.Text([new(GalleryText.Get("Inherited title") + "  "),
                    new(GalleryText.Get("Explicit caption"), new(FontSize: 12) { BaselineShift = .35f })]),
                Dux.SizedBox(Material.ProvideTextStyle(Material.Text("שלום 12!\nHelp (34)"), new UiTextDefaults(16, 24)
                {
                    TextAlign = UiParagraphAlignment.Start,
                    TextDirection = UiTextParagraphDirection.ContentOrLtr
                }), width: 260),
                Dux.SizedBox(Material.ProvideTextStyle(Material.TextWithLayout("International communication", new()),
                    new Material3TextParagraphStyle
                    {
                        LineBreak = new(Material3LineBreakPreset.Paragraph, Locale: "en-GB"),
                        Hyphens = Material3Hyphens.Auto
                    }, new UiTextDefaults(16, 24)), width: 134)), Material3TextStyle.HeadlineMedium))
            with { IsWidget = false, ApiText = "Material.ProvideTextStyle · UiTextDefaults · Material3TextParagraphStyle · Material3TextSpan" },
        Demo(nameof(Material.MaterialTheme), Styles,
            "Compare inherited typography, card corners, and button sizing for touch and precise pointers.", () =>
        {
            var selected = new UiState<string>("name");
            var showHidden = new UiState<bool>(false);
            var dateDialogOpen = new UiState<bool>(false);
            UiWidget Tile(string label) => Material.Card(Dux.Column(new UiFlexOptions(Spacing: 8),
                Material.Text(label), Material.Button(GalleryText.Get("Apply"), () => { })),
                new Material3CardOptions { Padding = new(20) });
            UiWidget PointerButton(string caption) => Dux.Column(new UiFlexOptions(Spacing: 4),
                Material.Text(caption, Material3TextStyle.LabelLarge),
                Material.FilledTonalButton(GalleryText.Get("Sort order"), () => { },
                    new Material3ButtonOptions(LeadingIcon: Material3Symbol.Check)));
            return Material.MaterialTheme(Dux.Column(new UiFlexOptions(Spacing: 12),
                Dux.Wrap(new UiWrapOptions(Spacing: 12, RunSpacing: 12),
                    Tile(GalleryText.Get("Standard theme")),
                    Material.MaterialTheme(Tile(GalleryText.Get("Inherited title"))),
                    Material.MaterialExpressiveTheme(Tile(GalleryText.Get("Expressive theme")))),
                Dux.Wrap(new UiWrapOptions(Spacing: 16, RunSpacing: 8),
                    PointerButton(GalleryText.Get("Standard sizing")),
                    Material.MaterialTheme(PointerButton(GalleryText.Get("Precision pointer sizing")),
                        new Material3ThemeOptions { PrecisionPointerSizing = true }),
                    Material.MaterialTheme(PointerButton(GalleryText.Get("Automatic pointer sizing")),
                        new Material3ThemeOptions { PointerSizing = Material3PointerSizing.Automatic })),
                Dux.Row(new UiFlexOptions(Spacing: 8),
                    Material.FilledIconButton(GalleryText.Get("More options"), Material3Symbol.More, () => { },
                        new Material3IconButtonOptions { Shapes = new(Material3ButtonShapePreset.Square) }),
                    Material.FilledIconToggleButton(GalleryText.Get("Show hidden files"), Material3Symbol.Check, showHidden.Binding,
                        new Material3IconButtonOptions(Material3ButtonSize.Medium))),
                Dux.Column(new UiFlexOptions(Spacing: 2),
                    Material.SegmentedListItem(new Material3ListItemOptions(Position: Material3ListItemPosition.First),
                        GalleryText.Get("All files")),
                    Material.SegmentedListItem(showHidden.Binding, GalleryText.Get("Show hidden files"),
                        options: new(Position: Material3ListItemPosition.Last))),
                Material.DropdownMenu(GalleryText.Get("Sort order"), selected.Binding,
                    [new(GalleryText.Get("Sort order"),
                        [new("name", GalleryText.Get("Sort by name")), new("date", GalleryText.Get("Sort by date"))])]),
                Dux.SizedBox(Material.Snackbar(GalleryText.Get("Recent activity")), width: 280),
                Material.Button(GalleryText.Get("Select date"), () => dateDialogOpen.Value = true),
                Material.DatePickerDialog(GalleryText.Get("Select date"), dateDialogOpen.Binding,
                    Material.DatePicker(GalleryText.Get("Select date"), new Material3DatePickerState()),
                    Material.TextButton(GalleryText.Get("Close"), () => dateDialogOpen.Value = false))),
                new Material3ThemeOptions(
                    Shapes: new(ExtraSmall: new(14, CutCorners: true), Small: new(13, CutCorners: true),
                        Medium: new(24), Large: new(28), ExtraLarge: new(30, CutCorners: true)),
                    Typography: [
                        new(Material3TextStyle.BodyLarge, new(FontSize: 24, LineHeight: 32)),
                        new(Material3TextStyle.LabelLarge, new(FontSize: 18, LineHeight: 26))]));
        }) with { IsWidget = false, AllowsThemeComparison = true },
        Demo(nameof(Material.MaterialExpressiveTheme), Styles,
            "Compare materials and switch motion in the same color mode.", () =>
        {
            var enabled = new UiState<bool>(false);
            UiWidget Tile(string title) => Material.Surface(Dux.Column(new UiFlexOptions(Spacing: 8),
                Material.Text(title), Material.FilledTonalButton(GalleryText.Get("Apply"), () => { })), padding: 12);
            UiWidget MotionControls(string title) => Dux.Column(new UiFlexOptions(Spacing: 8),
                Material.Switch(title, enabled.Binding),
                Dux.Row(new UiFlexOptions(Spacing: 8),
                    Material.FilledIconToggleButton(GalleryText.Get("More options"), Material3Symbol.More, enabled.Binding,
                        new Material3IconButtonOptions()),
                    Material.SplitButtonLayout(GalleryText.Get("Apply"), () => { }, GalleryText.Get("More options"), () => { })));
            return Dux.Column(new UiFlexOptions(Spacing: 16),
                Dux.Wrap(new UiWrapOptions(Spacing: 12, RunSpacing: 12),
                    Tile(GalleryText.Get("Standard theme")),
                    Material.MaterialExpressiveTheme(Tile(GalleryText.Get("Expressive theme")))),
                Dux.Wrap(new UiWrapOptions(Spacing: 16, RunSpacing: 12),
                    MotionControls(GalleryText.Get("Standard spring")),
                    Material.MaterialExpressiveTheme(MotionControls(GalleryText.Get("Custom spring")),
                        new Material3ExpressiveOptions { SpringScheme = new(FastSpatial: new(.7, 38), DefaultEffects: new(1, 40)) })));
        }) with { IsWidget = false, AllowsThemeComparison = true },
        Demo(nameof(Material.RippleTheme), Styles, "Press the controls or move between them with Tab to compare their feedback.", () =>
        {
            var status = new UiState<string>("");
            var apply = GalleryText.Get("Apply");
            var more = GalleryText.Get("More options");
            var quiet = GalleryText.Get("Action without ripple");
            return Dux.Column(new UiFlexOptions(Spacing: 12),
                Material.RippleTheme(Dux.Row(new UiFlexOptions(Spacing: 8),
                    Material.Button(apply, () => status.Value = apply),
                    Material.FilledIconButton(more, Material3Symbol.More, () => status.Value = more)),
                    new(Focus: Material3RippleFocus.InsetRing, PressOpacity: .18f)
                    {
                        OuterStrokeInset = 1, OuterStrokeWidth = 2,
                        InnerStrokeInset = 5, InnerStrokeWidth = 2
                    }),
                Material.RippleTheme(Material.OutlinedButton(quiet, () => status.Value = quiet), new(Enabled: false)),
                Material.Text(() => status.Value));
        }) with { IsWidget = false, ApiText = "Material.RippleTheme · Material3RippleOptions · Material3RippleFocus" },
        Demo(nameof(Material.Text), Styles, "Compare the same text at the same width with and without Material letter spacing.", () =>
        {
            var sample = GalleryText.Get("Recent downloads include reports, images, and notes from this week.");
            var alternateInk = new UiState<bool>(false);
            UiWidget Preview(string heading, UiWidget text) => Dux.SizedBox(Material.Surface(
                Dux.Column(new UiFlexOptions(Spacing: 8), Material.Text(heading, Material3TextStyle.TitleSmall), text), padding: 12),
                width: 278);
            return Dux.Wrap(new UiWrapOptions(Spacing: 12, RunSpacing: 12),
                Preview(GalleryText.Get("Body large · Material tracking"), Material.Text(sample, Material3TextStyle.BodyLarge)),
                Preview(GalleryText.Get("Body large · Zero tracking"), Material.ProvideTextStyle(Material.Text(sample),
                    new UiTextDefaults(FontSize: 16, LineHeight: 24) { LetterSpacing = 0 })),
                Preview(GalleryText.Get("Text"), RangeExample()),
                Preview(GalleryText.Get("Text shadow"), Material.TextWithLayout(sample, new(),
                    new UiTextDefaults(FontSize: 20) { Shadow = new UiTextShadow(new(133, 87, 193, 210), new(3, 3), 4) })),
                Preview(GalleryText.Get("Text outline"), Dux.Column(new UiFlexOptions(Spacing: 4),
                    Material.Text("Compose", new UiTextDefaults(FontSize: 29, Weight: UiTextWeight.Bold)),
                    Material.Text("Compose", new UiTextDefaults(FontSize: 29, Weight: UiTextWeight.Bold)
                    {
                        DrawStyle = UiTextDrawStyle.Stroke(1.5f, UiTextStrokeJoin.Round)
                    }))),
                Preview(GalleryText.Get("Text gradient"), Material.ProvideTextStyle(Material.Text("Compose"),
                    new UiTextDefaults(29, Weight: UiTextWeight.Bold)
                    {
                        Brush = new(stops: [new(new(220, 75, 151)), new(new(112, 111, 227)), new(new(46, 176, 204))])
                    })),
                Preview(GalleryText.Get("Text shader"), new GalleryTextShaderPreview()),
                Preview(GalleryText.Get("Dashed text outline"), Material.TextWithLayout("Compose", new(Overflow: Material3TextOverflow.Visible),
                    new UiTextDefaults(36, Weight: UiTextWeight.Bold)
                    {
                        DrawStyle = UiTextDrawStyle.Stroke(1.8f, UiTextStrokeJoin.Round) with
                        {
                            Cap = UiTextStrokeCap.Round,
                            PathEffect = new(dashes: [3, 2.5f])
                        },
                        Shadow = new(new(70, 57, 130, 155), new(4, 4), 3),
                        Brush = new(stops: [new(new(220, 75, 151)), new(new(46, 176, 204))])
                    })),
                Preview(GalleryText.Get("Text color"), Dux.Column(new UiFlexOptions(Spacing: 8),
                    Material.TextWithLayout(sample, new()
                    {
                        ForegroundProvider = () => alternateInk.Value ? new(186, 83, 100) : new(47, 120, 208),
                    }),
                    Material.TextButton(GalleryText.Get("Change text color"), () => alternateInk.Value = !alternateInk.Value))),
                Preview(GalleryText.Get("Font family"), FontFamilyExample()),
                Preview(GalleryText.Get("OpenType ligatures"), Dux.Column(new UiFlexOptions(Spacing: 4),
                    Material.Text("office efficient", new UiTextDefaults(FontSize: 24) { FontFeatureSettings = "'liga' on" }),
                    Material.Text("office efficient", new UiTextDefaults(FontSize: 24) { FontFeatureSettings = "'liga' off" }))),
                Preview(GalleryText.Get("Italic text"), Dux.Column(new UiFlexOptions(Spacing: 4),
                    Material.Text(sample, new UiTextDefaults(FontSize: 18, Weight: UiTextWeight.Bold)
                    {
                        FontStyle = UiTextFontStyle.Italic, FontSynthesis = UiTextFontSynthesis.All,
                    }),
                    Material.Text(sample, new UiTextDefaults(FontSize: 18, Weight: UiTextWeight.Bold)
                    {
                        FontStyle = UiTextFontStyle.Italic, FontSynthesis = UiTextFontSynthesis.None,
                    }))),
                Preview(GalleryText.Get("Localized glyphs"), Dux.Column(new UiFlexOptions(Spacing: 4),
                    Material.TextWithLayout("骨直令葛", new(), new UiTextDefaults(FontSize: 24) { LocaleList = "en-US,ja-JP" }),
                    Material.TextWithLayout("骨直令葛", new(), new UiTextDefaults(FontSize: 24) { LocaleList = "en-US,zh-CN" }))),
                Preview(GalleryText.Get("Text files"), Dux.Column(new UiFlexOptions(Spacing: 4),
                    Material.TextWithLayout(sample + " " + sample,
                        new(MaxLines: 2, Overflow: Material3TextOverflow.Ellipsis, Alignment: UiParagraphAlignment.Center)),
                    Material.TextWithLayout(sample, new(MaxLines: 1, Overflow: Material3TextOverflow.StartEllipsis)),
                    Material.TextWithLayout(sample, new(MaxLines: 1, Overflow: Material3TextOverflow.MiddleEllipsis)))),
                Preview(GalleryText.Get("Justify"), Material.TextWithLayout(sample + " " + sample,
                    new(Alignment: UiParagraphAlignment.Justify))),
                Preview(GalleryText.Get("Visible overflow"), Dux.Column(new UiFlexOptions(Spacing: 4),
                    Dux.SizedBox(Material.TextWithLayout(GalleryText.Get("Images and text"),
                        new(SoftWrap: false)), width: 48),
                    Dux.SizedBox(Material.TextWithLayout(GalleryText.Get("Images and text"),
                        new(SoftWrap: false, Overflow: Material3TextOverflow.Visible)), width: 48))),
                Preview(GalleryText.Get("Auto-size text"), AutoSizeExample()),
                Preview(GalleryText.Get("Font size candidates"), Dux.SizedBox(Material.TextWithLayout(GalleryText.Get("Images and text"),
                    new(SoftWrap: false, Overflow: Material3TextOverflow.Ellipsis) { FontSizeCandidates = [12, 17, 28] }),
                    width: 130, height: 36)),
                Preview(GalleryText.Get("Line height"), LineHeightExample()),
                Preview(GalleryText.Get("Horizontal scale and shear"), Dux.Column(new UiFlexOptions(Spacing: 4),
                    Dux.SizedBox(Material.TextWithLayout("Office Tale · Office Tale", new(),
                        new UiTextDefaults { TextGeometricTransform = new(1.35f, -.25f) }), width: 180),
                    Material.TextWithLayout("\u2003\u2003\u2003Tale   |Tale|",
                        [new(3, 7, new() { TextGeometricTransform = new(-1) }),
                            new(11, 15, new() { TextGeometricTransform = new(0) })], new()))),
                Preview(GalleryText.Get("Text motion"), Dux.Wrap(new UiWrapOptions(Spacing: 16, RunSpacing: 8),
                    Material.Text("Static · Office Tale", new UiTextDefaults(FontSize: 12.75f) { TextMotion = UiTextMotion.Static }),
                    Material.Text("Animated · Office Tale", new UiTextDefaults(FontSize: 12.75f) { TextMotion = UiTextMotion.Animated }))),
                Preview(GalleryText.Get("Paragraph indentation"), IndentExample(sample)),
                Preview(GalleryText.Get("Simple line breaks"), Material.TextWithLayout(sample, new())),
                Preview(GalleryText.Get("Balanced line breaks"), Material.TextWithLayout(sample,
                    new Material3TextLayoutOptions { BreakStrategy = UiParagraphBreakStrategy.Balanced })),
                Preview(GalleryText.Get("Japanese line break strictness"), JapaneseLineBreakExample()),
                Preview(GalleryText.Get("Korean phrase wrapping"), KoreanLineBreakExample()),
                Preview(GalleryText.Get("Automatic hyphens"), HyphenationExample()),
                Preview(GalleryText.Get("Authored soft hyphen"), Dux.Wrap(new UiWrapOptions(Spacing: 24, RunSpacing: 8),
                    Dux.SizedBox(Material.TextWithLayout("東京都々へぁ進む inter\u00adnational", new()
                        {
                            LineBreak = new(Strictness: Material3LineBreakStrictness.Strict, Locale: "ja")
                        }, new UiTextDefaults(FontSize: 16, LineHeight: 24) { LetterSpacing = 0 }), width: 86),
                    Dux.SizedBox(Material.TextWithLayout("سس\u00adسس", new(RightToLeft: true),
                        new UiTextDefaults(FontSize: 20, LineHeight: 28) { LetterSpacing = 0 }), width: 50))),
                Preview(GalleryText.Get("Bidirectional text"), Dux.Wrap(new UiWrapOptions(Spacing: 24, RunSpacing: 12),
                    Material.TextWithLayout("1 - \u2067שלום (123 + DEF) : 2", new(RightToLeft: false)),
                    Dux.SizedBox(Material.TextWithLayout("\u202eABC DEF\u202c xyz",
                        new() { BreakStrategy = UiParagraphBreakStrategy.HighQuality },
                        new UiTextDefaults(FontSize: 16, LineHeight: 24) { LetterSpacing = 0 }), width: 44),
                    Dux.SizedBox(Material.TextWithLayout("English 123\nمرحبا 123", new()
                        { TextDirection = Material3TextDirection.Content },
                        new UiTextDefaults(FontSize: 16, LineHeight: 24)), width: 150),
                    Dux.SizedBox(Material.TextWithLayout("Latin مرحبا + 123 : مرحبا END", new()
                        { BreakStrategy = UiParagraphBreakStrategy.HighQuality },
                        new UiTextDefaults(FontSize: 20, LineHeight: 28)), width: 100),
                    Dux.SizedBox(Material.TextWithLayout("Latin مرحبا + \u2028123 : مرحبا END", new()
                        { TextDirection = Material3TextDirection.Content, BreakStrategy = UiParagraphBreakStrategy.HighQuality },
                        new UiTextDefaults(FontSize: 20, LineHeight: 28)), width: 160),
                    Dux.SizedBox(Material.TextWithLayout("Latin مرحبا + 123 : inter\u00adnational مرحبا END",
                        new(Alignment: UiParagraphAlignment.Justify) { BreakStrategy = UiParagraphBreakStrategy.HighQuality },
                        new UiTextDefaults(FontSize: 20, LineHeight: 28)), width: 120))),
                Preview(GalleryText.Get("Text background"), Material.TextWithLayout("Latin مرحبا 123",
                    [new Material3TextStyleRange(0, 9, new() { Background = new(206, 138, 18, 96) })], new())),
                Preview(GalleryText.Get("Help"), LinkExample()));

            static UiWidget AutoSizeExample()
            {
                var text = GalleryText.Get("Images and text");
                var layout = new Material3TextLayoutOptions(SoftWrap: false, Overflow: Material3TextOverflow.Ellipsis)
                {
                    AutoSize = new(12, 30, 2)
                };
                return Dux.Column(new UiFlexOptions(Spacing: 6),
                    Dux.SizedBox(Material.TextWithLayout(text, layout), width: 225, height: 44),
                    Dux.SizedBox(Material.TextWithLayout(text, layout), width: 130, height: 32));
            }

            static UiWidget LineHeightExample()
            {
                var text = GalleryText.Get("Downloads") + "\n" + GalleryText.Get("Images and text");
                var style = new UiTextDefaults(FontSize: 16, LineHeight: 32);
                return Dux.Wrap(new UiWrapOptions(Spacing: 12, RunSpacing: 8),
                    Material.TextWithLayout(text, new()
                    {
                        LineHeightStyle = new(UiLineHeightAlignment.Top, UiLineHeightTrim.None)
                    }, style),
                    Material.TextWithLayout(text, new()
                    {
                        LineHeightStyle = new(UiLineHeightAlignment.Center, UiLineHeightTrim.Both)
                    }, style),
                    Dux.Column(new UiFlexOptions(Spacing: 4),
                        Material.Text(GalleryText.Get("Font edge padding")),
                        Material.TextWithLayout(text, new()
                        {
                            IncludeFontPadding = true,
                            LineHeightStyle = new(UiLineHeightAlignment.Center, UiLineHeightTrim.Both)
                        }, style)));
            }

            static UiWidget IndentExample(string text)
                => Dux.Column(new UiFlexOptions(Spacing: 12),
                    Material.TextWithLayout(text, new() { Indent = new(24) }),
                    Material.TextWithLayout(text, new() { Indent = new(RestLine: 24) }));

            static UiWidget JapaneseLineBreakExample()
                => Dux.Wrap(new UiWrapOptions(Spacing: 24, RunSpacing: 8),
                    CjkLineBreakColumn(GalleryText.Get("Normal wrapping"), "東京都々へぁ進む", 86,
                        new(Strictness: Material3LineBreakStrictness.Normal, Locale: "ja")),
                    CjkLineBreakColumn(GalleryText.Get("Strict wrapping"), "東京都々へぁ進む", 86,
                        new(Strictness: Material3LineBreakStrictness.Strict, Locale: "ja")));

            static UiWidget KoreanLineBreakExample()
                => Dux.Wrap(new UiWrapOptions(Spacing: 24, RunSpacing: 8),
                    CjkLineBreakColumn(GalleryText.Get("Normal wrapping"), "대한민국의 역사와 문화", 109,
                        new(Preset: Material3LineBreakPreset.Simple, Locale: "ko")),
                    CjkLineBreakColumn(GalleryText.Get("Wrap by phrase"), "대한민국의 역사와 문화", 109,
                        new(Preset: Material3LineBreakPreset.Simple, WordBreak: Material3LineBreakWordStyle.Phrase, Locale: "ko")));

            static UiWidget CjkLineBreakColumn(string label, string text, float width, Material3LineBreakOptions lineBreak)
                => Dux.Column(new UiFlexOptions(Spacing: 4),
                    Material.Text(label, Material3TextStyle.LabelSmall),
                    Dux.SizedBox(Material.TextWithLayout(text, new() { LineBreak = lineBreak },
                        new UiTextDefaults(FontSize: 16, LineHeight: 24) { LetterSpacing = 0 }), width: width));

            static UiWidget HyphenationExample()
            {
                return Dux.Column(new UiFlexOptions(Spacing: 10),
                    Word("university", "en-GB", 60),
                    Word("Donaudampfschifffahrt", "de-DE", 96),
                    Word("extraordinario", "es-ES", 86),
                    Word("col·laboració", "ca-ES", 46),
                    Word("guarda-chuva", "pt-BR", 72));

                static UiWidget Word(string text, string locale, float width)
                {
                    var typography = new UiTextDefaults(FontSize: 20, LineHeight: 28);
                    return Dux.Wrap(new UiWrapOptions(Spacing: 18, RunSpacing: 8),
                        Dux.SizedBox(Material.TextWithLayout(text, new(), typography), width: width),
                        Dux.SizedBox(Material.TextWithLayout(text, new()
                        {
                            Hyphens = Material3Hyphens.Auto,
                            HyphenationLocale = locale
                        }, typography), width: width));
                }
            }

            static UiWidget FontFamilyExample()
            {
                var asset = Path.Combine(AppContext.BaseDirectory, "Assets", "Fonts", "NotoSansThai", "NotoSansThai.ttf");
                var family = new UiTypographyFonts(asset, asset, asset);
                return Material.TextWithLayout("\u0E20\u0E32\u0E29\u0E32\u0E44\u0E17\u0E22 · Noto Sans Thai", new(),
                    new UiTextDefaults(FontSize: 20) { FontFamily = family });
            }

            static UiWidget RangeExample()
            {
                var prefix = GalleryText.Get("Downloads") + " · ";
                var label = GalleryText.Get("Text files");
                var labelEnd = prefix.Length + label.Length;
                return Material.Text(prefix + label + " ² · " + GalleryText.Get("Images and text"), ranges:
                [
                    new(prefix.Length, labelEnd + 2, new(Weight: UiTextWeight.Bold) { Decoration = UiTextDecoration.Underline }),
                    new(labelEnd + 1, labelEnd + 2, new(FontSize: 11) { BaselineShift = .4f, Decoration = UiTextDecoration.None })
                ]);
            }

            static UiWidget LinkExample()
            {
                var label = GalleryText.Get("More options");
                var status = new UiState<string>(string.Empty);
                return Dux.Column(new UiFlexOptions(Spacing: 4),
                    Material.TextWithLinks(label, [new(0, label.Length, "options", () => status.Value = label)
                    {
                        FocusedStyle = new(Weight: UiTextWeight.Bold),
                        HoveredStyle = new() { Decoration = UiTextDecoration.None },
                        PressedStyle = new() { BaselineShift = -.12f }
                    }]),
                    Material.Text(() => status.Value));
            }
        }) with { ApiText = "Material.Text · Material.TextWithLayout · Material.TextWithLinks · Material3TextLayoutOptions" },
        Demo(nameof(Material.TextWithLayout), Styles, "Compare automatic font sizing at two available widths.", () =>
        {
            var text = GalleryText.Get("Recent downloads include reports, images, and notes from this week.");
            var narrowLayout = new UiParagraphLayoutState();
            var narrowLines = new UiState<int>(0);
            var layout = new Material3TextLayoutOptions(MaxLines: 2, Overflow: Material3TextOverflow.Ellipsis)
            {
                FontSizeCandidates = [12, 16, 24],
                Indent = new(FirstLine: 8)
            };
            return Dux.Column(new UiFlexOptions(Spacing: 8),
                Dux.SizedBox(Material.TextWithLayout(text, layout), width: 260, height: 64),
                Dux.SizedBox(Material.TextWithLayout(text, layout with
                {
                    LayoutState = narrowLayout,
                    OnTextLayout = () => narrowLines.Value = narrowLayout.Result?.Lines.Count ?? 0,
                }), width: 160, height: 64),
                Material.Text(() => $"{GalleryText.Get("Visual lines")}: {narrowLines.Value}"),
                Dux.SizedBox(Material.TextWithLayout("Office TaleOffice Tale",
                    new Material3TextLayoutOptions(MaxLines: 1, Overflow: Material3TextOverflow.Ellipsis),
                    new UiTextDefaults(13.25f, 24) { TextMotion = UiTextMotion.Animated }), width: 70),
                Dux.SizedBox(Material.TextWithLayout("universityuniversity", new Material3TextLayoutOptions
                {
                    ParagraphRanges = [new(0, 10, new() { Hyphens = Material3Hyphens.Auto, HyphenationLocale = "en-GB" })]
                }, new(20, 28)), width: 60),
                Dux.SizedBox(Material.TextWithLayout("Static Office TaleAnimated Office Tale", new Material3TextLayoutOptions
                {
                    ParagraphRanges = [new(18, 38, new() { TextMotion = UiTextMotion.Animated })]
                }, new(13.25f, 23)), width: 260),
                Dux.SizedBox(Material.TextWithLayout("Englishשלום日本語", new Material3TextLayoutOptions
                {
                    TextDirection = Material3TextDirection.Ltr,
                    ParagraphRanges =
                    [
                        new(0, 11, new(UiParagraphAlignment.End, Material3TextDirection.Rtl, 32)),
                        new(7, 11, new(UiParagraphAlignment.Center)),
                        new(11, 14, new(UiParagraphAlignment.Center))
                    ]
                }, new(16, 24)), width: 260));
        }) with { IsWidget = false },
        Demo(nameof(Material.TextWithLinks), Styles, "Use the pointer or Tab to activate either link in the text.", () =>
        {
            var first = GalleryText.Get("Downloads");
            var second = GalleryText.Get("Images and text");
            var prefix = first + " · ";
            var status = new UiState<string>(string.Empty);
            return Dux.Column(new UiFlexOptions(Spacing: 6),
                Material.TextWithLinks(prefix + second,
                [
                    new(0, first.Length, "downloads", () => status.Value = first),
                    new(prefix.Length, prefix.Length + second.Length, "images", () => status.Value = second)
                ]),
                Material.Text(() => status.Value));
        }) with { IsWidget = false },
        Demo(nameof(Material3Theme), Styles, SurfaceDescription, () =>
        {
            var panel = Material3Theme.Scope(
                Material.Card(GalleryText.Get("Standard theme"), Material.Text(GalleryText.Get("Material button styles"))),
                Material3Theme.Dark);
            var dark = panel.Theme;
            panel.Theme = null;
            return Dux.Column(new UiFlexOptions(Spacing: 8),
                Material.Switch(GalleryText.Get("Use dark theme in this panel"),
                    new UiBinding<bool>(() => panel.Theme == dark, enabled => panel.Theme = enabled ? dark : null)),
                panel);
        }) with { IsWidget = false, AllowsThemeComparison = true },
        Demo(nameof(Material.ListItem), Surfaces, "Tap or hold the row. Its trailing button runs a separate action.", () =>
        {
            var status = new UiState<string>("");
            UiWidget Preview(string caption, float width) => Dux.SizedBox(
                Dux.Column(new UiFlexOptions(Spacing: 4),
                    Material.Text(GalleryText.Get(caption), Material3TextStyle.LabelMedium),
                    Material.ListItem(new Material3ListItemOptions(), GalleryText.Get("Downloads"),
                        GalleryText.Get("Files recently downloaded to this folder also appear in search."),
                        leading: Material.Icon(Material3Symbol.Menu, 28),
                        trailing: Material.IconButton(GalleryText.Get("More options"), Material3Symbol.More,
                            () => status.Value = GalleryText.Get("More options")))), width: width);
            return Dux.Column(new UiFlexOptions(Spacing: 8),
                Material.ListItem(new Material3ListItemOptions { TonalElevation = 3, ShadowElevation = 2 },
                    GalleryText.Get("All files"), GalleryText.Get("Recent activity"), Material.Icon(Material3Symbol.Menu)),
                Material.ListItem(() => status.Value = GalleryText.Get("Folder summary opened"), GalleryText.Get("Open folder summary"),
                    supportingText: GalleryText.Get("Recent activity"), leading: Material.Icon(Material3Symbol.Menu),
                    trailing: Material.IconButton(GalleryText.Get("More options"), Material3Symbol.More,
                        () => status.Value = GalleryText.Get("More options")),
                    options: new() { LongClickLabel = GalleryText.Get("Show folder actions") },
                    onLongClick: () => status.Value = GalleryText.Get("Row held")),
                Material.ListItem(() => status.Value = GalleryText.Get("Folder summary opened"),
                    Dux.Row(new UiFlexOptions(Spacing: 8), Material.Text(GalleryText.Get("Downloads")), Material.Badge("3")),
                    accessibleName: GalleryText.Get("Downloads"),
                    overlineContent: Material.Text(GalleryText.Get("Recent activity")),
                    supportingContent: Material.TextButton(GalleryText.Get("Show folder actions"),
                        () => status.Value = GalleryText.Get("Show folder actions"))),
                Material.ListItem(() => { }, GalleryText.Get("Archived files"), enabled: false),
                Material.Text(() => status.Value),
                Dux.Wrap(new UiWrapOptions(Spacing: 16, RunSpacing: 8),
                    Preview("Narrow list row", 220), Preview("Wide list row", 560)));
        }) with { ApiText = "Material.ListItem · headlineContent · supportingContent · overlineContent · accessibleName · onLongClick · LongClickLabel · VerticalAlignment · PrecisionPointerSizing · TonalElevation · ShadowElevation" },
        Demo(nameof(Material.SegmentedListItem), Surfaces, "Select a row or toggle hidden files. Compare the corners within the group.", () =>
        {
            var selected = new UiState<bool>(false);
            var hidden = new UiState<bool>(false);
            var source = new UiInteractionSource();
            IDisposable? drag = null;
            var preview = new UiBinding<bool>(() => drag is not null, value =>
            {
                drag?.Dispose();
                drag = value ? source.Begin(UiInteraction.Drag) : null;
            });
            var rowStyle = new Material3ListItemOptions(Position: Material3ListItemPosition.Middle)
            {
                Shapes = new(Resting: new(4), Selected: new(Corners: new(new(25), new(10), new(25), new(10))),
                    Pressed: new(20, CutCorners: true), Focused: new(18), Hovered: new(12), Dragged: new(26)),
                Colors = new(Selected: new(Container: new UiColor(226, 222, 253), Headline: new UiColor(44, 32, 81),
                    Leading: new UiColor(74, 48, 136)), Dragged: new(Container: new UiColor(255, 218, 185),
                    Headline: new UiColor(63, 36, 21), Leading: new UiColor(112, 48, 26))),
                Elevation = new(Dragged: 8),
            };
            return Dux.Column(new UiFlexOptions(Spacing: 8),
                Material.Switch(GalleryText.Get("Preview dragged row"), preview),
                Dux.Column(new UiFlexOptions(Spacing: 2),
                    Material.SegmentedListItem(new Material3ListItemOptions(Position: Material3ListItemPosition.First),
                        GalleryText.Get("All files"), GalleryText.Get("Recent activity")),
                    Material.SegmentedListItem(selected.Binding, () => selected.Value = true,
                        Dux.Row(new UiFlexOptions(Spacing: 8), Material.Text(GalleryText.Get("Select downloads folder")), Material.Badge("3")),
                        accessibleName: GalleryText.Get("Select downloads folder"), leading: Material.Icon(Material3Symbol.Check),
                        options: rowStyle, interactionSource: source),
                    Material.SegmentedListItem(hidden.Binding, GalleryText.Get("Show hidden files"),
                        options: new(Position: Material3ListItemPosition.Last))));
        }) with { ApiText = "Material.SegmentedListItem · headlineContent · accessibleName · Material3ListItemOptions.Shapes · Colors · Elevation · UiInteractionSource" },

        StandardProgressSample(nameof(Material.LinearProgressIndicator), Material.LinearProgressIndicator, Material.LinearProgressIndicator),
        StandardProgressSample(nameof(Material.CircularProgressIndicator), Material.CircularProgressIndicator, Material.CircularProgressIndicator),
        WavyProgressSample(nameof(Material.LinearWavyProgressIndicator), Material.LinearWavyProgressIndicator, Material.LinearWavyProgressIndicator),
        WavyProgressSample(nameof(Material.CircularWavyProgressIndicator), Material.CircularWavyProgressIndicator, Material.CircularWavyProgressIndicator),
        LoadingSample(contained: false),
        LoadingSample(contained: true),
        Demo(nameof(Material.PlainTooltip), Feedback, "Hover, focus with the keyboard, or touch and hold the icon to open the tooltip.", () =>
        {
            var tooltip = new Material3TooltipState();
            var details = new Material3TooltipState();
            var notifications = new Material3SnackbarHostState();
            return Dux.Padding(Dux.Column(new UiFlexOptions(Spacing: 12),
                Dux.Row(new UiFlexOptions(Spacing: 12, CrossAxisAlignment: UiCrossAxisAlignment.Center),
                    Material.PlainTooltip(Material.IconButton(GalleryText.Get("Show a snackbar"), Material3Symbol.Add,
                            () => notifications.ShowSnackbar(GalleryText.Get("Changes saved"))),
                        Material.Text(GalleryText.Get("Show a timed notification")), GalleryText.Get("Show a timed notification"), tooltip,
                        options: new Material3PlainTooltipOptions
                        {
                            AnchorPosition = Material3TooltipAnchorPosition.Above,
                            Polygon = new(vertices: [new(.06f, 0), new(.94f, 0), new(1, .25f), new(1, .75f),
                                new(.94f, 1), new(.06f, 1), new(0, .75f), new(0, .25f)]),
                            CaretSize = new(24, 10),
                            CaretPolygon = Material3SurfacePolygon.FromPath([new(new(0, 1),
                                [new(new(.5f, 0), new(.25f, 0)), new(new(1, 1), new(.75f, 0))])]),
                        }),
                    Material.RichTooltip(Material.OutlinedButton(GalleryText.Get("More options"), details.Show),
                        Material.Text(GalleryText.Get("Move between the buttons to switch tooltips."), Material3TextStyle.BodyMedium),
                        GalleryText.Get("More options"), details,
                        options: new Material3RichTooltipOptions(Persistent: true)
                        {
                            AnchorPosition = Material3TooltipAnchorPosition.End,
                        })),
                Dux.Row(new UiFlexOptions(Spacing: 12),
                    Material.OutlinedButton(GalleryText.Get("Show tooltip"), tooltip.Show),
                    Material.TextButton(GalleryText.Get("Close"), () =>
                    {
                        tooltip.Dismiss();
                        details.Dismiss();
                    })),
                Material.PlainTooltip(Material.TextButton(GalleryText.Get("Notifications"), () =>
                    notifications.ShowSnackbar(GalleryText.Get("Changes saved"))), GalleryText.Get("Show a timed notification")),
                Material.SnackbarHost(notifications)), new UiEdgeInsets(0, 48, 0, 0));
        }) with { ApiText = "Material.PlainTooltip · Material.RichTooltip · Material3TooltipAnchorPosition · Material3TooltipState · Material3TooltipGroup · Material3SurfacePolygon.FromPath" },
        Demo(nameof(Material.Label), Feedback, "Hover over a button or drag a slider thumb to see its label.", () =>
        {
            var status = new UiState<string>("");
            var level = new UiState<float>(40);
            var range = new UiState<UiSliderRange>(new(25, 75));
            var overlap = new UiState<bool>(false);
            var popup = new Material3TooltipState();
            var placement = new UiPopupPositionProvider
            {
                Calculate = request =>
                {
                    var position = overlap.Value ? UiPopupPosition.After : UiPopupPosition.Above;
                    var layout = UiPopupPlacement.Arrange(request.Anchor, request.PopupSize, request.Viewport,
                        request.Options with { Position = position });
                    return new(new(layout.Bounds.X, layout.Bounds.Y), layout.Position);
                }
            };
            return Dux.Padding(Dux.Column(new UiFlexOptions(Spacing: 36),
                Material.Label(Material.Button(GalleryText.Get("Apply"), () => status.Value = GalleryText.Get("Changes saved")),
                    GalleryText.Get("Apply current filters"), new Material3LabelOptions { CaretSize = new(14, 6) }),
                Material.Switch(GalleryText.Get("Overlap label"), overlap.Binding),
                Material.Label(Material.RichTooltip(Material.OutlinedButton(GalleryText.Get("More options"), () =>
                    {
                        if (popup.IsVisible)
                            popup.Dismiss();
                        else
                            popup.Show();
                    }), Material.Text(GalleryText.Get("Apply these filter settings?")), GalleryText.Get("Filter options"), popup,
                    options: new Material3RichTooltipOptions(MaxWidth: 200, Persistent: true, EnableUserInput: false)
                        { PositionProvider = placement }),
                    GalleryText.Get("Persistent label"), new Material3LabelOptions(Material3TooltipAnchorPosition.End, WithCaret: true),
                    isPersistent: true),
                Material.Slider(GalleryText.Get("Slider"), level.Binding, 0, 100, step: 1, valueLabel: Material3ValueLabel.OnInteraction),
                Material.RangeSlider(GalleryText.Get("Range slider"), range.Binding, 0, 100, step: 1, valueLabel: Material3ValueLabel.Always,
                    lowerLabel: GalleryText.Get("Lower value"), upperLabel: GalleryText.Get("Upper value")),
                Material.Text(() => status.Value)), new UiEdgeInsets(0, 34, 0, 0));
        }) with { ApiText = "Material.Label · Material3LabelOptions · Material3TooltipCaretSize · Material.RichTooltip · UiPopupPositionProvider · UiInteractionSource" },
        Demo(nameof(Material.RichTooltip), Feedback, "Hover over or focus the button, then move into the tooltip to use its action.", () =>
        {
            var status = new UiState<string>("");
            var tooltip = new Material3TooltipState();
            var automaticTooltip = new Material3TooltipState();
            return Dux.Column(new UiFlexOptions(Spacing: 12),
                Material.RichTooltip(Material.OutlinedButton(GalleryText.Get("More options"), tooltip.Show),
                    Material.Surface(Material.Text(GalleryText.Get("Apply these filter settings?"), Material3TextStyle.BodyMedium),
                        new Material3SurfaceOptions(CornerRadius: 6), padding: 8),
                    GalleryText.Get("Filter options"), tooltip,
                    title: Material.Text(GalleryText.Get("Filter options"), Material3TextStyle.TitleSmall),
                    action: Material.TextButton(GalleryText.Get("Apply"), () =>
                    {
                        status.Value = GalleryText.Get("Changes saved");
                        tooltip.Dismiss();
                    }),
                    options: new Material3RichTooltipOptions(Position: UiPopupPosition.After, Persistent: true)
                    {
                        PositionProvider = new()
                        {
                            Calculate = request =>
                            {
                                var placement = UiPopupPlacement.Arrange(request.Anchor, request.PopupSize, request.Viewport, request.Options);
                                var y = Math.Clamp(placement.Bounds.Y + 16, request.Viewport.Y,
                                    request.Viewport.Y + request.Viewport.Height - request.PopupSize.Y);
                                return new(new(placement.Bounds.X, y), placement.Position);
                            },
                        },
                        OnDismissRequest = tooltip.Dismiss,
                        Focusable = true,
                        TonalElevation = 6,
                        Corners = new(TopStart: new(Percent: 50), TopEnd: new(Radius: 14), BottomEnd: new(Radius: 14), BottomStart: new(Percent: 50)),
                        CaretSize = new(24, 10),
                    }),
                Material.Text(() => status.Value, Material3TextStyle.BodyMedium),
                Material.RichTooltip(Material.OutlinedButton(GalleryText.Get("Filter options"), automaticTooltip.Show),
                    Material.Text(GalleryText.Get("Apply these filter settings?"), Material3TextStyle.BodyMedium),
                    GalleryText.Get("Filter options"), automaticTooltip,
                    title: Material.Text(GalleryText.Get("More options"), Material3TextStyle.TitleSmall),
                    action: Material.TextButton(GalleryText.Get("Apply"), () =>
                    {
                        status.Value = GalleryText.Get("Changes saved");
                        automaticTooltip.Dismiss();
                    }),
                    options: new Material3RichTooltipOptions(Persistent: true)));
        }) with { ApiText = "Material.RichTooltip · Material3RichTooltipOptions.Focusable · Material3TooltipState.Dismiss · UiPopupPositionProvider · Material3RichTooltipOptions.OnDismissRequest" },
        Demo(nameof(Material.TooltipBox), Feedback, "Hover over or focus the button, then move into the tooltip to use its action.", () =>
        {
            var tooltip = new Material3TooltipState();
            var status = new UiState<string>("");
            return Dux.Column(new UiFlexOptions(Spacing: 12),
                Material.TooltipBox(Material.OutlinedButton(GalleryText.Get("Filter options"), tooltip.Show),
                    Material.Surface(Dux.Row(new UiFlexOptions(Spacing: 12, MainAxisSize: UiMainAxisSize.Min,
                        CrossAxisAlignment: UiCrossAxisAlignment.Center),
                        Dux.Flexible(Material.Text(GalleryText.Get("Apply these filter settings?"))),
                        Material.TextButton(GalleryText.Get("Apply"), () =>
                        {
                            status.Value = GalleryText.Get("Changes saved");
                            tooltip.Dismiss();
                        })), new Material3SurfaceOptions(CornerRadius: 6), padding: 8),
                    GalleryText.Get("Filter options"), tooltip,
                    new Material3TooltipBoxOptions(Material3TooltipAnchorPosition.End, Persistent: true, HasAction: true)),
                Material.Text(() => status.Value));
        }) with { ApiText = "Material.TooltipBox · Material3TooltipBoxOptions · Material3TooltipState" },
        Demo(nameof(Material.Snackbar), Feedback, "Compare inline actions, a separate action row, and custom snackbar content.", () =>
        {
            var status = new UiState<string>("");
            var host = new Material3SnackbarHostState();
            void Show()
            {
                host.Dismiss();
                host.Show(GalleryText.Get("Changes saved. You can restore the previous filters."), actionOnNewLine: true,
                    seconds: double.PositiveInfinity, actionLabel: GalleryText.Get("Undo"),
                    onAction: () => status.Value = GalleryText.Get("Filters reset."), dismissLabel: GalleryText.Get("Close"));
            }
            Show();
            return Dux.Column(new UiFlexOptions(Spacing: 12),
                Material.Snackbar(GalleryText.Get("Changes saved")),
                Material.Snackbar(GalleryText.Get("Changes saved"), GalleryText.Get("Undo"), () => status.Value = GalleryText.Get("Filters reset.")),
                Material.SnackbarHost(host),
                Material.Snackbar(
                    Dux.Column(new UiFlexOptions(Spacing: 4),
                        Material.Text(GalleryText.Get("Filter options"), Material3TextStyle.TitleSmall),
                        Material.Text(GalleryText.Get("Changes saved. You can restore the previous filters."), Material3TextStyle.BodyMedium)),
                    action: Material.FilledTonalButton(GalleryText.Get("Undo"), () => status.Value = GalleryText.Get("Filters reset.")),
                    actionOnNewLine: true,
                    options: new Material3SnackbarOptions(ContainerColor: new UiColor(23, 46, 71),
                        ContentColor: new UiColor(231, 245, 255), CornerRadius: 20)),
                Material.Button(GalleryText.Get("Show a snackbar"), Show),
                Material.Text(() => status.Value));
        }) with { ApiText = "Material.Snackbar · Material3SnackbarOptions · Material.SnackbarHost" },
        Demo(nameof(Material.SnackbarHost), Feedback, "Queue several notifications and compare their transitions and dismissal.", () =>
        {
            var host = new Material3SnackbarHostState();
            CancellationTokenSource? cancellation = null;
            Task<Material3SnackbarResult>? result = null;
            void ShowActionRequest()
            {
                cancellation?.Cancel();
                cancellation?.Dispose();
                cancellation = new();
                result = host.ShowSnackbarAsync(new Material3SnackbarVisuals(GalleryText.Get("Changes saved"),
                    ActionLabel: GalleryText.Get("Undo"), WithDismissAction: true), cancellation.Token);
            }
            string RequestStatus()
            {
                var request = result;
                if (request?.IsCanceled == true)
                    return GalleryText.Get("Notification request canceled.");
                if (request?.IsCompletedSuccessfully != true)
                    return "";
                return GalleryText.Get(request.Result == Material3SnackbarResult.ActionPerformed
                    ? "Filters reset." : "Notification dismissed.");
            }
            return Dux.Column(new UiFlexOptions(Spacing: 12),
                Dux.Wrap(new UiWrapOptions(Spacing: 8, RunSpacing: 8),
                    Material.Button(GalleryText.Get("Short notification"), () => host.ShowSnackbar(GalleryText.Get("Changes saved"))),
                    Material.Button(GalleryText.Get("Long notification"), () => host.ShowSnackbar(GalleryText.Get("Changes saved"),
                        duration: Material3SnackbarDuration.Long)),
                    Material.Button(GalleryText.Get("Notification with an action"), ShowActionRequest),
                    Material.TextButton(GalleryText.Get("Cancel notification request"), () => cancellation?.Cancel()),
                    Material.TextButton(GalleryText.Get("Close"), host.Dismiss)),
                Material.SnackbarHost(host, data => Material.Snackbar(data, new Material3SnackbarOptions(CornerRadius: 14,
                        AccessibilityDismissLabel: GalleryText.Get("Close"))),
                    options: new Material3SnackbarOptions(AccessibilityDismissLabel: GalleryText.Get("Dismiss toast"))),
                Material.Text(RequestStatus));
        }) with { ApiText = "Material.SnackbarHost · Material3SnackbarData · Material3SnackbarHostState.ShowSnackbarAsync · Material3SnackbarResult" },
        Demo(nameof(Material.BasicAlertDialog), Feedback, OverlayDescription, () =>
        {
            var open = new UiState<bool>(false);
            var title = GalleryText.Get("Filter options");
            return Dux.Column(new UiFlexOptions(Spacing: 8),
                Material.Button(GalleryText.Get("Open a dialog"), () => open.Value = true),
                Material.BasicAlertDialog(title, open.Binding, Material.Surface(
                    Dux.Column(new UiFlexOptions(Spacing: 12), Material.Text(title, Material3TextStyle.TitleLarge),
                        Material.Text(GalleryText.Get("Apply these filter settings?"), Material3TextStyle.BodyMedium),
                        Material.TextButton(GalleryText.Get("Close"), () => open.Value = false)),
                    new Material3SurfaceOptions(CornerRadius: 16), padding: 20), new Material3DialogProperties()));
        }),
        Demo(nameof(Material.AlertDialog), Feedback, OverlayDescription, () =>
        {
            var open = new UiState<bool>(false);
            var title = GalleryText.Get("Filter options");
            void Close() => open.Value = false;
            return Dux.Column(new UiFlexOptions(Spacing: 8),
                Material.Button(GalleryText.Get("Open a dialog"), () => open.Value = true),
                Material.AlertDialog(title, open.Binding, Material.TextButton(GalleryText.Get("Apply"), Close),
                    Material.TextButton(GalleryText.Get("Cancel"), Close), icon: Material.Icon(Material3Symbol.Check),
                    titleContent: Material.Text(title), textContent: Material.Text(GalleryText.Get("Apply these filter settings?")),
                    onDismissRequest: Close));
        }),
        Demo(nameof(Material.Scrim), Feedback, "Show the overlay, then click it to restore the background.", () =>
        {
            var opacity = new UiState<float>(1);
            return Dux.Column(new UiFlexOptions(Spacing: 8),
                Material.Button(GalleryText.Get("Show overlay"), () => opacity.Value = 1),
                Dux.SizedBox(Dux.Stack(new UiStackOptions(Fit: UiStackFit.Expand),
                    Material.OutlinedCard(GalleryText.Get("Background content"), Material.Text(GalleryText.Get("Settings"))),
                    Material.Scrim(GalleryText.Get("Dismiss overlay"), () => opacity.Value = 0, () => opacity.Value)),
                    width: 420, height: 128));
        }),
        Demo(nameof(Material.BottomSheet), Feedback, "Open the sheet fully and drag inward from either edge of the window. A short drag cancels. A longer drag first lowers the sheet and then closes it on the next gesture.", () =>
        {
            var state = new UiState<Material3SheetValue>(Material3SheetValue.Hidden);
            var insetPreview = new UiState<Material3SheetValue>(Material3SheetValue.Hidden);
            var clicks = new UiState<int>(0);
            var dismissals = new UiState<int>(0);
            void Show(Material3SheetValue restingPosition)
            {
                insetPreview.Value = Material3SheetValue.Hidden;
                state.Value = restingPosition;
            }
            UiWidget MakeSheet(UiState<Material3SheetValue> position, string label, Material3SheetContentInsets? windowInsets)
            {
                var entries = Enumerable.Range(1, 8).Select(i => Material.ListItem(
                    GalleryText.Format("Activity {0}", i), GalleryText.Get("Recent activity"))).ToArray();
                return Material.BottomSheet(Dux.Column(new UiFlexOptions(), entries), position.Binding,
                    new Material3StandaloneBottomSheetOptions(MaxWidth: 380, AccessibilityLabel: label,
                        Surface: windowInsets is null ? null : new Material3SheetSurfaceOptions()
                        { Corners = new(TopStart: new(40), TopEnd: new(12)) },
                        ContentInsets: new(Left: 16, Top: 8, Right: 16, Bottom: 12))
                    { WindowInsets = windowInsets, AllowMouseBackGesture = true, DragHandleTooltip = GalleryText.Get("Drag handle") },
                    onDismiss: () => dismissals.Value++,
                    closeLabel: GalleryText.Get("Close"), expandLabel: GalleryText.Get("Expand sheet"),
                    collapseLabel: GalleryText.Get("Collapse sheet"), dragHandle: SheetHandle());
            }
            return Dux.Column(new UiFlexOptions(Spacing: 8),
                Dux.Wrap(new UiWrapOptions(Spacing: 8, RunSpacing: 6),
                    Material.OutlinedButton(GalleryText.Get("Show sheet"), () => Show(Material3SheetValue.PartiallyExpanded)),
                    Material.OutlinedButton(GalleryText.Get("Expand sheet"), () => Show(Material3SheetValue.Expanded)),
                    Material.OutlinedButton(GalleryText.Get("Hide sheet"), () => Show(Material3SheetValue.Hidden)),
                    Material.OutlinedButton(GalleryText.Get("Preview window insets"), () =>
                    {
                        state.Value = Material3SheetValue.Hidden;
                        insetPreview.Value = Material3SheetValue.Expanded;
                    })),
                Material.Text(() => GalleryText.Format("Completed dismissals: {0}", dismissals.Value)),
                Dux.SizedBox(Dux.Stack(new UiStackOptions(Fit: UiStackFit.Expand),
                    Material.OutlinedCard(GalleryText.Get("Background content"), Dux.Column(new UiFlexOptions(Spacing: 8),
                        Material.OutlinedButton(GalleryText.Get("Update background"), () => clicks.Value++),
                        Material.Text(() => GalleryText.Format("Background updates: {0}", clicks.Value)))),
                    MakeSheet(state, GalleryText.Get("Recent activity"), null),
                    MakeSheet(insetPreview, GalleryText.Get("Simulated system bar and keyboard"), new(Bottom: 88))), height: 330));
        }) with { ApiText = "Material.BottomSheet · DismissOnBack · AllowMouseBackGesture · WindowInsets" },
        Demo(nameof(Material.BottomSheetScaffold), Feedback, "Show a snackbar, then expand or collapse the sheets to compare the Standard and Expressive springs and see when the snackbar moves.", () =>
        {
            var clicks = new UiState<int>(0);
            var details = new System.Collections.Generic.List<UiSizedBox>();
            var scaffolds = new System.Collections.Generic.List<Material3BottomSheetScaffoldState>();
            void SetPosition(Material3SheetValue position)
            {
                foreach (var scaffold in scaffolds)
                    scaffold.BottomSheetState.TrySetValue(position);
            }

            UiWidget MakeSheet(string label, Material3SheetSurfaceOptions? surface)
            {
                var filters = Enumerable.Range(1, 5).Select(i => Material.ListItem(
                    GalleryText.Format("Activity {0}", i), GalleryText.Get("Recent activity"))).ToArray();
                var detail = Dux.SizedBox(Material.Text(GalleryText.Get("Recent activity")), height: 24);
                details.Add(detail);
                var scaffold = new Material3BottomSheetScaffoldState(new Material3SheetState(Material3SheetValue.PartiallyExpanded));
                scaffolds.Add(scaffold);
                return Material.BottomSheetScaffold(
                    padding => Dux.ScrollView(padding.Apply(Dux.Padding(Dux.Column(new UiFlexOptions(Spacing: 12),
                        Material.OutlinedButton(GalleryText.Get("Update background"), () => clicks.Value++),
                        Material.Text(() => GalleryText.Format("Background updates: {0}", clicks.Value))), new UiEdgeInsets(12)))),
                    Dux.Padding(Dux.Column(new UiFlexOptions(Spacing: 8),
                        Dux.ScrollView(Dux.Column(new UiFlexOptions(), filters), new(Height: 112)),
                        detail), new UiEdgeInsets(16)),
                    scaffold, topBar: Material.TopAppBar(label),
                    options: new Material3BottomSheetOptions(PeekHeight: 88, MaxWidth: 480,
                        AccessibilityLabel: label, Surface: surface,
                        ContentInsets: surface is null ? null : new(Left: 10, Top: 6, Right: 10, Bottom: 8))
                    { ContainerColor = surface is null ? null : new(226, 236, 221), ContentColor = surface is null ? null : new(32, 62, 46),
                        DragHandleTooltip = GalleryText.Get("Drag handle") },
                    expandLabel: GalleryText.Get("Expand sheet"), collapseLabel: GalleryText.Get("Collapse sheet"),
                    hideLabel: GalleryText.Get("Hide sheet"), dragHandle: surface is null ? null : SheetHandle());
            }

            return Dux.Column(new UiFlexOptions(Spacing: 8),
                Dux.Wrap(new UiWrapOptions(Spacing: 8, RunSpacing: 6),
                    Material.OutlinedButton(GalleryText.Get("Show sheet"), () => SetPosition(Material3SheetValue.PartiallyExpanded)),
                    Material.OutlinedButton(GalleryText.Get("Expand sheet"), () => SetPosition(Material3SheetValue.Expanded)),
                    Material.OutlinedButton(GalleryText.Get("Hide sheet"), () => SetPosition(Material3SheetValue.Hidden)),
                    Material.OutlinedButton(GalleryText.Get("Show a snackbar"), () =>
                    {
                        foreach (var scaffold in scaffolds)
                            scaffold.SnackbarHostState.Show(GalleryText.Get("Changes saved"), seconds: 8);
                    }),
                    Material.OutlinedButton(GalleryText.Get("Change content height"), () =>
                    {
                        foreach (var detail in details)
                            detail.Options = detail.Options with { Height = detail.Options.Height == 24 ? 88 : 24 };
                    })),
                Dux.SizedBox(Dux.Row(new UiFlexOptions(Spacing: 16, CrossAxisAlignment: UiCrossAxisAlignment.Stretch),
                    Dux.Expanded(MakeSheet(GalleryText.Get("Standard sheet motion"), null)),
                    Dux.Expanded(Material.MaterialExpressiveTheme(MakeSheet(GalleryText.Get("Expressive sheet motion"),
                        new Material3SheetSurfaceOptions(ContainerColor: new(218, 237, 247),
                            ContentColor: new(20, 56, 65), ShadowElevation: 4)
                        { Corners = new(TopStart: new(38), TopEnd: new(16)) })))), height: 355));
        }) with { ApiText = "Material.BottomSheetScaffold · Material3BottomSheetScaffoldState · Material3ScaffoldPadding.Apply" },
        Demo("BottomSheetScaffoldZeroPeek", Feedback, "Expand the sheet and drag its handle down to the bottom edge.", () =>
        {
            var scaffold = new Material3BottomSheetScaffoldState();
            return Dux.Column(new UiFlexOptions(Spacing: 8),
                Material.OutlinedButton(GalleryText.Get("Expand sheet"), () => scaffold.BottomSheetState.TryExpand()),
                Dux.SizedBox(Material.BottomSheetScaffold(Material.Text(GalleryText.Get("Background content")),
                    Dux.SizedBox(Dux.Padding(Material.Text(GalleryText.Get("Recent activity")), new UiEdgeInsets(16)), height: 120),
                    scaffold, options: new Material3BottomSheetOptions(PeekHeight: 0,
                        AccessibilityLabel: GalleryText.Get("Bottom sheet")) { DragHandleTooltip = GalleryText.Get("Drag handle") },
                    expandLabel: GalleryText.Get("Expand sheet"), collapseLabel: GalleryText.Get("Collapse sheet"),
                    hideLabel: GalleryText.Get("Hide sheet")), width: 440, height: 280));
        }) with { IsWidget = false, ApiText = "Material.BottomSheetScaffold · Material3BottomSheetOptions.PeekHeight" },
        Demo(nameof(Material.ModalBottomSheet), Feedback,
            "Open the sheet fully and drag inward from either edge of the window. A short drag cancels. A longer drag first lowers the sheet and then closes it on the next gesture.", () =>
        {
            var position = new Material3SheetState();
            var customPosition = new Material3SheetState(gestureThresholds: new(Position: 72, Velocity: 160));
            var insetPosition = new Material3SheetState();
            var noScrimPosition = new Material3SheetState();
            var protectedPosition = new Material3SheetState();
            var fixedOpen = new UiState<bool>(false);
            var canExcludeSheetFromCapture = OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041);
            var dismissals = new UiState<int>(0);

            static UiWidget MakeBody()
            {
                var note = new UiState<string>(string.Empty);
                var entries = Enumerable.Range(1, 12).Select(i => Material.ListItem(
                    GalleryText.Format("Activity {0}", i), GalleryText.Get("Recent activity"))).ToArray();
                return Dux.Column(new UiFlexOptions(),
                    [Material.OutlinedTextField(GalleryText.Get("Sheet note"), note.Binding), ..entries]);
            }

            UiWidget MakeModal(string title, Material3SheetState state, Material3ModalBottomSheetOptions options)
            {
                return Material.ModalBottomSheet(title, state, MakeBody(),
                    options with { AllowMouseBackGesture = true, CollapseLabel = GalleryText.Get("Collapse sheet"),
                        ScrimDismissLabel = GalleryText.Get("Close sheet"),
                        DragHandleTooltip = GalleryText.Get("Drag handle") }, onDismiss: () => dismissals.Value++,
                    closeLabel: GalleryText.Get("Close"), expandLabel: GalleryText.Get("Expand sheet"),
                    dragHandle: options.ContentInsets is null ? null : SheetHandle());
            }

            UiWidget[] protectedButtons = canExcludeSheetFromCapture
                ? [Material.OutlinedButton(GalleryText.Get("Open capture-excluded sheet"), () => protectedPosition.TryExpand())] : [];
            UiWidget[] protectedSheets = canExcludeSheetFromCapture
                ? [MakeModal(GalleryText.Get("Capture-excluded sheet"), protectedPosition, new(MaxWidth: 560)
                    { SecurePolicy = Material3SheetSecurePolicy.SecureOn, ShowScrim = false })] : [];
            return Dux.Column(new UiFlexOptions(Spacing: 8),
            [
                Dux.Wrap(new UiWrapOptions(Spacing: 8, RunSpacing: 6),
                [
                    Material.OutlinedButton(GalleryText.Get("Show sheet"), () => position.TryShow()),
                    Material.OutlinedButton(GalleryText.Get("Expand sheet"), () => position.TryExpand()),
                    Material.OutlinedButton(GalleryText.Get("Open custom sheet"), () => customPosition.TryShow()),
                    Material.OutlinedButton(GalleryText.Get("Open sheet without scrim"), () => noScrimPosition.TryShow()),
                    Material.OutlinedButton(GalleryText.Get("Preview window insets"), () => insetPosition.TryExpand()),
                    Material.OutlinedButton(GalleryText.Get("Open fixed-height sheet"), () => fixedOpen.Value = true),
                    ..protectedButtons
                ]),
                Material.Text(() => GalleryText.Format("Completed dismissals: {0}", dismissals.Value)),
                MakeModal(GalleryText.Get("Recent activity"), position, new(MaxWidth: 560)),
                MakeModal(GalleryText.Get("Custom sheet surface"), customPosition, new(MaxWidth: 560,
                    Surface: new Material3SheetSurfaceOptions(ContainerColor: new(233, 228, 244), ContentColor: new(61, 40, 82))
                    { Corners = new(TopStart: new(48), TopEnd: new(12)), CutCorners = true },
                    ScrimColor: new(22, 10, 46, 105), ContentInsets: new(Left: 8, Top: 8, Right: 8, Bottom: 12))),
                MakeModal(GalleryText.Get("Simulated system bar and keyboard"), insetPosition, new(MaxWidth: 560)
                { WindowInsets = new(Top: 60, Bottom: 180), IsAppearanceLightStatusBars = false,
                    IsAppearanceLightNavigationBars = true }),
                MakeModal(GalleryText.Get("Sheet without scrim"), noScrimPosition, new(MaxWidth: 560) { ShowScrim = false }),
                Material.ModalBottomSheet(GalleryText.Get("Fixed-height sheet"), fixedOpen.Binding, MakeBody(),
                    height: 400, closeLabel: GalleryText.Get("Close")),
                ..protectedSheets
            ]);
        }) with { ApiText = "Material.ModalBottomSheet · Material3SheetState · onDismiss · WindowInsets · ShowScrim · SecurePolicy" },
        OverlaySample(nameof(Material.ModalDrawerSheet), static (title, open, body) => Material.ModalDrawerSheet(title, open, body, closeLabel: GalleryText.Get("Close")),
            Navigation, closeLabel: true),
        FromSnippet(nameof(Material.DismissibleDrawerSheet), Navigation, OverlayDescription, () =>
        {
            var open = new UiState<bool>(false);
            // The surrounding scroll view has unbounded height. An inline
            // drawer needs a finite cross extent even on its first open.
            var drawer = Material.DismissibleDrawerSheet(GalleryText.Get("Filter options"), open.Binding,
                Material.Text(GalleryText.Get("Apply these filter settings?")), closeLabel: GalleryText.Get("Close"));
            return Dux.Column(new UiFlexOptions(Spacing: 8),
                Material.Button(GalleryText.Get("More options"), () => open.Value = true),
                Dux.SizedBox(drawer, height: 176));
        }, """
        var open = new UiState<bool>(false);
        var drawer = Material.DismissibleDrawerSheet(GalleryText.Get("Filter options"), open.Binding,
            Material.Text(GalleryText.Get("Apply these filter settings?")), closeLabel: GalleryText.Get("Close"));
        var example = Dux.Column(new UiFlexOptions(Spacing: 8),
            Material.Button(GalleryText.Get("More options"), () => open.Value = true),
            Dux.SizedBox(drawer, height: 176));
        """),
        ModalWideDestinationSample(),
        FromSnippet(nameof(Material.PermanentDrawerSheet), Navigation, SurfaceDescription, () =>
        {
            var options = new Material3NavigationDrawerSheetOptions(
                Surface: new(TonalElevation: 3, Corners: new(TopEnd: new(24), BottomEnd: new(24))),
                WindowInsets: new(12, 16, 0, 8), ContentPadding: new(12), PaneTitle: GalleryText.Get("Material destinations"));
            var item = Material.NavigationDrawerItem(GalleryText.Get("All files"), new UiState<bool>(true).Binding, () => { },
                icon: Material.Icon(Material3Symbol.Menu));
            return Dux.SizedBox(Material.PermanentDrawerSheet(item, options, width: 280), height: 144);
        }, """
        var options = new Material3NavigationDrawerSheetOptions(
            Surface: new(TonalElevation: 3, Corners: new(TopEnd: new(24), BottomEnd: new(24))),
            WindowInsets: new(12, 16, 0, 8), ContentPadding: new(12), PaneTitle: GalleryText.Get("Material destinations"));
        var item = Material.NavigationDrawerItem(GalleryText.Get("All files"), new UiState<bool>(true).Binding, () => { },
            icon: Material.Icon(Material3Symbol.Menu));
        var example = Dux.SizedBox(Material.PermanentDrawerSheet(item, options, width: 280), height: 144);
        """),
        DrawerSample(nameof(Material.ModalNavigationDrawer), static (title, open, drawer, body, options) =>
            Material.ModalNavigationDrawer(title, open, drawer, body, options, width: 240, closeLabel: GalleryText.Get("Close"))),
        DrawerSample(nameof(Material.DismissibleNavigationDrawer), static (title, open, drawer, body, options) =>
            Material.DismissibleNavigationDrawer(title, open, drawer, body, options, width: 240, closeLabel: GalleryText.Get("Close"))),
        Demo(nameof(Material.PermanentNavigationDrawer), Navigation, SurfaceDescription, () => Material.PermanentNavigationDrawer(
            Material.Text(GalleryText.Get("Material destinations")), Material.Text(GalleryText.Get("Recent activity")))),
        Demo(nameof(Material.DropdownMenu), Navigation, NavigationDescription, () =>
        {
            var selected = new UiState<string>("");
            var expanded = new UiState<bool>(false);
            return Dux.Column(new UiFlexOptions(Spacing: 8),
                Material.DropdownMenu(GalleryText.Get("Filter options"),
                    Material.OutlinedButton(GalleryText.Get("Filter options"), () => expanded.Value = !expanded.Value),
                    expanded.Binding,
                    [Material.DropdownMenuItem("all", GalleryText.Get("All files")),
                        Material.DropdownMenuItem("recent", GalleryText.Get("Recent activity"))],
                    value => selected.Value = value,
                    new Material3MenuPopupOptions { OnDismissRequest = () => expanded.Value = false, UseWindowWorkArea = true }),
                Material.DropdownMenu(GalleryText.Get("Unavailable choices"),
                    [Material.DropdownMenuItem("unavailable", GalleryText.Get("Downloaded only"), enabled: false)],
                    value => selected.Value = value),
                Material.Text(() => selected.Value));
        }),
        Demo(nameof(Material.DropdownMenuItem), Navigation, "Open the menu to see widgets in the label, supporting, leading, and trailing slots.", () => Material.DropdownMenu(GalleryText.Get("Filter options"),
            Material.DropdownMenuGroup(GalleryText.Get("Material destinations"),
                Material.DropdownMenuItem("recent", GalleryText.Get("Recent activity"),
                    new Material3MenuItemOptions(ContentPadding: new UiEdgeInsets(14, 10))
                    { LeadingSpacing = 16, TrailingSpacing = 20 }) with
                {
                    Slots = new(Label: Material.Text(GalleryText.Get("Recent activity"), Material3TextStyle.TitleSmall),
                        Supporting: Material.Text(GalleryText.Get("All files")), Leading: Material.Icon(Material3Symbol.Menu, 20),
                        Trailing: Material.Badge("3"))
                },
                Material.DropdownMenuItem("disabled", GalleryText.Get("Downloaded only"), enabled: false)), _ => { }))
            with { ApiText = "Material.DropdownMenuItem · UiMenuItemOption.Slots · UiMenuItemSlots" },
        Demo(nameof(Material.DropdownMenuTrailingIcon), Navigation,
            "Open each menu to compare the trailing check mark at 20 and 24 DIP.", () =>
        {
            var all = GalleryText.Get("All files");
            var recent = GalleryText.Get("Recent activity");
            var selected = new UiState<string>(all);
            UiWidget Menu(string caption) => Material.DropdownMenu(caption,
                [Material.DropdownMenuItem(all, all) with
                {
                    Slots = new(Trailing: Material.DropdownMenuTrailingIcon(Material3Symbol.Check))
                }, Material.DropdownMenuItem(recent, recent)],
                choice => selected.Value = choice);
            return Dux.Column(new UiFlexOptions(Spacing: 12),
                Menu(GalleryText.Get("Standard sizing")),
                Material.MaterialTheme(Menu(GalleryText.Get("Precision pointer sizing")),
                    new Material3ThemeOptions { PrecisionPointerSizing = true }),
                Material.Text(() => selected.Value));
        }) with { ApiText = "Material.DropdownMenuTrailingIcon · UiMenuItemSlots.Trailing · Material3ThemeOptions.PrecisionPointerSizing" },
        Demo(nameof(Material.DropdownMenuPopup), Navigation, "Open the pointer menu and keep typing in the field. Click an item to choose it.", () =>
        {
            var selection = new UiState<string>("");
            var text = new UiState<string>("");
            var customText = new UiState<string>("");
            var customOpen = new UiState<bool>(false);
            var customAnchor = Dux.Row(new UiFlexOptions(Spacing: 8, MainAxisSize: UiMainAxisSize.Min,
                CrossAxisAlignment: UiCrossAxisAlignment.Center),
                Material.OutlinedTextField(GalleryText.Get("Custom dropdown field"), customText.Binding, width: 220),
                Material.OutlinedButton(GalleryText.Get("Open custom dropdown"), () => customOpen.Value = !customOpen.Value));
            var folders = Enumerable.Range(1, 18)
                .Select(index => Material.DropdownMenuItem(index.ToString(), GalleryText.Format("Folder {0}", index))).ToArray();
            return Dux.Column(new UiFlexOptions(Spacing: 8), Dux.Wrap(new(Spacing: 8, RunSpacing: 8),
                    Menu(GalleryText.Get("Animated menu"), reducedMotion: false),
                    Menu(GalleryText.Get("Reduced motion"), reducedMotion: true),
                    Menu(GalleryText.Get("Custom menu surface"), reducedMotion: false,
                        new(Corners: new(TopStart: new(Radius: 4), TopEnd: new(Radius: 20),
                            BottomStart: new(Radius: 20), BottomEnd: new(Radius: 4)), Border: new(1), ShadowElevation: 6) { CutCorners = true },
                        new Material3MenuPopupOptions(OffsetX: 6) { MaximumWidth = 192 }
                            .WithPlacementCandidates(box => new(
                                new float[] { box.Anchor.X - box.Window.X + box.Anchor.Width, box.Anchor.X - box.Window.X - box.MenuSize.X },
                                new float[] { box.Anchor.Y - box.Window.Y, box.Anchor.Y - box.Window.Y - box.MenuSize.Y }))),
                    Menu(GalleryText.Get("Keep menu open"), reducedMotion: false,
                        popup: new(DismissOnOutsidePress: false, DismissOnEscape: false)),
                    Menu(GalleryText.Get("Menu near window edge"), reducedMotion: true,
                        popup: new() { WindowPosition = new(10000, 144), MaximumWidth = 192, UseWindowWorkArea = true }),
                    Menu(GalleryText.Get("Menu beyond window edge"), reducedMotion: true,
                        popup: new Material3MenuPopupOptions { ClippingEnabled = false, MaximumWidth = 192 }
                            .WithPlacement(box => new(box.Window.Width - box.MenuSize.X * .42f,
                                Math.Clamp(box.Anchor.Y, 0, Math.Max(0, box.Window.Height - box.MenuSize.Y)))))),
                Material.Text(() => selection.Value),
                Material.OutlinedTextField(GalleryText.Get("Type with the menu open"), text.Binding, width: 280),
                Material.DropdownMenuPopup(GalleryText.Get("Custom dropdown"), customAnchor, customOpen.Binding,
                    folders, new() { MatchExposedAnchorWidth = true }, value => selection.Value = value),
                Menu(GalleryText.Get("Pointer menu"), reducedMotion: false,
                    popup: new(Position: Material3MenuAnchorPosition.End, OffsetX: 6,
                        DismissOnOutsidePress: false, Focusable: false)));

            UiWidget Menu(string label, bool reducedMotion, Material3MenuSurfaceOptions? surface = null,
                Material3MenuPopupOptions? popup = null)
            {
                var expanded = new UiState<bool>(false);
                return Material.DropdownMenuPopup(label, Material.OutlinedButton(label, () => expanded.Value = !expanded.Value),
                    expanded.Binding, [Material.DropdownMenuItem("all", GalleryText.Get("All files")),
                        Material.DropdownMenuItem("recent", GalleryText.Get("Recent activity"))], popup ?? new(), value => selection.Value = value,
                    new UiMenuOptions(MinimumWidth: 112, ItemHeight: 48, Padding: 8, MaximumWidth: 280)
                    { ReducedMotion = reducedMotion }, surface);
            }
        }) with { ApiText = "Material.DropdownMenuPopup · Material3MenuPopupOptions · Material3MenuSurfaceOptions · UiMenuOptions.ReducedMotion" },
        Demo(nameof(Material.DropdownMenuGroup), Navigation, "Update the preview or open Sort order inside the menu. Escape closes the inner menu first.", () =>
        {
            var expanded = new UiState<bool>(false);
            var selected = new UiState<string>(GalleryText.Get("Choose a menu item."));
            var previews = new UiState<int>(0);
            var sort = new UiState<string>(GalleryText.Get("Sort by name"));
            var all = GalleryText.Get("All files");
            var recent = GalleryText.Get("Recent activity");
            var settings = GalleryText.Get("Filter options");
            var updatePreview = GalleryText.Get("Update preview");
            return Dux.Column(new UiFlexOptions(Spacing: 12),
                Material.DropdownMenuPopup(GalleryText.Get("Filter options"),
                    Material.OutlinedButton(GalleryText.Get("More options"), () => expanded.Value = !expanded.Value), expanded.Binding,
                    [.. Material.DropdownMenuGroup(GalleryText.Get("Material destinations"),
                        new Material3MenuGroupOptions(Position: Material3MenuGroupPosition.Leading)
                    {
                        Polygon = new(sides: 8, rotationDegrees: -67.5f),
                        InactivePolygon = new(sides: 4, rotationDegrees: -45)
                    },
                        UiMenuOption.Decorative("activity-intro", GalleryText.Get("File locations"),
                            Dux.Padding(Material.Text(GalleryText.Get("File locations"), Material3TextStyle.TitleSmall), new UiEdgeInsets(12, 4))),
                        UiMenuOption.Embedded("update-preview", GalleryText.Get("Preview controls"),
                            Dux.Padding(Material.FilledTonalButton(updatePreview, () => previews.Value++), new UiEdgeInsets(8, 4))),
                        UiMenuOption.Embedded("sort", GalleryText.Get("Sort order"),
                            Dux.Padding(Material.DropdownMenu(GalleryText.Get("Sort order"),
                                [GalleryText.Get("Sort by name"), GalleryText.Get("Sort by date")], sort.Binding), new UiEdgeInsets(8, 4))),
                        Material.DropdownMenuItem(all, all), Material.DropdownMenuItem(recent, recent)),
                     .. Material.DropdownMenuGroup(GalleryText.Get("Notifications"),
                        new Material3MenuGroupOptions(Position: Material3MenuGroupPosition.Trailing,
                            Color: Material3MenuGroupColor.Vibrant, Border: new Material3SurfaceBorder(1),
                            ContentPadding: new UiEdgeInsets(8, 6)),
                        Material.DropdownMenuItem(settings, settings))], choice => selected.Value = choice),
                Material.Text(() => selected.Value),
                Material.Text(() => GalleryText.Format("Preview updated {0} times", previews.Value)), Material.Text(() => sort.Value));
        }) with { ApiText = "Material.DropdownMenuGroup · UiMenuOption.Decorative · UiMenuOption.Embedded · Material.DropdownMenu · Material.DropdownMenuPopup" },
        Demo(nameof(Material.ExposedDropdownMenu), Input, BindingDescription, () =>
        {
            var selected = new UiState<string?>("all");
            var menu = Material.ExposedDropdownMenu(
                [new UiSelectOption("all", GalleryText.Get("All files")), new UiSelectOption("recent", GalleryText.Get("Recent activity"))],
                maximumHeight: 140);
            var unavailable = new UiState<string?>(null);
            var presetOpen = new UiState<bool>(false);
            var preset = new UiState<string?>(null);
            var location = new UiState<string?>(null);
            var foldersOpen = new UiState<bool>(false);
            var folderOffset = new UiState<float>(0);
            var folderTarget = new UiState<float>(0);
            var folderMaximum = new UiState<float>(0);
            var folders = Enumerable.Range(1, 30)
                .Select(number => new UiSelectOption(number.ToString(), GalleryText.Format("Folder {0}", number))).ToArray();
            return Dux.Column(new UiFlexOptions(Spacing: 10),
                Material.MaterialTheme(Material.ExposedDropdownMenuBox(GalleryText.Get("Filter options"), selected.Binding, menu,
                        expandLabel: GalleryText.Get("More options")),
                    new(Typography: [new(Material3TextStyle.BodyLarge, new(FontSize: 24, LineHeight: 38))])),
                Material.ExposedDropdownMenuBox(GalleryText.Get("Unavailable choices"), unavailable.Binding,
                    Material.ExposedDropdownMenu([new("downloads", GalleryText.Get("Downloaded only"), false),
                        new("recent", GalleryText.Get("Recent activity"), false)])),
                Material.ExposedDropdownMenuBox(GalleryText.Get("Filter options"),
                    Material.Surface(GalleryText.Get("More options"),
                        Dux.Row(new UiFlexOptions(Spacing: 8), Material.Icon(Material3Symbol.Menu),
                            Material.Text(GalleryText.Get("More options"))),
                        () => presetOpen.Value = !presetOpen.Value),
                    presetOpen.Binding, preset.Binding, menu),
                Dux.Wrap(new(Spacing: 8, RunSpacing: 8),
                    Material.OutlinedButton(GalleryText.Get("Scroll to start"), () => OpenFolders(0)),
                    Material.OutlinedButton(GalleryText.Get("Scroll to end"), () => OpenFolders(float.MaxValue))),
                Material.Text(GalleryText.Get("Swipe the open list on a touchscreen.")),
                Material.Text(() => GalleryText.Format("Scroll position {0:0} / {1:0}", folderOffset.Value, folderMaximum.Value)),
                Material.ExposedDropdownMenuBox(GalleryText.Get("Scrollable folders"), location.Binding,
                    Material.ExposedDropdownMenu(folders, matchAnchorWidth: false, maximumHeight: 280, scrollOffset: folderOffset.Binding,
                        scroll: new(AnimatedTarget: folderTarget.Binding, MaximumOffset: folderMaximum.Binding)),
                    foldersOpen.Binding, width: 320));

            void OpenFolders(float offset)
            {
                folderTarget.Value = offset;
                foldersOpen.Value = true;
            }
        }) with { ApiText = "Material.ExposedDropdownMenu · Material.ExposedDropdownMenuBox · UiMenuScrollOptions · UiSelectOption" },
        Demo(nameof(Material.ExposedDropdownMenuBox), Input,
            "Click the field or its arrow to open the list and keep typing. Use Up or Down to move focus to the list, then Enter to choose. Escape returns focus to the field.", () =>
        {
            var selected = new UiState<string?>(null);
            var text = new UiState<string>("");
            var folderSearch = new UiState<string>("");
            var folderChoice = new UiState<string?>(null);
            var folderMenuOpen = new UiState<bool>(false);
            var primaryEnabled = new UiState<bool>(true);
            var secondaryEnabled = new UiState<bool>(true);
            var expanded = new UiState<bool>(false);
            var keepOpen = new UiState<bool>(false);
            var folders = Enumerable.Range(1, 18)
                .Select(index => new UiSelectOption($"folder{index}", GalleryText.Format("Folder {0}", index)));
            var menu = Material.ExposedDropdownMenu(
                [new UiSelectOption("all", GalleryText.Get("All files"))
                 {
                     Slots = new(Label: Material.Text(GalleryText.Get("All files"), Material3TextStyle.TitleSmall),
                         Leading: Material.Icon(Material3Symbol.Menu, 20), SelectedLeading: Material.Icon(Material3Symbol.Check, 20),
                         Trailing: Material.Badge("3"))
                 }, new UiSelectOption("recent", GalleryText.Get("Recent activity")),
                 new UiSelectOption("downloaded", GalleryText.Get("Downloaded only"), Enabled: false), .. folders])
                .WithContent(
                    new("heading", Before: "all", Label: GalleryText.Get("File views"),
                        Content: Dux.Padding(Material.Text(GalleryText.Get("File views"), Material3TextStyle.TitleSmall), new(12, 4, 12, 4))),
                    new("divider", Before: "folder1"),
                    new("clear", Label: GalleryText.Get("Search actions"),
                        Content: Material.TextButton(GalleryText.Get("Clear search"), () => text.Value = ""), Interactive: true))
                .WithDismissRequest(() =>
                {
                    if (!keepOpen.Value)
                        expanded.Value = false;
                });
            return Dux.Column(new UiFlexOptions(Spacing: 8),
                Dux.Wrap(new(Spacing: 12, RunSpacing: 8),
                    Material.Switch(GalleryText.Get("Open from the input field"), primaryEnabled.Binding),
                    Material.Switch(GalleryText.Get("Open from the arrow"), secondaryEnabled.Binding),
                    Material.Switch(GalleryText.Get("Keep menu open"), keepOpen.Binding)),
                Material.ExposedDropdownMenuBox(GalleryText.Get("Search filters"), text.Binding, selected.Binding,
                    menu, expanded.Binding, outlined: true, expandLabel: GalleryText.Get("More options"),
                    anchors: new(PrimaryEnabledState: primaryEnabled.Binding, SecondaryEnabledState: secondaryEnabled.Binding)),
                Material.ExposedDropdownMenuBox(GalleryText.Get("Folder search"),
                    Material.OutlinedTextField(GalleryText.Get("Folder search"), folderSearch.Binding),
                    folderMenuOpen.Binding, folderChoice.Binding,
                    Material.ExposedDropdownMenu([new("all", GalleryText.Get("All files")),
                        new("recent", GalleryText.Get("Recent activity"))]), editableAnchor: true));
        }) with { ApiText = "Material.ExposedDropdownMenuBox · Material.ExposedDropdownMenu · WithContent · WithDismissRequest" },
        Demo(nameof(Material.CheckableDropdownMenuItem), Navigation, BindingDescription, () =>
        {
            var selected = new UiState<bool>(false);
            var disabled = new UiState<bool>(true);
            UiWidget CheckMenu(string caption, Material3MenuGroupColor color)
                => Material.DropdownMenu(GalleryText.Get(caption),
                    Material.DropdownMenuGroup(GalleryText.Get("Notifications"), new Material3MenuGroupOptions(Color: color),
                        Material.CheckableDropdownMenuItem("notifications", GalleryText.Get("Notifications"), selected.Binding,
                            new Material3MenuItemOptions(), supportingText: GalleryText.Get("Recent activity")) with
                        { Slots = new(SelectedLeading: Material.Icon(Material3Symbol.Check, 22)) },
                        Material.CheckableDropdownMenuItem("downloaded", GalleryText.Get("Downloaded only"), disabled.Binding,
                            enabled: false)), _ => { });
            return Dux.Column(new UiFlexOptions(Spacing: 8),
                Dux.Wrap(new UiWrapOptions(Spacing: 12, RunSpacing: 8),
                    CheckMenu("Standard", Material3MenuGroupColor.Standard),
                    CheckMenu("Vibrant", Material3MenuGroupColor.Vibrant)),
                Material.Switch(GalleryText.Get("Notifications"), selected.Binding));
        }),
        Demo(nameof(Material.SelectableDropdownMenuItem), Navigation, BindingDescription, () =>
        {
            var all = GalleryText.Get("All files");
            var recent = GalleryText.Get("Recent activity");
            var selected = new UiState<string?>(all);
            var options = new UiMenuRadioGroup(GalleryText.Get("Material destinations"), selected.Binding);
            return Dux.Column(new UiFlexOptions(Spacing: 8),
                Material.DropdownMenu(GalleryText.Get("Filter options"),
                    Material.DropdownMenuGroup(GalleryText.Get("Material destinations"),
                        new Material3MenuGroupOptions(Color: Material3MenuGroupColor.Vibrant),
                        Material.SelectableDropdownMenuItem(all, all, options),
                        Material.SelectableDropdownMenuItem(recent, recent, options) with
                        { Slots = new(SelectedLeading: Material.Icon(Material3Symbol.Check, 20), Trailing: Material.Badge("3")) }), _ => { }),
                Material.Text(() => selected.Value ?? all));
        }),

        DatePickerSample(range: false),
        DatePickerSample(range: true),
        DatePickerDialogSample(),
        ClockStyleSample(),
        TimeEntryStyleSample(wheel: false),
        TimeEntryStyleSample(wheel: true),
        Demo(nameof(Material.ScrollField), Time, BindingDescription, () =>
        {
            var minutes = new Material3ScrollFieldState(60, 59);
            var hours = new Material3ScrollFieldState(24, 23);
            var hourItems = new Material3ScrollFieldItems(item =>
                Material.Text(() => item.Selected ? $"{item.Index:00} · {GalleryText.Get("Hours")}" : $"{item.Index:00}",
                    Material3TextStyle.TitleLarge));
            var interaction = new UiInteractionSource();
            return Dux.Column(new UiFlexOptions(Spacing: 12),
                Dux.Row(new UiFlexOptions(Spacing: 16),
                    Material.ScrollField(GalleryText.Get("Hours"), hourItems, hours,
                        new Material3ScrollFieldOptions(Width: 112, Wrap: false) { InteractionSource = interaction }),
                    Material.ScrollField(GalleryText.Get("Minutes"), minutes)),
                Material.Button(GalleryText.Get("Reset"), () => minutes.AnimateScrollToOption(0)));
        }),
        TimeDialogSample(vibrant: false),
        TimeDialogSample(vibrant: true),
        TimeDialogTitleSample(),
        TimeModeToggleSample(wheel: false),
        TimeModeToggleSample(wheel: true),
    ];

    private static UiWidget SheetHandle() => Dux.SizedBox(
        Dux.Center(Material.Text(GalleryText.Get("Drag handle"), Material3TextStyle.LabelMedium)),
        width: 108, height: 56);

    private sealed class IconArtworkPreview : UiControlWidget
    {
        private readonly SvgStore _store;
        private readonly UiWidget _content;

        internal IconArtworkPreview(SvgStore store, UiWidget content)
        {
            _store = store;
            _content = content;
            OwnChild("preview", content);
        }

        protected override UiVector2 MeasureContent(UiControlContext context)
            => context.MeasureConstrained(_content, context.LayoutConstraints);

        protected override void RenderControl(UiImmediateContext ui) => _content.Render(ui);
        protected override void OnDispose() => _store.Dispose();
    }

    private sealed class AutofillSavePreview : UiWidget
    {
        private readonly UiTextAutofillSaveSession _session;
        private readonly UiWidget _content;

        internal AutofillSavePreview(UiTextAutofillSaveSession session, UiWidget content)
        {
            (_session, _content) = (session, content);
            OwnChild("content", content);
        }

        protected override IUiView Build(UiBuildContext context) => context.Child("content", () => _content);
        protected override void OnDispose() => _session.Dispose();
    }

    private static MaterialWidgetExample Demo(string name, string group, string description, Func<UiWidget> create,
        [CallerArgumentExpression(nameof(create))] string expression = "")
        => new(name, group, description, () => GallerySample.Create(create, Imports, expression: expression,
            previewHost: static preview => new GalleryMaterialPreview(preview)));

    private static MaterialWidgetExample FromSnippet(string name, string group, string description, Func<UiWidget> create, string snippet)
        => new(name, group, description, () => WithSource(create(), GallerySample.InlineCode(Imports + "\n\n" + snippet)));

    private static MaterialWidgetExample CustomCarouselScrollSample() => new("Carousel in a custom viewport", Surfaces,
        "Compare free scrolling and card snapping with the same release speed.", () =>
        {
            var showYaml = new UiState<bool>(false);
            var sample = GallerySample.Create<UiWidget>(() =>
            {
                var absorbSpeed = new UiState<bool>(false);
                var layout = new UiFlexOptions(Spacing: 8, MainAxisSize: UiMainAxisSize.Min);
                UiWidget Section(string label, bool snap)
                {
                    var selected = new UiState<int>(1);
                    UiWidget[] cards =
                    [
                        Material.Card(GalleryText.Get("Lake panorama"), Material.Text(GalleryText.Get("Morning"))),
                        Material.ElevatedCard(GalleryText.Get("Forest"), Material.Text(GalleryText.Get("Afternoon"))),
                        Material.OutlinedCard(GalleryText.Get("Garden path"), Material.Text(GalleryText.Get("Evening"))),
                    ];
                    var carousel = snap
                        ? Material.HorizontalCenteredHeroCarousel(label, selected.Binding, cards, width: 370, height: 144, itemSpacing: 8)
                        : Material.HorizontalUncontainedCarousel(label, selected.Binding, cards, itemWidth: 220, width: 370, height: 144, itemSpacing: 8);
                    var panel = new DemoHorizontalScroll(GalleryText.Get("Custom viewport"), carousel,
                        Material.ElevatedCard(GalleryText.Get("Harbor"), Material.Text(GalleryText.Get("Recent activity"))), absorbSpeed.Binding);
                    return Dux.Column(layout, Material.Text(label, Material3TextStyle.TitleSmall), panel,
                        Material.Text(() => GalleryText.Format("Outer scroll: {0:0} px", panel.Offset)),
                        Material.Text(() => GalleryText.Format("Offered: {0:0} px · Consumed: {1:0} px", panel.Offered, panel.Consumed)),
                        Material.Text(() => GalleryText.Format("Release speed: {0:0} px/s · Remaining speed: {1:0} px/s", panel.ReleaseSpeed, panel.RemainingSpeed)));
                }
                return Dux.Column(layout, Material.Switch(GalleryText.Get("Let the outer viewport consume release speed"), absorbSpeed.Binding),
                    Section(GalleryText.Get("Free scrolling"), snap: false), Section(GalleryText.Get("Snap to cards"), snap: true));
            },
                setup: Imports + "\nusing Duxel.Samples;\n\nvar showYaml = new UiState<bool>(false);",
                declarations: "// DemoHorizontalScroll.cs\n" + GalleryPageSource.ReadRaw("DemoHorizontalScroll"),
                layout: preview => Dux.Column(new UiFlexOptions(Spacing: 8, MainAxisSize: UiMainAxisSize.Min),
                    Material.Switch(GalleryText.Get("Show YAML source"), showYaml.Binding), preview),
                previewHost: static preview => new GalleryMaterialPreview(preview),
                labels: GalleryText.CodeViewLabels() with { AccessibleName = GalleryText.Get("Example source") });
            var csharp = sample.Source;
            return sample.BindSource(() => showYaml.Value, yaml => yaml
                ? GallerySample.LocalizeYaml(GalleryPageSource.ReadAsset("CustomCarouselViewport.duxel"))
                : csharp);
        }) { IsWidget = false, ApiText = "UiHorizontalScrollViewport.Begin · IUiNestedScrollConnection · DemoScroll.HorizontalViewport · Material.HorizontalUncontainedCarousel · Material.HorizontalCenteredHeroCarousel" };

    private static MaterialWidgetExample CustomVerticalScrollSample() => new("App bar in a custom vertical viewport", Navigation,
        "Scroll the activity list, then watch the custom viewport bring the next card into view. Toggle the switch to stop the release speed at the custom viewport.", () =>
        {
            var showYaml = new UiState<bool>(false);
            var sample = GallerySample.Create<UiWidget>(() =>
            {
                var absorbSpeed = new UiState<bool>(false);
                var inner = Material.ScrollableAppBars(Material.TopAppBar(GalleryText.Get("Recent activity")),
                    Dux.SizedBox(Material.Card(GalleryText.Get("Downloads"), Material.Text(GalleryText.Get("Available offline"))), height: 136),
                    Material3AppBarScrollMode.Pinned, height: 176, motion: Material3AppBarMotion.None, allowMouseContentDrag: true);
                var panel = new DemoVerticalScroll(GalleryText.Get("Custom vertical viewport"), inner,
                    Material.ElevatedCard(GalleryText.Get("Harbor"), Material.Text(GalleryText.Get("Older activity"))), absorbSpeed.Binding);
                return Dux.Column(new UiFlexOptions(Spacing: 8, MainAxisSize: UiMainAxisSize.Min),
                    Material.Switch(GalleryText.Get("Let the outer viewport consume release speed"), absorbSpeed.Binding), panel,
                    Material.Text(() => GalleryText.Format("Outer scroll: {0:0} px", panel.Offset)));
            },
                setup: Imports + "\nusing Duxel.Samples;\n\nvar showYaml = new UiState<bool>(false);",
                declarations: "// DemoVerticalScroll.cs\n" + GalleryPageSource.ReadRaw("DemoVerticalScroll"),
                layout: preview => Dux.Column(new UiFlexOptions(Spacing: 8, MainAxisSize: UiMainAxisSize.Min),
                    Material.Switch(GalleryText.Get("Show YAML source"), showYaml.Binding), preview),
                previewHost: static preview => new GalleryMaterialPreview(preview),
                labels: GalleryText.CodeViewLabels() with { AccessibleName = GalleryText.Get("Example source") });
            var csharp = sample.Source;
            return sample.BindSource(() => showYaml.Value, yaml => yaml
                ? GallerySample.LocalizeYaml(GalleryPageSource.ReadAsset("CustomVerticalViewport.duxel"))
                : csharp);
        }) { IsWidget = false, ApiText = "UiVerticalScrollViewport.Begin · IUiNestedScrollConnection · DemoScroll.VerticalViewport · Material.ScrollableAppBars" };

    private static MaterialWidgetExample VirtualCarouselSample() => new("Virtual carousel scroll", Surfaces,
        "Swipe the first carousel to scroll the list or grid. The count shows how many items the viewport has created.",
        () => GallerySample.Create<UiWidget>(() =>
        {
            UiWidget Tile(int row, int column)
            {
                if (row != 0 || column != 0)
                    return Material.OutlinedCard(GalleryText.Format("Virtual card {0:N0}", column + 1),
                        Material.Text(GalleryText.Get("Recent activity")));

                var selected = new UiState<int>(1);
                return Material.HorizontalUncontainedCarousel(GalleryText.Get("Photo collection"), selected.Binding,
                [
                    Material.Card(GalleryText.Get("Lake panorama"), Material.Text(GalleryText.Get("Morning"))),
                    Material.ElevatedCard(GalleryText.Get("Forest"), Material.Text(GalleryText.Get("Afternoon"))),
                    Material.OutlinedCard(GalleryText.Get("Garden path"), Material.Text(GalleryText.Get("Evening"))),
                ], itemWidth: 185, width: 270, height: 128, itemSpacing: 8);
            }

            var source = new CarouselTileSource(Tile);
            var list = Dux.VirtualList(source, 1_000_000,
                new UiVirtualListOptions(ItemExtent: 280, Width: 410, Height: 152) { Axis = UiScrollAxis.Horizontal });
            var grid = Dux.VirtualGrid(source, 4, 1_000_000,
                new UiVirtualGridOptions(RowHeight: 142, ColumnWidth: 280, Width: 410, Height: 196));
            return Dux.Wrap(new UiWrapOptions(Spacing: 16, RunSpacing: 12),
                Dux.Column(new UiFlexOptions(Spacing: 6, MainAxisSize: UiMainAxisSize.Min),
                    Material.Text(GalleryText.Get("Horizontal virtual list")), list,
                    Material.Text(() => GalleryText.Format("Scroll: {0:0.0} px · Realized items: {1}", list.Offset, list.RealizedCount))),
                Dux.Column(new UiFlexOptions(Spacing: 6, MainAxisSize: UiMainAxisSize.Min),
                    Material.Text(GalleryText.Get("Virtual grid")), grid,
                    Material.Text(() => GalleryText.Format("Scroll: {0:0.0} px · Realized items: {1}", grid.Offset.X, grid.RealizedCount))));
        }, "using System;\n" + Imports, declarations: """
            sealed class CarouselTileSource(Func<int, int, UiWidget> create) : IUiVirtualListSource, IUiVirtualGridSource
            {
                public string GetKey(int index) => GetKey(0, index);
                public string GetKey(int row, int column) => FormattableString.Invariant($"{row}:{column}");
                public UiWidget Create(int index) => create(0, index);
                public UiWidget Create(int row, int column) => create(row, column);
                public void Bind(UiWidget widget, int index) { }
                public void Bind(UiWidget widget, int row, int column) { }
            }
            """, previewHost: static preview => new GalleryMaterialPreview(preview)))
        { IsWidget = false, ApiText = "Material.HorizontalUncontainedCarousel · Dux.VirtualList · Dux.VirtualGrid" };

    private sealed class CarouselTileSource(Func<int, int, UiWidget> create) : IUiVirtualListSource, IUiVirtualGridSource
    {
        public string GetKey(int index) => GetKey(0, index);
        public string GetKey(int row, int column) => FormattableString.Invariant($"{row}:{column}");
        public UiWidget Create(int index) => create(0, index);
        public UiWidget Create(int row, int column) => create(row, column);
        public void Bind(UiWidget widget, int index) { }
        public void Bind(UiWidget widget, int row, int column) { }
    }

    private static GallerySample<UiWidget> WithSource(UiWidget preview, UiCodeView code)
        => new(preview, code, new GalleryMaterialPreview(preview));

    private static MaterialWidgetExample DatePickerSample(bool range)
    {
        var name = range ? nameof(Material.DateRangePicker) : nameof(Material.DatePicker);
        return new(name, Time, DateDescription, () =>
        {
            var (culture, options, setup) = DatePickerSampleSetup();
            if (range)
            {
                var state = new Material3DateRangePickerState(culture: culture);
                return GallerySample.Create(() => Material.DateRangePicker(GalleryText.Get("Date range"), state, options),
                    setup + "\nvar state = new Material3DateRangePickerState(culture: culture);",
                    previewHost: static preview => new GalleryMaterialPreview(preview));
            }
            else
            {
                var state = new Material3DatePickerState(culture: culture);
                return GallerySample.Create(() => Material.DatePicker(GalleryText.Get("Date selection"), state, options),
                    setup + "\nvar state = new Material3DatePickerState(culture: culture);",
                    previewHost: static preview => new GalleryMaterialPreview(preview));
            }
        });
    }

    private static MaterialWidgetExample DatePickerDialogSample()
        => new(nameof(Material.DatePickerDialog), Time, OverlayDescription, () =>
        {
            var (culture, options, setup) = DatePickerSampleSetup();
            return GallerySample.Create<UiWidget>(() =>
            {
                var open = new UiState<bool>(false);
                var selected = new Material3DatePickerState(culture: culture);
                return Dux.Column(new UiFlexOptions(Spacing: 8), Material.Button(GalleryText.Get("Open a dialog"), () => open.Value = true),
                    Material.DatePickerDialog(GalleryText.Get("Date selection"), open.Binding,
                        Material.DatePicker(GalleryText.Get("Date selection"), selected, options),
                        Material.TextButton(GalleryText.Get("Apply"), () =>
                        {
                            if (selected.SelectedDate.HasValue) open.Value = false;
                        }),
                        Material.TextButton(GalleryText.Get("Cancel"), () => open.Value = false)));
            }, setup, previewHost: static preview => new GalleryMaterialPreview(preview));
        });

    private static (System.Globalization.CultureInfo Culture, Material3DatePickerOptions Options, string Source) DatePickerSampleSetup()
    {
        var calendar = GalleryCalendarCulture.Create("gallery");
        var labels = DatePickerSampleLabels();
        var calendarLabels = GalleryCalendarCulture.CalendarLabels;
        var options = new Material3DatePickerOptions(Labels: labels.Value, CalendarLabels: calendarLabels);
        var source = Imports + "\n\nvar calendar = " + GalleryCalendarCulture.SystemSource(calendar, "gallery") + ";\n"
            + "var culture = calendar.Culture;\n" + labels.Source + "\n"
            + "var options = new Material3DatePickerOptions(Labels: labels, CalendarLabels: "
            + GalleryCalendarCulture.CalendarLabelsSource(calendarLabels) + ");";
        return (calendar.Culture, options, source);
    }

    private static GalleryValue<Material3DatePickerLabels> DatePickerSampleLabels()
        => GallerySample.Define("labels", () => new Material3DatePickerLabels(
        InputTitle: GalleryText.Get("Select date"), StartDate: GalleryText.Get("Start date"), EndDate: GalleryText.Get("End date"),
        NoSelection: GalleryText.Get("Selected date"), ShowCalendar: GalleryText.Get("Switch to calendar input"),
        ShowTextInput: GalleryText.Get("Switch to text input"), InvalidDate: GalleryText.Get("Enter a valid date."),
        OutsideYearRange: GalleryText.Get("The date is outside the allowed years."), DateNotAllowed: GalleryText.Get("This date is unavailable."),
        InvalidRange: GalleryText.Get("The end date must be on or after the start date."))
        {
            RangeInputTitle = GalleryText.Get("Enter dates"),
            InputFormatHint = GalleryText.Get("Expected format: {0}."),
            YearRangeHint = GalleryText.Get("Allowed years: {0}–{1}."),
            UnavailableDateHint = GalleryText.Get("Date: {0}."),
            NoInputHeadline = GalleryText.Get("Entered date"),
            SelectedDate = GalleryText.Get("Current selection"), EnteredDate = GalleryText.Get("Entered date"),
            NoDateSelected = GalleryText.Get("None"), NoDateEntered = GalleryText.Get("None"),
            InRange = GalleryText.Get("In range"),
            ShowYears = GalleryText.Get("Switch to year selection"), ShowDays = GalleryText.Get("Switch to day selection"),
            YearSelection = GalleryText.Get("Year selection"), NavigateToYear = GalleryText.Get("Navigate to year {0}"),
            DisplayedYear = GalleryText.Get("Displayed year"),
            RangeMonths = GalleryText.Get("Calendar months"), PreviousRangeMonth = GalleryText.Get("Scroll to show the previous month"),
            NextRangeMonth = GalleryText.Get("Scroll to show the next month")
        });

    private static MaterialWidgetExample SizedButtonSample(string name, Func<string, Action, Material3ButtonOptions, UiWidget> factory)
        => FromSnippet(name, Actions, "Compare the five button sizes. Hold a button to see its corners change.", () =>
        {
            var pressed = new UiState<string>("");
            var sharedPress = new UiInteractionSource();
            UiWidget Example(Material3ButtonSize size, string name, Material3ButtonShapes? shapes = null, UiInteractionSource? source = null)
            {
                var caption = GalleryText.Get(name);
                return factory(caption, () => pressed.Value = caption,
                    new(size, LeadingIcon: Material3Symbol.Check, TrailingIcon: Material3Symbol.More)
                    { Shapes = shapes, InteractionSource = source });
            }
            var cut = new Material3ButtonShapes(Rest: new(TopStart: new(Radius: 22), BottomEnd: new(Radius: 22)),
                Pressed: new(TopStart: new(Radius: 6), BottomEnd: new(Radius: 6)))
            { RestKind = Material3ButtonCornerKind.Cut, PressedKind = Material3ButtonCornerKind.Cut };
            var outline = new Material3ButtonShapes
            {
                RestOutline = Material3SurfacePolygon.FromVertices([new(0, .30f), new(.14f, 0), new(1, 0),
                    new(1, .70f), new(.86f, 1), new(0, 1)]),
                PressedOutline = Material3SurfacePolygon.FromVertices([new(0, 0), new(1, 0), new(1, .55f),
                    new(.80f, 1), new(0, 1)])
            };
            var styled = GalleryText.Get("Custom button style");
            var custom = factory(styled, () => pressed.Value = styled, new(Material3ButtonSize.Medium, LeadingIcon: Material3Symbol.Check)
            {
                Content = Dux.Row(new UiFlexOptions(Spacing: 8), Material.Text(styled), Material.Badge("3")),
                Colors = new(Container: new UiColor(34, 83, 73), Content: new UiColor(235, 255, 244)),
                Border = new(2, new UiColor(126, 218, 185)),
                ContentPadding = new(16, 8, 24, 8),
            });
            return Material.RippleTheme(Dux.Column(new UiFlexOptions(Spacing: 16),
                Dux.Wrap(new(Spacing: 12, RunSpacing: 12),
                    Example(Material3ButtonSize.ExtraSmall, "Extra small"), Example(Material3ButtonSize.Small, "Small"),
                    Example(Material3ButtonSize.Medium, "Medium"), Example(Material3ButtonSize.Large, "Large"),
                    Example(Material3ButtonSize.ExtraLarge, "Extra large"),
                    Example(Material3ButtonSize.Medium, "Square corners", new(Material3ButtonShapePreset.Square), sharedPress),
                    Example(Material3ButtonSize.Medium, "Cut corners", cut, sharedPress),
                    Example(Material3ButtonSize.Medium, "Custom button outline", outline)),
                Material.Text(GalleryText.Get("Hold the square or cut-corner button to see both respond.")),
                Material.Text(GalleryText.Get("Use Tab to see the focus ring follow the custom outline.")),
                custom,
                Material.Text(() => pressed.Value)), new(Focus: Material3RippleFocus.InsetRing));
        }, $$"""
        var pressed = new UiState<string>("");
        var sharedPress = new UiInteractionSource();
        UiWidget Example(Material3ButtonSize size, string caption, Material3ButtonShapes? shapes = null, UiInteractionSource? source = null) =>
            Material.{{name}}(caption, () => pressed.Value = caption,
                new Material3ButtonOptions(size, LeadingIcon: Material3Symbol.Check, TrailingIcon: Material3Symbol.More)
                { Shapes = shapes, InteractionSource = source });
        var cut = new Material3ButtonShapes(Rest: new(TopStart: new(Radius: 22), BottomEnd: new(Radius: 22)),
            Pressed: new(TopStart: new(Radius: 6), BottomEnd: new(Radius: 6)))
        { RestKind = Material3ButtonCornerKind.Cut, PressedKind = Material3ButtonCornerKind.Cut };
        var outline = new Material3ButtonShapes
        {
            RestOutline = Material3SurfacePolygon.FromVertices([new(0, .30f), new(.14f, 0), new(1, 0),
                new(1, .70f), new(.86f, 1), new(0, 1)]),
            PressedOutline = Material3SurfacePolygon.FromVertices([new(0, 0), new(1, 0), new(1, .55f),
                new(.80f, 1), new(0, 1)])
        };
        var styled = GalleryText.Get("Custom button style");
        var custom = Material.{{name}}(styled, () => pressed.Value = styled,
            new Material3ButtonOptions(Material3ButtonSize.Medium, LeadingIcon: Material3Symbol.Check)
            {
                Content = Dux.Row(new UiFlexOptions(Spacing: 8), Material.Text(styled), Material.Badge("3")),
                Colors = new(Container: new UiColor(34, 83, 73), Content: new UiColor(235, 255, 244)),
                Border = new(2, new UiColor(126, 218, 185)),
                ContentPadding = new(16, 8, 24, 8),
            });
        var example = Material.RippleTheme(Dux.Column(new UiFlexOptions(Spacing: 16),
            Dux.Wrap(new(Spacing: 12, RunSpacing: 12),
                Example(Material3ButtonSize.ExtraSmall, GalleryText.Get("Extra small")),
                Example(Material3ButtonSize.Small, GalleryText.Get("Small")),
                Example(Material3ButtonSize.Medium, GalleryText.Get("Medium")),
                Example(Material3ButtonSize.Large, GalleryText.Get("Large")),
                Example(Material3ButtonSize.ExtraLarge, GalleryText.Get("Extra large")),
                Example(Material3ButtonSize.Medium, GalleryText.Get("Square corners"),
                    new Material3ButtonShapes(Material3ButtonShapePreset.Square), sharedPress),
                Example(Material3ButtonSize.Medium, GalleryText.Get("Cut corners"), cut, sharedPress),
                Example(Material3ButtonSize.Medium, GalleryText.Get("Custom button outline"), outline)),
            Material.Text(GalleryText.Get("Hold the square or cut-corner button to see both respond.")),
            Material.Text(GalleryText.Get("Use Tab to see the focus ring follow the custom outline.")),
            custom,
            Material.Text(() => pressed.Value)), new(Focus: Material3RippleFocus.InsetRing));
        """) with { ApiText = $"Material.{name} · Material3ButtonOptions · Material3ButtonSize · Material3ButtonShapes · Material3SurfacePolygon · Material3ButtonCornerKind · UiInteractionSource · Material3ButtonColors · Material3SurfaceBorder · UiEdgeInsets" };

    private static MaterialWidgetExample ChipActionSample(string name, Func<string, Action, Material3ChipOptions, UiWidget> factory)
        => FromSnippet(name, Actions, ClickDescription, () =>
        {
            var status = new UiState<string>("");
            return Dux.Column(new UiFlexOptions(Spacing: 8),
                factory(GalleryText.Get("Apply"), () => status.Value = GalleryText.Get("Changes saved"),
                    new() { LeadingIcon = Material.Icon(Material3Symbol.Add, 18) }),
                factory(GalleryText.Get("Apply"), static () => { }, new(Enabled: false)
                    { LeadingIcon = Material.Icon(Material3Symbol.Add, 18) }),
                Material.Text(() => status.Value));
        }, $$"""
        var status = new UiState<string>("");
        var example = Dux.Column(new UiFlexOptions(Spacing: 8),
            Material.{{name}}(GalleryText.Get("Apply"), () => status.Value = GalleryText.Get("Changes saved"),
                new() { LeadingIcon = Material.Icon(Material3Symbol.Add, 18) }),
            Material.{{name}}(GalleryText.Get("Apply"), static () => { }, new(Enabled: false)
                { LeadingIcon = Material.Icon(Material3Symbol.Add, 18) }),
            Material.Text(() => status.Value));
        """) with { ApiText = $"Material.{name} · Material3ChipOptions" };

    private static MaterialWidgetExample ChipSelectionSample(string name,
        Func<string, UiBinding<bool>, Material3ChipOptions, UiWidget> factory, bool avatar = false)
        => FromSnippet(name, Actions, BindingDescription, () =>
        {
            var selected = new UiState<bool>(false);
            return Dux.Column(new UiFlexOptions(Spacing: 8),
                factory(GalleryText.Get("Downloaded only"), selected.Binding, new()
                {
                    Avatar = avatar ? Dux.SizedBox(Material.Badge("AD"), width: 24, height: 24) : null,
                    ShowSelectionIcon = !avatar,
                    Shapes = new(),
                    TrailingIcon = Material.Icon(Material3Symbol.More, 18),
                    TrailingIconVisible = selected.Binding,
                }), Material.Text(() => selected.Value ? "true" : "false"));
        }, $$"""
        var selected = new UiState<bool>(false);
        var chip = Material.{{name}}(GalleryText.Get("Downloaded only"), selected.Binding, new()
        {
            Avatar = {{(avatar ? "Dux.SizedBox(Material.Badge(\"AD\"), width: 24, height: 24)" : "null")}},
            ShowSelectionIcon = {{(avatar ? "false" : "true")}},
            Shapes = new(),
            TrailingIcon = Material.Icon(Material3Symbol.More, 18),
            TrailingIconVisible = selected.Binding,
        });
        var example = Dux.Column(new UiFlexOptions(Spacing: 8), chip, Material.Text(() => selected.Value ? "true" : "false"));
        """) with { ApiText = $"Material.{name} · Material3ChipOptions · Material3ChipShapes" };

    private static MaterialWidgetExample IconActionSample(string name, Func<string, Material3Symbol, Action, UiWidget> factory)
        => ActionSample(name, (label, onClick) => factory(label, Material3Symbol.Add, onClick), "Material3Symbol.Add, ");

    private static MaterialWidgetExample ExtendedFabSample(string name, Func<string, Action, UiWidget> textOnly,
        Func<string, Action, Material3FabOptions, UiWidget> expandable)
        => FromSnippet(name, Actions, "Use Tab to move between the text-only and expandable buttons.", () =>
        {
            var expanded = new UiState<bool>(true);
            var status = new UiState<string>("");
            return Dux.Column(new UiFlexOptions(Spacing: 16),
                Material.Switch(GalleryText.Get("Show FAB label"), expanded.Binding),
                textOnly(GalleryText.Get("Apply"), () => status.Value = GalleryText.Get("Changes saved")),
                expandable(GalleryText.Get("More options"), () => status.Value = GalleryText.Get("More options"),
                    new Material3FabOptions(Symbol: Material3Symbol.More, Expanded: expanded.Binding)),
                Material.Text(() => status.Value));
        }, $$"""
        var expanded = new UiState<bool>(true);
        var status = new UiState<string>("");
        var example = Dux.Column(new UiFlexOptions(Spacing: 16),
            Material.Switch(GalleryText.Get("Show FAB label"), expanded.Binding),
            Material.{{name}}(GalleryText.Get("Apply"), () => status.Value = GalleryText.Get("Changes saved")),
            Material.{{name}}(GalleryText.Get("More options"), () => status.Value = GalleryText.Get("More options"),
                new Material3FabOptions(Symbol: Material3Symbol.More, Expanded: expanded.Binding)),
            Material.Text(() => status.Value));
        """) with { ApiText = $"Material.{name} · Material3FabOptions · UiBinding<bool>" };

    private static MaterialWidgetExample ActionSample(string name, Func<string, Action, UiWidget> factory, string icon)
        => FromSnippet(name, Actions, ClickDescription, () =>
        {
            var status = new UiState<string>("");
            return Dux.Column(new UiFlexOptions(Spacing: 8),
                factory(GalleryText.Get("Apply"), () => status.Value = GalleryText.Get("Changes saved")), Material.Text(() => status.Value));
        }, $$"""
        var status = new UiState<string>("");
        var control = Material.{{name}}(GalleryText.Get("Apply"), {{icon}}() => status.Value = GalleryText.Get("Changes saved"));
        var example = Dux.Column(new UiFlexOptions(Spacing: 8), control, Material.Text(() => status.Value));
        """);

    private static MaterialWidgetExample ExpressiveIconActionSample(string name,
        Func<string, Material3Symbol, Action, Material3IconButtonOptions, UiWidget> factory)
        => ExpressiveIconSample(name, false, (label, options, _, status) =>
            factory(label, Material3Symbol.Add, () => status.Value = label, options));

    private static MaterialWidgetExample IconToggleSample(string name,
        Func<string, Material3Symbol, UiBinding<bool>, Material3IconButtonOptions, UiWidget> factory)
        => ExpressiveIconSample(name, true, (label, options, state, _) =>
            factory(label, Material3Symbol.Add, state.Binding, options with { CheckedSymbol = Material3Symbol.Check }));

    private static MaterialWidgetExample ExpressiveIconSample(string name, bool isToggle,
        Func<string, Material3IconButtonOptions, UiState<bool>, UiState<string>, UiWidget> factory)
        => FromSnippet(name, Actions, "Compare icon sizes and widths. Hold a button to see its shape change.", () =>
        {
            var state = new UiState<bool>(false);
            var status = new UiState<string>("");
            UiWidget Create(string key, Material3IconButtonOptions options) =>
                factory(GalleryText.Get(key), options, state, status);
            var outlines = new Material3IconButtonShapes
            { RestOutline = new(6), PressedOutline = new(5, -72), CheckedOutline = new(4, 0) };

            return Dux.Column(new UiFlexOptions(Spacing: 12),
                Dux.Wrap(new UiWrapOptions(Spacing: 12, RunSpacing: 8),
                    Create("Extra small", new(Material3ButtonSize.ExtraSmall) { MinimumTargetSize = 56 }),
                    Create("Small", new(Material3ButtonSize.Small) { AnimateShape = false, Vibrant = false }),
                    Create("Medium", new(Material3ButtonSize.Medium)),
                    Create("Large", new(Material3ButtonSize.Large)),
                    Create("Extra large", new(Material3ButtonSize.ExtraLarge))),
                Dux.Wrap(new UiWrapOptions(Spacing: 12, RunSpacing: 8),
                    Create("Narrow icon button", new(Width: Material3IconButtonWidth.Narrow)),
                    Material.RippleTheme(Create("Wide", new(Width: Material3IconButtonWidth.Wide)),
                        new(Focus: Material3RippleFocus.InsetRing, PressOpacity: .14f)),
                    Create("Square corners", new() { Shapes = new(Material3ButtonShapePreset.Square) }),
                    Create("Custom button outline", new(Material3ButtonSize.Medium) { Shapes = outlines }),
                    Create("Unavailable", new() { Enabled = false })),
                isToggle ? Material.Text(() => state.Value ? GalleryText.Get("Selected") : GalleryText.Get("Not selected"))
                    : Material.Text(() => status.Value));
        }, $$"""
        {{(isToggle ? "var state = new UiState<bool>(false);" : "var status = new UiState<string>(\"\");")}}
        UiWidget Create(string label, Material3IconButtonOptions options) =>
            Material.{{name}}(label, Material3Symbol.Add, {{(isToggle
                ? "state.Binding, options with { CheckedSymbol = Material3Symbol.Check }"
                : "() => status.Value = label, options")}});
        var outlines = new Material3IconButtonShapes
        { RestOutline = new(6), PressedOutline = new(5, -72), CheckedOutline = new(4, 0) };

        var example = Dux.Column(new UiFlexOptions(Spacing: 12),
            Dux.Wrap(new UiWrapOptions(Spacing: 12, RunSpacing: 8),
                Create(GalleryText.Get("Extra small"), new(Material3ButtonSize.ExtraSmall) { MinimumTargetSize = 56 }),
                Create(GalleryText.Get("Small"), new(Material3ButtonSize.Small) { AnimateShape = false, Vibrant = false }),
                Create(GalleryText.Get("Medium"), new(Material3ButtonSize.Medium)),
                Create(GalleryText.Get("Large"), new(Material3ButtonSize.Large)),
                Create(GalleryText.Get("Extra large"), new(Material3ButtonSize.ExtraLarge))),
            Dux.Wrap(new UiWrapOptions(Spacing: 12, RunSpacing: 8),
                Create(GalleryText.Get("Narrow icon button"), new(Width: Material3IconButtonWidth.Narrow)),
                Material.RippleTheme(Create(GalleryText.Get("Wide"), new(Width: Material3IconButtonWidth.Wide)),
                    new(Focus: Material3RippleFocus.InsetRing, PressOpacity: .14f)),
                Create(GalleryText.Get("Square corners"), new() { Shapes = new(Material3ButtonShapePreset.Square) }),
                Create(GalleryText.Get("Custom button outline"), new(Material3ButtonSize.Medium) { Shapes = outlines }),
                Create(GalleryText.Get("Unavailable"), new() { Enabled = false })),
            Material.Text(() => {{(isToggle ? "state.Value ? GalleryText.Get(\"Selected\") : GalleryText.Get(\"Not selected\")" : "status.Value")}}));
        """) with { ApiText = $"Material.{name} · Material.RippleTheme · Material3IconButtonOptions · Material3IconButtonWidth · Material3IconButtonShapes · Material3SurfacePolygon · Material3IconButtonColors · UiInteractionSource" };

    private static MaterialWidgetExample SizedToggleSample(string name,
        Func<string, UiBinding<bool>, Material3ButtonOptions, UiWidget> factory)
        => FromSnippet(name, Actions, BindingDescription, () =>
        {
            var selected = new UiState<bool>(false);
            return Dux.Wrap(new(Spacing: 12, RunSpacing: 12),
                factory(GalleryText.Get("Extra small"), selected.Binding, new(Material3ButtonSize.ExtraSmall)),
                factory(GalleryText.Get("Small"), selected.Binding, new(Material3ButtonSize.Small, Material3Symbol.Check)
                {
                    PrecisionPointerSizing = true,
                }),
                factory(GalleryText.Get("Medium"), selected.Binding, new(Material3ButtonSize.Medium, Material3Symbol.Check)),
                factory(GalleryText.Get("Large"), selected.Binding, new(Material3ButtonSize.Large)),
                factory(GalleryText.Get("Extra large"), selected.Binding, new(Material3ButtonSize.ExtraLarge)));
        }, $$"""
        var selected = new UiState<bool>(false);
        var example = Dux.Wrap(new(Spacing: 12, RunSpacing: 12),
            Material.{{name}}(GalleryText.Get("Extra small"), selected.Binding, new(Material3ButtonSize.ExtraSmall)),
            Material.{{name}}(GalleryText.Get("Small"), selected.Binding, new(Material3ButtonSize.Small, Material3Symbol.Check)
            {
                PrecisionPointerSizing = true,
            }),
            Material.{{name}}(GalleryText.Get("Medium"), selected.Binding, new(Material3ButtonSize.Medium, Material3Symbol.Check)),
            Material.{{name}}(GalleryText.Get("Large"), selected.Binding, new(Material3ButtonSize.Large)),
            Material.{{name}}(GalleryText.Get("Extra large"), selected.Binding, new(Material3ButtonSize.ExtraLarge)));
        """) with { ApiText = $"Material.{name} · Material3ButtonOptions · UiBinding<bool>" };

    private static MaterialWidgetExample ToggleSample(string name, Func<string, UiBinding<bool>, UiWidget> factory, string group = Input,
        string icon = "") => FromSnippet(name, group, BindingDescription, () =>
        {
            var value = new UiState<bool>(false);
            return Dux.Column(new UiFlexOptions(Spacing: 8), factory(GalleryText.Get("Notifications"), value.Binding),
                Material.Text(() => value.Value ? "true" : "false"));
        }, $$"""
        var value = new UiState<bool>(false);
        var control = Material.{{name}}(GalleryText.Get("Notifications"), {{icon}}value.Binding);
        var example = Dux.Column(new UiFlexOptions(Spacing: 8), control, Material.Text(() => value.Value ? "true" : "false"));
        """);

    private static MaterialWidgetExample SliderSample()
        => FromSnippet(nameof(Material.Slider), Input, BindingDescription, () =>
        {
            var value = new Material3SliderState(.35f, steps: 19);
            var confirmed = new UiState<float>(value.Value);
            var slider = Material.Slider(value, GalleryText.Get("Match threshold"), Material3ValueLabel.OnInteraction,
                onValueChangeFinished: () => confirmed.Value = value.Value);
            var centered = Material.RippleTheme(Material.Slider(value, GalleryText.Get("Centered track"),
                appearance: new Material3SliderAppearance(TrackThickness: 12, CenteredTrack: true),
                onValueChangeFinished: () => confirmed.Value = value.Value),
                new(Focus: Material3RippleFocus.InsetRing));
            var legacy = Material.Slider(value, GalleryText.Get("Legacy track"),
                appearance: new Material3SliderAppearance { TrackStyle = Material3SliderTrackStyle.Legacy },
                onValueChangeFinished: () => confirmed.Value = value.Value);
            return Dux.Column(new UiFlexOptions(Spacing: 8), slider, centered, legacy,
                Material.Text(() => GalleryText.Format("Confirmed value · {0:P0}", confirmed.Value)));
        }, """
        var value = new Material3SliderState(.35f, steps: 19);
        var confirmed = new UiState<float>(value.Value);
        var slider = Material.Slider(value, GalleryText.Get("Match threshold"), Material3ValueLabel.OnInteraction,
            onValueChangeFinished: () => confirmed.Value = value.Value);
        var centered = Material.RippleTheme(Material.Slider(value, GalleryText.Get("Centered track"),
            appearance: new Material3SliderAppearance(TrackThickness: 12, CenteredTrack: true),
            onValueChangeFinished: () => confirmed.Value = value.Value),
            new(Focus: Material3RippleFocus.InsetRing));
        var legacy = Material.Slider(value, GalleryText.Get("Legacy track"),
            appearance: new Material3SliderAppearance { TrackStyle = Material3SliderTrackStyle.Legacy },
            onValueChangeFinished: () => confirmed.Value = value.Value);
        var example = Dux.Column(new UiFlexOptions(Spacing: 8), slider, centered, legacy,
            Material.Text(() => GalleryText.Format("Confirmed value · {0:P0}", confirmed.Value)));
        """);

    private static MaterialWidgetExample FieldSample(string name,
        Func<string, UiBinding<string>, Material3TextFieldOptions, string, string, UiWidget?, UiBinding<bool>?, UiWidget> factory,
        bool masked = false)
    {
        var label = masked ? "Masked input" : "Search filters";
        var hint = masked ? "Enter an access code" : "Enter a file name";
        var supporting = masked ? "The last character you type is visible briefly." : "Typed letters are stored in uppercase.";
        var prefix = masked ? "Code" : "Name";
        var suffix = masked ? null : "Contains";
        var clearLabel = masked ? "Clear access code" : "Clear search";
        var referenceUsesMultipleLines = name == nameof(Material.OutlinedTextField);
        const string referenceValue = "AB12345678\r\nCD98765432\rEF12";
        var referenceGradient = referenceUsesMultipleLines ? Material3AutofillGradientKind.Sweep : Material3AutofillGradientKind.Radial;
        var referenceRadius = referenceUsesMultipleLines ? (float?)null : 92;
        var layoutSource = masked ? """

        var touchHelp = Material.Text(GalleryText.Get("Right-click an input or press Shift+F10 to open its editing menu.") + "\n" +
            GalleryText.Get("Tap the cursor handle and choose Autofill to insert the demo value. The highlight stays until the value changes."));
        var example = Dux.Column(new UiFlexOptions(Spacing: 8), controls, fields, inputFocusStatus,
            Material.Switch(GalleryText.Get("Show access code"), show.Binding), touchHelp);
        """ : $$"""

        var reference = new UiState<string>({{GallerySample.String(referenceValue)}});
        var formatted = Material.{{name}}(GalleryText.Get("Reference code"), reference.Binding,
            new Material3TextFieldOptions({{(referenceUsesMultipleLines ? "LineLimits: new(MinLines: 2, MaxLines: 3), " : "")}}DisplayGrouping: new(GroupSize: 4, Separator: "-"), ToolbarLabels: toolbarLabels, AutofillHint: "demo.reference",
                AutofillHighlightGradient: new(new(255, 215, 93, 88), new(157, 216, 175, 77), new(105, 196, 242, 88),
                    Kind: Material3AutofillGradientKind.{{referenceGradient}}{{(referenceRadius.HasValue ? ", Radius: " + GallerySample.Number(referenceRadius) : "")}}))
            {
                ContentPadding = new(Start: 28, Top: 16, End: 16, Bottom: 12),
                TextStyle = new Material3TextFieldTextStyle { Brush = new(stops: [new(new(196, 80, 145)), new(new(77, 148, 219))]) },
                Corners = new(TopStart: new(Radius: 20), TopEnd: new(Radius: 6), BottomStart: new(Radius: 20)),
                CutCorners = {{(referenceUsesMultipleLines ? "true" : "false")}},
                DisplayStyling = static display => display.Length >= 4
                    ? [new(0, 4, new(Weight: UiTextWeight.Bold) { Decoration = UiTextDecoration.Underline })] : [],
                DisplayParagraphStyling = static display => [new(0, display.Length, new(UiParagraphAlignment.Center, 28))],
            }, width: 320,
            placeholder: GalleryText.Get("Enter a reference code"), supportingText: GalleryText.Get("The display, clipboard, and screen reader include hyphens. The saved code stays the same."),
            trailingContent: Material.IconButton(GalleryText.Get("Clear"), Material3Symbol.Close, () => reference.Value = ""));
        var notes = new UiState<string>("");
        var notesScroll = new UiTextScrollState();
        var notesWrapping = Material.ParagraphWrapping(new(Material3LineBreakPreset.Paragraph, Locale: "en-GB"), Material3Hyphens.Auto);
        var multiline = Material.{{name}}(GalleryText.Get("Notes"), notes.Binding,
            new Material3TextFieldOptions(LineLimits: new(MinLines: 2, MaxLines: 4), ToolbarLabels: toolbarLabels, AutofillHint: "demo.reference",
                AutofillHighlightBrush: new([
                    new(Color: new(72, 103, 195, 42)),
                    new(Gradient: new(StartX: 30, StartY: 8, EndX: 95, EndY: 34, TileMode: UiGradientTileMode.Mirror,
                        Stops: [new(new(255, 215, 93, 88), 0), new(new(230, 130, 220, 88), .32f),
                            new(new(157, 216, 175, 88), .32f), new(new(105, 196, 242, 88), .76f), new(new(102, 145, 244, 88), 1)]),
                        BlendMode: UiBrushBlendMode.Multiply)]))
            {
                ScrollState = notesScroll,
                DisplayParagraphStyling = display => [new(0, display.Length, new()
                {
                    Wrapping = notesWrapping,
                    TextDirection = UiTextParagraphDirection.Content,
                })],
            }, width: 320,
            placeholder: GalleryText.Get("Enter a few lines of notes"),
            supportingText: GalleryText.Get("The input grows up to four lines, then scrolls."),
            trailingContent: Material.IconButton(GalleryText.Get("Clear"), Material3Symbol.Close, () => notes.Value = ""));
        var checkerValue = new UiState<string>("");
        var checker = Material.{{name}}(GalleryText.Get("Checker highlight"), checkerValue.Binding,
            new Material3TextFieldOptions(LabelPosition: Material3TextFieldLabelPosition.None,
                ToolbarLabels: toolbarLabels, AutofillHint: "demo.reference",
                AutofillHighlightBrush: new(Checker: new(new(255, 215, 93, 80), new(105, 196, 242, 100),
                    CellSize: 20, RotationDegrees: 15, OffsetX: 4)))
                {
                    PlaceholderContent = Material.Text(GalleryText.Get("Checker highlight"), Material3TextStyle.BodyMedium),
                    PrefixContent = Material.Badge("ID"),
                    SupportingContent = Material.TextButton(GalleryText.Get("Clear"), () => checkerValue.Value = ""),
                },
            width: 320, placeholder: GalleryText.Get("Checker highlight"));
        var touchHelp = Material.Text(GalleryText.Get("Right-click an input or press Shift+F10 to open its editing menu.") + "\n" +
            GalleryText.Get("Tap the cursor handle and choose Autofill to insert the demo value. The highlight stays until the value changes."));
        var noteNavigation = Dux.Row(new UiFlexOptions(Spacing: 8),
            Material.TextButton(GalleryText.Get("Scroll to start"), () => notesScroll.ScrollTo(0)),
            Material.TextButton(GalleryText.Get("Scroll to end"), () => notesScroll.ScrollTo(notesScroll.MaximumOffset)));
        var example = Dux.Column(new UiFlexOptions(Spacing: 12), controls, fields, inputFocusStatus, touchHelp, formatted, multiline, noteNavigation, checker);
        """;
        return FromSnippet(name, Input, "Compare standard and tonal inputs. Try the error and disabled states.", () =>
        {
            var value = new UiState<string>(masked ? "DEMO\r\n1234" : "");
            var invalid = new UiState<bool>(false);
            var enabled = new UiState<bool>(true);
            var inputInteractions = new UiInteractionSource();
            var controls = Dux.Wrap(new UiWrapOptions(Spacing: 12, RunSpacing: 8),
                Material.Switch(GalleryText.Get("Enable inputs"), enabled.Binding),
                Material.Switch(GalleryText.Get("Show validation error"), invalid.Binding));
            var show = masked ? new UiState<bool>(false) : null;
            var toolbarLabels = new Material3TextToolbarLabels(GalleryText.Get("Text editing"), GalleryText.Get("Cut"),
                GalleryText.Get("Copy"), GalleryText.Get("Paste"), GalleryText.Get("Select all"), GalleryText.Get("Autofill"))
                { TextActions = GalleryText.Get("Text actions") };
            var options = new Material3TextFieldOptions(Prefix: GalleryText.Get(prefix),
                Suffix: suffix is null ? null : GalleryText.Get(suffix), LeadingIcon: Material3Symbol.Menu, AlwaysMinimized: masked,
                ObfuscationMode: masked ? UiTextObfuscationMode.RevealLastTyped : UiTextObfuscationMode.System,
                InputRules: masked ? null : new(LetterCase: UiTextInputCase.Uppercase), InvalidState: invalid.Binding,
                ToolbarLabels: toolbarLabels, AutofillHint: masked ? "demo.access-code" : null)
                { EnabledState = enabled.Binding, InteractionSource = inputInteractions };
            var clear = Material.IconButton(GalleryText.Get(clearLabel), Material3Symbol.Close, () => value.Value = "");
            var labelProgress = new UiState<float>(0);
            var fieldLabel = Dux.Row(new UiFlexOptions(Spacing: 4, CrossAxisAlignment: UiCrossAxisAlignment.Center),
                Material.Icon(Material3Symbol.Edit, size: 12), Material.Text(GalleryText.Get(label)),
                Dux.SizedBox(Material.LinearProgressIndicator(() => labelProgress.Value), width: 34));
            var field = factory(GalleryText.Get(label), value.Binding,
                options with { LabelContent = fieldLabel, LabelMinimizedProgress = labelProgress.Binding },
                GalleryText.Get(hint), GalleryText.Get(supporting), clear, show?.Binding);
            var textLayout = new UiTextInputLayoutState();
            var visualLines = new UiState<int>(0);
            var tonal = factory(GalleryText.Get("Tonal input"), value.Binding,
                options with
                {
                    ColorStyle = Material3TextFieldColorStyle.Tonal, LabelPosition = Material3TextFieldLabelPosition.Inside,
                    AndroidLastTypedReveal = masked,
                    InteractionSource = null, TextStyle = new(FontSize: 20, LineHeight: 28, LetterSpacing: .5f)
                    {
                        TextGeometricTransform = new(1.35f, -.25f)
                    },
                    TextLayoutState = textLayout, OnTextLayout = () => visualLines.Value = textLayout.Result?.Lines.Count ?? 0,
                },
                GalleryText.Get(hint), GalleryText.Get(supporting),
                Material.IconButton(GalleryText.Get("Clear tonal input"), Material3Symbol.Close, () => value.Value = ""), show?.Binding);
            var fields = Dux.Wrap(new UiWrapOptions(Spacing: 12, RunSpacing: 8), field, tonal);
            var inputFocusStatus = Material.Text(() => GalleryText.Get((inputInteractions.Active & UiInteraction.Focus) != 0
                ? "Input has focus" : "Input is unfocused") + $" · {GalleryText.Get("Visual lines")}: {visualLines.Value}");
            var selectionStatus = Material.Text(() => ProcessedSelection.Value);
            if (show is not null)
                return Dux.Column(new UiFlexOptions(Spacing: 8), controls, fields, inputFocusStatus,
                    Material.Switch(GalleryText.Get("Show access code"), show.Binding),
                    Material.Text(GalleryText.Get("Paste one character in the tonal input to try Android-style brief reveal.")),
                    selectionStatus,
                    Material.Text(GalleryText.Get("Right-click an input or press Shift+F10 to open its editing menu.") + "\n" +
            GalleryText.Get("Tap the cursor handle and choose Autofill to insert the demo value. The highlight stays until the value changes.")));
            var reference = new UiState<string>(referenceValue);
            var formatted = factory(GalleryText.Get("Reference code"), reference.Binding,
                new Material3TextFieldOptions(LineLimits: referenceUsesMultipleLines ? new(MinLines: 2, MaxLines: 3) : null,
                    DisplayGrouping: new(GroupSize: 4, Separator: "-"), ToolbarLabels: toolbarLabels, AutofillHint: "demo.reference",
                    AutofillHighlightGradient: new(new(255, 215, 93, 88), new(157, 216, 175, 77), new(105, 196, 242, 88),
                        Kind: referenceGradient, Radius: referenceRadius))
                {
                    ContentPadding = new(Start: 28, Top: 16, End: 16, Bottom: 12),
                    TextStyle = new Material3TextFieldTextStyle { Brush = new(stops: [new(new(196, 80, 145)), new(new(77, 148, 219))]) },
                    Corners = new(TopStart: new(Radius: 20), TopEnd: new(Radius: 6), BottomStart: new(Radius: 20)),
                    CutCorners = referenceUsesMultipleLines,
                    DisplayStyling = static display => display.Length >= 4
                        ? [new(0, 4, new(Weight: UiTextWeight.Bold) { Decoration = UiTextDecoration.Underline })] : [],
                    DisplayParagraphStyling = static display => [new(0, display.Length, new(UiParagraphAlignment.Center, 28))],
                },
                GalleryText.Get("Enter a reference code"), GalleryText.Get("The display, clipboard, and screen reader include hyphens. The saved code stays the same."),
                Material.IconButton(GalleryText.Get("Clear"), Material3Symbol.Close, () => reference.Value = ""), null);
            var notes = new UiState<string>(DemoTextClassification.Example);
            var notesScroll = new UiTextScrollState();
            var notesWrapping = Material.ParagraphWrapping(new(Material3LineBreakPreset.Paragraph, Locale: "en-GB"), Material3Hyphens.Auto);
            var multiline = factory(GalleryText.Get("Notes"), notes.Binding,
                new Material3TextFieldOptions(LineLimits: new(MinLines: 2, MaxLines: 4), ToolbarLabels: toolbarLabels, AutofillHint: "demo.reference",
                    AutofillHighlightBrush: new([
                        new(Color: new(72, 103, 195, 42)),
                        new(Gradient: new(StartX: 30, StartY: 8, EndX: 95, EndY: 34, TileMode: UiGradientTileMode.Mirror,
                            Stops: [new(new(255, 215, 93, 88), 0), new(new(230, 130, 220, 88), .32f),
                                new(new(157, 216, 175, 88), .32f), new(new(105, 196, 242, 88), .76f), new(new(102, 145, 244, 88), 1)]),
                            BlendMode: UiBrushBlendMode.Multiply)]))
                {
                    ScrollState = notesScroll,
                    DisplayParagraphStyling = display => [new(0, display.Length, new()
                    {
                        Wrapping = notesWrapping,
                        TextDirection = UiTextParagraphDirection.Content,
                    })],
                },
                GalleryText.Get("Enter a few lines of notes"),
                GalleryText.Get("Double-click North or select North Square and open the editing menu."),
                Material.IconButton(GalleryText.Get("Clear"), Material3Symbol.Close, () => notes.Value = ""), null);
            var checkerValue = new UiState<string>("");
            var checker = factory(GalleryText.Get("Checker highlight"), checkerValue.Binding,
                new(LabelPosition: Material3TextFieldLabelPosition.None, ToolbarLabels: toolbarLabels, AutofillHint: "demo.reference",
                    AutofillHighlightBrush: new(Checker: new(new(255, 215, 93, 80), new(105, 196, 242, 100),
                        CellSize: 20, RotationDegrees: 15, OffsetX: 4)))
                    {
                        PlaceholderContent = Material.Text(GalleryText.Get("Checker highlight"), Material3TextStyle.BodyMedium),
                        PrefixContent = Material.Badge("ID"),
                        SupportingContent = Material.TextButton(GalleryText.Get("Clear"), () => checkerValue.Value = ""),
                    },
                GalleryText.Get("Checker highlight"), "", null, null);
            var touchHelp = Material.Text(GalleryText.Get("Right-click an input or press Shift+F10 to open its editing menu.") + "\n" +
            GalleryText.Get("Tap the cursor handle and choose Autofill to insert the demo value. The highlight stays until the value changes."));
            var noteNavigation = Dux.Row(new UiFlexOptions(Spacing: 8),
                Material.TextButton(GalleryText.Get("Scroll to start"), () => notesScroll.ScrollTo(0)),
                Material.TextButton(GalleryText.Get("Scroll to end"), () => notesScroll.ScrollTo(notesScroll.MaximumOffset)));
            return Dux.Column(new UiFlexOptions(Spacing: 12), controls, fields, inputFocusStatus, touchHelp, formatted, selectionStatus, multiline, noteNavigation, checker);
        }, $$"""
        var value = new UiState<string>({{GallerySample.String(masked ? "DEMO\r\n1234" : "")}});
        var invalid = new UiState<bool>(false);
        var enabled = new UiState<bool>(true);
        var inputInteractions = new UiInteractionSource();
        var controls = Dux.Wrap(new UiWrapOptions(Spacing: 12, RunSpacing: 8),
            Material.Switch(GalleryText.Get("Enable inputs"), enabled.Binding),
            Material.Switch(GalleryText.Get("Show validation error"), invalid.Binding));
        var toolbarLabels = new Material3TextToolbarLabels(GalleryText.Get("Text editing"), GalleryText.Get("Cut"),
            GalleryText.Get("Copy"), GalleryText.Get("Paste"), GalleryText.Get("Select all"), GalleryText.Get("Autofill"));
        {{(masked ? "var show = new UiState<bool>(false);\n" : "")}}var options = new Material3TextFieldOptions(Prefix: GalleryText.Get("{{prefix}}"),
            {{(suffix is null ? "" : "Suffix: GalleryText.Get(\"" + suffix + "\"), ")}}LeadingIcon: Material3Symbol.Menu{{(masked ? ", AlwaysMinimized: true,\n    ObfuscationMode: UiTextObfuscationMode.RevealLastTyped" : ",\n    InputRules: new(LetterCase: UiTextInputCase.Uppercase)")}},
            InvalidState: invalid.Binding, ToolbarLabels: toolbarLabels{{(masked ? ", AutofillHint: \"demo.access-code\"" : "")}})
            { EnabledState = enabled.Binding, InteractionSource = inputInteractions };
        var clear = Material.IconButton(GalleryText.Get("{{clearLabel}}"), Material3Symbol.Close, () => value.Value = "");
        var labelProgress = new UiState<float>(0);
        var fieldLabel = Dux.Row(new UiFlexOptions(Spacing: 4, CrossAxisAlignment: UiCrossAxisAlignment.Center),
            Material.Icon(Material3Symbol.Edit, size: 12), Material.Text(GalleryText.Get("{{label}}")),
            Dux.SizedBox(Material.LinearProgressIndicator(() => labelProgress.Value), width: 34));
        var field = Material.{{name}}(GalleryText.Get("{{label}}"), value.Binding,
            options with { LabelContent = fieldLabel, LabelMinimizedProgress = labelProgress.Binding }, width: 320,
            placeholder: GalleryText.Get("{{hint}}"), supportingText: GalleryText.Get("{{supporting}}"), trailingContent: clear{{(masked ? ", showText: show.Binding" : "")}});
        var textLayout = new UiTextInputLayoutState();
        var visualLines = new UiState<int>(0);
        var tonal = Material.{{name}}(GalleryText.Get("Tonal input"), value.Binding,
            options with
            {
                ColorStyle = Material3TextFieldColorStyle.Tonal, LabelPosition = Material3TextFieldLabelPosition.Inside,{{(masked ? "\n                AndroidLastTypedReveal = true," : "")}}
                InteractionSource = null, TextStyle = new(FontSize: 20, LineHeight: 28, LetterSpacing: .5f)
                {
                    TextGeometricTransform = new(1.35f, -.25f)
                },
                TextLayoutState = textLayout, OnTextLayout = () => visualLines.Value = textLayout.Result?.Lines.Count ?? 0,
            }, width: 320,
            placeholder: GalleryText.Get("{{hint}}"), supportingText: GalleryText.Get("{{supporting}}"),
            trailingContent: Material.IconButton(GalleryText.Get("Clear tonal input"), Material3Symbol.Close, () => value.Value = ""){{(masked ? ", showText: show.Binding" : "")}});
        var fields = Dux.Wrap(new UiWrapOptions(Spacing: 12, RunSpacing: 8), field, tonal);
        var inputFocusStatus = Material.Text(() => GalleryText.Get((inputInteractions.Active & UiInteraction.Focus) != 0
            ? "Input has focus" : "Input is unfocused") + $" · {GalleryText.Get("Visual lines")}: {visualLines.Value}");
        """ + layoutSource);
    }

    private static MaterialWidgetExample TabRowSample(string name,
        Func<string, Material3TabItem[], UiBinding<string?>, UiWidget> create, bool scroll = false, string? appearanceSource = null)
        => FromSnippet(name, Navigation, NavigationDescription, () =>
        {
            var selected = new UiState<string?>("all");
            Material3TabItem[] items =
            [
                new("all", GalleryText.Get("All files"))
                {
                    Content = Dux.Row(new(Spacing: 4, CrossAxisAlignment: UiCrossAxisAlignment.Center),
                        Material.Text(GalleryText.Get("All files")), Material.Badge("2"))
                },
                new("recent", GalleryText.Get("Recent activity"), Material3Symbol.More, LeadingIcon: true)
                {
                    TextContent = Material.Text(GalleryText.Get("Recent activity"))
                },
                new("downloads", GalleryText.Get("Downloaded only"), Enabled: false),
                new("notifications", GalleryText.Get("Notifications"), IconOnly: true)
                {
                    IconContent = Material.BadgedBox(Material.Icon(Material3Symbol.Check), Material.Badge("99+"))
                }
            ];
            var tabs = create(GalleryText.Get("Material destinations"), items, selected.Binding);
            return Dux.Column(new UiFlexOptions(Spacing: 8), Dux.SizedBox(tabs, width: scroll ? 288 : 460),
                Material.Text(() => Array.Find(items, item => item.Value == selected.Value)?.Label ?? ""));
        }, $$"""
        var selected = new UiState<string?>("all");
        Material3TabItem[] items =
        [
            new("all", GalleryText.Get("All files"))
            {
                Content = Dux.Row(new(Spacing: 4, CrossAxisAlignment: UiCrossAxisAlignment.Center),
                    Material.Text(GalleryText.Get("All files")), Material.Badge("2"))
            },
            new("recent", GalleryText.Get("Recent activity"), Material3Symbol.More, LeadingIcon: true)
            {
                TextContent = Material.Text(GalleryText.Get("Recent activity"))
            },
            new("downloads", GalleryText.Get("Downloaded only"), Enabled: false),
            new("notifications", GalleryText.Get("Notifications"), IconOnly: true)
            {
                IconContent = Material.BadgedBox(Material.Icon(Material3Symbol.Check), Material.Badge("99+"))
            }
        ];
        var tabs = Material.{{name}}(GalleryText.Get("Material destinations"), items, selected.Binding{{(appearanceSource is null ? "" : ", " + appearanceSource)}}{{(scroll ? ", GalleryText.Get(\"Previous tabs\"), GalleryText.Get(\"Next tabs\")" : "")}});
        var example = Dux.Column(new UiFlexOptions(Spacing: 8), Dux.SizedBox(tabs, width: {{(scroll ? 288 : 460)}}),
            Material.Text(() => Array.Find(items, item => item.Value == selected.Value)?.Label ?? ""));
        """) with { ApiText = $"Material.{name} · Material3TabItem" + (appearanceSource is null ? "" : " · Material3TabRowAppearance") };

    private static MaterialWidgetExample NavigationBarSurfaceSample()
        => FromSnippet(nameof(Material.NavigationBar), Navigation, "Compare the standard surface with custom colors and window insets.", () =>
        {
            var selected = new UiState<string?>("all");
            Material3NavigationItem[] items =
            [
                new("all", GalleryText.Get("All files"), Material3Symbol.Menu),
                new("recent", GalleryText.Get("Recent activity"), Material3Symbol.More)
            ];
            var label = GalleryText.Get("Material destinations");
            var surface = new Material3NavigationBarOptions(new(220, 235, 232), new(25, 77, 65),
                WindowInsets: new(12, 0, 12, 14));
            return Dux.Column(new UiFlexOptions(Spacing: 8), Material.NavigationBar(label, selected.Binding, items),
                Material.NavigationBar(Material.Text(label), surface));
        }, """
        var selected = new UiState<string?>("all");
        Material3NavigationItem[] items =
        [
            new("all", GalleryText.Get("All files"), Material3Symbol.Menu),
            new("recent", GalleryText.Get("Recent activity"), Material3Symbol.More)
        ];
        var label = GalleryText.Get("Material destinations");
        var surface = new Material3NavigationBarOptions(new(220, 235, 232), new(25, 77, 65),
            WindowInsets: new(12, 0, 12, 14));
        var example = Dux.Column(new UiFlexOptions(Spacing: 8), Material.NavigationBar(label, selected.Binding, items),
            Material.NavigationBar(Material.Text(label), surface));
        """) with { ApiText = "Material.NavigationBar · Material3NavigationBarOptions · Material3NavigationItem" };

    private static MaterialWidgetExample ShortNavigationBarSurfaceSample()
        => FromSnippet(nameof(Material.ShortNavigationBar), Navigation, "Compare the standard surface with custom colors and window insets.", () =>
        {
            var selected = new UiState<string?>("all");
            Material3NavigationItem[] items =
            [
                new("all", GalleryText.Get("All files"), Material3Symbol.Menu),
                new("recent", GalleryText.Get("Recent activity"), Material3Symbol.More)
            ];
            var label = GalleryText.Get("Material destinations");
            var surface = new Material3ShortNavigationBarOptions(new(220, 235, 232), new(25, 77, 65),
                WindowInsets: new(12, 0, 12, 14));
            UiWidget DirectItem(Material3NavigationItem item) => Material.ShortNavigationBarItem(item.Label,
                new(() => selected.Value == item.Value, value => { if (value) selected.Value = item.Value; }),
                () => selected.Value = item.Value, Material.Icon(item.Symbol),
                options: new(IconPosition: Material3NavigationIconPosition.Start));
            return Dux.Column(new UiFlexOptions(Spacing: 8), Material.ShortNavigationBar(label, selected.Binding, items),
                Material.ShortNavigationBar(label, selected.Binding, items, surface,
                    arrangement: Material3ShortNavigationBarArrangement.Centered),
                Material.ShortNavigationBar(Array.ConvertAll(items, DirectItem), surface,
                    arrangement: Material3ShortNavigationBarArrangement.Centered, label: label));
        }, """
        var selected = new UiState<string?>("all");
        Material3NavigationItem[] items =
        [
            new("all", GalleryText.Get("All files"), Material3Symbol.Menu),
            new("recent", GalleryText.Get("Recent activity"), Material3Symbol.More)
        ];
        var label = GalleryText.Get("Material destinations");
        var surface = new Material3ShortNavigationBarOptions(new(220, 235, 232), new(25, 77, 65),
            WindowInsets: new(12, 0, 12, 14));
        UiWidget DirectItem(Material3NavigationItem item) => Material.ShortNavigationBarItem(item.Label,
            new(() => selected.Value == item.Value, value => { if (value) selected.Value = item.Value; }),
            () => selected.Value = item.Value, Material.Icon(item.Symbol),
            options: new(IconPosition: Material3NavigationIconPosition.Start));
        var example = Dux.Column(new UiFlexOptions(Spacing: 8), Material.ShortNavigationBar(label, selected.Binding, items),
            Material.ShortNavigationBar(label, selected.Binding, items, surface,
                arrangement: Material3ShortNavigationBarArrangement.Centered),
            Material.ShortNavigationBar(Array.ConvertAll(items, DirectItem), surface,
                arrangement: Material3ShortNavigationBarArrangement.Centered, label: label));
        """) with { ApiText = "Material.ShortNavigationBar · Material.ShortNavigationBarItem · Material3ShortNavigationBarOptions · Material3ShortNavigationBarArrangement" };

    private static MaterialWidgetExample NavigationRailSurfaceSample()
        => FromSnippet(nameof(Material.NavigationRail), Navigation, "Use a rail header for an action separate from destination selection.", () =>
        {
            var selected = new UiState<string?>("all");
            var status = new UiState<string>("");
            Material3NavigationItem[] items =
            [
                new("all", GalleryText.Get("All files"), Material3Symbol.Menu),
                new("recent", GalleryText.Get("Recent activity"), Material3Symbol.More)
            ];
            var header = Material.IconButton(GalleryText.Get("Add"), Material3Symbol.Add,
                () => status.Value = GalleryText.Get("Added"));
            var rail = Material.NavigationRail(GalleryText.Get("Material destinations"), selected.Binding, items,
                new Material3NavigationRailOptions(WindowInsets: new(8, 4, 8, 10), Header: header));
            return Dux.Row(new UiFlexOptions(Spacing: 12), Dux.SizedBox(rail, height: 236), Material.Text(() => status.Value));
        }, """
        var selected = new UiState<string?>("all");
        var status = new UiState<string>("");
        Material3NavigationItem[] items =
        [
            new("all", GalleryText.Get("All files"), Material3Symbol.Menu),
            new("recent", GalleryText.Get("Recent activity"), Material3Symbol.More)
        ];
        var header = Material.IconButton(GalleryText.Get("Add"), Material3Symbol.Add,
            () => status.Value = GalleryText.Get("Added"));
        var rail = Material.NavigationRail(GalleryText.Get("Material destinations"), selected.Binding, items,
            new Material3NavigationRailOptions(WindowInsets: new(8, 4, 8, 10), Header: header));
        var example = Dux.Row(new UiFlexOptions(Spacing: 12), Dux.SizedBox(rail, height: 236), Material.Text(() => status.Value));
        """) with { ApiText = "Material.NavigationRail · Material3NavigationRailOptions · Material3NavigationItem" };

    private static MaterialWidgetExample DestinationSample(string name, Func<string, UiBinding<int>, string[], UiWidget> factory,
        string group = Navigation, bool scroll = false)
        => FromSnippet(name, group, NavigationDescription, () =>
        {
            var selected = new UiState<int>(0);
            string[] options = [GalleryText.Get("All files"), GalleryText.Get("Downloaded only"), GalleryText.Get("Recent activity")];
            var control = factory(GalleryText.Get("Material destinations"), selected.Binding, options);
            return Dux.Column(new UiFlexOptions(Spacing: 8), scroll ? Dux.SizedBox(control, width: 210) : control,
                Material.Text(() => options[selected.Value]));
        }, $$"""
        var selected = new UiState<int>(0);
        string[] options = [GalleryText.Get("All files"), GalleryText.Get("Downloaded only"), GalleryText.Get("Recent activity")];
        var control = Material.{{name}}(GalleryText.Get("Material destinations"), selected.Binding, options{{(scroll ? ", GalleryText.Get(\"Previous tabs\"), GalleryText.Get(\"Next tabs\")" : "")}});
        var example = Dux.Column(new UiFlexOptions(Spacing: 8), {{(scroll ? "Dux.SizedBox(control, width: 210)" : "control")}}, Material.Text(() => options[selected.Value]));
        """);

    private static MaterialWidgetExample SearchAppBarScrollSample(string name)
        => Demo(name, Input, "Scroll the results to move the search bar. Use the switch to keep the bar in place.", () =>
        {
            var query = new UiState<string>("");
            var canScroll = new UiState<bool>(true);
            var position = new UiState<float>(0);
            var offset = new UiState<float>(0);
            var options = new Material3SearchBarScrollOptions(ScrollOffset: offset.Binding,
                ContentPosition: position.Binding, CanScroll: canScroll.Binding);
            var bar = Material.AppBarWithSearch(GalleryText.Get("Search filters"), query.Binding);
            var results = Dux.Column(new UiFlexOptions(Spacing: 4), Enumerable.Range(1, 24)
                .Select(index => Material.ListItem(GalleryText.Format("Folder {0}", index), GalleryText.Get("Recent activity"))).ToArray());
            UiWidget preview;
            if (name == nameof(Material.ScrollableSearchAppBar))
                preview = Material.ScrollableSearchAppBar(bar, results, options, height: 280, allowMouseContentDrag: true);
            else
            {
                var behavior = new Material3SearchBarScrollBehavior(options, reverseLayout: name == nameof(Material.SearchAppBarScrollView));
                preview = Dux.Column(new UiFlexOptions(Spacing: 0), Material.ConnectSearchAppBar(bar, behavior),
                    Material.SearchAppBarScrollView(results, behavior, height: 208, allowMouseContentDrag: true));
            }
            return Dux.SizedBox(Dux.Column(new UiFlexOptions(Spacing: 8),
                Material.Switch(GalleryText.Get("Move app bars when the list scrolls"), canScroll.Binding),
                Material.Text(() => GalleryText.Format("Search bar: {0:0} DIP · List: {1:0} DIP", offset.Value, position.Value)),
                preview), width: 424);
        }) with { IsWidget = false, ApiText = $"Material.{name} · Material3SearchBarScrollOptions · Material3SearchBarScrollBehavior" };

    private static MaterialWidgetExample ExternalAppBarSample(string name, bool includeTop, bool includeBottom)
    {
        const string top = """Material.ConnectTopAppBar(Material.MediumTopAppBar(GalleryText.Get("Recent activity")), behavior),""";
        const string bottom = """, Material.ConnectBottomAppBar(Material.BottomAppBar(Material.Text(GalleryText.Get("All files"))), behavior)""";
        return FromSnippet(name, Navigation, "Scroll the list to move the app bars attached to it.", () =>
        {
            var behavior = new Material3AppBarScrollBehavior(Material3AppBarScrollMode.EnterAlways);
            var children = new List<UiWidget>(3);
            if (includeTop)
                children.Add(Material.ConnectTopAppBar(Material.MediumTopAppBar(GalleryText.Get("Recent activity")), behavior));
            var rows = Enumerable.Range(1, 10)
                .Select(index => Material.ListItem($"{GalleryText.Get("Recent activity")} {index}", GalleryText.Get("All files"))).ToArray();
            children.Add(Material.AppBarScrollView(Dux.Column(new UiFlexOptions(), rows), behavior, height: 168,
                allowMouseContentDrag: true));
            if (includeBottom)
                children.Add(Material.ConnectBottomAppBar(Material.BottomAppBar(Material.Text(GalleryText.Get("All files"))), behavior));
            return Dux.Column(new UiFlexOptions(), children.ToArray());
        }, $$"""
        var behavior = new Material3AppBarScrollBehavior(Material3AppBarScrollMode.EnterAlways);
        var rows = Enumerable.Range(1, 10)
            .Select(index => Material.ListItem($"{GalleryText.Get("Recent activity")} {index}", GalleryText.Get("All files"))).ToArray();
        var example = Dux.Column(new UiFlexOptions(),
            {{(includeTop ? top : "")}}
            Material.AppBarScrollView(Dux.Column(new UiFlexOptions(), rows), behavior, height: 168,
                allowMouseContentDrag: true){{(includeBottom ? bottom : "")}});
        """) with { IsWidget = false, ApiText = $"Material.{name} · Material3AppBarScrollBehavior · UiScrollView.NestedScrollConnection" };
    }

    private static MaterialWidgetExample TopBarSample(string name, Func<string, UiWidget, UiWidget, UiWidget> create, bool subtitle = false)
        => FromSnippet(name, Navigation, ClickDescription, () =>
        {
            var state = new UiState<string>("");
            var navigation = Material.IconButton(GalleryText.Get("Open navigation"), Material3Symbol.Menu,
                () => state.Value = GalleryText.Get("Open navigation"));
            var actions = Material.TextButton(GalleryText.Get("Apply"), () => state.Value = GalleryText.Get("Changes saved"));
            return Dux.Column(new UiFlexOptions(Spacing: 8), create(GalleryText.Get("Material destinations"), navigation, actions),
                Material.Text(() => state.Value));
        }, $$"""
        var state = new UiState<string>("");
        var navigation = Material.IconButton(GalleryText.Get("Open navigation"), Material3Symbol.Menu,
            () => state.Value = GalleryText.Get("Open navigation"));
        var actions = Material.TextButton(GalleryText.Get("Apply"), () => state.Value = GalleryText.Get("Changes saved"));
        var bar = Material.{{name}}(GalleryText.Get("Material destinations"), {{(subtitle ? "GalleryText.Get(\"Recent activity\"), " : "")}}navigation, actions);
        var example = Dux.Column(new UiFlexOptions(Spacing: 8), bar, Material.Text(() => state.Value));
        """);

    private static MaterialWidgetExample ConfiguredDestinationSample(string name, string container,
        Func<string, UiBinding<string?>, Material3NavigationItem[], bool, UiWidget> create)
        => FromSnippet(name, Navigation, "Select a destination to reveal its label and move the icon.", () =>
        {
            var selected = new UiState<string?>("all");
            const int normalSize = 18;
            const int selectedSize = 36;
            Material3NavigationItem[] items =
            [
                new("all", GalleryText.Get("All files"), Material3Symbol.Menu, AlwaysShowLabel: false,
                    SelectedSymbol: Material3Symbol.Check),
                new("recent", GalleryText.Get("Recent activity"), Material3Symbol.More, AlwaysShowLabel: false)
                {
                    IconContent = Material.BadgedBox(Material.Icon(Material3Symbol.More, normalSize), Material.Badge("12")),
                    SelectedIconContent = Material.BadgedBox(Material.Icon(Material3Symbol.Check, selectedSize), Material.Badge("12")),
                    LabelContent = Dux.Row(new UiFlexOptions(Spacing: 4, MainAxisSize: UiMainAxisSize.Min, CrossAxisAlignment: UiCrossAxisAlignment.Center),
                        Material.Text(GalleryText.Get("Recent activity")), Material.Badge())
                },
                new("unavailable", GalleryText.Get("Downloaded only"), Material3Symbol.Add, Enabled: false)
            ];
            var label = GalleryText.Get("Material destinations");
            var direct = Array.ConvertAll(items, item =>
            {
                var binding = new UiBinding<bool>(() => selected.Value == item.Value,
                    value => { if (value) selected.Value = item.Value; });
                var options = new Material3NavigationItemOptions(AlwaysShowLabel: item.AlwaysShowLabel);
                void Select() => selected.Value = item.Value;
                return container == nameof(Material.NavigationRail)
                    ? Material.NavigationRailItem(item.Label, binding, Select, Material.Icon(item.Symbol), enabled: item.Enabled, options: options)
                    : Material.NavigationBarItem(item.Label, binding, Select, Material.Icon(item.Symbol), enabled: item.Enabled, options: options);
            });
            return Dux.Column(new UiFlexOptions(Spacing: 12), create(label, selected.Binding, items, false),
                container == nameof(Material.NavigationRail)
                    ? Material.NavigationRail(direct, label: label) : Material.NavigationBar(direct, label: label));
        }, $$"""
        var selected = new UiState<string?>("all");
        Material3NavigationItem[] items =
        [
            new("all", GalleryText.Get("All files"), Material3Symbol.Menu, AlwaysShowLabel: false,
                SelectedSymbol: Material3Symbol.Check),
            new("recent", GalleryText.Get("Recent activity"), Material3Symbol.More, AlwaysShowLabel: false)
            {
                IconContent = Material.BadgedBox(Material.Icon(Material3Symbol.More, 18), Material.Badge("12")),
                SelectedIconContent = Material.BadgedBox(Material.Icon(Material3Symbol.Check, 36), Material.Badge("12")),
                LabelContent = Dux.Row(new UiFlexOptions(Spacing: 4, MainAxisSize: UiMainAxisSize.Min, CrossAxisAlignment: UiCrossAxisAlignment.Center),
                    Material.Text(GalleryText.Get("Recent activity")), Material.Badge())
            },
            new("unavailable", GalleryText.Get("Downloaded only"), Material3Symbol.Add, Enabled: false)
        ];
        var label = GalleryText.Get("Material destinations");
        var direct = Array.ConvertAll(items, item =>
        {
            var binding = new UiBinding<bool>(() => selected.Value == item.Value,
                value => { if (value) selected.Value = item.Value; });
            return Material.{{name}}(item.Label, binding, () => selected.Value = item.Value, Material.Icon(item.Symbol),
                enabled: item.Enabled, options: new(AlwaysShowLabel: item.AlwaysShowLabel));
        });
        var example = Dux.Column(new UiFlexOptions(Spacing: 12),
            Material.{{container}}(label, selected.Binding, items), Material.{{container}}(direct, label: label));
        """) with { ApiText = $"Material.{name} · Material3NavigationItem · Material3NavigationItemOptions" };

    private static MaterialWidgetExample ShortDestinationSample()
        => FromSnippet(nameof(Material.ShortNavigationBarItem), Navigation, "Compare equal-width and centered items. The examples share the selection.", () =>
        {
            var selected = new UiState<string?>("all");
            var top = AdaptiveDestinations();
            var start = AdaptiveDestinations(Material3NavigationIconPosition.Start);
            var aboveLabel = GalleryText.Get("Icon above the label");
            var startLabel = GalleryText.Get("Icon before the label");
            var centeredLabel = GalleryText.Get("Centered destinations");
            return Dux.Column(new UiFlexOptions(Spacing: 8),
                Material.Text(aboveLabel), Material.ShortNavigationBar(aboveLabel, selected.Binding, top),
                Material.Text(startLabel), Material.ShortNavigationBar(startLabel, selected.Binding, start),
                Material.Text(centeredLabel), Material.ShortNavigationBar(centeredLabel, selected.Binding, AdaptiveDestinations(Material3NavigationIconPosition.Start),
                    arrangement: Material3ShortNavigationBarArrangement.Centered));
        }, """
        var selected = new UiState<string?>("all");
        Material3NavigationItem[] Items(Material3NavigationIconPosition? placement = null) =>
        [
            new("all", GalleryText.Get("All files"), Material3Symbol.Menu, IconPosition: placement),
            new("recent", GalleryText.Get("Recent activity"), Material3Symbol.More, IconPosition: placement)
            {
                IconContent = Material.Icon(Material3Symbol.More, 18),
                SelectedIconContent = Material.Icon(Material3Symbol.Check, 36)
            },
            new("unavailable", GalleryText.Get("Downloaded only"), Material3Symbol.Add, Enabled: false, IconPosition: placement)
        ];
        var aboveLabel = GalleryText.Get("Icon above the label");
        var startLabel = GalleryText.Get("Icon before the label");
        var centeredLabel = GalleryText.Get("Centered destinations");
        var example = Dux.Column(new UiFlexOptions(Spacing: 8),
            Material.Text(aboveLabel), Material.ShortNavigationBar(aboveLabel, selected.Binding, Items()),
            Material.Text(startLabel), Material.ShortNavigationBar(startLabel, selected.Binding, Items(Material3NavigationIconPosition.Start)),
            Material.Text(centeredLabel), Material.ShortNavigationBar(centeredLabel, selected.Binding, Items(Material3NavigationIconPosition.Start),
                arrangement: Material3ShortNavigationBarArrangement.Centered));
        """) with { ApiText = "Material.ShortNavigationBar · Material3NavigationItem · Material3NavigationIconPosition · Material3ShortNavigationBarArrangement" };

    private static MaterialWidgetExample WideDestinationSample()
        => FromSnippet(nameof(Material.WideNavigationRailItem), Navigation, "Expand the rail to move the icons next to their labels.", () =>
        {
            var expanded = new UiState<bool>(false);
            var selected = new UiState<string?>("all");
            var label = GalleryText.Get("Material destinations");
            return Dux.Column(new UiFlexOptions(Spacing: 8), Material.Switch(GalleryText.Get("Expand navigation rail"), expanded.Binding),
                Material.WideNavigationRail(DirectWideDestinations(selected, expanded), expanded.Binding,
                    new(ContentPadding: new(0, 8, 0, 0), Header: Material.Text(label)), label));
        }, """
        var expanded = new UiState<bool>(false);
        var selected = new UiState<string?>("all");
        var label = GalleryText.Get("Material destinations");
        UiWidget Item(string value, string text, Material3Symbol symbol, bool enabled = true) =>
            Material.WideNavigationRailItem(text, new(() => selected.Value == value,
                    active => { if (active) selected.Value = value; }), () => selected.Value = value,
                Material.Icon(symbol, size: value == "recent" ? 32 : 24), expanded.Binding, enabled: enabled,
                options: value switch
                {
                    "recent" => new() { IndicatorPadding = new(Collapsed: new(12, 5, 8, 9), Expanded: new(28, 11, 6, 5)) },
                    "unavailable" => new(IconOnly: true),
                    _ => null
                });
        var example = Dux.Column(new UiFlexOptions(Spacing: 8), Material.Switch(GalleryText.Get("Expand navigation rail"), expanded.Binding),
            Material.WideNavigationRail(
                [Item("all", GalleryText.Get("All files"), Material3Symbol.Menu),
                 Item("recent", GalleryText.Get("Recent activity"), Material3Symbol.More),
                 Item("unavailable", GalleryText.Get("Downloaded only"), Material3Symbol.Add, enabled: false)],
                expanded.Binding, new(ContentPadding: new(0, 8, 0, 0), Header: Material.Text(label)), label));
        """) with { ApiText = "Material.WideNavigationRail · Material.WideNavigationRailItem · Material3WideNavigationRailOptions" };

    private static MaterialWidgetExample ModalWideDestinationSample()
        => FromSnippet(nameof(Material.ModalWideNavigationRail), Navigation, "Drag inward from a window edge to preview Back. In the standalone rail, drag the panel toward its edge to close it.", () =>
        {
            var open = new UiState<bool>(false);
            var standalone = new UiState<bool>(false);
            var selected = new UiState<string?>("all");
            return Dux.Column(new UiFlexOptions(Spacing: 8),
                Dux.SizedBox(Material.ModalWideNavigationRail(GalleryText.Get("Material destinations"), open.Binding, selected.Binding,
                    AdaptiveDestinations(), allowMouseBackGesture: true, expandLabel: GalleryText.Get("Open navigation rail"), closeLabel: GalleryText.Get("Close")), height: 248),
                Material.Button(GalleryText.Get("Open standalone navigation rail"), () => standalone.Value = true),
                Material.ModalWideNavigationRail(GalleryText.Get("Material destinations"), standalone.Binding,
                    DirectWideDestinations(selected, standalone), new(ContentPadding: new(0, 8, 0, 0),
                        Header: Material.Text(GalleryText.Get("Navigation")), ExpandedHeaderTopPadding: 12),
                    allowMouseBackGesture: true, closeLabel: GalleryText.Get("Close"), hideOnCollapse: true));
        }, """
        var open = new UiState<bool>(false);
        var standalone = new UiState<bool>(false);
        var selected = new UiState<string?>("all");
        Material3NavigationItem[] Items() =>
        [
            new("all", GalleryText.Get("All files"), Material3Symbol.Menu),
            new("recent", GalleryText.Get("Recent activity"), Material3Symbol.More)
            {
                IconContent = Material.Icon(Material3Symbol.More, 18),
                SelectedIconContent = Material.Icon(Material3Symbol.Check, 36)
            },
            new("unavailable", GalleryText.Get("Downloaded only"), Material3Symbol.Add, Enabled: false)
        ];
        UiWidget DirectItem(string value, string text, Material3Symbol symbol, bool enabled = true) =>
            Material.WideNavigationRailItem(text, new(() => selected.Value == value,
                    active => { if (active) selected.Value = value; }), () => selected.Value = value,
                Material.Icon(symbol, size: value == "recent" ? 32 : 24), standalone.Binding, enabled: enabled,
                options: value switch
                {
                    "recent" => new() { IndicatorPadding = new(Collapsed: new(12, 5, 8, 9), Expanded: new(28, 11, 6, 5)) },
                    "unavailable" => new(IconOnly: true),
                    _ => null
                });
        var example = Dux.Column(new UiFlexOptions(Spacing: 8),
            Dux.SizedBox(Material.ModalWideNavigationRail(GalleryText.Get("Material destinations"), open.Binding, selected.Binding,
                Items(), allowMouseBackGesture: true, expandLabel: GalleryText.Get("Open navigation rail"), closeLabel: GalleryText.Get("Close")), height: 248),
            Material.Button(GalleryText.Get("Open standalone navigation rail"), () => standalone.Value = true),
            Material.ModalWideNavigationRail(GalleryText.Get("Material destinations"), standalone.Binding,
                [DirectItem("all", GalleryText.Get("All files"), Material3Symbol.Menu),
                 DirectItem("recent", GalleryText.Get("Recent activity"), Material3Symbol.More),
                 DirectItem("unavailable", GalleryText.Get("Downloaded only"), Material3Symbol.Add, enabled: false)],
                new(ContentPadding: new(0, 8, 0, 0), Header: Material.Text(GalleryText.Get("Navigation")),
                    ExpandedHeaderTopPadding: 12), allowMouseBackGesture: true,
                closeLabel: GalleryText.Get("Close"), hideOnCollapse: true));
        """) with { ApiText = "Material.ModalWideNavigationRail · Material.WideNavigationRailItem · Material3WideNavigationRailOptions" };

    private static UiWidget[] DirectWideDestinations(UiState<string?> selected, UiState<bool> expanded)
    {
        UiWidget Item(string value, string text, Material3Symbol symbol, bool enabled = true) =>
            Material.WideNavigationRailItem(text, new(() => selected.Value == value,
                    active => { if (active) selected.Value = value; }), () => selected.Value = value,
                Material.Icon(symbol, size: value == "recent" ? 32 : 24), expanded.Binding, enabled: enabled,
                options: value switch
                {
                    "recent" => new() { IndicatorPadding = new(Collapsed: new(12, 5, 8, 9), Expanded: new(28, 11, 6, 5)) },
                    "unavailable" => new(IconOnly: true),
                    _ => null
                });
        return [Item("all", GalleryText.Get("All files"), Material3Symbol.Menu),
            Item("recent", GalleryText.Get("Recent activity"), Material3Symbol.More),
            Item("unavailable", GalleryText.Get("Downloaded only"), Material3Symbol.Add, enabled: false)];
    }

    private static Material3NavigationItem[] AdaptiveDestinations(Material3NavigationIconPosition? placement = null) =>
    [
        new("all", GalleryText.Get("All files"), Material3Symbol.Menu, IconPosition: placement),
        new("recent", GalleryText.Get("Recent activity"), Material3Symbol.More, IconPosition: placement)
        {
            IconContent = Material.Icon(Material3Symbol.More, 18),
            SelectedIconContent = Material.Icon(Material3Symbol.Check, 36)
        },
        new("unavailable", GalleryText.Get("Downloaded only"), Material3Symbol.Add, Enabled: false, IconPosition: placement)
    ];

    private static MaterialWidgetExample StandaloneTabSample(bool leading)
        => FromSnippet(leading ? nameof(Material.LeadingIconTab) : nameof(Material.Tab), Navigation,
            "Select a tab by clicking it or pressing Space. Each tab reads the selection managed by the app.", () =>
        {
            var selected = new UiState<bool>(true);
            var recent = selected.Binding.Map(static value => !value, static (_, value) => !value);
            var options = new Material3TabOptions(UnselectedContentColor: new UiColor(91, 88, 104));
            UiWidget Create(string label, UiBinding<bool> value, Action select, Material3Symbol symbol)
                => leading ? Material.LeadingIconTab(label, value, select, options, symbol)
                    : Material.Tab(label, value, select, options, symbol);
            return Dux.Row(new UiFlexOptions(Spacing: 8),
                Create(GalleryText.Get("All files"), selected.Binding, () => selected.Value = true, Material3Symbol.Menu),
                Create(GalleryText.Get("Recent activity"), recent, () => selected.Value = false, Material3Symbol.More));
        }, $$"""
        var selected = new UiState<bool>(true);
        var recent = selected.Binding.Map(static value => !value, static (_, value) => !value);
        var options = new Material3TabOptions(UnselectedContentColor: new UiColor(91, 88, 104));
        var example = Dux.Row(new UiFlexOptions(Spacing: 8),
            Material.{{(leading ? "LeadingIconTab" : "Tab")}}(GalleryText.Get("All files"), selected.Binding, () => selected.Value = true, options, Material3Symbol.Menu),
            Material.{{(leading ? "LeadingIconTab" : "Tab")}}(GalleryText.Get("Recent activity"), recent, () => selected.Value = false, options, Material3Symbol.More));
        """);

    private static MaterialWidgetExample DrawerDestinationSample()
        => FromSnippet(nameof(Material.NavigationDrawerItem), Navigation, ClickDescription, () =>
        {
            var selection = new UiState<string?>("all");
            var content = Dux.Column(new UiFlexOptions(Spacing: 4),
                Material.NavigationDrawerItem(GalleryText.Get("All files"), "all", selection.Binding,
                    icon: Material.Icon(Material3Symbol.Menu), badge: Material.Text("12")),
                Material.NavigationDrawerItem(GalleryText.Get("Recent activity"), "recent", selection.Binding,
                    icon: Material.Icon(Material3Symbol.More),
                    options: new(Corners: new(TopStart: new(12), BottomStart: new(12), TopEnd: new(28), BottomEnd: new(28)))),
                Material.NavigationDrawerItem(GalleryText.Get("Downloaded only"), "downloaded", selection.Binding, enabled: false));
            return Material.PermanentDrawerSheet(content);
        }, """
        var selection = new UiState<string?>("all");
        var content = Dux.Column(new UiFlexOptions(Spacing: 4),
            Material.NavigationDrawerItem(GalleryText.Get("All files"), "all", selection.Binding,
                icon: Material.Icon(Material3Symbol.Menu), badge: Material.Text("12")),
            Material.NavigationDrawerItem(GalleryText.Get("Recent activity"), "recent", selection.Binding,
                icon: Material.Icon(Material3Symbol.More),
                options: new(Corners: new(TopStart: new(12), BottomStart: new(12), TopEnd: new(28), BottomEnd: new(28)))),
            Material.NavigationDrawerItem(GalleryText.Get("Downloaded only"), "downloaded", selection.Binding, enabled: false));
        var example = Material.PermanentDrawerSheet(content);
        """) with { ApiText = "Material.NavigationDrawerItem · Material3NavigationDrawerItemOptions · Material.PermanentDrawerSheet" };

    private static MaterialWidgetExample BottomBarSample(string name, Func<UiWidget, UiWidget, UiWidget> create,
        Func<UiWidget[], UiWidget> createDirect)
        => FromSnippet(name, Navigation, ClickDescription, () =>
        {
            var state = new UiState<string>("");
            var action = Material.TextButton(GalleryText.Get("Apply"), () => state.Value = GalleryText.Get("Changes saved"));
            var fab = Material.FloatingActionButton(GalleryText.Get("More options"), Material3Symbol.Add,
                () => state.Value = GalleryText.Get("More options"));
            var direct = createDirect(
                [Material.IconButton(GalleryText.Get("Reset"), Material3Symbol.Close, () => state.Value = ""),
                 Dux.FlexSpacer(),
                 Material.IconButton(GalleryText.Get("Downloads"), Material3Symbol.Menu, () => state.Value = GalleryText.Get("Downloads"))]);
            return Dux.Column(new UiFlexOptions(Spacing: 8), create(action, fab), direct, Material.Text(() => state.Value));
        }, $$"""
        var state = new UiState<string>("");
        var action = Material.TextButton(GalleryText.Get("Apply"), () => state.Value = GalleryText.Get("Changes saved"));
        var fab = Material.FloatingActionButton(GalleryText.Get("More options"), Material3Symbol.Add,
            () => state.Value = GalleryText.Get("More options"));
        var direct = Material.{{name}}(
            [Material.IconButton("Reset", Material3Symbol.Close, () => state.Value = ""),
             Dux.FlexSpacer(),
             Material.IconButton("Downloads", Material3Symbol.Menu, () => state.Value = "Downloads")]);
        var example = Dux.Column(new UiFlexOptions(Spacing: 8), Material.{{name}}(action, fab), direct, Material.Text(() => state.Value));
        """);

    private static MaterialWidgetExample AdaptiveAppBarSample(string name, bool vertical)
        => FromSnippet(name, Navigation, ClickDescription, () =>
        {
            var state = new UiState<string>("");
            var applied = new UiState<bool>(false);
            Material3AppBarAction[] commands =
            [
                new("apply", GalleryText.Get("Apply"), Material3Symbol.Check) { Checked = applied.Binding },
                new("reset", GalleryText.Get("Reset"), Material3Symbol.Close),
                new("add", GalleryText.Get("Add"), Material3Symbol.Add)
            ];
            var label = GalleryText.Get("More app bar actions");
            var toolbar = vertical
                ? Material.AppBarColumn(label, state.Binding, commands, maxItemCount: 2)
                : Material.AppBarRow(label, state.Binding, commands, maxItemCount: 2);
            return Dux.Column(new UiFlexOptions(Spacing: 8), toolbar, Material.Text(() => state.Value));
        }, $$"""
        var state = new UiState<string>("");
        var applied = new UiState<bool>(false);
        var toolbar = Material.{{name}}("More app bar actions", state.Binding,
            [new("apply", "Apply", Material3Symbol.Check) { Checked = applied.Binding },
             new("reset", "Reset", Material3Symbol.Close), new("add", "Add", Material3Symbol.Add)],
            maxItemCount: 2);
        var example = Dux.Column(new UiFlexOptions(Spacing: 8), toolbar, Material.Text(() => state.Value));
        """);

    private static MaterialWidgetExample CardSample(string name, Func<string, UiWidget, UiWidget> create,
        Func<string, UiWidget, Action, Material3CardOptions?, bool, UiInteractionSource?, UiWidget> clickable,
        Func<UiWidget, string, Action, Material3CardOptions?, bool, UiInteractionSource?, UiWidget> contentCard)
        => FromSnippet(name, Surfaces, SurfaceDescription,
            () =>
            {
                var status = new UiState<string>(string.Empty);
                return Dux.Column(new UiFlexOptions(Spacing: 14),
                    create(GalleryText.Get("All files"), Material.Text(GalleryText.Get("Recent activity"))),
                    clickable(GalleryText.Get("Recent activity"), Material.OutlinedButton(GalleryText.Get("Reset"),
                        () => status.Value = GalleryText.Get("Reset")),
                        () => status.Value = GalleryText.Get("Changes saved"), null, true, null),
                    clickable(GalleryText.Get("Unavailable action"), Material.Text(GalleryText.Get("Recent activity")),
                        () => status.Value = GalleryText.Get("Unavailable"), null, false, null),
                    contentCard(Material.Text(GalleryText.Get("Filter options")), GalleryText.Get("Filter options"),
                        () => status.Value = GalleryText.Get("Filter options"),
                        new(Corners: new(TopStart: new(Radius: 16), BottomEnd: new(Radius: 16)))
                        { Padding = new(16), CutCorners = true }, true, null),
                    Material.Text(() => status.Value));
            },
            $$"""
            var status = new UiState<string>(string.Empty);
            var passive = Material.{{name}}(GalleryText.Get("All files"), Material.Text(GalleryText.Get("Recent activity")));
            var clickable = Material.{{name}}(GalleryText.Get("Recent activity"),
                Material.OutlinedButton(GalleryText.Get("Reset"), () => status.Value = GalleryText.Get("Reset")),
                () => status.Value = GalleryText.Get("Changes saved"));
            var disabled = Material.{{name}}(GalleryText.Get("Unavailable action"), Material.Text(GalleryText.Get("Recent activity")),
                () => status.Value = GalleryText.Get("Unavailable"), enabled: false);
            var custom = Material.{{name}}(Material.Text(GalleryText.Get("Filter options")), GalleryText.Get("Filter options"),
                () => status.Value = GalleryText.Get("Filter options"), new Material3CardOptions(
                    Corners: new(TopStart: new(Radius: 16), BottomEnd: new(Radius: 16))) { Padding = new(16), CutCorners = true });
            var example = Dux.Column(new UiFlexOptions(Spacing: 14), passive, clickable, disabled, custom, Material.Text(() => status.Value));
            """) with { ApiText = $"Material.{name} · Material3CardOptions · Material3CardColors · Material3CardElevation · UiInteractionSource" };

    private static MaterialWidgetExample CarouselSample(string name, string description,
        Func<string, Material3CarouselState, UiWidget[], UiWidget> create, string preferred, int height = 220, string fling = "")
        => FromSnippet(name, Surfaces, description, () =>
        {
            var page = new Material3CarouselState(1, initialItemOffsetFraction: .25f);
            UiWidget[] cards =
            [
                Material.Card(GalleryText.Get("Lake panorama"), Material.Text(GalleryText.Get("Morning"))),
                Material.CarouselItem(Material.ElevatedCard(GalleryText.Get("Forest"), Material.Text(GalleryText.Get("Afternoon"))),
                    border: new(2), corners: new(TopStart: new(Radius: 38), BottomEnd: new(Radius: 38))),
                Material.CarouselItem(Material.Card(GalleryText.Get("Garden path"), Material.Text(GalleryText.Get("Evening"))),
                    border: new(2), polygon: new(sides: 6)),
                Material.CarouselItem(Material.Card(GalleryText.Get("Night sky"), Material.Text(GalleryText.Get("Night"))),
                    cornerRadius: 0, border: new(2)),
                Material.ElevatedCard(GalleryText.Get("Harbor"), Material.Text(GalleryText.Get("Morning"))),
            ];
            return Dux.Column(new UiFlexOptions(Spacing: 8), create(GalleryText.Get("Photo collection"), page, cards),
                Dux.Row(new UiFlexOptions(Spacing: 8),
                    Material.OutlinedButton(GalleryText.Get("Jump to first card"), () => page.ScrollToItem(0)),
                    Material.OutlinedButton(GalleryText.Get("Animate to first card"), () => page.AnimateScrollToItem(0))),
                Material.Text(() => GalleryText.Format("Card {0} of {1}", page.CurrentItem + 1, page.ItemCount)));
        }, $$"""
        var page = new Material3CarouselState(1, initialItemOffsetFraction: .25f);
        UiWidget[] cards =
        [
            Material.Card(GalleryText.Get("Lake panorama"), Material.Text(GalleryText.Get("Morning"))),
            Material.CarouselItem(Material.ElevatedCard(GalleryText.Get("Forest"), Material.Text(GalleryText.Get("Afternoon"))),
                border: new(2), corners: new(TopStart: new(Radius: 38), BottomEnd: new(Radius: 38))),
            Material.CarouselItem(Material.Card(GalleryText.Get("Garden path"), Material.Text(GalleryText.Get("Evening"))),
                border: new(2), polygon: new(sides: 6)),
            Material.CarouselItem(Material.Card(GalleryText.Get("Night sky"), Material.Text(GalleryText.Get("Night"))),
                cornerRadius: 0, border: new(2)),
            Material.ElevatedCard(GalleryText.Get("Harbor"), Material.Text(GalleryText.Get("Morning"))),
        ];
        var example = Dux.Column(new UiFlexOptions(Spacing: 8),
            Material.{{name}}(GalleryText.Get("Photo collection"), page, cards, {{preferred}}width: 620,
                height: {{height}}, itemSpacing: 8, directionalPadding: new(Start: 16, Top: 8, End: 28, Bottom: 12){{fling}}),
            Dux.Row(new UiFlexOptions(Spacing: 8),
                Material.OutlinedButton(GalleryText.Get("Jump to first card"), () => page.ScrollToItem(0)),
                Material.OutlinedButton(GalleryText.Get("Animate to first card"), () => page.AnimateScrollToItem(0))),
            Material.Text(() => GalleryText.Format("Card {0} of {1}", page.CurrentItem + 1, page.ItemCount)));
        """);

    private static MaterialWidgetExample LoadingSample(bool contained)
    {
        var name = contained ? nameof(Material.ContainedLoadingIndicator) : nameof(Material.LoadingIndicator);
        var options = contained
            ? "new Material3ContainedLoadingIndicatorOptions(ContainerColor: new(29, 97, 88), IndicatorColor: new(255, 237, 181),\n" +
              "    ContainerShape: new(sides: 6), Polygons: shapes) { AccessibleLabel = GalleryText.Get(\"Progress value\") }"
            : "new Material3LoadingIndicatorOptions(Color: new(23, 126, 111), Polygons: shapes) { AccessibleLabel = GalleryText.Get(\"Progress value\") }";
        return FromSnippet(name, Feedback,
            "Move the slider to compare the default animation with rounded polygons and a custom Bézier path. The last indicator repeats the custom sequence.",
            () =>
            {
                var progress = new UiState<float>(.25f);
                Material3SurfacePolygon[] shapes =
                [
                    new(sides: 3) { Rounding = new(.12f, .25f) },
                    new(sides: 6, rotationDegrees: -65) { Rounding = new(.16f, .45f) },
                    Material3SurfacePolygon.FromPath([new(new(.5f, .08f),
                    [
                        new(new(.92f, .57f), new(.81f, .08f), new(.92f, .32f)),
                        new(new(.5f, .90f), new(.92f, .79f), new(.71f, .90f)),
                        new(new(.08f, .57f), new(.29f, .90f), new(.08f, .79f)),
                        new(new(.5f, .08f), new(.08f, .32f), new(.19f, .08f)),
                    ])]),
                ];
                var plainOptions = new Material3LoadingIndicatorOptions(Color: new(23, 126, 111), Polygons: shapes)
                { AccessibleLabel = GalleryText.Get("Progress value") };
                var containedOptions = new Material3ContainedLoadingIndicatorOptions(ContainerColor: new(29, 97, 88),
                    IndicatorColor: new(255, 237, 181), ContainerShape: new(sides: 6), Polygons: shapes)
                { AccessibleLabel = GalleryText.Get("Progress value") };
                var row = new UiFlexOptions(Spacing: 16);
                return Dux.Column(new UiFlexOptions(Spacing: 12),
                    Material.Slider(GalleryText.Get("Progress value"), progress.Binding, 0, 1),
                    Dux.Row(row, contained ? Material.ContainedLoadingIndicator(() => progress.Value) : Material.LoadingIndicator(() => progress.Value),
                        contained ? Material.ContainedLoadingIndicator(() => progress.Value, containedOptions) : Material.LoadingIndicator(() => progress.Value, plainOptions),
                        contained
                            ? Material.ContainedLoadingIndicator(containedOptions with { AccessibleLabel = GalleryText.Get("Loading") })
                            : Material.LoadingIndicator(plainOptions with { AccessibleLabel = GalleryText.Get("Loading") })));
            }, $$"""
            var progress = new UiState<float>(.25f);
            Material3SurfacePolygon[] shapes =
            [
                new(sides: 3) { Rounding = new(.12f, .25f) },
                new(sides: 6, rotationDegrees: -65) { Rounding = new(.16f, .45f) },
                Material3SurfacePolygon.FromPath([new(new(.5f, .08f),
                [
                    new(new(.92f, .57f), new(.81f, .08f), new(.92f, .32f)),
                    new(new(.5f, .90f), new(.92f, .79f), new(.71f, .90f)),
                    new(new(.08f, .57f), new(.29f, .90f), new(.08f, .79f)),
                    new(new(.5f, .08f), new(.08f, .32f), new(.19f, .08f)),
                ])]),
            ];
            var options = {{options}};
            var example = Dux.Column(new UiFlexOptions(Spacing: 12),
                Material.Slider(GalleryText.Get("Progress value"), progress.Binding, 0, 1),
                Dux.Row(new UiFlexOptions(Spacing: 16), Material.{{name}}(() => progress.Value),
                    Material.{{name}}(() => progress.Value, options),
                    Material.{{name}}(options with { AccessibleLabel = GalleryText.Get("Loading") })));
            """);
    }

    private static MaterialWidgetExample StandardProgressSample(string name,
        Func<Func<float>, Material3ProgressOptions, UiWidget> create, Func<Material3ProgressOptions, UiWidget> loading)
        => FromSnippet(name, Feedback, ProgressDescription, () =>
        {
            var progress = new UiState<float>(.35f);
            return Dux.Column(new UiFlexOptions(Spacing: 12),
                Material.Slider(GalleryText.Get("Progress value"), progress.Binding, 0, 1),
                create(() => progress.Value, new() { AccessibleLabel = GalleryText.Get("Progress value") }),
                create(() => progress.Value, new(GapSize: 8, StrokeCap: Material3ProgressStrokeCap.Square, Thickness: 6)
                { AnimateChanges = true }),
                loading(new()));
        }, $$"""
        var progress = new UiState<float>(.35f);
        var example = Dux.Column(new UiFlexOptions(Spacing: 12),
            Material.Slider(GalleryText.Get("Progress value"), progress.Binding, 0, 1),
            Material.{{name}}(() => progress.Value,
                new Material3ProgressOptions { AccessibleLabel = GalleryText.Get("Progress value") }),
            Material.{{name}}(() => progress.Value, new Material3ProgressOptions(
                GapSize: 8, StrokeCap: Material3ProgressStrokeCap.Square, Thickness: 6) { AnimateChanges = true }),
            Material.{{name}}());
        """);

    private static MaterialWidgetExample WavyProgressSample(string name,
        Func<Func<float>, Material3WavyProgressOptions, UiWidget> create, Func<Material3WavyProgressOptions, UiWidget> loading)
        => FromSnippet(name, Feedback, ProgressDescription, () =>
        {
            var progress = new UiState<float>(.35f);
            return Dux.Column(new UiFlexOptions(Spacing: 12), Material.Slider(GalleryText.Get("Progress value"), progress.Binding, 0, 1),
                create(() => progress.Value, new() { AccessibleLabel = GalleryText.Get("Progress value") }),
                create(() => progress.Value, new(Stroke: new(3, Material3ProgressStrokeCap.Square), TrackStroke: new(2),
                    GapSize: 6, Amplitude: .7f, Wavelength: 22, WaveSpeed: 18)),
                loading(new()));
        }, $$"""
        var progress = new UiState<float>(.35f);
        var example = Dux.Column(new UiFlexOptions(Spacing: 12), Material.Slider(GalleryText.Get("Progress value"), progress.Binding, 0, 1),
            Material.{{name}}(() => progress.Value, new Material3WavyProgressOptions
            { AccessibleLabel = GalleryText.Get("Progress value") }),
            Material.{{name}}(() => progress.Value, new Material3WavyProgressOptions(
                Stroke: new(3, Material3ProgressStrokeCap.Square), TrackStroke: new(2),
                GapSize: 6, Amplitude: .7f, Wavelength: 22, WaveSpeed: 18)),
            Material.{{name}}());
        """);

    private static MaterialWidgetExample OverlaySample(string name, Func<string, UiBinding<bool>, UiWidget, UiWidget> create,
        string group = Feedback, bool closeLabel = false)
        => FromSnippet(name, group, OverlayDescription, () =>
        {
            var open = new UiState<bool>(false);
            return Dux.Column(new UiFlexOptions(Spacing: 8),
                Material.Button(GalleryText.Get("More options"), () => open.Value = true),
                create(GalleryText.Get("Filter options"), open.Binding, Material.Text(GalleryText.Get("Apply these filter settings?"))));
        }, $$"""
        var open = new UiState<bool>(false);
        var example = Dux.Column(new UiFlexOptions(Spacing: 8),
            Material.Button(GalleryText.Get("More options"), () => open.Value = true),
            Material.{{name}}(GalleryText.Get("Filter options"), open.Binding, Material.Text(GalleryText.Get("Apply these filter settings?")){{(closeLabel ? ", closeLabel: GalleryText.Get(\"Close\")" : "")}}));
        """);

    private static MaterialWidgetExample DrawerSample(string name,
        Func<string, UiBinding<bool>, UiWidget, UiWidget, Material3NavigationDrawerSheetOptions, UiWidget> create)
    {
        var dismissible = name == nameof(Material.DismissibleNavigationDrawer);
        var description = dismissible
            ? "Open the drawer and drag inward from either edge of the window. Release early to cancel, or drag farther to close."
            : OverlayDescription;
        return FromSnippet(name, Navigation, description, () =>
        {
            var open = new UiState<bool>(false);
            var title = GalleryText.Get("Material destinations");
            var options = new Material3NavigationDrawerSheetOptions(
                Surface: new(TonalElevation: 2, Corners: new(TopEnd: new(24), BottomEnd: new(24))),
                ContentPadding: new(4), PaneTitle: title) { AllowMouseBackGesture = dismissible };
            var example = create(title, open.Binding, Material.Text(GalleryText.Get("Recent activity")),
                Material.Button(GalleryText.Get("Open navigation"), () => open.Value = true), options);
            return dismissible ? example : Dux.SizedBox(example, height: 220);
        }, $$"""
        var open = new UiState<bool>(false);
        var title = GalleryText.Get("Material destinations");
        var options = new Material3NavigationDrawerSheetOptions(
            Surface: new(TonalElevation: 2, Corners: new(TopEnd: new(24), BottomEnd: new(24))),
            ContentPadding: new(4), PaneTitle: title) { AllowMouseBackGesture = {{(dismissible ? "true" : "false")}} };
        var example = Material.{{name}}(title, open.Binding,
            Material.Text(GalleryText.Get("Recent activity")), Material.Button(GalleryText.Get("Open navigation"), () => open.Value = true),
            options, width: 240, closeLabel: GalleryText.Get("Close"));
        """ + (dismissible ? "" : "\nexample = Dux.SizedBox(example, height: 220);\n"));
    }

    private static MaterialWidgetExample ClockStyleSample()
        => FromSnippet(nameof(Material.TimePicker), Time, DateDescription, () =>
        {
            var state = new Material3TimePickerState(14, 25, is24Hour: false);
            var hours = GalleryText.Get("Hours");
            var minutes = GalleryText.Get("Minutes");
            return Dux.Column(new UiFlexOptions(Spacing: 20),
                Material.Switch(GalleryText.Get("Toggle 12- or 24-hour time"), new UiBinding<bool>(() => state.Is24Hour, value => state.Is24Hour = value)),
                Material.TimePicker(state, new Material3TimePickerOptions(Layout: Material3TimePickerLayout.Vertical), hours, minutes),
                Material.TimePicker(state, new Material3TimePickerOptions(Material3TimePickerStyle.Vibrant, Material3TimePickerLayout.Horizontal), hours, minutes));
        }, """
        var state = new Material3TimePickerState(14, 25, is24Hour: false);
        var hours = GalleryText.Get("Hours");
        var minutes = GalleryText.Get("Minutes");
        var example = Dux.Column(new UiFlexOptions(Spacing: 20),
            Material.Switch(GalleryText.Get("Toggle 12- or 24-hour time"), new UiBinding<bool>(() => state.Is24Hour, value => state.Is24Hour = value)),
            Material.TimePicker(state, new Material3TimePickerOptions(Layout: Material3TimePickerLayout.Vertical), hours, minutes),
            Material.TimePicker(state, new Material3TimePickerOptions(Material3TimePickerStyle.Vibrant, Material3TimePickerLayout.Horizontal), hours, minutes));
        """);

    private static MaterialWidgetExample TimeEntryStyleSample(bool wheel)
    {
        var name = wheel ? nameof(Material.TimeScroll) : nameof(Material.TimeInput);
        var contained = wheel ? "Vibrant" : "Standard";
        var variants = wheel ? new[] { contained, "Uncontained" } : new[] { contained, "Vibrant", "Uncontained" };
        var optionsType = wheel ? nameof(Material3TimeScrollOptions) : nameof(Material3TimeInputOptions);
        var vibrantSource = wheel ? string.Empty : ",\n    () => Material.TimeInput(state, new Material3TimeInputOptions(Material3TimePickerStyle.Vibrant), hours, minutes)";
        return FromSnippet(name, Time, DateDescription, () =>
        {
            var state = new Material3TimePickerState(14, 25, is24Hour: false);
            var variant = new UiState<int>(0);
            var hours = GalleryText.Get("Hours");
            var minutes = GalleryText.Get("Minutes");
            var formatLabel = GalleryText.Get("Toggle 12- or 24-hour time");
            UiWidget Toggle() => Material.IconButton(formatLabel, Material3Symbol.More, () => state.Is24Hour = !state.Is24Hour);
            UiWidget Create(Material3TimePickerStyle style, bool uncontained = false) => wheel
                ? Material.TimeScroll(state, new Material3TimeScrollOptions(), hours, minutes, toggle: uncontained ? Toggle() : null)
                : Material.TimeInput(state, new Material3TimeInputOptions(style), hours, minutes, toggle: uncontained ? Toggle() : null);
            Func<UiWidget>[] pages = wheel
                ? [() => Create(Material3TimePickerStyle.Vibrant), () => Create(Material3TimePickerStyle.Vibrant, true)]
                : [() => Create(Material3TimePickerStyle.Standard), () => Create(Material3TimePickerStyle.Vibrant),
                    () => Create(Material3TimePickerStyle.Vibrant, true)];
            return Dux.Column(new UiFlexOptions(Spacing: 12),
                Material.SingleChoiceSegmentedButtonRow(name, variant.Binding, variants),
                Material.Switch(formatLabel, new UiBinding<bool>(() => state.Is24Hour, value => state.Is24Hour = value)),
                Dux.PageSwitch(variant, pages));
        }, $$"""
        var state = new Material3TimePickerState(14, 25, is24Hour: false);
        var variant = new UiState<int>(0);
        var hours = GalleryText.Get("Hours");
        var minutes = GalleryText.Get("Minutes");
        var formatLabel = GalleryText.Get("Toggle 12- or 24-hour time");
        UiWidget Toggle() => Material.IconButton(formatLabel, Material3Symbol.More, () => state.Is24Hour = !state.Is24Hour);
        var example = Dux.Column(new UiFlexOptions(Spacing: 12),
            Material.SingleChoiceSegmentedButtonRow("{{name}}", variant.Binding, [{{string.Join(", ", variants.Select(label => $"\"{label}\""))}}]),
            Material.Switch(formatLabel, new UiBinding<bool>(() => state.Is24Hour, value => state.Is24Hour = value)),
            Dux.PageSwitch(variant,
                () => Material.{{name}}(state, new {{optionsType}}(), hours, minutes){{vibrantSource}},
                () => Material.{{name}}(state, new {{optionsType}}(), hours, minutes, toggle: Toggle())));
        """);
    }

    private static MaterialWidgetExample TimeDialogTitleSample()
        => FromSnippet(nameof(Material.TimePickerDialogTitle), Time, OverlayDescription, () =>
        {
            var open = new UiState<bool>(false);
            var draft = new Material3TimePickerState(14, 25);
            var content = Material.TimeInput(draft, hourLabel: GalleryText.Get("Hours"), minuteLabel: GalleryText.Get("Minutes"));
            return Dux.Column(new UiFlexOptions(Spacing: 8),
                Material.Button(GalleryText.Get("Open a dialog"), () => open.Value = true),
                Material.TimePickerDialog(GalleryText.Get("Time selection"), open.Binding, content,
                    Material.TextButton(GalleryText.Get("Apply"), () => open.Value = false),
                    titleContent: Material.TimePickerDialogTitle(GalleryText.Get("Enter time"))));
        }, """
        var open = new UiState<bool>(false);
        var draft = new Material3TimePickerState(14, 25);
        var content = Material.TimeInput(draft, hourLabel: GalleryText.Get("Hours"), minuteLabel: GalleryText.Get("Minutes"));
        var example = Dux.Column(new UiFlexOptions(Spacing: 8),
            Material.Button(GalleryText.Get("Open a dialog"), () => open.Value = true),
            Material.TimePickerDialog(GalleryText.Get("Time selection"), open.Binding, content,
                Material.TextButton(GalleryText.Get("Apply"), () => open.Value = false),
                titleContent: Material.TimePickerDialogTitle(GalleryText.Get("Enter time"))));
        """);

    private static MaterialWidgetExample TimeModeToggleSample(bool wheel)
    {
        var name = wheel ? nameof(Material.TimePickerScrollDisplayModeToggle) : nameof(Material.TimePickerDisplayModeToggle);
        var initial = wheel ? Material3TimePickerDisplayMode.Scroll : Material3TimePickerDisplayMode.Picker;
        var returnLabel = wheel ? "Switch to scroll input" : "Switch to clock input";
        var picker = wheel ? "Material.TimeScroll(state, hourLabel: hours, minuteLabel: minutes)"
            : "Material.TimePicker(state, hourLabel: hours, minuteLabel: minutes)";
        return FromSnippet(name, Time, BindingDescription, () =>
        {
            var mode = new UiState<int>(0);
            var state = new Material3TimePickerState(14, 25);
            var hours = GalleryText.Get("Hours");
            var minutes = GalleryText.Get("Minutes");
            UiWidget Toggle(Material3TimePickerDisplayMode current, int next, string label) => wheel
                ? Material.TimePickerScrollDisplayModeToggle(current, () => mode.Value = next, GalleryText.Get(label))
                : Material.TimePickerDisplayModeToggle(current, () => mode.Value = next, GalleryText.Get(label));
            return Dux.Column(new UiFlexOptions(Spacing: 8),
                Dux.PageSwitch(mode, () => Toggle(initial, 1, "Switch to text input"),
                    () => Toggle(Material3TimePickerDisplayMode.Input, 0, returnLabel)),
                Dux.PageSwitch(mode, () => wheel ? Material.TimeScroll(state, hourLabel: hours, minuteLabel: minutes)
                    : Material.TimePicker(state, hourLabel: hours, minuteLabel: minutes),
                    () => Material.TimeInput(state, hourLabel: hours, minuteLabel: minutes)));
        }, $$"""
        var mode = new UiState<int>(0);
        var state = new Material3TimePickerState(14, 25);
        var hours = GalleryText.Get("Hours");
        var minutes = GalleryText.Get("Minutes");
        var example = Dux.Column(new UiFlexOptions(Spacing: 8),
            Dux.PageSwitch(mode,
                () => Material.{{name}}(Material3TimePickerDisplayMode.{{initial}}, () => mode.Value = 1,
                    GalleryText.Get("Switch to text input")),
                () => Material.{{name}}(Material3TimePickerDisplayMode.Input, () => mode.Value = 0,
                    GalleryText.Get("{{returnLabel}}"))),
            Dux.PageSwitch(mode, () => {{picker}},
                () => Material.TimeInput(state, hourLabel: hours, minuteLabel: minutes)));
        """);
    }

    private static MaterialWidgetExample TimeDialogSample(bool vibrant)
    {
        var name = vibrant ? nameof(Material.VibrantTimePickerDialog) : nameof(Material.TimePickerDialog);
        var picker = vibrant ? "Material.TimeScroll(draft, new Material3TimeScrollOptions(), hours, minutes)"
            : "Material.TimePicker(draft, new Material3TimePickerOptions(), hours, minutes)";
        var input = vibrant ? "Material.TimeInput(draft, new Material3TimeInputOptions(Material3TimePickerStyle.Vibrant), hours, minutes)"
            : "Material.TimeInput(draft, hourLabel: hours, minuteLabel: minutes)";
        var defaultMode = vibrant ? "Scroll" : "Picker";
        var toggle = vibrant ? nameof(Material.TimePickerScrollDisplayModeToggle) : nameof(Material.TimePickerDisplayModeToggle);
        var alternateLabel = vibrant ? "Switch to scroll input" : "Switch to clock input";
        var confirmSkin = vibrant ? "FilledTonalButton" : "TextButton";
        var dismissSkin = vibrant ? "OutlinedButton" : "TextButton";
        var titleArgument = vibrant ? "" : ", titleContent: Dux.PageSwitch(mode,\n                () => Material.TimePickerDialogTitle(GalleryText.Get(\"Time selection\")),\n                () => Material.TimePickerDialogTitle(GalleryText.Get(\"Enter time\")))";
        return FromSnippet(name, Time, OverlayDescription, () =>
        {
            var open = new UiState<bool>(false);
            var mode = new UiState<int>(0);
            var applied = new UiState<TimeOnly>(new(14, 25));
            var draft = new Material3TimePickerState(14, 25);
            var hours = GalleryText.Get("Hours");
            var minutes = GalleryText.Get("Minutes");
            var title = GalleryText.Get("Time selection");
            var apply = GalleryText.Get("Apply");
            var cancel = GalleryText.Get("Cancel");
            void Confirm()
            {
                applied.Value = draft.Time;
                open.Value = false;
            }
            void Close() => open.Value = false;
            var content = Dux.PageSwitch(mode,
                () => vibrant ? Material.TimeScroll(draft, new Material3TimeScrollOptions(), hours, minutes)
                    : Material.TimePicker(draft, new Material3TimePickerOptions(), hours, minutes),
                () => vibrant ? Material.TimeInput(draft, new Material3TimeInputOptions(Material3TimePickerStyle.Vibrant), hours, minutes)
                    : Material.TimeInput(draft, hourLabel: hours, minuteLabel: minutes));
            var modeButton = Dux.PageSwitch(mode,
                () => vibrant
                    ? Material.TimePickerScrollDisplayModeToggle(Material3TimePickerDisplayMode.Scroll, () => mode.Value = 1,
                        GalleryText.Get("Switch to text input"))
                    : Material.TimePickerDisplayModeToggle(Material3TimePickerDisplayMode.Picker, () => mode.Value = 1,
                        GalleryText.Get("Switch to text input")),
                () => vibrant
                    ? Material.TimePickerScrollDisplayModeToggle(Material3TimePickerDisplayMode.Input, () => mode.Value = 0,
                        GalleryText.Get("Switch to scroll input"))
                    : Material.TimePickerDisplayModeToggle(Material3TimePickerDisplayMode.Input, () => mode.Value = 0,
                        GalleryText.Get("Switch to clock input")));
            var confirm = new TimeDialogConfirm(vibrant ? Material.FilledTonalButton(apply, Confirm)
                : Material.TextButton(apply, Confirm), draft);
            var dialog = vibrant
                ? Material.VibrantTimePickerDialog(title, open.Binding, content, confirm, Material.OutlinedButton(cancel, Close), modeButton)
                : Material.TimePickerDialog(title, open.Binding, content, confirm, Material.TextButton(cancel, Close), modeButton,
                    titleContent: Dux.PageSwitch(mode, () => Material.TimePickerDialogTitle(title),
                        () => Material.TimePickerDialogTitle(GalleryText.Get("Enter time"))));
            return Dux.Column(new UiFlexOptions(Spacing: 8),
                Material.Text(() => GalleryText.Format("{0:t}", applied.Value)),
                Material.Button(GalleryText.Get("Open a dialog"), () =>
                {
                    draft.Time = applied.Value;
                    mode.Value = 0;
                    open.Value = true;
                }),
                dialog);
        }, $$"""
        var open = new UiState<bool>(false);
        var mode = new UiState<int>(0);
        var applied = new UiState<TimeOnly>(new(14, 25));
        var draft = new Material3TimePickerState(14, 25);
        var hours = GalleryText.Get("Hours");
        var minutes = GalleryText.Get("Minutes");
        var content = Dux.PageSwitch(mode, () => {{picker}}, () => {{input}});
        var modeButton = Dux.PageSwitch(mode,
            () => Material.{{toggle}}(Material3TimePickerDisplayMode.{{defaultMode}}, () => mode.Value = 1,
                GalleryText.Get("Switch to text input")),
            () => Material.{{toggle}}(Material3TimePickerDisplayMode.Input, () => mode.Value = 0,
                GalleryText.Get("{{alternateLabel}}")));
        var confirm = new TimeDialogConfirm(Material.{{confirmSkin}}(GalleryText.Get("Apply"), () =>
        {
            applied.Value = draft.Time;
            open.Value = false;
        }), draft);
        var dialog = Material.{{name}}(GalleryText.Get("Time selection"), open.Binding, content, confirm,
            Material.{{dismissSkin}}(GalleryText.Get("Cancel"), () => open.Value = false), modeButton{{titleArgument}});
        var example = Dux.Column(new UiFlexOptions(Spacing: 8),
            Material.Text(() => GalleryText.Format("{0:t}", applied.Value)),
            Material.Button(GalleryText.Get("Open a dialog"), () =>
            {
                draft.Time = applied.Value;
                mode.Value = 0;
                open.Value = true;
            }),
            dialog);

        sealed class TimeDialogConfirm(UiWidget button, Material3TimePickerState state)
            : UiContainerBox<UiBoxContainerLayout, UiPlainContainerPresentation>(button)
        {
            protected override void RenderControl(UiImmediateContext ui)
            {
                ui.BeginDisabled(!state.IsInputValid);
                try { base.RenderControl(ui); }
                finally { ui.EndDisabled(); }
            }
        }
        """);
    }

    private sealed class TimeDialogConfirm(UiWidget button, Material3TimePickerState state)
        : UiContainerBox<UiBoxContainerLayout, UiPlainContainerPresentation>(button)
    {
        protected override void RenderControl(UiImmediateContext ui)
        {
            ui.BeginDisabled(!state.IsInputValid);
            try { base.RenderControl(ui); }
            finally { ui.EndDisabled(); }
        }
    }

    private static MaterialWidgetExample StatefulSearchSample(string name,
        Func<string, UiWidget, Material3SearchBarState, UiWidget, string, UiWidget> create,
        string extraArgument = "", string extraApi = "", string beforeResults = "",
        string description = "Select part of the query, then press Down to open the results. The selection follows the field. Press Down again to focus Apply.")
        => FromSnippet(name, Input, description, () =>
        {
            var state = new Material3SearchBarState();
            var query = new UiState<string>("");
            var label = GalleryText.Get("Search filters");
            var files = new[] { GalleryText.Get("All files"), GalleryText.Get("Recent activity"), GalleryText.Get("Downloaded only") };
            var results = Dux.Padding(Dux.Column(new UiFlexOptions(Spacing: 8),
                Material.Text(() => string.Join("\n", files.Where(file => file.Contains(query.Value, StringComparison.CurrentCultureIgnoreCase)))),
                Material.TextButton(GalleryText.Get("Apply"), state.Collapse)), new(16));
            return Dux.Column(new UiFlexOptions(Spacing: 8),
                Material.SearchBar(state, Material.SearchInputField(state, label, query.Binding,
                    placeholder: label, clearLabel: GalleryText.Get("Clear search"))),
                create(GalleryText.Get("Search results"),
                    Material.SearchInputField(state, label, query.Binding, placeholder: label, clearLabel: GalleryText.Get("Clear search"),
                        options: new() { SuggestionsAvailableLabel = GalleryText.Get("Search suggestions available") }),
                    state, results, GalleryText.Get("Close")));
        }, $$"""
        var state = new Material3SearchBarState();
        var query = new UiState<string>("");
        var label = GalleryText.Get("Search filters");
        var files = new[] { GalleryText.Get("All files"), GalleryText.Get("Recent activity"), GalleryText.Get("Downloaded only") };
        var results = Dux.Padding(Dux.Column(new UiFlexOptions(Spacing: 8),
            Material.Text(() => string.Join("\n", files.Where(file => file.Contains(query.Value, StringComparison.CurrentCultureIgnoreCase)))),
            Material.TextButton(GalleryText.Get("Apply"), state.Collapse)), new(16));
        var example = Dux.Column(new UiFlexOptions(Spacing: 8),
            Material.SearchBar(state, Material.SearchInputField(state, label, query.Binding,
                placeholder: label, clearLabel: GalleryText.Get("Clear search"))),
            Material.{{name}}(GalleryText.Get("Search results"),
                Material.SearchInputField(state, label, query.Binding, placeholder: label, clearLabel: GalleryText.Get("Clear search"),
                    options: new() { SuggestionsAvailableLabel = GalleryText.Get("Search suggestions available") }),
                state, {{beforeResults}}results, {{extraArgument}}closeLabel: GalleryText.Get("Close")));
        """) with { ApiText = $"Material.SearchInputField · Material.SearchBar · Material3SearchBarState · TargetValue · Progress · Material.{name}{extraApi}" };

    private static MaterialWidgetExample SearchResultsSample(string name,
        Func<string, UiBinding<string>, UiBinding<bool>, UiWidget, string, UiWidget> create)
        => FromSnippet(name, Input, "Focus the search field to show its results. Press Escape to close the results.", () =>
        {
            var value = new UiState<string>("");
            var open = new UiState<bool>(false);
            var files = new[] { GalleryText.Get("All files"), GalleryText.Get("Recent activity"), GalleryText.Get("Downloaded only") };
            var results = Material.Text(() => string.Join("\n", files.Where(file => file.Contains(value.Value, StringComparison.CurrentCultureIgnoreCase))));
            return create(GalleryText.Get("Search filters"), value.Binding, open.Binding, results, GalleryText.Get("Clear search"));
        }, $$"""
        var value = new UiState<string>("");
        var open = new UiState<bool>(false);
        var files = new[] { GalleryText.Get("All files"), GalleryText.Get("Recent activity"), GalleryText.Get("Downloaded only") };
        var results = Material.Text(() => string.Join("\n", files.Where(file => file.Contains(value.Value, StringComparison.CurrentCultureIgnoreCase))));
        var example = Material.{{name}}(GalleryText.Get("Search filters"), value.Binding, open.Binding, results,
            placeholder: GalleryText.Get("Search filters"), clearLabel: GalleryText.Get("Clear search"));
        """);
}

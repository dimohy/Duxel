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

    internal static IReadOnlyList<MaterialWidgetExample> All { get; } =
    [
        SizedButtonSample(nameof(Material.Button), Material.Button),
        SizedButtonSample(nameof(Material.ElevatedButton), Material.ElevatedButton),
        SizedButtonSample(nameof(Material.FilledTonalButton), Material.FilledTonalButton),
        SizedButtonSample(nameof(Material.OutlinedButton), Material.OutlinedButton),
        SizedButtonSample(nameof(Material.TextButton), Material.TextButton),
        ActionSample(nameof(Material.AssistChip), Material.AssistChip),
        ActionSample(nameof(Material.ElevatedAssistChip), Material.ElevatedAssistChip),
        ActionSample(nameof(Material.SuggestionChip), Material.SuggestionChip),
        ActionSample(nameof(Material.ElevatedSuggestionChip), Material.ElevatedSuggestionChip),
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
            return Dux.Column(new UiFlexOptions(Spacing: 16),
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
                Material.Text(() => status.Value));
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
                        Alignment: new(-1, 1)),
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
                    _ => last.Value = GalleryText.Get("Changes saved")), new UiEdgeInsets(0, 172, 0, 0)),
                Material.Text(() => last.Value));
        }),
        ToggleSample(nameof(Material.ToggleButton), Material.ToggleButton, Actions),
        ToggleSample(nameof(Material.ElevatedToggleButton), Material.ElevatedToggleButton, Actions),
        ToggleSample(nameof(Material.FilledTonalToggleButton), Material.FilledTonalToggleButton, Actions),
        ToggleSample(nameof(Material.OutlinedToggleButton), Material.OutlinedToggleButton, Actions),
        IconToggleSample(nameof(Material.IconToggleButton), Material.IconToggleButton),
        IconToggleSample(nameof(Material.FilledIconToggleButton), Material.FilledIconToggleButton),
        IconToggleSample(nameof(Material.FilledTonalIconToggleButton), Material.FilledTonalIconToggleButton),
        IconToggleSample(nameof(Material.OutlinedIconToggleButton), Material.OutlinedIconToggleButton),
        ToggleSample(nameof(Material.InputChip), Material.InputChip, Actions),
        ToggleSample(nameof(Material.FilterChip), Material.FilterChip, Actions),
        ToggleSample(nameof(Material.ElevatedFilterChip), Material.ElevatedFilterChip, Actions),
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
                    Trailing: new(Shapes: new() { CheckedOutline = new(6, 0) },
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
                    { InteractionSource = interaction })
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
            ]), width: width.Value);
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
        ToggleSample(nameof(Material.Switch), static (label, value) => Material.Switch(label, value)),
        Demo(nameof(Material.TriStateCheckbox), Input, BindingDescription, () =>
        {
            var value = new UiState<bool?>(null);
            return Dux.Column(new UiFlexOptions(Spacing: 8),
                Material.TriStateCheckbox(GalleryText.Get("Downloaded only"), value.Binding),
                Material.Text(() => value.Value is null ? "null" : value.Value == true ? "true" : "false"));
        }),
        SliderSample(nameof(Material.Slider), static (label, value) => Material.Slider(label, value, 0, 1, .05f)),
        SliderSample(nameof(Material.VerticalSlider), static (label, value) => Material.VerticalSlider(label, value, 0, 1, .05f)),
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
                Panes(GalleryText.Get("Resize panes with the custom handle"), styled));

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
            return Dux.Column(new UiFlexOptions(Spacing: 8),
                Material.RangeSlider(GalleryText.Get("Match range"), range.Binding, 0, 1, .05f,
                    GalleryText.Get("Lower value"), GalleryText.Get("Upper value")),
                Material.Text(() => $"{range.Value.Lower:P0} – {range.Value.Upper:P0}"));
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
                new(SkipPartiallyExpanded: true, ShowDragHandle: false), session.Cancel,
                closeLabel: GalleryText.Get("Close"), expandLabel: GalleryText.Get("Expand sheet"));
            UiWidget CreateForm() => Dux.Column(new UiFlexOptions(Spacing: 12),
                Material.OutlinedTextField(GalleryText.Get("Demo username"), user.Binding,
                    new Material3TextFieldOptions(AutofillHint: DemoTextAutofill.UsernameHint, ToolbarLabels: toolbar)
                    { AutofillSuggestionLabel = GalleryText.Get("Use saved username") }, width: 320),
                Material.PrimaryTabRow(GalleryText.Get("Password mode"), passwordMode.Binding,
                    [GalleryText.Get("Sign in"), GalleryText.Get("Create password")]),
                Dux.PageSwitch(passwordMode,
                    () => Material.OutlinedSecureTextField(GalleryText.Get("Demo password"), password.Binding,
                        new Material3TextFieldOptions(AutofillHint: DemoTextAutofill.PasswordHint, ToolbarLabels: toolbar)
                        { AutofillSuggestionLabel = GalleryText.Get("Use saved password") }, width: 320),
                    () => Material.OutlinedSecureTextField(GalleryText.Get("New demo password"), password.Binding,
                        new Material3TextFieldOptions(AutofillHint: DemoTextAutofill.NewPasswordHint, ToolbarLabels: toolbar)
                        {
                            GeneratePassword = true,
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
        SearchSample(nameof(Material.SearchBar), static (label, value, submit, clear) => Material.SearchBar(label, value,
            submit, placeholder: label, clearLabel: clear)),
        Demo(nameof(Material.SearchInputField), Input, "Compare editable, read-only and disabled fields.", () =>
        {
            var query = new UiState<string>("");
            var code = new UiState<string>("AB123456");
            var notes = new UiState<string>("");
            var submitted = new UiState<string>("");
            var colors = new Material3TextFieldColors(
                Focused: new(Container: new UiColor(209, 239, 243), Text: new UiColor(15, 53, 63),
                    Placeholder: new UiColor(36, 79, 91), LeadingIcon: new UiColor(16, 100, 114), TrailingIcon: new UiColor(16, 100, 114)),
                Unfocused: new(Container: new UiColor(231, 246, 248), Text: new UiColor(15, 53, 63),
                    Placeholder: new UiColor(36, 79, 91), LeadingIcon: new UiColor(16, 100, 114), TrailingIcon: new UiColor(16, 100, 114)),
                Disabled: new(Container: new UiColor(225, 228, 229), Text: new UiColor(72, 80, 84),
                    Placeholder: new UiColor(72, 80, 84), LeadingIcon: new UiColor(72, 80, 84)),
                Cursor: new UiColor(16, 100, 114), SelectionBackground: new UiColor(173, 217, 226));
            return Dux.Column(new UiFlexOptions(Spacing: 12),
                Material.SearchInputField(GalleryText.Get("Search filters"), query.Binding,
                    placeholder: GalleryText.Get("File name"), clearLabel: GalleryText.Get("Clear search"), options: new(Colors: colors)),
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
                        LineLimits = new(1, 3)
                    })),
                Material.Text(() => submitted.Value));
        }) with { ApiText = "Material.SearchInputField · Material3SearchInputOptions · Material3TextFieldLineLimits · UiTextInputRules · UiTextDisplayGrouping · Material3TextFieldColors" },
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
                    ? Material.AppBarWithSearch(new Material3AppBarWithSearchColors(
                            SearchBarContainer: new UiColor(229, 244, 247), ScrolledSearchBarContainer: new UiColor(195, 231, 237),
                            AppBarContainer: new UiColor(53, 71, 81), ScrolledAppBarContainer: new UiColor(28, 81, 97),
                            NavigationIcon: new UiColor(234, 250, 254), ActionIcon: new UiColor(234, 250, 254)),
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
                    Material.ScrollableAppBars(bar, Dux.Column(new UiFlexOptions(Spacing: 4), folders),
                        Material3AppBarScrollMode.EnterAlways, reverseLayout, height: 300, allowMouseContentDrag: true)), width: 424);
            }
        }) with { ApiText = "Material.AppBarWithSearch · Material3AppBarWithSearchColors · Material.SearchInputField · Material.ScrollableAppBars · Material3AppBarScrollMode.EnterAlways · reverseLayout" },
        SearchResultsSample(nameof(Material.DockedSearchBar), static (label, value, open, results, clear) =>
            Material.DockedSearchBar(label, value, open, results, placeholder: label, clearLabel: clear)),
        StatefulSearchSample(nameof(Material.ExpandedDockedSearchBar),
            static (label, input, state, results, close) => Material.ExpandedDockedSearchBar(label, input, state,
                surface: new(DividerColor: new UiColor(97, 150, 161), ShadowElevation: 4), results, closeLabel: close),
            beforeResults: "surface: new(DividerColor: new UiColor(97, 150, 161), ShadowElevation: 4), ",
            extraApi: " · Material3SearchSurfaceOptions · DividerColor · ShadowElevation"),
        StatefulSearchSample(nameof(Material.ExpandedDockedSearchBarWithGap),
            static (label, input, state, results, close) => Material.ExpandedDockedSearchBarWithGap(label, input, state,
                surface: new(ResultsContainerColor: new UiColor(36, 72, 86), ResultsContentColor: new UiColor(242, 252, 255),
                    ShadowElevation: 6), results, gap: 8, closeLabel: close),
            beforeResults: "surface: new(ResultsContainerColor: new UiColor(36, 72, 86), ResultsContentColor: new UiColor(242, 252, 255), ShadowElevation: 6), ",
            extraArgument: "gap: 8, ",
            extraApi: " · Material3SearchSurfaceOptions · gap"),
        StatefulSearchSample(nameof(Material.ExpandedFullScreenSearchBar),
            static (label, input, state, results, close) => Material.ExpandedFullScreenSearchBar(label, input, state, results,
                window: new(AllowMouseBackGesture: true), closeLabel: close),
            extraArgument: "window: new(AllowMouseBackGesture: true), ", extraApi: " · Material3SearchWindowOptions",
            description: "Click the field or press Down to open search, then drag inward from either window edge to preview going back."),
        StatefulSearchSample(nameof(Material.ExpandedFullScreenContainedSearchBar),
            static (label, input, state, results, close) => Material.ExpandedFullScreenContainedSearchBar(label, input, state, results,
                window: new(AllowMouseBackGesture: true), closeLabel: close),
            extraArgument: "window: new(AllowMouseBackGesture: true), ", extraApi: " · Material3SearchWindowOptions",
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
                    width: 540, space: 2),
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
                    style with { Content = new(Icon: Material.Icon(Material3Symbol.Menu, 16)) }),
                 Material.SegmentedButton("disabled", GalleryText.Get("Notifications"), style, enabled: false)],
                width: 540, space: 2);
        }) with { ApiText = "Material.SegmentedButton · Material.SingleChoiceSegmentedButtonRow · Material3SurfacePolygon · Material3SegmentedButtonContent · Material3SegmentedButtonIconContent" },

        TabRowSample(nameof(Material.PrimaryTabRow), static (label, items, selected) => Material.PrimaryTabRow(label, items, selected)),
        TabRowSample(nameof(Material.SecondaryTabRow), static (label, items, selected) => Material.SecondaryTabRow(label, items, selected)),
        TabRowSample(nameof(Material.PrimaryScrollableTabRow), static (label, items, selected) =>
            Material.PrimaryScrollableTabRow(label, items, selected, GalleryText.Get("Previous tabs"), GalleryText.Get("Next tabs")), scroll: true),
        TabRowSample(nameof(Material.SecondaryScrollableTabRow), static (label, items, selected) =>
            Material.SecondaryScrollableTabRow(label, items, selected, GalleryText.Get("Previous tabs"), GalleryText.Get("Next tabs")), scroll: true),
        DestinationSample(nameof(Material.NavigationBar), Material.NavigationBar),
        DestinationSample(nameof(Material.ShortNavigationBar), Material.ShortNavigationBar),
        DestinationSample(nameof(Material.NavigationRail), Material.NavigationRail),
        DestinationSample(nameof(Material.WideNavigationRail), Material.WideNavigationRail),
        DestinationItemSample(nameof(Material.Tab), nameof(Material.PrimaryTabRow), Material.PrimaryTabRow,
            static (key, label, _) => Material.Tab(key, label), icon: false),
        DestinationItemSample(nameof(Material.LeadingIconTab), nameof(Material.PrimaryTabRow), Material.PrimaryTabRow,
            static (key, label, symbol) => Material.LeadingIconTab(key, label, symbol)),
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
                Material3AppBarAnimations? animations = null, bool nested = false)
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
                    mode, height: 300, animations: animations ?? new(),
                    bottomBar: bottom, hideBottomBarOnScroll: hideBottom, allowMouseContentDrag: true), width: 310);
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

            return Dux.Wrap(new UiWrapOptions(Spacing: 12, RunSpacing: 12),
                BuildPanel(GalleryText.Get("Pinned app bar"), Material3AppBarScrollMode.Pinned, hideBottom: true),
                BuildPanel(GalleryText.Get("Enter always"), Material3AppBarScrollMode.EnterAlways),
                BuildPanel(GalleryText.Get("Exit until collapsed"), Material3AppBarScrollMode.ExitUntilCollapsed),
                BuildPanel(GalleryText.Get("Custom app bar motion"), Material3AppBarScrollMode.EnterAlways, hideBottom: true,
                    animations: new(
                        Top: new(Fling: new(Material3AppBarDecay.Exponential, FrictionMultiplier: 2),
                            Snap: new(Material3AppBarSnap.Tween, DurationSeconds: .65f, Easing: UiAnimationEasing.InOutSine)),
                        Bottom: new(Material3AppBarMotion.SnapOnly, Snap: new(Stiffness: 300, DampingRatio: 1.4f)))),
                BuildPanel(GalleryText.Get("Nested scrolling"), Material3AppBarScrollMode.ExitUntilCollapsed,
                    hideBottom: true, nested: true), nestedPages);
        }) with { IsWidget = false, ApiText = "Material.ScrollableAppBars · Material.MediumTopAppBar · Dux.ScrollView" },
        CustomVerticalScrollSample(),
        TopBarSample(nameof(Material.LargeTopAppBar), static (title, navigation, actions) => Material.LargeTopAppBar(title, navigation, actions)),
        TopBarSample(nameof(Material.MediumFlexibleTopAppBar), static (title, navigation, actions) =>
            Material.MediumFlexibleTopAppBar(title, GalleryText.Get("Recent activity"), navigation, actions), subtitle: true),
        TopBarSample(nameof(Material.LargeFlexibleTopAppBar), static (title, navigation, actions) =>
            Material.LargeFlexibleTopAppBar(title, GalleryText.Get("Recent activity"), navigation, actions), subtitle: true),
        Demo(nameof(Material.TwoRowsTopAppBar), Navigation, SurfaceDescription, () =>
            Material.TwoRowsTopAppBar(GalleryText.Get("Material destinations"),
                Material.Text(GalleryText.Get("Recent activity")), subtitle: GalleryText.Get("All files"))),
        BottomBarSample(nameof(Material.BottomAppBar), Material.BottomAppBar),
        BottomBarSample(nameof(Material.FlexibleBottomAppBar), static (actions, fab) => Material.FlexibleBottomAppBar(actions, fab)),
        ToolbarSample(nameof(Material.AppBarRow), Material.AppBarRow),
        ToolbarSample(nameof(Material.AppBarColumn), Material.AppBarColumn),
        Demo(nameof(Material.AppBarOverflowIndicator), Navigation, "Compare a full app bar with one that moves actions into its overflow menu.", () =>
        {
            var selected = new UiState<string>("");
            var actions = new[] { GalleryText.Get("Apply"), GalleryText.Get("Reset"), GalleryText.Get("More options") };
            var label = GalleryText.Get("More app bar actions");
            return Dux.Column(new UiFlexOptions(Spacing: 8),
                Material.AppBarRow(label, actions, selected.Binding, width: 420),
                Material.AppBarRow(label, actions, selected.Binding, maxItemCount: 1, width: 216),
                Material.AppBarOverflowIndicator(label, actions, selected.Binding), Material.Text(() => selected.Value));
        }),
        Demo(nameof(Material.HorizontalFloatingToolbar), Navigation,
            "Collapse both toolbars to compare the actions that stay visible.", () =>
        {
            var expanded = new UiState<bool>(true);
            var status = new UiState<string>("");
            UiWidget Action(string label, Material3Symbol symbol) =>
                Material.IconButton(GalleryText.Get(label), symbol, () => status.Value = GalleryText.Get(label));
            return Dux.Column(new UiFlexOptions(Spacing: 12),
                Material.Switch(GalleryText.Get("Expand floating toolbars"), expanded.Binding),
                Material.HorizontalFloatingToolbar(GalleryText.Get("Toolbar with side actions"),
                    [Material.FilledTonalButton(GalleryText.Get("Apply"), () => status.Value = GalleryText.Get("Apply"))], expanded.Binding, new(
                        Leading: [Action("Reset", Material3Symbol.Close)],
                        Trailing: [Action("More options", Material3Symbol.More)],
                        ExpandedElevation: 6, CollapsedElevation: 2)),
                Material.HorizontalFloatingToolbar(GalleryText.Get("Toolbar with FAB"),
                    [Action("Apply", Material3Symbol.Check), Action("Reset", Material3Symbol.Close)], expanded.Binding, new(
                        FloatingActionButton: Material.FloatingActionButton(GalleryText.Get("Add"), Material3Symbol.Add,
                            () => status.Value = GalleryText.Get("Add")), Vibrant: true)),
                Material.HorizontalFloatingToolbar(GalleryText.Get("Toolbar with custom colors"),
                    [Material.Text(GalleryText.Get("Appearance")), Action("Apply", Material3Symbol.Check)], expanded.Binding, new(
                        ContainerColor: new UiColor(25, 72, 64), ContentColor: new UiColor(238, 246, 189))),
                Material.Text(() => status.Value));
        }),
        Demo(nameof(Material.ScrollableFloatingToolbar), Navigation,
            "Scroll each panel down and back up. Drag the second toolbar toward the edge to hide it.", () =>
        {
            var expanded = new UiState<bool>(true);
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
                Material.Text(GalleryText.Get("Hide at the bottom edge"), Material3TextStyle.TitleSmall),
                Material.ScrollableFloatingToolbar(
                    Material.HorizontalFloatingToolbar(GalleryText.Get("Filter options"),
                        [Tool("Apply", Material3Symbol.Check), Tool("Reset", Material3Symbol.Close)]),
                    ScrollContent(), new(Height: 192, ExpandCollapse: false,
                        ExitDirection: Material3FloatingToolbarExitDirection.Bottom, AllowMouseContentDrag: true)),
                Material.Text(() => status.Value));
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
                        [Material.FilledTonalButton(GalleryText.Get("Apply"), () => status.Value = GalleryText.Get("Apply"))], expanded.Binding, new(
                            Leading: [Action("Reset", Material3Symbol.Close)],
                            Trailing: [Action("More options", Material3Symbol.More)],
                            ExpandedElevation: 6, CollapsedElevation: 2,
                            Corners: new(TopStart: new(Radius: 26), TopEnd: new(Radius: 12),
                                BottomEnd: new(Radius: 26), BottomStart: new(Radius: 12)))),
                    Material.VerticalFloatingToolbar(GalleryText.Get("Toolbar with FAB"),
                        [Action("Apply", Material3Symbol.Check), Action("Reset", Material3Symbol.Close)], expanded.Binding, new(
                            FloatingActionButton: Material.FloatingActionButton(GalleryText.Get("Add"), Material3Symbol.Add,
                                () => status.Value = GalleryText.Get("Add")), FabPosition: Material3FloatingToolbarFabPosition.Start,
                            Vibrant: true))),
                Material.Text(() => status.Value));
        }),
        Demo(nameof(Material.Scaffold), Navigation, SurfaceDescription, () =>
            Material.Scaffold(Material.Text(GalleryText.Get("Recent activity")),
                topBar: Material.TopAppBar(GalleryText.Get("Material destinations")),
                bottomBar: Material.BottomAppBar(Material.Text(GalleryText.Get("All files"))), height: 280)),

        CardSample(nameof(Material.Card), Material.Card, Material.Card),
        CardSample(nameof(Material.ElevatedCard), Material.ElevatedCard, Material.ElevatedCard),
        CardSample(nameof(Material.OutlinedCard), Material.OutlinedCard, Material.OutlinedCard),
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
            var anchor = new UiState<Material3SwipeToDismissValue>(Material3SwipeToDismissValue.Settled);
            var settled = new UiState<Material3SwipeToDismissValue>(Material3SwipeToDismissValue.Settled);
            var fraction = new UiState<float>(0);
            var panel = Material.SwipeToDismissBox(
                Material.Card(GalleryText.Get("Recent activity"), Material.Text(GalleryText.Get("Swipe or press an arrow key"))),
                Material.Surface(Dux.Center(Material.Text(() => fraction.Value >= 0
                    ? GalleryText.Get("Start to end") : GalleryText.Get("End to start"))), padding: 12),
                anchor.Binding, GalleryText.Get("Swipe preview"), displacementFraction: fraction.Binding,
                keyHint: GalleryText.Get("Use an arrow key to dismiss and Escape to restore."), settledValue: settled.Binding);
            return Dux.Column(new UiFlexOptions(Spacing: 8), Dux.SizedBox(panel, width: 420),
                Material.OutlinedButton(GalleryText.Get("Restore card"), () => anchor.Value = Material3SwipeToDismissValue.Settled),
                Material.Text(() => settled.Value == Material3SwipeToDismissValue.Settled
                    ? GalleryText.Format("Swipe displacement {0:P0}", fraction.Value)
                    : GalleryText.Get("Card dismissed")));
        }) with { ApiText = "Material.SwipeToDismissBox · Material3SwipeToDismissValue · displacementFraction · settledValue" },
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
                    customViewport: true, appearance: new(Elevation: 6, MaxDistance: 100, Shape: new(sides: 6))),
                Preview(GalleryText.Get("Virtual list"), DemoScrollWidgets.RefreshList(activity)),
                Preview(GalleryText.Get("Virtual grid"), DemoScrollWidgets.RefreshGrid(GalleryText.Get("Row {0:N0}, column {1:N0}")))), Material.Text(() =>
                GalleryText.Format("Refresh requests: {0}", count.Value)),
                Material.OutlinedButton(GalleryText.Get("Finish refresh"), () => refreshing.Value = false));
        }) with { ApiText = "Material.PullToRefreshBox · Material3RefreshIndicatorOptions · Dux.VirtualList · Dux.VirtualGrid · distanceFraction" },
        CarouselSample(nameof(Material.HorizontalCenteredHeroCarousel),
            "Drag the carousel to watch each outline and border follow the visible card. Release slowly or quickly to compare which card comes into focus.",
            static (label, selected, cards) => Material.HorizontalCenteredHeroCarousel(label, selected, cards, width: 620,
                height: 220, itemSpacing: 8, contentPadding: 8), ""),
        CarouselSample(nameof(Material.HorizontalMultiBrowseCarousel),
            "Swipe a short distance to compare slow and fast release while keeping several cards in view.",
            static (label, selected, cards) => Material.HorizontalMultiBrowseCarousel(label, selected, cards, 198, width: 620,
                height: 190, itemSpacing: 8, contentPadding: 8), "198, ", 190),
        CarouselSample(nameof(Material.HorizontalUncontainedCarousel),
            "Swipe sideways and release. The cards coast and stop between items, and the outer padding appears at the ends.",
            static (label, selected, cards) => Material.HorizontalUncontainedCarousel(label, selected, cards, 220, width: 620,
                height: 190, itemSpacing: 8, contentPadding: 8), "220, ", 190),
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
                        ? UiFlowDirection.RightToLeft : UiFlowDirection.LeftToRight), provider);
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
                Material.Text(GalleryText.Get("Inherited title")),
                Material.ProvideTextStyle(Material.Text(GalleryText.Get("Nested body text")), Material3TextStyle.BodyLarge),
                Material.Text(GalleryText.Get("Explicit caption"), Material3TextStyle.LabelSmall)), Material3TextStyle.HeadlineMedium))
            with { IsWidget = false },
        Demo(nameof(Material.MaterialExpressiveTheme), Styles,
            "Compare the standard and expressive surfaces in the same color mode.", () =>
        {
            UiWidget Tile(string title) => Material.Surface(Dux.Column(new UiFlexOptions(Spacing: 8),
                Material.Text(title), Material.FilledTonalButton(GalleryText.Get("Apply"), () => { })), padding: 12);
            return Dux.Wrap(new UiWrapOptions(Spacing: 12, RunSpacing: 12),
                Tile(GalleryText.Get("Standard theme")),
                Material.MaterialExpressiveTheme(Tile(GalleryText.Get("Expressive theme"))));
        }) with { IsWidget = false, AllowsThemeComparison = true },
        Demo(nameof(Material.Text), Styles, "Compare the same text at the same width with and without Material letter spacing.", () =>
        {
            var sample = GalleryText.Get("Recent downloads include reports, images, and notes from this week.");
            UiWidget Preview(string heading, UiWidget text) => Dux.SizedBox(Material.Surface(
                Dux.Column(new UiFlexOptions(Spacing: 8), Material.Text(heading, Material3TextStyle.TitleSmall), text), padding: 12),
                width: 278);
            return Dux.Wrap(new UiWrapOptions(Spacing: 12, RunSpacing: 12),
                Preview(GalleryText.Get("Body large · Material tracking"), Material.Text(sample, Material3TextStyle.BodyLarge)),
                Preview(GalleryText.Get("Body large · Zero tracking"), Material.ProvideTextStyle(Material.Text(sample),
                    new UiTextDefaults(FontSize: 16, LineHeight: 24) { LetterSpacing = 0 })));
        }),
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
                Material.ListItem(GalleryText.Get("All files"), GalleryText.Get("Recent activity"), Material.Icon(Material3Symbol.Menu)),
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
        }) with { ApiText = "Material.ListItem · headlineContent · supportingContent · overlineContent · accessibleName · onLongClick · LongClickLabel · VerticalAlignment · PrecisionPointerSizing" },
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

        ProgressSample(nameof(Material.LinearProgressIndicator), Material.LinearProgressIndicator,
            static () => Material.LinearProgressIndicator(reducedMotion: false)),
        ProgressSample(nameof(Material.CircularProgressIndicator), Material.CircularProgressIndicator,
            static () => Material.CircularProgressIndicator(reducedMotion: false)),
        ProgressSample(nameof(Material.LinearWavyProgressIndicator), static value => Material.LinearWavyProgressIndicator(value),
            static () => Material.LinearWavyProgressIndicator(reducedMotion: false)),
        ProgressSample(nameof(Material.CircularWavyProgressIndicator), static value => Material.CircularWavyProgressIndicator(value),
            static () => Material.CircularWavyProgressIndicator(reducedMotion: false)),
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
            var status = new UiState<string>("");
            return Dux.Column(new UiFlexOptions(Spacing: 12),
                Dux.Wrap(new UiWrapOptions(Spacing: 8, RunSpacing: 8),
                    Material.Button(GalleryText.Get("Short notification"), () => host.ShowSnackbar(GalleryText.Get("Changes saved"))),
                    Material.Button(GalleryText.Get("Long notification"), () => host.ShowSnackbar(GalleryText.Get("Changes saved"),
                        duration: Material3SnackbarDuration.Long)),
                    Material.Button(GalleryText.Get("Notification with an action"), () => host.ShowSnackbar(GalleryText.Get("Changes saved"),
                        actionLabel: GalleryText.Get("Undo"), onAction: () => status.Value = GalleryText.Get("Filters reset."),
                        dismissLabel: GalleryText.Get("Close"))),
                    Material.TextButton(GalleryText.Get("Close"), host.Dismiss)),
                Material.SnackbarHost(host, data => Material.Snackbar(data, new Material3SnackbarOptions(CornerRadius: 14)),
                    options: new Material3SnackbarOptions(AccessibilityDismissLabel: GalleryText.Get("Dismiss toast"))),
                Material.Text(() => status.Value));
        }) with { ApiText = "Material.SnackbarHost · Material3SnackbarData · Material3SnackbarHostState.ShowSnackbar · Material3SnackbarDuration" },
        OverlaySample(nameof(Material.BasicAlertDialog), static (title, open, body) => Material.BasicAlertDialog(title, open, body)),
        OverlaySample(nameof(Material.AlertDialog), static (title, open, body) => Material.AlertDialog(title, open, body,
            GalleryText.Get("Apply"), () => { }, GalleryText.Get("Cancel")), dialogActions: true),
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
                        ContentInsets: new(Left: 16, Top: 8, Right: 16, Bottom: 12))
                    { WindowInsets = windowInsets, AllowMouseBackGesture = true }, onDismiss: () => dismissals.Value++,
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
            var position = new UiState<Material3SheetValue>(Material3SheetValue.PartiallyExpanded);
            var clicks = new UiState<int>(0);
            var details = new System.Collections.Generic.List<UiSizedBox>();
            var notices = new System.Collections.Generic.List<Material3SnackbarHostState>();
            UiWidget MakeSheet(string label, Material3SheetSurfaceOptions? surface)
            {
                var filters = Enumerable.Range(1, 5).Select(i => Material.ListItem(
                    GalleryText.Format("Activity {0}", i), GalleryText.Get("Recent activity"))).ToArray();
                var detail = Dux.SizedBox(Material.Text(GalleryText.Get("Recent activity")), height: 24);
                details.Add(detail);
                var snackbar = new Material3SnackbarHostState();
                notices.Add(snackbar);
                return Material.BottomSheetScaffold(
                    Dux.Padding(Dux.Column(new UiFlexOptions(Spacing: 12),
                        Material.OutlinedButton(GalleryText.Get("Update background"), () => clicks.Value++),
                        Material.Text(() => GalleryText.Format("Background updates: {0}", clicks.Value))), new UiEdgeInsets(12)),
                    Dux.Padding(Dux.Column(new UiFlexOptions(Spacing: 8),
                        Dux.ScrollView(Dux.Column(new UiFlexOptions(), filters), new(Height: 112)),
                        detail), new UiEdgeInsets(16)),
                    position.Binding, topBar: Material.TopAppBar(label), snackbarHost: Material.SnackbarHost(snackbar),
                    options: new(Height: 355, PeekHeight: 88, MaxWidth: 480, AllowHidden: true,
                        AccessibilityLabel: label, Surface: surface,
                        ContentInsets: surface is null ? null : new(Left: 10, Top: 6, Right: 10, Bottom: 8)),
                    expandLabel: GalleryText.Get("Expand sheet"), collapseLabel: GalleryText.Get("Collapse sheet"),
                    hideLabel: GalleryText.Get("Hide sheet"), dragHandle: surface is null ? null : SheetHandle());
            }

            return Dux.Column(new UiFlexOptions(Spacing: 8),
                Dux.Wrap(new UiWrapOptions(Spacing: 8, RunSpacing: 6),
                    Material.OutlinedButton(GalleryText.Get("Show sheet"), () => position.Value = Material3SheetValue.PartiallyExpanded),
                    Material.OutlinedButton(GalleryText.Get("Expand sheet"), () => position.Value = Material3SheetValue.Expanded),
                    Material.OutlinedButton(GalleryText.Get("Hide sheet"), () => position.Value = Material3SheetValue.Hidden),
                    Material.OutlinedButton(GalleryText.Get("Show a snackbar"), () =>
                    {
                        foreach (var snackbar in notices)
                            snackbar.Show(GalleryText.Get("Changes saved"), seconds: 8);
                    }),
                    Material.OutlinedButton(GalleryText.Get("Change content height"), () =>
                    {
                        foreach (var detail in details)
                            detail.Options = detail.Options with { Height = detail.Options.Height == 24 ? 88 : 24 };
                    })),
                Dux.Row(new UiFlexOptions(Spacing: 16),
                    Dux.Expanded(MakeSheet(GalleryText.Get("Standard sheet motion"), null)),
                    Dux.Expanded(Material.MaterialExpressiveTheme(MakeSheet(GalleryText.Get("Expressive sheet motion"),
                        new(TopCornerRadius: 12, ContainerColor: new(218, 237, 247),
                            ContentColor: new(20, 56, 65), ShadowElevation: 4))))));
        }) with { ApiText = "Material.BottomSheetScaffold · Material.SnackbarHost · Material3SnackbarHostState.Show" },
        Demo(nameof(Material.ModalBottomSheet), Feedback,
            "Open the sheet fully and drag inward from either edge of the window. A short drag cancels. A longer drag first lowers the sheet and then closes it on the next gesture.", () =>
        {
            var position = new UiState<Material3SheetValue>(Material3SheetValue.Hidden);
            var customPosition = new UiState<Material3SheetValue>(Material3SheetValue.Hidden);
            var insetPosition = new UiState<Material3SheetValue>(Material3SheetValue.Hidden);
            var dismissals = new UiState<int>(0);
            UiWidget MakeModal(string title, UiState<Material3SheetValue> state, Material3ModalBottomSheetOptions options)
            {
                var note = new UiState<string>(string.Empty);
                var entries = Enumerable.Range(1, 12).Select(i => Material.ListItem(
                    GalleryText.Format("Activity {0}", i), GalleryText.Get("Recent activity"))).ToArray();
                var body = Dux.Column(new UiFlexOptions(),
                    [Material.OutlinedTextField(GalleryText.Get("Sheet note"), note.Binding), ..entries]);
                return Material.ModalBottomSheet(title, state.Binding, body,
                    options with { AllowMouseBackGesture = true }, onDismiss: () => dismissals.Value++,
                    closeLabel: GalleryText.Get("Close"), expandLabel: GalleryText.Get("Expand sheet"),
                    dragHandle: options.ContentInsets is null ? null : SheetHandle());
            }

            return Dux.Column(new UiFlexOptions(Spacing: 8),
                Dux.Wrap(new UiWrapOptions(Spacing: 8, RunSpacing: 6),
                    Material.OutlinedButton(GalleryText.Get("Show sheet"), () => position.Value = Material3SheetValue.PartiallyExpanded),
                    Material.OutlinedButton(GalleryText.Get("Expand sheet"), () => position.Value = Material3SheetValue.Expanded),
                    Material.OutlinedButton(GalleryText.Get("Open custom sheet"), () => customPosition.Value = Material3SheetValue.PartiallyExpanded),
                    Material.OutlinedButton(GalleryText.Get("Preview window insets"), () => insetPosition.Value = Material3SheetValue.Expanded)),
                Material.Text(() => GalleryText.Format("Completed dismissals: {0}", dismissals.Value)),
                MakeModal(GalleryText.Get("Recent activity"), position, new(MaxWidth: 560)),
                MakeModal(GalleryText.Get("Custom sheet surface"), customPosition, new(MaxWidth: 560,
                    Surface: new(TopCornerRadius: 16, ContainerColor: new(233, 228, 244), ContentColor: new(61, 40, 82)),
                    ScrimColor: new(22, 10, 46, 105), ContentInsets: new(Left: 8, Top: 8, Right: 8, Bottom: 12))),
                MakeModal(GalleryText.Get("Simulated system bar and keyboard"), insetPosition, new(MaxWidth: 560)
                { WindowInsets = new(Top: 60, Bottom: 180) }));
        }) with { ApiText = "Material.ModalBottomSheet · onDismiss · Material3ModalBottomSheetOptions.WindowInsets · AllowMouseBackGesture" },
        OverlaySample(nameof(Material.ModalDrawerSheet), static (title, open, body) => Material.ModalDrawerSheet(title, open, body, closeLabel: GalleryText.Get("Close")),
            Navigation, closeLabel: true),
        OverlaySample(nameof(Material.DismissibleDrawerSheet), static (title, open, body) => Material.DismissibleDrawerSheet(title, open, body, closeLabel: GalleryText.Get("Close")),
            Navigation, closeLabel: true),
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
            return Dux.Column(new UiFlexOptions(Spacing: 8),
                Material.DropdownMenu(GalleryText.Get("Filter options"),
                    [GalleryText.Get("All files"), GalleryText.Get("Recent activity")], selected.Binding),
                Material.Text(() => selected.Value));
        }),
        Demo(nameof(Material.DropdownMenuItem), Navigation, "Open the menu to see widgets in the label, supporting, leading, and trailing slots.", () => Material.DropdownMenu(GalleryText.Get("Filter options"),
            Material.DropdownMenuGroup(GalleryText.Get("Material destinations"),
                Material.DropdownMenuItem("recent", GalleryText.Get("Recent activity"),
                    new Material3MenuItemOptions(ContentPadding: new UiEdgeInsets(14, 10))) with
                {
                    Slots = new(Label: Material.Text(GalleryText.Get("Recent activity"), Material3TextStyle.TitleSmall),
                        Supporting: Material.Text(GalleryText.Get("All files")), Leading: Material.Icon(Material3Symbol.Menu, 20),
                        Trailing: Material.Badge("3"))
                },
                Material.DropdownMenuItem("disabled", GalleryText.Get("Downloaded only"), enabled: false)), _ => { }))
            with { ApiText = "Material.DropdownMenuItem · UiMenuItemOption.Slots · UiMenuItemSlots" },
        Demo(nameof(Material.DropdownMenuPopup), Navigation, "Open the pointer menu and keep typing in the field. Click an item to choose it.", () =>
        {
            var selection = new UiState<string>("");
            var text = new UiState<string>("");
            return Dux.Column(new UiFlexOptions(Spacing: 8), Dux.Wrap(new(Spacing: 8, RunSpacing: 8),
                    Menu(GalleryText.Get("Animated menu"), reducedMotion: false),
                    Menu(GalleryText.Get("Reduced motion"), reducedMotion: true),
                    Menu(GalleryText.Get("Custom menu surface"), reducedMotion: false,
                        new(Corners: new(TopStart: new(Radius: 4), TopEnd: new(Radius: 20),
                            BottomStart: new(Radius: 20), BottomEnd: new(Radius: 4)), Border: new(1), ShadowElevation: 6),
                        new(Position: Material3MenuAnchorPosition.End, OffsetX: 6)),
                    Menu(GalleryText.Get("Keep menu open"), reducedMotion: false,
                        popup: new(DismissOnOutsidePress: false, DismissOnEscape: false))),
                Material.Text(() => selection.Value),
                Material.OutlinedTextField(GalleryText.Get("Type with the menu open"), text.Binding, width: 280),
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
                        new Material3MenuGroupOptions(Position: Material3MenuGroupPosition.Leading),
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
            var location = new UiState<string?>(null);
            var foldersOpen = new UiState<bool>(false);
            var folderOffset = new UiState<float>(0);
            var folderTarget = new UiState<float>(0);
            var folderMaximum = new UiState<float>(0);
            var folders = Enumerable.Range(1, 30)
                .Select(number => new UiSelectOption(number.ToString(), GalleryText.Format("Folder {0}", number))).ToArray();
            return Dux.Column(new UiFlexOptions(Spacing: 10),
                Material.ExposedDropdownMenuBox(GalleryText.Get("Filter options"), selected.Binding, menu,
                    expandLabel: GalleryText.Get("More options")),
                Material.ExposedDropdownMenuBox(GalleryText.Get("Unavailable choices"), unavailable.Binding,
                    Material.ExposedDropdownMenu([new("downloads", GalleryText.Get("Downloaded only"), false),
                        new("recent", GalleryText.Get("Recent activity"), false)])),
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
            var primaryEnabled = new UiState<bool>(true);
            var secondaryEnabled = new UiState<bool>(true);
            var folders = Enumerable.Range(1, 18)
                .Select(index => new UiSelectOption($"folder{index}", GalleryText.Format("Folder {0}", index)));
            var menu = Material.ExposedDropdownMenu(
                [new UiSelectOption("all", GalleryText.Get("All files")), new UiSelectOption("recent", GalleryText.Get("Recent activity")),
                 new UiSelectOption("downloaded", GalleryText.Get("Downloaded only"), Enabled: false), .. folders]);
            return Dux.Column(new UiFlexOptions(Spacing: 8),
                Dux.Wrap(new(Spacing: 12, RunSpacing: 8),
                    Material.Switch(GalleryText.Get("Open from the input field"), primaryEnabled.Binding),
                    Material.Switch(GalleryText.Get("Open from the arrow"), secondaryEnabled.Binding)),
                Material.ExposedDropdownMenuBox(GalleryText.Get("Search filters"), text.Binding, selected.Binding,
                    menu, outlined: true, expandLabel: GalleryText.Get("More options"),
                    anchors: new(PrimaryEnabledState: primaryEnabled.Binding, SecondaryEnabledState: secondaryEnabled.Binding)));
        }) with { ApiText = "Material.ExposedDropdownMenuBox · Material.ExposedDropdownMenu · Material3ExposedMenuAnchors · UiSelectOption" },
        Demo(nameof(Material.CheckableDropdownMenuItem), Navigation, BindingDescription, () =>
        {
            var selected = new UiState<bool>(false);
            var disabled = new UiState<bool>(true);
            return Dux.Column(new UiFlexOptions(Spacing: 8),
                Material.DropdownMenu(GalleryText.Get("Filter options"),
                    Material.DropdownMenuGroup(GalleryText.Get("Notifications"),
                        Material.CheckableDropdownMenuItem("notifications", GalleryText.Get("Notifications"), selected.Binding,
                            new Material3MenuItemOptions(), supportingText: GalleryText.Get("Recent activity")) with
                        { Slots = new(Leading: Material.Icon(Material3Symbol.Menu, 18), SelectedLeading: Material.Icon(Material3Symbol.Check, 22)) },
                        Material.CheckableDropdownMenuItem("downloaded", GalleryText.Get("Downloaded only"), disabled.Binding,
                            enabled: false)), _ => { }),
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

        CalendarSample<DateOnly>(nameof(Material.DatePicker), "Date selection", Material.DatePicker),
        CalendarSample<UiCalendarDateRange>(nameof(Material.DateRangePicker), "Date range", Material.DateRangePicker),
        Demo(nameof(Material.DatePickerDialog), Time, OverlayDescription, () =>
        {
            var open = new UiState<bool>(false);
            var selected = new UiState<DateOnly?>(null);
            return Dux.Column(new UiFlexOptions(Spacing: 8), Material.Button(GalleryText.Get("Open a dialog"), () => open.Value = true),
                Material.DatePickerDialog(GalleryText.Get("Date selection"), open.Binding,
                    Material.DatePicker(GalleryText.Get("Date selection"), selected.Binding), GalleryText.Get("Apply"), () => { }, GalleryText.Get("Cancel")));
        }),
        TimeSample(nameof(Material.TimePicker), static value => Material.TimePicker(value, hourLabel: GalleryText.Get("Hours"), minuteLabel: GalleryText.Get("Minutes"))),
        TimeSample(nameof(Material.TimeInput), static value => Material.TimeInput(value, hourLabel: GalleryText.Get("Hours"), minuteLabel: GalleryText.Get("Minutes"))),
        TimeSample(nameof(Material.TimeScroll), static value => Material.TimeScroll(value, hourLabel: GalleryText.Get("Hours"), minuteLabel: GalleryText.Get("Minutes"))),
        Demo(nameof(Material.ScrollField), Time, BindingDescription, () =>
        {
            var minutes = new UiState<int>(25);
            return Material.ScrollField(GalleryText.Get("Minutes"), minutes.Binding, 0, 59, wrap: true);
        }),
        TimeDialogSample(nameof(Material.TimePickerDialog), static (title, open, picker, apply, confirm, cancel) =>
            Material.TimePickerDialog(title, open, picker, apply, confirm, cancel)),
        TimeDialogSample(nameof(Material.VibrantTimePickerDialog), static (title, open, picker, apply, confirm, cancel) =>
            Material.VibrantTimePickerDialog(title, open, picker, apply, confirm, cancel)),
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

    private static MaterialWidgetExample CalendarSample<T>(string name, string label,
        Func<string, UiBinding<T?>, UiCalendarOptions, UiWidget> create) where T : struct
        => new(name, Time, DateDescription, () =>
        {
            var culture = GalleryCalendarCulture.Create("gallery");
            var labels = GalleryCalendarCulture.CalendarLabels;
            var localizedLabel = GalleryText.Get(label);
            var selected = new UiState<T?>(null);
            var preview = create(localizedLabel, selected.Binding, new(System: culture, Labels: labels));
            var source = $$"""
                {{Imports}}

                var selected = new UiState<{{typeof(T).Name}}?>(null);
                var options = new UiCalendarOptions(
                    System: {{GalleryCalendarCulture.SystemSource(culture, "gallery")}},
                    Labels: {{GalleryCalendarCulture.CalendarLabelsSource(labels)}});
                var example = Material.{{name}}({{GallerySample.String(localizedLabel)}}, selected.Binding, options);
                """;
            return WithSource(preview, GallerySample.InlineCode(source, localize: false));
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
            return Dux.Column(new UiFlexOptions(Spacing: 16),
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
                Material.Text(() => pressed.Value));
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
        var example = Dux.Column(new UiFlexOptions(Spacing: 16),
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
            Material.Text(() => pressed.Value));
        """) with { ApiText = $"Material.{name} · Material3ButtonOptions · Material3ButtonSize · Material3ButtonShapes · Material3SurfacePolygon · Material3ButtonCornerKind · UiInteractionSource · Material3ButtonColors · Material3SurfaceBorder · UiEdgeInsets" };

    private static MaterialWidgetExample ActionSample(string name, Func<string, Action, UiWidget> factory)
        => ActionSample(name, (label, onClick) => factory(label, onClick), "");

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
                    Create("Extra small", new(Material3ButtonSize.ExtraSmall)),
                    Create("Small", new(Material3ButtonSize.Small)),
                    Create("Medium", new(Material3ButtonSize.Medium)),
                    Create("Large", new(Material3ButtonSize.Large)),
                    Create("Extra large", new(Material3ButtonSize.ExtraLarge))),
                Dux.Wrap(new UiWrapOptions(Spacing: 12, RunSpacing: 8),
                    Create("Narrow icon button", new(Width: Material3IconButtonWidth.Narrow)),
                    Create("Wide", new(Width: Material3IconButtonWidth.Wide)),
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
                Create(GalleryText.Get("Extra small"), new(Material3ButtonSize.ExtraSmall)),
                Create(GalleryText.Get("Small"), new(Material3ButtonSize.Small)),
                Create(GalleryText.Get("Medium"), new(Material3ButtonSize.Medium)),
                Create(GalleryText.Get("Large"), new(Material3ButtonSize.Large)),
                Create(GalleryText.Get("Extra large"), new(Material3ButtonSize.ExtraLarge))),
            Dux.Wrap(new UiWrapOptions(Spacing: 12, RunSpacing: 8),
                Create(GalleryText.Get("Narrow icon button"), new(Width: Material3IconButtonWidth.Narrow)),
                Create(GalleryText.Get("Wide"), new(Width: Material3IconButtonWidth.Wide)),
                Create(GalleryText.Get("Square corners"), new() { Shapes = new(Material3ButtonShapePreset.Square) }),
                Create(GalleryText.Get("Custom button outline"), new(Material3ButtonSize.Medium) { Shapes = outlines }),
                Create(GalleryText.Get("Unavailable"), new() { Enabled = false })),
            Material.Text(() => {{(isToggle ? "state.Value ? GalleryText.Get(\"Selected\") : GalleryText.Get(\"Not selected\")" : "status.Value")}}));
        """) with { ApiText = $"Material.{name} · Material3IconButtonOptions · Material3IconButtonWidth · Material3IconButtonShapes · Material3SurfacePolygon · Material3IconButtonColors · UiInteractionSource" };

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

    private static MaterialWidgetExample SliderSample(string name, Func<string, UiBinding<float>, UiWidget> factory)
        => FromSnippet(name, Input, BindingDescription, () =>
        {
            var value = new UiState<float>(.35f);
            return Dux.Column(new UiFlexOptions(Spacing: 8), factory(GalleryText.Get("Match threshold"), value.Binding),
                Material.Text(() => $"{value.Value:P0}"));
        }, $$"""
        var value = new UiState<float>(.35f);
        var control = Material.{{name}}(GalleryText.Get("Match threshold"), value.Binding, 0, 1, .05f);
        var example = Dux.Column(new UiFlexOptions(Spacing: 8), control, Material.Text(() => $"{value.Value:P0}"));
        """);

    private static MaterialWidgetExample FieldSample(string name,
        Func<string, UiBinding<string>, Material3TextFieldOptions, string, string, UiWidget, UiBinding<bool>?, UiWidget> factory,
        bool masked = false)
    {
        var label = masked ? "Masked input" : "Search filters";
        var hint = masked ? "Enter an access code" : "Enter a file name";
        var supporting = masked ? "The last character you type is visible briefly." : "Typed letters are stored in uppercase.";
        var prefix = masked ? "Code" : "Name";
        var suffix = masked ? null : "Contains";
        var clearLabel = masked ? "Clear access code" : "Clear search";
        var referenceUsesMultipleLines = name == nameof(Material.OutlinedTextField);
        var referenceValue = referenceUsesMultipleLines ? "AB12345678\nCD98765432" : "AB12345678";
        var referenceGradient = referenceUsesMultipleLines ? Material3AutofillGradientKind.Sweep : Material3AutofillGradientKind.Radial;
        var referenceRadius = referenceUsesMultipleLines ? (float?)null : 92;
        var layoutSource = masked ? """

        var touchHelp = Material.Text(GalleryText.Get("Right-click an input or press Shift+F10 to open its editing menu.") + "\n" +
            GalleryText.Get("Tap the cursor handle and choose Autofill to insert the demo value. The highlight stays until the value changes."));
        var example = Dux.Column(new UiFlexOptions(Spacing: 8), validation, fields,
            Material.Switch(GalleryText.Get("Show access code"), show.Binding), touchHelp);
        """ : $$"""

        var reference = new UiState<string>({{GallerySample.String(referenceValue)}});
        var formatted = Material.{{name}}(GalleryText.Get("Reference code"), reference.Binding,
            new Material3TextFieldOptions({{(referenceUsesMultipleLines ? "LineLimits: new(MinLines: 2, MaxLines: 3), " : "")}}DisplayGrouping: new(GroupSize: 4, Separator: "-"), ToolbarLabels: toolbarLabels, AutofillHint: "demo.reference",
                AutofillHighlightGradient: new(new(255, 215, 93, 88), new(157, 216, 175, 77), new(105, 196, 242, 88),
                    Kind: Material3AutofillGradientKind.{{referenceGradient}}{{(referenceRadius.HasValue ? ", Radius: " + GallerySample.Number(referenceRadius) : "")}})), width: 320,
            placeholder: GalleryText.Get("Enter a reference code"), supportingText: GalleryText.Get("The display, clipboard, and screen reader include hyphens. The saved code stays the same."),
            trailingContent: Material.IconButton(GalleryText.Get("Clear"), Material3Symbol.Close, () => reference.Value = ""));
        var notes = new UiState<string>("");
        var multiline = Material.{{name}}(GalleryText.Get("Notes"), notes.Binding,
            new Material3TextFieldOptions(LineLimits: new(MinLines: 2, MaxLines: 4), ToolbarLabels: toolbarLabels, AutofillHint: "demo.reference",
                AutofillHighlightBrush: new([
                    new(Color: new(72, 103, 195, 42)),
                    new(Gradient: new(StartX: 30, StartY: 8, EndX: 95, EndY: 34, TileMode: UiGradientTileMode.Mirror,
                        Stops: [new(new(255, 215, 93, 88), 0), new(new(230, 130, 220, 88), .32f),
                            new(new(157, 216, 175, 88), .32f), new(new(105, 196, 242, 88), .76f), new(new(102, 145, 244, 88), 1)]),
                        BlendMode: UiBrushBlendMode.Multiply)])), width: 320,
            placeholder: GalleryText.Get("Enter a few lines of notes"),
            supportingText: GalleryText.Get("The input grows up to four lines, then scrolls."),
            trailingContent: Material.IconButton(GalleryText.Get("Clear"), Material3Symbol.Close, () => notes.Value = ""));
        var checkerValue = new UiState<string>("");
        var checker = Material.{{name}}(GalleryText.Get("Checker highlight"), checkerValue.Binding,
            new Material3TextFieldOptions(ToolbarLabels: toolbarLabels, AutofillHint: "demo.reference",
                AutofillHighlightBrush: new(Checker: new(new(255, 215, 93, 80), new(105, 196, 242, 100),
                    CellSize: 20, RotationDegrees: 15, OffsetX: 4))), width: 320,
            trailingContent: Material.IconButton(GalleryText.Get("Clear"), Material3Symbol.Close, () => checkerValue.Value = ""));
        var touchHelp = Material.Text(GalleryText.Get("Right-click an input or press Shift+F10 to open its editing menu.") + "\n" +
            GalleryText.Get("Tap the cursor handle and choose Autofill to insert the demo value. The highlight stays until the value changes."));
        var example = Dux.Column(new UiFlexOptions(Spacing: 12), validation, fields, touchHelp, formatted, multiline, checker);
        """;
        return FromSnippet(name, Input, "Compare standard and tonal inputs. Focus either one or toggle the error state.", () =>
        {
            var value = new UiState<string>(masked ? "DEMO-1234" : "");
            var invalid = new UiState<bool>(false);
            var validation = Material.Switch(GalleryText.Get("Show validation error"), invalid.Binding);
            var show = masked ? new UiState<bool>(false) : null;
            var toolbarLabels = new Material3TextToolbarLabels(GalleryText.Get("Text editing"), GalleryText.Get("Cut"),
                GalleryText.Get("Copy"), GalleryText.Get("Paste"), GalleryText.Get("Select all"), GalleryText.Get("Autofill"));
            var options = new Material3TextFieldOptions(Prefix: GalleryText.Get(prefix),
                Suffix: suffix is null ? null : GalleryText.Get(suffix), LeadingIcon: Material3Symbol.Menu, AlwaysMinimized: masked,
                ObfuscationMode: masked ? UiTextObfuscationMode.RevealLastTyped : UiTextObfuscationMode.System,
                InputRules: masked ? null : new(LetterCase: UiTextInputCase.Uppercase), InvalidState: invalid.Binding,
                ToolbarLabels: toolbarLabels, AutofillHint: masked ? "demo.access-code" : null);
            var clear = Material.IconButton(GalleryText.Get(clearLabel), Material3Symbol.Close, () => value.Value = "");
            var field = factory(GalleryText.Get(label), value.Binding, options, GalleryText.Get(hint), GalleryText.Get(supporting), clear,
                show?.Binding);
            var tonal = factory(GalleryText.Get("Tonal input"), value.Binding,
                options with { ColorStyle = Material3TextFieldColorStyle.Tonal, LabelPosition = Material3TextFieldLabelPosition.Inside },
                GalleryText.Get(hint), GalleryText.Get(supporting),
                Material.IconButton(GalleryText.Get("Clear tonal input"), Material3Symbol.Close, () => value.Value = ""), show?.Binding);
            var fields = Dux.Wrap(new UiWrapOptions(Spacing: 12, RunSpacing: 8), field, tonal);
            if (show is not null)
                return Dux.Column(new UiFlexOptions(Spacing: 8), validation, fields,
                    Material.Switch(GalleryText.Get("Show access code"), show.Binding),
                    Material.Text(GalleryText.Get("Right-click an input or press Shift+F10 to open its editing menu.") + "\n" +
            GalleryText.Get("Tap the cursor handle and choose Autofill to insert the demo value. The highlight stays until the value changes.")));
            var reference = new UiState<string>(referenceValue);
            var formatted = factory(GalleryText.Get("Reference code"), reference.Binding,
                new(LineLimits: referenceUsesMultipleLines ? new(MinLines: 2, MaxLines: 3) : null,
                    DisplayGrouping: new(GroupSize: 4, Separator: "-"), ToolbarLabels: toolbarLabels, AutofillHint: "demo.reference",
                    AutofillHighlightGradient: new(new(255, 215, 93, 88), new(157, 216, 175, 77), new(105, 196, 242, 88),
                        Kind: referenceGradient, Radius: referenceRadius)),
                GalleryText.Get("Enter a reference code"), GalleryText.Get("The display, clipboard, and screen reader include hyphens. The saved code stays the same."),
                Material.IconButton(GalleryText.Get("Clear"), Material3Symbol.Close, () => reference.Value = ""), null);
            var notes = new UiState<string>("");
            var multiline = factory(GalleryText.Get("Notes"), notes.Binding,
                new(LineLimits: new(MinLines: 2, MaxLines: 4), ToolbarLabels: toolbarLabels, AutofillHint: "demo.reference",
                    AutofillHighlightBrush: new([
                        new(Color: new(72, 103, 195, 42)),
                        new(Gradient: new(StartX: 30, StartY: 8, EndX: 95, EndY: 34, TileMode: UiGradientTileMode.Mirror,
                            Stops: [new(new(255, 215, 93, 88), 0), new(new(230, 130, 220, 88), .32f),
                                new(new(157, 216, 175, 88), .32f), new(new(105, 196, 242, 88), .76f), new(new(102, 145, 244, 88), 1)]),
                            BlendMode: UiBrushBlendMode.Multiply)])),
                GalleryText.Get("Enter a few lines of notes"), GalleryText.Get("The input grows up to four lines, then scrolls."),
                Material.IconButton(GalleryText.Get("Clear"), Material3Symbol.Close, () => notes.Value = ""), null);
            var checkerValue = new UiState<string>("");
            var checker = factory(GalleryText.Get("Checker highlight"), checkerValue.Binding,
                new(ToolbarLabels: toolbarLabels, AutofillHint: "demo.reference",
                    AutofillHighlightBrush: new(Checker: new(new(255, 215, 93, 80), new(105, 196, 242, 100),
                        CellSize: 20, RotationDegrees: 15, OffsetX: 4))), "", "",
                Material.IconButton(GalleryText.Get("Clear"), Material3Symbol.Close, () => checkerValue.Value = ""), null);
            var touchHelp = Material.Text(GalleryText.Get("Right-click an input or press Shift+F10 to open its editing menu.") + "\n" +
            GalleryText.Get("Tap the cursor handle and choose Autofill to insert the demo value. The highlight stays until the value changes."));
            return Dux.Column(new UiFlexOptions(Spacing: 12), validation, fields, touchHelp, formatted, multiline, checker);
        }, $$"""
        var value = new UiState<string>({{GallerySample.String(masked ? "DEMO-1234" : "")}});
        var invalid = new UiState<bool>(false);
        var validation = Material.Switch(GalleryText.Get("Show validation error"), invalid.Binding);
        var toolbarLabels = new Material3TextToolbarLabels(GalleryText.Get("Text editing"), GalleryText.Get("Cut"),
            GalleryText.Get("Copy"), GalleryText.Get("Paste"), GalleryText.Get("Select all"), GalleryText.Get("Autofill"));
        {{(masked ? "var show = new UiState<bool>(false);\n" : "")}}var options = new Material3TextFieldOptions(Prefix: GalleryText.Get("{{prefix}}"),
            {{(suffix is null ? "" : "Suffix: GalleryText.Get(\"" + suffix + "\"), ")}}LeadingIcon: Material3Symbol.Menu{{(masked ? ", AlwaysMinimized: true,\n    ObfuscationMode: UiTextObfuscationMode.RevealLastTyped" : ",\n    InputRules: new(LetterCase: UiTextInputCase.Uppercase)")}},
            InvalidState: invalid.Binding, ToolbarLabels: toolbarLabels{{(masked ? ", AutofillHint: \"demo.access-code\"" : "")}});
        var clear = Material.IconButton(GalleryText.Get("{{clearLabel}}"), Material3Symbol.Close, () => value.Value = "");
        var field = Material.{{name}}(GalleryText.Get("{{label}}"), value.Binding, options, width: 320,
            placeholder: GalleryText.Get("{{hint}}"), supportingText: GalleryText.Get("{{supporting}}"), trailingContent: clear{{(masked ? ", showText: show.Binding" : "")}});
        var tonal = Material.{{name}}(GalleryText.Get("Tonal input"), value.Binding,
            options with { ColorStyle = Material3TextFieldColorStyle.Tonal, LabelPosition = Material3TextFieldLabelPosition.Inside }, width: 320,
            placeholder: GalleryText.Get("{{hint}}"), supportingText: GalleryText.Get("{{supporting}}"),
            trailingContent: Material.IconButton(GalleryText.Get("Clear tonal input"), Material3Symbol.Close, () => value.Value = ""){{(masked ? ", showText: show.Binding" : "")}});
        var fields = Dux.Wrap(new UiWrapOptions(Spacing: 12, RunSpacing: 8), field, tonal);
        """ + layoutSource);
    }

    private static MaterialWidgetExample TabRowSample(string name,
        Func<string, Material3TabItem[], UiBinding<string?>, UiWidget> create, bool scroll = false)
        => FromSnippet(name, Navigation, NavigationDescription, () =>
        {
            var selected = new UiState<string?>("all");
            Material3TabItem[] items =
            [
                new("all", GalleryText.Get("All files"), Material3Symbol.Menu),
                new("recent", GalleryText.Get("Recent activity"), Material3Symbol.More, LeadingIcon: true),
                new("downloads", GalleryText.Get("Downloaded only"), Enabled: false),
                new("notifications", GalleryText.Get("Notifications"), Material3Symbol.Check, IconOnly: true)
            ];
            var tabs = create(GalleryText.Get("Material destinations"), items, selected.Binding);
            return Dux.Column(new UiFlexOptions(Spacing: 8), Dux.SizedBox(tabs, width: scroll ? 288 : 460),
                Material.Text(() => Array.Find(items, item => item.Value == selected.Value)?.Label ?? ""));
        }, $$"""
        var selected = new UiState<string?>("all");
        Material3TabItem[] items =
        [
            new("all", GalleryText.Get("All files"), Material3Symbol.Menu),
            new("recent", GalleryText.Get("Recent activity"), Material3Symbol.More, LeadingIcon: true),
            new("downloads", GalleryText.Get("Downloaded only"), Enabled: false),
            new("notifications", GalleryText.Get("Notifications"), Material3Symbol.Check, IconOnly: true)
        ];
        var tabs = Material.{{name}}(GalleryText.Get("Material destinations"), items, selected.Binding{{(scroll ? ", GalleryText.Get(\"Previous tabs\"), GalleryText.Get(\"Next tabs\")" : "")}});
        var example = Dux.Column(new UiFlexOptions(Spacing: 8), Dux.SizedBox(tabs, width: {{(scroll ? 288 : 460)}}),
            Material.Text(() => Array.Find(items, item => item.Value == selected.Value)?.Label ?? ""));
        """) with { ApiText = $"Material.{name} · Material3TabItem" };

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
            Material3NavigationItem[] items =
            [
                new("all", GalleryText.Get("All files"), Material3Symbol.Menu, AlwaysShowLabel: false,
                    SelectedSymbol: Material3Symbol.Check),
                new("recent", GalleryText.Get("Recent activity"), Material3Symbol.More, AlwaysShowLabel: false,
                    SelectedSymbol: Material3Symbol.Check),
                new("unavailable", GalleryText.Get("Downloaded only"), Material3Symbol.Add, Enabled: false)
            ];
            return create(GalleryText.Get("Material destinations"), selected.Binding, items, false);
        }, $$"""
        var selected = new UiState<string?>("all");
        Material3NavigationItem[] items =
        [
            new("all", GalleryText.Get("All files"), Material3Symbol.Menu, AlwaysShowLabel: false,
                SelectedSymbol: Material3Symbol.Check),
            new("recent", GalleryText.Get("Recent activity"), Material3Symbol.More, AlwaysShowLabel: false,
                SelectedSymbol: Material3Symbol.Check),
            new("unavailable", GalleryText.Get("Downloaded only"), Material3Symbol.Add, Enabled: false)
        ];
        var example = Material.{{container}}(GalleryText.Get("Material destinations"), selected.Binding, items);
        """) with { ApiText = $"Material.{container} · Material3NavigationItem · Material3NavigationItemColors" };

    private static MaterialWidgetExample ShortDestinationSample()
        => FromSnippet(nameof(Material.ShortNavigationBarItem), Navigation, "Compare equal-width and centered items. The examples share the selection.", () =>
        {
            var selected = new UiState<string?>("all");
            var top = AdaptiveDestinations();
            var start = Array.ConvertAll(top, item => item with { IconPosition = Material3NavigationIconPosition.Start });
            var aboveLabel = GalleryText.Get("Icon above the label");
            var startLabel = GalleryText.Get("Icon before the label");
            var centeredLabel = GalleryText.Get("Centered destinations");
            return Dux.Column(new UiFlexOptions(Spacing: 8),
                Material.Text(aboveLabel), Material.ShortNavigationBar(aboveLabel, selected.Binding, top),
                Material.Text(startLabel), Material.ShortNavigationBar(startLabel, selected.Binding, start),
                Material.Text(centeredLabel), Material.ShortNavigationBar(centeredLabel, selected.Binding, start,
                    arrangement: Material3ShortNavigationBarArrangement.Centered));
        }, """
        var selected = new UiState<string?>("all");
        Material3NavigationItem[] top =
        [
            new("all", GalleryText.Get("All files"), Material3Symbol.Menu),
            new("recent", GalleryText.Get("Recent activity"), Material3Symbol.More),
            new("unavailable", GalleryText.Get("Downloaded only"), Material3Symbol.Add, Enabled: false)
        ];
        var start = Array.ConvertAll(top, item => item with { IconPosition = Material3NavigationIconPosition.Start });
        var aboveLabel = GalleryText.Get("Icon above the label");
        var startLabel = GalleryText.Get("Icon before the label");
        var centeredLabel = GalleryText.Get("Centered destinations");
        var example = Dux.Column(new UiFlexOptions(Spacing: 8),
            Material.Text(aboveLabel), Material.ShortNavigationBar(aboveLabel, selected.Binding, top),
            Material.Text(startLabel), Material.ShortNavigationBar(startLabel, selected.Binding, start),
            Material.Text(centeredLabel), Material.ShortNavigationBar(centeredLabel, selected.Binding, start,
                arrangement: Material3ShortNavigationBarArrangement.Centered));
        """) with { ApiText = "Material.ShortNavigationBar · Material3NavigationItem · Material3NavigationIconPosition · Material3ShortNavigationBarArrangement" };

    private static MaterialWidgetExample WideDestinationSample()
        => FromSnippet(nameof(Material.WideNavigationRailItem), Navigation, "Expand the rail to move the icons next to their labels.", () =>
        {
            var expanded = new UiState<bool>(false);
            var selected = new UiState<string?>("all");
            return Dux.Column(new UiFlexOptions(Spacing: 8), Material.Switch(GalleryText.Get("Expand navigation rail"), expanded.Binding),
                Material.WideNavigationRail(GalleryText.Get("Material destinations"), selected.Binding, AdaptiveDestinations(), expanded.Binding));
        }, """
        var expanded = new UiState<bool>(false);
        var selected = new UiState<string?>("all");
        Material3NavigationItem[] items =
        [
            new("all", GalleryText.Get("All files"), Material3Symbol.Menu),
            new("recent", GalleryText.Get("Recent activity"), Material3Symbol.More),
            new("unavailable", GalleryText.Get("Downloaded only"), Material3Symbol.Add, Enabled: false)
        ];
        var example = Dux.Column(new UiFlexOptions(Spacing: 8), Material.Switch(GalleryText.Get("Expand navigation rail"), expanded.Binding),
            Material.WideNavigationRail(GalleryText.Get("Material destinations"), selected.Binding, items, expanded.Binding));
        """) with { ApiText = "Material.WideNavigationRail · Material3NavigationItem · UiBinding<bool>" };

    private static MaterialWidgetExample ModalWideDestinationSample()
        => FromSnippet(nameof(Material.ModalWideNavigationRail), Navigation, "Open either rail and drag inward from either edge of the window. Release early to cancel, or drag farther to close.", () =>
        {
            var open = new UiState<bool>(false);
            var standalone = new UiState<bool>(false);
            var selected = new UiState<string?>("all");
            return Dux.Column(new UiFlexOptions(Spacing: 8),
                Dux.SizedBox(Material.ModalWideNavigationRail(GalleryText.Get("Material destinations"), open.Binding, selected.Binding,
                    AdaptiveDestinations(), allowMouseBackGesture: true, expandLabel: GalleryText.Get("Open navigation rail"), closeLabel: GalleryText.Get("Close")), height: 248),
                Material.Button(GalleryText.Get("Open standalone navigation rail"), () => standalone.Value = true),
                Material.ModalWideNavigationRail(GalleryText.Get("Material destinations"), standalone.Binding, selected.Binding,
                    AdaptiveDestinations(), allowMouseBackGesture: true, closeLabel: GalleryText.Get("Close"), hideOnCollapse: true));
        }, """
        var open = new UiState<bool>(false);
        var standalone = new UiState<bool>(false);
        var selected = new UiState<string?>("all");
        Material3NavigationItem[] items =
        [
            new("all", GalleryText.Get("All files"), Material3Symbol.Menu),
            new("recent", GalleryText.Get("Recent activity"), Material3Symbol.More),
            new("unavailable", GalleryText.Get("Downloaded only"), Material3Symbol.Add, Enabled: false)
        ];
        var example = Dux.Column(new UiFlexOptions(Spacing: 8),
            Dux.SizedBox(Material.ModalWideNavigationRail(GalleryText.Get("Material destinations"), open.Binding, selected.Binding,
                items, allowMouseBackGesture: true, expandLabel: GalleryText.Get("Open navigation rail"), closeLabel: GalleryText.Get("Close")), height: 248),
            Material.Button(GalleryText.Get("Open standalone navigation rail"), () => standalone.Value = true),
            Material.ModalWideNavigationRail(GalleryText.Get("Material destinations"), standalone.Binding, selected.Binding,
                items, allowMouseBackGesture: true, closeLabel: GalleryText.Get("Close"), hideOnCollapse: true));
        """) with { ApiText = "Material.ModalWideNavigationRail · Material3NavigationItem · UiBinding<bool>" };

    private static Material3NavigationItem[] AdaptiveDestinations() =>
    [
        new("all", GalleryText.Get("All files"), Material3Symbol.Menu),
        new("recent", GalleryText.Get("Recent activity"), Material3Symbol.More),
        new("unavailable", GalleryText.Get("Downloaded only"), Material3Symbol.Add, Enabled: false)
    ];

    private static MaterialWidgetExample DestinationItemSample(string name, string container,
        Func<string, UiBinding<string?>, UiTabOption[], UiWidget> create, Func<string, string, Material3Symbol, UiTabOption> item,
        bool icon = true)
        => FromSnippet(name, Navigation, container == nameof(Material.PrimaryTabRow)
            ? "Press near the edge of a tab to see the ripple spread across it."
            : "Press the icon or label. The ripple stays inside the rounded selection indicator.", () =>
        {
            var selected = new UiState<string?>("all");
            var items = new[] { item("all", GalleryText.Get("All files"), Material3Symbol.Menu),
                item("recent", GalleryText.Get("Recent activity"), Material3Symbol.More) };
            return create(GalleryText.Get("Material destinations"), selected.Binding, items);
        }, $$"""
        var selected = new UiState<string?>("all");
        UiTabOption[] items = [Material.{{name}}("all", GalleryText.Get("All files"){{(icon ? ", Material3Symbol.Menu" : "")}}),
            Material.{{name}}("recent", GalleryText.Get("Recent activity"){{(icon ? ", Material3Symbol.More" : "")}})];
        var example = Material.{{container}}(GalleryText.Get("Material destinations"), selected.Binding, items);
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

    private static MaterialWidgetExample BottomBarSample(string name, Func<UiWidget, UiWidget, UiWidget> create)
        => FromSnippet(name, Navigation, ClickDescription, () =>
        {
            var state = new UiState<string>("");
            var action = Material.TextButton(GalleryText.Get("Apply"), () => state.Value = GalleryText.Get("Changes saved"));
            var fab = Material.FloatingActionButton(GalleryText.Get("More options"), Material3Symbol.Add,
                () => state.Value = GalleryText.Get("More options"));
            return Dux.Column(new UiFlexOptions(Spacing: 8), create(action, fab), Material.Text(() => state.Value));
        }, $$"""
        var state = new UiState<string>("");
        var action = Material.TextButton(GalleryText.Get("Apply"), () => state.Value = GalleryText.Get("Changes saved"));
        var fab = Material.FloatingActionButton(GalleryText.Get("More options"), Material3Symbol.Add,
            () => state.Value = GalleryText.Get("More options"));
        var example = Dux.Column(new UiFlexOptions(Spacing: 8), Material.{{name}}(action, fab), Material.Text(() => state.Value));
        """);

    private static MaterialWidgetExample ToolbarSample(string name, Func<string, UiWidget[], UiWidget> create)
        => FromSnippet(name, Navigation, ClickDescription, () =>
        {
            var state = new UiState<string>("");
            var toolbar = create(GalleryText.Get("Filter options"),
                [Material.IconButton(GalleryText.Get("Apply"), Material3Symbol.Check, () => state.Value = GalleryText.Get("Changes saved")),
                 Material.IconButton(GalleryText.Get("Reset"), Material3Symbol.Close, () => state.Value = "")]);
            return Dux.Column(new UiFlexOptions(Spacing: 8), toolbar, Material.Text(() => state.Value));
        }, $$"""
        var state = new UiState<string>("");
        var toolbar = Material.{{name}}(GalleryText.Get("Filter options"),
            [Material.IconButton(GalleryText.Get("Apply"), Material3Symbol.Check, () => state.Value = GalleryText.Get("Changes saved")),
             Material.IconButton(GalleryText.Get("Reset"), Material3Symbol.Close, () => state.Value = "")]);
        var example = Dux.Column(new UiFlexOptions(Spacing: 8), toolbar, Material.Text(() => state.Value));
        """);

    private static MaterialWidgetExample CardSample(string name, Func<string, UiWidget, UiWidget> create,
        Func<string, UiWidget, Action, Material3CardOptions?, bool, UiInteractionSource?, UiWidget> clickable)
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
            var example = Dux.Column(new UiFlexOptions(Spacing: 14), passive, clickable, disabled, Material.Text(() => status.Value));
            """) with { ApiText = $"Material.{name} · Material3CardOptions · Material3CardColors · Material3CardElevation · UiInteractionSource" };

    private static MaterialWidgetExample CarouselSample(string name, string description,
        Func<string, UiBinding<int>, UiWidget[], UiWidget> create, string preferred, int height = 220)
        => FromSnippet(name, Surfaces, description, () =>
        {
            var page = new UiState<int>(1);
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
            return Dux.Column(new UiFlexOptions(Spacing: 8), create(GalleryText.Get("Photo collection"), page.Binding, cards),
                Material.Text(() => GalleryText.Format("Card {0} of {1}", page.Value + 1, cards.Length)));
        }, $$"""
        var page = new UiState<int>(1);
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
        var example = Material.{{name}}(GalleryText.Get("Photo collection"), page.Binding, cards, {{preferred}}width: 620,
            height: {{height}}, itemSpacing: 8, contentPadding: 8);
        """);

    private static MaterialWidgetExample LoadingSample(bool contained)
    {
        var name = contained ? nameof(Material.ContainedLoadingIndicator) : nameof(Material.LoadingIndicator);
        var options = contained
            ? "new Material3ContainedLoadingIndicatorOptions(ContainerColor: new(29, 97, 88), IndicatorColor: new(255, 237, 181),\n" +
              "    ContainerShape: new(sides: 6), Polygons: shapes)"
            : "new Material3LoadingIndicatorOptions(Color: new(23, 126, 111), Polygons: shapes)";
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
                var plainOptions = new Material3LoadingIndicatorOptions(Color: new(23, 126, 111), Polygons: shapes);
                var containedOptions = new Material3ContainedLoadingIndicatorOptions(ContainerColor: new(29, 97, 88),
                    IndicatorColor: new(255, 237, 181), ContainerShape: new(sides: 6), Polygons: shapes);
                var row = new UiFlexOptions(Spacing: 16);
                return Dux.Column(new UiFlexOptions(Spacing: 12),
                    Material.Slider(GalleryText.Get("Progress value"), progress.Binding, 0, 1),
                    Dux.Row(row, contained ? Material.ContainedLoadingIndicator(() => progress.Value) : Material.LoadingIndicator(() => progress.Value),
                        contained ? Material.ContainedLoadingIndicator(() => progress.Value, containedOptions) : Material.LoadingIndicator(() => progress.Value, plainOptions),
                        contained ? Material.ContainedLoadingIndicator(containedOptions) : Material.LoadingIndicator(plainOptions)));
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
                    Material.{{name}}(() => progress.Value, options), Material.{{name}}(options)));
            """);
    }

    private static MaterialWidgetExample ProgressSample(string name, Func<Func<float>, UiWidget> create, Func<UiWidget> loading)
        => FromSnippet(name, Feedback, ProgressDescription, () =>
        {
            var progress = new UiState<float>(.35f);
            return Dux.Column(new UiFlexOptions(Spacing: 12), Material.Slider(GalleryText.Get("Progress value"), progress.Binding, 0, 1),
                create(() => progress.Value), loading());
        }, $$"""
        var progress = new UiState<float>(.35f);
        var example = Dux.Column(new UiFlexOptions(Spacing: 12), Material.Slider(GalleryText.Get("Progress value"), progress.Binding, 0, 1),
            Material.{{name}}(() => progress.Value), Material.{{name}}());
        """);

    private static MaterialWidgetExample OverlaySample(string name, Func<string, UiBinding<bool>, UiWidget, UiWidget> create,
        string group = Feedback, bool dialogActions = false, bool closeLabel = false)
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
            Material.{{name}}(GalleryText.Get("Filter options"), open.Binding, Material.Text(GalleryText.Get("Apply these filter settings?")){{(dialogActions ? ", GalleryText.Get(\"Apply\"), () => { }, GalleryText.Get(\"Cancel\")" : closeLabel ? ", closeLabel: GalleryText.Get(\"Close\")" : "")}}));
        """);

    private static MaterialWidgetExample DrawerSample(string name,
        Func<string, UiBinding<bool>, UiWidget, UiWidget, Material3NavigationDrawerSheetOptions, UiWidget> create)
        => FromSnippet(name, Navigation, OverlayDescription, () =>
        {
            var open = new UiState<bool>(false);
            var title = GalleryText.Get("Material destinations");
            var options = new Material3NavigationDrawerSheetOptions(
                Surface: new(TonalElevation: 2, Corners: new(TopEnd: new(24), BottomEnd: new(24))),
                ContentPadding: new(4), PaneTitle: title);
            return create(title, open.Binding, Material.Text(GalleryText.Get("Recent activity")),
                Material.Button(GalleryText.Get("Open navigation"), () => open.Value = true), options);
        }, $$"""
        var open = new UiState<bool>(false);
        var title = GalleryText.Get("Material destinations");
        var options = new Material3NavigationDrawerSheetOptions(
            Surface: new(TonalElevation: 2, Corners: new(TopEnd: new(24), BottomEnd: new(24))),
            ContentPadding: new(4), PaneTitle: title);
        var example = Material.{{name}}(title, open.Binding,
            Material.Text(GalleryText.Get("Recent activity")), Material.Button(GalleryText.Get("Open navigation"), () => open.Value = true),
            options, width: 240, closeLabel: GalleryText.Get("Close"));
        """);

    private static MaterialWidgetExample TimeSample(string name, Func<UiBinding<int>, UiWidget> create)
        => FromSnippet(name, Time, DateDescription, () =>
        {
            var value = new UiState<int>(865);
            return create(value.Binding);
        }, $$"""
        var value = new UiState<int>(865);
        var example = Material.{{name}}(value.Binding, hourLabel: GalleryText.Get("Hours"), minuteLabel: GalleryText.Get("Minutes"));
        """);

    private static MaterialWidgetExample TimeDialogSample(string name, Func<string, UiBinding<bool>, UiWidget, string, Action, string, UiWidget> create)
        => FromSnippet(name, Time, OverlayDescription, () =>
        {
            var open = new UiState<bool>(false);
            var value = new UiState<int>(865);
            return Dux.Column(new UiFlexOptions(Spacing: 8), Material.Button(GalleryText.Get("Open a dialog"), () => open.Value = true),
                create(GalleryText.Get("Time selection"), open.Binding,
                    Material.TimeInput(value.Binding, hourLabel: GalleryText.Get("Hours"), minuteLabel: GalleryText.Get("Minutes")),
                    GalleryText.Get("Apply"), () => { }, GalleryText.Get("Cancel")));
        }, $$"""
        var open = new UiState<bool>(false);
        var value = new UiState<int>(865);
        var example = Dux.Column(new UiFlexOptions(Spacing: 8), Material.Button(GalleryText.Get("Open a dialog"), () => open.Value = true),
            Material.{{name}}(GalleryText.Get("Time selection"), open.Binding,
                Material.TimeInput(value.Binding, hourLabel: GalleryText.Get("Hours"), minuteLabel: GalleryText.Get("Minutes")),
                GalleryText.Get("Apply"), () => { }, GalleryText.Get("Cancel")));
        """);

    private static MaterialWidgetExample SearchSample(string name, Func<string, UiBinding<string>, Action, string, UiWidget> create)
        => FromSnippet(name, Input, "Enter a query and press Enter to submit it. Use the clear button to start over.", () =>
        {
            var value = new UiState<string>("");
            var submitted = new UiState<string>("");
            return Dux.Column(new UiFlexOptions(Spacing: 8),
                create(GalleryText.Get("Search filters"), value.Binding, () => submitted.Value = value.Value, GalleryText.Get("Clear search")),
                Material.Text(() => submitted.Value));
        }, $$"""
        var value = new UiState<string>("");
        var submitted = new UiState<string>("");
        var search = Material.{{name}}(GalleryText.Get("Search filters"), value.Binding, () => submitted.Value = value.Value,
            placeholder: GalleryText.Get("Search filters"), clearLabel: GalleryText.Get("Clear search"));
        var example = Dux.Column(new UiFlexOptions(Spacing: 8), search, Material.Text(() => submitted.Value));
        """);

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
                    Material.SearchInputField(state, label, query.Binding, placeholder: label, clearLabel: GalleryText.Get("Clear search")),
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
                Material.SearchInputField(state, label, query.Binding, placeholder: label, clearLabel: GalleryText.Get("Clear search")),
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

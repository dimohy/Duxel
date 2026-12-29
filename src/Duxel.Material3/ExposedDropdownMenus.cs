using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Controls which parts of a Material text field can open or close its list.</summary>
[UiDslOptions]
public sealed record Material3ExposedMenuAnchors(bool PrimaryEnabled = true, bool SecondaryEnabled = true,
    UiBinding<bool>? PrimaryEnabledState = null, UiBinding<bool>? SecondaryEnabledState = null);

/// <summary>A value, display text and availability for a declarative exposed menu item.</summary>
[UiDslOptions]
public sealed record Material3ExposedMenuItem(string Value, string Text, bool Enabled = true, string? SupportingText = null)
{
    [UiDslOptions] public UiMenuItemSlots? Slots { get; init; }
    [UiDslOptions] public Material3MenuItemOptions? Options { get; init; }
}

/// <summary>An independent menu row. Omit Content for a divider and Before to place the row after all choices.</summary>
[UiDslOptions]
public sealed record Material3ExposedMenuContent(string Key, string? Before = null, string? Label = null,
    UiWidget? Content = null, bool Interactive = false, bool Enabled = true);

/// <summary>Options and choices for the menu owned by a Material text field.</summary>
public sealed class Material3ExposedMenu
{
    private readonly UiSelectOption[] _items;
    private readonly (string? Before, UiMenuOption Row)[]? _content;
    public bool MatchAnchorWidth { get; }
    public float? MaximumHeight { get; }
    public Material3MenuSurfaceOptions? Surface { get; }
    /// <summary>Optional two-way vertical offset in logical units.</summary>
    public UiBinding<float>? ScrollOffset { get; }
    public UiMenuScrollOptions? Scroll { get; }
    internal Action? OnDismissRequest { get; }

    internal Material3ExposedMenu(UiSelectOption[] items, bool matchAnchorWidth, float? maximumHeight,
        Material3MenuSurfaceOptions? surface, UiBinding<float>? scrollOffset, UiMenuScrollOptions? scroll)
    {
        ArgumentNullException.ThrowIfNull(items);
        if (maximumHeight is { } height && (!float.IsFinite(height) || height < 64))
            throw new ArgumentOutOfRangeException(nameof(maximumHeight));
        _items = (UiSelectOption[])items.Clone();
        MatchAnchorWidth = matchAnchorWidth;
        MaximumHeight = maximumHeight;
        Surface = surface;
        ScrollOffset = scrollOffset;
        Scroll = scroll;
    }

    private Material3ExposedMenu(Material3ExposedMenu source, Action? onDismissRequest,
        (string? Before, UiMenuOption Row)[]? content)
    {
        _items = source._items;
        _content = content;
        MatchAnchorWidth = source.MatchAnchorWidth;
        MaximumHeight = source.MaximumHeight;
        Surface = source.Surface;
        ScrollOffset = source.ScrollOffset;
        Scroll = source.Scroll;
        OnDismissRequest = onDismissRequest;
    }

    /// <summary>Handles outside presses, Escape and accessible collapse. Clear the expanded binding to accept the request.</summary>
    public Material3ExposedMenu WithDismissRequest(Action onDismissRequest)
        => new(this, onDismissRequest ?? throw new ArgumentNullException(nameof(onDismissRequest)), _content);

    /// <summary>Sets the independent rows that stay visible when the field filters its choices.</summary>
    public Material3ExposedMenu WithContent(params Material3ExposedMenuContent[] rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        return new(this, OnDismissRequest, Array.ConvertAll(rows, static row =>
        {
            ArgumentNullException.ThrowIfNull(row);
            ArgumentException.ThrowIfNullOrWhiteSpace(row.Key);
            if (row.Content is null)
            {
                if (row.Label is not null || row.Interactive || !row.Enabled)
                    throw new ArgumentException("A divider only accepts a key and placement.", nameof(rows));
                return (row.Before, UiMenuOption.Separator(row.Key));
            }
            if (string.IsNullOrWhiteSpace(row.Label) || UiAccessibilityTree.ContainsControl(row.Label, false))
                throw new ArgumentException("Menu content requires a nonempty, single-line accessible label.", nameof(rows));
            if (!row.Interactive && !row.Enabled)
                throw new ArgumentException("Enabled applies to interactive menu content.", nameof(rows));
            return (row.Before, row.Interactive ? UiMenuOption.Embedded(row.Key, row.Label, row.Content, row.Enabled)
                : UiMenuOption.Decorative(row.Key, row.Label, row.Content));
        }));
    }

    internal UiOptionSelection CreateSelection(UiBinding<string?> selected) => new(_items, selected, _content);
}

public static partial class Material
{
    public static Material3ExposedMenu ExposedDropdownMenu(UiSelectOption[] items, bool matchAnchorWidth = true,
        float? maximumHeight = null, UiBinding<float>? scrollOffset = null, UiMenuScrollOptions? scroll = null)
        => new(items, matchAnchorWidth, maximumHeight, null, scrollOffset, scroll);

    public static Material3ExposedMenu ExposedDropdownMenu(UiSelectOption[] items, Material3MenuSurfaceOptions surface,
        bool matchAnchorWidth = true, float? maximumHeight = null, UiBinding<float>? scrollOffset = null, UiMenuScrollOptions? scroll = null)
        => new(items, matchAnchorWidth, maximumHeight, ValidateMenuSurface(surface), scrollOffset, scroll);

    /// <summary>Attaches an exposed list to a custom widget. Set editableAnchor when the widget contains the owning text editor.</summary>
    public static UiWidget ExposedDropdownMenuBox(string label, UiWidget anchor, UiBinding<bool> expanded,
        UiBinding<string?> selected, Material3ExposedMenu menu, bool editableAnchor = false)
    {
        ArgumentNullException.ThrowIfNull(anchor);
        ArgumentNullException.ThrowIfNull(selected);
        ArgumentNullException.ThrowIfNull(menu);
        return new UiAnchoredMenuPopup<ExposedMenuPresentation>(label, anchor, expanded, menu.CreateSelection(selected),
            ExposedMenuPresentation.DefaultOptions with
            {
                MatchAnchorWidth = menu.MatchAnchorWidth,
                EditableAnchor = editableAnchor,
                MaximumHeight = menu.MaximumHeight,
                ScrollOffsetBinding = menu.ScrollOffset,
                Scroll = menu.Scroll,
                Surface = menu.Surface ?? DefaultMenuSurface,
                OnDismissRequest = menu.OnDismissRequest
            });
    }

    /// <summary>Attaches named choices and optional content to a custom trigger or editor in C# or YAML.</summary>
    public static UiWidget ExposedDropdownMenuBox(string label, UiWidget anchor, UiBinding<bool> expanded,
        Material3ExposedMenuItem[] items, UiBinding<string> selected, Material3ExposedMenuContent[]? content = null,
        Action? onDismissRequest = null, Material3MenuSurfaceOptions? surface = null, bool matchAnchorWidth = true,
        float? maximumHeight = null, UiBinding<float>? scrollOffset = null, UiMenuScrollOptions? scroll = null,
        bool editableAnchor = false)
        => ExposedDropdownMenuBox(label, anchor, expanded, OptionalSelection(selected),
            ExposedMenuWithContent(items, content ?? [], onDismissRequest, surface, matchAnchorWidth, maximumHeight, scrollOffset, scroll),
            editableAnchor);

    /// <summary>A read-only text field whose selected value is set through its anchored list.</summary>
    public static UiWidget ExposedDropdownMenuBox(string label, UiBinding<string?> selected, Material3ExposedMenu menu,
        UiBinding<bool>? expanded = null, float width = 280, bool outlined = false, string? placeholder = null,
        string expandLabel = "Show options", Material3ExposedMenuAnchors? anchors = null)
    {
        ArgumentNullException.ThrowIfNull(menu);
        return new UiDropdown<ExposedMenuPresentation>(label, menu.CreateSelection(selected),
            ExposedFieldOptions(menu, width, outlined, placeholder, expandLabel, anchors)) { Open = expanded };
    }

    /// <summary>An editable text-field anchor. Typing filters the menu and selecting an option updates both bindings.</summary>
    public static UiWidget ExposedDropdownMenuBox(string label, UiBinding<string> text, UiBinding<string?> selected,
        Material3ExposedMenu menu, UiBinding<bool>? expanded = null, float width = 280, bool outlined = false,
        bool freeform = true, string? placeholder = null, string expandLabel = "Show options", string emptyText = "No matches",
        Material3ExposedMenuAnchors? anchors = null)
    {
        ArgumentNullException.ThrowIfNull(menu);
        return new UiCombobox<ExposedMenuPresentation>(label, text, menu.CreateSelection(selected),
            new UiComboboxOptions(ExposedFieldOptions(menu, width, outlined, placeholder, expandLabel, anchors),
                Freeform: freeform, EmptyText: emptyText) { SplitMenuAnchors = true }, excludeSelected: false)
        { Open = expanded };
    }

    public static UiWidget ExposedDropdownMenuBox(string label, string[] choices, UiBinding<string> selected,
        UiBinding<bool>? expanded = null, float width = 280, bool outlined = false, string? placeholder = null,
        Material3ExposedMenuAnchors? anchors = null, bool matchAnchorWidth = true, float? maximumHeight = null,
        UiBinding<float>? scrollOffset = null, UiMenuScrollOptions? scroll = null)
        => ExposedDropdownMenuBox(label, OptionalSelection(selected),
            ExposedDropdownMenu(ExposedChoices(choices), matchAnchorWidth, maximumHeight, scrollOffset, scroll),
            expanded, width, outlined, placeholder, anchors: anchors);

    public static UiWidget ExposedDropdownMenuBox(string label, string[] choices, UiBinding<string> selected,
        UiBinding<string> text, UiBinding<bool>? expanded = null, float width = 280, bool outlined = false,
        bool freeform = true, string? placeholder = null, Material3ExposedMenuAnchors? anchors = null,
        bool matchAnchorWidth = true, float? maximumHeight = null, UiBinding<float>? scrollOffset = null, UiMenuScrollOptions? scroll = null)
        => ExposedDropdownMenuBox(label, text, OptionalSelection(selected),
            ExposedDropdownMenu(ExposedChoices(choices), matchAnchorWidth, maximumHeight, scrollOffset, scroll),
            expanded, width, outlined, freeform, placeholder, anchors: anchors);

    public static UiWidget ExposedDropdownMenuBox(string label, string[] choices, UiBinding<string> selected,
        Material3MenuSurfaceOptions surface, UiBinding<bool>? expanded = null, float width = 280,
        bool outlined = false, string? placeholder = null, Material3ExposedMenuAnchors? anchors = null,
        bool matchAnchorWidth = true, float? maximumHeight = null, UiBinding<float>? scrollOffset = null, UiMenuScrollOptions? scroll = null)
        => ExposedDropdownMenuBox(label, OptionalSelection(selected),
            ExposedDropdownMenu(ExposedChoices(choices), surface, matchAnchorWidth, maximumHeight, scrollOffset, scroll),
            expanded, width, outlined, placeholder, anchors: anchors);

    public static UiWidget ExposedDropdownMenuBox(string label, string[] choices, UiBinding<string> selected,
        UiBinding<string> text, Material3MenuSurfaceOptions surface, UiBinding<bool>? expanded = null, float width = 280,
        bool outlined = false, bool freeform = true, string? placeholder = null, Material3ExposedMenuAnchors? anchors = null,
        bool matchAnchorWidth = true, float? maximumHeight = null, UiBinding<float>? scrollOffset = null, UiMenuScrollOptions? scroll = null)
        => ExposedDropdownMenuBox(label, text, OptionalSelection(selected),
            ExposedDropdownMenu(ExposedChoices(choices), surface, matchAnchorWidth, maximumHeight, scrollOffset, scroll),
            expanded, width, outlined, freeform, placeholder, anchors: anchors);

    /// <summary>Read-only field with named values and individually enabled options, including in YAML.</summary>
    public static UiWidget ExposedDropdownMenuBox(string label, Material3ExposedMenuItem[] items, UiBinding<string> selected,
        UiBinding<bool>? expanded = null, float width = 280, bool outlined = false, string? placeholder = null,
        Material3ExposedMenuAnchors? anchors = null, Material3MenuSurfaceOptions? surface = null,
        bool matchAnchorWidth = true, float? maximumHeight = null, UiBinding<float>? scrollOffset = null, UiMenuScrollOptions? scroll = null)
        => ExposedDropdownMenuBox(label, OptionalSelection(selected),
            ExposedMenuFromItems(items, surface, matchAnchorWidth, maximumHeight, scrollOffset, scroll),
            expanded, width, outlined, placeholder, anchors: anchors);

    /// <summary>Editable field with named values and individually enabled options, including in YAML.</summary>
    public static UiWidget ExposedDropdownMenuBox(string label, Material3ExposedMenuItem[] items, UiBinding<string> selected,
        UiBinding<string> text, UiBinding<bool>? expanded = null, float width = 280, bool outlined = false,
        bool freeform = true, string? placeholder = null, Material3ExposedMenuAnchors? anchors = null,
        Material3MenuSurfaceOptions? surface = null, bool matchAnchorWidth = true, float? maximumHeight = null,
        UiBinding<float>? scrollOffset = null, UiMenuScrollOptions? scroll = null)
        => ExposedDropdownMenuBox(label, text, OptionalSelection(selected),
            ExposedMenuFromItems(items, surface, matchAnchorWidth, maximumHeight, scrollOffset, scroll),
            expanded, width, outlined, freeform, placeholder, anchors: anchors);

    public static UiWidget ExposedDropdownMenuBox(string label, Material3ExposedMenuItem[] items, UiBinding<string> selected,
        Material3ExposedMenuContent[] content, Action? onDismissRequest = null, UiBinding<bool>? expanded = null,
        float width = 280, bool outlined = false, string? placeholder = null, Material3ExposedMenuAnchors? anchors = null,
        Material3MenuSurfaceOptions? surface = null, bool matchAnchorWidth = true, float? maximumHeight = null,
        UiBinding<float>? scrollOffset = null, UiMenuScrollOptions? scroll = null)
        => ExposedDropdownMenuBox(label, OptionalSelection(selected),
            ExposedMenuWithContent(items, content, onDismissRequest, surface, matchAnchorWidth, maximumHeight, scrollOffset, scroll),
            expanded, width, outlined, placeholder, anchors: anchors);

    public static UiWidget ExposedDropdownMenuBox(string label, Material3ExposedMenuItem[] items, UiBinding<string> selected,
        UiBinding<string> text, Material3ExposedMenuContent[] content, Action? onDismissRequest = null,
        UiBinding<bool>? expanded = null, float width = 280, bool outlined = false, bool freeform = true,
        string? placeholder = null, Material3ExposedMenuAnchors? anchors = null, Material3MenuSurfaceOptions? surface = null,
        bool matchAnchorWidth = true, float? maximumHeight = null, UiBinding<float>? scrollOffset = null, UiMenuScrollOptions? scroll = null)
        => ExposedDropdownMenuBox(label, text, OptionalSelection(selected),
            ExposedMenuWithContent(items, content, onDismissRequest, surface, matchAnchorWidth, maximumHeight, scrollOffset, scroll),
            expanded, width, outlined, freeform, placeholder, anchors: anchors);

    private static Material3ExposedMenu ExposedMenuWithContent(Material3ExposedMenuItem[] items, Material3ExposedMenuContent[] content,
        Action? onDismissRequest, Material3MenuSurfaceOptions? surface, bool matchAnchorWidth, float? maximumHeight,
        UiBinding<float>? scrollOffset, UiMenuScrollOptions? scroll)
    {
        var menu = ExposedMenuFromItems(items, surface, matchAnchorWidth, maximumHeight, scrollOffset, scroll).WithContent(content);
        return onDismissRequest is null ? menu : menu.WithDismissRequest(onDismissRequest);
    }

    public static UiWidget ExposedDropdownMenuBox(string label, Material3ExposedMenuItem[] items, UiBinding<string> selected,
        Action onDismissRequest, UiBinding<bool>? expanded = null, float width = 280, bool outlined = false,
        string? placeholder = null, Material3ExposedMenuAnchors? anchors = null, Material3MenuSurfaceOptions? surface = null,
        bool matchAnchorWidth = true, float? maximumHeight = null, UiBinding<float>? scrollOffset = null, UiMenuScrollOptions? scroll = null)
        => ExposedDropdownMenuBox(label, OptionalSelection(selected),
            ExposedMenuFromItems(items, surface, matchAnchorWidth, maximumHeight, scrollOffset, scroll).WithDismissRequest(onDismissRequest),
            expanded, width, outlined, placeholder, anchors: anchors);

    public static UiWidget ExposedDropdownMenuBox(string label, Material3ExposedMenuItem[] items, UiBinding<string> selected,
        UiBinding<string> text, Action onDismissRequest, UiBinding<bool>? expanded = null, float width = 280, bool outlined = false,
        bool freeform = true, string? placeholder = null, Material3ExposedMenuAnchors? anchors = null,
        Material3MenuSurfaceOptions? surface = null, bool matchAnchorWidth = true, float? maximumHeight = null,
        UiBinding<float>? scrollOffset = null, UiMenuScrollOptions? scroll = null)
        => ExposedDropdownMenuBox(label, text, OptionalSelection(selected),
            ExposedMenuFromItems(items, surface, matchAnchorWidth, maximumHeight, scrollOffset, scroll).WithDismissRequest(onDismissRequest),
            expanded, width, outlined, freeform, placeholder, anchors: anchors);

    public static UiWidget ExposedDropdownMenuBox(string label, string[] choices, UiBinding<string> selected,
        Action onDismissRequest, UiBinding<bool>? expanded = null, float width = 280, bool outlined = false,
        string? placeholder = null, Material3ExposedMenuAnchors? anchors = null, Material3MenuSurfaceOptions? surface = null,
        bool matchAnchorWidth = true, float? maximumHeight = null, UiBinding<float>? scrollOffset = null, UiMenuScrollOptions? scroll = null)
        => ExposedDropdownMenuBox(label, OptionalSelection(selected),
            CreateExposedMenu(ExposedChoices(choices), surface, matchAnchorWidth, maximumHeight, scrollOffset, scroll).WithDismissRequest(onDismissRequest),
            expanded, width, outlined, placeholder, anchors: anchors);

    public static UiWidget ExposedDropdownMenuBox(string label, string[] choices, UiBinding<string> selected,
        UiBinding<string> text, Action onDismissRequest, UiBinding<bool>? expanded = null, float width = 280, bool outlined = false,
        bool freeform = true, string? placeholder = null, Material3ExposedMenuAnchors? anchors = null,
        Material3MenuSurfaceOptions? surface = null, bool matchAnchorWidth = true, float? maximumHeight = null,
        UiBinding<float>? scrollOffset = null, UiMenuScrollOptions? scroll = null)
        => ExposedDropdownMenuBox(label, text, OptionalSelection(selected),
            CreateExposedMenu(ExposedChoices(choices), surface, matchAnchorWidth, maximumHeight, scrollOffset, scroll).WithDismissRequest(onDismissRequest),
            expanded, width, outlined, freeform, placeholder, anchors: anchors);

    private static Material3ExposedMenu ExposedMenuFromItems(Material3ExposedMenuItem[] items, Material3MenuSurfaceOptions? surface,
        bool matchAnchorWidth, float? maximumHeight, UiBinding<float>? scrollOffset, UiMenuScrollOptions? scroll)
    {
        ArgumentNullException.ThrowIfNull(items);
        var options = Array.ConvertAll(items, static item =>
        {
            ArgumentNullException.ThrowIfNull(item);
            return new UiSelectOption(item.Value, item.Text, item.Enabled)
            {
                Description = item.SupportingText,
                Slots = item.Slots,
                ItemStyle = item.Options is { } style ? CreateMenuItemStyle(style) : null
            };
        });
        return CreateExposedMenu(options, surface, matchAnchorWidth, maximumHeight, scrollOffset, scroll);
    }

    private static Material3ExposedMenu CreateExposedMenu(UiSelectOption[] items, Material3MenuSurfaceOptions? surface,
        bool matchAnchorWidth, float? maximumHeight, UiBinding<float>? scrollOffset, UiMenuScrollOptions? scroll)
        => new(items, matchAnchorWidth, maximumHeight, surface is null ? null : ValidateMenuSurface(surface), scrollOffset, scroll);

    private static UiBinding<string?> OptionalSelection(UiBinding<string> selected)
    {
        ArgumentNullException.ThrowIfNull(selected);
        return new(() => selected.Value.Length == 0 ? null : selected.Value, value => selected.Value = value ?? string.Empty);
    }

    private static UiSelectOption[] ExposedChoices(string[] choices)
    {
        ArgumentNullException.ThrowIfNull(choices);
        return Array.ConvertAll(choices, static choice => new UiSelectOption(choice, choice));
    }

    private static UiDropdownOptions ExposedFieldOptions(Material3ExposedMenu menu, float width, bool outlined,
        string? placeholder, string expandLabel, Material3ExposedMenuAnchors? anchors)
        => new(Width: width, Appearance: outlined ? UiInputAppearance.Outline : UiInputAppearance.FilledDarker,
            Placeholder: placeholder, MaximumPopupHeight: menu.MaximumHeight, ExpandLabel: expandLabel)
        {
            MatchAnchorWidth = menu.MatchAnchorWidth,
            UseNaturalPopupWidth = !menu.MatchAnchorWidth,
            ScrollOffsetBinding = menu.ScrollOffset,
            Scroll = menu.Scroll,
            InputPresentationData = new FieldDecoration(DefaultFieldOptions),
            MenuSurface = menu.Surface,
            OnMenuDismissRequest = menu.OnDismissRequest,
            PrimaryMenuAnchorDisabled = anchors is { PrimaryEnabled: false },
            SecondaryMenuAnchorDisabled = anchors is { SecondaryEnabled: false },
            PrimaryMenuAnchorState = anchors?.PrimaryEnabledState,
            SecondaryMenuAnchorState = anchors?.SecondaryEnabledState
        };

    private readonly struct ExposedMenuPresentation : IUiComboboxPresentation
    {
        public static bool CanRetainMeasurement => true;
        public static bool UseItemStyles => DropdownMenuPresentation.UseItemStyles;
        static IUiMenuItemStyle? IUiMenuPresentation.DefaultItemStyle => PlainMenuItemStyle.Instance;
        public static UiMenuOptions DefaultOptions => DropdownMenuPresentation.DefaultOptions with
        {
            ArrangePopup = MaterialMenuPlacement.Exposed,
            MeasurePopupHeightLimit = MaterialMenuPlacement.ExposedHeightLimit,
            TouchModalWithScreenReader = true
        };
        public static UiVector2 Measure(UiControlContext context, UiDropdownOptions options)
        {
            var outlined = options.Appearance == UiInputAppearance.Outline;
            // Only the outlined field reserves space above its 56-DIP surface for the floating label.
            var minimum = outlined ? 64f : 56f;
            if (Material3Theme.TextRole(context.Theme, Material3TextStyle.BodyLarge) is null)
                return new(options.Width, minimum);
            using var typography = BeginText(context, options);
            var layout = new UiInputLayout(new(options.Width, 0), default, default, default, typography.LineHeight)
                { AfterChild = true };
            var input = FieldInputOptions(options);
            var measured = outlined
                ? TextFieldPresentation<OutlinedField>.MeasureContent(context, layout, input)
                : TextFieldPresentation<FilledField>.MeasureContent(context, layout, input);
            return new(options.Width, MathF.Max(minimum, measured.Size.Y));
        }

        public static UiControlTypographyScope BeginText(UiControlContext context, UiDropdownOptions options)
            => TextFieldPresentation<FilledField>.BeginText(context);

        public static UiRect ExpandBounds(UiRect bounds, UiDropdownOptions options)
        {
            var width = MathF.Min(FieldSlotSize, MathF.Max(0, bounds.Width - FieldEditableMinimum));
            var top = options.Appearance == UiInputAppearance.Outline ? MathF.Min(bounds.Height, 8) : 0;
            return new(options.RightToLeft ? bounds.X : bounds.X + bounds.Width - width, bounds.Y + top, width, bounds.Height - top);
        }

        public static UiInputLayout EditingLayout(UiControlContext context, UiRect bounds, UiDropdownOptions options)
        {
            var local = new UiInputLayout(new(bounds.Width, bounds.Height), default, default, default, context.TypographyLineHeight)
            { AfterChild = true };
            var input = FieldInputOptions(options);
            var layout = options.Appearance == UiInputAppearance.Outline
                ? TextFieldPresentation<OutlinedField>.Arrange(context, local, input, local.Size)
                : TextFieldPresentation<FilledField>.Arrange(context, local, input, local.Size);
            return layout.At(new(bounds.X, bounds.Y)) with { Options = input };
        }

        private static UiInputOptions FieldInputOptions(UiDropdownOptions options)
            => new(Placeholder: options.Placeholder, Invalid: options.Invalid) { PresentationData = options.InputPresentationData };

        public static void Paint(UiControlContext context, UiRect bounds, string text, bool placeholder,
            UiDropdownOptions options, UiButtonInteraction interaction, bool open, string countText)
            => PaintField<ExposedMenuPresentation>(context, bounds, string.Empty, text, placeholder, options, interaction, open, countText);

        public static void PaintField<TPresentation>(UiControlContext context, UiRect bounds, string label, string text, bool placeholder,
            UiDropdownOptions options, UiButtonInteraction interaction, bool open, string countText)
            where TPresentation : IUiDropdownPresentation
        {
            using var typography = BeginText(context, options);
            var layout = EditingLayout(context, bounds, options);
            var display = placeholder ? string.Empty : text;
            var edit = new UiInputEditResult(string.Empty, display, default, 0, 0, null, 0, false, interaction.Hovered, false)
            { FocusWithin = interaction.Focused };
            PaintEditorField<ExposedMenuPresentation>(context, layout, edit, options, open, label);
        }

        public static void PaintEditor(UiControlContext context, UiInputLayout layout, UiInputEditResult edit,
            UiDropdownOptions options, bool open) => PaintEditorField<ExposedMenuPresentation>(context, layout, edit, options, open, string.Empty);

        public static void PaintEditorField<TPresentation>(UiControlContext context, UiInputLayout layout, UiInputEditResult edit,
            UiDropdownOptions options, bool open, string label) where TPresentation : IUiComboboxPresentation
        {
            edit = edit with { FocusWithin = edit.FocusWithin || open };
            if (options.Appearance == UiInputAppearance.Outline)
                TextFieldPresentation<OutlinedField>.Paint(context, label, layout, edit);
            else
                TextFieldPresentation<FilledField>.Paint(context, label, layout, edit);

            var theme = context.Theme;
            var colors = Material3Theme.Colors(theme);
            var ink = theme.ForcedColors is { } forced ? context.IsEnabled ? forced.CanvasText : forced.GrayText
                : !context.IsEnabled ? Material3Theme.WithOpacity(colors.OnSurface, .38f) : colors.OnSurfaceVariant ?? colors.OnSurface;
            var arrow = layout.After!.Value;
            var x = arrow.X + arrow.Width / 2;
            var y = arrow.Y + arrow.Height / 2;
            var direction = open ? -1 : 1;
            using var clip = context.Clip(arrow);
            context.Line(new(x - 5, y - direction * 2.5f), new(x, y + direction * 2.5f), ink, 2);
            context.Line(new(x, y + direction * 2.5f), new(x + 5, y - direction * 2.5f), ink, 2);
        }

        public static UiVector2 MeasureTrigger(UiControlContext context, string label) => DropdownMenuPresentation.MeasureTrigger(context, label);
        public static void PaintTrigger(UiControlContext context, string label, UiRect bounds, UiButtonInteraction interaction)
            => DropdownMenuPresentation.PaintTrigger(context, label, bounds, interaction);
        public static float MeasureItem(UiControlContext context, string label) => DropdownMenuPresentation.MeasureItem(context, label);
        public static float MeasureItem(UiControlContext context, UiMenuItemContent content)
            => DropdownMenuPresentation.MeasureItem(context, PresentItem(content));
        public static float MeasureItemHeight(UiControlContext context, UiMenuItemContent content, float width, UiMenuOptions options)
            => DropdownMenuPresentation.MeasureItemHeight(context, FitItem(context, content, width), width, options);
        public static void PaintSurface(UiControlContext context, UiRect bounds) => DropdownMenuPresentation.PaintSurface(context, bounds);
        public static void PaintItem(UiControlContext context, string label, UiRect bounds, UiButtonInteraction interaction, UiMenuOptions options)
            => DropdownMenuPresentation.PaintItem(context, label, bounds, interaction, options);
        public static void PaintItem(UiControlContext context, UiMenuItemContent content, UiRect bounds, UiButtonInteraction interaction, UiMenuOptions options)
            => DropdownMenuPresentation.PaintItem(context, FitItem(context, content, bounds.Width), bounds, interaction, options);
        public static void PaintFocus(UiControlContext context, UiRect bounds, UiButtonInteraction interaction, UiMenuOptions options)
            => DropdownMenuPresentation.PaintFocus(context, bounds, interaction, options);

        // A selection's description can use the supporting line. Keep the choice readable
        // when the trailing column would squeeze its name into several short fragments.
        private static UiMenuItemContent FitItem(UiControlContext context, UiMenuItemContent content, float width)
        {
            var row = PresentItem(content);
            return row is { SecondaryContent: { } detail, SubText: null, Slots: null }
                && DropdownMenuPresentation.MeasureItem(context, row) > width
                ? row with { SubText = detail, SecondaryContent = null }
                : row;
        }

        private static UiMenuItemContent PresentItem(UiMenuItemContent content)
            => content.ItemStyle is MenuItemDefinition || content.Slots?.SelectedLeading is not null
                ? content : content with { Checked = null, HasCheckmarks = false };
    }
}

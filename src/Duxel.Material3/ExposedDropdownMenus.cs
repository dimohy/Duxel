using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Controls which parts of a Material text field can open or close its list.</summary>
[UiDslOptions]
public sealed record Material3ExposedMenuAnchors(bool PrimaryEnabled = true, bool SecondaryEnabled = true,
    UiBinding<bool>? PrimaryEnabledState = null, UiBinding<bool>? SecondaryEnabledState = null);

/// <summary>A value, display text and availability for a declarative exposed menu item.</summary>
[UiDslOptions]
public sealed record Material3ExposedMenuItem(string Value, string Text, bool Enabled = true, string? SupportingText = null);

/// <summary>Options and choices for the menu owned by a Material text field.</summary>
public sealed class Material3ExposedMenu
{
    internal UiSelectOption[] Items { get; }
    public bool MatchAnchorWidth { get; }
    public float? MaximumHeight { get; }
    public Material3MenuSurfaceOptions? Surface { get; }
    /// <summary>Optional two-way vertical offset in logical units.</summary>
    public UiBinding<float>? ScrollOffset { get; }
    public UiMenuScrollOptions? Scroll { get; }

    internal Material3ExposedMenu(UiSelectOption[] items, bool matchAnchorWidth, float? maximumHeight,
        Material3MenuSurfaceOptions? surface, UiBinding<float>? scrollOffset, UiMenuScrollOptions? scroll)
    {
        ArgumentNullException.ThrowIfNull(items);
        if (maximumHeight is { } height && (!float.IsFinite(height) || height < 64))
            throw new ArgumentOutOfRangeException(nameof(maximumHeight));
        Items = (UiSelectOption[])items.Clone();
        MatchAnchorWidth = matchAnchorWidth;
        MaximumHeight = maximumHeight;
        Surface = surface;
        ScrollOffset = scrollOffset;
        Scroll = scroll;
    }
}

public static partial class Material
{
    public static Material3ExposedMenu ExposedDropdownMenu(UiSelectOption[] items, bool matchAnchorWidth = true,
        float? maximumHeight = null, UiBinding<float>? scrollOffset = null, UiMenuScrollOptions? scroll = null)
        => new(items, matchAnchorWidth, maximumHeight, null, scrollOffset, scroll);

    public static Material3ExposedMenu ExposedDropdownMenu(UiSelectOption[] items, Material3MenuSurfaceOptions surface,
        bool matchAnchorWidth = true, float? maximumHeight = null, UiBinding<float>? scrollOffset = null, UiMenuScrollOptions? scroll = null)
        => new(items, matchAnchorWidth, maximumHeight, ValidateMenuSurface(surface), scrollOffset, scroll);

    /// <summary>A read-only text field whose selected value is set through its anchored list.</summary>
    public static UiWidget ExposedDropdownMenuBox(string label, UiBinding<string?> selected, Material3ExposedMenu menu,
        UiBinding<bool>? expanded = null, float width = 280, bool outlined = false, string? placeholder = null,
        string expandLabel = "Show options", Material3ExposedMenuAnchors? anchors = null)
    {
        ArgumentNullException.ThrowIfNull(menu);
        return new UiDropdown<ExposedMenuPresentation>(label, selected, menu.Items,
            ExposedFieldOptions(menu, width, outlined, placeholder, expandLabel, anchors)) { Open = expanded };
    }

    /// <summary>An editable text-field anchor. Typing filters the menu and selecting an option updates both bindings.</summary>
    public static UiWidget ExposedDropdownMenuBox(string label, UiBinding<string> text, UiBinding<string?> selected,
        Material3ExposedMenu menu, UiBinding<bool>? expanded = null, float width = 280, bool outlined = false,
        bool freeform = true, string? placeholder = null, string expandLabel = "Show options", string emptyText = "No matches",
        Material3ExposedMenuAnchors? anchors = null)
    {
        ArgumentNullException.ThrowIfNull(menu);
        return new UiCombobox<ExposedMenuPresentation>(label, text, selected, menu.Items,
            new UiComboboxOptions(ExposedFieldOptions(menu, width, outlined, placeholder, expandLabel, anchors),
                Freeform: freeform, EmptyText: emptyText) { SplitMenuAnchors = true })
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

    private static Material3ExposedMenu ExposedMenuFromItems(Material3ExposedMenuItem[] items, Material3MenuSurfaceOptions? surface,
        bool matchAnchorWidth, float? maximumHeight, UiBinding<float>? scrollOffset, UiMenuScrollOptions? scroll)
    {
        ArgumentNullException.ThrowIfNull(items);
        var options = Array.ConvertAll(items, static item =>
        {
            ArgumentNullException.ThrowIfNull(item);
            return new UiSelectOption(item.Value, item.Text, item.Enabled) { Description = item.SupportingText };
        });
        return surface is null ? ExposedDropdownMenu(options, matchAnchorWidth, maximumHeight, scrollOffset, scroll)
            : ExposedDropdownMenu(options, surface, matchAnchorWidth, maximumHeight, scrollOffset, scroll);
    }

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
            PrimaryMenuAnchorDisabled = anchors is { PrimaryEnabled: false },
            SecondaryMenuAnchorDisabled = anchors is { SecondaryEnabled: false },
            PrimaryMenuAnchorState = anchors?.PrimaryEnabledState,
            SecondaryMenuAnchorState = anchors?.SecondaryEnabledState
        };

    private readonly struct ExposedMenuPresentation : IUiComboboxPresentation
    {
        public static bool CanRetainMeasurement => true;
        public static UiMenuOptions DefaultOptions => DropdownMenuPresentation.DefaultOptions with
        {
            ArrangePopup = MaterialMenuPlacement.Exposed,
            MeasurePopupHeightLimit = MaterialMenuPlacement.ExposedHeightLimit,
            AllowMenusWithOnlyDisabledItems = true
        };
        public static UiVector2 Measure(UiControlContext context, UiDropdownOptions options) => new(options.Width, 64);
        public static UiControlTypographyScope BeginText(UiControlContext context, UiDropdownOptions options)
            => context.BeginTypography<UiRegularTypeface, BodyLargeScale>();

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
            var input = new UiInputOptions(Placeholder: options.Placeholder, Invalid: options.Invalid)
            { PresentationData = options.InputPresentationData };
            var layout = options.Appearance == UiInputAppearance.Outline
                ? TextFieldPresentation<OutlinedField>.Arrange(context, local, input, local.Size)
                : TextFieldPresentation<FilledField>.Arrange(context, local, input, local.Size);
            return layout.At(new(bounds.X, bounds.Y)) with { Options = input };
        }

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
        public static float MeasureItem(UiControlContext context, UiMenuItemContent content) => DropdownMenuPresentation.MeasureItem(context, content);
        public static float MeasureItemHeight(UiControlContext context, UiMenuItemContent content, float width, UiMenuOptions options)
            => DropdownMenuPresentation.MeasureItemHeight(context, content, width, options);
        public static void PaintSurface(UiControlContext context, UiRect bounds) => DropdownMenuPresentation.PaintSurface(context, bounds);
        public static void PaintItem(UiControlContext context, string label, UiRect bounds, UiButtonInteraction interaction, UiMenuOptions options)
            => DropdownMenuPresentation.PaintItem(context, label, bounds, interaction, options);
        public static void PaintItem(UiControlContext context, UiMenuItemContent content, UiRect bounds, UiButtonInteraction interaction, UiMenuOptions options)
            => DropdownMenuPresentation.PaintItem(context, content, bounds, interaction, options);
        public static void PaintFocus(UiControlContext context, UiRect bounds, UiButtonInteraction interaction, UiMenuOptions options)
            => DropdownMenuPresentation.PaintFocus(context, bounds, interaction, options);
    }
}

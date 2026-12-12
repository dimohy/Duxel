using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Options for the editable field used in a Material search surface.</summary>
[UiDslOptions]
public sealed record Material3SearchInputOptions(Material3TextFieldColors? Colors = null, bool Enabled = true,
    bool ReadOnly = false, string? Prefix = null, string? Suffix = null)
{
    /// <summary>Replaces the decorative search icon with an owned widget.</summary>
    [UiDslOptions] public UiWidget? LeadingContent { get; init; }
    /// <summary>Replaces the built-in clear action with an owned widget.</summary>
    [UiDslOptions] public UiWidget? TrailingContent { get; init; }
    /// <summary>Shown in the editing lane while the query and composition are empty.</summary>
    [UiDslOptions] public UiWidget? PlaceholderContent { get; init; }
    /// <summary>Decorative content at the logical start of the query. Takes precedence over Prefix.</summary>
    [UiDslOptions] public UiWidget? PrefixContent { get; init; }
    /// <summary>Decorative content at the logical end of the query. Takes precedence over Suffix.</summary>
    [UiDslOptions] public UiWidget? SuffixContent { get; init; }
    [UiDslOptions] public UiTextInputRules? InputRules { get; init; }
    [UiDslOptions] public UiTextDisplayGrouping? DisplayGrouping { get; init; }
    /// <summary>Enables a vertically scrolling, wrapped search editor with the specified row limits.</summary>
    [UiDslOptions] public Material3TextFieldLineLimits? LineLimits { get; init; }
    /// <summary>Sets the Material type scale for the query and plain-text decorations.</summary>
    [UiDslOptions] public Material3TextStyle TextStyle { get; init; } = Material3TextStyle.BodyLarge;
    /// <summary>Overrides the query typography and paragraph layout.</summary>
    [UiDslOptions] public Material3TextFieldTextStyle? EditorTextStyle { get; init; }
    /// <summary>Sets the container's logical corner radii and focus outline.</summary>
    [UiDslOptions] public Material3SurfaceCorners? Corners { get; init; }
    /// <summary>Uses a normalized polygon for the container and focus outline.</summary>
    [UiDslOptions] public Material3SurfacePolygon? Polygon { get; init; }
    /// <summary>Publishes the editor's hover, press and focus interactions to a caller-owned source.</summary>
    [UiDslOptions] public UiInteractionSource? InteractionSource { get; init; }
    /// <summary>Supplies a caller-owned scroll state for the editor's horizontal or vertical text viewport.</summary>
    [UiDslOptions] public UiTextScrollState? ScrollState { get; init; }
    /// <summary>Configures editor actions. The search field uses the Search IME action and submits through onSearch.</summary>
    [UiDslOptions] public UiTextKeyboardOptions? KeyboardOptions { get; init; }
    /// <summary>Accessible status for the expanded search. Null uses “Suggestions available”.</summary>
    [UiDslOptions] public string? SuggestionsAvailableLabel { get; init; }
    public UiTextInputTransformation? InputTransformation { get; init; }
    [UiDslOptions] public UiTextDisplayTransformation? DisplayTransformation { get; init; }
    [UiDslOptions] public UiTextDisplayStyling? DisplayStyling { get; init; }
    [UiDslOptions] public UiTextDisplayParagraphStyling? DisplayParagraphStyling { get; init; }
}

public static partial class Material
{
    public static UiWidget SearchBar(string label, UiBinding<string> value, Action? onSearch = null,
        string? placeholder = null, float width = 360, string clearLabel = "Clear search")
        => SearchBar(SearchEditor<SearchToolbarEditorFrame>(label, value, onSearch, placeholder, width, clearLabel));

    /// <summary>Creates a search field for use inside a search bar, expanded search or search app bar.</summary>
    public static UiWidget SearchInputField(string label, UiBinding<string> value, Action? onSearch = null,
        string? placeholder = null, float width = 360, string clearLabel = "Clear search", Material3SearchInputOptions? options = null)
        => CreateSearchInputField(label, value, onSearch, placeholder, width, clearLabel, options, null);

    /// <summary>Uses the same state as the collapsed bar and expanded surface to coordinate input and suggestions.</summary>
    public static UiWidget SearchInputField(Material3SearchBarState state, string label, UiBinding<string> value,
        Action? onSearch = null, string? placeholder = null, float width = 360, string clearLabel = "Clear search",
        Material3SearchInputOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        return CreateSearchInputField(label, value, onSearch, placeholder, width, clearLabel, options,
            state.CreateInputNavigation(value, options?.SuggestionsAvailableLabel));
    }

    private static void ValidateAffix(string? text, string name)
    {
        if (text.AsSpan().IndexOfAny('\r', '\n') >= 0)
            throw new ArgumentException("Field affixes must fit on one line.", name);
    }

    private static UiWidget CreateSearchInputField(string label, UiBinding<string> value, Action? onSearch, string? placeholder,
        float width, string clearLabel, Material3SearchInputOptions? options, UiTextInputNavigation? navigation)
    {
        ValidateAffix(options?.Prefix, nameof(Material3SearchInputOptions.Prefix));
        ValidateAffix(options?.Suffix, nameof(Material3SearchInputOptions.Suffix));
        if (options is null)
            return SearchEditor<SearchToolbarEditorFrame>(label, value, onSearch, placeholder, width, clearLabel, navigation: navigation);
        if (options.Corners is not null && options.Polygon is not null)
            throw new ArgumentException("Specify either search field corners or a polygon.", nameof(options));
        options.Corners?.Validate();
        options.EditorTextStyle?.ToDefaults().Validate();
        var decorations = SearchDecorations(options);
        var children = new HashSet<UiWidget>(ReferenceEqualityComparer.Instance);
        foreach (var child in new[] { options.LeadingContent, options.TrailingContent, options.PlaceholderContent,
            options.PrefixContent, options.SuffixContent })
            if (child is not null && !children.Add(child))
                throw new ArgumentException("Each search slot requires its own widget instance.", nameof(options));
        var editor = options.LineLimits is { } limits
            ? CreateMultilineSearchInput(label, value, onSearch, placeholder, width, clearLabel, options, limits, navigation)
            : SearchEditor<SearchToolbarEditorFrame>(label, value, onSearch, placeholder, width, clearLabel, options, navigation);
        OwnInputDecorations(editor, decorations);
        return editor;
    }

    private static (string Key, UiWidget? Widget)[] SearchDecorations(Material3SearchInputOptions options)
        => [("material.search.placeholder", options.PlaceholderContent), ("material.search.prefix", options.PrefixContent),
            ("material.search.suffix", options.SuffixContent)];

    public static UiWidget AppBarWithSearch(string title, UiBinding<string> value, Action? onSearch = null,
        string? placeholder = null, string clearLabel = "Clear search")
    {
        var editor = SearchEditor<SearchToolbarEditorFrame>(title, value, onSearch, placeholder, 360, clearLabel);
        return AppBarWithSearch(editor);
    }

    public static UiWidget DockedSearchBar(string label, UiBinding<string> value, UiBinding<bool> expanded, UiWidget results,
        Action? onSearch = null, string? placeholder = null, float width = DefaultDockedSearchWidth, float resultsHeight = float.PositiveInfinity,
        string clearLabel = "Clear search")
    {
        ArgumentNullException.ThrowIfNull(expanded);
        var editor = SearchEditor<SearchToolbarEditorFrame>(label, value,
            () => { expanded.Value = true; onSearch?.Invoke(); }, placeholder, width, clearLabel);
        editor.FocusChanged = focused => { if (focused) expanded.Value = true; };
        return CreateInlineDockedSearch(label, editor, expanded, results, SearchResultsHeightLimit(resultsHeight), reducedMotion: false, width: width);
    }

    public static UiWidget ExpandedDockedSearchBar(string label, UiBinding<string> value, UiBinding<bool> expanded, UiWidget results,
        Action? onSearch = null, string? placeholder = null, float width = 360, float resultsHeight = float.PositiveInfinity,
        string clearLabel = "Clear search")
        => CreateBoundDockedSearch(label, value, expanded, results, onSearch, placeholder, width, resultsHeight, 0, clearLabel,
            MaterialSearchPresentation.Docked);

    public static UiWidget ExpandedDockedSearchBarWithGap(string label, UiBinding<string> value, UiBinding<bool> expanded, UiWidget results,
        Action? onSearch = null, string? placeholder = null, float width = 360, float resultsHeight = float.PositiveInfinity,
        float gap = 2, string clearLabel = "Clear search")
        => CreateBoundDockedSearch(label, value, expanded, results, onSearch, placeholder, width, resultsHeight, gap, clearLabel,
            MaterialSearchPresentation.DockedWithGap);

    public static UiWidget ExpandedFullScreenSearchBar(string label, UiBinding<string> value, UiBinding<bool> expanded,
        UiWidget results, Action? onSearch = null, string? placeholder = null, string clearLabel = "Clear search",
        string closeLabel = "Close")
        => CreateFullscreenSearch(label, value, expanded, results, onSearch, placeholder, clearLabel, closeLabel, contained: false);

    public static UiWidget ExpandedFullScreenContainedSearchBar(string label, UiBinding<string> value, UiBinding<bool> expanded,
        UiWidget results, Action? onSearch = null, string? placeholder = null, string clearLabel = "Clear search",
        string closeLabel = "Close")
        => CreateFullscreenSearch(label, value, expanded, results, onSearch, placeholder, clearLabel, closeLabel, contained: true);

    private static UiSearchBox<MaterialSearchPresentation<SearchEditorFrame>> SearchEditor(string label, UiBinding<string> value, Action? onSearch,
        string? placeholder, float width, string clearLabel)
        => SearchEditor<SearchEditorFrame>(label, value, onSearch, placeholder, width, clearLabel);

    private static UiSearchBox<MaterialSearchPresentation<TFrame>> SearchEditor<TFrame>(string label, UiBinding<string> value, Action? onSearch,
        string? placeholder, float width, string clearLabel, Material3SearchInputOptions? options = null,
        UiTextInputNavigation? navigation = null)
        where TFrame : ISearchEditorFrame
        => new MaterialSearchEditor<TFrame>(label, value, SearchEditorOptions(placeholder, width, clearLabel, options, onSearch),
            options?.Enabled != false)
        {
            InteractionSource = options?.InteractionSource,
            SearchNavigation = navigation
        };

    private static UiSearchBoxOptions SearchEditorOptions(string? placeholder, float width, string clearLabel,
        Material3SearchInputOptions? options, Action? onSearch)
        => new(Width: width, Placeholder: placeholder,
            ReadOnly: options?.ReadOnly == true, ClearLabel: clearLabel)
            {
                PreserveLineBreaks = true,
                ScrollState = options?.ScrollState,
                KeyboardOptions = SearchKeyboardOptions(options?.KeyboardOptions, onSearch),
                PresentationData = options is null ? null : new SearchInputVisuals(options),
                Configuration = options is null ? null : new(
                    new UiInputOptions
                    {
                        InputRules = options.InputRules,
                        InputTransformation = options.InputTransformation,
                        DisplayGrouping = options.DisplayGrouping,
                        DisplayTransformation = options.DisplayTransformation,
                        DisplayStyling = options.DisplayStyling,
                        DisplayParagraphStyling = options.DisplayParagraphStyling,
                        TextGeometricTransform = options.EditorTextStyle?.TextGeometricTransform,
                        Shaping = options.EditorTextStyle?.CreateShaping() ?? default,
                        PublishDisplayText = options.DisplayGrouping is not null || options.DisplayTransformation is not null ||
                            options.DisplayStyling is not null || options.DisplayParagraphStyling is not null
                    },
                    options.LeadingContent is { } leading ? new("material.search.leading", leading, new(48, 48)) : null,
                    options.TrailingContent is { } trailing ? new("material.search.trailing", trailing, new(48, 48)) : null)
            };

    private static readonly UiTextKeyboardOptions DefaultMaterialSearchKeyboardOptions = new(UiTextImeAction.Search)
        { ShowKeyboardOnFocus = true };

    private static UiTextKeyboardOptions SearchKeyboardOptions(UiTextKeyboardOptions? options, Action? onSearch)
    {
        if (options is null && onSearch is null)
            return DefaultMaterialSearchKeyboardOptions;
        return MaterialKeyboardOptions(options) with
        {
            ImeAction = UiTextImeAction.Search,
            DefaultAction = onSearch
        };
    }

    private sealed class MaterialSearchEditor<TFrame>(string label, UiBinding<string> value, UiSearchBoxOptions options, bool enabled)
        : UiSearchBox<MaterialSearchPresentation<TFrame>>(label, value, options: options) where TFrame : ISearchEditorFrame
    {
        protected override void RenderControl(UiImmediateContext ui)
        {
            if (enabled)
            {
                base.RenderControl(ui);
                return;
            }
            ui.BeginDisabled();
            try { base.RenderControl(ui); }
            finally { ui.EndDisabled(); }
        }
    }

    private sealed class SearchInputVisuals(Material3SearchInputOptions options)
    {
        private MaterialColorTransition? _container;

        internal Material3SearchInputOptions Options { get; } = options;

        internal UiColor Container(UiControlContext context, UiColor target)
        {
            var ui = context.Immediate;
            var spring = _container ?? new(target, context.TimeSeconds);
            var fill = spring.Advance(context.TimeSeconds, target, Material3Theme.Spring(context.Theme, Material3SpringRole.FastEffects),
                snap: ui.HostPrefersReducedMotion || context.Theme.ForcedColors.HasValue);
            _container = spring;
            if (!spring.Settled)
                ui.RequestFrameAt(context.TimeSeconds + 1d / 60);
            return fill;
        }
    }

    private static UiWidget CreateFullscreenSearch(string label, UiBinding<string> value, UiBinding<bool> expanded, UiWidget results,
        Action? onSearch, string? placeholder, string clearLabel, string closeLabel, bool contained)
    {
        var state = new Material3SearchBarState(expanded);
        var input = SearchInputField(state, label, value, onSearch, placeholder, clearLabel: clearLabel);
        return CreateSearchTransition(label, input, state, results, closeLabel, reducedMotion: false,
            contained ? MaterialSearchPresentation.Contained : MaterialSearchPresentation.FullScreen, null, 0, BoundSearchWindow);
    }

    private interface ISearchEditorFrame
    {
        static abstract UiColor Fill(UiTheme theme);
    }

    private readonly struct SearchEditorFrame : ISearchEditorFrame
    {
        public static UiColor Fill(UiTheme theme)
        {
            ref readonly var colors = ref Material3Theme.Colors(theme);
            return theme.ForcedColors?.Canvas ?? colors.SurfaceContainerHigh ?? colors.SurfaceContainer;
        }
    }

    private readonly struct SearchToolbarEditorFrame : ISearchEditorFrame
    {
        public static UiColor Fill(UiTheme theme) => default;
    }

    private readonly struct MaterialSearchPresentation<TFrame> : IUiSearchBoxPresentation where TFrame : ISearchEditorFrame
    {
        public static bool KeepClearForText => true;
        public static float MaximumWidth => float.PositiveInfinity;
        public static UiControlTypographyScope BeginText(UiControlContext context, UiSearchBoxOptions options)
        {
            var input = (options.PresentationData as SearchInputVisuals)?.Options;
            var style = input?.TextStyle ?? Material3TextStyle.BodyLarge;
            return BeginMaterialEditorTypography(context, input?.EditorTextStyle, style);
        }

        private static UiControlTypographyScope BeginSearchScale(UiControlContext context, Material3TextStyle style)
        {
            if (style == Material3TextStyle.BodyLarge && Material3Theme.TextRole(context.Theme, style) is null)
                return context.BeginTypography<UiRegularTypeface, BodyLargeScale>();
            return BeginMaterialTypography(context, style);
        }

        public static UiVector2 Measure(UiControlContext context, UiSearchBoxOptions options)
        {
            using var text = BeginText(context, options);
            return new(options.Width, MathF.Max(56, text.LineHeight + 8));
        }

        public static UiInputLayout Arrange(UiControlContext context, UiRect bounds, UiSearchBoxOptions options, bool clearSlot)
        {
            var edge = MathF.Min(24, MathF.Min(bounds.Width / 3, bounds.Height));
            var pad = MathF.Min(16, bounds.Width / 8);
            var leadingSize = SlotSize(options.BeforeSlot);
            var trailingSize = SlotSize(options.AfterSlot);
            var hasTrailing = options.AfterSlot.HasValue || clearSlot && !options.ReadOnly;
            var start = pad + leadingSize.X + MathF.Min(12, bounds.Width / 8);
            var end = pad + (hasTrailing ? trailingSize.X : 0);
            var lane = new UiRect(bounds.X + (options.RightToLeft ? end : start), bounds.Y,
                MathF.Max(0, bounds.Width - start - end), bounds.Height);
            var customization = (options.PresentationData as SearchInputVisuals)?.Options;
            var prefixWidget = customization?.PrefixContent;
            var suffixWidget = customization?.SuffixContent;
            var prefix = AffixWidth(prefixWidget, customization?.Prefix);
            var suffix = AffixWidth(suffixWidget, customization?.Suffix);
            var budget = lane.Width / 2;
            if (prefix + suffix > budget)
            {
                // Show a decoration at its full measured width or let the query use that space.
                if (prefixWidget is not null && prefix > budget)
                    prefix = 0;
                if (suffixWidget is not null && suffix > budget)
                    suffix = 0;
                if (prefixWidget is not null && suffixWidget is not null && prefix + suffix > budget)
                {
                    if (prefix <= suffix)
                        suffix = 0;
                    else
                        prefix = 0;
                }
                if (prefix + suffix > budget)
                {
                    if (prefixWidget is null && suffixWidget is null)
                        prefix = MathF.Min(prefix, MathF.Max(budget / 2, budget - suffix));
                    else if (prefixWidget is null)
                        prefix = MathF.Min(prefix, budget - suffix);
                    suffix = MathF.Min(suffix, budget - prefix);
                }
            }
            var edit = lane with { X = lane.X + (options.RightToLeft ? suffix : prefix), Width = lane.Width - prefix - suffix };
            var innerY = bounds.Y + (bounds.Height - context.TypographyLineHeight) / 2;
            return new(new(bounds.Width, bounds.Height), bounds, new(edit.X, innerY, edit.Width, context.TypographyLineHeight),
                default, context.TypographyLineHeight)
            {
                Before = IconBounds(leadingSize, right: options.RightToLeft),
                After = hasTrailing ? IconBounds(trailingSize, right: !options.RightToLeft) : null,
                Editing = edit,
                LabelLane = lane,
                AlignTextRight = options.RightToLeft,
                Options = new(options.ReadOnly ? UiInputTextFlags.ReadOnly : UiInputTextFlags.None, options.Placeholder, options.Invalid)
                {
                    ImeOwnsSearchKeys = true
                }
            };

            float AffixWidth(UiWidget? widget, string? text)
            {
                if (widget is not null)
                {
                    var size = MeasureInputDecoration(context.Immediate, widget);
                    return size.X > 0 && size.Y <= context.TypographyLineHeight ? size.X + 4 : 0;
                }
                if (string.IsNullOrEmpty(text))
                    return 0;
                using var decoration = customization?.EditorTextStyle is not null ? BeginSearchScale(context, customization.TextStyle) : default;
                var width = context.MeasureTextBlock(text).Size.X;
                return width > 0 ? width + 4 : 0;
            }
            UiVector2 SlotSize(UiInputSlot? slot) => slot is { } content
                ? new(MathF.Min(content.Size.X, bounds.Width / 4), MathF.Min(content.Size.Y, bounds.Height))
                : new(edge, edge);
            UiRect IconBounds(UiVector2 size, bool right) => new(
                right ? bounds.X + bounds.Width - pad - size.X : bounds.X + pad,
                bounds.Y + (bounds.Height - size.Y) / 2, size.X, size.Y);
        }

        public static void Paint(UiControlContext context, UiInputLayout layout, UiInputEditResult edit,
            UiSearchBoxOptions options, UiButtonInteraction clear, bool showClear)
        {
            var focused = edit.Active || edit.FocusWithin || (edit.ExternalInteractions & UiInteraction.Focus) != 0;
            var paint = PaintSearchChrome(context, layout, options, focused,
                edit.Text.Length == 0 && string.IsNullOrEmpty(edit.CompositionText), clear, showClear);
            using var clip = context.Clip(layout.EditingBounds);
            context.PaintEditableText(layout, edit, paint);
        }

        internal static UiInputTextPaint PaintSearchChrome(UiControlContext context, UiInputLayout layout, UiSearchBoxOptions options,
            bool focused, bool empty, UiButtonInteraction clear = default, bool showClear = false)
        {
            var theme = context.Theme;
            ref readonly var colors = ref Material3Theme.Colors(theme);
            var forced = theme.ForcedColors;
            var enabled = context.IsEnabled;
            var visuals = options.PresentationData as SearchInputVisuals;
            var focus = enabled && focused;
            var customization = visuals?.Options;
            var palette = customization?.Colors;
            var state = SearchColorState(context, palette, focus);
            var onSurface = colors.OnSurface;
            var variant = colors.OnSurfaceVariant ?? colors.OnSurface;
            var foreground = Resolve(customization?.EditorTextStyle?.Color ?? state?.Text, onSurface);
            var leading = Resolve(state?.LeadingIcon, onSurface);
            var trailing = Resolve(state?.TrailingIcon, enabled ? variant : onSurface);
            var cursor = forced?.Highlight ?? palette?.Cursor ?? colors.Primary;
            var selection = forced?.Highlight ?? palette?.SelectionBackground ?? Material3Theme.SelectionBackground(colors.Primary);
            var outline = focus ? forced?.Highlight ?? colors.Primary : forced?.CanvasText ?? default;
            var target = forced?.Canvas ?? state?.Container ?? TFrame.Fill(theme);
            var fill = visuals is not null && palette is not null ? visuals.Container(context, target) : target;
            var outlineWidth = focus ? 2 : forced.HasValue ? 1 : 0;
            if (context.Immediate.SharedSurfaceOutline(layout.Field) is { } host)
            {
                // The host already fills and clips this allocation. An editor color override
                // uses that same clip, and its focus indicator follows the host's outline.
                if ((fill.Rgba >> 24) != 0)
                    context.Frame(layout.Field, fill, default, 0, 0);
                if (outlineWidth > 0)
                    host.PaintOutline(context, layout.Field, outline, outlineWidth);
            }
            else
            {
                var corners = customization?.Corners?.Resolve(new(layout.Field.Width, layout.Field.Height), options.RightToLeft);
                var polygon = customization?.Polygon?.ForDirection(options.RightToLeft);
                if (corners.HasValue || polygon is not null)
                {
                    var shape = new UiRoundedSurfaceStyle(fill, foreground, 0, default, default,
                        RoundBottomCorners: true, Corners: corners, Polygon: polygon);
                    shape.Paint(context, layout.Field);
                    if (outlineWidth > 0)
                        shape.PaintOutline(context, layout.Field, outline, outlineWidth);
                }
                else
                    context.Frame(layout.Field, fill, outline, layout.Field.Height / 2, outlineWidth);
            }
            if (options.BeforeSlot is null && layout.Before is { Width: > 0 } icon)
            {
                context.Frame(new(icon.X + icon.Width * .12f, icon.Y + icon.Height * .12f, icon.Width * .56f, icon.Height * .56f),
                    default, leading, icon.Width * .28f, 2);
                MarkLine(context, icon, leading, .60f, .60f, .86f, .86f);
            }
            if (showClear && layout.After is { } closeBounds)
            {
                if (clear.Held || clear.Hovered)
                    context.Frame(closeBounds, Material3Theme.WithOpacity(trailing, .1f), default, closeBounds.Height / 2, 0);
                CloseMark.Paint(context, closeBounds, trailing, clear);
            }
            if (customization is not null && layout.LabelLane is { } lane)
            {
                var content = layout.Content;
                var left = new UiRect(lane.X, content.Y, MathF.Max(0, content.X - lane.X - 4), content.Height);
                var end = content.X + content.Width;
                var right = new UiRect(end + 4, content.Y, MathF.Max(0, lane.X + lane.Width - end - 4), content.Height);
                PaintDecoration(customization.PrefixContent, customization.Prefix, options.RightToLeft ? right : left,
                    Resolve(state?.Prefix, variant), options.RightToLeft);
                PaintDecoration(customization.SuffixContent, customization.Suffix, options.RightToLeft ? left : right,
                    Resolve(state?.Suffix, variant), !options.RightToLeft);
            }
            if (empty)
            {
                var tint = Resolve(state?.Placeholder, enabled ? variant : onSurface);
                PaintDecoration(customization?.PlaceholderContent, options.Placeholder, layout.Content, tint, options.RightToLeft);
            }
            return new(foreground, selection, cursor) { Typography = true };

            UiColor Resolve(UiColor? custom, UiColor standard) => ResolveSearchInputColor(context, custom, standard);

            void PaintDecoration(UiWidget? widget, string? text, UiRect bounds, UiColor ink, bool rightAlign)
            {
                if (bounds.Width <= 0 || bounds.Height <= 0)
                    return;
                using var affixClip = context.Clip(bounds);
                if (widget is not null)
                    PaintInputDecoration(context, widget, bounds, ink, rightAlign);
                else if (!string.IsNullOrEmpty(text))
                {
                    using var decoration = customization?.EditorTextStyle is not null ? BeginSearchScale(context, customization.TextStyle) : default;
                    context.TypographyTextBlock(context.MeasureTextBlock(text), bounds, ink,
                        rightAlign ? UiItemHorizontalAlign.Right : UiItemHorizontalAlign.Left);
                }
            }
        }

        public static UiColor? SlotColor(UiControlContext context, UiSearchBoxOptions options, UiInputEditResult edit, bool before)
            => SearchSlotColor(context, options, edit.Active || edit.FocusWithin, before);

        internal static UiColor SearchSlotColor(UiControlContext context, UiSearchBoxOptions options, bool focused, bool before)
        {
            var visuals = options.PresentationData as SearchInputVisuals;
            var state = SearchColorState(context, visuals?.Options.Colors, focused);
            ref readonly var colors = ref Material3Theme.Colors(context.Theme);
            var standard = before || !context.IsEnabled ? colors.OnSurface : colors.OnSurfaceVariant ?? colors.OnSurface;
            return ResolveSearchInputColor(context, before ? state?.LeadingIcon : state?.TrailingIcon, standard);
        }

        private static Material3TextFieldStateColors? SearchColorState(UiControlContext context, Material3TextFieldColors? palette,
            bool focused) => !context.IsEnabled ? palette?.Disabled
            : focused ? palette?.Focused : palette?.Unfocused;

        private static UiColor ResolveSearchInputColor(UiControlContext context, UiColor? custom, UiColor standard)
            => context.IsEnabled ? context.Theme.ForcedColors?.CanvasText ?? custom ?? standard
                : context.Theme.ForcedColors?.GrayText ?? custom ?? WithFieldAlpha(standard, 97);
    }
}

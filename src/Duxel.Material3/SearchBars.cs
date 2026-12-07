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
    /// <summary>Sets the container's logical corner radii and focus outline.</summary>
    [UiDslOptions] public Material3SurfaceCorners? Corners { get; init; }
    /// <summary>Uses a normalized polygon for the container and focus outline.</summary>
    [UiDslOptions] public Material3SurfacePolygon? Polygon { get; init; }
    public UiTextInputTransformation? InputTransformation { get; init; }
    public UiTextDisplayTransformation? DisplayTransformation { get; init; }
}

public static partial class Material
{
    public static UiWidget SearchBar(string label, UiBinding<string> value, Action? onSearch = null,
        string? placeholder = null, float width = 360, string clearLabel = "Clear search")
        => SearchEditor(label, value, onSearch, placeholder, width, clearLabel);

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
            state.CreateInputNavigation(value));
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
        var decorations = SearchDecorations(options);
        var children = new HashSet<UiWidget>(ReferenceEqualityComparer.Instance);
        foreach (var child in new[] { options.LeadingContent, options.TrailingContent, options.PlaceholderContent,
            options.PrefixContent, options.SuffixContent })
            if (child is not null && !children.Add(child))
                throw new ArgumentException("Each search slot requires its own widget instance.", nameof(options));
        var editor = options.LineLimits is { } limits
            ? CreateMultilineSearchInput(label, value, onSearch, placeholder, width, clearLabel, options, limits, navigation)
            : SearchEditor<SearchToolbarEditorFrame>(label, value, onSearch, placeholder, width, clearLabel, options, navigation);
        OwnSearchDecorations(editor, decorations);
        return editor;
    }

    private static (string Key, UiWidget? Widget)[] SearchDecorations(Material3SearchInputOptions options)
        => [("material.search.placeholder", options.PlaceholderContent), ("material.search.prefix", options.PrefixContent),
            ("material.search.suffix", options.SuffixContent)];

    private static void OwnSearchDecorations(UiWidget editor, (string Key, UiWidget? Widget)[] decorations)
    {
        foreach (var (key, child) in decorations)
            if (child is not null)
                editor.ValidateOwnedChild(key, child);
        foreach (var (key, child) in decorations)
            if (child is not null)
                editor.OwnChild(key, child);
    }

    public static UiWidget AppBarWithSearch(string title, UiBinding<string> value, Action? onSearch = null,
        string? placeholder = null, string clearLabel = "Clear search")
    {
        var editor = SearchEditor<SearchToolbarEditorFrame>(title, value, onSearch, placeholder, 360, clearLabel);
        var input = new SearchToolbarInput(editor);
        return CreateSearchTopBar(BarSlots(input, null, null), input);
    }

    public static UiWidget DockedSearchBar(string label, UiBinding<string> value, UiBinding<bool> expanded, UiWidget results,
        Action? onSearch = null, string? placeholder = null, float width = 360, float resultsHeight = 240,
        string clearLabel = "Clear search")
        => CreateDockedSearch(label, value, expanded, results, onSearch, placeholder, width, resultsHeight, 0, clearLabel);

    public static UiWidget ExpandedDockedSearchBar(string label, UiBinding<string> value, UiBinding<bool> expanded, UiWidget results,
        Action? onSearch = null, string? placeholder = null, float width = 360, float resultsHeight = 240,
        string clearLabel = "Clear search")
        => CreateDockedSearch(label, value, expanded, results, onSearch, placeholder, width, resultsHeight, 2, clearLabel);

    public static UiWidget ExpandedDockedSearchBarWithGap(string label, UiBinding<string> value, UiBinding<bool> expanded, UiWidget results,
        Action? onSearch = null, string? placeholder = null, float width = 360, float resultsHeight = 240,
        float gap = 8, string clearLabel = "Clear search")
        => CreateDockedSearch(label, value, expanded, results, onSearch, placeholder, width, resultsHeight, gap, clearLabel);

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
        => new MaterialSearchEditor<TFrame>(label, value, SearchEditorOptions(placeholder, width, clearLabel, options), options?.Enabled != false)
        {
            Submitted = onSearch is null ? null : _ => onSearch(),
            SearchNavigation = navigation
        };

    private static UiSearchBoxOptions SearchEditorOptions(string? placeholder, float width, string clearLabel,
        Material3SearchInputOptions? options, UiWidget? defaultTrailing = null)
        => new(Width: width, Placeholder: placeholder,
            ReadOnly: options?.ReadOnly == true, ClearLabel: clearLabel)
            {
                PresentationData = options,
                Configuration = options is null ? null : new(
                    new UiInputOptions
                    {
                        InputRules = options.InputRules,
                        InputTransformation = options.InputTransformation,
                        DisplayGrouping = options.DisplayGrouping,
                        DisplayTransformation = options.DisplayTransformation,
                        PublishDisplayText = options.DisplayGrouping is not null || options.DisplayTransformation is not null
                    },
                    options.LeadingContent is { } leading ? new("material.search.leading", leading, new(48, 48)) : null,
                    (options.TrailingContent ?? defaultTrailing) is { } trailing ? new("material.search.trailing", trailing, new(48, 48)) : null)
            };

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

    private static UiWidget CreateDockedSearch(string label, UiBinding<string> value, UiBinding<bool> expanded, UiWidget results,
        Action? onSearch, string? placeholder, float width, float resultsHeight, float gap, string clearLabel)
    {
        ArgumentNullException.ThrowIfNull(expanded);
        ArgumentNullException.ThrowIfNull(results);
        if (!float.IsFinite(resultsHeight) || resultsHeight <= 0)
            throw new ArgumentOutOfRangeException(nameof(resultsHeight));
        if (!float.IsFinite(gap) || gap < 0)
            throw new ArgumentOutOfRangeException(nameof(gap));
        var input = SearchEditor(label, value, () => { expanded.Value = true; onSearch?.Invoke(); }, placeholder, width, clearLabel);
        input.FocusChanged = focused => { if (focused) expanded.Value = true; };
        input.EscapePressed = () => expanded.Value = false;
        var viewport = Dux.ScrollView(results, new UiScrollOptions(Height: resultsHeight));
        var surface = new UiContainerBox<UiBoxContainerLayout, SearchResultsSurface>(viewport,
            new(Width: width, Padding: new UiEdgeInsets(8)));
        return new SearchResultsLayout(input, surface, expanded, gap);
    }

    private static UiWidget CreateFullscreenSearch(string label, UiBinding<string> value, UiBinding<bool> expanded, UiWidget results,
        Action? onSearch, string? placeholder, string clearLabel, string closeLabel, bool contained)
    {
        ArgumentNullException.ThrowIfNull(expanded);
        ArgumentNullException.ThrowIfNull(results);
        var input = SearchEditor(label, value, onSearch, placeholder, contained ? 480 : 640, clearLabel);
        input.EscapePressed = () => expanded.Value = false;
        return CreateFullscreenSearch(label, input, expanded, results, closeLabel, contained, reducedMotion: false);
    }

    private static UiWidget CreateFullscreenSearch(string label, UiWidget input, UiBinding<bool> expanded,
        UiWidget results, string closeLabel, bool contained, bool reducedMotion)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(expanded);
        ArgumentNullException.ThrowIfNull(results);
        var content = Dux.Column(new UiFlexOptions(Spacing: 12, CrossAxisAlignment: UiCrossAxisAlignment.Stretch), input, results);
        UiWidget body = contained ? new UiContainerBox<UiBoxContainerLayout, SearchResultsSurface>(content,
            new(Width: 640, Padding: new UiEdgeInsets(16), Alignment: UiAlignment.Center)) : content;
        return new UiOverlayDrawer<BottomSheetPresentation>(label, body,
            options: new(Position: UiDrawerPosition.Bottom, Size: UiDrawerSize.Full, CloseLabel: closeLabel,
                MotionEnabled: !reducedMotion)) { Open = expanded };
    }

    private sealed class SearchResultsLayout(UiWidget input, UiWidget results, UiBinding<bool> open, float gap)
        : UiArrangedChildrenWidget([input, results])
    {
        private bool _showResults;
        protected override bool CanRetainPreparedArrangement => false;
        protected override bool ShouldRenderChild(int index) => index == 0 || _showResults;

        protected override UiVector2 ArrangeChildren(UiControlContext context, Span<UiRect> bounds)
        {
            var limits = context.LayoutConstraints;
            var top = context.MeasureConstrained(Children[0], new(0, limits.MaxWidth, 0, limits.MaxHeight));
            bounds[0] = new(0, 0, top.X, top.Y);
            _showResults = open.Value;
            if (!_showResults)
            {
                bounds[1] = default;
                return context.ConstrainToLayout(top);
            }
            var y = top.Y + gap;
            var bottom = context.MeasureConstrained(Children[1], new(0, top.X, 0, MathF.Max(0, limits.MaxHeight - y)));
            bounds[1] = new(0, y, bottom.X, bottom.Y);
            return context.ConstrainToLayout(new(MathF.Max(top.X, bottom.X), y + bottom.Y));
        }
    }

    private readonly struct SearchResultsSurface : IUiContainerPresentation
    {
        public static void Paint(UiControlContext context, UiRect bounds)
        {
            var theme = context.Theme;
            ref readonly var colors = ref Material3Theme.Colors(theme);
            context.Frame(bounds, theme.ForcedColors?.Canvas ?? colors.SurfaceContainerHigh ?? colors.SurfaceContainer,
                theme.ForcedColors?.CanvasText ?? default, 24, theme.ForcedColors.HasValue ? 1 : 0);
        }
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
            var style = (options.PresentationData as Material3SearchInputOptions)?.TextStyle ?? Material3TextStyle.BodyLarge;
            if (style == Material3TextStyle.BodyLarge)
                return context.BeginTypography<UiRegularTypeface, BodyLargeScale>();
            var metrics = Material3Typography.GetMetrics(style);
            return metrics.Weight switch
            {
                Material3FontWeight.Bold => context.BeginTypography<UiBoldTypeface>(metrics.Size, metrics.LineHeight, metrics.LetterSpacing),
                Material3FontWeight.Medium => context.BeginTypography<UiSemiboldTypeface>(metrics.Size, metrics.LineHeight, metrics.LetterSpacing),
                _ => context.BeginTypography<UiRegularTypeface>(metrics.Size, metrics.LineHeight, metrics.LetterSpacing)
            };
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
            var customization = options.PresentationData as Material3SearchInputOptions;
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
                    var size = MeasureSearchDecoration(context.Immediate, widget);
                    return size.X > 0 && size.Y <= context.TypographyLineHeight ? size.X + 4 : 0;
                }
                var width = string.IsNullOrEmpty(text) ? 0 : context.MeasureTextBlock(text).Size.X;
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
            var paint = PaintSearchChrome(context, layout, options, edit.Active || edit.FocusWithin,
                edit.Text.Length == 0 && string.IsNullOrEmpty(edit.CompositionText), clear, showClear);
            using var clip = context.Clip(layout.EditingBounds);
            context.PaintEditableText(layout, edit, paint);
        }

        internal static UiInputTextPaint PaintSearchChrome(UiControlContext context, UiInputLayout layout, UiSearchBoxOptions options,
            bool hasFocus, bool empty, UiButtonInteraction clear = default, bool showClear = false)
        {
            var theme = context.Theme;
            ref readonly var colors = ref Material3Theme.Colors(theme);
            var forced = theme.ForcedColors;
            var enabled = context.IsEnabled;
            var focus = enabled && hasFocus;
            var customization = options.PresentationData as Material3SearchInputOptions;
            var palette = customization?.Colors;
            var state = SearchColorState(context, palette, hasFocus);
            var onSurface = colors.OnSurface;
            var variant = colors.OnSurfaceVariant ?? colors.OnSurface;
            var foreground = Resolve(state?.Text, onSurface);
            var leading = Resolve(state?.LeadingIcon, onSurface);
            var trailing = Resolve(state?.TrailingIcon, enabled ? variant : onSurface);
            var cursor = forced?.Highlight ?? palette?.Cursor ?? colors.Primary;
            var selection = forced?.Highlight ?? palette?.SelectionBackground ?? WithFieldAlpha(colors.Primary, 102);
            var outline = focus ? forced?.Highlight ?? colors.Primary : forced?.CanvasText ?? default;
            var fill = forced?.Canvas ?? state?.Container ?? TFrame.Fill(theme);
            var outlineWidth = focus ? 2 : forced.HasValue ? 1 : 0;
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
                {
                    var ui = context.Immediate;
                    if (!ui.IsPresentationPass)
                        return;
                    using var defaults = ui.BeginTextDefaults(new(Color: ink));
                    var size = MeasureSearchDecoration(ui, widget);
                    if (size.X > bounds.Width + .001f || size.Y > bounds.Height + .001f)
                        return;
                    var x = rightAlign ? bounds.X + bounds.Width - size.X : bounds.X;
                    ui.PushStyleColor(UiStyleColor.Text, ink);
                    try { ui.RenderLayoutDecoration(widget, new(x, bounds.Y + (bounds.Height - size.Y) / 2, size.X, size.Y), clipOverflow: true); }
                    finally { ui.PopStyleColor(); }
                }
                else if (!string.IsNullOrEmpty(text))
                    context.TypographyTextBlock(context.MeasureTextBlock(text), bounds, ink,
                        rightAlign ? UiItemHorizontalAlign.Right : UiItemHorizontalAlign.Left);
            }
        }

        private static UiVector2 MeasureSearchDecoration(UiImmediateContext ui, UiWidget widget)
            => ui.MeasureClippedLayoutDecoration(widget, new UiBoxConstraints());

        public static UiColor? SlotColor(UiControlContext context, UiSearchBoxOptions options, UiInputEditResult edit, bool before)
            => SearchSlotColor(context, options, edit.Active || edit.FocusWithin, before);

        internal static UiColor SearchSlotColor(UiControlContext context, UiSearchBoxOptions options, bool focused, bool before)
        {
            var palette = (options.PresentationData as Material3SearchInputOptions)?.Colors;
            var state = SearchColorState(context, palette, focused);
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

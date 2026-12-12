using System.Globalization;
using Duxel.Core;

namespace Duxel.Material3;

/// <summary>A button group entry and the action it exposes when moved into the overflow menu.</summary>
[UiDslOptions]
public sealed record Material3ButtonGroupItem(string Label, Action? OnClick = null, UiBinding<bool>? Checked = null,
    Material3Symbol? Symbol = null, bool Enabled = true, float Weight = 0, UiWidget? Content = null,
    UiInteractionSource? InteractionSource = null, float? CompressionLimit = null, string? MenuLabel = null)
{
    [UiDslOptions]
    public Material3ConnectedButtonShapes? Shapes { get; init; }
    /// <summary>Overrides the group's vertical alignment for this item.</summary>
    [UiDslOptions]
    public UiCrossAxisAlignment? VerticalAlignment { get; init; }
    /// <summary>Owned interactive content displayed in this item's place inside the overflow popup.</summary>
    [UiDslOptions]
    public UiWidget? MenuContent { get; init; }
}

[UiDslOptions]
public sealed record Material3ButtonGroupOptions(float Spacing = 12, float ExpandedRatio = .15f,
    UiCrossAxisAlignment VerticalAlignment = UiCrossAxisAlignment.Start, bool ReducedMotion = false)
{
    internal bool Connected { get; init; }
    [UiDslOptions]
    public UiMainAxisAlignment HorizontalAlignment { get; init; } = UiMainAxisAlignment.Start;
    [UiDslOptions]
    public Material3ButtonGroupOverflowOptions? Overflow { get; init; }
}

/// <summary>Configures the trigger, open binding and surface of the button group's overflow menu.</summary>
[UiDslOptions]
public sealed record Material3ButtonGroupOverflowOptions(UiWidget? Trigger = null, UiBinding<bool>? Expanded = null,
    Material3MenuPopupOptions? Popup = null, Material3MenuSurfaceOptions? Surface = null);

[UiDslOptions]
public sealed record Material3ConnectedButtonChoice(string Value, string Label, Material3Symbol? Symbol = null,
    bool Enabled = true, float Weight = 0)
{
    [UiDslOptions]
    public Material3ConnectedButtonShapes? Shapes { get; init; }
    [UiDslOptions]
    public UiWidget? MenuContent { get; init; }
}

public static partial class Material
{
    /// <summary>Creates a connected row with independent actions and toggle bindings.</summary>
    public static UiWidget ConnectedButtonGroup(string overflowLabel, Material3ButtonGroupItem[] items,
        float spacing = 2, float expandedRatio = .15f, bool reducedMotion = false)
        => ButtonGroup(overflowLabel, items, new(spacing, expandedRatio, ReducedMotion: reducedMotion) { Connected = true });

    public static UiWidget ConnectedButtonGroup(string overflowLabel, Material3ButtonGroupItem[] items,
        Material3ButtonGroupOverflowOptions overflow, float spacing = 2, float expandedRatio = .15f, bool reducedMotion = false)
        => ButtonGroup(overflowLabel, items, new(spacing, expandedRatio, ReducedMotion: reducedMotion)
        { Connected = true, Overflow = overflow ?? throw new ArgumentNullException(nameof(overflow)) });

    /// <summary>Creates a connected row whose buttons and overflow menu share one selected value.</summary>
    public static UiWidget ConnectedButtonGroup(string overflowLabel, Material3ConnectedButtonChoice[] choices,
        UiBinding<string> selected, float spacing = 2, float expandedRatio = .15f, bool reducedMotion = false)
        => ConnectedButtonGroup(overflowLabel, BindConnectedChoices(choices, selected), spacing, expandedRatio, reducedMotion);

    public static UiWidget ConnectedButtonGroup(string overflowLabel, Material3ConnectedButtonChoice[] choices,
        UiBinding<string> selected, Material3ButtonGroupOverflowOptions overflow, float spacing = 2,
        float expandedRatio = .15f, bool reducedMotion = false)
        => ConnectedButtonGroup(overflowLabel, BindConnectedChoices(choices, selected), overflow, spacing, expandedRatio, reducedMotion);

    private static Material3ButtonGroupItem[] BindConnectedChoices(Material3ConnectedButtonChoice[] choices, UiBinding<string> selected)
    {
        ArgumentNullException.ThrowIfNull(choices);
        ArgumentNullException.ThrowIfNull(selected);
        var values = new HashSet<string>(StringComparer.Ordinal);
        var items = new Material3ButtonGroupItem[choices.Length];
        for (var i = 0; i < choices.Length; i++)
        {
            var choice = choices[i] ?? throw new ArgumentException("A connected button choice is missing.", nameof(choices));
            ArgumentException.ThrowIfNullOrWhiteSpace(choice.Value);
            if (!values.Add(choice.Value))
                throw new ArgumentException("Connected button values must be unique.", nameof(choices));
            var value = choice.Value;
            var slot = new UiBinding<bool>(() => string.Equals(selected.Value, value, StringComparison.Ordinal),
                on => { if (on) selected.Value = value; });
            items[i] = new(choice.Label, Checked: slot, Symbol: choice.Symbol, Enabled: choice.Enabled, Weight: choice.Weight)
            {
                Shapes = choice.Shapes,
                MenuContent = choice.MenuContent
            };
        }
        return items;
    }

    public static UiWidget ButtonGroupOverflowButton(string label, UiBinding<bool> expanded,
        bool showLabel = true, Material3Symbol symbol = Material3Symbol.More)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentNullException.ThrowIfNull(expanded);
        return new MaterialPressButton<ActionButtonPresentation<Filled>>(label, () => expanded.Value = !expanded.Value)
        { Content = new(Symbol(symbol), IconOnly: !showLabel) };
    }

    /// <summary>Arranges a single row of actions and exposes hidden trailing items in a popup.</summary>
    public static UiWidget ButtonGroup(string overflowLabel, Material3ButtonGroupItem[] items,
        Material3ButtonGroupOptions? options = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(overflowLabel);
        ArgumentNullException.ThrowIfNull(items);
        options ??= new();
        if (!ValidSurfaceDimension(options.Spacing) || !ValidSurfaceDimension(options.ExpandedRatio) ||
            !IsGroupAlignment(options.VerticalAlignment) || !Enum.IsDefined(options.HorizontalAlignment))
            throw new ArgumentOutOfRangeException(nameof(options));
        if (options.Overflow is { Trigger: not null, Expanded: null })
            throw new ArgumentException("A custom overflow trigger requires a shared expanded binding.", nameof(options));
        var menuOptions = PopupOptions(options.Overflow?.Popup, options.Overflow?.Surface);
        HashSet<UiWidget>? owned = null;
        CheckWidget(options.Overflow?.Trigger);
        foreach (var item in items)
        {
            ArgumentNullException.ThrowIfNull(item);
            ArgumentException.ThrowIfNullOrWhiteSpace(item.Label);
            if (item.MenuLabel is { } menuLabel)
                ArgumentException.ThrowIfNullOrWhiteSpace(menuLabel);
            var hasAction = item.OnClick is not null || item.Checked is not null;
            if (item.OnClick is not null && item.Checked is not null ||
                !hasAction && (item.Content is null || item.MenuContent is null))
                throw new ArgumentException("Provide either an action, a checked binding, or both inline and menu content.", nameof(items));
            if (!ValidSurfaceDimension(item.Weight) || item.CompressionLimit is { } limit && !ValidSurfaceDimension(limit))
                throw new ArgumentOutOfRangeException(nameof(items), "Weights and compression limits must be finite and nonnegative.");
            if (item.VerticalAlignment is { } alignment && !IsGroupAlignment(alignment))
                throw new ArgumentOutOfRangeException(nameof(items), "Vertical alignment must be Start, Center, or End.");
            if (item.Shapes is { } shapes)
            {
                if (!options.Connected || item.Content is not null)
                    throw new ArgumentException("Connected button shapes require a built-in connected group button.", nameof(items));
                shapes.Rest?.Validate();
                shapes.Pressed?.Validate();
                shapes.Checked?.Validate();
            }
            if (item.Symbol is { } symbol)
                _ = Symbol(symbol);
            CheckWidget(item.Content);
            CheckWidget(item.MenuContent);
        }
        return CreateButtonGroup(overflowLabel, items, options, menuOptions);

        void CheckWidget(UiWidget? widget)
        {
            if (widget is not null && !(owned ??= new(ReferenceEqualityComparer.Instance)).Add(widget))
                throw new ArgumentException("The trigger, inline content and menu content require separate widget instances.", nameof(items));
        }
    }

    private static bool IsGroupAlignment(UiCrossAxisAlignment alignment)
        => alignment is UiCrossAxisAlignment.Start or UiCrossAxisAlignment.Center or UiCrossAxisAlignment.End;

    private static UiWidget CreateButtonGroup(string label, Material3ButtonGroupItem[] items, Material3ButtonGroupOptions options,
        UiMenuOptions menuOptions)
    {
        var entries = new ButtonGroupEntry[items.Length];
        var controls = new UiWidget[items.Length + 1];
        var catalog = new UiMenuOption[items.Length];
        var actions = new Action?[items.Length];
        var controlled = options.Overflow?.Expanded is not null;
        for (var i = 0; i < items.Length; i++)
        {
            var item = items[i];
            var source = item.InteractionSource ?? new UiInteractionSource();
            var icon = item.Symbol is { } symbol ? Symbol(symbol) : default;
            var action = item.OnClick ?? (item.Checked is { } state ? () => state.Value = !state.Value : (Action?)null);
            var key = i.ToString(CultureInfo.InvariantCulture);
            var menuLabel = item.MenuLabel ?? item.Label;
            catalog[i] = item.MenuContent is { } content ? UiMenuOption.Embedded(key, menuLabel, content, item.Enabled)
                : DropdownMenuItem(key, menuLabel, item.Enabled, icon);
            actions[i] = action;
            controlled |= item.MenuContent is not null;
            entries[i] = new(item, source, item.CompressionLimit ?? (item.Content is null ? 24 : 0));
            var face = item.Content is null ? new GroupButtonFace(item.Shapes, options.Connected, options.ReducedMotion) : null;
            controls[i] = item.Content ?? (item.Checked is { } selection
                ? new GroupToggle(item.Label, selection, source, face) { Content = new(icon) }
                : new GroupAction(item.Label, action!, source, face) { Content = new(icon) });
        }

        void Invoke(string value) => actions[int.Parse(value, CultureInfo.InvariantCulture)]?.Invoke();
        Action<UiImmediateContext, int> showItems;
        if (controlled)
        {
            var expanded = options.Overflow?.Expanded ?? new UiState<bool>(false).Binding;
            var trigger = options.Overflow?.Trigger ?? ButtonGroupOverflowButton(label, expanded, showLabel: false);
            var popup = new UiAnchoredMenuPopup<DropdownMenuPresentation>(label, trigger, expanded, catalog, Invoke, menuOptions);
            controls[^1] = popup;
            showItems = popup.ShowItemSuffix;
        }
        else
        {
            var indicator = new UiMenu<UiDefaultMenuBehavior, OverflowIndicatorPresentation<Filled>>(label, [], Invoke, menuOptions);
            controls[^1] = indicator;
            showItems = (_, first) =>
            {
                var hidden = catalog.AsSpan(first);
                if (!indicator.Items.SequenceEqual(hidden))
                    indicator.SetItems(hidden);
            };
        }
        return new AdaptiveButtonGroup(controls, entries, showItems, options);
    }

    private sealed record ButtonGroupEntry(Material3ButtonGroupItem Item, UiInteractionSource Source, float CompressionLimit);

    private interface IButtonGroupPressTarget
    {
        UiControlInteraction Interaction { get; }
        GroupButtonFace? Face { get; }
    }

    private sealed class GroupAction : MaterialPressButton<GroupActionPresentation>, IButtonGroupPressTarget
    {
        public UiControlInteraction Interaction { get; }
        public GroupButtonFace? Face { get; }
        internal GroupAction(string label, Action action, UiInteractionSource source, GroupButtonFace? face) : base(label, action)
        {
            Interaction = new(source, RequestFrame);
            Face = face;
        }
        protected override void OnDispose()
        {
            Interaction.Dispose();
            base.OnDispose();
        }
    }

    private sealed class GroupToggle : MaterialPressToggle<UiReleaseButtonBehavior, GroupTogglePresentation>, IButtonGroupPressTarget
    {
        public UiControlInteraction Interaction { get; }
        public GroupButtonFace? Face { get; }
        internal GroupToggle(string label, UiBinding<bool> value, UiInteractionSource source, GroupButtonFace? face) : base(label, value)
        {
            Interaction = new(source, RequestFrame);
            Face = face;
        }
        protected override void OnDispose()
        {
            Interaction.Dispose();
            base.OnDispose();
        }
    }

    private static void PaintGroupButton(UiControlContext context, string text, UiVector2 textSize, UiRect bounds,
        UiButtonInteraction interaction, bool? selected)
    {
        var target = (IButtonGroupPressTarget)context.PaintOwner!;
        var external = target.Interaction.Update(context.Immediate, interaction, context.IsEnabled);
        var face = target.Face?.Sample(context, bounds, interaction.Held || (external & UiInteraction.Press) != 0, selected);
        PaintButton<Filled>(context, text, textSize, bounds, interaction, selected, face, groupToggle: selected.HasValue);
    }

    private readonly struct GroupActionPresentation : IUiButtonPresentation
    {
        public static bool CanRetainMeasurement => true;
        public static UiControlTypographyScope BeginText(UiControlContext context, bool hasText)
            => ActionButtonPresentation<Filled>.BeginText(context, hasText);
        public static UiVector2 Measure(UiControlContext context, UiVector2 textSize, UiVector2 size)
            => ActionButtonPresentation<Filled>.Measure(context, textSize, size);
        public static void Paint(UiControlContext context, string text, UiVector2 textSize, UiRect bounds, UiButtonInteraction interaction)
            => PaintGroupButton(context, text, textSize, bounds, interaction, null);
    }

    private readonly struct GroupTogglePresentation : IUiTogglePresentation
    {
        public static bool CanRetainMeasurement => true;
        public static UiAccessibilityRole AccessibilityRole => ToggleActionPresentation<Filled>.AccessibilityRole;
        public static UiControlTypographyScope BeginText(UiControlContext context, bool hasText)
            => ToggleActionPresentation<Filled>.BeginText(context, hasText);
        public static UiToggleLayout Measure(UiControlContext context, UiVector2 textSize, bool hasLabel)
            => ToggleActionPresentation<Filled>.Measure(context, textSize, hasLabel);
        public static UiToggleLayout Arrange(UiControlContext context, UiToggleLayout layout, UiVector2 size)
            => ToggleActionPresentation<Filled>.Arrange(context, layout, size);
        public static void Paint(UiControlContext context, string text, UiVector2 textSize, UiRect bounds,
            UiToggleLayout layout, UiButtonInteraction interaction, bool? value)
            => PaintGroupButton(context, text, textSize, bounds, interaction, value);
    }

    private sealed class AdaptiveButtonGroup : UiArrangedChildrenWidget
    {
        private readonly ButtonGroupEntry[] _entries;
        private readonly Action<UiImmediateContext, int> _showItems;
        private readonly Material3ButtonGroupOptions _options;
        private readonly float[] _widths;
        private readonly UiVector2[] _sizes;
        private readonly MaterialEffectsSpring[] _presses;
        private int _visibleCount;
        private float _indicatorWidth;
        private bool _moving;

        internal AdaptiveButtonGroup(UiWidget[] children, ButtonGroupEntry[] entries,
            Action<UiImmediateContext, int> showItems, Material3ButtonGroupOptions options) : base(children)
        {
            (_entries, _showItems, _options) = (entries, showItems, options);
            _widths = new float[entries.Length];
            _sizes = new UiVector2[children.Length];
            _presses = new MaterialEffectsSpring[entries.Length];
            if (options.ExpandedRatio > 0)
                foreach (var entry in entries)
                    entry.Source.Changed += RequestFrame;
        }

        protected override bool CanRetainArrangement => _options.ExpandedRatio == 0 || _entries.Length < 2;
        protected override bool ShouldRenderChild(int index) => index == _entries.Length
            ? _indicatorWidth > 0 : index < _visibleCount && _widths[index] > 0;

        protected override UiVector2 ArrangeChildren(UiControlContext context, Span<UiRect> bounds)
        {
            var box = context.LayoutConstraints;
            var spacing = _options.Spacing;
            double gaps = (double)spacing * Math.Max(0, _entries.Length - 1);
            double fixedWidth = gaps, naturalWidth = gaps, weights = 0;
            for (var i = 0; i < _entries.Length; i++)
            {
                var item = _entries[i].Item;
                var size = context.MeasureParentDataChild(Children[i], null, new(0, float.PositiveInfinity, 0, box.MaxHeight));
                _sizes[i] = size;
                _widths[i] = size.X;
                naturalWidth += size.X;
                if (item.Weight == 0)
                    fixedWidth += size.X;
                else
                    weights += item.Weight;
            }
            var available = float.IsFinite(box.MaxWidth) ? box.MaxWidth : UiLayoutDistribution.Finite(naturalWidth);
            if (weights > 0 && float.IsFinite(box.MaxWidth) && fixedWidth < available)
            {
                var unit = (available - fixedWidth) / weights;
                for (var i = 0; i < _widths.Length; i++)
                    if (_entries[i].Item.Weight is > 0 and var weight)
                    {
                        var exact = weight * unit;
                        var extent = (float)exact;
                        // A rounded-up share must not eject a weighted item from a fully allocated row.
                        _widths[i] = extent > exact ? MathF.BitDecrement(extent) : extent;
                    }
            }

            var indicator = context.MeasureParentDataChild(Children[^1], null, new(0, float.PositiveInfinity, 0, box.MaxHeight));
            var occupied = ResolveVisiblePrefix(available, indicator.X, spacing);
            _sizes[^1] = indicator;
            MovePressedWidths(context);

            var height = _visibleCount < _widths.Length ? indicator.Y : 0;
            for (var i = 0; i < _visibleCount; i++)
                if (ShouldRenderChild(i))
                    height = MathF.Max(height, _sizes[i].Y);
            var sizeOfRow = box.Constrain(new(UiLayoutDistribution.Finite(occupied), height));
            var rtl = context.RightToLeft;
            var displayedCount = _visibleCount + (_indicatorWidth > 0 ? 1 : 0);
            var freeWidth = MathF.Max(0, sizeOfRow.X - UiLayoutDistribution.Finite(occupied));
            var (position, gap) = UiLayoutDistribution.Distribute(_options.HorizontalAlignment, freeWidth, displayedCount, spacing);
            bounds.Clear();
            for (var i = 0; i < _visibleCount; i++)
            {
                var width = _widths[i];
                var childHeight = _sizes[i].Y;
                var freeHeight = MathF.Max(0, sizeOfRow.Y - childHeight);
                var alignment = _entries[i].Item.VerticalAlignment ?? _options.VerticalAlignment;
                var top = alignment == UiCrossAxisAlignment.Center ? freeHeight * .5f
                    : alignment == UiCrossAxisAlignment.End ? freeHeight : 0;
                bounds[i] = new(rtl ? sizeOfRow.X - position - width : position, top, width, childHeight);
                position += width + gap;
            }
            if (_indicatorWidth > 0)
            {
                var freeHeight = MathF.Max(0, sizeOfRow.Y - indicator.Y);
                var top = _options.VerticalAlignment == UiCrossAxisAlignment.Center ? freeHeight * .5f
                    : _options.VerticalAlignment == UiCrossAxisAlignment.End ? freeHeight : 0;
                bounds[^1] = new(rtl ? sizeOfRow.X - position - _indicatorWidth : position, top, _indicatorWidth, indicator.Y);
            }
            return sizeOfRow;
        }

        private double ResolveVisiblePrefix(float available, float indicator, float spacing)
        {
            // A button group always moves a trailing suffix into its menu.
            double width = Math.Max(0, _widths.Length - 1) * (double)spacing;
            foreach (var item in _widths)
                width += item;
            _visibleCount = _widths.Length;
            _indicatorWidth = 0;
            if (width <= available)
                return width;

            _indicatorWidth = MathF.Min(indicator, available);
            width = _indicatorWidth;
            _visibleCount = 0;
            foreach (var item in _widths)
            {
                var required = (double)spacing + item;
                if (width + required > available)
                    break;
                width += required;
                _visibleCount++;
            }
            return width;
        }

        private void MovePressedWidths(UiControlContext context)
        {
            _moving = false;
            if (_options.ExpandedRatio == 0 || _entries.Length < 2) return;
            var ui = context.Immediate;
            var reduced = _options.ReducedMotion || ui.HostPrefersReducedMotion || context.Theme.ForcedColors.HasValue;
            var spring = Material3Theme.Spring(context.Theme, Material3SpringRole.FastSpatial);
            var now = ui.GetTime();
            for (var i = 0; i < _entries.Length; i++)
            {
                var canExpand = i < _visibleCount && _visibleCount > 1;
                var held = canExpand && _entries[i].Item.Enabled && (_entries[i].Source.Active & UiInteraction.Press) != 0;
                var progress = _presses[i].Advance(now, held ? 1 : 0, reduced || !canExpand,
                    spring, .001, .02);
                _moving |= !_presses[i].Settled;
                if (progress <= 0) continue;
                var before = i > 0;
                var after = i + 1 < _visibleCount;
                var desired = (double)_widths[i] * _options.ExpandedRatio;
                if (before && after)
                    desired = Math.Min(desired / 2, Math.Min(_entries[i - 1].CompressionLimit, _entries[i + 1].CompressionLimit));
                else
                    desired = Math.Min(desired, _entries[before ? i - 1 : i + 1].CompressionLimit);
                var request = Math.Clamp(progress, 0, 1) * desired;
                var growth = (before ? TakeWidth(i - 1, request) : 0) + (after ? TakeWidth(i + 1, request) : 0);
                _widths[i] += growth;
            }
        }

        private float TakeWidth(int index, double request)
        {
            var width = _widths[index];
            var amount = (float)Math.Min(request, width);
            _widths[index] -= amount;
            return amount;
        }

        protected override void RenderArrangedChildren(UiImmediateContext ui, ReadOnlySpan<UiRect> positions, UiRect root)
        {
            if (_moving)
                ui.RequestFrameAt(ui.GetTime() + UiTransitionOptions.DefaultFrameIntervalSeconds);

            _showItems(ui, _indicatorWidth > 0 ? _visibleCount : _entries.Length);

            for (var i = 0; i < Children.Length; i++)
            {
                if (!ShouldRenderChild(i)) continue;
                var disabled = i < _entries.Length && !_entries[i].Item.Enabled;
                if (disabled) ui.PushItemFlag(UiItemFlags.Disabled, true);
                try
                {
                    var position = positions[i];
                    if (Children[i] is IButtonGroupPressTarget { Face: { } face })
                    {
                        face.AtStart = i == 0;
                        face.AtEnd = i == _visibleCount - 1;
                    }
                    ui.RenderParentDataChild(Children[i], null, position with { X = root.X + position.X, Y = root.Y + position.Y }, root);
                }
                finally { if (disabled) ui.PopItemFlag(); }
            }
        }

        protected override void OnDispose()
        {
            if (_options.ExpandedRatio > 0)
                foreach (var entry in _entries)
                    entry.Source.Changed -= RequestFrame;
            base.OnDispose();
        }
    }
}

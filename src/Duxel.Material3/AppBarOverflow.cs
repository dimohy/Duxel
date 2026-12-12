using Duxel.Core;

namespace Duxel.Material3;

[UiDslOptions]
public readonly record struct Material3AppBarAction(string Value, string Label, Material3Symbol? Symbol = null, bool Enabled = true)
{
    /// <summary>Turns this command into a toggle with state shared by its inline and overflow presentations.</summary>
    [UiDslOptions]
    public UiBinding<bool>? Checked { get; init; }

    /// <summary>Provides a custom icon for the inline button.</summary>
    [UiDslOptions]
    public UiWidget? IconContent { get; init; }

    /// <summary>Owned content that replaces the standard inline button.</summary>
    [UiDslOptions]
    public UiWidget? InlineContent { get; init; }

    /// <summary>Owned interactive content that replaces the standard menu row.</summary>
    [UiDslOptions]
    public UiWidget? MenuContent { get; init; }
}

public static partial class Material
{
    /// <summary>Creates a Material overflow trigger for a standalone list of actions.</summary>
    public static UiWidget AppBarOverflowIndicator(string label, UiMenuOption[] choices, Action<string> onSelect,
        bool enabled = true)
    {
        ArgumentNullException.ThrowIfNull(choices);
        return PlainTooltip(new OverflowIndicator(label, choices, onSelect, enabled), label);
    }

    public static UiWidget AppBarOverflowIndicator(string label, string[] choices, UiBinding<string> selected, bool enabled = true)
    {
        ArgumentNullException.ThrowIfNull(choices);
        ArgumentNullException.ThrowIfNull(selected);
        return AppBarOverflowIndicator(label, Array.ConvertAll(choices, static label => DropdownMenuItem(label, label)),
            value => selected.Value = value, enabled);
    }

    /// <summary>Creates a trigger that toggles a separately controlled app bar menu.</summary>
    public static UiWidget AppBarOverflowIndicator(string label, UiBinding<bool> expanded, Material3IconButtonOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(expanded);
        return PlainTooltip(IconButton(label, Material3Symbol.More, () => expanded.Value = !expanded.Value, options ?? new()), label);
    }

    public static UiWidget AppBarOverflowIndicator(string label, Material3AppBarMenuState state, Material3IconButtonOptions? options = null)
        => AppBarOverflowIndicator(label, (state ?? throw new ArgumentNullException(nameof(state))).Expanded, options);

    /// <summary>Retains as many leading actions as fit and moves the remaining actions into the indicator.</summary>
    public static UiWidget AppBarRow(string label, Material3AppBarAction[] actions, Action<string> onSelect,
        int maxItemCount = int.MaxValue, float width = 320)
        => ConstrainOverflow<UiHorizontalAxis>(label, actions, onSelect, maxItemCount, width);

    public static UiWidget AppBarRow(string label, string[] actions, UiBinding<string> selected,
        int maxItemCount = int.MaxValue, float width = 320)
    {
        ArgumentNullException.ThrowIfNull(selected);
        return AppBarRow(label, ConvertBarActions(actions), value => selected.Value = value, maxItemCount, width);
    }

    public static UiWidget AppBarColumn(string label, Material3AppBarAction[] actions, Action<string> onSelect,
        int maxItemCount = int.MaxValue, float height = 240)
        => ConstrainOverflow<UiVerticalAxis>(label, actions, onSelect, maxItemCount, height);

    public static UiWidget AppBarColumn(string label, string[] actions, UiBinding<string> selected,
        int maxItemCount = int.MaxValue, float height = 240)
    {
        ArgumentNullException.ThrowIfNull(selected);
        return AppBarColumn(label, ConvertBarActions(actions), value => selected.Value = value, maxItemCount, height);
    }

    public static UiWidget AppBarRow(string label, UiBinding<string> selected, Material3AppBarAction[] commands,
        int maxItemCount = int.MaxValue, float? width = null)
    {
        ArgumentNullException.ThrowIfNull(selected);
        return ConstrainOverflow<UiHorizontalAxis>(label, commands, value => selected.Value = value, maxItemCount, width);
    }

    public static UiWidget AppBarColumn(string label, UiBinding<string> selected, Material3AppBarAction[] commands,
        int maxItemCount = int.MaxValue, float? height = null)
    {
        ArgumentNullException.ThrowIfNull(selected);
        return ConstrainOverflow<UiVerticalAxis>(label, commands, value => selected.Value = value, maxItemCount, height);
    }

    public static UiWidget AppBarRow(Material3AppBarOverflowOptions overflow, string label,
        Material3AppBarAction[] actions, Action<string> onSelect, int maxItemCount = int.MaxValue, float? width = null)
        => ConstrainOverflow<UiHorizontalAxis>(label, actions, onSelect, maxItemCount, width,
            overflow ?? throw new ArgumentNullException(nameof(overflow)));

    public static UiWidget AppBarColumn(Material3AppBarOverflowOptions overflow, string label,
        Material3AppBarAction[] actions, Action<string> onSelect, int maxItemCount = int.MaxValue, float? height = null)
        => ConstrainOverflow<UiVerticalAxis>(label, actions, onSelect, maxItemCount, height,
            overflow ?? throw new ArgumentNullException(nameof(overflow)));

    public static UiWidget AppBarRow(Material3AppBarOverflowOptions overflow, string label,
        UiBinding<string> selected, Material3AppBarAction[] commands, int maxItemCount = int.MaxValue, float? width = null)
    {
        ArgumentNullException.ThrowIfNull(selected);
        return AppBarRow(overflow, label, commands, value => selected.Value = value, maxItemCount, width);
    }

    public static UiWidget AppBarColumn(Material3AppBarOverflowOptions overflow, string label,
        UiBinding<string> selected, Material3AppBarAction[] commands, int maxItemCount = int.MaxValue, float? height = null)
    {
        ArgumentNullException.ThrowIfNull(selected);
        return AppBarColumn(overflow, label, commands, value => selected.Value = value, maxItemCount, height);
    }

    private static Material3AppBarAction[] ConvertBarActions(string[] actions)
    {
        ArgumentNullException.ThrowIfNull(actions);
        return Array.ConvertAll(actions, static label => new Material3AppBarAction(label, label));
    }

    private static UiWidget ConstrainOverflow<TAxis>(string label, Material3AppBarAction[] actions, Action<string> onSelect,
        int maxItemCount, float? extent, Material3AppBarOverflowOptions? overflow = null) where TAxis : IUiLayoutAxis
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentNullException.ThrowIfNull(actions);
        ArgumentNullException.ThrowIfNull(onSelect);
        if (extent is { } length && (!float.IsFinite(length) || length <= 0))
            throw new ArgumentOutOfRangeException(nameof(extent));
        if (maxItemCount < 0)
            throw new ArgumentOutOfRangeException(nameof(maxItemCount));

        overflow?.State?.ValidateAvailable();
        var expanded = overflow?.State?.Expanded ?? overflow?.Expanded;
        if (overflow is { State: not null, Expanded: not null } ||
            overflow is { Trigger: not null } && (expanded is null || overflow.Indicator is not null))
            throw new ArgumentException("Use one open state and give a custom trigger that same state.", nameof(overflow));
        var popupOptions = overflow is null ? null : (UiMenuOptions?)PopupOptions(overflow.Popup, overflow.Surface, anchored: true);

        var values = new HashSet<string>(StringComparer.Ordinal);
        HashSet<UiWidget>? slots = null;
        CheckSlot(overflow?.Trigger);
        CheckSlot(overflow?.Indicator?.Content);
        foreach (var action in actions)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(action.Label);
            if (string.IsNullOrWhiteSpace(action.Value) || !values.Add(action.Value))
                throw new ArgumentException("App bar commands require distinct nonempty values.", nameof(actions));
            if (action.InlineContent is not null && (action.Symbol is not null || action.IconContent is not null))
                throw new ArgumentException("Use either a custom inline widget or an icon for each command.", nameof(actions));
            CheckSlot(action.IconContent);
            CheckSlot(action.InlineContent);
            CheckSlot(action.MenuContent);
        }

        var options = new UiMenuOption[actions.Length];
        var children = new UiWidget[actions.Length + 1];
        Dictionary<string, UiBinding<bool>>? toggles = null;
        var controlled = overflow is not null;
        for (var i = 0; i < actions.Length; i++)
        {
            var action = actions[i];
            var icon = action.Symbol is { } symbol ? Symbol(symbol) : default;
            options[i] = action.MenuContent is { } menuContent
                ? UiMenuOption.Embedded(action.Value, action.Label, menuContent, action.Enabled)
                : DropdownMenuItem(action.Value, action.Label, action.Enabled);
            controlled |= action.MenuContent is not null;
            var buttonOptions = new Material3IconButtonOptions { Enabled = action.Enabled, Content = action.IconContent };
            if (action.Checked is { } state)
            {
                var selected = new UiBinding<bool>(() => state.Value, value =>
                {
                    state.Value = value;
                    onSelect(action.Value);
                });
                (toggles ??= new(StringComparer.Ordinal)).Add(action.Value, selected);
                if (action.InlineContent is null)
                {
                    children[i] = PlainTooltip(CreateIconToggle(action.Label, icon, selected, buttonOptions, IconButtonStyle.Standard),
                        action.Label);
                    continue;
                }
            }

            if (action.InlineContent is { } inline)
                children[i] = action.Enabled ? inline : new DisabledAppBarSlot(inline);
            else if (!icon.IsEmpty || action.IconContent is not null)
                children[i] = PlainTooltip(CreateIconAction(action.Label, icon, () => onSelect(action.Value), buttonOptions,
                    IconButtonStyle.Standard), action.Label);
            else
                children[i] = new BarActionButton(action.Label, () => onSelect(action.Value), action.Enabled);
        }

        void Invoke(string value)
        {
            if (toggles is not null && toggles.TryGetValue(value, out var toggle))
                toggle.Value = !toggle.Value;
            else
                onSelect(value);
        }

        Action<UiImmediateContext, int> showItems;
        if (controlled)
        {
            expanded ??= new UiState<bool>(false).Binding;
            var trigger = overflow?.Trigger ?? AppBarOverflowIndicator(label, expanded, overflow?.Indicator);
            var menuOptions = popupOptions ?? PopupOptions(null, null, anchored: true);
            var popup = new UiAnchoredMenuPopup<DropdownMenuPresentation>(label, trigger, expanded, options, Invoke,
                menuOptions with { AllowMenusWithOnlyDisabledItems = true });
            children[^1] = popup;
            showItems = popup.ShowItemSuffix;
        }
        else
        {
            var indicator = new OverflowIndicator(label, options, Invoke, enabled: true);
            children[^1] = PlainTooltip(indicator, label);
            var published = 0;
            showItems = (_, first) =>
            {
                if (published == first)
                    return;
                indicator.SetItems(options.AsSpan(first));
                published = first;
            };
        }
        var bar = new AppBarOverflow<TAxis>(children, showItems, maxItemCount, overflow?.State);
        return extent is null ? bar : TAxis.Horizontal ? Dux.SizedBox(bar, width: extent) : Dux.SizedBox(bar, height: extent);

        void CheckSlot(UiWidget? widget)
        {
            if (widget is not null && !(slots ??= new(ReferenceEqualityComparer.Instance)).Add(widget))
                throw new ArgumentException("App bar content slots require separate widget instances.", nameof(actions));
        }
    }

    private sealed class DisabledAppBarSlot(UiWidget child)
        : UiContainerBox<UiBoxContainerLayout, UiPlainContainerPresentation>(child)
    {
        protected override void RenderControl(UiImmediateContext ui)
        {
            ui.BeginDisabled(true);
            try { base.RenderControl(ui); }
            finally { ui.EndDisabled(); }
        }
    }

    private sealed class AppBarOverflow<TAxis> : UiArrangedChildrenWidget where TAxis : IUiLayoutAxis
    {
        private readonly Action<UiImmediateContext, int> _showItems;
        private readonly int _maxItemCount;
        private readonly Material3AppBarMenuState? _state;
        private int _visibleCount;
        private bool _showIndicator;
        private int ItemCount => Children.Length - 1;

        internal AppBarOverflow(UiWidget[] children, Action<UiImmediateContext, int> showItems, int maxItemCount,
            Material3AppBarMenuState? state) : base(children)
        {
            _showItems = showItems;
            _maxItemCount = maxItemCount;
            _state = state;
            _state?.Attach(RequestFrame);
        }

        protected override bool ShouldRenderChild(int index) => index < _visibleCount ||
            (index == ItemCount && _showIndicator);

        protected override UiVector2 ArrangeChildren(UiControlContext context, Span<UiRect> bounds)
        {
            var horizontal = TAxis.Horizontal;
            var limits = context.LayoutConstraints;
            var loose = new UiBoxConstraints(0, limits.MaxWidth, 0, limits.MaxHeight);
            var main = horizontal ? limits.MaxWidth : limits.MaxHeight;
            var reserve = ItemCount == 0 ? default : context.MeasureConstrained(Children[^1], loose);
            var overflowMain = horizontal ? reserve.X : reserve.Y;
            var inlineLimit = ItemCount <= _maxItemCount ? ItemCount : Math.Max(0, _maxItemCount - 1);

            bounds.Clear();
            _visibleCount = 0;
            double used = 0;
            var cross = 0f;
            for (var i = 0; i < inlineLimit; i++)
            {
                var child = context.MeasureConstrained(Children[i], loose);
                var extent = horizontal ? child.X : child.Y;
                var trailingSpace = i == ItemCount - 1 ? 0 : overflowMain;
                if (used + extent + trailingSpace > main)
                    break;

                bounds[i] = horizontal ? new((float)used, 0, child.X, child.Y) : new(0, (float)used, child.X, child.Y);
                used += extent;
                cross = MathF.Max(cross, horizontal ? child.Y : child.X);
                _visibleCount++;
            }

            _showIndicator = _visibleCount < ItemCount && reserve.X > 0 && reserve.Y > 0;
            if (_showIndicator)
            {
                bounds[^1] = horizontal ? new((float)used, 0, reserve.X, reserve.Y) : new(0, (float)used, reserve.X, reserve.Y);
                used += overflowMain;
                cross = MathF.Max(cross, horizontal ? reserve.Y : reserve.X);
            }

            var size = limits.Constrain(horizontal ? new((float)used, cross) : new(cross, (float)used));
            if (context.RightToLeft)
            {
                for (var i = 0; i < _visibleCount; i++)
                    bounds[i] = bounds[i] with { X = size.X - bounds[i].X - bounds[i].Width };
                if (_showIndicator)
                    bounds[^1] = bounds[^1] with { X = size.X - bounds[^1].X - bounds[^1].Width };
            }
            return size;
        }

        protected override void RenderArrangedChildren(UiImmediateContext ui, ReadOnlySpan<UiRect> positions, UiRect root)
        {
            _showItems(ui, _showIndicator ? _visibleCount : ItemCount);
            base.RenderArrangedChildren(ui, positions, root);
        }

        private protected override void ReleaseOwnedResources()
        {
            _state?.Detach();
            base.ReleaseOwnedResources();
        }
    }

    private sealed class BarActionButton(string label, Action onClick, bool enabled)
        : MaterialPressButton<ActionButtonPresentation<TextOnly>>(label, onClick)
    {
        protected override void RenderControl(UiImmediateContext ui)
        {
            if (!enabled) ui.PushItemFlag(UiItemFlags.Disabled, true);
            try { base.RenderControl(ui); }
            finally { if (!enabled) ui.PopItemFlag(); }
        }
    }

    private sealed class OverflowIndicator(string label, ReadOnlySpan<UiMenuOption> items, Action<string> onSelect, bool enabled)
        : UiMenu<OverflowIndicatorPresentation<TextOnly>>(label, items, onSelect,
            DropdownMenuPresentation.DefaultOptions with { AllowMenusWithOnlyDisabledItems = true })
    {
        protected override void RenderControl(UiImmediateContext ui)
        {
            if (!enabled) ui.PushItemFlag(UiItemFlags.Disabled, true);
            try { base.RenderControl(ui); }
            finally { if (!enabled) ui.PopItemFlag(); }
        }
    }

    private readonly struct OverflowIndicatorPresentation<TStyle> : IUiMenuPresentation where TStyle : IActionButtonStyle
    {
        public static bool CanRetainTriggerMeasurement => true;
        public static UiMenuOptions DefaultOptions => DropdownMenuPresentation.DefaultOptions;
        public static UiVector2 MeasureTrigger(UiControlContext context, string label) => new(48, 48);
        public static void PaintTrigger(UiControlContext context, string label, UiRect bounds, UiButtonInteraction interaction)
        {
            var theme = context.Theme;
            var palette = Material3Theme.Colors(theme);
            var (fill, foreground, _) = TStyle.Resolve(palette);
            var ink = context.IsEnabled ? theme.ForcedColors?.CanvasText ??
                (TStyle.HasFill ? foreground : palette.OnSurfaceVariant ?? palette.OnSurface)
                : theme.ForcedColors?.GrayText ?? Material3Theme.WithOpacity(palette.OnSurface, .38f);
            var size = MathF.Min(40, MathF.Min(bounds.Width, bounds.Height));
            var x = bounds.X + (bounds.Width - size) / 2;
            var y = bounds.Y + (bounds.Height - size) / 2;
            var face = new UiRect(x, y, size, size);
            var opacity = interaction.Held ? .1f : interaction.Hovered || interaction.Expanded ? .08f : 0;
            if (TStyle.HasFill || context.IsEnabled && opacity > 0)
            {
                if (TStyle.HasFill)
                    fill = theme.ForcedColors?.ButtonFace ?? (context.IsEnabled ? Material3Theme.Blend(fill, ink, opacity)
                        : Material3Theme.WithOpacity(palette.OnSurface, .12f));
                else
                    fill = Material3Theme.WithOpacity(ink, opacity);
                context.Frame(face, fill, default, size / 2, 0);
            }
            var icon = MathF.Min(size, 24);
            MoreMark.Paint(context, new(x + (size - icon) / 2, y + (size - icon) / 2, icon, icon), ink, interaction);
            if (interaction.FocusVisible)
                context.FocusOutline(face, size / 2);
        }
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

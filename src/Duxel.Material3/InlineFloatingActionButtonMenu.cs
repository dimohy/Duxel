using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Places a floating action menu in the layout, with its trigger below the actions.</summary>
[UiDslOptions]
public sealed record Material3FabMenuLayoutOptions(
    UiCrossAxisAlignment HorizontalAlignment = UiCrossAxisAlignment.End, bool ReducedMotion = false);

/// <summary>A FAB action with an accessible name, optional text and icon widgets, and colors.</summary>
[UiDslOptions]
public sealed record Material3FabMenuEntry(string Value, string Label, UiWidget? Text = null, UiWidget? Icon = null,
    UiColor? ContainerColor = null, UiColor? ContentColor = null, bool Enabled = true);

public static partial class Material
{
    private static UiMenuTextStyles FabMenuTypography(in UiTheme theme) => new(
        static context => context.BeginTypography<UiMediumTypeface, TitleMediumScale>(), null, null)
    {
        SlotLabel = ToTextDefaults(theme, Material3TextStyle.TitleMedium),
        LeadingIconSize = 24,
        LeadingIconSpacing = 8
    };

    /// <summary>Creates an inline floating action menu with staggered Material motion.</summary>
    public static UiWidget FloatingActionButtonMenu(string label, UiBinding<bool> expanded, UiMenuOption[] items,
        Action<string> onSelect, UiWidget? button, Material3FabMenuLayoutOptions layout)
        => CreateInlineFabMenu(label, expanded, items, onSelect, button, layout, null);

    /// <summary>Creates an inline FAB menu with individually composed action contents.</summary>
    public static UiWidget FloatingActionButtonMenu(string label, UiBinding<bool> expanded,
        Material3FabMenuEntry[] entries, Action<string> onSelect, Material3FabMenuLayoutOptions layout, UiWidget? button = null)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var items = Array.ConvertAll(entries, static entry =>
        {
            ArgumentNullException.ThrowIfNull(entry);
            return new UiMenuOption(entry.Value, entry.Label, entry.Enabled)
            {
                Slots = entry.Text is null && entry.Icon is null ? null : new(Label: entry.Text, Leading: entry.Icon)
            };
        });
        return CreateInlineFabMenu(label, expanded, items, onSelect, button, layout, entries);
    }

    public static UiWidget FloatingActionButtonMenu(string label, UiBinding<bool> expanded,
        Material3FabMenuEntry[] entries, UiBinding<string> selected, Material3FabMenuLayoutOptions layout)
    {
        ArgumentNullException.ThrowIfNull(selected);
        return FloatingActionButtonMenu(label, expanded, entries, choice => selected.Value = choice, layout);
    }

    private static UiWidget CreateInlineFabMenu(string label, UiBinding<bool> expanded, UiMenuOption[] items,
        Action<string> onSelect, UiWidget? button, Material3FabMenuLayoutOptions layout, Material3FabMenuEntry[]? entries)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentNullException.ThrowIfNull(expanded);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(onSelect);
        ArgumentNullException.ThrowIfNull(layout);
        ValidateInlineFabAlignment(layout.HorizontalAlignment);
        if (items.Length == 0)
            throw new ArgumentException("A floating action menu requires at least one item.", nameof(items));
        foreach (var item in items)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(item.Label);
            ArgumentException.ThrowIfNullOrWhiteSpace(item.Value);
            if (item.IsSeparator || item.Content is not null || item.Checked is not null ||
                item.RadioGroup is not null || item.Slots?.SelectedLeading is not null || !item.Children.IsEmpty)
                throw new ArgumentException("An inline floating action menu accepts standalone actions.", nameof(items));
            if (button is not null && item.Slots is { } slots &&
                (ReferenceEquals(button, slots.Label) || ReferenceEquals(button, slots.Leading) ||
                 ReferenceEquals(button, slots.Supporting) || ReferenceEquals(button, slots.Trailing)))
                throw new ArgumentException("The FAB trigger cannot also be an action's content widget.", nameof(button));
        }

        var actions = new InlineFabAction[items.Length];
        for (var i = 0; i < actions.Length; i++)
        {
            var item = items[i];
            var entry = entries?[i];
            actions[i] = new(item, () =>
            {
                expanded.Value = false;
                onSelect(item.Value);
            }, layout.HorizontalAlignment, layout.ReducedMotion, entry?.ContainerColor, entry?.ContentColor);
        }
        var list = new InlineFabActions(actions, expanded, layout);
        if (button is not null)
            list.ValidateOwnedChild("trigger", button);
        UiMenuContentOwnership.Update(list, items, null, out _);
        return new InlineFabMenu(button ?? ToggleFloatingActionButton(label, expanded,
                new Material3ToggleFabOptions { UseAnimatedTarget = true }, reducedMotion: layout.ReducedMotion),
            list, new UiScrollView(list), expanded, layout.HorizontalAlignment);
    }

    public static UiWidget FloatingActionButtonMenu(string label, UiBinding<bool> expanded, string[] choices,
        UiBinding<string> selected, Material3FabMenuLayoutOptions layout)
    {
        ArgumentNullException.ThrowIfNull(choices);
        ArgumentNullException.ThrowIfNull(selected);
        return FloatingActionButtonMenu(label, expanded,
            Array.ConvertAll(choices, static choice => FloatingActionButtonMenuItem(choice, choice)),
            choice => selected.Value = choice, button: null, layout);
    }

    private static void ValidateInlineFabAlignment(UiCrossAxisAlignment alignment)
    {
        if (alignment is not (UiCrossAxisAlignment.Start or UiCrossAxisAlignment.Center or UiCrossAxisAlignment.End))
            throw new ArgumentOutOfRangeException(nameof(alignment));
    }

    private static float AlignInlineFab(float space, UiCrossAxisAlignment alignment, bool rtl) => alignment switch
    {
        UiCrossAxisAlignment.Center => space * .5f,
        UiCrossAxisAlignment.Start => rtl ? space : 0,
        _ => rtl ? 0 : space
    };

    private sealed class InlineFabMenu(UiWidget button, InlineFabActions actions, UiScrollView scroll,
        UiBinding<bool> expanded, UiCrossAxisAlignment alignment) : UiArrangedChildrenWidget([button, scroll])
    {
        private const float Inset = 16, ButtonGap = 8;
        private string? _focusedAction;
        private bool _listVisible;

        protected override UiVector2 ArrangeChildren(UiControlContext context, Span<UiRect> bounds)
        {
            var box = context.LayoutConstraints;
            var width = MathF.Max(0, box.MaxWidth - Inset * 2);
            var height = MathF.Max(0, box.MaxHeight - Inset);
            var trigger = context.MeasureConstrained(button, new(0, width, 0, height));
            actions.Prepare(context);
            var space = MathF.Max(0, height - trigger.Y - ButtonGap);
            var list = default(UiVector2);
            if (actions.Visible && space > 0)
            {
                actions.SetContentWidthLimit(width);
                var natural = context.MeasureConstrained(actions, new(0, width, 0, float.PositiveInfinity));
                var gutter = natural.Y > space ? context.ScrollViewScrollbarThickness : 0;
                var contentWidth = MathF.Max(0, width - gutter);
                if (natural.X > contentWidth)
                {
                    // Keep a complete line layout inside the viewport when its scrollbar needs space.
                    actions.SetContentWidthLimit(contentWidth);
                    natural = context.MeasureConstrained(actions, new(0, contentWidth, 0, float.PositiveInfinity));
                }
                var viewportWidth = MathF.Min(width, natural.X + gutter);
                list = context.MeasureConstrained(scroll, new(0, viewportWidth, 0, MathF.Min(natural.Y, space)));
            }
            var size = box.Constrain(new(MathF.Max(trigger.X, list.X) + Inset * 2,
                trigger.Y + Inset + (list.Y > 0 ? list.Y + ButtonGap : 0)));
            var innerWidth = MathF.Max(0, size.X - Inset * 2);
            var triggerY = MathF.Max(0, size.Y - Inset - trigger.Y);
            bounds[0] = new(Inset + AlignInlineFab(innerWidth - trigger.X, alignment, context.RightToLeft),
                triggerY, trigger.X, trigger.Y);
            bounds[1] = new(Inset + AlignInlineFab(innerWidth - list.X, alignment, context.RightToLeft),
                MathF.Max(0, triggerY - ButtonGap - list.Y), list.X, list.Y);
            return size;
        }

        protected override void RenderArrangedChildren(UiImmediateContext ui, ReadOnlySpan<UiRect> positions, UiRect root)
        {
            var trigger = ui.LayoutFocusCheckpoint;
            ui.RenderLayoutChild(button, Offset(positions[0]), root);
            var firstAction = ui.LayoutFocusCheckpoint;
            var list = Offset(positions[1]);
            var visible = list is { Width: > 0, Height: > 0 };
            if (visible)
            {
                if (expanded.Value)
                {
                    if (!_listVisible && actions.NaturalHeight > list.Height)
                        scroll.Offset = new(0, actions.NaturalHeight);
                    ui.RenderLayoutChild(scroll, list, root);
                }
                else
                    ui.RenderLayoutDecoration(scroll, list, clipOverflow: true);
            }
            _listVisible = visible;
            if (expanded.Value && ui.TryTakeFocusedLayoutEscape(trigger))
                expanded.Value = false;
            else if (expanded.Value && trigger < firstAction && ui.IsLayoutFocusStopFocused(trigger) &&
                ui.GetKeyModifiers() == KeyModifiers.None && ui.IsKeyPressed(UiKey.DownArrow, repeat: false))
                ui.TryFocusLayoutStop(firstAction);

            var actionsFocused = ui.HasLayoutFocusFrom(firstAction);
            if (!expanded.Value && (actionsFocused || _focusedAction is not null &&
                _focusedAction == ui.FocusedLayoutControl) && trigger < firstAction)
                ui.TryFocusLayoutStop(trigger);
            _focusedAction = expanded.Value && actionsFocused ? ui.FocusedLayoutControl : null;
            if (actions.NeedsFrame)
                ui.RequestFrameAt(ui.GetTime() + 1d / 60);

            UiRect Offset(UiRect local) => local with { X = root.X + local.X, Y = root.Y + local.Y };
        }
    }

    private sealed class InlineFabActions(InlineFabAction[] items, UiBinding<bool> expanded, Material3FabMenuLayoutOptions options)
        : UiArrangedChildrenWidget(items)
    {
        private const float Gap = 4;
        private MaterialEffectsSpring _count;
        private WeakReference<UiImmediateContext>? _context;
        private int _frame;
        private bool _preparedOpen, _preparedSnap, _animating;
        private Material3MotionScheme? _preparedScheme;
        private float _contentWidthLimit = float.PositiveInfinity;
        internal bool Visible { get; private set; }
        internal bool NeedsFrame => _animating || expanded.Value != _preparedOpen;
        internal float NaturalHeight { get; private set; }
        protected override bool CanRetainArrangement => !_animating;

        internal void SetContentWidthLimit(float width)
        {
            if (_contentWidthLimit == width)
                return;
            _contentWidthLimit = width;
            DiscardPreparedArrangement();
        }

        internal void Prepare(UiControlContext context)
        {
            var open = expanded.Value;
            var ui = context.Immediate;
            var sameContext = _context is { } reference && reference.TryGetTarget(out var previous) && ReferenceEquals(previous, ui);
            if (sameContext && _frame == context.LayoutFrame)
                return;
            _frame = context.LayoutFrame;
            var snap = options.ReducedMotion || ui.HostPrefersReducedMotion || context.Theme.ForcedColors.HasValue;
            var scheme = Material3Theme.MotionScheme(context.Theme);
            if (sameContext && !_animating && open == _preparedOpen && snap == _preparedSnap && scheme == _preparedScheme)
                return;
            (_context ??= new(ui)).SetTarget(ui);
            (_preparedOpen, _preparedSnap, _preparedScheme) = (open, snap, scheme);
            var now = context.TimeSeconds;
            var immediate = snap || !sameContext;
            var count = _count.Advance(now, open ? items.Length : 0, immediate,
                Material3Theme.Spring(context.Theme, Material3SpringRole.SlowEffects), .01, .2);
            var visibleCount = Math.Clamp((int)MathF.Round(count), 0, items.Length);
            _animating = !_count.Settled;
            Visible = false;
            var spatial = Material3Theme.Spring(context.Theme, Material3SpringRole.FastSpatial);
            var effects = Material3Theme.Spring(context.Theme, Material3SpringRole.FastEffects);
            for (var index = 0; index < items.Length; index++)
            {
                var item = items[index];
                item.Advance(now, index >= items.Length - visibleCount, immediate, spatial, effects);
                _animating |= item.Animating;
                Visible |= item.Visible;
            }
        }

        protected override void PrepareChildren(UiControlContext context) => Prepare(context);

        protected override UiVector2 ArrangeChildren(UiControlContext context, Span<UiRect> bounds)
        {
            var constraints = context.LayoutConstraints;
            var width = 0f;
            var y = 0f;
            for (var index = 0; index < items.Length; index++)
            {
                var size = context.MeasureConstrained(items[index], new(0, _contentWidthLimit, 0, float.PositiveInfinity));
                bounds[index] = new(0, y, size.X, size.Y);
                width = MathF.Max(width, items[index].VisibleWidth(size.X));
                y += size.Y + Gap;
            }
            NaturalHeight = y - Gap;
            var result = constraints.Constrain(new(width, NaturalHeight));
            for (var index = 0; index < items.Length; index++)
                bounds[index] = bounds[index] with { X = AlignInlineFab(result.X - bounds[index].Width,
                    options.HorizontalAlignment, context.RightToLeft) };
            return result;
        }

        protected override bool ShouldRenderChild(int index) => items[index].Visible;
    }

    private sealed class InlineFabAction(UiMenuOption option, Action select, UiCrossAxisAlignment alignment, bool reducedMotion,
        UiColor? containerColor, UiColor? contentColor) : UiControlWidget
    {
        private const float Inset = 24, ItemHeight = 56;
        private readonly UiMenuItemContent _content = new(option.Label, null, false)
        {
            Icon = option.Icon, HasIcons = !option.Icon.IsEmpty,
            SubText = option.SubText, SecondaryContent = option.SecondaryContent, Slots = option.Slots
        };
        private UiPaintGroup? _fadePaint;
        private MaterialRipple? _ripple;
        private MaterialEffectsSpring _width, _opacity;
        private float _widthFactor, _alpha;
        internal bool Visible => _alpha > 0 && _widthFactor > 0;
        internal bool Animating => !_width.Settled || !_opacity.Settled;
        internal float VisibleWidth(float naturalWidth) => naturalWidth * _widthFactor;
        protected override bool CanRetainMeasurement => _content.Slots is null;

        internal void Advance(double now, bool visible, bool snap, Material3SpringSpec spatial, Material3SpringSpec effects)
        {
            var target = visible ? 1f : 0f;
            _widthFactor = Math.Clamp(_width.Advance(now, target, snap, spatial, .001, .02), 0, 1);
            _alpha = Math.Clamp(_opacity.Advance(now, target, snap, effects, .001, .02), 0, 1);
            if (_alpha is 0 or 1 && _fadePaint is { } retired)
            {
                retired.Dispose();
                _fadePaint = null;
            }
        }

        protected override UiVector2 MeasureContent(UiControlContext context)
        {
            var box = context.LayoutConstraints;
            var typography = FabMenuTypography(context.Theme);
            var width = Math.Clamp(UiMenuContentLayout.Measure(context, _content, Inset, typography), box.MinWidth, box.MaxWidth);
            width = MathF.Min(box.MaxWidth, MathF.Max(ItemHeight, width));
            var height = UiMenuContentLayout.MeasureHeight(context, _content, width, MenuOptions(context),
                Inset, Inset, true, typography, _content.Slots is null ? 12 : 0);
            return box.Constrain(new(width, height));
        }

        protected override void RenderControl(UiImmediateContext ui)
        {
            var context = new UiControlContext(ui);
            var size = context.AllocatedLayoutSize;
            var position = ui.AllocateLayoutBox(size);
            var width = VisibleWidth(size.X);
            var textBounds = new UiRect(position.X, position.Y, size.X, size.Y);
            var bounds = textBounds with { X = position.X + AlignInlineFab(size.X - width, alignment, context.RightToLeft), Width = width };
            if (!option.Enabled)
                ui.PushItemFlag(UiItemFlags.Disabled, true);
            try
            {
                var interaction = ui.ProcessPlacedButton<UiReleaseButtonBehavior>(context, PrimaryInputId(option.Label), bounds,
                    out var id);
                ui.PublishPlacedButton<UiReleaseButtonBehavior>(id, option.Label, bounds, option.SubText);
                if (ui.IsPresentationPass)
                {
                    if (_alpha < 1)
                        ui.PaintInteractiveContent(_fadePaint ??= new(), bounds, _alpha,
                            (Owner: this, Context: context, Bounds: bounds, TextBounds: textBounds, Interaction: interaction),
                            static args => args.Owner.Paint(args.Context, args.Bounds, args.TextBounds, args.Interaction));
                    else
                        Paint(context, bounds, textBounds, interaction);
                }
                if (interaction.Activated)
                    select();
            }
            finally
            {
                if (!option.Enabled)
                    ui.PopItemFlag();
                ui.FinishLayoutBox(position, size);
            }
        }

        private static UiMenuOptions MenuOptions(UiControlContext context) => new(ItemHeight: ItemHeight, RightToLeft: context.RightToLeft);

        private void Paint(UiControlContext context, UiRect bounds, UiRect textBounds, UiButtonInteraction interaction)
        {
            var theme = context.Theme;
            var colors = Material3Theme.Colors(theme);
            var fill = containerColor ?? colors.PrimaryContainer;
            var ink = context.IsEnabled
                ? contentColor ?? (containerColor.HasValue ? SurfaceContentColor(colors, fill, context.TextDefaults.Color ?? theme.Text)
                    : colors.OnPrimaryContainer)
                : Material3Theme.WithOpacity(colors.OnSurface, .38f);
            var border = 0f;
            if (theme.ForcedColors is { } forced)
            {
                fill = interaction.Hovered ? forced.Highlight : forced.ButtonFace;
                ink = !context.IsEnabled ? forced.GrayText : interaction.Hovered ? forced.HighlightText : forced.ButtonText;
                border = 1;
            }
            var radius = MathF.Min(bounds.Width, bounds.Height) * .5f;
            var shape = new UiRoundedSurfaceStyle(fill, ink, radius, default, default, RoundBottomCorners: true,
                BorderColor: ink, BorderWidth: border);
            shape.Paint(context, bounds);
            PaintShapedButtonFeedback(ref _ripple, context with { ReducedToggleMotion = reducedMotion }, bounds,
                shape, ink, interaction, UiInteraction.None, useFocusRing: false);
            using var clip = context.Clip(bounds);
            using var rounded = shape.ClipContents(context, bounds);
            UiMenuContentLayout.Paint(context, _content, textBounds, interaction, MenuOptions(context), ink, ink, ink, ink,
                Inset, Inset, true, ink, FabMenuTypography(context.Theme), default);
        }

        protected override void OnDispose() => _fadePaint?.Dispose();
    }
}

using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Appearance and interaction options for an individual Material tab.</summary>
[UiDslOptions]
public sealed record Material3TabOptions(bool Enabled = true, bool ReducedMotion = false, bool IconOnly = false,
    UiColor? SelectedContentColor = null, UiColor? UnselectedContentColor = null, UiInteractionSource? InteractionSource = null);

public static partial class Material
{
    private const float TabTextPadding = 16;
    private const float TabIconGap = 8;
    private const float TabIconSize = 24;
    private const float SmallTabHeight = 48;
    private const float StackedTabHeight = 72;
    private static UiTextDefaults TabTextDefaults(in UiTheme theme) => ToTextDefaults(theme, Material3TextStyle.TitleSmall);

    /// <summary>Renders a tab whose selection and activation are controlled by the caller.</summary>
    public static UiWidget Tab(string label, UiBinding<bool> selected, Action onClick, Material3TabOptions? options = null,
        Material3Symbol? symbol = null, UiWidget? textContent = null, UiWidget? iconContent = null, UiWidget? content = null)
        => StandaloneTab(label, selected, onClick, options ?? new(), symbol, textContent, iconContent, content, leading: false);

    /// <summary>Renders a controlled tab with its icon before its visible label.</summary>
    public static UiWidget LeadingIconTab(string label, UiBinding<bool> selected, Action onClick, Material3TabOptions? options = null,
        Material3Symbol? symbol = null, UiWidget? textContent = null, UiWidget? iconContent = null)
        => StandaloneTab(label, selected, onClick, options ?? new(), symbol, textContent, iconContent, null, leading: true);

    private static UiWidget StandaloneTab(string label, UiBinding<bool> selected, Action onClick, Material3TabOptions options,
        Material3Symbol? symbol, UiWidget? text, UiWidget? icon, UiWidget? content, bool leading)
    {
        ArgumentNullException.ThrowIfNull(selected);
        ArgumentNullException.ThrowIfNull(onClick);
        var item = new Material3TabItem(label, label, symbol, options.Enabled, leading, options.IconOnly)
        {
            IconContent = icon,
            TextContent = text,
            Content = content,
            SelectedContentColor = options.SelectedContentColor,
            UnselectedContentColor = options.UnselectedContentColor,
            InteractionSource = options.InteractionSource
        };
        return new StandaloneMaterialTab(item, CreateTabOption(item), selected, onClick, options.ReducedMotion);
    }

    private static UiTabOption CreateTabOption(Material3TabItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentException.ThrowIfNullOrWhiteSpace(item.Value);
        ArgumentException.ThrowIfNullOrWhiteSpace(item.Label);
        if (item.Content is not null && (item.TextContent is not null || item.IconContent is not null || item.Symbol.HasValue || item.IconOnly)
            || item.IconOnly && item.TextContent is not null)
            throw new ArgumentException("Use full tab content alone, or configure the label and icon slots.", nameof(item));
        var icon = item.IconContent is { } content ? TabWidgetIcon(content)
            : item.Symbol is { } symbol ? TabSymbol(symbol) : default;
        if (item.LeadingIcon && (icon.IsEmpty || item.IconOnly || item.Content is not null))
            throw new ArgumentException("A leading-icon tab requires an icon and visible text.", nameof(item));
        return new(item.Value, item.Label, item.Enabled, icon, item.IconOnly) { LeadingIcon = item.LeadingIcon };
    }

    private sealed class StandaloneMaterialTab : UiControlWidget, IUiSurfaceInput
    {
        private readonly UiTabOption _item;
        private readonly TabContent _content;
        private readonly UiBinding<bool> _selected;
        private readonly Action _onClick;
        private readonly bool _reducedMotion;
        private MaterialRipple? _ripple;

        internal StandaloneMaterialTab(Material3TabItem content, UiTabOption item, UiBinding<bool> selected, Action onClick, bool reducedMotion)
        {
            _item = item;
            _content = new(content, RequestFrame);
            _selected = selected;
            _onClick = onClick;
            _reducedMotion = reducedMotion;
            if (content.Content is { } body)
                OwnChild("tab-content", body);
            if (content.TextContent is { } label)
                OwnChild("tab-text", label);
            if (content.IconContent is { } icon)
                OwnChild("tab-icon", icon);
        }

        string IUiSurfaceInput.Label => _item.Label;
        bool IUiSurfaceInput.Enabled => _item.Enabled;
        UiSurfaceInputKind IUiSurfaceInput.Kind => UiSurfaceInputKind.Select;
        bool IUiSurfaceInput.Value => _selected.Value;
        UiAccessibilityRole IUiSurfaceInput.AccessibilityRole => UiAccessibilityRole.Tab;
        void IUiSurfaceInput.Activate() => _onClick();

        protected override UiVector2 MeasureContent(UiControlContext context) =>
            MeasureMaterialTab(context, _item, _content.Item, context.LayoutConstraints.MaxWidth);

        protected override void RenderControl(UiImmediateContext ui)
        {
            var context = new UiControlContext(ui);
            var size = context.LayoutConstraints.Constrain(context.ConstrainToLayout(MeasureContent(context)));
            var origin = ui.AllocateLayoutBox(size);
            var bounds = new UiRect(origin.X, origin.Y, size.X, size.Y);
            var input = ui.ProcessInteractiveSurface(this, context, bounds);
            Paint(bounds, context, input);
            ui.FinishLayoutBox(origin, size);
        }

        void IUiSurfaceInput.PaintInteraction(UiImmediateContext ui, UiControlContext context, UiRect surface,
            UiRoundedSurfaceStyle style, UiButtonInteraction interaction) => Paint(surface, context, interaction);

        private void Paint(UiRect bounds, UiControlContext context, UiButtonInteraction interaction)
        {
            var ui = context.Immediate;
            ui.BeginDisabled(!_item.Enabled);
            try
            {
                var active = _content.Item.SelectedContentColor ?? context.TextDefaults.Color ?? Material3Theme.Colors(context.Theme).OnSurface;
                var selected = _selected.Value;
                var ink = _content.SampleInk(context, selected ? active : _content.Item.UnselectedContentColor ?? active,
                    selected, _reducedMotion);
                var external = _content.Interaction?.Update(ui, interaction, context.IsEnabled) ?? UiInteraction.None;
                PaintMaterialTab(context, _item, bounds, selected, interaction, context.RightToLeft, _reducedMotion,
                    ref _ripple, ink, active, _content.Item, external);
            }
            finally { ui.EndDisabled(); }
        }

        private protected override void ReleaseOwnedResources()
        {
            _content.Interaction?.Dispose();
            _ripple = null;
            base.ReleaseOwnedResources();
        }
    }

    private static UiVector2 MeasureMaterialTab(UiControlContext context, UiTabOption item, Material3TabItem? configured, float maximumWidth)
    {
        if (configured?.Content is { } body)
        {
            var size = MeasureTabDecoration(context, body, maximumWidth);
            return new(size.X, MathF.Max(SmallTabHeight, size.Y));
        }
        var styledText = UsesStyledTabText(context, item, configured);
        using var typography = context.Immediate.BeginDefaultTypography(TabTextDefaults(context.Theme), styledText);
        var parts = MeasureTabParts(context, item, configured, maximumWidth, typography.LineHeight, styledText);
        if (item.LeadingIcon)
            return new(parts.Icon.X + TabIconGap + parts.Text.X + 2 * TabTextPadding, SmallTabHeight);
        var width = MathF.Max(parts.Icon.X, item.IconOnly ? 0 : parts.Text.X + 2 * TabTextPadding);
        var height = !item.IconOnly && !item.Icon.IsEmpty ? StackedTabHeight : SmallTabHeight;
        return new(width, MathF.Max(height, parts.Icon.Y + parts.Text.Y + parts.BaselineGap));
    }

    private static bool UsesStyledTabText(UiControlContext context, UiTabOption item, Material3TabItem? configured) =>
        !item.IconOnly && configured?.TextContent is null && context.Immediate.HasControlTypography;

    private static TabParts MeasureTabParts(UiControlContext context, UiTabOption item, Material3TabItem? configured,
        float maximumWidth, float lineHeight, bool styledText)
    {
        var icon = item.Icon.IsEmpty ? default : configured?.IconContent is { } child
            ? MeasureTabDecoration(context, child, MathF.Max(0, maximumWidth - (item.LeadingIcon ? 2 * TabTextPadding + TabIconGap : 0)))
            : new UiVector2(TabIconSize, TabIconSize);
        var gap = lineHeight;
        if (item.IconOnly)
            return new(icon, default, default, default, gap);
        var labelWidth = MathF.Max(0, maximumWidth - 2 * TabTextPadding - (item.LeadingIcon ? icon.X + TabIconGap : 0));
        if (configured?.TextContent is { } text)
        {
            var ui = context.Immediate;
            using var typography = ui.BeginTextDefaults(TabTextDefaults(ui.GetStyle()));
            var size = ui.MeasureClippedLayoutDecoration(text, new(0, labelWidth, 0, context.LayoutConstraints.MaxHeight), out var baselines);
            return new(icon, size, default, new(baselines.First ?? size.Y * .75f, baselines.Last ?? size.Y * .75f), gap);
        }
        if (labelWidth <= 0)
            return new(icon, default, default, default, gap);
        var label = float.IsFinite(labelWidth) ? context.WrapText(item.Label, labelWidth) : item.Label;
        if (!styledText)
        {
            var size = context.MeasureText(label);
            var firstBaseline = MathF.Min(size.Y, lineHeight) * .75f;
            return new(icon, size, default, new(firstBaseline, MathF.Max(firstBaseline, size.Y - lineHeight + firstBaseline)), gap, label);
        }
        var block = context.MeasureTextBlock(label);
        var first = context.TypographyBaseline;
        return new(icon, block.Size, block, new(first, first + (block.LineCount - 1) * lineHeight), gap);
    }

    private readonly record struct TabParts(UiVector2 Icon, UiVector2 Text, UiControlTextBlock Block,
        UiTextBaselines Baselines, float BaselineGap, string? DefaultLabel = null);

    private static void PaintMaterialTab(UiControlContext context, UiTabOption item, UiRect bounds, bool selected,
        UiButtonInteraction interaction, bool rtl, bool reducedMotion, ref MaterialRipple? ripple,
        UiColor contentInk, UiColor rippleInk, Material3TabItem? configured, UiInteraction external)
    {
        var forced = context.Theme.ForcedColors;
        var ink = forced?.CanvasText ?? contentInk;
        if (!context.IsEnabled)
            ink = forced?.GrayText ?? Material3Theme.WithOpacity(ink, .38f);
        using var clip = context.Clip(bounds);
        MaterialRipple.Paint(ref ripple, context, bounds, new(default, rippleInk, 0, default, default, RoundBottomCorners: true),
            rippleInk, interaction, external, context.IsEnabled, useFocusRing: false, reducedMotion: reducedMotion);

        if (configured?.Content is { } body)
        {
            var size = MeasureTabDecoration(context, body, bounds.Width);
            PaintTabDecoration(context, body, CenterIn(bounds, size), ink);
        }
        else
        {
            var styledText = UsesStyledTabText(context, item, configured);
            using var typography = context.Immediate.BeginDefaultTypography(TabTextDefaults(context.Theme), styledText);
            var parts = MeasureTabParts(context, item, configured, bounds.Width, typography.LineHeight, styledText);
            var icon = CenterIn(bounds, parts.Icon);
            var text = CenterIn(bounds, parts.Text);
            if (item.LeadingIcon)
            {
                var groupWidth = parts.Icon.X + TabIconGap + parts.Text.X;
                var start = bounds.X + (bounds.Width - groupWidth) / 2;
                icon = icon with { X = rtl ? start + parts.Text.X + TabIconGap : start };
                text = text with { X = rtl ? start : start + parts.Icon.X + TabIconGap };
            }
            else if (!item.IconOnly && !item.Icon.IsEmpty && parts.Baselines is { First: { } first, Last: { } last })
            {
                // Leave 3 units for the indicator, then the 14/6 unit gap to the last text baseline.
                var textY = bounds.Y + bounds.Height - last - (first == last ? 17 : 9);
                text = text with { Y = textY };
                icon = icon with { Y = textY + first - parts.BaselineGap - parts.Icon.Y };
            }
            if (!item.Icon.IsEmpty)
                PaintNavigationIcon(context, item.Icon, icon, bounds, ink, selected, interaction, rtl);
            if (configured?.TextContent is { } label)
                PaintTabDecoration(context, label, text, ink);
            else if (parts.DefaultLabel is { } plain)
                context.Text(plain, new(text.X, text.Y), ink);
            else
                context.TypographyTextBlock(parts.Block, text, ink, UiItemHorizontalAlign.Center);
        }
        if (interaction.FocusVisible && MaterialRipple.UsesLegacyFocus(context))
            context.FocusOutline(bounds, 4);
    }

    private static UiRect CenterIn(UiRect bounds, UiVector2 size) =>
        new(bounds.X + (bounds.Width - size.X) / 2, bounds.Y + (bounds.Height - size.Y) / 2, size.X, size.Y);

    private static UiVector2 MeasureTabDecoration(UiControlContext context, UiWidget child, float width)
    {
        using var text = context.Immediate.BeginTextDefaults(TabTextDefaults(context.Theme));
        return context.Immediate.MeasureClippedLayoutDecoration(child, new(0, width, 0, context.LayoutConstraints.MaxHeight));
    }

    private static void PaintTabDecoration(UiControlContext context, UiWidget child, UiRect bounds, UiColor ink)
    {
        if (bounds.Width <= 0 || bounds.Height <= 0)
            return;
        var ui = context.Immediate;
        using var text = ui.BeginTextDefaults(TabTextDefaults(ui.GetStyle()) with { Color = ink });
        ui.RenderLayoutDecoration(child, bounds, clipOverflow: true);
    }

    private sealed class TabContent(Material3TabItem item, Action requestFrame)
    {
        private MaterialColorTransition _color;
        private bool _hasInk;

        internal Material3TabItem Item => item;
        internal UiControlInteraction? Interaction { get; } = item.InteractionSource is { } source ? new(source, requestFrame) : null;

        internal UiColor SampleInk(UiControlContext context, UiColor target, bool selected, bool reducedMotion)
        {
            var ui = context.Immediate;
            var now = ui.GetTime();
            if (!_hasInk)
            {
                _color = new(target, now);
                _hasInk = true;
            }
            var spring = Material3Theme.Spring(context.Theme, selected ? Material3SpringRole.DefaultEffects : Material3SpringRole.FastEffects);
            var color = _color.Advance(now, target, spring,
                reducedMotion || ui.HostPrefersReducedMotion || context.Theme.ForcedColors.HasValue);
            if (!_color.Settled)
                ui.RequestFrameAt(now + 1d / 60);
            return color;
        }
    }
}

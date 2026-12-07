using Duxel.Core;

namespace Duxel.Material3;

public readonly record struct Material3AppBarAction(string Value, string Label, Material3Symbol? Symbol = null, bool Enabled = true);

public static partial class Material
{
    /// <summary>Creates a Material overflow trigger for a standalone list of actions.</summary>
    public static UiWidget AppBarOverflowIndicator(string label, UiMenuOption[] choices, Action<string> onSelect,
        bool enabled = true)
    {
        ArgumentNullException.ThrowIfNull(choices);
        return new OverflowIndicator(label, choices, onSelect, enabled);
    }

    public static UiWidget AppBarOverflowIndicator(string label, string[] choices, UiBinding<string> selected, bool enabled = true)
    {
        ArgumentNullException.ThrowIfNull(choices);
        ArgumentNullException.ThrowIfNull(selected);
        return AppBarOverflowIndicator(label, Array.ConvertAll(choices, static label => DropdownMenuItem(label, label)),
            value => selected.Value = value, enabled);
    }

    /// <summary>Retains as many leading actions as fit and moves the remaining actions into the indicator.</summary>
    public static UiWidget AppBarRow(string label, Material3AppBarAction[] actions, Action<string> onSelect,
        int maxItemCount = int.MaxValue, float width = 320)
        => Dux.SizedBox(CreateOverflow<UiHorizontalAxis>(label, actions, onSelect, maxItemCount, width), width: width);

    public static UiWidget AppBarRow(string label, string[] actions, UiBinding<string> selected,
        int maxItemCount = int.MaxValue, float width = 320)
    {
        ArgumentNullException.ThrowIfNull(selected);
        return AppBarRow(label, ConvertBarActions(actions), value => selected.Value = value, maxItemCount, width);
    }

    public static UiWidget AppBarColumn(string label, Material3AppBarAction[] actions, Action<string> onSelect,
        int maxItemCount = int.MaxValue, float height = 240)
        => Dux.SizedBox(CreateOverflow<UiVerticalAxis>(label, actions, onSelect, maxItemCount, height), height: height);

    public static UiWidget AppBarColumn(string label, string[] actions, UiBinding<string> selected,
        int maxItemCount = int.MaxValue, float height = 240)
    {
        ArgumentNullException.ThrowIfNull(selected);
        return AppBarColumn(label, ConvertBarActions(actions), value => selected.Value = value, maxItemCount, height);
    }

    private static Material3AppBarAction[] ConvertBarActions(string[] actions)
    {
        ArgumentNullException.ThrowIfNull(actions);
        return Array.ConvertAll(actions, static label => new Material3AppBarAction(label, label));
    }

    private static UiWidget CreateOverflow<TAxis>(string label, Material3AppBarAction[] actions, Action<string> onSelect,
        int maxItemCount, float extent) where TAxis : IUiLayoutAxis
    {
        ArgumentNullException.ThrowIfNull(actions);
        ArgumentNullException.ThrowIfNull(onSelect);
        if (!float.IsFinite(extent) || extent <= 0)
            throw new ArgumentOutOfRangeException(nameof(extent));
        if (maxItemCount < 0)
            throw new ArgumentOutOfRangeException(nameof(maxItemCount));

        var options = new UiMenuOption[actions.Length];
        var items = new UiWidget[actions.Length];
        for (var i = 0; i < actions.Length; i++)
        {
            var action = actions[i];
            var icon = action.Symbol is { } symbol ? Symbol(symbol) : default;
            options[i] = DropdownMenuItem(action.Value, action.Label, action.Enabled, icon);
            items[i] = new BarActionButton(action.Label, () => onSelect(action.Value), action.Enabled)
            { Content = new(icon, IconOnly: !icon.IsEmpty) };
        }
        var indicator = new OverflowIndicator(label, options, onSelect, enabled: true);
        return new AppBarOverflow<TAxis>(items, indicator, options, new UiOverflowOptions(Spacing: 4)
        { MaximumVisible = maxItemCount, MirrorInRightToLeft = true });
    }

    private sealed class AppBarOverflow<TAxis>(UiWidget[] items, OverflowIndicator indicator, UiMenuOption[] options, UiOverflowOptions layout)
        : UiOverflowWidget<TAxis>(items, indicator, layout) where TAxis : IUiLayoutAxis
    {
        private readonly UiMenuOption[] _hidden = new UiMenuOption[options.Length];

        protected override void RenderArrangedChildren(UiImmediateContext ui, ReadOnlySpan<UiRect> positions, UiRect root)
        {
            var visible = Visibility;
            var count = 0;
            for (var i = 0; i < visible.Length; i++)
                if (!visible[i]) _hidden[count++] = options[i];
            var hidden = _hidden.AsSpan(0, count);
            if (!indicator.Items.SequenceEqual(hidden))
                indicator.SetItems(hidden);
            base.RenderArrangedChildren(ui, positions, root);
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
        : UiMenu<OverflowIndicatorPresentation<TextOnly>>(label, items, onSelect)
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

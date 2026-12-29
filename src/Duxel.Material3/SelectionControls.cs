using Duxel.Core;

namespace Duxel.Material3;

public static partial class Material
{
    private static readonly Material3SelectionInteraction DefaultSelectionInteraction = new();
    private static readonly Material3CheckboxOptions DefaultCheckboxOptions = new();
    private static readonly Material3RadioButtonOptions DefaultRadioOptions = new();
    private static readonly Material3SwitchOptions DefaultSwitchOptions = new();
    private static readonly Material3SwitchOptions ReducedSwitchOptions = new(Interaction: new(ReducedMotion: true));

    public static UiWidget Checkbox(string label, UiBinding<bool> value) => Checkbox(label, value, DefaultCheckboxOptions);

    public static UiWidget Checkbox(string label, UiBinding<bool> value, Material3CheckboxOptions options)
        => new CheckboxWidget<bool, UiBooleanToggleValue>(label, value, ValidateCheckboxOptions(options));

    public static UiWidget TriStateCheckbox(string label, UiBinding<bool?> value)
        => TriStateCheckbox(label, value, DefaultCheckboxOptions);

    public static UiWidget TriStateCheckbox(string label, UiBinding<bool?> value, Material3CheckboxOptions options)
        => new CheckboxWidget<bool?, UiNullableToggleValue>(label, value, ValidateCheckboxOptions(options));

    public static UiWidget TriStateCheckbox(string label, UiBinding<int> value)
        => TriStateCheckbox(label, value, DefaultCheckboxOptions);

    public static UiWidget TriStateCheckbox(string label, UiBinding<int> value, Material3CheckboxOptions options)
    {
        ArgumentNullException.ThrowIfNull(value);
        return TriStateCheckbox(label, new UiBinding<bool?>(() => value.Value switch
        {
            0 => false,
            1 => true,
            2 => null,
            _ => throw new ArgumentOutOfRangeException(nameof(value), "Expected 0 (off), 1 (on), or 2 (mixed)."),
        }, checkedValue => value.Value = checkedValue.HasValue ? checkedValue.Value ? 1 : 0 : 2), options);
    }

    public static UiWidget RadioButton(string label, UiBinding<bool> selected) => RadioButton(label, selected, DefaultRadioOptions);

    public static UiWidget RadioButton(string label, UiBinding<bool> selected, Material3RadioButtonOptions options)
        => new RadioWidget(label, selected, options);

    public static UiWidget Switch(string label, UiBinding<bool> value, bool reducedMotion = false)
        => Switch(label, value, reducedMotion ? ReducedSwitchOptions : DefaultSwitchOptions);

    public static UiWidget Switch(string label, UiBinding<bool> value, Material3SwitchOptions options)
        => new SwitchWidget(label, value, options);

    private readonly struct RadioValue : IUiToggleValue<bool>
    {
        public static bool? Checked(bool value) => value;
        public static bool Activate(bool value) => true;
    }

    private sealed class SelectionFeedback
    {
        private readonly UiControlInteraction? _interactions;
        private MaterialRipple? _layer;
        private MaterialRipple? _focus;

        internal SelectionFeedback(Material3SelectionInteraction? options, Action invalidate)
        {
            Options = options ?? DefaultSelectionInteraction;
            if (Options.Source is { } source)
                _interactions = new(source, invalidate);
        }

        internal Material3SelectionInteraction Options { get; }

        internal UiInteraction Update(UiControlContext context, UiButtonInteraction input)
            => _interactions?.Update(context.Immediate, input, context.IsEnabled) ?? UiInteraction.None;

        internal void Dispose() => _interactions?.Dispose();

        internal void Paint(UiControlContext context, UiRect face, float corner, UiVector2 center, UiColor ink,
            UiButtonInteraction input, UiInteraction external)
        {
            var ring = MaterialRipple.FocusUsesRing(context, defaultRing: false);
            var layer = new UiRect(center.X - 20, center.Y - 20, 40, 40);
            var circle = new UiRoundedSurfaceStyle(default, ink, 20, default, default, RoundBottomCorners: true);
            MaterialRipple.Paint(ref _layer, context, layer, circle, ink, input, external, context.IsEnabled, ring,
                reducedMotion: context.ReducedToggleMotion, pointerPosition: center, pressRadius: 20, deferFocusRing: ring);
            if (ring)
                MaterialRipple.PaintInsetFocus(ref _focus, context, face, circle with { Radius = corner },
                    input.FocusVisible || (external & UiInteraction.Focus) != 0);
        }
    }

    private class SelectionToggle<TValue, TValuePolicy, TPresentation> : UiToggle<TValue, TValuePolicy, UiSpaceButtonBehavior, TPresentation>
        where TValuePolicy : IUiToggleValue<TValue>
        where TPresentation : IUiTogglePresentation
    {
        internal SelectionToggle(string label, UiBinding<TValue> value, Material3SelectionInteraction? options,
            UiWidget? decoration = null)
            : base(label, value)
        {
            if (decoration is not null)
                OwnChild("decoration", decoration);
            Feedback = new(options, RequestFrame);
            ReducedMotion = Feedback.Options.ReducedMotion;
        }

        internal SelectionFeedback Feedback { get; }
        protected override bool IsReadOnly => Feedback.Options.ReadOnly;
        internal override bool HasDirectContactLayoutBounds => !IsReadOnly;

        protected override void RenderControl(UiImmediateContext ui)
        {
            ui.BeginDisabled(!Feedback.Options.Enabled);
            try { base.RenderControl(ui); }
            finally { ui.EndDisabled(); }
        }

        protected override void OnDispose()
        {
            Feedback.Dispose();
            base.OnDispose();
        }
    }

    private static UiToggleLayout MeasureIndicator(UiControlContext context, UiVector2 text, bool hasLabel,
        float width, float height, bool readOnly, float slotInset = 2)
    {
        if (!context.Immediate.MinimumInteractiveLayoutSize.HasValue)
            return new(new(width + 16 + (hasLabel ? text.X + 8 : 0), MathF.Max(readOnly ? height + 4 : DefaultInteractiveLayoutSize, text.Y + 8)),
                new(8, 0, width, height), new(width + 16, 0));
        var minimum = readOnly ? 0 : InteractiveLayoutSize(context);
        var naturalWidth = width + 2 * slotInset + (hasLabel ? text.X + 8 : 0);
        var layoutWidth = MathF.Max(minimum, naturalWidth);
        var inset = slotInset + (layoutWidth - naturalWidth) * .5f;
        return new(new(layoutWidth, MathF.Max(minimum, MathF.Max(height + 2 * slotInset, text.Y + 8))),
            new(inset, 0, width, height), new(inset + width + slotInset, 0));
    }

    private static UiRect Indicator(UiControlContext context, UiRect bounds, UiToggleLayout layout)
        => layout.Indicator with
        {
            X = bounds.X + (context.RightToLeft ? bounds.Width - layout.Indicator.Width - layout.Indicator.X : layout.Indicator.X),
            Y = bounds.Y + (bounds.Height - layout.Indicator.Height) / 2,
        };

    private static UiVector2 SelectionCenter(UiRect bounds)
        => new(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);

    private static bool SnapSelection(UiControlContext context)
        => context.ReducedToggleMotion || context.Immediate.HostPrefersReducedMotion ||
            context.Theme.ForcedColors.HasValue || !context.IsPresentationPass;

    private static UiColor AnimateSelectionColor(ref MaterialColorTransition? motion, UiControlContext context, UiColor target, bool snap,
        Material3SpringRole role = Material3SpringRole.DefaultEffects)
    {
        if (!context.IsPresentationPass)
            return target;
        var now = context.Immediate.GetTime();
        var transition = motion ?? new MaterialColorTransition(target, now);
        var sample = transition.Advance(now, target, Material3Theme.Spring(context.Theme, role), snap);
        if (!transition.Settled)
            context.Immediate.RequestFrameAt(now + UiTransitionOptions.DefaultFrameIntervalSeconds);
        motion = transition;
        return sample;
    }

    private static UiColor SelectionLabelInk(UiControlContext context, in Material3ColorScheme colors) =>
        context.Theme.ForcedColors is { } forced ? context.IsEnabled ? forced.CanvasText : forced.GrayText
            : context.IsEnabled ? colors.OnSurface : Material3Theme.WithOpacity(colors.OnSurface, .38f);

    private static void PaintSelectionLabel(UiControlContext context, string text, UiVector2 textSize, UiRect bounds,
        UiToggleLayout layout, in Material3ColorScheme colors)
    {
        if (text.Length == 0)
            return;
        var ink = SelectionLabelInk(context, colors);
        using var clip = context.Clip(bounds);
        var left = context.RightToLeft ? bounds.Width - layout.LabelOffset.X - textSize.X : layout.LabelOffset.X;
        var center = bounds.Y + bounds.Height * .5f;
        var y = text.AsSpan().IndexOfAny('\r', '\n') < 0
            ? context.IndicatorLabelY(text, center, ink)
            : center - textSize.Y * .5f;
        context.Text(text, new(bounds.X + left, y), ink);
    }
}

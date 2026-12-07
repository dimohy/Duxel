using Duxel.Core;

namespace Duxel.Material3;

public enum Material3SnackbarDuration { Short, Long, Indefinite }

/// <summary>Surface and inherited slot colors for a Material snackbar.</summary>
[UiDslOptions]
public sealed record Material3SnackbarOptions(UiColor? ContainerColor = null, UiColor? ContentColor = null,
    UiColor? ActionContentColor = null, UiColor? DismissActionContentColor = null, float? CornerRadius = null,
    Material3SurfaceCorners? Corners = null, Material3SurfacePolygon? Polygon = null,
    string AccessibilityDismissLabel = "Dismiss notification")
{
    internal void Validate()
    {
        if (CornerRadius is { } radius && (!float.IsFinite(radius) || radius < 0))
            throw new ArgumentOutOfRangeException(nameof(CornerRadius));
        if (Corners is not null && Polygon is not null || CornerRadius.HasValue && (Corners is not null || Polygon is not null))
            throw new ArgumentException("Specify one snackbar outline.");
        ArgumentException.ThrowIfNullOrWhiteSpace(AccessibilityDismissLabel);
        if (UiAccessibilityTree.ContainsControl(AccessibilityDismissLabel, false))
            throw new ArgumentException("The accessibility dismiss label must be on one line.", nameof(AccessibilityDismissLabel));
        Corners?.Validate();
    }
}

/// <summary>The current notification and its action and dismissal operations.</summary>
public sealed class Material3SnackbarData
{
    private readonly Material3SnackbarHostState _state;
    private readonly Material3SnackbarHostState.Notice _notice;

    internal Material3SnackbarData(Material3SnackbarHostState state, Material3SnackbarHostState.Notice notice)
        => (_state, _notice) = (state, notice);

    public string Message => _notice.Message;
    public string? ActionLabel => _notice.ActionLabel;
    public string? DismissLabel => _notice.DismissLabel;
    public bool ActionOnNewLine => _notice.ActionOnNewLine;

    public void PerformAction()
    {
        if (!ReferenceEquals(_state.Current.Value, _notice) || _notice.OnAction is null)
            return;
        _notice.OnAction();
        Dismiss();
    }

    public void Dismiss()
    {
        if (ReferenceEquals(_state.Current.Value, _notice))
            _state.Dismiss();
    }
}

public sealed class Material3SnackbarHostState
{
    private readonly Queue<Notice> _queue = new();
    private long _sequence;
    internal UiState<Notice?> Current { get; } = new(null);

    public void ShowSnackbar(string message, string? actionLabel = null, Action? onAction = null, string? dismissLabel = null,
        bool actionOnNewLine = false, Material3SnackbarDuration? duration = null)
    {
        var effectiveDuration = duration ?? (actionLabel is null ? Material3SnackbarDuration.Short : Material3SnackbarDuration.Indefinite);
        var seconds = effectiveDuration switch
        {
            Material3SnackbarDuration.Short => 4,
            Material3SnackbarDuration.Long => 10,
            Material3SnackbarDuration.Indefinite => double.PositiveInfinity,
            _ => throw new ArgumentOutOfRangeException(nameof(duration))
        };
        Show(message, actionOnNewLine, seconds, actionLabel, onAction, dismissLabel);
    }

    public void Show(string message, double seconds = 4, string? actionLabel = null, Action? onAction = null)
        => Show(message, actionOnNewLine: false, seconds, actionLabel, onAction);

    public void Show(string message, bool actionOnNewLine, double seconds = 4, string? actionLabel = null,
        Action? onAction = null, string? dismissLabel = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        if (double.IsNaN(seconds) || seconds <= 0)
            throw new ArgumentOutOfRangeException(nameof(seconds));
        if ((actionLabel is null) != (onAction is null) || actionLabel is not null && string.IsNullOrWhiteSpace(actionLabel))
            throw new ArgumentException("An action label and callback must be supplied together.", nameof(actionLabel));
        if (dismissLabel is not null)
            ArgumentException.ThrowIfNullOrWhiteSpace(dismissLabel);
        var notice = new Notice(++_sequence, message, seconds, actionLabel, onAction, actionOnNewLine, dismissLabel);
        if (Current.Value is null)
            Current.Value = notice;
        else
            _queue.Enqueue(notice);
    }

    public void Dismiss()
    {
        if (Current.Value is not null)
            Current.Value = _queue.TryDequeue(out var next) ? next : null;
    }

    internal sealed record Notice(long Sequence, string Message, double Seconds, string? ActionLabel, Action? OnAction,
        bool ActionOnNewLine, string? DismissLabel);
}

public static partial class Material
{
    private static readonly Material3SnackbarOptions SnackbarDefaults = new();

    public static UiWidget Snackbar(string message, string? actionLabel = null, Action? onAction = null)
        => Snackbar(message, actionOnNewLine: false, actionLabel, onAction);

    public static UiWidget Snackbar(string message, bool actionOnNewLine, string? actionLabel = null, Action? onAction = null,
        string? dismissLabel = null, Action? onDismiss = null)
        => Snackbar(SnackbarDefaults, message, actionOnNewLine, actionLabel, onAction, dismissLabel, onDismiss);

    public static UiWidget Snackbar(Material3SnackbarOptions options, string message, bool actionOnNewLine = false,
        string? actionLabel = null, Action? onAction = null, string? dismissLabel = null, Action? onDismiss = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();
        if ((actionLabel is null) != (onAction is null))
            throw new ArgumentException("An action label and callback must be supplied together.", nameof(actionLabel));
        if ((dismissLabel is null) != (onDismiss is null))
            throw new ArgumentException("A dismiss label and callback must be supplied together.", nameof(dismissLabel));
        if (dismissLabel is not null)
            ArgumentException.ThrowIfNullOrWhiteSpace(dismissLabel);
        var text = new UiText<SnackbarText>(message);
        var action = actionLabel is null ? null : new UiButton<UiReleaseButtonBehavior, SnackbarAction>(actionLabel, onAction);
        var dismiss = dismissLabel is null ? null : new UiButton<UiReleaseButtonBehavior, SnackbarAction>(dismissLabel, onDismiss)
        { Content = new(Symbol(Material3Symbol.Close), IconOnly: true) };
        return new SnackbarWidget(text, action, dismiss is null ? null : PlainTooltip(dismiss, dismissLabel!),
            actionOnNewLine, options, standardMessage: true, standardAction: true);
    }

    public static UiWidget Snackbar(UiWidget content, UiWidget? action = null, UiWidget? dismissAction = null,
        bool actionOnNewLine = false, Material3SnackbarOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(content);
        options ??= SnackbarDefaults;
        options.Validate();
        return new SnackbarWidget(content, action, dismissAction, actionOnNewLine, options, standardMessage: false, standardAction: false);
    }

    public static UiWidget Snackbar(Material3SnackbarData data, Material3SnackbarOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(data);
        return Snackbar(options ?? SnackbarDefaults, data.Message, data.ActionOnNewLine, data.ActionLabel,
            data.ActionLabel is null ? null : data.PerformAction, data.DismissLabel, data.DismissLabel is null ? null : data.Dismiss);
    }

    public static UiWidget SnackbarHost(Material3SnackbarHostState state)
        => SnackbarHost(state, reducedMotion: false);

    public static UiWidget SnackbarHost(Material3SnackbarHostState state, bool reducedMotion)
        => SnackbarHost(state, SnackbarDefaults, reducedMotion);

    public static UiWidget SnackbarHost(Material3SnackbarHostState state, Material3SnackbarOptions options, bool reducedMotion = false)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();
        return new SnackbarHostWidget(state, options, reducedMotion, null);
    }

    public static UiWidget SnackbarHost(Material3SnackbarHostState state, Func<Material3SnackbarData, UiWidget> content,
        Material3SnackbarOptions? options = null, bool reducedMotion = false)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(content);
        options ??= SnackbarDefaults;
        options.Validate();
        return new SnackbarHostWidget(state, options, reducedMotion, content);
    }

    private readonly struct MaterialPopoverPresentation : IUiPopoverPresentation
    {
        private static readonly UiBoxShadowOptions DefaultShadow = MaterialSurfaceShadow(3);
        public static UiControlTypographyScope BeginTriggerText(UiControlContext context)
            => ActionButtonPresentation<Outlined>.BeginText(context, true);
        public static UiControlTypographyScope BeginBodyText(UiControlContext context)
            => context.BeginTypography<UiRegularTypeface, BodyMediumScale>();
        public static UiVector2 MeasureTrigger(UiControlContext context, string label)
        {
            var size = context.MeasureText(label);
            return ActionButtonPresentation<Outlined>.Measure(context, size, new(size.X + 48, 0));
        }
        public static void PaintTrigger(UiControlContext context, string label, UiRect bounds, UiButtonInteraction interaction)
            => ActionButtonPresentation<Outlined>.Paint(context, label, context.MeasureText(label), bounds, interaction);
        public static float Padding(UiPopoverOptions options) => 16;
        public static UiColor Foreground(UiControlContext context, UiPopoverOptions options)
        {
            ref readonly var colors = ref Material3Theme.Colors(context.Theme);
            return context.Theme.ForcedColors?.CanvasText ?? options.SurfaceOverrides?.Foreground
                ?? (options.Appearance == UiPopoverAppearance.Inverted ? colors.InverseOnSurface ?? colors.Surface : colors.OnSurfaceVariant ?? colors.OnSurface);
        }

        public static UiRect PaintBounds(UiControlContext context, UiPopupLayout layout, UiPopoverOptions options)
        {
            var body = layout.Arrow is { } arrow ? UiPopupCaretOutline.IncludeTip(layout.Bounds, arrow.Tip) : layout.Bounds;
            return context.Theme.ForcedColors.HasValue ? body : (options.SurfaceOverrides?.Shadow ?? DefaultShadow).PaintBounds(body);
        }

        public static void PaintSurface(UiControlContext context, UiPopupSurface surface, UiPopupLayout layout, UiPopoverOptions options)
        {
            var theme = context.Theme;
            ref readonly var colors = ref Material3Theme.Colors(theme);
            var forced = theme.ForcedColors;
            var radius = options.SurfaceOverrides?.CornerRadius ?? 12;
            var corners = options.SurfaceOverrides?.Corners;
            var bodyPolygon = options.SurfaceOverrides?.Polygon;
            var container = options.SurfaceOverrides?.Background
                ?? (options.Appearance == UiPopoverAppearance.Inverted ? colors.InverseSurface ?? colors.OnSurface : colors.SurfaceContainer);
            var fill = forced?.Canvas ?? ElevatedSurfaceColor(in colors, container, context.SurfaceTonalState);
            var shadow = options.SurfaceOverrides?.Shadow ?? DefaultShadow;
            if (layout.Arrow is { } caret)
            {
                var polygon = options.SurfaceOverrides?.JoinedPolygon
                    ?? (corners is { } rounded ? surface.CaretOutline(layout.Bounds, rounded, caret) : null);
                if (polygon is not null)
                {
                    var bounds = UiPopupCaretOutline.IncludeTip(layout.Bounds, caret.Tip);
                    var joined = new UiRoundedSurfaceStyle(fill, default, 0, shadow, default, RoundBottomCorners: true,
                        BorderWidth: forced.HasValue ? 1 : 0, Polygon: polygon);
                    if (!forced.HasValue && shadow != default)
                        joined.PaintShadow(context, bounds, surface.Shadow(shadow));
                    joined.Paint(context, bounds);
                    joined.PaintBorder(context, bounds);
                    return;
                }
            }
            if (!forced.HasValue && shadow != default && layout.Bounds is { Width: > 0, Height: > 0 })
            {
                context.BoxShadowFittingBudget(surface.Shadow(shadow), layout.Bounds, radius, bodyPolygon, corners, 1);
            }
            if (corners.HasValue || bodyPolygon is not null)
            {
                var style = new UiRoundedSurfaceStyle(fill, default, 0, default, default, RoundBottomCorners: true,
                    BorderWidth: forced.HasValue ? 1 : 0, Polygon: bodyPolygon, Corners: corners);
                style.Paint(context, layout.Bounds);
                style.PaintBorder(context, layout.Bounds);
            }
            else
                context.Frame(layout.Bounds, fill, forced?.CanvasText ?? default, radius, forced.HasValue ? 1 : 0);
            if (layout.Arrow is { } arrow)
            {
                context.Triangle(arrow.BaseStart, arrow.BaseEnd, arrow.Tip, fill);
                if (forced is { } highContrast)
                {
                    context.Line(arrow.BaseStart, arrow.Tip, highContrast.CanvasText, 1);
                    context.Line(arrow.Tip, arrow.BaseEnd, highContrast.CanvasText, 1);
                }
            }
        }
    }

    private readonly struct SnackbarText : IUiTextPresentation
    {
        public static bool CanRetainMeasurement => true;
        public static bool CanArrange => true;
        public static UiVector2 Measure(UiControlContext context, string text)
            => context.MeasureTypography<UiRegularTypeface, BodyMediumScale>(text, wrap: true);
        public static void Render(UiControlContext context, string text, UiColor? color)
            => context.TypographyWrapped<UiRegularTypeface, BodyMediumScale>(text, color);
    }

    private readonly struct SnackbarAction : IUiButtonPresentation
    {
        public static bool CanRetainMeasurement => true;
        public static UiControlTypographyScope BeginText(UiControlContext context, bool hasText)
            => context.BeginTypography<UiSemiboldTypeface, LabelLargeScale>(hasText);

        public static UiVector2 Measure(UiControlContext context, UiVector2 textSize, UiVector2 requestedSize)
            => new(context.ButtonHasText ? MathF.Max(48, textSize.X + 24) : 48, MathF.Max(48, textSize.Y));

        public static void Paint(UiControlContext context, string text, UiVector2 textSize, UiRect bounds,
            UiButtonInteraction interaction)
        {
            var icon = context.ButtonIcon;
            var ink = context.Immediate.GetStyle().Text;
            if (interaction.Held || interaction.Hovered)
                context.Frame(bounds, Material3Theme.WithOpacity(ink, interaction.Held ? .1f : .08f), default, 20, 0);
            using var clip = context.Clip(bounds);
            if (icon.IsEmpty)
                context.TypographyButtonText(text, bounds, textSize, ink);
            else
            {
                var extent = MathF.Min(24, MathF.Min(bounds.Width, bounds.Height));
                if (extent > 0)
                    icon.Paint(context, new(bounds.X + (bounds.Width - extent) / 2, bounds.Y + (bounds.Height - extent) / 2,
                        extent, extent), ink, interaction);
            }
            if (interaction.FocusVisible)
                context.Frame(bounds, default, ink, 20, 2);
        }
    }

}

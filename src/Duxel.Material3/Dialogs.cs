using Duxel.Core;

namespace Duxel.Material3;

[UiDslOptions]
public sealed record Material3DialogProperties(float? Width = null, float? MaximumHeight = null,
    bool DismissOnOutside = true, bool DismissOnEscape = true, bool DismissOnBack = true,
    bool MotionEnabled = true, string? Description = null);

[UiDslOptions]
public sealed record Material3AlertDialogOptions(Material3DialogProperties? Properties = null,
    UiColor? ContainerColor = null, UiColor? IconContentColor = null, UiColor? TitleContentColor = null,
    UiColor? TextContentColor = null, float TonalElevation = 0, bool PrecisionPointerSizing = false,
    Material3SurfaceCorners? Corners = null, Material3SurfacePolygon? Polygon = null);

public static partial class Material
{
    public static UiWidget BasicAlertDialog(string title, UiBinding<bool> open, UiWidget content)
        => BasicAlertDialog(title, open, content, new Material3DialogProperties());

    public static UiWidget BasicAlertDialog(string title, UiBinding<bool> open, UiWidget content, float width)
        => BasicAlertDialog(title, open, content, new Material3DialogProperties(Width: width));

    /// <summary>Hosts caller-owned dialog content without adding a surface, header or buttons.</summary>
    public static UiWidget BasicAlertDialog(string title, UiBinding<bool> open, UiWidget content,
        Material3DialogProperties properties, Action? onDismissRequest = null)
    {
        ArgumentNullException.ThrowIfNull(open);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(properties);
        var options = DialogOptions(properties, UiDialogType.Modal);
        return new UiDialog<MaterialDialogPresentation>(title, content, options)
        {
            Open = open,
            MinimumBodyWidth = properties.Width ?? AlertDialogMinimumWidth,
            DismissRequested = onDismissRequest,
            DismissOnBack = properties.DismissOnBack
        };
    }

    public static UiWidget AlertDialog(string title, UiBinding<bool> open, UiWidget content,
        string confirmLabel, Action onConfirm, string dismissLabel = "Cancel", float width = 360,
        bool dismissOnOutside = true)
    {
        ArgumentNullException.ThrowIfNull(open);
        ArgumentNullException.ThrowIfNull(onConfirm);
        ArgumentNullException.ThrowIfNull(content);
        return AlertDialog(title, open, TextButton(confirmLabel, () => { onConfirm(); open.Value = false; }),
            TextButton(dismissLabel, () => open.Value = false), titleContent: Text(title), textContent: content,
            options: new(new(Width: width, DismissOnOutside: dismissOnOutside)));
    }

    /// <summary>Shows Material's alert layout with caller-owned content and action widgets.</summary>
    /// <remarks>The title names the dialog for accessibility. Action widgets decide whether to update the open binding.</remarks>
    public static UiWidget AlertDialog(string title, UiBinding<bool> open, UiWidget confirmButton,
        UiWidget? dismissButton = null, UiWidget? icon = null, UiWidget? titleContent = null, UiWidget? textContent = null,
        Material3AlertDialogOptions? options = null, Action? onDismissRequest = null)
    {
        ArgumentNullException.ThrowIfNull(open);
        ArgumentNullException.ThrowIfNull(confirmButton);
        var slots = new HashSet<UiWidget>(ReferenceEqualityComparer.Instance) { confirmButton };
        foreach (var slot in new[] { dismissButton, icon, titleContent, textContent })
        {
            if (slot is not null && !slots.Add(slot))
                throw new ArgumentException("Alert dialog slots cannot share a widget instance.");
        }
        options ??= new();
        var properties = options.Properties ?? new();
        var dialogOptions = DialogOptions(properties, UiDialogType.Alert);
        options.Corners?.Validate();
        if (options.Corners is not null && options.Polygon is not null)
            throw new ArgumentException("Specify corner radii or a dialog polygon.", nameof(options));
        if (!float.IsFinite(options.TonalElevation) || options.TonalElevation < 0)
            throw new ArgumentOutOfRangeException(nameof(options), "Tonal elevation must be finite and nonnegative.");
        var body = new AlertDialogBody(icon, titleContent, textContent, dismissButton, confirmButton, options);
        return new UiDialog<MaterialDialogPresentation>(title, body, dialogOptions)
        {
            Open = open,
            MinimumBodyWidth = properties.Width ?? AlertDialogMinimumWidth,
            AllowAlertLightDismiss = true,
            DismissRequested = onDismissRequest,
            DismissOnBack = properties.DismissOnBack,
            ConfigureBodyHeight = body.ConfigureHeight,
            ResolveSurfaceStyle = (context, bounds) =>
            {
                var forced = context.Theme.ForcedColors;
                var colors = Material3Theme.Colors(context.Theme);
                var color = options.ContainerColor ?? colors.SurfaceContainerHigh ?? colors.SurfaceContainer;
                var background = forced?.Canvas ?? ElevatedSurfaceColor(colors, color,
                    AddSurfaceElevation(context.Immediate, options.TonalElevation));
                var foreground = forced?.CanvasText ?? SurfaceContentColor(colors, color, colors.OnSurface);
                var useDefaultShape = options.Polygon is null && options.Corners is null;
                var themeShape = useDefaultShape ? Material3Theme.Shapes(context.Theme)?.ExtraLarge : null;
                var size = new UiVector2(bounds.Width, bounds.Height);
                var radius = useDefaultShape && themeShape is null ? 28 : 0;
                return new(background, foreground, radius, default, default, RoundBottomCorners: true,
                    BorderWidth: forced.HasValue ? 1 : 0, Polygon: options.Polygon?.ForDirection(context.RightToLeft),
                    Corners: options.Corners?.Resolve(size, context.RightToLeft) ?? themeShape?.Resolve(size, context.RightToLeft),
                    CutCorners: themeShape?.CutCorners == true);
            }
        };
    }

    /// <summary>Shows a fixed-height modal sheet that keeps its contents above reported window obstructions.</summary>
    public static UiWidget ModalBottomSheet(string title, UiBinding<bool> open, UiWidget content, float height = 320,
        string closeLabel = "Close")
    {
        ArgumentNullException.ThrowIfNull(open);
        return new FixedModalBottomSheet(title, content, new(Position: UiDrawerPosition.Bottom, Extent: height, CloseLabel: closeLabel))
            { Open = open };
    }

    private sealed class FixedModalBottomSheet : UiOverlayDrawer<BottomSheetPresentation>
    {
        private UiEdgeInsets _consumedWindowInsets;

        internal FixedModalBottomSheet(string title, UiWidget content, UiDrawerOptions options)
            : base(title, content, options: options) => Input.EndsTextInputOnClose = true;

        internal override UiEdgeInsets GetOverlayBodyInsets(UiControlContext context, UiRect viewport, UiRect bounds, float slideY)
        {
            var window = ModalSheetWindowInsets(context.Immediate);
            var offset = MathF.Max(0, bounds.Y - viewport.Y + slideY);
            var top = Math.Clamp(window.Top - offset, 0, bounds.Height);
            _consumedWindowInsets = window with { Top = MathF.Max(window.Top, offset) };
            return new(0, top, 0, MathF.Min(window.Bottom, bounds.Height - top));
        }

        internal override UiEdgeInsets? ConsumedBodyWindowInsets => _consumedWindowInsets;
        internal override bool RetainModalInputDuringExit => true;
        internal override bool IsMotionEnabled(UiControlContext context) =>
            Options.MotionEnabled && !context.Immediate.HostPrefersReducedMotion && !context.Theme.ForcedColors.HasValue;
        internal override UiDrawerBackMotion? PredictiveBackMotion => MaterialSheetMotion.PredictiveBack();
        internal override bool IsAdditionalDismissKey(UiKeyEvent key) => UiDrawerBackGesture.IsBackKey(key);
        internal override bool KeyboardBackTakesPriority => true;
        internal override UiWindowBarAppearance? WindowBars(UiColor color) => DefaultBars.BarAppearance(color);

        private static readonly Material3ModalBottomSheetOptions DefaultBars = new();
    }

    private const float AlertDialogMinimumWidth = 280;
    private const float AlertDialogMaximumWidth = 560;

    private static UiDialogOptions DialogOptions(Material3DialogProperties properties, UiDialogType type)
    {
        var options = new UiDialogOptions(Type: type, Width: properties.Width ?? AlertDialogMaximumWidth,
            MaximumHeight: properties.MaximumHeight, LightDismiss: properties.DismissOnOutside,
            Description: properties.Description, MotionEnabled: properties.MotionEnabled)
        { SuppressEscapeDismissal = !properties.DismissOnEscape };
        options.Validate();
        return options;
    }

    private readonly struct MaterialDialogPresentation : IUiDialogPresentation
    {
        public static UiDialogMetrics Metrics => default;
        public static UiControlTypographyScope BeginBodyText(UiControlContext context) => default;

        public static UiVector2 MeasureTitle(UiControlContext context, string title) => default;
        public static void PaintTitle(UiControlContext context, string title, UiColor? color) { }
        public static UiColor Background(UiControlContext context) => default;
        public static UiColor Foreground(UiControlContext context) => context.TextDefaults.Color ?? context.Theme.Text;
        public static UiColor Backdrop(UiControlContext context) => BottomSheetPresentation.Backdrop(context);
        public static UiBoxShadowOptions Shadow(UiControlContext context) => default;
        public static void PaintClose(UiControlContext context, UiRect bounds, UiButtonInteraction interaction) { }
    }
}

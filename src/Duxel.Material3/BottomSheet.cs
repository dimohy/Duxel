using Duxel.Core;

namespace Duxel.Material3;

public static partial class Material
{
    /// <summary>Places a non-modal sheet at the bottom of its own layout allocation.</summary>
    public static UiWidget BottomSheet(UiWidget content, UiBinding<Material3SheetValue> state,
        Material3StandaloneBottomSheetOptions? options = null, Action? onDismiss = null,
        string closeLabel = "Close sheet", string expandLabel = "Expand sheet", string collapseLabel = "Collapse sheet",
        UiWidget? dragHandle = null)
        => CreateBottomSheet(content, state, options, onDismiss, closeLabel, expandLabel, collapseLabel, dragHandle, null);

    /// <summary>Places a non-modal sheet whose motion and positions are observable through its state.</summary>
    public static UiWidget BottomSheet(UiWidget content, Material3SheetState state,
        Material3StandaloneBottomSheetOptions? options = null, Action? onDismiss = null,
        string closeLabel = "Close sheet", string expandLabel = "Expand sheet", string collapseLabel = "Collapse sheet",
        UiWidget? dragHandle = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        return CreateBottomSheet(content, state.Binding, (options ?? new()) with
        {
            AllowHidden = state.Allows(Material3SheetValue.Hidden),
            SkipPartiallyExpanded = !state.Allows(Material3SheetValue.PartiallyExpanded),
            GestureThresholds = state.GestureThresholds ?? options?.GestureThresholds
        }, onDismiss, closeLabel, expandLabel, collapseLabel, dragHandle, state);
    }

    private static UiWidget CreateBottomSheet(UiWidget content, UiBinding<Material3SheetValue> state,
        Material3StandaloneBottomSheetOptions? options, Action? onDismiss, string closeLabel, string expandLabel,
        string collapseLabel, UiWidget? dragHandle, Material3SheetState? observed)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentException.ThrowIfNullOrWhiteSpace(closeLabel);
        ArgumentException.ThrowIfNullOrWhiteSpace(expandLabel);
        ArgumentException.ThrowIfNullOrWhiteSpace(collapseLabel);
        options ??= new();
        ArgumentException.ThrowIfNullOrWhiteSpace(options.AccessibilityLabel);
        if (options.MaxWidth is { } width && (!float.IsFinite(width) || width <= 0))
            throw new ArgumentOutOfRangeException(nameof(options), "A sheet width limit must be finite and positive.");
        ValidateSheetSurface(options.Surface);
        ValidateSheetGrip(options.ShowDragHandle, dragHandle, options.DragHandleTooltip);
        options.GestureThresholds?.Validate();
        var layout = new Material3BottomSheetOptions(PeekHeight: 0, MaxWidth: options.MaxWidth ?? 640,
            AllowHidden: options.AllowHidden, SkipPartiallyExpanded: options.SkipPartiallyExpanded, SwipeEnabled: options.SwipeEnabled,
            ShowDragHandle: options.ShowDragHandle, ReducedMotion: options.ReducedMotion,
            AccessibilityLabel: options.AccessibilityLabel, Surface: options.Surface ?? new(TonalElevation: 1),
            ContentInsets: options.ContentInsets)
        { GestureThresholds = options.GestureThresholds, DragHandleTooltip = options.DragHandleTooltip };
        observed?.EnsureAvailable();
        return new SheetPaneWidget(null, content, null, null, state, layout, expandLabel, collapseLabel, closeLabel,
            dragHandle, options, onDismiss, observed);
    }

    /// <summary>YAML binding values are hidden (0), partially expanded (1), and expanded (2).</summary>
    public static UiWidget BottomSheet(UiWidget content, UiBinding<int> state,
        Material3StandaloneBottomSheetOptions? options = null, Action? onDismiss = null,
        string closeLabel = "Close sheet", string expandLabel = "Expand sheet", string collapseLabel = "Collapse sheet",
        UiWidget? dragHandle = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        return BottomSheet(content, state.Map(static value => (Material3SheetValue)value, static (_, next) => (int)next),
            options, onDismiss, closeLabel, expandLabel, collapseLabel, dragHandle);
    }

    /// <summary>Shows the original fixed-height overlay using a Boolean binding.</summary>
    public static UiWidget BottomSheet(string title, UiBinding<bool> open, UiWidget content, float height = 320,
        string closeLabel = "Close")
    {
        ArgumentNullException.ThrowIfNull(open);
        return new UiOverlayDrawer<BottomSheetPresentation>(title, content,
            options: new(Position: UiDrawerPosition.Bottom, Extent: height, CloseLabel: closeLabel)) { Open = open };
    }

    private readonly struct BottomSheetPresentation : IUiDrawerPresentation
    {
        public static UiDialogMetrics Metrics => new(24, 12, 28, 0, 32);
        public static UiControlTypographyScope BeginBodyText(UiControlContext context) => default;
        public static UiVector2 MeasureTitle(UiControlContext context, string title)
            => context.MeasureTypography<UiRegularTypeface, SheetTitle>(title, wrap: true);
        public static void PaintTitle(UiControlContext context, string title, UiColor? color)
            => context.TypographyWrapped<UiRegularTypeface, SheetTitle>(title, color);
        public static UiBoxShadowOptions Shadow(UiControlContext context) => new(new(new(0, -2), 16, new(0, 0, 0, 40)));
        public static UiColor Background(UiControlContext context) => context.Theme.ForcedColors?.Canvas ?? context.Theme.PopupBg;
        public static UiColor Foreground(UiControlContext context) => context.Theme.Text;
        public static UiColor Backdrop(UiControlContext context) => ScrimColor(context.Theme);

        public static void PaintClose(UiControlContext context, UiRect bounds, UiButtonInteraction interaction)
        {
            var color = Foreground(context);
            if (interaction.Hovered || interaction.Held)
                context.Frame(bounds, Material3Theme.Blend(Background(context), color, interaction.Held ? .12f : .08f),
                    default, bounds.Height / 2, 0);
            var x = bounds.X + bounds.Width / 2;
            var y = bounds.Y + bounds.Height / 2;
            context.Line(new(x - 5, y - 5), new(x + 5, y + 5), color, 2);
            context.Line(new(x + 5, y - 5), new(x - 5, y + 5), color, 2);
            if (interaction.FocusVisible)
                context.FocusOutline(bounds, bounds.Height / 2);
        }
    }

    private readonly struct SheetTitle : IUiTypographyMetrics
    {
        public static bool CanRetainMeasurement => true;
        public static float FontSize => 22;
        public static float LineHeight => 28;
    }
}

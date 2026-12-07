using Duxel.Core;

namespace Duxel.Material3;

public static partial class Material
{
    public static UiWidget BasicAlertDialog(string title, UiBinding<bool> open, UiWidget content, float width = 360)
        => CreateAlert(title, open, content, [], width, lightDismiss: true);

    public static UiWidget AlertDialog(string title, UiBinding<bool> open, UiWidget content,
        string confirmLabel, Action onConfirm, string dismissLabel = "Cancel", float width = 360,
        bool dismissOnOutside = true)
    {
        ArgumentNullException.ThrowIfNull(open);
        ArgumentNullException.ThrowIfNull(onConfirm);
        return CreateAlert(title, open, content,
            [TextButton(dismissLabel, () => open.Value = false),
             TextButton(confirmLabel, () => { onConfirm(); open.Value = false; })], width, dismissOnOutside);
    }

    public static UiWidget ModalBottomSheet(string title, UiBinding<bool> open, UiWidget content, float height = 320,
        string closeLabel = "Close")
    {
        ArgumentNullException.ThrowIfNull(open);
        return new FixedModalBottomSheet(title, content, new(Position: UiDrawerPosition.Bottom, Extent: height, CloseLabel: closeLabel))
            { Open = open };
    }

    private sealed class FixedModalBottomSheet(string title, UiWidget content, UiDrawerOptions options)
        : UiOverlayDrawer<BottomSheetPresentation>(title, content, options: options)
    {
        internal override UiDrawerBackMotion? PredictiveBackMotion => new(0, 48, 24, false);
        internal override bool IsAdditionalDismissKey(UiKeyEvent key) => UiDrawerBackGesture.IsBackKey(key);
    }

    private static UiWidget CreateAlert(string title, UiBinding<bool> open, UiWidget content, UiWidget[] actions,
        float width, bool lightDismiss)
    {
        ArgumentNullException.ThrowIfNull(open);
        return new UiDialog<MaterialDialogPresentation>(title, content, actions,
            new(Type: UiDialogType.Alert, Width: width, LightDismiss: lightDismiss)) { Open = open };
    }

    private readonly struct MaterialDialogPresentation : IUiDialogPresentation
    {
        public static UiDialogMetrics Metrics => new(24, 16, 28, 0, 32);
        public static UiControlTypographyScope BeginBodyText(UiControlContext context) => default;

        public static UiVector2 MeasureTitle(UiControlContext context, string title)
            => context.MeasureTypography<UiRegularTypeface, DialogTitle>(title, wrap: true);

        public static void PaintTitle(UiControlContext context, string title, UiColor? color)
            => context.TypographyWrapped<UiRegularTypeface, DialogTitle>(title, color);

        public static UiColor Background(UiControlContext context)
            => context.Theme.ForcedColors?.Canvas ?? Material3Theme.Colors(context.Theme).SurfaceContainerHigh
                ?? Material3Theme.Colors(context.Theme).SurfaceContainer;

        public static UiColor Foreground(UiControlContext context)
            => context.Theme.ForcedColors?.CanvasText ?? Material3Theme.Colors(context.Theme).OnSurface;

        public static UiColor Backdrop(UiControlContext context) => BottomSheetPresentation.Backdrop(context);
        public static UiBoxShadowOptions Shadow(UiControlContext context) => new(new(new(0, 4), 16, new(0, 0, 0, 48)));
        public static void PaintClose(UiControlContext context, UiRect bounds, UiButtonInteraction interaction)
            => BottomSheetPresentation.PaintClose(context, bounds, interaction);
    }

    private readonly struct DialogTitle : IUiTypographyMetrics
    {
        public static bool CanRetainMeasurement => true;
        public static float FontSize => 24;
        public static float LineHeight => 32;
    }
}

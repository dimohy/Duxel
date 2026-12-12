using Duxel.Core;

namespace Duxel.Material3;

[UiDslOptions]
public sealed record Material3DatePickerDialogOptions(float Width = 360, float MaximumHeight = 568,
    bool DismissOnOutside = true, bool DismissOnEscape = true, bool DismissOnBack = true,
    bool MotionEnabled = true, UiColor? ContainerColor = null, float TonalElevation = 0, string? Description = null)
{
    [UiDslOptions]
    public Material3SurfaceCorners? Corners { get; init; }

    [UiDslOptions]
    public Material3SurfacePolygon? Polygon { get; init; }
}

public static partial class Material
{
    public static UiWidget DatePickerDialog(string title, UiBinding<bool> open, UiWidget picker,
        string confirmLabel, Action onConfirm, string dismissLabel = "Cancel", float width = 360)
    {
        ArgumentNullException.ThrowIfNull(open);
        ArgumentNullException.ThrowIfNull(onConfirm);
        return DatePickerDialog(title, open, picker, TextButton(confirmLabel, () =>
        {
            onConfirm();
            open.Value = false;
        }), TextButton(dismissLabel, () => open.Value = false), new(Width: width));
    }

    /// <summary>Displays date content and caller-owned action buttons inside a modal surface.</summary>
    /// <remarks>The title names the dialog for accessibility. Supply a visible heading through the content.
    /// A supplied dismissal callback controls whether the dialog closes.</remarks>
    public static UiWidget DatePickerDialog(string title, UiBinding<bool> open, UiWidget content, UiWidget confirmButton,
        UiWidget? dismissButton = null, Material3DatePickerDialogOptions? options = null, Action? onDismissRequest = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentNullException.ThrowIfNull(open);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(confirmButton);
        options ??= new();
        options.Corners?.Validate();
        if (options.Corners is not null && options.Polygon is not null)
            throw new ArgumentException("Specify corner radii or a dialog polygon.", nameof(options));
        if (!float.IsFinite(options.TonalElevation) || options.TonalElevation < 0)
            throw new ArgumentOutOfRangeException(nameof(options), "Tonal elevation must be finite and nonnegative.");
        var dialogOptions = new UiDialogOptions(Width: options.Width, MaximumHeight: options.MaximumHeight,
            LightDismiss: options.DismissOnOutside, MotionEnabled: options.MotionEnabled, Description: options.Description)
        {
            SuppressEscapeDismissal = !options.DismissOnEscape
        };
        dialogOptions.Validate();
        var body = new DateDialogBody(new(content), confirmButton, dismissButton, options.TonalElevation);
        return new UiDialog<PickerDialogPresentation>(title, body, dialogOptions)
        {
            Open = open,
            DismissRequested = onDismissRequest,
            DismissOnBack = options.DismissOnBack,
            ConfigureBodyHeight = body.ConfigureHeight,
            ResolveSurfaceStyle = (context, bounds) =>
            {
                var forced = context.Theme.ForcedColors;
                var colors = Material3Theme.Colors(context.Theme);
                var container = options.ContainerColor ?? (content as DatePickerSurface)?.Container
                    ?? colors.SurfaceContainerHigh ?? colors.SurfaceContainer;
                var background = forced?.Canvas ?? ElevatedSurfaceColor(colors, container,
                    AddSurfaceElevation(context.Immediate, options.TonalElevation));
                var foreground = forced?.CanvasText ?? SurfaceContentColor(colors, container, colors.OnSurface);
                return PickerDialogSurface(context, bounds, background, foreground, options.Corners, options.Polygon);
            }
        };
    }

    private sealed class DateDialogBody(UiSurfaceContent content, UiWidget confirm, UiWidget? dismiss, float elevation)
        : UiArrangedChildrenWidget([content, dismiss ?? Dux.SizedBox(), confirm], childKeys: ["content", "dismiss", "confirm"])
    {
        private float _maximumHeight;

        internal void ConfigureHeight(float height)
        {
            if (_maximumHeight == height) return;
            _maximumHeight = height;
            RequestRebuild();
        }

        protected override bool ShouldRenderChild(int index) => index != 1 || dismiss is not null;

        protected override UiVector2 ArrangeChildren(UiControlContext context, Span<UiRect> bounds)
        {
            const float endPadding = 6;
            const float bottomPadding = 8;
            const float actionGap = 8;
            var constraints = context.LayoutConstraints;
            var width = constraints.MaxWidth;
            var actionConstraints = new UiBoxConstraints(0, MathF.Max(0, width - endPadding), 0, float.PositiveInfinity);
            var yes = context.MeasureParentDataChild(confirm, null, actionConstraints);
            var no = dismiss is null ? default : context.MeasureParentDataChild(dismiss, null, actionConstraints);
            var stacked = dismiss is not null && yes.X + no.X + actionGap > actionConstraints.MaxWidth;
            var actionsHeight = stacked ? yes.Y + no.Y + actionGap : MathF.Max(yes.Y, no.Y);
            var heightLimit = MathF.Min(_maximumHeight, constraints.MaxHeight);
            var contentHeight = MathF.Max(0, heightLimit - actionsHeight - bottomPadding);
            var natural = context.MeasureParentDataChild(content.Child, null, new(width, width, 0, float.PositiveInfinity));
            var visibleContentHeight = MathF.Min(contentHeight, natural.Y);
            var size = constraints.Constrain(new(width, MathF.Min(heightLimit, visibleContentHeight + actionsHeight + bottomPadding)));
            context.MeasureParentDataChild(content, null, UiBoxConstraints.Tight(new(width, visibleContentHeight)));
            bounds[0] = new(0, 0, width, visibleContentHeight);

            var footerTop = MathF.Max(0, size.Y - actionsHeight - bottomPadding);
            UiRect AtEnd(float inset, float top, UiVector2 slot)
                => new(context.RightToLeft ? inset : width - inset - slot.X, top, slot.X, slot.Y);
            bounds[2] = AtEnd(endPadding, footerTop + (stacked ? 0 : (actionsHeight - yes.Y) / 2), yes);
            bounds[1] = stacked
                ? AtEnd(endPadding, footerTop + yes.Y + actionGap, no)
                : AtEnd(endPadding + yes.X + actionGap, footerTop + (actionsHeight - no.Y) / 2, no);
            return size;
        }

        protected override void RenderControl(UiImmediateContext ui)
        {
            using var scope = ui.BeginSurfaceTonalScope(AddSurfaceElevation(ui, elevation));
            base.RenderControl(ui);
        }
    }
}

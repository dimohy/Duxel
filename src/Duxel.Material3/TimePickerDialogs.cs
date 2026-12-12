using Duxel.Core;

namespace Duxel.Material3;

public enum Material3TimePickerDisplayMode { Picker, Input, Scroll }

[UiDslOptions]
public sealed record Material3TimePickerDialogOptions(float MaxWidth = 1024, float? MaximumHeight = null,
    bool DismissOnOutside = true, bool DismissOnEscape = true, bool MotionEnabled = true,
    UiColor? ContainerColor = null, string? Description = null)
{
    [UiDslOptions]
    public Material3SurfaceCorners? Corners { get; init; }

    [UiDslOptions]
    public Material3SurfacePolygon? Polygon { get; init; }

    /// <summary>Requests dismissal when the platform Back key or keyboard shortcut is received.</summary>
    [UiDslOptions]
    public bool DismissOnBack { get; init; } = true;

    internal void Validate()
    {
        Corners?.Validate();
        if (Corners is not null && Polygon is not null)
            throw new ArgumentException("Specify corner radii or a dialog polygon.", nameof(Polygon));
    }
}

public static partial class Material
{
    /// <summary>Recommended minimum viewport height for the clock dial. Use text entry on shorter viewports.</summary>
    public const float TimePickerMinimumViewportHeight = 300;

    private const float TimePickerDialogTonalElevation = 6;

    public static UiWidget TimePickerDialog(string title, UiBinding<bool> open, UiWidget picker, string confirmLabel,
        Action onConfirm, string dismissLabel = "Cancel", float width = 360)
        => TimeDialogWithLabels(false, title, open, picker, confirmLabel, onConfirm, dismissLabel, width);

    public static UiWidget VibrantTimePickerDialog(string title, UiBinding<bool> open, UiWidget picker, string confirmLabel,
        Action onConfirm, string dismissLabel = "Cancel", float width = 360)
        => TimeDialogWithLabels(true, title, open, picker, confirmLabel, onConfirm, dismissLabel, width);

    /// <summary>Shows a time picker with a visible title, an optional mode toggle and caller-owned actions.</summary>
    /// <remarks>When supplied, the dismiss callback must set <paramref name="open"/> to false to close the dialog.</remarks>
    public static UiWidget TimePickerDialog(string title, UiBinding<bool> open, UiWidget content, UiWidget confirmButton,
        UiWidget? dismissButton = null, UiWidget? modeToggleButton = null, UiWidget? titleContent = null,
        Material3TimePickerDialogOptions? options = null, Action? onDismissRequest = null)
        => CreateTimeDialog(false, title, open, content, confirmButton, dismissButton, modeToggleButton,
            titleContent ?? TimePickerDialogTitle(title), options, onDismissRequest);

    /// <summary>Shows a compact time picker with caller-owned actions and an accessible dialog name.</summary>
    /// <remarks>When supplied, the dismiss callback must set <paramref name="open"/> to false to close the dialog.</remarks>
    public static UiWidget VibrantTimePickerDialog(string title, UiBinding<bool> open, UiWidget content, UiWidget confirmButton,
        UiWidget? dismissButton = null, UiWidget? modeToggleButton = null,
        Material3TimePickerDialogOptions? options = null, Action? onDismissRequest = null)
        => CreateTimeDialog(true, title, open, content, confirmButton, dismissButton, modeToggleButton, null, options, onDismissRequest);

    public static UiWidget TimePickerDialogTitle(string title)
        => Dux.Padding(Text(title, Material3TextStyle.LabelMedium), new(0, 0, 0, 20));

    public static UiWidget TimePickerDialogTitle(Material3TimePickerDisplayMode mode)
        => TimePickerDialogTitle(mode switch
        {
            Material3TimePickerDisplayMode.Picker => "Select time",
            Material3TimePickerDisplayMode.Input => "Enter time",
            Material3TimePickerDisplayMode.Scroll => "Select time",
            _ => throw new ArgumentOutOfRangeException(nameof(mode))
        });

    /// <summary>Creates the footer button for changing between clock and keyboard input.</summary>
    public static UiWidget TimePickerDisplayModeToggle(Material3TimePickerDisplayMode mode, Action onClick, string? label = null)
        => mode switch
        {
            Material3TimePickerDisplayMode.Picker => TimeDialogToggle(Material3Symbol.Keyboard, label ?? "Switch to text input", onClick),
            Material3TimePickerDisplayMode.Input => TimeDialogToggle(Material3Symbol.Clock, label ?? "Switch to clock input", onClick),
            _ => throw new ArgumentOutOfRangeException(nameof(mode))
        };

    /// <summary>Creates the footer button for changing between scrolling and keyboard input.</summary>
    public static UiWidget TimePickerScrollDisplayModeToggle(Material3TimePickerDisplayMode mode, Action onClick, string? label = null)
        => mode switch
        {
            Material3TimePickerDisplayMode.Scroll => TimeDialogToggle(Material3Symbol.Keyboard, label ?? "Switch to text input", onClick),
            Material3TimePickerDisplayMode.Input => TimeDialogToggle(Material3Symbol.Scroll, label ?? "Switch to scroll input", onClick),
            _ => throw new ArgumentOutOfRangeException(nameof(mode))
        };

    private static UiWidget TimeDialogToggle(Material3Symbol symbol, string label, Action onClick)
        => PlainTooltip(IconButton(label, symbol, onClick), label);

    private static UiWidget TimeDialogWithLabels(bool vibrant, string title, UiBinding<bool> open, UiWidget picker,
        string confirmLabel, Action onConfirm, string dismissLabel, float width)
    {
        ArgumentNullException.ThrowIfNull(open);
        ArgumentNullException.ThrowIfNull(onConfirm);
        void Confirm()
        {
            onConfirm();
            open.Value = false;
        }
        void Dismiss() => open.Value = false;
        var options = new Material3TimePickerDialogOptions(MaxWidth: width);
        return vibrant
            ? VibrantTimePickerDialog(title, open, picker, FilledTonalButton(confirmLabel, Confirm),
                OutlinedButton(dismissLabel, Dismiss), options: options)
            : TimePickerDialog(title, open, picker, TextButton(confirmLabel, Confirm),
                TextButton(dismissLabel, Dismiss), options: options);
    }

    private static UiWidget CreateTimeDialog(bool vibrant, string title, UiBinding<bool> open, UiWidget content,
        UiWidget confirm, UiWidget? dismiss, UiWidget? toggle, UiWidget? titleContent,
        Material3TimePickerDialogOptions? options, Action? onDismissRequest)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentNullException.ThrowIfNull(open);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(confirm);
        options ??= new();
        options.Validate();
        var dialogOptions = new UiDialogOptions(Width: options.MaxWidth, MaximumHeight: options.MaximumHeight,
            LightDismiss: options.DismissOnOutside, MotionEnabled: options.MotionEnabled, Description: options.Description)
        {
            SuppressEscapeDismissal = !options.DismissOnEscape
        };
        dialogOptions.Validate();
        var body = new TimeDialogBody(vibrant, content, confirm, dismiss, toggle, titleContent);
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
                var container = options.ContainerColor
                    ?? (vibrant ? colors.SurfaceContainer : colors.SurfaceContainerHigh ?? colors.SurfaceContainer);
                var background = forced?.Canvas ?? ElevatedSurfaceColor(colors, container,
                    AddSurfaceElevation(context.Immediate, TimePickerDialogTonalElevation));
                var foreground = forced?.CanvasText ?? SurfaceContentColor(colors, container, colors.OnSurface);
                return PickerDialogSurface(context, bounds, background, foreground, options.Corners, options.Polygon);
            }
        };
    }

    private static UiRoundedSurfaceStyle PickerDialogSurface(UiControlContext context, UiRect bounds,
        UiColor background, UiColor foreground, Material3SurfaceCorners? corners, Material3SurfacePolygon? polygon)
    {
        var useDefaultShape = polygon is null && corners is null;
        var themeShape = useDefaultShape ? Material3Theme.Shapes(context.Theme)?.ExtraLarge : null;
        var size = new UiVector2(bounds.Width, bounds.Height);
        var radius = useDefaultShape && themeShape is null ? 28 : 0;
        return new(background, foreground, radius, default, default, RoundBottomCorners: true,
            BorderWidth: context.Theme.ForcedColors.HasValue ? 1 : 0,
            Polygon: polygon?.ForDirection(context.RightToLeft),
            Corners: corners?.Resolve(size, context.RightToLeft) ?? themeShape?.Resolve(size, context.RightToLeft),
            CutCorners: themeShape?.CutCorners == true);
    }

    private readonly struct PickerDialogPresentation : IUiDialogPresentation
    {
        public static UiDialogMetrics Metrics => default;
        public static UiControlTypographyScope BeginBodyText(UiControlContext context) => default;
        public static UiVector2 MeasureTitle(UiControlContext context, string title) => default;
        public static void PaintTitle(UiControlContext context, string title, UiColor? color) { }
        public static UiColor Background(UiControlContext context) => MaterialDialogPresentation.Background(context);
        public static UiColor Foreground(UiControlContext context) => MaterialDialogPresentation.Foreground(context);
        public static UiColor Backdrop(UiControlContext context) => MaterialDialogPresentation.Backdrop(context);
        public static UiBoxShadowOptions Shadow(UiControlContext context) => default;
        public static void PaintClose(UiControlContext context, UiRect bounds, UiButtonInteraction interaction) { }
    }

    private sealed class TimeDialogBody(bool vibrant, UiWidget content, UiWidget confirm, UiWidget? dismiss,
        UiWidget? toggle, UiWidget? title)
        : UiArrangedChildrenWidget([title ?? Dux.SizedBox(), content, toggle ?? Dux.SizedBox(), dismiss ?? Dux.SizedBox(), confirm],
            childKeys: ["title", "content", "mode", "dismiss", "confirm"])
    {
        private const float ActionGap = 8;
        private const float MinLandscapeContentHeight = 200;
        private float _maximumHeight;

        internal void ConfigureHeight(float height)
        {
            if (_maximumHeight == height)
                return;
            _maximumHeight = height;
            RequestRebuild();
        }

        protected override bool ShouldRenderChild(int index)
            => index switch { 0 => title is not null, 2 => toggle is not null, 3 => dismiss is not null, _ => true };

        protected override void RenderControl(UiImmediateContext ui)
        {
            using var elevation = ui.BeginSurfaceTonalScope(AddSurfaceElevation(ui, TimePickerDialogTonalElevation));
            base.RenderControl(ui);
        }

        protected override UiVector2 ArrangeChildren(UiControlContext context, Span<UiRect> bounds)
        {
            var constraints = context.LayoutConstraints;
            var padding = vibrant ? 12f : 24f;
            float InnerWidth(float inset) => MathF.Max(0, constraints.MaxWidth - 2 * inset);
            UiVector2 Measure(int index, float maxWidth)
                => ShouldRenderChild(index)
                    ? context.MeasureParentDataChild(Children[index], null, new(0, maxWidth, 0, float.PositiveInfinity))
                    : default;

            var picker = Measure(1, InnerWidth(padding));
            var landscape = picker.X > picker.Y && picker.Y >= MinLandscapeContentHeight;
            if (vibrant && landscape)
            {
                var landscapePicker = Measure(1, InnerWidth(24));
                if (landscapePicker.X > landscapePicker.Y && landscapePicker.Y >= MinLandscapeContentHeight)
                {
                    padding = 24;
                    picker = landscapePicker;
                }
                else
                    landscape = false;
            }

            var maximumWidth = InnerWidth(padding);
            var titleSize = Measure(0, maximumWidth);
            var confirmSize = Measure(4, maximumWidth);
            var dismissSize = Measure(3, maximumWidth);
            var toggleSize = Measure(2, maximumWidth);
            var hasDismiss = ShouldRenderChild(3);
            var hasToggle = ShouldRenderChild(2);
            var endWidth = confirmSize.X + (hasDismiss ? ActionGap + dismissSize.X : 0);
            var inlineWidth = endWidth + (hasToggle ? ActionGap + toggleSize.X : 0);
            var separateDismiss = hasDismiss && endWidth > maximumWidth;
            var separateToggle = hasToggle && inlineWidth > maximumWidth;
            var actionWidth = separateDismiss ? MathF.Max(dismissSize.X, confirmSize.X) : endWidth;
            if (hasToggle)
                actionWidth = separateToggle ? MathF.Max(toggleSize.X, actionWidth) : inlineWidth;
            var lastRowHeight = MathF.Max(confirmSize.Y, MathF.Max(
                separateDismiss ? 0 : dismissSize.Y, separateToggle ? 0 : toggleSize.Y));
            var toggleRow = separateToggle ? toggleSize.Y + ActionGap : 0;
            var dismissRow = separateDismiss ? dismissSize.Y + ActionGap : 0;
            var footerHeight = toggleRow + dismissRow + lastRowHeight;

            var bodyWidth = MathF.Max(picker.X, MathF.Max(titleSize.X, actionWidth));
            var top = vibrant ? 12 : landscape ? 16 : 24;
            var gap = vibrant ? landscape ? 24 : 12 : landscape ? 4 : 0;
            var bottom = vibrant ? 12 : landscape ? 8 : 24;
            var naturalHeight = top + (landscape ? 0 : titleSize.Y) + picker.Y + gap + footerHeight + bottom;
            if (landscape)
                naturalHeight = MathF.Max(naturalHeight, _maximumHeight);
            var size = constraints.Constrain(new(bodyWidth + 2 * padding, naturalHeight));
            var availableHeight = MathF.Max(0, size.Y - picker.Y - gap - footerHeight - top - bottom);
            var pickerTop = landscape ? top + availableHeight / 2 : top + titleSize.Y;
            var footerTop = pickerTop + picker.Y + gap;
            if (landscape && !vibrant)
                footerTop += availableHeight / 2 - (size.Y >= 384 ? MathF.Min(16, availableHeight / 2) : 0);

            var rtl = context.RightToLeft;
            UiRect At(float x, float y, UiVector2 child)
                => new(rtl ? size.X - x - child.X : x, y, child.X, child.Y);
            bounds[0] = At(padding, 24, titleSize);
            bounds[1] = At((size.X - picker.X) / 2, pickerTop, picker);
            var lastRowTop = footerTop + toggleRow + dismissRow;
            var toggleTop = separateToggle ? footerTop : lastRowTop + (lastRowHeight - toggleSize.Y) / 2;
            var dismissTop = separateDismiss ? footerTop + toggleRow : lastRowTop + (lastRowHeight - dismissSize.Y) / 2;
            bounds[2] = At(padding, toggleTop, toggleSize);
            var confirmX = size.X - padding - confirmSize.X;
            var dismissX = separateDismiss ? size.X - padding - dismissSize.X : confirmX - ActionGap - dismissSize.X;
            bounds[3] = At(dismissX, dismissTop, dismissSize);
            bounds[4] = At(confirmX, lastRowTop + (lastRowHeight - confirmSize.Y) / 2, confirmSize);
            return size;
        }
    }
}

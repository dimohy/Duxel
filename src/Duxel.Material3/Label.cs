using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Placement and optional caret for a passive Material label.</summary>
[UiDslOptions]
public sealed record Material3LabelOptions(
    Material3TooltipAnchorPosition AnchorPosition = Material3TooltipAnchorPosition.Above,
    float Gap = 4, bool WithCaret = false, UiColor? CaretColor = null)
{
    [UiDslOptions]
    public Material3TooltipCaretSize? CaretSize { get; init; }

    [UiDslOptions]
    public UiPopupPositionProvider? PositionProvider { get; init; }

    /// <summary>Suppresses automatic announcements while keeping the label available to accessibility tools.</summary>
    [UiDslOptions]
    public bool DisableAnnouncement { get; init; }

    /// <summary>Draws a custom caret using the measured body and caret coordinates.</summary>
    public Action<UiControlContext, UiPopupLayout>? PaintCaret { get; init; }
}

public static partial class Material
{
    private const float LabelCornerRadius = 4;
    private static readonly UiPopupPositionProvider DefaultLabelPlacement =
        MaterialTooltipPlacement.Resolve(null, Material3TooltipAnchorPosition.Above)!;

    /// <summary>Places an inverse-color label above a target while hovered or held, or displays it persistently.</summary>
    public static UiWidget Label(UiWidget content, string label, bool isPersistent = false)
        => CreateLabel(content, CreateLabelSurface(label), isPersistent, label, null, null, LabelCornerRadius);

    /// <summary>Shows a label during any active hover, press or drag from the given source.</summary>
    public static UiWidget Label(UiWidget content, string label, UiInteractionSource interactionSource, bool isPersistent = false)
    {
        ArgumentNullException.ThrowIfNull(interactionSource);
        return CreateLabel(content, CreateLabelSurface(label), isPersistent, label, interactionSource, null, LabelCornerRadius);
    }

    /// <summary>Places a text label with an optional caret that uses the label's default surface color.</summary>
    public static UiWidget Label(UiWidget content, string label, Material3LabelOptions options,
        bool isPersistent = false, UiInteractionSource? interactionSource = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        return CreateLabel(content, CreateLabelSurface(label), isPersistent, label, interactionSource, options, LabelCornerRadius);
    }

    private static UiWidget CreateLabelSurface(string label)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        return CreateLabelSurface(new UiText<AnchorLabelText>(label));
    }

    private static UiWidget CreateLabelSurface(UiWidget text) =>
        new UiContainerBox<UiBoxContainerLayout, AnchorLabelSurface>(text, new(Padding: new UiEdgeInsets(8, 4, 8, 4)));

    /// <summary>Places caller-supplied passive label content above the anchor.</summary>
    public static UiWidget Label(UiWidget content, UiWidget label, bool isPersistent = false, string? accessibleText = null)
        => CreateLabel(content, label, isPersistent, accessibleText, null, null, 0);

    /// <summary>Places passive caller content over an anchor controlled by an interaction source.</summary>
    public static UiWidget Label(UiWidget content, UiWidget label, UiInteractionSource interactionSource,
        bool isPersistent = false, string? accessibleText = null)
    {
        ArgumentNullException.ThrowIfNull(interactionSource);
        return CreateLabel(content, label, isPersistent, accessibleText, interactionSource, null, 0);
    }

    /// <summary>Anchors caller-supplied passive content with optional placement and caret styling.</summary>
    public static UiWidget Label(UiWidget content, UiWidget label, Material3LabelOptions options,
        bool isPersistent = false, string? accessibleText = null, UiInteractionSource? interactionSource = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        return CreateLabel(content, label, isPersistent, accessibleText, interactionSource, options, 0);
    }

    private static UiWidget CreateLabel(UiWidget anchor, UiWidget label, bool persistent, string? accessibilityText,
        UiInteractionSource? source, Material3LabelOptions? options, float cornerRadius)
    {
        var gap = options?.Gap ?? 4;
        if (!float.IsFinite(gap) || gap < 0)
            throw new ArgumentOutOfRangeException(nameof(options), "The label gap must be finite and nonnegative.");
        options?.CaretSize?.Validate();
        var withCaret = options is { WithCaret: true } or { CaretSize: not null } or { PaintCaret: not null };
        var positioning = new UiPopupPositioning
        {
            Position = UiPopupPosition.Above, Gap = gap,
            ArrowHeight = withCaret ? options?.CaretSize?.Height ?? 8 : 0,
            ArrowWidth = withCaret ? options?.CaretSize?.Width ?? 16 : null,
            ArrowPadding = cornerRadius
        };
        positioning.Validate();
        var placement = options is null ? DefaultLabelPlacement
            : MaterialTooltipPlacement.Resolve(options.PositionProvider, options.AnchorPosition);
        Action<UiControlContext, UiPopupLayout>? paintCaret = null;
        if (withCaret && options is { } configured)
        {
            var radius = cornerRadius;
            paintCaret = (context, layout) => PaintLabelCaret(context, layout, configured, radius);
        }
        UiAnnouncementPriority? announcementPriority = options?.DisableAnnouncement == true ? null : UiAnnouncementPriority.Assertive;
        if (announcementPriority is { } priority && !string.IsNullOrWhiteSpace(accessibilityText))
        {
            new UiAccessibilityAnnouncement(accessibilityText, nameof(Label), priority).Validate();
        }
        return new UiAnchoredLabel(anchor, label, source, persistent, accessibilityText, positioning, placement, paintCaret,
            announcementPriority, useDesktopPlacement: true, inferAccessibleText: true);
    }

    private static void PaintLabelCaret(UiControlContext context, UiPopupLayout layout, Material3LabelOptions options,
        float cornerRadius)
    {
        var body = layout.Bounds;
        var corners = new UiCornerRadii(cornerRadius, cornerRadius, cornerRadius, cornerRadius).Fit(new(body.Width, body.Height));
        if (layout.Arrow?.FitToEdge(body, corners) is not { } caret)
            return;
        if (options.PaintCaret is { } paint)
            paint(context, layout with { Arrow = caret });
        else
            context.Triangle(caret.BaseStart, caret.BaseEnd, caret.Tip, LabelFill(context, options.CaretColor));
    }

    private static UiColor LabelFill(UiControlContext context, UiColor? color = null)
    {
        ref readonly var colors = ref Material3Theme.Colors(context.Theme);
        return context.Theme.ForcedColors?.Canvas ?? color ?? colors.InverseSurface ?? colors.OnSurface;
    }

    private readonly struct AnchorLabelSurface : IUiContainerPresentation
    {
        public static void Paint(UiControlContext context, UiRect bounds)
        {
            var forced = context.Theme.ForcedColors;
            context.Frame(bounds, LabelFill(context), forced?.CanvasText ?? default, LabelCornerRadius, forced.HasValue ? 1 : 0);
        }
    }

    private readonly struct AnchorLabelText : IUiTextPresentation
    {
        public static bool CanRetainMeasurement => true;
        public static bool CanArrange => true;
        public static UiVector2 Measure(UiControlContext context, string text)
            => context.MeasureTypography<UiRegularTypeface, BodySmallScale>(text, wrap: true);
        public static void Render(UiControlContext context, string text, UiColor? color)
        {
            var colors = Material3Theme.Colors(context.Theme);
            context.TypographyWrapped<UiRegularTypeface, BodySmallScale>(text,
                color ?? context.Theme.ForcedColors?.CanvasText ?? colors.InverseOnSurface ?? colors.Surface);
        }
    }
}

using System.Runtime.InteropServices;
using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Overrides the container, content and outline colors of a segment in one state.</summary>
[UiDslOptions]
public sealed record Material3SegmentedButtonStateColors(UiColor? Container = null, UiColor? Content = null, UiColor? Border = null);

/// <summary>Per-state colors for enabled and disabled segments.</summary>
[UiDslOptions]
public sealed record Material3SegmentedButtonColors(Material3SegmentedButtonStateColors? Active = null,
    Material3SegmentedButtonStateColors? Inactive = null, Material3SegmentedButtonStateColors? DisabledActive = null,
    Material3SegmentedButtonStateColors? DisabledInactive = null);

/// <summary>Visual widgets owned by a segment. The segment's label still supplies its accessible name.</summary>
[UiDslOptions]
public sealed record Material3SegmentedButtonContent(UiWidget? Label = null, UiWidget? Icon = null)
{
    /// <summary>Replaces the fixed icon with visual widgets for the two selection states.</summary>
    [UiDslOptions]
    public Material3SegmentedButtonIconContent? Icons { get; init; }

    /// <summary>Gives the label widget its own pointer, keyboard and accessibility controls.</summary>
    [UiDslOptions]
    public bool InteractiveLabel { get; init; }

    /// <summary>Gives the current widget icon its own pointer, keyboard and accessibility controls.</summary>
    [UiDslOptions]
    public bool InteractiveIcon { get; init; }

    internal bool HasInteractiveContent => InteractiveLabel || InteractiveIcon;

    internal bool RetainsMeasurement => Label is not { RetainsMeasurement: false }
        && Icon is not { RetainsMeasurement: false } && Icons?.RetainsMeasurement != false;
}

/// <summary>Customizes a segment's face and its content spacing.</summary>
[UiDslOptions]
public sealed record Material3SegmentedButtonOptions(Material3SegmentedButtonColors? Colors = null,
    Material3SurfaceBorder? Border = null, Material3SurfaceCorners? Corners = null, float? CornerRadius = null,
    UiEdgeInsets? ContentPadding = null, Material3Symbol? Icon = null)
{
    /// <summary>State-specific icons in place of the default checkmark or a fixed leading icon.</summary>
    [UiDslOptions]
    public Material3SegmentedButtonIcons? Icons { get; init; }

    /// <summary>Uses a polygon in logical coordinates for the face, content clip and pointer target.</summary>
    [UiDslOptions]
    public Material3SurfacePolygon? Polygon { get; init; }

    /// <summary>Replaces the text or leading icons with custom visual widgets.</summary>
    [UiDslOptions]
    public Material3SegmentedButtonContent? Content { get; init; }
}

public static partial class Material
{
    private static readonly Material3SegmentedButtonOptions DefaultSegment = new();
    private static readonly UiEdgeInsets DefaultSegmentPadding = new(12, 8);
    private static readonly MaterialSegmentIcons DefaultSegmentIcons = new(UiMenuIcon.Create<CheckMark, CheckMark>(), default);

    /// <summary>Joins independently toggleable segments into an outlined row.</summary>
    public static UiWidget MultiChoiceSegmentedButtonRow(UiWidget[] segments, float width = 0)
        => MultiChoiceSegmentedButtonRow(segments, width, space: 1);

    /// <summary>Joins toggleable segments, overlapping adjacent outlines by the given logical distance.</summary>
    public static UiWidget MultiChoiceSegmentedButtonRow(UiWidget[] segments, float width, float space)
    {
        ArgumentNullException.ThrowIfNull(segments);
        if (!float.IsFinite(width) || width < 0)
            throw new ArgumentOutOfRangeException(nameof(width));
        if (!float.IsFinite(space) || space < 0)
            throw new ArgumentOutOfRangeException(nameof(space));
        if (segments.Length == 0 || segments.Any(static segment => segment is not MultiChoiceSegment { InRow: false }) ||
            segments.Distinct(ReferenceEqualityComparer.Instance).Count() != segments.Length)
            throw new ArgumentException("Supply distinct Material multi-choice segmented buttons that do not already belong to a row.", nameof(segments));

        var row = new MultiChoiceRow(segments, width, space);
        for (var index = 0; index < segments.Length; index++)
            ((MultiChoiceSegment)segments[index]).SetEdges(index == 0, index == segments.Length - 1);
        return row;
    }

    /// <summary>Creates one toggle for a multi-choice segmented row.</summary>
    public static UiWidget MultiChoiceSegmentedButton(string label, UiBinding<bool> selected, bool enabled = true,
        bool reducedMotion = false) => MultiChoiceSegmentedButton(label, selected, default(UiMenuIcon), enabled, reducedMotion);

    /// <summary>Creates a segment with a caller-supplied leading icon.</summary>
    public static UiWidget MultiChoiceSegmentedButton(string label, UiBinding<bool> selected, UiMenuIcon icon, bool enabled = true,
        bool reducedMotion = false) => CreateMultiChoiceSegment(label, selected, icon, DefaultSegment, enabled, reducedMotion, null);

    /// <summary>Creates a segment with independent state colors, border, corners and padding.</summary>
    public static UiWidget MultiChoiceSegmentedButton(string label, UiBinding<bool> selected, Material3SegmentedButtonOptions options,
        bool enabled = true, bool reducedMotion = false, UiInteractionSource? interactionSource = null)
        => CreateMultiChoiceSegment(label, selected, default, options, enabled, reducedMotion, interactionSource);

    /// <summary>Applies the segment's style to a button with a caller-supplied leading icon.</summary>
    public static UiWidget MultiChoiceSegmentedButton(string label, UiBinding<bool> selected, UiMenuIcon icon,
        Material3SegmentedButtonOptions options, bool enabled = true, bool reducedMotion = false, UiInteractionSource? interactionSource = null)
        => CreateMultiChoiceSegment(label, selected, icon, options, enabled, reducedMotion, interactionSource);

    private static UiWidget CreateMultiChoiceSegment(string label, UiBinding<bool> selected, UiMenuIcon icon,
        Material3SegmentedButtonOptions options, bool enabled, bool reducedMotion, UiInteractionSource? interactionSource)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentNullException.ThrowIfNull(selected);
        var icons = ResolveSegmentIcons(options, icon);
        return new MultiChoiceSegment(label, selected, options, icons, enabled, interactionSource)
        {
            ReducedMotion = reducedMotion,
            Content = new(default, IconOnly: options.Content?.Label is not null)
        };
    }

    internal static MaterialSegmentIcons ResolveSegmentIcons(Material3SegmentedButtonOptions options, UiMenuIcon icon)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (options.CornerRadius is { } radius && !ValidSurfaceDimension(radius))
            throw new ArgumentOutOfRangeException(nameof(options), "The corner radius must be finite and nonnegative.");
        if (options.Corners is not null && options.Polygon is not null ||
            options.CornerRadius.HasValue && (options.Corners is not null || options.Polygon is not null))
            throw new ArgumentException("Specify one segment outline.", nameof(options));
        if (options.Border is { } border && !ValidSurfaceDimension(border.Width))
            throw new ArgumentOutOfRangeException(nameof(options), "The border width must be finite and nonnegative.");
        options.Corners?.Validate();
        if (options.ContentPadding is { } padding)
            new UiContainerOptions(Padding: padding).Validate();
        if (options.Content is { InteractiveLabel: true, Label: null })
            throw new ArgumentException("An interactive segment label requires a label widget.", nameof(options));
        if (options.Content is { InteractiveIcon: true, Icon: null } interactive &&
            interactive.Icons is not ({ Active: not null } or { Inactive: not null }))
            throw new ArgumentException("An interactive icon requires a widget for at least one state.", nameof(options));
        if (options.Content is { Icon: not null } or { Icons: not null })
        {
            var content = options.Content;
            if (options.Icon.HasValue || options.Icons is not null || !icon.IsEmpty ||
                content is { Icon: not null, Icons: not null })
                throw new ArgumentException("Specify one icon source for the segment.", nameof(options));
            return new(default, default, Widgets: content.Icons);
        }
        if (options.Icons is { } states)
        {
            if (options.Icon.HasValue || !icon.IsEmpty)
                throw new ArgumentException("Specify one fixed icon or one set of state-specific icons.", nameof(options));
            return new(states.ActiveContent ?? (states.Active is { } active ? Symbol(active) : default),
                states.InactiveContent ?? (states.Inactive is { } inactive ? Symbol(inactive) : default));
        }
        if (options.Icon is { } symbol)
        {
            if (!icon.IsEmpty)
                throw new ArgumentException("Specify one leading icon.", nameof(options));
            icon = Symbol(symbol);
        }
        return SegmentIconsForFixedOrDefault(icon);
    }

    private static MaterialSegmentIcons SegmentIconsForFixedOrDefault(UiMenuIcon icon)
        => icon.IsEmpty ? DefaultSegmentIcons : new(icon, default, Fixed: true);

    private static void AddSegmentContent(List<UiKeyedWidget> slots, string key, Material3SegmentedButtonContent? content)
    {
        if (content?.Label is { } label)
            slots.Add(new(key + "/label", label));
        if (content?.Icon is { } icon)
            slots.Add(new(key + "/icon", icon));
        if (content?.Icons?.Active is { } active)
            slots.Add(new(key + "/active-icon", active));
        if (content?.Icons?.Inactive is { } inactive)
            slots.Add(new(key + "/inactive-icon", inactive));
    }

    private sealed class MultiChoiceRow(UiWidget[] children, float width, float space) : UiArrangedChildrenWidget(children)
    {
        private readonly (int Index, int Depth)[] _paintOrder = new (int, int)[children.Length];
        protected override bool CanRetainArrangement => true;

        protected override UiVector2 ArrangeChildren(UiControlContext context, Span<UiRect> bounds)
        {
            var limits = context.LayoutConstraints;
            var maxWidth = 0f;
            var maxHeight = 0f;
            for (var i = 0; i < bounds.Length; i++)
            {
                var measured = context.MeasureConstrained(Children[i], new(0, limits.MaxWidth, 0, limits.MaxHeight));
                maxWidth = MathF.Max(maxWidth, measured.X);
                maxHeight = MathF.Max(maxHeight, measured.Y);
                bounds[i] = new(0, 0, 0, measured.Y);
            }
            var count = bounds.Length;
            var naturalOverlap = count == 1 ? 0 : MathF.Min(space, maxWidth * .5f);
            var size = limits.Constrain(new(width > 0 ? width : maxWidth * count - naturalOverlap * (count - 1), maxHeight));
            var overlap = ResolveOverlap(size.X, count);
            var faceWidth = (size.X + overlap * (count - 1)) / count;
            var step = faceWidth - overlap;
            for (var i = 0; i < count; i++)
            {
                // Split the overlapping strips at their midpoints for disjoint hit and accessibility bounds.
                var start = step * i + (i == 0 ? 0 : overlap / 2);
                var end = i == count - 1 ? size.X : step * (i + 1) + overlap / 2;
                var height = bounds[i].Height;
                bounds[i] = new(context.RightToLeft ? size.X - end : start, (size.Y - height) / 2, end - start, height);
            }
            return size;
        }

        protected override void RenderArrangedChildren(UiImmediateContext ui, ReadOnlySpan<UiRect> layout, UiRect root)
        {
            var children = Children;
            var overlap = ResolveOverlap(root.Width, layout.Length);
            try
            {
                // Publish focus and accessibility in logical order before painting in visual depth order.
                foreach (var child in children)
                    ((MultiChoiceSegment)child).Overlap = overlap;
                base.RenderArrangedChildren(ui, layout, root);
                using var clip = ui.BeginControlClip(root);
                var count = 0;
                for (var index = 0; index < children.Length; index++)
                {
                    if (((MultiChoiceSegment)children[index]).PendingPaint is not { } paint)
                        continue;
                    InsertSegmentPaint(_paintOrder, count++, index, paint.Depth);
                }
                for (var position = 0; position < count; position++)
                {
                    var paint = ((MultiChoiceSegment)children[_paintOrder[position].Index]).PendingPaint!.Value;
                    using var typography = SegmentPresentation.BeginText(paint.Context, paint.Text.Length > 0);
                    SegmentPresentation.PaintFace(paint, overlap);
                }
            }
            finally
            {
                foreach (var child in children)
                    ((MultiChoiceSegment)child).PendingPaint = null;
            }
        }

        private float ResolveOverlap(float width, int count) => SegmentOverlap(width, count, space);
    }

    private static float SegmentOverlap(float width, int count, float space) => count <= 1 ? 0 : MathF.Min(space, width / (count + 1));

    private static void InsertSegmentPaint(Span<(int Index, int Depth)> order, int position, int index, int depth)
    {
        while (position > 0 && order[position - 1].Depth > depth)
        {
            order[position] = order[position - 1];
            position--;
        }
        order[position] = (index, depth);
    }

    private sealed class MultiChoiceSegment : MaterialPressToggle<SegmentToggleBehavior, SegmentPresentation>
    {
        private readonly bool _enabled;
        private readonly UiInteractionSource? _externalSource;
        private UiControlInteraction? _interactionSource;
        internal Material3SegmentedButtonOptions SegmentOptions { get; }
        internal MaterialSegmentIcons Icons { get; }
        internal MaterialSegmentIconMotion IconMotion;
        internal SegmentPolygonBand PolygonBand;
        internal SegmentPresentation.InteractiveLayout InteractiveSlots;
        internal float Overlap { get; set; }
        internal bool InRow { get; private set; }
        internal bool Leading { get; private set; } = true;
        internal bool Trailing { get; private set; } = true;
        internal SegmentPaint? PendingPaint { get; set; }

        internal MultiChoiceSegment(string label, UiBinding<bool> selected, Material3SegmentedButtonOptions options,
            MaterialSegmentIcons icons, bool enabled, UiInteractionSource? interactionSource) : base(label, selected)
        {
            SegmentOptions = options;
            Icons = icons;
            _enabled = enabled;
            _externalSource = interactionSource;
            if (options.Content is { } content)
            {
                var slots = new List<UiKeyedWidget>(2);
                AddSegmentContent(slots, "content", content);
                AdoptOwnedChildren(CollectionsMarshal.AsSpan(slots));
            }
        }

        protected override bool CanRetainMeasurement => SegmentOptions.Content?.RetainsMeasurement ?? true;

        internal void SetEdges(bool first, bool last)
        {
            Leading = first;
            Trailing = last;
            InRow = true;
            RequestRebuild();
        }

        protected override void RenderControl(UiImmediateContext ui)
        {
            if (!_enabled)
                ui.PushItemFlag(UiItemFlags.Disabled, true);
            try { base.RenderControl(ui); }
            finally { if (!_enabled) ui.PopItemFlag(); }
        }

        internal UiInteraction UpdateInteraction(UiControlContext context, UiButtonInteraction interaction)
            => _externalSource is null ? UiInteraction.None : (_interactionSource ??= new(_externalSource, RequestFrame))
                .Update(context.Immediate, interaction, context.IsEnabled && context.Immediate.IsHostWindowActive);

        internal int InteractionDepth(UiButtonInteraction interaction) =>
            _externalSource?.PressAndFocusCount ?? ((interaction.Held ? 1 : 0) + (interaction.Focused ? 1 : 0));

        protected override void OnDispose()
        {
            _interactionSource?.Dispose();
            IconMotion.Dispose();
            base.OnDispose();
        }
    }

    private readonly struct SegmentToggleBehavior : IUiButtonBehavior
    {
        public static bool AccessibilityFocus => UiReleaseButtonBehavior.AccessibilityFocus;

        public static UiButtonInteraction Process(UiControlContext context, string id, UiRect bounds)
        {
            var segment = (MultiChoiceSegment)context.PaintOwner!;
            var rtl = context.RightToLeft;
            var polygon = segment.SegmentOptions.Polygon?.ForDirection(rtl);
            var blocked = polygon is not null && !polygon.Contains(SegmentPresentation.SurfaceBounds(bounds,
                rtl ? segment.Trailing : segment.Leading, rtl ? segment.Leading : segment.Trailing, segment.Overlap),
                context.Immediate.GetMousePos());
            if (segment.SegmentOptions.Content is { HasInteractiveContent: true } content)
            {
                var label = content.Label is null ? UiImmediateContext.GetDisplayLabel(segment.Label) : string.Empty;
                segment.InteractiveSlots = SegmentPresentation.MeasureInteractiveSlots(context, bounds,
                    segment.SegmentOptions, segment.Icons, content, label, rtl, segment.Leading, segment.Trailing, segment.Overlap,
                    ref segment.PolygonBand);
                blocked |= segment.InteractiveSlots.ContainsPointer(context.Immediate, bounds, content, segment.Value.Value);
            }
            using var pointer = blocked ? new UiImmediateContext.LayoutPointerBlockScope(context.Immediate, true) : default;
            return UiReleaseButtonBehavior.Process(context, id, bounds);
        }
    }

    private struct SegmentPolygonBand
    {
        private UiPolygon? _polygon;
        private float _top, _bottom;
        private (float Start, float End) _interval;
        private bool _rightToLeft;

        internal (float Start, float End) Find(UiPolygon polygon, float top, float bottom, bool rightToLeft)
        {
            if (!ReferenceEquals(polygon, _polygon) || _top != top || _bottom != bottom || _rightToLeft != rightToLeft)
            {
                _interval = polygon.FindContentBand(top, bottom, preferRight: rightToLeft);
                (_polygon, _top, _bottom, _rightToLeft) = (polygon, top, bottom, rightToLeft);
            }
            return _interval;
        }
    }

    private readonly record struct SegmentPaint(MultiChoiceSegment Segment, UiControlContext Context, string Text, UiVector2 TextSize,
        UiRect Bounds, UiButtonInteraction Interaction, UiInteraction External, bool Selected, bool Enabled)
    {
        internal int Depth => (Selected ? 5 : 0) + Segment.InteractionDepth(Interaction);
    }

    private readonly record struct SegmentFace(UiRect Bounds, string Text, UiVector2 TextSize,
        Material3SegmentedButtonOptions Options, MaterialSegmentIcons Icons, UiButtonInteraction Interaction, UiInteraction External,
        bool Selected, bool Enabled, bool RightToLeft, bool Leading, bool Trailing, bool ReducedMotion,
        float Selection, float Overlap, UiVector2? Pointer = null);

    private readonly struct SegmentPresentation : IUiTogglePresentation
    {
        private const float IconSize = 18;
        private const float IconSlot = 26;
        private const float SurfaceInset = 4;

        public static bool CanRetainMeasurement => true;
        public static UiControlTypographyScope BeginText(UiControlContext context, bool hasText)
            => context.BeginTypography<UiSemiboldTypeface, LabelLargeScale>(hasText);
        public static UiToggleLayout Measure(UiControlContext context, UiVector2 textSize, bool hasLabel)
        {
            var segment = (MultiChoiceSegment)context.PaintOwner!;
            return new(MeasureFace(context, textSize, segment.SegmentOptions, segment.Icons.HasIcon), default, default);
        }

        internal static UiVector2 MeasureFace(UiControlContext context, UiVector2 textSize, Material3SegmentedButtonOptions options, bool hasIcon)
        {
            var padding = options.ContentPadding ?? DefaultSegmentPadding;
            var icon = default(UiVector2);
            var reserve = hasIcon ? IconSlot : 0;
            if (options.Content is { } content)
            {
                var constraints = context.LayoutConstraints;
                var available = new UiVector2(MathF.Max(0, constraints.MaxWidth - padding.Left - padding.Right),
                    MathF.Max(0, constraints.MaxHeight - padding.Top - padding.Bottom - 2 * SurfaceInset));
                if (content.Icon is { } iconWidget)
                {
                    icon = context.Immediate.MeasureClippedLayoutDecoration(iconWidget, UiBoxConstraints.Loose(available));
                    reserve = icon.X > 0 && icon.Y > 0 ? icon.X + (IconSlot - IconSize) : 0;
                }
                else if (content.Icons is { } stateIcons)
                {
                    icon = MeasureIcons(context.Immediate, stateIcons, available).Extent;
                    reserve = icon.X > 0 ? icon.X + (IconSlot - IconSize) : 0;
                }
                if (content.Label is { } labelWidget)
                    textSize = context.Immediate.MeasureClippedLayoutDecoration(labelWidget,
                        UiBoxConstraints.Loose(new(MathF.Max(0, available.X - reserve), available.Y)));
            }
            return new(MathF.Max(80, textSize.X + padding.Left + padding.Right + reserve),
                MathF.Max(48, MathF.Max(textSize.Y, icon.Y) + padding.Top + padding.Bottom + 2 * SurfaceInset));
        }
        public static UiToggleLayout Arrange(UiControlContext context, UiToggleLayout layout, UiVector2 allocatedSize)
            => layout with { Size = allocatedSize };

        public static (string Text, UiVector2 Size) PrepareLabel(UiControlContext context, string text, UiVector2 natural, float maxWidth)
        {
            var segment = (MultiChoiceSegment)context.PaintOwner!;
            return FitLabel(context, text, natural, maxWidth, segment.SegmentOptions, segment.Icons.HasIcon);
        }

        internal static (string Text, UiVector2 Size) FitLabel(UiControlContext context, string text, UiVector2 natural,
            float maxWidth, Material3SegmentedButtonOptions options, bool hasIcon)
        {
            var padding = options.ContentPadding ?? DefaultSegmentPadding;
            if (options.Content is { Icon: not null } or { Icons: not null })
                return (text, natural); // The icon widget's own width determines the remaining label box.
            var available = MathF.Max(0, maxWidth - padding.Left - padding.Right);
            var width = hasIcon && available >= IconSlot + 12 ? available - IconSlot : available;
            return natural.X <= width ? (text, natural) : context.FitTextWithEllipsis(text, width);
        }

        public static void Paint(UiControlContext context, string text, UiVector2 textSize, UiRect bounds,
            UiToggleLayout layout, UiButtonInteraction interaction, bool? value)
        {
            var segment = (MultiChoiceSegment)context.PaintOwner!;
            var paint = new SegmentPaint(segment, context, text, textSize, bounds, interaction,
                segment.UpdateInteraction(context, interaction), value is true, context.IsEnabled);
            if (segment.InRow)
                segment.PendingPaint = paint;
            else
                PaintFace(paint, overlap: 0);
        }

        internal static void PaintFace(SegmentPaint paint, float overlap)
        {
            var context = paint.Context;
            var segment = paint.Segment;
            var reducedMotion = context.ReducedToggleMotion || context.Immediate.HostPrefersReducedMotion || context.Theme.ForcedColors.HasValue;
            var selection = reducedMotion ? paint.Selected ? 1 : 0 : context.AnimateSelection(paint.Selected);
            var face = new SegmentFace(paint.Bounds, paint.Text, paint.TextSize, segment.SegmentOptions, segment.Icons,
                paint.Interaction, paint.External, paint.Selected, paint.Enabled, context.RightToLeft, segment.Leading, segment.Trailing,
                reducedMotion, selection, overlap);
            DrawFace(context, face, ref ((IMaterialRippleHost)segment).Ripple, ref segment.IconMotion, ref segment.PolygonBand);
            if (segment.SegmentOptions.Content is { HasInteractiveContent: true } content && context.MotionKey is { } id)
                RenderInteractiveSlots(context, content, segment.InteractiveSlots, id, id, segment.SegmentOptions,
                    paint.Enabled, paint.Selected, face.RightToLeft, reducedMotion, segment.Icons, ref segment.IconMotion);
        }

        internal static UiRect SurfaceBounds(UiRect bounds, bool leftEdge, bool rightEdge, float overlap)
        {
            var leftExtra = leftEdge ? 0 : overlap / 2;
            var rightExtra = rightEdge ? 0 : overlap / 2;
            return new(bounds.X - leftExtra, bounds.Y + SurfaceInset, bounds.Width + leftExtra + rightExtra,
                MathF.Max(0, bounds.Height - 2 * SurfaceInset));
        }

        private static UiCornerRadii ResolveCorners(Material3SegmentedButtonOptions options, UiRect surface,
            bool rtl, bool leftEdge, bool rightEdge)
        {
            var radius = MathF.Min(surface.Height / 2, leftEdge && rightEdge ? surface.Width / 2 : surface.Width);
            var size = new UiVector2(surface.Width, surface.Height);
            return options.Corners?.Resolve(size, rtl) ?? (options.CornerRadius is { } customRadius
                ? new UiCornerRadii(customRadius, customRadius, customRadius, customRadius).Fit(size)
                : new UiCornerRadii(leftEdge ? radius : 0, rightEdge ? radius : 0, rightEdge ? radius : 0, leftEdge ? radius : 0));
        }

        internal readonly record struct InteractiveLayout(UiRect Label, UiRect IconSlot, UiVector2 FixedIcon, WidgetIconSizes States)
        {
            internal UiRect IconBounds(bool selected) => Center(IconSlot, FixedIcon.X > 0 ? FixedIcon : selected ? States.Active : States.Inactive);

            internal bool ContainsPointer(UiImmediateContext ui, UiRect bounds, Material3SegmentedButtonContent content, bool selected) =>
                content.InteractiveLabel && ui.IsLayoutPointerInside(Label, bounds) ||
                content.InteractiveIcon && ui.IsLayoutPointerInside(IconBounds(selected), bounds);
        }

        internal static InteractiveLayout MeasureInteractiveSlots(UiControlContext context, UiRect bounds, Material3SegmentedButtonOptions options,
            MaterialSegmentIcons icons, Material3SegmentedButtonContent widgets, string text, bool rtl, bool leading, bool trailing,
            float overlap, ref SegmentPolygonBand band)
        {
            var leftEdge = rtl ? trailing : leading;
            var rightEdge = rtl ? leading : trailing;
            var surface = SurfaceBounds(bounds, leftEdge, rightEdge, overlap);
            if (surface.Width <= 0 || surface.Height <= 0)
                return default;
            var content = ResolveContentBounds(surface, ResolveCorners(options, surface, rtl, leftEdge, rightEdge),
                options.Polygon?.ForDirection(rtl), StrokeWidth(options, surface), options.ContentPadding ?? DefaultSegmentPadding,
                rtl, null, ref band);
            if (content.Width <= 0 || content.Height <= 0)
                return default;
            var gap = widgets.Label is not null || text.Length > 0 ? IconSlot - IconSize : 0;
            var allocation = MeasureIconSlots(context.Immediate, content, icons, widgets.Icon, gap);
            var available = MathF.Max(0, content.Width - allocation.Reserve);
            UiVector2 size;
            if (widgets.Label is { } label)
                size = context.Immediate.MeasureClippedLayoutDecoration(label, UiBoxConstraints.Loose(new(available, content.Height)));
            else
            {
                size = context.MeasureText(text);
                if (size.X > available)
                    size = context.FitTextWithEllipsis(text, available).Size;
            }
            var center = content.X + content.Width / 2;
            var labelCenter = center + (rtl ? -allocation.Reserve : allocation.Reserve) / 2;
            var labelBounds = new UiRect(labelCenter - size.X / 2, content.Y + (content.Height - size.Y) / 2, size.X, size.Y);
            var extent = allocation.FixedSize.X > 0 ? allocation.FixedSize : allocation.StateSizes.Extent;
            var halfGroup = (size.X + allocation.Reserve) / 2;
            var slot = new UiRect(rtl ? center + halfGroup - extent.X : center - halfGroup,
                content.Y + (content.Height - extent.Y) / 2, extent.X, extent.Y);
            return new(labelBounds, slot, allocation.FixedSize, allocation.StateSizes);
        }

        internal static bool RenderInteractiveSlots(UiControlContext context, Material3SegmentedButtonContent content,
            InteractiveLayout layout, string id, string focus, Material3SegmentedButtonOptions options, bool enabled, bool selected,
            bool rtl, bool reducedMotion, MaterialSegmentIcons icons, ref MaterialSegmentIconMotion motion)
        {
            var ui = context.Immediate;
            var ink = ContentInk(context.Theme, options, enabled, selected);
            ui.PushStyleColor(UiStyleColor.Text, ink);
            var restored = false;
            try
            {
                if (content.InteractiveIcon)
                    restored = RenderInteractiveIcons(context, content, layout, id, focus, ink, enabled, selected, rtl, reducedMotion, icons, ref motion);
                if (content is { InteractiveLabel: true, Label: { } label })
                    ui.RenderInteractiveLayoutSlot(label, layout.Label, id, enabled);
            }
            finally { ui.PopStyleColor(); }
            return restored;
        }

        private static bool RenderInteractiveIcons(UiControlContext context, Material3SegmentedButtonContent content,
            InteractiveLayout layout, string id, string focus, UiColor ink, bool enabled, bool selected, bool rtl,
            bool reducedMotion, MaterialSegmentIcons icons, ref MaterialSegmentIconMotion motion)
        {
            var ui = context.Immediate;
            var focusFallback = enabled ? focus : null;
            var bounds = layout.IconBounds(selected);
            if (content.Icon is { } fixedIcon)
                return ui.RenderStatefulLayoutSlot(fixedIcon, bounds, id, enabled, motion.Navigation, focusFallback);
            var states = icons.Widgets!;
            var live = selected ? states.Active : states.Inactive;
            var navigation = motion.Navigation;
            ui.PrepareStatefulLayoutSlot(live, bounds, enabled, navigation);
            var clip = context.ClipRect;
            var frame = motion.Update(ui, icons, selected,
                reducedMotion || layout.IconSlot.Width <= 0 || clip.Width <= 0 || clip.Height <= 0,
                Material3Theme.IsExpressive(context.Theme));
            using var slotClip = layout.IconSlot.Width > 0 && layout.IconSlot.Height > 0 ? context.Clip(layout.IconSlot) : default;
            if (selected)
                DrawStateIcon(ui, states.Inactive, layout.States.Inactive, layout.IconSlot, ink, enabled, rtl,
                    frame.InactiveOpacity, 1, false, ref motion);
            var opacity = selected ? frame.ActiveOpacity : frame.InactiveOpacity;
            var scale = selected ? frame.Scale : 1;
            UiLayoutSlotPaint? paint = live is not null && bounds.Width > 0 && bounds.Height > 0 && (opacity < 1 || scale != 1)
                ? new(motion.PaintGroup(selected), opacity, ScaleIcon(bounds, rtl, scale)) : null;
            var restored = ui.RenderStatefulLayoutSlot(live, bounds, id, enabled, navigation, focusFallback, paint);
            if (!selected)
                DrawStateIcon(ui, states.Active, layout.States.Active, layout.IconSlot, ink, enabled, rtl,
                    frame.ActiveOpacity, frame.Scale, true, ref motion);
            return restored;
        }

        private static UiColor ContentInk(UiTheme theme, Material3SegmentedButtonOptions options, bool enabled, bool selected)
        {
            if (theme.ForcedColors is { } system)
                return !enabled ? system.GrayText : selected ? system.HighlightText : system.CanvasText;
            var colors = Material3Theme.Colors(theme);
            var states = options.Colors;
            var state = selected ? enabled ? states?.Active : states?.DisabledActive : enabled ? states?.Inactive : states?.DisabledInactive;
            return state?.Content ?? (!enabled ? Material3Theme.WithOpacity(colors.OnSurface, .38f)
                : selected ? colors.OnSecondaryContainer ?? colors.OnPrimaryContainer : colors.OnSurface);
        }

        private static float StrokeWidth(Material3SegmentedButtonOptions options, UiRect surface) =>
            MathF.Min(options.Border?.Width ?? 1, MathF.Min(surface.Width, surface.Height) / 2);

        internal static void DrawFace(UiControlContext context, in SegmentFace face, ref MaterialRipple? ripple,
            ref MaterialSegmentIconMotion iconMotion, ref SegmentPolygonBand polygonBand)
        {
            var theme = context.Theme;
            var colors = Material3Theme.Colors(theme);
            var forced = theme.ForcedColors;
            var enabled = face.Enabled;
            var selected = face.Selected;
            var options = face.Options;
            var active = enabled ? options.Colors?.Active : options.Colors?.DisabledActive;
            var inactive = enabled ? options.Colors?.Inactive : options.Colors?.DisabledInactive;
            var state = selected ? active : inactive;
            var border = forced is { } system ? enabled ? system.CanvasText : system.GrayText
                : options.Border?.Color ?? state?.Border ?? (enabled ? colors.Outline : Material3Theme.WithOpacity(colors.Outline, .12f));
            var ink = ContentInk(theme, options, enabled, selected);
            var rtl = face.RightToLeft;
            var leftEdge = rtl ? face.Trailing : face.Leading;
            var rightEdge = rtl ? face.Leading : face.Trailing;
            var surface = SurfaceBounds(face.Bounds, leftEdge, rightEdge, face.Overlap);
            if (surface.Width <= 0 || surface.Height <= 0) return;
            var corners = ResolveCorners(options, surface, rtl, leftEdge, rightEdge);

            using var clip = context.Clip(surface);
            var selection = face.Selection;
            var fill = forced is { } contrast ? selected && enabled ? contrast.Highlight : contrast.Canvas
                : TransitionFill(inactive?.Container ?? default, active?.Container ?? colors.SecondaryContainer ?? colors.PrimaryContainer, selection);
            var stroke = StrokeWidth(options, surface);
            var polygon = options.Polygon?.ForDirection(rtl);
            var style = new UiRoundedSurfaceStyle(fill, ink, 0, default, default, RoundBottomCorners: true,
                Corners: polygon is null ? corners : null, Polygon: polygon);
            if (fill.Rgba >> 24 != 0)
                style.Paint(context, surface);
            MaterialRipple.Paint(ref ripple, context, surface, style, ink, face.Interaction, face.External, enabled,
                useFocusRing: true, reducedMotion: face.ReducedMotion, pointerPosition: face.Pointer, shapeBounds: surface);
            if (stroke > 0)
                style.PaintOutline(context, surface, border, stroke);
            using var contentClip = polygon is not null ? style.ClipContents(context, surface) : default;
            PaintLabel(context, face, surface, corners, ink, polygon, stroke, ref iconMotion, ref polygonBand);
        }

        private static UiColor TransitionFill(UiColor from, UiColor to, float progress)
        {
            if (progress <= 0) return from;
            if (progress >= 1) return to;
            var fromAlpha = (from.Rgba >> 24) * (1 - progress);
            var toAlpha = (to.Rgba >> 24) * progress;
            var alpha = fromAlpha + toAlpha;
            if (alpha == 0) return default;
            return Material3Theme.WithOpacity(Material3Theme.Blend(from, to, toAlpha / alpha), alpha / 255);
        }

        private static UiRect ResolveContentBounds(UiRect surface, UiCornerRadii corners, UiPolygon? polygon, float stroke,
            UiEdgeInsets padding, bool rtl, float? halfLine, ref SegmentPolygonBand polygonBand)
        {
            var innerHeight = MathF.Max(0, surface.Height - padding.Top - padding.Bottom);
            var centerY = padding.Top + innerHeight / 2;
            var half = halfLine ?? innerHeight / 2;
            var left = rtl ? padding.Right : padding.Left;
            var right = rtl ? padding.Left : padding.Right;
            if (polygon is not null)
            {
                var bandTop = Math.Clamp((centerY - half - stroke) / surface.Height, 0, 1);
                var bandBottom = Math.Clamp((centerY + half + stroke) / surface.Height, 0, 1);
                var (start, end) = polygonBand.Find(polygon, bandTop, bandBottom, rtl);
                left = MathF.Max(left, start * surface.Width + stroke);
                right = MathF.Max(right, (1 - end) * surface.Width + stroke);
            }
            else
            {
                var top = corners.RowInsets(Math.Clamp(centerY - half, 0, surface.Height), surface.Height);
                var bottom = corners.RowInsets(Math.Clamp(centerY + half, 0, surface.Height), surface.Height);
                left = MathF.Max(left, MathF.Max(top.Left, bottom.Left));
                right = MathF.Max(right, MathF.Max(top.Right, bottom.Right));
            }
            return new(surface.X + left, surface.Y + padding.Top, MathF.Max(0, surface.Width - left - right), innerHeight);
        }

        private static void PaintLabel(UiControlContext context, in SegmentFace face, UiRect surface, UiCornerRadii corners, UiColor ink,
            UiPolygon? polygon, float stroke, ref MaterialSegmentIconMotion motion, ref SegmentPolygonBand polygonBand)
        {
            var (text, textSize) = (face.Text, face.TextSize);
            var rtl = face.RightToLeft;
            var labelWidget = face.Options.Content?.Label;
            var iconWidget = face.Options.Content?.Icon;
            var stateIcons = face.Icons.Widgets;
            float? halfLine = labelWidget is not null || iconWidget is not null || stateIcons is not null
                ? null : MathF.Min(surface.Height / 2, MathF.Max(textSize.Y, face.Icons.HasIcon ? IconSize : 0) / 2);
            var content = ResolveContentBounds(surface, corners, polygon, stroke,
                face.Options.ContentPadding ?? DefaultSegmentPadding, rtl, halfLine, ref polygonBand);
            var width = content.Width;
            var innerHeight = content.Height;
            if (width <= 0 || innerHeight <= 0) return;
            var icons = face.Icons;
            var centerX = content.X + width / 2;
            var centerY = content.Y + innerHeight / 2;
            if (text.Length == 0 && labelWidget is null && icons.Fixed)
            {
                var half = MathF.Min(10, MathF.Min(width, innerHeight) / 2);
                icons.Active.Paint(context, new(centerX - half, centerY - half, 2 * half, 2 * half), ink, face.Interaction);
                return;
            }
            var gap = labelWidget is not null || text.Length > 0 ? IconSlot - IconSize : 0;
            var (reserve, roomForIcon, iconSize, widgetIcons) = MeasureIconSlots(context.Immediate, content, icons, iconWidget, gap);
            var clip = context.ClipRect;
            var frame = motion.Update(context.Immediate, icons, face.Selected,
                face.ReducedMotion || !roomForIcon || clip.Width <= 0 || clip.Height <= 0, Material3Theme.IsExpressive(context.Theme));
            if (iconSize.X > 0 && iconSize.Y > 0)
                frame = new(1, 1, 0, 1);
            if (labelWidget is not null)
                textSize = context.Immediate.MeasureClippedLayoutDecoration(labelWidget,
                    UiBoxConstraints.Loose(new(MathF.Max(0, width - reserve), innerHeight)));
            else if (textSize.X > width - reserve)
                (text, textSize) = context.FitTextWithEllipsis(text, width - reserve);
            var maxShift = MathF.Max(0, (width - textSize.X) / 2);
            var shift = Math.Clamp(reserve * frame.LabelOffset / 2, -maxShift, maxShift);
            var labelCenter = centerX + (rtl ? -shift : shift);
            var label = new UiRect(labelCenter - textSize.X / 2, centerY - textSize.Y / 2, textSize.X, textSize.Y);
            if (labelWidget is not null && face.Options.Content?.InteractiveLabel != true)
                DrawSlot(context.Immediate, labelWidget, label, ink, face.Enabled);
            else if (labelWidget is null)
                context.TypographyButtonText(text, label, textSize, ink);
            if (face.Options.Content?.InteractiveIcon == true)
                return;
            var halfGroup = (textSize.X + reserve) / 2;
            if (iconWidget is not null && iconSize.X > 0 && iconSize.Y > 0)
            {
                DrawSlot(context.Immediate, iconWidget, new(rtl ? centerX + halfGroup - iconSize.X : centerX - halfGroup,
                    centerY - iconSize.Y / 2, iconSize.X, iconSize.Y), ink, face.Enabled);
                return;
            }
            if (!roomForIcon || frame.ActiveOpacity <= 0 && frame.InactiveOpacity <= 0)
                return;
            if (stateIcons is not null)
            {
                var extent = widgetIcons.Extent;
                var slot = new UiRect(rtl ? centerX + halfGroup - extent.X : centerX - halfGroup,
                    centerY - extent.Y / 2, extent.X, extent.Y);
                using var slotClip = context.Clip(slot);
                DrawStateIcon(context.Immediate, stateIcons.Inactive, widgetIcons.Inactive, slot, ink,
                    face.Enabled, rtl, frame.InactiveOpacity, 1, false, ref motion);
                DrawStateIcon(context.Immediate, stateIcons.Active, widgetIcons.Active, slot, ink,
                    face.Enabled, rtl, frame.ActiveOpacity, frame.Scale, true, ref motion);
                return;
            }
            var iconBounds = new UiRect(rtl ? centerX + halfGroup - IconSize : centerX - halfGroup,
                centerY - IconSize / 2, IconSize, IconSize);
            if (frame.InactiveOpacity > 0)
                icons.Inactive.Paint(context, iconBounds, Material3Theme.WithOpacity(ink, frame.InactiveOpacity), face.Interaction);
            if (frame.ActiveOpacity > 0 && frame.Scale > 0)
            {
                using var iconClip = context.Clip(iconBounds);
                var size = IconSize * frame.Scale;
                var scaled = new UiRect(iconBounds.X + (rtl ? IconSize - size : 0), iconBounds.Y + IconSize - size, size, size);
                icons.Active.Paint(context, scaled, Material3Theme.WithOpacity(ink, frame.ActiveOpacity), face.Interaction);
            }
        }

        internal readonly record struct WidgetIconSizes(UiVector2 Active, UiVector2 Inactive)
        {
            internal UiVector2 Extent => new(MathF.Max(Active.X, Inactive.X), MathF.Max(Active.Y, Inactive.Y));
        }

        private static (float Reserve, bool RoomForIcon, UiVector2 FixedSize, WidgetIconSizes StateSizes) MeasureIconSlots(
            UiImmediateContext ui, UiRect content, MaterialSegmentIcons icons, UiWidget? fixedIcon, float gap)
        {
            var width = MathF.Max(0, content.Width - (gap > 0 ? gap + 12 : 0));
            if (fixedIcon is not null)
            {
                var size = ui.MeasureClippedLayoutDecoration(fixedIcon, UiBoxConstraints.Loose(new(width, content.Height)));
                return (size.X > 0 && size.Y > 0 ? size.X + gap : 0, false, size, default);
            }
            if (icons.Widgets is { } stateIcons)
            {
                var sizes = MeasureIcons(ui, stateIcons, new(width, content.Height));
                return sizes.Extent.X > 0 ? (sizes.Extent.X + gap, true, default, sizes) : default;
            }
            return icons.HasIcon && content.Width >= IconSlot + 12 ? (IconSlot, true, default, default) : default;
        }

        private static WidgetIconSizes MeasureIcons(UiImmediateContext ui, Material3SegmentedButtonIconContent icons,
            UiVector2 available)
        {
            if (available.X <= 0 || available.Y <= 0)
                return default;
            var constraints = UiBoxConstraints.Loose(available);
            return new(Measure(icons.Active), Measure(icons.Inactive));

            UiVector2 Measure(UiWidget? widget)
            {
                var size = widget is null ? default : ui.MeasureClippedLayoutDecoration(widget, constraints);
                return size.X > 0 && size.Y > 0 ? size : default;
            }
        }

        private static void DrawStateIcon(UiImmediateContext ui, UiWidget? widget, UiVector2 size, UiRect slot,
            UiColor ink, bool enabled, bool rtl, float opacity, float scale, bool active, ref MaterialSegmentIconMotion motion)
        {
            if (widget is null || size.X <= 0 || opacity <= 0 || scale <= 0)
                return;
            var bounds = Center(slot, size);
            if (opacity == 1 && scale == 1)
            {
                DrawSlot(ui, widget, bounds, ink, enabled);
                return;
            }
            DrawSlot(ui, widget, bounds, ink, enabled, motion.PaintGroup(active), opacity, ScaleIcon(bounds, rtl, scale));
        }

        private static UiRect Center(UiRect slot, UiVector2 size)
            => new(slot.X + (slot.Width - size.X) / 2, slot.Y + (slot.Height - size.Y) / 2, size.X, size.Y);

        private static UiRect ScaleIcon(UiRect bounds, bool rtl, float scale)
            => new(bounds.X + (rtl ? bounds.Width * (1 - scale) : 0), bounds.Y + bounds.Height * (1 - scale),
                bounds.Width * scale, bounds.Height * scale);

        private static void DrawSlot(UiImmediateContext ui, UiWidget slot, UiRect bounds, UiColor ink, bool enabled,
            UiPaintGroup? paintGroup = null, float opacity = 1, UiRect destination = default)
        {
            if (bounds.Width <= 0 || bounds.Height <= 0)
                return;
            ui.PushStyleColor(UiStyleColor.Text, ink);
            if (!enabled)
                ui.PushItemFlag(UiItemFlags.Disabled, true);
            try
            {
                if (paintGroup is null)
                    ui.RenderLayoutDecoration(slot, bounds, clipOverflow: true);
                else
                    ui.RenderCompositedLayoutDecoration(slot, bounds, paintGroup, opacity, destination);
            }
            finally
            {
                if (!enabled)
                    ui.PopItemFlag();
                ui.PopStyleColor();
            }
        }
    }
}

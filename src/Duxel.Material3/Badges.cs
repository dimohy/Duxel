using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Colors for a Material 3 badge and its optional content.</summary>
[UiDslOptions]
public sealed record Material3BadgeOptions(UiColor? ContainerColor = null, UiColor? ContentColor = null);

public static partial class Material
{
    private static readonly Material3BadgeOptions DefaultBadgeOptions = new();

    public static UiWidget Badge(string text = "") => Badge(text, DefaultBadgeOptions);
    public static UiWidget Badge(Func<string> text) => Badge(text, DefaultBadgeOptions);
    public static UiWidget Badge(Material3BadgeOptions options) => Badge(string.Empty, options);

    public static UiWidget Badge(string text, Material3BadgeOptions options)
        => new MaterialBadge(options ?? throw new ArgumentNullException(nameof(options)), text: text);

    public static UiWidget Badge(Func<string> text, Material3BadgeOptions options)
        => new MaterialBadge(options ?? throw new ArgumentNullException(nameof(options)),
            getter: text ?? throw new ArgumentNullException(nameof(text)));

    /// <summary>Displays a widget inside a content badge.</summary>
    public static UiWidget Badge(UiWidget content, Material3BadgeOptions? options = null)
        => new MaterialBadge(options ?? DefaultBadgeOptions, child: content ?? throw new ArgumentNullException(nameof(content)));

    public static UiWidget BadgedBox(UiWidget content, UiWidget badge)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(badge);
        return new MaterialBadgedBox(content, badge);
    }

    private const float DotBadgeSize = 6;
    private const float ContentBadgeSize = 16;
    private const float BadgePadding = 4;

    private sealed class MaterialBadge : UiControlWidget
    {
        private readonly Material3BadgeOptions _options;
        private readonly string? _text;
        private readonly Func<string>? _getter;
        private readonly UiWidget? _child;

        internal MaterialBadge(Material3BadgeOptions options, string? text = null, Func<string>? getter = null, UiWidget? child = null)
        {
            _options = options;
            _text = text;
            _getter = getter;
            _child = child;
            if (child is not null)
                OwnChild("content", child);
        }

        protected override bool CanRetainMeasurement => _getter is null && (_child is null || CanRetainOwnedMeasurement(_child));

        protected override UiVector2 MeasureContent(UiControlContext context)
        {
            var text = _getter?.Invoke() ?? _text;
            using var typography = context.BeginTypography<UiSemiboldTypeface, LabelSmallScale>(_child is null && !string.IsNullOrEmpty(text));
            return MeasureBadge(context, text, out _, out _);
        }

        protected override void RenderControl(UiImmediateContext ui)
        {
            var context = new UiControlContext(ui);
            var text = _getter?.Invoke() ?? _text;
            using var typography = context.BeginTypography<UiSemiboldTypeface, LabelSmallScale>(_child is null && !string.IsNullOrEmpty(text));
            var size = context.ConstrainToLayout(MeasureBadge(context, text, out var childSize, out var block));
            var origin = ui.AllocateLayoutBox(size);
            if (size.X <= 0 || size.Y <= 0)
                return;
            var bounds = new UiRect(origin.X, origin.Y, size.X, size.Y);
            ref readonly var colors = ref Material3Theme.Colors(context.Theme);
            var container = _options.ContainerColor ?? colors.Error ?? colors.Primary;
            var inheritedInk = context.TextDefaults.Color ?? context.Theme.Text;
            var ink = _options.ContentColor ?? SurfaceContentColor(in colors, container, inheritedInk);
            var forced = context.Theme.ForcedColors;
            var radius = MathF.Min(size.X, size.Y) / 2;
            context.Frame(bounds, forced?.Highlight ?? container, default, radius, 0);
            if (_child is null && block.LineCount == 0)
                return;

            var actualInk = forced?.HighlightText ?? ink;
            using var clip = context.RoundedClip(bounds, radius);
            if (_child is { } child)
            {
                var inner = new UiRect(bounds.X + (bounds.Width - childSize.X) / 2,
                    bounds.Y + (bounds.Height - childSize.Y) / 2, childSize.X, childSize.Y);
                using var defaults = ui.BeginTextDefaults(ToTextDefaults(Material3TextStyle.LabelSmall) with { Color = actualInk });
                ui.PushStyleColor(UiStyleColor.Text, actualInk);
                try { ui.RenderClippedLayoutChild(child, inner, bounds); }
                finally { ui.PopStyleColor(); }
            }
            else
            {
                var textBounds = bounds with { Y = bounds.Y + (bounds.Height - block.Size.Y) / 2, Height = block.Size.Y };
                context.TypographyTextBlock(block, textBounds, actualInk, UiItemHorizontalAlign.Center);
            }
        }

        private UiVector2 MeasureBadge(UiControlContext context, string? text, out UiVector2 childSize, out UiControlTextBlock block)
        {
            childSize = default;
            block = default;
            if (_child is { } child)
            {
                var constraints = context.LayoutConstraints;
                using var defaults = context.BeginTextDefaults(ToTextDefaults(Material3TextStyle.LabelSmall));
                childSize = context.Immediate.MeasureClippedLayoutDecoration(child,
                    new(0, MathF.Max(0, constraints.MaxWidth - 2 * BadgePadding), 0, constraints.MaxHeight));
            }
            else
            {
                if (string.IsNullOrEmpty(text))
                    return new(DotBadgeSize, DotBadgeSize);
                block = context.MeasureTextBlock(text);
            }
            var size = _child is null ? block.Size : childSize;
            return new(MathF.Max(ContentBadgeSize, size.X + 2 * BadgePadding), MathF.Max(ContentBadgeSize, size.Y));
        }
    }

    private sealed class MaterialBadgedBox(UiWidget anchor, UiWidget badge) : UiMultiChildWidget([anchor, badge], childKeys: ["anchor", "badge"])
    {
        private UiRetainedLayout<UiVector2>? _anchorLayout;

        internal override bool AllowsVisualOverflow => true;
        protected override bool CanRetainMeasurement => CanRetainOwnedMeasurement(Children[0]);
        internal override void InvalidateRetainedMeasurement() => _anchorLayout?.Invalidate();

        protected override UiVector2 MeasureContent(UiControlContext context)
            => MeasureOwnedChild(this, Children[0], context, context.LayoutConstraints, ref _anchorLayout, render: false);

        internal override UiVector2? InteractiveContentOffset(UiVector2 size, bool rightToLeft)
            => Children[0].GetInteractiveContentOffset(size, rightToLeft);

        protected override void RenderControl(UiImmediateContext ui)
        {
            var context = new UiControlContext(ui);
            var constraints = context.LayoutConstraints;
            var size = MeasureOwnedChild(this, Children[0], context, constraints, ref _anchorLayout, render: true);
            var clip = context.ClipRect;
            // The allocated box belongs to the anchor. A badge can be larger than that box.
            var badgeSize = context.MeasureConstrained(Children[1], new(0, clip.Width, 0, clip.Height));
            var origin = ui.AllocateLayoutBox(size);
            var root = new UiRect(origin.X, origin.Y, size.X, size.Y);
            ui.RenderParentDataChild(Children[0], null, root, root);

            if (badgeSize.X > 0 && badgeSize.Y > 0)
            {
                var hasContent = badgeSize.X > DotBadgeSize;
                var horizontalOverlap = hasContent ? 12 : 6;
                var verticalOverlap = hasContent ? 14 : 6;
                var x = context.RightToLeft ? root.X + horizontalOverlap - badgeSize.X : root.X + root.Width - horizontalOverlap;
                var bounds = new UiRect(x, root.Y + verticalOverlap - badgeSize.Y, badgeSize.X, badgeSize.Y);
                ui.RenderParentDataChild(Children[1], null, bounds, clip);
            }
            ui.FinishLayoutBox(origin, size);
        }
    }
}

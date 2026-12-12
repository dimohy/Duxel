using Duxel.Core;

namespace Duxel.Material3;

public static partial class Material
{
    private sealed class AlertDialogBody : UiArrangedChildrenWidget
    {
        private const int Icon = 0, Title = 1, Text = 2, Dismiss = 3, Confirm = 4;
        private const float HeaderGap = 16;
        private const float ActionGap = 8;
        private readonly Material3AlertDialogOptions _options;
        private readonly bool[] _visible;
        private readonly UiSurfaceContent? _text;
        private float _heightLimit;

        internal AlertDialogBody(UiWidget? icon, UiWidget? title, UiWidget? text, UiWidget? dismiss, UiWidget confirm,
            Material3AlertDialogOptions options) : this(
                Slot(icon, null, options.IconContentColor, AlertInk.Icon),
                Slot(title, Material3TextStyle.HeadlineSmall, options.TitleContentColor, AlertInk.Title, options.PrecisionPointerSizing),
                text is null ? null : new UiSurfaceContent(Slot(text, Material3TextStyle.BodyMedium, options.TextContentColor, AlertInk.Text)!),
                Slot(dismiss, Material3TextStyle.LabelLarge, null, AlertInk.Action),
                Slot(confirm, Material3TextStyle.LabelLarge, null, AlertInk.Action)!, options)
        {
        }

        private AlertDialogBody(UiWidget? icon, UiWidget? title, UiSurfaceContent? text, UiWidget? dismiss,
            UiWidget confirm, Material3AlertDialogOptions options)
            : base([icon ?? Dux.SizedBox(), title ?? Dux.SizedBox(), (UiWidget?)text ?? Dux.SizedBox(),
                    dismiss ?? Dux.SizedBox(), confirm], childKeys: ["icon", "title", "text", "dismiss", "confirm"])
        {
            _options = options;
            _visible = [icon is not null, title is not null, text is not null, dismiss is not null, true];
            _text = text;
        }

        private static UiWidget? Slot(UiWidget? child, Material3TextStyle? role, UiColor? color, AlertInk ink,
            bool precisionTitle = false)
            => child is null ? null : new AlertDialogSlot(child, role, color, ink, precisionTitle);

        internal void ConfigureHeight(float height)
        {
            if (_heightLimit == height)
                return;
            _heightLimit = height;
            RequestRebuild();
        }

        protected override bool ShouldRenderChild(int index) => _visible[index];

        protected override UiVector2 ArrangeChildren(UiControlContext context, Span<UiRect> bounds)
        {
            var limits = context.LayoutConstraints;
            var compact = _options.PrecisionPointerSizing || Material3Theme.UsesPrecisionPointerSizing(context);
            var padding = MathF.Min(compact ? 20 : 24, limits.MaxWidth / 4);
            var maxContent = MathF.Max(0, limits.MaxWidth - 2 * padding);
            var icon = Measure(Icon, maxContent);
            var title = Measure(Title, maxContent);
            var text = Measure(Text, maxContent);
            var dismiss = Measure(Dismiss, maxContent);
            var confirm = Measure(Confirm, maxContent);
            var inlineActions = confirm.X + (_visible[Dismiss] ? dismiss.X + ActionGap : 0);
            var naturalWidth = 2 * padding + MathF.Max(MathF.Max(icon.X, title.X),
                MathF.Max(text.X, MathF.Min(inlineActions, maxContent)));
            var width = Math.Clamp(naturalWidth, limits.MinWidth, limits.MaxWidth);
            var innerWidth = width - 2 * padding;
            var stacked = _visible[Dismiss] && inlineActions > innerWidth;
            var actionHeight = stacked ? confirm.Y + ActionGap + dismiss.Y : MathF.Max(confirm.Y, dismiss.Y);
            var y = padding;
            bounds.Clear();
            if (_visible[Icon])
            {
                bounds[Icon] = new((width - icon.X) / 2, y, icon.X, icon.Y);
                y += icon.Y + HeaderGap;
            }
            if (_visible[Title])
            {
                bounds[Title] = new(_visible[Icon] ? (width - title.X) / 2 : AtStart(title.X), y, title.X, title.Y);
                y += title.Y + HeaderGap;
            }
            if (_text is not null)
            {
                var textGap = compact ? 16 : 24;
                var naturalHeight = innerWidth == maxContent ? text.Y : Measure(Text, innerWidth).Y;
                var remaining = MathF.Min(_heightLimit, limits.MaxHeight) - y - actionHeight - textGap - padding;
                var bodyHeight = MathF.Min(naturalHeight, MathF.Max(20, remaining));
                context.MeasureParentDataChild(_text, null, UiBoxConstraints.Tight(new(innerWidth, bodyHeight)));
                bounds[Text] = new(padding, y, innerWidth, bodyHeight);
                y += bodyHeight + textGap;
            }
            bounds[Confirm] = AtEnd(0, y + (stacked ? 0 : (actionHeight - confirm.Y) / 2), confirm);
            if (_visible[Dismiss])
                bounds[Dismiss] = stacked
                    ? AtEnd(0, y + confirm.Y + ActionGap, dismiss)
                    : AtEnd(confirm.X + ActionGap, y + (actionHeight - dismiss.Y) / 2, dismiss);
            return limits.Constrain(new(width, y + actionHeight + padding));

            UiVector2 Measure(int index, float available)
                => !_visible[index] ? default : context.MeasureParentDataChild(index == Text ? _text!.Child : Children[index],
                    null, new(0, available, 0, float.PositiveInfinity));
            float AtStart(float itemWidth) => context.RightToLeft ? width - padding - itemWidth : padding;
            UiRect AtEnd(float inset, float top, UiVector2 size)
                => new(context.RightToLeft ? padding + inset : width - padding - inset - size.X, top, size.X, size.Y);
        }

        protected override void RenderArrangedChildren(UiImmediateContext ui, ReadOnlySpan<UiRect> layout, UiRect root)
        {
            // Keyboard and accessibility order follows the visible reading order after wrapping.
            var stacked = _visible[Dismiss] && layout[Dismiss].Y > layout[Confirm].Y + layout[Confirm].Height;
            for (var index = Icon; index <= Confirm; index++)
            {
                var slot = stacked && index >= Dismiss ? Confirm + Dismiss - index : index;
                if (!_visible[slot])
                    continue;
                var bounds = layout[slot];
                ui.RenderParentDataChild(Children[slot], null, bounds with { X = root.X + bounds.X, Y = root.Y + bounds.Y }, root);
            }
        }

        protected override void RenderControl(UiImmediateContext ui)
        {
            using var elevation = ui.BeginSurfaceTonalScope(AddSurfaceElevation(ui, _options.TonalElevation));
            base.RenderControl(ui);
        }
    }

    private enum AlertInk { Icon, Title, Text, Action }

    private sealed class AlertDialogSlot(UiWidget child, Material3TextStyle? role, UiColor? color, AlertInk ink, bool precisionTitle)
        : UiContainerBox<UiBoxContainerLayout, UiPlainContainerPresentation>(child)
    {
        protected override UiVector2 MeasureContent(UiControlContext context)
        {
            using var scope = context.BeginTextDefaults(ResolveTypography(context));
            return base.MeasureContent(context);
        }

        protected override void RenderControl(UiImmediateContext ui)
        {
            var context = new UiControlContext(ui);
            var theme = context.Theme;
            var colors = Material3Theme.Colors(theme);
            var resolved = theme.ForcedColors?.CanvasText ?? color ?? (ink switch
            {
                AlertInk.Icon => colors.Secondary,
                AlertInk.Text => colors.OnSurfaceVariant ?? colors.OnSurface,
                AlertInk.Action => colors.Primary,
                _ => colors.OnSurface
            });
            using var scope = ui.BeginTextDefaults(ResolveTypography(context) with { Color = resolved });
            base.RenderControl(ui);
        }

        private UiTextDefaults ResolveTypography(UiControlContext context)
        {
            if (role is not { } textRole)
                return default;
            var theme = context.Theme;
            if (ink == AlertInk.Title && Material3Theme.UsesPrecisionPointerSizing(context))
                return ToTextDefaults(theme, textRole) with { FontSize = 20, LineHeight = 26 };
            if (!precisionTitle)
                return ToTextDefaults(theme, textRole);
            var compact = new UiTextDefaults(20, 26, UiTextWeight.Regular) { LetterSpacing = 0 };
            return Material3Theme.TextRole(theme, textRole)?.Merge(compact) ?? compact;
        }
    }
}

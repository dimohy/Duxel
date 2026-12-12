using Duxel.Core;

namespace Duxel.Material3;

public static partial class Material
{
    private static readonly UiBoxShadowOptions SnackbarShadow = MaterialSurfaceShadow(6);

    private sealed class SnackbarWidget : UiMultiChildWidget
    {
        private const float MaxWidth = 600;
        private const float StartPadding = 16;
        private const float EndPadding = 8;
        private const float FirstBaseline = 30;
        private const float LastBaselinePadding = 12;
        private const float LegacyVerticalPadding = 6;
        private const float UpdatedVerticalPadding = 14;
        private const float UpdatedActionBottomPadding = 4;
        private const float Radius = 4;

        private readonly int _actionIndex;
        private readonly int _dismissIndex;
        private readonly bool _separateAction;
        private readonly Material3SnackbarOptions _options;
        private readonly UiRetainedLayout<Layout> _retained = new();
        private UiBoxShadow? _shadow;

        internal SnackbarWidget(UiWidget text, UiWidget? action, UiWidget? dismiss, bool separateAction,
            Material3SnackbarOptions options)
            : base(action is null ? dismiss is null ? [text] : [text, dismiss]
                : dismiss is null ? [text, action] : [text, action, dismiss])
        {
            _actionIndex = action is null ? -1 : 1;
            _dismissIndex = dismiss is null ? -1 : action is null ? 1 : 2;
            _separateAction = separateAction && action is not null;
            _options = options;
        }

        internal override bool AllowsVisualOverflow => true;
        protected override bool CanRetainArrangement => true;
        protected override bool CanRetainMeasurement => _retained.IsValid;
        internal override void InvalidateRetainedMeasurement() => _retained.Invalidate();
        protected override UiVector2 MeasureContent(UiControlContext context)
        {
            var layout = MeasureLayout(context, render: false);
            context.SetMeasuredTextBaselines(layout.TextBaselines);
            return layout.Size;
        }

        private Layout MeasureLayout(UiControlContext context, bool render)
        {
            var allowed = context.CanRetainLayoutMeasurement;
            if (_retained.TryGet(context, render, out var layout, allowed))
                return layout;

            var attempt = _retained.Begin(context);
            var constraints = context.LayoutConstraints;
            var width = MathF.Max(constraints.MinWidth, MathF.Min(constraints.MaxWidth, MaxWidth));
            var start = MathF.Min(width, StartPadding);
            var controlEnd = _dismissIndex < 0 ? EndPadding : 0;
            var controlWidth = MathF.Max(0, width - start - controlEnd);
            var updated = _options.UseUpdatedLayout;
            var dismiss = MeasureSlot(context, _dismissIndex, controlWidth, constraints.MaxHeight, false, out _);
            var action = MeasureSlot(context, _actionIndex, MathF.Max(0, controlWidth - dismiss.X), constraints.MaxHeight,
                !updated && !_separateAction, out var actionBaselines);
            var controlsHeight = MathF.Max(action.Y, dismiss.Y);
            var controlsStart = start + controlWidth - dismiss.X - action.X;
            var availableText = _separateAction ? width - start - (updated ? StartPadding : EndPadding)
                : controlsStart - start - (_dismissIndex < 0 ? EndPadding : 0);
            var text = MeasureSlot(context, 0, MathF.Max(0, availableText), constraints.MaxHeight, true, out var textBaselines);
            var first = textBaselines.First.GetValueOrDefault();
            var multiLine = !updated && textBaselines is { First: not null, Last: { } last } && first != last;
            float messageTop;
            float sizeY;
            float actionTop;
            float dismissTop;
            if (_separateAction)
            {
                messageTop = updated ? UpdatedVerticalPadding : MathF.Max(0, FirstBaseline - first);
                var bottomTextPadding = updated ? UpdatedVerticalPadding
                    : MathF.Max(0, LastBaselinePadding - (text.Y - textBaselines.Last.GetValueOrDefault()));
                var controlsTop = messageTop + text.Y + bottomTextPadding;
                sizeY = Math.Clamp(controlsTop + controlsHeight + (updated ? UpdatedActionBottomPadding : 2),
                    constraints.MinHeight, constraints.MaxHeight);
                controlsTop = MathF.Min(controlsTop, MathF.Max(0, sizeY - controlsHeight));
                text = text with { Y = MathF.Min(text.Y, MathF.Max(0, controlsTop - messageTop)) };
                actionTop = updated ? controlsTop + (controlsHeight - action.Y) / 2 : controlsTop;
                dismissTop = updated ? controlsTop + (controlsHeight - dismiss.Y) / 2 : controlsTop;
            }
            else
            {
                var textHeight = multiLine ? MathF.Max(68, FirstBaseline - first + text.Y + LegacyVerticalPadding)
                    : MathF.Max(48, text.Y + 2 * (updated ? UpdatedVerticalPadding : LegacyVerticalPadding));
                sizeY = Math.Clamp(MathF.Max(textHeight, controlsHeight), constraints.MinHeight, constraints.MaxHeight);
                var maximumTextTop = MathF.Max(0, sizeY - text.Y);
                messageTop = multiLine ? Math.Clamp(FirstBaseline - first, 0, maximumTextTop) : maximumTextTop / 2;
                actionTop = (sizeY - action.Y) / 2;
                if (!updated && !multiLine)
                {
                    if (actionBaselines.First is not { } actionFirst)
                        actionTop = 0;
                    else if (textBaselines.First.HasValue)
                    {
                        // Keep both slots in the surface even when a tall action occupies the full height.
                        var maximumActionTop = MathF.Max(0, sizeY - action.Y);
                        actionTop = Math.Clamp(messageTop + first - actionFirst, 0, maximumActionTop);
                        messageTop = Math.Clamp(actionTop + actionFirst - first, 0, maximumTextTop);
                    }
                }
                dismissTop = (sizeY - dismiss.Y) / 2;
            }

            layout = new(new(width, sizeY), new(start, messageTop, text.X, text.Y),
                new(controlsStart, actionTop, action.X, action.Y),
                new(controlsStart + action.X, dismissTop, dismiss.X, dismiss.Y));
            layout = layout with { TextBaselines = textBaselines.Translate(messageTop) };
            _retained.Commit(context, attempt, layout, layout.Size, allowed && ChildrenRetainMeasurement);
            return layout;
        }

        private UiVector2 MeasureSlot(UiControlContext context, int index, float width, float maxHeight, bool measureBaselines,
            out UiTextBaselines baselines)
        {
            baselines = default;
            if (index < 0)
                return default;
            var constraints = new UiBoxConstraints(0, width, 0, maxHeight);
            return measureBaselines ? context.MeasureConstrained(Children[index], constraints, out baselines)
                : context.MeasureConstrained(Children[index], constraints);
        }

        protected override void RenderControl(UiImmediateContext ui)
        {
            var context = new UiControlContext(ui);
            var layout = MeasureLayout(context, render: true);
            var origin = ui.AllocateLayoutBox(layout.Size);
            var root = new UiRect(origin.X, origin.Y, layout.Size.X, layout.Size.Y);
            if (root.Width <= 0 || root.Height <= 0)
            {
                ui.FinishLayoutBox(origin, layout.Size);
                return;
            }
            var forced = context.Theme.ForcedColors;
            ref readonly var colors = ref Material3Theme.Colors(context.Theme);
            var background = forced?.Canvas ?? _options.ContainerColor ?? colors.InverseSurface ?? colors.OnSurface;
            var foreground = forced?.CanvasText ?? _options.ContentColor ?? colors.InverseOnSurface ?? colors.Surface;
            var actionInk = forced?.CanvasText ?? _options.ActionContentColor ?? colors.InversePrimary ?? colors.Primary;
            var dismissInk = forced?.CanvasText ?? _options.DismissActionContentColor ?? colors.InverseOnSurface ?? colors.Surface;
            var themeShape = _options is { CornerRadius: null, Corners: null, Polygon: null }
                ? Material3Theme.Shapes(context.Theme)?.ExtraSmall : null;
            var corners = _options.Corners?.Resolve(layout.Size, context.RightToLeft)
                ?? themeShape?.Resolve(layout.Size, context.RightToLeft);
            var cutCorners = themeShape?.CutCorners == true;
            var radius = corners is null && _options.Polygon is null ? _options.CornerRadius ?? Radius : 0;
            var shape = new UiRoundedSurfaceStyle(background, foreground, radius, SnackbarShadow, default, RoundBottomCorners: true,
                Polygon: _options.Polygon?.ForDirection(context.RightToLeft),
                Corners: corners, CutCorners: cutCorners);
            if (!forced.HasValue)
            {
                _shadow ??= new(SnackbarShadow);
                shape.PaintShadow(context, root, _shadow);
            }
            shape.Paint(context, root);
            var blockPointer = !shape.ContainsPointer(root, ui.GetMousePos());
            void Render(int index, UiRect slot, UiColor ink)
            {
                if (index < 0 || slot.Width <= 0 || slot.Height <= 0)
                    return;
                var x = context.RightToLeft ? root.Width - slot.X - slot.Width : slot.X;
                ui.PushStyleColor(UiStyleColor.Text, ink);
                try
                {
                    ui.RenderParentDataChild(Children[index], null, slot with { X = root.X + x, Y = root.Y + slot.Y }, root, blockPointer);
                }
                finally { ui.PopStyleColor(); }
            }
            using (shape.ClipContents(context, root))
            {
                Render(0, layout.Message, foreground);
                Render(_actionIndex, layout.Action, actionInk);
                Render(_dismissIndex, layout.Dismiss, dismissInk);
            }
            if (forced is { } highContrast)
                shape.PaintOutline(context, root, highContrast.CanvasText, 1);
            ui.FinishLayoutBox(origin, layout.Size);
        }

        protected override void OnDispose()
        {
            _shadow?.Dispose();
            base.OnDispose();
        }

        private readonly record struct Layout(UiVector2 Size, UiRect Message, UiRect Action, UiRect Dismiss)
        {
            internal UiTextBaselines TextBaselines { get; init; }
        }
    }
}

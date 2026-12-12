using Duxel.Core;

namespace Duxel.Material3;

public static partial class Material
{
    internal const string DefaultSheetDragHandleTooltip = "Drag handle";

    private static void ValidateSheetGrip(bool showDragHandle, UiWidget? dragHandle, string? tooltip)
    {
        if (!showDragHandle && dragHandle is not null)
            throw new ArgumentException("A custom handle requires ShowDragHandle.", nameof(dragHandle));
        if (tooltip is not null && (string.IsNullOrWhiteSpace(tooltip) || UiAccessibilityTree.ContainsControl(tooltip, false)))
            throw new ArgumentException("The handle tooltip must be a nonempty single line.", nameof(tooltip));
    }

    private static UiWidget WithSheetGripTooltip(SheetGrip grip, string? tooltip) => tooltip is null ? grip :
        CreatePlainTooltip(grip, Text(tooltip), tooltip, new(),
            new() { AnchorPosition = Material3TooltipAnchorPosition.Above }, tooltip, dismissOnTouchRelease: true);

    private sealed class SheetGrip : UiButton<UiReleaseButtonBehavior, SheetGripPresentation>
    {
        private readonly IMaterialSheetDrag _sheet;
        private readonly bool _swipeEnabled;
        private readonly Action _activate;
        private readonly UiWidget? _visual;
        private bool _pressed, _dragged, _activated;
        private float _origin, _lastPosition, _velocity;
        private double _lastMoveTime;

        internal SheetGrip(IMaterialSheetDrag sheet, bool swipeEnabled, string label, Action activate, UiWidget? visual)
            : base(label)
        {
            _sheet = sheet;
            _swipeEnabled = swipeEnabled;
            _activate = activate;
            _visual = visual;
            if (visual is not null)
                OwnChild("appearance", visual);
        }

        internal bool CanChangeAnchor { private get; set; } = true;
        internal bool HasDragRange { private get; set; }
        protected override bool CanRetainMeasurement => _visual?.RetainsMeasurement ?? true;
        protected override void OnActivated() => _activated = true;

        protected override UiVector2 MeasureContent(UiControlContext context)
        {
            if (_visual is null)
                return base.MeasureContent(context);
            var limits = context.LayoutConstraints;
            var size = context.MeasureConstrained(_visual, new(0, limits.MaxWidth, 0, limits.MaxHeight));
            return limits.Constrain(new(MathF.Max(64, size.X), MathF.Max(48, size.Y)));
        }

        private protected override bool RenderButton(UiImmediateContext ui, string id)
            => _visual is null ? base.RenderButton(ui, id) :
                ui.Button<UiReleaseButtonBehavior, CustomSheetGripPresentation>(id, Label, new(64, 48), constrainLayout: true);

        protected override void RenderControl(UiImmediateContext ui)
        {
            var canDrag = _swipeEnabled && (HasDragRange || CanChangeAnchor);
            _activated = false;
            ui.BeginDisabled(!CanChangeAnchor && !canDrag);
            try { base.RenderControl(ui); }
            finally { ui.EndDisabled(); }

            if (_visual is not null)
            {
                var min = ui.GetItemRectMin();
                var max = ui.GetItemRectMax();
                var size = new UiControlContext(ui).MeasureConstrained(_visual, new(0, max.X - min.X, 0, max.Y - min.Y));
                if (size is { X: > 0, Y: > 0 })
                    ui.RenderLayoutDecoration(_visual, new((min.X + max.X - size.X) / 2, (min.Y + max.Y - size.Y) / 2, size.X, size.Y));
            }

            var y = ui.GetMousePos().Y;
            var time = ui.GetTime();
            if (canDrag && ui.IsItemActive() && ui.IsMouseDown((int)UiMouseButton.Left))
            {
                if (!_pressed)
                {
                    _pressed = true;
                    _origin = _lastPosition = y;
                    _lastMoveTime = time;
                    _velocity = 0;
                }

                var movement = _lastPosition - y;
                var delta = _dragged ? movement : _origin - y;
                var beyondSlop = ui.IsTouchContact
                    ? MathF.Abs(delta) > UiImmediateContext.DirectContactSlop
                    : MathF.Abs(delta) >= 5;
                if (_dragged || beyondSlop)
                {
                    _dragged = true;
                    _sheet.MoveSheet(delta);
                }
                if (movement != 0)
                {
                    if (time > _lastMoveTime)
                        _velocity = (float)(movement / (time - _lastMoveTime));
                    _lastMoveTime = time;
                    _lastPosition = y;
                }
                return;
            }

            if (_dragged)
                _sheet.EndDrag(ui.IsMouseReleased((int)UiMouseButton.Left), time - _lastMoveTime <= .1 ? _velocity : 0);
            else if (_activated && CanChangeAnchor)
                _activate();
            _pressed = _dragged = false;
        }
    }

    private readonly struct CustomSheetGripPresentation : IUiButtonPresentation
    {
        public static UiVector2 Measure(UiControlContext context, UiVector2 textSize, UiVector2 requestedSize) => requestedSize;
        public static void Paint(UiControlContext context, string text, UiVector2 textSize, UiRect bounds, UiButtonInteraction interaction)
        {
            if (interaction.FocusVisible)
                context.FocusOutline(bounds, 8);
        }
    }

    private readonly struct SheetGripPresentation : IUiButtonPresentation
    {
        public static bool CanRetainMeasurement => true;
        public static UiVector2 Measure(UiControlContext context, UiVector2 textSize, UiVector2 requestedSize) => new(64, 48);
        public static void Paint(UiControlContext context, string text, UiVector2 textSize, UiRect bounds, UiButtonInteraction interaction)
        {
            var colors = Material3Theme.Colors(context.Theme);
            var color = context.Theme.ForcedColors?.CanvasText ?? colors.OnSurfaceVariant ?? colors.OnSurface;
            var width = MathF.Min(32, bounds.Width);
            var height = MathF.Min(4, bounds.Height);
            var grip = new UiRect(bounds.X + (bounds.Width - width) / 2, bounds.Y + (bounds.Height - height) / 2, width, height);
            context.Frame(grip, color, default, height / 2, 0);
            if (interaction.FocusVisible)
                context.FocusOutline(bounds, 8);
        }
    }
}

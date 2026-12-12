using Duxel.Core;

namespace Duxel.Material3;

public static partial class Material
{
    private sealed class DateEntryHost(DatePickerModel model, Material3DatePickerOptions options,
        Func<UiWidget> calendar, Func<UiWidget> input) : UiWidget
    {
        protected override IUiView Build(UiBuildContext context)
        {
            context.Watch(model.State);
            return context.Child("entry", () => new DateEntryTransition(model, options, calendar, input));
        }
    }

    private sealed class DateEntryTransition(DatePickerModel model, Material3DatePickerOptions options,
        Func<UiWidget> calendar, Func<UiWidget> input) : UiControlWidget
    {
        private const float CalendarParallax = -48;
        private readonly UiLayoutSlotNavigation _navigation = new();
        private EntryPage? _active;
        private EntryPage? _outgoing;
        private int _preparedFrame = -1;
        private MaterialEffectsSpring _height;
        private double? _focusAt;

        private sealed class EntryPage(Material3DatePickerDisplayMode mode, UiWidget widget)
        {
            internal readonly Material3DatePickerDisplayMode Mode = mode;
            internal readonly UiWidget Widget = widget;
            internal UiPaintGroup? Paint;
            internal string Key => Mode == Material3DatePickerDisplayMode.Picker ? "calendar" : "input";
            internal float Height;
            internal float Opacity = 1;
            internal float Offset;
            internal bool InitializeEntry;
            internal MaterialEffectsSpring Alpha;
            internal MaterialEffectsSpring Vertical;

            internal float HiddenOffset => Mode == Material3DatePickerDisplayMode.Picker ? CalendarParallax : Height;
        }

        protected override UiVector2 MeasureContent(UiControlContext context) => Prepare(context);

        private UiVector2 Prepare(UiControlContext context)
        {
            var ui = context.Immediate;
            var time = context.TimeSeconds;
            var snap = !options.MotionEnabled || ui.HostPrefersReducedMotion;
            if (_preparedFrame != context.LayoutFrame)
            {
                _preparedFrame = context.LayoutFrame;
                Select(model.Value.Mode, time, snap);
            }
            var active = _active!;
            var limits = context.LayoutConstraints;
            var childLimits = new UiBoxConstraints(0, limits.MaxWidth, 0, float.PositiveInfinity);
            var natural = context.MeasureParentDataChild(active.Widget, null, childLimits);
            active.Height = natural.Y;
            var theme = context.Theme;
            var spatial = Material3Theme.Spring(theme, Material3SpringRole.DefaultSpatial);
            if (active.InitializeEntry)
            {
                active.Vertical.Reset(model.SelectsRange ? 0 : active.HiddenOffset, time, spatial);
                active.InitializeEntry = false;
            }
            var range = model.SelectsRange;
            var height = natural.Y;
            Update(active, visible: true);
            if (_outgoing is { } previous)
            {
                Update(previous, visible: false);
                if (range && (previous.Opacity > 0 || !active.Alpha.Settled))
                    height = MathF.Max(height, previous.Height);
            }
            if (!range)
                height = _height.Advance(time, height, snap, spatial, .05, .5);
            return limits.Constrain(new(natural.X, MathF.Max(0, height)));

            void Update(EntryPage page, bool visible)
            {
                page.Opacity = Math.Clamp(page.Alpha.Advance(time, visible ? 1 : 0, snap,
                    Material3Theme.Spring(theme, range || !visible ? Material3SpringRole.FastEffects : Material3SpringRole.DefaultEffects), .001, .02), 0, 1);
                page.Offset = page.Vertical.Advance(time, range || visible ? 0 : page.HiddenOffset,
                    snap, spatial, .05, .5);
            }
        }

        private void Select(Material3DatePickerDisplayMode mode, double time, bool snap)
        {
            if (_active?.Mode == mode)
                return;
            var previous = _active;
            var incoming = _outgoing;
            _outgoing = previous;
            if (incoming is null)
            {
                incoming = new(mode, mode == Material3DatePickerDisplayMode.Picker ? calendar() : input());
                OwnChild(incoming.Key, incoming.Widget);
                incoming.Alpha.Reset(previous is null || snap ? 1 : 0, time);
                incoming.InitializeEntry = previous is not null && !snap;
            }
            _active = incoming;
            _focusAt = options.FocusInputOnEntry && mode == Material3DatePickerDisplayMode.Input ? time + (snap ? 0 : .2) : null;
        }

        protected override void RenderControl(UiImmediateContext ui)
        {
            var context = new UiControlContext(ui);
            var size = Prepare(context);
            var origin = ui.AllocateLayoutBox(size);
            var viewport = new UiRect(origin.X, origin.Y, size.X, size.Y);
            var active = _active!;
            var outgoing = _outgoing;
            using (context.Clip(viewport))
            {
                if (outgoing is { Opacity: > 0 })
                {
                    var oldBounds = new UiRect(origin.X, origin.Y + outgoing.Offset, size.X, outgoing.Height);
                    ui.RenderCompositedLayoutDecoration(outgoing.Widget, oldBounds, outgoing.Paint ??= new(), outgoing.Opacity, oldBounds);
                }
                var bounds = new UiRect(origin.X, origin.Y + active.Offset, size.X, active.Height);
                var first = ui.LayoutFocusCheckpoint;
                UiLayoutSlotPaint? paint = active.Opacity < 1 ? new(active.Paint ??= new(), active.Opacity, bounds) : null;
                ui.RenderStatefulLayoutSlot(active.Widget, bounds, _navigation, paint);
                if (paint is null && active.Paint is { } settledPaint)
                {
                    settledPaint.Dispose();
                    active.Paint = null;
                }
                if (_focusAt.HasValue && ui.HasLayoutFocusFrom(first))
                    _focusAt = null;
                else if (_focusAt is { } deadline && context.TimeSeconds >= deadline && ui.LayoutFocusCheckpoint > first)
                {
                    ui.TryFocusLayoutStop(first);
                    _focusAt = null;
                    ui.RequestFrameAt(context.TimeSeconds);
                }
            }
            if (outgoing is { Opacity: 0 } && (active.Alpha.Settled || !model.SelectsRange))
            {
                ReleaseOwnedChild(outgoing.Key, outgoing.Widget);
                outgoing.Paint?.Dispose();
                _outgoing = null;
            }
            var running = !active.Alpha.Settled || !active.Vertical.Settled || !model.SelectsRange && !_height.Settled
                || _outgoing is not null;
            if (running)
                ui.RequestFrameAt(context.TimeSeconds + 1d / 60);
            else if (_focusAt is { } focus && focus > context.TimeSeconds)
                ui.RequestFrameAt(focus);
            ui.FinishLayoutBox(origin, size);
        }

        private protected override void ReleaseOwnedResources()
        {
            _active?.Paint?.Dispose();
            _outgoing?.Paint?.Dispose();
            _active = _outgoing = null;
            base.ReleaseOwnedResources();
        }
    }
}

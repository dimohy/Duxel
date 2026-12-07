using System.Globalization;
using Duxel.Core;

namespace Duxel.Material3;

public static partial class Material
{
    private sealed class SnackbarHostWidget(Material3SnackbarHostState state, Material3SnackbarOptions options,
        bool reducedMotion, Func<Material3SnackbarData, UiWidget>? contentFactory) : UiWidget
    {
        private sealed class Entry(Material3SnackbarHostState.Notice notice, double started, bool expressive) : IDisposable
        {
            internal readonly Material3SnackbarHostState.Notice Notice = notice;
            internal readonly double Started = started;
            internal readonly MaterialFadeScaleMotion Motion = new(expressive, initiallyOpen: false);
            internal readonly UiPresencePaint Paint = new();
            internal UiVector2 Size;
            public void Dispose() => Paint.Dispose();
        }

        private readonly List<Entry> _exiting = [];
        private Entry? _current;

        protected override IUiView Build(UiBuildContext context)
        {
            var notice = context.Watch(state.Current);
            if (notice is null)
                return context.Child("empty", static () => Dux.SizedBox());
            return context.Child(notice.Sequence.ToString(CultureInfo.InvariantCulture), () =>
            {
                var data = new Material3SnackbarData(state, notice);
                var content = contentFactory is null ? Snackbar(data, options) : contentFactory(data);
                return new SnackbarHostContent(content, data, options.AccessibilityDismissLabel);
            });
        }

        private void Dismiss(Material3SnackbarHostState.Notice notice)
        {
            if (ReferenceEquals(state.Current.Value, notice))
                state.Dismiss();
        }

        protected override UiVector2 MeasureContent(UiControlContext context)
        {
            var live = state.Current.Value;
            var child = (UiWidget)PrepareBuiltContent();
            var measured = MeasureCurrent(context, child, live);
            if (_current is { } previous && !ReferenceEquals(previous.Notice, live))
                measured = MaxSize(measured, previous.Size);
            return MeasureWithExits(context.LayoutConstraints, measured);
        }

        private static UiVector2 MeasureCurrent(UiControlContext context, UiWidget child, Material3SnackbarHostState.Notice? notice)
        {
            var constraints = context.LayoutConstraints;
            return notice is null ? default : context.MeasureConstrained(child, new(0, constraints.MaxWidth, 0, constraints.MaxHeight));
        }

        private UiVector2 MeasureWithExits(UiBoxConstraints constraints, UiVector2 size)
        {
            foreach (var exit in _exiting)
                size = MaxSize(size, exit.Size);
            return constraints.Constrain(size);
        }

        private static UiVector2 MaxSize(UiVector2 left, UiVector2 right)
            => new(MathF.Max(left.X, right.X), MathF.Max(left.Y, right.Y));

        protected override void RenderContent(UiImmediateContext ui)
        {
            var context = new UiControlContext(ui);
            var now = ui.GetTime();
            var forced = context.Theme.ForcedColors.HasValue;
            var snap = reducedMotion || ui.HostPrefersReducedMotion || forced;
            var notice = state.Current.Value;
            if (!ReferenceEquals(notice, _current?.Notice))
            {
                if (_current is not null)
                    _exiting.Add(_current);
                _current = notice is null ? null : new(notice, now, Material3Theme.IsExpressive(context.Theme));
                if (notice is not null)
                    ui.Announce(notice.Message, ui.GetID($"Snackbar:{notice.Sequence}"));
            }

            var child = (UiWidget)PrepareBuiltContent();
            var liveSize = MeasureCurrent(context, child, notice);
            var size = MeasureWithExits(context.LayoutConstraints, liveSize);
            var origin = ui.AllocateLayoutBox(size);
            var hasMotion = false;
            var retired = false;
            for (var i = 0; i < _exiting.Count;)
            {
                var exit = _exiting[i];
                var sample = exit.Motion.Advance(now, open: false, snap);
                ui.RenderPresenceExit(exit.Paint, new(origin.X, origin.Y, exit.Size.X, exit.Size.Y), clip: null, sample.Opacity, sample.Scale);
                if (sample.Opacity > 0)
                {
                    hasMotion = true;
                    i++;
                    continue;
                }
                exit.Dispose();
                _exiting.RemoveAt(i);
                retired = true;
            }

            if (_current is { } current)
            {
                current.Size = liveSize;
                var bounds = new UiRect(origin.X, origin.Y, liveSize.X, liveSize.Y);
                var sample = current.Motion.Advance(now, open: true, snap);
                hasMotion |= sample.Active;
                ui.RenderPresenceChild(child, current.Paint, bounds, clip: null, live: true, sample.Opacity,
                    scale: sample.Scale, paintBounds: forced ? bounds : SnackbarShadow.PaintBounds(bounds));
                var until = current.Started + Math.Max(current.Notice.Seconds, ui.MinimumNotificationDurationSeconds);
                if (now >= until)
                    Dismiss(current.Notice);
                else if (double.IsFinite(until))
                    ui.RequestFrameAt(until);
            }
            if (hasMotion)
                ui.RequestFrameAt(now + 1d / 60);
            if (retired)
                RequestRebuild();
            ui.FinishLayoutBox(origin, size);
        }

        protected override void OnDispose()
        {
            _current?.Dispose();
            foreach (var exit in _exiting)
                exit.Dispose();
            _exiting.Clear();
            base.OnDispose();
        }
    }

    private sealed class SnackbarHostContent(UiWidget content, Material3SnackbarData data, string dismissLabel)
        : UiContainerBox<UiBoxContainerLayout, UiPlainContainerPresentation>(content)
    {
        private readonly UiAccessibilitySurfaceActions _actions = new(null, false, false, dismissLabel);
        private readonly Action _dismiss = data.Dismiss;

        protected override void RenderControl(UiImmediateContext ui)
        {
            var context = new UiControlContext(ui);
            var layout = GetLayout(context, render: true);
            var origin = ui.AllocateLayoutBox(layout.Size);
            var root = new UiRect(origin.X, origin.Y, layout.Size.X, layout.Size.Y);
            var id = ui.GetID("Snackbar surface");
            var parent = ui.BeginAccessibilityGroup(id, data.Message, root, focusable: false, busy: false, hint: null, _actions);
            try
            {
                var child = layout.Child with { X = origin.X + layout.Child.X, Y = origin.Y + layout.Child.Y };
                ui.RenderLayoutChild(Child, child, context.ClipRect);
            }
            finally { ui.EndAccessibilityGroup(parent); }
            ui.ProcessAccessibilityDismiss(id, root, _actions, _dismiss);
            ui.FinishLayoutBox(origin, layout.Size);
        }
    }
}

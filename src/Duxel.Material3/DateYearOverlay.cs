using Duxel.Core;

namespace Duxel.Material3;

public static partial class Material
{
    private sealed class DateYearOverlay : UiControlWidget
    {
        private readonly UiState<bool> _showYears;
        private readonly UiWidget _days;
        private readonly Func<UiWidget> _buildYears;
        private readonly bool _motionEnabled;
        private readonly UiLayoutSlotNavigation _yearsNavigation = new();
        private UiWidget? _years;
        private UiPaintGroup? _paint;
        private MaterialEffectsSpring _reveal, _alpha;
        private bool _shown;

        internal DateYearOverlay(UiState<bool> showYears, UiWidget days, Func<UiWidget> buildYears, bool motionEnabled)
        {
            _showYears = showYears;
            _days = days;
            _buildYears = buildYears;
            _motionEnabled = motionEnabled;
            OwnChild("days", days);
        }

        protected override UiVector2 MeasureContent(UiControlContext context)
            => context.ConstrainToLayout(new(DateGridWidth, DateGridHeight + DateCellExtent));

        protected override void RenderControl(UiImmediateContext ui)
        {
            var context = new UiControlContext(ui);
            var size = MeasureContent(context);
            var origin = ui.AllocateLayoutBox(size);
            var bounds = new UiRect(origin.X, origin.Y, size.X, size.Y);
            var now = context.TimeSeconds;
            var snap = !_motionEnabled || ui.HostPrefersReducedMotion;
            if (_showYears.Value != _shown)
            {
                _shown = _showYears.Value;
                if (_shown && _years is null)
                {
                    _years = _buildYears();
                    OwnChild("years", _years);
                    _alpha.Reset(.6f, now);
                    _reveal.Reset(0, now);
                }
            }
            var target = _shown ? 1 : 0;
            var effects = Material3Theme.Spring(context.Theme, Material3SpringRole.DefaultEffects);
            var reveal = Math.Clamp(_reveal.Advance(now, target, snap, effects, .001, .02), 0, 1);
            var opacity = Math.Clamp(_alpha.Advance(now, target, snap,
                _shown ? effects : Material3Theme.Spring(context.Theme, Material3SpringRole.FastEffects), .001, .02), 0, 1);

            if (!_shown)
                ui.RenderClippedLayoutChild(_days, bounds, bounds);
            else if (reveal < 1 && ui.IsPresentationPass)
                ui.RenderLayoutDecoration(_days, bounds, clipOverflow: true);
            if (_years is { } years && reveal > 0 && opacity > 0)
            {
                var height = bounds.Height * reveal;
                var shown = bounds with { Y = bounds.Y + bounds.Height - height, Height = height };
                using var clip = context.Clip(shown);
                if (_shown)
                {
                    UiLayoutSlotPaint? paint = opacity < 1 ? new(_paint ??= new(), opacity, bounds) : null;
                    ui.RenderStatefulLayoutSlot(years, bounds, _yearsNavigation, paint);
                }
                else
                {
                    ui.PrepareStatefulLayoutSlot(null, bounds, false, _yearsNavigation);
                    ui.RenderCompositedLayoutDecoration(years, bounds, _paint ??= new(), opacity, bounds);
                }
            }
            if (_reveal.Settled && _alpha.Settled)
            {
                _paint?.Dispose();
                _paint = null;
                if (!_shown && _years is { } retired)
                {
                    ui.PrepareStatefulLayoutSlot(null, bounds, false, _yearsNavigation);
                    ReleaseOwnedChild("years", retired);
                    _years = null;
                }
            }
            else ui.RequestFrameAt(now + 1d / 60);
            ui.FinishLayoutBox(origin, size);
        }

        private protected override void ReleaseOwnedResources()
        {
            _paint?.Dispose();
            _paint = null;
            _years = null;
            base.ReleaseOwnedResources();
        }
    }
}

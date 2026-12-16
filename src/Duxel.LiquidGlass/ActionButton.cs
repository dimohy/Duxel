using Duxel.Core;
using static Duxel.LiquidGlass.GlassLens;

namespace Duxel.LiquidGlass;

[UiDslOptions]
public sealed record GlassActionOptions(string? PendingLabel = null, string? SuccessLabel = null,
    string? ErrorLabel = null, int ResetAfter = 0, GlassSize Size = GlassSize.Medium,
    GlassAppearance? Appearance = null, [UiDslIgnore] UiMenuIcon Icon = default, bool Disabled = false, bool Pull = true, [UiDslIgnore] GlassActionSweep? Sweep = null,
    UiColor? SuccessColor = null, UiColor? SuccessForeground = null);

public static partial class Glass
{
    public static UiWidget ActionButton(string label, Action onAction, GlassActionOptions? options = null) =>
        ActionButton(label, CompletedAction(onAction), options);

    public static UiWidget ActionButton(string label, Func<Task> onAction, GlassActionOptions? options = null,
        Action<Exception>? onActionError = null, Func<int>? resetKey = null) =>
        new ActionControl(label, onAction, options ?? new(), onActionError, resetKey);

    private static Func<Task> CompletedAction(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        return () => { action(); return Task.CompletedTask; };
    }

    private sealed class ActionControl : GlassWidget
    {
        private readonly GlassOperation _operation = new();
        private readonly string _label;
        private readonly Func<Task> _action;
        private readonly GlassActionOptions _options;
        private readonly Action<Exception>? _error;
        private readonly Func<int>? _reset;
        private static readonly UiCubicBezier ColorEase = new(.4, 0, .2, 1);
        private GlassPress _press;
        private double _colorStart;
        private float _colorFrom, _colorProgress;
        private GlassSwap _swap;
        private UiSpringMotion _drop;
        private UiFloatTransition _width;
        private bool _merging;
        private double _nodUntil;
        private double _pulseDuration;
        private static readonly UiTransitionOptions Resize = new(.3) { Curve = new UiCubicBezier(.2, .8, .2, 1) };

        internal ActionControl(string label, Func<Task> action, GlassActionOptions options,
            Action<Exception>? error, Func<int>? reset) : base(options.Appearance)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(label);
            ArgumentNullException.ThrowIfNull(action);
            if (options.ResetAfter < 0 || options.Size == GlassSize.ExtraLarge)
                throw new ArgumentOutOfRangeException(nameof(options));
            _label = label;
            _action = action;
            _options = options;
            _error = error;
            _reset = reset;
        }
        private protected override void ReleaseOwnedResources()
        {
            _operation.Reset();
            base.ReleaseOwnedResources();
        }

        protected override float FontSize => ButtonFont(_options.Size);
        private string Current => _operation.Label(_label, _options.PendingLabel, _options.SuccessLabel, _options.ErrorLabel);

        protected override UiVector2 Measure(UiControlContext c)
        {
            float height = Height(_options.Size);
            float end = _operation.Locked ? 6 + height * .75f : height * 1.625f;
            return new(c.MeasureText(Current).X + height / 2 + end, height);
        }

        protected override void Paint(UiControlContext c, UiRect r, in GlassMotion motion)
        {
            var ui = c.Immediate;
            var before = _operation.Phase;
            _operation.Step(c, _reset?.Invoke() ?? 0, _options.ResetAfter, _error);
            var blocked = _operation.Locked || _options.Disabled || _options.Sweep?.Controller.IsPlaying == true;
            UiButtonInteraction hit;
            if (blocked)
                ui.BeginDisabled();
            try
            {
                hit = ui.PlacedAction(InputId, r, _label, busy: _operation.Pending,
                    retainFocusWhenDisabled: _operation.Locked, hint: Current);
            }
            finally { if (blocked) ui.EndDisabled(); }
            if (!blocked && hit.Activated)
            {
                using var activation = ui.BeginControlActivation(InputId);
                _operation.Start(_action, RequestFrame, motion.Now);
                _operation.AttachSweep(c, r, _options.Sweep, Style.Material == GlassMaterial.Clear);
            }
            if (_operation.Phase != before)
                InvalidateState();
            var text = Current;
            _operation.Announce(c, InputId, text);
            using var above = _operation.KeepAboveWave(ui, ref r);
            if (_operation.Completed && before != OperationPhase.Succeeded)
                _pulseDuration = .6 + Math.Max(.54, .25 + .01 * Math.Max(0,
                    System.Globalization.StringInfo.ParseCombiningCharacters(text).Length - 1));
            bool split = !_operation.Locked && !hit.Held;
            float t = Math.Clamp(motion.Spring(ref _drop, split ? 1 : 0, split ? 5 : 13, split ? .72f : .7f), 0, 1.06f);
            float height = r.Height;
            if (before != _operation.Phase)
            {
                if (before is OperationPhase.Succeeded or OperationPhase.Pending && !_operation.Locked)
                    _nodUntil = motion.Now + .16;
                _merging = _operation.Pending;
            }
            if (_merging && t < .15f)
            {
                _merging = false;
                _nodUntil = motion.Now + .16;
            }
            var width = _width.Update(r.Width, motion.Now, Resize with
            {
                ReducedMotion = motion.Reduced
            });
            if (width.Running)
                motion.Again();
            float length = width.Value;
            float alpha = !_options.Disabled && c.IsEnabled ? 1 : .4f;
            bool pulse = _operation.Completed && motion.Phase(_operation.Since, _pulseDuration) < 1;
            bool nod = !motion.Reduced && motion.Now < _nodUntil;
            if (nod)
                c.RequestFrameAt(_nodUntil);
            var button = _press.Step(c, motion, Center(r, length, height),
                hit with
                {
                    Hovered = hit.Hovered || pulse || nod
                }, _options.Pull && !pulse, pulse: pulse);
            float pull = height * 1.25f * t;
            float diameter = button.Height;
            var body = button with
            {
                Width = MathF.Max(diameter, button.Width - pull)
            };
            float iconX = button.X + button.Width - diameter / 2;
            float y = button.Y + diameter / 2;
            float bridge = GlassMotion.Bridge(height, t, split);
            GlassDrop drop = new(new(iconX, y), diameter / 2, bridge);
            var pigment = Pigment(c, Style);
            var ink = Ink(c, Style);
            if (_options.SuccessColor != null || _options.SuccessForeground != null)
            {
                if ((before == OperationPhase.Succeeded) != _operation.Completed)
                {
                    _colorStart = motion.Now;
                    _colorFrom = _colorProgress;
                }
                float target = _operation.Completed ? 1 : 0;
                if (_colorProgress != target)
                    _colorProgress = _colorFrom + (target - _colorFrom) * (float)ColorEase.Evaluate(motion.Phase(_colorStart, .3));
                if (_options.SuccessColor is { } fill)
                {
                    var basis = pigment ?? (Style.Material == GlassMaterial.Tinted ? Blue : Dark(c.Theme.WindowBg) ? new UiColor(0, 0, 0) : White);
                    pigment = Mix(basis, fill, _colorProgress);
                }
                if (_options.SuccessForeground is { } foreground && c.Theme.ForcedColors == null)
                    ink = Mix(ink, foreground, _colorProgress);
            }
            Draw(c, body, Style, _press.Pressure, alpha, _press.Light, t > .001f ? [drop] : [], restHeight: height, color: pigment, cohesive: true, ink: ink);
            Focus(c, button, hit.FocusVisible);
            ink = Opacity(ink, alpha);
            float edge = _options.Size switch
            {
                GlassSize.Small => 14,
                GlassSize.Medium => 16,
                _ => 18
            };
            var icon = new UiRect(iconX - edge * .5f - 3 * (1 - t), y - edge * .5f, edge, edge);
            float start = body.X + height / 2;
            float end = MathF.Min(body.X + body.Width - height / 2 + (1 - t) * height * .25f, icon.X - 5);
            if (end > start)
                _swap.Paint(c, motion, text, new(start - 2, button.Y, end - start + 4, diameter), ink, quick: true);
            if (_operation.Pending)
                GlassOperation.Spinner(c, icon, motion, ink);
            else if (_operation.Completed)
                Tick(c, icon, ink, motion.Phase(_operation.Since, .54));
            else if (!_options.Icon.IsEmpty)
                _options.Icon.Paint(c, icon, ink, hit);
            else
            {
                c.Line(new(icon.X + edge * .13f, y), new(icon.X + edge * .84f, y), ink, 1.7f);
                Chevron(c, Move(icon, edge * .22f, 0), ink, horizontal: true);
            }
        }
    }
}

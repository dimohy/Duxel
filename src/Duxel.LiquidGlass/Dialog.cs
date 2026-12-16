using Duxel.Core;
using static Duxel.LiquidGlass.GlassLens;

namespace Duxel.LiquidGlass;

internal sealed partial class GlassDialogControl : GlassWidget, IUiDialogSurfaceEffect
{
    private readonly UiDialog<Presentation> _dialog;
    private readonly GlassDialogController _controller;
    private readonly GlassDialogOptions _options;
    private readonly GlassButtonOptions _button;
    private readonly bool _alignActionsStart;
    private readonly string _trigger;
    private string Trigger => _options.ReadTrigger?.Invoke() ?? _trigger;
    private readonly GlassPlacement? _placement;
    private readonly GlassPopup? _popup;
    private readonly float _popupInset;
    private readonly GlassAppearance _panel;
    private readonly GlassDialogAction[] _actions;
    private readonly GlassOperation _pending = new();
    private GlassPress _press;
    private GlassSwap _triggerSwap;
    private UiRect _anchor, _inline, _window, _lastBounds;
    private bool _entering;
    private double _start;
    private float _opacity, _scale = 1, _fromOpacity, _fromScale = .92f;
    private readonly UiPaintGroup _bodyPaint = new();
    private UiDialogContentLayer ContentLayer
    {
        get
        {
            if (_popup == null)
                return new(_bodyPaint, _scale, _opacity);
            var transform = _popup.ContentTransform(_popupInset);
            return new(_bodyPaint, Math.Min(transform.M11, transform.M22), _popup.Opacity, transform);
        }
    }
    UiDialogContentLayer? IUiDialogSurfaceEffect.ContentLayer => ContentLayer;
    private int _answer = -1, _generation;
    private float Width => _options.Width ?? (_options.Alert ? 320 : 448);
    private bool Modal => _options.Alert || _options.Mode == GlassDialogMode.Modal;

    internal GlassDialogControl(string trigger, string title, GlassDialogAction[] actions, GlassDialogOptions options,
        UiWidget? content, GlassDialogController? controller, GlassPopoverOptions? popover) : base(options.Trigger?.Appearance)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        if (!options.ExternalTrigger)
            ArgumentException.ThrowIfNullOrWhiteSpace(trigger);
        ArgumentNullException.ThrowIfNull(actions);
        if (options.Dim is not (>= 0 and <= 1) || options.InitialFocus < 0 ||
            !(float.IsFinite(options.InlineRadius) && options.InlineRadius >= 0) ||
            popover != null && !(popover.Padding >= 0 && float.IsFinite(popover.Padding)))
            throw new ArgumentOutOfRangeException(nameof(options));
        _actions = [.. actions];
        foreach (var action in _actions)
            ArgumentException.ThrowIfNullOrWhiteSpace(action.Label);
        _trigger = trigger;
        _controller = controller ?? new();
        _button = options.Trigger ?? new();
        _options = options;
        _panel = (options.Appearance ?? GlassAppearance.Pane with
        {
            Radius = popover == null ? 38 : 26,
            ReducedMotion = Style.ReducedMotion,
            Tempo = Style.Tempo
        }).Validate();
        if (popover != null)
        {
            _popupInset = popover.Padding;
            _alignActionsStart = popover.AlignActionsStart;
            _placement = popover.Placement ?? new(Over: GlassOver.Center, From: GlassSide.Bottom);
            _popup = new(_placement, GlassExpansion.Morph, _panel, Style);
        }
        var type = options.Alert ? UiDialogType.Alert : Modal ? UiDialogType.Modal : UiDialogType.NonModal;
        var body = new Body(this, title, content, popover?.Padding);
        _dialog = new(title, body, new UiDialogOptions(type, Width, options.MaximumHeight, ShowCloseButton: false,
            Description: options.Description, MotionEnabled: false))
        {
            SurfaceEffect = this,
            MinimumBodyWidth = Width,
            DismissOnBack = true,
            Open = options.Open,
            OpenChanged = Changed
        };
        OwnChild("dialog", _dialog);
        _controller.Attach(RequestFrame);
        if (options.DefaultOpen && options.Open == null && !_controller.Desired.HasValue)
            _controller.Show();
    }

    private void Changed(bool open)
    {
        _start = _dialog.Input.Context?.GetTime() ?? 0;
        _fromOpacity = _opacity;
        _fromScale = open && _opacity <= 0 ? .92f : _scale;
        _entering = open;
        if (!open)
        {
            _generation++;
            _answer = -1;
            _options.FinalFocus?.Invoke();
        }
        _controller.ChangedTo(open);
        InvalidateState();
    }

    protected override UiVector2 Measure(UiControlContext c)
    {
        if (_options.ExternalTrigger)
            return new(1, 1);
        float h = Glass.Height(_button.Size);
        float w = _button.IconOnly ? h : c.MeasureText(Trigger).X + h + (_button.Icon.IsEmpty ? 0 : 24);
        return new(_button.Width ?? w, h);
    }

    protected override void Paint(UiControlContext c, UiRect r, in GlassMotion motion)
    {
        var ui = c.Immediate;
        _anchor = ui.WidgetScreenBounds(r);
        _inline = _options.InlineBounds?.Invoke() ?? ui.WidgetScreenBounds(c.ClipRect);
        _pending.Step(c, _generation, 0, _options.OnError);
        if (_pending.Completed && _answer >= 0)
            CloseAction(_actions[_answer]);
        UiButtonInteraction hit = default;
        if (!_options.ExternalTrigger)
        {
            if (_button.Disabled)
                ui.BeginDisabled();
            try
            {
                hit = ui.PlacedAction(InputId, r, Trigger, expanded: _dialog.IsOpen);
            }
            finally { if (_button.Disabled) ui.EndDisabled(); }
        }
        bool shortcut = _options.Shortcut is { } key && ui.Shortcut(key, _options.Modifiers);
        if ((hit.Activated || shortcut) && !_button.Disabled && c.IsEnabled)
        {
            if (!_dialog.IsOpen)
                _controller.Request(true, new(shortcut ? GlassDialogReason.Shortcut : GlassDialogReason.Trigger, null));
            else if (_popup != null)
                _controller.Request(false, new(GlassDialogReason.Trigger, null));
        }
        if (_controller.Desired is { } desired && desired != _dialog.IsOpen)
        {
            if (desired)
            {
                using var activation = ui.BeginControlActivation(InputId);
                _dialog.Show();
            }
            else
                _dialog.Close();
        }
        _dialog.Render(ui);
        _controller.Acknowledge();
        if (!_dialog.IsOpen)
        {
            if (_popup != null)
            {
                if (_popup.Close(c))
                {
                    using var layer = ui.BeginOverlayPaint();
                    using var clip = c.RoundedClip(_popup.Surface, _popup.SurfaceRadius);
                    ui.ReplayDialogContent(ContentLayer);
                }
            }
            else if (_opacity > 0)
            {
                using var layer = ui.BeginOverlayPaint();
                using var clip = c.Clip(_window);
                PaintPane(c, _lastBounds, _window);
                ui.ReplayDialogContent(ContentLayer);
            }
        }
        if (_options.ExternalTrigger || _popup is { LabelOpacity: <= .001f })
            return;
        var pressed = _press.Step(c, motion, r, hit, _button.Pull);
        float alpha = _button.Disabled || !c.IsEnabled ? .4f : 1;
        using var overlay = _popup is { OwnsTrigger: true } ? ui.BeginOverlayPaint() : default;
        if (_popup is { OwnsTrigger: true })
        {
            pressed = r = _popup.Trigger;
            alpha *= _popup.LabelOpacity;
        }
        else
            Draw(c, pressed, Style, _press.Pressure, alpha, _press.Light, restHeight: r.Height);
        var ink = Opacity(Ink(c, Style), alpha);
        float offset = _button.IconPosition == GlassIconPosition.Start ? -1 : 1;
        if (!_button.Icon.IsEmpty)
        {
            float size = _button.IconOnly && _button.Icon.SizeHint > 0 ?
                Math.Min(_button.Icon.SizeHint, Math.Min(pressed.Width, pressed.Height)) : 18;
            _button.Icon.Paint(c, Move(Center(pressed, size, size), _button.IconOnly ? 0 : offset * (r.Width / 2 - 22), 0), ink, hit);
        }
        if (!_button.IconOnly)
            _triggerSwap.Paint(c, motion, Trigger, Move(pressed, _button.Icon.IsEmpty ? 0 : -offset * 12, 0), ink,
                restart: _popup?.TakeLabelReturn() == true);
        Focus(c, r, hit.FocusVisible);
    }

    private bool CanActivate(GlassDialogAction action) =>
        !_pending.Locked && !action.Disabled && (!action.Submit || _options.CanSubmit?.Invoke() != false);

    private void Activate(int index)
    {
        var action = _actions[index];
        action.OnClick?.Invoke();
        action.Invoke?.Invoke(_dialog.Input.Context!);
        if (action.Run is { } run)
        {
            _answer = index;
            _pending.Start(run, RequestFrame, _dialog.Input.Context!.GetTime());
        }
        else
            CloseAction(action);
        RequestFrame();
    }
    private void CloseAction(GlassDialogAction action) =>
        _controller.Request(false, new(GlassDialogReason.Action, action.Value ?? action.Label));

    bool IUiDialogSurfaceEffect.Dismiss(UiDialogDismissReason cause)
    {
        var reason = cause switch
        {
            UiDialogDismissReason.Escape => GlassDialogReason.Escape,
            UiDialogDismissReason.OutsidePress => GlassDialogReason.OutsidePress,
            _ => GlassDialogReason.FocusLeft
        };
        if (_pending.Pending || !_options.Dismissible)
        {
            _options.OnDismissAttempt?.Invoke(reason);
            return false;
        }
        _controller.Request(false, new(reason, null));
        return true;
    }
    bool IUiDialogSurfaceEffect.AcceptCommandPeriod => _popup == null;
    float IUiDialogSurfaceEffect.WindowMargin => _popup == null ? 16 : 0;
    bool IUiDialogSurfaceEffect.DismissOnBlur => _popup != null && !Modal;
    bool IUiDialogSurfaceEffect.TrapFocus => _options.Mode == GlassDialogMode.TrapFocus;
    int IUiDialogSurfaceEffect.InitialFocus => _options.InitialFocus;
    UiRect IUiDialogSurfaceEffect.Viewport(UiRect display) =>
        _options.Inline && _inline is { Width: > 0, Height: > 0 } ? UiImmediateContext.IntersectRect(display, _inline) : display;

    UiRect IUiDialogSurfaceEffect.Arrange(UiRect centered, UiRect viewport) =>
        _placement?.Arrange(_anchor, new(centered.Width, centered.Height), viewport, 0) ?? centered;

    void IUiDialogSurfaceEffect.Paint(UiControlContext c, UiRect bounds, UiRect viewport)
    {
        _window = viewport;
        _lastBounds = bounds;
        if (_popup != null)
        {
            _popup.Paint(c, _anchor, bounds, true);
            _opacity = _popup.Opacity;
        }
        else
            PaintPane(c, bounds, viewport);
    }

    private void PaintPane(UiControlContext c, UiRect bounds, UiRect window)
    {
        var motion = new GlassMotion(c, _panel, window);
        double elapsed = Math.Max(0, motion.Now - _start);
        float fraction = Math.Clamp((float)(elapsed / (_entering ? .2 : .15)), 0, 1);
        float rest = 1 - (float)new UiCubicBezier(.23, 1, .32, 1).Evaluate(fraction);
        _opacity = _entering ? _fromOpacity + (1 - _fromOpacity) * GlassMotion.EaseOut(fraction) : _fromOpacity * rest;
        if (fraction < 1)
            motion.Again();
        float size = 1;
        if (!motion.Reduced)
        {
            if (_entering)
            {
                size = _fromScale + (1 - _fromScale) * GlassMotion.Arrival((float)elapsed);
                if (elapsed < .6)
                    motion.Again();
            }
            else
                size = .97f + (_fromScale - .97f) * rest;
        }
        _scale = size;
        var pane = Center(bounds, bounds.Width * size, bounds.Height * size);
        bool inline = _options.Inline && _inline is { Width: > 0, Height: > 0 };
        using var clip = inline ? c.Clip(window) : default;
        Draw(c, pane, _panel, opacity: _opacity, restHeight: 90);
        if ((Modal || _options.Mode == GlassDialogMode.TrapFocus) && _options.Dim > 0 && _opacity > 0)
        {
            // The pane samples the page before it dims. Paint only the outside
            // with one analytic stroke whose inner edge follows the moving pane.
            using var viewport = inline ? default : c.Clip(window);
            using var corners = inline && _options.InlineRadius > 0 ? c.RoundedClip(_inline, _options.InlineRadius) : default;
            float reach = MathF.Sqrt(window.Width * window.Width + window.Height * window.Height);
            float half = MathF.Min(pane.Width, pane.Height) / 2;
            float radius = Math.Min(half, _panel.Radius ?? half);
            c.Frame(Expand(pane, reach), default, Opacity(new(0, 0, 0), _opacity * _options.Dim), reach + radius, reach);
        }
    }

    private protected override void ReleaseOwnedResources()
    {
        _bodyPaint.Dispose();
        _controller.Detach();
        base.ReleaseOwnedResources();
    }

    // The custom body owns its title, content, icon and actions.
    private readonly struct Presentation : IUiDialogPresentation
    {
        public static UiDialogMetrics Metrics => default;
        public static UiControlTypographyScope BeginBodyText(UiControlContext c) => default;
        public static UiVector2 MeasureTitle(UiControlContext c, string title) => c.MeasureText(title);
        public static void PaintTitle(UiControlContext c, string title, UiColor? color)
        {
        }
        public static UiColor Background(UiControlContext c) => default;
        public static UiColor Foreground(UiControlContext c) => c.Theme.Text;
        public static UiColor Backdrop(UiControlContext c) => default;
        public static UiBoxShadowOptions Shadow(UiControlContext c) => default;
        public static void PaintClose(UiControlContext c, UiRect r, UiButtonInteraction hit)
        {
        }
    }
}

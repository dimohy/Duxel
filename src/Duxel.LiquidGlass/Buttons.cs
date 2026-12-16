using Duxel.Core;
using static Duxel.LiquidGlass.GlassLens;

namespace Duxel.LiquidGlass;

[UiDslOptions]
public sealed record GlassButtonOptions(GlassSize Size = GlassSize.Medium,
    GlassAppearance? Appearance = null, [UiDslIgnore] UiMenuIcon Icon = default,
    GlassIconPosition IconPosition = GlassIconPosition.End, bool IconOnly = false,
    bool Pull = true, bool Disabled = false, bool FocusableWhenDisabled = false,
    string? PendingAnnouncement = null, float? Width = null, bool AsLink = false);

public static partial class Glass
{
    public static UiWidget Button(string label, Action onClick, GlassButtonOptions? options = null) =>
        new ButtonControl(() => label, onClick, options ?? new());

    public static UiWidget Button(Func<string> label, Action onClick, GlassButtonOptions? options = null) =>
        new ButtonControl(label, onClick, options ?? new());

    /// <summary>Apply the glass and press behavior to caller-supplied content.</summary>
    public static UiWidget Button(string label, UiWidget content, Action onClick, GlassButtonOptions? options = null) =>
        new ButtonControl(() => label, onClick, options ?? new(), content ?? throw new ArgumentNullException(nameof(content)));

    public static UiWidget Button(string label, Func<Task> onClick, GlassButtonOptions? options = null,
        Action<Exception>? onError = null) =>
        new ButtonControl(() => label, null, options ?? new(), asyncClick: onClick ?? throw new ArgumentNullException(nameof(onClick)),
            onError: onError);

    /// <summary>Enqueue a local notification on the specified presenter.</summary>
    public static UiWidget Button(string label, GlassToaster toaster, GlassToast message, GlassButtonOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(toaster);
        ArgumentNullException.ThrowIfNull(message);
        return Button(label, () => toaster.Show(message), options);
    }

    /// <summary>Run a change behind a page transition. Reduced motion applies the change immediately.</summary>
    public static UiWidget Button(string label, GlassSweepController sweep, Action onClick,
        GlassSide from = GlassSide.Center, GlassButtonOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(sweep);
        ArgumentNullException.ThrowIfNull(onClick);
        return Button(() => label, (button, viewport) =>
        {
            if (sweep.IsPlaying)
                return;
            if (!sweep.SweepPage(onClick, options: SweepFrom(button, viewport, from)))
                onClick();
        }, options);
    }

    /// <summary>Reports the screen-space button and viewport on activation for anchored effects.</summary>
    public static UiWidget Button(Func<string> label, Action<UiRect, UiRect> onClick, GlassButtonOptions? options = null) =>
        new ButtonControl(label, null, options ?? new(), anchoredClick: onClick ?? throw new ArgumentNullException(nameof(onClick)));

    private sealed class ButtonControl : GlassWidget
    {
        private readonly Func<string> _label;
        private readonly Action? _onClick;
        private readonly Action<UiRect, UiRect>? _anchoredClick;
        private readonly Func<Task>? _async;
        private readonly Action<Exception>? _error;
        private readonly UiWidget? _child;
        private readonly GlassButtonOptions _options;
        private Task? _pending;
        private GlassPress _press;
        private GlassSwap _swap;
        private UiVector2 _childSize;
        private string _text = string.Empty;
        private float _textWidth;

        internal ButtonControl(Func<string> label, Action? click, GlassButtonOptions options,
            UiWidget? child = null, Func<Task>? asyncClick = null, Action<Exception>? onError = null,
            Action<UiRect, UiRect>? anchoredClick = null) : base(options.Appearance)
        {
            _label = label ?? throw new ArgumentNullException(nameof(label));
            if (click is null && asyncClick is null && anchoredClick is null)
                throw new ArgumentNullException(nameof(click));
            if (options.IconOnly && options.Icon.IsEmpty)
                throw new ArgumentException("An icon-only button requires an icon.", nameof(options));
            if (options.Width is { } w && (!float.IsFinite(w) || w <= 0))
                throw new ArgumentOutOfRangeException(nameof(options));
            _onClick = click;
            _anchoredClick = anchoredClick;
            _async = asyncClick;
            _error = onError;
            _options = options;
            _child = child;
            if (child is not null)
                OwnChild("content", child);
        }

        protected override float FontSize => ButtonFont(_options.Size);
        private float IconSize => _options.Icon.IsEmpty ? 0 :
            _options.IconOnly && _options.Icon.SizeHint > 0 ? Math.Min(_options.Icon.SizeHint, Height(_options.Size)) :
            _options.Size switch
            {
                GlassSize.Small => 14,
                GlassSize.Medium => 16,
                GlassSize.Large => 18,
                _ => 20
            };

        protected override UiVector2 Measure(UiControlContext c)
        {
            _text = _label();
            ArgumentException.ThrowIfNullOrWhiteSpace(_text);
            float h = Height(_options.Size);
            if (_child is not null)
            {
                _childSize = c.Immediate.MeasureClippedLayoutDecoration(_child, c.LayoutConstraints);
                return new(_options.Width ?? _childSize.X, _childSize.Y);
            }
            _textWidth = _options.IconOnly ? 0 : c.MeasureText(_text).X;
            float width = _options.IconOnly ? h : h + _textWidth + (IconSize > 0 ? IconSize + Gap(_options.Size) : 0);
            return new(_options.Width ?? width, h);
        }

        protected override void Paint(UiControlContext c, UiRect r, in GlassMotion motion)
        {
            var ui = c.Immediate;
            if (_pending is { IsCompleted: true } completed)
            {
                _pending = null;
                if (completed.IsFaulted)
                {
                    if (_error is null)
                        completed.GetAwaiter().GetResult();
                    else
                        _error(completed.Exception!.GetBaseException());
                }
            }
            bool busy = _pending is not null;
            bool disable = _options.Disabled || busy;
            UiButtonInteraction hit;
            if (disable)
                ui.BeginDisabled();
            try
            {
                hit = ui.PlacedAction(InputId, r, _text,
                    _options.AsLink ? UiAccessibilityRole.Link : UiAccessibilityRole.Button, busy: busy,
                    retainFocusWhenDisabled: busy || _options.FocusableWhenDisabled, hint: busy ? _options.PendingAnnouncement : null);
            }
            finally { if (disable) ui.EndDisabled(); }
            if (hit.Activated && !disable)
            {
                using var activation = ui.BeginControlActivation(InputId);
                if (_anchoredClick is { } anchored)
                {
                    anchored(ui.WidgetScreenBounds(r), ui.GetOverlayViewport());
                }
                else if (_async is null)
                    _onClick!();
                else
                {
                    _pending = RunAction(_async);
                    _pending.ConfigureAwait(false).GetAwaiter().OnCompleted(RequestFrame);
                    if (_options.PendingAnnouncement is { Length: > 0 } message)
                        c.Announce(message, ui.GetID(InputId));
                }
            }

            float opacity = !c.IsEnabled || _options.Disabled ? .4f : 1;
            var body = _press.Step(c, motion, r, hit, _options.Pull);
            var ink = Ink(c, Style);
            Draw(c, body, Style, _press.Pressure, opacity, _press.Light, restHeight: r.Height, cohesive: true,
                ink: _child is null ? ink : null);
            Focus(c, body, hit.FocusVisible, Style.Radius);
            if (_child is not null)
            {
                var rect = Center(body, _childSize.X, _childSize.Y);
                ui.RenderClippedLayoutChild(_child, rect, body);
                return;
            }
            ink = Opacity(ink, opacity);
            float gap = !_options.IconOnly && IconSize > 0 ? Gap(_options.Size) : 0;
            float textWidth = MathF.Max(0, MathF.Min(_textWidth + 2, r.Width - IconSize - gap));
            var row = Center(body, textWidth + gap + IconSize, r.Height);
            bool start = _options.IconPosition == GlassIconPosition.Start;
            if (IconSize > 0)
                _options.Icon.Paint(c, new(row.X + (start ? 0 : textWidth + gap), row.Y + (row.Height - IconSize) / 2,
                    IconSize, IconSize), ink, hit);
            if (!_options.IconOnly && textWidth > 0)
                _swap.Paint(c, motion, _text, new(row.X + (start ? IconSize + gap : 0), row.Y, textWidth, row.Height), ink);
        }
    }

    private static float ButtonFont(GlassSize size) => size switch
    {
        GlassSize.Small => 13,
        GlassSize.Medium => 14,
        GlassSize.Large => 15,
        _ => 18
    };
    private static float Gap(GlassSize size) => size switch { GlassSize.Small => 6, GlassSize.ExtraLarge => 10, _ => 8 };
    // Route synchronous exceptions through the same completion path as delayed actions.
    private static async Task RunAction(Func<Task> action) => await action().ConfigureAwait(false);
}

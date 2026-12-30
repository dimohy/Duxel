using System.Numerics;
using Duxel.Core;
using static Duxel.LiquidGlass.GlassLens;

namespace Duxel.LiquidGlass;

[UiDslOptions]
public sealed record GlassButtonOptions(GlassSize Size = GlassSize.Medium,
    GlassAppearance? Appearance = null, [UiDslIgnore] UiMenuIcon Icon = default,
    GlassIconPosition IconPosition = GlassIconPosition.End, bool IconOnly = false,
    bool Pull = true, bool Disabled = false, bool FocusableWhenDisabled = false,
    string? PendingAnnouncement = null, float? Width = null, bool AsLink = false)
{
    /// <summary>Standard is a content button. Glass is intended for floating actions above content.</summary>
    public GlassButtonStyle Style { get; init; }
}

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
        // A glass command uses the short desktop bezel. Keep the live backdrop
        // and the press spring instead of snapshotting a transparent NSGlassEffectView.
        private static readonly GlassAppearance LightCommand = new(Tint: 6f/255, Color: new(0,0,0),
            Blur: 2, Refraction: .45f, Light: .005f, Shadow: .32f, Radius: 6, Foreground: new(0,0,0),
            Border: new(255,255,255,230)) { CommandBezel = true, RimLight = 0 };
        private static readonly GlassAppearance DarkCommand = LightCommand with
            { Tint = 29f/225, Color = new(255,255,255), Foreground = new(255,255,255), Border = new(255,255,255,53) };

        private readonly Func<string> _label;
        private readonly Action? _onClick;
        private readonly Action<UiRect, UiRect>? _anchoredClick;
        private readonly Func<Task>? _async;
        private readonly Action<Exception>? _error;
        private readonly UiWidget? _child;
        private readonly GlassButtonOptions _options;
        private Task? _pending;
        private GlassPress _press;
        private CommandLight _commandLight;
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

        private bool Floating => _child is not null || _options.Style == GlassButtonStyle.Glass || _options.Appearance is not null;
        protected override float FontSize => ButtonFont(_options.Size);
        protected override UiControlTypographyScope BeginContentText(UiControlContext context) =>
            context.BeginTypography<UiRegularTypeface>(FontSize, MathF.Ceiling(FontSize * 1.23f), 0);

        private float ControlHeight => Glass.ControlHeight(_options.Size);
        private float IconSize => _options.Icon.IsEmpty ? 0 :
            _options.IconOnly && _options.Icon.SizeHint > 0 ? Math.Min(_options.Icon.SizeHint, ControlHeight - 4) :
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
            float h = ControlHeight;
            if (_child is not null)
            {
                _childSize = c.Immediate.MeasureClippedLayoutDecoration(_child, c.LayoutConstraints);
                return new(_options.Width ?? _childSize.X, _childSize.Y);
            }
            _textWidth = _options.IconOnly ? 0 : c.MeasureText(_text).X;
            float width = _options.IconOnly ? h : h + _textWidth + (IconSize > 0 ? IconSize + Gap(_options.Size) : 0);
            return new(_options.Width ?? MathF.Ceiling(width), h);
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

            using var control = !disable && !hit.FocusVisible && !_options.AsLink && !_options.IconOnly &&
                _child is null && IconSize == 0 && r.Height == 24 && _options.Appearance is null &&
                _options.Style is GlassButtonStyle.Standard or GlassButtonStyle.Primary or GlassButtonStyle.Glass
                ? SystemView(c,MacPalette.For(c),_options.Style switch
                {
                    GlassButtonStyle.Glass => UiSystemControl.GlassButtonLabel,
                    GlassButtonStyle.Primary => UiSystemControl.DefaultButton,
                    _ => UiSystemControl.Button
                },r,_text,pressed:hit.Held) : default;
            float opacity = !c.IsEnabled || _options.Disabled ? .4f : 1;
            var body = r;
            float inkGain = 1, commandScale = 1;
            UiColor ink;
            // The standard glass command settles into an opaque, rounded
            // bezel while the host is inactive. Custom floating content keeps
            // the appearance selected by its caller.
            if (_options.Style == GlassButtonStyle.Glass && _options.Appearance is null && _child is null &&
                c.Theme.ForcedColors is null && !ui.IsHostWindowActive)
            {
                var p = MacPalette.For(c);
                DesktopBezel.InactiveCommand(c,r,p.Dark);
                if (r.Height == 24 && IconSize == 0 && SystemCaption(c,p,UiSystemControl.GlassButtonLabel,r,_text))
                    return;
                ink = p.Dark ? new(255,255,255,64) : new(0,0,0,81);
            }
            else if (Floating && !c.Theme.ReduceTransparency && c.Theme.ForcedColors is null)
            {
                bool standard = _options.Style == GlassButtonStyle.Glass && _options.Appearance is null && _child is null;
                var palette = MacPalette.For(c);
                var surface = standard ? (palette.Dark ? DarkCommand : LightCommand) : Style;
                ink = Ink(c,surface);
                if (standard)
                {
                    // Restore the dark caption's contrast over the light
                    // material without changing its type size or weight.
                    if (!palette.Dark && opacity == 1) inkGain = 1 / (1 - surface.Tint);
                    var light = _commandLight.Sample(c,motion,r,hit,palette.Dark,surface.Tint,out var tint,out commandScale,out float emphasis);
                    body = Center(r,r.Width*commandScale,r.Height*commandScale);
                    bool coat = DesktopLayers.Supports(c,palette) && !hit.FocusVisible && !disable && c.IsEnabled &&
                        IconSize == 0 && !_options.IconOnly && r.Height == 24;
                    float alpha = coat && palette.Dark ? 33f/255 : 0;
                    Draw(c,body,surface,light:light with { CompositedTint = alpha },tint:tint,
                        radius:surface.Radius*commandScale,restHeight:r.Height,cohesive:true,ink:ink);
                    if (coat)
                    {
                        var color = palette.Dark ? new UiColor(255,255,255) : new UiColor(0,0,0);
                        var fill = new UiPaintLayer(body,color,6*commandScale,FillAlpha:alpha,Circular:true);
                        using var layers = ui.BeginDisplayLayers(body,fill,captions:1,captionScale:commandScale,captionEmphasis:emphasis);
                        c.Frame(body,Opacity(color,alpha),default,6*commandScale,0);
                        // The caption lifts about the center of the bezel. Its
                        // resting text width would crop a sustained press.
                        _swap.Paint(c,motion,_text,r,Opacity(ink,opacity),useBaseline:true,inkGain:inkGain);
                        return;
                    }
                }
                else
                {
                    body = _press.Step(c,motion,r,hit,_options.Pull);
                    Draw(c,body,surface,_press.Pressure,opacity,_press.Light,restHeight:r.Height,cohesive:true,
                        ink:_child is null ? ink : null);
                }
                Focus(c,body,hit.FocusVisible,surface.Radius);
                if (standard && !disable && IconSize == 0 && r.Height == 24 &&
                    SystemCaption(c,palette,UiSystemControl.GlassButtonLabel,r,_text)) return;
                ink = standard && opacity < 1
                    ? palette.Dark ? new(255,255,255,66) : new(0,0,0,77)
                    : Opacity(ink,opacity);
            }
            else
            {
                var style = _options.AsLink ? GlassButtonStyle.Plain : _options.Style;
                if (!disable && !Floating && !_options.IconOnly && IconSize == 0 && r.Height == 24 &&
                    style is GlassButtonStyle.Standard or GlassButtonStyle.Primary)
                {
                    var palette = MacPalette.For(c);
                    var part = style == GlassButtonStyle.Primary ? UiSystemControl.DefaultButton : UiSystemControl.Button;
                    if (SystemCaption(c, palette, part, r, _text, pressed: hit.Held))
                    {
                        if (hit.FocusVisible) MacFocus(c,r,6,palette);
                        return;
                    }
                }
                ink = PaintCommand(c,r,hit,style,disable || !c.IsEnabled);
            }
            if (_child is not null)
            {
                var rect = Center(body, _childSize.X, _childSize.Y);
                ui.RenderClippedLayoutChild(_child, rect, body);
                return;
            }
            if (commandScale == 1)
            {
                PaintContent(c,motion,r,body,ink,hit,inkGain);
                return;
            }
            // Magnify the existing glyph coverage around the same pivot as
            // the lens. Re-measuring at a new font size would snap the baseline.
            var content = c.Immediate.DeferLayoutPaint();
            try
            {
                using (content.Capture())
                    PaintContent(c,motion,r,r,ink,hit,inkGain);
                var center = Mid(r);
                content.Append(Matrix3x2.CreateScale(commandScale,new Vector2(center.X,center.Y)));
            }
            finally { content.Dispose(); }
        }

        private void PaintContent(UiControlContext c, in GlassMotion motion, UiRect r, UiRect body,
            UiColor ink, UiButtonInteraction hit, float inkGain)
        {
            float gap = !_options.IconOnly && IconSize > 0 ? Gap(_options.Size) : 0;
            float textWidth = MathF.Max(0, MathF.Min(_textWidth + 2, r.Width - IconSize - gap));
            var row = Center(body, textWidth + gap + IconSize, r.Height);
            bool start = _options.IconPosition == GlassIconPosition.Start;
            if (IconSize > 0)
                _options.Icon.Paint(c, new(row.X + (start ? 0 : textWidth + gap), row.Y + (row.Height - IconSize) / 2,
                    IconSize, IconSize), ink, hit);
            if (!_options.IconOnly && textWidth > 0)
                _swap.Paint(c, motion, _text, new(row.X + (start ? IconSize + gap : 0), row.Y, textWidth, row.Height), ink,
                    useBaseline: true, inkGain: inkGain);
        }
    }

    // The contact highlight spreads from the press independently of the
    // short spring that lifts the caption and bezel together.
    private struct CommandLight
    {
        private UiVector2 _offset;
        private DesktopTransition _zoom;
        private double _down, _up;
        private bool _active, _held;

        internal GlassLight Sample(UiControlContext c, in GlassMotion motion, UiRect r, UiButtonInteraction hit,
            bool dark, float rest, out float tint, out float scale, out float emphasis)
        {
            tint = rest;
            scale = 1;
            emphasis = 0;
            if (motion.Reduced)
            {
                this = default;
                if (hit.Held) tint += dark ? .1f : .075f;
                return default;
            }
            var center = Mid(r);
            double now = motion.Now;
            if (!_held && (hit.Held || hit.Activated))
            {
                var pointer = c.Immediate.GetMousePos();
                _offset = c.Immediate.IsMouseDown(0) ? new(pointer.X-center.X,pointer.Y-center.Y) : default;
                _active = true;
                _down = _up = now;
            }
            if (_held && !hit.Held) _up = now;
            _held = hit.Held;
            // The key settles at 104%. A short press reverses the spring
            // before the first crest, keeping the outgoing velocity.
            scale += .04f * _zoom.Spring(motion,_held ? 1 : 0,delay: .005,
                frequency: _held ? 17.6 : 19.2,damping: _held ? .64 : .70);
            if (!_active) return default;
            float age = (float)(now - _down);
            float elapsed = _held ? 0 : (float)(now - _up);
            if (elapsed >= 1.15f)
            {
                _active = false;
                return default;
            }
            // The short press tint and the softer reflection have separate lifetimes.
            float rise = dark
                ? 1 - MathF.Exp(-31 * MathF.Max(0,age-.008f))
                : 1 - MathF.Exp(-28 * MathF.Max(0,age-.017f));
            // On dark material the reflection is still spreading when
            // a short tap ends. Complete that part of the rise before
            // fading. For a long hold only the time since release matters.
            float contact = (float)(_up - _down);
            float linger = dark ? .055f + (2f/3)*MathF.Max(0,.135f-contact) : .065f;
            // The returning reflection spreads beyond the bezel. Its last
            // fraction fades faster than the light near the contact point.
            float fade = MathF.Max(0,elapsed-linger);
            float decay = MathF.Exp(-(dark ? 5.3f : 5.5f)*fade - (dark ? 1.25f : 2)*MathF.Max(0,fade-.29f));
            if (!_held || age < .25f) motion.Again();

            float reach = MathF.Max(28,r.Height*(dark ? 1.55f : 1.18f)) *
                (1 + 1.4f*GlassMotion.Smooth(elapsed/.27f));
            // As contact settles the reflected light gathers around the
            // pointer. It spreads again on release, before the surface fades.
            float concentration = _held ? GlassMotion.Smooth((age - .12f) / .1f) : 0;
            reach *= 1 - (dark ? .08f : .33f) * concentration;
            var origin = new UiVector2(center.X+_offset.X,center.Y+_offset.Y);
            float glow;
            if (dark)
            {
                if (_held) tint += .1f + .025f * concentration;
                glow = (_held ? .026f + .48f * rise - .04f * concentration : .465f * rise) * decay;
                // The highlight also raises the contrast of the title.
                // It relaxes with the reflection after release.
                float contrast = 1 - MathF.Exp(-21 * MathF.Max(0,age-.018f));
                emphasis = (_held ? .56f : .47f) * contrast * decay;
            }
            else
            {
                if (_held) tint += .067f-.040f*rise;
                else tint *= GlassMotion.Smooth(MathF.Max(0,elapsed-.24f)/.36f);
                glow = (2.38f + 3.42f * concentration) * rise * decay;
                // The residual light washes out the thinnest parts of
                // dark strokes, retaining the contrast of their centers.
                emphasis = _held ? .086f-.058f*GlassMotion.Smooth(age/.15f) : -.073f*rise*decay;
            }
            // After the contact has settled, the surface briefly loses
            // the contact light before its release reflection spreads.
            // A quick tap carries the existing light straight through.
            if (!_held && contact > .33f && elapsed < .014f)
            {
                float reflection = 1 - GlassMotion.Smooth((contact-.33f)/.016f)
                    * (1 - GlassMotion.Smooth((elapsed-.004f)/.010f));
                glow *= reflection;
                emphasis *= reflection;
                tint = float.Lerp(rest, tint, reflection);
            }
            // Once the caption is back at rest, less than half a step
            // of 8-bit coverage rounds to the original glyph. Keep fading
            // the glass without resubmitting an unchanged label.
            if (scale == 1 && MathF.Abs(emphasis) < .5f / 255) emphasis = 0;
            return new(origin,0,glow,reach);
        }
    }

    private static float ButtonFont(GlassSize size) => size switch
    {
        GlassSize.Small => 11,
        GlassSize.Medium => 13,
        GlassSize.Large => 13,
        _ => 15
    };
    private static float Gap(GlassSize size) => size switch { GlassSize.Small => 6, GlassSize.ExtraLarge => 10, _ => 8 };
    // Route synchronous exceptions through the same completion path as delayed actions.
    private static async Task RunAction(Func<Task> action) => await action().ConfigureAwait(false);
}

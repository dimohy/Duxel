using Duxel.Core;
using static Duxel.LiquidGlass.GlassLens;

namespace Duxel.LiquidGlass;

public enum GlassTone
{
    Auto, Light, Dark
}
public enum GlassCheckboxShape
{
    Rounded, Circle
}

[UiDslOptions]
public sealed record GlassToggleOptions(string? Description = null, GlassSize Size = GlassSize.Medium,
    UiColor? Color = null, GlassTone Theme = GlassTone.Auto, bool Disabled = false,
    bool LabelFirst = false, float LensScale = 1.46f, float Refraction = 16, float KnobBounce = .18f,
    GlassCheckboxShape Shape = GlassCheckboxShape.Rounded, float Swell = 1.18f,
    bool ReducedMotion = false, string? AccessibleName = null, string? Name = null);

public static partial class Glass
{
    public static UiWidget Switch(string label, UiBinding<bool> value, GlassToggleOptions? options = null) =>
        new ToggleControl(label, value, options ?? new(), true);
    public static UiWidget Checkbox(string label, UiBinding<bool> value, GlassToggleOptions? options = null) =>
        new ToggleControl(label, value, options ?? new(), false);

    private static bool Night(UiControlContext c, GlassTone tone) =>
        tone == GlassTone.Dark || tone == GlassTone.Auto && Dark(c.Theme.WindowBg);
    private static UiColor TrackColor(bool dark) => dark ? new(52, 53, 59) : new(198, 197, 201);
    private static readonly UiColor Accent = new(50, 145, 255);

    private sealed class ToggleControl : GlassWidget
    {
        private readonly string _text;
        private readonly UiBinding<bool> _value;
        private readonly GlassToggleOptions _options;
        private readonly bool _switch;
        private UiAxisDragTracker _drag;
        private bool _sliding, _cancelled, _onAtPress;
        private float _dragPosition;
        private DesktopTransition _position, _pressure, _track;
        private Queue<(float Position, double Time)>? _trail;
        private bool _pressedBox, _wasLifted;
        private double _liftStarted, _liftEnd;
        private (double Time, float Pressure, float Position, float Fill)? _atRelease;

        internal ToggleControl(string label, UiBinding<bool> value, GlassToggleOptions options, bool toggleSwitch) :
            base(new(Tint: 0, ReducedMotion: options.ReducedMotion))
        {
            ArgumentNullException.ThrowIfNull(label);
            if (!Enum.IsDefined(options.Size) || options.Swell is not (> 0 and <= float.MaxValue)
                || options.KnobBounce is not (>= 0 and < 1) || options.LensScale is not (> 0 and <= float.MaxValue)
                || options.Refraction is not (>= 0 and <= float.MaxValue))
                throw new ArgumentOutOfRangeException(nameof(options));
            if (options.Name is not null)
                ArgumentException.ThrowIfNullOrWhiteSpace(options.Name);
            _text = label;
            _value = value ?? throw new ArgumentNullException(nameof(value));
            _options = options;
            _switch = toggleSwitch;
        }

        private float H => _switch ? ControlHeight(_options.Size) : _options.Size switch
        {
            GlassSize.Small => 14,
            GlassSize.Medium => 16,
            _ => 18
        };
        private float W => !_switch ? H : _options.Size switch
        {
            GlassSize.Small => 44,
            GlassSize.Medium => 54,
            GlassSize.Large => 64,
            _ => 80
        };
        protected override float FontSize => 13;

        protected override UiVector2 Measure(UiControlContext c)
        {
            if (_text.Length == 0)
                return new(W, H);
            using var typography = c.BeginTypography<UiRegularTypeface,Body>();
            float width = c.MeasureText(_text).X;
            bool two = _options.Description is { Length: > 0 };
            if (two)
            {
                using var detail = Font(c, 12);
                width = Math.Max(width, c.MeasureText(_options.Description!).X);
            }
            return new(W + 6 + MathF.Ceiling(width), Math.Max(H, two ? 35 : 16));
        }

        private static void CheckMark(UiControlContext c, UiRect r, float progress, UiColor ink)
        {
            if (progress == 1)
            {
                DesktopGlyphs.Draw(c,DesktopGlyphs.Shape.Check,r,ink);
                return;
            }
            float side = r.Height;
            UiVector2 Point(float x, float y) => new(r.X + x * side, r.Y + y * side);
            var a = Point(.23f, .52f);
            var join = Point(.42f, .7f);
            var end = Point(.79f, .3f);
            JoinedStroke(c, a, join, end, ink, side * .13f, progress);
        }

        protected override void Paint(UiControlContext c, UiRect r, in GlassMotion motion)
        {
            var ui = c.Immediate;
            if (_options.Disabled)
                ui.BeginDisabled();
            try
            {
                string inputId = _options.Name is { } field ? PrimaryInputId(field) : InputId;
                var action = _switch
                    ? ui.ProcessPlacedToggle<UiReleaseButtonBehavior>(c, inputId, r, out var id)
                    : ui.ProcessPlacedToggle<UiSpaceButtonBehavior>(c, inputId, r, out id);
                var name = _options.AccessibleName ?? _text;
                if (name.Length == 0)
                    name = _switch ? "Switch" : "Checkbox";
                bool labelFirst = _options.LabelFirst != c.RightToLeft;
                var box = new UiRect(labelFirst ? r.X + r.Width - W : r.X,r.Y + (r.Height-H)/2,W,H);
                if (ui.IsMouseClicked(0))
                    _pressedBox = action.Held && Contains(box, ui.GetMousePos());
                if (!action.Held || !_switch && !Contains(box, ui.GetMousePos()))
                    _pressedBox = false;
                bool value = _value.Value;
                bool? change = null;
                float travel = W - H * 1.5f;
                if (_switch && _drag.FollowPress(ui, action) is { } drag)
                {
                    switch (drag.Phase)
                    {
                        case UiDragPhase.Started:
                            _cancelled = _sliding = false;
                            _onAtPress = value;
                            _dragPosition = value ? 1 : 0;
                            (_trail ??= new()).Clear();
                            _trail.Enqueue((0, motion.Now));
                            break;
                        case UiDragPhase.Cancelled:
                            _sliding = false;
                            _cancelled = true;
                            break;
                        default:
                            if (drag.Phase == UiDragPhase.Moved)
                            {
                                _trail!.Enqueue((drag.Total, motion.Now));
                                while (_trail.Count > 2 && motion.Now - _trail.Peek().Time > .08)
                                    _trail.Dequeue();
                            }
                            _sliding |= MathF.Abs(drag.Total) >= 3;
                            _dragPosition = Math.Clamp((_onAtPress ? 1 : 0) + (c.RightToLeft ? -drag.Total : drag.Total) / travel, 0, 1);
                            if (drag.Phase == UiDragPhase.Released)
                            {
                                if (_sliding)
                                {
                                    var first = _trail!.Peek();
                                    double span = motion.Now - first.Time;
                                    double speed = span is > 0 and <= .16 ? (drag.Total - first.Position) / span : 0;
                                    change = Math.Abs(speed) >= 110 ? (speed > 0) != c.RightToLeft : _dragPosition > .5f;
                                }
                                _sliding = false;
                            }
                            break;
                    }
                }
                if (action.Activated && (!_cancelled || !ui.IsMouseReleased(0)))
                    change ??= !value;
                if (change is { } next && value != next && c.IsEnabled)
                {
                    using var activation = ui.BeginControlActivation(inputId, _value);
                    _value.Value = next;
                    value = _value.Value;
                }
                ui.PublishPlacedToggle<UiReleaseButtonBehavior>(id, name, r,
                    _switch ? UiAccessibilityRole.Switch : UiAccessibilityRole.Checkbox, value);

                var palette = MacPalette.For(c);
                bool dark = _options.Theme == GlassTone.Auto ? palette.Dark : Night(c, _options.Theme);
                if (dark != palette.Dark) palette = palette with { Dark=dark };
                if (_options.Color is { } tint && palette.Forced is null) palette = palette with { Accent=tint };
                float target = _sliding ? _dragPosition : value ? 1 : 0;
                // The switch well changes color before the thumb reaches the
                // other stop. A drag follows the pointer directly. The label
                // does not need to repaint while the thumb moves.
                float p = target, fill = target, press = 0;
                if (_switch)
                {
                    var thumbMotion = new GlassMotion(c,Style,box);
                    bool lifting = _pressedBox && c.IsEnabled && ui.IsHostWindowActive;
                    // Lifting and settling are different motions. The resting tint starts
                    // to recede before the thumb travels back across the track.
                    // A tap waits for pickup before sliding. In the on state
                    // the colored well takes longer to lift clear of the rail.
                    // Use contact time because the ease curve already looks
                    // almost flat several frames before pickup is complete.
                    if (lifting && !_wasLifted)
                        _liftStarted = thumbMotion.Now;
                    double contact = _wasLifted ? thumbMotion.Now - _liftStarted : 0;
                    double liftDelay = _onAtPress ? .035 : .014;
                    const double liftTime = .2;
                    // Interpolate through the narrow crossover. Consecutive
                    // frames at the same nominal tap length can straddle it.
                    double ready = Math.Clamp((contact - (_onAtPress ? .330 : .205))/.010,0,1);
                    if (_wasLifted && !lifting)
                    {
                        // If release catches the thumb at the crest, keep it
                        // raised until the travel spring takes over.
                        double crest = contact >= liftDelay + liftTime ? 1-ready : 0;
                        _liftEnd = thumbMotion.Now + .014 + .020*crest;
                    }
                    bool interrupted = thumbMotion.Reduced || !c.IsEnabled || !ui.IsHostWindowActive || _cancelled;
                    if (interrupted) _liftEnd = 0;
                    // Finish the scheduled handoff even when the first frame
                    // after it is also the beginning of another press.
                    bool returning = _liftEnd > 0 && thumbMotion.Now >= _liftEnd;
                    if (returning || !lifting && _liftEnd == 0)
                    {
                        press = _pressure.Spring(thumbMotion,0,.004,14.4,.74,duration:.26,
                            startTime: returning ? _liftEnd : null);
                        _liftEnd = 0;
                    }
                    if (lifting || _liftEnd > 0)
                    {
                        press = _pressure.Sample(thumbMotion,1,liftTime,new(.42,0,.58,1),liftDelay);
                        if (lifting) _liftEnd = 0;
                        else thumbMotion.Again();
                    }
                    press = Math.Clamp(press,0,1);
                    // A medium switch travels 18 pt. On the desktop the
                    // last part of the stroke crosses its stop by about half
                    // a point, then settles. A direct drag has no easing.
                    double travelDelay = .034 - .020 * ready - .002 * press;
                    p = _position.Spring(thumbMotion,target,travelDelay,13.5,
                        damping: .8 - .5 * _options.KnobBounce,snap: _sliding,duration:.288);
                    // The desaturating track starts almost immediately and
                    // takes longer to lose its last trace of color.
                    fill = _track.Spring(thumbMotion,target,value ? .025-.018*ready : .004,
                        frequency: value ? 13.85 : 13.65,snap: _sliding);

                    // The bevel and the well pause together as the pointer
                    // leaves the glass. The value is committed immediately.
                    if (lifting || interrupted)
                        _atRelease = null;
                    else if (_wasLifted)
                        _atRelease = (thumbMotion.Now, press, p, fill);
                    else if (_atRelease is { } held && thumbMotion.Now - held.Time is >= 0 and < .018)
                        (press, p, fill) = (held.Pressure, held.Position, held.Fill);
                    else
                        _atRelease = null;
                    _wasLifted = lifting && !thumbMotion.Reduced;
                }
                float rad = _switch || _options.Shape == GlassCheckboxShape.Circle ? H / 2 : H * .3f;
                bool stable = !_sliding && !_position.Running && !_track.Running && press == 0;
                bool withCaption = !_switch && !labelFirst && _text.Length != 0 &&
                    string.IsNullOrEmpty(_options.Description) && r.Height == 16;
                // The lens can reach the title. Keep both in one paint
                // group so the title does not occlude the moving thumb and
                // switch the entire group to its Metal fallback mid-gesture.
                bool layerLabel = _switch && _text.Length > 0 && !action.FocusVisible &&
                    H == 24 && W == 54 && DesktopLayers.Supports(c,palette);
                float k = H / 24;
                var thumb = Move(Center(box,32*k,20*k),(p-.5f)*travel*(c.RightToLeft ? -1 : 1),0);
                using (var control = !action.FocusVisible && (_switch ? H == 24 && W == 54 :
                    _options.Shape == GlassCheckboxShape.Rounded && (withCaption || _text.Length == 0) && H == 16)
                    ? SystemView(c,palette,_switch ? UiSystemControl.Switch : UiSystemControl.Checkbox,
                        withCaption ? r : box, withCaption ? _text : "",value,_switch ? _pressedBox : action.Held)
                    : default)
                {
                    if (stable && withCaption && _options.Shape == GlassCheckboxShape.Rounded &&
                        SystemCaption(c,palette,UiSystemControl.Checkbox,r,_text,value,action.Held))
                    {
                        if (action.FocusVisible) MacFocus(c,box,rad,palette);
                        return;
                    }
                    bool native = stable && (_switch || _options.Shape == GlassCheckboxShape.Rounded)
                        && SystemPart(c,palette,_switch ? UiSystemControl.Switch : UiSystemControl.Checkbox,box,value,!_switch && action.Held);
                    // A title can overlap a neighbouring control's shadow. Compose the
                    // title and its mark together so their paint order remains intact.
                    float lift = motion.Reduced || palette.Opaque || palette.Contrast ? 0 : press;
                    float scale = 1 + lift * (_options.LensScale-1);
                    float growth = MathF.Max(0,scale-1);
                    var lens = Move(Center(thumb,k*(32*scale + 7*growth),k*(20*scale + 4*growth)),0,.5f*k*lift);
                    using var layers = native || action.FocusVisible ? default
                        : _switch ? DesktopLayers.Switch(c,box,palette,value,lens,fill,lift,stable,_sliding,
                            layerLabel ? r : box,layerLabel ? (_options.Description is { Length: > 0 } ? 2 : 1) : 0)
                        : _options.Shape == GlassCheckboxShape.Rounded
                        ? DesktopLayers.Choice(c,box,palette,false,value,action.Held,withCaption ? r : null) : default;
                    if (!native)
                    {
                        var outline = palette.Contrast ? palette.Ink : default;
                        var track = _switch
                            ? palette.SwitchTrack(c.IsEnabled, fill)
                            : palette.MarkFill(c.IsEnabled,value,action.Held);
                        if (_switch && dark && !palette.Contrast && fill > 0 && fill < 1)
                            track = Mix(track,palette.Thumb,.22f*fill*(1-fill));
                        if (_switch && !palette.Contrast)
                            track = Mix(track, dark ? new(255,255,255) : new(0,0,0), press * (dark ? .061f : .085f));
                        if (palette.Contrast)
                            c.Frame(box,track,outline,rad,1);
                        else if (_switch)
                            DesktopBezel.SwitchTrack(c, box, track, fill >= .5f && !palette.Inactive, dark);
                        else
                            DesktopBezel.Choice(c,box,track,_options.Shape == GlassCheckboxShape.Circle,
                                value && c.IsEnabled && !palette.Inactive,dark);
                        if (_switch)
                        {
                            if (!palette.Contrast && !palette.Opaque) DesktopBezel.SwitchShadow(c,thumb);
                            if (lift > .001f)
                                Draw(c,lens,ThumbGlass,lift,1,restHeight:20*k,radius:lens.Height/2,
                                    color:palette.Thumb,tint:1-.8f*lift,thumb:new(20,scale,_options.Refraction,2,FadeRim:true));
                            else if (palette.Contrast) c.Frame(thumb, palette.Thumb, palette.Ink, thumb.Height / 2, 1);
                            else DesktopBezel.SwitchThumb(c,thumb,palette.Thumb);
                        }
                        else
                        {
                            if (p > .02f) CheckMark(c,box,p,Opacity(palette.MarkInk(c.IsEnabled),p));
                        }
                    }
                    if (layerLabel) PaintLabel();
                    if (withCaption)
                    {
                        using var face = c.BeginTypography<UiRegularTypeface,Body>();
                        var label = c.MeasureTextBlock(_text);
                        // AppKit keeps the baseline stable for captions with descenders.
                        // On other hosts trim the padding around fallback glyphs.
                        var captionInk = palette.CaptionInk(c.IsEnabled);
                        float y = c.IndicatorBlockY(label, box.Y + box.Height * .5f, r.Y,
                            snapInk: c.Immediate.SystemAppearance.CompositesLayers ? null : captionInk);
                        c.TypographyTextBlock(label,new(box.X+W+6,y,Math.Max(0,r.Width-W-6),r.Height),
                            captionInk);
                    }
                }
                if (action.FocusVisible) MacFocus(c,box,rad,palette);
                if (!withCaption && !layerLabel && _text.Length > 0) PaintLabel();

                void PaintLabel()
                {
                    const float gap = 6;
                    float width = r.Width - W - gap, x = labelFirst ? r.X : r.X + W + gap;
                    float cy = Mid(r).Y;
                    var ink = c.IsEnabled ? palette.Ink : palette.Disabled;
                    bool two = _options.Description is { Length: > 0 };
                    if (_switch && !two && !c.RightToLeft && _text.Length <= 256 &&
                        _text.AsSpan().IndexOfAny('\r', '\n', '\t') < 0)
                    {
                        using var face = c.BeginTypography<UiRegularTypeface, Body>();
                        var block = c.MeasureTextBlock(_text);
                        // On fractional displays the thumb and glyphs may round
                        // in opposite directions. Follow the resting image through
                        // the whole press, even while the glass lens is raised.
                        if (!ui.SystemAppearance.CompositesLayers && !palette.UsesAppKit && !palette.Contrast)
                            cy = Mid(UiImmediateContext.SnapControlImage(thumb, ui.ContentScale)).Y;
                        // AppKit rounds a fractional field origin up. Center the same
                        // ink first, then put the native field on the device pixel grid.
                        float y = c.IndicatorBlockY(block, cy, cy - block.Size.Y * .5f,
                            snapInk: palette.CaptionInk(c.IsEnabled));
                        if (palette.UsesAppKit && c.Immediate.TextScale == 1)
                        {
                            float scale = c.Immediate.ContentScale;
                            y = MathF.Round(y * scale, MidpointRounding.AwayFromZero) / scale;
                        }
                        using var clip = block.Size.X > width ? c.Clip(new(x, r.Y, width, r.Height)) : default;
                        PaintDesktopLabel(c, palette, UiSystemControl.Label,
                            new(x, y, block.Size.X, block.Size.Y), _text, block);
                        return;
                    }
                    using (Font(c, 13))
                        Label(c, _text, new(x, cy - (two ? 18 : 9), width, 18), ink, GlassAlignment.Start);
                    if (two)
                    {
                        using var detail = Font(c, 12);
                        Label(c, _options.Description!, new(x, cy, width, 18), palette.Secondary, GlassAlignment.Start);
                    }
                }
            }
            finally { if (_options.Disabled) ui.EndDisabled(); }
        }
    }
}

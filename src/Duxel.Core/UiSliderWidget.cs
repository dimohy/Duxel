namespace Duxel.Core;

public enum UiSliderSize {Small,Medium}
public enum UiSliderStepping { IntegralDefault, IncludeEndpoints }
public readonly record struct UiSliderOptions(float Minimum,float Maximum,float? Step=null,
    bool Vertical=false,bool Reversed=false,UiSliderSize Size=UiSliderSize.Medium)
{
    /// <summary>Controls marker painting independently from discrete value snapping.</summary>
    public bool ShowStepMarkers { get; init; } = true;
    /// <summary>Allows an ordered input batch to collapse consecutive moves while this slider
    /// holds pointer capture. Use when bindings only need the latest position, without intermediate value notifications.</summary>
    public bool CoalescePointerMoves { get; init; }
    /// <summary>When set, a drag changes the value by this many units per pixel from its starting position.</summary>
    public float? PointerUnitsPerPixel { get; init; }
    /// <summary>Uses continuous pointer values without a step, and preserves both endpoints with a step.</summary>
    public UiSliderStepping Stepping { get; init; }
    internal bool AxisKeyboardNavigation { get; init; }
    internal int InteriorTickCount { get; init; }
    internal bool ContinuousKeyboardValues { get; init; }
    private double Span => (double)Maximum - Minimum;
    internal double SmallChange => InteriorTickCount > 0 ? Span / Intervals
        : Step ?? (Stepping == UiSliderStepping.IncludeEndpoints ? Span / 100 : 1);
    internal bool HasDiscreteTicks => InteriorTickCount > 0 || Step.HasValue;
    internal double TickFraction => InteriorTickCount > 0 ? 1 / Intervals : Step is { } step ? step / Span : 0;
    internal double LastInteriorTick => HasDiscreteTicks ? Intervals - 1 : 0;
    private double Intervals
    {
        get
        {
            if (InteriorTickCount > 0)
                return InteriorTickCount + 1d;
            if (Step is not { } step)
                return 100;
            var count = Math.Ceiling(Span / step);
            return count > 1 && (float)(Minimum + (count - 1) * step) == Maximum ? count - 1 : count;
        }
    }
    private double PageIntervals => Math.Clamp(Math.Floor(Intervals / 10), 1, 10);
    internal double KeyboardPageChange => AxisKeyboardNavigation
        ? SmallChange * PageIntervals : ((double)Maximum - Minimum) / 10;
    public UiSliderOptions Validate()
    {
        if(!float.IsFinite(Minimum)||!float.IsFinite(Maximum)||Maximum<=Minimum||!float.IsFinite(Maximum-Minimum))
            throw new ArgumentOutOfRangeException(nameof(Maximum));
        if(Step is {} step&&(!float.IsFinite(step)||step<=0))throw new ArgumentOutOfRangeException(nameof(Step));
        if (PointerUnitsPerPixel is { } units && (!float.IsFinite(units) || units <= 0))
            throw new ArgumentOutOfRangeException(nameof(PointerUnitsPerPixel));
        if(Size is not (UiSliderSize.Small or UiSliderSize.Medium))throw new ArgumentOutOfRangeException(nameof(Size));
        if ((uint)Stepping > (uint)UiSliderStepping.IncludeEndpoints) throw new ArgumentOutOfRangeException(nameof(Stepping));
        return this;
    }
    public float Clamp(float value)
    {
        if(!float.IsFinite(value))throw new ArgumentOutOfRangeException(nameof(value));
        return Math.Clamp(value,Minimum,Maximum);
    }
    public float Snap(double value)
    {
        if (Stepping == UiSliderStepping.IncludeEndpoints)
        {
            var bounded = Math.Clamp(value, Minimum, Maximum);
            if (InteriorTickCount > 0)
            {
                var lower = Math.Floor((bounded - Minimum) / Span * Intervals);
                var first = CountedValue(lower);
                var second = CountedValue(Math.Min(lower + 1, Intervals));
                return bounded - first <= second - bounded ? first : second;
            }
            if (Step is not { } discrete || bounded == Minimum || bounded == Maximum)
                return (float)bounded;
            var grid = Math.Clamp(Minimum + Math.Round((bounded - Minimum) / discrete, MidpointRounding.AwayFromZero) * discrete,
                Minimum, Maximum);
            return (float)(Maximum - bounded < Math.Abs(grid - bounded) ? Maximum : grid);
        }
        var step=(double)(Step??1);
        var last=Math.Floor(((double)Maximum-Minimum)/step);
        var index=Math.Clamp(Math.Floor((value-Minimum)/step+.5),0,last);
        return (float)Math.Clamp(Minimum+index*step,Minimum,Maximum);
    }
    public float Fraction(float value)=>(Clamp(value)-Minimum)/(Maximum-Minimum);

    private float CountedValue(double index) => index <= 0 ? Minimum : index >= Intervals ? Maximum
        : (float)(Minimum + Span * index / Intervals);

    internal bool IsReversedInLayout(bool rightToLeft) => Reversed ^ (!Vertical && rightToLeft);

    internal float? ValueForKey(UiKey key, float value, bool reversed, float minimum, float maximum)
    {
        if (key == UiKey.Home)
            return AxisKeyboardNavigation ? minimum : Math.Clamp(Snap(Minimum), minimum, maximum);
        if (key == UiKey.End)
            return AxisKeyboardNavigation ? maximum : Math.Clamp(Snap(Maximum), minimum, maximum);

        var horizontalSign = reversed ? -1 : 1;
        var verticalSign = Reversed ? -1 : 1;
        var pageSign = AxisKeyboardNavigation && Vertical ? verticalSign : 1;
        var page = key is UiKey.PageUp or UiKey.PageDown;
        var direction = key switch
        {
            UiKey.LeftArrow when !AxisKeyboardNavigation || !Vertical => -horizontalSign,
            UiKey.RightArrow when !AxisKeyboardNavigation || !Vertical => horizontalSign,
            UiKey.DownArrow when !AxisKeyboardNavigation || Vertical => -verticalSign,
            UiKey.UpArrow when !AxisKeyboardNavigation || Vertical => verticalSign,
            UiKey.PageUp => pageSign,
            UiKey.PageDown => -pageSign,
            _ => 0
        };
        if (direction == 0)
            return null;

        double candidate;
        if (AxisKeyboardNavigation && Step is { } step)
        {
            var snapped = Snap(value);
            var intervals = Intervals;
            var index = snapped == Maximum ? intervals : Math.Round(((double)snapped - Minimum) / step);
            var target = Math.Clamp(index + direction * (page ? PageIntervals : 1), 0, intervals);
            candidate = target == intervals ? Maximum : Minimum + target * step;
        }
        else
            candidate = value + direction * (page ? KeyboardPageChange : SmallChange);

        return ContinuousKeyboardValues ? (float)Math.Clamp(candidate, minimum, maximum)
            : Math.Clamp(Snap(candidate), minimum, maximum);
    }
}

/// <summary>Local geometry supplied by a presentation and consumed by the input policy.</summary>
public readonly record struct UiSliderLayout(UiVector2 Size,UiRect Track,float ThumbDiameter,float InnerThumbRadius)
{
    internal float InteriorTickInset { get; init; }
    internal UiVector2? PrimaryThumbSize { get; init; }
    internal UiVector2? SecondaryThumbSize { get; init; }

    internal float TrackOffset(float fraction, bool vertical)
    {
        var length = vertical ? Track.Height : Track.Width;
        return fraction is > 0 and < 1
            ? InteriorTickInset + (length - 2 * InteriorTickInset) * fraction
            : length * fraction;
    }

    internal double TrackFraction(float offset, UiSliderOptions options)
    {
        var length = options.Vertical ? Track.Height : Track.Width;
        offset = Math.Clamp(offset, 0, length);
        if (InteriorTickInset == 0 || !options.HasDiscreteTicks)
            return offset / length;

        var interval = options.TickFraction;
        var lastInterior = options.LastInteriorTick;
        if (lastInterior < 1)
            return offset < length / 2 ? 0 : 1;
        var innerFraction = (offset - InteriorTickInset) / (length - 2 * InteriorTickInset);
        var rawIndex = innerFraction / interval;
        var lowerIndex = Math.Floor(rawIndex);
        var nearest = options.InteriorTickCount > 0 && rawIndex - lowerIndex == .5 ? lowerIndex
            : Math.Round(rawIndex, MidpointRounding.AwayFromZero);
        var index = Math.Clamp(nearest, 1, lastInterior);
        var fraction = index * interval;
        var distance = Math.Abs(offset - TrackOffset((float)fraction, options.Vertical));
        if (offset < distance || options.InteriorTickCount > 0 && offset == distance)
            return 0;
        return length - offset < distance || options.InteriorTickCount == 0 && length - offset == distance ? 1 : fraction;
    }
}
public readonly record struct UiSliderInteraction(float Value,bool Changed,UiButtonInteraction Control)
{
    internal int CompletedChanges { get; init; }
    internal UiInteraction PointerInteraction { get; init; }
    internal UiInteraction ExternalInteraction { get; init; }

    internal UiSliderInteraction Publish(UiImmediateContext ui, UiControlInteraction? source, bool? thumbHovered = null,
        bool readExternalWhenDisabled = false)
    {
        if (source is null)
            return this;
        var input = Control with { Hovered = thumbHovered ?? Control.Hovered, Held = PointerInteraction == UiInteraction.Press };
        return this with
        {
            ExternalInteraction = source.Update(ui, input, ui.IsControlEnabled, PointerInteraction == UiInteraction.Drag,
                readExternalWhenDisabled)
        };
    }
}
internal delegate void UiSliderOverlay(UiImmediateContext ui, UiRect bounds, UiSliderLayout layout,
    UiSliderOptions options, UiSliderInteraction first, UiSliderInteraction? second);
internal delegate UiSliderLayout UiSliderMeasure(UiControlContext context, UiSliderOptions options, UiVector2 requested,
    bool constrainLayout);
internal delegate bool UiSliderThumbHover(UiImmediateContext ui, UiRect bounds, UiSliderLayout layout,
    UiSliderOptions options, UiSliderInteraction interaction, UiVector2? thumbSize, bool canHover);
internal sealed record UiSliderDecoration(UiSliderOverlay Draw, UiSliderMeasure? Measure = null, bool PaintDefault = true,
    bool AllowsVisualOverflow = false, UiSliderThumbHover? ThumbHover = null, bool ReadDisabledThumbInteractions = false);
public interface IUiSliderBehavior
{
    static abstract UiSliderInteraction Process(UiControlContext context,string id,UiRect bounds,
        UiSliderLayout layout,UiSliderOptions options,float value);
}
public interface IUiSliderPresentation
{
    /// <summary>Measurement depends only on options, requested size, constraints and the current layout environment.</summary>
    static virtual bool CanRetainMeasurement => false;
    static abstract UiSliderLayout Measure(UiControlContext context,UiSliderOptions options,UiVector2 requestedSize);
    static virtual UiSliderLayout Arrange(UiControlContext context,UiSliderLayout layout,UiSliderOptions options,UiVector2 allocatedSize)
        =>throw new NotSupportedException("This Slider presentation must implement Arrange to accept a different parent allocation.");
    static abstract void Paint(UiControlContext context,UiRect bounds,UiSliderLayout layout,
        UiSliderOptions options,UiSliderInteraction interaction);
}
public readonly struct UiFluentSliderBehavior:IUiSliderBehavior
{
    public static UiSliderInteraction Process(UiControlContext context,string id,UiRect bounds,
        UiSliderLayout layout,UiSliderOptions options,float value)=>context.Slide(id,bounds,layout,options,value);
}

/// <summary>Shared configuration and drag state for a single-value slider.</summary>
public abstract class UiSliderControl : UiControlWidget
{
    private UiSliderOptions _options;
    private UiVector2 _size;

    private protected UiSliderControl(float minimum, float maximum, float? step, UiWidgetIdentity identity) : base(identity)
        => _options = new UiSliderOptions(minimum, maximum, step).Validate();

    /// <summary>Whether the most recent traversal held this slider's pointer capture.</summary>
    public bool IsPointerDragging { get; private protected set; }
    public UiSliderOptions Options
    {
        get=>_options;
        set{ThrowIfDisposed();var options=value.Validate();if(_options==options)return;_options=options;RequestRebuild();}
    }
    public UiVector2 Size
    {
        get=>_size;
        set{ThrowIfDisposed();if(_size==value)return;_size=value;RequestRebuild();}
    }
}

public class UiSlider<TBehavior,TPresentation>:UiSliderControl, IUiLabelTarget
    where TBehavior:IUiSliderBehavior where TPresentation:IUiSliderPresentation
{
    private string _label;
    private UiBinding<float>? _value;
    private UiSliderDecoration? _decoration;
    private UiControlInteraction? _interactionSource;
    internal Action<UiSliderLayout>? OnSliderLayout { get; set; }
    public UiSlider(string label,UiBinding<float> value,float minimum=0,float maximum=100,float? step=null,
        UiWidgetIdentity identity=UiWidgetIdentity.Instance):base(minimum,maximum,step,identity)
    {
        ArgumentNullException.ThrowIfNull(label);ArgumentNullException.ThrowIfNull(value);
        _label=label;_value=value;
    }
    public UiSlider(string label, UiBinding<float> value, float minimum, float maximum, float? step,
        UiWidgetIdentity identity, Action? onValueChangeFinished) : this(label, value, minimum, maximum, step, identity)
        => OnValueChangeFinished = onValueChangeFinished;

    /// <summary>Shares the slider's pointer and focus state with other controls and decorations.</summary>
    public UiSlider(UiInteractionSource interactionSource, string label, UiBinding<float> value, float minimum = 0,
        float maximum = 100, float? step = null, UiWidgetIdentity identity = UiWidgetIdentity.Instance,
        Action? onValueChangeFinished = null) : this(label, value, minimum, maximum, step, identity, onValueChangeFinished)
    {
        ArgumentNullException.ThrowIfNull(interactionSource);
        AttachInteractionSource(interactionSource);
    }

    /// <summary>Runs after the binding update when pointer, keyboard or accessibility input finishes.</summary>
    public Action? OnValueChangeFinished { get; set; }
    public string Label
    {
        get=>_label;
        set{ThrowIfDisposed();ArgumentNullException.ThrowIfNull(value);if(string.Equals(_label,value,StringComparison.Ordinal))return;_label=value;RequestRebuild();}
    }
    public UiBinding<float> Value=>_value??throw new ObjectDisposedException(nameof(UiSlider<TBehavior,TPresentation>));
    protected virtual void OnChanged(float value)=>Value.Value=value;
    internal void AttachInteractionSource(UiInteractionSource source, Action<UiInteraction>? localChanged = null)
        => _interactionSource = new(source, RequestFrame, localChanged);
    internal void AttachOverlay(UiWidget? content, UiSliderOverlay draw) => AttachDecoration(new(draw), content);
    internal void AttachDecoration(UiSliderDecoration decoration, params UiWidget?[] children)
    {
        for (var i = 0; i < children.Length; i++)
            if (children[i] is { } child)
                OwnChild($"SliderDecoration{i}", child);
        _decoration = decoration;
    }
    protected override bool CanRetainMeasurement => TPresentation.CanRetainMeasurement && _decoration?.Measure is null;
    internal override bool AllowsVisualOverflow => base.AllowsVisualOverflow || _decoration?.AllowsVisualOverflow == true;
    protected override UiVector2 MeasureContent(UiControlContext context)
        => context.Immediate.MeasureSlider<TPresentation>(Options, Size, _decoration);
    protected override void RenderControl(UiImmediateContext ui)
    {
        var value = _value!.Value;
        if (ui.Slider<TBehavior, TPresentation>(PrimaryInputId(Label), Label, ref value, Options, Size, constrainLayout: true, _decoration,
            _interactionSource, OnSliderLayout, out var completedChanges, out var pointerHeld, this))
            OnChanged(value);
        IsPointerDragging = pointerHeld;
        for (var i = 0; i < completedChanges; i++)
            OnValueChangeFinished?.Invoke();
    }
    private protected override void ReleaseOwnedResources()
    {
        _interactionSource?.Dispose();
        _interactionSource = null;
        OnSliderLayout = null;
        _value = null;
        _label = string.Empty;
        _decoration = null;
        OnValueChangeFinished = null;
        base.ReleaseOwnedResources();
    }
}

public readonly struct UiFluentSliderPresentation:IUiSliderPresentation
{
    public static bool CanRetainMeasurement => true;
    public static UiSliderLayout Arrange(UiControlContext context,UiSliderLayout layout,UiSliderOptions options,UiVector2 allocatedSize)
    {
        var main=options.Vertical?allocatedSize.Y:allocatedSize.X;
        var inset=MathF.Min(layout.ThumbDiameter/2,main/2);
        var track=options.Vertical?new UiRect((allocatedSize.X-layout.Track.Width)/2,inset,layout.Track.Width,MathF.Max(0,main-2*inset))
            :new UiRect(inset,(allocatedSize.Y-layout.Track.Height)/2,MathF.Max(0,main-2*inset),layout.Track.Height);
        return layout with{Size=allocatedSize,Track=track};
    }
    public static UiSliderLayout Measure(UiControlContext context,UiSliderOptions options,UiVector2 requestedSize)
    {
        if(!float.IsFinite(requestedSize.X)||!float.IsFinite(requestedSize.Y))throw new ArgumentOutOfRangeException(nameof(requestedSize));
        var small=options.Size==UiSliderSize.Small;
        var thumb=small?16f:20f;var cross=small?24f:32f;var rail=small?2f:4f;
        var size=options.Vertical?new UiVector2(MathF.Max(cross,requestedSize.X),MathF.Max(120,requestedSize.Y))
            :new UiVector2(MathF.Max(120,requestedSize.X>0?requestedSize.X:context.AvailableWidth),MathF.Max(cross,requestedSize.Y));
        var track=options.Vertical?new UiRect((size.X-rail)/2,thumb/2,rail,size.Y-thumb)
            :new UiRect(thumb/2,(size.Y-rail)/2,size.X-thumb,rail);
        return new(size,track,thumb,small?5:6);
    }
    public static void Paint(UiControlContext context,UiRect bounds,UiSliderLayout layout,
        UiSliderOptions options,UiSliderInteraction interaction)
    {
        var track=layout.Track with {X=bounds.X+layout.Track.X,Y=bounds.Y+layout.Track.Y};
        var enabled=context.IsEnabled;
        var external = interaction.ExternalInteraction;
        var held = interaction.Control.Held || (external & (UiInteraction.Press | UiInteraction.Drag)) != 0;
        var hovered = interaction.Control.Hovered || (external & UiInteraction.Hover) != 0;
        var state = !enabled ? UiButtonVisualState.Disabled : held ? UiButtonVisualState.Pressed
            : hovered ? UiButtonVisualState.Hover : UiButtonVisualState.Rest;
        var paint = UiFluentSliderPalette.Resolve(context.FluentColorScheme, state);
        var forcedColors = context.Theme.ForcedColors;
        var brand = paint.Fill;
        var neutral = paint.Rail;
        if (forcedColors is { } colors)
        {
            brand = enabled ? colors.Highlight : colors.GrayText;
            neutral = enabled ? colors.CanvasText : colors.GrayText;
        }
        var fraction=options.Fraction(interaction.Value);
        var reversed = options.IsReversedInLayout(context.RightToLeft);
        var position = reversed ? 1 - fraction : fraction;
        context.Frame(track,neutral,neutral,4,0);
        var filled=options.Vertical
            ?track with {Y=track.Y+track.Height*(options.Reversed?0:1-fraction),Height=track.Height*fraction}
            :track with {X=track.X+track.Width*(reversed?1-fraction:0),Width=track.Width*fraction};
        if(fraction>0)context.Frame(filled,brand,brand,4,0);
        if(options.ShowStepMarkers && options.Step is {} step)
        {
            var length=options.Vertical?track.Height:track.Width;
            var pitch=(double)length*step/(options.Maximum-options.Minimum);
            var mark = forcedColors?.HighlightText ?? paint.Surface;
            if(pitch<=1)context.Frame(track,mark,mark,4,0);
            else
            {
                // Clip the periodic pattern before emitting geometry, preserving its phase.
                var clip=context.ClipRect;
                var lower=options.Vertical?clip.Y-track.Y:clip.X-track.X;
                var upper=lower+(options.Vertical?clip.Height:clip.Width);
                var reverse = options.Vertical ? !reversed : reversed;
                // Reflect the entire one-unit marker, not just its leading coordinate.
                var markerOrigin = !options.Vertical && context.RightToLeft ? -1 : 0;
                lower -= markerOrigin;
                upper -= markerOrigin;
                if(reverse)(lower,upper)=(length-upper,length-lower);
                var first=Math.Max(1,Math.Ceiling(lower/pitch));
                var last=Math.Min(Math.Ceiling(length/pitch)-1,Math.Floor(upper/pitch));
                var count=checked((int)Math.Max(0,last-first+1));
                for(var index=0;index<count;index++)
                {
                    var offset=(float)((first+index)*pitch);if(reverse)offset=length-offset;
                    context.Frame(options.Vertical?new(track.X,track.Y+offset,track.Width,1)
                        :new(track.X+offset+markerOrigin,track.Y,1,track.Height),mark,mark,0,0);
                }
            }
        }
        var travel=options.Vertical?track.Height:track.Width;
        var inset=MathF.Min(layout.InnerThumbRadius,travel/2);
        var distance=Math.Clamp(position*travel,inset,travel-inset);
        var center=options.Vertical?new UiVector2(track.X+track.Width/2,track.Y+track.Height-distance)
            :new UiVector2(track.X+distance,track.Y+track.Height/2);
        var radius=layout.ThumbDiameter/2;
        context.Circle(center,radius,paint.ThumbBorder);
        context.Circle(center,radius-layout.ThumbDiameter*.05f,paint.Surface);
        context.Circle(center,layout.InnerThumbRadius,brand);
        if (interaction.Control.FocusVisible)
        {
            if (forcedColors is { } systemColors)
            {
                // Fluent's 2px outline starts inside the horizontal root and outside the vertical root.
                var insetX = options.Vertical ? -6 : 2;
                var outline = new UiRect(bounds.X + insetX, bounds.Y, MathF.Max(0, bounds.Width - 2 * insetX), bounds.Height);
                context.Frame(outline, default, systemColors.Highlight, 4, 2);
            }
            else
                context.FocusOutline(bounds, 4);
        }
    }
}

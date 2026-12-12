using System.Reflection;
using Duxel.Core;

[assembly: AssemblyMetadata("Duxel.Dsl.Input.Material.SliderState", "Duxel.Material3.Material3SliderState")]
[assembly: AssemblyMetadata("Duxel.Dsl.Input.Material.RangeSliderState", "Duxel.Material3.Material3RangeSliderState")]

namespace Duxel.Material3;

/// <summary>Owns a Material slider value and the number of ticks between its endpoints.</summary>
public sealed class Material3SliderState
{
    private float _value;
    private bool _shouldAutoSnap = true;
    private UiSliderLayout _layout;
    private object? _layoutOwner;
    private bool _vertical;
    private double? _rawOffset;
    private int _pointerDrags;
    private bool _programmaticDrag;

    public Material3SliderState(float value = 0, int steps = 0, float minimum = 0, float maximum = 1)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(steps);
        if (!float.IsFinite(value))
            throw new ArgumentOutOfRangeException(nameof(value));
        Options = (Material.SliderOptions(minimum, maximum, null) with { InteriorTickCount = steps }).Validate();
        _value = value;
        Binding = new(() => Value, next => Value = next);
    }

    internal UiSliderOptions Options { get; }
    public float Minimum => Options.Minimum;
    public float Maximum => Options.Maximum;
    public int Steps => Options.InteriorTickCount;
    public float CoercedValueAsFraction => Options.Fraction(Value);
    public bool IsDragging => _pointerDrags > 0 || _programmaticDrag;
    public UiBinding<float> Binding { get; }
    public event Action? Changed;

    /// <summary>Controls normalization of direct value writes. Pointer input always follows the tick grid.</summary>
    public bool ShouldAutoSnap
    {
        get => _shouldAutoSnap;
        set
        {
            if (_shouldAutoSnap == value)
                return;
            _shouldAutoSnap = value;
            Changed?.Invoke();
        }
    }

    public float Value
    {
        get => _value;
        set
        {
            var clamped = Options.Clamp(value);
            _rawOffset = null;
            SetValue(ShouldAutoSnap ? Options.Snap(clamped) : value);
        }
    }

    /// <summary>Applies a logical pixel delta toward the maximum using the latest measured track.</summary>
    public void DispatchRawDelta(float delta)
    {
        if (!float.IsFinite(delta))
            throw new ArgumentOutOfRangeException(nameof(delta));
        var length = _vertical ? _layout.Track.Height : _layout.Track.Width;
        if (_layoutOwner is null || length <= 0 || delta == 0)
            return;
        _rawOffset = (_rawOffset ?? _layout.TrackOffset(CoercedValueAsFraction, _vertical)) + delta;
        var offset = (float)Math.Clamp(_rawOffset.Value, 0, length);
        var fraction = _layout.TrackFraction(offset, Options with { Vertical = _vertical });
        SetValue(Options.Snap(Minimum + fraction * ((double)Maximum - Minimum)));
    }

    /// <summary>Starts a programmatic drag. Dispose the returned scope to end it.</summary>
    public IDisposable BeginDrag()
    {
        if (_programmaticDrag)
            throw new InvalidOperationException("This slider already has a programmatic drag.");
        var wasDragging = IsDragging;
        _programmaticDrag = true;
        _rawOffset = null;
        if (!wasDragging)
            Changed?.Invoke();
        return new ProgrammaticDrag(this);
    }

    internal UiBinding<float> BindChanges(Action<float>? onValueChange) =>
        onValueChange is null ? Binding : new(() => Value, onValueChange);

    internal void ObserveLayout(object owner, UiSliderLayout layout, bool vertical)
    {
        if (!ReferenceEquals(_layoutOwner, owner) || _layout != layout || _vertical != vertical)
            _rawOffset = null;
        _layoutOwner = owner;
        _layout = layout;
        _vertical = vertical;
    }

    internal void ReleaseLayout(object owner)
    {
        if (!ReferenceEquals(_layoutOwner, owner))
            return;
        _layoutOwner = null;
        _rawOffset = null;
    }

    internal void PointerDragChanged(bool dragging)
    {
        var wasDragging = IsDragging;
        _pointerDrags += dragging ? 1 : -1;
        if (wasDragging != IsDragging)
            Changed?.Invoke();
    }

    private void SetValue(float value)
    {
        if (_value == value)
            return;
        _value = value;
        Changed?.Invoke();
    }

    private sealed class ProgrammaticDrag(Material3SliderState state) : IDisposable
    {
        private Material3SliderState? _state = state;

        public void Dispose()
        {
            if (_state is not { } owner)
                return;
            _state = null;
            owner._programmaticDrag = false;
            owner._rawOffset = null;
            if (!owner.IsDragging)
                owner.Changed?.Invoke();
        }
    }
}

/// <summary>Owns the two ordered endpoints of a Material range slider.</summary>
public sealed class Material3RangeSliderState
{
    private UiSliderRange _value;

    public Material3RangeSliderState(float lower = 0, float upper = 1, int steps = 0, float minimum = 0, float maximum = 1)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(steps);
        Options = (Material.SliderOptions(minimum, maximum, null) with { InteriorTickCount = steps }).Validate();
        _value = Normalize(new(lower, upper), snap: false);
        Binding = new(() => Value, next => Value = next);
    }

    internal UiSliderOptions Options { get; }
    public float Minimum => Options.Minimum;
    public float Maximum => Options.Maximum;
    public int Steps => Options.InteriorTickCount;
    public UiBinding<UiSliderRange> Binding { get; }
    public event Action? Changed;

    public UiSliderRange Value
    {
        get => _value;
        set => SetValue(Normalize(value, snap: true));
    }

    public float Lower
    {
        get => _value.Lower;
        set
        {
            var bounded = MathF.Min(Upper, Options.Clamp(value));
            SetValue(_value with { Lower = MathF.Min(Upper, Options.Snap(bounded)) });
        }
    }

    public float Upper
    {
        get => _value.Upper;
        set
        {
            var bounded = MathF.Max(Lower, Options.Clamp(value));
            SetValue(_value with { Upper = MathF.Max(Lower, Options.Snap(bounded)) });
        }
    }

    internal UiBinding<UiSliderRange> BindChanges(Action<UiSliderRange>? onValueChange) =>
        onValueChange is null ? Binding : new(() => Value, onValueChange);

    private UiSliderRange Normalize(UiSliderRange value, bool snap)
    {
        var lower = Options.Clamp(value.Lower);
        var upper = Options.Clamp(value.Upper);
        if (snap)
        {
            lower = Options.Snap(lower);
            upper = Options.Snap(upper);
        }
        return new(MathF.Min(lower, upper), MathF.Max(lower, upper));
    }

    private void SetValue(UiSliderRange value)
    {
        if (_value == value)
            return;
        _value = value;
        Changed?.Invoke();
    }
}

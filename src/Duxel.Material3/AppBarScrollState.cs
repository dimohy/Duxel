using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Observable and settable state for one Material app bar. Height offsets are negative as the bar collapses.</summary>
public sealed class Material3AppBarState
{
    private float _heightOffset;
    private float _contentOffset;
    private Action? _requestFrame;

    public Material3AppBarState() : this(-float.MaxValue) { }

    public Material3AppBarState(float initialHeightOffsetLimit, float initialHeightOffset = 0,
        float initialContentOffset = 0)
    {
        if (!float.IsFinite(initialHeightOffsetLimit) || initialHeightOffsetLimit > 0)
            throw new ArgumentOutOfRangeException(nameof(initialHeightOffsetLimit));
        if (!float.IsFinite(initialHeightOffset))
            throw new ArgumentOutOfRangeException(nameof(initialHeightOffset));
        if (!float.IsFinite(initialContentOffset))
            throw new ArgumentOutOfRangeException(nameof(initialContentOffset));
        HeightOffsetLimit = initialHeightOffsetLimit;
        SetHeightOffset(initialHeightOffset);
        _contentOffset = initialContentOffset;
    }

    /// <summary>The signed collapse limit from the latest layout, in logical units.</summary>
    public float HeightOffsetLimit { get; private set; }

    /// <summary>The signed height adjustment, clamped to the current limit and zero.</summary>
    public float HeightOffset
    {
        get => _heightOffset;
        set
        {
            if (!float.IsFinite(value))
                throw new ArgumentOutOfRangeException(nameof(value));
            SetHeightOffset(value);
            unchecked { ExternalHeightRevision++; }
            _requestFrame?.Invoke();
        }
    }

    /// <summary>The signed sum of content scroll consumed beneath the bar. Use a content-position binding to move the list.</summary>
    public float ContentOffset
    {
        get => _contentOffset;
        set
        {
            if (!float.IsFinite(value))
                throw new ArgumentOutOfRangeException(nameof(value));
            if (_contentOffset == value)
                return;
            _contentOffset = value;
            _requestFrame?.Invoke();
        }
    }

    public float CollapsedFraction => HeightOffsetLimit < 0 ? HeightOffset / HeightOffsetLimit : 0;
    public float OverlappedFraction => !ContentAtStart && ContentOffset == 0 ? 1
        : HeightOffsetLimit < 0 ? Math.Clamp(MathF.Abs(ContentOffset) / -HeightOffsetLimit, 0, 1) : 0;

    internal bool ContentAtStart { get; set; } = true;
    internal uint ExternalHeightRevision { get; private set; }

    internal void ValidateAvailable()
    {
        if (_requestFrame is not null)
            throw new InvalidOperationException("The app bar state is already attached to a scroll view.");
    }

    internal void Attach(Action requestFrame) => _requestFrame = requestFrame;
    internal void Detach() => _requestFrame = null;

    internal void SetHeightOffset(float offset) => _heightOffset = Math.Clamp(offset, HeightOffsetLimit, 0);

    internal void SetHeightOffsetLimit(float limit)
    {
        HeightOffsetLimit = limit;
        SetHeightOffset(_heightOffset);
    }

    internal void AccumulateContent(double delta)
        => _contentOffset = (float)Math.Clamp(_contentOffset + delta, -float.MaxValue, float.MaxValue);
}

/// <summary>Exposes app bar height and logical scroll position to the caller of ScrollableAppBars.</summary>
[UiDslOptions]
public sealed record Material3AppBarScrollOptions(
    Material3AppBarState? TopState = null, Material3AppBarState? BottomState = null,
    UiBinding<float>? TopHeightOffset = null, UiBinding<float>? BottomHeightOffset = null,
    UiBinding<float>? ContentPosition = null, UiBinding<bool>? TopCanScroll = null, UiBinding<bool>? BottomCanScroll = null)
{
    /// <summary>Shares EnterAlways input with a reversed list. Set to false to give the app bar first use of the input.</summary>
    [UiDslOptions]
    public bool ShareReverseScroll { get; init; } = true;

    /// <summary>Keeps the bottom app bar fully visible during touch exploration. A host screen reader also enables this behavior.</summary>
    [UiDslOptions]
    public UiBinding<bool>? BottomTouchExploration { get; init; }
}

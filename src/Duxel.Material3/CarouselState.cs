using System.Reflection;
using Duxel.Core;

[assembly: AssemblyMetadata("Duxel.Dsl.Input.Material.CarouselState", "Duxel.Material3.Material3CarouselState")]

namespace Duxel.Material3;

/// <summary>Observes the nearest carousel item and requests movement on its viewport.</summary>
public sealed class Material3CarouselState
{
    private int _selected;
    private (int Item, bool Animate, Material3CarouselSnapOptions? Animation)? _request;
    private Action? _requestFrame;
    private Func<float, bool, float>? _scrollRaw;

    public Material3CarouselState(int initialItem = 0) : this(initialItem, 0) { }

    public Material3CarouselState(int initialItem, float initialItemOffsetFraction)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(initialItem);
        if (!(initialItemOffsetFraction is >= -.5f and <= .5f))
            throw new ArgumentOutOfRangeException(nameof(initialItemOffsetFraction));
        _selected = CurrentItem = initialItem;
        CurrentItemOffsetFraction = initialItemOffsetFraction;
        Selection = new UiBinding<int>(() => _selected, item => _selected = item);
    }

    public int CurrentItem { get; private set; }
    /// <summary>The displayed item offset relative to its snap point, as a fraction of the item stride.</summary>
    public float CurrentItemOffsetFraction { get; private set; }
    public int ItemCount { get; private set; }
    public bool IsScrollInProgress { get; private set; }
    public event Action? Changed;

    /// <summary>Moves to the nearest valid destination when the carousel next lays out.</summary>
    public void ScrollToItem(int item) => Request(item, animate: false);

    /// <summary>Moves toward an item using the carousel's transition and the host's motion preference.</summary>
    public void AnimateScrollToItem(int item) => Request(item, animate: true);

    /// <summary>Moves to an item using a one-time animation override.</summary>
    public void AnimateScrollToItem(int item, Material3CarouselSnapOptions animation)
    {
        ArgumentNullException.ThrowIfNull(animation);
        animation.Validate();
        Request(item, animate: true, animation);
    }

    /// <summary>Queues a logical pixel delta without snapping and returns the distance consumed.</summary>
    /// <remarks>Positive deltas move toward larger item indices in either layout direction. Requires a measured carousel.</remarks>
    public float DispatchRawDelta(float delta)
    {
        if (!float.IsFinite(delta))
            throw new ArgumentOutOfRangeException(nameof(delta));
        var consumed = _scrollRaw?.Invoke(delta, _request.HasValue) ?? 0;
        if (consumed != 0)
        {
            _request = null;
            _requestFrame?.Invoke();
        }
        return consumed;
    }

    internal UiBinding<int> Selection { get; }

    internal void EnsureAvailable()
    {
        if (_requestFrame is not null)
            throw new InvalidOperationException("A carousel state is already attached to a viewport.");
    }

    internal void Attach(int count, Action requestFrame, Func<float, bool, float> scrollRaw)
    {
        ItemCount = count;
        _selected = Math.Clamp(_selected, 0, Math.Max(0, count - 1));
        _requestFrame = requestFrame;
        _scrollRaw = scrollRaw;
    }

    internal void Detach()
    {
        _requestFrame = null;
        _scrollRaw = null;
        _selected = CurrentItem;
        Update(CurrentItem, CurrentItemOffsetFraction, scrolling: false);
    }

    internal bool TryReadRequest(out int item, out bool animate, out Material3CarouselSnapOptions? animation)
    {
        var request = _request;
        _request = null;
        (item, animate, animation) = request.GetValueOrDefault();
        return request.HasValue;
    }

    internal void ObservePage(int item, float offsetFraction, bool scrolling, int itemCount)
    {
        var countChanged = ItemCount != itemCount;
        ItemCount = itemCount;
        _selected = Math.Clamp(_selected, 0, Math.Max(0, itemCount - 1));
        Update(item, offsetFraction, scrolling, countChanged);
    }

    private void Request(int item, bool animate, Material3CarouselSnapOptions? animation = null)
    {
        _request = (item, animate, animation);
        _requestFrame?.Invoke();
    }

    private void Update(int item, float offsetFraction, bool scrolling, bool countChanged = false)
    {
        if (!countChanged && CurrentItem == item && CurrentItemOffsetFraction == offsetFraction && IsScrollInProgress == scrolling)
            return;
        CurrentItem = item;
        CurrentItemOffsetFraction = offsetFraction;
        IsScrollInProgress = scrolling;
        Changed?.Invoke();
    }
}

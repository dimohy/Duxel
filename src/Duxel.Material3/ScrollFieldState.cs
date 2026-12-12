using System.Reflection;
using Duxel.Core;

[assembly: AssemblyMetadata("Duxel.Dsl.Input.Material.ScrollFieldState", "Duxel.Material3.Material3ScrollFieldState")]
[assembly: AssemblyMetadata("Duxel.Dsl.Input.Material.ScrollFieldItems", "Duxel.Material3.Material3ScrollFieldItems")]

namespace Duxel.Material3;

/// <summary>Tracks the nearest and target options of one Material scroll field.</summary>
public sealed class Material3ScrollFieldState
{
    private int _selected;
    private (int Value, bool Animate)? _pending;
    private Action? _requestFrame;

    public Material3ScrollFieldState(int itemCount, int initialOption = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(itemCount);
        ItemCount = itemCount;
        TargetOption = _selected = Clamp(initialOption);
        Value = new(() => _selected, option => _selected = Clamp(option));
    }

    public int ItemCount { get; }
    public int SelectedOption
    {
        get => _selected;
        set => ScrollToOption(value);
    }
    public int TargetOption { get; private set; }
    public bool IsScrollInProgress { get; private set; }
    public event Action? Changed;

    /// <summary>Centers the requested option on the next frame, clamped to the available options.</summary>
    public void ScrollToOption(int option) => Request(option, animate: false);

    /// <summary>Animates toward the requested option using the host's motion preference.</summary>
    public void AnimateScrollToOption(int option) => Request(option, animate: true);

    internal UiBinding<int> Value { get; }

    internal void Attach(Action requestFrame)
    {
        if (_requestFrame is not null)
            throw new InvalidOperationException("A scroll field state is already attached to a wheel.");
        _requestFrame = requestFrame;
    }

    internal void Detach()
    {
        _requestFrame = null;
        TargetOption = _pending?.Value ?? _selected;
        IsScrollInProgress = false;
    }

    internal (int Value, bool Animate)? TakeRequest()
    {
        var request = _pending;
        _pending = null;
        return request;
    }

    internal void Observe(int previous, int target, bool scrolling)
    {
        if (previous == _selected && TargetOption == target && IsScrollInProgress == scrolling)
            return;
        TargetOption = target;
        IsScrollInProgress = scrolling;
        Changed?.Invoke();
    }

    private int Clamp(int option) => Math.Clamp(option, 0, ItemCount - 1);

    private void Request(int option, bool animate)
    {
        _pending = (Clamp(option), animate);
        _requestFrame?.Invoke();
    }
}

[UiDslOptions]
public sealed record Material3ScrollFieldColors(UiColor? Container = null, UiColor? Content = null,
    UiColor? SelectedContent = null, UiColor? DisabledContainer = null, UiColor? DisabledContent = null,
    UiColor? DisabledSelectedContent = null);

[UiDslOptions]
public sealed record Material3ScrollFieldOptions(float Width = 84, float Height = 120, bool Enabled = true, bool Wrap = true,
    Material3ScrollFieldColors? Colors = null)
{
    [UiDslOptions]
    public UiInteractionSource? InteractionSource { get; init; }

    internal void Validate()
    {
        if (!float.IsFinite(Height) || Height <= 0)
            throw new ArgumentOutOfRangeException(nameof(Height));
        if (!float.IsFinite(Width) || Width <= 0)
            throw new ArgumentOutOfRangeException(nameof(Width));
    }
}

/// <summary>Creates wheel item content on demand. Visible item instances retain their local state.</summary>
public sealed class Material3ScrollFieldItems
{
    public Material3ScrollFieldItems(Func<Material3ScrollFieldItem, UiWidget> create,
        Func<int, string>? accessibilityDescription = null)
    {
        Create = create ?? throw new ArgumentNullException(nameof(create));
        AccessibilityDescription = accessibilityDescription;
    }

    internal Func<Material3ScrollFieldItem, UiWidget> Create { get; }
    internal Func<int, string>? AccessibilityDescription { get; }
}

/// <summary>Supplies the value, selection and enabled state of one realized wheel item.</summary>
public sealed class Material3ScrollFieldItem
{
    private readonly UiState<(bool Selected, bool Enabled)> _state;

    internal Material3ScrollFieldItem(int index, bool selected, bool enabled)
    {
        Index = index;
        _state = new((selected, enabled));
    }

    public int Index { get; }
    public bool Selected => _state.Value.Selected;
    public bool Enabled => _state.Value.Enabled;

    internal void Update(bool selected, bool enabled) => _state.Value = (selected, enabled);
}

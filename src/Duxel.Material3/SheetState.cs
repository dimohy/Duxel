using System.Reflection;
using Duxel.Core;

[assembly: AssemblyMetadata("Duxel.Dsl.Input.Material.SheetState", "Duxel.Material3.Material3SheetState")]

namespace Duxel.Material3;

[Flags]
public enum Material3SheetValues
{
    Hidden = 1,
    PartiallyExpanded = 2,
    Expanded = 4,
    All = Hidden | PartiallyExpanded | Expanded
}

/// <summary>Controls the available positions of one sheet and reports its position as it moves.</summary>
public sealed class Material3SheetState
{
    private readonly Func<Material3SheetValue, bool>? _confirmValueChange;
    private Material3SheetValue _requested;
    private Action? _invalidate;
    private float? _offset;
    private bool _confirming, _dragging, _showing;
    private TaskCompletionSource<bool>? _transition;

    public Material3SheetState(Material3SheetValue initialValue = Material3SheetValue.Hidden,
        Material3SheetValues enabledValues = Material3SheetValues.All,
        Func<Material3SheetValue, bool>? confirmValueChange = null,
        Material3SheetGestureThresholds? gestureThresholds = null)
    {
        if ((enabledValues & ~Material3SheetValues.All) != 0 || (enabledValues & Material3SheetValues.Expanded) == 0)
            throw new ArgumentOutOfRangeException(nameof(enabledValues), "The expanded position must be enabled.");
        EnabledValues = enabledValues;
        if (!Allows(initialValue))
            throw new ArgumentOutOfRangeException(nameof(initialValue), "The initial position must be enabled.");
        gestureThresholds?.Validate();
        GestureThresholds = gestureThresholds;
        _confirmValueChange = confirmValueChange;
        _requested = CurrentValue = TargetValue = initialValue;
        Binding = new(() => _requested, value => TrySetValue(value));
    }

    public Material3SheetValues EnabledValues { get; }
    public Material3SheetGestureThresholds? GestureThresholds { get; }
    /// <summary>The position where the sheet last settled.</summary>
    public Material3SheetValue CurrentValue { get; private set; }
    /// <summary>The pending destination or the nearest position while dragging.</summary>
    public Material3SheetValue TargetValue { get; private set; }
    public bool HasExpandedState { get; private set; }
    public bool HasPartiallyExpandedState { get; private set; }
    public bool IsVisible { get; private set; }
    public bool IsAnimationRunning { get; private set; }

    /// <summary>Returns the current top offset in DIP from the sheet's viewport.</summary>
    /// <exception cref="InvalidOperationException">The sheet has yet to be laid out.</exception>
    public float RequireOffset() => _offset ?? throw new InvalidOperationException("The sheet has yet to be laid out.");

    private Material3SheetValue ShowTarget => (_offset.HasValue ? HasPartiallyExpandedState : Allows(Material3SheetValue.PartiallyExpanded))
        ? Material3SheetValue.PartiallyExpanded : Material3SheetValue.Expanded;

    public bool TryShow() => TrySetValue(ShowTarget);
    public bool TryExpand() => TrySetValue(Material3SheetValue.Expanded);
    public bool TryPartiallyExpand() => TrySetValue(Material3SheetValue.PartiallyExpanded);
    public bool TryHide() => TrySetValue(Material3SheetValue.Hidden);

    /// <summary>Waits for the sheet to show.</summary>
    public Task<bool> ShowAsync(CancellationToken cancellationToken = default) => RequestAsync(ShowTarget, cancellationToken, showing: true);

    /// <summary>Waits for full expansion.</summary>
    public Task<bool> ExpandAsync(CancellationToken cancellationToken = default) => RequestAsync(Material3SheetValue.Expanded, cancellationToken);

    /// <summary>Waits for partial expansion.</summary>
    public Task<bool> PartiallyExpandAsync(CancellationToken cancellationToken = default)
        => RequestAsync(Material3SheetValue.PartiallyExpanded, cancellationToken);

    /// <summary>Waits until hidden.</summary>
    public Task<bool> HideAsync(CancellationToken cancellationToken = default) => RequestAsync(Material3SheetValue.Hidden, cancellationToken);

    /// <summary>Requests a position, returning whether it is enabled and the transition was accepted.</summary>
    public bool TrySetValue(Material3SheetValue value) => Allows(value) && TryRequest(value);

    // Standard sheets with a zero peek have a measured Hidden anchor even when Hide is disabled.
    internal bool TrySettleHidden() => TryRequest(Material3SheetValue.Hidden);

    private bool TryRequest(Material3SheetValue value)
    {
        if (!CanRequest(value))
            return false;
        if (value != _requested)
            SetRequest(value);
        return true;
    }

    private bool CanRequest(Material3SheetValue value)
    {
        if (_confirming)
            return false;
        if (value == _requested)
            return true;
        if (_confirmValueChange is { } confirm)
        {
            _confirming = true;
            try
            {
                if (!confirm(value))
                    return false;
            }
            finally { _confirming = false; }
        }
        return true;
    }

    private Task<bool> RequestAsync(Material3SheetValue value, CancellationToken token, bool showing = false)
    {
        if (token.IsCancellationRequested)
            return Task.FromCanceled<bool>(token);
        if (_dragging)
            return Task.FromCanceled<bool>(new(canceled: true));
        if (!Allows(value) || !CanRequest(value))
            return Task.FromResult(false);

        if (_invalidate is null || CurrentValue == value && !IsAnimationRunning)
        {
            CurrentValue = value;
            SetRequest(value);
            return Task.FromResult(true);
        }

        var transition = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        _showing = showing;
        SetRequest(value, transition);
        return transition.Task.WaitAsync(token);
    }

    internal void CancelTransition()
    {
        var transition = _transition;
        _transition = null;
        transition?.TrySetCanceled();
    }

    internal UiBinding<Material3SheetValue> Binding { get; }
    internal bool Allows(Material3SheetValue value) => value switch
    {
        Material3SheetValue.Hidden => (EnabledValues & Material3SheetValues.Hidden) != 0,
        Material3SheetValue.PartiallyExpanded => (EnabledValues & Material3SheetValues.PartiallyExpanded) != 0,
        Material3SheetValue.Expanded => true,
        _ => false
    };

    internal void Attach(Action invalidate)
    {
        EnsureAvailable();
        _invalidate = invalidate;
    }

    internal void EnsureAvailable()
    {
        if (_invalidate is not null)
            throw new InvalidOperationException("A sheet state is already attached to a sheet.");
    }

    internal void Detach()
    {
        CancelTransition();
        _invalidate = null;
        _offset = null;
        _dragging = false;
        CurrentValue = TargetValue = _requested;
        HasExpandedState = HasPartiallyExpandedState = IsVisible = IsAnimationRunning = false;
    }

    internal void PromoteToExpanded() => SetRequest(Material3SheetValue.Expanded);

    private void SetRequest(Material3SheetValue value, TaskCompletionSource<bool>? transition = null)
    {
        CancelTransition();
        _transition = transition;
        _requested = TargetValue = value;
        _invalidate?.Invoke();
    }

    internal void Observe(Material3SheetAnchors anchors, Material3SheetValue target, float offset, bool visible,
        bool animating, bool dragging = false)
    {
        _offset = offset;
        HasExpandedState = anchors.ExpandedHeight > 0;
        HasPartiallyExpandedState = anchors.PartialHeight.HasValue;
        TargetValue = target;
        IsVisible = visible;
        IsAnimationRunning = animating;
        _dragging = dragging;
        if (dragging)
            CancelTransition();
        else if (!animating)
        {
            CurrentValue = target;
            var transition = _transition;
            _transition = null;
            transition?.TrySetResult(target == _requested || _showing && visible);
        }
    }
}

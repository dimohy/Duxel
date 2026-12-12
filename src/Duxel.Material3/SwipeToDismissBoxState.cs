using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Owns the anchors and programmatic transitions of one swipe-to-dismiss box.</summary>
/// <remarks>Issue commands from the owning UI thread. A cancellation token may be signalled from any thread.</remarks>
public sealed class Material3SwipeToDismissBoxState
{
    private Material3SwipeToDismissValue _requested;
    private Action? _requestFrame;
    private Command? _command;
    private float? _offset;
    private bool _allowStart, _allowEnd, _dragging;

    public Material3SwipeToDismissBoxState() : this(Material3SwipeToDismissValue.Settled) { }

    public Material3SwipeToDismissBoxState(Material3SwipeToDismissValue initialValue,
        Func<float, float>? positionalThreshold = null)
    {
        if (!Enum.IsDefined(initialValue))
            throw new ArgumentOutOfRangeException(nameof(initialValue));
        _requested = CurrentValue = TargetValue = SettledValue = initialValue;
        PositionalThreshold = positionalThreshold;
        Binding = new(() => _requested, SetInteractiveTarget);
    }

    /// <summary>The nearest anchor along the current movement.</summary>
    public Material3SwipeToDismissValue CurrentValue { get; private set; }
    /// <summary>The requested anchor during animation, or the nearest anchor during a drag.</summary>
    public Material3SwipeToDismissValue TargetValue { get; private set; }
    /// <summary>The last anchor that was reached at the end of a transition.</summary>
    public Material3SwipeToDismissValue SettledValue { get; private set; }
    public Material3SwipeToDismissValue DismissDirection => _offset switch
    {
        > 0 => Material3SwipeToDismissValue.StartToEnd,
        < 0 => Material3SwipeToDismissValue.EndToStart,
        _ => Material3SwipeToDismissValue.Settled
    };
    /// <summary>Progress between the settled anchor and the target, or 1 when they coincide.</summary>
    public float Progress { get; private set; } = 1;
    public bool IsAnimationRunning { get; private set; }

    /// <summary>Returns the signed logical offset from the center after the first layout.</summary>
    public float RequireOffset() => _offset ?? throw new InvalidOperationException("The swipe box has not been laid out.");

    /// <summary>Moves directly to the supplied anchor and completes once the change is applied.</summary>
    public Task SnapToAsync(Material3SwipeToDismissValue target, CancellationToken cancellationToken = default)
        => Request(target, snap: true, cancellationToken);

    /// <summary>Moves back to the center and completes when the card settles.</summary>
    public Task ResetAsync(CancellationToken cancellationToken = default)
        => Request(Material3SwipeToDismissValue.Settled, snap: false, cancellationToken);

    /// <summary>Moves to the supplied dismissal anchor and completes when the card settles.</summary>
    public Task DismissAsync(Material3SwipeToDismissValue direction, CancellationToken cancellationToken = default)
    {
        if (direction == Material3SwipeToDismissValue.Settled)
            throw new ArgumentOutOfRangeException(nameof(direction));
        return Request(direction, snap: false, cancellationToken);
    }

    internal UiBinding<Material3SwipeToDismissValue> Binding { get; }
    internal Func<float, float>? PositionalThreshold { get; }
    internal bool IsPaused { get; private set; }
    internal bool HasPendingCommand => _command is not null;

    internal void EnsureAvailable()
    {
        if (_requestFrame is not null)
            throw new InvalidOperationException("A swipe state is already attached to a box.");
    }

    internal void Attach(Action requestFrame, bool allowStart, bool allowEnd)
    {
        _requestFrame = requestFrame;
        _allowStart = allowStart;
        _allowEnd = allowEnd;
        if (!Allows(_requested))
            Initialize(Material3SwipeToDismissValue.Settled);
    }

    internal void Detach()
    {
        CancelCommand();
        _requestFrame = null;
        _offset = null;
        _dragging = IsPaused = IsAnimationRunning = false;
        Initialize(SettledValue);
    }

    internal void BeginDrag()
    {
        CancelCommand();
        _dragging = true;
        IsPaused = false;
    }

    internal void EndDrag() => _dragging = false;

    internal bool ReadSnapRequest()
    {
        if (_command is { } command && command.Task.IsCanceled)
        {
            CancelCommand();
            IsPaused = _offset.HasValue;
            if (!IsPaused)
                Initialize(SettledValue);
        }
        return _command?.Snap == true;
    }

    internal void Observe(float offset, float width, Material3SwipeToDismissValue target, bool dragging, bool animating)
    {
        _offset = offset;
        IsAnimationRunning = animating;
        CurrentValue = MathF.Abs(offset) >= width / 2 && offset != 0 ? DismissDirection : Material3SwipeToDismissValue.Settled;
        TargetValue = dragging || IsPaused ? CurrentValue : target;
        var settled = !dragging && !animating && !IsPaused;
        if (settled)
            CurrentValue = SettledValue = target;

        var delta = ((int)TargetValue - (int)SettledValue) * width;
        Progress = delta == 0 ? 1 : Math.Clamp((offset - (int)SettledValue * width) / delta, 0, 1);
        if (settled && _command is { } command)
        {
            _command = null;
            command.Finish(cancel: false);
        }
    }

    private bool Allows(Material3SwipeToDismissValue value) => value switch
    {
        Material3SwipeToDismissValue.StartToEnd => _allowStart,
        Material3SwipeToDismissValue.EndToStart => _allowEnd,
        _ => true
    };

    private void SetInteractiveTarget(Material3SwipeToDismissValue target)
    {
        CancelCommand();
        IsPaused = false;
        _requested = TargetValue = target;
        _requestFrame?.Invoke();
    }

    private Task Request(Material3SwipeToDismissValue target, bool snap, CancellationToken cancellationToken)
    {
        if (!Enum.IsDefined(target))
            throw new ArgumentOutOfRangeException(nameof(target));
        if (cancellationToken.IsCancellationRequested)
            return Task.FromCanceled(cancellationToken);
        if (_requestFrame is not { } requestFrame)
        {
            Initialize(target);
            return Task.CompletedTask;
        }
        if (!Allows(target))
            return Task.FromException(new InvalidOperationException("The requested swipe direction is disabled."));
        if (_dragging)
            return Task.FromCanceled(new CancellationToken(canceled: true));
        CancelCommand();
        IsPaused = false;
        _requested = TargetValue = target;
        var command = new Command(snap, cancellationToken);
        _command = command;
        requestFrame();
        return command.Task;
    }

    private void Initialize(Material3SwipeToDismissValue value)
    {
        _requested = CurrentValue = TargetValue = SettledValue = value;
        Progress = 1;
    }

    private void CancelCommand()
    {
        var command = _command;
        _command = null;
        command?.Finish(cancel: true);
    }

    private sealed class Command
    {
        private readonly TaskCompletionSource _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly CancellationTokenRegistration _cancellation;

        internal Command(bool snap, CancellationToken token)
        {
            Snap = snap;
            _cancellation = token.UnsafeRegister(static (state, cancellation) =>
                ((TaskCompletionSource)state!).TrySetCanceled(cancellation), _completion);
        }

        internal bool Snap { get; }
        internal Task Task => _completion.Task;

        internal void Finish(bool cancel)
        {
            _cancellation.Dispose();
            if (cancel)
                _completion.TrySetCanceled();
            else
                _completion.TrySetResult();
        }
    }
}

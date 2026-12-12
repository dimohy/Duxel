namespace Duxel.Material3;

/// <summary>Queues snackbars for a host. Awaited requests can be cancelled before or during display.</summary>
public sealed class Material3SnackbarHostState
{
    private readonly object _gate = new();
    private readonly LinkedList<Notice> _queue = new();
    private Notice? _current;
    private long _sequence;
    private Action? _requestFrames;

    internal Notice? Current => Volatile.Read(ref _current);

    /// <summary>The active notification, or <see langword="null"/> when the queue is empty.</summary>
    public Material3SnackbarData? CurrentSnackbarData => Current?.Data;

    public void ShowSnackbar(string message, string? actionLabel = null, Action? onAction = null, string? dismissLabel = null,
        bool actionOnNewLine = false, Material3SnackbarDuration? duration = null)
    {
        var visuals = StandardDuration(new(message, actionLabel, dismissLabel is not null, duration, dismissLabel, actionOnNewLine));
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        ValidateLabels(visuals, onAction);
        Enqueue(NewNotice(visuals, Seconds(visuals.Duration!.Value), onAction));
    }

    /// <summary>Queues a notification and returns its result, or cancels that request with the supplied token.</summary>
    public Task<Material3SnackbarResult> ShowSnackbarAsync(string message, string? actionLabel = null,
        bool withDismissAction = false, Material3SnackbarDuration? duration = null, CancellationToken cancellationToken = default)
        => ShowSnackbarAsync(new Material3SnackbarVisuals(message, actionLabel, withDismissAction, duration), cancellationToken);

    /// <summary>Queues the supplied visuals and awaits action, dismissal, or cancellation.</summary>
    public Task<Material3SnackbarResult> ShowSnackbarAsync(Material3SnackbarVisuals visuals, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(visuals);
        visuals = StandardDuration(visuals);
        ArgumentException.ThrowIfNullOrWhiteSpace(visuals.Message, "message");
        ValidateLabels(visuals);
        var seconds = Seconds(visuals.Duration!.Value);
        if (cancellationToken.IsCancellationRequested)
            return Task.FromCanceled<Material3SnackbarResult>(cancellationToken);
        var completion = new TaskCompletionSource<Material3SnackbarResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var notice = NewNotice(visuals, seconds, null, completion);
        var registration = cancellationToken.CanBeCanceled ? cancellationToken.UnsafeRegister(static (value, token) =>
        {
            var (host, request) = ((Material3SnackbarHostState, Notice))value!;
            host.Cancel(request, token);
        }, (this, notice)) : default;
        Enqueue(notice, registration);
        return completion.Task;
    }

    public void Show(string message, double seconds = 4, string? actionLabel = null, Action? onAction = null)
        => Show(message, actionOnNewLine: false, seconds, actionLabel, onAction);

    public void Show(string message, bool actionOnNewLine, double seconds = 4, string? actionLabel = null,
        Action? onAction = null, string? dismissLabel = null)
    {
        var visuals = new Material3SnackbarVisuals(message, actionLabel, dismissLabel is not null,
            DismissLabel: dismissLabel, ActionOnNewLine: actionOnNewLine);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        if (double.IsNaN(seconds) || seconds <= 0)
            throw new ArgumentOutOfRangeException(nameof(seconds));
        ValidateLabels(visuals, onAction);
        Enqueue(NewNotice(visuals, seconds, onAction));
    }

    public void Dismiss() => Dismiss(null);

    internal void Dismiss(Notice? expected) => Finish(expected, Material3SnackbarResult.Dismissed);

    internal void PerformAction(Notice notice)
    {
        if (notice.Visuals.ActionLabel is null)
            return;
        if (notice.OnAction is not { } callback)
        {
            Finish(notice, Material3SnackbarResult.ActionPerformed);
            return;
        }

        lock (_gate)
        {
            if (!ReferenceEquals(_current, notice) || notice.ExecutingAction)
                return;
            notice.ExecutingAction = true;
        }
        try
        {
            callback();
            Finish(notice, Material3SnackbarResult.ActionPerformed);
        }
        finally
        {
            lock (_gate)
                notice.ExecutingAction = false;
        }
    }

    // Only request a frame from producer threads. The host observes the new
    // notification and rebuilds its widget tree on the UI thread.
    internal void ChangeFrameRequest(Action? previous, Action? next)
    {
        if (ReferenceEquals(previous, next))
            return;
        lock (_gate)
        {
            _requestFrames -= previous;
            _requestFrames += next;
        }
    }

    private void Enqueue(Notice notice, CancellationTokenRegistration registration = default)
    {
        Action? wake;
        lock (_gate)
        {
            if (notice.Terminated)
            {
                registration.Unregister();
                return;
            }
            notice.Registration = registration;
            if (_current is not null)
            {
                notice.QueueNode = _queue.AddLast(notice);
                return;
            }
            Volatile.Write(ref _current, notice);
            wake = _requestFrames;
        }
        wake?.Invoke();
    }

    private void Finish(Notice? expected, Material3SnackbarResult result)
    {
        Notice current;
        Action? wake;
        lock (_gate)
        {
            if (_current is not { } displayed || (expected is not null && !ReferenceEquals(expected, displayed)))
                return;
            current = displayed;
            current.Terminated = true;
            Advance();
            wake = _requestFrames;
        }
        current.Registration.Unregister();
        current.Completion?.TrySetResult(result);
        wake?.Invoke();
    }

    private void Cancel(Notice notice, CancellationToken token)
    {
        Action? wake = null;
        lock (_gate)
        {
            if (notice.Terminated)
                return;
            notice.Terminated = true;
            if (ReferenceEquals(_current, notice))
            {
                Advance();
                wake = _requestFrames;
            }
            else if (notice.QueueNode is { } node)
            {
                _queue.Remove(node);
                notice.QueueNode = null;
            }
        }
        notice.Registration.Unregister();
        notice.Completion!.TrySetCanceled(token);
        wake?.Invoke();
    }

    private void Advance()
    {
        var next = _queue.First;
        if (next is not null)
        {
            _queue.RemoveFirst();
            next.Value.QueueNode = null;
        }
        Volatile.Write(ref _current, next?.Value);
    }

    private Notice NewNotice(Material3SnackbarVisuals visuals, double seconds, Action? onAction,
        TaskCompletionSource<Material3SnackbarResult>? completion = null)
        => new(this, Interlocked.Increment(ref _sequence), visuals, seconds, onAction, completion);

    private static Material3SnackbarVisuals StandardDuration(Material3SnackbarVisuals visuals)
        => visuals.Duration.HasValue ? visuals : visuals with
        {
            Duration = visuals.ActionLabel is null ? Material3SnackbarDuration.Short : Material3SnackbarDuration.Indefinite
        };

    private static double Seconds(Material3SnackbarDuration duration) => duration switch
    {
        Material3SnackbarDuration.Short => 4,
        Material3SnackbarDuration.Long => 10,
        Material3SnackbarDuration.Indefinite => double.PositiveInfinity,
        _ => throw new ArgumentOutOfRangeException(nameof(duration))
    };

    private static void ValidateLabels(Material3SnackbarVisuals visuals, Action? onAction)
    {
        if ((visuals.ActionLabel is null) != (onAction is null))
            throw new ArgumentException("An action label and callback must be supplied together.", "actionLabel");
        ValidateLabels(visuals);
    }

    private static void ValidateLabels(Material3SnackbarVisuals visuals)
    {
        if (visuals.ActionLabel is not null)
            ArgumentException.ThrowIfNullOrWhiteSpace(visuals.ActionLabel, "actionLabel");
        if (visuals.DismissLabel is not null)
            ArgumentException.ThrowIfNullOrWhiteSpace(visuals.DismissLabel, "dismissLabel");
    }

    internal sealed class Notice
    {
        internal Notice(Material3SnackbarHostState state, long sequence, Material3SnackbarVisuals visuals,
            double seconds, Action? onAction, TaskCompletionSource<Material3SnackbarResult>? completion)
        {
            Sequence = sequence;
            Visuals = visuals;
            Seconds = seconds;
            OnAction = onAction;
            Completion = completion;
            Data = new(state, this);
        }

        internal Material3SnackbarData Data { get; }
        internal long Sequence { get; }
        internal Material3SnackbarVisuals Visuals { get; }
        internal double Seconds { get; }
        internal Action? OnAction { get; }
        internal TaskCompletionSource<Material3SnackbarResult>? Completion { get; }
        internal LinkedListNode<Notice>? QueueNode { get; set; }
        internal CancellationTokenRegistration Registration { get; set; }
        internal bool Terminated { get; set; }
        internal bool ExecutingAction { get; set; }
    }
}

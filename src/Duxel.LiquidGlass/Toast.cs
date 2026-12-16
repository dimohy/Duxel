using Duxel.Core;

namespace Duxel.LiquidGlass;

public enum GlassToastType
{
    Default, Info, Success, Warning, Error, Loading
}
public enum GlassToastReason
{
    Timeout, Action, Cancel, Close, Swipe, Escape, Clear, Programmatic
}

public sealed class GlassToastDismissal(string id, GlassToastReason reason)
{
    public string Id { get; } = id;
    public GlassToastReason Reason { get; } = reason;
    public bool Cancelled
    {
        get; private set;
    }
    public void Cancel() => Cancelled = true;
}

[UiDslOptions]
public sealed record GlassToastAction(string Label, [UiDslIgnore] Func<Task>? OnAction = null, bool Dismiss = true,
    [UiDslIgnore] Uri? Href = null, [UiDslIgnore] Action<Uri>? Navigate = null);

[UiDslOptions]
public sealed record GlassToast(string Title, string? Description = null, GlassToastType Type = GlassToastType.Default,
    string? Id = null, int? Duration = null, GlassToastAction? Action = null, GlassToastAction? Cancel = null,
    bool Dismissible = true, [UiDslIgnore] Action<GlassToastDismissal>? OnDismiss = null, UiAnnouncementPriority? Priority = null,
    [UiDslIgnore] object? Data = null, [UiDslIgnore] UiMenuIcon? Icon = null, [UiDslIgnore] Action<Exception>? OnActionError = null);

[UiDslOptions]
public sealed record GlassToasterOptions(GlassSide Side = GlassSide.Top, GlassAlignment Align = GlassAlignment.End,
    bool Gather = true, int MaxVisible = 3, bool Expanded = false, string? Title = null, string Less = "Show less",
    string Clear = "Clear", string Close = "Close", float Offset = 16, UiKey? Shortcut = UiKey.F6,
    string AccessibleName = "Notifications", GlassAppearance? Appearance = null, float Width = 360,
    [UiDslIgnore] Action<UiControlContext, UiRect, GlassToast>? Content = null);

/// <summary>UI-thread queue with one live host. Pass Timeout.Infinite for a persistent notification.</summary>
public sealed class GlassToaster
{
    internal sealed class Item(GlassToast toast)
    {
        internal GlassToast Toast = toast;
        internal Task? Work;
        internal GlassToast? Success;
        internal Func<Exception, GlassToast>? Error;
        internal GlassToastReason? Reason;
        internal bool Keep, Closing;
    }
    private readonly Dictionary<string, Item> _items = new(StringComparer.Ordinal);
    internal readonly UiToastController Queue;
    internal event Action? Wake;
    private readonly int _duration;
    public int Count => _items.Count;
    public int VisibleCount => Queue.Visible.Count;

    public GlassToaster() : this(5000) { }
    public GlassToaster(int duration = 5000, TimeProvider? clock = null)
    {
        if (duration <= 0 && duration != Timeout.Infinite)
            throw new ArgumentOutOfRangeException(nameof(duration));
        _duration = duration;
        Queue = new UiToastController(int.MaxValue, clock, int.MaxValue);
    }
    internal Item Get(string id) => _items[id];
    public GlassToast? Find(string id) => _items.TryGetValue(id, out var item) ? item.Toast : null;
    private UiToastOptions Options(GlassToast message)
    {
        int duration = message.Duration ?? (message.Type == GlassToastType.Loading ? Timeout.Infinite : _duration);
        if (duration <= 0 && duration != Timeout.Infinite)
            throw new ArgumentOutOfRangeException(nameof(message.Duration));
        ValidateAction(message.Action);
        ValidateAction(message.Cancel);
        return new(message.Title, message.Description)
        {
            CanDismiss = message.Dismissible,
            Timeout = duration == Timeout.Infinite ? null : TimeSpan.FromMilliseconds(duration)
        };
        static void ValidateAction(GlassToastAction? action)
        {
            if (action is null)
                return;
            if (string.IsNullOrWhiteSpace(action.Label) || (action.Href is null) != (action.Navigate is null))
                throw new ArgumentException("A named link needs a destination and a navigation handler.", nameof(action));
        }
    }

    public string Show(string title, string? description = null) => Show(new GlassToast(title, description));
    public string Info(string title, string? description = null) => Show(new GlassToast(title, description, GlassToastType.Info));
    public string Success(string title, string? description = null) => Show(new GlassToast(title, description, GlassToastType.Success));
    public string Warning(string title, string? description = null) => Show(new GlassToast(title, description, GlassToastType.Warning));
    public string Error(string title, string? description = null) => Show(new GlassToast(title, description, GlassToastType.Error));
    public string Loading(string title, string? description = null) => Show(new GlassToast(title, description, GlassToastType.Loading));

    public string Show(GlassToast toast)
    {
        ArgumentNullException.ThrowIfNull(toast);
        var opts = Options(toast);
        if (toast.Id is { } key && _items.TryGetValue(key, out var prior))
        {
            if (!prior.Closing && Update(key, toast))
                return key;
            Remove(key);
        }
        var id = Queue.Dispatch(opts, toast.Id);
        _items.Add(id, new(toast with
        {
            Id = id
        }));
        Wake?.Invoke();
        return id;
    }

    public bool Update(string id, GlassToast toast)
    {
        ArgumentNullException.ThrowIfNull(toast);
        if (!Queue.Update(id, Options(toast), true))
            return false;
        Queue.SetPaused(id, UiToastPauseReason.Explicit, false);
        _items[id] = new(toast with
        {
            Id = id
        });
        Wake?.Invoke();
        return true;
    }

    public string Promise(Task work, string loading, string success, string error) =>
        Promise(work, new(loading, Type: GlassToastType.Loading), new(success, Type: GlassToastType.Success),
            _ => new(error, Type: GlassToastType.Error));

    public string Promise(Task work, GlassToast loading, GlassToast success, Func<Exception, GlassToast> error)
    {
        ArgumentNullException.ThrowIfNull(work);
        ArgumentNullException.ThrowIfNull(success);
        ArgumentNullException.ThrowIfNull(error);
        var id = Show(loading with
        {
            Duration = Timeout.Infinite
        });
        var item = Get(id);
        item.Success = success;
        item.Error = error;
        Follow(item, work);
        return id;
    }

    public bool Dismiss(string? id = null) => Close(id, id is null ? GlassToastReason.Clear : GlassToastReason.Programmatic);
    internal bool Close(string? id, GlassToastReason reason)
    {
        if (id == null)
        {
            bool any = false;
            foreach (var key in _items.Keys.ToArray())
                any |= Close(key, reason);
            return any;
        }
        if (!_items.TryGetValue(id, out var item) || item.Closing || !item.Toast.Dismissible &&
            reason is GlassToastReason.Swipe or GlassToastReason.Escape or GlassToastReason.Close)
            return false;
        var details = new GlassToastDismissal(id, reason);
        item.Toast.OnDismiss?.Invoke(details);
        if (details.Cancelled || !_items.TryGetValue(id, out var current) || current != item)
        {
            if (reason == GlassToastReason.Timeout && _items.TryGetValue(id, out current) && item == current)
                Queue.Update(id, Options(item.Toast), true);
            return false;
        }
        if (!Queue.Dismiss(id))
            return false;
        item.Closing = true;
        if (!Queue.Visible.Any(e => e.Id == id))
            _items.Remove(id);
        Wake?.Invoke();
        return true;
    }

    internal void Remove(string id)
    {
        if (Queue.Remove(id))
            _items.Remove(id);
    }
    internal void Invoke(string id, GlassToastAction action, bool cancel)
    {
        var item = Get(id);
        if (item.Work != null || item.Closing)
            return;
        item.Reason = cancel ? GlassToastReason.Cancel : GlassToastReason.Action;
        item.Keep = !action.Dismiss;
        Queue.SetPaused(id, UiToastPauseReason.Explicit, true);
        Follow(item, Execute(action));
        static async Task Execute(GlassToastAction action)
        {
            if (action.OnAction is not null)
                await action.OnAction();
            if (action.Href != null)
                action.Navigate!(action.Href);
        }
    }
    private void Follow(Item item, Task work)
    {
        item.Work = work;
        work.ConfigureAwait(false).GetAwaiter().OnCompleted(() =>
        {
            if (work.IsFaulted)
                _ = work.Exception;
            Wake?.Invoke();
        });
        Wake?.Invoke();
    }
    internal void Check(string id)
    {
        var item = Get(id);
        if (item.Closing)
            return;
        if (item.Work is { IsCompleted: true } task)
        {
            item.Work = null;
            var error = task.IsCompletedSuccessfully ? null : task.Exception?.GetBaseException() ?? new TaskCanceledException(task);
            if (item.Success is { } success)
            {
                Update(id, error == null ? success : item.Error!(error));
                return;
            }
            Queue.SetPaused(id, UiToastPauseReason.Explicit, false);
            if (error != null)
            {
                if (item.Toast.OnActionError is { } report)
                    report(error);
                else if (error is not OperationCanceledException)
                    task.GetAwaiter().GetResult();
            }
            else if (!item.Keep && item.Reason is { } reason)
                Close(id, reason);
        }
        else if (Queue.HasElapsed(id))
            Close(id, GlassToastReason.Timeout);
    }
}

public static partial class Glass
{
    public static GlassToaster Toast { get; } = new();
    public static UiWidget Toaster(GlassToaster? toaster = null, GlassToasterOptions? options = null) =>
        new GlassToasterControl(toaster ?? Toast, options ?? new());
}

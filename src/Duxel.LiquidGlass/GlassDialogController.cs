using Duxel.Core;

namespace Duxel.LiquidGlass;

public enum GlassDialogMode
{
    Modal, TrapFocus, NonModal
}
public enum GlassDialogReason
{
    Trigger, Shortcut, Programmatic, Action, OutsidePress, Escape, FocusLeft
}
public enum GlassActionStyle
{
    Quiet, Primary, Destructive
}
public readonly record struct GlassDialogResult(GlassDialogReason Reason, string? ReturnValue);

/// <summary>A controller can be reached from an external control, including a button in a toolbar.</summary>
public sealed class GlassDialogController
{
    private Action? _invalidate;
    private TaskCompletionSource<GlassDialogResult>? _answer;
    private GlassDialogResult _result;
    internal bool? Desired
    {
        get; private set;
    }
    public bool IsOpen
    {
        get; private set;
    }
    public event Action<bool, GlassDialogResult>? Changed;

    public void Show() => Request(true, new(GlassDialogReason.Programmatic, null));
    public void Close(string? returnValue = null) => Request(false, new(GlassDialogReason.Programmatic, returnValue));
    public Task<GlassDialogResult> ShowAsync()
    {
        if (_answer != null)
            return _answer.Task;
        var pending = new TaskCompletionSource<GlassDialogResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        _answer = pending;
        Show();
        return pending.Task;
    }
    internal void Attach(Action invalidate)
    {
        if (_invalidate != null)
            throw new InvalidOperationException("A dialog controller can have only one live owner.");
        _invalidate = invalidate;
    }
    internal void Detach()
    {
        _invalidate = null;
        _answer?.TrySetCanceled();
        _answer = null;
        Desired = null;
        IsOpen = false;
    }
    internal void Request(bool open, GlassDialogResult result)
    {
        Desired = open;
        _result = result;
        _invalidate?.Invoke();
    }
    internal void ChangedTo(bool open)
    {
        var result = Desired == open ? _result : new GlassDialogResult(GlassDialogReason.Programmatic, null);
        Desired = null;
        IsOpen = open;
        if (!open)
        {
            var awaiting = _answer;
            _answer = null;
            awaiting?.TrySetResult(result);
        }
        Changed?.Invoke(open, result);
    }
    internal void Acknowledge()
    {
        if (Desired == IsOpen)
        {
            if (!IsOpen && _answer != null)
                ChangedTo(false);
            Desired = null;
        }
    }
}

[UiDslOptions]
public sealed record GlassDialogAction(string Label, GlassActionStyle Style = GlassActionStyle.Quiet,
    string? Value = null, Action? OnClick = null, [UiDslIgnore] Func<Task>? Run = null, bool Submit = false,
    [UiDslIgnore] UiMenuIcon Icon = default, bool Disabled = false, [UiDslIgnore] Action<UiImmediateContext>? Invoke = null);

[UiDslOptions]
public sealed record GlassDialogOptions(string? Description = null, bool Alert = false,
    GlassDialogMode Mode = GlassDialogMode.Modal, bool Dismissible = true, bool DefaultOpen = false,
    UiBinding<bool>? Open = null, [UiDslIgnore] Action<GlassDialogReason>? OnDismissAttempt = null, [UiDslIgnore] UiMenuIcon Icon = default,
    GlassButtonOptions? Trigger = null, UiKey? Shortcut = null, KeyModifiers Modifiers = KeyModifiers.Ctrl,
    float Dim = .3f, GlassAppearance? Appearance = null, bool Inline = false, [UiDslIgnore] Func<UiRect>? InlineBounds = null,
    float? Width = null, float? MaximumHeight = null, bool? Stack = null, int InitialFocus = 0,
    Action? FinalFocus = null, [UiDslIgnore] Func<bool>? CanSubmit = null, [UiDslIgnore] Action<Exception>? OnError = null,
    bool ExternalTrigger = false, Func<string>? ReadTrigger = null, float InlineRadius = 0);

[UiDslOptions]
public sealed record GlassPopoverOptions(string? Description = null, GlassPlacement? Placement = null,
    GlassButtonOptions? Trigger = null, GlassAppearance? Appearance = null, float Width = 288, bool Modal = false,
    bool DefaultOpen = false, UiBinding<bool>? Open = null, bool? Stack = null, float Padding = 16,
    [UiDslIgnore] Func<string>? ReadTrigger = null, bool AlignActionsStart = false);

public static partial class Glass
{
    public static UiWidget Dialog(string trigger, string title, GlassDialogAction[] actions,
        GlassDialogOptions? options = null, UiWidget? content = null, GlassDialogController? controller = null)
        => new GlassDialogControl(trigger, title, actions, options ?? new(), content, controller, null);

    public static UiWidget Popover(string trigger, string title, GlassDialogAction[] actions,
        GlassPopoverOptions? options = null, UiWidget? content = null, GlassDialogController? controller = null)
    {
        options ??= new();
        var pane = new GlassDialogOptions(options.Description, Mode: options.Modal ? GlassDialogMode.Modal : GlassDialogMode.NonModal,
            DefaultOpen: options.DefaultOpen, Open: options.Open, Trigger: options.Trigger ?? new(GlassSize.Large),
            Dim: 0, Appearance: options.Appearance, Width: options.Width, Stack: options.Stack, ReadTrigger: options.ReadTrigger);
        return new GlassDialogControl(trigger, title, actions, pane, content, controller, options);
    }
}

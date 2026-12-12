namespace Duxel.Core;

/// <summary>The displayed text and selected UTF-16 range immediately after a selection gesture.</summary>
public readonly record struct UiSmartTextSelectionRequest(string Text, UiTextSelection Selection);

/// <summary>Suggests a more useful selection for a supported text field. Password fields are excluded.</summary>
public interface IUiSmartTextSelectionProvider
{
    /// <summary>Runs on a worker. Return null to keep the selection, or return a range in the displayed text.</summary>
    ValueTask<UiTextSelection?> SuggestSelectionAsync(UiSmartTextSelectionRequest request, CancellationToken cancellationToken);
}

/// <summary>Classifies a selection and supplies ordered menu commands for the resulting display range.</summary>
public interface IUiSmartTextClassificationProvider : IUiSmartTextSelectionProvider
{
    /// <summary>Runs on a worker. Suggest a different range only when requested. The first action is the primary command.</summary>
    ValueTask<UiSmartTextClassification?> ClassifyTextAsync(UiSmartTextSelectionRequest request, bool suggestSelection,
        CancellationToken cancellationToken);

    async ValueTask<UiTextSelection?> IUiSmartTextSelectionProvider.SuggestSelectionAsync(
        UiSmartTextSelectionRequest request, CancellationToken cancellationToken)
        => (await ClassifyTextAsync(request, suggestSelection: true, cancellationToken).ConfigureAwait(false))?.SuggestedSelection;
}

/// <summary>Actions refer to the suggested range, or to the original range when no suggestion was made.</summary>
public sealed record UiSmartTextClassification(UiTextSelection? SuggestedSelection = null,
    IReadOnlyList<UiTextProcessingAction>? Actions = null);

internal sealed record UiSmartTextSelectionGesture(string Editor, string Text, UiTextSelection Selection, UiVector2 Pointer);

internal sealed record UiSmartTextSelectionOperation(string Editor, string Text, UiTextSelection Selection,
    UiSmartTextSelectionRequest Request, bool SuggestRange, UiMenuInputState? Menu, CancellationTokenSource Cancellation,
    Task<UiSmartTextClassification?> Worker, Task<UiSmartTextClassification?> Completion)
{
    internal int LastFrame { get; set; }
}

internal sealed record UiSmartTextSelectionActions(string Editor, string Text, UiTextSelection Selection,
    UiSmartTextSelectionRequest Request, UiTextProcessingAction[] Actions)
{
    internal int LastFrame { get; set; }
}

public sealed partial class UiState
{
    internal IUiSmartTextSelectionProvider? SmartTextSelectionProvider { get; private set; }
    internal UiSmartTextSelectionGesture? SmartTextSelectionGesture { get; set; }
    internal UiSmartTextSelectionOperation? SmartTextSelection { get; set; }
    internal UiSmartTextSelectionActions? SmartTextSelectionActions { get; set; }

    internal void SetSmartTextSelectionProvider(IUiSmartTextSelectionProvider? provider)
    {
        if (ReferenceEquals(SmartTextSelectionProvider, provider))
            return;
        SmartTextSelectionGesture = null;
        SmartTextSelectionActions = null;
        CancelSmartTextSelection();
        SmartTextSelectionProvider = provider;
    }

    internal void CancelSmartTextSelection()
    {
        if (SmartTextSelection is not { } operation)
            return;
        SmartTextSelection = null;
        CancelTextProviderWork(operation.Cancellation, Task.WhenAll(operation.Worker, operation.Completion));
    }
}

public sealed partial class UiImmediateContext
{
    private static readonly TimeSpan SmartTextSelectionTimeout = TimeSpan.FromMilliseconds(200);

    private void TrackSmartMouseSelection(string id, string text, UiTextSelection selection, bool eligible)
    {
        if (eligible && !IsTouchContact && selection.HasSelection && (_state.Modifiers & KeyModifiers.Shift) == 0
            && _state.SmartTextSelectionProvider is not null)
            _state.SmartTextSelectionGesture = new(id, text, selection, _mousePosition);
    }

    private bool UpdateSmartTextSelection(string id, UiTextEditBuffer buffer, string text, ref int caret,
        ref UiTextSelection selection, bool eligible, bool touchSelectionReleased, bool menuActive)
    {
        if (_state.SmartTextSelectionProvider is not { } provider)
            return false;
        if (menuActive || _state.SmartTextSelection?.Menu is not null)
            return false;

        var suggest = touchSelectionReleased;
        if (_state.SmartTextSelectionGesture is { } gesture && gesture.Editor == id)
        {
            var valid = eligible && ReferenceEquals(gesture.Text, text) && gesture.Selection == selection
                && DistanceSquared(gesture.Pointer, _mousePosition) <= DirectContactSlop * DirectContactSlop;
            suggest |= valid && _leftMouseReleased;
            if (!valid || !_leftMouseDown || _leftMouseReleased)
                _state.SmartTextSelectionGesture = null;
        }

        var toolbar = _state.TouchTextSelection is { Owner: { } owner, ToolbarRequested: true, Phase: UiTouchTextPhase.Idle }
            && owner == id;
        var request = eligible && selection.HasSelection && (suggest || toolbar
            || _state.SmartTextSelection?.Editor == id || _state.SmartTextSelectionActions?.Editor == id)
            ? CreateSmartTextRequest(buffer, text, selection) : default;
        var cached = GetSmartTextActions(id, text, selection, request);
        if (_state.SmartTextSelection is { } pending && pending.Editor == id)
        {
            if (!eligible || !MatchesSmartText(pending, id, text, selection, request) || _leftMousePressed
                || suggest || !pending.SuggestRange && !toolbar)
                _state.CancelSmartTextSelection();
            else
            {
                pending.LastFrame = _state.FrameCount;
                if (pending.Completion.IsCompleted && !_leftMouseDown)
                    return ApplySmartTextSelection(buffer, text, ref caret, ref selection, pending);
                return false;
            }
        }

        if (!eligible || _leftMouseDown || !request.Selection.HasSelection
            || !suggest && (!toolbar || cached is not null || provider is not IUiSmartTextClassificationProvider))
            return false;

        StartSmartTextSelection(id, text, selection, request, provider, suggest, null);
        return false;
    }

    private void StartSmartTextSelection(string id, string text, UiTextSelection selection, UiSmartTextSelectionRequest request,
        IUiSmartTextSelectionProvider provider, bool suggestRange, UiMenuInputState? menu)
    {
        _state.CancelSmartTextSelection();
        var cancellation = new CancellationTokenSource(SmartTextSelectionTimeout);
        var worker = Task.Run(async () =>
        {
            if (provider is IUiSmartTextClassificationProvider classifier)
            {
                var result = await classifier.ClassifyTextAsync(request, suggestRange, cancellation.Token).ConfigureAwait(false);
                return result is null ? null : result with { Actions = SnapshotTextActions(result.Actions) };
            }
            var suggestion = await provider.SuggestSelectionAsync(request, cancellation.Token).ConfigureAwait(false);
            return new UiSmartTextClassification(suggestion);
        }, cancellation.Token);
        var completion = worker.WaitAsync(cancellation.Token);
        _state.SmartTextSelection = new(id, text, selection, request, suggestRange, menu, cancellation, worker, completion)
            { LastFrame = _state.FrameCount };
        WakeWhenTextProviderCompletes(completion);
    }

    private bool ApplySmartTextSelection(UiTextEditBuffer buffer, string text, ref int caret, ref UiTextSelection selection,
        UiSmartTextSelectionOperation operation)
    {
        var result = FinishSmartTextSelection(operation);
        var request = operation.Request;
        var changed = false;
        if (operation.SuggestRange && result?.SuggestedSelection is { } suggestion)
        {
            if (!suggestion.HasSelection || (uint)suggestion.Start > (uint)request.Text.Length
                || (uint)suggestion.End > (uint)request.Text.Length)
                result = null;
            else
            {
                var mapped = buffer.GetDisplayProjection(text)?.Source(suggestion) ?? suggestion;
                if (!mapped.HasSelection)
                    result = null;
                else
                {
                    changed = selection != mapped;
                    selection = mapped;
                    caret = mapped.End;
                    request = CreateSmartTextRequest(buffer, text, selection);
                    if (request.Selection != suggestion)
                        result = null;
                }
            }
        }
        if (_state.SmartTextSelectionProvider is IUiSmartTextClassificationProvider)
            CacheSmartTextActions(operation.Editor, text, selection, request, result);
        return changed;
    }

    private UiSmartTextClassification? FinishSmartTextSelection(UiSmartTextSelectionOperation operation)
    {
        if (!operation.Completion.IsCompletedSuccessfully)
        {
            if (operation.Completion.IsFaulted)
                _state.LogDebug("Smart text selection provider failed.");
            _state.CancelSmartTextSelection();
            return null;
        }
        _state.SmartTextSelection = null;
        operation.Cancellation.Dispose();
        return operation.Completion.Result;
    }

    private static UiSmartTextSelectionRequest CreateSmartTextRequest(UiTextEditBuffer buffer, string text, UiTextSelection selection)
    {
        var projection = buffer.GetDisplayProjection(text);
        return new(projection?.PublishedText ?? text, projection?.Display(selection) ?? selection);
    }

    private static bool MatchesSmartText(UiSmartTextSelectionOperation operation, string id, string text, UiTextSelection selection,
        UiSmartTextSelectionRequest request)
        => operation.Editor == id && ReferenceEquals(operation.Text, text) && operation.Selection == selection && operation.Request == request;

    private UiSmartTextSelectionActions? GetSmartTextActions(string id, string text, UiTextSelection selection,
        UiSmartTextSelectionRequest request)
    {
        if (_state.SmartTextSelectionActions is not { } cached || cached.Editor != id)
            return null;
        if (!ReferenceEquals(cached.Text, text) || cached.Selection != selection || cached.Request != request)
        {
            _state.SmartTextSelectionActions = null;
            return null;
        }
        cached.LastFrame = _state.FrameCount;
        return cached;
    }

    private UiSmartTextSelectionActions CacheSmartTextActions(string id, string text, UiTextSelection selection,
        UiSmartTextSelectionRequest request, UiSmartTextClassification? classification)
    {
        var actions = classification?.Actions as UiTextProcessingAction[] ?? [];
        return _state.SmartTextSelectionActions = new(id, text, selection, request, actions) { LastFrame = _state.FrameCount };
    }

    private UiTextProcessingAction[] UpdateTextMenuSmartActions(string id, UiTextEditBuffer buffer, string text,
        UiTextSelection selection, bool password, UiMenuInputState menu)
    {
        if (password || !selection.HasSelection || _state.SmartTextSelectionProvider is not IUiSmartTextClassificationProvider provider)
            return [];
        var request = CreateSmartTextRequest(buffer, text, selection);
        if (!request.Selection.HasSelection)
            return [];
        if (GetSmartTextActions(id, text, selection, request) is { } cached)
            return cached.Actions;

        if (_state.SmartTextSelection is { } pending && !pending.SuggestRange
            && (pending.Menu is null || pending.Menu == menu) && MatchesSmartText(pending, id, text, selection, request))
        {
            pending = pending.Menu is null ? pending with { Menu = menu } : pending;
            pending.LastFrame = _state.FrameCount;
            _state.SmartTextSelection = pending;
            // Keep row identities and hit targets stable while a command is being pressed.
            if (pending.Completion.IsCompleted && !_leftMouseDown && menu.PressedValue is null && !menu.KeyboardPressed)
                return CacheSmartTextActions(id, text, selection, request, FinishSmartTextSelection(pending)).Actions;
        }
        else
            StartSmartTextSelection(id, text, selection, request, provider, suggestRange: false, menu);
        return [];
    }

    private void CancelTextMenuSmartActions(UiMenuInputState menu)
    {
        if (_state.SmartTextSelection?.Menu == menu)
            _state.CancelSmartTextSelection();
    }
}

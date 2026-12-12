namespace Duxel.Core;

/// <summary>Identifies the kind of value requested by a text field.</summary>
public readonly record struct UiTextAutofillRequest(string Hint, bool IsPassword);

/// <summary>Supplies values from an application-selected source after the user requests autofill.</summary>
public interface IUiTextAutofillProvider
{
    /// <summary>Checks field metadata for a supported request without reading a value.</summary>
    bool CanFill(UiTextAutofillRequest request);

    /// <summary>Requests one value on a worker. Return null when no value was chosen or available.</summary>
    ValueTask<string?> RequestTextAsync(UiTextAutofillRequest request, CancellationToken cancellationToken);
}

/// <summary>Checks whether a focused field has a saved match without returning its value to the UI.</summary>
public interface IUiTextAutofillSuggestionProvider : IUiTextAutofillProvider
{
    /// <summary>Runs on a worker. Password requests always receive an empty prefix.</summary>
    ValueTask<bool> HasSavedTextAsync(UiTextAutofillRequest request, string prefix, CancellationToken cancellationToken);
}

/// <summary>Optionally supplies a newly generated password after explicit selection in a new-password field.</summary>
public interface IUiTextPasswordGenerationProvider : IUiTextAutofillProvider
{
    /// <summary>Checks field metadata without generating or reading a password.</summary>
    bool CanGeneratePassword(UiTextAutofillRequest request);

    /// <summary>Runs on a worker. Return null if no password can be supplied or the user cancels.</summary>
    ValueTask<string?> GeneratePasswordAsync(UiTextAutofillRequest request, CancellationToken cancellationToken);
}

internal sealed class UiTextAutofillOperation(string id, UiTextAutofillRequest request, string originalText,
    int caret, int frame, CancellationTokenSource cancellation, Task<string?> completion, bool generatePassword)
{
    internal string Id { get; } = id;
    internal UiTextAutofillRequest Request { get; } = request;
    internal string OriginalText { get; } = originalText;
    internal int Caret { get; } = caret;
    internal int LastFrame { get; set; } = frame;
    internal CancellationTokenSource Cancellation { get; } = cancellation;
    internal Task<string?> Completion { get; } = completion;
    internal bool GeneratePassword { get; } = generatePassword;
    internal UiGeneratedPasswordProposal? Proposal { get; set; }
}

public sealed partial class UiState
{
    internal IUiTextAutofillProvider? TextAutofillProvider { get; private set; }
    internal UiTextAutofillOperation? TextAutofill { get; set; }

    internal void SetTextAutofillProvider(IUiTextAutofillProvider? provider)
    {
        if (ReferenceEquals(TextAutofillProvider, provider))
            return;
        CancelTextAutofill();
        CancelTextAutofillSuggestion();
        TextAutofillProvider = provider;
    }

    internal void CancelTextAutofill()
    {
        if (TextAutofill is not { } operation)
            return;
        TextAutofill = null;
        if (operation.Proposal is { } proposal)
        {
            proposal.Resolve(accepted: false);
            CancelTextAutofillSuggestion();
        }
        CancelTextProviderWork(operation.Cancellation, operation.Completion);
    }

    private static void CancelTextProviderWork(CancellationTokenSource cancellation, Task completion)
    {
        _ = Task.WhenAll(cancellation.CancelAsync(), completion).ContinueWith(
            static (finished, state) =>
            {
                // A canceled field no longer consumes the provider result.
                _ = finished.Exception;
                ((CancellationTokenSource)state!).Dispose();
            }, cancellation, CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
    }
}

public sealed partial class UiImmediateContext
{
    private bool CanRequestTextAutofill(string? hint, bool obscured) =>
        hint is not null && _state.TextAutofill is null
        && _state.TextAutofillProvider?.CanFill(new(hint, obscured)) == true;

    private void RequestTextAutofill(string id, string? hint, bool obscured, string text, int caret, bool generatePassword)
    {
        if (hint is null || _state.FocusedId != id || _state.TextAutofill is not null || _state.TextAutofillProvider is not { } provider)
            return;

        var request = new UiTextAutofillRequest(hint, obscured);
        Func<UiTextAutofillRequest, CancellationToken, ValueTask<string?>> retrieve;
        if (generatePassword)
        {
            if (!obscured || text.Length != 0 || provider is not IUiTextPasswordGenerationProvider generator
                || !generator.CanGeneratePassword(request))
                return;
            retrieve = generator.GeneratePasswordAsync;
        }
        else
        {
            if (!provider.CanFill(request)) return;
            retrieve = provider.RequestTextAsync;
        }
        var cancellation = new CancellationTokenSource();
        var completion = Task.Run(async () =>
            await retrieve(request, cancellation.Token).ConfigureAwait(false), cancellation.Token);
        _state.TextAutofill = new(id, request, text, caret, _state.FrameCount, cancellation, completion, generatePassword);
        WakeWhenTextProviderCompletes(completion);
    }

    private void WakeWhenTextProviderCompletes(Task completion)
    {
        if (_requestFrame is { } wake)
            _ = completion.ContinueWith(static (_, state) => ((Action)state!).Invoke(), wake,
                CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
    }

    private bool ApplyCompletedTextAutofill(string id, string? hint, bool obscured, bool canEdit,
        UiTextEditBuffer buffer, ref string text, ref int caret, ref UiTextSelection selection, int maxLength, bool multiline,
        bool generatePassword = false, UiPasswordGenerationReview? review = null, bool fieldAvailable = true)
    {
        if (_state.TextAutofill is not { } operation || operation.Id != id)
            return false;
        var proposal = operation.Proposal;
        var blocked = _blockingKeyboardTier > _popupTierDepth;
        if (!fieldAvailable || hint is null || operation.Request != new UiTextAutofillRequest(hint, obscured) || operation.GeneratePassword != generatePassword
            || !ReferenceEquals(operation.OriginalText, text) || operation.Caret != caret || selection.HasSelection
            || (proposal is null ? !canEdit || _state.FocusedId != id || blocked
                : !ReferenceEquals(proposal.Review, review) || proposal.Accepted == false))
        {
            _state.CancelTextAutofill();
            return false;
        }

        operation.LastFrame = _state.FrameCount;
        if (!IsHostWindowActive || !operation.Completion.IsCompleted || proposal is not null && (proposal.Accepted != true || blocked || !canEdit))
            return false;

        if (!operation.Completion.IsCompletedSuccessfully || operation.Completion.Result is not { } supplied)
        {
            _state.TextAutofill = null;
            operation.Cancellation.Dispose();
            if (operation.Completion.IsFaulted)
            {
                _ = operation.Completion.Exception;
                _state.LogDebug("Text autofill provider failed.");
            }
            return false;
        }

        var replacement = proposal?.Text ?? SanitizeText(supplied, multiline, preserveLineBreaks: buffer.PreserveLineBreaks);
        if (proposal is null && review is not null && replacement.Length > 0 && replacement.Length <= maxLength
            && review.Offer(replacement, _requestFrame) is { } offered)
        {
            operation.Proposal = offered;
            _requestFrame?.Invoke();
            return false;
        }

        _state.TextAutofill = null;
        operation.Cancellation.Dispose();
        if (review is not null && proposal is null)
            return false;
        if (generatePassword && replacement.Length == 0 || !buffer.HasInputTransformation && replacement.Length > maxLength)
            return false;

        var previous = text;
        if ((buffer.HasInputTransformation || previous != replacement) &&
            !ApplyUserTextChange(buffer, ref text, ref caret, ref selection, 0, text.Length, replacement))
            return false;

        buffer.MarkAutofilled();
        return previous != text;
    }
}

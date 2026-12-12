namespace Duxel.Core;

/// <summary>Application command offered by supported text fields when text is selected.</summary>
public sealed record UiTextProcessingAction(string Label, Action<UiTextProcessingRequest> Invoke)
{
    /// <summary>Optional icon displayed beside the command.</summary>
    public UiMenuIcon Icon { get; init; }
}

/// <summary>The selected display text and editing mode. Password fields supply only mask characters.</summary>
public readonly record struct UiTextProcessingRequest(string Text, bool IsReadOnly, bool IsPassword);

/// <summary>Discovers commands for a new editing menu or touch toolbar without receiving the selected text.</summary>
public interface IUiTextProcessingActionSource
{
    IReadOnlyList<UiTextProcessingAction> GetActions();
}

public sealed partial class UiImmediateContext
{
    internal static UiTextProcessingAction[] SnapshotTextActions(IReadOnlyList<UiTextProcessingAction>? actions)
    {
        var snapshot = actions?.ToArray() ?? [];
        foreach (var action in snapshot)
        {
            ArgumentNullException.ThrowIfNull(action);
            ArgumentException.ThrowIfNullOrWhiteSpace(action.Label);
            ArgumentNullException.ThrowIfNull(action.Invoke);
        }
        return snapshot;
    }
}

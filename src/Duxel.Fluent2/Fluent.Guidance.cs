namespace Duxel.Core;

public readonly record struct UiTeachingStep(string Title, string Description);
public sealed record UiTeachingPopoverOptions(string DismissLabel = "Dismiss", string BackLabel = "Back",
    string NextLabel = "Next", string DoneLabel = "Done", UiPopoverOptions? Popover = null);

public static partial class Fluent
{
    /// <summary>A standalone information icon with a named, keyboard-accessible note.</summary>
    public static UiWidget InfoButton(string label, UiWidget information, UiLabelSize size = UiLabelSize.Medium)
        => new UiInfoButton(label, information, size);

    /// <summary>Shows a short walkthrough. Only accepting Done on the last page signals completion.</summary>
    public static UiFluentPopover TeachingPopover(string label, ReadOnlyMemory<UiTeachingStep> steps,
        UiTeachingPopoverOptions? options = null, Action? completed = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        if (steps.IsEmpty) throw new ArgumentException("Supply at least one step.", nameof(steps));
        foreach (var step in steps.Span)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(step.Title);
            ArgumentException.ThrowIfNullOrWhiteSpace(step.Description);
        }
        options ??= new();
        ArgumentException.ThrowIfNullOrWhiteSpace(options.DismissLabel);
        ArgumentException.ThrowIfNullOrWhiteSpace(options.BackLabel);
        ArgumentException.ThrowIfNullOrWhiteSpace(options.NextLabel);
        ArgumentException.ThrowIfNullOrWhiteSpace(options.DoneLabel);
        var pages = steps.ToArray();
        var page = new UiState<int>(0);
        UiFluentPopover? popup = null;
        var back = Button(options.DismissLabel);
        var next = Button(pages.Length == 1 ? options.DoneLabel : options.NextLabel);
        back.Activated = () =>
        {
            if (page.Value == 0) popup!.Close();
            else Show(page.Value - 1);
        };
        next.Activated = Advance;

        // Keep the same buttons alive across steps so a keyboard user can press
        // Enter repeatedly. Reopening after dismissal always starts on page one.
        void Show(int index)
        {
            page.Value = index;
            back.Label = index == 0 ? options.DismissLabel : options.BackLabel;
            next.Label = index == pages.Length - 1 ? options.DoneLabel : options.NextLabel;
        }
        void Advance()
        {
            if (page.Value < pages.Length - 1) Show(page.Value + 1);
            else if (popup!.Close()) completed?.Invoke();
        }

        var content = Dux.Column(new(Spacing: 12, MainAxisSize: UiMainAxisSize.Min),
            Text(global::Duxel.Core.Text.Subtitle2, () => pages[page.Value].Title),
            new UiFluentDynamicWrappedText(() => pages[page.Value].Description),
            Dux.Wrap(new(Spacing: 8, RunSpacing: 6, CrossAlignment: UiWrapCrossAlignment.Center),
                Text(global::Duxel.Core.Text.Caption1, () => $"{page.Value + 1} / {pages.Length}"),
                back, next));
        popup = Popover(label, content, options.Popover ?? new UiPopoverOptions(Width: 328, WithArrow: true));
        popup.ResetOnClose = () => Show(0);
        return popup;
    }
}

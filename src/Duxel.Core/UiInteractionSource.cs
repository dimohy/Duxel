namespace Duxel.Core;

[Flags]
public enum UiInteraction
{
    None = 0,
    Hover = 1,
    Press = 2,
    Drag = 4,
    Focus = 8
}

/// <summary>Tracks overlapping interactions on the UI thread.</summary>
public sealed class UiInteractionSource
{
    internal const UiInteraction PointerInteractions = UiInteraction.Hover | UiInteraction.Press | UiInteraction.Drag;
    private int _hover, _press, _drag, _focus;

    public UiInteraction Active => ActiveExcept(UiInteraction.None);

    public bool IsActive => Active != UiInteraction.None;
    internal int PressAndFocusCount => _press + _focus;
    /// <summary>Raised when the set of active interaction kinds changes.</summary>
    public event Action? Changed;
    internal event Action? VisibilityChanged;
    internal event Action? ContributionsChanged;

    /// <summary>Starts one interaction. Dispose the returned handle on completion or cancellation.</summary>
    public IDisposable Begin(UiInteraction interaction)
    {
        var before = Active;
        Counter(interaction)++;
        Notify(before);
        return new Lifetime(this, interaction);
    }

    internal UiInteraction ActiveExcept(UiInteraction contribution) =>
        Counted(UiInteraction.Hover, _hover, contribution) |
        Counted(UiInteraction.Press, _press, contribution) |
        Counted(UiInteraction.Drag, _drag, contribution) |
        Counted(UiInteraction.Focus, _focus, contribution);

    internal void ReplaceContribution(UiInteraction previous, UiInteraction next)
    {
        if (previous == next)
            return;
        var before = Active;
        UpdateCounter(ref _hover, UiInteraction.Hover, previous, next);
        UpdateCounter(ref _press, UiInteraction.Press, previous, next);
        UpdateCounter(ref _drag, UiInteraction.Drag, previous, next);
        UpdateCounter(ref _focus, UiInteraction.Focus, previous, next);
        Notify(before);
    }

    private static int Includes(UiInteraction value, UiInteraction kind) => (value & kind) == 0 ? 0 : 1;

    private static UiInteraction Counted(UiInteraction kind, int count, UiInteraction contribution)
        => count > Includes(contribution, kind) ? kind : UiInteraction.None;

    private static void UpdateCounter(ref int counter, UiInteraction kind, UiInteraction previous, UiInteraction next)
        => counter += Includes(next, kind) - Includes(previous, kind);

    private void Notify(UiInteraction before)
    {
        var after = Active;
        ContributionsChanged?.Invoke();
        if (before == after)
            return;
        if (((before & PointerInteractions) == 0) != ((after & PointerInteractions) == 0))
            VisibilityChanged?.Invoke();
        Changed?.Invoke();
    }

    private ref int Counter(UiInteraction interaction)
    {
        switch (interaction)
        {
            case UiInteraction.Hover: return ref _hover;
            case UiInteraction.Press: return ref _press;
            case UiInteraction.Drag: return ref _drag;
            case UiInteraction.Focus: return ref _focus;
            default: throw new ArgumentOutOfRangeException(nameof(interaction));
        }
    }

    private sealed class Lifetime(UiInteractionSource source, UiInteraction interaction) : IDisposable
    {
        private UiInteractionSource? _source = source;

        public void Dispose()
        {
            if (_source is not { } owner)
                return;
            _source = null;
            var before = owner.Active;
            owner.Counter(interaction)--;
            owner.Notify(before);
        }
    }
}

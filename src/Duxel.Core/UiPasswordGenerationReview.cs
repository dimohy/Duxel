namespace Duxel.Core;

/// <summary>Holds a generated password until the user accepts or dismisses it. Use on the UI thread.</summary>
public sealed class UiPasswordGenerationReview
{
    private UiGeneratedPasswordProposal? _pending;

    /// <summary>The pending password. Present this only in a secure control.</summary>
    public string? Candidate => _pending?.Text;

    /// <summary>Allows the originating text field to apply the pending password.</summary>
    public void Accept() => _pending?.Resolve(accepted: true);

    /// <summary>Discards the pending password.</summary>
    public void Cancel() => _pending?.Resolve(accepted: false);

    internal UiGeneratedPasswordProposal? Offer(string text, Action? wake)
        => _pending is null ? _pending = new(this, text, wake) : null;

    internal void Clear(UiGeneratedPasswordProposal proposal)
    {
        if (ReferenceEquals(_pending, proposal)) _pending = null;
    }
}

internal sealed class UiGeneratedPasswordProposal(UiPasswordGenerationReview review, string text, Action? wake)
{
    internal UiPasswordGenerationReview Review { get; } = review;
    internal string Text { get; private set; } = text;
    internal bool? Accepted { get; private set; }

    internal void Resolve(bool accepted)
    {
        if (Accepted is not null) return;
        Accepted = accepted;
        if (!accepted) Text = string.Empty;
        Review.Clear(this);
        wake?.Invoke();
    }
}

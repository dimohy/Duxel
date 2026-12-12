using System.Reflection;

[assembly: AssemblyMetadata("Duxel.Dsl.Reference.Dux.ParagraphLayoutState", "Duxel.Core.UiParagraphLayoutState")]

namespace Duxel.Core;

/// <summary>A laid-out paragraph row, in paragraph-local logical units and source UTF-16 offsets.</summary>
public readonly record struct UiParagraphLineLayout(int Start, int End, UiRect Bounds, float Baseline, bool RightToLeft,
    bool IsEllipsized, int VisiblePrefixEnd, int? VisibleSuffixStart);

/// <summary>The immutable result of arranging a paragraph.</summary>
public sealed class UiParagraphLayoutResult
{
    internal UiParagraphLayoutResult(UiVector2 size, bool didOverflowWidth, bool didOverflowHeight,
        UiParagraphLineLayout[] lines)
    {
        Size = size;
        DidOverflowWidth = didOverflowWidth;
        DidOverflowHeight = didOverflowHeight;
        Lines = Array.AsReadOnly(lines);
    }

    public UiVector2 Size { get; }
    public bool DidOverflowWidth { get; }
    public bool DidOverflowHeight { get; }
    public bool HasVisualOverflow => DidOverflowWidth || DidOverflowHeight;
    public IReadOnlyList<UiParagraphLineLayout> Lines { get; }
    public float FirstBaseline => Lines.Count == 0 ? 0 : Lines[0].Baseline;
    public float LastBaseline => Lines.Count == 0 ? 0 : Lines[^1].Baseline;
}

/// <summary>Observes the last published layout of a single mounted paragraph.</summary>
public sealed class UiParagraphLayoutState
{
    private UiParagraphLayoutObserver? _owner;

    public UiParagraphLayoutResult? Result { get; private set; }
    public event Action<UiParagraphLayoutResult>? Changed;

    internal void Attach(UiParagraphLayoutObserver owner)
    {
        if (ReferenceEquals(_owner, owner))
            return;
        if (_owner is not null)
            throw new InvalidOperationException("This layout state is already attached to a paragraph.");
        _owner = owner;
    }

    internal void Detach(UiParagraphLayoutObserver owner)
    {
        if (ReferenceEquals(_owner, owner))
            _owner = null;
    }

    internal void Publish(UiParagraphLayoutResult result)
    {
        Result = result;
        Changed?.Invoke(result);
    }
}

internal readonly record struct UiParagraphLayoutKey(UiVisualTextLines Lines, int Revision, UiVector2 Size,
    UiItemHorizontalAlign Alignment);

internal sealed class UiParagraphLayoutObserver(UiParagraphLayoutState? state, Action? onLayout) : IDisposable
{
    private UiParagraphLayoutKey? _last;
    private bool _disposed;

    internal bool NeedsLayout(UiParagraphLayoutKey key)
    {
        if (_disposed)
            return false;
        state?.Attach(this);
        return _last != key;
    }

    internal void Publish(UiParagraphLayoutKey key, UiParagraphLayoutResult result)
    {
        if (_disposed || _last == key)
            return;
        _last = key;
        state?.Publish(result);
        if (!_disposed)
            onLayout?.Invoke();
    }

    public void Dispose()
    {
        _disposed = true;
        _last = null;
        state?.Detach(this);
    }
}

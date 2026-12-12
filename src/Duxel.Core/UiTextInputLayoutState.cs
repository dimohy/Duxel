using System.Reflection;

[assembly: AssemblyMetadata("Duxel.Dsl.Reference.Dux.TextInputLayoutState", "Duxel.Core.UiTextInputLayoutState")]

namespace Duxel.Core;

/// <summary>Geometry for one visual line in the displayed text, in editor-local logical units.</summary>
public readonly record struct UiTextInputLineLayout(int Start, int End, UiRect Bounds, float Baseline)
{
    /// <summary>Whether layout painted a discretionary hyphen for this line without adding text to the value.</summary>
    public bool HasDiscretionaryHyphen { get; init; }

    /// <summary>The resolved paragraph direction, when the editor supplies a paragraph direction rule.</summary>
    public bool? ParagraphRightToLeft { get; init; }

    internal PlatformTextLineGeometry? Geometry { get; init; }
    internal float GeometryScale { get; init; }
    internal float FormattedOrigin { get; init; }

    /// <summary>Gets a caret position for a displayed UTF-16 offset when native geometry is available.</summary>
    public bool TryGetCaretX(int offset, out float x)
    {
        if (offset < Start || offset > End)
            throw new ArgumentOutOfRangeException(nameof(offset));
        if (Geometry is { } geometry && geometry.Length == End - Start)
        {
            x = Bounds.X - FormattedOrigin + geometry.CaretX(offset - Start) * GeometryScale;
            return true;
        }
        x = default;
        return false;
    }
}

/// <summary>Immutable layout of the displayed editor text. Contains geometry and offsets, without text.</summary>
public sealed class UiTextInputLayoutResult
{
    internal UiTextInputLayoutResult(UiVector2 textSize, UiVector2 viewportSize, float contentScale,
        int displayedLength, UiTextInputLineLayout[] lines)
    {
        TextSize = textSize;
        ViewportSize = viewportSize;
        ContentScale = contentScale;
        DisplayedLength = displayedLength;
        Lines = Array.AsReadOnly(lines);
    }

    public UiVector2 TextSize { get; }
    public UiVector2 ViewportSize { get; }
    public float ContentScale { get; }
    /// <summary>Number of UTF-16 code units in the displayed layout, including any applied projection.</summary>
    public int DisplayedLength { get; }
    public IReadOnlyList<UiTextInputLineLayout> Lines { get; }
    public float FirstBaseline => Lines[0].Baseline;
    public float LastBaseline => Lines[^1].Baseline;
}

/// <summary>Observes the last published layout of a single mounted editor.</summary>
public sealed class UiTextInputLayoutState
{
    private UiTextInputLayoutObserver? _owner;

    public UiTextInputLayoutResult? Result { get; private set; }
    public event Action<UiTextInputLayoutResult>? Changed;

    internal void Attach(UiTextInputLayoutObserver owner)
    {
        if (ReferenceEquals(_owner, owner))
            return;
        if (_owner is not null)
            throw new InvalidOperationException("This layout state is already attached to a text editor.");
        _owner = owner;
    }

    internal void Detach(UiTextInputLayoutObserver owner)
    {
        if (ReferenceEquals(_owner, owner))
            _owner = null;
    }

    internal void Publish(UiTextInputLayoutResult result)
    {
        Result = result;
        Changed?.Invoke(result);
    }
}

internal readonly record struct UiTextInputLayoutKey(UiLayoutMeasurementKey Typography, UiVector2 Text, UiVector2 Viewport,
    float Baseline, int Length, int Revision, bool Composition, int LineCount);

internal sealed class UiTextInputLayoutObserver(UiTextInputLayoutState? state, Action? onLayout) : IDisposable
{
    private UiTextInputLayoutKey? _last;
    private bool _disposed;

    internal bool Matches(UiTextInputLayoutState? candidate, Action? callback) => ReferenceEquals(state, candidate) && onLayout == callback;

    internal bool NeedsLayout(UiTextInputLayoutKey key)
    {
        if (_disposed)
            return false;
        state?.Attach(this);
        return _last != key;
    }

    internal void Publish(UiTextInputLayoutKey key, UiTextInputLayoutResult result)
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
        state?.Detach(this);
    }
}

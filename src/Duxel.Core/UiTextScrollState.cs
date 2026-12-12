using System.Reflection;

[assembly: AssemblyMetadata("Duxel.Dsl.Reference.Dux.TextScrollState", "Duxel.Core.UiTextScrollState")]

namespace Duxel.Core;

/// <summary>Tracks the visible position along a text editor's primary scroll axis.</summary>
public sealed class UiTextScrollState
{
    private float? _requestedOffset;
    private Action? _requestFrame;

    /// <summary>The position applied by the editor, in logical units.</summary>
    public float Offset { get; private set; }
    /// <summary>The maximum possible offset from the latest layout.</summary>
    public float MaximumOffset { get; private set; }
    /// <summary>The latest width for a single-line editor or height for a multiline editor.</summary>
    public float ViewportSize { get; private set; }

    /// <summary>Raised when the applied position or viewport changes.</summary>
    public event Action? Changed;

    /// <summary>Requests a position to be clamped and applied in the next editor frame.</summary>
    public void ScrollTo(float offset)
    {
        if (!float.IsFinite(offset))
            throw new ArgumentOutOfRangeException(nameof(offset));
        offset = MathF.Max(0, offset);
        if ((_requestedOffset ?? Offset) == offset)
            return;
        _requestedOffset = offset;
        _requestFrame?.Invoke();
    }

    internal void Attach(Action requestFrame)
    {
        if (_requestFrame is not null)
            throw new InvalidOperationException("This scroll state is already attached to a text editor.");
        _requestFrame = requestFrame;
        _requestedOffset ??= Offset;
    }

    internal void Detach() => _requestFrame = null;

    internal float? TakeRequest()
    {
        var offset = _requestedOffset;
        _requestedOffset = null;
        return offset;
    }

    internal void Publish(float offset, float maximumOffset, float viewportSize)
    {
        if (Offset == offset && MaximumOffset == maximumOffset && ViewportSize == viewportSize)
            return;
        Offset = offset;
        MaximumOffset = maximumOffset;
        ViewportSize = viewportSize;
        Changed?.Invoke();
    }
}

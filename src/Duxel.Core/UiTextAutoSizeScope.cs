namespace Duxel.Core;

/// <summary>Returns a positive font size in logical units using the current text and measurement constraints.</summary>
/// <remarks>Keep the policy deterministic. Unchanged text, styles and constraints can reuse its result.</remarks>
public delegate float UiTextSizePolicy(UiTextAutoSizeScope scope);

/// <summary>The space needed for a candidate before clipping or ellipsis.</summary>
public readonly record struct UiTextSizeMeasurement(float Width, float Height, int LineCount, bool Fits);

/// <summary>Measures the current styled text during automatic font sizing.</summary>
public readonly ref struct UiTextAutoSizeScope
{
    private readonly Func<float, UiTextSizeMeasurement> _measure;

    internal UiTextAutoSizeScope(string text, float availableWidth, float availableHeight, int maxLines,
        Func<float, UiTextSizeMeasurement> measure)
    {
        Text = text;
        AvailableWidth = availableWidth;
        AvailableHeight = availableHeight;
        MaxLines = maxLines;
        _measure = measure;
    }

    public string Text { get; }
    public float AvailableWidth { get; }
    public float AvailableHeight { get; }
    public int MaxLines { get; }

    /// <summary>Measures the same source and spans that will be drawn, at the given base font size.</summary>
    public UiTextSizeMeasurement Measure(float fontSize) => _measure(fontSize);
}

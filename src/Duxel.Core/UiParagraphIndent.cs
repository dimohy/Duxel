namespace Duxel.Core;

/// <summary>Measures an indent as text-scaled logical units or as a multiple of the paragraph font size.</summary>
public enum UiParagraphIndentUnit { ScaledLogical, Em }

/// <summary>Indents the first and following lines from the leading edge of a paragraph.</summary>
[UiDslOptions]
public readonly record struct UiParagraphIndent
{
    public UiParagraphIndent(float first = 0, float rest = 0,
        UiParagraphIndentUnit firstUnit = UiParagraphIndentUnit.ScaledLogical,
        UiParagraphIndentUnit restUnit = UiParagraphIndentUnit.ScaledLogical)
    {
        if (!float.IsFinite(first) || !float.IsFinite(rest) || !Enum.IsDefined(firstUnit) || !Enum.IsDefined(restUnit))
            throw new ArgumentOutOfRangeException(nameof(first), "Paragraph indents require finite amounts and valid units.");
        First = first;
        Rest = rest;
        FirstUnit = firstUnit;
        RestUnit = restUnit;
    }

    public float First { get; }
    public float Rest { get; }
    public UiParagraphIndentUnit FirstUnit { get; }
    public UiParagraphIndentUnit RestUnit { get; }
}

internal readonly record struct UiResolvedParagraphIndent(float First, float Rest)
{
    internal bool IsEmpty => First == 0 && Rest == 0;
    internal UiResolvedParagraphIndent Scale(float factor) => new(First * factor, Rest * factor);
    internal static float Available(float width, float indent) => MathF.Max(0, width - indent);
}

public sealed partial class UiImmediateContext
{
    internal UiResolvedParagraphIndent ResolveParagraphIndent(UiParagraphIndent indent)
    {
        var size = _pushedFontSize / _contentScale;
        return new(indent.First * (indent.FirstUnit == UiParagraphIndentUnit.Em ? size : _textSettings.Scale),
            indent.Rest * (indent.RestUnit == UiParagraphIndentUnit.Em ? size : _textSettings.Scale));
    }
}

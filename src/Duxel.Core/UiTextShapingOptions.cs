namespace Duxel.Core;

/// <summary>Shaping and paragraph options for an editor's displayed text.</summary>
[UiDslOptions]
public readonly record struct UiTextShapingOptions(string? FontFeatureSettings = null, string? LocaleList = null)
{
    /// <summary>Formatting shared by the editor's paragraphs unless a display paragraph style applies.</summary>
    [UiDslOptions] public UiTextParagraphStyle? ParagraphStyle { get; init; }
    internal bool UseAddressWordBreaks { get; init; }
}

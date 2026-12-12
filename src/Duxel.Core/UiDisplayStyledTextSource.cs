using System.Globalization;
using System.Reflection;

[assembly: AssemblyMetadata("Duxel.Dsl.Input.Dux.TextDisplayStyling", "Duxel.Core.UiTextDisplayStyling")]

namespace Duxel.Core;

/// <summary>Returns ordered style ranges in the displayed UTF-16 text after any display edits.</summary>
public delegate IReadOnlyList<UiTextStyleRange> UiTextDisplayStyling(string displayedText);

internal sealed class UiDisplayStyledTextSource(string source, string display, int[] map, UiStyledDisplayRun[] runs,
    UiTextParagraphStyleRange[]? paragraphs = null, UiTextParagraphStyle? paragraph = null)
    : UiStyledTextSource
{
    internal override UiStyledTextProjection Projection { get; } = new(display, map, runs);
    internal override string Source => source;
    internal override long Revision => 0;
    internal override IReadOnlyList<UiStyledSourceRun> Runs => [];
    internal override UiSourceTextRange? ActiveBlock => null;
    internal override UiStyledTextSource Composition => throw new NotSupportedException();
    internal UiTextParagraphStyleRange[] Paragraphs { get; } = paragraphs ?? [];
    internal UiTextParagraphStyle? Paragraph { get; } = paragraph;
    private UiDisplayStyledTextSource? _displaySource;
    private (UiTextParagraphStyle Style, UiDisplayStyledTextSource Source)? _withDefaultParagraph;

    internal static UiDisplayStyledTextSource Plain(string source, string display, int[]? map = null, UiTextParagraphStyle? paragraph = null)
        => new(source, display, map ?? IdentityMap(display.Length),
            [new(0, display.Length, new() { Defaults = new(default, Inherit: false), EditorDisplay = true })], paragraph: paragraph);

    internal UiDisplayStyledTextSource WithDefaultParagraph(UiTextParagraphStyle format)
    {
        if (_withDefaultParagraph is { } cached && cached.Style == format)
            return cached.Source;
        var result = Paragraphs.Length == 0 ? new(source, display, map, runs, paragraph: Paragraph?.WithDefaults(format) ?? format)
            : new UiDisplayStyledTextSource(source, display, map, runs, Array.ConvertAll(Paragraphs, range =>
                range with { Style = range.Style.WithDefaults(format) }));
        _withDefaultParagraph = (format, result);
        return result;
    }

    internal static UiDisplayStyledTextSource? Create(string source, string display, int[] map,
        IReadOnlyList<UiTextStyleRange> ranges, IReadOnlyList<UiTextParagraphStyleRange> paragraphRanges)
    {
        ArgumentNullException.ThrowIfNull(ranges);
        var paragraphs = UiTextParagraphStyleRange.Resolve(display, paragraphRanges);
        if (ranges.Count == 0 && paragraphs.Length == 0)
            return null;
        var inline = UiTextStyleRange.Resolve(display, ranges);
        var boundaries = StringInfo.ParseCombiningCharacters(display);
        var runs = new UiStyledDisplayRun[inline.Length];
        var start = 0;
        for (var i = 0; i < runs.Length; i++)
        {
            if (start != display.Length && Array.BinarySearch(boundaries, start) < 0)
                throw new ArgumentException("Display styles cannot split a Unicode text element.", nameof(ranges));
            runs[i] = new(start, inline[i].Text.Length, new() { Defaults = new(inline[i].Defaults ?? default), EditorDisplay = true });
            start += inline[i].Text.Length;
        }
        return new(source, display, map, runs, paragraphs);
    }

    internal UiDisplayStyledTextSource AsSingleLineSource() =>
        _displaySource ??= new(display, display, IdentityMap(display.Length), runs,
            paragraph: Paragraphs.Length > 0 ? Paragraphs[0].Style : Paragraph);

    internal UiDisplayStyledTextSource Slice(int start, int end, UiTextParagraphStyle format)
    {
        var slice = display[start..end];
        var selected = new List<UiStyledDisplayRun>();
        foreach (var run in Projection.RunsFrom(start))
        {
            if (run.Start >= end)
                break;
            var first = Math.Max(start, run.Start);
            var last = Math.Min(end, run.Start + run.Length);
            selected.Add(new(first - start, last - first, run.Style));
        }
        if (selected.Count == 0)
            selected.Add(new(0, 0, EditorStyle()));
        return new(slice, slice, IdentityMap(slice.Length), selected.ToArray(), paragraph: format);
    }

    private static int[] IdentityMap(int count)
    {
        var map = new int[count + 1];
        for (var i = 0; i < map.Length; i++)
            map[i] = i;
        return map;
    }

    private static UiStyledTextStyle EditorStyle() => new() { Defaults = new(default), EditorDisplay = true };

    internal override void Prepare(string text, int activeIndex, bool preserveActiveBlock = false)
    {
        if (text != source)
            throw new ArgumentException("The styled display must be used with its source text.", nameof(text));
    }
}

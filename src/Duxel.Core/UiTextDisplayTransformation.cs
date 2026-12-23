using System.Buffers;
using System.Globalization;
using System.Reflection;
using System.Text;

[assembly: AssemblyMetadata("Duxel.Dsl.Input.Dux.TextDisplayTransformation", "Duxel.Core.UiTextDisplayTransformation")]

namespace Duxel.Core;

/// <summary>Displays a separator between groups of complete text elements.</summary>
[UiDslOptions]
public sealed record UiTextDisplayGrouping(int GroupSize = 4, string Separator = "-")
{
    internal void Validate()
    {
        if (GroupSize < 1)
            throw new ArgumentOutOfRangeException(nameof(GroupSize));
        ArgumentException.ThrowIfNullOrEmpty(Separator);
        UiTextDisplayProjection.ValidateDisplayText(Separator);
    }

    internal List<UiTextDisplayEdit> CreateEdits(string source)
    {
        List<UiTextDisplayEdit> edits = [];
        var count = 0;
        for (var index = 0; index < source.Length;)
        {
            var length = StringInfo.GetNextTextElementLength(source.AsSpan(index));
            if (source[index] is '\r' or '\n')
            {
                count = 0;
                index += length;
                continue;
            }
            if (count == GroupSize)
            {
                edits.Add(new(index, 0, Separator));
                count = 0;
            }
            index += length;
            count++;
        }
        return edits;
    }
}

/// <summary>A visual replacement. Offsets are UTF-16 positions in the original, unchanged value.</summary>
public readonly record struct UiTextDisplayEdit(int Start, int Length, string Text);

/// <summary>Returns ordered, nonoverlapping display edits based on the original value.</summary>
public delegate IReadOnlyList<UiTextDisplayEdit> UiTextDisplayTransformation(string source);

internal enum UiTextLineBreakPresentation { Default, SingleLine, Multiline }

internal sealed class UiTextDisplayProjection
{
    private readonly int[] _before;
    private readonly int[] _after;
    private readonly Replacement[] _replacements;
    private int[]? _displayElements;
    private UiDisplayStyledTextSource? _plainStyling;
    private readonly UiTextLineBreakPresentation _lineBreaks;
    internal string Text { get; }
    internal string PublishedText { get; }
    internal bool KeepsCarriageReturns => _lineBreaks == UiTextLineBreakPresentation.Multiline;
    internal bool HasIdentityMapping { get; }
    internal UiDisplayStyledTextSource? Styling { get; }

    internal UiDisplayStyledTextSource PlainStyling(string source, UiTextParagraphStyle? paragraph = null)
    {
        if (_plainStyling is null || _plainStyling.Paragraph != paragraph)
            _plainStyling = UiDisplayStyledTextSource.Plain(source, Text, _after, paragraph);
        return _plainStyling;
    }

    internal UiTextDisplayProjection(string source, IReadOnlyList<UiTextDisplayEdit> edits, UiTextDisplayStyling? styling = null,
        UiTextDisplayParagraphStyling? paragraphStyling = null,
        UiTextLineBreakPresentation lineBreaks = UiTextLineBreakPresentation.Default)
    {
        _lineBreaks = lineBreaks;
        HasIdentityMapping = edits.Count == 0;
        _before = new int[source.Length + 1];
        _after = new int[source.Length + 1];
        var sourceStarts = Ascii.IsValid(source) ? null : SourceElementStarts(source, KeepsCarriageReturns);
        var output = new StringBuilder(source.Length);
        List<Replacement> replacements = [];
        var sourceOffset = 0;
        foreach (var edit in edits)
        {
            if (edit.Start < sourceOffset || edit.Start > source.Length || edit.Length < 0 || edit.Length > source.Length - edit.Start
                || !IsBoundary(edit.Start) || !IsBoundary(edit.Start + edit.Length))
                throw new ArgumentException("Display edits must be ordered, nonoverlapping and preserve source text element boundaries.", nameof(edits));
            if (source.AsSpan(edit.Start, edit.Length).IndexOfAny('\r', '\n') >= 0)
                throw new ArgumentException("Display edits must preserve hard line breaks.", nameof(edits));
            ValidateDisplayText(edit.Text);
            while (sourceOffset < edit.Start)
                AppendSourceCharacter();
            _after[sourceOffset] = output.Length;
            output.Append(edit.Text);
            if (edit.Length == 0)
                _after[sourceOffset] = output.Length;
            else
            {
                var end = sourceOffset + edit.Length;
                if (edit.Text.Length > 0)
                    replacements.Add(new(sourceOffset, end, _after[sourceOffset], output.Length));
                // Full replacement runs remain atomic in display coordinates.
                for (var index = sourceOffset + 1; index < end; index++)
                    _before[index] = _after[index] = _after[sourceOffset];
                sourceOffset = end;
                _before[sourceOffset] = _after[sourceOffset] = output.Length;
            }
        }
        while (sourceOffset < source.Length)
            AppendSourceCharacter();
        var edited = output.ToString();
        Text = PresentLineBreaks(edited);
        PublishedText = KeepsCarriageReturns ? edited : Text;
        _replacements = replacements.ToArray();
        if (styling is not null || paragraphStyling is not null)
            Styling = UiDisplayStyledTextSource.Create(source, Text, _after,
                styling is not null ? styling(PublishedText) : [], paragraphStyling is not null ? paragraphStyling(PublishedText) : []);

        bool IsBoundary(int index) => sourceStarts is null || index == source.Length || Array.BinarySearch(sourceStarts, index) >= 0;
        void AppendSourceCharacter()
        {
            _after[sourceOffset] = output.Length;
            output.Append(source[sourceOffset++]);
            _before[sourceOffset] = _after[sourceOffset] = output.Length;
        }
    }

    // Use one display code unit per source code unit, including both halves of CRLF.
    private static char SingleLineCharacter(char character) => character switch
    {
        '\r' => '\uFEFF',
        '\n' => ' ',
        _ => character
    };

    internal static string FlattenLineBreaks(string text)
        => text.AsSpan().IndexOfAny('\r', '\n') < 0 ? text
            : string.Create(text.Length, text, static (output, source) =>
            {
                for (var i = 0; i < output.Length; i++)
                    output[i] = SingleLineCharacter(source[i]);
            });

    private string PresentLineBreaks(string text) => _lineBreaks switch
    {
        UiTextLineBreakPresentation.SingleLine => FlattenLineBreaks(text),
        UiTextLineBreakPresentation.Multiline => text.Replace('\r', ' '),
        _ => text
    };

    // A text element never spans a line feed, so an edit changes only the elements of the edited lines.
    // Both arrays end with the text length.
    internal static int[] SourceBoundaries(string text, bool separateCrLf, string? previousText, int[] previous)
    {
        if (previousText is null || previous.Length == 0 || previous[^1] != previousText.Length)
            return [.. SourceElementStarts(text, separateCrLf), text.Length];
        var edit = UiTextEditRange.Between(previousText, text);
        var first = text.AsSpan(0, edit.Prefix).LastIndexOf('\n') + 1;
        var feed = text.AsSpan(text.Length - edit.Suffix).IndexOf('\n');
        var last = feed < 0 ? text.Length : text.Length - edit.Suffix + feed + 1;
        var changed = SourceElementStarts(text[first..last], separateCrLf);
        var kept = Array.BinarySearch(previous, first);
        var moved = Array.BinarySearch(previous, last - edit.Delta);
        var result = new int[kept + changed.Length + previous.Length - moved];
        previous.AsSpan(0, kept).CopyTo(result);
        for (var index = 0; index < changed.Length; index++)
            result[kept + index] = changed[index] + first;
        var tail = result.AsSpan(kept + changed.Length);
        previous.AsSpan(moved).CopyTo(tail);
        if (edit.Delta != 0)
            foreach (ref var boundary in tail)
                boundary += edit.Delta;
        return result;
    }

    internal static int[] SourceElementStarts(string text, bool separateCrLf)
    {
        var starts = StringInfo.ParseCombiningCharacters(text);
        if (!separateCrLf || !text.Contains("\r\n", StringComparison.Ordinal))
            return starts;
        var separated = new List<int>(starts.Length);
        foreach (var start in starts)
        {
            separated.Add(start);
            if (text[start] == '\r' && start + 1 < text.Length && text[start + 1] == '\n')
                separated.Add(start + 1);
        }
        return separated.ToArray();
    }

    private UiTextDisplayProjection(string text, string published, UiTextLineBreakPresentation lineBreaks,
        int[] before, int[] after, Replacement[] replacements, UiDisplayStyledTextSource? styling)
    {
        Text = text;
        PublishedText = published;
        _lineBreaks = lineBreaks;
        _before = before;
        _after = after;
        _replacements = replacements;
        Styling = styling;
    }

    internal static UiTextDisplayProjection FromCollapsedOffsets(string text, int[] sourceOffsets) =>
        new(text, text, UiTextLineBreakPresentation.Default, sourceOffsets, sourceOffsets, [], null);

    internal int Display(int source, bool end = false) => (end ? _before : _after)[source];

    internal bool IsCaretBoundary(int source, int display) =>
        display == _before[source] || display == _after[source];

    internal int SnapCaret(int source, int display, PlatformTextLineGeometry? geometry = null, int lineStart = 0)
    {
        var before = _before[source];
        var after = _after[source];
        if (before == after || display <= before)
            return before;
        if (display >= after)
            return after;
        if (geometry is null)
            return display - before < after - display ? before : after;
        var beforeX = geometry.CaretX(Math.Clamp(before - lineStart, 0, geometry.Length));
        var afterX = geometry.CaretX(Math.Clamp(after - lineStart, 0, geometry.Length));
        var x = geometry.CaretX(display - lineStart);
        return MathF.Abs(x - beforeX) < MathF.Abs(x - afterX) ? before : after;
    }

    internal UiTextSelection DeletionAt(int source, int display, bool forward)
    {
        var adjacent = AdjacentDisplayElement(display, forward);
        if (adjacent == display)
            return new(source, source);

        var first = Math.Min(display, adjacent);
        var last = Math.Max(display, adjacent);
        // Keyboard deletion follows the visible characters. Include collapsed source spans
        // at both edges, as well as all the source behind a visible replacement.
        var start = Source(first, rangeEnd: false);
        var earliest = LowerBound(_before, first);
        if (earliest < _before.Length && _before[earliest] == first)
            start = Math.Min(start, earliest);
        var end = Math.Max(Source(last, rangeEnd: true), Source(last));
        return new(start, Math.Max(start, end));
    }

    internal int MoveDisplayCaret(int display, bool forward)
    {
        while (AdjacentDisplayElement(display, forward) is var next && next != display)
        {
            display = next;
            if (IsCaretBoundary(Source(display), display))
                break;
        }
        return display;
    }

    private int AdjacentDisplayElement(int display, bool forward)
    {
        if (display == 0 && !forward || display == Text.Length && forward)
            return display;
        var elements = _displayElements ??= StringInfo.ParseCombiningCharacters(Text);
        var found = Array.BinarySearch(elements, display);
        var next = forward ? found >= 0 ? found + 1 : ~found : (found >= 0 ? found : ~found) - 1;
        return next == elements.Length ? Text.Length : elements[next];
    }

    internal int Source(int display, bool? rangeEnd = null)
    {
        var first = 0;
        var last = _replacements.Length;
        while (first < last)
        {
            var middle = first + (last - first) / 2;
            var span = _replacements[middle];
            if (display < span.DisplayStart)
                last = middle;
            else if (display >= span.DisplayEnd)
                first = middle + 1;
            else
                return display == span.DisplayStart || rangeEnd == false || (rangeEnd is null
                    && display - span.DisplayStart < span.DisplayEnd - display) ? span.SourceStart : span.SourceEnd;
        }
        if (rangeEnd == true)
        {
            var boundary = LowerBound(_after, display);
            if (boundary < _before.Length && _before[boundary] <= display)
                return boundary;
        }
        var low = 0;
        var high = _before.Length;
        while (low < high)
        {
            var middle = low + (high - low) / 2;
            if (_before[middle] <= display)
                low = middle + 1;
            else
                high = middle;
        }
        var preceding = Math.Max(0, low - 1);
        if (low == _before.Length || display <= _after[preceding])
            return preceding;
        return display - _after[preceding] < _before[low] - display ? preceding : low;
    }

    private static int LowerBound(int[] boundaries, int value)
    {
        var low = 0;
        var high = boundaries.Length;
        while (low < high)
        {
            var middle = low + (high - low) / 2;
            if (boundaries[middle] < value)
                low = middle + 1;
            else
                high = middle;
        }
        return low;
    }

    internal UiTextSelection Source(UiTextSelection display)
    {
        if (!display.HasSelection)
        {
            var caret = Source(display.End);
            return new(caret, caret);
        }
        var start = Source(Math.Min(display.Start, display.End), rangeEnd: false);
        var end = Math.Max(start, Source(Math.Max(display.Start, display.End), rangeEnd: true));
        return display.Start < display.End ? new(start, end) : new(end, start);
    }

    private readonly record struct Replacement(int SourceStart, int SourceEnd, int DisplayStart, int DisplayEnd);

    internal UiTextSelection Display(UiTextSelection source)
    {
        if (!source.HasSelection)
        {
            var caret = Display(source.End);
            return new(caret, caret);
        }
        var start = Display(Math.Min(source.Start, source.End));
        var end = Math.Max(start, Display(Math.Max(source.Start, source.End), end: true));
        return source.Start < source.End ? new(start, end) : new(end, start);
    }

    internal static void ValidateDisplayText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (UiAccessibilityTree.ContainsControl(text))
            throw new ArgumentException("A single-line display edit cannot insert control characters.", nameof(text));
        for (var offset = 0; offset < text.Length;)
        {
            if (Rune.DecodeFromUtf16(text.AsSpan(offset), out _, out var consumed) != OperationStatus.Done)
                throw new ArgumentException("Display edits must contain valid UTF-16.", nameof(text));
            offset += consumed;
        }
    }
}

internal sealed class UiTextDisplayFormatter
{
    private readonly UiTextDisplayGrouping? _displayGrouping;
    private readonly UiTextDisplayTransformation? _displayTransformation;
    private readonly UiTextDisplayStyling? _displayStyling;
    private readonly UiTextDisplayParagraphStyling? _paragraphStyling;
    private readonly UiTextLineBreakPresentation _lineBreaks;
    private string? _projectedSource;
    private UiTextDisplayProjection? _displayProjection;
    private (string Source, UiTextDisplayProjection? Projection)? _composition;

    private UiTextDisplayFormatter(UiTextDisplayGrouping? grouping, UiTextDisplayTransformation? transformation,
        UiTextDisplayStyling? styling, UiTextDisplayParagraphStyling? paragraphStyling, UiTextLineBreakPresentation lineBreaks)
    {
        _displayGrouping = grouping;
        _displayTransformation = transformation;
        _displayStyling = styling;
        _paragraphStyling = paragraphStyling;
        _lineBreaks = lineBreaks;
    }

    internal static UiTextDisplayFormatter? Configure(UiTextDisplayFormatter? previous, in UiMultilineInputOptions options)
        => Configure(previous, options.DisplayGrouping, options.DisplayTransformation, options.DisplayStyling,
            options.DisplayParagraphStyling, options.PreserveLineBreaks
                ? UiTextLineBreakPresentation.Multiline : UiTextLineBreakPresentation.Default);

    internal static UiTextDisplayFormatter? Configure(UiTextDisplayFormatter? previous, UiTextDisplayGrouping? grouping,
        UiTextDisplayTransformation? transformation, UiTextDisplayStyling? styling, UiTextDisplayParagraphStyling? paragraphStyling,
        UiTextLineBreakPresentation lineBreaks = UiTextLineBreakPresentation.Default)
        => grouping is null && transformation is null && styling is null && paragraphStyling is null &&
            lineBreaks == UiTextLineBreakPresentation.Default ? null
            : previous is not null && previous._displayGrouping == grouping && previous._displayTransformation == transformation &&
                previous._displayStyling == styling && previous._paragraphStyling == paragraphStyling && previous._lineBreaks == lineBreaks
                ? previous : new(grouping, transformation, styling, paragraphStyling, lineBreaks);

    internal UiTextDisplayProjection? Project(string source)
    {
        if (_projectedSource == source)
            return _displayProjection;
        _displayProjection = CreateProjection(source);
        _projectedSource = source;
        return _displayProjection;
    }

    // Composing text participates in output formatting while the committed projection stays available for editing.
    internal UiTextDisplayProjection? ProjectComposition(string text)
    {
        if (_composition is { } current && current.Source == text)
            return current.Projection;
        var projection = CreateProjection(text);
        _composition = (text, projection);
        return projection;
    }

    internal void ClearComposition() => _composition = null;

    private UiTextDisplayProjection? CreateProjection(string source)
    {
        var edits = _displayGrouping is { } grouping ? grouping.CreateEdits(source)
            : _displayTransformation is { } transform ? transform(source) : [];
        ArgumentNullException.ThrowIfNull(edits);
        var hasLineBreaks = _lineBreaks switch
        {
            UiTextLineBreakPresentation.Multiline => source.Contains('\r'),
            UiTextLineBreakPresentation.SingleLine => source.AsSpan().IndexOfAny('\r', '\n') >= 0,
            _ => false
        };
        return edits.Count > 0 || _displayStyling is not null || _paragraphStyling is not null || hasLineBreaks
            ? new(source, edits, _displayStyling, _paragraphStyling, _lineBreaks) : null;
    }
}

public sealed partial class UiTextEditBuffer
{
    internal UiTextDisplayFormatter? DisplayFormatter { get; set; }
    internal bool PreserveLineBreaks { get; private set; }
    internal bool SeparatesCrLf { get; private set; }

    internal bool ConfigureDisplayTransformation(in UiInputOptions options)
    {
        var previous = DisplayFormatter;
        var previousPreserveLineBreaks = PreserveLineBreaks;
        PreserveLineBreaks = options.PreserveLineBreaks;
        SetCrLfBoundaries(false);
        DisplayFormatter = UiTextDisplayFormatter.Configure(previous, options.DisplayGrouping, options.DisplayTransformation,
            options.DisplayStyling, options.DisplayParagraphStyling, PreserveLineBreaks && !options.ObscuredText
                ? UiTextLineBreakPresentation.SingleLine : UiTextLineBreakPresentation.Default);
        return previousPreserveLineBreaks != PreserveLineBreaks || !ReferenceEquals(previous, DisplayFormatter);
    }

    internal void ConfigureDisplayTransformation(in UiMultilineInputOptions options, UiTextDisplayFormatter? ownerFormatter)
    {
        PreserveLineBreaks = options.PreserveLineBreaks;
        SetCrLfBoundaries(PreserveLineBreaks);
        DisplayFormatter = ownerFormatter ?? UiTextDisplayFormatter.Configure(DisplayFormatter, options);
    }

    private void SetCrLfBoundaries(bool separate)
    {
        if (SeparatesCrLf == separate)
            return;
        SeparatesCrLf = separate;
        InvalidateTextElements();
    }

    internal UiTextDisplayProjection? GetDisplayProjection(string source) => DisplayFormatter?.Project(source);

    internal UiDisplayStyledTextSource? SingleLineStyling(string source) =>
        GetDisplayProjection(source)?.Styling?.AsSingleLineSource();

    internal void PrepareSingleLine(UiImmediateContext ui, string source) =>
        SingleLine.Prepare(ui, VisualText(source, ui), SingleLineStyling(source));
}

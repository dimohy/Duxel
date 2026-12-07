using System.Buffers;
using System.Globalization;
using System.Text;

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

internal sealed class UiTextDisplayProjection
{
    private readonly int[] _before;
    private readonly int[] _after;
    private readonly Replacement[] _replacements;
    private (int Caret, string Text, UiTextDisplayProjection Projection)? _composition;
    internal string Text { get; }

    internal UiTextDisplayProjection(string source, IReadOnlyList<UiTextDisplayEdit> edits)
    {
        _before = new int[source.Length + 1];
        _after = new int[source.Length + 1];
        var sourceStarts = Ascii.IsValid(source) ? null : StringInfo.ParseCombiningCharacters(source);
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
        Text = output.ToString();
        _replacements = replacements.ToArray();

        bool IsBoundary(int index) => sourceStarts is null || index == source.Length || Array.BinarySearch(sourceStarts, index) >= 0;
        void AppendSourceCharacter()
        {
            _after[sourceOffset] = output.Length;
            output.Append(source[sourceOffset++]);
            _before[sourceOffset] = _after[sourceOffset] = output.Length;
        }
    }

    private UiTextDisplayProjection(string text, int[] before, int[] after, Replacement[] replacements)
    {
        Text = text;
        _before = before;
        _after = after;
        _replacements = replacements;
    }

    internal UiTextDisplayProjection WithComposition(int caret, string text)
    {
        if (_composition is { } previous && previous.Caret == caret && previous.Text == text)
            return previous.Projection;
        var displayStart = _after[caret];
        var before = new int[_before.Length + text.Length];
        var after = new int[before.Length];
        _before.AsSpan(0, caret + 1).CopyTo(before);
        _after.AsSpan(0, caret + 1).CopyTo(after);
        for (var offset = 1; offset <= text.Length; offset++)
            before[caret + offset] = after[caret + offset] = displayStart + offset;
        for (var index = caret + 1; index < _before.Length; index++)
        {
            before[index + text.Length] = _before[index] + text.Length;
            after[index + text.Length] = _after[index] + text.Length;
        }
        var replacements = new Replacement[_replacements.Length];
        for (var index = 0; index < replacements.Length; index++)
        {
            var span = _replacements[index];
            replacements[index] = span with
            {
                SourceStart = span.SourceStart >= caret ? span.SourceStart + text.Length : span.SourceStart,
                SourceEnd = span.SourceEnd > caret ? span.SourceEnd + text.Length : span.SourceEnd,
                DisplayStart = span.DisplayStart >= displayStart ? span.DisplayStart + text.Length : span.DisplayStart,
                DisplayEnd = span.DisplayEnd > displayStart ? span.DisplayEnd + text.Length : span.DisplayEnd,
            };
        }
        var projection = new UiTextDisplayProjection(Text.Insert(displayStart, text), before, after, replacements);
        _composition = (caret, text, projection);
        return projection;
    }

    internal void ClearComposition() => _composition = null;

    internal int Display(int source, bool end = false) => (end ? _before : _after)[source];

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
    private string? _projectedSource;
    private UiTextDisplayProjection? _displayProjection;

    internal UiTextDisplayFormatter(UiTextDisplayGrouping? grouping, UiTextDisplayTransformation? transformation)
    {
        _displayGrouping = grouping;
        _displayTransformation = transformation;
    }

    internal static UiTextDisplayFormatter? Configure(UiTextDisplayFormatter? previous, UiTextDisplayGrouping? grouping,
        UiTextDisplayTransformation? transformation)
        => grouping is null && transformation is null ? null
            : previous is not null && previous._displayGrouping == grouping && previous._displayTransformation == transformation
                ? previous : new(grouping, transformation);

    internal UiTextDisplayProjection? Project(string source)
    {
        if (_projectedSource == source)
            return _displayProjection;
        var edits = _displayGrouping is { } grouping ? grouping.CreateEdits(source) : _displayTransformation!(source);
        ArgumentNullException.ThrowIfNull(edits);
        _displayProjection = edits.Count > 0 ? new(source, edits) : null;
        _projectedSource = source;
        return _displayProjection;
    }
}

public sealed partial class UiTextEditBuffer
{
    internal UiTextDisplayFormatter? DisplayFormatter { get; set; }

    internal bool ConfigureDisplayTransformation(in UiInputOptions options)
    {
        var previous = DisplayFormatter;
        DisplayFormatter = UiTextDisplayFormatter.Configure(previous, options.DisplayGrouping, options.DisplayTransformation);
        return !ReferenceEquals(previous, DisplayFormatter);
    }

    internal UiTextDisplayProjection? GetDisplayProjection(string source) => DisplayFormatter?.Project(source);
}

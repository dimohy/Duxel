using System.Globalization;
using System.Reflection;

[assembly: AssemblyMetadata("Duxel.Dsl.Input.Dux.TextDisplayParagraphStyling", "Duxel.Core.UiTextDisplayParagraphStyling")]

namespace Duxel.Core;

/// <summary>Supplies paragraph formatting ranges after display edits, in displayed UTF-16 offsets.</summary>
public delegate IReadOnlyList<UiTextParagraphStyleRange> UiTextDisplayParagraphStyling(string displayedText);

/// <summary>Selects a fixed reading direction or a first-strong rule for an editor paragraph.</summary>
public enum UiTextParagraphDirection { Unspecified, Ltr, Rtl, Content, ContentOrLtr, ContentOrRtl }

/// <summary>A displayed range with its own paragraph formatting.</summary>
public readonly record struct UiTextParagraphStyleRange(int Start, int End, UiTextParagraphStyle Style)
{
    internal static UiTextParagraphStyleRange[] Resolve(string text, IReadOnlyList<UiTextParagraphStyleRange> ranges)
    {
        ArgumentNullException.ThrowIfNull(ranges);
        foreach (var range in ranges)
            range.Style.Validate();
        return Array.ConvertAll(UiParagraphStyleInterval<UiTextParagraphStyle>.Resolve(text,
            ranges.Select(static range => new UiParagraphStyleInterval<UiTextParagraphStyle>(range.Start, range.End, range.Style)).ToArray()),
            static range => new UiTextParagraphStyleRange(range.Start, range.End, range.Style));
    }
}

internal readonly record struct UiParagraphStyleInterval<TStyle>(int Start, int End, TStyle Style) where TStyle : struct
{
    internal static UiParagraphStyleInterval<TStyle>[] Resolve(string text,
        IReadOnlyList<UiParagraphStyleInterval<TStyle>> ranges, Func<TStyle, TStyle, TStyle>? merge = null)
    {
        if (ranges.Count == 0)
            return [];
        var boundaries = StringInfo.ParseCombiningCharacters(text);
        var ordered = ranges.OrderBy(range => range.Start).ThenByDescending(range => range.End);
        var active = new Stack<UiParagraphStyleInterval<TStyle>>();
        var resolved = new List<UiParagraphStyleInterval<TStyle>>();
        var offset = 0;
        foreach (var range in ordered)
        {
            if (range.Start < 0 || range.End < range.Start || range.End > text.Length ||
                !IsBoundary(range.Start) || !IsBoundary(range.End))
                throw new ArgumentException("Paragraph styles must fit the text and preserve text-element boundaries.", nameof(ranges));
            if (range.Start == range.End && text.Length > 0 && merge is null)
                continue;
            while (active.TryPeek(out var ended) && ended.End <= range.Start)
            {
                Emit(ended.End);
                active.Pop();
            }
            if (active.TryPeek(out var outer) && range.End > outer.End)
                throw new ArgumentException("Paragraph styles may be adjacent or nested, but may not partially overlap.", nameof(ranges));
            Emit(range.Start);
            var styled = merge is not null && active.Count > 0 ? range with { Style = merge(range.Style, outer.Style) } : range;
            if (range.Start == range.End && merge is not null)
            {
                if (resolved.Count > 0 && resolved[^1].Start == range.Start && resolved[^1].End == range.End)
                    resolved[^1] = styled with { Style = merge(range.Style, resolved[^1].Style) };
                else
                    resolved.Add(styled);
            }
            else
                active.Push(styled);
        }
        if (text.Length == 0)
            return active.TryPeek(out var empty) ? [empty] : resolved.ToArray();
        while (active.TryPeek(out var range))
        {
            Emit(range.End);
            active.Pop();
        }
        Emit(text.Length);
        return resolved.ToArray();

        bool IsBoundary(int position) => position == text.Length || Array.BinarySearch(boundaries, position) >= 0;
        void Emit(int end)
        {
            if (end <= offset)
                return;
            resolved.Add(new(offset, end, active.TryPeek(out var range) ? range.Style : default));
            offset = end;
        }
    }
}

/// <summary>Paragraph alignment, direction, line height, and indents in text-scaled logical units.</summary>
[UiDslOptions]
public readonly record struct UiTextParagraphStyle(UiParagraphAlignment? Alignment = null, float? LineHeight = null,
    bool? RightToLeft = null, float? FirstLineIndent = null, float? RestLineIndent = null)
{
    /// <summary>Optional placement and trimming rules when <see cref="LineHeight"/> is set.</summary>
    [UiDslOptions] public UiParagraphLineHeightStyle? LineHeightStyle { get; init; }
    /// <summary>Fits the selected fonts' ink bounds at the top and bottom of this paragraph style range.</summary>
    [UiDslOptions] public bool IncludeFontPadding { get => FontPadding == true; init => FontPadding = value; }
    /// <summary>Optional line breaking rules for multiline editors.</summary>
    [UiDslOptions] public UiParagraphWrapping Wrapping { get => LineWrapping.GetValueOrDefault(); init => LineWrapping = value; }
    /// <summary>Direction of each hard paragraph. Content falls back to the primary text locale.</summary>
    [UiDslOptions] public UiTextParagraphDirection TextDirection { get; init; }
    /// <summary>First and continuation indents. Supports logical units and ems.</summary>
    [UiDslOptions] public UiParagraphIndent? Indent { get; init; }

    private bool? FontPadding { get; init; }
    internal UiParagraphWrapping? LineWrapping { get; init; }

    internal UiTextParagraphStyle WithDefaults(UiTextParagraphStyle defaults)
    {
        var ownDirection = RightToLeft.HasValue || TextDirection != UiTextParagraphDirection.Unspecified;
        var inheritedIndent = defaults.Indent ?? new(defaults.FirstLineIndent ?? 0, defaults.RestLineIndent ?? 0);
        var resolvedIndent = Indent ?? new UiParagraphIndent(FirstLineIndent ?? inheritedIndent.First,
            RestLineIndent ?? inheritedIndent.Rest,
            FirstLineIndent.HasValue ? UiParagraphIndentUnit.ScaledLogical : inheritedIndent.FirstUnit,
            RestLineIndent.HasValue ? UiParagraphIndentUnit.ScaledLogical : inheritedIndent.RestUnit);
        return this with
        {
            Alignment = Alignment ?? defaults.Alignment,
            LineHeight = LineHeight ?? defaults.LineHeight,
            RightToLeft = ownDirection ? RightToLeft : defaults.RightToLeft,
            TextDirection = ownDirection ? TextDirection : defaults.TextDirection,
            Indent = resolvedIndent == default(UiParagraphIndent) ? null : resolvedIndent,
            FirstLineIndent = null,
            RestLineIndent = null,
            LineHeightStyle = LineHeightStyle ?? defaults.LineHeightStyle,
            FontPadding = FontPadding ?? defaults.FontPadding,
            LineWrapping = LineWrapping?.WithDefaults(defaults.LineWrapping) ?? defaults.LineWrapping
        };
    }

    internal void Validate()
    {
        if (Alignment is { } alignment && !Enum.IsDefined(alignment) ||
            LineHeight is { } height && (!float.IsFinite(height) || height <= 0) ||
            FirstLineIndent is { } first && !float.IsFinite(first) ||
            RestLineIndent is { } rest && !float.IsFinite(rest) || !Enum.IsDefined(TextDirection))
            throw new ArgumentOutOfRangeException(nameof(UiTextParagraphStyle));
        if (RightToLeft.HasValue && TextDirection != UiTextParagraphDirection.Unspecified)
            throw new ArgumentException("Specify either TextDirection or RightToLeft.", nameof(UiTextParagraphStyle));
        if (Indent.HasValue && (FirstLineIndent.HasValue || RestLineIndent.HasValue))
            throw new ArgumentException("Specify either Indent or the individual indent distances.", nameof(UiTextParagraphStyle));
    }

    internal UiResolvedParagraphIndent ResolveIndent(UiImmediateContext ui) =>
        ui.ResolveParagraphIndent(Indent ?? new(FirstLineIndent ?? 0, RestLineIndent ?? 0,
            UiParagraphIndentUnit.ScaledLogical, UiParagraphIndentUnit.ScaledLogical));

    internal UiItemHorizontalAlign PhysicalAlignment(bool rightToLeft) =>
        UiInlineParagraphOptions.PhysicalAlignment(Alignment ?? UiParagraphAlignment.Start, rightToLeft);
}

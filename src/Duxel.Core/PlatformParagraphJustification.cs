namespace Duxel.Core;

/// <summary>Projects native paragraph geometry through inter-word spacing, in physical visual order.</summary>
internal sealed class PlatformParagraphJustification
{
    private readonly PlatformTextSelectionFragment[] _spaces;
    private readonly float _extraPerSpace;
    private readonly float _offset;

    private PlatformParagraphJustification(PlatformTextSelectionFragment[] spaces, float extraPerSpace, float offset,
        float formattedWidth)
    {
        _spaces = spaces;
        _extraPerSpace = extraPerSpace;
        _offset = offset;
        FormattedWidth = formattedWidth;
    }

    internal float FormattedWidth { get; }
    internal float ExtraAdvance => _spaces.Length * _extraPerSpace;

    internal static PlatformParagraphJustification? Create(ReadOnlySpan<char> text, PlatformTextParagraphLine line,
        float available, bool expand, bool rightToLeft)
    {
        if (!float.IsFinite(available))
            return null;
        var end = text.Length;
        while (end > 0 && IsLineEndSpace(text[end - 1]))
            end--;
        if (end == 0)
            return null;

        var left = float.PositiveInfinity;
        var right = float.NegativeInfinity;
        List<PlatformTextSelectionFragment>? spaces = null;
        var previousSpace = -1;
        foreach (var character in line.Geometry.Characters)
        {
            if (character.Start >= end || character.Width <= 0)
                continue;
            left = MathF.Min(left, character.Left);
            var edge = character.Left + character.Width;
            right = MathF.Max(right, edge);
            if (expand && character.Start != previousSpace && text[character.Start] == ' ')
            {
                (spaces ??= []).Add(new(character.Left, character.Width));
                previousSpace = character.Start;
            }
        }
        if (!float.IsFinite(left))
            return null;
        var formatted = right - left;
        var extra = spaces is { Count: > 0 } ? MathF.Max(0, available - formatted) : 0;
        var offset = rightToLeft ? available - right - extra : -left;
        if (extra == 0 && MathF.Abs(offset) < .001f)
            return null;
        if (extra == 0)
            return new([], 0, offset, formatted);

        // The Android inter-word mode stretches ASCII spaces, excluding trailing line spaces.
        // Keep the physical intervals ordered so each caret or glyph projection costs O(log spaces).
        spaces!.Sort(static (first, second) => (first.Left + first.Width).CompareTo(second.Left + second.Width));
        return new(spaces.ToArray(), extra / spaces.Count, offset, formatted + extra);
    }

    internal float ProjectX(float x)
    {
        var low = 0;
        var high = _spaces.Length;
        while (low < high)
        {
            var middle = low + (high - low) / 2;
            var space = _spaces[middle];
            if (space.Left + space.Width <= x)
                low = middle + 1;
            else
                high = middle;
        }
        var units = (float)low;
        if (low < _spaces.Length)
        {
            var space = _spaces[low];
            units += Math.Clamp((x - space.Left) / space.Width, 0, 1);
        }
        return x + _offset + units * _extraPerSpace;
    }

    internal static bool IsLineEndSpace(char value)
        => value is ' ' or '\t' or '\u1680' or '\u205f' or '\u3000' or >= '\u2000' and <= '\u200a' and not '\u2007';
}

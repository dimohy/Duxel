using System.Buffers;

namespace Duxel.Core;

/// <summary>A source-grapheme fragment in physical line coordinates, in backend font pixels.</summary>
public readonly record struct PlatformTextCharacterGeometry(int Start, int Length, float Left, float Width, uint BidiLevel)
{
    /// <summary>Native pointer transition in physical coordinates; null uses the geometric midpoint.</summary>
    public float? HitBoundaryX
    {
        get; init;
    }

    internal bool AdvancesBackwards { get; init; }
}
public readonly record struct PlatformTextSelectionFragment(float Left, float Width);
public readonly record struct PlatformTextHitTestResult(int Position, float X, bool Trailing);

/// <summary>Optional complete-line geometry for the same explicit fonts and glyph placement used by text rendering.</summary>
public interface IPlatformTextGeometryBackend
{
    PlatformTextLineGeometry CreateLineGeometry(in PlatformTextMeasureRequest request, bool vectorMetrics);
}

/// <summary>Immutable original-UTF16 caret and selection snapshot; no native objects outlive construction.</summary>
public sealed partial class PlatformTextLineGeometry
{
    private readonly float[] _carets;
    private readonly PlatformTextCharacterGeometry[] _characters;
    private readonly int[]? _overlappingClusterEnds;
    private int? PrimaryPointerEnd { get; init; }
    private PlatformTextHitTestResult[]? _primaryCaretStops;
    internal ReadOnlySpan<PlatformTextCharacterGeometry> Characters => _characters;
    internal bool UsesProjectedPointer { get; init; }
    internal bool IsHorizontallyCollapsed { get; init; }
    public int Length => _carets.Length - 1;
    public float Advance
    {
        get;
    }

    public PlatformTextLineGeometry(float advance, ReadOnlySpan<float> carets, ReadOnlySpan<PlatformTextCharacterGeometry> characters)
    {
        if (!float.IsFinite(advance) || advance < 0 || carets.IsEmpty)
            throw new ArgumentException("Line geometry requires finite nonnegative advance and all source boundaries.");
        foreach (var x in carets)
            if (!float.IsFinite(x))
                throw new ArgumentException("Line caret coordinates must be finite.");
        var covered = 0;
        var previousStart = -1;
        var orderedEnds = true;
        foreach (var character in characters)
        {
            if (character.Start < 0 || character.Length <= 0 || character.Start > carets.Length - 1 - character.Length
                || !float.IsFinite(character.Left) || !float.IsFinite(character.Width) || character.Width < 0
                || character.HitBoundaryX is { } hit && (!float.IsFinite(hit) || hit < character.Left || hit > character.Left + character.Width)
                || character.Start < previousStart || character.Start > covered)
                throw new ArgumentException("Line character geometry must cover valid source ranges with finite extents.");
            previousStart = character.Start;
            var end = character.Start + character.Length;
            orderedEnds &= end >= covered;
            covered = Math.Max(covered, end);
        }
        if (covered != carets.Length - 1)
            throw new ArgumentException("Line character geometry must cover the complete original source.");
        Advance = advance;
        _carets = carets.ToArray();
        _characters = characters.ToArray();
        if (!orderedEnds)
        {
            // Some native runs report nested source clusters. Index their maximum ends for the same range lookup.
            _overlappingClusterEnds = new int[_characters.Length];
            covered = 0;
            for (var index = 0; index < _characters.Length; index++)
            {
                var cluster = _characters[index];
                covered = Math.Max(covered, cluster.Start + cluster.Length);
                _overlappingClusterEnds[index] = covered;
            }
        }
    }

    public float CaretX(int sourcePosition) => _carets[sourcePosition];

    internal PlatformTextLineGeometry WithCollapsedTrailingSpaces(int start, bool rightToLeft)
    {
        if (PrimaryPointerEnd.HasValue || start == Length)
            return this;

        float? edge = null;
        foreach (var character in _characters)
        {
            if (character.Start >= start)
                break;
            if (character.Width <= 0)
                continue;
            var outer = rightToLeft ? character.Left : character.Left + character.Width;
            edge = edge is { } current ? (rightToLeft ? MathF.Min(current, outer) : MathF.Max(current, outer)) : outer;
        }
        var trailing = edge ?? _carets[0];
        var positions = _carets.ToArray();
        positions.AsSpan(start).Fill(trailing);
        var characters = _characters.ToArray();
        for (var i = characters.Length - 1; i >= 0 && characters[i].Start >= start; i--)
        {
            characters[i] = characters[i] with
            {
                Left = trailing, Width = 0, BidiLevel = rightToLeft ? 1u : 0u, HitBoundaryX = null
            };
        }
        return new(Advance, positions, characters)
        {
            UsesProjectedPointer = UsesProjectedPointer,
            IsHorizontallyCollapsed = IsHorizontallyCollapsed,
            // The next line owns the offset after wrapped whitespace.
            PrimaryPointerEnd = characters.Length > 0 ? characters[^1].Start : null
        };
    }

    internal PlatformTextLineGeometry WithParagraphPrimaryCarets(bool rightToLeft)
    {
        if (_characters.Length == 0 || UsesProjectedPointer)
            return this;

        var left = float.PositiveInfinity;
        var right = float.NegativeInfinity;
        float[]? carets = null;
        for (var index = 0; index < _characters.Length; index++)
        {
            var current = _characters[index];
            left = MathF.Min(left, current.Left);
            right = MathF.Max(right, current.Left + current.Width);
            if (index == 0)
                continue;

            var previous = _characters[index - 1];
            if (previous.Start + previous.Length != current.Start ||
                previous.BidiLevel == current.BidiLevel)
                continue;
            // The primary edge belongs to the run at the lower embedding level.
            if (previous.BidiLevel < current.BidiLevel)
                Set(current.Start, previous.Left + ((previous.BidiLevel & 1) == 0 ? previous.Width : 0));
            else
                Set(current.Start, current.Left + ((current.BidiLevel & 1) == 0 ? 0 : current.Width));
        }
        Set(0, rightToLeft ? right : left);
        Set(Length, rightToLeft ? left : right);
        return carets is null ? this : new(Advance, carets, _characters)
            { IsHorizontallyCollapsed = IsHorizontallyCollapsed, PrimaryPointerEnd = PrimaryPointerEnd };

        void Set(int offset, float x)
        {
            if ((carets ?? _carets)[offset] != x)
                (carets ??= _carets.ToArray())[offset] = x;
        }
    }

    internal PlatformTextLineGeometry ProjectHorizontal(float scale)
    {
        var magnitude = MathF.Abs(scale);
        var positions = new float[_carets.Length];
        for (var i = 0; i < positions.Length; i++)
            positions[i] = _carets[i] * scale;
        var fragments = new PlatformTextCharacterGeometry[_characters.Length];
        for (var i = 0; i < fragments.Length; i++)
        {
            var fragment = _characters[i];
            var left = (scale < 0 ? fragment.Left + fragment.Width : fragment.Left) * scale;
            var width = fragment.Width * magnitude;
            fragments[i] = fragment with
            {
                Left = left, Width = width,
                BidiLevel = scale < 0 ? fragment.BidiLevel ^ 1u : fragment.BidiLevel,
                AdvancesBackwards = scale < 0,
                HitBoundaryX = fragment.HitBoundaryX is { } hit ? Math.Clamp(hit * scale, left, left + width) : null
            };
        }
        return new(Advance * magnitude, positions, fragments)
            { UsesProjectedPointer = true, IsHorizontallyCollapsed = scale == 0 };
    }

    internal PlatformTextLineGeometry WithDistributedLigatureCarets(string text, int sourceOffset = 0)
    {
        if (UsesProjectedPointer || IsHorizontallyCollapsed)
            return this;
        float[]? carets = null;
        PlatformTextCharacterGeometry[]? fragments = null;
        for (var start = 0; start < _characters.Length;)
        {
            var cluster = _characters[start];
            var rtl = (cluster.BidiLevel & 1) != 0;
            var leading = rtl ? cluster.Left + cluster.Width : cluster.Left;
            var width = cluster.Width;
            var end = start + 1;
            while (end < _characters.Length)
            {
                var candidate = _characters[end];
                var previous = _characters[end - 1];
                var candidateLeading = rtl ? candidate.Left + candidate.Width : candidate.Left;
                if (previous.Start + previous.Length != candidate.Start || candidate.BidiLevel != cluster.BidiLevel
                    || candidateLeading != leading || width > 0 && candidate.Width > 0 && width != candidate.Width
                    || !IsLetter(previous.Start) || !IsLetter(candidate.Start))
                    break;
                width = MathF.Max(width, candidate.Width);
                end++;
            }
            var count = end - start;
            if (count > 1 && width > 0)
            {
                // Native geometry can collapse ligature carets and give the advance to one or more fragments.
                // Divide that same advance between the participating letters without splitting a grapheme.
                carets ??= _carets.ToArray();
                fragments ??= _characters.ToArray();
                var clusterLeft = rtl ? leading - width : leading;
                for (var i = 0; i < count; i++)
                {
                    var index = start + i;
                    var visualIndex = rtl ? count - 1 - i : i;
                    var left = clusterLeft + width * visualIndex / count;
                    var right = clusterLeft + width * (visualIndex + 1) / count;
                    var character = fragments[index];
                    if (i > 0)
                        carets[character.Start] = rtl ? right : left;
                    fragments[index] = character with { Left = left, Width = right - left, HitBoundaryX = null };
                }
            }
            start = end;
        }
        return carets is null ? this : new(Advance, carets, fragments) { PrimaryPointerEnd = PrimaryPointerEnd };

        bool IsLetter(int offset) => System.Text.Rune.TryGetRuneAt(text, sourceOffset + offset, out var rune) && System.Text.Rune.IsLetter(rune);
    }

    internal (float X, bool RightToLeft)? SelectionEdge(int offset, bool trailing)
    {
        var characterIndex = trailing ? offset - 1 : offset;
        var lo = 0;
        var hi = _characters.Length - 1;
        while (lo <= hi)
        {
            var mid = lo + (hi - lo) / 2;
            var character = _characters[mid];
            if (characterIndex < character.Start)
                hi = mid - 1;
            else if (characterIndex >= character.Start + character.Length)
                lo = mid + 1;
            else
            {
                var rtl = (character.BidiLevel & 1) != 0;
                return (character.Left + (trailing != rtl ? character.Width : 0), rtl);
            }
        }
        return null;
    }

    internal PlatformTextLineGeometry ProjectEditedSource(int prefix, int length, bool foldLast)
    {
        var carets = _carets.AsSpan(prefix, length + 1).ToArray();
        if (foldLast)
            carets[^1] = _carets[prefix + length + 1];
        var characters = new List<PlatformTextCharacterGeometry>(_characters.Length);
        foreach (var character in _characters)
        {
            var start = SourceBoundary(character.Start);
            var end = SourceBoundary(character.Start + character.Length);
            if (end > start)
                characters.Add(character with { Start = start, Length = end - start });
        }
        return new(Advance, carets, System.Runtime.InteropServices.CollectionsMarshal.AsSpan(characters))
            { UsesProjectedPointer = UsesProjectedPointer };

        int SourceBoundary(int offset)
        {
            var relative = offset - prefix;
            if (foldLast && relative == length)
                return length - 1;
            return Math.Clamp(relative, 0, length);
        }
    }

    internal PlatformTextLineGeometry ProjectWordSpacing(PlatformParagraphJustification spacing)
    {
        var carets = new float[_carets.Length];
        for (var index = 0; index < carets.Length; index++)
            carets[index] = spacing.ProjectX(_carets[index]);
        var characters = new PlatformTextCharacterGeometry[_characters.Length];
        for (var index = 0; index < characters.Length; index++)
        {
            var source = _characters[index];
            var left = spacing.ProjectX(source.Left);
            var right = spacing.ProjectX(source.Left + source.Width);
            characters[index] = source with { Left = left, Width = MathF.Max(0, right - left),
                HitBoundaryX = source.HitBoundaryX is { } hit ? Math.Clamp(spacing.ProjectX(hit), left, right) : null };
        }
        return new(Advance + spacing.ExtraAdvance, carets, characters) { UsesProjectedPointer = UsesProjectedPointer };
    }

    internal float[] CumulativeAdvances()
    {
        var result = new float[_carets.Length];
        foreach (var cluster in _characters)
            result[cluster.Start + cluster.Length] += cluster.AdvancesBackwards ? -cluster.Width : cluster.Width;
        for (var index = 1; index < result.Length; index++)
            result[index] += result[index - 1];
        return result;
    }
    internal float TrailingCaretX(int sourceEnd)
    {
        if (sourceEnd == 0)
            return _carets[0];
        for (var index = _characters.Length - 1; index >= 0; index--)
        {
            var character = _characters[index];
            if (character.Start < sourceEnd && character.Start + character.Length >= sourceEnd)
                return character.Left + ((character.BidiLevel & 1) == 0 ? character.Width : 0);
        }
        throw new ArgumentOutOfRangeException(nameof(sourceEnd));
    }

    public int HitTest(float x) => HitTestCaret(x).Position;

    internal PlatformTextHitTestResult HitTestPrimaryCaret(float x)
    {
        if (!float.IsFinite(x))
            throw new ArgumentOutOfRangeException(nameof(x));
        if (UsesProjectedPointer)
            return HitTestProjectedCaret(x);

        var stops = _primaryCaretStops ?? LazyInitializer.EnsureInitialized(ref _primaryCaretStops, CreatePrimaryCaretStops);
        var low = 0;
        var high = stops.Length;
        while (low < high)
        {
            var middle = low + (high - low) / 2;
            if (stops[middle].X < x)
                low = middle + 1;
            else
                high = middle;
        }
        if (low == 0)
            return stops[0];
        if (low == stops.Length)
            return stops[^1];

        var left = stops[low - 1];
        var right = stops[low];
        var leftDistance = x - left.X;
        var rightDistance = right.X - x;
        var end = PrimaryPointerEnd ?? Length;
        return leftDistance < rightDistance || (leftDistance == rightDistance &&
            (left.Position == end || (right.Position != end && left.Position < right.Position))) ? left : right;
    }

    private PlatformTextHitTestResult[] CreatePrimaryCaretStops()
    {
        // Hit the same grapheme boundaries used to paint the primary caret, including at bidi run joins.
        var end = PrimaryPointerEnd ?? Length;
        var stops = new PlatformTextHitTestResult[_characters.Length + 1];
        var count = 0;
        var ordered = true;
        foreach (var character in _characters)
        {
            if (character.Start >= end)
                break;
            if (count == 0 || stops[count - 1].Position != character.Start)
                Append(new(character.Start, _carets[character.Start], false));
        }
        Append(new(end, _carets[end], end == Length && end != 0));
        if (!ordered)
            Array.Sort(stops, 0, count, Comparer<PlatformTextHitTestResult>.Create(Compare));
        var unique = 1;
        for (var index = 1; index < count; index++)
            if (stops[index].X != stops[unique - 1].X)
                stops[unique++] = stops[index];
        Array.Resize(ref stops, unique);
        return stops;

        void Append(PlatformTextHitTestResult stop)
        {
            if (count != 0)
                ordered &= Compare(stops[count - 1], stop) <= 0;
            stops[count++] = stop;
        }

        int Compare(PlatformTextHitTestResult left, PlatformTextHitTestResult right)
        {
            var horizontal = left.X.CompareTo(right.X);
            if (horizontal != 0)
                return horizontal;
            // The last source boundary takes precedence at the same physical position.
            return (left.Position == end) != (right.Position == end) ? (right.Position == end).CompareTo(left.Position == end)
                : left.Position.CompareTo(right.Position);
        }
    }

    internal PlatformTextHitTestResult? MoveVisualCaret(float x, bool right)
    {
        if (!float.IsFinite(x))
            throw new ArgumentOutOfRangeException(nameof(x));
        PlatformTextHitTestResult? closest = null;
        foreach (var character in _characters)
        {
            if (character.Width == 0)
                continue;
            var target = character.Left + (right ? character.Width : 0);
            if (right ? target <= x + .0001f : target >= x - .0001f)
                continue;
            if (closest is { } previous && (right ? target >= previous.X : target <= previous.X))
                continue;
            var trailing = right == ((character.BidiLevel & 1) == 0);
            closest = new(character.Start + (trailing ? character.Length : 0), target, trailing);
        }
        return closest;
    }

    public PlatformTextHitTestResult HitTestCaret(float x)
    {
        if (!float.IsFinite(x))
            throw new ArgumentOutOfRangeException(nameof(x));
        if (UsesProjectedPointer)
            return HitTestProjectedCaret(x);
        var closest = new PlatformTextHitTestResult(0, _carets[0], false);
        var distance = float.PositiveInfinity;
        foreach (var character in _characters)
        {
            var left = character.Left;
            var right = left + character.Width;
            var rtl = (character.BidiLevel & 1) != 0;
            var fromLeft = x < (character.HitBoundaryX ?? (left + right) * .5f);
            var position = fromLeft == !rtl ? character.Start : character.Start + character.Length;
            var candidate = x < left ? left - x : x > right ? x - right : 0;
            if (candidate < distance)
            {
                closest = new(position, fromLeft ? left : right, position != character.Start);
                distance = candidate;
            }
        }
        return closest;
    }

    private PlatformTextHitTestResult HitTestProjectedCaret(float x)
    {
        var best = 0;
        var distance = MathF.Abs(x - _carets[0]);
        for (var start = 0; start < _characters.Length;)
        {
            // A geometric reflection changes physical edges but keeps the source bidi run.
            var level = OriginalLevel(_characters[start]);
            var end = start + 1;
            while (end < _characters.Length && OriginalLevel(_characters[end]) == level)
                end++;
            var direction = (level & 1) == 0 ? 1 : -1;
            var low = start;
            var high = end;
            while (high - low > 1)
            {
                var middle = low + (high - low) / 2;
                if ((_carets[_characters[middle].Start] - x) * direction >= 0)
                    high = middle;
                else
                    low = middle;
            }
            if (low == start)
                low++;
            if (low < end)
                Consider(_characters[low].Start);
            if (low + 1 < end)
                Consider(_characters[low + 1].Start);
            Consider(_characters[start].Start);
            start = end;
        }
        if (MathF.Abs(x - _carets[^1]) <= distance)
            best = Length;
        return new(best, _carets[best], best == Length && best != 0);

        static uint OriginalLevel(PlatformTextCharacterGeometry character)
            => character.AdvancesBackwards ? character.BidiLevel ^ 1u : character.BidiLevel;

        void Consider(int position)
        {
            var candidate = MathF.Abs(x - _carets[position]);
            if (candidate < distance)
            {
                distance = candidate;
                best = position;
            }
        }
    }

    public PlatformTextSelectionFragment[] SelectionFragments(int start, int end)
    {
        if (start < 0 || end < start || end > Length)
            throw new ArgumentOutOfRangeException(nameof(start));
        const int LocalCapacity = 64;
        PlatformTextSelectionFragment[]? rented = null;
        Span<PlatformTextSelectionFragment> fragments = stackalloc PlatformTextSelectionFragment[LocalCapacity];
        try
        {
            var length = 0;
            var first = 0;
            var last = _characters.Length;
            while (first < last)
            {
                var middle = first + (last - first) / 2;
                var cluster = _characters[middle];
                var clusterEnd = _overlappingClusterEnds?[middle] ?? cluster.Start + cluster.Length;
                if (clusterEnd <= start)
                    first = middle + 1;
                else
                    last = middle;
            }
            for (var index = first; index < _characters.Length; index++)
            {
                var character = _characters[index];
                if (character.Start >= end)
                    break;
                if (character.Start + character.Length <= start || character.Width <= 0)
                    continue;
                if (length == fragments.Length)
                {
                    var capacity = length + 1;
                    for (var next = index + 1; next < _characters.Length && _characters[next].Start < end; next++)
                        if (_characters[next].Start + _characters[next].Length > start && _characters[next].Width > 0)
                            capacity++;
                    var storage = capacity <= 4096
                        ? rented = ArrayPool<PlatformTextSelectionFragment>.Shared.Rent(capacity)
                        : new PlatformTextSelectionFragment[capacity];
                    fragments.CopyTo(storage);
                    fragments = storage;
                }
                fragments[length++] = new(character.Left, character.Width);
            }
            fragments[..length].Sort(static (a, b) => a.Left.CompareTo(b.Left));
            var count = 0;
            for (var index = 0; index < length; index++)
            {
                var fragment = fragments[index];
                if (count > 0 && fragment.Left <= fragments[count - 1].Left + fragments[count - 1].Width + .0001f)
                {
                    var previous = fragments[count - 1];
                    fragments[count - 1] = previous with
                    {
                        Width = MathF.Max(previous.Width, fragment.Left + fragment.Width - previous.Left)
                    };
                }
                else
                    fragments[count++] = fragment;
            }
            return fragments[..count].ToArray();
        }
        finally
        {
            if (rented is not null)
                ArrayPool<PlatformTextSelectionFragment>.Shared.Return(rented);
        }
    }
}

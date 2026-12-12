using System.Globalization;

namespace Duxel.Core;

internal readonly record struct PlatformParagraphBreak(int End, UiHyphenationEdit Edit, char Marker,
    bool AuthoredLineSeparator = false, bool AllowOverflow = false);

internal static class PlatformParagraphBreakPlan
{
    private readonly record struct Candidate(float EndAdvance, float StartAdvance, UiHyphenationEdit Edit, char Marker,
        bool Emergency = false);

    internal static PlatformParagraphBreak[] RefitEmergencyLines(int[] boundaries, ReadOnlySpan<int> legalBreaks,
        float width, Func<int, int, float> measure, int[]? secondaryBreaks = null)
    {
        var last = boundaries.Length - 1;
        var legal = new List<int>();
        var nextLegal = 0;
        for (var i = 1; i < last && nextLegal < legalBreaks.Length; i++)
        {
            while (nextLegal < legalBreaks.Length && legalBreaks[nextLegal] < boundaries[i])
                nextLegal++;
            if (nextLegal < legalBreaks.Length && legalBreaks[nextLegal] == boundaries[i])
                legal.Add(i);
        }
        legal.Add(last);

        var result = new List<PlatformParagraphBreak>();
        if (secondaryBreaks is not null)
        {
            var start = 0;
            var previous = 0;
            var previousIsSecondary = false;
            foreach (var cut in legal)
            {
                while (start < cut && !Fits(start, cut))
                {
                    // After an earlier break, continue at the current word boundary.
                    // Earlier address cuts that lost to a normal break stay discarded.
                    var end = previous > start ? previous : FindFit(start, cut);
                    Append(start, end);
                    start = Math.Max(start + 1, end);
                    previous = start;
                }
                var isSecondary = Array.BinarySearch(secondaryBreaks, boundaries[cut]) >= 0;
                if (previous == start || previousIsSecondary || !isSecondary)
                {
                    previous = cut;
                    previousIsSecondary = isSecondary;
                }
            }
            if (start < last)
                Append(start, last);
            return result.ToArray();
        }

        for (var start = 0; start < last;)
        {
            var fit = FindFit(start, last);
            if (fit == start)
            {
                // One grapheme is indivisible, even when the viewport cannot show it in full.
                result.Add(new(boundaries[++start], UiHyphenationEdit.None, default, AllowOverflow: true));
                continue;
            }

            var index = legal.BinarySearch(fit);
            if (index < 0)
                index = ~index - 1;
            while (index >= 0 && legal[index] > start)
            {
                var candidate = legal[index--];
                if (candidate == fit || Fits(start, candidate))
                {
                    fit = candidate;
                    break;
                }
            }
            result.Add(new(boundaries[fit], UiHyphenationEdit.None, default));
            start = fit;
        }
        return result.ToArray();

        bool Fits(int start, int end) => measure(boundaries[start], boundaries[end]) <= width + .01f;

        void Append(int start, int end)
            => result.Add(new(boundaries[Math.Max(start + 1, end)], UiHyphenationEdit.None, default, AllowOverflow: end == start));

        int FindFit(int start, int limit)
        {
            var low = start;
            var high = start + 1;
            // Probe a growing prefix of the current row, with no measurement of the unconsumed tail.
            while (Fits(start, high))
            {
                low = high;
                if (high == limit)
                    return high;
                high += Math.Min(high - start, limit - high);
            }
            while (low + 1 < high)
            {
                var mid = low + (high - low) / 2;
                if (Fits(start, mid))
                    low = mid;
                else
                    high = mid;
            }
            return low;
        }
    }

    internal static PlatformParagraphBreak[]? Create(string text, PlatformTextParagraphLayout natural, float firstWidth, float restWidth,
        UiResolvedParagraphIndent indent, UiParagraphBreakStrategy strategy, ReadOnlySpan<UiDiscretionaryBreak> discretionary,
        Func<int, char, float> hyphenAdvance, int[]? breakPositions = null,
        Func<UiDiscretionaryBreak, float>? joinedPrefixAdvance = null, int[]? addressBreaks = null, float fontSize = 0)
    {
        if (natural.Lines.Length != 1)
            return null;
        var graphemes = StringInfo.ParseCombiningCharacters(text);
        var boundaries = graphemes.ToHashSet();
        var candidates = new Dictionary<int, Candidate>
            { [0] = default, [text.Length] = default };
        var eligibleBreaks = breakPositions is null ? natural.BreakPositions.Span : breakPositions.AsSpan();
        foreach (var position in eligibleBreaks)
            if (position > 0 && position < text.Length && boundaries.Contains(position))
                candidates.TryAdd(position, default);
        var advances = natural.Lines.Span[0].Geometry.CumulativeAdvances();
        var simple = strategy == UiParagraphBreakStrategy.Simple;
        var hasHyphens = false;
        var hasRequiredEdits = false;
        HashSet<int>? suppressed = null;
        foreach (var position in graphemes)
        {
            if (position < 2 || text[position - 1] != '\u00ad' ||
                char.IsWhiteSpace(text[position - 2]) || char.IsWhiteSpace(text[position]))
                continue;
            var width = hyphenAdvance(position, '\u2010');
            candidates[position] = width > 0 ? new(width, 0, UiHyphenationEdit.ReplaceEnd, '\u2010') : default;
            hasHyphens = true;
            // If a later word fragment needs emergency wrapping, keep earlier authored breaks in the plan.
            hasRequiredEdits |= width > 0;
        }
        foreach (var candidate in discretionary)
        {
            var position = candidate.Position;
            if (position <= 0 || position >= text.Length || !boundaries.Contains(position))
                continue;
            if (candidate.Edit == UiHyphenationEdit.Suppress)
            {
                (suppressed ??= []).Add(position);
                candidates.Remove(position);
                hasRequiredEdits = true;
                continue;
            }
            if (suppressed?.Contains(position) == true)
                continue;
            var automatic = candidate.Edit == UiHyphenationEdit.InsertEnd;
            if (automatic && (candidates.ContainsKey(position) ||
                simple && advances[candidate.WordEnd] - advances[candidate.WordStart] <= Math.Max(firstWidth, restWidth)))
                continue;
            var startMarker = candidate.Edit == UiHyphenationEdit.InsertStart;
            var width = candidate.Marker == '\0' ? 0 : hyphenAdvance(startMarker ? position + 1 : position, candidate.Marker);
            if (automatic && width <= 0 && candidate.Marker != '\0')
                continue;
            var replacesSource = candidate.Edit is UiHyphenationEdit.ReplaceEnd or UiHyphenationEdit.JoinAcross;
            var removed = replacesSource && width > 0 ? advances[position] - advances[position - 1] : 0;
            var endingAdvance = width - removed;
            if (candidate.Edit == UiHyphenationEdit.JoinAcross && width > 0 && joinedPrefixAdvance is not null)
            {
                // Shaping the joining form and the marker together can change the advance of
                // the final letter. Measure this candidate once before exploring the paths.
                endingAdvance = joinedPrefixAdvance(candidate) - (advances[position] - advances[candidate.WordStart]);
            }
            candidates[position] = width <= 0 ? default :
                new(startMarker ? 0 : endingAdvance, startMarker ? width : 0, candidate.Edit, candidate.Marker);
            hasHyphens = true;
            hasRequiredEdits |= candidate.Edit is UiHyphenationEdit.JoinAcross or UiHyphenationEdit.InsertStart ||
                candidate.Edit == UiHyphenationEdit.ReplaceEnd && text[position - 1] != '\u00ad';
        }
        if (simple && !hasHyphens && !hasRequiredEdits && breakPositions is null)
            return null;
        if (addressBreaks is not null && !simple)
        {
            // Only an unfit interval needs additional cuts. Keep them in the same search
            // so decisions on either side of an overlong fragment can still be optimized.
            var start = 0;
            var fragmentInkEnd = 0;
            var scannedCharacters = 0;
            var grapheme = 1;
            var available = MathF.Min(firstWidth, restWidth);
            foreach (var end in eligibleBreaks)
            {
                if (end <= start || !boundaries.Contains(end))
                    continue;
                AddEmergencyCandidates(end);
            }
            if (start < text.Length)
                AddEmergencyCandidates(text.Length);

            void AddEmergencyCandidates(int end)
            {
                for (; scannedCharacters < end; scannedCharacters++)
                    if (!char.IsWhiteSpace(text[scannedCharacters]))
                        fragmentInkEnd = scannedCharacters + 1;
                var requiresSplit = advances[fragmentInkEnd] - advances[start] > available + .01f;
                for (; grapheme < graphemes.Length && graphemes[grapheme] < end; grapheme++)
                {
                    var position = graphemes[grapheme];
                    var next = grapheme + 1 < graphemes.Length ? graphemes[grapheme + 1] : text.Length;
                    if (requiresSplit && position > start && position < fragmentInkEnd &&
                        advances[next] > advances[position] && suppressed?.Contains(position) != true)
                        candidates.TryAdd(position, new(0, 0, UiHyphenationEdit.None, default, Emergency: true));
                }
                start = end;
            }
        }
        var cuts = candidates.Keys.Order().ToArray();
        var hyphens = cuts.Select(position => candidates[position]).ToArray();
        var maxReduction = MathF.Max(0, -hyphens.Min(candidate => candidate.EndAdvance));
        var final = cuts.Length - 1;
        var ends = new float[cuts.Length];
        int scanned = 0, lastInk = 0;
        for (var i = 1; i <= final; i++)
        {
            for (; scanned < cuts[i]; scanned++)
                if (!char.IsWhiteSpace(text[scanned]))
                    lastInk = scanned + 1;
            ends[i] = advances[lastInk];
        }
        if (addressBreaks is not null && hyphens.Any(candidate => candidate.Emergency))
            return OptimizeWithEmergencyCuts(addressBreaks) ?? AppendEmergencyBreaks();

        // Each cut explores only destinations within one line.
        var lineCounts = new int[cuts.Length];
        for (var from = final - 1; from >= 0; from--)
        {
            var available = from == 0 ? firstWidth : restWidth;
            var minimum = int.MaxValue;
            for (var to = from + 1; to <= final && SpanWidth(from, to) <= available + maxReduction + .01f; to++)
                if (SpanWidth(from, to) + hyphens[to].EndAdvance <= available + .01f)
                    minimum = Math.Min(minimum, lineCounts[to]);
            lineCounts[from] = minimum < int.MaxValue ? minimum + 1 : int.MaxValue;
        }
        if (lineCounts[0] == int.MaxValue)
            return breakPositions is null && !hasRequiredEdits ? null : AppendEmergencyBreaks();

        var balanced = strategy == UiParagraphBreakStrategy.Balanced;
        var ideal = (ends[final] + indent.First + (lineCounts[0] - 1) * indent.Rest) / lineCounts[0];
        var costs = new double[cuts.Length];
        var next = new int[cuts.Length];
        for (var from = final - 1; from >= 0; from--)
        {
            if (lineCounts[from] == int.MaxValue)
                continue;
            var available = from == 0 ? firstWidth : restWidth;
            var leading = from == 0 ? indent.First : indent.Rest;
            var minimum = double.PositiveInfinity;
            for (var to = from + 1; to <= final; to++)
            {
                var width = SpanWidth(from, to);
                if (width > available + maxReduction + .01f)
                    break;
                var marker = hyphens[to].EndAdvance;
                if (lineCounts[to] != lineCounts[from] - 1 || width + marker > available + .01f)
                    continue;
                width += marker;
                var difference = balanced ? width + leading - ideal : to == final ? 0 : available - width;
                var cost = simple ? 0 : costs[to] + (double)difference * difference + 4 * marker * marker;
                if (cost < minimum || simple && cost == minimum)
                {
                    minimum = cost;
                    next[from] = to;
                }
            }
            costs[from] = minimum;
        }
        var plan = new PlatformParagraphBreak[lineCounts[0]];
        var cursor = 0;
        for (var index = 0; index < plan.Length; index++)
        {
            cursor = next[cursor];
            plan[index] = new(cuts[cursor], hyphens[cursor].Edit, hyphens[cursor].Marker);
        }
        return plan;

        float SpanWidth(int start, int end) => MathF.Max(0, ends[end] - advances[cuts[start]]) + hyphens[start].StartAdvance;

        PlatformParagraphBreak[]? OptimizeWithEmergencyCuts(int[] internalAddressCuts)
        {
            // Android ranks forced grapheme cuts well below ordinary break opportunities.
            // Keep the scoring in float, including the tie behavior at that penalty scale.
            const float emergencyPenalty = 1e10f;
            var addressPenalty = .5f * fontSize * firstWidth;
            var linePenalty = 2 * addressPenalty;
            var scores = new float[cuts.Length];
            var penalties = new float[cuts.Length];
            var previous = new int[cuts.Length];
            var orderedStarts = true;
            var orderedEnds = true;
            for (var cut = 1; cut <= final; cut++)
            {
                orderedStarts &= advances[cuts[cut]] - hyphens[cut].StartAdvance >=
                    advances[cuts[cut - 1]] - hyphens[cut - 1].StartAdvance;
                orderedEnds &= ends[cut] >= ends[cut - 1];
            }
            var earliest = 0;
            for (var to = 1; to <= final; to++)
            {
                var mark = hyphens[to].EndAdvance;
                penalties[to] = hyphens[to].Emergency ? emergencyPenalty :
                    Array.BinarySearch(internalAddressCuts, cuts[to]) >= 0 ? addressPenalty : 4 * mark * mark;
                var best = float.PositiveInfinity;
                var minimumWidthScore = 0f;
                var ignoreFinalSlack = to == final && strategy == UiParagraphBreakStrategy.HighQuality;
                for (var from = earliest; from < to; from++)
                {
                    // The first line can have a different width, so its slack cannot bound
                    // the score of a following candidate on the regular line width.
                    if (from == 1)
                        minimumWidthScore = 0;
                    if (scores[from] + minimumWidthScore >= best)
                        continue;
                    var available = from == 0 ? firstWidth : restWidth;
                    var slack = available - (SpanWidth(from, to) + hyphens[to].EndAdvance);
                    if (slack < -.01f)
                    {
                        if (orderedEnds && from == earliest && slack + mark < -maxReduction - .01f)
                            earliest++;
                        continue;
                    }
                    var widthScore = ignoreFinalSlack || slack <= 0 ? 0 : slack * slack;
                    if (orderedStarts)
                        minimumWidthScore = widthScore;
                    var lastLinePenalty = ignoreFinalSlack ? 4 * penalties[from] : 0;
                    var score = scores[from] + widthScore + lastLinePenalty;
                    if (score <= best)
                    {
                        best = score;
                        previous[to] = from;
                    }
                }
                scores[to] = best + penalties[to] + linePenalty;
            }
            if (!float.IsFinite(scores[final]))
                return null;
            var result = new List<PlatformParagraphBreak>();
            for (var cut = final; cut > 0; cut = previous[cut])
                result.Add(new(cuts[cut], hyphens[cut].Edit, hyphens[cut].Marker));
            result.Reverse();
            return result.ToArray();
        }

        PlatformParagraphBreak[] AppendEmergencyBreaks()
        {
            var endAdvances = new float[graphemes.Length + 1];
            int scanned = 0, lastInk = 0;
            for (var cut = 1; cut <= graphemes.Length; cut++)
            {
                for (; scanned < Position(cut); scanned++)
                    if (!char.IsWhiteSpace(text[scanned]))
                        lastInk = scanned + 1;
                endAdvances[cut] = advances[lastInk];
            }
            var result = new List<PlatformParagraphBreak>();
            var initialAdvance = 0f;
            for (var from = 0; from < graphemes.Length;)
            {
                var available = from == 0 ? firstWidth : restWidth;
                var lastFit = from;
                var legal = from;
                Candidate chosen = default;
                for (var to = from + 1; to <= graphemes.Length; to++)
                {
                    var rowWidth = MathF.Max(0, endAdvances[to] - advances[Position(from)]) + initialAdvance;
                    if (rowWidth > available + maxReduction + .01f)
                        break;
                    var position = Position(to);
                    if (suppressed?.Contains(position) == true)
                        continue;
                    var isLegal = candidates.TryGetValue(position, out var marker) && !marker.Emergency;
                    if (rowWidth + marker.EndAdvance > available + .01f)
                        continue;
                    lastFit = to;
                    if (isLegal)
                    {
                        legal = to;
                        chosen = marker;
                    }
                }
                from = legal > from ? legal : Math.Max(from + 1, lastFit);
                result.Add(new(Position(from), chosen.Edit, chosen.Marker));
                initialAdvance = chosen.StartAdvance;
            }
            return result.ToArray();

            int Position(int index) => index == graphemes.Length ? text.Length : graphemes[index];
        }
    }
}

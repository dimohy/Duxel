namespace Duxel.Core;

internal static class PlatformParagraphAddressBreaks
{
    internal static bool MayContainAddress(string text) => text.Contains('@') || text.Contains("://", StringComparison.Ordinal);

    internal static (int[] Positions, int[] InsideAddress)? Adjust(string text, ReadOnlySpan<int> native)
    {
        List<int>? positions = null;
        var inside = new List<int>();
        var boundary = 0;
        for (var start = 0; start < text.Length;)
        {
            if (text[start] is <= ' ' or > '~')
            {
                start++;
                continue;
            }

            var end = start + 1;
            while (end < text.Length && text[end] is > ' ' and <= '~')
                end++;
            var token = text.AsSpan(start, end - start);
            if (token.Contains('@') || token.Contains("://", StringComparison.Ordinal))
            {
                positions ??= new(native.Length);
                while (boundary < native.Length && native[boundary] <= start)
                    positions.Add(native[boundary++]);
                while (boundary < native.Length && native[boundary] < end)
                    boundary++;

                // Keep paired slashes together, and break before an ordinary slash.
                // Address-internal opportunities have lower priority in greedy layout.
                var previousBreak = start;
                for (var cut = start + 1; cut < end; cut++)
                {
                    var previous = text[cut - 1];
                    var next = text[cut];
                    if (previous is ':' or '=' or '&' ||
                        previous == '/' && cut >= previousBreak + 2 && text[cut - 2] == '/' ||
                        previous != '-' && (next is '~' or '.' or ',' or '-' or '_' or '?' or '#' or '%' or '=' or '&' ||
                            next == '/' && previous != '/' && (cut + 1 == end || text[cut + 1] != '/')))
                    {
                        positions.Add(cut);
                        inside.Add(cut);
                        previousBreak = cut;
                    }
                }
            }
            start = end;
        }

        if (positions is null)
            return null;
        foreach (var offset in native[boundary..])
            positions.Add(offset);
        return (positions.ToArray(), inside.ToArray());
    }
}

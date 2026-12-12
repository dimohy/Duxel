using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Overrides text style from Start (inclusive) to End (exclusive), in UTF-16 offsets.
/// Later ranges override earlier ones property by property.</summary>
[UiDslOptions]
public readonly record struct Material3TextStyleRange(int Start, int End, UiTextDefaults Style)
{
    internal static UiInlineTextRun[] Resolve(string text, Material3TextStyleRange[] ranges)
    {
        ArgumentNullException.ThrowIfNull(ranges);
        return UiTextStyleRange.Resolve(text, Array.ConvertAll(ranges, static range => new UiTextStyleRange(range.Start, range.End, range.Style)));
    }
}

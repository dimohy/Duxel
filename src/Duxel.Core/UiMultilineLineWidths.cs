namespace Duxel.Core;

// Unwrapped plain rows only need their widths to find the horizontal scroll range.
// Keep one value per row so an edit measures its own rows, not the whole document.
internal sealed record UiMultilineLineWidths(string Text, UiLayoutMeasurementKey Key, UiFontAtlas Atlas, float[] Widths, float Maximum);

public sealed partial class UiTextEditBuffer
{
    internal UiMultilineLineWidths? LineWidths { get; set; }
}

public sealed partial class UiImmediateContext
{
    private float MeasureMaxLineWidth(UiTextEditBuffer buffer, string text)
    {
        if (!CanRetainControlTextLayout)
        {
            buffer.LineWidths = null;
            return MeasureMaxLineWidth(text);
        }
        var key = LayoutMeasurementKey;
        // PushFont changes the atlas without changing the measurement key.
        var previous = buffer.LineWidths is { } saved && saved.Key == key && ReferenceEquals(saved.Atlas, _fontAtlas) ? saved : null;
        if (previous is not null && string.Equals(previous.Text, text, StringComparison.Ordinal))
            return previous.Maximum;

        var value = text.AsSpan();
        var widths = new float[value.Count('\n') + 1];
        var first = 0;
        var last = widths.Length;
        var start = 0;
        if (previous is not null)
        {
            var old = previous.Text.AsSpan();
            var prefix = value.CommonPrefixLength(old);
            var limit = Math.Min(value.Length, old.Length) - prefix;
            var suffix = 0;
            while (suffix < limit && value[^(suffix + 1)] == old[^(suffix + 1)])
                suffix++;
            // A row is unchanged only when its newline is also in the common range.
            first = value[..prefix].Count('\n');
            var unchanged = value[^suffix..].Count('\n');
            last -= unchanged;
            previous.Widths.AsSpan(0, first).CopyTo(widths);
            previous.Widths.AsSpan(previous.Widths.Length - unchanged).CopyTo(widths.AsSpan(last));
            start = value[..prefix].LastIndexOf('\n') + 1;
        }
        for (var line = first; line < last; line++)
        {
            var length = value[start..].IndexOf('\n');
            if (length < 0)
                length = value.Length - start;
            widths[line] = MeasureTextWidthSpan(value.Slice(start, length));
            start += length + 1;
        }
        var maximum = 0f;
        foreach (var width in widths)
            if (width > maximum)
                maximum = width;
        buffer.LineWidths = new(text, key, _fontAtlas, widths, maximum);
        return maximum;
    }
}

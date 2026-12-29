using System.Globalization;
using System.Text;
using Duxel.Core;

namespace Duxel.Browser;

internal sealed partial class BrowserText
{
    public PlatformTextParagraphLayout CreateParagraph(PlatformTextParagraphRequest request, bool vectorMetrics)
    {
        var text = request.Text;
        var styles = request.Styles.Span;
        var runs = new List<PlatformTextParagraphRun>();
        var lines = new List<PlatformTextParagraphLine>();
        var placements = new List<PlatformTextParagraphObjectPlacement>();
        var carets = new PlatformTextParagraphCaret[text.Length + 1];
        var rtl = request.Direction == PlatformTextParagraphDirection.RightToLeft;
        var widths = new double[text.Length];
        var metrics = new PlatformFontMetrics[styles.Length];
        for (int i = 0; i < styles.Length; ++i)
        {
            var style = styles[i];
            TryGetFontMetrics(style.FontPath, style.FontSize, out metrics[i]);
            Advances(style.FontPath, style.FontSize, text.Substring(style.Start, style.Length), style.LetterSpacing, rtl,
                request.UseHintedAdvances)
                .CopyTo(widths, style.Start);
        }
        var objects = new Dictionary<int, PlatformTextParagraphObject>();
        foreach (var item in request.Objects.Span)
        {
            widths[item.Start] = item.Width;
            objects.Add(item.Start, item);
        }

        float y = 0, maxWidth = 0;
        var start = 0;
        while (true)
        {
            int end = start, opportunity = start;
            double advance = 0;
            while (end < text.Length && text[end] is not ('\r' or '\n'))
            {
                int next = end + StringInfo.GetNextTextElementLength(text.AsSpan(end));
                for (int i = end; i < next; ++i) advance += widths[i];
                if (end > start && request.Width > 0 && advance > request.Width + .001)
                {
                    if (opportunity > start) end = opportunity;
                    break;
                }
                if (char.IsWhiteSpace(text[end]) || text[end] is '-' or '/' or >= '\u2e80')
                    opportunity = next;
                end = next;
            }
            int newline = end < text.Length && text[end] is '\r' or '\n'
                ? (text[end] == '\r' && end + 1 < text.Length && text[end + 1] == '\n' ? 2 : 1) : 0;
            var str = text[start..end];
            var geometry = Geometry(str, widths.AsSpan(start, end - start), rtl);
            var cursor = rtl ? geometry.Advance : 0;
            int first = start == text.Length ? styles.Length - 1 : request.StyleIndexAt(start);
            float ascent = metrics[first].Ascent, descent = metrics[first].Descent;
            for (int i = start; i < end; ++i)
            {
                var m = metrics[request.StyleIndexAt(i)];
                ascent = Math.Max(ascent, m.Ascent);
                descent = Math.Max(descent, m.Descent);
                if (objects.TryGetValue(i, out var item))
                {
                    ascent = Math.Max(ascent, item.Baseline);
                    descent = Math.Max(descent, item.Height - item.Baseline);
                }
            }

            var baseline = y + ascent;
            for (int i = start; i < end;)
            {
                carets[i] = new(cursor, y);
                if (objects.TryGetValue(i, out var item))
                {
                    placements.Add(new(i, new(cursor - (rtl ? item.Width : 0), baseline - item.Baseline, item.Width, item.Height), rtl));
                    cursor += rtl ? -item.Width : item.Width;
                    i++;
                    continue;
                }
                var styleIndex = request.StyleIndexAt(i);
                var style = styles[styleIndex];
                var runOrigin = new UiVector2(cursor, baseline);
                var glyphs = new List<PlatformTextParagraphGlyph>();
                var stop = Math.Min(end, style.Start + style.Length);
                while (i < stop && !objects.ContainsKey(i))
                {
                    var rune = Rune.TryGetRuneAt(text, i, out var value) ? value : Rune.ReplacementChar;
                    float width = 0;
                    for (int k = 0; k < rune.Utf16SequenceLength; ++k)
                    {
                        carets[i + k] = new(cursor, y);
                        width += (float)widths[i + k];
                    }
                    glyphs.Add(new((uint)rune.Value, i, width, 0, 0, cursor, baseline));
                    cursor += rtl ? -width : width;
                    i += rune.Utf16SequenceLength;
                }
                runs.Add(new(styleIndex, style.FontPath, style.FontSize, rtl ? 1u : 0, runOrigin, glyphs.ToArray()));
            }
            for (int i = end; i <= end + newline; ++i) carets[i] = new(cursor, y);
            float trimmed = geometry.Advance;
            for (int i = end - 1; i >= start && char.IsWhiteSpace(text[i]); --i) trimmed -= (float)widths[i];
            lines.Add(new(start, end - start, newline, y, ascent + descent, ascent, geometry)
                { WidthWithoutTrailingWhitespace = Math.Max(0, trimmed) });
            y += ascent + descent;
            maxWidth = Math.Max(maxWidth, geometry.Advance);
            if (end == text.Length) break;
            start = end + newline;
        }
        return new(runs.ToArray(), lines.ToArray(), carets, maxWidth, y, placements.ToArray());
    }
}

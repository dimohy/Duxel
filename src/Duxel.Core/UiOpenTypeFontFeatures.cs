using System.Globalization;
using System.Text;

namespace Duxel.Core;

internal readonly record struct UiOpenTypeFontFeature(uint Tag, uint Value);

internal static class UiOpenTypeFontFeatures
{
    // Compose accepts the CSS font-feature-settings syntax. Both native backends
    // consume the same tags and values so ranged shaping has the same input.
    internal static UiOpenTypeFontFeature[] Parse(string? settings)
    {
        var text = settings.AsSpan().Trim();
        if (text.IsEmpty || text.Equals("normal", StringComparison.OrdinalIgnoreCase))
            return [];

        var features = new Dictionary<uint, uint>();
        Span<char> tag = stackalloc char[4];
        while (!text.IsEmpty)
        {
            if (text[0] is not ('\'' or '"'))
                throw InvalidSettings();
            var quote = text[0];
            text = text[1..];
            var length = 0;
            while (!text.IsEmpty && text[0] != quote)
            {
                var character = ReadTagCharacter(ref text);
                if (length == 4 || character is < ' ' or > '~')
                    throw InvalidSettings();
                tag[length++] = (char)character;
            }
            if (length != 4 || text.IsEmpty)
                throw InvalidSettings();
            var key = (uint)(tag[0] | tag[1] << 8 | tag[2] << 16 | tag[3] << 24);
            text = text[1..].TrimStart();
            var comma = text.IndexOf(',');
            var value = (comma < 0 ? text : text[..comma]).TrimEnd();
            features[key] = value.IsEmpty || value.Equals("on", StringComparison.OrdinalIgnoreCase) ? 1
                : value.Equals("off", StringComparison.OrdinalIgnoreCase) ? 0
                : uint.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var parsed)
                    ? parsed : throw InvalidSettings();
            if (comma < 0)
                break;
            text = text[(comma + 1)..].TrimStart();
            if (text.IsEmpty)
                throw InvalidSettings();
        }

        return features.Select(pair => new UiOpenTypeFontFeature(pair.Key, pair.Value)).ToArray();
    }

    internal static string PangoSettings(ReadOnlySpan<UiOpenTypeFontFeature> features)
    {
        var normalized = new StringBuilder();
        foreach (var feature in features)
        {
            if (normalized.Length != 0)
                normalized.Append(',');
            for (var shift = 0; shift < 32; shift += 8)
                normalized.Append((char)((feature.Tag >> shift) & 0xff));
            normalized.Append('=').Append(feature.Value.ToString(CultureInfo.InvariantCulture));
        }
        return normalized.ToString();
    }

    private static int ReadTagCharacter(ref ReadOnlySpan<char> text)
    {
        var character = text[0];
        text = text[1..];
        if (character != '\\')
            return character;
        if (text.IsEmpty || text[0] is '\r' or '\n' or '\f')
            throw InvalidSettings();
        var digits = 0;
        var value = 0;
        while (digits < 6 && digits < text.Length && Uri.IsHexDigit(text[digits]))
            value = (value << 4) + Uri.FromHex(text[digits++]);
        if (digits == 0)
        {
            character = text[0];
            text = text[1..];
            return character;
        }
        text = text[digits..];
        if (!text.IsEmpty && text[0] is ' ' or '\t' or '\r' or '\n' or '\f')
            text = text[(text[0] == '\r' && text.Length > 1 && text[1] == '\n' ? 2 : 1)..];
        return value;
    }

    private static ArgumentException InvalidSettings()
        => new("OpenType feature settings require quoted four-character tags with optional on, off, or unsigned integer values.");
}

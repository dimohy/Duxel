using System.Text;

namespace Duxel.Core;

/// <summary>Unicode compatibility normalization for search text across desktop and browser hosts.</summary>
public static class UiTextNormalization
{
    /// <summary>Returns NFKC, or NFKD when the caller needs to inspect combining marks.</summary>
    public static string Compatibility(string text, bool decompose = false)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (Ascii.IsValid(text))
            return text;

        // .NET's browser globalization provider only supports the canonical forms C and D.
        if (OperatingSystem.IsBrowser())
        {
            var unicode = IcuUnicode.Browser ??
                throw new PlatformNotSupportedException("Initialize the Duxel browser host before normalizing text.");
            return unicode.NormalizeCompatibility(text, decompose);
        }

        return text.Normalize(decompose ? NormalizationForm.FormKD : NormalizationForm.FormKC);
    }
}

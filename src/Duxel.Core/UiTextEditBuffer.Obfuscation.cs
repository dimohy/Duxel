using System.Globalization;

namespace Duxel.Core;

public sealed partial class UiTextEditBuffer
{
    private const double RevealSeconds = 1.5;
    private bool _isSecure;
    private bool _androidLastTypedReveal;
    private UiTextObfuscationMode _obfuscationMode = UiTextObfuscationMode.Visible;
    private char _obfuscationCharacter = '\u2022';
    private string _compositionMask = string.Empty;
    private SecureDisplay? _secureDisplay;
    private (UiLayoutMeasurementKey Key, bool Supported)? _revealGlyphs;
    private GlyphProjection? _glyphProjection;
    private int _revealStart, _revealLength;
    internal double RevealDeadline { get; private set; }
    internal int RevealEnd => _revealStart + _revealLength;
    internal bool UsesMaskedGeometry => _obfuscationMode != UiTextObfuscationMode.Visible;
    internal string MaskText(ReadOnlySpan<char> text) => new(_obfuscationCharacter, MaskCount(text));
    internal bool HasDisplaySubstitutions => _glyphProjection is { } projection
        && !ReferenceEquals(projection.Value.Source, projection.Value.Text);

    internal static bool IsObfuscationCharacter(char character) => !char.IsWhiteSpace(character)
        && char.GetUnicodeCategory(character) is not (UnicodeCategory.Control or UnicodeCategory.Format
            or UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark
            or UnicodeCategory.Surrogate or UnicodeCategory.OtherNotAssigned);

    internal void ConfigureObfuscation(in UiInputOptions options)
    {
        var mode = !options.ObscuredText || options.ShowSecureText?.Value == true
            ? UiTextObfuscationMode.Visible
            : options.ObfuscationMode == UiTextObfuscationMode.System ? UiTextObfuscationMode.Hidden : options.ObfuscationMode;
        var character = options.ObfuscationCharacter ?? '\u2022';
        if (_obfuscationMode != mode || _obfuscationCharacter != character || _isSecure != options.ObscuredText ||
            _androidLastTypedReveal != options.AndroidLastTypedReveal)
            HideTypedElement();
        if (_obfuscationCharacter != character)
        {
            _obfuscationCharacter = character;
            _compositionMask = string.Empty;
        }
        _obfuscationMode = mode;
        _isSecure = options.ObscuredText;
        _androidLastTypedReveal = options.AndroidLastTypedReveal;
    }

    internal bool CanRevealInsertion(bool clipboard) =>
        _obfuscationMode == UiTextObfuscationMode.RevealLastTyped && (!clipboard || _androidLastTypedReveal);

    internal void RevealTypedElement(string text, int start, int end, double time, string? original, int replacedEnd)
    {
        if (_obfuscationMode != UiTextObfuscationMode.RevealLastTyped || end <= start)
            return;
        var length = end - start;
        var inserted = text.AsSpan(start, length);
        // AndroidX qualifies one UTF-16 unit and indexes the reveal by code point.
        // Keep the editor masked when those indices diverge before the insertion.
        if (_androidLastTypedReveal && (length != 1 || text.AsSpan(0, start).IndexOfAnyInRange('\ud800', '\udbff') >= 0))
            return;
        if (StringInfo.GetNextTextElementLength(inserted) != length || SnapTextElement(start) != start
            || SnapTextElement(end, forward: true) != end)
            return;
        if (original is not null && (!text.AsSpan(0, start).SequenceEqual(original.AsSpan(0, start))
            || !text.AsSpan(end).SequenceEqual(original.AsSpan(replacedEnd))))
            return;
        _revealStart = start;
        _revealLength = length;
        _secureDisplay = null;
        _revealGlyphs = null;
        RevealDeadline = time + RevealSeconds;
    }

    internal void HideTypedElement()
    {
        _secureDisplay = null;
        _revealGlyphs = null;
        _glyphProjection?.Clear();
        _revealStart = _revealLength = 0;
        RevealDeadline = 0;
    }

    internal string VisualText(string text, UiImmediateContext ui)
    {
        if (GetDisplayProjection(text) is { } projection)
            return projection.Text;
        var display = UsesMaskedGeometry
            ? GetSecureDisplay(text, _revealLength > 0 && CanDrawReveal(text, ui)).Text
            : VisualText(text);
        return ProjectSupportedGlyphs(ui, display, composition: false);
    }

    internal string VisualText(string text) => UsesMaskedGeometry ? GetSecureDisplay(text, _revealLength > 0).Text
        : PreserveLineBreaks ? UiTextDisplayProjection.FlattenLineBreaks(text) : text;

    internal UiTextDisplayProjection? SingleLineProjection(string text, UiImmediateContext ui) => UsesMaskedGeometry
        ? GetSecureDisplay(text, _revealLength > 0 && CanDrawReveal(text, ui)).Projection
        : GetDisplayProjection(text);

    private SecureDisplay GetSecureDisplay(string text, bool reveal)
    {
        if (_secureDisplay is { } cached && cached.Source == text && cached.Reveal == reveal)
            return cached;

        var start = reveal ? _revealStart : 0;
        var length = reveal ? _revealLength : 0;
        var size = MaskCount(text.AsSpan(0, start)) + length + MaskCount(text.AsSpan(start + length));
        var offsets = size == text.Length ? null : new int[text.Length + 1];
        if (offsets is null && !reveal)
            return _secureDisplay = new(text, false, new string(_obfuscationCharacter, size), null);
        var masked = string.Create(size, (text, start, length, offsets, Mask: _obfuscationCharacter), static (target, state) =>
        {
            var boundary = 0;
            for (var source = 0; source < state.text.Length; source++)
            {
                if (state.offsets is not null)
                    state.offsets[source] = boundary;
                if (source >= state.start && source < state.start + state.length)
                    target[boundary++] = state.text[source];
                else
                {
                    if (char.IsSurrogatePair(state.text, source))
                    {
                        source++;
                        if (state.offsets is not null)
                            state.offsets[source] = boundary;
                    }
                    target[boundary++] = state.Mask;
                }
            }
            if (state.offsets is not null)
                state.offsets[^1] = boundary;
        });
        return _secureDisplay = new(text, reveal, masked,
            offsets is null ? null : UiTextDisplayProjection.FromCollapsedOffsets(masked, offsets));
    }

    private bool CanDrawReveal(string text, UiImmediateContext ui)
    {
        var key = ui.LayoutMeasurementKey;
        if (_revealGlyphs is not { } entry || entry.Key != key)
        {
            var revealed = text.Substring(_revealStart, _revealLength);
            var supported = !ui.TryGetInputGlyphCoverage(revealed, out var backend, out var request)
                || backend.MaskMissingGlyphs(request, _obfuscationCharacter) == revealed;
            _revealGlyphs = entry = (key, supported);
        }
        return entry.Supported;
    }

    private static int MaskCount(ReadOnlySpan<char> text)
    {
        var count = text.Length;
        for (var start = 0; start < text.Length - 1; start++)
        {
            if (!char.IsSurrogatePair(text[start], text[start + 1]))
                continue;
            count--;
            start++;
        }
        return count;
    }

    internal string? VisualComposition(string? text)
    {
        if (!UsesMaskedGeometry || string.IsNullOrEmpty(text))
            return PreserveLineBreaks && text is not null ? UiTextDisplayProjection.FlattenLineBreaks(text) : text;
        var length = MaskCount(text);
        if (_compositionMask.Length != length)
            _compositionMask = new string(_obfuscationCharacter, length);
        return _compositionMask;
    }

    internal int VisualCompositionCaret(UiImeComposition composition)
    {
        var offset = UiCompositionTextMap.CaretOffset(composition);
        return UsesMaskedGeometry ? MaskCount(composition.Text.AsSpan(0, offset)) : offset;
    }

    internal string? VisualComposition(string? text, UiImmediateContext ui)
    {
        var display = VisualComposition(text);
        if (string.IsNullOrEmpty(display))
        {
            if (_glyphProjection is not null)
                _glyphProjection.Composition = default;
            return display;
        }
        return ProjectSupportedGlyphs(ui, display, composition: true);
    }

    private string ProjectSupportedGlyphs(UiImmediateContext ui, string display, bool composition)
    {
        if (!_isSecure || display.Length == 0 || !ui.TryGetInputGlyphCoverage(display, out var backend, out var request))
        {
            _glyphProjection?.Clear();
            return display;
        }
        var projection = _glyphProjection ??= new();
        ref var entry = ref (composition ? ref projection.Composition : ref projection.Value);
        var key = ui.LayoutMeasurementKey;
        if (entry.Source == display && entry.Key == key)
            return entry.Text!;
        var projected = backend.MaskMissingGlyphs(request, _obfuscationCharacter);
        entry = new(display, projected, key);
        return projected;
    }

    private sealed class GlyphProjection
    {
        internal Entry Value;
        internal Entry Composition;
        internal void Clear() => Value = Composition = default;
    }

    private readonly record struct Entry(string? Source, string? Text, UiLayoutMeasurementKey Key);
    private sealed record SecureDisplay(string Source, bool Reveal, string Text, UiTextDisplayProjection? Projection);
}

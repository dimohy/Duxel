using System.Globalization;

namespace Duxel.Core;

public sealed partial class UiTextEditBuffer
{
    private const double RevealSeconds = 1.5;
    private bool _isSecure;
    private UiTextObfuscationMode _obfuscationMode = UiTextObfuscationMode.Visible;
    private char _obfuscationCharacter = '\u2022';
    private string _mask = string.Empty;
    private string _compositionMask = string.Empty;
    private string? _revealedText;
    private GlyphProjection? _glyphProjection;
    private int _revealStart, _revealLength;
    internal double RevealDeadline { get; private set; }
    internal int RevealEnd => _revealStart + _revealLength;
    internal bool UsesMaskedGeometry => _obfuscationMode != UiTextObfuscationMode.Visible;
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
        if (_obfuscationMode != mode || _obfuscationCharacter != character || _isSecure != options.ObscuredText)
            HideTypedElement();
        if (_obfuscationCharacter != character)
        {
            _obfuscationCharacter = character;
            _mask = _compositionMask = string.Empty;
        }
        _obfuscationMode = mode;
        _isSecure = options.ObscuredText;
    }

    internal void RevealTypedElement(string text, int start, int end, double time, string? original = null)
    {
        if (_obfuscationMode != UiTextObfuscationMode.RevealLastTyped || end <= start)
            return;
        var length = end - start;
        var inserted = text.AsSpan(start, length);
        if (StringInfo.GetNextTextElementLength(inserted) != length || SnapTextElement(start) != start
            || SnapTextElement(end, forward: true) != end)
            return;
        if (original is not null && (!text.AsSpan(0, start).SequenceEqual(original.AsSpan(0, start))
            || !text.AsSpan(end).SequenceEqual(original.AsSpan(start))))
            return;
        _revealStart = start;
        _revealLength = length;
        RevealDeadline = time + RevealSeconds;
    }

    internal void HideTypedElement()
    {
        _revealedText = null;
        _glyphProjection?.Clear();
        _revealStart = _revealLength = 0;
        RevealDeadline = 0;
    }

    internal string VisualText(string text, UiImmediateContext ui) =>
        GetDisplayProjection(text)?.Text ?? ProjectSupportedGlyphs(ui, VisualText(text), composition: false);

    internal string VisualText(string text)
    {
        if (!UsesMaskedGeometry)
            return text;
        if (_revealLength > 0)
        {
            return _revealedText ??= string.Create(text.Length, (text, _obfuscationCharacter, _revealStart, _revealLength),
                static (target, state) =>
                {
                    target.Fill(state._obfuscationCharacter);
                    state.text.AsSpan(state._revealStart, state._revealLength).CopyTo(target[state._revealStart..]);
                });
        }
        if (_mask.Length != text.Length)
            _mask = new string(_obfuscationCharacter, text.Length);
        return _mask;
    }

    internal string? VisualComposition(string? text)
    {
        if (!UsesMaskedGeometry || string.IsNullOrEmpty(text))
            return text;
        if (_compositionMask.Length != text.Length)
            _compositionMask = new string(_obfuscationCharacter, text.Length);
        return _compositionMask;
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
}

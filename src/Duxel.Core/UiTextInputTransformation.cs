using System.Buffers;
using System.Globalization;
using System.Text;

namespace Duxel.Core;

public enum UiTextInputCase { Preserve, Uppercase, Lowercase }
public enum UiTextInputCharacters { Any, LettersAndDigits, Digits }

/// <summary>Validates or normalizes user edits before they reach the bound value.</summary>
[UiDslOptions]
public sealed record UiTextInputRules(UiTextInputCharacters Characters = UiTextInputCharacters.Any,
    UiTextInputCase LetterCase = UiTextInputCase.Preserve)
{
    internal bool ValidateBeforeNormalization { get; init; }

    internal void Validate()
    {
        if (!Enum.IsDefined(Characters) || !Enum.IsDefined(LetterCase))
            throw new ArgumentOutOfRangeException(nameof(UiTextInputRules));
    }

    internal bool TryApply(ref string replacement)
    {
        if (Characters != UiTextInputCharacters.Any)
        {
            foreach (var rune in replacement.EnumerateRunes())
                if (!(Characters == UiTextInputCharacters.Digits ? Rune.IsDigit(rune) : Rune.IsLetterOrDigit(rune)))
                    return false;
        }
        replacement = LetterCase switch
        {
            UiTextInputCase.Uppercase => replacement.ToUpperInvariant(),
            UiTextInputCase.Lowercase => replacement.ToLowerInvariant(),
            _ => replacement,
        };
        return true;
    }
}

/// <summary>The original edit and its proposed value and UTF-16 selection.</summary>
public readonly record struct UiTextInputChange(string OriginalText, UiTextSelection OriginalSelection,
    UiTextSelection ReplacedRange, string Replacement, string ProposedText, UiTextSelection ProposedSelection);

/// <summary>The value and UTF-16 selection to commit after an accepted user edit.</summary>
public readonly record struct UiTextInputResult(string Text, UiTextSelection Selection);

/// <summary>Accepts, replaces, or rejects a proposed user edit. Return null to reject it.</summary>
public delegate UiTextInputResult? UiTextInputTransformation(in UiTextInputChange edit);

public sealed partial class UiTextEditBuffer
{
    private UiTextInputRules? _inputRules;
    private UiTextInputTransformation? _inputTransformation;
    private int _inputMaxLength;
    private bool _multilineInput;
    internal bool HasInputTransformation => _inputRules is not null || _inputTransformation is not null;
    internal bool ValidatesUnnormalizedInput =>
        _inputRules is { Characters: not UiTextInputCharacters.Any, ValidateBeforeNormalization: true };

    internal void ConfigureInputTransformation(UiTextInputRules? rules, UiTextInputTransformation? transformation,
        int maxLength, bool multiline = false)
    {
        _inputRules = rules;
        _inputTransformation = transformation;
        _inputMaxLength = maxLength;
        _multilineInput = multiline;
    }

    internal UiTextInputResult? TransformInput(string text, UiTextSelection selection, int start, int end, string replacement)
    {
        if (_inputRules is { } rules && !rules.TryApply(ref replacement))
            return null;
        if (_inputTransformation is null && replacement.Length > _inputMaxLength - (text.Length - (end - start)))
            return null;
        var proposed = string.Concat(text.AsSpan(0, start), replacement, text.AsSpan(end));
        var caret = SnapForward(proposed, start + replacement.Length, SeparatesCrLf);
        var proposedSelection = new UiTextSelection(caret, caret);
        if (_inputTransformation is { } transform)
        {
            var change = new UiTextInputChange(text, selection, new(start, end), replacement, proposed, proposedSelection);
            if (transform(change) is not { } result)
                return null;
            if (result.Text is null || !PreserveLineBreaks && result.Text.Contains('\r') ||
                UiAccessibilityTree.ContainsControl(result.Text, _multilineInput || PreserveLineBreaks))
                throw new InvalidOperationException("The input transformation returned text that this editor cannot store.");
            if ((uint)result.Selection.Start > (uint)result.Text.Length || (uint)result.Selection.End > (uint)result.Text.Length)
                throw new InvalidOperationException("The input transformation returned an out-of-range selection.");
            proposed = result.Text;
            proposedSelection = result.Selection;
            ValidateSelection(proposed, proposedSelection, SeparatesCrLf);
        }
        if (proposed.Length > _inputMaxLength)
            return null;
        return new(proposed, proposedSelection);
    }

    private static int SnapForward(string text, int position, bool separateCrLf)
    {
        if (position == 0 || position == text.Length || Ascii.IsValid(text))
            return position;
        var offset = 0;
        while (offset < position)
            offset += separateCrLf && text[offset] == '\r' ? 1 : StringInfo.GetNextTextElementLength(text.AsSpan(offset));
        return offset;
    }

    private static void ValidateSelection(string text, UiTextSelection selection, bool separateCrLf)
    {
        if (Ascii.IsValid(text))
            return;
        for (var offset = 0; offset < text.Length;)
        {
            if (Rune.DecodeFromUtf16(text.AsSpan(offset), out _, out var consumed) != OperationStatus.Done)
                throw new InvalidOperationException("The input transformation returned malformed UTF-16.");
            offset += consumed;
        }
        if (SnapForward(text, selection.Start, separateCrLf) != selection.Start ||
            SnapForward(text, selection.End, separateCrLf) != selection.End)
            throw new InvalidOperationException("The input transformation selection must follow text element boundaries.");
    }
}

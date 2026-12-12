using System.Buffers;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace Duxel.Platform.Windows;

internal readonly record struct DirectWriteBidiText(string Text, int[] Offsets, int[] SourcePositions);

internal static unsafe class DirectWriteBidiIsolates
{
    private const char Lri = '\u2066', Rli = '\u2067', Fsi = '\u2068', Pdi = '\u2069';
    private const char Lre = '\u202a', Rle = '\u202b', Pdf = '\u202c';
    private static readonly SearchValues<char> IsolateStarts = SearchValues.Create("\u2066\u2067\u2068");
    private static readonly Lazy<UnicodeBidi?> SystemBidi = new(UnicodeBidi.Load);

    internal static byte[]? ResolveLevels(string source, bool rightToLeft) =>
        SystemBidi.Value?.Levels(source, rightToLeft);

    internal static bool IsNumericSeparator(char character) =>
        SystemBidi.Value is { } bidi && bidi.Direction(character) is 3 or 6; // ES or CS

    internal static DirectWriteBidiText? Prepare(string source, bool rightToLeft)
    {
        var hasIsolates = source.AsSpan().ContainsAny(IsolateStarts);
        if ((!hasIsolates && !ContainsBracket(source)) || SystemBidi.Value is not { } bidi ||
            bidi.Levels(source, rightToLeft) is not { } original)
            return null;
        var mixedDirection = HasMixedDirection(original);
        if (!hasIsolates && !mixedDirection && !ContainsBracket(source, original))
            return null;

        // DirectWrite can ignore isolate boundaries. Supply supported embeddings
        // with direction marks on their outer edges, then check the actual Unicode
        // levels so that an embedding never leaks direction into adjacent text.
        Span<int> firstStrong = stackalloc int[126];
        Span<int> innerEmbeddings = stackalloc int[126];
        var depth = 0;
        var text = new StringBuilder(source.Length);
        var offsets = new int[source.Length + 1];
        var characterOffsets = new int[source.Length];
        var positions = new List<int>(source.Length);
        for (var position = 0; position < source.Length; position++)
        {
            var character = source[position];
            offsets[position] = text.Length;
            switch (character)
            {
                case Lri or Rli or Fsi:
                    if (++depth == firstStrong.Length)
                        return null;
                    Add(Mark(position > 0 ? original[position - 1] : (byte)(rightToLeft ? 1 : 0)), position);
                    firstStrong[depth] = character == Fsi ? text.Length : -1;
                    innerEmbeddings[depth] = 0;
                    character = character == Rli ? Rle : Lre;
                    break;
                case Pdi when depth > 0:
                    // PDI ends the isolate and any embedding still open inside it.
                    for (var count = innerEmbeddings[depth]; count >= 0; count--)
                        Add(Pdf, position);
                    depth--;
                    Add(Mark(position + 1 < source.Length ? original[position + 1] : (byte)(rightToLeft ? 1 : 0)), position);
                    continue;
                case Lre or Rle or '\u202d' or '\u202e':
                    if (depth > 0)
                        innerEmbeddings[depth]++;
                    break;
                case Pdf when depth > 0:
                    if (innerEmbeddings[depth] == 0)
                        character = '\u2060'; // A stray PDF cannot close its enclosing isolate.
                    else
                        innerEmbeddings[depth]--;
                    break;
                case '\r' or '\n' or '\u001c' or '\u001d' or '\u001e' or '\u0085' or '\u2029':
                    depth = 0;
                    break;
                default:
                    if (depth > 0 && firstStrong[depth] >= 0 &&
                        Rune.DecodeFromUtf16(source.AsSpan(position), out var rune, out _) == OperationStatus.Done)
                    {
                        var direction = bidi.Direction(rune.Value);
                        if (direction is 0 or 1 or 13) // L, R, AL
                        {
                            if (direction != 0)
                                text[firstStrong[depth]] = Rle;
                            firstStrong[depth] = -1;
                        }
                    }
                    break;
            }
            // Keep the resolved direction of paired brackets when opposing runs meet.
            var needsMarks = IsBracket(character) && (mixedDirection || (original[position] & 1) != 0) ||
                depth > 0 && (original[position] & 1) != 0 && char.GetUnicodeCategory(character) == UnicodeCategory.OtherPunctuation;
            if (needsMarks)
                Add(Mark(original[position]), position);
            characterOffsets[position] = text.Length;
            Add(character, position);
            if (needsMarks)
                Add(Mark(original[position]), position);
        }

        // An isolate and its replacement embedding both end at the paragraph boundary.
        offsets[^1] = text.Length;
        var prepared = text.ToString();
        if (bidi.Levels(prepared, rightToLeft) is not { } resolved)
            return null;
        if (PreservesLevels(resolved))
            return new(prepared, offsets, positions.ToArray());

        // Marks added at a bracket can change the preceding strong character
        // for a later European number (UAX #9 W7). Restore the number's original
        // context before deciding whether the prepared text is safe to use.
        List<int>? numberStarts = null;
        for (var index = 0; index < source.Length; index++)
        {
            var level = original[index];
            if (level < 2 || (level & 1) != 0 || resolved[characterOffsets[index]] != level - 2 ||
                bidi.Direction(source[index]) != 2) // EN
                continue;
            (numberStarts ??= []).Add(index);
            // One mark covers the weak run, including separators and terminators
            // that were resolved to the same embedding level as its digits.
            while (index + 1 < source.Length && original[index + 1] == level &&
                resolved[characterOffsets[index + 1]] == level - 2 &&
                bidi.Direction(source[index + 1]) is 2 or 3 or 4 or 6)
                index++;
        }
        if (numberStarts is null)
            return null;

        var corrected = new StringBuilder(prepared.Length + numberStarts.Count);
        var correctedPositions = new int[prepared.Length + numberStarts.Count];
        var nextNumber = 0;
        for (var index = 0; index < source.Length; index++)
        {
            var start = offsets[index];
            var end = offsets[index + 1];
            offsets[index] = corrected.Length;
            if (nextNumber < numberStarts.Count && index == numberStarts[nextNumber])
            {
                correctedPositions[corrected.Length] = index;
                corrected.Append('\u200f'); // RLM
                nextNumber++;
            }
            characterOffsets[index] += corrected.Length - start;
            CollectionsMarshal.AsSpan(positions)[start..end].CopyTo(correctedPositions.AsSpan(corrected.Length));
            corrected.Append(prepared, start, end - start);
        }
        offsets[^1] = corrected.Length;
        prepared = corrected.ToString();
        return bidi.Levels(prepared, rightToLeft) is { } correctedLevels && PreservesLevels(correctedLevels)
            ? new(prepared, offsets, correctedPositions) : null;

        bool PreservesLevels(byte[] levels)
        {
            for (var position = 0; position < source.Length; position++)
            {
                if (source[position] is not (Lri or Rli or Fsi or Pdi or Lre or Rle or Pdf or '\u202d' or '\u202e') &&
                    original[position] != levels[characterOffsets[position]] &&
                    !TryKeepEuropeanNumberOrder(source, original, levels, characterOffsets, ref position))
                    return false;
            }
            return true;
        }

        void Add(char character, int position)
        {
            text.Append(character);
            positions.Add(position);
        }

        static char Mark(byte level) => (level & 1) == 0 ? '\u200e' : '\u200f';
    }

    private static bool IsBracket(char character) => char.GetUnicodeCategory(character) is
        UnicodeCategory.OpenPunctuation or UnicodeCategory.ClosePunctuation;

    private static bool ContainsBracket(string text, ReadOnlySpan<byte> levels = default)
    {
        for (var index = 0; index < text.Length; index++)
            if ((levels.IsEmpty || (levels[index] & 1) != 0) && IsBracket(text[index]))
                return true;
        return false;
    }

    private static bool HasMixedDirection(ReadOnlySpan<byte> levels)
    {
        var parity = levels[0] & 1;
        foreach (var level in levels)
            if ((level & 1) != parity)
                return true;
        return false;
    }

    private static bool TryKeepEuropeanNumberOrder(string source, ReadOnlySpan<byte> original,
        ReadOnlySpan<byte> resolved, ReadOnlySpan<int> offsets, ref int start)
    {
        var prior = original[start];
        var next = resolved[offsets[start]];
        if (start == 0 || (prior & 1) != 0 || next != prior - 2 || original[start - 1] != next ||
            resolved[offsets[start - 1]] != next || !char.IsAsciiDigit(source[start]))
            return false;

        var end = start + 1;
        while (end < source.Length && char.IsAsciiDigit(source[end]) && original[end] == prior && resolved[offsets[end]] == next)
            end++;
        // An even-level digit run wholly inside the same lower even level retains
        // its visual order and has no opposing-direction caret at either boundary.
        if (end == source.Length || original[end] != next || resolved[offsets[end]] != next)
            return false;
        start = end - 1;
        return true;
    }

    private sealed unsafe class UnicodeBidi
    {
        private readonly delegate* unmanaged[Cdecl]<nint> _open;
        private readonly delegate* unmanaged[Cdecl]<nint, void> _close;
        private readonly delegate* unmanaged[Cdecl]<nint, char*, int, byte, byte*, int*, void> _setPara;
        private readonly delegate* unmanaged[Cdecl]<nint, int*, byte*> _getLevels;
        internal readonly delegate* unmanaged[Cdecl]<int, int> Direction;

        private UnicodeBidi(nint open, nint close, nint setPara, nint getLevels, nint direction)
        {
            _open = (delegate* unmanaged[Cdecl]<nint>)open;
            _close = (delegate* unmanaged[Cdecl]<nint, void>)close;
            _setPara = (delegate* unmanaged[Cdecl]<nint, char*, int, byte, byte*, int*, void>)setPara;
            _getLevels = (delegate* unmanaged[Cdecl]<nint, int*, byte*>)getLevels;
            Direction = (delegate* unmanaged[Cdecl]<int, int>)direction;
        }

        internal static UnicodeBidi? Load()
        {
            if (!NativeLibrary.TryLoad("icu.dll", typeof(UnicodeBidi).Assembly, DllImportSearchPath.System32, out var library))
                return null;
            if (NativeLibrary.TryGetExport(library, "ubidi_open", out var open) &&
                NativeLibrary.TryGetExport(library, "ubidi_close", out var close) &&
                NativeLibrary.TryGetExport(library, "ubidi_setPara", out var setPara) &&
                NativeLibrary.TryGetExport(library, "ubidi_getLevels", out var getLevels) &&
                NativeLibrary.TryGetExport(library, "u_charDirection", out var direction))
                return new(open, close, setPara, getLevels, direction);
            NativeLibrary.Free(library);
            return null;
        }

        internal byte[]? Levels(string text, bool rightToLeft)
        {
            var paragraph = _open();
            if (paragraph == 0)
                return null;
            fixed (char* characters = text)
            {
                try
                {
                    var status = 0;
                    _setPara(paragraph, characters, text.Length, (byte)(rightToLeft ? 1 : 0), null, &status);
                    if (status > 0)
                        return null;
                    var levels = _getLevels(paragraph, &status);
                    return status <= 0 && levels != null ? new ReadOnlySpan<byte>(levels, text.Length).ToArray() : null;
                }
                finally
                {
                    _close(paragraph);
                }
            }
        }
    }
}

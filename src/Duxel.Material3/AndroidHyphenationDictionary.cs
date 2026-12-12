using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Reads Minikin's little-endian HYB v0 format and evaluates its compiled patterns.</summary>
internal sealed class AndroidHyphenationDictionary
{
    private const int MaximumWordLength = 62; // Android's 64 UTF-16 codes include two boundary codes.
    private readonly byte[] _data;
    private readonly int _minimumPrefix;
    private readonly int _minimumSuffix;
    private readonly char _marker;
    private readonly bool _portuguese;
    private readonly int _alphabet;
    private readonly int _trie;
    private readonly int _patterns;
    private readonly int _patternBytes;
    private readonly uint _characterMask;
    private readonly int _linkShift;
    private readonly uint _linkMask;
    private readonly int _patternShift;

    internal AndroidHyphenationDictionary(string path, int minimumPrefix, int minimumSuffix, char marker, bool portuguese)
    {
        _data = File.ReadAllBytes(path);
        if (_data.Length < 24 || Read(0) != 0x62ad7968 || Read(4) != 0 || Read(20) != _data.Length)
            throw new InvalidDataException($"Invalid Minikin hyphenation header in '{path}'.");
        _alphabet = Index(8);
        _trie = Index(12);
        _patterns = Index(16);
        if (_alphabet < 24 || _trie < _alphabet + 8 || _patterns < _trie + 24 ||
            _patterns > _data.Length - 16 || Read(_alphabet) > 1 || Read(_trie) != 0 || Read(_patterns) != 0)
            throw new InvalidDataException($"Invalid Minikin hyphenation tables in '{path}'.");
        _patternBytes = checked(_patterns + Index(_patterns + 8));
        _characterMask = Read(_trie + 4);
        _linkShift = Index(_trie + 8);
        _linkMask = Read(_trie + 12);
        _patternShift = Index(_trie + 16);
        _minimumPrefix = minimumPrefix;
        _minimumSuffix = minimumSuffix;
        _marker = marker;
        _portuguese = portuguese;
    }

    internal UiDiscretionaryBreak[] Collect(string text)
    {
        var result = new List<UiDiscretionaryBreak>();
        for (var position = 0; position < text.Length;)
        {
            if (!char.IsLetter(text[position]))
            {
                position++;
                continue;
            }
            var start = position++;
            while (position < text.Length && IsWordContinuation(text, position))
                position++;
            var length = position - start;
            if (length >= _minimumPrefix + _minimumSuffix && length <= MaximumWordLength &&
                !text.AsSpan(start, length).Contains('\u00ad'))
                CollectWord(text[start..position], start, result);
        }
        return result.ToArray();
    }

    private void CollectWord(string original, int start, List<UiDiscretionaryBreak> result)
    {
        Span<byte> scores = stackalloc byte[MaximumWordLength];
        var word = original;
        if (!Score(word, scores))
        {
            word = original.Normalize(NormalizationForm.FormC);
            if (ReferenceEquals(word, original) || !Score(word, scores))
                return;
        }
        var originalOffsets = StringInfo.ParseCombiningCharacters(original);
        var normalizedOffsets = ReferenceEquals(word, original) ? originalOffsets : StringInfo.ParseCombiningCharacters(word);
        if (originalOffsets.Length != normalizedOffsets.Length)
            return;
        for (var index = 1; index < normalizedOffsets.Length; index++)
        {
            var offset = normalizedOffsets[index];
            if (_portuguese && word[offset - 1] == '-' && offset >= _minimumPrefix && offset <= word.Length - _minimumSuffix &&
                normalizedOffsets[index - 1] == offset - 1)
            {
                result.Add(new(start + originalOffsets[index - 1], start, start + original.Length, '\0', UiHyphenationEdit.None));
                result.Add(new(start + originalOffsets[index], start, start + original.Length, '\0', UiHyphenationEdit.Suppress));
            }
            else if ((scores[offset] & 1) != 0)
                result.Add(new(start + originalOffsets[index], start, start + original.Length, _marker));
        }
    }

    private bool Score(ReadOnlySpan<char> word, Span<byte> scores)
    {
        if (word.Length < _minimumPrefix + _minimumSuffix || word.Length > MaximumWordLength)
            return false;
        Span<int> codes = stackalloc int[MaximumWordLength + 2];
        codes = codes[..(word.Length + 2)];
        codes[0] = codes[^1] = 0;
        if (Read(_alphabet) == 0)
        {
            var first = Index(_alphabet + 4);
            var limit = Index(_alphabet + 8);
            for (var index = 0; index < word.Length; index++)
            {
                var character = word[index];
                if (character < first || character >= limit ||
                    (codes[index + 1] = _data[_alphabet + 12 + character - first]) == 0)
                    return false;
            }
        }
        else
        {
            for (var index = 0; index < word.Length; index++)
                if ((codes[index + 1] = FindAlphabetCode(word[index])) == 0)
                    return false;
        }

        scores.Clear();
        var last = word.Length - _minimumSuffix;
        var trieEntries = _trie + 24;
        var patternEntries = _patterns + 16;
        for (var start = 0; start < codes.Length - 1; start++)
        {
            var node = 0;
            for (var end = start; end < codes.Length; end++)
            {
                var code = codes[end];
                var edge = Read(trieEntries + 4 * (node + code));
                if ((edge & _characterMask) != code)
                    break;
                node = (int)((edge & _linkMask) >> _linkShift);
                var pattern = (int)(Read(trieEntries + 4 * node) >> _patternShift);
                if (pattern == 0)
                    continue;
                var entry = Read(patternEntries + 4 * pattern);
                var count = (int)(entry >> 26);
                var trailingZeros = (int)((entry >> 20) & 63);
                var offset = end + 1 - count - trailingZeros;
                var weights = _data.AsSpan(_patternBytes + (int)(entry & 0xFFFFF), count);
                var firstWeight = Math.Max(0, _minimumPrefix - offset);
                var weightLimit = Math.Min(count, last + 1 - offset);
                for (var index = firstWeight; index < weightLimit; index++)
                    scores[offset + index] = Math.Max(scores[offset + index], weights[index]);
            }
        }
        return true;
    }

    private int FindAlphabetCode(char character)
    {
        var from = 0;
        var to = Index(_alphabet + 4);
        var key = (uint)character << 11;
        while (from < to)
        {
            var middle = from + (to - from) / 2;
            var entry = Read(_alphabet + 8 + middle * 4);
            if (entry >> 11 == character)
                return (int)(entry & 0x7FF);
            if (entry < key)
                from = middle + 1;
            else
                to = middle;
        }
        return 0;
    }

    private uint Read(int offset) => BinaryPrimitives.ReadUInt32LittleEndian(_data.AsSpan(offset, 4));
    private int Index(int offset) => checked((int)Read(offset));

    private static bool IsWordContinuation(string text, int position)
        => char.IsLetter(text[position]) ||
            text[position] is '-' or '\u00ad' or '\u058a' or '\u05be' or '\u1400' or '\u2010' or '\u2013' or '\u2027' or '\u2e17' or '\u2e40' ||
            char.GetUnicodeCategory(text[position]) is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark ||
            text[position] is '\'' or '\u2019' && position + 1 < text.Length && char.IsLetter(text[position + 1]);
}

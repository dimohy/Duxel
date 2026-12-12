namespace Duxel.Core;

/// <summary>Maps committed UTF-16 boundaries around an uncommitted replacement.</summary>
internal readonly record struct UiCompositionTextMap(int Start, int Length, int ReplacedLength = 0)
{
    internal int SourceEnd => Start + ReplacedLength;
    internal int DisplayEnd => Start + Length;

    internal static UiCompositionTextMap FromSelection(UiTextSelection selection, int caret, int length)
        => length > 0 && selection.HasSelection
            ? new(Math.Min(selection.Start, selection.End), length, Math.Abs(selection.End - selection.Start))
            : new(caret, length);

    internal string Apply(string source, string? preedit)
        => Length == 0 ? source : string.Concat(source.AsSpan(0, Start), preedit, source.AsSpan(SourceEnd));

    internal static int CaretOffset(UiImeComposition composition)
    {
        if (composition.Text is not { Length: > 0 } text)
            return 0;
        var offset = Math.Clamp(composition.CaretOffset ?? text.Length, 0, text.Length);
        return offset > 0 && offset < text.Length && char.IsSurrogatePair(text, offset - 1) ? offset - 1 : offset;
    }

    internal int Display(int source, bool end = false)
    {
        if (source < Start)
            return source;
        if (source < SourceEnd || source == SourceEnd && end)
            return Start;
        return source + Length - ReplacedLength;
    }

    internal int Source(int display)
        => display < Start ? display : display < DisplayEnd ? Start : display - Length + ReplacedLength;

    internal UiTextSelection Display(UiTextSelection selection)
    {
        if (!selection.HasSelection)
        {
            var caret = Display(selection.End);
            return new(caret, caret);
        }
        var first = Display(Math.Min(selection.Start, selection.End));
        var last = Display(Math.Max(selection.Start, selection.End), end: true);
        return selection.Start < selection.End ? new(first, last) : new(last, first);
    }
}

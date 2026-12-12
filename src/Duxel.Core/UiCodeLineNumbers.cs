namespace Duxel.Core;

internal sealed class UiCodeLineNumbers
{
    private readonly List<int> _starts = [0];
    private string _source = string.Empty;
    internal int Count => _starts.Count;
    internal int IndexOf(int start) => _starts.BinarySearch(start);

    internal (int Line, int Column) Position(int offset)
    {
        var line = _starts.BinarySearch(offset);
        if (line < 0) line = ~line - 1;
        return (line + 1, offset - _starts[line] + 1);
    }

    internal void Update(string source)
    {
        if (_source == source) return;
        _source = source;
        _starts.Clear();
        _starts.Add(0);
        for (var i = 0; i < source.Length; i++)
            if (source[i] == '\n')
                _starts.Add(i + 1);
    }

    internal void Clear()
    {
        _source = string.Empty;
        _starts.Clear();
        _lineLabels = null;
    }

    // Cache a viewport's worth of labels without retaining a string for each source line.
    private const int LineLabelCapacity = 128;
    private (int Number, string? Text)[]? _lineLabels;

    internal string GetLineNumberText(int number)
    {
        // The runtime already reuses decimal strings below 300 on CoreCLR and NativeAOT.
        if (number < 300)
            return number.ToString(System.Globalization.CultureInfo.InvariantCulture);

        var entries = _lineLabels ??= new (int, string?)[LineLabelCapacity];
        ref var entry = ref entries[number & (LineLabelCapacity - 1)];
        if (entry.Number == number)
            return entry.Text!;

        var text = number.ToString(System.Globalization.CultureInfo.InvariantCulture);
        entry = (number, text);
        return text;
    }
}

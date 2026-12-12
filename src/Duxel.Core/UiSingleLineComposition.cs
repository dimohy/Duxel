namespace Duxel.Core;

internal sealed class UiSingleLineComposition
{
    private string? _source;
    private string? _preedit;
    private UiTextDisplayFormatter? _formatter;
    private UiTextDisplayProjection? _committedProjection;
    internal UiTextDisplayProjection? Projection { get; private set; }
    internal UiCompositionTextMap Map { get; private set; }
    internal bool UsesSourceCoordinates => _formatter is not null;
    internal int Start => Projection?.Display(Map.Start) ?? Map.Start;
    internal int End => Math.Max(Start, Projection?.Display(Map.DisplayEnd, end: true) ?? Map.DisplayEnd);
    internal string Text { get; private set; } = string.Empty;
    internal UiSingleLineTextLayout Layout { get; } = new();
    internal float CaretX(int offset)
    {
        var index = CaretIndex(offset);
        if (Layout.Geometry is not { } geometry)
            return Layout.X(index);
        return Layout.HorizontalOffset +
            (offset == Map.Length ? geometry.TrailingCaretX(index) : geometry.CaretX(index)) * Layout.Scale;
    }

    internal int CaretIndex(int offset)
    {
        var source = Map.Start + offset;
        return Projection?.Display(source, end: offset == Map.Length) ?? source;
    }

    internal void Prepare(UiImmediateContext ui, string source, UiCompositionTextMap map, string preedit,
        UiTextDisplayFormatter? formatter, UiTextDisplayProjection? committedProjection)
    {
        if (_source != source || Map != map || _preedit != preedit || !ReferenceEquals(_formatter, formatter))
        {
            var composed = map.Apply(source, preedit);
            Projection = formatter?.ProjectComposition(composed);
            Text = Projection?.Text ?? composed;
            _source = source;
            _preedit = preedit;
            Map = map;
            _formatter = formatter;
        }
        _committedProjection = committedProjection;
        Layout.Prepare(ui, Text, Projection?.Styling?.AsSingleLineSource());
    }

    internal int Display(int committedDisplay, bool end = false)
    {
        var source = _committedProjection?.Source(committedDisplay) ?? committedDisplay;
        var working = Map.Display(source, end);
        return Projection?.Display(working, end) ?? working;
    }

    internal UiTextSelection Display(UiTextSelection selection)
    {
        var first = Display(Math.Min(selection.Start, selection.End));
        var last = selection.HasSelection ? Math.Max(first, Display(Math.Max(selection.Start, selection.End), end: true)) : first;
        return selection.Start <= selection.End ? new(first, last) : new(last, first);
    }

    internal int Source(int display) => Map.Source(Projection?.Source(display) ?? display);
}

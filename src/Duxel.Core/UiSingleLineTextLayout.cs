namespace Duxel.Core;

internal sealed class UiSingleLineTextLayout
{
    private string? _text;
    private UiLayoutMeasurementKey _key;
    private bool _valid;
    private long _frame = -1;
    private int _affinityIndex = -1;
    private float _affinityX;
    private UiSingleLineComposition? _composition;
    private UiDisplayStyledTextSource? _styling;
    private float _paragraphWidth = float.PositiveInfinity;
    private float _preparedWidth;
    internal UiVisualTextLines? StyledLines { get; private set; }
    internal bool HasParagraphFormatting { get; private set; }
    internal float HorizontalOffset => StyledLines is { Count: > 0 } lines ? lines[0].HorizontalOffset : 0;
    internal void SetViewportWidth(float width) => _paragraphWidth = width;
    internal UiSingleLineComposition PrepareComposition(UiImmediateContext ui, string text, UiCompositionTextMap map, string preedit,
        UiTextDisplayFormatter? formatter = null, UiTextDisplayProjection? committedProjection = null)
    {
        var composition = _composition ??= new();
        composition.Layout.SetViewportWidth(_paragraphWidth);
        composition.Prepare(ui, text, map, preedit, formatter, committedProjection);
        return composition;
    }
    internal void ClearComposition() => _composition = null;
    internal PlatformTextLineGeometry? Geometry
    {
        get; private set;
    }
    internal float Scale { get; private set; } = 1;
    internal int Version
    {
        get; private set;
    }
    internal int ShapeRevision { get; private set; }
    internal float Width => StyledLines?.Width ?? Geometry!.Advance * Scale;

    internal void Prepare(UiImmediateContext ui, string text, UiDisplayStyledTextSource? styling = null)
    {
        var key = ui.LayoutMeasurementKey;
        var retain = ui.CanRetainControlTextLayout;
        var frame = ui.GetFrameCount();
        var paragraph = text.Length != 0 && (styling?.Paragraph is not null || ui.EditorParagraphStyle.HasValue);
        var width = paragraph ? _paragraphWidth : float.PositiveInfinity;
        var same = _text == text && _key == key && ReferenceEquals(_styling, styling) && _preparedWidth == width;
        if (same && (_valid && retain || _frame == frame && _valid == retain))
            return;
        if (!same)
        {
            ShapeRevision++;
            ClearAffinity();
        }
        Geometry = null;
        Scale = 1;
        if ((styling is not null || ui.EditorUsesParagraphLayout || paragraph) && text.Length > 0)
        {
            StyledLines ??= new();
            StyledLines.Prepare(ui, text, width, float.PositiveInfinity, ui.ControlTypographyLineHeight, 0,
                wrap: false, styled: styling, shapeEditor: true);
            (Geometry, Scale) = StyledLines.EditorLineGeometry(0);
        }
        else
        {
            StyledLines = null;
            if (text.AsSpan().IndexOfAny('\r', '\n') < 0 && ui.TryPrepareLineGeometry(text, out var geometry, out var scale))
            {
                Geometry = geometry;
                Scale = scale;
            }
        }
        _styling = styling;
        HasParagraphFormatting = paragraph;
        _preparedWidth = width;
        _text = text;
        _key = key;
        _valid = retain;
        _frame = frame;
        Version++;
    }

    internal void ClearAffinity()
    {
        if (_affinityIndex < 0)
            return;
        _affinityIndex = -1;
        Version++;
    }
    internal float X(int index) => Geometry is null ? StyledLines!.X(index, 0)
        : _affinityIndex == index ? _affinityX : HorizontalOffset + Geometry.CaretX(index) * Scale;
    internal int ProjectedCaret(UiTextDisplayProjection projection, int source) =>
        projection.IsCaretBoundary(source, _affinityIndex) ? _affinityIndex : projection.Display(source, end: true);
    internal void PositionProjectedCaret(int display)
    {
        if (_affinityIndex == display)
            return;
        Accept(new(display, Geometry?.CaretX(display) ?? 0, false));
    }
    internal int Hit(float x, bool primaryCaret = false)
    {
        x = (x - HorizontalOffset) / Scale;
        return Accept(primaryCaret ? Geometry!.HitTestPrimaryCaret(x) : Geometry!.HitTestCaret(x));
    }
    internal void RememberTrailingCaret(int index)
    {
        if (Geometry is { } geometry)
            Accept(new(index, geometry.TrailingCaretX(index), true));
    }
    internal int Move(int index, bool right) => Geometry!.MoveVisualCaret((X(index) - HorizontalOffset) / Scale, right) is { } target
        ? Accept(target) : index;
    internal int Collapse(UiTextSelection selection, bool right)
    {
        var first = X(selection.Start);
        var last = X(selection.End);
        var useFirst = right ? first > last : first < last;
        return Accept(new(useFirst ? selection.Start : selection.End, ((useFirst ? first : last) - HorizontalOffset) / Scale, false));
    }

    private int Accept(PlatformTextHitTestResult hit)
    {
        var x = HorizontalOffset + hit.X * Scale;
        if (_affinityIndex != hit.Position || _affinityX != x)
            Version++;
        _affinityIndex = hit.Position;
        _affinityX = x;
        return hit.Position;
    }
}

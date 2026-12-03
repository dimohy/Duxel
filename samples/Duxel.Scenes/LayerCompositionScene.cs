using Duxel.Core;

namespace Duxel.Scenes;

/// <summary>A draggable stack of three overlapping detector panels. The caller owns the preview bounds and clipping.</summary>
public sealed class LayerCompositionScene(string id)
{
    public const int LayerCount = 3;
    public const int ObjectsPerLayer = 72;
    private const int Columns = 12, Rows = ObjectsPerLayer / Columns;
    private const float Corner = 12;

    private static readonly UiColor[] Accents = [new(81, 224, 217), new(183, 151, 255), new(255, 189, 105)];
    private static readonly UiColor[] Surfaces = [new(10, 51, 66, 238), new(39, 33, 72, 238), new(67, 44, 39, 238)];

    private readonly string[] _layers = [id + "/signals", id + "/orbits", id + "/relays"];
    private readonly UiVector2[] _offsets = new UiVector2[LayerCount];
    private readonly int[] _order = [0, 1, 2];
    private bool _reversed;
    private UiVector2 _size, _press, _offsetAtPress;
    private int _dragging = -1, _selected = -1, _artwork, _totalBuilds;
    private static long _nextGeometryVersion;
    private long _version;

    public readonly record struct Frame(int VisibleLayers, int BuiltLayers, int TotalBuilds, int SelectedLayer);

    public void ChangeArtwork()
    {
        _artwork = (_artwork + 1) % Columns;
        _version = Interlocked.Increment(ref _nextGeometryVersion);
    }

    public void ResetPositions()
    {
        Array.Clear(_offsets);
        _dragging = _selected = -1;
    }

    public Frame Render(UiImmediateContext ui, UiRect area, bool retain = true, bool reverse = false,
        bool hideFront = false, float opacity = 1)
    {
        var size = new UiVector2(MathF.Round(area.Width * .52f), MathF.Round(area.Height * .71f));
        int count = hideFront ? LayerCount - 1 : LayerCount;
        if (size.X < 52 || size.Y < 52)
            return new(0, 0, _totalBuilds, -1);
        if (size != _size)
        {
            _size = size;
            _version = Interlocked.Increment(ref _nextGeometryVersion);
        }

        if (reverse != _reversed)
        {
            Array.Reverse(_order, 0, count);
            _reversed = reverse;
        }
        var center = new UiVector2(area.X + area.Width * .5f, area.Y + area.Height * .5f);
        UiVector2 Origin(int layer) => new(center.X + (layer - 1) * area.Width * .17f,
            center.Y + (1 - layer) * area.Height * .078f);
        UiRect CardAt(int layer) => Centered(Translate(Origin(layer), _offsets[layer]), size);

        for (int i = 0; i < LayerCount; i++)
            _offsets[i] = ClampOffset(area, Origin(i), size, _offsets[i]);

        if (hideFront && _selected == _order[^1])
            _dragging = _selected = -1;

        var pointer = ui.GetMousePos();
        int hit = -1;
        for (int z = count - 1; z >= 0; z--)
        {
            if (InsidePanel(CardAt(_order[z]), pointer))
            {
                hit = z;
                break;
            }
        }

        var drag = ui.CaptureLeftPointer(id, area, coalesceMoves: _dragging >= 0);
        if (drag.Pressed)
        {
            _selected = _dragging = hit >= 0 ? _order[hit] : -1;
            if (_selected >= 0)
            {
                // Reorder the visible stack only. Cached geometry and any hidden panel keep their identities.
                for (int z = hit; z < count - 1; z++)
                    _order[z] = _order[z + 1];
                _order[count - 1] = _selected;
                _press = pointer;
                _offsetAtPress = _offsets[_selected];
            }
        }
        if (_dragging >= 0 && (drag.Held || drag.Released))
            _offsets[_dragging] = ClampOffset(area, Origin(_dragging), size, new(_offsetAtPress.X + pointer.X - _press.X, _offsetAtPress.Y + pointer.Y - _press.Y));
        if (!drag.Held)
            _dragging = -1;

        if (_dragging >= 0 || (hit >= 0 && ui.IsMouseHoveringRect(new(area.X, area.Y), new(area.X + area.Width, area.Y + area.Height))))
            ui.SetMouseCursor(UiMouseCursor.Hand);
        if (!ui.IsPresentationPass)
            return new(count, 0, _totalBuilds, _selected);

        int built = 0;
        for (int z = 0; z < count; z++)
        {
            int layer = _order[z];
            var options = new UiLayerOptions(false, opacity, Translate(Origin(layer), _offsets[layer]))
            {
                ContentVersion = retain ? _version : null,
                FontAtlasIndependent = true
            };
            if (retain && ui.TryReplayLayer(_layers[layer], options))
                continue;

            if (ui.BeginLayer(_layers[layer], options))
            {
                PaintPanel(ui.GetWindowDrawList(), ui.WhiteTextureId, layer, size, _artwork);
                built++;
            }
            ui.EndLayer();
        }
        _totalBuilds += built;
        if (_selected >= 0)
            PaintSelection(ui.GetWindowDrawList(), CardAt(_selected), Accents[_selected]);
        return new(count, built, _totalBuilds, _selected);
    }

    private static UiVector2 Translate(UiVector2 p, UiVector2 offset) => new(p.X + offset.X, p.Y + offset.Y);

    private static UiRect Centered(UiVector2 center, UiVector2 size) =>
        new(center.X - size.X * .5f, center.Y - size.Y * .5f, size.X, size.Y);

    private static UiVector2 ClampOffset(UiRect area, UiVector2 origin, UiVector2 size, UiVector2 offset)
    {
        var half = new UiVector2(size.X * .5f, size.Y * .5f);
        return new(Math.Clamp(offset.X, area.X + half.X - origin.X, area.X + area.Width - half.X - origin.X),
            Math.Clamp(offset.Y, area.Y + half.Y - origin.Y, area.Y + area.Height - half.Y - origin.Y));
    }

    private static bool InsidePanel(UiRect rect, UiVector2 p)
    {
        if (p.X < rect.X || p.X >= rect.X + rect.Width || p.Y < rect.Y || p.Y >= rect.Y + rect.Height)
            return false;
        float x = p.X - Math.Clamp(p.X, rect.X + Corner, rect.X + rect.Width - Corner);
        float y = p.Y - Math.Clamp(p.Y, rect.Y + Corner, rect.Y + rect.Height - Corner);
        return x * x + y * y <= Corner * Corner;
    }

    private static void PaintPanel(UiDrawListBuilder draw, UiTextureId texture, int layer, UiVector2 size, int artwork)
    {
        var rect = Centered(default, size);
        var accent = Accents[layer];
        draw.AddRectFilledRounded(rect with { X = rect.X + 5, Y = rect.Y + 7 }, new(5, 12, 23, 113), texture, Corner, draw.GetClipRect());
        draw.AddRectFilledRounded(rect, Surfaces[layer], texture, Corner, draw.GetClipRect());
        draw.AddRect(rect, WithAlpha(accent, 116), Corner);
        float rail = rect.Y + 19;
        draw.AddLine(new(rect.X + 13, rail), new(rect.X + rect.Width - 13, rail), WithAlpha(accent, 90));
        for (int i = 0; i < 3; i++)
            draw.AddCircleFilled(new(rect.X + 16 + i * 9, rect.Y + 10), 2, WithAlpha(accent, (byte)(230 - i * 53)), texture);
        draw.AddRectFilled(new(rect.X + rect.Width - 52, rect.Y + 9, 37, 3), WithAlpha(accent, 105), texture);

        float left = rect.X + 18, top = rail + 12;
        float stepX = (size.X - 36) / Columns, stepY = (size.Y - 42) / Rows;
        Span<Detector> detectors = stackalloc Detector[ObjectsPerLayer];
        var wire = WithAlpha(accent, 56);
        for (int row = 0; row < Rows; row++)
        {
            for (int column = 0; column < Columns; column++)
            {
                int signal = (row * 7 + column * 3 + artwork + layer * 5) % 13;
                var point = new UiVector2(left + stepX * (column + .5f), top + stepY * (row + .5f));
                float radius = MathF.Min(stepX, stepY) * (.18f + signal * .009f);
                detectors[row * Columns + column] = new(point, radius, signal, WithAlpha(accent, (byte)(82 + signal * 12)));
                if (column > 0 && signal % 3 == 0)
                    draw.AddLine(new(point.X - stepX + radius, point.Y), new(point.X - radius, point.Y), wire);
            }
        }

        // Each detector fits inside its own cell.
        // Group outlines and fills to reduce pipeline switches when moving a cached panel.
        switch (layer)
        {
            case 0:
                var glow = WithAlpha(accent, 21);
                foreach (var d in detectors)
                {
                    draw.AddCircleFilled(d.Center, d.Radius * 1.7f, glow, texture);
                    draw.AddCircleFilled(d.Center, d.Radius, d.Ink, texture);
                    draw.AddCircleFilled(d.Center, d.Radius * .3f, new(219, 255, 248, 230), texture);
                }
                break;
            case 1:
                foreach (var d in detectors)
                    draw.AddCircle(d.Center, d.Radius, d.Ink, 12);
                foreach (var d in detectors)
                    draw.AddCircleFilled(new(d.Center.X + d.Radius * .7f, d.Center.Y - d.Radius * .7f), d.Radius * .45f, accent, texture);
                break;
            default:
                var border = WithAlpha(accent, 115);
                foreach (var d in detectors)
                    draw.AddRect(d.Bounds, border, d.Radius * .4f);
                foreach (var d in detectors)
                {
                    var square = d.Bounds;
                    draw.AddRectFilled(square with { Width = square.Width * (d.Signal + 4) / 17f }, d.Ink, texture);
                }
                break;
        }
    }

    private readonly record struct Detector(UiVector2 Center, float Radius, int Signal, UiColor Ink)
    {
        internal UiRect Bounds => new(Center.X - Radius, Center.Y - Radius, Radius * 2, Radius * 2);
    }

    private static void PaintSelection(UiDrawListBuilder draw, UiRect rect, UiColor color)
    {
        draw.AddRect(rect, WithAlpha(color, 55), Corner, 6);
        draw.AddRect(rect, color, Corner, 1.7f);
    }

    private static UiColor WithAlpha(UiColor color, byte alpha) => new((color.Rgba & 0x00ffffffu) | (uint)alpha << 24);
}

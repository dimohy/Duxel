using Duxel.Core;
using static Duxel.LiquidGlass.GlassLens;
using static Duxel.LiquidGlass.GlassWidget;

namespace Duxel.LiquidGlass;

internal sealed partial class GlassToasterControl : UiControlWidget, IUiNotificationPresenter
{
    private const float Gap = 10;
    private const float Head = 44 + Gap;
    private static readonly UiCubicBezier StackEase = new(.22, 1, .36, 1);

    private sealed class Tile
    {
        internal GlassToaster.Item? Item;
        internal UiControlTextBlock Body;
        internal float Width, Height, ActionWidth, CancelWidth;
        internal double Entered, Left = -1;
        internal string? Message;
        internal UiVector2 Origin, Delta, Velocity;
        internal UiSpringMotion X, Y;
        internal UiFloatTransition Shift, HeightChange, Scale;
        internal double LastTime;
        internal UiRect Bounds;
        internal bool Dragging, Swiped, Travelled, Focus, Hover;
        internal UiButtonInteraction CloseHit, CancelHit, ActionHit;
    }

    private readonly GlassToaster _toaster;
    private readonly GlassToasterOptions _options;
    private readonly GlassAppearance _style;
    private readonly IDisposable _lease;
    private readonly UiToastOverlayState _input = new();
    private readonly Dictionary<string, Tile> _tiles = new(StringComparer.Ordinal);
    private UiFloatTransition _expansion;
    private double _gatherStart = double.NaN;
    private float _gatherFrom;
    private bool _listed;
    private UiRect _stack, _viewport;
    private float _width, _total;
    private string? _focusedId;
    private UiToastController Queue => _toaster.Queue;
    private bool Bottom => _options.Side == GlassSide.Bottom;
    private bool Expanded => _options.Expanded || _listed;
    private bool Header => Expanded && Queue.Visible.Count > 1;

    internal GlassToasterControl(GlassToaster toaster, GlassToasterOptions options)
    {
        if (options.Side is not (GlassSide.Top or GlassSide.Bottom) || options.MaxVisible < 1 ||
            options.Width is not (>= 100 and <= float.MaxValue) || options.Offset is not (>= 0 and <= float.MaxValue))
            throw new ArgumentOutOfRangeException(nameof(options));
        _toaster = toaster;
        _options = options;
        _style = options.Appearance?.Validate() ?? GlassAppearance.Pane with
        {
            Radius = 22,
            Shadow = 0,
            PointerLight = false
        };
        _lease = Queue.AcquireHost();
        Queue.SetViewportCapacity(options.MaxVisible);
        _toaster.Wake += RequestFrame;
    }

    protected override UiVector2 MeasureContent(UiControlContext c) => default;
    protected override void RenderControl(UiImmediateContext ui)
    {
        var c = new UiControlContext(ui);
        _viewport = ui.GetOverlayViewport();
        float margin = _options.Offset;
        float room = _viewport.Height - 2 * margin;
        _width = Math.Min(_options.Width, _viewport.Width - 2 * margin);
        int capacity = room >= 49 && _width >= 100 ? Math.Max(1, (int)((room - Head + Gap) / (49 + Gap))) : 0;
        Queue.SetViewportCapacity(Math.Min(_options.MaxVisible, capacity), _focusedId);
        bool paused = ui.NotificationFocused(_input) || _input.Open && Contains(_stack, ui.ScreenDragPointer);
        foreach (var row in Queue.Visible)
        {
            Queue.SetPaused(row.Id, UiToastPauseReason.WindowInactive, !ui.IsHostWindowActive);
            Queue.SetPaused(row.Id, UiToastPauseReason.Hover, paused);
            _toaster.Check(row.Id);
        }
        if (Queue.Visible.Count < 2)
            _listed = false;
        if (Queue.Visible.Count == 0 || capacity == 0)
        {
            if (_input.Open)
                ui.CancelOverlay(_input, ui.NotificationFocused(_input), false, false);
            _tiles.Clear();
            _focusedId = null;
            return;
        }
        _total = 0;
        float high = 0;
        var rows = Queue.Visible;
        for (int i = 0; i < rows.Count; i++)
        {
            string id = rows[i].Id;
            var item = _toaster.Get(id);
            if (!_tiles.TryGetValue(id, out var tile) || tile.Left >= 0 && !item.Closing)
            {
                tile = new()
                {
                    Entered = c.TimeSeconds
                };
                _tiles[id] = tile;
            }
            if (!ReferenceEquals(tile.Item, item) || tile.Width != _width)
                MeasureTile(c, tile, item);
            if (item.Closing && tile.Left < 0)
                tile.Left = c.TimeSeconds;
            if (i == 0)
                high = tile.Height;
            if (i > 0)
                _total += Gap;
            _total += tile.Height;
            if (_total + (i > 0 ? Head : 0) > room && i > 0)
            {
                _total -= tile.Height + Gap;
                Queue.SetViewportCapacity(i, _focusedId);
                break;
            }
        }
        float x = _options.Align switch
        {
            GlassAlignment.Start => margin,
            GlassAlignment.Center => (_viewport.Width - _width) / 2,
            _ => _viewport.Width - margin - _width
        };
        float height = Expanded ? _total + (Header ? Head : 0) : high + (Queue.Visible.Count - 1) * Gap;
        _stack = new(_viewport.X + x, _viewport.Y + (Bottom ? _viewport.Height - margin - height : margin), _width, height);
        ui.NotificationOverlay(_input, PrimaryInputId("##notifications"), _options.AccessibleName, _stack, _options.Shortcut, this);
        if (Queue.NextTimeout is { } timeout)
            c.RequestFrameAt(c.TimeSeconds + timeout.TotalSeconds);
    }

    private void MeasureTile(UiControlContext c, Tile tile, GlassToaster.Item item)
    {
        tile.Item = item;
        tile.Width = _width;
        var toast = item.Toast;
        using var font = Font(c, 13, true);
        float ButtonWidth(GlassToastAction? action) => action == null ? 0 : Math.Min(_width * .3f, c.MeasureText(action.Label).X + 28);
        tile.ActionWidth = ButtonWidth(toast.Action);
        tile.CancelWidth = ButtonWidth(toast.Cancel);
        var room = _width - 28 - tile.ActionWidth - tile.CancelWidth - (HasIcon(toast) ? 32 : 0);
        using var body = Font(c, 13);
        tile.Body = toast.Description is { Length: > 0 } text ? c.MeasureTextBlock(c.WrapText(text, Math.Max(1, room))) : default;
        tile.Height = 49 + (tile.Body.Size.Y > 0 ? Math.Clamp(tile.Body.Size.Y + 3, 22, 62) : 0);
    }

    private static bool HasIcon(GlassToast toast) => toast.Icon is { } icon ? !icon.IsEmpty : toast.Type != GlassToastType.Default;
    private protected override void ReleaseOwnedResources()
    {
        _input.Dispose();
        _toaster.Wake -= RequestFrame;
        _lease.Dispose();
        base.ReleaseOwnedResources();
    }
}

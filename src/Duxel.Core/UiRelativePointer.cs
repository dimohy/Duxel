namespace Duxel.Core;

/// <summary>Optional right-button relative pointing for a single window. Mouse coordinates stay at the
/// press point while raw motion is accumulated. Read once per frame, independently of the render rate.</summary>
public sealed class UiRelativePointer
{
    private readonly object _gate = new();
    private volatile bool _enabled, _captured;
    private bool _cancelled;
    private double _x, _y;

    public bool Enabled { get => _enabled; set => _enabled = value; }
    public bool Captured => _captured;

    internal void Begin()
    {
        lock (_gate)
        {
            _captured = true;
            _cancelled = false;
            _x = _y = 0;
        }
    }

    internal void Move(int x, int y) => Move((double)x, y);

    // High-resolution pointing devices can report fractions of a unit.
    internal void Move(double x, double y)
    {
        lock (_gate)
        {
            if (!_captured) return;
            _x += x;
            _y += y;
        }
    }

    internal void End(bool cancelled)
    {
        lock (_gate)
        {
            _captured = false;
            _cancelled = cancelled;
            if (cancelled) _x = _y = 0;
        }
    }

    /// <summary>Returns motion since the previous read, unaccelerated when provided by the device.
    /// Cancellation discards pending motion.</summary>
    public UiVector2 Read(out bool cancelled)
    {
        lock (_gate)
        {
            cancelled = _cancelled;
            _cancelled = false;
            var result = new UiVector2((float)_x, (float)_y);
            _x = _y = 0;
            return result;
        }
    }
}

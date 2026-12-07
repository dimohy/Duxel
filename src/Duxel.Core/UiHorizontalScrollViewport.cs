namespace Duxel.Core;

/// <summary>Lets a custom viewport receive unused horizontal drag and fling movement from its children.</summary>
public sealed class UiHorizontalScrollViewport
{
    private readonly UiScrollOwner _owner = new();
    private double _offset;
    private int _generation;
    private bool _active;

    /// <summary>Optional callbacks that can observe or consume movement in the nested horizontal scroll route.</summary>
    public IUiNestedScrollConnection? Connection { get; init; }

    /// <summary>Distance from the leading edge. Setting it between render scopes stops inherited motion.</summary>
    public double Offset
    {
        get => _offset;
        set
        {
            if (_active)
                throw new InvalidOperationException("Set the offset outside the viewport's render scope.");
            if (!double.IsFinite(value) || value < 0)
                throw new ArgumentOutOfRangeException(nameof(value));
            _offset = value;
            _owner.StopHorizontalFling();
        }
    }

    /// <summary>Clips descendants to <paramref name="bounds"/> and joins the enclosing horizontal scroll route.</summary>
    /// <remarks>Keep one viewport per rendered scroll surface. Dispose the scope after rendering its content.</remarks>
    public Scope Begin(UiImmediateContext ui, UiRect bounds, double maximum, bool rightToLeft = false)
    {
        ArgumentNullException.ThrowIfNull(ui);
        if (ui.IsMeasuring)
            throw new InvalidOperationException("A horizontal viewport can only begin while rendering.");
        if (_active)
            throw new InvalidOperationException("A horizontal viewport cannot begin inside its own render scope.");
        if (!float.IsFinite(bounds.X) || !float.IsFinite(bounds.Y) || !float.IsFinite(bounds.X + bounds.Width) ||
            !float.IsFinite(bounds.Y + bounds.Height) || bounds.Width < 0 || bounds.Height < 0)
            throw new ArgumentOutOfRangeException(nameof(bounds));
        if (!double.IsFinite(maximum) || maximum < 0)
            throw new ArgumentOutOfRangeException(nameof(maximum));

        var offset = Math.Min(_offset, maximum);
        _owner.Bind(ui, ui.ResolveViewportId("##HorizontalScrollViewport"));
        var clip = ui.BeginControlClip(bounds);
        var route = ui.BeginScrollContentViewport(bounds, bounds, UiScrollAxis.Horizontal,
            _owner, offset, maximum, rightToLeft, interruptedFling: offset != _offset, connection: Connection);
        try
        {
            route.AdvanceHorizontalFling();
            _active = true;
            return new(this, ui, route, clip, offset, unchecked(++_generation));
        }
        catch
        {
            route.Dispose();
            clip.Dispose();
            throw;
        }
    }

    /// <summary>Provides the current render offset and commits descendant movement when disposed.</summary>
    public readonly ref struct Scope
    {
        private readonly UiHorizontalScrollViewport _viewport;
        private readonly UiImmediateContext _ui;
        private readonly UiImmediateContext.ScrollContentViewportScope _route;
        private readonly UiControlClipScope _clip;
        private readonly double _initialOffset;
        private readonly int _generation;

        internal Scope(UiHorizontalScrollViewport viewport, UiImmediateContext ui,
            UiImmediateContext.ScrollContentViewportScope route, UiControlClipScope clip, double initialOffset, int generation)
            => (_viewport, _ui, _route, _clip, _initialOffset, _generation) =
                (viewport, ui, route, clip, initialOffset, generation);

        /// <summary>Current logical offset, including inherited motion advanced in this frame.</summary>
        public double Offset => _route.HorizontalOffsetOr(_initialOffset);

        public void Dispose()
        {
            if (_viewport is not { _active: true } || _viewport._generation != _generation)
                return;
            var old = _viewport._offset;
            _viewport._offset = Offset;
            _viewport._active = false;
            _route.Dispose();
            _clip.Dispose();
            if (_viewport._offset != old)
                _ui.RequestFrameAt(_ui.GetTime());
        }
    }
}

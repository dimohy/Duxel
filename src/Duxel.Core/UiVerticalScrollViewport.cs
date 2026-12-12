namespace Duxel.Core;

/// <summary>Lets an application lay out its own vertical scroll content and participate in nested scrolling.</summary>
public sealed class UiVerticalScrollViewport : IDisposable, IUiVerticalScrollNode
{
    private static long s_nextId;
    private readonly string _id = FormattableString.Invariant($"##VerticalScrollViewport{Interlocked.Increment(ref s_nextId)}");
    private readonly UiScrollOwner _owner = new();
    private UiVerticalContentScroll? _contentDrag;
    private float _offset, _maximum;
    private int _generation;
    private bool _active, _disposed;

    /// <summary>Callbacks that observe or consume movement and release velocity along the vertical route.</summary>
    public IUiNestedScrollConnection? Connection { get; init; }

    /// <summary>Distance from the top in logical pixels. Assign between render scopes to stop a fling started by this viewport.</summary>
    public float Offset
    {
        get => _offset;
        set
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_active)
                throw new InvalidOperationException("Set the offset outside the viewport's render scope.");
            if (!float.IsFinite(value) || value < 0)
                throw new ArgumentOutOfRangeException(nameof(value));
            _offset = value;
            if (_contentDrag is not null)
                _contentDrag.Fling = default;
        }
    }

    IUiVerticalScrollNode? IUiVerticalScrollNode.ScrollParent { get; set; }
    IUiNestedScrollConnection? IUiVerticalScrollNode.ScrollConnection => Connection;
    bool IUiVerticalScrollNode.ScrollEnabled => !_disposed;
    double IUiVerticalScrollNode.ScrollRange => _maximum;
    double IUiVerticalScrollNode.ScrollOffset { get => _offset; set => _offset = (float)value; }

    /// <summary>Clips descendants to <paramref name="bounds"/> and joins the vertical scroll route.</summary>
    /// <remarks>The caller places its content using <see cref="Scope.Offset"/> and supplies its own scrollbars or accessibility controls if needed.</remarks>
    public Scope Begin(UiImmediateContext ui, UiRect bounds, float maximum, bool allowMouseContentDrag = false)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(ui);
        if (ui.IsMeasuring || _active)
            throw new InvalidOperationException("A vertical viewport requires a single active render scope.");
        if (!float.IsFinite(bounds.X) || !float.IsFinite(bounds.Y) || !float.IsFinite(bounds.X + bounds.Width) ||
            !float.IsFinite(bounds.Y + bounds.Height) || bounds.Width < 0 || bounds.Height < 0)
            throw new ArgumentOutOfRangeException(nameof(bounds));
        if (!float.IsFinite(maximum) || maximum < 0)
            throw new ArgumentOutOfRangeException(nameof(maximum));

        _owner.Bind(ui, ui.ResolveViewportId(_id));
        var clip = ui.BeginControlClip(bounds);
        UiImmediateContext.VerticalNestingScope nesting = default;
        _active = true;
        try
        {
            var oldOffset = _offset;
            _maximum = maximum;
            _offset = Math.Min(_offset, maximum);
            var enabled = ui.CanContinueViewportDrag;
            var press = ui.IsVerticalContentPress(bounds, allowMouseContentDrag);
            var drag = UiVerticalContentScroll.Get(ref _contentDrag, this, _owner, ui, press);
            drag?.Advance(ui, oldOffset != _offset || ui.InterruptVerticalMotion(bounds));
            nesting = ui.BeginVerticalNesting(this, bounds, drag, press, enabled);
            var geometry = ui.BeginScrollContentViewport(bounds, bounds, UiScrollAxis.Vertical,
                _owner, 0, 0, rightToLeft: false, interruptedFling: false);
            return new(this, ui, clip, nesting, geometry, drag, press, enabled, ui.ViewportClickRevision,
                oldOffset, bounds, unchecked(++_generation));
        }
        catch
        {
            nesting.Dispose();
            clip.Dispose();
            _active = false;
            throw;
        }
    }

    /// <summary>Releases any captured gesture. Dispose after closing the viewport's render scope.</summary>
    public void Dispose()
    {
        if (_disposed)
            return;
        if (_active)
            throw new InvalidOperationException("End the viewport's render scope before disposing it.");
        _owner.Release();
        _contentDrag?.Cancel();
        _contentDrag = null;
        _disposed = true;
    }

    /// <summary>Contains the viewport's clipped render area and the current scroll offset.</summary>
    public readonly ref struct Scope
    {
        private readonly UiVerticalScrollViewport? _viewport;
        private readonly UiImmediateContext _ui;
        private readonly UiControlClipScope _clip;
        private readonly UiImmediateContext.VerticalNestingScope _nesting;
        private readonly UiImmediateContext.ScrollContentViewportScope _geometry;
        private readonly UiVerticalContentScroll? _drag;
        private readonly bool _press, _enabled;
        private readonly uint _clickRevision;
        private readonly float _oldOffset;
        private readonly UiRect _bounds;
        private readonly int _generation;

        internal Scope(UiVerticalScrollViewport viewport, UiImmediateContext ui, UiControlClipScope clip,
            UiImmediateContext.VerticalNestingScope nesting, UiImmediateContext.ScrollContentViewportScope geometry,
            UiVerticalContentScroll? drag, bool press, bool enabled, uint clickRevision, float oldOffset,
            UiRect bounds, int generation)
        {
            _viewport = viewport;
            _ui = ui;
            _clip = clip;
            _nesting = nesting;
            _geometry = geometry;
            _drag = drag;
            _press = press;
            _enabled = enabled;
            _clickRevision = clickRevision;
            _oldOffset = oldOffset;
            _bounds = bounds;
            _generation = generation;
        }

        /// <summary>Current logical scroll position, including motion advanced in this frame.</summary>
        public float Offset => _viewport?._offset ?? 0;

        public void Dispose()
        {
            if (_viewport is not { _active: true } viewport || viewport._generation != _generation)
                return;
            _geometry.Dispose();
            _nesting.Dispose();
            try
            {
                _drag?.End(_ui, _clickRevision, _press);
                if (_enabled && _ui.IsControlHovering(_bounds))
                    _ui.ApplyRoutedVerticalWheel(viewport, _nesting.Parent, viewport._offset, _ui.GetFrameHeight() * 3f);
                if (viewport.Connection is IUiVerticalScrollConnection observer)
                    observer.ContentOffsetChanged(viewport._offset);
                if (viewport._offset != _oldOffset)
                    _ui.RequestFrameAt(_ui.GetTime());
            }
            finally
            {
                _clip.Dispose();
                viewport._active = false;
            }
        }
    }
}

using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Shares Material app bar scroll behavior with an independently laid out viewport.</summary>
public sealed class Material3AppBarScrollBehavior
{
    public Material3AppBarScrollBehavior() : this(Material3AppBarScrollMode.EnterAlways) { }

    public Material3AppBarScrollBehavior(Material3AppBarScrollMode mode, Material3AppBarScrollOptions? options = null,
        bool reverseLayout = false, bool reducedMotion = false, Material3AppBarMotion motion = Material3AppBarMotion.FlingAndSnap,
        Material3AppBarAnimations? animations = null)
    {
        if (!Enum.IsDefined(mode))
            throw new ArgumentOutOfRangeException(nameof(mode));
        if (!Enum.IsDefined(motion))
            throw new ArgumentOutOfRangeException(nameof(motion));
        if (options?.TopState is { } top && ReferenceEquals(top, options.BottomState))
            throw new ArgumentException("Top and bottom app bars require distinct states.", nameof(options));
        animations?.Validate();
        ReverseLayout = reverseLayout;
        ContentPosition = options?.ContentPosition;
        State = new Material.AppBarScrollState(mode, hideBottom: true, reducedMotion, motion, animations,
            reverseLayout, options, standalone: true);
    }

    public Material3AppBarState TopState => State.TopPosition;
    public Material3AppBarState BottomState => State.BottomPosition;

    /// <summary>Attach to the viewport responsible for the nested scroll route.</summary>
    public IUiNestedScrollConnection Connection => State;

    internal Material.AppBarScrollState State { get; }
    internal bool ReverseLayout { get; }
    internal UiBinding<float>? ContentPosition { get; }
}

public static partial class Material
{
    /// <summary>Lets a top app bar follow an external scroll behavior in its own layout slot.</summary>
    public static UiWidget ConnectTopAppBar(UiWidget bar, Material3AppBarScrollBehavior behavior)
    {
        ArgumentNullException.ThrowIfNull(behavior);
        if (bar is not MaterialTopBar top)
            throw new ArgumentException("Pass a Material top app bar directly.", nameof(bar));
        behavior.TopState.ValidateAvailable();
        return new ConnectedAppBar(top, top, behavior.State);
    }

    /// <summary>Lets a bottom app bar hide and reappear in its own layout slot.</summary>
    public static UiWidget ConnectBottomAppBar(UiWidget bar, Material3AppBarScrollBehavior behavior)
    {
        ArgumentNullException.ThrowIfNull(bar);
        ArgumentNullException.ThrowIfNull(behavior);
        behavior.BottomState.ValidateAvailable();
        return new ConnectedAppBar(new BottomBarDragViewport(bar, behavior.State), null, behavior.State);
    }

    /// <summary>Creates a scroll view that can drive app bars placed elsewhere in the layout.</summary>
    public static UiWidget AppBarScrollView(UiWidget content, Material3AppBarScrollBehavior behavior, float? width = null,
        float? height = null, bool allowMouseContentDrag = false)
    {
        ArgumentNullException.ThrowIfNull(behavior);
        return CreateAppBarScrollViewport(content, behavior.State, behavior.ReverseLayout, allowMouseContentDrag,
            behavior.ContentPosition, width, height);
    }

    private static AppBarContentViewport CreateAppBarScrollViewport(UiWidget content, AppBarScrollState state,
        bool reverseLayout, bool allowMouseContentDrag, UiBinding<float>? contentPosition, float? width = null, float? height = null)
    {
        var view = new UiScrollView(content, new UiScrollOptions(Width: width, Height: height)
        {
            ReverseVertical = reverseLayout
        }) { NestedScrollConnection = state };
        return new AppBarContentViewport(view, state, allowMouseContentDrag, contentPosition);
    }

    private sealed class ConnectedAppBar : UiMultiChildWidget
    {
        private readonly UiWidget _bar;
        private readonly MaterialTopBar? _top;
        private readonly AppBarScrollState _state;
        private bool Bottom => _top is null;

        internal ConnectedAppBar(UiWidget bar, MaterialTopBar? top, AppBarScrollState state) : base([bar])
        {
            _bar = bar;
            _top = top;
            _state = state;
            _state.AttachBar(Bottom, RequestFrame);
            if (_top is not null)
                _top.ScrollState = _state;
        }

        protected override UiVector2 MeasureContent(UiControlContext context)
        {
            _state.ObserveTouchExploration(context.Immediate);
            var full = MeasureFull(context, out var limit);
            var hidden = Bottom ? _state.BottomHidden : _state.TopHidden;
            return context.ConstrainToLayout(full with { Y = full.Y - MathF.Min(hidden, limit) });
        }

        private UiVector2 MeasureFull(UiControlContext context, out float limit)
        {
            var available = context.LayoutConstraints;
            var full = context.MeasureConstrained(_bar, new(available.MinWidth, available.MaxWidth, 0, float.PositiveInfinity));
            var minimum = 0f;
            _top?.FullHeight(context, full.X, out minimum);
            limit = MathF.Max(0, full.Y - minimum);
            return full;
        }

        protected override void RenderControl(UiImmediateContext ui)
        {
            var context = new UiControlContext(ui);
            _state.ObserveTouchExploration(ui);
            var full = MeasureFull(context, out var limit);
            var previousHidden = Bottom ? _state.BottomHidden : _state.TopHidden;
            _state.Configure(Bottom ? null : limit, Bottom ? limit : null);
            _state.ReadHeightBindings(top: !Bottom, bottom: Bottom);
            _state.Sample(ui, context.Theme, top: !Bottom, bottom: Bottom);
            var hidden = Bottom ? _state.BottomHidden : _state.TopHidden;
            if (previousHidden != hidden)
                ui.RequestFrameAt(ui.GetTime());
            var size = context.ConstrainToLayout(full with { Y = full.Y - hidden });
            var origin = ui.AllocateLayoutBox(size);
            var viewport = new UiRect(origin.X, origin.Y, size.X, size.Y);
            using (context.Clip(viewport))
            {
                var box = Bottom ? viewport with { Height = full.Y } : viewport;
                ui.RenderParentDataChild(_bar, null, box, viewport);
            }
            _state.WriteHeightBindings(top: !Bottom, bottom: Bottom);
            ui.FinishLayoutBox(origin, size);
        }

        private protected override void ReleaseOwnedResources()
        {
            _state.DetachBar(Bottom);
            base.ReleaseOwnedResources();
        }
    }
}

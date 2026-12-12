using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Exposes the search bar's signed offset and the list's logical position.</summary>
[UiDslOptions]
public sealed record Material3SearchBarScrollOptions(Material3AppBarState? State = null,
    UiBinding<float>? ScrollOffset = null, UiBinding<float>? ContentPosition = null, UiBinding<bool>? CanScroll = null)
{
    internal Material3AppBarScrollOptions ToAppBarOptions() => new(TopState: State,
        TopHeightOffset: ScrollOffset, ContentPosition: ContentPosition, TopCanScroll: CanScroll);
}

/// <summary>Connects an enter-always search bar to content in an independent viewport.</summary>
public sealed class Material3SearchBarScrollBehavior
{
    public Material3SearchBarScrollBehavior() : this(null) { }

    public Material3SearchBarScrollBehavior(Material3SearchBarScrollOptions? options, bool reverseLayout = false,
        bool reducedMotion = false, Material3AppBarAnimation? animation = null)
    {
        animation?.Validate();
        ContentPosition = options?.ContentPosition;
        ReverseLayout = reverseLayout;
        State = new(Material3AppBarScrollMode.EnterAlways, hideBottom: false, reducedMotion,
            Material3AppBarMotion.FlingAndSnap, new(Top: animation), reverseLayout, options?.ToAppBarOptions(),
            standalone: true, search: true);
    }

    public Material3AppBarState ScrollState => State.TopPosition;
    public float OverlappedFraction => State.SearchOverlap;
    public IUiNestedScrollConnection Connection => State;

    internal Material.AppBarScrollState State { get; }
    internal UiBinding<float>? ContentPosition { get; }
    internal bool ReverseLayout { get; }
}

public static partial class Material
{
    /// <summary>Connects an AppBarWithSearch and its content using the enter-always search bar behavior.</summary>
    public static UiWidget ScrollableSearchAppBar(UiWidget bar, UiWidget content,
        Material3SearchBarScrollOptions? options = null, float height = 360, bool reverseLayout = false,
        bool reducedMotion = false, bool allowMouseContentDrag = false, Material3AppBarAnimation? animation = null)
    {
        animation?.Validate();
        return CreateScrollableAppBars(bar, content, Material3AppBarScrollMode.EnterAlways, height,
            Material3AppBarMotion.FlingAndSnap, new(Top: animation), null,
            hideBottomBarOnScroll: false, reducedMotion, allowMouseContentDrag, reverseLayout, options?.ToAppBarOptions(),
            search: true);
    }

    /// <summary>Applies search scrolling to an AppBarWithSearch in its own layout slot.</summary>
    public static UiWidget ConnectSearchAppBar(UiWidget bar, Material3SearchBarScrollBehavior behavior)
    {
        ArgumentNullException.ThrowIfNull(behavior);
        if (bar is not MaterialTopBar { IsSearchBar: true } top)
            throw new ArgumentException("Pass an AppBarWithSearch directly.", nameof(bar));
        behavior.ScrollState.ValidateAvailable();
        return new ConnectedAppBar(top, top, behavior.State);
    }

    /// <summary>Creates a scroll view that can drive a search app bar placed elsewhere.</summary>
    public static UiWidget SearchAppBarScrollView(UiWidget content, Material3SearchBarScrollBehavior behavior,
        float? width = null, float? height = null, bool allowMouseContentDrag = false)
    {
        ArgumentNullException.ThrowIfNull(behavior);
        return CreateAppBarScrollViewport(content, behavior.State, behavior.ReverseLayout, allowMouseContentDrag,
            behavior.ContentPosition, width, height);
    }
}

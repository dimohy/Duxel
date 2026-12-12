namespace Duxel.Core;

public static partial class Dux
{
    /// <summary>Builds the selected page and disposes the previous page when selection changes.
    /// Keep values that should survive navigation in state owned by the parent view.</summary>
    public static UiWidget PageSwitch(UiState<int> selected, params Func<UiWidget>[] pages)
        => PageSwitch(selected, static index => index, pages);

    internal static UiWidget PageSwitch<T>(UiState<T> selected, Func<T, int> index, params Func<UiWidget>[] pages)
    {
        ArgumentNullException.ThrowIfNull(selected);
        return new UiPageSwitch(context => index(context.Watch(selected)), pages);
    }
}

internal sealed class UiPageSwitch : UiWidget
{
    private readonly Func<UiBuildContext, int> _selectedIndex;
    private readonly Func<UiWidget>[] _pages;
    private readonly string[] _keys;
    private UiWidget? _preparedPage;
    private object? _preparedResources;
    private int _preparedFrame;

    internal UiPageSwitch(Func<UiBuildContext, int> selectedIndex, Func<UiWidget>[] pages)
    {
        ArgumentNullException.ThrowIfNull(pages);
        if (pages.Length == 0 || Array.Exists(pages, static page => page is null))
            throw new ArgumentException("Supply a factory for each page.", nameof(pages));
        _selectedIndex = selectedIndex;
        _pages = (Func<UiWidget>[])pages.Clone();
        _keys = new string[pages.Length];
        for (var i = 0; i < _keys.Length; i++)
            _keys[i] = FormattableString.Invariant($"page-{i}");
    }

    protected override IUiView Build(UiBuildContext context)
    {
        var selected = _selectedIndex(context);
        if ((uint)selected >= (uint)_pages.Length)
            throw new InvalidOperationException($"Page index {selected} is outside the configured page range.");
        return context.Child(_keys[selected], _pages[selected]);
    }

    protected override UiVector2 MeasureContent(UiControlContext context)
        => context.MeasureConstrained(PreparePage(context), context.HasBoxConstraints
            ? context.LayoutConstraints : UiBoxConstraints.Loose(context.AvailableSize));

    protected override void RenderContent(UiImmediateContext ui) => PreparePage(new(ui)).Render(ui);

    private UiWidget PreparePage(UiControlContext context)
    {
        var resources = context.LayoutMeasurementKey.Resources;
        if (_preparedPage is { } page && ReferenceEquals(_preparedResources, resources) && _preparedFrame == context.LayoutFrame)
            return page;

        // A preceding sibling can change selection while rendering. Keep using the page that was
        // measured for this allocation and consume the new selection on the next layout pass.
        _preparedPage = (UiWidget)PrepareBuiltContent();
        _preparedFrame = context.LayoutFrame;
        _preparedResources = resources;
        return _preparedPage;
    }

    private protected override void ReleaseOwnedResources()
    {
        _preparedPage = null;
        _preparedResources = null;
        base.ReleaseOwnedResources();
    }
}

using Duxel.Core;

namespace Duxel.Gallery;

internal sealed class GuidancePage(bool tour) : IObserverPage, IObserverNaturalPage, IGallerySourcePage
{
    private UiWidget? _root;
    private IGallerySample[]? _samples;
    private UiWidget Root => _root ??= Create();
    public string Title => tour ? nameof(Fluent.TeachingPopover) : nameof(Fluent.InfoButton);
    public string Description => tour
        ? "Follow the guide, go back a step or dismiss it with Escape."
        : "Open the information icon for a short explanation without leaving the page.";
    public IReadOnlyList<IGallerySample> Samples { get { _ = Root; return _samples!; } }
    UiWidget IObserverNaturalPage.MeasureRoot => Root;
    public void Render(UiImmediateContext ui) => Root.Render(ui);
    public void Dispose() => _root?.Dispose();

    private UiWidget Create()
    {
        if (!tour)
        {
            var info = GallerySample.Create(() => Fluent.InfoButton(GalleryText.Get("Show more information"),
                new UiFluentWrappedText(GalleryText.Get("The last two digits of the color code set the opacity."))),
                layout: icon => Dux.Wrap(new(Spacing: 6, CrossAlignment: UiWrapCrossAlignment.Center),
                    Fluent.Text(Text.Body1, GalleryText.Get("Opacity")), icon));
            _samples = [info];
            return info;
        }
        var guide = GallerySample.Create(() => Fluent.TeachingPopover(GalleryText.Get("Explore the gallery"),
            new UiTeachingStep[]
            {
                new(GalleryText.Get("Find a control"), GalleryText.Get("Type a component name in the search box on the left.")),
                new(GalleryText.Get("Try the example"), GalleryText.Get("Change a value and watch the example code update.")),
                new(GalleryText.Get("Reuse the code"), GalleryText.Get("Use the copy button in the top corner of the code block."))
            }, new(DismissLabel: GalleryText.Get("Dismiss"), BackLabel: GalleryText.Get("Go back"),
                NextLabel: GalleryText.Get("Next step"), DoneLabel: GalleryText.Get("Done"))));
        var desktop = GallerySample.Create(() => Fluent.TeachingPopover(GalleryText.Get("Open beside the window"),
            new UiTeachingStep[]
            {
                new(GalleryText.Get("Window edge"), GalleryText.Get("The guide can extend beyond the app window.")),
                new(GalleryText.Get("Screen edge"), GalleryText.Get("If the guide reaches the screen edge, it opens on the other side."))
            }, new(DismissLabel: GalleryText.Get("Dismiss"), BackLabel: GalleryText.Get("Go back"),
                NextLabel: GalleryText.Get("Next step"), DoneLabel: GalleryText.Get("Done"),
                Popover: new UiPopoverOptions(Width: 248, WithArrow: true,
                    Positioning: new() { Position = UiPopupPosition.After }) { Viewport = UiPopoverViewport.WorkArea })),
            layout: trigger => Dux.Align(trigger, new UiAlignment(1, 0), heightFactor: 1));
        _samples = [guide, desktop];
        return Dux.Column(new(Spacing: 12, MainAxisSize: UiMainAxisSize.Min),
            guide, Fluent.Text(Text.Subtitle1, GalleryText.Get("Beyond the window")),
            new UiFluentWrappedText(GalleryText.Get("On Windows, leave room to the right of the gallery and try the button below.")),
            desktop);
    }
}

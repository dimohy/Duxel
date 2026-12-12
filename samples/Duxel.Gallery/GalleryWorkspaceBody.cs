using Duxel.Core;

namespace Duxel.Gallery;

/// <summary>Commit a new arrangement before measurement, never halfway through painting the old one.</summary>
internal sealed class GalleryWorkspaceBody(float breakpoint, Func<bool, UiWidget> create) : UiWidget
{
    private readonly UiState<(bool Stacked, int Revision)> _frame = new(default);
    private int _revision;

    internal void InvalidateView()
    {
        _revision++;
        RequestRebuild();
    }
    internal void Prepare(UiImmediateContext ui) => _frame.Value = (ui.GetContentRegionAvail().X < breakpoint, _revision);

    protected override IUiView Build(UiBuildContext context)
    {
        var (stacked, revision) = context.Watch(_frame);
        return context.Child($"workspace-{stacked}-{revision}", () => create(stacked));
    }

    internal static UiWidget Columns(bool stacked, UiWidget list, UiWidget details, float listWidth) => stacked
        ? Dux.Column(new(Spacing: 16, MainAxisSize: UiMainAxisSize.Min, CrossAxisAlignment: UiCrossAxisAlignment.Stretch), list, details)
        : Dux.Row(new(Spacing: 18, CrossAxisAlignment: UiCrossAxisAlignment.Start),
            Dux.SizedBox(list, width: listWidth), Dux.Expanded(details));
}

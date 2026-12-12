using Duxel.Core;

namespace Duxel.Material3;

public static partial class Material
{
    private static UiWidget CreateBoundDockedSearch(string label, UiBinding<string> value, UiBinding<bool> expanded, UiWidget results,
        Action? onSearch, string? placeholder, float width, float resultsHeight, float gap, string clearLabel,
        MaterialSearchPresentation presentation)
    {
        var state = new Material3SearchBarState(expanded);
        var input = SearchInputField(state, label, value, onSearch, placeholder, width, clearLabel);
        return CreateBoundDockedSearch(label, input, state, results, presentation, resultsHeight, gap, reducedMotion: false);
    }

    private static UiWidget CreateBoundDockedSearch(string label, UiWidget input, Material3SearchBarState state, UiWidget results,
        MaterialSearchPresentation presentation, float resultsHeight, float gap, bool reducedMotion)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (ReferenceEquals(input, results))
            throw new ArgumentException("The search input and results must be different widgets.", nameof(results));
        var placement = new BoundSearchInputPlacement(input);
        var anchor = SearchBar(state, new BoundSearchInputSlot(placement, expanded: false));
        var overlay = CreateSearchTransition(label, new BoundSearchInputSlot(placement, expanded: true), state, results,
            "Close", reducedMotion, presentation, SearchResultsHeightLimit(resultsHeight), gap, keepAnchorSize: true);
        return new BoundDockedSearch(input, anchor, overlay, placement);
    }

    private sealed class BoundDockedSearch(UiWidget input, UiWidget anchor, SearchTransitionDrawer overlay,
        BoundSearchInputPlacement placement) : UiMultiChildWidget([input, anchor, overlay])
    {
        protected override UiVector2 MeasureContent(UiControlContext context)
            => context.MeasureConstrained(anchor, context.LayoutConstraints);

        protected override void RenderControl(UiImmediateContext ui)
        {
            placement.IdentityPrefix = ui.WidgetIdentityPrefix;
            overlay.Advance(ui);
            placement.Expanded = overlay.PresentsEditor;
            if (!placement.Expanded && overlay.IsOpen)
                overlay.Render(ui);
            var wasRequested = overlay.WantsEditor;
            anchor.Render(ui);
            if (placement.Expanded)
                overlay.Render(ui);
            else if (!wasRequested && overlay.WantsEditor)
                ui.RequestFrameAt(ui.GetTime());
        }
    }

    private sealed class BoundSearchInputPlacement(UiWidget input)
    {
        internal UiWidget Input { get; } = input;
        internal string IdentityPrefix { get; set; } = "";
        internal bool Expanded { get; set; }
    }

    // Both slots measure the input, but the owner renders it through only one slot per pass.
    private sealed class BoundSearchInputSlot(BoundSearchInputPlacement placement, bool expanded) : UiControlWidget
    {
        protected override UiVector2 MeasureContent(UiControlContext context)
            => context.MeasureConstrained(placement.Input, context.LayoutConstraints);

        protected override void RenderControl(UiImmediateContext ui)
        {
            if (placement.Expanded == expanded)
            {
                ui.PushWidgetIdentityPrefix(placement.IdentityPrefix);
                try { placement.Input.Render(ui); }
                finally { ui.PopID(); }
                return;
            }

            var size = MeasureContent(new(ui));
            var origin = ui.AllocateLayoutBox(size);
            ui.FinishLayoutBox(origin, size);
        }
    }
}

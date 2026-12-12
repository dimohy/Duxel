namespace Duxel.Core;

/// <summary>Two owned widgets in a bounded area with a draggable, keyboard-accessible divider.</summary>
public sealed class UiSplitView : UiArrangedChildrenWidget
{
    public string Label { get; }
    public UiBinding<float> Ratio { get; }
    public UiSplitterOptions Options { get; }

    public UiSplitView(string label, UiBinding<float> ratio, UiWidget first, UiWidget second, UiSplitterOptions options)
        : base(Validate(label, ratio, first, second, options))
    {
        Label = label;
        Ratio = ratio;
        Options = options;
    }

    private static UiWidget[] Validate(string label, UiBinding<float> ratio, UiWidget first, UiWidget second, UiSplitterOptions options)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentNullException.ThrowIfNull(ratio);
        options.Validate();
        return [first, second];
    }

    protected override UiVector2 ArrangeChildren(UiControlContext context, Span<UiRect> bounds)
    {
        var limits = context.LayoutConstraints.Validate();
        if (!float.IsFinite(limits.MaxWidth) || !float.IsFinite(limits.MaxHeight))
            throw new InvalidOperationException("SplitView needs a bounded width and height. Supply the missing extent with Dux.SizedBox.");
        var split = UiSplitLayout.Measure(new(0, 0, limits.MaxWidth, limits.MaxHeight), Ratio.Value, Options);
        bounds[0] = split.First;
        bounds[1] = split.Second;
        for (int i = 0; i < 2; i++)
            context.MeasureParentDataChild(Children[i], null, UiBoxConstraints.Tight(new(bounds[i].Width, bounds[i].Height)));
        return new(limits.MaxWidth, limits.MaxHeight);
    }

    protected override void RenderArrangedChildren(UiImmediateContext ui, ReadOnlySpan<UiRect> layout, UiRect root)
    {
        float previous = Ratio.Value, next = previous;
        var split = ui.Splitter(PrimaryInputId(Label), Label, root, ref next, Options);
        if (next != previous)
            Ratio.Value = next;

        // The pointer can move between measurement and paint. Use this frame's slots for hit testing too.
        Span<UiRect> current = stackalloc UiRect[2];
        current[0] = split.First with { X = 0, Y = 0 };
        current[1] = split.Second with { X = split.Second.X - root.X, Y = split.Second.Y - root.Y };
        base.RenderArrangedChildren(ui, current, root);
    }
}

public static partial class Dux
{
    /// <summary>Splits a finite layout box into adjacent panes. The binding holds the first pane's share.</summary>
    public static UiSplitView SplitView(string label, UiBinding<float> ratio, UiWidget first, UiWidget second, UiSplitterOptions options)
        => new(label, ratio, first, second, options);
}

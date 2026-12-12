namespace Duxel.Core;

/// <summary>First and last text baselines measured from the top of a widget's allocation.</summary>
public readonly record struct UiTextBaselines(float? First, float? Last)
{
    internal UiTextBaselines Translate(float y) => new(First + y, Last + y);
}

public readonly partial struct UiControlContext
{
    /// <summary>True when the parent requests text alignment lines along with size.</summary>
    public bool MeasuresTextBaselines => _ui.MeasuresTextBaselines;

    /// <summary>Measures size and text alignment lines under the same constraints.</summary>
    public UiVector2 MeasureConstrained(UiWidget widget, UiBoxConstraints constraints, out UiTextBaselines baselines)
        => widget.MeasureConstrained(_ui, constraints, out baselines);

    /// <summary>Supplies text alignment lines for the widget currently being measured.</summary>
    public void SetMeasuredTextBaselines(UiTextBaselines baselines) => _ui.SetMeasuredTextBaselines(baselines);
}

public sealed partial class UiImmediateContext
{
    private UiTextBaselines _measuredTextBaselines;
    internal bool MeasuresTextBaselines { get; private set; }

    internal void SetMeasuredTextBaselines(UiTextBaselines baselines)
    {
        if (!MeasuresTextBaselines)
            return;
        if (baselines.First is { } first && !float.IsFinite(first) ||
            baselines.Last is { } last && !float.IsFinite(last))
            throw new ArgumentOutOfRangeException(nameof(baselines));
        _measuredTextBaselines = baselines;
    }
}

using Duxel.Core;

namespace Duxel.Samples;

internal sealed class DemoTextClassification(params UiTextProcessingAction[] actions) : IUiSmartTextClassificationProvider
{
    private const string Location = "North Square";
    internal const string Example = "Meet at North Square tomorrow.";

    public ValueTask<UiSmartTextClassification?> ClassifyTextAsync(UiSmartTextSelectionRequest request, bool suggestSelection,
        CancellationToken cancellationToken)
    {
        var start = request.Text.IndexOf(Location, StringComparison.Ordinal);
        var end = start + Location.Length;
        var first = Math.Min(request.Selection.Start, request.Selection.End);
        var last = Math.Max(request.Selection.Start, request.Selection.End);
        if (start < 0 || first == last || first < start || last > end)
            return ValueTask.FromResult<UiSmartTextClassification?>(null);
        if (first == start && last == end)
            return ValueTask.FromResult<UiSmartTextClassification?>(new(Actions: actions));
        return ValueTask.FromResult<UiSmartTextClassification?>(suggestSelection ? new(new(start, end), actions) : null);
    }
}

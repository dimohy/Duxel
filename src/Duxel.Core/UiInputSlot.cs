namespace Duxel.Core;

/// <summary>An owned keyed widget with an explicit slot allocation. Match the child's size to this allocation.</summary>
public readonly record struct UiInputSlot(string Key,UiWidget Content,UiVector2 Size)
{
    internal void Validate()
    {
        ArgumentException.ThrowIfNullOrEmpty(Key);ArgumentNullException.ThrowIfNull(Content);
        if(!float.IsFinite(Size.X)||!float.IsFinite(Size.Y)||Size.X<=0||Size.Y<=0)throw new ArgumentOutOfRangeException(nameof(Size));
    }
}
internal abstract class UiInputChildren
{
    internal UiInputSlot? Before,After;

    internal static void Validate(UiInputSlot? before, UiInputSlot? after, bool supportsChildren)
    {
        before?.Validate();
        after?.Validate();
        if ((before.HasValue || after.HasValue) && !supportsChildren)
            throw new NotSupportedException("This input presentation does not support child slots.");
        if (before is { } first && after is { } second && (first.Key == second.Key || ReferenceEquals(first.Content, second.Content)))
            throw new InvalidOperationException("Input slots require distinct keys and widget instances.");
    }
}

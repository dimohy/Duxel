using System.Runtime.InteropServices;

namespace Duxel.Core;

internal sealed partial class UiDamageTracker
{
    internal void CompareDamageCommands(List<UiDamageCommand> previous, List<UiDamageCommand> current, ref UiRepaintRegions dirty)
    {
        var first = 0;
        var beforeEnd = previous.Count;
        var afterEnd = current.Count;
        while (first < beforeEnd && first < afterEnd && EquivalentDamageSnapshot(previous[first], current[first]))
            first++;
        // Insertions must not shift the identity of an unchanged suffix.
        while (beforeEnd > first && afterEnd > first && EquivalentDamageSnapshot(previous[beforeEnd - 1], current[afterEnd - 1]))
        {
            beforeEnd--;
            afterEnd--;
        }

        int i = first, j = first;
        if (_sparseDamageEnabled)
        {
            while (i < beforeEnd && j < afterEnd)
            {
                var before = previous[i];
                var after = current[j];
                if (!EquivalentDamageSnapshot(before, after))
                {
                    // A popup can insert a run between two unrelated changes.
                    // Match only identical commands, in order, so that a shifted
                    // but otherwise untouched panel stays out of the repair.
                    if (before.Bounds != after.Bounds)
                    {
                        int delta = (afterEnd - j) - (beforeEnd - i);
                        int next = FindDamageMatch(before, current, j, afterEnd, delta);
                        if (next > j)
                        {
                            while (j < next)
                                IncludeDamageBounds(ref dirty, current[j++].Bounds);
                            continue;
                        }
                        next = FindDamageMatch(after, previous, i, beforeEnd, -delta);
                        if (next > i)
                        {
                            while (i < next)
                                IncludeDamageBounds(ref dirty, previous[i++].Bounds);
                            continue;
                        }
                    }
                    IncludeChangedDamage(before, after, ref dirty);
                }
                i++;
                j++;
            }
        }
        for (; i < beforeEnd; i++)
            IncludeDamageBounds(ref dirty, previous[i].Bounds);
        for (; j < afterEnd; j++)
            IncludeDamageBounds(ref dirty, current[j].Bounds);
    }

    private static int FindDamageMatch(UiDamageCommand target, List<UiDamageCommand> commands, int start, int end, int delta)
    {
        // Test the net shift first, then a bounded window for local edits.
        // Never scan the full remaining list per changed command.
        const int lookAhead = 8;
        if (delta > lookAhead && Matches(target, commands[start + delta]))
            return start + delta;
        int limit = Math.Min(end - start - 1, lookAhead);
        for (int step = 1; step <= limit; step++)
            if (Matches(target, commands[start + step]))
                return start + step;
        return -1;

        static bool Matches(UiDamageCommand a, UiDamageCommand b) =>
            a.Bounds == b.Bounds && EquivalentDamageSnapshot(a, b);
    }

    private void IncludeChangedDamage(UiDamageCommand before, UiDamageCommand after, ref UiRepaintRegions dirty)
    {
        if (before.ProjectedPlane is null && after.ProjectedPlane is null
            && TryGetPrimitiveDamage(before, after, ref dirty))
            return;
        IncludeDamageBounds(ref dirty, before.Bounds);
        IncludeDamageBounds(ref dirty, after.Bounds);
    }

    private static bool EquivalentDamageCommand(in UiDrawCommand before, in UiDrawCommand after, bool streamed)
    {
        bool sameData = ReferenceEquals(before.UserData, after.UserData)
            || before.UserData is UiSystemControlVisual control && control.Equals(after.UserData);
        if (!sameData && (before.UserData is not UiBackdropFilterDraw a ||
            after.UserData is not UiBackdropFilterDraw b || !SameBackdrop(a, b)))
            return false;
        if (sameData && (!streamed || (before.IndexOffset == after.IndexOffset && before.VertexOffset == after.VertexOffset)))
            return before.Equals(after);

        // Each filter can have a new parameter block with the same contents.
        // Only streamed geometry may also move within the buffers.
        var aligned = before with
        {
            UserData = after.UserData,
            IndexOffset = streamed ? after.IndexOffset : before.IndexOffset,
            VertexOffset = streamed && before.Kind == UiDrawCommandKind.Triangles ? after.VertexOffset : before.VertexOffset
        };
        return aligned.Equals(after);
    }

    private static bool EquivalentDamageIndices(ReadOnlySpan<byte> before, uint beforeOrigin, ReadOnlySpan<byte> after, uint afterOrigin)
    {
        if (beforeOrigin == afterOrigin)
            return before.SequenceEqual(after);
        if (before.Length != after.Length)
            return false;
        var left = MemoryMarshal.Cast<byte, uint>(before);
        var right = MemoryMarshal.Cast<byte, uint>(after);
        for (var i = 0; i < left.Length; i++)
            if (left[i] - beforeOrigin != right[i] - afterOrigin)
                return false;
        return true;
    }

    internal static bool EquivalentDamageSnapshot(UiDamageCommand before, UiDamageCommand after)
    {
        if (ReferenceEquals(before, after))
            return true;
        return before.Key == after.Key && before.Revision == after.Revision
            && before.RetainedCommandRevision == after.RetainedCommandRevision
            && before.WidgetTransform == after.WidgetTransform && before.ProjectedPlane == after.ProjectedPlane
            && before.TextureRevision == after.TextureRevision && before.SecondaryTextureRevision == after.SecondaryTextureRevision
            && EquivalentDamageCommand(before.Command, after.Command, before.Key is null)
            && before.Geometry.AsSpan(0, before.GeometryLength).SequenceEqual(after.Geometry.AsSpan(0, after.GeometryLength))
            && EquivalentDamageIndices(before.Indices.AsSpan(0, before.IndexLength), before.IndexOrigin, after.Indices.AsSpan(0, after.IndexLength), after.IndexOrigin)
            && before.PaintMaskCount == after.PaintMaskCount
            && before.PaintMasks.AsSpan(0, before.PaintMaskCount).SequenceEqual(after.PaintMasks.AsSpan(0, after.PaintMaskCount));
    }
}

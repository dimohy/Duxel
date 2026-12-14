using Duxel.Core;
using System.Numerics;

internal static class FrameSubmissionTests
{
    internal static void Run(Action<bool, string> check)
    {
        var builder = new UiDrawListBuilder(new(0, 0, 200, 100));
        builder.Split(2);
        builder.AddTriangleFilled(new(5, 5), new(10, 5), new(5, 10), new(0xffffffff), new(2));
        builder.SetCurrentChannel(1);
        builder.AddRectFilled(new(15, 15, 30, 30), new(0xffffffff), new(2));
        builder.MergeChannelsAsDrawLists();
        using var source = new UiDrawData(new(200, 100), default, new(1, 1), 3, 3, builder.Build(),
            UiPooledList<UiTextureUpdate>.FromArray([])) { DrawDataFrameId = 1 };
        var triangle = source.DrawLists[0];
        check(source.DrawLists.Count == 2 && triangle.RectFilledPrimitives is null && triangle.CircleFilledPrimitives is null
            && source.DrawLists[1].RectFilledPrimitives?.Count == 1 && source.DrawLists[1].CircleFilledPrimitives is null,
            "channel flush transfers only the primitive streams used by each list");

        CheckFrameFeatures(source, check);
        CheckBatchOrder(triangle, check);

        builder.Split(2);
        builder.AddRectFilled(new(5, 5, 10, 10), new(0xffffffff), new(2));
        builder.AddRectFilled(new(20, 5, 10, 10), new(0xffffffff), new(2));
        builder.MergeChannelsAsDrawLists();
        using var rectangles = new UiDrawData(default, default, default, 0, 0, builder.Build(),
            UiPooledList<UiTextureUpdate>.FromArray([]));
        var first = rectangles.DrawLists[0];
        check(first.RectFilledPrimitives?.Count == 2 && first.Commands.Count == 1
            && first.Commands[0].ElementCount == 2 && first.Commands[0].Bounds == new UiRect(5, 5, 25, 10),
            "merging on channel zero commits deferred primitive counts and bounds before transferring commands");

        builder.Append(first, opacity: 0.5f);
        builder.AddRectFilled(new(35, 5, 10, 10), new(0xffffffff), new(2));
        builder.Split(2);
        builder.SetCurrentChannel(1);
        builder.AddCallback(static (_, _) => { });
        builder.Merge();
        using var merged = new UiDrawData(default, default, default, 0, 0, builder.Build(),
            UiPooledList<UiTextureUpdate>.FromArray([]));
        var cmds = merged.DrawLists[0].Commands;
        check(cmds.Count == 3 && cmds[0].Opacity == 0.5f && cmds[0].ElementCount == 2
            && cmds[1].Opacity == 1 && cmds[1].ElementCount == 1 && cmds[2].Callback is not null,
            "appended opacity cannot leak into the next rectangle and callback-only channels keep their order");
    }

    private static void CheckFrameFeatures(UiDrawData source, Action<bool, string> check)
    {
        check(source.GetCommandFeatures(out var sprites) == UiDrawCommandFeatures.None && sprites == 0,
            "a stamped ordinary frame reports no special commands");
        var commands = UiPooledList<UiDrawCommand>.FromArray([
            new(default, default, 0, 6, (uint)UiRectGeometryVariant.Sprite, Kind: UiDrawCommandKind.RectFilledPrimitives),
            new(default, default, 0, 0, 0, Callback: static (_, _) => { })
        ]);
        var lists = UiPooledList<UiDrawList>.FromArray([source.DrawLists[0] with { Commands = commands, OwnsBuffers = false }]);
        try
        {
            var replacement = source with { DrawLists = lists };
            check(replacement.GetCommandFeatures(out sprites) == UiDrawCommandFeatures.Callbacks && sprites == 3
                && replacement.GetCommandFeatures(out sprites) == UiDrawCommandFeatures.Callbacks && sprites == 3
                && source.GetCommandFeatures() == UiDrawCommandFeatures.None,
                "record copies with new lists independently cache both feature flags and sprite count");
            commands.AsWritableSpan()[1] = default;
            var next = replacement with { DrawDataFrameId = 2 };
            check(next.GetCommandFeatures(out sprites) == UiDrawCommandFeatures.None && sprites == 3,
                "a new frame ID rescans reused command storage");
            var unstamped = next with { DrawDataFrameId = 0 };
            _ = unstamped.GetCommandFeatures();
            commands.AsWritableSpan()[0] = default;
            check(unstamped.GetCommandFeatures(out sprites) == UiDrawCommandFeatures.None && sprites == 0,
                "an unstamped frame never caches caller-owned command contents");
        }
        finally
        {
            lists.Return();
            commands.Return();
        }
    }

    private static void CheckBatchOrder(UiDrawList triangle, Action<bool, string> check)
    {
        // More distinct groups than the retained cache can lend in one frame.
        var lists = new List<UiDrawList>();
        for (var group = 0; group < 40; group++)
        {
            lists.Add(triangle with { OwnsBuffers = false });
            var scene = new UiLayer3D(Matrix4x4.Identity) { DepthScopeId = group + 1 };
            for (var member = 0; member < 2; member++)
                lists.Add(triangle with { OwnsBuffers = false, StaticGeometryKey = $"pair-{group}-{member}", Scene3D = scene });
        }
        lists.Add(triangle with { OwnsBuffers = false });
        using var data = new UiDrawData(new(200, 100), default, new(1, 1), lists.Count * 3, lists.Count * 3,
            UiPooledList<UiDrawList>.FromArray(lists.ToArray()), UiPooledList<UiTextureUpdate>.FromArray([]));
        using var batcher = new UiRetainedLayerBatcher();
        for (var pass = 0; pass < 2; pass++)
        {
            using var frame = batcher.Prepare(data);
            var output = frame.DrawData.DrawLists;
            var source = 0;
            var ordered = true;
            foreach (var list in output.AsSpan())
            {
                if (source >= lists.Count || list.Scene3D != lists[source].Scene3D) { ordered = false; break; }
                if (ReferenceEquals(list, lists[source])) source++;
                else
                {
                    ordered &= source % 3 == 1 && list.Vertices.Count == 6 && list.Indices.Count == 6;
                    source += 2;
                }
            }
            check(ordered && source == lists.Count && batcher.BatchedSourceLists == 64
                && output.Count == lists.Count - 32 && batcher.RebuiltGroups == (pass == 0 ? 32 : 0),
                $"batch pass {pass} preserves unbatched gaps, cache overflow and the final list in source order");
        }
    }
}

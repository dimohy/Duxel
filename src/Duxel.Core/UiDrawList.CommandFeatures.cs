namespace Duxel.Core;

[Flags]
public enum UiDrawCommandFeatures { None = 0, Callbacks = 1, GpuParticles = 2, Mesh = 4 }

internal sealed record UiCommandFeaturesSnapshot(ulong Stamp, int Count, UiDrawCommandFeatures Features, int Sprites);

public sealed partial record class UiDrawList
{
    /// <summary>Finds special commands. Nonzero CommandStateStamp permits reuse across immutable retained views.</summary>
    public UiDrawCommandFeatures GetCommandFeatures() => GetCommandFeatures(out _);

    internal UiDrawCommandFeatures GetCommandFeatures(out int sprites)
    {
        var stamp = CommandStateStamp;
        // Unstamped caller-owned commands may change between submissions.
        if (stamp == 0) return ScanCommandFeatures(out sprites);
        var snapshot = Volatile.Read(ref Commands.CommandFeatures);
        if (snapshot is not null && snapshot.Stamp == stamp && snapshot.Count == Commands.Count)
        {
            sprites = snapshot.Sprites;
            return snapshot.Features;
        }
        var features = ScanCommandFeatures(out sprites);
        Volatile.Write(ref Commands.CommandFeatures, new(stamp, Commands.Count, features, sprites));
        return features;
    }
    private UiDrawCommandFeatures ScanCommandFeatures(out int sprites)
    {
        sprites = 0;
        var features = UiDrawCommandFeatures.None;
        foreach (ref readonly var command in Commands.AsSpan())
        {
            if (command.Callback is not null) features |= UiDrawCommandFeatures.Callbacks;
            if (command.UserData is UiGpuParticleFrame) features |= UiDrawCommandFeatures.GpuParticles;
            if (command.UserData is UiMeshBatch) features |= UiDrawCommandFeatures.Mesh;
            if (command.IsSpritePrimitive) sprites = checked(sprites + (int)command.PrimitiveInstanceCount);
        }
        return features;
    }
}

public sealed partial record class UiDrawData
{
    private sealed record FrameCommandFeatures(UiPooledList<UiDrawList> Lists, ulong FrameId, int Count, UiDrawCommandFeatures Features, int Sprites);
    private FrameCommandFeatures? _commandFeatures;

    /// <summary>Shares feature inspection between producer and renderer for one immutable, identified frame.</summary>
    public UiDrawCommandFeatures GetCommandFeatures() => GetCommandFeatures(out _);

    internal UiDrawCommandFeatures GetCommandFeatures(out int sprites)
    {
        var cached = Volatile.Read(ref _commandFeatures);
        if (DrawDataFrameId != 0 && cached is not null && ReferenceEquals(cached.Lists, DrawLists)
            && cached.FrameId == DrawDataFrameId && cached.Count == DrawLists.Count)
        {
            sprites = cached.Sprites;
            return cached.Features;
        }
        var features = UiDrawCommandFeatures.None;
        sprites = 0;
        foreach (var list in DrawLists.AsSpan())
        {
            features |= list.GetCommandFeatures(out var count);
            sprites = checked(sprites + count);
        }
        if (DrawDataFrameId != 0) Volatile.Write(ref _commandFeatures, new(DrawLists, DrawDataFrameId, DrawLists.Count, features, sprites));
        return features;
    }
}

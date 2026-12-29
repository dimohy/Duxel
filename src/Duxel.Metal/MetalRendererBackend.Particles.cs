using System.Runtime.InteropServices;
using Duxel.Core;
using static Duxel.Metal.MetalNative;

namespace Duxel.Metal;

internal sealed unsafe partial class MetalRendererBackend
{
    private sealed class ParticleState(int key)
    {
        internal readonly int Key = key;
        internal UiGpuParticleSnapshot? Snapshot;
        internal UiGpuParticleFrame? Frame;
    }

    private readonly Dictionary<UiGpuParticleSystem, ParticleState> _particles = [];
    private readonly List<UiGpuParticleSystem> _retired = [];
    private int _particleKey, _particleCount, _particleDispatches;
    private ulong _particleUpload;

    private void PrepareParticles(UiDrawData data)
    {
        _particleCount = _particleDispatches = 0;
        _particleUpload = 0;
        foreach (var state in _particles.Values) state.Frame = null;
        if ((data.GetCommandFeatures() & UiDrawCommandFeatures.GpuParticles) != 0)
        {
            foreach (var list in data.DrawLists.AsSpan())
            {
                if ((list.GetCommandFeatures() & UiDrawCommandFeatures.GpuParticles) == 0) continue;
                foreach (ref readonly var command in list.Commands.AsSpan())
                    if (command.UserData is UiGpuParticleFrame frame) Simulate(frame);
            }
        }
        _retired.Clear();
        foreach (var pair in _particles)
            if (pair.Key.IsDisposed && pair.Value.Frame is null) _retired.Add(pair.Key);
        foreach (var system in _retired)
        {
            dm_particleRelease(_device, _particles[system].Key);
            _particles.Remove(system);
        }
    }

    private void Simulate(UiGpuParticleFrame frame)
    {
        frame.Validate(allowDisposedSystem: true);
        if (!_particles.TryGetValue(frame.System, out var state))
        {
            PrepareVectorProgram(-3, "Particles");
            _particles[frame.System] = state = new(++_particleKey);
        }
        if (state.Frame is { } previous)
        {
            if (frame != previous) throw new InvalidOperationException("GPU_PARTICLE_CONFLICTING_FRAME: all views must submit the same simulation step.");
            return;
        }
        var snapshot = frame.Snapshot;
        bool reset = !ReferenceEquals(snapshot, state.Snapshot);
        int preserved = !reset ? snapshot.Count : state.Snapshot is null ? 0 : snapshot.GetPreservedPrefixCount(state.Snapshot);
        var p = new ParticleParameters
        {
            Bounds = frame.Bounds, Count = snapshot.Count, MaximumSides = snapshot.MaximumSides, Sides = frame.Sides,
            Delta = frame.DeltaSeconds, Speed = frame.Speed, Radius = frame.Radius, Angular = frame.MaximumAngularSpeed,
            CellSize = frame.Radius * snapshot.MaximumSizeScale * 2,
            Iterations = frame.DeltaSeconds > 0 ? frame.CollisionIterations : 0
        };
        fixed (UiGpuParticle* seeds = snapshot.Initial.Span)
        {
            int dispatched = dm_simulate(_device, state.Key, &p, reset ? seeds : null, preserved);
            Check(dispatched);
            _particleDispatches += dispatched;
        }
        _particleCount += snapshot.Count;
        _particleUpload += (ulong)(snapshot.Count-preserved) * (ulong)sizeof(UiGpuParticle);
        state.Snapshot = snapshot;
        state.Frame = frame;
    }
}

internal static unsafe partial class MetalNative
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct ParticleParameters
    {
        internal UiRect Bounds;
        internal int Count, MaximumSides;
        internal float Delta, Radius, Speed, Angular;
        internal int Sides, Iterations;
        internal float CellSize;
    }
    [LibraryImport(Library)] internal static partial int dm_simulate(nint device, int key, ParticleParameters* parameters,
        UiGpuParticle* seeds, int preserved);
    [LibraryImport(Library)] internal static partial int dm_particleDraw(nint device, int key, UiRect clip, UiVector2 translation, float opacity);
    [LibraryImport(Library)] internal static partial void dm_particleRelease(nint device, int key);
}

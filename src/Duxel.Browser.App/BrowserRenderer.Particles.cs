using System.Runtime.InteropServices.JavaScript;
using Duxel.Core;

namespace Duxel.Browser;

internal static unsafe partial class BrowserRenderer
{
    private sealed class ParticleBuffer(UiGpuParticleSystem system)
    {
        internal readonly WeakReference<UiGpuParticleSystem> Owner = new(system);
        internal readonly int Id = ++_nextId;
        internal UiGpuParticleSnapshot? Snapshot;
    }
    private static int _nextId;
    private static readonly List<ParticleBuffer> Particles = [];

    private static void CollectParticles()
    {
        for (int i = Particles.Count - 1; i >= 0; i--)
        {
            if (Particles[i].Owner.TryGetTarget(out var owner) && !owner.IsDisposed) continue;
            DropParticles(Particles[i].Id);
            Particles.RemoveAt(i);
        }
    }

    private static void DrawParticles(UiGpuParticleFrame frame)
    {
        var snapshot = frame.Snapshot;
        if (snapshot.Count == 0) return;
        var buffer = Particles.Find(item => item.Owner.TryGetTarget(out var owner) && owner == frame.System);
        if (buffer is null) Particles.Add(buffer = new(frame.System));
        var previous = buffer.Snapshot;
        var changed = !ReferenceEquals(previous, snapshot);
        var preserve = !changed ? snapshot.Count : previous is null ? 0 : snapshot.GetPreservedPrefixCount(previous);
        var bounds = frame.Bounds;
        fixed (UiGpuParticle* seeds = snapshot.Initial.Span)
            ParticleFrame(buffer.Id, changed ? (int)seeds : 0, preserve, snapshot.Count,
                bounds.X, bounds.Y, bounds.Width, bounds.Height, frame.DeltaSeconds, frame.Radius, frame.Speed,
                frame.Sides, snapshot.MaximumSides, frame.MaximumAngularSpeed, frame.CollisionIterations,
                frame.Radius * snapshot.MaximumSizeScale);
        buffer.Snapshot = snapshot;
    }

    [JSImport("gl.particleFrame", "duxel")]
    private static partial void ParticleFrame(int id, int pointer, int preserve, int count, float x, float y, float width,
        float height, float delta, float radius, float speed, int sides, int maxSides, float maxSpin, int collisions, float maxRadius);

    [JSImport("gl.dropParticles", "duxel")]
    private static partial void DropParticles(int id);
}

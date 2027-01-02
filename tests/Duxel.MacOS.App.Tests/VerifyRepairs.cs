using System.Runtime.InteropServices;
using Duxel.Core;

namespace Duxel.Metal;

// Test build only. Replay the same immutable commands in full, without
// advancing the UI, animation clock, texture updates, or the input queue.
internal sealed unsafe partial class MetalRendererBackend
{
    [LibraryImport("libDuxelMacTests.dylib")]
    private static partial int dx_test_snapshot_repair(nint device, int width, int height, out nint bgra);

    private nint _repairedBgra;
    private byte[]? _reference, _previous;
    private ulong _repairFrame;
    private bool _consecutive;
    private readonly string? _meshLog = Environment.GetEnvironmentVariable("DUXEL_METAL_VERIFY_MESHES");
    private int _cameraCount;
    private int _meshLayers;

    partial void VerifyRepair(UiDrawData data, UiRect bounds, int width, int height, bool partial, ref byte[]? pixels)
    {
        // A full pass, resize or external capture breaks the pair. A reused
        // presentation keeps the previous composited pixels unchanged.
        _cameraCount = 0;
        if (!partial && pixels == null && _meshLog is { Length: > 0 } && _prepareMeshes && _controls is null)
        {
            Span<CameraRange> cameras = stackalloc CameraRange[CameraCapacity];
            _cameraCount = PlanCameras(data.DrawLists, cameras);
            _meshLayers = 0;
            foreach (var camera in cameras[.._cameraCount])
                _meshLayers += camera.End - camera.Start;
        }
        if (!partial && _cameraCount == 0)
        {
            _consecutive = false;
            return;
        }
        _repairFrame = data.DrawDataFrameId;
        int length = checked(width * height * 4);
        if (_reference?.Length != length) _reference = new byte[length];
        Check(dx_test_snapshot_repair(_device, width, height, out _repairedBgra));
        RenderLists(0, bounds, width, height, _clear, data.DrawLists, allowPreparation: false);
        pixels = _reference;
    }

    partial void CompareRepair(byte[] reference, in UiRepaintRegions repairs, int width)
    {
        // dm_end has waited for both copies. It returns RGBA, whereas our
        // intermediate readback is still in the native canvas's BGRA order.
        var updated = new ReadOnlySpan<byte>((void*)_repairedBgra, reference.Length);
        int changed = 0, mismatchedPixels = 0, maximum = 0, at = 0;
        for (int pixel = 0; pixel < reference.Length; pixel += 4)
        {
            if (updated[pixel + 2] == reference[pixel] && updated[pixel + 1] == reference[pixel + 1] &&
                updated[pixel] == reference[pixel + 2] && updated[pixel + 3] == reference[pixel + 3]) continue;
            mismatchedPixels++;
            for (int channel = 0; channel < 4; channel++)
            {
                int source = channel is 0 or 2 ? 2 - channel : channel;
                int delta = Math.Abs(updated[pixel + source] - reference[pixel + channel]);
                if (delta == 0) continue;
                changed++;
                if (delta > maximum) { at = pixel / 4; maximum = delta; }
            }
        }
        // Count actual pixel changes between full reference images separately
        // from mismatched channels between the full and partial paths.
        int deltaPixels = -1;
        if (_consecutive && _previous?.Length == reference.Length)
        {
            var a = MemoryMarshal.Cast<byte, uint>(_previous.AsSpan());
            var b = MemoryMarshal.Cast<byte, uint>(reference.AsSpan());
            deltaPixels = 0;
            if (!a.SequenceEqual(b))
                for (int i = 0; i < b.Length; ++i)
                    if (a[i] != b[i]) deltaPixels++;
        }
        (_previous, _reference) = (_reference, _previous);
        _consecutive = true;
        var tile = repairs.Bounds;
        var details = $"tile={tile.X},{tile.Y},{tile.Width},{tile.Height} changes={changed} max={maximum} at={at%width},{at/width} regions={repairs.Count} pixels={repairs.Pixels} frame={_repairFrame} deltaPixels={deltaPixels} mismatchedPixels={mismatchedPixels}";
        if (_cameraCount > 0)
            File.AppendAllText(_meshLog!, $"[metal-mesh] cameras={_cameraCount} layers={_meshLayers} {details}\n");
        else
            Console.WriteLine($"[metal-repair] {details}");
        if (maximum != 0 || deltaPixels > repairs.Pixels) throw new InvalidOperationException($"Metal repair mismatch. {details}");
    }
}

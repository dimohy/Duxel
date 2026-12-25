using System.Runtime.InteropServices;
using System.Runtime.InteropServices.JavaScript;
using Duxel.Core;

namespace Duxel.Browser;

internal static unsafe partial class BrowserRenderer
{
    // The volumes that the browser holds for a grid. The app owns the grid, so an entry does not keep it alive.
    private sealed class LightVolumes(UiLightGrid grid)
    {
        public readonly WeakReference<UiLightGrid> Owner = new(grid);
        public readonly int Id = ++_nextId;
        public long Revision, LastUse;
    }

    private const int LightCellBytes = sizeof(ulong) + sizeof(uint) + sizeof(ushort);
    // Large regions cross to JavaScript in parts, so the scene memory stays small.
    private const int LightPartCells = 1 << 15;
    private static readonly List<LightVolumes> Lights = [];
    private static readonly List<UiLightRegion> LightRegions = [];
    private static ulong _lightUploadBytes;
    private static bool _lightPrograms;

    // Most apps have no grid and need no programs for it. The first grid exists before the first scene that shows it.
    private static void CompileLightPrograms()
    {
        if (_lightPrograms || !UiLightGrid.AnyCreated) return;
        _lightPrograms = true;
        PrepareLightGrids();
    }

    /// <summary>Uploads the cells that changed since the last use of a grid. Returns its id, or zero without a grid.
    /// The scene memory only holds the cells until the next call.</summary>
    private static int LightGridId(in UiLightGridView view, out UiLightGridPlace place)
    {
        place = default;
        if (view.Grid is not { } grid) return 0;
        LightVolumes? volumes = null;
        foreach (var item in Lights)
            if (item.Owner.TryGetTarget(out var owner) && ReferenceEquals(owner, grid)) volumes = item;
        if (volumes is null)
        {
            Lights.Add(volumes = new(grid));
            var near = grid.Level(0);
            var far = grid.LevelCount > 1 ? grid.Level(1) : default;
            CreateLightGrid(volumes.Id, near.Width, near.Height, near.Depth, far.Width, far.Height, far.Depth);
        }
        volumes.LastUse = _frameTime;
        LightRegions.Clear();
        lock (grid.Sync)
        {
            place = grid.Place;
            volumes.Revision = grid.Collect(volumes.Revision, LightRegions);
            foreach (ref readonly var region in CollectionsMarshal.AsSpan(LightRegions))
            {
                int layers = Math.Max(1, LightPartCells / (region.Width * region.Height));
                for (int z = 0; z < region.Depth; z += layers)
                    UploadCells(grid, volumes.Id, region with { Z = region.Z + z, Depth = Math.Min(layers, region.Depth - z) });
            }
        }
        return volumes.Id;
    }

    // light-grids.js and gpu-light-grids.js read the three parts one after another.
    private static void UploadCells(UiLightGrid grid, int id, in UiLightRegion region)
    {
        int cells = region.Cells;
        ReserveScene(cells * LightCellBytes);
        var light = (ulong*)_scene;
        var sides = (uint*)(light + cells);
        grid.CopyLight(region, new(light, cells));
        grid.CopySides(region, new(sides, cells));
        grid.CopySteady(region, new((ushort*)(sides + cells), cells));
        WriteLightGrid(id, region.Level, region.X, region.Y, region.Z, region.Width, region.Height, region.Depth, (int)_scene);
        _lightUploadBytes += (ulong)cells * LightCellBytes;
    }

    // Runs between frames, like TrimModels. An app may dispose a grid while the frame that shows it still waits.
    private static void TrimLightGrids()
    {
        for (int i = Lights.Count - 1; i >= 0; i--)
        {
            var volumes = Lights[i];
            if (_frameTime - volumes.LastUse <= 30000 && volumes.Owner.TryGetTarget(out var grid) && !grid.IsDisposed) continue;
            DropLightGrid(volumes.Id);
            Lights.RemoveAt(i);
        }
    }

    private static void DropLightGrids()
    {
        foreach (var volumes in Lights) DropLightGrid(volumes.Id);
        Lights.Clear();
    }

    [JSImport("gl.prepareLightGrids", "duxel")]
    private static partial void PrepareLightGrids();
    [JSImport("gl.createLightGrid", "duxel")]
    private static partial void CreateLightGrid(int id, int nearWidth, int nearHeight, int nearDepth, int farWidth, int farHeight, int farDepth);
    [JSImport("gl.writeLightGrid", "duxel")]
    private static partial void WriteLightGrid(int id, int level, int x, int y, int z, int width, int height, int depth, int cells);
    [JSImport("gl.dropLightGrid", "duxel")]
    private static partial void DropLightGrid(int id);
}

using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices.JavaScript;
using Duxel.Browser;
using Duxel.Core;

[assembly: System.Runtime.Versioning.SupportedOSPlatform("browser")]

// The app behind Test-BrowserMemory.cjs. It writes the mesh bytes of the frame and the seconds since the start
// into the title of the page.
try
{
    BrowserApp.Initialize();
    var meshes = new Meshes();
    BrowserApp.Run(meshes, animate: () => meshes.Moves);
    return 0;
}
catch (Exception error)
{
    BrowserBridge.Report(error);
    return 1;
}

internal sealed partial class Meshes : UiScreen
{
    // repaint: 150 meshes stay in the picture, and six of them get new colors every second.
    // mark: the same, and the app says which ones were replaced.
    // turn: a camera sees a quarter of 120 meshes and goes around once in 16 seconds.
    // tour: the picture shows other meshes every 3 seconds.
    // return: travel through the same three places, keeping the geometry on the CPU.
    // sparse: after 3 seconds only the first mesh on each shared page survives.
    // rest: 150 meshes leave the picture after 3 seconds, and then the page draws nothing any more.
    // deadline: drop the last mesh, with the next UI update a minute away.
    // draw: 600 small meshes. This is for the draw time.
    private readonly string _mode = Query("mode");
    private readonly Random _random = new(7);
    private readonly List<UiMeshGeometry[]> _places = [];
    // The time of the UI stands still while a busy computer draws no frames. Models rest in real time.
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private double _nextPaint;
    private int _painted;

    private int _deadlineFrames;
    internal bool Moves => _mode switch
    {
        "deadline" => _deadlineFrames < 5,
        "rest" => _clock.Elapsed.TotalSeconds < 4,
        _ => true
    };

    // Every quad has its own corners, like the blocks of a voxel world.
    private UiMeshGeometry Patch(int side)
    {
        var vertices = new UiMeshVertex[side * side * 4];
        var indices = new uint[side * side * 6];
        var color = new UiColor((byte)_random.Next(80, 255), (byte)_random.Next(80, 255), 120);
        ReadOnlySpan<uint> corners = [0, 1, 2, 2, 1, 3];
        for (int quad = 0; quad < side * side; quad++)
        {
            for (int k = 0; k < 4; k++)
            {
                var corner = new Vector3(quad % side + (k & 1), quad / side + (k >> 1), 0);
                vertices[quad * 4 + k] = new(corner / side - new Vector3(.5f, .5f, 0), Vector3.UnitZ, default, color);
            }
            for (int k = 0; k < 6; k++) indices[quad * 6 + k] = (uint)quad * 4 + corners[k];
        }
        return UiMeshGeometry.Wrap(vertices, indices);
    }

    private UiMeshGeometry[] Place(int count, int least, int most) =>
        [.. Enumerable.Range(0, count).Select(_ => Patch(_random.Next(least, most)))];

    public override void Render(UiImmediateContext ui)
    {
        if (!ui.IsPresentationPass) return;
        double time = _clock.Elapsed.TotalSeconds;
        int place = _mode switch { "tour" => (int)(time / 3), "return" => (int)(time / 4) % 3, _ => 0 };
        while (_places.Count <= place)
            _places.Add(_mode switch
            {
                "tour" => Place(_random.Next(40, 120), 16, 42),
                "return" => Place(150, 24, 25),
                "sparse" => Place(150, 16, 17),
                "turn" => Place(120, 16, 40),
                "draw" => Place(600, 6, 24),
                "deadline" => Place(1, 24, 25),
                _ => Place(150, 20, 34)
            });
        var meshes = _places[place];
        if (_mode == "sparse" && time > 3 && meshes.Length == 150)
        {
            // Pages start with room for 4, then 8, then 16 of the 1,024-vertex patches.
            List<UiMeshGeometry> keep = [];
            for (int i = 0; i < meshes.Length; i++)
                if (i is 0 or 4 || i % 16 == 12) keep.Add(meshes[i]);
                else meshes[i].MarkReplaced();
            _places[place] = meshes = [.. keep];
        }
        if (_mode is "repaint" or "mark")
            for (; _nextPaint < time; _nextPaint += 1 / 6.0)
            {
                ref var mesh = ref meshes[_painted++ % meshes.Length];
                if (_mode == "mark") mesh.MarkReplaced();
                mesh = Patch((int)Math.Round(Math.Sqrt(mesh.Vertices.Length / 4)));
            }
        int from = 0, count = meshes.Length;
        if (_mode == "turn")
        {
            from = (int)(time / 16 * count) % count;
            count /= 4;
        }
        if (_mode == "rest" && time > 3) count = 0;
        // The renderer checks for expired meshes every 500 ms on this clock. If
        // the drop itself crosses the first check, nothing is left to wake the
        // idle page. Draw through that check before counting the warmup frames.
        if (_mode == "deadline" && Environment.TickCount64 >= 500 && ++_deadlineFrames >= 5)
        {
            if (_deadlineFrames == 5) meshes[0].MarkReplaced();
            count = 0;
            ui.RequestFrameAt(ui.GetTime() + 60);
        }

        var view = new UiMeshView(Matrix4x4.CreateOrthographic(26, 26, -10, 10), default, .5f, Vector3.UnitZ, .5f, Vector3.One, 0, Vector3.One, 1);
        var layer = new UiLayerOptions(false, 1, default)
        {
            Scene3D = new UiLayer3D(Matrix4x4.Identity) { Viewport = new UiRect(0, 0, 500, 500), DepthScopeId = 1 }
        };
        if (!ui.BeginLayer("meshes", layer)) return;
        long bytes = 0;
        try
        {
            for (int k = 0; k < count; k++)
            {
                var mesh = meshes[(from + k) % meshes.Length];
                bytes += mesh.Vertices.Length * 36L + mesh.Indices.Length * 4L;
                var position = Matrix4x4.CreateTranslation(k % 25 - 12, k / 25 - 12, 0);
                ui.SubmitMesh(mesh, view, [new UiMeshInstance(position, Vector4.One, .5f)], ui.WhiteTextureId);
            }
        }
        finally { ui.EndLayer(); }
        SetTitle($"{bytes} {time:F1}");
    }

    [JSImport("query", "duxel")]
    private static partial string Query(string key);

    [JSImport("setTitle", "duxel")]
    private static partial void SetTitle(string title);
}

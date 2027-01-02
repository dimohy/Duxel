using System.Numerics;
using System.Runtime.InteropServices;
using Duxel.App;
using Duxel.Core;
using Duxel.MacOS.App;

namespace Duxel.Gallery;

internal sealed partial class DepthProbe : UiScreen
{
    [LibraryImport("libDuxelMacTests.dylib", EntryPoint = "dx_test_frame_timer")]
    private static partial int TestFrameTimer();

    // Test the drawable through the public capture API, including the UI composite.
    internal static int Run()
    {
        int timer = TestFrameTimer();
        if (timer != 0) throw new InvalidOperationException($"Metal frame timer test failed at step {timer}.");
        Console.WriteLine("Metal frame timer passed (reuse, missed deadline, timeout, invalid queue)");
        var screen = new DepthProbe();
        var options = DuxelApp.Options(screen, "Metal depth", 480, 320);
        DuxelMacApp.Run(options with
        {
            Font = DuxelMacApp.SystemFonts,
            Frame = options.Frame with { Capture = screen.Capture, IsAnimationActiveProvider = static () => true }
        });
        return screen.Passed ? 0 : 1;
    }

    private static UiMeshVertex Corner(float x, float y) => new(new(x,y,0), Vector3.UnitZ, default, new(255,255,255));
    private readonly UiMeshGeometry _triangle = new([Corner(-1,-1),Corner(1,-1),Corner(0,1)], [0u,1,2]);
    private readonly UiMeshView _camera = new(Matrix4x4.Identity, default, 1, Vector3.UnitY, 0, Vector3.One, 0, default, 0);
    private int _frames, _test, _passed;
    internal DuxelFrameCapture Capture { get; } = new();
    private const int Cases = 6;
    internal bool Passed => _passed == Cases;

    public override void Render(UiImmediateContext ui)
    {
        if (!ui.IsPresentationPass) return;
        if (_test == Cases) { DuxelApp.Exit(); return; }
        if (++_frames > 180) throw new TimeoutException("Metal capture timed out.");

        void Layer(string name, int scope, float depth, Vector4 tint, UiMeshView view)
        {
            var scene = new UiLayer3D(Matrix4x4.Identity)
                { Viewport = _test == 4 ? new(20,30,160,140) : new(0,0,480,320), DepthScopeId = scope };
            var translation = _test == 5 ? new UiVector2(60,0) : default;
            if (!ui.BeginLayer(name, new(false,1,translation) { Scene3D = scene })) throw new InvalidOperationException(name);
            try
            {
                if (_test == 5) ui.PushClipRect(new(160,140,40,40), false);
                ui.SubmitMesh(_triangle, view, [new(Matrix4x4.CreateTranslation(0,0,depth), tint, Shader: UiMeshShader.Unlit)],
                    ui.WhiteTextureId, []);
                if (_test == 5) ui.PopClipRect();
            }
            finally { ui.EndLayer(); }
        }

        if (_test == 3) Layer("sky", 2, .1f, new(0,1,0,1), _camera);
        Layer("near", 1, .2f, new(1,0,0,1), _camera);
        Layer("far", _test == 1 ? 2 : 1, .8f, new(0,0,1,1),
            _test == 2 ? _camera with { PostEffects = new(.1f,0,0,0) } : _camera);
        if (_test == 3) Layer("middle", 1, .5f, new(0,1,0,1), _camera);
        if (_frames < 4 || Capture.Pending) return;
        Capture.Request(image =>
        {
            int x = _test == 4 ? image.Width * 100 / 480 : image.Width / 2;
            int y = _test == 4 ? image.Height * 100 / 320 : image.Height / 2;
            var center = image.RgbaPixels.AsSpan((image.Width * y + x)*4, 4);
            bool red = _test is 0 or 3 or 4 or 5;
            bool ok = center[red ? 0 : 2] > 230 && center[red ? 2 : 0] < 20 && center[1] < 20 && center[3] > 230;
            string background = "";
            if (_test is 4 or 5)
            {
                int outside = _test == 4 ? image.Width / 2 : image.Width * 180 / 480;
                var sample = image.RgbaPixels.AsSpan((image.Width * (image.Height / 2) + outside) * 4, 4);
                var corner = image.RgbaPixels.AsSpan(0, 4);
                ok &= sample.SequenceEqual(corner) && !sample.SequenceEqual(center);
                background = $" outside={Convert.ToHexString(sample)} corner={Convert.ToHexString(corner)}";
            }
            Console.WriteLine($"depth case={_test} expected={(red ? "red" : "blue")} rgba={Convert.ToHexString(center)}{background} passed={ok}");
            if (ok) _passed++;
            _test++;
        });
    }
}

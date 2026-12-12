using System.Buffers.Binary;
using Duxel.Core;
using Duxel.Material3;

internal static class Material3ProgressTests
{
    private const int Width = 340, Height = 184;
    private static readonly UiColor Active = new(226, 48, 67), Track = new(71, 114, 173), Stop = new(25, 134, 75);

    internal static void Run(string output, Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(Width, Height));
        using var accessibility = new UiAccessibilityTree();
        fixture.Context.SetDesign(Material3Theme.Light);
        fixture.Context.SetAccessibilityTree(accessibility);
        var paper = Material3Theme.Light.Theme.WindowBg;
        UiWidget? current = null;
        var rtl = false;
        var progress = .5f;
        var reads = 0;
        float Read() { reads++; return progress; }
        var style = new Material3ProgressOptions(Color: Active, TrackColor: Track)
        { AccessibleLabel = "Sync progress", StopColor = Stop };

        using var linear = Material.LinearProgressIndicator(Read, style);
        current = linear;
        var half = Capture();
        var node = ProgressNode("Sync progress");
        check(node.Bounds.Width == 240 && node.Bounds.Height == 24 &&
              node.Range is { Value: .5, Minimum: 0, Maximum: 1 } && node.ReadOnly && !node.Focusable && reads == 1,
            "The default linear indicator exposes a 240 DIP read-only range with extra vertical semantics bounds");
        check(Pixel(half, 80, 22) == Active && Pixel(half, 144, 22) == paper &&
              Pixel(half, 170, 22) == Track && Pixel(half, 258, 22) == Stop,
            "The rounded line leaves the four-unit gap and paints a four-unit stop at the trailing edge");
        fixture.WriteCapturePng(Path.Combine(output, "material-linear-progress-half.png"), half);
        rtl = true;
        var reverse = Capture();
        check(Pixel(reverse, 200, 22) == Active && Pixel(reverse, 135, 22) == paper &&
              Pixel(reverse, 110, 22) == Track && Pixel(reverse, 22, 22) == Stop,
            "Linear progress, the track gap and stop marker reflect in a right-to-left layout");
        rtl = false;

        progress = float.NaN;
        var empty = Capture();
        check(ProgressNode("Sync progress").Range is { Value: 0 } && Pixel(empty, 80, 22) == Track,
            "An invalid progress fraction reports zero and paints the unfilled track");
        progress = float.PositiveInfinity;
        var complete = Capture();
        check(ProgressNode("Sync progress").Range is { Value: 1 } && Pixel(complete, 160, 22) == Active &&
              Pixel(complete, 258, 22) == Stop, "A complete line clamps its progress and preserves the configured stop");

        progress = .5f;
        var callbackBounds = default(UiRect);
        using var butt = Material.LinearProgressIndicator(Read, style with
        {
            StrokeCap = Material3ProgressStrokeCap.Butt,
            Thickness = 6,
            GapSize = 10,
            StopSize = 2,
            PaintStopIndicator = (context, bounds) =>
            {
                callbackBounds = bounds;
                context.Frame(bounds, Stop, default, 0, 0);
            }
        });
        current = butt;
        var customized = Capture();
        check(callbackBounds.Width == 2 && callbackBounds.Height == 2 && callbackBounds.X == 256 &&
              Pixel(customized, 139, 23) == Active && Pixel(customized, 142, 23) == paper &&
              Pixel(customized, 153, 23) == Track && Pixel(customized, 257, 23) == Stop,
            "A custom stop painter receives the real marker rectangle next to a six-unit butt-cap bar");

        using var square = Material.LinearProgressIndicator(Read, style with
        { StrokeCap = Material3ProgressStrokeCap.Square, ShowStopIndicator = false });
        current = square;
        var squared = Capture();
        check(Pixel(squared, 141, 20) == Active && Pixel(half, 141, 20) != Active &&
              Pixel(squared, 257, 22) == Track,
            "Square caps extend to the endpoint and the optional stop can be hidden");

        using var busy = Material.LinearProgressIndicator(style with { AccessibleLabel = "Sync busy" });
        current = busy;
        Capture();
        var moving = Capture(delta: .78f);
        check(Runs(moving, Active, 22) == 2 && ProgressNode("Sync busy") is { Busy: true, Range: null },
            "The indeterminate line draws two independent active segments and exposes a busy state");
        var firstStatic = Capture(delta: .1f, reduced: true);
        var secondStatic = Capture(delta: .5f, reduced: true);
        check(firstStatic.AsSpan().SequenceEqual(secondStatic) && Runs(firstStatic, Active, 22) > 0,
            "Host reduced motion freezes a visible indeterminate linear pose");

        using var interpolated = Material.LinearProgressIndicator(Read, style with
        { AnimateChanges = true, ShowStopIndicator = false });
        progress = 0;
        current = interpolated;
        Capture();
        progress = 1;
        var initial = Capture(delta: .016f);
        var middle = Capture(delta: .17f);
        check(Pixel(initial, 40, 22) == Track && Pixel(middle, 40, 22) == Active &&
              Pixel(middle, 235, 22) == Track && ProgressNode("Sync progress").Range is { Value: 1 },
            "The opt-in progress spring moves the indicator while accessibility reports the actual target value");
        var snapped = Capture(delta: .016f, reduced: true);
        check(Pixel(snapped, 235, 22) == Active, "Host reduced motion snaps a determinate transition to the target");

        using var circular = Material.CircularProgressIndicator(Read, style);
        progress = .25f;
        current = circular;
        var quarter = Capture();
        check(ProgressNode("Sync progress").Bounds is { Width: 40, Height: 40 } &&
              Pixel(quarter, 52, 27) == Active && Pixel(quarter, 40, 57) == Track,
            "A 40 DIP determinate circle starts at twelve o'clock and paints progress clockwise");
        fixture.WriteCapturePng(Path.Combine(output, "material-circular-progress-quarter.png"), quarter);
        rtl = true;
        check(quarter.AsSpan().SequenceEqual(Capture()), "Reading direction does not reverse the circular trajectory");
        rtl = false;
        progress = 0;
        check(Pixel(Capture(), 40, 22) == Track, "A circular value of zero keeps a continuous track");
        progress = 1;
        check(Pixel(Capture(), 40, 22) == Active, "A completed circle keeps a continuous active ring");

        using var spinner = Material.CircularProgressIndicator(new Material3ProgressOptions(Color: Active)
        { AccessibleLabel = "Circle busy" });
        current = spinner;
        var initialCircle = Capture();
        var rotating = Capture(delta: .7f);
        check(ProgressNode("Circle busy") is { Busy: true, Range: null } && Pixel(initialCircle, 22, 40) == paper &&
              !initialCircle.AsSpan().SequenceEqual(rotating),
            "An indeterminate circle rotates and grows with a transparent default track");
        using var staticCircle = Material.CircularProgressIndicator(style with { ReducedMotion = true });
        current = staticCircle;
        var held = Capture();
        check(Pixel(held, 22, 40) == Track && held.AsSpan().SequenceEqual(Capture(delta: 1f)),
            "A custom indeterminate circular track is visible and the explicit reduced-motion setting holds its pose");

        using var tiny = Dux.SizedBox(Material.CircularProgressIndicator(Read, style with { Thickness = 12 }), width: 3, height: 3);
        current = tiny;
        Capture();
        check(ProgressNode("Sync progress").Bounds is { Width: 3, Height: 3 },
            "The circular renderer accepts a narrow allocation with a large requested stroke");

        byte[] Capture(float delta = .016f, bool reduced = false)
            => fixture.Capture(Draw, null, deltaTime: delta, prefersReducedMotion: reduced);
        void Draw(UiImmediateContext ui)
        {
            ui.EnableRootViewportContentLayout(contentPadding: 20);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, Width, Height), paper, ui.WhiteTextureId);
            using var direction = ui.BeginFluentProvider(null,
                direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.Inherit);
            current!.Render(ui);
        }
        UiAccessibilityNode ProgressNode(string name) => accessibility.CaptureSnapshot().Elements.Single(element =>
            element.Node.Role == UiAccessibilityRole.ProgressBar && element.Node.Name == name).Node;
    }

    private static UiColor Pixel(byte[] frame, int x, int y)
        => new(BinaryPrimitives.ReadUInt32LittleEndian(frame.AsSpan((y * Width + x) * 4, 4)));

    private static int Runs(byte[] pixels, UiColor color, int y)
    {
        var total = 0;
        var previous = false;
        for (var x = 0; x < Width; x++)
        {
            var covered = Pixel(pixels, x, y) == color;
            if (covered && !previous)
                total++;
            previous = covered;
        }
        return total;
    }
}

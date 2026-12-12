using System.Buffers.Binary;
using Duxel.Core;
using Duxel.Material3;

internal static class Material3WavyProgressTests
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
        var style = new Material3WavyProgressOptions(Color: Active, TrackColor: Track, WaveSpeed: 0)
        { AccessibleLabel = "Wavy transfer", StopColor = Stop };

        using var linear = Material.LinearWavyProgressIndicator(() => progress, style);
        current = linear;
        var line = Capture();
        var semantics = ProgressNode();
        check(semantics.Bounds is { Width: 240, Height: 30 } && semantics.Range is { Value: .5 } &&
              semantics.ReadOnly && !semantics.Focusable, "Default linear wavy progress keeps the 240 DIP track and enhanced semantics");
        check(OccupiedRows(line, Active) > 5 && Pixel(line, 2 + 20 + 120 + 2, 25) == paper &&
              Pixel(line, 190, 25) == Track && Pixel(line, 258, 25) == Stop,
            "The linear wave rises above the straight track and preserves the gap and its trailing stop");
        fixture.WriteCapturePng(Path.Combine(output, "material-linear-wavy-half.png"), line);
        rtl = true;
        var mirrored = Capture();
        check(Pixel(mirrored, 22, 25) == Stop && Pixel(mirrored, 90, 25) == Track &&
              OccupiedRows(mirrored, Active) == OccupiedRows(line, Active),
            "The wavy line mirrors its stop and track without changing amplitude in right-to-left layout");
        rtl = false;
        progress = .05f;
        check(OccupiedRows(Capture(reduced: true), Active) == 4,
            "The default amplitude lies flat below ten percent");
        progress = .98f;
        var nearlyDone = Capture(reduced: true);
        progress = 1;
        var complete = Capture(reduced: true);
        check(ColorCount(nearlyDone, Stop) > 0 && ColorCount(complete, Stop) == 0,
            "The linear stop shrinks as progress approaches it and disappears at completion");

        using var configurable = Material.LinearWavyProgressIndicator(() => progress, style with
        {
            Stroke = new(2, Material3ProgressStrokeCap.Butt), TrackStroke = new(6, Material3ProgressStrokeCap.Square),
            GapSize = 12, AmplitudeSelector = value => value < .4f ? 0 : 1, Wavelength = 20
        });
        current = configurable;
        progress = .25f;
        var flat = Capture();
        progress = .5f;
        var start = Capture();
        var grown = Capture(delta: .55f);
        check(OccupiedRows(flat, Active) == 2 && OccupiedRows(flat, Track) == 6 &&
              OccupiedRows(start, Active) == 2 && OccupiedRows(grown, Active) > 5,
            "An amplitude selector animates to the new wave while the independent track stroke stays six DIP");

        progress = .5f;
        using var moving = Material.LinearWavyProgressIndicator(() => progress, style with { WaveSpeed = 24, Wavelength = 24 });
        current = moving;
        var first = Capture();
        var phase = Capture(delta: .25f);
        check(!first.AsSpan().SequenceEqual(phase) && Pixel(phase, 190, 25) == Track,
            "Moving the linear wave keeps its straight track fixed");
        var held = Capture(reduced: true);
        check(held.AsSpan().SequenceEqual(Capture(delta: .5f, reduced: true)),
            "Host reduced motion freezes the wavy progress geometry");

        using var busy = Material.LinearWavyProgressIndicator(style with { Amplitude = 0, WaveSpeed = 0 });
        current = busy;
        Capture();
        var twoSegments = Capture(delta: .78f);
        check(ProgressNode() is { Busy: true, Range: null } && Runs(twoSegments, Active, 25) == 2,
            "Indeterminate linear wavy progress has two moving segments even with wave speed set to zero");

        using var circular = Material.CircularWavyProgressIndicator(() => progress, style with { Amplitude = .65f });
        current = circular;
        progress = .25f;
        var quarter = Capture();
        check(ProgressNode().Bounds is { Width: 48, Height: 48 } &&
              ColorCount(quarter, Active) > 50 && Pixel(quarter, 44, 65) == Track,
            "Circular wavy progress draws a partial rounded star on a 48 DIP circle");
        fixture.WriteCapturePng(Path.Combine(output, "material-circular-wavy-quarter.png"), quarter);
        rtl = true;
        check(quarter.AsSpan().SequenceEqual(Capture()), "The circular wavy path keeps clockwise reading order in RTL");
        rtl = false;

        using var ring = Material.CircularWavyProgressIndicator(() => progress, style with { Amplitude = 0 });
        current = ring;
        check(!quarter.AsSpan().SequenceEqual(Capture()), "Zero circular amplitude yields a circular arc");
        current = circular;
        progress = 1;
        var fullCircle = Capture();
        check(ColorCount(fullCircle, Track) == 0 && ColorCount(fullCircle, Active) > ColorCount(quarter, Active),
            "The selected circular wave closes seamlessly at one hundred percent");
        progress = float.NaN;
        var circleTrack = Capture();
        check(ProgressNode().Range is { Value: 0 } && ColorCount(circleTrack, Active) == 0 && ColorCount(circleTrack, Track) > 100,
            "Invalid circular progress clamps to zero and preserves the full track");

        using var rotating = Material.CircularWavyProgressIndicator(style with { WaveSpeed = 15 });
        current = rotating;
        var circleStart = Capture();
        var circleEnd = Capture(delta: .85f);
        check(ProgressNode() is { Busy: true, Range: null } && ColorCount(circleStart, Track) > 0 &&
              !circleStart.AsSpan().SequenceEqual(circleEnd),
            "Indeterminate circular wavy progress rotates with its visible default-style track");
        var pausedCircle = Capture(reduced: true);
        check(pausedCircle.AsSpan().SequenceEqual(Capture(delta: .25f, reduced: true)),
            "Host reduced motion freezes the circular spinner and its wave phase");

        using var tiny = Dux.SizedBox(Material.CircularWavyProgressIndicator(() => .5f, style with
        { Stroke = new(9), TrackStroke = new(8) }), width: 3, height: 3);
        current = tiny;
        Capture();
        check(ProgressNode().Bounds is { Width: 3, Height: 3 }, "A tightly clipped wavy circle accepts wide stroke options");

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

        UiAccessibilityNode ProgressNode() => accessibility.CaptureSnapshot().Elements.Single(element =>
            element.Node.Role == UiAccessibilityRole.ProgressBar && element.Node.Name == "Wavy transfer").Node;
    }

    private static UiColor Pixel(byte[] frame, int x, int y)
        => new(BinaryPrimitives.ReadUInt32LittleEndian(frame.AsSpan((y * Width + x) * 4, 4)));

    private static int ColorCount(byte[] pixels, UiColor color)
    {
        var count = 0;
        for (var i = 0; i < pixels.Length; i += 4)
            if (BinaryPrimitives.ReadUInt32LittleEndian(pixels.AsSpan(i, 4)) == color.Rgba)
                count++;
        return count;
    }

    private static int OccupiedRows(byte[] pixels, UiColor color)
    {
        var count = 0;
        for (var y = 0; y < Height; y++)
            for (var x = 0; x < Width; x++)
                if (Pixel(pixels, x, y) == color)
                {
                    count++;
                    break;
                }
        return count;
    }

    private static int Runs(byte[] pixels, UiColor color, int y)
    {
        var count = 0;
        var previous = false;
        for (var x = 0; x < Width; x++)
        {
            var covered = Pixel(pixels, x, y) == color;
            if (covered && !previous)
                count++;
            previous = covered;
        }
        return count;
    }
}

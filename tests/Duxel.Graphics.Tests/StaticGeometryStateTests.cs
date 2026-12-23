using Duxel.Core;

/// <summary>State kept with a resident buffer must follow content changes, visibility and buffer replacement.</summary>
internal static class StaticGeometryStateTests
{
    private const int SuppressedFrames = 30;
    private const int IdleFrames = 180;

    internal static void Run(Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(3, false);
        var renderer = fixture.Renderer;
        renderer.ValidationEnableAdaptiveStaticTriangles();
        var plainVersion = 1;
        var roundedVersion = 1;
        var showHidden = true;
        var cornerRadius = 0f;

        void Layer(UiImmediateContext ui, string id, int version, float radius)
        {
            if (ui.BeginLayer(id, new(false, 1, default) { ContentVersion = version }))
            {
                var draw = ui.GetWindowDrawList();
                for (var index = 0; index < 6; index++)
                    draw.AddRectFilledRounded(new(20 + index * 12, 20 + version, 10, 8), new(0xFF336699), ui.WhiteTextureId, radius, new(0, 0, 200, 200));
            }
            ui.EndLayer();
        }

        void Frame()
        {
            for (var attempt = 0; attempt < 10; attempt++)
            {
                if (fixture.Submit(ui =>
                {
                    Layer(ui, "state-plain", plainVersion, cornerRadius);
                    Layer(ui, "state-rounded", roundedVersion, 3);
                    if (showHidden)
                        Layer(ui, "state-hidden", 1, 0);
                }))
                {
                    return;
                }
            }
            throw new InvalidOperationException("The renderer kept rejecting the frame.");
        }

        bool Expanded(string id) => renderer.ValidationStaticGeometryState(id) is { Expanded: true, Primitives: 0 };
        bool Records(string id) => renderer.ValidationStaticGeometryState(id) is { Expanded: false, Primitives: 6 };

        Frame();
        check(Expanded("state-plain") && Records("state-rounded"), "plain rectangles become triangles and rounded ones stay as records");
        Frame();
        Frame();
        check(Expanded("state-plain") && Records("state-rounded"), "unchanged layers keep their storage");

        // Two changes in a row restart the waiting time from the later one.
        plainVersion++;
        Frame();
        plainVersion++;
        roundedVersion++;
        var waited = true;
        for (var frame = 0; frame <= SuppressedFrames; frame++)
        {
            Frame();
            waited &= Records("state-plain") && Expanded("state-hidden");
        }
        check(waited, "a changed layer stays as records while it may still be changing, without affecting other layers");
        Frame();
        check(Expanded("state-plain") && Records("state-rounded"), "the layer becomes triangles again after the waiting time");

        cornerRadius = 2;
        plainVersion++;
        for (var frame = 0; frame <= SuppressedFrames + 2; frame++)
            Frame();
        check(Records("state-plain"), "a layer that became rounded stays as records after the waiting time");
        cornerRadius = 0;
        plainVersion++;
        for (var frame = 0; frame <= SuppressedFrames + 2; frame++)
            Frame();
        check(Expanded("state-plain"), "a layer that became plain again is scanned again");

        showHidden = false;
        for (var frame = 0; frame < IdleFrames; frame++)
            Frame();
        check(renderer.ValidationStaticGeometryState("state-hidden") is not null, "a hidden layer keeps its buffer during the idle time");
        // Unused buffers are looked for every 32 frames.
        for (var frame = 0; frame < 34; frame++)
            Frame();
        check(renderer.ValidationStaticGeometryState("state-hidden") is null && Expanded("state-plain") && Records("state-rounded"),
            "only the hidden layer loses its buffer after the idle time");
        showHidden = true;
        Frame();
        check(Expanded("state-hidden"), "a layer that is shown again starts without a waiting time");
    }
}

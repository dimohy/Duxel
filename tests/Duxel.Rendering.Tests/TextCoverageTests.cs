using Duxel.Core;

internal static class TextCoverageTests
{
    internal static void Run()
    {
        static UiVectorCurve[] Box(float a, float b)
        {
            UiVector2[] p = [new(a, a), new(b, a), new(b, b), new(a, b)];
            return Enumerable.Range(0, 4).Select(i => UiVectorCurve.Line(p[i], p[(i + 1) % 4])).ToArray();
        }
        static byte[] Paint(UiVectorCurve[] paths, UiVector2 offset, float expand = 0, bool evenOdd = false)
        {
            var text = new PlatformTextMeshResult(default, 9, 9, 8)
            {
                Glyphs = new[] { new PlatformTextGlyphMesh(default, default, offset) { Outline = new(paths, evenOdd) } }
            };
            var target = new byte[100];
            UiTextCoverage.Rasterize(text, default, 10, 10, target, expand);
            return target;
        }
        static void Expect(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException(message);
        }
        var light = UiTextCoverage.CreateSrgbBlendTable(255, 0);
        var dark = UiTextCoverage.CreateSrgbBlendTable(0, 255);
        Expect(light[0] == 0 && light[64] == 137 && light[128] == 188 && light[191] == 224 &&
            light[255] == 255 && dark[127] == 67, "Encode linear light for fractional coverage");
        foreach (var (fg,bg) in new (byte,byte)[]{(255,0),(0,255),(144,143),(120,120),(101,201)})
        {
            var ramp = UiTextCoverage.CreateSrgbBlendTable(fg,bg);
            Expect(ramp[0] == 0 && ramp[^1] == 255 &&
                Enumerable.Range(1,255).All(i => ramp[i-1] <= ramp[i] && (fg != bg || ramp[i] == i)),
                "Monotone transfer including near-equal gray levels");
        }
        var rect = Box(1, 8);
        var quarter = Paint(rect, new(.25f, 0));
        Expect(quarter[11] == 191 && quarter[12] == 255 && quarter[18] == 64, "Quarter pixel glyph translation");
        var grown = Paint(rect, new(.25f, 0), .5f);
        Expect(grown[30] == 64 && grown[31] == 255 && grown[38] == 191 && grown[39] == 0,
            "Expand edges before antialiasing");
        var counter = Paint([..rect, ..Box(3, 6)], default, .5f, true);
        Expect(counter[42] == 255 && counter[43] == 128 && counter[44] == 0 && counter[45] == 128,
            "Expansion respects opposite sides of a counter");
        var clipped = Paint(rect, new(-4, -4));
        Expect(clipped.Sum(x => (int)x) == 16 * 255 && clipped[0] == 255 && clipped[4] == 0, "Clip to destination");
        UiVector2 a = new(0, 0), b = new(6, 3), c = new(2, 7);
        var triangle = Paint([UiVectorCurve.Line(a,b), UiVectorCurve.Line(b,c), UiVectorCurve.Line(c,a)], new(.1f,.3f));
        Expect(Math.Abs(triangle.Sum(x => (int)x) / 255.0 - 18) < .03, "Oblique edges conserve ink area");
        Console.WriteLine("PASS text coverage: translation, fractional expansion, counters, clipping, oblique edges");
    }
}

using System.Buffers.Binary;
using Duxel.Core;
using Duxel.Material3;

internal static class Material3TextDecorationTests
{
    private const int Width = 360;
    private const int Height = 126;

    internal static void Run(string output, Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(Width, Height));
        fixture.Context.SetDesign(Material3Theme.Light);
        const string sample = "A     A\nAA";
        var ink = new UiColor(173, 42, 85);
        var style = new UiTextDefaults(24, 36, Color: ink);
        using var plain = Material.Text(sample, style);
        using var underline = Material.ProvideTextStyle(Material.Text(sample),
            style with { Decoration = UiTextDecoration.Underline });
        using var strike = Material.Text(() => sample, style with { Decoration = UiTextDecoration.LineThrough });
        using var both = Material.Text(sample, style with { Decoration = UiTextDecoration.Underline | UiTextDecoration.LineThrough });
        using var cleared = Material.ProvideTextStyle(Material.Text(sample, new UiTextDefaults { Decoration = UiTextDecoration.None }),
            style with { Decoration = UiTextDecoration.Underline });
        using var raised = Material.Text(sample, style with { BaselineShift = .2f });
        using var lowered = Material.Text(sample, style with { BaselineShift = -.2f });

        var active = plain;
        void Draw(UiImmediateContext ui)
        {
            ui.EnableRootViewportContentLayout(contentPadding: 8);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, Width, Height), new(255, 255, 255), ui.WhiteTextureId);
            active.Render(ui);
        }

        byte[] Capture(UiWidget widget)
        {
            active = widget;
            return fixture.Capture(Draw);
        }

        var ordinary = Capture(plain);
        var underlinePixels = Capture(underline);
        var strikePixels = Capture(strike);
        var bothPixels = Capture(both);
        var underlineFirst = AddedLine(underlinePixels, 8, 44);
        var underlineLast = AddedLine(underlinePixels, 44, 80);
        var strikeFirst = AddedLine(strikePixels, 8, 44);
        var strikeLast = AddedLine(strikePixels, 44, 80);
        check(underlineFirst.Count > underlineLast.Count && underlineLast.Count > 8 &&
            underlineLast.Y - underlineFirst.Y == 36,
            $"Underline uses each line advance and repeats at the measured line height ({underlineFirst}; {underlineLast})");
        check(strikeFirst.Count > strikeLast.Count && strikeLast.Count > 8 &&
            strikeFirst.Y < underlineFirst.Y && strikeLast.Y < underlineLast.Y,
            $"Strikeout uses the font's position above the underline ({strikeFirst}; {strikeLast})");
        check(AddedLine(bothPixels, underlineFirst.Y, underlineFirst.Y + 1).Count == underlineFirst.Count &&
            AddedLine(bothPixels, strikeFirst.Y, strikeFirst.Y + 1).Count == strikeFirst.Count,
            "Combined text decorations paint both lines");
        check(ordinary.AsSpan().SequenceEqual(Capture(cleared)),
            "An explicit None clears inherited decoration and retains the parent size and color");

        var raisedPixels = Capture(raised);
        var loweredPixels = Capture(lowered);
        var (plainSize, plainBaselines) = Measure(plain);
        var (raisedSize, raisedBaselines) = Measure(raised);
        var (loweredSize, loweredBaselines) = Measure(lowered);
        check(plainSize == raisedSize && plainSize == loweredSize &&
            raisedBaselines.First < plainBaselines.First && loweredBaselines.First > plainBaselines.First &&
            MathF.Abs((raisedBaselines.Last - raisedBaselines.First ?? 0) - 36) < .01f &&
            MathF.Abs((loweredBaselines.Last - loweredBaselines.First ?? 0) - 36) < .01f,
            "Baseline shift moves both reported baselines and preserves line height and advances");
        check(FirstInk(raisedPixels) < FirstInk(ordinary) && FirstInk(loweredPixels) > FirstInk(ordinary),
            "Positive baseline shift raises glyph ink and negative baseline shift lowers it");
        fixture.WriteCapturePng(Path.Combine(output, "material-text-decoration.png"), bothPixels);

        (int Y, int Count) AddedLine(byte[] painted, int top, int bottom)
        {
            var best = (Y: 0, Count: 0);
            for (var y = top; y < bottom; y++)
            {
                var added = 0;
                for (var x = 8; x < Width; x++)
                {
                    if (Pixel(painted, x, y) == ink.Rgba && Pixel(ordinary, x, y) != ink.Rgba)
                        added++;
                }
                if (added > best.Count)
                    best = (y, added);
            }
            return best;
        }

        int FirstInk(byte[] pixels)
        {
            for (var y = 8; y < 44; y++)
                for (var x = 8; x < Width; x++)
                    if (Pixel(pixels, x, y) == ink.Rgba)
                        return y;
            return 44;
        }

        (UiVector2 Size, UiTextBaselines Baselines) Measure(UiWidget widget)
        {
            var result = default((UiVector2, UiTextBaselines));
            using var frame = fixture.Build(ui =>
            {
                var size = new UiControlContext(ui).MeasureConstrained(widget,
                    new(0, float.PositiveInfinity, 0, float.PositiveInfinity), out var baselines);
                result = (size, baselines);
            });
            return result;
        }
    }

    private static uint Pixel(byte[] pixels, int x, int y)
        => BinaryPrimitives.ReadUInt32LittleEndian(pixels.AsSpan((y * Width + x) * 4, 4));
}

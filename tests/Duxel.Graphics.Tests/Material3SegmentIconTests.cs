using Duxel.Core;
using Duxel.Material3;

internal static class Material3SegmentIconTests
{
    internal static void Run(string output, Action<bool, string> check)
    {
        const int width = 320;
        const int height = 72;
        const string label = "다운로드한 항목만";
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, height));
        foreach (var expressive in new[] { false, true })
        foreach (var rtl in new[] { false, true })
        foreach (var single in new[] { false, true })
        {
            fixture.Context.SetDesign(expressive ? Material3Theme.ExpressiveDark : Material3Theme.Light);
            var description = $"single={single}, rtl={rtl}, expressive={expressive}";
            var selected = new UiState<bool>(false);
            var stateColors = new Material3SegmentedButtonStateColors(new UiColor(35, 48, 64), new UiColor(255, 255, 255));
            var active = new IconProbe(new(255, 124, 20));
            var inactive = new IconProbe(new(30, 186, 255));
            var options = new Material3SegmentedButtonOptions(Colors: new(Active: stateColors, Inactive: stateColors));
            using var reveal = Create(options with { Icons = new() { ActiveContent = active.Icon } });
            using var paired = Create(options with { Icons = new() { ActiveContent = active.Icon, InactiveContent = inactive.Icon } });
            using var hidden = Create(options with { Icons = new(Active: null) });
            var current = reveal;

            UiWidget Create(Material3SegmentedButtonOptions style)
            {
                if (!single)
                    return Material.MultiChoiceSegmentedButtonRow([Material.MultiChoiceSegmentedButton(label, selected.Binding, style)], 280);
                var binding = new UiBinding<string?>(() => selected.Value ? "file" : null, value => selected.Value = value == "file");
                return Material.SingleChoiceSegmentedButtonRow("File view", binding, [Material.SegmentedButton("file", label, style)], 280, 1);
            }
            void Draw(UiImmediateContext ui)
            {
                active.Last = inactive.Last = null;
                ui.EnableRootViewportContentLayout(contentPadding: 8);
                ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, height), new(14, 20, 29), ui.WhiteTextureId);
                using var direction = ui.BeginFluentProvider(null,
                    direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.Inherit);
                current.Render(ui);
            }

            var idle = fixture.Capture(Draw);
            var hiddenAtRest = active.Last is null;
            selected.Value = true;
            fixture.Capture(Draw);
            fixture.Context.State.AdvanceTime(.025f);
            var appearing = fixture.Capture(Draw);
            var partial = active.Last;
            fixture.Context.State.AdvanceTime(.5f);
            var shown = fixture.Capture(Draw);
            var full = active.Last;
            check(hiddenAtRest && partial is { Alpha: > 0 and < 255 } p && full is { Alpha: 255 } f &&
                p.Bounds.Width > 0 && p.Bounds.Width < f.Bounds.Width &&
                Math.Abs((p.Bounds.Y + p.Bounds.Height) - (f.Bounds.Y + f.Bounds.Height)) < .01f &&
                Math.Abs((rtl ? p.Bounds.X + p.Bounds.Width : p.Bounds.X) -
                    (rtl ? f.Bounds.X + f.Bounds.Width : f.Bounds.X)) < .01f &&
                Pixel(appearing, p.Bounds) != Pixel(idle, p.Bounds),
                $"A selected-only icon fades and scales from its bottom leading corner ({description})");
            var startX = LabelCenter(idle);
            var finishX = LabelCenter(shown);
            var displacement = (finishX - startX) * (rtl ? -1 : 1);
            check(displacement is > 10 and < 16 && fixture.Context.State.NextScheduledFrameTimeSeconds is null,
                $"The full Korean label settles a half icon slot toward the reading end and releases its deadline ({description})");
            selected.Value = false;
            fixture.Capture(Draw);
            check(active.Last is null && fixture.Context.State.NextScheduledFrameTimeSeconds is not null,
                $"The selected-only glyph leaves immediately while the label returns ({description})");

            current = paired;
            var before = fixture.Capture(Draw);
            var initialIcon = inactive.Last;
            selected.Value = true;
            fixture.Capture(Draw);
            fixture.Context.State.AdvanceTime(.025f);
            var mixed = fixture.Capture(Draw);
            var fadingOut = inactive.Last;
            var fadingIn = active.Last;
            check(initialIcon is { Alpha: 255 } initial && fadingOut is { Alpha: > 0 and < 255 } outgoing &&
                fadingIn is { Alpha: > 0 and < 255 } incoming && outgoing.Bounds == initial.Bounds && incoming.Bounds == initial.Bounds &&
                Pixel(mixed, incoming.Bounds) != Pixel(before, initial.Bounds) && Math.Abs(LabelCenter(mixed) - LabelCenter(before)) < .25,
                $"State icons crossfade in one slot and hold the label still ({description})");
            selected.Value = false;
            fixture.Capture(Draw);
            var reversed = active.Last;
            fixture.Context.State.AdvanceTime(.5f);
            fixture.Capture(Draw);
            check(reversed is not null && active.Last is null && inactive.Last is { Alpha: 255 },
                $"Reversing a crossfade remains continuous and settles on the inactive icon ({description})");

            selected.Value = true;
            using (fixture.Build(Draw, input: null, prefersReducedMotion: true))
                check(active.Last is { Alpha: 255 } && inactive.Last is null &&
                    fixture.Context.State.NextScheduledFrameTimeSeconds is null,
                    $"The host reduced-motion setting applies the final icon immediately ({description})");
            current = hidden;
            var noIcon = fixture.Capture(Draw);
            check(active.Last is null && inactive.Last is null && Math.Abs(LabelCenter(noIcon) - startX) < .25,
                $"An explicitly empty state icon keeps the label centered ({description})");
            fixture.WriteCapturePng(Path.Combine(output, $"segment-icons-{expressive}-{rtl}-{single}.png"), mixed);
        }

        static uint Pixel(byte[] pixels, UiRect glyph)
        {
            var x = (int)(glyph.X + glyph.Width / 2);
            var y = (int)(glyph.Y + glyph.Height / 2);
            var offset = (y * width + x) * 4;
            return (uint)(pixels[offset] << 16 | pixels[offset + 1] << 8 | pixels[offset + 2]);
        }

        static double LabelCenter(byte[] pixels)
        {
            var count = 0;
            var sum = 0;
            for (var y = 12; y < height - 12; y++)
            for (var x = 24; x < width - 24; x++)
            {
                var offset = (y * width + x) * 4;
                if (pixels[offset] != 255 || pixels[offset + 1] != 255 || pixels[offset + 2] != 255) continue;
                count++;
                sum += x;
            }
            return count == 0 ? double.NaN : (double)sum / count;
        }
    }

    private readonly record struct IconPaint(UiRect Bounds, byte Alpha);

    private sealed class IconProbe(UiColor color)
    {
        internal IconPaint? Last { get; set; }
        internal UiMenuIcon Icon => new((context, bounds, ink, _, _) =>
        {
            var alpha = (byte)(ink.Rgba >> 24);
            Last = new(bounds, alpha);
            context.Frame(bounds, new UiColor((color.Rgba & 0xFFFFFF) | ((uint)alpha << 24)), default, 0, 0);
        });
    }
}

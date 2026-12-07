using System.Buffers.Binary;
using Duxel.Core;
using Duxel.Material3;

internal static class Material3BadgeRenderingTests
{
    private const int Width = 520, Height = 230;
    private static readonly UiInputState Idle = new(new(-100, -100), false, false, false, false,
        false, false, 0, 0, [], [], default, default);
    private static readonly UiColor Fill = new(54, 123, 104);
    private static readonly UiColor Ink = new(246, 248, 124);
    private static readonly Material3BadgeOptions Options = new(Fill, Ink);

    internal static void Run(string output, Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(Width, Height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Dark);
        UiWidget? sample = null;
        var rtl = false;
        UiRect? paintClip = null;
        void Draw(UiImmediateContext ui)
        {
            ui.EnableRootViewportContentLayout(contentPadding: 24);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, Width, Height), ui.GetStyle().WindowBg, ui.WhiteTextureId);
            using var direction = ui.BeginFluentProvider(null, direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.LeftToRight);
            using var clip = paintClip is { } bounds ? ui.BeginControlClip(bounds) : default;
            sample!.Render(ui);
        }
        byte[] Frame(UiInputState? input = null, float textScale = 1)
            => fixture.Capture(Draw, input ?? Idle, textSettings: new UiTextSettings(textScale, 1, true, true));

        using (var dot = Material.Badge(Options))
        using (var readable = Material.Badge("읽지 않음", Options))
        using (var content = Material.Badge(Material.Icon(Material3Symbol.Check, 12), Options))
        {
            sample = dot;
            var dotPaint = ColorBounds(Frame(), Fill, tolerance: 48);
            sample = readable;
            var regular = Frame();
            var enlarged = Frame(textScale: 2);
            var regularFill = ColorBounds(regular, Fill);
            var enlargedFill = ColorBounds(enlarged, Fill);
            var regularInk = ColorBounds(regular, Ink);
            var enlargedInk = ColorBounds(enlarged, Ink);
            check(dotPaint.Width == 6 && dotPaint.Height == 6 && regularFill.Height == 16 && regularFill.Width > 16,
                $"The badge uses the dot and content token sizes ({dotPaint}, {regularFill})");
            check(enlargedFill.Height == 32 && enlargedInk.Height > regularInk.Height &&
                enlargedInk.X > enlargedFill.X && enlargedInk.X + enlargedInk.Width < enlargedFill.X + enlargedFill.Width &&
                enlargedInk.Y > enlargedFill.Y && enlargedInk.Y + enlargedInk.Height < enlargedFill.Y + enlargedFill.Height,
                $"The badge fits enlarged Korean glyphs and their ink stays within the capsule ({enlargedFill}, {enlargedInk})");
            fixture.WriteCapturePng(Path.Combine(output, "material-badge-enlarged-korean.png"), enlarged);
            sample = content;
            var icon = Frame();
            var iconFill = ColorBounds(icon, Fill, tolerance: 48);
            var iconInk = ColorBounds(icon, Ink);
            check(iconFill is { Width: 20, Height: 16 } && iconInk.Width > 0,
                $"A badge accepts a widget and provides its configured content color ({iconFill}, {iconInk})");
        }

        var clicks = 0;
        var wide = new UiState<bool>(false);
        using var withBadge = Material.BadgedBox(
            Dux.SizedBox(Material.Surface("Anchor", Material.Text("Open"), () => clicks++, padding: 0), width: 64, height: 48),
            Material.Badge(() => wide.Value ? "99+" : "", Options));
        using var plain = Dux.Row(new UiFlexOptions(Spacing: 8, MainAxisSize: UiMainAxisSize.Min),
            withBadge, Dux.SizedBox(Material.Button("Next", () => { }), width: 80, height: 48));
        sample = plain;
        var dots = Frame();
        var anchor = Button("Anchor").Node.Bounds;
        var neighbor = Button("Next").Node.Bounds;
        var dotAtAnchor = ColorBounds(dots, Fill, tolerance: 48);
        wide.Value = true;
        var ltrImage = Frame();
        var ltr = ColorBounds(ltrImage, Fill, tolerance: 48);
        check(anchor.Width == 64 && anchor.Height == 48 && Button("Anchor").Node.Bounds == anchor &&
            Button("Next").Node.Bounds == neighbor &&
            dotAtAnchor == new UiRect(anchor.X + 58, anchor.Y, 6, 6) && ltr.X == anchor.X + anchor.Width - 12 &&
            ltr.Y == anchor.Y - 2 && ltr.X + ltr.Width > anchor.X + anchor.Width,
            $"Badge size and state do not shift the anchor or adjacent control ({dotAtAnchor}, {ltr})");
        fixture.WriteCapturePng(Path.Combine(output, "material-badge-ltr.png"), ltrImage);

        var point = new UiVector2(anchor.X + anchor.Width - 5, anchor.Y + 7);
        Frame(Idle with { MousePosition = point, LeftMouseDown = true, LeftMousePressed = true });
        Frame(Idle with { MousePosition = point, LeftMouseReleased = true });
        check(clicks == 1, "The badge overlay does not consume a click on the anchor");

        rtl = true;
        var rtlImage = Frame();
        var rtlBadge = ColorBounds(rtlImage, Fill, tolerance: 48);
        check(rtlBadge.X + rtlBadge.Width == anchor.X + 12 && rtlBadge.X < anchor.X &&
            rtlBadge.Y == ltr.Y && rtlBadge.Width == ltr.Width && rtlBadge.Height == ltr.Height,
            $"The badge mirrors its position at the logical end in RTL ({ltr}, {rtlBadge})");
        fixture.WriteCapturePng(Path.Combine(output, "material-badge-rtl.png"), rtlImage);

        paintClip = anchor;
        var clipped = ColorBounds(Frame(), Fill);
        check(clipped.X >= anchor.X && clipped.Y >= anchor.Y && clipped.Width > 0 && clipped.Width < rtlBadge.Width,
            "The badge can overflow its anchor while respecting the enclosing clip");

        rtl = false;
        paintClip = null;
        using var smallAnchor = Dux.Row(new UiFlexOptions(MainAxisSize: UiMainAxisSize.Min),
            Material.BadgedBox(Material.Icon(Material3Symbol.Check, 12), Material.Badge("99+", Options)));
        sample = smallAnchor;
        var smallAnchorBadge = ColorBounds(Frame(textScale: 2), Fill, tolerance: 48);
        check(smallAnchorBadge.Width > 32 && smallAnchorBadge.Height == 32,
            $"An enlarged badge keeps its size on a tightly allocated small icon ({smallAnchorBadge})");

        var forced = new UiForcedColorPalette(new(4, 8, 16), new(240, 230, 220), new(110, 120, 130),
            new(10, 90, 180), new(250, 240, 230), new(30, 200, 220), new(20, 30, 40), new(210, 220, 230));
        fixture.Context.SetDesign(Material3Theme.Dark with { Theme = forced.Apply(Material3Theme.Dark.Theme) });
        using var contrast = Material.Badge("3", Options);
        paintClip = null;
        sample = contrast;
        var forcedImage = Frame();
        var forcedFill = ColorBounds(forcedImage, forced.Highlight, tolerance: 48);
        var forcedInk = ColorBounds(forcedImage, forced.HighlightText);
        check(forcedFill.Width == 16 && forcedInk.Width > 0 && ColorBounds(forcedImage, Fill).Width == 0,
            $"System contrast colors override a custom badge palette ({forcedFill}, {forcedInk})");
        check(!tree.CaptureSnapshot().Elements.Any(item => item.Node.Focusable), "A text badge is a decorative, nonfocusable widget");

        UiAccessibilityElement Button(string name) => tree.CaptureSnapshot().Elements.Single(item =>
            item.Node.Name == name && item.Node.Role == UiAccessibilityRole.Button);
    }

    private static UiRect ColorBounds(byte[] pixels, UiColor color, int tolerance = 0)
    {
        var left = Width;
        var right = -1;
        var top = Height;
        var bottom = -1;
        for (var y = 0; y < Height; y++)
            for (var x = 0; x < Width; x++)
            {
                var pixel = BinaryPrimitives.ReadUInt32LittleEndian(pixels.AsSpan((y * Width + x) * 4, 4));
                if (pixel != color.Rgba && (tolerance == 0 || ColorDistance(pixel, color.Rgba) > tolerance))
                    continue;
                left = Math.Min(left, x);
                right = Math.Max(right, x);
                top = Math.Min(top, y);
                bottom = Math.Max(bottom, y);
            }
        return right < left ? default : new UiRect(left, top, right - left + 1, bottom - top + 1);
    }

    private static int ColorDistance(uint left, uint right)
        => Math.Abs((byte)left - (byte)right) + Math.Abs((byte)(left >> 8) - (byte)(right >> 8)) +
            Math.Abs((byte)(left >> 16) - (byte)(right >> 16));
}

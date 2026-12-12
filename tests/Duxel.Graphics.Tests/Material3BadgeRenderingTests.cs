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
        UiBoxConstraints? badgeHostConstraints = null;
        void Draw(UiImmediateContext ui)
        {
            ui.EnableRootViewportContentLayout(contentPadding: 24);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, Width, Height), ui.GetStyle().WindowBg, ui.WhiteTextureId);
            using var direction = ui.BeginFluentProvider(null, direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.LeftToRight);
            using var clip = paintClip is { } bounds ? ui.BeginControlClip(bounds) : default;
            if (badgeHostConstraints is { } constraints)
            {
                var size = sample!.MeasureConstrained(ui, constraints);
                var position = ui.GetCursorPos();
                ui.RenderParentDataChild(sample, null, new(position.X, position.Y, size.X, size.Y), ui.ControlClipRect);
            }
            else sample!.Render(ui);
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

        using var constrainedBadge = Material.BadgedBox(Material.Icon(Material3Symbol.Check, 12), Material.Badge("99+", Options));
        sample = constrainedBadge;
        badgeHostConstraints = new(0, 26, 0, 10);
        var narrowBadge = ColorBounds(Frame(textScale: 2), Fill, tolerance: 48);
        badgeHostConstraints = new(0, 32, 0, 10);
        var widenedBadge = ColorBounds(Frame(textScale: 2), Fill, tolerance: 48);
        check(narrowBadge is { Width: 26, Height: 10 } && widenedBadge is { Width: 32, Height: 10 },
            $"BadgedBox applies the explicit parent maxima even when the anchor keeps the same size ({narrowBadge}, {widenedBadge})");
        badgeHostConstraints = null;

        var anchorFill = new UiColor(120, 82, 196);
        using var forcedAnchorWidth = Dux.SizedBox(Material.BadgedBox(
            Material.Surface(Dux.SizedBox(width: 14, height: 8), new Material3SurfaceOptions(ContainerColor: anchorFill)),
            Material.Badge(Options)), width: 32, height: 18);
        sample = forcedAnchorWidth;
        var ltrFixed = Frame();
        var alignedDot = ColorBounds(ltrFixed, Fill, tolerance: 48);
        rtl = true;
        var rtlFixed = Frame();
        var alignedRtlDot = ColorBounds(rtlFixed, Fill, tolerance: 48);
        check(alignedDot == new UiRect(44, 32, 6, 6) && alignedRtlDot == new UiRect(30, 32, 6, 6),
            $"A tight parent width changes the badge slot while the dot stays at its natural size in LTR and RTL ({alignedDot}, {alignedRtlDot})");
        var fixedAnchor = ColorBounds(ltrFixed, anchorFill, tolerance: 20);
        check(fixedAnchor == new UiRect(33, 29, 14, 8) && ColorBounds(rtlFixed, anchorFill, tolerance: 20) == fixedAnchor,
            $"BadgedBox keeps its anchor's measured size and centers it in the assigned slot ({fixedAnchor})");
        rtl = false;

        var anchorInk = new UiColor(229, 241, 178);
        UiWidget MultilineAnchor() => Material.ProvideTextStyle(Material.Text("첫 줄\n둘째 줄"), new UiTextDefaults(Color: anchorInk));
        using var plainTextAnchor = Dux.SizedBox(Dux.Center(MultilineAnchor()), width: 140, height: 64);
        using var badgedTextAnchor = Dux.SizedBox(
            Material.BadgedBox(MultilineAnchor(), Material.Badge("99+", Options)), width: 140, height: 64);
        sample = plainTextAnchor;
        var textBefore = ColorBounds(Frame(), anchorInk, tolerance: 20);
        sample = badgedTextAnchor;
        var textAfter = ColorBounds(Frame(), anchorInk, tolerance: 20);
        check(textBefore is { Width: > 0, Height: > 20 } && textAfter == textBefore,
            $"An overflowing badge leaves the multiline anchor glyph positions intact ({textBefore}, {textAfter})");

        var peerInk = new UiColor(238, 126, 232);
        UiWidget BaselineText(string text, UiColor color) => Material.ProvideTextStyle(Material.Text(text),
            new UiTextDefaults(FontSize: 16, LineHeight: 24, Color: color));
        using (var reference = Dux.SizedBox(Dux.Center(BaselineText("H\nH", anchorInk)), width: 96, height: 72))
        using (var badged = Dux.SizedBox(Material.BadgedBox(BaselineText("H\nH", anchorInk),
            Material.Badge("99+", Options)), width: 96, height: 72))
        using (var icon = Material.BadgedBox(Material.Icon(Material3Symbol.Check), Material.Badge("99+", Options)))
        {
            UiTextBaselines referenceLines = default, reportedLines = default, iconLines = default;
            fixture.Capture(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 24);
                var fit = UiBoxConstraints.Loose(new(Width, Height));
                badged.MeasureConstrained(ui, fit);
                reference.MeasureConstrained(ui, fit, out referenceLines);
                badged.MeasureConstrained(ui, fit, out reportedLines);
                icon.MeasureConstrained(ui, fit, out iconLines);
            }, Idle);
            check(referenceLines.First is > 12 && referenceLines.Last - referenceLines.First == 24 &&
                reportedLines == referenceLines && iconLines == default,
                $"The assigned slot reports only its centered anchor's baselines, even after a size-only pass ({referenceLines}, {reportedLines}, {iconLines})");
        }

        using var baselineRow = Dux.Row(new UiFlexOptions(Spacing: 24, CrossAxisAlignment: UiCrossAxisAlignment.FirstBaseline),
            Dux.SizedBox(Material.BadgedBox(BaselineText("H\nH", anchorInk), Material.Badge("99+", Options)), width: 96, height: 72),
            Dux.Flexible(BaselineText("H", peerInk)));
        sample = baselineRow;
        var firstAligned = Frame();
        var firstAnchorInk = ColorBounds(firstAligned, anchorInk, tolerance: 20);
        var firstPeerInk = ColorBounds(firstAligned, peerInk, tolerance: 20);
        baselineRow.Options = baselineRow.Options with { CrossAxisAlignment = UiCrossAxisAlignment.LastBaseline };
        var lastAligned = Frame();
        var lastAnchorInk = ColorBounds(lastAligned, anchorInk, tolerance: 20);
        var lastPeerInk = ColorBounds(lastAligned, peerInk, tolerance: 20);
        check(firstAnchorInk.Width > 0 && firstPeerInk.Width > 0 && firstAnchorInk.Y == firstPeerInk.Y &&
            lastAnchorInk == firstAnchorInk && lastPeerInk.Y == lastAnchorInk.Y + 24,
            $"FirstBaseline and LastBaseline place the peer alongside the corresponding anchor glyphs ({firstAnchorInk}, {firstPeerInk}; {lastAnchorInk}, {lastPeerInk})");
        fixture.WriteCapturePng(Path.Combine(output, "material-badged-last-baseline.png"), lastAligned);

        UiWidget DirectText(string text, UiColor color) =>
            Material.ProvideTextStyle(Material.Text(text), new UiTextDefaults(Color: color));
        using var directRow = Dux.Row(new UiFlexOptions(Spacing: 24, CrossAxisAlignment: UiCrossAxisAlignment.FirstBaseline),
            Material.BadgedBox(DirectText("H\r\nH\n\nH", anchorInk), Material.Badge(Options)),
            DirectText("H", peerInk));
        sample = directRow;
        var directFirst = Frame();
        var directAnchorInk = ColorBounds(directFirst, anchorInk, tolerance: 20);
        var directFirstPeer = ColorBounds(directFirst, peerInk, tolerance: 20);
        directRow.Options = directRow.Options with { CrossAxisAlignment = UiCrossAxisAlignment.LastBaseline };
        var directLast = Frame();
        var directLastAnchor = ColorBounds(directLast, anchorInk, tolerance: 20);
        var directLastPeer = ColorBounds(directLast, peerInk, tolerance: 20);
        check(directAnchorInk.Width > 0 && directFirstPeer.Width > 0 && directLastPeer.Width > 0 &&
            MathF.Abs(directFirstPeer.Y - directAnchorInk.Y) <= 1 &&
            MathF.Abs(directLastPeer.Y + directLastPeer.Height - directLastAnchor.Y - directLastAnchor.Height) <= 1 &&
            directLastPeer.Y > directFirstPeer.Y && directLastAnchor.Height == directAnchorInk.Height,
            $"Unstyled direct text aligns a peer to the actual first and last visible anchor lines ({directAnchorInk}, {directFirstPeer}; {directLastAnchor}, {directLastPeer})");
        var nativeFont = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf");
        DirectTextLineBaselineChecks.Run(Duxel.Platform.Windows.WindowsPlatformTextBackend.Instance, nativeFont, check);

        var selection = new UiState<string?>("other");
        const string decoratedLabel = "Files";
        using var tabRow = Dux.SizedBox(Material.PrimaryTabRow("Files and other",
            [new("files", decoratedLabel, IconOnly: true)
                { IconContent = Material.BadgedBox(Material.Icon(Material3Symbol.Menu), Material.Badge("99+", Options)) },
                new("other", "Other")], selection.Binding), width: 144, height: 48);
        sample = tabRow;
        var limitedImage = Frame(textScale: 2);
        var limited = ColorBounds(limitedImage, Fill, tolerance: 48);
        var limitedTab = Tab(decoratedLabel).Node.Bounds;
        check(limited.Width == smallAnchorBadge.Width && limited.Height == smallAnchorBadge.Height &&
            limited.X + limited.Width == limitedTab.X + limitedTab.Width && limited.Y == limitedTab.Y,
            $"A Material tab moves a wide badge inside its end and top bounds without cropping it ({limited}, {limitedTab})");
        var badgePoint = new UiVector2(limited.X + limited.Width / 2, limited.Y + limited.Height / 2);
        Frame(Idle with { MousePosition = badgePoint, LeftMouseDown = true, LeftMousePressed = true }, textScale: 2);
        Frame(Idle with { MousePosition = badgePoint, LeftMouseReleased = true }, textScale: 2);
        check(selection.Value == "files" && Tab(decoratedLabel).Node.Selected == true,
            "A badge in a tab icon is decorative and leaves the whole tab selectable");

        rtl = true;
        var mirroredImage = Frame(textScale: 2);
        var mirrored = ColorBounds(mirroredImage, Fill, tolerance: 48);
        var rtlTab = Tab(decoratedLabel).Node.Bounds;
        check(mirrored.X == rtlTab.X && mirrored.Y == rtlTab.Y && mirrored.Width == limited.Width,
            $"The logical end bound is the left edge for an RTL Material tab ({mirrored}, {rtlTab})");
        fixture.WriteCapturePng(Path.Combine(output, "material-tab-badge-ltr.png"), limitedImage);
        fixture.WriteCapturePng(Path.Combine(output, "material-tab-badge-rtl.png"), mirroredImage);
        rtl = false;

        var indicatorWidth = 0f;
        using var customIconTab = Dux.SizedBox(Material.PrimaryTabRow("Measured icon", [
            new Material3TabItem("files", decoratedLabel, IconOnly: true)
            {
                IconContent = Dux.SizedBox(Material.Icon(Material3Symbol.Menu), width: 66, height: 24)
            },
            new Material3TabItem("other", "Other")
        ], selection.Binding, new Material3TabRowAppearance
        {
            MatchIndicatorContent = true,
            IndicatorLayout = new()
            {
                Calculate = request =>
                {
                    indicatorWidth = request.GetTabPosition(request.SelectedIndex).ContentWidth;
                    return request.DefaultBounds;
                }
            }
        }), width: 144, height: 48);
        sample = customIconTab;
        Frame();
        check(indicatorWidth == 34, $"A tab with only a custom icon measures its actual indicator content width ({indicatorWidth})");

        var chosenFill = new UiColor(204, 75, 132);
        Material3NavigationItem[] Destinations() =>
        [
            new("files", decoratedLabel, Material3Symbol.Menu, IconOnly: true)
            {
                IconContent = Material.BadgedBox(Material.Icon(Material3Symbol.Menu), Material.Badge("99+", Options)),
                SelectedIconContent = Material.BadgedBox(Material.Icon(Material3Symbol.Check),
                    Material.Badge("99+", new Material3BadgeOptions(chosenFill, Ink)))
            },
            new("other", "Other", Material3Symbol.More, IconOnly: true)
        ];
        using var bar = Material.NavigationBar("Navigation bar", selection.Binding, Destinations(), reducedMotion: true);
        using var rail = Material.NavigationRail("Navigation rail", selection.Binding, Destinations(), reducedMotion: true);
        using var shortBar = Material.ShortNavigationBar("Short navigation bar", selection.Binding, Destinations(), reducedMotion: true);
        var expanded = new UiState<bool>(true);
        using var wideRail = Material.WideNavigationRail("Wide navigation rail", selection.Binding, Destinations(), expanded.Binding, reducedMotion: true);
        CheckDestination(bar, "navigation bar");
        CheckDestination(rail, "navigation rail");
        CheckDestination(shortBar, "short navigation bar");
        CheckDestination(wideRail, "expanded navigation rail");

        void CheckDestination(UiWidget control, string name)
        {
            sample = control;
            selection.Value = "other";
            var normal = ColorBounds(Frame(textScale: 2), Fill, tolerance: 32);
            var destination = Tab(decoratedLabel).Node.Bounds;
            selection.Value = "files";
            var active = Frame(textScale: 2);
            var selectedBadge = ColorBounds(active, chosenFill, tolerance: 32);
            check(MathF.Abs(normal.Width - smallAnchorBadge.Width) <= 1 && normal.Height == smallAnchorBadge.Height &&
                normal.X >= destination.X && normal.X + normal.Width <= destination.X + destination.Width &&
                normal.Y >= destination.Y && selectedBadge.Height == normal.Height &&
                MathF.Abs(selectedBadge.Width - normal.Width) <= 1 && MathF.Abs(selectedBadge.X - normal.X) <= 1 &&
                selectedBadge.Y == normal.Y && ColorBounds(active, Fill, tolerance: 32) == default,
                $"The {name} bounds the owned badge and paints the selected icon without shifting the destination ({normal}, {selectedBadge}, {destination})");
        }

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
        UiAccessibilityElement Tab(string name) => tree.CaptureSnapshot().Elements.Single(item =>
            item.Node.Name == name && item.Node.Role == UiAccessibilityRole.Tab);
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

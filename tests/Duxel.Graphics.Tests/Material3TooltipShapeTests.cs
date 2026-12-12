using System.Buffers.Binary;
using Duxel.Core;
using Duxel.Material3;

internal static class Material3TooltipShapeTests
{
    internal static void Run(Action<bool, string> check)
    {
        const int width = 500;
        const int height = 280;
        var fill = new UiColor(27, 71, 92);
        var background = new UiColor(233, 225, 222);
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        var corners = new Material3SurfaceCorners(TopStart: new(Radius: 24));
        var caret = new Material3TooltipCaretSize(28, 12);
        foreach (var rightToLeft in new[] { false, true })
        foreach (var rich in new[] { false, true })
        {
            using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, height));
            using var tree = new UiAccessibilityTree();
            fixture.Context.SetAccessibilityTree(tree);
            var state = new Material3TooltipState();
            var target = Material.Button("Shape anchor", () => { });
            var content = Dux.SizedBox(Material.Text("Tooltip body"), width: 114, height: 42);
            var tooltip = rich
                ? Material.RichTooltip(target, content, "Shaped tooltip", state,
                    options: new(Position: UiPopupPosition.Below, Persistent: true, ContainerColor: fill, ShadowElevation: 0)
                    { Corners = corners, CaretSize = caret })
                : Material.PlainTooltip(target, content, "Shaped tooltip", state,
                    options: new(Position: UiPopupPosition.Below, Persistent: true, ContainerColor: fill)
                    { Corners = corners, CaretSize = caret });
            using var root = Material3Theme.Scope(tooltip, Material3Theme.Light);
            root.Direction = rightToLeft ? UiFlowDirection.RightToLeft : UiFlowDirection.LeftToRight;
            var tier = int.MinValue;
            byte[] Frame(UiVector2? pointer = null) => fixture.Capture(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 56);
                ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, height), background, ui.WhiteTextureId);
                tier = ui.GetHoveredPopupTier();
                root.Render(ui);
            }, pointer is { } at ? idle with { MousePosition = at } : idle, prefersReducedMotion: true);
            UiRect Bounds(string name) => tree.CaptureSnapshot().Elements.Single(e => e.Node.Name == name).Node.Bounds;
            state.Show();
            var pixels = Frame();
            var tip = Bounds("Shaped tooltip");
            var anchor = Bounds("Shape anchor");
            UiColor Pixel(UiVector2 point) => new(BinaryPrimitives.ReadUInt32LittleEndian(
                pixels.AsSpan(((int)point.Y * width + (int)point.X) * 4, 4)));
            var left = new UiVector2(tip.X + 2, tip.Y + 2);
            var right = new UiVector2(tip.X + tip.Width - 3, tip.Y + 2);
            var rounded = rightToLeft ? right : left;
            var square = rightToLeft ? left : right;
            check(Pixel(rounded) == background && Pixel(square) == fill,
                $"Tooltip corners mirror with flow direction (rich={rich}, RTL={rightToLeft})");
            var center = anchor.X + anchor.Width / 2;
            var caretInside = new UiVector2(center, tip.Y - 10);
            var caretOutside = new UiVector2(center + 11, tip.Y - 10);
            check(Pixel(caretInside) == fill && Pixel(caretOutside) == background,
                $"Custom caret size draws the longer triangle (rich={rich}, RTL={rightToLeft}, tip={tip}, anchor={anchor})");
            _ = Frame(rounded);
            var roundedTier = tier;
            _ = Frame(caretOutside);
            var outsideTier = tier;
            _ = Frame(square);
            var squareTier = tier;
            _ = Frame(caretInside);
            check(roundedTier == int.MinValue && outsideTier == int.MinValue && squareTier > 0 && tier > 0,
                $"Only painted corners and the actual caret block lower popup tiers (rich={rich}, RTL={rightToLeft})");
        }

        var bounds = new UiRect(10, 10, 40, 50);
        var arrow = new UiPopupArrow(new(10, 2), new(-80, 10), new(100, 10));
        var fitted = arrow.FitToEdge(bounds, new(13, 15, 0, 0));
        check(fitted is { BaseStart.X: 23, BaseEnd.X: 35, Tip.X: 29 }, "Caret width fits the remaining straight edge");
        CheckJoinedCaretOutline(check);
        CheckCaretPaintAndShadow(check);
        CheckContentAndShadow(check);
        CheckThemeShape(check);
    }

    private static void CheckThemeShape(Action<bool, string> check)
    {
        const int width = 460;
        const int height = 240;
        var fill = new UiColor(23, 110, 145);
        var background = new UiColor(240, 237, 240);
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        var cut = new Material3ThemeShape(Corners: new(TopStart: new(24), TopEnd: new(4)), CutCorners: true);
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetDesign(Material3Theme.Light);
        fixture.Context.SetAccessibilityTree(tree);
        foreach (var rich in new[] { false, true })
        foreach (var rtl in new[] { false, true })
        foreach (var explicitCorners in new[] { false, true })
        {
            var state = new Material3TooltipState(new Material3TooltipGroup());
            var anchor = Material.Button("Anchor", static () => { });
            var content = Dux.SizedBox(Material.Text("도움말이 있는 항목"), width: 86, height: 48);
            var corners = explicitCorners ? new Material3SurfaceCorners() : null;
            var tip = rich ? Material.RichTooltip(anchor, content, "Theme tooltip", state,
                options: new(Position: UiPopupPosition.Below, Persistent: true, WithCaret: true, ContainerColor: fill, ShadowElevation: 0)
                { Corners = corners })
                : Material.PlainTooltip(anchor, content, "Theme tooltip", state,
                new(Position: UiPopupPosition.Below, Persistent: true, WithCaret: true, ContainerColor: fill) { Corners = corners });
            var shapes = rich ? new Material3ThemeShapes(Medium: cut) : new Material3ThemeShapes(ExtraSmall: cut);
            using var root = Material.MaterialTheme(Material.MaterialTheme(tip), new(Shapes: shapes));
            var tier = int.MinValue;
            byte[] Frame(UiVector2? pointer = null) => fixture.Capture(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 48);
                ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, height), background, ui.WhiteTextureId);
                using var direction = ui.BeginFluentProvider(null, direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.LeftToRight);
                root.Render(ui);
                tier = ui.GetHoveredPopupTier();
            }, pointer is { } at ? idle with { MousePosition = at } : idle, prefersReducedMotion: true);
            state.Show();
            var pixels = Frame();
            var surface = tree.CaptureSnapshot().Elements.Single(e => e.Node.Name == "Theme tooltip").Node.Bounds;
            var leading = new UiVector2(rtl ? surface.X + surface.Width - 8 : surface.X + 7, surface.Y + 9);
            var trailing = new UiVector2(rtl ? surface.X + 7 : surface.X + surface.Width - 8, surface.Y + 9);
            UiColor Pixel(UiVector2 at) => new(BinaryPrimitives.ReadUInt32LittleEndian(
                pixels.AsSpan(((int)at.Y * width + (int)at.X) * 4, 4)));
            check(Pixel(leading) == (explicitCorners ? fill : background) && Pixel(trailing) == fill,
                $"Tooltip theme cut corner mirrors and respects explicit outline (rich={rich}, RTL={rtl}, explicit={explicitCorners})");
            _ = Frame(leading);
            var leadingTier = tier;
            _ = Frame(trailing);
            check((leadingTier > 0) == explicitCorners && tier > 0,
                $"Tooltip theme cut corner matches its popup hit area (rich={rich}, RTL={rtl}, explicit={explicitCorners})");
            var button = tree.CaptureSnapshot().Elements.Single(e => e.Node.Name == "Anchor").Node.Bounds;
            var caret = new UiVector2(Math.Clamp(button.X + button.Width * .5f, surface.X + 32, surface.X + surface.Width - 12), surface.Y - 2);
            check(Pixel(caret) == fill, $"Tooltip caret stays joined to its theme outline (rich={rich}, RTL={rtl}, explicit={explicitCorners})");
        }
    }

    private static void CheckJoinedCaretOutline(Action<bool, string> check)
    {
        var radii = new UiCornerRadii(28, 28, 28, 28);
        var anchor = new UiRect(160, 120, 40, 40);
        var viewport = new UiRect(0, 0, 400, 300);
        foreach (var position in new[] { UiPopupPosition.Above, UiPopupPosition.Below, UiPopupPosition.Before, UiPopupPosition.After })
        {
            var layout = UiPopupPlacement.Arrange(anchor, new(56, 56), viewport,
                new UiPopupPositioning { Position = position, ArrowWidth = 24, ArrowHeight = 12 });
            var body = layout.Bounds;
            var arrow = layout.Arrow!.Value.FitToEdge(body, radii)!.Value;
            using var surface = new UiPopupSurface();
            var polygon = surface.CaretOutline(body, radii, arrow);
            var bounds = UiPopupCaretOutline.IncludeTip(body, arrow.Tip);
            var center = new UiVector2(body.X + body.Width * .5f, body.Y + body.Height * .5f);
            var outsideBody = new UiVector2(arrow.Tip.X * .9f + center.X * .1f, arrow.Tip.Y * .9f + center.Y * .1f);
            var shift = new UiVector2(10, 16);
            UiVector2 Translate(UiVector2 p) => new(p.X + shift.X, p.Y + shift.Y);
            var moved = surface.CaretOutline(body with { X = body.X + shift.X, Y = body.Y + shift.Y }, radii,
                new(Translate(arrow.Tip), Translate(arrow.BaseStart), Translate(arrow.BaseEnd)));
            check(polygon is not null && polygon.Contains(bounds, outsideBody) && !radii.Contains(body, outsideBody) &&
                polygon.Contains(bounds, center) && !polygon.Contains(bounds, new(body.X + 1, body.Y + 1)) &&
                ReferenceEquals(polygon, moved),
                $"The caret joins a fully rounded edge and its outline is reused after translation ({position})");
        }
    }

    private static void CheckCaretPaintAndShadow(Action<bool, string> check)
    {
        const int width = 480;
        const int height = 240;
        var fill = new UiColor(18, 96, 158, 128);
        var background = new UiColor(235, 223, 217);
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        UiColor Pixel(byte[] pixels, float x, float y) => new(BinaryPrimitives.ReadUInt32LittleEndian(
            pixels.AsSpan(((int)y * width + (int)x) * 4, 4)));
        (byte[] Pixels, UiRect Bounds) Render(float elevation)
        {
            var half = new Material3CornerSize(Percent: 50);
            var state = new Material3TooltipState(new Material3TooltipGroup());
            var body = Dux.SizedBox(Material.Text("Body"), width: 94, height: 34);
            using var tooltip = Material.PlainTooltip(Material.Button("Connected arrow", () => { }), body, "Joined tooltip", state,
                new(Position: UiPopupPosition.After, Gap: 16, ContainerColor: fill, ShadowElevation: elevation)
                { Corners = new(half, half, half, half), CaretSize = new(24, 12) });
            state.Show();
            var pixels = fixture.Capture(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 65);
                ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, height), background, ui.WhiteTextureId);
                tooltip.Render(ui);
            }, idle, prefersReducedMotion: true);
            return (pixels, tree.CaptureSnapshot().Elements.Single(e => e.Node.Name == "Joined tooltip").Node.Bounds);
        }
        var flat = Render(0);
        var elevated = Render(4);
        var bounds = flat.Bounds;
        var y = bounds.Y + bounds.Height * .5f;
        var inside = Pixel(flat.Pixels, bounds.X + 4, y);
        check(inside != background && Pixel(flat.Pixels, bounds.X + 1, y) == inside && Pixel(flat.Pixels, bounds.X - 2, y) == inside,
            "A translucent caret and curved body share one fill without a dark overlap or a seam");
        check(elevated.Bounds == bounds && Pixel(flat.Pixels, bounds.X - 14, y) == background &&
            Pixel(elevated.Pixels, bounds.X - 14, y) != background,
            "The combined outline casts a shadow beyond the caret tip without expanding layout");
    }

    private static void CheckContentAndShadow(Action<bool, string> check)
    {
        const int width = 400;
        const int height = 240;
        var fill = new UiColor(15, 60, 90);
        var childFill = new UiColor(209, 56, 112);
        var background = new UiColor(223, 211, 207);
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        UiColor Pixel(byte[] pixels, float x, float y) => new(BinaryPrimitives.ReadUInt32LittleEndian(
            pixels.AsSpan(((int)y * width + (int)x) * 4, 4)));
        (byte[] Pixels, UiRect Bounds) Render(float elevation)
        {
            var outline = new Material3SurfaceCorners(TopStart: new(Radius: 36));
            var state = new Material3TooltipState(new Material3TooltipGroup());
            var content = Material.Surface(Dux.SizedBox(Material.Text("Body"), width: 104, height: 42),
                new Material3SurfaceOptions(ContainerColor: childFill));
            using var tooltip = Material.PlainTooltip(Material.Button("Clip anchor", () => { }), content, "Clipped tooltip", state,
                new(Position: UiPopupPosition.Below, ContainerColor: fill, ShadowElevation: elevation) { Corners = outline });
            state.Show();
            var pixels = fixture.Capture(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 48);
                ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, height), background, ui.WhiteTextureId);
                tooltip.Render(ui);
            }, idle, prefersReducedMotion: true);
            var bounds = tree.CaptureSnapshot().Elements.Single(e => e.Node.Name == "Clipped tooltip").Node.Bounds;
            return (pixels, bounds);
        }
        var plain = Render(0);
        var elevated = Render(4);
        var bounds = plain.Bounds;
        check(Pixel(plain.Pixels, bounds.X + 9, bounds.Y + 6) == background &&
            Pixel(plain.Pixels, bounds.X + bounds.Width - 10, bounds.Y + 6) == childFill,
            "Popup content is clipped to the resolved asymmetric body outline");
        check(elevated.Bounds == bounds && Pixel(plain.Pixels, bounds.X + bounds.Width / 2, bounds.Y + bounds.Height + 3) == background &&
            Pixel(elevated.Pixels, bounds.X + bounds.Width / 2, bounds.Y + bounds.Height + 3) != background &&
            Pixel(elevated.Pixels, bounds.X + 9, bounds.Y + 6) != childFill,
            "The shaped surface paints its shadow without expanding body layout or unclipping content");
    }
}

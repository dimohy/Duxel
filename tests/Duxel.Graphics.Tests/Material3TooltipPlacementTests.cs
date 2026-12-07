using System.Buffers.Binary;
using Duxel.Core;
using Duxel.Material3;

internal static class Material3TooltipPlacementTests
{
    internal static void Run(Action<bool, string> check)
    {
        VerifyMaterialAnchorPositions(check);

        const int width = 520;
        const int height = 280;
        var origin = new UiVector2(215, 108);
        var fill = new UiColor(29, 68, 114);
        var background = new UiColor(239, 229, 222);
        var outside = new UiVector2(460, 235);
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        foreach (var rtl in new[] { false, true })
        {
            using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, height));
            using var tree = new UiAccessibilityTree();
            fixture.Context.SetAccessibilityTree(tree);
            var state = new Material3TooltipState();
            var requests = 0;
            var accept = false;
            UiPopupPositionRequest measured = default;
            var provider = new UiPopupPositionProvider
            {
                Calculate = request =>
                {
                    measured = request;
                    return new(origin, UiPopupPosition.Below);
                }
            };
            void Dismiss()
            {
                requests++;
                if (accept)
                    state.Dismiss();
            }
            var body = Dux.SizedBox(Material.Text("Measured body"), width: 112, height: 37);
            var target = Material.OutlinedButton("Placement anchor", () => { });
            var tooltip = rtl
                ? Material.RichTooltip(target, body, "Placed tooltip", state, options: new(Position: UiPopupPosition.After,
                    Persistent: true, FocusOnOpen: true, EnableUserInput: false, ContainerColor: fill, ShadowElevation: 0, WithCaret: true)
                    { AnchorPosition = Material3TooltipAnchorPosition.Below, PositionProvider = provider, OnDismissRequest = Dismiss })
                : Material.PlainTooltip(target, body, "Placed tooltip", state, options: new(Position: UiPopupPosition.After,
                    Persistent: true, FocusOnOpen: true, EnableUserInput: false, ContainerColor: fill, WithCaret: true)
                    { AnchorPosition = Material3TooltipAnchorPosition.Below, PositionProvider = provider, OnDismissRequest = Dismiss });
            using var root = Material3Theme.Scope(tooltip, Material3Theme.Light);
            root.Direction = rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.LeftToRight;
            byte[] Frame(UiInputState? input = null) => fixture.Capture(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 48);
                ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, height), background, ui.WhiteTextureId);
                root.Render(ui);
            }, input ?? idle, prefersReducedMotion: true);
            UiAccessibilityNode? Find(string name) => tree.CaptureSnapshot().Elements.Where(e => e.Node.Name == name)
                .Select(e => (UiAccessibilityNode?)e.Node).FirstOrDefault();
            static UiColor Pixel(byte[] pixels, float x, float y) => new(BinaryPrimitives.ReadUInt32LittleEndian(
                pixels.AsSpan(((int)y * width + (int)x) * 4, 4)));

            state.Show();
            var pixels = Frame();
            var bounds = Find("Placed tooltip")?.Bounds ?? default;
            var anchor = Find("Placement anchor")?.Bounds ?? default;
            var caretX = bounds.X + (rtl ? 12 : 4) + 8;
            var overTooltip = new UiVector2(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
            check(bounds.X == origin.X && bounds.Y == origin.Y && measured.Anchor == anchor &&
                measured.PopupSize == new UiVector2(bounds.Width, bounds.Height) && measured.Viewport == new UiRect(0, 0, width, height) &&
                measured.Options.RightToLeft == rtl && measured.Options.Position == UiPopupPosition.After &&
                Pixel(pixels, caretX, bounds.Y - 3) == fill,
                $"Custom placement reads measured screen geometry and sets the caret side (RTL={rtl})");

            _ = Frame(idle with { MousePosition = outside, LeftMouseDown = true, LeftMousePressed = true });
            _ = Frame(idle with { MousePosition = outside, LeftMouseDown = true });
            _ = Frame(idle with { MousePosition = outside, LeftMouseReleased = true });
            check(requests == 1 && state.IsVisible && Find("Placed tooltip") is not null,
                $"An outside press is reported once and the handler can keep the tooltip open (RTL={rtl})");

            _ = Frame(idle with { MousePosition = overTooltip, KeyEvents = [new(UiKey.Escape, true, default) { IsRepeat = true }] });
            check(requests == 1 && state.IsVisible, $"A repeated Escape does not resend a custom dismissal request (RTL={rtl})");
            accept = true;
            _ = Frame(idle with { MousePosition = overTooltip, KeyEvents = [new(UiKey.Escape, true, default)] });
            var closedOnEscape = !state.IsVisible && Find("Placed tooltip") is null;
            _ = Frame();
            check(requests == 2 && closedOnEscape && Find("Placement anchor")?.Focused == true,
                $"Accepting Escape dismisses immediately and returns focus to the anchor (RTL={rtl}, requests={requests}, closed={closedOnEscape})");

            state.Show();
            _ = Frame();
            _ = Frame(idle with { MousePosition = outside, RightMouseDown = true, RightMousePressed = true });
            check(requests == 3 && !state.IsVisible && Find("Placed tooltip") is null,
                $"Accepting an outside press dismisses in the same input frame (RTL={rtl}, requests={requests})");

            provider.Calculate = null;
            state.Show();
            _ = Frame();
            var standard = Find("Placed tooltip")?.Bounds ?? default;
            state.Dismiss();
            _ = Frame();
            check(standard.Width > 0 && standard.Y == anchor.Y + anchor.Height + 4 && !state.IsVisible && requests == 3,
                $"The unset custom calculation uses Material anchor placement and a programmatic close bypasses the callback (RTL={rtl}, requests={requests})");
        }
    }

    private static void VerifyMaterialAnchorPositions(Action<bool, string> check)
    {
        var centered = new UiRect(90, 85, 30, 26);
        var topLeft = new UiRect(13, 22, 30, 26);
        var bottomRight = new UiRect(185, 153, 30, 26);
        var size = new UiVector2(50, 34);
        var viewport = new UiRect(10, 20, 200, 160);
        foreach (var rtl in new[] { false, true })
        {
            var left = rtl ? UiPopupPosition.After : UiPopupPosition.Before;
            var right = rtl ? UiPopupPosition.Before : UiPopupPosition.After;
            void Verify(Material3TooltipAnchorPosition side, UiRect anchor, UiVector2 popupSize,
                UiVector2 expected, UiPopupPosition direction)
            {
                var provider = MaterialTooltipPlacement.Resolve(null, side)!;
                var options = new UiPopupPositioning { RightToLeft = rtl, Gap = 6, ArrowHeight = 12 };
                var result = UiPopupPlacement.ArrangeProvided(anchor, popupSize, viewport, options, provider);
                var centeredCaret = direction is UiPopupPosition.Above or UiPopupPosition.Below
                    || result.Arrow?.Tip.Y == result.Bounds.Y + result.Bounds.Height * .5f;
                check(new UiVector2(result.Bounds.X, result.Bounds.Y) == expected && result.Position == direction && centeredCaret,
                    $"Material placement resolves {side} to {expected} and {direction}, with side caret centered (RTL={rtl}, anchor={anchor}, size={popupSize}, actual={result})");
            }
            Verify(Material3TooltipAnchorPosition.Above, centered, size, new(80, 45), UiPopupPosition.Above);
            Verify(Material3TooltipAnchorPosition.Below, centered, size, new(80, 117), UiPopupPosition.Below);
            Verify(Material3TooltipAnchorPosition.Left, centered, size, new(34, 81), left);
            Verify(Material3TooltipAnchorPosition.Right, centered, size, new(126, 81), right);
            Verify(Material3TooltipAnchorPosition.Start, centered, size, new(rtl ? 126 : 34, 81), UiPopupPosition.Before);
            Verify(Material3TooltipAnchorPosition.End, centered, size, new(rtl ? 34 : 126, 81), UiPopupPosition.After);
            Verify(Material3TooltipAnchorPosition.Above, topLeft, size, new(10, 54), UiPopupPosition.Below);
            Verify(Material3TooltipAnchorPosition.Below, bottomRight, size, new(160, 113), UiPopupPosition.Above);
            Verify(Material3TooltipAnchorPosition.Left, topLeft, size, new(49, 20), right);
            Verify(Material3TooltipAnchorPosition.Right, bottomRight, size, new(129, 146), left);
            Verify(Material3TooltipAnchorPosition.Start, centered, new(270, 186), new(10, 20), left);
        }
    }
}

using System.Buffers.Binary;
using Duxel.Core;
using Duxel.Material3;

internal static class Material3CardRenderingTests
{
    private const int Width = 580, Height = 270;
    private static readonly UiInputState Idle = new(new(-100, -100), false, false, false, false,
        false, false, 0, 0, [], [], default, default);

    internal static void Run(string output, Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(Width, Height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        UiWidget? active = null;
        void Draw(UiImmediateContext ui)
        {
            ui.EnableRootViewportContentLayout(contentPadding: 24);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, Width, Height), ui.GetStyle().WindowBg, ui.WhiteTextureId);
            active!.Render(ui);
        }

        foreach (var dark in new[] { false, true })
        {
            fixture.Context.SetDesign(dark ? Material3Theme.Dark : Material3Theme.Light);
            var colors = dark ? Material3Theme.DarkColors : Material3Theme.LightColors;
            CheckCard("Filled", Material.Card, Material.Card, colors.SurfaceContainerHighest ?? colors.SurfaceContainer,
                Material3Theme.Blend(colors.SurfaceContainerHighest ?? colors.SurfaceContainer, colors.SurfaceVariant ?? colors.Surface, .38f), 0, 1, 6);
            CheckCard("Elevated", Material.ElevatedCard, Material.ElevatedCard, colors.SurfaceContainerLow ?? colors.SurfaceContainer,
                colors.Surface, 1, 3, 8);
            CheckCard("Outlined", Material.OutlinedCard, Material.OutlinedCard, colors.Surface, colors.Surface, 0, 1, 6);

            void CheckCard(string style, Func<string, UiWidget, UiWidget> passive,
                Func<string, UiWidget, Action, Material3CardOptions?, bool, UiInteractionSource?, UiWidget> clickable,
                UiColor expected, UiColor expectedDisabled, float restLevel, float hoveredLevel, float draggedLevel)
            {
                using var inactive = passive("Passive", Material.Text("Description"));
                active = inactive;
                Capture();
                check(!tree.CaptureSnapshot().Elements.Any(item =>
                    item.Node.Name == "Passive" && item.Node.Role == UiAccessibilityRole.Button),
                    $"{style} passive card keeps its title without exposing a button (dark={dark})");

                var calls = 0;
                var innerCalls = 0;
                var enabled = new UiState<bool>(true);
                var source = new UiInteractionSource();
                using var card = Dux.SizedBox(clickable("Open card", Material.OutlinedButton("Inner action", () => innerCalls++),
                    () => calls++, new() { EnabledState = enabled.Binding }, true, source), width: 250);
                active = card;
                var pixels = Capture();
                var outer = Button("Open card");
                var inner = Button("Inner action");
                var bounds = outer.Node.Bounds;
                var actionPoint = new UiVector2(bounds.X + bounds.Width - 13, bounds.Y + bounds.Height * .5f);
                var corner = new UiVector2(bounds.X + 1, bounds.Y + 1);
                check(outer.Node.Enabled && inner.Node.ParentId == outer.Node.Id && Pixel(pixels, actionPoint) == expected.Rgba &&
                    Shadow() == restLevel,
                    $"{style} click card publishes the nested button and paints its reference color and elevation (dark={dark})");
                Tap(corner);
                Tap(Center(inner.Node.Bounds));
                check(calls == 0 && innerCalls == 1, $"{style} rounded corner and inner action do not activate the card (dark={dark})");
                Tap(actionPoint);
                check(calls == 1 && innerCalls == 1, $"{style} card body activates once (dark={dark})");

                Request(outer, UiAccessibilityAction.Focus);
                Capture(Idle with { KeyEvents = [new(UiKey.Space, true, default)] });
                Capture(Idle with { KeyEvents = [new(UiKey.Space, false, default)] });
                check(calls == 2 && innerCalls == 1, $"{style} card accepts keyboard focus and a Space activation (dark={dark})");
                Request(outer, UiAccessibilityAction.Invoke);
                Capture();
                check(calls == 3, $"{style} card invokes through accessibility (dark={dark})");

                using (source.Begin(UiInteraction.Hover))
                {
                    Capture();
                    check(Shadow() == hoveredLevel, $"{style} card applies the hover elevation (dark={dark})");
                    using (source.Begin(UiInteraction.Drag))
                    {
                        Capture();
                        check(Shadow() == draggedLevel, $"{style} card applies the shared drag elevation (dark={dark})");
                    }
                    Capture();
                    check(Shadow() == hoveredLevel, $"{style} card restores hover elevation when a shared drag ends (dark={dark})");
                }

                enabled.Value = false;
                var disabled = Capture();
                Tap(actionPoint);
                var disabledCard = Button("Open card");
                var disabledInvoke = tree.RequestAction(disabledCard.Node.Id, disabledCard.RuntimeId, UiAccessibilityAction.Invoke, wait: false);
                check(calls == 3 && disabledInvoke == UiAccessibilityResult.Disabled && !disabledCard.Node.Enabled && Button("Inner action").Node.Enabled &&
                    Pixel(disabled, actionPoint) == expectedDisabled.Rgba && Shadow() == restLevel,
                    $"{style} disabled card applies its palette and blocks its own action (dark={dark})");
                Tap(Center(inner.Node.Bounds));
                check(innerCalls == 2, $"{style} card leaves an independent child action available (dark={dark})");
                if (style == "Elevated")
                    fixture.WriteCapturePng(Path.Combine(output, dark ? "card-disabled-dark.png" : "card-disabled-light.png"), disabled);
            }
        }

        byte[] Capture(UiInputState? input = null) => fixture.Capture(Draw, input ?? Idle, prefersReducedMotion: true);
        float Shadow()
        {
            using var data = fixture.Build(Draw, Idle, prefersReducedMotion: true);
            var blur = data.DrawLists.SelectMany(list => list.Commands
                .Where(command => command.PrimitiveDrawMode == (uint)UiRectGeometryVariant.SoftShadow)
                .Select(command => list.RectFilledPrimitives![(int)command.IndexOffset].BorderThickness)).SingleOrDefault();
            return blur / 1.5f;
        }
        UiAccessibilityElement Button(string label) => tree.CaptureSnapshot().Elements.Single(item =>
            item.Node.Name == label && item.Node.Role == UiAccessibilityRole.Button);
        void Tap(UiVector2 point)
        {
            Capture(Idle with { MousePosition = point, LeftMousePressed = true, LeftMouseDown = true });
            Capture(Idle with { MousePosition = point, LeftMouseReleased = true });
        }
        void Request(UiAccessibilityElement element, UiAccessibilityAction action)
        {
            if (tree.RequestAction(element.Node.Id, element.RuntimeId, action, wait: false) != UiAccessibilityResult.Success)
                throw new InvalidOperationException($"Could not queue {action} for {element.Node.Name}.");
        }
        static UiVector2 Center(UiRect area) => new(area.X + area.Width * .5f, area.Y + area.Height * .5f);
        static uint Pixel(byte[] frame, UiVector2 point) =>
            BinaryPrimitives.ReadUInt32LittleEndian(frame.AsSpan(((int)point.Y * Width + (int)point.X) * 4, 4));
    }
}

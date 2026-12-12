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
        var rtl = false;
        void Draw(UiImmediateContext ui)
        {
            ui.EnableRootViewportContentLayout(contentPadding: 24);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, Width, Height), ui.GetStyle().WindowBg, ui.WhiteTextureId);
            using var direction = ui.BeginFluentProvider(null,
                direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.Inherit);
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

        fixture.Context.SetDesign(Material3Theme.Light);
        var ink = new UiColor(20, 120, 70);
        var face = new UiColor(72, 23, 112);
        UiWidget Content() => Dux.SizedBox(Material.Surface(Material.Text(""), new Material3SurfaceOptions(ContainerColor: ink)),
            width: 16, height: 16);
        using var plain = Material.Card(Content(), new Material3CardOptions(Colors: new(Container: face), CornerRadius: 0));
        active = plain;
        var compact = Capture();
        check(Pixel(compact, new(25, 25)) == ink.Rgba &&
              Pixel(compact, new(42, 42)) == Material3Theme.Light.Theme.WindowBg.Rgba,
            "The content-only passive card wraps its child without forcing a header or padding");

        var options = new Material3CardOptions(Colors: new(Container: face), Border: new(0),
            Corners: new(TopStart: new(Radius: 14))) { CutCorners = true };
        var clicks = 0;
        using var smallest = Material.OutlinedCard(Content(), "Compact card action", () => clicks++, options);
        active = smallest;
        foreach (var direction in new[] { false, true })
        {
            rtl = direction;
            var pixels = Capture();
            var element = Button("Compact card action");
            var bounds = element.Node.Bounds;
            var corner = new UiVector2(rtl ? bounds.X + bounds.Width - 5 : bounds.X + 4, bounds.Y + 4);
            var opposite = new UiVector2(rtl ? bounds.X + 4 : bounds.X + bounds.Width - 5, bounds.Y + 4);
            check(bounds.Width == 48 && bounds.Height == 48 && Pixel(pixels, Center(bounds)) == ink.Rgba &&
                  Pixel(pixels, corner) == Material3Theme.Light.Theme.WindowBg.Rgba && Pixel(pixels, opposite) == face.Rgba,
                $"The compact card centers its child in a 48 DIP target and mirrors its cut corner (RTL={rtl})");
            var before = clicks;
            Tap(corner);
            Tap(opposite);
            check(clicks == before + 1, $"Only the visible card face handles pointer input (RTL={rtl})");
        }
        rtl = false;

        fixture.Context.SetDesign(Material3Theme.ExpressiveLight);
        var focusSource = new UiInteractionSource();
        var feedback = new Material3CardOptions(Colors: new(Container: face, Content: new(255, 255, 255)));
        using var layered = Material.Card(Dux.SizedBox(Material.Text(""), width: 90, height: 60), "Layered card",
            () => { }, feedback, interactionSource: focusSource);
        using var ringed = Material.RippleTheme(Material.Card(Dux.SizedBox(Material.Text(""), width: 90, height: 60),
            "Ringed card", () => { }, feedback, interactionSource: focusSource), new(Focus: Material3RippleFocus.InsetRing));
        foreach (var (card, label, ring) in new[] { (layered, "Layered card", false), (ringed, "Ringed card", true) })
        {
            active = card;
            Capture();
            var bounds = Button(label).Node.Bounds;
            using var focus = focusSource.Begin(UiInteraction.Focus);
            var focused = Capture();
            check((Pixel(focused, Center(bounds)) == face.Rgba) == ring,
                $"Expressive cards use the default focus state layer or the scoped inset ring (inset={ring})");
        }
        fixture.Context.SetDesign(Material3Theme.Light);

        using var tonal = Material.Surface(Dux.Row(new UiFlexOptions(Spacing: 8),
            Material.OutlinedCard(Dux.SizedBox(Material.Text(""), width: 72, height: 52)),
            Material.TonalElevationScope(Material.OutlinedCard(Dux.SizedBox(Material.Text(""), width: 72, height: 52)), enabled: false)),
            new Material3SurfaceOptions(TonalElevation: 6));
        active = tonal;
        var tinted = Capture();
        var first = Pixel(tinted, new(60, 50));
        var second = Pixel(tinted, new(140, 50));
        check(first != second && second == Material3Theme.LightColors.Surface.Rgba,
            "An outlined card inherits tonal elevation, with the surface scope able to turn it off");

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

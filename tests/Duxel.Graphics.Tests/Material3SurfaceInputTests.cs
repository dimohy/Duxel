using Duxel.Core;
using Duxel.Material3;

internal static class Material3SurfaceInputTests
{
    internal static void Run(Action<bool, string> check)
    {
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        using var tree = new UiAccessibilityTree();
        var selectionChanges = new List<UiAccessibilitySelectionChange>();
        tree.SelectionChanged += selectionChanges.Add;
        context.SetAccessibilityTree(tree);
        context.SetDesign(Material3Theme.Light);
        ControlFontFixture.Configure(context);

        var clicked = 0;
        var childClicked = 0;
        var disabledClicked = 0;
        var polygonClicked = 0;
        var selected = new UiState<bool>(false);
        var checkedState = new UiState<bool>(false);
        var interactions = new UiInteractionSource();
        var anchoredSurface = (UiAnchoredLabel)Material.Label(
            Material.Surface("Small action", Material.Text("Go"), () => { }, new(CornerRadius: 24), padding: 0,
                interactionSource: interactions),
            "Small action details", interactions);
        const string outerName = "폴더의 용량과 자세한 사용 내역 열기";
        var options = new Material3SurfaceOptions(CornerRadius: 24, Border: new(Width: 1));
        using var panel = Dux.Column(new UiFlexOptions(Spacing: 6),
            Material.Surface(outerName, Material.Button("Child action", () => childClicked++),
                () => clicked++, options, padding: 22),
            Material.Surface("Choose", Material.Text("Choose"), selected.Binding, () => selected.Value = true, options),
            Material.Surface("Toggle", Material.Text("Toggle"), checkedState.Binding, options),
            Material.Surface("Disabled", Material.Text("Disabled"), () => disabledClicked++, options, enabled: false),
            anchoredSurface,
            Material.Surface("Notched surface", Material.Text("Open the folder summary"), () => polygonClicked++,
                new(Polygon: Material3SurfacePolygon.FromVertices(
                    [new(0, 0), new(.35f, 0), new(.5f, .45f), new(.65f, 0), new(1, 0), new(1, 1), new(0, 1)]))));
        var screen = new Screen(panel);
        var time = 0d;
        void Frame(UiVector2? position = null, bool press = false, bool release = false, UiKey? key = null,
            bool down = true, bool inactive = false, bool held = false)
        {
            const float elapsed = 1f / 60;
            time += elapsed;
            var input = new UiInputState(position ?? new(-100, -100), press || held, false,
                press, release, false, false, 0, 0, key is { } target ? [new(target, down, KeyModifiers.None)] : [],
                [], default, default) { EventTimeSeconds = time };
            context.NewFrame(new(elapsed, new(640, 480), new(1, 1)) { IsWindowInactive = inactive },
                input, new(0, 0, 640, 480), UiTextSettings.Default);
            context.Render(screen);
            using var data = context.GetDrawData();
        }
        UiAccessibilityElement Entry(string label, UiAccessibilityRole role) =>
            tree.CaptureSnapshot().Elements.Single(item => item.Node.Name == label && item.Node.Role == role);
        void Click(UiVector2 point)
        {
            Frame(point, press: true);
            Frame(point, release: true);
            Frame();
        }
        UiAccessibilityResult Request(UiAccessibilityElement entry, UiAccessibilityAction action)
            => tree.RequestAction(entry.Node.Id, entry.RuntimeId, action, wait: false);
        static UiVector2 Center(UiRect bounds) => new(bounds.X + bounds.Width * .5f, bounds.Y + bounds.Height * .5f);

        Frame();
        var surface = Entry(outerName, UiAccessibilityRole.Button);
        var child = Entry("Child action", UiAccessibilityRole.Button);
        var selection = Entry("Choose", UiAccessibilityRole.Option);
        var toggle = Entry("Toggle", UiAccessibilityRole.Checkbox);
        var disabled = Entry("Disabled", UiAccessibilityRole.Button);
        var small = Entry("Small action", UiAccessibilityRole.Button);
        var smallText = Entry("Go", UiAccessibilityRole.Label);
        var outer = surface.Node.Bounds;
        var margin = new UiVector2(outer.X + 12, outer.Y + outer.Height * .5f);
        check(surface.Node.SupportsInvoke && child.Node.ParentId == surface.Node.Id,
            "A labeled clickable surface exposes Invoke and owns a distinct accessible child button");
        check(selection.Node.SupportsSelectionItem && selection.Node.Selected == false &&
            toggle.Node.Checked == false && selection.Node.Bounds is { Width: >= 48, Height: >= 48 } &&
            toggle.Node.Bounds is { Width: >= 48, Height: >= 48 },
            "A selectable and a toggleable surface expose separate states and reserve a minimum 48 by 48 hit target");
        check(small.Node.Bounds is { Width: 48, Height: 48 } &&
            MathF.Abs(Center(small.Node.Bounds).X - Center(smallText.Node.Bounds).X) <= 1 &&
            MathF.Abs(Center(small.Node.Bounds).Y - Center(smallText.Node.Bounds).Y) <= 1,
            "A short label stays centered when its rounded action surface grows to the minimum target");
        Click(Center(child.Node.Bounds));
        check(childClicked == 1 && clicked == 0, "Clicking a nested button does not also activate its parent surface");
        Click(margin);
        check(clicked == 1 && childClicked == 1, "Clicking padding inside the outline activates the whole surface");
        Click(new(outer.X + 1, outer.Y + 1));
        check(clicked == 1, "Clicking outside the rounded silhouette does not activate the surface");
        Frame(margin, press: true);
        Frame(new(outer.X - 4, margin.Y), release: true);
        Frame();
        check(clicked == 1, "Releasing outside the surface cancels a press");
        Click(Center(selection.Node.Bounds));
        Click(Center(toggle.Node.Bounds));
        check(selected.Value && Entry("Choose", UiAccessibilityRole.Option).Node.Selected == true &&
            checkedState.Value && Entry("Toggle", UiAccessibilityRole.Checkbox).Node.Checked == true,
            "A selection callback and a toggle binding update their accessible states");
        check(selectionChanges.Any(change => change.Element.Node.Id == selection.Node.Id &&
            change.Previous == false && change.Event == UiAccessibilitySelectionEventKind.Selected),
            "A standalone selectable surface notifies native observers without requiring a selection container");
        Click(Center(disabled.Node.Bounds));
        check(disabledClicked == 0 && !disabled.Node.Enabled && Request(disabled, UiAccessibilityAction.Invoke) == UiAccessibilityResult.Disabled,
            "A disabled surface ignores mouse and accessibility activation");

        selected.Value = false;
        Frame();
        check(Request(selection, UiAccessibilityAction.Select) == UiAccessibilityResult.Success, "A selectable surface accepts the accessible Select action");
        Frame();
        check(selected.Value && Entry("Choose", UiAccessibilityRole.Option).Node.Selected == true,
            "Accessible Select runs the same caller-supplied action as a click");
        check(Request(toggle, UiAccessibilityAction.Toggle) == UiAccessibilityResult.Success, "A toggleable surface accepts the accessible Toggle action");
        Frame();
        check(!checkedState.Value && Entry("Toggle", UiAccessibilityRole.Checkbox).Node.Checked == false,
            "Accessible Toggle writes and publishes the new binding value");
        check(Request(surface, UiAccessibilityAction.Invoke) == UiAccessibilityResult.Success, "A clickable surface accepts the accessible Invoke action");
        Frame();
        check(clicked == 2, "Accessible Invoke activates only its own surface");

        Request(surface, UiAccessibilityAction.Focus);
        Frame();
        Frame(key: UiKey.Enter);
        check(clicked == 3 && Entry(outerName, UiAccessibilityRole.Button).Node.Focused,
            "Enter activates the focused surface even when it contains another focusable control");
        Request(toggle, UiAccessibilityAction.Focus);
        Frame();
        Frame(key: UiKey.Space);
        check(!checkedState.Value, "Space press holds a focused toggleable surface without toggling immediately");
        Frame(key: UiKey.Space, down: false);
        check(checkedState.Value && Entry("Toggle", UiAccessibilityRole.Checkbox).Node.Focused,
            "Space release toggles the focused surface");

        var polygonBounds = Entry("Notched surface", UiAccessibilityRole.Button).Node.Bounds;
        Click(new(polygonBounds.X + polygonBounds.Width * .5f, polygonBounds.Y + 4));
        check(polygonClicked == 0, "Clicking the notch of a concave surface does not activate it");
        Click(Center(polygonBounds));
        check(polygonClicked == 1, "The filled part of a concave surface remains clickable");

        var smallCenter = Center(small.Node.Bounds);
        Frame(smallCenter);
        check(anchoredSurface.IsOpen && interactions.Active == UiInteraction.Hover,
            "A surface publishes hover to the label attached to its interaction source");
        Frame(smallCenter, press: true);
        check((interactions.Active & UiInteraction.Press) != 0,
            "A surface publishes press while the pointer is held");
        using (interactions.Begin(UiInteraction.Press))
        {
            Frame(new(400, 400), release: true);
            check((interactions.Active & UiInteraction.Press) != 0,
                "Canceling a local press preserves another producer's press");
        }
        Frame();
        check(!anchoredSurface.IsOpen && (interactions.Active & UiInteractionSource.PointerInteractions) == 0,
            "The label closes when all pointer interactions end");
        Frame(smallCenter, press: true);
        Frame(smallCenter, held: true, inactive: true);
        check(!interactions.IsActive, "An inactive host clears a surface's local interaction contribution");
        Frame(smallCenter);
        screen.Show = false;
        Frame();
        check(!interactions.IsActive, "A surface that leaves the rendered tree releases its interaction contribution");
        screen.Show = true;
        Frame();
        Request(Entry("Small action", UiAccessibilityRole.Button), UiAccessibilityAction.Focus);
        Frame();
        check(interactions.Active == UiInteraction.Focus && !anchoredSurface.IsOpen,
            "Focus publishes independently of the pointer interactions that open the label");
        panel.Dispose();
        check(!interactions.IsActive, "Disposing an active widget clears its contribution immediately");

        var responsive = new Material3SurfaceCorners(TopStart: new(Percent: 80));
        var roundedClicks = 0;
        using var rtl = new UiThemeProvider(Material.Surface("Mirrored corners",
            Dux.SizedBox(Material.Text("Open"), width: 160, height: 72),
            () => roundedClicks++, new(Corners: responsive), padding: 0), paintBackground: false)
            { Direction = UiFlowDirection.RightToLeft };
        screen = new Screen(rtl);
        Frame();
        var mirrored = Entry("Mirrored corners", UiAccessibilityRole.Button).Node.Bounds;
        Click(new(mirrored.X + mirrored.Width - 8, mirrored.Y + 8));
        check(roundedClicks == 0, "A press in the mirrored clipped corner does not invoke the surface");
        Click(new(mirrored.X + 8, mirrored.Y + 8));
        check(roundedClicks == 1, "The square corner opposite the mirrored arc remains clickable");
        Click(new(mirrored.X + mirrored.Width - 19, mirrored.Y + 19));
        check(roundedClicks == 2, "The percentage radius follows the 72-unit shorter side, not the 160-unit width");

        var absolute = new Material3SurfaceCorners(TopStart: new(Radius: 90), BottomStart: new(Radius: 60),
            MirrorInRightToLeft: false);
        using var absoluteRtl = new UiThemeProvider(Material.Surface("Absolute corners",
            Dux.SizedBox(Material.Text("Open"), width: 160, height: 72),
            () => roundedClicks++, new(Corners: absolute), padding: 0), paintBackground: false)
            { Direction = UiFlowDirection.RightToLeft };
        screen = new Screen(absoluteRtl);
        Frame();
        var fixedBounds = Entry("Absolute corners", UiAccessibilityRole.Button).Node.Bounds;
        Click(new(fixedBounds.X + 6, fixedBounds.Y + 6));
        check(roundedClicks == 2, "Absolute corners keep the curved edge on the left in RTL");
        Click(new(fixedBounds.X + 15, fixedBounds.Y + 15));
        check(roundedClicks == 3, "Oversized corners share the side proportionally, preserving points inside the fitted curve");
    }

    private sealed class Screen(UiWidget panel) : UiScreen
    {
        internal bool Show { get; set; } = true;

        public override void Render(UiImmediateContext ui)
        {
            ui.EnableRootViewportContentLayout(contentPadding: 8);
            if (Show)
                panel.Render(ui);
        }
    }
}

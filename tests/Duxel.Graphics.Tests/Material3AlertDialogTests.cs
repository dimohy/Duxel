using Duxel.Core;
using Duxel.Material3;

internal static class Material3AlertDialogTests
{
    internal static void Run(Action<bool, string> check)
    {
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        ControlFontFixture.Configure(context);
        context.SetDesign(Material3Theme.Light);
        using var tree = new UiAccessibilityTree();
        context.SetAccessibilityTree(tree);
        var display = new UiVector2(720, 540);
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        var open = new UiState<bool>(true);
        var requests = 0;
        var approvals = 0;
        var rtl = false;
        var allowDismiss = false;
        var ink = new UiColor(84, 170, 155);
        const string yes = "Confirm these settings";
        const string no = "Keep the previous settings";
        using var alert = Material.AlertDialog("Review settings", open.Binding,
            Material.TextButton(yes, () => approvals++), Material.TextButton(no, () => open.Value = false),
            icon: Material.Icon(Material3Symbol.Check), titleContent: Material.Text("Apply settings?"),
            textContent: Material.Text("The changes affect this view."),
            options: new(new(MotionEnabled: false, Description: "Review filter settings"), ContainerColor: ink),
            onDismissRequest: () =>
            {
                requests++;
                if (allowDismiss)
                    open.Value = false;
            });
        UiWidget current = alert;
        var paintedContainer = false;
        var cornerRadius = 0f;
        Frame();
        var bounds = Node("Review settings", UiAccessibilityRole.AlertDialog).Bounds;
        var title = Node("Apply settings?", UiAccessibilityRole.Label).Bounds;
        var body = Node("The changes affect this view.", UiAccessibilityRole.Label).Bounds;
        check(bounds.Width is >= 280 and <= 560 && bounds.X + bounds.Width / 2 == display.X / 2
            && Node("Review settings", UiAccessibilityRole.AlertDialog).Modal && paintedContainer && cornerRadius == 28,
            "Material alert uses a centered modal, the requested color and default rounded shape");
        check(MathF.Abs(title.X + title.Width / 2 - display.X / 2) < .1f
            && title.Height == 32 && body.Height == 20 && body.Y == title.Y + title.Height + 16,
            $"Material alert centers the title below the icon and uses headline and body typography ({title}, {body})");
        var initialConfirm = Button(yes);
        var initialDismiss = Button(no);
        check(initialConfirm.Bounds.X - (initialDismiss.Bounds.X + initialDismiss.Bounds.Width) == 8
            && MathF.Abs(bounds.X + bounds.Width - (initialConfirm.Bounds.X + initialConfirm.Bounds.Width) - 24) < .1f,
            "Material alert aligns inline actions to the reading end with an 8-DIP gap");
        rtl = true;
        Frame();
        check(Button(yes).Bounds.X < Button(no).Bounds.X
            && MathF.Abs(Button(yes).Bounds.X - bounds.X - 24) < .1f, "Material alert mirrors actions in RTL");
        rtl = false;
        display = new(270, 540);
        Frame();
        check(Button(no).Bounds.Y - (Button(yes).Bounds.Y + Button(yes).Bounds.Height) == 8,
            "A narrow alert stacks confirmation before dismissal");
        Send(Button(yes), UiAccessibilityAction.Focus);
        Key(UiKey.Tab);
        check(Button(no).Focused, "Keyboard traversal follows the stacked action order");
        Send(Button(yes), UiAccessibilityAction.Invoke);
        check(open.Value && approvals == 1 && requests == 0, "A caller-owned confirm action can keep the alert open");
        display = new(720, 540);
        Frame();
        Click(new(5, 5));
        check(open.Value && requests == 1, "An alert can reject a dismissal request from the backdrop");
        allowDismiss = true;
        Key(UiKey.Escape);
        check(!open.Value && requests == 2 && !HasDialog(), "Escape requests a controlled dismissal");

        using var basic = Material.BasicAlertDialog("Custom panel", open.Binding,
            Dux.Column(new UiFlexOptions(), Dux.SizedBox(width: 180, height: 32),
                Material.TextButton("Close panel", () => open.Value = false)),
            new Material3DialogProperties(MotionEnabled: false, DismissOnEscape: false,
                DismissOnOutside: false, DismissOnBack: false), () => requests++);
        current = basic;
        open.Value = true;
        Frame();
        check(Node("Custom panel", UiAccessibilityRole.Dialog).Bounds.Width == 280
            && !tree.CaptureSnapshot().Elements.Any(item => item.Node.Role == UiAccessibilityRole.Label && item.Node.Name == "Custom panel"),
            "BasicAlertDialog propagates the 280-DIP lower bound and leaves the visible title to the content");
        Key(UiKey.Escape);
        Click(new(5, 5));
        check(open.Value && requests == 2, "BasicAlertDialog honors independently disabled Escape and outside dismissal");
        Send(Button("Close panel"), UiAccessibilityAction.Invoke);
        check(!open.Value && !HasDialog(), "Custom dialog content can close the modal through its own action");

        using var tall = Material.AlertDialog("Compact alert", open.Binding,
            Material.TextButton("Continue", () => open.Value = false),
            titleContent: Material.Text("Information"),
            textContent: Dux.SizedBox(height: 720),
            options: new(new(Width: 300, MaximumHeight: 240, MotionEnabled: false), PrecisionPointerSizing: true));
        current = tall;
        open.Value = true;
        Frame();
        var compact = Node("Compact alert", UiAccessibilityRole.AlertDialog).Bounds;
        var compactTitle = Node("Information", UiAccessibilityRole.Label).Bounds;
        check(compact is { Width: 300, Height: 240 } && compactTitle.Height == 26 && compactTitle.X - compact.X == 20
            && !Button("Continue").Offscreen && compact.Y + compact.Height - Button("Continue").Bounds.Y - Button("Continue").Bounds.Height == 20,
            "Precision-pointer layout uses compact typography and keeps actions visible below a scrollable body");

        void Frame(UiInputState? input = null)
        {
            context.NewFrame(new(1f / 60, display, new(1, 1)), input ?? idle, new(0, 0, display.X, display.Y), UiTextSettings.Default);
            context.Render(new Screen(current, rtl));
            using var draw = context.GetDrawData();
            var surface = draw.DrawLists.Where(list => list.RectFilledPrimitives is not null)
                .SelectMany(list => list.RectFilledPrimitives!)
                .FirstOrDefault(rect => rect.Color == ink && rect.CornerRadius > 0);
            paintedContainer = surface.Color == ink;
            cornerRadius = surface.CornerRadius;
        }
        UiAccessibilityNode Node(string name, UiAccessibilityRole role) => tree.CaptureSnapshot().Elements
            .Single(item => item.Node.Name == name && item.Node.Role == role).Node;
        UiAccessibilityNode Button(string name) => Node(name, UiAccessibilityRole.Button);
        bool HasDialog() => tree.CaptureSnapshot().Elements.Any(item => item.Node.Role is UiAccessibilityRole.Dialog or UiAccessibilityRole.AlertDialog);
        void Send(UiAccessibilityNode node, UiAccessibilityAction action)
        {
            var element = tree.CaptureSnapshot().Elements.Single(item => item.Node.Id == node.Id);
            if (tree.RequestAction(node.Id, element.RuntimeId, action, wait: false) != UiAccessibilityResult.Success)
                throw new InvalidOperationException($"Cannot perform {action} on {node.Name}.");
            Frame();
            Frame();
        }
        void Key(UiKey key)
        {
            Frame(idle with { KeyEvents = [new(key, true, default)] });
            Frame(idle with { KeyEvents = [new(key, false, default)] });
            Frame();
        }
        void Click(UiVector2 at)
        {
            Frame(idle with { MousePosition = at, LeftMouseDown = true, LeftMousePressed = true });
            Frame(idle with { MousePosition = at, LeftMouseReleased = true });
            Frame();
        }
    }

    private sealed class Screen(UiWidget dialog, bool rtl) : UiScreen
    {
        public override void Render(UiImmediateContext ui)
        {
            ui.EnableRootViewportContentLayout(contentPadding: 0);
            using var direction = ui.BeginFluentProvider(null, direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.LeftToRight);
            dialog.Render(ui);
        }
    }
}

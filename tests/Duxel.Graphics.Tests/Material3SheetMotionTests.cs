using Duxel.Core;
using Duxel.Material3;

internal static class Material3SheetMotionTests
{
    internal static void Run(Action<bool, string> check)
    {
        CheckScaffold(check, expressive: false);
        CheckScaffold(check, expressive: true);
        CheckDrag(check);
        CheckStandaloneActions(check);
        CheckModal(check);
        CheckSnackbar(check);
    }

    private static void CheckDrag(Action<bool, string> check)
    {
        using var context = CreateContext(Material3Theme.Light);
        using var tree = new UiAccessibilityTree();
        context.SetAccessibilityTree(tree);
        var state = new UiState<Material3SheetValue>(Material3SheetValue.PartiallyExpanded);
        using var sheet = Material.BottomSheetScaffold(Material.Text("Background"), Material.Text("Content"), state.Binding,
            options: new(Height: 300, PeekHeight: 64, ExpandedHeight: 220));
        var screen = new Screen(sheet);

        float ReleaseAfter(float pause)
        {
            state.Value = Material3SheetValue.PartiallyExpanded;
            Frame(context, screen, prefersReducedMotion: true);
            var grip = tree.CaptureSnapshot().Elements.Single(item => item.Node.Name == "Expand sheet").Node.Bounds;
            var start = new UiVector2(grip.X + grip.Width / 2, grip.Y + grip.Height / 2);
            var stop = start with { Y = start.Y - 96 };
            Frame(context, screen, pointer: start, press: true);
            Frame(context, screen, .1f, pointer: stop);
            Frame(context, screen, pause, pointer: stop);
            var draggedTop = Top(tree, "Bottom sheet");
            Frame(context, screen, .01f, pointer: stop, release: true);
            Frame(context, screen, .01f);
            check(state.Value == Material3SheetValue.Expanded && Math.Abs(Top(tree, "Bottom sheet") - draggedTop) <= 1,
                "The spring takes over at the actual released height");
            Frame(context, screen, .02f);
            return Top(tree, "Bottom sheet");
        }

        var withVelocity = ReleaseAfter(.01f);
        var afterPause = ReleaseAfter(.2f);
        check(withVelocity < afterPause - 3,
            $"Dragging to the same height carries recent release velocity into settling ({withVelocity:F2} vs. {afterPause:F2})");
    }

    private static void CheckScaffold(Action<bool, string> check, bool expressive)
    {
        using var context = CreateContext(expressive ? Material3Theme.ExpressiveLight : Material3Theme.Light);
        using var tree = new UiAccessibilityTree();
        context.SetAccessibilityTree(tree);
        var state = new UiState<Material3SheetValue>(Material3SheetValue.PartiallyExpanded);
        using var sheet = Material.BottomSheetScaffold(Material.Text("Motion backdrop"), Material.Text("Motion content"),
            state.Binding, options: new(Height: 300, PeekHeight: 64, ExpandedHeight: 220, AllowHidden: true));
        var screen = new Screen(sheet);
        var damping = expressive ? .8 : .9;
        var stiffness = expressive ? 380 : 700;
        var theme = expressive ? "Expressive" : "standard";
        UiAccessibilityNode Surface() => tree.CaptureSnapshot().Elements.Single(item =>
            item.Node.Role == UiAccessibilityRole.Group && item.Node.Name == "Bottom sheet").Node;

        Frame(context, screen);
        var peekTop = Top(tree, "Bottom sheet");
        state.Value = Material3SheetValue.Expanded;
        Frame(context, screen);
        check(Top(tree, "Bottom sheet") == peekTop, $"A {theme} sheet expands from its last sampled height");
        Frame(context, screen, .05f);
        check(Surface().SupportsExpand && !Surface().SupportsCollapse, $"The {theme} sheet exposes its settled peek while expanding");
        var progress = SpatialProgress(.05, damping, stiffness);
        Near(check, Top(tree, "Bottom sheet"), peekTop - 156 * progress, $"A {theme} sheet follows the DefaultSpatial spring");
        var firstPeak = Math.PI / (Math.Sqrt(stiffness) * Math.Sqrt(1 - damping * damping));
        Frame(context, screen, (float)(firstPeak - .05));
        var bouncingTop = Top(tree, "Bottom sheet");
        Near(check, bouncingTop, peekTop - 156 * SpatialProgress(firstPeak, damping, stiffness),
            $"A {theme} sheet presents the real spring peak before settling");
        Frame(context, screen, .8f);
        var expandedTop = Top(tree, "Bottom sheet");
        Near(check, expandedTop, peekTop - 156, $"A {theme} sheet settles exactly at the expanded anchor");
        check(Surface().SupportsCollapse && !Surface().SupportsExpand, $"The {theme} sheet exposes collapse once expansion settles");

        state.Value = Material3SheetValue.PartiallyExpanded;
        Frame(context, screen);
        Frame(context, screen, .03f);
        check(Surface().SupportsCollapse && !Surface().SupportsExpand, $"The {theme} sheet exposes its settled expanded position during collapse");
        var time = Math.Sqrt(3800) * .03;
        var effectsProgress = 1 - (1 + time) * Math.Exp(-time);
        var collapsingTop = Top(tree, "Bottom sheet");
        Near(check, collapsingTop, expandedTop + 156 * effectsProgress, $"A {theme} collapse uses the FastEffects spring");
        state.Value = Material3SheetValue.Expanded;
        Frame(context, screen, .001f);
        check(Math.Abs(Top(tree, "Bottom sheet") - collapsingTop) < 7,
            $"Retargeting the {theme} spring does not jump to an anchor");
        Frame(context, screen, .8f);
        Near(check, Top(tree, "Bottom sheet"), expandedTop, $"The retargeted {theme} spring ends at the requested anchor");
    }

    private static void CheckModal(Action<bool, string> check)
    {
        using var context = CreateContext(Material3Theme.Light);
        using var tree = new UiAccessibilityTree();
        context.SetAccessibilityTree(tree);
        var state = new UiState<Material3SheetValue>(Material3SheetValue.PartiallyExpanded);
        using var modal = Material.ModalBottomSheet("Spring modal", state.Binding,
            Dux.SizedBox(Material.Text("Content in motion"), height: 350));
        var screen = new Screen(modal);
        Frame(context, screen);
        Frame(context, screen, .05f);
        var openingTop = Top(tree, "Spring modal", UiAccessibilityRole.Dialog);
        var entering = SheetNode(tree, "Spring modal", UiAccessibilityRole.Dialog);
        check(!entering.SupportsExpand && !entering.SupportsCollapse && !entering.SupportsInvoke,
            "A modal opening from Hidden advertises no sheet actions while it enters");
        Frame(context, screen, .8f);
        var peekTop = Top(tree, "Spring modal", UiAccessibilityRole.Dialog);
        check(SheetNode(tree, "Spring modal", UiAccessibilityRole.Dialog).SupportsExpand,
            "The initial modal exposes Expand when its peek finishes entering");
        Near(check, openingTop, 480 + (peekTop - 480) * SpatialProgress(.05, .9, 700),
            "A half-open modal enters using its visible height and DefaultSpatial");
        state.Value = Material3SheetValue.Expanded;
        Frame(context, screen);
        Frame(context, screen, .05f);
        var intermediate = Top(tree, "Spring modal", UiAccessibilityRole.Dialog);
        var expanding = SheetNode(tree, "Spring modal", UiAccessibilityRole.Dialog);
        check(expanding.SupportsExpand && !expanding.SupportsCollapse && expanding.SupportsInvoke,
            "The moving modal continues to expose the action for its settled peek");
        Frame(context, screen, .8f);
        var expandedTop = Top(tree, "Spring modal", UiAccessibilityRole.Dialog);
        var expanded = SheetNode(tree, "Spring modal", UiAccessibilityRole.Dialog);
        check(expanded.SupportsCollapse && !expanded.SupportsExpand,
            "The modal exposes collapse after the expanded position settles");
        check(expandedTop < peekTop, "The modal motion fixture has distinct anchors");
        Near(check, intermediate, peekTop + (expandedTop - peekTop) * SpatialProgress(.05, .9, 700),
            "Modal anchor changes follow DefaultSpatial");
        state.Value = Material3SheetValue.PartiallyExpanded;
        Frame(context, screen, prefersReducedMotion: true);
        Near(check, Top(tree, "Spring modal", UiAccessibilityRole.Dialog), peekTop, "Platform reduced motion snaps a modal to the requested anchor");

        using var expressiveContext = CreateContext(Material3Theme.ExpressiveLight);
        using var expressiveTree = new UiAccessibilityTree();
        expressiveContext.SetAccessibilityTree(expressiveTree);
        var expressiveState = new UiState<Material3SheetValue>(Material3SheetValue.Expanded);
        using var expressiveModal = Material.ModalBottomSheet("Expressive bounce", expressiveState.Binding,
            Dux.SizedBox(Material.Text("Content in motion"), height: 180), new(SkipPartiallyExpanded: true));
        var expressiveScreen = new Screen(expressiveModal);
        Frame(expressiveContext, expressiveScreen);
        var peakTime = Math.PI / (Math.Sqrt(380) * .6);
        Frame(expressiveContext, expressiveScreen, (float)peakTime);
        var enteredPastExpanded = Top(expressiveTree, "Expressive bounce", UiAccessibilityRole.Dialog);
        Frame(expressiveContext, expressiveScreen, .8f);
        var resting = Top(expressiveTree, "Expressive bounce", UiAccessibilityRole.Dialog);
        check(enteredPastExpanded < resting - 2,
            $"An Expressive modal can overshoot its expanded anchor on initial entry ({enteredPastExpanded:F2} vs. {resting:F2})");

        var customState = new UiState<Material3SheetValue>(Material3SheetValue.PartiallyExpanded);
        using var custom = Material.MaterialExpressiveTheme(
            Material.BottomSheetScaffold(Material.Text("Custom motion background"), Material.Text("Custom motion content"),
                customState.Binding, options: new(Height: 300, PeekHeight: 64, ExpandedHeight: 220,
                    AccessibilityLabel: "Custom sheet")),
            new Material3ExpressiveOptions(Motion: new(new(.4, UiAnimationEasing.Linear), new(.2, UiAnimationEasing.Linear))));
        var customScreen = new Screen(custom);
        Frame(context, customScreen);
        var customPeek = Top(tree, "Custom sheet");
        customState.Value = Material3SheetValue.Expanded;
        Frame(context, customScreen);
        Frame(context, customScreen, .1f);
        Near(check, Top(tree, "Custom sheet"), customPeek - 39, "An explicit Expressive motion override still drives the sheet");
    }

    private static void CheckStandaloneActions(Action<bool, string> check)
    {
        using var context = CreateContext(Material3Theme.Light);
        using var tree = new UiAccessibilityTree();
        context.SetAccessibilityTree(tree);
        const string label = "Moving in-page sheet";
        var state = new UiState<Material3SheetValue>(Material3SheetValue.PartiallyExpanded);
        using var sheet = Dux.SizedBox(Material.BottomSheet(Dux.SizedBox(Material.Text("In-page content"), height: 340),
            state.Binding, new(AccessibilityLabel: label)), height: 420);
        var screen = new Screen(sheet);
        UiAccessibilityNode Surface() => SheetNode(tree, label, UiAccessibilityRole.Group);
        Frame(context, screen);
        var peek = Surface();
        state.Value = Material3SheetValue.Expanded;
        Frame(context, screen);
        Frame(context, screen, .05f);
        var rising = Surface();
        check(rising.Bounds.Y < peek.Bounds.Y && rising.SupportsExpand && !rising.SupportsCollapse,
            "The in-page sheet keeps Expand while moving up from its settled peek");
        Frame(context, screen, .8f);
        var expanded = Surface();
        check(expanded.SupportsCollapse && !expanded.SupportsExpand, "The in-page sheet advertises collapse after it settles");
        state.Value = Material3SheetValue.PartiallyExpanded;
        Frame(context, screen);
        Frame(context, screen, .03f);
        var falling = Surface();
        check(falling.Bounds.Y > expanded.Bounds.Y && falling.SupportsCollapse && !falling.SupportsExpand,
            "The in-page sheet keeps Collapse while moving down from its settled expanded position");
    }

    private static UiAccessibilityNode SheetNode(UiAccessibilityTree tree, string name, UiAccessibilityRole role)
        => tree.CaptureSnapshot().Elements.Single(item => item.Node.Role == role && item.Node.Name == name).Node;

    private static UiContext CreateContext(UiCompiledDesign design)
    {
        var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        context.SetDesign(design);
        ControlFontFixture.Configure(context);
        return context;
    }

    private static void CheckSnackbar(Action<bool, string> check)
    {
        using var context = CreateContext(Material3Theme.Light);
        using var tree = new UiAccessibilityTree();
        context.SetAccessibilityTree(tree);
        const string name = "Sheet with a snackbar";
        var state = new UiState<Material3SheetValue>(Material3SheetValue.PartiallyExpanded);
        var host = new SnackbarProbe();
        var linear = new UiTransitionOptions(.4, UiAnimationEasing.Linear);
        var overshooting = linear with { Curve = new(1d / 3, 1, 2d / 3, 4d / 3) };
        using var sheet = Dux.SizedBox(Material.MaterialExpressiveTheme(
            Material.BottomSheetScaffold(Material.Text("Page"), Material.Text("Sheet body"), state.Binding,
                snackbarHost: host, options: new(Height: 290, PeekHeight: 64, ExpandedHeight: 200,
                    MaxWidth: 420, AllowHidden: true, AccessibilityLabel: name)),
            new Material3ExpressiveOptions(Motion: new(overshooting, linear))), width: 220);
        var screen = new Screen(sheet);
        float SnackBottom() => host.Bounds.Y + host.Bounds.Height;
        float SheetTop() => Top(tree, name);

        Frame(context, screen);
        var partialTop = SheetTop();
        var viewportBottom = partialTop + 64;
        Near(check, SnackBottom(), partialTop, "The snackbar initially touches the partially expanded sheet");
        check(host.Bounds.Width == 220 && Math.Abs(host.Bounds.X - 8) < 1,
            "A wide snackbar is measured and centered inside the narrow scaffold");

        state.Value = Material3SheetValue.Expanded;
        Frame(context, screen);
        Frame(context, screen, .08f);
        check(SheetTop() < partialTop - 10 && Math.Abs(SnackBottom() - SheetTop()) < 1,
            "The snackbar follows the sheet while expanding from the partially expanded anchor");
        Frame(context, screen, .12f);
        Near(check, SheetTop(), viewportBottom - 200, "The custom curve crosses the final height mid-transition");
        Near(check, SnackBottom(), SheetTop(), "Crossing the final height does not settle the snackbar placement");
        Frame(context, screen, .1f);
        check(SheetTop() < viewportBottom - 208 && Math.Abs(SnackBottom() - SheetTop()) < 1,
            "A snackbar attached to the sheet follows the rendered top through overshoot");
        Frame(context, screen, .3f);
        Near(check, SnackBottom(), viewportBottom, "The snackbar moves to the scaffold bottom after full expansion settles");

        state.Value = Material3SheetValue.PartiallyExpanded;
        Frame(context, screen);
        Frame(context, screen, .12f);
        Near(check, SnackBottom(), viewportBottom, "The snackbar stays at the scaffold bottom during collapse");
        Frame(context, screen, .6f);
        Near(check, SnackBottom(), partialTop, "The snackbar reattaches after partial expansion settles");

        var grip = tree.CaptureSnapshot().Elements.Single(item => item.Node.Name == "Expand sheet").Node.Bounds;
        var start = new UiVector2(grip.X + grip.Width / 2, grip.Y + grip.Height / 2);
        var stop = start with { Y = start.Y - 85 };
        Frame(context, screen, pointer: start, press: true);
        Frame(context, screen, .05f, pointer: stop);
        Frame(context, screen, .01f, pointer: stop);
        check(SheetTop() < partialTop - 50 && state.Value == Material3SheetValue.PartiallyExpanded &&
            Math.Abs(SnackBottom() - SheetTop()) < 1,
            $"Dragging beyond halfway keeps the snackbar attached until the sheet settles (top {SheetTop():F1}, snackbar {SnackBottom():F1}, target {state.Value})");
        Frame(context, screen, .01f, pointer: stop, release: true);
        Frame(context, screen);
        check(state.Value == Material3SheetValue.Expanded && Math.Abs(SnackBottom() - SheetTop()) < 1,
            "Release requests expansion while the settling snackbar still follows the sheet");
        Frame(context, screen, .65f);
        Near(check, SnackBottom(), viewportBottom, "Releasing into the expanded anchor eventually anchors the snackbar to the bottom");

        state.Value = Material3SheetValue.Hidden;
        Frame(context, screen, prefersReducedMotion: true);
        Near(check, SnackBottom(), viewportBottom, "Reduced motion leaves the snackbar at the bottom when hiding the sheet");
        state.Value = Material3SheetValue.PartiallyExpanded;
        Frame(context, screen, prefersReducedMotion: true);
        Near(check, SnackBottom(), partialTop, "Reduced motion reattaches the snackbar in the same frame");
    }

    private static void Frame(UiContext context, UiScreen screen, float elapsed = 1f / 60, bool prefersReducedMotion = false,
        UiVector2? pointer = null, bool press = false, bool release = false)
    {
        var input = new UiInputState(pointer ?? new(-100, -100), pointer.HasValue && !release, false, press, release, false, false,
            0, 0, [], [], default, default);
        var frame = new UiFrameInfo(elapsed, new(640, 480), new(1, 1)) { PrefersReducedMotion = prefersReducedMotion };
        context.NewFrame(frame, input, new(0, 0, 640, 480), UiTextSettings.Default);
        context.Render(screen);
        using var data = context.GetDrawData();
    }

    private static float Top(UiAccessibilityTree tree, string name, UiAccessibilityRole role = UiAccessibilityRole.Group) =>
        tree.CaptureSnapshot().Elements.Single(item => item.Node.Name == name && item.Node.Role == role).Node.Bounds.Y;

    private static double SpatialProgress(double time, double damping, double stiffness)
    {
        var rate = damping * Math.Sqrt(stiffness);
        var frequency = Math.Sqrt(stiffness * (1 - damping * damping));
        return 1 - Math.Exp(-rate * time) * (Math.Cos(frequency * time) + rate / frequency * Math.Sin(frequency * time));
    }

    private static void Near(Action<bool, string> check, float actual, double expected, string description) =>
        check(Math.Abs(actual - expected) <= 1, $"{description} ({actual:F2}, expected {expected:F2})");

    private sealed class Screen(UiWidget widget) : UiScreen
    {
        public override void Render(UiImmediateContext ui)
        {
            ui.EnableRootViewportContentLayout(contentPadding: 8);
            widget.Render(ui);
        }
    }

    private sealed class SnackbarProbe : UiControlWidget
    {
        internal UiRect Bounds { get; private set; }

        protected override bool CanRetainMeasurement => true;
        protected override UiVector2 MeasureContent(UiControlContext context)
            => context.LayoutConstraints.Constrain(new(600, 38));

        protected override void RenderControl(UiImmediateContext ui)
        {
            var size = MeasureContent(new(ui));
            var start = ui.AllocateLayoutBox(size);
            Bounds = new(start.X, start.Y, size.X, size.Y);
            ui.FinishLayoutBox(start, size);
        }
    }
}

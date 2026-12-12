using Duxel.Core;
using Duxel.Material3;

internal static class Material3ScopeTests
{
    internal static void Run(Action<bool, string> check)
    {
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        using var tree = new UiAccessibilityTree();
        context.SetAccessibilityTree(tree);
        context.SetDesign(Material3Theme.Light);
        ControlFontFixture.Configure(context);
        check(UiMediumTypeface.Select(new("r", "s", "b") { Medium = "m" }).Primary == "m", "Medium uses its own font face");

        var anchorClicks = 0;
        var overlayClicks = 0;
        var transient = (UiAnchoredLabel)Material.Label(Material.Button("Anchor", () => anchorClicks++),
            Material.Button("Passive content", () => overlayClicks++), accessibleText: "Transient label");
        var persistent = (UiAnchoredLabel)Material.Label(Material.Button("Second anchor", () => { }),
            "Persistent label", isPersistent: true);
        using var labels = Dux.Padding(Dux.Column(new UiFlexOptions(Spacing: 42), transient, persistent),
            new UiEdgeInsets(0, 44, 0, 0));
        UiWidget active = labels;
        var rtl = false;
        UiColor? capturedInk = null;
        UiVector2[] inkVertices = [];
        var screen = new Screen(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 8);
            using var direction = ui.BeginFluentProvider(null,
                direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.Inherit);
            active.Render(ui);
        });
        void Frame(UiVector2? point = null, bool down = false, bool press = false, bool release = false,
            UiKeyEvent[]? keys = null, float wheel = 0, double? time = null, bool hostReduced = false, bool touch = false)
        {
            var input = new UiInputState(point ?? new(-100, -100), down, false, press, release, false, false,
                wheel, 0, keys ?? [], [], default, default) { EventTimeSeconds = time, IsTouchContact = touch };
            context.NewFrame(new UiFrameInfo(1f / 60, new(640, 480), new(1, 1)) { PrefersReducedMotion = hostReduced },
                input, new(0, 0, 640, 480), UiTextSettings.Default);
            context.Render(screen);
            using var data = context.GetDrawData();
            if (capturedInk is { } ink)
                inkVertices = data.DrawLists.SelectMany(list => list.Vertices)
                    .Where(vertex => vertex.Color == ink).Select(vertex => vertex.Position).ToArray();
        }

        UiAccessibilityElement? Find(string name, UiAccessibilityRole? role = null)
        {
            UiAccessibilityElement? Visit(string? id)
            {
                while (id is not null && tree.TryGet(id, out var element))
                {
                    if (element.Node.Name == name && (role is null || element.Node.Role == role))
                        return element;
                    if (Visit(element.FirstChild) is { } child)
                        return child;
                    id = element.Next;
                }
                return null;
            }
            return Visit(tree.Root.First);
        }

        UiAccessibilityElement Require(string name, UiAccessibilityRole? role = null) =>
            Find(name, role) ?? throw new InvalidOperationException($"Missing accessible element '{name}'.");
        static UiVector2 Center(UiRect bounds) => new(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
        void Click(UiVector2 point)
        {
            Frame(point, down: true, press: true);
            Frame(point, release: true);
        }

        Frame();
        var anchor = Require("Anchor").Node.Bounds;
        check(!transient.IsOpen && Find("Transient label") is null && persistent.IsOpen,
            "A persistent Material label is present at rest and a transient label is hidden");
        Frame(Center(anchor));
        var overlay = Require("Transient label").Node;
        check(transient.IsOpen && persistent.IsOpen && overlay.Bounds.Y + overlay.Bounds.Height <= anchor.Y &&
            overlay.Role == UiAccessibilityRole.Label && !overlay.Focusable && Find("Passive content") is null &&
            Require("Anchor").Node.Bounds == anchor,
            "A visible Material label is above its unchanged anchor, passive and independent of another label");
        Frame(Center(anchor), down: true, press: true);
        Frame(Center(overlay.Bounds), down: true);
        check(transient.IsOpen, "An active anchor press keeps the label visible outside the target");
        Frame(Center(overlay.Bounds), release: true);
        check(!transient.IsOpen && anchorClicks == 0 && overlayClicks == 0,
            "Releasing outside dismisses the label and activates neither the anchor nor passive content");
        Click(Center(anchor));
        check(anchorClicks == 1, "A transient label leaves the anchor's normal click action intact");

        var source = new UiInteractionSource();
        var external = (UiAnchoredLabel)Material.Label(Material.Button("External anchor", () => { }),
            "External interactions", source);
        using var externallyControlled = Dux.Padding(external, new UiEdgeInsets(0, 42, 0, 0));
        active = externallyControlled;
        Frame();
        Frame(Center(Require("External anchor").Node.Bounds));
        check(!external.IsOpen, "An explicit interaction source controls visibility independently of local pointer hover");
        using var enter = source.Begin(UiInteraction.Hover);
        using var press = source.Begin(UiInteraction.Press);
        Frame();
        check(external.IsOpen && Require("External interactions").Node.Role == UiAccessibilityRole.Label,
            "A caller can open the passive label through an interaction source");
        context.State.AdvanceTime(2);
        Frame();
        check(external.IsOpen, "An active Material label remains open beyond the ordinary tooltip timeout");
        using var drag = source.Begin(UiInteraction.Drag);
        enter.Dispose();
        press.Dispose();
        Frame();
        check(external.IsOpen && source.Active == UiInteraction.Drag,
            "Hover exit and press cancellation keep the label visible during a live drag");
        using var otherDrag = source.Begin(UiInteraction.Drag);
        drag.Dispose();
        drag.Dispose();
        Frame();
        check(external.IsOpen && source.Active == UiInteraction.Drag,
            "Ending the first of two drag handles does not close the shared label");
        otherDrag.Dispose();
        Frame();
        check(!external.IsOpen && !source.IsActive && Find("External interactions") is null,
            "Cancelling the last drag closes the label and retires its accessibility node");

        var caretInk = new UiColor(212, 39, 133);
        using var defaultCaret = Material.Label(Material.Button("Top edge anchor", () => { }),
            "Label below", new Material3LabelOptions(CaretColor: caretInk) { CaretSize = new(18, 7) }, isPersistent: true);
        active = defaultCaret;
        capturedInk = caretInk;
        Frame();
        capturedInk = null;
        var below = Require("Label below").Node;
        var topEdge = Require("Top edge anchor").Node.Bounds;
        check(below.Bounds.Y >= topEdge.Y + topEdge.Height && inkVertices.Length >= 3 &&
            inkVertices.Any(vertex => MathF.Abs(vertex.Y - (below.Bounds.Y - 7)) < .01f) &&
            inkVertices.Any(vertex => MathF.Abs(vertex.Y - below.Bounds.Y) < .01f),
            "The default Material label flips at the top edge and paints its configured caret toward the anchor");

        var customLayout = default(UiPopupLayout);
        using var logicalEnd = Dux.Padding(
            Material.Label(Material.Button("Logical anchor", () => { }), "Logical label",
                new Material3LabelOptions(Material3TooltipAnchorPosition.End)
                {
                    CaretSize = new(18, 7),
                    PaintCaret = (_, layout) => customLayout = layout
                }, isPersistent: true), new UiEdgeInsets(230, 40, 0, 0));
        active = logicalEnd;
        Frame();
        var ltrAnchor = Require("Logical anchor").Node.Bounds;
        check(customLayout is { Position: UiPopupPosition.After, Arrow: { } ltrArrow } &&
            customLayout.Bounds.X >= ltrAnchor.X + ltrAnchor.Width && ltrArrow.Tip.X < ltrArrow.BaseStart.X,
            "The caret painter receives geometry facing left when the label sits at logical End in LTR");
        rtl = true;
        Frame();
        var rtlAnchor = Require("Logical anchor").Node.Bounds;
        check(customLayout is { Position: UiPopupPosition.After, Arrow: { } rtlArrow } &&
            customLayout.Bounds.X + customLayout.Bounds.Width <= rtlAnchor.X && rtlArrow.Tip.X > rtlArrow.BaseStart.X,
            "Logical End and the caret painter mirror under RTL");
        rtl = false;

        var providerRequest = default(UiPopupPositionRequest);
        var provider = new UiPopupPositionProvider
        {
            Calculate = request =>
            {
                providerRequest = request;
                return new(new(request.Anchor.X + 4, request.Anchor.Y + request.Anchor.Height + 12), UiPopupPosition.Below)
                {
                    CaretCenter = 24
                };
            }
        };
        using var placed = Material.Label(Material.Button("Placed anchor", () => { }),
            Dux.SizedBox(Material.Button("Decoration button", () => overlayClicks++), width: 96, height: 28),
            new Material3LabelOptions
            {
                PositionProvider = provider, CaretSize = new(16, 7),
                PaintCaret = (_, layout) => customLayout = layout
            }, isPersistent: true, accessibleText: "Placed label");
        active = placed;
        Frame();
        var placedLabel = Require("Placed label").Node;
        check(providerRequest.Anchor == Require("Placed anchor").Node.Bounds &&
            providerRequest.PopupSize == new UiVector2(96, 28) && placedLabel.Bounds == customLayout.Bounds &&
            customLayout is { Position: UiPopupPosition.Below, Arrow: { } placedArrow } &&
            placedArrow.Tip == new UiVector2(placedLabel.Bounds.X + 24, placedLabel.Bounds.Y - 7),
            "Custom Material label placement receives measured screen bounds and controls the exact caret center");
        Click(Center(placedLabel.Bounds));
        check(overlayClicks == 0 && !placedLabel.Focusable && Find("Decoration button") is null,
            "A custom label with a caret leaves its body outside pointer and keyboard input");

        var overlappingState = new Material3TooltipState();
        var modalState = new Material3TooltipState();
        var popupOrigin = new UiVector2(410, 65);
        var popupPlacement = new UiPopupPositionProvider
        {
            Calculate = _ => new(popupOrigin, UiPopupPosition.Below)
        };
        var labelPlacement = new UiPopupPositionProvider
        {
            Calculate = _ => new(new(200, 110), UiPopupPosition.Above) { CaretCenter = 32 }
        };
        const float caretHeight = 9;
        var branchingLabel = (UiAnchoredLabel)Material.Label(
            Material.Button("Layer test anchor", () => { }), "Layer test label",
            new Material3LabelOptions { PositionProvider = labelPlacement, CaretSize = new(18, caretHeight) },
            isPersistent: true);
        using var popupLayerTest = Dux.Column(new UiFlexOptions(Spacing: 12),
            branchingLabel,
            Material.RichTooltip(Material.Button("Popup anchor", () => { }), Material.Text("Overlay body"),
                "Nonmodal overlay", overlappingState,
                options: new Material3RichTooltipOptions(MaxWidth: 120, Persistent: true) { PositionProvider = popupPlacement }),
            Material.RichTooltip(Material.Button("Modal anchor", () => { }),
                Material.Label(Material.Button("Inside anchor", () => { }), "Inside label", isPersistent: true),
                "Modal overlay", modalState,
                options: new Material3RichTooltipOptions(MaxWidth: 180, Persistent: true)
                { PositionProvider = popupPlacement, Focusable = true }));
        active = popupLayerTest;
        Frame(hostReduced: true);
        var layerAnchor = Require("Layer test anchor").Node.Bounds;
        var layerLabel = Require("Layer test label").Node.Bounds;
        overlappingState.Show();
        Frame(hostReduced: true);
        check(branchingLabel.IsOpen && Find("Layer test label") is not null && Find("Nonmodal overlay") is not null,
            "An open nonmodal Material tooltip leaves a separated persistent label visible");

        popupOrigin = new(layerAnchor.X, layerAnchor.Y);
        Frame(hostReduced: true);
        check(!branchingLabel.IsOpen && Find("Layer test label") is null,
            "A higher popup covering the label anchor hides the label and its accessible node");

        popupOrigin = new(layerLabel.X + layerLabel.Width / 2, layerLabel.Y);
        Frame(hostReduced: true);
        check(!branchingLabel.IsOpen && Find("Layer test label") is null,
            "A higher popup that covers part of the label body hides the label");

        popupOrigin = new(layerLabel.X + 32, layerLabel.Y + layerLabel.Height + caretHeight / 2);
        Frame(hostReduced: true);
        check(!branchingLabel.IsOpen && Find("Layer test label") is null,
            "A higher popup crossing the caret hides the label even with a clear body");

        popupOrigin = popupOrigin with { Y = layerLabel.Y + layerLabel.Height + caretHeight };
        Frame(hostReduced: true);
        check(branchingLabel.IsOpen && Find("Layer test label") is not null,
            "A popup touching the label footprint at an edge leaves the label visible");

        overlappingState.Dismiss();
        popupOrigin = new(410, 65);
        modalState.Show();
        Frame(hostReduced: true);
        check(!branchingLabel.IsOpen && Find("Layer test label") is null && Find("Inside label") is not null,
            "An exclusive popup hides lower labels and preserves the labels in its own tier");

        modalState.Dismiss();
        Frame(hostReduced: true);
        check(branchingLabel.IsOpen && Find("Layer test label") is not null && Find("Inside label") is null,
            "Closing the exclusive popup restores the persistent label in the same frame");

        var announcements = new List<UiAccessibilityAnnouncement>();
        tree.Announcement += announcements.Add;
        var announcedSource = new UiInteractionSource();
        using var announcedLabel = Material.Label(Material.Button("Announcement anchor", () => { }),
            "Contextual label message", announcedSource);
        active = announcedLabel;
        Frame();
        var announcedAnchor = Require("Announcement anchor");
        var focusRequest = tree.RequestAction(announcedAnchor.Node.Id, announcedAnchor.RuntimeId, UiAccessibilityAction.Focus, wait: false);
        Frame();
        check(Require("Announcement anchor").Node.Focused && announcements.Count == 0,
            $"Focusing the anchor without revealing its label emits no announcement (request={focusRequest})");

        using var reveal = announcedSource.Begin(UiInteraction.Hover);
        Frame();
        var shownLabel = Require("Contextual label message").Node;
        check(shownLabel.Role == UiAccessibilityRole.Label && !shownLabel.Focusable &&
            Require("Announcement anchor").Node.Focused &&
            announcements is [{ Priority: UiAnnouncementPriority.Assertive, Message: "Contextual label message" }],
            "A newly visible Material label announces its accessible name without taking anchor focus");
        Frame();
        Frame();
        check(announcements.Count == 1, "Unchanged label frames do not repeat the automatic announcement");

        reveal.Dispose();
        Frame();
        using var returnToLabel = announcedSource.Begin(UiInteraction.Press);
        Frame();
        check(announcements.Count == 2 && announcements[0] == announcements[1],
            "Reopening a Material label announces it again under the same activity identity");

        using var quietLabel = Material.Label(Material.Button("Quiet anchor", () => { }), "Quiet contextual label",
            new Material3LabelOptions { DisableAnnouncement = true }, isPersistent: true);
        active = quietLabel;
        Frame();
        check(Require("Quiet contextual label").Node.Role == UiAccessibilityRole.Label && announcements.Count == 2,
            "Disabling announcements leaves the persistent label in the accessible tree");

        var sliderValue = new UiState<float>(25);
        using var quietSlider = Material.Slider("Numeric anchor", sliderValue.Binding, 0, 100, step: null, valueLabel: Material3ValueLabel.Always);
        active = quietSlider;
        Frame();
        sliderValue.Value = 75;
        Frame();
        check(Require("Numeric anchor", UiAccessibilityRole.Slider).Node.Range?.Value == 75 && announcements.Count == 2,
            "The slider publishes its numeric value without announcing the visual value label");

        var offscreen = true;
        var offscreenProvider = new UiPopupPositionProvider
        {
            Calculate = request => new(new(request.Anchor.X, offscreen ? request.Viewport.Height + 10 : request.Anchor.Y + 42),
                UiPopupPosition.Below)
        };
        using var clippedLabel = Material.Label(Material.Button("Clipped label anchor", () => { }),
            "Visible after clipping", new Material3LabelOptions { PositionProvider = offscreenProvider }, isPersistent: true);
        active = clippedLabel;
        Frame();
        check(Require("Visible after clipping").Node.Offscreen && announcements.Count == 2,
            "A completely clipped label never queues a visibility announcement");
        offscreen = false;
        Frame();
        check(!Require("Visible after clipping").Node.Offscreen &&
            announcements.Count == 3 && announcements[^1].Message == "Visible after clipping",
            "An offscreen label announces once when its placement becomes visible");
        tree.Announcement -= announcements.Add;

        var inherited = new StyleProbe();
        var explicitColor = new StyleProbe();
        var outside = new StyleProbe();
        var tint = new UiColor(70, 30, 120);
        using var typography = Dux.Column(new UiFlexOptions(Spacing: 4),
            Material.ProvideTextStyle(Dux.Column(new UiFlexOptions(Spacing: 4), inherited,
                Material.ProvideTextStyle(explicitColor, new UiTextDefaults(Color: tint)),
                Material.Text("Inherited scale"), Material.Text("Explicit scale", Material3TextStyle.LabelSmall)),
                Material3TextStyle.HeadlineMedium),
            outside);
        active = typography;
        Frame();
        check(inherited.Measured.FontSize == 28 && inherited.Painted.LineHeight == 36 &&
            explicitColor.Painted == (inherited.Painted with { Color = tint }) && outside.Painted == default,
            "Material text defaults merge during measurement and painting and restore the enclosing scope");
        check(Require("Inherited scale").Node.Bounds.Height > Require("Explicit scale").Node.Bounds.Height,
            "An explicit Material text style overrides the inherited typography scale");
        CheckLetterSpacing(context, check);

        var custom = Material3Theme.ExpressiveLightColors with { OnSurface = new(32, 60, 98) };
        var nested = new StyleProbe();
        var dark = new StyleProbe();
        using var expressive = Material.MaterialExpressiveTheme(Dux.Column(new UiFlexOptions(Spacing: 4),
            Material.MaterialExpressiveTheme(nested), Material.MaterialExpressiveTheme(dark, dark: true)),
            new Material3ExpressiveOptions(Colors: custom));
        active = expressive;
        Frame();
        check(nested.Scheme == UiFluentColorScheme.Light && nested.Foreground == custom.OnSurface &&
            nested.Painted is { FontSize: 16, LineHeight: 24 },
            "A nested expressive theme inherits the custom outer palette and provides BodyLarge");
        check(dark.Scheme == UiFluentColorScheme.Dark && dark.Foreground == Material3Theme.DarkColors.OnSurface,
            "An explicit dark expressive theme chooses the dark Material scheme");

        var automatic = new StyleProbe();
        var explicitLight = new StyleProbe();
        using var automaticTheme = Material.MaterialExpressiveTheme(
            Dux.Column(new UiFlexOptions(Spacing: 4), automatic, Material.MaterialExpressiveTheme(explicitLight, dark: false)));
        var fluent = UiCompiledDesign.Windows11;
        context.SetDesign(fluent with { Theme = UiCompiledDesign.Windows11Dark.Theme });
        active = automaticTheme;
        Frame();
        check(automatic.Scheme == UiFluentColorScheme.Dark && automatic.Foreground == Material3Theme.DarkColors.OnSurface,
            "An expressive scope starts dark under a non-Material dark theme");
        check(explicitLight.Scheme == UiFluentColorScheme.Light && explicitLight.Foreground == Material3Theme.ExpressiveLightColors.OnSurface,
            "An explicit light expressive scope overrides its dark parent");
        context.State.RequestTheme(fluent.Theme);
        Frame();
        check(automatic.Scheme == UiFluentColorScheme.Light && automatic.Foreground == Material3Theme.ExpressiveLightColors.OnSurface,
            "An expressive scope refreshes on a non-Material color mode change with the same design tokens");
        context.SetDesign(Material3Theme.Light);
        CheckThemeNesting(context, check);
        CheckScopedSurfaceShapes(check);
        CheckMotionScheme(context, check);
        check(Material3Theme.ExpressiveLightColors.OnPrimaryContainer == new UiColor(79, 55, 139) &&
            Material3Theme.ExpressiveLightColors.OnSecondaryContainer == new UiColor(74, 68, 88) &&
            Material3Theme.ExpressiveLightColors.OnTertiaryContainer == new UiColor(99, 59, 72) &&
            Material3Theme.ExpressiveLightColors.OnErrorContainer == new UiColor(140, 29, 24),
            "Expressive light restores all four official 30-tone on-container roles");

        var leadingClicks = 0;
        var trailingClicks = 0;
        using var split = Material.SplitButtonLayout("적용", () => leadingClicks++, "추가 옵션", () => trailingClicks++);
        active = split;
        Frame();
        var leading = Require("적용").Node.Bounds;
        var trailing = Require("추가 옵션").Node.Bounds;
        check(leading.Width >= 48 && trailing.Width >= 48 && leading.Height == trailing.Height &&
            trailing.X - leading.X - leading.Width == 2, "Split button faces use equal heights and the two-unit gap");
        Click(Center(leading));
        Click(Center(trailing));
        check(leadingClicks == 1 && trailingClicks == 1, "Each split button face invokes only its own callback");
        rtl = true;
        Frame();
        check(Require("적용").Node.Bounds.X > Require("추가 옵션").Node.Bounds.X,
            "The split button mirrors its two actions in right-to-left reading order");

        (Material3SplitButtonSize Size, float Height, float TrailingWidth)[] sizes =
        [
            (Material3SplitButtonSize.ExtraSmall, 32, 48),
            (Material3SplitButtonSize.Small, 40, 48),
            (Material3SplitButtonSize.Medium, 56, 56),
            (Material3SplitButtonSize.Large, 96, 96),
            (Material3SplitButtonSize.ExtraLarge, 136, 136),
        ];
        foreach (var (size, height, width) in sizes)
            foreach (var style in Enum.GetValues<Material3SplitButtonStyle>())
            {
                var calls = 0;
                var selected = new UiState<bool>(false);
                rtl = style is Material3SplitButtonStyle.Outlined or Material3SplitButtonStyle.Elevated;
                using var variant = Material.SplitButtonLayout("현재 필터 적용", () => calls++, "추가 항목 포함",
                    selected.Binding, size, style, reducedMotion: true);
                active = variant;
                Frame();
                var first = Require("현재 필터 적용").Node;
                var second = Require("추가 항목 포함").Node;
                var gap = rtl ? first.Bounds.X - second.Bounds.X - second.Bounds.Width :
                    second.Bounds.X - first.Bounds.X - first.Bounds.Width;
                check(MathF.Abs(first.Bounds.Height - MathF.Max(height, 48)) < .01f &&
                    MathF.Abs(first.Bounds.Height - second.Bounds.Height) < .01f &&
                    MathF.Abs(second.Bounds.Width - width) < .01f && MathF.Abs(gap - 2) < .01f &&
                    second.ToggleState == UiAccessibilityToggleState.Off,
                    $"Split {size} {style} uses its token width, equal hit targets and the gap in reading order " +
                    $"(leading height {first.Bounds.Height}, trailing {second.Bounds.Width} × {second.Bounds.Height}, gap {gap}, {second.ToggleState})");
                Click(new(second.Bounds.X + second.Bounds.Width / 2, second.Bounds.Y + 1));
                Click(Center(first.Bounds));
                check(selected.Value && calls == 1 && Require("추가 항목 포함").Node.ToggleState == UiAccessibilityToggleState.On &&
                    Require("추가 항목 포함").Node.Bounds == second.Bounds,
                    $"Split {size} {style} reports an independent checked state even from its expanded hit area");
            }

        rtl = false;
        var keyboard = new UiState<bool>(false);
        using var keyPair = Material.SplitButtonLayout("보내기", () => { }, "추가 설정", keyboard.Binding, reducedMotion: true);
        active = keyPair;
        Frame();
        var control = Require("추가 설정");
        Click(Center(control.Node.Bounds));
        Frame(keys: [new(UiKey.Space, true, KeyModifiers.None)]);
        Frame(keys: [new(UiKey.Space, false, KeyModifiers.None)]);
        check(!keyboard.Value && Require("추가 설정").Node.ToggleState == UiAccessibilityToggleState.Off,
            "Space toggles the focused trailing button using the normal button keyboard policy");
        control = Require("추가 설정");
        var accepted = tree.RequestAction(control.Node.Id, control.RuntimeId, UiAccessibilityAction.Toggle, wait: false);
        Frame();
        check(accepted == UiAccessibilityResult.Success && keyboard.Value,
            "The exposed trailing button supports the native accessibility toggle action");

        using var disabled = Material.SplitButtonLayout("실행", () => leadingClicks++, "비활성 옵션", keyboard.Binding,
            Material3SplitButtonSize.Small, Material3SplitButtonStyle.Tonal, leadingEnabled: false, trailingEnabled: false);
        active = disabled;
        Frame();
        var disabledControl = Require("비활성 옵션");
        Click(Center(disabledControl.Node.Bounds));
        Click(Center(Require("실행").Node.Bounds));
        check(!disabledControl.Node.Enabled && keyboard.Value && leadingClicks == 1 &&
            tree.RequestAction(disabledControl.Node.Id, disabledControl.RuntimeId, UiAccessibilityAction.Toggle, wait: false) ==
                UiAccessibilityResult.Disabled,
            "Disabling both split actions preserves the selected binding and rejects pointer and accessibility input");

        using var narrow = Dux.SizedBox(Material.SplitButtonLayout("긴 기본 동작 버튼", () => { }, "좁은 옵션", keyboard.Binding,
            Material3SplitButtonSize.ExtraLarge), width: 70);
        active = narrow;
        Frame();
        check(Require("좁은 옵션").Node.Bounds.Width == 70 && Find("긴 기본 동작 버튼") is null,
            "A constrained split layout gives the trailing slot priority without exposing a zero-width leading control");

        foreach (var mode in Enum.GetValues<Material3AppBarScrollMode>())
        {
            const string caption = "최근 일치 항목";
            var navigationCount = 0;
            var bar = Material.MediumTopAppBar(caption, Material.Button("Navigation", () => navigationCount++));
            var content = Dux.SizedBox(Material.Text("Long record"), height: 1300);
            var pinned = mode == Material3AppBarScrollMode.Pinned;
            var bottom = pinned ? Material.BottomAppBar(Material.Button("Bottom action", () => { })) : null;
            using var page = Material.ScrollableAppBars(bar, content, mode,
                height: 320, bottomBar: bottom, hideBottomBarOnScroll: pinned, reducedMotion: true);
            active = page;
            Frame();
            var original = GetPane();
            var originalTitle = Require(caption).Node.Bounds;
            check(original.Scroll is { Offset.Y: 0 } &&
                originalTitle.Y >= original.Bounds.Y - 48 && originalTitle.Y + originalTitle.Height <= original.Bounds.Y,
                $"The expanded {mode} bar starts above an unscrolled viewport");
            Click(Center(Require("Navigation").Node.Bounds));
            check(navigationCount == 1, $"The {mode} scroll wrapper preserves navigation click input");

            Turn(pinned ? -1 : -3);
            var firstTurn = GetPane();
            if (pinned)
            {
                check(firstTurn.Bounds.Y == original.Bounds.Y && firstTurn.Scroll is { Offset.Y: > 0 } &&
                    firstTurn.Bounds.Height > original.Bounds.Height,
                    "Pinned keeps the top bar in place while scrolling reveals additional space below");
                Turn(-2);
                check(Find("Bottom action") is null, "The bottom app bar leaves the viewport while the content scrolls down");
                Turn(8);
                check(GetPane().Bounds == original.Bounds && Find("Bottom action") is not null,
                    "Reversing the content restores the bottom app bar to its original position");
                continue;
            }

            var firstTitle = Require(caption).Node.Bounds;
            check(firstTurn.Bounds.Y == original.Bounds.Y - 48 && firstTurn.Scroll is { Offset.Y: 0 } &&
                firstTitle.Y < originalTitle.Y,
                $"{mode} collapses and transitions to the small title before moving the content " +
                $"(viewport {original.Bounds.Y} to {firstTurn.Bounds.Y}, offset {firstTurn.Scroll?.Offset.Y}, title {originalTitle.Y} to {firstTitle.Y})");
            Turn(-4);
            var scrolled = GetPane();
            check(scrolled.Scroll is { Offset.Y: > 48 } && scrolled.Bounds.Y == firstTurn.Bounds.Y,
                $"{mode} scrolls the content after the bar has reached its collapsed height");
            Turn(.25f);
            var reversed = GetPane();
            if (mode == Material3AppBarScrollMode.EnterAlways)
                check(reversed.Bounds.Y > firstTurn.Bounds.Y && reversed.Scroll?.Offset.Y == scrolled.Scroll?.Offset.Y,
                    "EnterAlways expands before scrolling the content back");
            else
                check(reversed.Bounds.Y == firstTurn.Bounds.Y && reversed.Scroll?.Offset.Y < scrolled.Scroll?.Offset.Y,
                    "ExitUntilCollapsed keeps the compact title until the content returns to its start");
            Turn(20);
            Turn(20);
            check(GetPane().Bounds.Y == original.Bounds.Y && GetPane().Scroll is { Offset.Y: 0 },
                $"{mode} returns to the expanded title once both the content and bar have returned");

            var dragX = original.Bounds.X + 210;
            var dragY = original.Bounds.Y - 14;
            Frame(new(dragX, dragY), down: true, press: true);
            Frame(new(dragX, dragY - 38), down: true);
            Frame(new(dragX, dragY - 38), release: true);
            Frame();
            check(GetPane().Bounds.Y == original.Bounds.Y - 48 && GetPane().Scroll is { Offset.Y: 0 },
                $"A direct drag on the {mode} app bar settles at the compact endpoint");

            UiAccessibilityNode GetPane() => Require("Scroll view").Node;
            void Turn(float wheel)
            {
                Frame(Center(GetPane().Bounds), wheel: wheel);
                Frame();
            }
        }

        using var plainFlexible = Material.ScrollableAppBars(Material.LargeFlexibleTopAppBar("Flexible title"),
            Dux.SizedBox(Material.Text("Tall content"), height: 500), Material3AppBarScrollMode.EnterAlways, height: 300);
        active = plainFlexible;
        Frame();
        var flexibleViewport = Require("Scroll view").Node.Bounds;
        check(flexibleViewport.Y == 128, "Large flexible app bar without a subtitle uses the 120-unit expanded token");

        using var flexibleWithSubtitle = Material.ScrollableAppBars(
            Material.LargeFlexibleTopAppBar("Flexible title", "Flexible subtitle"),
            Dux.SizedBox(Material.Text("Tall content"), height: 500), Material3AppBarScrollMode.EnterAlways,
            height: 300, motion: Material3AppBarMotion.SnapOnly);
        active = flexibleWithSubtitle;
        Frame();
        var expandedViewport = Require("Scroll view").Node.Bounds;
        check(expandedViewport.Y - flexibleViewport.Y == 32, "Large flexible app bar with a subtitle uses the 152-unit expanded token");
        Frame(Center(expandedViewport), wheel: -4);
        Frame();
        var collapsedViewport = Require("Scroll view").Node.Bounds;
        check(expandedViewport.Y - collapsedViewport.Y == 88 &&
            Require("Flexible subtitle").Node.Bounds.Y < collapsedViewport.Y,
            "A collapsed flexible app bar retains the compact subtitle in its 64-unit toolbar");

        var startDrag = new UiVector2(270, collapsedViewport.Y - 18);
        var endDrag = new UiVector2(startDrag.X, startDrag.Y + 54);
        Frame(startDrag, down: true, press: true);
        Frame(endDrag, down: true);
        Frame(endDrag, release: true);
        Frame();
        var partialHeight = Require("Scroll view").Node.Bounds.Y;
        context.State.AdvanceTime(.04f);
        Frame();
        var animatingHeight = Require("Scroll view").Node.Bounds.Y;
        context.State.AdvanceTime(.4f);
        Frame();
        check(partialHeight > collapsedViewport.Y && animatingHeight > partialHeight &&
            animatingHeight < expandedViewport.Y && Require("Scroll view").Node.Bounds == expandedViewport,
            "SnapOnly animates a released top bar drag to its expanded endpoint with the default-effect spring");

        var topFling = DragAppBar(expandTop: true);
        check(topFling.Early is > 0 and < 68 && topFling.Final == 0,
            $"A quick top drag starts on the collapsed side, continues expanding on release and settles fully open ({topFling})");
        check(DragAppBar().Final == 0,
            "A quick upward top drag below the midpoint stops when the signed decay exceeds the reference threshold");
        var bottomFling = DragAppBar(bottom: true);
        check(bottomFling.Early is >= 0 and < 20 && bottomFling.Final == 0,
            $"The bottom bar reverses direction on downward release as in AndroidX 1.5.0 ({bottomFling})");
        var bottomSnap = DragAppBar(bottom: true, distance: 56, motion: Material3AppBarMotion.SnapOnly);
        check(bottomSnap.Early is > 56 and <= 80 && bottomSnap.Final == 80,
            $"The FastSpatial spring can settle the bottom bar completely outside the viewport ({bottomSnap})");
        var slow = DragAppBar(expandTop: true, slow: true);
        check(slow.Early > topFling.Early && slow.Final == 88,
            $"A slow release from the same position settles on the collapsed side ({slow})");
        var decayOnly = DragAppBar(expandTop: true, motion: Material3AppBarMotion.FlingOnly);
        check(decayOnly.Early is > 0 and < 68 && decayOnly.Final is > 0 and < 44,
            $"FlingOnly leaves the bar where the spline ends without snapping ({decayOnly})");
        check(DragAppBar(motion: Material3AppBarMotion.None) == (20, 20),
            "None leaves the app bar where the pointer releases it");
        check(DragAppBar(cancel: true).Final == 0,
            "Losing the pointer before release settles without using the stored fling velocity");
        check(DragAppBar(reduced: true) == (0, 0) && DragAppBar(bottom: true, reduced: true) == (0, 0),
            "The platform's reduced-motion setting settles both bars immediately without fling");
        var interrupted = DragAppBar(expandTop: true, interrupt: true);
        check(interrupted.Early is > 0 and < 68 && interrupted.Early == interrupted.Final,
            "Pressing a moving bar again interrupts its fling before the drag threshold");

        var friction = DragAppBar(expandTop: true, animations: new(Top: new(Material3AppBarMotion.FlingOnly,
            Fling: new(FrictionMultiplier: 4))));
        check(friction.Final > decayOnly.Final + 15 && friction.Final < 68,
            $"Spline friction changes the endpoint without forcing a snap ({friction})");
        var exponential = DragAppBar(expandTop: true, animations: new(Top: new(Material3AppBarMotion.FlingOnly,
            Fling: new(Material3AppBarDecay.Exponential, FrictionMultiplier: 4))));
        check(MathF.Abs(exponential.Final - 38.24f) < .15f,
            $"Exponential decay applies the configured friction to the released velocity ({exponential})");

        var created = 0;
        var customDecay = DragAppBar(expandTop: true, animations: new(Top: new(Material3AppBarMotion.FlingOnly,
            Fling: new Material3AppBarFlingOptions
            {
                CreateTimeline = velocity =>
                {
                    created++;
                    return new(.26, elapsed => Math.CopySign(elapsed / .26 * 31, velocity));
                }
            })));
        check(created == 1 && MathF.Abs(customDecay.Final - 37) < .01f,
            $"A C# decay callback receives the tracked signed velocity and supplies the displacement curve ({customDecay})");

        var linearOptions = new Material3AppBarSnapOptions(Material3AppBarSnap.Tween, .8f, UiAnimationEasing.Linear);
        var linear = DragAppBar(expandTop: true, animations: new(Top: new(Material3AppBarMotion.SnapOnly, Snap: linearOptions)));
        var quadratic = DragAppBar(expandTop: true, animations: new(Top: new(Material3AppBarMotion.SnapOnly,
            Snap: linearOptions with { Progress = progress => progress * progress })));
        check(quadratic.Early > 68 && quadratic.Early < linear.Early && linear.Final == 88 && quadratic.Final == 88,
            $"Built-in and custom tween timing share the same endpoint and sample distinct progress ({linear}, {quadratic})");
        var reducedTween = DragAppBar(expandTop: true, reduced: true, animations: new(Top: new(Material3AppBarMotion.SnapOnly,
            Snap: linearOptions with { Progress = _ => throw new InvalidOperationException("Reduced motion sampled custom progress.") })));
        check(reducedTween == (88, 88), "Reduced motion settles immediately without evaluating custom tween progress");

        var bottomDamping = DragAppBar(bottom: true, distance: 56, animations: new(
            Top: new(Material3AppBarMotion.None),
            Bottom: new(Material3AppBarMotion.SnapOnly, Snap: new(Stiffness: 300, DampingRatio: 1.4f))));
        check(bottomDamping.Early > 56 && bottomDamping.Early < bottomSnap.Early && bottomDamping.Final == 80,
            $"An independently configured overdamped bottom spring settles more gradually ({bottomDamping})");

        foreach (var mode in Enum.GetValues<Material3AppBarScrollMode>())
        {
            var clicks = 0;
            using var connected = Material.ScrollableAppBars(
                Material.MediumTopAppBar("Nested title"),
                Dux.Column(new UiFlexOptions(), Material.Button("Content action", () => clicks++),
                    Dux.SizedBox(Material.Text("Nested scroll"), height: 900)),
                mode, height: 330, motion: Material3AppBarMotion.None, bottomBar: Material.BottomAppBar(Material.Text("Bottom bar")),
                hideBottomBarOnScroll: true, reducedMotion: true);
            active = connected;
            Frame();
            var expanded = Viewport();
            var point = new UiVector2(expanded.Bounds.X + 220, expanded.Bounds.Y + 55);

            Frame(point, down: true, press: true);
            Frame(point with { Y = point.Y - 35 }, down: true);
            Frame(point with { Y = point.Y - 35 }, release: true);
            Frame();
            check(Viewport().Bounds == expanded.Bounds && Viewport().Scroll?.Offset.Y == 0,
                $"A mouse drag in {mode} content does not pan unless the app enables it");

            var action = Center(Require("Content action").Node.Bounds);
            Frame(action, down: true, press: true, touch: true);
            Frame(action, release: true, touch: true);
            check(clicks == 1, $"A short touch in {mode} still invokes its child button");

            Frame(point, down: true, press: true, touch: true);
            Frame(point with { Y = point.Y - 60 }, down: true, touch: true);
            Frame(point with { Y = point.Y - 60 }, down: true, touch: true);
            var first = Viewport();
            Frame(point with { Y = point.Y - 120 }, down: true, touch: true);
            Frame(point with { Y = point.Y - 120 }, down: true, touch: true);
            var second = Viewport();
            Frame(point with { Y = point.Y - 100 }, down: true, touch: true);
            Frame(point with { Y = point.Y - 100 }, down: true, touch: true);
            var reverse = Viewport();
            Frame(point, release: true, touch: true);
            Frame();

            if (mode == Material3AppBarScrollMode.Pinned)
                check(first.Bounds.Y == expanded.Bounds.Y && first.Scroll?.Offset.Y == 60 &&
                    second.Bounds.Height > expanded.Bounds.Height && reverse.Scroll?.Offset.Y == 100,
                    "Pinned touch scrolling keeps the top bar fixed and moves the bottom bar by consumed content distance");
            else
            {
                check(first.Bounds.Y == expanded.Bounds.Y - 48 && first.Scroll?.Offset.Y == 0 &&
                    second.Scroll?.Offset.Y == 60 && second.Bounds.Height > first.Bounds.Height,
                    $"The {mode} top bar consumes a touch step before the body and the bottom bar follows consumed content");
                if (mode == Material3AppBarScrollMode.EnterAlways)
                    check(reverse.Bounds.Y == first.Bounds.Y + 20 && reverse.Scroll?.Offset.Y == 60,
                        "EnterAlways takes the reversing touch before the body");
                else
                    check(reverse.Bounds.Y == first.Bounds.Y && reverse.Scroll?.Offset.Y == 40 &&
                        Viewport().Bounds.Y == expanded.Bounds.Y,
                        "ExitUntilCollapsed returns the touch remainder to the top bar only after the body reaches its start");
            }
        }

        check(DragContentFling() is > 18 and < 100,
            "A released content touch continues scrolling with its captured velocity");
        check(DragContentFling(reduced: true) == 18,
            "Reduced motion stops content at the last touch position");
        check(DragContentFling(cancel: true) == 18,
            "Cancelling touch capture never flings the content");
        check(DragContentFling(mouse: true) > 18,
            "The mouse opt-in takes the same nested scroll and fling path");
        DragContentFling(interrupt: true);

        using var contentEdge = Material.ScrollableAppBars(Material.TopAppBar("Pinned edge"),
            Dux.SizedBox(Material.Text("Short scroll content"), height: 260), Material3AppBarScrollMode.Pinned,
            height: 330, bottomBar: Material.BottomAppBar(Material.Text("Bottom edge")), hideBottomBarOnScroll: true);
        active = contentEdge;
        Frame();
        var edgeViewport = Viewport().Bounds;
        var edgeStart = Center(edgeViewport);
        var edgeEnd = edgeStart with { Y = edgeStart.Y - 20 };
        var edgeTime = context.State.InputTimeSeconds + 1;
        Frame(edgeStart, down: true, press: true, touch: true, time: edgeTime);
        Frame(edgeEnd, down: true, touch: true, time: edgeTime + .04);
        Frame(edgeEnd, release: true, touch: true, time: edgeTime + .05);
        Frame();
        var partlyHidden = Viewport().Bounds.Height - edgeViewport.Height;
        for (var i = 0; i < 12; i++)
        {
            context.State.AdvanceTime(.05f);
            Frame();
        }
        var settledHeight = Viewport().Bounds.Height - edgeViewport.Height;
        check(partlyHidden is > 0 and < 80 && settledHeight is 0 or 80,
            $"The bottom bar settles after a content fling reaches the scroll edge ({partlyHidden} to {settledHeight})");

        (int Top, int Bottom, double Used) OfferVelocityToPartiallyHiddenBars(Material3AppBarMotion topMotion)
        {
            var topCalls = 0;
            var bottomCalls = 0;
            var topOptions = new Material3AppBarFlingOptions { CreateTimeline = velocity =>
            {
                if (velocity == -360) topCalls++;
                return new(.2, elapsed => elapsed * velocity);
            } };
            var bottomOptions = new Material3AppBarFlingOptions { CreateTimeline = velocity =>
            {
                if (velocity == -360) bottomCalls++;
                return new(.2, elapsed => elapsed * velocity);
            } };
            using var page = Material.ScrollableAppBars(Material.MediumTopAppBar("Top release"),
                Dux.SizedBox(Material.Text("Release input"), height: 700), Material3AppBarScrollMode.EnterAlways, height: 330,
                animations: new(Top: new(topMotion, Fling: topMotion == Material3AppBarMotion.SnapOnly ? null : topOptions),
                    Bottom: new(Material3AppBarMotion.FlingOnly, Fling: bottomOptions)),
                bottomBar: Material.BottomAppBar(Material.Text("Bottom release")), hideBottomBarOnScroll: true);
            active = page;
            Frame();
            var content = (UiMultiChildWidget)((UiMultiChildWidget)page).Children[1];
            var connection = ((UiScrollView)content.Children[0]).NestedScrollConnection!;
            connection.OnPreScroll(UiScrollAxis.Vertical, UiNestedScrollSource.Drag, 20);
            connection.OnPostScroll(UiScrollAxis.Vertical, UiNestedScrollSource.Drag, 20, 0);
            var used = connection.OnPostFling(UiScrollAxis.Vertical, -140, -360);
            return (topCalls, bottomCalls, used);
        }

        check(OfferVelocityToPartiallyHiddenBars(Material3AppBarMotion.FlingOnly) == (1, 0, -360),
            "A top app bar accepting edge velocity starts one decay without restarting the same velocity in the bottom bar");
        check(OfferVelocityToPartiallyHiddenBars(Material3AppBarMotion.SnapOnly) == (0, 1, -360),
            "A top app bar that only snaps leaves the edge velocity for the bottom bar to accept");

        foreach (var mode in new[] { Material3AppBarScrollMode.EnterAlways, Material3AppBarScrollMode.ExitUntilCollapsed })
        {
            var inner = Dux.ScrollView(Dux.SizedBox(Material.Text("Inner list"), height: 180), new(Height: 100));
            var middle = Dux.ScrollView(Dux.Column(new UiFlexOptions(Spacing: 0), inner,
                Dux.SizedBox(Material.Text("Middle notes"), height: 200)), new(Height: 150));
            using var page = Material.ScrollableAppBars(Material.MediumTopAppBar("Nested list"),
                Dux.Column(new UiFlexOptions(Spacing: 0), middle,
                    Dux.SizedBox(Material.Text("Outer content"), height: 650)), mode, height: 360,
                motion: Material3AppBarMotion.None, bottomBar: Material.BottomAppBar(Material.Text("Footer")),
                hideBottomBarOnScroll: true, reducedMotion: true);
            active = page;
            Frame();
            var expanded = Viewport().Bounds;
            var pointer = new UiVector2(expanded.X + 145, expanded.Y + 42);
            Frame(pointer, down: true, press: true, touch: true);

            void Move(float dy)
            {
                pointer = pointer with { Y = pointer.Y + dy };
                Frame(pointer, down: true, touch: true);
                Frame(pointer, down: true, touch: true);
            }

            Move(-52);
            var collapsed = Viewport().Bounds;
            check(collapsed.Y == expanded.Y - 48 && inner.Offset.Y == 0 && middle.Offset.Y == 0 &&
                Viewport().Scroll?.Offset.Y == 0, $"The {mode} app bar receives the initial nested drag before the lists");
            Move(-21);
            check(inner.Offset.Y == 21 && middle.Offset.Y == 0 && Viewport().Scroll?.Offset.Y == 0 &&
                Viewport().Bounds.Height == collapsed.Height + 21,
                $"The inner list consumes {mode} motion first and the bottom bar follows it");
            Move(-(inner.VerticalScrollRange - 21 + 23));
            check(inner.Offset.Y == inner.VerticalScrollRange && middle.Offset.Y == 23 && Viewport().Scroll?.Offset.Y == 0,
                $"The middle list in {mode} receives only the remaining movement outside the initial hit bounds");
            Move(-(middle.VerticalScrollRange - 23 + 30));
            check(middle.Offset.Y == middle.VerticalScrollRange && Viewport().Scroll?.Offset.Y == 30,
                $"The {mode} outer viewport receives motion once both nested lists reach their end");

            var innerEnd = inner.Offset.Y;
            Move(20);
            if (mode == Material3AppBarScrollMode.EnterAlways)
                check(Viewport().Bounds.Y == collapsed.Y + 20 && inner.Offset.Y == innerEnd &&
                    Viewport().Scroll?.Offset.Y == 30, "EnterAlways intercepts the reversed nested drag");
            else
            {
                check(Viewport().Bounds.Y == collapsed.Y && inner.Offset.Y == innerEnd - 20 &&
                    Viewport().Scroll?.Offset.Y == 30, "ExitUntilCollapsed lets the inner list consume reversed movement");
                Move(inner.Offset.Y + middle.Offset.Y + 30 + 60);
                check(Viewport().Bounds.Y == expanded.Y && inner.Offset.Y == 0 && middle.Offset.Y == 0 &&
                    Viewport().Scroll?.Offset.Y == 0, "ExitUntilCollapsed expands only after all captured lists reach their start");
            }
            Frame(pointer, release: true, touch: true);
        }

        var flingList = Dux.ScrollView(Dux.SizedBox(Material.Text("Short inner"), height: 140), new(Height: 110));
        using var nestedFling = Material.ScrollableAppBars(Material.TopAppBar("Nested fling"),
            Dux.Column(new UiFlexOptions(Spacing: 0), flingList, Dux.SizedBox(Material.Text("Long outer"), height: 700)),
            Material3AppBarScrollMode.Pinned, height: 330);
        active = nestedFling;
        Frame();
        var flingBounds = Viewport().Bounds;
        var flingStart = new UiVector2(flingBounds.X + 145, flingBounds.Y + 55);
        var flingEnd = flingStart with { Y = flingStart.Y - 18 };
        var flingTime = context.State.InputTimeSeconds + 1;
        Frame(flingStart, down: true, press: true, touch: true, time: flingTime);
        Frame(flingEnd, down: true, touch: true, time: flingTime + .036);
        Frame(flingEnd, release: true, touch: true, time: flingTime + .046);
        Frame();
        var unrelatedTouch = new UiVector2(flingBounds.X + 145, flingBounds.Y + flingBounds.Height + 20);
        Frame(unrelatedTouch, down: true, press: true, touch: true);
        Frame(unrelatedTouch, release: true, touch: true);
        context.State.AdvanceTime(.8f);
        Frame();
        Frame();
        check(flingList.Offset.Y == 30 && Viewport().Scroll?.Offset.Y > 20,
            "A fling carries leftover movement through a nested list after a touch outside its viewport");

        static UiWidget IndependentPages() => Material.ScrollableAppBars(Material.MediumTopAppBar("Outer app bar"),
            Dux.Column(new UiFlexOptions(Spacing: 0),
                Material.ScrollableAppBars(Material.MediumTopAppBar("Inner app bar"),
                    Dux.SizedBox(Material.Text("Inside both scrolling pages"), height: 260),
                    Material3AppBarScrollMode.ExitUntilCollapsed, height: 250, motion: Material3AppBarMotion.None),
                Dux.SizedBox(Material.Text("Outer page content"), height: 600)),
            Material3AppBarScrollMode.ExitUntilCollapsed, height: 400, motion: Material3AppBarMotion.None);
        using var nestedPages = IndependentPages();
        active = nestedPages;
        Frame();
        UiAccessibilityNode[] PaneNodes() => tree.CaptureSnapshot().Elements
            .Where(element => element.Node.Name == "Scroll view" && element.Node.Scroll.HasValue)
            .Select(element => element.Node).OrderBy(node => node.Bounds.Y).ToArray();
        var independentPanes = PaneNodes();
        var independentStart = Center(independentPanes[1].Bounds);
        var independentPointer = independentStart;
        Frame(independentPointer, down: true, press: true, touch: true);
        void MoveIndependent(float pixels)
        {
            independentPointer = independentPointer with { Y = independentPointer.Y - pixels };
            Frame(independentPointer, down: true, touch: true);
            Frame(independentPointer, down: true, touch: true);
        }
        MoveIndependent(52);
        var outerCollapsed = PaneNodes();
        check(outerCollapsed[0].Bounds.Y == independentPanes[0].Bounds.Y - 48 &&
            outerCollapsed[1].Bounds.Y - outerCollapsed[0].Bounds.Y == independentPanes[1].Bounds.Y - independentPanes[0].Bounds.Y,
            "A separately configured outer app bar intercepts a touch inside the inner page before the inner bar");
        MoveIndependent(52);
        var bothCollapsed = PaneNodes();
        check(bothCollapsed[0].Bounds.Y == outerCollapsed[0].Bounds.Y && bothCollapsed[1].Bounds.Y == outerCollapsed[1].Bounds.Y - 48,
            "After the outer bar collapses, the next touch delta reaches the separately configured inner app bar");
        MoveIndependent(100);
        var scrolledPanes = PaneNodes();
        check(scrolledPanes[0].Scroll?.Offset.Y == 26 && scrolledPanes[1].Scroll?.Offset.Y == 74,
            $"The inner app bar's body reaches its edge and hands the rest to the outer body ({scrolledPanes[0].Scroll?.Offset.Y}, {scrolledPanes[1].Scroll?.Offset.Y})");
        Frame(independentPointer, release: true, touch: true);

        using var independentWheel = IndependentPages();
        active = independentWheel;
        Frame();
        independentPanes = PaneNodes();
        Frame(Center(independentPanes[1].Bounds), wheel: -2);
        Frame();
        outerCollapsed = PaneNodes();
        check(outerCollapsed[0].Bounds.Y == independentPanes[0].Bounds.Y - 48 &&
            outerCollapsed[1].Bounds.Y - outerCollapsed[0].Bounds.Y == independentPanes[1].Bounds.Y - independentPanes[0].Bounds.Y &&
            outerCollapsed.All(pane => pane.Scroll?.Offset.Y == 0), "A wheel event in the inner body first reaches the outer app bar");
        Frame(Center(outerCollapsed[1].Bounds), wheel: -2);
        Frame();
        bothCollapsed = PaneNodes();
        check(bothCollapsed[0].Bounds.Y == outerCollapsed[0].Bounds.Y && bothCollapsed[1].Bounds.Y == outerCollapsed[1].Bounds.Y - 48 &&
            bothCollapsed.All(pane => pane.Scroll?.Offset.Y == 0), "The next wheel event collapses the independent inner app bar");
        Frame(Center(bothCollapsed[1].Bounds), wheel: -4);
        Frame();
        scrolledPanes = PaneNodes();
        check(scrolledPanes[1].Scroll?.Offset.Y == 74 && scrolledPanes[0].Scroll?.Offset.Y > 0,
            $"One wheel event reaches the inner edge and uses its remaining distance in the outer body ({scrolledPanes[0].Scroll?.Offset.Y}, {scrolledPanes[1].Scroll?.Offset.Y})");

        using var independentFling = Material.ScrollableAppBars(Material.TopAppBar("Outer pinned app bar"),
            Dux.Column(new UiFlexOptions(Spacing: 0),
                Material.ScrollableAppBars(Material.TopAppBar("Inner pinned app bar"),
                    Dux.SizedBox(Material.Text("Short body"), height: 160), Material3AppBarScrollMode.Pinned, height: 200),
                Dux.SizedBox(Material.Text("Long body"), height: 500)),
            Material3AppBarScrollMode.Pinned, height: 380);
        active = independentFling;
        Frame();
        independentPanes = PaneNodes();
        var independentInnerLimit = independentPanes[1].Scroll!.Value.Content.Y - independentPanes[1].Scroll!.Value.Viewport.Y;
        var innerFlingStart = Center(independentPanes[1].Bounds);
        var innerFlingEnd = innerFlingStart with { Y = innerFlingStart.Y - 18 };
        var innerFlingTime = context.State.InputTimeSeconds + 1;
        Frame(innerFlingStart, down: true, press: true, touch: true, time: innerFlingTime);
        Frame(innerFlingEnd, down: true, touch: true, time: innerFlingTime + .036);
        Frame(innerFlingEnd, release: true, touch: true, time: innerFlingTime + .046);
        Frame();
        context.State.AdvanceTime(.8f);
        Frame();
        Frame();
        scrolledPanes = PaneNodes();
        check(scrolledPanes[1].Scroll?.Offset.Y == independentInnerLimit && scrolledPanes[0].Scroll?.Offset.Y > 20,
            $"Release carries the same fling through two separate app bar bodies ({scrolledPanes[0].Scroll?.Offset.Y}, {scrolledPanes[1].Scroll?.Offset.Y})");

        UiAccessibilityNode Viewport() => Require("Scroll view").Node;

        float DragContentFling(bool reduced = false, bool cancel = false, bool mouse = false, bool interrupt = false)
        {
            using var connected = Material.ScrollableAppBars(Material.TopAppBar("Pinned title"),
                Dux.SizedBox(Material.Text("Nested content"), height: 920), Material3AppBarScrollMode.Pinned,
                height: 330, motion: Material3AppBarMotion.None, reducedMotion: reduced, allowMouseContentDrag: mouse);
            active = connected;
            Frame();
            var point = Center(Viewport().Bounds);
            var end = point with { Y = point.Y - 18 };
            var time = context.State.InputTimeSeconds + 1;
            Frame(point, down: true, press: true, touch: !mouse, time: time);
            Frame(end, down: true, touch: !mouse, time: time + .036);
            Frame(end, release: !cancel, touch: !mouse, time: time + .046);
            Frame();
            if (interrupt)
            {
                context.State.AdvanceTime(.04f);
                Frame();
                Frame(point, down: true, press: true, touch: true);
                Frame(point, release: true, touch: true);
            }
            var interruptedOffset = Viewport().Scroll?.Offset.Y ?? -1;
            context.State.AdvanceTime(.8f);
            Frame();
            Frame();
            var final = Viewport().Scroll?.Offset.Y ?? -1;
            if (interrupt)
                check(interruptedOffset > 18 && final == interruptedOffset,
                    $"Putting a finger down again stops the ongoing content fling ({interruptedOffset} to {final})");
            return final;
        }

        (float Early, float Final) DragAppBar(bool bottom = false, bool expandTop = false, bool slow = false,
            bool cancel = false, bool reduced = false, bool interrupt = false, float distance = 20,
            Material3AppBarMotion motion = Material3AppBarMotion.FlingAndSnap, Material3AppBarAnimations? animations = null)
        {
            var clicks = 0;
            var topBar = Material.LargeFlexibleTopAppBar("Motion title", "Motion subtitle");
            var content = Dux.SizedBox(Material.Text("Long scroll content"), height: 720);
            var bottomBar = bottom ? Material.BottomAppBar(Material.Button("Bottom click", () => clicks++)) : null;
            var mode = bottom ? Material3AppBarScrollMode.Pinned : Material3AppBarScrollMode.EnterAlways;
            using var appBars = animations is null
                ? Material.ScrollableAppBars(topBar, content, mode, 360, motion, bottomBar, hideBottomBarOnScroll: bottom)
                : Material.ScrollableAppBars(topBar, content, mode, 360, animations, bottomBar, hideBottomBarOnScroll: bottom);
            active = appBars;
            Frame(hostReduced: reduced);
            if (bottom)
            {
                var button = Center(Require("Bottom click").Node.Bounds);
                Frame(button, down: true, press: true, hostReduced: reduced);
                Frame(button, release: true, hostReduced: reduced);
                check(clicks == 1, "A draggable bottom app bar preserves clicks on its child buttons");
            }

            var expanded = Require("Scroll view").Node.Bounds;
            if (expandTop)
            {
                Frame(Center(expanded), wheel: -6);
                Frame();
            }
            var pane = Require("Scroll view").Node.Bounds;
            var origin = new UiVector2(pane.X + 280, bottom ? pane.Y + pane.Height + 20 : pane.Y - 38);
            var end = new UiVector2(origin.X, origin.Y + (bottom || expandTop ? distance : -distance));
            var start = context.State.InputTimeSeconds + 1;
            var move = start + (slow ? .4 : .04);
            Frame(origin, down: true, press: true, time: start, hostReduced: reduced);
            Frame(end, down: true, time: move, hostReduced: reduced);
            Frame(end, release: !cancel, time: move + .01, hostReduced: reduced);
            Frame(hostReduced: reduced);
            context.State.AdvanceTime(.02f);
            Frame(hostReduced: reduced);
            if (interrupt)
                Frame(end, down: true, press: true);
            var early = HiddenAmount();
            if (interrupt)
                Frame(end, release: true);
            for (var i = 0; i < 2; i++)
            {
                context.State.AdvanceTime(.7f);
                Frame(hostReduced: reduced);
            }
            return (early, HiddenAmount());

            float HiddenAmount()
            {
                var bounds = Require("Scroll view").Node.Bounds;
                return bottom ? bounds.Height - expanded.Height : expanded.Y - bounds.Y;
            }
        }
    }

    private static void CheckMotionScheme(UiContext context, Action<bool, string> check)
    {
        CheckComposeSpringDuration(check);
        var standard = Material3MotionScheme.Standard;
        var expressive = Material3MotionScheme.Expressive;
        check(standard == new Material3MotionScheme(new Material3SpringSpec(.9, 700), new Material3SpringSpec(.9, 1400),
                new Material3SpringSpec(.9, 300), new Material3SpringSpec(1, 1600), new Material3SpringSpec(1, 3800), new Material3SpringSpec(1, 800)),
            "The six standard spring specifications match Android Material 3 1.5.0");
        check(expressive == standard with { DefaultSpatial = new(.8, 380), FastSpatial = new(.6, 800), SlowSpatial = new(.8, 200) },
            "The six expressive spring specifications match Android Material 3 1.5.0");

        var fastSpatial = new Material3SpringSpec(.75, 96);
        var fastEffects = new Material3SpringSpec(1.4, 120);
        var outer = new StyleProbe();
        var inner = new StyleProbe();
        var reset = new StyleProbe();
        var firstExpressive = new StyleProbe();
        var sibling = new StyleProbe();
        using var scope = Dux.Column(new UiFlexOptions(Spacing: 0),
            Material.MaterialTheme(Dux.Column(new UiFlexOptions(Spacing: 0),
                outer,
                Material.MaterialTheme(inner, new() { SpringScheme = new(FastEffects: fastEffects) }),
                Material.MaterialTheme(reset, new(MotionPreset: Material3MotionPreset.Standard)
                    { TypographyPreset = Material3TypographyPreset.Standard }),
                Material.MaterialExpressiveTheme(firstExpressive, new Material3ExpressiveOptions
                {
                    SpringScheme = new(FastEffects: fastEffects)
                })),
                new() { SpringScheme = new(FastSpatial: fastSpatial), TypographyPreset = Material3TypographyPreset.Emphasized }),
            sibling);
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        context.NewFrame(new(1f / 60, new(640, 480), new(1, 1)), idle, new(0, 0, 640, 480), UiTextSettings.Default);
        context.Render(new Screen(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 8);
            scope.Render(ui);
        }));
        using var data = context.GetDrawData();
        check(outer.MotionScheme == standard with { FastSpatial = fastSpatial }
            && inner.MotionScheme == standard with { FastSpatial = fastSpatial, FastEffects = fastEffects },
            "A nested Material scope overrides individual spring roles and inherits all others");
        check(reset.MotionScheme == standard && sibling.MotionScheme == standard
            && firstExpressive.MotionScheme == expressive with { FastEffects = fastEffects },
            "Explicit presets and the first expressive scope choose their own defaults and leave siblings untouched");
        check(outer.EmphasizedDisplay is { Weight: UiTextWeight.Medium, LetterSpacing: 0 }
            && inner.EmphasizedDisplay == outer.EmphasizedDisplay
            && reset.EmphasizedDisplay is { Weight: UiTextWeight.Regular, LetterSpacing: -.2f }
            && firstExpressive.EmphasizedDisplay == reset.EmphasizedDisplay
            && sibling.EmphasizedDisplay == reset.EmphasizedDisplay,
            "Emphasized typography inherits independently of motion and resets in the first Expressive scope");

        var opening = new UiOverlayMotionSample(.8f, 0, 0);
        var tooltip = new MaterialTooltipMotion(inner.MotionScheme!);
        var defaultTooltip = MaterialTooltipMotion.Standard;
        var timing = tooltip.EntryTiming(opening, default);
        var sample = tooltip.Enter(.1, opening, default, timing);
        var baseline = defaultTooltip.Enter(.1, opening, default, defaultTooltip.EntryTiming(opening, default));
        var settled = tooltip.Enter(timing.Duration, opening, default, timing);
        check(sample.Scale < baseline.Scale && sample.Opacity < baseline.Opacity && settled.Scale == 1 && settled.Opacity == 1,
            "Tooltip scale and opacity follow their separate scoped springs until both reach the target");

        var overlayStart = new UiOverlayMotionSample(1, 1, 0, new(350, 350));
        var sheet = MaterialModalSheetMotion.Standard;
        var sheetTiming = sheet.EntryTiming(overlayStart, new(0, 350));
        check(sheetTiming == new UiOverlayMotionTiming(.474, .165) &&
            sheet.Enter(.165, overlayStart, default, sheetTiming).BackdropOpacity == 1 &&
            sheet.Enter(.165, overlayStart, default, sheetTiming).Translation.Y != 0 &&
            sheet.Enter(.474, overlayStart, default, sheetTiming).Translation.Y == 0,
            "The sheet's position and scrim have separate Compose spring cutoffs");

        var closing = new UiOverlayMotionSample(1, 1, 1) { SettlingGesture = true, TranslationVelocity = new(0, 3000) };
        var expressiveSheet = new MaterialModalSheetMotion(expressive);
        var closingTarget = new UiVector2(0, 240);
        var closeTiming = expressiveSheet.ExitTiming(closing, closingTarget);
        check(closeTiming == new UiOverlayMotionTiming(.648, .165) &&
            expressiveSheet.Exit(.648, closing, closingTarget, closeTiming).Translation.Y == 240,
            "The expressive sheet settles at the Compose duration of its released drag");

        check(MaterialNavigationDrawerMotion.Standard.EntryTiming(overlayStart, new(350, 0)).Duration == .474 &&
            MaterialNavigationDrawerMotion.Standard.Duration(10, 0, 0, opening: true, settlingGesture: false) == .324 &&
            defaultTooltip.EntryTiming(opening, default) == new UiOverlayMotionTiming(.113, .107),
            "Drawer travel and tooltip scale and opacity use the pinned Compose durations");

        var menu = new MaterialFadeScaleMotion(Material3Theme.ExpressiveLight.Theme, initiallyOpen: false);
        menu.Advance(0, open: true);
        var beforeFade = menu.Advance(.106, open: true);
        var afterFade = menu.Advance(.107, open: true);
        var settledMenu = menu.Advance(.189, open: true);
        check(MathF.Abs(beforeFade.Scale - 1.007577896f) < .000002f && MathF.Abs(beforeFade.Opacity - .989054382f) < .000002f &&
            afterFade.Opacity == 1 && MathF.Abs(afterFade.Scale - 1.008353233f) < .000002f && afterFade.Active &&
            settledMenu == new UiMenuMotionSample(1, 1, false),
            "Expressive menu fade reaches its Compose cutoff before its scale settles");
    }

    private static void CheckComposeSpringDuration(Action<bool, string> check)
    {
        // Measured with FloatSpringSpec from animation-core-android 1.12.0.
        (float Damping, float Stiffness, float From, float To, float Velocity, int Milliseconds)[] cases =
        [
            (.9f, 700, 350, 0, 0, 474), (.9f, 700, 10, 0, 0, 324), (.9f, 700, 10, 3500, 0, 570),
            (.8f, 380, 350, 0, 0, 703), (.8f, 380, 0, 240, 3000, 648), (.8f, 380, 120, 240, -3000, 684),
            (.9f, 1400, .8f, 1, 0, 113), (.6f, 800, .8f, 1, 0, 189), (.6f, 800, 1, .8f, 0, 189),
            (1, 1600, 0, 1, 0, 165), (1, 3800, 1, 0, 0, 107), (1, 3800, 0, 240, 0, 206),
            (1, 800, 0, 1, 0, 234), (1, 100, .25f, 0, -100, 908), (1, 100, .25f, 0, 100, 914),
            (1.6f, 100, .25f, 0, -100, 1686), (1.6f, 100, .25f, 0, 100, 1726), (1.6f, 100, -40, 20, 3000, 2435),
            (1, 100, .25f, .25f, 0, 0), (1, 100, 5, 5, 50, 833), (1.0001f, 100, 5, 0, 0, 846),
            (.9999f, 100, 5, 0, 0, 1047), (.8f, 380, .0001f, 0, 0, 0)
        ];
        foreach (var (damping, stiffness, from, to, velocity, expected) in cases)
        {
            var actual = UiSpringDuration.ComposeSeconds(stiffness, damping, from - to, velocity, .01f);
            check(actual == expected / 1000d,
                $"Compose spring duration with damping {damping}, stiffness {stiffness}, {from} to {to}, velocity {velocity} ({actual * 1000:F0}/{expected} ms)");
        }
    }

    private static void CheckThemeNesting(UiContext context, Action<bool, string> check)
    {
        var primary = new UiColor(40, 80, 128);
        var alternate = new UiColor(33, 92, 72);
        var baseline = Material3Theme.LightColors.Primary;
        var partialRoles = new StyleProbe();
        var cases = new List<(string Name, StyleProbe Probe, UiColor Primary, float Radius, float BodySize, bool Motion)>();
        UiWidget Probe(string name, UiColor color, float radius, float bodySize, bool motion)
        {
            var probe = new StyleProbe();
            cases.Add((name, probe, color, radius, bodySize, motion));
            return probe;
        }

        using var scope = Material.MaterialTheme(Dux.Column(new UiFlexOptions(Spacing: 0),
            Probe("root", primary, 24, 28, false),
            Material.MaterialTheme(Dux.Column(new UiFlexOptions(Spacing: 0),
                Probe("standard-inherits", primary, 24, 28, false),
                Material.MaterialTheme(partialRoles, new(Shapes: new(Small: new(19)),
                    Typography: [new(Material3TextStyle.BodyLarge, new(FontSize: 30)),
                        new(Material3TextStyle.LabelLarge, new(LineHeight: 31))])),
                Material.MaterialTheme(Probe("standard-color", alternate, 24, 28, false),
                    new(Colors: Material3Theme.LightColors with { Primary = alternate })),
                Material.MaterialExpressiveTheme(Dux.Column(new UiFlexOptions(Spacing: 0),
                    Probe("first-expressive", baseline, 12, 16, true),
                    Material.MaterialTheme(Dux.Column(new UiFlexOptions(Spacing: 0),
                        Probe("standard-in-expressive", baseline, 5, 16, true),
                        Material.MaterialExpressiveTheme(Probe("expressive-in-standard", baseline, 5, 16, true)),
                        Material.MaterialTheme(Probe("standard-motion", baseline, 5, 16, false),
                            new(MotionPreset: Material3MotionPreset.Standard))),
                        new(Shapes: new(Medium: new(5)))),
                    Probe("expressive-restored", baseline, 12, 16, true))))),
            Probe("root-restored", primary, 24, 28, false)),
            new(Colors: Material3Theme.LightColors with { Primary = primary }, Shapes: new(Medium: new(24)),
                Typography: [new(Material3TextStyle.BodyLarge, new(FontSize: 28, LineHeight: 36)),
                    new(Material3TextStyle.TitleSmall, new(LineHeight: 30))]));

        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        context.NewFrame(new(1f / 60, new(640, 480), new(1, 1)), idle, new(0, 0, 640, 480), UiTextSettings.Default);
        context.Render(new Screen(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 8);
            scope.Render(ui);
        }));
        using var data = context.GetDrawData();
        check(partialRoles.MediumRadius == 24 && partialRoles.SmallRadius == 19 &&
            partialRoles.Painted is { FontSize: 30, LineHeight: 36 } && partialRoles.Measured == partialRoles.Painted
            && partialRoles.TitleSmallHeight == 30,
            "A nested Material theme retains unlisted corner and text roles and merges an individual role's fields");
        foreach (var (name, probe, color, radius, bodySize, motion) in cases)
        {
            check(probe.Primary == color && probe.MediumRadius == radius && probe.Painted.FontSize == bodySize
                && probe.Measured == probe.Painted && probe.ExpressiveMotion == motion && probe.BodySize == bodySize
                && probe.ExtraSmallRadius == 4 && probe.ExtraExtraLargeRadius == 48,
                $"Android Material 1.5.0 theme scope: {name} ({probe.Primary.Rgba:X8}, {probe.MediumRadius}, {probe.Painted.FontSize}, {probe.ExpressiveMotion})");
        }

        const int width = 360;
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, 192));
        using var access = new UiAccessibilityTree();
        fixture.Context.SetDesign(Material3Theme.Light);
        fixture.Context.SetAccessibilityTree(access);
        var face = new UiColor(43, 87, 132);
        UiWidget Card(string name, Material3SurfaceCorners? corners = null)
            => Material.Card(Dux.SizedBox(Material.Text(name, Material3TextStyle.BodyLarge), width: 84, height: 66),
                name, () => { }, new(Colors: new(Container: face), Corners: corners) { Padding = new(12) });
        using var row = Dux.Row(new UiFlexOptions(Spacing: 4),
            Material.MaterialTheme(Dux.Row(new UiFlexOptions(Spacing: 4), Card("Scoped card"), Card("Explicit card", new())),
                new(Shapes: new(Medium: new(24, CutCorners: true)),
                    Typography: [new(Material3TextStyle.BodyLarge, new(FontSize: 26, LineHeight: 32))])),
            Card("Sibling card"));
        using var themedText = Material.MaterialTheme(Material.Text("Text metrics", Material3TextStyle.BodyLarge),
            new(Typography: [new(Material3TextStyle.BodyLarge, new(FontSize: 26, LineHeight: 32))]));
        using var siblingText = Material.Text("Text metrics", Material3TextStyle.BodyLarge);
        UiVector2 themedSize = default, siblingSize = default;
        var pixels = fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 6);
            var control = new UiControlContext(ui);
            var constraints = new UiBoxConstraints(0, 260, 0, float.PositiveInfinity);
            themedSize = control.MeasureConstrained(themedText, constraints);
            siblingSize = control.MeasureConstrained(siblingText, constraints);
            row.Render(ui);
        }, idle);
        UiRect Bounds(string name, UiAccessibilityRole role) => access.CaptureSnapshot().Elements
            .Single(element => element.Node.Name == name && element.Node.Role == role).Node.Bounds;
        uint Corner(string name)
        {
            var bounds = Bounds(name, UiAccessibilityRole.Button);
            var index = 4 * (((int)bounds.Y + 6) * width + (int)bounds.X + 6);
            return System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(pixels.AsSpan(index, 4));
        }
        var themedCorner = Corner("Scoped card");
        var explicitCorner = Corner("Explicit card");
        var siblingCorner = Corner("Sibling card");
        check(themedCorner != face.Rgba && explicitCorner == face.Rgba && siblingCorner == face.Rgba,
            $"A themed card clips its cut corners while an explicit shape and the sibling keep their geometry ({themedCorner:X8}/{explicitCorner:X8}/{siblingCorner:X8})");
        check(siblingSize.Y > 0 && themedSize.Y >= siblingSize.Y + 6 && themedSize.X > siblingSize.X,
            $"An explicit BodyLarge text widget measures its scoped metrics and restores the sibling role ({themedSize}/{siblingSize})");
    }

    private static void CheckLetterSpacing(UiContext context, Action<bool, string> check)
    {
        const string text = "AV AV AV AV AV";
        using var trackedText = Material.Text(text, Material3TextStyle.BodyLarge);
        using var untrackedText = Material.ProvideTextStyle(Material.Text(text), new UiTextDefaults(16, 24));
        using var inheritedText = Material.ProvideTextStyle(Material.Text(text), Material3TextStyle.BodyLarge);
        using var combining = Material.Text("e\u0301e\u0301e\u0301e\u0301", Material3TextStyle.BodyLarge);
        using var hangul = Material.Text("최근활동기록", Material3TextStyle.BodyLarge);
        using var hardBreaks = Material.Text("\ne\u0301\n", Material3TextStyle.BodyLarge);
        context.NewFrame(new(1f / 60, new(640, 480), new(1, 1)),
            new(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default),
            new(0, 0, 640, 480), UiTextSettings.Default);
        context.Render(new Screen(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 8);
            var measure = new UiControlContext(ui);
            UiVector2 Measure(UiWidget item, float width = float.PositiveInfinity) =>
                measure.MeasureConstrained(item, new(0, width, 0, float.PositiveInfinity));
            var zero = Measure(untrackedText);
            var tracked = Measure(trackedText);
            check(tracked.X > zero.X && tracked == Measure(inheritedText) && zero == Measure(untrackedText),
                "The BodyLarge tracking token is shared by explicit and inherited styles and cached independently of zero");
            var threshold = (zero.X + tracked.X) * .5f;
            check(Measure(untrackedText, threshold).Y == zero.Y && Measure(trackedText, threshold).Y == tracked.Y * 2,
                "The same width wraps tracked Material text earlier by using native whole-line advance");
            var clusterWidth = Measure(combining).X / 4 * 1.25f;
            check(Measure(combining, clusterWidth).Y == 4 * tracked.Y,
                "Wrapped tracked text keeps a combining mark attached to its base on every line");
            check(Measure(hangul, Measure(hangul).X / 2).Y > tracked.Y,
                "Tracked Hangul wraps within a narrow column without depending on ASCII spaces");
            check(Measure(hardBreaks, 40).Y == 3 * tracked.Y,
                "Tracked wrapping preserves leading and trailing hard empty lines");
        }));
        using var data = context.GetDrawData();
    }

    private static void CheckScopedSurfaceShapes(Action<bool, string> check)
    {
        const int width = 480;
        const int height = 300;
        var fill = new UiColor(23, 110, 145);
        var background = new UiColor(240, 237, 240);
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        var shapes = new Material3ThemeShapes(
            ExtraSmall: new(Corners: new(TopStart: new(20), TopEnd: new(8), BottomEnd: new(16), BottomStart: new(12)), CutCorners: true),
            Large: new(Corners: new(TopStart: new(7), TopEnd: new(30), BottomEnd: new(20), BottomStart: new(9)), CutCorners: true),
            ExtraLarge: new(Corners: new(TopStart: new(36), TopEnd: new(12), BottomEnd: new(20), BottomStart: new(9)), CutCorners: true));
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, height));
        fixture.Context.SetDesign(Material3Theme.Light);
        foreach (var kind in new[] { "snackbar", "date", "time", "vibrant", "drawer", "search" })
        foreach (var expressive in new[] { false, true })
        foreach (var rightToLeft in new[] { false, true })
        foreach (var explicitOutline in new[] { false, true })
        {
            var open = new UiState<bool>(true);
            var explicitCorners = explicitOutline ? new Material3SurfaceCorners() : null;
            var surface = kind switch
            {
                "search" => Gapped(),
                "snackbar" => Material.Snackbar(new Material3SnackbarOptions(ContainerColor: fill, Corners: explicitCorners), "Saved"),
                "date" => Material.DatePickerDialog("Date", open.Binding, Dux.SizedBox(width: 150, height: 80),
                    Material.TextButton("OK", static () => { }),
                    options: new(Width: 230, MotionEnabled: false, ContainerColor: fill) { Corners = explicitCorners }),
                "time" => Material.TimePickerDialog("Time", open.Binding, Dux.SizedBox(width: 150, height: 80),
                    Material.TextButton("OK", static () => { }),
                    options: new(MaxWidth: 230, MotionEnabled: false, ContainerColor: fill) { Corners = explicitCorners }),
                "vibrant" => Material.VibrantTimePickerDialog("Time", open.Binding, Dux.SizedBox(width: 150, height: 80),
                    Material.TextButton("OK", static () => { }),
                    options: new(MaxWidth: 230, MotionEnabled: false, ContainerColor: fill) { Corners = explicitCorners }),
                _ => Material.ModalNavigationDrawer("Drawer", open.Binding, Material.Text("Navigation"), Dux.SizedBox(),
                    width: 180, options: new(Surface: new(ContainerColor: fill, Corners: explicitCorners)))
            };
            UiWidget Gapped()
            {
                var state = new Material3SearchBarState(Material3SearchBarValue.Expanded);
                return Dux.Column(new UiFlexOptions(),
                    Dux.SizedBox(Material.SearchBar(state, Dux.SizedBox(height: 56)), width: 220),
                    Material.ExpandedDockedSearchBarWithGap("Search", Dux.SizedBox(width: 220, height: 56), state,
                        new Material3SearchSurfaceOptions(ContainerColor: fill, ResultsContainerColor: background,
                            ScrimColor: new UiColor(0u)) { Shape = explicitOutline ? new(CornerRadius: 0) : null },
                        Dux.SizedBox(height: 40), reducedMotion: true));
            }
            var inner = Material.MaterialTheme(surface);
            using var root = expressive
                ? Material.MaterialExpressiveTheme(inner, new Material3ExpressiveOptions { Shapes = shapes })
                : Material.MaterialTheme(inner, new(Shapes: shapes));
            var pixels = fixture.Capture(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 8);
                ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, height), background, ui.WhiteTextureId);
                using var direction = ui.BeginFluentProvider(null, direction: rightToLeft
                    ? UiFlowDirection.RightToLeft : UiFlowDirection.LeftToRight);
                root.Render(ui);
            }, idle, prefersReducedMotion: true);
            bool Painted(int x, int y) => x >= 0 && x < width && y >= 0 && y < height &&
                System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(pixels.AsSpan(4 * (y * width + x), 4)) == fill.Rgba;
            var left = width;
            var right = -1;
            var top = height;
            for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
            {
                if (!Painted(x, y))
                    continue;
                left = Math.Min(left, x);
                right = Math.Max(right, x);
                top = Math.Min(top, y);
            }
            var start = Painted(rightToLeft ? right - 9 : left + 9, top + 6);
            var end = Painted(rightToLeft ? left + 9 : right - 9, top + 6);
            var expectStart = explicitOutline || kind == "drawer";
            var expectEnd = explicitOutline || kind != "drawer";
            check(right - left >= 100 && start == expectStart && end == expectEnd,
                $"Scoped container corners ({kind}, expressive={expressive}, RTL={rightToLeft}, explicit={explicitOutline}): " +
                $"{start}/{end} at {left},{top}–{right}");
        }
    }

    private sealed class StyleProbe : UiControlWidget
    {
        internal UiTextDefaults Measured { get; private set; }
        internal UiTextDefaults Painted { get; private set; }
        internal UiFluentColorScheme Scheme { get; private set; }
        internal UiColor Foreground { get; private set; }
        internal UiColor Primary { get; private set; }
        internal float MediumRadius { get; private set; }
        internal float SmallRadius { get; private set; }
        internal float ExtraSmallRadius { get; private set; }
        internal float ExtraExtraLargeRadius { get; private set; }
        internal float? BodySize { get; private set; }
        internal float? TitleSmallHeight { get; private set; }
        internal bool ExpressiveMotion { get; private set; }
        internal Material3MotionScheme? MotionScheme { get; private set; }
        internal UiTextDefaults EmphasizedDisplay { get; private set; }

        protected override UiVector2 MeasureContent(UiControlContext context)
        {
            Measured = context.TextDefaults;
            return context.LayoutConstraints.Constrain(new(20, 10));
        }

        protected override void RenderControl(UiImmediateContext ui)
        {
            var context = new UiControlContext(ui);
            Painted = context.TextDefaults;
            Scheme = context.Theme.FluentColorScheme;
            Foreground = context.Theme.Text;
            Primary = Material3Theme.Colors(context.Theme).Primary;
            var shapeScheme = Material3Theme.ShapeScheme(context.Theme);
            MediumRadius = shapeScheme.Medium!.Resolve(new(240, 96), false).TopLeft;
            SmallRadius = shapeScheme.Small!.Radius;
            ExtraSmallRadius = shapeScheme.ExtraSmall!.Radius;
            ExtraExtraLargeRadius = shapeScheme.ExtraExtraLarge!.Radius;
            BodySize = Material3Typography.GetStyle(context.Theme, Material3TextStyle.BodyLarge).FontSize;
            TitleSmallHeight = Material3Typography.GetStyle(context.Theme, Material3TextStyle.TitleSmall).LineHeight;
            ExpressiveMotion = Material3Theme.UsesExpressiveMotion(context.Theme);
            MotionScheme = Material3Theme.MotionScheme(context.Theme);
            EmphasizedDisplay = Material3Typography.GetStyle(context.Theme, Material3TextStyle.DisplayLargeEmphasized);
            var size = MeasureContent(context);
            var origin = ui.AllocateLayoutBox(size);
            ui.FinishLayoutBox(origin, size);
        }
    }

    private sealed class Screen(Action<UiImmediateContext> render) : UiScreen
    {
        public override void Render(UiImmediateContext ui) => render(ui);
    }
}

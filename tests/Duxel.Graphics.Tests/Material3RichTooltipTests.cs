using System.Buffers.Binary;
using Duxel.Core;
using Duxel.Material3;

internal static class Material3RichTooltipTests
{
    internal static void Run(Action<bool, string> check)
    {
        const int width = 520;
        const int height = 280;
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Light);
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);

        byte[] Frame(UiWidget widget, UiInputState? input = null, float dt = 1f / 60, bool screenReaderEnabled = false) => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 16);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, height), ui.GetStyle().WindowBg, ui.WhiteTextureId);
            widget.Render(ui);
        }, input ?? idle, prefersReducedMotion: true, deltaTime: dt, screenReaderEnabled: screenReaderEnabled);
        UiAccessibilityNode? Find(string name) => tree.CaptureSnapshot().Elements.Where(item => item.Node.Name == name)
            .Select(item => (UiAccessibilityNode?)item.Node).FirstOrDefault();
        static UiVector2 Center(UiRect rect) => new(rect.X + rect.Width / 2, rect.Y + rect.Height / 2);
        static UiColor Pixel(byte[] frame, int x, int y) => new(BinaryPrimitives.ReadUInt32LittleEndian(frame.AsSpan((y * width + x) * 4, 4)));
        UiInputState Key(UiKey key) => idle with { KeyEvents = [new(key, true, default)] };

        var state = new Material3TooltipState();
        var anchorClicks = 0;
        var actionClicks = 0;
        var background = new UiColor(35, 56, 94);
        using var tooltip = Material.RichTooltip(Material.OutlinedButton("Actual trigger", () => anchorClicks++),
            Material.Text("Tooltip information", Material3TextStyle.BodyMedium), "Popup help", state,
            title: Material.Text("Details", Material3TextStyle.TitleSmall),
            action: Material.TextButton("Embedded action", () => { actionClicks++; state.Dismiss(); }),
            options: new Material3RichTooltipOptions(Position: UiPopupPosition.Below, WithCaret: true, Persistent: true,
                HoverDelaySeconds: .15f, ContainerColor: background));
        _ = Frame(tooltip);
        var anchor = Find("Actual trigger")?.Bounds ?? default;
        var pointer = Center(anchor);
        _ = Frame(tooltip, idle with { MousePosition = pointer });
        _ = Frame(tooltip, idle with { MousePosition = pointer }, .10f);
        check(!state.IsVisible && Find("Popup help") is null, "The rich tooltip waits for its configured hover delay");
        var shown = Frame(tooltip, idle with { MousePosition = pointer }, .07f);
        var surface = Find("Popup help");
        var popup = surface?.Bounds ?? default;
        check(state.IsVisible && surface is { Role: UiAccessibilityRole.Tooltip, Modal: false } &&
            popup.Y > anchor.Y + anchor.Height && popup.Width < 320 &&
            Pixel(shown, (int)pointer.X, (int)popup.Y - 3) == background && Pixel(shown, (int)Center(popup).X, (int)popup.Y + 7) == background,
            $"Tooltip content takes its natural width below the real anchor and paints its caret ({anchor}, {popup})");
        _ = Frame(tooltip, idle with { MousePosition = new(480, 245) }, .8f);
        check(state.IsVisible, "A persistent tooltip remains open after the pointer leaves both regions");
        _ = Frame(tooltip, idle with { MousePosition = pointer, LeftMousePressed = true, LeftMouseDown = true });
        _ = Frame(tooltip, idle with { MousePosition = pointer, LeftMouseReleased = true });
        check(anchorClicks == 1 && !state.IsVisible, "The real trigger keeps its own click handler and dismisses the tooltip");
        state.Show();
        _ = Frame(tooltip);
        var action = Center(Find("Embedded action")?.Bounds ?? default);
        _ = Frame(tooltip, idle with { MousePosition = action, LeftMousePressed = true, LeftMouseDown = true });
        _ = Frame(tooltip, idle with { MousePosition = action, LeftMouseReleased = true });
        _ = Frame(tooltip);
        check(actionClicks == 1 && !state.IsVisible && Find("Popup help") is null,
            "The tooltip renders an interactive child and the child's dismissal closes the popup");

        var keyboardState = new Material3TooltipState();
        using var keyboard = Dux.Column(new UiFlexOptions(Spacing: 8),
            Material.RichTooltip(Material.OutlinedButton("Keyboard trigger", () => { }),
                Material.Text("Help body", Material3TextStyle.BodyMedium), "Keyboard help", keyboardState,
                action: Material.TextButton("Keyboard action", () => { })),
            Material.Button("After tooltip", () => { }));
        _ = Frame(keyboard);
        _ = Frame(keyboard, Key(UiKey.Tab));
        _ = Frame(keyboard);
        check(keyboardState.IsVisible && Find("Keyboard trigger")?.Focused == true && Find("Keyboard help")?.Modal == false,
            "Keyboard focus opens the rich tooltip without taking focus from its anchor");
        _ = Frame(keyboard, idle with { KeyEvents = [new(UiKey.Tab, true, default), new(UiKey.Tab, true, default)] });
        _ = Frame(keyboard);
        check(Find("Keyboard action")?.Focused == true && keyboardState.IsVisible && Find("Keyboard help")?.Modal == true,
            "Tab enters the tooltip's action and a second Tab in the same input frame stays inside");
        _ = Frame(keyboard, idle with { KeyEvents = [new(UiKey.Tab, true, KeyModifiers.Shift)] });
        check(Find("Keyboard action")?.Focused == true && Find("After tooltip")?.Focused == false,
            "Reverse Tab stays in the automatically activated actionable tooltip");
        _ = Frame(keyboard, Key(UiKey.Escape));
        _ = Frame(keyboard);
        check(!keyboardState.IsVisible && Find("Keyboard action") is null && Find("Keyboard trigger")?.Focused == true,
            "Escape dismisses a focused tooltip and returns focus to the real trigger");

        var timedState = new Material3TooltipState();
        using var timed = Material.RichTooltip(Material.Button("Manual trigger", () => { }),
            Material.Text("Timed content", Material3TextStyle.BodyMedium), "Timed help", timedState,
            options: new Material3RichTooltipOptions(EnableUserInput: false));
        _ = Frame(timed);
        var timedPointer = Center(Find("Manual trigger")?.Bounds ?? default);
        _ = Frame(timed, idle with { MousePosition = timedPointer }, .4f);
        check(!timedState.IsVisible, "Disabling user input leaves the anchor interactive but disables hover opening");
        timedState.Show();
        _ = Frame(timed);
        _ = Frame(timed, dt: 1.45f);
        check(timedState.IsVisible && Find("Timed help") is not null, "A programmatically shown tooltip remains visible for its 1.5-second interval");
        _ = Frame(timed, dt: .10f);
        check(!timedState.IsVisible && Find("Timed help") is null, "A nonpersistent programmed tooltip dismisses at its deadline");

        foreach (var rich in new[] { false, true })
        {
            var modal = new Material3TooltipState();
            var requests = 0;
            var behindClicks = 0;
            var actionInvocations = 0;
            var accept = false;
            void Dismiss()
            {
                requests++;
                if (accept)
                    modal.Dismiss();
            }
            var target = Material.Button("Focusable anchor", () => behindClicks++);
            var text = Material.Text("Focusable body");
            var view = rich
                ? Material.RichTooltip(target, text, "Focusable help", modal,
                    action: Material.TextButton("Focusable action", () => actionInvocations++),
                    options: new(Persistent: true, EnableUserInput: false)
                    { Focusable = true, OnDismissRequest = Dismiss, AnchorPosition = Material3TooltipAnchorPosition.End })
                : Material.PlainTooltip(target, text, "Focusable help", modal,
                    options: new(Persistent: true, EnableUserInput: false)
                    { Focusable = true, OnDismissRequest = Dismiss, AnchorPosition = Material3TooltipAnchorPosition.End });
            using var scope = Dux.Column(new UiFlexOptions(Spacing: 12),
                Material.Button("Button behind tooltip", () => behindClicks++), view);
            var focusName = rich ? "Focusable action" : "Focusable help";
            var openings = 0;
            void CountOpen(UiAccessibilityEvent value)
            {
                if (value.Kind == UiAccessibilityEventKind.TooltipOpened && value.Element.Node.Name == "Focusable help")
                    openings++;
            }
            tree.AutomationEvent += CountOpen;
            _ = Frame(scope);
            modal.Show();
            _ = Frame(scope);
            _ = Frame(scope);
            check(Find("Focusable help") is { Role: UiAccessibilityRole.Tooltip, Modal: true } &&
                Find(focusName)?.Focused == true && openings == 1,
                $"A focusable tooltip preserves its role, publishes one opening, and focuses its first target (rich={rich})");
            _ = Frame(scope, Key(UiKey.Tab));
            _ = Frame(scope, idle with { KeyEvents = [new(UiKey.Tab, true, KeyModifiers.Shift)] });
            check(Find(focusName)?.Focused == true && openings == 1 && modal.IsVisible,
                $"Tab and Shift+Tab stay inside the focusable tooltip without publishing another opening (rich={rich})");

            if (rich)
            {
                _ = Frame(scope, Key(UiKey.Enter));
                var actionPoint = Center(Find(focusName)?.Bounds ?? default);
                _ = Frame(scope, idle with { MousePosition = actionPoint, LeftMouseDown = true, LeftMousePressed = true });
                _ = Frame(scope, idle with { MousePosition = actionPoint, LeftMouseReleased = true });
                check(actionInvocations == 2 && modal.IsVisible && Find(focusName)?.Focused == true,
                    $"The focusable tooltip accepts keyboard and mouse input inside its action (invocations={actionInvocations})");
            }

            var underneath = Center(Find("Button behind tooltip")?.Bounds ?? default);
            var onBackground = idle with { MousePosition = underneath, IsTouchContact = true };
            void TapBackground()
            {
                _ = Frame(scope, onBackground with { LeftMouseDown = true, LeftMousePressed = true });
                _ = Frame(scope, onBackground with { LeftMouseReleased = true });
            }
            TapBackground();
            check(behindClicks == 0 && requests == 1 && modal.IsVisible && Find(focusName)?.Focused == true,
                $"Declining outside touch keeps the focusable tooltip open and consumes the touch (rich={rich})");

            accept = true;
            _ = Frame(scope, Key(UiKey.Escape));
            _ = Frame(scope);
            check(!modal.IsVisible && requests == 2 && Find("Focusable help") is null && Find("Focusable anchor")?.Focused == true,
                $"Escape closes the focusable tooltip and restores its anchor focus (rich={rich})");

            modal.Show();
            _ = Frame(scope);
            TapBackground();
            check(behindClicks == 0 && requests == 3 && !modal.IsVisible && openings == 2,
                $"Accepted outside touch dismisses without activating the underlying button (rich={rich})");
            TapBackground();
            check(behindClicks == 1 && requests == 3 && Find("Focusable help") is null,
                $"The next touch reaches the underlying button after dismissal (rich={rich})");
            tree.AutomationEvent -= CountOpen;
        }

        var hoverState = new Material3TooltipState();
        var hoverRequests = 0;
        using var hoverTooltip = Material.PlainTooltip(Material.Button("Hover anchor", () => { }), Material.Text("Hover help"),
            "Focusable hover tooltip", hoverState, options: new Material3PlainTooltipOptions(Persistent: true)
            {
                Focusable = true,
                OnDismissRequest = () =>
                {
                    hoverRequests++;
                    hoverState.Dismiss();
                },
            });
        _ = Frame(hoverTooltip);
        var overAnchor = idle with { MousePosition = Center(Find("Hover anchor")?.Bounds ?? default) };
        _ = Frame(hoverTooltip, overAnchor);
        _ = Frame(hoverTooltip, overAnchor with { LeftMouseDown = true, LeftMousePressed = true });
        _ = Frame(hoverTooltip, overAnchor with { LeftMouseReleased = true });
        _ = Frame(hoverTooltip, overAnchor, dt: .4f);
        check(hoverRequests == 1 && !hoverState.IsVisible && Find("Focusable hover tooltip") is null,
            $"A focusable tooltip stays closed after an anchor press until the pointer leaves (requests={hoverRequests}, open={hoverState.IsVisible})");
        _ = Frame(hoverTooltip);
        _ = Frame(hoverTooltip, overAnchor);
        check(hoverState.IsVisible && Find("Focusable hover tooltip") is not null,
            "A fresh pointer entry opens the focusable tooltip again");
        hoverState.Dismiss();
        _ = Frame(hoverTooltip);

        foreach (var hasAction in new[] { false, true })
        {
            var name = hasAction ? "Accessible anchor with action" : "Accessible anchor without action";
            var autoState = new Material3TooltipState();
            using var autoTooltip = Material.PlainTooltip(Material.Button(name, () => { }),
                Material.TextButton("Embedded accessible action", () => { }), "Accessible tooltip", autoState,
                options: new Material3PlainTooltipOptions(Persistent: true) { HasAction = hasAction });
            _ = Frame(autoTooltip);
            var anchorElement = tree.CaptureSnapshot().Elements.Single(item => item.Node.Name == name);
            var request = tree.RequestAction(anchorElement.Node.Id, anchorElement.RuntimeId, UiAccessibilityAction.Focus, wait: false);
            _ = Frame(autoTooltip);
            _ = Frame(autoTooltip);
            var modal = Find("Accessible tooltip")?.Modal;
            var anchorFocused = Find(name)?.Focused;
            var actionFocused = Find("Embedded accessible action")?.Focused;
            check(autoState.IsVisible && modal == hasAction && anchorFocused == !hasAction && actionFocused == hasAction,
                $"An accessibility focus request transfers only when the tooltip declares an action " +
                $"(declared={hasAction}, request={request}, open={autoState.IsVisible}, modal={modal}, anchor={anchorFocused}, action={actionFocused})");
            autoState.Dismiss();
            _ = Frame(autoTooltip);
        }

        var screenReaderState = new Material3TooltipState();
        using var screenReaderTooltip = Material.RichTooltip(Material.Button("Screen reader anchor", () => { }),
            Material.Text("Screen reader content"), "Screen reader tooltip", screenReaderState,
            action: Material.TextButton("Screen reader action", () => { }),
            options: new Material3RichTooltipOptions(Persistent: true));
        var screenReaderOpenEvents = 0;
        void CountScreenReaderTooltip(UiAccessibilityEvent value)
        {
            if (value.Kind == UiAccessibilityEventKind.TooltipOpened && value.Element.Node.Name == "Screen reader tooltip")
                screenReaderOpenEvents++;
        }
        tree.AutomationEvent += CountScreenReaderTooltip;
        screenReaderState.Show();
        _ = Frame(screenReaderTooltip);
        check(Find("Screen reader tooltip") is { Role: UiAccessibilityRole.Tooltip, Modal: false } &&
            Find("Screen reader action")?.Focused == false && screenReaderOpenEvents == 1,
            "An actionable tooltip opened without a screen reader stays passive");
        _ = Frame(screenReaderTooltip, screenReaderEnabled: true);
        check(Find("Screen reader tooltip") is { Role: UiAccessibilityRole.Tooltip, Modal: true } &&
            Find("Screen reader action")?.Focused == true && screenReaderOpenEvents == 1,
            "Enabling a screen reader gives the open tooltip focus without opening it twice");
        _ = Frame(screenReaderTooltip);
        check(Find("Screen reader tooltip")?.Modal == true && Find("Screen reader action")?.Focused == true,
            "Turning off the screen reader preserves focus until the current tooltip is dismissed");
        screenReaderState.Dismiss();
        _ = Frame(screenReaderTooltip);
        screenReaderState.Show();
        _ = Frame(screenReaderTooltip);
        check(Find("Screen reader tooltip")?.Modal == false && Find("Screen reader action")?.Focused == false,
            "Screen reader automatic focus resets when the tooltip closes");
        screenReaderState.Dismiss();
        _ = Frame(screenReaderTooltip);
        screenReaderState.Show();
        _ = Frame(screenReaderTooltip, screenReaderEnabled: true);
        check(Find("Screen reader tooltip")?.Modal == true && Find("Screen reader action")?.Focused == true,
            "An actionable tooltip takes focus when it opens with a screen reader already enabled");
        screenReaderState.Dismiss();
        _ = Frame(screenReaderTooltip);
        tree.AutomationEvent -= CountScreenReaderTooltip;

        var textOnly = new Material3TooltipState();
        using var plainTextTooltip = Material.PlainTooltip(Material.Button("Plain anchor", () => { }),
            Material.Text("Plain tooltip content"), "Plain screen reader tooltip", textOnly,
            options: new Material3PlainTooltipOptions(Persistent: true));
        textOnly.Show();
        _ = Frame(plainTextTooltip, screenReaderEnabled: true);
        check(Find("Plain screen reader tooltip") is { Role: UiAccessibilityRole.Tooltip, Modal: false, Focused: false },
            "A tooltip without an action stays passive while a screen reader is enabled");

        var titleInk = new UiColor(39, 128, 204);
        var bodyInk = new UiColor(197, 64, 173);
        var actionInk = new UiColor(36, 157, 109);
        foreach (var (hasTitle, hasAction) in new[] { (false, false), (true, false), (false, true), (true, true) })
        {
            const string popupName = "Rich layout anatomy";
            var layoutState = new Material3TooltipState();
            var titleSlot = hasTitle ? new SlotProbe(76, 20, new(12, 12)) : null;
            var bodySlot = new SlotProbe(100, 38, new(10, 29));
            var actionSlot = hasAction ? new SlotProbe(48, 20) : null;
            using var tip = Material.RichTooltip(Material.Button("Layout anchor", () => { }), bodySlot, popupName, layoutState,
                titleSlot, actionSlot, new(Position: UiPopupPosition.Below, ContentColor: bodyInk, TitleContentColor: titleInk,
                    ActionContentColor: actionInk));
            layoutState.Show();
            var image = Frame(tip);
            var bounds = Find(popupName)?.Bounds ?? default;
            var simple = !hasTitle && !hasAction;
            var bodySection = hasTitle ? 36 : 0;
            var completeBody = bodySection + (simple ? 46 : 68);
            check(bounds.Width == 132 && bounds.Height == completeBody + (hasAction ? 36 : 0)
                && bodySlot.Bounds.X == bounds.X + 16 && bodySlot.Bounds.Y == bounds.Y + bodySection + (simple ? 4 : 14)
                && (titleSlot is null || titleSlot.Bounds.Y + 12 == bounds.Y + 28)
                && (actionSlot is null || actionSlot.Bounds.Y == bounds.Y + completeBody),
                $"Rich tooltip follows the Android first-baseline offsets and action footprint (title={hasTitle}, action={hasAction}, bounds={bounds})");
            bool SlotStyle(SlotProbe slot, int fontSize, int lineHeight, UiTextWeight weight, UiColor ink)
            {
                var center = Center(slot.Bounds);
                return slot.Defaults is { } defaults && defaults.FontSize == fontSize && defaults.LineHeight == lineHeight
                    && defaults.Weight == weight && defaults.Color == ink && Pixel(image, (int)center.X, (int)center.Y) == ink;
            }
            check(SlotStyle(bodySlot, 14, 20, UiTextWeight.Regular, bodyInk)
                && (titleSlot is null || SlotStyle(titleSlot, 14, 20, UiTextWeight.Medium, titleInk))
                && (actionSlot is null || SlotStyle(actionSlot, 14, 20, UiTextWeight.Medium, actionInk)),
                $"Rich tooltip passes each slot its Material type style and resolved foreground (title={hasTitle}, action={hasAction})");
        }

        var plainLayout = new Material3TooltipState();
        var plainSlot = new SlotProbe(12, 8);
        using var compact = Material.PlainTooltip(Material.Button("Compact anchor", () => { }), plainSlot, "Compact tooltip",
            plainLayout, new(Position: UiPopupPosition.Below, ContentColor: bodyInk));
        plainLayout.Show();
        var compactImage = Frame(compact);
        var compactBounds = Find("Compact tooltip")?.Bounds ?? default;
        var plainCenter = Center(plainSlot.Bounds);
        check(compactBounds is { Width: 40, Height: 24 } && plainSlot.Bounds.X == compactBounds.X + 8
            && plainSlot.Bounds.Y == compactBounds.Y + 4 && plainSlot.Defaults is { FontSize: 12, LineHeight: 16, Color: { } plainColor }
            && plainColor == bodyInk && Pixel(compactImage, (int)plainCenter.X, (int)plainCenter.Y) == bodyInk,
            "Plain tooltip keeps its Android minimum bounds, padding, BodySmall style and resolved foreground");
    }

    private sealed class SlotProbe(float width, float height, UiTextBaselines baselines = default) : UiControlWidget
    {
        internal UiRect Bounds { get; private set; }
        internal UiTextDefaults Defaults { get; private set; }

        protected override UiVector2 MeasureContent(UiControlContext context)
        {
            context.SetMeasuredTextBaselines(baselines);
            return context.LayoutConstraints.Constrain(new(width, height));
        }

        protected override void RenderControl(UiImmediateContext ui)
        {
            var context = new UiControlContext(ui);
            Defaults = context.TextDefaults;
            var size = MeasureContent(context);
            var origin = ui.AllocateLayoutBox(size);
            Bounds = new(origin.X, origin.Y, size.X, size.Y);
            context.Frame(Bounds, ui.GetStyle().Text, default, 0, 0);
            ui.FinishLayoutBox(origin, size);
        }
    }
}

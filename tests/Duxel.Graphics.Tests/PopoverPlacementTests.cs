using Duxel.Core;
using Duxel.Gallery;

internal static class PopoverPlacementTests
{
    internal static void Run(Action<bool, string> check)
    {
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        ControlFontFixture.Configure(context);
        var fonts = GalleryText.ConfigureFonts(new());
        context.SetDirectTextSecondaryFontPath(fonts.DirectTextSecondaryFontPath);
        context.SetTypographyFonts(fonts.Typography);
        context.SetDesign(UiCompiledDesign.Windows11Dark);
        using var tree = new UiAccessibilityTree();
        context.SetAccessibilityTree(tree);
        using var guide = Fluent.TeachingPopover("갤러리 둘러보기", new UiTeachingStep[]
        {
            new("컨트롤 찾기", "왼쪽 검색창에 구성 요소 이름을 입력하세요."),
            new("예제 실행하기", "값을 바꾸고 예제 코드가 어떻게 달라지는지 확인하세요.")
        }, new("닫기", "돌아가기", "다음 단계", "완료", new(Width: 328, WithArrow: true, MotionEnabled: false)));
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        var anchor = new UiVector2(130, 154);
        var window = new UiVector2(640, 900);
        var workArea = new UiRect(-500, -400, 1800, 1400);
        var supported = true;
        var scale = 1.14f;
        var screen = new Screen(ui =>
        {
            ui.SetViewportTopInset(ObserverScreen.TitleBarHeight);
            ui.EnableRootViewportContentLayout(contentPadding: 0);
            ui.SetCursorScreenPos(anchor);
            guide.Render(ui);
        });
        UiOwnedMenuPopup[] Frame(UiInputState? input = null, float elapsed = 1f / 60)
        {
            context.NewFrame(new(elapsed, window, new(1, 1))
            {
                PopupWorkArea = workArea, SupportsOwnedMenuPopups = supported, SupportsOwnedMenuPopupMotion = supported
            }, input ?? idle, new(0, 0, window.X, window.Y), UiTextSettings.Default with { Scale = scale });
            context.Render(screen);
            using var draw = context.GetDrawData();
            return draw.OwnedMenuPopups;
        }
        UiAccessibilityNode Find(string label, UiAccessibilityRole role = UiAccessibilityRole.Button) =>
            tree.CaptureSnapshot().Elements.Single(e => e.Node.Name == label && e.Node.Role == role).Node;
        UiRect Panel() => Find("갤러리 둘러보기", UiAccessibilityRole.Group).Bounds;
        bool Scrolls() => tree.CaptureSnapshot().Elements.Any(e => e.Node.Scroll is { VerticallyScrollable: true });
        void Click(UiVector2 point)
        {
            Frame(idle with { MousePosition = point, LeftMouseDown = true, LeftMousePressed = true });
            Frame(idle with { MousePosition = point, LeftMouseReleased = true });
            Frame();
        }

        guide.Show();
        foreach (var factor in new[] { 1f, 1.14f, 1.5f, 2.25f })
        {
            scale = factor;
            var owned = Frame();
            var trigger = Find("갤러리 둘러보기").Bounds;
            var panel = Panel();
            var next = Find("다음 단계").Bounds;
            check(owned.Length == 0 && panel.Y >= trigger.Y + trigger.Height + 12 && !Scrolls()
                && next.Height >= 32 && next.Y + next.Height <= panel.Y + panel.Height - 16,
                $"Teaching popover clears the title bar and shows full actions below at {scale:P0}");
        }
        scale = 1.14f;
        anchor = new(130, 770);
        check(Frame().Length == 0 && Panel().Y >= ObserverScreen.TitleBarHeight &&
            Panel().Y + Panel().Height <= anchor.Y - 12 && !Scrolls(), "Teaching popover prefers above near the bottom");
        anchor = new(130, 154);
        window = new(640, 290);
        var popup = Frame();
        check(popup.Length == 1 && Panel().Y < ObserverScreen.TitleBarHeight && !Scrolls(),
            "A popover overlapping the title bar keeps the entire body in the owned window");
        anchor = new(130, 124);
        popup = Frame();
        check(popup is [{ Bounds.Y: < 0, InputEnabled: true, Output.Value: not 0, Outline: not null, Shadow: not null }]
            && Panel().Y >= workArea.Y && !Scrolls(), "Teaching popover uses a shaped owned window when neither side fits");
        guide.Options = guide.Options with { Viewport = UiPopoverViewport.Window };
        check(Frame().Length == 0 && Panel().Y >= ObserverScreen.TitleBarHeight && Panel().Y + Panel().Height <= window.Y
            && Scrolls(), "Window-only popover fits the larger available side with scrolling");
        guide.Options = guide.Options with { Viewport = UiPopoverViewport.Auto };
        supported = false;
        check(Frame().Length == 0 && Scrolls(), "A host without owned windows uses the scrollable in-window fallback");
        supported = true;
        window = new(640, 900);
        check(Frame().Length == 0 && !Scrolls() && Panel().Y > anchor.Y, "Resizing back into the window clears the native surface and scrolling");

        guide.Options = guide.Options with { Viewport = UiPopoverViewport.WorkArea, Positioning = new() { Position = UiPopupPosition.After } };
        anchor = new(500, 160);
        var workPopup = Frame();
        check(workPopup is [{ InputEnabled: true }] && Panel().X >= window.X && !Find("다음 단계").Offscreen,
            "Work area mode honors the requested side outside the window");
        var action = Find("다음 단계").Bounds;
        var pointer = new UiVector2(action.X + action.Width / 2, action.Y + action.Height / 2);
        Click(pointer);
        check(pointer.X > window.X && guide.IsOpen && !Find("완료").Offscreen,
            "A pointer beyond the client advances the teaching popover");
        check(Frame(idle with { KeyEvents = [new(UiKey.Escape, true, default)] }).Length == 0 && !guide.IsOpen,
            "Escape removes the owned popover");
        Frame(idle with { KeyEvents = [new(UiKey.Escape, false, default)] });
        guide.Options = guide.Options with { MotionEnabled = true };
        guide.Show();
        Frame();
        var entering = Frame(elapsed: .025f).Single();
        var settled = Frame(elapsed: .5f).Single();
        check(entering.Bounds.X < settled.Bounds.X && entering.Bounds.Width == settled.Bounds.Width
            && entering.Opacity < settled.Opacity && settled.Opacity == 255,
            "The owned popover and its arrow move together during Fluent entry");
        workArea = new(0, 0, 648, 900);
        check(Frame().Length == 0 && Panel().X + Panel().Width < anchor.X && !Scrolls(),
            "The monitor edge flips the popover back to the window");
        Click(new(45, 150));
        check(!guide.IsOpen, "An outside click dismisses a popover after a work area change");
    }

    private sealed class Screen(Action<UiImmediateContext> render) : UiScreen
    {
        public override void Render(UiImmediateContext ui) => render(ui);
    }
}

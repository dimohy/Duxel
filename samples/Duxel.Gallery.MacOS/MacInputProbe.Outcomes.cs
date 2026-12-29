#if DUXEL_GALLERY_VERIFICATION
using Duxel.Core;
using static Duxel.Core.UiAccessibilityRole;

namespace Duxel.Gallery;

internal sealed partial class MacInputProbe
{
    // These actions change a sibling, mount a panel, or replace a virtualized
    // editor. A before/after comparison of the pointer target misses the result.
    private IEnumerable<IEnumerable<int>> Outcomes()
    {
        yield return OpenVariant("macOS / Stepper", default, 0);
        bool Copies(string expected) => Node("복사 매수", SpinButton).Value == expected;
        yield return Expect("initial copies", () => Copies("2"));
        yield return Click("한 부 추가");
        yield return Expect("stepper increments copies", () => Copies("3"));
        yield return Click("한 부 줄이기");
        yield return Expect("stepper decrements copies", () => Copies("2"));
        yield return Click("한 부 줄이기");
        yield return Expect("stepper stops at one", () => Copies("1") &&
            !Controls().Any(n => n is { Name: "한 부 줄이기", Role: Button, Enabled: true }));
        yield return Click("한 부 추가");
        yield return Expect("stepper enables decrement again", () => Copies("2") &&
            Controls().Any(n => n is { Name: "한 부 줄이기", Role: Button, Enabled: true }));

        yield return Page("Liquid Glass / Accordion");
        bool Panel(string name) => Controls().Any(n => n.Role == AccordionPanel && n.Name == name);
        yield return Click("빛");
        yield return Expect("open the first pill", () => Panel("빛") && !Panel("굴절"));
        yield return Settle(750);
        yield return Click("다음");
        yield return Expect("move to the next pill", () => Panel("굴절") && !Panel("빛"));
        yield return Settle(750);
        yield return Click("이전");
        yield return Expect("return to the first pill", () => Panel("빛") && !Panel("굴절"));
        yield return Settle(750);
        yield return Click("닫기");
        yield return Expect("close the pill", () => !Controls().Any(n => n.Role == AccordionPanel)
            && Controls().Any(n => n is { Role: Button, Name: "빛", Enabled: true }));

        yield return Page("Liquid Glass / SlideToConfirm");
        yield return Click("간결하게", Tab);
        yield return Settle(350);
        var rail = Node("보내기", Slider).Bounds;
        yield return Press(Point(rail, .14f), Point(rail, .32f));
        yield return Settle(650);
        yield return Expect("short drag cancels send", () =>
            Node("보내기", Slider) is { Busy: false, Range.Value: 0 });
        yield return Press(Point(rail, .14f), Point(rail, .99f));
        yield return Expect("compact send waits for completion", () => Controls().Any(n => n.Role == Slider && n.Busy));
        yield return Expect("compact send completes", () => Controls().Any(n =>
            n.Role == Slider && n.Value == GalleryText.Get("Sent") && !n.Busy));

        yield return Click("밀어서 전송", Tab);
        yield return Settle(350);
        yield return Expect("sent counter starts at zero", () => Label(GalleryText.Format("Sent · {0}", 0)));
        string offline = GalleryText.Get("Simulate a failure");
        yield return Click(offline, Switch);
        yield return Expect("offline simulation enabled", () => Node(offline, Switch).Checked == true);
        rail = Node("밀어서 보내기", Slider).Bounds;
        yield return Press(Point(rail, .14f), Point(rail, .99f));
        yield return Expect("failure does not deliver", () => Controls().Any(n =>
            n.Role == Slider && n.Value == GalleryText.Get("Try again")) &&
            Node(offline, Switch).Checked == false && Label(GalleryText.Format("Sent · {0}", 0)));
        yield return Expect("retry available", () => Controls().Any(n =>
            n is { Role: Slider, Enabled: true, Busy: false, Range.Value: 0 } && n.Value == GalleryText.Get("Try again")));
        rail = Node("밀어서 보내기", Slider).Bounds;
        yield return Press(Point(rail, .14f), Point(rail, .99f));
        yield return Expect("retry delivers once", () => Label(GalleryText.Format("Sent · {0}", 1)));

        yield return Expect("send reopens without a duplicate", () =>
            Controls().Any(n => n is { Role: Slider, Enabled: true, Busy: false, Range.Value: 0 })
            && Label(GalleryText.Format("Sent · {0}", 1)));

        yield return Page("Material 3 / TooltipBox");
        yield return Click("필터 옵션");
        yield return Expect("actionable tooltip opens", () => Label(GalleryText.Get("Apply these filter settings?")));
        var filter = Node("필터 옵션", Button).Bounds;
        string apply = GalleryText.Get("Apply");
        yield return Expect("tooltip fits beside the trigger and wraps its action", () =>
        {
            var tip = Node("필터 옵션", Tooltip).Bounds;
            var action = Node(apply, Button).Bounds;
            float trailing = tip.X + tip.Width - (action.X + action.Width);
            return tip.X >= filter.X + filter.Width && action.X >= tip.X && trailing is >= 0 and <= 12;
        });
        yield return Click(apply);
        yield return Expect("apply closes the tooltip", () => Label(GalleryText.Get("Changes saved"))
            && !Label(GalleryText.Get("Apply these filter settings?")));

        yield return Pointer(0, Point(filter));
        yield return Expect("hover reopens the tooltip", () => Label(GalleryText.Get("Apply these filter settings?")));
        yield return Settle(400);
        yield return Shot("filter-tooltip");
        yield return Click(apply);
        yield return Expect("apply also works after the opening animation", () =>
            !Label(GalleryText.Get("Apply these filter settings?")) && Label(GalleryText.Get("Changes saved")));

        yield return Page("Material 3 / ScrollField");
        yield return Expect("initial minutes", () => Node("분", ListBox).Value == "59");
        yield return Click("00", Option);
        yield return Expect("minute field wraps", () => Node("분", ListBox).Value == "00");
        yield return Click("59", Option);
        yield return Expect("minute field wraps back", () => Node("분", ListBox).Value == "59");

        yield return Page("Material 3 / TimeInput");
        yield return Click("시", Edit);
        yield return Key(0, "a", 1);
        yield return Key(-1, "04");
        yield return Expect("completing the hour advances to minutes", () =>
            Controls().Any(n => n is { Role: Edit, Name: "분", Value: "25" }));
        yield return Click("시", RadioButton);
        yield return Expect("use the new hour", () => Node("시", Edit).Value == "04");
        yield return Click("12·24시간제 전환", Switch);
        yield return Expect("keep PM after changing clock format", () =>
            Node("12·24시간제 전환", Switch).Checked == true && Node("시", Edit).Value == "16");

        foreach (var step in NavigationResults()) yield return step;
        foreach (var (page, field, end, home) in new[]
        {
            ("가상 목록", "행 값 : 2", "끝", "처음"),
            ("가상 그리드", "3행 2열", "마지막 행·열", "첫 행·첫 열")
        })
        {
            yield return Page(page);
            string value = "테스트 " + field;
            yield return Click(field, Edit);
            yield return Key(0, "a", 1);
            yield return Key(-1, value);
            yield return Expect("edit " + field, () => Node(field, Edit).Value == value);
            yield return Click(end);
            yield return Expect("recycle " + field, () => !Controls().Any(n => n.Role == Edit && n.Name == field));
            yield return Click(home);
            yield return Expect("restore " + field, () => Controls().Any(n =>
                n.Role == Edit && n.Name == field && n.Value == value));
            yield return Shot(page == "가상 목록" ? "list-restored" : "grid-restored");
        }
    }

    private IEnumerable<IEnumerable<int>> NavigationResults()
    {
        yield return Page("Link");
        yield return Click("목적지 선택", Link);
        yield return Expect("local link destination", () => Label("/gallery"));
        yield return Page("측정 재사용");
        var count = _observer.MeasurementPage.Navigations;
        yield return Click("재사용 링크", Link);
        yield return Expect("reused link handles the click", () => _observer.MeasurementPage.Navigations == count + 1);

        yield return Page("경로");
        yield return Click("함께 작업하는 팀");
        yield return Expect("breadcrumb destination", () =>
            _observer.BreadcrumbPage is { LastNavigation: "team", Navigations: 1 });
        yield return Click("현재 문서", UiAccessibilityRole.Label);
        yield return Expect("current crumb is informational", () =>
            _observer.BreadcrumbPage is { LastNavigation: "team", Navigations: 1 });

        // Replay the lower viewports recorded by --exercise-variants.
        yield return OpenVariant("Fluent", default, 1240);
        yield return Click("창 안에서 목적지 선택", Link);
        yield return Expect("link opens inside the gallery", () => Label("/observer"));
        yield return OpenVariant("카드", default, 620);
        yield return Click("떠 있는 카드 내부 실행");
        yield return Expect("button inside card handles the click without selecting its parent", () =>
            _observer.CardPage is { FloatingExecutions: 1, FloatingWrites: 0, FloatingSelected: false });

        yield return OpenVariant("목록", default, 749);
        bool Team(string members, int actions) => Label(GalleryText.Format("Selected: {0} / Actions: {1} / Note: {2}",
            members, actions, GalleryText.Get("Prepare for the meeting")));
        yield return Expect("initial selection", () => Team("디모이", 0));
        yield return Click("선택할 수 없는 손님", Row);
        yield return Expect("guest triggers an action without selection", () => Team("디모이", 1));
        yield return Click("김민수", Row);
        yield return Expect("member action also updates the selection", () => Team("디모이, 김민수", 2));
    }
}
#endif

#if DUXEL_GALLERY_VERIFICATION
using Duxel.Core;
using static Duxel.Core.UiAccessibilityRole;

namespace Duxel.Gallery;

internal sealed partial class MacInputProbe
{
    // Stop the probe's frame requests while the app waits. The only
    // scheduled draw is a watchdog, long after the injected input is due.
    internal bool WaitingForInput { get; private set; }

    private static async Task<long> ClickAfterIdle(UiVector2 point)
    {
        await Task.Delay(850).ConfigureAwait(false);
        long start = System.Diagnostics.Stopwatch.GetTimestamp();
        dx_test_pointer(1, point.X, point.Y);
        dx_test_pointer(2, point.X, point.Y);
        return start;
    }

    private IEnumerable<IEnumerable<int>> AfterIdle()
    {
        yield return OpenVariant("Button", default, 0);
        if (!_observer.UpdateOnlyOnChange)
            throw new InvalidOperationException("Run the idle check with event-driven mode enabled.");
        for (int expected = 1; expected <= 3; expected++)
        {
            Begin($"waiting for idle click {expected}");
            double slept = 0;
            var click = ClickAfterIdle(Point(Node("카운터 증가", Button).Bounds));
            WaitingForInput = true;
            try
            {
                do
                {
                    yield return [1];
                    slept += _ui.HostIdleWaitSeconds;
                }
                while (!click.IsCompleted);
            }
            finally
            {
                WaitingForInput = false;
            }
            long start = click.GetAwaiter().GetResult();
            double wake = System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            bool Complete() => !_ui.IsMouseDown(0) && Controls().Any(n =>
                n.Role == UiAccessibilityRole.Label && n.Name == $"클릭 횟수 : {expected}");
            while (!Complete()) yield return [1];
            double elapsed = System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            if (slept < .2 || elapsed >= 1000)
                throw new InvalidOperationException($"Expected a wake on input, waited {slept:F3}s and observed the counter after {elapsed:F2}ms.");
            Passed($"counter after idle {expected}");
            Passed(FormattableString.Invariant($"idle {slept * 1000:F1}ms, frame after {wake:F2}ms, counter after {elapsed:F2}ms"));
        }
    }

    // Queue complete down/up pairs without waiting for a rendered frame
    // between events. Ordinary clicks wait for both edges individually.
    private IEnumerable<IEnumerable<int>> RapidClicks()
    {
        yield return OpenVariant("Button", default, 0);
        bool CountIs(int count) => !_ui.IsMouseDown(0) && Controls().Any(n => n.Role == UiAccessibilityRole.Label
            && n.Name == $"클릭 횟수 : {count}");
        yield return Expect("fresh counter", () => CountIs(0));
        var bounds = Node("카운터 증가", Button).Bounds;
        var point = Point(bounds);
        yield return Press(point, new(bounds.X + bounds.Width + 30, point.Y));
        yield return Expect("release outside cancels", () => CountIs(0));
        yield return Pointer(0, point);
        for (int batch = 1; batch <= 10; batch++)
        {
            for (int click = 0; click < 10; click++)
            {
                dx_test_pointer(1, point.X, point.Y);
                dx_test_pointer(2, point.X, point.Y);
            }
            yield return Expect($"queued clicks {batch * 10}", () => CountIs(batch * 10));
        }
        yield return Settle(140);
        yield return Expect("no extra click or stuck button", () => CountIs(100));
        yield return Shot("queued-clicks");
    }

    // Some triggers never change their own value. Inspect their popup, result
    // label or busy state instead of counting pointer delivery as success.
    private IEnumerable<IEnumerable<int>> Responses()
    {
        bool Visible(string name, UiAccessibilityRole role) => Controls().Any(n => n.Name == name && n.Role == role);
        yield return Page("Material 3 / SwipeToDismissBox");
        var swipe = Node("밀기 미리보기", Group).Bounds;
        yield return Press(Point(swipe, .08f), Point(swipe, .91f));
        yield return Expect("swipe dismiss", () => Label("카드를 닫았습니다"));
        yield return Click("카드 되돌리기");
        yield return Expect("restore after swipe", () => Label("카드 이동량 0%"));

        yield return Page("Material 3 / PullToRefreshBox");
        yield return Resize(1750, 1120);
        yield return Expect("refresh counter visible", () => Label("새로고침 요청 0회"));
        const string indicator = "원형 새로고침 표시";
        var pull = Node(indicator, Group).Bounds;
        var start = Point(pull, .5f, .08f);
        yield return Press(start, Point(pull, .5f, .33f));
        yield return Settle(550);
        yield return Expect("short pull does not refresh", () => !Node(indicator, Group).Busy && Label("새로고침 요청 0회"));
        yield return Press(start, Point(pull, .5f, .92f));
        yield return Expect("long pull refreshes once", () => Node(indicator, Group).Busy && Label("새로고침 요청 1회"));
        yield return Shot("refresh");
        yield return Press(start, Point(pull, .5f, .92f));
        yield return Expect("busy refresh ignores another pull", () => Node(indicator, Group).Busy && Label("새로고침 요청 1회"));
        yield return Click("새로고침 완료하기");
        yield return Expect("finish refresh", () => !Node(indicator, Group).Busy && Label("새로고침 요청 1회"));
        int refreshCount = 1;
        foreach (string region in new[] { "강조형 새로고침 표시", "사용자 정의 세로 영역", "가상 목록", "가상 그리드" })
        {
            yield return Settle(550);
            var area = Node(region, Group).Bounds;
            yield return Press(Point(area, .5f, .08f), Point(area, .5f, .92f));
            refreshCount++;
            yield return Expect($"pull from {region}", () => Node(indicator, Group).Busy && Label($"새로고침 요청 {refreshCount}회"));
            yield return Click("새로고침 완료하기");
            yield return Expect($"finish {region}", () => !Node(indicator, Group).Busy && Label($"새로고침 요청 {refreshCount}회"));
        }
        yield return Resize(1440, 900);

        yield return Page("Material 3 / ExposedDropdownMenu");
        yield return Click("필터 옵션", ComboBox);
        yield return Expect("filter opens", () => Visible("최근 활동", Option));
        yield return Click("최근 활동", Option);
        yield return Expect("filter applies choice", () => !Visible("최근 활동", Option) && Node("필터 옵션", ComboBox).Value == "최근 활동");
        yield return Click("필터 옵션", ComboBox);
        yield return Expect("filter reopens", () => Visible("모든 파일", Option));
        yield return Click("모든 파일", Option);
        yield return Expect("filter restores choice", () => !Visible("모든 파일", Option) && Node("필터 옵션", ComboBox).Value == "모든 파일");

        yield return Page("Liquid Glass / DropdownMenu");
        yield return Click("옵션");
        yield return Expect("dropdown opens", () => Visible("복제", MenuItem));
        yield return Click("복제", MenuItem);
        yield return Expect("dropdown closes on choice", () => !Visible("복제", MenuItem));

        yield return Page("Liquid Glass / Menu");
        yield return Click("더 보기");
        yield return Expect("menu opens", () => Visible("이동 위치", MenuItem));
        yield return Click("이동 위치", MenuItem);
        yield return Expect("submenu opens", () => Visible("즐겨찾기", MenuItem));
        yield return Click("즐겨찾기", MenuItem);
        yield return Expect("choice closes both menus", () => !Visible("이동 위치", MenuItem) && !Visible("즐겨찾기", MenuItem));
        yield return Click("보기", Tab);
        yield return Expect("view trigger", () => Visible("보기", Button));
        yield return Click("보기");
        yield return Expect("show sidebar checked", () => Visible("사이드바", MenuItem) && Node("사이드바", MenuItem).Checked == true);
        yield return Click("사이드바", MenuItem);
        yield return Settle(320);
        if (!Visible("사이드바", MenuItem)) yield return Click("보기");
        yield return Expect("sidebar toggles", () => Visible("사이드바", MenuItem) && Node("사이드바", MenuItem).Checked == false);
        yield return Key(53, "\u001b");
        yield return Expect("dismiss view menu", () => !Visible("사이드바", MenuItem));

        yield return Page("숫자 입력");
        foreach (var (label, field, before, after) in new[] { ("수량", "수량", "3", "4"), ("무게", "무게 (kg)", "1.5 kg", "1.6 kg") })
        {
            yield return Expect(label + " initial", () => Node(field, SpinButton).Value == before);
            yield return Click(label + " 늘리기");
            yield return Expect(label + " increment", () => Node(field, SpinButton).Value == after);
            yield return Click(label + " 줄이기");
            yield return Expect(label + " decrement", () => Node(field, SpinButton).Value == before);
        }

        foreach (var (page, field, choice) in new[]
        {
            ("Select", "지역", "일본"),
            ("Dropdown", "작업 위치", "미국"),
            ("Liquid Glass / Select", "배송", "빠른 배송")
        })
        {
            yield return Page(page);
            yield return Click(field, ComboBox);
            yield return Expect(field + " opens", () => Visible(choice, Option));
            yield return Click(choice, Option);
            yield return Expect(field + " selection", () => !Visible(choice, Option) && Node(field, ComboBox).Value == choice);
        }
        yield return Page("Combobox");
        yield return Click("도시 목록 열기");
        yield return Expect("list of cities", () => Visible("서울", Option));
        yield return Click("서울", Option);
        yield return Expect("city in editor", () => !Visible("서울", Option) && Node("도시 검색", Edit).Value == "서울");

        yield return Page("Liquid Glass / SlideToConfirm");
        var track = Node("밀어서 끄기", Slider).Bounds;
        bool active = _ui.IsHostWindowActive;
        yield return Press(Point(track, .14f), Point(track, .99f));
        if (active)
        {
            yield return Expect("slide reaches confirmation", () =>
                Controls().Any(n => n is { Role: Slider, Value: "꺼짐", Enabled: false }));
        }
        else
        {
            // FollowPress cancels a drag when its host loses activation.
            // An inactive run exercises cancellation, never confirmation.
            yield return Settle(550);
            yield return Expect("inactive window cancels slide", () => !_ui.IsHostWindowActive &&
                Node("밀어서 끄기", Slider) is { Value: "밀어서 끄기", Busy: false, Range.Value: 0 });
        }

        foreach (string dialog in new[] { "BasicAlertDialog", "AlertDialog", "DatePickerDialog",
            "TimePickerDialog", "VibrantTimePickerDialog", "TimePickerDialogTitle" })
        {
            yield return Page("Material 3 / " + dialog);
            yield return Click("대화 상자 열기");
            string dismiss = dialog switch
            {
                "BasicAlertDialog" => "닫기",
                "TimePickerDialogTitle" => "적용",
                _ => "취소"
            };
            yield return Expect("dialog opens", () => Controls().Any(n => n.Modal) && Visible(dismiss, Button));
            yield return Click(dismiss);
            yield return Expect("dialog closes", () => !Controls().Any(n => n.Modal) && Visible("대화 상자 열기", Button));
        }

        yield return OpenVariant("배치 통합", default, 2100);
        yield return Expect("standard menu in view", () => Visible("공통 메뉴 열기", Button));
        yield return Click("공통 메뉴 열기");
        yield return Expect("standard menu opens", () => Visible("첫 번째 동작", MenuItem));
        yield return Click("첫 번째 동작", MenuItem);
        yield return Expect("standard menu reports selection", () => !Visible("첫 번째 동작", MenuItem) && Label("선택 : first"));
    }
}
#endif

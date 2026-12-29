#if DUXEL_GALLERY_VERIFICATION
using Duxel.Core;
using static Duxel.Core.UiAccessibilityRole;

namespace Duxel.Gallery;

internal sealed partial class MacInputProbe
{
    private IEnumerable<IEnumerable<int>> Workflows()
    {
        // These examples only mutate the current Gallery instance. Copy
        // goes to the probe's private clipboard, never the system pasteboard.
        yield return OpenVariant("Support inbox", default, 0);
        yield return Click("문의 1046번 열기", Card);
        yield return Click("대화 복사");
        yield return Expect("read selected conversation", () => _clipboard.StartsWith("#1046 ", StringComparison.Ordinal));
        yield return Click("문의 1048번 열기", Card);
        yield return Click("대화 복사");
        yield return Expect("switch conversation", () => _clipboard.StartsWith("#1048 ", StringComparison.Ordinal));
        yield return Click("답변 등록");
        yield return Expect("empty reply rejected", () => Label("답변을 먼저 입력하세요."));
        yield return Click("해결 처리");
        yield return Expect("resolution requires reply", () => Label("답변을 등록한 뒤 해결 처리하세요."));
        yield return Click("내가 맡기");
        yield return Expect("assign ticket", () => !Controls().Any(n => n.Name == "내가 맡기"));
        yield return Click("내가 맡은 문의", Tab);
        yield return Expect("assignment visible", () => Node("내가 맡은 문의", Tab).Selected == true
            && Controls().Any(n => n.Role == Card && n.Name == "문의 1048번 열기"));
        const string reply = "테스트용 회신 1048";
        yield return Click("답변 초안", Edit);
        yield return Key(-1, reply);
        yield return Expect("draft text", () => Node("답변 초안", Edit).Value == reply);
        yield return Click("해결 처리");
        yield return Expect("draft retained", () => Label("초안을 등록하거나 지운 뒤 해결 처리하세요.") && Node("답변 초안", Edit).Value == reply);
        yield return Click("답변 등록");
        yield return Expect("local reply clears draft", () => string.IsNullOrEmpty(Node("답변 초안", Edit).Value));
        yield return Click("대화 복사");
        yield return Expect("reply in local transcript", () => _clipboard.EndsWith(reply, StringComparison.Ordinal));
        yield return Click("해결 처리");
        yield return Expect("resolved", () => Node("해결됨", Tab).Selected == true && Controls().Any(n => n.Name == "문의 다시 열기"));
        yield return Click("문의 다시 열기");
        yield return Expect("reopened", () => Node("내가 맡은 문의", Tab).Selected == true && Controls().Any(n => n.Name == "답변 초안"));

        yield return Page("Liquid Glass / Input");
        yield return Click("구독");
        yield return Expect("required field", () => Node("이메일", Edit).Invalid);
        yield return Click("이메일", Edit);
        yield return Key(-1, "invalid");
        yield return Click("구독");
        yield return Expect("invalid format", () => Node("이메일", Edit).Invalid && Controls().Any(n => n.Name == "구독"));
        yield return Click("이메일", Edit);
        yield return Key(0, "a", 1);
        yield return Key(-1, "gallery@example.invalid");
        yield return Click("구독");
        yield return Expect("local validation passes", () => !Node("이메일", Edit).Invalid &&
            Controls().Any(n => n.Role == Button && n.Name == "구독 중"));

        yield return Page("ColorPicker");
        var area = Node("채도", Slider).Bounds;
        var active = _ui.IsHostWindowActive;
        var saturation = Node("채도", Slider).Range;
        var brightness = Node("명도", Slider).Range;
        yield return Press(Point(area, .75f, .8f), Point(area, .2f, .2f));
        if (active)
            yield return Expect("two-axis color change", () => Node("채도", Slider).Range?.Value is > 10 and < 30
                && Node("명도", Slider).Range?.Value is > 70 and < 90 && !Label("#0F6CBDFF"));
        else
            yield return Expect("inactive color plane ignores drag", () => !_ui.IsHostWindowActive &&
                Node("채도", Slider).Range == saturation && Node("명도", Slider).Range == brightness && Label("#0F6CBDFF"));
        foreach (string type in new[] { "Card", "ElevatedCard", "OutlinedCard" })
        {
            yield return Page("Material 3 / " + type);
            var body = Node("최근 활동", Button).Bounds;
            yield return Press(Point(body, .5f, .22f));
            yield return Expect("card action", () => Label("변경 사항을 저장했습니다"));
            yield return Click("초기화");
            yield return Expect("child handles reset", () => Label("초기화") && !Label("변경 사항을 저장했습니다"));
        }
        yield return Page("Material 3 / DismissibleNavigationDrawer");
        yield return Click("탐색 메뉴 열기");
        yield return Expect("drawer opens", () => Controls().Any(n => n.Role == Button && n.Name == "닫기"));
        yield return Settle(450);
        yield return Click("닫기");
        yield return Expect("drawer closes", () => !Controls().Any(n => n.Role == Button && n.Name == "닫기"));
    }
}
#endif

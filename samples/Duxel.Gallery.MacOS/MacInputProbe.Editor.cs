#if DUXEL_GALLERY_VERIFICATION
using Duxel.Core;
using static Duxel.Core.UiAccessibilityRole;

namespace Duxel.Gallery;

internal sealed partial class MacInputProbe
{
    private IEnumerable<IEnumerable<int>> Editor()
    {
        foreach (var step in EditSwitch("Liquid Glass / Switch", "GalleryGlassSwitch", "Notifications", "yaml-updated"))
            yield return step;
        foreach (var step in EditCommonSwitch(record: false))
            yield return step;
    }

    private IEnumerable<IEnumerable<int>> EditCommonSwitch(bool record) =>
        EditSwitch("Widget.Switch", "GalleryWidgetSwitch", "Allow notifications", "yaml-shared", record);

    private IEnumerable<IEnumerable<int>> EditSwitch(string page, string screen, string caption, string shot, bool record = false)
    {
        yield return Page(page);
        if (record)
        {
            yield return Settle(300);
            _recording.Restart();
            yield return Settle(950);
        }
        yield return Click("YAML 편집");
        yield return Expect("open YAML editor", () => HasButton("YAML 복사"));
        if (record) yield return Settle(1450);
        yield return Click("YAML 복사");
        yield return Expect("copy original YAML", () => _clipboard.Contains("screen: " + screen, StringComparison.Ordinal));
        string original = _clipboard;
        if (screen == "GalleryWidgetSwitch")
            yield return Expect("shared YAML without theme imports or prefixes", () =>
                !original.Contains("using:", StringComparison.Ordinal) &&
                original.Contains("  Switch:", StringComparison.Ordinal));
        const string updated = "회의 알림";
        string label = GalleryText.Get(caption);
        yield return Expect("switch in the live preview", () => Controls().Any(n => n.Role == Switch && n.Name == label));
        string draft = original.Replace($"\"{label}\"", $"\"{updated}\"", StringComparison.Ordinal);
        if (draft == original) throw new InvalidOperationException("The switch label was not found in the YAML.");
        yield return Click("Duxel YAML 편집기", Edit);
        yield return Key(0, "a", 1);
        _clipboard = draft;
        yield return Key(9, "v", 1);
        yield return Expect("edit YAML and rebuild preview", () => Controls().Any(n => n.Role == Switch && n.Name == updated));
        if (record) yield return Settle(1050);
        bool? before = Node(updated, Switch).Checked;
        yield return Click(updated, Switch);
        yield return Expect("activate live control", () => Node(updated, Switch).Checked != before);
        if (page == "Widget.Switch")
        {
            var initial = _observer.WidgetTheme.Name;
            var shell = _observer.GalleryTheme;
            var editor = Node("Duxel YAML 편집기", Edit).Id;
            var on = Node(updated, Switch).Checked;
            foreach (string theme in Widget.Themes.Select(t => t.Name).Where(t => t != initial).Append(initial))
            {
                yield return Settle(record ? 1250 : 250);
                yield return Click("위젯 테마", ComboBox);
                yield return Settle(record ? 620 : 210);
                yield return Click(theme, Option);
                yield return Expect("switch YAML preview to " + theme, () =>
                    _observer.WidgetTheme.Name == theme && Node("위젯 테마", ComboBox).Value == theme);
                yield return Expect("keep editor, draft and binding in " + theme, () =>
                    _observer.SelectedPage == page && _observer.GalleryTheme == shell &&
                    Node("Duxel YAML 편집기", Edit).Id == editor && Node(updated, Switch).Checked == on);
                yield return Click(updated, Switch);
                on = !on;
                yield return Expect("same switch still responds in " + theme, () => Node(updated, Switch).Checked == on);
            }
            yield return Click("YAML 복사");
            yield return Expect("theme changes preserve exact YAML", () => _clipboard == draft);
            if (record) yield return Settle(850);
        }
        yield return Click("생성된 C#", Switch);
        yield return Expect("show generated code", () => Node("생성된 C#", Switch).Checked == true &&
            Controls().Any(n => n.Role == Edit && n.ReadOnly && n.Value?.Contains(screen, StringComparison.Ordinal) == true &&
                n.Bounds.Y < _ui.GetMainViewport().Size.Y - 140));
        if (record)
        {
            yield return Settle(1800);
            _recording.Stop();
            yield return Expect("theme preview captured", () => _requested > 0 && _requested == _captured);
        }
        yield return Shot(shot);
        yield return Click("생성된 C#", Switch);
        yield return Click("예제로 돌아가기");
        yield return Expect("return to the example", () => HasButton("YAML 편집"));
        yield return Click("YAML 편집");
        yield return Expect("preserve draft", () => Controls().Any(n => n.Role == Switch && n.Name == updated));
        yield return Click("예제 초기화");
        yield return Expect("restore preview", () => Controls().Any(n => n.Role == Switch && n.Name == label));
        _clipboard = "";
        yield return Click("YAML 복사");
        yield return Expect("restore YAML exactly", () => _clipboard == original);
        yield return Click("예제로 돌아가기");
        yield return Expect("close the editor", () => HasButton("YAML 편집"));
    }

    private bool HasButton(string name) => Controls().Any(n => n.Role == Button && n.Name == name && n.Enabled);

    private IEnumerable<IEnumerable<int>> History()
    {
        const string page = "Liquid Glass / Switch";
        yield return Page(page);
        foreach (string name in new[] { "API 레퍼런스", "YAML 편집" })
        {
            bool InDetail() => _observer.SelectedPage == page && HasButton("예제로 돌아가기") &&
                HasButton("YAML 복사") == (name == "YAML 편집");
            bool InExample() => _observer.SelectedPage == page && HasButton(name) && !HasButton("예제로 돌아가기");

            yield return Click(name);
            yield return Expect("open " + name, InDetail);
            dx_test_history(3);
            yield return Expect("mouse back from " + name, InExample);
            dx_test_history(4);
            yield return Expect("mouse forward to " + name, InDetail);
            yield return Click("예제로 돌아가기");
            yield return Expect("return from " + name, InExample);
            dx_test_history(4);
            yield return Expect("mouse forward after page button " + name, InDetail);
            dx_test_history(3);
            yield return Expect("finish history on " + name, InExample);
        }
    }
}
#endif

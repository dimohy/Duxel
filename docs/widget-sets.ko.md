# Duxel 위젯 세트

[English](widget-sets.md)

## 앱에 넣을 테마 선택하기

[0.7.17 패키지](#0717-패키지)로 프로젝트 SDK와 공통 위젯을 사용할 수 있습니다.

앱의 `Microsoft.NET.Sdk` 프로젝트에서 `<Project>` 바로 아래에 한 줄을 추가하세요. C#만 쓴다면 `<Sdk Name="Duxel.App" Version="0.7.17" />`를, [YAML도 쓴다면](dsl.ko.md#공통-위젯으로-시작하기) `<Sdk Name="Duxel.Dsl" Version="0.7.17" />`를 추가합니다. 둘 중 하나만 사용합니다.

| 대상 | 기본 테마와 패키지 | 실행 환경 |
| --- | --- | --- |
| Windows | Fluent 2 · `Duxel.Fluent2` | `Duxel.Windows.App`, Vulkan |
| [macOS](macos.ko.md) | [Liquid Glass](liquid-glass.ko.md) · `Duxel.LiquidGlass` | `Duxel.MacOS.App`, Metal |
| Android | Material 3 · `Duxel.Material3` | 위젯과 리소스를 패키징할 수 있습니다. Android용 렌더링 호스트는 아직 없습니다. |

복원할 때 대상 프레임워크와 런타임 식별자(RID)로 기본 패키지를 정합니다. 일반 `net11.0` 프로젝트에서 RID를 생략하면 빌드하는 컴퓨터의 플랫폼을 따릅니다. 다른 플랫폼용으로 빌드할 때는 `-r win-x64`나 `-r osx-arm64`처럼 대상을 지정하세요. macOS용 네이티브 라이브러리는 Mac에서 빌드합니다. Linux와 브라우저에서는 해당 호스트와 원하는 테마를 직접 참조하세요. 일반 `PackageReference`와 파일 기반 앱은 기존처럼 패키지를 직접 선택합니다.

### 화면을 한 번 작성하기

C#에서 `using Duxel.Core;` 한 줄로 레이아웃과 공통 위젯을 작성합니다. `Dux.Row`, `Dux.Column`, `Dux.SizedBox`는 배치를 맡습니다. `Widget`은 현재 테마로 `Button`, `Checkbox`, `Switch`, `TextField`, `Select`, `RadioGroup`, `SegmentedControl`, `Slider`, `ProgressBar`, `Text`를 그립니다.

~~~csharp
using Duxel.App;
using Duxel.Core;

var enabled = new UiState<bool>(true);
using var view = Dux.Column(new(Spacing: 8, MainAxisSize: UiMainAxisSize.Min),
    Widget.Text("Profile"),
    Widget.Switch("Notifications", enabled.Binding));
DuxelApp.Run(DuxelApp.Options(view, "Settings", 480, 300));
~~~

`Widget.Text("프로필", UiTextRole.Title)`처럼 글자의 용도를 지정하면 각 테마가 글꼴과 줄 높이를 정합니다. 제목은 `Title`, 소제목은 `Subtitle`, 여러 줄에 걸친 설명은 `Description`을 사용하세요. 본문은 `Widget.Text("이름")`처럼 용도를 생략해도 됩니다. Liquid Glass의 기본 글자 크기는 본문과 체크박스 옆 문구가 13pt, 페이지 제목이 16pt입니다. 사용자가 설정한 글자 배율은 그대로 적용합니다.

YAML에서는 `using`과 접두사를 생략하고 `Column`, `Text`, `Switch`처럼 씁니다. [YAML 원본](../tests/Fixtures/WidgetThemes/Profile.duxel)과 [C# 진입점](../tests/Fixtures/WidgetThemes/Program.cs)을 함께 확인해 보세요.

### 실행 중 테마 바꾸기

갤러리처럼 여러 테마를 지원하려면 기본 테마에 더해 사용할 패키지만 같은 버전으로 참조하세요. 예를 들어 Windows 앱의 `<ItemGroup>`에 아래 두 줄을 넣으면 세 테마를 선택할 수 있습니다.

~~~xml
<PackageReference Include="Duxel.Material3" Version="0.7.17" />
<PackageReference Include="Duxel.LiquidGlass" Version="0.7.17" />
~~~

빌드할 때 소스 생성기가 앱이 참조한 테마를 등록합니다. 선택 목록은 `Widget.Themes`에서 가져오고 초기값은 `Widget.DefaultTheme`으로 정하세요. 다음 예제에서는 `view`를 한 번만 만들고 사용자가 선택한 이름을 `Choose`에 전달합니다. 기존 입력값과 콜백을 유지합니다.

~~~csharp
var name = new UiState<string>("Duxel");
using var view = Widget.Theme(Widget.TextField("Name", name.Binding), Widget.DefaultTheme.Compile());
void Choose(string theme) => view.ApplyDesign(Widget.GetTheme(theme).Compile());
~~~

테마별 고유 기능이 필요한 곳에서만 `Fluent`, `Material`, `Glass`를 직접 씁니다. 예를 들어 `Glass.Stepper`는 항상 Liquid Glass 모양입니다. 공통 위젯의 테마를 바꿔도 이 위젯은 그 모양을 유지합니다.

## Fluent 2에서 색 선택하기

0.7.3 소스 갤러리의 **입력과 선택**에서 `SwatchPicker`와 `ColorPicker`를 실행할 수 있습니다. 두 예제는 C#과 `Duxel.Fluent2`를 사용합니다.

```csharp
var selected = new UiState<string?>("sea");
var palette = Fluent.SwatchPicker("색상표", selected.Binding, new UiColorSwatch[]
{
    new("sea", "바다", new(15, 108, 189)),
    new("leaf", "나뭇잎", new(16, 124, 16))
}, new(Shape: UiSwatchShape.Circular));

var color = new UiState<UiHsvColor>(new(208, .92f, .74f));
var picker = Fluent.ColorPicker(color.Binding);
```

정해진 색 중에서 고를 때는 `SwatchPicker`를 사용하세요. 방향키로 초점을 옮긴 다음 스페이스바나 Enter 키를 눌러 선택합니다. 표시 이름을 바꿔도 선택한 키는 그대로 유지됩니다. `Columns`는 한 줄에 놓을 수 있는 최대 개수입니다.

색을 직접 만들 때는 `ColorPicker`의 색상 영역에서 가로로 움직여 채도를, 세로로 움직여 명도를 조절하세요. 아래 두 슬라이더는 색상과 불투명도를 조절합니다. 불투명도가 필요 없으면 `new(ShowAlpha: false)`를 두 번째 인수로 전달하세요. `color.Value.ToColor()`로 현재 색을 읽을 수 있습니다. 영역과 슬라이더를 따로 배치하려면 같은 상태를 `Fluent.ColorArea`, `Fluent.ColorSlider`, `Fluent.AlphaSlider`에 연결하세요.

## Fluent 2 도움말

0.7.3 소스 갤러리의 **알림과 진행 상태**에서 두 가지 도움말을 살펴볼 수 있습니다. 입력란 옆에 짧은 설명을 붙이려면 `Fluent.InfoButton("불투명도", new UiFluentWrappedText("0이면 완전히 투명합니다."))`를 사용하세요. 화면 읽기 프로그램이 버튼의 용도를 알려 줄 수 있도록 첫 번째 인수에 설명할 대상의 이름을 넣습니다.

사용법을 차례로 안내하려면 단계별 제목과 설명을 담은 `UiTeachingStep[]`을 `Fluent.TeachingPopover`에 전달하세요. 버튼 이름은 `UiTeachingPopoverOptions`에서 바꿀 수 있습니다. 마지막 단계에서 **완료**를 눌러야 `completed`가 호출됩니다. Esc 키로 닫았다가 다시 열면 첫 단계부터 시작합니다.

`UiPopoverOptions.Viewport`로 팝오버를 표시할 범위를 정합니다. 기본값인 `Auto`는 설명과 버튼을 모두 포함한 높이를 계산합니다. 위쪽 공간이 부족하고 아래에 충분한 자리가 있으면 아래에 열립니다. 창 아래쪽에서는 위로 열 수 있습니다. 양쪽 모두 좁을 때 Windows 호스트가 별도 팝업 창을 지원하면 부모 창 밖까지 활용합니다. 항상 창 안에 표시하려면 `Window`를, 처음부터 모니터 작업 영역을 기준으로 배치하려면 `WorkArea`를 지정하세요. 별도 팝업 창을 지원하지 않는 호스트에서는 창 안에 표시합니다. 그래도 내용이 넘치면 스크롤할 수 있습니다.

~~~csharp
var guide = Fluent.TeachingPopover("갤러리 둘러보기",
    new UiTeachingStep[] { new("컨트롤 찾기", "검색창에 위젯 이름을 입력하세요.") },
    new(Popover: new UiPopoverOptions(Width: 328, WithArrow: true)
    {
        Viewport = UiPopoverViewport.Auto
    }));
~~~

Fluent 2의 [팝오버 배치](https://fluent2.microsoft.design/components/web/react/core/popover/usage)와 [단계별 도움말](https://fluent2.microsoft.design/components/web/react/core/teachingpopover/usage) 지침도 참고하세요.

## 코드 편집기와 서식 있는 라벨

**CodeView에서 원본의 특정 줄 강조하기**

`UiCodeLanguages.FromFileName`은 파일 확장자를 보고 Java, SQL, XML, JSP, JavaScript, JSON, HTML, C#, YAML에 맞춰 구문을 강조합니다. 파일을 직접 읽지 않으며, 지원하지 않는 확장자는 일반 텍스트로 표시합니다. XML 매퍼에서는 쿼리 태그 안에 있는 SQL도 구분합니다.

```csharp
var view = new UiCodeView(source, new UiCodeViewOptions(Wrap: false, MaximumVisibleLines: null)
{
    Language = UiCodeLanguages.FromFileName("Orders.java"),
    Compact = true,
    FirstLineNumber = 19,
    InitialLine = 24,
    Highlight = new UiCodeLineHighlight(24, 26)
});
```

이 예제에서 `source`는 원본 파일의 19행부터 가져온 코드입니다. 삼각형은 24행을 가리키고, 배경은 24행부터 26행까지 강조합니다. `InitialLine`은 처음 열 때 한 번만 적용합니다. 마우스로 선택한 텍스트를 유지하면서 24행으로 돌아가려면 `view.RevealLine(24)`를 호출하세요.

**CodeView**나 **CodeEditor**에서 맨 위로 이동한 뒤 **Shift+↓**로 한 줄씩 선택해 보세요. 마지막 줄 첫 칸에서 **Shift+↓**를 한 번 더 누르면 닫는 중괄호까지 복사할 수 있습니다. **↓**만 누르면 선택이 해제됩니다.

0.7.3 소스 갤러리에서 **CodeEditor**를 열고 `Fluent.Button(`을 입력하세요. 현재 인자를 굵게 강조하고 그 아래에 용도를 표시합니다. `"저장", `을 이어서 입력하면 `activated`로 강조가 옮겨갑니다. 갤러리는 빌드할 때 Fluent, Material, Dux에서 공개한 메서드의 선언을 읽어 옵니다. 직접 만든 메서드의 인자도 같은 방식으로 안내하려면 오버로드마다 매개변수 배열을 하나씩 등록합니다. 다음은 버튼 하나에 적용한 예입니다.

~~~csharp
var source = new UiState<string>("Fluent.Button(");
UiCodeParameter[][] buttons =
[
    [new("label", "string label", "버튼에 표시할 문구입니다."),
     new("activated", "Action? activated = null", "버튼을 누를 때 실행할 동작입니다."),
     new("identity", "UiWidgetIdentity identity = UiWidgetIdentity.Instance")]
];

var editor = Dux.CodeEditor("C#", source.Binding, new(Height: 220, Wrap: true)
{
    SignatureHelp = request => request.GetCSharpCall() is { Name: "Fluent.Button" } call
        ? call.Describe(buttons) : null,
    Completions = request => request.GetCSharpCall() is { Name: "Fluent.Button" } call
        ? call.CompleteNames(request, buttons) : null
});
~~~

| 단축키 | 동작 |
| --- | --- |
| Ctrl+Space | 현재 위치에서 쓸 수 있는 후보를 엽니다. 인자 자리에서는 아직 쓰지 않은 인자 이름을 보여 줍니다. |
| ↑ / ↓, Enter 또는 Tab | 후보를 고르고 코드에 넣습니다. |
| Esc | 후보 목록을 닫습니다. 한 번 더 누르면 인자 안내도 닫힙니다. |
| Ctrl+Shift+Space | 현재 호출의 인자 안내를 다시 엽니다. |
| Alt+↑ / ↓ | 현재 입력과 맞는 다른 오버로드를 봅니다. |

![현재 인자인 콜백을 강조하고 입력할 수 있는 인자 이름을 보여 주는 편집기](images/gallery-codeeditor-signature.ko.png)

`GetCSharpCall()`은 편집기가 구분한 구문을 이용합니다. 문자열이나 주석, 중첩 호출 안에 쉼표가 있어도 바깥 호출의 인자 순서는 바뀌지 않습니다. 인자 위치와 이름을 기준으로 후보를 찾으며 C# 식의 형식까지 추론하지는 않습니다. 다른 언어에서는 `UiCodeSignatureHelp`를 직접 반환할 수 있습니다. `UiCodeCompletionList`에서 교체할 범위는 원본 코드 안에서, `UiCodeSignature`에서 강조할 범위는 `Label` 안에서 각각 UTF-16 코드 단위로 지정합니다. 안내할 내용이 없으면 `null`을 반환하세요.

[편집기 옵션](../src/Duxel.Core/UiCodeEditor.cs) · [C# 호출 분석](../src/Duxel.Core/UiCSharpCall.cs) · [YAML 실습실](dsl.ko.md#갤러리에서-yaml-편집하기)

일반 라벨처럼 글의 높이에 맞춰 마크다운을 표시하려면 `Dux.MarkdownLabel`을 사용합니다. 색과 굵기를 지정하거나 코드 일부에 구문 강조를 넣으려면 `Dux.InlineText`를 사용하세요. 여러 조각을 한 문단으로 이어서 줄을 바꾸고, 화면 읽기 프로그램에도 한 라벨로 전달합니다. 고대비 모드에서는 시스템 색상이 우선합니다. 표와 이미지, 클릭할 수 있는 링크에는 `MarkdownView`가 적합합니다.

~~~csharp
var summary = Dux.MarkdownLabel("`Note` 변경 내용을 **저장**합니다.");
var status = Dux.InlineText([
    new("준비 완료  ", UiInlineTextWeight.Bold) { Color = new(30, 140, 105) },
    .. UiInlineTextRun.Code("string label"),
    new("  버튼에 표시할 문구")
]);
~~~

[서식 있는 라벨을 적용한 API 레퍼런스](images/gallery-codeeditor-reference.ko.png) · [라벨 구현](../src/Duxel.Core/UiInlineText.cs)

## 0.7.17 패키지

| 용도 | 패키지 ID |
| --- | --- |
| 공통 런타임 | [`Duxel.App`](https://www.nuget.org/packages/Duxel.App/0.7.17) |
| 플랫폼 호스트 | [`Duxel.Windows.App`](https://www.nuget.org/packages/Duxel.Windows.App/0.7.17), [`Duxel.Linux.App`](https://www.nuget.org/packages/Duxel.Linux.App/0.7.17), [`Duxel.MacOS.App`](https://www.nuget.org/packages/Duxel.MacOS.App/0.7.17), [`Duxel.Browser.App`](https://www.nuget.org/packages/Duxel.Browser.App/0.7.17) (.NET 11) |
| 음성 인식 | [`Duxel.Speech`](https://www.nuget.org/packages/Duxel.Speech/0.7.17) |
| 선택형 위젯 세트 | [`Duxel.Fluent2`](https://www.nuget.org/packages/Duxel.Fluent2/0.7.17), [`Duxel.Material3`](https://www.nuget.org/packages/Duxel.Material3/0.7.17), [`Duxel.LiquidGlass`](https://www.nuget.org/packages/Duxel.LiquidGlass/0.7.17) |
| 갤러리 | [`Duxel.Gallery`](https://www.nuget.org/packages/Duxel.Gallery/0.7.17), [`Duxel.Gallery.Linux`](https://www.nuget.org/packages/Duxel.Gallery.Linux/0.7.17) |
| YAML 컴파일러 | [`Duxel.Dsl`](https://www.nuget.org/packages/Duxel.Dsl/0.7.17) |

앱의 `Design`에 `Material3Theme.Light` 또는 `Material3Theme.Dark`를 지정합니다. 색 구성표를 바꾸려면 `Material3Theme.Create`, 일부 위젯에만 테마를 적용하려면 `Material3Theme.Scope`를 쓰세요. [Material 3 구성요소와 동작](material3-coverage.ko.md)

## Fluent 2 밀도와 분할선

Duxel 0.4.773에 [Fluent2Density](../src/Duxel.Fluent2/Fluent2Density.cs), [Dux.SplitView](../src/Duxel.Core/UiSplitView.cs), [ui.Splitter](../src/Duxel.Core/UiImmediateContext.Splitter.cs)를 추가했습니다.

창 하나에 같은 밀도 설정을 적용하세요. 전환할 때 다시 만드는 컨트롤과 별개로 현재 위치, 선택, 검색어와 분할 비율을 유지하세요. 검색창, 드롭다운, 트리에는 각각 `SearchBoxSize`, `DropdownSize`, `TreeSize`를 사용합니다. 독립된 명령을 나란히 배치할 때는 `Fluent.Toolbar`에 `density.Toolbar`를 넘기세요. `Spacing`이 선택된 버튼 사이에 여백을 두며 탭 키로 이동할 때 불필요한 요소가 끼지 않습니다. 붙여서 한 묶음으로 표시하려면 기본값이 0인 `UiToolbarOptions`를 사용하세요.

| Duxel 밀도 | 창 안쪽 여백 | 버튼 | 버튼 간격 | 입력창 | 도구 모음 | 행 높이 | 패널 간격 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 일반 | 16 | 36 | 6 | 32 | 56 | 34 | 12 |
| Compact | 8 | 28 | 4 | 24 | 40 | 26 | 8 |

표의 수치는 Duxel이 정한 논리 단위입니다. 터치로 조작할 때는 누를 곳을 넉넉하게 잡고 시스템의 글자 크기 설정을 유지하세요. [Windows 밀도 지침](https://learn.microsoft.com/windows/apps/develop/ui/controls/compact-sizing), [Fluent 레이아웃](https://fluent2.microsoft.design/layout), [도구 모음 구성](https://fluent2.microsoft.design/components/web/react/core/toolbar/usage)을 참고하세요.

~~~csharp
using Duxel.Core;
using Duxel.Fluent2;

var density = Fluent2Density.Compact;
var design = density.Apply(Fluent2Theme.Light);
var share = new UiState<float>(.35f);
var panes = Dux.SizedBox(
    Dux.SplitView("Preview width", share.Binding,
        Dux.Center(Fluent.Body1("Preview")),
        Dux.Center(Fluent.Body1("Details")),
        new(UiSplitDirection.Columns, MinimumFirst: 112, MinimumSecond: 112,
            Thickness: density.Gutter, ResetRatio: .35f)),
    width: 720, height: 104);
~~~

앱의 `Design`에 `design`을 지정하고 너비와 높이가 정해진 곳에 `panes`를 배치합니다. 손잡이 크기를 뺀 나머지 공간에서 첫 번째 영역이 차지하는 비율을 바인딩으로 주고받습니다. `Columns`는 좌우, `Rows`는 위아래를 나눕니다. 분할선 어디든 잡고 끌 수 있습니다. 포커스를 둔 뒤 방향키, Home, End를 눌러도 이동합니다. `ResetRatio`를 지정하면 두 번 클릭해 원래 비율로 돌아갑니다. [갤러리의 컨테이너 예제](../samples/Duxel.Gallery/LayoutPage.cs)에서 직접 확인할 수 있습니다.

화면을 직접 그리면 첫 컨트롤을 놓기 전에 `density.BeginRoot(ui)`를 호출합니다. 도구 모음이 창 너비를 다 쓰려면 `edgeToEdge: true`로 시작하고 내부에만 여백을 한 번 줍니다. 전체 영역을 한 번 측정해 `ui.Splitter(label, area, ref shareValue, options)`에 넘기세요. 반환값의 `First`, `Grip`, `Second`는 이번 프레임에서 쓸 좌표입니다. 커서를 옮기면 다음 줄의 시작점도 달라지므로 패널마다 해당 영역의 시작점에 제목과 본문을 맞추세요. 아이콘 명령에는 접근성 이름, 툴팁, 포커스 표시와 키보드 조작을 제공합니다. 나란히 켠 버튼, 긴 이름, 최소 창 크기, 화면 배율, 마우스 버튼을 놓은 위치까지 확인하세요.

단축키로 입력란을 열 때는 그 프레임에서 대상 위젯을 그리기 전에 `ui.RequestFocus(target)`을 호출합니다. 화면 밖에 있거나 비활성화된 입력란에는 포커스가 가지 않습니다. 검색어 원문은 유지하고 화면 표시만 바꾸려면 `UiSearchBoxOptions.DisplayTransformation`에 `UiTextDisplayEdit` 목록을 반환하는 함수를 지정하세요.

테마 선택과 화면 밀도는 따로 관리합니다. 0.7.3에서는 [ui.SystemColorScheme](../src/Duxel.Core/UiImmediateContext.cs)이 앱에서 선택한 테마와 관계없이 호스트의 현재 설정을 알려 줍니다. 호스트가 값을 제공하지 않으면 `null`입니다. 사용자가 시스템 모드를 골랐을 때 이 값을 사용하고, 명시적으로 고른 다크나 라이트는 유지하세요. 색상이 바뀔 때만 `ui.RequestTheme(design.Theme, new UiThemeTransition(center))`를 호출합니다. `center`에는 테마 버튼을 실제로 그린 영역의 중심 좌표를 전달합니다.

NuGet 패키지로 이 버전을 설치하면 `[UiFluentIcon]`에 필요한 두 아이콘 글꼴의 매핑을 자동으로 읽습니다. 특정 글꼴에 직접 지정한 `AdditionalFiles` 매핑이 있으면 그 파일을 사용합니다.

## 지정한 위치에 버튼 그리기

편집기에서 버튼의 위치와 크기를 정하고 모양도 직접 그릴 때는 [`ButtonAt`](../src/Duxel.Core/UiImmediateContext.ButtonWidgets.cs)을 사용하세요. ID는 프레임마다 같은 값을 쓰세요. 아이콘만 있는 버튼에도 화면 읽기 프로그램이 읽어 줄 이름을 지정합니다. 다음 항목을 배치할 커서 위치는 바뀌지 않습니다.

```csharp
var bounds = new UiRect(12, 12, 76, 27);
var tab = ui.ButtonAt("profile-tab", bounds, "Profiler");
var draw = ui.GetWindowDrawList();
var fill = tab.Held ? new UiColor(31, 51, 81)
    : tab.Hovered ? new UiColor(53, 83, 129) : new UiColor(43, 70, 111);
draw.AddRectFilledRounded(bounds, fill, ui.WhiteTextureId, 5, draw.GetClipRect());
if (tab.FocusVisible) draw.AddRect(bounds, new UiColor(170, 211, 255), 5, 2);
ui.DrawTextAligned(bounds, "Profiler", new UiColor(230, 237, 249),
    UiItemHorizontalAlign.Center, UiItemVerticalAlign.InkCenter, 13);
```

`tab.Activated`가 참일 때 명령을 실행하세요. 버튼을 누른 채 밖으로 이동해 놓으면 클릭이 취소됩니다. Tab으로 포커스를 옮기고 Enter를 누르거나 스페이스바를 눌렀다 놓으면 실행됩니다. 게임에서 키 입력을 받아야 할 때는 `keyboardNavigation: false`를 지정하세요. `InkCenter`는 아래로 뻗는 획을 포함해 실제로 그린 글자의 가운데를 맞춥니다. 줄 높이를 기준으로 맞추려면 `Center`를 쓰세요. 자주 바뀌는 숫자를 표시하는 `DrawTextAlignedWithShortCache`에서도 두 방식을 모두 쓸 수 있습니다.

## Material 3 필터 실행하기

```sh
dotnet run --project samples/Duxel.Material3.Sample
dotnet run --project samples/Duxel.Material3.Sample -- --dark
```

Linux에서는 글꼴 파일 경로를 옵션보다 먼저 넘깁니다. 예를 들어 `dotnet run --project samples/Duxel.Material3.Sample -- "$(fc-match -f '%{file}' sans-serif)" --dark`를 실행하세요. [화면 선언](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)과 [시작 코드](../samples/Duxel.Material3.Sample/Program.cs)를 함께 확인하세요.

## 두 세트를 함께 쓰거나 새 세트 추가하기

두 세트를 함께 쓸 때는 [이름이 겹치는 위젯에 그룹 이름을 붙이세요](dsl.ko.md#duxeldsl-사용). 필요한 그룹이 없으면 컴파일러가 해당 YAML 줄에 오류를 표시합니다.

위젯 패키지는 `[assembly: AssemblyMetadata("Duxel.Dsl.WidgetSet.Example", "Example.Controls")]`처럼 공개 정적 팩터리를 등록할 수 있습니다. 팩터리에서 `UiWidget`을 반환하는 공개 정적 메서드 중 제네릭이 아닌 메서드를 YAML에 노출합니다. YAML 속성명은 메서드의 매개변수명과 같아야 합니다. 기본값, 열거형 멤버 이름, 문자열과 하위 위젯의 목록, `bind`를 사용하는 `UiBinding<T>`, `read`를 사용하는 `Func<T>`, 이벤트 처리기 이름을 받는 `Action`을 지원합니다. 소스 생성기는 팩터리를 직접 호출하는 C# 코드를 만듭니다. [Material 팩터리 등록 코드](../src/Duxel.Material3/WidgetSet.cs)

위젯 패키지는 `AssemblyMetadata("Duxel.Dsl.Reference.<세트>.<이름>", "<네임스페이스>.<타입>")`로 상태 객체도 등록할 수 있습니다. 등록하는 클래스는 공개 클래스이며 매개변수가 없는 공개 생성자를 제공해야 합니다. YAML의 `state`에 `FilterNotifications: { type: Material.SnackbarHostState }`처럼 선언하고, 팩터리의 매개변수에 `state: { ref: FilterNotifications }`로 전달합니다. 이벤트 처리기는 생성된 `state.FilterNotifications` 속성으로 알림을 표시하거나 닫을 수 있습니다. [Material YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

앱에서 작성한 팩터리도 같은 방법으로 등록할 수 있습니다. 캐러셀 예제는 `DemoScroll`을 등록한 뒤 `DemoScroll.HorizontalViewport`에 하위 위젯 두 개와 스위치 바인딩을 넘깁니다. 바깥 영역이 움직이면 가로 위치를 실수 바인딩에 기록합니다. 갤러리의 **사용자 정의 스크롤과 캐러셀**도 같은 뷰포트를 사용하며, **YAML 소스 보기**에서 선언을 확인할 수 있습니다. 컴파일된 예제는 `dotnet run --project samples/Duxel.Material3.Sample -c Release -- --scroll-viewport`로 실행합니다. [앱의 팩터리 등록 코드](../samples/Duxel.Material3.Sample/DemoWidgetSet.cs) · [YAML 선언](../samples/Duxel.Material3.Sample/CustomCarouselViewport.duxel) · [뷰포트 구현](../samples/Shared/DemoHorizontalScroll.cs)

`DemoScroll.VerticalViewport`도 같은 방식으로 등록합니다. C#에서 `UiVerticalScrollViewport.Begin`을 호출하면 지정한 영역 안에 자식 위젯을 그리고, 세로 드래그와 휠 입력, 관성 이동을 같은 스크롤 경로로 전달합니다. `Connection`에서 이동 거리와 놓을 때의 속도를 확인하거나 일부를 사용할 수 있습니다. 자식 위젯은 `Scope.Offset`을 반영해 배치합니다. 갤러리의 **사용자 정의 세로 영역의 앱 바**에서 C#과 YAML 소스를 볼 수 있습니다. 컴파일된 예제는 `dotnet run --project samples/Duxel.Material3.Sample -c Release -- --vertical-scroll-viewport`로 실행합니다. Linux에서는 `--` 뒤 첫 인수로 설치된 글꼴 파일의 경로를 넘기고, 그다음에 `--vertical-scroll-viewport`를 지정합니다. [YAML 선언](../samples/Duxel.Material3.Sample/CustomVerticalViewport.duxel) · [뷰포트 구현](../samples/Shared/DemoVerticalScroll.cs)

`[UiDslOptions]`를 붙인 옵션 클래스에 공개 생성자가 하나 있으면 YAML 매핑으로 넘길 수 있습니다. 생성자 매개변수 이름의 첫 글자는 소문자로 적습니다. 예를 들어 `DurationSeconds`는 `durationSeconds`입니다. 리터럴, 열거형 값, 같은 특성을 붙인 다른 옵션과 옵션 배열을 넣을 수 있습니다. 배열에 넣을 옵션은 YAML 목록에 매핑으로 하나씩 적습니다. 선택 항목을 생략하면 C#의 기본값을 사용합니다. 소스 생성기는 매핑을 검사한 뒤 생성자를 직접 호출하는 코드를 만듭니다. [앱 바 옵션](../src/Duxel.Material3/AppBarMotionOptions.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

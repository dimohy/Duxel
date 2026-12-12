# Duxel 위젯 세트

[English](widget-sets.md)

| 위젯 세트 | NuGet 참조 | 위젯 팩터리와 테마 | YAML 가져오기 |
| --- | --- | --- | --- |
| Dux | 플랫폼 호스트 | `Dux` | `Dux` |
| Fluent 2 | `Duxel.Fluent2` | `Duxel.Core.Fluent`, `Duxel.Fluent2.Fluent2Theme` | `Fluent` |
| Material 3 | `Duxel.Material3` | `Duxel.Material3.Material`, `Material3Theme` | `Material` |

**C#**으로만 화면을 만들 때는 [운영체제에 맞는 호스트](getting-started-fba.ko.md)를 하나 고르세요. 공통 런타임이 함께 설치됩니다. 사용할 위젯 세트만 추가하면 됩니다. Fluent 2 아이콘 글꼴은 Fluent 2 패키지에 들어 있습니다.

**YAML**을 쓸 때는 [Duxel.Dsl](dsl.ko.md#duxeldsl-사용)이 두 호스트를 모두 가져오고 빌드할 때 하나를 선택합니다. 사용할 위젯 패키지도 같은 버전으로 추가하세요. 갤러리는 두 디자인을 모두 시연하므로 두 세트가 함께 설치됩니다.

## 0.4.772 패키지

| 용도 | 패키지 ID |
| --- | --- |
| 공통 런타임 | [`Duxel.App`](https://www.nuget.org/packages/Duxel.App/0.4.772) |
| 플랫폼 호스트 | [`Duxel.Windows.App`](https://www.nuget.org/packages/Duxel.Windows.App/0.4.772), [`Duxel.Linux.App`](https://www.nuget.org/packages/Duxel.Linux.App/0.4.772) |
| 선택형 위젯 세트 | [`Duxel.Fluent2`](https://www.nuget.org/packages/Duxel.Fluent2/0.4.772), [`Duxel.Material3`](https://www.nuget.org/packages/Duxel.Material3/0.4.772) |
| 갤러리 | [`Duxel.Gallery`](https://www.nuget.org/packages/Duxel.Gallery/0.4.772), [`Duxel.Gallery.Linux`](https://www.nuget.org/packages/Duxel.Gallery.Linux/0.4.772) |
| YAML 컴파일러 | [`Duxel.Dsl`](https://www.nuget.org/packages/Duxel.Dsl/0.4.772) |

앱의 `Design`에 `Material3Theme.Light` 또는 `Material3Theme.Dark`를 지정합니다. 색 구성표를 바꾸려면 `Material3Theme.Create`, 일부 위젯에만 테마를 적용하려면 `Material3Theme.Scope`를 쓰세요. [Material 3 구성요소와 동작](material3-coverage.ko.md)

## Fluent 2 밀도와 분할선

0.4.773 소스에 [Fluent2Density](../src/Duxel.Fluent2/Fluent2Density.cs), [Dux.SplitView](../src/Duxel.Core/UiSplitView.cs), [ui.Splitter](../src/Duxel.Core/UiImmediateContext.Splitter.cs)를 추가했습니다. 아래 예제는 이 변경이 들어 있는 빌드에서 실행하세요. 위의 0.4.772 패키지에는 이 API가 없습니다.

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

테마 선택과 화면 밀도는 따로 관리합니다. 0.4.773에서는 [ui.SystemColorScheme](../src/Duxel.Core/UiImmediateContext.cs)이 앱에서 선택한 테마와 관계없이 호스트의 현재 설정을 알려 줍니다. 호스트가 값을 제공하지 않으면 `null`입니다. 사용자가 시스템 모드를 골랐을 때 이 값을 사용하고, 명시적으로 고른 다크나 라이트는 유지하세요. 색상이 바뀔 때만 `ui.RequestTheme(design.Theme, new UiThemeTransition(center))`를 호출합니다. `center`에는 테마 버튼을 실제로 그린 영역의 중심 좌표를 전달합니다.

NuGet 패키지로 이 버전을 설치하면 `[UiFluentIcon]`에 필요한 두 아이콘 글꼴의 매핑을 자동으로 읽습니다. 특정 글꼴에 직접 지정한 `AdditionalFiles` 매핑이 있으면 그 파일을 사용합니다.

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

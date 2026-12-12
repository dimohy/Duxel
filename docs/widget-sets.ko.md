# Duxel 위젯 세트

[English](widget-sets.md)

| 위젯 세트 | NuGet 참조 | 위젯 팩터리와 테마 | YAML 가져오기 |
| --- | --- | --- | --- |
| Dux | 플랫폼 호스트 | `Dux` | `Dux` |
| Fluent 2 | `Duxel.Fluent2` | `Duxel.Core.Fluent`, `Duxel.Fluent2.Fluent2Theme` | `Fluent` |
| Material 3 | `Duxel.Material3` | `Duxel.Material3.Material`, `Material3Theme` | `Material` |

C# 앱은 Windows 또는 Linux 호스트를 참조합니다. YAML 앱의 공용 컴파일러와 호스트 패키지는 `Duxel.Dsl`입니다. 앱에서 쓸 위젯 세트만 같은 런타임 버전으로 추가하세요. Fluent 2를 기본으로 포함하던 버전에서 업그레이드할 때는 `Duxel.Fluent2` 참조를 추가하면 기존 C#의 `Fluent` 호출과 YAML의 `using: [Fluent, Dux]`를 계속 사용할 수 있습니다. Fluent 아이콘 글꼴은 Fluent 2 패키지가 제공합니다. 기존 공통 API가 사용하는 위젯 엔진과 일부 표시는 공통 런타임에 있습니다.

다음 패키지 8개의 버전은 갤러리와 같습니다. 0.4.349에서 YAML 컴파일러의 이름은 `Duxel.FluentDsl`이었습니다.

| 용도 | 패키지 ID |
| --- | --- |
| 공통 런타임 | `Duxel.App` |
| 플랫폼 호스트 | `Duxel.Windows.App`, `Duxel.Linux.App` |
| 선택형 위젯 세트 | `Duxel.Fluent2`, `Duxel.Material3` |
| 갤러리 | `Duxel.Gallery`, `Duxel.Gallery.Linux` |
| YAML 컴파일러 | `Duxel.Dsl` |

Material 3는 텍스트, 버튼과 칩 스타일, 외곽선 입력란, 스위치, 체크박스, 슬라이더, 선형·원형 진행 표시, 카드, 구분선, 모달 하단 시트를 제공합니다. 앱의 `Design`에 `Material3Theme.Light`나 `Dark`를 지정하세요. 색을 직접 정할 때는 `Material3Theme.Create`, 화면의 일부에만 테마를 적용할 때는 `Material3Theme.Scope`를 씁니다. AndroidX Compose Material 3 1.5.0의 구성요소 152개에서 확인한 스타일과 동작은 [Material 3 구현 현황](material3-coverage.ko.md)을 참고하세요.

## Material 3 필터 실행하기

```sh
dotnet run --project samples/Duxel.Material3.Sample
dotnet run --project samples/Duxel.Material3.Sample -- --dark
```

갤러리의 **Material 3 종합 예제**에서는 필터, 날짜·시간 선택, 탐색과 알림을 한 화면에서 조작할 수 있습니다. **Material 3** 아래에서 `Button`, `RangeSlider`, `TimePicker`, `PlainTooltip`처럼 위젯 이름을 골라 개별 동작을 살펴보세요. 예제를 처음 열면 시연 화면의 밝기가 갤러리 테마와 일치합니다. 시연 화면의 테마 버튼으로 밝은 테마와 어두운 테마를 비교할 수 있습니다. 각 위젯 페이지에서 사용한 API와 C# 소스를 확인할 수 있습니다. 코드뷰의 배경과 구문 색상은 갤러리 테마를 따릅니다. 독립 실행 예제에서는 위젯을 YAML 속성과 상태 바인딩으로 구성합니다. [YAML 화면](../samples/Duxel.Material3.Sample/MaterialFilters.duxel) · [C# 이벤트 처리](../samples/Duxel.Material3.Sample/Program.cs)

`UiColor` 옵션에는 `'#RRGGBB'` 또는 `'#RRGGBBAA'`처럼 따옴표로 감싼 값을 씁니다. 알파 값을 생략하면 완전히 불투명합니다. [하단 시트 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

상태 바인딩을 쓰는 시트는 `dragHandle`에 손잡이 모양을 그릴 위젯을 받습니다. `options.contentInsets`의 `left`, `top`, `right`, `bottom`으로 손잡이와 본문의 여백을 정할 수 있습니다. 드래그, 클릭, 키보드와 접근성 동작은 시트가 처리합니다.

`Surface`의 C# `Material3SurfaceOptions` 또는 YAML `options`에서 `tonalElevation`, `containerColor`, `contentColor`를 지정할 수 있습니다. 겹쳐진 표면과 상태 기반 하단 시트는 바깥에서 이어받은 높이에 각자의 색조 높이를 더합니다. 현재 테마의 `Surface` 색을 사용하는 배경에만 색조를 입힙니다. `TonalElevationScope`에 `enabled: false`를 지정하면 해당 범위의 색조 효과가 꺼집니다. 그 안에 다른 범위를 두고 다시 켤 수도 있습니다. [C# 갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

`cornerRadius`는 표면의 네 모서리를 둥글게 만들고 그 경계 안에 콘텐츠를 그립니다. 값이 0이면 직사각형입니다. `border`는 콘텐츠 위에 안쪽 테두리를 그리고, `shadowElevation`은 표면의 배치 크기를 바꾸지 않고 그림자를 그립니다. 테두리 색을 생략하면 테마의 외곽선 색을 사용합니다. [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs)

`polygon: { sides: 6 }`으로 육각형을 만들고, `rotationDegrees`로 방향을 바꿀 수 있습니다. 직접 모양을 정하려면 `polygon.vertices`에 `{ x, y }`를 순서대로 넣습니다. 좌표는 표면의 가로와 세로를 각각 0부터 1까지로 나눈 값입니다. C#에서는 `Material3SurfacePolygon`에 같은 옵션을 지정합니다. 모양에 맞춰 여백과 본문 배치를 조절하면 글자가 경계 안에 들어옵니다. [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

`corners`의 `topStart`, `topEnd`, `bottomEnd`, `bottomStart`로 네 모서리를 따로 지정합니다. 각 모서리에는 고정 반지름인 `radius`나 짧은 변의 길이에 대한 백분율인 `percent`를 씁니다. 생략한 모서리는 직각입니다. `mirrorInRightToLeft: false`로 지정하면 읽기 방향과 관계없이 시작은 왼쪽, 끝은 오른쪽에 놓입니다. 반지름의 합이 표면의 크기를 넘으면 비율을 유지해 줄입니다. C#에서는 `Material3SurfaceCorners`를 사용합니다. [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

조작할 수 있는 `Surface`에는 화면 읽기 프로그램이 읽을 `label`을 지정합니다. 표면을 눌렀을 때 동작을 실행하려면 `onClick`을 연결합니다. 동작에서 선택을 관리하려면 `selected`를 함께 바인딩하고, 표면 자체에서 값을 켜고 끄려면 `isChecked`를 바인딩합니다. `enabled: false`는 표면의 동작을 끕니다. 안쪽 버튼은 자체 동작을 처리합니다. 기본 여백은 12이며, 최소 조작 크기인 48×48을 확보하느라 생긴 공간에는 콘텐츠를 가운데에 놓습니다. 마우스를 올리거나 눌렀을 때의 효과는 표면 경계 안에 그립니다. YAML에서도 같은 이름을 씁니다. [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

조작할 수 있는 표면과 일반·아이콘·토글·플로팅 버튼에서 누름 효과가 경계 안에 퍼집니다. 가장자리 가까이를 누르면 물결이 가운데로 이동하는 모습을 볼 수 있습니다. 짧게 눌러도 물결이 끝까지 퍼집니다. 운영체제에서 동작 줄이기를 켜면 누르는 동안 색만 바뀝니다. C#과 YAML에서 같은 동작을 사용합니다. [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs)

조작할 수 있는 `Surface`와 `Label`에 같은 `UiInteractionSource`를 넘기면 표면에 마우스를 올리거나 누를 때 라벨을 표시할 수 있습니다. YAML에서는 `state` 아래에 `{ type: interactionSource }`를 선언하고 두 위젯에 `interactionSource: { ref: SummaryInteraction }`을 지정합니다. 화면 인스턴스마다 상태를 따로 관리합니다. C#에서 직접 상태를 줄 때는 `Begin`을 호출하고, 상태가 끝나면 반환받은 핸들을 해제합니다. [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

## 두 세트를 함께 쓰거나 새 세트 추가하기

한 YAML 파일에서 두 세트를 쓰려면 `using: [Fluent, Material, Dux]`를 지정합니다. 위젯 이름이 겹치면 `Fluent.Button`, `Material.Button`처럼 그룹 이름을 앞에 붙입니다. 필요한 그룹을 찾을 수 없으면 컴파일러가 해당 YAML 줄에 오류를 표시합니다.

위젯 패키지는 `[assembly: AssemblyMetadata("Duxel.Dsl.WidgetSet.Example", "Example.Controls")]`처럼 공개 정적 팩터리를 등록할 수 있습니다. 팩터리에서 `UiWidget`을 반환하는 공개 정적 메서드 중 제네릭이 아닌 메서드를 YAML에 노출합니다. YAML 속성명은 메서드의 매개변수명과 같아야 합니다. 기본값, 열거형 멤버 이름, 문자열과 하위 위젯의 목록, `bind`를 사용하는 `UiBinding<T>`, `read`를 사용하는 `Func<T>`, 이벤트 처리기 이름을 받는 `Action`을 지원합니다. 소스 생성기는 팩터리를 직접 호출하는 C# 코드를 만듭니다. [Material 팩터리 등록 코드](../src/Duxel.Material3/WidgetSet.cs)

위젯 패키지는 `AssemblyMetadata("Duxel.Dsl.Reference.<세트>.<이름>", "<네임스페이스>.<타입>")`로 상태 객체도 등록할 수 있습니다. 등록하는 클래스는 공개 클래스이며 매개변수가 없는 공개 생성자를 제공해야 합니다. YAML의 `state`에 `FilterNotifications: { type: Material.SnackbarHostState }`처럼 선언하고, 팩터리의 매개변수에 `state: { ref: FilterNotifications }`로 전달합니다. 이벤트 처리기는 생성된 `state.FilterNotifications` 속성으로 알림을 표시하거나 닫을 수 있습니다. [Material YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

앱에서 작성한 팩터리도 같은 방법으로 등록할 수 있습니다. 캐러셀 예제는 `DemoScroll`을 등록한 뒤 `DemoScroll.HorizontalViewport`에 하위 위젯 두 개와 스위치 바인딩을 넘깁니다. 바깥 영역이 움직이면 가로 위치를 실수 바인딩에 기록합니다. 갤러리의 **사용자 정의 스크롤과 캐러셀**도 같은 뷰포트를 사용하며, **YAML 소스 보기**에서 선언을 확인할 수 있습니다. 컴파일된 예제는 `dotnet run --project samples/Duxel.Material3.Sample -c Release -- --scroll-viewport`로 실행합니다. [앱의 팩터리 등록 코드](../samples/Duxel.Material3.Sample/DemoWidgetSet.cs) · [YAML 선언](../samples/Duxel.Material3.Sample/CustomCarouselViewport.duxel) · [뷰포트 구현](../samples/Shared/DemoHorizontalScroll.cs)

`DemoScroll.VerticalViewport`도 같은 방식으로 등록합니다. C#에서 `UiVerticalScrollViewport.Begin`을 호출하면 지정한 영역 안에 자식 위젯을 그리고, 세로 드래그와 휠 입력, 관성 이동을 같은 스크롤 경로로 전달합니다. `Connection`에서 이동 거리와 놓을 때의 속도를 확인하거나 일부를 사용할 수 있습니다. 자식 위젯은 `Scope.Offset`을 반영해 배치합니다. 갤러리의 **사용자 정의 세로 영역의 앱 바**에서 C#과 YAML 소스를 볼 수 있습니다. 컴파일된 예제는 `dotnet run --project samples/Duxel.Material3.Sample -c Release -- --vertical-scroll-viewport`로 실행합니다. Linux에서는 `--` 뒤 첫 인수로 설치된 글꼴 파일의 경로를 넘기고, 그다음에 `--vertical-scroll-viewport`를 지정합니다. [YAML 선언](../samples/Duxel.Material3.Sample/CustomVerticalViewport.duxel) · [뷰포트 구현](../samples/Shared/DemoVerticalScroll.cs)

`[UiDslOptions]`를 붙인 옵션 클래스에 공개 생성자가 하나 있으면 YAML 매핑으로 넘길 수 있습니다. 생성자 매개변수 이름의 첫 글자는 소문자로 적습니다. 예를 들어 `DurationSeconds`는 `durationSeconds`입니다. 리터럴, 열거형 값, 같은 특성을 붙인 다른 옵션과 옵션 배열을 넣을 수 있습니다. 배열에 넣을 옵션은 YAML 목록에 매핑으로 하나씩 적습니다. 선택 항목을 생략하면 C#의 기본값을 사용합니다. 소스 생성기는 매핑을 검사한 뒤 생성자를 직접 호출하는 코드를 만듭니다. [앱 바 옵션](../src/Duxel.Material3/AppBarMotionOptions.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

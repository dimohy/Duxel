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

# Material 3 구현 현황

[English](material3-coverage.md)

기준은 AndroidX Compose Material 3 안정판 **1.5.0**입니다. [구성요소 목록](material3-coverage.tsv)은 이 버전의 Android 소스 패키지에 포함된 공개 컴포저블 이름을 추적합니다. 안정판 패키지에 들어 있는 실험 API도 표시합니다. 폐기 예정 API만 제공하는 이름은 이후 호환 여부를 별도로 판단합니다. [AndroidX 릴리스 노트](https://developer.android.com/jetpack/androidx/releases/compose-material3#1.5.0) · [1.5.0 소스 패키지](https://dl.google.com/dl/android/maven2/androidx/compose/material3/material3-android/1.5.0/material3-android-1.5.0-sources.jar)

구성요소 이름 하나에 여러 스타일과 동작이 있을 수 있습니다. `verified`는 Duxel에서 사용하는 경로를 따라 스타일과 동작을 기준 구현과 대조하고 확인했다는 뜻입니다. `partial`은 대응하는 API가 있고 구현이나 검증이 남은 항목을 가리킵니다. `missing`은 대응하는 API를 추가해야 한다는 뜻입니다.

목록에 있는 구성요소 152개를 모두 Duxel API로 제공하며, 이 문서에서 설명하는 스타일과 동작을 확인했습니다.

| 검증 범위 | 구성요소마다 확인할 항목 |
| --- | --- |
| 스타일 | 색 역할, 모양과 크기, 타이포그래피, 밝은·어두운 테마, 대비 |
| 동작 | 포인터와 키보드, 값 변경, 전환과 입력 중 상태, 비활성화, 오른쪽에서 왼쪽으로 쓰는 언어 |
| 접근성 | 이름과 역할, 포커스와 조작, 선택·범위·팝업 상태 |
| 사용 경로 | C#과 YAML에서 바인딩과 콘텐츠 구성, Windows·Linux 갤러리, 선택형 NuGet |

갤러리에서 버튼·칩·카드·진행 표시의 기본 스타일을 비교하고, 앱 바의 메뉴와 탐색 서랍을 열 수 있습니다. 채움형과 외곽선 텍스트 필드는 같은 검색어를 편집합니다. YAML 예제에는 탭, 값 바인딩, 아이콘 열거형, 앱 바와 메뉴를 포함했습니다. [갤러리 예제](../samples/Duxel.Gallery/Material3Page.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

찾는 위젯의 이름을 [TSV](material3-coverage.tsv)의 `ReferenceComponent` 열에서 찾으세요. 같은 행의 `DuxelApi`를 [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs)에서 검색하면 실제 사용법을 볼 수 있습니다. 일부 C# 메서드는 YAML에서 부모 위젯의 옵션으로 사용합니다. [대응 관계 확인하기](duxel-agent-reference.ko.md#material-3)

[검색](#검색) · [입력란](#텍스트-입력란) · [메뉴](#선택과-메뉴) · [버튼](#버튼과-플로팅-도구-모음) · [테마](#테마와-표면) · [대화상자](#대화상자와-날짜-시간)

아래 YAML 예제는 Duxel 0.7.4에서 `using: [Material]`을 한 번 선언하고 위젯과 상태 타입을 짧은 이름으로 씁니다. [Material 3 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel) · [YAML 이름 사용법](dsl.ko.md#공통-위젯으로-시작하기)

## 칩

`AssistChip`·`ElevatedAssistChip`·`SuggestionChip`·`ElevatedSuggestionChip`은 누르면 콜백을 실행합니다. `FilterChip`·`ElevatedFilterChip`·`InputChip`은 바인딩된 불리언 값을 바꾸고 접근성 도구에 체크박스로 표시됩니다. 칩 면은 기본 32 DIP, 조작 영역은 최소 48 DIP 높이입니다. 콘텐츠가 더 높으면 면도 커집니다. 보조 칩과 제안 칩은 서로 다른 기본 글자색을 사용하고, 그림자는 입력 상태에 따라 바뀝니다.

C#에서는 `Material3ChipOptions`, YAML에서는 `options`로 활성 여부, 공유 입력 소스, 상태별 색과 테두리, 화면에 표시할 라벨과 아이콘을 지정합니다. 입력 칩의 `avatar`는 앞쪽 아이콘을 대신하며 둥글게 자릅니다. 비활성화하면 아바타가 옅어집니다. `shape`에는 둥글거나 잘린 모서리 또는 다각형을 지정하고, `shapes`에는 대기·선택·눌림에 해당하는 윤곽을 지정합니다.

앞뒤 슬롯의 표시 여부는 C#의 `LeadingContentVisible`·`TrailingIconVisible` 또는 YAML의 `leadingContentVisible`·`trailingIconVisible`에 바인딩합니다. 선택형 칩에서는 슬롯 폭과 투명도가 함께 바뀝니다. 앞쪽 슬롯의 아바타에도 같은 전환을 적용합니다. 아이콘은 크기를 유지하며, 슬롯의 읽기 방향 가장자리부터 드러나거나 가려집니다. 전환 중에 표시 여부를 다시 바꾸면 현재 폭과 투명도에서 이어집니다. 모션 줄이기를 켜면 바로 최종 상태로 바뀝니다. 인수 두 개를 받는 기존 선택형 함수는 체크 표시 공간을 고정하고, 옵션의 `showSelectionIcon`을 켠 경우에는 선택 여부에 맞춰 그 공간이 늘거나 줄어듭니다. [AndroidX 1.5.0 소스 패키지](https://dl.google.com/dl/android/maven2/androidx/compose/material3/material3-android/1.5.0/material3-android-1.5.0-sources.jar) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

## 검색

C#과 YAML에서 검색 바의 `inputField`에 사용자 지정 입력 위젯을 넣을 수 있습니다. `AppBarWithSearch`는 탐색 버튼과 작업 버튼을 배치할 `navigationIcon`, `actions`도 받습니다. 오른쪽에서 왼쪽으로 읽는 화면에서는 두 영역의 자리가 뒤집힙니다. 네 가지 확장형 모두 `expanded`의 불리언 바인딩으로 열고 닫을 수 있습니다. 배치와 닫힘 동작은 각 `Material3SearchBarState` 오버로드와 같습니다. 불리언으로 제어하는 도킹형은 같은 입력 위젯을 접힌 검색 바와 팝업 사이에서 옮기며, 주변 콘텐츠는 제자리에 둡니다. 상태를 공유하는 확장형 도킹 검색 팝업은 입력부의 실제 너비로 뜨며, 창에 남은 공간이 좁으면 결과 안에서 스크롤합니다. 결과를 열어도 주변 콘텐츠는 제자리에 있습니다. 간격을 지정할 수 있으며 Esc를 누르거나 팝업 바깥을 누르면 닫힙니다. 모션 감소를 켜면 열기와 닫기 효과를 생략합니다. 전체 화면형에도 사용자 지정 입력을 넣을 수 있습니다. 접힌 SearchBar와 네 가지 확장형 검색 바에 같은 Material3SearchBarState를 넘길 수 있습니다. 일반 전체 화면형은 입력부 자리에서 펼쳐집니다. 구획형 전체 화면은 창 전체에 배경이 서서히 나타납니다. 입력부는 가시 영역의 양옆에 8 DIP씩 남기고, 결과는 가시 영역 너비 전체를 쓸 수 있습니다. `maximumContentWidth`로 두 영역의 최대 너비를 지정할 수 있습니다. 상태를 공유하는 도킹형은 접힌 검색 바 위치에서 열립니다. 접힌 바의 너비를 상한으로 삼고, 펼쳐진 입력부의 실측 너비와 높이에 맞춰 결과를 배치합니다. 불리언 도킹형은 같은 입력부를 옮기면서 크기를 유지합니다. `popup.clippingEnabled`를 켜면 입력부와 결과를 하나의 팝업으로 가시 영역에 맞춥니다. 앵커 아래 공간이 부족하면 팝업 전체가 위로 이동하며 결과는 입력부 아래에 계속 표시됩니다. 간격이 있는 도킹형은 결과 높이에 맞춰 별도의 둥근 패널을 표시합니다. Expand와 Collapse로 목표를 바꿀 때 현재 위치에서 전환을 이어갑니다. 같은 검색어 바인딩을 넘기면 입력이 유지되고, 모션 감소를 켜면 즉시 목표 상태로 이동합니다. YAML에서는 Material.SearchBarState를 선언하고 두 위젯에 ref로 넘깁니다. 간격이 있는 도킹형에서는 입력부를 먼저 펼친 뒤 결과가 둥근 패널 안에서 미끄러져 나옵니다. 닫을 때는 결과가 입력부 쪽으로 돌아가며 사라집니다. Dux.ScrollView에도 UiScrollOptions.ReverseVertical이나 YAML의 reverseVertical을 지정할 수 있습니다. 상태를 공유하는 전체 화면 검색은 배경을 창 전체에 표시하고 입력부와 결과를 호스트가 알려 준 안전 영역 안에 배치합니다. 화면 키보드가 창을 가리는 범위가 바뀌면 결과 영역도 그에 맞게 바뀝니다. `window.collapsedShape`로 입력부의 윤곽을 지정합니다. 사용자 지정 윤곽은 확장이 절반에 이르기 전까지 바깥 표면에도 적용되며, 이후 표면은 직사각형으로 바뀝니다. `window.dismissOnBack`으로 뒤로 가기와 Esc를 설정하고, `window.dismissOnOutsidePress`로 표면 바깥을 눌렀을 때 닫을지 정합니다. 상태를 공유하는 전체 화면 검색에 닫기 버튼을 추가하려면 `window.showCloseButton`을 켭니다. `Material3SearchWindowOptions`에서 창 여백을 직접 지정하고 마우스로 뒤로 가기 미리보기를 사용할 수도 있습니다. 창의 왼쪽이나 오른쪽 가장자리에서 안쪽으로 끌면 글자 크기를 유지한 채 검색 화면이 작아집니다. 위아래 움직임은 원래 위쪽 여백을 기준으로 포인터를 따라가며, 입력부와 결과 영역의 양옆 여백은 유지됩니다. 짧게 끌고 놓으면 열린 상태로 돌아오고, 충분히 끌면 마지막 미리보기 위치에서 닫힘 전환을 이어갑니다. 확장 검색이 닫히기 시작하면 입력 조합을 끝내고, 닫히는 동안에는 펼쳐진 입력부에서 새 글자를 받지 않습니다. Windows에서는 해당 창의 화면 키보드에 숨김을 요청합니다. X11은 이벤트 스레드에서 입력 컨텍스트를 초기화하며, 확정된 글자는 기존처럼 문자 이벤트로 받습니다. Android의 시스템 제스처와 화면 키보드 콜백은 해당 플랫폼의 동작입니다. [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

Esc, 바깥 클릭, 코드에서 닫기를 요청하는 동작은 같은 닫힘 전환을 시작합니다. 닫기 요청과 같은 프레임에 문자가 들어와도 닫히는 입력란의 검색어는 바뀌지 않습니다.

전체 화면으로 펼치는 동안 입력부는 검색 표면 안에서 위치와 너비가 바뀌며, 접힌 검색 바의 높이를 유지합니다. 결과는 검색 표면의 안전 영역 너비를 사용하고 화면 키보드 위에 남은 공간에 맞춰 높이가 바뀝니다. `window.windowInsets`로 시스템 표시줄 여백을 직접 지정해도 호스트가 알려 주는 화면 키보드 여백은 결과에 반영합니다.

확장 검색 네 변형은 일반적인 열기·닫기 전환에서 위치와 크기를 실제 화면 픽셀 단위로 맞춥니다. 높이가 860픽셀이고 너비가 480 또는 900픽셀인 창에서 AndroidX 1.5.0과 대조한 결과, Windows와 Linux 모두 펼친 상태의 검색 표면, 입력부, 결과 표시 영역이 일치했습니다. 도킹형 표면의 높이는 573픽셀이었고, 간격형은 430픽셀이었습니다. 뒤로 가기 미리보기는 포인터나 터치 위치를 따라 움직입니다.

도킹형 두 종류는 펼쳐질 때 최종 높이를 잠시 넘었다가 돌아옵니다. 전체 화면형 두 종류는 검색창의 너비만 잠시 넓어지고, 바깥 면은 창 안에 머뭅니다. `Material3SearchBarState.Progress`는 계속 0과 1 사이의 값을 반환합니다. 동작 줄이기를 켜면 바로 최종 배치를 적용합니다.

확장 검색이 이미 적용한 창 여백은 결과 영역의 중첩 Scaffold에서 다시 적용하지 않습니다. 화면 키보드가 나타나거나 크기가 바뀌면 남은 여백도 함께 갱신됩니다. 터치로 연 검색창을 닫으면 입력 포커스가 해제됩니다. 키보드로 열고 닫으면 접힌 검색란에 포커스가 돌아갈 수 있습니다.

두 전체 화면형 검색창에서 입력란에 포커스가 있고 호스트가 화면 키보드의 가림 영역을 보고하면, 첫 Back은 화면 키보드에 닫기 요청을 보냅니다. 호스트가 요청을 받으면 검색어와 입력 포커스를 유지합니다. 가장자리에서 뒤로 스와이프하는 도중 키보드가 사라져도 검색창은 열린 상태를 유지합니다. Back으로 검색창 닫기를 켜 둔 경우에는 키보드가 계속 떠 있어도 Back을 한 번 더 누르면 검색창이 접힙니다. 검색창 닫기를 꺼 두어도 Back으로 키보드를 내릴 수 있습니다. 도킹형 두 종류는 Back 닫기가 켜져 있으면 첫 Back에 검색창이 닫힙니다.

일반 전체 화면 검색이 열리고 닫히는 동안, 기본 설정에서는 검색 표면 바깥이 어두워지지 않습니다. 배경을 어둡게 하려면 YAML의 `window.surface.scrimColor`나 C#의 `Material3SearchWindowOptions.Surface.ScrimColor`를 지정하세요. 간격이 있는 도킹형은 기본으로 테마의 가림막 색을 사용합니다.

상태를 공유하는 검색란은 접힌 상태에서 하드웨어 키와 한글 조합을 받고, 펼쳐진 입력란에서 화면 키보드를 요청합니다. 작업 표시줄에서 직접 연 키보드는 Windows가 계속 표시할 수 있습니다. `options.suggestionsAvailableLabel`로 펼친 검색란의 접근성 상태 문구를 지정합니다.

바깥 클릭으로 닫는 설정을 켜면 가림막이 없는 도킹 검색은 팝업 바깥을 누르는 순간 닫히기 시작합니다. `popup.focusable`이 `false`이면 같은 클릭으로 팝업 뒤의 버튼도 누를 수 있습니다. 가림막이 있는 간격형에서는 가림막 위에서 손을 뗄 때 팝업이 닫힙니다.

Duxel은 포커스를 받은 검색란을 Windows 텍스트 서비스에 `Search` 입력 유형으로 전달합니다. 화면 키보드를 표시할지와 어떤 배열을 쓸지는 Windows가 결정합니다. 전체 화면형 두 종류와 도킹형 두 종류 모두 한 줄 검색란에서 Windows 터치 키보드의 돋보기 키를 누르면 현재 검색어를 제출합니다. 기본 설정에서는 키를 누를 때마다 `onSearch`를 한 번 호출합니다. [Windows 터치 키보드 입력 유형](https://learn.microsoft.com/en-us/windows/apps/develop/input/use-input-scope-to-change-the-touch-keyboard)

펼친 검색창을 닫으면 결과에 포커스가 있어도 닫히기 시작할 때 검색란의 입력 세션을 종료합니다. 열린 검색창을 화면에서 제거할 때도 입력 세션을 종료합니다. 바인딩된 검색어는 유지됩니다.

전체 화면형은 `window`, 도킹형은 `popup`에서 화면 캡처 정책을 설정합니다. C# 속성은 `SecurePolicy`, YAML 속성은 `securePolicy`입니다. 기본값 `Inherit`는 상위 창의 정책을 따릅니다. Windows 10 버전 2004 이상에서는 `SecureOn`으로 펼친 검색창을 캡처에서 제외하거나, 상위 창이 캡처에서 제외된 상태에서도 `SecureOff`로 검색창의 캡처를 허용할 수 있습니다. 정책이 다르면 별도 네이티브 창을 사용하며 닫히는 동안에도 설정을 유지합니다. 이 정책은 펼친 검색창과 배경을 어둡게 하는 영역에 적용됩니다. 접힌 검색란을 포함해 다른 곳에 표시한 내용은 해당 창의 정책을 따릅니다. Linux X11에서 검색창만 캡처에서 제외하도록 요청하면 해당 검색창을 표시하기 전에 요청을 거부합니다. [Android 팝업 옵션](https://developer.android.com/reference/kotlin/androidx/compose/ui/window/PopupProperties) · [Android 대화상자 옵션](https://developer.android.com/reference/kotlin/androidx/compose/ui/window/DialogProperties) · [Windows 캡처 정책](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setwindowdisplayaffinity)

인라인 `DockedSearchBar`는 입력부와 구분선, 결과를 한 표면에 놓습니다. 열면 100ms 뒤부터 주변 콘텐츠가 밀려납니다. 별도의 높이 상한을 지정하지 않으면 스크롤할 수 있는 결과 영역은 창 높이의 ⅔까지 펼쳐집니다. 상태를 공유하는 `ExpandedDockedSearchBar`와 `ExpandedDockedSearchBarWithGap`은 입력부와 결과를 합친 높이를 각각 창 높이의 ⅔와 ½까지 허용합니다. 기본 배치에서는 입력부의 자리를 유지합니다. Windows와 X11에서 팝업이 창의 콘텐츠 영역을 넘어가면 별도 팝업 창을 사용합니다. 기본 캡처 정책에서는 배경 가림막을 상위 창 안에 그립니다. 별도 팝업을 지원하지 않는 호스트에서는 창 가장자리에서 잘라 표시합니다. 작업 영역이나 화면 키보드 때문에 결과 영역이 줄어들면 보이는 높이에 맞춰 스크롤합니다. 공통 `surface.shape`, `surface.resultsShape`, `window.collapsedShape`에 `cutCorners: true`를 주면 모서리를 직선으로 자릅니다. 결과 패널의 그림자에도 적용됩니다. 창에서 뒤로 가기를 하면 포커스 위치와 관계없이 열린 인라인 검색 중 가장 위에 있는 검색이 닫힙니다. 검색 안에 포커스가 있을 때는 Esc로도 닫을 수 있습니다. 모달 화면이 위에 열려 있으면 그 화면에서 뒤로 가기를 먼저 처리합니다. 확장 팝업을 열면 기본적으로 입력부에 포커스가 갑니다. `popup.focusable: false`를 지정하면 키보드 포커스는 기존 요소에 남고 결과는 포인터로 선택할 수 있습니다. `popup.dismissOnBack`과 `popup.dismissOnOutsidePress`로 뒤로 가기와 바깥 클릭에 따른 닫힘을 설정합니다. 간격형 팝업에 배경 가림막이 있으면 간격이나 조작할 수 없는 결과를 눌러 닫을 수 있습니다. 결과 버튼을 누르면 버튼의 동작을 실행합니다. 짧은 결과 목록은 내용 높이로 표시합니다. 팝업의 최소 높이 240은 창과 화면 맞춤 범위에 맞춰 줄어듭니다. 입력부 옆에 닫기 버튼을 추가하려면 `popup.showCloseButton`을 켭니다.

`ScrollableSearchAppBar`에 `AppBarWithSearch`를 넣으면 검색 바가 움직일 수 있는 동안 본문보다 먼저 스크롤 입력을 받습니다. `reverseLayout: true`에서는 목록 아래에서 시작하고, 목록도 같은 스크롤 입력을 받습니다. 목록이 더 움직일 수 없을 때 아래로 당긴 나머지 거리만큼 검색 바가 다시 나타납니다. 검색 바가 화면 밖으로 이동해도 검색어는 유지됩니다. 드래그를 놓을 때의 위치에 따라 감속 뒤 어디에 멈출지 결정합니다. `options.canScroll`로 검색 바를 움직일 수 있는지 정하고 `options.scrollOffset`을 바인딩하거나 `options.state`를 넘겨 검색 바 위치를 읽습니다. `options.contentPosition`은 목록 위치를 제어합니다. 검색 바와 목록을 따로 배치할 때는 `ConnectSearchAppBar`와 `SearchAppBarScrollView`에 같은 `Material3SearchBarScrollBehavior`를 넘깁니다. YAML의 타입 이름은 `Material.SearchBarScrollBehavior`입니다. [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

일반 전체 화면과 도킹형 검색의 기본 배경색은 `SurfaceContainerHigh`입니다. 구획형 전체 화면은 창에 `SurfaceContainerLow`, 입력부 뒤에 `SurfaceContainerHigh`를 적용합니다. 사용자 지정 입력부는 자체 배경을 그릴 수 있습니다. 일반 전체 화면과 입력부에 붙는 도킹형은 결과 앞에 `Outline` 색의 1 DIP 구분선을 그립니다. 두 표면이 분리된 도킹형은 기본 간격이 2 DIP이며, 뒤쪽에 테마의 가림막 색을 불투명도 32%로 표시합니다. 도킹형에는 `Material3SearchSurfaceOptions`를, 전체 화면형에는 `Material3SearchWindowOptions.Surface`를 넘겨 표면을 꾸밀 수 있습니다. 색조 높이는 테마의 `Surface` 색을 쓰는 표면에 적용합니다.

접힌 검색 바와 확장형 검색에 `Material.SearchInputField`를 넣을 수 있습니다. `Material3SearchInputOptions`에서 초점을 받았을 때, 초점이 없을 때, 비활성 상태일 때의 배경·글자·안내 문구·검색 및 지우기 아이콘 색을 각각 지정합니다. 읽기 전용으로 설정하거나 커서와 선택 영역, 검색어 앞뒤에 붙는 문구의 색을 정할 수도 있습니다. 앞뒤 문구의 위치는 읽는 방향에 맞춰 바뀝니다. 운영체제의 고대비 색이 우선합니다. `AppBarWithSearch`의 `colors`에서 스크롤 전후의 검색란과 앱 바 배경을 각각 지정하고, 탐색 아이콘과 작업 아이콘의 색을 따로 정합니다. 두 옵션을 C#과 YAML에서 사용할 수 있습니다. LeadingContent와 TrailingContent에 앱이 만든 위젯을 넣으면 읽는 방향에 따라 위치가 바뀝니다. 뒤쪽 위젯을 지정하면 기본 지우기 버튼 자리를 대신합니다. InputRules와 DisplayGrouping은 C#과 YAML에서 사용할 수 있습니다. C#에서는 InputTransformation과 DisplayTransformation으로 편집과 표시를 직접 제어할 수 있습니다. Enter를 누르면 저장된 검색어를 전달하고, 편집 화면과 접근성 선택 위치는 표시 형식을 따릅니다. PlaceholderContent, PrefixContent, SuffixContent에는 안내 문구와 검색어 앞뒤에 표시할 위젯을 넣습니다. 검색어가 비어 있으면 안내 위젯을 표시하고, 너비가 좁아 앞뒤 위젯을 온전히 표시할 수 없으면 해당 장식을 숨기고 검색어를 편집할 공간을 확보합니다. LineLimits를 지정하면 정한 줄 수까지 입력란이 커지고, 그 이상은 안에서 세로로 스크롤합니다. Windows와 Linux의 여러 줄 검색에서는 Enter로 줄을 바꾸고 Ctrl+Enter로 검색합니다. Android 화면 키보드 옵션과 호스트별 IME 동작은 별도 확인 항목입니다. [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

독립형 `SearchBar`는 `surface.shadowElevation`만 지정해도 알약형 모서리와 테마의 `SurfaceContainerHigh` 색을 유지합니다. `surface.containerColor`, `surface.corners`, `surface.polygon`으로 접힌 표면을 꾸밀 수 있습니다. 직각 모서리를 원하면 빈 `corners` 객체를 지정합니다. 표면이 테마의 `Surface` 색을 사용할 때 색조 높이를 적용합니다. 도킹형 결과는 실제로 그려진 검색란 표면의 위치와 너비를 기준으로 열립니다. [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

간격이 있는 `ExpandedDockedSearchBarWithGap`은 색조 높이 값에 관계없이 입력부와 결과 패널에 지정한 배경색을 그대로 표시합니다. 팝업 안에 배치한 Material 표면은 팝업의 색조 높이를 물려받습니다. 입력부와 결과가 한 표면을 쓰는 `ExpandedDockedSearchBar`는 배경이 테마의 `Surface` 색일 때 바깥 표면에도 색조 높이를 적용합니다.

간격형에서는 결과가 미끄러져 나오는 순간 패널에 지정한 배경색이 보입니다. 패널 안의 검색 결과는 서서히 나타나고 사라집니다.

C#의 `Material3SearchInputOptions.TextStyle`이나 YAML의 `options.textStyle`로 한 줄·여러 줄 검색란의 글자 스타일을 지정할 수 있습니다. 검색어와 문자열로 지정한 안내 문구, 접두사, 접미사에 적용됩니다. 위젯으로 넣은 요소는 각자의 글자 스타일을 따릅니다. 기본값은 `BodyLarge`입니다.

검색어의 서식만 바꾸려면 C#의 `EditorTextStyle`이나 YAML의 `options.editorTextStyle`을 사용하세요. Material 입력란과 같은 글꼴, 문단, 줄바꿈 설정을 받습니다. 안내 문구와 접두사·접미사는 `TextStyle`을 따릅니다. 도킹 검색과 전체 화면 검색을 펼쳤을 때도 같은 설정이 적용됩니다.

C#의 `Material3AppBarWithSearchOptions`와 YAML의 `AppBarWithSearch.options`로 내용 여백, 창 인셋, 검색란 모서리나 다각형, 색조 높이와 그림자 높이를 지정합니다. 기본 검색란 높이는 56 DIP이고 위아래 여백은 각각 4 DIP입니다. 검색란은 배정된 영역 가운데에 놓이며 공간이 넓을 때는 720 DIP까지 늘어납니다. 검색 앱 바의 기본 배경이 불투명하면 바깥쪽에, 투명하면 검색란 표면에 높이를 적용합니다. 앱 바와 확장형 검색은 같은 `Material3SearchBarState`로 입력란 위치를 공유합니다. 전체 화면 검색은 확장 화면의 테마에 따라 닫히며, 그동안 앱 바 입력란을 숨깁니다. [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

C#에서는 `Material3SearchInputOptions.ScrollState`에 `UiTextScrollState`를 넘깁니다. YAML에서는 `type: TextScrollState`로 상태를 선언하고 `options.scrollState`에서 참조합니다. 한 줄 검색란은 가로 위치를, 여러 줄 검색란은 세로 위치를 알려 줍니다. 배치가 끝나면 `Offset`, `MaximumOffset`, `ViewportSize`에서 현재 위치, 이동 한계, 표시 영역의 크기를 읽을 수 있습니다. `ScrollTo`를 호출하면 다음 편집기 프레임에서 이동 범위 안의 위치를 적용합니다. [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

검색란은 포커스를 받거나 활성 상태가 바뀌면 설정한 배경색으로 전환합니다. 이때 Material의 `FastEffects` 스프링을 사용합니다. `AppBarWithSearch`는 본문과 겹치기 시작하면 바깥쪽 배경색을 `DefaultEffects`로 바꾸고 안쪽 검색란의 배경색은 즉시 바꿉니다. 호스트가 모션 감소를 알리면 두 색 모두 즉시 바뀝니다. C#에서는 `Material3SearchInputOptions.InteractionSource`에 `UiInteractionSource`를 넘깁니다. YAML에서는 `type: interactionSource`로 선언한 값을 `options.interactionSource`에서 참조합니다. 검색란은 포인터가 위에 있거나 눌린 상태, 포커스 상태를 이 소스에 알립니다. 화면에서 빠지거나 해제되면 자신이 알린 상태만 정리합니다. [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

C#에서 `Corners` 또는 `Polygon`을, YAML에서 `options.corners` 또는 `options.polygon`을 지정하면 검색란 배경과 포커스 테두리의 모양을 바꿀 수 있습니다. 모서리 이름은 읽는 방향을 따릅니다. 다각형 꼭짓점은 검색란 너비와 높이에 대한 비율로 지정하며, 오른쪽에서 왼쪽으로 읽는 화면에서는 좌우가 뒤집힙니다. 편집 영역과 주변 버튼은 기존 배치를 따릅니다.

두 입력란과 검색 바에 같은 `Material3SearchBarState`를 넘깁니다. 진행률이 2%를 넘고 IME 조합이 끝나면 포커스를 옮깁니다. Tab은 포커스만 옮깁니다. 클릭이나 ↓, 또는 포커스가 있는 검색어가 길어지면 결과가 열립니다. Num Lock이 꺼져 있으면 숫자 키패드의 ↓도 쓸 수 있습니다. 펼친 입력란에서 ↓를 누르면 화면에 보이는 결과 가운데 입력란 아래의 위치를 비교해 포커스를 옮깁니다. 결과가 아직 나타나는 중이면 포커스를 받을 수 있는 결과가 보일 때 이동합니다. 그 전에 다른 곳으로 포커스를 옮기거나 글자 조합을 시작하면 이동 요청이 취소됩니다. 검색을 닫아도 검색어는 유지됩니다. 같은 검색어 바인딩을 쓰고 전환 중 검색어 값이 그대로라면 커서와 선택 범위도 이어집니다. 전환한 입력란은 그 위치를 자신의 표시 형식에 맞춰 보여 줍니다. 후보를 고를 때는 기존 검색어와 포커스를 유지합니다. 확정한 글자는 검색어에 넣고, 입력란을 닫은 뒤 도착한 확정값은 버립니다. 확정 입력과 Enter가 함께 들어오면 검색을 제출하거나 줄을 바꾸지 않습니다. 키보드로 조작했다면 접힌 입력란으로 포커스가 돌아오고, 터치로 열었다면 입력 포커스를 해제합니다. YAML에서는 각 입력란에 `state: { ref: SearchTransition }`을 지정합니다. [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

`Material3SearchBarState.SnapTo(fraction)`은 검색창을 0에서 1 사이의 위치에 고정합니다. 그동안 결과의 투명도는 계속 전환됩니다. 0.02 이하에서는 접힌 입력란을 표시하고, 그보다 크면 펼친 입력란을 사용할 수 있습니다. `CaptureSnapshot()`은 검색창 위치와 결과의 불투명도를 함께 저장합니다. `Restore(snapshot)`은 두 값을 복원하고 `Expand()`나 `Collapse()`를 호출할 때까지 유지합니다. UI 스레드에서 `ExpandAsync()`나 `CollapseAsync()`를 기다리면 위치와 불투명도가 목표 값에 도달한 뒤 후속 작업을 실행할 수 있습니다. 토큰을 취소하면 현재 프레임의 값을 유지합니다. YAML의 액션 처리기에서도 같은 메서드를 호출합니다. [AndroidX SearchBarState](https://developer.android.com/reference/kotlin/androidx/compose/material3/SearchBarState)

C#에서는 검색 상태나 창·팝업 옵션에 `Material3SearchMotionOptions`를 지정하고, YAML에서는 `window.motion` 또는 `popup.motion`을 사용합니다. 검색 화면의 펼침과 닫힘은 `expand`, `collapse`에 지정합니다. 여백이 있는 도킹 검색과 컨테이너형 전체 화면 검색에서는 결과의 불투명도도 `contentFadeIn`, `contentFadeOut`으로 따로 조절할 수 있습니다. 각 전환에 `spring: { dampingRatio: 0.9, stiffness: 300 }` 또는 `{ durationSeconds: 0.4, easing: Linear }`처럼 시간을 지정합니다. 시간을 지정한 전환에는 `delaySeconds`로 지연 시간을 주거나 `curve`에 3차 베지어 곡선을 넘길 수 있습니다. C#에서는 여러 단계의 전환에 `Keyframes`도 쓸 수 있습니다. 창·팝업에 지정한 단계만 우선 적용하며, 나머지는 검색 상태나 Material 기본 설정을 따릅니다. 모션 줄이기를 켜면 즉시 목표 상태로 이동합니다. [AndroidX SearchBarState](https://developer.android.com/reference/kotlin/androidx/compose/material3/SearchBarState)

기본 지우기 버튼을 누르면 검색어와 입력기가 아직 조합 중인 글자를 함께 지웁니다. 검색란에 포커스가 남아 바로 다시 입력할 수 있습니다.

`SearchInputField`의 IME 동작은 `Search`입니다. `onSearch`를 호출할 때는 바인딩에서 현재 검색어를 읽을 수 있으며, 같은 동작에서 확정한 IME 입력도 반영됩니다. 제출한 뒤에는 입력란에 포커스를 유지하고, 검색창을 닫을 시점은 앱에서 정합니다. 한 줄 검색란에서 Enter는 검색어를 제출합니다. 여러 줄 검색란에서 Enter는 줄을 바꾸고, Ctrl+Enter나 호스트가 전달한 별도의 IME 동작으로 검색어를 제출합니다. X11에서는 XIM이나 IBus가 검색 동작을 전달할 수 있습니다. C#의 `KeyboardOptions` 또는 YAML의 `options.keyboardOptions`를 사용하면 `onSearch`보다 먼저 실행할 동작을 추가하거나 `onSearch`를 대신할 수 있습니다. [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel) · [AndroidX SearchBarDefaults](https://developer.android.com/reference/kotlin/androidx/compose/material3/SearchBarDefaults)

C#의 `KeyboardOptions.SubmittedQuery`나 YAML의 `options.keyboardOptions.submittedQuery`를 별도의 문자열 상태에 연결하면 콜백이 실행되기 전에 제출한 검색어를 받을 수 있습니다. 호스트가 입력기의 별도 검색 명령을 전달하면 커서에서 조합 중인 글자도 제출한 검색어에 포함됩니다. 사용자는 조합을 계속할 수 있고 편집 바인딩은 글자를 확정할 때 갱신됩니다. [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

`SearchInputField`에서도 일반 입력란과 같은 키보드 배열과 포커스 옵션을 지정할 수 있습니다. `Uri`처럼 다른 배열을 요청해도 키보드 동작은 검색으로 유지됩니다.

Linux의 X11에서는 입력기가 XIM을 통해 `XF86Search` 키 심볼을 보내면 별도 검색 명령으로 처리합니다. [XIM 프로토콜](https://xorg.freedesktop.org/archive/X11R7.7/doc/libX11/XIM/xim.html)

검색 화면을 펼치거나 접는 중에 방향을 바꾸면 현재 위치와 속도를 이어받습니다. `SearchBarState.IsAnimating`은 검색 화면 자체가 움직이는 동안 참입니다. 간격이 있는 결과 패널은 슬라이드와 페이드를 별도로 마칩니다. 검색 화면이 10%를 넘겨 펼쳐지면 결과 패널은 전체 결과 높이의 절반을 물리 픽셀 단위로 이동합니다. [AndroidX SearchBarState](https://developer.android.com/reference/kotlin/androidx/compose/material3/SearchBarState)

## 구분선과 탭, 탐색

`HorizontalDivider`와 `VerticalDivider`는 부모가 크기를 제한할 때 가로 또는 세로로 사용할 수 있는 길이를 채웁니다. 세로 구분선을 행 높이에 맞추려면 행의 높이를 지정합니다. 기본 선은 두께 1 DIP와 `OutlineVariant` 색을 사용합니다. C#의 `Material3DividerOptions` 또는 YAML의 `options`로 길이, 두께, 색을 지정할 수 있습니다. 두께를 0으로 두면 화면 배율이 바뀌어도 한 픽셀로 그립니다. [AndroidX 구분선](https://developer.android.com/develop/ui/compose/components/divider) · [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

기본·보조 탭 행과 두 스크롤 탭 행에서 C#은 `Material3TabItem[]`, YAML은 `items`로 항목을 구성합니다. `selected`에 null을 허용하는 문자열 상태를 연결하고 항목마다 고유한 `value`와 접근성 도구가 읽을 `label`을 지정합니다. `symbol`은 기본으로 이름 위에 표시됩니다. `leadingIcon: true`로 읽는 방향의 이름 앞에 놓거나 `iconOnly: true`로 화면에 아이콘만 표시할 수 있습니다. 키보드로 이동할 때는 비활성 탭을 건너뜁니다. 고정 행은 너비를 고르게 나누고, 이름이 길면 탭 너비에 맞춰 줄을 나눕니다. 스크롤 행은 항목마다 필요한 너비를 확보하고 포커스가 이동하면 해당 탭을 화면에 표시합니다.

`textContent`로 기본 아이콘 배치에 원하는 라벨 위젯을 넣을 수 있습니다. 탭 안쪽 전체에 위젯을 배치하려면 `content`를 사용합니다. 두 경우 모두 접근성 이름은 `label`입니다. `selectedContentColor`와 `unselectedContentColor`로 선택 전후의 색을 지정하고, `interactionSource`로 누름·호버·포커스 상태를 읽을 수 있습니다. [C# 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

`Material.Tab`과 `Material.LeadingIconTab`은 단독으로도 사용할 수 있습니다. `selected`에 불리언 상태를 연결하고 `onClick`에서 앱의 선택을 바꿉니다. 포인터, 키보드, 접근성 도구로 탭을 선택할 수 있습니다. 아이콘을 라벨 위에 배치한 탭은 72단위 높이를 기준으로 라벨의 글자 기준선에 맞춰 배치합니다. 아이콘을 라벨 앞에 두거나 아이콘과 라벨 중 하나만 표시할 때는 48단위가 기준입니다. 타이포그래피 글꼴을 설정하면 라벨에 Title Small 스타일을 적용합니다. [C# 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

기본 탭의 선택 표시기는 탭 내용에 너비를 맞추며, 공간이 충분하면 최소 24단위를 확보합니다. 보조 탭의 표시기는 3단위 높이로 탭 너비 전체를 채웁니다. 스크롤 탭 행은 기본으로 양끝에 52단위씩 여백을 두고, 각 탭의 너비를 최소 90단위로 잡습니다. C#에서는 `Material3TabRowScrollOptions`로, YAML에서는 `scroll.edgePadding`과 `scroll.minimumTabWidth`로 바꿀 수 있습니다. 선택이 바뀌면 스크롤 범위가 허용하는 만큼 그 탭을 가운데로 옮깁니다. 키보드 포커스만 옮길 때는 선택값을 유지합니다. [AndroidX Material 3 1.5.0 소스](https://dl.google.com/dl/android/maven2/androidx/compose/material3/material3-android/1.5.0/material3-android-1.5.0-sources.jar)

스크롤 탭 행은 사용 가능한 전체 너비를 채웁니다. 모든 탭이 들어가는 경우에도 각 탭은 필요한 너비를 유지하고 읽기 시작점에 맞춰 배치됩니다. 접근성 도구로 가로 스크롤을 하거나, 선택을 유지한 채 화면 밖 탭을 표시할 수 있습니다. `scroll.showEdgeActions`와 `scroll.showOverlayScrollbar`를 켜면 데스크톱용 양끝 메뉴와 오버레이 스크롤바를 각각 사용할 수 있습니다.

`scroll.offset`을 바인딩하면 탭 행의 시작점에서 잰 스크롤 위치를 읽고 바꿀 수 있습니다. 시작점은 읽기 방향을 따릅니다. `maximumOffset`, `viewportWidth`, `isAnimating`은 이동 범위와 화면에 보이는 너비, 전환 상태를 알려 줍니다. 선택을 바꾸면 테마의 DefaultSpatial 스프링으로 이동합니다. 위치를 직접 쓰거나 마우스로 스크롤하면 전환이 멈춥니다. 모션 줄이기가 켜져 있거나 `animateSelection: false`를 지정하면 범위 안의 목표 위치로 바로 이동합니다. [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

`scroll.animatedTarget`에 널 허용 실수를 바인딩하면 탭 선택을 유지하면서 지정한 위치까지 스크롤할 수 있습니다. 탭 행은 요청을 받은 뒤 값을 비우므로 같은 위치를 다시 요청할 수 있습니다. 모션 줄이기가 켜져 있으면 범위 안의 목표 위치로 바로 이동합니다.

탭을 가로로 쓸면 탭 행이 움직입니다. 손을 뗀 뒤에는 관성으로 스크롤하다가 이동 한계에서 멈춥니다. 행을 다시 터치하면 관성 스크롤이 멈춥니다. 모션 줄이기를 켜거나 `scroll.touchFling: false`를 지정하면 손을 뗀 위치에서 바로 멈춥니다.

네 탭 행 모두 C#에서 `Material3TabRowAppearance`, YAML에서 `appearance`를 받습니다. `containerColor`는 행의 배경색을, `contentColor`는 탭의 라벨과 아이콘 색을 정합니다. `dividerColor`와 `indicatorColor`로 기본 구분선과 선택 표시기의 색을 바꿀 수 있습니다. 숨기려면 `showDivider` 또는 `showIndicator`를 끕니다. `matchIndicatorContent`와 `indicatorHeight`는 표시기의 너비 기준과 높이를 지정합니다. `divider`에 넣은 위젯은 행 너비에 맞춰 배치하고, `indicator` 위젯은 선택 표시기의 전환을 따라 움직입니다. 두 슬롯은 표시용으로 사용하며 각 위젯에서 색을 직접 지정할 수도 있습니다. [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

`Material3TabIndicatorLayout.Calculate`로 표시기 배치를 지정할 수 있습니다. YAML에서는 `Material.TabIndicatorLayout`을 참조 상태로 선언해 `appearance.indicatorLayout`에 넘깁니다. 계산 함수에는 선택한 탭의 인덱스, 각 탭의 위치와 콘텐츠 너비, 행과 뷰포트의 크기, 기본 표시기 영역이 전달됩니다. 행의 읽기 시작점이 기준인 사각형을 반환하고, 표시기를 숨기려면 `null`을 반환합니다. `Animate`를 켜면 표시기의 시작 위치와 너비가 테마의 스프링을 따라 바뀝니다. [C# 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

C#과 YAML에서 `Material3NavigationItem`으로 `NavigationBar`와 `NavigationRail`의 항목을 구성합니다. `AlwaysShowLabel: false`를 지정하면 선택한 항목에만 이름이 나타납니다. 아이콘은 중앙과 이름 위쪽 사이를 이동하고 선택 표시의 너비도 함께 바뀝니다. `IconOnly`를 켠 항목은 아이콘을 중앙에 두고 화면 읽기 도구에는 `Label`로 지정한 이름을 전달합니다. `SelectedSymbol`로 선택할 때 다른 아이콘을 표시하고, `Material3NavigationItemColors`로 아이콘·글자·선택 표시의 색을 정합니다. `UiInteractionSource`로 포인터와 포커스 상태를 읽을 수 있습니다. 모션 줄이기를 켜면 선택에 따른 배치가 즉시 반영됩니다. [AndroidX 탐색 바 항목](https://developer.android.com/reference/kotlin/androidx/compose/material3/NavigationBarItem.composable) · [AndroidX 탐색 레일 항목](https://developer.android.com/reference/kotlin/androidx/compose/material3/NavigationRailItem.composable) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

아이콘 항목이 들어간 기본 `NavigationBar`는 사용 가능한 너비를 항목에 고르게 나누고 항목 사이를 8 DIP 띄웁니다. C#의 `IconContent`와 `SelectedIconContent` 또는 YAML의 `iconContent`와 `selectedIconContent`에 사용자 정의 아이콘을 지정할 수 있습니다. 현재 아이콘의 크기에 맞춰 선택 표시와 이름을 배치합니다. 아이콘이 높아지면 탐색 바도 커질 수 있고, 이름이 항목 너비를 넘으면 줄을 바꿉니다.

C#의 `Material3NavigationBarOptions` 또는 YAML의 `options`로 탐색 바의 배경색, 콘텐츠 색, 색조 높이, 창 여백을 지정합니다. 기본 배경색은 `SurfaceContainer`이며, 항목을 배치할 때 창의 왼쪽·오른쪽·아래쪽에 있는 시스템 바 영역을 비워 둡니다. `windowInsets`에 여백을 직접 지정할 수 있고 `{}`를 쓰면 여백을 적용하지 않습니다. 배경은 여백 영역까지 채웁니다. 배경색이 테마의 `Surface`와 같으면 색조 높이에 따라 테마의 표면 색조를 섞습니다. `content`에 넣은 위젯은 콘텐츠 색을 이어받습니다. 탐색 항목은 선택·선택 해제·비활성 상태에 지정된 색을 사용합니다. [AndroidX NavigationBar](https://developer.android.com/reference/kotlin/androidx/compose/material3/NavigationBar.composable) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

`ShortNavigationBar`의 기본 배경색은 `SurfaceContainer`입니다. 항목을 배치할 때 창의 왼쪽·오른쪽·아래쪽에 있는 시스템 바만큼 여백을 둡니다. 탐색 항목을 담는 행의 높이는 기본 64 DIP이며 콘텐츠가 높으면 행도 커집니다. C#의 `Material3ShortNavigationBarOptions` 또는 YAML의 `options`로 배경색과 콘텐츠 색, 창 여백을 정할 수 있습니다. `windowInsets: {}`를 쓰면 시스템 바 여백 없이 배치합니다. 직접 넣은 `content`는 콘텐츠 색을 이어받습니다. 아이콘이 이름 위에 놓이는 항목은 선택 표시 여백을 먼저 확보한 뒤 아이콘 크기를 잽니다. [AndroidX ShortNavigationBar](https://developer.android.com/reference/kotlin/androidx/compose/material3/ShortNavigationBar.composable) · [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

짧은 탐색 바에 위젯을 직접 넣으려면 C#에서 위젯 배열을 넘기거나 YAML에 `children`을 지정합니다. `EqualWeight`는 사용 가능한 너비를 고르게 나눕니다. `Centered`는 항목이 3·4·5·6개일 때 각각 전체 너비의 60·70·80·90%부터 배치합니다. 너비가 더 필요한 항목은 균등 배치 너비까지 늘리고, 항목 전체는 가운데에 둡니다. 7개 이상이면 전체 너비를 사용합니다. 위젯을 반환하는 `ShortNavigationBarItem`에는 선택 상태와 클릭 동작, 아이콘과 선택적인 `labelContent`를 지정합니다. `options.iconOnly`는 화면에서 이름을 숨기고 접근성 이름은 유지합니다. `options.colors.selectedStartLabel`로 아이콘이 이름 앞에 오는 항목의 선택된 글자색을 지정할 수 있습니다. [AndroidX ShortNavigationBarItem](https://developer.android.com/reference/kotlin/androidx/compose/material3/ShortNavigationBarItem.composable) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

기본 `NavigationRail`의 배경색은 `Surface`입니다. 높이가 제한된 레이아웃에서는 할당된 높이를 채우고, 창의 위쪽·아래쪽·읽기 시작 방향에 있는 시스템 바 영역을 비워 둡니다. 공간이 충분하면 콘텐츠 너비는 최소 80 DIP입니다. C#의 `Material3NavigationRailOptions` 또는 YAML의 `options`로 배경색과 콘텐츠 색, 창 여백을 정하고 탐색 항목 위에 `header`를 넣을 수 있습니다. 상단 위젯은 콘텐츠 색을 이어받으며, 상단 버튼의 동작은 탐색 항목 선택과 별도로 처리합니다. `windowInsets: {}`를 쓰면 시스템 바 여백을 적용하지 않습니다. 탐색 항목 목록 대신 `content`로 직접 만든 위젯을 넣을 수 있습니다. [AndroidX NavigationRail](https://developer.android.com/reference/kotlin/androidx/compose/material3/NavigationRail.composable) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

기본 탐색 레일은 C#과 YAML에서 설정한 일반 아이콘과 선택 아이콘의 실제 크기를 사용합니다. 이름이 있는 항목에서는 아이콘 너비에 32 DIP, 높이에 8 DIP를 더해 선택 표시를 그립니다. 아이콘 전용 항목에서는 양쪽 치수에 각각 32 DIP를 더하고 항목 경계 안에 그립니다. 이름은 아이콘 아래에 표시하며, 선택에 따라 아이콘 크기가 바뀌면 항목 크기를 다시 계산하고 너비가 작은 항목을 가운데에 맞춥니다.

기본 탐색 바와 레일에 항목을 직접 넣으려면 C#에서 위젯 배열을 넘기거나 YAML에 `children`을 지정합니다. `NavigationBarItem`은 고정 너비 위젯과 8 DIP 간격을 뺀 공간을 고르게 나눕니다. `NavigationRailItem`은 4 DIP 간격을 두고 가운데에 배치합니다. 레일의 상단 위젯은 탐색 그룹 밖에서 별도의 동작을 수행합니다. 각 항목에는 호출자가 관리하는 `selected` 바인딩과 `onClick` 동작, 사용자 지정 `icon`, 선택적인 `labelContent`를 지정합니다. C#의 `Material3NavigationItemOptions` 또는 YAML의 `options`로 색을 정하거나, 선택한 항목에서만 이름을 보이게 하거나, 아이콘만 표시할 수 있습니다. [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

C#의 `Material3NavigationItem.LabelContent` 또는 YAML의 `labelContent`에 위젯을 넣으면 탐색 바나 레일의 이름 자리에 표시됩니다. 위젯은 항목의 기본 글자 스타일과 색을 이어받습니다. 이름을 숨겨도 위젯 크기는 배치에 반영하고, 기본 탐색 바와 레일에서는 이름의 투명도가 바뀔 때 위젯 전체에 같은 효과를 적용합니다. 화면 읽기 도구는 `Label`을 읽으며 아이콘과 이름을 누르면 같은 항목이 선택됩니다.

`Material3NavigationItem`을 사용하는 `ShortNavigationBar`는 기본으로 아이콘을 라벨 위에 놓습니다. `IconPosition`을 `Start`로 지정하면 읽는 방향에 맞춰 라벨 앞에 놓습니다. `WideNavigationRail`은 `expanded` 바인딩으로 접고 펼칩니다. 레일의 너비, 항목 간격, 아이콘과 라벨 위치가 함께 바뀌며 선택 상태와 접근성 식별자는 유지합니다. 항목별로 `IconPosition`을 지정해 위치를 고정할 수도 있습니다. C#과 YAML에서 같은 옵션을 사용합니다. [짧은 탐색 바 항목](https://developer.android.com/reference/kotlin/androidx/compose/material3/ShortNavigationBarItem.composable) · [넓은 탐색 레일 항목](https://developer.android.com/reference/kotlin/androidx/compose/material3/WideNavigationRailItem.composable)

일반 넓은 탐색 레일은 최소 너비와 최대 너비를 DefaultSpatial 스프링으로 따로 움직입니다. 라벨이나 헤더를 실측해 넓어지는 범위를 제한하고, 항목 간격은 4 DIP에서 0까지 별도로 움직입니다. 배치할 때 너비와 간격을 화면 픽셀 단위로 맞춥니다. 전환 방향을 바꾸면 표시 중인 너비에서 이어집니다.

`WideNavigationRail`과 `ModalWideNavigationRail`에 위젯을 직접 넣으려면 C#에서 배열을 넘기거나 YAML에 `children`을 지정합니다. `WideNavigationRailItem`에는 `railExpanded` 바인딩, 선택 상태와 클릭 동작을 연결합니다. 접었을 때는 아이콘이 이름 위에, 펼쳤을 때는 읽는 방향의 이름 앞에 놓입니다. `options.iconPosition`으로 위치를 고정할 수 있습니다. C#의 `Material3WideNavigationRailOptions` 또는 YAML의 `options`로 헤더, 창 여백, 콘텐츠 여백, 세로 정렬, 색상과 모서리를 설정합니다. 모달은 표면색과 배경 가림색, 펼쳤을 때 헤더 위쪽 여백을 따로 지정할 수 있습니다. 레일을 접거나 모달로 열어도 같은 위젯 인스턴스를 사용합니다. 레일을 접거나 펼칠 때 이름은 서서히 사라지고, 위치를 옮긴 뒤 다시 나타납니다. 아이콘이 이름 위에 있으면 Label Medium, 이름 앞에 있으면 Label Large를 사용합니다. C#의 `IconOnly` 또는 YAML의 `options.iconOnly`를 켜면 아이콘과 둥근 선택 표시가 항목 가운데에 놓이며 접근성 이름은 유지됩니다. 위젯을 직접 넣는 모달 레일은 창이 충분히 넓으면 콘텐츠에 맞춰 220~360 DIP를 차지합니다. `width`로 너비를 지정할 수 있습니다. 창이 낮아 항목이 한 화면에 다 들어가지 않으면 모달 안에서 스크롤할 수 있습니다. `hideOnCollapse: true`일 때는 패널에서 시작해 창 가장자리 쪽으로 가로로 끌면 모달을 닫을 수 있습니다. 터치로 끌 수 있으며, `allowMouseBackGesture`를 켜면 마우스로도 끌 수 있습니다. 세로 정렬을 `Center`로 지정하면 창의 시스템 영역을 피한 레일 안에서 항목 묶음을 가운데에 놓습니다. 접어도 남는 모달 레일에서는 열기 버튼과 탐색 항목에 같은 창 여백을 적용합니다. 호스트가 화면 키보드에 가려진 영역을 보고하면 펼쳐진 모달의 조작 요소도 보이는 영역 안에 배치합니다. [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

이름을 표시하는 넓은 레일 항목에는 C#의 `IndicatorPadding` 또는 YAML의 `options.indicatorPadding`으로 선택 표시 안쪽 여백을 지정할 수 있습니다. 접힌 상태는 `collapsed`, 펼친 상태는 `expanded`에 지정하고, 생략한 상태는 Material 기본값을 사용합니다. `left`와 `right`는 읽기 시작과 끝 방향을 뜻합니다. 여백은 아이콘 위치와 함께 움직입니다. 아이콘을 이름 위에 고정하면 접힌 상태의 여백을, 이름 앞에 고정하면 펼친 상태의 여백을 유지합니다. 아이콘만 표시하는 항목은 전용 선택 표시를 사용합니다. 이름 앞에 아이콘을 놓는 항목은 `SelectedStartLabel`로 선택 글자색을 따로 지정할 수 있습니다. [AndroidX 넓은 레일 항목](https://developer.android.com/reference/kotlin/androidx/compose/material3/WideNavigationRailItem.composable)

짧은 탐색 바와 넓은 탐색 레일도 `IconContent`와 `SelectedIconContent`의 실제 크기로 선택 표시와 이름 위치를 계산합니다. 이름 앞에 놓는 아이콘은 실제 너비만큼 공간을 차지하고, 이름 위에 놓는 아이콘은 실제 높이와 선택 표시의 여백을 반영합니다. 균등 배치와 가운데 배치 모두 선택 아이콘이 바뀌면 항목을 다시 측정합니다.

`Material3ShortNavigationBarArrangement.EqualWeight`는 사용할 수 있는 너비를 항목에 균등하게 나눕니다. `Centered`는 항목을 가운데 모으고 라벨이 긴 항목에 더 많은 공간을 줍니다. YAML에서는 `arrangement: Centered`로 지정합니다. 라벨이 할당된 너비를 넘으면 줄을 바꾸고 가장 높은 항목에 행 높이를 맞춥니다. `Material3NavigationItem`을 쓰는 `ModalWideNavigationRail`을 열면 펼쳐진 항목이 모달에 표시됩니다. 선택은 바인딩에 유지하며 `dismissOnEscape`와 `lightDismiss`로 Esc 키와 바깥 영역을 눌렀을 때 닫을지 정합니다. 모달 레일을 접으면 기본으로 96 DIP 너비의 레일이 보입니다. 열기 버튼으로 펼치면 모달 안으로 초점이 이동하고, 닫으면 열기 버튼으로 돌아옵니다. `hideOnCollapse: true`를 지정하면 닫았을 때 레일을 숨깁니다. Windows와 Linux에서는 `dismissOnBack`으로 뒤로 가기 키와 Alt+왼쪽 화살표의 동작을 정합니다. [짧은 바 배치](https://developer.android.com/reference/kotlin/androidx/compose/material3/ShortNavigationBarArrangement) · [모달 넓은 레일](https://developer.android.com/reference/kotlin/androidx/compose/material3/ModalWideNavigationRail.composable)

창의 왼쪽이나 오른쪽 끝에서 안쪽으로 끌면 모달 레일과 서랍이 닫히는 모습을 미리 볼 수 있습니다. 조금만 끌고 놓으면 원래대로 돌아오고, 더 멀리 끌면 닫힙니다. 레일이나 서랍이 있는 쪽에서 끌면 표면이 넓어지고, 반대쪽에서는 좁아집니다. 안쪽 내용은 읽기 방향과 관계없이 가로세로 비율을 유지합니다. 터치는 기본으로 지원합니다. 항목 목록을 받는 모달 레일이나 모달 서랍 시트에서 C# 또는 YAML의 `allowMouseBackGesture: true`를 지정하면 마우스도 쓸 수 있습니다. 동작 줄이기를 적용하면 크기는 그대로 두고 닫기만 실행합니다. Duxel은 창 안에서 제스처 진행률을 계산하며 Android는 시스템 뒤로 가기 콜백으로 진행률과 닫기 신호를 전달합니다. [Android 예측형 뒤로 가기](https://developer.android.com/develop/ui/compose/system/predictive-back)

## 아이콘과 배지

`Icon`은 Material 심벌, 컴파일된 아이콘 페인터, 비트맵, SVG를 그립니다. `Material3IconOptions.Tint`를 지정하면 사용자 지정 페인터, 비트맵, SVG의 색을 바꾸면서 원본의 투명도를 유지합니다. 색을 지정하지 않으면 주변 콘텐츠 색을 따릅니다. `PreserveSourceColors`를 켜면 원본 색을 사용합니다. 실행 중 색을 바꾸려면 C#의 `TintProvider`나 YAML의 `tintProvider: { read: ArtworkTint }`를 사용하세요. YAML에서 `ArtworkTint`는 `color` 상태로 선언합니다. 비트맵과 SVG는 색을 바꿔도 같은 텍스처를 사용합니다. 기본 크기는 원본 크기이며, 원본 크기가 없는 페인터에는 24 DIP 정사각형을 사용합니다. 사용자 지정 페인터의 원본 크기는 `intrinsicSize`로 지정할 수 있습니다. `size`를 지정하면 가로세로 비율을 유지한 채 정사각형에 맞춥니다. `ContentDescription`은 화면 읽기 도구에 아이콘의 설명을 전달합니다. 장식용 아이콘은 설명을 생략합니다. [AndroidX Icon](https://developer.android.com/reference/kotlin/androidx/compose/material3/Icon.composable) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

호스트 실행 전에 파일 경로로 아이콘을 만들 때는 뷰를 생성하기 전에 `UiImageTexture.ImageDecoder`에 `WindowsUiImageDecoder.Shared` 또는 `LinuxUiImageDecoder.Shared`를 지정합니다. SVG를 벡터로 그리려면 YAML에 `Material.SvgDocument` 입력을 선언하고 생성된 뷰 팩터리에 SVG 문서를 전달합니다.

YAML에서는 `symbol`, 비트맵 `path`, `document: { ref: Artwork }` 중 하나를 지정합니다. `options.contentDescription`, `options.tint`, `options.preserveSourceColors`로 설명과 색을 정합니다. SVG를 쓸 때는 `state`에 `Artwork: { type: SvgDocument }`를 선언하고, 앱에서 불러온 `IUiGpuSvgDocument`를 생성된 `Create(inputArtwork: ...)`에 넘깁니다. 뷰를 폐기한 뒤 SVG 문서 소유자를 해제합니다. [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

`Badge()`는 지름 6 DIP의 점을 그립니다. 문구나 위젯을 넣은 배지는 최소 16 DIP이며 내용이 크면 함께 커집니다. C#의 `Material3BadgeOptions`나 YAML의 `options`로 배경과 내용의 색을 지정합니다. `BadgedBox`는 대상 위젯의 위쪽 끝에 배지를 겹쳐 표시합니다. 오른쪽에서 왼쪽으로 읽는 화면에서는 배지가 반대쪽에 붙고, 대상 위젯의 크기는 유지됩니다. [AndroidX 배지](https://developer.android.com/develop/ui/compose/components/badges) · [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

탭이나 탐색 항목의 C# `IconContent` 또는 YAML `iconContent`에 `BadgedBox`를 넣을 수 있습니다. 탭, 탐색 바, 탐색 레일은 배지가 항목의 위쪽과 읽기 방향의 끝쪽을 넘지 않도록 위치를 조정합니다. 항목의 접근성 이름과 선택 동작은 라벨을 사용합니다. 선택한 탐색 항목에 별도 아이콘을 표시하려면 C#의 `SelectedIconContent`나 YAML의 `selectedIconContent`를 지정합니다.

탭 행의 높이를 고정하면 표시와 선택에 같은 영역을 사용합니다. 글자 크기를 키워 옆 탭의 라벨이 여러 줄로 바뀌어도 배지가 달린 아이콘은 자기 탭의 가운데에 놓입니다.

`BadgedBox`의 레이아웃 크기는 대상 위젯으로 정합니다. 부모가 더 큰 영역을 요구하면 대상 위젯은 측정한 크기를 유지하며 가운데에 놓입니다. 배지의 최대 너비와 높이는 부모의 제약을 따릅니다. 부모의 최소 너비가 배지보다 크면 배지 배치 영역만 넓어지고 배지는 원래 크기로 읽기 방향의 시작 쪽에 놓입니다. 부모의 최소 높이는 배지 높이에 영향을 주지 않습니다.

`BadgedBox`는 영역 안에서의 위치를 반영해 대상 위젯의 글자 기준선을 부모에 전달합니다. C#의 `Row`에서는 `CrossAxisAlignment: UiCrossAxisAlignment.FirstBaseline` 또는 `LastBaseline`을, YAML에서는 `crossAxisAlignment: FirstBaseline` 또는 `LastBaseline`을 사용합니다. Material 글자 스타일과 Windows·Linux의 기본 직접 텍스트 렌더러에서 여러 줄을 정렬할 수 있습니다. 배지의 문구는 행의 기준선에 영향을 주지 않습니다.

## 카드

`Card`, `ElevatedCard`, `OutlinedCard`는 콘텐츠를 표시하고, C#이나 YAML에서 `onClick`을 지정하면 카드 전체를 눌러 동작을 실행할 수 있습니다. 카드와 안쪽 버튼은 키보드나 접근성 도구로 각각 조작할 수 있습니다. `enabled: false`로 카드 동작을 끄거나 `options.enabledState`에 상태를 연결합니다. `Material3CardOptions`로 색·윤곽·테두리·그림자 높이를 정합니다. 그림자는 마우스 올림, 포커스, 눌림, 공유한 드래그 상태에 따라 바뀝니다. [AndroidX 카드](https://developer.android.com/develop/ui/compose/components/card) · [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

콘텐츠에서 제목과 배치를 직접 정하려면 `content`만 전달할 수 있습니다. 이 방식으로 클릭형 카드를 만들 때는 접근성 도구에서 읽을 이름을 `label`에 지정합니다. 기본 안쪽 여백은 없으며 `options.padding`으로 설정할 수 있습니다. `options.cutCorners`를 켜면 지정한 모서리를 직선으로 자릅니다. 표면색을 쓰는 카드는 상위 Material 표면의 색조 높이를 따릅니다. 포커스는 기본적으로 카드 면에 색을 겹쳐 표시하며, 리플 테마에서 초점 테두리를 선택할 수 있습니다.

## 텍스트 입력란

Material 텍스트와 여러 줄 입력란에서 마지막 줄의 범위에는 줄 끝 공백도 포함합니다. 오른쪽에서 왼쪽으로 읽는 입력란에 시작 정렬을 적용하면 공백이 왼쪽으로 이어지고 첫 커서 위치는 오른쪽 가장자리에 유지됩니다. 공백과 문장 부호만 있는 줄의 방향이 오른쪽에서 왼쪽으로 결정될 때도 같은 방식으로 배치합니다.

채움형·외곽선형 입력란과 보안 입력란 앞뒤에 접두·접미 문구나 아이콘을 둘 수 있습니다. 지우기 버튼처럼 조작이 필요한 위젯은 `leadingContent`나 `trailingContent`에 넣습니다. `Material3TextFieldOptions`로 라벨을 입력란 안쪽, 외곽선의 틈, 입력란 위에 배치하고 라벨이 작아지기 전과 후의 정렬을 각각 지정합니다. 위쪽 라벨을 시작 방향으로 정렬하면 입력란 가장자리에서 4 논리 단위를 띄웁니다. 아이콘 순서와 입력 글자의 정렬은 읽기 방향을 따릅니다. 바인딩과 접근성 도구에는 입력값만 전달합니다.

라벨의 위치와 글자 크기는 Material의 FastSpatial 스프링을 따라 바뀝니다. 라벨과 배경, 테두리 색은 Oklab 색 공간에서 FastEffects 스프링으로 전환합니다. 입력란을 비활성화하면 테두리는 즉시 바뀌고 라벨과 배경색은 서서히 바뀝니다. 빈 입력란에 포커스가 들어오면 접두·접미 문구보다 안내 문구가 천천히 나타납니다. YAML의 `options.reducedMotion`이나 C#의 `ReducedMotion`을 켜면 전환이 즉시 끝납니다. 운영체제의 모션 줄이기와 고대비 설정도 따릅니다. [AndroidX 입력란 소스](https://android.googlesource.com/platform/frameworks/support/+/43a3dc60a427d3fffa9cbc3f83e5f9a1c5cec29a/compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/internal/TextFieldImpl.kt)

테마에서 BodyLarge에 지정한 글자색은 힌트와 접두·접미 문구에 적용됩니다. 입력란 아래 안내 문구는 BodySmall 서식을 쓰며, BodySmall에 색을 지정하지 않으면 BodyLarge의 색을 물려받습니다. 두 서식에 모두 색이 있으면 라벨 크기가 바뀌는 정도에 따라 색도 바뀝니다. 한 서식에만 색이 있으면 포커스에 따라 색을 전환하면서, 색이 빠진 쪽에는 입력란의 라벨 색을 씁니다.

값이 비어 있고 포커스가 없어 라벨이 펼쳐진 상태에서는 숨겨진 접두·접미 문구의 자리도 편집 영역으로 씁니다. 문구가 나타나면 남은 너비를 기준으로 글자를 그리고 클릭 위치와 줄바꿈을 계산합니다.

기본 채움형은 모든 상태에서 `SurfaceContainerHighest`를 쓰고, 기본 외곽선형은 배경이 투명합니다. C#의 `ColorStyle: Material3TextFieldColorStyle.Tonal` 또는 YAML의 `options.colorStyle: Tonal`로 AndroidX의 톤을 입힌 팔레트를 선택합니다. 라벨을 안쪽에 배치하려면 `LabelPosition: Inside`를 지정합니다. 톤을 입힌 채움형은 `SurfaceContainer` 배경을 쓰고 밑줄을 생략합니다. 외곽선형은 `OnPrimary` 배경과 `OutlineVariant` 테두리를 씁니다. 두 형태 모두 오류가 생기면 `ErrorContainer`를 씁니다. 선택 영역은 `Primary` 색을 불투명도 40%로 표시합니다. [채움형 기본값](https://developer.android.com/reference/kotlin/androidx/compose/material3/TextFieldDefaults) · [외곽선형 기본값](https://developer.android.com/reference/kotlin/androidx/compose/material3/OutlinedTextFieldDefaults)

C#에서 `LabelPosition: Material3TextFieldLabelPosition.None`을, YAML에서 `options: { labelPosition: None }`을 지정하면 화면에서 라벨을 숨기고 스크린 리더가 읽는 이름은 유지합니다. 라벨이 없는 입력란에 맞춰 안쪽 여백을 적용하고, 외곽선 위쪽을 끊김 없이 그립니다. 입력값이 비어 있으면 포커스를 받기 전에도 안내 문구가 보이고, 접두사와 접미사도 계속 표시합니다. 여러 줄 입력란과 보안 입력란에도 적용됩니다. [AndroidX 입력란 기본값](https://developer.android.com/reference/kotlin/androidx/compose/material3/TextFieldDefaults)

`LabelContent` 또는 YAML의 `options.labelContent`로 라벨 자리에 위젯을 넣을 수 있습니다. 라벨 위젯은 기존 라벨과 같이 위치와 글자 크기가 바뀝니다. 외곽선의 틈은 위젯 크기에 맞추고 접근성 이름에는 `label` 문자열을 사용합니다. C#의 `LabelMinimizedProgress` 또는 YAML의 `options.labelMinimizedProgress`를 실수 상태에 연결하면 펼친 상태(0)부터 접힌 상태(1)까지 화면에 적용된 값을 읽을 수 있습니다.

C#의 `Material3TextFieldOptions.SupportingContent` 또는 YAML의 `options.supportingContent`로 네 가지 입력란 아래에 위젯을 넣을 수 있습니다. 안내 문자열 `supportingText`와 위젯 중 하나를 지정하세요. 입력란 너비 안에서 위쪽에 4단위, 좌우에 16단위의 여백을 둡니다. 일반 텍스트는 Body Small 글자 스타일과 입력란의 안내 문구 색을 따르며, 버튼 같은 위젯은 자체 접근성 역할과 동작을 유지합니다. [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

입력란 안쪽의 안내 문구, 접두사, 접미사 자리에도 장식 위젯을 넣을 수 있습니다. C#에서는 `PlaceholderContent`, `PrefixContent`, `SuffixContent`를, YAML에서는 `options.placeholderContent`, `options.prefixContent`, `options.suffixContent`를 지정합니다. 장식 위젯은 기존 안내 문구와 접사의 표시 전환을 따릅니다. 안내 위젯이 높으면 화면에 보이는 동안에만 입력란이 커집니다. 여러 줄 입력란에서 편집할 수 있는 높이는 설정한 줄 수에 따릅니다. `placeholder`의 문자열은 접근성 안내로 유지합니다. 접두사와 접미사는 읽는 방향에 맞춰 배치하고, 공간이 부족하면 생략해 입력할 자리를 확보합니다. [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

C#의 `Colors`나 YAML의 `options.colors`로 포커스, 대기, 비활성화, 오류 상태의 색을 각각 지정합니다. `Cursor`, `ErrorCursor`, `SelectionBackground`는 커서와 선택 영역의 색을 지정합니다. C#의 `InvalidState` 또는 YAML의 `options.invalidState: { bind: Invalid }`를 연결하면 같은 입력란에서 오류 표시를 켜고 끌 수 있습니다. 오류 상태는 접근성 도구에도 전달하며 입력값과 포커스는 유지합니다. [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

C# 옵션에 `Enabled = false`를 지정하거나 YAML에서 `options.enabled: false`를 쓰면 입력란을 비활성화합니다. 앱 실행 중에 입력 가능 여부를 바꾸려면 C#의 `EnabledState` 또는 YAML의 `options.enabledState: { bind: CanEdit }`에 상태를 연결합니다. 입력란을 비활성화하면 편집 포커스가 해제되고 입력란 안의 버튼도 비활성화됩니다. 입력값은 유지되며 다시 활성화하면 포커스를 주고 편집할 수 있습니다.

입력 영역의 안쪽 여백은 C#의 `Material3TextFieldOptions.ContentPadding` 또는 YAML의 `options.contentPadding: { start: 28, top: 16, end: 16, bottom: 12 }`로 정합니다. 시작과 끝은 읽기 방향을 따릅니다. 아이콘이 있으면 아이콘 영역의 너비를 먼저 확보하고, 그 안에 있는 여백만큼 인접한 여백에서 뺍니다. 공간이 좁으면 입력 영역을 확보하도록 여백을 줄입니다. `Corners`로 모서리 크기를 각각 지정하고, `CutCorners`로 모서리를 직선으로 자르거나 `Polygon`으로 윤곽을 지정할 수 있습니다. 일반 입력란과 비밀번호 입력란 모두 이 모양을 배경과 밑줄 또는 테두리에 적용합니다. 윤곽선 입력란은 라벨이 올라가는 위치의 테두리를 비워 둡니다. [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel) · [AndroidX 입력란 기본값](https://developer.android.com/reference/kotlin/androidx/compose/material3/TextFieldDefaults)

`TextField`와 `OutlinedTextField`에서 C#의 `LineLimits: new(MinLines: 2, MaxLines: 4)` 또는 YAML의 `options.lineLimits: { minLines: 2, maxLines: 4 }`로 여러 줄 입력을 켭니다. 너비에 맞춰 줄을 바꾸고 지정한 줄 수까지 높이가 늘어납니다. 줄 수를 넘기면 입력란 안에서 스크롤합니다. `maxLines`를 생략하면 배치가 허용하는 높이까지 늘어납니다. 아이콘 버튼과 키보드, 접근성 도구는 같은 편집기와 바인딩을 사용합니다. Duxel의 기본 입력란과 두 보안 입력란은 한 줄로 동작합니다. [입력란 소스](../src/Duxel.Material3/TextFields.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

Material의 한 줄 입력란과 검색란은 붙여넣은 CR과 LF를 바인딩 값에 유지합니다. 화면에서는 CR을 너비가 없는 문자로, LF를 공백으로 표시합니다. 복사와 접근성 도구에는 화면에 표시한 값을 전달합니다. 보안 입력란은 가림 모드에서 줄바꿈도 가리며, 표시 모드에서도 값을 클립보드나 접근성 도구로 내보내지 않습니다.

여러 줄로 설정한 `TextField`, `OutlinedTextField`, `SearchInputField`도 CRLF와 단독 CR을 바인딩 값과 클립보드에 유지합니다. 화면에서는 LF에서만 새 줄을 시작하고 CR은 공백 너비로 배치합니다. CRLF 바로 뒤에서 Backspace를 누르면 LF만 지워집니다.

여러 줄을 허용하는 입력란과 검색란은 IME에서 조합 중인 글자의 줄 수도 높이에 반영합니다. 조합을 취소하면 확정된 텍스트의 높이로 돌아갑니다. 입력을 확정하면 바인딩 값과 접근성 도구에 전달하는 텍스트를 갱신합니다.

C#의 `KeyboardOptions` 또는 YAML의 `options.keyboardOptions: { imeAction: Next }`로 입력란의 키보드 동작을 지정합니다. `Next`와 `Previous`는 키보드 탐색 순서에 따라 포커스를 옮깁니다. `Done`은 입력란의 포커스를 유지하면서 호스트에 화면 키보드를 닫아 달라고 요청합니다. `OnAction`(YAML에서는 `onAction`)은 바인딩 값이 갱신된 뒤 실행합니다. 이어서 기본 동작도 실행하려면 `PerformDefaultAction`을 켭니다. C#에서는 `HandleAction` 콜백 안에서 기본 동작을 실행할지 결정할 수도 있습니다. 여러 줄 입력란에서 물리 키보드의 Enter는 줄바꿈을 입력합니다. 호스트에서 별도의 IME 동작을 전달하면 입력란에 설정한 동작을 실행합니다. 화면 키보드의 버튼과 표시 여부는 호스트에 따라 달라집니다. [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel) · [AndroidX 키보드 동작](https://developer.android.com/develop/ui/compose/text/user-input)

편집 가능한 Material 입력란은 포커스를 받으면 화면 키보드를 열어 달라고 요청합니다. 터치했을 때만 요청하려면 C#에서 `ShowKeyboardOnFocus = false`를 지정하거나 YAML의 `options.keyboardOptions` 아래에 `showKeyboardOnFocus: false`를 적습니다. `KeyboardType`(YAML에서는 `keyboardType`)에 `Email`, `Phone`, `Number`, `Decimal` 등을 지정하면 입력 목적에 맞는 키보드 배열을 요청합니다. 보안 입력란은 비밀번호 입력을 요청하며, `Number`를 지정하면 숫자 비밀번호 입력을 요청합니다. Windows는 포커스를 받은 입력란의 유형을 전달받아 터치 키보드의 표시 여부와 배열을 결정합니다. X11 세션에서 IBus를 선택하고 libibus 1.5.29 이상이 설치돼 있으면 입력 목적과 자동 대문자·교정 설정(`Capitalization`, `AutoCorrectEnabled`)을 IBus에 전달합니다. 실제 적용 방식은 선택한 입력 엔진에 따라 달라집니다. 그 밖의 X11 세션에서는 XIM을 사용합니다. 입력값을 제한하려면 입력 규칙을 사용합니다. [AndroidX KeyboardOptions](https://developer.android.com/reference/kotlin/androidx/compose/foundation/text/KeyboardOptions) · [Windows 입력 범위](https://learn.microsoft.com/en-us/windows/desktop/api/inputscope/nf-inputscope-setinputscope) · [IBus 입력 목적과 힌트](https://ibus.github.io/docs/ibus-1.5/ibus-ibustypes.html)

C#의 `InputRules`나 YAML의 `options.inputRules`에서 새 문자를 유니코드 문자와 숫자 또는 숫자로 제한할 수 있습니다. 언어 설정과 무관하게 대문자나 소문자로 바꿀 수도 있습니다. C#에서는 옵션의 `InputTransformation`으로 편집 뒤의 값과 선택 범위를 지정하거나 `null`을 반환해 편집을 거부할 수 있습니다. 입력 규칙을 먼저 적용하고 콜백을 실행합니다. 키보드, 붙여넣기, 입력기에서 글자 확정, 잘라내기와 삭제, 접근성 도구의 편집에 같은 규칙을 적용합니다. 앱에서 바인딩 값을 직접 바꾸면 입력 규칙을 거치지 않습니다. 실행 취소와 다시 실행은 이전에 받아들인 값을 복원합니다. [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

입력란의 상호작용을 관찰하려면 C#의 `Material3TextFieldOptions.InteractionSource`에 `UiInteractionSource`를 지정합니다. YAML에서는 `interactionSource` 타입의 상태를 선언하고 `options.interactionSource: { ref: ReferenceCodeInteraction }`으로 연결합니다. `Active`와 `Changed`로 포인터가 올라온 상태, 누름, 키보드 포커스를 확인할 수 있습니다. 입력란을 처음 터치하면 누름이 먼저 반영되고, 손을 뗄 때 포커스가 반영됩니다. `Begin(UiInteraction.Focus)`를 호출하면 실제 키보드 포커스를 옮기지 않고 포커스가 있는 모양을 미리 볼 수 있습니다. 반환된 핸들을 해제하면 미리 보기가 끝납니다. [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel) · [AndroidX TextField](https://developer.android.com/reference/kotlin/androidx/compose/material3/TextField.composable)

C#의 `Material3TextFieldOptions.TextStyle` 또는 YAML의 `options.textStyle`에서 입력 글자의 크기, 줄 높이, 굵기, 자간과 색을 지정할 수 있습니다. 채움형·외곽선형 입력란과 비밀번호 입력란에 적용됩니다. 지정하지 않은 값은 상위 글자 서식과 테마에서 가져옵니다. 라벨, 앞뒤 문구와 자리 표시자는 테마 서식을 사용합니다. [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

한 줄과 여러 줄 입력란 모두 IME로 조합 중인 글자까지 포함해 묶음 구분과 표시 변환을 적용합니다. 예를 들어 두 글자씩 묶을 때 `AB12`의 `A` 뒤에서 `XYZ`를 조합하면 `AX-YZ-B1-2`로 보입니다. 조합을 확정할 때까지 바인딩에는 `AB12`가 유지됩니다. 후보 창 위치와 조합 밑줄은 화면에 표시된 글자를 따르고, 접근성 도구에는 확정된 텍스트 `AB-12`가 전달됩니다. 글자를 선택하고 조합을 시작하면 화면에서 그 선택 범위가 조합 문자열로 바뀝니다. 조합을 취소하면 선택한 글자와 범위가 돌아오고, 확정하면 선택한 부분만 입력값에서 바뀝니다.

입력란마다 `UiTextInputLayoutState`를 하나씩 지정하면 최신 배치 결과를 읽을 수 있습니다. YAML에서는 `type: TextInputLayoutState`로 상태를 선언하고 `options.textLayoutState`에서 참조합니다. 배치가 바뀌면 `Result`가 먼저 갱신되고 C#의 `OnTextLayout` 콜백이나 YAML의 `options.onTextLayout`에 지정한 동작이 실행됩니다. 결과에는 텍스트와 표시 영역의 크기, 화면에 표시되는 줄, 기준선, UTF-16 오프셋이 담깁니다. 운영체제에서 커서 좌표를 얻을 수 있으면 `TryGetCaretX`로 입력란 안의 가로 위치를 읽습니다. 비밀번호 입력란도 좌표와 오프셋만 제공합니다. [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

입력란 안을 스크롤하려면 `Material3TextFieldOptions.ScrollState`에 `UiTextScrollState`를 지정합니다. YAML에서는 `Dux.TextScrollState` 참조를 선언하고 `options.scrollState: { ref: NotesScroll }`로 연결합니다. `ScrollTo`는 입력값을 바꾸지 않고 한 줄 입력란에서는 가로로, 여러 줄 입력란에서는 세로로 이동합니다. 상태 객체에서 적용된 위치와 최대 이동 거리, 표시 영역의 크기를 논리 단위로 읽을 수 있습니다. 키보드로 커서를 움직이면 입력란이 커서를 따라 스크롤하고, 텍스트가 짧아지면 이동할 수 있는 범위도 줄어듭니다. 화면에 올라온 입력란마다 상태 객체를 하나씩 지정합니다. [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel) · [AndroidX Material 3 소스](https://dl.google.com/dl/android/maven2/androidx/compose/material3/material3-android/1.5.0/material3-android-1.5.0-sources.jar)

한 줄과 여러 줄 `TextField` 및 `OutlinedTextField`에서 `DisplayGrouping: new(GroupSize: 4, Separator: "-")` 또는 YAML의 `options.displayGrouping: { groupSize: 4, separator: '-' }`를 지정하면 네 글자마다 붙임표를 표시합니다. 원본에 줄바꿈이 있으면 다음 줄에서 다시 글자 수를 셉니다. 좌우 화살표로 구분 기호의 양쪽에 커서를 놓을 수 있으며, 두 위치는 원본에서 같은 곳을 가리킵니다. 마우스로 누르면 가까운 쪽에 커서를 놓습니다. 구분 기호 앞에서 Delete를 누르면 원본이 그대로 유지되고, 뒤에서 누르면 다음 원본 글자가 지워집니다. C#의 `DisplayTransformation` 콜백에서는 원본의 UTF-16 위치를 기준으로 화면에 보일 글자를 넣거나 바꾸거나 뺄 수 있으며, 기존 줄바꿈은 보존합니다. 바인딩에는 원본을 보관하고, 복사하거나 접근성 도구로 읽을 때는 화면에 보이는 글자를 사용합니다. 접근성 도구에서 표시된 범위를 선택하거나 편집하면 해당 원본 위치에 적용합니다. 전체 값을 교체할 때는 직접 입력할 때와 같이 원본 값을 받습니다. 입력기에서 조합 중인 글자는 확정된 접근성 텍스트에 포함하지 않습니다. Windows의 ValuePattern은 표시값을 제공하며, AT-SPI는 표시값과 선택 범위, 글자 위치, 범위 편집을 제공합니다. Windows UIA TextPattern으로 표시값을 읽고 검색하거나, 텍스트 범위를 선택하고 글자와 줄의 위치를 조회할 수 있습니다. 좌표에 해당하는 입력 위치를 찾거나 선택한 범위가 보이도록 스크롤할 수도 있습니다. 텍스트가 바뀌면 클라이언트는 범위를 다시 요청해야 합니다. TextPattern2는 화면에 표시된 캐럿 위치를 길이가 0인 범위로 반환하고, 입력란에 키보드 포커스가 있는지도 알려 줍니다. 비밀번호 입력란은 글자를 표시하는 상태에서도 두 텍스트 패턴을 제공하지 않습니다. 입력값 검증 메시지는 입력란 자체에서 읽을 수 있으며, 텍스트 범위에 붙는 주석은 제공하지 않습니다. [Windows UI Automation](https://learn.microsoft.com/en-us/windows/win32/api/uiautomationcore/nf-uiautomationcore-itextprovider2-getcaretrange) · [AndroidX OutputTransformation](https://developer.android.com/reference/kotlin/androidx/compose/foundation/text/input/OutputTransformation) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

YAML에서 사용자 정의 표시 변환을 쓰려면 `state`에 `Formatter: { type: TextDisplayTransformation }`을 선언하고, `TextField` 또는 `OutlinedTextField`에 `options.displayTransformation: { ref: Formatter }`를 지정합니다. 생성된 `Create(inputFormatter: ...)`에 콜백을 전달합니다. 함께 처리할 구간마다 표시 변경 하나를 반환하세요. 원문 한 구간을 여러 글자로 표시하면 화살표로 그 양끝을 오가며, Delete나 Backspace를 누르면 해당 원문 구간이 한 번에 지워집니다. 화면에서 글자를 지울 때 그 글자의 경계에 숨은 원문 구간도 삭제 범위에 포함됩니다.

## 문자 범위와 문단 배치

입력값을 그대로 두고 일부 글자에만 서식을 적용하려면 C#에서 `DisplayStyling`을, YAML에서 `options.displayStyling: { ref: Styler }`를 지정합니다. YAML의 `state`에 `Styler: { type: TextDisplayStyling }`을 선언하고 `Create(inputStyler: ...)`에 콜백을 전달합니다. 콜백은 구분 기호 추가나 표시 변환을 거친 문자열을 받습니다. 반환하는 `UiTextStyleRange`에는 화면 문자열의 UTF-16 위치를 적습니다. 구간이 겹치면 나중에 지정한 속성이 우선합니다. 따로 지정하지 않은 글꼴과 크기는 입력란의 설정을 따릅니다. 글꼴이나 크기가 달라지면 바뀐 글자 배치에 맞춰 줄을 나누고 커서와 선택 범위를 표시합니다. 채움형·윤곽형 입력란과 검색 입력란에서 사용할 수 있습니다. [AndroidX OutputTransformation](https://developer.android.com/reference/kotlin/androidx/compose/foundation/text/input/OutputTransformation)

문단 서식을 적용하려면 C#에서 `DisplayParagraphStyling`을, YAML에서 `options.displayParagraphStyling: { ref: Paragraph }`를 지정합니다. YAML에는 `Paragraph: { type: TextDisplayParagraphStyling }`을 선언하고 `Create(inputParagraph: ...)`에 콜백을 전달합니다. `UiTextParagraphStyleRange`에서 정렬, 줄 높이, 읽기 방향, 첫 줄과 이어지는 줄의 들여쓰기를 지정할 수 있습니다. 범위는 표시 문자열의 UTF-16 위치로 적고, 한 글자에 해당하는 문자 묶음을 쪼개지 않습니다. 여러 줄 입력란에서 서로 붙어 있거나 중첩된 범위는 화면에서 각각 문단으로 배치됩니다. 바인딩 값은 기존 줄바꿈을 유지하고, 중첩 범위에 따로 지정하지 않은 속성은 입력란의 기본값을 따릅니다. 한 줄 입력란에서는 표시 문자열 전체를 한 범위로 지정하세요. [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel) · [Compose 문단 서식](https://developer.android.com/develop/ui/compose/text/style-paragraph)

`LineHeight`를 지정한 문단에서는 `LineHeightStyle`로 글자의 세로 정렬, 첫 줄 위와 마지막 줄 아래의 여백 제거, 고정·최소·밀착 모드를 설정할 수 있습니다. 예를 들어 `LineHeightStyle = new(UiLineHeightAlignment.Center, UiLineHeightTrim.Both)`는 글자를 줄 가운데에 놓고 문단의 위아래 여백을 줄입니다. 클릭 위치와 선택 영역도 조정된 줄 높이를 따릅니다. 읽기 방향을 명시하면 왼쪽에서 오른쪽으로 읽는 글과 반대 방향으로 읽는 글의 경계에서 문단 방향을 따라 기본 커서를 배치합니다. [Compose 줄 높이 서식](https://developer.android.com/reference/kotlin/androidx/compose/ui/text/style/LineHeightStyle)

범위의 `Wrapping`에 `Material.ParagraphWrapping(new(Material3LineBreakPreset.Paragraph, Locale: "en-GB"), Material3Hyphens.Auto)`를 지정하면 여러 줄 입력란에서 읽기 전용 Material 텍스트와 같은 언어별 줄바꿈 규칙과 하이픈 사전을 사용합니다. `Material3Hyphens.None`을 지정하면 원문에 들어 있는 소프트 하이픈을 저장값에 보존하고 줄바꿈 후보에서는 제외합니다. 자동으로 그린 하이픈은 화면에서 너비를 차지하며, 저장값과 접근성 텍스트는 원래 글자를 유지합니다. `UiTextInputLineLayout.HasDiscretionaryHyphen`으로 각 줄에 이 기호가 그려졌는지 확인할 수 있습니다. YAML의 문단 서식 콜백에서도 같은 옵션을 설정할 수 있습니다. [Compose 줄바꿈](https://developer.android.com/reference/kotlin/androidx/compose/ui/text/style/LineBreak)

줄바꿈을 켠 Material 문단과 여러 줄 입력란은 ASCII URL과 이메일 주소에 별도 기준을 적용합니다. 단순 줄바꿈에서는 주소 안쪽과 일반 단어 경계가 모두 들어갈 때 일반 단어 경계를 우선합니다. 문단 줄바꿈에서 한 줄에 들어가지 않는 주소 조각은 글자 경계도 후보에 넣고 문단 전체에서 줄바꿈 위치를 고릅니다. 줄이 나뉘어도 원문과 선택 범위에는 주소의 모든 문자가 남습니다.

`UiTextParagraphStyle.TextDirection`을 `Content`로 지정하면 표시 문자열의 각 문단에서 읽기 방향이 있는 첫 글자를 기준으로 방향을 정합니다. 방향 격리 구간 안의 글자는 바깥 문단의 방향을 정할 때 건너뜁니다. 방향을 정할 글자가 없으면 기본 텍스트 로캘을 따릅니다. 이때 방향을 직접 정하려면 `ContentOrLtr` 또는 `ContentOrRtl`을 사용하세요. 줄마다 결정된 방향은 `UiTextInputLineLayout.ParagraphRightToLeft`에서 조회할 수 있습니다. [Compose 문단 방향](https://developer.android.com/reference/kotlin/androidx/compose/ui/text/style/TextDirection)

Windows에서는 오른쪽에서 왼쪽으로 읽는 문단도 유니코드가 정한 숫자 순서에 맞춰 글자를 배치하고 클릭 위치를 판단합니다. 예를 들어 아랍어 로캘에 따라 문단 방향이 정해져도 `12-34`의 숫자 순서는 유지됩니다. 앞에 아랍어 글자가 있으면 숫자 사이 구분 기호의 방향이 달라질 수 있습니다.

줄바꿈은 플랫폼이 측정한 글자 폭을 따릅니다. 화면 배율을 100%로 맞추고 같은 DejaVu Sans 파일을 16 논리 단위 크기로 지정했습니다. Windows와 Linux의 Duxel은 AndroidX 1.5.0의 `TextMotion.Animated`와 문장·너비 조합 260개의 줄바꿈 위치, 그리고 결과로 나온 693줄의 너비가 모두 같았습니다. 0.4.747에서는 원본 글꼴의 힌팅 폭을 적용한 Static 모드에서도 같은 260개 조합의 줄바꿈 위치가 일치했습니다. Windows와 Linux에서 래스터·벡터 배치 모두 결과로 나온 685줄의 너비가 Android와 같았습니다. [Android 16 Minikin 배치 코드](https://android.googlesource.com/platform/frameworks/minikin/+/android-16.0.0_r1/libs/minikin/LayoutCore.cpp) · [Skia 글자 폭 계산](https://android.googlesource.com/platform/frameworks/base/+/android-16.0.0_r1/libs/hwui/hwui/MinikinSkia.cpp)

DejaVu Sans, DejaVu Serif, Noto Sans Thai, Noto Sans CJK를 화면 배율 100%와 125%에서 추가로 비교했습니다. Android 기본 모드와 줄바꿈이 같은 조합은 120개 중 Windows에서 113개, Linux에서 112개였습니다. `TextMotion.Animated`에서는 양쪽 모두 줄바꿈 120개가 일치했습니다. 줄 너비는 글꼴과 배율에 따라 차이가 남아 있습니다.

Windows에서 DirectWrite가 단어 중간에서 줄을 나누면 Duxel은 실제 줄 경계에서 글자를 다시 배치합니다. 다시 배치한 줄이 가용 너비를 넘으면 들어갈 수 있는 범위를 확인해 나머지를 다음 줄로 넘깁니다. 줄을 나눌 수 있는 위치를 우선 사용하고, 화면보다 넓은 글자도 결합 문자나 이모지 시퀀스가 쪼개지지 않도록 한 줄에 둡니다. Material 3와 Fluent 2 모두에서 확인한 배치 결과를 폭 측정, 그리기, 커서 위치 계산에 함께 사용합니다.

Windows와 Linux의 정적 문단은 각각 DirectWrite와 Pango로 글리프를 배치하면서 원본 글꼴에서 읽은 힌팅 폭을 반영합니다. Material 3 테마의 문단과 입력란은 이 모드를 기본으로 사용합니다. 움직이는 글자는 `textMotion: Animated`를 지정하면 소수점 단위 위치를 유지합니다. 위의 글꼴 4개로 비교한 결과 두 플랫폼 모두 120개 조합에서 Android와 같은 위치에서 줄을 나눴습니다. 플랫폼별 줄 너비 501개와 편집 커서 위치 2,520개의 차이는 모두 물리 픽셀 기준 0.002 미만이었습니다. 양방향 문장에서도 자동 줄바꿈으로 숨겨진 공백의 커서는 줄 끝에 놓입니다. Windows에서는 히브리어·아랍어가 라틴 문자·숫자와 한 줄에 있어도 괄호가 양방향 알고리즘에서 정한 방향을 따릅니다. 입력란의 커서도 같은 글자 경계에 놓입니다.

화면에 표시되는 글자와 원문의 위치가 일대일로 대응하는 Material 3 입력란에서 왼쪽·오른쪽 방향키는 문단의 읽기 방향을 따라 원문에서 한 글자씩 이동합니다. 오른쪽 방향키는 왼쪽에서 오른쪽으로 읽는 문단에서는 뒤로, 오른쪽에서 왼쪽으로 읽는 문단에서는 원문의 시작 쪽으로 이동합니다. 문단 안에 라틴 문자나 숫자가 있어도 같은 규칙을 적용합니다. Shift를 함께 누르면 선택 시작점이 유지됩니다. 클릭하면 가장 가까운 기본 커서 위치를 선택하며, 줄바꿈으로 폭이 접힌 끝 공백을 눌러도 커서는 그 줄에 남습니다.

오른쪽에서 왼쪽으로 읽는 글자가 그 안의 숫자와 만날 때 기본 커서는 양방향 수준이 낮은 쪽의 경계에 놓입니다. 방향 격리가 끝나는 곳에서는 바깥쪽 글자 구간의 경계를 따릅니다. 자동 줄바꿈으로 표시하지 않는 공백의 커서는 줄 끝에 놓입니다. 같은 260개 조합에서 `TextMotion.Animated`의 기본 커서 위치 4,316개가 Windows와 Linux 모두 AndroidX 1.5.0과 일치했습니다. 문단을 편집할 때는 `fi`처럼 합자로 표시한 글자 사이에도 커서를 둘 수 있습니다. 글자와 그 글자에 붙은 결합 문자는 한 단위로 이동합니다.

입력란의 `DisplayParagraphStyling`에서 반환하는 범위에 `UiTextParagraphStyle.IncludeFontPadding`을 설정하면 첫 줄 위와 마지막 줄 아래를 글꼴의 전체 높이에 맞춥니다. Material 3와 Fluent 2 입력란에 공통으로 적용되며, YAML에서는 `displayParagraphStyling`으로 같은 범위 지정 함수를 전달합니다. Material 텍스트에는 C#의 `Material3TextLayoutOptions.IncludeFontPadding`이나 YAML의 `layout.includeFontPadding`을 사용합니다. 기본값은 false입니다. 옵션을 켜면 바깥쪽만 글꼴 경계에 맞추고 가운데 줄에는 지정한 줄 높이를 적용합니다. [Android 문단 여백](https://developer.android.com/develop/ui/compose/text/style-paragraph#adjust-line-height-and-padding) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

일반 채움형·외곽선형 입력란을 터치하면 커서 손잡이가 나타납니다. 글자를 두 번 누르거나 0.5초간 길게 누르면 단어를 선택합니다. 빈 곳을 길게 누르면 삽입 위치에 커서를 놓고 편집 메뉴를 엽니다. 줄 끝의 빈 곳에서 붙여넣으면 마지막 단어 뒤에 내용이 들어갑니다. 여러 줄이나 보안 입력란에도 같은 동작을 적용하며, 터치한 위치는 화면에 표시된 글자를 기준으로 판단합니다. 양쪽 손잡이를 끌어 선택 범위를 바꾸거나 커서 손잡이를 끌어 입력 위치를 옮길 수 있습니다. Android와 같은 모양의 손잡이는 높이가 25단위이며 40 × 40 터치 영역을 갖습니다. 손잡이가 입력란 아래로 내려가도 잡아 끌 수 있고, 손잡이 아래에 놓인 버튼은 이 터치를 받지 않습니다. 선택 손잡이는 이어진 글자의 읽기 방향을 따릅니다. 손잡이 색을 바꾸려면 C#의 `Colors.SelectionHandle` 또는 YAML의 `options.colors.selectionHandle`을 지정합니다. 길게 누르기 전에 손가락을 움직이면 넘치는 내용을 스크롤합니다. 키보드를 쓰거나 값이 바뀌면 손잡이가 사라집니다.

손잡이를 끌면 모서리가 둥글고 그림자가 있는 100 × 48 확대경이 글자를 1.25배로 보여 줍니다. 같은 줄에서는 손가락의 가로 움직임을 바로 따라가고, 줄을 바꾸면 세로로 부드럽게 이동합니다. 입력란이나 운영체제에서 모션 줄이기를 켜면 줄을 바꿀 때 즉시 이동합니다. 손잡이를 놓거나 손가락이 글자에서 멀어지면 확대경이 닫힙니다. 확대경은 입력란에 표시된 글자와 선택 영역을 다시 그리므로 보안 입력값은 가려진 채로 보입니다. [AndroidX Foundation 1.12.0 소스](https://dl.google.com/dl/android/maven2/androidx/compose/foundation/foundation-android/1.12.0/foundation-android-1.12.0-sources.jar)

`DuxelAppOptions.HapticFeedback`을 지정하거나 직접 만든 호스트에서 `UiContext.SetHapticFeedback`을 호출하면 UI 스레드에서 터치 피드백 신호를 받을 수 있습니다. 길게 누르거나 두 번 누르면 `LongPress`를 보냅니다. 손잡이를 끌어 커서 위치나 선택 범위가 바뀌면 `TextHandleMove`를 보냅니다. 짧게 한 번 누르거나 스크롤하거나 같은 글자 경계에 머무르면 신호를 보내지 않습니다. C#과 YAML 입력란 모두 이 경로를 사용합니다. 앱이 장치나 플랫폼 처리기를 연결하고 진동 설정을 반영할 수 있습니다.

`DuxelAppOptions.TextProcessingActions`를 지정하거나 직접 만든 호스트에서 `UiContext.SetTextProcessingActions`를 호출해 선택한 텍스트에 적용할 동작을 등록합니다. 텍스트를 선택하면 오른쪽 클릭이나 키보드로 여는 편집 메뉴, 터치 도구 모음의 **텍스트 명령**에서 실행할 수 있습니다. 이 버튼의 이름은 C#의 `ToolbarLabels.TextActions`나 YAML의 `options.toolbarLabels.textActions`로 바꿀 수 있습니다. 처리기는 선택 영역에 표시되는 텍스트와 읽기 전용·비밀번호 여부를 받습니다. 비밀번호는 화면에 표시한 상태에서도 마스킹 문자만 전달합니다. 동작을 실행해도 입력값, 선택 영역, 클립보드는 유지됩니다. 갤러리와 YAML 예제에서 **선택한 글자 수 세기**를 실행해 볼 수 있습니다. [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

`DuxelAppOptions.SmartTextSelectionProvider`를 지정하거나 `UiContext.SetSmartTextSelectionProvider`를 호출하면 선택 범위를 제안할 수 있습니다. 텍스트를 길게 누른 뒤 손을 떼거나, 두 번 탭하거나, 마우스로 연속 클릭한 뒤 놓을 때 제안을 요청합니다. 끌어서 범위를 정한 경우에는 사용자의 선택을 유지합니다. 공급자는 화면에 표시된 텍스트와 UTF-16 위치를 백그라운드에서 받아 200ms 안에 응답해야 합니다. 입력란에 포커스가 있고 텍스트와 선택 영역이 요청 시점과 같을 때만 응답을 적용합니다. 화면에 구분 문자를 추가하는 서식을 쓰더라도 바인딩된 원본 값은 유지합니다. 비밀번호 입력란은 공급자를 호출하지 않습니다. C#과 YAML 입력란은 같은 호스트 설정을 사용합니다.

`IUiSmartTextClassificationProvider`를 구현하면 편집 메뉴에 추천 명령을 추가할 수 있습니다. 드래그 없이 단어를 선택하면 범위와 추천 명령을 한 번에 요청합니다. 이미 선택한 텍스트에서 메뉴를 열면 추천 명령만 요청하고 범위는 유지합니다. 첫 번째 추천은 데스크톱 메뉴의 기본 편집 명령 앞에 표시하고, 공간이 넉넉하면 터치 도구 모음의 맨 앞에도 표시합니다. 나머지 추천은 데스크톱 메뉴의 기본 편집 명령 뒤와 터치 도구 모음의 **텍스트 명령**에서 찾을 수 있습니다. 추천 명령에 아이콘을 지정할 수 있습니다. 분류를 기다리는 동안에도 기본 편집 명령을 쓸 수 있으며, 메뉴를 닫으면 진행 중인 요청을 취소합니다. 갤러리와 YAML 예제의 **메모** 입력란에서 **North**를 두 번 클릭하거나 **North Square**를 선택하고 편집 메뉴를 열면 시험해 볼 수 있습니다.

### 데스크톱 텍스트 처리기 등록

텍스트를 선택해 편집 메뉴나 터치 도구 모음을 열면 호스트가 등록된 처리기를 찾습니다. 데스크톱 메뉴에는 기본 명령과 앱이 지정한 명령 뒤에 처리기 이름을 표시합니다. 터치에서는 **텍스트 명령**을 열어 찾을 수 있습니다. 기준 Android 버전은 `ACTION_PROCESS_TEXT`를 선언한 액티비티를 찾으며, Duxel은 다음 데스크톱 앱 데이터 경로에서 등록 파일을 읽습니다. [Android 인텐트 문서](https://developer.android.com/reference/android/content/Intent#ACTION_PROCESS_TEXT) · [XDG 기본 디렉터리 명세](https://specifications.freedesktop.org/basedir/latest/)

- Windows는 `%LOCALAPPDATA%\Duxel\TextProcessing`, `%ProgramData%\Duxel\TextProcessing` 순으로 찾습니다.
- Linux는 `$XDG_DATA_HOME/duxel/text-processing`을 먼저 찾고, 그다음 `$XDG_DATA_DIRS`의 각 경로에서 같은 하위 폴더를 찾습니다. 기본 경로는 `~/.local/share`, `/usr/local/share`, `/usr/share`입니다.

처리기마다 UTF-8 JSON 파일을 하나씩 추가합니다. 이름이 같은 파일은 먼저 찾은 유효한 등록을 사용합니다. 예를 들어 아래 내용을 `com.example.inspect.json`으로 저장하고, `executable`에 Windows에서는 설치된 `.exe`의 절대 경로, Linux에서는 실행 파일의 절대 경로를 지정합니다. `arguments`는 생략할 수 있으며, 지정하면 등록할 때 적은 값을 시작 인수로 전달합니다.

```json
{
  "version": 1,
  "label": "선택한 텍스트 살펴보기",
  "executable": "/opt/example/bin/inspect-selection",
  "arguments": []
}
```

사용자가 명령을 누르면 Duxel은 등록 파일을 다시 확인하고 프로그램을 직접 실행합니다. 프로그램은 표준 입력에서 `{"text":"North Square","isReadOnly":false,"isPassword":false}`와 같은 UTF-8 JSON 객체 하나를 읽습니다. 서식이 있는 입력란은 화면에 표시된 선택 영역을 전달합니다. 비밀번호는 화면에 표시한 상태에서도 마스킹 문자만 보냅니다. 결과 표시는 처리기가 맡으며 Duxel은 입력값과 클립보드를 유지합니다. 선택 텍스트는 실행 인수에 끼워 넣지 않고 표준 입력으로만 보냅니다.

`DuxelAppOptions.TextProcessingActionSource`에 `new DuxelTextProcessingHandlers(directory)`를 지정하면 지정한 절대 경로를 읽습니다. 자동 탐색을 끄려면 `null`을 지정합니다. C#과 YAML 입력란은 같은 호스트 설정을 사용합니다. 직접 만든 호스트에서는 `UiContext.SetTextProcessingActionSource`로 연결합니다.

단어를 선택하면 입력란 상태에 맞춰 터치 편집 메뉴가 열립니다. 선택 범위가 없을 때는 커서 손잡이를 눌러 메뉴를 열거나 닫을 수 있습니다. 복사하면 화면에 보이는 텍스트를 클립보드에 담고 선택을 해제합니다. 잘라내기와 붙여넣기는 키보드 단축키와 같은 편집 규칙을 따릅니다. 모두 선택을 누르면 범위를 바꾸고 메뉴는 열어 둡니다. 읽기 전용 입력란에는 복사와 선택 명령만 표시합니다. 메뉴 이름과 명령 문구는 C#의 `ToolbarLabels` 또는 YAML의 `options.toolbarLabels`로 바꿀 수 있습니다.

## 보안 입력란과 자동 완성

`SecureTextField`와 `OutlinedSecureTextField`는 C#의 `ObfuscationMode` 또는 YAML의 `options.obfuscationMode`로 `System`, `Hidden`, `RevealLastTyped`, `Visible`을 고를 수 있습니다. Duxel 데스크톱에서 `System`은 입력을 가립니다. `RevealLastTyped`는 방금 입력한 글자나 한글 입력기에서 확정한 한 글자를 1.5초간 보여 줍니다. 기존 선택 범위를 입력한 한 글자로 바꿨을 때도 새 글자가 잠깐 보입니다. 이 모드에서도 붙여넣은 글자와 조합 중인 글자는 가려집니다. 가린 글자에는 유니코드 코드 포인트당 기호 하나를 표시합니다. `🔐`처럼 UTF-16 코드 단위 두 개를 쓰는 문자도 기호 하나로 표시합니다. 커서 이동, 선택, 삭제는 원본의 글자 단위로 동작합니다. `showText`를 연결하면 화면에서만 비밀번호를 볼 수 있습니다. 복사와 잘라내기, 접근성 도구로는 값을 읽을 수 없습니다. `ObfuscationCharacter` 또는 `options.obfuscationCharacter`에서 기본 가림 기호를 단독으로 표시할 수 있는 유니코드 기본 다국어 평면의 문자 한 개로 바꿀 수 있습니다. 지정한 글꼴에 없는 글자는 화면에서 가리고 입력값에는 그대로 둡니다. 터치하면 화면에 보이는 문자에 맞춰 손잡이와 확대경을 표시합니다. 입력을 가렸을 때는 가림 기호를 확대합니다. 편집할 수 있는 입력란에서는 클립보드에 텍스트가 있을 때 붙여넣기가 표시됩니다. 값 전체가 선택되기 전에는 모두 선택이 표시됩니다. 비밀번호를 화면에 표시해도 복사와 잘라내기는 제공하지 않습니다. `RevealLastTyped`에서도 붙여넣은 값은 즉시 가리고, 접근성 도구에는 원문과 선택 범위를 제공하지 않습니다. [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

`RevealLastTyped`에서 C#의 `AndroidLastTypedReveal` 또는 YAML의 `options.androidLastTypedReveal`을 켜면 AndroidX처럼 UTF-16 코드 단위 하나를 입력하거나 붙여넣을 때 잠깐 표시합니다. 여러 코드 단위를 한 번에 확정하면 가려집니다. 입력 위치 앞에 UTF-16 코드 단위 두 개를 쓰는 문자가 있으면 위치 계산이 달라질 수 있으므로 다른 문자가 드러나지 않도록 입력을 가립니다. `System`과 `Hidden`에서는 이 옵션을 켜도 계속 가립니다. 갤러리의 색조 보안 입력란에서 확인할 수 있습니다. [AndroidX Foundation 1.12.0 소스](https://dl.google.com/dl/android/maven2/androidx/compose/foundation/foundation-android/1.12.0/foundation-android-1.12.0-sources.jar)

C#에서는 `Material3TextFieldOptions.AutofillHint`를, YAML에서는 `options.autofillHint`를 설정합니다. 앱의 `DuxelAppOptions.TextAutofillProvider`에 `IUiTextAutofillProvider`를 등록하면 공급자가 값의 종류와 비밀번호 여부에 맞춰 값을 제공할 수 있습니다. 입력란을 편집할 수 있고 선택 범위가 비어 있을 때 메뉴에 자동 채우기가 나타납니다. 누르면 값을 비동기로 받아 입력란 전체를 바꾸며 기존 입력 규칙과 길이 제한을 적용합니다. 값을 바꾸거나 입력란을 벗어나면 진행 중인 요청을 취소합니다. 예제는 앱에서 준비한 값을 사용합니다. [Compose 자동 채우기](https://developer.android.com/develop/ui/compose/text/autofill)

양식의 입력값을 저장하려면 `IUiTextAutofillSaveProvider`를 구현하고, 입력란의 자동 채우기 힌트와 바인딩을 `UiTextAutofillSaveSession`에 등록합니다. 양식을 제출할 때 `Commit()`이 `true`를 반환하면 저장 확인 창을 엽니다. `TrackNavigation`에 현재 화면을 나타내는 상태를 연결하면 입력값이 바뀐 양식을 벗어날 때도 저장 여부를 물을 수 있습니다. `canOffer`를 지정하면 사용자 이름과 비밀번호를 모두 입력했을 때만 확인 창을 열 수 있습니다. 양식이 사라진 뒤에도 확인 창을 열 수 있도록 `Dux.PageSwitch` 바깥에 둡니다. YAML의 `PageSwitch.selected`에 `{ ref: CredentialPage }`를 쓰면 탭과 화면 전환이 같은 상태를 사용합니다. 입력값도 상위 화면의 상태에 보관하면 양식을 다시 열었을 때 이어서 편집할 수 있습니다.

사용자가 저장을 누르면 `ConfirmAsync()`를, 확인 창을 닫으면 `Cancel()`을 호출합니다. 상위 화면이 닫힐 때는 세션도 정리합니다. 저장에 동의하면 공급자가 양식 ID와 입력란 정보, 제출하거나 화면을 벗어난 시점의 값을 받습니다. 저장은 작업 스레드에서 실행하며 실패하면 호출한 앱에 오류를 돌려줍니다. 갤러리의 **자동 채우기 값 저장**과 YAML 예제의 기본 모드는 앱이 실행되는 동안 예제 값을 메모리에 보관합니다. [Compose 화면 이동 시 저장](https://developer.android.com/develop/ui/compose/text/autofill#save-data-autofill-navigation) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel) · [C# 이벤트 연결](../samples/Duxel.Material3.Sample/Program.cs)

새 비밀번호를 제안하려면 보안 입력란에 자동 채우기 힌트와 제안 문구를 지정하고, C#의 `GeneratePassword` 또는 YAML의 `options.generatePassword: true`를 설정합니다. 앱의 `IUiTextPasswordGenerationProvider`가 힌트를 지원하면 비어 있는 입력란에 포커스를 둘 때 제안이 나타납니다. 사용자가 제안을 선택하면 공급자가 값을 만듭니다. C#의 `PasswordReview` 또는 YAML의 `options.passwordReview`를 설정하면 하단 확인창에 생성한 비밀번호를 가려서 표시합니다. 접근성 도구에도 원문을 노출하지 않습니다. **이 비밀번호 사용**을 누르면 입력란에 적용합니다. 취소를 누르거나 Esc로 확인창을 닫으면 생성한 값을 버립니다. 양식의 저장에는 별도 동의가 필요합니다. 갤러리와 YAML 예제의 **비밀번호 만들기** 탭에서 시험할 수 있습니다. Android의 키보드 보조 영역과 운영체제의 공급자 연동은 해당 플랫폼에서 제공하는 기능입니다. [Compose 강력한 비밀번호 제안](https://developer.android.com/develop/ui/compose/text/autofill#save-data-with-autofill-through-suggest-strong-password) · [YAML 설정](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

입력란에 포커스를 두었을 때 저장된 값의 자동 채우기를 제안하려면 `autofillHint`와 함께 C#의 `AutofillSuggestionLabel` 또는 YAML의 `options.autofillSuggestionLabel`을 설정합니다. 공급자는 `IUiTextAutofillSuggestionProvider`를 구현해야 합니다. 기본 자격 증명 공급자는 저장된 사용자 이름의 앞부분과 입력값이 일치하는지를 판단합니다. 비밀번호 입력란은 비어 있을 때만 저장된 값이 있는지 묻고, 공급자에는 빈 접두어를 넘깁니다. 제안에는 설정한 버튼 문구가 나타납니다. 마우스나 접근성 도구로 버튼을 누르거나 Alt+↓를 누르면 기존 자동 채우기 동작으로 값을 적용합니다. 갤러리의 **자동 채우기 값 저장**에서 사용자 이름과 비밀번호를 시험할 수 있습니다. [Compose 자동 채우기 제안](https://developer.android.com/develop/ui/compose/text/autofill#fill-data-autofill)

사용자 이름과 비밀번호를 앱을 다시 열었을 때도 쓰려면 앱 ID와 양식 ID로 `UiCredentialScope`를 만들고 `UiCredentialAutofillProvider`에 넘깁니다. Windows용 `WindowsCredentialStore`는 현재 사용자의 자격 증명 관리자에 저장합니다. Linux용 `LinuxSecretServiceCredentialStore`는 Secret Service의 기본 컬렉션에 저장하며 libsecret 0.19 이상과 실행 중인 Secret Service 공급자가 필요합니다. 앱 ID와 양식 ID는 저장 항목을 구별하며, 운영체제가 현재 사용자의 저장소 규칙을 적용합니다. 두 필드는 같은 항목에 함께 저장합니다. 사용자가 저장된 값을 지우기로 선택하면 `ForgetAsync()`를 호출합니다. Linux에서는 컬렉션 잠금이 풀린 상태에서 항목을 지울 수 있습니다. C#에서 저장소를 선택하며 YAML의 입력란과 저장 확인 버튼은 기존 바인딩을 사용합니다. Material 예제에 `--system-autofill`을 주면 예제 값을 저장한 뒤 앱을 다시 열어 자동 채우기와 저장값 삭제를 확인할 수 있습니다. [Windows 자격 증명 관리자](https://learn.microsoft.com/en-us/windows/win32/api/wincred/nf-wincred-credwritew) · [libsecret 저장 API](https://gnome.pages.gitlab.gnome.org/libsecret/func.password_storev_binary_sync.html) · [예제 소스](../samples/Duxel.Material3.Sample/SampleCredentialProvider.cs)

자동 채우기가 적용되면 입력란의 둥근 경계 안쪽을 강조합니다. 기존과 같은 값도 표시하며, 입력값이 바뀌면 강조가 사라집니다. C#의 `AutofillHighlightColor`나 YAML의 `options.autofillHighlightColor`에서 기본 노란색을 바꿀 수 있습니다. `AutofillHighlightGradient`(YAML `options.autofillHighlightGradient`)에 시작·중간·끝 색을 지정하면 단색 설정보다 우선합니다. 중간 지점인 `MiddlePosition`은 0과 1 사이에서 정합니다. `Kind`(YAML `kind`)에는 선형 `Linear`, 방사형 `Radial`, 회전형 `Sweep`를 지정합니다. [Compose 브러시 설정](https://developer.android.com/reference/kotlin/androidx/compose/foundation/text/package-summary#LocalAutofillHighlightBrush())

색을 두 개 이상 목록으로 지정하려면 C#의 `Stops`나 YAML의 `stops`를 사용합니다. 모든 항목에 `color`를 넣고 `position`을 생략하면 색을 같은 간격으로 배치합니다. 색마다 위치를 정하려면 모든 항목에 `position`을 넣습니다. 한 위치에 두 색을 지정하면 그 지점에서 색이 바로 바뀝니다. 갤러리의 메모 예제에서는 다섯 색 지점을 거울처럼 반복합니다. [Compose Brush](https://developer.android.com/reference/kotlin/androidx/compose/ui/graphics/Brush)

`AutofillHighlightBrush`로 단색과 그라데이션을 겹칠 수 있습니다. YAML의 `options.autofillHighlightBrush.layers`에 `color` 또는 `gradient`를 순서대로 적고, 각 층의 `blendMode`로 앞에서 합성한 색과 섞는 방식을 지정합니다. 기본값은 `SrcOver`이며, 갤러리의 메모 예제에서는 `Multiply`를 사용합니다. 모든 층을 먼저 합성하고 입력란의 둥근 경계를 적용합니다. [Compose 혼합 방식](https://developer.android.com/reference/kotlin/androidx/compose/ui/graphics/BlendMode) C#에서는 `Material3AutofillBrush.Paint`에 Duxel 그리기 콜백을 넣을 수 있습니다. 콜백은 `(0, 0)`에서 시작하는 입력란 크기의 영역을 받습니다. 사용자 정의 콜백은 입력란 크기, 화면 배율, `ContentVersion`이 같으면 그려 둔 결과를 재사용하고, 합성한 뒤 입력란의 둥근 경계에 맞춰 자릅니다. 콜백이 참조하는 값이 바뀌면 `ContentVersion`도 바꿉니다. 입력 이벤트 밖에서 값이 바뀌면 새 프레임을 요청합니다. 브러시는 단색이나 단일 그라데이션 설정보다 우선합니다. [Compose ShaderBrush](https://developer.android.com/reference/kotlin/androidx/compose/ui/graphics/ShaderBrush) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

YAML의 `options.autofillHighlightBrush.checker`에 두 색을 지정하면 격자 무늬로 강조합니다. 칸 크기와 이동 거리는 화면 배율을 적용하기 전의 좌표를 기준으로 합니다. 회전 각도도 지정할 수 있습니다. C#에서 직접 만든 셰이더를 쓰려면 `Material3AutofillBrush.CreateShader`에서 입력란마다 `UiShaderBrush`를 만들어 반환합니다. `UiShaderBrushProgram`과 함께 원래 입력란 크기를 받아 `Vector4`를 최대 세 개 돌려주는 콜백을 넘길 수 있습니다. `Matrix3x2`를 넘기면 셰이더 좌표를 입력란 좌표로 변환합니다. Vulkan 1.2용 SPIR-V를 컴파일하고 컴퓨트 진입점을 `main`, 작업 그룹 크기를 8 × 8 × 1로 지정합니다. `shader_brush.glsl`을 포함한 뒤 출력 범위를 검사하고, 범위 내의 모든 픽셀에 `StoreBrushColor`를 호출합니다. 크기와 셰이더 설정이 같으면 이전 결과를 다시 쓰고, 입력란의 둥근 경계 안쪽만 표시합니다. [C# API](../src/Duxel.Core/UiShaderBrush.cs) · [셰이더 인터페이스](../src/Duxel.Vulkan/Shaders/shader_brush.glsl) · [격자 셰이더](../src/Duxel.Material3/Shaders/autofill_checker.comp)

선형은 기본으로 왼쪽에서 오른쪽으로 흐르며 `Vertical`을 켜면 위에서 아래로 흐릅니다. `StartX`, `StartY`, `EndX`, `EndY`로 입력란의 왼쪽 위를 기준으로 시작점과 끝점을 지정할 수 있습니다. 방사형과 회전형은 입력란 가운데를 기본 중심으로 사용하며 `CenterX`, `CenterY`로 중심을 옮길 수 있습니다. 방사형의 `Radius`를 생략하면 짧은 변 길이의 절반을 씁니다. 회전형은 중심의 오른쪽부터 시계 방향으로 돌며 처음과 끝을 같은 색으로 지정하면 경계가 자연스럽게 이어집니다. [Compose 그라데이션](https://developer.android.com/reference/kotlin/androidx/compose/ui/graphics/Brush)

선형과 방사형에서 `TileMode`(YAML `tileMode`)는 범위 밖의 색을 정합니다. `Clamp`는 가까운 끝의 색을 유지하고 `Repeated`는 처음부터 다시 반복하며 `Mirror`는 한 구간마다 방향을 바꿉니다. `Decal`은 범위 밖을 투명하게 둡니다. 선형의 시작점과 끝점이 같으면 `Clamp`는 끝 색을, `Repeated`와 `Mirror`는 그라데이션의 평균색을 표시하며 `Decal`은 전체 강조를 투명하게 둡니다. 시스템 대비 테마는 시스템 색의 안쪽 테두리를 사용합니다. C# 셰이더 인터페이스는 SPIR-V를 사용하며 Android AGSL 소스 및 시스템 셰이더 입력은 지원 범위에 포함되지 않습니다. [Compose 타일 방식](https://developer.android.com/reference/kotlin/androidx/compose/ui/graphics/TileMode) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

## 선택과 메뉴

입력란에서 마우스 오른쪽 버튼을 누르면 포인터 위치에 편집 메뉴가 열립니다. 입력란에 포커스가 있을 때 Shift+F10이나 메뉴 키를 누르면 커서가 있는 줄 근처에 열립니다. 메뉴를 열어도 선택한 범위는 유지됩니다. 위·아래 방향키로 항목을 고르고 Enter로 실행합니다. Esc를 누르면 입력란으로 돌아갑니다. 터치 메뉴와 같은 편집 규칙과 비밀번호 보호를 적용합니다. [AndroidX Foundation 1.12.0 소스](https://dl.google.com/dl/android/maven2/androidx/compose/foundation/foundation-android/1.12.0/foundation-android-1.12.0-sources.jar) · [Windows의 편집 메뉴 호출 방식](https://learn.microsoft.com/en-us/windows/win32/menurc/wm-contextmenu)

메뉴의 기본 너비는 표시할 글자, 아이콘, 선택 표시, 뒤쪽 위젯을 함께 재서 정합니다. 글자 크기를 높이면 기본 최대 너비도 창 안에서 함께 늘어납니다. 세로 스크롤바가 필요하면 공간이 허용하는 범위에서 너비를 추가합니다. 최대 너비를 지정하거나 창이 좁으면 그 범위 안에서 글자가 줄을 바꿉니다.

`ExposedDropdownMenuBox`는 읽기 전용 입력란과 편집 가능한 입력란을 제공합니다. 편집 가능한 입력란은 텍스트로 선택지를 거르고, 항목을 선택하면 선택값과 입력 문구를 함께 바꿉니다. 기본 글자 크기에서 채움형 입력란의 높이는 56 DIP입니다. 윤곽선형은 위로 뜨는 라벨을 위해 8 DIP를 더 확보합니다. 메뉴 너비는 기본으로 입력란에 맞춥니다. `DropdownMenuPopup`은 호출자가 지정한 위젯에 메뉴를 붙입니다. [AndroidX 입력란 크기](https://developer.android.com/reference/kotlin/androidx/compose/material3/TextFieldDefaults)

메뉴 명령과 선택 항목은 현재 테마와 상태에 따라 색을 고릅니다. 기본 메뉴의 선택 항목은 평소에 SurfaceContainerLow, 선택 시 TertiaryContainer를 씁니다. 강조 메뉴에서는 각각 TertiaryContainer와 Tertiary를 씁니다. 비활성 항목에는 평소 배경색과 비활성 내용색을 적용하며, 체크 표시는 바인딩의 값을 계속 보여 줍니다. 보조 문구에는 기본적으로 라벨과 같은 색을 씁니다. 선택된 비활성 항목의 색은 C#과 YAML에서 따로 지정할 수 있습니다.

모든 항목이 비활성이어도 메뉴를 열 수 있습니다. 비활성 항목을 눌러도 메뉴가 닫히거나 선택값이 바뀌지 않습니다. 바깥 클릭으로 닫기가 켜져 있으면 메뉴 밖을 눌러 닫을 수 있습니다. 입력란에 연결된 메뉴는 현재 테마의 BodyLarge 서식으로 글자와 커서 위치를 계산하며, 줄 높이에 맞춰 입력란을 늘립니다.

`DropdownMenuPopup`에서 구성한 콘텐츠만 표시하려면 표면 배경을 투명하게 하고 모서리 반지름과 그림자 높이를 0으로 설정합니다. 콘텐츠가 자체 여백을 갖는 경우 C#의 `UiMenuOptions.Padding`도 0으로 설정할 수 있습니다.

그룹을 사용하지 않는 기본 드롭다운 메뉴는 항목 목록의 위아래에 8 논리 단위의 여백을 둡니다. 각 항목은 메뉴 안쪽 너비를 채우며 자체 가로 여백으로 내용을 배치합니다. 그룹 메뉴는 옆쪽 그림자가 보일 공간을 확보합니다. 목록이 길면 데스크톱 스크롤 막대는 항목 옆에 별도 공간을 사용합니다. C#에서 `DropdownMenuPopup`에 `UiMenuOptions.Padding`을 지정하면 상하좌우에 적용됩니다.

기본 항목의 글자는 Material의 Label Large 스타일을 사용합니다. 입력란에 붙는 메뉴에서 항목을 선택하면 입력란에 이름을 표시하고 보조 기술에 선택 상태를 전달합니다. 목록 안에서도 선택한 항목을 아이콘이나 다른 모양으로 표시하려면 `SelectedLeading` 슬롯이나 항목 스타일을 지정하세요.

읽기 전용 입력란을 눌러 목록을 열면 포커스가 목록으로 이동합니다. 편집 가능한 입력란을 클릭하면 목록을 연 상태에서 계속 입력할 수 있습니다. 끝의 화살표도 같은 방식으로 동작합니다. 화면 읽기 프로그램이 켜져 있거나 접근성 도구에서 화살표를 실행하면 포커스가 목록 항목으로 이동합니다. 글자를 드래그해 선택할 때는 목록을 열거나 닫지 않습니다. 입력란에서 물리 키보드의 Enter 키를 떼면 목록을 한 번 열거나 닫습니다. 글자 조합을 끝내는 데 쓴 Enter는 목록에 영향을 주지 않습니다. 목록이 열린 상태에서 Tab이나 위·아래 방향키를 누르면 항목으로 이동합니다. 항목에서 Enter를 누르면 선택하고, Esc를 누르면 입력란으로 돌아옵니다. C#과 YAML에서 같은 방식으로 동작합니다. [Android 앵커 유형](https://developer.android.com/reference/kotlin/androidx/compose/material3/ExposedDropdownMenuAnchorType)

포커스가 있는 입력란에 화면 키보드가 떠 있고 실행 환경이 키보드 닫기를 지원하면, 처음 뒤로 가기를 눌렀을 때 키보드가 닫히고 목록은 열린 채로 남습니다. 한 번 더 누르면 목록이 닫힙니다. 읽기 전용 목록은 처음 뒤로 가기를 누르면 닫힙니다.

글자를 조합하는 중에도 목록을 여닫는 위치를 누르면 입력란의 조합을 유지한 채 목록을 열거나 닫을 수 있습니다. 입력하거나 글자를 확정할 때는 검색어만 갱신하고 목록의 열림 상태를 유지합니다. 실행 환경이 글자 확정과 함께 또는 그 뒤에 화면 키보드의 완료 동작을 별도로 전달하면, 기본 동작은 키보드 닫기를 요청하고 목록 상태와 입력란 포커스를 유지합니다. 사용자 지정 입력란은 C#의 `KeyboardOptions` 또는 YAML의 `options.keyboardOptions`로 완료 동작을 바꿀 수 있습니다.

C#에서는 `Material3ExposedMenuAnchors`, YAML에서는 `anchors`로 목록을 여는 위치를 설정합니다. `primaryEnabled`는 입력란, `secondaryEnabled`는 편집 가능한 입력란의 화살표에 적용합니다. 실행 중에 바꾸려면 `primaryEnabledState`와 `secondaryEnabledState`에 상태를 바인딩합니다. 끈 위치에서는 목록을 여닫는 접근성 동작도 사라집니다. 글자는 계속 편집할 수 있고, `expanded` 바인딩으로 목록을 열 수도 있습니다. YAML의 `items`에 `value`, `text`, `enabled`, `supportingText`를 지정할 수 있습니다. 선택할 수 없는 항목은 모두 비활성 상태인 목록에서도 화면에 표시됩니다. [Android 앵커 설정](https://developer.android.com/reference/kotlin/androidx/compose/material3/ExposedDropdownMenuBoxScope) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

C#의 `UiSelectOption.Slots` 또는 YAML `items`의 `slots`로 라벨, 보조 문구, 앞쪽과 뒤쪽 위젯을 지정할 수 있습니다. `selectedLeading`에는 항목을 선택했을 때 표시할 앞쪽 위젯을 넣습니다. `Material3ExposedMenuItem`의 `options`로 항목의 색, 외곽선과 여백을 지정할 수 있습니다. 검색과 접근성 도구, 선택 후 입력란에 표시되는 값에는 항목의 `text`를 사용합니다. 필터로 항목이 숨겨져도 드롭다운은 위젯을 보관합니다. Fluent 2의 드롭다운과 콤보 상자에서도 C#과 YAML로 항목의 슬롯을 지정할 수 있습니다.

C#에서는 `WithContent`, YAML에서는 `items`와 함께 `content`를 써서 목록에 제목, 구분선, 별도 컨트롤을 넣을 수 있습니다. 각 행에 고유 키를 지정합니다. `before`에 항목의 값을 쓰면 해당 항목 앞에 행을 삽입하고, 생략하면 목록 끝에 추가합니다. 위젯을 생략하면 구분선을 표시합니다. 위젯을 넣을 때는 접근성 도구가 읽을 라벨을 지정하고, 위젯 안의 컨트롤이 입력을 받아야 하면 `interactive`를 켭니다. 검색어로 항목을 걸러도 이 행들은 유지됩니다. 방향키는 선택 가능한 항목 사이를 이동하며, 행 안의 컨트롤을 사용해도 현재 선택은 유지됩니다. [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

읽기 전용 목록을 버튼 등 원하는 위젯에 연결하려면 `ExposedDropdownMenuBox`의 `anchor`에 위젯을 넘기고, 위젯의 동작에서 `expanded` 바인딩을 전환합니다. 앵커 안에서 활성화되어 있고 포커스를 받을 수 있는 첫 버튼에는 접근성 펼치기·접기 동작도 제공됩니다. 접근성 도구가 목록의 상태를 바꿀 수 있고, 버튼 자체의 실행 동작도 그대로 사용할 수 있습니다. 항목을 선택하면 `selected`가 갱신되고 목록이 닫힙니다. 갤러리의 **옵션 더 보기** 영역과 YAML 예제의 **Show folder presets** 버튼에서 확인할 수 있습니다. [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

사용자 지정 앵커에 한 줄 입력란이 있으면 `editableAnchor: true`를 지정합니다. 입력란을 클릭하거나 Enter를 누르면 목록이 열리거나 닫힙니다. 목록을 열어도 입력란에서 계속 글자를 입력할 수 있고, 글자 조합 중이 아닐 때 Tab이나 위아래 방향키를 누르면 목록으로 이동합니다. 같은 앵커에 있는 버튼에서도 `expanded` 값을 전환해 목록을 열 수 있습니다. 이때 포커스는 입력란으로 돌아가며, 화면 읽기 프로그램이 켜져 있으면 목록으로 이동합니다. 항목을 선택하면 조합 중인 글자만 취소하고, 이미 확정한 입력값과 입력란의 포커스는 유지합니다. 입력값과 선택값은 각각 바인딩할 수 있습니다. [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

기본 입력란에 연결된 목록에서는 바깥 클릭, Esc, Alt+위쪽 방향키, 접근성 도구의 접기 요청을 C# 메뉴의 `WithDismissRequest` 또는 YAML `ExposedDropdownMenuBox`의 `onDismissRequest`로 처리합니다. 앱이 `expanded`를 바인딩했다면 콜백에서 값을 false로 바꿔 목록을 닫습니다. true로 두면 목록이 열린 채로 키보드 포커스가 유지됩니다. 입력란에서 글자를 조합하고 있었다면 이어서 입력할 수 있습니다. 항목을 선택하거나 앱에서 바인딩 값을 직접 바꿀 때는 닫기 요청 콜백을 호출하지 않습니다.

노출형 드롭다운은 Material의 세로 여백 48을 적용해 입력란 위아래의 공간을 계산합니다. 목록이 한쪽에 들어갈 수 있도록 높이를 제한하고, 긴 목록은 스크롤할 수 있습니다. 창 크기나 사용할 수 있는 영역이 바뀌면 다시 계산합니다. C#과 YAML에서 `matchAnchorWidth: false`를 지정하면 항목의 내용으로 너비를 정하고, `maximumHeight`로 높이를 더 제한할 수 있습니다. 갤러리의 **폴더 목록**을 연 상태에서 스크롤하거나 창 크기를 바꿔 보세요. [Android 크기 설정](https://developer.android.com/reference/kotlin/androidx/compose/material3/ExposedDropdownMenuBoxScope) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

Material 메뉴의 기본 너비를 계산할 때 글자 간격이 있으면 Android Compose와 같은 픽셀 여유를 둡니다. 글자 간격이 0이면 이 여유를 두지 않습니다. 앵커에 맞춘 너비나 최대 너비를 지정한 경우에는 해당 제약을 따릅니다. [Compose의 기본 너비 계산](https://android.googlesource.com/platform/frameworks/support/+/53292d228c4349f6ccf81c9f71d9efbca8d7ee1f/compose/ui/ui-text/src/androidMain/kotlin/androidx/compose/ui/text/android/LayoutIntrinsics.android.kt)

메뉴의 기본 최소 너비, 행 높이, 안쪽 여백은 현재 배율에서 물리 픽셀 단위로 반올림합니다. 노출형 메뉴는 화면 가장자리와의 48 DIP 여백도 반올림한 뒤 높이를 계산합니다. Android 16에서 160·163·166·177dpi로 측정한 라벨 너비를 적용했을 때 팝업 위치와 크기가 일치했습니다. 같은 글꼴도 플랫폼에 따라 글자 폭이 달라질 수 있습니다. 데스크톱 메뉴는 실제로 그리는 글자의 폭에 맞춰 너비를 정하고, 지정한 앵커 정렬을 유지합니다.

앱에서 직접 만든 기준 위젯에도 이 크기 규칙을 적용할 수 있습니다. `DropdownMenuPopup`에 넘기는 C#의 `Material3MenuPopupOptions.MatchExposedAnchorWidth` 또는 YAML의 `popup.matchExposedAnchorWidth`를 설정합니다. `true`는 기준 위젯의 너비를 사용하고, `false`는 목록 내용으로 너비를 정합니다. 어느 경우든 기준 위젯 주변의 가용 영역에 맞춰 높이를 정하며, 지정한 최대 너비와 창의 가용 너비를 지킵니다. 갤러리의 **DropdownMenuPopup** 페이지에서는 입력란과 버튼을 묶어 기준 위젯으로 사용합니다.

Material 메뉴를 닫았다가 다시 열면 마지막 스크롤 위치를 유지합니다. C#의 `ExposedDropdownMenu`나 YAML의 `ExposedDropdownMenuBox`에 `scrollOffset` 바인딩을 연결하면 앱에서 위치를 읽고 바꿀 수 있습니다. `DropdownMenu`와 `DropdownMenuPopup`에서는 팝업 옵션에 지정합니다. 위치는 논리 단위로 전달하며, 메뉴는 현재 스크롤 범위 안으로 조정한 값을 바인딩에 기록합니다. 마우스, 키보드, 스크롤바, 접근성 도구로 움직여도 같은 값이 갱신됩니다. 필터로 목록이 짧아지면 바뀐 범위에 맞춰 위치를 조정합니다. 갤러리의 **폴더 목록**을 맨 아래에서 연 뒤 닫고, 입력란을 클릭해 다시 열어 보세요. [Android 스크롤 상태](https://developer.android.com/reference/kotlin/androidx/compose/foundation/ScrollState) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

목록을 부드럽게 움직이려면 C#의 `UiMenuScrollOptions`나 YAML의 `scroll`을 사용합니다. `animatedTarget`에는 별도의 상태를 연결하고 목적지를 논리 단위로 지정합니다. 메뉴는 현재 범위에 맞춰 목적지를 조정하고, 이동을 마치거나 중단하면 실제 위치를 바인딩에 기록합니다. `maximumOffset`과 `viewportHeight`로 마지막에 측정한 스크롤 범위와 목록 높이를, `isAnimating`으로 이동 중인지 확인할 수 있습니다. 사용자가 직접 스크롤하거나 앱이 현재 위치를 바꾸거나 메뉴를 닫으면 이동을 중단합니다. 운영체제에서 애니메이션 줄이기를 설정하면 즉시 이동합니다. 갤러리에서 **맨 아래로 이동**을 눌러 위치가 바뀌는 모습을 확인할 수 있습니다.

터치스크린에서 열린 드롭다운을 위아래로 밀어 스크롤할 수 있습니다. 빠르게 밀어 손을 떼면 목록이 관성으로 움직이다 감속합니다. 움직이는 목록에 손을 대면 멈추고, 그다음 행을 탭하면 선택합니다. 드래그와 관성 스크롤 중에도 위치 바인딩이 갱신됩니다. 애니메이션 줄이기를 켜면 손을 떼는 순간 목록이 멈춥니다. C#과 YAML로 만든 일반 메뉴와 읽기 전용·편집형 입력란의 목록에서 동작합니다. [AndroidX 메뉴 소스](https://dl.google.com/dl/android/maven2/androidx/compose/material3/material3-android/1.5.0/material3-android-1.5.0-sources.jar) · [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs)

화면 읽기 프로그램이 켜져 있으면 목록 바깥을 눌렀을 때 닫기 요청만 처리합니다. 요청을 받아 목록을 닫은 뒤 한 번 더 누르면 뒤쪽 컨트롤을 조작할 수 있습니다. 앱이 닫기 요청을 받아도 목록을 열어 두는 경우에도 첫 입력은 목록에서 처리합니다. 화면 읽기 프로그램이 꺼져 있으면 목록을 닫는 입력이 뒤쪽 컨트롤에도 전달될 수 있습니다. [AndroidX 팝업 설정](https://dl.google.com/dl/android/maven2/androidx/compose/material3/material3-android/1.5.0/material3-android-1.5.0-sources.jar)

다른 창이 활성화되면 입력란에 연결된 목록과 드롭다운 메뉴에 닫기 요청을 보냅니다. 앱에서 열림 상태를 제어하면 요청을 받고도 목록을 열어 둘 수 있습니다. `DropdownMenu`와 `DropdownMenuPopup`에서 `dismissOnOutsidePress: false`를 지정하면 창을 전환해도 메뉴가 열려 있습니다.

입력란에 붙는 드롭다운 목록은 Windows 화면 키보드가 열리거나 X11 작업 영역이 바뀌면 가려지지 않은 영역에 맞춰 다시 배치됩니다. 빈 공간에 따라 목록이 입력란 위로 이동하거나 높이가 줄어들며, 포커스가 있는 항목은 계속 볼 수 있습니다. 입력란에서 편집 중이면 입력 포커스도 유지합니다. 공간이 너무 작아 목록이 가려져도 열림 바인딩은 유지되므로 공간이 돌아오면 다시 표시됩니다. 호스트가 `IPlatformBackend.PopupWorkArea` 또는 `UiFrameInfo.PopupWorkArea`에 더 좁은 영역을 주면 그 범위도 함께 적용하며, 닫기 애니메이션도 같은 영역에서 그립니다. [AndroidX 입력란 드롭다운 소스](https://dl.google.com/dl/android/maven2/androidx/compose/material3/material3-android/1.5.0/material3-android-1.5.0-sources.jar)

C#과 YAML에서 `DropdownMenu`, `DropdownMenuPopup`, `ExposedDropdownMenuBox`의 `surface`에 `Material3MenuSurfaceOptions`를 지정할 수 있습니다. 기본 메뉴는 `SurfaceContainer` 색상, 반지름 4의 모서리, 색조 높이 0과 그림자 높이 3을 사용합니다. 네 모서리에 같은 반지름을 쓰거나, 읽기 방향에 따라 모서리를 개별 지정하거나, 다각형 윤곽을 지정할 수 있습니다. C#의 `CutCorners`나 YAML의 `cutCorners`를 켜면 지정한 크기에 맞춰 모서리를 직선으로 깎습니다. 메뉴는 윤곽 안에만 내용을 그리고 윤곽 밖 클릭은 닫기로 처리합니다. 테두리는 윤곽을 따르고, 색조 높이는 테마의 `Surface` 색을 사용할 때 적용됩니다. 메뉴가 열리고 닫힐 때 그림자도 함께 움직입니다. 기본 윤곽선형 메뉴를 흰 배경과 그림자 높이 3 DIP에서 Android 16과 비교했습니다. 위쪽과 양옆의 그림자를 측정한 결과, 0~255 밝기 기준으로 평균 절대 차이는 방향별로 0.33~1.23이었습니다. [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

`DropdownMenu`와 `DropdownMenuPopup`의 `popup`에 `Material3MenuPopupOptions`를 지정하면 앵커의 아래, 위, 왼쪽, 오른쪽, 시작 쪽 또는 끝 쪽에 메뉴를 배치할 수 있습니다. `Start`, `End`, `offsetX`는 읽기 방향을 따릅니다. 원하는 위치에 공간이 부족하면 다른 후보를 차례로 확인하고 창 가장자리에 맞춥니다. `dismissOnOutsidePress`와 `dismissOnEscape`는 각각 설정할 수 있습니다. 두 옵션을 꺼도 항목을 선택하거나 열림 상태 바인딩을 바꾸면 메뉴를 닫을 수 있습니다. C#의 `WithPlacement`로 창 안 좌표를 직접 지정할 수도 있습니다. 입력란에 붙는 메뉴는 입력란 전용 위치 규칙을 따릅니다.

`DropdownMenu`와 `DropdownMenuPopup` 모두 직접 만든 `anchor`, 열림 상태 `expanded`, 이름이 있는 `groups`를 받을 수 있습니다. 표준 메뉴의 배경과 배치 기본값은 그대로 적용됩니다. 바깥을 누르거나 Esc 또는 보조 기술로 메뉴를 접으면 `popup.onDismissRequest`를 호출합니다. 콜백에서 열림 상태를 끄면 메뉴가 닫힙니다. 바인딩으로 직접 닫거나 메뉴 명령을 실행할 때는 이 콜백을 호출하지 않습니다. 두 메뉴는 시스템 표시줄과 화면 키보드가 가리지 않는 영역에 배치되며, 가려지는 범위가 바뀌면 위치를 다시 계산합니다. `popup.useWindowWorkArea`를 켜면 호스트가 제공한 팝업 작업 영역도 함께 적용합니다.

키보드 포커스를 받을 수 있는 메뉴는 뒤로 가기 키나 Alt+왼쪽 화살표로도 닫을 수 있습니다. 이때 Esc와 같은 닫기 요청을 보냅니다. 뒤로 가기에도 메뉴를 열어 두려면 YAML에서 `popup.dismissOnBack: false`, C#에서 `DismissOnBack = false`를 지정합니다. Esc 동작은 따로 설정합니다. [Android 팝업 속성](https://developer.android.com/reference/kotlin/androidx/compose/ui/window/PopupProperties.html)

`popup.maximumWidth`를 지정하면 메뉴는 그 너비 안에서 라벨과 슬롯을 배치합니다. `horizontalCandidates`와 `verticalCandidates`에 가로·세로 위치를 우선순위대로 지정할 수 있습니다. 좌표는 사용할 수 있는 영역의 왼쪽 위를 기준으로 합니다. 메뉴는 각 방향에서 공간이 충분한 첫 위치를 선택하고, 가능한 위치가 없으면 마지막 후보를 영역 안으로 옮깁니다. 한 방향을 생략하면 기본 배치를 따르고, 빈 목록을 지정하면 영역의 시작점에 맞춥니다. `useWindowWorkArea`를 켜면 작업 영역이 좌표 기준이 됩니다. C#의 `WithPlacementCandidates`는 현재 앵커, 실측한 메뉴 크기와 사용 가능 영역을 바탕으로 두 목록을 계산할 수 있습니다. [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

C#에서 `WindowPosition = new(x, y)`, YAML에서 `popup.windowPosition: { x: 300, y: 144 }`를 지정하면 사용 가능한 영역의 왼쪽 위를 기준으로 메뉴 위치를 정합니다. C#의 `WithPlacement`에도 같은 규칙이 적용됩니다. 메뉴는 오프셋을 적용한 뒤 전체가 들어오도록 위치를 옮깁니다. `ClippingEnabled` 또는 `clippingEnabled`를 `false`로 지정하면 메뉴가 요청한 위치에 열립니다. Windows와 Linux X11 앱에서는 메뉴가 창의 클라이언트 영역을 벗어나면 부모 창에 속한 네이티브 창으로 표시합니다. 부모 창에 키보드 포커스가 유지되며, 창 바깥에 표시된 항목도 클릭해 선택할 수 있습니다. Windows UI Automation과 Linux AT-SPI도 부모 창을 통해 바깥에 표시된 항목에 접근할 수 있습니다. 다른 창으로 포커스가 옮겨가면 메뉴가 닫힙니다. `DismissOnOutsidePress`(YAML의 `dismissOnOutsidePress`)를 `false`로 지정하면 메뉴가 열린 상태를 유지합니다. 마지막에 닫은 네이티브 메뉴를 다시 열 때는 기존 표시 표면을 재사용할 수 있습니다. 네이티브 창에는 메뉴 표면의 둥근 모서리, 직선으로 자른 모서리, 다각형이 반영됩니다. 네이티브 메뉴도 열고 닫을 때 Material 모션에 따라 크기가 바뀝니다. 열기 애니메이션은 첫 Vulkan 프레임을 제출한 뒤 시작하고, 닫는 동안 마우스 입력은 아래쪽 창으로 전달됩니다. Linux X11에서 창의 윤곽과 크기 전환에는 SHAPE 확장이 필요합니다. Windows와 컴포지터가 실행 중인 X11 데스크톱에서는 투명도도 바뀌며 그림자는 마우스 입력을 받지 않는 별도 레이어에 표시합니다. [AndroidX PopupProperties](https://developer.android.com/reference/kotlin/androidx/compose/ui/window/PopupProperties.html)

C#에서 `Focusable: false`, YAML에서 `focusable: false`를 지정하면 메뉴가 열린 동안에도 키보드 입력과 IME 조합이 기존 입력란에 남습니다. 마우스나 접근성 도구로 메뉴 항목을 실행할 수 있습니다. Esc는 키보드 포커스가 있는 컨트롤에 전달됩니다. `dismissOnOutsidePress: false`를 함께 지정하면 메뉴 밖의 입력란을 클릭해도 메뉴가 열린 채로 유지됩니다. Android 전용 창 옵션은 추가 구현이 필요합니다.

`DropdownMenuGroup`은 연속한 항목을 한 배경으로 묶고 접근성 도구에 그룹 이름을 전달합니다. 그룹에 마우스를 처음 올렸다가 빼면 Material 스프링으로 비활성 모서리 모양으로 전환합니다. 단독·첫째·가운데·마지막 그룹 모양과 기본·강조 색을 선택할 수 있습니다. 모서리, 내부 여백, 테두리, 높이에 따른 배경 색과 그림자도 지정할 수 있습니다. C#에서 `interactionSource`를 공유해 마우스가 올라간 상태를 전달할 수 있습니다. C#과 YAML에서 `DropdownMenu` 또는 `expanded`에 연결한 `DropdownMenuPopup`의 `groups`에 그룹 이름, 항목과 옵션을 지정합니다. C#의 `UiMenuOption.Decorative`나 YAML 항목의 `content`에 제목이나 표시용 위젯을 넣을 수 있습니다. C#의 `UiMenuOption.Embedded`나 YAML의 `interactive: true`와 `content`를 함께 사용하면 그룹 안에 버튼처럼 직접 조작할 수 있는 위젯을 넣을 수 있습니다. Tab으로 화면에 보이는 위젯에 포커스를 옮기고, 마우스나 키보드로 조작해도 메뉴는 열린 상태를 유지합니다. Esc를 누르면 메뉴가 닫히고 포커스가 메뉴를 열었던 버튼으로 돌아갑니다. `polygon`과 `inactivePolygon`을 지정하면 기본 윤곽과 비활성 윤곽 사이를 즉시 전환합니다. 배경, 테두리, 그림자, 콘텐츠와 누를 수 있는 영역은 화면에 보이는 윤곽을 따릅니다. Android와 그림자의 가장자리 픽셀에는 차이가 있을 수 있습니다. [갤러리 메뉴 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

Material 3 메뉴는 앵커에 가까운 지점을 기준으로 열릴 때 100%, 닫힐 때 80%를 향해 움직입니다. 크기와 투명도는 현재 테마의 스프링을 따릅니다. 방향이나 스프링이 바뀌어도 움직이던 속도를 이어갑니다. 닫히는 동안 보이는 메뉴의 입력과 접근성은 즉시 해제됩니다. 운영체제에서 움직임 줄이기를 켜거나 C#의 `UiMenuOptions.ReducedMotion`을 지정하면 즉시 표시하고 닫습니다. [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs)

기본 명령·체크·선택 항목의 제목과 보조 문구에는 Material 글자 스타일을 적용합니다. 그룹의 첫째·가운데·마지막 항목은 대기 상태의 모서리가 다릅니다. 항목을 체크하거나 선택하면 모서리와 배경색이 바뀌고 효과는 해당 윤곽 안에서 그려집니다. 색, 읽기 방향을 따르는 모서리, 안쪽 여백을 직접 지정할 수도 있습니다. `leadingSpacing`과 `trailingSpacing`은 라벨 앞뒤 간격을 조절합니다. 어느 읽기 방향에서도 메뉴 너비를 계산할 때와 화면에 그릴 때 같은 간격을 사용합니다. 체크하면 메뉴가 열린 상태로 유지되고 단일 선택을 완료하면 메뉴가 닫힙니다. YAML에서는 `checked`에 참·거짓 값을 연결하고, `radioGroup`과 `radioSelection`으로 단일 선택 항목을 묶습니다. `polygon`과 `selectedPolygon`으로 항목의 기본 윤곽과 선택 윤곽을 지정할 수 있습니다. C#에서 체크나 선택 상태에 쓸 앞쪽 아이콘을 지정하면 같은 위치에서 기본 아이콘을 교체합니다. `UiMenuItemSlots`로 제목, 보조 문구, 앞쪽, 선택 상태의 앞쪽, 뒤쪽에 위젯을 넣을 수 있습니다. YAML에서는 항목의 `slots`에 지정합니다. 키보드 포커스와 실행은 메뉴 항목이 맡으며, 접근성 도구에는 항목의 `label`을 전달합니다. 선택 상태에서만 보이는 앞쪽 아이콘은 FastSpatial을 따라 가로로 펼쳐지거나 접히며, FastEffects로 서서히 나타나거나 사라집니다. 라벨은 아이콘이 차지하는 공간을 따라 움직입니다. 메뉴는 아이콘과 라벨을 모두 잰 너비를 유지하고 뒤쪽 콘텐츠는 제자리에 둡니다. 오른쪽에서 왼쪽으로 읽는 화면에서는 반대 방향으로 펼쳐집니다. 선택 배경색은 Oklab 색 공간에서 FastEffects로 전환합니다. 모션 줄이기를 켜면 새 상태를 즉시 적용합니다. [메뉴 항목 소스](../src/Duxel.Material3/MenuItems.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

## 스크림과 드래그 핸들, 세그먼트 버튼

`Scrim`은 크기가 정해진 영역을 기본 불투명도 32%의 Material 배경 덮개로 채웁니다. 색과 불투명도를 바꿀 수 있으며, 접근성 이름과 닫기 동작을 연결할 수 있습니다. [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs)

`VerticalDragHandle`은 값 바인딩 없이도 호출자가 관리하는 드래그 상태를 표시할 수 있습니다. C#에서 옵션과 필요한 경우 `UiInteractionSource`를 넘기거나 YAML에서 `value`를 생략하세요. 손잡이를 누르면 누름 모양을 표시하고, 공유 소스에 드래그가 들어오면 드래그 모양을 우선 표시합니다. 손잡이의 크기가 바뀌면 그에 맞춰 배치한 뒤 새 모양을 그립니다. 물결 효과도 바뀐 모양 안에 표시합니다. C#에서 `MinimumTargetSize`를 `0`으로 지정하거나 YAML에서 `minimumTargetSize: 0`을 지정하면 손잡이 모양의 크기만큼만 누를 수 있습니다. 포인터 캡처와 값 변경은 상위 컨트롤이 맡습니다. 값 바인딩을 넘기면 좌우로 끈 거리, 방향키, 접근성 범위 동작으로 값을 조절할 수 있습니다. 이 방식에서는 세 상태가 같은 공간을 써서 끄는 동안 배치가 흔들리지 않습니다. 터치나 펜 입력이 취소되면 공유 드래그 상태가 끝나고 마지막으로 적용한 값이 남습니다.

기본 손잡이는 대기 상태에서 4 × 48 DIP, 누르거나 끌 때 12 × 52 DIP입니다. 최소 조작 영역은 가로·세로 48 DIP이며 C#의 `MinimumTargetSize`나 YAML의 `options.minimumTargetSize`로 바꿀 수 있습니다. `rest`, `pressed`, `dragged`에서 각 상태의 크기와 색을 지정합니다. 외곽선에는 공통 반지름, 개별 모서리, 다각형과 직선·베지어 곡선 경로를 쓸 수 있습니다. 개별 모서리와 경로는 읽기 방향이 바뀌면 좌우가 뒤집힙니다. Duxel의 물결 효과는 현재 외곽선 안에 표시되며 모션 줄이기 설정을 따릅니다. Android의 플랫폼 물결 효과는 검증이 남아 있습니다. [AndroidX 손잡이 소스](https://dl.google.com/dl/android/maven2/androidx/compose/material3/material3-android/1.5.0/material3-android-1.5.0-sources.jar) · [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

`MultiChoiceSegmentedButtonRow`는 여러 항목을 한 줄에 놓고 각 항목을 독립적으로 켜고 끕니다. 기본 모양은 읽기 방향에 맞춰 행의 양끝을 둥글게 표시하며, 접근성 도구에 항목별 선택·비활성 상태를 전달합니다. C#과 YAML에서 항목별 `colors`, `border`, `corners` 또는 `cornerRadius`, `contentPadding`, `icon`을 지정할 수 있습니다. 항목의 선택 여부와 활성 상태에 따라 배경·글자·테두리 색을 정합니다. 모서리와 가로 여백은 읽기 방향을 따르며, 선택 배경과 눌림 효과는 같은 경계 안에서 그립니다. C#에서는 `UiMenuIcon`으로 아이콘을 직접 지정하고 상호작용 상태를 공유할 수도 있습니다. 두꺼운 테두리를 쓸 때는 행의 `space`를 테두리 두께에 맞출 수 있습니다. 인접한 테두리는 그 너비만큼 겹치며 선택·누름·포커스 상태에 따라 그리기 순서가 바뀝니다. 겹치는 영역은 두 항목의 클릭 범위에 절반씩 속합니다. [Android 항목별 옵션](https://developer.android.com/reference/kotlin/androidx/compose/material3/MultiChoiceSegmentedButtonRowScope) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

`SingleChoiceSegmentedButtonRow`에도 같은 모양 옵션을 지정할 수 있습니다. C#에서는 `Material.SegmentedButton`으로 항목을 만들고, YAML에서는 `items`의 각 항목에 `value`, `label`, `options`를 적습니다. 라디오 그룹에서는 한 항목을 선택하고 방향키로 읽기 순서에 따라 이동합니다. C#의 `InteractionSource`나 YAML의 `interactionSource: { ref: … }`로 누름과 포커스 상태를 공유할 수 있습니다. 항목을 선택하면 색이 즉시 바뀌고 파문은 해당 항목 안에서 재생됩니다. 행의 `space`로 테두리가 겹치는 폭을 정하면 선택되거나 조작 중인 항목의 테두리가 앞에 그려집니다. [Android 단일 선택 옵션](https://developer.android.com/reference/kotlin/androidx/compose/material3/SingleChoiceSegmentedButtonRowScope) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

두 행 모두 버튼 면의 너비가 같습니다. `width: 0`이면 각 버튼에 필요한 너비 중 가장 큰 값으로 맞추며 기본 최소 너비는 58 DIP입니다. 행 전체 너비에서는 항목 사이에 겹치는 테두리 폭을 한 번씩 뺍니다. 상위 레이아웃이 더 좁으면 그 너비에 맞춥니다. 각 버튼은 측정한 높이를 유지한 채 행의 세로 중앙에 놓입니다. 기본 버튼 면은 40 DIP부터 시작합니다. C#의 `PrecisionPointerSizing` 또는 YAML의 `options.precisionPointerSizing`을 켜면 36 DIP부터 시작합니다. 두 경우 모두 조작 영역은 최소 48 DIP이고, 콘텐츠 때문에 버튼 면이 더 높아지면 조작 영역도 그 높이에 맞춥니다.

두 행에서 항목 옵션에 `icons: { active: Check, inactive: More }`를 쓰면 선택 여부에 따라 같은 자리에서 두 아이콘이 서서히 교체됩니다. 선택 아이콘만 있으면 선택할 때 읽기 시작 쪽 아래 모서리에서 커지며 나타납니다. 선택을 해제하면 아이콘이 즉시 사라지고 글자가 가운데로 돌아옵니다. 글자 이동에는 현재 Material 테마의 표준 또는 Expressive 스프링을 씁니다. `icons: { active: null }`을 쓰면 두 상태 모두 아이콘 없이 표시하고, 기존 `icon` 옵션은 두 상태에 같은 아이콘을 그립니다. 위젯이나 운영체제에서 동작 줄이기를 켜면 아이콘과 글자가 바로 최종 위치에 표시됩니다. C#에서는 `ActiveContent`와 `InactiveContent`에 직접 만든 `UiMenuIcon`을 지정할 수 있습니다. [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

두 행 모두 항목의 둥근 모서리 대신 `polygon`을 지정할 수 있습니다. 정다각형은 `sides`와 `rotationDegrees`, 직접 지정한 꼭짓점은 `vertices`를 씁니다. 곡선이나 여러 윤곽으로 이루어진 모양은 C#에서 `Material3SurfacePolygon.FromPath`, YAML에서 `contours`로 지정합니다. YAML의 윤곽마다 `start`와 `segments`를 적습니다. 각 구간의 끝점은 `end`로 지정하고, 2차 베지어 곡선에는 `control1`, 3차 베지어 곡선에는 `control1`과 `control2`를 함께 지정합니다. 좌표는 0에서 1 사이이며 각 윤곽은 시작점으로 자동으로 닫힙니다. 홀짝 채우기 규칙으로 구멍이나 서로 떨어진 영역을 만들 수 있습니다. 곡선은 정규화 좌표에서 허용 오차 1/4096으로 한 번 펼치며, 전체 꼭짓점은 최대 256개입니다. 배경과 테두리, 눌림 효과, 글자 잘림, 클릭 범위가 같은 윤곽을 따릅니다. 좌우 좌표는 읽기 방향을 따릅니다. [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

C#의 `Material3SegmentedButtonOptions.Content` 또는 YAML의 `options.content`에 위젯을 넣어 라벨과 고정 아이콘을 구성할 수 있습니다. 접근성 도구는 항목의 기존 `label`을 이름으로 읽습니다. 기본 설정에서는 버튼 전체가 선택 영역입니다. 안쪽 버튼을 따로 조작하려면 라벨 위젯을 넣고 C#에서 `InteractiveLabel`, YAML에서 `options.content.interactiveLabel`을 켭니다. 라벨 영역은 선택 상태가 바뀌어도 같은 위치에 머물고, 마우스·키보드·접근성 입력을 안쪽 컨트롤에 전달합니다. 라벨 바깥을 누르면 분할 버튼이 선택됩니다. 분할 버튼을 비활성화하면 안쪽 컨트롤도 비활성화됩니다. 좁은 버튼에서는 위젯에 배정한 영역을 벗어난 부분을 자릅니다.

선택 여부에 따라 서로 다른 위젯 아이콘을 표시하려면 C#에서 `Material3SegmentedButtonContent.Icons`에 `Material3SegmentedButtonIconContent`를 지정하거나, YAML에서 `options.content.icons.active`와 `options.content.icons.inactive`를 작성합니다. 크기가 다른 두 아이콘도 같은 자리에서 교체되고 라벨은 제자리를 유지합니다. 선택 상태에만 아이콘을 지정하면 읽기 시작 쪽 아래에서 커지며 나타납니다. 동작 줄이기를 켜면 전환 없이 아이콘을 바꿉니다. 한 항목에는 한 가지 아이콘 지정 방식을 사용합니다. 기존 글리프에는 `options.icons`를 씁니다. [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

고정 또는 상태별 위젯 아이콘을 따로 조작하려면 C#에서 `InteractiveIcon`, YAML에서 `options.content.interactiveIcon`을 켭니다. 교체 중에도 현재 상태의 아이콘이 같은 자리에서 입력을 받습니다. 포커스가 있던 아이콘이 바뀌면 새 아이콘으로 포커스가 이동하고, 포커스를 받을 아이콘이 없으면 분할 버튼으로 돌아갑니다. 이전 아이콘을 누른 채 상태가 바뀌면 그 입력을 취소합니다. [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs)

상태 바인딩을 받는 독립형 `BottomSheet`는 너비와 높이를 정한 `Dux.Stack`에서 배경 위젯 뒤에 놓습니다. 시트는 그 영역의 아래쪽에 표시되며, 가리지 않은 버튼과 입력란을 계속 사용할 수 있습니다. 일부 펼침 높이는 할당된 높이의 절반과 콘텐츠를 모두 펼친 높이 중 작은 값입니다. 두 위치가 겹친 뒤 콘텐츠가 커지면 완전히 펼친 상태로 전환합니다. 기본 최대 너비는 640이며 `maxWidth`를 `null`로 지정하면 가로 공간을 모두 사용합니다. 시트 안에 키보드 포커스가 있을 때 Esc로 접거나 닫을 수 있고, 사용자가 닫은 시트는 전환이 끝난 뒤 `onDismiss`를 호출합니다. 기존 Boolean 바인딩은 고정 높이 오버레이를 엽니다. 세 종류의 상태 기반 시트 모두 `dragHandle`로 손잡이 모양을 바꿀 수 있습니다. `options.contentInsets`에서 손잡이와 본문을 둘러싼 여백을 지정하면 여백을 포함해 펼친 높이를 정합니다. 독립형 시트는 본문을 아래쪽 시스템 표시줄이나 화면 키보드가 가리는 영역 위에 배치합니다. C#의 `Material3StandaloneBottomSheetOptions.WindowInsets` 또는 YAML의 `options.windowInsets`로 여백을 직접 지정할 수 있습니다. 빈 값을 지정하면 자동 여백이 꺼집니다. 스캐폴드는 설정한 접힌 높이를 사용합니다. 독립형 시트가 열려 있으면 뒤로 가기 키와 창 양쪽 가장자리의 터치 제스처로 조작할 수 있습니다. 가장자리에서 안쪽으로 밀면 시트가 줄어들며 전환을 미리 보여 줍니다. 짧게 밀고 놓으면 원래 크기로 돌아옵니다. 끝까지 밀면 완전히 펼친 시트는 일부 펼친 위치가 있을 때 그 위치로 내려갑니다. 더 내려갈 위치가 없으면 닫힌 뒤 `onDismiss`를 호출합니다. 모달은 뒤로 가기를 먼저 받습니다. 키보드를 닫는 첫 가장자리 제스처에서는 시트가 움직이지 않습니다. `dismissOnBack: false`로 뒤로 가기를 끄고 `allowMouseBackGesture: true`로 마우스 드래그를 켤 수 있습니다. [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

## 화면 배치와 시트

### Scaffold

`Scaffold`는 부모가 배정한 영역을 채우고 본문, 상단 바, 하단 바, 스낵바 호스트와 플로팅 작업 버튼을 배치합니다. `Material3FabPosition`에서 `Start`, `Center`, `End`, `EndOverlay`를 지정할 수 있습니다. 시작과 끝은 읽기 방향을 따릅니다. `EndOverlay`를 쓰면 버튼이 하단 바 위에 겹치고, 나머지 위치에서는 하단 바 위쪽에 놓입니다. 스낵바는 시스템 여백을 제외한 가로 영역의 가운데에 놓입니다. 버튼이 있으면 버튼 위에, 없으면 하단 바나 하단 여백 위에 나타납니다.

시스템 바에서 가져온 여백을 바꾸려면 C#의 `ContentWindowInsets` 또는 YAML의 `contentWindowInsets`를 지정하세요. 상단 바나 하단 바가 있는 변에는 해당 바의 높이를 본문 여백으로 적용합니다. 본문 위젯을 직접 넘기면 스캐폴드가 여백을 적용하고 중첩된 뷰에서 같은 여백을 다시 적용하지 않도록 처리합니다. C#에서 콘텐츠 팩터리를 쓰면 `padding.Apply(body)`를 스크롤 영역 안쪽처럼 필요한 위치에 배치할 수 있습니다. 높이를 고정하려면 `Height` 또는 YAML의 `options.height`를 지정합니다. [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel) · [AndroidX 스캐폴드 소스](https://dl.google.com/dl/android/maven2/androidx/compose/material3/material3-android/1.5.0/material3-android-1.5.0-sources.jar)

### 바텀 시트

`BottomSheetScaffold`는 시트에 가려지지 않은 본문을 계속 조작할 수 있게 합니다. 상태 바인딩에는 C#의 `Hidden`, `PartiallyExpanded`, `Expanded` 또는 YAML의 정수 `0`, `1`, `2`를 씁니다. 높이를 지정하지 않으면 스캐폴드는 부모가 배정한 높이를 채웁니다. 세로 제약이 없으면 상단 바와 일부 펼침 여백을 포함한 본문 높이, 그리고 펼친 시트 높이 중 큰 값에 맞춥니다. 높이를 고정하려면 C#의 `Height` 또는 YAML의 `options.height`를 지정합니다. 펼친 시트는 자체 콘텐츠 높이에 맞추며 스캐폴드 높이를 넘지 않습니다. `expandedHeight`로 높이를 지정할 수 있고, `allowHidden`을 켜면 시트를 숨길 수 있습니다. `skipPartiallyExpanded`를 켜면 일부 펼침 위치를 건너뜁니다. 창이나 콘텐츠 크기 때문에 요청한 위치를 만들 수 없으면 가능한 위치를 표시하고, 배치 여건이 바뀌면 요청한 위치를 다시 적용합니다. 기존 Boolean 바인딩은 지정한 높이에서 접힘과 펼침을 사용합니다. 목록을 위로 끌면 시트가 먼저 펼쳐집니다. 아래로 끌면 드래그를 시작한 `Dux.ScrollView`와 바깥 스크롤 영역이 먼저 맨 위에 닿습니다. 스와이프를 켜면 화면 읽기 프로그램에서 시트를 펼치거나 접을 수 있습니다. 각 동작은 이동할 위치가 있을 때만 나타나며, 숨기기를 허용하면 시트를 닫는 동작도 제공됩니다. 화면 읽기 프로그램이 읽는 시트 이름은 `accessibilityLabel`로 지정합니다. Windows는 ExpandCollapse와 닫기용 Invoke를 사용하며, Linux AT-SPI는 동작별 이름을 제공합니다. 기본 표면은 `SurfaceContainerLow` 색, 반지름 28의 위쪽 모서리, 높이 1의 그림자를 사용합니다. `surface`에서 위쪽 모서리 반지름, 배경색, 글자색, 색조 높이와 그림자 높이를 지정할 수 있습니다. `Surface`와 세 종류의 상태 기반 시트는 바깥에서 이어받은 높이에 각자의 색조 높이를 더합니다. 현재 테마의 `Surface` 색에만 색조를 입히며, `TonalElevationScope`에서 적용 여부를 지정할 수 있습니다. 펼치거나 드래그를 놓으면 AndroidX 표준·Expressive의 DefaultSpatial 스프링으로 이동하고, 명령으로 접거나 숨길 때는 FastEffects를 사용합니다. 손을 뗄 때의 속도를 이어받으며 모션 감소 설정을 따릅니다. 펼치는 스프링이 최고 위치를 잠깐 넘어가면 배경과 그림자가 세로로 늘어나 뷰포트의 바닥을 채웁니다. 안쪽 콘텐츠는 시트 위쪽과 함께 움직이며 크기를 유지합니다. 스캐폴드·일반·모달 시트에 같은 동작을 적용합니다. [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

상태 바인딩을 받는 `ModalBottomSheet`도 같은 세 위치를 사용합니다. `skipPartiallyExpanded`가 꺼져 있으면 본문이 짧을 때도 일부 펼침 상태를 유지합니다. 이때는 완전히 펼친 높이와 같습니다. 본문이 자라 두 높이가 달라지면 시트가 완전히 펼쳐집니다. 시트가 화면의 절반보다 높을 때만 일부 펼침 위치를 만들려면 `legacyPartialAnchor`를 켜면 됩니다. 완전히 펼친 상태에서 Esc나 뒤로 가기 키를 누르거나 가장자리 제스처를 완료하면 절반 높이로 내려갑니다. 한 번 더 조작하면 닫힙니다. 절반 높이로 내려갈 수 없는 시트는 한 번에 닫힙니다. 열려 있는 동안에는 뒤쪽 화면의 포인터와 키보드 입력을 차단하고, 닫히면 기존에 시트를 연 컨트롤로 포커스를 되돌립니다. 옵션에서 최대 너비, 스와이프, 손잡이, 바깥 클릭과 Esc로 닫기를 설정할 수 있습니다. 기존 Boolean 바인딩은 고정 높이를 사용합니다. 상태 바인딩을 쓰는 모달에서도 대화상자에 펼치기·접기·닫기 동작을 제공합니다. 화면 읽기 프로그램에서 닫아도 시트를 연 컨트롤로 포커스가 돌아갑니다. 모달도 같은 표면 옵션을 씁니다. 기본 그림자 높이는 0이며, 배경 화면에 불투명도 32%의 테마 색을 덧씌웁니다. `scrimColor`로 그 색을 바꿀 수 있습니다. YAML 색상은 `'#RRGGBB'` 또는 `'#RRGGBBAA'`처럼 따옴표로 감쌉니다. C#에서 `CutCorners`, YAML에서 `cutCorners`를 켜면 모서리를 직선으로 깎습니다. 모서리 크기는 표면 외곽선, 내용 자르기, 포인터 판정, 그림자에 모두 적용됩니다. 모서리마다 크기를 지정하려면 `Corners`를 쓰고, 외곽선을 직접 지정하려면 `Polygon`을 쓰세요. 모달은 열거나 펼칠 때 DefaultSpatial, 명령으로 접거나 닫을 때 FastEffects를 씁니다. 스크림의 불투명도는 별도의 DefaultEffects 스프링으로 바뀝니다. [Android 일부 펼침](https://developer.android.com/develop/ui/compose/components/bottom-sheets-partial) · [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

창 가장자리에서 안쪽으로 끌면 모달 바텀 시트가 AndroidX의 배율에 따라 가로로 최대 48 DIP, 세로로 최대 24 DIP 줄어듭니다. 안쪽 내용의 가로세로 비율은 유지합니다. 조금만 끌고 놓거나 터치가 끊기면 시트가 원래 크기로 돌아오고 기존 포커스도 유지됩니다. YAML의 `options.dismissOnBack: false` 또는 C#의 `DismissOnBack = false`로 Back이나 가장자리 제스처가 시트를 닫지 않게 할 수 있습니다. 터치는 기본으로 쓸 수 있습니다. 상태 바인딩을 쓰는 시트에서 `AllowMouseBackGesture`를 켜면 마우스로도 끌 수 있습니다. 동작 줄이기를 켜면 크기 변화를 생략합니다. Boolean 바인딩을 쓰는 고정 높이 시트는 부분 펼침을 거치지 않고 닫힙니다. Android는 시스템에서 제스처 진행률을 받으며, Duxel은 창 가장자리의 입력으로 진행률을 계산합니다. [Android 예측형 뒤로 가기](https://developer.android.com/develop/ui/compose/system/predictive-back)

호스트가 창을 가리는 화면 키보드를 보고하고 닫기 요청을 받으면, 첫 Back은 키보드만 내립니다. 두 종류의 모달 바텀 시트 모두 입력란과 포커스가 제자리에 남고, 다음 Back부터 시트의 닫기 설정을 따릅니다. 시트의 Back 닫기를 꺼도 키보드는 Back으로 내릴 수 있으며, Escape는 별도의 닫기 설정을 따릅니다.

앱의 표시줄 색은 `ui.WindowBarAppearance`로 읽습니다. 운영체제 표시줄은 시스템 색을 유지합니다. [AndroidX 모달 시트 소스](https://dl.google.com/dl/android/maven2/androidx/compose/material3/material3-android/1.5.0/material3-android-1.5.0-sources.jar)

사용자가 모달 바텀 시트를 닫으면 상태는 먼저 `Hidden`으로 바뀌고, 닫기 애니메이션이 끝난 뒤 `onDismiss`가 한 번 호출됩니다. 닫히는 도중 다시 열면 예약된 콜백을 취소합니다. 동작 줄이기를 켜면 닫기 동작을 즉시 마칩니다. 코드에서 상태를 직접 `Hidden`으로 바꿔 닫을 때는 콜백이 실행되지 않습니다. 갤러리 예제에서 닫기가 완료된 횟수를 확인할 수 있습니다.

상태 기반 모달과 고정 높이 모달은 닫힘이 끝날 때까지 뒤쪽 화면의 클릭과 키 입력을 막습니다. 닫힘이 끝나면 시트를 열었던 컨트롤로 포커스가 돌아갑니다. 가림막을 투명하게 설정해도 같은 방식으로 동작합니다. 시스템에서 동작 줄이기를 켜면 고정 높이 모달도 애니메이션 없이 닫힙니다.

모달 바텀 시트는 호스트가 알려 준 창 위쪽과 아래쪽의 가림 영역을 반영합니다. 같은 쪽에서 시스템 바와 화면 키보드가 겹치면 더 큰 여백을 사용합니다. 시트가 열리거나 위치를 바꿀 때는 화면에 보이는 위치를 기준으로 위쪽 가림 영역과 겹치는 만큼만 본문에 여백을 더합니다. 시트 표면은 창 가장자리까지 이어지고, 스크롤하는 본문은 아래쪽 가림 영역 위에 놓입니다. 시스템 바나 화면 키보드가 창을 더 많이 가리면 본문을 스크롤해 포커스가 있는 입력란을 드러냅니다. 입력란의 포커스는 유지됩니다. X11에서 데스크톱이 화면 키보드가 차지하는 만큼 작업 영역을 줄일 때도 같은 방식으로 동작합니다. 값을 직접 지정하려면 C#의 `Material3ModalBottomSheetOptions.WindowInsets` 또는 YAML의 `options.windowInsets`를 사용하세요. 호스트 여백을 없애려면 직접 지정하는 값을 모두 0으로 설정하세요. 본문 안에 고정 여백을 더하려면 `contentInsets`를 사용하세요. 사용자 지정 플랫폼 백엔드는 `IPlatformBackend.WindowInsets`로 가림 영역을 전달할 수 있습니다. 갤러리의 창 여백 미리 보기에서는 예시 값을 사용합니다. [AndroidX 모달 시트 소스](https://dl.google.com/dl/android/maven2/androidx/compose/material3/material3-android/1.5.0/material3-android-1.5.0-sources.jar)

시트 안의 `Scaffold`나 앱 바에는 시트가 이미 반영한 시스템 여백을 제외한 값만 전달합니다. 시트는 오버레이의 영역을 기준으로 여백을 계산하므로 뒤쪽 페이지의 여백 설정은 시트에 영향을 주지 않습니다.

C#의 `SecurePolicy`와 YAML의 `options.securePolicy`는 기본값 `Inherit`로 앱 창의 캡처 정책을 따릅니다. Windows 10 버전 2004 이상에서 `SecureOn`은 시트를 캡처에서 제외하고, `SecureOff`는 시트 캡처를 허용합니다. 앱 창과 정책이 다르면 Duxel이 시트를 별도 창에 표시합니다. 시트와 그 안에서 열린 팝업은 닫힘 애니메이션 중에도 같은 정책을 유지합니다. 앱 창 전체를 캡처에서 제외하려면 시작 전에 `DuxelWindowOptions.ExcludeFromCapture`를 지정하세요. 창의 캡처 정책을 따르는 Windows 캡처 API에 이 설정이 적용됩니다. X11 실행기는 시트를 그리기 전에 캡처 제외 요청을 거부합니다. Windows 갤러리의 **ModalBottomSheet** 페이지에서 **캡처에서 제외할 시트 열기**를 누르면 앱 창과 다른 정책을 확인할 수 있습니다. [Windows 캡처 제외 API](https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-setwindowdisplayaffinity)

Duxel은 시트와 그림자, 같은 창에 그리는 메뉴·툴팁이 차지하는 영역에 맞춰 별도 창의 크기를 정합니다. 큰 앱 창에서 작은 시트를 열 때도 기존 메모리 한도는 이 영역에 적용됩니다.

배경막을 눌러 시트를 닫을 수 있으면 화면 읽기 프로그램에도 별도의 닫기 동작을 제공합니다. C#의 `ScrimDismissLabel`이나 YAML의 `options.scrimDismissLabel`로 동작 이름을 지정하세요. `ShowScrim = false` 또는 `options.showScrim: false`를 설정하면 배경을 어둡게 하지 않고 바깥을 클릭해도 시트가 열린 상태를 유지합니다. 시트 뒤쪽 화면은 그대로 조작할 수 없습니다. 배경막 색을 투명하게 지정한 경우에는 바깥 클릭으로 닫는 설정이 그대로 적용됩니다. [AndroidX 배경막 소스](https://dl.google.com/dl/android/maven2/androidx/compose/material3/material3-android/1.5.0/material3-android-1.5.0-sources.jar)

포인터와 접근성 도구는 화면에 그려진 외곽선을 따라 시트와 배경막을 구분합니다. 바깥 클릭으로 닫도록 설정하면, 시트가 창을 가득 채워도 둥근 모서리, 깎인 모서리, 사용자 지정 외곽선의 구멍으로 보이는 배경막을 눌러 닫을 수 있습니다.

상태 바인딩을 받는 모달은 `title`을 접근성 이름으로 사용합니다. 화면 제목, 버튼, 여백은 전달한 콘텐츠에서 지정합니다. `options.showBuiltInHeader`를 켜면 데스크톱 제목과 손잡이가 없을 때의 닫기 버튼을 표시합니다. 고정 높이 Boolean 오버로드에는 기존 제목이 표시됩니다. 일반 시트나 모달에서 `allowHidden: false`를 지정하면 사용자 제스처로는 허용된 최하단 위치까지만 이동합니다. 모달은 호출자가 바인딩으로 직접 닫을 수 있습니다.

일반·모달 시트의 손잡이, 뒤로 가기, 접근성 동작은 시트가 마지막으로 정착한 위치를 따릅니다. 일부 펼친 위치에서 위로 움직이는 동안에는 펼치기 동작이 유지되며, 완전히 펼쳐진 뒤 접기로 바뀝니다. 모달의 손잡이와 시트 접근성 동작은 처음 열리는 애니메이션이 끝난 뒤 사용할 수 있습니다. 짧은 시트에서 두 위치의 높이가 같으면, 펼치고 접을 때 화면 위치는 그대로이고 상태만 바뀝니다. [AndroidX 시트 소스](https://dl.google.com/dl/android/maven2/androidx/compose/material3/material3-android/1.5.0/material3-android-1.5.0-sources.jar)

세 시트의 `gestureThresholds`에서 이동 거리와 속도 기준을 지정할 수 있습니다. 기본값은 56 DIP와 초당 125 DIP입니다. 움직임이 멈춘 상태에서 놓으면 가장 가까운 위치에 정착합니다. 기준 속도 이상으로 놓으면 움직이던 방향의 다음 위치로 이동합니다. 그보다 느리면 움직이던 방향으로 얼마나 이동했는지에 따라 위치를 정합니다.

두 위치의 정중앙에서 멈춰 놓으면 AndroidX에 나중에 등록한 위치를 선택합니다. 표준 스캐폴드에서는 일부 펼침보다 숨김 위치를 나중에 등록하므로 두 위치 사이의 정중앙에서 놓으면 숨깁니다. 독립형과 모달 시트는 AOSP 기본값인 초당 8,000 DIP를 놓는 속도의 상한으로 사용합니다. 숨김 위치까지 125 DIP 이내에서 아래로 끌어 놓으면 남은 거리의 비율을 제곱해 속도를 줄입니다. 감속 전에 이동 기준 속도를 넘었다면 감속 후에도 그 기준을 유지합니다. 모달을 끌어 닫을 때는 실제로 놓은 위치에서 위치 스프링을 시작하고, 뒤쪽의 어두운 막은 별도로 희미해집니다. 독립형 시트의 기본 색조 높이는 1 DIP입니다. [AndroidX 시트 소스](https://dl.google.com/dl/android/maven2/androidx/compose/material3/material3-android/1.5.0/material3-android-1.5.0-sources.jar) · [AOSP 최대 속도 기본값](https://android.googlesource.com/platform/frameworks/base/+/refs/heads/android16-release/core/res/res/values/config.xml#3073)

`Material3SheetState`에서 현재 위치, 목표 위치, 오프셋, 표시와 애니메이션 상태를 읽습니다. 상태 객체의 허용 위치가 시트 옵션보다 우선하고, 승인 조건으로 요청을 거절할 수 있습니다. UI 스레드에서 `ShowAsync()`, `ExpandAsync()`, `PartiallyExpandAsync()`, `HideAsync()`로 해당 위치에 도달할 때까지 기다립니다. 거절되거나 해당 위치를 사용할 수 없으면 false를 반환합니다. 새 요청이나 드래그가 시작되면 앞선 대기가 취소됩니다. 토큰을 취소하면 대기가 끝나고 시트는 계속 움직일 수 있습니다. YAML의 `Material.SheetState` 입력은 `state: { ref: Sheet }`로, 정수 바인딩은 `state: { bind: Sheet }`로 넘깁니다.

기본 손잡이와 직접 만든 손잡이 모두 위쪽에 공간이 있으면 그곳에 기본 Material 툴팁을 표시합니다. 마우스를 올리거나 키보드로 포커스를 옮기거나 터치로 제자리를 길게 누르면 안내가 열립니다. 마우스로 누르면 끌기 전에 툴팁을 닫습니다. 길게 누른 손가락을 떼면 손잡이 동작을 실행하지 않고 안내만 닫힙니다. C#의 `DragHandleTooltip` 또는 YAML의 `options.dragHandleTooltip`에서 문구를 지정하고, `null`을 지정하면 안내를 숨길 수 있습니다.

상태형 모달과 고정 높이 모달 모두 호스트가 알려 준 위아래 가림 영역을 반영합니다. `open`으로 여닫는 고정 높이 모달은 시트 높이를 유지하고, 화면 키보드가 올라오면 본문을 줄여 포커스된 입력란이 보이도록 스크롤합니다.

Windows에서는 현재 모니터의 작업 영역을 기준으로 시스템 바가 창 가장자리를 가리는 범위를 계산합니다. Windows 셸에서 화면 키보드가 열리거나 닫혔다는 알림을 받으면 키보드 여백을 갱신합니다. 키보드가 창 가운데에 떠 있고 가장자리에 닿지 않으면 가장자리 여백은 그대로입니다. 갤러리의 모달 시트에서 메모 입력란을 눌러 화면 키보드와 함께 확인할 수 있습니다. [Win32 모니터 작업 영역](https://learn.microsoft.com/en-us/windows/win32/api/winuser/ns-winuser-monitorinfo) · [Win32 화면 키보드 알림](https://learn.microsoft.com/en-us/windows/win32/api/shobjidl_core/nn-shobjidl_core-iframeworkinputpanehandler)

X11에서는 창 관리자가 활성 데스크톱과 올바른 `_NET_WORKAREA`를 제공하면 그 작업 영역을 반영합니다. 창을 옮기거나 데스크톱을 전환하거나 작업 영역이 바뀌면 여백을 다시 계산합니다. 별도의 영역을 예약하는 X11 화면 키보드는 작업 영역에 반영될 수 있습니다. 떠 있는 키보드나 영역을 예약하지 않는 키보드의 위치는 별도로 전달받지 못합니다. [EWMH 명세](https://specifications.freedesktop.org/wm/latest-single/)

`surface.corners`에서 읽기 방향을 기준으로 모서리마다 반지름을 정하거나 `surface.polygon`으로 윤곽을 지정할 수 있습니다. 스프링으로 움직이는 동안에도 시트와 그 안의 콘텐츠가 이 윤곽에 맞춰 그려집니다. 스캐폴드와 모달 시트의 `options.useFullWidth`를 켜면 너비 제한을 해제할 수 있습니다. 스캐폴드의 `options.containerColor`와 `options.contentColor`는 상단 바가 놓이는 영역을 포함해 시트 뒤쪽 화면에 적용합니다.

`Material3BottomSheetScaffoldState`는 시트 위치와 스낵바 대기열을 함께 관리합니다. 기본 시트는 일부 펼친 상태에서 시작하며 완전히 펼칠 수 있습니다. YAML에서는 `{ type: BottomSheetScaffoldState }`를 선언해 `scaffoldState`에 연결합니다. `SnackbarHostState.ShowSnackbar`로 기본 호스트에 알림을 보내거나 `snackbarHost`에 사용자 지정 호스트를 넣을 수 있습니다. 스낵바는 가로 가운데에 놓입니다. 시트가 마지막으로 정착한 곳이 일부 펼침 위치면 스낵바가 시트 위쪽을 따라가고, 완전히 펼치거나 숨긴 위치에 정착하면 스캐폴드 아래쪽에 놓입니다.

본문 위젯을 직접 넘기면 일부 펼침 높이만큼 아래 여백을 적용하고, 안쪽 레이아웃은 그 여백을 다시 적용하지 않습니다. C#에서 본문을 만드는 함수를 넘길 때는 스크롤 뷰 안쪽에 `padding.Apply(body)`를 배치하면 마지막 항목을 시트 위까지 스크롤할 수 있습니다. 일부 펼침 높이가 0이면 처음에 숨김과 같은 위치에서 시작할 수 있습니다. 시트가 그 위치를 벗어나면 높이 0의 일부 펼침 위치는 사라집니다. 이후에도 시트를 아래쪽으로 끌어 숨김 위치에 정착시킬 수 있습니다. 앱의 전환 승인 함수는 이 동작을 막을 수 있습니다. `TryHide()`는 상태에서 숨김을 허용한 경우에만 동작합니다. 시트가 움직이는 동안 손잡이와 접근성 동작은 마지막으로 정착한 위치를 따릅니다. [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel) · [AndroidX 스캐폴드 소스](https://dl.google.com/dl/android/maven2/androidx/compose/material3/material3-android/1.5.0/material3-android-1.5.0-sources.jar)

## 스낵바와 툴팁

`Snackbar`에서 액션을 메시지 옆에 놓으면 메시지가 한 줄일 때 최소 높이는 48, 여러 줄일 때는 68입니다. `actionOnNewLine: true`를 지정하면 액션을 다음 줄에 놓습니다. 독립 스낵바에 닫기 버튼을 추가하려면 `dismissLabel`과 `onDismiss`를 지정하세요. `Material3SnackbarHostState.Show`에 `dismissLabel`을 지정하면 닫기 버튼이 현재 알림을 닫고 대기 중인 다음 알림을 표시합니다. 두 버튼의 이름은 앱에서 각 언어에 맞게 지정할 수 있습니다. [AndroidX 스낵바 소스](https://dl.google.com/dl/android/maven2/androidx/compose/material3/material3-android/1.5.0/material3-android-1.5.0-sources.jar)

`Material3SnackbarHostState.ShowSnackbar`는 메시지만 있으면 4초 동안 표시하고, 액션이 있으면 버튼을 누르거나 알림을 닫을 때까지 표시합니다. `Material3SnackbarDuration.Long`은 10초 동안 표시하며, `Show`에서는 시간을 초 단위로 지정할 수 있습니다. Windows에서는 시스템의 알림 표시 시간보다 짧게 표시하지 않습니다. 알림의 크기와 투명도는 현재 테마의 스프링을 따릅니다. 사라지는 알림은 입력을 받지 않습니다. 모션 줄이기가 켜져 있으면 전환을 즉시 끝냅니다. [AndroidX 호스트 소스](https://dl.google.com/dl/android/maven2/androidx/compose/material3/material3-android/1.5.0/material3-android-1.5.0-sources.jar) · [Windows 알림 표시 시간](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-systemparametersinfow)

`ShowSnackbarAsync`를 `await`하면 사용자가 동작 버튼을 눌렀을 때 `ActionPerformed`, 알림을 닫거나 표시 시간이 끝났을 때 `Dismissed`를 받습니다. 취소 토큰을 취소하면 해당 요청의 태스크가 취소되고, 대기 중이거나 화면에 표시 중인 알림이 사라집니다. `WithDismissAction`으로 닫기 버튼을 표시하고, `DismissLabel`이나 호스트의 `AccessibilityDismissLabel`로 이름을 지정할 수 있습니다. 호스트의 기본 스낵바는 사방에 12만큼 바깥 여백을 둡니다. `UseUpdatedLayout`(YAML의 `useUpdatedLayout`)을 켜면 AndroidX의 새 배치를 적용합니다. 한 줄에 나란히 놓인 항목은 세로 가운데에 정렬하고, 메시지 위아래에는 14만큼 여백을 둡니다. 기본 동작 버튼의 색은 `ActionColor`(YAML의 `actionColor`)로 지정합니다. [AndroidX 호스트 상태 레퍼런스](https://developer.android.com/reference/kotlin/androidx/compose/material3/SnackbarHostState)

C#이나 YAML의 명령 처리기에서 호스트 상태의 `CurrentSnackbarData`를 읽으면 현재 알림을 확인하거나 닫을 수 있습니다. 사용자 지정 호스트 팩터리가 받는 것과 같은 인스턴스를 반환하며, 대기열이 비면 `null`을 반환합니다. 종료된 알림의 데이터를 갖고 있어도 다음 알림에는 영향을 주지 않습니다.

`Snackbar`에 `content`, `action`, `dismissAction` 위젯을 전달해 내용을 직접 구성할 수 있습니다. `Material3SnackbarOptions`에서는 배경색과 각 영역이 상속하는 글자색을 지정합니다. 둥글기, 읽기 방향에 맞춘 모서리, 다각형 모양도 지정할 수 있습니다. YAML에서는 `Snackbar`나 `SnackbarHost`의 `options`에 지정하세요. C#에서 `SnackbarHost`에 팩터리를 넘기면 알림마다 다른 위젯을 만들 수 있습니다. 팩터리가 받은 `Material3SnackbarData`에서 `PerformAction`과 `Dismiss`를 호출하면 현재 표시 중인 해당 알림에만 적용됩니다. 화면에 닫기 버튼이 없어도 보조 기술에서 호스트의 닫기 동작을 호출할 수 있습니다. `accessibilityDismissLabel`에 앱 언어에 맞는 동작 이름을 넣으세요. [AndroidX 스낵바 소스](https://dl.google.com/dl/android/maven2/androidx/compose/material3/material3-android/1.5.0/material3-android-1.5.0-sources.jar)

기본 배치는 메시지와 동작 위젯이 알려주는 텍스트 기준선을 사용하며, 위젯에 둘러싼 안쪽 여백도 반영합니다. 여러 줄 메시지를 동작과 나란히 놓으면 위쪽에서 첫 기준선까지 30을 확보합니다. 동작을 별도 줄에 놓고 공간이 충분하면 메시지의 마지막 기준선 아래에 12 이상을 둡니다. 사용자 지정 위젯은 `UiControlContext.SetMeasuredTextBaselines`로 기준선을 제공할 수 있습니다. [AndroidX 기준선 계산 코드](https://android.googlesource.com/platform/frameworks/support/+/807b4645224c65c861def5c1ed75d7d17e06b24d/compose/foundation/foundation-layout/src/commonMain/kotlin/androidx/compose/foundation/layout/AlignmentLine.kt)

기본 배치에서는 메시지가 한 줄일 때 아이콘으로만 표시한 동작 버튼을 위쪽에 맞춥니다. 버튼을 별도 줄에 놓으면 두 버튼을 줄의 위쪽에 맞춥니다. `UseUpdatedLayout`을 켜면 버튼 높이가 달라도 줄의 세로 가운데에 맞춥니다. 버튼 두 개를 놓기에 너비가 부족하면 닫기 버튼에 공간을 먼저 배정합니다. [AndroidX 스낵바 소스](https://dl.google.com/dl/android/maven2/androidx/compose/material3/material3-android/1.5.0/material3-android-1.5.0-sources.jar)

`RichTooltip`에 기준 위젯(`target`)과 본문(`content`)을 넘기고, 필요한 경우 제목(`title`)과 동작 위젯(`action`)을 넣을 수 있습니다. 기준 위젯의 원래 클릭 동작도 그대로 사용할 수 있습니다. `Material3RichTooltipOptions`에서 화살표, 위치, 최대 너비와 색을 지정합니다. 마우스를 올리거나 키보드로 기준 위젯에 초점을 맞추면 툴팁이 열립니다. Tab으로 내부 버튼에 초점을 옮기고 Escape로 닫으면 기준 위젯으로 돌아갑니다. 지속 표시를 켜면 포인터가 벗어나도 열린 상태를 유지합니다. 지속 표시를 끈 툴팁을 `Show()`로 열면 1.5초 동안 표시합니다. YAML에서는 `{ type: TooltipState }`로 상태를 선언하고 `state: { ref: FilterHelp }`로 넘깁니다. [Material YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel) · [AndroidX 툴팁](https://developer.android.com/develop/ui/compose/components/tooltip)

`PlainTooltip`에도 기존 위젯을 기준으로 지정하고, 도움말 내용과 접근성 이름을 넘길 수 있습니다. 기본값은 반전된 표면 색, BodySmall 글자 스타일, 최대 너비 200입니다. `Material3PlainTooltipOptions`로 화살표와 위치, 색, 지속 표시와 자동 열기를 설정합니다. 열기와 닫기를 제어할 때는 `RichTooltip`과 같은 `Material3TooltipState`를 사용합니다. Material YAML 예제의 검색어 지우기 버튼에서 쓰는 방법을 볼 수 있습니다.

`PlainTooltip`은 현재 테마의 ExtraSmall을, `RichTooltip`은 Medium을 따릅니다. 잘린 모서리는 툴팁 본체, 화살표가 붙는 윤곽, 그림자와 포인터 판정에 함께 적용됩니다. `corners`나 `polygon`으로 모양을 직접 지정할 수 있습니다. 기본값인 4(일반 툴팁), 12(상세 툴팁)와 다른 `cornerRadius`를 지정하면 그 반지름을 적용합니다. [AndroidX TooltipDefaults](https://developer.android.com/reference/kotlin/androidx/compose/material3/TooltipDefaults)

상세 툴팁에서 제목은 `TitleSmall`, 본문은 `BodyMedium`, 동작은 `LabelLarge`를 기본 글자 스타일로 사용합니다. 제목의 첫 줄 기준선은 툴팁 위쪽에서 최소 28단위 아래에 놓입니다. 제목이나 동작이 있으면 본문의 첫 줄 기준선은 본문 영역 위쪽에서 최소 24단위 아래에 놓입니다. 동작 영역의 높이는 아래 여백을 포함해 최소 36단위입니다. 본문만 넣으면 위아래에 각각 4단위의 여백을 둡니다.

기본·상세 툴팁의 `TonalElevation` 옵션을 지정하면 둘러싼 Material 표면의 색조 높이에 값이 더해집니다. YAML에서는 `tonalElevation`으로 지정합니다. 배경색이 테마의 `Surface` 색과 같으면 툴팁 배경과 화살표에 같은 색조가 적용됩니다. 각 툴팁의 기본 배경색과 그 밖의 사용자 지정색은 그대로 표시됩니다. 툴팁에 넣은 `Material.Surface`에도 합산한 값이 전달됩니다. 그림자 높이는 `ShadowElevation`으로 조절합니다. 갤러리의 RichTooltip 예제에서 내부 표면에 적용된 색조를 볼 수 있습니다.

`Corners`에 `Material3SurfaceCorners`를 넘겨 읽기 방향에 따라 각 모서리의 반지름을 길이나 비율로 지정할 수 있습니다. 배경·본문 잘림·그림자·포인터 입력에 같은 윤곽을 적용합니다. `CaretSize`를 지정하면 삼각형 화살표가 표시되며, 변을 따라 잰 너비와 기준 위젯을 향한 높이를 조절할 수 있습니다. 화살표 밑변은 연결되는 변에 맞추고, 변 전체가 둥글면 본체 안쪽까지 넣어 붙입니다. 본체와 화살표는 하나의 윤곽으로 이어지고 그림자도 함께 그립니다. YAML에서는 `corners`와 `caretSize`를 사용합니다.

`Polygon`으로 본체 윤곽을 직접 지정하거나 `CaretPolygon`으로 화살표 모양을 직접 지정할 수 있습니다. 둘 다 둥근 꼭짓점과 닫힌 베지어 경로를 지원하는 `Material3SurfacePolygon`을 받습니다. `Polygon`과 `Corners` 가운데 하나를 선택합니다. 화살표의 X축은 본체의 변과 평행하며, Y축은 화살표 끝(`0`)에서 밑변(`1`)을 향합니다. `CaretSize`는 이 좌표 영역의 실제 크기를 정합니다. 본체와 화살표를 합쳐 그릴 때도 구멍이 보존되고 본문은 본체 안에 표시됩니다. YAML에서는 `polygon`과 `caretPolygon`을 사용합니다.

기본·상세 툴팁의 `AnchorPosition`(YAML `anchorPosition`)은 기준 위젯의 어느 쪽에 먼저 배치할지 정합니다. `Above`, `Below`, `Left`, `Right`는 화면의 위·아래·왼쪽·오른쪽을 가리킵니다. `Start`와 `End`는 읽기 방향을 따릅니다. 먼저 지정한 쪽에 놓고, 그쪽 화면 경계를 넘으면 반대편으로 옮깁니다. 반대편 위치도 벗어나면 화면 안으로 당깁니다. 이 방식에서 `Gap`은 기준 위젯과 툴팁 본체 사이의 거리입니다. 좌우로 펼쳤을 때 화살표는 연결된 변 가운데에 표시됩니다. `AnchorPosition`을 생략하면 기존 `Position`으로 배치합니다. [Android TooltipDefaults](https://developer.android.com/reference/kotlin/androidx/compose/material3/TooltipDefaults)

`PositionProvider.Calculate`에 함수를 지정하면 측정이 끝난 툴팁을 원하는 위치에 배치할 수 있습니다. 함수는 기준 위젯의 화면 영역, 툴팁 크기, 화면 영역과 읽기 방향을 포함한 배치 옵션을 받습니다. 반환값으로 화면 좌표와 화살표가 붙을 쪽을 정합니다. YAML에서는 `{ type: PopupPositionProvider }`로 상태를 선언하고, `options.positionProvider`에 `{ ref: FilterHelpPlacement }`로 연결합니다. 예제는 생성된 뷰를 만든 뒤 C#에서 `Calculate`를 지정합니다.

Windows와 X11에서는 데스크톱 작업 영역을 기준으로 Material 툴팁의 위치를 정합니다. 본문이나 꼬리표가 부모 창의 경계를 넘으면 별도의 팝업 창에 표시합니다. 그 안에서도 포인터와 키보드로 조작할 수 있고 접근성 도구에서 찾을 수 있습니다. 부모 창 안에 들어오는 툴팁은 기존 렌더링 화면에 그립니다.

`OnDismissRequest`를 지정하면 툴팁 바깥을 누르거나 Escape를 눌렀을 때 함수가 호출됩니다. 툴팁을 닫으려면 해당 상태의 `Dismiss()`를 호출합니다. YAML에서는 `options.onDismissRequest`에 처리할 동작을 지정합니다. 마우스가 벗어난 뒤 닫히는 동작과 다른 툴팁으로의 전환은 기존 상태 규칙을 따릅니다.

`Focusable`을 켜면(YAML `focusable: true`) 툴팁이 열릴 때 첫 번째 동작 요소로 키보드 초점이 이동합니다. 글만 있으면 툴팁 자체가 초점을 받습니다. 툴팁이 초점을 가진 동안 Tab으로 이동하면 초점은 툴팁 안에 머뭅니다. 바깥을 누르면 닫기 요청이 전달되고 툴팁이 이 입력을 처리합니다. Escape로 닫으면 초점이 기준 위젯으로 돌아갑니다. 접근성 역할은 계속 툴팁입니다.

Windows의 `SPI_GETSCREENREADER`나 Linux의 `org.a11y.Status.ScreenReaderEnabled`가 화면 읽기 기능이 켜졌다고 알려주면, 동작 버튼이 있는 툴팁을 열 때도 초점이 툴팁 안으로 이동합니다. 툴팁이 열린 상태에서 이 설정을 켜도 초점이 한 번 이동하며, 툴팁이 닫힐 때까지 안에 머뭅니다. Windows 내레이터는 UI Automation을 통해 초점 이동을 요청할 수 있습니다. [Windows 화면 읽기 도구 설정](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-systemparametersinfow) · [Linux 접근성 버스](https://github.com/GNOME/at-spi2-core/blob/main/bus/README.md)

상세 툴팁은 `action`으로 넘긴 위젯을 동작 요소로 인식합니다. 본문에 동작 버튼을 직접 넣는 경우에는 `HasAction`(YAML `hasAction: true`)을 지정합니다. 사용자가 기준 위젯에서 Tab을 누르면 열린 툴팁의 동작 요소로 초점이 이동합니다. UI Automation이나 AT-SPI가 기준 위젯에 초점을 요청하는 동안 툴팁이 열려 있거나 새로 열려도 초점이 동작 요소로 이동합니다. 기본 설정에서 마우스를 올리면 기존 초점은 그대로 유지됩니다. Windows는 UI Automation으로 툴팁이 열렸음을 알립니다. Linux는 AT-SPI로 툴팁의 접근성 이름을 한 번 알리고, 툴팁과 함께 나타난 버튼이 초점을 받으면 이어서 초점 이동을 알립니다. [Android TooltipBox](https://developer.android.com/reference/kotlin/androidx/compose/material3/TooltipBox.composable)

`ShowActionLabel`(YAML `showActionLabel`)은 기준 위젯에서 툴팁을 여는 접근성 동작의 이름입니다. 기본값은 `Show tooltip`입니다. 이름에 `null`을 지정하거나 `EnableUserInput`을 끄면 이 동작을 제공하지 않습니다. 이 동작으로 툴팁을 열어도 기준 위젯의 클릭 처리기는 호출되지 않습니다. 기준 위젯에 이미 길게 누르기 동작이 있다면 툴팁을 여는 동작을 별도로 제공합니다. 계속 표시하도록 설정하지 않은 툴팁은 1.5초 뒤 닫힙니다. `Label`은 표시 전용이므로 툴팁을 여는 동작을 제공하지 않습니다.

`Material.TooltipBox`는 기준 위젯 `target`, 본문 위젯 `content`, 접근성 이름 `accessibleName`을 받습니다. 본문 위젯이 배경, 글꼴, 여백을 정하고 툴팁은 그 크기에 맞춰 열립니다. C#과 YAML에서 배치, 표시 상태, 입력, 초점, 내부 동작과 닫기 요청을 설정할 수 있습니다. 본문에 넣은 버튼은 창 밖에 표시될 때도 포인터와 접근성 입력을 받습니다. Windows와 화면 합성기가 동작하는 X11에서는 본문의 투명도가 유지됩니다.

위젯을 받는 두 툴팁은 화면을 0.5초 동안 길게 누르면 열립니다. 짧게 누르면 기준 위젯이 클릭을 처리합니다. 그 전에 손가락을 움직이면 평소처럼 스크롤할 수 있습니다. Windows에서는 펜촉으로 길게 눌러도 같은 동작을 사용합니다.

위젯을 받는 `PlainTooltip`과 `RichTooltip`은 기본적으로 창마다 하나만 열립니다. 키보드 초점과 길게 누르기가 마우스 올리기보다 우선하고, 마우스 올리기는 코드에서 호출한 `Show()`보다 우선합니다. 우선순위가 같으면 나중에 요청한 툴팁이 열립니다. 특정 영역의 툴팁을 독립적으로 표시하려면 별도의 `Material3TooltipGroup`을 만들어 `Material3TooltipState`에 넘깁니다.

위젯을 받는 두 툴팁은 Material의 FastSpatial과 FastEffects 스프링으로 크기와 투명도를 바꿉니다. 열릴 때 크기가 80%에서 100%로 커지며, 내부 버튼의 입력 영역도 화면에 보이는 크기를 따릅니다. 닫는 순간 입력과 접근성 항목은 제거되고, 마지막으로 그린 화면이 서서히 사라집니다. 모션 줄이기가 켜져 있으면 즉시 열리고 닫힙니다.

문자열을 받는 오버로드도 같은 표시·입력·우선순위 규칙을 사용합니다. 기본 툴팁은 마우스 대기 시간을 지정할 수 있고, 닫혀 있어도 기준 위젯의 접근성 도움말에 본문을 제공합니다. 상세 툴팁은 지정한 너비와 선택 버튼을 유지합니다. Material YAML 예제에 두 가지 문자열 사용법이 있습니다.

## 버튼과 플로팅 도구 모음

`Material3ButtonOptions`로 `Button`, `ElevatedButton`, `FilledTonalButton`, `OutlinedButton`, `TextButton`의 다섯 가지 크기를 선택할 수 있습니다. 화면에 보이는 높이는 32, 40, 56, 96, 136 DIP이며, 가장 작은 두 크기도 48 DIP의 입력 영역을 확보합니다. 크기에 따라 글꼴, 여백, 아이콘 크기와 간격이 달라집니다. `LeadingIcon`과 `TrailingIcon`의 위치는 읽기 방향을 따릅니다. YAML에서는 `options.size`, `options.leadingIcon`, `options.trailingIcon`에 같은 값을 지정합니다. [AndroidX ButtonDefaults](https://developer.android.com/reference/kotlin/androidx/compose/material3/ButtonDefaults) · [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

`ToggleButton`, `ElevatedToggleButton`, `FilledTonalToggleButton`, `OutlinedToggleButton`도 같은 `Material3ButtonOptions`로 다섯 크기를 지정할 수 있습니다. 이 오버로드는 접근성에 체크박스 역할을 표시합니다. 선택하면 채움형·고도형은 Primary, 톤형은 Secondary, 윤곽형은 InverseSurface를 쓰며 윤곽형의 기본 테두리는 사라집니다. 선택 상태는 C#의 `CheckedColors`·`Shapes.Checked`·`Shapes.CheckedOutline`이나 YAML의 `options.checkedColors`·`options.shapes.checked`·`options.shapes.checkedOutline`로 바꿀 수 있습니다. `PrecisionPointerSizing` 또는 YAML의 `options.precisionPointerSizing`을 켜면 소형 버튼은 36 DIP로 그려지고 아이콘이 있는 쪽에 12 DIP 여백을 둡니다. 공간이 허용되면 48 DIP 조작 영역을 유지합니다. 일반 버튼의 기본 오버로드는 누르고 있을 때도 알약 모양을 유지합니다.

크기를 지정한 버튼은 AndroidX 기본 효과 스프링을 사용해 평소 모서리에서 눌렀을 때의 모서리로 바뀝니다. `Material3ButtonShapes`의 `Round`와 `Square` 중 하나를 고르거나 `Rest`와 `Pressed`에 직접 원형 모서리를 지정할 수 있습니다. 읽기 방향에 따라 모서리 위치도 바꿀 수 있습니다. 눌렀을 때의 기본 반지름은 크기순으로 8, 8, 12, 16, 16 DIP입니다. 입력 영역은 그대로 유지되며, 버튼 면과 테두리, 파문, 그림자는 바뀌는 모양을 따릅니다. YAML에서는 `options.shapes`와 `options.reducedMotion`을 사용합니다. 운영체제의 모션 줄이기 설정도 반영합니다. [AndroidX ButtonShapes](https://developer.android.com/reference/kotlin/androidx/compose/material3/ButtonShapes)

크기를 지정한 버튼의 `Colors`로 활성 상태와 비활성 상태의 배경색·내용색을 정할 수 있습니다. `Border`로 테두리 두께와 색을 바꿀 수 있으며, 두께를 0으로 설정하면 기본 테두리가 사라집니다. `Elevation`은 평소, 포인터를 올렸을 때, 포커스, 눌림, 비활성 상태의 그림자 높이를 정합니다. `ContentPadding`은 읽기 방향의 시작, 위, 끝, 아래 여백을 지정합니다. `Content`에 위젯을 넣으면 화면의 라벨이 그 위젯으로 바뀌며, 위젯에 자체 글꼴이나 색을 지정하지 않으면 버튼의 설정을 따릅니다. 버튼은 장식 위젯을 소유하고 접근성 이름에는 기존 라벨을 사용합니다. 앞뒤 아이콘도 함께 배치할 수 있습니다. YAML에서는 `options` 아래에 같은 항목을 지정합니다. [AndroidX ButtonColors](https://developer.android.com/reference/kotlin/androidx/compose/material3/ButtonColors) · [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

`RestKind`와 `PressedKind`를 `Cut`으로 설정하면 모서리를 직선으로 잘라 냅니다. 같은 종류의 모서리끼리는 스프링으로 크기를 바꾸고, 둥근 모서리와 잘린 모서리 사이를 바꿀 때는 새 윤곽을 바로 적용합니다. Vulkan은 면과 테두리, 파문과 그림자에 같은 윤곽을 씁니다. `InteractionSource`로 포인터 올림·포커스·눌림 상태를 공유하거나 관찰할 수 있습니다. 외부 눌림은 모양을 바꾸며, 버튼 동작은 해당 버튼의 입력으로 실행합니다. YAML에서는 `options.shapes.restKind`, `options.shapes.pressedKind`를 지정하고 `interactionSource`로 선언한 상태를 `options.interactionSource: { ref: YourSource }`로 참조합니다. [AndroidX 잘린 모서리 소스](https://android.googlesource.com/platform/frameworks/support/+/98b503b0c404df4ad21cb0866c6d466c5f5b57e0/compose/foundation/foundation/src/commonMain/kotlin/androidx/compose/foundation/shape/CutCornerShape.kt) · [AndroidX 보간 계약](https://developer.android.com/reference/kotlin/androidx/compose/ui/graphics/Interpolatable)

`Material3IconButtonOptions`로 기본형·채움형·톤 채움형·테두리형 아이콘 버튼과 토글의 크기 5단계와 좁게·기본·넓게 3가지 너비를 고를 수 있습니다. 공간이 충분하면 보이는 면이 작아도 가로와 세로에 48 DIP 이상의 입력 영역을 확보합니다. C#의 `MinimumTargetSize`나 YAML의 `options.minimumTargetSize`로 최소 입력 크기를 바꿀 수 있습니다. 0을 지정하면 보이는 면 주변에 입력 여백을 추가하지 않습니다. 옵션 없이 호출하면 48 DIP 입력 영역 안에 40 DIP의 둥근 면과 24 DIP 아이콘을 표시하며, 누르거나 선택해도 외곽 모양은 그대로 유지합니다. 토글은 접근성 도구에 체크박스로 노출하며, 선택했을 때 색과 아이콘을 따로 지정할 수 있습니다. 옵션으로 평소·눌림·선택 상태에 따라 모양을 바꿀 수 있습니다. 평소 모양을 계속 사용하려면 C#의 `AnimateShape`나 YAML의 `options.animateShape`를 `false`로 지정합니다. 키보드 포커스는 기본적으로 불투명도 10%의 색상 레이어로 표시합니다. 안쪽 테두리를 쓰려면 C#에서 `FocusIndication`을 `InsetRing`으로 설정하거나 YAML에서 `options.focusIndication: InsetRing`을 지정합니다. 모양이 바뀌는 중에 방향이 바뀌면 직전의 움직임을 이어갑니다. 둥근 모서리와 잘린 모서리 사이를 전환할 때는 윤곽을 즉시 바꿉니다. 채움형 버튼과 톤 채움형에서 배경색으로 팔레트의 색을 지정하면 그에 대응하는 내용색을 사용합니다. 채움형·톤 채움형·테두리형 토글의 선택 상태에서도 같은 규칙을 따르며, 직접 지정한 내용색이 우선합니다. `Content`와 `CheckedContent`에 장식 위젯을 넣으면 아이콘 버튼이 위젯을 소유합니다. 기본형과 테두리형은 `Vibrant`로 팔레트의 권장 색상이나 주변 콘텐츠의 색상을 선택할 수 있습니다. YAML에서는 `options.size`, `options.width`, `options.shapes`, `options.checkedSymbol`을 사용합니다. [AndroidX IconButtonDefaults](https://developer.android.com/reference/kotlin/androidx/compose/material3/IconButtonDefaults) · [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

`Checkbox`, `TriStateCheckbox`, `RadioButton`, `Switch`의 색과 입력 동작을 C#·YAML에서 지정할 수 있습니다. `interaction`에서 활성 여부, 포커스를 받지 않는 읽기 전용 표시, 동작 줄이기, 공유 입력 소스를 설정합니다. 체크박스는 AndroidX 1.5.0의 기본 20 DIP 면을 사용합니다. `modernStyle`을 켜면 18 DIP 면과 바뀐 체크 표시를 씁니다. C#의 `MarkStroke`·`OutlineStroke`나 YAML의 `markStroke`·`outlineStroke`에서 체크 표시와 테두리의 너비, 선 끝과 이음, 점선 간격을 각각 지정합니다. 라디오 버튼은 가운데 점과 선택색을 전환합니다. 스위치는 손잡이에 위젯을 넣을 수 있고 켜짐·꺼짐·각 비활성 상태의 색을 따로 지정합니다. 손잡이는 꺼짐 상태에서 16 DIP, 켜져 있거나 손잡이 위젯의 너비와 높이가 모두 0보다 크면 24 DIP, 누르는 동안은 28 DIP입니다. 손잡이 위치는 읽기 방향을 따르며, 네 컨트롤에 `RippleTheme`을 적용할 수 있습니다. [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

라디오 버튼의 가운데 점과 스위치 손잡이는 테마의 FastSpatial 스프링과 Compose의 종료 시점을 따릅니다. 움직이는 도중 선택을 바꾸면 현재 위치와 속도에서 전환을 이어갑니다. 스위치 손잡이의 크기와 위치는 화면 픽셀 단위로 맞추며, 누르면 즉시 눌림 상태의 모양으로 바뀝니다.

체크 표시가 완전히 그려진 뒤 선택을 해제하면 100ms 후에 표시가 사라집니다. 표시가 그려지는 도중에 해제하면 현재 위치와 속도에서 스프링 동작으로 되돌아갑니다.

점선은 선과 빈칸의 길이를 번갈아 짝수 개 입력합니다. 각 길이는 0.05 DIP 이상이어야 합니다. `dashOffset`으로 점선이 시작하는 위치를 옮길 수 있습니다. YAML에서는 `outlineStroke: { cap: Butt, dashes: [4, 2] }`를 쓰고 C#에서는 `OutlineStroke = new(Cap: Material3StrokeCap.Butt, Dashes: [4, 2])`로 지정합니다. 선 너비를 0으로 명시하면 물리 픽셀 한 칸 너비로 그립니다.

YAML의 `pathEffects`나 C#의 `PathEffects`에는 모서리 둥글림, 점선, 도형 반복 효과를 순서대로 지정할 수 있습니다. 각 항목은 앞 항목이 만든 경로에 적용되며 `cornerRadius`, `dashes`, `stamp` 중 하나를 받습니다. 반복할 도형은 다각형이나 닫힌 베지에 윤곽으로 지정하고 너비·높이, 간격, 시작 위치와 방향을 설정합니다. 기준점은 기본적으로 도형의 가운데입니다. `Translate`는 도형 방향을 유지하고, `Rotate`는 경로의 접선 방향으로 돌리며, `Morph`는 경로를 따라 도형을 굽힙니다. 도형은 각 위치에 채워서 그리므로 선 너비의 영향을 받지 않습니다. Duxel은 베지에 곡선을 선분으로 나누어 그립니다. [AndroidX PathEffect](https://developer.android.com/reference/kotlin/androidx/compose/ui/graphics/PathEffect) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

크기를 지정한 버튼은 `options.shapes.restOutline`과 `pressedOutline`에 평소와 눌림 윤곽을 지정할 수 있습니다. 크기를 지정한 토글과 아이콘 토글에는 선택 상태의 `checkedOutline`도 있습니다. 꼭짓점, 둥근 모서리를 가진 다각형, 또는 직선과 베지에 곡선으로 닫힌 경로를 사용할 수 있으며 윤곽에 구멍도 낼 수 있습니다. 사용자 지정 경로를 쓰면 AndroidX와 같이 상태가 바뀌는 순간 해당 윤곽을 표시합니다. 버튼 면과 테두리, 콘텐츠와 파문은 같은 경계를 따릅니다. 기본 키보드 초점은 버튼 면에 색을 겹쳐 표시합니다. 리플 테마를 `InsetRing`으로 설정하면 구멍을 포함한 윤곽에 두 색의 안쪽 테두리를 그립니다. 운영체제에서 모션을 줄이도록 설정하면 초점 표시가 즉시 바뀝니다. 그림자 높이와 윤곽이 같으면 기존 그림자를 다시 씁니다. 오른쪽에서 왼쪽으로 읽는 화면에서는 윤곽도 반전합니다. [AndroidX Shape](https://developer.android.com/reference/kotlin/androidx/compose/ui/graphics/Shape) · [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

`Material3SplitButtonOptions.Leading`과 `.Trailing`에서 양쪽 버튼의 모서리·닫힌 윤곽·색·테두리·안쪽 여백을 따로 지정할 수 있습니다. `Material3SplitButtonShapes`는 평소, 눌림, 선택 상태에 각각 다른 모양을 적용합니다. 양쪽 버튼 면은 둘 중 더 높은 쪽에 높이를 맞추고 상태가 바뀌어도 조작 영역을 유지합니다. YAML에서는 `options.leading`과 `options.trailing`을 사용합니다. 분할 버튼의 양쪽은 두 색의 초점 테두리를 그립니다. FAB는 기본적으로 버튼 면에 색을 겹쳐 초점을 표시합니다. 리플 테마를 InsetRing으로 설정하면 FAB의 현재 모양을 따라 두 색의 테두리를 그립니다. `InteractionSource`로 눌림·초점을 공유할 수 있으며, 실제 동작은 각 버튼의 입력으로 실행합니다. [AndroidX SplitButtonDefaults](https://developer.android.com/reference/kotlin/androidx/compose/material3/SplitButtonDefaults) · [AndroidX FAB](https://developer.android.com/develop/ui/compose/components/fab) · [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

`Material3FabOptions`는 일반형과 확장형 FAB의 네 가지 크기에 모두 사용할 수 있습니다. 모서리 반경, 읽기 방향에 맞춘 모서리, 다각형 가운데 하나로 버튼 모양을 정합니다. 배경과 콘텐츠의 색을 지정하고, 평상시·누르기·초점·호버 상태의 그림자 깊이를 조정할 수 있습니다. 기본 아이콘이나 위젯을 아이콘으로 지정하고, `Content`에 일반형 전체 콘텐츠나 확장형 라벨 또는 가로 콘텐츠를 넣습니다. C#의 `Lowered`와 `BottomAppBar`는 네 상태의 그림자 깊이를 한 번에 설정합니다. YAML에서는 `options.elevation`에 각 값을 지정합니다. 아이콘이 있는 확장형을 `options.expanded`에 바인딩하면 버튼 너비와 라벨이 함께 전환됩니다. 접어도 아이콘과 접근성 버튼 이름은 유지됩니다. `interactionSource`로 입력 상태를 공유하거나 관찰할 수 있습니다. [AndroidX 일반형 FAB](https://developer.android.com/reference/kotlin/androidx/compose/material3/FloatingActionButton.composable) · [AndroidX 확장형 FAB](https://developer.android.com/reference/kotlin/androidx/compose/material3/ExtendedFloatingActionButton.composable) · [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

확장형 FAB에 라벨과 실행 동작만 넘기면 텍스트가 가운데에 표시됩니다. 스타일을 직접 지정할 때는 C#의 `Material3FabOptions.TextOnly` 또는 YAML의 `options.textOnly`를 사용합니다. 텍스트 양쪽에 기본형은 20 DIP, 소형은 16 DIP, 중형은 26 DIP, 대형은 28 DIP의 여백을 둡니다. 아이콘을 넣은 기본형은 라벨을 펼치거나 접을 때 여백을 바꾸고, 라벨 너비와 투명도를 각각 움직입니다. 소·중·대형은 전환 중에도 아이콘을 읽기 방향의 시작 쪽 여백에 맞춥니다. Expressive 테마에서는 너비가 목표를 잠깐 지나쳤다가 제자리로 돌아옵니다. 전환을 되돌리면 현재 너비와 속도에서 이어 가고, 모션 줄이기를 켜면 최종 상태를 바로 표시합니다. [AndroidX 소형 확장 FAB](https://developer.android.com/reference/kotlin/androidx/compose/material3/SmallExtendedFloatingActionButton.composable)

소형 FAB는 40 DIP 버튼에 24 DIP 아이콘을 표시하며, 가운데를 기준으로 48 DIP의 입력 및 접근성 영역을 확보합니다. 큰 사용자 지정 아이콘을 넣으면 버튼 면도 커집니다. 크기는 `Material3FabOptions.MinimumTargetSize`로 변경할 수 있습니다. `HorizontalFloatingToolbar`와 `VerticalFloatingToolbar`의 `expanded` 바인딩은 앞뒤에 추가한 보조 버튼을 접고 펼칩니다. 기본 버튼은 계속 표시됩니다. 세로형에서는 `Leading` 버튼이 기본 버튼 위에, `Trailing` 버튼이 아래에 놓입니다. `floatingActionButton`을 지정하면 도구 모음이 접힐 때 FAB가 56에서 80 DIP로 커집니다. 이때 FAB와 버튼 영역은 각각의 기준 가장자리를 유지합니다. 버튼 영역을 처음 펼치면 목록 앞쪽부터 보입니다. C#과 YAML에서 FAB 위치, 여백, 색, 모서리, 그림자를 지정할 수 있습니다. [AndroidX 1.5.0 도구 모음 소스](https://dl.google.com/dl/android/maven2/androidx/compose/material3/material3-android/1.5.0/material3-android-1.5.0-sources.jar) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

일반형 도구 모음에 버튼 묶음보다 넓거나 높은 공간을 주면, 지정한 여백 안에서 묶음을 가운데에 맞춥니다. 보조 버튼을 접으면 남은 기본 버튼이 가운데에 놓입니다.

FAB가 있는 도구 모음에서 버튼이 표시 영역을 넘으면 해당 방향으로 스크롤됩니다. 스크롤 막대가 버튼 공간을 차지하지 않고 FAB는 제자리에 있습니다. 도구 모음을 접었다 다시 펼쳐도 스크롤 위치가 유지됩니다. 갤러리에서 좁은 가로형과 세로형 예제를 확인할 수 있습니다. 내부 스크롤을 끄려면 C#에서 `ScrollableActions: false`, YAML에서 `options.scrollableActions: false`를 지정합니다. [AndroidX 1.5.0 도구 모음 소스](https://dl.google.com/dl/android/maven2/androidx/compose/material3/material3-android/1.5.0/material3-android-1.5.0-sources.jar) · [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs)

C#의 `Polygon`이나 YAML의 `options.polygon`으로 도구 모음의 외곽선을 지정할 수 있습니다. 0부터 1 사이의 꼭짓점 좌표, 둥근 꼭짓점 또는 닫힌 경로를 사용할 수 있습니다. `CutCorners` 또는 `options.cutCorners`를 켜면 지정한 모서리 크기만큼 직선으로 자릅니다. 다각형과 시작·끝 모서리는 읽기 방향을 따릅니다. 외곽선은 버튼 콘텐츠를 자르는 범위, 포인터 입력 영역, 그림자에 적용됩니다. FAB가 있는 도구 모음에서는 버튼 목록에 외곽선을 적용하며 FAB는 자체 모양을 유지합니다. [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

FAB와 보조 버튼이 화면에 없으면 도구 모음은 버튼이 보이는 영역과 실제 터치 영역 사이의 간격을 기준으로 여백을 맞춥니다. 기본 텍스트 버튼은 가로형과 세로형 모두 좌우에 4 DIP씩 더 확보합니다. 정사각형 아이콘 버튼은 네 방향의 간격이 같으므로 여백을 더하지 않습니다. 보조 영역을 모두 접거나 한쪽만 펼칠 때는 여백도 서서히 바뀝니다. 양쪽을 함께 펼치면 기본 여백을 바로 적용합니다. 전환 중 방향을 바꾸면 각 보조 영역이 그때 화면에 보이던 부분에서 움직임을 이어 갑니다. 모션 줄이기를 켜면 목표 배치를 즉시 적용합니다. [AndroidX 1.5.0 도구 모음 소스](https://dl.google.com/dl/android/maven2/androidx/compose/material3/material3-android/1.5.0/material3-android-1.5.0-sources.jar)

`expandedElevation`과 `collapsedElevation`으로 펼친 상태와 접힌 상태의 그림자 깊이를 지정합니다. 도구 모음이 열리거나 닫히면 그림자도 함께 바뀝니다. FAB를 함께 쓰면 도구 모음의 배치 애니메이션에 맞춰 그림자가 움직입니다. 모서리마다 반지름이 달라도 GPU가 그림자를 그리므로 프레임마다 그림자 텍스처를 만들 필요가 없습니다. 동작 줄이기를 켜면 지정한 깊이로 즉시 바뀝니다.

`MaterialExpressiveTheme`에서 모션을 지정하면 도구 모음의 크기와 그림자는 공간 모션을, 버튼 양옆 여백은 효과 모션을 따릅니다. 도구 모음에 `Timing`을 직접 지정하면 크기와 그림자에 그 설정을 우선 적용합니다. C#에서는 `Material3ExpressiveOptions.Motion`에서 두 모션을 설정합니다. YAML에서는 `MaterialExpressiveTheme`에 `spatialDurationSeconds`, `effectsDurationSeconds`를 지정하고 필요하면 `spatialEasing`, `effectsEasing`을 추가합니다.

FAB가 있는 도구 모음에는 C#의 `Spring = new Material3FloatingToolbarSpring(Stiffness: 100, DampingRatio: .85f)`나 YAML의 `spring: { stiffness: 100, dampingRatio: 0.85 }`로 스프링을 지정할 수 있습니다. FAB 크기, 버튼 목록의 표시 영역과 도구 모음 그림자가 같은 스프링을 따릅니다. `VisibilityThreshold`는 전체 펼침 범위에 대한 비율로 전환을 끝낼 기준을 정합니다. 기본값은 0.01입니다. `Spring`과 `Timing` 중 하나를 선택합니다. 직접 지정한 스프링은 테마의 공간 모션보다 우선합니다. 전환 중 방향을 바꿔도 속도를 유지하며, 모션 줄이기를 켜면 목표 상태를 즉시 적용합니다. 감쇠비가 0이면 진동이 줄어들지 않습니다. 이때도 모션 줄이기를 켜면 목표 상태에서 즉시 멈춥니다. [AndroidX SpringSpec](https://developer.android.com/reference/kotlin/androidx/compose/animation/core/SpringSpec) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

C#의 `Timing.Keyframes` 또는 YAML의 `options.timing.keyframes`로 펼침 도중의 위치를 지정할 수 있습니다. 각 키프레임에는 전체 시간 중 경과한 비율과 목표까지 이동할 비율을 지정합니다. 다음 키프레임까지 적용할 이징도 지정할 수 있습니다. 이동 비율을 연속해서 같은 값으로 지정하면 그 구간에서 모양을 유지합니다. 시작과 끝은 각각 0과 1이며, 전환 중 방향을 바꾸면 그때 보이던 상태에서 새 전환을 시작합니다. `AnimateFloatingActionButton`의 크기와 불투명도에도 같은 키프레임 설정을 적용할 수 있습니다. [AndroidX keyframes](https://developer.android.com/develop/ui/compose/animation/customize#keyframes) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

C#에서 `KeyframeInterpolation = UiKeyframeInterpolation.MonotoneSpline`, YAML에서 `keyframeInterpolation: MonotoneSpline`을 지정하면 각 키프레임을 스플라인으로 부드럽게 잇습니다. 스플라인을 선택하면 키프레임마다 이징을 지정하지 않습니다. `SplinePeriodicBias`와 `splinePeriodicBias`는 양 끝점의 속도를 처음과 마지막 구간의 기울기 사이에서 정합니다. `Repeat = new(3, UiAnimationRepeatMode.Reverse)` 또는 `repeat: { iterations: 3, mode: Reverse }`를 설정하면 재생할 때마다 방향을 번갈아 바꿉니다. 기본값인 `Restart`에서는 매번 처음부터 재생합니다. `DelaySeconds`는 매 회차에 적용되고, 반복 설정의 `StartOffsetSeconds`는 전체 재생에 한 번 적용됩니다. 양수로 지정하면 재생 도중부터 시작하고, 음수로 지정하면 시작을 늦춥니다. 반복이 끝나면 현재 목표 상태에 도달합니다. 방향을 번갈아 바꾸는 방식으로 짝수 번 재생하면 끝에서 목표 상태로 한 번에 이동합니다. [AndroidX 애니메이션 설정](https://developer.android.com/reference/kotlin/androidx/compose/animation/core/AnimationSpec)

C#의 `KeyframeValues = UiKeyframeValues.Absolute` 또는 YAML의 `keyframeValues: Absolute`를 지정하면 도구 모음을 열 때와 닫을 때 같은 펼침 값을 사용합니다. 펼침 값은 접힌 상태에서 0, 펼쳐진 상태에서 1입니다. 중간 키프레임을 0.25로 지정하면 두 방향 모두에서 FAB 크기가 74 DIP를 지납니다. 처음과 마지막 키프레임을 생략하면 현재 값과 목표 값을 사용합니다. 처음 키프레임을 지정하면 해당 값에서 재생을 시작하고, 마지막 키프레임을 지정하면 해당 값을 향해 움직인 뒤 전환 종료 시 목표 값에 도달합니다. [AndroidX KeyframesSpec](https://developer.android.com/reference/kotlin/androidx/compose/animation/core/KeyframesSpec)

C#의 `Curve = new(.2, 0, 0, 1)` 또는 YAML의 `curve: { x1: 0.2, y1: 0, x2: 0, y2: 1 }`로 3차 베지어 곡선을 지정합니다. 전환 설정에 넣으면 전 구간에, 키프레임에 넣으면 그 다음 키프레임까지 적용됩니다. 한 키프레임에는 이름이 있는 이징과 베지어 곡선 중 하나를 사용합니다. 스플라인은 각 구간의 곡선을 자체적으로 계산합니다. [AndroidX 애니메이션 설정](https://developer.android.com/develop/ui/compose/animation/customize)

스프링이 목표를 잠깐 지나칠 때 FAB도 기준 크기를 지나쳤다가 돌아옵니다. 도구 모음이 차지하는 배치 공간은 그대로이며, 버튼 영역은 완전히 펼친 상태와 접힌 상태 사이에서 움직입니다.

표준 도구 모음에는 표면 컨테이너 색을 씁니다. 강조형은 도구 모음에 주 강조 컨테이너 색을 쓰고 FAB에는 3차 강조 컨테이너 색을 씁니다. `ContentColor`로 도구 모음의 일반 텍스트와 아이콘 색을 지정하고, `FabContentColor`로 FAB의 전경색을 따로 정할 수 있습니다. 배경은 `ContainerColor`와 `FabContainerColor`로 바꿉니다. 채움 버튼, 텍스트 버튼, 선택된 아이콘 토글은 위젯에 정해진 색을 씁니다. [AndroidX 아이콘 버튼 기본값](https://developer.android.com/reference/kotlin/androidx/compose/material3/IconButtonDefaults)

`ScrollableFloatingToolbar(toolbar, content, options)`는 플로팅 도구 모음을 세로 스크롤 영역 위에 놓습니다. 기본 설정에서는 본문을 아래로 40 DIP 스크롤하면 보조 버튼을 접고, 반대 방향으로 40 DIP 스크롤하면 다시 펼칩니다. 접기와 펼치기 거리를 따로 지정하거나 `reverseLayout`으로 방향을 바꿀 수 있습니다. `exitDirection`에 `Bottom`, `Top`, `Start`, `End`를 지정하면 스크롤에 맞춰 도구 모음 전체가 해당 가장자리로 이동합니다. 도구 모음 자체를 끌어서 숨길 수도 있습니다. 드래그를 놓거나 휠 입력이 멈추면 중간에 걸친 도구 모음이 가장 가까운 상태로 이동합니다. 오른쪽에서 왼쪽으로 읽는 화면에서는 시작과 끝이 서로 바뀝니다. 터치 탐색을 켜면 도구 모음 전체가 화면 밖으로 나가지 않습니다. [AndroidX 스크롤 동작](https://developer.android.com/reference/kotlin/androidx/compose/material3/FloatingToolbarDefaults) · [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

가장자리와 도구 모음 사이의 기본 간격은 16 DIP입니다. C#의 `Inset`이나 YAML의 `inset`으로 바꿀 수 있습니다.

C#에서는 `Material3FloatingToolbarScrollOptions.State`에 `Material3FloatingToolbarState`를 넘깁니다. YAML에서는 `type: FloatingToolbarState`로 상태를 선언해 `state` 옵션에 연결합니다. `Offset`은 측정된 음수 한계값 `OffsetLimit`과 0 사이에서 움직입니다. 갤러리의 **도구 모음 표시** 버튼처럼 0을 지정하면 도구 모음이 나타납니다. `ContentOffset`은 숨김 동작이 연결된 스크롤 영역의 실제 이동량을 부호와 함께 기록합니다. Windows나 Linux에서 화면 읽기 설정을 켜면 도구 모음이 나타나고 자동 이동을 멈춥니다. 설정을 끄면 저장한 위치로 돌아갑니다. 터치 탐색 중에는 사용자가 직접 보조 버튼을 접을 수 있으며, 호출자가 넘긴 펼침 상태는 보존합니다.

앱에서 만든 영역 위에 도구 모음을 띄우려면 `ConnectFloatingToolbar`를 사용합니다. 같은 `Material3FloatingToolbarScrollBehavior`를 도구 모음과 `UiScrollView.NestedScrollConnection` 또는 `UiVerticalScrollViewport.Connection`에 전달합니다. 연결할 스크롤 영역은 도구 모음 아래에 겹쳐 놓거나 옆에 배치할 수 있습니다. YAML에서는 `type: FloatingToolbarScrollBehavior`로 선언하고 `ConnectFloatingToolbar`와 `FloatingToolbarScrollView`에 같은 참조를 넘깁니다. 연결한 영역이나 그 안에 중첩된 영역이 실제로 스크롤한 만큼 도구 모음이 반응합니다. [AndroidX 중첩 스크롤](https://developer.android.com/reference/kotlin/androidx/compose/material3/FloatingToolbarDefaults) · [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

누른 채 끌면 도구 모음이 지정한 가장자리와 읽기 방향에 맞춰 움직입니다. 손을 놓는 순간에는 AndroidX와 같이 가로 또는 세로 방향에서 측정한 속도를 부호와 함께 관성 계산에 씁니다. 예를 들어 아래쪽으로 빠르게 끌어 놓으면 하단 도구 모음이 표시 위치 쪽으로 돌아올 수 있습니다. 관성 이동이 끝나면 가까운 끝 위치에 맞추며, 정확히 중간이면 숨김 위치에 맞춥니다. 관성과 끝 위치 전환은 C#의 `Animation`이나 YAML의 `options.animation`에서 조정합니다. 모션 줄이기를 켜면 관성 이동을 건너뛰고 끝 위치에 바로 맞춥니다. [AndroidX 1.5.0 도구 모음 소스](https://dl.google.com/dl/android/maven2/androidx/compose/material3/material3-android/1.5.0/material3-android-1.5.0-sources.jar)

터치 탐색 중에 **접기**를 실행하면 사용자가 선택한 접힘 상태를 기록하고, **펼치기**를 실행하면 그 값을 해제합니다. C#의 `Material3FloatingToolbarOptions.AccessibilityCollapsed`나 YAML의 `options.accessibilityCollapsed`에 화면이 소유한 불리언 값을 연결합니다. 앱의 `expanded` 바인딩과 별도로 선택을 보존하므로 도구 모음을 다시 만들 때도 복원할 수 있습니다. 앱을 다시 시작할 때도 복원하려면 새 화면을 그리기 전에 저장한 값을 설정합니다. 가로형 갤러리 예제의 **도구 모음 다시 만들기** 버튼으로 확인할 수 있습니다. [Compose 상태 복원](https://developer.android.com/develop/ui/compose/state-saving) · [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs)

일반형 도구 모음의 기본 버튼과 조작 가능한 `Material.Surface`는 Windows UI Automation과 Linux AT-SPI에서 **접기**와 **펼치기**를 제공합니다. 여러 레이아웃 안에 있어도 이 동작을 사용할 수 있습니다. FAB가 있는 도구 모음에서는 FAB가 이 동작을 제공합니다. 보조 버튼을 접거나 펼쳐도 현재 초점과 컨트롤의 누르기·선택·토글 동작은 유지됩니다. 자체적으로 접고 펼치는 하위 컨트롤에는 해당 컨트롤의 동작이 적용됩니다. [AndroidX 1.5.0 도구 모음 소스](https://dl.google.com/dl/android/maven2/androidx/compose/material3/material3-android/1.5.0/material3-android-1.5.0-sources.jar)

`Material3ToggleFabOptions`의 `MinimumTargetSize`로 영역을 바꿀 수 있습니다. 0으로 설정하면 버튼에 설정한 크기에 맞춥니다. 상위 레이아웃이 더 작으면 그 안에 들어갈 수 있는 크기를 사용합니다. [AndroidX 최소 터치 영역 안내](https://developer.android.com/develop/ui/compose/accessibility/api-defaults#minimum-touch-target-sizes)

FAB를 `AnimateFloatingActionButton`으로 감싸고 C#이나 YAML에서 `visible`을 연결합니다. 크기는 읽기 방향을 따르는 정렬 지점을 기준으로 바뀌고, 투명도는 별도로 전환합니다. 기본값은 Material의 Fast Spatial과 Fast Effects 스프링이며, 숨을 때 크기는 0.2배입니다. `scaleTiming`과 `alphaTiming`에 각각 시간, 이징, 3차 베지어 곡선을 지정할 수 있습니다. 숨기기 시작하면 버튼의 입력과 접근성 항목이 사라지고, 페이드가 끝나면 배치 공간을 반환합니다. 모션 줄이기를 켜면 즉시 전환합니다. [AndroidX FAB 표시 모션](https://developer.android.com/reference/kotlin/androidx/compose/material3/animateFloatingActionButton.modifier)

Expressive 테마에 모션을 지정하면 `AnimateFloatingActionButton`의 크기와 투명도에도 각각 적용합니다. 개별 버튼의 `scaleTiming`이나 `alphaTiming`을 지정해 해당 설정을 덮어쓸 수 있습니다.

`ToggleFloatingActionButton`은 크기·모서리·색과 추가 및 닫기 아이콘을 바꿉니다. C#에서 `layout: new Material3FabMenuLayoutOptions()`를 넘기거나 YAML에 `layout: { horizontalAlignment: End }`를 쓰면 `FloatingActionButtonMenu`가 페이지 안에 자리를 잡습니다. 읽기 방향에 맞춰 항목을 `Start`, `Center`, `End`에 정렬할 수 있습니다. 목록이 표시할 수 있는 높이를 넘으면 안에서 스크롤합니다. 열면 버튼에 가까운 항목부터 너비와 투명도를 바꾸며 나타나고, 닫을 때는 반대 순서로 사라집니다. 버튼에 초점이 있을 때 Tab이나 아래쪽 화살표 키로 항목에 이동합니다. Esc로 닫으면 초점이 버튼으로 돌아옵니다. 모션 줄이기를 켜면 전환을 건너뜁니다. `layout`을 생략한 오버로드는 버튼에 연결된 팝업을 엽니다. [AndroidX FAB 메뉴](https://developer.android.com/reference/kotlin/androidx/compose/material3/FloatingActionButtonMenu.composable) · [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

`Material3ToggleFabOptions`에서 선택 전후의 버튼 크기, 모서리 반경, 배경색, 아이콘 색과 크기를 지정할 수 있습니다. 상태마다 기본 아이콘이나 장식용 위젯을 지정할 수 있습니다. 버튼 표면의 정렬, 고정 배치 크기, 아이콘을 바꿀 시점은 C#과 YAML에서 같은 옵션으로 설정합니다. C#의 `UseAnimatedTarget` 또는 YAML의 `options.useAnimatedTarget`을 켜면 주변 위젯의 위치를 유지하면서 포인터 입력과 접근성 영역이 버튼 면의 크기를 따라갑니다. Material 스프링으로 전환하며 모션 줄이기 설정을 따릅니다. C#에서는 진행률에 따라 해당 프레임의 스타일을 직접 조정할 수도 있습니다. 토글 FAB는 모양이 바뀌는 동안 그림자 깊이를 6 DIP로 유지합니다. 누를 때 퍼지는 리플은 선택하기 전 버튼의 대각선 절반을 반경으로 쓰며, 현재 모서리 안에 머뭅니다. 일반형과 확장형 FAB의 그림자 깊이는 평상시와 누를 때, 키보드 초점이 있을 때 6 DIP이고 포인터를 올리면 8 DIP입니다. Vulkan은 현재 버튼 모양에 맞춰 그림자를 직접 그립니다. 모양이 바뀔 때도 그림자 텍스처를 새로 만들거나 올리지 않습니다. Android의 조명과 리플 효과는 실기기에서 비교해야 합니다. [AndroidX ToggleFloatingActionButton](https://developer.android.com/reference/kotlin/androidx/compose/material3/ToggleFloatingActionButton.composable)

C#에서 `Material3FabMenuEntry`를 넘기거나 YAML에 `entries` 배열을 작성하면 항목마다 텍스트와 아이콘 위젯, 배경색과 글자색을 지정할 수 있습니다. 화면 읽기 도구는 `label`을 버튼 이름으로 읽고, 항목을 선택하면 `value`를 콜백이나 선택값 바인딩에 전달합니다. 항목의 최소 높이는 56 DIP입니다. 기본 아이콘은 24 DIP이고 라벨과 8 DIP 간격을 둡니다. 메뉴를 열고 닫을 때 배경, 라벨, 아이콘이 같은 속도로 나타나고 사라집니다. 인라인 항목을 누르면 둥근 윤곽 안에서 리플이 퍼지고, 키보드 초점 표시는 현재 리플 테마를 따릅니다. [AndroidX FAB 항목](https://developer.android.com/reference/kotlin/androidx/compose/material3/FloatingActionButtonMenuItem.composable) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

`ButtonGroup(overflowLabel, items, options)`은 버튼을 한 줄에 배치하고 공간이 부족하면 뒤쪽 항목을 메뉴로 옮깁니다. 일반 버튼은 `onClick`으로 실행 동작을 연결하고 토글 버튼은 `checked`에 양방향 바인딩을 연결합니다. 각 항목에 아이콘, 너비 비율, 사용 가능 여부를 지정할 수 있습니다. 메뉴에서도 같은 동작과 바인딩을 사용합니다. 버튼을 누르고 있으면 그 버튼이 넓어지면서 옆 버튼의 여백이 줄어듭니다. 기본 확장 비율은 15%이고 버튼 사이 간격은 12 DIP입니다. 읽기 방향과 모션 줄이기 설정을 따릅니다. C#과 YAML에서 행 안에 넣을 위젯과 메뉴 라벨, 간격, 확장 비율, 세로 정렬을 바꿀 수 있습니다. [AndroidX ButtonGroup](https://developer.android.com/develop/ui/compose/components/button-group) · [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

`ConnectedButtonGroup`은 버튼 사이를 2 DIP 띄웁니다. `choices`와 공통 `selected` 값으로 한 항목을 고르거나, `items`에 각자의 `checked` 바인딩과 실행 동작을 지정할 수 있습니다. 행의 양끝은 둥글게 유지합니다. 안쪽 모서리는 평소 8 DIP에서 누르는 동안 4 DIP로 바뀌며, 선택한 버튼은 알약 모양을 사용합니다. C#과 YAML의 `shapes.rest`, `shapes.pressed`, `shapes.checked`로 각 상태의 모서리를 정할 수 있습니다. 모서리 변화는 Material FastSpatial 스프링과 모션 줄이기 설정을 따릅니다. [AndroidX 연결형 버튼 그룹](https://developer.android.com/develop/ui/compose/components/button-group#connected-button-group)

`ButtonGroup`의 `options.overflow`에서 더 보기 버튼, 열림 상태, 메뉴 위치와 표면을 지정할 수 있습니다. 사용자 지정 버튼과 메뉴는 `expanded` 바인딩을 공유합니다. 라벨과 아이콘을 지정한 버튼이 필요하면 `ButtonGroupOverflowButton`을 사용합니다. 항목의 `menuContent`에는 스위치나 여러 동작을 담은 패널을 넣을 수 있습니다. 이 위젯은 행의 `content`와 상태를 공유하고, 같은 열림 바인딩을 바꿔 메뉴를 닫을 수 있습니다. 행 너비를 바꿔도 메뉴 위젯 인스턴스는 유지됩니다. 모든 항목이 행에 들어오면 메뉴가 닫히고 열림 값은 `false`가 됩니다. `ConnectedButtonGroup`에서도 같은 옵션을 사용할 수 있습니다. [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

`HorizontalAlignment`로 행 전체를 가로로 정렬하거나 남는 가로 공간을 버튼 사이에 나눌 수 있습니다. `Material3ButtonGroupItem.VerticalAlignment`으로 항목 하나의 세로 정렬을 따로 지정할 수 있습니다. 버튼을 누르면 이웃 버튼에서 줄일 수 있는 여백을 먼저 계산한 뒤, 그 범위 안에서 너비가 서서히 바뀝니다. 기본 버튼 그룹의 토글은 채움형 토글의 색을 사용하며, 선택하면 모서리의 둥근 정도가 줄어듭니다.

## 앱 바

상단 앱 바는 C#의 `Material3TopAppBarOptions`와 YAML의 `options`를 받습니다. 왼쪽·위쪽·오른쪽의 시스템 여백을 기본으로 사용합니다. YAML에서 `windowInsets: {}`를 지정하면 시스템 여백을 사용하지 않습니다. 평상시와 스크롤 중 표면색, 제목과 부제목, 탐색과 작업 아이콘의 색을 각각 지정할 수 있습니다. `expandedHeight`로 펼친 높이를 정하고, 두 행이 있는 앱 바는 `collapsedHeight`로 접힌 행의 높이도 정합니다. 콘텐츠 여백은 시스템 영역 안쪽에 더하며, 앱 바를 접어도 위쪽 시스템 여백은 유지됩니다.

`TopAppBar`에 `subtitle`을 지정하면 한 행에 제목과 부제목을 두 줄로 표시합니다. `options.titleAlignment`의 `Start`, `Center`, `End`로 읽는 방향에 맞춰 두 줄을 정렬합니다. 가운데 정렬을 선택하면 앱 바 전체의 가운데에 배치하고, 탐색 버튼이나 작업 버튼과 겹칠 때는 자리를 옮깁니다. `TwoRowsTopAppBar`에서는 `expandedTitle`과 `expandedSubtitle`, `collapsedTitle`과 `collapsedSubtitle`로 펼쳤을 때와 접혔을 때 다른 문구를 표시할 수 있습니다. [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

`Material3AppBarTitleContent`로 제목과 부제목에 위젯을 넣을 수 있습니다. YAML에서는 한 행에 `titleContent`를, 두 행에 `expandedContent`와 `collapsedContent`를 지정합니다. 각 자리에 별도의 위젯 인스턴스를 사용합니다. 위젯은 제목 또는 부제목의 글꼴 스타일과 색을 상속하고, 콘텐츠가 높으면 행도 커집니다. 펼치고 접는 도중에는 현재 상태의 제목만 입력을 받고 접근성 트리에 나타납니다. [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

하단 앱 바는 C#의 `Material3BottomAppBarOptions`와 YAML의 `options`를 받습니다. 왼쪽·아래쪽·오른쪽의 시스템 여백을 기본으로 사용하며, 표면과 콘텐츠의 색, 톤 고도, 콘텐츠 여백을 따로 정할 수 있습니다.

`FlexibleBottomAppBar`의 `content`에 개별 항목을 넘기면 기본으로 항목 사이 간격을 균등하게 나누고 양 끝에 16 DIP를 남깁니다. 항목을 가운데에 모아 32 DIP 간격으로 배치하려면 `options.horizontalArrangement`에 `Center`를, `options.spacing`에 `32`를 지정합니다. [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

`AppBarRow`와 `AppBarColumn`은 배치 순서대로 공간에 들어가는 작업을 표시합니다. 작업 수가 `maxItemCount`를 넘으면 마지막 자리에 메뉴 버튼을 놓고, 나머지 작업은 순서대로 메뉴에 넣습니다. `Material3AppBarAction`의 `Checked`를 바인딩하면 앱 바와 메뉴에서 같은 토글 상태를 바꿀 수 있습니다. YAML에서는 `commands`에 작업을, `selected`에 선택값 바인딩을 넘깁니다. 이 방식의 기본 크기는 내부 요소에 맞춰집니다. 작업 이름만 넘길 때는 YAML의 `actions`를 사용합니다.

작업의 `InlineContent`와 `MenuContent`에 각각 위젯을 지정하면 앱 바와 메뉴에서 서로 다른 컨트롤을 표시할 수 있습니다. 앱 바는 배치 공간이 바뀌어도 두 위젯을 보존합니다. 컨트롤은 자체 동작을 수행하고 같은 상태에 바인딩할 수 있습니다. C#에서는 `Material3AppBarMenuState`의 `Show()`와 `Dismiss()`로 메뉴를 제어합니다. YAML에서는 `type: AppBarMenuState`로 선언한 상태를 `overflow.state`에 참조로 넘기거나 `overflow.expanded`에 불리언 상태를 바인딩합니다. 직접 만든 메뉴 버튼에는 같은 상태를 넘깁니다. 상태를 받는 `AppBarOverflowIndicator`에는 모양, 색상, 상호작용을 지정하는 아이콘 버튼 옵션을 사용할 수 있습니다.

상단 앱 바와 콘텐츠를 `ScrollableAppBars`에 넣으면 세로 스크롤과 연결됩니다. `Pinned`는 앱 바를 상단에 고정합니다. `EnterAlways`는 아래로 스크롤할 때 접히고, 방향을 바꾸면 즉시 펼쳐집니다. `ExitUntilCollapsed`는 콘텐츠가 맨 위로 돌아온 뒤 앱 바를 펼칩니다. 높이가 큰 앱 바는 접히면서 작은 제목으로 바뀝니다. Large Flexible 앱 바를 펼쳤을 때 높이는 120단위이며, 부제목이 있으면 152단위입니다. `hideBottomBarOnScroll`을 켜면 하단 앱 바가 콘텐츠 스크롤에 따라 숨거나 나타나며, 하단 앱 바를 직접 끌 수도 있습니다.

상단 앱 바의 기본 제목 색상은 `OnSurface`, 부제목 색상은 `OnSurfaceVariant`입니다. 제목이 여러 줄로 넘어가면 앱 바 높이도 늘어날 수 있습니다. 한 줄 상단 앱 바는 스크롤에 따라 배경색이 바뀔 때 Material의 `DefaultEffects` 스프링을 사용합니다. 높이가 큰 상단 앱 바는 접히는 비율에 `FastOutLinearIn` 곡선을 적용하고 Oklab 색 공간에서 배경색을 보간합니다. 기본 `BottomAppBar`의 시작, 위, 끝 여백은 각각 4 DIP입니다. 기본 여백에서 플로팅 작업 버튼은 위에서 12 DIP, 글 방향의 끝에서 16 DIP 떨어집니다. `FlexibleBottomAppBar`는 가로 양쪽에 16 DIP를 두고 내부 요소를 세로 가운데에 배치합니다.

호스트가 화면 읽기 프로그램이 동작 중임을 알리면 본문을 스크롤하는 동안에도 하단 앱 바가 완전히 표시됩니다. C#의 `BottomTouchExploration`이나 YAML의 `options.bottomTouchExploration` 바인딩으로도 이 동작을 켤 수 있습니다.

단일 행 상단 앱 바는 접히는 동안에도 탐색 버튼, 제목, 작업 버튼을 보이는 영역의 세로 가운데에 배치합니다. 높이가 큰 상단 앱 바는 위쪽 행을 유지하고 펼친 제목을 아래쪽 행의 하단에 맞춰 움직입니다. 제목과 아이콘 영역에는 각각 가로 여백이 있습니다. `BottomAppBar`와 `FlexibleBottomAppBar`에는 위젯을 직접 넣을 수 있습니다. YAML의 `content`에 위젯을 나열합니다. 기본 하단 앱 바는 글 방향의 시작 쪽부터 배치하고, 가변 하단 앱 바는 가로 공간에 고르게 배치합니다. 어느 쪽이든 `FlexSpacer`로 시작 쪽과 끝 쪽 작업을 나눌 수 있습니다.

`options.topState`나 `options.bottomState`에 `Material3AppBarState`를 넘기면 앱 바가 접힐 수 있는 거리, 접힌 비율, 본문이 소비한 스크롤 거리를 읽을 수 있습니다. C#에서는 `HeightOffset`에 값을 쓰고, YAML에서는 `options.topHeightOffset`과 `options.bottomHeightOffset`을 바인딩합니다. 높이 오프셋은 펼친 상태의 0에서 접힌 상태의 음수 한계까지입니다. `options.contentPosition`을 바인딩하면 본문을 이동시키고 배치 후의 위치를 읽을 수 있습니다. 역방향 배치에서는 맨 아래가 시작점인 0입니다. 이 위치를 직접 바꿔도 앱 바가 기록한 스크롤 누계는 유지됩니다. 하단 앱 바가 완전히 펼쳐지거나 숨은 상태에서 본문 위쪽 끝을 향한 관성 스크롤에 속도가 남으면 그 누계를 0으로 돌립니다. `topCanScroll`과 `bottomCanScroll`은 각 앱 바가 본문 스크롤을 따라 움직일지 정합니다. 역방향 목록의 `EnterAlways`는 기본값에서 앱 바와 목록이 같은 입력을 받습니다. C#에서 `ShareReverseScroll = false`를 지정하거나 YAML에서 `options.shareReverseScroll`을 `false`로 설정하면 앱 바가 움직이는 동안 그 입력을 먼저 사용합니다. 목록은 앱 바가 해당 방향의 끝에 닿았을 때부터 움직입니다. 접히는 앱 바는 본문과의 연동을 꺼도 직접 끌 수 있으며, 손을 떼면 설정한 방식으로 위치를 잡습니다. 터치 탐색 중에는 본문을 스크롤하거나 하단 앱 바를 직접 끌어도 하단 앱 바가 완전히 표시됩니다. YAML에서는 `type: AppBarState`로 상태를 선언하고 `ref`로 넘깁니다. [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

앱 바와 스크롤 영역을 따로 배치하려면 하나의 `Material3AppBarScrollBehavior`를 `ConnectTopAppBar`, `ConnectBottomAppBar`와 공유합니다. C#에서는 이 객체의 `Connection`을 `UiScrollView.NestedScrollConnection`이나 `UiVerticalScrollViewport.Connection`에 넘깁니다. 중첩된 영역에서는 앱 바를 제어할 가장 바깥쪽 영역에 연결해야 같은 이동이 한 번만 전달됩니다. YAML에서는 `type: AppBarScrollBehavior`를 선언하고 두 바와 `AppBarScrollView`에 같은 참조를 넘깁니다. YAML의 기본 동작은 아래로 스크롤할 때 접히고 방향을 바꾸면 즉시 펼쳐집니다. [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

앱 바를 직접 끌었다 놓으면 AndroidX의 관성 곡선을 따라 움직인 뒤 가까운 끝 위치에 맞춥니다. AndroidX 1.5.0의 동작에 따라 하단 앱 바의 관성 방향은 드래그 방향과 반대입니다. 상단은 `DefaultEffects` 스프링을, 하단은 표준 또는 Expressive 테마에 맞춘 `FastSpatial` 스프링을 사용합니다. C#과 YAML에서 `motion`을 `SnapOnly`, `FlingOnly`, `None`으로 바꿀 수 있습니다. 움직이는 앱 바를 다시 누르면 멈추고, 드래그가 취소되면 관성을 적용하지 않습니다. `reducedMotion`이나 운영체제의 모션 줄이기를 켠 경우 관성을 생략하며, 끝 위치에 맞추는 옵션이 켜져 있으면 즉시 맞춥니다.

본문을 끌면 앱 바와 목록이 각 스크롤 모드에 따라 움직임을 나눠 받습니다. `Dux.ScrollView`를 넣거나 `ScrollableAppBars` 본문에 다른 `ScrollableAppBars`를 넣어도 같은 방식으로 동작합니다. 먼저 바깥쪽 앱 바가 이동 거리와 관성 속도를 받을 수 있습니다. 그다음에는 안쪽 목록이 먼저 움직이고, 끝에 닿으면 바깥쪽 목록이 이어서 움직입니다. 휠을 한 번 굴리는 도중 안쪽 목록이 끝에 닿았을 때도 남은 거리를 바깥쪽에 전달합니다. 관성으로 이동한 뒤에도 속도가 남으면 안쪽 앱 바에 먼저 전달합니다. 바깥쪽 앱 바는 그 뒤에 남은 속도를 받습니다. 본문의 버튼은 짧게 눌러 실행할 수 있습니다. Windows에서는 터치 호환 포인터 입력을, X11에서는 XInput 2.2 터치 이벤트를 사용합니다. 갤러리의 **ScrollableAppBars**에서 앱 바가 두 개 있는 패널의 안쪽 목록을 끌거나 그 위에서 휠을 굴려 볼 수 있습니다. 사용자 정의 세로 영역도 `UiVerticalScrollViewport.Begin`으로 같은 경로에 연결할 수 있습니다. 갤러리의 **사용자 정의 세로 영역의 앱 바**에서 앱에 등록한 YAML 팩터리도 볼 수 있습니다. [Compose 중첩 스크롤](https://developer.android.com/develop/ui/compose/touch-input/scroll/nested-scroll-modifiers) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

`animations`를 쓰면 `top`과 `bottom`에 각각 움직임을 지정할 수 있습니다. `fling`은 `Spline`이나 `Exponential` 감쇠와 마찰 계수를 지원합니다. `snap`은 `Spring`의 강성과 감쇠비, 또는 `Tween`의 재생 시간과 이징을 받습니다. C#에서는 `CreateTimeline`으로 관성 궤적을, `Progress`로 트윈의 진행 곡선을 직접 지정할 수 있습니다. 개별 값을 생략하면 해당 앱 바의 기본값을 씁니다. 갤러리의 **앱 바 움직임 설정** 패널에서 상단의 느린 트윈과 하단의 스프링을 비교할 수 있습니다. [앱 바 소스](../src/Duxel.Material3/AppBarMotionOptions.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel) · [AndroidX 관성 구현](https://dl.google.com/dl/android/maven2/androidx/compose/animation/animation-android/1.12.0/animation-android-1.12.0-sources.jar)

Material에는 기본 글자 역할 15개와 각각에 대응하는 강조 역할 15개가 있습니다. Android의 기본 `Typography()`처럼, 처음에는 강조 역할도 대응하는 기본 역할과 같은 글자 크기·줄 높이·굵기·자간을 사용합니다. 강조 역할에 별도 값을 적용하려면 테마 옵션에서 C#은 `TypographyPreset = Material3TypographyPreset.Emphasized`, YAML은 `typographyPreset: Emphasized`를 지정합니다. 두 설정 모두 역할별 값을 바꿀 수 있습니다. Windows의 DirectWrite와 Linux의 Pango에 자간을 전달해 너비를 재고 래스터와 벡터 글자를 배치합니다. 줄바꿈은 글꼴 엔진이 잰 너비로 결정하며, 결합 문자를 떼어 내지 않습니다. 갤러리에서는 같은 문장을 같은 너비에 놓고 큰 본문의 Material 자간과 추가 자간이 없는 상태를 비교할 수 있습니다. Android와 같은 줄바꿈 규칙, 글꼴 선택, 편집용 텍스트의 동작은 별도로 검증해야 합니다. [DirectWrite 자간](https://learn.microsoft.com/en-us/windows/win32/directwrite/justification--kerning--and-spacing) · [Pango 자간](https://docs.gtk.org/Pango/func.attr_letter_spacing_new.html)

## 캐러셀과 스크롤

`HorizontalCenteredHeroCarousel`은 큰 카드 양옆에 좁은 미리보기를 배치합니다. `HorizontalMultiBrowseCarousel`은 AndroidX 1.5.0의 우선순위를 따라 화면 너비에 맞는 큰 카드와 중간·작은 미리보기 조합을 고릅니다. 두 유형 모두 스크롤하는 동안 카드의 중심과 보이는 너비를 함께 조정하고, 처음과 끝에서는 큰 카드를 화면 가장자리 쪽으로 옮깁니다. 놓는 순간의 위치를 기준으로 앞뒤 카드 중 하나를 고릅니다. 초속 400 논리 픽셀 이상이면 놓는 방향을 따르고, 그보다 느리면 끌어온 거리와 실제 카드 위치를 기준으로 고릅니다. 선택한 카드는 강성 400의 임계 감쇠 스프링으로 자리를 잡습니다. `HorizontalUncontainedCarousel`은 스와이프를 놓으면 AndroidX 스플라인으로 감속하며 카드 사이에서도 멈춥니다. 움직이는 도중 다시 누르면 그 자리에서 멈춥니다. 가로 여백은 목록의 처음과 끝에 반영하므로 중간에는 화면 너비를 모두 씁니다. 세 유형 모두 가로 드래그, 오른쪽에서 왼쪽으로 읽는 방향, 키보드 및 접근성 스크롤을 지원합니다. 내용이 카드 높이를 넘으면 카드의 보이는 영역까지만 그립니다.

`Material3CarouselState`를 사용하면 드래그하거나 애니메이션으로 이동하는 동안 정렬 기준점에 가장 가까운 항목을 읽을 수 있습니다. `ScrollToItem`은 다음 프레임에서 즉시 이동하고, `AnimateScrollToItem`은 캐러셀의 전환 효과를 사용합니다. 동작 줄이기를 켜면 즉시 이동합니다. 대기 중인 요청이 여러 개면 마지막 요청을 적용합니다. `userScrollEnabled: false`로 설정해도 코드에서 이동할 수 있습니다. `CurrentItem`, `ItemCount`, `IsScrollInProgress`는 연결된 캐러셀의 상태를 나타냅니다. 캐러셀마다 상태를 하나씩 만듭니다. YAML에서는 `Material.CarouselState` 입력을 선언하고 `state: { ref: ... }`로 전달합니다. [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

`DispatchRawDelta`는 배치가 끝난 캐러셀을 다음 프레임에 논리 픽셀 단위로 이동시킵니다. 현재 화면에서 이동할 수 있는 거리를 반환하며 카드 사이의 위치도 그대로 유지합니다. 양수는 읽는 방향에 관계없이 뒤쪽 항목으로 이동합니다. 상태를 연결한 캐러셀에서 `flingMode`를 `SingleAdvance`로 지정하면 이웃 카드에 맞춰 멈추고, `MultiBrowse`는 놓을 때의 속도에 따라 여러 카드를 지난 뒤 카드에 맞춰 멈출 수 있습니다. `NoSnap`은 감속한 자리에 멈춥니다. 기본 동작은 중앙 강조형과 여러 카드를 보여 주는 유형에서 `SingleAdvance`, 끝이 잘려 보이는 유형에서 `NoSnap`입니다. [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

`directionalPadding`으로 `start`, `top`, `end`, `bottom` 여백을 각각 지정합니다. 시작과 끝 여백은 읽는 방향을 따르고, 위아래 여백은 카드에 쓸 수 있는 높이를 줄입니다. `Material3CarouselState(initialItem, initialItemOffsetFraction)`로 카드 사이 위치에서 시작할 수 있습니다. 이동 비율은 카드 간격의 −0.5부터 0.5까지입니다. `CurrentItemOffsetFraction`에서 실제 표시 위치를 읽을 수 있으며, 같은 상태를 다른 캐러셀에 연결할 때 이 위치를 이어서 씁니다. [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

항목이 많거나 목록이 바뀌는 경우 `Material3CarouselItems`를 `source`로 전달합니다. 캐러셀은 화면에 보이는 카드와 그 주변의 소수 카드만 만듭니다. `Material3CarouselItems(count, create)`는 항목의 순서를 키로 씁니다. 항목의 순서나 내용이 바뀌어도 같은 카드를 이어서 쓰려면 `IUiVirtualListSource`의 겹치지 않는 키와 `Bind`를 구현합니다. 항목이 늘거나 줄면 `ItemCount`를 바꾸고, 데이터를 수정한 뒤 `Refresh()`를 호출하면 현재 범위의 카드를 다시 연결합니다. 먼 카드로 이동할 때는 목적지 가까이부터 애니메이션을 시작해 중간 카드를 모두 만들 필요가 없습니다. YAML에서는 `Material.CarouselItems` 입력을 선언하고 `source: { ref: ... }`로 전달합니다. [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

`motion.snap`에서 카드에 맞춰 멈출 때 쓸 스프링의 강성과 감쇠비 또는 시간 기반 애니메이션의 길이와 속도 곡선을 지정합니다. `motion.decay`에서는 스플라인·지수 감속과 마찰 계수를 고릅니다. C#에서는 애니메이션 진행률 계산 함수와 직접 정의한 감속 함수도 전달할 수 있습니다. `AnimateScrollToItem`에 `Material3CarouselSnapOptions`를 넘기면 그 이동에만 적용합니다. 시스템의 동작 줄이기 설정은 두 방식에 모두 적용됩니다. [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

캐러셀에 카드를 직접 넣으면 카드가 온전히 보이는 자리에서 원래 테두리와 모서리를 그대로 표시합니다. 좁은 자리에서는 캐러셀이 정한 너비에 맞춰 카드를 잘라 보여 줍니다. `items`에 `Material.CarouselItem`을 넣으면 마스크의 둥글기, 각 모서리의 크기, 다각형이나 경로를 지정할 수 있습니다. `border`를 주면 너비가 바뀔 때 테두리도 같은 모양을 따릅니다. 그리기와 포인터 입력은 마스크 안에서만 이루어집니다. [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

`Dux.ScrollView`, `Dux.VirtualList`, `Dux.VirtualGrid`에서 `Material.CarouselParallaxScrollEffect`로 항목을 감싸면 항목이 스크롤 영역에 들어오거나 나갈 때 가로세로 비율에 따라 내용이 이동하고 마스크가 좁아집니다. 스크롤 방향을 따르며, 양방향으로 스크롤하는 영역에서는 `axis`에 `Horizontal`이나 `Vertical`을 지정합니다. 모양과 테두리는 `CarouselItem`과 같은 옵션을 씁니다.

세로 `Dux.ScrollView`에 캐러셀을 넣으면 카드를 손가락으로 옆으로 밀어 넘기거나 위아래로 밀어 목록을 스크롤할 수 있습니다. 세로로 끌거나 놓으면 누른 위치의 가장 안쪽 스크롤 영역부터 움직입니다. 끝에 닿으면 바깥 영역이 남은 거리를 이어받습니다. 카드 안의 버튼은 짧게 눌러 실행할 수 있습니다. 갤러리의 **세로 스크롤 안의 캐러셀** 예제는 `UiScrollOptions.AllowMouseContentDrag`도 켜서 마우스로 끌어 볼 수 있습니다. YAML에서는 `ScrollView`에 `allowMouseContentDrag: true`를 지정합니다. [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

캐러셀 안 버튼에서 가로로 끌면 카드를 넘기고, 세로로 끌면 바깥의 세로 드래그 영역이 입력을 받을 수 있습니다. 짧게 누르면 버튼이 작동합니다. 캐러셀이 끝에 닿으면 가까운 가로 스크롤 영역부터 남은 드래그 거리를 차례로 받습니다. 방향을 바꾸면 캐러셀이 즉시 반대쪽으로 움직입니다. 자유 스크롤 캐러셀이 관성으로 움직이다 끝에 닿으면 바깥 스크롤 영역이 같은 감속 곡선을 이어받습니다. 스크롤 영역을 누르면 관성이 멈추고, 움직임 줄이기 설정을 켜면 관성 스크롤을 생략합니다. 가로 가상 목록과 가상 그리드도 같은 방식으로 이어받습니다. 큰 목록에서도 소수점 아래 스크롤 위치를 유지하며, 캐러셀 항목이 화면 밖으로 나가 제거된 뒤에도 관성 스크롤이 이어집니다. C#에서 직접 만든 뷰포트도 `UiHorizontalScrollViewport.Begin`을 호출하면 같은 입력을 받습니다. 이렇게 연결하면 자식 위젯을 뷰포트 안에 그리고, 읽는 방향을 기준으로 한 가로 스크롤 위치를 가져올 수 있습니다. 배치와 스크롤 조작부는 사용자 정의 위젯에서 구성합니다. 갤러리에서는 사용자 정의 영역을, YAML 예제에서는 기본 ScrollView를 사용합니다. C# 뷰포트에 `IUiNestedScrollConnection`을 설정하면 `OnPreScroll`은 바깥 영역부터 이동을 제안하고, `OnPostScroll`은 안쪽 영역부터 적용한 거리와 남은 거리를 전달합니다. 캐러셀 예제는 드래그와 이어받은 관성의 이동 거리를 각각 보여 줍니다. Material 앱 바는 세로 드래그, 휠, 관성에서 같은 콜백을 사용합니다. 자유 스크롤 캐러셀을 놓으면 `OnPreFling`에서 초기 속도를 전달하고, 끝에 닿거나 중간에서 멈추면 `OnPostFling`에서 남은 속도를 전달합니다. 콜백에서 속도의 일부를 사용하면 바깥 영역은 그만큼 줄어든 속도로 감속을 이어갑니다. 카드에 맞춰 정렬하는 두 캐러셀도 `OnPreFling`에서 남은 속도로 정렬할 카드를 고르고 스프링을 시작합니다. 카드가 정렬되면 `OnPostFling`은 사용한 속도를 알리고 남은 속도를 0으로 전달합니다. 갤러리의 사용자 정의 영역에서 자유 스크롤과 카드 정렬을 비교하고, 바깥 영역이 놓는 속도를 먼저 받게 할 수 있습니다. Core는 Material 앱 바, 시트, 당겨서 새로 고침이 사용하는 세로 스크롤 경로에도 놓기 전후의 속도 콜백을 전달합니다. 본문이 끝에 닿으면 관성 감속을 시작할 수 있는 첫 앱 바가 그 지점의 속도를 받습니다. 다른 앱 바도 현재 위치를 기준으로 정렬할 수 있습니다. 앱에서 팩터리를 등록하면 같은 사용자 정의 가로 뷰포트를 YAML로 선언할 수 있습니다. 갤러리에서 YAML 소스를 확인할 수 있고 Material 샘플에서 그 선언을 컴파일해 실행합니다. [사용자 정의 뷰포트 소스](../samples/Duxel.Material3.Sample/CustomCarouselViewport.duxel) [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

`SwipeToDismissBox`는 읽는 방향과 그 반대 방향으로 밀 수 있습니다. 손을 뗄 때 속도가 초당 125 논리 단위 이상이면 움직이던 방향의 다음 위치로 이동합니다. 그보다 느리게 움직이고 있으면 진행 방향 뒤쪽에 있는 위치에서 얼마나 멀어졌는지 확인합니다. 기본 기준 거리는 56 논리 단위입니다. 멈춘 뒤 손을 떼면 가장 가까운 위치로 이동합니다. 이동에는 AndroidX의 FastOutSlowIn 곡선과 300ms를 사용하며, 애니메이션 줄이기 설정을 반영합니다. 움직이는 카드를 다시 잡으면 그 자리에서 이어 밀 수 있습니다. `value`로 카드를 닫거나 가운데로 되돌리고, `settledValue`로 실제 도착한 위치를 읽습니다. `onDismiss`는 카드가 끝에 도착하면 실행됩니다. C#에서는 열거형을, YAML에서는 0(가운데), 1(읽는 방향), -1(읽는 방향의 반대)을 사용합니다. [Android 스와이프 동작](https://developer.android.com/reference/kotlin/androidx/compose/foundation/gestures/AnchoredDraggableDefaults) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

`Material3SwipeToDismissBoxState`를 전달하면 움직이는 동안의 `CurrentValue`, 목표 위치인 `TargetValue`, 마지막으로 도착한 `SettledValue`를 각각 읽을 수 있습니다. `DismissDirection`은 현재 밀린 방향, `Progress`는 이동 진행률, `RequireOffset()`은 가운데를 기준으로 한 이동 거리를 돌려줍니다. `SnapToAsync`는 한 프레임에서 위치를 바꿉니다. `DismissAsync`와 `ResetAsync`는 카드가 목표 위치에 도착하면 완료됩니다. 움직이는 카드를 다시 잡거나 명령을 교체하면 이전 작업이 취소됩니다. 취소 토큰을 사용하면 화면에 마지막으로 표시한 위치에서 멈춥니다. 상태를 만들 때 카드 너비에 따라 밀기 기준 거리를 계산하는 함수를 지정할 수 있습니다. 상태를 전달한 카드에는 접근성 도구에서 사용할 닫기와 되돌리기 동작이 있으며, `dismissActionLabel`과 `restoreActionLabel`로 이름을 바꿀 수 있습니다. YAML에서는 `Material.SwipeToDismissBoxState`를 만들고 `state: { ref: SwipeState }`로 전달합니다. 이벤트 처리기에서도 같은 명령을 호출할 수 있습니다. 배경은 스와이프 영역과 같은 크기로 배치되며 카드가 멈춰 있을 때도 투명한 앞면 아래로 보입니다. 앞면이 영역을 완전히 벗어나면 배경에서 입력할 수 있습니다. 카드가 닫힌 상태에서 너비를 바꾸면 카드가 다시 나타나지 않고 닫힘 위치가 새 너비에 맞춰집니다. 지원 목록은 현재 AndroidX 스와이프 API를 대상으로 합니다. 사용이 중단된 감쇠 오버로드는 별도로 추적합니다.

`PullToRefreshBox`는 아래로 당길 때 시작 지점의 `Dux.ScrollView`부터 바깥 스크롤 영역까지 차례로 맨 위에 도달한 뒤, 남은 거리로 새로고침 표시를 움직입니다. 위로 밀면 표시를 먼저 접습니다. 기준선을 넘겨 손을 떼면 새로고침을 한 번 요청합니다. 손을 뗀 위치에서 AndroidX와 같은 스프링으로 기준선까지 이동하거나 화면 밖으로 돌아갑니다. 표시가 이동하는 동안에도 목록은 스크롤할 수 있습니다. 애니메이션 줄이기를 켜면 즉시 이동합니다. `distanceFraction`으로 화면에 보이는 위치를 읽을 수 있으며 기준선을 넘기면 1보다 커집니다.

원형은 당길 때 보이던 화살표를 새로고침 중 회전하는 표시로 부드럽게 바꿉니다. 당기는 동안과 새로고침 중에는 높이 3의 그림자를 사용합니다. 강조형은 기본 높이가 0이며, 새로고침 기준에 이를 때까지 원에서 꽃잎 모양(SoftBurst)으로 바뀝니다. 그보다 더 당기면 모양을 유지하면서 계속 회전합니다. 새로고침 중에는 650ms마다 다음 도형으로 바뀌기 시작하며 AndroidX의 일곱 도형을 반복합니다. `LoadingIndicator`와 `ContainedLoadingIndicator`에도 같은 도형 데이터를 사용합니다. 운영체제에서 모션을 줄이도록 설정하면 새로고침 중 표시의 움직임이 멈춥니다. 기본 표시의 당김 진행률과 새로고침 중 상태는 보조 기술에서도 확인할 수 있습니다. 강조형과 직접 만든 표시도 같은 위치와 새로고침 기준을 사용합니다. Duxel은 그림자 텍스처를 저장해 다시 사용합니다. Android와 그림자 및 가장자리 픽셀이 일치하는지는 더 확인해야 합니다. [AndroidX 새로고침 소스](https://dl.google.com/dl/android/maven2/androidx/compose/material3/material3-android/1.5.0/material3-android-1.5.0-sources.jar)

두 기본 표시 모두 당김 상태에서 새로고침 상태로 전환할 때 현재 테마의 `DefaultEffects` 스프링을 사용합니다. 원형의 당김 화살표도 새로고침 기준에 이르면 같은 스프링으로 불투명도를 바꿉니다. C#에서는 테마 옵션의 `SpringScheme.DefaultEffects`, YAML에서는 `springScheme.defaultEffects`로 설정합니다.

C#의 `Material3RefreshIndicatorOptions`나 YAML의 `indicatorOptions`에서 그림자 높이, 배경색, 표시 색, 윤곽, 너비와 높이를 지정할 수 있습니다. 표시가 내려오는 거리 `maxDistance`와 새로고침을 시작하는 기준 `threshold`는 각각 기본값이 80이며 따로 설정합니다. 두 거리를 맞추려면 같은 값을 지정합니다. 직접 만든 `indicator`는 지정한 크기와 윤곽 안에 그리며 전경색은 콘텐츠에서 정합니다. 새로고침 영역이 짧아도 표시의 위치는 유지하고, 영역 밖으로 나가는 표시와 그림자는 잘라 냅니다. [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

직접 만든 세로 스크롤 영역은 `UiVerticalScrollViewport.Begin`으로 입력을 연결합니다. C#이나 YAML에서 `contentHandlesScroll: true`를 지정하면 콘텐츠가 자체 스크롤 영역을 사용합니다. 기본 세로 가상 목록과 그리드는 자동으로 연결되며 스크롤 위치를 `double` 정밀도로 유지합니다. 터치로 기본 스크롤할 수 있고, 가상 뷰포트 옵션에서 `AllowMouseContentDrag`를 켜면 마우스로도 끌 수 있습니다. 아래로 끌어 콘텐츠가 맨 위에 닿으면 남은 당김 거리가 새로고침 표시로 전달됩니다. 위로 방향을 바꾸면 표시가 먼저 들어가고 나머지 거리만큼 콘텐츠가 움직입니다. 기준선을 넘은 상태에서 포인터를 멈췄다가 놓아도 새로고침할 수 있습니다. 드래그를 취소하거나 휠 또는 관성으로 스크롤하는 경우에는 새로고침을 실행하지 않습니다. [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

## 표시기와 물결 효과, 목록 항목

두 로딩 표시의 기본 영역은 48 × 48이며 표시 도형의 기준 크기는 38입니다. 기본형은 투명한 영역에 테마의 기본색으로 표시합니다. 컨테이너형은 테마의 기본 컨테이너 색과 그 위에 쓰는 전경색을 사용하며, 기본적으로 완전히 둥근 윤곽 안에 표시를 그립니다. 진행률을 읽는 함수가 0보다 작거나 1보다 큰 값을 반환하면 범위 안으로 제한하고, NaN은 0으로 처리합니다. 진행률이 없으면 도형이 바뀌며 회전합니다. 운영체제나 위젯 옵션에서 모션 줄이기를 선택하면 도형이 정지합니다. 보조 기술에는 진행률 범위 또는 로딩 중 상태를 제공하고, C#의 `AccessibleLabel`이나 YAML의 `accessibleLabel`로 이름을 지정할 수 있습니다.

로딩 표시에 도형을 직접 지정하려면 YAML의 `options.polygons`나 C# 옵션의 `Polygons`에 두 개 이상을 넣습니다. 진행률을 0에서 1로 올리면 지정한 순서대로 한 번 바뀝니다. 진행률이 없는 표시는 마지막 도형에서 첫 도형으로 돌아갑니다. `LoadingIndicator`의 색은 `color`로 지정합니다. `ContainedLoadingIndicator`에는 표시 색 `indicatorColor`, 배경색 `containerColor`, 표시를 잘라 내는 배경 윤곽 `containerShape`를 지정할 수 있습니다. 움직이는 모양은 닫힌 윤곽 하나로 이루어집니다. 꼭짓점으로 정의한 다각형은 외접 사각형의 중심을 기준으로 한 방향으로 한 바퀴 돌아야 합니다. 정다각형이나 꼭짓점으로 정의한 다각형에는 `rounding: { radius: 0.12, smoothing: 0.25 }`처럼 모서리의 반지름과 부드러움을 지정할 수 있습니다. 두 값의 범위는 0~1입니다. `rounding.perVertex`는 꼭짓점마다 반지름과 부드러움을 따로 지정합니다. 두 윤곽의 모서리를 짝지어 직선과 베지어 곡선을 미리 나누고, 진행률이 바뀔 때 두 곡선 사이의 모양을 그립니다. 직접 그린 경로는 C#에서 `Material3SurfacePolygon.FromPath`로, YAML에서는 `contours`로 지정합니다. 전환하는 동안 원래의 직선과 이차·삼차 베지어 곡선을 유지합니다. 중심을 기준으로 각도가 되돌아가는 오목한 경로는 곡선을 따라 이동한 거리로 위치를 맞춥니다. 가장자리에 픽셀을 그리는 방식은 Android와 차이가 있을 수 있습니다. [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

조작할 수 있는 `Surface`, `ListItem`, `SegmentedListItem`과 Material 드롭다운 항목은 터치할 때 Android 16 방식으로 물결을 그립니다. 물결이 누른 곳에서 퍼져 표면 가운데로 이동하고, 퍼지는 동안 가장자리가 잠시 반짝입니다. 물결은 450ms 동안 퍼진 뒤, 손을 뗀 시점과 퍼짐이 끝난 시점 중 늦은 때부터 375ms 동안 사라집니다. Surface의 마우스·키보드 입력과 일반·아이콘·토글·플로팅 버튼에는 Material 3 공통 물결 효과를 적용합니다. 공통 물결은 225ms 동안 퍼지고, 짧게 눌렀다 떼면 곧바로 가장 짙어지며 150ms 동안 사라집니다. 물결은 구성요소의 윤곽 안에 표시되며, 연달아 누르면 앞의 물결이 사라지는 동안 새 물결이 시작됩니다. 동작 줄이기를 켜면 색만 바뀝니다. 경계 밖으로 퍼지는 사용자 지정 효과와 다른 조작 위젯의 Android 물결은 추가 검증 항목입니다. [Material 3 ripple 1.5.0](https://dl.google.com/dl/android/maven2/androidx/compose/material3/material3-ripple-android/1.5.0/material3-ripple-android-1.5.0-sources.jar) · [Android 16 RippleAnimationSession](https://android.googlesource.com/platform/frameworks/base/+/99b01a65cc4c104933788b3143285ab6bae65827/graphics/java/android/graphics/drawable/RippleAnimationSession.java)

`Material.RippleTheme(content, options)`으로 공통 파문 렌더러를 사용하는 컨트롤의 효과를 한 번에 설정합니다. 파문 색과 누르기·호버·포커스·끌기의 불투명도를 각각 지정할 수 있습니다. `Focus`로 색상 레이어나 안쪽 테두리를 고르면 아이콘 버튼의 개별 포커스 설정보다 우선합니다. `OuterStrokeColor`와 `InnerStrokeColor`로 테두리의 두 색을 지정할 수 있습니다. 각 선의 너비와 윤곽에서 안쪽으로 들어가는 거리는 DIP 단위로 지정합니다. 너비를 0으로 설정하면 1픽셀로 그립니다. 두 선 모두 다각형이나 잘린 모서리를 포함해 현재 윤곽을 따릅니다. 테마를 중첩하면 가장 가까운 파문 테마가 적용됩니다. `Enabled: false`로 시각 효과를 끌 수 있으며 포커스, 입력 동작, 시스템 고대비 표시는 유지됩니다. YAML에서는 `RippleTheme`의 `content`와 `options`를 사용합니다. [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel) · [Duxel API](../src/Duxel.Material3/RippleTheme.cs)

지원·제안·필터 칩의 기본형과 돌출형, 입력 칩에서 같은 누름 효과를 사용합니다. 기본 탭과 보조 탭은 스크롤할 수 있는 줄에서도 탭 전체에 물결을 표시합니다. 탐색 바와 레일은 선택 표시와 같은 둥근 영역에서만 물결을 그립니다. 둥근 영역 바깥의 글자를 눌러도 항목이 선택됩니다. 마우스와 키보드로 선택하거나 접근성 도구로 조작할 수 있습니다. [AndroidX Material 3 1.5.0 소스](https://dl.google.com/dl/android/maven2/androidx/compose/material3/material3-android/1.5.0/material3-android-1.5.0-sources.jar) · [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs)

단일 선택과 복수 선택 세그먼트 버튼의 물결은 누른 조각과 둥근 줄의 경계 안에 그립니다. 분할 버튼은 채우기와 테두리에 사용한 모서리로 물결도 자릅니다. 누르거나 선택을 바꿔 안쪽 모서리가 움직이면 물결의 경계도 함께 바뀝니다. 오른쪽에서 왼쪽으로 읽는 화면에서는 모서리도 함께 뒤집힙니다. [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs)

목록 행을 표시 전용, 클릭, 단일 선택 또는 체크 토글로 구성할 수 있습니다. 길게 누르기와 짧게 누르기에 동작을 따로 연결할 수 있고, 행 안의 버튼도 자기 동작을 처리합니다. 구획형 목록은 첫 행, 중간 행, 마지막 행의 모서리를 다르게 그립니다. 방향을 바꾸면 앞뒤 콘텐츠의 자리도 뒤집힙니다. 모서리가 움직이는 동안 물결은 같은 경계 안에서 퍼집니다. onLongClick에 동작을 연결했다면 C#의 Material3ListItemOptions.LongClickLabel이나 YAML의 options.longClickLabel로 접근성 도구에 표시할 이름을 지정할 수 있습니다. Linux AT-SPI는 행에 long-click 동작을 추가합니다. Windows UI Automation은 행 아래에 이름이 붙은 실행 항목을 제공합니다. 행의 기본 클릭, 선택, 체크 전환은 각각 기존 방식대로 동작합니다. shapes로 기본, 선택, 누름, 포커스, 마우스를 올린 상태, 드래그 상태에 쓸 둥근 모서리·잘린 모서리·다각형을 각각 지정할 수 있습니다. 여러 상태가 겹치면 누름, 드래그, 선택, 포커스, 마우스를 올린 상태 순으로 모양을 적용합니다. colors는 기본·선택·비활성·드래그 상태에서 배경과 다섯 콘텐츠 영역의 색을 바꿉니다. `Elevation`으로 기본 및 드래그 상태의 그림자 높이를 정합니다. 목록 행의 최소 높이는 56·72·88 DIP입니다. 보조 문구가 여러 줄로 감기거나 위쪽 문구와 보조 문구가 함께 있으면 88 DIP를 적용합니다. 대화형 행과 구획형 행은 기본 여백에서 높이가 80 DIP 미만이면 내용을 가운데에 놓고, 그 이상이면 위쪽에 맞춥니다. `VerticalAlignment`에 Top, Center, Bottom을 지정해 정렬을 바꿀 수 있습니다. precisionPointerSizing을 켜면 위아래에 12 DIP 여백을 둡니다. 기본형 행은 한두 줄일 때 가운데에, 세 줄일 때 위쪽에 맞춥니다. 실제 Android 기기의 글자 배치와 그림자 픽셀은 직접 비교가 남아 있습니다. [AndroidX Material 3 1.5.0 소스](https://dl.google.com/dl/android/maven2/androidx/compose/material3/material3-android/1.5.0/material3-android-1.5.0-sources.jar) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

`ListItem`과 `SegmentedListItem`의 제목(`headlineContent`), 위쪽 문구(`overlineContent`), 보조 문구(`supportingContent`) 자리에 위젯을 넣을 수 있습니다. 앞쪽(`leading`)과 뒤쪽(`trailing`)에도 위젯을 배치할 수 있습니다. 스타일을 지정하지 않은 글자는 각 자리의 글꼴 스타일과 색을 따릅니다. 조작할 수 있는 행은 `accessibleName`으로 접근성 도구에서 읽을 이름을 지정합니다. 행 안에 넣은 버튼은 별도로 동작합니다. C#과 YAML에서 같은 이름을 씁니다.

선택된 목록 행을 비활성화하면 선택값을 유지하면서 비활성 색상을 적용합니다. 행을 끌 때는 선택 여부와 관계없이 TertiaryContainer 배경색과 대응하는 내용색을 씁니다. 밝은·어두운 테마에서 배경과 다섯 콘텐츠 영역의 색을 AndroidX Material 3 1.5.0과 대조했습니다. Win32 터치 입력으로 크기가 다른 버튼 사이를 누르면 가까운 버튼이, 버튼을 직접 누르면 해당 버튼이 동작하고, 구분형 목록의 체크 항목을 누르면 값이 반전되는 것을 확인했습니다.

보조 콘텐츠의 첫 줄과 마지막 줄 기준선이 다르면 여러 줄로 배치합니다. 그림만 넣으면 두 줄 행의 최소 높이인 72 DIP를 적용하고, 줄 간격이 좁은 두 줄 텍스트에는 세 줄 행의 최소 높이인 88 DIP를 적용합니다. 상위 레이아웃에 공간이 있으면 조작할 수 있는 행은 최소 48 DIP의 입력 영역을 확보합니다. 옵션을 생략한 표시 전용 `SegmentedListItem`은 기본 옵션을 명시했을 때와 같은 Surface 색과 바깥 모서리를 사용합니다.

표시 전용 기본형 `ListItem`은 색조와 그림자 높이를 따로 지정할 수 있습니다. C#에서는 `TonalElevation`과 `ShadowElevation`을, YAML에서는 `options.tonalElevation`과 `options.shadowElevation`을 사용합니다. 두 옵션을 지정해도 기본형 배치를 유지합니다. `Row`, `Column`, `Wrap`, `Stack`에서 들린 행은 이웃 행 위에 그려집니다. `Stack`에서 행이 겹치면 앞에 보이는 행이 포인터 입력을 받습니다. 키보드 탐색과 접근성 순서는 배치 순서를 따릅니다.

대화형 행과 구획형 행은 앞뒤 슬롯의 바깥 여백과 슬롯 옆 12 DIP 간격을 기본 최소 크기 계산에 반영합니다. 컨트롤을 그릴 공간은 확보하며, 기본값과 다른 조작 크기를 지정하면 그 값을 적용합니다. C#과 YAML에서 같은 규칙을 적용합니다.

터치할 때는 슬롯 안에서 작은 버튼의 48 DIP 입력 영역까지 닿을 수 있습니다. 마우스 입력과 접근성 도구는 실제 배치 영역을 따릅니다. 보조 위젯에 첫 줄이나 마지막 줄 기준선 중 하나만 있으면 두 값이 다른 경우로 보고 세 줄 행의 최소 높이를 적용합니다.

슬롯에 아이콘 버튼이나 선택 컨트롤을 가로 또는 세로로 배치하면, 실제 영역을 터치한 컨트롤이 우선합니다. 컨트롤 사이를 터치하면 터치 영역이 닿는 컨트롤 가운데 실제 영역이 가장 가까운 곳으로 입력을 보냅니다. 손가락을 뗄 때까지 처음 선택한 컨트롤이 입력을 받습니다.

`Surface`, `ListItem`, `SegmentedListItem`, 드롭다운 메뉴의 그림자는 화면 위쪽의 광원을 기준으로 그립니다. Windows에서는 창이 있는 모니터를, X11에서는 디스플레이 좌표를 사용합니다. 표면 높이에 따라 광원 그림자의 크기와 위치가 달라집니다. 둥근 모서리와 잘린 모서리는 GPU에서 계산하며, 다각형과 별도 팝업 창에는 같은 투영을 물리 픽셀 단위로 적용합니다. 그림자 바깥쪽은 Android의 반그림자 감쇠를 따릅니다. 흰 배경에서 둥근 모서리와 잘린 모서리의 표면을 1~24 dp의 다섯 높이로 그린 뒤, Android 16에서 실행한 Compose Material 3 1.5.0의 화면과 가장자리 중심선 1,600곳을 비교했습니다. 평균 밝기 차이는 0.312단계였습니다. 다른 윤곽은 추가 대조가 필요합니다. [Android 16 조명 기본값](https://android.googlesource.com/platform/frameworks/base/+/99b01a65cc4c104933788b3143285ab6bae65827/core/res/res/values/dimens.xml#856) · [Skia 투영 공식](https://android.googlesource.com/platform/external/skia/+/bcb0f77c44783b1800ba37641ba7ecab04f05e07/src/core/SkDrawShadowInfo.h#59)

## 테마와 표면

C#의 `Material.MaterialTheme` 또는 YAML의 `MaterialTheme`와 `options`로 하위 영역에 Material 테마를 적용합니다. 색상표, 모서리 모양, 글자 크기와 줄 높이, 모션 설정을 생략하면 바깥 Material 테마의 값을 물려받습니다. `MaterialExpressiveTheme`에 처음 진입하면 Expressive 기본값을 적용합니다. 그 안에 중첩한 일반 테마와 Expressive 테마는 설정을 이어받으므로 필요한 값만 바꿀 수 있습니다. 스타일을 따로 지정하지 않은 글에는 현재 테마의 BodyLarge를 적용합니다. `typography`에서 바꿀 텍스트 역할과 서식을 지정하고, `motionPreset`으로 색상표와 별개로 모션을 고릅니다. 입력란, 칩, 카드, 플로팅 동작 버튼, Expressive 버튼, 알림 대화상자와 시트에 테마 모양이 적용됩니다. 위젯 옵션으로 모양을 따로 지정할 수도 있습니다. [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

YAML에서 `MaterialExpressiveTheme.themeOptions`에 `MaterialTheme.options`와 같은 색상표, 모서리, 글자 스타일, 모션 설정을 지정할 수 있습니다. 스낵바는 ExtraSmall을, 날짜·시간 선택 대화 상자와 강조형 시간 선택 대화 상자는 ExtraLarge를 따릅니다. 모달 탐색 서랍은 읽기 방향 기준 끝쪽 두 모서리에만 Large를 적용합니다. 위젯에 모양을 직접 지정하면 그 설정이 우선합니다. [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

`TimePicker`와 `TimeInput`의 시·분 입력란은 기본형에서 Small, 강조형(Vibrant)에서 Large를 따릅니다. `shapes.timeField`로 모서리를 직접 지정할 수 있습니다. `VerticalDragHandle`은 누르거나 드래그할 때 Medium을 따르며 각 상태에 반지름, 모서리 또는 다각형을 지정하면 해당 모양을 사용합니다. 평소에는 양 끝이 완전히 둥근 모양을 사용합니다. [AndroidX 시간 선택기 기본값](https://developer.android.com/reference/kotlin/androidx/compose/material3/TimePickerDefaults) · [AndroidX 드래그 손잡이 기본값](https://developer.android.com/reference/kotlin/androidx/compose/material3/VerticalDragHandleDefaults)

`ModalWideNavigationRail`을 펼치면 테마의 Large 모양을 적용합니다. 기본 반지름은 16 DIP이며, 접힌 레일은 기본적으로 직사각형입니다. 위젯을 직접 넘기는 오버로드에서는 `options.modalCorners`로 펼친 레일의 모서리를 지정할 수 있습니다. [AndroidX WideNavigationRailDefaults](https://developer.android.com/reference/kotlin/androidx/compose/material3/WideNavigationRailDefaults)

C#에서는 두 테마의 옵션에 `PrecisionPointerSizing = true`를 지정합니다. YAML에서는 `MaterialTheme.options` 또는 `MaterialExpressiveTheme.themeOptions`에 `precisionPointerSizing: true`를 적습니다. 안쪽 테마는 바깥 테마의 설정을 따르며 `false`를 지정하면 기본 크기로 돌아갑니다. 작은 일반 버튼과 분할 선택 버튼은 보이는 높이가 36 DIP부터 시작하며 조작 영역은 최소 48 DIP를 확보합니다. 작은 토글 버튼은 40 DIP 높이를 유지하고 내용 여백을 줄입니다. 조작 가능한 목록 행은 위아래에 12 DIP 여백을 둡니다. 메뉴는 아이콘과 글자 사이를 12 DIP 띄우고 끝쪽 보조 문구 뒤에 6 DIP를 더 둡니다. 스타일을 지정한 항목의 시작과 끝 여백은 각각 16 DIP와 10 DIP입니다. 알림 대화상자는 20 DIP 여백을 두고 제목의 글자 크기와 줄 높이에 각각 20 DIP와 26 DIP를 적용합니다. 장치에 따라 자동으로 바꾸려면 C#에서는 `PointerSizing = Material3PointerSizing.Automatic`, YAML에서는 같은 위치에 `pointerSizing: Automatic`을 지정합니다. 호스트가 마우스와 키보드를 모두 감지하면 정밀 포인터용 크기를 사용합니다. `Standard`나 `Precision`을 지정하면 크기를 고정할 수 있습니다. `DropdownMenuTrailingIcon`은 기본 모드에서 20 DIP, 정밀 포인터 모드에서 24 DIP로 표시됩니다. Windows에서는 Raw Input 장치를, X11에서는 XInput2 장치를 조회합니다. 장치가 하나라도 없거나 호스트가 장치 정보를 제공하지 않으면 기본 크기를 사용합니다. [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs)

두 테마에서 공통 글꼴과 위치·크기 변화, 색상·투명도 효과의 전환 시간을 지정할 수 있습니다. YAML에서는 `Dux.TypographyFonts` 입력을 `fonts: { ref: PreviewFont }`로 참조합니다. `motion.spatial`과 `motion.effects`에 `durationSeconds`를 입력하고 필요하면 `easing`도 지정합니다. 일반 테마는 `MaterialTheme.options`, 강조형 테마는 `MaterialExpressiveTheme.themeOptions`에 설정합니다. [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

위젯의 라벨과 콘텐츠 슬롯은 현재 테마에서 각자 사용하는 글자 서식을 가져옵니다. 버튼·칩·메뉴의 라벨은 LabelLarge, 탐색 항목은 LabelMedium, 탭은 TitleSmall을 씁니다. 목록 행은 제목·본문·보조 라벨에 BodyLarge·BodyMedium·LabelSmall을 각각 적용합니다. 위젯을 다른 테마에서 다시 측정하면 새 서식에 맞춰 크기를 계산합니다. 메뉴의 기본 모서리는 테마의 ExtraSmall을 따르며, 메뉴에 모양을 직접 지정하면 그 값을 사용합니다. [AndroidX Material 3 테마 안내](https://developer.android.com/develop/ui/compose/designsystems/material3)

YAML의 `MaterialTheme.options.colors`와 `MaterialExpressiveTheme.themeOptions.colors`에서 Material 색상 역할 48개를 지정할 수 있습니다. C# 사용자 위젯에서는 `UiControlContext.Theme`을 `Material3Theme.Colors`, `Material3Theme.ShapeScheme`, `Material3Typography.GetStyle`, `Material3Theme.MotionScheme`에 전달해 현재 테마의 값을 읽습니다. `ShapeScheme`은 모서리 역할 8개를 반환합니다. 중첩 테마에서 생략한 모서리와 글자 역할은 바깥 테마의 값을 이어받습니다. 같은 글자 역할의 크기만 바꾸면 바깥 테마의 줄 높이는 그대로 적용됩니다.

C#에서는 두 Material 테마의 옵션에 `SpringScheme`을 지정합니다. YAML에서는 `MaterialTheme`의 `options.springScheme` 또는 `MaterialExpressiveTheme`의 `springScheme`을 사용합니다. 기본 테마와 강조형 테마는 Android Material 3 1.5.0의 위치·크기 변화와 시각 효과에 각각 기본·빠름·느림 스프링을 적용합니다. 필요한 역할만 지정하면 나머지는 바깥 테마에서 값을 가져옵니다. C#의 `new Material3MotionScheme(FastSpatial: new(.75, 300))`과 YAML의 `springScheme: { fastSpatial: { dampingRatio: 0.75, stiffness: 300 } }`은 스위치 손잡이의 움직임과 툴팁의 크기 변화를 조절합니다. 전체 화면 검색은 열릴 때 SlowSpatial, 닫힐 때 DefaultSpatial을 사용합니다. 위젯에 전환 시간을 직접 지정한 경우 그 설정이 우선하며, 운영체제의 동작 줄이기 설정도 그대로 적용됩니다. [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

아이콘 버튼은 크기에 따라 테마에서 사각형과 누른 상태의 모서리 값을 가져옵니다. 비대칭 모서리는 오른쪽에서 왼쪽으로 읽는 레이아웃에 맞춰 뒤집으며, 위젯에 윤곽을 직접 지정하면 그 값이 우선합니다. 아이콘 버튼·토글과 분할 버튼 양쪽은 현재 테마의 `DefaultEffects` 스프링을 사용합니다. Material 입력란과 검색 필드에 더해 Material 테마 안의 일반 입력란도 테마의 기본색을 불투명도 40%로 적용해 선택 영역을 그립니다. [AndroidX Material 3 1.5.0 소스](https://dl.google.com/dl/android/maven2/androidx/compose/material3/material3-android/1.5.0/material3-android-1.5.0-sources.jar)

`ShortNavigationBar`와 `WideNavigationRail`은 선택 표시의 너비와 투명도에 현재 테마의 `DefaultSpatial` 스프링을 함께 사용합니다. `NavigationBar`와 `NavigationRail`은 너비에 `FastSpatial`, 투명도에 `DefaultEffects`를 사용합니다. 항목 위젯을 직접 만드는 경우와 항목 목록을 전달하는 경우 모두 같은 규칙이 적용됩니다. [AndroidX Material 3 1.5.0 소스](https://dl.google.com/dl/android/maven2/androidx/compose/material3/material3-android/1.5.0/material3-android-1.5.0-sources.jar)

입력을 받는 목록 행은 평소에 ExtraSmall, 포인터를 올렸을 때 Medium, 누르거나 끌거나 선택하거나 포커스를 받았을 때 Large 모양을 씁니다. 여러 행을 묶은 목록은 바깥쪽 모서리 크기를 Large에서 가져오고, 기본 윤곽의 종류와 안쪽 모서리는 ExtraSmall을 따릅니다. 메뉴의 단독·가운데 항목은 평소에 ExtraSmall, 선택 시 Medium을 씁니다. 단독 메뉴 그룹은 Large를 쓰고, 가운데 그룹과 포인터가 떠난 그룹은 Small을 씁니다. 평소에는 첫 항목과 마지막 항목, 첫 그룹과 마지막 그룹에 AndroidX Material 3 1.5.0의 고정 모서리 크기를 적용합니다. 모양을 직접 지정한 경우에는 그 값이 우선합니다. [AndroidX ListItemDefaults](https://developer.android.com/reference/kotlin/androidx/compose/material3/ListItemDefaults) · [AndroidX MenuDefaults](https://developer.android.com/reference/kotlin/androidx/compose/material3/MenuDefaults)

C#의 `Material3SurfaceOptions.CutCorners`나 YAML의 `options.cutCorners`를 `true`로 설정하면 Surface의 모서리를 직선으로 잘라 냅니다. 면과 테두리, 그림자, 파문, 포인터 입력 영역에 같은 윤곽을 적용합니다. 도킹 검색은 별도 윤곽을 지정하지 않으면 테마의 ExtraLarge 모서리를 사용합니다. 간격이 있는 도킹 검색에서는 입력란을 감싸는 부분에 이 모서리를 적용합니다. 입력란 자체는 기본으로 양 끝이 둥글고, 분리된 결과 패널의 기본 모서리 반경은 12 DIP입니다. [AndroidX SearchBarDefaults](https://developer.android.com/reference/kotlin/androidx/compose/material3/SearchBarDefaults)

| 구성요소와 Android 소스 | Duxel 동작 | 남은 Android 동작 |
| --- | --- | --- |
| `Surface` · `Surface.kt` | 기본·클릭·선택·토글 변형에서 직사각형, 둥근 모서리, 잘린 모서리, 다각형 윤곽을 사용할 수 있습니다. 모서리 크기는 고정 길이 또는 짧은 변에 대한 백분율로 정하며 기본적으로 읽기 방향을 따릅니다. 닫힌 베지어 윤곽은 홀짝 규칙으로 채웁니다. 면·테두리·콘텐츠·포인터 입력·그림자에 같은 경계를 적용합니다. 키보드와 접근성 도구로 조작할 수 있고, 내부 버튼은 자체 동작을 처리합니다. 마우스 올림·누름·포커스 상태는 관찰하거나 공유할 수 있습니다. C#과 YAML에서 같은 옵션을 씁니다. Android 16의 둥근 표면과 모서리를 자른 표면을 기준으로 윤곽과 입력, 눌림 효과를 확인했습니다. | — |
| `Label` · `Label.kt` | Material 툴팁과 같은 규칙으로 라벨을 배치합니다. 화면 가장자리에 공간이 부족하면 반대쪽에 표시합니다. 항상 표시하거나 포인터 입력에 따라 표시할 수 있고, 콘텐츠에서 접근성 이름을 읽습니다. `UiInteractionSource`는 호버·누름·드래그를 따로 추적하며, 입력이 이어지는 동안 라벨을 계속 표시합니다. Windows와 X11에서는 부모 창 밖에도 표시합니다. | 화면 합성기가 없는 X11은 완전히 투명한 영역을 창 모양에서 제외합니다. |
| `ProvideTextStyle`과 `Text` · `Text.kt` | 상위 글자 서식, 겹치는 서식 범위, 상태별 링크 서식을 적용합니다. `Material.TextWithLayout`의 `layout`에 `softWrap`, `minLines`, `maxLines`, `overflow`, `alignment`, `rightToLeft`를 지정합니다. `Justify`는 자동으로 줄바꿈한 줄의 양쪽을 맞추고 마지막 줄은 본래 너비로 표시합니다. `Visible`은 텍스트 상자를 넘어 글자를 표시하되 상위 요소가 정한 잘림 영역을 따릅니다. Android와 같이 여러 줄에서 시작·가운데 말줄임을 지정하면 넘친 글자를 잘라냅니다. 자동 줄바꿈을 끄고 말줄임을 지정하면 한 줄만 표시합니다. 접근성 이름에는 원문을 유지하며 화면에 보이는 링크 부분에서 클릭이 동작합니다. `autoSize`는 잘림이나 말줄임 없이 들어가는 가장 큰 설정값을 고르고, 모두 넘치면 최소 글자 크기를 적용합니다. C#의 `AutoSizePolicy`에서는 원문, 가용 너비·높이와 줄 수 제한을 읽고 잘림을 적용하기 전에 후보 크기로 문단을 조판해 볼 수 있습니다. YAML의 `fontSizeCandidates`와 C#의 `FontSizeCandidates`는 목록에서 들어가는 가장 큰 크기를 고르며, 전부 넘치면 가장 작은 크기를 사용합니다. `lineHeightStyle`로 줄 안의 세로 정렬, 첫 줄 위와 마지막 줄 아래의 여백 제거, 고정·최소·밀착 모드를 지정합니다. `indent`로 첫 줄과 이어지는 줄의 들여쓰기를 각각 지정합니다. 단위는 글자 배율을 적용한 논리 단위 또는 em입니다. `breakStrategy`로 기본 줄바꿈, 본문에 맞춘 줄바꿈, 줄 길이를 고르게 맞추는 줄바꿈을 선택합니다. 각 글꼴 엔진이 허용하는 위치에서 줄을 나누고 원문에 들어 있는 소프트 하이픈은 기존 방식으로 처리합니다. `lineBreak`로 언어별 규칙, `Simple`·`Heading`·`Paragraph` 프리셋, 엄격도와 구 단위 줄바꿈을 지정합니다. 소프트 하이픈이 있어도 언어별 줄바꿈 규칙을 함께 적용합니다. 아랍어는 줄을 나눈 뒤에도 양쪽 글자의 연결 형태를 유지합니다. 아르메니아 문자와 캐나다 원주민 음절 문자에는 해당 문자권의 하이픈을 쓰고, 칸나다어·말라얄람어·타밀어·텔루구어는 표시 없이 줄을 나눕니다. 카탈루냐어에서는 가운데점을 하이픈으로 바꿀 수 있습니다. 폴란드어와 슬로베니아어에서는 다음 줄에 하이픈을 다시 표시할 수 있고, 포르투갈어 사전은 합성어의 기존 하이픈 앞에서 줄을 나누도록 지정합니다. 양방향 텍스트에서 명시한 방향 제어 범위는 줄바꿈 뒤에도 적용됩니다. 원문과 캐럿, 선택 및 링크 범위는 유지합니다. `hyphens: Auto`는 고정한 Android 16 설정의 패턴 파일 52개와 로캘 별칭 26개를 사용합니다. 원본 사전의 대소문자 대응과 로캘별 접두·접미 최소 길이를 적용합니다. `hyphenationLocale`을 지정하거나 현재 문화권 설정을 사용합니다. 하이픈은 줄의 너비에 반영하지만 원문·접근성 이름·링크 범위는 유지합니다. | 숫자나 구두점처럼 주변 문자에 따라 방향이 달라지는 양방향 텍스트의 추가 대조와 나머지 문단 서식 옵션. |
| `MaterialTheme`과 `MaterialExpressiveTheme` · `MaterialTheme.kt` | C#과 YAML에서 색상 역할 48개, 글자 역할 30개, 모서리 역할 8개, 스프링 역할 6개를 설정할 수 있습니다. 중첩 테마는 바깥 테마의 값을 이어받아 필요한 값만 바꿉니다. 첫 강조형 테마는 강조형 팔레트와 모션을 적용합니다. Duxel에서는 바깥 테마에 맞춰 밝은·어두운 강조형 팔레트를 고를 수도 있습니다. 기본 글자 스타일은 BodyLarge입니다. Windows와 WSLg에서 역할별 값, 중첩 설정, 두 글자 프리셋을 Android Material 3 1.5.0과 대조했습니다. 위젯 검사로 역할이 크기와 윤곽, 모션 종료 시점에 반영되는 것도 확인했습니다. | — |
| `SplitButtonLayout` · `SplitButton.kt` | 다섯 크기와 채움형·톤 채움형·외곽선형·돌출형을 지원합니다. 두 버튼에 동작을 따로 연결하거나 끝쪽 버튼의 켜기·끄기를 바인딩할 수 있습니다. 끝쪽 너비를 먼저 확보하고, 좁아진 버튼의 글자는 읽기 방향에 따른 안쪽 여백 안에 표시합니다. C#과 YAML에서 각 버튼의 윤곽, 입력 상태, 그림자 높이를 따로 지정할 수 있습니다. 물결과 그림자는 현재 윤곽을 따릅니다. | Android의 `RippleDrawable` 무늬, 그림자와 스프링 종료 시점의 일치. |

[갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

## 텍스트 배치와 라벨

C#에서는 `Material3TextLayoutOptions.TextDirection`으로, YAML에서는 `layout.textDirection`으로 문단의 방향을 지정합니다. `Ltr`와 `Rtl`은 방향을 고정합니다. `Content`, `ContentOrLtr`, `ContentOrRtl`은 문단마다 방향 격리 구간을 건너뛰고, 방향이 뚜렷한 첫 문자를 찾습니다. 숫자나 문장 부호만 있는 문단은 각각 상위 레이아웃의 방향, 왼쪽에서 오른쪽, 오른쪽에서 왼쪽 순으로 기본값을 적용합니다. 자동으로 줄을 나눠도 문단 방향이 이어지며, `Start`와 `End` 정렬도 그 방향을 따릅니다. `TextDirection`을 지정하지 않으면 기존 `RightToLeft` 옵션이나 상위 레이아웃의 방향을 사용합니다. [AndroidX TextDirection](https://developer.android.com/reference/kotlin/androidx/compose/ui/text/style/TextDirection)

문단 단위 줄바꿈이나 균형 줄바꿈을 쓰면, 하이픈을 넣거나 바꿀 때도 괄호와 숫자, 문장 부호의 방향을 문단 전체를 기준으로 정합니다. 양쪽 맞춤을 적용하면 Android와 같이 단어 사이의 공백을 늘리고, 문단의 마지막 줄은 원래 너비로 표시합니다. 커서와 링크, 선택 범위는 원문 위치를 사용합니다. [유니코드 양방향 알고리즘](https://www.unicode.org/reports/tr9/)

원문에 유니코드 줄 구분자(`U+2028`)를 넣으면 문단과 여러 줄 입력란에서 같은 문단 안에 새 줄을 시작합니다. 앞뒤 줄은 읽기 방향을 공유하며 괄호, 문장 부호, 숫자를 배치할 때도 문단 전체의 문맥을 사용합니다. 입력란의 배치 결과에서 앞줄의 끝은 구분자 위치이고, 다음 줄의 시작은 구분자 바로 뒤입니다. 문자열이 구분자로 끝나면 마지막 빈 줄에도 커서를 놓을 수 있습니다. Android 16의 Material 3 1.5.0에서 `Simple`을 지정해 같은 문자열을 확인했을 때는 `Text`, `TextField`, `OutlinedTextField` 모두 구분자 앞뒤의 글자를 같은 줄에 표시했습니다. 문단 구분자(`U+2029`)나 정보 구분자(`U+001C`–`U+001E`)를 넣으면 새 문단을 시작하고 바로 앞 문단의 양방향 텍스트 격리는 끝납니다. 선택 범위와 줄 배치 결과는 원문의 UTF-16 위치를 유지합니다. [유니코드 줄바꿈 알고리즘](https://www.unicode.org/reports/tr14/#BK) · [유니코드 양방향 알고리즘](https://www.unicode.org/reports/tr9/#P1)

Windows에서는 양방향 텍스트의 격리 구간을 DirectWrite에 맞게 변환할 때 시스템 ICU로 변환 전후를 비교합니다. 구간 안팎의 양방향 수준이 같을 때만 변환한 텍스트를 배치에 사용합니다. 커서, 선택 범위, 접근성에는 원문과 원문 위치를 사용합니다. [Windows 시스템 ICU](https://learn.microsoft.com/en-us/windows/win32/intl/international-components-for-unicode--icu-)

Material과 Fluent 텍스트는 `ProvideTextStyle`에서 `TextAlign`, `TextDirection`, `TextIndent`, `LineHeightStyle`, `IncludeFontPadding`을 물려받습니다. YAML에서는 `style` 아래에 `textIndent: { first: 24, rest: 8 }`처럼 적습니다. 중첩된 스타일에서는 필요한 값만 바꿀 수 있고, `TextWithLayout`은 `layout`에서 생략한 값을 물려받습니다. 물려받은 들여쓰기를 없애려면 0을, 글꼴 여백을 없애려면 `includeFontPadding: false`를 지정합니다. `ContentOrLtr`에서는 히브리어 문단이 오른쪽에서, 영어 문단이 왼쪽에서 시작합니다. [Compose 문단 서식](https://developer.android.com/develop/ui/compose/text/style-paragraph) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

`TextWithLayout`의 C# `ParagraphRanges` 또는 YAML `layout.paragraphRanges`로 문자열 안의 구간을 별도 문단으로 표시할 수 있습니다. 원문에 줄바꿈을 삽입하지 않으며 범위는 유니코드 텍스트 요소의 경계에 해당하는 UTF-16 위치로 지정합니다. 끝 위치는 범위에 포함되지 않습니다. 범위를 나란히 두거나, 같은 범위를 겹쳐 쓰거나, 다른 범위 안에 넣을 수 있습니다. Duxel은 각 범위에서 비워 둔 속성에 텍스트의 기본 서식을 적용한 뒤 겹치는 범위의 서식을 합칩니다. 예를 들어 기본 줄 높이가 24이고 바깥 범위의 줄 높이가 32라면, 정렬만 지정한 안쪽 범위의 줄 높이는 24입니다. 기본 서식에도 값이 없으면 바깥 범위의 값을 사용할 수 있습니다. 링크와 레이아웃 콜백은 원문의 위치를 사용합니다. [Compose 문단 서식](https://developer.android.com/develop/ui/compose/text/style-paragraph) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

문단 범위의 서식에서 `LineBreak`, `Hyphens`, `HyphenationLocale`을 지정하면 해당 범위의 줄바꿈 규칙, 자동 하이픈 사용 여부, 사전 언어를 바꿀 수 있습니다. YAML에서는 각각 `lineBreak`, `hyphens`, `hyphenationLocale`을 사용합니다. `lineBreak`에는 텍스트의 기본 레이아웃과 같은 프리셋과 옵션을 쓸 수 있습니다. `hyphens: None`으로 사전 기반 하이픈을 끄더라도 원문에 이미 있는 소프트 하이픈은 줄바꿈에 사용할 수 있습니다. 자동으로 표시한 하이픈은 원문과 링크의 위치를 바꾸지 않습니다. [Compose ParagraphStyle](https://developer.android.com/reference/kotlin/androidx/compose/ui/text/ParagraphStyle)

C#의 `UiTextDefaults.Background` 또는 YAML의 `style.background`로 글자 배경색을 지정합니다. 문단 전체에 적용하려면 `ProvideTextStyle`에, 일부 글자에 적용하려면 `ranges`에 지정합니다. 범위가 겹치면 나중에 지정한 배경색이 적용됩니다. YAML에서 `'#00000000'`을 지정하거나 C#에서 투명한 `UiColor`를 지정하면 상위 서식에서 물려받은 배경색을 지울 수 있습니다. 배경은 해당 글자가 차지하는 가로 구간을 줄 높이만큼 채웁니다. 읽기 방향이 섞여 같은 범위가 화면에서 나뉘면 각 구간을 따로 채웁니다. [Compose SpanStyle](https://developer.android.com/reference/kotlin/androidx/compose/ui/text/SpanStyle)

C#의 `UiTextDefaults.FontFeatureSettings` 또는 YAML의 `style.fontFeatureSettings`로 운영체제의 글자 배치 엔진에 OpenType 기능을 전달합니다. 예를 들어 `'"liga" off'`를 지정하면 기본 합자가 풀립니다. Material 글자 서식, `ProvideTextStyle`, 일부 글자의 서식에 각각 지정할 수 있습니다. `normal`을 지정한 범위는 글꼴의 기본 설정으로 돌아갑니다. 사용할 수 있는 기능은 글꼴에 따라 다릅니다. [Compose SpanStyle](https://developer.android.com/reference/kotlin/androidx/compose/ui/text/SpanStyle) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

C#의 `FontStyle`과 `FontSynthesis`, YAML의 `fontStyle`과 `fontSynthesis`로 기본 서체와 기울임꼴을 선택하고, 요청한 글꼴이 없을 때 합성할지 정합니다. 글꼴에 기울임꼴 파일이 있으면 `UiTypographyFonts.Italic`, `SemiboldItalic`, `BoldItalic`과 대응하는 보조 슬롯에 지정합니다. 요청한 스타일과 일치하는 글꼴을 먼저 찾고, 그중 굵기가 가장 가까운 것을 선택합니다. 합성 옵션은 `None`, `Style`, `Weight`, `All`입니다. 굵기 합성은 더 굵게 만들 때, 기울기 합성은 기본 서체를 기울일 때 적용합니다. 입력란에서도 편집기 글자 서식에 같은 옵션을 사용할 수 있습니다. Linux에서 굵기 합성을 사용하려면 HarfBuzz 7 이상이 필요합니다. [Compose FontSynthesis](https://developer.android.com/reference/kotlin/androidx/compose/ui/text/font/FontSynthesis) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

`UiTextDefaults.TextGeometricTransform`으로 문단의 가로 배율과 기울기를 조정할 수 있습니다. `ScaleX`가 양수이면 글자 너비와 줄바꿈이 달라집니다. 음수이면 글자가 좌우로 뒤집히고 글자를 배치하는 방향도 바뀝니다. 0이면 글자의 가로 너비가 사라지고 커서 위치가 한곳에 모입니다. `SkewX`는 글자의 기준선을 중심으로 모양을 기울입니다. 한 줄·여러 줄 입력란과 보안 입력란에서는 `Material3TextFieldTextStyle`의 같은 속성을 사용합니다. YAML에서는 `options.textStyle` 아래에 `textGeometricTransform: { scaleX: 1.35, skewX: -0.25 }`를 적습니다. 커서와 선택 영역, IME 조합 문자열도 바뀐 글자 위치를 따릅니다. [Compose TextGeometricTransform](https://developer.android.com/reference/kotlin/androidx/compose/ui/text/style/TextGeometricTransform)

움직이는 글자에는 `UiTextDefaults.TextMotion`이나 `Material3TextFieldTextStyle.TextMotion`을 `UiTextMotion.Animated`로 지정합니다. YAML에서는 글자 스타일에 `textMotion: Animated`를 적습니다. Duxel은 글리프의 윤곽선을 사용하고 소수점 단위의 글자 크기와 위치를 유지합니다. 하위 스타일에서 `UiTextMotion.Static`을 지정하면 일반 표시 방식으로 돌아갑니다. `TextWithLayout`에서는 `ParagraphRanges`의 각 범위에도 `TextMotion`을 지정할 수 있습니다. 각 문단과 그 문단의 말줄임표는 해당 범위에 설정한 방식으로 배치하고 그립니다. [Compose TextMotion](https://developer.android.com/reference/kotlin/androidx/compose/ui/text/style/TextMotion)

끝 말줄임을 쓰면 마지막 줄에 남은 공간을 활용해 평소 줄바꿈 위치 뒤의 글자도 표시합니다. 문단 범위를 따로 지정하지 않아도 같은 규칙을 적용하며, 원문에 줄바꿈이 있으면 그 뒤의 글자는 숨깁니다. 글꼴 엔진이 글자마다 계산하는 너비에 따라 표시하는 글자 수가 달라질 수 있습니다. [Android StaticLayout](https://android.googlesource.com/platform/frameworks/base/+/master/core/java/android/text/StaticLayout.java)

문단의 배치 결과를 읽으려면 `Material3TextLayoutOptions.LayoutState`에 `UiParagraphLayoutState`를 하나씩 지정합니다. YAML에서는 `type: ParagraphLayoutState`로 상태를 선언한 뒤 `layout.layoutState`에서 참조합니다. 배치가 바뀌면 `Result`가 먼저 갱신되고 C#의 `OnTextLayout` 콜백이나 YAML의 `layout.onTextLayout`에 지정한 동작이 실행됩니다. 결과에는 배정된 크기, 화면에 표시되는 줄과 기준선, 넘침 여부, 원문의 UTF-16 오프셋이 담깁니다. 말줄임표가 있는 줄은 `VisiblePrefixEnd`와 `VisibleSuffixStart`로 원문 중 화면에 남은 부분을 확인할 수 있습니다. 크기와 위치는 문단 안의 논리 단위로 표시합니다. [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel) · [Compose TextLayoutResult](https://developer.android.com/reference/kotlin/androidx/compose/ui/text/TextLayoutResult)

`Material.ProvideTextStyle`에 `Material3TextParagraphStyle`을 넘기면 안에 있는 텍스트와 여러 줄 입력란이 같은 문단 설정을 사용합니다. YAML에서는 `ProvideTextStyle`에 `paragraphStyle: { lineBreak: { preset: Paragraph, locale: en-US } }`을 지정합니다. 안쪽에서 `hyphens: None`을 지정해도 바깥의 줄바꿈 방식은 유지됩니다. 개별 텍스트나 입력란에서도 줄바꿈 방식과 하이픈 사용 여부를 각각 바꿀 수 있습니다. [AndroidX Material 3 1.5.0 소스](https://dl.google.com/dl/android/maven2/androidx/compose/material3/material3-android/1.5.0/material3-android-1.5.0-sources.jar)

`UiTextDefaults.Shadow`로 글자 뒤에 그림자를 그립니다. YAML에서는 `style.shadow`에 색, `offset`, `blurRadius`를 지정합니다. `ProvideTextStyle`의 그림자를 하위 텍스트가 상속하며, 투명한 그림자색으로 상속을 해제할 수 있습니다. 입력란은 C#의 `TextStyle.Shadow` 또는 YAML의 `options.textStyle.shadow`를 사용합니다. 그림자는 글자 배치와 선택 영역에 영향을 주지 않습니다. 문단 영역 밖까지 그림자를 표시하려면 `overflow: Visible`을 쓰세요. 상위 영역의 잘림은 적용됩니다. [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

`UiTextDefaults.DrawStyle = UiTextDrawStyle.Stroke(1.5f, UiTextStrokeJoin.Round)`를 지정하면 글꼴의 윤곽을 따라 외곽선을 그립니다. YAML에서는 `style` 아래에 `drawStyle: { strokeWidth: 1.5, join: Round }`를 넣습니다. `strokeWidth`가 0이면 한 픽셀 두께로 그립니다. 모서리는 `Miter`, `Round`, `Bevel` 중에서 고를 수 있습니다. 상속받은 외곽선을 채움으로 바꾸려면 `UiTextDrawStyle.Fill` 또는 빈 `drawStyle`을 지정합니다. 입력란에서는 C#의 `TextStyle.DrawStyle`과 YAML의 `options.textStyle.drawStyle`을 사용합니다. 줄바꿈과 커서 위치는 그대로 유지됩니다. [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs)

선이 끊기는 곳의 끝 모양은 `Cap`에서 `Butt`, `Round`, `Square` 중 하나로 고릅니다. `PathEffect`로 모서리를 둥글게 다듬거나, 시작 위치를 지정해 점선을 그리거나, 윤곽을 따라 도형을 반복할 수 있습니다. YAML에서 둥근 끝의 점선은 `drawStyle: { strokeWidth: 1.5, cap: Round, pathEffect: { dashes: [4, 2], dashOffset: 1 } }`처럼 지정합니다. 효과를 여러 개 잇는 경우 적용할 순서대로 `sequence`에 넣습니다. 반복 도형의 꼭짓점은 0~1의 좌표로 표현하고, 실제 너비와 높이는 논리 단위로 지정합니다. `Translate`는 도형의 방향을 유지하고, `Rotate`는 윤곽을 따라 방향을 돌리며, `Morph`는 윤곽을 따라 모양을 휩니다. 글자 브러시는 점선과 반복 도형에도 적용됩니다. [AndroidX PathEffect](https://developer.android.com/reference/kotlin/androidx/compose/ui/graphics/PathEffect)

`Shadow`와 외곽선 `DrawStyle`을 함께 지정하면 그림자가 점선이나 반복 도형을 포함해 실제로 그린 윤곽을 따릅니다. `blurRadius`가 0이면 지정한 위치에 선명한 그림자를 그리고, 양수이면 채움 글자 그림자와 같은 방식으로 흐림 반경을 변환합니다. 경로 효과로 윤곽이 모두 사라지면 그림자도 생기지 않습니다. [Compose Shadow](https://developer.android.com/reference/kotlin/androidx/compose/ui/graphics/Shadow)

`UiTextDefaults.Brush` 또는 입력란의 `TextStyle.Brush`에 `UiTextBrush`를 지정하면 글자색을 단색이나 그라데이션으로 칠할 수 있습니다. 색 지점을 두 개 이상 지정하고 선형, 방사형, 회전형 중에서 고르세요. 색 지점을 같은 간격으로 놓거나 위치를 직접 지정할 수 있습니다. 같은 위치에 색을 두 개 넣으면 그 지점에서 색이 바로 바뀝니다. 브러시 좌표는 텍스트 배치를 기준으로 합니다. 선형은 기본으로 대각선을 따라 흐르고, 방사형과 회전형은 배치 가운데를 중심으로 그립니다. `opacity`로 투명도를 조정하고, 선형과 방사형의 범위 밖은 `tileMode`로 정합니다. 같은 브러시를 글자 채움과 외곽선에 사용할 수 있습니다. 상속을 해제하려면 `UiTextBrush.None` 또는 `brush: {}`를 지정합니다. YAML에서는 `style.brush` 또는 `options.textStyle.brush`를 사용합니다. [Compose 브러시 가이드](https://developer.android.com/develop/ui/compose/graphics/draw/brush) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

C#에서는 `UiTextBrush.FromShader(shader, opacity)`로 앱의 셰이더를 글자 채움이나 외곽선에 적용합니다. 창에서 글자 일부가 가려져도 셰이더는 원래 텍스트 배치의 크기와 좌표를 사용합니다. YAML의 `state`에 `Bands: { type: ShaderBrush }`를 선언하고, C#에서 `Create(inputBands: shader)`로 전달한 뒤 `brush: { shader: { ref: Bands } }`로 참조합니다. 뷰를 사용하는 동안 앱이 셰이더를 유지해야 합니다. 갤러리의 텍스트 페이지에서는 같은 셰이더를 글자 채움과 점선 외곽선에 적용한 모습을 볼 수 있습니다. [갤러리 YAML](../samples/Duxel.Gallery/YamlExamples/MaterialShaderText.duxel) · [셰이더 소스](../samples/Duxel.Gallery/Assets/Shaders/text_bands.comp) · [Compose ShaderBrush](https://developer.android.com/reference/kotlin/androidx/compose/ui/graphics/ShaderBrush)

입력란의 `TextStyle.Color` 또는 YAML의 `options.textStyle.color`는 바깥 텍스트 스타일에서 물려받은 브러시보다 우선합니다. 표시 범위에 색만 지정하면 해당 범위에만 그 색을 적용합니다. 글꼴 속성만 지정한 범위는 입력란에서 사용 중인 브러시를 유지합니다. 한 스타일에 브러시와 색을 함께 지정하면 브러시가 우선합니다. [Compose TextStyle](https://developer.android.com/reference/kotlin/androidx/compose/ui/text/TextStyle)

`Material.TextWithLayout`은 화면에 그릴 때 `ForegroundProvider`에서 글자색을 읽습니다. YAML에서는 `ArtworkTint`를 `color` 상태로 선언하고 `layout.foregroundProvider: { read: ArtworkTint }`로 연결합니다. 개별 텍스트 범위나 링크에 지정한 색이 우선합니다. 기본 글자색을 바꿔도 문단 배치는 그대로 유지됩니다. [AndroidX Text](https://developer.android.com/reference/kotlin/androidx/compose/material3/Text.composable) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

닫는 문자가 없는 방향 격리는 DirectWrite에서도 문단 끝까지 적용합니다. 원문과 커서 위치의 UTF-16 오프셋은 유지합니다.

C#에서 `FontFamily`에 글꼴 모음을 지정합니다. YAML의 `style.fontFamily`는 `Dux.TypographyFonts` 입력을 참조합니다. Material의 굵기 500은 `Medium` 글꼴을 사용하고, 없으면 기존 Semibold 글꼴을 사용합니다. 하위 텍스트에 글꼴 모음이 이어지며 범위나 입력란에서 바꿀 수 있습니다. [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

C#의 `UiTextDefaults.LocaleList`나 YAML의 `style.localeList`에 BCP 47 언어 태그를 쉼표로 구분해 지정합니다. 텍스트 전체나 일부 범위에 적용할 수 있습니다. 문자 체계마다 목록에서 호환되는 언어를 앞에서부터 찾고, 일치하는 언어가 없으면 첫 항목을 사용합니다. 글꼴이 해당 언어의 OpenType 글자 모양을 제공하면 그 모양으로 그립니다. 빈 값은 상속한 목록을 비우고 중립 언어로 배치합니다. [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel) · [Compose SpanStyle](https://developer.android.com/reference/kotlin/androidx/compose/ui/text/SpanStyle)

Material 입력란은 `options.textStyle`의 `fontFeatureSettings`와 `localeList`를 한 줄·여러 줄·보안 입력란의 편집 텍스트에 적용합니다. 줄바꿈, 선택 범위, 캐럿은 글꼴 엔진이 배치한 글자의 너비를 사용합니다. 보안 입력란은 화면에 보이는 가림 문자에 서식을 적용하고 원래 입력값은 보호합니다. Fluent 2 입력란도 `inputOptions.shaping`에서 같은 설정을 받을 수 있습니다.

C#의 입력란 글자 서식에서 `ParagraphStyle`을 지정하거나 YAML에서 `options.textStyle.paragraphStyle`을 사용하세요. `paragraphStyle: { alignment: Right, textDirection: Rtl, lineHeight: 36 }`처럼 정렬, 읽기 방향, 줄 높이를 지정할 수 있습니다. 여러 줄 입력란에서는 들여쓰기와 줄바꿈 방식도 지정할 수 있습니다. Fluent 2 `TextField`는 YAML의 `inputOptions.shaping.paragraphStyle`에서 같은 설정을 받습니다. 글자 표시, 클릭 위치, 선택 범위와 IME 조합 위치는 같은 글자 배치를 사용합니다. `DisplayParagraphStyling`으로 지정한 범위에서는 그 범위의 서식을 우선합니다.

오른쪽에서 왼쪽으로 읽는 입력란에서는 직접 넣은 줄바꿈 앞이나 텍스트 맨 끝에 공백이 있어도 보이는 글자의 정렬 위치가 달라지지 않습니다. 이 공백에는 커서를 놓거나 선택할 수 있습니다. 자동 줄바꿈에 걸린 공백은 원문에 남으며, 커서와 너비가 0인 선택 범위는 화면에 보이는 줄 끝에 놓입니다.

Material 입력란의 C# 글자 서식에서 `LineBreak`, `Hyphens`, `HyphenationLocale`을 지정하면 언어별 줄바꿈 규칙과 하이픈 사전을 적용합니다. YAML에서 `textStyle: { localeList: en-GB, lineBreak: { preset: Paragraph }, hyphens: Auto }`로 설정하면 `localeList`의 첫 언어를 사용합니다. `lineBreak.locale`과 `hyphenationLocale`로 줄바꿈 언어와 하이픈 사전을 각각 지정할 수도 있습니다. 여러 줄 입력란에서 줄을 나눌 때 붙인 하이픈은 화면에만 표시되고, 입력값·복사·접근성에 제공하는 문자열은 원문을 유지합니다.

한국어 제목을 구 단위로 줄바꿈하려면 C#에서 `LineBreak = new(Preset: Material3LineBreakPreset.Heading, Locale: "ko")`를 사용합니다. YAML에서는 `layout.lineBreak: { preset: Heading, locale: ko }`로 지정합니다. 프리셋의 엄격도(`strictness`), 구 단위 규칙(`wordBreak`), 줄바꿈 전략(`strategy`)은 각각 바꿀 수 있습니다. 언어를 지정하지 않으면 현재 문화권 설정을 사용합니다. 줄을 나눌 수 있는 위치는 운영체제에 설치된 ICU 데이터에 따라 달라질 수 있습니다. [Compose Text 1.12.0 소스](https://dl.google.com/dl/android/maven2/androidx/compose/ui/ui-text-android/1.12.0/ui-text-android-1.12.0-sources.jar)

`Label`의 방향, 간격, 꼬리표 표시 여부와 크기·색은 C#의 `Material3LabelOptions`나 YAML의 `options`에서 지정합니다. `Start`와 `End`는 읽기 방향을 따릅니다. `positionProvider`에 측정한 라벨 크기와 화면 영역을 받아 위치와 꼬리표 중심을 직접 계산할 수 있습니다. C#의 `PaintCaret`은 배치한 라벨과 꼬리표 좌표를 받아 원하는 모양을 그립니다. 라벨과 꼬리표를 눌러도 라벨 자체가 입력을 받지 않습니다. [라벨 소스](../src/Duxel.Material3/Label.cs)

Windows와 X11에서 라벨이 부모 창 밖으로 나가면 별도 창에 표시하고, 클릭은 그 아래에 있는 창에 전달합니다. Windows와 화면 합성기가 동작하는 X11은 픽셀마다 투명도를 유지합니다. X11에 화면 합성기가 없으면 완전히 투명한 영역은 창 모양에서 제외하고, 나머지 픽셀은 불투명하게 표시합니다. 부모 창 안에 들어오는 라벨은 같은 창에 그립니다.

라벨과 떨어진 곳에 일반 팝업이 열려도 라벨은 계속 보입니다. 상위 팝업 영역이 화면에 보이는 기준 위젯, 라벨 본문, 꼬리표 중 하나와 겹치면 라벨을 가립니다. 입력을 독점하는 팝업은 아래 레이어의 라벨을 가리고 팝업 안의 라벨은 표시합니다. 갤러리에서 **라벨과 겹치기**를 바꾼 뒤 **옵션 더 보기**를 눌러 두 동작을 비교할 수 있습니다. [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs)

`Material.Label`은 화면에 나타날 때마다 접근성 이름을 한 번 안내합니다. 키보드 초점은 기준 위젯에 머뭅니다. 직접 만든 라벨은 보이는 텍스트와 이름이 지정된 위젯을 그리는 순서대로 읽습니다. 이름을 직접 정하려면 `accessibleText`를 지정합니다. C#의 `DisableAnnouncement`나 YAML의 `options.disableAnnouncement`를 켜면 자동 안내만 끕니다. 슬라이더 손잡이의 숫자는 슬라이더 값으로 전달합니다. [Android 접근성 의미 정보](https://developer.android.com/develop/ui/compose/accessibility/semantics#alerts-and-pop-ups)

## 대화상자와 날짜, 시간

### 알림 대화상자

`AlertDialog`에는 확인 버튼, 취소 버튼, 아이콘, 화면에 보이는 제목과 본문을 위젯으로 전달합니다. `title`은 접근성 도구에서 읽는 대화상자 이름입니다. 아이콘이 있으면 제목을 가운데에 놓고, 아이콘이 없으면 읽기 방향의 시작에 맞춥니다. 본문이 길면 본문을 스크롤하고 아래 버튼은 그대로 볼 수 있습니다. 가로 공간이 부족하면 확인 버튼을 취소 버튼 위에 놓으며, 키보드 초점도 화면에 보이는 순서대로 이동합니다.

기본 안쪽 여백은 24 DIP입니다. 제목은 HeadlineSmall, 본문은 BodyMedium, 배경은 테마의 SurfaceContainerHigh를 사용합니다. `precisionPointerSizing`을 켜면 안쪽 여백이 20 DIP로 줄고 제목은 20 DIP 글자와 26 DIP 줄 높이를 사용합니다. `options`에서 배경과 각 영역의 색, 모서리나 다각형 윤곽, 색조 높이를 바꿀 수 있습니다. 기본 색조 높이는 0입니다. 창에 공간이 충분하면 내용에 따라 너비가 280~560 DIP 사이에서 정해지며, `properties.width`에서 직접 지정할 수도 있습니다.

`BasicAlertDialog`에는 직접 구성한 내용을 넣습니다. 배경, 여백 또는 둥근 모서리가 필요하면 내용에 `Material.Surface`를 사용하세요. 바깥 영역 클릭, Escape, 뒤로 가기로 닫을지는 `BasicAlertDialog`의 `properties`나 `AlertDialog`의 `options.properties`에서 설정합니다. `onDismissRequest`를 전달하면 호출자가 닫을지 결정합니다. 확인·취소 버튼에서도 열림 상태를 바꿀 수 있습니다. [AndroidX 1.5.0 소스](https://dl.google.com/dl/android/maven2/androidx/compose/material3/material3-android/1.5.0/material3-android-1.5.0-sources.jar) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

### 날짜 선택기의 상태와 텍스트 입력

`DatePicker`에는 `Material3DatePickerState`를, `DateRangePicker`에는 `Material3DateRangePickerState`를 전달합니다. `DisplayedMonth`는 날짜를 선택하지 않고 달력을 넘겨도 갱신됩니다. `DisplayMode`로 달력과 텍스트 입력을 전환합니다. 날짜 범위를 고를 때는 종료 날짜를 정하기 전에도 시작 날짜를 읽을 수 있습니다. 시작 날짜보다 앞선 날짜를 고르면 그 날짜에서 범위 선택을 다시 시작합니다. `Material3SelectableDates`로 두 입력 방식에서 선택할 수 있는 연도와 날짜를 지정합니다.

단일 날짜 달력에서는 좌우로 드래그하거나 가로 휠을 움직이거나 월 이동 화살표를 눌러 한 달씩 넘길 수 있습니다. 월 제목을 누르면 3열 연도 격자가 열립니다. 연도를 고르면 보고 있는 월과 선택한 날짜를 유지한 채 표시 연도만 바뀝니다. 범위 달력에서는 요일 행 아래에서 월 목록을 위아래로 스크롤할 수 있습니다.

연도 격자는 주변 위젯을 밀어내지 않고 월 달력 위에서 펼쳐집니다. 방향키로 선택할 수 있는 연도 사이를 이동합니다. `Tab`을 누르면 격자 다음 위젯으로, `Shift+Tab`을 누르면 월 제목으로 초점이 이동합니다. 범위 달력에서도 `Tab`이나 `Shift+Tab`을 한 번 누르면 월 목록에서 나갈 수 있습니다. 날짜와 연도를 선택할 때 적용되는 색상 전환은 모션 설정을 따릅니다.

텍스트 입력란에 숫자를 입력하면 문화권에 맞는 날짜 구분 기호를 표시합니다. 입력 도중에는 해당 날짜의 선택을 비웁니다. 입력을 마치면 날짜 형식, 선택 가능한 연도와 날짜, 시작 날짜와 종료 날짜의 순서를 확인하고 오류를 표시합니다. `Material3DatePickerOptions`에서 제목, 선택 날짜 표시, 전환 버튼을 숨기거나 문구를 바꿀 수 있습니다. YAML에서는 `Material.DatePickerState` 또는 `Material.DateRangePickerState`를 선언하고 `state: { ref: ... }`로 전달합니다. [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

스크린 리더로 입력란의 날짜 형식을 확인할 수 있습니다. 오류가 나면 필요한 형식, 허용 연도 또는 선택할 수 없는 날짜를 함께 알립니다. 안내 문구는 `Labels.InputFormatHint`, `Labels.YearRangeHint`, `Labels.UnavailableDateHint`에서 바꿀 수 있습니다. 형식이나 날짜는 `{0}`에, 허용 범위의 첫해와 마지막 해는 각각 `{0}`과 `{1}`에 들어갑니다. 범위 입력 제목은 `Labels.RangeInputTitle`에서 지정합니다.

숫자를 붙여넣으면 현재 선택한 부분을 바꾸고 문화권에 맞는 날짜 구분 기호를 표시합니다. 숫자 외의 문자가 섞이거나 입력값이 여덟 자리를 넘으면 기존 값과 선택 영역을 유지합니다. 날짜 대화상자에서 Tab을 누르면 마지막 입력란에서 취소, 확인 순서로 이동한 뒤 대화상자 처음으로 돌아옵니다. Shift+Tab은 반대 방향으로 이동합니다.

`Material3DatePickerOptions.Colors`에서 배경, 제목, 월 이동 버튼, 날짜·연도의 상태, 선택 범위, 구분선과 날짜 입력란의 색을 바꿀 수 있습니다. 지정하지 않은 색은 현재 테마에서 가져오며, 시스템 고대비 색상이 우선합니다. `Material3DatePickerOptions.Format`에서 월 제목, 화면에 보이는 날짜, 접근성 도구가 읽는 날짜의 .NET 날짜 형식을 정할 수 있습니다. C#에서는 서식 지정 메서드를 재정의할 수도 있습니다. 숫자 입력란은 상태에 지정한 문화권의 입력 형식을 따릅니다. [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

단일 날짜를 고르기 전에는 달력에 ‘선택한 날짜’, 텍스트 입력 화면에 ‘입력한 날짜’를 표시합니다. 두 문구는 `Labels.NoSelection`과 `Labels.NoInputHeadline`에서 바꿀 수 있습니다. 날짜를 고르면 화면에는 짧은 형식으로 한 줄에 표시하고, 화면 읽기 도구에는 요일까지 포함해 안내합니다. 범위 선택기는 시작 날짜와 종료 날짜 사이에 붙임표를 표시합니다. 화면 읽기 도구는 아직 고르지 않은 날짜까지 포함해 두 날짜를 한 번에 안내합니다.

월 제목은 월이 바뀌면 새 월을 알리고, 날짜 선택과 연도 선택 사이를 전환하는 동작을 제공합니다. 연도 선택 화면은 각 버튼이 이동할 연도와 현재 표시 중인 연도를 구분해 읽도록 이름을 제공합니다. `Labels.YearSelection`, `Labels.NavigateToYear`, `Labels.DisplayedYear`에서 문구를 바꿀 수 있습니다. `NavigateToYear`의 `{0}`에는 문화권에 맞는 연도 숫자가 들어갑니다.

스크린 리더는 달력에서 오늘과 선택 범위의 시작 날짜, 종료 날짜, 범위 안의 날짜를 구분해 읽습니다. 기본 날짜 제목은 선택이나 입력이 바뀌면 스크린 리더가 현재 읽고 있는 내용을 끊지 않도록 변경 사항을 전달합니다. 범위의 한쪽 날짜를 비워 두면 어느 쪽인지 함께 알립니다. `Labels.InRange`와 날짜 레이블로 이 안내 문구를 바꿀 수 있습니다. 날짜는 읽기용으로 지정한 형식을 따릅니다.

Material 날짜 선택기의 날짜 숫자와 요일 이름은 값 바인딩을 쓰는 방식과 상태 객체를 쓰는 방식 모두에서 테마의 BodyLarge 스타일을 따릅니다. 값 바인딩 방식에서는 줄 높이가 커지면 요일과 날짜 칸의 높이도 늘어납니다. 상태 객체 방식의 연도 선택 화면도 BodyLarge를 사용합니다. [AndroidX 날짜 선택기 소스](https://dl.google.com/dl/android/maven2/androidx/compose/material3/material3-android/1.5.0/material3-android-1.5.0-sources.jar)

날짜 범위 달력의 월 제목과 월 목록에서 접근성 도구로 이전·다음 달을 표시할 수 있습니다. 달을 옮겨도 선택한 날짜는 유지됩니다. Windows에서는 UI Automation의 Scroll 패턴을, Linux에서는 AT-SPI의 이전·다음 달 동작을 사용합니다. 목록 이름과 동작 이름은 `Labels.RangeMonths`, `Labels.PreviousRangeMonth`, `Labels.NextRangeMonth`에서 바꿀 수 있습니다.

`TitleContent`와 `HeadlineContent`로 제목과 선택 날짜 표시 위젯을 바꿀 수 있습니다. `ShowTitle`이나 `ShowHeadline`을 끄면 해당 영역을 숨깁니다. 제목을 표시할 때 헤더 높이는 단일 날짜 선택기에서 최소 120 DIP, 날짜 범위 선택기에서 최소 68 DIP입니다. 단일 날짜 선택기는 높이가 바뀌는 동안 달력과 입력란을 밀어 올리거나 내리면서 서서히 전환합니다. 날짜 범위 선택기는 두 화면의 투명도를 바꾸어 전환합니다. 시스템에서 모션을 줄이도록 설정했거나 `MotionEnabled: false`를 지정하면 즉시 전환합니다. `FocusInputOnEntry: false`를 지정하면 텍스트 입력을 열 때 초점을 자동으로 옮기지 않습니다. [AndroidX 1.5.0 소스](https://dl.google.com/dl/android/maven2/androidx/compose/material3/material3-android/1.5.0/material3-android-1.5.0-sources.jar) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

`DatePickerDialog`는 본문 아래에 확인과 취소 버튼을 배치합니다. 창이 낮으면 본문을 스크롤하면서도 버튼을 볼 수 있고, 텍스트 입력으로 바꾸면 대화상자 높이가 줄어듭니다. `confirmButton`, 선택 사항인 `dismissButton`, `onDismissRequest`를 전달하면 대화상자를 닫을 조건을 직접 정할 수 있습니다. `title`은 접근성 도구에서 읽는 대화상자 이름입니다. 화면에 보이는 제목은 날짜 선택기에서 지정할 수 있습니다. [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

기본 너비는 360 DIP이고 최대 높이는 568 DIP입니다. 기본 색조 높이는 0이며 단일 날짜 선택기와 날짜 범위 선택기를 모두 넣을 수 있습니다. `options`에서 모서리, 배경색, 색조 높이를 바꾸고 바깥 영역 클릭·Escape·뒤로 가기로 닫을지 정할 수 있습니다. 버튼은 읽기 방향에 맞춰 배치되며 가로 공간이 부족하면 세로로 쌓입니다.

### 시간 선택기의 공유 상태

`Material3TimePickerState` 하나를 `TimePicker`, `TimeInput`, `TimeScroll`에 함께 전달하면 같은 시각을 편집할 수 있습니다. `Time`, `Hour`, `Minute`에는 마지막으로 유효했던 값이 분 단위로 남습니다. `HourInput`과 `MinuteInput`에는 범위를 벗어난 입력도 남으므로 `IsInputValid`를 읽어 확인 버튼을 활성화할 시점을 정할 수 있습니다. 실행 중에 `Is24Hour`를 바꾸면 12시간제와 24시간제 표시가 전환되고, `Selection`으로 시계판에서 시와 분 중 어느 쪽을 표시할지 고를 수 있습니다. 시나 분 하나를 변경하면 해당 입력란만 새 값으로 갱신합니다. `TimeInput`과 `TimeScroll`에 선택 사항인 `toggle` 위젯을 전달하면 입력 방식 전환 버튼을 배치할 수 있습니다. YAML에서는 `type: TimePickerState`로 선언하고 `state: { ref: Time }`으로 전달합니다. [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

`TimePicker`의 `options`에서 표준형(`Standard`)과 `Vibrant`, 세로(`Vertical`)와 가로(`Horizontal`) 배치를 선택합니다. `Auto`는 화면이 가로로 길고 공간이 충분할 때 가로로 배치합니다. 시계판, 바늘과 선택 표시, 시·분 표시, 오전·오후 버튼의 색을 지정할 수 있습니다. `shapes`에서는 시·분 표시와 오전·오후 버튼의 모서리를 각각 설정합니다. 분을 짧게 누르면 가까운 5분 눈금을 고르고, 끌면 1분씩 고를 수 있습니다. 포인터로 시를 고르면 분 선택으로 넘어가며, 키보드나 보조 기술로 고르면 현재 선택을 유지합니다. 바늘은 테마의 `DefaultSpatial` 스프링 설정에 따라 가장 짧은 방향으로 돌아갑니다. 시계판에서 표시할 원이 바뀌면 바늘 길이는 즉시 바뀝니다. 드래그 중이거나 동작 줄이기를 켰을 때는 선택한 눈금으로 바로 이동합니다. [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

24시간제 시계판에서 자정은 바깥 원의 맨 위에, 정오는 안쪽 원의 맨 위에 놓입니다. 분 선택판은 화면에 보이는 눈금 12개를 접근성 도구에 전달합니다. 포인터로 끌 때는 1분씩 선택할 수 있고, 접근성 도구에는 가장 가까운 눈금이 선택된 것으로 표시됩니다. 시와 분 선택판을 전환하면 숫자가 교차하며 나타나고, 동작 줄이기를 켜면 바로 바뀝니다.

Tab을 누르면 시, 분 순서로 초점이 이동합니다. 시나 분에 초점이 있을 때 Enter 또는 Space를 누르면 해당 시계판으로 들어갑니다. 화살표 키로 눈금 사이를 이동하고 Enter 또는 Space로 값을 확정합니다. Shift+Tab은 현재 시계판의 시 또는 분 필드로 돌아갑니다. 시 선택판에서 Tab을 누르면 분 필드로, 분 선택판에서 Tab을 누르면 12시간제에서는 오전·오후 버튼으로, 24시간제에서는 다음 컨트롤로 이동합니다.

`Material3TimeInputOptions`로 96 × 72 DIP 표준형 또는 100 × 120 DIP Vibrant 입력란을 선택합니다. 선택한 입력란만 편집할 수 있습니다. 두 자리 숫자 사이에 새 숫자를 입력하면 새 숫자와 뒤쪽 숫자가 남습니다. 유효한 시를 입력하면 분으로 초점이 이동할 수 있으며, 화면 낭독기를 사용할 때는 Enter로 이동합니다. 입력 범위 안내는 `messages`로 번역해 지정할 수 있습니다.

`Material3TimeScrollOptions`를 사용하면 100 × 120 DIP 휠에 앞뒤 숫자가 일부 표시됩니다. 두 옵션 오버로드에 `toggle` 위젯을 추가하면 100 × 136 DIP 입력란을 쓰는 Uncontained 배치가 적용됩니다. 오른쪽에서 왼쪽으로 읽는 화면에서는 오전·오후 버튼과 토글이 왼쪽으로 옮겨가며, 시와 분은 시가 왼쪽에 오는 순서를 유지합니다. 각 숫자에는 호출자가 전달한 시 또는 분 레이블이 접근성 설명으로 붙습니다. 입력란과 오전·오후 버튼의 색과 모서리를 각각 지정할 수 있습니다. [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

`ScrollField`와 `TimeScroll`은 포인터를 끄는 동안 함께 움직이고 중앙에 가장 가까운 값을 선택합니다. 천천히 손을 떼면 그 값에 정렬되며, 빠르게 밀면 움직인 방향의 다음 값까지 갈 수 있습니다. `wrap: true`를 지정한 휠은 범위의 처음과 끝을 이어서 표시합니다. 위·아래 화살표 키는 한 칸씩 이동하며, 동작 줄이기를 켜면 손을 뗐을 때 즉시 정렬됩니다.

`ScrollField`와 `TimeScroll`의 숫자는 테마의 DisplayMedium과 DisplayLargeEmphasized를 따릅니다. 선택이 바뀌면 두 스타일의 글자 크기, 줄 높이, 자간 사이를 부드럽게 전환합니다. 글자색은 FastEffects, 이 글자 스타일 전환은 FastSpatial 설정을 따릅니다. 동작 줄이기를 켜면 색과 스타일이 즉시 바뀝니다. `TimeInput`의 콜론은 시·분 칸과 같은 글자 스타일을 쓰며, 선택한 오전·오후 표시는 굵게 표시됩니다. [AndroidX 스크롤 필드 기본값](https://developer.android.com/reference/kotlin/androidx/compose/material3/ScrollFieldDefaults)

`Material3ScrollFieldState`를 전달하면 현재 선택 값인 `SelectedOption`, 정렬될 값인 `TargetOption`, 이동 중인지 나타내는 `IsScrollInProgress`를 읽을 수 있습니다. `ScrollToOption`은 지정한 값으로 바로 이동하고, `AnimateScrollToOption`은 움직임을 보여 주며 이동합니다. 보조 기술에서 휠의 숫자 범위를 읽고 값을 바꿀 수 있습니다. YAML에서는 `type: ScrollFieldState`로 상태를 선언한 뒤 `state: { ref: ... }`로 전달합니다. `Material3ScrollFieldOptions`로 크기, 순환 여부, 비활성화와 색을 설정합니다. [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

`Material3ScrollFieldItems`를 사용하면 항목의 번호와 선택·활성 상태에 맞춰 내용을 직접 그릴 수 있습니다. 내용이 행보다 높으면 휠 안에서 이웃 행까지 그려지며, 클릭 영역은 각 행의 크기를 유지합니다. 항목별 접근성 설명을 지정할 수 있고, `InteractionSource`를 공유해 호버·누름·드래그·초점을 관찰하거나 전달할 수 있습니다. YAML에서는 `type: ScrollFieldItems`로 항목 생성 함수를 넘겨받습니다. [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

### 시간 선택 대화상자

`TimePickerDialog`는 세로 배치에서 시간 선택기 위에 제목을 표시하고, 가로 배치에서는 상단 모서리에 제목을 배치합니다. `VibrantTimePickerDialog`는 여백이 좁은 Material 표면을 사용하며, 접근성 도구에 대화상자 이름을 전달합니다. `content`에 시간 선택기를, `confirmButton`에 확인 버튼을 전달합니다. `modeToggleButton`은 읽기 방향의 시작 쪽에 놓이며, `dismissButton`은 끝 쪽에서 확인 버튼 앞에 놓입니다. 창이 좁으면 버튼을 여러 줄로 배치하고, 창 높이가 부족하면 스크롤해서 버튼에 닿을 수 있습니다.

시계판·텍스트 입력란·휠에 같은 `Material3TimePickerState`를 전달하면 입력 방식을 바꿔도 시각을 유지합니다. `TimePickerDisplayModeToggle`과 `TimePickerScrollDisplayModeToggle`은 입력 방식에 맞는 아이콘과 툴팁을 제공합니다. 표준형의 제목을 직접 구성하려면 `titleContent`를 전달합니다. 창 높이가 `TimePickerMinimumViewportHeight`(300 DIP)보다 낮으면 텍스트 입력 모드로 열 수 있습니다.

갤러리에서 `TimePickerDialogTitle`, `TimePickerDisplayModeToggle`, `TimePickerScrollDisplayModeToggle`을 각각 실행할 수 있습니다. 모드 전환 예제는 두 입력 방식에서 하나의 상태를 공유하므로 입력 방식을 바꿔도 선택한 시각이 유지됩니다.

`Material3TimePickerDialogOptions`에서 최대 크기, 배경색, 모서리 또는 다각형 모양을 지정합니다. 바깥을 클릭하거나 Escape·뒤로 키를 눌렀을 때 닫을지도 설정할 수 있습니다. `onDismissRequest`를 전달했다면 콜백에서 바인딩된 `open`을 `false`로 바꿔 닫습니다. 확인·취소 버튼으로 언제 닫을지는 호출자가 정합니다. [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

## 진행률 표시와 슬라이더

### 선형·원형 진행률 표시

`LinearProgressIndicator`와 `CircularProgressIndicator`에 진행률을 읽는 함수를 전달하면 현재 값을 표시합니다. 함수를 생략하면 진행 중 애니메이션을 표시합니다. 기본 크기는 선형이 240 × 4 DIP, 원형이 지름 40 DIP입니다. 오른쪽에서 왼쪽으로 읽는 화면에서는 선형 표시의 트랙 간격과 끝 표시가 좌우로 뒤집힙니다. 원형은 시계 방향을 유지하며, 진행률을 모를 때는 기본 트랙을 투명하게 표시합니다.

`Material3ProgressOptions`로 표시와 트랙의 색, 선 두께와 간격, 끝 모양, 접근성 이름, 동작 줄이기를 설정합니다. 선형 끝 표시는 `ShowStopIndicator`, `StopSize`, `StopColor`로 조절합니다. C#에서는 `PaintStopIndicator`로 직접 그릴 수 있습니다. `AnimateChanges`를 켜면 값이 스프링을 따라 바뀝니다. 접근성 도구에는 현재 진행률이나 진행 중 상태를 전달합니다. 동작 줄이기를 적용하면 진행 중 애니메이션을 한 모습으로 고정하고, 진행률이 바뀔 때는 새 값을 바로 표시합니다.

### 파형 진행률 표시

`LinearWavyProgressIndicator`와 `CircularWavyProgressIndicator`는 진행 구간을 파형으로 그리고 트랙은 매끈하게 유지합니다. 기본 크기는 선형 240 × 10 DIP, 원형 48 × 48 DIP입니다. 선형은 읽기 방향을 따르며 진행률을 모를 때 두 구간이 따로 움직입니다. 원형은 시계 방향을 유지하며, 파형의 시작과 끝이 이어지도록 둘레에 맞춰 파형 개수를 조절합니다.

`Material3WavyProgressOptions`로 진행 표시와 트랙의 색과 선을 따로 지정하고, 간격·파장·이동 속도(DIP/초)·진폭 비율(0~1)을 정합니다. 기본 파형은 진행률이 10% 이하이거나 95% 이상일 때 평평해집니다. C#에서는 `AmplitudeSelector`로 진행률마다 진폭을 정할 수 있습니다. 이동 속도를 0으로 설정하면 파형 자체는 멈추고, 진행률을 모를 때 구간 이동은 계속됩니다. 동작 줄이기를 적용하면 둘 다 멈춥니다. 선형의 끝 표시는 진행 구간이 가까워질수록 줄어듭니다.

### 슬라이더 트랙, 방향, 값 라벨

슬라이더에는 끝 표시가 있으며 손잡이와 맞닿는 쪽의 트랙 모서리는 더 작게 둥글립니다. 선택 구간과 나머지 구간의 눈금은 서로 다른 색으로 표시합니다. 값을 일정 간격으로 바꾸는 슬라이더는 양 끝의 둥근 부분을 피해 안쪽에 눈금을 그리며, 누르거나 끌 때도 같은 위치를 기준으로 값을 정합니다. 세로 슬라이더는 AndroidX Material 3 1.5.0과 같이 기본적으로 위쪽이 최솟값입니다. C#이나 YAML에서 `topToBottom: false`를 지정하면 아래쪽이 최솟값이 됩니다. [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

트랙과 같은 방향의 화살표 키로 값을 바꿀 수 있습니다. 세로 슬라이더에서 Page Up과 Page Down은 설정한 방향을 따릅니다. 범위 슬라이더의 Home과 End는 반대쪽 손잡이를 넘지 않습니다. `onValueChangeFinished`에서 포인터 조작을 마치거나, 지원하는 키를 떼거나, 접근성 도구로 값을 바꾼 직후에 바인딩 값을 읽을 수 있습니다. C#에서는 첫 번째 인수로 콜백을 전달하고 YAML에서는 `onValueChangeFinished`에 동작 이름을 지정합니다.

C#의 `Material3SliderAppearance`나 YAML의 `appearance`에서 트랙의 두께와 모서리, 손잡이와의 간격, 활성·비활성 색상을 지정할 수 있습니다. 값을 하나 조절하는 슬라이더는 `CenteredTrack`으로 가운데부터 트랙을 채울 수 있습니다. `Thumb`, `UpperThumb`, `Track`에 위젯을 넣으면 해당 부분을 직접 꾸밀 수 있습니다. 손잡이마다 측정한 크기로 이동 범위를 정하고, 사용자 지정 트랙은 그 범위를 채웁니다. C#에서는 `DrawTick`과 `DrawStopIndicator`로 눈금과 끝 표시를 직접 그릴 수 있습니다. C#과 YAML 모두 눈금과 끝 표시를 끌 수 있습니다. [외형 API](../src/Duxel.Material3/SliderAppearance.cs)

`InteractionSource`에 `UiInteractionSource`를 전달하면 손잡이의 포인터 동작과 포커스 상태를 읽을 수 있습니다. 범위 슬라이더는 이 소스를 하한 손잡이에 쓰고, 상한 손잡이에는 `UpperInteractionSource`를 사용합니다. YAML에서는 `interactionSource` 형식의 상태를 선언한 뒤 `appearance.interactionSource`나 `appearance.upperInteractionSource`에서 참조합니다. 외부에서 누르기, 끌기, 포커스 동작을 시작하면 해당 기본 손잡이가 좁아집니다. [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

슬라이더의 트랙을 탭하면 손을 뗄 때 누른 위치의 값이 적용됩니다. 트랙을 따라 끌면 손잡이가 움직입니다. 손잡이가 움직이기 전에 트랙을 가로질러 밀면 바깥 스크롤 영역이 그 동작을 받을 수 있습니다. 범위 슬라이더는 두 손잡이 가까이에서 가로로 끌 때 끄는 방향과 읽기 방향을 함께 보고 움직일 손잡이를 정합니다. [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs)

`Material3SliderState`와 `Material3RangeSliderState`로 위젯 바깥에서 값을 관리할 수 있습니다. `steps`는 양 끝 사이에 일정한 간격으로 넣는 눈금의 수입니다. 값을 하나 관리하는 상태는 값을 범위 안으로 제한한 뒤 가까운 눈금에 맞춥니다. 코드에서 연속값을 쓰려면 `ShouldAutoSnap`을 끕니다. 범위 상태는 두 값을 한 번에 바꾸거나 최솟값과 최댓값의 순서를 지키며 한쪽만 바꿀 수 있습니다. 배치가 끝나면 `DispatchRawDelta`로 손잡이를 최댓값 쪽으로 지정한 논리 픽셀만큼 움직일 수 있습니다. `BeginDrag`로 시작한 코드상의 드래그는 반환받은 핸들을 해제할 때 끝납니다. 같은 상태를 두 슬라이더가 공유하면 마지막으로 그린 트랙의 길이를 사용합니다.

C#에서는 슬라이더를 `Material.RippleTheme`으로 감싸고 `Focus: Material3RippleFocus.InsetRing`을 지정합니다. YAML에서는 `RippleTheme`에 `options: { focus: InsetRing }`을 지정합니다. 키보드 포커스를 받은 손잡이에 이중 테두리를 그리고, 기본 트랙과의 간격을 논리 픽셀 4만큼 넓힙니다. 손잡이의 이동 범위와 포인터 위치에 대응하는 값은 그대로입니다.

C#의 `Material.SliderThumb`이나 YAML의 `SliderThumb`으로 기본 둥근 손잡이의 크기를 바꿀 수 있습니다. `MainAxisSize`는 트랙 방향, `CrossAxisSize`는 그에 수직인 방향의 기본 크기입니다. 손잡이를 누르거나 끌거나 포커스를 주면 트랙 방향으로 절반 크기로 그립니다. 배치와 포인터 가리킴 판정에는 기본 크기를 사용합니다. 슬라이더에 넣은 손잡이는 트랙 방향을 따르고, 손잡이를 단독으로 쓰면 `Vertical`로 방향을 지정할 수 있습니다. 가리킴은 손잡이에 포인터를 올렸을 때만 전달하며, 트랙을 눌러 값을 고르는 동작도 지원합니다. 비활성 손잡이는 비활성 색으로 그려지고 `UiInteractionSource`로 전달한 누름·끌기·포커스 상태를 반영합니다. 비활성 슬라이더에서는 입력으로 값을 바꿀 수 없습니다.

`Material.SliderTrack`으로 단일 값이나 범위의 트랙을 슬라이더 조작부와 따로 표시할 수 있습니다. YAML에서는 단일 값에 `state`, 범위에 `rangeState`를 사용합니다. 단독 트랙은 상태가 바뀌면 다시 그려지며 포인터나 키보드 입력을 처리하지 않습니다. `appearance.track`에 `SliderTrack`을 넣으면 지정한 외형을 쓰고 값·방향·크기는 슬라이더를 따릅니다. [트랙 소스](../src/Duxel.Material3/SliderTrack.cs)

`Material3SliderPositions`로 활성 구간과 눈금 위치를 직접 지정하면 끝이 둥근 이전 스타일의 가로 트랙을 그립니다. YAML에서는 `positions: { startFraction: 0.15, endFraction: 0.65, tickFractions: [0, 0.15, 0.3, 0.65, 1] }`처럼 지정합니다. 위치는 0에서 1 사이의 비율로 나타냅니다. 오른쪽에서 왼쪽으로 배치하면 활성 구간과 눈금도 반대 방향으로 표시합니다. [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

C#의 `TrackStyle = Material3SliderTrackStyle.Legacy` 또는 YAML의 `appearance: { trackStyle: Legacy }`로 양 끝이 둥근 이전 스타일을 쓸 수 있습니다. 손잡이 아래로 트랙이 이어지며, 눈금은 손잡이가 이동하는 구간 전체에 배치합니다. 구간을 나눠 그리는 스타일에서 `ShrinkTrackCorners`를 켜면 트랙이 짧아져도 남은 길이에 맞춰 모서리를 그리고, 끝 표시를 끄면 여백과 겹치지 않는 양 끝 눈금을 표시합니다. 눈금 간격이 실제 화면에서 반 픽셀보다 작으면 일부 눈금을 골라 그립니다. 값은 모든 단계에서 선택할 수 있습니다.

YAML에서는 `Material.SliderState` 또는 `Material.RangeSliderState` 형식의 입력을 선언하고 `state: { ref: ... }`로 전달합니다. 앱은 생성된 뷰의 `Create` 메서드에 초기값과 눈금 수를 설정한 상태를 넘깁니다. 이 방식에서도 외형과 변경 완료 동작을 지정할 수 있습니다. [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel) · [앱 예제](../samples/Duxel.Material3.Sample/Program.cs)

`Slider`, `VerticalSlider`, `RangeSlider`는 손잡이 위에 현재 값을 표시할 수 있습니다. `Material3ValueLabel.OnInteraction`은 마우스를 손잡이에 올렸거나 손잡이를 끌고 있을 때 표시합니다. `Always`는 값을 계속 표시합니다. YAML에서는 `valueLabel`로 지정합니다. 값을 연속해서 바꾸려면 `step: null`을 전달합니다. 값 라벨은 실제 손잡이의 위치와 방향을 따르며, 접근성 도구에는 슬라이더의 숫자 값을 전달합니다. 직접 만든 대상에는 `UiInteractionSource.Begin`으로 `Hover`, `Press`, `Drag`를 시작하고, 각 동작이 끝나거나 취소되면 반환받은 핸들을 해제합니다. [라벨 소스](../src/Duxel.Material3/Label.cs) · [슬라이더 소스](../src/Duxel.Material3/Sliders.cs)

## 드로어와 분할 버튼

### 드로어 항목

`Material.NavigationDrawerItem`은 드로어 안에서 사용 가능한 너비를 채웁니다. 기본 선택 표시는 둥글고 높이가 최소 56단위입니다. 오른쪽에서 왼쪽으로 읽는 화면에서는 앞쪽 아이콘, 끝쪽 배지, 모서리의 방향을 뒤집습니다. 항목들이 하나의 문자열 바인딩 `selection`을 공유하도록 하고 각 항목의 `value`를 지정할 수 있습니다. 앱이 선택 동작을 직접 제어하려면 불리언 바인딩 `selected`와 `onClick`을 전달합니다. 라벨을 `labelContent`로 직접 만들 때는 `label`에 접근성 도구가 읽을 이름을 지정합니다. 접근성 도구에는 항목과 선택 상태를 탭으로 전달합니다. 활성 항목은 포인터나 키보드로 선택할 수 있습니다.

드로어의 라벨과 배지에는 기본 글자 스타일 `BodyLarge`가 적용됩니다. 상위의 `ProvideTextStyle`에서 글자 스타일을 지정하면 그 값을 따릅니다. C#의 `Material3NavigationDrawerItemOptions` 또는 YAML의 `options`에서 선택 여부에 따른 배경, 아이콘, 텍스트, 배지 색상과 외곽 모양을 지정할 수 있습니다. [C# 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

### 영구 드로어 시트

`PermanentDrawerSheet`는 Material의 `Surface` 색을 기본으로 쓰고, 상위 레이아웃에서 높이를 제한하면 그 높이를 채웁니다. 상위 제약 안에서 콘텐츠 너비에 맞춰 기본 너비를 240~360단위로 정합니다. `width`로 너비를 직접 지정할 수도 있습니다. 콘텐츠는 위·아래와 읽기 방향의 시작 쪽에 있는 시스템 영역을 피해서 배치합니다. 이 여백을 끄려면 `windowInsets`의 네 값을 모두 0으로 설정합니다. C#의 `Material3NavigationDrawerSheetOptions` 또는 YAML의 `options`에서 배경과 콘텐츠 색, 색조 높이, 외곽 모양, 창과 콘텐츠 여백, 접근성 이름을 지정할 수 있습니다. `PermanentNavigationDrawer`도 드로어에 같은 옵션을 적용하며, 옆의 페이지는 계속 조작할 수 있습니다. [C# 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

### 모달·접이식 드로어 시트

모달 드로어는 기본으로 `SurfaceContainerLow` 색을 쓰고, 읽기 방향의 끝 쪽 모서리가 둥급니다. 접이식 드로어는 기본으로 직사각형 `Surface`를 쓰며 옆의 페이지를 계속 조작할 수 있습니다. 드로어와 시트 모두 `Material3NavigationDrawerSheetOptions`로 표면, 창과 콘텐츠 여백, 접근성 이름을 지정할 수 있습니다. 모달 드로어 또는 시트의 `scrimColor`로 뒤쪽 화면을 가리는 색을 바꿉니다. 기본 설정에서는 시트 바깥쪽을 눌렀다 떼면 모달 드로어가 닫힙니다. [C# 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

`ModalNavigationDrawer`는 가로로 끌어 열고 닫을 수 있습니다. 끄는 동안 본문은 제자리에 있고 시트와 배경 가림막이 포인터를 따라 움직입니다. 절반을 넘겨 놓거나 열고 닫는 방향으로 빠르게 밀면 바인딩 값이 바뀝니다. 오른쪽에서 왼쪽으로 읽는 화면에서는 오른쪽에서 열립니다. C#이나 YAML에서 `gesturesEnabled: false`를 지정하면 가로로 끌거나 바깥쪽을 눌러 닫는 동작을 끕니다. 접근성 도구에서는 `closeLabel`로 지정한 닫기 동작을 계속 사용할 수 있습니다.

너비를 생략하면 모달·접이식 드로어는 콘텐츠에 맞춰 240~360 DIP 범위에서 너비를 정합니다. 제공되는 공간이 더 좁으면 그 공간에 맞춥니다. C#이나 YAML의 `width`로 너비를 직접 지정할 수 있습니다. 드로어를 열거나 끌었다 놓으면 현재 테마의 DefaultSpatial 모션을 씁니다. 바인딩이나 닫기 버튼으로 닫으면 FastEffects를 씁니다. 모달 드로어는 시트가 움직이는 위치에 맞춰 배경 가림막의 투명도를 바꿉니다. 운영체제에서 동작 줄이기를 사용하면 열기와 닫기 애니메이션을 생략합니다.

부모가 너비와 높이를 모두 제한하면 `ModalNavigationDrawer`의 시트, 배경 가림막, 드래그 동작이 그 패널 안에서 작동합니다. 패널 바깥의 컨트롤은 계속 조작할 수 있습니다. 너비와 높이 중 하나가 제한되지 않으면 창 전체를 기준으로 배치합니다. 열리는 모션이 목표 위치를 잠깐 지나쳐도 시트는 시작 쪽 가장자리까지 채우고 콘텐츠의 너비는 유지합니다.

접이식 드로어를 열면 초점이 내부에서 처음 조작할 수 있는 컨트롤로 이동합니다. 초점이 모달·접이식 탐색 드로어 안에 있을 때 Escape를 떼면 닫힙니다. 접근성 도구의 닫기 동작도 같은 `open` 바인딩을 갱신하며, 이름은 `closeLabel`로 지정합니다.

`DismissibleNavigationDrawer`를 열면 옆 페이지는 너비를 유지한 채 읽기 방향의 끝 쪽으로 이동합니다. 보이는 영역 밖으로 밀린 부분은 잘려 표시됩니다. 드로어를 닫으면 같은 콘텐츠와 컨트롤이 원래 위치로 돌아옵니다.

접이식 드로어나 시트를 열고 창의 어느 쪽 가장자리에서든 안쪽으로 끌면 닫힐 모습을 미리 볼 수 있습니다. 드로어가 있는 쪽에서 끌면 표면이 늘어나고 반대쪽에서 끌면 줄어듭니다. 닫기를 확정할 때까지 옆 페이지는 제자리에 있습니다. 짧게 끌고 놓으면 열린 상태로 돌아옵니다. 마우스로도 사용하려면 C# 시트 옵션의 `AllowMouseBackGesture` 또는 YAML의 `options.allowMouseBackGesture`를 켭니다. 터치와 뒤로 가기 키는 기본으로 작동합니다.

### 분할 버튼 크기

| 크기 | 버튼 높이 | 앞쪽 버튼의 시작·끝 여백 | 끝쪽 버튼의 양쪽 여백 | 앞쪽·끝쪽 아이콘 크기 | 안쪽 기본·누름 반지름 |
| --- | ---: | ---: | ---: | ---: | ---: |
| ExtraSmall | 32 | 12 / 10 | 13 | 20 / 22 | 4 / 8 |
| Small | 40 | 16 / 12 | 13 | 20 / 22 | 4 / 12 |
| Medium | 56 | 24 / 24 | 15 | 24 / 26 | 4 / 12 |
| Large | 96 | 48 / 48 | 29 | 32 / 38 | 8 / 20 |
| ExtraLarge | 136 | 64 / 64 | 43 | 40 / 50 | 12 / 20 |

AndroidX 1.5.0 토큰을 Duxel의 논리 단위로 적용합니다. 버튼 사이 간격은 2단위이고, 각 버튼은 최소 48단위 높이에서 입력을 받습니다. 각 버튼을 따로 비활성화할 수 있습니다. 끝쪽 버튼이 선택되면 네 모서리가 둥글어지며 접근성 도구에도 토글 상태와 동작을 전달합니다. `trailingIconOnly`를 켜고 기호를 따로 지정하지 않으면 화살표를 표시합니다. 직접 만든 위젯 두 개를 배치하는 API도 사용할 수 있습니다. [분할 버튼 소스](../src/Duxel.Material3/SplitButtons.cs)

C#에서는 `Material3SplitButtonPartOptions.Elevation`으로, YAML에서는 `options.leading.elevation`과 `options.trailing.elevation`으로 그림자 높이를 정합니다. 평소, 눌림, 초점, 마우스를 올렸을 때, 비활성 상태에 각각 다른 높이를 지정할 수 있습니다. 갤러리의 분할 버튼 예제에서 너비를 바꾸거나 다른 버튼의 눌림 상태를 공유해 확인할 수 있습니다. [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

C#에서는 `Material3SplitButtonPartOptions.Content`로, YAML에서는 `options.leading.content`와 `options.trailing.content`로 버튼 안에 사용자 지정 위젯을 그릴 수 있습니다. 접근성 도구에는 버튼 라벨을 전달하고, 양쪽 버튼은 콘텐츠가 더 높은 쪽에 맞춥니다. 상태마다 둥근 모서리와 잘린 모서리 중 하나를 선택할 수 있습니다. 읽기 방향을 바꿔도 모서리 애니메이션은 현재 진행 위치에서 이어집니다.

## 표면의 모양과 상호작용

`UiColor` 옵션에는 `'#RRGGBB'` 또는 `'#RRGGBBAA'`처럼 따옴표로 감싼 값을 씁니다. 알파 값을 생략하면 완전히 불투명합니다. [하단 시트 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

상태 바인딩을 쓰는 시트는 `dragHandle`에 손잡이 모양을 그릴 위젯을 받습니다. `options.contentInsets`의 `left`, `top`, `right`, `bottom`으로 손잡이와 본문의 여백을 정할 수 있습니다. 드래그, 클릭, 키보드와 접근성 동작은 시트가 처리합니다.

`Surface`의 C# `Material3SurfaceOptions` 또는 YAML `options`에서 `tonalElevation`, `containerColor`, `contentColor`를 지정할 수 있습니다. 겹쳐진 표면과 상태 기반 하단 시트는 바깥에서 이어받은 높이에 각자의 색조 높이를 더합니다. 현재 테마의 `Surface` 색을 사용하는 배경에만 색조를 입힙니다. `TonalElevationScope`에 `enabled: false`를 지정하면 해당 범위의 색조 효과가 꺼집니다. 그 안에 다른 범위를 두고 다시 켤 수도 있습니다. [C# 갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

`cornerRadius`는 표면의 네 모서리를 둥글게 만들고 그 경계 안에 콘텐츠를 그립니다. 값이 0이면 직사각형입니다. `border`는 콘텐츠 위에 안쪽 테두리를 그리고, `shadowElevation`은 표면의 배치 크기를 바꾸지 않고 그림자를 그립니다. 테두리 색을 생략하면 테마의 외곽선 색을 사용합니다. [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs)

`polygon: { sides: 6 }`으로 육각형을 만들고, `rotationDegrees`로 방향을 바꿀 수 있습니다. 직접 모양을 정하려면 `polygon.vertices`에 `{ x, y }`를 순서대로 넣습니다. 좌표는 표면의 가로와 세로를 각각 0부터 1까지로 나눈 값입니다. C#에서는 `Material3SurfacePolygon`에 같은 옵션을 지정합니다. 모양에 맞춰 여백과 본문 배치를 조절하면 글자가 경계 안에 들어옵니다. [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

`corners`의 `topStart`, `topEnd`, `bottomEnd`, `bottomStart`로 네 모서리를 따로 지정합니다. 각 모서리에는 고정 반지름인 `radius`나 짧은 변의 길이에 대한 백분율인 `percent`를 씁니다. 생략한 모서리는 직각입니다. `mirrorInRightToLeft: false`로 지정하면 읽기 방향과 관계없이 시작은 왼쪽, 끝은 오른쪽에 놓입니다. 반지름의 합이 표면의 크기를 넘으면 비율을 유지해 줄입니다. C#에서는 `Material3SurfaceCorners`를 사용합니다. [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

조작할 수 있는 `Surface`에는 화면 읽기 프로그램이 읽을 `label`을 지정합니다. 표면을 눌렀을 때 동작을 실행하려면 `onClick`을 연결합니다. 동작에서 선택을 관리하려면 `selected`를 함께 바인딩하고, 표면 자체에서 값을 켜고 끄려면 `isChecked`를 바인딩합니다. `enabled: false`는 표면의 동작을 끕니다. 안쪽 버튼은 자체 동작을 처리합니다. 기본 여백은 12이며, 최소 조작 크기인 48×48을 확보하느라 생긴 공간에는 콘텐츠를 가운데에 놓습니다. 마우스를 올리거나 눌렀을 때의 효과는 표면 경계 안에 그립니다. YAML에서도 같은 이름을 씁니다. [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

조작할 수 있는 표면과 일반·아이콘·토글·플로팅 버튼에서 누름 효과가 경계 안에 퍼집니다. 가장자리 가까이를 누르면 물결이 가운데로 이동하는 모습을 볼 수 있습니다. 짧게 눌러도 물결이 끝까지 퍼집니다. 운영체제에서 동작 줄이기를 켜면 누르는 동안 색만 바뀝니다. C#과 YAML에서 같은 동작을 사용합니다. [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs)

조작할 수 있는 `Surface`와 `Label`에 같은 `UiInteractionSource`를 넘기면 표면에 마우스를 올리거나 누를 때 라벨을 표시할 수 있습니다. YAML에서는 `state` 아래에 `{ type: interactionSource }`를 선언하고 두 위젯에 `interactionSource: { ref: SummaryInteraction }`을 지정합니다. 화면 인스턴스마다 상태를 따로 관리합니다. C#에서 직접 상태를 줄 때는 `Begin`을 호출하고, 상태가 끝나면 반환받은 핸들을 해제합니다. [갤러리 예제](../samples/Duxel.Gallery/MaterialWidgetExamples.cs) · [YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

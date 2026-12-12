# Duxel Gallery 사용하기

[Windows 또는 Linux에서 Gallery를 실행](../README.ko.md#갤러리-실행하기)합니다. Gallery에서 Fluent 2와 Material 3 위젯을 조작하고 C# 코드를 볼 수 있습니다.

0.4.772의 갤러리에는 Fluent 2 위젯 56개와 Material 3 위젯 159개가 표시됩니다. [갤러리 메뉴 코드](../samples/Duxel.Gallery/GalleryNavigation.cs)는 위젯으로 등록된 예제를 집계합니다. [Material 3 구현 현황](material3-coverage.ko.md)의 152개는 AndroidX 1.5.0의 공개 구성요소 이름을 센 결과입니다.

1. 탐색 메뉴에서 컴포넌트를 고릅니다. 화면에서 상태나 옵션을 바꿔 봅니다.
2. CodeView에서 필요한 코드를 선택해 복사합니다. 오른쪽 버튼 메뉴에서 전체를 선택할 수도 있습니다.
3. [파일 기반 앱](getting-started-fba.ko.md)에 위젯 코드를 붙입니다. 창을 열고 실행하는 코드는 기존 앱의 플랫폼 호스트를 사용합니다.

| 관심 있는 기능 | 찾아볼 예제 |
| --- | --- |
| 입력과 컨트롤 | 입력 필드, 버튼, 스위치, 대화 상자와 MenuBar |
| 레이아웃 | Align, SizedBox, UniformGrid, 스크롤과 가상 목록 |
| 그래픽과 문서 | 이미지 파일 형식과 맞춤, SVG, Markdown, 렌더링 진단 |

현재 소스에서 갤러리를 실행한 뒤 **화면 구성과 입력 → 레이아웃 예제 → SplitView**로 이동하세요. 가운데 선을 끌어 두 영역의 너비를 바꿔 보세요. 분할선에 포커스가 있으면 좌우 방향키로 조금씩 옮길 수 있고, 두 번 클릭하면 처음 비율로 돌아갑니다. [밀도와 분할 화면 예제](widget-sets.ko.md)에서 코드와 적용 버전을 확인하세요.

설정에서 영어, 한국어, 일본어, 중국어 간체를 고를 수 있습니다.

Gallery에서 밝은 테마와 어두운 테마를 바꾸면 새 테마가 스위치 중앙에서 원형으로 퍼집니다. 앱에서도 이 효과를 쓰려면 `ui.RequestTheme`의 두 번째 인수로 `new UiThemeTransition(origin)`을 전달합니다. 중심점은 창 내부의 논리 좌표로 지정하며, 기본 전환 시간은 360ms입니다. `ui.RequestTheme(theme)`만 호출하면 테마가 즉시 바뀝니다. 시스템에서 동작 줄이기를 켠 경우에도 즉시 적용합니다.

## 렌더링 실험 둘러보기

**렌더링 API → 렌더링 실험**을 엽니다. 각 장면 아래에서 사용한 API와 해당 C# 소스를 볼 수 있습니다.

- **레이어 합성과 캐시**에서는 72개 오브젝트가 담긴 패널 세 장을 끌어 움직일 수 있습니다. 뒤쪽에 보이는 패널을 누르면 맨 앞으로 옵니다. 순서를 뒤집어 겹친 곳에서 선택되는 패널을 바꿔 보세요. 도형 유지 기능을 끄면 새로 만드는 레이어 수가 늘어납니다. `LayerCompositionScene.cs` 탭에는 페이지에서 호출하는 독립 장면의 소스가 있습니다.
- **카메라와 객체 선택**에서는 미니맵을 끌어 이동하고, 포인터 주변을 확대·축소하거나 표식을 누릅니다. 화면 밖 객체를 제외할 때 그리기 제출 수가 어떻게 달라지는지도 확인할 수 있습니다.
- **모션과 가감속**에서는 도착점을 끌어 세 애니메이션을 동시에 움직입니다. 느리게 재생해 각각 언제 도착하는지 비교해 보세요.
- **스프라이트 속도 비교**에서는 별을 최대 16,384개까지 늘려 두 API의 CPU 시간을 비교합니다.
- **GPU 입자 시뮬레이션**에서는 장면에 입자를 채우고, 문을 끌어 공간을 좁히거나 한 단계씩 진행할 수 있습니다.

## 소스 실행과 화면 확인

Windows 개발 환경에서는 `./run-gallery.ps1`로 Windows 창을, `./run-gallery-linux.ps1`로 WSLg의 Ubuntu 창을 엽니다. 두 실행기 모두 스크립트가 있는 저장소의 소스를 사용합니다. 기본 개발 경로는 저장소 루트의 `main`이며, 아직 커밋하지 않은 변경도 빌드에 반영합니다. 빌드 입력과 산출물이 그대로면 기존 Windows 빌드나 Linux 게시본으로 바로 실행합니다. 입력이 달라지거나 산출물이 없으면 컴파일 진행과 결과를 표시합니다. 창마다 사용한 임시 실행 사본은 종료할 때 정리합니다. 경로와 실행 진단을 자세히 보려면 `-Verbose`를 붙입니다. 특정 체크아웃은 `-SourceRoot`로 지정할 수 있습니다.

특정 화면을 지정한 순서로 검사하려면 Windows에서 `./run-gallery.ps1 -VerifyPages @('Moonlake', 'Sprite throughput')`를 실행합니다. WSLg에서는 `./run-gallery-linux.ps1 -Managed -SampleArguments @('--verify-pages', 'artifacts/gallery-page-check', 'Moonlake', 'Sprite throughput')`를 실행합니다. 매번 새 결과 폴더를 사용하세요. `result.json`에는 Vulkan으로 표시한 화면, 창에 쓰는 배율과 글자 배율, 중간에 멈추면 표시를 기다리던 화면이 기록됩니다.

WSLg에서 Linux 갤러리를 기본 설정으로 열면 Windows 파일과 프로그램에 접근할 수 있는 환경에서 Windows 글꼴과 접근성의 글자 크기 설정을 가져옵니다. 화면별 창 배율은 WSLg가 적용합니다.

연속 렌더링 성능을 재려면 `DUXEL_GALLERY_CONTINUOUS=1`을 설정해 이벤트 대기 모드를 끈 상태로 시작합니다. 갤러리 도구 모음에서도 이 모드를 끌 수 있습니다. 화면 내용이 같은 프레임까지 매번 Vulkan에 표시를 요청하는 비용을 재려면 `DUXEL_VK_PRESENT_REUSE=0`을 함께 설정합니다.

## .NET 런타임 선택하기

이 저장소의 Gallery는 .NET 8·9·10·11에서 실행할 수 있습니다. 빌드에는 `global.json`에 지정된 SDK를 사용하고 실행할 버전의 런타임을 설치합니다. 아래의 `8`을 `9`, `10`, `11`로 바꿔 해당 버전을 선택할 수 있습니다.

~~~powershell
dotnet run --project samples/Duxel.Gallery -f net8.0-windows
~~~

~~~bash
dotnet run --project samples/Duxel.Gallery.Linux -f net8.0
~~~

## 상단 메뉴 모음 사용하기

저장소에서 실행한 Gallery에서 **Fluent 컨트롤 → 동작과 탐색 → MenuBar**를 엽니다. 파일 메뉴를 연 상태에서 편집으로 포인터를 옮겨 보세요. 키보드로는 좌우 방향키로 메뉴를 선택하고 아래 방향키로 엽니다. Escape를 누르면 메뉴가 닫히고 바로 앞 메뉴 항목에 초점이 돌아옵니다. 하위 메뉴, 구분선, 비활성 항목, 체크 항목도 확인할 수 있습니다. C# 코드를 복사하거나 [메모장 예제](fba-run-samples.ko.md#메모장)를 실행해 보세요.

[독립 실행 예제](fba-run-samples.ko.md) · [English](gallery-navigation.md)

# macOS에서 Duxel 사용하기

[English](macos.md) · [위젯 세트](widget-sets.ko.md) · [갤러리](gallery-navigation.ko.md)

`Duxel.MacOS.App`은 AppKit으로 창을 열고 Core Text로 글자를 배치하며 Metal로 화면을 그립니다. macOS 27의 기본 테마는 [Liquid Glass](liquid-glass.ko.md)입니다. 호스트와 테마는 독립적으로 선택할 수 있습니다. 같은 [공통 위젯](widget-sets.ko.md)으로 Windows에서 Liquid Glass를 확인하거나 Mac에서 Material 3를 쓸 수 있습니다.

## 갤러리 실행하기

Mac의 CPU에 맞춰 만든 독립 실행형 **Duxel Gallery.app**은 더블 클릭해서 바로 열 수 있습니다. .NET 런타임과 네이티브 라이브러리가 앱에 들어 있습니다. Metal로 실행하므로 Vulkan이나 MoltenVK를 설치할 필요가 없습니다.

소스에서 실행하려면 [global.json](../global.json)에 맞는 [.NET 11 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/11.0)를 설치하세요. Apple Silicon을 쓰는 Mac에서는 Arm64를 선택합니다. [Apple 명령줄 도구](https://developer.apple.com/documentation/xcode/installing-the-command-line-tools/)가 없다면 터미널에서 `xcode-select --install`을 실행하고 설치를 마치세요. 아래 명령은 새 폴더에 소스를 내려받고 `xcrun`으로 SDK를 확인한 뒤 갤러리를 엽니다. 이미 소스를 받았다면 저장소 루트에서 마지막 두 줄만 실행하세요.

```bash
git clone --depth 1 https://github.com/dimohy/Duxel.git
cd Duxel
xcrun --sdk macosx --show-sdk-version
bash run-gallery-macos.sh
```

macOS 27의 외관을 확인하려면 `xcrun`이 표시한 SDK 버전이 27.x인지 확인하세요. Xcode가 이전 SDK를 선택하고 명령줄 도구에 27 SDK가 설치돼 있다면 다음과 같이 실행하세요. 괄호 안에서만 개발 도구를 바꾸므로 시스템 설정은 그대로 유지됩니다.

```bash
(
  export DEVELOPER_DIR=/Library/Developer/CommandLineTools
  xcrun --sdk macosx --show-sdk-version
  bash run-gallery-macos.sh
)
```

Duxel은 선택한 macOS SDK로 네이티브 라이브러리를 빌드합니다. SDK 버전, 컴파일러 경로, 배포 대상 버전이 바뀌면 다시 빌드하고, 달라진 게 없으면 이전 결과를 재사용합니다.

**위젯 테마 비교**에서 이름을 바꾸고 세 테마를 전환하세요. **Liquid Glass → 데스크톱 설정 → 화면 모드 설정**에서는 라이트, 다크, 자동, 강조 색상과 사이드바 색상 강도를 조절할 수 있습니다. 이 값은 예제 안에서만 바뀝니다. 앱 전체에 쓸 테마는 **설정 → 갤러리 테마**에서 선택하세요.

[![맥 미니에서 실행한 Liquid Glass 화면 모드 설정 예제. 자동, 라이트, 다크 모드와 강조 색상, 사이드바 색상 강도를 조절합니다.](images/gallery-macos-appearance.ko.png)](https://duxel.slogs.dev/gallery/?lang=ko&page=macOS%20%2F%20Appearance&galleryTheme=Liquid%20Glass&widgetTheme=Liquid%20Glass)

Apple Silicon용 독립 실행 앱을 만들려면 새 출력 경로를 지정합니다. 아래 명령은 로컬 실행용으로 앱에 서명합니다. 외부 배포를 위한 서명과 배포 준비는 별도입니다.

```bash
dotnet publish samples/Duxel.Gallery.MacOS -c Release -f net11.0 -r osx-arm64 \
  --self-contained true -p:PublishSingleFile=true -o artifacts/mac-publish
version=$(dotnet msbuild samples/Duxel.Gallery.MacOS/Duxel.Gallery.MacOS.csproj -nologo -getProperty:DuxelVersion)
bash scripts/Bundle-MacGallery.sh artifacts/mac-publish "$version" "artifacts/Duxel Gallery.app"
open "artifacts/Duxel Gallery.app"
```

## 화면 만들기

[공통 위젯 프로젝트](widget-sets.ko.md#앱에-넣을-테마-선택하기)에서 macOS를 대상으로 지정하면 `Duxel.MacOS.App`과 `Duxel.LiquidGlass`가 함께 선택됩니다. 직접 참조할 때는 두 패키지의 버전을 맞추세요. .NET 8~11을 지원하며 앱의 메인 스레드에서 창을 엽니다.

~~~csharp
using Duxel.App;
using Duxel.Core;

var enabled = new UiState<bool>(true);
using var view = Dux.Column(new(Spacing: 8, MainAxisSize: UiMainAxisSize.Min),
    Widget.Text("Profile"),
    Widget.Switch("Notifications", enabled.Binding));
DuxelApp.Run(DuxelApp.Options(view, "Settings", 480, 300));
~~~

[YAML](dsl.ko.md#공통-위젯으로-시작하기)에서는 `Switch`와 `Column`을 바로 사용합니다. macOS 전용 옵션을 쓰려면 [설정 화면](../samples/Duxel.Gallery/YamlExamples/GalleryDeskAppearance.duxel)처럼 `using: [Glass]`를 추가하거나 `Glass.Provider`처럼 이름을 명시하세요. C#에서는 `Duxel.LiquidGlass`의 `Glass.Provider`가 시스템 모드를 따릅니다. 두 번째 인수에 `GlassTheme.Light`나 `GlassTheme.Dark`를 넘겨 부분적으로 바꾸거나, `Glass.DynamicProvider`에 테마 바인딩을 연결하세요. 대비 증가와 투명도 줄이기 설정을 반영합니다.

Liquid Glass 위젯은 기본적으로 Duxel이 그립니다. macOS에서는 Core Text로 글자를 배치하고 Metal로 화면과 효과를 그리며 도형과 글자를 Core Animation 레이어로 합성합니다. 위젯의 일부가 잘리거나 다른 요소가 위를 덮을 때, 텍스처에서 직접 픽셀을 읽을 때는 위젯 전체를 Metal로 그릴 수 있습니다.

Mac 갤러리의 **설정 → Liquid Glass 위젯 그리기**에서 **AppKit**을 선택하고 **적용**을 누르면 시스템 컨트롤을 써 볼 수 있습니다. 앱에서는 `Glass.Provider`의 두 번째 인수로 `GlassTheme.System with { ControlRenderer = GlassControlRenderer.AppKit }`을 전달하세요. 안쪽에서 그리기 방식을 따로 지정하지 않으면 바깥쪽 설정을 따릅니다. 공통 위젯과 이벤트, 데이터 바인딩은 그대로 유지됩니다. 표준 버튼, 스위치, 체크 상자, 라디오 버튼, 분할 컨트롤, 슬라이더, 진행 표시줄 등은 AppKit으로 그릴 수 있습니다. 입력란과 콤보 상자는 테두리와 펼침 버튼만 시스템에 맡깁니다. 사용자 지정 스타일이나 지원하지 않는 크기, 다른 운영체제에서는 Duxel이 직접 그릴 수 있습니다. 텍스트 편집과 선택은 Duxel이 담당합니다.

현재 AppKit 호스트는 시스템 제목 표시줄이 있는 독립 창을 지원합니다. 사용자 지정 제목 표시줄, 소유 창에 종속된 창, 화면 캡처 제외, 트레이 아이콘은 지원하지 않습니다.

## 게임에서 시점 조작과 깊이 검사하기

`Window.RelativePointer`에 `UiRelativePointer`를 연결하고, 플레이어가 시점을 조작하는 동안 `Enabled`를 켜세요. 활성 창 안에서 마우스 오른쪽 버튼을 누르면 화면 가장자리에 걸리지 않고 시점을 돌릴 수 있습니다. 매 프레임 `Read(out bool cancelled)`를 한 번 호출해 이동량을 읽습니다. 버튼을 놓으면 커서가 다시 나타납니다. 다른 창으로 전환하거나 `Enabled`를 끄면 아직 읽지 않은 이동량도 사라집니다.

Metal은 연속된 메시 레이어의 깊이 범위, 뷰·투영 행렬, 뷰포트, 클리핑 영역과 이동량이 같으면 깊이 값을 공유합니다. 새 그림자 맵이나 조명 격자가 필요하거나 후처리 효과를 적용할 때는 별도로 그립니다. 하늘처럼 깊이를 따로 처리할 때는 `DepthScopeId`를 다르게 지정하세요.

주사율이 고정된 모니터에서 3D 게임을 실행할 때 `Window.VSync`와 `Renderer.CollectFrameMetrics`를 켜면 Metal이 화면 표시 지연을 줄이도록 대기열을 조절합니다. GPU가 매번 다음 화면 갱신 전에 충분히 일찍 작업을 마치면 화면 표시용 버퍼를 3개에서 2개로 줄입니다. GPU 처리 시간이 늘거나 화면 갱신을 여러 차례 놓치거나 창 크기가 바뀌면 다시 3개를 씁니다. 주사율이 일정하지 않거나 확인할 수 없으면 기본 설정을 유지합니다. `MaxFramesInFlight`를 1로 지정하면 버퍼 2개를 계속 씁니다.

버퍼 3개를 쓰면 화면이 두 번 갱신되고 나서야 앞서 제출한 프레임이 보일 때가 있습니다. 이런 지연이 계속되면 Duxel은 Metal이 보고한 표시 시각을 기준으로 다음 버퍼를 받기 전에 잠시 기다립니다. 게임이 화면을 드물게 갱신하거나 GPU 처리 시간이 한 주기에 가까워지면 추가로 기다리지 않습니다.

사용하는 Mac에서 표시 지연과 전력 사용량을 비교하려면 게임을 실행하기 전에 `DUXEL_METAL_ALIGN=0`을 설정하세요. 버퍼 수는 계속 조절하되 타이머로 기다리는 기능만 끕니다. 타이머에 오류가 생겨도 Metal이 버퍼를 제공하는 대로 화면을 계속 그립니다.

저장소 루트에서 다음 명령을 실행하세요. 마우스 입력을 검사하는 동안에는 검사 창을 활성 상태로 유지하세요. 두 번째와 세 번째 명령은 프레임 타이머를 검사합니다. 또 메시 그리기를 미리 준비하는 기능을 켜고 끈 상태에서 가까운 물체가 먼 물체를 가리는지, 깊이를 분리한 화면과 후처리 효과가 제대로 표시되는지 검사합니다. 마지막 명령은 Core Text가 비트맵 메모리를 재사용할 때 앞서 그린 글자의 픽셀이 그대로 유지되는지 확인합니다.

```bash
bash run-gallery-macos.sh --verify-relative-pointer
DUXEL_METAL_PREPARE_MESHES=1 bash run-gallery-macos.sh --verify-mesh-depth
DUXEL_METAL_PREPARE_MESHES=0 bash run-gallery-macos.sh --verify-mesh-depth
bash run-gallery-macos.sh --verify-text-raster
```

앱을 숨기거나 창을 최소화하면 Duxel은 화면 그리기를 멈춥니다. 스테이지 매니저에서 최소화 버튼을 눌러 창이 작은 미리 보기로 바뀔 때도 마찬가지입니다. 키보드 포커스만 다른 창으로 옮기면 그리기를 계속합니다. 화면을 그릴 수 없을 때도 UI 스레드에서 처리해야 하는 요청은 `DuxelFrameOptions.SurfaceUnavailable`에서 처리하세요. 새 요청이 오면 `DuxelApp.RequestFrame()`을 호출합니다. 창을 복원하면 다시 화면을 그립니다.

`bash run-gallery-macos.sh --verify-hidden-window`는 앱을 숨긴 뒤 요청에 응답하고 화면을 복원하는지, 다시 숨긴 상태에서 종료할 수 있는지 검사합니다. 최소화 방식에 따라 다음 옵션을 사용하세요. 검사 도구는 시스템 설정을 바꾸지 않습니다.

- 스테이지 매니저가 켜져 있으면 `--verify-stage-manager`를 사용하세요. 이 검사는 다른 창으로 포커스를 옮긴 뒤에도 화면을 계속 그리는지 확인하고, 최소화와 복원 전후에 테스트 창이 실제로 차지하는 화면 너비를 비교합니다.
- 창이 Dock으로 내려가는 환경에서는 `--verify-minimized`를 사용하세요. AppKit이 창의 최소화 상태를 확인해야 통과합니다.

## AppKit과 화면 비교하기

macOS 27에서 Xcode 또는 Command Line Tools의 27 SDK를 선택합니다. 앱을 빌드할 때 네이티브 라이브러리와 앱 실행 파일이 참조하는 SDK를 맞춥니다. 먼저 `xcrun --sdk macosx --show-sdk-version`으로 확인하세요. 실제 창이 활성 상태를 유지하도록 두고 저장소 루트에서 아래 명령을 실행하세요.

~~~bash
bash scripts/Test-MacControls.sh artifacts/mac-style
bash scripts/Test-MacControls.sh artifacts/mac-focus --focus
bash scripts/Test-MacControls.sh artifacts/mac-typography --typography
~~~

[검사 스크립트](../scripts/Test-MacControls.sh)는 별도의 [AppKit 창](../tests/Duxel.MacOS.App.Tests/SampleControls.swift)과 [Duxel 화면](../samples/Duxel.Gallery/MacStyleProbe.cs)을 라이트와 다크 모드로 캡처합니다. [비교 도구](../tests/Duxel.MacOS.App.Tests/CompareControls.swift)는 창 활성 상태와 배율, 48개 영역을 확인합니다. 반투명한 가장자리는 검은색 배경과 흰색 배경에 각각 합성한 뒤 채널별로 더 큰 차이를 반영합니다. 비활성 창끼리 비교할 때는 새 출력 폴더를 지정하고 `--inactive`를 붙이세요. 스크립트가 두 테스트 창을 비활성화한 뒤 실제로 두 창이 모두 비활성 상태인지 확인하고 점수를 계산합니다.

기본 검사는 Duxel 창에 그리기 레이어가 있고 AppKit 컨트롤이 없는지 확인합니다. Metal 텍스처를 따로 검사하려면 `--readback`을 붙이세요. `scores.tsv`의 `widgets`는 겹치는 픽셀을 한 번씩만 센 전체 위젯 영역이고, `foreground`는 두 화면의 공통 배경을 뺀 영역입니다. RGB 채널의 절대 차이를 평균한 값을 255로 나누고 1에서 뺀 뒤 백분율로 표시합니다. `exactRGBPercent`는 세 채널 값이 모두 일치하는 픽셀의 비율입니다. 전체와 개별 영역의 RGB 유사도가 각각 99.9% 이상이어야 합니다. `duxel/geometry.tsv`에서 위젯별 위치와 크기 차이(0.001pt 이내), 가장자리 여백(일치), 윤곽이 겹치는 비율과 모서리의 RGB 유사도(각각 99.9% 이상)를 확인하세요.

`--typography`는 맥 한 대에서 같은 갤러리 창을 유지한 채 Duxel과 AppKit으로 번갈아 그립니다. 테스트는 실제 AppKit 컨트롤의 글꼴과 크기를 읽고, Duxel로 그릴 때 해당 컨트롤이 화면에 남아 있지 않은지 확인합니다. 한국어, 영어, 일본어, 중국어 간체로 두 화면 모드에서 각각 체크박스와 스위치의 문구, 일반 버튼과 라디오 버튼, 선택 메뉴, 분할 버튼, 본문, 값에 따라 바뀌는 글자, 페이지 제목을 비교합니다. `Widget.Switch` 페이지에서는 같은 캡처로 상단 스위치 네 개도 검사합니다. 각 스위치 옆 글자가 차지하는 영역과 획의 색을 따로 비교합니다.

언어별 `scores-*.tsv`에서 글자와 상하좌우 경계 사이의 여백을 비교하세요. 배경과 RGB 채널 중 하나라도 80단계 넘게 차이 나는 픽셀로 글자 영역을 정합니다. 네 변의 여백이 모두 같고 문구 영역의 RGB 유사도(`captionRGB`)가 99.9% 이상이어야 통과합니다. 두 화면의 글자를 모두 감싸는 최소 사각형의 RGB 유사도(`inkRGB`)에도 같은 기준을 적용합니다. `exactRGB`는 세 채널이 모두 같은 픽셀의 비율입니다. 이 결과는 정지한 글자에 대한 측정값입니다.

다른 옵션 없이 `--focus`를 붙이면 `Widget.TextField`, `Widget.Text`, 위젯 테마 비교 페이지의 입력란을 별도 AppKit 창의 입력란과 비교합니다. 두 창을 같은 모니터에 두세요. 갤러리는 밝은 모드와 어두운 모드에서 입력란을 선택하기 전, 선택 직후, 한글을 입력한 직후, 포커스를 다른 곳으로 옮긴 뒤의 화면을 캡처합니다.

`scores.tsv`에서 각 페이지의 선택 직후(`focus`)와 입력 직후(`type`) 결과를 따로 확인할 수 있습니다. 두 경우 모두 네 변의 여백이 같아야 합니다. 두 테두리가 겹치는 비율(교집합을 합집합으로 나눈 값)과 테두리 전체 및 모서리의 RGB 유사도가 각각 99.9% 이상이어야 통과합니다. 글자와 깜박이는 커서는 검사에서 제외합니다. `exactRGB` 열에는 세 채널 값이 모두 같은 픽셀의 비율을 따로 표시합니다. 포커스를 옮긴 뒤에는 입력란 바깥의 모든 픽셀이 원래 색으로 돌아와야 합니다.

움직임은 두 위젯을 같은 화면에 나란히 띄우고 녹화해 비교합니다. 녹화하는 앱에 화면 기록 권한을 허용하세요. 밝은 모드도 새 폴더를 지정하고 마지막 인수를 `light`로 바꿔 검사합니다.

~~~bash
DUXEL_MOTION_DISPLAY=1 DUXEL_MOTION_PAIR=1 bash run-gallery-macos.sh --verify-motion artifacts/mac-motion-dark dark
dotnet run --file tests/Duxel.MacOS.App.Tests/CompareMotion.cs -- artifacts/mac-motion-dark
~~~

두 번 모두 실행 스크립트로 빌드한 앱을 사용하세요. macOS에서는 실행 파일에 기록된 SDK 버전에 따라 AppKit 슬라이더의 배치가 달라질 수 있습니다. DLL을 `dotnet`으로 바로 실행하면 앱 실행 파일과 다른 SDK가 적용될 수 있습니다.

비교 명령 끝에 `--timeline artifacts/motion.tsv`를 붙이면 스위치, 유리 버튼, 슬라이더가 바뀌는 시점을 양쪽에서 각각 기록합니다. 새 파일 경로를 지정하세요. 시간은 누른 순간부터 밀리초 단위로 잽니다. `solidCenter`와 `solidWidthPt`는 스위치 손잡이에서 흰 부분의 중심과 너비를 포인트 단위로 나타냅니다. 손잡이가 투명해지면 값을 비워 둡니다. `accentEnd`는 슬라이더에서 강조색이 보이는 끝점입니다. RGB 값과 가장자리 밝기는 정해진 위치에서 측정합니다. 이 기록은 비교 점수에 영향을 주지 않습니다. 녹화 폴더의 `display.tsv`에는 ScreenCaptureKit이 온전한 프레임을 전달할 때마다 해당 프레임이 표시된 시각을 초 단위로 기록합니다. 위젯이 그대로인 프레임도 포함합니다.

[CompareMotion.cs](../tests/Duxel.MacOS.App.Tests/CompareMotion.cs)는 누르기, 놓기, 끌기 등 열 가지 동작을 비교합니다. 양쪽 중 한 곳이라도 바뀐 픽셀을 대상으로 각 프레임이 실제로 표시된 시간만큼 가중치를 줍니다. 두 위젯 사이의 시간 차이를 유지하고 동작이 끝난 뒤의 대기 시간은 뺍니다. 정지 화면과 별개로 각 동작이 99.9% 이상이어야 통과합니다. 별도로 녹화한 두 폴더를 비교 도구에 전달하면 두 녹화의 AppKit 기준 화면끼리 비교해 반복 측정 편차를 확인할 수 있습니다.

기본 누름 시간은 120ms입니다. 녹화 명령 앞에 `DUXEL_MOTION_PRESS_MS=60`을 붙이면 짧게 누르는 동작을 확인할 수 있습니다. 값을 `240`, `510`으로 바꿔 가며 각각 다른 폴더에 녹화하세요. 240ms 녹화에서는 스위치를 켤 때와 끌 때 손잡이가 떠오른 뒤 옆으로 움직이기 시작하는 시점을 비교해 보세요. 40~800ms 사이의 정수를 지정할 수 있습니다. 너무 짧게 눌러 화면이 바뀌기 전에 손을 떼면 검사 도구가 불완전한 녹화로 판단해 비교를 중단합니다. 슬라이더를 끌 때는 누르고 있는 시간에 이동 시간이 더해집니다. 두 녹화를 비교할 때는 누른 순간부터 놓을 때까지 걸린 시간이 20ms 넘게 차이 나면 검사를 중단합니다.

- `motionRGB`가 각 동작의 통과 기준입니다. 어느 한쪽에서라도 누르기 전과 비교해 RGB 중 한 채널이 4 이상 바뀐 픽셀을 대상으로 채널별 평균 절대 오차를 계산합니다.
- `exactRGB`는 그중 세 채널 값이 모두 일치하는 비율입니다. `motionIoU`는 어느 한쪽이라도 바뀐 영역에서 양쪽이 함께 바뀐 영역이 차지하는 비율입니다. 두 값에도 각 화면을 표시한 시간을 반영합니다.

## 입력과 렌더링 검사하기

실행할 때마다 새 출력 폴더를 지정합니다. 키보드와 포커스, 실제 화면 표시를 확인하려면 Mac의 잠금을 풀고 갤러리 창을 활성화하세요. 검증용 빌드에서만 동작하는 입력 도구가 갤러리의 AppKit 창에 이벤트를 보냅니다.

```bash
bash run-gallery-macos.sh --verify artifacts/mac-pages
bash run-gallery-macos.sh --verify-input artifacts/mac-input
bash run-gallery-macos.sh --verify-input artifacts/mac-themes shared settings editor renderers fields
bash run-gallery-macos.sh --verify-input artifacts/mac-sidebar sidebar
bash run-gallery-macos.sh --verify-input artifacts/mac-captions captions
DUXEL_VERIFY_APPKIT=1 bash run-gallery-macos.sh --verify-input artifacts/mac-captions-native captions
bash run-gallery-macos.sh --verify-input artifacts/mac-updates repaints
DUXEL_VERIFY_APPKIT=1 bash run-gallery-macos.sh --verify-input artifacts/mac-updates-native repaints
bash run-gallery-macos.sh --record-preview artifacts/mac-theme-preview themes
bash run-gallery-macos.sh --record-preview artifacts/mac-sidebar-preview sidebar
bash run-gallery-macos.sh --verify-input artifacts/mac-responses responses rapid
bash run-gallery-macos.sh --verify-input artifacts/mac-outcomes outcomes
DUXEL_GALLERY_CONTINUOUS=0 bash run-gallery-macos.sh --verify-input artifacts/mac-workflows idle workflows
bash run-gallery-macos.sh --verify-panels artifacts/mac-panels
bash run-gallery-macos.sh --exercise-pages artifacts/mac-controls
bash run-gallery-macos.sh --exercise-variants artifacts/mac-variants
bash run-gallery-macos.sh --benchmark artifacts/mac-bench Button 'Windmill Hill' scroll theme glass-on glass-off 'Windpost 3D' 'macOS / Appearance'
```

페이지 검사는 각 화면의 프레임이 제출됐는지 확인합니다. 입력 검사는 확인하려는 동작에 따라 골라서 실행하세요.

- `repaints`는 수직 동기화와 갱신 영역 표시를 각각 켜고 끈 상태에서 스위치, 체크박스, 라디오 버튼, 슬라이더, 분할 컨트롤을 조작합니다. `repaints.csv`의 `pixels`는 바뀐 레이어와 그림자 범위의 추정치를 포함한 갱신 영역의 픽셀 수입니다. `draws`는 Metal 그리기 호출 횟수입니다. 위젯의 레이어만 바뀌면 배경을 그대로 쓸 수 있어 갱신 영역이 있어도 그리기 횟수는 0일 수 있습니다. 화면 표시를 위한 복사와 시스템의 합성 비용은 별도입니다. 아래 픽셀 비교용 빌드는 비교할 화면을 한 번 더 그리므로 따로 실행하세요.
- `sidebar`는 세 테마에서 휠 입력, 작은 단위의 연속 입력과 스크롤바 끌기를 검사합니다. 공통 위젯의 Liquid Glass 입력란 세 곳에서 클릭 전, 클릭 후, 입력 후, 포커스를 옮긴 뒤의 화면도 저장합니다.
- `captions`는 갤러리 체크박스에서 네모 칸과 옆 글자를 각각 눌러 선택하고 해제합니다. 누른 화면과 놓은 화면을 매번 확인하고, ScreenCaptureKit으로 기록한 각 프레임에서 글자 영역의 RGB 값을 누르기 전과 비교합니다. 화면 갱신 시점마다 글자나 시스템 컨트롤의 위치와 크기도 확인합니다. 기본값은 창 캡처입니다. 디스플레이에 표시된 결과를 확인하려면 창 전체가 한 화면에 들어오도록 배치하고 `DUXEL_MOTION_DISPLAY=1`을 지정하세요. 두 방식 모두 시험 창의 해당 줄만 파일에 저장합니다.
- `--verify-input`은 카운터 값, 선택 상태, 글자 조합, 파일 대화 상자 취소, 창 크기를 바꾼 후의 YAML 편집을 확인합니다. 복사·잘라내기·붙여넣기에는 검증용 클립보드를 사용합니다. 마우스 옆면의 두 버튼을 AppKit에서 3번과 4번으로 인식하면 예제와 API 레퍼런스, 예제와 YAML 편집기 사이를 오갈 수 있습니다. 이 동작만 검사하려면 `--verify-input artifacts/mac-history history`를 사용하세요.
- `shared settings editor`는 공통 위젯 조작, 테마 변경, 갤러리 설정 취소와 저장, 화면을 다시 열었을 때의 설정 복원, YAML 편집을 확인합니다. 검사용 설정은 사용자 설정과 별도로 저장합니다.
- `--record-preview <폴더> themes`를 실행하면 YAML 편집기에서 스위치의 문구를 수정한 다음 세 테마를 차례로 적용합니다. 수정한 문구와 스위치 값이 유지되는지 검사하고, 갤러리 창만 PNG로 캡처합니다. 프레임별 경과 시간은 `frames.tsv`에 밀리초 단위로 기록합니다.
- `--record-preview <폴더> sidebar`는 Liquid Glass 사이드 메뉴를 내렸다가 올린 뒤 `Widget.Text` 입력란에서 한글을 입력하고 검색창으로 초점을 옮깁니다. 화면을 저장하는 동안에는 프레임 간격이 달라질 수 있어 속도 측정에는 `--benchmark`를 사용합니다.
- 비밀번호 입력란 네 개만 검사하려면 `--verify-input artifacts/mac-secure secure`를 사용하세요. 임시 문자열을 입력해 복사가 차단되는지 확인합니다. 글자를 표시하고 숨기고 지울 때 입력란에 그려진 픽셀을 메모리에서 비교합니다.
- `--exercise-pages`와 `--exercise-variants`는 첫 화면과 다른 탭, 스크롤하면 보이는 영역에서 컨트롤을 조작합니다. 두 검사에서는 비밀번호 입력란, 파일 대화 상자, 외부 공휴일 조회를 건너뜁니다. `events.tsv`와 `variants.tsv`의 `result` 열에는 조작 직후 대상의 변화를, `observation` 열에는 팝업 열림 등 추가 변화를 기록합니다. `delivered`만 기록된 경우에는 입력 전달까지만 확인한 것입니다.
- `idle`은 연속 갱신을 멈추고 세 차례 대기한 뒤 매번 클릭을 한 번씩 보냅니다. 클릭을 보낸 후 다음 UI 프레임이 처리될 때까지 걸린 시간과 카운터 변경을 확인하기까지 걸린 시간을 기록합니다. 모니터에 표시되는 시간은 포함하지 않습니다.
- `workflows`는 문의함 예제, 이메일 입력 검증, 카드 안의 버튼, 탐색 서랍과 색상 선택기를 검사합니다. 문의와 이메일 예제는 서버에 연결하지 않습니다. 색상 선택기에서는 활성 창이 드래그를 받아들이고 비활성 창이 드래그를 무시하는지 확인합니다.
- `outcomes`는 다른 곳에 표시되는 결과를 확인합니다. 복사 매수를 바꾸고, 아코디언 항목을 이동하고, 실패한 전송을 다시 시도합니다. 또 가상 목록과 그리드에서 수정한 값이 화면 밖으로 나갔다가 돌아온 뒤에도 남는지 확인합니다. 전송은 갤러리 안에서만 재현합니다.
- `rapid`는 버튼을 누른 채 포인터를 밖으로 옮겨 놓았을 때 클릭이 취소되는지 확인합니다. 이어서 화면이 갱신되기를 기다리지 않고 버튼을 열 번씩 열 묶음으로 누릅니다. 묶음마다 카운터를 확인하고 마지막에는 100회가 표시되는지 검사합니다.
- `responses`를 지정하면 클릭하거나 끈 뒤에 어떤 변화가 생겼는지 따로 검사합니다. 새로고침 요청 횟수와 진행 상태, 선택한 값, 대화 상자와 하위 메뉴가 열리고 닫히는지 확인합니다. ‘밀어서 끄기’는 창이 활성 상태이면 실행되고 비활성 상태이면 취소되는지 확인합니다. 어떤 동작을 검사했는지는 기록에서 확인할 수 있습니다. 새로고침을 검사할 때는 창 크기를 일시적으로 1,750 × 1,120포인트로 바꿉니다.

아래 검사는 유리 카드의 흐림 효과를 바꾸고 색상 슬라이더를 끌 때 부분 렌더링과 전체 렌더링의 픽셀을 비교합니다. 같은 명령을 두 번 그려 색상 채널 하나라도 다르면 검사를 중단합니다. 특히 2배율에서 크기가 다른 카드가 겹치는 부분과 슬라이더 막대의 가장자리를 확인하세요. 픽셀을 읽어 오는 동안 GPU를 기다리므로 이 실행의 FPS는 성능 측정에서 제외합니다.

```bash
MTL_DEBUG_LAYER=1 DUXEL_GALLERY_CONTINUOUS=1 dotnet run \
  --project samples/Duxel.Gallery.MacOS -c Release -f net11.0 \
  -p:DuxelGalleryVerification=true -p:DuxelMacInputTests=true -p:DuxelMetalValidation=true \
  -- --exercise-variants artifacts/mac-glass 'Liquid Glass / Card' 'Liquid Glass / RangeSlider'
```

**UI FPS**는 입력 대기 시간을 빼고 앱이 1초 동안 처리한 프레임 수입니다. **Metal FPS**는 Metal이 [프레임을 표시했다고 보고한 횟수](https://developer.apple.com/documentation/metal/mtldrawable/presentedtime)를 실제 경과 시간(초)으로 나눈 값입니다. 아직 측정값이 없으면 대시가 표시됩니다. [수직 동기화](https://developer.apple.com/documentation/quartzcore/cametallayer/displaysyncenabled)를 끄면 모니터가 화면을 한 번 갱신하는 동안 Metal은 여러 프레임을 표시할 수 있어 이 수치가 모니터 주사율을 넘기도 합니다. 정지 화면은 새 프레임 없이도 유지됩니다. **P**는 제출한 프레임의 누적 개수입니다. 처리량은 V-Sync와 이벤트 대기 모드를 끄고 같은 애니메이션, 같은 프레임 버퍼 크기와 샘플 수로 비교하세요. `glass-on`과 `glass-off`에서는 Frost 패널 뒤로 같은 색 띠를 움직이며 유리 효과를 켰을 때와 껐을 때를 비교합니다. 벤치마크는 장면마다 1.5초 동안 준비한 뒤 3초 동안 기록합니다. 수직 동기화를 켜고 측정하려면 `DUXEL_BENCH_VSYNC=1`을 지정합니다.

<img src="samples/Duxel.Gallery/Assets/Brand/duxel-mark.svg" width="72" height="72" alt="Duxel 로고">

# Duxel · Windows와 Linux용 C# 크로스플랫폼 데스크톱 UI

**C# / .NET**과 **Vulkan**으로 **Windows·Linux 데스크톱 앱**을 만듭니다. Fluent 2, Material 3 또는 Dux 공통 위젯을 선택해 YAML이나 C#으로 화면을 작성하고, 두 운영체제에서 같은 화면과 상태 코드를 씁니다.

[English](README.md) · [문서](docs/README.ko.md) · [예제](docs/fba-run-samples.ko.md) · [버전 이력](docs/version-history.ko.md)

## 위젯 세트 선택하기

Duxel 0.4.349부터 Fluent 2와 Material 3를 각각 별도 NuGet 패키지로 제공합니다. Fluent 위젯과 아이콘 글꼴을 쓰려면 `Duxel.Fluent2`를, Material 위젯과 밝은·어두운·사용자 지정 테마를 쓰려면 `Duxel.Material3`를 참조하세요. `Duxel.FluentDsl`을 추가하면 두 세트 모두 YAML에서 사용할 수 있습니다. [패키지와 실행 예제](docs/widget-sets.ko.md)

갤러리에서 개별 Material 3 위젯과 필터 종합 예제를 실행하고 C#·YAML 예제를 볼 수 있습니다. 지원 목록은 AndroidX Compose Material 3 1.5.0을 기준으로 삼으며, 위젯별 변형과 동작의 검증 상태를 정리합니다. [Material 3 지원 목록](docs/material3-coverage.ko.md)

## Fluent 2 YAML로 앱 시작하기

**YAML 화면 하나와 C# 파일 하나로 데스크톱 앱을 만듭니다.** Duxel은 빌드할 때 화면을 Fluent 2 위젯 호출로 바꿉니다. YAML의 바인딩으로 타입이 정해진 `Note` 상태가 생기고, C# 버튼 동작에서 그 값을 읽습니다.

| 변경 전 · Quick note | 변경 후 · Release note |
| --- | --- |
| ![test를 입력한 Windows의 Quick Note 화면](docs/images/fluent-dsl-quick-note.jpg) | ![Hot Reload 뒤에도 입력값과 미리 보기가 남아 있는 Release note 화면](docs/images/fluent-dsl-quick-note-reload.jpg) |

### [QuickNote.duxel](samples/fba/fluent_dsl_quickstart/QuickNote.duxel)

~~~yaml
schema: 1
screen: QuickNote
using: [Fluent, Dux]
state:
  Status: "Enter a note to preview it."
view:
  ScrollView:
    Padding:
      all: 8
      Column:
        - spacing: 12
        - Text: { text: "Quick note", style: Title2 }
        - Input: { label: "Note", value: { bind: Note } }
        - Button: { label: "Preview note", onClick: Preview }
        - Text: { text: { read: Status } }
~~~

### [app.cs](samples/fba/fluent_dsl_quickstart/app.cs)

~~~csharp
#!/usr/bin/env dotnet
#:package Duxel.FluentDsl@0.4.349
#:package Duxel.Fluent2@0.4.349

using Duxel.App;
using Duxel.Generated.Views;

using var note = QuickNoteView.Create(
    onPreview: state => state.Status.Value = string.IsNullOrWhiteSpace(state.Note.Value)
        ? "Enter a note first."
        : $"Preview: {state.Note.Value.Trim()}",
    requestFrame: DuxelApp.RequestFrame);

FluentDslHost.Run(DuxelApp.Options(note.View, title: "Duxel Quick Note", width: 440, height: 260), args);
~~~

.NET 11 SDK를 설치하고 저장소 루트에서 앱을 실행합니다. [NuGet 패키지](https://www.nuget.org/packages/Duxel.FluentDsl)가 `app.cs` 옆의 `.duxel` 파일을 찾고 운영체제에 맞는 호스트를 선택합니다. Linux에서 글꼴을 지정하는 방법은 [실행 안내](docs/fluent-dsl.ko.md#quick-note-실행)를 참고하세요.

~~~sh
dotnet run --file samples/fba/fluent_dsl_quickstart/app.cs
~~~

이 예제는 YAML 컴파일러와 Fluent 2의 버전을 맞춰 참조합니다. [새 버전 가져오기](docs/fluent-dsl.ko.md#최신-패키지-사용)

### GitHub에서 Quick Note 실행

.NET 11 SDK를 설치하고 Vulkan을 쓸 수 있는 데스크톱에서 운영체제에 맞는 명령을 터미널에 붙여 넣으세요. GitHub의 같은 커밋에서 `app.cs`와 `QuickNote.duxel`을 새 임시 폴더에 내려받아 Quick Note를 엽니다.

<details>
<summary>Windows · PowerShell</summary>

~~~powershell
& {
    $ErrorActionPreference = 'Stop'
    $commit = (Invoke-RestMethod 'https://api.github.com/repos/dimohy/Duxel/commits/main').sha
    $source = "https://raw.githubusercontent.com/dimohy/Duxel/$commit/samples/fba/fluent_dsl_quickstart"
    $folder = Join-Path ([IO.Path]::GetTempPath()) "duxel-quick-note-$([guid]::NewGuid())"
    New-Item -ItemType Directory -Path $folder | Out-Null
    foreach ($file in 'app.cs', 'QuickNote.duxel') {
        Invoke-WebRequest "$source/$file" -UseBasicParsing -OutFile (Join-Path $folder $file)
    }
    dotnet run --file (Join-Path $folder 'app.cs')
}
~~~

</details>

<details>
<summary>Linux · Bash</summary>

~~~bash
(
    set -e
    commit=$(curl -fsSL -H 'Accept: application/vnd.github.sha' \
        https://api.github.com/repos/dimohy/Duxel/commits/main)
    source="https://raw.githubusercontent.com/dimohy/Duxel/$commit/samples/fba/fluent_dsl_quickstart"
    folder=$(mktemp -d "${TMPDIR:-/tmp}/duxel-quick-note.XXXXXXXX")
    curl -fsSL "$source/app.cs" -o "$folder/app.cs"
    curl -fsSL "$source/QuickNote.duxel" -o "$folder/QuickNote.duxel"
    dotnet run --file "$folder/app.cs" -- "$(fc-match -f '%{file}' sans-serif)"
)
~~~

</details>

### dotnet watch로 실행 중인 화면 바꾸기

아래 명령으로 앱을 켠 뒤 `test`를 입력하고 **Preview note**를 누릅니다. 창을 열어 둔 채로 YAML의 두 줄을 아래처럼 바꾸고 저장합니다.

~~~sh
dotnet watch --file samples/fba/fluent_dsl_quickstart/app.cs
~~~

~~~diff
-        - spacing: 12
+        - spacing: 20
-        - Text: { text: "Quick note", style: Title2 }
+        - Text: { text: "Release note", style: Title2 }
~~~

같은 창에서 제목이 바뀌고 간격이 넓어집니다. 입력한 글과 미리 보기에 표시한 값은 그대로 남습니다.

[설치, YAML 문법, 화면 6개가 있는 예제](docs/fluent-dsl.ko.md)

## 왜 Duxel인가?

Windows와 Linux에서 같은 C#과 Fluent 2 UI를 쓰고 싶거나, 파일 기반 앱으로 작은 도구를 빠르게 만들고 싶다면 Duxel이 잘 맞습니다. 한 창에서 위젯과 Vulkan으로 직접 그린 화면을 함께 쓸 수 있습니다. WPF는 Windows XAML 개발 도구가 잘 갖춰져 있고, Avalonia는 여러 플랫폼에서 XAML을 쓰면서 macOS·모바일·웹까지 지원합니다. [프레임워크 비교와 출처](docs/desktop-comparison.ko.md)

### 고속 Vulkan 렌더링

Duxel은 Vulkan으로 한 창에서 위젯과 움직이는 2D 화면을 그립니다. GeForce RTX 5070 Ti Laptop GPU를 사용한 Windows x64 실험에서는 **움직이는 다각형 5,000개**를 GPU에서 시뮬레이션하고 1920 × 1080 프레임버퍼에 그렸습니다. VSync를 끈 세 번의 실행에서 **초당 3,697~3,778회** UI 프레임을 시작했습니다. 프레임 시작 간격은 세 실행의 P95 중앙값이 **0.42 ms**였습니다. 이 수치는 해당 작업의 앱 처리량입니다. 모니터 주사율은 별도의 지표입니다. [렌더링 실측과 재현 방법](docs/desktop-comparison.ko.md#vulkan-렌더링-실험)

![움직이는 다각형 5,000개와 GPU 시뮬레이션이 표시된 Duxel 렌더링 테스트](docs/images/duxel-polygon-render-benchmark.jpg)

### Windows 시작 시간

현재 소스 빌드의 Gallery는 `DuxelFrameOptions.PrepareFirstFrameDuringStartup`을 켜서 Vulkan을 초기화하는 동안 첫 화면을 구성합니다. 앱에서도 그래픽 초기화가 끝나기 전에 화면 콜백을 실행할 수 있다면 이 옵션을 켤 수 있습니다. 화면 구성을 앞당길 때는 전체 글꼴 아틀라스를 사용하며, 투영 글리프에 GPU의 샘플 수 정보가 필요하면 장치가 준비될 때까지 기다립니다.

RTX 5070 Ti Laptop GPU를 탑재한 Windows x64 PC에서 프로세스 시작 후 Gallery 탐색 메뉴의 글자가 화면에 보이기까지 걸린 시간의 중앙값은 0.4.3의 1,001ms에서 738ms로 줄었습니다. P90은 1,019ms에서 780ms로 줄었습니다. .NET 11 Release 빌드를 각각 두 번 예열하고 순서를 바꿔 가며 15회씩 측정했습니다. 별도의 Vulkan API 추적에서는 첫 프레임을 표시하기 전 GPU 메모리 속성 조회가 109회에서 1회로 줄었습니다.

Duxel 0.4.2는 창과 UI를 준비하는 동안 Vulkan을 함께 초기화하고, 첫 프레임을 그리면 바로 창을 표시합니다. Vulkan 확장 기능과 파이프라인 캐시를 불러올 때 중복 작업도 줄였습니다.

| 런타임을 포함한 배포 방식 | Duxel 0.4.2 P50 / P90 | Avalonia 소스 빌드 P50 / P90 |
| --- | ---: | ---: |
| NativeAOT | **257 / 284 ms** | 278 / 314 ms |
| 관리 코드 | **428 / 452 ms** | 640 / 683 ms |

첫 화면이 표시되기까지 걸린 시간의 중앙값은 Duxel이 Avalonia보다 **NativeAOT에서 7.5%, 관리 코드에서 33.1% 짧았습니다.** Windows x64 PC 한 대에서 .NET SDK 11.0.100으로 빌드한 두 앱을 비교했습니다. 두 앱은 360 × 180 창에 같은 표식을 그렸으며, 배포 방식마다 두 번 예열한 뒤 15회 측정했습니다. [측정 방법, 원본 기록과 이전 배포 크기](docs/desktop-comparison.ko.md#042의-windows-시작-시간) · [NativeAOT 용량 줄이기](docs/native-aot.ko.md)

## AI 에이전트에 Duxel 알려 주기

웹을 읽을 수 있는 에이전트에게 [Duxel 문서 색인 `llms.txt`](https://raw.githubusercontent.com/dimohy/Duxel/main/llms.txt)를 전달하세요. 색인에서 가이드와 실행 예제의 원문을 바로 열 수 있습니다. 저장소를 열고 수정하는 에이전트는 [`AGENTS.md`](AGENTS.md)에서 빌드와 테스트 방법을 확인합니다. [AI 에이전트 안내와 API 소스 위치](docs/duxel-agent-reference.ko.md)

## Duxel Gallery 0.4.349 실행하기

[.NET 11 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/11.0)와 Vulkan을 사용할 수 있는 그래픽 환경이 필요합니다. Gallery에서 컨트롤, 레이아웃, 이미지, SVG, Markdown을 직접 써 보고 C# 코드를 복사할 수 있습니다.

### Windows에서 시작하기

아래 한 줄을 PowerShell에 붙여넣으면 갤러리를 내려받아 실행합니다.

~~~powershell
curl.exe --fail-early -fsSLO https://github.com/dimohy/Duxel/releases/download/v0.4.349/duxel_gallery.cs -fsSLO https://github.com/dimohy/Duxel/releases/download/v0.4.349/duxel-gallery.nuget.config; if ($LASTEXITCODE -eq 0) { dotnet restore duxel_gallery.cs --configfile duxel-gallery.nuget.config --force-evaluate --no-http-cache; if ($LASTEXITCODE -eq 0) { dotnet run --file duxel_gallery.cs --no-restore } }
~~~

### Linux에서 시작하기

Linux의 Bash에서 실행합니다. X11/Xwayland와 Vulkan이 준비된 WSLg에서도 실행할 수 있습니다. [Linux 설치 안내](docs/linux-platform.ko.md)

~~~bash
curl --fail-early -fsSLO https://github.com/dimohy/Duxel/releases/download/v0.4.349/duxel_gallery_linux.cs -fsSLO https://github.com/dimohy/Duxel/releases/download/v0.4.349/duxel-gallery.nuget.config && dotnet restore duxel_gallery_linux.cs --configfile duxel-gallery.nuget.config --force-evaluate --no-http-cache && dotnet run --file duxel_gallery_linux.cs --no-restore
~~~

| Windows | Linux · Ubuntu 24.04, WSLg |
| --- | --- |
| ![Windows Gallery의 SizedBox 예제와 C# 코드](docs/images/duxel-0.4.0-gallery.png) | ![Ubuntu 24.04 WSLg에서 실행한 Linux Gallery 개요](docs/images/duxel-0.4.0-gallery-linux.png) |

이 저장소의 라이브러리와 두 Gallery 프로젝트는 **.NET 8·9·10·11**을 대상으로 빌드합니다. 원하는 런타임을 골라 실행하는 방법은 [Gallery 사용법](docs/gallery-navigation.ko.md)에 있습니다. 위 다운로드 명령은 0.4.349 파일 기반 앱을 사용합니다.

Windows 개발 환경에서는 `./run-gallery.ps1`로 Windows 창을, `./run-gallery-linux.ps1`로 WSLg의 Ubuntu 창을 엽니다. 두 실행기 모두 스크립트가 있는 저장소의 소스를 사용합니다. 기본 개발 경로는 저장소 루트의 `main`이며, 아직 커밋하지 않은 변경도 빌드에 반영합니다. 빌드 입력과 산출물이 그대로면 기존 Windows 빌드나 Linux 게시본으로 바로 실행합니다. 입력이 달라지거나 산출물이 없으면 컴파일 진행과 결과를 표시합니다. 창마다 사용한 임시 실행 사본은 종료할 때 정리합니다. 경로와 실행 진단을 자세히 보려면 `-Verbose`를 붙입니다. 특정 체크아웃은 `-SourceRoot`로 지정할 수 있습니다.

특정 화면을 지정한 순서로 검사하려면 Windows에서 `./run-gallery.ps1 -VerifyPages @('Moonlake', 'Sprite throughput')`를 실행합니다. WSLg에서는 `./run-gallery-linux.ps1 -Managed -SampleArguments @('--verify-pages', 'artifacts/gallery-page-check', 'Moonlake', 'Sprite throughput')`를 실행합니다. 매번 새 결과 폴더를 사용하세요. `result.json`에는 Vulkan 표시가 끝난 화면과, 중간에 멈췄을 때 표시를 기다리던 화면이 기록됩니다.

연속 렌더링 성능을 재려면 `DUXEL_GALLERY_CONTINUOUS=1`을 설정해 이벤트 대기 모드를 끈 상태로 시작합니다. 갤러리 도구 모음에서도 이 모드를 끌 수 있습니다. 화면 내용이 같은 프레임까지 매번 Vulkan에 표시를 요청하는 비용을 재려면 `DUXEL_VK_PRESENT_REUSE=0`을 함께 설정합니다.

## Fluent 2 앱 예제

계산기, 메모장, 대용량 목록, 움직이는 도형은 Windows와 Linux에서 같은 C# 소스로 실행합니다. [예제별 준비 사항과 실행 명령](docs/fba-run-samples.ko.md)

| 예제 | 이렇게 써 보세요 |
| --- | --- |
| [계산기](samples/fba/duxel_calculator.cs) | 소수 연산을 이어서 하고 0으로 나누었을 때의 표시도 확인합니다. |
| [메모장](docs/fba-run-samples.ko.md#메모장) | 저장소에서 실행해 상단 메뉴로 텍스트 파일을 열고 저장합니다. |
| [대용량 목록](samples/fba/duxel_large_list.cs) | 10만 행을 스크롤하거나 마지막 행으로 바로 이동합니다. 화면에 가까운 행만 위젯으로 만듭니다. |
| [움직이는 도형](samples/fba/duxel_render_motion.cs) | 원의 수를 바꾸면서 같은 창에서 Fluent 2 컨트롤을 조작해 봅니다. |

![10만 항목 중 행 위젯 12개를 생성한 재고 목록 예제 화면](docs/images/duxel-0.4.0-inventory.png)

## NativeAOT로 작은 실행 파일 만들기

Fluent 2 텍스트 컨트롤 하나를 띄우는 최소 앱을 용량 절약 옵션으로 게시한 결과, **Windows x64는 4.85 MB**(.NET 11 대상), **Linux x64는 4.98 MB**(.NET 10 대상)였습니다. 기본 게시 결과와 바이트 단위 실측값, 재현 명령은 [NativeAOT 가이드](docs/native-aot.ko.md)에 있습니다.

## 앱 만들기

- `Dux`로 배치하고 `Fluent`로 컨트롤을 만듭니다. `UiState<T>`를 연결하면 컨트롤끼리 값을 공유할 수 있습니다.
- Windows 또는 Linux 호스트를 프로젝트에서 참조하거나 파일 기반 앱에서 `#:package`로 지정합니다. 이 저장소는 .NET 8·9·10·11을 대상으로 빌드합니다. 0.4.349 호스트 패키지도 같은 네 버전을 지원합니다. 위 Gallery 실행 명령에는 .NET 11 SDK가 필요합니다.

[C# 앱 시작하기](docs/getting-started-fba.ko.md)

### Vulkan 지원

Duxel은 호환되는 GPU를 CPU 기반 Vulkan 드라이버보다 우선합니다. 선택한 장치와 Vulkan 로더가 함께 지원하는 가장 높은 API 버전을 최대 1.4까지 사용합니다. 1.3 이상에서는 Vulkan 코어 API로 동적 렌더링을 사용합니다. 1.4의 `maintenance5`를 지원하면 기본 그래픽 셰이더 코드도 파이프라인을 만들 때 직접 전달합니다. 1.2에서는 `VK_KHR_dynamic_rendering` 확장을 사용할 수 있으면 쓰고, 그 외에는 Vulkan 1.2의 렌더 패스 API로 그립니다.

기본값은 스테이징 업로드입니다. Vulkan 1.4에서 `DUXEL_VK_HOST_IMAGE_COPY=1`을 설정하면 첫 프레임을 그리기 전에 512 KiB 이상인 새 텍스처 하나를 `vkCopyMemoryToImage`로 CPU 메모리에서 이미지로 직접 복사할 수 있습니다. 드라이버가 셰이더 읽기 레이아웃으로 직접 복사를 지원하고 해당 이미지 포맷에서 GPU가 최적으로 접근할 수 있다고 보고할 때 적용합니다. 작은 텍스처, 부분 갱신, 알파 사전 곱셈이 필요한 픽셀은 스테이징 버퍼를 거칩니다. RTX 5070 Ti Laptop GPU에서 Gallery로 두 차례 비교한 결과, 직접 복사를 켜면 스테이징 버퍼로 복사하는 데이터가 4 MiB 줄었고 시작 시간 중앙값은 단축되지 않았습니다.

스크롤 중에는 스왑체인의 이미지마다 마지막으로 그린 내용을 추적합니다. 다시 받은 이미지에 필요한 픽셀이 이미 있으면 색상 렌더 패스를 열지 않고 화면에 표시합니다. RTX 5070 Ti Laptop GPU에서 Gallery의 SVG 호 예제를 1280 × 900, 4× MSAA로 스크롤했을 때 다시 그릴 영역을 계산하는 CPU 시간의 중앙값이 106.5µs에서 92.7µs로 줄었습니다.

CodeView는 구문 강조 텍스트와 줄 번호를 한 텍스처에 담습니다. 같은 클리핑 영역의 텍스트를 원래 순서대로 묶어 그릴 수 있습니다. 기본 텍스처는 1024 × 512 RGBA(2 MiB)이며, 공간이 부족하면 개별 텍스처를 사용합니다. 마지막 텍스트 조각이 캐시에서 빠지면 공유 텍스처도 해제합니다. RTX 5070 Ti Laptop GPU에서 1280 × 900, 4× MSAA로 Gallery의 SVG 예제를 스크롤했을 때 프레임당 Vulkan 드로 호출 중앙값은 324회에서 6회로 줄었습니다. 빌드별로 768프레임을 측정한 렌더러 시간 중앙값은 1.321ms에서 0.834ms로 줄었습니다.

### 게임 렌더링과 카메라 레이어

[Moonlake](samples/Duxel.Moonlake)는 여덟 레이어로 밤 호수를 그리는 Windows 샘플입니다. 카메라 하나가 움직이면 먼 산은 천천히, 가까운 숲은 빠르게 흐릅니다. 하늘·산·물가·수면·전경의 도형은 화면 크기가 바뀔 때 다시 만들고, 달빛 반사와 반딧불은 매 프레임 갱신합니다. 저장소에서 다음 명령으로 실행할 수 있습니다.

```powershell
dotnet run --project samples/Duxel.Moonlake -c Release
```

같은 여덟 개의 관문을 위에서 내려다보며 달리려면 `dotnet run --project samples/Duxel.Moonlake -c Release -- --2d`로 실행하세요. 마지막 옵션을 `--3d`로 바꾸면 카메라가 배 뒤에서 따라갑니다. 포인터를 좌우로 움직여 부표 사이를 통과합니다. 두 화면 모두 [MoonlakeRegatta](samples/Duxel.Scenes/MoonlakeRegatta.cs)의 `Play(ui, bounds, elapsedSeconds, view)`로 입력과 이동, 그리기를 처리합니다. 수면의 잔물결 48개는 `AddFilledRects`로 한 번에 보내고, 3D 관문은 만들어 둔 도형을 카메라에 맞춰 다시 투영합니다.

Gallery의 **렌더링 API → 렌더링 실험**에서는 같은 별밭으로 `AddImage`와 `AddSprites`의 시간을 비교하고, 레이어 순서와 캐시를 바꾸거나 카메라로 객체를 선택할 수 있습니다. 모션 곡선을 비교하고 GPU 입자를 한 단계씩 움직이는 실험도 있습니다. 각 화면에서 조작 결과와 API 설명, 실제 C# 소스를 함께 확인하세요. **클리핑·마스크·투영**에서는 도형 자르기와 그룹 합성을 살펴볼 수 있습니다.

미리보기 높이는 창에 맞춰 달라집니다. 카메라 장면을 드래그하면 상하좌우로 이동하고, 휠을 아래로 굴리면 포인터가 가리킨 지점을 중심으로 축소합니다. 레이어 실험에서는 원을 끌어 겹쳐 볼 수 있고, 모션 실험에서는 트랙을 클릭해 도착점을 바꿀 수 있습니다.

직접 만든 장면에서도 [`Duxel.Core`의 `UiCamera2D`](src/Duxel.Core/UiCamera2D.cs)를 사용할 수 있습니다. [카메라와 객체 선택 예제](samples/Duxel.Gallery/CameraPickingPage.cs)에서는 같은 카메라로 객체의 화면 위치, 포인터의 월드 좌표, 화면에 보이는 범위를 구합니다.

Gallery의 **시스템 연동 → 종합 예제 → Moonlake · 종합**에서 재생과 일시 정지를 할 수 있습니다. 장면 아래에서 사용한 API의 역할을 확인하고, 파일 이름을 선택하면 빌드에 사용한 C# 원문을 볼 수 있습니다.

다른 앱에는 [Duxel.Scenes 프로젝트](samples/Duxel.Scenes/Duxel.Scenes.csproj)를 참조하고 뷰마다 `MoonlakeScene` 하나를 두면 됩니다. 호스트는 장면을 표시할 영역과 시간만 전달합니다.

```csharp
private readonly Duxel.Scenes.MoonlakeScene _lake = new();

// 호스트의 렌더 콜백에서 호출합니다.
_lake.Draw(ui, new UiRect(20, 40, 640, 360), (float)ui.GetTime());
```

직접 만든 배경과 캐릭터에는 Core의 [UiParallaxCamera](src/Duxel.Core/UiParallaxCamera.cs)를 쓸 수 있습니다. 표시 영역과 논리 픽셀 단위 이동량으로 카메라를 만들고, 레이어의 `Scene3D`에 `camera.Layer(이동계수, 깊이)`를 전달합니다. 이동계수 0은 배경을 고정하고, 1은 카메라 이동량을 그대로 적용합니다. 스크롤 영역에 넣을 때는 `Clip`에 실제로 보이는 범위를 지정합니다. [장면 소스](samples/Duxel.Scenes/MoonlakeScene.cs)에서 반투명 레이어를 뒤에서 앞으로 그리는 순서를 확인할 수 있습니다.

같은 텍스처를 사용하는 2D 스프라이트는 `UiSprite` 목록을 `UiDrawListBuilder.AddSprites`에 전달해 한 번에 그릴 수 있습니다. 입력 순서와 색상, UV, 클리핑 영역을 유지합니다. 3D 레이어가 카메라 밖에 완전히 있으면 Vulkan은 그 레이어의 동적 도형을 GPU의 정점·인덱스·도형 버퍼에 복사하는 과정도 생략합니다. 일부가 보이는 도형은 계속 그리고, 정적 도형은 카메라 밖에서도 GPU에 보관합니다.

뷰에서 장면을 영구히 제거할 때는 `_lake.Remove(ui)`로 보관 중인 레이어를 해제할 수 있습니다.

실행하려면 화면에 출력할 수 있는 그래픽 큐와 스왑체인, 버퍼 장치 주소, 렌더러에 필요한 디스크립터 인덱싱 기능을 지원해야 합니다. 시작 단계에서 GPU를 사용할 수 없으면 오류에 충족하지 못한 조건이 표시됩니다.

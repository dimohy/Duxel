<img src="samples/Duxel.Gallery/Assets/Brand/duxel-mark.svg" width="72" height="72" alt="Duxel 로고">

# Duxel · Windows와 Linux용 C# 크로스플랫폼 데스크톱 UI

**C# / .NET**으로 **Windows·Linux 데스크톱 앱**을 만듭니다. Duxel은 **Fluent 2** 컨트롤과 **Vulkan** 렌더러를 제공합니다. YAML이나 C#으로 화면을 작성하고 두 운영체제에서 같은 화면과 상태 코드를 씁니다.

[English](README.md) · [문서](docs/README.ko.md) · [예제](docs/fba-run-samples.ko.md) · [버전 이력](docs/version-history.ko.md)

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
#:package Duxel.FluentDsl@0.4.1-fluentdsl.9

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

직접 만든 앱에서 미리 보기를 포함한 최신 버전을 쓰려면 `#:package Duxel.FluentDsl@*-*`를 넣으세요. [새 버전 가져오기](docs/fluent-dsl.ko.md#최신-패키지-사용)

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

### 시작 시간과 배포 크기

작은 Windows x64 창을 띄우는 실험에서 Duxel NativeAOT의 첫 화면 표식은 **566 ms**에 보였습니다. 같은 Duxel 앱을 관리 코드로 게시했을 때의 **766 ms**보다 **26% 짧았고**, 자체 포함 배포 크기는 **98.05 MB에서 실행 파일 하나인 12.70 MB**로 줄었습니다.

| .NET 11 자체 포함 게시 | 화면 표식이 보일 때까지 걸린 시간의 중앙값 | 전체 배포 크기 |
| --- | ---: | ---: |
| Duxel 0.4.1 · NativeAOT | **566 ms** | **12.70 MB** |
| Duxel 0.4.1 · 관리 코드 | 766 ms | 98.05 MB |
| WPF · 관리 코드 | 406 ms | 152.29 MB |
| Avalonia 12.2.0 · NativeAOT | 306 ms | 29.67 MB |
| Avalonia 12.2.0 · 관리 코드 | 608 ms | 114.61 MB |

이 실험에서는 Avalonia NativeAOT가 가장 빨리 시작했고, Duxel NativeAOT의 배포 크기가 가장 작았습니다. 게시 구성마다 예열 뒤 15번씩 실행했고, 크기는 디버그 심볼을 제외한 값입니다. 별도의 최소 Fluent 2 앱에 용량 절약 옵션을 켠 소스 빌드는 **Windows x64 4.85 MB**, **Linux x64 4.98 MB**였습니다. [측정 방법과 코드](docs/desktop-comparison.ko.md#windows-x64-시작-시간과-배포-크기) · [NativeAOT 용량 줄이기](docs/native-aot.ko.md)

## AI 에이전트에 Duxel 알려 주기

웹을 읽을 수 있는 에이전트에게 [Duxel 문서 색인 `llms.txt`](https://raw.githubusercontent.com/dimohy/Duxel/main/llms.txt)를 전달하세요. 색인에서 가이드와 실행 예제의 원문을 바로 열 수 있습니다. 저장소를 열고 수정하는 에이전트는 [`AGENTS.md`](AGENTS.md)에서 빌드와 테스트 방법을 확인합니다. [AI 에이전트 안내와 API 소스 위치](docs/duxel-agent-reference.ko.md)

## Duxel Gallery 0.4.0 실행하기

[.NET 11 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/11.0)와 Vulkan을 사용할 수 있는 그래픽 환경이 필요합니다. Gallery에서 컨트롤, 레이아웃, 이미지, SVG, Markdown을 직접 써 보고 C# 코드를 복사할 수 있습니다.

### Windows에서 시작하기

PowerShell 7에서 Gallery를 파일 기반 앱으로 실행합니다.

~~~powershell
curl.exe -fsSLO https://raw.githubusercontent.com/dimohy/Duxel/v0.4.0/samples/fba/duxel_gallery.cs && dotnet run --file duxel_gallery.cs
~~~

### Linux에서 시작하기

Linux의 Bash에서 실행합니다. X11/Xwayland와 Vulkan이 준비된 WSLg에서도 실행할 수 있습니다. [Linux 설치 안내](docs/linux-platform.ko.md)

~~~bash
curl -fsSLO https://raw.githubusercontent.com/dimohy/Duxel/v0.4.0/samples/fba/duxel_gallery_linux.cs && dotnet run --file duxel_gallery_linux.cs
~~~

| Windows | Linux · Ubuntu 24.04, WSLg |
| --- | --- |
| ![Windows Gallery의 SizedBox 예제와 C# 코드](docs/images/duxel-0.4.0-gallery.png) | ![Ubuntu 24.04 WSLg에서 실행한 Linux Gallery 개요](docs/images/duxel-0.4.0-gallery-linux.png) |

이 저장소의 라이브러리와 두 Gallery 프로젝트는 **.NET 8·9·10·11**을 대상으로 빌드합니다. 원하는 런타임을 골라 실행하는 방법은 [Gallery 사용법](docs/gallery-navigation.ko.md)에 있습니다. 위 다운로드 명령은 공개 0.4.0 실행 파일을 사용합니다.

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
- Windows 또는 Linux 호스트를 프로젝트에서 참조하거나 파일 기반 앱에서 `#:package`로 지정합니다. 이 저장소는 .NET 8·9·10·11을 대상으로 빌드합니다. 공개 0.4.0 호스트 패키지는 .NET 8·9·10을 대상으로 하며, 위 Gallery 실행 명령에는 .NET 11 SDK가 필요합니다.

[C# 앱 시작하기](docs/getting-started-fba.ko.md)

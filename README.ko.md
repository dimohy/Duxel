<img src="samples/Duxel.Gallery/Assets/Brand/duxel-mark.svg" width="72" height="72" alt="Duxel 로고">

# Duxel · Windows, Linux, macOS와 웹을 위한 C# UI

**C#과 .NET**으로 데스크톱 앱과 웹 화면을 만듭니다. Windows와 Linux는 Vulkan, macOS는 Metal, 웹은 WebAssembly와 WebGPU를 사용합니다. C#이나 YAML로 위젯을 배치하고 즉시 모드 GUI로 프레임마다 화면을 그릴 수 있습니다.

[English](README.md) · [문서](docs/README.ko.md) · [예제](docs/fba-run-samples.ko.md) · [버전 이력](docs/version-history.ko.md) · [AI 안내](docs/duxel-agent-reference.ko.md)

**[NuGet 0.7.3](https://www.nuget.org/packages/Duxel.App/0.7.3)** · 라이브러리는 .NET 8~11을 지원합니다. 아래 파일 기반 앱은 .NET 11 SDK로 실행합니다. [갤러리](#갤러리-실행하기)에서 위젯을 살펴보거나 [YAML](#fluent-2-yaml로-앱-시작하기) 또는 [C#](docs/getting-started-fba.ko.md)으로 시작하세요. AI와 함께 예제를 바꾸려면 [이 요청문](#ai와-함께-앱-수정하기)을 사용하세요.

[0.7.3에서 달라진 점](docs/version-history.ko.md#073) · [텍스처 압축과 글꼴 아틀라스 비교](docs/texture-compression.ko.md) · [기기에서 음성을 글로 바꾸기](docs/speech.ko.md) · [프레임 처리 시간과 메모리](docs/rendering.ko.md#프레임-처리-시간과-메모리) · [갤러리](docs/game.ko.md)에서 Moonlake 경기를 해 보고 윈드포스트의 섬을 둘러보세요. [Duxel.Game](https://github.com/dimohy/Duxel.Game/blob/main/README.ko.md)에서 직접 장면을 편집하고 게임을 만들 수 있습니다.

**0.7.4 소스**에서 [macOS 갤러리](docs/macos.ko.md)와 [공통 위젯](docs/widget-sets.ko.md)을 사용해 보세요. [YAML](docs/dsl.ko.md#공통-위젯으로-시작하기)에 `Column`, `Switch`, `Button`을 바로 쓰고 **위젯 테마 비교**에서 Fluent 2, Material 3, [Liquid Glass](docs/liquid-glass.ko.md)를 전환할 수 있습니다. 아래 실행 예제는 공개 패키지 0.7.3을 사용합니다.

[Apache License 2.0](LICENSE) · [저작권 고지](NOTICE) · Copyright 2026 dimohy

## 갤러리 실행하기

**[웹 갤러리 열기](https://duxel.slogs.dev/gallery/?lang=ko)** · [Duxel 홈페이지](https://duxel.slogs.dev/)에서 풍차를 움직여 보세요. 코드를 손가락으로 밀어 읽고 단어를 길게 눌러 복사할 수 있습니다. 갤러리는 C# 코드를 CoreCLR NativeAOT로 미리 컴파일해 실행합니다. WebGPU를 시작할 수 없으면 WebGL 2로 자동 전환합니다. [오프라인 갤러리 0.7.0 ZIP](https://github.com/dimohy/Duxel/releases/download/v0.7.0/Duxel.Gallery-0.7.0-browser.zip)을 풀고 `preview.html`을 열거나 [소스에서 빌드](docs/browser.ko.md)하세요.

**[Windows x64용 Duxel 갤러리 내려받기 (0.7.0 ZIP)](https://github.com/dimohy/Duxel/releases/download/v0.7.0/Duxel.Gallery-0.7.0-win-x64-nativeaot.zip)**. 압축을 모두 풀고 그 폴더에서 `Duxel.Gallery.exe`를 실행하세요. NativeAOT로 빌드해 .NET SDK나 런타임을 설치할 필요가 없습니다. Vulkan을 지원하는 그래픽 드라이버가 필요합니다.

0.7.0 [로컬 패키지 모음](https://github.com/dimohy/Duxel/releases/download/v0.7.0/Duxel-0.7.0-packages.zip)은 GitHub에서 받으세요. 아래 파일 기반 실행 예제는 NuGet.org에 게시된 0.7.3을 사용합니다.

파일 기반 실행기를 사용하려면 [.NET 11 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/11.0)와 Vulkan을 지원하는 데스크톱이 필요합니다. 같은 이름의 파일을 덮어쓰지 않도록 빈 폴더에서 실행하세요.

### Windows · PowerShell

아래 한 줄을 PowerShell에 붙여넣으면 갤러리를 내려받아 실행합니다.

~~~powershell
curl.exe -fsSLO https://raw.githubusercontent.com/dimohy/Duxel/v0.7.3/samples/fba/duxel_gallery.cs; if ($?) { dotnet run --file duxel_gallery.cs }
~~~

### Linux · Bash

Linux의 Bash에서 실행합니다. X11/Xwayland와 Vulkan이 준비된 WSLg에서도 실행할 수 있습니다. [Linux 설치 안내](docs/linux-platform.ko.md)

~~~bash
curl -fsSLO https://raw.githubusercontent.com/dimohy/Duxel/v0.7.3/samples/fba/duxel_gallery_linux.cs && dotnet run --file duxel_gallery_linux.cs
~~~

| Windows · 0.5.10 | Linux · 0.5.10 · Ubuntu 24.04, WSL의 X11 환경 |
| --- | --- |
| ![Windows에서 실행한 Duxel 갤러리의 개요 화면](docs/images/gallery-windows.ko.png) | ![WSL의 Ubuntu 24.04에서 X11로 실행한 Duxel 갤러리의 개요 화면](docs/images/gallery-linux.ko.png) |

두 명령 모두 갤러리의 개요 화면을 엽니다. **기능 찾아보기**에서 원하는 컨트롤을 찾거나 **YAML 실습실**에서 코드를 바꿔 가며 화면을 확인해 보세요. [갤러리 사용법과 소스 실행](docs/gallery-navigation.ko.md)

## Duxel로 만든 앱 · DiskCanopy

[DiskCanopy](https://github.com/dimohy/DiskCanopy)는 Windows에서 폴더별 디스크 사용량을 보여 주는 앱입니다. 드라이브를 스캔하는 동안 폴더 트리와 트리맵, 하위 항목 표가 함께 바뀝니다. 경계선을 끌어 트리맵을 넓히고 3D 화면을 돌리거나 마우스 휠로 확대해 보세요.

Duxel의 Fluent 2 일반 모드와 Compact 모드, 영역의 크기를 조절하는 분할선, 시스템 테마 연동 기능을 사용했습니다. [화면 구현 방식 살펴보기](https://github.com/dimohy/DiskCanopy/blob/main/docs/fluent2-compact.ko.md) · [Windows x64용 다운로드](https://github.com/dimohy/DiskCanopy/releases/latest)

[![Windows에서 실행한 DiskCanopy v0.4의 Fluent 2 Compact 화면. 예제 폴더 트리와 3D 트리맵, 용량 비교 표가 보입니다.](docs/images/diskcanopy-0.4-windows.png)](https://github.com/dimohy/DiskCanopy)

## 위젯 세트 선택하기

YAML 앱은 `Duxel.Dsl`에 필요한 위젯 패키지를 추가합니다. C#으로만 화면을 만들 때는 운영체제에 맞는 호스트와 위젯 패키지를 선택하세요. [패키지와 테마 선택](docs/widget-sets.ko.md)

| 위젯 세트 | NuGet 패키지 | YAML 선언 |
| --- | --- | --- |
| Fluent 2 | `Duxel.Fluent2` | `using: [Fluent, Dux]` |
| Material 3 | `Duxel.Material3` | `using: [Material, Dux]` |
| [Liquid Glass](docs/liquid-glass.ko.md) | [`Duxel.LiquidGlass`](https://www.nuget.org/packages/Duxel.LiquidGlass/0.7.3) | `using: [Glass, Dux]` |

[Material 3 구현 현황](docs/material3-coverage.ko.md)에서 AndroidX Compose Material 3 1.5.0의 공개 구성요소 152개를 확인할 수 있습니다. [필터 예제 실행하기](docs/widget-sets.ko.md#material-3-필터-실행하기)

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
#:package Duxel.Dsl@0.7.3
#:package Duxel.Fluent2@0.7.3

using Duxel.App;
using Duxel.Generated.Views;

using var note = QuickNoteView.Create(
    onPreview: state => state.Status.Value = string.IsNullOrWhiteSpace(state.Note.Value)
        ? "Enter a note first."
        : $"Preview: {state.Note.Value.Trim()}",
    requestFrame: DuxelApp.RequestFrame);

DslHost.Run(DuxelApp.Options(note.View, title: "Duxel Quick Note", width: 440, height: 260), args);
~~~

Windows에서는 저장소 루트에서 아래 명령을 실행하세요. [Linux 실행 명령과 글꼴 선택](docs/dsl.ko.md#quick-note-실행) · [패키지 설정](docs/dsl.ko.md#duxeldsl-사용)

~~~sh
dotnet run --file samples/fba/fluent_dsl_quickstart/app.cs
~~~

### GitHub에서 Quick Note 실행

저장소를 복제하지 않았다면 아래에서 운영체제에 맞는 명령을 실행하세요. 정해진 커밋에서 두 파일을 새 임시 폴더에 내려받아 Quick Note를 엽니다.

<details>
<summary>Windows · PowerShell</summary>

~~~powershell
& {
    $ErrorActionPreference = 'Stop'
    $source = "https://raw.githubusercontent.com/dimohy/Duxel/v0.7.3/samples/fba/fluent_dsl_quickstart"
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
    source="https://raw.githubusercontent.com/dimohy/Duxel/v0.7.3/samples/fba/fluent_dsl_quickstart"
    folder=$(mktemp -d "${TMPDIR:-/tmp}/duxel-quick-note.XXXXXXXX")
    curl -fsSL "$source/app.cs" -o "$folder/app.cs"
    curl -fsSL "$source/QuickNote.duxel" -o "$folder/QuickNote.duxel"
    dotnet run --file "$folder/app.cs" -- "$(fc-match -f '%{file}' sans-serif)"
)
~~~

</details>

### dotnet watch로 실행 중인 화면 바꾸기

저장소 루트에서 아래 명령으로 앱을 켠 뒤 `test`를 입력하고 **Preview note**를 누릅니다. 창을 열어 둔 채로 YAML의 두 줄을 아래처럼 바꾸고 저장합니다.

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

[설치, YAML 문법, 화면 6개가 있는 예제](docs/dsl.ko.md)

## AI와 함께 앱 수정하기

갤러리의 **Fluent 컨트롤**에서 버튼을 눌러 보고 코드 보기에서 C#을 복사하세요. 복사한 코드, [Quick Note 파일 두 개](samples/fba/fluent_dsl_quickstart), [AI용 문서 목록](https://raw.githubusercontent.com/dimohy/Duxel/main/llms.txt)을 AI에 전달합니다.

> Quick Note의 Duxel 버전은 0.7.3으로 유지해 줘. 갤러리의 버튼 예제를 참고해 Preview note 아래에 Clear 버튼을 추가해 줘. 누르면 C#에서 입력값과 미리 보기를 모두 지우도록 해 줘. 기존 YAML 바인딩과 호스트는 유지하고, 수정한 두 파일과 테스트 명령을 보여 줘.

[Windows와 Linux에서 Quick Note를 실행](docs/dsl.ko.md#quick-note-실행)하세요. `test`를 입력하고 미리 본 뒤 Clear를 누르면 입력란과 미리 보기가 모두 비어야 합니다. 새 글을 입력해 미리 보기가 다시 동작하는지도 확인하세요. [API와 소스 위치](docs/duxel-agent-reference.ko.md) · [저장소 작업 지침](AGENTS.md)

## 더 알아보기

- [C# 실행 예제](docs/fba-run-samples.ko.md)에서 계산기, 메모장, 가상 목록, 애니메이션 캔버스를 실행해 보세요. 예제마다 참조하는 패키지를 확인할 수 있습니다.
- [NativeAOT 배포](docs/native-aot.ko.md)에서는 작은 Fluent 2 앱을 빌드하고 배포할 파일을 확인합니다.
- [Vulkan 렌더링과 장면 구성](docs/rendering.ko.md)에서는 한 창에 컨트롤과 스프라이트, 카메라 레이어를 함께 그립니다.
- [데스크톱 프레임워크 비교](docs/desktop-comparison.ko.md)에서 배포 크기와 시작 시간, 연속 렌더링 속도를 측정 조건과 함께 살펴보세요.

[가상 목록 예제](docs/fba-run-samples.ko.md)에서는 10만 개 항목 중 화면에 필요한 행만 생성합니다. 아래 화면에서는 12개를 생성했습니다.

![10만 항목 중 행 위젯 12개를 생성한 재고 목록 예제 화면](docs/images/duxel-0.4.0-inventory.png)

## 라이선스

Duxel 0.4.774부터 Duxel 자체 코드에 [Apache License 2.0](LICENSE)을 적용합니다. [NOTICE](NOTICE)에 저작권자 dimohy를 명시했습니다. 이전 버전과 타사 라이브러리, 아이콘, 글꼴, 사전 데이터에는 각각 원래 라이선스가 적용됩니다.

NuGet 패키지마다 `LICENSE`와 `NOTICE`가 들어 있습니다. `Duxel.App`을 참조하는 앱을 빌드하거나 게시하면 두 파일이 `Duxel.LICENSE.txt`와 `Duxel.NOTICE.txt`로 복사됩니다. 설치 파일이나 ZIP을 만들 때 이 파일과 해당하는 타사 고지가 포함됐는지 확인하세요.

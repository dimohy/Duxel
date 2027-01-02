<img src="samples/Duxel.Gallery/Assets/Brand/duxel-mark.svg" width="72" height="72" alt="Duxel 로고">

# Duxel · Windows, Linux, macOS와 웹을 위한 C# UI

[English](README.md) · [웹 갤러리 열기](https://duxel.slogs.dev/gallery/?lang=ko) · [macOS에서 시작하기](#macos에서-시작하기) · [문서](docs/README.ko.md) · [예제](docs/fba-run-samples.ko.md) · [버전 이력](docs/version-history.ko.md)

**C#이나 YAML**로 화면을 한 번 만들면 입력한 값을 그대로 두고 Fluent 2, Material 3, Liquid Glass로 바꿔 볼 수 있습니다. **macOS에서는 Metal**, **Windows와 Linux에서는 Vulkan**으로 화면을 그립니다. 웹에서는 같은 C# 코드를 WebAssembly로 실행하고 WebGPU나 WebGL 2로 그립니다.

**[0.7.17의 주요 변경 사항](docs/version-history.ko.md#0717)** · [수면에 비친 풍경을 물결에 맞춰 움직이고](docs/rendering.ko.md#수면과-관절이-있는-메시-그리기), [벽에서 반사된 빛](docs/light-grid.ko.md#작은-방에서-빛을-한-번-반사하기)으로 방을 밝힐 수 있습니다. 같은 메시의 여러 자세도 한 번에 그릴 수 있습니다.

[![macOS에서 실행한 Duxel 갤러리. Liquid Glass 메뉴 옆으로 눈 덮인 산과 달빛이 비치는 호수, 작은 돛단배가 보입니다.](docs/images/gallery-macos.ko.png)](https://duxel.slogs.dev/gallery/?lang=ko&page=Moonlake&galleryTheme=Liquid%20Glass&widgetTheme=Liquid%20Glass)

*Moonlake · macOS 27.3.1 · Apple M2 Pro · Metal · 글자 크기 125%* &nbsp; [예제를 연 뒤](https://duxel.slogs.dev/gallery/?lang=ko&page=Moonlake&galleryTheme=Liquid%20Glass&widgetTheme=Liquid%20Glass) **장면 확대**를 눌러 보세요. [C#으로 장면을 그리는 방법](docs/game.ko.md)

## macOS에서 시작하기

Mac에 맞는 [.NET 11 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/11.0)와 [Apple 명령줄 도구](https://developer.apple.com/documentation/xcode/installing-the-command-line-tools/)를 설치하세요. 명령줄 도구가 없다면 터미널에서 `xcode-select --install`을 실행합니다. 설치가 끝나면 다음 세 줄로 갤러리를 열 수 있습니다.

~~~bash
git clone --depth 1 https://github.com/dimohy/Duxel.git
cd Duxel
bash run-gallery-macos.sh
~~~

AppKit 창이 열리면 Duxel이 Core Text로 글자를 배치하고 Metal로 화면을 그립니다. Vulkan이나 MoltenVK를 설치할 필요가 없습니다. **macOS 27**의 기본 테마는 **Liquid Glass**입니다. 사이드바와 도구 모음의 테마는 **설정 → 갤러리 테마**에서 바꾸세요. 검색창 위의 필터는 목록에 표시할 예제를 고를 때 씁니다.

[Mac 개발 환경과 .app 만들기](docs/macos.ko.md) · [Liquid Glass 위젯](docs/liquid-glass.ko.md) · [같은 위젯으로 세 테마 비교하기](https://duxel.slogs.dev/gallery/?lang=ko&page=Widget%20themes)

## 갤러리 실행하기

**[웹 갤러리](https://duxel.slogs.dev/gallery/?lang=ko)**에서 위젯을 골라 조작하고 C# 코드를 복사해 [AI와 함께 바꿔 보세요](#ai와-함께-앱-수정하기). [C# 파일 하나로 실행](docs/getting-started-fba.ko.md)하거나 [Fluent 2와 YAML로 시작](#fluent-2-yaml로-앱-시작하기)할 수도 있습니다.

| Windows · Material 3 · Vulkan | Ubuntu 24.04(WSLg) · Fluent 2 · Vulkan |
| --- | --- |
| [![Windows에서 실행한 카페 주문 예제. 음료와 디저트 메뉴 옆에 주문 내역이 보입니다.](docs/images/gallery-windows.ko.png)](https://duxel.slogs.dev/gallery/?lang=ko&page=Order%20desk&galleryTheme=Material%203&widgetTheme=Material%203) | [![Ubuntu에서 실행한 풍차 언덕 예제. 풍속과 시간대, 창문 조명을 조절할 수 있습니다.](docs/images/gallery-linux.ko.png)](https://duxel.slogs.dev/gallery/?lang=ko&page=Windmill%20Hill&galleryTheme=Fluent%202&widgetTheme=Fluent%202) |

위 화면은 [0.7.6](docs/version-history.ko.md#076)에서 촬영했습니다. Mac 실행 명령은 현재 소스를 빌드합니다. 아래 두 명령은 [NuGet 0.7.17](https://www.nuget.org/packages/Duxel.App/0.7.17)을 사용합니다. 라이브러리는 .NET 8~11을 지원합니다. 파일 기반 앱을 실행하려면 .NET 11 SDK와 Vulkan을 지원하는 데스크톱 환경이 필요합니다. 빈 폴더에서 실행하세요.

### Windows · PowerShell

아래 한 줄을 PowerShell에 붙여넣으면 갤러리를 내려받아 실행합니다.

~~~powershell
curl.exe -fsSLO https://raw.githubusercontent.com/dimohy/Duxel/v0.7.17/samples/fba/duxel_gallery.cs; if ($?) { dotnet run --file duxel_gallery.cs }
~~~

### Linux · Bash

Linux의 Bash에서 실행합니다. X11/Xwayland와 Vulkan이 준비된 WSLg에서도 실행할 수 있습니다. [Linux 설치 안내](docs/linux-platform.ko.md)

~~~bash
curl -fsSLO https://raw.githubusercontent.com/dimohy/Duxel/v0.7.17/samples/fba/duxel_gallery_linux.cs && dotnet run --file duxel_gallery_linux.cs
~~~

### 설치 없이 실행하기

- [Windows x64용 0.7.0 ZIP](https://github.com/dimohy/Duxel/releases/download/v0.7.0/Duxel.Gallery-0.7.0-win-x64-nativeaot.zip)을 모두 풀고 `Duxel.Gallery.exe`를 실행하세요. Vulkan 드라이버가 필요합니다.
- [오프라인 웹 갤러리 0.7.0 ZIP](https://github.com/dimohy/Duxel/releases/download/v0.7.0/Duxel.Gallery-0.7.0-browser.zip)을 풀고 `preview.html`을 여세요. [웹 빌드 안내](docs/browser.ko.md) · [0.7.0 로컬 패키지](https://github.com/dimohy/Duxel/releases/download/v0.7.0/Duxel-0.7.0-packages.zip)

[갤러리 사용법과 소스 실행](docs/gallery-navigation.ko.md) · [홈페이지에서 풍차 움직여 보기](https://duxel.slogs.dev/?lang=ko)

## Duxel로 만든 앱 · DiskCanopy

[DiskCanopy](https://github.com/dimohy/DiskCanopy)는 Windows에서 폴더별 디스크 사용량을 보여 주는 앱입니다. 드라이브를 스캔하는 동안 폴더 트리와 트리맵, 하위 항목 표가 함께 바뀝니다. 경계선을 끌어 트리맵을 넓히고 3D 화면을 돌리거나 마우스 휠로 확대해 보세요.

Duxel의 Fluent 2 일반 모드와 Compact 모드, 영역의 크기를 조절하는 분할선, 시스템 테마 연동 기능을 사용했습니다. [화면 구현 방식 살펴보기](https://github.com/dimohy/DiskCanopy/blob/main/docs/fluent2-compact.ko.md) · [Windows x64용 다운로드](https://github.com/dimohy/DiskCanopy/releases/latest)

[![Windows에서 실행한 DiskCanopy v0.4의 Fluent 2 Compact 화면. 예제 폴더 트리와 3D 트리맵, 용량 비교 표가 보입니다.](docs/images/diskcanopy-0.4-windows.png)](https://github.com/dimohy/DiskCanopy)

## 위젯 세트 선택하기

[공통 위젯](docs/widget-sets.ko.md)은 C#에서 `Widget.Button`, `Widget.Switch`처럼 씁니다. 레이아웃은 `Dux.Column`으로 구성하세요. [Duxel.Dsl 0.7.17을 쓰는 YAML 앱](docs/dsl.ko.md#공통-위젯으로-시작하기)에서는 `using`이나 접두사 없이 `Column`, `Switch`, `Button`을 바로 쓸 수 있습니다. 앱에 필요한 테마만 추가하세요. 여러 테마를 비교하려면 갤러리처럼 해당 패키지를 함께 참조하세요.

아래 표는 **NuGet 0.7.17**에서 각 테마의 전용 위젯을 YAML로 쓰는 방법입니다.

| 위젯 세트 | NuGet 패키지 | YAML 선언 |
| --- | --- | --- |
| Fluent 2 | `Duxel.Fluent2` | `using: [Fluent, Dux]` |
| Material 3 | `Duxel.Material3` | `using: [Material, Dux]` |
| [Liquid Glass](docs/liquid-glass.ko.md) | [`Duxel.LiquidGlass`](https://www.nuget.org/packages/Duxel.LiquidGlass/0.7.17) | `using: [Glass, Dux]` |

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
#:package Duxel.Dsl@0.7.17
#:package Duxel.Fluent2@0.7.17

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
    $source = "https://raw.githubusercontent.com/dimohy/Duxel/v0.7.17/samples/fba/fluent_dsl_quickstart"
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
    source="https://raw.githubusercontent.com/dimohy/Duxel/v0.7.17/samples/fba/fluent_dsl_quickstart"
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

> Quick Note의 Duxel 버전은 0.7.17으로 유지해 줘. 갤러리의 버튼 예제를 참고해 Preview note 아래에 Clear 버튼을 추가해 줘. 누르면 C#에서 입력값과 미리 보기를 모두 지우도록 해 줘. 기존 YAML 바인딩과 호스트는 유지하고, 수정한 두 파일과 테스트 명령을 보여 줘.

[Windows와 Linux에서 Quick Note를 실행](docs/dsl.ko.md#quick-note-실행)하세요. `test`를 입력하고 미리 본 뒤 Clear를 누르면 입력란과 미리 보기가 모두 비어야 합니다. 새 글을 입력해 미리 보기가 다시 동작하는지도 확인하세요. [API와 소스 위치](docs/duxel-agent-reference.ko.md) · [저장소 작업 지침](AGENTS.md)

## 더 알아보기

- [C# 실행 예제](docs/fba-run-samples.ko.md)에서 계산기, 메모장, 가상 목록, 애니메이션 캔버스를 실행해 보세요. 예제마다 참조하는 패키지를 확인할 수 있습니다.
- [NativeAOT 배포](docs/native-aot.ko.md)에서는 작은 Fluent 2 앱을 빌드하고 배포할 파일을 확인합니다.
- [Vulkan 렌더링과 장면 구성](docs/rendering.ko.md)에서는 한 창에 컨트롤과 스프라이트, 카메라 레이어를 함께 그립니다.
- [데스크톱 프레임워크 비교](docs/desktop-comparison.ko.md)에서 배포 크기와 시작 시간, 연속 렌더링 속도를 측정 조건과 함께 살펴보세요.
- [텍스처 압축과 글꼴 아틀라스](docs/texture-compression.ko.md), [기기에서 음성을 글로 바꾸기](docs/speech.ko.md), [프레임 처리 시간과 메모리](docs/rendering.ko.md#프레임-처리-시간과-메모리)를 살펴보세요.
- [Duxel.Game](https://github.com/dimohy/Duxel.Game/blob/main/README.ko.md)에서 장면을 편집하고 게임을 만들어 보세요.

## 라이선스

Duxel 0.4.774부터 Duxel 자체 코드에 [Apache License 2.0](LICENSE)을 적용합니다. [NOTICE](NOTICE)에 저작권자 dimohy를 명시했습니다. 이전 버전과 타사 라이브러리, 아이콘, 글꼴, 사전 데이터에는 각각 원래 라이선스가 적용됩니다.

NuGet 패키지마다 `LICENSE`와 `NOTICE`가 들어 있습니다. `Duxel.App`을 참조하는 앱을 빌드하거나 게시하면 두 파일이 `Duxel.LICENSE.txt`와 `Duxel.NOTICE.txt`로 복사됩니다. 설치 파일이나 ZIP을 만들 때 이 파일과 해당하는 타사 고지가 포함됐는지 확인하세요.

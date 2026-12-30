# AI와 함께 Duxel 앱 만들기

[English](duxel-agent-reference.md) · [문서 원문 목록](https://raw.githubusercontent.com/dimohy/Duxel/main/llms.txt) · [저장소 작업 지침](../AGENTS.md)

## 먼저 앱의 버전을 확인하세요

1. 앱의 `#:package`, `PackageReference` 또는 프로젝트 참조를 읽으세요. 유동 버전이라면 패키지를 복원한 뒤 `project.assets.json`에서 실제 버전을 확인하세요. 대상 .NET 버전, 운영체제별 호스트, 위젯 세트와 화면 작성 방식도 확인합니다.
2. **NuGet 0.7.11**을 쓰는 앱에서는 패키지의 .nuspec 파일에 기록된 저장소 커밋으로 메서드의 인수와 반환형을 확인하세요. 소스에서 직접 빌드할 때는 현재 코드와 [빌드 설정](../Directory.Build.props)을 확인하세요.
3. 웹에서 원문만 읽으려면 `https://raw.githubusercontent.com/dimohy/Duxel/main/` 뒤에 저장소 루트 기준 파일 경로를 붙이세요. 예를 들어 [버튼 소스](https://raw.githubusercontent.com/dimohy/Duxel/main/src/Duxel.Material3/Buttons.cs)에서 실제로 쓸 수 있는 인수 조합을 볼 수 있습니다. 이전 태그에 해당 파일이 없으면 그 태그 안에서 메서드 이름을 검색하세요. 특정 버전은 main을 해당 커밋으로 바꿔 확인하세요.

## 작업에 맞는 예제 찾기

| 작업 | 함께 읽을 파일 | 확인할 사항 |
| --- | --- | --- |
| 공통 위젯과 레이아웃(0.7.6 소스) | [패키지](widget-sets.ko.md) · [YAML](dsl.ko.md#공통-위젯으로-시작하기) · [Widget](../src/Duxel.Core/Widget.cs) · [예제](../tests/Fixtures/WidgetThemes/Profile.duxel) | C#은 `Widget`과 `Dux`를 사용합니다. YAML에서는 기본 이름만 씁니다. 앱이 참조한 테마는 `Widget.Themes`에서 확인합니다. |
| Mac에서 실행하기 | [설치와 실행](macos.ko.md) · [실행 스크립트](../run-gallery-macos.sh) · [AppKit 호스트](../src/Duxel.MacOS.App/DuxelMacApp.cs) | `bash run-gallery-macos.sh`로 실행합니다. macOS에서는 Metal이 화면을 그리고 Liquid Glass가 위젯 모양을 정합니다. |
| 즉시 모드 위젯 조작 | [위젯과 입력](gallery-navigation.ko.md#즉시-모드-gui) · [예제 목록](../samples/Duxel.Gallery/Immediate/SampleScreen.cs) | 위젯 이름이나 API로 예제를 검색하고 조작한 뒤 값과 C# 코드를 대조합니다. |
| API 호출법 찾기 | [갤러리 안내](gallery-navigation.ko.md#위젯을-앱에-가져오기)와 [레퍼런스 생성기](../samples/Duxel.Gallery.ReferenceGenerator/GalleryReferenceGenerator.cs) | 오버로드별 매개변수, 기본값과 패키지 버전을 확인합니다. |
| 코드 편집기 사용 | [CodeEditor](../src/Duxel.Core/UiCodeEditor.cs), [C# 인자 안내](../src/Duxel.Core/UiCSharpCall.cs)와 [YAML 자동 완성](../samples/Duxel.Gallery/GalleryYamlCompletions.cs) | 단축키 동작과 [실시간 미리보기](dsl.ko.md#갤러리에서-yaml-편집하기)를 확인합니다. |
| 장면 재사용 | [측정값 읽기](rendering.ko.md#렌더링-실험의-측정값-읽기)와 [독립 장면](https://github.com/dimohy/Duxel.Game/tree/main/src/Duxel.Scenes) | 그리기 코드와 함께 앱에서 장면을 초기화하는 방법도 확인하세요. |
| 기기별 텍스처와 3D 해상도 | [KTX 2와 밉 레벨](texture-compression.ko.md#기기에-맞는-ktx-2-파일과-밉-레벨-고르기) · [3D 배율](rendering.ko.md#3d-장면의-해상도만-조절하기) | 0.7.3 소스의 [텍스처 예제](../samples/Shared/PortableTexture.cs)에서 지원 형식과 실제 픽셀 수를 확인하세요. [윈드포스트](../samples/Duxel.Gallery/WindpostPage.cs)는 3D 장면의 해상도만 바꿉니다. |
| 그리는 횟수 줄이기 | [프레임 목표](rendering.ko.md#그리는-횟수-줄이기) · [윈드포스트 화면](../samples/Duxel.Gallery/WindpostPage.cs) | 0.7.1부터 쓸 수 있습니다. 3D 배율을 자동으로 조절한다면 [UiDynamicResolution](../src/Duxel.Core/UiDynamicResolution.cs)에도 같은 목표를 지정하세요. |
| 3D 세계의 빛 | [빛 격자](light-grid.ko.md) · [등불 마당](../samples/Shared/LanternYard.cs) | 0.7.2부터 쓸 수 있습니다. [UiLightGrid](../src/Duxel.Core/UiLightGrid.cs)가 알려 준 칸을 채우고 `UiLayer3D.LightGrid`에 지정하세요. `MeshBatch`에서는 Duxel.Game 0.7.3부터 지원합니다. |
| Fluent 2 입력란 추가 | [Quick Note YAML](../samples/fba/fluent_dsl_quickstart/QuickNote.duxel)과 [app.cs](../samples/fba/fluent_dsl_quickstart/app.cs) | `bind: Note`는 입력값을 연결하고 `read: Status`는 `onPreview`에서 바꾼 값을 표시합니다. |
| YAML 화면 추가 | [시작 파일](../samples/fba/fluent_dsl/app.cs), [화면](../samples/fba/fluent_dsl/Views)과 [동작](../samples/fba/fluent_dsl/Actions) | 시작 파일을 기준으로 `DuxelViewFiles`와 `#:include`의 경로를 확인하세요. |
| Material 3 화면 만들기 | [필터 YAML](../samples/Duxel.Material3.Sample/MaterialFilters.duxel), [Program.cs](../samples/Duxel.Material3.Sample/Program.cs)와 [프로젝트 파일](../samples/Duxel.Material3.Sample/Duxel.Material3.Sample.csproj) | 일부 코드만 가져올 때는 테마, 이벤트 처리기와 앱에 등록한 위젯을 먼저 확인하세요. |
| C#만 사용하기 | [현재 패키지로 만든 예제](getting-started-fba.ko.md)와 [호스트 파일](../samples/fba/Host) | 호스트와 [위젯 패키지](widget-sets.ko.md)를 선택하세요. 갤러리에서 복사한 코드가 예제 전용 함수를 쓰는지도 확인하세요. |
| 시스템 테마 따르기 | [호스트 설정](../src/Duxel.Core/UiImmediateContext.cs) · [원형 전환 검사](../tests/Duxel.Graphics.Tests/ThemeTransitionRenderingTests.cs) | 0.7.3의 `ui.SystemColorScheme`과 사용자가 고른 모드를 구분하세요. 색상이 달라지면 버튼 중심에서 전환합니다. |
| 밀도와 분할선 적용 | [일반과 Compact](widget-sets.ko.md#fluent-2-밀도와-분할선) · [갤러리 컨테이너](../samples/Duxel.Gallery/LayoutPage.cs) | 0.7.3의 `Fluent2Density`와 `Dux.SplitView`를 확인하세요. 직접 그리는 영역은 `ui.Splitter`가 반환한 좌표를 사용합니다. |

## Material 3

[구성요소 목록](material3-coverage.tsv)에서 AndroidX 이름을 찾고 같은 행의 **DuxelApi** 이름을 [갤러리 코드](../samples/Duxel.Gallery/MaterialWidgetExamples.cs)에서 검색하세요. 예를 들어 `MultiChoiceSegmentedButtonRowScope.SegmentedButton`은 Duxel에서 `MultiChoiceSegmentedButton`입니다. 각 위젯의 동작은 [Material 3 안내](material3-coverage.ko.md)에서 확인하세요.

0.7.3은 152개 항목을 모두 C# 공개 메서드로 제공합니다. YAML에서 직접 선언할 수 있는 항목은 145개입니다. 아래 7개는 부모 위젯에서 설정하세요.

| `Material.` 뒤에 쓰는 C# 메서드 | YAML에서 설정할 위치 |
| --- | --- |
| `DropdownMenuGroup`, `DropdownMenuItem` | `DropdownMenu` → `groups` → `items` |
| `CheckableDropdownMenuItem` | 항목의 `checked`에 상태 연결 |
| `SelectableDropdownMenuItem` | 항목에 `radioGroup`을 지정하고 같은 `radioSelection` 상태 연결 |
| `ExposedDropdownMenu` | `ExposedDropdownMenuBox` → `items` |
| `FloatingActionButtonMenuItem` | `FloatingActionButtonMenu` → `entries` |
| `SegmentedButton` | `SingleChoiceSegmentedButtonRow` → `items` |

### 세 가지 항목이 있는 메뉴 만들기

새 폴더에 아래 두 파일을 저장하세요. 이 예제에는 Material 3와 컴파일러만 있으면 됩니다. **Pin option**을 선택한 뒤 정렬 순서를 바꿔 보세요. 메뉴가 닫히면 **Show presets**로 다시 여세요. 정렬 순서를 바꿔도 고정 여부가 유지되는지 확인하세요.

**`NestedMenu.duxel`**

~~~yaml
schema: 1
screen: NestedMenu
using: [Material]
state:
  Open: true
  Command: ''
  Flag: false
  Sort: first
view:
  DropdownMenu:
    label: Presets
    anchor: { Switch: { label: Show presets, value: { bind: Open } } }
    expanded: { bind: Open }
    selected: { bind: Command }
    groups:
      - label: Menu group
        items:
          - { value: save, label: Save command }
          - { value: pinned, label: Pin option, checked: { bind: Flag } }
          - { value: first, label: First sort, radioGroup: Order, radioSelection: { bind: Sort } }
          - { value: other, label: Other sort, radioGroup: Order, radioSelection: { bind: Sort } }
~~~

**`app.cs`**

~~~csharp
#:package Duxel.Dsl@0.7.11
#:package Duxel.Material3@0.7.11

using Duxel.App;
using Duxel.Generated.Views;
using Duxel.Material3;

using var menu = NestedMenuView.Create(requestFrame: DuxelApp.RequestFrame);
DslHost.Run(DuxelApp.Options(menu.View, title: "Presets", width: 480, height: 360) with
{
    Design = Material3Theme.Light,
    Debug = new() { LogStartupTimings = true }
}, args);
~~~

**Windows · PowerShell**

~~~powershell
dotnet run --file app.cs
~~~

**Linux · Bash**

~~~bash
dotnet run --file app.cs -- "$(fc-match -f '%{file}' sans-serif)"
~~~

## 문제를 소스에서 확인하기

| 증상 | 먼저 확인할 곳 |
| --- | --- |
| 화면 클래스가 생성되지 않음 | `screen` 이름, [파일 검색과 호스트 선택](../src/Duxel.Dsl.Generator/Duxel.Dsl.targets), [코드 생성](../src/Duxel.Dsl.Generator/DslGenerator.cs)을 확인하세요. 기본 검색 범위는 프로젝트 옆의 `*.duxel`입니다. |
| 위젯을 찾지 못하거나 같은 이름이 여러 개임 | [패키지와 가져오기 규칙](dsl.ko.md#duxeldsl-사용), [위젯 등록](../src/Duxel.Dsl.Generator/DslWidgetSets.cs)을 확인하세요. 두 디자인을 함께 쓰면 위젯 앞에 그룹 이름을 붙이세요. |
| 콜백이나 인수 형식이 맞지 않음 | [콜백 생성 코드](../src/Duxel.Dsl.Generator/DslEmitter.cs), [상태](../src/Duxel.Core/UiState.cs), [레이아웃](../src/Duxel.Core/UiDeclarative.cs), [Fluent 입력란](../src/Duxel.Fluent2/Fluent.Widgets.cs), [Material 버튼](../src/Duxel.Material3/Buttons.cs)을 대조하세요. |
| 빌드는 됐지만 창이 뜨지 않음 | [앱 설정](../src/Duxel.App/DuxelApp.cs), [Windows](../src/Duxel.Windows.App/DuxelWindowsApp.cs) 또는 [Linux](../src/Duxel.Linux.App/DuxelLinuxApp.cs)의 시작 코드, [데스크톱 환경](linux-platform.ko.md)과 [Vulkan 요구 사항](rendering.ko.md)을 확인하세요. |

## AI에 변경과 검증을 함께 요청하기

> 내 앱의 패키지 버전을 확인하고 같은 태그의 소스를 읽어 줘. 위 메뉴에서 기존 선택 상태를 공유하는 세 번째 정렬 항목을 추가해 줘. Pin은 독립적으로 동작해야 해. 바꾼 YAML과 근거가 되는 코드를 보여 줘. 대상 앱을 실행하고 빌드 성공, 창 표시, 실제 항목 선택을 구분해서 알려 줘. 실행하지 못한 검사도 적어 줘.

## 배포 전 확인

0.4.774부터 Duxel 자체 코드는 [Apache License 2.0](../LICENSE)을 따릅니다. 앱의 배포 폴더에서 `Duxel.LICENSE.txt`와 `Duxel.NOTICE.txt`를 확인하고 [저작권 고지](../NOTICE)와 대조하세요. 타사 고지와 이전 패키지의 라이선스는 구분해서 보존하세요.

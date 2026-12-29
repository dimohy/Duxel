# Duxel DSL

Duxel 화면은 YAML로 작성하고 `.duxel` 파일로 저장합니다. 빌드할 때 `Duxel.Dsl` 소스 생성기가 화면과 바인딩, 타입이 지정된 상태를 C# 코드로 생성합니다. 패키지 의존성과 테마 설정은 [위젯 세트](widget-sets.ko.md)를 참고하세요.

## 공통 위젯으로 시작하기

0.7.4 소스와 이 소스에서 만든 패키지로 실행하는 예제입니다. 정식 패키지 0.7.3을 쓰는 예제는 [Quick Note](#quick-note-실행)를 참고하세요.

Windows나 macOS에서 아래 세 파일을 한 폴더에 저장하세요. 0.7.4 패키지가 있는 NuGet 소스를 등록한 환경에서 `dotnet run`을 실행합니다. [플랫폼별 테마 선택 방법](widget-sets.ko.md#앱에-넣을-테마-선택하기)을 참고하세요.

**Profile.csproj**

~~~xml
<Project Sdk="Microsoft.NET.Sdk">
  <Sdk Name="Duxel.Dsl" Version="0.7.4" />
  <PropertyGroup>
    <TargetFramework>net11.0</TargetFramework>
    <OutputType>Exe</OutputType>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
  </PropertyGroup>
</Project>
~~~

**Profile.duxel**

~~~yaml
schema: 1
screen: Profile
state:
  Name: "Duxel"
  Alerts: true
view:
  Column:
    - $spacing: 8
    - Text: { text: Profile }
    - TextField: { label: Name, value: { bind: Name } }
    - Switch: { label: Notifications, value: { bind: Alerts } }
    - Button: { label: Save, onClick: Save }
~~~

**Program.cs**

~~~csharp
using Duxel.App;
using Duxel.Generated.Views;

using var profile = ProfileView.Create(
    onSave: state => Console.WriteLine(state.Name.Value),
    requestFrame: DuxelApp.RequestFrame);
DuxelApp.Run(DuxelApp.Options(profile.View, "Profile", 480, 320));
~~~

YAML에는 `using`을 적지 않아도 됩니다. `Column`, `Row`, `SizedBox`는 배치를 정하고 `Text`, `Switch`, `Button`은 현재 테마를 따릅니다. 화면을 그대로 둔 채 테마를 바꾸면 입력값과 연결한 동작이 유지됩니다.

테마 전용 위젯은 `Glass.Card`처럼 한 곳에서 이름을 명시하거나 파일에서 `using: [Glass]`로 가져오세요. 이름을 해석할 때는 로컬 구성요소와 직접 가져온 그룹의 위젯을 먼저 찾습니다. 일치하는 이름이 없으면 공통 위젯과 레이아웃에서 찾습니다. 같은 이름이 여럿이면 `Widget.Button`이나 `Glass.Button`처럼 구분하세요. 기존 파일의 `using: []`는 공통 이름을 자동으로 찾지 않습니다. 테마 패키지를 추가해도 YAML의 이름을 해석하는 순서는 달라지지 않습니다.

`state`에서 참조하는 타입에도 같은 규칙을 적용합니다. 예를 들어 [셰이더 예제](../samples/Duxel.Gallery/YamlExamples/MaterialShaderText.duxel)에서는 `type: ShaderBrush`라고 씁니다. [알림 예제](../samples/Duxel.Gallery/YamlExamples/GalleryGlassToaster.duxel)처럼 `using: [Glass]`를 선언했다면 `type: Toaster`라고 쓰면 됩니다. 갤러리에서 `type:` 뒤에 커서를 놓고 Ctrl+Space를 누르면 미리보기에서 사용할 수 있는 타입이 나옵니다.

## Quick Note 실행

[.NET 11 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/11.0)와 Vulkan을 쓸 수 있는 그래픽 환경이 필요합니다. 저장소를 받은 뒤 루트에서 아래 명령을 실행합니다. [YAML 화면](../samples/fba/fluent_dsl_quickstart/QuickNote.duxel)과 [C# 진입 파일](../samples/fba/fluent_dsl_quickstart/app.cs)은 같은 폴더에 둡니다. 이 Fluent 2 예제는 [Duxel.Dsl 0.7.3](https://www.nuget.org/packages/Duxel.Dsl/0.7.3)을 사용합니다. 패키지는 같은 폴더의 `.duxel` 파일을 빌드와 파일 감시에 등록합니다.

~~~powershell
dotnet run --file samples/fba/fluent_dsl_quickstart/app.cs
dotnet watch --file samples/fba/fluent_dsl_quickstart/app.cs
~~~

한 번에 한 명령만 실행합니다. Linux에서는 그래픽 세션에서 설치된 글꼴을 함께 지정합니다. [Linux 설치 안내](linux-platform.ko.md)

~~~bash
dotnet run --file samples/fba/fluent_dsl_quickstart/app.cs -- "$(fc-match -f '%{file}' sans-serif)"
DOTNET_USE_POLLING_FILE_WATCHER=1 dotnet watch --file samples/fba/fluent_dsl_quickstart/app.cs -- "$(fc-match -f '%{file}' sans-serif)"
~~~

WSL에서 Windows 드라이브에 둔 저장소는 위 명령처럼 파일 변경을 폴링으로 확인합니다.

[Quick Note Hot Reload 예제](../README.ko.md#dotnet-watch로-실행-중인-화면-바꾸기)를 따라 창을 열어 둔 채 제목과 간격을 바꿔 보세요.

### 앱 실행 중 화면을 바꿀 때

| 변경 | 동작 |
| --- | --- |
| 문구나 간격을 바꾸거나 YAML 오류를 고침 | YAML에 오류가 있으면 해당 줄에 `DUXFD001`이 표시됩니다. 고친 뒤 저장하면 실행 중인 앱에 반영되고 입력과 미리 보기가 남습니다. |
| 바인딩 타입을 바꿈 | `dotnet watch`를 멈추고 상태 선언과 그 상태에 바인딩한 컨트롤을 함께 바꾼 뒤 다시 실행하세요. 새 프로세스는 YAML에 적은 초기값으로 시작합니다. |
| `.duxel` 화면을 추가함 | 진입 파일 옆이나 `DuxelViewFiles`로 지정한 경로에 파일을 추가하세요. `dotnet watch`를 다시 실행하면 새 화면의 C# 코드가 생성됩니다. |

## 갤러리에서 YAML 편집하기

저장소에서 `./run-gallery.ps1`을 실행하고 **YAML 실습실 → 메모 입력과 표시**를 여세요. 위젯 예제의 **YAML 편집**을 눌러도 해당 위젯을 쓰는 실습으로 이동합니다. 실습 74개 중 **위젯 테마 비교**에서 공통 위젯을 한꺼번에 살펴보거나, **공통 위젯**에서 하나를 골라 편집해 보세요. [실습 목록](../samples/Duxel.Gallery/GalleryYamlLessons.cs)에서 위젯별 `.duxel` 원본을 찾을 수 있습니다.

~~~yaml
schema: 1
screen: GalleryNote
state:
  Note: "Duxel"
view:
  Column:
    - $spacing: 12
    - Text: { text: "간단한 메모" }
    - TextField:
        label: "메모"
        value: { bind: Note }
    - Text: { text: { read: Note } }
    - Button: { label: "저장", onClick: Save }
~~~

1. `$spacing`을 12에서 24로 바꿔 보세요. 입력할 때마다 미리보기에서 간격이 바뀝니다. 새 줄에 `- But`를 입력하고 Tab을 누르면 버튼 코드가 들어갑니다. 중괄호 안에서 Ctrl+Space를 누르면 더 넣을 수 있는 속성이 보입니다. Enter로 선택하고 Esc로 목록을 닫습니다.
2. 미리보기의 **메모** 칸에 글을 쓰세요. 입력란은 `bind`로 `Note` 값을 바꾸고 그 아래 문구는 `read`로 같은 값을 읽습니다. **저장**을 누르면 실습실에 호출한 동작의 이름이 표시됩니다. 앱에서 실제로 저장할 코드는 C#에 작성합니다.
3. 마지막 줄의 닫는 중괄호를 지워 보세요. 오류가 난 위치를 알려 주고 직전까지 정상적으로 표시한 화면을 유지합니다. 중괄호를 다시 넣으면 편집한 결과가 나타납니다. **예제 초기화**는 선택한 실습을 처음 상태로 되돌리고 **YAML 복사**는 현재 코드를 복사합니다.

![그룹을 가져오지 않고 Column, Text, TextField, Button으로 작성한 메모 예제와 미리보기](images/gallery-yaml-playground.ko.png)

### NativeAOT로 배포한 뒤에도 편집할 수 있는 범위

[실습실](../samples/Duxel.Gallery/GalleryYamlPreview.cs)은 실행 중에 YAML을 읽고 [빌드할 때 생성한 코드](../samples/Duxel.Gallery/Gallery.Yaml.targets)를 통해 위젯과 바인딩을 연결합니다. Windows 갤러리를 NativeAOT로 배포해도 YAML의 화면 구성, 상태, 동작 이름을 바꿀 수 있습니다. 실습실에서 임의의 C#을 컴파일하거나 새 사용자 위젯을 불러오지는 않습니다. 직접 만든 동작을 연결하려면 복사한 뷰를 [C# 진입 파일](../samples/fba/fluent_dsl_quickstart/app.cs) 옆에 두고 해당 화면의 이벤트 처리 코드를 작성한 뒤 `Duxel.Dsl`로 앱을 빌드하세요.

[편집기 단축키와 인자 안내](widget-sets.ko.md#코드-편집기와-서식-있는-라벨) · [메모 예제 원본](../samples/Duxel.Gallery/YamlExamples/GalleryNote.duxel)

## Duxel.Dsl 사용

아래 파일 기반 앱은 배포된 **0.7.3**을 사용합니다. 이 버전에서 이름을 짧게 쓰려면 각 그룹을 직접 가져옵니다. 0.7.4에서는 [공통 위젯 예제](#공통-위젯으로-시작하기)처럼 가져올 그룹을 생략할 수 있습니다.

Fluent 2를 쓰려면 아래처럼 참조하고 `.duxel` 화면에 `using: [Fluent, Dux]`를 적습니다.

~~~csharp
#:package Duxel.Dsl@0.7.3
#:package Duxel.Fluent2@0.7.3
~~~

Material 3를 쓰려면 아래처럼 참조하고 `.duxel` 화면에 `using: [Material, Dux]`를 적습니다.

~~~csharp
#:package Duxel.Dsl@0.7.3
#:package Duxel.Material3@0.7.3
~~~

두 경우 모두 `Duxel.Generated.Views`의 `DslHost.Run(options, args)`로 앱을 실행합니다. 기존 앱을 `Duxel.Dsl`이 포함된 릴리스로 올릴 때는 `Duxel.FluentDsl` 참조를 `Duxel.Dsl`로 바꾸고 위젯 패키지도 같은 버전으로 맞춥니다. 기존 `.duxel` 파일과 `using` 선언은 그대로 쓸 수 있습니다. 기존 앱의 `FluentDslHost.Run` 호출도 동작합니다.

0.7.3에서 Liquid Glass를 쓰려면 `Duxel.Dsl`과 `Duxel.LiquidGlass`를 0.7.3으로 맞추고 `using: [Dux, Glass]`를 추가하세요. [0.7.4 예제](liquid-glass.ko.md#yaml로-화면-만들기)는 `Glass`만 가져옵니다.

같은 결과를 재현하려면 위 예제처럼 두 패키지의 버전을 고정하세요. 최신 안정판을 받으려면 두 참조의 버전을 모두 `@*`로 바꾸고, 미리 보기까지 포함하려면 `@*-*`를 쓰세요. [NuGet의 유동 버전](https://learn.microsoft.com/ko-kr/nuget/concepts/dependency-resolution#floating-versions)을 쓰면 패키지마다 다른 버전이 선택될 수 있습니다. 새 버전을 확인할 때는 시작 파일이 있는 폴더에서 아래 명령을 실행하세요. 두 패키지의 버전이 맞는지 확인한 뒤 앱을 다시 시작하세요.

~~~sh
dotnet restore app.cs --force-evaluate --no-http-cache
~~~

## 화면 6개가 있는 예제 실행

~~~sh
dotnet run --file samples/fba/fluent_dsl/app.cs
~~~

Linux에서는 이 명령에도 `-- "$(fc-match -f '%{file}' sans-serif)"`를 붙입니다.

[FBA 진입 파일](../samples/fba/fluent_dsl/app.cs)은 `DuxelViewFiles=Views/**/*.duxel`로 YAML 화면 6개를, `#:include Actions/*.cs`로 C# 동작 파일을 포함합니다. 경로는 진입 파일을 기준으로 적습니다. 개별 YAML 경로를 세미콜론으로 나눠 지정할 수도 있습니다. 패키지는 YAML을 컴파일러와 파일 감시에 전달합니다. 프로젝트 파일을 쓰는 앱에서는 `AdditionalFiles`로 YAML 파일을 지정할 수 있습니다.

운영체제마다 같은 진입 파일에서 `DslHost.Run(options, args)`를 호출합니다. 빌드할 때 패키지가 운영체제에 맞는 호스트를 선택합니다. 런타임 식별자를 지정하면 해당 대상을 따릅니다. Linux에서는 명령줄로 설치된 글꼴을 받습니다. 0.7.4 소스에서는 macOS에서 [AppKit과 Metal을 쓰는 호스트](macos.ko.md)를 선택합니다. Mac에서 실행하려면 이 소스로 만든 패키지를 같은 버전으로 맞추세요. macOS 전용 위젯을 짧은 이름으로 쓸 때는 `using: [Glass]`를 추가하면 됩니다.

| 메뉴 | 해 볼 동작 | YAML |
| --- | --- | --- |
| Settings | 이메일 주소를 편집하고 알림을 켠 뒤 저장합니다. | [NotificationSettings](../samples/fba/fluent_dsl/Views/NotificationSettings.duxel) |
| Notes | 여러 줄로 초안을 쓰고 후속 작업으로 표시한 뒤 검토하거나 지웁니다. | [WorkNotes](../samples/fba/fluent_dsl/Views/WorkNotes.duxel) |
| Progress | 슬라이더로 진행률을 바꾸고 그 값을 기록하거나 초기화합니다. | [TransferProgress](../samples/fba/fluent_dsl/Views/TransferProgress.duxel) |
| Checklist | 릴리스 조건을 체크한 뒤 평가하면 배지에 현재 상태가 표시됩니다. | [ReleaseChecklist](../samples/fba/fluent_dsl/Views/ReleaseChecklist.duxel) |
| Tools | 두 열로 배치한 단추 네 개로 카운터 값을 바꿉니다. | [QuickTools](../samples/fba/fluent_dsl/Views/QuickTools.duxel) |
| About | 읽기 전용으로 구성한 화면을 엽니다. | [About](../samples/fba/fluent_dsl/Views/About.duxel) |

앱은 각 화면의 인스턴스를 하나씩 유지하므로 다른 메뉴로 갔다가 돌아와도 초안이나 체크 상태가 남습니다.

## 예제 동작 화면

Windows에서 파일 기반 앱을 실행하고 각 예제를 조작한 뒤 찍은 화면입니다.

| 작업 노트 | 전송 진행률 |
| --- | --- |
| ![초안 두 줄에 후속 작업을 체크하고 검토 결과를 표시한 화면](images/fluent-dsl-notes.jpg) | ![슬라이더와 진행률 막대가 67.5퍼센트를 가리키고 아래에 기록한 값이 표시된 화면](images/fluent-dsl-progress.jpg) |
| **릴리스 체크리스트** | **빠른 도구** |
| ![조건 세 가지를 체크하고 Ready 배지가 표시된 화면](images/fluent-dsl-checklist.jpg) | ![두 열로 배치한 도구 단추 아래에 두 배로 계산한 카운터 값 2가 표시된 화면](images/fluent-dsl-tools.jpg) |

## 화면 작성

```yaml
schema: 1
screen: Settings
state:
  Email: ""
  Status: 준비
view:
  Column:
    - $spacing: 12
    - TextField: { label: 이메일, value: { bind: Email } }
    - Button: { label: 저장, onClick: Save }
    - Text: { text: { read: Status } }
```

[공통 위젯 예제](../samples/Duxel.Gallery/YamlExamples/GalleryWidgetThemes.duxel)와 [라디오 버튼 예제](../samples/Duxel.Gallery/YamlExamples/GalleryWidgetRadioGroup.duxel)에서 아래 속성을 확인할 수 있습니다.

| 공통 위젯 | YAML 속성 |
| --- | --- |
| `Text` | `text`에 문자열이나 `{ read: Name }`을 지정합니다. |
| `Button` | `label`과 `onClick`으로 동작을 연결합니다. 주된 작업에는 `role: Primary`를 지정할 수 있습니다. |
| `TextField` | `label`, 문자열과 연결할 `value`, 선택 속성 `maxLength`와 `width` |
| `Switch`, `Checkbox` | `label`과 참·거짓 상태에 연결할 `value` |
| `Select` | `label`, `selection`, `items`를 지정합니다. 각 항목에는 `value`와 `text`를 씁니다. |
| `RadioGroup`, `SegmentedControl` | `label`, `selection`, `items`를 지정합니다. 각 항목에는 `value`와 `label`을 씁니다. |
| `Slider` | `label`과 실수 상태에 연결할 `value`를 지정합니다. `minimum`, `maximum`, `step`, `width`를 조절할 수 있습니다. |
| `ProgressBar` | `label`, 0~1 사이의 값을 읽을 `progress`, 선택 속성 `width` |

0.7.4에서 이 화면은 현재 테마를 따릅니다. Fluent 2 전용 입력란이 필요한 곳에서는 `Fluent.Input`을 쓰세요. 파일 전체에서 짧게 `Input`으로 쓰려면 `using: [Fluent]`를 추가합니다. 이때 `Button`도 Fluent 2 버튼을 가리킵니다. 공통 버튼을 유지하려면 그 자리에 `Widget.Button`을 쓰세요.

### 한 화면에 두 테마를 함께 표시하기

테마를 전환할 때는 패키지를 여러 개 참조해도 `Text`로 충분합니다. 두 테마의 위젯을 동시에 표시하려면 아래처럼 이름을 구분하세요. 이 예제는 0.7.4에서 앱이 `Duxel.Fluent2`와 `Duxel.Material3`를 모두 참조할 때 동작합니다.

~~~yaml
schema: 1
screen: Mixed
view:
  Column:
    - Fluent.Text: { text: Fluent title }
    - Material.Text: { text: Material title }
~~~

### 테마 전용 옵션과 레이아웃

`Fluent.Menu`는 직접 만든 `anchor` 위젯에 메뉴를 붙입니다. `expanded`는 불리언 상태에, `selected`는 문자열 상태에 연결하고, 표시할 값은 `choices`에 적습니다. 바깥을 누르거나 Esc를 누르거나 보조 기술로 메뉴를 접으면 `onDismissRequest`에 지정한 동작을 호출합니다. 메뉴를 닫으려면 이 동작에서 열림 상태를 끕니다. `useWindowWorkArea: true`를 지정하면 창의 작업 영역 안에 메뉴를 배치합니다. `Dux.Menu`도 같은 바인딩을 지원하며 현재 테마를 따릅니다.

`dismissOnBack: true`를 지정하면 뒤로 가기 키나 Alt+왼쪽 화살표로도 같은 닫기 요청을 보냅니다. 이 옵션은 Esc 동작과 별개입니다.

`maximumWidth`를 지정하면 `Fluent.Menu`와 `Dux.Menu`가 메뉴 항목을 그 너비 안에 배치합니다. 창에 남은 공간이 더 좁으면 그 공간에 맞춥니다.

`Fluent.TabList`는 각 탭의 고유한 이름을 선택값으로 사용합니다. `selected`에 null을 허용하는 문자열 상태를 연결하고 `scroll`을 지정하면 가로로 스크롤할 수 있습니다. 양끝 여백, 탭의 최소 너비, 선택 탭 가운데 배치는 각각 `edgePadding`, `minimumTabWidth`, `centerSelectedTab`으로 설정합니다.

`scroll.offset`을 바인딩하면 읽기 시작점에서 잰 스크롤 위치를 읽고 바꿀 수 있습니다. `maximumOffset`, `viewportWidth`, `isAnimating`은 이동 범위와 표시 영역의 너비, 전환 상태를 알려 줍니다. `animateSelection: true`를 지정하면 선택한 탭으로 부드럽게 스크롤합니다. `animatedTarget`에 널 허용 실수를 바인딩하면 앱에서 직접 이동할 위치를 지정할 수 있습니다. 탭 행은 요청을 받은 뒤 값을 비웁니다.

탭 행을 가로로 쓸면 손을 뗀 뒤에도 잠시 스크롤합니다. 행을 다시 터치하면 멈춥니다. `scroll.touchFling: false`를 지정하면 손을 뗀 위치에서 바로 멈춥니다.

접근성 도구로 행을 스크롤하거나 화면 밖 탭을 표시할 수 있습니다. `scroll.fillViewportWidth: true`는 모든 탭이 들어갈 때도 행이 전체 너비를 채우도록 합니다. `showEdgeActions`와 `showOverlayScrollbar`로 양끝 메뉴와 오버레이 스크롤바를 각각 켜고 끌 수 있습니다.

`Padding`처럼 자식을 하나 받는 컨테이너 바로 아래에 위젯을 적을 수 있습니다. `Column`처럼 여러 자식을 받으면 화면에 놓을 순서대로 위젯을 나열합니다. 컨테이너 속성이 있으면 목록의 첫 항목에 적습니다. 예를 들어 `UniformGrid`의 첫 항목을 `- { columns: 2, spacing: 8 }`로 쓰면 됩니다. `child`, `children`으로도 자식을 지정할 수 있습니다. 컨테이너 하나에는 한 가지 문법을 사용하세요.

기본 레이아웃 속성 앞에 `$`를 붙이면 같은 깊이에 있는 자식 위젯과 구분할 수 있습니다. 목록에서는 자식 사이에도 `$` 속성을 적을 수 있습니다. 맵에서 `$spacing`과 `spacing`은 같은 속성을 가리킵니다. 각 속성은 한 번만 지정하세요.

```yaml
Column:
  - $spacing: 8
  - Text: { text: 제목 }
  - Text: { text: 설명 }
```

| 위젯 | YAML 속성 |
| --- | --- |
| `Column`, `Row` | `children`, 선택 속성 `spacing` |
| `Padding` | `all`, `child` |
| `Wrap` | `children`, 선택 속성 `spacing`과 `runSpacing` |
| `UniformGrid` | `columns`(양의 정수), `children`, 선택 속성 `spacing`(가로·세로 간격)과 `rowHeight` |
| `Stack` | `children`, 선택 속성 `fit`은 `Loose`, `Expand`, `Passthrough` 중 하나. `Expand`를 쓰려면 부모가 너비와 높이의 상한을 정해야 합니다. 목록 뒤쪽의 위젯이 앞쪽 위젯 위에 그려집니다. |
| `SizedBox` | `child`, 선택 속성 `width`와 `height` |
| `ScrollView` | `child`, 선택 항목 `axis`(`Vertical`, `Horizontal`, `Both`), `width`, `height`, 마우스로 세로로 끌려면 `allowMouseContentDrag: true`를 지정합니다. `stableScrollbarGutter: true`로 설정하면 스크롤바가 나타나기 전에 자리를 확보해 내용이 바뀌어도 표시 영역의 크기를 유지합니다. 메뉴처럼 안쪽에 휠을 처리하는 위젯이 없을 때만 `ownsWheelInput: true`로 설정하세요. 휠로 이동한 위치에서 바로 내용을 그립니다. |
| `PageSwitch` | `selected: { ref: Page }`로 정수 상태를 참조합니다. `children`에 화면을 순서대로 적으며 첫 화면의 번호는 0입니다. |
| `Animate` | `active: { ref: Moving }`의 값에 따라 자식 위젯의 모습을 바꿉니다. [위젯에 애니메이션 넣기](#위젯에-애니메이션-넣기)를 참고하세요. |
| `Fluent.Text` | `text`(문자열 또는 `read`), 선택 속성 `style`(글자 스타일)과 `options` |
| `Fluent.Input`, `Fluent.Textarea` | `label`, `value`(문자열 바인딩), 선택 속성 `maxLength`, `width`, `textLayoutState`, `onTextLayout`, `textGeometricTransform`. Textarea에서는 `height`도 지정할 수 있습니다. |
| `Fluent.Switch`, `Fluent.Checkbox` | `label`, `value`(bool 바인딩) |
| `Fluent.Button` | `label`, `onClick`(C# 콜백 이름) |
| `Fluent.Slider` | `label`, `value`(float 바인딩), `minimum`, `maximum`, 선택 속성 `step`(양수), `onValueChangeFinished`(값 변경 완료 동작), `interactionSource`(상호작용 상태 참조) |
| `Fluent.ProgressBar` | `value`(0 이상의 수 또는 float `read`), 선택 속성 `maximum`(양수, 기본값 100)과 `height`(양수, 기본값 2) |
| `Fluent.Badge`, `Fluent.Divider` | `text`(문자열 또는 문자열 `read`). Divider에서는 생략할 수 있습니다. |
| `Fluent.Card` | `title`, `child` |

크기와 간격에는 0 이상의 유한한 수를 씁니다. `UniformGrid`는 부모가 너비의 상한을 정해 줘야 합니다. 필요하면 `SizedBox`로 감싸서 너비를 지정합니다. 슬라이더의 `maximum`은 `minimum`보다 커야 하며 두 값의 차이도 유한해야 합니다.

`PageSwitch`는 선택한 화면을 만들고, 선택이 바뀌면 이전 화면을 정리합니다. 탭이나 탐색 위젯에도 `{ bind: Page }`로 같은 상태를 연결합니다. 화면을 오간 뒤에도 유지할 값은 상위 화면의 `state`에 적습니다. [화면 전환 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

생성기는 `Duxel.Generated.Views`에 `SettingsState`와 `SettingsView`를 만듭니다. `Input`에 `value: { bind: Email }`을 쓰면 `UiState<string>`이 생깁니다. 한 화면에서 같은 이름을 참조한 곳은 이 상태를 함께 사용합니다. 위젯에서 기존 상태를 읽으려면 값의 타입에 맞춰 `{ read: 이름 }`을 씁니다. `state`에 문자열이나 bool, int의 초기값을 적을 수 있습니다. 35처럼 정수로 적은 초기값을 float로 만들려면 `{ type: float, initial: 35 }`처럼 타입을 지정합니다. 슬라이더가 바인딩으로 float 상태를 새로 만들면 초기값은 0입니다. Material 3 단일 선택 분할 버튼처럼 `UiBinding<string?>`를 받는 위젯은 초기값이 `null`인 상태를 만들 수 있습니다. 선택하지 않은 상태로 시작하려면 `{ type: string?, initial: null }`로 선언합니다. 기존 `string` 상태에 연결했다면 선택을 해제할 때 빈 문자열을 저장합니다. 스키마나 타입 오류가 생기면 컴파일러가 해당 YAML 위치를 알려 줍니다.

표시 형식을 지정하려면 `state`에 `Formatter: { type: TextDisplayTransformation }`을 선언하고, `Fluent.Input`이나 `Fluent.Textarea`에 `displayTransformation: { ref: Formatter }`를 지정합니다. 생성된 `Create(inputFormatter: ...)`에 콜백을 전달합니다. 콜백은 화면에 표시할 글자를 바꾸며, 바인딩에는 원문이 남습니다.

화면에 보이는 글자 일부에 서식을 적용하려면 `state`에 `Styler: { type: TextDisplayStyling }`을 선언한 뒤 입력란에 `displayStyling: { ref: Styler }`를 지정합니다. `Create(inputStyler: ...)`에 전달한 콜백은 표시 변환을 거친 문자열을 받으며, 서식을 적용할 UTF-16 범위를 반환합니다.

문단 서식을 적용하려면 `Paragraph: { type: TextDisplayParagraphStyling }`을 선언하고 `Fluent.Input`이나 `Fluent.Textarea`에 `displayParagraphStyling: { ref: Paragraph }`를 지정합니다. `Create(inputParagraph: ...)`에는 `UiTextParagraphStyleRange` 목록을 반환하는 콜백을 전달합니다. 여러 줄 입력란에서는 서식 범위가 바뀌는 지점부터 화면에 새 줄을 표시할 수 있습니다. 바인딩 값의 줄바꿈은 그대로 유지합니다. 한 줄 입력란에서는 표시 문자열 전체를 한 범위로 지정하세요.

여러 줄 입력란에서 줄 길이를 고르게 나누려면 콜백이 반환하는 문단 서식에 `Wrapping = new(UiParagraphBreakStrategy.Balanced)`를 지정합니다. 저장값의 줄바꿈은 그대로 유지합니다.

표시 문자열에 따라 문단의 읽기 방향을 정하려면 콜백에서 `TextDirection = UiTextParagraphDirection.Content`를 반환합니다. 방향을 정할 글자가 없으면 기본 텍스트 로캘을 따릅니다. `ContentOrLtr` 또는 `ContentOrRtl`을 지정하면 이 경우의 방향을 직접 정할 수 있습니다.

콜백에서 문단의 줄 높이를 지정할 때 `LineHeightStyle = new(UiLineHeightAlignment.Center, UiLineHeightTrim.Both)`를 함께 설정하면 글자를 줄 가운데에 놓고 문단의 위아래 여백을 줄일 수 있습니다.

색상 상태는 `{ type: color, initial: '#346656' }`처럼 선언합니다. `Material.Icon`의 `tintProvider`처럼 실행 중에 색상을 읽는 옵션에 `{ read: 이름 }`으로 연결할 수 있습니다.

```csharp
using var settings = SettingsView.Create(
    onSave : state => state.Status.Value = state.Email.Value,
    requestFrame : session.RequestFrame);

settings.State.Email.Value = "user@example.com";
```

앱에는 `settings.View`를 연결합니다. `onSave`는 위젯에서 편집한 바로 그 상태를 받습니다. 저장 동작은 같은 빌드에 포함한 다른 C# 파일에 둘 수 있습니다.

`Text: { style: Body1Strong, text: office, options: { fontFeatureSettings: "'liga' 0", fontStyle: Italic } }`로 Fluent 글자 스타일을 선택하고 합자와 기울임꼴을 설정할 수 있습니다. `localeList: "ja-JP, zh-Hans"`로 글자 모양을 결정할 때 참고할 언어와 우선순위를 지정합니다. C#에서는 `Fluent.Text`의 세 번째 인수로 `UiTextDefaults`를 전달합니다.

텍스트 옵션에 `textGeometricTransform: { scaleX: 1.35, skewX: -0.25 }`를 추가하면 글자를 가로로 늘리고 기울일 수 있습니다. C#에서는 `UiTextDefaults.TextGeometricTransform`에 지정합니다. 가로 배율은 글자가 차지하는 너비를 바꾸고, 기울기는 기준선을 중심으로 글자 모양만 바꿉니다.

`scaleX`가 음수이면 글자가 좌우로 뒤집히고 글자를 배치하는 방향도 바뀝니다. 0이면 글자의 가로 너비가 사라지고 커서 위치가 한곳에 모입니다.

텍스트 옵션에 `textMotion: Animated`를 지정하면 글리프의 윤곽선을 사용해 소수점 단위의 글자 크기와 위치를 유지합니다. C#에서는 `UiTextDefaults.TextMotion`을 사용합니다. `Input`과 `Textarea`에는 YAML에서 `textMotion`을 직접 지정하거나 C# 옵션의 `TextMotion`을 사용합니다. 상위 스타일에서 애니메이션용 표시 방식을 상속받았을 때는 `textMotion: Static`으로 일반 표시 방식을 지정할 수 있습니다.

`Input`과 `Textarea`에는 같은 값을 `textGeometricTransform` 속성에 적습니다. 커서, 선택 영역, IME 조합 문자열도 화면에 표시한 글자 위치를 따릅니다. C#에서는 입력란 옵션의 `TextGeometricTransform`을 지정합니다.

Windows에서 편집할 수 있는 `Input`이나 `Textarea`를 터치하면 시스템의 입력 설정에 따라 터치 키보드를 엽니다.

`TextField`에 `inputOptions: { keyboardOptions: { keyboardType: Email, showKeyboardOnFocus: true } }`를 지정하면 이메일용 키보드 배열을 전달하고 포커스를 받을 때 터치 키보드를 열어 달라고 요청합니다. C#에서는 `UiTextFieldOptions.KeyboardOptions`를 사용합니다. Windows가 터치 키보드를 표시할지 결정하며 입력할 수 있는 글자는 그대로입니다. X11 세션이 IBus를 선택하고 libibus 1.5.29 이상이 있으면 `capitalization`과 `autoCorrectEnabled`도 전달합니다. 그 밖의 X11 세션에서는 XIM을 사용합니다.

Fluent `TextField`에서 `inputOptions: { preserveLineBreaks: true }`를 지정하면 바인딩 값에 CR과 LF를 유지하면서 화면에는 한 줄로 표시합니다. C#에서는 `UiTextFieldOptions.PreserveLineBreaks`를 사용합니다. `SearchBox`에서는 YAML의 `options.preserveLineBreaks` 또는 C#의 `UiSearchBoxOptions.PreserveLineBreaks`를 지정합니다. 기본 설정에서는 붙여넣은 줄바꿈을 지웁니다.

여러 줄 `Textarea`에는 `preserveLineBreaks: true`를 위젯 속성으로 지정합니다. C#에서는 `UiMultilineInputOptions.PreserveLineBreaks`를 사용합니다. CRLF와 단독 CR을 값과 클립보드에 보존하고, 화면에서는 LF에서 줄을 나눕니다.

`state` 아래에 `EditorLayout: { type: TextInputLayoutState }`를 선언하고 입력란에 `textLayoutState: { ref: EditorLayout }`을 전달합니다. 줄과 커서 위치가 상태에 기록된 뒤 `onTextLayout`에 지정한 동작이 실행됩니다. C#에서는 `UiInputOptions` 또는 `UiMultilineInputOptions`의 `TextLayoutState`와 `OnTextLayout`을 사용합니다.

## 다른 .duxel 파일에서 위젯 재사용하기

`component`로 정의한 위젯은 같은 프로젝트의 다른 화면에서 이름으로 배치할 수 있습니다. 0.7.4에서는 아래 두 파일 모두 `using` 없이 공통 위젯과 레이아웃을 사용합니다.

`StatusCard.duxel`

```yaml
schema: 1
component: StatusCard
inputs:
  Title: string
  Enabled: { type: bool, bind: true }
state:
  Pinned: false
view:
  Column:
    - $spacing: 8
    - Text: { text: { read: Title } }
    - Switch: { label: Enabled, value: { bind: Enabled } }
    - Switch: { label: Pinned, value: { bind: Pinned } }
```

`Settings.duxel`

```yaml
schema: 1
screen: Settings
state:
  WifiEnabled: true
  BluetoothEnabled: false
view:
  Column:
    - $spacing: 12
    - StatusCard: { Title: Wi-Fi, Enabled: { bind: WifiEnabled } }
    - StatusCard: { Title: Bluetooth, Enabled: { bind: BluetoothEnabled } }
    - Switch: { label: Wi-Fi, value: { bind: WifiEnabled } }
```

`Pinned` 값은 배치한 위젯마다 따로 유지됩니다. Wi-Fi 스위치 두 개는 화면의 `WifiEnabled` 값을 공유합니다. 읽기 전용 입력에는 직접 값을 적거나 `{ read: ParentState }`로 상위 상태를 연결하세요. `bind: true`로 선언한 입력에는 `{ bind: ParentState }`로 양방향 연결을 설정합니다. 위젯에 `actions: [Open]`을 선언했다면 내부에서는 `onClick: Open`으로 연결하고, 배치하는 곳에서는 `onOpen: HandleOpen`으로 전달합니다. 화면의 C#에서 `HandleOpen`을 처리하거나, 상위 위젯의 동작으로 이어서 전달할 수 있습니다.

프로젝트 파일 또는 파일 기반 앱 옆의 `.duxel` 파일은 기본 규칙에 따라 자동으로 포함됩니다. 하위 폴더에 두었다면 `AdditionalFiles`나 `DuxelViewFiles`로 두 파일을 빌드에 포함하세요. 함께 컴파일하는 위젯의 이름은 서로 달라야 합니다. 가져온 위젯과 이름이 겹치면 `Components.StatusCard`로 지정하세요. 위젯이 서로 순환 참조하면 컴파일 오류가 발생합니다. C# 레이아웃에서는 생성된 `StatusCardView.CreateWidget`을 호출해 같은 위젯을 사용할 수 있습니다. 디버그 중 위젯 파일에 핫 리로드를 적용하면 열려 있는 YAML 화면에서 해당 위젯을 다시 만들고 화면 자체의 상태는 유지합니다.

갤러리에서 **Duxel → 화면 구성과 입력 → YAML 사용자 위젯**을 열면 `StatusCard`를 세 번 배치한 예제를 볼 수 있습니다. 카드나 빠른 설정에서 Wi-Fi, Bluetooth, VPN을 켜고 끌 수 있으며, 카드 고정은 각각 따로 설정할 수 있습니다. 같은 페이지에서 YAML 원본 두 개도 볼 수 있습니다.

## 검색란에 상태 연결하기

`Fluent` 그룹의 `SearchBox`에서 `text`를 문자열 상태에 연결합니다. 예를 들어 `SearchBox: { label: 파일 검색, text: { bind: Query } }`로 지정합니다. 지우기 버튼을 누르면 검색어와 입력기가 조합 중인 글자를 함께 지우고, 포커스는 검색란에 유지합니다.

검색어를 제출하려면 `options.keyboardOptions: { imeAction: Search, submittedQuery: { bind: SubmittedQuery }, onAction: SubmitSearch }`를 지정합니다. 제출값은 별도의 문자열 상태에 연결합니다. 입력기가 별도 검색 명령을 전달하면 아직 조합 중인 글자도 제출값에 포함되므로 `SubmitSearch`에서 바로 읽을 수 있습니다. Linux의 X11에서는 입력기가 XIM을 통해 `XF86Search` 키 심볼을 보내 이 명령을 전달할 수 있습니다.

## 선택 목록의 항목 꾸미기

`Dropdown`과 `Combobox`에서 항목 하나를 고르는 목록을 만들 수 있습니다. `slots`에는 라벨, 보조 문구, 앞쪽 또는 뒤쪽 위젯을 넣습니다. 선택한 항목의 앞쪽에만 표시하려면 `selectedLeading`을 사용합니다. 항목의 `text`는 검색, 접근성 이름, 선택 후 입력란 표시에도 쓰입니다. `selection`은 선택한 항목의 `value`를 저장합니다. `Combobox`에서는 검색어용 문자열 상태를 `text`에도 연결하고, `width` 같은 입력란 설정은 `options.field`에 지정합니다.

입력기의 글자 확정과 Enter가 함께 전달되면 `Combobox`는 `text`를 갱신하고 목록을 거릅니다. Enter를 다시 누르면 일치하는 항목을 선택해 `selection`을 갱신할 수 있습니다.

`Dropdown`, `Combobox`, `Select`의 목록은 창의 작업 영역 안에 표시됩니다. 호스트가 화면 키보드로 가려진 영역을 알려 주면, 열린 목록은 입력란 위로 이동하거나 높이를 줄여 스크롤할 수 있게 바뀝니다. C#과 YAML에서 같은 방식으로 동작합니다.

텍스트로 된 항목 하나를 고를 때는 `Select`를 사용합니다. `selection`에 선택값을 바인딩하고 `items`의 각 항목에 `value`와 `text`를 지정합니다. 목록에 아이콘, 보조 문구, 사용자 지정 위젯을 넣으려면 `Dropdown`을 사용하세요.

다른 창이 활성화되면 열린 선택 목록이 닫힙니다. 선택값은 그대로 유지됩니다.

```yaml
schema: 1
screen: WorkSite
using: [Fluent]
state:
  Site: { type: 'string?', initial: null }
view:
  Dropdown:
    label: Work site
    selection: { bind: Site }
    options: { width: 240, matchAnchorWidth: true }
    items:
      - value: main
        text: Main campus
        slots:
          supporting: { Text: { text: North entrance } }
      - { value: remote, text: Remote site, enabled: false }
```

## 위젯에 애니메이션 넣기

`Animate`로 위젯 하나나 레이아웃 전체를 감쌀 수 있습니다. 상태가 `false`면 `from`, `true`면 `to`에 적은 모습을 보여 줍니다. 처음에는 해당 모습을 바로 표시합니다. 이후 상태가 바뀌면 그 순간 화면에 보이는 모습부터 이어서 움직입니다.

```yaml
schema: 1
screen: Motion
state:
  Moving: false
view:
  Column:
    - Switch: { label: 미리보기 움직이기, value: { bind: Moving } }
    - Animate:
        active: { ref: Moving }
        durationMs: 480
        easing: OutCubic
        from: { scale: 0.92, opacity: 0.65 }
        to: { x: 28, y: 6, scale: 1.04, rotation: -4 }
        Text: { text: 미리보기 }
```

`x`와 `y`는 UI 픽셀 단위로 위치를 옮깁니다. `scale`은 양수 배율, `rotation`은 시계 방향 각도, `opacity`는 0~1 사이의 불투명도입니다. 생략하면 원래 위치와 크기, 회전 0도, 불투명도 1을 적용합니다. 확대·축소와 회전은 위젯 중앙을 기준으로 합니다. 위젯이 움직이면 마우스로 누를 수 있는 영역도 따라갑니다. 불투명도는 화면에 그리는 방식만 바꾸므로 값이 0이어도 위젯은 입력과 접근성 트리에 남습니다.

움직이는 위젯은 기본적으로 원래 배치 영역 밖까지 표시됩니다. `Animate`에 `clipToBounds: true`를 적으면 그리기와 포인터 입력을 원래 영역 안으로 제한합니다. 상위 위젯이나 스크롤 영역에서 지정한 클리핑도 적용됩니다. 포인터 입력은 회전한 위젯의 실제 영역을 기준으로 판정합니다.

기본 길이는 160ms입니다. 가속 방식은 `Linear`, `InOutSine`, `OutCubic` 중 하나를 고르거나 `curve: [x1, y1, x2, y2]`에 0~1 사이의 베지어 제어점 좌표 네 개를 적습니다. 길이가 0이거나 운영체제에서 모션 줄이기를 켜면 목표 모습이 바로 나타납니다. Fluent 2와 Material 3 모두 빌드할 때 같은 `Dux.Animate` 호출로 바뀝니다. [Material 3 YAML 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

## 화면이 갱신되는 시점

일반 앱은 VSync를 켜 두고 입력, 창 크기 변경, 화면 갱신 요청, 애니메이션 등으로 다시 그려야 할 때 프레임을 만듭니다. 사용자 입력과 별개로 화면 상태를 바꿀 때는 세션의 `RequestFrame`을 넘겨 앱을 깨웁니다.

## 배포 후보 검사

저장소 루트에서 PowerShell 7로 아래 명령을 실행하면 `Duxel.Dsl` 패키지를 새로 만듭니다. Fluent 2 예제와 Material 3, Liquid Glass를 사용한 앱에서 패키지를 복원하고 빌드합니다. 매번 새 출력 폴더를 지정하면 빈 패키지 캐시에서 시작합니다.

```powershell
./scripts/Test-DslPackage.ps1 -CandidateVersion 0.0.0-ci.1 -OutputDirectory ./artifacts/dsl-candidate
```

`-CandidateVersion`을 생략하면 Fluent 2 예제가 참조하는 공개 패키지를 검사합니다. Vulkan을 사용할 수 있는 데스크톱에서 `-Run`을 붙이면 앱이 시작되는지 확인합니다.

아직 공개하지 않은 호스트를 검사하려면 공통 런타임, 세 데스크톱 호스트, 세 위젯 세트와 `Duxel.Dsl` 패키지를 같은 폴더에 만듭니다. DSL 패키지 버전과 함께 그 폴더를 `-CandidateFeed`로 지정합니다.

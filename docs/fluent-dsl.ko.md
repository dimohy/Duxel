# Fluent 2 YAML 화면

Fluent DSL 화면은 YAML 문법으로 작성하고 `.duxel` 파일로 저장합니다. 컴파일러는 이 파일을 기존 Fluent 2 컨트롤과 Dux 레이아웃을 만드는 C# 호출로 컴파일합니다. 앱은 생성된 화면과 타입이 정해진 상태를 사용합니다. YAML 파서는 빌드에 사용하는 분석기 패키지에 들어 있습니다.

YAML 컴파일러는 Material 3와 외부 위젯 세트도 지원합니다. YAML에서 가져오는 위젯 세트의 패키지를 각각 참조하세요. [위젯 세트 안내](widget-sets.ko.md)

## Quick Note 실행

[.NET 11 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/11.0)와 Vulkan을 쓸 수 있는 그래픽 환경이 필요합니다. 저장소를 받은 뒤 루트에서 아래 명령을 실행합니다. [YAML 화면](../samples/fba/fluent_dsl_quickstart/QuickNote.duxel)과 [C# 진입 파일](../samples/fba/fluent_dsl_quickstart/app.cs)은 같은 폴더에 둡니다. `#:package` 지시문으로 [NuGet의 Duxel.FluentDsl](https://www.nuget.org/packages/Duxel.FluentDsl)을 참조합니다. 패키지는 같은 폴더의 `.duxel` 파일을 빌드와 파일 감시에 등록하고, 소스 생성기는 화면을 C#으로 변환합니다.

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

첫 공개 미리 보기인 `0.4.1-fluentdsl.8`에서 실행 중에 바인딩 타입을 바꾸면 앱이 종료될 수 있습니다. 이 버전에서는 타입을 바꾸기 전에 감시를 멈추세요.

## 최신 패키지 사용

직접 만든 `app.cs`에서 아래처럼 지정하면 NuGet이 미리 보기를 포함해 가장 높은 버전을 선택합니다.

~~~csharp
#:package Duxel.FluentDsl@*-*
~~~

안정 버전만 쓰려면 `@*`를 지정합니다. 미리 보기만 공개된 동안에는 `@*-*`를 사용하세요. 저장소 예제는 같은 동작을 재현할 수 있도록 검증한 버전을 고정합니다. [NuGet 버전 선택 규칙](https://learn.microsoft.com/en-us/nuget/concepts/dependency-resolution#floating-versions)

위젯 패키지를 분리한 버전을 쓰려면 YAML의 가져오기 목록에 맞춰 같은 런타임 버전의 `Duxel.Fluent2` 또는 `Duxel.Material3`를 추가하세요. [위젯 세트 선택](widget-sets.ko.md)

SDK는 기존 복원 결과를 재사용할 수 있습니다. 새 버전을 확인하려면 `app.cs`가 있는 폴더에서 아래 명령을 실행한 뒤 앱을 다시 시작하세요.

~~~sh
dotnet restore app.cs --force-evaluate --no-http-cache
~~~

## 화면 6개가 있는 예제 실행

~~~sh
dotnet run --file samples/fba/fluent_dsl/app.cs
~~~

Linux에서는 이 명령에도 `-- "$(fc-match -f '%{file}' sans-serif)"`를 붙입니다.

[FBA 진입 파일](../samples/fba/fluent_dsl/app.cs)은 `DuxelViewFiles=Views/**/*.duxel`로 YAML 화면 6개를, `#:include Actions/*.cs`로 C# 동작 파일을 포함합니다. 경로는 진입 파일을 기준으로 적습니다. 개별 YAML 경로를 세미콜론으로 나눠 지정할 수도 있습니다. 패키지는 YAML을 컴파일러와 파일 감시에 전달합니다. 프로젝트 파일을 쓰는 앱에서는 `AdditionalFiles`로 YAML 파일을 지정할 수 있습니다.

Windows와 Linux에서 같은 진입 파일의 `FluentDslHost.Run(options, args)`를 호출합니다. 빌드할 때 패키지가 운영체제에 맞는 호스트를 선택합니다. 런타임 식별자를 지정하면 해당 대상을 따릅니다. Linux에서는 명령줄로 설치된 글꼴을 받습니다.

예제는 `Duxel.FluentDsl`과 `Duxel.Fluent2`의 버전을 `0.4.349`로 지정합니다. YAML 컴파일러 패키지는 같은 버전의 Windows·Linux 호스트를 사용합니다. 두 호스트의 공통 런타임인 Duxel.App은 Vulkan 1.4까지 지원하며, Vulkan 1.2에서 동적 렌더링을 쓸 수 없으면 렌더 패스로 화면을 그립니다.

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
using: [Fluent]
state:
  Status: 준비
view:
  Dux.Column:
    - spacing: 12
    - Input: { label: 이메일, value: { bind: Email } }
    - Button: { label: 저장, onClick: Save }
    - Text: { text: { read: Status } }
```

`using: [Fluent, Dux]`를 쓰면 해당 파일에서 `Input`이나 `Column`처럼 짧은 이름을 쓸 수 있습니다. `Fluent.Input`처럼 전체 이름을 적어도 됩니다. 여러 그룹에 같은 이름이 있으면 전체 이름으로 위젯을 지정합니다.

Fluent DSL `0.4.1-fluentdsl.9`부터는 `Padding`처럼 자식을 하나 받는 컨테이너 바로 아래에 위젯을 적을 수 있습니다. `Column`처럼 여러 자식을 받으면 화면에 놓을 순서대로 위젯을 나열합니다. 컨테이너 속성이 있으면 목록의 첫 항목에 적습니다. 예를 들어 `UniformGrid`의 첫 항목을 `- { columns: 2, spacing: 8 }`로 쓰면 됩니다. 기존 `child`, `children` 문법도 쓸 수 있습니다. 컨테이너 하나에는 한 가지 문법만 사용하세요.

| 위젯 | YAML 속성 |
| --- | --- |
| `Dux.Column`, `Dux.Row` | `children`, 선택 속성 `spacing` |
| `Dux.Padding` | `all`, `child` |
| `Dux.Wrap` | `children`, 선택 속성 `spacing`과 `runSpacing` |
| `Dux.UniformGrid` | `columns`(양의 정수), `children`, 선택 속성 `spacing`(가로·세로 간격)과 `rowHeight` |
| `Dux.Stack` | `children`, 선택 속성 `fit`은 `Loose`, `Expand`, `Passthrough` 중 하나. `Expand`를 쓰려면 부모가 너비와 높이의 상한을 정해야 합니다. 목록 뒤쪽의 위젯이 앞쪽 위젯 위에 그려집니다. |
| `Dux.SizedBox` | `child`, 선택 속성 `width`와 `height` |
| `Dux.ScrollView` | `child`, 선택 항목 `axis`(`Vertical`, `Horizontal`, `Both`), `width`, `height`, 마우스로 세로로 끌려면 `allowMouseContentDrag: true` |
| `Dux.PageSwitch` | `selected: { ref: Page }`로 정수 상태를 참조합니다. `children`에 화면을 순서대로 적으며 첫 화면의 번호는 0입니다. |
| `Dux.Animate` | `active: { ref: Moving }`의 값에 따라 자식 위젯의 모습을 바꿉니다. [위젯에 애니메이션 넣기](#위젯에-애니메이션-넣기)를 참고하세요. |
| `Fluent.Text` | `text`(문자열 또는 `read`), 선택 속성 `style`(글자 스타일) |
| `Fluent.Input`, `Fluent.Textarea` | `label`, `value`(문자열 바인딩), 선택 속성 `maxLength`와 `width`. Textarea에서는 `height`도 지정할 수 있습니다. |
| `Fluent.Switch`, `Fluent.Checkbox` | `label`, `value`(bool 바인딩) |
| `Fluent.Button` | `label`, `onClick`(C# 콜백 이름) |
| `Fluent.Slider` | `label`, `value`(float 바인딩), `minimum`, `maximum`, 선택 속성 `step`(양수) |
| `Fluent.ProgressBar` | `value`(0 이상의 수 또는 float `read`), 선택 속성 `maximum`(양수, 기본값 100)과 `height`(양수, 기본값 2) |
| `Fluent.Badge`, `Fluent.Divider` | `text`(문자열 또는 문자열 `read`). Divider에서는 생략할 수 있습니다. |
| `Fluent.Card` | `title`, `child` |

크기와 간격에는 0 이상의 유한한 수를 씁니다. `UniformGrid`는 부모가 너비의 상한을 정해 줘야 합니다. 필요하면 `SizedBox`로 감싸서 너비를 지정합니다. 슬라이더의 `maximum`은 `minimum`보다 커야 하며 두 값의 차이도 유한해야 합니다.

`PageSwitch`는 선택한 화면을 만들고, 선택이 바뀌면 이전 화면을 정리합니다. 탭이나 탐색 위젯에도 `{ bind: Page }`로 같은 상태를 연결합니다. 화면을 오간 뒤에도 유지할 값은 상위 화면의 `state`에 적습니다. [화면 전환 예제](../samples/Duxel.Material3.Sample/MaterialFilters.duxel)

생성기는 `Duxel.Generated.Views`에 `SettingsState`와 `SettingsView`를 만듭니다. `Input`에 `value: { bind: Email }`을 쓰면 `UiState<string>`이 생깁니다. 한 화면에서 같은 이름을 참조한 곳은 이 상태를 함께 사용합니다. 위젯에서 기존 상태를 읽으려면 값의 타입에 맞춰 `{ read: 이름 }`을 씁니다. `state`에 문자열이나 bool, int의 초기값을 적을 수 있습니다. 35처럼 정수로 적은 초기값을 float로 만들려면 `{ type: float, initial: 35 }`처럼 타입을 지정합니다. 슬라이더가 바인딩으로 float 상태를 새로 만들면 초기값은 0입니다. Material 3 단일 선택 분할 버튼처럼 `UiBinding<string?>`를 받는 위젯은 초기값이 `null`인 상태를 만들 수 있습니다. 선택하지 않은 상태로 시작하려면 `{ type: string?, initial: null }`로 선언합니다. 기존 `string` 상태에 연결했다면 선택을 해제할 때 빈 문자열을 저장합니다. 스키마나 타입 오류가 생기면 컴파일러가 해당 YAML 위치를 알려 줍니다.

```csharp
using var settings = SettingsView.Create(
    onSave : state => state.Status.Value = state.Email.Value,
    requestFrame : session.RequestFrame);

settings.State.Email.Value = "user@example.com";
```

앱에는 `settings.View`를 연결합니다. `onSave`는 위젯에서 편집한 바로 그 상태를 받습니다. 저장 동작은 같은 빌드에 포함한 다른 C# 파일에 둘 수 있습니다.

## 위젯에 애니메이션 넣기

`Animate`로 위젯 하나나 레이아웃 전체를 감쌀 수 있습니다. 상태가 `false`면 `from`, `true`면 `to`에 적은 모습을 보여 줍니다. 처음에는 해당 모습을 바로 표시합니다. 이후 상태가 바뀌면 그 순간 화면에 보이는 모습부터 이어서 움직입니다.

```yaml
schema: 1
screen: Motion
using: [Dux, Fluent]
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

저장소 루트에서 PowerShell 7로 아래 명령을 실행하면 Fluent DSL 패키지를 새로 만들고 두 예제로 복원과 빌드를 검사합니다. 매번 새로운 출력 폴더를 지정하면 빈 패키지 캐시에서 시작합니다.

```powershell
./scripts/Test-FluentDslPackage.ps1 -CandidateVersion 0.0.0-ci.1 -OutputDirectory ./artifacts/fluent-dsl-candidate
```

`-CandidateVersion`을 생략하면 예제가 참조하는 공개 패키지를 검사합니다. Vulkan을 사용할 수 있는 데스크톱에서 `-Run`을 붙이면 앱 두 개를 직접 띄워 시작 동작도 확인합니다.

아직 공개하지 않은 호스트를 검사하려면 공통 실행 엔진, 두 호스트, Fluent DSL 패키지를 같은 폴더에 만듭니다. Fluent DSL 버전과 함께 그 폴더를 `-CandidateFeed`로 지정합니다.

# Liquid Glass

[English](liquid-glass.md) · [위젯 세트](widget-sets.ko.md) · [갤러리](gallery-navigation.ko.md)

0.7.6 소스에서 **Liquid Glass**는 macOS 27에 맞춘 테마입니다. 갤러리에서 위젯 34개와 데스크톱 설정, SweepPage 전환 효과를 확인할 수 있습니다. 검색창 위의 **예제 필터**에서 **Liquid Glass**를 고르면 전용 예제가 보입니다. **공통 항목 → 위젯 테마 비교**에서는 예제 위의 버튼으로 같은 위젯을 세 가지 테마로 비교할 수 있습니다. 갤러리의 사이드바와 도구 모음은 **설정 → 갤러리 테마**에서 따로 바꿉니다.

### 일반 위젯과 배경 위에 띄우는 위젯

여러 플랫폼에서 같은 화면을 쓴다면 `Widget.Button`, `Widget.Switch` 같은 [공통 위젯](widget-sets.ko.md#앱에-넣을-테마-선택하기)을 사용하세요. [YAML](dsl.ko.md#공통-위젯으로-시작하기)에서는 `Button`, `Switch`처럼 바로 씁니다. macOS 고유의 표현이 필요할 때는 `Glass.Toolbar`, `Glass.Stepper`, `Glass.Sheet`처럼 테마 전용 위젯을 호출하세요.

일반 버튼은 본문 배경에 맞춰 그립니다. 사진 위에 버튼을 띄울 때는 `new GlassButtonOptions { Style = GlassButtonStyle.Glass }`를 전달하세요. `GlassAppearance`를 직접 지정해도 유리 효과가 적용됩니다. 데스크톱 설정 예제에서는 라이트 모드와 다크 모드, 사이드바 색상 강도, 투명도 줄이기를 비교할 수 있습니다.

디자인 기준은 Apple의 [구성요소](https://developer.apple.com/design/human-interface-guidelines/components), [재질](https://developer.apple.com/design/human-interface-guidelines/materials), [움직임](https://developer.apple.com/design/human-interface-guidelines/motion) 안내를 참고하세요. 실제 AppKit 위젯을 기준으로 크기와 상태별 모양을 비교하는 방법은 [macOS 검증 안내](macos.ko.md#appkit과-화면-비교하기)에 있습니다. 아래 예제 중 버전이 0.7.3으로 표시된 항목은 공개 패키지로 실행할 수 있습니다.

[웹 갤러리에서 ActionButton을 열거나](https://duxel.slogs.dev/gallery/?lang=ko&page=Liquid%20Glass%20%2F%20ActionButton) [Windows나 Linux에서 갤러리 0.7.11을 실행하세요](../README.ko.md#갤러리-실행하기).

## 버튼 만들기

[Duxel.LiquidGlass](https://www.nuget.org/packages/Duxel.LiquidGlass/0.7.11)과 운영체제에 맞는 호스트를 같은 버전으로 설치하세요. .NET 8부터 11까지 지원하며 Fluent 2와 Material 3 없이도 사용할 수 있습니다.

```sh
dotnet add package Duxel.LiquidGlass --version 0.7.11
```

```csharp
using Duxel.Core;
using Duxel.LiquidGlass;

static UiWidget PlayButton(Action play) =>
    Glass.Button("Play", play, new(GlassSize.ExtraLarge,
        new(Tint: 0, Refraction: 1, Dispersion: 0.12f)));
```

사진이나 색이 있는 도형 위에 버튼을 놓아 보세요. 유리는 먼저 그린 배경을 읽어 빛이 굴절되는 모습을 표현합니다. 단색 배경에서는 가장자리만 달라 보일 수 있습니다. **Card → 흐림 효과**에서 가장자리, 방사형, 테두리의 굴절 방식을 비교할 수 있습니다. 굴절값을 음수로 주면 방향이 반대로 바뀝니다. 확대율, 반짝임, 포인터를 따라다니는 빛은 `GlassAppearance.Optics`로 조절하세요.

- 화면을 만들기 전에 `Glass.Tempo = GlassTempo.Quick`을 설정하면 공통 속도를 따르는 전환이 빨라집니다. 위젯별로 속도를 정하려면 스타일의 `Tempo`를 지정하세요.
- `Glass.InputWithAction`에 `Glass.Input`으로 만든 입력란과 제출 버튼을 넘기세요. 폭이 좁으면 버튼이 아래로 내려갑니다. 오류 메시지가 나타나면 버튼과 터치 영역이 함께 움직입니다.
- 숫자가 굴러가는 효과에는 `GlassCounter`를 사용하세요. 값이 바뀔 때 같은 위젯을 유지해야 합니다. **Tabs → 거리**에서 기간을 바꿔 보면 숫자가 움직입니다.

## 작업 버튼 사용해 보기

**ActionButton → 배포**에서 **운영 환경에 배포**를 누르세요. [갤러리 예제](../samples/Duxel.Gallery/GlassActions.cs)는 배포 과정을 로컬에서 재현합니다. 버튼에 진행 상태가 표시되고, 작업이 끝나면 완료 문구와 체크 표시가 나타나면서 버튼에서 물결이 퍼집니다. 동작 줄이기를 켜면 물결을 생략하고 작업 상태만 표시합니다.

버튼만 따로 보려면 **YAML 편집**을 열고 미리보기에서 **배포**를 누르세요. [YAML 예제](../samples/Duxel.Gallery/YamlExamples/GalleryGlassActionButton.duxel)는 `resetAfter: 1800`으로 설정해 1.8초 뒤에 처음 상태로 돌아갑니다. 버튼이 커졌다가 원래 크기로 돌아올 때 그림자가 아래쪽 여백에서 자연스럽게 옅어집니다. 스크롤 영역은 경계 밖을 잘라 내므로 영역 안에 그림자가 들어갈 여백을 두세요.

## 페이지 전환하기

페이지마다 컨트롤러 하나를 두고, 먼저 그린 화면을 읽을 수 있도록 바뀔 내용 뒤에 전환 효과를 배치하세요. 전환은 UI 스레드에서 시작합니다. 다음 예제는 버튼을 누르면 영수증을 표시하는 함수를 한 번 호출합니다. 동작 줄이기를 켰다면 곧바로 화면을 바꿉니다.

```csharp
static UiWidget Checkout(Action showReceipt, bool reduceMotion)
{
    var sweep = new GlassSweepController();
    return Dux.Column(new UiFlexOptions(Spacing: 16, MainAxisSize: UiMainAxisSize.Min),
        Glass.Button("Pay", sweep, showReceipt, GlassSide.Center),
        Glass.SweepPage(sweep, reducedMotion: reduceMotion));
}
```

비동기 작업을 연결하려면 [결제와 방향 선택 예제](../samples/Duxel.Gallery/GlassEffects.cs)를 참고하세요. **결제**에서는 결제 성공을 가정하고 버튼에서 녹색 파동을 내보냅니다. **방향과 색**에서는 출발점과 색을 바꿔 볼 수 있습니다. `sweep.SweepPage`를 직접 호출할 때 반환값이 `false`면 호출한 쪽에서 화면을 바꿔야 합니다. 기다리던 작업이 실패하면 화면을 바꾸지 않습니다. 오류는 `OnError`에서 처리하세요.

## YAML로 화면 만들기

0.7.6에서 `Column`은 바로 쓸 수 있습니다. 아래 예제에서는 `RangeSlider`와 유리 재질의 `Button`을 사용하기 위해 `Duxel.LiquidGlass`를 참조하고 `Glass`만 가져옵니다. 소스 생성기가 중첩된 옵션의 형식까지 검사합니다. [Fields.duxel](../tests/Fixtures/LiquidGlass/Fields.duxel)에서 슬라이더와 초기화 버튼을 골라 짧게 구성한 예제입니다.

```yaml
schema: 1
screen: Listening
using: [Glass]
state:
  Volume: { type: float, initial: 40 }
view:
  Column:
    - $spacing: 12
    - RangeSlider:
        label: "Volume"
        value: { bind: Volume }
        options: { width: 320, step: 5, refraction: 37 }
    - Button:
        label: "Reset volume"
        onClick: Reset
        options:
          size: Large
          appearance:
            tint: 0.2
            bend: Bezel
            refraction: -0.8
            dispersion: 0.12
            optics: { zoom: 1.1, rimShine: 0.4, cursorLight: false }
```

C#에서 `Duxel.App`과 `Duxel.Generated.Views`를 가져오고 초기화 동작을 연결하세요. 레이아웃에 `settings.View`를 넣고 창을 닫을 때까지 `settings`를 유지합니다. [실행 예제](../tests/Fixtures/LiquidGlass/Program.cs)에서 전체 코드를 볼 수 있습니다.

```csharp
using var settings = ListeningView.Create(onReset: state => state.Volume.Value = 40,
    requestFrame: DuxelApp.RequestFrame);
```

## 유리 효과 예제 76개 둘러보기

탭을 선택하면 미리 보기 아래에 해당 예제의 C# 코드가 나옵니다. **YAML 편집**에서는 그 페이지의 선언형 예제를 바꿔 볼 수 있습니다. **API 레퍼런스**에서 매개변수와 호출 방법을 확인하세요. 폭이 좁으면 탭 끝의 더보기 메뉴를 열어 나머지 예제를 고르세요.

| 갤러리 페이지 | 예제 |
| --- | --- |
| Button | 재생 · 크기와 색 농도 · 색 유리 · 링크 · 배경 덮개 · 모서리 · 당기기 · 직접 꾸민 버튼 |
| ActionButton | 배포 · 초기화와 재시도 |
| SlideToConfirm | 알람 · 간결하게 · 밀어서 전송 |
| ButtonGroup | 도구 모음 · 분할 버튼 · 세로 · 키보드 |
| Tabs | 거리 · 도구 · 아이콘 · 렌즈 끄기 |
| Badge | 신규 · 앱 타일 · 색상 조합 · 제품 · 하단 메뉴 · 색 농도와 속도 · 제목 옆 배지 |
| Card | 날씨와 일정 · 홈 화면 · 흐림 효과 |
| Accordion | 알약형 · 타일형 · 여러 항목 열기 |
| RangeSlider | 명도 · 색상 · 렌즈 비교 |
| Switch | 알림 · 색상 · 크기별 비교 |
| Checkbox | 이 기기 기억하기 · 색상 · 크기별 비교 |
| Select | 배송 · 외부에서 제어 |
| Input | 이메일 · 지우기 · 숫자 입력 |
| Search | 검색 · 추천 검색어 |
| DateReel | 보낼 시간 · 평일 선택 · 24시간제 |
| DropdownMenu | 옵션 · 늘이기 · 도구 모음 · 메뉴 유지 |
| Menu | 하위 메뉴 · 열리는 방향 · 보기 · 도구 모음 · 여러 단계 |
| Popover | 알림 설정 · 모달 |
| Dialog | 입력 양식 · 세로 배열 · 경고 · 카드 안에서 열기 · 확인 |
| Toaster | 알림 띄우기 · 알림 종류 · 메시지 · 알림 갱신 |
| SweepPage | 결제 · 방향과 색 · 빛의 띠 |

## 입력과 화면 표시

마우스로 클릭한 다음 Tab을 눌러 보세요. 키보드로 이동하면 초점 테두리가 나타납니다. **DropdownMenu → 옵션**을 마우스로 열고 아래쪽 방향키를 누르면 첫 명령으로 이동합니다. Enter로 다시 열면 처음부터 그 명령에 초점이 있습니다. Esc를 누르면 메뉴를 열었던 버튼으로 돌아갑니다. 선택 목록은 현재 값에서 시작합니다. **Toaster**에서는 F6으로 알림 목록에 초점을 옮길 수 있습니다.

Metal, Vulkan, WebGPU, WebGL 2 모두 Duxel이 그린 현재 화면을 사용합니다. 렌더러에 따라 글자 폭과 움직이는 배경이 굴절되는 모습이 조금씩 다를 수 있습니다. HTML 폼 전송, CSS 클래스, DOM 요소 참조에 해당하는 기능은 앱의 바인딩과 위젯 옵션으로 구현합니다. **DateReel**에서 분 단위를 설정한 뒤 숫자를 직접 입력하면 화면에 표시한 분과 같은 값으로 저장합니다.

기존 유리 효과와 예제 일부는 [웹 구현](https://github.com/bilalgursen/liquid-glass/tree/eb79ea775ff7f099145a2731c4468dc756337fbf/src/components/liquid-glass)과 [해당 프로젝트의 예제](https://liquidglass.onemorethink.dev/docs)를 참고했습니다. 원본의 캐러셀은 공개 API에서 제외된 실험용 구성요소입니다. [Liquid Glass UI](../src/Duxel.LiquidGlass/ThirdParty/LiquidGlass-LICENSE.txt), [Distortion Waves](../src/Duxel.LiquidGlass/ThirdParty/DistortionWaves-LICENSE.txt), [Glisse](../src/Duxel.LiquidGlass/ThirdParty/Glisse-LICENSE.txt)의 MIT 라이선스 고지문은 패키지의 `third-party/`에 들어 있습니다.

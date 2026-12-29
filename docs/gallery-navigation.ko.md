# Duxel Gallery 사용하기

[Windows 또는 Linux에서 갤러리를 실행](../README.ko.md#갤러리-실행하기)하거나 [macOS에서 현재 소스를 실행](macos.ko.md)하세요. 즉시 모드 GUI와 각 위젯 세트를 직접 조작하고 예제의 C# 코드를 볼 수 있습니다.

저장소 루트에서 Windows는 `./run-gallery.ps1`, Linux는 `./run-gallery-linux.ps1`, macOS는 `bash run-gallery-macos.sh`를 실행하세요. 아래 설명은 0.7.6 소스 기준입니다.

## 같은 위젯으로 테마 비교하기

검색창 위의 **예제 필터**는 사이드 메뉴와 검색 결과에 함께 적용됩니다. **모든 테마**를 고르면 전체 예제를 볼 수 있습니다. **공통 항목**에는 공통 위젯, 레이아웃과 종합 예제 등이 있습니다. **Fluent 2**, **Material 3**, **Liquid Glass**를 고르면 해당 테마의 전용 예제만 보입니다.

1. **모든 테마**나 **공통 항목**에서 **위젯 테마 비교**를 열고 프로필 이름과 알림 설정을 바꿔 보세요.
2. 예제 위의 세 버튼으로 테마를 바꾸면 입력값을 유지한 채 위젯의 모양과 동작을 비교할 수 있습니다.
3. **공통 위젯 → Widget.Switch → YAML 편집**에서 `Switch`의 표시 문구를 바꾸세요. 편집기에서 **위젯 테마**를 바꿔도 작성한 YAML이 유지됩니다.
4. 사이드 메뉴와 도구 모음의 모양은 오른쪽 위 **설정 → 갤러리 테마**에서 고른 뒤 **적용**을 누르세요. 다음 실행에도 이 설정이 유지됩니다. 밝은 모드와 어두운 모드는 따로 바꿀 수 있습니다.

공통 예제는 처음에 갤러리 테마를 따릅니다. **화면 구성과 입력 → 위젯 변환**에서 슬라이더를 움직인 뒤 페이지 상단의 **위젯 테마**를 바꿔 보세요. 같은 값으로 세 테마의 버튼과 체크박스, 슬라이더를 비교할 수 있습니다. 예제에서 고른 테마는 사이드 메뉴와 도구 모음에 영향을 주지 않습니다. 특정 테마의 전용 위젯은 해당 테마로 표시합니다. 왼쪽 위의 **예제 필터**는 메뉴에 표시할 항목만 고릅니다.

**공통 위젯**을 펼치면 **Widget.Button**부터 **Widget.Text**까지 하위 항목이 한 단계 안쪽에 표시됩니다. 그룹을 접어도 **위젯 테마 비교**와 **레이아웃 위젯**은 그대로 남고 보고 있던 예제도 열려 있습니다. 그룹 제목에 초점을 두고 왼쪽 방향키로 접거나 오른쪽 방향키로 펼칠 수 있습니다.

세 테마에서 사이드 메뉴를 휠로 움직이거나 스크롤바를 끌어 보세요. 포인터를 본문으로 옮기면 휠이 본문에 적용됩니다. **Widget.TextField**와 **Widget.Text**에서는 위젯 테마를 **Liquid Glass**로 고르고 입력란을 클릭해 보세요. 글자를 입력하는 동안 입력란 바깥에 둥근 테두리가 보이고 다른 곳을 클릭하면 사라집니다.

검색 중에 필터를 바꾸면 같은 검색어로 결과를 다시 보여 줍니다. 좁은 화면에서는 예제를 고를 때까지 메뉴가 열려 있습니다. [패키지 선택 방법](widget-sets.ko.md#앱에-넣을-테마-선택하기) · [YAML로 공통 화면 만들기](dsl.ko.md#공통-위젯으로-시작하기)

**렌더링 실험**에서 [텍스처 형식과 글꼴 아틀라스를 비교](texture-compression.ko.md#갤러리에서-비교하기)할 수 있습니다. 동시에 빌드할 때는 `./run-gallery.ps1 -BuildId review1`처럼 각 소스 실행기에 서로 다른 `-BuildId`를 지정하세요. 기본 실행기의 캐시와 구분해 저장합니다.

웹에서는 예제 필터 위에 갤러리 로고와 이름, 버전이 보입니다. 데스크톱에서는 창 제목에 버전이 표시돼 메뉴를 더 넓게 쓸 수 있습니다.

소스 갤러리에서 공통 위젯 10개와 레이아웃 위젯 21개를 확인할 수 있습니다. 전용 예제로는 Fluent 2 위젯 60개, Material 3 위젯 159개, [Liquid Glass](liquid-glass.ko.md) 위젯 34개가 있습니다. Liquid Glass에는 [macOS 27](macos.ko.md) 데스크톱 설정과 페이지 전환 효과도 있습니다. [갤러리 메뉴 코드](../samples/Duxel.Gallery/GalleryNavigation.cs)는 위젯으로 등록한 예제를 집계합니다. [Material 3 구현 현황](material3-coverage.ko.md)의 152개는 AndroidX 1.5.0의 공개 구성요소 이름을 센 결과입니다.

상단에는 화면 표시 순번(**P**), 그리기 횟수(**D**), 동적 버퍼와 스테이징 버퍼에 올린 데이터의 양(**U**), GPU에 저장해 둔 도형을 재사용한 횟수(**C**)가 표시됩니다. **윈드포스트 3D**에서 그림자를 켰을 때와 껐을 때 **D**를 비교해 보세요. 이 값에는 갤러리 UI를 그린 횟수도 포함됩니다. 장면 아래의 메시 묶음 수는 3D 장면만 집계합니다. 화면에 다시 그릴 부분이 없으면 **D**가 0일 수 있습니다. 이때 페이지 검사 결과인 `result.json`에는 `Repainted: false`가 기록됩니다.

**Fluent 컨트롤 → 입력과 선택**에서 [색 선택 예제](widget-sets.ko.md#fluent-2에서-색-선택하기)를 열어 보세요. **Carousel**에서 자동 재생을 켠 다음 마우스 포인터와 키보드 초점을 캐러셀 밖으로 옮기면 슬라이드가 넘어갑니다. 다른 창으로 전환하면 자동 재생이 잠시 멈춥니다.

## 즉시 모드 GUI

소스에서 실행한 갤러리의 **즉시 모드 GUI → 풍차 언덕**을 열어 보세요. 풍속을 바꾸고 **달밤**을 누른 다음 **일시 정지**를 눌러 보세요. 화면 아래 C# 예제에 바뀐 값이 표시됩니다. 오른쪽 위의 복사 버튼을 누르면 풍차 날개와 불빛, 강물을 [그리는 코드](../samples/Duxel.Gallery/ImmediatePage.cs)까지 가져올 수 있습니다.

[위젯과 입력](https://duxel.slogs.dev/gallery/?lang=ko&page=Widgets%20and%20input)에는 즉시 모드 GUI 예제가 48개 있습니다. **위젯 찾기**에 ‘버튼’이나 `InputDouble4`를 입력하세요. 좁은 화면에서는 **목록**을 눌러 예제를 고르거나 **이전**과 **다음**으로 이동합니다.

**플레이어 상태창**에서 **물약 사용**을 누르면 체력과 물약 사용 횟수가 바뀝니다. **회복 잠금**을 선택하면 버튼을 누를 수 없습니다. 미리 보기 아래에서 현재 값이 담긴 C# 코드를 복사할 수 있습니다.

![풍차 언덕 장면과 조작부](images/gallery-immediate.ko.png)

상태는 화면 객체에 보관하고 매 프레임 위젯을 호출합니다. `UseImmediateStyle()`은 화면의 밝은 테마나 어두운 테마에 맞춰 색을 정합니다. 함수가 끝나면 이전 스타일로 돌아갑니다.

```csharp
using Duxel.Core;

public sealed class WindPanel : UiScreen
{
    private float _speed = 6;
    private bool _lights = true;

    public override void Render(UiImmediateContext ui)
    {
        using var style = ui.UseImmediateStyle();
        ui.SliderFloat("풍속", ref _speed, 0, 12, .5f, "0.0");
        ui.Toggle("창가 불빛", ref _lights);
        if (ui.Button("초기화"))
        {
            _speed = 6;
            _lights = true;
        }
    }
}
```

앱 전체에 적용하려면 `UiContext.SetDesign`에 `UiImmediateDesign.Light` 또는 `UiImmediateDesign.Dark`를 전달하세요. `BeginGroup`과 `EndGroup`으로 세로로 쌓은 위젯을 묶고 `SameLine`을 호출하면 다음 위젯이 그룹 옆에 놓입니다.

## 위젯을 앱에 가져오기

1. 메뉴에서 **Button**을 찾고 예제를 조작해 보세요. 오른쪽 위 **API 레퍼런스**를 열면 `Fluent.Button`을 호출하는 코드와 인수, 기본값, 콜백을 볼 수 있습니다. 여러 API를 쓰는 예제는 위쪽 버튼으로 전환합니다.
2. 검색란에 `activated`를 입력해 클릭할 때 실행할 함수를 찾습니다. 검색어를 지우고 **예제 복사**를 누르면 호출 코드와 필요한 `using` 문이 복사됩니다. [파일 기반 앱](getting-started-fba.ko.md)에 붙여 넣고 콜백을 연결하세요.
3. **예제로 돌아가기**를 누르면 원래 화면으로 돌아옵니다. CodeView에서 원하는 부분을 복사하거나 **페이지 전체 C# 복사**로 구현 파일을 가져오세요. 전체 코드에 포함된 갤러리 전용 도우미와 프로젝트 참조는 앱에 맞춰 조정하세요.
4. **YAML 편집**이 있는 페이지에서는 관련 실습을 바로 열 수 있습니다. [YAML 실습실](dsl.ko.md#갤러리에서-yaml-편집하기)에서 코드를 바꾸고 미리보기를 직접 조작해 보세요. [CodeEditor와 서식 있는 라벨](widget-sets.ko.md#코드-편집기와-서식-있는-라벨)도 직접 시험할 수 있습니다.

**API 레퍼런스**나 **YAML 편집**에서 마우스 **뒤로 가기** 버튼 또는 Alt+←를 누르면 예제로 돌아갑니다. 마우스 **앞으로 가기** 버튼 또는 Alt+→를 누르면 직전 상세 화면이 열리고 검색어나 YAML 초안이 유지됩니다. 화면의 **예제로 돌아가기**를 누른 뒤에도 앞으로 갈 수 있습니다. 다른 상세 화면을 열면 앞으로 가기 대상도 바뀝니다.

레퍼런스는 갤러리를 빌드할 때 참조한 공개 API에서 생성됩니다. 패키지 버전이 다르면 해당 버전에서 인수와 기본값을 확인하세요.

| 관심 있는 기능 | 찾아볼 예제 |
| --- | --- |
| 입력과 컨트롤 | 입력 필드, 버튼, 스위치, 대화 상자와 MenuBar |
| 레이아웃 | Align, SizedBox, UniformGrid, 스크롤과 가상 목록 |
| 그래픽과 문서 | 이미지 파일 형식과 맞춤, SVG, Markdown, 렌더링 진단 |

0.4.773 이상 갤러리에서 **화면 구성과 입력 → 레이아웃 예제 → SplitView**로 이동하세요. 가운데 선을 끌어 두 영역의 너비를 바꿔 보세요. 분할선에 포커스가 있으면 좌우 방향키로 조금씩 옮길 수 있고, 두 번 클릭하면 처음 비율로 돌아갑니다. [밀도와 분할 화면 예제](widget-sets.ko.md)에서 코드와 적용 버전을 확인하세요.

설정에서 영어, 한국어, 일본어, 중국어 간체를 고를 수 있습니다.

Gallery에서 밝은 테마와 어두운 테마를 바꾸면 새 테마가 스위치 중앙에서 원형으로 퍼집니다. 앱에서도 이 효과를 쓰려면 `ui.RequestTheme`의 두 번째 인수로 `new UiThemeTransition(origin)`을 전달합니다. 중심점은 창 내부의 논리 좌표로 지정하며, 기본 전환 시간은 360ms입니다. `ui.RequestTheme(theme)`만 호출하면 테마가 즉시 바뀝니다. 시스템에서 동작 줄이기를 켠 경우에도 즉시 적용합니다.

## 종합 예제로 작업 흐름 익히기

| 예제 | 직접 해 볼 일 |
| --- | --- |
| [프로젝트 보드](../samples/Duxel.Gallery/ProjectBoardPage.cs) · Fluent 2 | 표를 정렬하고 작업을 고른 뒤 보드에서 카드를 옮겨 보세요. 변경을 취소한 뒤에도 같은 작업이 선택돼 있는지 확인합니다. |
| [문서 보관함](../samples/Duxel.Gallery/DocumentLibraryPage.cs) · Material 3 | 여행 준비 목록에 문서를 넣고 메모를 남기세요. 오프라인으로 저장할 분량을 확인하고 목록을 복사합니다. |
| [고객 문의함](../samples/Duxel.Gallery/SupportInboxPage.cs) · Fluent 2 | 문의를 맡고 답변 초안을 작성합니다. 다른 문의로 옮겼다 돌아와 초안을 이어 쓰고, 처리를 마친 문의를 다시 열어 보세요. [좁은 화면 보기](images/gallery-support-inbox.ko.png) |
| [카페 주문](../samples/Duxel.Gallery/OrderDeskPage.cs) · Material 3 | 메뉴를 담고 개인 컵 할인을 적용합니다. 수령인 이름을 입력하고 주문을 확정한 뒤 영수증을 복사하거나 같은 주문을 다시 편집하세요. [주문 화면 보기](images/gallery-order-desk.ko.png) |
| [Moonlake](rendering.ko.md#게임-렌더링과-카메라-레이어) | 풍경을 둘러본 뒤 여덟 관문을 통과하는 경기를 시작하세요. 경기 도중 2D와 3D를 전환하고 완주 후 기록을 다시 재생할 수 있습니다. |

예제 데이터는 갤러리 안에서만 바뀝니다. 고객에게 답변을 보내거나 실제로 결제하지 않습니다.

## 렌더링 실험 둘러보기

**렌더링 API → 렌더링 실험**을 엽니다. **기준값 저장**을 누르고 설정을 하나 바꾼 다음 **측정값 복사**를 누르세요. 처음 저장한 값과 현재 값, 장면 크기와 설정을 함께 비교할 수 있습니다. **장면 코드 복사**로 [갤러리와 분리된 C# 장면](https://github.com/dimohy/Duxel.Game/tree/main/src/Duxel.Scenes)을 가져오고, 해당 페이지의 C# 탭에서 호출 방법을 확인하세요.

- **레이어 합성과 캐시**에서는 72개 오브젝트가 담긴 패널 세 장을 끌어 움직일 수 있습니다. 뒤쪽에 보이는 패널을 누르면 맨 앞으로 옵니다. 순서를 뒤집어 겹친 곳에서 선택되는 패널을 바꿔 보세요. 도형 유지 기능을 끄면 새로 만드는 레이어 수가 늘어납니다. `LayerCompositionScene.cs` 탭에는 페이지에서 호출하는 독립 장면의 소스가 있습니다.
- **카메라와 객체 선택**에서는 미니맵을 끌어 이동하고, 포인터 주변을 확대·축소하거나 표식을 누릅니다. 화면 밖 객체를 제외할 때 그리기 제출 수가 어떻게 달라지는지도 확인할 수 있습니다.
- **모션과 가감속**에서는 도착점을 끌어 세 애니메이션을 동시에 움직입니다. 시간을 25%, 50%, 75% 지점에 고정해 각 곡선에서 이동한 거리를 비교해 보세요.
- **스프라이트 속도 비교**에서는 별을 최대 16,384개까지 늘려 두 API가 그리기 목록을 만드는 CPU 시간을 30쌍씩 측정합니다. 평균과 중앙값, 95백분위수를 비교하세요.
- **GPU 입자 시뮬레이션**에서는 장면에 입자를 채우고, 문을 끌어 공간을 좁히거나 한 단계씩 진행할 수 있습니다.
- **베지어 곡선**에서는 한쪽 제어점을 끌어 두 곡선을 함께 바꿉니다. 선분 수를 고정할 때와 굽은 곳을 더 잘게 나눌 때의 [오차와 선분 수](rendering.ko.md#렌더링-실험의-측정값-읽기)를 비교하세요.
- [**텍스처 압축**](texture-compression.ko.md)에서 청자 구체를 돌리고 법선과 기기별 형식을 비교하세요. **텍스처 형식과 밉 레벨**에서는 화면에 필요한 크기에 따라 어떤 텍스처를 올렸는지 확인할 수 있습니다.
- [**윈드포스트 3D**](game.ko.md)에서 하늘을 끌어 풍차 주위를 둘러보세요. 섬을 더 표시하거나 그림자와 법선 표시를 켜고 끄면서 장면을 비교할 수 있습니다. Duxel 0.7.3에서는 풍차를 멈추고 배율을 비교해 보세요. 풍차를 다시 돌리고 [**3D 자동 조절**](rendering.ko.md#3d-장면의-해상도만-조절하기)을 켜 보세요. 풍차가 도는 동안에는 장면 아래에 프레임당 GPU 시간이 표시되고, [**30 FPS로 줄이기**](rendering.ko.md#그리는-횟수-줄이기)로 창을 덜 자주 그릴 수 있습니다.
- [**빛 격자**](light-grid.ko.md)에는 등불을 켠 마당이 있습니다. 땅을 눌러 등불을 놓고, GPU로 보낸 빛이 몇 바이트인지 확인하세요. 등불을 누르면 치워집니다. 시간대를 바꾸거나 지붕을 걷을 때는 빛을 보내지 않습니다.

## 소스 실행과 화면 확인

Windows 개발 환경에서는 `./run-gallery.ps1`로 Windows 창을, `./run-gallery-linux.ps1`로 WSLg의 Ubuntu 창을 엽니다. 두 실행기 모두 스크립트가 있는 저장소의 소스를 사용합니다. 기본 개발 경로는 저장소 루트의 `main`이며, 아직 커밋하지 않은 변경도 빌드에 반영합니다. 빌드 입력과 산출물이 그대로면 기존 Windows 빌드나 Linux 게시본으로 바로 실행합니다. 입력이 달라지거나 산출물이 없으면 컴파일 진행과 결과를 표시합니다. 창마다 사용한 임시 실행 사본은 종료할 때 정리합니다. 경로와 실행 진단을 자세히 보려면 `-Verbose`를 붙입니다. 특정 체크아웃은 `-SourceRoot`로 지정할 수 있습니다.

특정 화면을 지정한 순서로 검사하려면 Windows에서 `./run-gallery.ps1 -VerifyPages @('Moonlake', 'Windpost 3D', 'Sprite throughput')`를 실행합니다. WSLg에서는 `./run-gallery-linux.ps1 -Managed -SampleArguments @('--verify-pages', 'artifacts/gallery-page-check', 'Moonlake', 'Windpost 3D', 'Sprite throughput')`를 실행합니다. 매번 새 결과 폴더를 사용하세요. `result.json`에는 Vulkan으로 표시한 화면, 창에 쓰는 배율과 글자 배율, 중간에 멈추면 표시를 기다리던 화면이 기록됩니다.

### 갤러리를 원하는 언어로 캡처하기

저장소 루트에서 다음 명령을 실행하면 개인 언어 설정을 바꾸지 않고 갤러리 창을 엽니다. 지정한 순서로 화면을 캡처한 후 창이 닫힙니다. 세 운영체제 모두 검증용 빌드에서 `--capture-pages`를 지원합니다. macOS 실행 스크립트에 캡처 인수를 주면 검증용으로 빌드합니다. `-VerifyPages`를 지정한 소스 실행기는 검증용 빌드를 자동으로 선택합니다. 일반 배포 파일에는 검사 명령이 없습니다.

```sh
dotnet run --project samples/Duxel.Gallery -c Release -f net11.0-windows -p:DuxelGalleryVerification=true -- --capture-pages artifacts/gallery-ko ko "Windpost 3D" SizedBox
dotnet run --project samples/Duxel.Gallery.Linux -c Release -f net11.0 -p:DuxelGalleryVerification=true -- --capture-pages artifacts/gallery-linux-ko ko "개요"
bash run-gallery-macos.sh --capture-pages artifacts/gallery-mac-ko ko "macOS / Appearance" "Liquid Glass / Checkbox" "Moonlake (expanded)"
```

새 폴더와 언어 코드(`ko`, `en`, `ja`, `zh-Hans`)를 지정하세요. 페이지 식별자는 언어에 따라 바뀌지 않습니다. 첫 번째 명령은 `001-ko.png`, `002-ko.png`와 `result.json`을 만듭니다. JSON에는 각 페이지의 식별자와 번역된 제목, 이미지 파일 이름이 기록됩니다. 두 언어로 문서를 만들 때는 같은 페이지를 두 번 캡처하고 메뉴와 실제 화면의 언어를 확인하세요. `Moonlake (expanded)`는 캡처용으로 지정할 수 있는 장면입니다. 갤러리에서 **장면 확대** 버튼을 누른 뒤 결과를 저장합니다. 캡처는 GPU의 작업이 끝나기를 기다리므로 성능을 측정할 때는 끄세요.

기본 캡처에는 운영체제의 글자 크기 설정이 반영됩니다. 세 운영체제를 같은 조건에서 비교할 때만 캡처 명령에 `DUXEL_GALLERY_CAPTURE_TEXT_SCALE=1`을 지정하세요. `DUXEL_GALLERY_SHELL_THEME`으로 메뉴와 상단 도구 모음의 테마를, `DUXEL_GALLERY_START_THEME`으로 공통 위젯의 테마를 정합니다. 두 값을 `Liquid Glass`로 맞추고 `DUXEL_GALLERY_CAPTURE_FILTER`를 비워 두면 전체 목록이 보입니다. 목록을 줄이려면 필터에 테마 이름을 지정하세요. [웹 갤러리 캡처 방법](browser.ko.md)도 참고하세요.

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

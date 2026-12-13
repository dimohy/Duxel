# Vulkan 렌더링과 장면 구성

[English](rendering.md) · [갤러리](gallery-navigation.ko.md) · [측정 결과](desktop-comparison.ko.md#vulkan-렌더링-실험)

## Vulkan 지원

Duxel은 호환되는 GPU를 CPU 기반 Vulkan 드라이버보다 우선합니다. 선택한 장치와 Vulkan 로더가 함께 지원하는 가장 높은 API 버전을 최대 1.4까지 사용합니다. 1.3 이상에서는 Vulkan 코어 API로 동적 렌더링을 사용합니다. 1.4의 `maintenance5`를 지원하면 기본 그래픽 셰이더 코드도 파이프라인을 만들 때 직접 전달합니다. 1.2에서는 `VK_KHR_dynamic_rendering` 확장을 사용할 수 있으면 쓰고, 그 외에는 Vulkan 1.2의 렌더 패스 API로 그립니다.

기본값은 스테이징 업로드입니다. Vulkan 1.4에서 `DUXEL_VK_HOST_IMAGE_COPY=1`을 설정하면 첫 프레임을 그리기 전에 512 KiB 이상인 새 텍스처 하나를 `vkCopyMemoryToImage`로 CPU 메모리에서 이미지로 직접 복사할 수 있습니다. 드라이버가 셰이더 읽기 레이아웃으로 직접 복사를 지원하고 해당 이미지 포맷에서 GPU가 최적으로 접근할 수 있다고 보고할 때 적용합니다. 작은 텍스처, 부분 갱신, 알파 사전 곱셈이 필요한 픽셀은 스테이징 버퍼를 거칩니다. RTX 5070 Ti Laptop GPU에서 Gallery로 두 차례 비교한 결과, 직접 복사를 켜면 스테이징 버퍼로 복사하는 데이터가 4 MiB 줄었고 시작 시간 중앙값은 단축되지 않았습니다.

실행하려면 화면에 출력할 수 있는 그래픽 큐와 스왑체인, 버퍼 장치 주소, 렌더러에 필요한 디스크립터 인덱싱 기능을 지원해야 합니다. 시작 단계에서 GPU를 사용할 수 없으면 오류에 충족하지 못한 조건이 표시됩니다.

스크롤 중에는 스왑체인의 이미지마다 마지막으로 그린 내용을 추적합니다. 다시 받은 이미지에 필요한 픽셀이 이미 있으면 색상 렌더 패스를 열지 않고 화면에 표시합니다. RTX 5070 Ti Laptop GPU에서 Gallery의 SVG 호 예제를 1280 × 900, 4× MSAA로 스크롤했을 때 다시 그릴 영역을 계산하는 CPU 시간의 중앙값이 106.5µs에서 92.7µs로 줄었습니다.

CodeView는 구문 강조 텍스트와 줄 번호를 한 텍스처에 담습니다. 같은 클리핑 영역의 텍스트를 원래 순서대로 묶어 그릴 수 있습니다. 기본 텍스처는 1024 × 512 RGBA(2 MiB)이며, 공간이 부족하면 개별 텍스처를 사용합니다. 마지막 텍스트 조각이 캐시에서 빠지면 공유 텍스처도 해제합니다. RTX 5070 Ti Laptop GPU에서 1280 × 900, 4× MSAA로 Gallery의 SVG 예제를 스크롤했을 때 프레임당 Vulkan 드로 호출 중앙값은 324회에서 6회로 줄었습니다. 빌드별로 768프레임을 측정한 렌더러 시간 중앙값은 1.321ms에서 0.834ms로 줄었습니다.

## 게임 렌더링과 카메라 레이어

[Moonlake](https://github.com/dimohy/Duxel.Game/tree/main/samples/Duxel.Moonlake)는 여덟 레이어로 밤 호수를 그리는 Windows·Linux 예제입니다. 카메라 하나가 움직이면 먼 산은 천천히, 가까운 숲은 빠르게 흐릅니다. 하늘·산·물가·수면·전경의 도형은 화면 크기가 바뀔 때 다시 만들고, 달빛 반사와 반딧불은 매 프레임 갱신합니다. [Duxel.Game 저장소](https://github.com/dimohy/Duxel.Game)의 루트에서 다음 명령으로 실행합니다.

```powershell
dotnet run --project samples/Duxel.Moonlake -c Release
dotnet run --project samples/Duxel.Moonlake -c Release -- --split
```

![Duxel로 그린 Moonlake의 저녁 풍경](images/moonlake-dusk.png)

`dotnet run --project samples/Duxel.Moonlake -c Release -- --2d`로 실행하면 코스를 위에서 내려다볼 수 있습니다. 마지막 옵션을 `--3d`로 바꾸면 카메라가 배 뒤를 따라갑니다. 포인터를 좌우로 움직여 부표 사이를 통과하세요. 오른쪽 위 나침반은 다음 관문을 가리킵니다. 왼쪽 위에는 통과한 곳에 체크 표시가, 놓친 곳에 가위표가 나타납니다. 독립 실행 예제에서는 마지막 관문을 지난 뒤 화면을 클릭하면 경기를 다시 시작합니다.

| [2D 경기](images/moonlake-chart.png) | [3D 경기](images/moonlake-chase.png) |
| --- | --- |
| ![다음 관문으로 이어지는 점선과 물살](images/moonlake-chart.png) | ![요트의 돛과 원근감 있게 보이는 부표](images/moonlake-chase.png) |

[RegattaRace](https://github.com/dimohy/Duxel.Game/blob/main/src/Duxel.Scenes/RegattaRace.cs)는 초당 120번 경기를 진행합니다. `GameInputMap.Read`로 읽은 입력을 `race.Play(ui, bounds, elapsedSeconds, view, input)`에 전달하세요. `PlaySplit`을 호출하거나 예제에 `--split`을 지정하면 한 경기를 두 시점에서 동시에 볼 수 있습니다. 완주 후 R을 누르면 같은 경기를 다시 보여 줍니다. 배와 관문은 [MoonlakeRegatta](https://github.com/dimohy/Duxel.Game/blob/main/src/Duxel.Scenes/MoonlakeRegatta.cs)가 그립니다. 앱에서 경기 화면만 닫을 때는 `race.Boat.Remove(ui)`로 레이어를 해제하세요.

갤러리에서는 **모범 주행 보기**로 코스를 익힌 다음 **새 경기 시작**을 누르세요. 경기 중에 2D와 3D를 오갈 수 있습니다. 완주 후 **직전 경기 다시 보기**를 누르면 초당 120번 기록한 조향 입력으로 방금 끝난 경기를 재현합니다. 모범 주행이나 다시 보기에서는 최고 기록이 바뀌지 않습니다.

갤러리의 **렌더링 API → 렌더링 실험**에서는 같은 별밭의 그리기 목록 생성 시간, 레이어 생성과 재사용 횟수, 카메라의 그리기 후보 수를 비교할 수 있습니다. 감속 곡선에 따른 위치 차이를 보거나 GPU 입자 시뮬레이션을 한 단계씩 진행할 수도 있습니다. 각 실험에서 무엇을 조작하고 결과를 어떻게 읽는지, 사용한 Duxel 기능과 C# 소스를 함께 확인할 수 있습니다. **클리핑·마스크·투영**에서는 도형 자르기와 그룹 합성을 살펴볼 수 있습니다.

미리보기 높이는 창에 맞춰 달라집니다. 카메라 장면을 드래그하면 상하좌우로 이동하고, 휠을 아래로 굴리면 포인터가 가리킨 지점을 중심으로 축소합니다. 레이어 실험에서는 원을 끌어 겹쳐 볼 수 있고, 모션 실험에서는 트랙을 클릭해 도착점을 바꿀 수 있습니다.

직접 만든 장면에서도 [`Duxel.Core`의 `UiCamera2D`](../src/Duxel.Core/UiCamera2D.cs)를 사용할 수 있습니다. [카메라와 객체 선택 예제](../samples/Duxel.Gallery/CameraPickingPage.cs)에서는 같은 카메라로 객체의 화면 위치, 포인터의 월드 좌표, 화면에 보이는 범위를 구합니다.

갤러리의 **종합 예제 → Moonlake**에서 장면을 재생하거나 일시 정지할 수 있습니다. 장면 아래에 사용한 API가 설명되어 있으며, 파일 이름을 선택하면 빌드에 사용한 C# 원문이 열립니다. **프로젝트 보드 · Fluent 2**에서는 릴리스 작업을 정렬하고 상세 패널에서 수정할 수 있습니다. 변경 내용은 진행률과 최근 활동에 반영됩니다. **문서 보관함 · Material 3**에서는 예제 문서를 검색하고 정렬할 수 있습니다. 여행 준비 목록을 만들고 문서에 메모를 남기거나, 목록 전체의 오프라인 사용을 설정한 뒤 되돌릴 수도 있습니다.

직접 만든 앱에 [Duxel.Scenes](https://www.nuget.org/packages/Duxel.Scenes/0.4.783) 패키지를 추가하세요. 뷰마다 `MoonlakeScene` 하나를 만들고 장면을 표시할 영역과 시간을 전달합니다. 3D 메시 사용법은 [게임과 에디터](game.ko.md)에 정리했습니다.

```csharp
private readonly Duxel.Scenes.MoonlakeScene _lake = new();

// 호스트의 렌더 콜백에서 호출합니다.
_lake.Draw(ui, new UiRect(20, 40, 640, 360), (float)ui.GetTime());
```

직접 만든 배경과 캐릭터에는 Core의 [UiParallaxCamera](../src/Duxel.Core/UiParallaxCamera.cs)를 쓸 수 있습니다. 표시 영역과 논리 픽셀 단위 이동량으로 카메라를 만들고, 레이어의 `Scene3D`에 `camera.Layer(이동계수, 깊이)`를 전달합니다. 이동계수 0은 배경을 고정하고, 1은 카메라 이동량을 그대로 적용합니다. 스크롤 영역에 넣을 때는 `Clip`에 실제로 보이는 범위를 지정합니다. [장면 소스](https://github.com/dimohy/Duxel.Game/blob/main/src/Duxel.Scenes/MoonlakeScene.cs)에서 반투명 레이어를 뒤에서 앞으로 그리는 순서를 확인할 수 있습니다.

같은 텍스처를 사용하는 2D 스프라이트는 `UiSprite` 목록을 `UiDrawListBuilder.AddSprites`에 전달해 한 번에 그릴 수 있습니다. 입력 순서와 색상, UV, 클리핑 영역을 유지합니다. 3D 레이어가 카메라 밖에 완전히 있으면 Vulkan은 그 레이어의 동적 도형을 GPU의 정점·인덱스·도형 버퍼에 복사하는 과정도 생략합니다. 일부가 보이는 도형은 계속 그리고, 정적 도형은 카메라 밖에서도 GPU에 보관합니다.

[`AddSpriteInstances`](../src/Duxel.Core/UiDrawListBuilder.Sprites.cs)로 스프라이트마다 인스턴스 하나를 보냅니다. 회전하거나 기울인 이미지는 `AddSpriteQuadInstances`로 그리세요. 두 메서드 모두 UV, 색상, 클리핑 영역과 그리는 순서를 유지합니다. 정점 셰이더가 인스턴스 하나로 삼각형 두 개를 만듭니다. Vulkan에서 사각형 하나를 그리기 위해 전송하는 데이터는 명령 자체의 크기를 빼고 104바이트(정점 4개와 인덱스 6개)에서 64바이트로 줄어듭니다.

스크롤하는 지형은 [`UiCamera2D.TryCreateLayer`](../src/Duxel.Core/UiCamera2D.cs)를 사용하면 화면에 보이는 영역만 투영하고 도형의 월드 좌표를 그대로 유지할 수 있습니다. 지형을 작은 구역으로 나눠 레이어마다 버전을 따로 두세요. 바뀐 구역만 버전을 올리고 움직이는 물체는 따로 그립니다. [Duxel.Game](https://github.com/dimohy/Duxel.Game/blob/main/docs/runtime.ko.md)의 타일 지도가 이 방식을 사용합니다. 입자끼리 충돌할 필요가 없다면 `UiGpuParticleFrame.CollisionIterations`를 0으로 설정해 충돌 검사에 쓰이는 격자 계산을 건너뜁니다.

`DuxelRendererOptions.CollectFrameMetrics`를 켜면 앱 창별로 메시, 그림자와 후처리 작업량을 확인할 수 있습니다. GPU 시간은 장치가 타임스탬프를 지원할 때만 표시합니다. [메시 조명과 화면 캡처](game.ko.md)도 참고하세요.

뷰에서 장면을 영구히 제거할 때는 `_lake.Remove(ui)`로 보관 중인 레이어를 해제할 수 있습니다.

## 렌더링 실험의 측정값 읽기

소스 갤러리에서 [렌더링 실험](gallery-navigation.ko.md#렌더링-실험-둘러보기)을 엽니다. **기준값 저장**을 누르고 설정을 하나 바꾼 뒤 장면 크기와 함께 측정값을 복사하세요. 실험끼리 비교할 때는 화면 배율과 장면 크기를 맞춥니다. **장면 코드 복사**를 누르면 독립적으로 쓸 수 있는 클래스를 복사합니다. 옆의 C# 탭에는 앱에서 장면을 준비하고 입력을 처리한 뒤 그리는 코드가 있습니다.

| 실험 | 해 볼 일 | 비교할 값 |
| --- | --- | --- |
| 스프라이트 속도 비교 | 4,096개를 선택해 30쌍을 측정한 다음 GPU 인스턴싱을 켜고 다시 측정합니다. | 처음에는 `AddImage`와 `AddSprites`를, 다음에는 `AddSprites`와 `AddSpriteInstances`를 비교합니다. CPU가 그리기 목록을 만드는 시간을 마이크로초 단위로 표시합니다. 비율은 금색 시간을 청록색 시간으로 나눈 값입니다. GPU 실행 시간은 따로 측정하세요. |
| 레이어 합성과 캐시 | 패널을 끌어 본 뒤 도형 유지 기능을 끄고 다시 끕니다. | 같은 오브젝트 216개를 그릴 때 레이어를 다시 만든 횟수와 재사용한 횟수를 비교합니다. |
| 카메라와 객체 선택 | 표식을 확대하고 화면 밖 객체 제외 기능을 켰다 끕니다. | 포인터 아래의 표식이 같은 위치에 남아 있는지 확인하고 그리기 목록에 들어간 객체 수를 비교합니다. |
| 모션과 가감속 | 50%에서 멈추고 도착점을 끕니다. | 세 곡선의 재생 시간은 같습니다. 같은 시점에 어디까지 이동했는지 봅니다. |
| GPU 입자 시뮬레이션 | 입자를 채우고 문을 끌어 공간을 바꿉니다. | 한 단계씩 진행하면서 경계가 바뀔 때 입자가 어떻게 움직이는지 살펴봅니다. |
| 베지어 곡선 | 제어점을 옮긴 뒤 **허용 오차 줄이기**를 켰다 끕니다. | 선분 수와 표본에서 측정한 최대 오차를 비교합니다. 오차의 단위는 논리 픽셀입니다. |

![같은 3차 곡선을 일정하게 나눈 결과와 굽은 곳을 더 잘게 나눈 결과](images/gallery-bezier.ko.png)

[BezierComparison](https://github.com/dimohy/Duxel.Game/blob/main/src/Duxel.Scenes/BezierComparison.cs)은 매개변수의 간격을 일정하게 두고 곡선 위의 점 257개를 구합니다. 각 점에서 가장 가까운 선분까지의 거리를 잰 뒤 그중 가장 큰 값을 표시합니다. 굽은 곳을 더 잘게 나누는 방식에서는 허용 오차를 2 또는 0.35 논리 픽셀로 정할 수 있습니다. 표본 사이에 오차가 더 큰 지점이 있을 수 있습니다.

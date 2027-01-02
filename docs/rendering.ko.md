# Vulkan 렌더링과 장면 구성

[English](rendering.md) · [갤러리](gallery-navigation.ko.md) · [측정 결과](desktop-comparison.ko.md#vulkan-렌더링-실험)

KTX 2와 BC, ASTC, ETC2·EAC, TSNC를 다루는 방법과 갤러리 예제는 [압축 텍스처와 메시 재질](texture-compression.ko.md)을 참고하세요. 등불과 실내의 빛으로 3D 세계를 비추려면 [빛 격자](light-grid.ko.md)를 쓰세요.

## Vulkan 지원

Duxel은 호환되는 GPU를 CPU 기반 Vulkan 드라이버보다 우선합니다. 선택한 장치와 Vulkan 로더가 함께 지원하는 가장 높은 API 버전을 최대 1.4까지 사용합니다. 1.3 이상에서는 Vulkan 코어 API로 동적 렌더링을 사용합니다. 1.4의 `maintenance5`를 지원하면 기본 그래픽 셰이더 코드도 파이프라인을 만들 때 직접 전달합니다. 1.2에서는 `VK_KHR_dynamic_rendering` 확장을 사용할 수 있으면 쓰고, 그 외에는 Vulkan 1.2의 렌더 패스 API로 그립니다.

기본값은 스테이징 업로드입니다. Vulkan 1.4에서 `DUXEL_VK_HOST_IMAGE_COPY=1`을 설정하면 첫 프레임을 그리기 전에 512 KiB 이상인 새 텍스처 하나를 `vkCopyMemoryToImage`로 CPU 메모리에서 이미지로 직접 복사할 수 있습니다. 드라이버가 셰이더 읽기 레이아웃으로 직접 복사를 지원하고 해당 이미지 포맷에서 GPU가 최적으로 접근할 수 있다고 보고할 때 적용합니다. 작은 텍스처, 부분 갱신, 알파 사전 곱셈이 필요한 픽셀은 스테이징 버퍼를 거칩니다. RTX 5070 Ti Laptop GPU에서 Gallery로 두 차례 비교한 결과, 직접 복사를 켜면 스테이징 버퍼로 복사하는 데이터가 4 MiB 줄었고 시작 시간 중앙값은 단축되지 않았습니다.

실행하려면 화면에 출력할 수 있는 그래픽 큐와 스왑체인, 버퍼 장치 주소, 렌더러에 필요한 디스크립터 인덱싱 기능을 지원해야 합니다. 시작 단계에서 GPU를 사용할 수 없으면 오류에 충족하지 못한 조건이 표시됩니다.

스크롤 중에는 스왑체인의 이미지마다 마지막으로 그린 내용을 추적합니다. 다시 받은 이미지에 필요한 픽셀이 이미 있으면 색상 렌더 패스를 열지 않고 화면에 표시합니다. RTX 5070 Ti Laptop GPU에서 Gallery의 SVG 호 예제를 1280 × 900, 4× MSAA로 스크롤했을 때 다시 그릴 영역을 계산하는 CPU 시간의 중앙값이 106.5µs에서 92.7µs로 줄었습니다.

CodeView는 구문 강조 텍스트와 줄 번호를 한 텍스처에 담습니다. 같은 클리핑 영역의 텍스트를 원래 순서대로 묶어 그릴 수 있습니다. 기본 텍스처는 1024 × 512 RGBA(2 MiB)이며, 공간이 부족하면 개별 텍스처를 사용합니다. 마지막 텍스트 조각이 캐시에서 빠지면 공유 텍스처도 해제합니다. RTX 5070 Ti Laptop GPU에서 1280 × 900, 4× MSAA로 Gallery의 SVG 예제를 스크롤했을 때 프레임당 Vulkan 드로 호출 중앙값은 324회에서 6회로 줄었습니다. 빌드별로 768프레임을 측정한 렌더러 시간 중앙값은 1.321ms에서 0.834ms로 줄었습니다.

## 다른 앱에서 캐시 재사용하기

같은 사용자 계정에서 실행하는 Duxel 앱은 별도 설정 없이 글꼴과 Vulkan 캐시를 함께 씁니다. 예를 들어 첫 앱이 영문과 기호 95자, 한글 511자를 준비했다면 두 번째 앱에서 한글 한 자를 더 쓸 때는 기존 606자를 재사용하고 새 글자만 그립니다. 글꼴 캐시는 TrueType 글자를 한 장의 이미지에 모은 비트맵 아틀라스에 적용됩니다. 앱별 텍스트 배치 결과나 설정, 게임 저장 파일은 공유하지 않습니다.

두 앱 모두 `FontAtlasCache/v6`를 지원해야 합니다. Duxel 0.6은 호환되는 글리프 페이지를 재사용하고 [크기를 줄인 아틀라스](texture-compression.ko.md#글꼴)는 별도 키로 저장합니다. 이전 파일은 그대로 둡니다.

- Duxel은 글꼴 파일의 내용으로 같은 글꼴인지 판단합니다. 설치 경로, 파일명, 수정 시각, 표시 언어가 달라도 글꼴 크기와 배율, 오버샘플링, 래스터화 설정이 같으면 글자를 재사용합니다. 직접 구현한 래스터라이저의 출력이 달라졌다면 `IPlatformGlyphBitmapRasterizer.CacheKeyTag`도 바꿔 주세요.
- 글자 목록, 글꼴 우선순위, 아틀라스 크기, 여백, 글자 쌍의 간격 조정 방식까지 같으면 이미지 전체를 불러옵니다. 하나라도 다르면 호환되는 글자를 가져와 새 이미지에 배치합니다. 캐시 파일 하나는 유니코드 코드 포인트 256개 범위에서 실제로 요청한 글자만 담습니다.
- 앱이 시작할 때 쓰도록 지정한 글자만 디스크에 저장합니다. 키보드나 한글 입력기로 새 글자를 입력하면 기존 캐시를 읽되, 추가한 글자는 메모리에만 둡니다. `UiFontAtlasBuilder`를 직접 호출할 때는 디스크에 저장해도 되는 글자 목록만 전달하세요.
- Vulkan은 GPU 제조사와 장치, 파이프라인 캐시 UUID가 일치할 때만 드라이버 데이터를 재사용합니다. GPU나 드라이버를 바꾸면 캐시를 새로 만들 수 있습니다.

기본 저장 위치는 Windows에서 `%LOCALAPPDATA%\Duxel`, Linux에서 `$XDG_DATA_HOME/Duxel`입니다. Linux의 기본 경로는 보통 `$HOME/.local/share/Duxel`입니다. 앱별로 캐시를 분리하려면 실행 전에 `DUXEL_CACHE_DIRECTORY`에 서로 다른 절대 경로를 지정하세요. 같은 경로를 지정하면 두 앱이 해당 폴더를 공유합니다. 상대 경로를 지정하면 디스크 캐시를 사용하지 않습니다. 글꼴 캐시만 디스크에서 읽거나 쓰지 않으려면 `DUXEL_FONT_DISK_CACHE=0`으로 설정하세요.

재사용 여부를 확인하려면 `DuxelAppOptions`에서 `Debug.LogStartupTimings`를 켜고 첫 앱을 실행한 뒤 종료하세요. 두 번째 앱의 로그에서 `FontAtlasCache[DiskHit]`가 보이면 이미지 전체를 불러온 것입니다. `FontGlyphCache[Reuse]`의 `Disk`와 `New`는 각각 디스크에서 읽은 글자 수와 새로 만든 글자 수입니다. Vulkan 캐시를 재사용하면 `PipelineCache[Hit]`가 표시됩니다. 첫 화면이 나타나기까지 걸린 시간은 `StartupTiming[FirstFramePresented]`에서 따로 확인하세요.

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

직접 만든 앱에 [Duxel.Scenes](https://www.nuget.org/packages/Duxel.Scenes/0.7.5) 패키지를 추가하세요. 뷰마다 `MoonlakeScene` 하나를 만들고 장면을 표시할 영역과 시간을 전달합니다. 3D 메시 사용법은 [게임과 에디터](game.ko.md)에 정리했습니다.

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

### 수면과 관절이 있는 메시 그리기

호스트와 렌더러 모두 0.7.17을 사용하세요. 인스턴스 하나의 크기는 96바이트로 유지됩니다. 같은 메시를 서로 다른 자세로 그리려면 관절 행렬을 한 배열에 이어 붙이고 각 자세의 첫 행렬 번호를 [`UiMeshInstance.JointOffset`](../src/Duxel.Core/UiMesh.cs)에 지정하세요. 꼭짓점은 각 자세 안에서 0~255번 관절을 참조합니다. 브라우저에서는 장면 전체의 행렬 수를 2²¹개 미만으로 유지하세요. 한 자세만 쓰면 시작 번호는 0입니다. 게임에 적용하기 전에 따로 그릴 때와 [화면과 그림자를 함께 비교](../tests/Duxel.Graphics.Tests/MeshPoseTests.cs)하세요.

수평인 물에는 `UiMeshInstance.Water(world, tint, strength, phase)`를 씁니다. 미터 단위의 XZ 좌표를 UV로 주고 원점만 32미터 주기로 맞추세요. 물결의 세기와 한 주기에서 현재 시점이 차지하는 비율은 모두 0~1입니다. 물의 투명도는 색의 알파값으로 정합니다. 햇빛과 하늘이 보이는 정도에 따라 윤슬이 달라집니다. 안개색을 지정하면 수평선 근처의 하늘빛도 비칩니다. 반투명한 면은 먼 곳부터 차례로 그리세요.

물에 뜬 물체에는 `UiMeshInstance.WaterHeight(metres, strength, phase, out normal)`을 쓰세요. 수면과 같은 UV와 시점을 넘기면 잔잔할 때를 기준으로 물이 얼마나 오르내렸는지 미터 단위로 돌려주고, 위쪽을 향한 법선도 알려 줍니다. 화면에서는 먼 곳의 잔물결이 부드러워지지만 이 함수는 모든 물결을 계산합니다. 사각형 하나로 수면을 그릴 때는 가장자리를 고정하고 큰 물결의 높이를 반영해 빛이 반사될 지점을 구합니다.

`UiMeshView.FogColor`에는 수평선 쪽 하늘색을 넣으세요. 가까운 `Water`, `ReflectiveWater`, `DisturbedWater`에서는 햇빛이 약해도 물결의 높이와 기울기에 따라 물빛이 달라집니다. 이 효과는 9m부터 줄어들어 30m에서 사라집니다. 낮에 하늘빛이 비칠 때는 바람이 만든 물결 중 파장이 가장 짧은 세 대역을 부드럽게 표현합니다. 햇빛이 직접 반사되는 곳이나 국소 파동, 높이 조회에는 원래 파면을 사용합니다.

항적을 그리려면 `UiMeshInstance.DisturbedWater(world, tint, strength, phase)`를 사용하세요. `Water`와 같은 미터 단위 UV를 유지하고 각 정점의 Y에 국소 파동의 높이를 부호 그대로 더합니다. 법선은 국소 파동의 기울기만으로 `normalize(-dh/dx, 1, -dh/dz)`를 계산해 넣으세요. 셰이더가 바람으로 생긴 기울기를 더하고 물결 양쪽의 명암을 표현합니다. 파동이 닿지 않은 곳은 기존 `Water`로 그리세요. 물에 뜬 물체의 기울기를 구할 때도 두 기울기를 먼저 더한 뒤 법선을 정규화합니다.

물가의 윤곽이 움직이고 물밑이 굴절돼 보이게 하려면 수평면을 작은 삼각형으로 나누고 `UiMeshInstance.RefractiveWater(world, tint, strength, phase)`를 쓰세요. 높이를 조회할 때는 월드 좌표의 XZ를 미터 단위로 넘깁니다. 정점 UV의 첫 값은 잔잔한 수면부터 바닥까지의 수심(m)이고 둘째 값은 물결의 진폭 배율입니다. 탁 트인 곳에서는 1로 두고 고정할 물가까지 차츰 0으로 줄이세요. 화면 밖의 메시를 걸러낼 때는 위아래로 18cm씩 여유를 둡니다. 같은 카메라로 물속 장면만 별도 RGBA8 텍스처에 그리세요. RGB에 알파를 미리 곱하고 업로드할 때 채널 값을 유지합니다. 투명한 부분에는 기존 배경이 보입니다. 지금 그리는 화면을 동시에 입력으로 쓰지 마세요. [수면 검사](../tests/Duxel.Graphics.Tests/MeshSceneTests.cs)에서 햇빛을 끄고 굴절만 확인할 수 있습니다.

잔잔한 호수 한 곳에 주변 구조물을 비추려면 [`UiWaterReflection`](../src/Duxel.Core/UiWaterReflection.cs)을 씁니다. 호수의 좌표계를 고정하고 원근 카메라의 위치로 `Begin(view.Eye)`를 호출하세요. 이어서 `Draw`로 가까운 고정 구조물을 그립니다. 화면 밖으로 나간 다리도 포함합니다. 물과 바닥에 투영한 그림자, 관절로 움직이는 메시는 건너뛰고 물에 잠긴 부분은 잘라 냅니다. 다음 그림을 그리기 전에 `View.Snapshot()`으로 RGBA8 이미지를 복사해 색상 텍스처로 등록하세요. 이 텍스처와 `UiMeshInstance.ReflectiveWater(tint, strength, phase)`로 `Geometry`를 그립니다. 반사 이미지는 사각형의 UV 좌표(0~1)로 읽고, 물결은 월드 XZ 좌표로 계산합니다. 주변은 월드 XZ 좌표를 UV로 쓰는 일반 `Water`로 그리세요. 두 수면의 물결 세기와 위상을 맞추면 반사 이미지가 투명한 곳에서 물빛이 자연스럽게 이어집니다. 시점이나 구조물이 바뀔 때만 반사 그림을 다시 만들면 됩니다. 대상 기기에서 [기존 그림을 쓸 때와 다시 그릴 때의 비용](../tests/Duxel.Graphics.Tests/MeshReflectionTests.cs)을 비교하세요.

프레임 측정을 켠 뒤 렌더링 스레드에서 프레임 사이에 `VulkanRendererBackend.CaptureSceneResources()`를 호출하세요. 사용 중인 데이터, 할당한 메모리, 해제를 기다리는 용량, 직전 프레임의 전송량을 따로 비교합니다. 이전에 쓰던 메시나 빛 격자가 돌아오면 재전송량도 집계합니다. 공유 버퍼에는 다른 데이터도 들어갈 수 있습니다. 이 수치는 렌더링 대상을 제외하므로 GPU 전체 메모리 사용량과 다릅니다. WebGL 2와 WebGPU는 [브라우저 측정값](browser.ko.md)을 참고하세요.

## 3D 장면의 해상도만 조절하기

Duxel 0.7.3에서 메시 뷰의 `UiMeshPostEffects.RenderScale`을 0.5~1로 지정합니다. 기본값은 1입니다. 0.5를 지정하면 색상 버퍼와 깊이 버퍼의 가로와 세로가 각각 절반이 되어 픽셀 수가 약 4분의 1로 줄어듭니다. 화면을 합성할 때 장면을 원래 표시 영역에 맞춰 확대하고 윤곽을 선명하게 보정합니다. 글자와 위젯, 그림자 맵은 원래 크기를 유지합니다. 표면을 자세히 확인할 때는 원래 해상도를 사용하세요.

배율을 자동으로 조절하려면 장면마다 [UiDynamicResolution](../src/Duxel.Core/UiDynamicResolution.cs)을 하나씩 두세요. 데스크톱에서는 렌더러의 프레임 측정을 켜세요. 아래 예제에서 필드 선언과 그리기 코드를 구분해 화면에 적용합니다.

```csharp
// 계속 움직이는 장면마다 필드를 하나씩 둡니다.
private readonly UiDynamicResolution resolution = new(targetFramesPerSecond: 60, minimumScale: .5f);

// 프레임을 그릴 때 메시를 넘기기 전에 호출합니다.
ui.RequestGpuTiming();
float scale = resolution.Update(ui.GetRendererFrameMetrics());
view = view with { PostEffects = view.PostEffects with { RenderScale = scale } };
```

장면이 움직일 때만 값을 갱신하고, 일시 정지 후나 카메라가 급격히 바뀔 때는 `Reset`을 호출하세요. GPU 시간을 우선 사용하며 측정할 수 없으면 화면을 표시한 시간 간격을 씁니다. 재사용한 프레임과 중복 측정값은 건너뜁니다. 연속 8프레임이 느리면 해상도를 낮추고, 48프레임 동안 여유가 이어지면 높입니다. CPU 병목이나 화면 주사율 제한도 표시 간격에 영향을 줍니다. 직접 측정한 GPU 시간을 `TimeSpan`으로 `Update`에 넘겨도 됩니다.

[윈드포스트 3D](../samples/Duxel.Gallery/WindpostPage.cs)에서 풍차를 멈추고 같은 시점으로 100%, 75%, 50%를 비교하세요. 법선 보기에서는 원래 해상도로 직접 그립니다. `UiRendererFrameMetrics`의 `MeshColorPixels`와 GPU 시간을 비교하고, Vulkan에서는 `MeshEffectTargetBytes`도 확인하세요. 픽셀 수는 색상 버퍼 기준입니다. 메모리 사용량에는 깊이 버퍼와 다중 샘플링, 그림자 맵, 동시에 처리하는 프레임 수도 영향을 줍니다.

![원래 해상도를 유지하는 윈드포스트 3D의 조작부와 장면 배율 설정](images/gallery-windpost-scale.ko.png)

## 그리는 횟수 줄이기

내용이 계속 바뀌는 창은 디스플레이가 화면을 갱신할 때마다 다시 그려집니다. 144Hz 노트북에서는 1초에 144번입니다. 0.7.1부터는 그보다 적게 그려도 충분할 때 목표를 정할 수 있습니다. CPU와 GPU 사용량도 거의 같은 비율로 줄어듭니다.

~~~csharp
var options = new DuxelAppOptions
{
    Screen = screen,
    Window = new() { TargetFrameRate = 60 }
};

// 나중에 중요한 움직임이 없을 때 Render에서
ui.SetTargetFrameRate(30);
~~~

Duxel은 화면 갱신을 통째로 건너뛰므로 움직임이 고릅니다. 목표보다 적어지지 않는 범위에서 가장 적게 그립니다.

| 목표 | 60Hz | 120Hz | 144Hz |
| ---: | ---: | ---: | ---: |
| 60 | 60 | 60 | 72 |
| 30 | 30 | 30 | 36 |

수직 동기화를 켠 상태에서는 목표가 주사율 이상이면 달라지는 것이 없습니다. 수직 동기화를 끄면 항상 목표만큼만 그립니다. 기본값인 `0`은 제한하지 않습니다. 기다린 다음에 입력을 읽기 때문에 각 프레임에는 가장 최근의 입력이 쓰입니다. 한동안 멈춰 있던 화면의 첫 프레임은 바로 그립니다. Windows에서는 사용자가 창 크기를 바꾸는 동안 줄이지 않고 그립니다. [브라우저](browser.ko.md)에서도 같은 방식으로 애니메이션 프레임을 건너뜁니다. 이때는 수직 동기화를 꺼도 화면 갱신에 맞춰 그립니다. 장면에서 [UiDynamicResolution](#3d-장면의-해상도만-조절하기)도 쓴다면 같은 숫자를 지정하세요. 그러지 않으면 길어진 간격을 GPU가 느린 것으로 볼 수 있습니다.

갤러리의 **윈드포스트 3D**에서 **30 FPS로 줄이기**를 켜 보세요. 상단에는 프레임 수가, 날개가 도는 동안 장면 아래에는 프레임당 GPU 시간이 표시됩니다.

화면 그리기 중단을 지원하는 데스크톱 호스트에서는 창이나 프레임 버퍼의 크기가 0일 때도 `DuxelFrameOptions.SurfaceUnavailable`로 명령을 처리할 수 있습니다. UI 스레드가 대기하기 직전에 이 콜백을 호출합니다. 콜백에서는 이미 들어온 명령만 처리하고 화면을 그리거나 다음 명령을 기다리지 마세요. 다른 스레드에서 명령을 추가할 때는 해당 세션의 `RequestFrame()`으로 UI 스레드를 깨웁니다. 경과 시간에 따라 게임을 진행한다면 화면을 다시 그릴 때 기준 시각을 새로 설정하세요.

## 프레임 처리 시간과 메모리

Windows 갤러리에서 매 프레임을 Vulkan으로 화면에 표시했을 때, 프레임당 관리 메모리 할당량은 0.4.785에서 **4,768바이트**, 0.4.786에서 **872바이트**였습니다. 실행 5.3초 뒤에 측정한 프로세스 전용 메모리는 **387.7MiB에서 311.1MiB**로 줄었습니다. 프로세스 전용 메모리에는 네이티브 메모리도 포함됩니다. 드라이버, 캐시 크기, 가비지 컬렉션 시점에 따라 수치가 달라질 수 있습니다.

### 갤러리 측정 결과

| 실행 조건 | 프레임 처리 시간(µs), 0.4.785 → 0.4.786 | 프레임당 관리 메모리 할당량(바이트) | 처리 시간 중앙값이 줄어든 횟수 |
| --- | ---: | ---: | ---: |
| Windows, 매번 화면 표시 | 953.8 → 907.9 | 4,768 → 872 | 4/4 |
| Windows, 화면 재사용 허용 | 375.2 → 332.2 | 4,672 → 776 | 4/4 |
| WSLg, 매번 화면 표시 | 1,588.7 → 1,508.2 | 8,760 → 872 | 3/4 |
| WSLg, 화면 재사용 허용 | 447.1 → 388.4 | 8,664 → 776 | 4/4 |

Intel Core Ultra 9 275HX와 GeForce RTX 5070 Ti Laptop GPU를 장착한 컴퓨터에서 .NET 11.0.1 Release 빌드를 1440 × 900으로 실행했습니다. 먼저 실행할 버전을 번갈아 바꾸며 네 번씩 비교했습니다. 각 실행에서 처리 시간과 할당량의 중앙값을 구한 뒤, 네 번의 측정값 가운데 중앙값을 표에 실었습니다.

측정 중 다른 작업도 CPU를 사용했습니다. 매번 화면을 표시했을 때 Windows에서는 네 번 모두 처리 시간이 3.1~5.9% 줄었습니다. WSLg에서는 10.0% 줄어든 회차도, 0.7% 늘어난 회차도 있었습니다. 중앙값이 줄어도 일부 프레임은 더 오래 걸렸습니다. [회차별 측정값](../benchmarks/desktop-rendering/duxel-0.4.786.json)에서 95백분위수, 첫 화면 표시 시간과 실제 표시 요청 횟수를 확인할 수 있습니다. WSLg에서는 Direct3D 12를 사용하는 시험용 Dozen 드라이버로 실행했습니다.

갤러리 개요 화면에서 수직 동기화와 이벤트 대기를 끄고, 저장된 Vulkan 파이프라인 캐시를 읽은 상태로 측정했습니다. Windows에서는 7초, WSLg에서는 8초씩 실행했습니다. 20프레임마다 표본을 수집해 후반부 절반을 집계했습니다. 프레임 처리 시간은 UI 처리를 시작할 때부터 렌더러 호출이 끝날 때까지 걸린 시간으로, 대기열에서 기다린 시간도 포함합니다. 할당량은 프레임 준비, UI 그리기, 그리기 데이터 조회, 렌더러 실행 중에 각 스레드가 할당한 관리 메모리를 더한 값입니다. 화면 재사용을 허용하면 내용이 그대로일 때 표시 요청을 건너뛸 수 있습니다. 모니터 주사율과 입력 지연은 별도로 측정해야 합니다.

### CPU 측정 결과

| Windows에서 실행한 작업 | 한 번 처리하는 시간(µs), 0.4.785 → 0.4.786 |
| --- | ---: |
| 내용이 그대로인 버튼 1만 개 처리 | 2,411 → 1,782 |
| 버튼 1만 개를 배치하고 스크롤 | 2,354 → 1,763 |
| 동적 레이어 8개에 도형을 2천 개씩 그리기 | 515 → 359 |
| 캐시한 레이어 1,200개를 8개씩 묶기 | 177.4 → 9.4 |
| 항목 8개가 있는 오버레이 하나 처리 | 2.4 → 2.4 |

버튼 1만 개를 모두 처리하되 1600 × 1000 영역 밖은 그리지 않습니다. 두 버전 모두 그리기 명령은 562개였습니다. 레이어를 묶는 실험은 `UiRetainedLayerBatcher.Prepare` 호출과 결과 반환에 걸린 시간만 잽니다. 0.4.786에서는 캐시 32칸을 모두 쓰면 나머지 목록을 원래 순서대로 바로 넘깁니다. 이 조건에서 나타난 큰 차이를 전체 화면의 속도 향상으로 해석하면 안 됩니다.

저장소 루트에서 [CPU 벤치마크](../tests/Duxel.Performance.Bench/Program.cs)를 실행하세요. 결과를 저장할 때는 새 폴더를 지정합니다. 위젯 실험은 Windows에서 Segoe UI, Linux에서 DejaVu Sans를 씁니다. 0.4.785와 비교할 때는 두 버전의 라이브러리에 같은 0.4.786 벤치마크 소스를 사용하세요.

~~~sh
dotnet build tests/Duxel.Performance.Bench -c Release -p:DuxelBenchmarkFramework=net11.0 -o artifacts/frame-bench/bin
dotnet artifacts/frame-bench/bin/Duxel.Performance.Bench.dll artifacts/frame-bench/buttons.json --widgets
dotnet artifacts/frame-bench/bin/Duxel.Performance.Bench.dll artifacts/frame-bench/dynamic.json
dotnet artifacts/frame-bench/bin/Duxel.Performance.Bench.dll artifacts/frame-bench/retained.json --retained
dotnet artifacts/frame-bench/bin/Duxel.Performance.Bench.dll artifacts/frame-bench/overlays.json --overlays
~~~

갤러리를 측정할 때는 해당 프로세스에만 `DUXEL_GALLERY_CONTINUOUS=1`, `DUXEL_APP_PROFILE=1`, `DUXEL_APP_PROFILE_EVERY=20`, `DUXEL_APP_PROFILE_MEMORY=1`을 적용합니다. `DUXEL_VK_PRESENT_REUSE`는 화면 재사용을 끄려면 `0`, 켜려면 `1`로 지정합니다. 같은 렌더러 통계를 얻으려면 `DUXEL_VK_PROFILE=1`, `DUXEL_VK_PROFILE_EVERY=80`, `DUXEL_VK_GPU_PROFILE=1`을 설정하고 `DUXEL_VK_FRAME_TRACE`에는 실행할 때마다 새 CSV 경로를 지정하세요. 입력이 없을 때의 동작은 연속 프레임 생성을 끄고 확인하세요.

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

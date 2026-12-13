# 게임과 게임 스튜디오

[English](game.md) · [갤러리 안내](gallery-navigation.ko.md) · [렌더링](rendering.ko.md) · [Duxel.Game](https://github.com/dimohy/Duxel.Game/blob/main/README.ko.md)

## 갤러리에서 체험하기

1. Windows 또는 Linux에서 [갤러리를 실행합니다](../README.ko.md#갤러리-실행하기).
2. **종합 예제 → Moonlake**에서 모범 주행을 보거나 새 경기를 시작하세요. 포인터나 좌우 방향키로 배를 조종해 부표 사이를 지납니다. 경기 중에 카메라를 바꾸고 마지막 관문을 지난 후 경기를 다시 볼 수 있습니다.
3. **렌더링 실험 → 윈드포스트 3D**에서 하늘을 끌어 풍차 주위를 둘러보세요. **풍차 돌리기**를 끄면 장면이 멈춥니다. **섬 더 표시**를 켜고 끄면서 인스턴스 수와 그리기 호출 횟수를 비교하세요. 그림자와 법선도 표시할 수 있습니다.
4. 미리보기 아래에서 C# 파일을 열어 보세요. `WindpostPage.cs`는 갤러리 소스입니다. `WindpostScene.cs`와 `MeshBatch.cs`는 갤러리를 빌드할 때 사용한 패키지에 들어 있습니다.

## 패키지 선택

Windows와 Linux 갤러리는 [Duxel.Game](https://www.nuget.org/packages/Duxel.Game/0.4.782)과 [Duxel.Scenes](https://www.nuget.org/packages/Duxel.Scenes/0.4.782)를 모두 직접 참조합니다. 갤러리를 설치하면 NuGet이 두 패키지를 자동으로 받습니다. 일반 데스크톱 호스트만 사용할 때는 게임 패키지가 설치되지 않습니다. 에디터는 별도의 .NET 도구로 설치합니다.

Duxel 호스트를 사용하는 앱에서 다음 명령으로 필요한 패키지를 추가할 수 있습니다.

```sh
dotnet add package Duxel.Game --version 0.4.782
dotnet add package Duxel.Scenes --version 0.4.782
```

직접 게임을 만든다면 [한 파일짜리 Light Trail 예제](https://github.com/dimohy/Duxel.Game/blob/main/samples/fba/LightTrail.cs)를 살펴보세요. 렌더 콜백이 불릴 때마다 `GameInputMap.Read`로 입력을 읽고, 화면을 표시할 때만 시뮬레이션을 한 번 진행합니다. 그 결과를 여러 카메라로 그릴 수 있습니다. [Moonlake 분할 화면](https://github.com/dimohy/Duxel.Game/blob/main/samples/Duxel.Moonlake/Program.cs)에서 이 방식을 확인할 수 있습니다.

## 메시 그리기와 화면 캡처

[Camera3D](https://github.com/dimohy/Duxel.Game/blob/main/src/Duxel.Game/Graphics3D/Camera3D.cs)는 장면을 표시할 영역과 시점, 투영 방식을 정합니다. [MeshBatch](https://github.com/dimohy/Duxel.Game/blob/main/src/Duxel.Game/Graphics3D/MeshBatch.cs)는 같은 도형과 텍스처, 골격 자세를 쓰는 인스턴스를 묶습니다. `End`에서 깊이 값을 기록하는 레이어를 만들고 부모 영역에 맞게 잘라 `AddMesh`를 호출합니다. [UiMeshGeometry](../src/Duxel.Core/UiMesh.cs)를 한 번 만든 뒤 여러 프레임에서 재사용하면 정점과 인덱스를 GPU에 유지할 수 있습니다.

앱 화면을 캡처하려면 `DuxelAppOptions.Frame.Capture`에 [DuxelFrameCapture](../src/Duxel.App/DuxelFrameCapture.cs)를 지정하세요. `Request`에 콜백을 전달한 후 앱이 대기 중이면 새 프레임을 요청합니다. 한 번에 하나의 요청만 대기할 수 있습니다. 렌더링 명령을 제출하는 스레드에서 콜백에 RGBA 픽셀을 전달합니다. 이때 GPU 작업이 끝나기를 기다리므로 성능 측정과 캡처는 따로 진행하세요. Windows에서 캡처를 차단한 창은 이 기능으로도 캡처할 수 없습니다.

## 장면 편집

.NET 11 SDK와 Vulkan 드라이버가 필요합니다. 쓰기 권한이 있는 폴더에서 실행하세요.

```sh
dotnet tool install Duxel.GameStudio --version 0.4.782 --tool-path ./.tools
./.tools/duxel-studio --scene Windpost
```

고리를 하나 선택해 위치를 옮겨 보고 F5를 눌러 경로를 시험하세요. Esc를 누르면 편집하던 장면으로 돌아옵니다. 에디터와 공용 장면, 게임 예제는 [Duxel.Game 저장소](https://github.com/dimohy/Duxel.Game)에 있습니다. 자원 추가, 애니메이션 편집과 저장 방법은 [게임 스튜디오 사용법](https://github.com/dimohy/Duxel.Game/blob/main/docs/studio.ko.md)을 참고하세요.

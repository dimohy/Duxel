# 게임과 게임 스튜디오

[English](game.md) · [갤러리 안내](gallery-navigation.ko.md) · [렌더링](rendering.ko.md) · [Duxel.Game](https://github.com/dimohy/Duxel.Game/blob/main/README.ko.md)

## 갤러리에서 체험하기

1. Windows 또는 Linux에서 [갤러리를 실행합니다](../README.ko.md#갤러리-실행하기).
2. **종합 예제 → Moonlake**에서 모범 주행을 보거나 새 경기를 시작하세요. 포인터나 좌우 방향키로 배를 조종해 부표 사이를 지납니다. 경기 중에 카메라를 바꾸고 마지막 관문을 지난 후 경기를 다시 볼 수 있습니다.
3. **렌더링 실험 → 윈드포스트 3D**에서 하늘을 끌어 풍차 주위를 둘러보세요. **풍차 돌리기**를 끄고 **그림자 표시**, **점광원**, **후처리**를 하나씩 바꿔 보세요. **섬 더 표시**를 켜면 인스턴스 수와 메시 묶음 수가 바뀝니다. 그림자를 그릴 때는 같은 묶음을 한 번 더 사용할 수 있습니다. 실제 GPU가 몇 번 그렸는지는 스튜디오의 **Profiler**에서 확인하세요. Duxel 0.7.11에서 장면 해상도를 바꾸는 방법은 [3D 장면의 해상도만 조절하기](rendering.ko.md#3d-장면의-해상도만-조절하기)를 참고하세요.
4. 미리보기 아래에서 C# 파일을 열어 보세요. `WindpostPage.cs`는 갤러리 소스입니다. `WindpostScene.cs`와 `MeshBatch.cs`는 갤러리를 빌드할 때 사용한 패키지에 들어 있습니다.

## 패키지 선택

Windows와 Linux 갤러리는 [Duxel.Game](https://www.nuget.org/packages/Duxel.Game/0.7.4)과 [Duxel.Scenes](https://www.nuget.org/packages/Duxel.Scenes/0.7.4)을 모두 직접 참조합니다. 갤러리를 설치하면 NuGet이 두 패키지를 자동으로 받습니다. 일반 데스크톱 호스트만 사용할 때는 게임 패키지가 설치되지 않습니다. 에디터는 별도의 .NET 도구로 설치합니다.

Duxel.Game 0.7.4는 .NET 11을 사용합니다. .NET 8~10용 데스크톱 갤러리는 게임 패키지 0.4.786을 유지합니다. .NET 11 앱에 Duxel 호스트를 설치한 뒤 필요한 패키지를 추가하세요.

```sh
dotnet add package Duxel.Game --version 0.7.4
dotnet add package Duxel.Scenes --version 0.7.4
```

직접 게임을 만든다면 [한 파일짜리 Light Trail 예제](https://github.com/dimohy/Duxel.Game/blob/main/samples/fba/LightTrail.cs)를 살펴보세요. 렌더 콜백이 불릴 때마다 `GameInputMap.Read`로 입력을 읽고, 화면을 표시할 때만 시뮬레이션을 한 번 진행합니다. 그 결과를 여러 카메라로 그릴 수 있습니다. [Moonlake 분할 화면](https://github.com/dimohy/Duxel.Game/blob/main/samples/Duxel.Moonlake/Program.cs)에서 이 방식을 확인할 수 있습니다.

## 메시 그리기와 화면 캡처

[Camera3D](https://github.com/dimohy/Duxel.Game/blob/main/src/Duxel.Game/Graphics3D/Camera3D.cs)는 장면을 표시할 영역과 시점, 투영 방식을 정합니다. [MeshBatch](https://github.com/dimohy/Duxel.Game/blob/main/src/Duxel.Game/Graphics3D/MeshBatch.cs)는 같은 도형과 텍스처, 골격 자세를 쓰는 인스턴스를 묶습니다. `End`에서 깊이 값을 기록하는 레이어를 만들고 부모 영역에 맞게 잘라 [`SubmitMeshBuffer`](../src/Duxel.Core/UiFrameStreams.cs)를 호출합니다. [UiMeshGeometry](../src/Duxel.Core/UiMesh.cs)를 한 번 만든 뒤 여러 프레임에서 재사용하면 정점과 인덱스를 GPU에 유지할 수 있습니다.

`UiMeshInstanceBuffer`에 물체를 추가한 뒤 `SubmitMeshBuffer`를 호출하면, 그 프레임이 인스턴스 데이터를 넘겨받습니다. 호출한 쪽은 비워진 버퍼에 바로 다음 묶음을 채울 수 있습니다. 정적 레이어에는 별도 사본을 남깁니다.

0.7.1부터는 `Add`의 두 번째 인수로 인스턴스를 그릴 단계를 정할 수 있습니다. 화면 안에 그림자만 드리우는 물체에는 `UiMeshPasses.Shadow`를, 그림자가 화면에 닿지 않는 물체에는 `UiMeshPasses.Camera`를 지정하세요. 가까운 묶음을 먼저 넘기고 텍스처로 구멍을 내는 묶음을 마지막에 넘기면 GPU가 가려진 면을 칠하지 않습니다. Duxel.Game 0.7.2부터는 `MeshBatch`가 그릴 단계를 알아서 고르고, `NearestFirst = true`로 설정하면 묶음의 순서도 정합니다. 메시를 만들려고 새로 채운 정점과 인덱스 배열은 `UiMeshGeometry.Wrap`에 복사 없이 넘길 수 있습니다. 그 뒤에는 배열을 바꾸지 마세요.

메시는 화면 밖으로 나가도 최대 30초 동안 GPU 메모리에 남으므로 카메라를 되돌리면 바로 다시 씁니다. 정점 색이나 모양을 바꾸려면 `UiMeshGeometry`를 새로 만들어야 합니다. 0.7.3 다음 버전에서는 이전 도형의 `MarkReplaced()`를 호출하세요. 그러면 렌더러가 그 도형을 마지막으로 그린 뒤 GPU 사본을 곧바로 비웁니다. 도형 자체는 계속 쓸 수 있습니다. 메시를 자주 다시 칠하는 세계에서 메모리를 아끼는 방법이며, 특히 휴대폰 브라우저에 도움이 됩니다.

`SubmitMesh`는 인스턴스와 관절 데이터를 현재 프레임에 복사하므로 호출 직후 입력 배열을 다시 쓸 수 있습니다. 이미 만든 `UiMeshBatch`를 여러 번 그릴 때는 `AddMesh`를 사용하세요. `Lighting3D.SunShadows`는 빛을 기준으로 그림자 지도를 만들 영역을 정합니다. 카메라 밖에서 장면 안으로 그림자를 드리우는 물체도 이 영역에 넣으세요. `PointLight`는 지정한 반경 안에만 영향을 줍니다. 등불이 많거나 실내와 시간대에 따라 빛이 달라지는 장면에는 [빛 격자](light-grid.ko.md)를 쓰세요. Duxel.Game 0.7.3부터 `Lighting3D.LightGrid`에 지정합니다.

`PostEffects`를 켜면 메시 레이어를 별도 버퍼에 그립니다. 레이어 안의 메시는 같은 시점과 클리핑 영역을 사용해야 합니다. 노출, 채도, 가장자리 어둡기와 빛 번짐은 해당 레이어에만 적용됩니다. 게임 점수나 메뉴는 레이어를 닫은 뒤 그리세요. [2D 인스턴싱과 레이어 재사용](rendering.ko.md)도 살펴보세요.

앱 화면을 캡처하려면 `DuxelAppOptions.Frame.Capture`에 [DuxelFrameCapture](../src/Duxel.App/DuxelFrameCapture.cs)를 지정하세요. `Request`에 콜백을 전달한 후 앱이 대기 중이면 새 프레임을 요청합니다. 한 번에 하나의 요청만 대기할 수 있습니다. 렌더링 명령을 제출하는 스레드에서 콜백에 RGBA 픽셀을 전달합니다. 이때 GPU 작업이 끝나기를 기다리므로 성능 측정과 캡처는 따로 진행하세요. Windows에서 캡처를 차단한 창은 이 기능으로도 캡처할 수 없습니다.

## 장면 편집

.NET 11 SDK와 Vulkan 드라이버가 필요합니다. 쓰기 권한이 있는 폴더에서 실행하세요.

```sh
dotnet tool install Duxel.GameStudio --version 0.7.4 --tool-path ./.tools
./.tools/duxel-studio --scene Windpost
```

고리를 하나 선택해 위치를 옮겨 보고 F5를 눌러 경로를 시험하세요. Esc를 누르면 편집하던 장면으로 돌아옵니다. 에디터와 공용 장면, 게임 예제는 [Duxel.Game 저장소](https://github.com/dimohy/Duxel.Game)에 있습니다. 자원 추가, 애니메이션 편집과 저장 방법은 [게임 스튜디오 사용법](https://github.com/dimohy/Duxel.Game/blob/main/docs/studio.ko.md)을 참고하세요.

# 창을 열지 않고 화면 그리기

[English](offscreen.md) · [렌더링 안내](rendering.ko.md) · [문서 목록](README.ko.md)

0.5.10부터 Duxel.Core의 [UiOffscreenSurface](../src/Duxel.Core/UiOffscreenSurface.cs)로 원하는 크기의 화면을 CPU 메모리에 그릴 수 있습니다. 모니터 해상도와 주사율에 관계없이 정지 화면을 만들 수 있습니다. PNG를 저장할 때는 Duxel.App을 사용합니다.

## 한 장 저장하기

같은 버전의 Duxel.App을 참조하는 .NET 콘솔 프로젝트에서 다음 코드를 실행하세요. 파일을 쓸 수 있는 폴더에서 실행하고 다시 저장할 때는 새 파일 이름을 지정하세요.

```csharp
using Duxel.App;
using Duxel.Core;

var evening = new UiOffscreenSurface(640, 360);
var dawn = new UiOffscreenSurface(640, 360);
var result = new UiOffscreenSurface(640, 360);
evening.Clear(new UiColor(20, 33, 67), .9f);
dawn.Clear(new UiColor(253, 195, 123), .5f);
result.Composite(evening, dawn, 1.25, .5f, UiOffscreenSurface.Dissolve);
DuxelFrameCapture.SavePng("half-light.png", result.View.Snapshot());
```

두 가지 불투명한 색을 `0.5`의 비율로 섞으면 두 색의 중간색이 나옵니다. 깊이 값은 `0.7`입니다. PNG에는 색 정보가 저장됩니다. 깊이 값도 필요하면 `result.Depth`를 따로 복사하세요.

## 여러 장면을 그려 합성하기

- 왼쪽 위가 원점입니다. 한 줄에는 `Width * 4`바이트가 들어갑니다. 각 픽셀은 색에 알파를 미리 곱하지 않은 RGBA8 형식입니다. `Colors`와 `RgbaPixels`는 같은 메모리를 가리킵니다. 깊이 값은 가까운 면에서 0, 먼 면에서 1입니다.
- [DrawMesh](../src/Duxel.Core/UiOffscreenSurface.Mesh.cs)에 삼각형의 정점과 인덱스, 카메라와 조명, 인스턴스를 전달합니다. 관절이 있는 모델은 관절 행렬을, 텍스처를 쓰는 모델은 CPU에서 읽을 수 있는 이미지도 전달합니다. `UiMeshFragmentShader`에서 위치, 법선, UV 좌표, 깊이, 장면 시각과 조명을 적용하기 전후의 색을 읽을 수 있습니다. 알파를 0으로 반환하면 해당 픽셀의 색과 깊이를 그대로 둡니다. 투영한 삼각형의 세 꼭짓점이 모두 같은 깊이에 있으면 모든 픽셀이 그 깊이를 유지합니다.
- 작은 이미지를 배경으로 쓸 때는 [Upscale](../src/Duxel.Core/UiOffscreenSurface.Upscale.cs)에 `UiImageData`를 전달하세요. 대상이 더 크면 선형 색 공간에서 알파를 곱해 보간하므로 투명한 픽셀의 색이 가장자리에 번지지 않습니다. 크기가 같으면 그대로 복사합니다. 깊이는 1로 초기화합니다. 글자와 도해는 이미지를 확대한 뒤에 그리세요.
- 햇빛에 따른 그림자를 그리려면 그림자 맵과 같은 해상도로 깊이를 따로 그려 `shadow`에 넘깁니다. 레이어에 들어갈 메시를 모두 그린 뒤 [후처리](../src/Duxel.Core/UiOffscreenSurface.Lighting.cs)를 한 번 적용합니다.
- 0.7.2부터는 `LightGrid`에 [빛 격자](light-grid.ko.md)를 지정해 메시를 비출 수 있습니다. 첫 메시를 그리기 전에 지정하세요. 그림자용 깊이를 그릴 때는 필요하지 않습니다.
- `Composite`는 행마다 `UiSurfacePass`를 호출합니다. 각 행의 모든 픽셀에 색과 깊이를 기록하세요. 입력과 출력의 크기는 같아야 하며 출력용 메모리는 따로 둡니다. 이미지 한 장에 필터를 적용할 때는 두 입력에 같은 화면을 전달합니다. 행을 순서대로 처리해야 한다면 `parallel: false`로 설정하세요. 여러 행을 병렬로 처리할 때는 셰이더와 콜백을 여러 스레드에서 동시에 실행해도 안전해야 합니다.
- 다음 프레임을 그릴 때 같은 메모리를 다시 사용할 수 있습니다. `UiSurfaceView`는 현재 픽셀을 직접 참조합니다. 다음 프레임을 그린 뒤에도 이전 이미지가 필요하다면 먼저 `Snapshot()`으로 복사하세요.

움직이는 모델과 자막, 소리를 같은 시각에 맞추는 방법은 함께 개발 중인 [Duxel.Game 영상 예제](https://github.com/dimohy/Duxel.Game/tree/main/samples/Duxel.Film)에서 확인할 수 있습니다.

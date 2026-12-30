# 압축 텍스처와 메시 재질

[English](texture-compression.md) · [렌더링](rendering.ko.md) · [실행 예제](../samples/fba/duxel_material.cs)

Duxel은 미리 압축한 DDS 이미지와 일반 RGBA 재질 맵, [인텔 TSNC v2](https://github.com/intel/tsnc)의 일부 형식을 읽습니다. Duxel 0.7.3에서는 GPU가 직접 읽을 수 있는 KTX 2 파일을 지원하고 웹에서도 압축한 재질을 그립니다. 기존 `SubmitMesh` 호출은 이전과 같은 렌더링 파이프라인을 사용합니다.

## 갤러리에서 비교하기

[갤러리 0.7.11을 실행](../README.ko.md#갤러리-실행하기)하고 **렌더링 실험 → 텍스처 압축**을 여세요. [Make-GalleryMaterial.cs](../scripts/Make-GalleryMaterial.cs)로 512 × 256 크기의 청자 유약 무늬를 TSNC와 BC7 DDS 파일로 만들 수 있습니다. BC7 인코더는 재질 파일을 만들 때만 필요합니다.

1. **RGBA8**을 선택하세요. 구체를 끌어 회전시키고 **색상만 보기**나 **법선 표시**를 켜서 무늬와 표면의 굴곡을 살펴보세요.
2. **GPU 시간 측정**을 누르고 구체가 멈추면 **기준값 저장**을 누르세요. 창 크기, 시점, 음영 설정을 유지하고 **BC1**, **BC7**, **TSNC**로 바꿔 다시 측정하세요. 중앙값은 조작 버튼을 포함한 갤러리 전체를 그린 시간입니다. 시간을 측정할 수 없는 환경에서는 지원 여부를 표시합니다.
3. 막대 길이를 비교하세요. RGBA8 맵 세 장은 1,536KiB입니다. BC5 법선 맵과 BC1 표면 속성 맵에 색상 맵을 더하면 BC1 색상을 쓸 때 256KiB, BC7 색상을 쓸 때 320KiB입니다. TSNC는 텍스처 160KiB와 디코더 매개변수 2,736바이트를 씁니다. 드라이버가 추가로 확보하는 메모리는 제외했습니다.
4. **기기별 형식**을 선택하고 미리 보기 아래에서 실제 출력 형식을 확인하세요. ASTC 4×4로 압축한 맵 세 장은 384KiB입니다. EAC RG11이나 BC5를 쓰면 채널을 둘씩 묶어 네 장에 512KiB를 씁니다. 각각 빨강과 초록, 법선 X와 Y, 주변광 차폐와 거칠기, 파랑과 금속성을 담습니다. 셰이더가 이 값을 조합해 같은 재질을 그립니다. 구체의 각도를 유지한 채 형식을 바꿔 보세요.
5. WebGPU와 WebGL 2에서 **TSNC**를 사용하려면 BC1·5·7과 재질 맵을 모두 지원해야 합니다. BC 형식 중 일부를 지원하지 않으면 갤러리가 기기에 맞는 형식을 선택합니다. 적합한 압축 형식이 없거나 기기별 파일을 읽지 못하면 복원한 맵으로 그리고 실제 출력 형식을 표시합니다. GPU 시간을 재려면 타임스탬프 기능이나 시간 측정 확장도 필요합니다.

![청자 유약 무늬와 다섯 가지 형식의 텍스처 용량](images/gallery-texture-compression.ko.png)

**렌더링 실험 → 글꼴 아틀라스**에서 글자를 고르거나 **다음 글자**를 누르세요. **픽셀 격자**를 켜고 끄면 각 픽셀에 글자가 차지하는 비율과 확대한 글자 모양을 비교할 수 있습니다. 캐시 막대는 아틀라스 전체의 픽셀과 마스크를 무손실로 저장하는 데 필요한 용량입니다. 글자 폭 등의 정보와 파일 헤더는 제외합니다. 브라우저는 내장 비트맵 글꼴을 씁니다. 한 채널로 구성된 아틀라스에는 같은 크기를 네 채널로 저장했을 때의 용량도 표시합니다.

![‘한’을 확대한 모습과 글꼴 아틀라스의 캐시 저장 전후 용량](images/gallery-font-atlas.ko.png)

## 기기에 맞는 KTX 2 파일과 밉 레벨 고르기

Duxel 0.7.3에서 **렌더링 실험 → 텍스처 형식과 밉 레벨**을 여세요. 화면 배율을 100%로 두고 **절반 크기**를 선택하세요. **표시 크기에 맞추기**를 켜고 꺼도 호수는 화면에서 96 × 64픽셀을 차지합니다. BC7이나 ASTC로 압축한 192 × 128 원본은 24KiB, 가로와 세로를 절반으로 줄인 이미지는 6KiB입니다. 불투명 ETC2는 각각 12KiB와 3KiB입니다. **GPU 압축**을 끄면 96KiB인 RGBA8 원본과 비교할 수 있습니다. 화면 배율이 200%면 절반 크기로 표시해도 실제로는 192 × 128픽셀이 필요합니다. 창이 넓으면 포인터가 가리키는 부분을 확대해서 보여 줍니다.

![호수와 확대한 부분, GPU에 올린 텍스처 용량](images/gallery-texture-mip.ko.png)

파일을 만들 컴퓨터에 [Khronos KTX-Software](https://github.com/KhronosGroup/KTX-Software/releases)를 설치하세요. 예제에서는 4.4.2를 사용했습니다. `ktx`가 실행 파일 검색 경로에 없으면 `KTX_TOOL`에 실행 파일 경로를 지정하세요. 명령마다 새 출력 폴더를 사용하세요.

```sh
dotnet run --file scripts/Make-Ktx2.cs -c Release -- samples/Duxel.Gallery/Assets/Image/alpine-lake.png artifacts/lake 4 --opaque
dotnet run --file scripts/Make-Ktx2.cs -c Release -- --material samples/Duxel.Gallery/Materials/Celadon.tsnc artifacts/celadon
```

[Make-Ktx2.cs](../scripts/Make-Ktx2.cs)는 Basis Universal의 UASTC 형식으로 중간 파일을 만들고 Zstandard로 압축합니다. 이 파일을 기기별 형식으로 미리 변환한 뒤 검사합니다. 앱에는 GPU가 바로 읽는 파일과 호환용 이미지를 넣고 중간 파일은 제작에만 사용하세요. 투명한 부분이 없는 그림에만 `--opaque`를 쓰세요. UI에 투명한 이미지를 쓰려면 압축하기 전에 색상에 알파를 곱하세요. sRGB 색상에는 `--srgb`를 지정하고 앱에서도 sRGB 형식을 요청하세요. 법선과 표면 속성은 선형 값으로 유지합니다.

`ui.TextureFeatures.PreferredColorFormat(opaque: true)`는 ASTC 4×4, BC7, ETC2 RGB, 비압축 RGBA8 순으로 지원하는 형식을 찾습니다. 선택한 형식의 파일을 여세요. 압축 파일을 읽을 때는 화면에서 차지할 가로와 세로 크기를 실제 픽셀 수로 넘깁니다.

```csharp
// 그리기 단계에서 기기에 맞는 KTX 2 파일을 선택한 뒤 호출합니다.
using var file = File.OpenRead(path);
var texture = UiBlockTexture.ReadKtx2(file, ui.TextureFeatures, pixelWidth, pixelHeight, out int mip);
var id = ui.AllocateOwnedTextureId();
ui.QueueTextureUpdate(texture.CreateTextureUpdate(id));
```

위처럼 읽을 위치를 바꿀 수 있는 스트림을 넘기면 헤더와 색인, 형식 정보 일부를 확인한 뒤 화면에 필요한 크기를 채우는 가장 작은 밉 레벨만 읽습니다. 원본보다 크게 표시할 때는 원본 크기를 씁니다. 렌더러에 따라 가로와 세로가 모두 4의 배수여야 합니다. `ReadKtx2(bytes, mip)`는 메모리에서 지정한 레벨을 복사 없이 참조합니다. 두 방식 모두 지원하는 블록 형식으로 압축한 2D 이미지 한 장을 읽으며, 추가 압축은 미리 풀어야 합니다. 배열이나 큐브 맵, 변환 전의 Basis 파일은 먼저 가공하세요.

[PortableTexture.cs](../samples/Shared/PortableTexture.cs)에서 화면 배율을 반영하고 선택한 이미지를 재사용한 뒤 화면을 떠날 때 해제하는 방법을 확인하세요. [웹에서는 기기에 맞는 파일 하나](browser.ko.md#필요할-때-텍스처-불러오기)를 전부 내려받고 GPU에는 한 레벨만 올립니다.

## 재질 예제 실행하기

저장소 루트에서 `global.json`이 지정한 SDK로 실행합니다. 첫 명령은 외부 파일 없이 도자기 표면을 만듭니다. 마우스를 움직여 조명을 바꾸고, 클릭하거나 스페이스바를 눌러 조명을 비춘 모습과 기본 색상, 법선을 차례로 살펴보세요.

```sh
dotnet run --file samples/fba/duxel_material.cs -c Release
dotnet run --file samples/fba/duxel_material.cs -c Release -- material.tsnc
dotnet run --file samples/fba/duxel_material.cs -c Release -- material.tsnc --inline
dotnet run --file samples/fba/duxel_material.cs -c Release -- material.tsnc --decoded
```

앱 인수를 구분하는 `--` 뒤에 `--capture new.png`를 추가하면 조명을 고정하고 한 프레임을 저장한 뒤 종료합니다. 새 파일 이름을 지정하세요. 이 예제는 TSNC 파일을 열 때 변환 결과를 디스크에 저장해 다음 실행에 재사용합니다.

## 재질을 복원할 시점 고르기

| 방식 | 처리 방법 | 4K 시험 재질의 GPU 텍스처 |
| --- | --- | ---: |
| `Blocks` (기본값) | 로딩할 때 4×4픽셀씩 복원하면서 색상은 BC1, 법선 XY는 BC5, 재질 속성은 BC1로 압축합니다. 블록으로 바꿀 때 일부 정보가 손실됩니다. | 32MiB |
| `Inline` | BC1로 압축된 잠재 특성 맵 네 장을 올립니다. 화면에 그릴 때 프래그먼트 셰이더가 신경망을 실행하므로 화면을 많이 채울수록 연산량이 늘어납니다. | 20MiB와 모델 |
| `Decoded` | 로딩할 때 RGBA8로 한 번 복원합니다. 블록으로 다시 압축하는 과정이 없어 화질을 비교할 기준으로 쓸 수 있습니다. | 192MiB |

해상도 단계 하나를 선택했을 때의 크기입니다. 시험 파일에는 4096×4096 두 장과 2048×2048 두 장이 들어 있습니다. 일반 셰이더의 FP32 계수는 2,736바이트 또는 7,472바이트입니다. FP16 버퍼 크기는 드라이버에 따라 달라집니다. 표에는 전송용 버퍼와 드라이버의 관리 비용, CPU 메모리를 포함하지 않았습니다.

Vulkan에서 프래그먼트 셰이더가 [협력 벡터 연산](https://docs.vulkan.org/refpages/latest/refpages/source/VK_NV_cooperative_vector.html)을 지원하면 `Inline` 방식으로 FP16 ReLU 모델을 가속할 수 있습니다. 렌더러는 벡터 길이와 부동소수점 지원 여부, 모델의 연산 범위를 검사합니다. 조건에 맞으면 드라이버가 권장하는 형식으로 행렬을 한 번 배치해 해당 장치에서만 사용합니다. 그 밖의 지원 모델은 FP32 셰이더로 복원합니다. 정밀도에 따라 결과가 조금 달라질 수 있습니다. BC로 다시 압축하지 않은 기준 화면은 `Decoded`로 확인하세요.

UI 스레드에서 `ui.TextureFeatures`를 먼저 읽습니다. 큰 파일은 별도 작업에서 한 번만 준비합니다. 기다리는 동안 로딩 화면을 보여 주고, 작업이 끝나면 다음 프레임을 요청합니다. 전체 흐름은 [예제 코드](../samples/fba/duxel_material.cs)를 참고하세요.

```csharp
var features = ui.TextureFeatures;
var loading = Task.Run(() =>
    UiTsncTextureSet.Read(File.ReadAllBytes(path), mip: 0)
        .Prepare(features, useDiskCache: true, cancellationToken: token), token);
```

작업이 끝나면 화면을 그리는 단계에서 `loading.GetAwaiter().GetResult().Upload(ui)`를 한 번 호출하고 반환값을 `material`에 보관합니다. 뷰포트를 지정하고 깊이를 기록하는 `UiLayer3D` 안에서 다음과 같이 그립니다.

```csharp
ui.SubmitMaterialMesh(geometry, view,
    [new UiMeshInstance(Matrix4x4.Identity, Vector4.One, Roughness: 1, Metallic: 1)],
    material);
```

인스턴스의 거칠기와 금속성 값은 재질 맵의 해당 채널에 곱해집니다. 금속성을 0으로 두면 재질 맵의 금속성이 적용되지 않습니다. 접선 공간의 법선 XY는 0~1로 표현하고, ARM 맵은 선형 RGB 채널에 주변광 차폐·거칠기·금속성을 차례로 담습니다. 셰이더는 정점 위치와 UV로 접선 방향을 구합니다. UV에서 방향을 구할 수 없으면 메시 자체의 법선을 사용합니다.

- 이 재질을 쓰는 그리기 명령과 캐시된 레이어를 모두 제거한 뒤 다음 프레임의 그리기 단계에서 같은 컨텍스트로 `material.Release(ui)`를 호출합니다. 업로드가 끝나면 완료된 작업과 CPU에 남은 재질 데이터의 참조도 해제합니다. 기존 텍스처 ID 세 개를 직접 넘겼다면 호출자가 텍스처 수명을 관리합니다.
- `UiMeshMaterial.UploadTsnc(ui, source)`는 동기식이므로 작은 파일에 적합합니다. `Prepare`는 기본적으로 변환 결과를 디스크에 쓰지 않습니다. `useDiskCache: true`로 설정하면 호환되는 앱끼리 [Duxel 캐시](rendering.ko.md#다른-앱에서-캐시-재사용하기)의 `Tsnc/v1`에서 검증된 블록을 공유합니다. 선택한 데이터와 크기, 모델로 캐시 키를 만듭니다. 디스크에 보관해도 되는 자료에만 켜세요.
- BC1·5·7 중 하나라도 지원하지 않으면 TSNC를 RGBA8로 복원합니다. 재질 맵을 지원하지 않는 호스트에는 기본 색상만 넘깁니다. 압축 블록을 직접 올릴 때는 `features.Supports(format, width, height)`로 지원 여부를 확인하고 대체 파일도 준비하세요. 갤러리는 앞에서 만든 ASTC와 EAC 맵도 읽을 수 있습니다.
- 리틀 엔디언 v2 파일 중 BC1 표면 네 장과 12 → H → H → 9 모델(H는 16 또는 32)을 가진 형식을 읽습니다. 계수는 FP16·FP32, 활성화 함수는 ReLU·SiLU·GELU를 지원합니다. 출력은 선형 기본 색상, 법선, ARM 순서입니다. 네 장에 모두 존재하는 밉 레벨 하나를 골라 올립니다. TSNC 파일 제작에는 인텔 도구를 사용합니다. Duxel 앱을 실행할 때 인텔 SDK를 설치할 필요는 없습니다.

## 일반 이미지와 DDS 사용하기

- 선형 `UiImageData` 세 장을 `UiPreparedMaterial.FromMaps(features, color, normal, arm)`에 넘깁니다. 색상과 ARM 맵은 불투명해야 합니다. BC를 지원하면 TSNC 변환에 쓰는 블록 인코더로 압축합니다.
- `UiBlockTexture.Encode(image, format)`는 불투명 RGB를 BC1로, 빨강과 초록 채널을 부호 없는 BC5로 변환합니다. sRGB 형식에는 이미 sRGB로 표현한 바이트를 넘깁니다. BC7은 미리 압축한 자료를 사용합니다.
- `UiBlockTexture.ReadDds(bytes, mip)`는 기존 DXT1·ATI2·BC5U 또는 DX10 BC1·5·7 헤더가 있는 2D 이미지 한 장을 읽습니다. 배열, 큐브 맵, 볼륨 텍스처는 지원하지 않습니다. BC1은 불투명 RGB로 읽으며, 투명한 BC7 UI 이미지는 압축 전에 색상에 알파를 곱해야 합니다.
- `ui.TextureFeatures.Supports(texture.Format, texture.Width, texture.Height)`로 지원 여부를 확인한 뒤 `ui.QueueTextureUpdate(texture.CreateTextureUpdate(id))`로 올립니다. 재질 맵은 `UiMeshMaterial.UploadBlocks`로 올립니다. 렌더러가 읽을 때까지 원본 메모리를 변경하지 마세요.
- 직접 갱신할 때는 `IsColorImage = true`로 설정하고 빈틈없이 이어 붙인 블록을 `RgbaPixels`에 넘깁니다. 4×4 블록 하나는 BC1과 ETC2 RGB가 8바이트, BC5·7과 ASTC, EAC RG11, ETC2 RGBA가 16바이트입니다. 크기와 위치는 텍셀 단위로 지정합니다. 영역은 블록 경계에서 시작해야 하며, 오른쪽이나 아래쪽 끝에서만 마지막 블록의 일부를 사용할 수 있습니다. 필요한 바이트 수는 `format.ByteCount(width, height)`로 계산합니다.

## 화면을 가득 채운 재질의 렌더링 시간 측정하기

Windows에서 Duxel 0.6.0을 Release로 빌드하고 1920×1080 화면을 메시 하나로 채웠습니다. 카메라와 조명을 고정한 채 [인텔 시험 자료](https://github.com/intel/tsnc/tree/36d994ae983f498a7c32dc63e65a80ea7866103b/tests/data)의 4K 재질을 하나씩 그렸습니다. .NET 11.0.1과 Vulkan, GeForce RTX 5070 Ti Laptop GPU, 드라이버 621.47을 사용했습니다. 아래 값은 GPU 렌더링 시간의 중앙값입니다. 앱 전체의 프레임 속도는 다른 그리기 작업과 CPU 부하에 따라 달라집니다.

| 파일과 은닉층 너비 | Decoded | Blocks | Inline FP16 | Inline FP32 |
| --- | ---: | ---: | ---: | ---: |
| `test1.tsnc` · 16 | 340.7µs | 81.3µs | 155.0µs | 726.1µs |
| `test2.tsnc` · 32 | 339.3µs | 81.1µs | 226.4µs | 1,913.6µs |

이 장면에서는 `Blocks`가 가장 빨랐습니다. 조명을 비춘 결과를 `Decoded`로 그린 화면과 비교했을 때 RGB 기준 최대 신호 대 잡음비(PSNR)는 각각 43.27dB와 43.62dB였습니다. 텍스처 메모리를 가장 적게 쓰는 `Inline`은 FP16에서 48.10dB와 47.21dB, FP32에서 48.11dB와 47.22dB였습니다. 기준 화면에도 TSNC 압축으로 인한 손실은 이미 반영돼 있습니다. 재질을 준비하는 시간은 따로 측정했습니다. 가속을 켜고 세 번 실행했을 때 처음 블록을 만들려면 216~478ms가 걸렸고, 캐시에서 읽을 때는 14~22ms가 걸렸습니다.

Windows에서 재현하려면 위의 두 파일을 Git LFS로 받아 실제 바이너리를 준비하세요. 테스트 프로세스에 `DUXEL_TEST_MATERIAL_BENCH=1080p`를 설정하고 매번 새 출력 경로를 지정합니다.

```sh
dotnet run --project tests/Duxel.Graphics.Tests -c Release -p:DuxelBenchmarkFramework=net11.0-windows -p:DuxelValidationHooks=true -- fresh-output texture-compression test1.tsnc test2.tsnc
```

검사는 수직 동기화를 끄고 세 가지 방식을 여섯 가지 순서로 실행합니다. 순서를 바꿀 때마다 각 방식으로 60프레임을 먼저 그린 뒤 180프레임을 기록합니다. 세 번 실행한 뒤 `intel-16-frames.csv`와 `intel-32-frames.csv`에서 파일과 방식별로 `gpu_us`를 모아 중앙값을 구합니다. 표의 각 칸은 3,240개 표본으로 계산했습니다. 로그에서 실제로 사용한 디코더를 확인하세요. FP32를 측정할 때는 같은 실행 파일에 `DUXEL_TEST_DISABLE_COOPERATIVE_VECTOR=1`을 설정합니다. 이 설정은 검증용 빌드에서만 동작합니다.

## 글꼴

Duxel 앱은 TrueType 글꼴 아틀라스에서 사용하지 않는 행을 줄입니다. 글자 간격과 위치는 유지합니다. 빌더를 직접 호출할 때는 지정한 크기를 그대로 돌려줍니다. 흑백 글자는 알파 한 바이트로 저장합니다. Vulkan은 가장 가까운 픽셀을 읽을 때 R8을 쓰고, 선형 보간 시에는 마스크와 알파 두 채널을 씁니다. 브라우저는 업로드 전에 원래 형식으로 확장합니다. 서브픽셀 글자의 RGB 정보는 RGBA에 보존합니다. 픽셀을 직접 읽을 때는 `atlas.Format`을 확인하거나 `UiFontAtlasState`의 변환 메서드를 사용하세요. 이 최적화는 글자 이미지에 적용되며 문자열과 문서의 저장 형식은 그대로입니다.

디스크 캐시에는 빈 픽셀의 위치를 비트로 표시하고 색이 있는 픽셀만 저장합니다. 빈 곳이 적어서 절감 효과가 작으면 기존처럼 마지막 글자까지 그대로 저장합니다. 읽을 때는 아틀라스가 사용할 메모리에서 원본 바이트를 복원합니다. 앱끼리 공유하던 개별 글자 캐시는 그대로 쓸 수 있습니다. 절감 폭은 글꼴과 글자 구성, 아틀라스 크기에 따라 달라집니다.

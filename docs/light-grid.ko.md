# 빛 격자로 3D 세계 밝히기

[English](light-grid.md) · [메시 그리기](game.ko.md#메시-그리기와-화면-캡처) · [렌더링 안내](rendering.ko.md) · [문서 목록](README.ko.md)

블록으로 만든 세계에서는 등불과 실내의 빛을 정점 색에 넣는 경우가 많습니다. 그러면 등불 하나를 켤 때마다 주변 메시를 다시 칠해야 하고, 해가 질 때는 모든 메시를 다시 칠해야 합니다. 0.7.2부터는 [UiLightGrid](../src/Duxel.Core/UiLightGrid.cs)에 보는 사람 주변의 빛을 칸으로 나누어 담을 수 있습니다. Vulkan과 WebGPU, WebGL 2 렌더러는 조명을 받는 픽셀마다 이 칸을 읽습니다. 등불을 켜면 그 주변의 칸만 바뀝니다. 노을빛과 날씨, 등불의 세기는 프레임마다 정하는 값이므로 칸을 바꾸지 않아도 됩니다.

Duxel은 빛을 저장하고 GPU로 보내 장면에 적용합니다. 등불의 빛이 칸 사이로 어떻게 퍼지는지는 앱이 정합니다. 예를 들어 이웃한 블록을 차례로 따라가며 계산할 수 있습니다.

![해 질 녘 마당에서 등불이 땅과 집, 나무를 비추는 모습](images/gallery-light-grid.ko.png)

갤러리에서 **렌더링 API → 렌더링 실험 → 빛 격자**를 열어 보세요. 마당에 등불을 놓고 시간대를 바꿀 수 있습니다. 장면 아래에는 새 등불의 빛을 GPU로 얼마나 보냈는지 표시됩니다. 시간대를 바꿀 때는 보내지 않습니다. [LanternYard.cs](../samples/Shared/LanternYard.cs)에는 빛이 퍼지는 계산까지 포함한 전체 장면이 있습니다.

## 장면에 격자 연결하기

1. 세계마다 `UiLightGrid`를 하나 만들어 계속 씁니다. 기본 격자에는 단계가 둘 있습니다. 가까운 단계는 한 변이 0.5단위인 칸 96 × 32 × 96개로 주변을 담습니다. 먼 단계는 한 변이 2단위인 칸을 같은 수만큼 써서 그 바깥까지 담습니다.
2. 보는 사람이 움직이면 두 단계 모두 `Follow`를 호출합니다. 새로 범위에 들어온 칸을 최대 세 개의 상자로 알려 줍니다. 이 칸의 빛을 기록하세요.
3. 등불이나 벽이 바뀌면 영향을 받는 칸을 다시 기록합니다.
4. 프레임마다 장면을 그리는 레이어에 `LightGrid`를 지정합니다.

```csharp
private readonly UiLightGrid _light = new();
private readonly UiCellBox3D[] _entered = new UiCellBox3D[3];
private UiLightCell[] _cells = [];

private void Follow(Vector3 viewer)
{
    for (int level = 0; level < _light.LevelCount; level++)
    {
        var cell = viewer / _light.Level(level).CellSize;
        var center = new UiCell3D((int)MathF.Floor(cell.X), (int)MathF.Floor(cell.Y), (int)MathF.Floor(cell.Z));
        int count = _light.Follow(level, center, _entered);
        for (int i = 0; i < count; i++) Write(level, _entered[i]);
    }
}

private void Write(int level, UiCellBox3D box)
{
    float size = _light.Level(level).CellSize;
    int count = box.Size.X * box.Size.Y * box.Size.Z, i = 0;
    if (_cells.Length < count) _cells = new UiLightCell[count];
    for (int z = 0; z < box.Size.Z; z++)
    for (int y = 0; y < box.Size.Y; y++)
    for (int x = 0; x < box.Size.X; x++)
        _cells[i++] = LightAt(new Vector3(box.First.X + x + .5f, box.First.Y + y + .5f, box.First.Z + z + .5f) * size);
    _light.Write(level, box, _cells.AsSpan(0, count));
}

// 트인 곳에 켜 둔 따뜻한 등불 하나입니다. 실제 세계에서는 등불과 칸 사이의 벽도 확인하세요.
private UiLightCell LightAt(Vector3 place)
{
    if (IsWall(place)) return default;
    var toLamp = _lamp - place;
    float distance = MathF.Max(toLamp.Length(), .01f);
    float level = 2.2f / (1 + .55f * distance * distance);
    return new(new Vector3(1, .7f, .4f) * level, Open: 1, toLamp / distance, Sky: 1);
}
```

그런 다음 메시를 그리는 레이어에 격자를 넘깁니다. Duxel.Game 0.7.3에서는 `Lighting3D.LightGrid`에 지정하면 `MeshBatch`가 나머지를 처리합니다.

```csharp
var light = new UiLightGridView(_light)
{
    Center = viewer,
    Strength = evening,
    SkyColor = new(.8f, .92f, 1.25f),
    IndoorColor = new(.07f, .075f, .09f)
};
var scene = new UiLayer3D(Matrix4x4.Identity) { Viewport = area, DepthScopeId = 1, LightGrid = light };
```

격자를 지정하지 않은 레이어는 이전과 똑같은 셰이더로 똑같이 그립니다. `UiMeshShader.Unlit` 인스턴스는 자기 색을 그대로 유지하므로 등불의 유리처럼 빛나는 물체에 쓰세요.

## 칸에 담는 값

| 값 | 뜻 |
| --- | --- |
| `Light` | 모든 등불을 가장 밝게 켰을 때의 빛 색입니다. 등불을 마주 보는 흰 면은 0.6 정도까지 이 색 그대로 보입니다. 더 밝은 빛은 렌더러가 `Ceiling`에 가깝게 눌러 줍니다. 그래서 1은 0.87로 보입니다. 합이 1을 넘어도 됩니다. |
| `Open` | 공기는 1, 벽은 0입니다. `default`는 벽이며, 아직 값을 기록하지 않은 칸도 벽으로 봅니다. |
| `Direction` | 빛이 오는 쪽의 평균 방향입니다. 등불이 하나면 길이가 1이고, 사방에서 고르게 오면 0입니다. |
| `Sky` | 하늘이 보이는 비율이며 0부터 1까지입니다. 햇빛은 4분의 1부터 온전히 비치고, 16분의 1 아래에서는 비치지 않습니다. |
| `Steady` | `Light`에서 가장 큰 채널 값 중 낮에도 켜 두는 빛의 몫입니다. 화덕이나 동굴 등불이 여기에 해당합니다. |

`Light`, `Direction`, `Sky`, `Steady`에는 `Open`을 곱한 값을 넣습니다. 그래서 가까운 칸 4 × 4 × 4개의 평균이 그 자리를 덮는 먼 칸의 값이 됩니다.

- **한 칸에 등불이 여럿일 때.** 등불마다 빛을 `L`, 등불을 향하는 방향을 `d`라고 하겠습니다. 빛의 합 `P = Σ L`과 평균 방향 `D = Σ (L의 밝기 · d) / Σ L의 밝기`를 구합니다. 두 등불 사이에서는 `D`가 짧아집니다. 그러면 그 자리에 있는 벽은 양쪽 면이 모두 `P`를 그대로 받아 너무 밝아집니다. `D`의 길이를 `m`이라 할 때 `s = m + (1 − m)(1 − 0.75 · Shape)`를 곱해 `P · s`를 저장하세요. `Steady`에도 같은 `s`를 곱합니다.
- **칸보다 얇은 벽.** 이런 벽이 지나는 칸은 양쪽에 걸쳐 있어 빛이 벽을 넘어갑니다. 트인 부분의 값을 `Open`까지 모두 16분의 1로 줄여 저장하세요.
- **실내.** 방과 터널에는 작은 `Sky`를 넣고, 기본 밝기는 `IndoorColor`로 정합니다. 문과 창문 근처에서는 `Sky`를 몇 칸에 걸쳐 서서히 줄이세요.
- **빛을 더한 값이 클 때.** 줄이지 말고 그대로 저장하세요. 렌더러가 `Strength`를 곱한 다음 지나치게 밝은 값을 눌러 줍니다.

## 프레임마다 정하는 값

| 설정 | 쓰임 |
| --- | --- |
| `Strength`, `SteadyStrength` | 저장한 빛과 그중 늘 켜 두는 몫의 배율입니다. 저녁이 되면 `Strength`를 올리세요. |
| `SkyColor`, `IndoorColor` | 하늘이 보이는 곳에서는 뷰의 주변광에 `SkyColor`를 곱합니다. 보이지 않는 곳에서는 주변광 대신 `IndoorColor`를 씁니다. |
| `Center` | `Follow`에 넘긴 지점을 인스턴스 변환과 같은 공간의 좌표로 지정합니다. 이 지점을 중심으로 두 단계가 섞여, 격자가 한 칸씩 움직이는 순간이 보이지 않습니다. |
| `Origin`, `OriginCell` | 가까운 칸 하나에서 좌표가 가장 작은 꼭짓점이 인스턴스 변환 공간의 어디에 있는지 알려 줍니다. 카메라를 중심으로 세계를 옮겨 그리거나 원점에서 먼 곳을 그릴 때 지정하세요. |
| `Offset` | 면에서 몇 칸 앞의 빛을 읽을지 정합니다. 0.5보다 크면 얇은 벽 건너편의 빛까지 읽어 빛이 새어 보일 수 있습니다. |
| `Shape` | 빛을 등진 면을 얼마나 어둡게 할지 정합니다. |
| `Ceiling`, `Dimming` | 등불은 대략 `Ceiling`까지만 밝아집니다. `Dimming`은 강한 등불 옆에서 하늘빛을 그만큼 줄여, 두 빛이 더해져 하얗게 뜨지 않게 합니다. |

노을빛은 `SkyColor`와 뷰의 햇빛 색에 넣으세요. 메시에는 재질의 원래 색만 남깁니다.

## 옮기고 바꾸기

- `Follow`는 격자를 칸 단위로 옮깁니다. `slack: 3`을 지정하면 조금씩 오가는 움직임에는 격자가 그대로 있습니다. 칸이 적은 방향에서는 더 일찍 따라옵니다. `slack`은 방향마다 칸 수의 8분의 1에서 1을 뺀 값까지만 쓰기 때문입니다. 32칸이면 3, 16칸이면 1입니다. 범위에 남은 칸은 값을 유지하며 다시 보내지 않습니다.
- 각 단계는 바깥쪽 칸에서 서서히 옅어지고 다음 단계가 그 자리를 이어받습니다. 이 경계의 폭은 최대 네 칸이며, `Center`를 지정하면 `slack + 1`칸이 더해집니다. 높이가 32칸인 단계는 `slack`이 기본값일 때 보는 사람의 위아래로 9칸까지 온전히 비춥니다. 바닥과 천장이 그 안에 들어오도록 단계의 크기를 정하세요.
- 멀리 순간 이동한 뒤에는 가까운 상자부터 기록하세요. 값이 없는 칸은 벽으로 봅니다. 주변에 값이 하나도 없는 면은 먼 단계를 읽고, 거기에도 없으면 트인 야외로 봅니다.
- `Write`와 `Fill`은 다른 스레드에서 호출해도 됩니다. 그사이 범위를 벗어난 칸은 무시합니다. 앱에서 기록하는 순서는 앱이 지켜야 합니다.
- 같은 값은 다시 보내지 않습니다. 등불만 바꾸려면 `Read`로 상자를 읽어 빛만 고친 뒤 다시 기록하세요.
- 한 프레임에 보낸 양은 `UiRendererFrameMetrics.MeshLightUploadBytes`에서 확인합니다. 바뀌지 않은 격자는 0입니다.
- 세계를 떠날 때 `Dispose`를 호출하세요. 렌더러가 사본을 해제합니다.

## 작은 방에서 빛을 한 번 반사하기

Duxel 0.7.17에는 [`UiLightGrid.Bounce`](../src/Duxel.Core/UiLightGrid.Bounce.cs)가 있습니다. 직접 들어오는 빛을 담은 배열과 결과를 담을 별도 배열을 `Write`와 같은 순서로 준비합니다. `UiDiffusePatch`에는 벽이 놓인 칸, 방 안쪽을 향하는 법선, 벽에 도달한 빛, 무광 표면의 색과 면적을 지정합니다. 색은 선형 RGB로 나타내고 한 칸의 면적을 1로 둡니다. 빛이 벽에 닿는 각도와 그림자는 입사광에 반영합니다. 벽 색은 표면의 반사율에만 넣으세요.

```csharp
UiDiffusePatch wall = new(wallCell, Vector3.UnitX, incoming, new(1, .2f, .1f));
UiLightGrid.Bounce(room, direct, [wall], 6, output);
grid.Write(0, room, output);
```

예제의 반경은 6칸입니다. `Open <= 1f / 16`인 칸은 모서리에서 만나는 빛도 차단합니다. 등불을 옮기거나 문을 닫으면 직접 들어오는 빛부터 다시 계산하세요. 직전 결과를 다음 입력으로 쓰면 빛이 누적됩니다. 구역별로 계산할 때는 반경 안에서 빛을 반사하거나 가리는 주변 칸도 포함하세요. 밝기만 바뀌면 `UiLightGridView`를 조절할 수 있습니다. 기존 격자 형식은 여러 빛의 기여분을 색 하나와 일정하게 유지할 빛의 비율 하나로 합칩니다. [문을 여닫는 검사](../tests/Duxel.Graphics.Tests/MeshLightGridTests.cs)에서 동작을 확인할 수 있습니다.

## 비용과 한계

칸 하나는 14바이트이며 주 메모리와 GPU에 각각 한 번씩 저장합니다. 기본 격자는 두 단계를 합쳐 8.3MB입니다. 바뀐 칸은 4 × 4 × 4개 묶음으로 보냅니다. 그래서 가까운 단계가 옆으로 한 칸 움직이면 172KB, 위나 아래로 한 칸 움직이면 516KB를 보냅니다. 제자리에서 뛸 때마다 보내지 않으려면 `slack`을 늘리세요. 계단처럼 계속 오를 때는 `slack`을 넘은 뒤부터 한 칸마다 보냅니다.

`Write`가 값을 저장하는 데 걸린 CPU 시간은 Intel Core Ultra 9 275HX에서 4 × 32 × 96칸짜리 얇은 상자가 0.14ms, 등불 주변의 29 × 29 × 29칸이 0.22ms, 가까운 단계 전체가 최대 6ms였습니다. 메모리는 새로 할당하지 않습니다.

격자를 쓸 때 프레임마다 더 드는 GPU 시간입니다. 블록으로 만든 마을을 1920×1080 화면 가득 4배 MSAA로 그려 측정했습니다.

| | GeForce RTX 5070 Ti Laptop | Intel 내장 그래픽 |
| --- | --- | --- |
| Windows의 Vulkan | 0.04~0.08ms | 0.2~0.35ms |
| Chrome의 WebGPU | 0.03~0.06ms | 0.4~0.8ms |

이 시간은 등불의 수가 아니라 조명을 받는 픽셀 수에 따라 달라집니다. [3D 해상도](rendering.ko.md#3d-장면의-해상도만-조절하기)를 낮추면 함께 줄어듭니다. 새 칸을 보내는 프레임은 GeForce에서 최대 0.05ms 더 걸렸고, Intel에서는 차이가 없었습니다. 내장 그래픽은 할 일이 적으면 클록을 낮추므로 같은 작업도 더 오래 걸립니다. 격자를 켠 프레임과 끈 프레임을 번갈아 재며 비교하세요.

- 빛은 칸의 크기만큼만 자세합니다. 등불 주위가 은은하게 밝아지는 모습은 나타내지만 의자의 그림자는 만들지 않습니다. 그림자는 [햇빛의 그림자 맵](game.ko.md#메시-그리기와-화면-캡처)으로 그리고, 매 프레임 움직이는 등불 하나에는 `PointLight`를 쓰세요.
- 장면 안의 인물도 다른 메시처럼 격자를 읽습니다. 인물이 격자에 그림자를 드리우지는 않습니다.
- 레이어마다 격자를 하나씩 씁니다. 여러 레이어가 같은 격자를 서로 다른 설정으로 함께 쓸 수 있습니다. 단, `UiMeshBatch` 하나를 한 프레임의 여러 레이어에 그릴 때는 설정이 모두 같아야 합니다.
- `UiOffscreenSurface.LightGrid`를 쓰면 [창을 열지 않고](offscreen.ko.md) CPU로 같은 빛을 그립니다. 직접 만든 프래그먼트 셰이더에서는 `Color`에 이미 반영되어 있습니다.

# 브라우저에서 Duxel 실행하기

[English](browser.md) · [갤러리 둘러보기](gallery-navigation.ko.md)

[웹 갤러리 프로젝트](../samples/Duxel.Gallery.Browser/Duxel.Gallery.Browser.csproj)는 데스크톱과 같은 C# `ObserverScreen`, 위젯, YAML 뷰와 즉시 모드 화면을 사용합니다. [브라우저 호스트](../src/Duxel.Browser.App/BrowserApp.cs)는 .NET 11 앱을 네이티브 WebAssembly로 컴파일해 실행합니다. WebGPU로 도형과 3D 메시를 그리고 그림자와 후처리, 입자 시뮬레이션을 처리합니다. 글자와 벡터 그림에는 브라우저 글꼴과 Canvas 2D를 씁니다.

[Duxel 홈페이지](https://duxel.slogs.dev/?lang=ko)에서 풍차의 시간대와 풍속을 바꾸거나 [웹 갤러리](https://duxel.slogs.dev/gallery/?lang=ko)를 열어 보세요. 홈페이지의 풍차도 갤러리와 같은 C# `WindmillScene`을 실행합니다.

## 렌더러 선택

- HTTPS나 로컬호스트에서 WebGPU 어댑터와 장치를 요청합니다. 초기화가 끝나면 WGSL로 UI와 3D를 그리고 컴퓨트 셰이더로 입자를 갱신합니다.
- WebGPU가 없거나 장치 또는 캔버스를 초기화할 수 없으면 WebGL 2로 전환합니다. [WebGL 2로 열기](https://duxel.slogs.dev/gallery/?lang=ko&renderer=webgl2)를 눌러 호환 경로를 직접 확인할 수 있습니다. 실행 중 장치를 잃으면 페이지를 [자동으로 다시 엽니다](#오류에서-복구하기).
- 갤러리에서 개발자 도구의 `window.duxel.stats.renderer.backend` 또는 캔버스의 `data-renderer`를 확인하세요. 값은 `webgpu` 또는 `webgl2`입니다. WebGPU 초기화 오류는 `window.duxel.stats.renderer.fallbackReason`에 남습니다.

## 웹 갤러리 열기

**웹 빌드 미리 보기**는 Windows x64와 .NET SDK 11.0.101에서 검증했습니다. 이 SDK로 `dotnet workload install wasm-tools`를 실행해 Emscripten 6.0.2를 포함한 11.0.1 도구를 설치하세요. 빌드가 끝나면 다른 기기에서도 브라우저만으로 실행할 수 있습니다. 저장소 루트에서 [global.json](../global.json)에 맞는 SDK를 사용하세요.

```sh
dotnet publish samples/Duxel.Gallery.Browser -c Release -o artifacts/gallery-browser
```

웹판을 처음 빌드할 때는 Microsoft의 공개 개발 피드에 접속합니다. 앱은 `net11.0`을 대상으로 합니다. 웹 실행 파일을 만드는 단계에만 [CoreCLR NativeAOT 도구](../src/Duxel.Browser.Compiler/Toolchain.cs)와 브라우저 런타임 `12.0.0-alpha.1.26614.131`을 사용합니다. 두 패키지의 SHA-512를 확인하고 [호스트](../src/Duxel.Browser.Compiler/native/README.md)를 연결합니다. [브라우저 NativeAOT](https://github.com/dotnet/runtime/pull/139028)는 개발 중입니다. [컴파일러 문제](https://github.com/dotnet/runtime/issues/139318)를 피하기 위해 [빌드 중 만든 CoreLib 사본](../src/Duxel.Browser.Compiler/CoreLibWorkaround.cs)에서 파일 입출력 메서드 두 개만 최적화를 끕니다. 설치한 SDK와 캐시의 원본은 그대로 둡니다.

**`artifacts/gallery-browser/wwwroot/preview.html`을 더블클릭하세요.** 실행에 필요한 런타임과 화면, 스크립트, 글꼴을 모두 담았습니다. 이 파일 하나만 다른 폴더로 복사해도 인터넷 없이 열 수 있습니다. 브라우저가 `DecompressionStream`과 Blob 주소로 불러오는 모듈을 지원해야 합니다. 신뢰할 수 있는 출처에서 받은 파일만 여세요.

웹에 배포할 때는 **wwwroot** 폴더를 웹 서버에 올립니다. 서버에서 `index.html`을 열면 상대 경로로 각 모듈을 불러옵니다. Python 3로 내 컴퓨터에서 먼저 시험하려면 다음 명령을 실행하고 터미널을 열어 두세요.

```sh
python -m http.server 51879 --bind 127.0.0.1 --directory artifacts/gallery-browser/wwwroot
```

[풍차 언덕](http://127.0.0.1:51879/?lang=ko&page=Windmill%20Hill)에서 풍속과 시간대를 바꿔 보세요. [윈드포스트 3D](http://127.0.0.1:51879/?lang=ko&page=Windpost%203D)에서는 하늘을 끌어 시점을 옮긴 뒤 그림자와 후처리를 켜고 끌 수 있습니다. 서버를 종료하려면 터미널에서 Ctrl+C를 누릅니다.

- 주소의 `lang`에는 `ko`(기본값), `en`, `ja`, `zh-Hans`를 쓸 수 있습니다. 밝은 테마로 시작하려면 `theme=light`를 추가하세요.
- 소스에서 빌드한 웹 갤러리는 [Liquid Glass](liquid-glass.ko.md)를 지원합니다. [결제 예제](http://127.0.0.1:51879/?lang=ko&page=Liquid%20Glass%20%2F%20SweepPage)를 열어 파동이 퍼지는 모습을 확인하세요.
- 메뉴에서 한글이나 영문으로 검색하고 Enter를 누르면 첫 결과가 열립니다. 창이 좁으면 버튼으로 탐색 메뉴를 엽니다. 코드 보기에서 손가락을 밀면 내용이 움직이고, 단어를 길게 누르면 복사 메뉴가 열립니다.
- WebAssembly와 WebGPU 또는 WebGL 2, ES 모듈, `Intl.Segmenter`를 지원하는 브라우저가 필요합니다. WebGL 2로 입자 예제를 실행하려면 부동 소수점 렌더 타깃이 필요합니다.
- 탐색기에서 배포 폴더의 `index.html`을 열면 같은 폴더의 `preview.html`로 이동합니다. HTTP나 HTTPS로 서비스할 때는 `preview.html`을 생략해도 됩니다. 웹 서버가 `.wasm`은 `application/wasm`으로, `.js`는 `text/javascript`로 보내도록 설정하세요. `_framework/`, `duxel/`, `fonts/`를 포함해 폴더 구조를 유지합니다. 미리 압축한 파일을 보낼 때는 압축 형식에 맞는 응답 헤더도 보내야 합니다. 이를 지원하지 않는 서버에서는 원본 파일을 그대로 보내면 됩니다.
- `_framework/dotnet.native.wasm` 하나에 코드가 들어 있습니다. 빌드할 때 호출할 함수와 리소스를 지정하고 사용하지 않는 코드를 제거합니다. IL 인터프리터나 ReadyToRun 실행 경로는 없습니다. `_framework/duxel.assets`는 글꼴, 예제 등 공개 파일을 담습니다. `.br` 파일은 원본과 같은 URL에서 `Content-Encoding: br`로 전송하세요.

0.7.3에서는 마우스의 뒤로 가기와 앞으로 가기 버튼, 방문 기록 이동 단축키와 화면 확대·축소를 브라우저가 처리합니다. 주소창으로 이동할 때는 브라우저에서 지원하는 **Alt+D**나 **Ctrl+L** 등을 사용하세요. **F5**, **F6**, **F11**, **F12**와 **Ctrl+S**, **Ctrl+F** 같은 단축키도 브라우저가 쓰므로 앱의 단축키는 다른 키로 정하세요. 전체 목록은 [input.js](../src/Duxel.Browser.App/wwwroot/input.js)에 있습니다. 갤러리는 메뉴를 선택할 때마다 브라우저의 방문 기록을 추가하지 않습니다. 앞으로 갈 기록이 없으면 앞으로 가기 버튼을 눌러도 현재 페이지에 머뭅니다.

## C# 화면 연결하기

[브라우저 호스트 패키지](https://www.nuget.org/packages/Duxel.Browser.App/0.7.17)을 쓰면 NuGet이 [빌드 설정](../src/Duxel.Browser.App/buildTransitive/Duxel.Browser.App.targets)을 자동으로 가져옵니다. 프로젝트를 직접 참조한다면 [갤러리 예제](../samples/Duxel.Gallery.Browser/Duxel.Gallery.Browser.csproj)처럼 해당 파일을 명시적으로 가져오세요. `RuntimeIdentifier`나 `PublishReadyToRun`은 설정하지 않습니다.

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net11.0</TargetFramework>
    <OutputType>Exe</OutputType>
    <AllowUnsafeBlocks>true</AllowUnsafeBlocks>
    <ImplicitUsings>enable</ImplicitUsings>
    <UseAppHost>false</UseAppHost>
    <GenerateRuntimeConfigurationFiles>false</GenerateRuntimeConfigurationFiles>
    <DuxelBrowserNativeAot>true</DuxelBrowserNativeAot>
    <DuxelBrowserPreview>true</DuxelBrowserPreview>
  </PropertyGroup>
  <ItemGroup>
    <SupportedPlatform Include="browser" />
    <PackageReference Include="Duxel.Browser.App" Version="0.7.17" />
    <Content Include="wwwroot/index.html" CopyToPublishDirectory="PreserveNewest" />
  </ItemGroup>
</Project>
```

1. [Program.cs](../samples/Duxel.Gallery.Browser/Program.cs)처럼 시작할 때 `BrowserApp.Initialize()`를 호출합니다. 공개할 파일은 `EmbeddedResource`의 `LogicalName`을 `DuxelAssets/Assets/sky.png`처럼 지정하면 탭 안에서 `/Assets/sky.png`로 읽을 수 있습니다. `DuxelResources/`로 시작하는 단일 이름은 `BrowserApp.OpenResource(name)`으로 엽니다. 대소문자를 구분합니다.
2. `BrowserApp.Run(screen)`을 호출한 뒤 Main에서 반환합니다. 호스트는 입력을 순서대로 처리하고 예약된 시각에 화면을 그립니다. 그 사이에는 다음 이벤트를 기다립니다. 계속 움직이는 게임에는 `continuous: true`를 쓰거나 `animate` 콜백으로 갱신 여부를 정하세요. 오른쪽 버튼으로 시점을 돌리려면 활성화한 `UiRelativePointer`를 연결합니다. 포인터 잠금은 브라우저가 허용할 때 동작합니다.
3. `./duxel/duxel.js`에서 `start`를 가져와 캔버스와 로딩 표시 요소를 넘깁니다. 첫 화면을 그리면 캔버스에 `data-ready="true"`가 붙습니다. 브라우저 개발자 도구에서 `window.duxel.stats`로 프레임 수와 그리기 통계를 확인할 수 있습니다. 검증용 빌드에서만 로컬 검사 도구가 갤러리 화면을 조회하고 전환할 수 있습니다. [index.html](../samples/Duxel.Gallery.Browser/wwwroot/index.html)의 스타일시트 링크와 모듈 로딩 방식을 참고하세요.

게시하면 `duxel/start.js`가 만들어지고 `index.html`이 이 파일을 불러옵니다. 이 스크립트는 페이지가 열리자마자 프로그램과 앱 자료, 글꼴 데이터를 요청합니다. Chrome과 Edge에서는 호스트의 모듈도 하나씩 찾아가지 않고 한꺼번에 요청합니다. Safari는 모듈을 미리 요청하면 사이트의 옛 버전에서 가져오기 때문에, Safari와 Firefox는 모듈을 직접 찾아 받습니다. 스크립트는 `<link rel="stylesheet" href="./duxel/duxel.css">` 바로 앞에 들어가므로 이 줄은 그대로 두세요. 별도 파일이라서 `script-src 'self'`인 콘텐츠 보안 정책(CSP)에서도 실행됩니다. 0.7.1부터 0.7.3까지는 스크립트 대신 페이지에 링크를 넣습니다.

갤러리를 열면 **V-Sync**와 **이벤트 대기 모드**가 켜져 있습니다. 초당 몇 프레임까지 처리할 수 있는지 확인하려면 두 스위치를 모두 끄세요. 이때 브라우저 호스트는 `MessageChannel`로 다음 프레임을 하나씩 예약하고, WebGPU가 앞서 받은 명령을 처리하지 못하면 기다립니다. FPS는 호스트가 초당 몇 번 그리기 명령을 제출했는지 나타냅니다. 이 중 어떤 프레임을 화면에 표시할지는 브라우저가 결정합니다. 측정을 마치면 두 스위치를 다시 켜서 전력 소모를 줄이세요. 탭을 숨기면 그리기를 멈춥니다.

브라우저 콘솔에서 다음 코드를 실행하면 4초 동안 갤러리가 제출한 프레임 수와 브라우저가 [화면 갱신에 맞춰 콜백을 실행한 횟수](https://developer.mozilla.org/en-US/docs/Web/API/Window/requestAnimationFrame)를 초당 평균으로 비교할 수 있습니다. 갤러리 탭을 보이게 두고 같은 페이지, 창 크기, 배율에서 측정하세요. 이벤트 대기 모드는 끈 채로 V-Sync만 바꿔 보세요. 콜백 횟수만으로는 모니터에 실제로 표시된 프레임 수를 알 수 없습니다.

```js
{
    const stats = window.duxel.stats;
    const start = performance.now(), first = stats.frames;
    let callbacks = 0, handle;
    function observe() {
        callbacks++;
        handle = requestAnimationFrame(observe);
    }
    handle = requestAnimationFrame(observe);
    await new Promise(resolve => setTimeout(resolve, 4000));
    cancelAnimationFrame(handle);
    const seconds = (performance.now() - start) / 1000;
    console.table({
        renderer: stats.renderer.backend,
        submittedPerSecond: (stats.frames - first) / seconds,
        animationCallbacksPerSecond: callbacks / seconds
    });
}
```

두 렌더러 모두 2D 그리기 명령을 한 번에 여러 개씩 받습니다. WebGPU는 카메라가 움직여도 모양이 그대로인 레이어의 버퍼를 재사용합니다. 개발자 도구에서 `window.duxel.stats.renderer.streamHits`로 마지막 프레임에서 재사용한 버퍼 수를, `uploaded`로 도형과 텍스처 등을 전송한 바이트 수를 확인할 수 있습니다. 호스트는 .NET 런타임이 JavaScript 호출마다 측정 기록을 남기는 기능을 끕니다. 앱에서는 브라우저의 Performance API를 계속 사용할 수 있습니다.

3D 메시를 그린 뒤 브라우저 콘솔에서 `window.duxel.stats.renderer.geometry`를 읽으면 그 시점의 버퍼 사용량을 확인할 수 있습니다. 페이지 하나에 정점 버퍼와 인덱스 버퍼가 한 쌍씩 있습니다. 렌더러가 요청한 두 버퍼의 크기를 합산하며, 인스턴스와 텍스처, 드라이버가 추가로 쓰는 메모리는 제외합니다.

```js
const mesh = window.duxel.stats.renderer.geometry;
console.table(mesh.pages);
console.log(mesh.usedBytes, mesh.reservedBytes, mesh.uploadedBytes, mesh.reuploadedBytes);
```

- `reservedBytes`는 현재 확보한 용량입니다. `usedBytes`는 그중 메시가 차지한 용량으로, 다시 그리려고 잠시 보관한 메시도 포함합니다. 페이지가 비면 버퍼 두 개를 모두 해제합니다.
- 0.7.17에서는 각 페이지의 `stride`로 정점 하나가 차지하는 바이트 수를 확인할 수 있습니다. `UiMeshGeometry.RequiredJoints`가 0이면 WebGL 2와 WebGPU는 위치, 법선, UV 좌표와 색상을 정점당 36바이트에 저장합니다. 정점 하나라도 관절을 쓰면 그 메시의 모든 정점에 기존 56바이트를 유지합니다. 인덱스는 두 경우 모두 하나에 4바이트입니다.
- `uploadedBytes`는 지금까지 전송한 정점과 인덱스의 바이트 수입니다. 그중 GPU 메모리를 비우거나 오류를 복구한 뒤 같은 메시를 다시 전송한 양이 `reuploadedBytes`입니다. 새 `UiMeshGeometry`로 교체하면 처음 전송한 것으로 집계합니다.
- 렌더러의 누적 전송량에는 이미 해제한 페이지에 보낸 데이터도 포함합니다. `pages`의 각 행에는 현재 사용 중인 페이지의 번호(`id`), 공유 여부(`shared`), 메시 수(`models`)와 바이트 단위 통계가 나옵니다. 카메라를 돌리거나 조명을 바꾸기 전후의 값을 비교하면 그동안 얼마나 전송했는지 알 수 있습니다.

0.7.17에서는 `window.duxel.stats.renderer`의 `textureUsage`와 `lightGridUsage`도 확인할 수 있습니다. `count`는 사용 중인 자원 수, `usedBytes`는 그 데이터의 크기, `uploadedBytes`는 지금까지 전송한 양입니다. `pendingReleaseBytes`는 렌더러가 해제할 때까지 보관하는 용량입니다. 예를 들어 WebGPU가 이전 텍스처를 교체한 뒤 제출을 마칠 때까지 보관합니다. 두 거리에서 같은 격자를 참조해도 한 번만 셉니다. 드라이버 내부의 메모리는 집계하지 않습니다.

글자 배치와 윤곽선, SVG 필터와 가장자리 표현은 운영체제용 렌더러와 다를 수 있습니다. 사용자 지정 브러시는 `UiShaderBrushProgram.WebGpuShaderBody`에 WGSL을, `WebGlShaderBody`에 GLSL ES를 지정하세요. 데스크톱 전용 네이티브 API를 호출하거나 PC의 임의 경로에서 파일을 읽을 수는 없습니다.

시계나 달력에 현지 시각을 표시하려면 `BrowserApp.Initialize()`를 호출한 뒤 `Duxel.Core`의 `UiLocalTime.Now`나 `UiLocalTime.Today`를 사용하세요. 예약한 시각은 `UiLocalTime.At(instant)`로 변환하세요. 브라우저에서 해당 시점의 UTC 시차를 가져오므로 서머타임이 바뀌어도 현지 시각으로 표시됩니다. WebAssembly 런타임에는 시간대 데이터베이스가 없어 `DateTime.Now`를 그대로 쓰면 UTC로 표시될 수 있습니다.

## 필요할 때 텍스처 불러오기

Duxel 0.7.3의 두 웹 렌더러는 법선 맵과 표면 속성을 적용합니다. 기기가 지원하는 압축 텍스처도 그대로 쓸 수 있습니다. `ui.TextureFeatures`로 [GPU가 바로 읽을 수 있는 형식](texture-compression.ko.md#기기에-맞는-ktx-2-파일과-밉-레벨-고르기)을 고르세요. 필요할 때 내려받을 파일은 `wwwroot/resources/`에 넣고 `Materials.alpine-lake-astc.ktx2`처럼 경로를 뺀 파일 이름만 넘깁니다.

```csharp
if (!BrowserApp.RequestResource(name)) return;
using var stream = BrowserApp.OpenResource(name);
var level = UiBlockTexture.ReadKtx2(stream, ui.TextureFeatures, pixelWidth, pixelHeight, out var mip);
```

그리기 단계에서 텍스처가 필요할 때 호출합니다. `RequestResource`는 파일을 받는 동안 `false`를 반환하고, 받기가 끝나면 이벤트 대기 모드에서도 새 프레임을 요청합니다. 같은 이름으로 여러 번 호출해도 중복으로 내려받지 않습니다. 한 번 읽어서 GPU에 올린 텍스처는 재사용하고 장면을 떠날 때 해제하세요. 다운로드에 실패하면 다음 호출에서 `IOException`이 발생합니다. 파일이 없거나 손상됐을 때 보여 줄 이미지도 준비하세요.

웹 서버에서 실행하는 갤러리는 선택한 파일 전체를 내려받습니다. 오프라인 HTML에는 `DuxelPreviewAsset`으로 지정한 파일이 모두 들어 있어 서버가 필요 없습니다. [Gallery.Materials.targets](../samples/Duxel.Gallery/Gallery.Materials.targets)에서 두 설정을 확인하세요. `window.duxel.stats.renderer.blockBytes`는 현재 GPU에 올려 둔 압축 블록의 바이트 수입니다. RGBA8과 셰이더 매개변수, 드라이버가 더 쓰는 메모리는 제외합니다.

## 오류에서 복구하기

브라우저 호스트는 한 번 생긴 오류와 앱을 계속할 수 없는 오류를 구분합니다.

- **한 프레임만 실패했을 때:** `UiScreen.Render`에서 예외가 나거나 브라우저가 그래픽 명령을 거부하면 오류를 기록하고 다음 프레임에서 화면 전체를 다시 그립니다. 예외가 나기 전에 앱 코드가 바꾼 상태는 되돌리지 않습니다.
- **화면이 멈췄을 때:** 그래픽 장치를 잃거나 그리는 도중 실패했을 때, WebAssembly 실행이 중단됐을 때, 10초 안에 오류가 다섯 번 이어졌을 때는 짧은 안내를 보여 주고 페이지를 새로 고칩니다. 백그라운드 탭은 사용자가 돌아올 때까지 기다립니다. 페이지를 닫을 때처럼 화면을 정리하며, 메모리에만 있던 상태는 사라집니다.
- **새로 고침이 반복될 때:** 10분 안에 두 번 자동으로 새로 고친 뒤 또 멈추면 다시 시작 버튼을 표시합니다. WebGPU를 쓰던 페이지에는 WebGL 2로 여는 링크도 나옵니다. 첫 프레임에서 예외가 나거나 오프라인일 때, 세션 저장소를 쓸 수 없을 때는 바로 버튼을 표시합니다.

안내는 `start`에 넘긴 상태 표시 요소의 내용을 바꿔서 보여 줍니다. 페이지의 `lang`에 맞춰 한국어, 영어, 일본어, 중국어로 나옵니다. 두 상태의 모양은 `#status[data-state="reconnecting"]`과 `#status[data-state="stopped"]`로 지정하세요.

## 배포 파일 검증하기

[브라우저 검사](../scripts/Test-GalleryBrowser.cjs)에는 Node.js, `playwright-core`, 로컬에 설치한 Chrome이 필요합니다. 임시 폴더에 패키지를 설치하거나 Node.js가 패키지를 찾을 수 있도록 설정합니다. 실행할 때마다 새 결과 폴더를 지정하세요.

```sh
node scripts/Test-GalleryBrowser.cjs artifacts/gallery-browser/wwwroot artifacts/browser-check
```

위 명령은 배포본에서 검증용 함수가 빠졌는지 확인하고 오프라인 실행과 터치 메뉴 조작을 검사합니다. 모든 화면과 입력 동작을 검사하려면 다음과 같이 별도 폴더에 검증용 빌드를 만드세요. 이 폴더는 배포하지 마세요.

```sh
dotnet publish samples/Duxel.Gallery.Browser -c Release -p:DuxelGalleryVerification=true -o artifacts/gallery-verification
node scripts/Test-GalleryBrowser.cjs artifacts/gallery-verification/wwwroot artifacts/browser-interactions --verify
```

검증용 빌드에서 [데스크톱 갤러리](gallery-navigation.ko.md)와 같은 언어로 같은 페이지를 캡처해 비교하세요. `DUXEL_GALLERY_SHELL_THEME`과 `DUXEL_GALLERY_START_THEME`에 같은 테마 이름을 지정하면 상단 도구 모음과 공통 위젯에 그 테마가 적용됩니다.

```bash
node scripts/Test-GalleryBrowser.cjs artifacts/gallery-verification/wwwroot artifacts/browser-ko --capture-pages ko Widget.Switch "macOS / SearchBox"
```

기본값은 다크 모드입니다. 라이트 모드를 캡처하려면 `DUXEL_GALLERY_CAPTURE_SCHEME=light`를 지정하세요. 언어 코드 뒤에 페이지 이름을 생략하면 모든 페이지를 캡처합니다. 매번 새 폴더를 지정하세요. `pages.json`에서 화면별 파일 이름과 렌더러, 누락된 텍스처 수를 확인할 수 있습니다. `--verify`는 상단 스위치와 글자의 정렬, 검색창에 입력하거나 내용을 지울 때 포커스 테두리가 온전히 보이는지도 검사합니다.

검사 도구는 Wasm 파일 수와 네이티브 함수, 모바일 스크롤과 길게 누르기, 복사와 메뉴 이동을 확인합니다. 검사 도구가 하위 경로에서 갤러리를 열고 모든 화면의 브라우저 오류와 누락된 텍스처를 확인합니다. 한글 조합 입력, 버튼, 창 크기 변경, 여러 영역을 겹쳐 자르는 효과, 입자, 3D 그림자와 후처리도 검사합니다. 결과 폴더에는 화면 캡처와 페이지 전환 시간이 남습니다. 기본 검사는 브라우저의 그래픽 설정을 따르고 선택된 렌더러를 출력합니다. `DUXEL_RENDERER=webgpu`로 기본 WebGPU 선택을 검증하고 `DUXEL_RENDERER=webgl2`로 호환 경로를 검사하세요. Edge로 검사할 때는 `DUXEL_BROWSER=msedge`를 지정하세요. Playwright 버전에 맞는 브라우저를 설치하면 `firefox`와 `webkit`도 지정할 수 있습니다. 두 엔진에서는 한글 입력을 확인하고, Chrome과 Edge에서는 글자가 조합되는 중간 과정까지 확인합니다. Chromium 계열에서는 `DUXEL_WEBGL=software`를 설정하면 SwiftShader로 같은 검사를 실행합니다. 셰이더를 변경할 때는 GPU와 소프트웨어 렌더링을 모두 확인하세요.

[복구 검사](../scripts/Test-BrowserRecovery.cjs)는 게시한 갤러리에 프레임 예외, 그래픽 오류, 장치 손실을 일으켜 두 렌더러의 동작을 확인합니다. 배포용 빌드에도 쓸 수 있습니다.

```sh
node scripts/Test-BrowserRecovery.cjs artifacts/gallery-browser/wwwroot artifacts/browser-recovery
```

[시작 검사](../scripts/Test-BrowserStart.cjs)는 첫 방문에서 파일을 한 번씩만 요청하는지, 새 버전을 올린 뒤 새로 고치면 옛 파일이 섞이지 않는지 확인합니다. [메모리 검사](../tests/Duxel.Browser.Memory.Tests/Test-BrowserMemory.cjs)는 전용 앱을 실행해 WebGL 2와 WebGPU의 버퍼 사용 기록을 렌더러 통계와 대조합니다. 명령 끝에 `--deadline`을 붙이면 화면이 멈춘 뒤 예정한 시각에 버퍼를 해제하는지만 확인합니다. `--occupancy`를 붙이면 페이지마다 메시를 하나씩 남긴 경우와 세 장소를 반복해서 오간 경우도 검사합니다. 옵션 없이 실행하면 이 검사와 함께 메시 교체와 카메라 회전을 장시간 시험합니다.

```sh
node scripts/Test-BrowserStart.cjs artifacts/gallery-browser/wwwroot
dotnet publish tests/Duxel.Browser.Memory.Tests -c Release -o artifacts/browser-memory
node tests/Duxel.Browser.Memory.Tests/Test-BrowserMemory.cjs artifacts/browser-memory/wwwroot
```

페이지의 JavaScript 시험은 Node.js 21 이상만 있으면 실행할 수 있습니다. 가상 그래픽 장치로 두 렌더러가 어떤 버퍼를 재사용하는지, 3D 장면을 어떻게 그리고 오류에서 어떻게 복구하는지, 다음 프레임을 언제 시작하는지 확인합니다.

```sh
node --test "tests/Duxel.Browser.Tests/*.Tests.mjs"
```

### 렌더링 검사 한 번에 실행하기

Windows에서 PowerShell 7.4 이상과 Node.js 21 이상을 사용하고 위 안내에 따라 브라우저 테스트를 준비하세요. 다음 예제는 앞에서 게시한 메모리 테스트 앱과 Vulkan 지원 장치를 사용합니다. 저장소 루트에서 실행하고 결과를 저장할 빈 폴더를 지정하세요.

```powershell
dotnet build tests/Duxel.Graphics.Tests -c Release -p:DuxelBenchmarkFramework=net11.0-windows --artifacts-path ./artifacts/graphics
./scripts/Test-Rendering.ps1 -OutputDirectory ./artifacts/render-check -GraphicsBinary ./artifacts/graphics/bin/Duxel.Graphics.Tests/release/Duxel.Graphics.Tests.dll -BrowserRoot ./artifacts/browser-memory/wwwroot -RequireAll
```

[검사 스크립트](../scripts/Test-Rendering.ps1)는 자바스크립트 테스트 6묶음과 프레임 갱신 시점을 확인합니다. 16프레임마다 바뀌는 위젯과 3프레임마다 바뀌는 위젯을 함께 그려 MSAA 1배와 4배에서 각각 64프레임의 픽셀을 비교합니다. WebGL 2와 WebGPU에서는 메시 버퍼를 제때 해제하는지도 확인합니다.

결과는 `results.json`과 항목별 로그에 남습니다. `-OutputDirectory`만 지정하면 자바스크립트 테스트만 실행합니다. `-BrowserRoot`를 생략하면 실제 브라우저 검사를, `-SkipVulkan`을 지정하면 픽셀 검사를 건너뜁니다. 실패한 항목이 있으면 명령이 오류로 끝납니다. `-RequireAll`을 지정하면 건너뛴 항목이 있어도 오류로 끝납니다.

## 로딩 화면 확인하기

브라우저가 WebAssembly 파일을 받는 동안 [풍차 언덕 배경](../Website/windmill-poster.js)이 화면 크기에 맞춰 노을 풍경을 한 번 그립니다. C#이 첫 화면을 그리면 그 장면으로 전환합니다. `WindmillScene`의 첫 장면에서 배치나 색을 바꿀 때는 이 배경도 함께 고치세요. 자바스크립트를 끈 경우에 표시할 `Website/windmill.png`는 정지한 장면을 1180 × 332 크기로 캡처해 교체하세요.

[홈페이지 검사](../scripts/Test-GalleryWebsite.cjs)는 WebAssembly 다운로드를 잠시 멈춰 시계와 산등성이의 틈을 확인하고, 휴대폰 화면을 회전한 뒤 배경과 첫 실행 화면을 비교합니다. Chrome이나 Edge를 사용하고 검사할 때마다 새 결과 폴더를 지정하세요. 아래 주소는 확인할 사이트에 맞게 바꾸세요. 해당 사이트의 갤러리에 로컬 홈페이지 파일만 연결해 보려면 명령 끝에 `--local-landing`을 덧붙이세요.

```powershell
$env:DUXEL_RENDERER = "webgpu"
node scripts/Test-GalleryWebsite.cjs https://duxel.slogs.dev/ artifacts/website-gpu
$env:DUXEL_RENDERER = "webgl2"
node scripts/Test-GalleryWebsite.cjs https://duxel.slogs.dev/ artifacts/website-gl
```

## 홈페이지와 함께 배포하기

저장소 루트에서 PowerShell 7.4 이상으로 다음 명령을 실행하세요. [배포 스크립트](../scripts/Publish-GalleryWebsite.ps1)는 홈페이지를 루트에, 갤러리를 `/gallery/`에 복사합니다. 배포 스크립트가 검증용 빌드를 차단합니다. [Caddy 설정](../ops/Caddyfile)에 맞춰 시작 코드를 같은 도메인의 `/gallery/launch.js`로 분리하며, 오프라인 전용 파일은 제외합니다.

```powershell
./scripts/Publish-GalleryWebsite.ps1 -Gallery artifacts/gallery-browser/wwwroot -OutputDirectory artifacts/website
```

스크립트가 `resources/`의 파일을 갤러리의 KTX 2 원본과 대조합니다. 기기가 지원하는 형식을 필요할 때 받아올 수 있도록 출력 폴더 전체를 웹 서버에 올리세요. 아직 게시하지 않은 버전을 로컬에서 확인할 때는 `-Preview`를 붙이세요. 이때 홈페이지의 패키지 링크는 Windows와 Linux 공개 실행기가 사용하는 버전과 일치해야 합니다. 정식 배포 때는 이 옵션을 빼고 빌드 버전과 대조하세요.

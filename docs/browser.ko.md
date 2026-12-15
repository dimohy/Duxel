# 브라우저에서 Duxel 실행하기

[English](browser.md) · [갤러리 둘러보기](gallery-navigation.ko.md)

[웹 갤러리 프로젝트](../samples/Duxel.Gallery.Browser/Duxel.Gallery.Browser.csproj)는 데스크톱과 같은 C# `ObserverScreen`, 위젯, YAML 뷰와 즉시 모드 화면을 사용합니다. [브라우저 호스트](../src/Duxel.Browser.App/BrowserApp.cs)는 .NET 11 WebAssembly에서 실행됩니다. WebGPU로 도형과 3D 메시를 그리고 그림자와 후처리, 입자 시뮬레이션을 처리합니다. 글자와 벡터 그림에는 브라우저 글꼴과 Canvas 2D를 씁니다.

[Duxel 홈페이지](https://duxel.slogs.dev/?lang=ko)에서 풍차의 시간대와 풍속을 바꾸거나 [웹 갤러리](https://duxel.slogs.dev/gallery/?lang=ko)를 열어 보세요. 홈페이지의 풍차도 갤러리와 같은 C# `WindmillScene`을 실행합니다.

## 렌더러 선택

- HTTPS나 로컬호스트에서 WebGPU 어댑터와 장치를 요청합니다. 초기화가 끝나면 WGSL로 UI와 3D를 그리고 컴퓨트 셰이더로 입자를 갱신합니다.
- WebGPU가 없거나 장치 또는 캔버스를 초기화할 수 없으면 WebGL 2로 전환합니다. [WebGL 2로 열기](https://duxel.slogs.dev/gallery/?lang=ko&renderer=webgl2)를 눌러 호환 경로를 직접 확인할 수 있습니다. 실행 중 장치를 잃으면 WebGL 2로 다시 열 수 있는 링크를 표시합니다.
- 갤러리에서 개발자 도구의 `window.duxel.stats.renderer.backend` 또는 캔버스의 `data-renderer`를 확인하세요. 값은 `webgpu` 또는 `webgl2`입니다. WebGPU 초기화 오류는 `window.duxel.stats.renderer.fallbackReason`에 남습니다.

## 웹 갤러리 열기

저장소 루트에서 [global.json](../global.json)에 지정한 .NET SDK로 다음 명령을 실행합니다.

```sh
dotnet publish samples/Duxel.Gallery.Browser -c Release -o artifacts/gallery-browser
```

**`artifacts/gallery-browser/wwwroot/preview.html`을 더블클릭하세요.** 실행에 필요한 런타임과 화면, 스크립트, 글꼴을 모두 담았습니다. 이 파일 하나만 다른 폴더로 복사해도 인터넷 없이 열 수 있습니다. 브라우저가 `DecompressionStream`과 Blob 주소로 불러오는 모듈을 지원해야 합니다. 신뢰할 수 있는 출처에서 받은 파일만 여세요.

웹에 배포할 때는 **wwwroot** 폴더를 웹 서버에 올립니다. 서버에서 `index.html`을 열면 상대 경로로 각 모듈을 불러옵니다. Python 3로 내 컴퓨터에서 먼저 시험하려면 다음 명령을 실행하고 터미널을 열어 두세요.

```sh
python -m http.server 51879 --bind 127.0.0.1 --directory artifacts/gallery-browser/wwwroot
```

[풍차 언덕](http://127.0.0.1:51879/?lang=ko&page=Windmill%20Hill)에서 풍속과 시간대를 바꿔 보세요. [윈드포스트 3D](http://127.0.0.1:51879/?lang=ko&page=Windpost%203D)에서는 하늘을 끌어 시점을 옮긴 뒤 그림자와 후처리를 켜고 끌 수 있습니다. 서버를 종료하려면 터미널에서 Ctrl+C를 누릅니다.

- 주소의 `lang`에는 `ko`(기본값), `en`, `ja`, `zh-Hans`를 쓸 수 있습니다. 밝은 테마로 시작하려면 `theme=light`를 추가하세요.
- 메뉴에서 한글이나 영문으로 검색하고 Enter를 누르면 첫 결과가 열립니다. 창이 좁으면 버튼으로 탐색 메뉴를 엽니다.
- WebAssembly와 WebGPU 또는 WebGL 2, ES 모듈, `Intl.Segmenter`를 지원하는 브라우저가 필요합니다. WebGL 2로 입자 예제를 실행하려면 부동 소수점 렌더 타깃이 필요합니다.
- 탐색기에서 배포 폴더의 `index.html`을 열면 같은 폴더의 `preview.html`로 이동합니다. HTTP나 HTTPS로 서비스할 때는 `preview.html`을 생략해도 됩니다. 웹 서버가 `.wasm`은 `application/wasm`으로, `.js`는 `text/javascript`로 보내도록 설정하세요. `_framework/`, `duxel/`, `fonts/`를 포함해 폴더 구조를 유지합니다. 미리 압축한 파일을 보낼 때는 압축 형식에 맞는 응답 헤더도 보내야 합니다. 이를 지원하지 않는 서버에서는 원본 파일을 그대로 보내면 됩니다.

## C# 화면 연결하기

[Program.cs](../samples/Duxel.Gallery.Browser/Program.cs)와 [index.html](../samples/Duxel.Gallery.Browser/wwwroot/index.html)을 참고하세요. 예제는 [.NET WebAssembly SDK](https://learn.microsoft.com/en-us/aspnet/core/client-side/dotnet-interop/wasm-browser-app?view=aspnetcore-11.0)와 캔버스 하나를 사용합니다. 소스 프로젝트를 참조한다면 예제처럼 [웹 파일을 복사하는 빌드 설정](../src/Duxel.Browser.App/buildTransitive/Duxel.Browser.App.targets)을 직접 가져옵니다. 같은 버전으로 만든 로컬 `Duxel.Browser.App` 패키지를 참조하면 NuGet이 이 설정을 자동으로 가져옵니다.

1. 공개해도 되는 파일만 `DuxelAssets/Assets/sky.png` 같은 이름으로 어셈블리에 포함합니다. 화면을 만들기 전에 `await BrowserApp.MountAssetsAsync(Assembly.GetExecutingAssembly())`를 호출합니다. `AppContext.BaseDirectory`를 기준으로 파일을 읽을 수 있습니다. 경로는 대소문자를 구분하며 가상 파일은 현재 탭에서만 유효합니다.
2. `BrowserApp.Run(screen)`을 호출한 뒤 Main에서 반환합니다. 호스트는 입력을 순서대로 처리하고 예약된 시각에 화면을 그립니다. 그 사이에는 다음 이벤트를 기다립니다. 계속 움직이는 게임에는 `continuous: true`를 쓰거나 `animate` 콜백으로 갱신 여부를 정하세요. 오른쪽 버튼으로 시점을 돌리려면 활성화한 `UiRelativePointer`를 연결합니다. 포인터 잠금은 브라우저가 허용할 때 동작합니다.
3. `./duxel/duxel.js`에서 `start`를 가져와 캔버스와 로딩 표시 요소를 넘깁니다. 첫 화면을 그리면 캔버스에 `data-ready="true"`가 붙습니다. 브라우저 개발자 도구에서 `window.duxel.stats`로 프레임 수와 그리기 통계를 확인할 수 있습니다. 갤러리의 화면 목록은 `window.gallery.pages()`로 읽고, 원하는 화면은 `window.gallery.select(id)`로 엽니다.

프레임 통계는 그리기 명령을 제출한 간격을 측정합니다. 실제 표시 시점은 브라우저가 결정합니다. V-Sync를 끄면 타이머로 다음 프레임을 요청합니다. 탭이 숨겨지면 그리기를 멈추고, 화면을 그릴 때는 캔버스 전체를 갱신합니다. 글자 배치와 윤곽선, SVG 필터와 가장자리 표현은 운영체제용 렌더러와 다를 수 있습니다. 사용자 지정 브러시는 `UiShaderBrushProgram.WebGpuShaderBody`에 WGSL을, `WebGlShaderBody`에 GLSL ES를 지정하세요. 데스크톱 전용 네이티브 API를 호출하거나 PC의 임의 경로에서 파일을 읽을 수는 없습니다.

## 배포 파일 검증하기

[브라우저 검사](../scripts/Test-GalleryBrowser.cjs)에는 Node.js, `playwright-core`, 로컬에 설치한 Chrome이 필요합니다. 임시 폴더에 패키지를 설치하거나 Node.js가 패키지를 찾을 수 있도록 설정합니다. 실행할 때마다 새 결과 폴더를 지정하세요.

```sh
node scripts/Test-GalleryBrowser.cjs artifacts/gallery-browser/wwwroot artifacts/browser-check
```

검사 도구가 하위 경로에서 갤러리를 열고 모든 화면의 브라우저 오류와 누락된 텍스처를 확인합니다. 한글 조합 입력, 버튼, 창 크기 변경, 여러 영역을 겹쳐 자르는 효과, 입자, 3D 그림자와 후처리도 검사합니다. 결과 폴더에는 화면 캡처와 페이지 전환 시간이 남습니다. 기본 검사는 브라우저의 그래픽 설정을 따르고 선택된 렌더러를 출력합니다. `DUXEL_RENDERER=webgpu`로 기본 WebGPU 선택을 검증하고 `DUXEL_RENDERER=webgl2`로 호환 경로를 검사하세요. Edge로 검사할 때는 `DUXEL_BROWSER=msedge`를 지정하세요. Playwright 버전에 맞는 브라우저를 설치하면 `firefox`와 `webkit`도 지정할 수 있습니다. 두 엔진에서는 한글 입력을 확인하고, Chrome과 Edge에서는 글자가 조합되는 중간 과정까지 확인합니다. Chromium 계열에서는 `DUXEL_WEBGL=software`를 설정하면 SwiftShader로 같은 검사를 실행합니다. 셰이더를 변경할 때는 GPU와 소프트웨어 렌더링을 모두 확인하세요.

## 홈페이지와 함께 배포하기

저장소 루트에서 PowerShell 7.4 이상으로 다음 명령을 실행하세요. [배포 스크립트](../scripts/Publish-GalleryWebsite.ps1)는 홈페이지를 루트에, 갤러리를 `/gallery/`에 복사합니다. [Caddy 설정](../ops/Caddyfile)에 등록한 시작 스크립트 해시와 일치하는지 확인하고, 오프라인 전용 파일은 제외합니다.

```powershell
./scripts/Publish-GalleryWebsite.ps1 -Gallery artifacts/gallery-browser/wwwroot -OutputDirectory artifacts/website
```

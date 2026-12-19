# Linux와 WSLg에서 Duxel Gallery 실행하기

Linux 호스트는 X11과 Vulkan을 사용합니다. X11 데스크톱, Xwayland 세션 또는 WSLg를 갖춘 WSL 2에서 실행할 수 있습니다. 배포판 안에 [Linux용 .NET 11 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/11.0)를 설치하세요. WSL에서는 Linux용 `dotnet`으로 실행합니다. [Microsoft WSL GUI 설정](https://learn.microsoft.com/ko-kr/windows/wsl/tutorials/gui-apps)

## Ubuntu 24.04 준비

Fontconfig, 이미지·텍스트 라이브러리, Vulkan 로더와 Mesa 드라이버를 설치합니다. 이미 동작하는 GPU용 Vulkan 드라이버가 있다면 그대로 사용하세요.

~~~bash
sudo apt update
sudo apt install curl fontconfig fonts-noto-cjk libx11-6 libxcb1 libvulkan1 \
  mesa-vulkan-drivers vulkan-tools libfreetype6 libharfbuzz0b libcairo2 \
  libpango-1.0-0 libpangocairo-1.0-0 libpangoft2-1.0-0 libgdk-pixbuf-2.0-0
~~~

`dotnet --version`, `echo "$DISPLAY"`, `vulkaninfo --summary`로 SDK, X11 세션, Vulkan 장치를 확인합니다.

## 갤러리 실행하기

C# 실행 파일을 저장할 수 있는 폴더에서 [README의 Linux 명령](../README.ko.md#갤러리-실행하기)을 실행하세요.

C# 파일이 [Duxel.Gallery.Linux 0.5.11](https://www.nuget.org/packages/Duxel.Gallery.Linux/0.5.11)를 복원하고 Gallery를 엽니다. 글꼴은 Fontconfig로 찾습니다. Ubuntu 24.04 x64 WSLg에서 Mesa 소프트웨어 Vulkan과 Mesa Dozen으로 실행을 확인했습니다. GPU와 창 시스템에 따라 결과가 달라질 수 있습니다.

### 슬라이더 입력 확인하기

슬라이더 검사는 검증용 빌드에서만 실행할 수 있습니다. 저장소 루트에서 다음 명령을 실행하세요. 결과를 저장할 새 폴더 이름을 지정하고, 검사가 끝날 때까지 다른 창으로 전환하지 마세요.

```bash
bash scripts/with-linux-test-cache.sh dotnet run --project samples/Duxel.Gallery.Linux -c Release -f net11.0 -p:DuxelGalleryVerification=true -- --verify-pointer-performance ./slider-run
```

검사 프로그램은 자체 창에 X11 이벤트를 보내 슬라이더를 끕니다. 먼저 슬라이더 하나만 띄워 검사한 뒤, 갤러리에서 슬라이더가 보이도록 스크롤합니다. 화면 위쪽의 성능 수치를 실시간으로 갱신할 때와 고정했을 때 각각 입력을 확인합니다. `slider-run/result.json`의 `Completed`와 각 조건의 `Value` 변화를 확인하세요. 기록한 시간에는 검사 프로그램의 대기 시간과 화면 표시 요청을 확인하는 시간이 포함됩니다. 실제 마우스나 모니터의 지연 시간은 따로 측정해야 합니다.

## Linux 앱 만들기

[Duxel.Linux.App](https://www.nuget.org/packages/Duxel.Linux.App/0.5.11)을 Linux 호스트로 사용합니다. [C# 예제](getting-started-fba.ko.md)처럼 플랫폼마다 호스트를 선택하고 UI 코드를 공유할 수 있습니다. Linux는 시스템 창 테두리를 사용하며, 확장 타이틀바나 트레이 같은 Windows 전용 옵션은 Windows 호스트에서 지원합니다.

소스 빌드 0.4.616부터 XIM 입력기가 조합 중인 문자열을 앱에 보내면 Material 3와 Fluent 2 입력란에 그 문자열이 표시됩니다. 입력을 확정하면 바인딩된 값이 바뀝니다. 다른 입력란으로 포커스를 옮기면 이전 조합이 사라집니다. 조합을 자체 창에 표시하는 입력기도 확정 문자열은 XIM을 통해 전달합니다. 입력할 언어의 글자가 포함된 글꼴을 사용하세요. [Xlib 입력기 콜백](https://xorg.freedesktop.org/archive/current/doc/libX11/libX11/libX11.html#Preedit_Callbacks)

[파일 한 장으로 실행하는 예제](fba-run-samples.ko.md) · [English](linux-platform.md)

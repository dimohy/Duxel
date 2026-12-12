# 데스크톱 앱을 만들 때 Duxel, WPF, Avalonia 비교

[English](desktop-comparison.md) · [프로젝트 README](../README.ko.md)

## 프레임워크 선택

| | Duxel | WPF | Avalonia |
| --- | --- | --- | --- |
| 실행 환경 | Windows(Win32), Linux(X11 또는 XWayland). Vulkan이 필요합니다. | Windows | Windows, macOS, Linux, 모바일, WebAssembly. 지원 수준은 플랫폼마다 다릅니다. |
| 화면 작성 | C#이나 YAML로 Fluent 2와 Material 3 위젯을 사용합니다. C# 한 파일과 화면 한 파일로 앱을 시작할 수 있습니다. | XAML과 C#을 사용합니다. 컨트롤, 스타일, 템플릿, 데이터 바인딩과 Windows 개발 도구를 갖추고 있습니다. | XAML과 C#으로 여러 플랫폼의 화면을 만듭니다. 컴파일된 바인딩, 스타일, 템플릿을 지원합니다. |
| NativeAOT | 호환되는 앱을 게시할 수 있습니다. 소스 빌드에서는 내장 리소스를 줄이는 옵션을 켤 수 있습니다. | 표준 .NET WPF가 사용하는 기능 때문에 SDK에서 트리밍을 지원하지 않습니다. | 호환되는 앱을 게시할 수 있습니다. 컴파일된 바인딩과 트리밍을 지원하는 의존성이 필요합니다. |

Duxel은 Windows와 Linux에서 C#을 공유하는 작은 유틸리티나 도구, 직접 그리는 화면에 잘 맞습니다. 파일 기반 앱으로 실행 가능한 예제부터 시작할 수 있고, Vulkan을 쓰는 한 창에서 일반 위젯과 즉시 그리기를 함께 쓸 수 있습니다. Windows 전용 XAML 코드와 기존 컨트롤·개발 도구를 활용한다면 WPF가 잘 맞습니다. macOS나 모바일, 웹까지 같은 제품의 대상으로 삼거나 여러 플랫폼에서 XAML 방식을 유지하려면 Avalonia를 살펴보세요.

[Duxel YAML 가이드](dsl.ko.md) · [Duxel Linux 가이드](linux-platform.ko.md) · [WPF 개요](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/overview) · [Microsoft 트리밍 호환성 문서](https://learn.microsoft.com/en-us/dotnet/core/deploying/trimming/incompatibilities#wpf) · [Avalonia 지원 플랫폼](https://docs.avaloniaui.net/docs/supported-platforms) · [Avalonia 컴파일된 바인딩](https://docs.avaloniaui.net/docs/data-binding/compiled-bindings) · [Avalonia Native AOT](https://docs.avaloniaui.net/docs/deployment/native-aot)

## 이전 갤러리 시작 시간 실험

아래 수치는 당시 개발 빌드와 0.4.3을 비교한 결과입니다. 0.4.773의 시작 시간은 이 실험에서 측정하지 않았습니다.

당시 개발 빌드에서는 갤러리가 `DuxelFrameOptions.PrepareFirstFrameDuringStartup`을 켜서 Vulkan을 초기화하는 동안 첫 화면을 구성합니다. 앱에서도 그래픽 초기화가 끝나기 전에 화면 콜백을 실행할 수 있다면 이 옵션을 켤 수 있습니다. 화면 구성을 앞당길 때는 전체 글꼴 아틀라스를 사용하며, 투영 글리프에 GPU의 샘플 수 정보가 필요하면 장치가 준비될 때까지 기다립니다.

RTX 5070 Ti Laptop GPU를 탑재한 Windows x64 PC에서 프로세스 시작 후 Gallery 탐색 메뉴의 글자가 화면에 보이기까지 걸린 시간의 중앙값은 0.4.3의 1,001ms에서 738ms로 줄었습니다. P90은 1,019ms에서 780ms로 줄었습니다. .NET 11 Release 빌드를 각각 두 번 예열하고 순서를 바꿔 가며 15회씩 측정했습니다. 별도의 Vulkan API 추적에서는 첫 프레임을 표시하기 전 GPU 메모리 속성 조회가 109회에서 1회로 줄었습니다.

## 0.4.2의 Windows 시작 시간

Windows 호스트는 창과 UI를 준비하는 동안 Vulkan을 초기화합니다. 드라이버가 장치를 만드는 동안 파이프라인 캐시를 읽고, 스왑체인을 준비하면서 그래픽 파이프라인을 만듭니다. 기본 Win32 설정을 쓰는 창은 첫 프레임을 그린 뒤 표시할 때만 DWM 애니메이션을 생략하고, 이후에는 시스템 전환 효과를 복원합니다.

| 런타임을 포함한 배포 방식 | Duxel 0.4.2 P50 / P90 (ms) | Avalonia 소스 빌드 P50 / P90 (ms) |
| --- | ---: | ---: |
| NativeAOT | 257.166 / 284.306 | 278.054 / 313.828 |
| 관리 코드 | 428.458 / 452.455 | 640.154 / 683.043 |

2026년 12월 2일에 두 앱을 .NET SDK 11.0.100으로 빌드했습니다. Windows x64 Release 실행 파일을 Windows 11 Pro(빌드 26300) PC 한 대에서 실행했습니다. Avalonia는 [커밋 `7d52259`](https://github.com/AvaloniaUI/Avalonia/commit/7d522597d46cbb692e7615a364d0f3e3676d74ae)을 빌드했습니다. 측정 도구는 360 × 180 창에 그린 표식 주변을 GDI BitBlt 한 번으로 캡처했습니다. 두 번 예열한 뒤 배포 방식별로 15회 기록했으며, 시간 초과는 없었습니다. 운영체제 캐시가 예열된 상태의 결과입니다. [측정 원본](../benchmarks/desktop-startup/windows-x64-20261202.json)

같은 조건으로 재현하려면 [영문 가이드의 게시 명령](desktop-comparison.md#reproduce-the-measurement)에서 WPF를 제외하고 실행합니다. Duxel에는 `-p:DuxelProbeUseProject=true`를, Avalonia에는 위 커밋을 체크아웃한 경로를 `-p:AvaloniaSourceRoot=<절대경로>`로 전달합니다. 측정 도구에는 `--cases duxel-jit duxel-aot avalonia-jit avalonia-aot`를 전달합니다. 12월 1일 표는 GetPixel로 각 좌표를 따로 읽은 결과입니다. 두 표는 각각의 측정 조건에서 해석해야 합니다.

## Windows x64 시작 시간과 배포 크기

2026년 12월 1일에 Windows 11 Pro(빌드 26300), Intel Core Ultra 9 275HX, 240 Hz 화면에서 측정했습니다. 모두 .NET SDK 11.0.100으로 Release, `win-x64`, 자체 포함으로 게시했습니다. 1 MB는 1,000,000바이트입니다. [실행별 시간과 배포 크기 원본](../benchmarks/desktop-startup/windows-x64-20261201.json)

| 프레임워크와 게시 방식 | P50(ms) | P90(ms) | 실행 파일(MB) | 전체 배포(MB) | 파일 수 |
| --- | ---: | ---: | ---: | ---: | ---: |
| Duxel 0.4.1 · NativeAOT | 566.0 | 634.3 | 12.70 | **12.70** | 1 |
| Duxel 0.4.1 · 관리 코드 | 765.8 | 799.6 | 0.07 | 98.05 | 206 |
| WPF · .NET 11 관리 코드 | 406.2 | 416.4 | 0.07 | 152.29 | 408 |
| Avalonia 12.2.0 · NativeAOT | 306.2 | 316.1 | 10.83 | 29.67 | 4 |
| Avalonia 12.2.0 · 관리 코드 | 607.6 | 659.6 | 0.07 | 114.61 | 227 |

같은 Duxel 앱을 NativeAOT로 게시하면서 시작 시간의 중앙값은 **26.1%**, 배포 크기는 **87.0%** 줄었습니다. 이 실험에서는 Avalonia NativeAOT가 가장 빨리 시작했습니다. Avalonia의 실행 파일은 Duxel보다 작았고, 함께 배포하는 네이티브 라이브러리 세 개를 포함하면 29.67 MB였습니다. WPF는 표준 .NET 11 SDK에서 NativeAOT 게시 시 `NETSDK1168` 오류가 발생해 관리 코드로 게시했습니다. 이 수치는 Windows 한 대에서 작은 창 하나를 여는 실험의 결과입니다. 위젯이 많은 화면, 데이터 로딩, 콜드 스타트, 프레임 속도는 각각 따로 측정해야 합니다. [Microsoft NativeAOT 제한 사항](https://learn.microsoft.com/ko-kr/dotnet/core/deploying/native-aot/#limitations-of-native-aot-deployment)

[NativeAOT 가이드](native-aot.ko.md)에 있는 별도의 최소 Fluent 2 예제는 소스에서 용량 절약 옵션을 켰을 때 **Windows x64 4.85 MB**, **Linux x64 4.98 MB**였습니다. 이 예제는 내장 리소스를 줄이고 용량 최적화 옵션을 추가합니다. 위 표의 Duxel 두 행에는 공개 패키지와 같은 앱 코드를 사용했습니다.

## 직접 측정하기

[측정 소스](../benchmarks/desktop-startup)는 작은 C# 앱 세 개입니다. 각 앱은 360 × 180 크기로 지정한 창 하나에 초록색 사각형과 `Ready` 글자를 그립니다. 각 프레임워크는 자체 렌더링 방식과 기본 글꼴을 사용합니다. Avalonia 예제는 컨트롤 테마 패키지를 추가하지 않고 기본 그리기 컨트롤을 사용합니다.

화면이 보이는 Windows x64 환경에서 Python 3.10 이상, [global.json](../global.json)이 지정한 .NET 11 SDK, Duxel용 Vulkan 드라이버, NativeAOT용 Visual Studio C++ 데스크톱 개발 워크로드를 준비합니다. PowerShell 7로 저장소 루트에서 [영문 문서의 게시·실행 명령](desktop-comparison.md#reproduce-the-measurement)을 실행하세요. [Microsoft Native AOT 준비 사항](https://learn.microsoft.com/ko-kr/dotnet/core/deploying/native-aot/#prerequisites)

프로세스를 실행하기 직전부터 해당 창의 사각형이 화면에 보일 때까지 잽니다. 측정 도구는 키보드 포커스를 바꾸지 않고 테스트 창을 위로 올립니다. 두 차례 예열한 뒤 게시 구성별로 15번씩 측정합니다. 고정된 난수 시드로 각 라운드의 순서를 섞고 실행마다 창을 닫습니다. 화면 잠금을 해제하고 측정 창을 가리지 마세요. P50은 중앙값, P90은 오름차순으로 정렬했을 때 90% 지점의 값을 뜻합니다. 예열한 운영체제 캐시를 사용합니다. 15초 안에 표식이 보이지 않으면 시간 초과를 기록하고 해당 라운드 전체를 다시 실행합니다. 이번 실험에서 측정 도구가 Avalonia 관리 코드 창의 표식을 찾지 못한 두 라운드는 집계에서 뺐습니다. 배포 크기는 디버그 심볼 PDB를 제외한 파일 용량의 합이며, 실행 파일 크기는 별도로 표시했습니다.

## Vulkan 렌더링 실험

앱이 시작한 뒤 화면을 연속으로 갱신하는 작업을 측정했습니다. [다각형 테스트](../samples/fba/Duxel_perf_test_fba.cs)는 충돌을 GPU에서 병렬로 계산하면서 **움직이는 다각형 5,000개**와 조작 위젯을 한 창에 그립니다. 공개 Duxel Windows 호스트 **0.4.1**을 .NET SDK **11.0.100**에서 Release NativeAOT와 `OptimizationPreference=Speed`로 게시했습니다. Windows 11 x64, Intel Core Ultra 9 275HX, NVIDIA GeForce RTX 5070 Ti Laptop GPU에서 창을 띄웠습니다. 프레임버퍼는 **1920 × 1080**, 설정은 VSync 끔, Render 프로필, MSAA 1×입니다. 각 실행에서 1초 예열한 뒤 6초씩 기록했습니다.

| 실행 | 초당 UI 프레임 시작 횟수 평균 | 시작 간격 P95(ms) | 평균 GPU 시간(ms) |
| --- | ---: | ---: | ---: |
| 1 | 3,778 | 0.40 | 0.151 |
| 2 | 3,769 | 0.42 | 0.152 |
| 3 | 3,697 | 0.46 | 0.153 |

P95는 기록한 프레임 시작 간격의 95%가 이 값 이내였다는 뜻입니다. GPU 시간에는 시뮬레이션과 그리기가 들어가며, CPU와 GPU는 작업을 겹쳐 처리합니다. VSync를 끈 상태에서 Vulkan Immediate 모드를 사용했습니다. [두 번째 실행의 화면](images/duxel-polygon-render-benchmark.jpg)에 보이는 FPS는 짧은 구간을 계속 갱신한 값이고, 표는 실행별 6초 전체를 집계한 값입니다. 이 실험은 위젯과 함께 그리는 2D 애니메이션을 다룹니다. 모니터 주사율, 입력이 화면에 보이기까지 걸리는 시간, 게임 장면은 각각 별도로 측정해야 합니다. [실행별 측정값과 스크린샷 해시](../benchmarks/desktop-rendering/windows-x64-20261201.json) · [Khronos Vulkan 표시 모드 문서](https://docs.vulkan.org/refpages/latest/refpages/source/VkPresentModeKHR.html)

재현하려면 화면을 띄울 수 있는 Windows에서 [게시·실행 명령](desktop-comparison.md#vulkan-rendering-benchmark)을 실행하세요. 테스트 창을 가리지 않은 상태에서 측정합니다. 측정 도구는 기록한 프레임 간격으로 프레임 수와 백분위를 다시 계산해 확인합니다. [다각형 테스트 설계와 이전 측정](polygon-performance.ko.md)

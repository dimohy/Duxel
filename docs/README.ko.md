# Duxel 문서

[English](README.md) · [프로젝트 README](../README.ko.md)

[웹 갤러리](https://duxel.slogs.dev/gallery/?lang=ko)에서 바로 위젯을 써 보세요. 내 컴퓨터에서는 [macOS에서 Metal로 실행](macos.ko.md#갤러리-실행하기)하거나 [Windows와 Linux용 실행 명령](../README.ko.md#갤러리-실행하기)을 사용하세요. AI와 함께 작업할 때는 [문서 원문 목록](../llms.txt)과 [API별 소스 위치](duxel-agent-reference.ko.md)를 이용하세요.

| 작업 | 안내 내용 |
| --- | --- |
| [YAML로 화면 만들기](dsl.ko.md) | Quick Note부터 바인딩, C# 동작, 화면 재사용과 Hot Reload까지 |
| [C# 앱 만들기](getting-started-fba.ko.md) | 같은 화면을 Windows와 Linux에서 실행하는 방법 |
| [패키지 선택하기](widget-sets.ko.md) | 공통 위젯, 플랫폼별 기본 테마와 추가 패키지 |
| [macOS에서 실행하기](macos.ko.md) | AppKit, Core Text, Metal, 데스크톱 위젯과 갤러리 검증 |
| [브라우저에서 실행하기](browser.ko.md) | [웹 갤러리](https://duxel.slogs.dev/gallery/?lang=ko)와 HTML 실행, WebGPU와 WebGL 2 검증 |
| [기기에서 음성 인식하기](speech.ko.md) | Vulkan, WebGPU 또는 WebAssembly SIMD로 한국어와 영어를 인식하는 방법 |
| [갤러리 둘러보기](gallery-navigation.ko.md) | 즉시 모드 GUI 체험, 위젯 사용법 확인과 예제 코드 복사 |
| [갤러리에서 YAML 편집하기](dsl.ko.md#갤러리에서-yaml-편집하기) | 실시간 미리보기, 바인딩, 오류 복구와 NativeAOT |
| [코드 편집기와 서식 있는 라벨](widget-sets.ko.md#코드-편집기와-서식-있는-라벨) | 자동 완성, 인자 안내, 마크다운과 글자색 지정 |
| [렌더링 실험 비교하기](rendering.ko.md#렌더링-실험의-측정값-읽기) | 기준값을 정하고 측정값을 해석하는 방법 |
| [Material 3 동작 확인하기](material3-coverage.ko.md) | 공식 구성요소 152개의 스타일, 입력과 접근성 |
| [Liquid Glass 사용하기](liquid-glass.ko.md) | macOS 27 위젯 34개, 화면 모드와 유리 효과, C#과 YAML |
| [데스크톱 예제 실행하기](fba-run-samples.ko.md) | 계산기, 메모장, 가상 목록과 애니메이션 캔버스 |
| [Linux와 WSLg 준비하기](linux-platform.ko.md) | X11, Vulkan, 글꼴과 입력기 |
| [NativeAOT로 배포하기](native-aot.ko.md) | 게시 명령과 x64 실행 파일 크기 측정 결과 |
| [텍스처 압축과 TSNC 불러오기](texture-compression.ko.md) | KTX 2 밉 레벨 선택, BC와 ASTC, ETC2와 EAC, 재질 맵과 글꼴 아틀라스 |
| [장면 그리기](rendering.ko.md) | Vulkan 요구 사항, 카메라, 스프라이트와 Moonlake 예제 |
| [수면과 관절이 있는 메시 그리기](rendering.ko.md#수면과-관절이-있는-메시-그리기) | 파도 높이에 맞춰 반사와 항적을 표현하고 여러 자세를 한 번에 그리는 방법 |
| [빛 격자로 3D 세계 밝히기](light-grid.ko.md) | 메시를 다시 칠하지 않고 등불과 실내의 빛, 하늘빛을 비추는 방법 |
| [창을 열지 않고 화면 그리기](offscreen.ko.md) | 메시와 장면 전환 효과를 그려 색과 깊이 값을 얻고 PNG로 저장하는 방법 |
| [다른 앱에서 캐시 재사용하기](rendering.ko.md#다른-앱에서-캐시-재사용하기) | 글꼴과 Vulkan 캐시를 공유하거나 앱별로 분리하는 방법 |
| [게임과 에디터](game.ko.md) | Moonlake와 윈드포스트 체험, 게임 패키지 참조, 게임 스튜디오 실행 |
| [데스크톱 프레임워크 비교하기](desktop-comparison.ko.md) | 같은 조건에서 측정한 시작 시간, 배포 크기와 렌더링 속도 |
| [렌더링 실험 살펴보기](polygon-performance.ko.md) | 이전 실험의 작업량과 GPU 시뮬레이션 측정값 |
| [앱 업그레이드하기](version-history.ko.md) | 버전별 변경 사항과 Duxel.Dsl로 이전하는 방법 |

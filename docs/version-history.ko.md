# Duxel 버전 이력

## 0.5.2

- 모바일에서 탐색 메뉴를 열면 화면에 보이는 항목부터 그립니다. 데스크톱에서도 메뉴를 스크롤할 때 접근성 트리를 갱신하는 비용을 줄였습니다.
- CodeView와 CodeEdit에서 손가락을 떼면 스크롤이 서서히 멈춥니다. 다시 터치하면 바로 멈추고, 길게 누르면 단어를 선택합니다.
- 웹에서 선택 범위를 조절하는 동안 확대경에 글자가 보입니다. 손을 떼면 화면에 보이는 선택 영역 가까이에 복사와 전체 선택 메뉴가 열립니다.
- CodeView와 CodeEditor에서 여러 줄을 선택하면 빈 줄과 자동으로 줄이 바뀐 곳까지 선택 배경이 이어집니다. CodeEditor를 우클릭하면 선택 범위와 클립보드에 따라 잘라내기, 복사, 붙여넣기, 모두 선택을 쓸 수 있습니다.
- 일반 갤러리와 런타임 패키지에서 테스트 명령과 화면 조회 기능을 제외했습니다. [기능 검사](browser.ko.md)는 검증용 빌드에서 실행하세요.

## 0.5.1

- WebGPU에서 스크롤해도 Moonlake 풍경이 메뉴나 버튼을 덮지 않습니다. WebGPU와 WebGL 2 모두 풍차 언덕의 산등성이에 생기던 세로 줄무늬를 없앴습니다.
- CodeView와 CodeEditor에서 손가락으로 글자를 선택한 뒤 마우스를 움직이면 선택한 부분은 그대로 두고 터치 핸들과 편집 메뉴를 숨깁니다.
- [웹 렌더러](browser.ko.md)가 2D 그리기 명령을 모아서 전달합니다. WebGPU는 달라지지 않은 레이어의 버퍼를 재사용합니다. V-Sync를 끄면 매 프레임마다 타이머를 기다리던 시간을 줄일 수 있습니다.
- 웹에서 어두운 테마를 쓸 때 Fluent 도움말의 배경이 하얗게 나오던 문제를 고쳤습니다. 갤러리의 FPS에 마우스를 올리면 측정 방법이 나옵니다.
- .NET 11 갤러리는 Duxel 0.5.1과 Duxel.Game·Duxel.Scenes 0.5.0을 함께 사용합니다.

## 0.5.0

- [웹 갤러리](https://duxel.slogs.dev/gallery/?lang=ko)는 C# 코드를 CoreCLR NativeAOT로 미리 컴파일해 실행합니다. WebGPU를 우선 사용하고, 초기화에 실패하면 WebGL 2로 전환합니다.
- 휴대폰에서 코드를 손가락으로 밀어 읽고, 단어를 길게 눌러 복사할 수 있습니다. 좁은 화면에서는 메뉴를 열어 예제를 선택하세요.
- [브라우저 호스트](browser.ko.md)를 NuGet으로 설치할 수 있습니다. 공통 라이브러리와 데스크톱 호스트는 .NET 8~11을 지원하고 [Duxel.Game 0.5.0](game.ko.md)은 .NET 11을 사용합니다.
- Vulkan 렌더러에서 연속으로 메시를 그릴 때 같은 파이프라인과 텍스처를 다시 설정하는 작업을 줄였습니다.

## 0.4.790

- [웹 갤러리](https://duxel.slogs.dev/gallery/?lang=ko)에서 위젯, 즉시 모드 GUI와 3D 장면을 조작할 수 있습니다. WebGPU로 그리고 초기화에 실패하면 WebGL 2를 사용합니다.
- [브라우저에서 실행하기](browser.ko.md)에 오프라인 HTML과 서버 배포 방법을 정리했습니다. 데스크톱용 갤러리와 로컬 패키지도 [GitHub 릴리스](https://github.com/dimohy/Duxel/releases/tag/v0.4.790)에서 받으세요.

## 0.4.786

- 그리기 목록을 만드는 코드를 통합하고 도형이 없는 버퍼의 할당을 줄였습니다. 캐시가 가득 차면 남은 레이어는 순서를 유지한 채 바로 넘깁니다. [프레임 처리 시간과 메모리](rendering.ko.md#프레임-처리-시간과-메모리)에서 0.4.785와 0.4.786의 갤러리 실행 결과와 CPU 측정값을 비교할 수 있습니다.
- Vulkan 드라이버가 파이프라인 캐시를 읽으면 임시 버퍼를 바로 해제합니다. 접근성 트리는 변경 사항을 반영하거나 알림을 보낼 때 필요한 정보만 복사합니다.
- 그리기 채널을 합칠 때 사각형이 누락되거나 앞 사각형의 불투명도가 다음 사각형에 적용되는 문제를 수정했습니다. 콜백만 있는 채널도 유지합니다. [Windows x64 갤러리](https://github.com/dimohy/Duxel/releases/download/v0.4.786/Duxel.Gallery-0.4.786-win-x64-nativeaot.zip)와 [Linux 갤러리](../README.ko.md#linux--bash)는 계속 Duxel.Game과 Duxel.Scenes 0.4.783을 사용합니다.

## 0.4.785

- 직접 그리는 버튼에서 [`ButtonAt`과 `InkCenter`](widget-sets.ko.md#지정한-위치에-버튼-그리기)를 쓰면 지정한 영역에서 입력을 처리하고 실제 글자 모양을 기준으로 세로 가운데를 맞출 수 있습니다. 기존 `Center`는 이전처럼 줄 높이를 기준으로 정렬합니다.
- [게임 스튜디오](game.ko.md)의 도구 모음과 탭에 두 기능을 적용했습니다. [Windows x64 갤러리](https://github.com/dimohy/Duxel/releases/download/v0.4.785/Duxel.Gallery-0.4.785-win-x64-nativeaot.zip)와 Linux 갤러리는 계속 Duxel.Game과 Duxel.Scenes 0.4.783을 사용합니다.

## 0.4.784

- [Windows x64 갤러리](https://github.com/dimohy/Duxel/releases/download/v0.4.784/Duxel.Gallery-0.4.784-win-x64-nativeaot.zip)와 Linux 갤러리에서 진단 로그를 켜지 않아도 [프레임 통계](gallery-navigation.ko.md)가 표시됩니다. 윈드포스트 3D에서 그림자와 후처리만 집계하던 문제를 고쳐 일반 UI를 그린 횟수도 포함합니다.
- 두 갤러리 모두 Duxel.Game과 Duxel.Scenes 0.4.783을 그대로 사용합니다.

## 0.4.783

- [Windows x64 갤러리](https://github.com/dimohy/Duxel/releases/download/v0.4.783/Duxel.Gallery-0.4.783-win-x64-nativeaot.zip)와 Linux 갤러리에서 [윈드포스트 3D](game.ko.md)의 실시간 그림자, 점광원과 후처리를 따로 켜 보세요. 스프라이트 속도 비교 화면에서 GPU 인스턴싱을 선택할 수도 있습니다.
- `SubmitMesh`가 프레임별 버퍼를 재사용합니다. [2D 렌더링](rendering.ko.md)에서는 카메라 이동 중에도 정적 레이어를 재사용하고, GPU에서 스프라이트와 입자를 그릴 수 있습니다.
- [Duxel.GameStudio](https://github.com/dimohy/Duxel.Game/blob/main/docs/studio.ko.md)에 효과 편집, 성능 그래프와 새 아이콘을 추가했습니다.

## 0.4.782

- [Windows x64용 갤러리](https://github.com/dimohy/Duxel/releases/download/v0.4.782/Duxel.Gallery-0.4.782-win-x64-nativeaot.zip)를 내려받을 수 있습니다. Windows와 Linux 갤러리는 모두 [Duxel.Game](https://github.com/dimohy/Duxel.Game)과 Duxel.Scenes 패키지로 Moonlake 경기와 [윈드포스트 3D](game.ko.md)를 실행합니다.
- UI 레이어에서 깊이 검사를 하면서 같은 메시를 여러 위치에 그리거나 골격 애니메이션을 재생할 수 있습니다. 앱 화면을 캡처할 때는 `DuxelFrameCapture`를 사용하세요.
- 마우스로 메뉴를 가리키면 해당 항목이 강조되고, 키보드로 이동하면 포커스 테두리가 나타납니다.

## 0.4.780

- [Windows x64용 갤러리](https://github.com/dimohy/Duxel/releases/download/v0.4.780/Duxel.Gallery-0.4.780-win-x64-nativeaot.zip)의 압축을 풀고 `Duxel.Gallery.exe`를 실행하세요. NativeAOT와 트리밍을 적용해 .NET 설치 없이 실행할 수 있습니다. Vulkan을 지원하는 드라이버가 필요합니다.
- [위젯별 API 레퍼런스](gallery-navigation.ko.md)에서 호출 예제를 복사하거나 속성을 검색할 수 있습니다. 마우스 뒤로 가기와 앞으로 가기로 검색 결과와 YAML 초안을 다시 열 수 있습니다. 검색어를 지울 때 스크롤 영역을 다시 계산해 갤러리가 종료되던 문제를 고쳤습니다.
- [YAML 실습 27개](dsl.ko.md#갤러리에서-yaml-편집하기)에서 코드를 바꾸고 미리보기를 직접 조작할 수 있습니다. [CodeEditor](widget-sets.ko.md)는 C#과 YAML 구문을 강조하고 Ctrl+Space로 자동 완성 후보를 보여 줍니다. C# 호출을 입력하면 현재 인자를 안내합니다.
- Fluent 2에 색 선택기, 색상표, 정보 버튼, 단계별 안내 팝오버를 추가했습니다. 팝오버는 여유 공간에 맞춰 방향을 바꾸고 Windows에서는 창 밖까지 표시합니다. 마크다운 라벨과 인라인 코드에 색과 강조를 적용할 수 있습니다.
- 고객 문의함과 카페 주문 예제를 추가하고 프로젝트 보드, 문서 보관함, Moonlake의 2D·3D 보트 경기를 개선했습니다. [렌더링 실험](rendering.ko.md)에서는 설정에 따른 차이를 측정하고 예제 코드를 확인할 수 있습니다.

## 0.4.774

- Duxel 자체 코드를 [Apache License 2.0](../LICENSE)으로 배포합니다. [NOTICE](../NOTICE)에 저작권자 dimohy를 명시했습니다. 기존 배포본과 타사 구성 요소에는 각각 원래 라이선스가 적용됩니다.
- NuGet 패키지 8개에 `LICENSE`와 `NOTICE`를 포함했습니다. `Duxel.App`을 참조하는 앱을 빌드하거나 게시하면 두 파일이 `Duxel.LICENSE.txt`와 `Duxel.NOTICE.txt`로 복사됩니다.

## 0.4.773

- [Fluent 2 일반과 Compact](widget-sets.ko.md#fluent-2-밀도와-분할선)에서 도구 모음, 입력란, 목록과 창 여백을 함께 조정할 수 있습니다. 아이콘 버튼 사이의 간격도 설정할 수 있습니다.
- 갤러리의 **화면 구성과 입력 → 레이아웃 예제 → SplitView**에서 분할선을 드래그하거나 방향키로 옮겨 보세요. 두 번 클릭하면 처음 비율로 돌아갑니다. 직접 그리는 영역에는 `ui.Splitter`를 사용하세요.
- `ui.SystemColorScheme`으로 운영체제의 테마를 확인할 수 있습니다. 검색창에서 Esc 키를 누를 때 실행할 동작을 지정할 수 있습니다.
- `Duxel.Fluent2` 패키지에 아이콘 생성용 메타데이터를 넣었습니다. 앱에서 직접 지정한 아이콘 매핑이 있으면 해당 매핑을 우선합니다.

## 0.4.772

- AndroidX Compose Material 3 1.5.0의 [구성요소 152개](material3-coverage.ko.md)에서 스타일과 동작을 확인했습니다. 전체 화면형과 도킹형 검색창 네 종류 모두 Windows 터치 키보드의 돋보기 키로 검색어를 제출할 수 있습니다.
- 아이콘이 없는 기본 버튼은 아이콘 정보를 따로 저장하지 않아 메모리를 덜 사용합니다.
- 갤러리의 `DropdownMenuTrailingIcon` 예제에서 일반 모드와 정밀 포인터 모드의 아이콘 크기를 비교할 수 있습니다. 날짜 입력란에서는 잘못된 날짜의 형식을 중복해서 읽어 주던 문제를 고쳤습니다.
- 한 줄에 여러 언어가 섞이면 글의 방향에 맞춰 괄호와 숫자를 배치합니다. 오른쪽에서 왼쪽으로 쓰는 입력란에서 줄 끝에 공백이 있어도 커서가 올바른 위치에 놓입니다.
- 접근성 도구로 읽기 전용 드롭다운 항목을 선택하면 목록이 닫힙니다. 편집 가능한 드롭다운에서 검색어보다 긴 항목을 선택할 때 발생하던 예외도 고쳤습니다.
- Fluent 2와 Material 3가 [YAML 컴파일러](dsl.ko.md)를 함께 사용합니다. 기존 앱의 `Duxel.FluentDsl` 참조를 `Duxel.Dsl`로 바꾸고 사용할 위젯 패키지를 같은 버전으로 추가하세요. 기존 `.duxel` 화면은 그대로 사용할 수 있습니다.

## 0.4.349

- Fluent 2와 Material 3를 각각 선택형 NuGet 패키지로 제공합니다. 기존 Fluent 앱을 올릴 때는 `Duxel.Fluent2`를 추가하세요. YAML 컴파일러는 앱이 참조한 위젯 세트를 사용합니다.
- Windows와 Linux 갤러리에 Material 3 위젯, 필터 종합 화면과 C#·YAML 예제가 있습니다. 지원 목록에서 AndroidX Compose Material 3 1.5.0 대비 검증 상태를 확인할 수 있습니다.
- Windows 갤러리에서 RichTooltip 예제에 마우스를 올리거나 버튼을 누를 때 너비 계산 중 발생하던 예외를 수정했습니다.
- 탐색 드로어 시트에서 색, 모서리, 테두리와 창 여백을 설정할 수 있습니다. 접이식 드로어를 끌면 시트와 본문이 함께 움직입니다. 닫기 동작이 없는 스크림 아래에서는 기존 위젯을 조작할 수 있습니다.
- GitHub 태그, 갤러리 표시, NuGet 패키지 8개의 버전을 0.4.349로 맞췄습니다.

## 0.4.4

- Gallery는 Vulkan을 초기화하는 동안 첫 프레임을 준비합니다. 조건을 충족하는 Vulkan 1.4 장치에서는 코어 API로 시작 텍스처를 호스트에서 직접 복사합니다.
- 스왑체인의 변경 영역 기록을 재사용하고 그릴 내용이 없는 Vulkan 컬러 패스를 건너뜁니다. 반복되는 텍스트와 도형 처리도 줄였습니다. 카메라와 레이어를 드래그할 때는 포인터 이동을 모아 프레임에 반영합니다.
- 카메라 이동과 객체 선택, 레이어 합성, 렌더링 성능, 모션 곡선, 스프라이트, 파티클을 조작해 볼 수 있습니다. 예제 소스는 화면에서 선택한 언어로 표시합니다.
- Windows와 Linux 소스 실행기는 빌드 입력이 그대로이면 기존 빌드를 재사용합니다. Gallery와 런타임 패키지는 .NET 8·9·10·11을 지원합니다.
- Fluent DSL 미리 보기 `0.4.4-fluentdsl.1`은 Windows와 Linux 호스트 0.4.4 이상 0.5.0 미만을 사용합니다.

## 0.4.3

- Vulkan 로더와 사용 가능한 GPU가 함께 지원하는 가장 높은 API 버전을 최대 1.4까지 선택합니다. 1.3부터 코어 동적 렌더링을 쓰며, 1.4에서는 코어 `maintenance5`를 통해 기본 셰이더 코드를 파이프라인 생성 시 직접 전달할 수 있습니다.
- Vulkan 1.2에서는 동적 렌더링 확장을 사용할 수 있으면 쓰고, 그 외에는 코어 렌더 패스로 화면을 그립니다.
- Fluent DSL 미리 보기 `0.4.3-fluentdsl.1`은 Windows와 Linux 호스트 0.4.3 이상 0.5.0 미만을 사용합니다.

## 0.4.0

- Windows와 Linux에서 운영체제별 NuGet 패키지로 Duxel Gallery를 실행합니다. Fluent 2 컨트롤, 그래픽, 레이아웃, 문서 예제를 바로 써 볼 수 있습니다.
- `Fluent.Text`의 `Text` 값으로 글꼴 스타일을 선택합니다. Gallery에 이미지 형식과 맞춤 비교, SizedBox 전용 페이지, Align의 아홉 가지 위치 예제를 추가했습니다.
- Gallery CodeView에서 코드를 선택하고 오른쪽 버튼 메뉴를 열 수 있습니다. 선택 영역이 있으면 복사, 없으면 전체 선택을 표시합니다.
- `Duxel.App`, `Duxel.Windows.App`, `Duxel.Linux.App`은 .NET 8·9·10용 자산을 제공합니다. Gallery는 .NET 11을 사용합니다.

[현재 문서](README.ko.md) · [English](version-history.md)

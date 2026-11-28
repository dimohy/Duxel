# Duxel AI 에이전트 안내

## 웹에서 문서 읽기

[\`llms.txt\` 원문](https://raw.githubusercontent.com/dimohy/Duxel/main/llms.txt)을 열고 작업에 맞는 가이드 링크를 따라가세요. 색인에서 Markdown 문서와 예제 소스를 바로 열 수 있어, 웹을 읽을 수 있는 에이전트에는 색인 링크만 전달해도 됩니다.

예를 들어 에이전트에 색인 링크와 함께 이렇게 요청할 수 있습니다.

> 색인에 있는 Duxel Fluent 2 YAML 가이드와 Quick Note 예제를 읽어 주세요. 같은 버전의 API를 써서 상태와 연결된 입력 필드를 하나 추가하는 방법을 보여 주세요. 사용한 API의 문서나 소스 링크도 알려 주세요.

## 저장소에서 작업하기

[\`AGENTS.md\`](../AGENTS.md)에서 빌드와 테스트 방법을 확인하세요. 앱에서 참조하는 패키지 버전을 확인한 뒤 해당 버전의 소스나 예제에서 API 시그니처를 확인합니다. YAML 미리 보기는 [Quick Note 진입 파일](../samples/fba/fluent_dsl_quickstart/app.cs)과 [YAML 화면](../samples/fba/fluent_dsl_quickstart/QuickNote.duxel.yaml)에서 시작할 수 있습니다.

예를 들어 앱에서 0.4.0 호스트를 참조한다면 [v0.4.0 소스](https://github.com/dimohy/Duxel/tree/v0.4.0)를 확인하세요.

## API와 소스 위치

| 찾는 것 | 먼저 살펴볼 곳 |
| --- | --- |
| 실행할 예제와 패키지 선택 | [FBA 시작하기](getting-started-fba.ko.md), [Fluent 2 예제 실행 명령](fba-run-samples.ko.md) |
| 컨트롤과 레이아웃의 실제 사용 | [GalleryComponentExamples.cs](../samples/Duxel.Gallery/GalleryComponentExamples.cs), [Gallery navigation](../samples/Duxel.Gallery/GalleryNavigation.cs) |
| Fluent 글꼴 스타일 | [Fluent.Text.cs](../src/Duxel.Core/Fluent.Text.cs), 예 `Fluent.Text(Text.Title2, "Title")` |
| 상태, 위젯, 레이아웃 | [Duxel.Core](https://github.com/dimohy/Duxel/tree/main/src/Duxel.Core) |
| 앱 옵션과 프레임 루프 | [Duxel.App](https://github.com/dimohy/Duxel/tree/main/src/Duxel.App) |
| 운영체제별 창과 입력 | [Windows host](https://github.com/dimohy/Duxel/tree/main/src/Duxel.Windows.App), [Linux host](https://github.com/dimohy/Duxel/tree/main/src/Duxel.Linux.App) |
| Vulkan, SVG | [Duxel.Vulkan](https://github.com/dimohy/Duxel/tree/main/src/Duxel.Vulkan), [Duxel.Svg](https://github.com/dimohy/Duxel/tree/main/src/Duxel.Svg) |

`Dux`와 `Fluent`로 만든 위젯 트리를 공유하고 운영체제별 옵션은 호스트에서 설정합니다. 수정한 예제는 지원하려는 플랫폼에서 각각 실행해 확인하세요.

Windows의 앱 색 모드를 따르려면 `Design`과 `Theme`을 기본값으로 두세요. Linux 0.4.0의 [대표 FBA](fba-run-samples.ko.md)는 시작할 때 데스크톱 설정 포털을 읽어 Fluent 디자인을 선택합니다.

문서 색인은 [llms.txt 공개 제안](https://llmstxt.org/#format)을 따릅니다. 저장소 지침에는 [AGENTS.md 공개 형식](https://agents.md/)을 사용합니다.

[문서 색인](README.ko.md) · [English](duxel-agent-reference.md)

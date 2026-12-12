# NuGet 패키지로 C# 데스크톱 앱 만들기

[English](getting-started-fba.md)

먼저 .NET 11 SDK와 Vulkan 드라이버를 설치하세요. Linux에서는 [데스크톱과 글꼴 설정](linux-platform.ko.md)도 확인하세요. [저장소의 원본 예제](../samples/fba/duxel_hello.cs)는 로컬 프로젝트를 참조합니다. 아래 예제는 공개 패키지를 사용하고 운영체제별 시작 코드는 원본과 공유합니다.

## 파일 준비하기

1. 새 폴더에 `app.cs` 파일과 `Host` 하위 폴더를 만드세요.
2. [Windows.cs](../samples/fba/Host/Windows.cs)와 [Linux.cs](../samples/fba/Host/Linux.cs)를 `Host`에 복사하세요. SDK는 현재 운영체제에 맞는 파일만 포함합니다. `DesktopSampleHost`는 이 두 파일에 정의돼 있습니다.
3. 아래 코드를 `app.cs`에 저장하세요. 운영체제별 호스트를 설치하면 `Duxel.App`도 함께 설치됩니다. 텍스트 위젯은 [Fluent 2 패키지](widget-sets.ko.md)가 제공합니다.

~~~csharp
#!/usr/bin/env dotnet
#:property TargetFramework=net11.0
#:property DuxelHost=$([System.String]::Copy('$(OS)').Replace('Windows_NT','Windows').Replace('Unix','Linux'))
#:include Host/$(DuxelHost).cs
#:package Duxel.$(DuxelHost).App@0.4.774
#:package Duxel.Fluent2@0.4.774

using Duxel.App;
using Duxel.Core;
using Duxel.Samples;

var content = Dux.Padding(Fluent.Text(Text.Title2, "Hello, Duxel"), new UiEdgeInsets(24));
var options = DuxelApp.Options(Dux.App(content), title: "Duxel Hello", width: 360, height: 180)
    with { Debug = new() { LogStartupTimings = true } };
DesktopSampleHost.Run(options, args);
~~~

## 새 폴더에서 실행하기

**Windows · PowerShell**

~~~powershell
dotnet run --file app.cs
~~~

**Linux · Bash**

~~~bash
dotnet run --file app.cs -- "$(fc-match -f '%{file}' sans-serif)"
~~~

**Duxel Hello** 창에 **Hello, Duxel**이 표시됩니다. 문구를 바꾸고 다시 실행해 보세요. 컴파일러가 `DesktopSampleHost`를 찾지 못하면 폴더 이름과 파일명의 대소문자를 확인하세요. Linux에서 첫 번째 인수를 받지 못하면 `fc-match`가 실제 글꼴 파일의 경로를 반환하는지 확인하세요.

다음으로 [갤러리에서 컨트롤을 복사](gallery-navigation.ko.md)하거나 [YAML 화면을 추가](dsl.ko.md)해 보세요.

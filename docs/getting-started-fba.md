# A C# desktop app with NuGet packages

[한국어](getting-started-fba.ko.md)

Install the .NET 11 SDK and a Vulkan driver. For Linux, check the [desktop and font requirements](linux-platform.md). The [source example](../samples/fba/duxel_hello.cs) builds against local projects. This version uses the public packages and the same platform startup files.

## Prepare the files

1. Create a new directory containing `app.cs` and a subdirectory named `Host`.
2. Copy [Windows.cs](../samples/fba/Host/Windows.cs) and [Linux.cs](../samples/fba/Host/Linux.cs) into `Host`. The SDK includes only the file for the current OS. `DesktopSampleHost` is defined in those files.
3. Save the following as `app.cs`. The platform host brings in `Duxel.App`. The separate [Fluent 2 package](widget-sets.md) supplies the text widget.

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

## Run from the new directory

**Windows · PowerShell**

~~~powershell
dotnet run --file app.cs
~~~

**Linux · Bash**

~~~bash
dotnet run --file app.cs -- "$(fc-match -f '%{file}' sans-serif)"
~~~

The **Duxel Hello** window shows **Hello, Duxel**. Change that string and run again. If the compiler cannot find `DesktopSampleHost`, check the directory name and the case of each filename. If Linux rejects the first argument, check that `fc-match` returned an existing file.

Next, [copy a control from the Gallery](gallery-navigation.md) or [add a YAML view](dsl.md).

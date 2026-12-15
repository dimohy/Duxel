using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace Duxel.Browser.Compiler;

// These development packages belong only to the final web compilation.
// No application, server or desktop project references them.
internal sealed class Toolchain(string root, string packages, string work)
{
    private const string Runtime = "microsoft.netcore.app.runtime.nativeaot.browser-wasm";
    private const string Compiler = "runtime.win-x64.microsoft.dotnet.ilcompiler";
    internal const string Version = "12.0.0-alpha.1.26614.131";
    private const string Source = "https://pkgs.dev.azure.com/dnceng/public/_packaging/dotnet12/nuget/v3/index.json";

    internal string RuntimePack => Path.Combine(packages, Runtime, Version);
    internal string Native => Path.Combine(RuntimePack, "runtimes/browser-wasm/native");
    internal string Library => Path.Combine(RuntimePack, "runtimes/browser-wasm/lib/net12.0");
    internal string Ilc => Path.Combine(packages, Compiler, Version, "tools/ilc.exe");
    private string Emscripten => Pack("Sdk");
    internal string Clang => Path.Combine(Emscripten, "bin/clang++.exe");
    private string Emcc => Path.Combine(Emscripten, "emscripten/emcc.py");
    private string Python => Path.Combine(Pack("Python"), "python.exe");
    private string Cache => Path.Combine(Pack("Cache"), "emscripten/cache");
    internal string Sysroot => Path.Combine(Cache, "sysroot");
    private string Pack(string component) => Path.Combine(root, "packs",
        $"Microsoft.NET.Runtime.Emscripten.6.0.2.{component}.win-x64", "11.0.1", "tools");

    public void Prepare()
    {
        if (!OperatingSystem.IsWindows() || RuntimeInformation.ProcessArchitecture != Architecture.X64)
            throw new PlatformNotSupportedException("This preview of the Duxel NativeAOT web compiler needs a Windows x64 build host.");
        string node = Path.Combine(Pack("Node"), "bin/node.exe");
        if (!Directory.Exists(Sysroot) || !File.Exists(Python) || !File.Exists(Clang) || !File.Exists(Emcc) || !File.Exists(node))
            throw new FileNotFoundException($"Missing .NET 11.0.1 Emscripten tools under {root}. Run dotnet workload install wasm-tools with the .NET 11.0.101 SDK.");

        if (!File.Exists(Ilc) || !File.Exists(Path.Combine(Native, "System.Private.CoreLib.dll")))
        {
            string restore = Path.Combine(work, "RestoreNativeAot.csproj");
            File.WriteAllText(restore, $"""
                <Project Sdk="Microsoft.NET.Sdk">
                  <PropertyGroup>
                    <TargetFramework>net11.0</TargetFramework>
                    <EnableDefaultItems>false</EnableDefaultItems>
                    <DisableImplicitFrameworkReferences>true</DisableImplicitFrameworkReferences>
                    <NuGetAudit>false</NuGetAudit>
                  </PropertyGroup>
                  <ItemGroup>
                    <PackageDownload Include="{Runtime}" Version="[{Version}]" />
                    <PackageDownload Include="{Compiler}" Version="[{Version}]" />
                  </ItemGroup>
                </Project>
                """);
            Run(Path.Combine(root, "dotnet.exe"), "restore", restore, "--source", Source, "--packages", packages,
                "-p:ImportDirectoryBuildProps=false", "-p:ImportDirectoryBuildTargets=false",
                "-p:ImportDirectoryPackagesProps=false", "-p:RestoreAdditionalProjectSources=");
        }
        Verify(Runtime, "E6kdAd67ZyDCH4HbSUonRsNgpqX8eBU6XNLvYInDeCG4zAxmGUXNKRHe55t1iZySappM5dqATev7XKYXO9V3iA==");
        Verify(Compiler, "ZAw3IRAqyG+tJAxDEWyJ5VLrQQ3wvyO3Eq2Eb6oZGoS4C+uPngiYlPU9GFnyH1V785r49HSgi7O1hLt99UzBBw==");

        // Scoped to this compiler process and its child tools.
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("BINARYEN_CORES")))
            Environment.SetEnvironmentVariable("BINARYEN_CORES", Math.Min(Environment.ProcessorCount, 8).ToString(System.Globalization.CultureInfo.InvariantCulture));
        Environment.SetEnvironmentVariable("EM_CONFIG", Path.Combine(Emscripten, "emscripten/.emscripten"));
        Environment.SetEnvironmentVariable("EM_CACHE", Cache);
        Environment.SetEnvironmentVariable("DOTNET_EMSCRIPTEN_LLVM_ROOT", Path.Combine(Emscripten, "bin"));
        Environment.SetEnvironmentVariable("DOTNET_EMSCRIPTEN_BINARYEN_ROOT", Emscripten);
        Environment.SetEnvironmentVariable("DOTNET_EMSCRIPTEN_NODE_JS", node);
        Environment.SetEnvironmentVariable("EMSDK_PYTHON", Python);
        Environment.SetEnvironmentVariable("PYTHONDONTWRITEBYTECODE", "1");
        Environment.SetEnvironmentVariable("EMSDK", Emscripten);
        Environment.SetEnvironmentVariable("PATH", string.Join(Path.PathSeparator, Pack("Python"),
            Path.Combine(Emscripten, "bin"), Path.Combine(Emscripten, "emscripten"), Environment.GetEnvironmentVariable("PATH")));
    }

    private void Verify(string package, string digest)
    {
        using var stream = File.OpenRead(Path.Combine(packages, package, Version, $"{package}.{Version}.nupkg"));
        if (Convert.ToBase64String(SHA512.HashData(stream)) != digest)
            throw new InvalidDataException($"Unexpected contents of {package} {Version}.");
    }

    internal void Link(params string[] arguments) => Run(Python, [Emcc, .. arguments]);

    internal void Run(string program, params string[] arguments)
    {
        var start = new ProcessStartInfo(program) { WorkingDirectory = work, UseShellExecute = false, CreateNoWindow = true };
        foreach (string argument in arguments) start.ArgumentList.Add(argument);
        using var process = Process.Start(start) ?? throw new IOException($"Failed to start {program}.");
        process.WaitForExit();
        if (process.ExitCode != 0)
            throw new InvalidOperationException($"{Path.GetFileName(program)} exited with code {process.ExitCode}.");
    }
}

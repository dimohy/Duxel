namespace Duxel.Browser.Compiler;

internal sealed class NativeCompiler(Toolchain sdk, string work)
{
    private static readonly string[] Libraries =
    [
        "libSystem.Native.a",
        "libSystem.IO.Compression.Native.a",
        "libSystem.Native.Browser.a",
        "libSystem.Runtime.InteropServices.JavaScript.Native.a",
        "libbootstrapperdll.o",
        "libRuntime.WorkstationGC.a",
        "libeventpipe-disabled.a",
        "libstandalonegc-disabled.a",
        "libaotminipal.a",
        "libSystem.Globalization.Native.a",
        "libicui18n.a",
        "libicuuc.a",
        "libicudata.a",
        "libSystem.Native.TimeZoneData.Invariant.a",
        "libz.a",
        "libzstd.a"
    ];

    public void Compile(string application, string[] references)
    {
        string entry = Path.GetFileNameWithoutExtension(application);
        Console.WriteLine($"CoreCLR NativeAOT {Toolchain.Version}: {entry} -> browser-wasm");
        CoreLibWorkaround.Prepare(Path.Combine(sdk.Native, "System.Private.CoreLib.dll"),
            Path.Combine(work, "System.Private.CoreLib.dll"));

        // Resolve the app's .NET 11 references against the NativeAOT browser
        // runtime only. Root only the entry points that JS actually invokes.
        string[] options =
        [
            application,
            "-r:System.Private.CoreLib.dll",
            "-r:" + Path.Combine(sdk.Native, "System.Private.Reflection.Execution.dll"),
            "-r:" + Path.Combine(sdk.Native, "System.Private.StackTraceMetadata.dll"),
            "-r:" + Path.Combine(sdk.Native, "System.Private.TypeLoader.dll"),
            "-r:" + Path.Combine(sdk.Library, "*.dll"),
            .. references.Select(file => "-r:" + file),
            "--targetos:browser",
            "--targetarch:wasm",
            "--splitinit",
            "--generateunmanagedentrypoints:Duxel.Browser.App",
            $"--generateunmanagedentrypoints:{entry}",
            "--export-unmanaged-entrypoints",
            "--exportsfile:visible.exports",
            "--generateunmanagedentrypoints:System.Private.CoreLib,HIDDEN",
            "--generateunmanagedentrypoints:System.Runtime.InteropServices.JavaScript,HIDDEN",
            "-O",
            "--Os",
            "--scan",
            "--scanreflection",
            "--feature:System.StartupHookProvider.IsSupported=false",
            "--feature:System.Runtime.CompilerServices.RuntimeFeature.IsDynamicCodeCompiled=false",
            "--stacktracedata:none",
            "--feature:System.Diagnostics.StackTrace.IsSupported=false",
            "--methodbodyfolding:all",
            "--initassembly:System.Private.CoreLib",
            "--initassembly:System.Private.TypeLoader",
            "--initassembly:System.Private.Reflection.Execution",
            "--directpinvoke:System.Native",
            "--directpinvoke:System.Native.Browser",
            "--directpinvoke:System.Runtime.InteropServices.JavaScript.Native",
            "--directpinvoke:System.IO.Compression.Native",
            "--target-single-threaded",
            "--directpinvoke:System.Globalization.Native",
            "--feature:System.Globalization.Invariant=false",
            "--feature:System.Runtime.CompilerServices.RuntimeFeature.IsMultithreadingSupported=false",
            "--runtimeknob:System.Runtime.CompilerServices.RuntimeFeature.IsMultithreadingSupported=false",
            "--runtimeknob:System.TimeZoneInfo.Invariant=true",
            "--feature:System.Runtime.Loader.IsCollectible=false",
            "--feature:System.TimeZoneInfo.Invariant=true",
            "--feature:System.Diagnostics.Tracing.EventSource.IsSupported=false",
            "--feature:System.Text.Json.JsonSerializer.IsReflectionEnabledByDefault=false",
            "--feature:System.Resources.UseSystemResourceKeys=false",
            "--feature:System.Runtime.CompilerServices.RuntimeFeature.IsDynamicCodeSupported=false",
            "--feature:System.Diagnostics.Debugger.IsSupported=false",
            "--feature:System.Linq.Expressions.CanEmitObjectArrayDelegate=false",
            "--feature:System.ComponentModel.TypeDescriptor.IsComObjectDescriptorSupported=false",
            "--feature:System.Reflection.Metadata.MetadataUpdater.IsSupported=false",
            "--feature:System.Runtime.Serialization.EnableUnsafeBinaryFormatterSerialization=false",
            "--runtimeknob:RUNTIME_IDENTIFIER=browser-wasm",
            "--instruction-set:simd128",
            "--parallelism:4",
            "-o:app.o"
        ];
        File.WriteAllLines(Path.Combine(work, "ilc.rsp"), options);
        sdk.Run(sdk.Ilc, "@ilc.rsp");
    }

    public void Link(string output)
    {
        string host = Path.Combine(AppContext.BaseDirectory, "native");
        sdk.Run(sdk.Clang, "--target=wasm32-unknown-emscripten", "--sysroot=" + sdk.Sysroot, "-Os", "-c",
            Path.Combine(host, "browserhost.cpp"), "-o", "libbrowserhost.o");

        string[] exports = File.ReadLines(Path.Combine(work, "visible.exports"))
            .Select(line => line.Trim())
            .Where(name => name.StartsWith("duxel_", StringComparison.Ordinal) && name.EndsWith(';'))
            .Select(name => "_" + name[..^1]).Order(StringComparer.Ordinal).ToArray();
        if (!exports.Contains("_duxel_Host_Frame") || exports.Any(name => name.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '_')))
            throw new InvalidDataException("Missing or invalid Duxel native entry points.");

        // Let the host bind exactly the named exports retained by ILC. No
        // runtime assembly scanning and no duplicate list in the page.
        var symbols = exports.Select(symbol => symbol["_duxel_".Length..].Split('_', 2)).ToArray();
        if (symbols.Any(parts => parts.Length != 2 || parts[0].Length == 0 || parts[1].Length == 0))
            throw new InvalidDataException("Use duxel_Group_Method for browser exports.");
        var groups = symbols.GroupBy(parts => parts[0])
            .ToDictionary(group => group.Key, group => group.Select(parts => parts[1]).ToArray());
        File.AppendAllText(Path.Combine(output, "dotnet.js"),
            "\nexport const duxelExports = " + System.Text.Json.JsonSerializer.Serialize(groups) + ";\n");

        const string runtime = "BROWSER_HOST,FS,HEAP8,HEAP16,HEAPU8,HEAPU16,HEAP32,HEAPU32,HEAPF32,HEAPF64,HEAP64,HEAPU64,out,err,ccall,cwrap,setValue,getValue,UTF8ToString,UTF8ArrayToString,lengthBytesUTF8,stringToUTF8Array,safeSetTimeout,runtimeKeepalivePush,runtimeKeepalivePop,abort";
        const string functions = "_free,_htons,_malloc,_sbrk,_memalign,_posix_memalign,_memset,_ntohs,stackAlloc,stackRestore,stackSave";
        Console.WriteLine($"Linking {exports.Length} native Duxel exports with Emscripten.");
        sdk.Link(["app.o", "libbrowserhost.o",
            .. Libraries.Select(name => Path.Combine(sdk.Native, name)),
            "-o", Path.Combine(output, "dotnet.native.js"), "-lstdc++", "-O3", "-Wl,-s", "-Wl,--compress-relocations",
            "-fwasm-exceptions", "-sWASM_LEGACY_EXCEPTIONS=0", "-sEXPORT_ES6=1", "-sINITIAL_MEMORY=67108864",
            "-sMAXIMUM_MEMORY=2147483648", "-sALLOW_MEMORY_GROWTH=1", "-sGROWABLE_ARRAYBUFFERS=0",
            "-sSTACK_SIZE=8388608", "-sWASM_BIGINT=1", "-sMODULARIZE=1", "-sEXIT_RUNTIME=1",
            "-sALLOW_TABLE_GROWTH=1", "-sEXPORT_NAME=createDotnetRuntime", "-sENVIRONMENT=web,webview,worker,node,shell",
            "-sEXPORTED_RUNTIME_METHODS=" + runtime, "-sEXPORTED_FUNCTIONS=" + functions + "," + string.Join(',', exports),
            "--js-library", Path.Combine(host, "aot.js"), "--js-library", "pal.js", "--js-library", "utils.js",
            "--js-library", Path.Combine(sdk.Native, "libSystem.Runtime.InteropServices.JavaScript.Native.js"),
            "--js-library", "host.js", "--extern-post-js", Path.Combine(sdk.Native, "libSystem.Native.Browser.extpost.js"),
            // The optimizer otherwise merges every function with a single caller. The browser then compiles
            // functions of hundreds of kilobytes, on the main thread when they first run.
            "-sBINARYEN_EXTRA_PASSES=--one-caller-inline-max-function-size=300",
            "-lexports.js", "-Wl,--error-limit=0", "-Wno-unused-command-line-argument"]);
    }
}

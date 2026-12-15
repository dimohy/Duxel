using System.Text.Json;

namespace Duxel.Browser.Compiler;

// The browserhost protocol from dotnet/runtime#139028 predates its inclusion
// in the pinned packages. Adapt local JS copies and reject unexpected inputs.
internal static class BrowserHost
{
    public static void Prepare(Toolchain sdk, string work, string output, string application)
    {
        Rewrite("libSystem.Native.Browser.js", Path.Combine(work, "pal.js"),
            ("$DOTNET__deps:[", """$DOTNET__deps:["$safeSetTimeout","$runtimeKeepalivePop","$wasmTable","""));
        Rewrite("libSystem.Native.Browser.Utils.js", Path.Combine(work, "utils.js"),
            ("[\"$libBrowserUtilsFn\"", "[\"exit\",\"malloc\",\"$runtimeKeepalivePop\",\"$lengthBytesUTF8\",\"$stringToUTF8Array\",\"$UTF8ArrayToString\",\"$UTF8Decoder\",\"$libBrowserUtilsFn\""));
        Rewrite("libBrowserHost.js", Path.Combine(work, "host.js"),
            ("&&0!==t.resources.coreAssembly.length", ""),
            ("r[e]=()=>\"dummy\"", "o.push(e),r[e]=()=>\"dummy\""));

        var config = new
        {
            mainAssemblyName = Path.GetFileName(application),
            resources = new
            {
                jsModuleNative = new[] { new { name = "dotnet.native.js" } },
                jsModuleRuntime = new[] { new { name = "dotnet.runtime.js" } },
                wasmNative = new[] { new { name = "dotnet.native.wasm" } },
                coreAssembly = Array.Empty<string>(),
                assembly = Array.Empty<string>(),
                icu = new[] { new { name = "icudt.dat", virtualPath = "icudt.dat" } }
            },
            debugLevel = 0,
            globalizationMode = "all",
            runtimeConfig = new
            {
                runtimeOptions = new
                {
                    configProperties = new Dictionary<string, bool>
                    {
                        ["System.Globalization.Invariant"] = false,
                        ["System.TimeZoneInfo.Invariant"] = true,
                        ["System.Text.Json.JsonSerializer.IsReflectionEnabledByDefault"] = false,
                        ["System.Runtime.CompilerServices.RuntimeFeature.IsMultithreadingSupported"] = false
                    }
                }
            }
        };
        Rewrite("dotnet.js", Path.Combine(output, "dotnet.js"),
            ("||0===R.resources.coreAssembly.length", ""), ("||!R.resources.coreAssembly.length", ""),
            ("/*! dotnetBootConfig */{}", JsonSerializer.Serialize(config)));
        // This pinned runtime enables a retained User Timing entry for every
        // JS import even at debugLevel 0. Disable only its interop tracing.
        // Keep application marks, measures and the global Performance API intact.
        Rewrite("dotnet.runtime.js", Path.Combine(output, "dotnet.runtime.js"),
            ("h.enablePerfMeasure=globalThis.performance&&\"function\"==typeof globalThis.performance.measure",
                "h.enablePerfMeasure=!1"));
        File.Copy(Path.Combine(sdk.Native, "icudt.dat"), Path.Combine(output, "icudt.dat"), true);

        void Rewrite(string source, string destination, params (string Before, string After)[] changes)
        {
            string content = File.ReadAllText(Path.Combine(sdk.Native, source));
            foreach (var (before, after) in changes)
            {
                int at = content.IndexOf(before, StringComparison.Ordinal);
                if (at < 0 || at != content.LastIndexOf(before, StringComparison.Ordinal))
                    throw new InvalidDataException($"Unsupported browser runtime layout in {source}.");
                content = content.Replace(before, after, StringComparison.Ordinal);
            }
            File.WriteAllText(destination, content);
        }
    }
}

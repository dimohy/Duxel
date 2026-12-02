using Duxel.App;
using Duxel.Core;

internal static class AppStartupRetryTests
{
    internal static void Run(string primaryFont, string secondaryFont, Action<DuxelAppOptions, DuxelAppSession> run,
        Action<nint>? verifyWindowClosed = null)
    {
        var session = new DuxelAppSession();
        var previousDiagnostics = UiFontAtlasBuilder.DiagnosticsLog;
        Action<string> originalDiagnostics = _ => { };
        UiFontAtlasBuilder.DiagnosticsLog = originalDiagnostics;
        var windows = 0;
        nint lastWindow = 0;
        var presented = false;
        string? renderingMode = null;
        string? apiVersion = null;
        string? shaderDelivery = null;
        var options = DuxelApp.Options(new ProbeScreen(), "Duxel startup retry fixture", 320, 240, vsync: false) with
        {
            Font = new()
            {
                PrimaryFontPath = primaryFont,
                SecondaryFontPath = secondaryFont,
                Typography = new(primaryFont, primaryFont, primaryFont, secondaryFont, secondaryFont, secondaryFont),
                FastStartup = false
            },
            Window = new()
            {
                Title = "Duxel startup retry fixture",
                Width = 320,
                Height = 240,
                VSync = false,
                WindowCreated = hwnd =>
                {
                    lastWindow = hwnd;
                    windows++;
                }
            },
            Frame = new() { UseEventDrivenPlatformLoop = true, PrepareFirstFrameDuringStartup = true }
        };
        try
        {
            foreach (var stage in new[] { "VulkanInit[Surface]", "VulkanInit[SwapchainCreateBegin]" })
            {
                var rendererError = new InvalidOperationException($"Injected startup failure at {stage}.");
                ExpectFailure(options with
                {
                    Debug = new()
                    {
                        LogStartupTimings = true,
                        Log = line =>
                        {
                            if (line.StartsWith(stage, StringComparison.Ordinal))
                                throw rendererError;
                        }
                    }
                }, rendererError);
            }

            var clipboardError = new InvalidOperationException("Injected clipboard factory failure.");
            ExpectFailure(options with
            {
                ClipboardFactory = _ => throw clipboardError,
                Debug = new() { LogStartupTimings = true, Log = _ => { } }
            }, clipboardError);

            var shutdownError = new InvalidOperationException("Injected shutdown diagnostics failure.");
            ExpectFailure(options with
            {
                Debug = new()
                {
                    LogStartupTimings = true,
                    Log = line =>
                    {
                        CloseAfterFirstFrame(line);
                        if (presented && line.StartsWith("ShutdownTiming[Begin]", StringComparison.Ordinal))
                            throw shutdownError;
                    }
                }
            }, shutdownError);
            if (!presented)
                throw new InvalidOperationException("The shutdown failure was not preceded by a Vulkan presentation.");

            presented = false;
            renderingMode = null;
            apiVersion = null;
            shaderDelivery = null;
            using var firstUiBuilt = new ManualResetEventSlim();
            var checkOverlap = OperatingSystem.IsWindows()
                && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DUXEL_VK_PROJECTED_GLYPHS"));
            run(options with
            {
                Screen = new ProbeScreen(firstUiBuilt.Set),
                Debug = new()
                {
                    LogStartupTimings = true,
                    Log = line =>
                    {
                        if (checkOverlap && line.StartsWith("VulkanInit[Surface]", StringComparison.Ordinal)
                            && !firstUiBuilt.Wait(TimeSpan.FromSeconds(10)))
                            throw new TimeoutException("The first UI did not build during background Vulkan initialization.");
                        CloseAfterFirstFrame(line);
                    }
                }
            }, session);
            verifyWindowClosed?.Invoke(lastWindow);
            if (!presented || windows != 5 || session.IsExitRequested
                || !ReferenceEquals(UiFontAtlasBuilder.DiagnosticsLog, originalDiagnostics))
                throw new InvalidOperationException("The same session did not present and close cleanly on retry.");

            AssertStartupValue("DUXEL_TEST_EXPECT_RENDERING_MODE", renderingMode);
            AssertStartupValue("DUXEL_TEST_EXPECT_VULKAN_API", apiVersion);
            AssertStartupValue("DUXEL_TEST_EXPECT_SHADER_DELIVERY", shaderDelivery);
            Console.WriteLine($"The same session presented a Vulkan frame ({apiVersion}, {renderingMode}, {shaderDelivery}) and closed after four injected failures.");
        }
        finally
        {
            UiFontAtlasBuilder.DiagnosticsLog = previousDiagnostics;
        }

        void ExpectFailure(DuxelAppOptions candidate, Exception expected)
        {
            try
            {
                run(candidate, session);
                throw new InvalidOperationException("The expected run failure was not triggered.");
            }
            catch (InvalidOperationException error) when (ReferenceEquals(error, expected))
            {
                verifyWindowClosed?.Invoke(lastWindow);
                if (!ReferenceEquals(UiFontAtlasBuilder.DiagnosticsLog, originalDiagnostics))
                    throw new InvalidOperationException("Startup left the session font diagnostics installed.", error);
                session.RequestFrame();
                session.Exit();
                Console.WriteLine(expected.Message + " The original exception and font diagnostics were preserved.");
            }
        }

        void CloseAfterFirstFrame(string line)
        {
            renderingMode = ReadStartupValue(line, "RenderingMode") ?? renderingMode;
            apiVersion = ReadStartupValue(line, "ApiVersion") ?? apiVersion;
            shaderDelivery = ReadStartupValue(line, "ShaderDelivery") ?? shaderDelivery;
            if (line.StartsWith("RenderThreadException:", StringComparison.Ordinal))
                Console.Error.WriteLine(line);
            if (!line.StartsWith("StartupTiming[FirstFramePresented]", StringComparison.Ordinal))
                return;
            presented = true;
            session.Exit();
        }
    }

    private static void AssertStartupValue(string variable, string? actual)
    {
        var expected = Environment.GetEnvironmentVariable(variable);
        if (expected is not null && actual != expected)
            throw new InvalidOperationException($"Expected {variable}={expected}, observed {actual ?? "(unknown)"}.");
    }

    private static string? ReadStartupValue(string line, string name)
    {
        var prefix = $"VulkanInit[{name}] ";
        return line.StartsWith(prefix, StringComparison.Ordinal) ? line[prefix.Length..].Split(' ', 2)[0] : null;
    }

    private sealed class ProbeScreen(Action? afterRender = null) : UiScreen
    {
        public override void Render(UiImmediateContext ui)
        {
            ui.Text("Startup retry");
            afterRender?.Invoke();
        }
    }
}

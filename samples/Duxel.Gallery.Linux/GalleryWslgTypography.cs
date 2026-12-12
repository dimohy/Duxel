using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;

namespace Duxel.Gallery;

internal static class GalleryWslgTypography
{
    private const string WindowsPath = "/mnt/c/Windows";

    internal static bool IsActive =>
        Environment.GetEnvironmentVariable("WSL2_GUI_APPS_ENABLED") == "1" &&
        Environment.GetEnvironmentVariable("DISPLAY") is ":0" or ":0.0" &&
        File.Exists("/mnt/wslg/versions.txt");

    internal static (string[] Paths, string Semibold)? FindWindowsFonts()
    {
        var directory = Path.Combine(WindowsPath, "Fonts");
        string[] fonts = ["segoeui.ttf", "segoeuib.ttf", "malgun.ttf", "malgunbd.ttf", "consola.ttf"];
        var paths = Array.ConvertAll(fonts, name => Path.Combine(directory, name));
        var semibold = Path.Combine(directory, "seguisb.ttf");
        return paths.All(File.Exists) && File.Exists(semibold) ? (paths, semibold) : null;
    }

    internal static float? ReadTextScale()
    {
        var registry = Path.Combine(WindowsPath, "System32", "reg.exe");
        if (!File.Exists(registry))
            return null;

        var start = new ProcessStartInfo(registry)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        start.ArgumentList.Add("query");
        start.ArgumentList.Add(@"HKCU\Software\Microsoft\Accessibility");
        start.ArgumentList.Add("/v");
        start.ArgumentList.Add("TextScaleFactor");
        try
        {
            using var process = Process.Start(start);
            if (process is null)
                return null;
            var output = process.StandardOutput.ReadToEndAsync();
            _ = process.StandardError.ReadToEndAsync();
            if (!process.WaitForExit(1500))
            {
                try { process.Kill(); }
                catch (InvalidOperationException) when (process.HasExited) { }
                return null;
            }
            if (process.ExitCode != 0)
                return null;
            var tokens = output.GetAwaiter().GetResult().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            var marker = Array.IndexOf(tokens, "REG_DWORD");
            if (marker < 1 || marker + 1 >= tokens.Length || tokens[marker - 1] != "TextScaleFactor")
                return null;
            var value = tokens[marker + 1];
            return value.StartsWith("0x", StringComparison.OrdinalIgnoreCase) &&
                uint.TryParse(value.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var percent) &&
                percent is >= 100 and <= 500 ? percent / 100f : null;
        }
        catch (Win32Exception)
        {
            // Windows interop is optional in a WSL distribution.
            return null;
        }
    }
}

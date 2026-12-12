using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using Duxel.Core;

namespace Duxel.App;

/// <summary>Discovers desktop programs registered to process selected text.</summary>
public sealed class DuxelTextProcessingHandlers : IUiTextProcessingActionSource
{
    private const int MaximumManifestBytes = 64 * 1024;
    private readonly string[] _directories;

    /// <summary>Uses the platform's per-user and shared application data directories.</summary>
    public static IUiTextProcessingActionSource Default { get; } = new PlatformSource();

    /// <summary>Uses the supplied absolute directories in preference order.</summary>
    public DuxelTextProcessingHandlers(params string[] directories)
    {
        ArgumentNullException.ThrowIfNull(directories);
        _directories = new string[directories.Length];
        for (var i = 0; i < directories.Length; i++)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(directories[i]);
            if (!Path.IsPathFullyQualified(directories[i]))
                throw new ArgumentException("Handler directories must be absolute.", nameof(directories));
            _directories[i] = Path.GetFullPath(directories[i]);
        }
    }

    public IReadOnlyList<UiTextProcessingAction> GetActions() => Discover(_directories);

    private static UiTextProcessingAction[] Discover(IEnumerable<string> directories)
    {
        var actions = new List<UiTextProcessingAction>();
        var installed = new HashSet<string>(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
        foreach (var directory in directories)
            foreach (var path in GetManifests(directory))
            {
                var id = Path.GetFileNameWithoutExtension(path);
                if (!installed.Contains(id) && ReadRegistration(path) is { } registration)
                {
                    installed.Add(id);
                    actions.Add(new(registration.Manifest.Label!, request => Dispatch(registration, request)));
                }
            }
        return actions.ToArray();
    }

    private static string[] GetManifests(string directory)
    {
        if (!Directory.Exists(directory))
            return [];
        try
        {
            return Directory.GetFiles(directory, "*.json").Order(StringComparer.Ordinal).ToArray();
        }
        catch (IOException) { return []; }
        catch (UnauthorizedAccessException) { return []; }
    }

    private static Registration? ReadRegistration(string path)
    {
        try
        {
            var attributes = File.GetAttributes(path);
            if ((attributes & (FileAttributes.Directory | FileAttributes.ReparsePoint | FileAttributes.Device)) != 0)
                return null;
            using var file = File.OpenRead(path);
            var length = file.Length;
            if (length is <= 0 or > MaximumManifestBytes)
                return null;
            var content = new byte[(int)length];
            file.ReadExactly(content);
            if (file.ReadByte() != -1)
                return null;
            var json = content.AsSpan();
            if (json.StartsWith("\uFEFF"u8))
                json = json[3..];
            var manifest = JsonSerializer.Deserialize(json, DuxelTextProcessingJson.Default.DesktopTextProcessingManifest);
            if (manifest is not { Version: 1, Label: { } label, Executable: { } executable }
                || string.IsNullOrWhiteSpace(label) || label.Any(char.IsControl) || !IsExecutable(executable)
                || manifest.Arguments?.Any(argument => argument is null || argument.Contains('\0')) == true)
                return null;
            return new(path, content, manifest);
        }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
        catch (ArgumentException) { return null; }
        catch (JsonException) { return null; }
    }

    private static bool IsExecutable(string path)
    {
        if (!Path.IsPathFullyQualified(path) || !File.Exists(path))
            return false;
        if (OperatingSystem.IsWindows())
            return string.Equals(Path.GetExtension(path), ".exe", StringComparison.OrdinalIgnoreCase);
        const UnixFileMode execute = UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute;
        return OperatingSystem.IsLinux() && (File.GetUnixFileMode(path) & execute) != 0;
    }

    private static void Dispatch(Registration registration, UiTextProcessingRequest request)
    {
        _ = Task.Run(async () =>
        {
            try
            {
                // An open menu must not send text to a handler that was replaced or uninstalled.
                if (ReadRegistration(registration.Path) is not { } current
                    || !registration.Content.AsSpan().SequenceEqual(current.Content))
                    return;
                var start = new ProcessStartInfo(registration.Manifest.Executable!)
                {
                    UseShellExecute = false,
                    RedirectStandardInput = true,
                    CreateNoWindow = true,
                    WorkingDirectory = Path.GetDirectoryName(registration.Manifest.Executable!)!
                };
                foreach (var argument in registration.Manifest.Arguments ?? [])
                    start.ArgumentList.Add(argument);
                using var process = Process.Start(start) ?? throw new InvalidOperationException("Could not start the handler.");
                using var input = process.StandardInput.BaseStream;
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                await JsonSerializer.SerializeAsync(input, request, DuxelTextProcessingJson.Default.UiTextProcessingRequest,
                    timeout.Token).ConfigureAwait(false);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or Win32Exception
                or InvalidOperationException or OperationCanceledException)
            {
                Trace.TraceWarning("Could not deliver a Duxel text processing request ({0}).", error.GetType().Name);
            }
        });
    }

    private static IEnumerable<string> PlatformDirectories()
    {
        if (OperatingSystem.IsWindows())
        {
            foreach (var folder in new[] { Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolder.CommonApplicationData })
            {
                var root = Environment.GetFolderPath(folder, Environment.SpecialFolderOption.DoNotVerify);
                if (Path.IsPathFullyQualified(root))
                    yield return Path.Combine(root, "Duxel", "TextProcessing");
            }
        }
        else if (OperatingSystem.IsLinux())
        {
            var userData = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
            if (userData is null || !Path.IsPathFullyQualified(userData))
            {
                var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile, Environment.SpecialFolderOption.DoNotVerify);
                userData = Path.IsPathFullyQualified(home) ? Path.Combine(home, ".local", "share") : null;
            }
            if (userData is not null)
                yield return Path.Combine(userData, "duxel", "text-processing");
            var shared = Environment.GetEnvironmentVariable("XDG_DATA_DIRS");
            foreach (var root in (string.IsNullOrEmpty(shared) ? "/usr/local/share:/usr/share" : shared).Split(':'))
                if (Path.IsPathFullyQualified(root))
                    yield return Path.Combine(root, "duxel", "text-processing");
        }
    }

    private sealed class PlatformSource : IUiTextProcessingActionSource
    {
        public IReadOnlyList<UiTextProcessingAction> GetActions() => Discover(PlatformDirectories());
    }

    private sealed record Registration(string Path, byte[] Content, DesktopTextProcessingManifest Manifest);
}

internal sealed record DesktopTextProcessingManifest(int Version, string? Label, string? Executable, string[]? Arguments);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow)]
[JsonSerializable(typeof(DesktopTextProcessingManifest))]
[JsonSerializable(typeof(UiTextProcessingRequest))]
internal sealed partial class DuxelTextProcessingJson : JsonSerializerContext;

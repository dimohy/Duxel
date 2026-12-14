using System.Security;

namespace Duxel.Core;

/// <summary>Rebuildable resources shared by Duxel processes running as the same user.</summary>
internal static class DuxelRuntimeCache
{
    // An unset, nonexistent special folder can otherwise leave a relative "Duxel"
    // directory in the project being edited. Never fall back to the current directory.
    internal static string? GetDirectory()
    {
        var configured = Environment.GetEnvironmentVariable("DUXEL_CACHE_DIRECTORY");
        if (!string.IsNullOrWhiteSpace(configured))
            return Path.IsPathFullyQualified(configured) ? configured : null;

        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData,
            Environment.SpecialFolderOption.DoNotVerify);
        return Path.IsPathFullyQualified(local) ? Path.Combine(local, "Duxel") : null;
    }

    internal static bool IsUnavailable(Exception error) =>
        error is IOException or UnauthorizedAccessException or SecurityException;

    // Every reader sees either the previous entry or the complete replacement.
    // Temporary files live beside the target so a rename cannot span volumes.
    internal static bool TryWrite(string path, ReadOnlySpan<byte> data, string category,
        Action<string> log, bool flushToDisk = false, ReadOnlySpan<byte> tail = default)
    {
        if (!Path.IsPathFullyQualified(path) || Path.GetDirectoryName(path) is not { } directory)
            return false;

        string? pending = null;
        try
        {
            Directory.CreateDirectory(directory);
            var name = Path.Combine(directory, $"{Guid.NewGuid():N}.tmp");
            using (var stream = new FileStream(name, FileMode.CreateNew, FileAccess.Write,
                FileShare.None, bufferSize: 4096, FileOptions.SequentialScan))
            {
                pending = name;
                stream.Write(data);
                if (!tail.IsEmpty)
                    stream.Write(tail);
                if (flushToDisk)
                    stream.Flush(flushToDisk: true);
            }
            File.Move(name, path, overwrite: true);
            pending = null;
            return true;
        }
        catch (Exception error) when (IsUnavailable(error))
        {
            log($"{category}[PersistenceUnavailable] {error.Message}");
            return false;
        }
        finally
        {
            if (pending is not null)
            {
                try
                {
                    File.Delete(pending);
                }
                catch (Exception error) when (IsUnavailable(error))
                {
                    log($"{category}[TemporaryCleanupUnavailable] {error.Message}");
                }
            }
        }
    }
}

using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text;

namespace Duxel.Browser.Compiler;

// Only files explicitly marked for the browser (and Duxel's built-in data) go
// into the tab. Read the manifest without loading or executing the assemblies.
internal static class BrowserAssets
{
    private const string AssetPrefix = "DuxelAssets/";
    private const string ResourcePrefix = "DuxelResources/";

    public static void Write(string output, IEnumerable<string> files, IEnumerable<string> assemblies)
    {
        using var writer = new BinaryWriter(File.Create(output));
        writer.Write("DXA1"u8);
        var paths = new HashSet<string>(StringComparer.Ordinal);
        void Header(string path, int length)
        {
            if (path.Split('/').Any(segment => segment is "" or "." or "..") || path.Contains('\0') || !paths.Add(path))
                throw new InvalidDataException($"Invalid or duplicate browser asset '{path}'.");
            byte[] bytes = Encoding.UTF8.GetBytes(path);
            writer.Write(checked((ushort)bytes.Length));
            writer.Write(length);
            writer.Write(bytes);
        }

        foreach (string line in files.Order(StringComparer.Ordinal))
        {
            int separator = line.IndexOf('|');
            if (separator <= 0) throw new InvalidDataException("Invalid browser asset manifest.");
            string name = line[..separator].Replace('\\', '/');
            string path = Resolve("", name) ?? throw new InvalidDataException($"Unexpected resource '{name}'.");
            using var asset = File.OpenRead(line[(separator + 1)..]);
            Header(path, checked((int)asset.Length));
            asset.CopyTo(writer.BaseStream);
        }
        foreach (string file in assemblies)
        {
            using var pe = new PEReader(File.OpenRead(file));
            if (!pe.HasMetadata || pe.PEHeaders.CorHeader is not { ResourcesDirectory.Size: > 0 } header)
                continue;
            var metadata = pe.GetMetadataReader();
            var resources = pe.GetSectionData(header.ResourcesDirectory.RelativeVirtualAddress);
            foreach (var handle in metadata.ManifestResources)
            {
                var resource = metadata.GetManifestResource(handle);
                if (!resource.Implementation.IsNil) continue;
                string name = metadata.GetString(resource.Name).Replace('\\', '/');
                string? path = Resolve(Path.GetFileName(file), name);
                if (path == null) continue;
                int offset = checked((int)resource.Offset);
                var reader = resources.GetReader(offset, resources.Length - offset);
                int length = reader.ReadInt32();
                if (length < 0 || length > reader.RemainingBytes)
                    throw new InvalidDataException($"Invalid embedded asset length in {file}, resource {name}.");
                Header(path, length);
                writer.Write(reader.ReadBytes(length));
            }
        }
        Console.WriteLine($"Packaged {paths.Count} files ({writer.BaseStream.Length:N0} bytes).");
    }

    private static string? Resolve(string assembly, string name)
    {
        if (name.StartsWith(AssetPrefix, StringComparison.Ordinal))
            return name[AssetPrefix.Length..];
        if (name.StartsWith(ResourcePrefix, StringComparison.Ordinal))
            return ".duxel/" + name[ResourcePrefix.Length..];
        if (assembly == "Duxel.Core.dll" && name == "Duxel.Core.TextLocaleScripts" ||
            assembly == "Duxel.Material3.dll" && name == "Duxel.Material3.Shaders.autofill_checker.comp.spv")
            return ".duxel/" + name;
        return null;
    }
}

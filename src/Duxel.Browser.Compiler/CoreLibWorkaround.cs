using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Buffers.Binary;
using System.Security.Cryptography;

namespace Duxel.Browser.Compiler;

// Remove with the development pack after dotnet/runtime#139318 is fixed.
// On this exact CoreLib the optimizing wasm backend fails to compile two
// worker callbacks. Disable optimization for them only, on a private copy.
// Their IL and the NuGet cache are unchanged.
internal static class CoreLibWorkaround
{
    internal static void Prepare(string input, string output)
    {
        byte[] image = File.ReadAllBytes(input);
        if (Convert.ToHexString(SHA256.HashData(image)) != "891E73358A0323AE2F3384E48C961FB22BC0D13CB9F4A3EFE5020420410C600D")
            throw new InvalidDataException("Unexpected CoreLib. Recheck whether the wasm compiler workaround is still needed.");
        using var pe = new PEReader(new MemoryStream(image));
        var reader = pe.GetMetadataReader();
        var seen = 0;
        foreach (var handle in reader.TypeDefinitions)
        {
            var type = reader.GetTypeDefinition(handle);
            if (!type.IsNested || reader.GetString(type.Name) is not ("WriteOperation" or "ReadOperation"))
                continue;
            var owner = reader.GetTypeDefinition(type.GetDeclaringType());
            if (!reader.StringComparer.Equals(owner.Namespace, "Microsoft.Win32.SafeHandles")
                || !reader.StringComparer.Equals(owner.Name, "SafeFileHandle")) continue;
            foreach (var mh in type.GetMethods())
            {
                var method = reader.GetMethodDefinition(mh);
                if (!reader.StringComparer.Equals(method.Name, "ExecuteOnThreadPool")) continue;
                int offset = pe.PEHeaders.MetadataStartOffset + reader.GetTableMetadataOffset(TableIndex.MethodDef)
                    + (MetadataTokens.GetRowNumber(mh) - 1) * reader.GetTableRowSize(TableIndex.MethodDef) + sizeof(int);
                var content = image.AsSpan(offset, sizeof(ushort));
                if (BinaryPrimitives.ReadUInt16LittleEndian(content) != (ushort)method.ImplAttributes)
                    throw new InvalidDataException("Unexpected metadata layout.");
                BinaryPrimitives.WriteUInt16LittleEndian(content, (ushort)(method.ImplAttributes | MethodImplAttributes.NoOptimization));
                seen++;
            }
        }
        if (seen != 2) throw new InvalidDataException($"Expected the two CoreLib worker methods, found {seen}.");
        File.WriteAllBytes(output, image);
    }
}

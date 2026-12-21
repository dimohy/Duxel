#!/usr/bin/env dotnet
#:property TargetFramework=net11.0
#:property PublishAot=false
#:project ../src/Duxel.Core/Duxel.Core.csproj

using System.Buffers.Binary;
using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using Duxel.Core;

// Bake once on a build machine with Khronos KTX-Software. No native codec ships with the app.
// Example: dotnet run --file scripts/Make-Ktx2.cs -- lake.png output 4 --opaque
string ktx = Environment.GetEnvironmentVariable("KTX_TOOL") ?? "ktx";
if (args is ["--material", var tsnc, var directory])
{
    BakeMaterial(Path.GetFullPath(tsnc), Path.GetFullPath(directory));
    return;
}
if (args.Length is < 3 or > 5 || !int.TryParse(args[2], NumberStyles.None, CultureInfo.InvariantCulture, out int levels)
    || args.Skip(3).Any(a => a is not ("--srgb" or "--opaque")) || args.Skip(3).Distinct().Count() != args.Length - 3)
    throw new ArgumentException("Usage: Make-Ktx2.cs INPUT.png EMPTY_DIRECTORY LEVELS [--opaque] [--srgb] OR --material INPUT.tsnc EMPTY_DIRECTORY");
var input = Path.GetFullPath(args[0]);
var output = Path.GetFullPath(args[1]);
bool opaque = args.Contains("--opaque"), srgb = args.Contains("--srgb");
Span<byte> header = stackalloc byte[24];
using (var file = File.OpenRead(input)) file.ReadExactly(header);
var width = BinaryPrimitives.ReadUInt32BigEndian(header[16..]);
var height = BinaryPrimitives.ReadUInt32BigEndian(header[20..]);
if (BinaryPrimitives.ReadUInt64BigEndian(header) != 0x89504E470D0A1A0A || !header[12..16].SequenceEqual("IHDR"u8)
    || width is 0 or > 16384 || height is 0 or > 16384 || ((width | height) & 3) != 0
    || levels < 1 || levels > 1 + BitOperations.Log2(Math.Max(width, height)))
    throw new ArgumentException("Use a PNG up to 16384×16384 with a 4×4-aligned base and a valid mip count.");
CreateDirectory(output);
var name = Path.Combine(output, Path.GetFileNameWithoutExtension(input));
var master = name + ".ktx2";
string[] format = srgb ? ["R8G8B8A8_SRGB", "srgb"] : ["R8G8B8A8_UNORM", "linear"];
string[] mip = levels == 1 ? [] : ["--generate-mipmap", "--levels", levels.ToString(CultureInfo.InvariantCulture)];
Run(["create", "--format", format[0], "--assign-tf", format[1], ..mip,
    "--encode", "uastc", "--uastc-quality", "4", "--zstd", "12", "--threads", "3", input, master]);
Run("validate", master);
foreach (string target in new[] { "bc7", "astc", opaque ? "etc-rgb" : "etc-rgba" })
{
    string path = $"{name}-{target}.ktx2";
    Run("transcode", "--target", target, master, path);
    Run("validate", path);
    Console.WriteLine($"{Path.GetFileName(path)} {new FileInfo(path).Length} bytes");
}

void CreateDirectory(string directory)
{
    if (Directory.Exists(directory) && Directory.EnumerateFileSystemEntries(directory).Any())
        throw new IOException("The output directory must be empty.");
    Run("--version");
    Directory.CreateDirectory(directory);
}

void BakeMaterial(string path, string destination)
{
    var material = UiTsncTextureSet.Read(File.ReadAllBytes(path));
    int w = 0, h = 0;
    foreach (var plane in material.Planes)
    {
        w = Math.Max(w, plane.Width);
        h = Math.Max(h, plane.Height);
    }
    if (((w | h) & 3) != 0) throw new ArgumentException("Use a 4×4-aligned material.");
    CreateDirectory(destination);
    var maps = material.DecodeAtLoad();
    byte[] color = maps.BaseColor.RgbaPixels, normal = maps.Normal!.Value.RgbaPixels, arm = maps.Arm!.Value.RgbaPixels;
    var name = Path.GetFileNameWithoutExtension(path);
    string source = Directory.CreateDirectory(Path.Combine(destination, "source")).FullName;
    void Bake(string part, string target, byte[] rgba)
    {
        string stem = name + "-" + part;
        string inputPath = Path.Combine(source, stem + ".raw");
        string sourcePath = Path.Combine(source, stem + ".ktx2");
        string result = Path.Combine(destination, stem + "-" + target + ".ktx2");
        File.WriteAllBytes(inputPath, rgba);
        Run("create", "--format", "R8G8B8A8_UNORM", "--width", w.ToString(CultureInfo.InvariantCulture),
            "--height", h.ToString(CultureInfo.InvariantCulture), "--raw",
            "--encode", "uastc", "--uastc-quality", "4", "--zstd", "12", "--threads", "3", inputPath, sourcePath);
        Run("transcode", "--target", target, sourcePath, result);
        Run("validate", result);
        var level = UiBlockTexture.ReadKtx2(File.ReadAllBytes(result));
        if (level.Width != w || level.Height != h || level.Format !=
            (target == "astc" ? UiTextureFormat.Astc4x4Unorm : UiTextureFormat.EacRg11Unorm))
            throw new InvalidDataException("Unexpected KTX 2 output for " + stem);
        Console.WriteLine($"{Path.GetFileName(result)} {level.Blocks.Length} bytes");
    }
    Bake("color", "astc", color);
    Bake("normal", "astc", normal);
    Bake("arm", "astc", arm);
    // The Basis RG11 transcoder reads red and alpha. Keeping RGB monochrome isolates the first channel.
    byte[] pair = new byte[color.Length];
    void Pair(string label, byte[] a, int x, byte[] b, int y)
    {
        for (int i = 0; i < pair.Length; i += 4)
        {
            pair[i] = pair[i + 1] = pair[i + 2] = a[i + x];
            pair[i + 3] = b[i + y];
        }
        Bake(label, "eac-rg11", pair);
    }
    Pair("rg", color, 0, color, 1);
    Pair("xy", normal, 0, normal, 1);
    Pair("or", arm, 0, arm, 1);
    Pair("bm", color, 2, arm, 2);
}

void Run(params string[] arguments)
{
    var start = new ProcessStartInfo(ktx) { UseShellExecute = false };
    foreach (var arg in arguments) start.ArgumentList.Add(arg);
    using var process = Process.Start(start) ?? throw new InvalidOperationException("Could not start ktx.");
    process.WaitForExit();
    if (process.ExitCode != 0) throw new InvalidOperationException($"ktx {arguments[0]} failed with code {process.ExitCode}.");
}

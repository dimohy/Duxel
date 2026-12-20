#!/usr/bin/env dotnet
#:property TargetFramework=net11.0
#:property PublishAot=false
#:project ../src/Duxel.Core/Duxel.Core.csproj
#:package BCnEncoder.Net@2.3.0

using BCnEncoder.Encoder;
using BCnEncoder.Shared;
using Duxel.Core;

// Generate the Gallery's own small TSNC v2 fixture and a matching BC7 base map.
// The network is hand-authored for this glaze. This is not a general TSNC encoder.
// Run with an empty output directory and copy the two files to samples/Duxel.Gallery/Materials.
if (args.Length != 1) throw new ArgumentException("Supply the output directory.");
var output = Directory.CreateDirectory(args[0]);
if (output.EnumerateFileSystemInfos().Any()) throw new IOException("Use an empty directory.");
const int width = 512, height = 256;
using var bundle = new MemoryStream();
using var writer = new BinaryWriter(bundle);
writer.Write(0x434e5354);
writer.Write((byte)2);
writer.Write(0L);
writer.Write(57L);
writer.Write(4);
for (var i = 0; i < 4; i++) writer.Write(0L);

writer.Write(3);
writer.Write((byte)1); // FP16
writer.Write((byte)0); // ReLU
// Recover a sharp inlay from the first plane and blend two enamel colors by height.
// Planes 2 and 3 carry lower-frequency pigments and surface properties.
Layer(12, 16, (row, col) => (row, col) switch
{
    (0, 12) => 16, (12, 12) => -14.5f,
    (0, 13) => 16, (12, 13) => -15.5f,
    _ => row == col && row < 12 ? 1 : 0
});
Layer(16, 16, (row, col) => (row, col) switch
{
    (12, 12) => 1, (13, 12) => -1,
    _ => row == col && row < 12 ? 1 : 0
});
Layer(16, 9, (row, col) => (row, col) switch
{
    // Index 16 is the bias row. Index 12 contains the clamped gold mask.
    (16, 0) => .025f, (0, 0) => .12f, (6, 0) => .07f, (12, 0) => .77f,
    (16, 1) => .23f, (0, 1) => .37f, (7, 1) => .09f, (12, 1) => .045f,
    (16, 2) => .32f, (0, 2) => .29f, (8, 2) => .13f, (12, 2) => -.42f,
    (3, 3) or (4, 4) or (5, 5) => 1,
    (1, 6) => .6f, (9, 6) => .4f,
    (2, 7) => .6f, (10, 7) => .4f, (12, 7) => -.12f,
    (11, 8) => .15f, (12, 8) => .6f,
    _ => 0
});
for (int plane = 0; plane < 4; plane++)
{
    var start = bundle.Position;
    bundle.Position = 25 + plane * 8;
    writer.Write(start);
    bundle.Position = start;
    var w = plane < 2 ? width : width / 2;
    var h = plane < 2 ? height : height / 2;
    writer.Write(w);
    writer.Write(h);
    writer.Write(1);
    writer.Write(0L);
    writer.Write((ushort)0);
    var data = new byte[w * h * 4];
    for (int y = 0; y < h; y++)
    for (int x = 0; x < w; x++)
    {
        float u = MathF.Tau * (x + .5f) / w, v = MathF.PI * (y + .5f) / h;
        float angle = 5 * u + 3 * v;
        float phase = 28 * v + 3.5f * MathF.Sin(angle) * MathF.Sin(v);
        float ridge = .5f + .5f * MathF.Cos(phase);
        float ripple = .5f + .5f * MathF.Sin(angle) * MathF.Sin(v);
        var (a, b, c) = plane switch
        {
            0 => (ridge, .65f + .35f * ridge, .36f - .06f * ridge),
            1 => (.5f + .11f * MathF.Sin(phase) * MathF.Cos(angle), .5f + .19f * MathF.Sin(phase), 1f),
            2 => (.2f + .6f * ripple, ripple, 1 - ripple),
            _ => (.8f + .2f * ripple, .37f - .1f * ripple, ripple)
        };
        int i = (y * w + x) * 4;
        data[i] = (byte)(a * 255 + .5f);
        data[i + 1] = (byte)(b * 255 + .5f);
        data[i + 2] = (byte)(c * 255 + .5f);
        data[i + 3] = 255;
    }
    writer.Write(UiBlockTexture.Encode(new(w, h, data), UiTextureFormat.Bc1RgbUnorm).Blocks.Span);
}
byte[] bytes = bundle.ToArray();
var color = UiTsncTextureSet.Read(bytes).DecodeAtLoad(baseColorOnly: true).BaseColor;
var encoder = new BcEncoder(CompressionFormat.Bc7);
encoder.OutputOptions.GenerateMipMaps = false;
using var dds = new MemoryStream();
encoder.EncodeToDds(color.RgbaPixels, width, height, PixelFormat.Rgba32).Write(dds);
var bc7 = dds.ToArray();
if (UiBlockTexture.ReadDds(bc7).Format != UiTextureFormat.Bc7Unorm)
    throw new InvalidDataException("Expected a linear BC7 map.");
File.WriteAllBytes(Path.Combine(output.FullName, "Celadon.tsnc"), bytes);
File.WriteAllBytes(Path.Combine(output.FullName, "Celadon.dds"), bc7);

void Layer(int inputs, int outputs, Func<int, int, float> weight)
{
    writer.Write(outputs);
    writer.Write(inputs);
    writer.Write(inputs * outputs);
    writer.Write(outputs);
    for (int row = 0; row <= inputs; row++)
    for (int col = 0; col < outputs; col++)
        writer.Write((System.Half)weight(row, col));
}

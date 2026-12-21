using System.Buffers.Binary;
using System.Numerics;
using System.Diagnostics;
using System.Security.Cryptography;
using Duxel.Core;

internal static partial class TextureCompressionTests
{
    private static readonly bool FullHd = Environment.GetEnvironmentVariable("DUXEL_TEST_MATERIAL_BENCH") == "1080p";
    private static int FrameWidth => FullHd ? 1920 : 512;
    private static int FrameHeight => FullHd ? 1080 : 512;

    private static void VerifyMaterials(string output, string[] bundles)
    {
        var sample = SyntheticBundle(16);
        VerifyPreparation(sample, output);
        Reject<InvalidDataException>(() => UiTsncTextureSet.Read(sample.AsMemory(0, sample.Length - 1)));
        Reject<InvalidDataException>(() => UiTsncTextureSet.Read(new byte[8]));
        Reject<ArgumentOutOfRangeException>(() => UiTsncTextureSet.Read(sample, 1));
        foreach (int offset in new[] { 0, 4, 13, 21, 25, 57, 67, 71, 75, sample.Length - 30 })
        {
            var broken = (byte[])sample.Clone();
            broken[offset] = 255;
            Reject<InvalidDataException>(() => UiTsncTextureSet.Read(broken));
        }
        using var fixture = new PresentationReuseTests.Fixture(3, false, PresentationTestPlatform.CreatePixelSized(FrameWidth, FrameHeight),
            metrics: true);
        Console.WriteLine($"Vulkan device: {fixture.Renderer.ValidationGpu}, {FrameWidth}x{FrameHeight}");
        var geometry = MaterialQuad();
        var color = new UiTextureId(153);
        var normal = new UiTextureId(154);
        var arm = new UiTextureId(155);
        void Map(UiTextureId id, byte r, byte g, byte b)
            => fixture.Context.QueueTextureUpdate(new(UiTextureUpdateKind.Create, id, UiTextureFormat.Rgba8Unorm,
                1, 1, new byte[] { r, g, b, 255 }) { IsColorImage = true });
        Map(color, 255, 0, 0);
        Map(normal, 128, 128, 255);
        Map(arm, 255, 128, 0);
        var mapped = new UiMeshMaterial(color, normal, arm);
        var flat = fixture.Capture(ui => Draw(ui, geometry, mapped, UiMeshShader.Lit));
        var post = fixture.Capture(ui => Draw(ui, geometry, mapped, UiMeshShader.Lit, true));
        Check(!flat.AsSpan().SequenceEqual(post), "Post-processing did not change the image.");
        foreach (int width in new[] { 16, 32 })
        {
            var source = UiTsncTextureSet.Read(SyntheticBundle(width));
            var decoded = source.DecodeAtLoad();
            Check(decoded.BaseColor.RgbaPixels.AsSpan(0, 4).SequenceEqual(new byte[] { 255, 0, 0, 255 })
                && decoded.Normal!.Value.RgbaPixels[0] == 128 && decoded.Arm!.Value.RgbaPixels[1] == 128, "Load-time decoder");
            var onlyColor = source.DecodeAtLoad(baseColorOnly: true);
            Check(onlyColor.Normal == null && onlyColor.Arm == null && onlyColor.BaseColor.RgbaPixels.AsSpan().SequenceEqual(decoded.BaseColor.RgbaPixels), "Base color fallback");
            Reject<OperationCanceledException>(() => source.DecodeAtLoad(cancellationToken: new(true)));
            Reject<OperationCanceledException>(() => source.TranscodeAtLoad(new(true)));
            Reject<OperationCanceledException>(() => source.TranscodePairsAtLoad(new(true)));
            var pairs = source.TranscodePairsAtLoad();
            Check(pairs.BlueMetallic is { Format: UiTextureFormat.Bc5Unorm, Blocks.Length: 16 } &&
                pairs.Normal.Blocks.Span.SequenceEqual(source.TranscodeAtLoad().Normal.Blocks.Span),
                "paired compression preserves the normal map and packs blue with metallic");
            var blocks = source.TranscodeAtLoad();
            Check(blocks.BaseColor.Blocks.Length == 8 && blocks.Normal.Blocks.Length == 16
                && blocks.Arm.Blocks.Length == 8, "Transcoded material dimensions");
            UiMeshMaterial? compressed = null;
            var fixedSample = fixture.Capture(ui =>
            {
                if (!ui.IsPresentationPass) return;
                if (compressed == null)
                {
                    Reject<ArgumentException>(() => UiMeshMaterial.UploadBlocks(ui, blocks with { Normal = blocks.Arm }));
                    Reject<ArgumentException>(() => UiMeshMaterial.UploadBlocks(ui, blocks with { Arm = blocks.Arm with { Blocks = default } }));
                    Reject<ArgumentException>(() => UiMeshMaterial.UploadBlocks(ui, pairs with { BlueMetallic = blocks.Arm }));
                    Reject<ArgumentException>(() => UiMeshMaterial.UploadBlocks(ui, pairs with { BaseColor = pairs.BaseColor with { Width = 7 } }));
                    Reject<ArgumentException>(() => UiMeshMaterial.UploadBlocks(ui, pairs with { BlueMetallic = pairs.Normal with { Blocks = default } }));
                    compressed = UiMeshMaterial.UploadTsnc(ui, source);
                    Check(!compressed.IsNeural && compressed.Third != default, "Default TSNC path must precompute maps");
                }
                Draw(ui, geometry, compressed, UiMeshShader.Lit);
            });
            Compare(fixedSample, flat, 2, $"Transcoded-{width}");
            Release(fixture, compressed!);
            UiMeshMaterial? binding = null;
            foreach (bool effects in new[] { false, true })
            {
                var actual = fixture.Capture(ui =>
                {
                    if (!ui.IsPresentationPass) return;
                    binding ??= UiMeshMaterial.UploadTsnc(ui, source, UiTsncMode.Inline);
                    Draw(ui, geometry, binding, UiMeshShader.Lit, effects);
                });
                Compare(actual, effects ? post : flat, 1, $"TSNC-{width}, effects={effects}");
            }
            Release(fixture, binding!);

            // Self-contained FP16 fixture. The same test exercises the portable
            // shader on devices without cooperative vectors or with the hook off.
            var halfBytes = SyntheticBundle(width, half: true);
            var half = UiTsncTextureSet.Read(halfBytes);
            Check(half.Decoder.HalfRelu && !source.Decoder.HalfRelu, "FP16 model selection");
            // Compare identical coefficients. 128/255 is not representable in FP16
            // and a one-step lighting change may be amplified by post-processing.
            var reference = UiTsncTextureSet.Read(SyntheticBundle(width, rounded: true));
            Check(half.Decoder.Weights.AsSpan().SequenceEqual(reference.Decoder.Weights), "Half coefficient conversion");
            UiMeshMaterial? standard = null;
            var referenceImage = fixture.Capture(ui =>
            {
                if (!ui.IsPresentationPass) return;
                standard ??= UiMeshMaterial.UploadTsnc(ui, reference, UiTsncMode.Inline);
                Draw(ui, geometry, standard, UiMeshShader.Lit, true);
            });
            Release(fixture, standard!);
            UiMeshMaterial? fp16 = null;
            var halfImage = fixture.Capture(ui =>
            {
                if (!ui.IsPresentationPass) return;
                fp16 ??= UiMeshMaterial.UploadTsnc(ui, half, UiTsncMode.Inline);
                Draw(ui, geometry, fp16, UiMeshShader.Lit, true);
            });
            Compare(halfImage, referenceImage, 1, $"FP16-{width}, cooperative={fixture.Renderer.ValidationVectorDecoder(half.Decoder)}");
            Release(fixture, fp16!);
            halfBytes[62] = 1;
            Check(!UiTsncTextureSet.Read(halfBytes).Decoder.HalfRelu, "Non-ReLU model selected for half inference");
            halfBytes[62] = 0;
            BinaryPrimitives.WriteHalfLittleEndian(halfBytes.AsSpan(79), Half.MaxValue);
            Check(!UiTsncTextureSet.Read(halfBytes).Decoder.HalfRelu, "Half accumulator may overflow");
        }
        foreach (byte activation in new byte[] { 1, 2 })
        {
            var bundle = SyntheticBundle(16);
            bundle[62] = activation;
            var source = UiTsncTextureSet.Read(bundle);
            UiMeshMaterial? material = null;
            var image = fixture.Capture(ui =>
            {
                if (!ui.IsPresentationPass) return;
                material ??= UiMeshMaterial.UploadTsnc(ui, source, UiTsncMode.Inline);
                Draw(ui, geometry, material, UiMeshShader.Unlit);
            });
            CompareWithCpu(source, image);
            Release(fixture, material!);
        }
        Map(normal, 255, 128, 128);
        var tilted = fixture.Capture(ui => Draw(ui, geometry, mapped, UiMeshShader.Lit));
        Check(!flat.AsSpan().SequenceEqual(tilted), "Normal map had no effect.");
        Map(arm, 0, 255, 255);
        var metal = fixture.Capture(ui => Draw(ui, geometry, mapped, UiMeshShader.Lit));
        Check(!tilted.AsSpan().SequenceEqual(metal), "ARM map had no effect.");
        VerifyMixedMaterials(fixture, geometry, sample);
        foreach (var file in bundles) VerifyFile(fixture, geometry, file, output);
    }

    private static void VerifyMixedMaterials(PresentationReuseTests.Fixture f, UiMeshGeometry quad, byte[] sample)
    {
        var red = UiTsncTextureSet.Read(sample);
        UiImageData input = new(1, 1, [0, 255, 0, 255]);
        var green = UiPreparedMaterial.FromMaps(new(true, true), input, new(1, 1, [128, 128, 255, 255]), input);
        var blue = new UiTextureId(157);
        f.Context.QueueTextureUpdate(new(UiTextureUpdateKind.Create, blue, UiTextureFormat.Rgba8Unorm,
            1, 1, new byte[] { 0, 0, 255, 255 }) { IsColorImage = true });
        UiMeshMaterial? neural = null, maps = null;
        foreach (bool effects in new[] { false, true })
        {
            var pixels = f.Capture(ui =>
            {
                if (!ui.IsPresentationPass) return;
                neural ??= UiMeshMaterial.UploadTsnc(ui, red, UiTsncMode.Inline);
                maps ??= green.Upload(ui);
                var view = new UiMeshView(Matrix4x4.Identity, new(0,0,3), .2f, Vector3.UnitZ, 1, Vector3.One, 0, default, 0)
                {
                    PostEffects = effects ? new(.1f, 0, .1f, 0) : default,
                    ShadowMap = effects ? new(Matrix4x4.Identity, .5f, .005f, 0, 256) : default
                };
                UiMeshInstance Slice(int index) => new(Matrix4x4.CreateScale(1f / 3, 1, 1) *
                    Matrix4x4.CreateTranslation(2f * (index - 1) / 3, 0, 0), Vector4.One, Shader: UiMeshShader.Unlit);
                var layer = new UiLayer3D(Matrix4x4.Identity) { Viewport = new(0, 0, FrameWidth, FrameHeight), DepthScopeId = 1 };
                if (!ui.BeginLayer("mix", new(false, 1, default) { Scene3D = layer })) throw new InvalidOperationException();
                try
                {
                    ui.SubmitMaterialMesh(quad, view, [Slice(0)], neural, [Matrix4x4.Identity]);
                    ui.SubmitMaterialMesh(quad, view, [Slice(1)], maps);
                    ui.SubmitMesh(quad, view, [Slice(2)], blue);
                    if (!effects)
                    {
                        // A regular primitive shares this layer. Material constants must not
                        // leak into the projected UI transform, even without a layer change.
                        ui.GetWindowDrawList().AddRectFilled(new(20, 20, 46, 38), new UiColor(255, 255, 255), ui.WhiteTextureId);
                    }
                }
                finally { ui.EndLayer(); }
            });
            if (!effects)
            {
                int p = (35 * FrameWidth + 40) * 4;
                Check(pixels[p] == 255 && pixels[p + 1] == 255 && pixels[p + 2] == 255, "UI after material draws");
            }
            for (int i = 0; i < 3; i++)
            {
                int p = (FrameHeight / 2 * FrameWidth + FrameWidth * (2 * i + 1) / 6) * 4;
                Check(pixels[p + i] > 180 && pixels[p + (i + 1) % 3] < 30 && pixels[p + (i + 2) % 3] < 30,
                    $"Mixed material binding {i}, effects={effects}");
            }
        }
        Release(f, neural!);
        Release(f, maps!);
        Reject<ObjectDisposedException>(() => f.Capture(ui =>
        {
            if (ui.IsPresentationPass) Draw(ui, quad, maps!, UiMeshShader.Lit);
        }));
    }

    private static void VerifyPreparation(byte[] sample, string output)
    {
        var source = UiTsncTextureSet.Read(sample);
        UiTextureFeatures full = new(true, true);
        Check(source.Prepare(default).Mode == UiTsncMode.Decoded, "Base-only fallback");
        Check(source.Prepare(new(false, true), UiTsncMode.Inline).Mode == UiTsncMode.Decoded, "No BC fallback");
        Check(source.Prepare(full, UiTsncMode.Inline).Mode == UiTsncMode.Inline, "Inline opt-in");
        Reject<ArgumentOutOfRangeException>(() => source.Prepare(full, (UiTsncMode)99));
        Reject<OperationCanceledException>(() => source.Prepare(full, cancellationToken: new(true)));

        // A dedicated cache per run so an earlier test or another app cannot supply the first hit.
        var root = Path.GetFullPath(Path.Combine(output, "materials-" + Guid.NewGuid().ToString("N")));
        var previous = Environment.GetEnvironmentVariable("DUXEL_CACHE_DIRECTORY");
        try
        {
            Environment.SetEnvironmentVariable("DUXEL_CACHE_DIRECTORY", root);
            var first = source.Prepare(full, useDiskCache: true);
            Check(first.Mode == UiTsncMode.Blocks && !first.CacheHit, "Unexpected cache hit");
            Check(UiTsncTextureSet.Read(sample.ToArray()).Prepare(full, useDiskCache: true).CacheHit, "Missing content hit");
            string path = Directory.GetFiles(root, "*.bin", SearchOption.AllDirectories).Single();
            var bytes = File.ReadAllBytes(path);
            bytes[^1] ^= 0x80;
            File.WriteAllBytes(path, bytes);
            Check(!source.Prepare(full, useDiskCache: true).CacheHit, "Bad cache checksum accepted");
            File.WriteAllBytes(path, bytes[..^1]);
            Check(!source.Prepare(full, useDiskCache: true).CacheHit, "Torn cache accepted");
            Check(source.Prepare(full, useDiskCache: true).CacheHit, "Did not restore cache");
            var changed = sample.ToArray();
            changed[^1] ^= 1;
            Check(!UiTsncTextureSet.Read(changed).Prepare(full, useDiskCache: true).CacheHit, "Stale data reused");
            Environment.SetEnvironmentVariable("DUXEL_CACHE_DIRECTORY", "relative");
            Check(!source.Prepare(full, useDiskCache: true).CacheHit, "Relative cache should be disabled");
        }
        finally { Environment.SetEnvironmentVariable("DUXEL_CACHE_DIRECTORY", previous); }

        // The final tile on a 3 × 2 image should clamp instead of reading beyond the image.
        var edge = sample.ToArray();
        for (int i = 0; i < 4; i++)
        {
            int offset = (int)BinaryPrimitives.ReadInt64LittleEndian(edge.AsSpan(25 + i * 8));
            BinaryPrimitives.WriteInt32LittleEndian(edge.AsSpan(offset), 3);
            BinaryPrimitives.WriteInt32LittleEndian(edge.AsSpan(offset + 4), 2);
        }
        var tile = UiTsncTextureSet.Read(edge).TranscodeAtLoad();
        Check(tile.BaseColor.Width == 3 && tile.Normal.Height == 2 && tile.Arm.Blocks.Length == 8
            && tile.BaseColor.Blocks.Span.SequenceEqual(source.TranscodeAtLoad().BaseColor.Blocks.Span), "Partial block");
    }

    private static UiMeshGeometry MaterialQuad()
    {
        UiMeshVertex Point(int x, int y) => new(new(x, y, .5f), Vector3.UnitZ, new((x + 1) * .5f, (1 - y) * .5f), new(255, 255, 255));
        return new([Point(-1,-1), Point(1,-1), Point(1,1), Point(-1,1)], [0u,1,2,2,3,0]);
    }

    private static void Draw(UiImmediateContext ui, UiMeshGeometry mesh, UiMeshMaterial material, UiMeshShader mode, bool effects = false)
    {
        if (!ui.IsPresentationPass) return;
        var view = new UiMeshView(Matrix4x4.Identity, new(0,0,3), .25f, Vector3.Normalize(new(.4f, .2f, 1)), .7f,
            Vector3.One, 0, default, 0)
        {
            ShadowMap = effects ? new(Matrix4x4.Identity, .45f, .005f, 0, 512) : default,
            PostEffects = effects ? new(.2f, .1f, .3f, 0) : default
        };
        var scene = new UiLayer3D(Matrix4x4.Identity) { Viewport = new UiRect(0,0,FrameWidth,FrameHeight), DepthScopeId = 1 };
        if (!ui.BeginLayer("material", new(false, 1, default) { Scene3D = scene })) throw new InvalidOperationException("Layer missing");
        try { ui.SubmitMaterialMesh(mesh, view, [new(Matrix4x4.Identity, Vector4.One, 1, 1, Shader: mode)], material); }
        finally { ui.EndLayer(); }
    }

    private static void Release(PresentationReuseTests.Fixture fixture, UiMeshMaterial material)
    {
        fixture.Capture(ui => { if (ui.IsPresentationPass) material.Release(ui); });
        Reject<KeyNotFoundException>(() => fixture.Renderer.ValidationTextureAllocationBytes(material.PrimaryTexture));
    }

    // Identity model for the base red channel. The remaining two maps are constants.
    private static byte[] SyntheticBundle(int width, bool half = false, bool rounded = false)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write("TSNC"u8);
        writer.Write((byte)2);
        writer.Write(0L);
        writer.Write(57L);
        writer.Write(4);
        writer.Write(new byte[32]);
        writer.Write(3);
        writer.Write((byte)(half ? 1 : 0));
        writer.Write((byte)0);
        void WriteWeight(float value)
        {
            if (half) writer.Write((Half)value);
            else writer.Write(rounded ? (float)(Half)value : value);
        }
        float[] values = [0, 0, 0, 128f/255, 128f/255, 1, 1, 128f/255, 0];
        foreach (var (inputs, outputs) in new[] { (12, width), (width, width), (width, 9) })
        {
            writer.Write(outputs);
            writer.Write(inputs);
            writer.Write(inputs * outputs);
            writer.Write(outputs);
            for (int i = 0; i < inputs * outputs; i++) WriteWeight(i == 0 ? 1f : 0f);
            for (int i = 0; i < outputs; i++) WriteWeight(outputs == 9 ? values[i] : 0f);
        }
        for (int i = 0; i < 4; i++)
        {
            long offset = stream.Position;
            stream.Position = 25 + i * 8;
            writer.Write(offset);
            stream.Position = offset;
            writer.Write(4);
            writer.Write(4);
            writer.Write(1);
            writer.Write(0L);
            writer.Write((ushort)0);
            writer.Write(0xf800L);
        }
        return stream.ToArray();
    }

    private static void Compare(byte[] a, byte[] b, int tolerance, string label)
    {
        Check(a.Length == b.Length, "Different frame sizes");
        int max = 0;
        for (int i = 0; i < a.Length; i++) max = Math.Max(max, Math.Abs(a[i] - b[i]));
        Console.WriteLine($"{label}: max difference {max}/255");
        Check(max <= tolerance, "Material readback mismatch.");
    }

    private static void VerifyFile(PresentationReuseTests.Fixture f, UiMeshGeometry quad, string file, string output)
    {
        var bytes = File.ReadAllBytes(file);
        var source = UiTsncTextureSet.Read(bytes);
        int width = source.Decoder.Width;
        if (Convert.ToHexString(SHA256.HashData(bytes)) == "8CF1732B23E9D5177DB2E410AA1A9D79485EF417858E433C4ABD2CFA88ECA3FD")
        {
            var coarse = UiTsncTextureSet.Read(bytes, 11);
            Check(coarse.UploadBytes == 32 && coarse.Planes[0].Width == 2 && coarse.Planes[3].Width == 1
                && coarse.TranscodeAtLoad().Arm.Blocks.Length == 8, "Final common mip");
            Reject<ArgumentOutOfRangeException>(() => UiTsncTextureSet.Read(bytes, 12));
            // Intel tsnc_test_decompress.cpp, DecompressPixelUncompressed. Allow FP16 rounding.
            Span<float> samples = stackalloc float[12], result = stackalloc float[9];
            for (int i = 0; i < 12; i++) samples[i] = source.Planes[i / 3].Blocks.Span[i % 3] / 255f;
            source.Decoder.Decode(samples, result);
            uint[] rgb = [4288122996u, 4294934398u, 4278207988u];
            for (int i = 0; i < 9; i++)
                Check(Math.Abs(result[i] * 255 - ((rgb[i / 3] >> (8 * (i % 3))) & 255)) <= 2, $"Intel reference channel {i}");
        }
        UiMeshMaterial? material = null;
        var image = f.Capture(ui =>
        {
            if (!ui.IsPresentationPass) return;
            material ??= UiMeshMaterial.UploadTsnc(ui, source, UiTsncMode.Inline);
            Draw(ui, quad, material, UiMeshShader.Unlit);
        });
        string prefix = Path.Combine(output, $"intel-{width}");
        f.WriteCapturePng(prefix + "-base.png", image);
        int modelBytes = f.Renderer.ValidationModelBytes(source.Decoder);
        bool vector = f.Renderer.ValidationVectorDecoder(source.Decoder);
        Console.WriteLine($"Decoder: {(vector ? "CooperativeVector FP16" : "portable FP32")}");
        Check(vector ? modelBytes > 0 && source.Decoder.HalfRelu : modelBytes == source.Decoder.ModelBytes, "Unexpected model layout");
        ulong total = (ulong)modelBytes;
        foreach (var id in new[] { material!.PrimaryTexture, material.Second, material.Third, material.Fourth })
            total += f.Renderer.ValidationTextureAllocationBytes(id);
        Console.WriteLine($"TSNC-{width}: BC1={source.UploadBytes}, model buffer={modelBytes}, allocated + model buffer={total}");
        Check(total * 4 < (ulong)source.Planes[0].Width * (ulong)source.Planes[0].Height * 12, "Expected >4x texture savings");
        CompareWithCpu(source, image);
        var lit = f.Capture(ui => Draw(ui, quad, material, UiMeshShader.Lit));
        f.WriteCapturePng(prefix + "-lit.png", lit);
        Check(!lit.AsSpan().SequenceEqual(image), "Missing lighting");
        if (Environment.GetEnvironmentVariable("DUXEL_TEST_MATERIAL_BENCH") == "load")
        {
            for (int pass = -1; pass < 5; pass++)
            {
                long start = Stopwatch.GetTimestamp();
                var maps = source.DecodeAtLoad();
                double decode = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                start = Stopwatch.GetTimestamp();
                var tiles = source.TranscodeAtLoad();
                double bc = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                Console.WriteLine($"Load {pass} {width}: RGBA {decode:F2} ms, BC {bc:F2} ms");
                if (pass == 0)
                {
                    Console.WriteLine($"Pixel check {Convert.ToHexString(SHA256.HashData(maps.BaseColor.RgbaPixels))} "
                        + Convert.ToHexString(SHA256.HashData(tiles.Arm.Blocks.Span)));
                }
            }
        }
        if (FullHd || Environment.GetEnvironmentVariable("DUXEL_TEST_MATERIAL_BENCH") == "1")
            MeasureMaterial(f, quad, source, material, lit, prefix);
        Release(f, material);
    }

    private static void MeasureMaterial(PresentationReuseTests.Fixture f, UiMeshGeometry mesh,
        UiTsncTextureSet source, UiMeshMaterial neural, byte[] expected, string prefix)
    {
        long start = Stopwatch.GetTimestamp();
        var maps = source.DecodeAtLoad();
        Console.WriteLine($"Reference CPU decode {Stopwatch.GetElapsedTime(start).TotalMilliseconds:F2} ms");
        UiMeshMaterial? decoded = null;
        var expanded = f.Capture(ui =>
        {
            if (!ui.IsPresentationPass) return;
            decoded ??= UiMeshMaterial.UploadDecoded(ui, maps);
            Draw(ui, mesh, decoded, UiMeshShader.Lit);
        });
        var previous = Environment.GetEnvironmentVariable("DUXEL_CACHE_DIRECTORY");
        UiPreparedMaterial prepared;
        try
        {
            Environment.SetEnvironmentVariable("DUXEL_CACHE_DIRECTORY", Path.GetFullPath(prefix + "-cache"));
            start = Stopwatch.GetTimestamp();
            var first = source.Prepare(new(true, true), useDiskCache: true);
            Console.WriteLine($"BC preparation {Stopwatch.GetElapsedTime(start).TotalMilliseconds:F2} ms, hit={first.CacheHit}");
            start = Stopwatch.GetTimestamp();
            prepared = source.Prepare(new(true, true), useDiskCache: true);
            Console.WriteLine($"BC cache read {Stopwatch.GetElapsedTime(start).TotalMilliseconds:F2} ms");
            Check(prepared.CacheHit, "No cached BC material");
        }
        finally { Environment.SetEnvironmentVariable("DUXEL_CACHE_DIRECTORY", previous); }
        UiMeshMaterial? compressed = null;
        var fixedSample = f.Capture(ui =>
        {
            if (!ui.IsPresentationPass) return;
            compressed ??= prepared.Upload(ui);
            Draw(ui, mesh, compressed, UiMeshShader.Lit);
        });
        ulong Size(UiMeshMaterial m) => f.Renderer.ValidationTextureAllocationBytes(m.PrimaryTexture)
            + f.Renderer.ValidationTextureAllocationBytes(m.Second) + f.Renderer.ValidationTextureAllocationBytes(m.Third);
        double Psnr(byte[] image)
        {
            double squared = 0;
            for (int i = 0; i < image.Length; i++)
            {
                if (i % 4 == 3) continue;
                int delta = expanded[i] - image[i];
                squared += delta * delta;
            }
            return 10 * Math.Log10(255d * 255 * (image.Length / 4 * 3) / squared);
        }
        double inlinePsnr = Psnr(expected), blockPsnr = Psnr(fixedSample);
        Console.WriteLine($"Image allocations RGBA={Size(decoded!)}, BC={Size(compressed!)}. Lit RGB PSNR vs RGBA: inline={inlinePsnr:F2}, BC={blockPsnr:F2} dB");
        Check(inlinePsnr > 32 && blockPsnr > 32, "Load-time and inline material appearance diverged");
        Check(Size(compressed!) * 4 < Size(decoded!), "Expected >4x savings for transcoded images.");
        f.WriteCapturePng(prefix + "-expanded.png", expanded);
        f.WriteCapturePng(prefix + "-blocks.png", fixedSample);
        using var log = new StreamWriter(prefix + "-frames.csv");
        log.WriteLine("round,mode,frame,gpu_us,cpu_us,submission");
        // Every ordering once to balance warm-up and transitions.
        UiMeshMaterial[] materials = [decoded!, compressed!, neural];
        int[][] order = [[0,1,2], [2,1,0], [1,2,0], [0,2,1], [2,0,1], [1,0,2]];
        for (int round = 0; round < order.Length; round++)
        foreach (int index in order[round])
        {
            var material = materials[index];
            string mode = index switch { 0 => "rgba", 1 => "bc", _ => "tsnc" };
            var gpu = new List<double>();
            var cpu = new List<double>();
            void Scene(UiImmediateContext ui) => Draw(ui, mesh, material, UiMeshShader.Lit);
            for (int i = -60; i < 180; i++)
            {
                long tick = Stopwatch.GetTimestamp();
                using var data = f.Build(Scene);
                Check(f.RenderSubmit(data), "Frame was not submitted");
                double elapsed = Stopwatch.GetElapsedTime(tick).TotalMicroseconds;
                if (i < 0) continue;
                var m = f.Renderer.LastFrameMetrics;
                Check(m.MeshDrawCalls == 1 && m.MeshGeometryUploadBytes == 0 && !m.VSyncEnabled
                    && !m.PresentationReused, "Unexpected mesh workload");
                if (m.GpuRenderMicroseconds > 0 && double.IsFinite(m.GpuRenderMicroseconds)) gpu.Add(m.GpuRenderMicroseconds);
                cpu.Add(elapsed);
                log.WriteLine(FormattableString.Invariant($"{round},{mode},{i},{m.GpuRenderMicroseconds:F3},{elapsed:F3},{m.PresentationSequence}"));
            }
            Check(gpu.Count >= 160, "Missing timestamps");
            gpu.Sort();
            cpu.Sort();
            Console.WriteLine($"{round} {mode} GPU p50/p95={gpu[gpu.Count / 2]:F2}/{gpu[gpu.Count * 95 / 100]:F2} us, host p50={cpu[cpu.Count / 2]:F2} us");
        }
        Release(f, decoded!);
        Release(f, compressed!);
    }

    private static void CompareWithCpu(UiTsncTextureSet source, byte[] pixels)
    {
        Span<float> input = stackalloc float[12], result = stackalloc float[9];
        float max = 0;
        double total = 0;
        int count = 0;
        for (int y = 2; y < FrameHeight; y += 7)
        for (int x = 3; x < FrameWidth; x += 7)
        {
            for (int i = 0; i < 4; i++)
            {
                var plane = source.Planes[i];
                var value = Sample(plane, (x + .5f) / FrameWidth, (y + .5f) / FrameHeight);
                value.CopyTo(input.Slice(i * 3, 3));
            }
            source.Decoder.Decode(input, result);
            for (int c = 0; c < 3; c++)
            {
                float difference = Math.Abs(result[c] * 255 - pixels[(y * FrameWidth + x) * 4 + c]);
                max = Math.Max(max, difference);
                total += difference;
                count++;
            }
        }
        Console.WriteLine($"GPU vs CPU, {count} channels: mean={total/count:F3}, max={max:F3}");
        Check(total/count < 1.5 && max < 16, "Unexpected TSNC channel error");
    }

    private static Vector3 Sample(UiBlockTexture plane, float u, float v)
    {
        float x = u * plane.Width - .5f, y = v * plane.Height - .5f;
        int i = (int)MathF.Floor(x), j = (int)MathF.Floor(y);
        return Vector3.Lerp(Vector3.Lerp(Pixel(i,j), Pixel(i+1,j), x-i), Vector3.Lerp(Pixel(i,j+1), Pixel(i+1,j+1), x-i), y-j);
        Vector3 Pixel(int px, int py)
        {
            px = Math.Clamp(px, 0, plane.Width - 1);
            py = Math.Clamp(py, 0, plane.Height - 1);
            var block = plane.Blocks.Span.Slice((py / 4 * ((plane.Width + 3) / 4) + px / 4) * 8, 8);
            int a = BinaryPrimitives.ReadUInt16LittleEndian(block), b = BinaryPrimitives.ReadUInt16LittleEndian(block[2..]);
            int shift = (py % 4 * 4 + px % 4) * 2;
            int index = (int)(BinaryPrimitives.ReadUInt32LittleEndian(block[4..]) >> shift) & 3;
            static Vector3 Color(int n) => new((n >> 11) / 31f, (n >> 5 & 63) / 63f, (n & 31) / 31f);
            return index switch
            {
                0 => Color(a), 1 => Color(b),
                2 => Vector3.Lerp(Color(a), Color(b), a > b ? 1f/3 : .5f),
                _ => a > b ? Vector3.Lerp(Color(a), Color(b), 2f/3) : default
            };
        }
    }
}

using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;

namespace Duxel.Core;

/// <summary>
/// Intel TSNC v2 material in base RGB, tangent-space normal RGB, occlusion/roughness/metallic order.
/// Only the selected resolution is uploaded. The caller keeps the source memory immutable until upload completes.
/// </summary>
public sealed partial class UiTsncTextureSet
{
    private readonly UiBlockTexture[] _planes;
    public ReadOnlySpan<UiBlockTexture> Planes => _planes;
    public UiTsncDecoder Decoder { get; }
    public int UploadBytes { get; }

    private UiTsncTextureSet(UiBlockTexture[] planes, UiTsncDecoder decoder)
    {
        _planes = planes;
        Decoder = decoder;
        UploadBytes = planes.Sum(p => p.Blocks.Length);
    }

    /// <summary>Read a canonical, little-endian v2 bundle. Mip zero selects each surface's native resolution.</summary>
    public static UiTsncTextureSet Read(ReadOnlyMemory<byte> bundle, int mip = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(mip);
        var cursor = new Reader(bundle.Span);
        if (cursor.U32() != 0x434E5354 || cursor.Byte() != 2)
            throw new InvalidDataException("Expected a TSNC version 2 bundle.");
        cursor.Take(8); // Opaque authoring hash, not a checksum of the encoded bytes.
        int modelOffset = cursor.Offset();
        if (cursor.U32() != 4) throw new InvalidDataException("Expected four BC1 surfaces.");
        Span<int> offsets = stackalloc int[4];
        for (int i = 0; i < offsets.Length; i++) offsets[i] = cursor.Offset();
        cursor.Expect(modelOffset);
        var decoder = ReadModel(ref cursor);
        var planes = new UiBlockTexture[4];
        for (int i = 0; i < planes.Length; i++)
        {
            cursor.Expect(offsets[i]);
            int w = cursor.Dimension(), h = cursor.Dimension();
            uint levels = cursor.U32();
            if (levels < 1 || levels > 1 + BitOperations.Log2((uint)Math.Max(w, h)))
                throw new InvalidDataException("Invalid TSNC mip count.");
            if (mip >= levels) throw new ArgumentOutOfRangeException(nameof(mip), "Mip is missing from a latent surface.");
            cursor.Take(8); // Reserved X/Y shifts are not initialized by every v2 encoder.
            if (cursor.Byte() != 0) throw new NotSupportedException("Only BC1 latents are supported.");
            cursor.Byte(); // Reserved sampler.
            for (int level = 0; level < levels; level++)
            {
                int length = UiTextureFormat.Bc1RgbUnorm.ByteCount(w, h);
                int start = cursor.Position;
                cursor.Take(length);
                if (level == mip) planes[i] = new(UiTextureFormat.Bc1RgbUnorm, w, h, bundle.Slice(start, length));
                w = Math.Max(1, w / 2);
                h = Math.Max(1, h / 2);
            }
        }
        cursor.Expect(bundle.Length);
        return new(planes, decoder);
    }

    // Convert once to input-major float4 vectors. The last RGB triplet is padded only in GPU storage.
    private static UiTsncDecoder ReadModel(ref Reader reader)
    {
        if (reader.U32() != 3) throw new InvalidDataException("Expected three TSNC layers.");
        int precision = reader.Byte(), activation = reader.Byte();
        if (precision > 1 || activation > 2) throw new NotSupportedException("Unsupported TSNC model encoding.");
        int width = 0, index = 0;
        float[] weights = [];
        for (int layer = 0; layer < 3; layer++)
        {
            int outputs = reader.Dimension(), inputs = reader.Dimension();
            if (layer == 0)
            {
                if (outputs is not (16 or 32))
                    throw new NotSupportedException("Expected a 16- or 32-unit TSNC model.");
                width = outputs;
                weights = new float[13 * width + (width + 1) * (width + 12)];
            }
            if (inputs != (layer == 0 ? 12 : width) || outputs != (layer == 2 ? 9 : width))
                throw new InvalidDataException("Expected a 12 → H → H → 9 TSNC model.");
            uint count = reader.U32(), biases = reader.U32();
            if (count != inputs * outputs || biases != outputs)
                throw new InvalidDataException("Expected tightly packed TSNC weights and biases.");
            for (int row = 0; row <= inputs; row++)
            {
                for (int column = 0; column < outputs; column++)
                {
                    float value = precision == 1 ? (float)BinaryPrimitives.ReadHalfLittleEndian(reader.Take(2))
                        : BinaryPrimitives.ReadSingleLittleEndian(reader.Take(4));
                    if (!float.IsFinite(value)) throw new InvalidDataException("Non-finite TSNC parameter.");
                    weights[index++] = value;
                }
                if (layer == 2) index += 3;
            }
        }
        return new(width, activation, weights, precision == 1);
    }

    private ref struct Reader(ReadOnlySpan<byte> bytes)
    {
        private readonly ReadOnlySpan<byte> _bytes = bytes;
        internal int Position { get; private set; }
        internal ReadOnlySpan<byte> Take(int count)
        {
            if ((uint)count > (uint)(_bytes.Length - Position)) throw new InvalidDataException("Truncated TSNC bundle.");
            int start = Position;
            Position += count;
            return _bytes.Slice(start, count);
        }
        internal byte Byte() => Take(1)[0];
        internal uint U32() => BinaryPrimitives.ReadUInt32LittleEndian(Take(4));
        internal int Dimension() => U32() is > 0 and <= 16384 and var dim ? (int)dim
            : throw new InvalidDataException("Invalid TSNC dimension.");
        internal int Offset()
        {
            ulong offset = BinaryPrimitives.ReadUInt64LittleEndian(Take(8));
            return offset <= (ulong)_bytes.Length ? (int)offset : throw new InvalidDataException("Invalid TSNC offset.");
        }
        internal readonly void Expect(int offset)
        {
            if (Position != offset) throw new InvalidDataException("Non-contiguous TSNC sections or trailing data.");
        }
    }
}

/// <summary>Small immutable model retained by a mesh material after its texture upload.</summary>
public sealed class UiTsncDecoder
{
    public int Width { get; }
    internal int Activation { get; }
    internal readonly float[] Weights;
    public int ModelBytes => Weights.Length * sizeof(float);

    internal bool HalfRelu { get; }

    internal UiTsncDecoder(int width, int activation, float[] weights, bool half)
    {
        (Width, Activation, Weights) = (width, activation, weights);
        HalfRelu = half && activation == 0 && FitsHalfRange();
    }

    // Bound every partial dot product for normalized inputs, allowing for FP16
    // rounding in each layer. Unusually large parameters keep the FP32 shader.
    private bool FitsHalfRange()
    {
        int offset = 0;
        float bound = 1;
        for (int layer = 0; layer < 3; layer++)
        {
            int inputs = layer == 0 ? 12 : Width;
            int stride = layer == 2 ? 12 : Width;
            float peak = 0;
            for (int i = 0; i < stride; i++)
            {
                float sum = MathF.Abs(Weights[offset + inputs * stride + i]);
                for (int j = 0; j < inputs; j++) sum += bound * MathF.Abs(Weights[offset + j * stride + i]);
                peak = MathF.Max(peak, sum);
            }
            bound = peak * 1.05f;
            if (bound > (float)Half.MaxValue) return false;
            offset += (inputs + 1) * stride;
        }
        return true;
    }

    /// <summary>Decode one set of four RGB samples for inspection. Inputs and outputs are normalized to [0,1].</summary>
    public void Decode(ReadOnlySpan<float> samples, Span<float> material)
    {
        if (samples.Length != 12 || material.Length < 9) throw new ArgumentException("Expected 12 inputs and 9 outputs.");
        Span<float> first = stackalloc float[32], second = stackalloc float[32];
        first = first[..Width];
        second = second[..Width];
        Hidden(samples, first, 0);
        Hidden(first, second, 13 * Width);
        var rows = MemoryMarshal.Cast<float, Vector4>(Weights.AsSpan((14 + Width) * Width));
        Vector4 a = rows[^3], b = rows[^2], c = rows[^1];
        for (int i = 0; i < second.Length; i++)
        {
            float value = second[i];
            a += rows[3 * i] * value;
            b += rows[3 * i + 1] * value;
            c += rows[3 * i + 2] * value;
        }
        Vector4.Clamp(a, Vector4.Zero, Vector4.One).CopyTo(material);
        Vector4.Clamp(b, Vector4.Zero, Vector4.One).CopyTo(material[4..]);
        material[8] = Math.Clamp(c.X, 0, 1);
    }

    private void Hidden(ReadOnlySpan<float> input, Span<float> output, int offset)
    {
        // The common ReLU models fit in two or four registers with AVX2.
        // Preserve the order of additions so the packed maps match the portable path.
        int stride = Width;
        if (Vector256.IsHardwareAccelerated && Activation == 0)
        {
            var weights = MemoryMarshal.Cast<float, Vector256<float>>(Weights.AsSpan(offset, (input.Length + 1) * stride));
            var destination = MemoryMarshal.Cast<float, Vector256<float>>(output);
            if (stride == 16)
            {
                var a = weights[^2];
                var b = weights[^1];
                for (int i = 0; i < input.Length; i++)
                {
                    var x = Vector256.Create(input[i]);
                    a += weights[2 * i] * x;
                    b += weights[2 * i + 1] * x;
                }
                destination[0] = Vector256.Max(a, Vector256<float>.Zero);
                destination[1] = Vector256.Max(b, Vector256<float>.Zero);
            }
            else
            {
                var a = weights[^4];
                var b = weights[^3];
                var c = weights[^2];
                var d = weights[^1];
                for (int i = 0; i < input.Length; i++)
                {
                    var x = Vector256.Create(input[i]);
                    a += weights[4 * i] * x;
                    b += weights[4 * i + 1] * x;
                    c += weights[4 * i + 2] * x;
                    d += weights[4 * i + 3] * x;
                }
                destination[0] = Vector256.Max(a, Vector256<float>.Zero);
                destination[1] = Vector256.Max(b, Vector256<float>.Zero);
                destination[2] = Vector256.Max(c, Vector256<float>.Zero);
                destination[3] = Vector256.Max(d, Vector256<float>.Zero);
            }
            return;
        }

        // Each input multiplies an entire row. Keep coefficient loads contiguous.
        var rows = MemoryMarshal.Cast<float, Vector4>(Weights.AsSpan(offset, (input.Length + 1) * stride));
        Span<Vector4> sums = stackalloc Vector4[8];
        int groups = stride / 4;
        rows[^groups..].CopyTo(sums);
        for (int j = 0; j < input.Length; j++)
        {
            var x = new Vector4(input[j]);
            for (int g = 0; g < groups; g++) sums[g] += rows[j * groups + g] * x;
        }
        var values = MemoryMarshal.Cast<Vector4, float>(sums);
        for (int i = 0; i < output.Length; i++)
        {
            float x = values[i];
            output[i] = Activation switch
            {
                0 => Math.Max(x, 0),
                1 => x / (1 + MathF.Exp(-x)),
                _ => .5f * x * (1 + x / MathF.Sqrt(.544790f + x * x))
            };
        }
    }
}

using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.Wasm;

namespace Duxel.Core;

internal static class UiMatrix
{
    // Only the net11 browser host uses the compiler predating dotnet/runtime#140020.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static Vector4 Transform(Vector4 vector, in Matrix4x4 matrix)
    {
#if NET11_0_OR_GREATER
        if (PackedSimd.IsSupported)
        {
            var value = matrix[0].AsVector128() * PackedSimd.Splat(vector.X);
            value = Vector128.MultiplyAddEstimate(matrix[1].AsVector128(), PackedSimd.Splat(vector.Y), value);
            value = Vector128.MultiplyAddEstimate(matrix[2].AsVector128(), PackedSimd.Splat(vector.Z), value);
            return Vector128.MultiplyAddEstimate(matrix[3].AsVector128(), PackedSimd.Splat(vector.W), value).AsVector4();
        }
#endif
        return Vector4.Transform(vector, matrix);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static Matrix4x4 Multiply(in Matrix4x4 left, in Matrix4x4 right)
    {
#if NET11_0_OR_GREATER
        if (PackedSimd.IsSupported)
        {
            Matrix4x4 result = default;
            result[0] = Transform(left[0], right);
            result[1] = Transform(left[1], right);
            result[2] = Transform(left[2], right);
            result[3] = Transform(left[3], right);
            return result;
        }
#endif
        return left * right;
    }
}

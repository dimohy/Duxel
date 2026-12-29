using System.Buffers.Binary;
using System.Numerics;
using System.Reflection;

[assembly: AssemblyMetadata("Duxel.Dsl.Input.Dux.ShaderBrush", "Duxel.Core.UiShaderBrush")]

namespace Duxel.Core;

/// <summary>Trusted app-supplied Vulkan compute code using the Duxel shader brush ABI.</summary>
public sealed class UiShaderBrushProgram
{
    private readonly byte[] _code;
    internal ReadOnlySpan<byte> Code => _code;

    /// <summary>Optional trusted GLSL ES 3.00 implementation for WebGL 2. Supply the body of
    /// vec4 shade(vec2 point, vec4 first, vec4 second, vec4 third). Return straight RGBA.</summary>
    public string? WebGlShaderBody { get; init; }

    /// <summary>Optional trusted WGSL implementation for WebGPU. Supply the body of
    /// fn shade(point: vec2f, first: vec4f, second: vec4f, third: vec4f) -> vec4f. Return straight RGBA.</summary>
    public string? WebGpuShaderBody { get; init; }

    /// <summary>Optional Metal implementation of float4 shade(float2 point, float4 first, float4 second,
    /// float4 third). Supply the function body and return straight RGBA.</summary>
    public string? MetalShaderBody { get; init; }

    public UiShaderBrushProgram(ReadOnlySpan<byte> spirv)
    {
        // Validate the dispatch contract before it reaches the renderer. Shader compilation
        // and full SPIR-V validation are part of the application's build.
        if (spirv.Length < 20 || spirv.Length % 4 != 0 || Word(spirv, 0) != 0x07230203u)
            throw new ArgumentException("Provide a little-endian SPIR-V module.", nameof(spirv));
        var count = spirv.Length / 4;
        uint entry = 0;
        uint sizedEntry = 0;
        for (var i = 5; i < count;)
        {
            var header = Word(spirv, i);
            var length = (int)(header >> 16);
            if (length == 0 || length > count - i)
                throw new ArgumentException("Invalid SPIR-V instruction length.", nameof(spirv));
            switch (header & 0xffffu)
            {
                case 15: // OpEntryPoint: GLCompute, id, "main"
                    if (entry != 0 || length < 5 || Word(spirv, i + 1) != 5 || Word(spirv, i + 3) != 0x6e69616du || Word(spirv, i + 4) != 0)
                        throw new ArgumentException("The brush requires one compute entry point named main.", nameof(spirv));
                    entry = Word(spirv, i + 2);
                    break;
                case 16 when length == 6 && Word(spirv, i + 2) == 17: // OpExecutionMode LocalSize
                    if (Word(spirv, i + 3) == 8 && Word(spirv, i + 4) == 8 && Word(spirv, i + 5) == 1)
                        sizedEntry = Word(spirv, i + 1);
                    break;
            }
            i += length;
        }
        if (entry == 0 || sizedEntry != entry)
            throw new ArgumentException("The brush requires a fixed 8 × 8 × 1 compute workgroup.", nameof(spirv));
        _code = spirv.ToArray();
    }

    private static uint Word(ReadOnlySpan<byte> code, int index) => BinaryPrimitives.ReadUInt32LittleEndian(code[(index * 4)..]);
}

/// <summary>Three application-defined float vectors supplied to a shader brush.</summary>
public readonly record struct UiShaderBrushParameters(Vector4 First, Vector4 Second = default, Vector4 Third = default);

/// <summary>An owned brush surface. Reuses its GPU result while size, scale, transform and parameters match.</summary>
public sealed class UiShaderBrush : IDisposable
{
    private readonly Func<UiVector2, UiShaderBrushParameters>? _parameters;
    private bool _disposed;
    internal UiShaderBrushProgram Program { get; }
    private Matrix3x2 _transform;
    private Matrix3x2 _inverse;

    public UiShaderBrush(UiShaderBrushProgram program, Func<UiVector2, UiShaderBrushParameters>? parameters = null,
        Matrix3x2? transform = null)
    {
        Program = program ?? throw new ArgumentNullException(nameof(program));
        _parameters = parameters;
        Transform = transform ?? Matrix3x2.Identity;
    }

    /// <summary>Maps shader coordinates into brush-local layout coordinates.</summary>
    public Matrix3x2 Transform
    {
        get => _transform;
        set
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (!Matrix3x2.Invert(value, out var inverse) || !Finite(inverse))
                throw new ArgumentException("A shader transform must be finite and invertible.", nameof(value));
            _inverse = inverse;
            _transform = value;
        }
    }

    private static bool Finite(Matrix3x2 value) => float.IsFinite(value.M11) && float.IsFinite(value.M12)
        && float.IsFinite(value.M21) && float.IsFinite(value.M22) && float.IsFinite(value.M31) && float.IsFinite(value.M32);
    private static bool Finite(Vector4 value) => float.IsFinite(value.X) && float.IsFinite(value.Y)
        && float.IsFinite(value.Z) && float.IsFinite(value.W);

    internal UiTextureId Acquire(UiRasterTextureCache<UiShaderBrushDispatch, UiShaderBrushTextureProvider> cache,
        UiVector2 size, UiRasterTextureViewport viewport)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var parameters = _parameters?.Invoke(size) ?? default;
        if (!Finite(parameters.First) || !Finite(parameters.Second) || !Finite(parameters.Third))
            throw new InvalidOperationException("Shader brush parameters must be finite.");
        return cache.Use(new(Program, size, _inverse, parameters), viewport.Width, viewport.Height, viewport.Camera);
    }

    public void Dispose() => _disposed = true;
}

internal sealed record UiShaderBrushDispatch(UiShaderBrushProgram Program, UiVector2 LogicalSize,
    Matrix3x2 Inverse, UiShaderBrushParameters Parameters);

internal readonly struct UiShaderBrushTextureProvider : IUiRasterTextureProvider<UiShaderBrushDispatch>
{
    public static bool SourceEquals(UiShaderBrushDispatch left, UiShaderBrushDispatch right) => left == right;
    public static long Revision(UiShaderBrushDispatch source) => 0;
    public static UiTextureUpdate Prepare(UiShaderBrushDispatch source, int width, int height, UiTextureId texture, UiGpuVectorCamera? camera)
        => new(UiTextureUpdateKind.RenderShaderBrush, texture, UiTextureFormat.Rgba8Unorm, width, height, ReadOnlyMemory<byte>.Empty)
        {
            ShaderBrush = source,
            VectorCamera = camera,
            IsColorImage = true
        };
}

public readonly partial struct UiControlContext
{
    public void ShaderBrush(UiRect bounds, UiShaderBrush brush) => _ui.PaintShaderBrush(bounds, brush);
}

public sealed partial class UiImmediateContext
{
    private UiRasterTextureCache<UiShaderBrushDispatch, UiShaderBrushTextureProvider>? _shaderBrushCache;

    private UiTextBrushPaint? ResolveTextBrush(UiTextBrush? brush, UiVector2 origin, UiVector2 size, UiRect clip)
    {
        if (brush?.Shader is not { } shader)
            return brush?.ResolveGradient(origin, size);
        if (brush.Opacity == 0 || size.X <= 0 || size.Y <= 0 || clip.Width <= 0 || clip.Height <= 0)
            return new UiTextBrushPaint(default(UiColor));

        var bounds = new UiRect(origin.X, origin.Y, size.X, size.Y);
        var scale = ContentScale * WidgetRasterScale;
        // Ink can extend past the text layout. Keep the nearest edge texel visible
        // when only that overhang intersects the clip.
        var onePixelX = MathF.Min(size.X, 1 / scale);
        var onePixelY = MathF.Min(size.Y, 1 / scale);
        var left = Math.Clamp(clip.X - origin.X, 0, size.X - onePixelX);
        var top = Math.Clamp(clip.Y - origin.Y, 0, size.Y - onePixelY);
        var right = MathF.Min(size.X, MathF.Max(left + onePixelX, clip.X + clip.Width - origin.X));
        var bottom = MathF.Min(size.Y, MathF.Max(top + onePixelY, clip.Y + clip.Height - origin.Y));
        var visible = new UiRect(origin.X + left, origin.Y + top, right - left, bottom - top);
        var viewport = UiRasterTextureViewport.Create(bounds, visible, scale);
        var texture = shader.Acquire(_shaderBrushCache ??= new(this), size, viewport);
        var uvSlope = new UiVector2((viewport.UvMaximum.X - viewport.UvMinimum.X) / size.X,
            (viewport.UvMaximum.Y - viewport.UvMinimum.Y) / size.Y);
        return new(UiRectGeometryVariant.TextShader, origin, uvSlope, null, default, brush.Opacity,
            ShaderTexture: texture, ShaderUvOrigin: viewport.UvMinimum);
    }

    internal void PaintShaderBrush(UiRect bounds, UiShaderBrush brush)
    {
        EnsureNotMeasuring();
        ArgumentNullException.ThrowIfNull(brush);
        if (!IsPresentationPass) return;
        var clip = IntersectRect(CurrentClipRect, bounds);
        if (clip.Width <= 0 || clip.Height <= 0) return;
        var viewport = UiRasterTextureViewport.Create(bounds, clip, ContentScale * WidgetRasterScale);
        var texture = brush.Acquire(_shaderBrushCache ??= new(this), new(bounds.Width, bounds.Height), viewport);
        _builder.AddImageCamera(texture, bounds, viewport.UvMinimum, viewport.UvMaximum, new(0xffffffffu),
            0, new(bounds.Width, bounds.Height), CurrentClipRect);
    }
}

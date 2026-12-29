using System.Buffers.Binary;
using System.Numerics;

namespace Duxel.Core;

/// <summary>A trusted fragment program for filtering the pixels already painted behind a control.</summary>
/// <remarks>Shader inputs use logical, top-left coordinates. Each call sees earlier draws in its render target.</remarks>
public sealed class UiBackdropFilterProgram
{
    private readonly byte[] _code;
    internal ReadOnlySpan<byte> Code => _code;
    internal string WebGl { get; } = string.Empty;
    internal string WebGpu { get; } = string.Empty;
    internal string Metal { get; } = string.Empty;

    /// <summary>Load only the shader used by the current platform, including Metal on macOS.</summary>
    public static UiBackdropFilterProgram Load(Func<byte[]> vulkan, Func<string> webGl, Func<string> webGpu,
        Func<string> metal)
    {
        ArgumentNullException.ThrowIfNull(metal);
        return OperatingSystem.IsMacOS() ? new(metal()) : Load(vulkan, webGl, webGpu);
    }

    private UiBackdropFilterProgram(string metal)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(metal);
        _code = [];
        Metal = metal;
    }

    /// <summary>Construct a program for this platform only. Unused shader formats are never loaded.</summary>
    public static UiBackdropFilterProgram Load(Func<byte[]> vulkan, Func<string> webGl, Func<string> webGpu)
    {
        ArgumentNullException.ThrowIfNull(vulkan);
        ArgumentNullException.ThrowIfNull(webGl);
        ArgumentNullException.ThrowIfNull(webGpu);
        return OperatingSystem.IsBrowser() ? new([], webGl(), webGpu()) : new(vulkan(), null, null);
    }

    private UiBackdropFilterProgram(ReadOnlySpan<byte> fragment, string? webGl, string? webGpu)
    {
        if (OperatingSystem.IsBrowser())
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(webGl);
            ArgumentException.ThrowIfNullOrWhiteSpace(webGpu);
            _code = [];
            WebGl = webGl;
            WebGpu = webGpu;
            return;
        }
        if (fragment.Length < 20 || fragment.Length % 4 != 0 || Word(fragment, 0) != 0x07230203u)
            throw new ArgumentException("Expected a little-endian SPIR-V fragment module.", nameof(fragment));
        var hasEntry = false;
        for (int index = 5, count = fragment.Length / 4; index < count;)
        {
            uint header = Word(fragment, index);
            int length = (int)(header >> 16);
            if (length == 0 || length > count - index)
                throw new ArgumentException("Invalid SPIR-V instruction size.", nameof(fragment));
            if ((header & 65535u) == 15u)
            {
                if (hasEntry || length < 5 || Word(fragment, index + 1) != 4 ||
                    Word(fragment, index + 3) != 0x6e69616du || Word(fragment, index + 4) != 0)
                    throw new ArgumentException("Expected one fragment entry point named main.", nameof(fragment));
                hasEntry = true;
            }
            index += length;
        }
        if (!hasEntry)
            throw new ArgumentException("Missing fragment entry point.", nameof(fragment));
        _code = fragment.ToArray();
    }

    private static uint Word(ReadOnlySpan<byte> bytes, int index) =>
        BinaryPrimitives.ReadUInt32LittleEndian(bytes[(index * 4)..]);
}

// A short-lived snapshot is shared by successive draws of a page transition. It never
// contains CPU pixel storage. A renderer releases its private copy after the last draw.
internal sealed class UiBackdropSnapshot
{
    private static int _next;
    internal readonly int Id = Interlocked.Increment(ref _next);
}

/// <summary>Immutable per-draw data. The fallback is ordinary geometry for renderers without filtering.</summary>
internal sealed class UiBackdropFilterDraw
{
    internal const int Capacity = 32;
    // Scratch allocations are aligned to 64 pixels on all backends. Levels 1..6
    // contain exact 2x2 reductions. Clear surfaces only ever read the base level.
    internal const int MaxLevel = 6;
    internal int LastLevel
    {
        get;
    }
    internal UiBackdropFilterProgram Program
    {
        get;
    }
    internal UiRect Bounds
    {
        get;
    }
    internal float SampleMargin
    {
        get;
    }
    internal UiBackdropSnapshot? Snapshot
    {
        get;
    }
    internal UiSystemControlVisual? Control { get; init; }
    internal ReadOnlySpan<Vector4> Parameters => _parameters;
    private readonly Vector4[] _parameters;

    private static void Validate(ReadOnlySpan<Vector4> parameters)
    {
        foreach (var v in parameters)
            if (!float.IsFinite(v.X) || !float.IsFinite(v.Y) || !float.IsFinite(v.Z) || !float.IsFinite(v.W))
                throw new ArgumentException("Filter parameters must be finite.", nameof(parameters));
    }

    // A later sibling can complete its neighbour's parameters during the same
    // paint pass, before the draw list is submitted to the renderer.
    internal void CompleteParameters(int start, ReadOnlySpan<Vector4> values)
    {
        Validate(values);
        values.CopyTo(_parameters.AsSpan(start, values.Length));
    }

    internal UiBackdropFilterDraw(UiBackdropFilterProgram program, UiRect bounds,
        ReadOnlySpan<Vector4> parameters, float sampleMargin, UiBackdropSnapshot? snapshot = null, float maximumBlur = 0)
    {
        if (parameters.Length > Capacity)
            throw new ArgumentOutOfRangeException(nameof(parameters));
        Validate(parameters);
        if (sampleMargin < 0 || !float.IsFinite(sampleMargin))
            throw new ArgumentOutOfRangeException(nameof(sampleMargin));
        if (!float.IsFinite(maximumBlur) || maximumBlur < 0)
            throw new ArgumentOutOfRangeException(nameof(maximumBlur));
        LastLevel = maximumBlur <= 0 ? 0 : Math.Clamp((int)MathF.Ceiling(MathF.Log2(maximumBlur) + 1), 0, MaxLevel);
        Program = program;
        Snapshot = snapshot;
        Bounds = bounds;
        SampleMargin = sampleMargin;
        _parameters = parameters.ToArray();
    }
}

public readonly partial struct UiControlContext
{
    /// <summary>Draws a backdrop filter at the current stacking position. Margin bounds the sampling footprint in layout units.</summary>
    public void BackdropFilter(UiRect bounds, UiBackdropFilterProgram program, ReadOnlySpan<Vector4> parameters,
        UiColor fallback, float radius = 0, float sampleMargin = 0) =>
        _ui.BackdropFilter(bounds, program, parameters, fallback, radius, sampleMargin);
}

public sealed partial class UiState
{
    // Only hosts that can prepare a program without drawing supply a queue.
    internal HashSet<UiBackdropFilterProgram>? PendingBackdropFilters;
}

public sealed partial class UiImmediateContext
{
    internal bool TryPrepareBackdropFilter(Lazy<UiBackdropFilterProgram> program)
    {
        if (!IsPresentationPass || !SupportsBackdropFilters || _state.PendingBackdropFilters is not { } pending)
            return false;
        pending.Add(program.Value);
        return true;
    }

    /// <summary>Filters the current surface before subsequent labels and children are drawn.</summary>
    public void BackdropFilter(UiRect bounds, UiBackdropFilterProgram program, ReadOnlySpan<Vector4> parameters,
        UiColor fallback, float radius = 0, float sampleMargin = 0) =>
        BackdropFilter(bounds, program, parameters, fallback, radius, sampleMargin, bounds);

    internal UiBackdropFilterDraw? BackdropFilter(UiRect bounds, UiBackdropFilterProgram program, ReadOnlySpan<Vector4> parameters,
        UiColor fallback, float radius, float sampleMargin, UiRect fallbackBounds, UiBackdropSnapshot? snapshot = null, float maximumBlur = 0)
    {
        EnsureNotMeasuring();
        ArgumentNullException.ThrowIfNull(program);
        UiDrawListBuilder.ValidateBackdropBounds(bounds, 1);
        if (!float.IsFinite(radius) || radius < 0)
            throw new ArgumentOutOfRangeException(nameof(radius));
        if (!IsPresentationPass || bounds.Width == 0 || bounds.Height == 0)
            return null;
        var clip = IntersectRect(CurrentClipRect, bounds);
        if (clip.Width <= 0 || clip.Height <= 0)
            return null;
        if (PrefersReducedTransparency)
        {
            _builder.AddRectFilledRounded(fallbackBounds, fallback, _whiteTexture, radius, clip);
            return null;
        }
        // Retain a real surface for renderers without a scene texture and for projected layers.
        var draw = new UiBackdropFilterDraw(program, bounds, parameters, sampleMargin, snapshot, maximumBlur)
            { Control = _builder.SystemControl };
        _builder.PushCommandUserData(draw);
        try
        {
            _builder.AddRectFilledRounded(fallbackBounds, fallback, _whiteTexture, radius, clip);
        }
        finally { _builder.PopCommandUserData(); }
        return draw;
    }
}

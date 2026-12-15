using Duxel.Core;
using System.Numerics;

namespace Duxel.Material3;

/// <summary>One solid or gradient layer and its blend with preceding layers.</summary>
[UiDslOptions]
public sealed record Material3AutofillBrushLayer(UiColor? Color = null, Material3AutofillGradient? Gradient = null,
    UiBrushBlendMode BlendMode = UiBrushBlendMode.SrcOver);

/// <summary>Repeats two colors in cells measured in layout units, with optional rotation and translation.</summary>
[UiDslOptions]
public sealed record Material3AutofillChecker(UiColor First, UiColor Second, float CellSize = 16,
    float RotationDegrees = 0, float OffsetX = 0, float OffsetY = 0)
{
    private static readonly Lazy<UiShaderBrushProgram> Program = new(() =>
    {
        const string shader = "Duxel.Material3.Shaders.autofill_checker.comp.spv";
        using var stream = OperatingSystem.IsBrowser()
            ? File.OpenRead("/.duxel/" + shader)
            : typeof(Material3AutofillChecker).Assembly.GetManifestResourceStream(shader)
            ?? throw new InvalidOperationException("The Material checker shader is missing.");
        var code = new byte[checked((int)stream.Length)];
        stream.ReadExactly(code);
        return new(code);
    });

    internal UiShaderBrush Create()
    {
        if (!float.IsFinite(CellSize) || CellSize <= 0 || !float.IsFinite(RotationDegrees)
            || !float.IsFinite(OffsetX) || !float.IsFinite(OffsetY))
            throw new ArgumentOutOfRangeException(nameof(CellSize), "A checker needs finite geometry and a positive cell size.");
        var parameters = new UiShaderBrushParameters(Channels(First), Channels(Second), new(CellSize, 0, 0, 0));
        var transform = Matrix3x2.CreateRotation(RotationDegrees % 360 * (MathF.PI / 180)) * Matrix3x2.CreateTranslation(OffsetX, OffsetY);
        return new(Program.Value, _ => parameters, transform);
    }

    private static Vector4 Channels(UiColor color) => new Vector4(color.Rgba & 255, (color.Rgba >> 8) & 255,
        (color.Rgba >> 16) & 255, color.Rgba >> 24) / 255;
}

/// <summary>Paints a field-sized highlight from back-to-front layers or a custom C# callback.</summary>
[UiDslOptions]
public sealed record Material3AutofillBrush(Material3AutofillBrushLayer[]? Layers = null, Material3AutofillChecker? Checker = null)
{
    /// <summary>Draws in the field's local bounds, starting at (0, 0). Called again for a new size, scale or version.</summary>
    public Action<UiControlContext, UiRect>? Paint { get; init; }

    /// <summary>Changes when state used by the custom paint callback changes. A new version is read on the next frame.</summary>
    public Func<ulong>? ContentVersion { get; init; }

    /// <summary>Creates an owned shader brush for each text field instance.</summary>
    public Func<UiShaderBrush>? CreateShader { get; init; }
}

internal sealed class Material3AutofillBrushPaint : IDisposable
{
    private readonly UiPaintGroup? _group;
    private readonly Action<UiControlContext>? _capture;
    private readonly Action<UiControlContext, UiRect>? _customPaint;
    private readonly Func<ulong>? _contentVersion;
    private readonly UiShaderBrush? _shader;
    private readonly Layer[] _layers;
    private readonly UiBrushStackLayer[] _resolved;
    private UiRect _localBounds;

    internal Material3AutofillBrushPaint(Material3AutofillBrush brush)
    {
        var choices = (brush.Paint is null ? 0 : 1) + (brush.Layers is null ? 0 : 1)
            + (brush.Checker is null ? 0 : 1) + (brush.CreateShader is null ? 0 : 1);
        if (choices != 1 || brush.Layers is { Length: 0 })
            throw new ArgumentException("Supply brush layers, a paint callback, a checker or a shader factory.", nameof(brush));
        if (brush.Paint is null && brush.ContentVersion is not null)
            throw new ArgumentException("ContentVersion applies to a custom paint callback.", nameof(brush));
        _customPaint = brush.Paint;
        _contentVersion = brush.ContentVersion;
        _layers = brush.Layers is { } layers ? Array.ConvertAll(layers, CompileLayer) : [];
        _resolved = new UiBrushStackLayer[_layers.Length];
        _shader = brush.CreateShader is { } createShader
            ? createShader() ?? throw new InvalidOperationException("The shader factory returned no brush.")
            : brush.Checker?.Create();
        if (_customPaint is not null)
        {
            _group = new();
            _capture = Capture;
        }
    }

    private static Layer CompileLayer(Material3AutofillBrushLayer layer)
    {
        ArgumentNullException.ThrowIfNull(layer);
        if (layer.Color.HasValue == (layer.Gradient is not null))
            throw new ArgumentException("Choose exactly one color or gradient for each brush layer.", nameof(layer));
        if (!Enum.IsDefined(layer.BlendMode))
            throw new ArgumentOutOfRangeException(nameof(layer), "Unknown brush blend mode.");
        layer.Gradient?.Validate();
        return new(layer.Color, layer.Gradient, layer.Gradient?.Stops is { } stops ? new(stops) : null, layer.BlendMode);
    }

    internal void Paint(UiControlContext context, UiRect field, UiRect shape, float radius)
    {
        using var clip = context.Clip(field);
        var localBounds = new UiRect(0, 0, field.Width, field.Height);
        if (_shader is { } shader)
        {
            using var silhouette = context.RoundedClip(shape, radius);
            context.ShaderBrush(field, shader);
            return;
        }
        if (_group is { } group)
        {
            using var silhouette = context.RoundedClip(shape, radius);
            _localBounds = localBounds;
            context.PaintGroup(group, localBounds, _contentVersion?.Invoke() ?? 0, _capture!, destination: field);
            return;
        }
        if (_localBounds != localBounds)
        {
            for (var index = 0; index < _layers.Length; index++)
            {
                var layer = _layers[index];
                _resolved[index] = layer.Color is { } color
                    ? new(color, default, default, layer.BlendMode)
                    : layer.Gradient!.ResolveLayer(localBounds, layer.Stops, layer.BlendMode);
            }
            _localBounds = localBounds;
        }
        context.PaintBrushStack(shape, _resolved, radius);
    }

    private void Capture(UiControlContext context) => _customPaint!(context, _localBounds);

    public void Dispose()
    {
        _shader?.Dispose();
        _group?.Dispose();
    }

    private readonly record struct Layer(UiColor? Color, Material3AutofillGradient? Gradient, UiGradientStops? Stops, UiBrushBlendMode BlendMode);
}

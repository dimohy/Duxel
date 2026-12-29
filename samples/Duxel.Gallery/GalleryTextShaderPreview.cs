using Duxel.Core;
using Duxel.Material3;

namespace Duxel.Gallery;

internal sealed class GalleryTextShaderPreview : UiWidget
{
    private static readonly Lazy<UiShaderBrushProgram> Program = new(() =>
    {
        using var stream = GalleryResource.Open("GalleryShaders.text_bands.comp.spv")
            ?? throw new InvalidOperationException("The Gallery text shader is missing.");
        var code = new byte[checked((int)stream.Length)];
        stream.ReadExactly(code);
        return new(code)
        {
            WebGpuShaderBody = """
                let band = fract((point.x - point.y * .5) / 28.0);
                return mix(first, second, smoothstep(.35, .65, band));
                """,
            WebGlShaderBody = """
                float band = fract((point.x - point.y * .5) / 28.0);
                return mix(first, second, smoothstep(.35, .65, band));
                """,
            MetalShaderBody = """
                float band = fract((point.x - point.y * .5f) / 28.f);
                return mix(first, second, smoothstep(.35f, .65f, band));
                """
        };
    });

    private readonly UiShaderBrush _brush = CreateBrush();
    internal static UiShaderBrush CreateBrush() => new(Program.Value, static _ =>
        new(new(.87f, .30f, .55f, 1), new(.12f, .66f, .77f, 1)));
    private readonly UiWidget _content;

    internal GalleryTextShaderPreview()
    {
        var style = new UiTextDefaults(FontSize: 32, Weight: UiTextWeight.Bold) { Brush = UiTextBrush.FromShader(_brush) };
        var dash = UiTextDrawStyle.Stroke(1.8f) with { Cap = UiTextStrokeCap.Round, PathEffect = new(dashes: [4, 2]) };
        _content = Material.ProvideTextStyle(Dux.Column(new(Spacing: 4),
            Material.Text("Compose"), Material.Text("Compose", new UiTextDefaults { DrawStyle = dash })), style);
        OwnChild("content", _content);
    }

    protected override IUiView Build(UiBuildContext context) => context.Child("content", () => _content);
    protected override void OnDispose() => _brush.Dispose();
}

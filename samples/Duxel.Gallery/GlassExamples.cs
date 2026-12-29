using System.Runtime.CompilerServices;
using Duxel.Core;

namespace Duxel.Gallery;

internal sealed record GlassDemo(string Caption, GallerySample<UiWidget> Sample);

internal static partial class GlassExamples
{
    private static GlassDemo Demo(string caption, Func<UiWidget> create,
        GlassBackdrop backdrop = GlassBackdrop.Plain, float? height = null,
        [CallerArgumentExpression(nameof(create))] string expression = "")
    {
        // Capture the factory that actually runs. Remove the catalog indentation from multiline examples.
        var body = expression.ReplaceLineEndings("\n").Split('\n');
        int indent = body.Skip(1).Where(static line => !string.IsNullOrWhiteSpace(line))
            .Select(static line => line.Length - line.TrimStart().Length).DefaultIfEmpty().Min();
        for (int i = 1; i < body.Length; i++)
            body[i] = body[i][Math.Min(indent, body[i].Length)..];
        var source = string.Join('\n', body).Replace("GalleryText.RegionalCultureName",
            GallerySample.String(GalleryText.RegionalCultureName), StringComparison.Ordinal);
        UiWidget Preview(UiWidget widget)
        {
            var preview = new GlassPreview(widget, backdrop, height);
            return backdrop == GlassBackdrop.Wallpaper ? Dux.PaintBehind(preview, DeskSettings.PaintWallpaper) : preview;
        }
        var sample = GallerySample.Example(create, imports: "using Duxel.Core;\nusing Duxel.LiquidGlass;",
            expression: source, previewHost: Preview);
        return new(caption, sample);
    }
}

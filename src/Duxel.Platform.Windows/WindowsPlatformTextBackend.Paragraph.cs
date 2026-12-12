using Duxel.Core;

namespace Duxel.Platform.Windows;

public sealed partial class WindowsPlatformTextBackend : IPlatformTextParagraphBatchBackend, IPlatformTextParagraphWidthReuseBackend,
    IPlatformTextParagraphOutlineBackend
{
    IDisposable IPlatformTextParagraphBatchBackend.BeginParagraphBatch()
        => new WindowsDirectWriteGlyphRasterizer.ParagraphBatch();

    public PlatformTextParagraphLayout CreateParagraph(PlatformTextParagraphRequest request, bool vectorMetrics)
    {
        ArgumentNullException.ThrowIfNull(request);
        var canRefit = float.IsFinite(request.Width) && !request.AnalyzeLineBreaks &&
            request.Objects.IsEmpty && !request.HasGeometricTransform &&
            !request.Text.AsSpan().ContainsAny('\u00ad', '\u2028');
        if (canRefit && request.UseHintedAdvances)
            return PlatformParagraphReflow.Create(this, request, default, vectorMetrics,
                UiParagraphBreakStrategy.Simple, fitShapedAdvances: true);
        var inspectEmergencyBreaks = canRefit && !request.Justify;
        var layout = WindowsDirectWriteGlyphRasterizer.CreateStyledParagraph(request, vectorMetrics, inspectEmergencyBreaks);
        return inspectEmergencyBreaks && PlatformParagraphReflow.HasEmergencyWrap(layout)
            ? PlatformParagraphReflow.Create(this, request, default, vectorMetrics,
                UiParagraphBreakStrategy.Simple, nativeEmergencyLayout: layout)
            : layout;
    }

    public PlatformTextParagraphRaster RasterizeParagraphRun(PlatformTextParagraphRun run)
        => WindowsDirectWriteGlyphRasterizer.RasterizeStyledParagraphRun(run);

    public PlatformTextMeshResult CreateParagraphRunMesh(PlatformTextParagraphRun run, float flatteningTolerance = .001f)
        => WindowsDirectWriteGlyphRasterizer.CreateStyledParagraphRunMesh(run, flatteningTolerance);

    PlatformTextMeshResult IPlatformTextParagraphOutlineBackend.CreateParagraphRunOutline(PlatformTextParagraphRun run)
        => WindowsDirectWriteGlyphRasterizer.CreateStyledParagraphRunMesh(run, .001f, outlineOnly: true);
}

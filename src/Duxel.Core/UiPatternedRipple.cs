namespace Duxel.Core;

public readonly partial struct UiControlContext
{
    internal void PatternedRipple(UiRect bounds, UiVector2 origin, float radius, UiColor ink, float progress, float phase)
        => _ui.PaintPatternedRipple(bounds, origin, radius, ink, progress, phase);
}

public sealed partial class UiImmediateContext
{
    internal void PaintPatternedRipple(UiRect bounds, UiVector2 origin, float radius, UiColor ink, float progress, float phase)
    {
        EnsureNotMeasuring();
        if (!IsPresentationPass || radius <= 0 || progress <= 0 || progress >= 1)
            return;
        var destination = TranslucentAnalyticDestination();
        destination.AddPatternedRipple(bounds, origin, radius, ink, progress, phase, ContentScale, _whiteTexture);
        if (!ReferenceEquals(destination, _builder))
            _builder.AppendDeferredFrom(destination);
    }
}

public sealed partial class UiDrawListBuilder
{
    internal void AddPatternedRipple(UiRect bounds, UiVector2 origin, float radius, UiColor ink,
        float progress, float phase, float scale, UiTextureId texture)
    {
        var clip = Intersect(bounds, _currentClipRect);
        if (clip.Width <= 0 || clip.Height <= 0)
            return;
        var offset = checked((uint)_rectFilledPrimitives.Count);
        _rectFilledPrimitives.Add(new(bounds, ink, radius, progress));
        _rectFilledPrimitives.Add(new(new(origin.X, origin.Y, phase, scale), default));
        AddRectFilledPrimitiveCommand(clip, texture, offset, bounds, (uint)UiRectGeometryVariant.PatternedRipple, 2);
    }
}

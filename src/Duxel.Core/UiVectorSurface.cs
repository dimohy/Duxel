using System.Numerics;

namespace Duxel.Core;

// The Metal and Vulkan kernels share device grids, child views and stroke buffer limits.
internal static class UiVectorSurface
{
    internal static Vector2 VectorSceneScale(UiGpuVectorScene scene, int width, int height, UiGpuVectorCamera? camera)
    {
        var full = camera?.FullPixelSize ?? new UiVector2(width, height);
        var scale = new Vector2(full.X / scene.Size.X, full.Y / scene.Size.Y);
        return camera is { Stretch: true } ? scale : new(MathF.Min(scale.X, scale.Y));
    }
    internal static UiRect VectorSceneView(UiGpuVectorScene scene, int width, int height, UiGpuVectorCamera? camera)
    {
        var full = camera?.FullPixelSize ?? new UiVector2(width, height);
        var origin = camera?.PixelOrigin ?? default;
        var scale = VectorSceneScale(scene, width, height, camera);
        return new((origin.X - (full.X - scene.Size.X * scale.X) * .5f) / scale.X,
            (origin.Y - (full.Y - scene.Size.Y * scale.Y) * .5f) / scale.Y, width / scale.X, height / scale.Y);
    }

    internal static (int Width, int Height, UiGpuVectorCamera Camera)? FilterSurface(UiGpuVectorFilter dependency,
        UiGpuVectorScene scene, UiRect viewRect, Vector2 scale, int width, int height, UiGpuVectorCamera? camera)
    {
        var left = MathF.Max(viewRect.X, dependency.Bounds.X);
        var top = MathF.Max(viewRect.Y, dependency.Bounds.Y);
        var right = MathF.Min(viewRect.X + viewRect.Width, dependency.Bounds.X + dependency.Bounds.Width);
        var bottom = MathF.Min(viewRect.Y + viewRect.Height, dependency.Bounds.Y + dependency.Bounds.Height);
        if (right <= left || bottom <= top)
            return null;
        // Filter surfaces share the parent's device grid. A fractional filter region
        // must not rescale/recenter its source before convolution.
        var full = camera?.FullPixelSize ?? new UiVector2(width, height);
        var haloX = 3 * (MathF.Abs(dependency.Horizontal.X) + MathF.Abs(dependency.Vertical.X)) + 4 / scale.X;
        var haloY = 3 * (MathF.Abs(dependency.Horizontal.Y) + MathF.Abs(dependency.Vertical.Y)) + 4 / scale.Y;
        var letterX = (full.X - scene.Size.X * scale.X) * .5f;
        var letterY = (full.Y - scene.Size.Y * scale.Y) * .5f;
        var firstX = checked((int)MathF.Floor(MathF.Max(left - haloX, dependency.Bounds.X) * scale.X + letterX));
        var firstY = checked((int)MathF.Floor(MathF.Max(top - haloY, dependency.Bounds.Y) * scale.Y + letterY));
        var lastX = checked((int)MathF.Ceiling(MathF.Min(right + haloX, dependency.Bounds.X + dependency.Bounds.Width) * scale.X + letterX));
        var lastY = checked((int)MathF.Ceiling(MathF.Min(bottom + haloY, dependency.Bounds.Y + dependency.Bounds.Height) * scale.Y + letterY));
        return (lastX - firstX, lastY - firstY, new(full, new(firstX, firstY), camera?.Stretch ?? false));
    }

    internal static (int Width, int Height, UiGpuVectorCamera Camera) PatternSurface(UiGpuVectorPattern pattern, Vector2 scale)
    {
        var mapping = pattern.Mapping;
        var patternWidth = Math.Max(1, checked((int)MathF.Ceiling(pattern.Scene.Size.X *
            (new Vector2(mapping.M11, mapping.M12) * scale).Length())));
        var patternHeight = Math.Max(1, checked((int)MathF.Ceiling(pattern.Scene.Size.Y *
            (new Vector2(mapping.M21, mapping.M22) * scale).Length())));
        return (patternWidth, patternHeight, new(new(patternWidth, patternHeight), default, Stretch: true));
    }

    internal static uint StrokeCapacity(in UiGpuVectorStroke program, UiRect view, Vector2 scale)
    {
        var maximumScale = MathF.Max(scale.X, scale.Y);
        var bounds = program.Bounds;
        if (bounds.X > view.X + view.Width + 1 / scale.X || bounds.Y > view.Y + view.Height + 1 / scale.Y
            || bounds.X + bounds.Width < view.X - 1 / scale.X || bounds.Y + bounds.Height < view.Y - 1 / scale.Y)
            return 0;
        var positional = Math.Ceiling(Math.Sqrt(3d * program.MaximumDifference * maximumScale));
        var deviceRadius = (double)program.MaximumRadius * maximumScale;
        var angle = deviceRadius == 0 ? Math.PI : 2 * Math.Asin(Math.Sqrt(Math.Min(.25 / deviceRadius, 2) / 2));
        var angular = Math.Ceiling(Math.PI / angle);
        return checked((uint)(6 * (Math.Max(1, positional) + Math.Max(1, angular) + 3) * program.WorkFactor));
    }
}

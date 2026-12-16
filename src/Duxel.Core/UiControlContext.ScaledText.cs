using System.Numerics;

namespace Duxel.Core;

public readonly partial struct UiControlContext
{
    /// <summary>Draws a single line using existing glyphs with independent horizontal and vertical scale.
    /// Position is the top left after scaling. The control clip stays in screen coordinates.</summary>
    public void ScaledText(string text, UiVector2 position, UiVector2 scale, UiColor color)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (!float.IsFinite(scale.X) || !float.IsFinite(scale.Y) || scale.X < 0 || scale.Y < 0)
            throw new ArgumentOutOfRangeException(nameof(scale));
        if (scale.X > 0 && scale.Y > 0 && text.Length != 0)
            _ui.PaintScaledText(text, position, scale, color);
    }
}

public sealed partial class UiImmediateContext
{
    internal void PaintScaledText(string text, UiVector2 position, UiVector2 scale, UiColor color)
    {
        var clip = CurrentClipRect;
        if (!_builder.IsPresentationPass || clip.Width <= 0 || clip.Height <= 0)
            return;
        var local = new UiRect((clip.X - position.X) / scale.X, (clip.Y - position.Y) / scale.Y,
            clip.Width / scale.X, clip.Height / scale.Y);
        var capture = BeginInputSlotCapture();
        try
        {
            capture._SetClipRect(local);
            AddTextInternal(capture, text, default, color, local, _textSettings, _lineHeight);
            _builder.AppendScaledText(capture, position, scale, clip, _displaySize);
        }
        finally { EndInputSlotCapture(capture, false); }
    }
}

public sealed partial class UiDrawListBuilder
{
    internal void AppendScaledText(UiDrawListBuilder run, UiVector2 origin, UiVector2 scale, UiRect clip, UiVector2 display)
    {
        // Short runs stay in the current batch. Preserve painter order and the parent's masks.
        if (run._drawLists.Count != 0 || run._circleFilledPrimitives.Count != 0 || run._rectFilledPrimitives.Count != 0)
        {
            AppendTransformedWidget(run, new Matrix3x2(scale.X, 0, 0, scale.Y, origin.X, origin.Y), display, clip);
            return;
        }
        var vertices = run._vertices.AsSpan();
        foreach (ref var v in vertices)
            v = v with
            {
                Position = new(origin.X + v.Position.X * scale.X, origin.Y + v.Position.Y * scale.Y)
            };
        var commands = run._commands.AsSpan();
        foreach (ref var cmd in commands)
        {
            var r = cmd.Bounds;
            cmd = cmd with
            {
                ClipRect = clip,
                Bounds = new(origin.X + r.X * scale.X, origin.Y + r.Y * scale.Y, r.Width * scale.X, r.Height * scale.Y),
                Translation = new(cmd.Translation.X * scale.X, cmd.Translation.Y * scale.Y)
            };
        }
        Append(vertices, run._indices.AsSpan(), commands);
    }
}

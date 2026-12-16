using Duxel.Core;

namespace Duxel.LiquidGlass;

public static partial class Glass
{
    /// <summary>Pair an input with its label and submit action. The input width limits the whole row.</summary>
    public static UiWidget InputWithAction(UiWidget input, UiWidget action)
    {
        ArgumentNullException.ThrowIfNull(action);
        return input is GlassInputControl field ? field.WithAction(action)
            : throw new ArgumentException("Use a field created by Glass.Input.", nameof(input));
    }
}

internal sealed partial class GlassInputControl
{
    internal UiWidget WithAction(UiWidget action) =>
        new InputRow(this, new UiLabel(Label, this, new(Semibold: true)), action);

    // Keep the field still when an error appears. Move the actual button bounds
    // so touch, focus, accessibility and the reflected background follow it.
    private sealed class InputRow(GlassInputControl field, UiWidget label, UiWidget action)
        : UiArrangedChildrenWidget([label, field, action])
    {
        private const float Gap = 8, MessageRoom = 44;
        private static readonly UiTransitionOptions Slide = new(.25) { Curve = new(.2, .8, .2, 1) };
        private UiFloatTransition _room;
        internal override bool AllowsContentOverflow => true;

        protected override UiVector2 ArrangeChildren(UiControlContext c, Span<UiRect> layout)
        {
            var limits = c.LayoutConstraints;
            float width = Math.Min(limits.MaxWidth, field.Width);
            var space = new UiBoxConstraints(0, width, 0, limits.MaxHeight);
            var button = c.MeasureConstrained(action, space);
            bool stack = width < 448 || width - button.X - Gap < field.Height * 3;
            float editWidth = stack ? width : width - button.X - Gap;
            var edit = c.MeasureConstrained(field, space with
            {
                MaxWidth = editWidth
            });
            float inset = Math.Min(16, editWidth / 2);
            var caption = c.MeasureConstrained(label, space with
            {
                MaxWidth = editWidth - inset
            });
            float height = stack ? edit.Y + Gap + button.Y : Math.Max(edit.Y, button.Y);
            float reserve = Math.Max(MessageRoom, caption.Y + Gap);
            var size = limits.Constrain(new(width, height + 2 * reserve));
            float x = (size.X - width) / 2, y = (size.Y - height) / 2;
            float inputY = stack ? y : y + (height - edit.Y) / 2;
            layout[0] = new(x + inset, inputY - Gap - caption.Y, caption.X, caption.Y);
            layout[1] = new(x, inputY, editWidth, edit.Y);
            layout[2] = new(stack ? x + (width - button.X) / 2 : x + editWidth + Gap,
                stack ? inputY + edit.Y + Gap : y + (height - button.Y) / 2, button.X, button.Y);
            if (c.RightToLeft)
                for (int i = 0; i < layout.Length; i++)
                    layout[i] = layout[i] with
                    {
                        X = size.X - layout[i].X - layout[i].Width
                    };
            return size;
        }

        protected override void RenderArrangedChildren(UiImmediateContext ui, ReadOnlySpan<UiRect> layout, UiRect root)
        {
            var motion = new GlassMotion(new(ui), field.Style, root);
            bool stack = layout[2].Y >= layout[1].Y + layout[1].Height;
            var shift = _room.Update(stack && field._shown ? MessageRoom : 0, motion.Now,
                Slide with
                {
                    ReducedMotion = !stack || motion.Reduced
                });
            if (shift.Running)
                motion.Again();
            Span<UiRect> placed = stackalloc UiRect[3];
            layout.CopyTo(placed);
            placed[2] = GlassLens.Move(placed[2], 0, shift.Value);
            base.RenderArrangedChildren(ui, placed, root);
        }
    }
}

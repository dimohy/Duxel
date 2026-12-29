using Duxel.Core;
using static Duxel.LiquidGlass.GlassLens;

namespace Duxel.LiquidGlass;

/// <summary>Single-line input, selection, edit history, IME and autofill all use the native Duxel kernel.</summary>
internal abstract class GlassEditor : UiControlWidget, IUiLabelTarget, IUiInputPresentationData
{
    private readonly UiTextInputOwner _owner = new();
    protected readonly GlassAppearance Style;
    protected readonly string Label;
    protected readonly float Width;
    protected readonly float Height;
    protected readonly int MaxLength;
    protected readonly string Id;
    protected readonly UiBinding<string> Text;
    protected bool StartEditing;
    protected virtual bool Disabled => false;
    protected virtual bool ClearVisible => false;
    protected virtual float FontSize => Height < 40 ? 13 : Height >= 48 ? 16 : 15;
    internal override bool AllowsContentOverflow => true;

    protected GlassEditor(string label, string? name, UiBinding<string> text, float width, float height,
        int maxLength, GlassAppearance? style)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentNullException.ThrowIfNull(text);
        if (!(width > 0 && float.IsFinite(width)) || maxLength < 1)
            throw new ArgumentOutOfRangeException(nameof(width));
        Label = label;
        Id = name ?? label;
        Text = text;
        Width = width;
        Height = height;
        MaxLength = maxLength;
        Style = (style ?? GlassAppearance.Field).Validate();
    }

    protected abstract UiInputOptions EditorOptions
    {
        get;
    }
    protected abstract (float Left, float Right) Padding(UiControlContext c, UiRect field);
    protected abstract void PaintEditor(UiControlContext c, in UiInputLayout layout, in UiInputEditResult edit);
    protected abstract void SetText(string value);
    protected virtual void Before(UiImmediateContext ui)
    {
    }
    protected virtual void After(UiImmediateContext ui)
    {
    }

    private UiControlTypographyScope BeginText(UiControlContext c) =>
        c.BeginTypography<UiRegularTypeface>(FontSize, MathF.Ceiling(FontSize * 1.23f), 0);

    private float FittedHeight(UiControlContext c) => Math.Max(Height, c.TypographyLineHeight + 4);

    protected override UiVector2 MeasureContent(UiControlContext c)
    {
        using var type = BeginText(c);
        return new(Width, FittedHeight(c));
    }

    protected sealed override void RenderControl(UiImmediateContext ui)
    {
        if (Disabled)
            ui.BeginDisabled();
        try
        {
            Before(ui);
            string value = UiInputValue.Validate(Text.Value, MaxLength, false);
            var options = EditorOptions with
            {
                PresentationData = this,
                BeginEditing = StartEditing,
                ImeOwnsSearchKeys = true,
                TouchSelectionHandles = true
            };
            StartEditing = false;
            _owner.SetScrollState(this, options.ScrollState, true);
            _owner.SetLayoutObserver(options.TextLayoutState, options.OnTextLayout);
            options = options with
            {
                LayoutObserver = _owner.LayoutObserver
            };
            ui.InputText<Behavior, Presentation>(PrimaryInputId(Id), Label, ref value, MaxLength,
                Width, _owner, options, constrainLayout: true);
            After(ui);
        }
        finally { if (Disabled) ui.EndDisabled(); }
    }

    private protected override void ReleaseOwnedResources()
    {
        _owner.Dispose();
        base.ReleaseOwnedResources();
    }

    protected static void Cross(UiControlContext c, UiRect r, UiColor ink, float scale = 1)
    {
        var p = Mid(r);
        float s = Math.Min(5, r.Width * .16f) * scale;
        c.Line(new(p.X - s, p.Y - s), new(p.X + s, p.Y + s), ink, 1.8f * scale);
        c.Line(new(p.X - s, p.Y + s), new(p.X + s, p.Y - s), ink, 1.8f * scale);
    }

    protected static void PaintText(UiControlContext c, in UiInputLayout layout, in UiInputEditResult edit, UiColor ink)
    {
        var palette = MacPalette.For(c);
        // The field is a large pointer target. Only its text viewport may paint scrolled
        // glyphs, selection or IME preedit. Keep the full height for accents and the caret.
        var viewport = layout.EditingBounds with
        {
            X = layout.Content.X,
            Width = layout.Content.Width
        };
        c.PaintEditableText(layout with
        {
            Editing = viewport
        }, edit, palette.EditorPaint(ink));
    }

    private readonly struct Behavior : IUiTextInputBehavior
    {
        public static bool AccessibilityValue => true;
        public static bool AccessibilityFocus => true;
        public static UiInputEditResult Process(UiControlContext c, string id, ref string text, int maxLength, in UiInputLayout layout)
        {
            var edit = c.EditNavigableSingleLine(id, ref text, maxLength, layout);
            var field = (GlassEditor)layout.Options.PresentationData!;
            if (text != field.Text.Value)
            {
                field.SetText(text);
                string accepted = field.Text.Value;
                if (text != accepted)
                {
                    edit = c.Immediate.ReconcileInputEdit(id, accepted, edit, layout, false, text, false);
                    if (layout.Options.ObscuredText)
                        edit = edit with
                        {
                            Text = string.Empty,
                            LineLayout = null,
                            AccessibilityText = null,
                            CaretIndex = 0,
                            Selection = default
                        };
                    text = accepted;
                }
            }
            return edit;
        }
    }

    private readonly struct Presentation : IUiInputPresentation
    {
        public static UiControlTypographyScope BeginText<T>(UiControlContext c, UiInputOptions options)
            where T : IUiInputPresentation => ((GlassEditor)options.PresentationData!).BeginText(c);
        public static UiInputLayout Measure(UiControlContext c, string label, float width) =>
            new(new(width, 40), default, default, default, c.TypographyLineHeight);
        public static UiInputLayout MeasureContent(UiControlContext c, in UiInputLayout local, UiInputOptions options) =>
            Arrange(c, local, options, new(local.Size.X, ((GlassEditor)options.PresentationData!).FittedHeight(c)));
        public static UiInputLayout Arrange(UiControlContext c, in UiInputLayout local, UiInputOptions options, UiVector2 size)
        {
            var field = (GlassEditor)options.PresentationData!;
            var bounds = new UiRect(0, 0, size.X, size.Y);
            var (left, right) = field.Padding(c, bounds);
            float line = c.TypographyLineHeight;
            var text = new UiRect(left, (size.Y - line) / 2, Math.Max(0, size.X - left - right), line);
            var edit = bounds with
            {
                Width = Math.Max(0, bounds.Width - (field.ClearVisible ? size.Y : 0))
            };
            return new(size, bounds, text, default, line)
            {
                Options = options,
                Editing = edit
            };
        }
        public static void Paint(UiControlContext c, string label, in UiInputLayout layout, in UiInputEditResult edit)
            => ((GlassEditor)layout.Options.PresentationData!).PaintEditor(c, layout, edit);
    }
}

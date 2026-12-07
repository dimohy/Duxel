using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Retained Material controls built on Duxel's input, layout and drawing primitives.</summary>
public static partial class Material
{
    public static UiWidget Text(string text) => new UiText<InheritedMaterialText>(text);
    public static UiWidget Text(Func<string> text) => new UiText<Func<string>, UiGetterTextSource, InheritedMaterialText>(text);

    public static UiWidget Text(string text, float size) => Text(() => text, size);

    public static UiWidget Text(Func<string> text, float size)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (!float.IsFinite(size) || size <= 0)
            throw new ArgumentOutOfRangeException(nameof(size));
        return new ContentWidget(new UiView(ui =>
        {
            ui.PushFontSize(size);
            try { ui.Text(text()); }
            finally { ui.PopFontSize(); }
        }), context => context.MeasureText(text(), size));
    }

    private sealed class ContentWidget(IUiView view, Func<UiControlContext, UiVector2> measure) : UiWidget
    {
        protected override IUiView Build(UiBuildContext context) => view;
        protected override UiVector2 MeasureContent(UiControlContext context) => measure(context);
    }

}

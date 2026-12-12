using Duxel.Core;

namespace Duxel.Material3;

/// <summary>The indication used for keyboard focus inside a Material ripple theme.</summary>
public enum Material3RippleFocus { StateLayer, InsetRing }

/// <summary>Overrides the shared Material ripple and focus appearance for a subtree.</summary>
[UiDslOptions]
public sealed record Material3RippleOptions(bool Enabled = true, UiColor? Color = null, Material3RippleFocus? Focus = null,
    float? PressOpacity = null, float? HoverOpacity = null, float? FocusOpacity = null, float? DragOpacity = null)
{
    [UiDslOptions] public UiColor? OuterStrokeColor { get; init; }
    [UiDslOptions] public UiColor? InnerStrokeColor { get; init; }
    /// <summary>Distance from the shape boundary to the outer stroke in DIPs.</summary>
    [UiDslOptions] public float OuterStrokeInset { get; init; }
    /// <summary>Outer stroke width in DIPs. Zero draws a one-pixel stroke.</summary>
    [UiDslOptions] public float OuterStrokeWidth { get; init; } = 2;
    /// <summary>Distance from the shape boundary to the inner stroke in DIPs.</summary>
    [UiDslOptions] public float InnerStrokeInset { get; init; } = 1;
    /// <summary>Inner stroke width in DIPs. Zero draws a one-pixel stroke.</summary>
    [UiDslOptions] public float InnerStrokeWidth { get; init; } = 3;

    internal void Validate()
    {
        if (Focus is { } focus && (uint)focus > (uint)Material3RippleFocus.InsetRing)
            throw new ArgumentOutOfRangeException(nameof(Focus));
        ValidateOpacity(PressOpacity, nameof(PressOpacity));
        ValidateOpacity(HoverOpacity, nameof(HoverOpacity));
        ValidateOpacity(FocusOpacity, nameof(FocusOpacity));
        ValidateOpacity(DragOpacity, nameof(DragOpacity));
        ValidateStroke(OuterStrokeInset, nameof(OuterStrokeInset));
        ValidateStroke(OuterStrokeWidth, nameof(OuterStrokeWidth));
        ValidateStroke(InnerStrokeInset, nameof(InnerStrokeInset));
        ValidateStroke(InnerStrokeWidth, nameof(InnerStrokeWidth));
    }

    private static void ValidateOpacity(float? value, string name)
    {
        if (value is { } opacity && (!float.IsFinite(opacity) || opacity < 0 || opacity > 1))
            throw new ArgumentOutOfRangeException(name);
    }

    private static void ValidateStroke(float value, string name)
    {
        if (!float.IsFinite(value) || value < 0)
            throw new ArgumentOutOfRangeException(name);
    }
}

public static partial class Material
{
    /// <summary>Applies ripple feedback without changing layout, input, or the Material palette.</summary>
    public static UiWidget RippleTheme(UiWidget content, Material3RippleOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();
        return new RippleThemeScope(content, options);
    }

    private sealed class RippleThemeScope(UiWidget content, Material3RippleOptions options)
        : UiContainerBox<UiBoxContainerLayout, UiPlainContainerPresentation>(content)
    {
        internal override bool AllowsVisualOverflow => base.AllowsVisualOverflow || Child.AllowsVisualOverflow;

        protected override void RenderControl(UiImmediateContext ui)
        {
            using var scope = ui.BeginControlFeedbackScope(options);
            ui.RenderContainer<UiPlainContainerPresentation>(Child, GetLayout(new(ui), render: true), preserveChildOverflow: true);
        }
    }
}

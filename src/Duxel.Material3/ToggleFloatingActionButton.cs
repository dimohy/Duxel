using Duxel.Core;

namespace Duxel.Material3;

public enum Material3FloatingActionButtonSize { Regular, Medium, Large }

/// <summary>Overrides a resting or checked FAB style. A custom icon widget belongs to the button.</summary>
[UiDslOptions]
public sealed record Material3ToggleFabState(float? Size = null, float? CornerRadius = null, UiColor? ContainerColor = null,
    float? IconSize = null, UiColor? IconColor = null, Material3Symbol? Symbol = null, UiWidget? Content = null);

/// <summary>Configures the two styles and the placement of the animated surface within its input box.</summary>
[UiDslOptions]
public sealed record Material3ToggleFabOptions(Material3ToggleFabState? Unchecked = null, Material3ToggleFabState? Checked = null,
    UiAlignment? Alignment = null, float? LayoutSize = null, float IconSwitchProgress = .5f)
{
    /// <summary>Minimum reserved input size in layout units. Zero uses the configured footprint.</summary>
    [UiDslOptions]
    public float MinimumTargetSize { get; init; } = 48;

    /// <summary>Follows the animated face for input and accessibility while keeping the layout footprint.</summary>
    [UiDslOptions]
    public bool UseAnimatedTarget { get; init; }
}

/// <summary>The sampled FAB style that a C# appearance function can customize.</summary>
public readonly record struct Material3ToggleFabAppearance(float Size, float CornerRadius, UiColor ContainerColor,
    float IconSize, UiColor IconColor, Material3Symbol Symbol);

public static partial class Material
{
    /// <summary>Creates an expressive add/close toggle with a stable input box.</summary>
    public static UiWidget ToggleFloatingActionButton(string label, UiBinding<bool> checkedState,
        Material3FloatingActionButtonSize size = Material3FloatingActionButtonSize.Regular, bool reducedMotion = false)
        => CreateToggleFab(label, checkedState, size, reducedMotion, null, null);

    /// <summary>Creates a FAB whose surface and icon follow the configured unchecked and checked styles.</summary>
    public static UiWidget ToggleFloatingActionButton(string label, UiBinding<bool> checkedState, Material3ToggleFabOptions options,
        Material3FloatingActionButtonSize size = Material3FloatingActionButtonSize.Regular, bool reducedMotion = false)
    {
        ArgumentNullException.ThrowIfNull(options);
        return CreateToggleFab(label, checkedState, size, reducedMotion, options, null);
    }

    /// <summary>Uses a pure appearance function of checked progress (0 to 1). Layout uses the configured footprint.</summary>
    public static UiWidget ToggleFloatingActionButton(string label, UiBinding<bool> checkedState, Material3ToggleFabOptions options,
        Func<float, Material3ToggleFabAppearance, Material3ToggleFabAppearance> appearance,
        Material3FloatingActionButtonSize size = Material3FloatingActionButtonSize.Regular, bool reducedMotion = false)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(appearance);
        return CreateToggleFab(label, checkedState, size, reducedMotion, options, appearance);
    }

    private static UiWidget CreateToggleFab(string label, UiBinding<bool> value, Material3FloatingActionButtonSize size,
        bool reducedMotion, Material3ToggleFabOptions? options,
        Func<float, Material3ToggleFabAppearance, Material3ToggleFabAppearance>? appearance)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentNullException.ThrowIfNull(value);
        var preset = size switch
        {
            Material3FloatingActionButtonSize.Regular => (RegularFab.Size, RegularFab.Shape, RegularFab.Icon),
            Material3FloatingActionButtonSize.Medium => (MediumFab.Size, 20f, MediumFab.Icon),
            Material3FloatingActionButtonSize.Large => (LargeFab.Size, LargeFab.Shape, LargeFab.Icon),
            _ => throw new ArgumentOutOfRangeException(nameof(size))
        };
        var off = FabState.Resolve(options?.Unchecked, preset, Material3Symbol.Add);
        var on = FabState.Resolve(options?.Checked, (56, 28, 20), Material3Symbol.Close);
        var alignment = (options?.Alignment ?? new UiAlignment(1, -1)).Validate();
        var footprint = options?.LayoutSize ?? MathF.Max(off.Size, on.Size);
        var switchAt = options?.IconSwitchProgress ?? .5f;
        var minimumTargetSize = options?.MinimumTargetSize ?? FabMinimumTargetSize;
        if (!float.IsFinite(footprint) || footprint <= 0 || footprint < MathF.Max(off.Size, on.Size))
            throw new ArgumentOutOfRangeException(nameof(options), "The FAB footprint must contain both endpoint sizes.");
        if (!float.IsFinite(switchAt) || switchAt <= 0 || switchAt > 1)
            throw new ArgumentOutOfRangeException(nameof(options), "The FAB icon switches at a progress greater than 0 and at most 1.");
        if (!ValidSurfaceDimension(minimumTargetSize))
            throw new ArgumentOutOfRangeException(nameof(options), "The minimum FAB target size must be finite and nonnegative.");
        return new ToggleFabButton(label, value, off, on, alignment, footprint, minimumTargetSize, switchAt,
            options?.UseAnimatedTarget == true, appearance)
        {
            Content = new(default, IconOnly: true),
            ReducedMotion = reducedMotion
        };
    }

    private readonly record struct FabState(float Size, float Radius, float IconSize, UiColor? Fill, UiColor? Ink,
        Material3Symbol Symbol, UiWidget? Widget)
    {
        internal static FabState Resolve(Material3ToggleFabState? options, (float Size, float Radius, float Icon) preset, Material3Symbol symbol)
        {
            var state = new FabState(options?.Size ?? preset.Size, options?.CornerRadius ?? preset.Radius,
                options?.IconSize ?? preset.Icon, options?.ContainerColor, options?.IconColor, options?.Symbol ?? symbol, options?.Content);
            ValidateFabAppearance(state.Size, state.Radius, state.IconSize, state.Symbol, nameof(options));
            return state;
        }
    }

    private static void ValidateFabAppearance(float size, float radius, float iconSize, Material3Symbol symbol, string parameter)
    {
        if (!float.IsFinite(size) || size <= 0 || !float.IsFinite(radius) || radius < 0 ||
            !float.IsFinite(iconSize) || iconSize < 0 || !Enum.IsDefined(symbol))
            throw new ArgumentOutOfRangeException(parameter, "FAB appearance requires finite sizes, a nonnegative radius, and a valid symbol.");
    }

    private sealed class ToggleFabButton : MaterialPressToggle<UiReleaseButtonBehavior, ToggleFabPresentation>
    {
        private readonly FabState _off, _on;
        private readonly UiAlignment _alignment;
        private readonly float _switchAt;
        private readonly Func<float, Material3ToggleFabAppearance, Material3ToggleFabAppearance>? _appearance;
        private MaterialEffectsSpring _progress;
        private MaterialColorInterpolation _fill, _ink;
        private WeakReference<UiImmediateContext>? _sampleContext;
        private int _sampleFrame;
        private bool _sampleChecked;
        private (Material3ToggleFabAppearance Appearance, UiWidget? Icon) _sample;
        internal float Footprint { get; }
        internal float MinimumTargetSize { get; }
        internal bool UseAnimatedTarget { get; }
        internal override bool AllowsVisualOverflow => true;

        internal ToggleFabButton(string label, UiBinding<bool> value, FabState off, FabState on, UiAlignment alignment,
            float footprint, float minimumTargetSize, float switchAt, bool useAnimatedTarget,
            Func<float, Material3ToggleFabAppearance, Material3ToggleFabAppearance>? appearance)
            : base(label, value)
        {
            (_off, _on, _alignment, Footprint, MinimumTargetSize, _switchAt, _appearance) =
                (off, on, alignment, footprint, minimumTargetSize, switchAt, appearance);
            UseAnimatedTarget = useAnimatedTarget;
            if (off.Widget is { } resting)
                ValidateOwnedChild("unchecked", resting);
            if (on.Widget is { } checkedIcon && !ReferenceEquals(checkedIcon, off.Widget))
                ValidateOwnedChild("checked", checkedIcon);
            if (off.Widget is { } restingContent)
                OwnChild("unchecked", restingContent);
            if (on.Widget is { } checkedContent && !ReferenceEquals(checkedContent, off.Widget))
                OwnChild("checked", checkedContent);
        }

        private (Material3ToggleFabAppearance Appearance, UiWidget? Icon) Sample(UiControlContext context, bool isChecked)
        {
            var ui = context.Immediate;
            if (_sampleContext is { } reference && reference.TryGetTarget(out var previous) && ReferenceEquals(previous, ui))
            {
                if (_sampleFrame == context.LayoutFrame)
                    return _sample;
            }
            else
            {
                (_sampleContext ??= new(ui)).SetTarget(ui);
                _progress = default;
            }

            var theme = context.Theme;
            var colors = Material3Theme.Colors(theme);
            var now = context.TimeSeconds;
            var target = isChecked ? 1f : 0f;
            var instant = context.ReducedToggleMotion || ui.HostPrefersReducedMotion || theme.ForcedColors.HasValue;
            var progress = Math.Clamp(_progress.Advance(now, target, instant,
                Material3Theme.Spring(theme, Material3SpringRole.FastSpatial), .001, .02), 0, 1);
            var icon = progress >= _switchAt ? _on : _off;
            var frame = new Material3ToggleFabAppearance(
                Mix(_off.Size, _on.Size, progress), Mix(_off.Radius, _on.Radius, progress),
                _fill.Sample(_off.Fill ?? colors.PrimaryContainer, _on.Fill ?? colors.Primary, progress),
                Mix(_off.IconSize, _on.IconSize, progress),
                _ink.Sample(_off.Ink ?? colors.OnPrimaryContainer, _on.Ink ?? colors.OnPrimary, progress),
                icon.Symbol);
            if (_appearance is { } custom)
            {
                frame = custom(progress, frame);
                ValidateFabAppearance(frame.Size, frame.CornerRadius, frame.IconSize, frame.Symbol, "appearance");
            }
            (_sampleFrame, _sampleChecked) = (context.LayoutFrame, isChecked);
            return _sample = (frame, icon.Widget);
        }

        private UiRect Face(UiControlContext context, UiRect allocation, float naturalSize)
        {
            allocation = CenterFabFace(allocation, new(Footprint, Footprint), InteractiveLayoutSize(context, MinimumTargetSize));
            var size = MathF.Min(naturalSize, MathF.Min(allocation.Width, allocation.Height));
            var alignX = context.RightToLeft ? -_alignment.X : _alignment.X;
            return new(allocation.X + (allocation.Width - size) * (1 + alignX) * .5f,
                allocation.Y + (allocation.Height - size) * (1 + _alignment.Y) * .5f, size, size);
        }

        internal UiRect AnimatedTarget(UiControlContext context, UiRect allocation, bool isChecked)
        {
            var surface = Face(context, allocation, Sample(context, isChecked).Appearance.Size);
            var minimum = InteractiveLayoutSize(context, MinimumTargetSize);
            var width = MathF.Min(allocation.Width, MathF.Max(surface.Width, minimum));
            var height = MathF.Min(allocation.Height, MathF.Max(surface.Height, minimum));
            // Subtract sizes before adding a fractional origin. (x + width) - width can round below x.
            return new(Math.Clamp(surface.X - (width - surface.Width) * .5f, allocation.X, allocation.X + (allocation.Width - width)),
                Math.Clamp(surface.Y - (height - surface.Height) * .5f, allocation.Y, allocation.Y + (allocation.Height - height)),
                width, height);
        }

        internal void Paint(UiControlContext context, UiRect allocation, UiButtonInteraction interaction, bool isChecked)
        {
            var ui = context.Immediate;
            var (frame, icon) = Sample(context, isChecked);
            if (!_progress.Settled || _sampleChecked != isChecked)
                ui.RequestFrameAt(context.TimeSeconds + UiTransitionOptions.DefaultFrameIntervalSeconds);
            if (!context.IsPresentationPass || allocation.Width <= 0 || allocation.Height <= 0)
                return;

            var theme = context.Theme;
            var colors = Material3Theme.Colors(theme);
            var surface = Face(context, allocation, frame.Size);
            var radius = MathF.Min(surface.Width * .5f, frame.CornerRadius);
            var fill = frame.ContainerColor;
            var ink = frame.IconColor;
            var outline = 0f;
            if (theme.ForcedColors is { } forced)
            {
                fill = isChecked && context.IsEnabled ? forced.Highlight : forced.ButtonFace;
                ink = !context.IsEnabled ? forced.GrayText : isChecked ? forced.HighlightText : forced.ButtonText;
                outline = 1;
            }
            else if (!context.IsEnabled)
            {
                fill = Material3Theme.WithOpacity(colors.OnSurface, .12f);
                ink = Material3Theme.WithOpacity(colors.OnSurface, .38f);
            }
            if (context.IsEnabled && !theme.ForcedColors.HasValue)
                context.SoftBoxShadow(FabRestingShadow, surface, radius);
            using var clip = context.Clip(allocation);
            context.Frame(surface, fill, ink, radius, outline);
            PaintOwnedRipple(context, surface, radius, ink, interaction, pressRadius: _off.Size * .70710678f);

            var iconSize = MathF.Min(surface.Width, frame.IconSize);
            if (iconSize > 0)
            {
                var inset = (surface.Width - iconSize) * .5f;
                var iconBounds = new UiRect(surface.X + inset, surface.Y + inset, iconSize, iconSize);
                if (icon is { } widget)
                {
                    using var shape = radius > 0 ? context.RoundedClip(surface, radius) : default;
                    UiMenuSlotLayout.RenderWidget(context, widget, iconBounds, ink);
                }
                else
                    Symbol(frame.Symbol).Paint(context, iconBounds, ink, interaction);
            }
            if (interaction.FocusVisible && theme.ForcedColors.HasValue)
                context.FocusOutline(surface, radius, ink);
        }

        private static float Mix(float from, float to, float progress)
            => (float)(from + ((double)to - from) * progress);

    }

    private readonly struct ToggleFabPresentation : IUiTogglePresentation
    {
        public static bool CanRetainMeasurement => true;
        public static UiAccessibilityRole AccessibilityRole => UiAccessibilityRole.Button;

        public static UiToggleLayout Measure(UiControlContext context, UiVector2 textSize, bool hasLabel)
        {
            var owner = (ToggleFabButton)context.PaintOwner!;
            var size = MathF.Max(owner.Footprint, InteractiveLayoutSize(context, owner.MinimumTargetSize));
            return new(new(size, size), default, default);
        }

        public static UiToggleLayout Arrange(UiControlContext context, UiToggleLayout layout, UiVector2 allocatedSize)
            => layout with { Size = allocatedSize };

        public static UiRect InputBounds(UiControlContext context, UiRect allocation, bool? value)
        {
            var owner = (ToggleFabButton)context.PaintOwner!;
            return owner.UseAnimatedTarget ? owner.AnimatedTarget(context, allocation, value == true) : allocation;
        }

        public static void Paint(UiControlContext context, string text, UiVector2 textSize, UiRect bounds,
            UiToggleLayout layout, UiButtonInteraction interaction, bool? value)
            => ((ToggleFabButton)context.PaintOwner!).Paint(context, bounds, interaction, value == true);
    }
}

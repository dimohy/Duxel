using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Content description and color treatment for a standalone Material icon.</summary>
[UiDslOptions]
public sealed record Material3IconOptions(string? ContentDescription = null, UiColor? Tint = null,
    bool PreserveSourceColors = false)
{
    /// <summary>Reads an optional live tint each time the icon is drawn.</summary>
    [UiDslOptions] public Func<UiColor>? TintProvider { get; init; }
}

public static partial class Material
{
    private static readonly Material3IconOptions DefaultIconOptions = new();
    private static readonly UiColor UnmodifiedArtwork = new(255, 255, 255);
    private static readonly UiColor UnmodifiedSymbol = new(0, 0, 0);

    public static UiWidget Icon(Material3Symbol symbol, float size = 24) => Icon(symbol, DefaultIconOptions, size);
    /// <summary>A dropdown's trailing symbol, sized to 20 DIP in standard mode and 24 DIP in precision mode.</summary>
    public static UiWidget DropdownMenuTrailingIcon(Material3Symbol symbol, Material3IconOptions? options = null)
        => CreateIcon(Symbol(symbol), options ?? DefaultIconOptions, new(20, 20), intrinsicSize: null, isSymbol: true, menuTrailing: true);
    public static UiWidget Icon(UiMenuIcon icon, float size = 24) => Icon(icon, DefaultIconOptions, size);
    public static UiWidget Icon(Material3Symbol symbol, Material3IconOptions options, float size = 24)
        => CreateIcon(Symbol(symbol), options, SquareIcon(size), intrinsicSize: null, isSymbol: true);

    public static UiWidget Icon(UiMenuIcon icon, Material3IconOptions options, float size = 24)
        => CreateIcon(icon, options, SquareIcon(size), intrinsicSize: null, isSymbol: false);

    /// <summary>Fits a compiled painter to its own dimensions or to an explicit square viewport.</summary>
    public static UiWidget Icon(UiMenuIcon icon, UiVector2 intrinsicSize, Material3IconOptions? options = null, float? size = null)
    {
        ValidateIconSize(intrinsicSize.X);
        ValidateIconSize(intrinsicSize.Y);
        return CreateIcon(icon, options ?? DefaultIconOptions, size is { } side ? SquareIcon(side) : intrinsicSize,
            intrinsicSize, isSymbol: false);
    }

    private static UiWidget CreateIcon(UiMenuIcon icon, Material3IconOptions options, UiVector2 size,
        UiVector2? intrinsicSize, bool isSymbol, bool menuTrailing = false)
    {
        if (icon.IsEmpty)
            throw new ArgumentException("An icon is required.", nameof(icon));
        ValidateIconColors(options);
        return new MaterialIcon(icon, size, options, intrinsicSize, isSymbol, menuTrailing) { AccessibleName = options.ContentDescription };
    }

    /// <summary>Fits a bitmap icon to its intrinsic size, or to an explicit square viewport.</summary>
    public static UiWidget Icon(UiImageSource source, Material3IconOptions? options = null, float? size = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        options ??= DefaultIconOptions;
        ValidateIconColors(options);
        if (size.HasValue)
            ValidateIconSize(size.Value);
        return new MaterialBitmapIcon(source, options)
        {
            AccessibleName = options.ContentDescription,
            Size = size is { } side ? new(side, side) : default,
            Fit = UiImageFit.Contain,
        };
    }

    /// <summary>Draws a retained SVG and borrows its document until the widget is disposed.</summary>
    public static UiWidget Icon(IUiGpuSvgDocument document, Material3IconOptions? options = null, float? size = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        options ??= DefaultIconOptions;
        ValidateIconColors(options);
        if (size.HasValue)
            ValidateIconSize(size.Value);
        return new MaterialSvgIcon(document, options)
        {
            AccessibleName = options.ContentDescription,
            Size = size is { } side ? new(side, side) : default,
        };
    }

    /// <summary>Loads a bitmap from a file before rendering. This overload is available in YAML.</summary>
    public static UiWidget Icon(string path, Material3IconOptions? options = null, float? size = null)
        => Icon(UiImageSource.LoadFromFile(path), options, size);

    private static void ValidateIconSize(float size)
    {
        if (!float.IsFinite(size) || size <= 0)
            throw new ArgumentOutOfRangeException(nameof(size));
    }

    private static UiVector2 SquareIcon(float size)
    {
        ValidateIconSize(size);
        return new(size, size);
    }

    private static void ValidateIconColors(Material3IconOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (options.PreserveSourceColors && (options.Tint.HasValue || options.TintProvider is not null))
            throw new ArgumentException("Preserving source colors and applying a tint are mutually exclusive.", nameof(options));
    }

    private static UiColor ResolveIconTint(UiImmediateContext ui, Material3IconOptions options, UiColor? explicitColor = null)
    {
        var theme = ui.ButtonTheme;
        var inherited = ui.TextDefaults.Color;
        return theme.ForcedColors is { } forced
            ? inherited ?? forced.CanvasText
            : explicitColor ?? options.TintProvider?.Invoke() ?? options.Tint ?? inherited ?? theme.Text;
    }

    private sealed class MaterialIcon(UiMenuIcon icon, UiVector2 size, Material3IconOptions options,
        UiVector2? intrinsicSize, bool isSymbol, bool menuTrailing) : UiIcon(icon, size, default)
    {
        private readonly UiPaintGroup? _tintGroup = isSymbol || options.PreserveSourceColors ? null : new();

        protected override UiVector2 MeasureContent(UiControlContext context)
            => context.ConstrainToLayout(ResolveSize(context));

        private UiVector2 ResolveSize(UiControlContext context)
            => menuTrailing && Material3Theme.UsesPrecisionPointerSizing(context) ? new(24, 24) : Size;

        protected override void RenderControl(UiImmediateContext ui)
        {
            var tint = options.PreserveSourceColors ? (isSymbol ? UnmodifiedSymbol : UnmodifiedArtwork) : ResolveIconTint(ui, options,
                Color != default ? Color : ThemeTint?.Invoke(ui.ButtonTheme));
            var bounds = ui.RenderIcon(Icon, HoverIcon, ResolveSize(new(ui)), tint, intrinsicSize, _tintGroup);
            if (AccessibleName is { Length: > 0 } name)
                ui.ExposeImageAccessibility(PrimaryInputId(name), name, bounds);
        }

        protected override void OnDispose()
        {
            _tintGroup?.Dispose();
            base.OnDispose();
        }
    }

    private sealed class MaterialBitmapIcon(UiImageSource source, Material3IconOptions options) : UiImage(source)
    {
        protected override void RenderControl(UiImmediateContext ui)
        {
            var tint = options.PreserveSourceColors ? UnmodifiedArtwork : ResolveIconTint(ui, options);
            var bounds = ui.RenderImage(this, tint, tintFromTextureAlpha: !options.PreserveSourceColors);
            if (AccessibleName is { Length: > 0 } name)
                ui.ExposeImageAccessibility(PrimaryInputId(name), name, bounds);
        }
    }

    private sealed class MaterialSvgIcon(IUiGpuSvgDocument document, Material3IconOptions options) : UiSvg(document)
    {
        protected override void RenderControl(UiImmediateContext ui)
        {
            var tint = options.PreserveSourceColors ? UnmodifiedArtwork : ResolveIconTint(ui, options);
            ui.RenderSvg(this, tint, tintFromTextureAlpha: !options.PreserveSourceColors, contain: true);
        }
    }
}

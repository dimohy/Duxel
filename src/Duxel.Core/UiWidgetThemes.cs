using System.ComponentModel;

namespace Duxel.Core;

/// <summary>Identifies a public static theme descriptor for the consuming application's source generator.</summary>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public sealed class UiWidgetThemeExportAttribute(Type declaringType, string propertyName, int order = 0) : Attribute
{
    public Type DeclaringType { get; } = declaringType;
    public string PropertyName { get; } = propertyName;
    public int Order { get; } = order;
}

/// <summary>A design supplied by an optional package. Styles are built only when selected.</summary>
public sealed class UiWidgetThemeInfo
{
    private readonly Func<UiSystemColorScheme, UiSystemAppearance, UiCompiledDesign> _create;

    public UiWidgetThemeInfo(string name, bool isPlatformDefault,
        Func<UiSystemColorScheme, UiSystemAppearance, UiCompiledDesign> create)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(create);
        Name = name;
        IsPlatformDefault = isPlatformDefault;
        _create = create;
    }

    public string Name { get; }
    public bool IsPlatformDefault { get; }

    public UiCompiledDesign Compile(UiSystemColorScheme scheme = UiSystemColorScheme.Light,
        UiSystemAppearance appearance = default)
    {
        var design = _create(scheme, appearance);
        if (design.Theme.WidgetSet is null)
            throw new InvalidOperationException($"The {Name} design has no widget set.");
        return design;
    }
}

public static partial class Widget
{
    private static IReadOnlyList<UiWidgetThemeInfo>? _themes;

    /// <summary>Only the packages referenced by the entry project are registered. No runtime assembly scanning.</summary>
    public static IReadOnlyList<UiWidgetThemeInfo> Themes => Volatile.Read(ref _themes) ?? Array.Empty<UiWidgetThemeInfo>();

    /// <summary>The platform's preferred design, or the first included design when the preferred one is absent.</summary>
    public static UiWidgetThemeInfo DefaultTheme
    {
        get
        {
            var themes = Themes;
            if (themes.Count == 0)
                throw new InvalidOperationException("Reference a Duxel widget theme package in the application project.");
            for (int i = 0; i < themes.Count; i++)
                if (themes[i].IsPlatformDefault) return themes[i];
            return themes[0];
        }
    }

    public static UiWidgetThemeInfo GetTheme(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        var themes = Themes;
        for (int i = 0; i < themes.Count; i++)
            if (StringComparer.Ordinal.Equals(themes[i].Name, name)) return themes[i];
        throw new ArgumentException($"Widget theme '{name}' is not referenced by this application.", nameof(name));
    }

    /// <summary>Called once by the generated application bootstrap. Use a local provider to change a view's design.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public static void RegisterThemes(params UiWidgetThemeInfo[] themes)
    {
        ArgumentNullException.ThrowIfNull(themes);
        if (themes.Length == 0)
            throw new ArgumentException("At least one theme is required.", nameof(themes));
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var theme in themes)
        {
            ArgumentNullException.ThrowIfNull(theme);
            if (!names.Add(theme.Name))
                throw new ArgumentException($"Duplicate widget theme '{theme.Name}'.", nameof(themes));
        }
        if (Interlocked.CompareExchange(ref _themes, Array.AsReadOnly(themes.ToArray()), null) is not null)
            throw new InvalidOperationException("The application has already registered its widget themes.");
    }
}

using Duxel.Core;

namespace Duxel.LiquidGlass;

public enum GlassSize
{
    Small, Medium, Large, ExtraLarge
}
public enum GlassBend
{
    Edge, Radial, Bezel
}
public enum GlassMaterial
{
    Clear, Tinted
}
public enum GlassTempo
{
    Default, Quick
}
public enum GlassSide
{
    Auto, Bottom, Top, Left, Right, Center
}
public enum GlassAlignment
{
    Start, Center, End
}
public enum GlassIconPosition
{
    Start, End
}

/// <summary>Additional rim, reflection and lens settings shared by the clear glass controls.
/// The outline is drawn over the inner border. Colour alpha is part of each UiColor.</summary>
[UiDslOptions]
public sealed record GlassOptics(
    UiColor? Outline = null, float OutlineWidth = 1, UiColor? DarkOutline = null, float? DarkTint = null,
    float ClearBlur = .35f, float ClearBlurEdge = 2.2f, float Zoom = 1, float RimShine = 0,
    float Rim = 1, float RimWidth = 1, float Bevel = 1, float Fresnel = 1, float Inner = 1,
    float Reflection = 1, float Caustic = 1, float Mirror = 1, bool CursorLight = true)
{
    internal static readonly GlassOptics Default = new();

    internal void Validate()
    {
        static void Check(float n, string name, float max = float.MaxValue, float min = 0)
        {
            if (!(n >= min && n <= max))
                throw new ArgumentOutOfRangeException(name);
        }
        Check(OutlineWidth, nameof(OutlineWidth));
        Check(DarkTint ?? 0, nameof(DarkTint), 1);
        Check(ClearBlur, nameof(ClearBlur));
        Check(ClearBlurEdge, nameof(ClearBlurEdge));
        Check(Zoom, nameof(Zoom), 8, .25f);
        Check(RimShine, nameof(RimShine), 1);
        Check(Rim, nameof(Rim));
        Check(RimWidth, nameof(RimWidth));
        Check(Bevel, nameof(Bevel), min: .05f);
        Check(Fresnel, nameof(Fresnel));
        Check(Inner, nameof(Inner));
        Check(Reflection, nameof(Reflection));
        Check(Caustic, nameof(Caustic));
        Check(Mirror, nameof(Mirror));
    }
}

/// <summary>All lengths are logical pixels. A null tint color adapts to the surrounding theme.</summary>
[UiDslOptions]
public sealed record GlassAppearance(
    GlassMaterial Material = GlassMaterial.Clear, float Tint = .6f, UiColor? Color = null,
    float Blur = 0, float? Refraction = null, float Magnify = 0, float? Dispersion = null,
    float Saturation = 1, float Light = 1, float Shadow = 1, float? Radius = null,
    UiColor? Border = null, float BorderWidth = 1, UiColor? Foreground = null,
    bool PointerLight = true, bool ReducedMotion = false, GlassTempo? Tempo = null,
    GlassBend Bend = GlassBend.Edge, float? BendDepth = null, float BendCurve = 1.6f,
    float FrostMix = 1, float FrostEdge = 1, UiColor? DarkBorder = null, UiColor? DarkColor = null,
    GlassOptics? Optics = null)
{
    internal float RefractionScale => Refraction ?? (Bend == GlassBend.Bezel ? 2 : 1);
    internal float ColorSpread => Dispersion ?? (Bend == GlassBend.Bezel ? .6f : .12f);
    public float? RimLight
    {
        get; init;
    }
    public float ShadowSoftness { get; init; } = 1;
    public float ShadowOffset { get; init; } = 1;
    public bool ShadowFlush
    {
        get; init;
    }
    internal bool CommandBezel { get; init; }
    internal float OutlineShade
    {
        get; init;
    }

    internal static readonly GlassAppearance Default = new();
    internal static readonly GlassAppearance Field = new(Tint: .74f, Blur: 3.5f, Saturation: 2,
        Light: .25f, Shadow: 1.74f, Border: new(0, 0, 0, 33), BorderWidth: .85f)
    {
        RimLight = .75f,
        ShadowSoftness = 4.17f,
        ShadowOffset = 1.82f,
        ShadowFlush = true
    };
    internal static readonly GlassAppearance Pane = new(
        Blur: 10.25f, FrostMix: .89f, FrostEdge: 1.15f, Dispersion: 0, Saturation: 1.5f, Light: 0,
        Border: new(0, 0, 0, 20), DarkBorder: new(255, 255, 255, 201), BorderWidth: .3f,
        Bend: GlassBend.Radial, BendDepth: .7f, BendCurve: 12);

    internal GlassAppearance Validate()
    {
        static void Range(float value, string name, float max = float.MaxValue)
        {
            if (!(value >= 0 && value <= max))
                throw new ArgumentOutOfRangeException(name);
        }
        Range(Tint, nameof(Tint), 1);
        Range(Blur, nameof(Blur));
        Range(FrostMix, nameof(FrostMix), 1);
        if (FrostEdge is not (>= .05f and <= float.MaxValue) || !float.IsFinite(Blur * FrostEdge))
            throw new ArgumentOutOfRangeException(nameof(FrostEdge));
        Optics?.Validate();
        if (Bend == GlassBend.Bezel)
        {
            if (!float.IsFinite(RefractionScale))
                throw new ArgumentOutOfRangeException(nameof(Refraction));
            Range(BendDepth ?? 0, nameof(BendDepth), 1);
        }
        else
        {
            Range(RefractionScale, nameof(Refraction));
            if ((BendDepth ?? 1) is not (> 0 and <= float.MaxValue))
                throw new ArgumentOutOfRangeException(nameof(BendDepth));
        }
        Range(Magnify, nameof(Magnify));
        Range(ColorSpread, nameof(Dispersion));
        Range(Saturation, nameof(Saturation));
        Range(Light, nameof(Light), 3);
        Range(Shadow, nameof(Shadow));
        Range(RimLight ?? Light, nameof(RimLight), 3);
        Range(ShadowSoftness, nameof(ShadowSoftness));
        Range(ShadowOffset, nameof(ShadowOffset));
        Range(Radius ?? 0, nameof(Radius));
        Range(BorderWidth, nameof(BorderWidth));
        if (BendCurve is not (> 0 and <= float.MaxValue))
            throw new ArgumentOutOfRangeException(nameof(BendCurve));
        return this;
    }
}

public static partial class Glass
{
    /// <summary>The default tempo for controls that do not supply their own.</summary>
    public static GlassTempo Tempo
    {
        get; set;
    }

    internal static float Height(GlassSize size) => size switch
    {
        GlassSize.Small => 32,
        GlassSize.Medium => 40,
        GlassSize.Large => 48,
        GlassSize.ExtraLarge => 64,
        _ => throw new ArgumentOutOfRangeException(nameof(size))
    };
}

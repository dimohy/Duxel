namespace Duxel.Core;

// Pinned Fluent typography source: artifacts/fluent-typography-2026-11-05/typographyStyles.ts.

public readonly struct UiFluentType100:IUiTypographyMetrics
{
    public static bool CanRetainMeasurement => true;
    public static float FontSize=>10;
    public static float LineHeight=>14;
}

public readonly struct UiFluentType200:IUiTypographyMetrics
{
    public static bool CanRetainMeasurement => true;
    public static float FontSize=>12;
    public static float LineHeight=>16;
}

public readonly struct UiFluentType300:IUiTypographyMetrics
{
    public static bool CanRetainMeasurement => true;
    public static float FontSize=>14;
    public static float LineHeight=>20;
}

public readonly struct UiFluentType400:IUiTypographyMetrics
{
    public static bool CanRetainMeasurement => true;
    public static float FontSize=>16;
    public static float LineHeight=>22;
}

public readonly struct UiFluentType500:IUiTypographyMetrics
{
    public static bool CanRetainMeasurement => true;
    public static float FontSize=>20;
    public static float LineHeight=>28;
}

public readonly struct UiFluentType600:IUiTypographyMetrics
{
    public static bool CanRetainMeasurement => true;
    public static float FontSize=>24;
    public static float LineHeight=>32;
}

public readonly struct UiFluentType700:IUiTypographyMetrics
{
    public static bool CanRetainMeasurement => true;
    public static float FontSize=>28;
    public static float LineHeight=>36;
}

public readonly struct UiFluentType800:IUiTypographyMetrics
{
    public static bool CanRetainMeasurement => true;
    public static float FontSize=>32;
    public static float LineHeight=>40;
}

public readonly struct UiFluentType900:IUiTypographyMetrics
{
    public static bool CanRetainMeasurement => true;
    public static float FontSize=>40;
    public static float LineHeight=>52;
}

public readonly struct UiFluentType1000:IUiTypographyMetrics
{
    public static bool CanRetainMeasurement => true;
    public static float FontSize=>68;
    public static float LineHeight=>92;
}










[UiWidgetStyle(typeof(UiText<,,>),typeof(Func<string>),typeof(UiGetterTextSource),typeof(UiFluentTypographyPresentation<UiRegularTypeface,UiFluentType200>))]
[UiComponent("Caption1",UiComponentExposure.Fluent)]
public partial class UiFluentDynamicCaption1;











[UiWidgetStyle(typeof(UiText<,,>),typeof(string),typeof(UiStaticTextSource),typeof(UiFluentTypographyPresentation<UiSemiboldTypeface,UiFluentType400>))]
[UiComponent("Subtitle2",UiComponentExposure.Fluent)]
public partial class UiFluentSubtitle2;

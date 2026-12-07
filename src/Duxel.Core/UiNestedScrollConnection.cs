namespace Duxel.Core;

/// <summary>Input that produced a nested scroll delta.</summary>
public enum UiNestedScrollSource { Drag, Fling, Wheel }

/// <summary>Consumes part of a nested scroll delta or release velocity along the physical scroll axis.</summary>
/// <remarks>Positive scroll moves viewport content left or up. Return zero or a signed portion of the available input.</remarks>
public interface IUiNestedScrollConnection
{
    /// <summary>Offers movement before the child scrolls, from the outermost connection inward.</summary>
    double OnPreScroll(UiScrollAxis axis, UiNestedScrollSource source, double available) => 0;

    /// <summary>Reports movement already used by the child and the current route, and offers the remainder outward.</summary>
    double OnPostScroll(UiScrollAxis axis, UiNestedScrollSource source, double consumed, double available) => 0;

    /// <summary>Offers release velocity in logical units per second, from the outermost connection inward.</summary>
    double OnPreFling(UiScrollAxis axis, double availableVelocity) => 0;

    /// <summary>Reports velocity used by the child and offers the velocity remaining at its edge, from inner to outer.</summary>
    double OnPostFling(UiScrollAxis axis, double consumedVelocity, double availableVelocity) => 0;
}

internal static class UiNestedScrollConsumption
{
    internal static double Before(this IUiNestedScrollConnection? connection, UiScrollAxis axis, UiNestedScrollSource source, double available)
        => connection is null || available == 0 ? 0 : Within(available, connection.OnPreScroll(axis, source, available));

    internal static double After(this IUiNestedScrollConnection? connection, UiScrollAxis axis, UiNestedScrollSource source,
        double consumed, double available)
        => connection is null || consumed == 0 && available == 0 ? 0 : Within(available, connection.OnPostScroll(axis, source, consumed, available));

    internal static double BeforeFling(this IUiNestedScrollConnection? connection, UiScrollAxis axis, double available)
        => connection is null || available == 0 ? 0 : Within(available, connection.OnPreFling(axis, available));

    internal static double AfterFling(this IUiNestedScrollConnection? connection, UiScrollAxis axis, double consumed, double available)
        => connection is null ? 0 : Within(available, connection.OnPostFling(axis, consumed, available));

    internal static double Within(double available, double consumed)
    {
        if (!double.IsFinite(consumed))
            throw new InvalidOperationException("A nested scroll callback must return a finite value.");
        return Math.Clamp(consumed, Math.Min(available, 0), Math.Max(available, 0));
    }
}

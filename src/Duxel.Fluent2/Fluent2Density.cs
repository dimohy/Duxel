using Duxel.Core;

namespace Duxel.Fluent2;

/// <summary>Opt-in sizes in logical units for a Fluent 2 desktop workspace.</summary>
public sealed class Fluent2Density
{
    public static Fluent2Density Standard { get; } = new(false);
    public static Fluent2Density Compact { get; } = new(true);

    private Fluent2Density(bool compact) => IsCompact = compact;

    public bool IsCompact { get; }
    public int WindowPadding => IsCompact ? 8 : 16;
    public int Gutter => IsCompact ? 8 : 12;
    public int Command => IsCompact ? 28 : 36;
    public int CommandGap => IsCompact ? 4 : 6;
    public int InputHeight => IsCompact ? 24 : 32;
    public int ToolbarHeight => IsCompact ? 40 : 56;
    public int HeaderHeight => IsCompact ? 32 : 40;
    public int RowHeight => IsCompact ? 26 : 34;
    public int RowTextSize => IsCompact ? 12 : 14;
    public int TreeIndent => IsCompact ? 14 : 20;
    public UiTreeSize TreeSize => IsCompact ? UiTreeSize.Small : UiTreeSize.Medium;
    public UiSearchBoxSize SearchBoxSize => IsCompact ? UiSearchBoxSize.Small : UiSearchBoxSize.Medium;
    public UiDropdownSize DropdownSize => IsCompact ? UiDropdownSize.Small : UiDropdownSize.Medium;

    /// <summary>Independent commands with space for hover, focus and selected backgrounds.</summary>
    public UiToolbarOptions Toolbar => new(IsCompact ? UiToolbarSize.Small : UiToolbarSize.Medium)
    {
        Spacing = CommandGap
    };

    /// <summary>Applies the density to a design without changing its colors, control skins or text scale.</summary>
    public UiCompiledDesign Apply(UiCompiledDesign design) => design with
    {
        Style = design.Style with
        {
            WindowPadding = new(WindowPadding, WindowPadding),
            ItemSpacing = new(Gutter, Gutter),
            TreeIndent = TreeIndent
        }
    };

    /// <summary>
    /// Starts an immediate-mode root layout. Call once before placing the first control.
    /// Use edgeToEdge for a full-width command or status bar, then inset its content once.
    /// </summary>
    public void BeginRoot(UiImmediateContext ui, bool edgeToEdge = false)
    {
        ArgumentNullException.ThrowIfNull(ui);
        ui.EnableRootViewportContentLayout(contentPadding: edgeToEdge ? 0 : WindowPadding);
    }
}

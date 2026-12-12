using System.Text.Json;

internal static unsafe partial class AtSpiProbe
{
    internal static void RunOwnedMenu(uint parentPid, string output, string selectionFile)
    {
        if (File.Exists(output))
            throw new IOException("Use a fresh native menu result path.");
        if (atspi_init() != 0)
            throw new InvalidOperationException("The independent AT-SPI menu client could not initialize.");
        atspi_set_timeout(2000, 2000);
        try
        {
            using var app = OwnedApplication(parentPid);
            atspi_accessible_set_cache_mask(app.Value, 0);
            using var window = Child(app.Value, 0);
            var checks = new List<string>();
            VerifyOwnedMenu(window.Value, "Open outside menu", "toggle", "Second action",
                () => File.Exists(selectionFile) && File.ReadAllText(selectionFile) == "Second action", checks);
            File.WriteAllText(output, JsonSerializer.Serialize(new LinuxChecksResult(
                System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription, "owned-menu", checks.Count, checks),
                LinuxProbeResultsJson.Default.LinuxChecksResult));
        }
        finally { atspi_exit(); }
    }

    private static void VerifyOwnedMenu(nint window, string trigger, string openAction, string choice,
        Func<bool> selectionChanged, List<string> checks)
    {
        const int menuItem = 35;
        NativeObject? pendingOpener = null;
        Wait(() =>
        {
            atspi_accessible_clear_cache(window);
            return (pendingOpener = Find(window, element => Name(element) == trigger)) is not null;
        }, "the native menu trigger");
        using var opener = pendingOpener!;
        Reveal(opener);
        InvokeNamed(opener, openAction);

        NativeObject? FindChoice() => Find(window, element => Name(element) == choice && Role(element) == menuItem);
        NativeObject? found = null;
        Wait(() =>
        {
            using var option = FindChoice();
            if (option is null || !IsShowing(option))
                return false;
            found = new(g_object_ref(option.Value));
            return true;
        }, "the menu item in the shown native popup");
        using var row = found!;
        using var component = new NativeObject(atspi_accessible_get_component_iface(window));
        Wait(() =>
        {
            var owner = ComponentBox(window, coordinates: 0);
            var screen = ComponentBox(row.Value, coordinates: 0);
            var local = ComponentBox(row.Value, coordinates: 1);
            var outside = Math.Max(owner.X + owner.Width + 2, screen.X + screen.Width / 2);
            if (outside >= screen.X + screen.Width || screen.Height <= 0 ||
                screen.X != owner.X + local.X || screen.Y != owner.Y + local.Y ||
                screen.Width != local.Width || screen.Height != local.Height)
                return false;
            // The native menu can publish another animation frame between the two
            // bounds queries and the point query. Require one matching observation.
            nint error = 0;
            var hitPointer = atspi_component_get_accessible_at_point(component.Value, outside, screen.Y + screen.Height / 2, 0, &error);
            Error(ref error);
            if (hitPointer == 0)
                return false;
            using var hit = new NativeObject(hitPointer);
            return Name(hit.Value) == choice && Role(hit.Value) == menuItem;
        }, "matching screen and window bounds and a hit on the outside menu item");
        checks.Add("AT-SPI exposes the shown menu item beyond the owner's client area.");
        checks.Add("The owner resolves an AT-SPI screen hit to that outside menu item.");

        InvokeNamed(row, "click");
        Wait(() =>
        {
            try
            {
                if (!selectionChanged())
                    return false;
                atspi_accessible_clear_cache(window);
                using var remaining = FindChoice();
                return remaining is null;
            }
            catch (InvalidOperationException queryError) when (queryError.Message is
                "Independent AT-SPI call failed: The application no longer exists")
            {
                // The popup subtree can retire while libatspi enumerates it.
                return false;
            }
        }, "selection and dismissal through AT-SPI");
        checks.Add("The AT-SPI menu action changes the selected value and removes the dismissed popup.");
    }
}

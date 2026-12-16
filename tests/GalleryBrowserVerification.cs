using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using Duxel.Browser;
using Duxel.Core;

// Linked only by the instrumented Gallery. BrowserApp does not create an
// accessibility snapshot for each game and screen running on the web.
internal static partial class GallerySite
{
    private static readonly UiAccessibilityTree Tree = new();

    static partial void AttachVerification(UiContext context) => context.SetAccessibilityTree(Tree);

    [UnmanagedCallersOnly(EntryPoint = "duxel_GallerySite_Pages")]
    private static void NativePages()
    {
        try { BrowserBridge.ReturnText(Pages()); }
        catch (Exception error) { BrowserBridge.Report(error); }
    }

    [UnmanagedCallersOnly(EntryPoint = "duxel_GallerySite_Selection")]
    private static void NativeSelection()
    {
        try { BrowserBridge.ReturnText(Selection()); }
        catch (Exception error) { BrowserBridge.Report(error); }
    }

    [UnmanagedCallersOnly(EntryPoint = "duxel_GallerySite_Select")]
    private static void NativeSelect()
    {
        try { Select(BrowserBridge.Argument()); }
        catch (Exception error) { BrowserBridge.Report(error); }
    }

    [UnmanagedCallersOnly(EntryPoint = "duxel_GallerySite_Semantics")]
    private static void NativeSemantics()
    {
        try { BrowserBridge.ReturnText(Semantics()); }
        catch (Exception error) { BrowserBridge.Report(error); }
    }

    // A snapshot is built only on demand. Do not expose the contents of password fields.
    internal static string Semantics()
    {
        using var bytes = new MemoryStream();
        using (var json = new Utf8JsonWriter(bytes))
        {
            json.WriteStartArray();
            foreach (var element in Tree.CaptureSnapshot().Elements)
            {
                var node = element.Node;
                if (node.Offscreen) continue;
                json.WriteStartObject();
                json.WriteString("role", node.Role.ToString());
                json.WriteString("name", node.Name);
                if (!node.IsPassword) json.WriteString("value", node.Value);
                json.WriteBoolean("focus", node.Focused);
                json.WriteBoolean("enabled", node.Enabled);
                if (node.Selected is { } selected) json.WriteBoolean("selected", selected);
                if (node.Checked is { } check) json.WriteBoolean("checked", check);
                if (node.Expansion is { } expansion) json.WriteString("expansion", expansion.ToString());
                if (!node.IsPassword && node.Range is { } range) json.WriteNumber("range", range.Value);
                if (node.Scroll is { } scroll)
                {
                    json.WriteNumber("scrollX", scroll.Offset.X);
                    json.WriteNumber("scrollY", scroll.Offset.Y);
                }
                if (!node.IsPassword && node.TextInfo is { } text)
                {
                    json.WriteNumber("anchor", text.AnchorUtf16);
                    json.WriteNumber("caret", text.CaretUtf16);
                    json.WriteBoolean("readOnly", node.ReadOnly);
                }
                json.WriteNumber("x", node.Bounds.X);
                json.WriteNumber("y", node.Bounds.Y);
                json.WriteNumber("w", node.Bounds.Width);
                json.WriteNumber("h", node.Bounds.Height);
                json.WriteEndObject();
            }
            json.WriteEndArray();
        }
        return Encoding.UTF8.GetString(bytes.GetBuffer(), 0, (int)bytes.Length);
    }

    internal static string Pages() => string.Join('\n', _gallery!.PageTitles);

    internal static string Selection() => _gallery!.SelectedPage ?? "";

    internal static void Select(string page)
    {
        if (!_gallery!.PageTitles.Contains(page)) throw new ArgumentException("Unknown page.", nameof(page));
        _gallery.SelectedPage = page;
        BrowserApp.RequestFrame();
    }
}

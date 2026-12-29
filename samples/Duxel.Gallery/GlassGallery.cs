using Duxel.Core;
using Duxel.LiquidGlass;

namespace Duxel.Gallery;

internal sealed record GlassGalleryEntry(string Name, string Group, string Description,
    Func<GlassDemo[]> Examples, string[]? Related = null)
{
    internal string Page => GlassGallery.Prefix + Name;
    internal string[] Apis => ["Glass." + Name, .. Related ?? []];
    internal bool IsWidget => Name != nameof(Glass.SweepPage);
}

internal static class GlassGallery
{
    internal const string Prefix = "Liquid Glass / ";
    internal const string Actions = "Buttons and tabs";
    internal const string Content = "Cards and details";
    internal const string Fields = "Fields and choices";
    internal const string Feedback = "Menus and notices";
    internal const string Effects = "Page transitions";

    internal static readonly GlassGalleryEntry[] All =
    [
        new(nameof(Glass.Button), Actions,
            "Press, hold and drag. Compare a clear lens with different tints and sizes.",
            GlassExamples.Button),
        new(nameof(Glass.ActionButton), Actions,
            "Run a local task, try a failure and reset the button to its initial state.",
            GlassExamples.ActionButton),
        new(nameof(Glass.SlideToConfirm), Actions,
            "Slide past the threshold or press Enter. Release early to see the handle spring back.",
            GlassExamples.SlideToConfirm),
        new(nameof(Glass.ButtonGroup), Actions,
            "Move across the toolbar to reveal labels. Use the arrow keys to move focus.",
            GlassExamples.ButtonGroup),
        new(nameof(Glass.Tabs), Actions,
            "Move the lens by tapping a segment, dragging or using the arrow keys.",
            GlassExamples.Tabs, ["Glass.TabList"]),
        new(nameof(Glass.Badge), Content,
            "Hover over the card to light up the badge and follow the moving highlight.",
            GlassExamples.Badge),
        new(nameof(Glass.Card), Content,
            "Read the weather and calendar on a desktop background. Open Blur to compare refraction effects.",
            GlassExamples.Card),
        new(nameof(Glass.Accordion), Content,
            "Expand a topic. Use the previous and next controls or keep several answers open.",
            GlassExamples.Accordion),
        new(nameof(Glass.RangeSlider), Fields,
            "Drag the lens and watch the value roll. Try the arrow keys, Home and End.",
            GlassExamples.RangeSlider),
        new(nameof(Glass.Switch), Fields,
            "Tap or drag the switch. The knob stretches and settles at the selected end.",
            GlassExamples.Switch),
        new(nameof(Glass.Checkbox), Fields,
            "Compare rounded and circular checkboxes. Press Space to toggle the focused box.",
            GlassExamples.Checkbox),
        new(nameof(Glass.Select), Fields,
            "Choose a delivery speed or type the first letters of an option.",
            GlassExamples.Select, ["Glass.PopUpButton"]),
        new(nameof(Glass.Input), Fields,
            "Enter an email address, clear the field or submit an invalid value.",
            GlassExamples.Input),
        new(nameof(Glass.Search), Fields,
            "Type to filter, switch search categories and press Enter to use a result.",
            GlassExamples.Search),
        new(nameof(Glass.DateReel), Fields,
            "Spin a column, type digits or use the arrow keys to set the date and time.",
            GlassExamples.DateReel),
        new(nameof(Glass.DropdownMenu), Feedback,
            "Open a menu from a label or a toolbar. Compare the two ways it expands.",
            GlassExamples.DropdownMenu),
        new(nameof(Glass.Menu), Feedback,
            "Explore nested menus, placement, checkboxes and radio groups.",
            GlassExamples.Menu),
        new(nameof(Glass.Popover), Feedback,
            "Open a reminder, pick a time or dismiss it by clicking outside.",
            GlassExamples.Popover),
        new(nameof(Glass.Dialog), Feedback,
            "Compare a form, stacked actions, a blocking alert and a dialog inside a card.",
            GlassExamples.Dialog),
        new(nameof(Glass.Toaster), Feedback,
            "Queue notifications, expand the stack and swipe to dismiss. F6 focuses the stack.",
            GlassExamples.Toaster, ["GlassToaster.Show", "GlassToaster.Promise"]),
        new(nameof(Glass.SweepPage), Effects,
            "Start a page transition from a button or an edge. Change its direction and palette.",
            GlassExamples.SweepPage, ["GlassSweepController.SweepPage", "Glass.SweepFrom"]),
    ];

    internal static GlassGalleryEntry ForPage(string page) =>
        Array.Find(All, entry => entry.Page == page) ?? throw new ArgumentException("Unknown Liquid Glass page.", nameof(page));
}

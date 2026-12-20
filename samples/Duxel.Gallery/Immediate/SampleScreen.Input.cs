using System;
using Duxel.Core;
using Duxel.Gallery;
using static ImmediateSampleSection;

public sealed partial class SampleScreen
{
    private void AddInput()
    {
        const string editing = "Text input", interaction = "Keyboard and pointer", popup = "Pop-ups and tips";
        {
            string name = "Duxel", hint = "", notes = "Line 1\nLine 2";
            Add(editing, "InputText InputTextWithHint InputTextMultiline", Define("Single and multiple lines", ui =>
            {
                ui.PushItemWidth(Math.Clamp(ui.GetContentRegionAvail().X - 76, 64, 420));
                ui.InputText("Name", ref name, 48);
                ui.InputTextWithHint("Hint", GalleryText.Get("Type here"), ref hint, 48);
                ui.InputTextMultiline("Notes", ref notes, 320, 4);
                ui.PopItemWidth();
                ui.TextWrapped($"{name} / {hint}");
                ui.Value("Length", notes.Length);
            }, () => (name, hint, notes), () =>
                $"string name = {ImmediateSampleSection.Text(name)}, hint = {ImmediateSampleSection.Text(hint)};\n" +
                $"string notes = {ImmediateSampleSection.Text(notes)};"));
        }
        {
            int edits = 0;
            var fixedSize = Own(new UiButton("Field", () => edits++));
            var automatic = Own(new UiButton("AutoField", () => edits++));
            Add(editing, "Field AutoField", Define("Labels and hints", ui =>
            {
                float width = Math.Min(260, ui.GetContentRegionAvail().X);
                ui.Field<UiLabelFieldBehavior, UiFluentFieldPresentation<UiFluentMediumFieldSize, UiVerticalFieldLayout>>(
                    fixedSize, new(width, 36), new() { Label = "Fixed", Required = true });
                ui.AutoField<UiLabelFieldBehavior, UiFluentFieldPresentation<UiFluentMediumFieldSize, UiVerticalFieldLayout>>(
                    automatic, width, new() { Label = "Automatic", Hint = "AutoField" });
                ui.Value("Count", edits);
            }, () => edits, () =>
                $"int edits = {edits};\nusing var fixedSize = new UiButton(\"Field\", () => edits++);\n" +
                "using var automatic = new UiButton(\"AutoField\", () => edits++);"));
        }
        {
            int count = 0;
            string text = "";
            Add(interaction, "SetKeyboardFocusHere Shortcut IsKeyPressed IsKeyDown IsKeyReleased", Define("Focus and shortcuts", ui =>
            {
                if (ui.Button(GalleryText.Get("Focus text box"))) ui.SetKeyboardFocusHere();
                ui.SetNextItemWidth(Math.Min(260, ui.GetContentRegionAvail().X - 70));
                ui.InputText("Text", ref text, 60);
                if (ui.Button("F2") || ui.Shortcut(UiKey.F2)) count++;
                ui.Value("F2", count);
                ui.Value("Space", ui.IsKeyDown(UiKey.Space));
                ui.Value("Pressed", ui.IsKeyPressed(UiKey.Space, repeat: false));
                ui.Value("Released", ui.IsKeyReleased(UiKey.Space));
                ui.Text($"Modifiers = {ui.GetKeyModifiers()}");
            }, () => (count, text), () => $"int count = {count};\nstring text = {ImmediateSampleSection.Text(text)};"));
        }
        {
            int clicks = 0, doubles = 0;
            Add(interaction, "IsItemHovered IsItemActive IsItemFocused IsMouseDragging GetMouseDragDelta GetMouseWheel",
                Define("Mouse and touch", ui =>
                {
                    if (ui.Button(GalleryText.Get("Click or drag here"), new(Math.Min(320, ui.GetContentRegionAvail().X), 72))) clicks++;
                    bool hover = ui.IsItemHovered(), active = ui.IsItemActive(), focus = ui.IsItemFocused();
                    if (hover && ui.IsMouseDoubleClicked(0)) doubles++;
                    var p = ui.GetMousePos();
                    var d = ui.GetMouseDragDelta(0);
                    ui.TextWrapped($"X {p.X:F0}    Y {p.Y:F0}    Wheel {ui.GetMouseWheel():0.##}");
                    ui.TextWrapped($"Hover {hover}    Active {active}    Focus {focus}");
                    ui.TextWrapped($"Drag {ui.IsMouseDragging(0)}    ΔX {d.X:F0}    ΔY {d.Y:F0}");
                    ui.TextWrapped($"Clicks {clicks}    Double {doubles}");
                }, () => (clicks, doubles), () => $"int clicks = {clicks}, doubles = {doubles};"));
        }
        {
            int deliveries = 0;
            Add(interaction, "BeginDragDropSource SetDragDropPayload BeginDragDropTarget AcceptDragDropPayload",
                Define("Drag and drop", ui =>
                {
                    float width = Math.Min(285, ui.GetContentRegionAvail().X);
                    ui.Button(GalleryText.Get("Drag from here"), new(width, 52));
                    if (ui.BeginDragDropSource())
                    {
                        ui.SetDragDropPayload("EXAMPLE", [1]);
                        ui.EndDragDropSource();
                    }
                    ui.Button(GalleryText.Get("Drop here"), new(width, 66));
                    if (ui.BeginDragDropTarget())
                    {
                        if (ui.AcceptDragDropPayload("EXAMPLE") is { Delivery: true }) deliveries++;
                        ui.EndDragDropTarget();
                    }
                    ui.Value("Drops", deliveries);
                }, () => deliveries, () => $"int deliveries = {deliveries};"));
        }
        {
            bool modal = false;
            int confirmed = 0;
            Add(popup, "OpenPopup BeginPopup BeginPopupModal CloseCurrentPopup", Define("Pop-up and modal", ui =>
            {
                if (ui.Button("BeginPopup")) ui.OpenPopup("Details");
                if (ui.BeginPopup("Details"))
                {
                    ui.Text("Popup");
                    if (ui.Button(GalleryText.Get("Close"))) ui.CloseCurrentPopup();
                    ui.EndPopup();
                }
                if (ui.Button("BeginPopupModal")) modal = true;
                if (ui.BeginPopupModal("Confirm", ref modal))
                {
                    ui.Text(GalleryText.Get("Confirm"));
                    if (ui.Button("OK"))
                    {
                        confirmed++;
                        modal = false;
                    }
                    ui.SameLine();
                    if (ui.Button(GalleryText.Get("Cancel"))) modal = false;
                    ui.EndPopupModal(ref modal);
                }
                ui.Value("OK", confirmed);
            }, () => (modal, confirmed), () => $"bool modal = {Boolean(modal)};\nint confirmed = {confirmed};"));
        }
        {
            int target = 0, count = 0;
            Add(popup, "BeginPopupContextItem BeginPopupContextWindow BeginPopupContextVoid", Define("Context menus", ui =>
            {
                ui.RadioButton("Item", ref target, 0);
                ui.SameLine();
                ui.RadioButton("Window", ref target, 1);
                ui.SameLine();
                ui.RadioButton("Void", ref target, 2);
                ui.TextWrapped(GalleryText.Get("Right-click the target or press the button to open its menu."));
                if (ui.Button("Context")) ui.OpenPopup("Options");
                bool open = target switch
                {
                    0 => ui.BeginPopupContextItem("Options"),
                    1 => ui.BeginPopupContextWindow("Options"),
                    _ => ui.BeginPopupContextVoid("Options")
                };
                if (open)
                {
                    if (ui.Button("+1"))
                    {
                        count++;
                        ui.CloseCurrentPopup();
                    }
                    if (ui.Button(GalleryText.Get("Close"))) ui.CloseCurrentPopup();
                    ui.EndPopup();
                }
                ui.Value("Count", count);
            }, () => (target, count), () => $"int target = {target}, count = {count};"));
        }
        {
            int hits = 0;
            Add(popup, "BeginItemTooltip SetItemTooltip SetItemTooltipV BeginTooltip SetTooltip SetTooltipV",
                Define("Hover tips", ui =>
                {
                    if (ui.Button("BeginItemTooltip")) hits++;
                    if (ui.BeginItemTooltip())
                    {
                        ui.BulletText("Duxel");
                        ui.EndTooltip();
                    }
                    if (ui.Button("SetItemTooltip")) hits++;
                    ui.SetItemTooltip("Duxel");
                    if (ui.Button("SetItemTooltipV")) hits++;
                    ui.SetItemTooltipV("Count = {0}", hits);
                    if (ui.Button("BeginTooltip")) hits++;
                    if (ui.IsItemHovered() && ui.BeginTooltip())
                    {
                        ui.Value("Count", hits);
                        ui.EndTooltip();
                    }
                    if (ui.Button("SetTooltip")) hits++;
                    if (ui.IsItemHovered()) ui.SetTooltip("Duxel");
                    if (ui.Button("SetTooltipV")) hits++;
                    if (ui.IsItemHovered()) ui.SetTooltipV("Count = {0}", hits);
                    ui.Value("Count", hits);
                }, () => hits, () => $"int hits = {hits};"));
        }
    }
}

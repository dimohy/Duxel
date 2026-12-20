using System;
using Duxel.Core;
using Duxel.Gallery;
using static ImmediateSampleSection;

public sealed partial class SampleScreen
{
    private void AddChoices()
    {
        const string choice = "Selection and lists", colors = "Color controls";
        {
            int mode = 1;
            string? value = "B";
            var group = Own(new UiRadioGroupContent<UiFluentRadioGroupPresentation<UiRadioVerticalLayout>>(
                new UiRadioOption[] { new("A", "Alpha"), new("B", "Beta"), new("C", "Gamma") }));
            Add(choice, "RadioButton RadioGroup", Define("Radio choices", ui =>
            {
                ui.RadioButton("A", ref mode, 0);
                ui.SameLine();
                ui.RadioButton("B", ref mode, 1);
                ui.SameLine();
                ui.RadioButton("C", ref mode, 2);
                ui.RadioGroup<UiFluentRadioGroupBehavior, UiFluentRadioGroupPresentation<UiRadioVerticalLayout>>(
                    "RadioGroup", group, ref value, Math.Min(280, ui.GetContentRegionAvail().X));
                ui.Text($"RadioButton = {mode}    RadioGroup = {value}");
            }, () => (mode, value), () =>
                $"int mode = {mode};\nstring? value = {GallerySample.String(value)};\n" +
                "using var group = new UiRadioGroupContent<UiFluentRadioGroupPresentation<UiRadioVerticalLayout>>(\n" +
                "    new UiRadioOption[] { new(\"A\", \"Alpha\"), new(\"B\", \"Beta\"), new(\"C\", \"Gamma\") });"));
        }
        {
            bool[] selected = [true, false, false];
            Add(choice, "Selectable BeginMultiSelect", Define("Multiple selection", ui =>
            {
                if (ui.BeginMultiSelect(itemsCount: selected.Length))
                {
                    for (int i = 0; i < selected.Length; i++)
                    {
                        ui.SetNextItemSelectionUserData(i);
                        ui.Selectable($"Item {i + 1}", ref selected[i], new(180, 32));
                    }
                    ui.EndMultiSelect();
                }
                ui.Text($"[ {selected[0]}, {selected[1]}, {selected[2]} ]");
            }, () => (selected[0], selected[1], selected[2]), () =>
                $"bool[] selected = {ImmediateSampleSection.Array(selected, Boolean)};"));
        }
        {
            string[] items = ["Alpha", "Beta", "Gamma", "Delta"];
            int index = 0, getter = 1, custom = 2;
            Add(choice, "Combo BeginCombo", Define("Drop-down lists", ui =>
            {
                ui.PushItemWidth(Math.Min(260, ui.GetContentRegionAvail().X));
                ui.Combo(ref index, items, 4, "List");
                ui.Combo(ref getter, items.Length, i => items[i], 4, "Getter");
                if (ui.BeginCombo(items[custom], 4, "Custom"))
                {
                    for (int i = 0; i < items.Length; i++)
                        if (ui.Selectable(items[i], custom == i)) custom = i;
                    ui.EndCombo();
                }
                ui.PopItemWidth();
                ui.TextWrapped($"{items[index]} / {items[getter]} / {items[custom]}");
            }, () => (index, getter, custom), () =>
                $"string[] items = {ImmediateSampleSection.Array(items, ImmediateSampleSection.Text)};\n" +
                $"int index = {index}, getter = {getter}, custom = {custom};"));
        }
        {
            string[] items = ["Alpha", "Beta", "Gamma", "Delta", "Epsilon"];
            int index = 0, getter = 2;
            Add(choice, "ListBox", Define("Scrollable lists", ui =>
            {
                ui.PushItemWidth(Math.Min(280, ui.GetContentRegionAvail().X));
                ui.ListBox(ref index, items, 3, "List");
                ui.ListBox(ref getter, items.Length, i => items[i], 3, "Getter");
                ui.PopItemWidth();
                ui.Text($"{items[index]} / {items[getter]}");
            }, () => (index, getter), () =>
                $"string[] items = {ImmediateSampleSection.Array(items, ImmediateSampleSection.Text)};\n" +
                $"int index = {index}, getter = {getter};"));
        }
        {
            int selected = 1;
            Add(choice, "BeginListBox ListBoxHeader ListBoxRow", Define("Custom list rows", ui =>
            {
                var size = new UiVector2(Math.Min(300, ui.GetContentRegionAvail().X), ui.GetFrameHeightWithSpacing() * 3 + 8);
                if (ui.BeginListBox(size, 3, "Numbers"))
                {
                    for (int i = 0; i < 3; i++)
                        if (ui.Selectable($"Item {i + 1}", selected == i)) selected = i;
                    ui.EndListBox();
                }
                if (ui.ListBoxHeader(size, 3, "Prices"))
                {
                    for (int i = 0; i < 3; i++)
                    {
                        if (ui.ListBoxRow($"Row {i}", selected == i, out var row)) selected = i;
                        ui.DrawKeyValueRow(row, $"#{i + 1}", $"{10 * (i + 1)} XP", selected == i);
                    }
                    ui.ListBoxFooter();
                }
                ui.Value("XP", 10 * (selected + 1));
            }, () => selected, () => $"int selected = {selected};"));
        }
        {
            float r = .25f, g = .65f, b = .9f, a = .85f;
            Add(colors, "ColorEdit3 ColorEdit4 ColorButton", Define("RGB and alpha", ui =>
            {
                ui.PushItemWidth(Math.Min(270, ui.GetContentRegionAvail().X - 95));
                ui.ColorEdit3("RGB", ref r, ref g, ref b);
                ui.ColorEdit4("RGBA", ref r, ref g, ref b, ref a);
                ui.PopItemWidth();
                uint color = ((uint)(a * 255) << 24) | ((uint)(r * 255) << 16) | ((uint)(g * 255) << 8) | (uint)(b * 255);
                if (ui.ColorButton("ColorButton", new UiColor(color), new(64, 32))) (r, g, b) = (b, r, g);
                ui.SameLine();
                ui.Text($"#{color:X8}");
            }, () => (r, g, b, a), () =>
                $"float r = {Number(r)}, g = {Number(g)}, b = {Number(b)}, a = {Number(a)};"));
        }
        {
            float r = .9f, g = .45f, b = .2f, a = 1f;
            Add(colors, "ColorPicker3 ColorPicker4", Define("Color pickers", ui =>
            {
                ui.PushItemWidth(Math.Min(270, ui.GetContentRegionAvail().X - 95));
                ui.ColorPicker3("RGB", ref r, ref g, ref b);
                ui.ColorPicker4("RGBA", ref r, ref g, ref b, ref a);
                ui.PopItemWidth();
                ui.TextWrapped($"R {r:F2}   G {g:F2}   B {b:F2}   A {a:F2}");
            }, () => (r, g, b, a), () =>
                $"float r = {Number(r)}, g = {Number(g)}, b = {Number(b)}, a = {Number(a)};"));
        }
    }
}

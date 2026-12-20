using System;
using Duxel.Core;
using Duxel.Gallery;
using static ImmediateSampleSection;

public sealed class ImGuiExamples
{
    private float health = .5f;
    private int uses;
    private bool locked;
    private bool details;

    public ImmediateSampleSection Section { get; }

    public ImGuiExamples()
    {
        Section = Define("Player status", ui =>
        {
            float width = Math.Min(460, ui.GetContentRegionAvail().X);
            ui.ProgressBar(health, new(width, 0), $"HP {health * 100:0} / 100");
            ui.SetNextItemWidth(Math.Max(64, width - 140));
            ui.SliderFloat(GalleryText.Get("Health"), ref health, 0, 1, .01f, "0.00");
            ui.Checkbox(GalleryText.Get("Lock healing"), ref locked);
            ui.SameLine();
            if (ui.Checkbox(GalleryText.Get("Show details"), ref details) && details)
            {
                ui.SetNextPanelSize(new(240, 160));
                ui.SetPanelOpen("HP", true);
            }
            ui.LabelText(GalleryText.Get("Potions used"), uses.ToString());
            ui.BeginDisabled(locked || health >= 1);
            if (ui.Button(GalleryText.Get("Use potion")))
            {
                health = Math.Min(1, health + .1f);
                uses++;
            }
            ui.EndDisabled();
            ui.SameLine();
            if (ui.Button(GalleryText.Get("Reset")))
            {
                health = .5f;
                uses = 0;
                locked = false;
            }
            if (details)
            {
                ui.BeginPanel("HP");
                ui.Value("HP", (int)MathF.Round(health * 100));
                ui.Value(GalleryText.Get("Potions used"), uses);
                if (ui.Button(GalleryText.Get("Close"))) details = false;
                ui.EndPanel();
                details &= ui.GetPanelOpen("HP");
            }
        }, () => (health, uses, locked, details), () =>
            $"float health = {Number(health)};\nint uses = {uses};\n" +
            $"bool locked = {Boolean(locked)}, details = {Boolean(details)};");
    }

    public void Render(UiImmediateContext ui) => Section.Render(ui);
}

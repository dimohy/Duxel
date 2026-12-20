using System;
using System.Collections.Generic;
using Duxel.Core;
using Duxel.Gallery;

public sealed partial class SampleScreen : UiScreen, IDisposable
{
    public bool UseEmbeddedMenuBar { get; init; }
    public Action<UiImmediateContext, ImmediateSampleSection>? ShowSource { get; set; }

    internal sealed class Example(string group, string members, ImmediateSampleSection section)
    {
        internal string Group { get; } = GalleryText.Get(group);
        internal string Title { get; } = GalleryText.Get(section.Title);
        internal string[] Members { get; } = members.Split(' ');
        internal string Caption { get; } = members.Replace(" ", "  ·  ", StringComparison.Ordinal);
        internal ImmediateSampleSection Section { get; } = section;

        internal bool Matches(string query)
        {
            const StringComparison mode = StringComparison.OrdinalIgnoreCase;
            return Title.Contains(query, mode) || Group.Contains(query, mode) ||
                Section.Title.Contains(query, mode) || Caption.Contains(query, mode) ||
                Section.RenderSource.Contains("ui." + query, mode);
        }
    }

    private readonly List<Example> _examples = [];
    private readonly List<Example> _matches = [];
    private readonly List<IDisposable> _resources = [];
    private string _query = "";
    private string _filter = "";
    private int _index;
    private bool _browse;

    internal IReadOnlyList<Example> Examples => _examples;
    internal Example? Current => _matches.Count == 0 ? null : _matches[_index];

    public SampleScreen()
    {
        Add("Getting started", "ProgressBar SliderFloat Checkbox Button BeginDisabled BeginPanel", new ImGuiExamples().Section);
        AddBasics();
        AddNumbers();
        AddChoices();
        AddContainers();
        AddInput();
        _matches.AddRange(_examples);
    }

    private void Add(string group, string members, ImmediateSampleSection section)
        => _examples.Add(new(group, members, section));

    private T Own<T>(T resource) where T : IDisposable
    {
        _resources.Add(resource);
        return resource;
    }

    public void Dispose()
    {
        foreach (var resource in _resources) resource.Dispose();
        _resources.Clear();
    }

    private void Filter(string value)
    {
        var query = value.Trim();
        if (query.StartsWith("ui.", StringComparison.OrdinalIgnoreCase)) query = query[3..];
        if (query.EndsWith("()", StringComparison.Ordinal)) query = query[..^2];
        if (query == _filter) return;
        _filter = query;
        _matches.Clear();
        _index = 0;
        _browse = false;
        // Prefer the example dedicated to the method over the tour and incidental calls.
        foreach (var example in _examples)
        {
            if (!example.Matches(query)) continue;
            if (query.Length != 0 && Array.Exists(example.Members, member =>
                    member.Equals(query, StringComparison.OrdinalIgnoreCase)))
                _index = _matches.Count;
            _matches.Add(example);
        }
    }

    public override void Render(UiImmediateContext ui)
    {
        var before = (Current, _browse, _query);
        var available = ui.GetContentRegionAvail();
        var gap = ui.GetItemSpacing().X;
        var width = available.X;
        float inset = MathF.Max(8, gap);
        bool wide = width >= 740;
        var side = Math.Clamp(MathF.Round(width * .26f), 216, 272);
        string search = GalleryText.Get("Find widget"), clear = GalleryText.Get("Clear");
        float clearWidth = ui.CalcTextSize(clear).X + 28;
        float navigation = wide ? 276 : 0;
        ui.SetNextItemWidth(Math.Max(48, width - ui.CalcTextSize(search).X - 2 * gap - clearWidth - navigation));
        ui.InputTextWithHint(search, GalleryText.Get("Widget or API"), ref _query, 80);
        ui.SameLine();
        if (ui.Button(clear, new(clearWidth, 0)))
        {
            _query = "";
            ui.RequestFrameAt(ui.GetTime());
        }
        Filter(_query);
        if (_matches.Count == 0)
        {
            ui.TextWrapped(GalleryText.Get("No matching examples. Clear the search to see all widgets."));
            return;
        }

        if (wide) ui.SameLine(inset);
        else
        {
            if (ui.Button("browse", _browse ? GalleryText.Get("Preview") : GalleryText.Get("Browse"), new(0, 0)))
                _browse = !_browse;
            ui.SameLine();
        }
        ui.BeginDisabled(_matches.Count < 2);
        if (ui.Button(GalleryText.Get("Previous"))) Move(-1);
        ui.SameLine();
        if (ui.Button(GalleryText.Get("Next"))) Move(1);
        ui.EndDisabled();
        var next = ui.GetItemRectMax();
        var row = ui.GetItemRectSize();
        var number = $"{_index + 1} / {_matches.Count}";
        ui.DrawTextAlignedWithShortCache(new(next.X + gap, next.Y - row.Y, ui.CalcTextSize(number).X + 2, row.Y),
            number, ui.GetStyle().Text, verticalAlign: UiItemVerticalAlign.InkCenter);

        var height = Math.Max(120, ui.GetContentRegionAvail().Y - 4);
        if (wide || _browse)
        {
            if (ui.BeginChild(GalleryText.Get("Browse"), new(wide ? side : width, height), true, false, false))
                RenderIndex(ui);
            ui.EndChild();
            if (before != (Current, _browse, _query)) ui.RequestFrameAt(ui.GetTime());
            if (!wide) return;
            ui.SameLine(inset);
        }

        var selected = _matches[_index];
        ui.PushID(selected.Section.Title);
        if (ui.BeginChild(GalleryText.Get("Gallery page"), new(wide ? width - side - inset : width, height), true, false, false))
        {
            ui.SeparatorText(selected.Title);
            ui.TextWrapped(selected.Caption);
            ui.Spacing();
            var code = selected.Section.Source;
            selected.Section.Render(ui);
            if (!ReferenceEquals(code, selected.Section.Source)) ui.RequestFrameAt(ui.GetTime());
            ui.Dummy(new(0, 4));
            ShowSource?.Invoke(ui, selected.Section);
        }
        ui.EndChild();
        ui.PopID();
    }

    private void Move(int step)
    {
        _index = (_index + step + _matches.Count) % _matches.Count;
        _browse = false;
    }

    private void RenderIndex(UiImmediateContext ui)
    {
        string? group = null;
        var width = ui.GetContentRegionAvail().X;
        var style = ui.GetStyle();
        for (int i = 0; i < _matches.Count; i++)
        {
            var item = _matches[i];
            if (group != item.Group)
            {
                group = item.Group;
                ui.SeparatorText(group);
            }
            bool selected = _index == i;
            if (!selected)
            {
                ui.PushStyleColor(UiStyleColor.Button, style.FrameBg);
                ui.PushStyleColor(UiStyleColor.ButtonHovered, style.HeaderHovered);
                ui.PushStyleColor(UiStyleColor.ButtonActive, style.HeaderActive);
                ui.PushStyleColor(UiStyleColor.ButtonText, style.Text);
            }
            if (ui.Button(item.Section.Title, item.Title, new(width, 0)))
            {
                _index = i;
                _browse = false;
            }
            if (!selected) ui.PopStyleColor(4);
        }
    }
}

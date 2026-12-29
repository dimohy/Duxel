using Duxel.Core;

namespace Duxel.Gallery;

/// <summary>Exercises the published editor through the same accessibility actions as other page probes.
/// The control names and state values do not exist until after the application starts.</summary>
internal sealed class ObserverYamlControlProbe
{
    private enum Step { Open, Edit, Bind, Invoke, Invalid, Repair, Reset, Complete }
    private readonly GalleryYamlEditor _editor;
    private readonly string _button;
    private readonly string _value;
    private readonly string _source;
    private int _lastValid;
    private Step _step;

    internal ObserverYamlControlProbe(GalleryYamlEditor editor)
    {
        _editor = editor;
        var suffix = Guid.NewGuid().ToString("N")[..8];
        _button = "Save " + suffix;
        _value = "실시간 " + suffix;
        _source = $$"""
            schema: 1
            screen: Runtime{{suffix}}
            state:
              Message: "Ready"
            view:
              Column:
                - $spacing: 8
                - TextField: { label: "Probe input", value: { bind: Message }, width: 212 }
                - Text: { text: { read: Message } }
                - Button: { label: "{{_button}}", onClick: SaveProbe }
            """.ReplaceLineEndings("\n");
    }

    internal string DescribeStage(UiAccessibilityTree tree)
    {
        var nodes = tree.CaptureSnapshot().Elements;
        bool Visible(string name, UiAccessibilityRole role) =>
            nodes.Any(item => item.Node.Name == name && item.Node.Role == role && !item.Node.Offscreen);
        return $"{_step} (revision {_editor.Preview.Revision}, source matches: {_editor.Source == _source}, " +
            $"button visible: {Visible(_button, UiAccessibilityRole.Button)}, input visible: {Visible("Probe input", UiAccessibilityRole.Edit)}, " +
            $"invocations: {_editor.Invocations})";
    }
    internal bool Ready => _step == Step.Complete;
    internal ObserverYamlChecks Evidence => Ready
        ? new(_button, _value, "SaveProbe", _lastValid, _editor.Preview.Revision)
        : throw new InvalidOperationException("The live YAML probe did not complete.");

    internal void Advance(UiAccessibilityTree tree)
    {
        var nodes = tree.CaptureSnapshot().Elements.Where(item => !item.Node.Offscreen).ToArray();
        var label = GalleryText.Get("Duxel YAML editor");
        bool Present(string name) => nodes.Any(item => item.Node.Name == name);
        bool Send(string name, UiAccessibilityRole role, string? value = null)
        {
            var target = nodes.SingleOrDefault(item => item.Node.Name == name && item.Node.Role == role);
            if (target.Node.Id is null) return false;
            var action = value is null ? UiAccessibilityAction.Invoke : UiAccessibilityAction.SetValue;
            if (tree.RequestAction(target.Node.Id, target.RuntimeId, action, value, wait: false) != UiAccessibilityResult.Success)
                throw new InvalidOperationException($"The live YAML probe could not apply {action} to {name}.");
            return true;
        }

        var preview = _editor.Preview;
        switch (_step)
        {
            case Step.Open:
                // Exercise a Windows paste on every host. The multiline editor stores LF
                // regardless of the line endings in the checkout or source archive.
                if (preview.Error is null && Present(GalleryText.Get("Quick note")) &&
                    Send(label, UiAccessibilityRole.Edit, _source.ReplaceLineEndings("\r\n")))
                    _step = Step.Edit;
                break;
            case Step.Edit:
                if (Present(_button) && preview.Error is null && _editor.Source == _source &&
                    Send("Probe input", UiAccessibilityRole.Edit, _value))
                    _step = Step.Bind;
                break;
            case Step.Bind:
                if (Present(_value) && preview.Value<string>("Message") == _value && Send(_button, UiAccessibilityRole.Button))
                    _step = Step.Invoke;
                break;
            case Step.Invoke:
                if (_editor.Invocations == 1 && Send(label, UiAccessibilityRole.Edit,
                    _source.Replace("onClick:", "unknownProperty:", StringComparison.Ordinal)))
                {
                    _lastValid = preview.Revision;
                    _step = Step.Invalid;
                }
                break;
            case Step.Invalid:
                if (preview.Error?.Contains("unknownProperty", StringComparison.Ordinal) == true &&
                    preview.Revision == _lastValid && Present(_value) && Present(_button) &&
                    Send(label, UiAccessibilityRole.Edit, _source.Replace(_button, _button + " OK", StringComparison.Ordinal)))
                    _step = Step.Repair;
                break;
            case Step.Repair:
                if (preview.Error is null && preview.Revision > _lastValid && Present(_value) && Present(_button + " OK")
                    && Send(GalleryText.Get("Reset example"), UiAccessibilityRole.Button))
                    _step = Step.Reset;
                break;
            case Step.Reset:
                if (preview.Error is null && Present(GalleryText.Get("Quick note")) && !Present(_button + " OK") &&
                    preview.Screen?.Name == "GalleryNote")
                    _step = Step.Complete;
                break;
        }
    }
}

internal sealed record ObserverYamlChecks(string InsertedButton, string BoundText, string InvokedAction,
    int RetainedRevisionOnError, int RevisionAfterRepairAndReset);

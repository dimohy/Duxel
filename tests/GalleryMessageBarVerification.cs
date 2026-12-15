using Duxel.Core;

namespace Duxel.Gallery;

internal sealed partial class MessageBarPage
{
    private int? _verificationAnnouncementBaseline;

    internal int RequestedDynamicCount => _dynamicGroup.Items.Length;
    internal int PhysicalDynamicCount => _dynamicGroup.Children.Length;
    internal int AnnouncementCount => _announcementCount.Value;
    internal UiFluentMessageBarGroup FixedMessages => _group;
    internal UiFluentMessageBarGroup DynamicMessages => _dynamicGroup;
    internal void ApplyVerificationAction(string action)
    {
        switch (action)
        {
            case "add":
                _verificationAnnouncementBaseline = _announcementCount.Value;
                for (var i = 0; i < _messages.Length; i++)
                    _group.SetVisible(i, false);
                _width.Value = 800;
                AddDynamic();
                AddDynamic();
                AddDynamic();
                break;
            case "reverse":
                ReverseDynamic();
                break;
            case "remove":
                RemoveFirstDynamic();
                break;
            case "clear":
                _dynamicItems.Clear();
                _dynamicGroup.SetItems([]);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(action));
        }
    }
    internal void VerifyDynamicState(string action)
    {
        var expected = action switch
        {
            "add" or "reverse" => 3,
            "remove" => 2,
            "clear" => 0,
            _ => throw new ArgumentOutOfRangeException(nameof(action))
        };
        if (RequestedDynamicCount != expected || PhysicalDynamicCount != expected)
            throw new InvalidOperationException("MessageBar dynamic state did not reach its settled requested and physical collection.");
        var keys = _dynamicGroup.Items.ToArray().Select(item => item.Key).ToArray();
        var expectedKeys = action switch
        {
            "add" => new[] { "message-1", "message-2", "message-3" },
            "reverse" => ["message-3", "message-2", "message-1"],
            "remove" => ["message-2", "message-1"],
            "clear" => [],
            _ => throw new ArgumentOutOfRangeException(nameof(action))
        };
        if (!keys.SequenceEqual(expectedKeys))
            throw new InvalidOperationException("MessageBar dynamic key order differs from the executed commands.");
        if (_verificationAnnouncementBaseline is not { } baseline || _announcementCount.Value != baseline + 3)
            throw new InvalidOperationException("MessageBar mount announcements must occur once per inserted item and not repeat during reorder or removal.");
    }
}

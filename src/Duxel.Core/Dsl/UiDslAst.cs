using Duxel.Core;

namespace Duxel.Core.Dsl;

public sealed class UiDslDocument(IReadOnlyList<UiDslNode> roots)
{
    public IReadOnlyList<UiDslNode> Roots { get; } = roots;

    public void Emit(IUiDslEmitter emitter)
    {
        ArgumentNullException.ThrowIfNull(emitter);
        foreach (var node in Roots)
        {
            node.Emit(emitter);
        }
    }
}

public sealed class UiDslNode(string name, IReadOnlyList<string> args, List<UiDslNode> children)
{
    public string Name { get; private set; } = name;
    public IReadOnlyList<string> Args { get; } = new UiDslArgs(args);
    public List<UiDslNode> Children { get; } = children;

    internal void NormalizeName(string name)
    {
        Name = name;
    }

    public void Emit(IUiDslEmitter emitter)
    {
        emitter.BeginNode(Name, Args);
        foreach (var child in Children)
        {
            child.Emit(emitter);
        }
        emitter.EndNode(Name);
    }
}

/// <summary>Immutable node arguments. Every frame reads the same strings, so they are split only once.</summary>
internal sealed class UiDslArgs(IReadOnlyList<string> source) : IReadOnlyList<string>
{
    private readonly string[] _items = [.. source];

    internal List<string>? Positional;
    internal Dictionary<string, string?>? Named;

    public string this[int index] => _items[index];
    public int Count => _items.Length;
    public IEnumerator<string> GetEnumerator() => ((IEnumerable<string>)_items).GetEnumerator();
    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => _items.GetEnumerator();
}

public interface IUiDslEmitter
{
    void BeginNode(string name, IReadOnlyList<string> args);
    void EndNode(string name);
}

public interface IUiDslEventSink
{
    void OnButton(string label);
    void OnCheckbox(string label, bool value);
}

public interface IUiDslValueSource
{
    bool TryGetBool(string id, out bool value);
    void SetBool(string id, bool value);

    bool TryGetInt(string id, out int value);
    void SetInt(string id, int value);

    bool TryGetUInt(string id, out uint value);
    void SetUInt(string id, uint value);

    bool TryGetFloat(string id, out float value);
    void SetFloat(string id, float value);

    bool TryGetDouble(string id, out double value);
    void SetDouble(string id, double value);

    bool TryGetString(string id, out string value);
    void SetString(string id, string value);

    bool TryGetVector2(string id, out UiVector2 value);
    void SetVector2(string id, UiVector2 value);

    bool TryGetVector4(string id, out UiVector4 value);
    void SetVector4(string id, UiVector4 value);

    bool TryGetColor(string id, out UiColor value);
    void SetColor(string id, UiColor value);

    bool TryGetListCount(string id, out int count);
    bool TryGetListItem(string id, int index, out string displayText);
    bool TryGetListProperty(string id, int index, string propertyName, out string value);
}


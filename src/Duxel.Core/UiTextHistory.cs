using System.Buffers;

namespace Duxel.Core;

/// <summary>
/// Undo and redo steps of one text field. A step stores the replaced and the inserted text only,
/// so its size follows the edit and not the document.
/// </summary>
public sealed class UiTextHistory
{
    private const int DefaultCapacity = 8;
    // _edits[i] leads from state i to state i + 1. _index is the state of _current.
    private Edit[] _edits;
    private string _current;
    private int _count;
    private int _index;

    private readonly record struct Edit(int Start, string Removed, string Inserted);

    public UiTextHistory(string initialValue)
    {
        _edits = [];
        _current = initialValue;
    }

    public bool Push(string value)
    {
        if (string.Equals(_current, value, StringComparison.Ordinal))
        {
            return false;
        }

        if (_index < _count)
        {
            Array.Clear(_edits, _index, _count - _index);
            _count = _index;
        }

        EnsureCapacity(_count + 1);
        _edits[_count++] = CreateEdit(_current, value);
        _index = _count;
        _current = value;
        return true;
    }

    internal void Reset(string value)
    {
        if (_edits.Length > DefaultCapacity * 4)
        {
            ReleasePooled();
        }

        Array.Clear(_edits, 0, _count);
        _current = value;
        _count = 0;
        _index = 0;
    }

    public bool Undo(out string value)
    {
        if (_index <= 0)
        {
            value = _current;
            return false;
        }

        var edit = _edits[--_index];
        value = _current = Replace(_current, edit.Start, edit.Inserted.Length, edit.Removed);
        return true;
    }

    public bool Redo(out string value)
    {
        if (_index >= _count)
        {
            value = _current;
            return false;
        }

        var edit = _edits[_index++];
        value = _current = Replace(_current, edit.Start, edit.Removed.Length, edit.Inserted);
        return true;
    }

    public void ReleasePooled()
    {
        if (_edits.Length > 0)
        {
            ArrayPool<Edit>.Shared.Return(_edits, clearArray: true);
        }

        _edits = [];
        _current = string.Empty;
        _count = 0;
        _index = 0;
    }

    private static Edit CreateEdit(string before, string after)
    {
        var start = before.AsSpan().CommonPrefixLength(after);
        var tail = CommonSuffixLength(before.AsSpan(start), after.AsSpan(start));
        var removed = before.Length - start - tail;
        var inserted = after.Length - start - tail;

        // Two copies of most of the text would take more memory than the texts themselves.
        if (removed + inserted > (before.Length + after.Length) / 2)
        {
            return new Edit(0, before, after);
        }

        return new Edit(start, before.Substring(start, removed), after.Substring(start, inserted));
    }

    private static int CommonSuffixLength(ReadOnlySpan<char> left, ReadOnlySpan<char> right)
    {
        const int Block = 256;
        var limit = Math.Min(left.Length, right.Length);
        var length = 0;

        while (length + Block <= limit
            && left.Slice(left.Length - length - Block, Block).SequenceEqual(right.Slice(right.Length - length - Block, Block)))
        {
            length += Block;
        }

        while (length < limit && left[left.Length - length - 1] == right[right.Length - length - 1])
        {
            length++;
        }

        return length;
    }

    private static string Replace(string text, int start, int length, string value)
        => length == text.Length ? value : string.Concat(text.AsSpan(0, start), value, text.AsSpan(start + length));

    private void EnsureCapacity(int needed)
    {
        if (_edits.Length >= needed)
        {
            return;
        }

        var next = ArrayPool<Edit>.Shared.Rent(Math.Max(DefaultCapacity, Math.Max(needed, _edits.Length * 2)));
        Array.Copy(_edits, next, _count);

        if (_edits.Length > 0)
        {
            ArrayPool<Edit>.Shared.Return(_edits, clearArray: true);
        }

        _edits = next;
    }
}

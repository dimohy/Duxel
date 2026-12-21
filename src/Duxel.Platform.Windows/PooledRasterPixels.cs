using System.Buffers;

namespace Duxel.Platform.Windows;

internal sealed class PooledRasterPixels : IMemoryOwner<byte>
{
    private byte[]? _buffer;
    private readonly int _length;
    internal PooledRasterPixels(int length)
    {
        _length = length;
        _buffer = ArrayPool<byte>.Shared.Rent(length);
        _buffer.AsSpan(0, length).Clear();
    }
    public Memory<byte> Memory
    {
        get
        {
            ObjectDisposedException.ThrowIf(_buffer is null, this);
            return _buffer.AsMemory(0, _length);
        }
    }
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _buffer, null) is { } buffer)
            ArrayPool<byte>.Shared.Return(buffer);
    }
}

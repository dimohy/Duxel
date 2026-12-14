using Microsoft.Win32.SafeHandles;
using System.Buffers.Binary;
using System.Diagnostics;
using System.IO;
using System.IO.Hashing;
using System.Runtime.InteropServices;
using System.Security;

namespace Duxel.Vulkan;

public sealed unsafe partial class VulkanRendererBackend
{
    private PipelineCache _pipelineCache;
    private string _pipelineCachePath;
    private nuint _pipelineCacheSize;
    private ulong _pipelineCacheHash;

    // The driver requires one contiguous buffer, potentially tens of megabytes.
    // Release it immediately after the native call or write, including failed startup.
    private sealed class PipelineCacheBuffer : SafeHandleZeroOrMinusOneIsInvalid
    {
        private readonly int _length;

        internal PipelineCacheBuffer(int length) : base(ownsHandle: true)
        {
            _length = length;
            SetHandle((nint)NativeMemory.Alloc(checked((nuint)length)));
        }

        internal Span<byte> Bytes
        {
            get
            {
                ObjectDisposedException.ThrowIf(IsClosed, this);
                return new((void*)handle, _length);
            }
        }

        protected override bool ReleaseHandle()
        {
            NativeMemory.Free((void*)handle);
            return true;
        }
    }

    private unsafe void CreatePipelineCache(Task<PipelineCacheBuffer?>? cachedPipeline)
    {
        if (_pipelineCache.Handle is not 0)
        {
            return;
        }

        using var input = cachedPipeline is null
            ? TryLoadPipelineCacheData()
            : cachedPipeline.GetAwaiter().GetResult();

        var data = input is null ? default : input.Bytes;
        fixed (byte* dataPtr = data)
        {
            var cacheInfo = new PipelineCacheCreateInfo
            {
                SType = StructureType.PipelineCacheCreateInfo,
                InitialDataSize = (nuint)data.Length,
                PInitialData = dataPtr,
            };

            fixed (PipelineCache* cache = &_pipelineCache)
            {
                Check(_vk.CreatePipelineCache(_device, &cacheInfo, null, cache));
            }
        }
    }

    private unsafe void SavePipelineCache()
    {
        if (_pipelineCache.Handle is 0)
        {
            return;
        }

        nuint size = 0;
        Check(_vk.GetPipelineCacheData(_device, _pipelineCache, &size, null));
        if (size is 0)
        {
            return;
        }

        if (size > int.MaxValue)
        {
            LogPipelineCache("PipelineCache[TooLarge]");
            return;
        }

        using var output = new PipelineCacheBuffer((int)size);
        fixed (byte* dataPtr = output.Bytes)
            Check(_vk.GetPipelineCacheData(_device, _pipelineCache, &size, dataPtr));

        var data = output.Bytes[..checked((int)size)];
        var hash = XxHash3.HashToUInt64(data);
        if (_pipelineCacheSize == size && _pipelineCacheHash == hash)
        {
            LogPipelineCache("PipelineCache[Unchanged]");
            return;
        }

        if (TrySavePipelineCacheData(data))
        {
            _pipelineCacheSize = size;
            _pipelineCacheHash = hash;
            LogPipelineCache("PipelineCache[Saved]");
        }
    }

    private PipelineCacheBuffer? TryLoadPipelineCacheData()
    {
        if (string.IsNullOrWhiteSpace(_pipelineCachePath))
        {
            LogPipelineCache("PipelineCache[UnavailablePath]");
            return null;
        }

        PipelineCacheBuffer? input = null;
        try
        {
            if (!File.Exists(_pipelineCachePath))
            {
                LogPipelineCache("PipelineCache[Miss]");
                return null;
            }

            using var stream = new FileStream(
                _pipelineCachePath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete,
                bufferSize: 4096,
                FileOptions.SequentialScan);
            var length = stream.Length;
            if (length is < PipelineHeaderSize or > int.MaxValue)
            {
                LogPipelineCache("PipelineCache[Incompatible]");
                return null;
            }

            Span<byte> header = stackalloc byte[PipelineHeaderSize];
            stream.ReadExactly(header);
            if (!IsCompatiblePipelineCacheData(header))
            {
                LogPipelineCache("PipelineCache[Incompatible]");
                return null;
            }

            input = new PipelineCacheBuffer((int)length);
            header.CopyTo(input.Bytes);
            stream.ReadExactly(input.Bytes[PipelineHeaderSize..]);
            _pipelineCacheSize = (nuint)length;
            _pipelineCacheHash = XxHash3.HashToUInt64(input.Bytes);
            LogPipelineCache("PipelineCache[Hit]");
            var result = input;
            input = null; // The task result is owned by CreatePipelineCache.
            return result;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
        {
            LogPipelineCache($"PipelineCache[ReadUnavailable] {ex.Message}");
            return null;
        }
        finally
        {
            input?.Dispose();
        }
    }

    private const int PipelineHeaderSize = 32;

    private bool IsCompatiblePipelineCacheData(ReadOnlySpan<byte> data)
    {
        const uint headerVersionOne = 1;
        if (data.Length < PipelineHeaderSize
            || BinaryPrimitives.ReadUInt32LittleEndian(data) != PipelineHeaderSize
            || BinaryPrimitives.ReadUInt32LittleEndian(data[4..]) != headerVersionOne
            || BinaryPrimitives.ReadUInt32LittleEndian(data[8..]) != _devicePolicy.VendorId
            || BinaryPrimitives.ReadUInt32LittleEndian(data[12..]) != _devicePolicy.DeviceId)
        {
            return false;
        }

        var expectedUuid = Convert.FromHexString(_devicePolicy.PipelineCacheUuid);
        return expectedUuid.Length is 16
            && data.Slice(16, expectedUuid.Length).SequenceEqual(expectedUuid);
    }

    private bool TrySavePipelineCacheData(ReadOnlySpan<byte> data)
    {
        if (string.IsNullOrWhiteSpace(_pipelineCachePath))
        {
            return false;
        }

        var directory = Path.GetDirectoryName(_pipelineCachePath);
        if (string.IsNullOrWhiteSpace(directory))
        {
            return false;
        }

        var temporaryPath = _pipelineCachePath
            + "."
            + Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture)
            + "."
            + Guid.NewGuid().ToString("N")
            + ".tmp";
        try
        {
            Directory.CreateDirectory(directory);
            using (var stream = new FileStream(
                temporaryPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 4096,
                FileOptions.SequentialScan))
            {
                stream.Write(data);
                stream.Flush(flushToDisk: true);
            }

            File.Move(temporaryPath, _pipelineCachePath, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
        {
            LogPipelineCache($"PipelineCache[PersistenceUnavailable] {ex.Message}");
            return false;
        }
        finally
        {
            try
            {
                File.Delete(temporaryPath);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
            {
                LogPipelineCache($"PipelineCache[TemporaryCleanupUnavailable] {ex.Message}");
            }
        }
    }

    private void LogPipelineCache(string message)
    {
        _options.DiagnosticsLog?.Invoke(message);
        Trace.WriteLine($"[Duxel.Vulkan] {message}");
    }

    private void DestroyPipelineCache()
    {
        if (_pipelineCache.Handle is 0)
        {
            return;
        }

        _vk.DestroyPipelineCache(_device, _pipelineCache, null);
        _pipelineCache = default;
    }
}

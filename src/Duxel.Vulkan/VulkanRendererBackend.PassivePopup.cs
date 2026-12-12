using Duxel.Core;
using System.Numerics;
using VkBuffer = Duxel.Vulkan.Buffer;

namespace Duxel.Vulkan;

public sealed unsafe partial class VulkanRendererBackend
{
    private struct PopupMemoryBarrier
    {
        internal StructureType SType;
        internal void* PNext;
        internal AccessFlags SourceAccess, DestinationAccess;
    }
    private readonly List<OwnedPopupBitmap> _ownedPopupBitmaps = [];

    internal OwnedPopupBitmap CreateOwnedPopupBitmap()
    {
        var bitmap = new OwnedPopupBitmap(this);
        _ownedPopupBitmaps.Add(bitmap);
        return bitmap;
    }

    internal sealed class OwnedPopupBitmap(VulkanRendererBackend renderer) : IDisposable
    {
        private CommandPool _pool;
        private CommandBuffer _command;
        private Fence _ready;
        private VkBuffer _buffer;
        private DeviceMemory _memory;
        private uint* _mapped;
        private uint[] _pixels = [];
        private uint[] _projected = [];
        private (UiTextureId Output, ulong Revision, PlatformSize Size) _copied, _published;
        private Image _source;
        private Format _format;
        private bool _pending;

        internal ReadOnlyMemory<uint> LastPixels(UiTextureId output, PlatformSize extent)
            => _published.Output == output && _published.Size == extent ? _pixels : default;

        internal ReadOnlyMemory<uint> Transform(ReadOnlyMemory<uint> original, PlatformSize target, UiOwnedPopupBlit? transform)
        {
            if (transform is not { Source: var source, Destination: var destination })
                return original;
            if (_projected.Length != original.Length)
                _projected = new uint[original.Length];
            else
                _projected.AsSpan().Clear();
            var pixels = original.Span;
            var left = Math.Max(0, destination.X);
            var right = Math.Min(target.Width, destination.X + destination.Width);
            var top = Math.Max(0, destination.Y);
            var bottom = Math.Min(target.Height, destination.Y + destination.Height);
            var sourceXScale = (float)source.Width / destination.Width;
            var sourceYScale = (float)source.Height / destination.Height;
            for (var y = top; y < bottom; y++)
            {
                var sampleY = Math.Clamp((y - destination.Y + .5f) * sourceYScale - .5f + source.Y, 0, target.Height - 1);
                var row = (int)sampleY;
                var nextRow = Math.Min(target.Height - 1, row + 1);
                for (var x = left; x < right; x++)
                {
                    var sampleX = Math.Clamp((x - destination.X + .5f) * sourceXScale - .5f + source.X, 0, target.Width - 1);
                    var column = (int)sampleX;
                    var nextColumn = Math.Min(target.Width - 1, column + 1);
                    var upper = Vector4.Lerp(Unpack(pixels[row * target.Width + column]), Unpack(pixels[row * target.Width + nextColumn]), sampleX - column);
                    var lower = Vector4.Lerp(Unpack(pixels[nextRow * target.Width + column]), Unpack(pixels[nextRow * target.Width + nextColumn]), sampleX - column);
                    var pixel = Vector4.Lerp(upper, lower, sampleY - row);
                    _projected[y * target.Width + x] = (uint)(pixel.X + .5f) | ((uint)(pixel.Y + .5f) << 8)
                        | ((uint)(pixel.Z + .5f) << 16) | ((uint)(pixel.W + .5f) << 24);
                }
            }
            return _projected;

            static Vector4 Unpack(uint pixel) => new(pixel & 255, (pixel >> 8) & 255, (pixel >> 16) & 255, pixel >> 24);
        }

        internal bool TryRead(UiTextureId output, PlatformSize extent, out ReadOnlyMemory<uint> changed)
        {
            changed = default;
            if (!renderer._paintGroupOutputs.TryGetValue(output, out var group) || !group.Initialized
                || !renderer._textures.TryGetValue(output, out var surface)
                || surface.Width != extent.Width || surface.Height != extent.Height)
                return false;

            if (_pending)
            {
                if (!renderer.IsFenceComplete(_ready))
                    return false;
                _source = default;
                _pending = false;
                if (_copied.Output == output && _copied.Size == extent)
                {
                    var count = checked(extent.Width * extent.Height);
                    if (_pixels.Length != count)
                        _pixels = new uint[count];
                    CopyBgra(new(_mapped, count), _pixels, _format);
                    _published = _copied;
                    changed = _pixels;
                }
            }

            var key = (output, renderer._paintTextureRevisions[output], extent);
            if (_published == key)
                return true;

            EnsureResources(checked(extent.Width * extent.Height * sizeof(uint)));
            Check(renderer._vk.ResetCommandPool(renderer._device, _pool, 0));
            renderer.BeginCommandBufferRecording(_command);
            var toCopy = PaintGroupBarrier(surface.Image, ImageLayout.ShaderReadOnlyOptimal, ImageLayout.TransferSrcOptimal,
                AccessFlags.ColorAttachmentWriteBit | AccessFlags.ShaderReadBit, AccessFlags.TransferReadBit);
            renderer._vk.CmdPipelineBarrier(_command, PipelineStageFlags.ColorAttachmentOutputBit | PipelineStageFlags.FragmentShaderBit,
                PipelineStageFlags.TransferBit, 0, 0, null, 0, null, 1, &toCopy);
            var region = new BufferImageCopy
            {
                ImageSubresource = new() { AspectMask = ImageAspectFlags.ColorBit, LayerCount = 1 },
                ImageExtent = new((uint)extent.Width, (uint)extent.Height, 1)
            };
            renderer._vk.CmdCopyImageToBuffer(_command, surface.Image, ImageLayout.TransferSrcOptimal, _buffer, 1, &region);
            var restore = PaintGroupBarrier(surface.Image, ImageLayout.TransferSrcOptimal, ImageLayout.ShaderReadOnlyOptimal,
                AccessFlags.TransferReadBit, AccessFlags.ShaderReadBit | AccessFlags.ColorAttachmentWriteBit);
            var hostRead = new PopupMemoryBarrier
            {
                SType = StructureType.MemoryBarrier, SourceAccess = AccessFlags.TransferWriteBit, DestinationAccess = AccessFlags.HostReadBit
            };
            renderer._vk.CmdPipelineBarrier(_command, PipelineStageFlags.TransferBit,
                PipelineStageFlags.FragmentShaderBit | PipelineStageFlags.ColorAttachmentOutputBit | PipelineStageFlags.HostBit,
                0, 1, &hostRead, 0, null, 1, &restore);
            renderer.EndCommandBufferRecording(_command);
            var command = _command;
            var fence = _ready;
            var submit = new SubmitInfo { SType = StructureType.SubmitInfo, CommandBufferCount = 1, PCommandBuffers = &command };
            Check(renderer._vk.ResetFences(renderer._device, 1, &fence));
            Check(renderer._vk.QueueSubmit(renderer._graphicsQueue, 1, &submit, fence));
            _source = surface.Image;
            _format = surface.Format;
            _copied = key;
            _pending = true;
            return false;
        }

        private int _capacity;
        private void EnsureResources(int bytes)
        {
            if (_pool.Handle == 0)
            {
                var poolInfo = new CommandPoolCreateInfo
                {
                    SType = StructureType.CommandPoolCreateInfo, QueueFamilyIndex = renderer._graphicsQueueFamily
                };
                CommandPool pool;
                Check(renderer._vk.CreateCommandPool(renderer._device, &poolInfo, null, &pool));
                _pool = pool;
                var allocate = new CommandBufferAllocateInfo
                {
                    SType = StructureType.CommandBufferAllocateInfo, CommandPool = pool,
                    Level = CommandBufferLevel.Primary, CommandBufferCount = 1
                };
                CommandBuffer command;
                Check(renderer._vk.AllocateCommandBuffers(renderer._device, &allocate, &command));
                _command = command;
                var fenceInfo = new FenceCreateInfo { SType = StructureType.FenceCreateInfo };
                Fence ready;
                Check(renderer._vk.CreateFence(renderer._device, &fenceInfo, null, &ready));
                _ready = ready;
            }
            if (_capacity >= bytes)
                return;
            ReleaseBuffer();
            renderer.CreateBuffer((nuint)bytes, BufferUsageFlags.TransferDstBit,
                MemoryPropertyFlags.HostVisibleBit | MemoryPropertyFlags.HostCoherentBit, out _buffer, out _memory);
            void* mapped;
            Check(renderer._vk.MapMemory(renderer._device, _memory, 0, (nuint)bytes, 0, &mapped));
            _mapped = (uint*)mapped;
            _capacity = bytes;
        }

        private static void CopyBgra(ReadOnlySpan<uint> source, Span<uint> destination, Format format)
        {
            var swapChannels = format is Format.R8G8B8A8Unorm or Format.R8G8B8A8Srgb;
            var srgb = format is Format.B8G8R8A8Srgb or Format.R8G8B8A8Srgb;
            for (var i = 0; i < source.Length; i++)
            {
                var pixel = source[i];
                if (swapChannels)
                    pixel = (pixel & 0xFF00FF00) | ((pixel & 0x000000FF) << 16) | ((pixel & 0x00FF0000) >> 16);
                var alpha = pixel >> 24;
                destination[i] = srgb && alpha is > 0 and < 255
                    ? (pixel & 0xFF000000) | Encode(pixel & 255, alpha) | (Encode((pixel >> 8) & 255, alpha) << 8)
                        | (Encode((pixel >> 16) & 255, alpha) << 16)
                    : alpha == 0 ? 0 : pixel;
            }

            static uint Encode(uint channel, uint a)
            {
                var encoded = channel / 255f;
                var linear = encoded <= .04045f ? encoded / 12.92f : MathF.Pow((encoded + .055f) / 1.055f, 2.4f);
                var straight = MathF.Min(1, linear * 255 / a);
                var converted = straight <= .0031308f ? 12.92f * straight : 1.055f * MathF.Pow(straight, 1 / 2.4f) - .055f;
                return (uint)MathF.Round(converted * a);
            }
        }

        internal void CompleteCopyFrom(Image image)
        {
            if (_source.Handle != 0 && _source.Handle == image.Handle)
                WaitForCopy();
        }

        private void WaitForCopy()
        {
            if (!_pending)
                return;
            var fence = _ready;
            var result = renderer._vk.WaitForFences(renderer._device, 1, &fence, true, ulong.MaxValue);
            if (result != Result.ErrorDeviceLost)
                Check(result);
            _source = default;
        }

        private void ReleaseBuffer()
        {
            if (_mapped != null)
                renderer._vk.UnmapMemory(renderer._device, _memory);
            if (_buffer.Handle != 0)
                renderer._vk.DestroyBuffer(renderer._device, _buffer, null);
            if (_memory.Handle != 0)
                renderer._vk.FreeMemory(renderer._device, _memory, null);
            _mapped = null;
            _buffer = default;
            _memory = default;
            _capacity = 0;
        }

        public void Dispose()
        {
            WaitForCopy();
            ReleaseBuffer();
            if (_ready.Handle != 0)
                renderer._vk.DestroyFence(renderer._device, _ready, null);
            if (_pool.Handle != 0)
                renderer._vk.DestroyCommandPool(renderer._device, _pool, null);
            renderer._ownedPopupBitmaps.Remove(this);
        }
    }
}

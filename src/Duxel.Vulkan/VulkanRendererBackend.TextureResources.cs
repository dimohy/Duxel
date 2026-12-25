using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Duxel.Core;

namespace Duxel.Vulkan;

public sealed unsafe partial class VulkanRendererBackend
{
    private readonly Dictionary<UiTextureId, TextureResource> _textures = new();
    private readonly HashSet<UiTextureId> _colorImageTextures = [];
    private readonly HashSet<UiTextureId> _knownOpaqueMaterialTextures = [];
    private readonly Stack<uint> _freeBindlessTextureSlots = new();
    private uint _nextBindlessTextureSlot;
    private readonly nuint _fontTextureIdValue;
    private readonly nuint _whiteTextureIdValue;

    /// <summary>True when the selected Vulkan device can sample BC1, BC5 and BC7.</summary>
    public bool SupportsBcTextures => TextureFeatures.BlockCompression;
    public UiTextureFeatures TextureFeatures { get; private set; }

    private static nuint UploadAlignment(UiTextureFormat format) =>
        format.IsBlockCompressed() ? (nuint)format.BlockBytes() : 4u;

    // Reconstructing white RGB after interpolation changes the edge of a glyph.
    // Store the nonzero mask alongside alpha for linear sampling, and swizzle in the image view.
    private bool NeedsGlyphMask(in UiTextureUpdate update) => update.Format == UiTextureFormat.R8GlyphAlpha
        && (_options.FontLinearSampling || !IsFontTextureId(update.TextureId));

    private Format StorageFormat(in UiTextureUpdate update) =>
        NeedsGlyphMask(update) ? Format.R8G8Unorm : ToVkFormat(update.Format);

    private nuint StagingBytes(in UiTextureUpdate update) =>
        (nuint)update.RgbaPixels.Length * (NeedsGlyphMask(update) ? 2u : 1u);

    private void ApplyTextureUpdates(ReadOnlySpan<UiTextureUpdate> updates)
    {
        if (updates.Length is 0)
        {
            return;
        }

        // Check new formats before changing descriptors or destroying an existing image.
        foreach (ref readonly var update in updates)
        {
            if (!update.Format.IsBlockCompressed() || update.Kind == UiTextureUpdateKind.Destroy) continue;
            if (!TextureFeatures.Supports(update.Format))
                throw new NotSupportedException($"This Vulkan device does not support {update.Format} textures.");
            UiTextureLayout.ValidateBlockUpdate(update);
        }

        var hostUploadIndex = FindStartupHostUpload(updates);
        ReserveTextureUploadStaging(updates, hostUploadIndex);
        BeginUploadBatch();
        try
        {
            var lastId = default(UiTextureId);
            var hasLast = false;
            var lastKind = UiTextureUpdateKind.Create;
            var lastHasExisting = false;
            var lastExisting = default(TextureResource);
            for (var i = 0; i < updates.Length; i++)
            {
                var update = updates[i];
                // Region uploads and GPU-written textures invalidate a previous full-image proof.
                _knownOpaqueMaterialTextures.Remove(update.TextureId);
                if (update.Kind == UiTextureUpdateKind.RenderVectorScene)
                {
                    RegisterVectorScene(update);
                    hasLast = false;
                    continue;
                }
                if (update.Kind == UiTextureUpdateKind.RenderShaderBrush)
                {
                    RegisterShaderBrush(update);
                    hasLast = false;
                    continue;
                }
                if (update.Kind == UiTextureUpdateKind.RenderPaintGroup)
                {
                    RegisterPaintGroup(update);
                    continue;
                }
                if (update.Kind != UiTextureUpdateKind.Destroy && _paintGroupOutputs.ContainsKey(update.TextureId))
                    throw new ArgumentException("Paint-group outputs cannot receive ordinary pixel uploads.");
                _paintTextureRevisions[update.TextureId] = ++_paintTextureRevision;
                var wasFont = IsFontTextureId(update.TextureId);
                if (update.Kind == UiTextureUpdateKind.Create && !update.IsColorImage)
                    _colorImageTextures.Remove(update.TextureId);
                if (update.IsColorImage && update.Kind != UiTextureUpdateKind.Destroy)
                    _colorImageTextures.Add(update.TextureId);
                var samplingChanged = wasFont != IsFontTextureId(update.TextureId);
                var sameId = hasLast && update.TextureId.Equals(lastId);
                var hasExisting = lastHasExisting;
                var existing = lastExisting;
                if (!sameId)
                {
                    hasExisting = _textures.TryGetValue(update.TextureId, out existing);
                    lastHasExisting = hasExisting;
                    lastExisting = existing;
                }

                hasLast = true;
                lastId = update.TextureId;
                lastKind = update.Kind;
                var expectedFormat = StorageFormat(update);
                var glyphAlpha = expectedFormat == Format.R8Unorm && update.Format == UiTextureFormat.R8GlyphAlpha;

                switch (update.Kind)
                {
                    case UiTextureUpdateKind.Create:
                        if (hasExisting)
                        {
                            if (existing.Width != update.Width
                                || existing.Height != update.Height
                                || existing.Format != expectedFormat || samplingChanged || existing.GlyphAlpha != glyphAlpha)
                            {
                                DestroyTexture(update.TextureId);
                                lastHasExisting = false;
                                CreateOrUpdateTexture(update, true, i == hostUploadIndex);
                                _textures.TryGetValue(update.TextureId, out lastExisting);
                                lastHasExisting = true;
                            }
                            else
                            {
                                CreateOrUpdateTexture(update, false);
                                lastHasExisting = true;
                            }
                        }
                        else
                        {
                            CreateOrUpdateTexture(update, true, i == hostUploadIndex);
                            _textures.TryGetValue(update.TextureId, out lastExisting);
                            lastHasExisting = true;
                        }
                        break;
                    case UiTextureUpdateKind.Update:
                        if (update.Format.IsBlockCompressed() && !update.CoversEntireTexture &&
                            (!hasExisting || existing.Width != update.Width || existing.Height != update.Height
                                || existing.Format != expectedFormat || samplingChanged))
                            throw new InvalidOperationException("A partial BC update requires an existing matching image.");
                        if (hasExisting)
                        {
                            if (existing.Width != update.Width
                                || existing.Height != update.Height
                                || existing.Format != expectedFormat || samplingChanged || existing.GlyphAlpha != glyphAlpha)
                            {
                                DestroyTexture(update.TextureId);
                                lastHasExisting = false;
                                CreateOrUpdateTexture(update, true);
                                _textures.TryGetValue(update.TextureId, out lastExisting);
                                lastHasExisting = true;
                            }
                            else
                            {
                                var batchCount = CountConsecutiveCompatibleTextureRegionUpdates(updates.Slice(i));
                                if (batchCount > 1)
                                {
                                    UploadTextureDataBatch(existing.Image, updates.Slice(i, batchCount), ImageLayout.ShaderReadOnlyOptimal);
                                    i += batchCount - 1;
                                }
                                else
                                {
                                    CreateOrUpdateTexture(update, false);
                                }

                                lastHasExisting = true;
                            }
                        }
                        else
                        {
                            CreateOrUpdateTexture(update, true);
                            _textures.TryGetValue(update.TextureId, out lastExisting);
                            lastHasExisting = true;
                        }
                        break;
                    case UiTextureUpdateKind.Destroy:
                        DestroyTexture(update.TextureId);
                        _paintTextureRevisions.Remove(update.TextureId);
                        _colorImageTextures.Remove(update.TextureId);
                        lastHasExisting = false;
                        break;
                    default:
                        throw new InvalidOperationException($"Unsupported texture update kind: {update.Kind}.");
                }
            }
        }
        finally
        {
            EndUploadBatch();
        }
    }

    private void ReserveTextureUploadStaging(ReadOnlySpan<UiTextureUpdate> updates, int hostUploadIndex)
    {
        // Small uploads must share staging space to avoid submitting and waiting
        // each time a burst of glyph textures fills the buffer.
        nuint reservationLimit = hostUploadIndex >= 0 ? 2u * 1024 * 1024 : 512u * 1024;
        if (!_uploadBatchingEnabled || _uploadBatchDepth != 0 || updates.Length < 2
            || _stagingBufferSize >= reservationLimit)
            return;

        nuint size = 0;
        for (var i = 0; i < updates.Length; i++)
        {
            if (i == hostUploadIndex)
                continue;
            ref readonly var update = ref updates[i];
            if (update.Kind is not (UiTextureUpdateKind.Create or UiTextureUpdateKind.Update))
                continue;
            var bytes = StagingBytes(update);
            // A larger upload will size the buffer itself. A bounded reservation
            // keeps startup and mixed image batches from inflating staging memory.
            if (bytes > reservationLimit)
                return;
            size = AlignStagingUploadOffset(size, UploadAlignment(update.Format)) + bytes;
            if (size >= reservationLimit)
            {
                size = reservationLimit;
                break;
            }
        }
        if (size > _stagingBufferSize)
            EnsureStagingBuffer(size);
    }

    private void CreateOrUpdateTexture(UiTextureUpdate update, bool isCreate, bool preferHostTransfer = false)
    {
        ValidateTextureUpdateRegion(update);

        if (isCreate)
        {
            if (_textures.ContainsKey(update.TextureId))
            {
                throw new InvalidOperationException("Texture already exists.");
            }

            var resource = AcquireTextureResource(update, preferHostTransfer, out var layout, out var hostTransfer);
            _textures.Add(update.TextureId, resource);
            if (hostTransfer)
                UploadNewTextureFromHost(resource.Image, update);
            else
                UploadTextureData(resource.Image, update, layout);
            RecordOpaqueMaterialTexture(in update);
            return;
        }

        if (!_textures.TryGetValue(update.TextureId, out var existing))
        {
            throw new InvalidOperationException("Texture update requested for missing texture.");
        }

        if (existing.Width != update.Width || existing.Height != update.Height || existing.Format != StorageFormat(update))
        {
            throw new InvalidOperationException("Texture update size/format mismatch.");
        }

        UploadTextureData(existing.Image, update, ImageLayout.ShaderReadOnlyOptimal);
        RecordOpaqueMaterialTexture(in update);
    }

    private void RecordOpaqueMaterialTexture(in UiTextureUpdate update)
    {
        if (update.Format != UiTextureFormat.Rgba8Unorm || !update.CoversEntireTexture
            || IsFontTextureId(update.TextureId))
        {
            return;
        }

        if (HasOpaqueAlpha(update.RgbaPixels.Span))
            _knownOpaqueMaterialTextures.Add(update.TextureId);
    }

    private static bool HasOpaqueAlpha(ReadOnlySpan<byte> pixels)
    {
        var index = 0;
        if (Vector.IsHardwareAccelerated)
        {
            var rgba = MemoryMarshal.Cast<byte, uint>(pixels);
            var opaque = new Vector<uint>(BitConverter.IsLittleEndian ? 0xff000000u : 0x000000ffu);
            var width = Vector<uint>.Count;
            for (; index <= rgba.Length - width; index += width)
            {
                var values = new Vector<uint>(rgba[index..]);
                if (!Vector.EqualsAll(values & opaque, opaque))
                    return false;
            }
        }

        for (var alpha = index * 4 + 3; alpha < pixels.Length; alpha += 4)
            if (pixels[alpha] != byte.MaxValue)
                return false;
        return true;
    }

    private static void ValidateTextureUpdateRegion(UiTextureUpdate update)
    {
        if (update.Width <= 0 || update.Height <= 0)
        {
            throw new InvalidOperationException("Texture size must be positive.");
        }

        var regionWidth = update.EffectiveRegionWidth;
        var regionHeight = update.EffectiveRegionHeight;
        if (regionWidth <= 0
            || regionHeight <= 0
            || update.X < 0
            || update.Y < 0
            || update.X > update.Width - regionWidth
            || update.Y > update.Height - regionHeight)
        {
            throw new InvalidOperationException("Texture update region is outside texture bounds.");
        }

        var expectedLength = GetExpectedTextureDataSize(update.Format, regionWidth, regionHeight);
        if ((nuint)update.RgbaPixels.Length != expectedLength)
        {
            throw new InvalidOperationException("Texture payload size does not match the update format and region.");
        }
    }

    private TextureResource AcquireTextureResource(UiTextureUpdate update, bool preferHostTransfer, out ImageLayout uploadLayout, out bool hostTransfer)
    {
        var format = StorageFormat(update);
        var isFontTexture = IsFontTextureId(update.TextureId);
        var glyphAlpha = format == Format.R8Unorm && update.Format == UiTextureFormat.R8GlyphAlpha;
        var reusableText = !glyphAlpha && isFontTexture && update.Width <= 1024 && update.Height <= 128;
        if (reusableText && update.CoversEntireTexture && TryReuseTextTexture(update.Width, update.Height, format, out var recycled))
        {
            uploadLayout = ImageLayout.ShaderReadOnlyOptimal;
            hostTransfer = false;
            return recycled;
        }
        uploadLayout = ImageLayout.Undefined;
        var usage = ImageUsageFlags.SampledBit | ImageUsageFlags.TransferDstBit;
        if (preferHostTransfer)
            usage |= ImageUsageFlags.HostTransferBit;
        var allocationBytes = CreateBoundImage(
            update.Width,
            update.Height,
            format,
            ImageTiling.Optimal,
            usage,
            MemoryPropertyFlags.DeviceLocalBit,
            SampleCountFlags.Count1Bit,
            reusableText,
            out var image,
            out var memory,
            out var textMemory,
            out hostTransfer
        );

        var view = default(ImageView);
        try
        {
            BeforeValidationTextureImageView();
            var components = format is Format.R8Unorm or Format.R8G8Unorm
                ? new ComponentMapping(ComponentSwizzle.Red, ComponentSwizzle.Red, ComponentSwizzle.Red,
                    format == Format.R8Unorm ? ComponentSwizzle.Red : ComponentSwizzle.Green)
                : default;
            view = CreateImageView(image, format, components);
            var slotIndex = AllocateBindlessTextureSlot(view, isFontTexture);
            return new TextureResource(image, memory, view, slotIndex, update.Width, update.Height,
                format, allocationBytes, reusableText, textMemory, glyphAlpha);
        }
        catch
        {
            if (view.Handle != 0)
                _vk.DestroyImageView(_device, view, null);
            DestroyBoundImage(image, memory, textMemory);
            throw;
        }
    }

    partial void BeforeValidationTextureImageView();

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool IsFontTextureId(UiTextureId textureId)
    {
        var value = textureId.Value;
        return !_colorImageTextures.Contains(textureId) && (value == _fontTextureIdValue || value >= 1_100_000_000);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool IsWhiteTextureId(UiTextureId textureId) => textureId.Value == _whiteTextureIdValue;

    private void DestroyTextureResources()
    {
        DestroyIdleTextTextures();
        _colorImageTextures.Clear();
        if (_textures.Count is 0)
        {
            return;
        }

        var keys = new List<UiTextureId>(_textures.Keys);
        foreach (var key in keys)
        {
            DestroyTextureImmediate(key);
        }
    }

    private void DestroyTexture(UiTextureId textureId)
    {
        _knownOpaqueMaterialTextures.Remove(textureId);
        ForgetVectorScene(textureId);
        ForgetShaderBrush(textureId);
        ForgetPaintGroup(textureId);
        _paintTextureRevisions.Remove(textureId);
        if (!_textures.TryGetValue(textureId, out var resource))
        {
            return;
        }

        _textures.Remove(textureId);

        if (_frames.Length == 0)
        {
            DestroyTextureResource(resource);
            return;
        }

        var frameCount = _frames.Length;
        var frame = _frameIndex % frameCount;
        var destroyFrame = _frameIndex + frameCount;
        _frames[frame].PendingTextureDestroys.Add(new PendingTextureDestroy(resource, destroyFrame));
    }

    private void DestroyTextureImmediate(UiTextureId textureId)
    {
        _knownOpaqueMaterialTextures.Remove(textureId);
        ForgetPaintGroup(textureId);
        _paintTextureRevisions.Remove(textureId);
        if (!_textures.TryGetValue(textureId, out var resource))
        {
            return;
        }

        _textures.Remove(textureId);
        DestroyTextureResource(resource);
    }

    private void DestroyTextureResource(TextureResource resource)
    {
        // Popup submissions can borrow an output after the parent frame's fence.
        foreach (var popup in _ownedPopupPresentations)
            popup.CompleteCopyFrom(resource.Image);
        foreach (var bitmap in _ownedPopupBitmaps)
            bitmap.CompleteCopyFrom(resource.Image);
        ForgetPendingTextureShaderReadTransition(resource.Image);

        // The bindless slot is recycled once the deferred destroy point is reached,
        // so no in-flight frame can still reference it when it is rewritten.
        _freeBindlessTextureSlots.Push(resource.SlotIndex);

        if (resource.View.Handle is not 0)
        {
            DestroyRenderTargetView(resource.View);
        }

        if (resource.Image.Handle is not 0)
        {
            DestroyBoundImage(resource.Image, resource.Memory, resource.TextMemory);
        }
    }

    // The caller waited this slot's fence, and the q + N retirement deadline
    // covers the resource's last use. Later slots cannot reference a removed
    // texture; waiting them would unnecessarily serialize unrelated new frames.
    private void FlushRetiredTexturesAfterFrameFence(int frame)
    {
        if (_frames.Length == 0)
        {
            return;
        }

        var list = _frames[frame].PendingTextureDestroys;
        if (list.Count == 0)
        {
            return;
        }

        var hasDueDestroy = false;
        for (var i = 0; i < list.Count; i++)
        {
            if (_frameIndex >= list[i].DestroyFrame)
            {
                hasDueDestroy = true;
                break;
            }
        }

        if (!hasDueDestroy)
        {
            return;
        }

        var write = 0;
        for (var i = 0; i < list.Count; i++)
        {
            var entry = list[i];
            if (_frameIndex >= entry.DestroyFrame)
            {
                RecycleCompletedTextTexture(entry.Resource);
                continue;
            }

            list[write++] = entry;
        }

        if (write < list.Count)
        {
            list.RemoveRange(write, list.Count - write);
        }
    }

    private void FlushPendingTextureDestroysAll()
    {
        if (_frames.Length == 0)
        {
            return;
        }

        // The caller has already established that the device is idle or lost.
        for (var i = 0; i < _frames.Length; i++)
        {
            var list = _frames[i].PendingTextureDestroys;
            foreach (var entry in list)
            {
                DestroyTextureResource(entry.Resource);
            }
            list.Clear();
        }
    }

    private static int CountConsecutiveCompatibleTextureRegionUpdates(ReadOnlySpan<UiTextureUpdate> updates)
    {
        if (updates.Length <= 1)
        {
            return updates.Length;
        }

        var first = updates[0];
        if (first.Kind != UiTextureUpdateKind.Update || first.CoversEntireTexture)
        {
            return 1;
        }

        var count = 1;
        for (var i = 1; i < updates.Length; i++)
        {
            var candidate = updates[i];
            if (candidate.Kind != UiTextureUpdateKind.Update
                || candidate.CoversEntireTexture
                || !candidate.TextureId.Equals(first.TextureId)
                || candidate.Format != first.Format
                || candidate.IsColorImage != first.IsColorImage
                || candidate.PreserveColorChannels != first.PreserveColorChannels
                || candidate.Width != first.Width
                || candidate.Height != first.Height)
            {
                break;
            }

            var overlaps = false;
            for (var existingIndex = 0; existingIndex < count; existingIndex++)
            {
                if (TextureUpdateRegionsOverlap(candidate, updates[existingIndex]))
                {
                    overlaps = true;
                    break;
                }
            }

            if (overlaps)
            {
                break;
            }

            count++;
        }

        return count;
    }

    private static bool TextureUpdateRegionsOverlap(UiTextureUpdate left, UiTextureUpdate right)
    {
        var leftMaxX = left.X + left.EffectiveRegionWidth;
        var leftMaxY = left.Y + left.EffectiveRegionHeight;
        var rightMaxX = right.X + right.EffectiveRegionWidth;
        var rightMaxY = right.Y + right.EffectiveRegionHeight;
        return left.X < rightMaxX
            && leftMaxX > right.X
            && left.Y < rightMaxY
            && leftMaxY > right.Y;
    }

    private void UploadTextureDataBatch(Image image, ReadOnlySpan<UiTextureUpdate> updates, ImageLayout initialLayout)
    {
        if (updates.Length <= 0)
        {
            return;
        }

        if (updates.Length is 1)
        {
            UploadTextureData(image, updates[0], initialLayout);
            return;
        }

        var totalSize = 0UL;
        for (var i = 0; i < updates.Length; i++)
        {
            ValidateTextureUpdateRegion(updates[i]);
            totalSize = (ulong)AlignStagingUploadOffset(checked((nuint)totalSize));
            totalSize = checked(totalSize + (ulong)StagingBytes(updates[i]));
        }

        if (totalSize > nuint.MaxValue)
        {
            throw new InvalidOperationException("Texture update batch is too large.");
        }

        var commandBuffer = BeginStagingUpload((nuint)totalSize, out var stagingOffset, UploadAlignment(updates[0].Format));
        var regions = new BufferImageCopy[updates.Length];
        var relativeOffset = 0UL;
        for (var i = 0; i < updates.Length; i++)
        {
            var update = updates[i];
            var regionWidth = update.EffectiveRegionWidth;
            var regionHeight = update.EffectiveRegionHeight;
            var expectedBytes = StagingBytes(update);
            relativeOffset = (ulong)AlignStagingUploadOffset(checked((nuint)relativeOffset));
            var destination = new Span<byte>((byte*)_stagingMappedPtr + stagingOffset + (nuint)relativeOffset, (int)expectedBytes);
            CopyTexturePixels(update, destination);

            regions[i] = new BufferImageCopy
            {
                BufferOffset = (ulong)stagingOffset + relativeOffset,
                BufferRowLength = 0,
                BufferImageHeight = 0,
                ImageSubresource = new ImageSubresourceLayers
                {
                    AspectMask = ImageAspectFlags.ColorBit,
                    MipLevel = 0,
                    BaseArrayLayer = 0,
                    LayerCount = 1,
                },
                ImageOffset = new Offset3D(update.X, update.Y, 0),
                ImageExtent = new Extent3D((uint)regionWidth, (uint)regionHeight, 1),
            };
            relativeOffset += (ulong)expectedBytes;
        }

        try
        {
            var uploadInitialLayout = PrepareTextureUploadTransferLayout(image, initialLayout);
            if (uploadInitialLayout != ImageLayout.TransferDstOptimal)
            {
                TransitionImageLayout(commandBuffer, image, uploadInitialLayout, ImageLayout.TransferDstOptimal);
            }

            fixed (BufferImageCopy* regionsPtr = regions)
            {
                RecordUploadTextureCopyProfile(regions.Length);
                _vk.CmdCopyBufferToImage(
                    commandBuffer,
                    _stagingBuffer,
                    image,
                    ImageLayout.TransferDstOptimal,
                    (uint)regions.Length,
                    regionsPtr);
            }

            CompleteTextureUploadTransferLayout(commandBuffer, image);
        }
        finally
        {
            EndSingleTimeCommands(commandBuffer);
        }
    }

    private void UploadTextureData(Image image, UiTextureUpdate update, ImageLayout initialLayout)
    {
        ValidateTextureUpdateRegion(update);
        var regionWidth = update.EffectiveRegionWidth;
        var regionHeight = update.EffectiveRegionHeight;
        var expectedBytes = StagingBytes(update);

        var bufferSize = expectedBytes;
        var commandBuffer = BeginStagingUpload(bufferSize, out var stagingOffset, UploadAlignment(update.Format));

        CopyTexturePixels(update, new Span<byte>((byte*)_stagingMappedPtr + stagingOffset, checked((int)expectedBytes)));

        try
        {
            var uploadInitialLayout = PrepareTextureUploadTransferLayout(image, initialLayout);
            if (uploadInitialLayout != ImageLayout.TransferDstOptimal)
            {
                TransitionImageLayout(commandBuffer, image, uploadInitialLayout, ImageLayout.TransferDstOptimal);
            }

            var region = new BufferImageCopy
            {
                BufferOffset = stagingOffset,
                BufferRowLength = 0,
                BufferImageHeight = 0,
                ImageSubresource = new ImageSubresourceLayers
                {
                    AspectMask = ImageAspectFlags.ColorBit,
                    MipLevel = 0,
                    BaseArrayLayer = 0,
                    LayerCount = 1,
                },
                ImageOffset = new Offset3D(update.X, update.Y, 0),
                ImageExtent = new Extent3D((uint)regionWidth, (uint)regionHeight, 1),
            };

            RecordUploadTextureCopyProfile(1);
            _vk.CmdCopyBufferToImage(commandBuffer, _stagingBuffer, image, ImageLayout.TransferDstOptimal, 1, &region);
            CompleteTextureUploadTransferLayout(commandBuffer, image);
        }
        finally
        {
            EndSingleTimeCommands(commandBuffer);
        }
    }

    private static bool RequiresPremultiplication(in UiTextureUpdate update, bool isColorImage) => update.Format is UiTextureFormat.Rgba8Unorm or UiTextureFormat.Rgba8Srgb
        && isColorImage && !update.PreserveColorChannels;

    private void CopyTexturePixels(in UiTextureUpdate update, Span<byte> destination)
    {
        if (NeedsGlyphMask(update))
        {
            var coverage = update.RgbaPixels.Span;
            for (int i = 0; i < coverage.Length; i++)
            {
                destination[i * 2] = coverage[i] == 0 ? (byte)0 : (byte)255;
                destination[i * 2 + 1] = coverage[i];
            }
        }
        else if (RequiresPremultiplication(update, _colorImageTextures.Contains(update.TextureId)))
            UiRgba8.Premultiply(update.RgbaPixels.Span, destination);
        else
            update.RgbaPixels.Span.CopyTo(destination);
    }

    private static nuint GetExpectedTextureDataSize(UiTextureFormat format, int width, int height)
        => (nuint)UiTextureLayout.ByteCount(format, width, height);

    private uint AllocateBindlessTextureSlot(ImageView view, bool isFontTexture)
        => AllocateBindlessTextureSlot(view, isFontTexture ? _fontSampler : _imageSampler);

    private uint AllocateBindlessTextureSlot(ImageView view, Sampler sampler)
    {
        if (_freeBindlessTextureSlots.Count == 0 && _nextBindlessTextureSlot >= BindlessTextureCapacity && _idleTextTextures.Count > 0)
        {
            var oldest = _idleTextTextures[0];
            _idleTextTextures.RemoveAt(0);
            _idleTextTextureBytes -= oldest.AllocationBytes;
            DestroyTextureResource(oldest);
        }
        if (!_freeBindlessTextureSlots.TryPop(out var slot))
        {
            if (_nextBindlessTextureSlot >= BindlessTextureCapacity)
            {
                throw new InvalidOperationException(
                    $"Bindless texture capacity exceeded ({BindlessTextureCapacity} slots).");
            }

            slot = _nextBindlessTextureSlot++;
        }

        WriteBindlessTextureSlot(slot, view, sampler);
        return slot;
    }

    private void WriteBindlessTextureSlot(uint slot, ImageView view, Sampler sampler)
    {
        var imageInfo = new DescriptorImageInfo
        {
            Sampler = sampler,
            ImageView = view,
            ImageLayout = ImageLayout.ShaderReadOnlyOptimal,
        };

        var write = new WriteDescriptorSet
        {
            SType = StructureType.WriteDescriptorSet,
            DstSet = _bindlessTextureSet,
            DstBinding = 0,
            DstArrayElement = slot,
            DescriptorType = DescriptorType.CombinedImageSampler,
            DescriptorCount = 1,
            PImageInfo = &imageInfo,
        };

        _vk.UpdateDescriptorSets(_device, 1, &write, 0, null);
    }
}

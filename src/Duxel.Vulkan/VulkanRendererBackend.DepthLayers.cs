using Duxel.Core;
using System.Numerics;

namespace Duxel.Vulkan;

public sealed unsafe partial class VulkanRendererBackend
{
    private Pipeline _depthReadPipeline;
    private Pipeline _depthWritePipeline;
    private Image[] _depthLayerImages = [];
    private ImageView[] _depthLayerViews = [];
    private DeviceMemory[] _depthLayerMemory = [];
    private ulong _depthLayerAllocatedBytes;
    private readonly record struct DepthLayerScope(int Id, UiRect? Viewport);
    private readonly HashSet<DepthLayerScope> _frameDepthScopes = [];
    private bool _frameUsesDepthLayers;

    private bool PrepareDepthLayers(UiDrawData drawData)
    {
        var usesDepth = false;
        _frameDepthScopes.Clear();
        DepthLayerScope? previousScope = null;
        for (var i = 0; i < drawData.DrawLists.Count; i++)
        {
            if (drawData.DrawLists[i].Scene3D is { } scene)
            {
                if (IsScreenAlignedScene(scene) && !scene.WriteDepth)
                {
                    continue;
                }
                usesDepth = true;
                var scope = new DepthLayerScope(scene.DepthScopeId, scene.Viewport);
                if (previousScope != scope)
                {
                    if (!_frameDepthScopes.Add(scope))
                        throw new InvalidOperationException("Draw lists in a 3D depth scope must be submitted contiguously.");
                    previousScope = scope;
                }
            }
        }

        if (!usesDepth)
        {
            return false;
        }

        if (_depthReadPipeline.Handle is 0)
        {
            _vk.GetPhysicalDeviceProperties(_physicalDevice, out var properties);
            if ((properties.Limits.FramebufferDepthSampleCounts & _msaaSampleCount) == 0)
                throw new NotSupportedException("The selected MSAA count is not supported by depth attachments.");
            CreateGraphicsPipeline(createDepthVariants: true);
        }

        if (_depthLayerImages.Length != 0)
        {
            return true;
        }

        // Depth is cleared at every rendering and never presented or preserved.
        // One graphics-queue attachment suffices: the early/late dependency below
        // orders the preceding rendering's reads/writes before the next clear.
        // Retirement remains tied to the latest submitted graphics fence.
        _depthLayerImages = new Image[1];
        _depthLayerViews = new ImageView[1];
        _depthLayerMemory = new DeviceMemory[1];
        for (var i = 0; i < _depthLayerImages.Length; i++)
        {
            var imageInfo = new ImageCreateInfo
            {
                SType = StructureType.ImageCreateInfo,
                ImageType = ImageType.Type2D,
                Extent = new Extent3D(_swapchainExtent.Width, _swapchainExtent.Height, 1),
                MipLevels = 1,
                ArrayLayers = 1,
                Format = Format.D32Sfloat,
                Tiling = ImageTiling.Optimal,
                InitialLayout = ImageLayout.Undefined,
                Usage = ImageUsageFlags.DepthStencilAttachmentBit,
                Samples = _msaaSampleCount,
                SharingMode = SharingMode.Exclusive,
            };
            Image image = default;
            Check(_vk.CreateImage(_device, &imageInfo, null, &image));
            _depthLayerImages[i] = image;
            _vk.GetImageMemoryRequirements(_device, image, out var requirements);
            _depthLayerAllocatedBytes += requirements.Size;
            var allocation = new MemoryAllocateInfo
            {
                SType = StructureType.MemoryAllocateInfo,
                AllocationSize = requirements.Size,
                MemoryTypeIndex = FindMemoryType(requirements.MemoryTypeBits, MemoryPropertyFlags.DeviceLocalBit),
            };
            DeviceMemory memory = default;
            Check(_vk.AllocateMemory(_device, &allocation, null, &memory));
            _depthLayerMemory[i] = memory;
            Check(_vk.BindImageMemory(_device, image, memory, 0));
            var viewInfo = new ImageViewCreateInfo
            {
                SType = StructureType.ImageViewCreateInfo,
                Image = image,
                ViewType = ImageViewType.Type2D,
                Format = Format.D32Sfloat,
                SubresourceRange = new ImageSubresourceRange
                {
                    AspectMask = ImageAspectFlags.DepthBit,
                    LevelCount = 1,
                    LayerCount = 1,
                },
            };
            ImageView view = default;
            Check(_vk.CreateImageView(_device, &viewInfo, null, &view));
            _depthLayerViews[i] = view;
        }
        return true;
    }

    private RenderingAttachmentInfo PrepareDepthLayerAttachment(CommandBuffer commandBuffer, bool resume = false)
        => PrepareDepthLayerAttachment(commandBuffer, _depthLayerImages[0], _depthLayerViews[0], resume, _hasBackdropFilters);

    private RenderingAttachmentInfo PrepareDepthLayerAttachment(CommandBuffer commandBuffer, Image image, ImageView view,
        bool resume = false, bool preserve = false)
    {
        var barrier = new ImageMemoryBarrier
        {
            SType = StructureType.ImageMemoryBarrier,
            SrcAccessMask = AccessFlags.DepthStencilAttachmentReadBit | AccessFlags.DepthStencilAttachmentWriteBit,
            DstAccessMask = AccessFlags.DepthStencilAttachmentReadBit | AccessFlags.DepthStencilAttachmentWriteBit,
            OldLayout = resume ? ImageLayout.DepthStencilAttachmentOptimal : ImageLayout.Undefined,
            NewLayout = ImageLayout.DepthStencilAttachmentOptimal,
            SrcQueueFamilyIndex = Vk.QueueFamilyIgnored,
            DstQueueFamilyIndex = Vk.QueueFamilyIgnored,
            Image = image,
            SubresourceRange = new ImageSubresourceRange
            {
                AspectMask = ImageAspectFlags.DepthBit,
                LevelCount = 1,
                LayerCount = 1,
            },
        };
        var depthStages = PipelineStageFlags.EarlyFragmentTestsBit | PipelineStageFlags.LateFragmentTestsBit;
        _vk.CmdPipelineBarrier(commandBuffer, depthStages, depthStages, 0, 0, null, 0, null, 1, &barrier);
        return new RenderingAttachmentInfo
        {
            SType = StructureType.RenderingAttachmentInfo,
            ImageView = view,
            ImageLayout = ImageLayout.DepthStencilAttachmentOptimal,
            LoadOp = resume ? AttachmentLoadOp.Load : AttachmentLoadOp.Clear,
            StoreOp = preserve ? AttachmentStoreOp.Store : AttachmentStoreOp.DontCare,
            ClearValue = new ClearValue { DepthStencil = new ClearDepthStencilValue { Depth = 1f } },
        };
    }

    private readonly record struct LayerViewportTransform(UiRect ScreenClip, UiRect PixelViewport, Matrix4x4 Transform,
        UiLayerPlaneModel? PlaneModel = null, UiRect FractionalPixelViewport = default);
    private readonly record struct ViewportLimits(uint MaxWidth, uint MaxHeight, float MinCoordinate, float MaxCoordinate)
    {
        public bool Contains(UiRect viewport)
            => viewport.Width > 0f && viewport.Height > 0f && viewport.Width <= MaxWidth && viewport.Height <= MaxHeight
            && viewport.X >= MinCoordinate && viewport.Y >= MinCoordinate
            && viewport.X + viewport.Width <= MaxCoordinate && viewport.Y + viewport.Height <= MaxCoordinate;
    }
    private ViewportLimits _viewportLimits;
    private bool _viewportClipPlanesEnabled;
    private bool _standardSampleLocations;
    private bool CanUseDepthMask4 => _standardSampleLocations && _msaaSampleCount == SampleCountFlags.Count4Bit;

    private bool CanUseDepthMask4ForViewport(UiRect pixels) =>
        CanUseDepthMask4 && (_viewportClipPlanesEnabled ||
            (_viewportLimits.Contains(pixels) && pixels.X == MathF.Floor(pixels.X) &&
             pixels.Y == MathF.Floor(pixels.Y) && pixels.Width == MathF.Floor(pixels.Width) &&
             pixels.Height == MathF.Floor(pixels.Height)));
    private bool _hasNormalizedPlaneCamera;
    private Matrix4x4 _planeCamera;
    private UiRect? _planeCameraViewport;
    private LayerViewportTransform _normalizedPlaneCamera;

    private LayerViewportTransform GetLayerViewportTransform(UiLayer3D? scene3D, in CommandFrameContext context)
    {
        var displayWidth = context.DisplaySize.X;
        var displayHeight = context.DisplaySize.Y;
        var displayBounds = new UiRect(context.ClipOffsetX, context.ClipOffsetY, displayWidth, displayHeight);
        var viewport = scene3D?.Viewport ?? displayBounds;
        var planeModel = scene3D?.PlaneModel;
        var camera = scene3D?.Transform ?? default;
        if (planeModel.HasValue && _hasNormalizedPlaneCamera && _planeCamera == camera
            && _planeCameraViewport == scene3D?.Viewport)
            return _normalizedPlaneCamera with
            {
                PlaneModel = planeModel
            };
        // The full viewport must retain the exact framebuffer extent through layer state changes.
        var pixelViewport = scene3D?.Viewport is { } explicitViewport
            ? new UiRect((explicitViewport.X - context.ClipOffsetX) * context.ClipScaleX,
                (explicitViewport.Y - context.ClipOffsetY) * context.ClipScaleY,
                explicitViewport.Width * context.ClipScaleX, explicitViewport.Height * context.ClipScaleY)
            : new UiRect(0, 0, context.FramebufferWidth, context.FramebufferHeight);
        var transform = camera;
        UiRect fractionalPixelViewport = default;
        if (scene3D?.Viewport is { } localViewport)
        {
            var normalize = Matrix4x4.CreateScale(displayWidth / localViewport.Width, displayHeight / localViewport.Height, 1f)
                * Matrix4x4.CreateTranslation(
                    (displayWidth + 2f * (context.ClipOffsetX - localViewport.X)) / localViewport.Width - 1f,
                    (displayHeight + 2f * (context.ClipOffsetY - localViewport.Y)) / localViewport.Height - 1f, 0f);
            transform = normalize * transform;
            if (_viewportClipPlanesEnabled)
            {
                var x = MathF.Floor(pixelViewport.X);
                var y = MathF.Floor(pixelViewport.Y);
                var width = MathF.Ceiling(pixelViewport.X + pixelViewport.Width) - x;
                var height = MathF.Ceiling(pixelViewport.Y + pixelViewport.Height) - y;
                var envelope = new UiRect(x, y, width, height);
                if (envelope != pixelViewport && _viewportLimits.Contains(envelope))
                {
                    fractionalPixelViewport = pixelViewport;
                    // Move the original projection into the integer viewport without
                    // changing where it lands in framebuffer coordinates.
                    transform *= Matrix4x4.CreateScale(pixelViewport.Width / width, pixelViewport.Height / height, 1f)
                        * Matrix4x4.CreateTranslation(
                            (2f * (pixelViewport.X - x) + pixelViewport.Width) / width - 1f,
                            (2f * (pixelViewport.Y - y) + pixelViewport.Height) / height - 1f, 0f);
                    pixelViewport = envelope;
                }
            }
        }
        var result = new LayerViewportTransform(viewport, pixelViewport, transform, planeModel, fractionalPixelViewport);
        if (planeModel.HasValue)
        {
            _hasNormalizedPlaneCamera = true;
            _planeCamera = camera;
            _planeCameraViewport = scene3D?.Viewport;
            _normalizedPlaneCamera = result;
        }
        return result;
    }

    private static Matrix4x4 GetEffectiveLayerTransform(in LayerViewportTransform view, in CommandFrameContext context)
        => view.PlaneModel is { } model
            ? Matrix4x4.CreateTranslation(model.Translation.X * context.ScaleX, model.Translation.Y * context.ScaleY, 0f)
                * view.Transform * Matrix4x4.CreateTranslation(0f, 0f, model.DepthOffset)
            : view.Transform;

    private void ApplyDepthLayerState(UiLayer3D? scene3D, in CommandFrameContext context, in LayerViewportTransform layerView, ref CommandPipelineState state, bool compiled = false, bool sharedBasis = false, bool sharedCamera = false)
    {
        state.LayerScreenClip = layerView.ScreenClip;
        var pixelViewport = layerView.PixelViewport;
        if (!state.HasViewport || state.ViewportPixels != pixelViewport)
        {
            var nativeViewport = new Viewport(pixelViewport.X, pixelViewport.Y, pixelViewport.Width, pixelViewport.Height, 0f, 1f);
            _vk.CmdSetViewport(context.CommandBuffer, 0, 1, &nativeViewport);
            state.ViewportPixels = pixelViewport;
            state.HasViewport = true;
        }
        var presentationOnly = scene3D is { WriteDepth: false } presentation && IsScreenAlignedScene(presentation);
        if (scene3D is { } scene && !presentationOnly)
        {
            var scope = new DepthLayerScope(scene.DepthScopeId, scene.Viewport);
            if (!state.HasDepthScope || state.DepthScope != scope)
            {
                if (state.HasDepthScope || scene.Viewport.HasValue || scene.DepthScopeId != 0)
                    ClearDepthLayerScope(context, pixelViewport);
                state.DepthScope = scope;
                state.HasDepthScope = true;
            }
        }
        var mode = presentationOnly ? 0 : scene3D.HasValue ? (scene3D.Value.WriteDepth ? 2 : 1) + (sharedCamera ? 6 : sharedBasis ? 4 : compiled ? 2 : 0) : 0;
        if (state.DepthMode != mode)
        {
            // A compiled group selects its paint variant right after this call. Binding
            // the plain variant first would create a pipeline that may never draw.
            if (!compiled)
                _vk.CmdBindPipeline(context.CommandBuffer, PipelineBindPoint.Graphics, GetUnmaskedPipeline(mode));
            state.BindPending = compiled;
            state.DepthMode = mode;
            state.SubpixelText = false;
            state.MeshPipeline = default;
            state.MaterialDepthMask = false;
            state.CircleCutoutEnabled = false;
            state.BackdropCompositeEnabled = false;
            state.ProjectedCaptureEnabled = false;
        }
        var transform = compiled ? layerView.Transform : GetEffectiveLayerTransform(in layerView, in context);
        if (presentationOnly)
        {
            // For an ordered, screen-aligned plane with no depth writes, its
            // constant in-range Z cannot affect coverage. Reuse the common
            // pipeline and hardware scissor rather than a redundant shader variant.
            state.Layer3DEnabled = false;
            return;
        }
        state.LayerTransform = transform;
        state.LayerModelTranslation = default;
        state.LayerModelDepth = 0;
        var pushedTransform = transform;
        var depthMaskAllowed = scene3D.HasValue && CanUseDepthMask4ForViewport(pixelViewport);
        if (_viewportClipPlanesEnabled || depthMaskAllowed)
        {
            // Plane vertices have z = 0. Use the unused matrix row for bounds.
            var bounds = layerView.FractionalPixelViewport;
            if (bounds.Width == 0 && depthMaskAllowed)
                bounds = pixelViewport with { Width = -pixelViewport.Width };
            pushedTransform.M31 = bounds.X;
            pushedTransform.M32 = bounds.Y;
            pushedTransform.M33 = bounds.Width;
            pushedTransform.M34 = bounds.Height;
        }
        if (!state.HasLayerTransform || state.Layer3DEnabled != scene3D.HasValue
            || state.PushedLayerTransform != pushedTransform)
        {
            if (!state.HasLayerLocalClip)
            {
                var initialClip = default(UiRect);
                _vk.CmdPushConstants(context.CommandBuffer, _pipelineLayout, ShaderStageFlags.FragmentBit, 112, 16, &initialClip);
                state.HasLayerLocalClip = true;
                state.LayerLocalClip = initialClip;
            }
            var stages = ShaderStageFlags.VertexBit | ShaderStageFlags.FragmentBit;
            _vk.CmdPushConstants(context.CommandBuffer, _pipelineLayout, stages, 48, 64, &pushedTransform);
            _frameLayerTransformPushes++;
            state.PushedLayerTransform = pushedTransform;
            state.MeshView = 0;
            state.HasLayerTransform = true;
            state.Layer3DEnabled = scene3D.HasValue;
        }
    }

    private void ClearDepthLayerScope(in CommandFrameContext context, UiRect viewportPixels)
    {
        var left = Math.Max(0, (int)MathF.Floor(viewportPixels.X));
        var top = Math.Max(0, (int)MathF.Floor(viewportPixels.Y));
        var right = Math.Min(context.FramebufferWidthPixels, (int)MathF.Ceiling(viewportPixels.X + viewportPixels.Width));
        var bottom = Math.Min(context.FramebufferHeightPixels, (int)MathF.Ceiling(viewportPixels.Y + viewportPixels.Height));
        if (_damagePartial)
        {
            left = Math.Max(left, _damageArea.Offset.X);
            top = Math.Max(top, _damageArea.Offset.Y);
            right = Math.Min(right, _damageArea.Offset.X + (int)_damageArea.Extent.Width);
            bottom = Math.Min(bottom, _damageArea.Offset.Y + (int)_damageArea.Extent.Height);
        }
        if (right <= left || bottom <= top)
            return;
        var attachment = new ClearAttachment
        {
            AspectMask = ImageAspectFlags.DepthBit,
            ClearValue = new ClearValue { DepthStencil = new ClearDepthStencilValue { Depth = 1f } },
        };
        var rect = new ClearRect
        {
            Rect = new Rect2D(new Offset2D(left, top), new Extent2D((uint)(right - left), (uint)(bottom - top))),
            LayerCount = 1,
        };
        _vk.CmdClearAttachments(context.CommandBuffer, 1, &attachment, 1, &rect);
    }

    private void DestroyDepthLayerImages()
    {
        for (var i = 0; i < _depthLayerImages.Length; i++)
        {
            if (_depthLayerViews[i].Handle is not 0)
                DestroyRenderTargetView(_depthLayerViews[i]);
            if (_depthLayerImages[i].Handle is not 0)
                _vk.DestroyImage(_device, _depthLayerImages[i], null);
            if (_depthLayerMemory[i].Handle is not 0)
                _vk.FreeMemory(_device, _depthLayerMemory[i], null);
        }
        _depthLayerImages = [];
        _depthLayerViews = [];
        _depthLayerMemory = [];
        _depthLayerAllocatedBytes = 0;
    }
}

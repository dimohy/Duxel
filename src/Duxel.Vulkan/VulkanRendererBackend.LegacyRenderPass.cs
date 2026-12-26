namespace Duxel.Vulkan;

public sealed unsafe partial class VulkanRendererBackend
{
    private LegacyRenderPasses? _legacyRenderPasses;
    private bool _legacyPassHasDepth;
    private readonly Pipeline[] _legacyFlatPipelinesWithDepth = new Pipeline[6];

    private void BeginRendering(CommandBuffer commandBuffer, RenderingInfo* info, Extent2D targetExtent,
        Format? format = null, SampleCountFlags? samples = null)
    {
        if (_dynamicRendering is { } dynamicRendering)
        {
            dynamicRendering.CmdBeginRendering(commandBuffer, info);
            return;
        }

        _legacyPassHasDepth = info->PDepthAttachment != null;
        _legacyRenderPasses!.Begin(commandBuffer, info, targetExtent, format ?? _swapchainFormat, samples ?? _msaaSampleCount);
    }

    private void EndRendering(CommandBuffer commandBuffer)
    {
        if (_dynamicRendering is { } dynamicRendering)
        {
            dynamicRendering.CmdEndRendering(commandBuffer);
            return;
        }

        var end = new SubpassEndInfo { SType = StructureType.SubpassEndInfo };
        Vk.CmdEndRenderPass2(commandBuffer, &end);
        _legacyPassHasDepth = false;
    }

    private void DestroyRenderTargetView(ImageView view)
    {
        _legacyRenderPasses?.DestroyFramebuffersUsing(view);
        _vk.DestroyImageView(_device, view, null);
    }

    private Pipeline GetFlatPipelineWithDepth(bool cutout = false, bool backdrop = false, bool subpixelText = false)
    {
        var index = LegacyFlatPipelineIndex(cutout, backdrop, subpixelText);
        if (_legacyFlatPipelinesWithDepth[index].Handle == 0)
            CreateGraphicsPipeline(circleCutout: cutout, backdropComposite: backdrop, flatWithDepth: true, subpixelText: subpixelText);
        return _legacyFlatPipelinesWithDepth[index];
    }

    private static int LegacyFlatPipelineIndex(bool cutout, bool backdrop, bool subpixelText)
        => (cutout ? 1 : 0) + (backdrop ? 2 : subpixelText ? 4 : 0);

    private sealed class LegacyRenderPasses(Device device)
    {
        private readonly Dictionary<PassKey, RenderPass> _passes = [];
        private readonly Dictionary<FramebufferKey, Framebuffer> _framebuffers = [];

        private readonly record struct PassKey(Format Format, SampleCountFlags Samples, bool Depth,
            AttachmentLoadOp ColorLoad, AttachmentStoreOp ColorStore,
            AttachmentLoadOp DepthLoad = AttachmentLoadOp.Clear, AttachmentStoreOp DepthStore = AttachmentStoreOp.DontCare);

        private readonly record struct FramebufferKey(ulong Pass, ulong Color, ulong Resolve, ulong Depth, uint Width, uint Height);

        public RenderPass GetPipelinePass(Format format, SampleCountFlags samples, bool depth) =>
            GetPass(new(format, samples, depth, AttachmentLoadOp.Clear, AttachmentStoreOp.Store));

        public void Begin(CommandBuffer commandBuffer, RenderingInfo* info, Extent2D extent, Format format, SampleCountFlags samples)
        {
            // A shadow map has only a depth attachment.
            var hasColor = info->ColorAttachmentCount != 0;
            var color = hasColor ? info->PColorAttachments[0] : default;
            var depth = info->PDepthAttachment;
            var pass = GetPass(new(hasColor ? format : Format.Undefined, samples, depth != null,
                hasColor ? color.LoadOp : AttachmentLoadOp.Clear, hasColor ? color.StoreOp : AttachmentStoreOp.Store,
                depth == null ? AttachmentLoadOp.Clear : depth->LoadOp, depth == null ? AttachmentStoreOp.DontCare : depth->StoreOp));
            var key = new FramebufferKey(pass.Handle, color.ImageView.Handle, color.ResolveImageView.Handle,
                depth == null ? 0 : depth->ImageView.Handle, extent.Width, extent.Height);

            var attachments = stackalloc ImageView[3];
            var clears = stackalloc ClearValue[3];
            var attachmentCount = 0u;
            if (hasColor)
            {
                attachments[attachmentCount] = color.ImageView;
                clears[attachmentCount++] = color.ClearValue;
            }
            if (color.ResolveImageView.Handle != 0)
            {
                attachments[attachmentCount] = color.ResolveImageView;
                clears[attachmentCount++] = default;
            }
            if (depth != null)
            {
                attachments[attachmentCount] = depth->ImageView;
                clears[attachmentCount++] = depth->ClearValue;
            }

            if (!_framebuffers.TryGetValue(key, out var framebuffer))
            {
                var createInfo = new FramebufferCreateInfo
                {
                    SType = StructureType.FramebufferCreateInfo,
                    RenderPass = pass,
                    AttachmentCount = attachmentCount,
                    PAttachments = attachments,
                    Width = extent.Width,
                    Height = extent.Height,
                    Layers = 1,
                };
                Check(Vk.CreateFramebuffer(device, &createInfo, null, &framebuffer));
                _framebuffers.Add(key, framebuffer);
            }

            var begin = new RenderPassBeginInfo
            {
                SType = StructureType.RenderPassBeginInfo,
                RenderPass = pass,
                Framebuffer = framebuffer,
                RenderArea = info->RenderArea,
                ClearValueCount = attachmentCount,
                PClearValues = clears,
            };
            var subpassBegin = new SubpassBeginInfo
            {
                SType = StructureType.SubpassBeginInfo,
                Contents = SubpassContents.Inline,
            };
            Vk.CmdBeginRenderPass2(commandBuffer, &begin, &subpassBegin);
        }

        private RenderPass GetPass(PassKey key)
        {
            if (_passes.TryGetValue(key, out var renderPass))
                return renderPass;

            // The same explicit barriers are used by both paths. Keep each
            // attachment in its drawing layout at the pass boundaries.
            var attachments = stackalloc AttachmentDescription2[3];
            var color = new AttachmentReference2
            {
                SType = StructureType.AttachmentReference2,
                Layout = ImageLayout.ColorAttachmentOptimal,
                AspectMask = ImageAspectFlags.ColorBit,
            };
            var hasColor = key.Format != Format.Undefined;
            var attachmentCount = 0u;
            if (hasColor) attachments[attachmentCount++] = Describe(key.Format, key.Samples, color.Layout, key.ColorLoad, key.ColorStore);
            var resolve = new AttachmentReference2
            {
                SType = StructureType.AttachmentReference2,
                Layout = ImageLayout.ColorAttachmentOptimal,
                AspectMask = ImageAspectFlags.ColorBit,
            };
            var resolves = hasColor && key.Samples != SampleCountFlags.Count1Bit;
            if (resolves)
            {
                resolve.Attachment = attachmentCount;
                attachments[attachmentCount++] = Describe(key.Format, SampleCountFlags.Count1Bit, resolve.Layout,
                    AttachmentLoadOp.DontCare, AttachmentStoreOp.Store);
            }

            var depth = new AttachmentReference2
            {
                SType = StructureType.AttachmentReference2,
                Layout = ImageLayout.DepthStencilAttachmentOptimal,
                AspectMask = ImageAspectFlags.DepthBit,
            };
            if (key.Depth)
            {
                depth.Attachment = attachmentCount;
                attachments[attachmentCount++] = Describe(Format.D32Sfloat, key.Samples, depth.Layout,
                    key.DepthLoad, key.DepthStore);
            }

            var subpass = new SubpassDescription2
            {
                SType = StructureType.SubpassDescription2,
                PipelineBindPoint = PipelineBindPoint.Graphics,
                ColorAttachmentCount = hasColor ? 1u : 0u,
                PColorAttachments = &color,
                PResolveAttachments = resolves ? &resolve : null,
                PDepthStencilAttachment = key.Depth ? &depth : null,
            };

            var createInfo = new RenderPassCreateInfo2
            {
                SType = StructureType.RenderPassCreateInfo2,
                AttachmentCount = attachmentCount,
                PAttachments = attachments,
                SubpassCount = 1,
                PSubpasses = &subpass,
            };
            Check(Vk.CreateRenderPass2(device, &createInfo, null, &renderPass));
            _passes.Add(key, renderPass);
            return renderPass;
        }

        private static AttachmentDescription2 Describe(Format format, SampleCountFlags samples, ImageLayout layout,
            AttachmentLoadOp load, AttachmentStoreOp store) => new()
            {
                SType = StructureType.AttachmentDescription2,
                Format = format,
                Samples = samples,
                LoadOp = load,
                StoreOp = store,
                StencilLoadOp = AttachmentLoadOp.DontCare,
                StencilStoreOp = AttachmentStoreOp.DontCare,
                InitialLayout = layout,
                FinalLayout = layout,
            };

        public void DestroyFramebuffersUsing(ImageView view)
        {
            // The view owner calls this after retiring its submissions. Removing
            // dictionary entries preserves the enumerator on supported runtimes.
            foreach (var (key, framebuffer) in _framebuffers)
            {
                if (key.Color != view.Handle && key.Resolve != view.Handle && key.Depth != view.Handle)
                    continue;

                Vk.DestroyFramebuffer(device, framebuffer, null);
                _framebuffers.Remove(key);
            }
        }

        public void Destroy()
        {
            foreach (var framebuffer in _framebuffers.Values)
                Vk.DestroyFramebuffer(device, framebuffer, null);
            foreach (var pass in _passes.Values)
                Vk.DestroyRenderPass(device, pass, null);
        }
    }
}

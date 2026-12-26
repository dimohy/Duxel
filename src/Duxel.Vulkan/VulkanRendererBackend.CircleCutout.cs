namespace Duxel.Vulkan;

public sealed unsafe partial class VulkanRendererBackend
{
    private ShaderModule _circleCutoutVertexShaderModule;
    private ShaderModule _circleCutoutFragmentShaderModule;
    private ShaderModule _subpixelTextCutoutFragmentShaderModule;
    private readonly Pipeline[] _circleCutoutPipelines = new Pipeline[9];
    private readonly Pipeline[] _subpixelTextPipelines = new Pipeline[2];
    private readonly Pipeline[] _materialDepthMaskPipelines = new Pipeline[4];
    partial void ObserveValidationDepthMask4(int mode, bool selected);
    private readonly Pipeline[] _projectedCapturePipelines = new Pipeline[2];
    private bool _projectedPaintCapture;
    private readonly Pipeline[] _backdropPipelines = new Pipeline[18];
    private ShaderModule _backdropFragmentShaderModule;
    private ShaderModule _backdropCutoutFragmentShaderModule;

    private Pipeline GetUnmaskedPipeline(int mode) => mode switch
    {
        0 => _legacyPassHasDepth ? GetFlatPipelineWithDepth() : _graphicsPipeline,
        1 => _depthReadPipeline,
        2 => _depthWritePipeline,
        3 => GetCompiledPipeline(ref _compiledDepthReadPipeline, mode),
        4 => GetCompiledPipeline(ref _compiledDepthWritePipeline, mode),
        5 => GetCompiledPipeline(ref _sharedBasisDepthReadPipeline, mode),
        6 => GetCompiledPipeline(ref _sharedBasisDepthWritePipeline, mode),
        7 => GetCompiledPipeline(ref _sharedCameraDepthReadPipeline, mode),
        8 => GetCompiledPipeline(ref _sharedCameraDepthWritePipeline, mode),
        _ => throw new ArgumentOutOfRangeException(nameof(mode))
    };

    // Used only where other paint avoids dual-source blending.
    private Pipeline GetSubpixelTextPipeline(bool cutout)
    {
        if (_legacyPassHasDepth)
            return GetFlatPipelineWithDepth(cutout, subpixelText: true);
        ref var pipeline = ref _subpixelTextPipelines[cutout ? 1 : 0];
        if (pipeline.Handle == 0)
            CreateGraphicsPipeline(circleCutout: cutout, subpixelText: true);
        return pipeline;
    }

    // A group draws with one transform family and one depth mode, so most scenes
    // never use the other compiled variants.
    private Pipeline GetCompiledPipeline(ref Pipeline pipeline, int mode)
    {
        if (pipeline.Handle == 0)
            CreateCompiledPipeline(mode, mode is 3 or 5 or 7 ? DepthPipelines.Read : DepthPipelines.Write);
        return pipeline;
    }

    private bool HasMaterialDepthMask(int mode)
    {
        ref var pipeline = ref _materialDepthMaskPipelines[(mode - 2) / 2];
        // The ordinary mask is created together with the ordinary depth pipelines.
        if (pipeline.Handle == 0 && mode != 2 && CanUseDepthMask4)
            CreateCompiledPipeline(mode, DepthPipelines.Mask);
        return pipeline.Handle != 0;
    }

    private void CreateCompiledPipeline(int mode, DepthPipelines variant)
        => CreateGraphicsPipeline(createDepthVariants: true, compiledLayers: true,
            sharedBasis: mode is 5 or 6, sharedCamera: mode is 7 or 8, depthPipelines: variant);

    private void ApplyPaintPipeline(CommandBuffer commandBuffer, bool cutout, bool backdrop, ref CommandPipelineState state, bool opaqueMaterial = false, Pipeline mesh = default, bool subpixelText = false)
    {
        if (state.MeshView != 0 && mesh.Handle == 0)
        {
            // Meshes borrow a part of the layer transform.
            var transform = state.PushedLayerTransform;
            _vk.CmdPushConstants(commandBuffer, _pipelineLayout, MeshStages, 48, 64, &transform);
            state.MeshView = 0;
        }
        var mode = state.DepthMode;
        if (backdrop && mode is 2 or 4 or 6 or 8)
            throw new InvalidOperationException("Backdrop composition requires a depth-read material.");
        var projected = _projectedPaintCapture && !backdrop;
        if (projected && mode != 0)
            throw new InvalidOperationException("Projected capture requires flat source geometry.");
        var useMaterialDepthMask = opaqueMaterial && !cutout && !backdrop && !projected
            && mode is 2 or 4 or 6 or 8 && HasMaterialDepthMask(mode);
        // Projected and depth-tested text has the same coverage in every channel.
        subpixelText &= _limitsDualSourceBlend && _dualSourceBlendEnabled && mode == 0 && !backdrop && !projected;
        if (!state.BindPending && state.SubpixelText == subpixelText && state.MaterialDepthMask == useMaterialDepthMask && state.CircleCutoutEnabled == cutout && state.BackdropCompositeEnabled == backdrop
            && state.ProjectedCaptureEnabled == projected && state.MeshPipeline.Handle == mesh.Handle)
            return;
        Pipeline pipeline;
        if (projected)
        {
            var index = cutout ? 1 : 0;
            if (_projectedCapturePipelines[index].Handle == 0)
                CreateGraphicsPipeline(circleCutout: cutout, projectedCapture: true);
            pipeline = _projectedCapturePipelines[index];
        }
        else if (subpixelText)
        {
            pipeline = GetSubpixelTextPipeline(cutout);
        }
        else if (_legacyPassHasDepth && mode == 0 && (cutout || backdrop))
        {
            pipeline = GetFlatPipelineWithDepth(cutout, backdrop);
        }
        else if (backdrop)
        {
            var slot = mode + (cutout ? 9 : 0);
            if (_backdropPipelines[slot].Handle == 0)
                CreateGraphicsPipeline(createDepthVariants: mode != 0, compiledLayers: mode >= 3,
                    sharedBasis: mode is 5 or 6, sharedCamera: mode is 7 or 8, circleCutout: cutout,
                    backdropComposite: true);
            pipeline = _backdropPipelines[slot];
        }
        else if (cutout)
        {
            if (_circleCutoutPipelines[mode].Handle == 0)
                CreateGraphicsPipeline(createDepthVariants: mode != 0, compiledLayers: mode >= 3,
                    sharedBasis: mode is 5 or 6, sharedCamera: mode is 7 or 8, circleCutout: true);
            pipeline = _circleCutoutPipelines[mode];
        }
        else if (mesh.Handle != 0)
        {
            pipeline = mesh;
        }
        else
        {
            pipeline = useMaterialDepthMask ? _materialDepthMaskPipelines[(mode - 2) / 2] : GetUnmaskedPipeline(mode);
        }
        _vk.CmdBindPipeline(commandBuffer, PipelineBindPoint.Graphics, pipeline);
        ObserveValidationDepthMask4(mode, useMaterialDepthMask);
        state.BindPending = false;
        state.SubpixelText = subpixelText;
        state.MeshPipeline = mesh;
        state.MaterialDepthMask = useMaterialDepthMask;
        state.CircleCutoutEnabled = cutout;
        state.BackdropCompositeEnabled = backdrop;
        state.ProjectedCaptureEnabled = projected;
    }

    private uint CommandTextureIndex(in Duxel.Core.UiDrawCommand command, in TextureResource black, bool font)
    {
        if (command.SecondaryTextureId is not { } secondaryId)
            // Scalar masks (including blurred shadows) already carry final coverage.
            return black.SlotIndex | (command.TintFromTextureAlpha || (font && black.Format == Format.R8Unorm && !black.GlyphAlpha)
                ? TintFromTextureAlphaModeBit
                : (font ? SubpixelCoverageModeBit | _textBackground : 0u)
                    // With nearest sampling R8/R8 restores RGB=1 for nonzero alpha, zero otherwise.
                    | (black.GlyphAlpha || _colorImageTextures.Contains(command.TextureId) ? PremultipliedImageModeBit : 0u));
        if (!_textures.TryGetValue(secondaryId, out var secondary))
            throw new InvalidOperationException(command.IsBackdropComposite
                ? "Backdrop composition white reference texture is missing."
                : "Text shader brush texture is missing.");
        return black.SlotIndex | (secondary.SlotIndex << 16);
    }
}

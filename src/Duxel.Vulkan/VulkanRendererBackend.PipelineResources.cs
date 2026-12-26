using Duxel.Core;
using System.IO;

namespace Duxel.Vulkan;

public sealed unsafe partial class VulkanRendererBackend
{
    private static readonly byte[] VertexShaderSpirv = LoadEmbeddedShader("Duxel.Vulkan.Shaders.imgui.vert.spv");
    private static readonly byte[] FragmentShaderSpirv = LoadFragmentShader();

    private string ResolveBlendFragmentResource(string resourceName, bool channelCoverage = false)
        => UsesDualSourceBlend(channelCoverage)
            ? resourceName
            : resourceName.Replace(".frag.spv", ".single.frag.spv", StringComparison.Ordinal);

    private static byte[] LoadFragmentShader(string resourceName = "Duxel.Vulkan.Shaders.imgui.frag.spv")
    {
        var shader = LoadEmbeddedShader(resourceName);
        OverrideValidationFragmentShader(ref shader);
        return shader;
    }

    // Implemented only by the validation assembly; removed from production builds.
    static partial void OverrideValidationFragmentShader(ref byte[] shader);
    static partial void OverrideValidationOpaqueCoverage(ref bool enabled);

    private DescriptorSetLayout _descriptorSetLayout;
    private PipelineLayout _pipelineLayout;
    private Sampler _fontSampler;
    private Sampler _imageSampler;
    private Sampler _lightSampler;
    private DescriptorSet _bindlessTextureSet;

    /// <summary>
    /// Capacity of the global bindless texture array. Devices exposing the required
    /// descriptor indexing features guarantee at least 500k update-after-bind sampled
    /// images, so this fixed capacity is always within spec limits.
    /// </summary>
    private const uint BindlessTextureCapacity = 4096;
    private Pipeline _graphicsPipeline;
    private ShaderModule _vertexShaderModule;
    private ShaderModule _fragmentShaderModule;
    private ShaderModule _subpixelTextFragmentShaderModule;
    private byte[]? _inlineVertexShader;
    private byte[]? _inlineFragmentShader;
    private byte[]? _inlineSubpixelTextFragmentShader;
    private ShaderModule _depthMask4VertexShaderModule;
    private ShaderModule _depthMask4FragmentShaderModule;
    private DescriptorPool _descriptorPool;

    private unsafe void CreatePipelineLayouts()
    {
        if (_descriptorSetLayout.Handle is not 0 && _pipelineLayout.Handle is not 0 && _fontSampler.Handle is not 0 && _imageSampler.Handle is not 0 && _lightSampler.Handle is not 0)
        {
            return;
        }

        var samplerBinding = new DescriptorSetLayoutBinding
        {
            Binding = 0,
            DescriptorCount = BindlessTextureCapacity,
            DescriptorType = DescriptorType.CombinedImageSampler,
            StageFlags = ShaderStageFlags.FragmentBit,
        };

        var bindingFlags = DescriptorBindingFlags.UpdateAfterBindBit
            | DescriptorBindingFlags.UpdateUnusedWhilePendingBit
            | DescriptorBindingFlags.PartiallyBoundBit;
        var bindingFlagsInfo = new DescriptorSetLayoutBindingFlagsCreateInfo
        {
            SType = StructureType.DescriptorSetLayoutBindingFlagsCreateInfo,
            BindingCount = 1,
            PBindingFlags = &bindingFlags,
        };

        var descriptorLayoutInfo = new DescriptorSetLayoutCreateInfo
        {
            SType = StructureType.DescriptorSetLayoutCreateInfo,
            PNext = &bindingFlagsInfo,
            Flags = DescriptorSetLayoutCreateFlags.UpdateAfterBindPoolBit,
            BindingCount = 1,
            PBindings = &samplerBinding,
        };

        fixed (DescriptorSetLayout* layout = &_descriptorSetLayout)
        {
            Check(_vk.CreateDescriptorSetLayout(_device, &descriptorLayoutInfo, null, layout));
        }

        var pushConstantRanges = stackalloc PushConstantRange[2];
        // Vertex range: scale(8) + translate(8) + opacity(4) + drawMode(4)
        // + addresses(16), texture slot(4), circular-cutout offset(4), matrix(64) =112bytes.
        pushConstantRanges[0] = new PushConstantRange
        {
            StageFlags = ShaderStageFlags.VertexBit,
            Offset = 0,
            Size = 112,
        };
        // Fragment overlaps texture/mask/matrix bytes and includes the local clip at byte112.
        pushConstantRanges[1] = new PushConstantRange
        {
            StageFlags = ShaderStageFlags.FragmentBit,
            Offset = 40,
            Size = 88,
        };

        var pipelineLayoutInfo = new PipelineLayoutCreateInfo
        {
            SType = StructureType.PipelineLayoutCreateInfo,
            SetLayoutCount = 1,
            PushConstantRangeCount = 2,
            PPushConstantRanges = pushConstantRanges,
        };

        var setLayouts = stackalloc DescriptorSetLayout[1];
        setLayouts[0] = _descriptorSetLayout;
        pipelineLayoutInfo.PSetLayouts = setLayouts;

        fixed (PipelineLayout* pipelineLayout = &_pipelineLayout)
        {
            Check(_vk.CreatePipelineLayout(_device, &pipelineLayoutInfo, null, pipelineLayout));
        }

        var fontSamplerInfo = new SamplerCreateInfo
        {
            SType = StructureType.SamplerCreateInfo,
            MagFilter = _options.FontLinearSampling ? Filter.Linear : Filter.Nearest,
            MinFilter = _options.FontLinearSampling ? Filter.Linear : Filter.Nearest,
            MipmapMode = SamplerMipmapMode.Nearest,
            AddressModeU = SamplerAddressMode.ClampToEdge,
            AddressModeV = SamplerAddressMode.ClampToEdge,
            AddressModeW = SamplerAddressMode.ClampToEdge,
            MinLod = 0,
            MaxLod = 0,
            AnisotropyEnable = false,
            MaxAnisotropy = 1,
        };

        fixed (Sampler* sampler = &_fontSampler)
        {
            Check(_vk.CreateSampler(_device, &fontSamplerInfo, null, sampler));
        }

        var imageSamplerInfo = new SamplerCreateInfo
        {
            SType = StructureType.SamplerCreateInfo,
            MagFilter = Filter.Linear,
            MinFilter = Filter.Linear,
            MipmapMode = SamplerMipmapMode.Linear,
            AddressModeU = SamplerAddressMode.ClampToEdge,
            AddressModeV = SamplerAddressMode.ClampToEdge,
            AddressModeW = SamplerAddressMode.ClampToEdge,
            MinLod = 0,
            MaxLod = UiBackdropFilterDraw.MaxLevel,
            AnisotropyEnable = false,
            MaxAnisotropy = 1,
        };

        fixed (Sampler* sampler = &_imageSampler)
        {
            Check(_vk.CreateSampler(_device, &imageSamplerInfo, null, sampler));
        }

        // The cells of a light grid wrap around at the borders of its volumes.
        var lightSamplerInfo = imageSamplerInfo with
        {
            MipmapMode = SamplerMipmapMode.Nearest,
            AddressModeU = SamplerAddressMode.Repeat,
            AddressModeV = SamplerAddressMode.Repeat,
            AddressModeW = SamplerAddressMode.Repeat,
            MaxLod = 0,
        };

        fixed (Sampler* sampler = &_lightSampler)
        {
            Check(_vk.CreateSampler(_device, &lightSamplerInfo, null, sampler));
        }
    }

    private unsafe void CreateDescriptorPool()
    {
        if (_descriptorPool.Handle is not 0)
        {
            return;
        }

        var poolSizes = stackalloc DescriptorPoolSize[1];
        poolSizes[0] = new DescriptorPoolSize(DescriptorType.CombinedImageSampler, BindlessTextureCapacity);

        var poolInfo = new DescriptorPoolCreateInfo
        {
            SType = StructureType.DescriptorPoolCreateInfo,
            PoolSizeCount = 1,
            PPoolSizes = poolSizes,
            MaxSets = 1,
            Flags = DescriptorPoolCreateFlags.UpdateAfterBindBit,
        };

        fixed (DescriptorPool* pool = &_descriptorPool)
        {
            Check(_vk.CreateDescriptorPool(_device, &poolInfo, null, pool));
        }

        var layout = _descriptorSetLayout;
        var allocInfo = new DescriptorSetAllocateInfo
        {
            SType = StructureType.DescriptorSetAllocateInfo,
            DescriptorPool = _descriptorPool,
            DescriptorSetCount = 1,
            PSetLayouts = &layout,
        };

        fixed (DescriptorSet* set = &_bindlessTextureSet)
        {
            Check(_vk.AllocateDescriptorSets(_device, &allocInfo, set));
        }
    }

    private enum DepthPass { Glyph, Mesh, Shadow, Composite, Filter }

    private void CreateCustomDepthPipeline(ReadOnlySpan<byte> vertexCode, ReadOnlySpan<byte> fragmentCode, Pipeline* pipeline,
        DepthPass pass = DepthPass.Glyph, bool solid = false, bool skinned = true)
    {
        ShaderModule vertex = default, fragment = default;
        try
        {
            vertex = CreateShaderModule(vertexCode);
            if (!fragmentCode.IsEmpty) fragment = CreateShaderModule(fragmentCode);
            CreateGraphicsPipeline(customStages: new(vertex, fragment, pass, solid, skinned), customPipeline: pipeline,
                targetFormat: pass == DepthPass.Shadow ? Format.Undefined : null);
        }
        finally
        {
            if (fragment.Handle != 0)
                _vk.DestroyShaderModule(_device, fragment, null);
            if (vertex.Handle != 0)
                _vk.DestroyShaderModule(_device, vertex, null);
        }
    }

    private readonly record struct CustomDepthStages(ShaderModule Vertex, ShaderModule Fragment, DepthPass Pass, bool Solid, bool Skinned);

    [Flags]
    private enum DepthPipelines
    {
        Read = 1,
        Write = 2,
        Mask = 4,
        All = Read | Write | Mask,
    }

    private unsafe void CreateGraphicsPipeline(bool createDepthVariants = false, bool compiledLayers = false, bool sharedBasis = false, bool sharedCamera = false, bool circleCutout = false, bool backdropComposite = false, bool projectedCapture = false, CustomDepthStages? customStages = null, Pipeline* customPipeline = null, Format? targetFormat = null, bool flatWithDepth = false, DepthPipelines depthPipelines = DepthPipelines.All, bool subpixelText = false)
    {
        var dualSourceBlend = UsesDualSourceBlend(subpixelText || backdropComposite);
        if (_inlineGraphicsShaders)
        {
            _inlineVertexShader ??= LoadDefaultVertexShader();
            if (subpixelText)
                _inlineSubpixelTextFragmentShader ??= LoadDefaultFragmentShader(channelCoverage: true);
            else
                _inlineFragmentShader ??= LoadDefaultFragmentShader();
        }
        else if (subpixelText)
        {
            if (!circleCutout && _subpixelTextFragmentShaderModule.Handle == 0)
                _subpixelTextFragmentShaderModule = CreateShaderModule(LoadDefaultFragmentShader(channelCoverage: true));
        }
        else if (!flatWithDepth && !createDepthVariants && !circleCutout && !backdropComposite && !projectedCapture && customStages is null)
        {
            _vertexShaderModule = CreateShaderModule(LoadDefaultVertexShader());
            _fragmentShaderModule = CreateShaderModule(LoadDefaultFragmentShader());
        }

        if (circleCutout && _circleCutoutVertexShaderModule.Handle == 0)
        {
            _circleCutoutVertexShaderModule = CreateShaderModule(LoadEmbeddedShader(_viewportClipPlanesEnabled
                ? "Duxel.Vulkan.Shaders.imgui_cutout_viewport_clip.vert.spv"
                : "Duxel.Vulkan.Shaders.imgui_cutout.vert.spv"));
        }
        ref var cutoutFragment = ref (subpixelText ? ref _subpixelTextCutoutFragmentShaderModule : ref _circleCutoutFragmentShaderModule);
        if (circleCutout && !backdropComposite && cutoutFragment.Handle == 0)
            cutoutFragment = CreateShaderModule(LoadFragmentShader(ResolveBlendFragmentResource("Duxel.Vulkan.Shaders.imgui_cutout.frag.spv", subpixelText)));

        if (backdropComposite && _backdropFragmentShaderModule.Handle == 0)
        {
            _backdropFragmentShaderModule = CreateShaderModule(LoadFragmentShader(ResolveBlendFragmentResource("Duxel.Vulkan.Shaders.imgui_backdrop.frag.spv", channelCoverage: true)));
            _backdropCutoutFragmentShaderModule = CreateShaderModule(LoadFragmentShader(ResolveBlendFragmentResource("Duxel.Vulkan.Shaders.imgui_backdrop_cutout.frag.spv", channelCoverage: true)));
        }
        var inlineVertex = !circleCutout && customStages is null ? _inlineVertexShader : null;
        var inlineFragment = !circleCutout && !backdropComposite && customStages is null
            ? subpixelText ? _inlineSubpixelTextFragmentShader : _inlineFragmentShader : null;
        var entryPoint = VulkanMarshaling.StringToPtr("main");

        try
        {
            // IDs 0..4 select geometry and coverage modes. IDs 5..12 specialize
            // LCD text blending. Backends without raw LCD samples use level -1.
            const int count = 13;
            var blend = _textBlend.GetValueOrDefault();
            var gamma = blend.GammaRatios;
            var specializationValues = stackalloc uint[count]
            {
                createDepthVariants ? 1u : 0u, compiledLayers ? 1u : 0u,
                sharedBasis ? 1u : 0u, sharedCamera ? 1u : 0u, 0u,
                BitConverter.SingleToUInt32Bits(gamma.X), BitConverter.SingleToUInt32Bits(gamma.Y),
                BitConverter.SingleToUInt32Bits(gamma.Z), BitConverter.SingleToUInt32Bits(gamma.W),
                BitConverter.SingleToUInt32Bits(blend.EnhancedContrast),
                BitConverter.SingleToUInt32Bits(_textBlend?.SubpixelLevel ?? -1f), blend.Bgr ? 1u : 0u,
                BitConverter.SingleToUInt32Bits(_textBlend?.Gamma ?? 1f)
            };
            var specializationEntries = stackalloc SpecializationMapEntry[count];
            for (uint id = 0; id < count; id++)
                specializationEntries[id] = new() { ConstantID = id, Offset = id * sizeof(uint), Size = sizeof(uint) };
            var specialization = new SpecializationInfo
            {
                MapEntryCount = count,
                PMapEntries = specializationEntries,
                DataSize = count * sizeof(uint),
                PData = specializationValues,
            };
            // A flat capture keeps the ordinary vertex transform while its fragment
            // stage uses projected text with the same platform settings.
            var captureFragmentValues = stackalloc uint[count];
            new ReadOnlySpan<uint>(specializationValues, count).CopyTo(new Span<uint>(captureFragmentValues, count));
            captureFragmentValues[0] = 1;
            new Span<uint>(captureFragmentValues + 1, 4).Clear();
            var captureFragmentSpecialization = specialization;
            captureFragmentSpecialization.PData = captureFragmentValues;
            var vertexStage = new PipelineShaderStageCreateInfo
            {
                SType = StructureType.PipelineShaderStageCreateInfo,
                Stage = ShaderStageFlags.VertexBit,
                Module = circleCutout ? _circleCutoutVertexShaderModule : _vertexShaderModule,
                PName = entryPoint,
                PSpecializationInfo = &specialization,
            };

            var fragmentStage = new PipelineShaderStageCreateInfo
            {
                SType = StructureType.PipelineShaderStageCreateInfo,
                Stage = ShaderStageFlags.FragmentBit,
                Module = backdropComposite ? (circleCutout ? _backdropCutoutFragmentShaderModule : _backdropFragmentShaderModule)
                    : (circleCutout ? cutoutFragment : subpixelText ? _subpixelTextFragmentShaderModule : _fragmentShaderModule),
                PName = entryPoint,
                PSpecializationInfo = projectedCapture ? &captureFragmentSpecialization : &specialization,
            };

            var stages = stackalloc PipelineShaderStageCreateInfo[2];
            stages[0] = vertexStage;
            stages[1] = fragmentStage;

            // Vertex pulling: all geometry is read from buffer device addresses in
            // the vertex shader, so the pipeline has no vertex input state.
            var vertexInputInfo = new PipelineVertexInputStateCreateInfo
            {
                SType = StructureType.PipelineVertexInputStateCreateInfo,
                VertexBindingDescriptionCount = 0,
                VertexAttributeDescriptionCount = 0,
            };

            var inputAssembly = new PipelineInputAssemblyStateCreateInfo
            {
                SType = StructureType.PipelineInputAssemblyStateCreateInfo,
                Topology = PrimitiveTopology.TriangleList,
                PrimitiveRestartEnable = false,
            };

            var viewportState = new PipelineViewportStateCreateInfo
            {
                SType = StructureType.PipelineViewportStateCreateInfo,
                ViewportCount = 1,
                ScissorCount = 1,
            };

            var rasterizer = new PipelineRasterizationStateCreateInfo
            {
                SType = StructureType.PipelineRasterizationStateCreateInfo,
                DepthClampEnable = false,
                RasterizerDiscardEnable = false,
                PolygonMode = PolygonMode.Fill,
                LineWidth = 1.0f,
                CullMode = CullModeFlags.None,
                FrontFace = FrontFace.CounterClockwise,
                DepthBiasEnable = false,
                DepthBiasClamp = 0f,
                DepthBiasConstantFactor = 0f,
                DepthBiasSlopeFactor = 0f,
            };

            var multisampling = new PipelineMultisampleStateCreateInfo
            {
                SType = StructureType.PipelineMultisampleStateCreateInfo,
                RasterizationSamples = customStages?.Pass == DepthPass.Shadow ? SampleCountFlags.Count1Bit : _msaaSampleCount,
                SampleShadingEnable = false,
                MinSampleShading = 1.0f,
                PSampleMask = null,
                AlphaToCoverageEnable = false,
                AlphaToOneEnable = false,
            };

            var depthStencil = new PipelineDepthStencilStateCreateInfo
            {
                SType = StructureType.PipelineDepthStencilStateCreateInfo,
                DepthTestEnable = false,
                DepthWriteEnable = false,
                DepthCompareOp = CompareOp.Always,
                DepthBoundsTestEnable = false,
                StencilTestEnable = false,
            };

            // Unified dual-source blend: shaders output premultiplied color plus a
            // per-channel blend factor. Standard draws emit blendFactor = alpha which
            // reproduces SrcAlpha/OneMinusSrcAlpha exactly; subpixel text emits
            // per-channel ClearType coverage.
            var colorBlendAttachment = new PipelineColorBlendAttachmentState
            {
                BlendEnable = true,
                SrcColorBlendFactor = BlendFactor.One,
                DstColorBlendFactor = dualSourceBlend
                    ? BlendFactor.OneMinusSrc1Color : BlendFactor.OneMinusSrcAlpha,
                ColorBlendOp = BlendOp.Add,
                SrcAlphaBlendFactor = BlendFactor.One,
                DstAlphaBlendFactor = dualSourceBlend
                    ? BlendFactor.OneMinusSrc1Alpha : BlendFactor.OneMinusSrcAlpha,
                AlphaBlendOp = BlendOp.Add,
                ColorWriteMask = ColorComponentFlags.RBit | ColorComponentFlags.GBit | ColorComponentFlags.BBit | ColorComponentFlags.ABit,
            };

            var colorBlending = new PipelineColorBlendStateCreateInfo
            {
                SType = StructureType.PipelineColorBlendStateCreateInfo,
                LogicOpEnable = false,
                LogicOp = LogicOp.Copy,
                AttachmentCount = 1,
                PAttachments = &colorBlendAttachment,
            };

            const uint dynamicStateCount = 2u;
            var dynamicStates = stackalloc DynamicState[2];
            dynamicStates[0] = DynamicState.Viewport;
            dynamicStates[1] = DynamicState.Scissor;

            var dynamicState = new PipelineDynamicStateCreateInfo
            {
                SType = StructureType.PipelineDynamicStateCreateInfo,
                DynamicStateCount = dynamicStateCount,
                PDynamicStates = dynamicStates,
            };

            // Dynamic rendering: the pipeline declares attachment formats directly
            // instead of referencing a render pass object.
            var swapchainFormat = targetFormat ?? _swapchainFormat;
            var pipelineRenderingInfo = new PipelineRenderingCreateInfo
            {
                SType = StructureType.PipelineRenderingCreateInfo,
                ColorAttachmentCount = swapchainFormat == Format.Undefined ? 0u : 1u,
                PColorAttachmentFormats = &swapchainFormat,
                DepthAttachmentFormat = customStages?.Pass == DepthPass.Filter ? Format.Undefined : Format.D32Sfloat,
            };

            var pipelineInfo = new GraphicsPipelineCreateInfo
            {
                SType = StructureType.GraphicsPipelineCreateInfo,
                PNext = _legacyRenderPasses is null ? &pipelineRenderingInfo : null,
                StageCount = 2,
                PStages = stages,
                PVertexInputState = &vertexInputInfo,
                PInputAssemblyState = &inputAssembly,
                PViewportState = &viewportState,
                PRasterizationState = &rasterizer,
                PMultisampleState = &multisampling,
                PDepthStencilState = &depthStencil,
                PColorBlendState = &colorBlending,
                PDynamicState = &dynamicState,
                Layout = _pipelineLayout,
                RenderPass = _legacyRenderPasses?.GetPipelinePass(swapchainFormat, multisampling.RasterizationSamples,
                    createDepthVariants || customStages is { Pass: not DepthPass.Filter } || flatWithDepth) ?? default,
                Subpass = 0,
            };

            if (customStages is { } custom)
            {
                // Constant 0 is the sample count for glyphs and the test for holes in meshes. Constant 1 selects joints.
                var constants = stackalloc uint[2]
                {
                    custom.Pass == DepthPass.Glyph ? (uint)_msaaSampleCount : custom.Solid ? 0u : 1u, custom.Skinned ? 1u : 0u
                };
                var entries = stackalloc SpecializationMapEntry[2]
                {
                    new() { ConstantID = 0, Size = sizeof(uint) },
                    new() { ConstantID = 1, Offset = sizeof(uint), Size = sizeof(uint) }
                };
                var constantInfo = new SpecializationInfo
                {
                    MapEntryCount = 2, PMapEntries = entries, DataSize = 2 * sizeof(uint), PData = constants,
                };
                bool mesh = custom.Pass is DepthPass.Mesh or DepthPass.Shadow;
                stages[0].Module = custom.Vertex;
                stages[0].PSpecializationInfo = mesh ? &constantInfo : null;
                stages[1].Module = custom.Fragment;
                stages[1].PSpecializationInfo = mesh || custom.Pass == DepthPass.Glyph ? &constantInfo : null;
                if (custom.Fragment.Handle == 0) pipelineInfo.StageCount = 1;
                if (custom.Pass == DepthPass.Shadow) colorBlending.AttachmentCount = 0;
                if (custom.Pass != DepthPass.Glyph)
                {
                    colorBlendAttachment.BlendEnable = !custom.Solid;
                    colorBlendAttachment.DstColorBlendFactor = BlendFactor.OneMinusSrcAlpha;
                    colorBlendAttachment.DstAlphaBlendFactor = BlendFactor.OneMinusSrcAlpha;
                }
                depthStencil.DepthTestEnable = custom.Pass is not (DepthPass.Composite or DepthPass.Filter);
                depthStencil.DepthWriteEnable = custom.Pass is not (DepthPass.Composite or DepthPass.Filter);
                depthStencil.DepthCompareOp = CompareOp.LessOrEqual;
                Check(_vk.CreateGraphicsPipelines(_device, _pipelineCache, 1, &pipelineInfo, null, customPipeline));
                return;
            }

            if (createDepthVariants)
            {
                depthStencil.DepthTestEnable = true;
                depthStencil.DepthCompareOp = CompareOp.LessOrEqual;
                var maskModeBase = sharedCamera ? 6 : sharedBasis ? 4 : compiledLayers ? 2 : 0;
                ref var readPipeline = ref (backdropComposite ? ref _backdropPipelines[maskModeBase + 1 + (circleCutout ? 9 : 0)] : ref (circleCutout ? ref _circleCutoutPipelines[maskModeBase + 1] : ref (sharedCamera ? ref _sharedCameraDepthReadPipeline : ref (sharedBasis ? ref _sharedBasisDepthReadPipeline : ref (compiledLayers ? ref _compiledDepthReadPipeline : ref _depthReadPipeline)))));
                if ((depthPipelines & DepthPipelines.Read) != 0)
                {
                    fixed (Pipeline* pipeline = &readPipeline)
                    {
                        CreateGraphicsPipelineWithShaders(&pipelineInfo, pipeline, inlineVertex, inlineFragment);
                    }
                }

                depthStencil.DepthWriteEnable = true;
                // Analytic edge coverage must mask color AND depth samples. Material
                // translucency uses the depth-read pipeline and keeps alpha blending.
                // Even one sample needs a coverage mask, rather than translucent
                // color with an opaque depth write. Its edge precision is one bit.
                var opaqueCoverage = true;
                OverrideValidationOpaqueCoverage(ref opaqueCoverage);
                multisampling.AlphaToCoverageEnable = opaqueCoverage;
                if (opaqueCoverage && !dualSourceBlend)
                    colorBlendAttachment.DstColorBlendFactor = BlendFactor.Zero;
                specializationValues[4] = opaqueCoverage ? 1u : 0u;
                ref var writePipeline = ref (backdropComposite ? ref _backdropPipelines[maskModeBase + 2 + (circleCutout ? 9 : 0)] : ref (circleCutout ? ref _circleCutoutPipelines[maskModeBase + 2] : ref (sharedCamera ? ref _sharedCameraDepthWritePipeline : ref (sharedBasis ? ref _sharedBasisDepthWritePipeline : ref (compiledLayers ? ref _compiledDepthWritePipeline : ref _depthWritePipeline)))));
                if ((depthPipelines & DepthPipelines.Write) != 0)
                {
                    fixed (Pipeline* pipeline = &writePipeline)
                    {
                        CreateGraphicsPipelineWithShaders(&pipelineInfo, pipeline, inlineVertex, inlineFragment);
                    }
                }
                if ((depthPipelines & DepthPipelines.Mask) != 0 && opaqueCoverage && CanUseDepthMask4 && !circleCutout && !backdropComposite)
                {
                    if (_depthMask4VertexShaderModule.Handle == 0)
                        _depthMask4VertexShaderModule = CreateShaderModule(LoadEmbeddedShader(_viewportClipPlanesEnabled
                            ? "Duxel.Vulkan.Shaders.imgui_depth_mask4.vert.spv"
                            : "Duxel.Vulkan.Shaders.imgui_depth_mask4_integer.vert.spv"));
                    if (_depthMask4FragmentShaderModule.Handle == 0)
                        _depthMask4FragmentShaderModule = CreateShaderModule(LoadEmbeddedShader(ResolveBlendFragmentResource("Duxel.Vulkan.Shaders.imgui_depth_mask4.frag.spv")));
                    multisampling.AlphaToCoverageEnable = false;
                    stages[0].Module = _depthMask4VertexShaderModule;
                    stages[1].Module = _depthMask4FragmentShaderModule;
                    fixed (Pipeline* pipeline = &_materialDepthMaskPipelines[maskModeBase / 2])
                    {
                        Check(_vk.CreateGraphicsPipelines(_device, _pipelineCache, 1, &pipelineInfo, null, pipeline));
                    }
                }
            }
            else
            {
                ref var flatPipeline = ref (flatWithDepth
                    ? ref _legacyFlatPipelinesWithDepth[LegacyFlatPipelineIndex(circleCutout, backdropComposite, subpixelText)]
                    : ref (projectedCapture ? ref _projectedCapturePipelines[circleCutout ? 1 : 0]
                        : ref (backdropComposite ? ref _backdropPipelines[circleCutout ? 9 : 0]
                            : ref (subpixelText ? ref _subpixelTextPipelines[circleCutout ? 1 : 0]
                                : ref (circleCutout ? ref _circleCutoutPipelines[0] : ref _graphicsPipeline)))));
                fixed (Pipeline* pipeline = &flatPipeline)
                {
                    CreateGraphicsPipelineWithShaders(&pipelineInfo, pipeline, inlineVertex, inlineFragment);
                }
            }
        }
        finally
        {
            VulkanMarshaling.Free((nint)entryPoint);
        }
    }

    private void CreateGraphicsPipelineWithShaders(GraphicsPipelineCreateInfo* pipelineInfo, Pipeline* pipeline,
        byte[]? vertexShader, byte[]? fragmentShader)
    {
        if (vertexShader is null && fragmentShader is null)
        {
            Check(_vk.CreateGraphicsPipelines(_device, _pipelineCache, 1, pipelineInfo, null, pipeline));
            return;
        }

        var stages = stackalloc PipelineShaderStageCreateInfo[2] { pipelineInfo->PStages[0], pipelineInfo->PStages[1] };
        var createInfo = *pipelineInfo;
        createInfo.PStages = stages;
        fixed (byte* vertexCode = vertexShader, fragmentCode = fragmentShader)
        {
            var vertexModule = CreateShaderCodeInfo(vertexCode, vertexShader?.Length ?? 0);
            var fragmentModule = CreateShaderCodeInfo(fragmentCode, fragmentShader?.Length ?? 0);
            if (vertexCode != null)
                stages[0].PNext = &vertexModule;
            if (fragmentCode != null)
                stages[1].PNext = &fragmentModule;

            Check(_vk.CreateGraphicsPipelines(_device, _pipelineCache, 1, &createInfo, null, pipeline));
        }
    }

    private byte[] LoadDefaultVertexShader() => _viewportClipPlanesEnabled
        ? LoadEmbeddedShader("Duxel.Vulkan.Shaders.imgui_viewport_clip.vert.spv")
        : VertexShaderSpirv;

    private byte[] LoadDefaultFragmentShader(bool channelCoverage = false) => UsesDualSourceBlend(channelCoverage)
        ? FragmentShaderSpirv
        : LoadFragmentShader(ResolveBlendFragmentResource("Duxel.Vulkan.Shaders.imgui.frag.spv"));

    private static ShaderModuleCreateInfo CreateShaderCodeInfo(byte* code, int length) => new()
    {
        SType = StructureType.ShaderModuleCreateInfo,
        CodeSize = (nuint)length,
        PCode = (uint*)code,
    };

    private ShaderModule CreateShaderModule(ReadOnlySpan<byte> code)
    {
        unsafe
        {
            fixed (byte* codePtr = code)
            {
                var createInfo = new ShaderModuleCreateInfo
                {
                    SType = StructureType.ShaderModuleCreateInfo,
                    CodeSize = (nuint)code.Length,
                    PCode = (uint*)codePtr,
                };

                ShaderModule module = default;
                Check(_vk.CreateShaderModule(_device, &createInfo, null, &module));
                return module;
            }
        }
    }

    private static byte[] LoadEmbeddedShader(string resourceName)
    {
#if DUXEL_LINUX_SHADER_ARCHIVE
        return CompactShaderArchive.Shaders.TryGetValue(resourceName, out var shader)
            ? shader : throw new InvalidOperationException($"Embedded shader not found: {resourceName}.");
#else
        var assembly = typeof(VulkanRendererBackend).Assembly;
        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Embedded shader not found: {resourceName}.");

#if DUXEL_COMPACT
        using var compressed = new System.IO.Compression.DeflateStream(stream, System.IO.Compression.CompressionMode.Decompress);
        using var shader = new MemoryStream();
        compressed.CopyTo(shader);
        return shader.ToArray();
#else
        if (stream.Length is > int.MaxValue)
        {
            throw new InvalidOperationException($"Embedded shader too large: {resourceName}.");
        }

        var buffer = new byte[(int)stream.Length];
        stream.ReadExactly(buffer);
        return buffer;
#endif
#endif
    }
}

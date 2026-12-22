using System.Numerics;
using System.Runtime.InteropServices;
using Silk.NET.Core.Native;
using Silk.NET.Vulkan;

namespace Aigis.Render.Cinematic;

/// <summary>The Vulkan objects behind <see cref="CinematicPipeline"/>: passes, targets, pipelines, buffers.</summary>
internal sealed unsafe partial class CinematicPipeline
{
    private const Format AlbedoFormat = Format.R8G8B8A8Unorm;
    private const Format HdrFormat = Format.R16G16B16A16Sfloat;
    private const Format DepthFormat = Format.D32Sfloat;
    private const int FrameBindings = 16;
    private const ShaderStageFlags PushStages = ShaderStageFlags.VertexBit;
    private const int InstanceMinimumCapacity = 512;

    private readonly record struct Picture(Image Image, DeviceMemory Memory, ImageView View);

    private sealed record Target(RenderPass Pass, Framebuffer Framebuffer, uint Width, uint Height, Picture[] Pictures)
    {
        public ImageView View => Pictures[0].View;
    }

    private struct HostBuffer
    {
        public Silk.NET.Vulkan.Buffer Handle;
        public DeviceMemory Memory;
        public void* Mapped;
        public int Capacity;
    }

    private readonly Dictionary<string, Pipeline> _pipelines = [];
    private readonly List<ShaderModule> _modules = [];
    private readonly Dictionary<object, (Silk.NET.Vulkan.Buffer Buffer, DeviceMemory Memory, uint Count)> _geometry = new(ReferenceEqualityComparer.Instance);
    private readonly object[] _kindKeys = [new(), new(), new(), new()];
    private readonly Framebuffer[] _shadowFramebuffers = new Framebuffer[ShadowLayers];
    private readonly ImageView[] _shadowLayerViews = new ImageView[ShadowLayers];
    private readonly DescriptorSet[] _bloomSets = new DescriptorSet[BloomLevels + 1];

    private bool _ready;
    private uint _width;
    private uint _height;
    private RenderPass _shadowPass;
    private RenderPass _gbufferPass;
    private RenderPass _colourPass;
    private RenderPass _twoColourPass;
    private RenderPass _loadPass;
    private RenderPass _resolvePass;
    private DescriptorSetLayout _frameLayout;
    private DescriptorSetLayout _bloomLayout;
    private DescriptorPool _pool;
    private DescriptorSet _frameSet;
    private PipelineLayout _frameLayoutPipeline;
    private PipelineLayout _bloomLayoutPipeline;
    private Sampler _linear;
    private Sampler _nearest;
    private Sampler _skySampler;
    private Sampler _shadowSampler;
    private Picture _shadowMap;
    private HostBuffer _frameBuffer;
    private HostBuffer _instanceBuffer;

    private Picture[] _surfaces = [];
    private Picture _depth;
    private Framebuffer _gbufferFramebuffer;
    private Target _occlusion = null!;
    private Target _scatter = null!;
    private Target _lit = null!;
    private Target _reflection = null!;
    private Target _composite = null!;
    private Target _display = null!;
    private Target[] _bloom = [];

    private static readonly SkyPanorama NoSky = SkyPanorama.Solid(Vector3.Zero);
    private SkyPanorama? _residentSky;
    private Picture _sky;
    private uint _skyWidth;
    private uint _skyHeight;
    private uint _skyMips;

    // ---- made once ------------------------------------------------------------------------------

    private void EnsureFixed(RenderPass scenePass)
    {
        if (_ready)
        {
            if (scenePass.Handle != _resolvePass.Handle)
            {
                _vk.DeviceWaitIdle(_device);
                var resolve = CreateFullScreen("resolve", scenePass, 1, _frameLayoutPipeline, writesDepth: true);
                _vk.DestroyPipeline(_device, _pipelines["resolve"], null);
                _pipelines["resolve"] = resolve;
                _resolvePass = scenePass;
            }

            return;
        }

        try
        {
            MakeFixed(scenePass);
            _ready = true;
        }
        catch
        {
            DestroyFixed(); // the host draws the next frame anyway: start again from nothing rather than leak a set a frame
            throw;
        }
    }

    private void MakeFixed(RenderPass scenePass)
    {
        _linear = CreateSampler(Filter.Linear, SamplerMipmapMode.Nearest, SamplerAddressMode.ClampToEdge, compare: false);
        _nearest = CreateSampler(Filter.Nearest, SamplerMipmapMode.Nearest, SamplerAddressMode.ClampToEdge, compare: false);
        _skySampler = CreateSampler(Filter.Linear, SamplerMipmapMode.Linear, SamplerAddressMode.Repeat, compare: false);
        _shadowSampler = CreateSampler(Filter.Linear, SamplerMipmapMode.Nearest, SamplerAddressMode.ClampToEdge, compare: true);

        _shadowPass = CreatePass([], withDepth: true, AttachmentLoadOp.Clear);
        _gbufferPass = CreatePass([AlbedoFormat, HdrFormat, HdrFormat], withDepth: true, AttachmentLoadOp.Clear);
        _colourPass = CreatePass([HdrFormat], withDepth: false, AttachmentLoadOp.DontCare);
        _twoColourPass = CreatePass([HdrFormat, HdrFormat], withDepth: false, AttachmentLoadOp.DontCare);
        _loadPass = CreatePass([HdrFormat], withDepth: false, AttachmentLoadOp.Load);
        CreateShadowMap();
        CreateDescriptors();

        var gbuffer = Module("instance");
        var depthOnly = Module("instanceShadow");
        var vertex = Module("instance.vert");
        _pipelines["instance"] = CreateInstanced(vertex, gbuffer, _gbufferPass, 3, bias: false);
        _pipelines["shadow"] = CreateInstanced(vertex, depthOnly, _shadowPass, 0, bias: true);
        foreach (var name in new[] { "occlusion", "scatter", "lighting", "composite", "grade" })
        {
            _pipelines[name] = CreateFullScreen(name, _colourPass, 1, _frameLayoutPipeline, writesDepth: false);
        }

        _pipelines["reflection"] = CreateFullScreen("reflection", _twoColourPass, 2, _frameLayoutPipeline, writesDepth: false);
        _pipelines["bloomDown"] = CreateFullScreen("bloomDown", _colourPass, 1, _bloomLayoutPipeline, writesDepth: false);
        _pipelines["bloomUp"] = CreateFullScreen("bloomUp", _loadPass, 1, _bloomLayoutPipeline, writesDepth: false, blend: true);
        _pipelines["resolve"] = CreateFullScreen("resolve", scenePass, 1, _frameLayoutPipeline, writesDepth: true);
        _resolvePass = scenePass;
        _frameBuffer = CreateHostBuffer(sizeof(FrameUniform), BufferUsageFlags.UniformBufferBit);
    }

    private ShaderModule Module(string name)
    {
        var spirv = Spirv.Value[name];
        fixed (uint* code = spirv)
        {
            var info = new ShaderModuleCreateInfo { SType = StructureType.ShaderModuleCreateInfo, CodeSize = (nuint)(spirv.Length * sizeof(uint)), PCode = code };
            Check(_vk.CreateShaderModule(_device, in info, null, out var module), name);
            _modules.Add(module);
            return module;
        }
    }

    private Sampler CreateSampler(Filter filter, SamplerMipmapMode mips, SamplerAddressMode around, bool compare)
    {
        var info = new SamplerCreateInfo
        {
            SType = StructureType.SamplerCreateInfo,
            MagFilter = filter,
            MinFilter = filter,
            MipmapMode = mips,
            AddressModeU = around,
            AddressModeV = SamplerAddressMode.ClampToEdge,
            AddressModeW = SamplerAddressMode.ClampToEdge,
            MaxLod = 16f,
            CompareEnable = compare,
            CompareOp = CompareOp.LessOrEqual,
        };
        Check(_vk.CreateSampler(_device, in info, null, out var sampler), "sampler");
        return sampler;
    }

    /// <summary>A pass whose pictures end ready to be read by the next one's fragment shader.</summary>
    private RenderPass CreatePass(Format[] colours, bool withDepth, AttachmentLoadOp load)
    {
        var attachments = stackalloc AttachmentDescription[4];
        var references = stackalloc AttachmentReference[4];
        for (var i = 0; i < colours.Length; i++)
        {
            attachments[i] = new AttachmentDescription
            {
                Format = colours[i],
                Samples = SampleCountFlags.Count1Bit,
                LoadOp = load,
                StoreOp = AttachmentStoreOp.Store,
                StencilLoadOp = AttachmentLoadOp.DontCare,
                StencilStoreOp = AttachmentStoreOp.DontCare,
                InitialLayout = load == AttachmentLoadOp.Load ? ImageLayout.ShaderReadOnlyOptimal : ImageLayout.Undefined,
                FinalLayout = ImageLayout.ShaderReadOnlyOptimal,
            };
            references[i] = new AttachmentReference((uint)i, ImageLayout.ColorAttachmentOptimal);
        }

        var depthReference = new AttachmentReference((uint)colours.Length, ImageLayout.DepthStencilAttachmentOptimal);
        if (withDepth)
        {
            attachments[colours.Length] = new AttachmentDescription
            {
                Format = DepthFormat,
                Samples = SampleCountFlags.Count1Bit,
                LoadOp = AttachmentLoadOp.Clear,
                StoreOp = AttachmentStoreOp.Store,
                StencilLoadOp = AttachmentLoadOp.DontCare,
                StencilStoreOp = AttachmentStoreOp.DontCare,
                InitialLayout = ImageLayout.Undefined,
                FinalLayout = ImageLayout.DepthStencilReadOnlyOptimal,
            };
        }

        var subpass = new SubpassDescription
        {
            PipelineBindPoint = PipelineBindPoint.Graphics,
            ColorAttachmentCount = (uint)colours.Length,
            PColorAttachments = references,
            PDepthStencilAttachment = withDepth ? &depthReference : null,
        };
        const PipelineStageFlags writes = PipelineStageFlags.ColorAttachmentOutputBit | PipelineStageFlags.EarlyFragmentTestsBit | PipelineStageFlags.LateFragmentTestsBit;
        const AccessFlags written = AccessFlags.ColorAttachmentWriteBit | AccessFlags.DepthStencilAttachmentWriteBit;
        var dependencies = stackalloc SubpassDependency[2];
        dependencies[0] = new SubpassDependency
        {
            SrcSubpass = Vk.SubpassExternal,
            DstSubpass = 0,
            SrcStageMask = writes | PipelineStageFlags.FragmentShaderBit,
            DstStageMask = writes | PipelineStageFlags.FragmentShaderBit,
            SrcAccessMask = written,
            DstAccessMask = written | AccessFlags.ColorAttachmentReadBit | AccessFlags.DepthStencilAttachmentReadBit | AccessFlags.ShaderReadBit,
        };
        dependencies[1] = new SubpassDependency
        {
            SrcSubpass = 0,
            DstSubpass = Vk.SubpassExternal,
            SrcStageMask = writes,
            DstStageMask = writes | PipelineStageFlags.FragmentShaderBit,
            SrcAccessMask = written,
            DstAccessMask = written | AccessFlags.ShaderReadBit,
        };
        var info = new RenderPassCreateInfo
        {
            SType = StructureType.RenderPassCreateInfo,
            AttachmentCount = (uint)colours.Length + (withDepth ? 1u : 0u),
            PAttachments = attachments,
            SubpassCount = 1,
            PSubpasses = &subpass,
            DependencyCount = 2,
            PDependencies = dependencies,
        };
        Check(_vk.CreateRenderPass(_device, in info, null, out var pass), "render pass");
        return pass;
    }

    private void CreateShadowMap()
    {
        _shadowMap = CreatePicture(DepthFormat, ShadowSize, ShadowSize, ImageUsageFlags.DepthStencilAttachmentBit | ImageUsageFlags.SampledBit, ImageAspectFlags.DepthBit, layers: ShadowLayers);
        for (var i = 0; i < ShadowLayers; i++)
        {
            _shadowLayerViews[i] = CreateView(_shadowMap.Image, DepthFormat, ImageAspectFlags.DepthBit, ImageViewType.Type2D, (uint)i, 1, 1);
            _shadowFramebuffers[i] = CreateFramebuffer(_shadowPass, [_shadowLayerViews[i]], ShadowSize, ShadowSize);
        }
    }

    private void CreateDescriptors()
    {
        var bindings = stackalloc DescriptorSetLayoutBinding[FrameBindings];
        for (var i = 0; i < FrameBindings; i++)
        {
            bindings[i] = new DescriptorSetLayoutBinding
            {
                Binding = (uint)i,
                DescriptorType = i == 0 ? DescriptorType.UniformBuffer : DescriptorType.CombinedImageSampler,
                DescriptorCount = 1,
                StageFlags = ShaderStageFlags.FragmentBit,
            };
        }

        var frameInfo = new DescriptorSetLayoutCreateInfo { SType = StructureType.DescriptorSetLayoutCreateInfo, BindingCount = FrameBindings, PBindings = bindings };
        Check(_vk.CreateDescriptorSetLayout(_device, in frameInfo, null, out _frameLayout), "frame set layout");
        var one = new DescriptorSetLayoutBinding { Binding = 0, DescriptorType = DescriptorType.CombinedImageSampler, DescriptorCount = 1, StageFlags = ShaderStageFlags.FragmentBit };
        var bloomInfo = new DescriptorSetLayoutCreateInfo { SType = StructureType.DescriptorSetLayoutCreateInfo, BindingCount = 1, PBindings = &one };
        Check(_vk.CreateDescriptorSetLayout(_device, in bloomInfo, null, out _bloomLayout), "glow set layout");

        var sizes = stackalloc DescriptorPoolSize[2];
        sizes[0] = new DescriptorPoolSize(DescriptorType.UniformBuffer, 1);
        sizes[1] = new DescriptorPoolSize(DescriptorType.CombinedImageSampler, (uint)(FrameBindings + _bloomSets.Length));
        var poolInfo = new DescriptorPoolCreateInfo { SType = StructureType.DescriptorPoolCreateInfo, PoolSizeCount = 2, PPoolSizes = sizes, MaxSets = (uint)_bloomSets.Length + 1 };
        Check(_vk.CreateDescriptorPool(_device, in poolInfo, null, out _pool), "descriptor pool");
        _frameSet = AllocateSet(_frameLayout);
        for (var i = 0; i < _bloomSets.Length; i++)
        {
            _bloomSets[i] = AllocateSet(_bloomLayout);
        }

        _frameLayoutPipeline = CreateLayout(_frameLayout, PushStages, (uint)sizeof(Matrix4x4));
        _bloomLayoutPipeline = CreateLayout(_bloomLayout, ShaderStageFlags.FragmentBit, (uint)sizeof(Vector4));
    }

    private DescriptorSet AllocateSet(DescriptorSetLayout layout)
    {
        var info = new DescriptorSetAllocateInfo { SType = StructureType.DescriptorSetAllocateInfo, DescriptorPool = _pool, DescriptorSetCount = 1, PSetLayouts = &layout };
        Check(_vk.AllocateDescriptorSets(_device, in info, out var set), "descriptor set");
        return set;
    }

    private PipelineLayout CreateLayout(DescriptorSetLayout set, ShaderStageFlags stages, uint pushSize)
    {
        var range = new PushConstantRange { StageFlags = stages, Offset = 0, Size = pushSize };
        var info = new PipelineLayoutCreateInfo { SType = StructureType.PipelineLayoutCreateInfo, SetLayoutCount = 1, PSetLayouts = &set, PushConstantRangeCount = 1, PPushConstantRanges = &range };
        Check(_vk.CreatePipelineLayout(_device, in info, null, out var layout), "pipeline layout");
        return layout;
    }

    private Pipeline CreateInstanced(ShaderModule vertex, ShaderModule fragment, RenderPass pass, int colours, bool bias)
    {
        var bindings = stackalloc VertexInputBindingDescription[2];
        bindings[0] = new VertexInputBindingDescription(0, MeshData.FloatsPerVertex * sizeof(float), VertexInputRate.Vertex);
        bindings[1] = new VertexInputBindingDescription(1, (uint)sizeof(CinematicInstance), VertexInputRate.Instance);
        var attributes = stackalloc VertexInputAttributeDescription[9];
        attributes[0] = new VertexInputAttributeDescription(0, 0, Format.R32G32B32Sfloat, 0);
        attributes[1] = new VertexInputAttributeDescription(1, 0, Format.R32G32B32Sfloat, 3 * sizeof(float));
        for (var i = 0; i < 7; i++)
        {
            attributes[2 + i] = new VertexInputAttributeDescription((uint)(2 + i), 1, Format.R32G32B32A32Sfloat, (uint)(i * sizeof(Vector4)));
        }

        var input = new PipelineVertexInputStateCreateInfo
        {
            SType = StructureType.PipelineVertexInputStateCreateInfo,
            VertexBindingDescriptionCount = 2,
            PVertexBindingDescriptions = bindings,
            VertexAttributeDescriptionCount = 9,
            PVertexAttributeDescriptions = attributes,
        };
        var depth = new PipelineDepthStencilStateCreateInfo { SType = StructureType.PipelineDepthStencilStateCreateInfo, DepthTestEnable = true, DepthWriteEnable = true, DepthCompareOp = CompareOp.LessOrEqual };
        return CreatePipeline(vertex, fragment, pass, colours, _frameLayoutPipeline, input, depth, blend: false, bias);
    }

    private Pipeline CreateFullScreen(string name, RenderPass pass, int colours, PipelineLayout layout, bool writesDepth, bool blend = false)
    {
        var input = new PipelineVertexInputStateCreateInfo { SType = StructureType.PipelineVertexInputStateCreateInfo };
        var depth = new PipelineDepthStencilStateCreateInfo { SType = StructureType.PipelineDepthStencilStateCreateInfo, DepthTestEnable = writesDepth, DepthWriteEnable = writesDepth, DepthCompareOp = CompareOp.Always };
        return CreatePipeline(Module("fullscreen.vert"), Module(name), pass, colours, layout, input, depth, blend, bias: false);
    }

    private Pipeline CreatePipeline(
        ShaderModule vertex, ShaderModule fragment, RenderPass pass, int colours, PipelineLayout layout,
        PipelineVertexInputStateCreateInfo input, PipelineDepthStencilStateCreateInfo depth, bool blend, bool bias)
    {
        var entry = (byte*)SilkMarshal.StringToPtr("main");
        try
        {
            var stages = stackalloc PipelineShaderStageCreateInfo[2];
            stages[0] = new PipelineShaderStageCreateInfo { SType = StructureType.PipelineShaderStageCreateInfo, Stage = ShaderStageFlags.VertexBit, Module = vertex, PName = entry };
            stages[1] = new PipelineShaderStageCreateInfo { SType = StructureType.PipelineShaderStageCreateInfo, Stage = ShaderStageFlags.FragmentBit, Module = fragment, PName = entry };
            var assembly = new PipelineInputAssemblyStateCreateInfo { SType = StructureType.PipelineInputAssemblyStateCreateInfo, Topology = PrimitiveTopology.TriangleList };
            var viewport = new PipelineViewportStateCreateInfo { SType = StructureType.PipelineViewportStateCreateInfo, ViewportCount = 1, ScissorCount = 1 };
            var raster = new PipelineRasterizationStateCreateInfo
            {
                SType = StructureType.PipelineRasterizationStateCreateInfo,
                PolygonMode = PolygonMode.Fill,
                CullMode = CullModeFlags.None,
                FrontFace = FrontFace.CounterClockwise,
                LineWidth = 1f,
                DepthBiasEnable = bias,
                DepthBiasSlopeFactor = 1.5f,
                DepthBiasConstantFactor = 1f,
            };
            var multisample = new PipelineMultisampleStateCreateInfo { SType = StructureType.PipelineMultisampleStateCreateInfo, RasterizationSamples = SampleCountFlags.Count1Bit, MinSampleShading = 1f };
            var attachments = stackalloc PipelineColorBlendAttachmentState[3];
            for (var i = 0; i < colours; i++)
            {
                attachments[i] = new PipelineColorBlendAttachmentState
                {
                    ColorWriteMask = ColorComponentFlags.RBit | ColorComponentFlags.GBit | ColorComponentFlags.BBit | ColorComponentFlags.ABit,
                    BlendEnable = blend,
                    SrcColorBlendFactor = BlendFactor.SrcAlpha,
                    DstColorBlendFactor = BlendFactor.OneMinusSrcAlpha,
                    ColorBlendOp = BlendOp.Add,
                    SrcAlphaBlendFactor = BlendFactor.Zero,
                    DstAlphaBlendFactor = BlendFactor.One,
                    AlphaBlendOp = BlendOp.Add,
                };
            }

            var colourBlend = new PipelineColorBlendStateCreateInfo { SType = StructureType.PipelineColorBlendStateCreateInfo, AttachmentCount = (uint)colours, PAttachments = attachments };
            var dynamics = stackalloc DynamicState[2] { DynamicState.Viewport, DynamicState.Scissor };
            var dynamic = new PipelineDynamicStateCreateInfo { SType = StructureType.PipelineDynamicStateCreateInfo, DynamicStateCount = 2, PDynamicStates = dynamics };
            var info = new GraphicsPipelineCreateInfo
            {
                SType = StructureType.GraphicsPipelineCreateInfo,
                StageCount = 2,
                PStages = stages,
                PVertexInputState = &input,
                PInputAssemblyState = &assembly,
                PViewportState = &viewport,
                PRasterizationState = &raster,
                PMultisampleState = &multisample,
                PDepthStencilState = &depth,
                PColorBlendState = &colourBlend,
                PDynamicState = &dynamic,
                Layout = layout,
                RenderPass = pass,
            };
            Check(_vk.CreateGraphicsPipelines(_device, default, 1, in info, null, out var pipeline), "pipeline");
            return pipeline;
        }
        finally
        {
            SilkMarshal.Free((nint)entry);
        }
    }

    // ---- sized to the picture -------------------------------------------------------------------

    private void EnsureTargets(uint width, uint height)
    {
        if (width == _width && height == _height && _bloom.Length > 0)
        {
            return;
        }

        _vk.DeviceWaitIdle(_device);
        DestroyTargets();
        try
        {
            MakeTargets(width, height);
        }
        catch
        {
            DestroyTargets();
            throw;
        }
    }

    private void MakeTargets(uint width, uint height)
    {
        _width = width;
        _height = height;
        const ImageUsageFlags usage = ImageUsageFlags.ColorAttachmentBit | ImageUsageFlags.SampledBit;
        _surfaces =
        [
            CreatePicture(AlbedoFormat, width, height, usage, ImageAspectFlags.ColorBit),
            CreatePicture(HdrFormat, width, height, usage, ImageAspectFlags.ColorBit),
            CreatePicture(HdrFormat, width, height, usage, ImageAspectFlags.ColorBit),
        ];
        _depth = CreatePicture(DepthFormat, width, height, ImageUsageFlags.DepthStencilAttachmentBit | ImageUsageFlags.SampledBit, ImageAspectFlags.DepthBit);
        _gbufferFramebuffer = CreateFramebuffer(_gbufferPass, [_surfaces[0].View, _surfaces[1].View, _surfaces[2].View, _depth.View], width, height);
        var (halfWidth, halfHeight) = ((width + 1) / 2, (height + 1) / 2);
        _occlusion = CreateTarget(_colourPass, halfWidth, halfHeight, 1);
        _scatter = CreateTarget(_colourPass, halfWidth, halfHeight, 1);
        _reflection = CreateTarget(_twoColourPass, halfWidth, halfHeight, 2);
        _lit = CreateTarget(_colourPass, width, height, 1);
        _composite = CreateTarget(_colourPass, width, height, 1);
        _display = CreateTarget(_colourPass, width, height, 1);
        _bloom = new Target[BloomLevels];
        for (var i = 0; i < BloomLevels; i++)
        {
            _bloom[i] = CreateTarget(_colourPass, Math.Max(1u, width >> (i + 1)), Math.Max(1u, height >> (i + 1)), 1);
        }

        var info = stackalloc DescriptorImageInfo[1];
        for (var i = 0; i < _bloomSets.Length; i++)
        {
            info[0] = new DescriptorImageInfo(_linear, i == 0 ? _composite.View : _bloom[i - 1].View, ImageLayout.ShaderReadOnlyOptimal);
            var write = new WriteDescriptorSet { SType = StructureType.WriteDescriptorSet, DstSet = _bloomSets[i], DescriptorCount = 1, DescriptorType = DescriptorType.CombinedImageSampler, PImageInfo = info };
            _vk.UpdateDescriptorSets(_device, 1, in write, 0, null);
        }
    }

    private Target CreateTarget(RenderPass pass, uint width, uint height, int pictures)
    {
        var made = new Picture[pictures];
        try
        {
            for (var i = 0; i < pictures; i++)
            {
                made[i] = CreatePicture(HdrFormat, width, height, ImageUsageFlags.ColorAttachmentBit | ImageUsageFlags.SampledBit, ImageAspectFlags.ColorBit);
            }

            return new Target(pass, CreateFramebuffer(pass, [.. made.Select(p => p.View)], width, height), width, height, made);
        }
        catch
        {
            Array.ForEach(made, p => Destroy(p));
            throw;
        }
    }

    private Framebuffer CreateFramebuffer(RenderPass pass, ReadOnlySpan<ImageView> views, uint width, uint height)
    {
        fixed (ImageView* attachments = views)
        {
            var info = new FramebufferCreateInfo { SType = StructureType.FramebufferCreateInfo, RenderPass = pass, AttachmentCount = (uint)views.Length, PAttachments = attachments, Width = width, Height = height, Layers = 1 };
            Check(_vk.CreateFramebuffer(_device, in info, null, out var framebuffer), "framebuffer");
            return framebuffer;
        }
    }

    private void WriteFrameSet(SurfaceTextureArray textures)
    {
        const ImageLayout read = ImageLayout.ShaderReadOnlyOptimal;
        const ImageLayout readDepth = ImageLayout.DepthStencilReadOnlyOptimal;
        var images = stackalloc DescriptorImageInfo[FrameBindings];
        images[1] = new DescriptorImageInfo(_skySampler, _sky.View, read);
        images[2] = new DescriptorImageInfo(_shadowSampler, _shadowMap.View, readDepth);
        images[3] = new DescriptorImageInfo(textures.Sampler, textures.View, read);
        images[4] = new DescriptorImageInfo(_nearest, _surfaces[0].View, read);
        images[5] = new DescriptorImageInfo(_nearest, _surfaces[1].View, read);
        images[6] = new DescriptorImageInfo(_nearest, _surfaces[2].View, read);
        images[7] = new DescriptorImageInfo(_nearest, _depth.View, readDepth);
        images[8] = new DescriptorImageInfo(_linear, _occlusion.View, read);
        images[9] = new DescriptorImageInfo(_linear, _lit.View, read);
        images[10] = new DescriptorImageInfo(_linear, _scatter.View, read);
        images[11] = new DescriptorImageInfo(_linear, _reflection.View, read);
        images[12] = new DescriptorImageInfo(_linear, _reflection.Pictures[1].View, read);
        images[13] = new DescriptorImageInfo(_linear, _composite.View, read);
        images[14] = new DescriptorImageInfo(_linear, _bloom[0].View, read);
        images[15] = new DescriptorImageInfo(_linear, _display.View, read);
        var buffer = new DescriptorBufferInfo(_frameBuffer.Handle, 0, (ulong)sizeof(FrameUniform));
        var writes = stackalloc WriteDescriptorSet[FrameBindings];
        for (var i = 0; i < FrameBindings; i++)
        {
            writes[i] = new WriteDescriptorSet
            {
                SType = StructureType.WriteDescriptorSet,
                DstSet = _frameSet,
                DstBinding = (uint)i,
                DescriptorCount = 1,
                DescriptorType = i == 0 ? DescriptorType.UniformBuffer : DescriptorType.CombinedImageSampler,
                PBufferInfo = i == 0 ? &buffer : null,
                PImageInfo = i == 0 ? null : &images[i],
            };
        }

        _vk.UpdateDescriptorSets(_device, FrameBindings, writes, 0, null);
    }

    // ---- uploads --------------------------------------------------------------------------------

    private void UploadInstances(ReadOnlySpan<CinematicInstance> data)
    {
        if (data.Length == 0)
        {
            return;
        }

        if (_instanceBuffer.Capacity < data.Length)
        {
            DestroyHostBuffer(ref _instanceBuffer);
            var capacity = Math.Max(InstanceMinimumCapacity, data.Length * 2);
            _instanceBuffer = CreateHostBuffer(capacity * sizeof(CinematicInstance), BufferUsageFlags.VertexBufferBit);
            _instanceBuffer.Capacity = capacity;
        }

        data.CopyTo(new Span<CinematicInstance>(_instanceBuffer.Mapped, data.Length));
    }

    private object KeyOf(in CinematicBatch batch) => batch.Mesh ?? _kindKeys[(int)batch.Kind];

    private (Silk.NET.Vulkan.Buffer Buffer, uint Count) Geometry(in CinematicBatch batch)
    {
        var (buffer, _, count) = _geometry[KeyOf(batch)];
        return (buffer, count);
    }

    private void EnsureGeometry(in CinematicBatch batch)
    {
        var key = KeyOf(batch);
        if (_geometry.ContainsKey(key))
        {
            return;
        }

        var vertices = batch.Mesh?.Vertices ?? batch.Kind switch
        {
            PrimitiveKind.Cube => PrimitiveMeshes.BuildCubeVertices(),
            PrimitiveKind.Sphere => PrimitiveMeshes.BuildSphereVertices(),
            PrimitiveKind.Capsule => PrimitiveMeshes.BuildCapsuleVertices(),
            _ => PrimitiveMeshes.BuildCylinderVertices(),
        };
        var bytes = MemoryMarshal.AsBytes(vertices.AsSpan());
        var size = Math.Max(4, bytes.Length);
        var (buffer, memory) = CreateBuffer((ulong)size, BufferUsageFlags.VertexBufferBit | BufferUsageFlags.TransferDstBit, MemoryPropertyFlags.DeviceLocalBit);
        var staging = CreateHostBuffer(size, BufferUsageFlags.TransferSrcBit);
        bytes.CopyTo(new Span<byte>(staging.Mapped, size));
        OneShot(cmd =>
        {
            var region = new BufferCopy(0, 0, (ulong)size);
            _vk.CmdCopyBuffer(cmd, staging.Handle, buffer, 1, in region);
        });
        DestroyHostBuffer(ref staging);
        _geometry.Add(key, (buffer, memory, (uint)(vertices.Length / MeshData.FloatsPerVertex)));
    }

    private void EnsureSky(SkyPanorama? wanted)
    {
        var sky = wanted ?? NoSky;
        if (ReferenceEquals(sky, _residentSky))
        {
            return;
        }

        // The new sky is whole before the old one goes, so a failure leaves the old one standing.
        var levels = BuildMips(sky);
        var mips = (uint)levels.Count;
        var made = CreatePicture(HdrFormat, (uint)sky.Width, (uint)sky.Height, ImageUsageFlags.SampledBit | ImageUsageFlags.TransferDstBit, ImageAspectFlags.ColorBit, mips: mips);
        try
        {
            UploadSky(made.Image, levels);
        }
        catch
        {
            Destroy(made);
            throw;
        }

        if (_residentSky is not null)
        {
            _vk.DeviceWaitIdle(_device);
            Destroy(_sky);
        }

        (_sky, _skyWidth, _skyHeight, _skyMips, _residentSky) = (made, (uint)sky.Width, (uint)sky.Height, mips, sky);
    }

    private void UploadSky(Image image, List<(int Width, int Height, Half[] Texels)> levels)
    {
        var mips = (uint)levels.Count;
        var total = levels.Sum(l => l.Texels.Length) * sizeof(Half);
        var staging = CreateHostBuffer(total, BufferUsageFlags.TransferSrcBit);
        var regions = new BufferImageCopy[levels.Count];
        var offset = 0;
        for (var i = 0; i < levels.Count; i++)
        {
            var (w, h, texels) = levels[i];
            texels.CopyTo(new Span<Half>((byte*)staging.Mapped + offset, texels.Length));
            regions[i] = new BufferImageCopy
            {
                BufferOffset = (ulong)offset,
                ImageSubresource = new ImageSubresourceLayers(ImageAspectFlags.ColorBit, (uint)i, 0, 1),
                ImageExtent = new Extent3D((uint)w, (uint)h, 1),
            };
            offset += texels.Length * sizeof(Half);
        }

        try
        {
            OneShot(cmd =>
            {
                Barrier(cmd, image, mips, ImageLayout.Undefined, ImageLayout.TransferDstOptimal, AccessFlags.None, AccessFlags.TransferWriteBit, PipelineStageFlags.TopOfPipeBit, PipelineStageFlags.TransferBit);
                fixed (BufferImageCopy* r = regions)
                {
                    _vk.CmdCopyBufferToImage(cmd, staging.Handle, image, ImageLayout.TransferDstOptimal, (uint)regions.Length, r);
                }

                Barrier(cmd, image, mips, ImageLayout.TransferDstOptimal, ImageLayout.ShaderReadOnlyOptimal, AccessFlags.TransferWriteBit, AccessFlags.ShaderReadBit, PipelineStageFlags.TransferBit, PipelineStageFlags.FragmentShaderBit);
            });
        }
        finally
        {
            DestroyHostBuffer(ref staging);
        }
    }

    /// <summary>The sky and its halvings: each blurs the one before, so a rough surface reads a coarse level.</summary>
    private static List<(int Width, int Height, Half[] Texels)> BuildMips(SkyPanorama sky)
    {
        var levels = new List<(int, int, Half[])>();
        var (w, h) = (sky.Width, sky.Height);
        var texels = sky.Texels.ToArray();
        while (true)
        {
            var packed = new Half[w * h * 4];
            for (var i = 0; i < texels.Length; i++)
            {
                packed[i * 4] = (Half)texels[i].X;
                packed[(i * 4) + 1] = (Half)texels[i].Y;
                packed[(i * 4) + 2] = (Half)texels[i].Z;
                packed[(i * 4) + 3] = Half.One;
            }

            levels.Add((w, h, packed));
            if (w == 1 && h == 1)
            {
                return levels;
            }

            var (nw, nh) = (Math.Max(1, w / 2), Math.Max(1, h / 2));
            var next = new Vector3[nw * nh];
            for (var y = 0; y < nh; y++)
            {
                for (var x = 0; x < nw; x++)
                {
                    var (x0, x1) = (Math.Min(x * 2, w - 1), Math.Min((x * 2) + 1, w - 1));
                    var (y0, y1) = (Math.Min(y * 2, h - 1), Math.Min((y * 2) + 1, h - 1));
                    next[(y * nw) + x] = 0.25f * (texels[(y0 * w) + x0] + texels[(y0 * w) + x1] + texels[(y1 * w) + x0] + texels[(y1 * w) + x1]);
                }
            }

            (w, h, texels) = (nw, nh, next);
        }
    }

    private void Barrier(CommandBuffer cmd, Image image, uint mips, ImageLayout from, ImageLayout to, AccessFlags before, AccessFlags after, PipelineStageFlags source, PipelineStageFlags target)
    {
        var barrier = new ImageMemoryBarrier
        {
            SType = StructureType.ImageMemoryBarrier,
            OldLayout = from,
            NewLayout = to,
            SrcAccessMask = before,
            DstAccessMask = after,
            SrcQueueFamilyIndex = Vk.QueueFamilyIgnored,
            DstQueueFamilyIndex = Vk.QueueFamilyIgnored,
            Image = image,
            SubresourceRange = new ImageSubresourceRange(ImageAspectFlags.ColorBit, 0, mips, 0, 1),
        };
        _vk.CmdPipelineBarrier(cmd, source, target, 0, 0, null, 0, null, 1, in barrier);
    }

    private void OneShot(Action<CommandBuffer> record)
    {
        var allocate = new CommandBufferAllocateInfo { SType = StructureType.CommandBufferAllocateInfo, CommandPool = _commandPool, Level = CommandBufferLevel.Primary, CommandBufferCount = 1 };
        Check(_vk.AllocateCommandBuffers(_device, in allocate, out var cmd), "command buffer");
        var begin = new CommandBufferBeginInfo { SType = StructureType.CommandBufferBeginInfo, Flags = CommandBufferUsageFlags.OneTimeSubmitBit };
        Check(_vk.BeginCommandBuffer(cmd, in begin), "begin");
        record(cmd);
        Check(_vk.EndCommandBuffer(cmd), "end");
        var submit = new SubmitInfo { SType = StructureType.SubmitInfo, CommandBufferCount = 1, PCommandBuffers = &cmd };
        Check(_vk.QueueSubmit(_queue, 1, in submit, default), "submit");
        Check(_vk.QueueWaitIdle(_queue), "wait");
        _vk.FreeCommandBuffers(_device, _commandPool, 1, in cmd);
    }

    // ---- memory ---------------------------------------------------------------------------------

    private Picture CreatePicture(Format format, uint width, uint height, ImageUsageFlags usage, ImageAspectFlags aspect, uint mips = 1, uint layers = 1)
    {
        var info = new ImageCreateInfo
        {
            SType = StructureType.ImageCreateInfo,
            ImageType = ImageType.Type2D,
            Format = format,
            Extent = new Extent3D(width, height, 1),
            MipLevels = mips,
            ArrayLayers = layers,
            Samples = SampleCountFlags.Count1Bit,
            Tiling = ImageTiling.Optimal,
            Usage = usage,
            SharingMode = SharingMode.Exclusive,
            InitialLayout = ImageLayout.Undefined,
        };
        Check(_vk.CreateImage(_device, in info, null, out var image), "image");
        _vk.GetImageMemoryRequirements(_device, image, out var needs);
        DeviceMemory memory = default;
        try
        {
            memory = Allocate(needs, MemoryPropertyFlags.DeviceLocalBit);
            Check(_vk.BindImageMemory(_device, image, memory, 0), "image memory");
            return new Picture(image, memory, CreateView(image, format, aspect, layers > 1 ? ImageViewType.Type2DArray : ImageViewType.Type2D, 0, layers, mips));
        }
        catch
        {
            _vk.DestroyImage(_device, image, null);
            _vk.FreeMemory(_device, memory, null);
            throw;
        }
    }

    private ImageView CreateView(Image image, Format format, ImageAspectFlags aspect, ImageViewType type, uint layer, uint layers, uint mips)
    {
        var info = new ImageViewCreateInfo { SType = StructureType.ImageViewCreateInfo, Image = image, ViewType = type, Format = format, SubresourceRange = new ImageSubresourceRange(aspect, 0, mips, layer, layers) };
        Check(_vk.CreateImageView(_device, in info, null, out var view), "image view");
        return view;
    }

    private (Silk.NET.Vulkan.Buffer Buffer, DeviceMemory Memory) CreateBuffer(ulong size, BufferUsageFlags usage, MemoryPropertyFlags where)
    {
        var info = new BufferCreateInfo { SType = StructureType.BufferCreateInfo, Size = size, Usage = usage, SharingMode = SharingMode.Exclusive };
        Check(_vk.CreateBuffer(_device, in info, null, out var buffer), "buffer");
        _vk.GetBufferMemoryRequirements(_device, buffer, out var needs);
        var memory = Allocate(needs, where);
        Check(_vk.BindBufferMemory(_device, buffer, memory, 0), "buffer memory");
        return (buffer, memory);
    }

    private HostBuffer CreateHostBuffer(int size, BufferUsageFlags usage)
    {
        var (buffer, memory) = CreateBuffer((ulong)size, usage, MemoryPropertyFlags.HostVisibleBit | MemoryPropertyFlags.HostCoherentBit);
        void* mapped = null;
        Check(_vk.MapMemory(_device, memory, 0, (ulong)size, 0, ref mapped), "map");
        return new HostBuffer { Handle = buffer, Memory = memory, Mapped = mapped };
    }

    private DeviceMemory Allocate(MemoryRequirements needs, MemoryPropertyFlags where)
    {
        _vk.GetPhysicalDeviceMemoryProperties(_physicalDevice, out var properties);
        for (var i = 0; i < properties.MemoryTypeCount; i++)
        {
            if ((needs.MemoryTypeBits & (1u << i)) != 0 && (properties.MemoryTypes[i].PropertyFlags & where) == where)
            {
                var info = new MemoryAllocateInfo { SType = StructureType.MemoryAllocateInfo, AllocationSize = needs.Size, MemoryTypeIndex = (uint)i };
                Check(_vk.AllocateMemory(_device, in info, null, out var memory), "memory");
                return memory;
            }
        }

        throw new InvalidOperationException($"No Vulkan memory type offers {where}.");
    }

    // ---- teardown -------------------------------------------------------------------------------

    private void DestroyHostBuffer(ref HostBuffer buffer)
    {
        if (buffer.Handle.Handle != 0)
        {
            _vk.DestroyBuffer(_device, buffer.Handle, null);
            _vk.FreeMemory(_device, buffer.Memory, null);
        }

        buffer = default;
    }

    private void Destroy(in Picture picture)
    {
        _vk.DestroyImageView(_device, picture.View, null);
        _vk.DestroyImage(_device, picture.Image, null);
        _vk.FreeMemory(_device, picture.Memory, null);
    }

    private void Destroy(Target? target)
    {
        if (target is null)
        {
            return; // never made: the picture before it could not be
        }

        _vk.DestroyFramebuffer(_device, target.Framebuffer, null);
        foreach (var picture in target.Pictures)
        {
            Destroy(picture);
        }
    }

    private void DestroyTargets()
    {
        // Vulkan ignores a destroy of a null handle, so a set half made comes down the same way as a whole one.
        foreach (var target in new[] { _occlusion, _scatter, _lit, _reflection, _composite, _display }.Concat(_bloom))
        {
            Destroy(target);
        }

        _occlusion = _scatter = _lit = _reflection = _composite = _display = null!;
        _vk.DestroyFramebuffer(_device, _gbufferFramebuffer, null);
        _gbufferFramebuffer = default;
        foreach (var surface in _surfaces)
        {
            Destroy(surface);
        }

        Destroy(_depth);
        _depth = default;
        _surfaces = [];
        _bloom = [];
    }

    private void DestroyFixed()
    {
        foreach (var (buffer, memory, _) in _geometry.Values)
        {
            _vk.DestroyBuffer(_device, buffer, null);
            _vk.FreeMemory(_device, memory, null);
        }

        _geometry.Clear();
        DestroyHostBuffer(ref _frameBuffer);
        DestroyHostBuffer(ref _instanceBuffer);
        if (_residentSky is not null)
        {
            Destroy(_sky);
            _sky = default;
            _residentSky = null;
        }

        for (var i = 0; i < ShadowLayers; i++)
        {
            _vk.DestroyFramebuffer(_device, _shadowFramebuffers[i], null);
            _vk.DestroyImageView(_device, _shadowLayerViews[i], null);
            (_shadowFramebuffers[i], _shadowLayerViews[i]) = (default, default);
        }

        Destroy(_shadowMap);
        _shadowMap = default;
        foreach (var pipeline in _pipelines.Values)
        {
            _vk.DestroyPipeline(_device, pipeline, null);
        }

        _pipelines.Clear();
        foreach (var module in _modules)
        {
            _vk.DestroyShaderModule(_device, module, null);
        }

        _modules.Clear();
        _vk.DestroyPipelineLayout(_device, _frameLayoutPipeline, null);
        _vk.DestroyPipelineLayout(_device, _bloomLayoutPipeline, null);
        _vk.DestroyDescriptorPool(_device, _pool, null);
        _vk.DestroyDescriptorSetLayout(_device, _frameLayout, null);
        _vk.DestroyDescriptorSetLayout(_device, _bloomLayout, null);
        foreach (var sampler in new[] { _linear, _nearest, _skySampler, _shadowSampler })
        {
            _vk.DestroySampler(_device, sampler, null);
        }

        foreach (var pass in new[] { _shadowPass, _gbufferPass, _colourPass, _twoColourPass, _loadPass })
        {
            _vk.DestroyRenderPass(_device, pass, null);
        }

        (_frameLayoutPipeline, _bloomLayoutPipeline, _pool, _frameLayout, _bloomLayout) = (default, default, default, default, default);
        (_linear, _nearest, _skySampler, _shadowSampler) = (default, default, default, default);
        (_shadowPass, _gbufferPass, _colourPass, _twoColourPass, _loadPass) = (default, default, default, default, default);
        _ready = false;
    }

    private static void Check(Result result, string what)
    {
        if (result != Result.Success)
        {
            throw new InvalidOperationException($"Vulkan failed at the cinematic path's {what}: {result}");
        }
    }
}

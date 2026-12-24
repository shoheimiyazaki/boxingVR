using System.Numerics;
using System.Runtime.InteropServices;
using Silk.NET.Core.Native;
using Silk.NET.Shaderc;
using Silk.NET.Vulkan;

namespace Aigis.Render.Voxels;

/// <summary>
/// How far away the OUTSIDE of the frame's cloth is, pixel by pixel: the instances marked <see cref="PrimitiveInstance.Covers"/>, only their
/// faces turned to the eye, drawn into a depth image of their own before the scene. The voxel shaders look a body's pixel up in it: a cloth a few
/// centimetres BEHIND the body's surface that shows its outside there is a cloth the body has poked through, and that body pixel is not drawn
/// (<see cref="VoxelVolumeDraw.Under"/>). A second image says whose cloth it is (<see cref="VoxelVolumeDraw.Wearer"/>). The cloth's inside (the far side of a sleeve, seen through a tear) is not in the image, so a wound keeps showing.
/// <para>Submits its own work and waits for it, so it needs no place in a renderer's command buffer: only frames with such cloth pay for it.</para>
/// </summary>
internal sealed unsafe class ClothDepth : IDisposable
{
    private const Format DepthFormat = Format.D32Sfloat;

    private const Format WearerFormat = Format.R32Sfloat;

    private const string VertexSource = """
        #version 450
        layout(push_constant) uniform Push { mat4 viewProjection; } pc;
        layout(location = 0) in vec4 corner; // the place and whose cloth it is
        layout(location = 0) flat out float vWearer;
        void main() { gl_Position = pc.viewProjection * vec4(corner.xyz, 1.0); vWearer = corner.w; }
        """;

    private const string FragmentSource = """
        #version 450
        layout(location = 0) flat in float vWearer;
        layout(location = 0) out float wearer;
        void main() { wearer = vWearer; }
        """;

    private static readonly Lazy<(uint[] Vert, uint[] Frag)> Spirv = new(() =>
    {
        using var compiler = new ShaderCompiler();
        return (compiler.Compile(VertexSource, ShaderKind.VertexShader, "cloth_depth.vert"), compiler.Compile(FragmentSource, ShaderKind.FragmentShader, "cloth_depth.frag"));
    });

    private readonly record struct Picture(Image Image, DeviceMemory Memory, ImageView View);

    private readonly Vk _vk;
    private readonly PhysicalDevice _physicalDevice;
    private readonly Device _device;
    private readonly Queue _queue;
    private readonly CommandPool _commandPool;
    private readonly List<Vector4> _vertices = [];
    private readonly RenderPass _pass;
    private readonly Sampler _sampler;
    private readonly DescriptorPool _descriptors;
    private readonly PipelineLayout _layout;
    private readonly Pipeline _pipeline;
    private (uint Width, uint Height) _size;
    private Picture _depth;
    private Picture _wearer;
    private Framebuffer _framebuffer;
    private Silk.NET.Vulkan.Buffer _buffer;
    private DeviceMemory _bufferMemory;
    private int _capacity;
    private bool _empty = true;

    public ClothDepth(Vk vk, PhysicalDevice physicalDevice, Device device, Queue queue, CommandPool commandPool)
    {
        (_vk, _physicalDevice, _device, _queue, _commandPool) = (vk, physicalDevice, device, queue, commandPool);
        _pass = CreatePass();
        var samplerInfo = new SamplerCreateInfo { SType = StructureType.SamplerCreateInfo, MagFilter = Filter.Nearest, MinFilter = Filter.Nearest, AddressModeU = SamplerAddressMode.ClampToEdge, AddressModeV = SamplerAddressMode.ClampToEdge, AddressModeW = SamplerAddressMode.ClampToEdge };
        Check(_vk.CreateSampler(_device, in samplerInfo, null, out _sampler), "sampler");
        var bindings = stackalloc DescriptorSetLayoutBinding[2];
        for (var i = 0u; i < 2; i++)
        {
            bindings[i] = new DescriptorSetLayoutBinding { Binding = i, DescriptorType = DescriptorType.CombinedImageSampler, DescriptorCount = 1, StageFlags = ShaderStageFlags.FragmentBit };
        }

        var setInfo = new DescriptorSetLayoutCreateInfo { SType = StructureType.DescriptorSetLayoutCreateInfo, BindingCount = 2, PBindings = bindings };
        Check(_vk.CreateDescriptorSetLayout(_device, in setInfo, null, out var setLayout), "set layout");
        SetLayout = setLayout;
        var poolSize = new DescriptorPoolSize { Type = DescriptorType.CombinedImageSampler, DescriptorCount = 2 };
        var poolInfo = new DescriptorPoolCreateInfo { SType = StructureType.DescriptorPoolCreateInfo, PoolSizeCount = 1, PPoolSizes = &poolSize, MaxSets = 1 };
        Check(_vk.CreateDescriptorPool(_device, in poolInfo, null, out _descriptors), "descriptor pool");
        var allocate = new DescriptorSetAllocateInfo { SType = StructureType.DescriptorSetAllocateInfo, DescriptorPool = _descriptors, DescriptorSetCount = 1, PSetLayouts = &setLayout };
        Check(_vk.AllocateDescriptorSets(_device, in allocate, out var set), "descriptor set");
        Set = set;
        var push = new PushConstantRange { StageFlags = ShaderStageFlags.VertexBit, Offset = 0, Size = (uint)sizeof(Matrix4x4) };
        var layoutInfo = new PipelineLayoutCreateInfo { SType = StructureType.PipelineLayoutCreateInfo, PushConstantRangeCount = 1, PPushConstantRanges = &push };
        Check(_vk.CreatePipelineLayout(_device, in layoutInfo, null, out _layout), "pipeline layout");
        _pipeline = CreatePipeline();
        Resize(1, 1);
        Render(Matrix4x4.Identity); // nothing in it: readable from the first frame on
    }

    /// <summary>Layout of <see cref="Set"/>: the depth at binding 0 and the wearer at binding 1, for the fragment stage.</summary>
    public DescriptorSetLayout SetLayout { get; }

    public DescriptorSet Set { get; }

    /// <summary>Draws the frame's cloth. Call outside any pass, with the last frame that read the image finished.</summary>
    /// <param name="instances">The frame's instances (triangles whose model's third row is the outward normal).</param>
    /// <param name="viewProjection">The camera, perspective.</param>
    /// <param name="width">Size of the pass the bodies are drawn in.</param>
    /// <param name="height">See <paramref name="width"/>.</param>
    public void Prepare(IReadOnlyList<PrimitiveInstance> instances, Matrix4x4 viewProjection, uint width, uint height)
    {
        _vertices.Clear();
        if (Matrix4x4.Invert(viewProjection, out var inverse) && MathF.Abs(inverse.M34) > 1e-8f)
        {
            var eye = new Vector3(inverse.M31, inverse.M32, inverse.M33) / inverse.M34;
            foreach (var instance in instances)
            {
                if (instance.Covers == 0)
                {
                    continue;
                }

                var m = instance.Model;
                var corner = new Vector3(m.M41, m.M42, m.M43);
                if (Vector3.Dot(new Vector3(m.M31, m.M32, m.M33), eye - corner) > 0f)
                {
                    _vertices.Add(new Vector4(corner, instance.Covers));
                    _vertices.Add(new Vector4(corner + new Vector3(m.M11, m.M12, m.M13), instance.Covers));
                    _vertices.Add(new Vector4(corner + new Vector3(m.M21, m.M22, m.M23), instance.Covers));
                }
            }
        }

        if (_vertices.Count == 0 && _empty)
        {
            return;
        }

        if (_vertices.Count > 0)
        {
            if (_size != (width, height))
            {
                Resize(width, height);
            }

            Upload();
        }

        Render(viewProjection);
    }

    private void Render(Matrix4x4 viewProjection)
    {
        var allocate = new CommandBufferAllocateInfo { SType = StructureType.CommandBufferAllocateInfo, CommandPool = _commandPool, Level = CommandBufferLevel.Primary, CommandBufferCount = 1 };
        Check(_vk.AllocateCommandBuffers(_device, in allocate, out var cmd), "command buffer");
        var begin = new CommandBufferBeginInfo { SType = StructureType.CommandBufferBeginInfo, Flags = CommandBufferUsageFlags.OneTimeSubmitBit };
        Check(_vk.BeginCommandBuffer(cmd, in begin), "begin");
        var clears = stackalloc ClearValue[2];
        clears[0] = new ClearValue { DepthStencil = new ClearDepthStencilValue(1f, 0) };
        clears[1] = new ClearValue { Color = new ClearColorValue(0f, 0f, 0f, 0f) };
        var area = new Rect2D(new Offset2D(0, 0), new Extent2D(_size.Width, _size.Height));
        var pass = new RenderPassBeginInfo { SType = StructureType.RenderPassBeginInfo, RenderPass = _pass, Framebuffer = _framebuffer, RenderArea = area, ClearValueCount = 2, PClearValues = clears };
        _vk.CmdBeginRenderPass(cmd, in pass, SubpassContents.Inline);
        if (_vertices.Count > 0)
        {
            var viewport = new Viewport { Width = _size.Width, Height = _size.Height, MaxDepth = 1f };
            _vk.CmdSetViewport(cmd, 0, 1, &viewport);
            _vk.CmdSetScissor(cmd, 0, 1, &area);
            _vk.CmdBindPipeline(cmd, PipelineBindPoint.Graphics, _pipeline);
            _vk.CmdPushConstants(cmd, _layout, ShaderStageFlags.VertexBit, 0, (uint)sizeof(Matrix4x4), &viewProjection);
            var buffer = _buffer;
            var offset = 0ul;
            _vk.CmdBindVertexBuffers(cmd, 0, 1, &buffer, &offset);
            _vk.CmdDraw(cmd, (uint)_vertices.Count, 1, 0, 0);
        }

        _vk.CmdEndRenderPass(cmd);
        Check(_vk.EndCommandBuffer(cmd), "end");
        var submit = new SubmitInfo { SType = StructureType.SubmitInfo, CommandBufferCount = 1, PCommandBuffers = &cmd };
        Check(_vk.QueueSubmit(_queue, 1, in submit, default), "submit");
        Check(_vk.QueueWaitIdle(_queue), "wait");
        _vk.FreeCommandBuffers(_device, _commandPool, 1, in cmd);
        _empty = _vertices.Count == 0;
    }

    private void Upload()
    {
        var size = (ulong)(_vertices.Count * sizeof(Vector4));
        if (_vertices.Count > _capacity)
        {
            FreeBuffer();
            _capacity = _vertices.Count * 3 / 2;
            var info = new BufferCreateInfo { SType = StructureType.BufferCreateInfo, Size = (ulong)(_capacity * sizeof(Vector4)), Usage = BufferUsageFlags.VertexBufferBit, SharingMode = SharingMode.Exclusive };
            Check(_vk.CreateBuffer(_device, in info, null, out _buffer), "buffer");
            _vk.GetBufferMemoryRequirements(_device, _buffer, out var need);
            _bufferMemory = Allocate(need, MemoryPropertyFlags.HostVisibleBit | MemoryPropertyFlags.HostCoherentBit);
            Check(_vk.BindBufferMemory(_device, _buffer, _bufferMemory, 0), "bind buffer");
        }

        void* mapped;
        Check(_vk.MapMemory(_device, _bufferMemory, 0, size, 0, &mapped), "map");
        CollectionsMarshal.AsSpan(_vertices).CopyTo(new Span<Vector4>(mapped, _vertices.Count));
        _vk.UnmapMemory(_device, _bufferMemory);
    }

    private void Resize(uint width, uint height)
    {
        FreeImage();
        _size = (width, height);
        _depth = CreatePicture(DepthFormat, ImageUsageFlags.DepthStencilAttachmentBit, ImageAspectFlags.DepthBit);
        _wearer = CreatePicture(WearerFormat, ImageUsageFlags.ColorAttachmentBit, ImageAspectFlags.ColorBit);
        var views = stackalloc ImageView[2] { _depth.View, _wearer.View };
        var frameInfo = new FramebufferCreateInfo { SType = StructureType.FramebufferCreateInfo, RenderPass = _pass, AttachmentCount = 2, PAttachments = views, Width = width, Height = height, Layers = 1 };
        Check(_vk.CreateFramebuffer(_device, in frameInfo, null, out _framebuffer), "framebuffer");
        Describe(0, _depth.View, ImageLayout.DepthStencilReadOnlyOptimal);
        Describe(1, _wearer.View, ImageLayout.ShaderReadOnlyOptimal);
    }

    private void Describe(uint binding, ImageView view, ImageLayout layout)
    {
        var picture = new DescriptorImageInfo { Sampler = _sampler, ImageView = view, ImageLayout = layout };
        var write = new WriteDescriptorSet { SType = StructureType.WriteDescriptorSet, DstSet = Set, DstBinding = binding, DescriptorCount = 1, DescriptorType = DescriptorType.CombinedImageSampler, PImageInfo = &picture };
        _vk.UpdateDescriptorSets(_device, 1, in write, 0, null);
    }

    private Picture CreatePicture(Format format, ImageUsageFlags usage, ImageAspectFlags aspect)
    {
        var info = new ImageCreateInfo
        {
            SType = StructureType.ImageCreateInfo,
            ImageType = ImageType.Type2D,
            Format = format,
            Extent = new Extent3D(_size.Width, _size.Height, 1),
            MipLevels = 1,
            ArrayLayers = 1,
            Samples = SampleCountFlags.Count1Bit,
            Tiling = ImageTiling.Optimal,
            Usage = usage | ImageUsageFlags.SampledBit,
            SharingMode = SharingMode.Exclusive,
            InitialLayout = ImageLayout.Undefined,
        };
        Check(_vk.CreateImage(_device, in info, null, out var image), "image");
        _vk.GetImageMemoryRequirements(_device, image, out var need);
        var memory = Allocate(need, MemoryPropertyFlags.DeviceLocalBit);
        Check(_vk.BindImageMemory(_device, image, memory, 0), "bind image");
        var viewInfo = new ImageViewCreateInfo { SType = StructureType.ImageViewCreateInfo, Image = image, ViewType = ImageViewType.Type2D, Format = format, SubresourceRange = new ImageSubresourceRange(aspect, 0, 1, 0, 1) };
        Check(_vk.CreateImageView(_device, in viewInfo, null, out var view), "view");
        return new Picture(image, memory, view);
    }

    private RenderPass CreatePass()
    {
        var attachments = stackalloc AttachmentDescription[2];
        attachments[0] = Attachment(DepthFormat, ImageLayout.DepthStencilReadOnlyOptimal);
        attachments[1] = Attachment(WearerFormat, ImageLayout.ShaderReadOnlyOptimal);
        var depth = new AttachmentReference(0, ImageLayout.DepthStencilAttachmentOptimal);
        var wearer = new AttachmentReference(1, ImageLayout.ColorAttachmentOptimal);
        var subpass = new SubpassDescription { PipelineBindPoint = PipelineBindPoint.Graphics, ColorAttachmentCount = 1, PColorAttachments = &wearer, PDepthStencilAttachment = &depth };
        var after = new SubpassDependency
        {
            SrcSubpass = 0,
            DstSubpass = Vk.SubpassExternal,
            SrcStageMask = PipelineStageFlags.EarlyFragmentTestsBit | PipelineStageFlags.LateFragmentTestsBit | PipelineStageFlags.ColorAttachmentOutputBit,
            DstStageMask = PipelineStageFlags.FragmentShaderBit,
            SrcAccessMask = AccessFlags.DepthStencilAttachmentWriteBit | AccessFlags.ColorAttachmentWriteBit,
            DstAccessMask = AccessFlags.ShaderReadBit,
        };
        var info = new RenderPassCreateInfo { SType = StructureType.RenderPassCreateInfo, AttachmentCount = 2, PAttachments = attachments, SubpassCount = 1, PSubpasses = &subpass, DependencyCount = 1, PDependencies = &after };
        Check(_vk.CreateRenderPass(_device, in info, null, out var pass), "render pass");
        return pass;
    }

    private static AttachmentDescription Attachment(Format format, ImageLayout after) => new()
    {
        Format = format,
        Samples = SampleCountFlags.Count1Bit,
        LoadOp = AttachmentLoadOp.Clear,
        StoreOp = AttachmentStoreOp.Store,
        StencilLoadOp = AttachmentLoadOp.DontCare,
        StencilStoreOp = AttachmentStoreOp.DontCare,
        InitialLayout = ImageLayout.Undefined,
        FinalLayout = after,
    };

    private Pipeline CreatePipeline()
    {
        var (vertex, fragment) = (Module(Spirv.Value.Vert), Module(Spirv.Value.Frag));
        var entry = (byte*)SilkMarshal.StringToPtr("main");
        try
        {
            var stages = stackalloc PipelineShaderStageCreateInfo[2];
            stages[0] = new PipelineShaderStageCreateInfo { SType = StructureType.PipelineShaderStageCreateInfo, Stage = ShaderStageFlags.VertexBit, Module = vertex, PName = entry };
            stages[1] = new PipelineShaderStageCreateInfo { SType = StructureType.PipelineShaderStageCreateInfo, Stage = ShaderStageFlags.FragmentBit, Module = fragment, PName = entry };
            var stream = new VertexInputBindingDescription(0, (uint)sizeof(Vector4), VertexInputRate.Vertex);
            var attribute = new VertexInputAttributeDescription(0, 0, Format.R32G32B32A32Sfloat, 0);
            var input = new PipelineVertexInputStateCreateInfo { SType = StructureType.PipelineVertexInputStateCreateInfo, VertexBindingDescriptionCount = 1, PVertexBindingDescriptions = &stream, VertexAttributeDescriptionCount = 1, PVertexAttributeDescriptions = &attribute };
            var assembly = new PipelineInputAssemblyStateCreateInfo { SType = StructureType.PipelineInputAssemblyStateCreateInfo, Topology = PrimitiveTopology.TriangleList };
            var view = new PipelineViewportStateCreateInfo { SType = StructureType.PipelineViewportStateCreateInfo, ViewportCount = 1, ScissorCount = 1 };
            var states = stackalloc DynamicState[2] { DynamicState.Viewport, DynamicState.Scissor };
            var dynamic = new PipelineDynamicStateCreateInfo { SType = StructureType.PipelineDynamicStateCreateInfo, DynamicStateCount = 2, PDynamicStates = states };
            var raster = new PipelineRasterizationStateCreateInfo { SType = StructureType.PipelineRasterizationStateCreateInfo, PolygonMode = PolygonMode.Fill, CullMode = CullModeFlags.None, LineWidth = 1f };
            var samples = new PipelineMultisampleStateCreateInfo { SType = StructureType.PipelineMultisampleStateCreateInfo, RasterizationSamples = SampleCountFlags.Count1Bit, MinSampleShading = 1f };
            var depth = new PipelineDepthStencilStateCreateInfo { SType = StructureType.PipelineDepthStencilStateCreateInfo, DepthTestEnable = true, DepthWriteEnable = true, DepthCompareOp = CompareOp.LessOrEqual };
            var written = new PipelineColorBlendAttachmentState { ColorWriteMask = ColorComponentFlags.RBit };
            var blend = new PipelineColorBlendStateCreateInfo { SType = StructureType.PipelineColorBlendStateCreateInfo, AttachmentCount = 1, PAttachments = &written };
            var info = new GraphicsPipelineCreateInfo
            {
                SType = StructureType.GraphicsPipelineCreateInfo,
                StageCount = 2,
                PStages = stages,
                PVertexInputState = &input,
                PInputAssemblyState = &assembly,
                PViewportState = &view,
                PRasterizationState = &raster,
                PMultisampleState = &samples,
                PDepthStencilState = &depth,
                PColorBlendState = &blend,
                PDynamicState = &dynamic,
                Layout = _layout,
                RenderPass = _pass,
            };
            Check(_vk.CreateGraphicsPipelines(_device, default, 1, in info, null, out var pipeline), "pipeline");
            return pipeline;
        }
        finally
        {
            SilkMarshal.Free((nint)entry);
            _vk.DestroyShaderModule(_device, vertex, null);
            _vk.DestroyShaderModule(_device, fragment, null);
        }
    }

    private ShaderModule Module(uint[] spirv)
    {
        fixed (uint* code = spirv)
        {
            var info = new ShaderModuleCreateInfo { SType = StructureType.ShaderModuleCreateInfo, CodeSize = (nuint)(spirv.Length * sizeof(uint)), PCode = code };
            Check(_vk.CreateShaderModule(_device, in info, null, out var module), "shader module");
            return module;
        }
    }

    private DeviceMemory Allocate(MemoryRequirements need, MemoryPropertyFlags flags)
    {
        _vk.GetPhysicalDeviceMemoryProperties(_physicalDevice, out var props);
        for (var i = 0; i < props.MemoryTypeCount; i++)
        {
            if ((need.MemoryTypeBits & (1u << i)) != 0 && (props.MemoryTypes[i].PropertyFlags & flags) == flags)
            {
                var info = new MemoryAllocateInfo { SType = StructureType.MemoryAllocateInfo, AllocationSize = need.Size, MemoryTypeIndex = (uint)i };
                Check(_vk.AllocateMemory(_device, in info, null, out var memory), "memory");
                return memory;
            }
        }

        throw new InvalidOperationException($"No Vulkan memory type satisfies {flags} for the cloth depth.");
    }

    private void FreeImage()
    {
        _vk.DestroyFramebuffer(_device, _framebuffer, null);
        foreach (var picture in new[] { _depth, _wearer })
        {
            _vk.DestroyImageView(_device, picture.View, null);
            _vk.DestroyImage(_device, picture.Image, null);
            _vk.FreeMemory(_device, picture.Memory, null);
        }

        (_framebuffer, _depth, _wearer) = (default, default, default);
    }

    private void FreeBuffer()
    {
        _vk.DestroyBuffer(_device, _buffer, null);
        _vk.FreeMemory(_device, _bufferMemory, null);
        (_buffer, _bufferMemory, _capacity) = (default, default, 0);
    }

    private static void Check(Result result, string what)
    {
        if (result != Result.Success)
        {
            throw new InvalidOperationException($"Vulkan cloth depth {what} failed: {result}");
        }
    }

    public void Dispose()
    {
        FreeImage();
        FreeBuffer();
        _vk.DestroyPipeline(_device, _pipeline, null);
        _vk.DestroyPipelineLayout(_device, _layout, null);
        _vk.DestroyDescriptorPool(_device, _descriptors, null);
        _vk.DestroyDescriptorSetLayout(_device, SetLayout, null);
        _vk.DestroySampler(_device, _sampler, null);
        _vk.DestroyRenderPass(_device, _pass, null);
    }
}

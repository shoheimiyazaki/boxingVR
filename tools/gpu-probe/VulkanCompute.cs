using System.Diagnostics;
using System.Runtime.InteropServices;
using Silk.NET.Core.Native;
using Silk.NET.Shaderc;
using Silk.NET.Vulkan;
using Buffer = Silk.NET.Vulkan.Buffer;

namespace GpuProbe;

/// <summary>Vulkan の装置 1 つ（ディスクリート GPU）: グラフィックス＋計算の族の列 1 本と、あれば計算だけの族の列 1 本（非同期の計算）。</summary>
internal sealed unsafe class VkGpu : IDisposable
{
    public VkGpu()
    {
        var name = (byte*)SilkMarshal.StringToPtr("gpu-probe");
        var app = new ApplicationInfo { SType = StructureType.ApplicationInfo, PApplicationName = name, ApiVersion = Vk.Version12 };
        var ici = new InstanceCreateInfo { SType = StructureType.InstanceCreateInfo, PApplicationInfo = &app };
        VkCompute.Check(Api.CreateInstance(&ici, null, out var instance));
        Instance = instance;
        uint count = 0;
        Api.EnumeratePhysicalDevices(Instance, &count, null);
        var devices = new PhysicalDevice[count];
        fixed (PhysicalDevice* p = devices)
        {
            Api.EnumeratePhysicalDevices(Instance, &count, p);
        }

        Physical = devices.FirstOrDefault(d => { Api.GetPhysicalDeviceProperties(d, out var pr); return pr.DeviceType == PhysicalDeviceType.DiscreteGpu; });
        if (Physical.Handle == 0)
        {
            Physical = devices[0];
        }

        Api.GetPhysicalDeviceProperties(Physical, out var props);
        DeviceName = SilkMarshal.PtrToString((nint)props.DeviceName)!;
        uint qc = 0;
        Api.GetPhysicalDeviceQueueFamilyProperties(Physical, &qc, null);
        var families = new QueueFamilyProperties[qc];
        fixed (QueueFamilyProperties* p = families)
        {
            Api.GetPhysicalDeviceQueueFamilyProperties(Physical, &qc, p);
        }

        GraphicsFamily = (uint)Array.FindIndex(families, f => f.QueueFlags.HasFlag(QueueFlags.GraphicsBit) && f.QueueFlags.HasFlag(QueueFlags.ComputeBit));
        var computeOnly = Array.FindIndex(families, f => !f.QueueFlags.HasFlag(QueueFlags.GraphicsBit) && f.QueueFlags.HasFlag(QueueFlags.ComputeBit));
        ComputeFamily = computeOnly >= 0 ? (uint)computeOnly : GraphicsFamily;
        var priority = 1f;
        var qcis = stackalloc DeviceQueueCreateInfo[2];
        qcis[0] = new DeviceQueueCreateInfo { SType = StructureType.DeviceQueueCreateInfo, QueueFamilyIndex = GraphicsFamily, QueueCount = 1, PQueuePriorities = &priority };
        qcis[1] = new DeviceQueueCreateInfo { SType = StructureType.DeviceQueueCreateInfo, QueueFamilyIndex = ComputeFamily, QueueCount = 1, PQueuePriorities = &priority };
        var dci = new DeviceCreateInfo { SType = StructureType.DeviceCreateInfo, QueueCreateInfoCount = ComputeFamily == GraphicsFamily ? 1u : 2u, PQueueCreateInfos = qcis };
        VkCompute.Check(Api.CreateDevice(Physical, &dci, null, out var device));
        Device = device;
    }

    public Vk Api { get; } = Vk.GetApi();

    public Instance Instance { get; }

    public PhysicalDevice Physical { get; }

    public Device Device { get; }

    public string DeviceName { get; }

    public uint GraphicsFamily { get; }

    public uint ComputeFamily { get; }

    public void Dispose()
    {
        Api.DeviceWaitIdle(Device);
        Api.DestroyDevice(Device, null);
        Api.DestroyInstance(Instance, null);
        Api.Dispose();
    }
}

/// <summary>
/// 最小の Vulkan の計算: ホストから見える 1 本の記憶バッファ・GLSL の計算シェーダー 1 本・1 回だけ記録した命令列。描画の装置と同じ API（Silk.NET 2.23）。
/// </summary>
internal sealed unsafe class VkCompute : IDisposable
{
    private readonly VkGpu _gpu;
    private readonly bool _ownsGpu;
    private readonly Vk _vk;
    private readonly Device _device;
    private readonly Queue _queue;
    private readonly Buffer _buffer;
    private readonly DeviceMemory _memory;
    private readonly DescriptorSetLayout _setLayout;
    private readonly PipelineLayout _pipelineLayout;
    private readonly Pipeline _pipeline;
    private readonly DescriptorPool _pool;
    private readonly CommandPool _commandPool;
    private readonly CommandBuffer _commands;
    private readonly Fence _fence;

    public VkCompute(string glsl, ulong bufferBytes, uint groups, uint pushWord, VkGpu? shared = null, bool computeQueue = false)
    {
        _ownsGpu = shared is null;
        _gpu = shared ?? new VkGpu();
        _vk = _gpu.Api;
        _device = _gpu.Device;
        var physical = _gpu.Physical;
        DeviceName = _gpu.DeviceName;
        var family = computeQueue ? _gpu.ComputeFamily : _gpu.GraphicsFamily;
        QueueKind = computeQueue && _gpu.ComputeFamily != _gpu.GraphicsFamily ? "compute-only queue" : "graphics queue";
        _vk.GetDeviceQueue(_device, family, 0, out _queue);

        var bci = new BufferCreateInfo { SType = StructureType.BufferCreateInfo, Size = bufferBytes, Usage = BufferUsageFlags.StorageBufferBit, SharingMode = SharingMode.Exclusive };
        Check(_vk.CreateBuffer(_device, &bci, null, out _buffer));
        _vk.GetBufferMemoryRequirements(_device, _buffer, out var req);
        _vk.GetPhysicalDeviceMemoryProperties(physical, out var mem);
        var want = MemoryPropertyFlags.HostVisibleBit | MemoryPropertyFlags.HostCoherentBit;
        var type = uint.MaxValue;
        for (var i = 0u; i < mem.MemoryTypeCount; i++)
        {
            if ((req.MemoryTypeBits & (1u << (int)i)) != 0 && (mem.MemoryTypes[(int)i].PropertyFlags & want) == want)
            {
                type = i;
                break;
            }
        }

        var mai = new MemoryAllocateInfo { SType = StructureType.MemoryAllocateInfo, AllocationSize = req.Size, MemoryTypeIndex = type };
        Check(_vk.AllocateMemory(_device, &mai, null, out _memory));
        Check(_vk.BindBufferMemory(_device, _buffer, _memory, 0));
        void* mapped;
        Check(_vk.MapMemory(_device, _memory, 0, bufferBytes, 0, &mapped));
        Mapped = (uint*)mapped;

        var binding = new DescriptorSetLayoutBinding { Binding = 0, DescriptorType = DescriptorType.StorageBuffer, DescriptorCount = 1, StageFlags = ShaderStageFlags.ComputeBit };
        var dsl = new DescriptorSetLayoutCreateInfo { SType = StructureType.DescriptorSetLayoutCreateInfo, BindingCount = 1, PBindings = &binding };
        Check(_vk.CreateDescriptorSetLayout(_device, &dsl, null, out _setLayout));
        var push = new PushConstantRange { StageFlags = ShaderStageFlags.ComputeBit, Offset = 0, Size = 4 };
        var setLayout = _setLayout;
        var pli = new PipelineLayoutCreateInfo { SType = StructureType.PipelineLayoutCreateInfo, SetLayoutCount = 1, PSetLayouts = &setLayout, PushConstantRangeCount = 1, PPushConstantRanges = &push };
        Check(_vk.CreatePipelineLayout(_device, &pli, null, out _pipelineLayout));

        var code = Compile(glsl);
        ShaderModule module;
        fixed (uint* c = code)
        {
            var smi = new ShaderModuleCreateInfo { SType = StructureType.ShaderModuleCreateInfo, CodeSize = (nuint)(code.Length * 4), PCode = c };
            Check(_vk.CreateShaderModule(_device, &smi, null, out module));
        }

        var main = (byte*)SilkMarshal.StringToPtr("main");
        var stage = new PipelineShaderStageCreateInfo { SType = StructureType.PipelineShaderStageCreateInfo, Stage = ShaderStageFlags.ComputeBit, Module = module, PName = main };
        var cpi = new ComputePipelineCreateInfo { SType = StructureType.ComputePipelineCreateInfo, Stage = stage, Layout = _pipelineLayout };
        Check(_vk.CreateComputePipelines(_device, default, 1, &cpi, null, out _pipeline));
        _vk.DestroyShaderModule(_device, module, null);

        var size = new DescriptorPoolSize { Type = DescriptorType.StorageBuffer, DescriptorCount = 1 };
        var dpi = new DescriptorPoolCreateInfo { SType = StructureType.DescriptorPoolCreateInfo, MaxSets = 1, PoolSizeCount = 1, PPoolSizes = &size };
        Check(_vk.CreateDescriptorPool(_device, &dpi, null, out _pool));
        var dsai = new DescriptorSetAllocateInfo { SType = StructureType.DescriptorSetAllocateInfo, DescriptorPool = _pool, DescriptorSetCount = 1, PSetLayouts = &setLayout };
        Check(_vk.AllocateDescriptorSets(_device, &dsai, out var set));
        var info = new DescriptorBufferInfo { Buffer = _buffer, Offset = 0, Range = bufferBytes };
        var wds = new WriteDescriptorSet { SType = StructureType.WriteDescriptorSet, DstSet = set, DstBinding = 0, DescriptorCount = 1, DescriptorType = DescriptorType.StorageBuffer, PBufferInfo = &info };
        _vk.UpdateDescriptorSets(_device, 1, &wds, 0, null);

        var cpci = new CommandPoolCreateInfo { SType = StructureType.CommandPoolCreateInfo, QueueFamilyIndex = family };
        Check(_vk.CreateCommandPool(_device, &cpci, null, out _commandPool));
        var cbai = new CommandBufferAllocateInfo { SType = StructureType.CommandBufferAllocateInfo, CommandPool = _commandPool, Level = CommandBufferLevel.Primary, CommandBufferCount = 1 };
        Check(_vk.AllocateCommandBuffers(_device, &cbai, out _commands));
        var begin = new CommandBufferBeginInfo { SType = StructureType.CommandBufferBeginInfo };
        Check(_vk.BeginCommandBuffer(_commands, &begin));
        var hostWrite = new MemoryBarrier { SType = StructureType.MemoryBarrier, SrcAccessMask = AccessFlags.HostWriteBit, DstAccessMask = AccessFlags.ShaderReadBit };
        _vk.CmdPipelineBarrier(_commands, PipelineStageFlags.HostBit, PipelineStageFlags.ComputeShaderBit, 0, 1, &hostWrite, 0, null, 0, null);
        _vk.CmdBindPipeline(_commands, PipelineBindPoint.Compute, _pipeline);
        _vk.CmdBindDescriptorSets(_commands, PipelineBindPoint.Compute, _pipelineLayout, 0, 1, &set, 0, null);
        _vk.CmdPushConstants(_commands, _pipelineLayout, ShaderStageFlags.ComputeBit, 0, 4, &pushWord);
        _vk.CmdDispatch(_commands, groups, 1, 1);
        var hostRead = new MemoryBarrier { SType = StructureType.MemoryBarrier, SrcAccessMask = AccessFlags.ShaderWriteBit, DstAccessMask = AccessFlags.HostReadBit };
        _vk.CmdPipelineBarrier(_commands, PipelineStageFlags.ComputeShaderBit, PipelineStageFlags.HostBit, 0, 1, &hostRead, 0, null, 0, null);
        Check(_vk.EndCommandBuffer(_commands));
        var fci = new FenceCreateInfo { SType = StructureType.FenceCreateInfo };
        Check(_vk.CreateFence(_device, &fci, null, out _fence));
    }

    public string DeviceName { get; }

    public string QueueKind { get; }

    public uint* Mapped { get; }

    /// <summary>送って、フェンスを待つ（1 往復）。</summary>
    public void SubmitAndWait()
    {
        var commands = _commands;
        var si = new SubmitInfo { SType = StructureType.SubmitInfo, CommandBufferCount = 1, PCommandBuffers = &commands };
        Check(_vk.QueueSubmit(_queue, 1, &si, _fence));
        var fence = _fence;
        Check(_vk.WaitForFences(_device, 1, &fence, true, ulong.MaxValue));
        Check(_vk.ResetFences(_device, 1, &fence));
    }

    public void Dispose()
    {
        _vk.QueueWaitIdle(_queue);
        _vk.DestroyFence(_device, _fence, null);
        _vk.DestroyCommandPool(_device, _commandPool, null);
        _vk.DestroyDescriptorPool(_device, _pool, null);
        _vk.DestroyPipeline(_device, _pipeline, null);
        _vk.DestroyPipelineLayout(_device, _pipelineLayout, null);
        _vk.DestroyDescriptorSetLayout(_device, _setLayout, null);
        _vk.UnmapMemory(_device, _memory);
        _vk.DestroyBuffer(_device, _buffer, null);
        _vk.FreeMemory(_device, _memory, null);
        if (_ownsGpu)
        {
            _gpu.Dispose();
        }
    }

    private static uint[] Compile(string glsl)
    {
        using var sc = Shaderc.GetApi();
        var compiler = sc.CompilerInitialize();
        var options = sc.CompileOptionsInitialize();
        try
        {
            var result = sc.CompileIntoSpv(compiler, glsl, (nuint)glsl.Length, ShaderKind.ComputeShader, "probe.comp", "main", options);
            if (sc.ResultGetCompilationStatus(result) != CompilationStatus.Success)
            {
                throw new InvalidOperationException(sc.ResultGetErrorMessageS(result));
            }

            var bytes = (int)sc.ResultGetLength(result);
            var words = new uint[bytes / 4];
            new Span<byte>(sc.ResultGetBytes(result), bytes).CopyTo(MemoryMarshal.AsBytes(words.AsSpan()));
            sc.ResultRelease(result);
            return words;
        }
        finally
        {
            sc.CompileOptionsRelease(options);
            sc.CompilerRelease(compiler);
        }
    }

    public static void Check(Result r)
    {
        if (r != Result.Success)
        {
            throw new InvalidOperationException($"Vulkan: {r}");
        }
    }
}

/// <summary>Vulkan の 1 往復（ホストから見えるメモリに書く → 1 群の dispatch → フェンス待ち → 読む）。</summary>
internal static class VulkanLatency
{
    private const string Touch = """
        #version 450
        layout(local_size_x = 1) in;
        layout(std430, binding = 0) buffer B { uint data[]; };
        layout(push_constant) uniform P { uint unused; };
        void main() { data[1] = data[0] + 1u; }
        """;

    public static unsafe string Run(int iters, VkGpu? shared = null, bool computeQueue = false, string sharedLabel = "the load's device")
    {
        using var vk = new VkCompute(Touch, 256, 1, 0, shared, computeQueue);
        var times = new double[iters];
        for (var i = -50; i < iters; i++)
        {
            var start = Stopwatch.GetTimestamp();
            vk.Mapped[0] = (uint)i;
            vk.SubmitAndWait();
            var got = vk.Mapped[1];
            var end = Stopwatch.GetTimestamp();
            if (got != (uint)(i + 1))
            {
                throw new InvalidOperationException($"Vulkan read {got}, expected {i + 1}");
            }

            if (i >= 0)
            {
                times[i] = Stats.Micros(end - start);
            }
        }

        return Stats.Row($"Vulkan compute ({vk.DeviceName}), {(shared is null ? "own device" : sharedLabel)}, {vk.QueueKind}", times);
    }
}

/// <summary>
/// 描画の負荷を模す: 別の Vulkan の装置で、1 回 <c>busyMs</c> 前後かかる計算を 90 Hz（11.1 ms ごと）に送り続ける
/// （VR の両目の描画が GPU を 1 フレームの大半埋める場面）。
/// </summary>
internal sealed unsafe class VulkanLoad : IDisposable
{
    private const string Busy = """
        #version 450
        layout(local_size_x = 64) in;
        layout(std430, binding = 0) buffer B { float data[]; };
        layout(push_constant) uniform P { uint iters; };
        void main() {
            uint i = gl_GlobalInvocationID.x & 4095u;
            float x = data[i];
            for (uint k = 0u; k < iters; k++) { x = x * 1.0000001 + 0.0000001; }
            data[i] = x;
        }
        """;

    private readonly double _busyMs;
    private Thread? _thread;
    private volatile bool _stop;
    private double _measuredMs;
    private int _frames;

    public VulkanLoad(double busyMs) => _busyMs = busyMs;

    /// <summary>負荷を送っている装置（同じ装置の計算だけの列で測るため）。</summary>
    public VkGpu? Gpu { get; private set; }

    public void Start()
    {
        // 1 回の時間を目標に合わせる（反復の数を倍々に）。
        var itersPerDispatch = 1024u;
        double ms;
        while (true)
        {
            using var probe = new VkCompute(Busy, 4096 * 4, 2048, itersPerDispatch);
            probe.SubmitAndWait();
            var s = Stopwatch.GetTimestamp();
            probe.SubmitAndWait();
            ms = Stats.Micros(Stopwatch.GetTimestamp() - s) / 1000.0;
            if (ms >= _busyMs * 0.8 || itersPerDispatch > (1u << 28))
            {
                break;
            }

            itersPerDispatch = (uint)Math.Min(1u << 29, itersPerDispatch * Math.Max(2.0, _busyMs / Math.Max(ms, 0.01) * 0.9));
        }

        _measuredMs = ms;
        var final = itersPerDispatch;
        using var ready = new ManualResetEventSlim();
        Gpu = new VkGpu();
        _thread = new Thread(() =>
        {
            using var vk = new VkCompute(Busy, 4096 * 4, 2048, final, Gpu);
            ready.Set();
            var period = Stopwatch.Frequency / 90;
            var next = Stopwatch.GetTimestamp();
            while (!_stop)
            {
                vk.SubmitAndWait();
                _frames++;
                next += period;
                var wait = next - Stopwatch.GetTimestamp();
                if (wait > 0)
                {
                    Thread.Sleep(TimeSpan.FromTicks(wait * TimeSpan.TicksPerSecond / Stopwatch.Frequency));
                }
                else
                {
                    next = Stopwatch.GetTimestamp();
                }
            }
        }) { IsBackground = true };
        _thread.Start();
        ready.Wait();
        Thread.Sleep(300);
    }

    public string Describe() => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"Vulkan busy dispatch ≈ {_measuredMs:F1} ms at 90 Hz, {_frames} frames");

    public void Dispose()
    {
        _stop = true;
        _thread?.Join();
        Gpu?.Dispose();
    }
}

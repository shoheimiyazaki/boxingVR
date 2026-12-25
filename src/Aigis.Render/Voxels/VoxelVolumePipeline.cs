using System.Numerics;
using Silk.NET.Core.Native;
using Silk.NET.Shaderc;
using Silk.NET.Vulkan;

namespace Aigis.Render.Voxels;

/// <summary>
/// Draws <see cref="VoxelVolume"/>s by building their surface ON THE GPU from the 3D texture alone: no vertex buffer, no
/// CPU mesh (only a list of which faces can be seen, <see cref="VoxelSurfaceFaces"/>). Owned in one place and composed by both renderers (headless and windowed), like
/// <see cref="WorldDecalPipeline"/>, whose residency and upload pattern it follows.
/// <para>
/// <b>How the surface is made.</b> One draw per volume of <c>cells × 6 faces × 6 vertices</c>. The vertex shader turns
/// <c>gl_VertexIndex</c> into (cell, face, corner), reads the cell and its neighbour across that face with
/// <c>texelFetch</c>, and emits the face only where a filled cell (alpha ≥ 0.5) meets an empty one or the volume's edge —
/// the simplest boundary surface ("blocky" faces, no smoothing). Every other face collapses to one point outside the clip
/// volume, which the rasteriser discards. Flat-shaded with the engine's default sun and a hemisphere ambient.
/// </para>
/// <para>Opaque, depth-tested and depth-written: drawn with the opaque scene, before X-ray markers, decals and particles.
/// A volume with <see cref="VoxelVolumeDraw.Opacity"/> below 1 is drawn after the opaque ones, in two passes (depth only, then
/// blended where it is the nearest surface): what is behind it shows through its front surface only, and its own hidden faces
/// do not stack up. Things drawn later (particles, decals) behind it are hidden by its depth.</para>
/// </summary>
internal sealed unsafe class VoxelVolumePipeline : IDisposable
{
    /// <summary>
    /// Volumes resident at once (one descriptor set each). 1024: a crowded venue (2 fighters + 8 NPCs, each ~30 parts and joint
    /// bridges, plus ~50 props) names ~400 at once; 256 dropped every prop and glove (2026-12-19, restaurant stage).
    /// </summary>
    internal const int MaxVolumes = 1024;

    /// <summary>A volume no frame has drawn for this many prepares is released (see <see cref="WorldDecalPipeline"/>).</summary>
    internal const long IdleReleaseFrames = 600;

    private const string VertexSource = """
        #version 450
        layout(set = 0, binding = 0) uniform sampler3D volume;
        // cellToWorld is affine: its three rows (world.x/y/z = dot(row, vec4(cell, 1))) leave room in the 128 bytes every Vulkan
        // device guarantees for the opacity.
        layout(push_constant) uniform Push { mat4 viewProjection; vec4 cellRow0; vec4 cellRow1; vec4 cellRow2; vec4 style; } pc;
        layout(location = 0) out vec3 vColor;
        layout(location = 1) out vec3 vNormal;
        layout(location = 2) out vec3 vWorld;
        layout(location = 3) out vec2 vFace;
        layout(location = 4) flat out vec3 vEye;
        layout(location = 5) out float vBright;
        layout(location = 6) out float vOpen;
        layout(location = 7) flat out float vOpacity;
        layout(location = 8) flat out float vShade;
        layout(location = 9) noperspective out float vSunk;
        layout(location = 10) flat out float vWearer;
        // The translucent passes draw the same vertices twice (depth only, then blended with LessOrEqual): the depth must match exactly.
        invariant gl_Position;

        vec3 cellToWorld(vec3 cell) {
            vec4 p = vec4(cell, 1.0);
            return vec3(dot(pc.cellRow0, p), dot(pc.cellRow1, p), dot(pc.cellRow2, p));
        }

        vec3 cellToWorldDirection(vec3 d) {
            return vec3(dot(pc.cellRow0.xyz, d), dot(pc.cellRow1.xyz, d), dot(pc.cellRow2.xyz, d));
        }

        const ivec3 DIRS[6] = ivec3[](ivec3(1,0,0), ivec3(-1,0,0), ivec3(0,1,0), ivec3(0,-1,0), ivec3(0,0,1), ivec3(0,0,-1));
        // Four corners of each face, in the cell's own unit cube.
        const vec3 CORNERS[24] = vec3[](
            vec3(1,0,0), vec3(1,1,0), vec3(1,1,1), vec3(1,0,1),
            vec3(0,0,0), vec3(0,0,1), vec3(0,1,1), vec3(0,1,0),
            vec3(0,1,0), vec3(0,1,1), vec3(1,1,1), vec3(1,1,0),
            vec3(0,0,0), vec3(1,0,0), vec3(1,0,1), vec3(0,0,1),
            vec3(0,0,1), vec3(1,0,1), vec3(1,1,1), vec3(0,1,1),
            vec3(0,0,0), vec3(0,1,0), vec3(1,1,0), vec3(1,0,0));
        const int TRI[6] = int[](0, 1, 2, 0, 2, 3);

        void main() {
            ivec3 size = textureSize(volume, 0);
            int cell = gl_VertexIndex / 36;
            int face = (gl_VertexIndex % 36) / 6;
            int corner = TRI[gl_VertexIndex % 6];
            ivec3 c = ivec3(cell % size.x, (cell / size.x) % size.y, cell / (size.x * size.y));
            vec4 texel = texelFetch(volume, c, 0);
            ivec3 n = c + DIRS[face];
            bool inside = all(greaterThanEqual(n, ivec3(0))) && all(lessThan(n, size));
            float neighbour = inside ? texelFetch(volume, n, 0).a : 0.0;
            vNormal = vec3(0.0, 1.0, 0.0);
            vColor = vec3(0.0);
            vWorld = vec3(0.0);
            vFace = vec2(0.5);
            vEye = vec3(0.0);
            vBright = 0.0;
            vOpen = 1.0;
            vOpacity = clamp(pc.style.x, 0.0, 1.0);
            vShade = clamp(pc.style.y, 0.0, 1.0);
            vSunk = -1.0;
            vWearer = pc.style.w;
            if (texel.a < 0.5 || neighbour >= 0.5) {
                gl_Position = vec4(2.0, 2.0, 2.0, 1.0); // hidden face: one point outside the clip volume
                return;
            }

            vec3 corner3 = CORNERS[face * 4 + corner];
            vec3 local = vec3(c) + corner3;
            vec4 world = vec4(cellToWorld(local), 1.0);
            gl_Position = pc.viewProjection * world;
            // Under a cloth: the depth of the point a little farther along the line of sight. The fragment stage gives way to cloth between the two.
            bool sheltered = texel.a > 0.98 && texel.a < 0.995;
            if (pc.style.z > 0.0 && sheltered) {
                vec4 far = inverse(pc.viewProjection) * vec4(0.0, 0.0, 1.0, 0.0);
                vec3 sight = abs(far.w) > 1e-8 ? world.xyz - (far.xyz / far.w) : far.xyz;
                vec4 deeper = pc.viewProjection * vec4(world.xyz + (normalize(sight) * pc.style.z), 1.0);
                vSunk = deeper.z / deeper.w;
            }
            vWorld = world.xyz;
            // Where on the face this corner is (0..1 on the two axes in the face), for the bevel.
            vFace = face < 2 ? corner3.yz : face < 4 ? corner3.xz : corner3.xy;
            // The eye: the one point a perspective projection sends to w = 0 (x = y = 0).
            vec4 eye = inverse(pc.viewProjection) * vec4(0.0, 0.0, 1.0, 0.0);
            vEye = abs(eye.w) > 1e-8 ? eye.xyz / eye.w : world.xyz + vec3(0.0, 0.0, 1.0);
            // The shading normal: the face's own axis, bent toward the surface the cells around it make (the occupancy gradient over
            // the 3x3x3 neighbourhood). A staircase of one-cell steps (a fine grid's curved face) then shades as the slope it
            // stands for, instead of every step's top catching the key light and the rim as a bright line.
            vec3 gradient = vec3(0.0);
            for (int dz = -1; dz <= 1; dz++) {
                for (int dy = -1; dy <= 1; dy++) {
                    for (int dx = -1; dx <= 1; dx++) {
                        ivec3 q = c + ivec3(dx, dy, dz);
                        bool within = all(greaterThanEqual(q, ivec3(0))) && all(lessThan(q, size));
                        float filled = within && texelFetch(volume, q, 0).a >= 0.5 ? 1.0 : 0.0;
                        gradient -= filled * vec3(dx, dy, dz);
                    }
                }
            }

            vec3 faceAxis = vec3(DIRS[face]);
            vec3 bent = dot(gradient, gradient) > 1e-6 ? (0.3 * faceAxis) + (0.7 * normalize(gradient)) : faceAxis;
            vec3 shading = dot(bent, bent) > 0.04 ? normalize(bent) : faceAxis;
            // How open the face is to the outside (1 on a smooth outer surface, 0 in a pocket or on the riser of a step): the rim light
            // is for the silhouette, not for the small faces a staircase shows edge-on.
            vOpen = clamp(dot(shading, faceAxis), 0.0, 1.0);
            // An axis-aligned normal through rotation and per-axis scale stays on that rotated axis (the bent one nearly so).
            vNormal = normalize(cellToWorldDirection(shading));
            vColor = texel.rgb;
            // Alpha below 1 (but at least 0.5: still filled) marks a bright surface (the white of an eye): 1 gives 0, 0.5 gives 1.
            vBright = sheltered ? 0.0 : clamp((1.0 - texel.a) * 2.0, 0.0, 1.0);
        }
        """;

    private const string FragmentSource = """
        #version 450
        layout(location = 0) in vec3 vColor;
        layout(location = 1) in vec3 vNormal;
        layout(location = 2) in vec3 vWorld;
        layout(location = 3) in vec2 vFace;
        layout(location = 4) flat in vec3 vEye;
        layout(location = 5) in float vBright;
        layout(location = 6) in float vOpen;
        layout(location = 7) flat in float vOpacity;
        layout(location = 8) flat in float vShade;
        layout(location = 9) noperspective in float vSunk;
        layout(location = 10) flat in float vWearer;
        layout(set = 1, binding = 0) uniform sampler2D clothDepth;
        layout(set = 1, binding = 1) uniform sampler2D clothWearer;
        layout(location = 0) out vec4 outColor;

        void main() {
            // A body poking through the cloth it wears: the cloth's outside lies just behind this point of the body. Leave the pixel to the cloth.
            ivec2 at = ivec2(gl_FragCoord.xy);
            if (vSunk > 0.0 && all(lessThan(at, textureSize(clothDepth, 0)))) {
                float cloth = texelFetch(clothDepth, at, 0).r;
                bool mine = abs(texelFetch(clothWearer, at, 0).r - vWearer) < 0.5;
                if (mine && cloth > gl_FragCoord.z && cloth < vSunk) discard;
            }

            // Stage lighting: a key light from high above (the arena's lights), a cool fill from the sky
            // side and a dark floor, a soft sheen and a rim that lifts the silhouette off a dark backdrop.
            vec3 key = normalize(vec3(0.2, 1.0, 0.3));
            vec3 n = normalize(vNormal);
            vec3 toEye = vEye - vWorld;
            vec3 v = dot(toEye, toEye) > 1e-12 ? normalize(toEye) : n;
            float ndl = max(dot(n, key), 0.0);
            float hemi = mix(0.42, 0.66, n.y * 0.5 + 0.5); // tissues must stay told apart by colour
            vec3 lit = vColor * (hemi + 0.5 * ndl) * vShade; // vShade: how much of this stage light a dim room leaves
            lit = mix(lit, max(lit, vColor * 0.95), vBright); // bright surfaces (eye whites) read near their own colour in any light

            // Each cube's edges are slightly darker, so a carved surface reads as stacked blocks.
            vec2 e = min(vFace, 1.0 - vFace);
            float edge = min(e.x, e.y);
            lit *= mix(0.88, 1.0, smoothstep(0.0, 0.09, edge));

            vec3 h = normalize(key + v);
            float sheen = pow(max(dot(n, h), 0.0), 28.0) * 0.16;
            float rim = pow(1.0 - max(dot(n, v), 0.0), 3.0) * 0.28 * smoothstep(0.6, 0.95, vOpen);
            // The opaque pipeline does not blend, so the alpha only matters to the translucent one.
            outColor = vec4(lit + (vec3(sheen) + rim * vec3(0.72, 0.82, 1.0)) * vShade, vOpacity);
        }
        """;

    private static readonly Lazy<(uint[] Vert, uint[] Frag)> Spirv = new(() =>
    {
        using var compiler = new ShaderCompiler();
        return (compiler.Compile(VertexSource, ShaderKind.VertexShader, "voxel_volume.vert"),
            compiler.Compile(FragmentSource, ShaderKind.FragmentShader, "voxel_volume.frag"));
    });

    private readonly Vk _vk;
    private readonly PhysicalDevice _physicalDevice;
    private readonly Device _device;
    private readonly Queue _queue;
    private readonly CommandPool _commandPool;
    private readonly Dictionary<VoxelVolume, Resident> _resident = new(ReferenceEqualityComparer.Instance);
    private readonly Stack<DescriptorSet> _spareSets = new();
    private readonly List<VoxelVolume> _leaving = [];
    private readonly List<(Resident Resident, int Start, int Count)> _indexCopies = [];
    private uint[] _indexScratch = new uint[4096];
    private Silk.NET.Vulkan.Buffer _indexStaging;
    private DeviceMemory _indexStagingMemory;
    private ulong _indexStagingCapacity;
    private long _sequence;
    private bool _ready;
    private ClothDepth? _cloth;
    private Pipeline _pipeline;
    private Pipeline _depthOnlyPipeline;
    private Pipeline _blendPipeline;
    private PipelineLayout _layout;
    private ShaderModule _vert;
    private ShaderModule _frag;
    private Sampler _sampler;
    private DescriptorSetLayout _setLayout;
    private DescriptorPool _pool;

    public VoxelVolumePipeline(Vk vk, PhysicalDevice physicalDevice, Device device, Queue queue, CommandPool commandPool)
    {
        _vk = vk;
        _physicalDevice = physicalDevice;
        _device = device;
        _queue = queue;
        _commandPool = commandPool;
    }

    /// <summary>Volumes left out of the last frame because more than <see cref="MaxVolumes"/> were named.</summary>
    public int DroppedLastFrame { get; private set; }

    /// <summary>128 bytes (the size every Vulkan device guarantees): the view-projection, the three rows of the affine cell → world, the opacity.</summary>
    private struct Push
    {
        public Matrix4x4 ViewProjection;
        public Vector4 CellRow0;
        public Vector4 CellRow1;
        public Vector4 CellRow2;
        public Vector4 Style;

        /// <summary>
        /// The push for one volume. <paramref name="m"/> (cell → world) is a row-vector affine matrix (world = cell × M), so world.x is
        /// dot((M11, M21, M31, M41), (cell, 1)) and so on; its last column must be (0, 0, 0, 1).
        /// </summary>
        public static Push For(Matrix4x4 viewProjection, Matrix4x4 m, float opacity, float shade = 1f, float under = 0f, int wearer = 0) => new()
        {
            ViewProjection = viewProjection,
            CellRow0 = new Vector4(m.M11, m.M21, m.M31, m.M41),
            CellRow1 = new Vector4(m.M12, m.M22, m.M32, m.M42),
            CellRow2 = new Vector4(m.M13, m.M23, m.M33, m.M43),
            Style = new Vector4(float.IsFinite(opacity) ? Math.Clamp(opacity, 0f, 1f) : 1f, float.IsFinite(shade) ? Math.Clamp(shade, 0f, 1f) : 1f, float.IsFinite(under) ? MathF.Max(0f, under) : 0f, wearer),
        };
    }

    private sealed class Resident
    {
        public Image Image;
        public DeviceMemory Memory;
        public ImageView View;
        public DescriptorSet Set;
        public Silk.NET.Vulkan.Buffer Staging;
        public DeviceMemory StagingMemory;
        public int UploadedRevision = -1;
        public long LastUsed;

        /// <summary>The faces that can be seen; null = the volume is too large for 24-bit indices and draws every cell.</summary>
        public VoxelSurfaceFaces? Faces;
        public Silk.NET.Vulkan.Buffer Indices;
        public DeviceMemory IndexMemory;
        public ulong IndexCapacity;
        public uint IndexCount;

        /// <summary>The GPU does not hold the current faces: set when they change, cleared only once the copy has finished. A failure on the way
        /// (out of memory; the host keeps drawing) leaves it set, and the next frame sends them again, as it does the texels.</summary>
        public bool IndicesStale = true;
    }

    /// <summary>The largest index every Vulkan device must accept (<c>maxDrawIndexedIndexValue</c> without <c>fullDrawIndexUint32</c>).</summary>
    private const long MaxIndex = (1L << 24) - 1;

    /// <summary>
    /// Draw only the faces that can be seen (<see cref="VoxelSurfaceFaces"/>). Off = run the vertex stage for every cell, which the shaders
    /// then sort out themselves: the same picture, slower (the test compares the two).
    /// </summary>
    internal bool DrawsSeenFacesOnly { get; set; } = true;

    /// <summary>For the test of a failure half way: the next upload of faces throws after its buffers are made, before anything is copied.</summary>
    internal bool FailsNextIndexUpload { get; set; }

    /// <summary>
    /// Creates the pipeline on first use and uploads every volume whose texels the GPU does not hold at its current
    /// revision. Must run BEFORE the caller's render pass begins (uploads record copies and barriers).
    /// </summary>
    public void PrepareUploads(IReadOnlyList<VoxelVolumeDraw> draws, RenderPass renderPass, bool dynamicViewport, uint width, uint height)
    {
        DroppedLastFrame = 0;
        if (draws.Count == 0)
        {
            return;
        }

        EnsurePipeline(renderPass, dynamicViewport, width, height);
        _sequence++;
        foreach (var draw in draws)
        {
            ArgumentNullException.ThrowIfNull(draw.Volume);
            if (_resident.TryGetValue(draw.Volume, out var r))
            {
                r.LastUsed = _sequence;
            }
        }

        ReleaseIdle(draws);
        Dictionary<Resident, VoxelVolume>? pending = null;
        foreach (var draw in draws)
        {
            if (!_resident.TryGetValue(draw.Volume, out var resident))
            {
                if (_resident.Count >= MaxVolumes)
                {
                    DroppedLastFrame++;
                    continue;
                }

                resident = Create(draw.Volume);
                resident.LastUsed = _sequence;
                _resident.Add(draw.Volume, resident);
            }

            if (resident.UploadedRevision != draw.Volume.Revision)
            {
                (pending ??= []).TryAdd(resident, draw.Volume);
            }
        }
        if (pending is not null)
        {
            Upload(pending);
        }
    }

    /// <summary>
    /// Records one draw per resident volume (inside the scene render pass): the opaque volumes first; then the translucent ones
    /// (<see cref="VoxelVolumeDraw.IsTranslucent"/>) twice — depth only, then blended where their depth is the nearest — so a
    /// translucent body shows its front surface over the scene once, not every face behind it stacked.
    /// </summary>
    public void Draw(CommandBuffer cmd, IReadOnlyList<VoxelVolumeDraw> draws, Matrix4x4 viewProjection)
    {
        if (draws.Count == 0 || !_ready)
        {
            return;
        }

        var translucent = false;
        _vk.CmdBindPipeline(cmd, PipelineBindPoint.Graphics, _pipeline);
        BindCloth(cmd, _layout, 1);
        foreach (var draw in draws)
        {
            translucent |= draw.IsTranslucent;
            if (!draw.IsTranslucent)
            {
                DrawOne(cmd, draw, viewProjection);
            }
        }

        if (!translucent)
        {
            return;
        }

        DrawTranslucent(cmd, _depthOnlyPipeline, draws, viewProjection);
        DrawTranslucent(cmd, _blendPipeline, draws, viewProjection);
    }

    /// <summary>
    /// Draws the frame's body-covering cloth (<see cref="PrimitiveInstance.Covers"/>) for <see cref="VoxelVolumeDraw.Under"/>. After
    /// <see cref="PrepareUploads"/>, before any pass. A renderer that never calls it draws every body at its true depth.
    /// </summary>
    public void PrepareCloth(IReadOnlyList<PrimitiveInstance> instances, Matrix4x4 viewProjection, uint width, uint height) =>
        _cloth?.Prepare(instances, viewProjection, width, height);

    private void BindCloth(CommandBuffer cmd, PipelineLayout layout, uint index)
    {
        var set = _cloth!.Set;
        _vk.CmdBindDescriptorSets(cmd, PipelineBindPoint.Graphics, layout, index, 1, &set, 0, null);
    }

    // ---- the cinematic path (Aigis.Render.Cinematic) ---------------------------------------------

    private Pipeline _cinematicPipeline;
    private Pipeline _shadowPipeline;
    private PipelineLayout _cinematicLayout;
    private ShaderModule _cinematicFrag;
    private ShaderModule _shadowVert;
    private ShaderModule _shadowFrag;

    /// <summary>Makes the two pipelines the cinematic path draws bodies with: surfaces into its buffers, depth into its shadow maps.
    /// The volumes themselves are the ones this class already holds.</summary>
    /// <param name="surfaces">Its three-colour pass.</param>
    /// <param name="shadows">Its depth-only pass.</param>
    /// <param name="frameLayout">Its frame block, bound as set 1.</param>
    /// <param name="surfaceFragment">SPIR-V.</param>
    /// <param name="shadowVertex">SPIR-V.</param>
    /// <param name="shadowFragment">SPIR-V.</param>
    public void PrepareCinematic(RenderPass surfaces, RenderPass shadows, DescriptorSetLayout frameLayout, uint[] surfaceFragment, uint[] shadowVertex, uint[] shadowFragment)
    {
        if (!_ready || _cinematicPipeline.Handle != 0)
        {
            return;
        }

        _cinematicFrag = CreateShaderModule(surfaceFragment);
        _shadowVert = CreateShaderModule(shadowVertex);
        _shadowFrag = CreateShaderModule(shadowFragment);
        var layouts = stackalloc DescriptorSetLayout[3] { _setLayout, frameLayout, _cloth!.SetLayout };
        var pushRange = new PushConstantRange { StageFlags = ShaderStageFlags.VertexBit, Offset = 0, Size = (uint)sizeof(Push) };
        var layoutInfo = new PipelineLayoutCreateInfo { SType = StructureType.PipelineLayoutCreateInfo, SetLayoutCount = 3, PSetLayouts = layouts, PushConstantRangeCount = 1, PPushConstantRanges = &pushRange };
        Check(_vk.CreatePipelineLayout(_device, in layoutInfo, null, out _cinematicLayout), "CreatePipelineLayout(voxel cinematic)");
        _cinematicPipeline = CreateOpaque(_vert, _cinematicFrag, surfaces, 3, bias: false);
        _shadowPipeline = CreateOpaque(_shadowVert, _shadowFrag, shadows, 0, bias: true);
    }

    private Pipeline CreateOpaque(ShaderModule vertex, ShaderModule fragment, RenderPass pass, int colours, bool bias)
    {
        var entry = (byte*)SilkMarshal.StringToPtr("main");
        try
        {
            var stages = stackalloc PipelineShaderStageCreateInfo[2];
            stages[0] = new PipelineShaderStageCreateInfo { SType = StructureType.PipelineShaderStageCreateInfo, Stage = ShaderStageFlags.VertexBit, Module = vertex, PName = entry };
            stages[1] = new PipelineShaderStageCreateInfo { SType = StructureType.PipelineShaderStageCreateInfo, Stage = ShaderStageFlags.FragmentBit, Module = fragment, PName = entry };
            var vertexInput = new PipelineVertexInputStateCreateInfo { SType = StructureType.PipelineVertexInputStateCreateInfo };
            var inputAssembly = new PipelineInputAssemblyStateCreateInfo { SType = StructureType.PipelineInputAssemblyStateCreateInfo, Topology = PrimitiveTopology.TriangleList };
            var viewportState = new PipelineViewportStateCreateInfo { SType = StructureType.PipelineViewportStateCreateInfo, ViewportCount = 1, ScissorCount = 1 };
            var dynamicStates = stackalloc DynamicState[2] { DynamicState.Viewport, DynamicState.Scissor };
            var dynamicState = new PipelineDynamicStateCreateInfo { SType = StructureType.PipelineDynamicStateCreateInfo, DynamicStateCount = 2, PDynamicStates = dynamicStates };
            var rasterizer = new PipelineRasterizationStateCreateInfo { SType = StructureType.PipelineRasterizationStateCreateInfo, PolygonMode = PolygonMode.Fill, CullMode = CullModeFlags.None, FrontFace = FrontFace.CounterClockwise, LineWidth = 1f, DepthBiasEnable = bias, DepthBiasConstantFactor = 1f, DepthBiasSlopeFactor = 1.5f };
            var multisample = new PipelineMultisampleStateCreateInfo { SType = StructureType.PipelineMultisampleStateCreateInfo, RasterizationSamples = SampleCountFlags.Count1Bit, MinSampleShading = 1f };
            var depthStencil = new PipelineDepthStencilStateCreateInfo { SType = StructureType.PipelineDepthStencilStateCreateInfo, DepthTestEnable = true, DepthWriteEnable = true, DepthCompareOp = CompareOp.LessOrEqual };
            var attachments = stackalloc PipelineColorBlendAttachmentState[3];
            for (var i = 0; i < colours; i++)
            {
                attachments[i] = new PipelineColorBlendAttachmentState { ColorWriteMask = ColorComponentFlags.RBit | ColorComponentFlags.GBit | ColorComponentFlags.BBit | ColorComponentFlags.ABit };
            }

            var colorBlend = new PipelineColorBlendStateCreateInfo { SType = StructureType.PipelineColorBlendStateCreateInfo, AttachmentCount = (uint)colours, PAttachments = attachments };
            var info = new GraphicsPipelineCreateInfo
            {
                SType = StructureType.GraphicsPipelineCreateInfo,
                StageCount = 2,
                PStages = stages,
                PVertexInputState = &vertexInput,
                PInputAssemblyState = &inputAssembly,
                PViewportState = &viewportState,
                PRasterizationState = &rasterizer,
                PMultisampleState = &multisample,
                PDepthStencilState = &depthStencil,
                PColorBlendState = &colorBlend,
                PDynamicState = &dynamicState,
                Layout = _cinematicLayout,
                RenderPass = pass,
            };
            Check(_vk.CreateGraphicsPipelines(_device, default, 1, in info, null, out var pipeline), "CreateGraphicsPipelines(voxel cinematic)");
            return pipeline;
        }
        finally
        {
            SilkMarshal.Free((nint)entry);
        }
    }

    /// <summary>Draws the opaque bodies into the cinematic path's surface buffers.</summary>
    public void DrawCinematic(CommandBuffer cmd, IReadOnlyList<VoxelVolumeDraw> draws, Matrix4x4 viewProjection, DescriptorSet frame)
    {
        if (draws.Count == 0 || _cinematicPipeline.Handle == 0)
        {
            return;
        }

        _vk.CmdBindPipeline(cmd, PipelineBindPoint.Graphics, _cinematicPipeline);
        BindCloth(cmd, _cinematicLayout, 2);
        _vk.CmdBindDescriptorSets(cmd, PipelineBindPoint.Graphics, _cinematicLayout, 1, 1, &frame, 0, null);
        foreach (var draw in draws)
        {
            if (!draw.IsTranslucent)
            {
                DrawOne(cmd, draw, viewProjection, _cinematicLayout);
            }
        }
    }

    /// <summary>Draws bodies' depth into one of the cinematic path's shadow maps.</summary>
    public void DrawShadow(CommandBuffer cmd, IReadOnlyList<VoxelVolumeDraw> draws, Matrix4x4 viewProjection)
    {
        if (draws.Count == 0 || _shadowPipeline.Handle == 0)
        {
            return;
        }

        _vk.CmdBindPipeline(cmd, PipelineBindPoint.Graphics, _shadowPipeline);
        foreach (var draw in draws)
        {
            DrawOne(cmd, draw, viewProjection, _cinematicLayout);
        }
    }

    /// <summary>Draws only the translucent bodies (the cinematic path has drawn the rest).</summary>
    public void DrawTranslucentOnly(CommandBuffer cmd, IReadOnlyList<VoxelVolumeDraw> draws, Matrix4x4 viewProjection)
    {
        if (!_ready || !draws.Any(d => d.IsTranslucent))
        {
            return;
        }

        DrawTranslucent(cmd, _depthOnlyPipeline, draws, viewProjection);
        DrawTranslucent(cmd, _blendPipeline, draws, viewProjection);
    }

    private void DrawTranslucent(CommandBuffer cmd, Pipeline pipeline, IReadOnlyList<VoxelVolumeDraw> draws, Matrix4x4 viewProjection)
    {
        _vk.CmdBindPipeline(cmd, PipelineBindPoint.Graphics, pipeline);
        BindCloth(cmd, _layout, 1);
        foreach (var draw in draws)
        {
            if (draw.IsTranslucent)
            {
                DrawOne(cmd, draw, viewProjection);
            }
        }
    }

    private void DrawOne(CommandBuffer cmd, in VoxelVolumeDraw draw, Matrix4x4 viewProjection) => DrawOne(cmd, draw, viewProjection, _layout);

    private void DrawOne(CommandBuffer cmd, in VoxelVolumeDraw draw, Matrix4x4 viewProjection, PipelineLayout layout)
    {
        if (!_resident.TryGetValue(draw.Volume, out var resident))
        {
            return; // over the budget this frame (counted in DroppedLastFrame)
        }

        var set = resident.Set;
        _vk.CmdBindDescriptorSets(cmd, PipelineBindPoint.Graphics, layout, 0, 1, &set, 0, null);
        var push = Push.For(viewProjection, draw.CellToWorld, draw.Opacity, draw.Shade, draw.Under, draw.Wearer);
        _vk.CmdPushConstants(cmd, layout, ShaderStageFlags.VertexBit, 0, (uint)sizeof(Push), &push);
        if (resident.Faces is null || !DrawsSeenFacesOnly)
        {
            _vk.CmdDraw(cmd, (uint)(draw.Volume.CellCount * VoxelSurfaceFaces.VerticesPerCell), 1, 0, 0);
        }
        else if (resident.IndexCount > 0)
        {
            _vk.CmdBindIndexBuffer(cmd, resident.Indices, 0, IndexType.Uint32);
            _vk.CmdDrawIndexed(cmd, resident.IndexCount, 1, 0, 0, 0);
        }
    }

    /// <summary>
    /// Releases the volumes no frame has drawn for <see cref="IdleReleaseFrames"/> prepares, and — when this frame names more new
    /// volumes than the budget has room for — the least recently drawn ones that this frame does not draw. A host that builds a
    /// fresh scene several times with one renderer (drills that start a new game per trial) leaves the old scene's volumes behind;
    /// without the second rule they filled the budget and the new scene's bodies were dropped (not drawn) until the old ones idled out.
    /// </summary>
    private void ReleaseIdle(IReadOnlyList<VoxelVolumeDraw> draws)
    {
        _leaving.Clear();
        var incoming = 0;
        HashSet<VoxelVolume>? named = null;
        foreach (var draw in draws)
        {
            if (!_resident.ContainsKey(draw.Volume) && (named ??= new(ReferenceEqualityComparer.Instance)).Add(draw.Volume))
            {
                incoming++;
            }
        }

        foreach (var (volume, resident) in _resident)
        {
            if (_sequence - resident.LastUsed > IdleReleaseFrames)
            {
                _leaving.Add(volume);
            }
        }

        var over = _resident.Count - _leaving.Count + incoming - MaxVolumes;
        if (over > 0)
        {
            foreach (var (volume, _) in _resident.Where(e => e.Value.LastUsed < _sequence && _sequence - e.Value.LastUsed <= IdleReleaseFrames).OrderBy(e => e.Value.LastUsed).Take(over).ToList())
            {
                _leaving.Add(volume);
            }
        }

        if (_leaving.Count == 0)
        {
            return;
        }

        // A frame in flight may still read an image about to go: wait once for all of them.
        _vk.DeviceWaitIdle(_device);
        foreach (var volume in _leaving)
        {
            var resident = _resident[volume];
            _resident.Remove(volume);
            DestroyImages(resident);
            _spareSets.Push(resident.Set);
        }

        _leaving.Clear();
    }

    private Resident Create(VoxelVolume volume)
    {
        var resident = new Resident
        {
            Faces = (long)volume.CellCount * VoxelSurfaceFaces.VerticesPerCell <= MaxIndex + 1 ? new VoxelSurfaceFaces(volume.Width, volume.Height, volume.Depth) : null,
        };
        var size = (ulong)volume.Rgba.Length;
        var stagingInfo = new BufferCreateInfo { SType = StructureType.BufferCreateInfo, Size = size, Usage = BufferUsageFlags.TransferSrcBit, SharingMode = SharingMode.Exclusive };
        Check(_vk.CreateBuffer(_device, in stagingInfo, null, out resident.Staging), "CreateBuffer(voxelStaging)");
        _vk.GetBufferMemoryRequirements(_device, resident.Staging, out var stagingReq);
        resident.StagingMemory = AllocateMemory(stagingReq, MemoryPropertyFlags.HostVisibleBit | MemoryPropertyFlags.HostCoherentBit);
        Check(_vk.BindBufferMemory(_device, resident.Staging, resident.StagingMemory, 0), "BindBufferMemory(voxelStaging)");

        var imageInfo = new ImageCreateInfo
        {
            SType = StructureType.ImageCreateInfo,
            ImageType = ImageType.Type3D,
            Format = Format.R8G8B8A8Unorm,
            Extent = new Extent3D((uint)volume.Width, (uint)volume.Height, (uint)volume.Depth),
            MipLevels = 1,
            ArrayLayers = 1,
            Samples = SampleCountFlags.Count1Bit,
            Tiling = ImageTiling.Optimal,
            Usage = ImageUsageFlags.TransferDstBit | ImageUsageFlags.SampledBit,
            SharingMode = SharingMode.Exclusive,
            InitialLayout = ImageLayout.Undefined,
        };
        Check(_vk.CreateImage(_device, in imageInfo, null, out resident.Image), "CreateImage(voxel)");
        _vk.GetImageMemoryRequirements(_device, resident.Image, out var imageReq);
        resident.Memory = AllocateMemory(imageReq, MemoryPropertyFlags.DeviceLocalBit);
        Check(_vk.BindImageMemory(_device, resident.Image, resident.Memory, 0), "BindImageMemory(voxel)");

        var viewInfo = new ImageViewCreateInfo
        {
            SType = StructureType.ImageViewCreateInfo,
            Image = resident.Image,
            ViewType = ImageViewType.Type3D,
            Format = Format.R8G8B8A8Unorm,
            SubresourceRange = new ImageSubresourceRange(ImageAspectFlags.ColorBit, 0, 1, 0, 1),
        };
        Check(_vk.CreateImageView(_device, in viewInfo, null, out resident.View), "CreateImageView(voxel)");

        if (_spareSets.TryPop(out var spare))
        {
            resident.Set = spare;
        }
        else
        {
            var setLayout = _setLayout;
            var allocInfo = new DescriptorSetAllocateInfo { SType = StructureType.DescriptorSetAllocateInfo, DescriptorPool = _pool, DescriptorSetCount = 1, PSetLayouts = &setLayout };
            Check(_vk.AllocateDescriptorSets(_device, in allocInfo, out resident.Set), "AllocateDescriptorSets(voxel)");
        }

        var imageDescriptor = new DescriptorImageInfo { Sampler = _sampler, ImageView = resident.View, ImageLayout = ImageLayout.ShaderReadOnlyOptimal };
        var write = new WriteDescriptorSet
        {
            SType = StructureType.WriteDescriptorSet,
            DstSet = resident.Set,
            DstBinding = 0,
            DescriptorCount = 1,
            DescriptorType = DescriptorType.CombinedImageSampler,
            PImageInfo = &imageDescriptor,
        };
        _vk.UpdateDescriptorSets(_device, 1, in write, 0, null);
        return resident;
    }

    /// <summary>
    /// Copies the texels up and leaves the image readable by the vertex shader. A later upload waits for the previous
    /// frame's vertex-shader reads first (source stage = vertex shader).
    /// </summary>
    private void Upload(Dictionary<Resident, VoxelVolume> pending)
    {
        // The index lists first: a list that outgrew its buffer replaces it, which must happen before anything is recorded.
        _indexCopies.Clear();
        var written = 0;
        foreach (var (resident, volume) in pending)
        {
            if (resident.Faces is not { } faces)
            {
                continue;
            }

            resident.IndicesStale |= faces.Update(volume.Rgba, volume.GetUploadBounds(resident.UploadedRevision));
            if (resident.IndicesStale)
            {
                var start = written;
                written = faces.Append(ref _indexScratch, start);
                _indexCopies.Add((resident, start, written - start));
            }
        }

        PrepareIndexBuffers(written);
        var allocInfo = new CommandBufferAllocateInfo { SType = StructureType.CommandBufferAllocateInfo, CommandPool = _commandPool, Level = CommandBufferLevel.Primary, CommandBufferCount = 1 };
        Check(_vk.AllocateCommandBuffers(_device, in allocInfo, out var cmd), "AllocateCommandBuffers(voxelUpload)");
        var begin = new CommandBufferBeginInfo { SType = StructureType.CommandBufferBeginInfo, Flags = CommandBufferUsageFlags.OneTimeSubmitBit };
        Check(_vk.BeginCommandBuffer(cmd, in begin), "BeginCommandBuffer(voxelUpload)");

        foreach (var (resident, volume) in pending)
        {
            RecordUpload(cmd, resident, volume);
        }

        RecordIndexCopies(cmd);
        Check(_vk.EndCommandBuffer(cmd), "EndCommandBuffer(voxelUpload)");

        var fenceInfo = new FenceCreateInfo { SType = StructureType.FenceCreateInfo };
        Check(_vk.CreateFence(_device, in fenceInfo, null, out var fence), "CreateFence(voxelUpload)");
        var submit = new SubmitInfo { SType = StructureType.SubmitInfo, CommandBufferCount = 1, PCommandBuffers = &cmd };
        Check(_vk.QueueSubmit(_queue, 1, in submit, fence), "QueueSubmit(voxelUpload)");
        Check(_vk.WaitForFences(_device, 1, in fence, true, ulong.MaxValue), "WaitForFences(voxelUpload)");
        _vk.DestroyFence(_device, fence, null);
        _vk.FreeCommandBuffers(_device, _commandPool, 1, in cmd);
        foreach (var (resident, volume) in pending)
        {
            resident.UploadedRevision = volume.Revision;
        }

        foreach (var (resident, _, count) in _indexCopies)
        {
            resident.IndexCount = (uint)count;
            resident.IndicesStale = false;
        }
    }

    /// <summary>Gives every list in <see cref="_indexCopies"/> a buffer it fits in, and puts all of them in the shared staging buffer.</summary>
    private void PrepareIndexBuffers(int written)
    {
        var waited = false;
        foreach (var (resident, _, count) in _indexCopies)
        {
            resident.IndexCount = 0; // nothing to draw until the copy has finished (Upload)
            var needed = (ulong)count * sizeof(uint);
            if (needed <= resident.IndexCapacity)
            {
                continue;
            }

            if (resident.Indices.Handle != 0)
            {
                if (!waited)
                {
                    _vk.DeviceWaitIdle(_device); // a frame in flight may still read the buffer about to go
                    waited = true;
                }

                DestroyBuffer(ref resident.Indices, ref resident.IndexMemory);
                resident.IndexCapacity = 0;
            }

            // Damage opens new faces: leave room, so a body that is being cut does not get a new buffer at every blow.
            var capacity = needed + (needed / 2);
            (resident.Indices, resident.IndexMemory) = CreateBuffer(capacity, BufferUsageFlags.IndexBufferBit | BufferUsageFlags.TransferDstBit, MemoryPropertyFlags.DeviceLocalBit);
            resident.IndexCapacity = capacity;
        }

        if (written == 0)
        {
            return;
        }

        var bytes = (ulong)written * sizeof(uint);
        if (bytes > _indexStagingCapacity)
        {
            // Every upload waits for its own copies (the fence in Upload), so nothing reads the old one.
            DestroyBuffer(ref _indexStaging, ref _indexStagingMemory);
            _indexStagingCapacity = 0;
            var capacity = bytes + (bytes / 2);
            (_indexStaging, _indexStagingMemory) = CreateBuffer(capacity, BufferUsageFlags.TransferSrcBit, MemoryPropertyFlags.HostVisibleBit | MemoryPropertyFlags.HostCoherentBit);
            _indexStagingCapacity = capacity;
        }

        if (FailsNextIndexUpload)
        {
            FailsNextIndexUpload = false;
            throw new InvalidOperationException("voxel index upload failed on request");
        }

        void* mapped = null;
        Check(_vk.MapMemory(_device, _indexStagingMemory, 0, bytes, 0, ref mapped), "MapMemory(voxelIndices)");
        _indexScratch.AsSpan(0, written).CopyTo(new Span<uint>(mapped, written));
        _vk.UnmapMemory(_device, _indexStagingMemory);
    }

    /// <summary>Copies the lists up; an earlier frame's draws finish reading first, and the draws after this wait for the copy.</summary>
    private void RecordIndexCopies(CommandBuffer cmd)
    {
        if (_indexCopies.All(c => c.Count == 0))
        {
            return;
        }

        var before = new MemoryBarrier { SType = StructureType.MemoryBarrier, SrcAccessMask = AccessFlags.IndexReadBit, DstAccessMask = AccessFlags.TransferWriteBit };
        _vk.CmdPipelineBarrier(cmd, PipelineStageFlags.VertexInputBit, PipelineStageFlags.TransferBit, 0, 1, in before, 0, null, 0, null);
        foreach (var (resident, start, count) in _indexCopies)
        {
            if (count > 0)
            {
                var region = new BufferCopy((ulong)start * sizeof(uint), 0, (ulong)count * sizeof(uint));
                _vk.CmdCopyBuffer(cmd, _indexStaging, resident.Indices, 1, in region);
            }
        }

        var after = new MemoryBarrier { SType = StructureType.MemoryBarrier, SrcAccessMask = AccessFlags.TransferWriteBit, DstAccessMask = AccessFlags.IndexReadBit };
        _vk.CmdPipelineBarrier(cmd, PipelineStageFlags.TransferBit, PipelineStageFlags.VertexInputBit, 0, 1, in after, 0, null, 0, null);
    }

    private (Silk.NET.Vulkan.Buffer Buffer, DeviceMemory Memory) CreateBuffer(ulong size, BufferUsageFlags usage, MemoryPropertyFlags properties)
    {
        var info = new BufferCreateInfo { SType = StructureType.BufferCreateInfo, Size = size, Usage = usage, SharingMode = SharingMode.Exclusive };
        Check(_vk.CreateBuffer(_device, in info, null, out var buffer), "CreateBuffer(voxelIndices)");
        DeviceMemory memory = default;
        try
        {
            _vk.GetBufferMemoryRequirements(_device, buffer, out var requirements);
            memory = AllocateMemory(requirements, properties);
            Check(_vk.BindBufferMemory(_device, buffer, memory, 0), "BindBufferMemory(voxelIndices)");
            return (buffer, memory);
        }
        catch
        {
            DestroyBuffer(ref buffer, ref memory);
            throw;
        }
    }

    private void DestroyBuffer(ref Silk.NET.Vulkan.Buffer buffer, ref DeviceMemory memory)
    {
        if (buffer.Handle != 0)
        {
            _vk.DestroyBuffer(_device, buffer, null);
            buffer = default;
        }

        if (memory.Handle != 0)
        {
            _vk.FreeMemory(_device, memory, null);
            memory = default;
        }
    }

    private void RecordUpload(CommandBuffer cmd, Resident resident, VoxelVolume volume)
    {
        var bounds = volume.GetUploadBounds(resident.UploadedRevision);
        var rowBytes = bounds.Width * 4;
        var byteCount = rowBytes * bounds.Height * bounds.Depth;
        var size = (ulong)byteCount;
        void* mapped = null;
        Check(_vk.MapMemory(_device, resident.StagingMemory, 0, size, 0, ref mapped), "MapMemory(voxelStaging)");
        var target = new Span<byte>(mapped, byteCount);
        for (var z = 0; z < bounds.Depth; z++)
        {
            for (var y = 0; y < bounds.Height; y++)
            {
                var sourceOffset = 4 * (bounds.X + (volume.Width * (bounds.Y + y + (volume.Height * (bounds.Z + z)))));
                var targetOffset = rowBytes * (y + (bounds.Height * z));
                volume.Rgba.AsSpan(sourceOffset, rowBytes).CopyTo(target.Slice(targetOffset, rowBytes));
            }
        }

        _vk.UnmapMemory(_device, resident.StagingMemory);

        var first = resident.UploadedRevision < 0;
        var range = new ImageSubresourceRange(ImageAspectFlags.ColorBit, 0, 1, 0, 1);
        var toTransfer = new ImageMemoryBarrier
        {
            SType = StructureType.ImageMemoryBarrier,
            OldLayout = first ? ImageLayout.Undefined : ImageLayout.ShaderReadOnlyOptimal,
            NewLayout = ImageLayout.TransferDstOptimal,
            SrcQueueFamilyIndex = Vk.QueueFamilyIgnored,
            DstQueueFamilyIndex = Vk.QueueFamilyIgnored,
            Image = resident.Image,
            SubresourceRange = range,
            SrcAccessMask = first ? AccessFlags.None : AccessFlags.ShaderReadBit,
            DstAccessMask = AccessFlags.TransferWriteBit,
        };
        _vk.CmdPipelineBarrier(cmd, first ? PipelineStageFlags.TopOfPipeBit : PipelineStageFlags.VertexShaderBit, PipelineStageFlags.TransferBit, 0, 0, null, 0, null, 1, in toTransfer);

        var region = new BufferImageCopy
        {
            ImageSubresource = new ImageSubresourceLayers(ImageAspectFlags.ColorBit, 0, 0, 1),
            ImageOffset = new Offset3D(bounds.X, bounds.Y, bounds.Z),
            ImageExtent = new Extent3D((uint)bounds.Width, (uint)bounds.Height, (uint)bounds.Depth),
        };
        _vk.CmdCopyBufferToImage(cmd, resident.Staging, resident.Image, ImageLayout.TransferDstOptimal, 1, in region);

        var toRead = new ImageMemoryBarrier
        {
            SType = StructureType.ImageMemoryBarrier,
            OldLayout = ImageLayout.TransferDstOptimal,
            NewLayout = ImageLayout.ShaderReadOnlyOptimal,
            SrcQueueFamilyIndex = Vk.QueueFamilyIgnored,
            DstQueueFamilyIndex = Vk.QueueFamilyIgnored,
            Image = resident.Image,
            SubresourceRange = range,
            SrcAccessMask = AccessFlags.TransferWriteBit,
            DstAccessMask = AccessFlags.ShaderReadBit,
        };
        _vk.CmdPipelineBarrier(cmd, PipelineStageFlags.TransferBit, PipelineStageFlags.VertexShaderBit, 0, 0, null, 0, null, 1, in toRead);
    }

    private void EnsurePipeline(RenderPass renderPass, bool dynamicViewport, uint width, uint height)
    {
        if (_ready)
        {
            return;
        }

        var samplerInfo = new SamplerCreateInfo
        {
            SType = StructureType.SamplerCreateInfo,
            MagFilter = Filter.Nearest,
            MinFilter = Filter.Nearest,
            AddressModeU = SamplerAddressMode.ClampToEdge,
            AddressModeV = SamplerAddressMode.ClampToEdge,
            AddressModeW = SamplerAddressMode.ClampToEdge,
            MipmapMode = SamplerMipmapMode.Nearest,
            BorderColor = BorderColor.FloatTransparentBlack,
        };
        Check(_vk.CreateSampler(_device, in samplerInfo, null, out _sampler), "CreateSampler(voxel)");

        var binding = new DescriptorSetLayoutBinding { Binding = 0, DescriptorType = DescriptorType.CombinedImageSampler, DescriptorCount = 1, StageFlags = ShaderStageFlags.VertexBit };
        var setLayoutInfo = new DescriptorSetLayoutCreateInfo { SType = StructureType.DescriptorSetLayoutCreateInfo, BindingCount = 1, PBindings = &binding };
        Check(_vk.CreateDescriptorSetLayout(_device, in setLayoutInfo, null, out _setLayout), "CreateDescriptorSetLayout(voxel)");
        var poolSize = new DescriptorPoolSize { Type = DescriptorType.CombinedImageSampler, DescriptorCount = MaxVolumes };
        var poolInfo = new DescriptorPoolCreateInfo { SType = StructureType.DescriptorPoolCreateInfo, PoolSizeCount = 1, PPoolSizes = &poolSize, MaxSets = MaxVolumes };
        Check(_vk.CreateDescriptorPool(_device, in poolInfo, null, out _pool), "CreateDescriptorPool(voxel)");

        var (vertSpirv, fragSpirv) = Spirv.Value;
        _vert = CreateShaderModule(vertSpirv);
        _frag = CreateShaderModule(fragSpirv);
        var entry = (byte*)SilkMarshal.StringToPtr("main");
        try
        {
            var stages = stackalloc PipelineShaderStageCreateInfo[2];
            stages[0] = new PipelineShaderStageCreateInfo { SType = StructureType.PipelineShaderStageCreateInfo, Stage = ShaderStageFlags.VertexBit, Module = _vert, PName = entry };
            stages[1] = new PipelineShaderStageCreateInfo { SType = StructureType.PipelineShaderStageCreateInfo, Stage = ShaderStageFlags.FragmentBit, Module = _frag, PName = entry };
            var vertexInput = new PipelineVertexInputStateCreateInfo { SType = StructureType.PipelineVertexInputStateCreateInfo };
            var inputAssembly = new PipelineInputAssemblyStateCreateInfo { SType = StructureType.PipelineInputAssemblyStateCreateInfo, Topology = PrimitiveTopology.TriangleList };
            var viewport = new Viewport { X = 0, Y = 0, Width = width, Height = height, MinDepth = 0, MaxDepth = 1 };
            var scissor = new Rect2D(new Offset2D(0, 0), new Extent2D(width, height));
            var viewportState = dynamicViewport
                ? new PipelineViewportStateCreateInfo { SType = StructureType.PipelineViewportStateCreateInfo, ViewportCount = 1, ScissorCount = 1 }
                : new PipelineViewportStateCreateInfo { SType = StructureType.PipelineViewportStateCreateInfo, ViewportCount = 1, PViewports = &viewport, ScissorCount = 1, PScissors = &scissor };
            var dynamicStates = stackalloc DynamicState[2] { DynamicState.Viewport, DynamicState.Scissor };
            var dynamicState = new PipelineDynamicStateCreateInfo { SType = StructureType.PipelineDynamicStateCreateInfo, DynamicStateCount = 2, PDynamicStates = dynamicStates };
            // No culling: the face winding depends on the volume's handedness after its transform, and only boundary
            // faces are ever emitted, so culling would save little.
            var rasterizer = new PipelineRasterizationStateCreateInfo { SType = StructureType.PipelineRasterizationStateCreateInfo, PolygonMode = PolygonMode.Fill, CullMode = CullModeFlags.None, FrontFace = FrontFace.CounterClockwise, LineWidth = 1f };
            var multisample = new PipelineMultisampleStateCreateInfo { SType = StructureType.PipelineMultisampleStateCreateInfo, RasterizationSamples = SampleCountFlags.Count1Bit, MinSampleShading = 1f };
            var depthStencil = new PipelineDepthStencilStateCreateInfo { SType = StructureType.PipelineDepthStencilStateCreateInfo, DepthTestEnable = true, DepthWriteEnable = true, DepthCompareOp = CompareOp.LessOrEqual };
            var blendAttachment = new PipelineColorBlendAttachmentState
            {
                ColorWriteMask = ColorComponentFlags.RBit | ColorComponentFlags.GBit | ColorComponentFlags.BBit | ColorComponentFlags.ABit,
                BlendEnable = false,
            };
            var colorBlend = new PipelineColorBlendStateCreateInfo { SType = StructureType.PipelineColorBlendStateCreateInfo, AttachmentCount = 1, PAttachments = &blendAttachment };
            var pushRange = new PushConstantRange { StageFlags = ShaderStageFlags.VertexBit, Offset = 0, Size = (uint)sizeof(Push) };
            _cloth = new ClothDepth(_vk, _physicalDevice, _device, _queue, _commandPool);
            var setLayouts = stackalloc DescriptorSetLayout[2] { _setLayout, _cloth.SetLayout };
            var layoutInfo = new PipelineLayoutCreateInfo { SType = StructureType.PipelineLayoutCreateInfo, SetLayoutCount = 2, PSetLayouts = setLayouts, PushConstantRangeCount = 1, PPushConstantRanges = &pushRange };
            Check(_vk.CreatePipelineLayout(_device, in layoutInfo, null, out _layout), "CreatePipelineLayout(voxel)");
            var pipelineInfo = new GraphicsPipelineCreateInfo
            {
                SType = StructureType.GraphicsPipelineCreateInfo,
                StageCount = 2,
                PStages = stages,
                PVertexInputState = &vertexInput,
                PInputAssemblyState = &inputAssembly,
                PViewportState = &viewportState,
                PRasterizationState = &rasterizer,
                PMultisampleState = &multisample,
                PDepthStencilState = &depthStencil,
                PColorBlendState = &colorBlend,
                PDynamicState = dynamicViewport ? &dynamicState : null,
                Layout = _layout,
                RenderPass = renderPass,
                Subpass = 0,
            };
            Check(_vk.CreateGraphicsPipelines(_device, default, 1, in pipelineInfo, null, out _pipeline), "CreateGraphicsPipelines(voxel)");

            // Translucent, pass 1: depth only (no colour), so pass 2 colours only each pixel's nearest translucent surface.
            blendAttachment.ColorWriteMask = 0;
            Check(_vk.CreateGraphicsPipelines(_device, default, 1, in pipelineInfo, null, out _depthOnlyPipeline), "CreateGraphicsPipelines(voxel depth only)");

            // Translucent, pass 2: the same vertices pass LessOrEqual exactly where pass 1 wrote; blended, depth left as it is.
            depthStencil.DepthWriteEnable = false;
            blendAttachment = new PipelineColorBlendAttachmentState
            {
                ColorWriteMask = ColorComponentFlags.RBit | ColorComponentFlags.GBit | ColorComponentFlags.BBit,
                BlendEnable = true,
                SrcColorBlendFactor = BlendFactor.SrcAlpha,
                DstColorBlendFactor = BlendFactor.OneMinusSrcAlpha,
                ColorBlendOp = BlendOp.Add,
                SrcAlphaBlendFactor = BlendFactor.Zero,
                DstAlphaBlendFactor = BlendFactor.One,
                AlphaBlendOp = BlendOp.Add,
            };
            Check(_vk.CreateGraphicsPipelines(_device, default, 1, in pipelineInfo, null, out _blendPipeline), "CreateGraphicsPipelines(voxel blend)");
        }
        finally
        {
            SilkMarshal.Free((nint)entry);
        }

        _ready = true;
    }

    private ShaderModule CreateShaderModule(uint[] spirv)
    {
        fixed (uint* code = spirv)
        {
            var info = new ShaderModuleCreateInfo { SType = StructureType.ShaderModuleCreateInfo, CodeSize = (nuint)(spirv.Length * sizeof(uint)), PCode = code };
            Check(_vk.CreateShaderModule(_device, in info, null, out var module), "CreateShaderModule(voxel)");
            return module;
        }
    }

    private DeviceMemory AllocateMemory(MemoryRequirements req, MemoryPropertyFlags flags)
    {
        _vk.GetPhysicalDeviceMemoryProperties(_physicalDevice, out var props);
        for (uint i = 0; i < props.MemoryTypeCount; i++)
        {
            if ((req.MemoryTypeBits & (1u << (int)i)) != 0 && (props.MemoryTypes[(int)i].PropertyFlags & flags) == flags)
            {
                var allocInfo = new MemoryAllocateInfo { SType = StructureType.MemoryAllocateInfo, AllocationSize = req.Size, MemoryTypeIndex = i };
                Check(_vk.AllocateMemory(_device, in allocInfo, null, out var memory), "AllocateMemory(voxel)");
                return memory;
            }
        }

        throw new InvalidOperationException($"No Vulkan memory type satisfies {flags} for a voxel volume.");
    }

    private void DestroyImages(Resident r)
    {
        if (r.View.Handle != 0)
        {
            _vk.DestroyImageView(_device, r.View, null);
            r.View = default;
        }

        if (r.Image.Handle != 0)
        {
            _vk.DestroyImage(_device, r.Image, null);
            r.Image = default;
        }

        if (r.Memory.Handle != 0)
        {
            _vk.FreeMemory(_device, r.Memory, null);
            r.Memory = default;
        }

        if (r.Staging.Handle != 0)
        {
            _vk.DestroyBuffer(_device, r.Staging, null);
            r.Staging = default;
        }

        if (r.StagingMemory.Handle != 0)
        {
            _vk.FreeMemory(_device, r.StagingMemory, null);
            r.StagingMemory = default;
        }

        DestroyBuffer(ref r.Indices, ref r.IndexMemory);
        r.IndexCapacity = 0;
    }

    private static void Check(Result result, string what)
    {
        if (result != Result.Success)
        {
            throw new InvalidOperationException($"Vulkan {what} failed: {result}");
        }
    }

    public void Dispose()
    {
        foreach (var r in _resident.Values)
        {
            DestroyImages(r);
        }

        _resident.Clear();
        DestroyBuffer(ref _indexStaging, ref _indexStagingMemory);
        _cloth?.Dispose();
        if (_pool.Handle != 0)
        {
            _vk.DestroyDescriptorPool(_device, _pool, null);
        }

        if (_setLayout.Handle != 0)
        {
            _vk.DestroyDescriptorSetLayout(_device, _setLayout, null);
        }

        if (_sampler.Handle != 0)
        {
            _vk.DestroySampler(_device, _sampler, null);
        }

        foreach (var pipeline in new[] { _pipeline, _depthOnlyPipeline, _blendPipeline, _cinematicPipeline, _shadowPipeline })
        {
            if (pipeline.Handle != 0)
            {
                _vk.DestroyPipeline(_device, pipeline, null);
            }
        }

        if (_cinematicLayout.Handle != 0)
        {
            _vk.DestroyPipelineLayout(_device, _cinematicLayout, null);
            _vk.DestroyShaderModule(_device, _cinematicFrag, null);
            _vk.DestroyShaderModule(_device, _shadowVert, null);
            _vk.DestroyShaderModule(_device, _shadowFrag, null);
        }

        if (_layout.Handle != 0)
        {
            _vk.DestroyPipelineLayout(_device, _layout, null);
        }

        if (_vert.Handle != 0)
        {
            _vk.DestroyShaderModule(_device, _vert, null);
        }

        if (_frag.Handle != 0)
        {
            _vk.DestroyShaderModule(_device, _frag, null);
        }
    }
}

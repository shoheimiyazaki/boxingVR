using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Aigis.Render.Voxels;
using Silk.NET.Shaderc;
using Silk.NET.Vulkan;

namespace Aigis.Render.Cinematic;

/// <summary>
/// The deferred HDR path a <see cref="SceneEnvironment"/> asks for: shadow maps, surface buffers, light in linear colour, screen-space
/// reflections, air with shafts of light, rain, glow, film curve. Both renderers own one and draw the same picture with it. It draws
/// the opaque scene only; <see cref="Resolve"/> then writes colour and depth into the renderer's own scene pass, and everything that
/// is drawn over a scene (particles, stains, glows, HUD) goes on as before.
/// <para>Order: <see cref="Prepare"/> (no pass open, the previous frame finished), <see cref="Record"/> (no pass open),
/// <see cref="Resolve"/> (inside the scene pass).</para>
/// </summary>
internal sealed unsafe partial class CinematicPipeline : IDisposable
{
    private const int ShadowSize = 2048;
    private const int SunLayer = 0;
    private const int RainLayer = 1;
    private const int FirstSpotLayer = 2;
    private const int ShadowLayers = FirstSpotLayer + SceneEnvironment.MaxShadowedSpots;
    private const int BloomLevels = 7;

    /// <summary>Weight of each coarser glow in the finer one: the wider, the softer the halo.</summary>
    private const float BloomSpread = 0.62f;

    /// <summary>The first spot shadow plane, metres from the lamp: the lamp's own housing is nearer.</summary>
    private const float SpotShadowNear = 0.12f;

    private static readonly Lazy<Dictionary<string, uint[]>> Spirv = new(() =>
    {
        using var compiler = new ShaderCompiler();
        var all = new Dictionary<string, uint[]>
        {
            ["instance.vert"] = compiler.Compile(CinematicShaders.InstanceVertex, ShaderKind.VertexShader, "cinematic_instance.vert"),
            ["voxelShadow.vert"] = compiler.Compile(CinematicShaders.VoxelShadowVertex, ShaderKind.VertexShader, "cinematic_voxel_shadow.vert"),
            ["fullscreen.vert"] = compiler.Compile(CinematicShaders.FullscreenVertex, ShaderKind.VertexShader, "cinematic_fullscreen.vert"),
        };
        foreach (var (name, source) in new (string, string)[]
        {
            ("instance", CinematicShaders.InstanceFragment), ("instanceShadow", CinematicShaders.InstanceShadowFragment),
            ("voxel", CinematicShaders.VoxelFragment), ("empty", CinematicShaders.EmptyFragment),
            ("occlusion", CinematicShaders.OcclusionFragment), ("scatter", CinematicShaders.ScatterFragment),
            ("lighting", CinematicShaders.LightingFragment), ("reflection", CinematicShaders.ReflectionFragment),
            ("composite", CinematicShaders.CompositeFragment), ("bloomDown", CinematicShaders.BloomDownFragment),
            ("bloomUp", CinematicShaders.BloomUpFragment), ("grade", CinematicShaders.GradeFragment), ("resolve", CinematicShaders.ResolveFragment),
        })
        {
            all[name] = compiler.Compile(source, ShaderKind.FragmentShader, $"cinematic_{name}.frag");
        }

        return all;
    });

    [StructLayout(LayoutKind.Sequential)]
    private struct LightGpu
    {
        public Vector4 PositionRange;
        public Vector4 Color;
        public Vector4 Direction;
        public Vector4 Cone;
    }

    [InlineArray(SceneEnvironment.MaxLights)]
    private struct LightSlots
    {
        private LightGpu _element0;
    }

    [InlineArray(ShadowLayers)]
    private struct ShadowSlots
    {
        private Matrix4x4 _element0;
    }

    [InlineArray(9)]
    private struct HarmonicSlots
    {
        private Vector4 _element0;
    }

    /// <summary>Mirrors the <c>Frame</c> block in <see cref="CinematicShaders"/> (std140: every member is a multiple of 16 bytes).</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct FrameUniform
    {
        public Matrix4x4 ViewProjection;
        public ShadowSlots Shadow;
        public Vector4 Eye;
        public Vector4 Forward;
        public Vector4 RayOrigin;
        public Vector4 RayRight;
        public Vector4 RayDown;
        public Vector4 Target;
        public Vector4 DepthRange;
        public Vector4 SunDirection;
        public Vector4 SunColor;
        public HarmonicSlots Harmonics;
        public Vector4 Ambient;
        public Vector4 Fog;
        public Vector4 FogTint;
        public Vector4 Scatter;
        public Vector4 Weather;
        public Vector4 Grade;
        public Vector4 ShadowTint;
        public Vector4 HighlightTint;
        public Vector4 Sky;
        public Vector4 SkyShape;
        public Vector4 Counts;
        public LightSlots Lights;
    }

    private readonly Vk _vk;
    private readonly PhysicalDevice _physicalDevice;
    private readonly Device _device;
    private readonly Queue _queue;
    private readonly CommandPool _commandPool;
    private readonly CinematicInstances _instances = new();
    private readonly Matrix4x4[] _shadowViews = new Matrix4x4[ShadowLayers];
    private readonly Vector4[] _spotReach = new Vector4[SceneEnvironment.MaxShadowedSpots];
    private readonly List<VoxelVolumeDraw> _shadowBodies = [];
    private SceneEnvironment _environment = new();
    private IReadOnlyList<VoxelVolumeDraw> _voxelDraws = [];
    private VoxelVolumePipeline? _voxels;
    private Matrix4x4 _viewProjection;
    private int _spotCount;

    public CinematicPipeline(Vk vk, PhysicalDevice physicalDevice, Device device, Queue queue, CommandPool commandPool)
    {
        _vk = vk;
        _physicalDevice = physicalDevice;
        _device = device;
        _queue = queue;
        _commandPool = commandPool;
    }

    /// <summary>
    /// Uploads a frame. Call with no pass open and the last frame that used this pipeline finished on the GPU.
    /// </summary>
    /// <param name="environment">The place.</param>
    /// <param name="instances">The frame's instances; only the opaque scene's are drawn here (<see cref="CinematicInstances.IsScene"/>).</param>
    /// <param name="bodies">The frame's voxel volumes, already uploaded by <paramref name="voxels"/>; translucent ones are left to the ordinary path.</param>
    /// <param name="viewProjection">The camera.</param>
    /// <param name="eye">Its position.</param>
    /// <param name="width">Size of the scene pass <see cref="Resolve"/> is called in.</param>
    /// <param name="height">See <paramref name="width"/>.</param>
    /// <param name="textures">The resident surface textures.</param>
    /// <param name="voxels">The renderer's voxel pipeline, or <see langword="null"/> when it has drawn none yet.</param>
    /// <param name="scenePass">The render pass <see cref="Resolve"/> is called in.</param>
    public void Prepare(
        SceneEnvironment environment, IReadOnlyList<PrimitiveInstance> instances, IReadOnlyList<VoxelVolumeDraw> bodies,
        Matrix4x4 viewProjection, Vector3 eye, uint width, uint height, SurfaceTextureArray textures, VoxelVolumePipeline? voxels, RenderPass scenePass)
    {
        environment.Validate();
        EnsureFixed(scenePass);
        EnsureTargets(
            Math.Max(1u, (uint)MathF.Round(width * environment.Supersample)),
            Math.Max(1u, (uint)MathF.Round(height * environment.Supersample)));
        EnsureSky(environment.Sky);
        _environment = environment;
        _viewProjection = viewProjection;
        _voxelDraws = bodies;
        _voxels = voxels;
        _voxels?.PrepareCinematic(_gbufferPass, _shadowPass, _frameLayout, Spirv.Value["voxel"], Spirv.Value["voxelShadow.vert"], Spirv.Value["empty"]);
        _instances.Pack(instances, viewProjection, environment);
        UploadInstances(_instances.Data);
        foreach (var batch in _instances.Batches)
        {
            EnsureGeometry(batch);
        }

        PlaceShadows();
        WriteFrame(eye);
        WriteFrameSet(textures);
    }

    /// <summary>Records every pass up to the finished picture. No pass may be open.</summary>
    public void Record(CommandBuffer cmd)
    {
        RecordShadows(cmd);
        RecordSurfaces(cmd);
        FullScreen(cmd, _occlusion, "occlusion");
        FullScreen(cmd, _scatter, "scatter");
        FullScreen(cmd, _lit, "lighting");
        FullScreen(cmd, _reflection, "reflection");
        FullScreen(cmd, _composite, "composite");
        RecordBloom(cmd);
        FullScreen(cmd, _display, "grade");
    }

    /// <summary>Draws the finished picture and its depth into the open scene pass.</summary>
    /// <param name="cmd">Recording, inside the pass given to <see cref="Prepare"/>.</param>
    /// <param name="area">Where in that pass the picture goes (the size given to <see cref="Prepare"/>).</param>
    public void Resolve(CommandBuffer cmd, RenderViewport area)
    {
        SetArea(cmd, area);
        _vk.CmdBindPipeline(cmd, PipelineBindPoint.Graphics, _pipelines["resolve"]);
        BindFrame(cmd);
        _vk.CmdDraw(cmd, 3, 1, 0, 0);
    }

    // ---- passes ---------------------------------------------------------------------------------

    private void RecordShadows(CommandBuffer cmd)
    {
        for (var layer = 0; layer < ShadowLayers; layer++)
        {
            BeginPass(cmd, _shadowPass, _shadowFramebuffers[layer], ShadowSize, ShadowSize, 0, clearDepth: true);
            if (IsShadowUsed(layer))
            {
                DrawInstances(cmd, "shadow", _shadowViews[layer], casters: true);
                if (layer != RainLayer)
                {
                    _voxels?.DrawShadow(cmd, BodiesFor(layer), _shadowViews[layer]);
                }
            }

            _vk.CmdEndRenderPass(cmd);
        }
    }

    private bool IsShadowUsed(int layer) => layer switch
    {
        SunLayer => _environment.SunIntensity > 0f,
        RainLayer => true, // also says where a roof shuts out the sky
        _ => layer - FirstSpotLayer < _spotCount,
    };

    /// <summary>The bodies a shadow map can hold: drawing one costs its every cell, so a lamp skips those beyond its reach.</summary>
    private List<VoxelVolumeDraw> BodiesFor(int layer)
    {
        _shadowBodies.Clear();
        foreach (var body in _voxelDraws)
        {
            if (body.IsTranslucent)
            {
                continue;
            }

            if (layer >= FirstSpotLayer)
            {
                var reach = _spotReach[layer - FirstSpotLayer];
                var middle = Vector3.Transform(new Vector3(body.Volume.Width, body.Volume.Height, body.Volume.Depth) * 0.5f, body.CellToWorld);
                var corner = Vector3.Transform(Vector3.Zero, body.CellToWorld);
                if (Vector3.Distance(middle, new Vector3(reach.X, reach.Y, reach.Z)) > reach.W + Vector3.Distance(middle, corner))
                {
                    continue;
                }
            }

            _shadowBodies.Add(body);
        }

        return _shadowBodies;
    }

    private void RecordSurfaces(CommandBuffer cmd)
    {
        BeginPass(cmd, _gbufferPass, _gbufferFramebuffer, _width, _height, 3, clearDepth: true);
        DrawInstances(cmd, "instance", _viewProjection, casters: false);
        _voxels?.DrawCinematic(cmd, _voxelDraws, _viewProjection, _frameSet);
        _vk.CmdEndRenderPass(cmd);
    }

    private void DrawInstances(CommandBuffer cmd, string pipeline, Matrix4x4 viewProjection, bool casters)
    {
        if (_instances.Count == 0)
        {
            return;
        }

        _vk.CmdBindPipeline(cmd, PipelineBindPoint.Graphics, _pipelines[pipeline]);
        BindFrame(cmd);
        _vk.CmdPushConstants(cmd, _frameLayoutPipeline, PushStages, 0, (uint)sizeof(Matrix4x4), &viewProjection);
        var buffers = stackalloc Silk.NET.Vulkan.Buffer[2];
        var offsets = stackalloc ulong[2] { 0, 0 };
        buffers[1] = _instanceBuffer.Handle;
        foreach (var batch in _instances.Batches)
        {
            var count = casters ? batch.Casters : batch.Seen;
            if (count == 0)
            {
                continue;
            }

            var (vertices, vertexCount) = Geometry(batch);
            buffers[0] = vertices;
            _vk.CmdBindVertexBuffers(cmd, 0, 2, buffers, offsets);
            _vk.CmdDraw(cmd, vertexCount, (uint)count, 0, (uint)(casters ? batch.FirstCaster : batch.First));
        }
    }

    private void FullScreen(CommandBuffer cmd, Target target, string pipeline)
    {
        BeginPass(cmd, target.Pass, target.Framebuffer, target.Width, target.Height, 0, clearDepth: false);
        _vk.CmdBindPipeline(cmd, PipelineBindPoint.Graphics, _pipelines[pipeline]);
        BindFrame(cmd);
        _vk.CmdDraw(cmd, 3, 1, 0, 0);
        _vk.CmdEndRenderPass(cmd);
    }

    private void RecordBloom(CommandBuffer cmd)
    {
        for (var i = 0; i < _bloom.Length; i++)
        {
            var source = i == 0 ? _composite : _bloom[i - 1];
            BloomStep(cmd, _bloom[i], _bloom[i].Pass, "bloomDown", _bloomSets[i], new Vector4(1f / source.Width, 1f / source.Height, i == 0 ? 1f : 0f, 0f));
        }

        for (var i = _bloom.Length - 1; i > 0; i--)
        {
            BloomStep(cmd, _bloom[i - 1], _loadPass, "bloomUp", _bloomSets[i + 1], new Vector4(1f / _bloom[i].Width, 1f / _bloom[i].Height, 0f, BloomSpread));
        }
    }

    private void BloomStep(CommandBuffer cmd, Target target, RenderPass pass, string pipeline, DescriptorSet source, Vector4 push)
    {
        BeginPass(cmd, pass, target.Framebuffer, target.Width, target.Height, 0, clearDepth: false);
        _vk.CmdBindPipeline(cmd, PipelineBindPoint.Graphics, _pipelines[pipeline]);
        _vk.CmdBindDescriptorSets(cmd, PipelineBindPoint.Graphics, _bloomLayoutPipeline, 0, 1, &source, 0, null);
        _vk.CmdPushConstants(cmd, _bloomLayoutPipeline, ShaderStageFlags.FragmentBit, 0, (uint)sizeof(Vector4), &push);
        _vk.CmdDraw(cmd, 3, 1, 0, 0);
        _vk.CmdEndRenderPass(cmd);
    }

    private void BindFrame(CommandBuffer cmd)
    {
        var set = _frameSet;
        _vk.CmdBindDescriptorSets(cmd, PipelineBindPoint.Graphics, _frameLayoutPipeline, 0, 1, &set, 0, null);
    }

    private void BeginPass(CommandBuffer cmd, RenderPass pass, Framebuffer framebuffer, uint width, uint height, int clearedColours, bool clearDepth)
    {
        var clears = stackalloc ClearValue[4];
        for (var i = 0; i < clearedColours; i++)
        {
            clears[i] = new ClearValue { Color = new ClearColorValue(0f, 0f, 0f, 0f) };
        }

        clears[clearedColours] = new ClearValue { DepthStencil = new ClearDepthStencilValue(1f, 0) };
        var begin = new RenderPassBeginInfo
        {
            SType = StructureType.RenderPassBeginInfo,
            RenderPass = pass,
            Framebuffer = framebuffer,
            RenderArea = new Rect2D(new Offset2D(0, 0), new Extent2D(width, height)),
            ClearValueCount = clearDepth ? (uint)clearedColours + 1u : 0u,
            PClearValues = clears,
        };
        _vk.CmdBeginRenderPass(cmd, in begin, SubpassContents.Inline);
        SetArea(cmd, new RenderViewport(0, 0, (int)width, (int)height));
    }

    private void SetArea(CommandBuffer cmd, RenderViewport area)
    {
        var viewport = new Viewport { X = area.XPx, Y = area.YPx, Width = area.WidthPx, Height = area.HeightPx, MinDepth = 0, MaxDepth = 1 };
        var scissor = new Rect2D(new Offset2D(area.XPx, area.YPx), new Extent2D((uint)area.WidthPx, (uint)area.HeightPx));
        _vk.CmdSetViewport(cmd, 0, 1, &viewport);
        _vk.CmdSetScissor(cmd, 0, 1, &scissor);
    }

    // ---- the frame's numbers --------------------------------------------------------------------

    private void PlaceShadows()
    {
        var e = _environment;
        _shadowViews[SunLayer] = TowardLight(Camera.DirectionalShadowViewProjection(e.ShadowMin, e.ShadowMax, Vector3.Normalize(e.SunDirection)), e.ShadowCasterReach);
        _shadowViews[RainLayer] = TowardLight(Camera.DirectionalShadowViewProjection(e.ShadowMin, e.ShadowMax, Vector3.UnitY), e.ShadowCasterReach);
        _spotCount = 0;
        foreach (var light in e.Lights)
        {
            if (_spotCount == SceneEnvironment.MaxShadowedSpots)
            {
                break;
            }

            if (!light.IsSpot || !light.CastsShadow)
            {
                continue;
            }

            var direction = Vector3.Normalize(light.Direction);
            var up = MathF.Abs(direction.Y) > 0.98f ? Vector3.UnitZ : Vector3.UnitY;
            var angle = Math.Clamp(2.1f * MathF.Acos(Math.Clamp(light.OuterCosine, 0f, 0.999f)), 0.1f, 2.8f);
            var near = MathF.Min(SpotShadowNear * e.WorldScale, light.Range * 0.5f);
            _shadowViews[FirstSpotLayer + _spotCount] = Camera.ViewProjection(light.Position, light.Position + direction, up, angle, 1f, near, light.Range);
            _spotReach[_spotCount] = new Vector4(light.Position, light.Range);
            _spotCount++;
        }
    }

    private void WriteFrame(Vector3 eye)
    {
        var e = _environment;
        var vp = _viewProjection;
        var frame = new FrameUniform { ViewProjection = vp, Eye = new Vector4(eye, e.Time) };
        for (var i = 0; i < ShadowLayers; i++)
        {
            frame.Shadow[i] = _shadowViews[i];
        }

        // Depth is a + b / distance along the view's third column, distance the fourth.
        var w3 = new Vector3(vp.M14, vp.M24, vp.M34);
        var z3 = new Vector3(vp.M13, vp.M23, vp.M33);
        var a = Vector3.Dot(z3, w3) / Vector3.Dot(w3, w3);
        var b = vp.M43 - (a * vp.M44);
        frame.Forward = new Vector4(Vector3.Normalize(w3), 0f);
        frame.DepthRange = new Vector4(a, b, new Vector3(vp.M12, vp.M22, vp.M32).Length(), 0f);
        if (!Matrix4x4.Invert(vp, out var inverse))
        {
            throw new ArgumentException("The camera's matrix has no inverse.");
        }

        var topLeft = Ray(-1f, -1f);
        frame.RayOrigin = new Vector4(topLeft, 0f);
        frame.RayRight = new Vector4(Ray(1f, -1f) - topLeft, 0f);
        frame.RayDown = new Vector4(Ray(-1f, 1f) - topLeft, 0f);
        Vector3 Ray(float x, float y)
        {
            const float depth = 0.98f;
            var p = Vector4.Transform(new Vector4(x, y, depth, 1f), inverse);
            return ((new Vector3(p.X, p.Y, p.Z) / p.W) - eye) / (b / (depth - a));
        }

        frame.Target = new Vector4(_width, _height, 1f / _width, 1f / _height);
        frame.SunDirection = new Vector4(Vector3.Normalize(e.SunDirection), e.SunSoftness);
        frame.SunColor = new Vector4(e.SunColor * MathF.Max(e.SunIntensity, 0f), 1f / ShadowSize);
        for (var i = 0; i < 9; i++)
        {
            frame.Harmonics[i] = e.Sky is { } sky ? new Vector4(Turned(sky.Harmonics, i, e.SkyRotation), 0f) : default;
        }

        var metres = 1f / e.WorldScale;
        frame.Ambient = new Vector4(e.Ambient, e.SkyAmbient);
        frame.Fog = new Vector4(e.Fog.Density, e.Fog.HeightFalloff, e.Fog.BaseHeight, Math.Clamp(e.Fog.MaxOpacity, 0f, 1f));
        frame.FogTint = new Vector4(e.Fog.Tint, e.Fog.MaxDistance * e.WorldScale);
        frame.Scatter = new Vector4(e.SunIntensity > 0f ? e.Fog.SunScatter : 0f, e.Fog.LightScatter, Math.Clamp(e.Fog.Anisotropy, 0f, 0.9f), metres);
        frame.Weather = new Vector4(e.Weather.Wetness, e.Weather.Puddles, e.Weather.Ripples, e.Weather.Rain);
        frame.Grade = new Vector4(e.Grade.Exposure, e.Grade.Contrast, e.Grade.Saturation, e.Grade.Temperature);
        frame.ShadowTint = new Vector4(e.Grade.Shadows, e.Grade.Bloom);
        frame.HighlightTint = new Vector4(e.Grade.Highlights, e.Weather.Wind);
        frame.Sky = new Vector4(e.SkyRotation, e.SkyIntensity, e.SkyCellDegrees * MathF.PI / 180f, e.SkyReflection);
        frame.SkyShape = new Vector4(_skyWidth, _skyHeight, e.Sky is null ? 0f : 1f, _skyMips);
        frame.Counts = new Vector4(e.Lights.Length, e.Supersample, 0f, 0f);
        var spot = 0;
        for (var i = 0; i < e.Lights.Length; i++)
        {
            var light = e.Lights[i];
            var layer = light.IsSpot && light.CastsShadow && spot < _spotCount ? FirstSpotLayer + spot++ : -1;
            frame.Lights[i] = new LightGpu
            {
                PositionRange = new Vector4(light.Position, light.Range),
                Color = new Vector4(light.Color * light.Intensity, light.Scatter),
                Direction = new Vector4(light.IsSpot ? Vector3.Normalize(light.Direction) : -Vector3.UnitY, light.OuterCosine),
                Cone = new Vector4(MathF.Max(light.InnerCosine, light.OuterCosine + 0.001f), layer, light.Radius, light.IsSpot ? 1f : 0f),
            };
        }

        Unsafe.CopyBlock(_frameBuffer.Mapped, &frame, (uint)sizeof(FrameUniform));
    }

    /// <summary>The sky's harmonics after the sky has been turned about the vertical, coefficient by coefficient.</summary>
    internal static Vector3 Turned(IReadOnlyList<Vector3> sh, int i, float angle)
    {
        // A world direction (x, y, z) reads the picture at azimuth + angle, that is at (c x - s z, y, s x + c z): see SkyPanorama.Direction.
        var (s, c) = MathF.SinCos(angle);
        var (s2, c2) = MathF.SinCos(2f * angle);
        return i switch
        {
            2 => (sh[2] * c) - (sh[3] * s),
            3 => (sh[3] * c) + (sh[2] * s),
            1 or 0 => sh[i],
            _ => Band2(sh, i, s, c, s2, c2),
        };
    }

    private static Vector3 Band2(IReadOnlyList<Vector3> sh, int i, float s, float c, float s2, float c2)
    {
        // Polynomials in x, z (y fixed): xy and yz turn as a vector; the rest go through x^2, z^2 and xz.
        const float k0 = 0.315392f;
        const float k1 = 1.092548f;
        const float k2 = 0.546274f;
        switch (i)
        {
            case 4: return (sh[4] * c) + (sh[5] * s);
            case 5: return (sh[5] * c) - (sh[4] * s);
        }

        var xx = (sh[8] * k2) - (sh[6] * k0);
        var yy = -(sh[8] * k2) - (sh[6] * k0);
        var zz = sh[6] * (2f * k0);
        var xz = sh[7] * k1;
        var nxx = (xx * c * c) + (zz * s * s) + (xz * s * c);
        var nzz = (xx * s * s) + (zz * c * c) - (xz * s * c);
        var nxz = ((zz - xx) * s2) + (xz * c2);
        return i switch
        {
            6 => (nzz - ((nxx + yy) * 0.5f)) / (3f * k0),
            7 => nxz / k1,
            _ => (nxx - yy) * 0.5f / k2,
        };
    }

    public void Dispose()
    {
        _vk.DeviceWaitIdle(_device);
        DestroyTargets();
        DestroyFixed();
    }

    /// <summary>The same light's view with its near plane moved <paramref name="reach"/> toward the light: depth 0 to 1 covers the longer way.</summary>
    internal static Matrix4x4 TowardLight(Matrix4x4 view, float reach)
    {
        var extra = reach * new Vector3(view.M13, view.M23, view.M33).Length();
        var scale = 1f / (1f + extra);
        view.M13 *= scale;
        view.M23 *= scale;
        view.M33 *= scale;
        view.M43 = (view.M43 + extra) * scale;
        return view;
    }
}

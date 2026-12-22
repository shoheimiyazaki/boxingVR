using System.Numerics;
using Aigis.Render.Cinematic;
using Aigis.Render.Voxels;

namespace Aigis.Render;

/// <summary>The cinematic path in the headless renderer; <c>WindowedRenderer.Cinematic.cs</c> is its twin.</summary>
public sealed unsafe partial class HeadlessRenderer
{
    private CinematicPipeline? _cinematic;

    /// <summary>Readies the cinematic path for this frame, or returns <see langword="null"/> when the frame does not take it: no
    /// environment, no post-process (it draws into that pass) or an orthographic camera (it needs an eye).</summary>
    private CinematicPipeline? PrepareCinematic(
        SceneEnvironment? environment, IReadOnlyList<PrimitiveInstance> instances, IReadOnlyList<VoxelVolumeDraw> voxels,
        Matrix4x4 viewProjection, Vector3? eye, PostProcessSettings? postProcess)
    {
        if (environment is null || postProcess is null || eye is not { } from)
        {
            return null;
        }

        _cinematic ??= new CinematicPipeline(_vk, _physicalDevice, _device, _queue, _commandPool);
        _cinematic.Prepare(environment, instances, voxels, viewProjection, from, _width, _height, _surfaceTextures!, _voxels, PreparePostProcess().SceneRenderPass);
        return _cinematic;
    }

    private void DisposeCinematicResources() => _cinematic?.Dispose();
}

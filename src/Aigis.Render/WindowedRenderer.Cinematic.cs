using System.Numerics;
using Aigis.Render.Cinematic;
using Aigis.Render.Voxels;
using Silk.NET.Vulkan;

namespace Aigis.Render;

/// <summary>The cinematic path in the windowed renderer; <c>HeadlessRenderer.Cinematic.cs</c> is its twin. One view a frame: of
/// several views the first is cinematic, the panes over it draw on the ordinary path.</summary>
public sealed unsafe partial class WindowedRenderer
{
    private CinematicPipeline? _cinematic;

    private CinematicPipeline? PrepareCinematic(
        SceneEnvironment? environment, IReadOnlyList<PrimitiveInstance> instances, IReadOnlyList<VoxelVolumeDraw> voxels,
        Matrix4x4 viewProjection, Vector3? eye, Extent2D scene, RenderPass scenePass)
    {
        if (environment is null || eye is not { } from)
        {
            return null;
        }

        _cinematic ??= new CinematicPipeline(_vk, _physicalDevice, _device, _queue, _commandPool);
        _cinematic.Prepare(environment, instances, voxels, viewProjection, from, scene.Width, scene.Height, _surfaceTextures!, _voxels, scenePass);
        return _cinematic;
    }

    private void DisposeCinematicResources() => _cinematic?.Dispose();
}

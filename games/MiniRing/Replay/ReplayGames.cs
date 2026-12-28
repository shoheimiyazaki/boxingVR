using System.Numerics;
using Aigis.Physics;
using Aigis.Player;
using Aigis.Render;
using Aigis.Render.Voxels;

namespace MiniRing.Replay;

/// <summary>Aigis の <see cref="GameHost"/> 用: 普段どおり遊びながら、すべてのステップを自動で記録する。</summary>
public sealed class RecordingGame : IGame<BoxingInput>
{
    private readonly BoxingGame _game;
    private readonly ReplayRecorder _recorder;

    public RecordingGame(BoxingGame game, ReplayRecorder recorder)
    {
        _game = game;
        _recorder = recorder;
    }

    public PhysicsWorld World => _game.World;
    public string StatusLine => _game.StatusLine;
    public bool IsOver => _game.IsOver;

    public void Step(BoxingInput input, float dt) => _recorder.Step(_game, input, dt);

    public (IReadOnlyList<PrimitiveInstance> Instances, IReadOnlyList<DebugLine> Lines) BuildRenderables() => _game.BuildRenderables();

    public IReadOnlyList<VoxelVolumeDraw> BuildVoxelVolumes() => _game.BuildVoxelVolumes();

    public IReadOnlyList<ParticleInstance> BuildParticles() => _game.BuildParticles();

    public SceneLighting BuildLighting() => _game.BuildLighting();

    public ShadowMapConfig? BuildShadow() => _game.BuildShadow();

    public PostProcessSettings? BuildPostProcess() => _game.BuildPostProcess();

    public IReadOnlyList<ScreenTextDraw> BuildOverlayText(Matrix4x4 viewProjection, Vector2 screenSizePixels)
        => _game.BuildOverlayText(viewProjection, screenSizePixels);

    public IReadOnlyList<UiShapeDraw> BuildOverlayShapes(Matrix4x4 viewProjection, Vector2 screenSizePixels)
        => _game.BuildOverlayShapes(viewProjection, screenSizePixels);

    public void Dispose() => _recorder.Dispose();
}

using System.Numerics;
using Aigis.Physics;
using Aigis.Player;
using Aigis.Render;
using Aigis.Render.Voxels;

namespace MiniRing.Studio;

/// <summary>
/// 試合と同じ <see cref="BoxingGame"/> を「構えて立つ」だけで進める入れ物（<see cref="BoxingGame.StepStage"/>）。体・物理・材料は試合と同じコードを通る（CLAUDE.md §1.5）。
/// 入力は読まない（構えて立つ <see cref="FighterCommand"/> は StepStage が出す）。S4 でダミーなどの入力元に置き換える。
/// </summary>
internal sealed class StageSource(BoxingGame game) : IGame<BoxingInput>
{
    public BoxingGame Game { get; } = game;

    public PhysicsWorld World => Game.World;

    public string StatusLine => "Studio stand";

    public bool IsOver => false;

    public void Step(BoxingInput input, float dt) => Game.StepStage(dt, StagePose.Center);

    public (IReadOnlyList<PrimitiveInstance> Instances, IReadOnlyList<DebugLine> Lines) BuildRenderables() => Game.BuildRenderables();

    public IReadOnlyList<VoxelVolumeDraw> BuildVoxelVolumes() => Game.BuildVoxelVolumes();

    public IReadOnlyList<ParticleInstance> BuildParticles() => Game.BuildParticles();

    public SceneLighting BuildLighting() => Game.BuildLighting();

    public ShadowMapConfig? BuildShadow() => Game.BuildShadow();

    public PostProcessSettings? BuildPostProcess() => Game.BuildPostProcess();

    public IReadOnlyList<ScreenTextDraw> BuildOverlayText(Matrix4x4 viewProjection, Vector2 screenSizePixels) => [];

    public IReadOnlyList<UiShapeDraw> BuildOverlayShapes(Matrix4x4 viewProjection, Vector2 screenSizePixels) => [];

    public void Dispose() => Game.Dispose();
}

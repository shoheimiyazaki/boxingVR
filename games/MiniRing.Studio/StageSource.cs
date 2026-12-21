using MiniRing.Diagnostics;
using System.Numerics;
using Aigis.Physics;
using Aigis.Player;
using Aigis.Render;
using Aigis.Render.Voxels;
using MiniRing.Characters;
using MiniRing.Training;

namespace MiniRing.Studio;

/// <summary>
/// 試合と同じ <see cref="BoxingGame"/> を「構えて立つ」だけで進める入れ物（<see cref="BoxingGame.StepStage"/>）。体・物理・材料は試合と同じコードを通る（CLAUDE.md §1.5）。
/// 入力は読まない（構えて立つ <see cref="FighterCommand"/> は StepStage が出す）。S4 でダミーなどの入力元に置き換える。
/// </summary>
internal sealed class StageSource(BoxingGame game, string conditionName = "追加なし", Func<bool>? massPanel = null, Func<int>? massPage = null,
    string fighterName = "", FighterCategory category = FighterCategory.Boxer, Func<bool>? detail = null,
    CtSection? ct = null, Func<(bool Visible, CtAxis Axis, int Index)>? ctState = null,
    Func<bool>? forceVisible = null, float? ghostOpacity = null, bool live = false, StudioBagPlayback? playback = null, float? sceneSeconds = null, bool sceneTrainee = false, float sceneDt = 1f / 240f, Func<bool>? advance = null) : IGame<BoxingInput>
{
    private BalanceLedger? _ledger;
    private BalanceFrame? _force;
    private float _time;
    private long _advancedSteps;

    /// <summary>実際に世界を進めた回数（一時停止中の空回りは数えない）。</summary>
    public long AdvancedSteps => Interlocked.Read(ref _advancedSteps);
    private float _sceneTime;
    private float _sceneAccumulator;
    private int _sceneSteps;
    private int _sceneFinished;
    private readonly Queue<(float Time, Vector3 Left, Vector3 Right)> _trail = new();
    private readonly BagMeter _bagMeter = new();
    private readonly List<(float Time, Vector3 Point, string Text)> _impacts = [];
    private int _bagPunchCount;
    internal IReadOnlyList<(float Time, Vector3 Point, string Text)> Impacts => _impacts;
    public bool SceneFinished => Volatile.Read(ref _sceneFinished) != 0;
    public BoxingGame Game { get; } = game;

    /// <summary>live の場面で、世界を 1 歩進めるたびに呼ぶ（その歩の当たり・接触の記録を読む）。</summary>
    public Action<BoxingGame>? AfterStep { get; set; }

    public PhysicsWorld World => Game.World;

    public string StatusLine => "Studio stand";

    public bool IsOver => false;

    public void Step(BoxingInput input, float dt)
    {
        if (advance is not null && !advance()) { return; } // 一時停止中（コマ送りの予算がある間だけ進む）
        Interlocked.Increment(ref _advancedSteps);
        if (forceVisible?.Invoke() == true)
        {
            _ledger ??= new BalanceLedger(Game, g => playback is null && !sceneTrainee ? g.Player : g.Cpu);
        }
        else if (_ledger is not null)
        {
            _ledger.Dispose();
            _ledger = null;
            _force = null;
        }
        if (playback is not null) { playback.Step(); }
        else if (sceneSeconds is { } limit)
        {
            _sceneAccumulator += dt;
            var spar = sceneDt == 1f / 60f;
            var stepLimit = (int)MathF.Ceiling(limit / sceneDt);
            while (_sceneAccumulator >= sceneDt && (spar ? _sceneSteps < stepLimit : _sceneTime < limit))
            {
                Game.Step(default, sceneDt);
                _sceneTime += sceneDt;
                _sceneSteps++;
                _sceneAccumulator -= sceneDt;
            }
            if (spar ? _sceneSteps >= stepLimit : _sceneTime >= limit) { Volatile.Write(ref _sceneFinished, 1); }
        }
        else if (live) { Game.Step(default, dt); AfterStep?.Invoke(Game); }
        else { Game.StepStage(dt, StagePose.Center); }
        _time += dt;
        if (dt > 0f)
        {
            var subject = playback is null && !sceneTrainee ? Game.Player : Game.Cpu;
            if (playback is null && Game.Bag is not null) { _bagMeter.Observe(Game, subject, null, _time); }
            var punches = playback?.Punches ?? _bagMeter.Punches;
            while (_bagPunchCount < punches.Count)
            {
                var punch = punches[_bagPunchCount++];
                _impacts.Add((_time, punch.Point, $"袋  J {punch.Impulse:0.0} N·s  {punch.Speed:0.0} m/s  {punch.ImpactMass:0.0} kg"));
            }
            foreach (var hit in Game.RecentHits)
            {
                _impacts.Add((_time, hit.Point, $"{hit.Zone}  J {hit.Momentum:0.0} N·s  {hit.Speed:0.0} m/s  {hit.ImpactMass:0.0} kg"));
            }
            _impacts.RemoveAll(impact => _time - impact.Time > 3f);
            _trail.Enqueue((_time, subject.GloveCenter(Hand.Left), subject.GloveCenter(Hand.Right)));
            while (_trail.Count > 1 && _time - _trail.Peek().Time > 0.5f + 1e-5f) { _trail.Dequeue(); }
        }
        if (_ledger is not null) { _force = _ledger.Record(_time, dt); }
    }

    internal IReadOnlyList<DebugLine> TrailLines()
    {
        var points = _trail.ToArray();
        var lines = new List<DebugLine>();
        for (var i = 1; i < points.Length; i++)
        {
            var alpha = Math.Clamp(1f - (_time - points[i].Time) / 0.5f, 0f, 1f);
            var color = new Vector4(1f, 0.8f, 0.2f, alpha);
            lines.Add(new DebugLine(Game.Display.Point(points[i - 1].Left), Game.Display.Point(points[i].Left), color));
            lines.Add(new DebugLine(Game.Display.Point(points[i - 1].Right), Game.Display.Point(points[i].Right), color));
        }
        return lines;
    }

    public (IReadOnlyList<PrimitiveInstance> Instances, IReadOnlyList<DebugLine> Lines) BuildRenderables()
    {
        var (instances, lines) = Game.BuildRenderables();
        return (instances, lines.Concat(TrailLines()).ToArray());
    }

    /// <summary>
    /// ゴースト（<c>ghostOpacity</c> が指定されたとき）は、体の層だけを半透明で返す（部屋・床・相手は本物の世界が描くので重ねない）。
    /// 同じ <see cref="Fighter.Voxels"/> の層を同じ <c>Draw</c> で描くので、見た目は本物の体と同じ作り（<c>BoxingRenderer.FillVoxels</c> の自分の体の分と同じ）。
    /// </summary>
    public IReadOnlyList<VoxelVolumeDraw> BuildVoxelVolumes()
    {
        if (ghostOpacity is not { } opacity) { return Game.BuildVoxelVolumes(); }
        var fighter = playback is null && !sceneTrainee ? Game.Player : Game.Cpu;
        if (fighter.Voxels is not { } body) { return []; }
        var draws = body.Layers.Select(part => part.Draw(fighter.Cyanosis, null, fighter.Pallor, fighter.Lividity) with { Opacity = opacity }).ToList();
        DisplaySpace.Standard.Voxels(draws); // 物理の空間 → 表示の空間（BoxingRenderer.FillVoxels の最後と同じ。これが無いと人形の大きさで描かれない）
        return draws;
    }

    public IReadOnlyList<ParticleInstance> BuildParticles() => Game.BuildParticles();

    /// <summary>照明の明るさの倍率（1 = 会場のまま）。構えを作る場面は、白い床が白飛びして形が見えないので下げる。</summary>
    public float LightScale { get; set; } = 1f;

    public SceneLighting BuildLighting()
    {
        var lighting = Game.BuildLighting();
        return LightScale == 1f ? lighting : lighting with
        {
            Sun = lighting.Sun with { Intensity = lighting.Sun.Intensity * LightScale },
            Ambient = lighting.Ambient with { Intensity = lighting.Ambient.Intensity * LightScale },
        };
    }

    public ShadowMapConfig? BuildShadow() => Game.BuildShadow();

    public PostProcessSettings? BuildPostProcess() => Game.BuildPostProcess();

    private bool showDetail => detail?.Invoke() == true || massPanel?.Invoke() == true;

    public IReadOnlyList<ScreenTextDraw> BuildOverlayText(Matrix4x4 viewProjection, Vector2 screenSizePixels)
    {
        var list = new List<ScreenTextDraw>();
        foreach (var impact in _impacts)
        {
            if (Camera.TryWorldToScreen(viewProjection, Game.Display.Point(impact.Point), screenSizePixels, out var pixel))
            {
                list.Add(new ScreenTextDraw(impact.Text, pixel, 16f, new Vector4(1f, 0.9f, 0.4f, 1f)));
            }
        }
        if (ct is not null && ctState?.Invoke() is { Visible: true } state)
        {
            list.AddRange(CtView.Text(ct, state.Axis, state.Index, screenSizePixels));
        }
        var fighter = playback is null && !sceneTrainee ? Game.Player : Game.Cpu;
        var x = screenSizePixels.X - 345f;
        var white = new Vector4(0.94f, 0.96f, 1f, 1f);
        var red = new Vector4(1f, 0.35f, 0.3f, 1f);
        if (_force is { } force)
        {
            var jointColor = new Vector4(0.3f, 0.75f, 1f, 1f);
            var ghostColor = new Vector4(1f, 0.45f, 0.9f, 1f);
            list.Add(new ScreenTextDraw($"脚の関節 → 上体 {force.LegsToTrunk.Y:0} N ({force.LegsToTrunk.Y / force.Weight:0.00} W)", new Vector2(20f, 250f), 17f, jointColor));
            list.Add(new ScreenTextDraw($"直接支持 GhostForce {force.GhostForce.Y:0} N ({force.GhostForce.Y / force.Weight:0.00} W)", new Vector2(20f, 273f), 17f, ghostColor));
            list.Add(new ScreenTextDraw($"体重 {force.Weight:0} N   帳簿残差 {force.ResidualForce.Length():0.0} N", new Vector2(20f, 296f), 17f, white));
        }
        void Line(string text, float y, Vector4 color) => list.Add(new ScreenTextDraw(text, new Vector2(x + 12f, y), 16f, color));
        if (massPanel?.Invoke() == true)
        {
            var parts = fighter.AllParts;
            var labels = fighter.PartLabels();
            var rows = Math.Max(1, (int)((screenSizePixels.Y - 95f) / 23f));
            var pageSize = rows * 2;
            var pages = Math.Max(1, (parts.Count + pageSize - 1) / pageSize);
            var page = (massPage?.Invoke() ?? 0) % pages;
            Line($"部位の質量 {page + 1}/{pages}（N: 次 / M: 循環）", 35f, white);
            for (var i = 0; i < Math.Min(pageSize, parts.Count - page * pageSize); i++)
            {
                var id = parts[page * pageSize + i];
                var label = labels.GetValueOrDefault(id, "部位");
                list.Add(new ScreenTextDraw($"{label} #{id} {fighter.PartMass(id):0.00} kg", new Vector2(x + 12f + (i / rows * 165f), 65f + (i % rows * 23f)), 14f, white));
            }
            return list;
        }
        if (!showDetail)
        {
            list.AddRange(FighterCard.Build(CardOf(), screenSizePixels).Texts);
            return list;
        }
        Line($"体の測定   体質: {conditionName}（C で変更）", 35f, white);
        Line($"身長 {BodySizing.PhysicalHeightMeters(fighter.Tuning.Build):0.00} m   体重 {fighter.TotalMass:0.0} kg", 61f, white);
        Line($"腕 {fighter.ArmReach:0.00} m   脚 {fighter.LegLength:0.00} m   筋断面 {fighter.Tuning.Build.SectionRatio:0.00} 倍", 84f, white);
        Line("酸素の鎖", 116f, white);
        var limits = Enum.GetValues<MuscleRegion>().Select(fighter.LimitOf).ToArray();
        Line($"肺  働き {fighter.LungFunction:0.00}   上限 {fighter.LungCapacity:0.0} W", 143f, limits.Contains(OxygenLimit.Lungs) ? red : white);
        Line($"↓  血  残り {fighter.BloodOxygen:P0} / {fighter.BloodOxygenCapacity:0.0} J", 171f, white);
        Line($"↓  心臓  働き {fighter.HeartFunction:0.00}   上限 {fighter.HeartCapacity:0.0} W", 199f, limits.Contains(OxygenLimit.Heart) ? red : white);
        Line("↓  血管 → 部位の筋肉", 227f, limits.Contains(OxygenLimit.Vessels) ? red : white);
        var y = 255f;
        foreach (var region in Enum.GetValues<MuscleRegion>())
        {
            Line($"{RegionName(region)}  {fighter.OxygenOf(region):P0}  {fighter.DeliveryOf(region):0.0}/{fighter.VesselCapacityOf(region):0.0} W", y,
                fighter.LimitOf(region) == OxygenLimit.None ? white : red);
            y += 23f;
        }
        Line($"心拍 {fighter.HeartRate:0} 拍/分（見た目の換算）", y + 8f, white);
        Line($"青白さ {fighter.Pallor:0.00}  青紫 {fighter.Cyanosis:0.00}  息 {fighter.Winded:0.00}", y + 31f, white);

        return list;
    }

    private static string RegionName(MuscleRegion region) => region switch
    {
        MuscleRegion.LeftArm => "左腕", MuscleRegion.RightArm => "右腕", MuscleRegion.LeftLeg => "左脚", MuscleRegion.RightLeg => "右脚", _ => "胴",
    };

    private CardModel CardOf()
    {
        var f = playback is null && !sceneTrainee ? Game.Player : Game.Cpu;
        return new CardModel(fighterName, FighterCategories.Label(category), f.TotalMass,
            (int)MathF.Round(BodySizing.PhysicalHeightMeters(f.Tuning.Build) * 100f), BaseStats.Of(f), conditionName);
    }

    public IReadOnlyList<UiShapeDraw> BuildOverlayShapes(Matrix4x4 viewProjection, Vector2 screenSizePixels)
    {
        var ctShapes = ct is not null && ctState?.Invoke() is { Visible: true } state
            ? CtView.Shapes(ct, state.Axis, state.Index, screenSizePixels) : [];
        if (!showDetail) { return FighterCard.Build(CardOf(), screenSizePixels).Shapes.Concat(ctShapes).ToArray(); }
        if (massPanel?.Invoke() == true)
        {
            return ctShapes.Append(new UiShapeDraw(new Vector2(screenSizePixels.X - 172.5f, screenSizePixels.Y * 0.5f), new Vector2(345f, screenSizePixels.Y), new Vector4(0.02f, 0.04f, 0.08f, 0.85f))).ToArray();
        }
        var shapes = new List<UiShapeDraw>
        {
            new(new Vector2(screenSizePixels.X - 172.5f, 272f), new Vector2(345f, 500f), new Vector4(0.02f, 0.04f, 0.08f, 0.85f)),
        };
        foreach (var y in new[] { 151f, 179f, 207f, 235f, 263f, 286f, 309f, 332f, 355f })
        {
            shapes.Add(new UiShapeDraw(new Vector2(screenSizePixels.X - 172.5f, y), new Vector2(325f, 21f), new Vector4(0.12f, 0.19f, 0.27f, 0.8f)));
        }
        shapes.AddRange(ctShapes);
        return shapes;
    }



    public void Dispose()
    {
        _ledger?.Dispose();
        Game.Dispose();
    }
}

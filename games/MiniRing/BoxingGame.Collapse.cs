using System.Numerics;
using Aigis.Render;
using MiniRing.Venues;
using MiniRing.Voxels;
using MiniRing.Weapons;

namespace MiniRing;

/// <summary>
/// 会場の崩れ（<see cref="VenueCollapse"/>、docs/plans/STAGES_PLAN.md §11 解体現場）: 支えに付いた重い物が、種から引いた順と時刻に、前触れの後で支えを離れる。
/// <para>
/// 物は鉄球・壁と同じ備え付けのボクセルの物（<see cref="Weapon.CreateFixture"/>）で、動く支えの点（キネマティック）へ溶接で付いている。前触れの間、支えの点が
/// ゆっくり下がり・傾き（<see cref="VenueLoad.PoseAt"/>）、終わりに溶接を外す。その後は重力と当たりだけ: 吊られた物は落ち、足元の角で傾いた壁は倒れる。
/// 体への効き方は武器と同じ 1 つの当たり（<c>ResolveWeapons</c>）で、落ちる速さ・質量・材質の強さから出る。
/// </para>
/// </summary>
public sealed partial class BoxingGame
{
    private sealed class LoadRuntime(VenueLoad load, Weapon body, int anchor, int weld)
    {
        public VenueLoad Load { get; } = load;
        public Weapon Body { get; } = body;
        public int Anchor { get; } = anchor;
        public int Weld { get; } = weld;
        public LoadPhase Phase { get; set; }

        /// <summary>前触れの進み [s] と長さ [s]。</summary>
        public float Elapsed { get; set; }
        public float Warn { get; set; }

        /// <summary>前の歩の落ちる速さ（着いた瞬間の粉と音。見た目と音だけ）と、次に鳴らせるまでの時間。</summary>
        public float Falling { get; set; }
        public float Quiet { get; set; }
    }

    /// <summary>着いたと見る、1 歩で失った落ちる速さ [m/s]（粉と音だけ。試合には響かない）。</summary>
    private const float ThudSpeed = 1f;

    /// <summary>落ちて止まった物を足の下の面と読む速さの上限 [m/s] と、面の傾きの上限（cos、約 11°）。動いている・傾いた物の上には立てると読まない。</summary>
    private const float RestSpeed = 0.2f;

    private const float RestUpright = 0.98f;

    private readonly List<LoadRuntime> _loads = [];
    private IReadOnlyList<CollapseCue> _collapsePlan = [];
    private int _nextCue;
    private float _collapseClock;

    /// <summary>崩れる物の今の様子（描画・試験・ボットの読み）。会場に無ければ空。</summary>
    public IReadOnlyList<LoadView> Loads => _loads.ConvertAll(ViewOf);

    /// <summary>このラウンドの崩れの筋書き（試験・観戦用）。</summary>
    public IReadOnlyList<CollapseCue> CollapsePlan => _collapsePlan;

    /// <summary>物の前触れが始まった（1 つに 1 回）。</summary>
    public event Action<LoadView>? LoadWarned;

    /// <summary>この歩で会場の備え付け（鉄球・壁・崩れた物）が選手に当たった記録（試験・観戦用。試合には響かない）。</summary>
    public List<SiteHitEvent> SiteHits { get; } = [];

    private void BuildCollapse(VenueCollapse? collapse, Vector3 surface)
    {
        _loads.Clear();
        _siteBlows.Clear();
        _siteStruck.Clear();
        _dust.Clear();
        _nextCue = 0;
        _collapseClock = 0f;
        _collapsePlan = collapse?.Plan(_seed + _round) ?? [];
        foreach (var load in collapse?.Loads ?? [])
        {
            var grid = SiteShapes.Wall(load.HalfVector, load.Cell, load.MaterialIndex);
            var body = Weapon.CreateFixture(_world, WeaponKind.Wall, grid, surface + load.CenterVector, load.Orientation);
            Track(body);
            var anchor = _world.AddKinematicSphere(surface + load.PoseAt(0f).Hinge, 0.05f);
            _world.SetCollisionEnabled(anchor, false);
            _loads.Add(new LoadRuntime(load, body, anchor, _world.AddWeld(anchor, body.Body.BodyId, WallFootingFrequency, 1f)));
        }
    }

    /// <summary>歩の前: 筋書きの時計を進め、前触れの間の支えを動かし、終わった支えを離す。始め・休みの間は止まる（<see cref="MachinesRunning"/>）。</summary>
    private void AdvanceCollapse(float dt)
    {
        if (_loads.Count == 0)
        {
            return;
        }

        if (!MachinesRunning)
        {
            foreach (var load in _loads)
            {
                if (load.Phase == LoadPhase.Warned)
                {
                    _world.SetKinematicVelocity(load.Anchor, Vector3.Zero, Vector3.Zero); // 休みの間も世界は進む: 止めないと支えが動き続け、再開の 1 歩で跳ね戻る
                }
            }

            return;
        }

        _collapseClock += dt;
        while (_nextCue < _collapsePlan.Count && _collapsePlan[_nextCue].At <= _collapseClock)
        {
            var cue = _collapsePlan[_nextCue++];
            var load = _loads[cue.Load];
            (load.Phase, load.Warn, load.Elapsed) = (LoadPhase.Warned, cue.Warn, 0f);
            LoadWarned?.Invoke(ViewOf(load));
        }

        foreach (var load in _loads)
        {
            if (load.Phase != LoadPhase.Warned)
            {
                continue;
            }

            if (load.Elapsed >= load.Warn)
            {
                load.Phase = LoadPhase.Released;
                _world.SetKinematicVelocity(load.Anchor, Vector3.Zero, Vector3.Zero);
                _world.RemoveConstraint(load.Weld, forget: true);
                continue;
            }

            // 支えの点を、次の歩の終わりの姿勢へ届く速さで動かす（姿勢を書き込むと、溶接された物へ速さが伝わらない）。
            load.Elapsed += dt;
            var (hinge, orientation) = load.Load.PoseAt(MathF.Min(1f, load.Elapsed / load.Warn));
            var state = _world.GetState(load.Anchor);
            var turn = orientation * Quaternion.Conjugate(load.Load.Orientation) * Quaternion.Conjugate(state.Orientation);
            turn = turn.W < 0f ? -turn : turn;
            var spin = 2f * new Vector3(turn.X, turn.Y, turn.Z) / dt; // 小さい回転の角速度（1 歩に 0.1° ほど）
            _world.SetKinematicVelocity(load.Anchor, (_ring.SurfaceCenter + hinge - state.Position) / dt, spin);
        }
    }

    private LoadView ViewOf(LoadRuntime l)
    {
        var state = _world.GetState(l.Body.Body.BodyId);
        var (center, orientation) = (state.Position, state.Orientation);
        if (l.Phase == LoadPhase.Warned)
        {
            // 前触れの間は、離れるときの姿勢（傾いていく先は見れば分かる）から先を読む。
            var (hinge, turned) = l.Load.PoseAt(1f);
            (center, orientation) = (_ring.SurfaceCenter + hinge - Vector3.Transform(l.Load.HingeVector, turned), turned);
        }

        return new LoadView(l.Load, l.Phase, state.Position, state.Orientation, center, orientation, state.LinearVelocity, state.AngularVelocity, l.Load.HalfVector,
            _world.GetMass(l.Body.Body.BodyId), l.Phase != LoadPhase.Held && Supported(center, orientation, l.Load.HalfVector));
    }

    /// <summary>物のいちばん低い角が床に載っているか（載っていれば、離れたとき落ちずに倒れる）。</summary>
    private bool Supported(Vector3 center, Quaternion orientation, Vector3 half)
    {
        var low = LoadView.LowestPoint(center, orientation, half);
        return low.Y - Terrain.Below(low + new Vector3(0f, 0.1f, 0f), 0f).Y < 0.05f;
    }

    /// <summary>落ちて止まった物の、足の下の面としての箱（<see cref="Terrain.ISurfaceSource"/>）。いちばん鉛直に近い軸を上に取り直す（倒れた壁は厚さの向きが上）。動いている・傾いた物は面にしない。</summary>
    private bool RestingSurface(LoadRuntime load, out (Vector3 Center, Vector3 Half, Quaternion Inverse, float Y, SurfaceMaterial Material) box)
    {
        box = default;
        if (load.Phase != LoadPhase.Released || load.Body.Body.Grid.FilledCount == 0)
        {
            return false;
        }

        var state = _world.GetState(load.Body.Body.BodyId);
        if (state.LinearVelocity.Length() > RestSpeed)
        {
            return false;
        }

        var (local, half) = load.Body.Body.ColliderBox;
        var up = Vector3.Transform(Vector3.UnitY, Quaternion.Conjugate(state.Orientation)); // 鉛直を物の座標で
        var (x, y, z) = (MathF.Abs(up.X), MathF.Abs(up.Y), MathF.Abs(up.Z));
        var (turn, size) = y >= x && y >= z ? (Quaternion.Identity, half)
            : z >= x ? (Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI / 2f), new Vector3(half.X, half.Z, half.Y))
            : (Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2f), new Vector3(half.Y, half.X, half.Z));
        if (MathF.Max(x, MathF.Max(y, z)) < RestUpright)
        {
            return false;
        }

        var center = state.Position + Vector3.Transform(local, state.Orientation);
        box = (center, size, Quaternion.Conjugate(state.Orientation * turn), center.Y + size.Y, SurfaceMaterials.Concrete);
        return true;
    }

    private sealed class SiteBlow(Fighter victim, int id, string name, float mass, SurfaceMaterial material)
    {
        public Fighter Victim { get; } = victim;
        public int Id { get; } = id;
        public string Name { get; } = name;
        public float Mass { get; } = mass;
        public SurfaceMaterial Material { get; } = material;
        public Vector3 Point { get; set; }
        public Vector3 Push { get; set; }
        public float Impulse { get; set; }
        public float Energy { get; set; }
        public float Speed { get; set; }
        public int Quiet { get; set; }
    }

    private readonly Dictionary<int, SiteBlow> _siteBlows = [];
    private readonly List<int> _siteFinished = [];
    private readonly Dictionary<Fighter, int> _siteStruck = [];
    private int _siteStep;

    /// <summary>1 回の衝撃の終わりと見る、仕事の無い歩の数（手に持つ物の当たりの刻みの 2 回分より長い: 1 回の衝突が 2 つに割れない）。</summary>
    private const int SiteBlowGap = 6;

    /// <summary>仕掛けに打たれてから <paramref name="steps"/> 歩以内か（試験・観戦用）。</summary>
    public bool StruckBySite(Fighter fighter, int steps) => _siteStruck.TryGetValue(fighter, out var at) && _siteStep - at <= steps;

    /// <summary>
    /// 会場の備え付け（鉄球・壁・崩れた物・その破片）が体に当たった 1 歩の仕事を、部位ごとの 1 回の衝撃に足す（<see cref="ResolveSiteBlows"/>）。仕事 = 当たりで失われる相対運動の
    /// エネルギー（止まった接触は面の向きの力積 × 前後の速さの平均: 近づく速さ v で当たり、跳ね返り e で離れるので v (1 − e) / 2。切り抜けた接触は削るのに使った分）で、物が当たりの向きへ実際に動いている速さの分まで: 止まった瓦礫に足を押し付けても衝撃は溜まらない。
    /// </summary>
    private void NoteSiteHit(Weapon weapon, Fighter victim, VoxelPart part, Aigis.Physics.Voxels.VoxelContactResult hit)
    {
        if (!Weapon.IsFixture(weapon.Kind) || part.FragmentOf is not null)
        {
            return;
        }

        var impulse = MathF.Abs(Vector3.Dot(hit.ImpulseOnB, hit.Normal));
        var pace = Vector3.Dot(PreStepVelocityAt(weapon.Body.BodyId, hit.Point), -hit.Normal); // 物の側が、面へ向かって動いている速さ
        var lost = hit.Stopped ? impulse * hit.ApproachSpeed * 0.5f * (1f - Aigis.Physics.Voxels.VoxelContact.Restitution) : hit.EnergySpent;
        var energy = lost * Math.Clamp(pace / MathF.Max(hit.ApproachSpeed, 1e-3f), 0f, 1f);
        if (energy < SiteBlowMinimum)
        {
            return;
        }

        var id = part.Body.BodyId;
        if (!_siteBlows.TryGetValue(id, out var blow))
        {
            var load = _loads.Find(l => l.Body == weapon)?.Load;
            var name = load?.Name ?? _swings.Find(s => s.Ball == weapon)?.Swing.Name ?? (weapon.IsPiece ? "rubble" : "wall");
            var material = weapon.Kind == WeaponKind.WreckingBall || load?.Material == "steel" ? SurfaceMaterials.Steel : SurfaceMaterials.Concrete;
            _siteBlows[id] = blow = new SiteBlow(victim, id, name, _world.GetMass(weapon.Body.BodyId), material);
        }

        (blow.Point, blow.Quiet) = (hit.Point, 0);
        blow.Push += hit.Direction * energy;
        blow.Impulse += impulse;
        blow.Energy += energy;
        blow.Speed = MathF.Max(blow.Speed, hit.ApproachSpeed);
        _siteStruck[victim] = _siteStep;
    }

    /// <summary>1 歩の仕事がこれ [J] より小さい触れ合い（載っている瓦礫の重さなど）は衝撃に足さない。</summary>
    private const float SiteBlowMinimum = 0.5f;

    /// <summary>
    /// 武器の当たりの後: 終わった衝撃を、床・電車の衝撃と同じ道（<c>Land</c>: 止めたエネルギーで潰し、臓器を打つ）で体へ効かせる。握る人のいない重い物の衝撃は、
    /// ボクセルの接触だけでは表の応力の分しか壊さず、200 kg の梁が肩に落ちても打撲も骨折も無かった。頭のねじりは接触の力積がもう回している（<c>ContactBlow</c>）ので足さない。
    /// </summary>
    private void ResolveSiteBlows()
    {
        _siteStep++;
        if (_siteBlows.Count == 0)
        {
            return;
        }

        if (RoundOver || Resting || Holding)
        {
            _siteBlows.Clear(); // 決着の後と休みの間は、床の衝撃（DetectCanvasImpacts）と同じに数えない
            return;
        }

        _siteFinished.Clear();
        foreach (var (id, blow) in _siteBlows)
        {
            if (++blow.Quiet > SiteBlowGap)
            {
                _siteFinished.Add(id);
            }
        }

        foreach (var id in _siteFinished)
        {
            var blow = _siteBlows[id];
            _siteBlows.Remove(id);
            SiteHits.Add(new SiteHitEvent(blow.Victim, blow.Victim.KindOf(id), blow.Name, blow.Point, blow.Speed, blow.Mass, blow.Impulse, blow.Energy));
            _ = Land(new CanvasEpisode(blow.Victim, id, blow.Point, 0f, 0f, false, blow.Energy, blow.Material), Vector3.Normalize(blow.Push));
        }
    }

    // ---- 見た目と音（試合には響かない: 揺らぎは見た目の乱数 _fx） ----

    private sealed record DustPuff(Vector3 Position, Vector3 Velocity, float Age, float Life, float Size, float Turn);

    private readonly List<DustPuff> _dust = [];

    /// <summary>粉の粒の上限。</summary>
    private const int MaxDust = 400;

    private static readonly Vector3 DustColor = new(0.62f, 0.56f, 0.5f);

    /// <summary>歩の後: 前触れの間は物の下からこぼれる小石と粉、着いた瞬間は床を這う粉と砕ける音。</summary>
    private void StepCollapseEffects(float dt)
    {
        for (var i = _dust.Count - 1; i >= 0; i--)
        {
            var p = _dust[i];
            if (p.Age + dt >= p.Life)
            {
                _dust.RemoveAt(i);
                continue;
            }

            _dust[i] = p with { Position = p.Position + (p.Velocity * dt), Velocity = p.Velocity * MathF.Exp(-1.6f * dt), Age = p.Age + dt };
        }

        foreach (var load in _loads)
        {
            if (load.Phase == LoadPhase.Held)
            {
                continue;
            }

            var state = _world.GetState(load.Body.Body.BodyId);
            var half = load.Load.HalfVector;
            Vector3 Under() => state.Position + Vector3.Transform(half * new Vector3(Jitter(), Jitter(), Jitter()), state.Orientation) - new Vector3(0f, 0.05f, 0f);
            if (load.Phase == LoadPhase.Warned)
            {
                var pour = 10f + (50f * load.Elapsed / MathF.Max(load.Warn, 0.1f)); // 離れる間際ほど多くこぼれる [個/s]
                if (_fx.NextSingle() < pour * dt)
                {
                    _debris.Spawn(Under(), new Vector3(Jitter(), -0.5f, Jitter()) * 0.3f, state.Orientation, new Vector3(0.012f + (0.03f * _fx.NextSingle())),
                        new Vector3(Jitter(), Jitter(), Jitter()) * 12f, new Vector4(DustColor, 1f), life: 3f, tag: BoxerAnatomy.Concrete);
                }

                if (_fx.NextSingle() < pour * dt)
                {
                    Puff(Under(), new Vector3(0.15f * Jitter(), -1.6f, 0.15f * Jitter()), 1.6f, 0.16f);
                }
            }

            // 着いた: 落ちる速さが 1 歩で大きく減った。
            var falling = -state.LinearVelocity.Y;
            load.Quiet -= dt;
            if (load.Falling - falling > ThudSpeed && load.Quiet <= 0f)
            {
                load.Quiet = 0.3f;
                var weight = Math.Clamp(load.Falling / 6f, 0.2f, 1f);
                for (var i = 0; i < (int)(40f * weight); i++)
                {
                    var out2 = Vector3.Normalize(new Vector3(Jitter(), 0.15f, Jitter()) + new Vector3(1e-4f));
                    Puff(Under(), out2 * (0.6f + (2.4f * weight * _fx.NextSingle())), 1.2f + (1.6f * _fx.NextSingle()), 0.35f);
                }

                var grains = new ShatterGrain[(int)(50f * weight)];
                for (var i = 0; i < grains.Length; i++)
                {
                    grains[i] = new ShatterGrain(load.Load.MaterialIndex, 0.006f * i);
                }

                _recentShatters.Add(new ShatterEvent(state.Position, grains, false));
            }

            load.Falling = falling;
        }
    }

    private void Puff(Vector3 at, Vector3 velocity, float life, float size)
    {
        if (_dust.Count < MaxDust)
        {
            _dust.Add(new DustPuff(at, velocity, 0f, life, size * (0.7f + (0.6f * _fx.NextSingle())), _fx.NextSingle() * MathF.Tau));
        }
    }

    private void WriteCollapseDust(List<ParticleInstance> into)
    {
        foreach (var p in _dust)
        {
            var u = p.Age / p.Life;
            into.Add(new ParticleInstance(p.Position, p.Size * (1f + (2f * u)), new Vector4(DustColor, 0.3f * MathF.Min(1f, 8f * u) * (1f - u)), p.Turn));
        }
    }
}

/// <summary>崩れる物の段: 支えに付いている・前触れ（支えが下がり傾いている）・支えを離れた。</summary>
public enum LoadPhase
{
    Held,
    Warned,
    Released,
}

/// <summary>
/// 崩れる物 1 つの今の様子（描画・試験・ボットの読み）。<paramref name="StartCenter"/>・<paramref name="StartOrientation"/> は先読みの始めの姿勢（前触れの間は離れるときの姿勢、
/// 離れた後は今の姿勢）、<paramref name="Supported"/> はその姿勢でいちばん低い角が床に載っているか（載っていれば倒れる、いなければ落ちる）。
/// </summary>
public readonly record struct LoadView(VenueLoad Load, LoadPhase Phase, Vector3 Center, Quaternion Orientation, Vector3 StartCenter, Quaternion StartOrientation,
    Vector3 Velocity, Vector3 AngularVelocity, Vector3 Half, float Mass, bool Supported)
{
    /// <summary>箱のいちばん低い点。同じ高さの角（1 cm 以内）は真ん中を取る（水平な辺・面の真ん中）。</summary>
    public static Vector3 LowestPoint(Vector3 center, Quaternion orientation, Vector3 half)
    {
        Span<Vector3> corners = stackalloc Vector3[8];
        var low = float.PositiveInfinity;
        for (var i = 0; i < 8; i++)
        {
            corners[i] = center + Vector3.Transform(half * new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f), orientation);
            low = MathF.Min(low, corners[i].Y);
        }

        var (sum, count) = (Vector3.Zero, 0);
        foreach (var corner in corners)
        {
            if (corner.Y - low < 0.01f)
            {
                (sum, count) = (sum + corner, count + 1);
            }
        }

        return sum / count;
    }
}

/// <summary>会場の備え付け <paramref name="Name"/>（質量 <paramref name="Mass"/> [kg]）が、近づく速さ（最大）<paramref name="Speed"/> [m/s] で選手の部位に当たり、合わせて力積 <paramref name="Impulse"/> [N·s]・仕事 <paramref name="Energy"/> [J] を渡した 1 回の衝撃。</summary>
public readonly record struct SiteHitEvent(Fighter Victim, BodyPartKind Part, string Name, Vector3 Point, float Speed, float Mass, float Impulse, float Energy);

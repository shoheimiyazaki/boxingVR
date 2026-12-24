using System.Numerics;
using Aigis.Foundation.Voxels;
using Aigis.Physics;
using Aigis.Render;
using MiniRing.Gimmicks;
using MiniRing.Venues;
using MiniRing.Voxels;
using MiniRing.Weapons;

namespace MiniRing;

/// <summary>
/// 会場の仕掛け（ギミック、docs/plans/STAGE_GIMMICK_DESIGN.md）: 会場に置いた物（<see cref="Venue.Gimmicks"/>）を並びの順に組んで、決まった所で順に呼ぶだけ。何がどう動くかは
/// 力学の部品（<see cref="IGimmickKind"/>）のファイルにあり、ここは種類を知らない。ギミックが試合へ触れる口（<see cref="IGimmickHost"/>）の実装と、
/// 備え付けの物が体に当たった衝撃（武器と同じボクセルの当たりから数える）を持つ。
/// </summary>
public sealed partial class BoxingGame
{
    private readonly List<IGimmick> _gimmicks = [];
    private readonly List<CueScript> _cueScripts = [];
    private readonly Dictionary<Weapon, Fixture> _fixtures = [];
    private GimmickHost? _gimmickHost;

    /// <summary>備え付けの物の、体へ当たったときの名前と材質、足元で留まっているか。</summary>
    private readonly record struct Fixture(string Name, SurfaceMaterial Surface, bool Footed);

    /// <summary>会場に置いたギミック（組んだ順。会場に無ければ空）。</summary>
    public IReadOnlyList<IGimmick> Gimmicks => _gimmicks;

    /// <summary>このラウンドの筋書き（試験・観戦用）。</summary>
    public IReadOnlyList<CueScript> CueScripts => _cueScripts;

    /// <summary>ギミックの前触れが始まった（1 回の前触れに 1 度。どの種類も同じ口）。</summary>
    public event Action<GimmickCue>? GimmickWarned;

    /// <summary>この歩で会場の仕掛け（鉄球・壁・崩れた物・電車・プレス）が体に当たった・体を潰した記録（試験・観戦用。試合には響かない）。</summary>
    public List<SiteHitEvent> SiteHits { get; } = [];

    /// <summary>ギミックの今の様子と見た目（描画・灯り・カメラ用。置いた順）。</summary>
    public IEnumerable<(GimmickView View, GimmickLook Look)> GimmickViews => _gimmicks.Select(g => (g.View, Venue!.LookOf(g.Name)));

    /// <summary>直前の <see cref="Strike"/> で飲み込まれた肉 [m³]。</summary>
    private float _swallowed;

    /// <summary>自分で形を描くギミック（描画用）。</summary>
    public IEnumerable<IGimmickFigure> GimmickFigures => _gimmicks.OfType<IGimmickFigure>();

    /// <summary>様子 <typeparamref name="T"/> を出すギミックの、今の様子（置いた順）。</summary>
    internal IReadOnlyList<T> GimmickStates<T>() => [.. _gimmicks.OfType<IGimmickState<T>>().Select(g => g.State)];

    /// <summary>選手の前に組む物（ラウンドごとの世界づくりの、会場の部品の後）。前のラウンドの物はここで捨てる。</summary>
    private void BuildGimmicksBeforeFighters()
    {
        _gimmicks.Clear();
        _cueScripts.Clear();
        _fixtures.Clear();
        _siteBlows.Clear();
        _siteStruck.Clear();
        _dust.Clear();
        _itch.Clear();
        _hazards = null;
        ResetStructureSounds();
        BuildGimmicks(beforeFighters: true);
    }

    /// <summary>選手・拾える物・NPC の持ち物の後に組む物と、筋書き・足の下の面。</summary>
    private void BuildGimmicksAfterFighters()
    {
        BuildGimmicks(beforeFighters: false);
        foreach (var (name, sheet) in _corners.Venue?.Cues ?? new Dictionary<string, CueSheet>())
        {
            var targets = _corners.Venue!.Gimmicks!.Where(p => p.Cue == name).Select(p => _gimmicks.Find(g => g.Name == p.Name)!);
            _cueScripts.Add(new CueScript(sheet, [.. targets], _seed + _round));
        }

        // 足の下の面になる物（壁・床の板・落ちて止まった物）: 物理の当たりと同じ箱を読む（見えない箱で立たせない・箱の無い所を床と読まない）。
        var surfaces = _gimmicks.OfType<IGimmickSurface>().ToArray();
        Terrain.Breakable = surfaces.Length > 0 ? new GimmickSurfaces(surfaces) : null;
    }

    private void BuildGimmicks(bool beforeFighters)
    {
        _gimmickHost ??= new GimmickHost(this);
        foreach (var placed in _corners.Venue?.Gimmicks ?? [])
        {
            var kind = GimmickKinds.Get(placed.Kind);
            if (kind.BeforeFighters == beforeFighters)
            {
                _gimmicks.Add(kind.Build(placed.Spec, _gimmickHost));
            }
        }
    }

    private sealed class GimmickSurfaces(IGimmickSurface[] surfaces) : Terrain.ISurfaceSource
    {
        public int Count => surfaces.Length;

        public bool TryGet(int i, out (Vector3 Center, Vector3 Half, Quaternion Inverse, float Y, SurfaceMaterial Material) box) => surfaces[i].TryGetSurface(out box);
    }

    /// <summary>歩の前: 筋書きを進め（始め・休みの間は止まる）、支えと駆動を動かす。</summary>
    private void AdvanceGimmicks(float dt)
    {
        _hazards = null;
        if (MachinesRunning)
        {
            foreach (var script in _cueScripts)
            {
                script.Advance(dt);
            }
        }

        foreach (var gimmick in _gimmicks)
        {
            gimmick.BeforeStep(dt);
        }
    }

    /// <summary><see cref="Step"/> の終わり: 粉を流し、貯めた衝突の音と、ギミックごとの粉・音を出す（見た目と音だけ）。</summary>
    private void StepGimmickEffects(float dt)
    {
        StepDust(dt);
        ReportStructureSounds();
        foreach (var gimmick in _gimmicks)
        {
            gimmick.Effects(dt);
        }
    }

    private HazardField? _hazards;

    /// <summary>ボットが読む、迫る物の先読み（<see cref="HazardField"/>）。この歩で初めて読むときに作る（全員で同じ物）。脅かす物の無い会場では null。</summary>
    private HazardField? HazardsNow()
    {
        if (_hazards is not null || !_gimmicks.Any(g => g is IHazardSource))
        {
            return _hazards;
        }

        var sink = new HazardSink(_world.Gravity);
        foreach (var source in _gimmicks.OfType<IHazardSource>())
        {
            source.Forecast(sink);
        }

        return _hazards = new HazardField(sink);
    }

    /// <summary>折れた・崩れた物のどの塊を元の剛体に残すか（<c>SplitDisconnectedWeapons</c>）: 足元で留まっている物は、格子の底の真ん中（床に載っている所）に近い塊。それ以外は null（いちばん大きい塊）。</summary>
    private Vector3? FootingOf(Weapon weapon) =>
        _fixtures.TryGetValue(weapon, out var fixture) && fixture.Footed ? new Vector3(0f, -weapon.Body.Grid.HalfExtents.Y, 0f) : null;

    /// <summary>仕掛けの口（試験用）。</summary>
    internal IGimmickHost GimmickHostForTests => new GimmickHost(this);

    private sealed class GimmickHost(BoxingGame game) : IGimmickHost
    {
        public PhysicsWorld World => game._world;

        public Vector3 Origin => game._ring.SurfaceCenter;

        public Terrain Terrain => game.Terrain;

        public IReadOnlyList<Fighter> Fighters => game.Fighters;

        public bool Running => game.MachinesRunning;

        public int MatchSeed => game._seed;

        public int RoundSeed => game._seed + game._round;

        public Random LookRandom => game._fx;

        public Weapon AddFixture(WeaponKind kind, VoxelGrid grid, Vector3 center, Quaternion orientation, string name, SurfaceMaterial surface, bool footed = false)
        {
            var weapon = Weapon.CreateFixture(World, kind, grid, center, orientation);
            game.Track(weapon);
            game._fixtures[weapon] = new Fixture(name, surface, footed);
            return weapon;
        }

        public CanvasImpact? Blow(in BodyBlow blow)
        {
            var impact = game.Land(new CanvasEpisode(blow.Victim, blow.Part, blow.Point, blow.Impulse, blow.Stop, false, blow.Energy, blow.Material), blow.Push);
            if (impact is { } hit)
            {
                game.NoteGimmickHit(new SiteHitEvent(blow.Victim, hit.Part, blow.Name, blow.Point, blow.Stop, blow.Mass, blow.Impulse, blow.Energy));
            }

            return impact;
        }

        public bool Crush(in CrushedCells crushed)
        {
            var point = World.GetState(crushed.Part.Body.BodyId).Position;
            game.NoteGimmickHit(new SiteHitEvent(crushed.Victim, crushed.Part.Kind, crushed.Name, point, 0f, 0f, 0f, crushed.Work));
            return game.CrushCells(crushed);
        }

        public float Bite(Fighter victim, VoxelPart part, Vector3 at, Vector3 way, float volume)
        {
            game._swallowed = 0f;
            var cell = victim.Tuning.VoxelSize;
            game.Strike(victim, part.Body.BodyId, at, way, damage: 2f, carve: volume / (cell * cell * cell) / game.CarveCellRatio(victim), swallowed: true);
            var took = game._swallowed;
            if (victim.Owns(part.Body.BodyId))
            {
                victim.Drain(took); // 肉と同じだけの血を飲む（切り落とされた先は、もう持ち主の血でない）
            }

            game._blood.Splash(at - (way * 0.01f), (way * -1.3f) + (Vector3.UnitY * 0.5f), (0.2f * took) + 4e-7f, part.BloodCopper);
            return took;
        }

        public void Spill(Vector3 at, Vector3 velocity, float volume, float copper) => game._blood.Splash(at, velocity, volume, copper);

        public IEnumerable<(Aigis.Physics.Voxels.VoxelBody Body, bool Edge)> Strikers => game._weapons.Where(w => !Weapon.IsFixture(w.Kind)).Select(w => (w.Body, !Weapon.IsBlunt(w.Kind)));

        public void Cue(in GimmickCue cue) => game.GimmickWarned?.Invoke(cue);

        public void Sound(StructureSoundKind kind, Weapon body, float energy, float seconds = 0f) => game._structureSounds.Add(game.SoundOf(kind, body, energy) with { Seconds = seconds });

        public void Sound(in StructureSound sound) => game._structureSounds.Add(sound);

        public void Puff(Vector3 at, Vector3 velocity, float life, float size) => game.Puff(at, velocity, life, size);

        public void Pebble(Vector3 at, Vector3 velocity, Quaternion orientation, float size, Vector3 spin) =>
            game._debris.Spawn(at, velocity, orientation, new Vector3(size), spin, new Vector4(DustColor, 1f), life: 3f, tag: BoxerAnatomy.Concrete);
    }

    private void NoteGimmickHit(in SiteHitEvent hit)
    {
        SiteHits.Add(hit);
        _siteStruck[hit.Victim] = _siteStep;
    }

    /// <summary>応力で潰れたセルの後始末: 部位の箱を残ったセルへ合わせ、砕けた欠片を横へ絞り出し、骨が断たれたら先を落とし、臓器が壊れたら死なせる（拳・武器と同じ道）。</summary>
    private bool CrushCells(in CrushedCells crushed)
    {
        var body = crushed.Part.Body;
        body.UpdateMass();
        var state = _world.GetState(body.BodyId);
        var outward = state.Position - crushed.From;
        outward.Y = 0f;
        outward = outward.LengthSquared() > 1e-8f ? Vector3.Normalize(outward) : Vector3.UnitX;
        _chips.Clear();
        _chunks.Clear();
        var strength = Math.Clamp(crushed.Cells.Count / 80f, 0.15f, 1f);
        AddChips(body, crushed.Cells, outward, Vector3.Zero, _tuning.ChipSpeed * (0.5f + (1.3f * strength)));
        SpawnDebris(_chips, state.Position, outward, strength, attacker: null, recoil: Vector3.Zero, from: body);
        SpawnChunks(_chunks, Vector3.Zero, body);
        var fatal = false;
        if (crushed.Victim.Voxels is { } voxels)
        {
            if (crushed.Part.FragmentOf is null && voxels.BreakIfSevered(body.BodyId) is { } broken)
            {
                BreakBone(crushed.Victim, broken, 1f, crushed.Cause);
            }

            if (!crushed.Victim.IsDead && voxels.DeathCause() is { } cause)
            {
                crushed.Victim.Die(cause);
                fatal = true;
            }
        }

        var grains = new ShatterGrain[crushed.Cells.Count];
        for (var i = 0; i < grains.Length; i++)
        {
            grains[i] = new ShatterGrain(crushed.Cells[i].Material, MathF.Min(0.3f, (i * 0.0035f) + (0.002f * (1f + Jitter()))));
        }

        _recentShatters.Add(new ShatterEvent(state.Position, grains, fatal));
        return fatal;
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
            // 割れて分かれた塊は置いた物の名前を持たない。
            var (name, material) = _fixtures.TryGetValue(weapon, out var fixture) ? (fixture.Name, fixture.Surface) : ("rubble", Weapon.RubbleSurface(weapon.Kind));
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

    // ---- 粉（試合には響かない: 揺らぎは見た目の乱数 _fx） ----

    private sealed record DustPuff(Vector3 Position, Vector3 Velocity, float Age, float Life, float Size, float Turn);

    private readonly List<DustPuff> _dust = [];

    /// <summary>粉の粒の上限。</summary>
    private const int MaxDust = 400;

    private static readonly Vector3 DustColor = new(0.62f, 0.56f, 0.5f);

    private void StepDust(float dt)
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
    }

    private void Puff(Vector3 at, Vector3 velocity, float life, float size)
    {
        if (_dust.Count < MaxDust)
        {
            _dust.Add(new DustPuff(at, velocity, 0f, life, size * (0.7f + (0.6f * _fx.NextSingle())), _fx.NextSingle() * MathF.Tau));
        }
    }

    private void WriteDust(List<ParticleInstance> into)
    {
        foreach (var p in _dust)
        {
            var u = p.Age / p.Life;
            into.Add(new ParticleInstance(p.Position, p.Size * (1f + (2f * u)), new Vector4(DustColor, 0.3f * MathF.Min(1f, 8f * u) * (1f - u)), p.Turn));
        }
    }
}

/// <summary>会場の備え付け <paramref name="Name"/>（質量 <paramref name="Mass"/> [kg]）が、近づく速さ（最大）<paramref name="Speed"/> [m/s] で選手の部位に当たり、合わせて力積 <paramref name="Impulse"/> [N·s]・仕事 <paramref name="Energy"/> [J] を渡した 1 回の衝撃（潰したときは 1 歩ごとで、速さ・質量・力積は 0）。</summary>
public readonly record struct SiteHitEvent(Fighter Victim, BodyPartKind Part, string Name, Vector3 Point, float Speed, float Mass, float Impulse, float Energy);

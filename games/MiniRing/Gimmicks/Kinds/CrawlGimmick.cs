using System.Numerics;
using Aigis.Render;

namespace MiniRing.Gimmicks.Kinds;

/// <summary>巣の様子（試験・観戦用）。</summary>
public readonly record struct CrawlCensus(int Egg, int Prowling, int Riding, int Feeding, int Dead, float EatenLitres);

/// <summary>1 匹の今（撮影・試験用）。</summary>
/// <param name="Mood">していること。</param>
/// <param name="Ridden">体の上か。</param>
/// <param name="Head">頭の所。</param>
/// <param name="Middle">胴の真ん中。</param>
/// <param name="Out">乗っている面の外の向き。</param>
/// <param name="Gut">腹の中 [m³]。</param>
/// <param name="Eaten">食べた肉 [m³]。</param>
/// <param name="Reach">頭から尻までの節の長さの和 [m]。</param>
internal readonly record struct CrawlSighting(CrawlMood Mood, bool Ridden, Vector3 Head, Vector3 Middle, Vector3 Out, float Gut, float Eaten, float Reach);

/// <summary>這う生き物の巣（<see cref="CrawlKind"/>）: 卵から出し、進め、打たれたのを読む。</summary>
internal sealed class CrawlGimmick : IGimmick, IGimmickState<CrawlCensus>, IGimmickState<IReadOnlyList<CrawlSighting>>, IGimmickFigure, IGimmickPest
{
    private readonly IGimmickHost _host;
    private readonly CrawlAnimal _animal;
    private readonly CrawlSurface _surface;
    private readonly List<Crawler> _animals = [];
    private readonly List<Hole> _holes = [];
    private readonly Vector3 _nest;
    private readonly int _seed;
    private float _time;
    private float _dt;

    public CrawlGimmick(CrawlSpec spec, IGimmickHost host)
    {
        (_host, _animal, Name) = (host, spec.Animal, spec.Name);
        _surface = new CrawlSurface(host);
        _nest = host.Origin + new Vector3(spec.At[0], spec.At[1], spec.At[2]);
        _seed = spec.Name.Aggregate(host.RoundSeed, (h, c) => unchecked((h * 31) + c));
        for (var i = 0; i < _animal.Count; i++)
        {
            var egg = CrawlerLook.Egg(_seed, i);
            _animals.Add(new Crawler(_animal, _surface, host, unchecked(_seed + (i * 104729)), _nest + egg, _animal.Hatch + (_animal.Every * i)));
        }
    }

    public string Name { get; }

    public GimmickView View => new(Name, GimmickPhase.Active, [new GimmickPart("nest", _nest, Quaternion.Identity, new Vector3(0.12f, 0.06f, 0.12f))]);

    public CrawlCensus State => new(
        _animals.Count(a => a.Mood == CrawlMood.Egg), _animals.Count(a => a.Mood is CrawlMood.Prowl or CrawlMood.Coil or CrawlMood.Loose or CrawlMood.Purge && a.Rides is null),
        _animals.Count(a => a.Rides is not null), _animals.Count(a => a.Mood == CrawlMood.Feed), _animals.Count(a => a.Mood == CrawlMood.Dead), _animals.Sum(a => a.Eaten) * 1000f);

    IReadOnlyList<CrawlSighting> IGimmickState<IReadOnlyList<CrawlSighting>>.State => [.. _animals.Select(a =>
    {
        var middle = (a.First + a.Last) / 2;
        var reach = 0f;
        for (var i = a.First + 1; i <= a.Last; i++)
        {
            reach += Vector3.Distance(a.At[i], a.At[i - 1]);
        }

        return new CrawlSighting(a.Mood, a.Rides is not null, a.At[a.First], a.At[middle], a.Up[Math.Min(a.First + 2, a.Last)], a.Gut, a.Eaten, reach);
    })];

    public void BeforeStep(float dt) => _dt = dt;

    /// <summary>物理の歩の直後: 部位の新しい位置で、道をたどり、噛む。</summary>
    public void AfterStep()
    {
        if (!_host.Running)
        {
            return;
        }

        var dt = _dt;
        _time += dt;
        _surface.Refresh();
        foreach (var animal in _animals)
        {
            animal.Step(dt);
            if (animal.TakeHole() is { } hole && _surface.PatchOf(hole.Part) is { } patch)
            {
                _holes.Add(new Hole(patch.Owner, hole, _time));
            }
        }

        Weep(dt);
    }

    /// <summary>離れた後の穴: 血が固まらず、弱まりながら流れ続ける。</summary>
    private readonly record struct Hole(Fighter Owner, Foothold At, float Since);

    private void Weep(float dt)
    {
        const float Drip = 0.12f;
        var beat = (int)(_time / Drip) != (int)((_time - dt) / Drip);
        foreach (var hole in _holes)
        {
            if (hole.Owner.IsDead || !hole.Owner.Owns(hole.At.Part!.Body.BodyId))
            {
                continue; // 心臓が止まれば、切り落とされた先なら、押し出す圧が無い
            }

            var rate = _animal.Weep * 1e-6f * MathF.Exp(-(_time - hole.Since) / CrawlAnimal.WeepSeconds);
            hole.Owner.Drain(rate * dt);
            if (beat && _surface.World(hole.At) is { } at)
            {
                _host.Spill(at.Point + (at.Normal * 0.01f), at.Normal * 0.35f, rate * Drip, hole.At.Part!.BloodCopper);
            }
        }
    }

    /// <summary>
    /// 動く物（足・拳・グローブ・武器のボクセル）が節に食い込んだ仕事を読む。面に張り付いた体は挟まれるので、打った物の運動エネルギーで潰れる。
    /// 宙の体は逃げるので、自分の質量の分しか受けない。
    /// </summary>
    public void AfterContacts()
    {
        if (!_host.Running)
        {
            return;
        }

        // 振り回される物の今の位置（この歩で 1 度だけ読む）。
        _strikers.Clear();
        foreach (var (body, edge) in _host.Strikers)
        {
            var state = _host.World.GetState(body.BodyId);
            var turn = Quaternion.Conjugate(state.Orientation);
            _strikers.Add(new Striker(body, edge, state.Position, turn, state.LinearVelocity, state.AngularVelocity, body.Grid.HalfExtents.Length() + body.GridCenterLocal.Length()));
        }

        for (var a = _animals.Count - 1; a >= 0; a--)
        {
            var animal = _animals[a];
            if (animal.Mood is CrawlMood.Egg or CrawlMood.Dead)
            {
                continue;
            }

            // 触れている物のうち、いちばん効く 1 つ（取り付いた腕のグローブに触れたままでも、ほかの打撃を受ける）。
            var carrier = Carrier(animal);
            (int Node, float Work, bool Edge, Vector3 Velocity)? best = null;
            for (var node = animal.First; node <= animal.Last; node++)
            {
                if (animal.Mood == CrawlMood.Feed && node < animal.Pinned)
                {
                    continue; // 肉の中
                }

                foreach (var (work, edge, velocity) in Hits(animal, node, carrier))
                {
                    if (best is not { } b || Effect(work, edge) > Effect(b.Work, b.Edge))
                    {
                        best = (node, work, edge, velocity);
                    }
                }
            }

            if (best is { } hit && animal.Struck(hit.Node, hit.Work, hit.Edge, hit.Velocity) is { } rear)
            {
                _animals.Add(rear);
            }
        }
    }

    private static float Effect(float work, bool edge) => edge ? work / Crawler.EdgeShare : work;

    private readonly record struct Striker(Aigis.Physics.Voxels.VoxelBody Body, bool Edge, Vector3 Position, Quaternion Inverse, Vector3 Velocity, Vector3 Spin, float Reach);

    private readonly List<Striker> _strikers = [];

    /// <summary>取り付いている体の、頭にいちばん近い部位。</summary>
    private CrawlSurface.Patch? Carrier(Crawler animal)
    {
        CrawlSurface.Patch? found = null;
        var nearest = float.PositiveInfinity;
        if (animal.Rides is { } owner)
        {
            foreach (var patch in _surface.Patches)
            {
                var d = Vector3.DistanceSquared(patch.Center, animal.At[animal.First]);
                if (patch.Owner == owner && d < nearest)
                {
                    (found, nearest) = (patch, d);
                }
            }
        }

        return found;
    }

    private IEnumerable<(float Work, bool Edge, Vector3 Velocity)> Hits(Crawler animal, int node, CrawlSurface.Patch? carrier)
    {
        var at = animal.At[node];
        var ground = carrier is { } c ? CrawlSurface.VelocityAt(c, at) : Vector3.Zero;
        foreach (var (body, edge, position, inverse, linear, spin, reach) in _strikers)
        {
            if (Vector3.DistanceSquared(at, position) > reach * reach)
            {
                continue;
            }

            var local = Vector3.Transform(at - position, inverse) - body.GridCenterLocal;
            if (!Touches(body.Grid, local, animal.RadiusAt(node)))
            {
                continue;
            }

            var velocity = linear + Vector3.Cross(spin, at - position);
            yield return (Work(velocity - ground, _host.World.GetMass(body.BodyId), animal), edge, velocity);
        }

        foreach (var patch in _surface.Patches)
        {
            if (patch.Owner == carrier?.Owner || patch.Part.Kind is not (BodyPartKind.Foot or BodyPartKind.Toe or BodyPartKind.Shin or BodyPartKind.Forearm or BodyPartKind.Thigh)
                || Vector3.DistanceSquared(at, patch.Center) > patch.Reach * patch.Reach || !Touches(patch.Part.Body.Grid, Vector3.Transform(at - patch.Center, patch.Inverse), animal.RadiusAt(node)))
            {
                continue;
            }

            var velocity = CrawlSurface.VelocityAt(patch, at);
            var work = Work(velocity, _host.World.GetMass(patch.Part.Body.BodyId) * 3f, animal); // 足には脚の重さも乗る
            if (work > 0.5f)
            {
                yield return (work, false, velocity);
            }
        }
    }

    private float Work(Vector3 relative, float mass, Crawler animal)
    {
        var free = animal.Mood == CrawlMood.Loose ? CrawlAnimal.Density * (_animal.Volume + animal.Gut) : mass;
        return 0.5f * MathF.Min(mass, free) * relative.LengthSquared();
    }

    private static bool Touches(Aigis.Foundation.Voxels.VoxelGrid grid, Vector3 local, float radius)
    {
        ReadOnlySpan<Vector3> around = [Vector3.Zero, Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitZ];
        foreach (var offset in around)
        {
            if (grid.FilledCellAt(local + (offset * radius)) >= 0)
            {
                return true;
            }
        }

        return false;
    }

    public Vector3? OnBody(Fighter fighter)
    {
        foreach (var animal in _animals)
        {
            if (animal.Rides == fighter && animal.OnLivingBody)
            {
                return animal.At[Math.Min(animal.First + 4, animal.Last)];
            }
        }

        return null;
    }

    public void WriteInstances(List<PrimitiveInstance> into)
    {
        CrawlerLook.WriteNest(_seed, _nest, _time, _animals, into);
        foreach (var animal in _animals)
        {
            if (animal.Mood != CrawlMood.Egg)
            {
                CrawlerLook.Write(animal, into);
            }
        }
    }
}

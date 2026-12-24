using System.Numerics;
using MiniRing.Venues;

namespace MiniRing.Gimmicks.Kinds;

/// <summary>這う生き物の今していること（<see cref="Crawler.Mood"/>）。</summary>
internal enum CrawlMood
{
    /// <summary>まだ卵の中。</summary>
    Egg,

    /// <summary>面の上を、走っては止まりながら獲物へ向かう。</summary>
    Prowl,

    /// <summary>体を縮めて頭をもたげ、跳ぶ前。</summary>
    Coil,

    /// <summary>空中（跳んだ・振り落とされた・落ちた）。</summary>
    Loose,

    /// <summary>口を付けて食い破っている。</summary>
    Feed,

    /// <summary>腹がいっぱいで、床で吐き戻している。</summary>
    Purge,

    /// <summary>潰れた・頭を失った。しばらくのたうつ。</summary>
    Dead,
}

/// <summary>
/// 這う生き物 1 匹。頭が面をたどって<b>通り道</b>（部位に貼り付いた点の列、<see cref="Foothold"/>）を残し、胴の節はその道の上を付いてくる。道の無い節は
/// 重さと筋のうねりだけで動くひも（Verlet）で、噛み付いている間に外へ残った尻や、空中の体がこれでのたうつ。
/// 剛体は持たない（docs/DEBT.md「這う小さな生き物」）。乱れは種から引く（§1.6）。
/// </summary>
internal sealed class Crawler
{
    /// <summary>節の数。</summary>
    public const int Nodes = 16;

    /// <summary>通り道の点の間隔 [m]。</summary>
    private const float Pace = 0.01f;

    /// <summary>刃が切り分ける仕事の、潰す仕事に対する割合（刃は狭い所に集まる）。</summary>
    public const float EdgeShare = 0.12f;

    private readonly CrawlAnimal _animal;
    private readonly CrawlSurface _surface;
    private readonly IGimmickHost _host;
    private readonly int _seed;
    private readonly List<Foothold> _trail = [];
    private readonly Vector3[] _at = new Vector3[Nodes];
    private readonly Vector3[] _before = new Vector3[Nodes];
    private readonly Vector3[] _up = new Vector3[Nodes];
    private int _draws;
    private float _dt = 1f / 240f;
    private float _time;
    private float _mood;
    private float _burst;
    private bool _still;
    private float _travelled;
    private float _owed;
    private Vector3 _heading;
    private Vector3 _bore;
    private int _dry;
    private float _meal;
    private Foothold _hole;
    private Foothold? _left;
    private int _stuck;
    private float _biteIn;
    private float _leapIn;
    private float _lost;
    private Vector3 _ridden;
    private bool _riding;
    private Fighter? _prey;
    private BodyPartKind _want;

    public Crawler(CrawlAnimal animal, CrawlSurface surface, IGimmickHost host, int seed, Vector3 egg, float hatch)
    {
        (_animal, _surface, _host, _seed) = (animal, surface, host, seed);
        Hatch = hatch;
        Array.Fill(_at, egg);
        Array.Fill(_before, egg);
        Array.Fill(_up, Vector3.UnitY);
    }

    /// <summary>切れて分かれた後ろ半分: 頭が無いので、のたうつだけ。</summary>
    private Crawler(Crawler whole, int from)
        : this(whole._animal, whole._surface, whole._host, whole._seed + 7919, whole._at[from], 0f)
    {
        for (var i = 0; i < Nodes; i++)
        {
            var k = Math.Min(from + i, Nodes - 1);
            (_at[i], _before[i], _up[i]) = (whole._at[k], whole._before[k], whole._up[k]);
        }

        (First, Last, _time) = (from, whole.Last, whole._time);
        Array.Copy(whole._at, _at, Nodes);
        Array.Copy(whole._before, _before, Nodes);
        Blood = whole.Blood;
        Gut = 0f;
        Turn(CrawlMood.Dead);
    }

    public float Hatch { get; }

    public CrawlMood Mood { get; private set; } = CrawlMood.Egg;

    /// <summary>残っている節の始めと終わり（切られると短くなる）。</summary>
    public int First { get; private set; }

    public int Last { get; private set; } = Nodes - 1;

    /// <summary>腹の中の肉と血 [m³]。</summary>
    public float Gut { get; private set; }

    /// <summary>これまでに食べた肉 [m³]。</summary>
    public float Eaten { get; private set; }

    /// <summary>腹に入った赤い血の割合の見た目（0..1。吐いても色は残る）。</summary>
    public float Blood { get; private set; }

    public float Time => _time;

    /// <summary>進んだ道のり [m]（脚の運びの位相）。</summary>
    public float Travelled => _travelled;

    /// <summary>今の段に入ってからの時間 [s]。</summary>
    public float InMood => _mood;

    public bool Moving => Mood == CrawlMood.Prowl && !_still;

    public ReadOnlySpan<Vector3> At => _at;

    public ReadOnlySpan<Vector3> Up => _up;

    /// <summary>頭が取り付いている体。床・空中なら null。</summary>
    public Fighter? Rides => Mood is CrawlMood.Prowl or CrawlMood.Feed or CrawlMood.Coil && _trail.Count > 0 ? _surface.PatchOf(_trail[0].Part)?.Owner : null;

    /// <summary>節の間隔 [m]（跳ぶ前は縮む）。</summary>
    public float Spacing => _animal.Length / (Nodes - 1) * (Mood == CrawlMood.Coil ? 1f - (0.4f * MathF.Min(1f, _mood * 4f)) : 1f);

    /// <summary>節の太さの半分 [m]: 腹の体積が節の長さは変えずに太さへ出る（後ろ寄りほど膨れる）、うねりの縮み。</summary>
    public float RadiusAt(int node)
    {
        var u = node / (float)(Nodes - 1);
        var shape = MathF.Sqrt(MathF.Max(0.08f, MathF.Sin(MathF.PI * (0.16f + (0.8f * u)))));
        var full = 1f + (Gut / _animal.Volume * 1.5f * MathF.Exp(-(u - 0.62f) * (u - 0.62f) / 0.06f));
        var wave = Mood is CrawlMood.Feed or CrawlMood.Purge ? 0.14f : 0.06f;
        var squeeze = 1f + (wave * MathF.Sin((_time * (Mood == CrawlMood.Purge ? 16f : 9f)) + (node * (Mood == CrawlMood.Purge ? 0.9f : -0.9f))));
        return _animal.Radius * shape * MathF.Sqrt(full) * (Mood == CrawlMood.Dead ? 1f : squeeze);
    }

    private float Mass => CrawlAnimal.Density * (_animal.Volume + Gut);

    private float Draw() => SeededUnit.At(_seed, _draws++);

    /// <summary>食い付いた口を離したばかりなら、残した穴（<see cref="CrawlGimmick"/> が受け取って、流れ続ける傷にする）。</summary>
    public Foothold? TakeHole()
    {
        var hole = _left;
        _left = null;
        return hole;
    }

    private void Turn(CrawlMood mood)
    {
        if (Mood == CrawlMood.Feed && _meal > 2e-6f)
        {
            _left = _hole;
        }

        Mood = mood;
        _mood = 0f;
        _lost = 0f;
        _riding = false;
    }

    public void Step(float dt)
    {
        _dt = dt;
        _time += dt;
        _mood += dt;
        _leapIn = MathF.Max(0f, _leapIn - dt);
        switch (Mood)
        {
            case CrawlMood.Egg:
                if (_time >= Hatch)
                {
                    Emerge();
                }

                return;
            case CrawlMood.Prowl:
                Prowl(dt);
                break;
            case CrawlMood.Coil:
                if (_mood > 0.4f)
                {
                    Leap();
                }

                break;
            case CrawlMood.Feed:
                Feed(dt);
                break;
            case CrawlMood.Purge:
                Purge(dt);
                break;
        }

        FollowTrail(dt);
        Dangle(dt);
        if (Mood == CrawlMood.Loose)
        {
            Catch();
        }
    }

    // ───────── 獲物と行き先

    /// <summary>肉のむき出しの体（殻の無い体）のうち、近い方。止まっている体・死んだ体も肉。</summary>
    private void ChoosePrey()
    {
        _prey = null;
        var nearest = float.PositiveInfinity;
        foreach (var fighter in _host.Fighters)
        {
            if (fighter.Voxels is null || fighter.Build.Form is not null)
            {
                continue; // 甲羅の体は、節の膜に届く前に払われる（親しんだ宿主だが、裸の獲物がいればそちら）
            }

            var d = Vector3.Distance(fighter.PelvisPosition, _at[First]);
            if (d < nearest)
            {
                (nearest, _prey) = (d, fighter);
            }
        }

        // 柔らかく温かい所: 顔・首のまわり（頭）、腹、脇、腿の内側。
        var u = Draw();
        _want = u < 0.4f ? BodyPartKind.Head : u < 0.65f ? BodyPartKind.Chest : u < 0.85f ? BodyPartKind.Pelvis : BodyPartKind.Thigh;
    }

    /// <summary>頭が取り付いている部位が、まだ体につながっているか（切り落とされた手足の上なら偽）。</summary>
    public bool OnLivingBody => Rides is { } owner && owner.Owns(_trail[0].Part!.Body.BodyId);

    private Vector3? Goal()
    {
        if (_prey?.Voxels is null)
        {
            ChoosePrey();
        }

        if (_prey is not { } prey)
        {
            return null;
        }

        CrawlSurface.Patch? found = null;
        foreach (var patch in _surface.Patches)
        {
            if (patch.Owner == prey && patch.Part.Kind == _want && (found is null || Vector3.DistanceSquared(patch.Center, _at[First]) < Vector3.DistanceSquared(found.Value.Center, _at[First])))
            {
                found = patch;
            }
        }

        if (found is not { } goal)
        {
            _prey = null; // 狙った部位がもう無い
            return null;
        }

        // 顔は口もと、胴は前（腹）。
        var face = prey.Frame.Forward;
        return goal.Center + (face * (_want == BodyPartKind.Thigh ? 0f : 0.1f)) - (Vector3.UnitY * (_want == BodyPartKind.Head ? 0.05f : 0f));
    }

    // ───────── 面をたどる

    private void Emerge()
    {
        var angle = Draw() * MathF.Tau;
        _heading = new Vector3(MathF.Sin(angle), 0f, MathF.Cos(angle));
        var floor = _surface.FloorBelow(_at[0]);
        if (float.IsNegativeInfinity(floor))
        {
            Fall(Vector3.Zero); // 下に床の無い巣
            return;
        }

        _trail.Add(new Foothold(null, _at[0] with { Y = floor }, Vector3.UnitY));
        for (var i = 0; i < Nodes; i++)
        {
            _at[i] = _at[0] - (Vector3.UnitY * 0.004f * i);
            _before[i] = _at[i];
        }

        Turn(CrawlMood.Prowl);
    }

    private void Prowl(float dt)
    {
        if (_trail.Count == 0 || _surface.World(_trail[0]) is not { } head)
        {
            Fall(Vector3.Zero);
            return;
        }

        // ゴキブリの走り: 短く走り、ぴたりと止まり（触角だけが動く）、また走る。体の上では止まる時間が短い。
        _burst -= dt;
        if (_burst <= 0f)
        {
            _still = !_still;
            _burst = _still ? 0.06f + (0.35f * Draw() * Draw()) : 0.18f + (0.5f * Draw());
        }

        var goal = Goal();
        var riding = Rides;
        if (goal is { } g)
        {
            var delta = g - head.Point;
            var flat = delta - (head.Normal * Vector3.Dot(delta, head.Normal));
            if (riding is not null && riding == _prey && (flat.Length() < 0.05f || (_mood > 1.6f && delta.Length() < 0.45f) || _mood > 4f))
            {
                Turn(CrawlMood.Feed);
                (_bore, _dry, _biteIn, _hole, _meal) = (-head.Normal, 0, 0.12f, _trail[0], 0f);
                return;
            }

            if (riding is null && _leapIn <= 0f && _animal.Leap > 0f && delta.Length() < 1.6f && new Vector3(delta.X, 0f, delta.Z).Length() is > 0.25f and < 0.9f)
            {
                Turn(CrawlMood.Coil);
                return;
            }

            if (flat.LengthSquared() > 1e-6f)
            {
                var turn = 1f - MathF.Exp(-6f * dt);
                _heading = Vector3.Lerp(_heading, Vector3.Normalize(flat), turn);
            }
        }

        if (_still)
        {
            return;
        }

        _owed += _animal.Speed * (riding is null ? 1f : 0.8f) * (0.75f + (0.25f * MathF.Sin(_time * 23f))) * dt;
        for (var steps = 0; _owed >= Pace && steps < 8; steps++)
        {
            _owed -= Pace;
            if (!Advance())
            {
                _stuck++;
                _heading = Rotate(_heading, _surface.World(_trail[0])?.Normal ?? Vector3.UnitY, (Draw() - 0.5f) * 4f);
                if (_stuck > 60)
                {
                    _stuck = 0;
                    Fall(Vector3.UnitY * 0.8f);
                }

                return;
            }

            _stuck = 0;
        }
    }

    /// <summary>頭を 1 目盛り進める: 前が壁なら登り、面が続けば這い、縁なら回り込む。胴は左右へうねる。</summary>
    private bool Advance()
    {
        if (_surface.World(_trail[0]) is not { } head)
        {
            return false;
        }

        var n = head.Normal;
        var t = _heading - (n * Vector3.Dot(_heading, n));
        if (t.LengthSquared() < 1e-6f)
        {
            t = Vector3.Cross(n, MathF.Abs(n.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX);
        }

        t = Vector3.Normalize(t);
        var weave = Rotate(t, n, 0.75f * MathF.Sin(_travelled * MathF.Tau / 0.13f));
        var contact = _surface.Along(head.Point + (n * 0.014f), weave, 0.024f)
            ?? _surface.Along(head.Point + (weave * Pace) + (n * 0.03f), -n, 0.07f)
            ?? _surface.Along(head.Point + (weave * Pace) - (n * 0.022f), -weave, 0.05f);
        if (contact is not { } next)
        {
            return false;
        }

        // 向きを新しい面へ倒す（壁に当たれば上へ、縁を越えれば裏へ）。
        _heading = Bend(t, n, next.Normal);
        _trail.Insert(0, CrawlSurface.Hold(next));
        _travelled += Pace;
        var keep = (int)(_animal.Length * 1.3f / Pace);
        if (_trail.Count > keep)
        {
            _trail.RemoveRange(keep, _trail.Count - keep);
        }

        return true;
    }

    private static Vector3 Rotate(Vector3 v, Vector3 axis, float angle) => Vector3.Transform(v, Quaternion.CreateFromAxisAngle(Vector3.Normalize(axis), angle));

    private static Vector3 Bend(Vector3 t, Vector3 from, Vector3 to)
    {
        var axis = Vector3.Cross(from, to);
        var sine = axis.Length();
        return sine < 1e-4f ? t : Vector3.Transform(t, Quaternion.CreateFromAxisAngle(axis / sine, MathF.Atan2(sine, Vector3.Dot(from, to))));
    }

    // ───────── 食い破る

    private void Feed(float dt)
    {
        if (_surface.World(_trail[0]) is not { } head || _surface.PatchOf(_trail[0].Part) is not { } patch)
        {
            Fall(Vector3.Zero);
            return;
        }

        // 口を付けている間、胴の道は首もとだけ残す: 残りの体は外でのたうつ。穴が深くなれば、その分は穴の中。
        _biteIn -= dt;
        if (_biteIn > 0f)
        {
            return;
        }

        _biteIn = (0.75f + (0.5f * Draw())) / _animal.BiteRate;
        var took = _host.Bite(patch.Owner, patch.Part, head.Point - (_bore * 0.004f), _bore, _animal.Bite * 1e-6f);
        _meal += took;
        Gut += took;
        Eaten += took;
        Blood = MathF.Min(1f, Blood + (took / (_animal.Gut * 1e-6f) * 4f));
        _dry = took > 0f ? 0 : _dry + 1;
        if (Gut >= _animal.Gut * 1e-6f)
        {
            Fall((-_bore * 0.7f) + (Vector3.UnitY * 0.4f)); // 膨れて、穴から抜け落ちる
            return;
        }

        if (_dry > 7)
        {
            // 骨に当たって進めない: 別の柔らかい所へ。
            ChoosePrey();
            Turn(CrawlMood.Prowl);
            return;
        }

        // 削れた分だけ頭が奥へ入る。
        if (_surface.Along(head.Point - (_bore * 0.02f), _bore, 0.12f) is { Patch: not null } deeper && Vector3.Distance(deeper.Point, head.Point) > 0.006f)
        {
            _trail.Insert(0, CrawlSurface.Hold(deeper with { Normal = -_bore }));
            // 掘る向きは少しずつ曲がる（体の中を探る）。
            _bore = Vector3.Normalize(_bore + (new Vector3(Draw() - 0.5f, Draw() - 0.5f, Draw() - 0.5f) * 0.7f));
        }
    }

    private void Purge(float dt)
    {
        // 床で体を波打たせ、尻から頭へ絞り上げて吐く。吐ききったら次の獲物へ。
        if (_mood < 0.7f)
        {
            return;
        }

        var out_ = MathF.Min(Gut, _animal.Gut * 1e-6f * dt / 1.6f);
        Gut -= out_;
        _lost += out_;
        if (_lost > 6e-6f)
        {
            var dir = _at[First] - _at[First + 1];
            dir = dir.LengthSquared() > 1e-8f ? Vector3.Normalize(dir) : _heading;
            _host.Spill(_at[First] + (dir * 0.01f), (dir * 0.7f) + (Vector3.UnitY * 0.5f), _lost * 0.35f, 0.25f);
            _lost = 0f;
        }

        if (Gut <= 1e-7f)
        {
            Gut = 0f;
            ChoosePrey();
            Turn(CrawlMood.Prowl);
        }
    }

    // ───────── 空中・ひも

    /// <summary>跳び付く部位: 頭に届く高さは狙わず、獲物の胴・腿・脛のうち近い物。</summary>
    private CrawlSurface.Patch? LeapMark()
    {
        CrawlSurface.Patch? found = null;
        var nearest = 1.6f;
        foreach (var patch in _surface.Patches)
        {
            var d = Vector3.Distance(patch.Center, _at[First]);
            if (patch.Owner == _prey && d < nearest && patch.Part.Kind is BodyPartKind.Shin or BodyPartKind.Thigh or BodyPartKind.Pelvis or BodyPartKind.Chest)
            {
                (found, nearest) = (patch, d);
            }
        }

        return found;
    }

    private void Leap()
    {
        if (LeapMark() is not { } mark || _surface.World(_trail[0]) is not { } head)
        {
            Turn(CrawlMood.Prowl);
            return;
        }

        var time = MathF.Max(0.12f, (mark.Center - head.Point).Length() / _animal.Leap);
        var delta = mark.Center + (mark.Velocity * time) - head.Point; // 獲物の動きを見越す
        var velocity = (delta / time) + (Vector3.UnitY * 0.5f * 9.81f * time);
        _leapIn = 1.2f + Draw();
        Fall(velocity);
    }

    /// <summary>面を離れる（跳ぶ・振り落とされる・抜け落ちる）。</summary>
    public void Fall(Vector3 velocity)
    {
        _trail.Clear();
        for (var i = 0; i < Nodes; i++)
        {
            _before[i] = _at[i] - (velocity * _dt);
        }

        Turn(CrawlMood.Loose);
    }

    /// <summary>空中の頭が肉に触れれば取り付き、床に落ちれば起き直って這う。</summary>
    private void Catch()
    {
        var head = _at[First];
        if (_mood > 0.05f && Gut < 0.8f * _animal.Gut * 1e-6f)
        {
            var way = head - _before[First];
            way = way.LengthSquared() > 1e-10f ? Vector3.Normalize(way) : -Vector3.UnitY;
            if (_surface.Along(head - (way * 0.03f), way, 0.075f) is { Patch: { } patch } hit && patch.Owner.Build.Form is null)
            {
                _trail.Add(CrawlSurface.Hold(hit));
                (_prey, _heading) = (patch.Owner, Vector3.UnitY);
                Turn(CrawlMood.Prowl);
                (_still, _burst) = (true, 0.12f);
                return;
            }
        }

        var floor = _surface.FloorBelow(head);
        if (head.Y - floor < 0.03f && _mood > 0.25f)
        {
            _lost += _dt;
            if (_lost > 0.3f)
            {
                _trail.Add(new Foothold(null, head with { Y = floor }, Vector3.UnitY));
                Turn(Gut > 0.5f * _animal.Gut * 1e-6f ? CrawlMood.Purge : CrawlMood.Prowl);
                _leapIn = MathF.Max(_leapIn, 0.5f);
            }
        }
    }

    /// <summary>通り道の上の節を、道の点へ置く。道の足りない節は <see cref="Dangle"/>。</summary>
    private void FollowTrail(float dt)
    {
        Pinned = First;
        if (_trail.Count == 0)
        {
            return;
        }

        if (_surface.World(_trail[0]) is not { } head)
        {
            Fall(Vector3.Zero);
            return;
        }

        // 掴まっている体の揺さぶり: 爪が耐える力を超えたら振り落とされる（食べて重いほど落ちやすい）。
        if (_surface.PatchOf(_trail[0].Part) is { } patch)
        {
            var velocity = CrawlSurface.VelocityAt(patch, head.Point);
            var blend = 1f - MathF.Exp(-dt / 0.03f);
            var smooth = _riding ? Vector3.Lerp(_ridden, velocity, blend) : velocity;
            var pull = _riding ? (smooth - _ridden).Length() / dt * Mass : 0f;
            (_ridden, _riding) = (smooth, true);
            if (pull > _animal.Grip * (Mood == CrawlMood.Feed ? 2.5f : 1f)) // 噛み付いている間は、あごでも掴まっている
            {
                Fall(velocity + (Vector3.UnitY * 0.3f));
                return;
            }
        }

        var hold = Mood == CrawlMood.Feed ? 0.05f + (_trail.Count > 5 ? 0f : 0.01f * _trail.Count) : float.PositiveInfinity;
        var arc = 0f;
        var last = head;
        var node = First;
        var lift = 0f;
        Place(node++, head.Point, head.Normal);
        for (var i = 1; i < _trail.Count && node <= Last; i++)
        {
            if (_surface.World(_trail[i]) is not { } point)
            {
                break;
            }

            var gap = Vector3.Distance(point.Point, last.Point);
            if (gap > 0.07f)
            {
                break; // 部位どうしが離れた: ここから後ろは宙に垂れる
            }

            while (node <= Last && gap > 1e-6f && arc + gap >= (node - First) * Spacing)
            {
                var u = (((node - First) * Spacing) - arc) / gap;
                var wanted = (node - First) * Spacing;
                if (wanted > hold)
                {
                    break;
                }

                Place(node++, Vector3.Lerp(last.Point, point.Point, u), Vector3.Normalize(Vector3.Lerp(last.Normal, point.Normal, u) + new Vector3(0f, 1e-5f, 0f)));
            }

            arc += gap;
            last = point;
            if (arc > hold)
            {
                break;
            }
        }

        Pinned = node;

        void Place(int k, Vector3 point, Vector3 normal)
        {
            // もたげた頭（跳ぶ前）と、止まって匂いを嗅ぐ頭。
            lift = Mood == CrawlMood.Coil ? 0.05f * MathF.Max(0f, 1f - ((k - First) / 4f)) * MathF.Min(1f, _mood * 5f)
                : Mood == CrawlMood.Prowl && _still ? 0.018f * MathF.Max(0f, 1f - ((k - First) / 3f)) * (0.6f + (0.4f * MathF.Sin(_time * 31f))) : 0f;
            var deep = Mood == CrawlMood.Feed ? 0f : (RadiusAt(k) * 0.9f) + 0.006f;
            var to = point + (normal * (deep + lift));
            _before[k] = _at[k];
            _at[k] = Vector3.Lerp(_at[k], to, k == First && Mood == CrawlMood.Feed ? 0.12f : 0.35f);
            _up[k] = Vector3.Normalize(Vector3.Lerp(_up[k], normal, 0.2f) + new Vector3(0f, 1e-5f, 0f));
        }
    }

    /// <summary>道に載っている節の数の終わり（ここから後ろは宙）。</summary>
    public int Pinned { get; private set; }

    /// <summary>宙の節: 重さ・筋のうねり・節の長さ・床と肉に入らないこと。</summary>
    private void Dangle(float dt)
    {
        var start = Math.Max(Pinned, First);
        if (start > Last)
        {
            return;
        }

        var vigour = Mood switch
        {
            CrawlMood.Feed => 55f,
            CrawlMood.Loose => 75f,
            CrawlMood.Dead => 70f * MathF.Exp(-_mood / 2.2f) * MathF.Max(0f, MathF.Sin(_mood * 5.3f)),
            _ => 12f,
        };
        for (var i = start; i <= Last; i++)
        {
            var along = _at[Math.Max(i - 1, First)] - _at[Math.Min(i + 1, Last)];
            var side = Vector3.Cross(along, _up[i]);
            side = side.LengthSquared() > 1e-10f ? Vector3.Normalize(side) : Vector3.UnitX;
            var lash = MathF.Sin((_time * 21f) - (i * 0.75f)) * (0.4f + (0.6f * MathF.Sin((_time * 2.7f) + _seed)));
            var rear = MathF.Sin((_time * 13f) - (i * 0.55f) + 1.3f);
            var acceleration = (-Vector3.UnitY * 9.81f) + (((side * lash) + (_up[i] * rear * 0.8f)) * vigour);
            var velocity = (_at[i] - _before[i]) * (Mood == CrawlMood.Loose ? 0.9995f : 0.985f); // 宙ではほとんど減速しない
            _before[i] = _at[i];
            _at[i] += velocity + (acceleration * dt * dt);
        }

        for (var pass = 0; pass < 6; pass++)
        {
            for (var i = Math.Max(start, First + 1); i <= Last; i++)
            {
                var d = _at[i] - _at[i - 1];
                var length = MathF.Max(1e-5f, d.Length());
                var error = d * ((length - Spacing) / length);
                if (i - 1 < start)
                {
                    _at[i] -= error;
                }
                else
                {
                    _at[i] -= error * 0.5f;
                    _at[i - 1] += error * 0.5f;
                }

                // 折り紙のように折れない（節 2 つ分の間隔を保つ）。
                if (i - 2 >= First)
                {
                    var far = _at[i] - _at[i - 2];
                    var span = MathF.Max(1e-5f, far.Length());
                    if (span < 1.55f * Spacing)
                    {
                        _at[i] += far * (0.5f * ((1.55f * Spacing) - span) / span);
                    }
                }
            }
        }

        for (var i = start; i <= Last; i++)
        {
            var radius = RadiusAt(i);
            var floor = _surface.FloorBelow(_at[i]);
            if (floor - _at[i].Y > 0.08f && _surface.FloorBelow(_before[i]) < floor - 0.04f)
            {
                // 段の側面（リングの台）へ横から入った: 上へは持ち上げず、入る前の所へ戻す。
                _at[i] = _at[i] with { X = _before[i].X, Z = _before[i].Z };
                floor = _surface.FloorBelow(_at[i]);
            }

            if (_at[i].Y < floor + radius)
            {
                _at[i] = _at[i] with { Y = floor + radius };
                _before[i] = Vector3.Lerp(_before[i], _at[i], 0.2f) with { Y = _at[i].Y };
            }

            if (Mood != CrawlMood.Loose && _surface.Inside(_at[i]) is { } patch)
            {
                var away = _at[i] - patch.Center;
                _at[i] += (away.LengthSquared() > 1e-8f ? Vector3.Normalize(away) : Vector3.UnitY) * 0.008f;
            }

            var tangent = _at[Math.Max(i - 1, First)] - _at[Math.Min(i + 1, Last)];
            if (tangent.LengthSquared() > 1e-10f)
            {
                tangent = Vector3.Normalize(tangent);
                var up = _up[i] - (tangent * Vector3.Dot(_up[i], tangent));
                _up[i] = up.LengthSquared() > 1e-6f ? Vector3.Normalize(up) : _up[i];
            }
        }
    }

    // ───────── 打たれる

    /// <summary>その節が、動く硬い物から仕事 <paramref name="work"/> [J] を受けた。<paramref name="edge"/> は刃。切れたら後ろ半分を返す。</summary>
    public Crawler? Struck(int node, float work, bool edge, Vector3 velocity)
    {
        if (Mood is CrawlMood.Egg)
        {
            return null;
        }

        if (edge && work > EdgeShare * _animal.Crush && node > First + 1 && node < Last - 1)
        {
            // 刃: 2 つに切れる。前は這い続け、後ろはのたうつ。
            var rear = new Crawler(this, node);
            Last = node - 1;
            Gut *= 0.4f;
            Bleed(node, velocity, 5e-6f);
            if (Last - First < 5 && Mood != CrawlMood.Dead)
            {
                Die(velocity);
            }

            return rear;
        }

        if (work > _animal.Crush && Mood != CrawlMood.Dead)
        {
            Bleed(node, velocity, 6e-6f + (Gut * 0.4f));
            Gut = 0f;
            Die(velocity);
            return null;
        }

        // 爪（食い付いていればあごも）を引きはがす仕事 = 耐える力 × 脚が伸びきるまでの 3 cm。床の体は踏ん張れないので、すぐ跳ね飛ぶ。
        var hold = Rides is null ? 0.05f : _animal.Grip * 0.03f * (Mood == CrawlMood.Feed ? 2.5f : 1f);
        if (Mood is not CrawlMood.Loose && work > hold)
        {
            Fall((velocity * 0.6f) + (Vector3.UnitY * 0.4f));
        }

        return null;
    }

    private void Die(Vector3 velocity)
    {
        Fall(velocity * 0.4f);
        Turn(CrawlMood.Dead);
    }

    /// <summary>自分の青い血と、腹の中の人の血が混ざって出る。</summary>
    private void Bleed(int node, Vector3 velocity, float volume)
    {
        var own = _animal.Volume * 0.1f;
        _host.Spill(_at[node], (velocity * 0.25f) + (Vector3.UnitY * 0.9f), volume, own / (own + (Gut * 0.5f)));
    }
}

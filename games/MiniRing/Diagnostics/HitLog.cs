using System.Globalization;
using System.Numerics;
using Aigis.Foundation.Voxels;
using Aigis.Physics.Voxels;
using MiniRing.Voxels;
using MiniRing.Weapons;

namespace MiniRing.Diagnostics;

/// <summary>記録する出来事の種類（docs/HIT_LOG.md）。</summary>
public enum HitLogKind
{
    /// <summary>拳・蹴り・肘の打撃（<see cref="BoxingGame.RecentHits"/>）。</summary>
    Hit,

    /// <summary>握られた武器が相手を壊した打撃（<see cref="BoxingGame.WeaponHits"/>）。</summary>
    WeaponHit,

    /// <summary>握った武器が握った本人の体を打った（<see cref="BoxingGame.SelfWeaponHits"/>）。</summary>
    SelfWeaponHit,

    /// <summary>ボクセルの接触 1 つ（<see cref="BoxingGame.RecentCuts"/>: 切った・潰した・止まった・弾いた）。</summary>
    Cut,

    /// <summary>骨が折れて肉でつながったまま（<see cref="BoxingGame.BrokenBones"/>）。</summary>
    Bone,

    /// <summary>骨が断たれて部位が離れた（<see cref="BoxingGame.RecentSevers"/>）。</summary>
    Sever,

    /// <summary>倒れた（<see cref="Fighter.IsKnockedDown"/> が偽から真へ）。</summary>
    Down,

    /// <summary>立ち上がった（真から偽へ）。</summary>
    GetUp,

    /// <summary>死んだ（<see cref="Fighter.IsDead"/>）。</summary>
    Death,

    /// <summary>ロイヤルで脱落した（<see cref="BoxingGame.RecentEliminations"/>）。</summary>
    Eliminated,
}

/// <summary>
/// 出来事 1 行。使えない量は NaN（数値）か空（文字列）。<paramref name="Concussion"/> 以降は被害者のこの歩の終わりの状態、
/// <paramref name="DConcussion"/>・<paramref name="DDamage"/> はこの歩の中での被害者の変化（同じ歩に複数の出来事があれば、同じ値が付く）。
/// </summary>
public sealed record HitLogEvent(
    float Time, HitLogKind Kind, string Attacker, string Victim, string Part, string Tool, string Zone,
    float Speed, float Energy, float Pressure, float Force, float EnergySpent, bool? Stopped,
    string RemovedVictim, string RemovedTool, string Crushed, float BentRatio, float PassedForce, string Face,
    float DConcussion, float DDamage, float Concussion, float Tone, float Stamina, float TotalDamage, string Note, Vector3 Point);

/// <summary>
/// 試合の出来事の年表（<c>hitlog</c>、docs/HIT_LOG.md）。1 歩ごとに <see cref="BoxingGame.Step"/> の後で <see cref="Record"/> を呼ぶ。
/// 読むだけ: 物理の結果（歩ごとに消えるリスト・選手の状態）を写すだけで、試合の計算には入らない。
/// </summary>
public sealed class HitLog
{
    private readonly BoxingGame _game;
    private readonly List<HitLogEvent> _events = [];
    private readonly Dictionary<Fighter, (float Concussion, float Damage, bool Down, bool Dead)> _last = [];
    private readonly Dictionary<Fighter, (float DConcussion, float DDamage)> _deltas = [];

    public HitLog(BoxingGame game)
    {
        ArgumentNullException.ThrowIfNull(game);
        _game = game;
        foreach (var f in game.AllFighters)
        {
            _last[f] = Snapshot(f);
        }
    }

    public IReadOnlyList<HitLogEvent> Events => _events;

    /// <summary>これまでに数えた、歩ごとのリストの長さの合計（テストが出来事の数と突き合わせる）。</summary>
    public int ListedHits { get; private set; }
    public int ListedWeaponHits { get; private set; }
    public int ListedSelfWeaponHits { get; private set; }
    public int ListedTouchedCuts { get; private set; }
    public int ListedBones { get; private set; }
    public int ListedSevers { get; private set; }

    /// <summary>選手の名前（赤 = Player、青 = Cpu、ほかは Name）。</summary>
    public string Label(Fighter? f) => f is null ? "" : f == _game.Player ? "red" : f == _game.Cpu ? "blue" : f.Name;


    /// <summary>折れた先の質量（調べもの）: 打つ道具の側 / 打たれた側のどちらが折れたか、折れて飛んだ欠片の質量 [g]。</summary>
    private static string SnapNote(Aigis.Physics.Voxels.VoxelBody? tool, Aigis.Physics.Voxels.VoxelBody? other)
    {
        static string Mass(Aigis.Physics.Voxels.VoxelBody b) => (b.World.GetMass(b.BodyId) * 1000f).ToString("0", System.Globalization.CultureInfo.InvariantCulture);
        return (tool is null ? "" : $"=tool({Mass(tool)}g)") + (other is null ? "" : $"{(tool is null ? "=" : "+")}victim({Mass(other)}g)");
    }

    private static (float Concussion, float Damage, bool Down, bool Dead) Snapshot(Fighter f) => (f.Concussion, f.Condition.TotalDamage, f.IsKnockedDown, f.IsDead);

    /// <summary>直前の <see cref="BoxingGame.Step"/> の出来事を足す。<paramref name="time"/> はその歩の終わりの時刻 [s]。</summary>
    public void Record(float time)
    {
        _deltas.Clear();
        foreach (var f in _game.AllFighters)
        {
            var now = Snapshot(f);
            var before = _last.TryGetValue(f, out var b) ? b : now;
            _deltas[f] = (now.Concussion - before.Concussion, now.Damage - before.Damage);
        }

        foreach (var h in _game.RecentHits)
        {
            ListedHits++;
            var tool = h.Elbow ? "elbow" : h.Kick ? $"kick:{h.KickerPart}" : $"fist:{h.Hand}";
            _events.Add(Make(time, HitLogKind.Hit, h.Attacker, h.Victim, tool: tool, zone: h.Zone.ToString(), speed: h.Speed, energy: h.Energy, face: MaterialName(h.Face),
                note: $"mass={h.ImpactMass:0.00}kg bodyShare={h.BodyShare:0.00} damage={h.Damage:0.00}", point: h.Point));
        }

        foreach (var h in _game.WeaponHits)
        {
            ListedWeaponHits++;
            _events.Add(Make(time, HitLogKind.WeaponHit, h.Attacker, h.Victim, part: h.Part.ToString(), tool: ToolOf(h.Attacker), zone: h.Zone.ToString(), speed: h.Speed,
                face: MaterialName(h.Face), note: $"cells={h.Cells} momentum={h.Momentum:0.0} headTwist={h.HeadTwist:0.0} damage={h.Damage:0.00}", point: h.Point));
        }

        foreach (var h in _game.SelfWeaponHits)
        {
            ListedSelfWeaponHits++;
            _events.Add(Make(time, HitLogKind.SelfWeaponHit, h.Attacker, h.Victim, part: h.Part.ToString(), tool: ToolOf(h.Attacker), zone: h.Zone.ToString(), speed: h.Speed,
                face: MaterialName(h.Face), note: $"cells={h.Cells} momentum={h.Momentum:0.0}", point: h.Point));
        }

        if (_game.RecentCuts.Any(c => c.Touched))
        {
            var owners = BodyLabels();
            foreach (var c in _game.RecentCuts)
            {
                if (!c.Touched)
                {
                    continue;
                }

                ListedTouchedCuts++;
                _events.Add(CutEvent(time, c, owners));
            }
        }

        foreach (var b in _game.BrokenBones)
        {
            ListedBones++;
            _events.Add(Make(time, HitLogKind.Bone, null, b.Victim, part: b.Part.ToString(), note: (b.Bent ? "bent" : "snapped") + " src=" + b.Source, point: b.Position));
        }

        foreach (var s in _game.RecentSevers)
        {
            ListedSevers++;
            var part = s.Victim is { } v && s.Body >= 0 && v.Owns(s.Body) ? v.KindOf(s.Body).ToString() : "";
            _events.Add(Make(time, HitLogKind.Sever, null, s.Victim, part: part, force: s.Strength, note: "severed", point: s.Position));
        }

        foreach (var f in _game.AllFighters)
        {
            var now = Snapshot(f);
            var before = _last.TryGetValue(f, out var b) ? b : now;
            if (now.Down && !before.Down)
            {
                _events.Add(Make(time, HitLogKind.Down, null, f));
            }
            else if (!now.Down && before.Down)
            {
                _events.Add(Make(time, HitLogKind.GetUp, null, f));
            }

            if (now.Dead && !before.Dead)
            {
                _events.Add(Make(time, HitLogKind.Death, null, f, note: f.DeathCause?.ToString() ?? ""));
            }

            _last[f] = now;
        }

        foreach (var e in _game.RecentEliminations)
        {
            _events.Add(Make(time, HitLogKind.Eliminated, e.By, e.Fighter, note: e.Cause));
        }
    }

    private HitLogEvent Make(float time, HitLogKind kind, Fighter? attacker, Fighter? victim, string part = "", string tool = "", string zone = "",
        float speed = float.NaN, float energy = float.NaN, float pressure = float.NaN, float force = float.NaN, float spent = float.NaN,
        bool? stopped = null, string removedVictim = "", string removedTool = "", string crushed = "", float bent = float.NaN,
        float passed = float.NaN, string face = "", string note = "", Vector3 point = default)
    {
        var (dc, dd) = victim is not null && _deltas.TryGetValue(victim, out var d) ? d : (float.NaN, float.NaN);
        return new HitLogEvent(time, kind, Label(attacker), Label(victim), part, tool, zone, speed, energy, pressure, force, spent, stopped,
            removedVictim, removedTool, crushed, bent, passed, face, dc, dd,
            victim?.Concussion ?? float.NaN, victim?.Tone ?? float.NaN, victim?.Stamina ?? float.NaN, victim?.Condition.TotalDamage ?? float.NaN, note, point);
    }

    private HitLogEvent CutEvent(float time, VoxelContactResult c, Dictionary<VoxelBody, (Fighter? Owner, string Part, bool IsTool)> owners)
    {
        var a = owners.TryGetValue(c.A, out var la) ? la : (null, "?", false);
        var b = owners.TryGetValue(c.B, out var lb) ? lb : (null, "?", false);
        // 道具（武器・グローブ）の側が打つ側。両方が道具か両方が体なら A を打つ側と見る（接触の A / B の順）。
        var aIsAttacker = a.IsTool || !b.IsTool;
        var (atk, vic) = aIsAttacker ? (a, b) : (b, a);
        var (removedVic, removedAtk) = aIsAttacker ? (c.RemovedB, c.RemovedA) : (c.RemovedA, c.RemovedB);
        var (crushedVic, bent) = aIsAttacker ? (c.CrushedB, c.BentB) : (c.CrushedA, c.BentA);
        var faceVictim = aIsAttacker ? c.FaceB : c.FaceA;
        var last = removedVic.Count > 0 ? MaterialName(removedVic[^1].Material) : "";
        var note = $"toolPart={atk.Part} approach={c.ApproachSpeed:0.0}m/s" + (c.Stopped && last.Length > 0 ? $" lastRemoved={last}" : "")
            + (c.SnappedA is not null || c.SnappedB is not null ? " snapped" + SnapNote(aIsAttacker ? c.SnappedA : c.SnappedB, aIsAttacker ? c.SnappedB : c.SnappedA) : "")
            + (atk.IsTool ? BladeMotion(aIsAttacker ? c.A : c.B, aIsAttacker ? c.B : c.A, c.Point, aIsAttacker ? c.Direction : -c.Direction) : "");
        return Make(time, HitLogKind.Cut, atk.Owner, vic.Owner, part: vic.Part, tool: atk.Part, speed: c.ApproachSpeed, pressure: c.Pressure, force: c.Force,
            spent: c.EnergySpent, stopped: c.Stopped, removedVictim: Tally(removedVic), removedTool: Tally(removedAtk), crushed: Tally(crushedVic ?? []),
            bent: bent?.Ratio ?? float.NaN, passed: c.PassedForce, face: MaterialName(faceVictim), note: note, point: c.Point);
    }

    /// <summary>
    /// 道具の動き（突きと斬りを分ける）: 接触の点での道具と相手の相対の速さ <c>vrel</c> [m/s] と、そのうち道具の長さの向き
    /// （武器のローカルの X、切っ先へ正）の成分 <c>axial</c> [m/s]、長さの向きと動きのなす角 <c>axisDeg</c>（0° = 真っすぐ突く、90° = 真横に斬る）は、
    /// 歩の終わりの剛体の状態から読む（接触が速さを取った後の値）。<c>blowDeg</c> は接触の掃きが見た打ち込みの向きと切っ先の向きの角
    /// （0° = 切っ先から突き込む、90° = 刃・峰で斬る、180° = 柄頭の側へ引く）。
    /// </summary>
    private string BladeMotion(VoxelBody tool, VoxelBody victim, Vector3 point, Vector3 blow)
    {
        var t = _game.World.GetState(tool.BodyId);
        var v = _game.World.GetState(victim.BodyId);
        var rel = t.LinearVelocity + Vector3.Cross(t.AngularVelocity, point - t.Position) - (v.LinearVelocity + Vector3.Cross(v.AngularVelocity, point - v.Position));
        var axis = Vector3.Transform(Vector3.UnitX, t.Orientation);
        var speed = rel.Length();
        var axial = Vector3.Dot(rel, axis);
        var deg = speed > 1e-4f ? MathF.Acos(Math.Clamp(MathF.Abs(axial) / speed, 0f, 1f)) * 180f / MathF.PI : float.NaN;
        // 接触が見た打ち込みの向き（道具が相手に対して動いた向き、歩の中の掃き）と長さの向きの角。
        var blowDeg = blow.LengthSquared() > 1e-8f ? MathF.Acos(Math.Clamp(Vector3.Dot(Vector3.Normalize(blow), axis), -1f, 1f)) * 180f / MathF.PI : float.NaN;
        return string.Create(CultureInfo.InvariantCulture, $" vrel={speed:0.00} axial={axial:0.00} axisDeg={deg:0} blowDeg={blowDeg:0}");
    }

    private string ToolOf(Fighter f)
    {
        foreach (var w in _game.Weapons)
        {
            if (HolderOf(w) == f)
            {
                return w.Kind.ToString();
            }
        }

        return "weapon";
    }

    private Fighter? HolderOf(Weapon w)
    {
        foreach (var f in _game.AllFighters)
        {
            foreach (var hand in new[] { Hand.Left, Hand.Right })
            {
                if (f.WieldedBody(hand) == w.Body.BodyId || f.GloveBody(hand) == w.Body.BodyId)
                {
                    return f;
                }
            }
        }

        // 手から離れた物（落ちた・外れた手袋）は、体の部位として持っている選手があればその選手。
        return _game.AllFighters.FirstOrDefault(f => f.Owns(w.Body.BodyId));
    }

    /// <summary>ボクセルの剛体から、持ち主と部位の名前（武器・グローブは道具として、持っている選手と種類）を引く表。</summary>
    private Dictionary<VoxelBody, (Fighter? Owner, string Part, bool IsTool)> BodyLabels()
    {
        var map = new Dictionary<VoxelBody, (Fighter? Owner, string Part, bool IsTool)>();
        foreach (var f in _game.AllFighters)
        {
            if (f.Voxels is not { } body)
            {
                continue;
            }

            foreach (var p in body.Parts.Concat(body.Fragments))
            {
                map[p.Body] = (f, p.Kind.ToString(), false);
            }

            // 頭に重ねた顔の層（髪・皮膚・目）も体。
            if (body.Face is { } face)
            {
                map[face.Body] = (f, "Face", false);
            }
        }

        foreach (var w in _game.Weapons)
        {
            var holder = HolderOf(w);
            map[w.Body] = (holder, w.Kind.ToString(), true);
            // 武器に重ねた握る手の格子は、持ち主の手（体）。
            foreach (var hand in w.Hands)
            {
                map[hand.Body] = (holder, "Hand", false);
            }
        }

        return map;
    }

    /// <summary>材質の番号の名前（<see cref="BoxerAnatomy"/>）。</summary>
    public static string MaterialName(byte material) => material switch
    {
        0 => "",
        BoxerAnatomy.Skin => "Skin",
        BoxerAnatomy.JointSkin => "JointSkin",
        BoxerAnatomy.Muscle => "Muscle",
        BoxerAnatomy.Bone => "Bone",
        BoxerAnatomy.Brain => "Brain",
        BoxerAnatomy.Heart => "Heart",
        BoxerAnatomy.Lung => "Lung",
        BoxerAnatomy.Liver => "Liver",
        BoxerAnatomy.Gut => "Gut",
        BoxerAnatomy.Eye => "Eye",
        BoxerAnatomy.RedTrunks or BoxerAnatomy.BlueTrunks or BoxerAnatomy.Waistband or BoxerAnatomy.Boot => "Cloth",
        BoxerAnatomy.Hair => "Hair",
        BoxerAnatomy.Iron => "Iron",
        BoxerAnatomy.GunSteel => "GunSteel",
        BoxerAnatomy.Polymer => "Polymer",
        BoxerAnatomy.Wood => "Wood",
        BoxerAnatomy.RedGlove or BoxerAnatomy.BlueGlove or BoxerAnatomy.RedGloveThumb or BoxerAnatomy.BlueGloveThumb or BoxerAnatomy.GloveTrim => "GloveLeather",
        BoxerAnatomy.Padding => "Padding",
        BoxerAnatomy.HandSkin => "HandSkin",
        BoxerAnatomy.HandMuscle => "HandMuscle",
        BoxerAnatomy.HandBone => "HandBone",
        BoxerAnatomy.Artery => "Artery",
        _ => $"m{material}",
    };

    /// <summary>削れたセルの数を材質ごとに "Skin:3 Bone:1" と書く。</summary>
    public static string Tally(IEnumerable<RemovedVoxel> cells)
        => string.Join(' ', cells.GroupBy(c => c.Material).OrderBy(g => g.Key).Select(g => $"{MaterialName(g.Key)}:{g.Count()}"));
}

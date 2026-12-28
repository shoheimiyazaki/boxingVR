using System.Numerics;
using MiniRing.Bots;

namespace MiniRing.Replay;

/// <summary>可視化とカメラが使う体の点。</summary>
public enum ReplayPoint
{
    Head, Chest, Pelvis,
    LeftShoulder, RightShoulder, LeftElbow, RightElbow, LeftHand, RightHand,
    LeftHip, RightHip, LeftKnee, RightKnee, LeftAnkle, RightAnkle,

    /// <summary>握った武器の切っ先（握っていなければ無い）。</summary>
    LeftTip, RightTip,

    /// <summary>手の目標（ボット・プレイヤーの狙い。体はここへバネで追う: CLAUDE.md §1.1）。</summary>
    LeftTarget, RightTarget,

    /// <summary>体の重心。</summary>
    CenterOfMass,
}

/// <summary>体の傷みの図に出す部位。</summary>
public enum ReplayBodyRegion { Head, Chest, Pelvis, LeftArm, RightArm, LeftLeg, RightLeg }

/// <summary>1 人の選手の、ある瞬間の姿（すべて物理の空間 [m]。無い点は NaN）。</summary>
/// <param name="Points"><see cref="ReplayPoint"/> の順の点。</param>
/// <param name="Look">顔の向き（単位）。</param>
/// <param name="Condition"><see cref="ReplayBodyRegion"/> の順の、残っている力（0..1。頭だけは意識）。</param>
/// <param name="ArmReach">腕の長さ [m]。</param>
/// <param name="BloodLoss">失った血の割合。</param>
/// <param name="HeartRate">脈 [回/分]。</param>
/// <param name="Down">倒れている。</param>
/// <param name="Action">今出している技・守りの名前（無ければ空）。</param>
public sealed record ReplayPose(Vector3[] Points, Vector3 Look, float[] Condition, float ArmReach, float BloodLoss, float HeartRate, bool Down, string Action)
{
    public static int PointCount { get; } = Enum.GetValues<ReplayPoint>().Length;

    public Vector3 this[ReplayPoint point] => Points[(int)point];

    public Vector3? Find(ReplayPoint point) => Points[(int)point] is var p && float.IsFinite(p.X) ? p : null;

    /// <summary>武器の切っ先（右手を先に見る）。素手なら null。</summary>
    public Vector3? WeaponTip => Find(ReplayPoint.RightTip) ?? Find(ReplayPoint.LeftTip);

    /// <summary>届く距離 [m]: 腕の長さ ＋ 武器の先まで。</summary>
    public float Reach
    {
        get
        {
            var weapon = 0f;
            if (Find(ReplayPoint.RightTip) is { } right) { weapon = Vector3.Distance(right, this[ReplayPoint.RightHand]); }
            if (Find(ReplayPoint.LeftTip) is { } left) { weapon = MathF.Max(weapon, Vector3.Distance(left, this[ReplayPoint.LeftHand])); }
            return ArmReach + weapon;
        }
    }

    /// <summary>足もとの床の高さの目安 [m]（低い方の足首から足首の高さを引く）。</summary>
    public float FloorHeight => MathF.Min(this[ReplayPoint.LeftAnkle].Y, this[ReplayPoint.RightAnkle].Y) - AnkleHeight;

    /// <summary>足首の高さの目安 [m]。</summary>
    public const float AnkleHeight = 0.08f;

    /// <summary>今の体を写す（読むだけ）。</summary>
    public static ReplayPose Of(Fighter fighter, IFighterControl? control)
    {
        ArgumentNullException.ThrowIfNull(fighter);
        var none = new Vector3(float.NaN);
        var points = new Vector3[PointCount];
        points[(int)ReplayPoint.Head] = fighter.HeadPosition;
        points[(int)ReplayPoint.Chest] = fighter.ChestPosition;
        points[(int)ReplayPoint.Pelvis] = fighter.PelvisPosition;
        points[(int)ReplayPoint.CenterOfMass] = fighter.CenterOfMass;
        for (var side = 0; side < 2; side++)
        {
            var hand = (Hand)side;
            // 左右の点は enum の中で隣り合っている（左、右の順。Hand も左が 0）。
            void Set(ReplayPoint left, Vector3 value) => points[(int)left + side] = value;
            var gone = fighter.ArmSevered(hand);
            Set(ReplayPoint.LeftShoulder, fighter.ShoulderPosition(hand));
            Set(ReplayPoint.LeftElbow, gone ? none : fighter.ElbowPosition(hand));
            Set(ReplayPoint.LeftHand, gone ? none : fighter.GloveCenter(hand));
            Set(ReplayPoint.LeftTarget, gone ? none : fighter.HandTargetWorld(hand));
            Set(ReplayPoint.LeftTip, gone ? none : fighter.BladeTipWorld(hand) ?? none);
            Set(ReplayPoint.LeftHip, fighter.HipPosition(hand));
            Set(ReplayPoint.LeftKnee, fighter.KneePosition(hand));
            Set(ReplayPoint.LeftAnkle, fighter.AnklePosition(hand));
        }

        var parts = fighter.Parts;
        float Weakest(params ReadOnlySpan<int> ids)
        {
            var least = 1f;
            foreach (var id in ids) { least = MathF.Min(least, fighter.Strength(id)); }
            return least;
        }

        float[] condition =
        [
            fighter.Consciousness, fighter.Strength(parts.Chest), fighter.Strength(parts.Pelvis),
            Weakest(parts.LeftUpperArm, parts.LeftForearm), Weakest(parts.RightUpperArm, parts.RightForearm),
            Weakest(parts.LeftThigh, parts.LeftShin), Weakest(parts.RightThigh, parts.RightShin),
        ];
        return new ReplayPose(points, Vector3.Transform(Vector3.UnitZ, fighter.HeadOrientation), condition, fighter.ArmReach,
            fighter.BloodLoss, fighter.HeartRate, fighter.IsKnockedDown, fighter.IsKnockedDown ? "" : ActionOf(control));
    }

    /// <summary>2 つの姿の間（点だけを補間し、ほかは近い方）。</summary>
    public static ReplayPose Blend(ReplayPose a, ReplayPose b, float t)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        var points = new Vector3[PointCount];
        for (var i = 0; i < points.Length; i++) { points[i] = Vector3.Lerp(a.Points[i], b.Points[i], t); }
        var look = Vector3.Lerp(a.Look, b.Look, t);
        return (t < 0.5f ? a : b) with { Points = points, Look = look.LengthSquared() > 1e-6f ? Vector3.Normalize(look) : a.Look };
    }

    /// <summary>操作元が今出している技・守りの名前（ボットと意図操作のとき分かる。ほかは空）。</summary>
    private static string ActionOf(IFighterControl? control)
    {
        switch (control)
        {
            case BoxerBot bot:
                if (bot.CurrentKick is not null) { return "蹴り"; }
                if (bot.CurrentElbow is not null) { return "肘打ち"; }
                if ((bot.CurrentTechnique(Hand.Left) ?? bot.CurrentTechnique(Hand.Right)) is { } punch) { return Training.TrainingLabels.Technique(punch); }
                return bot.CurrentDefense == Defense.None ? "" : DefenseTraining.DefenseLabel(bot.CurrentDefense);
            case IntentControl intent:
                return intent.CurrentTechnique is { } own ? Training.TrainingLabels.Technique(own)
                    : intent.CurrentDefense == Defense.None ? "" : DefenseTraining.DefenseLabel(intent.CurrentDefense);
            case SwordsmanBot sword:
                return sword.Current is { } technique ? ReplayLabels.Form(technique.Name) : sword.Defending ? (sword.HasBlock ? "受け" : "外し") : "";
            default:
                return "";
        }
    }
}

/// <summary>当たった 1 発（可視化用）。<paramref name="Point"/> は物理の空間。席は赤 0・青 1・追加 2..。</summary>
public readonly record struct ReplayHit(float Time, Vector3 Point, int Attacker, int Victim, HitZone Zone, float Energy);

/// <summary>
/// 走査が写した全員の姿の推移（<see cref="Rate"/> 回/秒）と当たった所。軌跡・速さ・足どりは、再生の時刻から前へさかのぼって読むので、
/// 巻き戻しでもスローでも同じ絵になる。走査のスレッドが足し、描画のスレッドが読む。
/// </summary>
public sealed class ReplayMotionTrack
{
    /// <summary>写す数 [枚/試合の秒]。拳の軌跡（10 m/s で 1 枚 17 cm）が曲線に見える細かさ。</summary>
    public const float Rate = 60f;

    /// <summary>使うメモリの上限の目安 [byte] と、選手 1 人 1 枚の大きさ [byte]。長い記録は間隔を広げて収める。</summary>
    private const float Budget = 64f * 1024 * 1024, PoseBytes = 420f;

    /// <summary>前の点からこの距離 [m] を越えて動いたら、体が作り直された（ラウンドの始まり）とみなしてつながない。</summary>
    public const float JumpDistance = 1.5f;

    private readonly object _gate = new();
    private readonly List<(float Time, ReplayPose[] Poses)> _samples = [];
    private readonly List<ReplayHit> _hits = [];
    private float _next;

    public ReplayMotionTrack(float duration) => Interval = MathF.Max(1f / Rate, duration * 2f * PoseBytes / Budget);

    /// <summary>写す間隔 [s]。</summary>
    public float Interval { get; }

    /// <summary>今の時刻の姿を写す（間隔が来ていなければ何もしない）。</summary>
    public void Observe(BoxingGame game, float time)
    {
        ArgumentNullException.ThrowIfNull(game);
        if (time + 1e-5f < _next) { return; }
        _next = time + Interval;
        var fighters = game.AllFighters;
        var poses = new ReplayPose[fighters.Count];
        for (var i = 0; i < poses.Length; i++)
        {
            poses[i] = ReplayPose.Of(fighters[i], i == 0 ? game.PlayerControl : i == 1 ? game.CpuControl : null);
        }

        lock (_gate) { _samples.Add((time, poses)); }
    }

    public void Add(ReplayHit hit)
    {
        lock (_gate) { _hits.Add(hit); }
    }

    /// <summary>時刻 <paramref name="time"/> の全員の姿（前後の 2 枚の間。まだ無ければ空）。</summary>
    public IReadOnlyList<ReplayPose> At(float time)
    {
        lock (_gate)
        {
            if (_samples.Count == 0) { return []; }
            var after = After(time);
            if (after == 0) { return _samples[0].Poses; }
            if (after >= _samples.Count) { return _samples[^1].Poses; }
            var (t0, a) = _samples[after - 1];
            var (t1, b) = _samples[after];
            var blend = (time - t0) / MathF.Max(1e-5f, t1 - t0);
            if (a.Length != b.Length) { return blend < 0.5f ? a : b; }
            var poses = new ReplayPose[a.Length];
            for (var i = 0; i < poses.Length; i++)
            {
                poses[i] = Vector3.Distance(a[i][ReplayPoint.Pelvis], b[i][ReplayPoint.Pelvis]) > JumpDistance
                    ? (blend < 0.5f ? a[i] : b[i])
                    : ReplayPose.Blend(a[i], b[i], blend);
            }

            return poses;
        }
    }

    /// <summary>[<paramref name="from"/>, <paramref name="to"/>] の写し（古い順）。</summary>
    public IReadOnlyList<(float Time, ReplayPose[] Poses)> Between(float from, float to)
    {
        lock (_gate)
        {
            var first = After(from - 1e-5f);
            var last = After(to);
            return last > first ? _samples.GetRange(first, last - first) : [];
        }
    }

    /// <summary>[<paramref name="from"/>, <paramref name="to"/>] に当たった所（古い順）。</summary>
    public IReadOnlyList<ReplayHit> Hits(float from, float to)
    {
        lock (_gate)
        {
            var end = _hits.Count;
            while (end > 0 && _hits[end - 1].Time > to) { end--; }
            var start = end;
            while (start > 0 && _hits[start - 1].Time >= from) { start--; }
            return _hits.GetRange(start, end - start);
        }
    }

    /// <summary><paramref name="time"/> より後の最初の写しの番号。</summary>
    private int After(float time)
    {
        var (low, high) = (0, _samples.Count);
        while (low < high)
        {
            var mid = (low + high) / 2;
            if (_samples[mid].Time <= time) { low = mid + 1; } else { high = mid; }
        }

        return low;
    }
}

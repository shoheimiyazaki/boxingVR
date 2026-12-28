using System.Numerics;
using MiniRing.Bots;
using MiniRing.Motion;
using MiniRing.Weapons;

namespace MiniRing.Training;

/// <summary>鍵の時刻の体（胴・腰・脚の目標）。ラボの枠の値（<see cref="FlowForms"/>）。</summary>
/// <param name="Lean">前傾 [rad]。</param>
/// <param name="Twist">胸のねじれ [rad]（正 = 右肩が前）。</param>
/// <param name="Hip">腰の回り [rad]（正 = 左へ）。</param>
/// <param name="Drop">腰の沈み [m]。</param>
/// <param name="Shift">重心の寄せ（実際の寄せは × <see cref="FlowForms.LabShiftScale"/> m）。</param>
public readonly record struct SwingBody(float Lean, float Twist, float Hip, float Drop, float Shift);

/// <summary>
/// 作りかけの武器の型（スタジオの技づくり、docs/FIGHTER_KIT.md「技づくりと試し切り」）。中身は技のファイル（<see cref="MoveFile"/> の <c>kind: "flow"</c>）そのもので、
/// 「手の鍵」を 1 つずつ選んで、握りの位置・刀の向き・時刻・その時刻の体（<see cref="SwingBody"/>）を替える。替えるたびに新しい値を返す（元に戻すのは前の値を持っておくだけ）。
/// 姿勢を書くのではなく目標の経路の鍵を動かす（CLAUDE.md §1.2）。体はボットと同じ経路の実行で、これをバネで追う。
/// </summary>
public sealed record SwingDraft
{
    /// <summary>鍵と鍵の時刻の、いちばん短い間 [s]。</summary>
    public const float MinStep = 0.02f;

    /// <summary>これより軸の向きが変わらない打ちは、斬りの面が決まらない（突き）ので刃の向きを自動で合わせない [度]。</summary>
    private const float PlaneDegrees = 25f;

    private SwingDraft(MoveFile move) => Move = move;

    /// <summary>技のファイルの中身。</summary>
    public MoveFile Move { get; }

    /// <summary>手の鍵の並び（斬りの番号・その中の番号・型の始まりからの時刻 [s]）。</summary>
    public IReadOnlyList<(int Cut, int Index, float Time)> Keys
    {
        get
        {
            var offsets = Offsets();
            return [.. Move.Cuts!.SelectMany((cut, c) => cut.Hand.Select((k, i) => (c, i, k.Time + offsets[c])))];
        }
    }

    /// <summary>打つ瞬間の時刻 [s]（型の始まりから）。</summary>
    public IReadOnlyList<float> Strikes
    {
        get
        {
            var offsets = Offsets();
            return [.. Move.Cuts!.SelectMany((cut, c) => cut.Strikes.Select(s => s + offsets[c]))];
        }
    }

    /// <summary>最後の鍵の時刻 [s]（この後、構えへ戻る）。</summary>
    public float End => Keys[^1].Time;

    /// <summary>武器の型（<c>kind: "flow"</c>）から始める。ほかの種類は <see cref="InvalidDataException"/>。</summary>
    public static SwingDraft From(MoveFile move)
    {
        ArgumentNullException.ThrowIfNull(move);
        move.Validate();
        return move.Kind == "flow" ? new SwingDraft(move) : throw new InvalidDataException($"{move.Id}: 武器の型（kind: flow）ではありません");
    }

    /// <summary>名前を替える。</summary>
    public SwingDraft Named(string id) => From(Move with { Id = id });

    /// <summary>鍵の時刻の体の目標。</summary>
    public SwingBody BodyOf(int key)
    {
        var time = Keys[key].Time;
        var offsets = Offsets();
        var total = End + FlowForms.ReturnSeconds;
        var torso = Track(offsets, c => c.Torso.Select(k => (k.Time, new[] { k.Lean, k.Twist })), [FlowForms.LabGuardLean, FlowForms.LabGuardTwist], total, time);
        var hip = Track(offsets, c => c.Hip.Select(k => (k.Time, new[] { k.Hip })), [0f], total, time);
        var legs = Track(offsets, c => c.Legs.Select(k => (k.Time, new[] { k.Drop, k.Shift })), [0f, 0f], total, time);
        return new SwingBody(torso[0], torso[1], hip[0], legs[0], legs[1]);
    }

    /// <summary>鍵の時刻の目標のフレーム（体フレーム、腕の長さ = 1。歩く速さは 0 = 止まって見る用）。</summary>
    public MotionFrame FrameOf(int key, float spacing)
    {
        var (cut, index, _) = Keys[key];
        var k = Move.Cuts![cut].Hand[index];
        var b = BodyOf(key);
        return FlowForms.ToFrame([k.Fist.X, k.Fist.Y, k.Fist.Z, k.Axis.X, k.Axis.Y, k.Axis.Z, k.Side.X, k.Side.Y, k.Side.Z], b.Lean, b.Twist, b.Hip, b.Drop, 0f, spacing);
    }

    /// <summary>
    /// 鍵の握り・刀の向き・刃の向き（どれも体フレーム）を替える。<see cref="FlowForms.ToFrame"/> の逆で、鍵の枠（腰の回りと前傾を含む）へ戻す。
    /// <paramref name="alignEdge"/> なら、斬りの面に刃を揃える（<see cref="AlignEdge"/>）。
    /// </summary>
    public SwingDraft WithHand(int key, Vector3 right, Vector3 blade, Vector3 edge, bool alignEdge)
    {
        var (cut, index, _) = Keys[key];
        var b = BodyOf(key);
        var tilt = Quaternion.CreateFromAxisAngle(Vector3.UnitX, b.Lean - FlowForms.LabGuardLean);
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, b.Hip);
        var back = Quaternion.Conjugate(Quaternion.Concatenate(tilt, turn));
        var fist = Vector3.Transform(right * FlowForms.BaseArmReach, back) + new Vector3(0f, FlowForms.LabShoulderHeight, 0f);
        var hand = (FlowForms.HandKey[])Move.Cuts![cut].Hand.Clone();
        hand[index] = hand[index] with { Fist = fist, Axis = Vector3.Normalize(Vector3.Transform(blade, back)), Side = Vector3.Normalize(Vector3.Transform(edge, back)) };
        var next = With(cut, Move.Cuts[cut] with { Hand = hand });
        return alignEdge ? next.AlignEdge(cut) : next;
    }

    /// <summary>
    /// 斬り <paramref name="cut"/> の刃の向きを、打つ瞬間の前後の刀の向きが作る面に揃える（刃筋を通す。教科書の型の鍵と同じ <see cref="FlowForms.Planar"/>）。
    /// 打つ瞬間が 1 つでない斬り（燕返しなど、途中で刃を返す）と、軸の向きが変わらない突きは、そのまま。
    /// </summary>
    public SwingDraft AlignEdge(int cut)
    {
        var c = Move.Cuts![cut];
        if (c.Strikes.Length != 1 || c.Hand.Length < 2)
        {
            return this;
        }

        var before = Array.FindLastIndex(c.Hand, k => k.Time <= c.Strikes[0]);
        var from = Math.Max(0, before - 1);
        var to = Math.Min(c.Hand.Length - 1, before + 1);
        // 軸がほぼ真反対でも面は決まらない（どの面を通っても半回転）。
        if (from >= to || MathF.Abs(Vector3.Dot(Vector3.Normalize(c.Hand[from].Axis), Vector3.Normalize(c.Hand[to].Axis))) is var along && along > MathF.Cos(float.DegreesToRadians(PlaneDegrees))
            && (along > 0.999f || Vector3.Dot(c.Hand[from].Axis, c.Hand[to].Axis) > 0f))
        {
            return this;
        }

        var planar = FlowForms.Planar(from, to, c.Hand);
        // 軸が斬りの面に垂直な鍵は刃の向きが決まらないので、前の向きを残す。
        return With(cut, c with { Hand = [.. planar.Select((k, i) => k.Side.LengthSquared() > 1e-4f ? k with { Side = Vector3.Normalize(k.Side) } : c.Hand[i])] });
    }

    /// <summary>
    /// 型の全部の鍵の両手と刀を、体の縦の軸のまわりに <paramref name="yaw"/> [rad] だけ回す（正 = 左へ。教育の <see cref="FormTune.Yaw"/> と同じ直しで、
    /// 素の面が頭の横を通るときに通り道ごと寄せる）。胴・腰・脚はそのまま。
    /// </summary>
    public SwingDraft Turned(float yaw)
    {
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw);
        return From(Move with
        {
            Cuts = [.. Move.Cuts!.Select(c => c with
            {
                Hand = [.. c.Hand.Select(k => k with { Fist = Vector3.Transform(k.Fist, turn), Axis = Vector3.Transform(k.Axis, turn), Side = Vector3.Transform(k.Side, turn) })],
            })],
        });
    }

    /// <summary>鍵の時刻の体の目標を替える（その時刻に鍵が無い列には足す）。握りは体の枠ごと動く。</summary>
    public SwingDraft WithBody(int key, SwingBody body)
    {
        var (cut, index, _) = Keys[key];
        var c = Move.Cuts![cut];
        var t = c.Hand[index].Time;
        var now = BodyOf(key);
        return With(cut, c with
        {
            Torso = (now.Lean, now.Twist) == (body.Lean, body.Twist) ? c.Torso : Put(c.Torso, new FlowForms.TorsoKey(t, body.Lean, body.Twist), k => k.Time),
            Hip = now.Hip == body.Hip ? c.Hip : Put(c.Hip, new FlowForms.HipKey(t, body.Hip), k => k.Time),
            Legs = (now.Drop, now.Shift) == (body.Drop, body.Shift) ? c.Legs : Put(c.Legs, new FlowForms.LegKey(t, body.Drop, body.Shift), k => k.Time),
        });
    }

    /// <summary>
    /// 鍵の時刻を替える（隣の鍵を <see cref="MinStep"/> より近づけない）。胴・腰・脚の鍵と打つ瞬間は、隣の鍵までの間で同じ割合だけずれるので、手と体の合い方は保たれる。
    /// つないだ 2 つ目以降の斬りの最初の鍵は、前の斬りとの間を替える（その斬りの全部がずれる）。
    /// </summary>
    public SwingDraft WithTime(int key, float time)
    {
        var (cut, index, now) = Keys[key];
        var c = Move.Cuts![cut];
        if (cut > 0 && index == 0)
        {
            var gaps = (float[])Move.Gaps!.Clone();
            gaps[cut - 1] = MathF.Max(MinStep, gaps[cut - 1] + time - now);
            return OrSame(Move with { Gaps = gaps });
        }

        var old = c.Hand[index].Time;
        var previous = index > 0 ? c.Hand[index - 1].Time : 0f;
        var next = index < c.Hand.Length - 1 ? c.Hand[index + 1].Time : float.PositiveInfinity;
        var to = Math.Clamp(old + time - now, previous + MinStep, MathF.Max(previous + MinStep, next - MinStep));
        float Warp(float t) => t <= previous || t >= next ? t
            : t <= old ? previous + ((t - previous) * (to - previous) / (old - previous))
            : float.IsPositiveInfinity(next) ? to : to + ((t - old) * (next - to) / (next - old));
        return With(cut, new FlowForms.Cut(
            [.. c.Hand.Select((k, i) => i == index ? k with { Time = to } : k)],
            [.. c.Torso.Select(k => k with { Time = Warp(k.Time) })],
            [.. c.Hip.Select(k => k with { Time = Warp(k.Time) })],
            [.. c.Legs.Select(k => k with { Time = Warp(k.Time) })],
            [.. c.Strikes.Select(Warp)]));
    }

    /// <summary>鍵と次の鍵の真ん中に鍵を足す（最後の鍵なら 0.1 秒後）。足した鍵の番号も返す。間が狭すぎれば足さない。</summary>
    public (SwingDraft Draft, int Key) Insert(int key)
    {
        var (cut, index, _) = Keys[key];
        var hand = Move.Cuts![cut].Hand.ToList();
        var a = hand[index];
        var b = index < hand.Count - 1 ? hand[index + 1] : a with { Time = a.Time + 0.2f };
        if (b.Time - a.Time < 2f * MinStep)
        {
            return (this, key);
        }

        static Vector3 Mid(Vector3 x, Vector3 y) => (Vector3.Normalize(x) + Vector3.Normalize(y)) is var m && m.LengthSquared() > 1e-3f ? Vector3.Normalize(m) : Vector3.Normalize(x);
        var axis = Mid(a.Axis, b.Axis);
        var side = Mid(a.Side, b.Side);
        side -= Vector3.Dot(side, axis) * axis;
        hand.Insert(index + 1, new FlowForms.HandKey((a.Time + b.Time) * 0.5f, (a.Fist + b.Fist) * 0.5f, axis, side.LengthSquared() > 1e-4f ? Vector3.Normalize(side) : a.Side));
        return (With(cut, Move.Cuts[cut] with { Hand = [.. hand] }), key + 1);
    }

    /// <summary>鍵を消す（斬りに 2 つは残す）。消せなければ同じ値。</summary>
    public SwingDraft Remove(int key)
    {
        var (cut, index, _) = Keys[key];
        var c = Move.Cuts![cut];
        if (c.Hand.Length <= 2)
        {
            return this;
        }

        FlowForms.HandKey[] hand = [.. c.Hand.Where((_, i) => i != index)];
        var end = hand[^1].Time;
        return With(cut, new FlowForms.Cut(hand, Trim(c.Torso, end, k => k.Time, (k, t) => k with { Time = t }), Trim(c.Hip, end, k => k.Time, (k, t) => k with { Time = t }),
            Trim(c.Legs, end, k => k.Time, (k, t) => k with { Time = t }), Trim(c.Strikes, end, k => k, (_, t) => t)));
    }

    /// <summary>打つ瞬間（いちばん近い物）を、この鍵の時刻にする。</summary>
    public SwingDraft WithStrikeAt(int key)
    {
        var (cut, index, _) = Keys[key];
        var c = Move.Cuts![cut];
        var t = c.Hand[index].Time;
        var strikes = (float[])c.Strikes.Clone();
        strikes[Array.IndexOf(strikes, strikes.MinBy(s => MathF.Abs(s - t)))] = t;
        return With(cut, c with { Strikes = [.. strikes.Distinct().Order()] });
    }

    private static T[] Trim<T>(T[] keys, float end, Func<T, float> time, Func<T, float, T> at)
    {
        T[] kept = [.. keys.Where(k => time(k) <= end)];
        return kept.Length > 0 ? kept : [at(keys[0], end)];
    }

    private static T[] Put<T>(T[] keys, T key, Func<T, float> time) =>
        [.. keys.Where(k => MathF.Abs(time(k) - time(key)) >= MinStep * 0.5f).Append(key).OrderBy(time)];

    private SwingDraft With(int cut, FlowForms.Cut value)
    {
        var cuts = (FlowForms.Cut[])Move.Cuts!.Clone();
        cuts[cut] = value;
        return OrSame(Move with { Cuts = cuts });
    }

    /// <summary>
    /// 編集の結果が技として組み立てられれば、その値。組み立てられなければ（つないだ斬りの胴の鍵が前の斬りの鍵を追い越すなど）編集しなかったことにする。
    /// 組み立ては試合と同じ <see cref="FormSwordsman.BuildFlow"/> に聞く（つなぎの決まりをここに書き写さない）。
    /// </summary>
    private SwingDraft OrSame(MoveFile move)
    {
        try
        {
            var next = From(move);
            _ = FormSwordsman.BuildFlow(WeaponKind.Katana, move);
            return next;
        }
        catch (Exception e) when (e is ArgumentException or InvalidDataException)
        {
            return this;
        }
    }

    /// <summary>斬りごとの、型の始まりからの時刻のずれ（<see cref="FlowForms.Build"/> のつなぎと同じ式）。</summary>
    private float[] Offsets()
    {
        var cuts = Move.Cuts!;
        var offsets = new float[cuts.Length];
        for (var i = 1; i < cuts.Length; i++)
        {
            offsets[i] = offsets[i - 1] + cuts[i - 1].Hand[^1].Time + Move.Gaps![i - 1] - cuts[i].Hand[0].Time;
        }

        return offsets;
    }

    private float[] Track(float[] offsets, Func<FlowForms.Cut, IEnumerable<(float Time, float[] Value)>> keys, float[] rest, float total, float time)
    {
        (float Time, float[] Value)[] all = [(0f, rest), .. Move.Cuts!.SelectMany((c, i) => keys(c).Select(k => (k.Time + offsets[i], k.Value))), (total, rest)];
        return FlowForms.Sample([.. all.Select(k => k.Time)], [.. all.Select(k => k.Value)], time);
    }
}

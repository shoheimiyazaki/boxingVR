using System.Collections.Concurrent;
using System.Numerics;
using MiniRing.Weapons;

namespace MiniRing.Motion;

/// <summary>
/// 狙いの付け方（<see cref="MotionAim"/>）の調整値。
/// </summary>
/// <param name="Gain">落ちる所と狙う所の上下・左右の差のうち、手の通り道をずらす割合（0 = ずらさない、1 = ちょうど狙う所へ）。</param>
/// <param name="Lead">ずらし始めから落ちる時までのうち、ずらしきるまでの割合（小さいほど早くずらしきる）。</param>
/// <param name="MaxShift">手の通り道をずらす上限 [腕の長さ]（これより遠い所は、別の技で狙う）。</param>
/// <param name="ForwardGain">狙う所が相手の胸より手前（腕・拳）・奥にある分を、技を出す間合いへ足す割合。</param>
/// <param name="Extend">打ちの時刻の前後で両手の通り道を前へ伸ばす量 [腕の長さ]（docs/plans/SWORD_LUNGE_PLAN.md §16、2026-12-18）。人の剣士は打ちで腕を
/// 伸ばしきって遠くへ届く。腕の届く先より前の目標は、手を引くバネが肩と胴を前へ連れていく（前へ乗る姿勢は書かない）。技の間合いにも同じだけ足す。0 なら録った通り道。</param>
/// <param name="ExtendRamp">伸ばし始めてから打ちの時刻までと、打ちの時刻から戻しきるまでの時間 [録った速さの秒]。</param>
/// <param name="Inset">狙う所を、決めた部位の位置から胸の位置へ寄せる割合（0 = 部位そのもの、1 = 胸）。首は頭と胸の間にあるので、頭を狙って 0.4〜0.7 寄せると刃が首の高さへ来る（docs/ONE_CUT.md）。</param>
public sealed record AimTuning(float Gain = 1f, float Lead = 0.6f, float MaxShift = 0.6f, float ForwardGain = 1f, float Extend = 0f, float ExtendRamp = 0.25f, float Inset = 0f)
{
    /// <summary>形の検査をして自分を返す。</summary>
    public AimTuning Validated() =>
        Gain is >= 0f and <= 1.5f && Lead is > 0.05f and <= 1f && MaxShift is >= 0f and <= 1.5f && ForwardGain is >= 0f and <= 1.5f && Extend is >= 0f and <= 1f && ExtendRamp is > 0.02f and <= 1f && Inset is >= 0f and <= 1f
            ? this
            : throw new ArgumentOutOfRangeException(nameof(Gain), "狙いの調整値が範囲の外です。");
}

/// <summary>
/// 技を相手の決めた部位へ向ける（姿勢を書くのではなく、目標の通り道を変える: 体はその通り道をバネで追う）。
/// <list type="bullet">
/// <item><b>落ちる所</b>: 技の動きから幾何で出す。剣の先がいちばん速い時より後で、物打ち（鍔から切っ先までの 8 割の所）がいちばん前へ届いた
/// フレームの物打ちの位置（体フレーム、踏み込んだ分も足す。<see cref="StrikeDrill.ReachOf"/> と同じ所）。</item>
/// <item><b>前後</b>: 技の間合いは「相手の胸が物打ちの届く所にある」距離。狙う所が胸より手前（構えた拳・前腕）なら、その分だけ遠くから出す。</item>
/// <item><b>上下・左右</b>: 落ちる所と、今の相手のその部位の位置の差だけ、両手の通り道を平行にずらす。ずらしは技の始めの 0 から、落ちる時の少し前に
/// ずらしきるまで滑らかに増やす（構えから跳ばない）。剣の向きと刃筋はそのまま。</item>
/// </list>
/// 相手の姿勢（屈む・反る・構えを上げる）が違えば部位の位置が違うので、同じ技でも違う通り道になる。
/// </summary>
public static class MotionAim
{
    /// <summary>狙える部位（入力元が見える相手の体の位置から決まる所）。</summary>
    public static IReadOnlyList<BodyPartKind> Targets { get; } = [BodyPartKind.Head, BodyPartKind.Chest, BodyPartKind.Pelvis, BodyPartKind.UpperArm, BodyPartKind.Forearm, BodyPartKind.Thigh, BodyPartKind.Shin];

    private static readonly ConcurrentDictionary<(MotionTechnique, float), (Vector3 Point, int Frame, float EndX)> Landings = new();

    /// <summary>
    /// 技が落ちる所（体フレーム、腕の長さを 1 とした値。踏み込んだ分の前進を Z に足す）と、そのフレームの番号。
    /// </summary>
    public static (Vector3 Point, int Frame) Landing(MotionTechnique technique, float armReach)
    {
        ArgumentNullException.ThrowIfNull(technique);
        var landing = Landings.GetOrAdd((technique, armReach), key => Compute(key.Item1, key.Item2));
        return (landing.Point, landing.Frame);
    }

    /// <summary>この型で最も速く前へ出る端（戻しを除く）。間合いと狙いで同じ端を使う。</summary>
    public static float StrikingEndX(MotionTechnique technique, float armReach) =>
        Landings.GetOrAdd((technique, armReach), key => Compute(key.Item1, key.Item2)).EndX;

    private static readonly ConcurrentDictionary<(MotionTechnique, float), ReachCurve> Curves = new();

    /// <summary>
    /// 技の届きの時間の表（<see cref="ReachCurve"/>）: 踏み込みの積み上げと、打ちごとの時刻・物打ちの届き。打ちは型の的を通る時刻（<see cref="SwordMotion.Strikes"/>）だけから作る（1 つの的に 1 打）。
    /// 届きは <see cref="Landing"/> と同じ測り方: 同じ打つ端（<see cref="StrikingEndX"/>）の物打ちが、その打ちの窓（的を通る時刻の前後の、的を通ってから打ちを測る時間。
    /// 隣の打ちとの中ほどで切る）の中でいちばん前へ届いたフレームの届き（踏み込みを足す）。単独の斬りでは <see cref="Landing"/> の所と同じになる。
    /// 的を通る時刻の無い型（手作り・記録の型）は、<see cref="Landing"/> の 1 打だけ。
    /// </summary>
    public static ReachCurve Curve(MotionTechnique technique, float armReach)
    {
        ArgumentNullException.ThrowIfNull(technique);
        return Curves.GetOrAdd((technique, armReach), key => ComputeCurve(key.Item1, key.Item2));
    }

    private static ReachCurve ComputeCurve(MotionTechnique technique, float armReach)
    {
        var frames = technique.Motion.Frames;
        var dt = technique.Motion.FrameTime;
        var advance = Advance(frames, dt);
        var keys = technique.Motion.Strikes ?? [];
        if (keys.Count == 0)
        {
            var (point, frame) = Landing(technique, armReach);
            return new ReachCurve(advance, dt, [(frame * dt, point.Z)]);
        }

        var tipX = StrikingEndX(technique, armReach);
        var monouchi = MonouchiOf(technique.Weapon, tipX, armReach);
        var tip = (tipX - Weapon.GripOf(technique.Weapon).X) / armReach;
        float Reach(int i) => (frames[i].Right + (frames[i].Blade * monouchi)).Z + advance[i];
        Vector3 Tip(int i) => frames[i].Right + (frames[i].Blade * tip) + new Vector3(0f, 0f, advance[i]);
        float Speed(int i) => i > 0 ? Vector3.Distance(Tip(i), Tip(i - 1)) / dt : 0f;

        // 打ちの窓の幅: 型の時計での「的を通ってから打ちを測る時間」（StrikeUntil − 最後の的の時刻。教育の Tempo で縮んだ時計でも同じフレーム数）。
        var window = technique.Motion.StrikeUntil is { } until ? until - keys.Max() : FlowForms.StrikeWindowAfter;
        var span = Math.Max(1, (int)MathF.Round(window / dt));
        var at = keys.Select(time => Math.Clamp((int)MathF.Round(time / dt), 0, frames.Count - 1)).Distinct().Order().ToArray();
        var strikes = new List<(float Time, float Reach)>(at.Length);
        for (var s = 0; s < at.Length; s++)
        {
            // 打ち s の窓: 的を通る時刻の前後 span フレーム（隣の打ちとの中ほどで切る）。Landing と同じく、窓の中で打つ端がいちばん速い時より後で、
            // 物打ちがいちばん前へ届いたフレーム（構えで前へ向けた剣の届きを打ちと取り違えない）。
            var from = Math.Max(at[s] - span, s > 0 ? ((at[s - 1] + at[s]) / 2) + 1 : 0);
            var to = Math.Min(at[s] + span, s < at.Length - 1 ? (at[s] + at[s + 1]) / 2 : frames.Count - 1);
            var peak = from;
            for (var i = from; i <= to; i++)
            {
                peak = Speed(i) > Speed(peak) ? i : peak;
            }

            var best = peak;
            for (var i = peak; i <= to; i++)
            {
                best = Reach(i) > Reach(best) ? i : best;
            }

            strikes.Add((best * dt, Reach(best)));
        }

        return new ReachCurve(advance, dt, strikes);
    }

    /// <summary>型の始めからの踏み込みの積み上げ（フレームごと、腰の前への速さ × 時間の和。腕の長さ単位）。</summary>
    private static float[] Advance(IReadOnlyList<MotionFrame> frames, float dt)
    {
        var advance = new float[frames.Count];
        for (var i = 0; i < frames.Count; i++)
        {
            advance[i] = (i > 0 ? advance[i - 1] : 0f) + (frames[i].Velocity.Z * dt);
        }

        return advance;
    }

    /// <summary>鍔の、握りの上の端からの距離 [m]（鍔の厚みの分。物打ちの位置を鍔から測る）。</summary>
    private const float GuardOffset = 0.0338f;

    /// <summary>物打ちの位置: 鍔から打つ端までのこの割合の所（切っ先から 2 割の所）。</summary>
    private const float MonouchiShare = 0.8f;

    /// <summary>
    /// 握り（右手）から、打つ端 <paramref name="tipX"/>（武器のローカル X [m]）の側の物打ちまでの剣の向きに沿った長さ [腕の長さ]。
    /// 打つ端が握りより手前（柄頭）なら、その端そのもの（負）。<see cref="Landing"/> と <see cref="Curve"/> が同じ所を測る。
    /// </summary>
    private static float MonouchiOf(WeaponKind weapon, float tipX, float armReach)
    {
        var top = Weapon.GripOf(weapon);
        var guardX = top.X + GuardOffset;
        return (tipX < top.X ? tipX - top.X : (guardX - top.X) + (MonouchiShare * (tipX - guardX))) / armReach;
    }

    private static (Vector3 Point, int Frame, float EndX) Compute(MotionTechnique technique, float armReach)
    {
        var top = Weapon.GripOf(technique.Weapon);
        var frames = technique.Motion.Frames;
        var dt = technique.Motion.FrameTime;
        var advance = Advance(frames, dt);

        var until = Math.Clamp((int)((technique.Motion.StrikeUntil ?? technique.Motion.Duration) / dt), 1, frames.Count - 1);
        var chosen = (Point: Vector3.Zero, Frame: 0, EndX: Weapon.TipOf(technique.Weapon).X);
        var fastest = float.MinValue;
        foreach (var tipX in Weapon.StrikeEndsX(technique.Weapon))
        {
            var tip = (tipX - top.X) / armReach;
            var monouchi = MonouchiOf(technique.Weapon, tipX, armReach);
            var speed = new float[until + 1];
            var forward = 0f;
            for (var i = 1; i <= until; i++)
            {
                Vector3 Tip(int k) => frames[k].Right + (frames[k].Blade * tip) + new Vector3(0f, 0f, advance[k]);
                speed[i] = Vector3.Distance(Tip(i), Tip(i - 1)) / dt;
                // 手より前を向いた端の打ち出しを見る。後ろを向く切っ先の並進を柄頭の打ちと取り違えない。
                if (frames[i].Blade.Z * tip >= 0f)
                {
                    forward = MathF.Max(forward, (Tip(i).Z - Tip(i - 1).Z) / dt);
                }
            }

            var peak = Array.IndexOf(speed, speed.Max());
            var best = peak;
            var reach = float.MinValue;
            for (var i = peak; i <= until; i++)
            {
                var z = (frames[i].Right + (frames[i].Blade * monouchi)).Z + advance[i];
                if (z > reach)
                {
                    reach = z;
                    best = i;
                }
            }

            if (forward > fastest)
            {
                fastest = forward;
                chosen = (frames[best].Right + (frames[best].Blade * monouchi) + new Vector3(0f, 0f, advance[best]), best, tipX);
            }
        }

        return chosen;
    }

    /// <summary>
    /// 相手の部位 <paramref name="part"/> の今の位置（ワールド）。頭・胸・腰はそのまま、上腕は肩、前腕は手首（小手）。
    /// 左右は、こちらの右手（剣の側）に近い方の腕。脚は見える腰の下へ腕長で比例した腿・すねの高さを使う近似。
    /// </summary>
    public static Vector3 TargetPoint(in FighterSense sense, BodyPartKind part)
    {
        var body = sense.OpponentBody;
        var pelvis = body.Pelvis == default ? sense.OpponentChest - new Vector3(0f, 0.7f * sense.ArmReach, 0f) : body.Pelvis;
        switch (part)
        {
            case BodyPartKind.Head:
                return sense.OpponentHead;
            case BodyPartKind.Pelvis:
                return pelvis;
            case BodyPartKind.Thigh:
                return pelvis - new Vector3(0f, 0.35f * sense.ArmReach, 0f);
            case BodyPartKind.Shin:
                return pelvis - new Vector3(0f, 1f * sense.ArmReach, 0f);
            case BodyPartKind.UpperArm:
            case BodyPartKind.Forearm:
                var mine = sense.Self.LocalToWorld(new Vector3(-0.3f * sense.ArmReach, 0f, 0f)); // 右手の側（体フレームの −X）
                var (shoulder, fist) = Arm(sense, Hand.Left);
                var (shoulder2, fist2) = Arm(sense, Hand.Right);
                if (Vector3.DistanceSquared(fist2, mine) < Vector3.DistanceSquared(fist, mine))
                {
                    (shoulder, fist) = (shoulder2, fist2);
                }

                return part == BodyPartKind.UpperArm ? shoulder : fist;
            default:
                return sense.OpponentChest;
        }
    }

    /// <summary>部位 <paramref name="part"/> の位置を、胸へ <paramref name="inset"/> の割合だけ寄せた所（<see cref="AimTuning.Inset"/>。0 なら部位の位置そのもの）。</summary>
    public static Vector3 TargetPoint(in FighterSense sense, BodyPartKind part, float inset)
    {
        var at = TargetPoint(sense, part);
        return inset == 0f ? at : Vector3.Lerp(at, sense.OpponentChest, inset);
    }

    private static (Vector3 Shoulder, Vector3 Fist) Arm(in FighterSense sense, Hand hand)
    {
        var shoulder = sense.OpponentBody.Pelvis == default ? sense.OpponentChest : sense.OpponentBody.Shoulder(hand);
        var fist = sense.Opponent(hand).Position;
        return (shoulder, fist == default ? shoulder : fist);
    }

    /// <summary>
    /// 狙う所が相手の胸より手前にある分（胸と胸を結ぶ向きの距離 [m]。奥なら負）: 技はこの分だけ遠くから出す。
    /// </summary>
    public static float ForwardOffset(in FighterSense sense, Vector3 target, Vector3 face)
    {
        var chest = Vector3.Dot(sense.OpponentChest - sense.Self.Origin, face);
        var aimed = Vector3.Dot(target - sense.Self.Origin, face);
        return chest - aimed;
    }

    /// <summary>
    /// 技 <paramref name="technique"/> の両手の通り道を、打ちの時刻（<see cref="SwordMotion.Strikes"/>）の前後 <paramref name="ramp"/> の間だけ前（体フレームの +Z）へ
    /// <paramref name="extend"/> [腕の長さ] まで伸ばした技（打ちの時刻で最大、滑らかに出し入れ）。打ちの時刻の無い型・蹴りの型はそのまま。
    /// </summary>
    public static MotionTechnique Extended(MotionTechnique technique, float extend, float ramp)
    {
        ArgumentNullException.ThrowIfNull(technique);
        if (extend <= 0f || technique.Motion.Kick is not null || technique.Motion.Strikes is not { Count: > 0 } strikes)
        {
            return technique;
        }

        var motion = technique.Motion;
        var frames = new MotionFrame[motion.Frames.Count];
        for (var i = 0; i < frames.Length; i++)
        {
            var t = i * motion.FrameTime;
            var w = 0f;
            foreach (var at in strikes)
            {
                var x = 1f - Math.Clamp(MathF.Abs(t - at) / ramp, 0f, 1f);
                w = MathF.Max(w, x * x * (3f - (2f * x)));
            }

            var f = motion.Frames[i];
            var forward = new Vector3(0f, 0f, extend * w);
            frames[i] = f with { Right = f.Right + forward, Left = f.Left + forward };
        }

        return technique with { Motion = motion with { Frames = frames } };
    }

    /// <summary>
    /// 技 <paramref name="technique"/> の両手の通り道を、落ちる所が <paramref name="targetLocal"/>（体フレーム、腕の長さ単位）の上下・左右に来るよう
    /// ずらした技（前後は間合いで合わせるので、ずらさない）。
    /// </summary>
    public static MotionTechnique Aimed(MotionTechnique technique, Vector3 targetLocal, float armReach, AimTuning tuning)
    {
        ArgumentNullException.ThrowIfNull(technique);
        ArgumentNullException.ThrowIfNull(tuning);
        var (point, frame) = Landing(technique, armReach);
        var shift = new Vector3(targetLocal.X - point.X, targetLocal.Y - point.Y, 0f) * tuning.Gain;
        if (shift.Length() > tuning.MaxShift)
        {
            shift = Vector3.Normalize(shift) * tuning.MaxShift;
        }

        if (shift.LengthSquared() < 1e-8f || technique.Motion.Kick is not null)
        {
            return technique;
        }

        var frames = technique.Motion.Frames;
        var full = Math.Max(1, (int)MathF.Round(frame * tuning.Lead));
        var aimed = new MotionFrame[frames.Count];
        for (var i = 0; i < frames.Count; i++)
        {
            var x = Math.Clamp((float)i / full, 0f, 1f);
            var w = x * x * (3f - (2f * x));
            var f = frames[i];
            aimed[i] = f with { Right = f.Right + (shift * w), Left = f.Left + (shift * w) };
        }

        return technique with { Motion = technique.Motion with { Frames = aimed } };
    }
}

/// <summary>
/// 技の届きの時間の表（<see cref="MotionAim.Curve"/>。体フレーム、腕の長さを 1 とした値）。
/// </summary>
/// <param name="Advance">フレームごとの、型の始めからの踏み込みの積み上げ（前 +Z）。</param>
/// <param name="FrameTime">フレームの間隔 [録った速さの秒]。</param>
/// <param name="Strikes">打ちごとの時刻 [録った速さの秒] と、その時の物打ちの前への届き（型の始めの体の位置から、踏み込みを足した値）。時刻の順。</param>
public sealed record ReachCurve(float[] Advance, float FrameTime, IReadOnlyList<(float Time, float Reach)> Strikes)
{
    /// <summary>
    /// 型の時刻 <paramref name="time"/> の体の位置から見て、次の打ちが物打ちで届く前への距離 [腕の長さ]。打ちが残っていなければ null。
    /// </summary>
    public float? Next(float time)
    {
        foreach (var (at, reach) in Strikes)
        {
            if (at > time)
            {
                var k = Math.Clamp((int)(time / FrameTime), 0, Advance.Length - 1);
                return reach - Advance[k];
            }
        }

        return null;
    }
}

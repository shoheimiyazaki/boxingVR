using System.Numerics;
using MiniRing.Motion;

namespace MiniRing.Bots;

/// <summary>守りの組み立て方（ドリル <c>guardlab</c> で比べるため）。</summary>
public enum DefenseMode
{
    /// <summary>はじめの守り: 剣先だけを読み、受け（剣を剣先の動きに直角に横たえる）か外し（下がって横へ）を乱数で選ぶ。</summary>
    Legacy,

    /// <summary>受け流すだけ（足は止めたまま。<see cref="WeaponDefense.Parry"/>）。</summary>
    Parry,

    /// <summary>足と頭で外すだけ（<see cref="WeaponDefense.BestStep"/>）。</summary>
    Step,

    /// <summary>受け流しながら、足と頭でも外す。</summary>
    ParryAndStep,
}

/// <summary>
/// 相手の武器の線の今の見え方（ワールド）: 握りから先までの点と、その速度。武器は 1 本の硬い物なので、線の上の点の速度は握りと先の速度を
/// 線形に補った値でちょうど合う（剛体の速度 v + ω × r は位置について線形）。拳は長さ 0 の線（握り = 先）。
/// </summary>
/// <param name="Hilt">握り（手）の位置。</param>
/// <param name="Tip">先の位置。</param>
/// <param name="HiltVelocity">握りの速度。</param>
/// <param name="TipVelocity">先の速度。</param>
/// <param name="Shoulder">その手の肩（線の点はここから腕の長さ + 握りからの距離より先へは届かない）。</param>
/// <param name="ArmLimit">肩から握りまでが届く長さ [m]。</param>
/// <param name="BodyVelocity">相手の胴の速度（歩いているだけの動きを、振りと見分けるため）。</param>
public readonly record struct WeaponLine(Vector3 Hilt, Vector3 Tip, Vector3 HiltVelocity, Vector3 TipVelocity, Vector3 Shoulder, float ArmLimit, Vector3 BodyVelocity)
{
    /// <summary>握りから先までの長さ [m]。</summary>
    public float Length => Vector3.Distance(Hilt, Tip);

    /// <summary>線の上の点（0 = 握り、1 = 先）。</summary>
    public Vector3 At(float s) => Vector3.Lerp(Hilt, Tip, s);

    /// <summary>線の上の点の速度。</summary>
    public Vector3 VelocityAt(float s) => Vector3.Lerp(HiltVelocity, TipVelocity, s);

    /// <summary>その点が肩から届く長さ [m]（腕の長さ + 握りからの距離）。</summary>
    public float LimitAt(float s) => ArmLimit + (s * Length);

    /// <summary>弧で読むときの、肩まわりの回りの上限 [rad]。振りは肩の可動域で止まるので、直線の読みのように行き過ぎない（約 90°）。</summary>
    public const float MaxArcAngle = 1.6f;

    /// <summary>
    /// 線の上の点（<paramref name="s"/>）の <paramref name="tau"/> 秒後の位置。<paramref name="arc"/> が false なら今の速度のまま進める（直線）。
    /// true なら、相手の振りは肩を中心にした弧なので、胴の動きを引いた速度から肩まわりの角速度 ω = r × v / |r|² を求め、肩からの距離を保ったまま
    /// 回し（<see cref="MaxArcAngle"/> まで）、胴の動きの分だけ運ぶ。肩へ向かう・離れる動き（突き）は ω が 0 で直線のまま。
    /// </summary>
    public Vector3 Predict(float s, float tau, bool arc)
    {
        var p0 = At(s);
        var v = VelocityAt(s);
        if (!arc || !TryArc(p0, v, out var axis, out var omega))
        {
            return p0 + (v * tau);
        }

        var theta = MathF.Min(omega * tau, MaxArcAngle);
        return Shoulder + (BodyVelocity * tau) + Rotate(p0 - Shoulder, axis, theta);
    }

    /// <summary><see cref="Predict"/> の <paramref name="tau"/> 秒後の速度（弧なら回った後の向き。回りの上限に達したら胴の速度だけ）。</summary>
    public Vector3 PredictVelocity(float s, float tau, bool arc)
    {
        var p0 = At(s);
        var v = VelocityAt(s);
        if (!arc || !TryArc(p0, v, out var axis, out var omega))
        {
            return v;
        }

        return omega * tau >= MaxArcAngle ? BodyVelocity : BodyVelocity + (Vector3.Cross(axis, Rotate(p0 - Shoulder, axis, omega * tau)) * omega);
    }

    private static Vector3 Rotate(Vector3 r, Vector3 axis, float theta) =>
        (r * MathF.Cos(theta)) + (Vector3.Cross(axis, r) * MathF.Sin(theta)) + (axis * Vector3.Dot(axis, r) * (1f - MathF.Cos(theta)));

    private bool TryArc(Vector3 p0, Vector3 v, out Vector3 axis, out float omega)
    {
        var r = p0 - Shoulder;
        var r2 = r.LengthSquared();
        var w = r2 > 1e-8f ? Vector3.Cross(r, v - BodyVelocity) / r2 : default;
        omega = w.Length();
        axis = omega > 1e-4f ? w / omega : default;
        return omega > 1e-4f;
    }

    /// <summary>振っている速さ: 胴の動きを差し引いた、いちばん速い点（先か握り）の速さ [m/s]。</summary>
    public float SwingSpeed => MathF.Max((TipVelocity - BodyVelocity).Length(), (HiltVelocity - BodyVelocity).Length());
}

/// <summary>見込みの読み（<see cref="WeaponDefense.ReadGuess"/>）の答え。</summary>
/// <param name="Earliest">今から振られたらいちばん早く着く見込みの打ち（届く範囲の外なら null）。</param>
/// <param name="Escape">その打ちの線の届く範囲の外へ、止まった所から歩いて出る時間 [s]。</param>
/// <param name="Guard">出る前に着く見込みの打ちのうち、いちばん早いもの（無ければ null）。</param>
public readonly record struct GuessReading(WeaponThreat? Earliest, float Escape, WeaponThreat? Guard)
{
    /// <summary>いちばん早い見込みの打ちが着くまでの時間 [s]（無ければ +∞）。</summary>
    public float Arrival => Earliest?.Time ?? float.PositiveInfinity;
}

/// <summary>読んだ脅威: 武器の線のどこか（<paramref name="Along"/>）が <paramref name="Time"/> 秒後に体の線へ近づく所と、その時の速度。</summary>
/// <param name="Point">近づく所（ワールド）。</param>
/// <param name="Velocity">その点の速度。</param>
/// <param name="Time">そこまでの時間 [s]。</param>
/// <param name="BodyPoint">体の線（頭から腰）のうち、いちばん近い所。</param>
/// <param name="Along">武器の線のどこか（0 = 握り、1 = 先）。</param>
/// <param name="Line">その武器の線。</param>
/// <param name="Arc">肩まわりの弧で読んだ脅威か（<see cref="WeaponLine.Predict"/>）。迎える所の見積もりも同じ読み方にそろえる。</param>
/// <param name="Form">型の続きから読んだ打ち（<see cref="FormForecast"/>）。あれば、いちばん先にこの読みを使う。</param>
/// <param name="Swing">予備動作から読んだ打ち（<see cref="SwingForecast"/>）。あれば、迎える所・来る線の見積もりはこの軌道で読む。</param>
public readonly record struct WeaponThreat(Vector3 Point, Vector3 Velocity, float Time, Vector3 BodyPoint, float Along, WeaponLine Line, bool Arc = false, SwingForecast? Swing = null, FormForecast? Form = null)
{
    /// <summary>来る線の上の点（<paramref name="s"/>: 0 = 握り、1 = 先）の <paramref name="tau"/> 秒後の位置。読んだのと同じ読み方（予備動作の軌道・弧・直線）で。</summary>
    public Vector3 PointAt(float s, float tau) => Form is { } form ? form.At(s, tau) : Swing is { } swing ? swing.At(s, tau) : Line.Predict(s, tau, Arc);
}

/// <summary>
/// 予備動作（振りかぶり・引き）から読む打ちの軌道。重い・慣性の大きい物は向きをすぐには変えられないので、体から離れていく武器は
/// (1) 今の動きのまま一様に減速して止まり（振りかぶりの頂き）、(2) そこから相手（自分）の体へ、肩を中心に回りながら腕を伸ばして一様に加速して来る、と読む。
/// 振りの面は、頂きの先の向きと狙われる所（自分の体の線のうち、頂きからの回りが小さく、今の回りの面に近い所）が張る面（肩を通る）。
/// 頂きの向きと狙われる所が肩から見て同じ向きなら、回らずに腕を伸ばすだけの突き。武器の種類・技の名前は見ない（線と速さと体の位置だけ）。
/// 打ちの速さ <see cref="SwordDefense.StrikeSpeed"/> は「止まった頂きから一様に加速して着く時の先の速さ」の読み（教育の値）。
/// </summary>
/// <param name="Pivot">回る中心（相手の肩、今の位置）。</param>
/// <param name="Hilt">今の握り。</param>
/// <param name="Tip">今の先。</param>
/// <param name="HiltTop">頂きの握り。</param>
/// <param name="TipTop">頂きの先。</param>
/// <param name="Axis">振りの面の法線（回る向き、単位）。突きなら 0。</param>
/// <param name="Turn">頂きから狙われる所まで回る角 [rad]。</param>
/// <param name="Extend">腕を伸ばして握りが肩から遠ざかる割合（頂きの握りの肩からの距離に対する増し分）。</param>
/// <param name="TopTime">頂きまでの時間 [s]。</param>
/// <param name="StrikeTime">頂きから狙われる所までの時間 [s]。</param>
/// <param name="BodyVelocity">相手の胴の速度（肩ごと運ぶ）。</param>
public readonly record struct SwingForecast(Vector3 Pivot, Vector3 Hilt, Vector3 Tip, Vector3 HiltTop, Vector3 TipTop, Vector3 Axis, float Turn, float Extend, float TopTime, float StrikeTime,
    Vector3 BodyVelocity)
{
    /// <summary>振り抜く回りの上限 [rad]（狙われる所を過ぎても肩の可動域の内で回り続ける。<see cref="WeaponLine.MaxArcAngle"/> と同じ考え）。</summary>
    private const float FollowThrough = 0.6f;

    /// <summary>着くまでの時間 [s]。</summary>
    public float Arrival => TopTime + StrikeTime;

    /// <summary>線の上の点（0 = 握り、1 = 先）の <paramref name="tau"/> 秒後の位置。</summary>
    public Vector3 At(float s, float tau)
    {
        var drift = BodyVelocity * tau;
        if (tau < TopTime)
        {
            // 一様な減速: 進む割合は 1 − (1 − t/T)²。
            var f = 1f - ((1f - (tau / TopTime)) * (1f - (tau / TopTime)));
            return Vector3.Lerp(Vector3.Lerp(Hilt, Tip, s), Vector3.Lerp(HiltTop, TipTop, s), f) + drift;
        }

        var t = (tau - TopTime) / MathF.Max(1e-4f, StrikeTime);
        // 一様な加速で着き（割合 t²）、その先は着いた時の速さのまま振り抜く（割合 1 + 2(t − 1)）。
        var u = t < 1f ? t * t : 1f + (2f * (t - 1f));
        var hilt = (HiltTop - Pivot) * (1f + (Extend * MathF.Min(1f, u)));
        var point = hilt + ((TipTop - HiltTop) * s);
        if (Turn > 1e-4f)
        {
            point = Rotate(point, Axis, MathF.Min(u * Turn, Turn + FollowThrough));
        }

        return Pivot + drift + point;
    }

    /// <summary>線の上の点の <paramref name="tau"/> 秒後の速度（位置の差から）。</summary>
    public Vector3 VelocityAt(float s, float tau)
    {
        const float h = 1f / 240f;
        return (At(s, tau + h) - At(s, MathF.Max(0f, tau - h))) / (tau + h - MathF.Max(0f, tau - h));
    }

    private static Vector3 Rotate(Vector3 r, Vector3 axis, float theta) =>
        (r * MathF.Cos(theta)) + (Vector3.Cross(axis, r) * MathF.Sin(theta)) + (axis * Vector3.Dot(axis, r) * (1f - MathF.Cos(theta)));

    /// <summary>体の線の上で狙われる所を探す刻みの数。</summary>
    private const int TargetSamples = 9;

    /// <summary>
    /// 体から離れていく線（予備動作）の打ちを読む。<paramref name="strikeSpeed"/> は着く時の先の速さ [m/s]。止まれない（速さが 0）・
    /// 打ちの速さが無いなら null。頂きまでの減速と、頂きからの加速は同じ大きさ（同じ腕が引いて、同じ腕が振る）: a = V² / (2L)、L は頂きから着くまでの先の道のり。
    /// 頂きは a に、a は頂きからの道のりに依るので、3 回つり合わせる。
    /// </summary>
    public static SwingForecast? Read(in WeaponLine line, Vector3 top, Vector3 bottom, float strikeSpeed)
    {
        var tipVelocity = line.TipVelocity - line.BodyVelocity;
        var speed = MathF.Max(tipVelocity.Length(), (line.HiltVelocity - line.BodyVelocity).Length());
        if (strikeSpeed <= 0f)
        {
            return null;
        }

        var pivot = line.Shoulder;
        var hiltNow = line.Hilt - pivot;
        var spin = hiltNow.LengthSquared() > 1e-8f ? Vector3.Cross(hiltNow, line.HiltVelocity - line.BodyVelocity) : default;
        var tipNow = line.Tip - pivot;
        var tipSpin = tipNow.LengthSquared() > 1e-8f ? Vector3.Cross(tipNow, tipVelocity) : default;
        // 今の回りの面の法線（先の回りが見えればそれ、拳のように長さが無ければ握りの回り）。
        var windupAxis = tipSpin.LengthSquared() > spin.LengthSquared() ? tipSpin : spin;
        windupAxis = windupAxis.LengthSquared() > 1e-10f ? Vector3.Normalize(windupAxis) : default;
        var path = MathF.Max(0.05f, Vector3.Distance(line.Tip, WeaponDefense.ClosestOnSegment(line.Tip, top, bottom)));
        SwingForecast? result = null;
        for (var iteration = 0; iteration < 3; iteration++)
        {
            var accel = strikeSpeed * strikeSpeed / (2f * path);
            var topTime = speed / accel;
            var hiltTop = line.Predict(0f, topTime / 2f, arc: true) - (line.BodyVelocity * (topTime / 2f));
            var tipTop = line.Predict(1f, topTime / 2f, arc: true) - (line.BodyVelocity * (topTime / 2f));
            var reachTip = tipTop - pivot;
            if (reachTip.LengthSquared() < 1e-8f)
            {
                return null;
            }

            var reachDir = Vector3.Normalize(reachTip);
            var bestScore = float.MaxValue;
            var target = Vector3.Zero;
            for (var i = 0; i < TargetSamples; i++)
            {
                var x = Vector3.Lerp(top, bottom, i / (float)(TargetSamples - 1)) - pivot;
                if (x.LengthSquared() < 1e-8f)
                {
                    continue;
                }

                var dir = Vector3.Normalize(x);
                var turn = MathF.Acos(Math.Clamp(Vector3.Dot(reachDir, dir), -1f, 1f));
                var outOfPlane = windupAxis == default ? 0f : MathF.Asin(Math.Clamp(MathF.Abs(Vector3.Dot(windupAxis, dir)), 0f, 1f));
                var score = turn + outOfPlane;
                if (score < bestScore)
                {
                    bestScore = score;
                    target = x;
                }
            }

            var targetDir = Vector3.Normalize(target);
            var normal = Vector3.Cross(reachDir, targetDir);
            var sin = normal.Length();
            var angle = MathF.Atan2(sin, Vector3.Dot(reachDir, targetDir));
            var axis = sin > 1e-4f ? normal / sin : default;
            angle = sin > 1e-4f ? angle : 0f;
            var hiltRadius = (hiltTop - pivot).Length();
            var extend = hiltRadius > 1e-4f ? MathF.Max(0f, (line.ArmLimit / hiltRadius) - 1f) : 0f;
            path = MathF.Max(0.05f, MathF.Sqrt((angle * reachTip.Length() * angle * reachTip.Length()) + (extend * hiltRadius * extend * hiltRadius)));
            result = new SwingForecast(pivot, line.Hilt, line.Tip, hiltTop, tipTop, axis, angle, extend, topTime, 2f * path / strikeSpeed, line.BodyVelocity);
        }

        return result;
    }
}

/// <summary>
/// 武器を選ばない守り。相手の武器（剣・棍棒・バット・これから足す武器、拳も）を「握りから先までの硬い線」として読むので、
/// 武器の種類で分けずに同じ式で守れる。3 つの動作に分ける:
/// <list type="number">
/// <item><b>読み</b>（<see cref="Read"/>）: 線の上の点を、それぞれの今の速度のまま進めて、体の線（頭から腰）へ近づく初めての所と時を求める。
/// 先だけでなく線の全体を見るので、棍棒の中ほど・刀の鍔元・横に振った柄が当たる場合も読める。</item>
/// <item><b>受け流し</b>（<see cref="Parry"/>）: 来る線の通り道へ、自分の刀を横たえる。刀の面の向き（押し返す力の向き）を、来る向きの真逆から
/// 体の外側へ <see cref="SwordDefense.Deflect"/> だけ傾けるので、止めるのでなく軌道をそらす（重い武器でも、力の向きを変える分しか要らない）。</item>
/// <item><b>足と頭で外す</b>（<see cref="BestStep"/>）: 動き方の候補（8 方向の足と止まる × 頭をそのまま・沈める・引く）ごとに、体の線を動かして
/// 振られている武器の届く範囲（肩からの球）にいちばん残らない動き方を選ぶ（同じなら、当たる点の速さの 2 乗が小さく、離れる距離が大きい方）。</item>
/// </list>
/// 結果は武器の形と速さ・自分の体の位置から連続に出る（「突きなら横へ」「横振りなら屈む」のような分岐は書かない）。
/// </summary>
public static class WeaponDefense
{
    /// <summary>線の上で見る点の数（握りから先まで等分）。</summary>
    private const int LineSamples = 5;

    /// <summary>読む時間を分ける数（速い拳 5 m/s でも 1 つの刻みで 4.4 cm しか進まず、体の線の近く（数 cm の幅）を飛び越さない）。</summary>
    private const int TimeSamples = 48;

    /// <summary>頭の動きの候補（そのまま・沈める <see cref="GuardPosture.Crouched"/>・引く <see cref="GuardPosture.Leaning"/>）[腕の長さ]。</summary>
    public static IReadOnlyList<Vector3> HeadMoves { get; } = [Vector3.Zero, GuardPosture.Crouched.Head, GuardPosture.Leaning.Head];

    /// <summary>肩から拳までが届く長さ [腕の長さ]（肩の回り込みを含む。相手の届く距離の読みはみなこれを使う）。</summary>
    public const float ShoulderReach = 1.15f;

    /// <summary>相手の武器（握っていれば）と、<paramref name="watchFists"/> なら両の拳を、武器の線として並べる。</summary>
    /// <remarks><c>point</c> が true なら、武器の線は握りから切っ先（握りから遠い端、<see cref="BladeSense.Point"/>）まで。false は旧: 速く動いている端まで（振り出しでは柄頭になり、刃が見えなくなる）。</remarks>
    public static IReadOnlyList<WeaponLine> Lines(in FighterSense sense, bool watchFists, bool point = false)
    {
        var reach = sense.ArmReach;
        var arm = ShoulderReach * reach;
        var body = sense.OpponentBody;
        var hasBody = body.Pelvis != default;
        var chest = sense.OpponentChest;
        var lines = new List<WeaponLine>(3);
        Vector3 ShoulderNear(Vector3 p) =>
            !hasBody ? chest
            : Vector3.DistanceSquared(p, body.LeftShoulder) < Vector3.DistanceSquared(p, body.RightShoulder) ? body.LeftShoulder : body.RightShoulder;

        var blade = sense.OpponentBlade;
        if (blade.Present)
        {
            // 握りの速度は、握りにいちばん近い相手の拳の速度。
            var hand = Vector3.DistanceSquared(sense.OpponentLeft.Position, blade.Hilt) < Vector3.DistanceSquared(sense.OpponentRight.Position, blade.Hilt)
                ? sense.OpponentLeft
                : sense.OpponentRight;
            var (end, endVelocity) = point && blade.Point is { } far ? (far, blade.PointVelocity) : (blade.Tip, blade.TipVelocity);
            lines.Add(new WeaponLine(blade.Hilt, end, hand.Velocity, endVelocity, ShoulderNear(blade.Hilt), arm, sense.OpponentVelocity));
        }

        if (sense.OpponentOffBlade is { Present: true } second)
        {
            // 二刀流の左手の武器も、同じ読みの線（握りの速度は左手の拳）。
            var (end, endVelocity) = point && second.Point is { } far ? (far, second.PointVelocity) : (second.Tip, second.TipVelocity);
            lines.Add(new WeaponLine(second.Hilt, end, sense.OpponentLeft.Velocity, endVelocity, ShoulderNear(second.Hilt), arm, sense.OpponentVelocity));
        }

        if (watchFists)
        {
            foreach (var fist in new[] { sense.OpponentLeft, sense.OpponentRight })
            {
                if (fist.Position != default)
                {
                    lines.Add(new WeaponLine(fist.Position, fist.Position, fist.Velocity, fist.Velocity, ShoulderNear(fist.Position), arm, sense.OpponentVelocity));
                }
            }
        }

        return lines;
    }

    /// <summary>自分の体の線（頭から腰）。</summary>
    public static (Vector3 Top, Vector3 Bottom) BodyLine(in FighterSense sense)
    {
        var reach = sense.ArmReach;
        var top = sense.SelfHead == default ? sense.Self.Origin + new Vector3(0f, 0.4f * reach, 0f) : sense.SelfHead;
        return (top, sense.Self.Origin - new Vector3(0f, 1.2f * reach, 0f));
    }

    /// <summary>頭・胴の半分の太さ [腕の長さ]（基準の体で頭 0.10 m・胴 0.15 m、腕 0.58 m）。</summary>
    private const float BodyHalfWidth = 0.25f;

    /// <summary>
    /// 型の続き（<paramref name="cue"/>）から来る打ちを読む: <paramref name="horizon"/> 秒先まで刃を進め、体の太さ（<see cref="BodyHalfWidth"/>）まで入る
    /// 初めての所（構えた刃が近くにあるだけの <see cref="SwordDefense.Margin"/> の内は打ちでない。その時の刃が <see cref="SwordDefense.ThreatSpeed"/> より速いものだけ）。無ければ null。
    /// </summary>
    public static WeaponThreat? ReadForm(in FighterSense sense, in WeaponLine line, FormCue cue, SwordDefense defense, float horizon)
    {
        ArgumentNullException.ThrowIfNull(defense);
        var reach = sense.ArmReach;
        var (top, bottom) = BodyLine(sense);
        var origin = FormForecast.OriginOf(sense);
        var toSelf = (sense.Self.Origin - origin) with { Y = 0f };
        if (toSelf.LengthSquared() < 1e-8f)
        {
            return null;
        }

        var form = FormForecast.From(cue, line, origin, Vector3.Normalize(toSelf), sense.OpponentArmReach > 0f ? sense.OpponentArmReach : reach);
        var steps = (int)MathF.Ceiling(horizon * 90f);
        for (var k = 0; k <= steps; k++)
        {
            var tau = horizon * k / steps;
            WeaponThreat? best = null;
            var bestGap = BodyHalfWidth * reach;
            for (var i = 0; i < LineSamples; i++)
            {
                var s = i / (float)(LineSamples - 1);
                var p = form.At(s, tau);
                var at = ClosestOnSegment(p, top, bottom);
                var gap = Vector3.Distance(p, at);
                if (gap >= bestGap)
                {
                    continue;
                }

                var v = form.VelocityAt(s, tau);
                if ((v - line.BodyVelocity).Length() < defense.ThreatSpeed * reach || Vector3.Dot(v, at - p) <= 0f)
                {
                    continue;
                }

                bestGap = gap;
                best = new WeaponThreat(p, v, tau, at, s, line, Form: form);
            }

            if (best is not null)
            {
                return best;
            }
        }

        return null;
    }

    /// <summary>
    /// 読み: 振られている線（胴の動きを差し引いて <see cref="SwordDefense.ThreatSpeed"/> より速い）の点を、今の速度のまま
    /// <see cref="SwordDefense.Horizon"/> 秒先まで進め、体の線へ <see cref="SwordDefense.Margin"/> より近づく初めての所を返す
    /// （同じ時なら、いちばん近いもの）。体の線から離れていく点・肩から届かない所は見ない。
    /// </summary>
    public static WeaponThreat? Read(in FighterSense sense, IReadOnlyList<WeaponLine> lines, SwordDefense defense)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(defense);
        var reach = sense.ArmReach;
        var (top, bottom) = BodyLine(sense);
        WeaponThreat? best = null;
        var bestGap = float.MaxValue;
        foreach (var line in lines)
        {
            if (line.SwingSpeed < defense.ThreatSpeed * reach)
            {
                continue;
            }

            var samples = line.Length < 1e-4f ? 1 : LineSamples;
            // 予備動作: 先が体から離れていく線は、止まって返ってくる打ちとして読む（SwordDefense.Forecast）。
            var tipAway = Vector3.Dot(line.TipVelocity - line.BodyVelocity, ClosestOnSegment(line.Tip, top, bottom) - line.Tip) <= 0f;
            if (defense.Forecast && tipAway && SwingForecast.Read(line, top, bottom, defense.StrikeSpeed * reach) is { } swing)
            {
                ReadSwing(swing, line, samples, top, bottom, defense, reach, ref best, ref bestGap);
                continue;
            }

            for (var i = 0; i < samples; i++)
            {
                var s = samples == 1 ? 1f : i / (float)(samples - 1);
                var p0 = line.At(s);
                var v = line.VelocityAt(s);
                if (Vector3.Dot(v, ClosestOnSegment(p0, top, bottom) - p0) <= 0f)
                {
                    continue; // 体から離れていく
                }

                for (var k = 0; k <= TimeSamples; k++)
                {
                    var tau = defense.Horizon * k / TimeSamples;
                    if (best is { } b && tau > b.Time)
                    {
                        break;
                    }

                    var p = line.Predict(s, tau, defense.Arc);
                    if (Vector3.Distance(p, line.Shoulder) > line.LimitAt(s))
                    {
                        break; // ここから先へは届かない
                    }

                    var at = ClosestOnSegment(p, top, bottom);
                    var gap = Vector3.Distance(p, at);
                    if (gap < defense.Margin * reach)
                    {
                        if (best is null || tau < best.Value.Time || gap < bestGap)
                        {
                            best = new WeaponThreat(p, defense.Arc ? line.PredictVelocity(s, tau, true) : v, tau, at, s, line, defense.Arc);
                            bestGap = gap;
                        }

                        break;
                    }
                }
            }
        }

        if (defense.Overhead && ReadOverhead(lines, top, bottom, defense, reach) is { } overhead && (best is null || overhead.Time < best.Value.Time))
        {
            best = overhead;
        }

        return best;
    }

    /// <summary>
    /// 頭の上から降る刃の読み（<see cref="SwordDefense.Overhead"/>）: 振りは肩を中心にした弧（<see cref="WeaponLine.Predict"/> の arc）として進め、頭の高さより上
    /// （頭の高さ − 半腕より上）の点が頭へ <see cref="SwordDefense.Margin"/> より近づく初めての所を返す。まっすぐに進めた読み（<see cref="Read"/>）は、真上から踏み込んで
    /// 振り下ろされる刃を「頭の上を通り過ぎる」と読み、当たる 0.06 秒前まで見つけない。弧の読みを使うのは頭の上の領域だけ（弧の読みを体の全体に使うと、斜めに動く体・
    /// 曲がる先を外して自分を斬ることが増えた: §10）。種類の分岐は無く、高さと近さの連続の量だけ。
    /// </summary>
    private static WeaponThreat? ReadOverhead(IReadOnlyList<WeaponLine> lines, Vector3 top, Vector3 bottom, SwordDefense defense, float reach)
    {
        WeaponThreat? best = null;
        foreach (var line in lines)
        {
            if (line.Length < 1e-4f || line.SwingSpeed < defense.ThreatSpeed * reach)
            {
                continue;
            }

            for (var i = 0; i < LineSamples; i++)
            {
                var s = i / (float)(LineSamples - 1);
                for (var k = 0; k <= TimeSamples; k++)
                {
                    var tau = defense.Horizon * k / TimeSamples;
                    if (best is { } b && tau > b.Time)
                    {
                        break;
                    }

                    var p = line.Predict(s, tau, true);
                    if (Vector3.Distance(p, line.Shoulder) > line.LimitAt(s))
                    {
                        break;
                    }

                    if (p.Y >= top.Y - (0.5f * reach) && Vector3.Distance(p, top) < defense.Margin * reach)
                    {
                        best = new WeaponThreat(p, line.PredictVelocity(s, tau, true), tau, ClosestOnSegment(p, top, bottom), s, line, true);
                        break;
                    }
                }
            }
        }

        return best;
    }

    /// <summary>
    /// 見込みの守り（<see cref="SwordDefense.Guess"/>）: 相手の武器の線（と拳）のそれぞれを「今から振られたら」と読み（止まった所・今の動きからの
    /// <see cref="SwingForecast"/>。打ちの速さは <see cref="SwordDefense.StrikeSpeed"/>）、着くまでの時間が、自分がその線の届く範囲（肩からの球）の外へ
    /// 歩いて出る時間より短いものの中で、いちばん早く着くものを返す。どれも外へ出られる間に合うなら null（確かな読みを待ってよい）。
    /// 出る時間は、止まった所から加速度 <see cref="SwordDefense.GuessAccel"/> で歩く速さ <paramref name="walkSpeed"/> まで上げて進む時間（自分の速度は感覚に無いので、止まっていると見込む）。
    /// </summary>
    public static WeaponThreat? Guess(in FighterSense sense, IReadOnlyList<WeaponLine> lines, SwordDefense defense, float walkSpeed) =>
        ReadGuess(sense, lines, defense, walkSpeed).Guard;

    /// <summary>
    /// 見込みの読み（<see cref="Guess"/> の中身）: 線ごとに「今から振られたら」の打ちと、その線の届く範囲の外へ歩いて出る時間を求め、
    /// いちばん早く着く見込みの打ち（<see cref="GuessReading.Earliest"/>、その着く時間と出る時間）と、出る前に着く打ちのうちいちばん早いもの
    /// （<see cref="GuessReading.Guard"/>: 教育の <see cref="SwordDefense.Guess"/> が守る打ち）を返す。Luau の脳はこの 2 つの時間を sense で読み、
    /// 見込みの守りを使うかを自分で決める（<c>guess(action, on)</c>、docs/FIGHTER_KIT.md §3.1）。
    /// </summary>
    public static GuessReading ReadGuess(in FighterSense sense, IReadOnlyList<WeaponLine> lines, SwordDefense defense, float walkSpeed)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(defense);
        var reach = sense.ArmReach;
        var (top, bottom) = BodyLine(sense);
        WeaponThreat? earliest = null;
        var earliestEscape = 0f;
        WeaponThreat? guard = null;
        foreach (var line in lines)
        {
            var near = ClosestOnSegment(line.Shoulder, top, bottom);
            var outward = near - line.Shoulder;
            var inside = line.LimitAt(1f) + (defense.Margin * reach) - outward.Length();
            // 振りかぶって間合いへ入り込む打ちは、入ってから読むのでは遅い。相手が体ごと（最大 Closing 腕分）こちらへ踏み込んだ所から振られる、と見る
            // （踏み込む時間は数えない = 最悪の見込み）。
            var seen = line;
            if (defense.Closing > 0f && outward.LengthSquared() > 1e-8f)
            {
                var step = Math.Clamp(outward.Length() - line.LimitAt(1f), 0f, defense.Closing * reach);
                var shift = Vector3.Normalize(outward) * step;
                seen = line with { Hilt = line.Hilt + shift, Tip = line.Tip + shift, Shoulder = line.Shoulder + shift };
                outward -= shift;
                inside = seen.LimitAt(1f) + (defense.Margin * reach) - outward.Length();
            }

            if (inside <= 0f || SwingForecast.Read(seen, top, bottom, defense.StrikeSpeed * reach) is not { } swing)
            {
                continue; // 届く範囲の外にいる（見込みの打ちも着かない）か、読めない
            }

            WeaponThreat? hit = null;
            var gap = float.MaxValue;
            ReadSwing(swing, seen, line.Length < 1e-4f ? 1 : LineSamples, top, bottom, defense, reach, ref hit, ref gap);
            if (hit is not { } threat)
            {
                continue;
            }

            var escape = EscapeTime(inside, 0f, walkSpeed, defense.GuessAccel);
            if (earliest is null || threat.Time < earliest.Value.Time)
            {
                earliest = threat;
                earliestEscape = escape;
            }

            if (threat.Time < escape && (guard is null || threat.Time < guard.Value.Time))
            {
                guard = threat;
            }
        }

        return new GuessReading(earliest, earliestEscape, guard);
    }

    /// <summary>道具用（読むだけ）: 相手の武器の線のうち、届く範囲（<see cref="SwordDefense.Closing"/> の先読みを含む）にいちばん深く入っているものの、範囲の内側への深さ [m]。</summary>
    public static float ProbeInside(in FighterSense sense, IReadOnlyList<WeaponLine> lines, SwordDefense defense)
    {
        var best = float.NegativeInfinity;
        var (top, bottom) = BodyLine(sense);
        foreach (var line in lines)
        {
            var outward = ClosestOnSegment(line.Shoulder, top, bottom) - line.Shoulder;
            var inside = line.LimitAt(1f) + (defense.Margin * sense.ArmReach) - outward.Length();
            inside += defense.Closing * sense.ArmReach;

            best = MathF.Max(best, inside);
        }

        return best;
    }

    /// <summary>距離 <paramref name="distance"/> を、速さ <paramref name="speed"/> から加速度 <paramref name="accel"/> で <paramref name="top"/> まで上げて進む時間 [s]。</summary>
    public static float EscapeTime(float distance, float speed, float top, float accel)
    {
        if (top <= speed)
        {
            return distance / MathF.Max(1e-3f, speed);
        }

        var rampTime = (top - speed) / accel;
        var rampDistance = (speed + top) * 0.5f * rampTime;
        return distance <= rampDistance
            ? (-speed + MathF.Sqrt((speed * speed) + (2f * accel * distance))) / accel
            : rampTime + ((distance - rampDistance) / top);
    }

    /// <summary>予備動作から読んだ軌道（<see cref="SwingForecast"/>）の上の点を <see cref="SwordDefense.Horizon"/> 秒先まで進め、体の線へ近づく初めての所を <see cref="Read"/> と同じ決まりで比べる。</summary>
    private static void ReadSwing(in SwingForecast swing, in WeaponLine line, int samples, Vector3 top, Vector3 bottom, SwordDefense defense, float reach, ref WeaponThreat? best, ref float bestGap)
    {
        // 早く決める守り（SwordDefense.Early）: 読んだ軌道の着く時（と振り抜き 1 割）まで見る。刻みの数は同じなので、地平が長いほど刻みは粗い。
        var horizon = defense.Early ? MathF.Max(defense.Horizon, swing.Arrival * 1.1f) : defense.Horizon;
        for (var i = 0; i < samples; i++)
        {
            var s = samples == 1 ? 1f : i / (float)(samples - 1);
            for (var k = 0; k <= TimeSamples; k++)
            {
                var tau = horizon * k / TimeSamples;
                if (best is { } b && tau > b.Time)
                {
                    break;
                }

                var p = swing.At(s, tau);
                if (Vector3.Distance(p, line.Shoulder + (line.BodyVelocity * tau)) > line.LimitAt(s) + (defense.Margin * reach))
                {
                    continue; // まだ（減速して頂きへ向かう間は）届く範囲の外にいることがある
                }

                var at = ClosestOnSegment(p, top, bottom);
                var gap = Vector3.Distance(p, at);
                if (gap < defense.Margin * reach)
                {
                    if (best is null || tau < best.Value.Time || gap < bestGap)
                    {
                        best = new WeaponThreat(p, swing.VelocityAt(s, tau), tau, at, s, line, Swing: swing);
                        bestGap = gap;
                    }

                    break;
                }
            }
        }
    }

    /// <summary>受けの連続量。傾き [rad]、押し込み・引き [腕の長さ]、流す割合・足へ寄せる割合 [0..1]。</summary>
    public readonly record struct ParryResponse(float Angle, float Drive, float Yield, float YieldShare, float StepShare);

    /// <summary>
    /// 速さの 2 乗を負荷の代理とし、残り時間が短いほど流す。r = (v / LoadSpeed)² × (Horizon + CounterTime) / (Time + CounterTime)、
    /// 流す割合 = r / (1 + r)。係数は教育の値であり、腕の力・武器の材質には触れない。Adaptive が false なら従来の固定値。
    /// </summary>
    public static ParryResponse Response(in FighterSense sense, in WeaponThreat threat, SwordDefense defense)
    {
        ArgumentNullException.ThrowIfNull(defense);
        if (!defense.Adaptive)
        {
            return new(defense.Deflect, defense.Drive, 0f, 0f, 1f);
        }

        var speed = threat.Velocity.Length() / sense.ArmReach;
        var ratio = speed / defense.LoadSpeed;
        var load = ratio * ratio * (defense.Horizon + defense.CounterTime) / (MathF.Max(0f, threat.Time) + defense.CounterTime);
        var yield = load / (1f + load);
        var (top, bottom) = BodyLine(sense);
        var shoulderGap = Vector3.Distance(threat.Line.Shoulder, ClosestOnSegment(threat.Line.Shoulder, top, bottom));
        var depth = MathF.Max(0f, threat.Line.LimitAt(threat.Along) + (defense.Margin * sense.ArmReach) - shoulderGap) / sense.ArmReach;
        var time = MathF.Max(0f, threat.Time);
        var step = 1f - ((1f - yield) * time / (time + defense.CounterTime) / (1f + depth));
        return new(defense.Deflect + ((defense.YieldAngle - defense.Deflect) * yield), defense.Drive * (1f - yield), defense.YieldDistance * yield, yield, step);
    }

    /// <summary>
    /// 返しの隙: 剣先の向きが体の外を向き、相手の胴の移動を含む先の速度も体から離れ、刃の線全体が CounterTime 秒先まで体を通らない。
    /// 武器を落とした相手にも返せる。攻撃の名前・種類は見ない。
    /// </summary>
    public static bool CounterOpening(in FighterSense sense, SwordDefense defense) => CounterOpening(sense, defense, 0f);

    /// <summary>
    /// 受けの接触の滑り（<see cref="SwordDefense.CounterOverlap"/>）: 相手の刃の線（握りから先）のうち自分の刃にいちばん近い所が、自分の刃から
    /// <see cref="SwordDefense.InterceptGap"/> 以内にあるとき（触れている）、その所の動き（相手の胴の動きも含む線の速度）のうち自分の刃に沿う成分の速さ s [腕の長さ/s] から
    /// s / (s + LoadSpeed)（0..1）。刃に触れていなければ 0。
    /// </summary>
    public static float SlideShare(in FighterSense sense, SwordDefense defense)
    {
        ArgumentNullException.ThrowIfNull(defense);
        var self = sense.SelfWeapon;
        if (!self.Held || !sense.OpponentBlade.Present || self.Blade == default || sense.ArmReach <= 0f)
        {
            return 0f;
        }

        var axis = Vector3.Normalize(self.Blade);
        var tipSelf = self.Grip + (axis * self.Reach);
        var best = float.MaxValue;
        var bestAlong = 0f;
        foreach (var line in Lines(sense, watchFists: false))
        {
            for (var i = 0; i < LineSamples * 2; i++)
            {
                var along = i / (float)((LineSamples * 2) - 1);
                var point = line.At(along);
                var gap = Vector3.Distance(point, ClosestOnSegment(point, self.Grip, tipSelf));
                if (gap < best)
                {
                    best = gap;
                    bestAlong = MathF.Abs(Vector3.Dot(line.VelocityAt(along), axis));
                }
            }
        }

        if (best > defense.InterceptGap * sense.ArmReach)
        {
            return 0f;
        }

        var slide = bestAlong / sense.ArmReach;
        return slide / (slide + defense.LoadSpeed);
    }

    /// <summary>
    /// 返しの隙（<see cref="CounterOpening(in FighterSense, SwordDefense)"/>）。<paramref name="relax"/>（0..1）だけ、刃の線と体の線に必要な離れを縮める（受けの滑りで先に返す。0 は同じ）。
    /// </summary>
    public static bool CounterOpening(in FighterSense sense, SwordDefense defense, float relax)
    {
        ArgumentNullException.ThrowIfNull(defense);
        if (!sense.OpponentBlade.Present)
        {
            return true;
        }

        var (top, bottom) = BodyLine(sense);
        var blade = sense.OpponentBlade;
        var away = blade.Tip - ClosestOnSegment(blade.Tip, top, bottom);
        if (Vector3.Dot(blade.Tip - blade.Hilt, away) <= 0f || Vector3.Dot(blade.TipVelocity, away) <= 0f)
        {
            return false;
        }

        foreach (var line in Lines(sense, watchFists: false))
        {
            // 現在から予測位置への線分も見るので、その間に体を横切る刃を隙と誤認しない。
            for (var i = 0; i < LineSamples; i++)
            {
                var along = i / (float)(LineSamples - 1);
                var start = line.At(along);
                var end = start + (line.VelocityAt(along) * defense.CounterTime);
                if (Nearest(start, end, top, bottom).Gap < defense.CounterClearance * (1f - relax) * sense.ArmReach)
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>
    /// 受け流しの構え（体フレームのフレーム）。迎える点・押す向きは次の決まり: 来る線のうち、体へ来る点（Along）より握りの側
    /// （<see cref="SwordDefense.Bind"/> まで）が、その点が体へ着く時にいる所 q を、<see cref="SwordDefense.Lead"/> だけ手前（来る向きの逆）で迎え、
    /// 押す向き n（来る向きの真逆から体の外側へ <see cref="SwordDefense.Deflect"/> [rad] 傾けた向きの、来る線に直角な成分。真っすぐの突きなら横）へ
    /// <see cref="SwordDefense.Drive"/> だけ先を目標にする。
    /// 受ける刃の向き・迎える点・刃の上の接触点は、候補（刃の向き × 迎える点 × 接触点。<see cref="ParryShape"/>）のうち、腕の届き（肩から
    /// <see cref="ParryShape.Extension"/>）・手首（<see cref="ParryShape.MaxWrist"/>）・交わる角（<see cref="ParryShape.MinCross"/> 以上）の条件を満たし、
    /// 構えの手 <paramref name="restHand"/> からの動き・今の向きからの裏返し・押し合いの向きの n からのずれ・直角からのずれの重みの和が最も小さい形を選ぶ
    /// （満たす形が無ければ、条件からの外れが最も小さい形）。来る刃と直角に決め打つと、拳が肩から腕の長さより遠くなって体が届かない（ラボの測り）。
    /// 刃が押す向きは、2 本の線の共通の法線（押し合いの力の向き）の n の側。
    /// </summary>
    /// <param name="sense">自分の見え方。肩は <see cref="FighterSense.SelfBody"/>（無ければ肩の中心 = 体フレームの原点）。</param>
    /// <param name="threat">読んだ脅威。</param>
    /// <param name="defense">守り方。</param>
    /// <param name="bladeLength">刀の右手から先までの長さ [腕の長さ]。</param>
    /// <param name="spacing">両手の間隔 [腕の長さ]（左手は右手から刃の向きの逆へこれだけ。左手も左の肩から届く所に置く）。</param>
    /// <param name="current">今の刀の向き（体フレーム。構えの刀の向き）。</param>
    /// <param name="restHand">構えの右手（体フレーム、腕の長さ = 1）。動きの小ささを測る基準。</param>
    /// <param name="rearLength">右手から後ろの端（棒の −X の端）までの長さ [腕の長さ]。無ければ（NaN）左手まで（刀・ロングソード）。棒は左手の後ろにも 1.4 腕の長さ伸びるので、
    /// 体から離す線（Clearance）は後ろの端まで見る。</param>
    /// <param name="response">迎える線を保ったまま毎歩追う負荷の量。null なら、その脅威から計算する。</param>
    public static MotionFrame Parry(in FighterSense sense, in WeaponThreat threat, SwordDefense defense, float bladeLength, float spacing, Vector3 current, Vector3 restHand,
        float rearLength = float.NaN, ParryResponse? response = null)
    {
        ArgumentNullException.ThrowIfNull(defense);
        var solved = SolveParry(sense, threat, defense, bladeLength, spacing, current, restHand, response);
        var right = KeepClear(sense, solved.Right, solved.Axis, bladeLength, spacing, rearLength, defense.Clearance);
        // 刃の向き: Flat なら鎬（刀の平らな面）を来る線へ向けて受ける（刃と刃で受けると、同じ鉄同士の細い所に力が集まって両方が欠ける）。
        var edge = defense.Flat ? Vector3.Normalize(Vector3.Cross(solved.Axis, solved.Press)) : solved.Press;
        return SwordForms.Block(right, solved.Axis, edge, spacing);
    }

    /// <summary>受けの形の解（体フレーム、腕の長さ = 1）。</summary>
    /// <param name="Right">右手の位置（体から離す前）。</param>
    /// <param name="Axis">受ける刃の向き（右手から先、単位）。</param>
    /// <param name="Press">受ける刃が来る線を押す向き（2 本の線の共通の法線、単位）。</param>
    /// <param name="Violation">条件（腕の届き・手首）からの外れ [腕の長さ + rad]。0 なら条件の内。</param>
    public readonly record struct ParrySolution(Vector3 Right, Vector3 Axis, Vector3 Press, float Violation);

    /// <summary>受ける刃の向きの候補の刻み [度]（探索の細かさ。ラボと同じ 10°）。</summary>
    private const int AxisStepDegrees = 10;

    /// <summary>迎える点・接触点の候補の数。</summary>
    private const int SpanSamples = 4;

    /// <summary>受ける刃の向きの候補（球の全体を方位 × 仰角の格子で。決まった順）。</summary>
    private static readonly Vector3[] AxisGrid = BuildAxisGrid();

    /// <summary>迎え撃つ受けで試す刀の向き: 前へ出る半球を約 30° 刻み（毎歩、形ごとに全部比べるので粗く。間は「途中まで回した向き」と直前の命令の向きが埋める）。</summary>
    private static readonly Vector3[] InterceptAxes = [.. from pitch in new[] { -30f, 0f, 30f, 60f, 90f }
        from yaw in pitch == 90f ? new[] { 0f } : new[] { -90f, -60f, -30f, 0f, 30f, 60f, 90f }
        let p = pitch * MathF.PI / 180f
        let y = yaw * MathF.PI / 180f
        select new Vector3(MathF.Cos(p) * MathF.Sin(y), MathF.Sin(p), MathF.Cos(p) * MathF.Cos(y))];

    private static Vector3[] BuildAxisGrid()
    {
        var axes = new List<Vector3>();
        for (var az = -90; az <= 90; az += AxisStepDegrees)
        {
            for (var el = -90; el <= 90; el += AxisStepDegrees)
            {
                var (sa, ca) = MathF.SinCos(az * MathF.PI / 180f);
                var (se, ce) = MathF.SinCos(el * MathF.PI / 180f);
                var grid = new Vector3(sa * ce, se, ca * ce);
                axes.Add(grid);
                axes.Add(-grid);
            }
        }

        return [.. axes];
    }

    /// <summary>
    /// 受けの形を解く（<see cref="Parry"/> の本体。体から離す前）。種類の分岐は無く、候補の連続の比べ。同じ入力なら同じ答え（決まった順の探索）。
    /// </summary>
    public static ParrySolution SolveParry(in FighterSense sense, in WeaponThreat threat, SwordDefense defense, float bladeLength, float spacing, Vector3 current, Vector3 restHand,
        ParryResponse? response = null)
    {
        ArgumentNullException.ThrowIfNull(defense);
        var fit = defense.ParryFit;
        var reach = sense.ArmReach;
        var action = response ?? Response(sense, threat, defense);
        var body = sense.Self.WorldToLocal(threat.BodyPoint) / reach;
        var v = sense.Self.InverseRotate(threat.Velocity);
        v = v.LengthSquared() > 1e-10f ? Vector3.Normalize(v) : -Vector3.UnitZ;
        var hilt = (sense.Self.WorldToLocal(threat.Line.Hilt) / reach) - body;
        // 肩（体フレーム、腕の長さ = 1）。見えないホストでは肩の中心（体フレームの原点）から測る。
        var known = sense.SelfBody != default;
        var shoulderRight = known ? sense.Self.WorldToLocal(sense.SelfBody.RightShoulder) / reach : Vector3.Zero;
        var shoulderLeft = known ? sense.Self.WorldToLocal(sense.SelfBody.LeftShoulder) / reach : Vector3.Zero;
        // 振りは握りの側ほど遅い（回る物の速さは回る中心からの距離に比例）ので、迎える点は Bind と体へ来る点の近い方より握りの側だけ。
        var bindLimit = MathF.Min(threat.Along, defense.Bind);
        // 候補が 1 つも無いとき（交わる角の下限が格子より厳しい）の答え: 構えのまま、刃に直角な向きへ押す。
        var best = new ParrySolution(restHand, current, SwordMotion.Perpendicular(Vector3.UnitX, current), float.PositiveInfinity);
        var bestScore = float.MaxValue;
        for (var b = 0; b < SpanSamples; b++)
        {
            var bind = bindLimit * (1f - (fit.BindSpan * b / (SpanSamples - 1)));
            var q = sense.Self.WorldToLocal(threat.PointAt(bind, threat.Time)) / reach;
            // 体の外側: 来る点が体の線からずれている向き（来る向きに直角な成分）。真ん中へ来るなら、握りの側へ（武器は手の側へ戻すのがいちばん短い）。
            var side = Perp(q - body, v);
            if (side.LengthSquared() < 0.05f * 0.05f)
            {
                side = Perp(hilt, v);
            }

            side = side.LengthSquared() > 1e-8f ? Vector3.Normalize(side) : Vector3.UnitX;
            var push = Vector3.Normalize((-v * MathF.Cos(action.Angle)) + (side * MathF.Sin(action.Angle)));
            // 来る線の向き（拳は長さが無いので、来る向きと横の向きに直角な仮の向き）。
            var w = threat.Line.Length > 1e-4f ? sense.Self.InverseRotate(threat.Line.Tip - threat.Line.Hilt) : Vector3.Cross(v, side);
            w = w.LengthSquared() > 1e-10f ? Vector3.Normalize(w) : Vector3.UnitY;
            // 押す向き: 線は線に沿っては押せないので、来る線に直角な成分。真っすぐの突き（押す向きが線と平行）なら横へ払う。
            var press = Perp(push, w);
            if (press.LengthSquared() < 0.2f * 0.2f)
            {
                press = Perp(side, w);
            }

            press = press.LengthSquared() > 1e-8f ? Vector3.Normalize(press) : side;
            // 迎える所より押す向きへ Drive だけ先を目標にする: 腕のバネが当たる時にもまだ押していて、来る線を払う（置いただけの刀は押し負ける）。
            // 負荷が大きいほど押し込みを弱め、来る向きへ手を逃がして刃の上を滑らせる。
            var meet = q - (v * defense.Lead) + (press * action.Drive) + (v * action.Yield);
            foreach (var axis in AxisGrid)
            {
                var cross = MathF.Acos(Math.Clamp(MathF.Abs(Vector3.Dot(axis, w)), 0f, 1f));
                if (cross < fit.MinCross)
                {
                    continue;
                }

                // 押し合いの力の向き: 2 本の線の共通の法線を、押す向きの側へ。
                var normal = Vector3.Cross(axis, w);
                normal = normal.LengthSquared() > 1e-8f ? Vector3.Normalize(normal) : press;
                normal = Vector3.Dot(normal, press) < 0f ? -normal : normal;
                // 摩擦の円錐: 来る刃の動きの、受ける刃に沿う成分が押し合いの向きの成分の μ 倍を超えると、受ける刃の上を滑って抜ける。
                var slip = fit.Friction > 0f ? MathF.Max(0f, MathF.Abs(Vector3.Dot(v, axis)) - (fit.Friction * MathF.Abs(Vector3.Dot(v, normal)))) : 0f;
                // 手を刃の陰に: 刃が手から体の側（来る向きの先）へ向くと、来る刃は受ける刃より先に手・前腕を通る。
                slip += fit.HandGuard * MathF.Max(0f, Vector3.Dot(axis, v));
                var shapeCost = (Vector3.Dot(axis, current) < 0f ? fit.TurnCost : 0f)
                    + (fit.FaceCost * (1f - Vector3.Dot(normal, press)))
                    + (fit.SquareCost * MathF.Abs((MathF.PI / 2f) - cross))
                    + (fit.AcrossCost * (1f - MathF.Abs(axis.X)))
                    + (fit.BehindCost * MathF.Max(0f, -axis.Z));
                for (var c = 0; c < SpanSamples; c++)
                {
                    var contact = Math.Clamp(defense.Forte + (fit.ContactSpan * ((c - 1f) / (SpanSamples - 1))), 0f, 1f);
                    var right = meet - (axis * (contact * bladeLength));
                    var arm = right - shoulderRight;
                    var armLength = arm.Length();
                    var wrist = armLength > 1e-6f ? MathF.Acos(Math.Clamp(Vector3.Dot(arm / armLength, axis), -1f, 1f)) : 0f;
                    // 両手で握る武器（間隔が 0 でない。負は左手が前）は左手も左の肩から届く所に。片手の武器の左手は盾・グローブの所へ別に動く（SwordsmanBot が Left を置き直す）。
                    var leftReach = spacing != 0f ? Vector3.Distance(right - (axis * spacing), shoulderLeft) : 0f;
                    var violation = MathF.Max(0f, armLength - fit.Extension) + MathF.Max(0f, leftReach - fit.Extension) + MathF.Max(0f, wrist - fit.MaxWrist) + slip;
                    var cost = shapeCost + (fit.MoveCost * Vector3.Distance(right, restHand)) + (fit.BehindCost * MathF.Max(0f, shoulderRight.Z - right.Z));
                    // 条件の内の形が先。条件の内に無ければ、外れの重みを足した和で比べる（外れのわずかな差で、大きく回る形へ跳ばない）。
                    var feasible = violation <= 0f;
                    var score = feasible ? cost : cost + (fit.ViolationCost * violation);
                    var bestFeasible = best.Violation <= 0f;
                    if ((feasible && !bestFeasible) || (feasible == bestFeasible && score < bestScore))
                    {
                        best = new ParrySolution(right, axis, normal, violation);
                        bestScore = score;
                    }
                }
            }
        }

        return best;
    }

    /// <summary>
    /// 自分の刀は自分の体から離しておく: 左手（または後ろの端）から先までの線が、体の線（頭から腰）へ <paramref name="clearance"/> より近ければ、その分だけ
    /// 体から遠ざける（押し負けた刀が自分を斬らない余地。刀の向きはそのまま）。右手の位置（体フレーム、腕の長さ = 1）を返す。
    /// </summary>
    private static Vector3 KeepClear(in FighterSense sense, Vector3 right, Vector3 axis, float bladeLength, float spacing, float rearLength, float clearance)
    {
        var reach = sense.ArmReach;
        var (topW, bottomW) = BodyLine(sense);
        var top = sense.Self.WorldToLocal(topW) / reach;
        var bottom = sense.Self.WorldToLocal(bottomW) / reach;
        for (var pass = 0; pass < 3; pass++)
        {
            var (gap, from, to) = Nearest(right - (axis * (float.IsNaN(rearLength) ? spacing : rearLength)), right + (axis * bladeLength), top, bottom);
            if (gap >= clearance)
            {
                break;
            }

            var away = to - from;
            away = away.LengthSquared() > 1e-8f ? Vector3.Normalize(away) : Vector3.UnitZ;
            right += away * (clearance - gap);
        }

        return right;
    }

    /// <summary>
    /// 間に合う受け: <see cref="Parry"/> の理想の受け（<paramref name="ideal"/>）を、残り時間のうちに手と刀の向きが動ける範囲（<see cref="SwordDefense.HandSpeed"/>・
    /// <see cref="SwordDefense.TurnSpeed"/> × 反応の遅れ <see cref="SwordDefense.ReactDelay"/> を引いた時間）へ置き直す。理想の所へ届くならそのまま、届かないなら届く範囲の
    /// 候補（理想へ向かう最も遠い点・今の手のまわりの点・構え）のうち、来る線と自分の刀の線の距離が最小（に、構えからの動きの大きさ × <see cref="SwordDefense.Economy"/> を足した値が最小）
    /// の所へ。どこも <see cref="SwordDefense.InterceptGap"/> 以内で遮れなければ受けない（null。足と頭だけで外す）。種類の分岐は無く、届く範囲と遮る量の連続の比べ。
    /// 来る線は、読んだ時から着くまでの後ろ 4 割の間の線（刃が通り過ぎる幅）で見る。
    /// </summary>
    /// <param name="sense">自分の見え方。</param>
    /// <param name="threat">読んだ脅威。</param>
    /// <param name="defense">守り方。</param>
    /// <param name="ideal">理想の受け（<see cref="Parry"/> の結果）。</param>
    /// <param name="handFrom">今の右手の位置（体フレーム、腕の長さ = 1）。</param>
    /// <param name="currentBlade">今の刀の向き（体フレーム）。</param>
    /// <param name="rest">構えのフレーム（動きの小ささを測る基準）。</param>
    /// <param name="bladeLength">刀の右手から先までの長さ [腕の長さ]。</param>
    /// <param name="spacing">両手の間隔 [腕の長さ]。</param>
    /// <param name="rearLength">右手から後ろの端までの長さ [腕の長さ]（NaN なら左手まで）。</param>
    /// <param name="elapsed">脅威を読んでからの経過 [s]（同じ打ちを読み直す間は残り時間が減る）。</param>
    public static MotionFrame? ReachableParry(in FighterSense sense, in WeaponThreat threat, SwordDefense defense, MotionFrame ideal, Vector3 handFrom, Vector3 currentBlade,
        MotionFrame rest, float bladeLength, float spacing, float rearLength = float.NaN, float elapsed = 0f)
    {
        ArgumentNullException.ThrowIfNull(defense);
        var reach = sense.ArmReach;
        var time = MathF.Max(0f, threat.Time);
        var usable = MathF.Max(0f, time - elapsed - defense.ReactDelay);
        var budget = defense.HandSpeed * usable;
        var axis = TurnToward(currentBlade, ideal.Blade, defense.TurnSpeed * usable);
        var edge = SwordMotion.Perpendicular(ideal.Edge, axis);
        var rear = float.IsNaN(rearLength) ? spacing : rearLength;

        // 来る線: 着くまでの後ろ 4 割の間（刃が通り過ぎる幅）の、握りから先までの線。
        var incoming = new (Vector3 A, Vector3 B)[3];
        for (var j = 0; j < incoming.Length; j++)
        {
            var tau = time * (0.6f + (0.2f * j));
            incoming[j] = (sense.Self.WorldToLocal(threat.PointAt(0f, tau)) / reach, sense.Self.WorldToLocal(threat.PointAt(1f, tau)) / reach);
        }

        float Gap(Vector3 right)
        {
            var best = float.MaxValue;
            for (var i = 0; i <= 24; i++)
            {
                var p = (right - (axis * rear)) + (axis * ((rear + bladeLength) * (i / 24f)));
                foreach (var (a, b) in incoming)
                {
                    best = MathF.Min(best, Vector3.Distance(p, ClosestOnSegment(p, a, b)));
                }
            }

            return best;
        }

        float Score(Vector3 right) => Gap(right) + (defense.Economy * (Vector3.Distance(right, rest.Right) + (0.3f * AngleBetween(axis, rest.Blade))));

        var candidates = new List<Vector3> { ideal.Right, rest.Right };
        var toIdeal = ideal.Right - handFrom;
        if (toIdeal.Length() > 1e-6f)
        {
            candidates.Add(handFrom + (Vector3.Normalize(toIdeal) * MathF.Min(budget, toIdeal.Length())));
        }

        for (var x = -1; x <= 1; x++)
        {
            for (var y = -1; y <= 1; y++)
            {
                for (var z = -1; z <= 1; z++)
                {
                    if (x == 0 && y == 0 && z == 0)
                    {
                        continue;
                    }

                    var dir = Vector3.Normalize(new Vector3(x, y, z));
                    candidates.Add(handFrom + (dir * budget));
                    candidates.Add(handFrom + (dir * (0.5f * budget)));
                }
            }
        }

        candidates.Add(handFrom);
        var bestRight = Vector3.Zero;
        var bestScore = float.MaxValue;
        foreach (var raw in candidates)
        {
            // 届く範囲（今の手から budget）の内だけ。体から離す余地（KeepClear）を足してから、もう一度届くか見る。
            var right = KeepClear(sense, raw, axis, bladeLength, spacing, rearLength, defense.Clearance);
            if (Vector3.Distance(right, handFrom) > budget + 1e-4f && Vector3.Distance(right, handFrom) > 1e-4f)
            {
                right = handFrom + (Vector3.Normalize(right - handFrom) * budget);
            }

            var score = Score(right);
            if (score < bestScore)
            {
                bestScore = score;
                bestRight = right;
            }
        }

        return Gap(bestRight) > defense.InterceptGap ? null : SwordForms.Block(bestRight, axis, edge, spacing);
    }

    /// <summary>迎え撃つ受けで、目標を行き先より先へ出す倍率の上限（2 = 行き先までの倍。0.083 + 0.033 秒より短い時間では、これでも着かない）。</summary>
    private const float MaxLead = 2f;

    /// <summary>迎え撃つ受けで、受ける時刻に残ってよいずれ [腕の長さ]（2 本の刃の幅と、刃を立てた時の受けの幅ほど。約 6 cm）。</summary>
    private const float MeetTolerance = 0.1f;

    /// <summary><paramref name="from"/> から <paramref name="to"/> への回りを <paramref name="factor"/> 倍だけ続けた向き（最大 2.6 rad まで）。</summary>
    private static Vector3 Beyond(Vector3 from, Vector3 to, float factor)
    {
        var axis = Vector3.Cross(from, to);
        var sin = axis.Length();
        if (sin < 1e-4f)
        {
            return to;
        }

        var angle = MathF.Min(2.6f, MathF.Atan2(sin, Vector3.Dot(from, to)) * factor);
        axis /= sin;
        return Vector3.Normalize((from * MathF.Cos(angle)) + (Vector3.Cross(axis, from) * MathF.Sin(angle)) + (axis * (Vector3.Dot(axis, from) * (1f - MathF.Cos(angle)))));
    }

    /// <summary>刀の向き <paramref name="blade"/> を、先が <paramref name="push"/> の側へ動く向きに <paramref name="angle"/> [rad] だけ回す（<see cref="SwordDefense.Sweep"/>）。push が刀に沿うなら回さない。</summary>
    internal static Vector3 SweepToward(Vector3 blade, Vector3 push, float angle)
    {
        var across = push - (blade * Vector3.Dot(push, blade));
        return angle <= 0f || across.LengthSquared() < 1e-8f
            ? blade
            : Vector3.Normalize((blade * MathF.Cos(angle)) + (Vector3.Normalize(across) * MathF.Sin(angle)));
    }

    /// <summary>
    /// 迎え撃つ受け（<see cref="SwordDefense.Meet"/>）: 来る刃が今から体に着くまでに通る道の途中で、自分の刀が先に着ける所へ刀を渡す。
    /// 時刻 τ ごとの来る線の上の点へ、自分の刀の根元寄りの所を合わせる形（刀の向き × 合わせる所）を全部作り、
    /// 手と刀の向きがその時刻までに届く・体から離れている・両手が肩から届く・交わる角が足りるものの中から、直前の命令からの動きが小さく、
    /// 根元で受け、直角に近く交わる形を選ぶ。1 つも無ければ null（足と頭だけで外す）。
    /// <see cref="ReachableParry"/> は、体に着く直前の線だけを見て、刀は体から離すので、離した分の隙間が残る（docs/WEAPON_DEFENSE.md §36）。
    /// </summary>
    /// <remarks><c>last</c> は直前の命令（始めは構え。ここからの動きを惜しむ）、<c>handFrom</c> は今の握り、<c>bladeFrom</c> は今の刀の向き（どれも体フレーム、腕の長さ）。</remarks>
    /// <remarks>
    /// <paramref name="offHandWith"/> は、左手の 2 本目の武器で受けるときの、右手の目標の位置（二刀流）。値があれば同じ計算を左の肩から届く範囲で行い、
    /// 返す枠の Right・Blade・Edge は左手の武器の握り・向き・刃を表す（呼ぶ側が左手へ移す）。
    /// </remarks>
    public static MotionFrame? InterceptParry(in FighterSense sense, in WeaponThreat threat, SwordDefense defense, MotionFrame last, Vector3 handFrom, Vector3 bladeFrom,
        float bladeLength, float spacing, float rearLength = float.NaN, Vector3? offHandWith = null)
    {
        ArgumentNullException.ThrowIfNull(defense);
        var reach = sense.ArmReach;
        var fit = defense.ParryFit;
        var self = sense.Self;
        var (topW, bottomW) = BodyLine(sense);
        var top = self.WorldToLocal(topW) / reach;
        var bottom = self.WorldToLocal(bottomW) / reach;
        var known = sense.SelfBody != default;
        var shoulderRight = known ? self.WorldToLocal(sense.SelfBody.RightShoulder) / reach : Vector3.Zero;
        var shoulderLeft = known ? self.WorldToLocal(sense.SelfBody.LeftShoulder) / reach : Vector3.Zero;
        if (offHandWith is not null)
        {
            shoulderRight = shoulderLeft;
        }

        var half = MotionImitation.ShoulderHalfWidth(sense);
        var rear = float.IsNaN(rearLength) ? spacing : rearLength;
        var time = MathF.Max(0f, threat.Time);
        MotionFrame? best = null;
        var bestCost = float.MaxValue;
        const int Times = 8;
        for (var j = 1; j <= Times; j++)
        {
            var tau = time * j / Times;
            var usable = tau - defense.ReactDelay;
            if (usable < 0f)
            {
                continue;
            }

            // 体は目標をバネで追う（遅れ Lag・時定数 Settle）。時刻 τ にちょうど着くには、目標を 1 / (1 − e^(−(τ − Lag) / Settle)) 倍だけ先へ出す。
            // 先へ出すのは MaxLead 倍まで（それより短い時間では、動く割合が足りず着かない）。
            var share = 1f - MathF.Exp(-MathF.Max(0f, tau - FormForecast.Lag) / FormForecast.Settle);
            var lead = MathF.Min(MaxLead, 1f / MathF.Max(1e-3f, share));
            var late = MathF.Max(0f, 1f - (share * lead)); // 先へ出しても、時刻 τ に残るずれの割合
            var budget = defense.HandSpeed * usable;
            var turn = defense.TurnSpeed * usable;
            var hilt = self.WorldToLocal(threat.PointAt(0f, tau)) / reach;
            var tip = self.WorldToLocal(threat.PointAt(1f, tau)) / reach;
            var line = tip - hilt;
            line = line.LengthSquared() > 1e-8f ? Vector3.Normalize(line) : Vector3.UnitY;
            for (var k = 0; k <= InterceptAxes.Length; k++)
            {
                // 刀の向きは、その時刻までに回せる所まで（格子の向きへ回し切れなければ途中の向き）。最後の 1 つは直前の命令の向き。
                var axis = TurnToward(bladeFrom, k < InterceptAxes.Length ? InterceptAxes[k] : last.Blade, turn);
                var cross = MathF.Acos(Math.Clamp(MathF.Abs(Vector3.Dot(axis, line)), 0f, 1f));
                if (cross < fit.MinCross)
                {
                    continue;
                }

                for (var m = 0; m < 5; m++)
                {
                    var along = 0.2f + (0.2f * m); // 来る線のどこを受けるか（握りの近くは相手の手）
                    var q = hilt + ((tip - hilt) * along);
                    var outside = MathF.Min(1.5f, Vector3.Distance(q, ClosestOnSegment(q, top, bottom))); // 受ける所の、体の線からの離れ
                    for (var c = 0; c < 4; c++)
                    {
                        var contact = MathF.Min(0.9f, defense.Contact + (0.15f * c)); // 自分の刀のどこで受けるか（鍔のすぐ先で受けると、来る刃が手と前腕に届く）
                        var right = q - (axis * (contact * bladeLength));
                        if (Vector3.Distance(right, handFrom) > budget)
                        {
                            continue;
                        }

                        var left = right - (axis * spacing);
                        if (Vector3.Distance(right, shoulderRight) > 1f || (spacing != 0f && Vector3.Distance(left, shoulderLeft) > 1f))
                        {
                            continue;
                        }

                        var (gap, _, _) = Nearest(right - (axis * rear), right + (axis * bladeLength), top, bottom);
                        if (gap < defense.Clearance * 0.5f)
                        {
                            continue; // 体の太さと、押された時に戻る余地（頭・胴の半分の太さ ＋ 5 cm ほど）
                        }

                        // 受ける所が今どれだけ離れているか（時刻 τ に残るずれは、それの late 倍）。
                        var away = Vector3.Distance(handFrom + (bladeFrom * (contact * bladeLength)), q);
                        if (away * late > MeetTolerance)
                        {
                            continue;
                        }

                        var cost = away + (0.5f * Vector3.Distance(right, last.Right)) + (0.15f * AngleBetween(axis, last.Blade)) + (0.1f * MathF.Abs((MathF.PI / 2f) - cross)) - (defense.Out * outside)
                            + (defense.Low * MathF.Max(0f, right.Y - (top.Y - 0.2f)))
                            - (defense.HandsOut * MathF.Min(0.8f, Vector3.Distance(right, ClosestOnSegment(right, hilt, tip))));
                        if (cost >= bestCost)
                        {
                            continue;
                        }

                        bestCost = cost;
                        var v = self.InverseRotate(threat.PointAt(along, tau) - threat.PointAt(along, MathF.Max(0f, tau - (1f / 120f))));
                        v = v.LengthSquared() > 1e-10f ? Vector3.Normalize(v) : -Vector3.UnitZ;
                        // 命令は、体へ送る時に肩幅に合わせて後ろへずらされる（MotionImitation.FitBack）。その分を先に足して、選んだ所へ手が行くようにする。
                        // Meet だけ先を目標にし、当たる時にも腕が押しているようにする。押す向きは、来る向きの真逆（止める = ブロック）から、
                        // 受ける所が体の線から外れている側（流す = パリー）へ Deflect だけ傾ける。
                        var side = Perp(q - ClosestOnSegment(q, top, bottom), v);
                        side = side.LengthSquared() > 1e-6f ? Vector3.Normalize(side) : Vector3.Normalize(Vector3.Cross(v, axis) + new Vector3(0f, 1e-4f, 0f));
                        var push = (-v * MathF.Cos(defense.Deflect)) + (side * MathF.Sin(defense.Deflect));
                        var goal = handFrom + ((right - handFrom) * lead) + (push * defense.Meet);
                        var pointed = SweepToward(Beyond(bladeFrom, axis, lead), push, defense.Sweep);
                        var sent = goal;
                        for (var pass = 0; pass < 3; pass++)
                        {
                            sent = goal + (offHandWith is { } other ? MotionImitation.FitBack(other, sent, half) : MotionImitation.FitBack(sent, sent - (pointed * spacing), half));
                        }

                        best = SwordForms.Block(sent, pointed, SwordMotion.Perpendicular(-v, pointed), spacing);
                    }
                }
            }
        }

        return best;
    }

    /// <summary>向き <paramref name="from"/> から <paramref name="to"/> へ、最大 <paramref name="limit"/> [rad] だけ回した単位ベクトル。</summary>
    private static Vector3 TurnToward(Vector3 from, Vector3 to, float limit)
    {
        var a = from.LengthSquared() > 1e-8f ? Vector3.Normalize(from) : to;
        var b = to.LengthSquared() > 1e-8f ? Vector3.Normalize(to) : a;
        var angle = AngleBetween(a, b);
        if (angle <= limit || angle < 1e-5f)
        {
            return b;
        }

        var t = limit / angle;
        var mixed = Vector3.Lerp(a, b, t);
        return mixed.LengthSquared() > 1e-8f ? Vector3.Normalize(mixed) : a;
    }

    private static float AngleBetween(Vector3 a, Vector3 b) => MathF.Acos(Math.Clamp(Vector3.Dot(Vector3.Normalize(a), Vector3.Normalize(b)), -1f, 1f));

    /// <summary>左手の物が面を広げる所から肩まで、腕がいっぱいに届く長さ [腕の長さ]。これより先へは目標を置かない。</summary>
    private const float CoverReach = 0.95f;

    /// <summary>左の肩の位置（体フレーム、腕の長さ = 1。肩の幅 0.57 の半分）。</summary>
    private static readonly Vector3 LeftShoulder = new(0.285f, 0f, 0f);

    /// <summary>
    /// 空いた手の物（盾・グローブ）で覆う: 来る線（<paramref name="threat"/> を、体の線へ近づく向きに逆にたどった道）が、手の前に広げた面（今の手の位置
    /// <paramref name="rest"/> を通り、物の表が <paramref name="facing"/> を向く面）を通る点へ、物の面の中心を寄せる。
    /// 動かす量は、通る点と面の中心との離れ（<paramref name="radius"/> = 物が面を広げる半径、<see cref="SwordsmanBot.OffhandRadius"/>）のうち、面の縁から 0.4 倍の内側まで
    /// 届かない分だけ: 大きい盾は少し寄せるだけで覆え、小さい物（グローブ）はほぼそのまま通る点へ動く。盾かグローブかで式は分けず、見えている半径だけが違う。
    /// 返すのは左手の目標（体フレーム、腕の長さ = 1）。肩から届く長さの外へは置かない。
    /// </summary>
    public static Vector3 Cover(in FighterSense sense, in WeaponThreat threat, Vector3 rest, Vector3 facing, float radius)
    {
        var reach = sense.ArmReach;
        var q = sense.Self.WorldToLocal(threat.Point) / reach;
        var v = sense.Self.InverseRotate(threat.Velocity);
        v = v.LengthSquared() > 1e-10f ? Vector3.Normalize(v) : -Vector3.UnitZ;
        var n = facing.LengthSquared() > 1e-8f ? Vector3.Normalize(facing) : Vector3.UnitZ;
        var along = Vector3.Dot(v, n);
        // 来る線が面を通る点。線が面とほぼ平行なら、読んだ所を面へ落とした点。
        // 面を通るのは読んだ所より手前（来る向きの逆）。もう面を過ぎた線は、読んだ所を面へ落とした点。
        var ahead = MathF.Abs(along) > 0.2f ? Vector3.Dot(rest - q, n) / along : 1f;
        var through = ahead < 0f
            ? q + (v * ahead)
            : q - (n * Vector3.Dot(q - rest, n));
        var off = through - rest;
        off -= n * Vector3.Dot(off, n); // 面の中で動かす
        var gap = off.Length();
        var move = MathF.Max(0f, gap - (0.6f * radius));
        var target = gap > 1e-6f ? rest + (off / gap * move) : rest;
        var reachable = target - LeftShoulder;
        return reachable.Length() > CoverReach ? LeftShoulder + (Vector3.Normalize(reachable) * CoverReach) : target;
    }

    /// <summary>線分 ab（刀）と線分 cd（体の線）のいちばん近い 2 点と、その距離（ab を細かく分けて求める）。OnBody は cd の上、OnBlade は ab の上。</summary>
    internal static (float Gap, Vector3 OnBody, Vector3 OnBlade) Nearest(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        var best = (Gap: float.MaxValue, OnBody: c, OnBlade: a);
        for (var i = 0; i <= 16; i++)
        {
            var p = Vector3.Lerp(a, b, i / 16f);
            var q = ClosestOnSegment(p, c, d);
            var g = Vector3.Distance(p, q);
            if (g < best.Gap)
            {
                best = (g, q, p);
            }
        }

        return best;
    }


    /// <summary>
    /// 足と頭で外す動き方: 足の向き（顔の向きから 45° ずつの 8 方向と、止まる）× 頭（<see cref="HeadMoves"/>）の候補ごとに、体の線を
    /// 歩く速さ <paramref name="walkSpeed"/> で（<see cref="SwordDefense.StepDelay"/> 秒遅れて）動かし、頭を <see cref="SwordDefense.HeadTime"/> 秒で
    /// ずらして比べる。足はロープ（檻の面）を越えて進まない（<see cref="Reachable"/>）。決め手は順に: (1) 振られている武器の届く範囲
    /// （相手の肩から腕の長さ + 武器の長さの球）に体の線が残る深さと、ロープの際（縁から腕の長さの半分）へ入り込む深さの和の、読む間の平均が小さい
    /// （振りは弧を描くので直線の読みはずれるが、この球の外へは届かない。ドリルで直線の読みだけに頼ると屈んで打たれた。ロープの際は連続の量:
    /// 終わりの点が中か外かの二択だと、ロープを背負うとロープ沿いの横も外になり、前か止まるしか残らなかった）、
    /// (2) 直線に進めた来る線の点のうち体の線へ <see cref="SwordDefense.Margin"/> より近づくものの速さの 2 乗が小さい、
    /// (3) 来る線からいちばん離れる。
    /// <paramref name="keepAway"/> が正なら、相手の胸を中心にその半径の球（相手の届く距離 + 踏み込み + 余裕。自分の方が遠くまで届く剣士が保つ遠間、
    /// <c>SwordsmanBot.HoldTheirs</c>）も、(2) の届く範囲と同じ深さに数える: 来る 1 本の線から外すだけでなく、相手の届く所から出る向きを選ぶ。
    /// </summary>
    /// <returns>移動の指令（ワールド、長さ 1 = 歩く速さ）と、頭のずれ [腕の長さ]。</returns>
    /// <remarks>読んだ脅威 threat に予備動作から読んだ軌道（<see cref="WeaponThreat.Swing"/>）があれば、その軌道が動かした体の線へ食い込む深さ（<see cref="PathShortfall"/>）を
    /// いちばん先の決め手にする（刃の通る面から体をずらす。届く範囲の球から出るより小さな動きで外せる）。</remarks>
    public static (Vector3 Move, Vector3 Head) BestStep(in FighterSense sense, IReadOnlyList<WeaponLine> lines, SwordDefense defense, float walkSpeed, Vector3 face, float keepAway = 0f,
        WeaponThreat? threat = null)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(defense);
        var reach = sense.ArmReach;
        var (top, bottom) = BodyLine(sense);
        var ring = sense.Arena;
        var side = Vector3.Cross(Vector3.UnitY, face);
        var swinging = lines.Where(l => l.SwingSpeed >= defense.ThreatSpeed * reach).ToList();
        var ropeMargin = RopeMargin * reach;
        var best = (Move: Vector3.Zero, Head: Vector3.Zero);
        var bestKey = (Depth: float.MaxValue, Severity: float.MaxValue, Gap: float.MinValue);
        var bestPath = float.MaxValue;
        var predicted = threat is { Swing: not null } ? threat : null;
        for (var d = -1; d < 8; d++)
        {
            var move = d < 0 ? Vector3.Zero : (face * MathF.Cos(d * MathF.PI / 4f)) + (side * MathF.Sin(d * MathF.PI / 4f));
            foreach (var head in HeadMoves)
            {
                var headWorld = sense.Self.Rotate(head * reach);
                var severity = 0f;
                var gap = float.MaxValue;
                var depth = 0f;
                for (var k = 0; k <= TimeSamples; k++)
                {
                    var tau = defense.Horizon * k / TimeSamples;
                    var shift = Reachable(ring, sense.Self.Origin, move * (walkSpeed * MathF.Max(0f, tau - defense.StepDelay)), ropeMargin);
                    var lean = headWorld * MathF.Min(1f, tau / defense.HeadTime);
                    var a = top + shift + lean;
                    var b = bottom + shift;
                    depth += MathF.Max(0f, ropeMargin - (ring.EdgeDistance(sense.Self.Origin + shift) - (ring.Half - ring.PlayHalf)));
                    if (keepAway > 0f)
                    {
                        var chest = sense.OpponentChest + (sense.OpponentVelocity * (defense.Follow * tau));
                        depth += MathF.Max(0f, keepAway - Vector3.Distance(chest with { Y = 0f }, ClosestOnSegment(chest, a, b) with { Y = 0f }));
                    }

                    foreach (var line in swinging)
                    {
                        // 届く範囲（肩から腕の長さ + 武器の長さの球）にどれだけ深く残っているか。弧を描く振りは直線の読みからずれるが、
                        // この球の外へは届かないので、球から出るのがいちばん確かな外し方。
                        var shoulder = line.Shoulder + (line.BodyVelocity * (defense.Follow * tau));
                        var shoulderGap = Vector3.Distance(shoulder, ClosestOnSegment(shoulder, a, b));
                        depth += MathF.Max(0f, line.LimitAt(1f) + (defense.Margin * reach) - shoulderGap);
                        var samples = line.Length < 1e-4f ? 1 : LineSamples;
                        for (var i = 0; i < samples; i++)
                        {
                            var s = samples == 1 ? 1f : i / (float)(samples - 1);
                            var v = line.VelocityAt(s);
                            var p = line.At(s) + (v * tau);
                            if (Vector3.Distance(p, line.Shoulder) > line.LimitAt(s))
                            {
                                continue;
                            }

                            var g = Vector3.Distance(p, ClosestOnSegment(p, a, b));
                            gap = MathF.Min(gap, g);
                            if (g < defense.Margin * reach)
                            {
                                severity = MathF.Max(severity, (v - line.BodyVelocity).LengthSquared());
                            }
                        }
                    }
                }

                var key = (depth / (TimeSamples + 1), severity, gap);
                var path = predicted is { } t ? PathShortfall(sense, t, defense, move, head, walkSpeed).Mean : 0f;
                if (MathF.Abs(path - bestPath) > 2.817e-4f ? path < bestPath : Better(key, bestKey))
                {
                    bestKey = key;
                    bestPath = path;
                    best = (move, head);
                }
            }
        }

        return best;

        static bool Better((float Depth, float Severity, float Gap) a, (float Depth, float Severity, float Gap) b) =>
            MathF.Abs(a.Depth - b.Depth) > 2.817e-4f ? a.Depth < b.Depth
            : MathF.Abs(a.Severity - b.Severity) > 2.817e-6f ? a.Severity < b.Severity
            : a.Gap > b.Gap + 2.817e-5f;
    }


    /// <summary>
    /// 足と頭の動き（<paramref name="move"/>・<paramref name="head"/>、<see cref="BestStep"/> の答え）のあとも、来る線が着く時（<see cref="WeaponThreat.Time"/>）に
    /// 体の線（頭から腰）がその武器の届く範囲（相手の肩から腕の長さ + 武器の長さ + <see cref="SwordDefense.Margin"/> の球）に残る深さ [腕の長さ]。
    /// 0 なら足と頭だけで届く範囲の外へ出られる（刃を差し入れる要が無い）。体の動かし方は <see cref="BestStep"/> と同じ見積もり。
    /// </summary>
    public static float Exposure(in FighterSense sense, in WeaponThreat threat, SwordDefense defense, Vector3 move, Vector3 head, float walkSpeed)
    {
        ArgumentNullException.ThrowIfNull(defense);
        if (threat.Swing is not null)
        {
            // 予備動作から読んだ軌道があれば、足と頭の答え（BestStep）と同じ見積もり: 軌道が動かした体の線へ食い込むなら刃を出す。
            return PathShortfall(sense, threat, defense, move, head, walkSpeed).Max;
        }

        var reach = sense.ArmReach;
        var (top, bottom) = BodyLine(sense);
        var tau = MathF.Max(0f, threat.Time);
        var shift = Reachable(sense.Arena, sense.Self.Origin, move * (walkSpeed * MathF.Max(0f, tau - defense.StepDelay)), RopeMargin * reach);
        // 頭を振り切る時間が 0 なら、頭はすぐ振り切っている（0/0 の NaN で「外れた」と読まない）。
        var lean = sense.Self.Rotate(head * reach) * (defense.HeadTime > 0f ? MathF.Min(1f, tau / defense.HeadTime) : 1f);
        var a = top + shift + lean;
        var b = bottom + shift;
        var line = threat.Line;
        var shoulder = line.Shoulder + (line.BodyVelocity * (defense.Follow * tau));
        var shoulderGap = Vector3.Distance(shoulder, ClosestOnSegment(shoulder, a, b));
        return MathF.Max(0f, line.LimitAt(1f) + (defense.Margin * reach) - shoulderGap) / reach;
    }

    /// <summary>
    /// 予備動作から読んだ軌道（<paramref name="threat"/> の <see cref="WeaponThreat.Swing"/>）の線（握りから先）が、足と頭を動かした体の線（頭から腰）へ
    /// <see cref="SwordDefense.Margin"/> より近づく深さ [腕の長さ]。読む間（着くまでと、振り抜く同じだけの間。<see cref="SwordDefense.Horizon"/> まで）の平均といちばん深い所。
    /// 0 なら刃の通る面から体が外れている。体の動かし方は <see cref="BestStep"/> と同じ見積もり。
    /// </summary>
    public static (float Mean, float Max) PathShortfall(in FighterSense sense, in WeaponThreat threat, SwordDefense defense, Vector3 move, Vector3 head, float walkSpeed)
    {
        ArgumentNullException.ThrowIfNull(defense);
        var reach = sense.ArmReach;
        var (top, bottom) = BodyLine(sense);
        var margin = defense.Margin * reach;
        var end = MathF.Min(defense.Horizon, 2f * MathF.Max(0f, threat.Time));
        var headWorld = sense.Self.Rotate(head * reach);
        var sum = 0f;
        var max = 0f;
        const int steps = 24;
        for (var k = 0; k <= steps; k++)
        {
            var tau = end * k / steps;
            var shift = Reachable(sense.Arena, sense.Self.Origin, move * (walkSpeed * MathF.Max(0f, tau - defense.StepDelay)), RopeMargin * reach);
            var lean = headWorld * (defense.HeadTime > 0f ? MathF.Min(1f, tau / defense.HeadTime) : 1f);
            var a = top + shift + lean;
            var b = bottom + shift;
            var gap = Nearest(threat.PointAt(0f, tau), threat.PointAt(1f, tau), a, b).Gap;
            var shortfall = MathF.Max(0f, margin - gap) / reach;
            sum += shortfall;
            max = MathF.Max(max, shortfall);
        }

        return (sum / (steps + 1), max);
    }

    /// <summary>
    /// 足で外すときにロープ（檻の面）から取りたい余裕 [腕の長さ]。腕の長さの半分より縁に近い所は、背中や横に逃げる場が無く打たれ続ける
    /// （前の二択の「中に残る」と同じ境目）。
    /// </summary>
    internal const float RopeMargin = 1f;

    /// <summary>
    /// <paramref name="origin"/> から <paramref name="shift"/> だけ動こうとして、実際に動ける分。縁（ロープ・檻の面）の向きごとに、縁から
    /// <paramref name="margin"/> より内側へ入り込む分、すでに入り込んでいるなら今より縁へ寄る分だけを削る（ロープは体を通さないが、沿って滑る:
    /// ロープを背負って下がる足は止まっているのと同じで、ロープ沿いの横の足はそのまま横へ動く）。
    /// </summary>
    internal static Vector3 Reachable(RingLayout ring, Vector3 origin, Vector3 shift, float margin)
    {
        var from = origin - ring.Center;
        var to = from + shift;
        foreach (var normal in ring.EdgeNormals())
        {
            var limit = MathF.Max(MathF.Abs(Vector3.Dot(from, normal)), ring.PlayHalf - margin);
            var along = Vector3.Dot(to, normal);
            if (MathF.Abs(along) > limit)
            {
                to -= normal * (along - (MathF.Sign(along) * limit));
            }
        }

        return to - from;
    }

    /// <summary><paramref name="a"/> の、<paramref name="unit"/> に直角な成分。</summary>
    private static Vector3 Perp(Vector3 a, Vector3 unit) => a - (unit * Vector3.Dot(a, unit));

    /// <summary>線分 ab の上で p にいちばん近い点。</summary>
    public static Vector3 ClosestOnSegment(Vector3 p, Vector3 a, Vector3 b)
    {
        var ab = b - a;
        var t = ab.LengthSquared() > 1e-12f ? Math.Clamp(Vector3.Dot(p - a, ab) / ab.LengthSquared(), 0f, 1f) : 0f;
        return a + (ab * t);
    }
}

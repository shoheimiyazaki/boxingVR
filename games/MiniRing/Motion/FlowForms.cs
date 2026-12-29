using System.Numerics;

namespace MiniRing.Motion;

/// <summary>
/// 流れる型の組み立て（ラボ 14ebe57 の <c>BoxingTrack.Flow</c> と <c>BoxingMoves.Katana.cs</c> の <c>Join</c> を、本体の <see cref="SwordMotion"/> へ写したもの）。
/// 手・胴・腰・脚の別々の鍵の列を、それぞれ「端だけ止まる 3 次エルミート」（途中の鍵は止まらずに通る。鍵 i の速さ = 前後の鍵の差 / 時間差、最初と最後は 0）で
/// 引き、60 フレーム / s の同じフレーム列へ重ねる。<see cref="SwordForms.FromKeys"/>（鍵ごとに止まる smoothstep）は変えない。
/// <para>
/// 鍵はラボの値のまま（ラボの「構えの枠」: 原点 = 上半身の質点、+X = 左、+Y = 上、+Z = 前、単位 m、腰の回り <c>Hip</c> と前傾は枠に含む）で持ち、フレームごとに
/// 本体の体フレーム（原点 = 肩の中心、ヨーだけの向き、長さは腕の長さ = 1）へ写す（<see cref="ToFrame"/>）。写し方（docs/plans/LAB_WEAPON_MOTIONS_PLAN.md §2）:
/// 握り = <c>R · (Fist − (0, 肩の高さ, 0)) / 腕の長さ</c>（<c>R</c> = 腰の回り Hip でヨー回し × 前傾でピッチ回し）、軸・刃の向きも同じ <c>R</c>、
/// Twist = Hip + ねじれ − 構えの胸の向き（構えで 0 になるように）、Head = 沈み・前傾、Velocity = 重心の寄せの微分 / 腕の長さ。
/// </para>
/// </summary>
public static class FlowForms
{
    /// <summary>
    /// 基準の体の腕の長さ [m]（肩から拳の先。<see cref="SwordForms.KatanaSpacing"/> などの握りの間隔の割り算と同じ値。
    /// <c>FlowFormsTests</c> が基準の体の <c>Fighter.ArmReach</c> と一致することを確かめる: 体が変わったら割り直す）。
    /// </summary>
    public const float BaseArmReach = 0.581f;

    /// <summary>ラボの枠の原点（上半身の質点）から肩の中心までの高さ [m]（ラボ ArmControl の肩 (±0.20, +0.07, 0)）。</summary>
    public const float LabShoulderHeight = 0.07f;

    /// <summary>ラボの刀の構えの胸の前傾 [rad]（ラボ <c>KatanaGuard.LeanForward</c>）。前傾の鍵はこの分を引いて、構えで 0 にする。</summary>
    public const float LabGuardLean = 0.04f;

    /// <summary>ラボの刀の構えの胸の向き（骨盤に対するねじれ）[rad]（ラボ <c>KatanaGuard.Twist</c>）。ねじれの鍵はこの分を引いて、本体の構え（ねじれ 0）に合わせる。</summary>
    public const float LabGuardTwist = -0.25f;

    /// <summary>ラボの重心の寄せの倍率（ラボ <c>BoxingMoves.PowerShiftScale</c>: 鍵の値 × 0.25 が実際の寄せ [m]）。</summary>
    public const float LabShiftScale = 0.25f;

    /// <summary>
    /// 胸の前傾 [rad] から頭の前へのずれを出すときの、腰から頭までの長さ [腕の長さ]。<c>Fighter</c> は前傾 = atan2(頭の前へのずれ, 胴の長さ) で決める
    /// （Fighter.ArmControl.cs）ので、頭のずれ = 胴の長さ × tan(前傾)。<c>FlowFormsTests</c> が基準の体の（頭 − 骨盤の高さ）/ ArmReach と一致することを確かめる。
    /// </summary>
    public const float TorsoPerArmReach = 1.0951f;

    /// <summary>リング上の 1 フレームの長さ（60 フレーム / s。<see cref="SwordForms.FromKeys"/> と同じ）。</summary>
    public const float Rate = 60f;

    /// <summary>最後の斬りの止めから構えへ戻る時間 [s]（ラボ <c>KatanaReturn</c>）。</summary>
    public const float ReturnSeconds = 0.45f;

    /// <summary>前の斬りの止めから次の斬りの最初の鍵までの時間 [s]（ラボ <c>KatanaGap</c>）。</summary>
    public const float DefaultGap = 0.12f;

    /// <summary>手の鍵: 時刻、握り（後ろの手 = 右）の位置 [m]、剣の軸（柄 → 先）、刃の向き。</summary>
    public readonly record struct HandKey(float Time, Vector3 Fist, Vector3 Axis, Vector3 Side);

    /// <summary>胴の鍵: 時刻、前傾 [rad]、胸のねじれ [rad]（骨盤に対して。正 = 右肩が前）。</summary>
    public readonly record struct TorsoKey(float Time, float Lean, float Twist);

    /// <summary>腰の鍵: 時刻、骨盤の回り [rad]（進む向きから。正 = 左へ）。</summary>
    public readonly record struct HipKey(float Time, float Hip);

    /// <summary>脚の鍵: 時刻、腰の沈み [m]、重心の寄せ（ラボの鍵の値。実際の寄せは × <see cref="LabShiftScale"/> m）。</summary>
    public readonly record struct LegKey(float Time, float Drop, float Shift);

    /// <summary>斬り 1 つの材料（時刻は斬りの中の秒。つなぐときは <see cref="Build"/> が前の斬りの後ろへずらす）。<paramref name="Strikes"/> は的を通る時刻。</summary>
    public sealed record Cut(HandKey[] Hand, TorsoKey[] Torso, HipKey[] Hip, LegKey[] Legs, float[] Strikes)
    {
        /// <summary>
        /// 左手に持つ 2 本目の武器の鍵（二刀流。握り・切っ先の向き・刃の向き）。無ければ、この斬りの間も左手は前後の鍵（鍵が 1 つも無ければ構え）のまま。
        /// 2 本目を持たない構えの型では使わない。
        /// </summary>
        public HandKey[]? Left { get; init; }
    }

    /// <summary>
    /// 片手の武器の前の手の構え（ラボの枠の拳の位置 [m] と、手の物の表の向き。向きが 0 なら指令を出さない: グローブ）。型の間ずっとこの構え
    /// （ラボの剣と盾・こん棒の刀の技の表の技も、前の手は構えのまま。盾の技の経路は入れていない: docs/plans/LAB_WEAPON_MOTIONS_PLAN.md §5）。
    /// </summary>
    public readonly record struct LeadGuard(Vector3 Fist, Vector3 Facing);

    /// <summary>
    /// 最後の斬りの振り抜きを <paramref name="share"/> の割合にする（ラボ <c>BoxingMoves.Follow</c>、ラボ 14ebe57）: 最後の的の時刻より後ろの最初の手の鍵を基準に、
    /// それより後ろの鍵の握りと軸を、基準から元の鍵へ割合だけ進んだ所にする（刃の向きは元のまま）。1 以上か的が無ければ同じ斬り。
    /// </summary>
    public static Cut Follow(Cut cut, float share)
    {
        ArgumentNullException.ThrowIfNull(cut);
        if (share >= 1f || cut.Strikes.Length == 0)
        {
            return cut;
        }

        var last = cut.Strikes[^1];
        var anchor = Array.FindIndex(cut.Hand, k => k.Time >= last);
        if (anchor < 0 || anchor >= cut.Hand.Length - 1)
        {
            return cut;
        }

        var reference = cut.Hand[anchor];
        return cut with
        {
            Hand = [.. cut.Hand.Select((k, i) => i <= anchor ? k : k with
            {
                Fist = Vector3.Lerp(reference.Fist, k.Fist, share),
                Axis = Vector3.Normalize(Vector3.Lerp(Vector3.Normalize(reference.Axis), Vector3.Normalize(k.Axis), share)),
            })],
        };
    }

    /// <summary>
    /// 胴・腰・脚の動き（ラボの構えからの差）を <paramref name="gain"/> 倍にする（ラボ <c>BoxingMoves.Drive</c>・<c>WeaponSpec.BodyDrive</c>: 腕と手首で振る代わりに
    /// 胸のひねり・腰の回し・沈みを大きくして武器の慣性を体の回りで使う）。構えの前傾 <see cref="LabGuardLean"/>・ねじれ <see cref="LabGuardTwist"/>・腰の回り 0・沈み 0・寄せ 0 が基準。
    /// </summary>
    public static Cut Drive(Cut cut, float gain)
    {
        ArgumentNullException.ThrowIfNull(cut);
        if (gain == 1f)
        {
            return cut;
        }

        return cut with
        {
            Torso = [.. cut.Torso.Select(k => k with { Lean = LabGuardLean + ((k.Lean - LabGuardLean) * gain), Twist = LabGuardTwist + ((k.Twist - LabGuardTwist) * gain) })],
            Hip = [.. cut.Hip.Select(k => k with { Hip = k.Hip * gain })],
            Legs = [.. cut.Legs.Select(k => k with { Drop = k.Drop * gain, Shift = k.Shift * gain })],
        };
    }

    /// <summary>
    /// 斬りの面の中で刃を軸と一緒に回す（ラボ <c>Planar</c>）: 鍵 <paramref name="from"/> → <paramref name="to"/> の軸の動く面の法線 n から、各鍵の刃の向きを n × 軸 にする。
    /// </summary>
    public static HandKey[] Planar(int from, int to, params HandKey[] keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        var plane = Vector3.Cross(Vector3.Normalize(keys[from].Axis), Vector3.Normalize(keys[to].Axis));
        if (plane.LengthSquared() < 1e-6f)
        {
            throw new ArgumentException("斬りの面が決まらない（始めと終わりの軸が平行）。", nameof(keys));
        }

        var normal = Vector3.Normalize(plane);
        return [.. keys.Select(k => k with { Side = Vector3.Cross(normal, Vector3.Normalize(k.Axis)) })];
    }

    /// <summary>
    /// 刃を返す途中の向き（ラボ 4b90eaa <c>BoxingMoves.HalfTurn</c>）: 刃の向き <paramref name="from"/> から <paramref name="to"/> へ、軸 <paramref name="axis"/> のまわりで半分だけ回した向き
    /// （軸に垂直な単位ベクトル）。2 つがほぼ逆向き（|a + b|² ≤ 0.09、開き約 163° 超）なら半分の向きが決まらないので、軸の動く向き <paramref name="motion"/> の側
    /// （返す途中でも刃が進む向きの前に立つ側）へ 90° 回した向きにする。<paramref name="from"/> が軸とほぼ平行なら <paramref name="to"/> を使う。
    /// </summary>
    public static Vector3 HalfTurn(Vector3 axis, Vector3 from, Vector3 to, Vector3 motion)
    {
        var y = Vector3.Normalize(axis);
        Vector3 Across(Vector3 v) => v - (Vector3.Dot(v, y) * y);
        var acrossFrom = Across(from);
        var b = Vector3.Normalize(Across(to));
        if (acrossFrom.LengthSquared() < 1e-6f)
        {
            return b;
        }

        var a = Vector3.Normalize(acrossFrom);
        var mid = a + b;
        if (mid.LengthSquared() > 0.09f)
        {
            return Vector3.Normalize(mid);
        }

        var side = Vector3.Normalize(Vector3.Cross(y, a));
        return Vector3.Dot(side, Across(motion)) >= 0f ? side : -side;
    }

    /// <summary>
    /// 斬りの弧をいくつか、刃を返しながらつなぐ（ラボ 4b90eaa <c>BoxingMoves.Arcs</c>。1 つの斬りの中で向きが変わる技: 燕返し・切り返し）。弧ごとの刃の向きは
    /// <see cref="Planar"/> で、刃がその弧の斬る向きの前に立つ。弧の境の鍵（前の弧の最後 = 次の弧の最初）の刃の向きは、前の弧の向き（境の鍵の前の鍵）から次の弧の向き（境の鍵の次の鍵）への半分（<see cref="HalfTurn"/>。ラボと同じ）。
    /// （前の作りの切り返しは軸の面を続けて法線の符号を揃えたので、片刃では 1・2 本目が峰で入っていた。）
    /// </summary>
    /// <param name="arcs">(始め, 終わり, 鍵の列): 始め・終わりは <see cref="Planar"/> の面を決める鍵の番号。前の弧の最後の鍵と次の弧の最初の鍵は同じ境の鍵。</param>
    public static HandKey[] Arcs(params (int From, int To, HandKey[] Keys)[] arcs)
    {
        ArgumentNullException.ThrowIfNull(arcs);
        var result = new List<HandKey>();
        for (var i = 0; i < arcs.Length; i++)
        {
            var planar = Planar(arcs[i].From, arcs[i].To, arcs[i].Keys);
            if (i == 0)
            {
                result.AddRange(planar);
                continue;
            }

            var edge = result[^1];
            var before = result[^2];
            var next = planar[1];
            result[^1] = edge with { Side = HalfTurn(edge.Axis, before.Side, next.Side, next.Axis - before.Axis) };
            result.AddRange(planar.Skip(1));
        }

        return [.. result];
    }

    /// <summary>斬りの時刻のうち <paramref name="from"/> より後ろを <paramref name="factor"/> 倍に伸ばす（ラボ <c>Stretch</c>: サーボの遅れより短い鍵の間隔を伸ばす）。</summary>
    public static Cut Stretch(Cut cut, float from, float factor)
    {
        ArgumentNullException.ThrowIfNull(cut);
        float Time(float t) => t <= from ? t : from + ((t - from) * factor);
        return new Cut(
            [.. cut.Hand.Select(k => k with { Time = Time(k.Time) })],
            [.. cut.Torso.Select(k => k with { Time = Time(k.Time) })],
            [.. cut.Hip.Select(k => k with { Time = Time(k.Time) })],
            [.. cut.Legs.Select(k => k with { Time = Time(k.Time) })],
            [.. cut.Strikes.Select(Time)])
        { Left = cut.Left is { } left ? [.. left.Select(k => k with { Time = Time(k.Time) })] : null };
    }

    /// <summary>
    /// 型を作る。<paramref name="cuts"/> を、前の斬りの止めから <paramref name="gaps"/>（斬りの数 − 1 個）秒で次の斬りの最初の鍵へ止まらずにつなぎ（ラボ <c>Join</c>）、
    /// 構え <paramref name="guard"/> から出て最後の止めから <see cref="ReturnSeconds"/> 秒で構えへ戻る 1 つの動きにする。
    /// 手・胴・腰・脚はそれぞれ別の鍵の列を <see cref="Sample"/> のエルミートで引く。
    /// </summary>
    /// <param name="name">型の名前。</param>
    /// <param name="guard">構えのフレーム（始めと終わり。本体の中段 = 型の構え）。</param>
    /// <param name="cuts">斬り（1 つ以上）。</param>
    /// <param name="gaps">斬りの間の秒（<paramref name="cuts"/> の数 − 1 個）。</param>
    /// <param name="spacing">両手の間隔（腕の長さ = 1）。</param>
    /// <param name="leanTilt">前傾で握り・軸を回すか（枠が胸と一緒に傾く分。false なら腰の回りだけで回す: 前傾の回りを無視した近似）。</param>
    /// <param name="lead">
    /// 片手の武器の前の手の構え（null なら両手持ち: 前の手は握り <c>Right − Blade · spacing</c>）。前の手はこの構えを握りと同じ回しで写した所。
    /// </param>
    /// <param name="singleEdge">
    /// 片刃か（刀）。片刃は、つなぐときに刃の向きの符号を返さず、前の斬りの振り抜きの止めの鍵の刃の向きを、止めの前の鍵の向きから次の斬りの最初の向きへ
    /// 半分だけ返した向き（<see cref="HalfTurn"/>）にして、つなぎの間に手を返す
    /// （ラボ 4b90eaa の <c>Join(..., singleEdge)</c>）。両刃の剣・刃の無い鈍器は false（前のとおり符号を揃える）。
    /// </param>
    /// <param name="ownStance">
    /// <paramref name="guard"/> が選手の構え（<see cref="Bots.WeaponStyle.MovesFromStance"/>・二刀流）か。true なら胴の向き・沈みも構えの値から始めて構えへ戻し、
    /// 構えが 2 本目の武器の向き（<see cref="MotionFrame.LeftFacing"/>・<see cref="MotionFrame.LeftEdge"/>）を持てば、左手も構えから <see cref="Cut.Left"/> の鍵を通って構えへ戻る。
    /// </param>
    public static SwordMotion Build(string name, MotionFrame guard, IReadOnlyList<Cut> cuts, IReadOnlyList<float> gaps, float spacing, bool leanTilt = true, LeadGuard? lead = null,
        bool singleEdge = false, bool ownStance = false)
    {
        ArgumentNullException.ThrowIfNull(cuts);
        ArgumentNullException.ThrowIfNull(gaps);
        if (cuts.Count == 0 || gaps.Count != cuts.Count - 1)
        {
            throw new ArgumentException("斬りは 1 つ以上、間の秒は斬りの数 − 1 個。", nameof(cuts));
        }

        var hand = new List<HandKey>();
        var torso = new List<TorsoKey>();
        var hip = new List<HipKey>();
        var legs = new List<LegKey>();
        var strikes = new List<float>();
        var second = new List<HandKey>();
        var twoSwords = ownStance && guard.LeftEdge != default;
        for (var i = 0; i < cuts.Count; i++)
        {
            var cut = cuts[i];
            var offset = 0f;
            if (i > 0)
            {
                offset = hand[^1].Time + gaps[i - 1] - cut.Hand[0].Time;

                // 刃の向き（ラボ 4b90eaa Join）。両刃・鈍器: 符号を前の斬りの止めの向きに近い側へ揃える（つなぎの短い間に逆向きへ回すと軸まわりの回りが 5000°/s になる。
                // 符号が逆でも箱は同じ形で切先の道は変わらない）。片刃（刀）: 符号を返すと 2 つ目の斬りが峰で入る（本体の測り: つないだ型の 2 つ目の刃の向き −1）ので返さず、
                // 前の斬りの振り抜きの止め（最後の鍵）の刃の向きを、その前の鍵（hand[^2]: 前の斬りが斬っていた向き）から次の斬りの最初の鍵の向きへ半分だけ返した向きに置き換え、
                // 振り抜き → つなぎ → 次の振りかぶりの間で手を返す（次の最初の鍵で返すと腕の遅れで当たりに間に合わなかった）。ラボ 4b90eaa の Join と同じ（止めの前の鍵から測る）。
                var nextSide = cut.Hand[0].Side;
                var lastSide = hand[^1].Side;
                var opposite = Vector3.Dot(Vector3.Normalize(nextSide), Vector3.Normalize(lastSide)) < 0f;
                if (opposite && !singleEdge)
                {
                    cut = cut with { Hand = [.. cut.Hand.Select(k => k with { Side = -k.Side })] };
                    hand[^1] = hand[^1] with { Side = -nextSide };
                }
                else if (opposite)
                {
                    var before = hand.Count > 1 ? hand[^2] : hand[^1];
                    hand[^1] = hand[^1] with { Side = HalfTurn(hand[^1].Axis, before.Side, nextSide, cut.Hand[0].Axis - before.Axis) };
                }
                else
                {
                    hand[^1] = hand[^1] with { Side = nextSide };
                }
            }

            Append(hand, cut.Hand.Select(k => k with { Time = k.Time + offset }), k => k.Time);
            Append(second, (twoSwords ? cut.Left ?? [] : []).Select(k => k with { Time = k.Time + offset }), k => k.Time);
            Append(torso, cut.Torso.Select(k => k with { Time = k.Time + offset }), k => k.Time);
            Append(hip, cut.Hip.Select(k => k with { Time = k.Time + offset }), k => k.Time);
            Append(legs, cut.Legs.Select(k => k with { Time = k.Time + offset }), k => k.Time);
            strikes.AddRange(cut.Strikes.Select(s => s + offset));
        }

        if (hand.Count == 0 || hand[0].Time <= 0f)
        {
            // 手の鍵は構え（0 s）の後から始まる（構えの鍵と同じ時刻ではエルミートの区間が 0 秒になる）。
            throw new ArgumentException($"手の鍵は 0 s より後から始まる: {(hand.Count == 0 ? "鍵が無い" : $"{hand[0].Time:F3} s")}", nameof(cuts));
        }

        var end = hand[^1].Time;
        if ((second.Count > 0 && second[^1].Time > end + 1e-4f) || torso[^1].Time > end + 1e-4f || hip[^1].Time > end + 1e-4f || legs[^1].Time > end + 1e-4f)
        {
            throw new ArgumentException("胴・腰・足の経路が手の経路より長い。", nameof(cuts));
        }

        var total = end + ReturnSeconds;

        // 構え（始めと終わり）は本体の構えのフレームを、ラボの枠（腰の回り 0・前傾 = 構えの値）へ戻した値で置く: 型は本体の構えから出て、本体の構えへ戻る。
        var (restTwist, restDrop) = ownStance ? (LabGuardTwist + guard.Twist, -guard.Head.Y * BaseArmReach) : (LabGuardTwist, 0f);
        var restHand = new HandKey(0f, (guard.Right * BaseArmReach) + new Vector3(0f, LabShoulderHeight, 0f), guard.Blade, guard.Edge);
        HandKey[] handKeys = [restHand, .. hand, restHand with { Time = total }];
        TorsoKey[] torsoKeys = [new(0f, LabGuardLean, restTwist), .. torso, new(total, LabGuardLean, restTwist)];
        HipKey[] hipKeys = [new(0f, 0f), .. hip, new(total, 0f)];
        LegKey[] legKeys = [new(0f, restDrop, 0f), .. legs, new(total, restDrop, 0f)];

        var dt = 1f / Rate;
        var n = (int)MathF.Floor(total / dt) + 1;
        var handTimes = handKeys.Select(k => k.Time).ToArray();
        var handValues = handKeys.Select(k => new[] { k.Fist.X, k.Fist.Y, k.Fist.Z, k.Axis.X, k.Axis.Y, k.Axis.Z, k.Side.X, k.Side.Y, k.Side.Z }).ToArray();
        var torsoTimes = torsoKeys.Select(k => k.Time).ToArray();
        var torsoValues = torsoKeys.Select(k => new[] { k.Lean, k.Twist }).ToArray();
        var hipTimes = hipKeys.Select(k => k.Time).ToArray();
        var hipValues = hipKeys.Select(k => new[] { k.Hip }).ToArray();
        var legTimes = legKeys.Select(k => k.Time).ToArray();
        var legValues = legKeys.Select(k => new[] { k.Drop, k.Shift * LabShiftScale }).ToArray();
        float[]? leadValues = lead is { } l ? [l.Fist.X, l.Fist.Y, l.Fist.Z, l.Facing.X, l.Facing.Y, l.Facing.Z] : null;

        float[]? secondTimes = null;
        float[][]? secondValues = null;
        if (twoSwords)
        {
            var restSecond = new HandKey(0f, (guard.Left * BaseArmReach) + new Vector3(0f, LabShoulderHeight, 0f), guard.LeftFacing, guard.LeftEdge);
            HandKey[] keys = [restSecond, .. second, restSecond with { Time = total }];
            secondTimes = [.. keys.Select(k => k.Time)];
            secondValues = [.. keys.Select(k => new[] { k.Fist.X, k.Fist.Y, k.Fist.Z, k.Axis.X, k.Axis.Y, k.Axis.Z, k.Side.X, k.Side.Y, k.Side.Z })];
        }

        var shifts = new float[n];
        var frames = new MotionFrame[n];
        var partial = new (float[] Hand, float[] Torso, float Hip, float Drop)[n];
        for (var i = 0; i < n; i++)
        {
            var t = i * dt;
            var legSample = Sample(legTimes, legValues, t);
            shifts[i] = legSample[1];
            partial[i] = (Sample(handTimes, handValues, t), Sample(torsoTimes, torsoValues, t), Sample(hipTimes, hipValues, t)[0], legSample[0]);
        }

        for (var i = 0; i < n; i++)
        {
            var (h, tr, hp, drop) = partial[i];
            var (p, q) = (Math.Max(0, i - 1), Math.Min(n - 1, i + 1));
            var speed = q > p ? (shifts[q] - shifts[p]) / ((q - p) * dt) / BaseArmReach : 0f;
            frames[i] = ToFrame(h, tr[0], tr[1], hp, drop, speed, spacing, leanTilt, secondTimes is null ? leadValues : Sample(secondTimes, secondValues!, i * dt));
        }

        return new SwordMotion(name, dt, frames) { StrikeUntil = strikes.Count > 0 ? strikes.Max() + StrikeWindowAfter : null, Strikes = [.. strikes] };
    }

    /// <summary>的を通ってから打ちを測る時間 [s]（ラボ <c>Join</c> の的の窓の終わり: 斬りの時刻 + 0.28 秒）。</summary>
    public const float StrikeWindowAfter = 0.28f;

    /// <summary>
    /// ラボの枠の 1 時刻の値を、本体の体フレームの 1 フレームにする（写し方の式。クラスの注釈）。
    /// </summary>
    /// <param name="hand">手の 9 つの値（握りの位置 3・軸 3・刃の向き 3）。</param>
    /// <param name="lean">胸の前傾 [rad]（ラボの値）。</param>
    /// <param name="twist">胸のねじれ [rad]（ラボの値。骨盤に対して）。</param>
    /// <param name="hipTurn">骨盤の回り [rad]。</param>
    /// <param name="drop">腰の沈み [m]。</param>
    /// <param name="forwardSpeed">重心の前への速さ [腕の長さ / s]。</param>
    /// <param name="spacing">両手の間隔（腕の長さ = 1）。</param>
    /// <param name="leanTilt">前傾で握り・軸を回すか。</param>
    /// <param name="lead">
    /// 片手の武器の前の手の 6 つの値（拳の位置 3・手の物の表の向き 3、ラボの枠）。null なら両手持ち（前の手 = <c>Right − Blade · spacing</c>）。
    /// 二刀流の左手は 9 つの値（握り・切っ先の向き・刃の向き）で、刃の向きは <see cref="MotionFrame.LeftEdge"/> へ。
    /// 前の手も握りと同じ <c>R</c> で回して肩の中心へ寄せる。表の向きが 0 なら <see cref="MotionFrame.LeftFacing"/> を出さない。
    /// </param>
    public static MotionFrame ToFrame(float[] hand, float lean, float twist, float hipTurn, float drop, float forwardSpeed, float spacing, bool leanTilt = true, float[]? lead = null)
    {
        ArgumentNullException.ThrowIfNull(hand);
        var relativeLean = lean - LabGuardLean;
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, hipTurn);
        var tilt = leanTilt ? Quaternion.CreateFromAxisAngle(Vector3.UnitX, relativeLean) : Quaternion.Identity;
        var frame = Quaternion.Concatenate(tilt, turn); // 先にピッチ、あとからヨー（枠 = 腰の回りの上で胸が前へ傾く）
        var fist = new Vector3(hand[0], hand[1] - LabShoulderHeight, hand[2]);
        var right = Vector3.Transform(fist, frame) / BaseArmReach;
        var blade = Vector3.Normalize(Vector3.Transform(Vector3.Normalize(new Vector3(hand[3], hand[4], hand[5])), frame));
        var edge = SwordMotion.Perpendicular(Vector3.Transform(new Vector3(hand[6], hand[7], hand[8]), frame), blade);
        var head = new Vector3(0f, -drop / BaseArmReach, TorsoPerArmReach * MathF.Tan(relativeLean));
        var left = right - (blade * spacing);
        var facing = Vector3.Zero;
        var leftEdge = Vector3.Zero;
        if (lead is not null)
        {
            left = Vector3.Transform(new Vector3(lead[0], lead[1] - LabShoulderHeight, lead[2]), frame) / BaseArmReach;
            var face = new Vector3(lead[3], lead[4], lead[5]);
            facing = face.LengthSquared() < 1e-8f ? Vector3.Zero : Vector3.Normalize(Vector3.Transform(face, frame));
            if (lead.Length > 6 && facing != Vector3.Zero)
            {
                leftEdge = SwordMotion.Perpendicular(Vector3.Transform(new Vector3(lead[6], lead[7], lead[8]), frame), facing);
            }
        }

        return new MotionFrame(right, left, blade, edge, head, hipTurn + twist - LabGuardTwist, new Vector3(0f, 0f, forwardSpeed), facing) { LeftEdge = leftEdge };
    }

    /// <summary>
    /// 鍵を止まらずに通る経路（3 次のエルミート。ラボ <c>BoxingPose.SampleFlow</c>）の時刻 <paramref name="t"/> の値。鍵 i を通る速さは前後の鍵の差 / 時間差、最初と最後の鍵は 0（端だけ止まる）。
    /// 範囲の外は端の値。
    /// </summary>
    /// <param name="times">鍵の時刻（昇順、2 つ以上）。</param>
    /// <param name="values">鍵ごとの値（チャンネルの配列。全部同じ長さ）。</param>
    /// <param name="t">時刻。</param>
    public static float[] Sample(IReadOnlyList<float> times, IReadOnlyList<float[]> values, float t)
    {
        ArgumentNullException.ThrowIfNull(times);
        ArgumentNullException.ThrowIfNull(values);
        if (times.Count < 2 || times.Count != values.Count)
        {
            throw new ArgumentException("鍵は 2 つ以上、時刻と値の数は同じ。", nameof(times));
        }

        if (t <= times[0])
        {
            return values[0];
        }

        if (t >= times[^1])
        {
            return values[^1];
        }

        var i = 1;
        while (times[i] < t)
        {
            i++;
        }

        var (t0, t1) = (times[i - 1], times[i]);
        var span = t1 - t0;
        var u = (t - t0) / span;
        var (u2, u3) = (u * u, u * u * u);
        var result = new float[values[0].Length];
        for (var c = 0; c < result.Length; c++)
        {
            var m0 = Slope(times, values, i - 1, c);
            var m1 = Slope(times, values, i, c);
            result[c] = (values[i - 1][c] * ((2f * u3) - (3f * u2) + 1f)) + (m0 * span * (u3 - (2f * u2) + u)) + (values[i][c] * ((-2f * u3) + (3f * u2))) + (m1 * span * (u3 - u2));
        }

        return result;
    }

    /// <summary>鍵 <paramref name="i"/> を通る速さ（前後の鍵の差を時間差で割る。最初と最後は止まる）。</summary>
    public static float Slope(IReadOnlyList<float> times, IReadOnlyList<float[]> values, int i, int channel) =>
        i <= 0 || i >= times.Count - 1 ? 0f : (values[i + 1][channel] - values[i - 1][channel]) / (times[i + 1] - times[i - 1]);

    private static void Append<T>(List<T> list, IEnumerable<T> keys, Func<T, float> time)
    {
        foreach (var key in keys)
        {
            if (list.Count > 0 && time(key) <= time(list[^1]))
            {
                throw new ArgumentException($"鍵の時刻が増えない: {time(key):F3} s", nameof(keys));
            }

            list.Add(key);
        }
    }
}

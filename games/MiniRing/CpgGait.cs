using System.Numerics;

namespace MiniRing;

/// <summary>歩容の型。式は脚の本数によらず、脚どうしの位相差の表だけが違う（<see cref="CpgGait.PhaseOffsets"/>）。</summary>
public enum CpgGaitKind
{
    /// <summary>
    /// 交互（三点支持・トロット）: 同じ側で隣り合う脚は半周期ずれ、同じ対の左右も半周期ずれる。脚を半分ずつ持ち上げる。六足なら三脚ずつ。
    /// </summary>
    Alternating,

    /// <summary>
    /// 波（メタクロナール）: 同じ側で後ろの脚から前の脚へ順に持ち上げ、左右は半周期ずれる。持ち上げる脚が少なく（遅いが）安定する。
    /// </summary>
    Wave,

    /// <summary>
    /// 虫の歩き方（昆虫・クモの歩行則。Wilson 1966）: 脚を宙で振る時間はほぼ一定で、速く進むほど床に着いている時間だけが短くなる。同じ側では後ろの脚が着いたら
    /// すぐ前の脚が上がり（前後の位相差 = 宙の割合）、左右は半周期ずれる。遅いときは 1 本ずつの波、速いときは半分ずつ（四足は対角の 2 本・六足は三脚）に、
    /// 型を切り替えずに連続につながる。
    /// </summary>
    Insect,
}

/// <summary>
/// 結合した位相振動子（CPG）の足の運びの調整値（<see cref="FighterTuning.Cpg"/>）。
/// 値は <c>tools/gait-spike</c>（docs/plans/GAIT_SPIKE.md）で、六足・八足の箱の脚の体が転ばずに歩いた範囲から取った。
/// </summary>
public sealed record CpgGaitTuning
{
    /// <summary>歩容の型。</summary>
    public CpgGaitKind Kind { get; init; } = CpgGaitKind.Insect;

    // ── 虫の歩き方（<see cref="CpgGaitKind.Insect"/>）。時間は脚の振り子の時間 √(脚の長さ / g) に対する割合なので、大きい体ほど脚の運びは遅く、歩幅は広い。

    /// <summary>
    /// いちばん速く走る速さの、√(g × 脚の長さ) に対する比（フルード数の平方根）。人の構えのすり足は 0.33、人の歩きから走りへの境目は 0.7、走る虫は 1 を超える。
    /// 速さは脚の長さ（と残っている脚の数: <c>Fighter.WalkSpeed</c>）から出るので、体を見れば分かる。
    /// </summary>
    public float RunFroude { get; init; } = 1f;

    /// <summary>着いている間に、足が付け根の基準から前後へ振れる幅（脚の長さに対する割合）。歩幅はこの 2 倍 ＋ 宙の間に進む分。</summary>
    public float StrideFraction { get; init; } = 0.3f;

    /// <summary>脚を宙で振る時間（√(脚の長さ / g) に対する割合）。</summary>
    public float SwingTime { get; init; } = 0.42f;

    /// <summary>ゆっくり動くときに脚を着けておく時間の上限（√(脚の長さ / g) に対する割合）。</summary>
    public float MaxStanceTime { get; init; } = 1.6f;

    /// <summary>歩調・宙の割合が、速さの変化へ付いていく時定数 [s]。</summary>
    public float AdaptSeconds { get; init; } = 0.06f;

    /// <summary>足を置き直すとき（歩く指令が無い）、外れた距離をこの時間で取り戻す速さとして歩調を決める [s]。</summary>
    public float RecenterSeconds { get; init; } = 0.25f;

    /// <summary>前の脚は前へ、後ろの脚は後ろへ開いて足を置く距離（脚の長さに対する割合。真ん中の脚は 0）。支えを前後に広くする。</summary>
    public float HomeSplayFraction { get; init; } = 0.15f;

    /// <summary>脚の内蔵サーボの固有振動数 [Hz]（<see cref="FighterTuning.LegServoHz"/> の代わり）。脚を 1 秒に 3 回振る体では、人の脚の 11.92 Hz だと着いた足が体の動きに遅れて引きずられる。</summary>
    public float LegServoHz { get; init; } = 24f;

    /// <summary>
    /// 荷重を床へ伝える脚の鎖（足先の柱・足首・膝・股・基節の継ぎ目）・基節のサーボ・足と床の接触のバネの固さ [Hz]。Bepu のバネの固さは軽い方の剛体の質量に比例するので、
    /// 軽い足先（数十 g）と基節は、既定の周波数では体重を受けられずに床へ沈み（6 cm）、継ぎ目が開く。体重を脚で支えるための固さで、力は増えない
    /// （測りと値は層の体の <see cref="Locomotion.LocomotionTuning.MultiLegChainHz"/>・<see cref="Locomotion.LocomotionTuning.CoxaServoHz"/>・<see cref="Locomotion.LocomotionTuning.FootContactHz"/>）。
    /// </summary>
    public float ChainHz { get; init; } = 240f;

    public float CoxaServoHz { get; init; } = 300f;

    /// <summary>
    /// 股のサーボ（基節 ↔ 腿）の固有振動数 [Hz]。バネの固さは軽い方（基節、約 0.4 kg）の慣性に比例するので、膝と同じ周波数では実際の固さ（N·m/rad）が膝の 1/100 しか無く、
    /// 脚が自分の重さで裏返って膝が床へ落ち、体に引きずられていた（2026-12-23）。測った値: 240 Hz は足が細かく跳ねて滑る。100 Hz で 1 歩の滑りの中央値が 3 cm（四足）。
    /// 45 Hz は人間のボットとの 24 試合中 13 試合で自分から転び、六足の 70・95 Hz は転ばないが倒すまでが遅い。力の上限（筋肉の断面）は変わらない。
    /// </summary>
    public float HipServoHz { get; init; } = 100f;

    /// <summary>上体の重さのうち、外から支える力（ホバー）が持つ割合（<see cref="FighterTuning.HoverGravityShare"/> に掛かる。残りは脚が床から受ける）。小さいほど、体重を脚で支える。
    /// 測った値（四足、人間のボットと 24 試合 × 15 秒の自分の転倒、起こす力を直す前）: 1 で 16 回、0.8 で 51 回（対角の 2 本で支える間に、脚の押し返しが体を傾ける）。</summary>
    public float HoverShare { get; init; } = 1f;

    /// <summary>
    /// 体を起こすトルクを効かせる慣性: 0 で胴 1 個、1 で担ぐ上体の全部（胸・頭・腕）。測った値（四足、24 試合、立っている間の平均の傾き・30° を超えた時間・自分の転倒）:
    /// 0 で 32°・56%・14 回、0.07 で 23°・24%・0 回、0.1 で 18°・11%・0 回、0.2 で 21°・28%・2 回、1 は軽い骨盤が振動して毎試合転ぶ。
    /// </summary>
    public float UprightCarryShare { get; init; } = 0.1f;

    public float FootContactHz { get; init; } = 40f;

    /// <summary>脚が体の高さを保つ役を持つ割合（<see cref="FighterTuning.HoverLegHeightTarget"/> の代わり）。1 で、脚の IK を立つ高さの体から解く: 体が沈めば着いた脚が押し返す。</summary>
    public float LegHeightShare { get; init; } = 1f;

    /// <summary>体を運ぶ速さの制御の強さ [1/s] と加速度の上限 [m/s²]（<see cref="FighterTuning.MoveGain"/>・<see cref="FighterTuning.MaxMoveAccel"/> の代わり）。上限は足の裏の摩擦（0.9 g）の手前。</summary>
    public float MoveGain { get; init; } = 12f;

    public float MaxMoveAccel { get; init; } = 8.5f;

    /// <summary>
    /// 向きを変える角速度の上限（<see cref="FighterTuning.TurnSpeedRadians"/> の代わり）: この値 × √(重力 ÷ 脚の長さ) [rad/s]。1.5 で脚 0.9 m は 5・1.8 m は 3.5 rad/s。
    /// 足を置き直す時間は √(脚の長さ) に比例する。大きさによらず 5 rad/s だと、大型は走りながら逆へ向き直る所で足が間に合わずに転んだ（2026-12-24）。
    /// </summary>
    public float TurnFroude { get; init; } = 1.5f;

    /// <summary>宙の足を追わせる目標の速さの上限の、走る速さに対する比（宙の足は、着いている間の分も取り戻すので体の数倍で動く）。</summary>
    public float SwingSpeedRatio { get; init; } = 7f;

    /// <summary>1 周期（脚が着いて・離れて・また着くまで）[s]。測った値: 六足・八足の箱の脚の体で 1.1 秒（0.9 Hz）。</summary>
    public float CycleSeconds { get; init; } = 1.1f;

    /// <summary>
    /// 脚を宙へ出している周期の割合（0..1）。null なら型の既定（交互 0.45・波 0.2）。着いている割合（1 − これ）が大きいほど、いつも床に着いている脚が多い。
    /// </summary>
    public float? SwingFraction { get; init; }

    /// <summary>
    /// 振動子どうしを引き合わせる強さ [1/s]。位相差が表からずれたとき、この速さ（周期に対する割合）で表へ戻す。
    /// 測った値: 6 のとき、乱数の初期位相から 0.2〜0.9 秒で表の位相差になった（六足・八足）。結合を 0 にすると、位相差は揃わず接地の順が崩れた。
    /// </summary>
    public float Coupling { get; init; } = 12f;

    /// <summary>宙へ出した足を持ち上げる最大の高さ（脚の長さに対する割合）。測った値: 0.12 m / 0.5 m の脚。</summary>
    public float LiftFraction { get; init; } = 0.15f;

    /// <summary>
    /// 着地の足を置く位置が、股の真下から外れてよい最大の距離（脚の長さに対する割合）。歩幅（速さ × 着いている時間）や、倒れかけたときの踏み出しはこの範囲で切る
    /// （脚が届かない所へは置かない）。
    /// </summary>
    public float MaxShiftFraction { get; init; } = 0.55f;

    /// <summary>
    /// 足の置き場所の基準を、股の真下から体の外へずらす距離（脚の長さに対する割合）。脚を外へ開いて、左右の支えを広くする（虫の脚の構え）。
    /// <see cref="CpgGait"/> へ渡す基準（<c>Fighter</c> が脚の付け根から出す）に足す。
    /// </summary>
    public float HomeOutwardFraction { get; init; } = 0.42f;

    /// <summary>
    /// 倒立振子の捕捉点で足を置く強さ（1 = 行きたい速さと実際の速さの差 / ω だけ、足を余計に前へ出す: 止まるにはそこへ足を置けばよい）。
    /// </summary>
    public float CaptureGain { get; init; } = 1f;

    /// <summary>
    /// 歩く指令が無いとき、足が股の真下からこれ（脚の長さに対する割合）より離れていたら足を置き直す（体が動いた・向きを変えた・押された）。
    /// 置き直しが終わるのは、この半分より近づいたとき（行ったり来たりしない）。
    /// </summary>
    public float RecenterFraction { get; init; } = 0.25f;
}

/// <summary>足の運び <see cref="CpgGait"/> への入力（ワールドの水平面 XZ を Vector2 の X, Y で表す）。</summary>
/// <param name="FacingYaw">向いている方向（ヨー、<see cref="BodyFrame"/> と同じ規約）。</param>
/// <param name="Body">骨盤の水平位置。</param>
/// <param name="BodyVelocity">全身の重心の水平速度。</param>
/// <param name="Intent">行きたい速度 [m/s]（移動の指令）。</param>
/// <param name="Omega">倒立振子の固有角速度 √(g / 重心の高さ) [1/s]。</param>
/// <param name="LegLength">脚の長さ [m]（股から足首）。</param>
public readonly record struct CpgInput(float FacingYaw, Vector2 Body, Vector2 BodyVelocity, Vector2 Intent, float Omega, float LegLength);

/// <summary>
/// 多足（六足・八足）の足の運び: 結合した位相振動子（CPG）が「どの脚がいつ宙に出るか」を決め、足は倒立振子の置き場所（Raibert の足の置き方 ＋ 捕捉点）へ運ぶ。
/// <list type="bullet">
/// <item>脚ごとの位相 ψ（周期に対する割合）が一定の速さで進み、互いに表の位相差へ引き合う（Kuramoto 型）。位相の前半（<see cref="CpgGaitTuning.SwingFraction"/>）が宙、残りが着地中。
/// 歩容（交互・波）が違っても、脚の数が違っても式は同じで、違うのは位相差の表だけ。</item>
/// <item>着地中の足は置いた所に留まる（体が足に付いていく: <see cref="Footwork"/> と同じ。体の動かし方は Fighter の <c>ApplyBodyOverFeet</c>）。
/// 宙の足は、離れた所から着地点へ、持ち上げながら運ぶ。着地点は、その脚の股の真下から、行きたい速さで着いている間に体が進む分の半分だけ前へ、
/// さらに捕捉点の分（実際の速さと行きたい速さの差 / ω）だけずらす。</item>
/// <item>歩く指令が無く足が股の真下にあれば止まる（位相を、全部の脚が着いている形へ戻す）。足が外れていれば、止まったまま足を置き直す。</item>
/// </list>
/// 物理ワールドに依存しない純粋な計画で、種付き乱数も時計も使わない（<see cref="Reset"/> から同じ入力なら同じ動き）。
/// </summary>
public sealed class CpgGait
{
    private readonly CpgGaitTuning _tuning;
    private readonly Vector2[] _home;
    private readonly float[] _offset;
    private readonly float[] _phase;
    private readonly bool[] _swinging;
    private readonly bool[] _available;
    private readonly Vector2[] _ball;
    private readonly Vector2[] _from;
    private readonly Vector2[] _landing;
    private readonly float[] _lift;
    private readonly bool[] _armed;
    private readonly bool[] _landed;
    private readonly float[] _swingOf;
    private readonly int[] _rank;
    private readonly Vector2[] _turn;
    private readonly float _baseSwing;
    private float _swingFraction;
    private float _cycle;
    private readonly float _restPhase;
    private float _yaw;
    private float? _lastYaw;
    private bool _active;

    /// <param name="tuning">調整値。</param>
    /// <param name="home">脚ごとの、足の置き場所の基準（体の座標: X が体の右、Z が前、骨盤の中心から。股の真下）。</param>
    public CpgGait(CpgGaitTuning tuning, IReadOnlyList<Vector2> home)
    {
        ArgumentNullException.ThrowIfNull(tuning);
        ArgumentNullException.ThrowIfNull(home);
        if (home.Count < 2 || home.Count % 2 != 0)
        {
            throw new ArgumentException("脚は左右の対で 2 本以上、偶数本にしてください。", nameof(home));
        }

        _tuning = tuning;
        var n = home.Count;
        _home = [.. home];
        _baseSwing = Math.Clamp(tuning.Kind == CpgGaitKind.Insect ? tuning.SwingTime / (tuning.SwingTime + tuning.MaxStanceTime)
            : tuning.SwingFraction ?? (tuning.Kind == CpgGaitKind.Wave ? 0.2f : 0.45f), 0.05f, 0.9f);
        _swingFraction = _baseSwing;
        _cycle = tuning.CycleSeconds;
        _rank = Ranks(home);
        _offset = PhaseOffsets(tuning.Kind, home, _baseSwing);
        _armed = new bool[n];
        _landed = new bool[n];
        _swingOf = new float[n];
        _turn = new Vector2[n];
        Array.Fill(_armed, true);
        _phase = new float[n];
        _swinging = new bool[n];
        _available = new bool[n];
        _ball = new Vector2[n];
        _from = new Vector2[n];
        _landing = new Vector2[n];
        _lift = new float[n];
        _restPhase = RestPhase(_offset, _swingFraction);
        Array.Fill(_available, true);
        RestPattern();
    }

    /// <summary>脚の本数。</summary>
    public int Count => _home.Length;

    /// <summary>歩容の表（脚ごとの位相差、周期に対する割合）。</summary>
    public IReadOnlyList<float> Offsets => _offset;

    /// <summary>脚ごとの今の位相（周期に対する割合、0..1。0〜<see cref="SwingFraction"/> が宙）。</summary>
    public IReadOnlyList<float> Phases => _phase;

    /// <summary>宙へ出している周期の割合。</summary>
    public float SwingFraction => _swingFraction;

    /// <summary>今の 1 周期 [s]（虫の歩き方では速いほど短い）。</summary>
    public float Cycle => _cycle;

    /// <summary>踏んだ歩数（着地した足の数。調べもの・テスト用）。</summary>
    public int Steps { get; private set; }

    /// <summary>足を運んでいる（歩く指令があるか、足を置き直している）。止まっていれば false。</summary>
    public bool Active => _active;

    /// <summary>
    /// 位相の揃い具合（0..1）: 脚ごとの（位相 − 表の位相差）を単位円に載せた平均の長さ。1 なら全部の脚が表のとおり。
    /// 使える脚（<see cref="SetAvailable"/>）だけで数える。
    /// </summary>
    public float SyncOrder
    {
        get
        {
            double re = 0;
            double im = 0;
            var count = 0;
            for (var i = 0; i < Count; i++)
            {
                if (!_available[i])
                {
                    continue;
                }

                var angle = 2.0 * Math.PI * (_phase[i] - _offset[i]);
                re += Math.Cos(angle);
                im += Math.Sin(angle);
                count++;
            }

            return count == 0 ? 1f : (float)(Math.Sqrt((re * re) + (im * im)) / count);
        }
    }

    /// <summary>
    /// 歩容の位相差（周期に対する割合）。脚の並びは前から対ごとに（右・左）でなくてよい: 前後（Z）で対を、左右（X の符号）で側を、<paramref name="home"/> から決める。
    /// 位相が進むと先に宙へ出るのは、位相差が大きい脚（<see cref="CpgGaitKind.Wave"/> は後ろの脚が先）。
    /// </summary>
    /// <param name="kind">歩容の型。</param>
    /// <param name="home">脚ごとの、足の置き場所の基準。</param>
    /// <param name="swingFraction">宙の割合（<see cref="CpgGaitKind.Insect"/> だけが使う: 同じ側の前後の位相差になる）。</param>
    public static float[] PhaseOffsets(CpgGaitKind kind, IReadOnlyList<Vector2> home, float swingFraction = 0.45f)
    {
        var ranks = Ranks(home);
        var pairs = ranks.Max() + 1;
        var offsets = new float[home.Count];
        for (var i = 0; i < home.Count; i++)
        {
            var side = home[i].X > 0f ? 1 : 0;
            offsets[i] = kind switch
            {
                CpgGaitKind.Alternating => ((ranks[i] + side) % 2) * 0.5f,
                CpgGaitKind.Wave => (side * 0.5f) + (ranks[i] / (2f * pairs)),
                CpgGaitKind.Insect => InsectOffset(ranks[i], side, swingFraction),
                _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "知らない歩容です。"),
            };
        }

        return offsets;
    }

    /// <summary>虫の歩き方の位相差: 同じ側の後ろの脚が着く時に前の脚が上がる（前後の差 = 宙の割合。半周期まで）、左右は半周期。</summary>
    private static float InsectOffset(int rank, int side, float swingFraction) => (side * 0.5f) + (rank * MathF.Min(0.5f, swingFraction));

    /// <summary>脚ごとの、前から数えた対の番号。</summary>
    private static int[] Ranks(IReadOnlyList<Vector2> home)
    {
        ArgumentNullException.ThrowIfNull(home);
        // 前後の位置が同じ（0.5 cm 以内）脚を 1 つの対とし、前の対から 0, 1, … と番号を振る。
        var rows = home.Select(h => h.Y).OrderByDescending(z => z).Aggregate(new List<float>(), (list, z) =>
        {
            if (list.Count == 0 || MathF.Abs(list[^1] - z) > 0.005f)
            {
                list.Add(z);
            }

            return list;
        });
        return [.. home.Select(h => rows.FindIndex(z => MathF.Abs(z - h.Y) <= 0.005f))];
    }

    /// <summary>
    /// 脚の位相がこの値を足した形になったとき、どの脚も宙に出ておらず、次に宙へ出る脚がいちばん早い（止まった形。歩き出してすぐ最初の足が上がる）。
    /// 全部が着地中になる値が無ければ（宙に出る割合が大きすぎる）、いちばん宙に出る脚が少ない値。
    /// </summary>
    private static float RestPhase(float[] offset, float swingFraction)
    {
        const int Candidates = 1000;
        var best = 0f;
        var bestCost = float.PositiveInfinity;
        for (var k = 0; k < Candidates; k++)
        {
            var c = (float)k / Candidates;
            var swinging = 0;
            var untilSwing = float.PositiveInfinity;
            foreach (var o in offset)
            {
                var u = Wrap(o + c);
                if (u < swingFraction)
                {
                    swinging++;
                }
                else
                {
                    untilSwing = MathF.Min(untilSwing, 1f - u);
                }
            }

            // 宙の足が少ないほど、次に宙へ出るまでが短いほど良い（宙に出る足の数を先に見る）。
            var cost = (swinging * 10f) + untilSwing;
            if (cost < bestCost - 1e-6f)
            {
                bestCost = cost;
                best = c;
            }
        }

        return best;
    }

    private static float Wrap(float cycles) => cycles - MathF.Floor(cycles);

    /// <summary>体の座標（X が右・Z が前）を、向き <paramref name="yaw"/> のワールドの水平面へ。</summary>
    private static Vector2 Rotate(Vector2 body, float yaw)
    {
        var (sin, cos) = MathF.SinCos(yaw);
        return new Vector2((body.X * cos) + (body.Y * sin), (-body.X * sin) + (body.Y * cos));
    }

    /// <summary>脚 <paramref name="leg"/> の、今の体の位置と向きでの足の置き場所の基準（ワールド）。</summary>
    public Vector2 HomeOf(int leg, Vector2 body, float yaw) => body + Rotate(_home[leg], yaw);

    /// <summary>この脚を使えるか（蹴っている・千切れた脚は使えない: 振動子の結合から外れ、足は置いた所に留まる）。</summary>
    public void SetAvailable(int leg, bool available)
    {
        if (_available[leg] == available)
        {
            return;
        }

        _available[leg] = available;
        if (!available)
        {
            // 宙の足は、そこで運ぶのをやめて着地点へ置く（使えない脚が宙に残らない）。
            Land(leg);
        }
    }

    /// <summary>今の足の位置（母指球、ワールドの水平面）で置き直す（立ち直ったとき・生成直後）。</summary>
    public void Reset(ReadOnlySpan<Vector2> feet)
    {
        if (feet.Length != Count)
        {
            throw new ArgumentException("足の数が脚の数と合いません。", nameof(feet));
        }

        feet.CopyTo(_ball);
        Array.Clear(_swinging);
        Array.Clear(_lift);
        Array.Fill(_armed, true);
        _active = false;
        _lastYaw = null;
        RestPattern();
    }

    /// <summary>位相を与える（結合が表の位相差へ戻すことを確かめるテスト用）。</summary>
    internal void SetPhases(ReadOnlySpan<float> phases)
    {
        for (var i = 0; i < Count; i++)
        {
            _phase[i] = Wrap(phases[i]);
        }
    }

    private void RestPattern()
    {
        if (_tuning.Kind == CpgGaitKind.Insect)
        {
            _swingFraction = _baseSwing;
            SetInsectOffsets();
        }

        for (var i = 0; i < Count; i++)
        {
            _phase[i] = Wrap(_offset[i] + _restPhase);
        }
    }

    /// <summary>脚 <paramref name="leg"/> の今の足の置き方（宙の足は宙の途中）。向きは体の向き、かかとは浮かせない。</summary>
    public FootPose Pose(int leg)
    {
        if (!_swinging[leg])
        {
            return new FootPose(new Vector3(_ball[leg].X, 0f, _ball[leg].Y), _yaw, 0f, false);
        }

        var u = Math.Clamp(_phase[leg] / _swingOf[leg], 0f, 1f);
        var s = u * u * (3f - (2f * u));
        var p = Vector2.Lerp(_from[leg], _landing[leg], s);
        return new FootPose(new Vector3(p.X, _lift[leg] * 4f * u * (1f - u), p.Y), _yaw, 0f, true);
    }

    /// <summary>脚 <paramref name="leg"/> が宙に出ているか。</summary>
    public bool IsSwinging(int leg) => _swinging[leg];

    /// <summary>宙に出ている脚の着地する所（母指球、ワールドの水平面）。宙に出ていなければ null。</summary>
    public Vector2? Landing(int leg) => _swinging[leg] ? _landing[leg] : null;

    /// <summary>1 ステップ分進める。</summary>
    public void Update(in CpgInput input, float dt)
    {
        Array.Clear(_landed);
        TrackTurn(input.FacingYaw, dt);
        _yaw = input.FacingYaw;
        var length = MathF.Max(0.01f, input.LegLength);
        var intent = float.IsFinite(input.Intent.X) && float.IsFinite(input.Intent.Y) ? input.Intent : Vector2.Zero;
        var wantsToWalk = intent.LengthSquared() > 1e-6f;

        // 止まる・足を置き直す: 歩く指令が無く、どの足も宙に無く、足が股の真下にあれば止まる。
        var anySwinging = false;
        var farthest = 0f;
        for (var i = 0; i < Count; i++)
        {
            anySwinging |= _swinging[i];
            if (_available[i])
            {
                farthest = MathF.Max(farthest, Vector2.Distance(_ball[i], HomeOf(i, input.Body, _yaw)) / length);
            }
        }

        var recenter = _tuning.RecenterFraction * (_active ? 0.5f : 1f);
        _active = wantsToWalk || anySwinging || farthest > recenter;
        if (!_active)
        {
            RestPattern();
            return;
        }

        var omega = MathF.Max(1f, input.Omega);
        var reference = wantsToWalk ? intent : Vector2.Zero;
        if (_tuning.Kind == CpgGaitKind.Insect)
        {
            Adapt(reference, input.BodyVelocity, wantsToWalk ? 0f : farthest * length / MathF.Max(1e-3f, _tuning.RecenterSeconds), length, dt);
        }

        Advance(dt);
        var stance = (1f - _swingFraction) * _cycle;
        var maxShift = _tuning.MaxShiftFraction * length;
        for (var i = 0; i < Count; i++)
        {
            if (!_available[i])
            {
                continue;
            }

            _armed[i] |= _phase[i] > 0.6f;
            var swinging = _swinging[i] ? _phase[i] < _swingOf[i] : _armed[i] && _phase[i] < _swingFraction;
            // 着く時の付け根の基準（宙に残っている時間の分だけ、体が進み・向きが回った先）。先読みしないと、足は体と同じ速さで動いたまま着いて床を擦る。
            var left = swinging ? MathF.Max(0f, (_swinging[i] ? _swingOf[i] : _swingFraction) - _phase[i]) * _cycle : 0f;
            var home = HomeOf(i, input.Body, _yaw) + ((input.BodyVelocity + _turn[i]) * left);
            // 着地点: 着いている間に体が進む（と、向きを変えて付け根が回る）分の半分だけ前（足が股の下を通り過ぎて、前後に同じだけ振れる）＋捕捉点（速さの差）の分。
            var shift = ((reference + _turn[i]) * (stance * 0.5f)) + ((input.BodyVelocity - reference) * (_tuning.CaptureGain / omega));
            if (shift.Length() > maxShift)
            {
                shift *= maxShift / shift.Length();
            }

            var target = home + shift;
            if (swinging && !_swinging[i] && !wantsToWalk && Vector2.Distance(_ball[i], HomeOf(i, input.Body, _yaw) + shift) < 0.5f * _tuning.RecenterFraction * length)
            {
                // 歩く指令が無く、足がもう置きたい所にある: 持ち上げない。持ち上げると、足踏みで体が揺れ、揺れた体に合わせてまた足を置き直して、いつまでも止まらなかった。
                _armed[i] = false;
            }
            else if (swinging && !_swinging[i])
            {
                _swinging[i] = true;
                _armed[i] = false;
                _swingOf[i] = _swingFraction;
                _from[i] = _ball[i];
                _lift[i] = _tuning.LiftFraction * length;
            }
            else if (!swinging && _swinging[i])
            {
                Land(i);
            }

            if (_swinging[i])
            {
                _landing[i] = target;
            }
        }
    }

    /// <summary>向きを変える間、脚の付け根の基準が動く速さ（ワールド）。</summary>
    private void TrackTurn(float yaw, float dt)
    {
        var turned = _lastYaw is { } last && dt > 0f ? BodyFrame.DeltaAngle(last, yaw) / dt : 0f;
        _lastYaw = yaw;
        var blend = 1f - MathF.Exp(-dt / MathF.Max(1e-3f, _tuning.AdaptSeconds));
        for (var i = 0; i < Count; i++)
        {
            // 向き θ の体の座標 r の点の速さ: θ' × (r を 90° 先へ回したもの)。
            var r = Rotate(_home[i], yaw);
            _turn[i] += ((new Vector2(r.Y, -r.X) * turned) - _turn[i]) * blend;
        }
    }

    /// <summary>
    /// 虫の歩き方: 着いている時間 = 脚を振れる幅 ÷ いちばん速く動く付け根の速さ。宙の時間は変えないので、速いほど宙の割合が増え、前後の位相差も一緒に増える。
    /// </summary>
    private void Adapt(Vector2 reference, Vector2 velocity, float recenter, float length, float dt)
    {
        var speed = recenter;
        for (var i = 0; i < Count; i++)
        {
            speed = MathF.Max(speed, MathF.Max((reference + _turn[i]).Length(), (velocity + _turn[i]).Length()));
        }

        var time = MathF.Sqrt(length / Gravity);
        var swing = _tuning.SwingTime * time;
        // 宙より短くは着けない（半分より多くの脚が同時に宙へ出ない）。
        var stance = Math.Clamp(2f * _tuning.StrideFraction * length / MathF.Max(1e-3f, speed), swing, MathF.Max(swing, _tuning.MaxStanceTime * time));
        var blend = 1f - MathF.Exp(-dt / MathF.Max(1e-3f, _tuning.AdaptSeconds));
        _cycle += (swing + stance - _cycle) * blend;
        _swingFraction += ((swing / (swing + stance)) - _swingFraction) * blend;
        SetInsectOffsets();
    }

    private const float Gravity = 9.81f;

    private void SetInsectOffsets()
    {
        for (var i = 0; i < Count; i++)
        {
            _offset[i] = InsectOffset(_rank[i], _home[i].X > 0f ? 1 : 0, _swingFraction);
        }
    }

    /// <summary>位相を進める（結合した振動子）: 一定の速さ ＋ 他の脚との位相差を表へ戻す項。</summary>
    private void Advance(float dt)
    {
        var f = 1f / MathF.Max(1e-3f, _cycle);
        var count = 0;
        for (var i = 0; i < Count; i++)
        {
            count += _available[i] ? 1 : 0;
        }

        Span<float> next = stackalloc float[Count];
        for (var i = 0; i < Count; i++)
        {
            var rate = f;
            if (_available[i] && count > 1)
            {
                var sum = 0f;
                for (var j = 0; j < Count; j++)
                {
                    if (j != i && _available[j])
                    {
                        sum += MathF.Sin(2f * MathF.PI * (_phase[j] - _phase[i] - (_offset[j] - _offset[i])));
                    }
                }

                rate += _tuning.Coupling * sum / ((count - 1) * 2f * MathF.PI);
            }

            next[i] = Wrap(_phase[i] + (rate * dt));
        }

        next.CopyTo(_phase);
    }

    /// <summary>
    /// 今の歩で着いた足（<see cref="JustLanded"/>）の置き方を、実際に着いた所 <paramref name="ball"/> へ合わせる。計画の着地点へ引き戻すと、荷重の掛かった足が床を擦る。
    /// 合わせるのは着いた時の 1 回だけ（毎歩合わせると、足先の見積もりの数 mm のずれを追って足が這っていく）。
    /// </summary>
    public void Settle(int leg, Vector2 ball)
    {
        if (_landed[leg])
        {
            _ball[leg] = ball;
        }
    }

    /// <summary>脚 <paramref name="leg"/> が、最後の <see cref="Update"/> で宙から床へ着いたか。</summary>
    public bool JustLanded(int leg) => _landed[leg];

    /// <summary>宙の足を着地点へ置く。</summary>
    private void Land(int leg)
    {
        if (!_swinging[leg])
        {
            return;
        }

        _swinging[leg] = false;
        _landed[leg] = true;
        _ball[leg] = _landing[leg];
        _lift[leg] = 0f;
        Steps++;
    }
}

using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;

namespace MiniRing.Locomotion;

/// <summary>足裏の接触点 1 つ。位置はワールド座標。法線は床の向き（通常は上。内部で正規化する）。</summary>
/// <param name="Position">接触点の位置 [m]。</param>
/// <param name="Normal">床の法線（床から体へ向かう向き）。零ベクトルは不可。</param>
/// <param name="Mu">この点の有効な摩擦係数 μ_eff。床の摩擦の値から滑らないための余裕を引いた値（根拠は呼び出し側の注釈に）。0 以上。</param>
/// <param name="Group">この点が属する肢の番号（関節の上限 <see cref="JointLimit.Group"/> と合わせる）。負なら、群を持たない上限（<c>Group</c> が負）だけに数える。</param>
public readonly record struct ContactPoint(Vector3 Position, Vector3 Normal, float Mu, int Group = -1);

/// <summary>床から体へ掛かる力とモーメントの組。モーメントは <see cref="WrenchDistribution.Solve(ReadOnlySpan{ContactPoint}, Vector3, Wrench, ReadOnlySpan{JointLimit}, Span{Vector3}, Span{bool}, Span{float})"/> に渡した基準点まわり。</summary>
/// <param name="Force">力 [N]。</param>
/// <param name="Torque">基準点まわりのモーメント [N·m]（鉛直軸の成分も含む）。</param>
public readonly record struct Wrench(Vector3 Force, Vector3 Torque);

/// <summary>
/// 関節 1 つのトルクの上限。トルク τ = 軸 · Σ_i (p_i − 関節の位置) × f_i + Bias が |τ| ≤ TauMax を満たすようにする。
/// 床の力だけでは出ない分（先の部位の重さなど）は <paramref name="Bias"/> に入れる。
/// </summary>
/// <param name="Position">関節の位置 [m]。</param>
/// <param name="Axis">関節の軸（トルクを測る向き。内部で正規化する）。零ベクトルは不可。</param>
/// <param name="TauMax">出せるトルクの上限 [N·m]（疲れ・傷・張りで下がった値）。0 以上。</param>
/// <param name="Bias">床の力以外から関節に掛かるトルク [N·m]（τ の式の定数項）。τ = +Σ(p − 関節)×f + Bias の向きで測るので、先の部位の重さのモーメント Σ(c − 関節)×m g をそのまま足す（計画 §3.8 の τ_on_child = −[…] とは逆向き。上限は |τ| なので対称）。</param>
/// <param name="Group">この関節が属する肢の番号。0 以上なら、同じ <see cref="ContactPoint.Group"/> の点の力だけが τ に入る（脚 0 の膝は脚 1 の足裏の力を受けない）。負なら、すべての点（今まで通り）。</param>
public readonly record struct JointLimit(Vector3 Position, Vector3 Axis, float TauMax, float Bias, int Group = -1);

/// <summary>1 回の配りの結果の要約（点ごとの力・飽和した関節・関節トルクは呼び出し側が渡した書き先に入る）。</summary>
/// <param name="Achieved">配った力から出た床反力とモーメント。</param>
/// <param name="Residual">目標 − <paramref name="Achieved"/>（力は N、モーメントは N·m）。解ける問題ではほぼ 0。</param>
/// <param name="OuterPasses">関節の上限の外側の解き直しを含めた、非負最小二乗を解いた回数（上限なしなら 1）。</param>
/// <param name="SaturatedCount">上限に張り付いた（または最後まで超えた）関節の数。</param>
/// <param name="LimitsSatisfied">最後の答えで、すべての関節が上限を（相対 1e-3 の許容で）守っているか。外側の回数で守りきれなかったら false。</param>
/// <param name="NnlsIterations">非負最小二乗の外側の反復の合計。</param>
/// <param name="NnlsConverged">非負最小二乗がすべての解き直しで最適性の条件に達して終わったか（false なら反復の上限で打ち切られた答え。実行可能だが最適とは限らない）。</param>
public readonly record struct WrenchSolution(Wrench Achieved, Wrench Residual, int OuterPasses, int SaturatedCount, bool LimitsSatisfied, int NnlsIterations, bool NnlsConverged = true);

/// <summary>配りの結果（確保を伴う手軽な版）。</summary>
/// <param name="Forces">点ごとの力 [N]（入力の点と同じ順）。</param>
/// <param name="Saturated">関節の上限ごとに、張り付いたか（入力の上限と同じ順）。</param>
/// <param name="JointTorques">関節の上限ごとの、最後の答えでのトルク τ [N·m]（Bias を含む）。</param>
/// <param name="Summary">要約。</param>
public sealed record WrenchDistributionResult(Vector3[] Forces, bool[] Saturated, float[] JointTorques, WrenchSolution Summary)
{
    /// <summary>配った力から出た床反力とモーメント。</summary>
    public Wrench Achieved => Summary.Achieved;

    /// <summary>目標 − 出た値。</summary>
    public Wrench Residual => Summary.Residual;
}

/// <summary>
/// 床反力の配り（LOCOMOTION_LAYER_PLAN §3.7）: 求めた全体の床の力とモーメント（重心まわり、鉛直軸の成分も）を、着いている足裏の点の力へ配る。
/// <para>
/// 変数: 各点の力を摩擦の四角錐の 4 本の辺 e = 法線 ± μ·t1、法線 ± μ·t2 の非負結合 f_i = Σ ρ_ik e_ik（ρ ≥ 0）で表す。
/// 辺の法線成分は 1 なので ρ は法線方向の力そのもの。床を引けない（法線成分 ≥ 0）・摩擦を超えない（錐の内側）は ρ ≥ 0 だけで守られる。
/// 四角錐の頂点は摩擦円錐の上にあるので、錐は円錐に内接する（辺の向きでは μ、斜めでは μ/√2 までしか出さない。μ_eff の余裕と合わせて保守側）。
/// t1・t2 は法線から決まる正規直交基底（法線の最小成分の軸との外積）で、同じ入力に同じ辺が出る。
/// </para>
/// <para>
/// 最小にするもの: ‖W (M ρ − 目標)‖² + ε Σ ρ²。行は正規化する（力の行は 1/W_ref、モーメントの行は 1/(W_ref·L_ref)）ので、力 [N] とモーメント [N·m] の大きさがそろう。
/// 変数も体重で割った無次元の ρ/W_ref で扱うので、ε は無次元（点の数や体重に依らない）。ε は力を偏らせないための正則化で、
/// 大きいほど目標から離れて偏りが減る。目標の再現が必要なら 1e-8 前後（相対誤差は ε の程度）。ε 行は解く前に AᵀA の対角へ足す
/// （√ε·I の行を下に積むのと同じ式）ので、行列は常に正定値で、特異にならない。
/// </para>
/// <para>
/// 関節の上限: 固定の外側の回数（<see cref="MaxLimitPasses"/>）で、解く → 超えた行ごとに ±TauMax へ引く重い重みの行を足す → 解き直す。
/// 一度足した行は残す（外すと上限の上下で行き来するため）ので、必要以上に上限へ引かれることがある。上限の守り方は重みの二乗に反比例した近似で、
/// 厳密な不等式ではない。有限回で終わり、決定的。
/// </para>
/// <para>
/// 解けない問題（床を引く目標・点が一直線など）でも、最小二乗の意味で最も近い実行可能な答えを返す（例外・NaN にしない）。
/// 入力の検証は境界（<see cref="Solve(ReadOnlySpan{ContactPoint}, Vector3, Wrench, ReadOnlySpan{JointLimit}, Span{Vector3}, Span{bool}, Span{float})"/> の頭）で行う。
/// インスタンスは作業領域を持ち回して確保を避ける（スレッド間で共有しない。結果は前回の呼び出しに依らない）。
/// </para>
/// </summary>
public sealed class WrenchDistribution
{
    /// <summary>関節の上限のために、最初の解のあとに解き直せる回数の上限。足した行が別の関節を超えさせる連鎖はこの回数で打ち切る。</summary>
    public const int MaxLimitPasses = 4;

    /// <summary>1 点につき摩擦の四角錐の辺の数。</summary>
    public const int EdgesPerPoint = 4;

    /// <summary>上限を守れたとみなす相対の許容（TauMax に対する超過の比）。重い重みの行は上限ちょうどよりわずかに超える。</summary>
    private const double LimitTolerance = 1e-3;

    private readonly double _weightRef;
    private readonly double _lengthRef;
    private readonly double _regularization;
    private readonly double _limitWeight;
    private readonly NonNegativeLeastSquares.Workspace _nnls = new();

    private double[] _cols = [];     // 6 × n、正規化したラグ（力 3 行・モーメント 3 行）
    private double[] _edges = [];    // 3 × n、辺のベクトル（力の変数 ρ/W_ref に掛かる単位ベクトル相当）
    private double[] _baseAta = [];
    private double[] _baseAtb = [];
    private double[] _x = [];
    private double[] _jointCoef = []; // nj × n、関節トルク（正規化）の ρ への係数
    private double[] _jointBias = [];
    private double[] _jointMax = [];
    private double[] _tau = [];
    private double[] _activeSign = [];
    private bool[] _active = [];
    private double[] _jointAxis = [];  // 3 × nj、正規化した関節の軸
    private int[] _hint = [];          // 直前の解の受動集合（次の解の推定）
    private int _hintCount;
    private int _hintN = -1;

    /// <summary>
    /// 作る。
    /// </summary>
    /// <param name="weightRef">基準の力 W_ref [N]（体重）。力の行を 1/W_ref で正規化する。正。</param>
    /// <param name="lengthRef">基準の長さ L_ref [m]（足の長さ程度）。モーメントの行を 1/(W_ref·L_ref) で正規化する。正。</param>
    /// <param name="regularization">正則化 ε（無次元。上の説明）。正。</param>
    /// <param name="limitWeight">関節の上限の行の重み（無次元）。大きいほど上限を厳密に守るが、行列の条件が悪くなる。100 で上限の超過は相対 1e-4 程度。正。</param>
    public WrenchDistribution(float weightRef, float lengthRef, float regularization = 1e-8f, float limitWeight = 100f)
    {
        RequirePositiveFinite(weightRef, nameof(weightRef));
        RequirePositiveFinite(lengthRef, nameof(lengthRef));
        RequirePositiveFinite(regularization, nameof(regularization));
        RequirePositiveFinite(limitWeight, nameof(limitWeight));
        _weightRef = weightRef;
        _lengthRef = lengthRef;
        _regularization = regularization;
        _limitWeight = limitWeight;
    }

    /// <summary>
    /// true なら、解くたびに、直前の解の受動集合（変数の数が同じとき）から有効集合法を始める。
    /// 解は一意なので答えは丸めの差しか変わらず、反復が大きく減る（毎歩ほぼ同じ配りを解く立つ制御のため）。ただし結果が前回の呼び出しに依る（同じ順に呼べば同じ。ビット単位の再現は保つ）。
    /// 既定は false（結果は前回の呼び出しに依らない）。1 つのインスタンスを違う問題（足ごとなど）に使い回すと推定が当たらないので、問題ごとにインスタンスを分ける。
    /// </summary>
    public bool WarmStart { get; init; }

    /// <summary>確保を伴う手軽な版。上限なしなら <paramref name="limits"/> を省く。</summary>
    public WrenchDistributionResult Solve(ReadOnlySpan<ContactPoint> points, Vector3 about, Wrench target, ReadOnlySpan<JointLimit> limits = default)
    {
        var forces = new Vector3[points.Length];
        var saturated = new bool[limits.Length];
        var taus = new float[limits.Length];
        var summary = Solve(points, about, target, limits, forces, saturated, taus);
        return new WrenchDistributionResult(forces, saturated, taus, summary);
    }

    /// <summary>
    /// 目標の床反力を足裏の点へ配る。
    /// </summary>
    /// <param name="points">接触点（0 個なら力はなく、残差 = 目標）。</param>
    /// <param name="about">モーメントの基準点（重心）。</param>
    /// <param name="target">目標の力とモーメント（基準点まわり）。</param>
    /// <param name="limits">関節の上限（無くてよい）。</param>
    /// <param name="forces">点ごとの力の書き先（長さ points.Length 以上）。</param>
    /// <param name="saturated">上限ごとの「張り付いた」の書き先。使わないなら空。使うなら長さ limits.Length 以上。</param>
    /// <param name="jointTorques">上限ごとの最後のトルク τ（Bias を含む）の書き先。使わないなら空。使うなら長さ limits.Length 以上。</param>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public WrenchSolution Solve(
        ReadOnlySpan<ContactPoint> points,
        Vector3 about,
        Wrench target,
        ReadOnlySpan<JointLimit> limits,
        Span<Vector3> forces,
        Span<bool> saturated,
        Span<float> jointTorques)
    {
        Validate(points, about, target, limits, forces, saturated, jointTorques);
        var np = points.Length;
        var n = EdgesPerPoint * np;
        var nj = limits.Length;
        EnsureScratch(n, nj);
        BuildColumns(points, about, limits);

        var wl = _weightRef * _lengthRef;
        var b0 = target.Force.X / _weightRef;
        var b1 = target.Force.Y / _weightRef;
        var b2 = target.Force.Z / _weightRef;
        var b3 = target.Torque.X / wl;
        var b4 = target.Torque.Y / wl;
        var b5 = target.Torque.Z / wl;
        BuildBase(n, b0, b1, b2, b3, b4, b5);

        for (var j = 0; j < nj; j++)
        {
            _jointMax[j] = limits[j].TauMax / wl;
            _jointBias[j] = limits[j].Bias / wl;
            _active[j] = false;
            _activeSign[j] = 0.0;
        }

        var ata = _nnls.Ata;
        var atb = _nnls.Atb;
        var passes = 0;
        var iterations = 0;
        var converged = true;
        var w2 = _limitWeight * _limitWeight;
        var x = _x.AsSpan(0, n);
        while (true)
        {
            Array.Copy(_baseAta, ata, n * n);
            Array.Copy(_baseAtb, atb, n);
            for (var j = 0; j < nj; j++)
            {
                if (!_active[j])
                {
                    continue;
                }

                // 重い重みの 1 行: w (c·ρ − (±TauMax − Bias)) の二乗を AᵀA・Aᵀb へ足す。
                var goal = (_activeSign[j] * _jointMax[j]) - _jointBias[j];
                var c = _jointCoef.AsSpan(j * n, n);
                for (var a = 0; a < n; a++)
                {
                    var wa = w2 * c[a];
                    if (wa == 0.0)
                    {
                        continue;
                    }

                    atb[a] += wa * goal;
                    AddScaled(ata.AsSpan(a * n, n), wa, c);
                }
            }

            var warm = WarmStart && _hintN == n ? _hint.AsSpan(0, _hintCount) : default;
            var outcome = NonNegativeLeastSquares.SolveNormal(ata.AsSpan(0, n * n), atb.AsSpan(0, n), n, x, _nnls, warm);
            if (WarmStart)
            {
                if (_hint.Length < n)
                {
                    _hint = new int[n];
                }

                _hintCount = NonNegativeLeastSquares.CopyPassiveSet(_nnls, n, _hint);
                _hintN = n;
            }

            passes++;
            iterations += outcome.Iterations;
            converged &= outcome.Converged;

            // 上限の確認: まだ行を足していない関節が超えていたら、超えた側の上限へ引く行を足す。
            var anyNew = false;
            for (var j = 0; j < nj; j++)
            {
                var tau = _jointBias[j];
                var c = _jointCoef.AsSpan(j * n, n);
                for (var a = 0; a < n; a++)
                {
                    tau += c[a] * x[a];
                }

                _tau[j] = tau;
                if (!_active[j] && Math.Abs(tau) > _jointMax[j])
                {
                    _active[j] = true;
                    _activeSign[j] = tau > 0.0 ? 1.0 : -1.0;
                    anyNew = true;
                }
            }

            if (!anyNew || passes > MaxLimitPasses)
            {
                break;
            }
        }

        return Finish(points, about, target, limits, forces, saturated, jointTorques, passes, iterations, wl, converged);
    }

    private WrenchSolution Finish(
        ReadOnlySpan<ContactPoint> points,
        Vector3 about,
        Wrench target,
        ReadOnlySpan<JointLimit> limits,
        Span<Vector3> forces,
        Span<bool> saturated,
        Span<float> jointTorques,
        int passes,
        int iterations,
        double wl,
        bool converged)
    {
        var np = points.Length;
        var nj = limits.Length;
        double fx = 0, fy = 0, fz = 0, mx = 0, my = 0, mz = 0;
        var count = EdgesPerPoint * np;
        for (var i = 0; i < np; i++)
        {
            double px = 0, py = 0, pz = 0;
            for (var k = 0; k < EdgesPerPoint; k++)
            {
                var v = (i * EdgesPerPoint) + k;
                var rho = _x[v] * _weightRef;
                px += rho * _edges[v];
                py += rho * _edges[count + v];
                pz += rho * _edges[(2 * count) + v];
            }

            forces[i] = new Vector3((float)px, (float)py, (float)pz);
            fx += px;
            fy += py;
            fz += pz;
            var rx = points[i].Position.X - (double)about.X;
            var ry = points[i].Position.Y - (double)about.Y;
            var rz = points[i].Position.Z - (double)about.Z;
            mx += (ry * pz) - (rz * py);
            my += (rz * px) - (rx * pz);
            mz += (rx * py) - (ry * px);
        }

        var achieved = new Wrench(new Vector3((float)fx, (float)fy, (float)fz), new Vector3((float)mx, (float)my, (float)mz));
        var residual = new Wrench(target.Force - achieved.Force, target.Torque - achieved.Torque);

        var satisfied = true;
        var saturatedCount = 0;
        for (var j = 0; j < nj; j++)
        {
            var overshoot = Math.Abs(_tau[j]) - _jointMax[j];
            var violated = overshoot > (LimitTolerance * _jointMax[j]) + 1e-12;
            if (violated)
            {
                satisfied = false;
            }

            var isSaturated = _active[j] || violated;
            if (isSaturated)
            {
                saturatedCount++;
            }

            if (!saturated.IsEmpty)
            {
                saturated[j] = isSaturated;
            }

            if (!jointTorques.IsEmpty)
            {
                jointTorques[j] = (float)(_tau[j] * wl);
            }
        }

        return new WrenchSolution(achieved, residual, passes, saturatedCount, satisfied, iterations, converged);
    }

    /// <summary>辺のベクトル・正規化した力とモーメントの列・関節トルクの係数を組む。</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private void BuildColumns(ReadOnlySpan<ContactPoint> points, Vector3 about, ReadOnlySpan<JointLimit> limits)
    {
        var np = points.Length;
        var n = EdgesPerPoint * np;
        var nj = limits.Length;
        for (var j = 0; j < nj; j++)
        {
            var axis = Normalize(limits[j].Axis);
            _jointAxis[3 * j] = axis.X;
            _jointAxis[(3 * j) + 1] = axis.Y;
            _jointAxis[(3 * j) + 2] = axis.Z;
        }

        for (var i = 0; i < np; i++)
        {
            var nrm = Normalize(points[i].Normal);
            var mu = (double)points[i].Mu;

            // 法線の最小成分の軸との外積で t1、t2 = n × t1。同じ入力に同じ基底。
            Vector3Double axisPick;
            var ax = Math.Abs(nrm.X);
            var ay = Math.Abs(nrm.Y);
            var az = Math.Abs(nrm.Z);
            if (ax <= ay && ax <= az)
            {
                axisPick = new Vector3Double(1, 0, 0);
            }
            else if (ay <= az)
            {
                axisPick = new Vector3Double(0, 1, 0);
            }
            else
            {
                axisPick = new Vector3Double(0, 0, 1);
            }

            var t1 = Normalize(Cross(nrm, axisPick));
            var t2 = Cross(nrm, t1);
            var rx = points[i].Position.X - (double)about.X;
            var ry = points[i].Position.Y - (double)about.Y;
            var rz = points[i].Position.Z - (double)about.Z;
            for (var k = 0; k < EdgesPerPoint; k++)
            {
                var tangent = k < 2 ? t1 : t2;
                var sign = (k & 1) == 0 ? 1.0 : -1.0;
                var ex = nrm.X + (sign * mu * tangent.X);
                var ey = nrm.Y + (sign * mu * tangent.Y);
                var ez = nrm.Z + (sign * mu * tangent.Z);
                var v = (i * EdgesPerPoint) + k;
                _edges[v] = ex;
                _edges[n + v] = ey;
                _edges[(2 * n) + v] = ez;
                _cols[v] = ex;
                _cols[n + v] = ey;
                _cols[(2 * n) + v] = ez;
                _cols[(3 * n) + v] = ((ry * ez) - (rz * ey)) / _lengthRef;
                _cols[(4 * n) + v] = ((rz * ex) - (rx * ez)) / _lengthRef;
                _cols[(5 * n) + v] = ((rx * ey) - (ry * ex)) / _lengthRef;

                for (var j = 0; j < nj; j++)
                {
                    if (limits[j].Group >= 0 && limits[j].Group != points[i].Group)
                    {
                        _jointCoef[(j * n) + v] = 0.0; // 別の肢の点の力は、この関節を通らない
                        continue;
                    }

                    var qx = points[i].Position.X - (double)limits[j].Position.X;
                    var qy = points[i].Position.Y - (double)limits[j].Position.Y;
                    var qz = points[i].Position.Z - (double)limits[j].Position.Z;
                    var cx = (qy * ez) - (qz * ey);
                    var cy = (qz * ex) - (qx * ez);
                    var cz = (qx * ey) - (qy * ex);
                    _jointCoef[(j * n) + v] = ((_jointAxis[3 * j] * cx) + (_jointAxis[(3 * j) + 1] * cy) + (_jointAxis[(3 * j) + 2] * cz)) / _lengthRef;
                }
            }
        }
    }

    /// <summary>目標だけの AᵀA（＋ ε の対角）と Aᵀb を組む。関節の上限の行は解くたびに足す。</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private void BuildBase(int n, double b0, double b1, double b2, double b3, double b4, double b5)
    {
        Span<double> b = [b0, b1, b2, b3, b4, b5];
        for (var a = 0; a < n; a++)
        {
            // 行 a を 6 本の行の和で組む（要素ごとに r = 0..5 の順に足すので、1 要素ずつ足すのとビット単位で同じ。積は a と c を入れ替えても同じなので対称）。
            var row = _baseAta.AsSpan(a * n, n);
            row.Clear();
            for (var r = 0; r < 6; r++)
            {
                AddScaled(row, _cols[(r * n) + a], _cols.AsSpan(r * n, n));
            }

            row[a] += _regularization;
            var rhs = 0.0;
            for (var r = 0; r < 6; r++)
            {
                rhs += _cols[(r * n) + a] * b[r];
            }

            _baseAtb[a] = rhs;
        }
    }

    /// <summary>into[i] += scale × values[i]（積と和を別々に丸める = 1 要素ずつの計算とビット単位で同じ。融合積和は使わない）。</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static void AddScaled(Span<double> into, double scale, ReadOnlySpan<double> values)
    {
        var i = 0;
        if (Vector256.IsHardwareAccelerated)
        {
            var s = Vector256.Create(scale);
            ref var to = ref MemoryMarshal.GetReference(into);
            ref var from = ref MemoryMarshal.GetReference(values);
            for (; i <= into.Length - Vector256<double>.Count; i += Vector256<double>.Count)
            {
                var sum = Vector256.LoadUnsafe(ref to, (nuint)i) + (s * Vector256.LoadUnsafe(ref from, (nuint)i));
                sum.StoreUnsafe(ref to, (nuint)i);
            }
        }

        for (; i < into.Length; i++)
        {
            into[i] += scale * values[i];
        }
    }

    private void EnsureScratch(int n, int nj)
    {
        if (_cols.Length < 6 * n)
        {
            _cols = new double[6 * n];
            _edges = new double[3 * n];
            _baseAta = new double[n * n];
            _baseAtb = new double[n];
            _x = new double[n];
        }

        if (_jointCoef.Length < nj * n)
        {
            _jointCoef = new double[nj * n];
        }

        if (_jointMax.Length < nj)
        {
            _jointBias = new double[nj];
            _jointMax = new double[nj];
            _tau = new double[nj];
            _activeSign = new double[nj];
            _active = new bool[nj];
            _jointAxis = new double[3 * nj];
        }

        _nnls.Ensure(n);
    }

    private static void Validate(
        ReadOnlySpan<ContactPoint> points,
        Vector3 about,
        Wrench target,
        ReadOnlySpan<JointLimit> limits,
        Span<Vector3> forces,
        Span<bool> saturated,
        Span<float> jointTorques)
    {
        RequireFinite(about, nameof(about));
        RequireFinite(target.Force, nameof(target));
        RequireFinite(target.Torque, nameof(target));
        if (forces.Length < points.Length)
        {
            throw new ArgumentException("forces must hold one entry per contact point.", nameof(forces));
        }

        if (!saturated.IsEmpty && saturated.Length < limits.Length)
        {
            throw new ArgumentException("saturated must be empty or hold one entry per joint limit.", nameof(saturated));
        }

        if (!jointTorques.IsEmpty && jointTorques.Length < limits.Length)
        {
            throw new ArgumentException("jointTorques must be empty or hold one entry per joint limit.", nameof(jointTorques));
        }

        for (var i = 0; i < points.Length; i++)
        {
            var p = points[i];
            RequireFinite(p.Position, nameof(points));
            RequireFinite(p.Normal, nameof(points));
            if (p.Normal.LengthSquared() < 1e-12f)
            {
                throw new ArgumentException($"points[{i}].Normal must be non-zero.", nameof(points));
            }

            if (!float.IsFinite(p.Mu) || p.Mu < 0f)
            {
                throw new ArgumentException($"points[{i}].Mu must be finite and non-negative.", nameof(points));
            }
        }

        for (var j = 0; j < limits.Length; j++)
        {
            var l = limits[j];
            RequireFinite(l.Position, nameof(limits));
            RequireFinite(l.Axis, nameof(limits));
            if (l.Axis.LengthSquared() < 1e-12f)
            {
                throw new ArgumentException($"limits[{j}].Axis must be non-zero.", nameof(limits));
            }

            if (!float.IsFinite(l.TauMax) || l.TauMax < 0f || !float.IsFinite(l.Bias))
            {
                throw new ArgumentException($"limits[{j}].TauMax must be finite and non-negative, Bias finite.", nameof(limits));
            }
        }
    }

    private static void RequireFinite(Vector3 v, string name)
    {
        if (!float.IsFinite(v.X) || !float.IsFinite(v.Y) || !float.IsFinite(v.Z))
        {
            throw new ArgumentException("Vectors must be finite.", name);
        }
    }

    private static void RequirePositiveFinite(float value, string name)
    {
        if (!float.IsFinite(value) || value <= 0f)
        {
            throw new ArgumentOutOfRangeException(name, value, "Must be finite and positive.");
        }
    }

    private static Vector3Double Normalize(Vector3 v)
    {
        var len = Math.Sqrt(((double)v.X * v.X) + ((double)v.Y * v.Y) + ((double)v.Z * v.Z));
        return new Vector3Double(v.X / len, v.Y / len, v.Z / len);
    }

    private static Vector3Double Normalize(Vector3Double v)
    {
        var len = Math.Sqrt((v.X * v.X) + (v.Y * v.Y) + (v.Z * v.Z));
        return new Vector3Double(v.X / len, v.Y / len, v.Z / len);
    }

    private static Vector3Double Cross(Vector3Double a, Vector3Double b)
    {
        return new Vector3Double(
            (a.Y * b.Z) - (a.Z * b.Y),
            (a.Z * b.X) - (a.X * b.Z),
            (a.X * b.Y) - (a.Y * b.X));
    }

    /// <summary>倍精度の 3 成分（内部計算用。System.Numerics の Vector3 は単精度）。</summary>
    private readonly record struct Vector3Double(double X, double Y, double Z);
}

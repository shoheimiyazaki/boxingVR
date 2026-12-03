using System.Runtime.CompilerServices;

namespace MiniRing.Locomotion;

/// <summary>
/// 非負最小二乗: ‖A x − b‖² を x ≥ 0 の下で最小にする（Lawson–Hanson の有効集合法）。
/// <para>
/// 床反力の配り（<see cref="WrenchDistribution"/>）の解き方。射影ガウス・ザイデルの代わりに有効集合法を使うのは、
/// 有限回で厳密に終わり、答えが反復の回数に依存せず、収束しなかったときに気づけるから（LOCOMOTION_LAYER_PLAN §3.7）。
/// </para>
/// <para>
/// 内部は倍精度の正規方程式（AᵀA x = Aᵀb）で解く: 受動集合（x &gt; 0 の変数）の部分問題をコレスキー分解で解き、
/// 負になる変数があれば線分上で止まるところまで進めて受動集合から外す。変数の選び方・外し方はいつも最小の番号を優先する
/// （同じ値のときの決め方が固定）ので、同じ入力はビット単位で同じ答えになる。乱数・スレッド・静的な可変状態は無い。
/// </para>
/// <para>
/// 反復の上限は外側 3n 回（n = 変数の数）、内側（負の変数を外す線分上の移動）は 1 回の外側につき n + 1 回。
/// 上限に達したら <see cref="Outcome.Converged"/> を false にして、その時点の（実行可能な）x を返す。
/// </para>
/// <para>
/// 速さ: 受動集合のコレスキー分解は 1 行ずつ足し（O(p²)）、外すときは外した位置から作り直す。熱いメソッドは
/// <see cref="System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization"/> で最初から最適化して使う
/// （段階的 JIT の最初の数百 ms に遅い版で動くのを避ける。浮動小数点の結果は変わらない）。
/// </para>
/// </summary>
public static class NonNegativeLeastSquares
{
    /// <summary>外側の反復の上限 = この倍率 × 変数の数。Lawson–Hanson の標準の打ち切り（scipy も同じ 3n）。</summary>
    public const int IterationFactor = 3;

    /// <summary>
    /// 勾配 w_j = (Aᵀb − AᵀA x)_j がこの値（Aᵀb の最大の絶対値に対する比）以下なら、その変数を増やしても下がらないとみなす。
    /// 倍精度の丸め（条件数 1e8 程度で 1e-8 × 1e-16 相対）より十分上で、解の精度（相対 1e-11）より十分下。
    /// </summary>
    private const double GradientTolerance = 1e-11;

    /// <summary>コレスキー分解の枢軸（ピボット）が、その変数自身の AᵀA の対角に対してこの比以下なら、列が従属しているとみなして加えない。</summary>
    private const double PivotTolerance = 1e-13;

    /// <summary>線分上の移動のあと、受動集合の最大値に対してこの比以下になった変数は 0 とみなして外す（丸めで 1e-17 が残って居座るのを防ぐ）。</summary>
    private const double ZeroTolerance = 1e-14;

    /// <summary>1 回の解の結果。</summary>
    /// <param name="Iterations">外側の反復の回数（変数を受動集合へ加えた回数）。</param>
    /// <param name="Converged">最適性の条件（非受動の変数の勾配がすべて許容以下）に達して終わったか。上限で打ち切られたら false。</param>
    public readonly record struct Outcome(int Iterations, bool Converged);

    /// <summary>
    /// 解くときの作業領域。呼び出しごとの確保を避けるために呼び出し側が持ち回す（スレッド間で共有しない）。
    /// 容量は <see cref="Ensure"/> で大きくなるだけ。使うたびに必要な範囲を書き直すので、前回の中身は結果に影響しない。
    /// </summary>
    public sealed class Workspace
    {
        internal int Capacity;
        internal double[] Ata = [];
        internal double[] Atb = [];
        internal double[] W = [];
        internal double[] S = [];
        internal double[] L = [];
        internal int[] Order = [];
        internal int Count;
        internal bool[] InP = [];
        internal bool[] Blocked = [];

        /// <summary>変数 <paramref name="n"/> 個まで解ける作業領域を作る。</summary>
        public Workspace(int n = 0)
        {
            Ensure(n);
        }

        /// <summary>変数 <paramref name="n"/> 個まで解けるように容量を広げる（足りているなら何もしない）。</summary>
        public void Ensure(int n)
        {
            if (n <= Capacity)
            {
                return;
            }

            Capacity = n;
            Ata = new double[n * n];
            Atb = new double[n];
            W = new double[n];
            S = new double[n];
            L = new double[n * n];
            Order = new int[n];
            InP = new bool[n];
            Blocked = new bool[n];
        }
    }

    /// <summary>
    /// 行列 A（m 行 n 列、行優先）と b から解く。確保を伴う手軽な版（作業領域を毎回作る）。
    /// </summary>
    /// <returns>x（長さ n、すべて 0 以上）。</returns>
    public static double[] Solve(ReadOnlySpan<double> a, ReadOnlySpan<double> b, int m, int n)
    {
        var x = new double[n];
        Solve(a, b, m, n, x, new Workspace(n));
        return x;
    }

    /// <summary>
    /// 行列 A（m 行 n 列、行優先）と b から解く。正規方程式を作業領域の中で組み立てて <see cref="SolveNormal(ReadOnlySpan{double}, ReadOnlySpan{double}, int, Span{double}, Workspace)"/> を呼ぶ。
    /// </summary>
    public static Outcome Solve(ReadOnlySpan<double> a, ReadOnlySpan<double> b, int m, int n, Span<double> x, Workspace workspace)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        if (m < 0 || n < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(m), "m and n must be non-negative.");
        }

        if (a.Length < m * n || b.Length < m)
        {
            throw new ArgumentException("a must hold m*n and b must hold m values.");
        }

        ValidateFinite(a[..(m * n)], nameof(a));
        ValidateFinite(b[..m], nameof(b));
        workspace.Ensure(n);
        var ata = workspace.Ata;
        var atb = workspace.Atb;
        for (var i = 0; i < n; i++)
        {
            for (var j = i; j < n; j++)
            {
                var sum = 0.0;
                for (var r = 0; r < m; r++)
                {
                    sum += a[(r * n) + i] * a[(r * n) + j];
                }

                ata[(i * n) + j] = sum;
                ata[(j * n) + i] = sum;
            }

            var rhs = 0.0;
            for (var r = 0; r < m; r++)
            {
                rhs += a[(r * n) + i] * b[r];
            }

            atb[i] = rhs;
        }

        return SolveNormal(ata.AsSpan(0, n * n), atb.AsSpan(0, n), n, x, workspace);
    }

    /// <summary>
    /// 正規方程式の形 AᵀA（n × n、対称・半正定値、行優先）と Aᵀb から解く。床反力の配りのように
    /// 行が少なく列が多い問題では、AᵀA を直接組む方が速いのでこちらを使う。
    /// </summary>
    /// <param name="ata">AᵀA（n × n、行優先）。</param>
    /// <param name="atb">Aᵀb（長さ n）。</param>
    /// <param name="n">変数の数。</param>
    /// <param name="x">答えの書き先（長さ n 以上。先頭 n 個を書く。すべて 0 以上）。</param>
    /// <param name="workspace">作業領域。</param>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public static Outcome SolveNormal(ReadOnlySpan<double> ata, ReadOnlySpan<double> atb, int n, Span<double> x, Workspace workspace)
        => SolveNormal(ata, atb, n, x, workspace, default);

    /// <summary>
    /// <see cref="SolveNormal(ReadOnlySpan{double}, ReadOnlySpan{double}, int, Span{double}, Workspace)"/> に、受動集合の初めの推定 <paramref name="warm"/>（変数の番号。昇順）を渡す版。
    /// 推定の集合で最小二乗を解き、全部が正（実行可能）なら、そこから Lawson–Hanson を続ける（勾配が許容以下なら 1 回の勾配の計算で終わる）。
    /// 1 つでも 0 以下なら推定を捨てて、空の受動集合から始める（今までと同じ道）。AᵀA の対角で正則化してあれば解は一意なので、どこから始めても同じ解に着く（丸めの差だけ）。
    /// </summary>
    /// <param name="ata">AᵀA（n × n、行優先）。</param>
    /// <param name="atb">Aᵀb（長さ n）。</param>
    /// <param name="n">変数の数。</param>
    /// <param name="x">答えの書き先（長さ n 以上。先頭 n 個を書く。すべて 0 以上）。</param>
    /// <param name="workspace">作業領域。</param>
    /// <param name="warm">受動集合の推定（直前の解の受動集合など）。空なら今まで通り。範囲外・重複の番号は読み飛ばす。</param>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public static Outcome SolveNormal(ReadOnlySpan<double> ata, ReadOnlySpan<double> atb, int n, Span<double> x, Workspace workspace, ReadOnlySpan<int> warm)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        if (n < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(n), "n must be non-negative.");
        }

        if (ata.Length < n * n || atb.Length < n || x.Length < n)
        {
            throw new ArgumentException("ata must hold n*n, atb and x must hold n values.");
        }

        workspace.Ensure(n);
        x[..n].Clear();
        Array.Clear(workspace.InP, 0, n);
        Array.Clear(workspace.Blocked, 0, n);
        workspace.Count = 0;
        var maxAtb = 0.0;
        for (var j = 0; j < n; j++)
        {
            if (!double.IsFinite(atb[j]))
            {
                throw new ArgumentException("atb must be finite.", nameof(atb));
            }

            maxAtb = Math.Max(maxAtb, Math.Abs(atb[j]));
        }

        if (maxAtb == 0.0)
        {
            return new Outcome(0, true);
        }

        var tolW = GradientTolerance * maxAtb;
        var w = workspace.W;
        for (var j = 0; j < n; j++)
        {
            w[j] = atb[j];
        }

        var maxIter = IterationFactor * n;
        var iter = 0;
        var converged = false;
        if (!warm.IsEmpty && TryWarmStart(ata, atb, n, x, workspace, warm))
        {
            UpdateGradient(ata, atb, n, x, workspace, w);
        }

        while (iter < maxIter)
        {
            // 勾配が最大の変数（同値なら番号の小さい方）。受動集合の外・一時的に除外されていないものから。
            var t = -1;
            var best = tolW;
            for (var j = 0; j < n; j++)
            {
                if (!workspace.InP[j] && !workspace.Blocked[j] && w[j] > best)
                {
                    best = w[j];
                    t = j;
                }
            }

            if (t < 0)
            {
                converged = true;
                break;
            }

            iter++;
            workspace.InP[t] = true;
            if (Refine(ata, atb, n, x, workspace, t))
            {
                // 受動集合が変わったので、従属で除外していた変数も改めて試せる。
                Array.Clear(workspace.Blocked, 0, n);
            }
            else
            {
                // 加えた変数が残らなかった（従属・丸め）。受動集合が変わるまで選ばない。
                workspace.Blocked[t] = true;
            }

            UpdateGradient(ata, atb, n, x, workspace, w);
        }

        return new Outcome(iter, converged);
    }

    /// <summary>勾配の更新: 受動集合の外の変数だけ（中の変数の勾配は 0）。x の非 0 は受動集合の中だけなので、その列だけを引く。</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static void UpdateGradient(ReadOnlySpan<double> ata, ReadOnlySpan<double> atb, int n, Span<double> x, Workspace workspace, double[] w)
    {
        var order = workspace.Order;
        var p = workspace.Count;
        for (var j = 0; j < n; j++)
        {
            if (workspace.InP[j])
            {
                w[j] = 0.0;
                continue;
            }

            var sum = atb[j];
            var row = ata.Slice(j * n, n);
            for (var q = 0; q < p; q++)
            {
                var k = order[q];
                sum -= row[k] * x[k];
            }

            w[j] = sum;
        }
    }

    /// <summary>
    /// 推定の受動集合を 1 行ずつ分解に足し、その最小二乗解が全部正なら x にして true。そうでなければ何も残さず false（空の受動集合のまま）。
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static bool TryWarmStart(ReadOnlySpan<double> ata, ReadOnlySpan<double> atb, int n, Span<double> x, Workspace ws, ReadOnlySpan<int> warm)
    {
        foreach (var j in warm)
        {
            if ((uint)j < (uint)n && !ws.InP[j] && AppendRow(ata, n, ws, j))
            {
                ws.InP[j] = true;
            }
        }

        var p = ws.Count;
        var feasible = p > 0;
        if (feasible)
        {
            SolveFactored(atb, n, ws);
            for (var i = 0; i < p; i++)
            {
                if (!(ws.S[i] > 0.0))
                {
                    feasible = false;
                    break;
                }
            }
        }

        if (!feasible)
        {
            Array.Clear(ws.InP, 0, n);
            ws.Count = 0;
            return false;
        }

        for (var i = 0; i < p; i++)
        {
            x[ws.Order[i]] = ws.S[i];
        }

        return true;
    }

    /// <summary>直前の <see cref="SolveNormal(ReadOnlySpan{double}, ReadOnlySpan{double}, int, Span{double}, Workspace)"/> の受動集合（x &gt; 0 の変数の番号）を昇順で <paramref name="into"/> に入れ、個数を返す。次の解の推定に使う。</summary>
    public static int CopyPassiveSet(Workspace workspace, int n, Span<int> into)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        var count = 0;
        for (var j = 0; j < n && count < into.Length; j++)
        {
            if (workspace.InP[j])
            {
                into[count++] = j;
            }
        }

        return count;
    }

    /// <summary>
    /// 受動集合の最小二乗解 s を求め、s が全部正ならそれを x にする。負が出たら x から s への線分上で最初に 0 になる所まで進め、
    /// 0 になった変数を受動集合から外して解き直す（Lawson–Hanson の内側のループ）。
    /// </summary>
    /// <returns>加えたばかりの変数 <paramref name="added"/> が受動集合に残ったか。</returns>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static bool Refine(ReadOnlySpan<double> ata, ReadOnlySpan<double> atb, int n, Span<double> x, Workspace ws, int added)
    {
        var order = ws.Order;
        var s = ws.S;
        if (!AppendRow(ata, n, ws, added))
        {
            // 加えた列が受動集合の列と従属（特異）。加えた変数を取り消す。
            ws.InP[added] = false;
            return false;
        }

        for (var guard = 0; guard <= n; guard++)
        {
            var p = ws.Count;
            if (p == 0)
            {
                return false;
            }

            SolveFactored(atb, n, ws);
            var allPositive = true;
            for (var i = 0; i < p; i++)
            {
                if (!(s[i] > 0.0))
                {
                    allPositive = false;
                    break;
                }
            }

            if (allPositive)
            {
                for (var i = 0; i < p; i++)
                {
                    x[order[i]] = s[i];
                }

                return ws.InP[added];
            }

            // x（実行可能）から s へ進み、最初に 0 に当たる変数で止める。同じ比なら変数の番号の小さい方。
            var alpha = double.PositiveInfinity;
            var argmin = -1;
            for (var i = 0; i < p; i++)
            {
                if (s[i] <= 0.0)
                {
                    var xi = x[order[i]];
                    var d = xi - s[i];
                    var a = d > 0.0 ? xi / d : 0.0;
                    if (a < alpha || (a == alpha && order[i] < order[argmin]))
                    {
                        alpha = a;
                        argmin = i;
                    }
                }
            }

            var maxX = 0.0;
            for (var i = 0; i < p; i++)
            {
                var j = order[i];
                x[j] += alpha * (s[i] - x[j]);
                maxX = Math.Max(maxX, x[j]);
            }

            // 0 になった変数を外す（順序は保つ）。分解は最初に外した位置から作り直す。
            var zeroBelow = ZeroTolerance * maxX;
            var first = -1;
            var kept = 0;
            for (var i = 0; i < p; i++)
            {
                var j = order[i];
                if (i == argmin || x[j] <= zeroBelow)
                {
                    ws.InP[j] = false;
                    x[j] = 0.0;
                    if (first < 0)
                    {
                        first = i;
                    }
                }
                else
                {
                    order[kept++] = j;
                }
            }

            ws.Count = kept;
            Rebuild(ata, n, x, ws, first);
        }

        return ws.InP[added];
    }

    /// <summary>
    /// 受動集合の並び order[first..Count) のコレスキー分解を作り直す（先頭 first 行は外した変数より前なのでそのまま使える）。
    /// 作り直しで従属になった変数は外す（実際にはほぼ起きない）。
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static void Rebuild(ReadOnlySpan<double> ata, int n, Span<double> x, Workspace ws, int first)
    {
        var order = ws.Order;
        var count = ws.Count;
        ws.Count = first;
        for (var i = first; i < count; i++)
        {
            var j = order[i];
            if (!AppendRow(ata, n, ws, j))
            {
                ws.InP[j] = false;
                x[j] = 0.0;
            }
        }
    }

    /// <summary>
    /// 変数 <paramref name="t"/> を受動集合の末尾へ加え、コレスキー分解に 1 行足す（O(p²)）。
    /// 枢軸が自身の対角に対して小さすぎる（列が従属）なら何も変えずに false。
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static bool AppendRow(ReadOnlySpan<double> ata, int n, Workspace ws, int t)
    {
        var order = ws.Order;
        var l = ws.L;
        var p = ws.Count;
        var rowT = ata.Slice(t * n, n);
        var li = l.AsSpan(p * n, n);
        for (var j = 0; j < p; j++)
        {
            var sum = rowT[order[j]];
            var lj = l.AsSpan(j * n, n);
            for (var k = 0; k < j; k++)
            {
                sum -= li[k] * lj[k];
            }

            li[j] = sum / lj[j];
        }

        var diag = rowT[t];
        var pivot = diag;
        for (var k = 0; k < p; k++)
        {
            pivot -= li[k] * li[k];
        }

        if (!(diag > 0.0) || !(pivot > PivotTolerance * diag))
        {
            return false;
        }

        li[p] = Math.Sqrt(pivot);
        order[p] = t;
        ws.Count = p + 1;
        return true;
    }

    /// <summary>作ってある分解で、受動集合の部分問題 AᵀA[P,P] s = Aᵀb[P] を解いて ws.S に入れる（前進代入と後退代入、O(p²)）。</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static void SolveFactored(ReadOnlySpan<double> atb, int n, Workspace ws)
    {
        var l = ws.L;
        var order = ws.Order;
        var s = ws.S;
        var p = ws.Count;
        for (var i = 0; i < p; i++)
        {
            var sum = atb[order[i]];
            var li = l.AsSpan(i * n, n);
            for (var k = 0; k < i; k++)
            {
                sum -= li[k] * s[k];
            }

            s[i] = sum / li[i];
        }

        for (var i = p - 1; i >= 0; i--)
        {
            var sum = s[i];
            for (var k = i + 1; k < p; k++)
            {
                sum -= l[(k * n) + i] * s[k];
            }

            s[i] = sum / l[(i * n) + i];
        }
    }

    private static void ValidateFinite(ReadOnlySpan<double> values, string name)
    {
        foreach (var v in values)
        {
            if (!double.IsFinite(v))
            {
                throw new ArgumentException("values must be finite.", name);
            }
        }
    }
}

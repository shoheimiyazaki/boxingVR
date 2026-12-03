using System.Numerics;

namespace MiniRing.Locomotion;

/// <summary>
/// 脚の関節（股・膝・足首）のトルクから、足裏の力 f とモーメント m（足裏の着いた点の重心まわり）が作るトルクの範囲を最小二乗で取り除く（docs/plans/LOCOMOTION_LAYER_PLAN.md §13 P3b の 3 回目）。
/// 力 f・モーメント m が関節 j（中心 c_j）の子へ作るトルクは (p − c_j) × f + m。トルク T_j との差の二乗和が最小になる (f, m) を 6 元の連立（正規方程式）で解き、T_j −= ((p − c_j) × f + m)。
/// 残りは足先の力に影響しない成分（床の力を変えない）だけ。姿勢を保つトルクが、床の力の分配（足の部品・脚の部品が出す力）と取り合わないようにするのに使う。バッファを持つので 1 つの持ち主が使う（スレッド安全でない）。
/// </summary>
internal sealed class ForceRangeProjector
{
    private readonly double[,] _normal = new double[6, 7];
    private readonly double[] _solution = new double[6];
    private readonly double[] _rows = new double[18];
    private readonly double[] _absorbed = new double[3];

    /// <summary>
    /// <paramref name="torques"/>（関節ごとのトルク、長さ 3）から範囲を取り除く（その場で書き換える）。<paramref name="arms"/> は関節の中心から足裏の着いた点の重心への腕（同じ長さ）。
    /// 連立が特異（腕がすべて 0 など）なら何もせず偽を返す。<paramref name="includeMoment"/> を偽にすると、モーメント m を 0 に固定して力 f だけの範囲を除く
    /// （足首より上の関節（股・膝）だけを渡すとき: 足首のモーメントは足の部品の仕事で、股・膝が作るのは力だけ。モーメントも自由にすると 2 関節の 6 成分がすべて範囲に入って、姿勢のトルクが 0 になる。
    /// 力だけなら残るのは 6 − 3 = 3 成分で、力の範囲と直交するだけ（足先が完全に動かない保証ではない）。連立の対角の 1e-8 倍の正則化は、範囲が縮退する方向（膝が伸び切った脚の軸方向、モーメント固定の列）を 0 に落ち着かせる）。
    /// </summary>
    public bool Project(Span<Vector3> torques, ReadOnlySpan<Vector3> arms, bool includeMoment = true)
    {
        if (torques.Length != arms.Length || torques.Length > 3)
        {
            throw new ArgumentException("関節のトルクと腕は同じ長さ（3 以下）。");
        }

        var system = _normal;
        Array.Clear(system);
        var rows = _rows;
        for (var k = 0; k < torques.Length; k++)
        {
            var torque = torques[k];
            FillRows(arms[k], rows, includeMoment);
            for (var r = 0; r < 3; r++)
            {
                var target = r == 0 ? torque.X : r == 1 ? torque.Y : torque.Z;
                for (var i = 0; i < 6; i++)
                {
                    var mi = rows[(r * 6) + i];
                    if (mi == 0d)
                    {
                        continue;
                    }

                    for (var j = 0; j < 6; j++)
                    {
                        system[i, j] += mi * rows[(r * 6) + j];
                    }

                    system[i, 6] += mi * target;
                }
            }
        }

        var maxDiagonal = 0d;
        for (var i = 0; i < 6; i++)
        {
            maxDiagonal = Math.Max(maxDiagonal, system[i, i]);
        }

        for (var i = 0; i < 6; i++)
        {
            system[i, i] += 1e-8d * maxDiagonal;
        }

        if (!SolveLinear(system, _solution))
        {
            return false;
        }

        for (var k = 0; k < torques.Length; k++)
        {
            FillRows(arms[k], rows, includeMoment);
            var absorbed = _absorbed;
            Array.Clear(absorbed);
            for (var r = 0; r < 3; r++)
            {
                for (var i = 0; i < 6; i++)
                {
                    absorbed[r] += rows[(r * 6) + i] * _solution[i];
                }
            }

            torques[k] -= new Vector3((float)absorbed[0], (float)absorbed[1], (float)absorbed[2]);
        }

        return true;
    }

    /// <summary>関節から着いた点の重心への腕 r の、(f, m) → r × f + m の 3 × 6 の行列（行優先）。</summary>
    private static void FillRows(Vector3 r, Span<double> rows, bool includeMoment)
    {
        // r × f = [ 0 −rz ry ; rz 0 −rx ; −ry rx 0 ] f
        rows.Clear();
        rows[1] = -r.Z;
        rows[2] = r.Y;
        rows[6] = r.Z;
        rows[8] = -r.X;
        rows[12] = -r.Y;
        rows[13] = r.X;
        if (includeMoment)
        {
            rows[3] = 1d;
            rows[10] = 1d;
            rows[17] = 1d;
        }
    }

    /// <summary>6 元の連立（拡大行列 6 × 7）を部分ピボットのガウス消去で解く。特異なら偽。</summary>
    private static bool SolveLinear(double[,] a, double[] x)
    {
        for (var col = 0; col < 6; col++)
        {
            var pivot = col;
            for (var r = col + 1; r < 6; r++)
            {
                if (Math.Abs(a[r, col]) > Math.Abs(a[pivot, col]))
                {
                    pivot = r;
                }
            }

            if (Math.Abs(a[pivot, col]) < 1e-12d)
            {
                return false;
            }

            if (pivot != col)
            {
                for (var j = col; j < 7; j++)
                {
                    (a[col, j], a[pivot, j]) = (a[pivot, j], a[col, j]);
                }
            }

            for (var r = col + 1; r < 6; r++)
            {
                var factor = a[r, col] / a[col, col];
                for (var j = col; j < 7; j++)
                {
                    a[r, j] -= factor * a[col, j];
                }
            }
        }

        for (var i = 5; i >= 0; i--)
        {
            var sum = a[i, 6];
            for (var j = i + 1; j < 6; j++)
            {
                sum -= a[i, j] * x[j];
            }

            x[i] = sum / a[i, i];
        }

        return true;
    }
}

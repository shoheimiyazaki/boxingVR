using System.Numerics;
using Aigis.Foundation.Voxels;
using MiniRing.Weapons;

namespace MiniRing;

/// <summary>
/// 弾が横へ押しのけた組織の勢い（docs/FIREARMS.md §3、2026-12-23）。弾の通り道に残ったエネルギーは、組織を放射状に押しのけて一瞬の空洞を作る。
/// <list type="bullet">
/// <item>まわりに肉が残っていれば、伸びて受け止め、戻る（空洞は閉じる。ここでは何も壊さない）。</item>
/// <item>空洞が体の表面まで届くと、受け止める物が無いので、残った勢いで組織が千切れて飛ぶ。だから、細い腕・頭は同じ弾でも大きく壊れ、厚い胴は穴で済む。</item>
/// <item>勢いが骨を割ると、破片が後ろの組織に先に穴を開けるので、そこは少ない仕事で千切れる。</item>
/// </list>
/// 押しのけた物を 1 つずつ動かす代わりに、通り道のまわりへ 16 本の線を引き、線ごとのエネルギーを使い切るまでたどる（1 発で数百セル）。
/// 銃の種類・部位の分岐は無い。近くに同時に入った散弾の粒は、エネルギーを足して 1 つの空洞になる。
/// </summary>
public sealed partial class BoxingGame
{
    private const int CavityRays = 16;

    /// <summary>同時に入った粒が 1 つの空洞にまとまる近さ [m]（散弾 1 粒の一瞬の空洞の半径ほど）。</summary>
    private const float CavityMerge = 0.035f;

    /// <summary>押しのけた組織の向きの、弾の進む向きへの傾き（横 1 に対する前。弾の運動量をもらうので、出口の側が大きく開く）。</summary>
    private const float CavityLean = 0.45f;

    /// <summary>骨の破片が穴を開けた組織を千切る仕事の、無傷の組織に対する割合。</summary>
    private const float ShardedTear = 0.5f;

    private static readonly (float X, float Y)[] CavityRing =
        [.. Enumerable.Range(0, CavityRays).Select(k => MathF.SinCos(2f * MathF.PI * (k + 0.5f) / CavityRays)).Select(v => (v.Cos, v.Sin))];

    private readonly List<(int Slice, Vector3 At, float Energy)> _cavity = [];

    /// <summary>空洞が表面まで届いた所の組織を千切る。使ったエネルギー [J] を返す。</summary>
    private float Burst(BulletWound wound)
    {
        var body = wound.Target.Body;
        var grid = body.Grid;
        var pose = _world.GetState(body.BodyId);
        var inverse = Quaternion.Conjugate(pose.Orientation);
        var along = Vector3.Normalize(Vector3.Transform(wound.Direction, inverse));
        var cell = MathF.Min(grid.CellSize.X, MathF.Min(grid.CellSize.Y, grid.CellSize.Z));
        _cavity.Clear();
        foreach (var (point, energy) in wound.Deposits)
        {
            var p = Vector3.Transform(point - pose.Position, inverse) - body.GridCenterLocal;
            var slice = (int)MathF.Floor(Vector3.Dot(p, along) / cell);
            var found = _cavity.FindIndex(c => c.Slice == slice && Vector3.DistanceSquared(c.At, p) < CavityMerge * CavityMerge);
            if (found < 0)
            {
                _cavity.Add((slice, p, energy));
                continue;
            }

            var c = _cavity[found];
            var sum = c.Energy + energy;
            _cavity[found] = (slice, sum > 0f ? Vector3.Lerp(c.At, p, energy / sum) : c.At, sum);
        }

        var side = Vector3.Normalize(Vector3.Cross(along, MathF.Abs(along.X) < 0.8f ? Vector3.UnitX : Vector3.UnitY));
        var other = Vector3.Cross(along, side);
        var spent = 0f;
        foreach (var (_, at, energy) in _cavity)
        {
            foreach (var (x, y) in CavityRing)
            {
                var way = Vector3.Normalize((side * x) + (other * y) + (along * CavityLean));
                spent += BurstAlong(wound, at, way, energy / CavityRays, cell);
            }
        }

        return spent;
    }

    /// <summary>1 本の線: 組織を押しのける仕事で勢いを使い、表面へ抜けたら、残りで芯から外へ組織を千切る。</summary>
    private static float BurstAlong(BulletWound wound, Vector3 from, Vector3 way, float energy, float cell)
    {
        var grid = wound.Target.Body.Grid;
        var left = energy;
        var steps = 0;
        for (; left > 0f; steps++)
        {
            var at = grid.FilledCellAt(from + (way * ((steps + 0.5f) * cell)));
            if (at < 0 && steps > 0)
            {
                break; // 表面へ抜けた（体の中の空いた所も、受け止める物が無いのは同じ）
            }

            left -= Ballistics.CavityPressure * MathF.PI * cell * cell * cell * ((2 * steps) + 1) / CavityRays;
        }

        if (left <= 0f)
        {
            return 0f; // 肉が受け止めた
        }

        var (before, sharded) = (left, false);
        for (var k = 0; k < steps && left > 0f; k++)
        {
            var at = grid.FilledCellAt(from + (way * ((k + 0.5f) * cell)));
            if (at < 0)
            {
                continue;
            }

            var material = grid.Palette[grid.MaterialAt(at)];
            var work = Ballistics.TearWork(material) * grid.CellVolume * (sharded ? ShardedTear : 1f);
            grid.Wear(at, MathF.Min(1f, left / work), wound.Removed);
            left -= MathF.Min(left, work);
            sharded |= material.Tissue == VoxelTissue.Bone;
        }

        return before - MathF.Max(0f, left);
    }
}

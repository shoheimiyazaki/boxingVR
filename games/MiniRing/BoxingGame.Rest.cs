using Aigis.Physics;
using MiniRing.Weapons;

namespace MiniRing;

/// <summary>
/// 止まっている物（会場の物・落ちた武器・崩れた塊）どうしの接触を、解き直さずに済ませる（docs/PERFORMANCE.md §16、docs/plans/PERF_IMPROVEMENT_PLAN.md P2）。
/// </summary>
public sealed partial class BoxingGame
{
    /// <summary>
    /// 触れなかった組の覚え: そのときの 2 つの物の状態と形の版。物理が眠らせた物どうしは、状態が 1 ビットも変わらないまま毎回同じ答え（触れない）を出し続ける。
    /// 触れない組は何も変えない（<see cref="Aigis.Physics.Voxels.VoxelContact.ResolveFirst"/>）ので、入力が同じなら飛ばしても試合は同じ。
    /// </summary>
    private readonly record struct RestingMiss(BodyState A, BodyState B, int ShapeA, int ShapeB);

    private readonly Dictionary<(Weapon A, Weapon B), RestingMiss> _restingMisses = [];

    /// <summary>物の形の版（剛体に乗った全ての格子の版の和。格子が増える・減るのも版の違いになる）。</summary>
    private static int ShapeVersion(Weapon weapon)
    {
        var version = weapon.Grids.Count;
        for (var i = 0; i < weapon.Grids.Count; i++)
        {
            version += weapon.Grids[i].Grid.Version;
        }

        return version;
    }

    /// <summary>
    /// 2 つとも眠っていて、区間の始めから今まで動いておらず、前に調べて触れなかったときと状態も形も同じか（同じなら、答えも同じ「触れない」）。
    /// 眠っている物は誰にも持たれていない（関節でつながった相手が起きていれば一緒に起きている）ので、腕の押す力・握りは入力に入らない。
    /// </summary>
    private bool StillApart(Weapon a, BodyState aBefore, Weapon b, BodyState bBefore, out RestingMiss now)
    {
        now = default;
        if (aBefore.Awake || bBefore.Awake)
        {
            return false;
        }

        var (stateA, stateB) = (_world.GetState(a.Body.BodyId), _world.GetState(b.Body.BodyId));
        if (stateA != aBefore || stateB != bBefore)
        {
            return false;
        }

        now = new RestingMiss(stateA, stateB, ShapeVersion(a), ShapeVersion(b));
        return _restingMisses.TryGetValue((a, b), out var last) && last == now;
    }
}

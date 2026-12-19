using System.Numerics;
using MiniRing.Venues;

namespace MiniRing.Bots;

/// <summary>
/// ボットの地形の読み（docs/plans/STAGES_PLAN.md §1.2、段 S1）: ロープの無い足場の会場で、足の下の支えと落ちた先の危なさ（<see cref="Terrain.Cost"/>）を
/// 連続のコストとして足運びに足す。「端なら止まる」「崖なら押す」と場合分けしない: 危なさの勾配と、行こうとする向きの先の危なさだけで、
/// 足運びの指令（歩く向き・ステップ）を連続に曲げる。リングの試合のロープ際の扱い（<see cref="BoxerBot.RopeBehind"/>・<see cref="BoxerBot.StayInside"/>）の、足場の会場での相当。
/// 入力の側（<see cref="FighterCommand"/> を出す側）の話で、体の物理は変えない。
/// </summary>
internal static class TerrainRead
{
    /// <summary>行こうとする向きの先を見る距離 [m]（一歩 ≈ 0.6 m より少し先: 踏み出した足の着く所の外側まで）。</summary>
    public const float Lookahead = 0.7f;

    /// <summary>
    /// ステップ（脚のバネを放つ）の先を見る距離 [m]: 平らな床で立った構えからのステップが運ぶ 0.8 m（StepTests・段 S1 の調べ）ではなく、足が体の後ろに着いたまま蹴り出した勢いが運ぶ距離。
    /// 足の振りは 1 歩 0.285 s で 0.6 m ほどしか進めないので、体が 2 m/s を超えると前に足が出られず、止める足が無いまま 2 m 以上流れる（`EdgeSlipProbeTests`、venuebout 種 5）。
    /// 1.0 m では縁際の危なさが既に高く（先との差が小さい）、縁へのステップがほとんど弱まらなかった。2.0 m で venuebout building swarmer 対 champion 36 試合 × 60 s の「体が流れて落ちた」が 6 → 0・落ちて死んだ 3 → 0（2026-12-19）。
    /// </summary>
    public const float StepLookahead = 2.0f;

    /// <summary>危なさ（<see cref="Terrain.Cost"/>）が 1 のときに、危なさの低い方へ足す歩く指令の大きさ（ロープ際から戻る <see cref="BoxerBot.StayInside"/> の上限と同じ 1.5）。</summary>
    public const float Retreat = 1.5f;

    /// <summary>
    /// 危なさがこれで「すぐ後ろに縁がある」（<see cref="BoxerBot.RopeBehind"/> の Behind = 1）に当たる。立ち位置の危なさ 0.3 は、足の周りの外側の円
    /// （一歩の先）の半分近くが踏み外す所にある程度。
    /// </summary>
    public const float FullBehind = 0.3f;

    /// <summary>
    /// 体の流れ（重心の水平の速さ）を先読みする時間 [s]: 一歩の踏み出し（≈ 0.3 s）。打たれて流れている体は、指令を止めても一歩の間はそのまま進むので、
    /// 危なさを今の位置でなく、速さ × この時間だけ先の位置で読む（打たれて 1 m/s で流れた体が、指令を止めたまま縁を越えた。段 S1 の venuebout）。
    /// </summary>
    public const float Anticipation = 0.3f;

    /// <summary>
    /// 背中側の危なさ（0..1、<see cref="BoxerBot.RopeBehind"/> の Behind と同じ使い方: 下がる動きを横への動きに替える割合）と、横のどちらが安全か
    /// （<paramref name="lateral"/> の向きを +1）。背中側・左右を腕の長さ <paramref name="reach"/> だけ離れた所の危なさで比べる。
    /// </summary>
    public static (float Behind, float EscapeSide) Behind(Terrain terrain, Vector3 position, Vector3 dir, Vector3 lateral, float reach, HazardField? hazards = null)
    {
        ArgumentNullException.ThrowIfNull(terrain);
        var stand = terrain.StandHeight(position);
        var behind = Math.Clamp(Cost(terrain, hazards, position - (dir * reach), stand) / FullBehind, 0f, 1f);
        var left = Cost(terrain, hazards, position + (lateral * reach), stand);
        var right = Cost(terrain, hazards, position - (lateral * reach), stand);
        return (behind, left <= right ? 1f : -1f);
    }

    /// <summary>
    /// 立ち位置の危なさ（0..1）: 足場の危なさ（<see cref="Terrain.Cost"/>）と迫る物の危なさ（<see cref="HazardField.Cost"/>、無ければ 0）を、独立の 2 つの見込みとして
    /// 1 − (1 − 足場)(1 − 迫る物) に合わせる。どちらも同じ足運びの曲げに通す（迫る物で別の逃げ方を書かない）。
    /// </summary>
    public static float Cost(Terrain terrain, HazardField? hazards, Vector3 p, float standY)
    {
        var footing = terrain.Cost(p, standY);
        return hazards is null ? footing : 1f - ((1f - footing) * (1f - hazards.Cost(p, standY)));
    }

    /// <summary><see cref="Cost"/> の水平の勾配 [1/m]（中心差分、幅 <paramref name="h"/>。<see cref="Terrain.CostGradient"/> と同じ幅）。</summary>
    private static Vector3 CostGradient(Terrain terrain, HazardField? hazards, Vector3 p, float standY, float h = 0.15f)
    {
        if (hazards is null)
        {
            return terrain.CostGradient(p, standY, h);
        }

        var dx = Cost(terrain, hazards, p + new Vector3(h, 0f, 0f), standY) - Cost(terrain, hazards, p - new Vector3(h, 0f, 0f), standY);
        var dz = Cost(terrain, hazards, p + new Vector3(0f, 0f, h), standY) - Cost(terrain, hazards, p - new Vector3(0f, 0f, h), standY);
        return new Vector3(dx, 0f, dz) / (2f * h);
    }

    /// <summary>
    /// 足運びの指令 <paramref name="move"/>（水平）と <paramref name="step"/>（脚のバネを放つ向き）を地形で曲げる:
    /// <list type="number">
    /// <item>指令を、その向きの先（歩く指令は <see cref="Lookahead"/>、ステップは <see cref="StepLookahead"/>）で危なさが今より増える割合だけ弱める（先が危ないほど端へ向かわない）。</item>
    /// <item>今いる所の危なさに比例して、危なさの減る向きへ足す（<see cref="Retreat"/>）。</item>
    /// </list>
    /// ステップも 1. で縮める（脚のバネで端の外へ跳ばない）。危なさは、今立っている面から見て、体の流れ <paramref name="velocity"/> の
    /// <see cref="Anticipation"/> 秒先の位置で読む。
    /// </summary>
    public static Vector3 Steer(Terrain terrain, Vector3 position, Vector3 velocity, Vector3 move, ref Vector3 step, HazardField? hazards = null)
    {
        ArgumentNullException.ThrowIfNull(terrain);
        var stand = terrain.StandHeight(position);
        position += new Vector3(velocity.X, 0f, velocity.Z) * Anticipation;
        var gradient = CostGradient(terrain, hazards, position, stand);
        var slope = gradient.Length();
        var here = Cost(terrain, hazards, position, stand);
        var flat = new Vector3(move.X, 0f, move.Z);
        step = Hold(terrain, hazards, position, stand, step with { Y = 0f }, StepLookahead, here);
        var held = Hold(terrain, hazards, position, stand, flat, Lookahead, here);
        var retreat = slope < 1e-4f ? Vector3.Zero : gradient / slope * (Retreat * here); // 平らな所（勾配 0）は足さない
        return (held - retreat) with { Y = move.Y };
    }

    /// <summary>
    /// 向き <paramref name="v"/> を、その向きの <paramref name="reach"/> 先で危なさが今（<paramref name="here"/>）より増える分の割合だけ弱める（離れる向き・平らな向きは変えない）。
    /// 勾配の成分だけを打ち消すと、縁に沿って凹んだ角（床と橋の継ぎ目）へ歩く動きや、縁から勾配の届かない遠さで踏み出した長いステップが止まらないので、動き全体を先の危なさで見る。
    /// </summary>
    private static Vector3 Hold(Terrain terrain, HazardField? hazards, Vector3 position, float stand, Vector3 v, float reach, float here)
    {
        var length = v.Length();
        if (length < 1e-4f)
        {
            return v;
        }

        var rise = Cost(terrain, hazards, position + (v / length * reach), stand) - here;
        return v * (1f - Math.Clamp(rise / FullBehind, 0f, 1f));
    }
}

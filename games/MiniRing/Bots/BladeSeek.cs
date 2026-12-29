using System.Numerics;

namespace MiniRing.Bots;

/// <summary>
/// 払う打ちを相手の刀へ合わせる（教育の値 <see cref="Motion.FormTune.Seek"/>）: 技の最初の打ちの時刻に、自分の刀の先の側と、その時刻に相手の刀がある所（見えている動きからの読み）が
/// 出会うまでの、いちばん短いずれだけ、両手の目標の通り道をずらす。姿勢は書かず、目標の通り道だけを変える（§1.2）。はじける強さは刀の速さと質量から出る。
/// </summary>
internal static class BladeSeek
{
    /// <summary>ずらす長さの上限 [腕の長さ]（技の形が保たれ、腕の届く幅）。</summary>
    public const float MaxShift = 0.45f;

    /// <summary>ずれを動かす速さの上限 [腕の長さ/s]（読みが飛んでも、手の目標は飛ばない。打ちの手の速さほど）。</summary>
    public const float ShiftSpeed = 8f;

    /// <summary>先読みする時間の上限 [s]（これより先の相手の刀は、今の動きからは分からない）。</summary>
    public const float Horizon = 0.3f;

    /// <summary>払いの間に相手の刀を探す時刻（最初の打ちの時刻からのずれ [型の秒]。刀が横へ抜けていく間）。</summary>
    public static readonly float[] Sweep = [-0.02f, 0f, 0.02f, 0.04f];

    /// <summary>自分の刀のうち、払うのに使う所（0 = 鍔、1 = 切っ先）。</summary>
    private const float OwnFrom = 0.45f, OwnTo = 0.9f;

    /// <summary>相手の刀のうち、払われる所（握りの近くは手と柄で、梃子も短い）。</summary>
    private const float FoeFrom = 0.3f, FoeTo = 0.95f;

    private const int Samples = 12;

    /// <summary>
    /// 両手を寄せるずれ: 届く長さ（<see cref="MaxShift"/>）までは要るずれのまま、その先は離れるほど小さくし、2 倍で 0（払えない刀は追わず、元の通り道で打つ）。
    /// </summary>
    public static Vector3 Toward(Vector3 gap)
    {
        var size = gap.Length();
        return size <= MaxShift ? gap : gap * (MathF.Max(0f, (2f * MaxShift) - size) / size);
    }

    /// <summary>自分の刀（握り・向き・長さ）を相手の刀（握り・先）へ出会わせるのに要る、いちばん短いずれ（どれも体フレーム、腕の長さ）。</summary>
    public static Vector3 Gap(Vector3 grip, Vector3 blade, float length, Vector3 foeHilt, Vector3 foeTip)
    {
        var (a, b) = (Vector3.Lerp(foeHilt, foeTip, FoeFrom), Vector3.Lerp(foeHilt, foeTip, FoeTo));
        var best = new Vector3(float.MaxValue, 0f, 0f);
        var bestLength = float.MaxValue;
        for (var i = 0; i <= Samples; i++)
        {
            var own = grip + (blade * (length * (OwnFrom + ((OwnTo - OwnFrom) * i / Samples))));
            var gap = WeaponDefense.ClosestOnSegment(own, a, b) - own;
            if (gap.LengthSquared() < bestLength)
            {
                (best, bestLength) = (gap, gap.LengthSquared());
            }
        }

        return best;
    }

    /// <summary>
    /// 型の時刻 <paramref name="time"/> でずれを効かせる割合: 技の始めから最初の打ち <paramref name="first"/> の 6 割までに滑らかに 1 へ、打った後は次の打ち
    /// <paramref name="next"/> までの半分で滑らかに 0 へ戻す（次の打ちは元の通り道で的へ行く）。
    /// </summary>
    public static float Weight(float time, float first, float next)
    {
        var x = time <= first
            ? time / MathF.Max(1e-3f, 0.6f * first)
            : 1f - ((time - first) / MathF.Max(1e-3f, 0.5f * (next - first)));
        x = Math.Clamp(x, 0f, 1f);
        return x * x * (3f - (2f * x));
    }
}

namespace MiniRing.Bots;

/// <summary>
/// 受けの形を選ぶ式（<see cref="WeaponDefense.Parry"/>）の値。受ける刃の向き × 迎える点 × 刃の上の接触点の候補のうち、
/// 腕の届き・手首・交わる角の条件を満たすものから、構えからの動きが最も小さい形を選ぶ。条件を満たす形が無ければ、条件からの外れが最も小さい形。
/// 値はラボ（RagdollBalanceVGV、2026-12-14 の受けの解法）が物理の体（バネの腕・手首）で測って選んだもの。長さは腕の長さ（肩から拳、上腕 + 前腕）を 1 とする。
/// 武器を選ばない（刀・棒・バット・トンファー…の違いは、渡される刃の長さ・両手の間隔だけ）。
/// </summary>
/// <param name="MinCross">来る線と受ける刃が交わる最小の角 [rad]。平行に近いと来る刃が受ける刃の上を滑って体へ抜ける（ラボの掃引で 0.6〜1.25 は同じ結果。35°）。</param>
/// <param name="MaxWrist">手首の開きの上限 [rad]: 肩から拳の向きと、受ける刃の向きの角で見積もる（手首の可動域。ラボの物理の体の手首の限界）。</param>
/// <param name="Extension">拳が肩から離れてよい距離 [腕の長さ]。肘を伸ばしきると肘のサーボのてこが無く押せないので、伸びきる手前まで（ラボの 0.585 m / 腕の長さ約 0.6 m）。</param>
/// <param name="BindSpan">迎える点の候補の幅: 来る線の上で、握りの側の限り（<see cref="SwordDefense.Bind"/> と体へ来る点の近い方）から、その (1 − BindSpan) 倍の所まで（握りの側ほど遅い所。迎える点は Bind より先へは出さない）。</param>
/// <param name="ContactSpan">受ける刃の上の接触点の候補の幅 [刃の長さの割合]: <see cref="SwordDefense.Forte"/> の 1/3 手前から 2/3 先まで（既定でラボの 0.2〜0.65）。</param>
/// <param name="MoveCost">構えの拳からの距離の重み [1/腕の長さ]（ラボの 1/m を腕の長さ 0.6 m で写した値）。</param>
/// <param name="TurnCost">受ける刃を今の向きから裏返す（逆向きに回す）ときに足す重み（回る途中で自分の体を通る）。</param>
/// <param name="FaceCost">押し合いの向き（2 本の線の共通の法線）が、押したい向きからずれる重み（1 − |cos|）。</param>
/// <param name="SquareCost">交わる角の、直角からのずれ [rad] の重み（直角に近いほど押す力が刃の上を滑らない）。</param>
/// <param name="ViolationCost">条件の内の形が無いとき、条件からの外れ [腕の長さ + rad + 摩擦・手の陰の余弦（単位なし）] に掛ける重み（ラボの 5/m を腕の長さで写した値）。外れの小さい形を選びつつ、
/// 外れのわずかな差で大きく回る形へ跳ばない。</param>
/// <param name="Friction">刃と刃の摩擦の係数 μ。来る刃の動きのうち受ける刃に沿う成分が、押し合いの向きの成分の μ 倍を超えると、来る刃は受ける刃の上を滑って
/// （手・体の側へ）抜ける。その超えた分を条件からの外れに数える（摩擦の円錐の外）。条件なので、円錐の内の形が 1 つでもあれば値の大きさは効かない（重みでなく入り切り）。0 は摩擦の条件を見ない（ラボの式のまま）。</param>
/// <param name="HandGuard">手を受ける刃の陰に置く条件: 受ける刃が手から来る向きの先（体の側）へ向く（刃の向き・来る向き &gt; 0）と、来る刃は受ける刃より先に握る手・前腕を通る。
/// その余弦 × この値を条件からの外れに数える。条件なので、陰に置ける形が 1 つでもあれば値の大きさは効かない（重みでなく入り切り。刃の向きの格子は ± を両方持つので、ほぼいつも陰の形がある）。0 は見ない（ラボの式のまま。ラボの物理の体で止められなかった 3 本は、握る手・腕へ入った）。</param>
/// <param name="AcrossCost">受ける刃が体を横切る向き（体の左右の軸に近い）でないときの重み（1 − |刃の向きの左右成分|）。0 なら見ない（旧）。頭の上で受ける刃を、前へ突き出さず斜め横に構える（ユーザーの指定 2026-12-20）。</param>
/// <param name="BehindCost">受ける刃・手が肩より後ろ（背中側）へ回るときの重み [1/腕の長さ]（刃の向きの後ろ成分 + 手の後ろへの距離）。0 なら見ない（旧）。振りかぶりに見える構えを避ける。</param>
public sealed record ParryShape(float MinCross = 0.61f, float MaxWrist = 0.85f, float Extension = 0.95f, float BindSpan = 0.5f, float ContactSpan = 0.45f,
    float MoveCost = 0.6f, float TurnCost = 0.4f, float FaceCost = 0.6f, float SquareCost = 0.15f, float ViolationCost = 3f, float Friction = 0f, float HandGuard = 0f, float AcrossCost = 0f, float BehindCost = 0f)
{
    /// <summary>既定（ラボの測りで選んだ値）。</summary>
    public static ParryShape Default { get; } = new();

    /// <summary>範囲の検査（外なら <see cref="ArgumentOutOfRangeException"/>）。</summary>
    public void Validate()
    {
        // 上限 1.4 rad（80°）: 刃の向きの候補は 10° 刻みなので、来る線と直角の帯がこれより細いと候補が無くなる。
        WeaponStyle.InRange(MinCross, 0f, 1.4f, "Defense.Shape.MinCross");
        WeaponStyle.InRange(MaxWrist, 0.1f, 3.2f, "Defense.Shape.MaxWrist");
        WeaponStyle.InRange(Extension, 0.3f, 1.5f, "Defense.Shape.Extension");
        WeaponStyle.InRange(BindSpan, 0f, 1f, "Defense.Shape.BindSpan");
        WeaponStyle.InRange(ContactSpan, 0f, 1f, "Defense.Shape.ContactSpan");
        WeaponStyle.InRange(MoveCost, 0f, 10f, "Defense.Shape.MoveCost");
        WeaponStyle.InRange(TurnCost, 0f, 10f, "Defense.Shape.TurnCost");
        WeaponStyle.InRange(FaceCost, 0f, 10f, "Defense.Shape.FaceCost");
        WeaponStyle.InRange(SquareCost, 0f, 10f, "Defense.Shape.SquareCost");
        WeaponStyle.InRange(ViolationCost, 0f, 100f, "Defense.Shape.ViolationCost");
        WeaponStyle.InRange(Friction, 0f, 5f, "Defense.Shape.Friction");
        WeaponStyle.InRange(HandGuard, 0f, 10f, "Defense.Shape.HandGuard");
        WeaponStyle.InRange(AcrossCost, 0f, 10f, "Defense.Shape.AcrossCost");
        WeaponStyle.InRange(BehindCost, 0f, 10f, "Defense.Shape.BehindCost");
    }
}

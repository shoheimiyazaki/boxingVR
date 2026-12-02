namespace MiniRing.Locomotion;

/// <summary>
/// 重心と足裏の層（docs/plans/LOCOMOTION_LAYER_PLAN.md）の調整値。<see cref="FighterTuning.Locomotion"/> が null なら層は無い（既定）。
/// 値は試合の記録の頭（<c>Tuning</c> の JSON）に入るので、層の有無・設定が記録から再現できる（CLAUDE.md §1.6）。
/// 値と根拠: P0b の測り（§13）。
/// </summary>
public sealed record LocomotionTuning
{
    /// <summary>
    /// 捕捉点の誤差を消す速さ k [1/s]（<see cref="Dcm.CmpCommand"/>）。誤差は e^{−k t} で減る。倒立振子の発散の速さ ω（約 3.3 /s）より大きく、
    /// 圧力中心の指令が足の押せる範囲に収まる範囲で。4 は P0b で足 10 cm 級の押しを戻せた値（8 は足裏が転がって悪かった）。
    /// </summary>
    public float CaptureRate { get; init; } = 4f;

    /// <summary>重心の高さの帰還の固有振動数 [Hz]。縦の力 F_z = m (g + ωn² (z_ref − z) − 2ζ ωn ż)。P0b の測りの 400 /s² = (3.18 Hz)²。</summary>
    public float HeightHz { get; init; } = 3.18f;

    /// <summary>重心の高さの帰還の減衰比（P0b で 0.7）。</summary>
    public float HeightDampingRatio { get; init; } = 0.7f;

    /// <summary>
    /// 足裏の点の摩擦の係数の見積り μ_eff（床の摩擦の値から余裕を取った値）。足の水平の力はここで切られる。
    /// 0.5 = 床・靴の摩擦（ボクセルの体の接触の既定）の 6〜7 割。
    /// </summary>
    public float Friction { get; init; } = 0.5f;

    /// <summary>力の配りの正則化 ε（AᵀA の対角へ。力を偏らせない。P0b の値）。</summary>
    public float WrenchEpsilon { get; init; } = 0.2f;

    /// <summary>
    /// 姿勢の PD の固有振動数 [Hz]（股・膝・足首・つま先を、層を始めたときの姿勢へ。<see cref="Fighter.ApplyJointTorque"/> から、床の力のトルクに足す）。
    /// 内蔵サーボは床の力のトルクと別のバネとして足されて喧嘩する（P0b: 22 Hz で 3 秒で崩れる）ので、立っている間は内蔵サーボを切り、この PD だけが姿勢を保つ。
    /// 明示積分なので 240 Hz の歩みで安定な範囲（≲ 20 Hz）。
    /// </summary>
    public float PostureHz { get; init; } = 5f;

    /// <summary>姿勢の PD の減衰比。</summary>
    public float PostureDampingRatio { get; init; } = 1f;

    /// <summary>
    /// 足首の内返し・外返し（足の前向きの軸まわり）を、落ち着いたときの向きに保つ剛さ [m/rad]（0 で無し）: K = 体重 [N] × この値 [N·m/rad]。足の半幅が 5 cm なら、
    /// 0.5 m/rad は 0.1 rad の傾きで圧力中心を縁いっぱいへ動かすモーメント。片足へ体重を乗せ切ると圧力中心が足の縁へ寄り、足の向きに剛さが無いと（足首の内返しの限界 40° まで）
    /// 転がって倒れた（P3a の体重移動で足が −41° まで転がった）。足は軽く、明示積分の PD では 1 歩の安定の限界（K &lt; I/dt²）を超えるので、暗黙の PD（ソルバーの
    /// 柔らかい拘束と同じ式: 高い剛さでも発散しない）で出す。
    /// </summary>
    public float AnkleRollStiffness { get; init; } // 既定 0（比べるため）。測り: 0.1〜2 m/rad で静かな立ちは崩れない。体重移動では荷重のかかった足のロールが −27° → −5° に収まったが、倒れる時刻は延びなかった（別の原因が前に出る）。LOCOMOTION_LAYER_PLAN §13 P3b

    /// <summary>足首の前後の傾き（底屈・背屈）を保つ剛さ [m/rad]（0 で無し）。既定 0: 0.05 でも静かな立ちが 4.5 秒で崩れる（前後の圧力中心を動かす底屈・背屈のトルクの先出しと喧嘩する）。</summary>
    public float AnklePitchStiffness { get; init; }

    /// <summary>足裏を平らに保つ PD の減衰比。</summary>
    public float AnkleRollDampingRatio { get; init; } = 1f;

    /// <summary>
    /// 骨盤の向きを鉛直へ起こす剛さが、倒立振子の倒れる剛さ m g z（z = 重心の高さ）の何倍か（0 で無し）。床のモーメントの目標へ足す（体全体が床のモーメントで起き上がる向き）。
    /// P0b の測りでは、重心まわりのモーメントに固定の大きさ（1500 N·m/rad・4000）を足し、強いほど崩れた。倒立振子の剛さの倍率で与えると体の大きさに依らない。
    /// </summary>
    public float TrunkStiffnessRatio { get; init; } // 既定 0: 試した結果、1.5 倍は体重移動が悪化（2.5 秒）、0.3 倍は少し延びた（4.6 秒）だけ、負の符号は 1.5 秒で崩れた。符号は正が正しいが、効かせ方（足首の戦略との取り合い）は P3b で作り直す

    /// <summary>骨盤の向きの PD の減衰の時間 [秒]（減衰 = 剛さ × この時間 × 角速度）。</summary>
    public float TrunkDampingTime { get; init; } = 0.07f;

    /// <summary>生成直後の体が落ち着く（立ち姿の高さと重心の置き場所を基準に取る）までの時間 [秒]。この間は重さの先出しと姿勢の PD だけ。</summary>
    public float SettleSeconds { get; init; } = 1f;

    /// <summary>
    /// 立っている間、脚の内蔵サーボ（股・膝・足首・つま先）の力を切る（既定 真）。偽にすると内蔵サーボが残る（比べるため）。
    /// 倒れているとき・起き上がるときは今まで通り内蔵サーボが働く。立っている / いないで分ける近道ではなく、層が駆動を持つ間の置き換え（DEBT: 層が 2 つのモデルの間）。
    /// </summary>
    public bool SilenceLegServos { get; init; } = true;
}

/// <summary>
/// 層への目標（P3a は体重の置き場だけ。拡張: 高さ・胴の向き・速さ）。入力元（検査台・ボット・コントローラ・VR）が出す値で、位置や姿勢は書き換えない
/// （<see cref="FighterCommand"/> との写しは P6）。
/// </summary>
/// <param name="WeightShift">体重の置き場: 0 = 前足（足 0）の足裏の中心の上、1 = 後ろ足の上（0〜1 の途中は 2 つの中心の間の線上）。null なら、立ち姿が落ち着いたときの重心の置き場所のまま。</param>
public readonly record struct LocomotionGoal(float? WeightShift);

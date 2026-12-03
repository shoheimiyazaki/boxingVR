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
    public float AnkleRollStiffness { get; init; } = 2f; // 測り: 0.1〜2 m/rad で静かな立ちは崩れない。体重移動では荷重のかかった足のロールが −27° → −5° に収まる。0 で無し（比べるため）。LOCOMOTION_LAYER_PLAN §13 P3b

    /// <summary>足首の前後の傾き（底屈・背屈）を保つ剛さ [m/rad]（0 で無し。K = 体重 × この値）。力のずれ（姿勢の PD・縦の力の積み増し）を直した後の測り: 0.02〜0.1 で体重移動（置き場 0.25）の倒れる時刻が 4.1 → 7.2〜9 秒以上、0.15 以上は静かな立ちが崩れる（足の前後の傾きの PD が、足首のトルクで圧力中心を動かす先出しと喧嘩する）。置き場 0.1 以下（ほぼ片足に乗り切る）は 4〜6 秒で倒れ、浮いた足を降ろす・踏み替える戦略（P3b/P4）が要る。</summary>
    public float AnklePitchStiffness { get; init; } = 0.05f;

    /// <summary>
    /// 姿勢の PD のトルクのうち、足先の力（床の力）として出る成分を取り除き、足先の力を変えない成分だけを掛ける（偽で従来: そのまま掛ける）。
    /// 姿勢の PD は脚の伸び（縦の力）を打ち消し、層が配った床の力と実際の床の力がずれて（体重移動で配った 165%W に対し床 100%W）、
    /// 配った力の前提で計算した関節トルクの反作用が骨盤へ過大に入る（P3b の 2 回目の測り）。足に掛かる力 f・モーメント m（足裏の着いた点の重心まわり）が
    /// 股・膝・足首に作るトルクの範囲を最小二乗で当てて取り除く（脚ごと、着いた点がある脚だけ）。
    /// </summary>
    public bool PostureNullSpace { get; init; } = true;

    /// <summary>
    /// 足の箱（かかと・つま先）と床の接触のばねの固さ [Hz]（0 で世界の値 17.87 Hz のまま）。足裏の部品の近道（docs/plans/LOWER_BODY_COMPONENTS_PLAN.md F0）:
    /// 世界の接触のばねは質量によらない固さなので、体重を関節越しに受ける軽い足の箱は、荷重/足の質量/ω² だけ床へ沈む（体重の半分で 46 mm、100%W で約 95 mm、足の傾き 9°）。
    /// 実物の足裏（かかとの肉）は荷重で数 mm 縮む程度。40 Hz で沈みは (17.87/40)² = 0.2 倍（46 → 9 mm）、かかとの傾きは 9° → 1.4°。
    /// 足の箱だけ（床以外の相手との接触にも効く）。物理の量ではなく設定の近道（DEBT）。
    /// </summary>
    public float FootContactHz { get; init; } = 40f;

    /// <summary>
    /// 足の作用が足を平らに保つ剛さ（体重 × この値 [m/rad]。ロールとピッチ。0 で無し）。圧力中心が傾き 1 rad あたりこの距離ずれる量（傾き 0 で指令の圧力中心が出る）。
    /// 支えの対（S2）の値 0.1 から。足裏の接触のばね（傾き ↔ 圧力中心）だけだと、圧力中心の目標が足の外のとき、足が前へ転がり始めて支え（着いた点の凸包）が縮み、転がり続ける。
    /// </summary>
    public float FootFlatStiffness { get; init; } = 0.1f;

    /// <summary>
    /// 脚の姿勢（骨盤に対する腿、腿に対するすねの向き）を基準へ戻す固さ [Hz]（0 で無し）。床の力と取り合う成分は除き、足の着いていない脚はそのまま保つ（脚の部品 F3）。
    /// </summary>
    public float LegPostureHz { get; init; } = 5f;

    /// <summary>
    /// 遊脚（浮いている脚、<see cref="SwingLeg"/>）の足首の位置の追従の固さ [Hz]（PD の固有振動数、減衰比は <see cref="PostureDampingRatio"/>）: 仮想の力 = 脚の有効質量 × (ωn² 位置の誤差 + 2ζωn 速度の誤差 + 目標の加速度)。
    /// 高いほど目標に張り付くが、足首の力が荒くなる（脚の慣性・関節の位相の遅れで 12 Hz を超えると不安定になりうる。測った値は docs/plans/LOWER_BODY_COMPONENTS_PLAN.md §5.2）。
    /// </summary>
    public float SwingLegHz { get; init; } = 6f;

    /// <summary>
    /// 縦の力の指令の上限（体重の何倍か。0 で上限なし）。脚が伸び切る（膝が 2〜3° まで伸び、腰から足首までが最大の 84.6 cm に近づく）と、それ以上の押しは床へ出ず（関節の限界が受けると読む。限界の値は未確認）、
    /// 高さの PD の指令だけが積み増しになる（P3b の 2 回目: 体重移動で膝が 2〜3° に伸び切り、配った 166〜218%W に対し床 100%W）。
    /// 出せない力を指令に含めると、各関節のトルク（配った力の前提）が過大になり骨盤へ過大な反作用が入る。出せる力の上限を与える。1.05 では高さの PD は実質「押し下げる」だけ（上へ押す余裕は体重の 5%）で、高さは姿勢の PD の基準が決める（DEBT: 層の高さの制御が弱い）。
    /// </summary>
    public float HeightForceLimit { get; init; } = 1.05f; // 0〜4.2 秒の体重移動で、配った力と床の差の平均は 上限なし 21〜53%W、1.3 で 17%W、1.15 で 11%W、1.05 で 3.5%W（姿勢の射影あり）

    /// <summary>足裏を平らに保つ PD の減衰比。</summary>
    public float AnkleRollDampingRatio { get; init; } = 1f;

    /// <summary>
    /// 骨盤の向きを鉛直へ起こす剛さが、倒立振子の倒れる剛さ m g z（z = 重心の高さ）の何倍か（0 で無し）。床のモーメントの目標へ足す（体全体が床のモーメントで起き上がる向き）。
    /// P0b の測りでは、重心まわりのモーメントに固定の大きさ（1500 N·m/rad・4000）を足し、強いほど崩れた。倒立振子の剛さの倍率で与えると体の大きさに依らない。
    /// </summary>
    public float TrunkStiffnessRatio { get; init; } // 既定 0: 試した結果、1.5 倍は体重移動が悪化（2.5 秒）、0.3 倍は少し延びた（4.6 秒）だけ、負の符号は 1.5 秒で崩れた。符号は正が正しいが、効かせ方（足首の戦略との取り合い）は P3b で作り直す

    /// <summary>
    /// 鉛直まわりの向き（骨盤のヨー）を落ち着いたときの向きに保つ、床のモーメントの固有振動数 [Hz]（0 で無し）。
    /// 体重を片足へ寄せて残りの足が抜けると、体全体が立っている足を軸にヨーで回り出し（P3b の 6 回目: 骨盤が 1 秒で約 70°）、降ろす足の向きがずれて崩れる。
    /// 床のモーメントの目標にヨーの項がなかったので、ヨーは何も戻さない中立の動きだった。
    /// </summary>
    public float YawHoldHz { get; init; } = 2f; // 置き場 0.1 で骨盤のヨーのずれ: 0 Hz は 5.0 秒に約 70°、4 Hz で ±3°（倒れる時刻は 6.13 秒 → 5.75〜6.06 秒でほぼ変わらない）。2 Hz は静かな立ちを変えない

    /// <summary>ヨーを保つ床のモーメントの減衰比（速さは全身の角運動量 L_y で取る）。</summary>
    public float YawHoldDampingRatio { get; init; } = 1f;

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

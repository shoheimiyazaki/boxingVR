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
    /// 足の向きを保つ剛さ [m/rad]（0 で無し）: 剛さ K = 体重 [N] × この値 [N·m/rad]。足が 1 rad 傾くと体重 × この値のモーメントで戻す。足の半幅が 5 cm なら、
    /// 0.5 m/rad は 0.1 rad の傾きで圧力中心を縁いっぱいへ動かすモーメント。片足へ体重を乗せ切ると圧力中心が足の縁へ寄り、足の向きに剛さが無いと（足首の内返しの限界 40° まで）
    /// 転がって倒れた（P3a の体重移動で足が −41° まで転がった）。足は軽く、明示積分の PD では 1 歩の安定の限界（K &lt; I/dt²）を超えるので、暗黙の PD（ソルバーの
    /// 柔らかい拘束と同じ式: 高い剛さでも発散しない）で出す。
    /// </summary>
    public float FootFlatStiffness { get; init; } // 関節トルクの道の測り。支えの対の道は床の力が足首を通らないので 0.1 でも 12 秒立つ（FighterTuning.SupportPairStand、SUPPORT_PAIR_PLAN §5 S2）。 既定 0: 試した結果、K = 体重 × 0.02 m/rad までは立てたが、0.08 以上は静かな立ち（6 秒）が崩れた（足の向きの剛さがモーメントの先出しと二重になる）。LOCOMOTION_LAYER_PLAN §13 P3a

    /// <summary>足裏を平らに保つ PD の減衰比。</summary>
    public float FootFlatDampingRatio { get; init; } = 1f;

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

    /// <summary>
    /// 床の力を体へ渡す出し方（docs/plans/SUPPORT_PAIR_PLAN.md）。<see cref="SupportDrive.JointTorques"/>（既定）は脚の関節トルク（自力の脚、親の計画 §3.8）、
    /// <see cref="SupportDrive.Pair"/> は支えの対（骨盤と足裏の点の、同じ作用線の上の体の中の力。出せる範囲は肢の関節の上限と接触の物理で縛る）。目標と配りは同じ。
    /// </summary>
    public SupportDrive Drive { get; init; } = SupportDrive.JointTorques;

    /// <summary>
    /// 足の箱（かかと・つま先）と床の接触のばねの固さ [Hz]（0 で世界の値 17.87 Hz のまま）。足裏の部品の近道（docs/plans/LOWER_BODY_COMPONENTS_PLAN.md F0）:
    /// 世界の接触のばねは質量によらない固さなので、体重を関節越しに受ける軽い足の箱は、荷重/足の質量/ω² だけ床へ沈む（体重の半分で 46 mm、100%W で約 95 mm、足の傾き 9°）。
    /// 実物の足裏（かかとの肉）は荷重で数 mm 縮む程度。40 Hz で沈みは (17.87/40)² = 0.2 倍（46 → 9 mm）、かかとの傾きは 9° → 1.4°。
    /// 足の箱だけ（床以外の相手との接触にも効く）。物理の量ではなく設定の近道（DEBT）。
    /// </summary>
    public float FootContactHz { get; init; } = 40f;

    /// <summary>
    /// 支えの対の体の向きの PD の固有振動数 [Hz]（骨盤の向きを基準へ戻す、重心まわりのモーメント。SUPPORT_PAIR_PLAN §2.3）。関節トルクの出し方では使わない。
    /// 2 Hz = 倒立振子の発散の速さ ω（約 3.3 /s ≒ 0.5 Hz）より十分速く、明示の力（240 Hz）で安定な範囲。S1 の測りで決め直す。
    /// </summary>
    public float AttitudeHz { get; init; } = 2f;

    /// <summary>
    /// 仮想の足裏の広げ量 [m]（支えの対だけ。0 で無し）: 足ごとに、床の力の作用点（足裏の点）を足の向きの前後・左右へ、足の中心から外へこの量だけずらした仮想の足裏へ配る。
    /// 重心に対して床の力の作用線を取れる範囲（圧力中心の置き場所）が、足の縁よりこの量だけ外まで広がる（片足へ体重を乗せ切るときの余裕）。
    /// 力の対は広げた点で足に掛かる（体の中の力のまま）ので、実際の足裏の外へ広げすぎると足が縁で転がる（物理が出す）。足裏の範囲を超えた分は「足が耐えられる範囲」ではなく、
    /// 足首・足の向きの PD が受け止められる範囲。広げ量は調整値で、測って決める（SUPPORT_PAIR_PLAN §5 S2）。
    /// </summary>
    public float SoleMargin { get; init; }

    /// <summary>
    /// 落ち着いたときの重心の、両足の足裏の中心を結ぶ線からのずれ（線に垂直な向き。足を左右に開いた立ちでは前後）のうち、重心の基準に残す割合。1 = 落ち着いた位置のまま（既定。層の P0〜P3 の測りはこれ）、
    /// 0 = 足裏の中心を結ぶ線の上（前後とも足裏の余裕が最大）。落ち着いた位置は脚のサーボのたわみ・脚の重さの運び方で数 cm 動く
    /// （支えの対で、脚の重さを骨盤が持つ割合 0 → 1 で、重心は足裏の中心の後ろ 0.4 cm → 5.4 cm に落ち着き、後ろの押しの限界が 0.22 → 0.12 m/s に落ちた（足の箱 17.87 Hz のとき）。SUPPORT_PAIR_PLAN §S2 の続き 2）。
    /// 基準は重心の置き場であって位置の書き込みではない（重心はこの基準へ捕捉点の帰還で戻る）。
    /// </summary>
    public float SettledOffsetShare { get; init; } = 1f;

    /// <summary>支えの対の体の向きの PD の減衰比。</summary>
    public float AttitudeDampingRatio { get; init; } = 1f;

    /// <summary>
    /// 脚の部位（腿・すね・足）の自分の重さのうち、骨盤が持つ割合（支えの対だけ。0 で無し、1 で全部）。0 のとき脚の重さは足から床へ直に落ち、
    /// 床の力の配り（全身の重さを骨盤へ運ぶ）との差を脚の内蔵サーボが関節で受け止める（サーボと対の喧嘩）。1 にすると各部位へ上向きの力 m g を掛け、同じ作用線で骨盤へ −m g を返す
    /// （体の中の力。運動量・角運動量は変えない）: 脚の重さは骨盤が持つことになり、配りの総量（全身の重さ）と骨盤が受ける力が合って、サーボは形を保つだけでよい。
    /// </summary>
    public float LegSelfWeight { get; init; }
}

/// <summary>床の力を体へ渡す出し方（<see cref="LocomotionTuning.Drive"/>）。</summary>
public enum SupportDrive
{
    /// <summary>脚の関節トルク（ヤコビアン転置の静力学、自力の脚）。</summary>
    JointTorques,

    /// <summary>支えの対（仮想の剛い脚: 骨盤と足裏の点の対の力）。</summary>
    Pair,
}

/// <summary>
/// 層への目標（P3a は体重の置き場だけ。拡張: 高さ・胴の向き・速さ）。入力元（検査台・ボット・コントローラ・VR）が出す値で、位置や姿勢は書き換えない
/// （<see cref="FighterCommand"/> との写しは P6）。
/// </summary>
/// <param name="Yaw">体の向きの目標（骨盤の前の向きのワールドのヨー [rad]。<c>atan2(前.X, 前.Z)</c>）。null なら、立ち姿が落ち着いたときの向きのまま。支えの対だけが使う（体の向きの PD の基準をこの向きへ回す。回すモーメントは足裏の摩擦が出せる範囲）。</param>
/// <param name="WeightShift">体重の置き場: 0 = 前足（足 0）の足裏の中心の上、1 = 後ろ足の上（0〜1 の途中は 2 つの中心の間の線上）。null なら、立ち姿が落ち着いたときの重心の置き場所のまま。</param>
public readonly record struct LocomotionGoal(float? WeightShift, float? Yaw = null);

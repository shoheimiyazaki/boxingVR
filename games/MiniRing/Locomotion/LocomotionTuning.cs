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
    /// 基節（coxa）を持つ脚（六足・八足）の、荷重を床へ伝える鎖（つま先の蝶番・足首・膝・股・基節の蝶番）の位置の拘束のバネの固さ [Hz]（0 で既定のまま）。
    /// バネの固さは換算の質量に比例するので、軽い足（かかと 0.26 kg・尖端の柱 0.015 kg）の関節は、既定の周波数では体重の 1/6 を支えると 20 mm 以上縮み、膝が伸び切って
    /// 床の力を関節トルクで出せない（6 本とも 4%W 前後、指令 16.7%W）。240 Hz でソルバーの速度反復が 16 以上なら 6 本とも指令どおり（16.7%W、膝は 16.6° で保つ）。
    /// 反復 8 では非対称に崩れる（同じ脚が 3〜22%W）。反復の数は世界を作る側の仕事（<c>PhysicsWorld.DefaultVelocityIterationCount</c>）。
    /// 二足には掛けない（二足は重い足で、既定のままで測りに合う）。物理の量ではなく設定の近道（docs/DEBT.md「基節の脚の関節の固さ」）。
    /// </summary>
    public float MultiLegChainHz { get; init; } = 240f;

    /// <summary>
    /// 基節の蝶番（骨盤 ↔ 基節）の内蔵のバネ（ツイストのサーボ）の固さ [Hz]（0 で既定のまま）。周波数で決まる固さは換算の慣性に比例し、基節は軽い（0.4 kg）ので
    /// 既定（<see cref="FighterTuning.LegServoHz"/>）では脚の重さのモーメントを受けられず、基節が可動域の外まで回って脚が沈む。脚の部品が基節のトルクを出す前提の値。
    /// </summary>
    public float CoxaServoHz { get; init; } = 300f;

    /// <summary>
    /// 生成の直後の膝の曲がり [度]（0 で今まで通り伸びた脚）。関節トルクで床の力を出す層は、伸び切った脚だと膝のてこが 0 で、骨が体重を支え、揺れると曲がり込む。
    /// 多足の体を層で立たせるときの設定（<c>Fighter.CrouchLegs</c>）。二足の既定は 0。
    /// </summary>
    public float StandKneeFlexDegrees { get; init; }

    /// <summary>
    /// 捕捉点の戻しが求めた CMP を、足が圧力中心を置ける範囲（配りに使う着いた足裏の凸包）へ射影してから水平の床の力を求める。偽（既定）は射影しない（今まで通り。
    /// 範囲の外へ 20 cm 超指令する窓が拳のある窓の 9 割: LOWER_BODY_COMPONENTS_PLAN §5.12）。実験の間だけの近道の候補。
    /// </summary>
    public bool CmpProjection { get; init; }

    /// <summary>
    /// 踏み出しの引き金を「今の制御のまま待つと捕捉できないか」にする: 今の制御が出す CMP を足の範囲へ射影し、踏み出しの時間 T（<see cref="StepSeconds"/> + 着地の分）が過ぎたときの
    /// 捕捉点 ξ(T) = p + (ξ − p) e^{ωT} が足の押せる範囲の外へ出る距離が <see cref="StepTriggerDeficit"/> を超えたら踏み出す（偽 = 今まで通り、今の捕捉点の不足）。
    /// 実験の間だけの近道の候補（LOWER_BODY_COMPONENTS_PLAN §5.12）。
    /// </summary>
    public bool StepTriggerPredicted { get; init; }

    /// <summary>予測の引き金（<see cref="StepTriggerPredicted"/>）の閾値 [m]（止まっているとき）。0 なら <see cref="StepTriggerDeficit"/> と同じ。歩く指令があるほど今まで通りの閾値へ連続につなぐ。</summary>
    public float StepTriggerPredictedDeficit { get; init; }

    /// <summary>予測の引き金を、今までの引き金（捕捉点・参照が範囲を出る）に足す（二つの大きいほうで引く）。偽なら予測だけで引く（歩く指令で参照が範囲を出ても引かれず、歩けない）。</summary>
    public bool StepPredictAddsToOld { get; init; }

    /// <summary>踏み出しの相（移動・振り・着地）の間も、歩く速さの指令を保つ（偽なら目標が体重の置き場だけになり、指令の速さが <see cref="WalkAcceleration"/> で 0 へ戻る）。</summary>
    public bool StepKeepsVelocity { get; init; }

    /// <summary>予測の捕捉点を、参照の捕捉点の道（指令の速さで進む）からのずれで測る（<see cref="StepTriggerPredicted"/> のとき。<see cref="StepTriggerOnReference"/> と同じ考え）。</summary>
    public bool StepPredictRelative { get; init; }

    /// <summary>参照の道の進みを、入力元が求める速さ（目標）で測る（<see cref="StepPredictRelative"/> のとき。偽なら加速の上限で追っている途中の指令の速さ）。</summary>
    public bool StepPredictWantedVelocity { get; init; }

    /// <summary>
    /// 落ち着くまで（<see cref="SettleSeconds"/>）の縦の力に足す、重心の縦の速さへのダンピングの割合（0 で今まで通り体重だけ。1 で高さの PD のダンピング項 2ζωn·Vy と同じ強さ）。
    /// 体重だけを支える間は、着地の下向きの速さを止めるものが無く、膝を曲げた体はそのまま沈み続けて潰れる（伸びた脚は骨が止める）。多足を膝を曲げて立たせるときの設定。二足の既定は 0。
    /// </summary>
    public float SettleHeightDamping { get; init; }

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

    /// <summary>
    /// 部品を積んだ制御（<see cref="StandController"/>: F6 → F4 → F5 → F3 → F2、docs/plans/LOWER_BODY_COMPONENTS_PLAN.md）を使うか（偽で一枚岩の層 <see cref="LocomotionLayer"/>）。
    /// 層を使う体だけの設定で、既定の体・チェックサムは変わらない。
    /// </summary>
    public bool Components { get; init; }

    /// <summary>骨盤の傾き（ロール・ピッチ）を鉛直へ戻す床のモーメントの固有振動数 [Hz]（0 で無し。F4 の <see cref="TrunkOrientation"/>）。モーメント = 重心まわりの慣性 × ωn² 傾き − 2ζωn 角運動量。</summary>
    public float TrunkTiltHz { get; init; } = 3f; // 測り（ComponentStandTests）: 2.5 Hz 未満は骨盤が前へ倒れて 3 秒以内に崩れる、3 Hz で骨盤の傾き 0.1°（0 で 14°）。部品を積んだ制御（Components）だけが読む。

    /// <summary>
    /// 踏み出し（F7、<see cref="Stepper"/>）を始める、捕捉点が <see cref="LocomotionState.Pushable"/>（足裏の点の凸包を <see cref="LocomotionParameters.CopMarginRatio"/> 0.5 で縮めた範囲。
    /// 足の作用が実際に使う <see cref="FootCopMarginRatio"/> の範囲より狭い）の外へ出た距離 [m]（0 で踏み出さない）。部品を積んだ制御だけが読む。
    /// </summary>
    public float StepTriggerDeficit { get; init; }

    /// <summary>
    /// 床の力の配り（立脚の配り <see cref="StanceSplit"/> と、対の道の足ごとの配り <see cref="PairFootDrive"/>）で、前の歩の答えの受動集合から有効集合法を始める
    /// （<see cref="WrenchDistribution.WarmStart"/>）。毎歩ほぼ同じ配りなので反復が減る。解は一意なので答えは丸めの差しか変わらない。false なら毎回空から（今まで通り）。
    /// 部品を積んだ制御（Components）だけが読む。
    /// </summary>
    public bool WarmStartDistribution { get; init; }

    /// <summary>
    /// 遊脚の着地点を、運んでいるあいだ取り直す速さの上限 [m/s]（0 = 踏み出しの始めに 1 回だけ決める）。遊脚の 0.25 秒のあいだに重心は動き、始めに決めた着地点の予測（<see cref="Dcm.TouchdownCapture"/>）は
    /// 外れる（前へ 0.25 m/s: 捕捉誤差が踏み出しの始めの +16 cm から、着地のころ −26 cm へ反転して先へ出すぎ、続く歩が追いつけず倒れる。LOWER_BODY_COMPONENTS_PLAN §5.7）。
    /// 残り時間での予測へ着地点を寄せる（経路は始点から着地点への最小躍度の曲線なので、着地点を動かすと足首の目標が飛ぶ。1 ステップに動かす量をこの速さで抑える）。
    /// </summary>
    public float StepReplanRate { get; init; }

    /// <summary>
    /// 床の力の配り（<see cref="StanceSplit"/>）から、浮かせる足（踏み出す足・着地のあと揃える足）の点を外す。偽だと、浮かせ始めでまだ床に触れている足にも力が配られ、その足は床の力を出さない（脚の関節の道が運ぶだけ）ので
    /// 力が消え、体重を受ける足の割合が 0 になって落ちる（続けた歩きの 3 歩目: 配り 1.00/0.00 で床の縦の力 0、骨盤が自由落下。計画 §5.7）。
    /// </summary>
    public bool SplitExcludesSwingFoot { get; init; }

    /// <summary>
    /// 踏み出しを始める条件に、測った捕捉点だけでなく、捕捉点の参照（指令の速さで先へ動く）が支えの外へ出たことも使う（捕捉点の外れと参照の外れの大きい方）。
    /// 偽だと、ゆっくりの歩きの指令で参照だけが先へ走り、測った捕捉点が足の外へ出るまで（20 cm の誤差がたまるまで）踏み出さず、そのあとの 1 歩が激しい（続けた歩きの帳簿、計画 §5.7）。
    /// 止まっていれば参照は支えの中なので、止まっている間の結果は変わらない。
    /// </summary>
    public bool StepTriggerOnReference { get; init; }

    /// <summary>
    /// 入力元の移動の指令（<see cref="FighterCommand.MoveWorld"/>、水平・長さ 1 以下）を、重心の速さの目標（<see cref="LocomotionGoal.Velocity"/>）へ写すときの、指令の量 1 の速さ [m/s]（0 = 写さない）。
    /// 速さの目標 = 移動の指令（長さ 1 以下に切った向きと量）× この値。指令が 0 のあいだは目標を変えない（検査台などが <see cref="Fighter.LocomotionGoal"/> に直接入れた目標はそのまま働く。何も入れていなければ止まる）。
    /// 上限は、層が今歩ける速さ（前後左右へ 0.2〜0.3 m/s: <c>LocomotionGoal.Velocity</c> の歩行の記録）で頭打ちにする値。ボットの移動の量は連続なので、量が半分なら速さも半分。
    /// 体重の置き場・向きの目標（<see cref="LocomotionGoal.WeightShift"/>・<see cref="LocomotionGoal.Yaw"/>）は <see cref="Fighter.LocomotionGoal"/> のまま。部品を積んだ制御（Components）が読む。
    /// </summary>
    public float CommandVelocityMax { get; init; }

    /// <summary>
    /// 立脚の配り（<see cref="StanceSplit"/>）に、脚の関節のトルクの上限を条件として入れる（<see cref="LegLimitRows"/>: 足の点の力が股・膝・足首に作るトルクが
    /// 体の強さ <see cref="Fighter.GetLegTorqueLimits"/> を超えない）。出せない力は初めから配らない。上限を超える分は、配りの最小二乗で減らす（重い重みの行。<see cref="WrenchDistribution"/>）ので、
    /// 足りない分は床の合力が欲しい値に届かず、体が傾く（倒れ始める）という結果になる。
    /// 関節の道（<see cref="FootDriveKind.Joint"/>）だけに意味がある: 対の道は床の力が骨盤と足の間の体の中の力で、脚の関節を通らず、足ごとの配りが自分の上限の行を持つ。
    /// 真（既定）。偽なら上限を入れない（関節の道は <see cref="JointLimitScale"/> を 12 などに上げて後から切る古い道。比べ用）。部品を積んだ制御（Components）だけが読む。
    /// </summary>
    public bool SplitJointLimits { get; init; } = true;

    /// <summary>踏み出す足を運ぶ時間 [s]（人の 1 歩の遊脚期 0.3〜0.4 秒）。</summary>
    public float StepSeconds { get; init; } = 0.25f; // 測り（standbench の掃引）: 0.35 秒は後ろ 0.35〜0.43、0.25 秒＋軽い足＋短い外挿は 0.7、0.2 秒は悪化

    /// <summary>踏み出す足を持ち上げる高さ [m]。</summary>
    public float StepLift { get; init; } = 0.05f;

    /// <summary>1 歩の長さの上限 [m]（足の中心から着地の中心まで。脚の長さ 0.84 m の半分ほど）。</summary>
    public float StepMaxLength { get; init; } = 0.5f;

    /// <summary>着地した足に荷重を戻して落ち着くまでの時間 [s]。</summary>
    public float StepLandSeconds { get; init; } = 0.4f;

    /// <summary>
    /// 立脚の姿勢のトルクの範囲の投影が全部かかる荷重（体重の割合）。これ未満では、荷重に比例して弱め、除かれなかった姿勢のトルク（膝の曲がりを基準へ戻す）が残る
    /// （<see cref="StanceLeg"/>。部品を積んだ制御が重みを渡したとき）。大きくすると、荷重の軽い脚の膝が曲がりを保つ。
    /// </summary>
    public float LegPostureBlendLoad { get; init; } = 0.1f;

    /// <summary>
    /// 歩く速さの指令がこの速さ [m/s] 以上のとき、捕捉点の参照を落ち着いた位置へ寄せる割合（<see cref="SettledOffsetShare"/>）を 0（足裏の中心）にする（0 = 無効 = 常に <see cref="SettledOffsetShare"/>）。
    /// 割合 = <see cref="SettledOffsetShare"/> × max(0, 1 − 指令の速さ / この値) で、止まっていれば今まで通り、歩くほど足裏の中心へ連続に寄る（場合分けではない）。
    /// 打ち合いは 0.5（0 は打たれていないのに倒れる）、左右の歩きは 0（0.5 は左が倒れる）が要る競合の仮説 H1（LOWER_BODY_COMPONENTS_PLAN §5.6）。
    /// </summary>
    public float SettledOffsetWalkSpeed { get; init; }

    /// <summary>重心の速さの目標（<see cref="LocomotionGoal.Velocity"/>）へ寄せる加速度の上限 [m/s²]（指令の速さを最小躍度でなく一定の加速度で滑らかにする。B5a）。</summary>
    public float WalkAcceleration { get; init; } = 1f;

    /// <summary>着地のあと、重心の置き場を、着地した足の上（真）にするか、2 つの足の真ん中（偽）にするか。</summary>
    public bool StepLandOnLanded { get; init; }

    /// <summary>着地のあと、取り残された足（立っていた足）を、着地した足の横へ低く滑らせて揃える（2 歩目）か。偽なら取り残された足は姿勢の PD に任せる。</summary>
    public bool StepJoin { get; init; }

    /// <summary>揃える足を滑らせ始める、着地した足の荷重の割合（足の荷重 ÷ 両足の荷重）。</summary>
    public float StepJoinLoad { get; init; } = 0.7f;

    /// <summary>着地のあと、荷重が <see cref="StepJoinLoad"/> に届かなくても揃え始める待ち時間 [s]。</summary>
    public float StepJoinWait { get; init; } = 0.3f;

    /// <summary>揃える足を運ぶ時間 [s]。</summary>
    public float StepJoinSeconds { get; init; } = 0.5f;

    /// <summary>揃える足の持ち上げ [m]（低く滑らせる）。</summary>
    public float StepJoinLift { get; init; } = 0.02f;

    /// <summary>
    /// 踏み出しの引き金の「押せる範囲」を、足の作用が実際に使う余裕（<see cref="FootCopMarginRatio"/>）で測る（真）か、測りの <see cref="LocomotionState.Pushable"/>（余裕 0.5 固定）で測る（偽）か。
    /// 余裕の小さい足の駆動（対の道は 0）で、足首の戦略で戻せるのに踏み出して崩れるのを避ける。
    /// </summary>
    public bool StepTriggerUsesActuatorMargin { get; init; }

    /// <summary>
    /// 関節の道（<see cref="JointFootDrive"/>）が、関節のトルクを体の強さの上限（<see cref="Fighter.GetLegTorqueLimits"/>: 体格 × 筋肉の残り × 張り × 活力）で切るか。
    /// 偽だと張りも傷も無視して立つ（張り 0.17・意識 0 でも 9.7 秒立った）。張り 1・無傷では上限が静かな立ちのトルクより大きく、真でも結果は変わらない。
    /// </summary>
    public bool JointLimitsFollowBody { get; init; } = true;

    /// <summary>
    /// 関節の道が股・膝のトルクを切る上限の倍率（<see cref="JointLimitsFollowBody"/> のとき）。1 = 体の強さの上限そのまま（物理の値）。
    /// 立脚の配りが上限を条件に入れる（<see cref="SplitJointLimits"/> 真、既定）と、片足へ寄せるときに要るトルクの比は股 1.03・膝 0.99 で上限の中に収まり、1 で張り 1 の結果が変わらない。
    /// 配りが上限を知らなかったとき（<see cref="SplitJointLimits"/> 偽）は、要るトルクが上限の 2.15 倍・1.80 倍で張り 1 でも切れたので、12 倍を掛けて切っていた（数値の選び方。2026-12-04 に外した）。
    /// </summary>
    public float JointLimitScale { get; init; } = 1f;

    /// <summary>踏み出す足を、捕捉点に近い足（偽）でなく、いま荷重の軽い足（真）にする。</summary>
    public bool StepLightFoot { get; init; } = true; // 測り: 近い足は 右 0.43、軽い足は 右 1.0 m/s（横の押しでは、近い足が押しの向きの荷重を受けて持ち上げられない）

    /// <summary>着地点を決める捕捉点の外挿に足す、着地後に荷重が乗るまでの時間の割合（<see cref="StepLandSeconds"/> のこの倍）。外挿は e^{ω T} 倍なので、大きいと小さい不足でも歩幅が上限に張り付く。</summary>
    public float StepLandShare { get; init; } = 0.2f; // 測り: 0.5 は後ろ 0.43、0.2 は 0.53（0 は悪化）

    /// <summary>体重を立つ足へ移すのを待つ最大の時間 [s]。</summary>
    public float StepTransferSeconds { get; init; } = 0.15f; // 測り: 0.3 は後ろ 0.43、0.15 は 0.5

    /// <summary>踏み出す足を持ち上げてよい荷重の割合（足の荷重 ÷ 両足の荷重）。</summary>
    public float StepLiftLoad { get; init; } = 0.4f; // 測り: 軽い足を選ぶので、荷重が 4 割まで下がれば持ち上げてよい

    /// <summary>部品を積んだ制御（<see cref="Components"/>）の下の段: 足ごとの床の力・圧力中心をどう出すか（<see cref="FootDriveKind"/>）。既定は関節の道。</summary>
    public FootDriveKind FootDrive { get; init; } = FootDriveKind.Joint;

    /// <summary>
    /// 部品を積んだ制御の高さの参照が、今の高さへゆっくり寄る時間 [s]（0 で落ち着いた高さに固定）。伸び切りに近い膝は骨が体重を支え、固定の参照だと高さの誤差が残り続けて、
    /// 指令の縦の力が体重から外れる（指令 0.74W で床 1.0W。足ごとの荷重の割合が指令からずれる）。
    /// </summary>
    public float HeightReferenceSeconds { get; init; }

    /// <summary>
    /// 部品を積んだ制御の捕捉点の参照が、落ち着いた捕捉点（1）か、足裏の中心（0）か。立ち姿は重心が足裏の中心より後ろへ 10 cm ほどずれて落ち着き、そこを参照にすると
    /// 後ろへ押せる余裕が減る。支えの対（<see cref="Drive"/> = Pair）の層も同じ欄を使う（`SupportPairStand` は 0 = 足裏の中心を結ぶ線の上。落ち着いた位置は脚の重さの運び方で足裏の中心の後ろ 0.4 → 5.4 cm と動き、
    /// 後ろ押しの限界が 0.12 → 0.25 m/s と変わった。SUPPORT_PAIR_PLAN §S2 の続き 2）。関節トルクの道の層（Drive = JointTorques、Components でない）は使わず、落ち着いた位置のまま。
    /// 線に垂直な向き（足を左右に開いた立ちでは前後）のずれを、この割合だけ残す。
    /// </summary>
    public float SettledOffsetShare { get; init; } = 0.5f; // 測り（胸の速さの押し、ComponentStandProbe）: 1 は後ろ 0.12・前 0.4・横 0.4 m/s まで、0.5 は前後・横とも 0.8 m/s まで（1.2 で横も）、0.25 は前 0.8 で倒れ、0 は横 0.4 で倒れる

    /// <summary>
    /// 足の作用（<see cref="FootActuator"/>）が圧力中心を置いてよい範囲の余裕: 足裏の点の凸包を、足の短い方の半幅のこの倍だけ縮める（縁いっぱいに置くと足が縁を軸に転がる）。
    /// 既定 0.5 は F2 の合格線（つま先が折れない: 圧力中心が母指球を越えない）を守る値。立ち姿の重心が足裏の中心より後ろ寄りなので、余裕が大きいと後ろへ押せる範囲が足りない
    /// （測り: 後ろへの押し 0.25 m/s を、0.5 で倒れ、0.1 以下で立ち直る。体は −Z を向いて生成され、+Z への押しが後ろ）。部品を積んだ制御（<see cref="Components"/>）は 0.1 にすると後ろへの押しが強い（呼ぶ側が設定する。<c>Components</c> を真にしても自動では変わらない。試験は <c>ComponentStandTests.Stack</c>）。
    /// 0.1 は圧力中心が母指球を越えてつま先が折れるのを許す（F2 の試験 A1 は 0.1 でつま先の折れが 15° を超える）。DEBT: 足裏の後ろ寄りに立つ体と F2 の余裕が合わない。
    /// </summary>
    public float FootCopMarginRatio { get; init; } = 0.5f;

    /// <summary>
    /// 前後の傾き（ピッチ、X まわり）の固有振動数 [Hz]。負（既定）なら <see cref="TrunkTiltHz"/> と同じ。0 なら前後は戻さない。
    /// 3 Hz で骨盤は直立する（傾き 0.1°、0 Hz は 14° 傾く）。代わりに後ろへ押されたときに立ち直れる速さが 0.25 → 0.12 m/s へ下がる（骨盤を直す床のモーメントが、
    /// 捕捉点の制御と、足の前後の圧力中心の動く幅を取り合う）。2.5 Hz 未満の中途半端な固さは、立っていても倒れる。
    /// </summary>
    public float TrunkPitchHz { get; init; } = -1f;

    /// <summary>骨盤の傾きを戻す床のモーメントの減衰比（速さは重心まわりの全身の角運動量で取る）。</summary>
    public float TrunkDampingRatio { get; init; } = 1f;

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

    /// <summary>支えの対の体の向きの PD の減衰比。</summary>
    public float AttitudeDampingRatio { get; init; } = 1f;

    /// <summary>
    /// 脚の部位（腿・すね・足）の自分の重さのうち、骨盤が持つ割合（支えの対だけ。0 で無し、1 で全部）。0 のとき脚の重さは足から床へ直に落ち、
    /// 床の力の配り（全身の重さを骨盤へ運ぶ）との差を脚の内蔵サーボが関節で受け止める（サーボと対の喧嘩）。1 にすると各部位へ上向きの力 m g を掛け、同じ作用線で骨盤へ −m g を返す
    /// （体の中の力。運動量・角運動量は変えない）: 脚の重さは骨盤が持つことになり、配りの総量（全身の重さ）と骨盤が受ける力が合って、サーボは形を保つだけでよい。
    /// </summary>
    public float LegSelfWeight { get; init; }

    /// <summary>
    /// 多足（四足以上の脚を持つ体: 六足・八足）を層で立たせる設定（docs/plans/GAIT_SPIKE.md §13）。二足の既定には何も足さない（この関数を呼んだ設定だけが変わる）:
    /// 膝を 30° 曲げて始める（<see cref="StandKneeFlexDegrees"/>: 伸びた脚は膝のてこが 0）、着地の沈みを止める縦のダンピング（<see cref="SettleHeightDamping"/> 1）と
    /// その分を許す縦の力の上限 1.6 倍（<see cref="HeightForceLimit"/>）、すぐ重心の制御へ入る（<see cref="SettleSeconds"/> 0.15 秒: 体重だけを支える間は水平の誤差を戻すものが無く、
    /// 足が 0.7 秒で 17 cm 滑って膝が伸び切る）、骨盤の傾きを戻す床のモーメントを切る（<see cref="TrunkTiltHz"/> 0。3 Hz は 0.5 秒、0.3 Hz は 1.8 秒で倒れた。
    /// 足の尖端の小さな点の力でモーメントを出す分け方が荒く、足が浮いて崩れる: DEBT「多足の骨盤の傾きの保持」）。
    /// 脚の鎖の固さ（<see cref="MultiLegChainHz"/>）と基節のサーボ（<see cref="CoxaServoHz"/>）は、基節を持つ脚にだけ効く既定のまま。
    /// </summary>
    public LocomotionTuning ForMultiLeg() => this with
    {
        StandKneeFlexDegrees = 30f,
        SettleHeightDamping = 1f,
        HeightForceLimit = 1.6f,
        SettleSeconds = 0.15f,
        TrunkTiltHz = 0f,
    };

    /// <summary>
    /// 足の箱（かかと・つま先）の自分の重さのうち、骨盤が持つ割合（対の道の足の駆動 <see cref="FootDriveKind.Pair"/> だけ。<see cref="LegSelfWeight"/> に掛かる）。既定 0 = 足の箱は自分の重さを床へ掛ける（腿とすねだけ骨盤が持つ）。
    /// 足の重さが床へ掛かれば、荷重の抜けた足にも垂直抗力があり摩擦が効く。1 にすると荷重 0 の足は床との摩擦が無く、押された速さのまま横へ滑る（全身の押し 0.45 m/s で 20 cm）。測り: SUPPORT_PAIR_PLAN B2 の続き。
    /// </summary>
    public float FootSelfWeight { get; init; }

    /// <summary>
    /// 仮想の足裏の広げ量 [m]（外から足す近道。0 で無し）: 足裏の凸包をこの量だけ外へ広げた足裏の上なら、床の力が掛かってよい、と扱う。
    /// 指令した力の作用点（<see cref="StandController"/> の effectiveCmp）が実際の足裏の外へ出たとき、外へ出た距離（この量が上限）× 床の縦の力 ÷ 重心の高さの水平の力を、
    /// 足裏の側（作用点から足裏へ向かう向き）へ体の中心に掛ける（足裏が広ければ床が出したはずの、足裏の外の分の復元の力。倒立振り子で、作用点が d ずれた分の水平の力 = 縦の力 × d ÷ 高さ）。
    /// 体重の 5 % ほどの水平の力（広げ量 0.05 m・高さ 1 m）。物理の床の力ではなく外から足す力（<c>Fighter.ApplyBalanceAssist</c>、帳簿の近道に名前が出る）。
    /// </summary>
    public float AssistSoleMargin { get; init; }

    /// <summary>
    /// 歩く指令があるあいだ、仮想の足裏の広げ（<see cref="AssistSoleMargin"/>）の力のうち、指令の向きに逆らう（進むのを止める）成分を、指令の速さ ÷ この値（上限 1）の割合で除く [m/s]。0 で除かない。
    /// 歩くときの作用点は意図して支えの前へ出る（倒れ込みながら足を出す）ので、その分を止める力は歩く意図に逆らう（指令 0.6 で平均 0.07 m/s、補助なしは 0.11 以上）。
    /// 意図した動きでない（押された・崩れた）ときの復元は残る。速さの連続な重みで、場合分けではない。
    /// </summary>
    public float AssistWalkSpeed { get; init; }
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
/// <param name="Velocity">重心の水平の速さの目標（ワールドの X, Z [m/s]）。null なら止まる（0）。<see cref="LocomotionTuning.WalkAcceleration"/> の加速度で目標へ寄せた速さで、捕捉点の参照を動かす（足の運びの入力。B5）。</param>
public readonly record struct LocomotionGoal(float? WeightShift, float? Yaw = null, System.Numerics.Vector2? Velocity = null);

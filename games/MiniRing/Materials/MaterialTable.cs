using Aigis.Foundation.Voxels;

namespace MiniRing.Materials;

/// <summary>
/// 材料の表（物理の憲法 L1。docs/PHYSICS_CONSTITUTION.md §1 L1）: ボクセルの材質ごとの物性（密度・降伏する圧力・たわむ距離・引張・ヤング率・紐の応力・擦り減り）
/// と削れにくさ。2026-11-28 に <c>BoxerAnatomy</c>（ゲームの体の解剖 = どこに何を置くか）から分けた。値は分ける前と同じ（<see cref="Version"/> 1）。
/// <para>
/// この層は体の部位・試合・団体・キャラを知らない（`ArchitectureRulesTests` が見る）。体のどこにどの材料を置くか・色は <c>BoxerAnatomy</c> が持つ。
/// </para>
/// <para>
/// 人の値は <c>Human*</c>（実物の値。出典は値の横）、試合で使う値はそれに相似の倍率（<see cref="Doll"/>）を掛けた物。倍率は見えない倍率で、憲法の P1 を破る近道
/// （docs/DEBT.md「実物大の相似の換算」）。試験片のテスト（`MaterialSpecimenTests`）が、人の値と実物の範囲・倍率の効きを記録する。
/// </para>
/// </summary>
public static class MaterialTable
{
    /// <summary>
    /// 材料の版（L1）。材料の値（この表）か、材料の局所の式（`Aigis.Physics.Voxels` の圧力・曲げ）を変えて試合の結果が変わるなら上げる。
    /// 体の版（L2〜L3）は <c>Fighter.BodyVersion</c>。履歴は docs/VERSIONS.md「MaterialVersion」。
    /// 1: 2026-11-28、体の版 107 のときの表のまま、体の版から分けた。
    /// 2: 2026-11-29（仮）、曲げ（`VoxelBending`）を断面の列の 1 次元の梁にした（断面ごとの和を double で持ち、削れた断面だけを作り直す。式は同じで、丸めの順が変わる）。
    /// 4: 2026-12-08（physics-layers P4）、手の組織の密度を組織の実物へ（素手の拳 0.16 → 0.61 kg。強さ・たわみは木の値のまま）。
    /// 3: 2026-12-04（仮）、材質に表面の摩擦係数（`VoxelMechanics.Friction`）を足した（皮膚・布・靴・グローブ・鋼・樫）。体の摩擦は外側の面のセルの平均で、世界の一律 1.0 をやめた。
    /// </summary>
    public const int Version = 10; // 10: 肩・肘・膝・足首の面の皮膚に、関節包・靭帯の強さを足した（<see cref="HumanJointSkin"/>）。履歴は docs/VERSIONS.md

    // ── 表面の摩擦係数（体の摩擦 = もとの外側の面のセルの平均: VoxelBody。2 つの体の接触は低いほう: PhysicsWorld の組み合わせの規則）。
    // 摩擦をクーロンの法則にした（FighterTuning.TotalFriction、BodyVersion 116）あと、材質の値が無いと全部が世界の既定 1.0 で、グローブが相手のガードに食い込んで拳が頭へ届かなかった。
    // 値は実物の範囲の中から、体の動きの測定（docs/plans/LOWER_BODY_COMPONENTS_PLAN.md §5.14）で選んだ。

    /// <summary>
    /// 皮膚（髪・唇も）: 汗で濡れた皮膚と革・皮膚 0.2〜0.4（乾いた皮膚は 0.4〜0.6）。試合中の選手は汗をかいているので濡れた側の下ぎわを採る。
    /// 測定: グローブと前腕の接触が 0.3 以上だと立って手を下げた相手へのストレートがガードにこすれて止まり頭へ届かず、0.2 以下で届く（`EvasionBasicsTests`・`PredictionTests` が確かめる）。
    /// 0.25 は届く側で、実物の範囲の中。掴む・組む技（柔術・投げ）は皮膚と皮膚の摩擦で組むので、低すぎると効きが落ちる（全テストの組み技の試験で確かめる。接触の握り <c>SetContactGrip</c> はまだ誰も使っていない）。
    /// </summary>
    public const float SkinFriction = 0.25f;

    /// <summary>布（トランクス・帯）: 綿と皮膚 0.4〜0.6 の中央。</summary>
    public const float ClothFriction = 0.5f;

    /// <summary>靴（甲の革と底のゴムの平均。床との接触は底が支配する）: ゴム底とキャンバス・木の床 0.6〜0.9 の中ほど。</summary>
    public const float ShoeFriction = 0.7f;

    /// <summary>グローブの革: 乾いた革どうし 0.3〜0.5 の中央（皮膚との接触も、低いほうの 0.4）。</summary>
    public const float GloveFriction = 0.4f;

    /// <summary>武器の鋼・樫: 乾いた皮膚・革に 0.3〜0.6 の中ほど。</summary>
    public const float WeaponFriction = 0.45f;

    /// <summary>竹の外皮（つるつるした珪酸を含む表皮）: 樫より滑る。竹と鋼・皮膚で 0.3〜0.4。</summary>
    public const float BambooFriction = 0.35f;

    // ── 押されたときのふるまい（VoxelContact）: 密度 [kg/m³]・降伏する圧力 [Pa]・たわむ距離 [m]・（武器だけ）折れる曲げ応力とヤング率 [Pa]。
    // 体の値は、人形の単位（〜2026-11）で剣（0.085kg）の刃が 6 m/s では骨で止まり 16 m/s で骨まで断つように合わせた。今（PhysicsVersion 93、
    // セルは奥行きを斬り抜けた分だけ断つ）は日本刀（0.61kg）の物打ちで前腕の骨 12 m/s・首と腿 22〜26 m/s（docs/BLADE_CUT_STUDY.md）。
    // ボクセルの刃先は本物よりずっと鈍い（3.5mm）ので、肉の値は本物の切れにくさより低い。
    //
    // 人形の相似則: 人形の体は人のおよそ 0.32 倍（腕の長さの比、<see cref="Similitude"/>）。同じ重力の下で釣り合う動きは時間が √0.32 倍、
    // 速さが √0.32 倍になり、ぶつかる物の運動エネルギーは大きさの 4 乗で小さくなる（剣は人の剣のおよそ 1/100）。一方で材質の強さ（圧力）を
    // 人の値のままにすると、壊すのに要る仕事は大きさの 3 乗でしか小さくならず、人形の剣は人の剣より何倍も斬れない（頭蓋で 1 層止まる）。
    // 力学的に似た（相似の）壊れ方にするには、応力の次元を持つ値を大きさに比例して小さくする（応力 ∝ ρv² ∝ 大きさ）。強さ・引張・
    // ヤング率に <see cref="Similitude"/> を掛ける（鉄と木も同じ割合なので、材質の強さの比 = 壊れ方の非対称は変わらない）。
    // 皮膚の擦り減り（Wear）: 破れない打撃でも、1 発ごとに丈夫さの一部が減る（皮膚の強さいっぱいの押しで 1 発 12%、半分の押しで 3%）。
    // 同じ所を打たれ続けると赤くなっていき（血がにじむ）、やがて裂ける（顔のカット）。グローブの試合で測って決めた（docs/VOXEL_WEAPONS.md）。

    /// <summary>
    /// 武器の鋼・樫が曲げて折れる強さ（<see cref="VoxelMechanics.Tensile"/>）に掛ける、人の値への倍率（2026-12-21、MaterialVersion 6）。1 = 人の値のまま（相似の倍率
    /// <see cref="StressSimilitude"/> を掛けない）。強さ・ヤング率・たわみは今までどおり相似の値（切れ方・削れ方・たわみは変えない）。
    /// 理由（打ち込みの台帳で分かった）: 刃どうしが 14.5 m/s で打ち合う 1 撃（接触の力 7.4 kN → 梁が弾性で受けられる 3.3 kN）で、ロングソードが一撃で折れていた。
    /// 折れ口は 2 か所: 切っ先に近い刃（鋼の引張 0.6 GPa に対して応力の比 1.43）と、鍔の下の握りの木（0.042 GPa に対して 1.10。鉄の茎が通っていても、
    /// 外側の木の繊維が先に限界を越えると断面ごと折れる）。人の値（鋼 1.5 GPa・樫 105 MPa）なら比は 0.58・0.44 で、受け流しや弾き合いで折れない。
    /// 引張は梁の折れ（<see cref="Aigis.Physics.Voxels.VoxelBending"/>）にしか効かない（切る・潰すは <see cref="VoxelMechanics.Strength"/>）。骨の引張は変えない
    /// （腕・脚の折れは CT の骨で合わせてある）。段 3 で相似の倍率全体を 1 にする日までの、武器の折れだけの先取り（docs/DEBT.md「武器の折れの強さ」）。
    /// </summary>
    public const float WeaponTensileScale = 1f;

    /// <summary>相似の値（<paramref name="doll"/>）の引張だけ、人の値の <see cref="WeaponTensileScale"/> 倍にする（<see cref="WeaponTensileScale"/> の注）。</summary>
    private static VoxelMechanics WeaponSnap(VoxelMechanics doll, VoxelMechanics human) => doll with { Tensile = human.Tensile * WeaponTensileScale };

    /// <summary>
    /// 肋骨の曲げの固さの、同じ厚みの詰まった骨の板に対する割合（胴のセルの骨は 1 辺 14 mm の詰まった帯だが、実物は 12 × 7 mm の楕円で皮質骨の厚みが 0.7 mm の筒）。
    /// 断面二次モーメント π/4 × (6 × 3.5³ − 5.3 × 2.8³) = 110 mm⁴ × 17 GPa = 1.9 N·m² を肋骨の間隔 25 mm で割ると、板の固さ 75 N·m。
    /// 14 mm の帯が半分を覆う板は 17 GPa × 14³ mm³ ÷ 12 ÷ 2 = 1,940 N·m なので 0.039（手足の骨で使っていた実効値 0.031 と同じ理由・同じ桁）。
    /// </summary>
    public const float RibBending = 0.039f;

    /// <summary>皮膚の強さいっぱいで押す 1 発が擦り減らす、丈夫さの割合（<see cref="VoxelMechanics.Wear"/>）。</summary>
    public const float SkinWear = 0.12f;

    /// <summary>
    /// 皮膚の上からの圧力が筋肉・臓器の強さに達したとき、1 発で失う丈夫さの割合（<c>BoxerBody.Press</c>。圧力の割合 r なら r² 倍、皮膚の <see cref="SkinWear"/> と同じ式）。
    /// 筋肉（心臓の筋肉も）は皮膚と同じ「コラーゲンの袋で束ねた繊維」で、潰れかけても繊維がつながっているので皮膚と同じ値。肝臓・腸・肺は束ねる繊維の少ない柔らかい塊で、
    /// 強さに達した所はそのまま裂ける = 1。<see cref="VoxelMechanics.Wear"/> に書かないのは、そちらは触れた面のセル（露出した筋肉）も擦り減らすため。
    /// </summary>
    public const float DeepMuscleWear = SkinWear, DeepOrganWear = 1f;

    // ── 曲げを支える肉（2026-11-20、PhysicsVersion 61）: 腕・脚・首の梁（VoxelBending.FindBreak）では、骨のセルだけが曲げの応力を持つが、伸ばされる側の
    // 筋肉・皮膚は紐として先に曲げを受け持つ（紐の応力 × 面積 × 断面の中心からの距離まで。受けきれない分だけ骨へ行く）。首の柱は椎骨と椎間板・靭帯の
    // 連なりで、骨が歪むより先に周りの肉が張って支える。筋肉の分は体の張り（VoxelBody.TieActivation = Fighter.Tone × 神経の働き）に比例する:
    // 力の入った首は強く、気を失った首は受動の分だけ。肉が削れれば紐のセルが減り、その分だけ支えも減る（見える欠損 = 弱さ、CLAUDE.md §1.7）。

    /// <summary>
    /// 筋肉が全力で縮んだときの引張の応力 [Pa]（人の値。<see cref="Doll"/> で相似則を掛ける）: 骨格筋の最大等尺張力（比張力）は生理学的断面積あたり
    /// 0.3〜0.4 MPa（例: Fukunaga ら、Powell ら）。その真ん中の 0.35 MPa。紐として数えるのは梁の断面にある筋肉のセルの面積（線維の向きは梁の向きと見る）。
    /// </summary>
    public const float MuscleActiveTie = 0.35e6f;

    /// <summary>
    /// 張りに依らない受動の引張の応力 [Pa]（人の値）: 筋膜・腱鞘・靭帯・皮膚が、骨が折れる手前のひずみ（数 %）で受け持つ分。軟組織の応力 – ひずみの曲線の
    /// つま先の領域（コラーゲンが伸びきる前）で、筋の受動張力（平行弾性要素、至適長で最大等尺張力の 1 割前後）と同じ程度の 0.035 MPa
    /// （= <see cref="MuscleActiveTie"/> の 1 割）。靭帯のセルは無いので、筋肉・皮膚のセルに薄く持たせる。小さいので、気を失った首はほぼ骨だけで支える。
    /// </summary>
    public const float SoftTissuePassiveTie = 0.035e6f;

    /// <summary>
    /// 皮膚のセルが引っぱられてちぎれる応力 [Pa]（人の値、セルの断面あたり。<see cref="VoxelMechanics.Rupture"/>、2026-12-22）: 切り出した人の背中の皮膚は
    /// 21.6 ± 8.4 MPa で切れ、試験片の厚みは 2.56 mm（Ní Annaidh ら 2012、56 片）。体のボクセルの皮膚は 1 セル（約 14 mm）の厚みで、その中で引きを受けるのは
    /// 実物の皮膚の厚みの分だけ（残りは皮下の脂肪）なので、厚みの比を掛ける: 21.6 MPa × 2.56 / 14 = 3.95 MPa。削れる圧力（<see cref="VoxelMechanics.Strength"/>
    /// 1.2 MPa）は刃の鈍さに合わせて下げた値で、引きには使えない。筋肉は受動の破断が 0.1〜1 MPa（Yamada 1970）で Strength 0.3 MPa がその中にあるので持たない。
    /// </summary>
    public const float SkinRupture = 21.6e6f * 2.56f / 14f;

    /// <summary>人形の体の大きさの、人に対する比（腕の長さの比 0.17 m / 0.53 m）。2026-11-20 まで（人形の物理）材質の強さの相似則に使った値。</summary>
    public const float Similitude = 0.32f;

    /// <summary>
    /// 段 2（相似の換算、REAL_SCALE_PLAN §2.3）の応力の倍率: 人形のときの <see cref="Similitude"/> に、人形 → 実物大の応力の相似の倍率
    /// M/(L T²) = 10 / 2.817² = 1.260 を掛けた 0.4033（人の値の 4 割）。今の壊れ方を保つための近道で、段 3 で 1 にする（docs/DEBT.md）。
    /// </summary>
    public const float StressSimilitude = Similitude * 1.2602f;

    /// <summary>段 2 のたわむ距離の倍率: 表の値（皮膚 5 mm など）は人形の体のセル（5 mm）で合わせた長さなので、実物大では × L = 2.817。段 3 で人の値（× 1）へ。</summary>
    public const float GiveSimilitude = 2.8169f;

    /// <summary>
    /// 人の材質の値を、段 2 の相似則で今の人形と同じ壊れ方にする（強さ・引張・ヤング率・紐の応力 × <see cref="StressSimilitude"/>、
    /// たわむ距離 × <see cref="GiveSimilitude"/>）。密度は実物のまま（2026-11-27 まで × 0.4474 の相似の倍率を掛けていたが、体重をボクセルで実測するので外した:
    /// docs/plans/BASE_BODY_PLAN.md §3）。
    /// </summary>
    public static VoxelMechanics Doll(VoxelMechanics human) => human with
    {
        Give = human.Give * GiveSimilitude,
        Strength = human.Strength * StressSimilitude,
        Tensile = human.Tensile * StressSimilitude,
        Stiffness = human.Stiffness * StressSimilitude,
        PassiveTie = human.PassiveTie * StressSimilitude,
        ActiveTie = human.ActiveTie * StressSimilitude,
        Rupture = human.Rupture * StressSimilitude,
        Crush = human.Crush * StressSimilitude,
        Cut = human.Cut * StressSimilitude,
    };

    /// <summary>
    /// 組織の状態の係数（<see cref="MaterialFactors"/>、2026-12-09）を掛けた試合の値: 人の値 × 係数に相似の倍率（<see cref="Doll"/>）を掛ける。
    /// 係数が全部 1 なら呼ばない（今の値と丸めまで同じに保つ: 呼ぶ側の <c>BoxerAnatomy.Conditioned</c>）。相似の倍率を外す日（docs/DEBT.md「実物大の相似の換算」）にも、そのまま効く。
    /// </summary>
    public static VoxelMechanics Conditioned(VoxelMechanics human, MaterialFactors factors)
    {
        ArgumentNullException.ThrowIfNull(factors);
        return Doll(factors.Apply(human));
    }

    // ── 人の値（相似の倍率を掛ける前）。試験片のテストが実物の範囲と比べる。静的な初期化は書いた順なので、試合の値より先に置く。

    /// <summary>皮膚（人の値）。</summary>
    public static VoxelMechanics HumanSkin { get; } = new(1100f, 1.2e6f, 0.005f, Wear: SkinWear, PassiveTie: SoftTissuePassiveTie, Friction: SkinFriction, Rupture: SkinRupture);

    /// <summary>
    /// 関節包・靭帯が 1 セルの断面あたりに足す、引っぱられてちぎれる応力 [Pa]（人の値、2026-12-31）: 人の肩の関節包は全周で 585〜713 N で切れる。
    /// 真ん中の 650 N を、肩の面で上腕の側に並ぶ 12 セル × 1 セルの断面（14.2 × 15 mm = 213 mm²）で割って 0.25 MPa。
    /// 筋・腱が引きを持つ分は入れていない（小さい側の見積もり）。
    /// </summary>
    public const float CapsuleRupture = 650f / (12f * 213e-6f);

    /// <summary>
    /// 関節包・靭帯の膜が、鈍い物に押されて破れる応力 [Pa]（人の値、2026-12-31）: 繊維の膜は、押し広げられて繊維が引っぱりの限界に達したときに破れる。
    /// 引張の破断は、肩の関節包・下関節上腕靭帯が 5.5〜8 MPa、膝の関節包が 13.4 ± 7.7 MPa、靭帯が 38.7 ± 16.3 MPa。その間の 15 MPa。
    /// 樫（8 MPa）より強く骨（25 MPa）より弱いので、木刀は関節の上の皮膚を裂けても、関節をつなぐ膜は取り除けない。
    /// </summary>
    public const float CapsuleStrength = 15e6f;

    /// <summary>
    /// 関節の皮膚（人の値、2026-12-31）: 皮膚に、その下の関節包・靭帯（厚み 1〜3 mm）を足した 1 セル。鈍い圧力では膜（<see cref="CapsuleStrength"/>）が破れるまで
    /// セルは無くならない。刃には皮膚と同じ（<see cref="VoxelMechanics.Cut"/>: 膜の引張 5.5〜13 MPa は皮膚の 21.6 MPa より弱く、切れにくくはない）。
    /// 小さく速い弾（<see cref="VoxelMechanics.Crush"/>）にも皮膚と同じ。引きには皮膚と膜の和で耐える。
    /// </summary>
    public static VoxelMechanics HumanJointSkin { get; } = HumanSkin with
    {
        Strength = CapsuleStrength,
        Cut = HumanSkin.Strength,
        Crush = HumanSkin.Strength,
        Rupture = SkinRupture + CapsuleRupture,
    };

    /// <summary>
    /// 髪が刃に切られる強さの、皮膚に対する割合 = 髪の層の中で毛そのものが占める体積（2026-12-24、MaterialVersion 9）。頭皮の毛はおよそ 150 本/cm²・太さ 0.07 mm で、
    /// 長さ 5〜6 cm の毛が厚さ 7 mm の層に寝ていると 150 × π(0.0035 cm)² × 5.5 ÷ 0.7 ≈ 5%。残りは空気で、刃は毛を分けて通る。鈍い物（拳・棒）には、毛は
    /// 押し固まって下の頭皮へ力を渡すので、<see cref="VoxelMechanics.Strength"/> は皮膚の値のまま（拳で髪が削れ落ちない）。それまでは刃にも皮膚と同じ強さで、
    /// 頭への直撃が髪を切るだけで力を使い切り、頭蓋骨に届かなかった（docs/BLADE_CUT_STUDY.md §12）。
    /// </summary>
    public const float HairPacking = 0.05f;

    /// <summary>髪（人の値）: 皮膚の値で、刃にだけ <see cref="HairPacking"/> の分の強さ。</summary>
    public static VoxelMechanics HumanHair { get; } = HumanSkin with { Cut = HumanSkin.Strength * HairPacking };

    /// <summary>骨格筋（人の値）。</summary>
    public static VoxelMechanics HumanMuscle { get; } = new(1060f, 0.3e6f, 0.005f, PassiveTie: SoftTissuePassiveTie, ActiveTie: MuscleActiveTie);

    // 骨は腕・脚の梁として曲げを受ける（肉は質量だけ。VoxelBody.BeamAxis）: 打撃の曲げが骨の強さを超えた所で折れる（VoxelBending。武器が折れる
    // のと同じモデル）。値は皮質骨（曲げて折れる強さ 150 MPa・ヤング率 17 GPa）そのもの（相似則だけ掛ける）。骨の形は人の CT から作った本物の太さ
    // （PhysicsVersion 63、docs/plans/CT_BODY_PLAN.md）。それより前の骨は本物より太い棒（前腕で 1 cm 角対 4 mm 2 本）で、断面係数・断面二次モーメントの
    // 比（0.076・0.031）を掛けた実効値にしていた。測った（CtBoneProbe.BreakingForce_OldAndCt）真ん中を折る力: 前腕 89 → 145 N・上腕 138 → 349 N・
    // すね 248 → 248 N・腿 424 → 138 N（腿は CT の大腿骨の真ん中の断面が 2〜3 セルしかなく、本物より弱め: docs/DEBT.md「左右の部位の格子と CT の体」）。

    /// <summary>皮質骨（人の値）。</summary>
    public static VoxelMechanics HumanBone { get; } = new(1900f, 25e6f, 0.0005f, Tensile: 150e6f, Stiffness: 17e9f, Ablation: BoneAblation);

    /// <summary>脊髄（人の値）: 柔らかく弱い神経組織（脳より少し弱い）。</summary>
    public static VoxelMechanics HumanCord { get; } = new(1040f, 0.05e6f, 0.005f);

    /// <summary>臓器（心臓・肺・肝臓・腸。人の値）。</summary>
    public static VoxelMechanics HumanOrgan { get; } = new(1050f, 0.2e6f, 0.005f);

    /// <summary>脳・目（人の値）。</summary>
    public static VoxelMechanics HumanBrain { get; } = new(1040f, 0.12e6f, 0.005f);

    /// <summary>布（トランクス・帯。人の値の扱い）。</summary>
    public static VoxelMechanics HumanCloth { get; } = new(1100f, 1.2e6f, 0.005f, Friction: ClothFriction, Ablation: CharAblation);

    /// <summary>革（靴。人の値の扱い）。</summary>
    public static VoxelMechanics HumanLeather { get; } = new(1100f, 2.0e6f, 0.004f, Friction: ShoeFriction, Ablation: CharAblation);

    /// <summary>グローブの革（密度は近道: <see cref="GloveLeather"/>）。</summary>
    public static VoxelMechanics HumanGloveLeather { get; } = new(492f, 2.0e6f, 0.004f, Friction: GloveFriction, Ablation: CharAblation);

    /// <summary>グローブの詰め物（発泡材。密度は近道: <see cref="Padding"/>）。</summary>
    public static VoxelMechanics HumanPadding { get; } = new(53.7f, 0.15e6f, 0.008f, Ablation: CharAblation);

    /// <summary>焼き入れした鋼（人の値）: 降伏 600MPa、引張 1.5GPa、ヤング率 200GPa、密度 7800 kg/m³。</summary>
    public static VoxelMechanics HumanIron { get; } = new(7800f, 600e6f, 0.0002f, Tensile: 1.5e9f, Stiffness: 200e9f, Friction: WeaponFriction, Ablation: IronAblation);

    /// <summary>ガラス（人の値。出典は <see cref="Glass"/>）。</summary>
    public static VoxelMechanics HumanGlass { get; } = new(2500f, 50e6f, 0.0001f, Tensile: 50e6f, Stiffness: 70e9f, Friction: WeaponFriction, Ablation: GlassAblation);

    /// <summary>陶器（人の値。出典は <see cref="Ceramic"/>）。</summary>
    public static VoxelMechanics HumanCeramic { get; } = new(2400f, 45e6f, 0.0001f, Tensile: 45e6f, Stiffness: 80e9f, Friction: WeaponFriction, Ablation: CeramicAblation);

    /// <summary>コンクリート（人の値。出典は <see cref="Concrete"/>）。</summary>
    public static VoxelMechanics HumanConcrete { get; } = new(2400f, 3e6f, 0.0001f, Tensile: 3e6f, Stiffness: 30e9f, Friction: 0.6f, Crush: 120e6f);

    /// <summary>れんが（人の値。出典は <see cref="Brick"/>）。</summary>
    public static VoxelMechanics HumanBrick { get; } = new(1900f, 2.5e6f, 0.0001f, Tensile: 2.5e6f, Stiffness: 15e9f, Friction: 0.6f, Crush: 60e6f);

    /// <summary>目地のモルタル（人の値。出典は <see cref="Mortar"/>）。</summary>
    public static VoxelMechanics HumanMortar { get; } = new(1900f, 0.6e6f, 0.0002f, Tensile: 0.6e6f, Stiffness: 8e9f, Friction: 0.6f, Crush: 30e6f);

    /// <summary>樫（人の値。出典は <see cref="Wood"/>）。</summary>
    public static VoxelMechanics HumanWood { get; } = new(700f, 8e6f, 0.001f, Tensile: 105e6f, Stiffness: 12.3e9f, Friction: WeaponFriction, Ablation: CharAblation, Crush: 60e6f);

    /// <summary>
    /// 竹（孟宗竹の稈の壁、人の値。2026-12-19、試し斬りの的 docs/TAMESHIGIRI.md）。値は文献の幅の中ほど（Ghavami; Janssen『Bamboo in Building Structures』; 各国の竹材試験）:
    /// 密度 600〜800 kg/m³（気乾）→ 700、繊維の向きのヤング率 10〜20 GPa → 11、曲げ強さ 80〜150 MPa → 120（<see cref="VoxelMechanics.Tensile"/>。梁の曲げの強さ）。
    /// 繊維に直角（斬る向き）の強さは繊維の向きの 1/10 以下: 稈の壁を径の向きへ潰す・割る強さは 8〜15 MPa → 10（<see cref="VoxelMechanics.Strength"/>。接触が使う強さ）。
    /// 異方性は「繊維の向きの強さ = Tensile・Stiffness（曲げ）」と「直角の強さ = Strength（接触）」の 2 本で持つ（樫と同じ持ち方）。繊維に沿って縦に割れる性質は持たない（docs/DEBT.md「竹の的」）。
    /// </summary>
    public static VoxelMechanics HumanBamboo { get; } = new(700f, 10e6f, 0.001f, Tensile: 120e6f, Stiffness: 11e9f, Friction: BambooFriction, Crush: 60e6f);

    /// <summary>
    /// ガラス繊維で強めたナイロン（銃の握り・枠・先台、2026-12-23。人の値）: 密度 1350 kg/m³、圧縮の強さ 120 MPa・曲げの強さ 200 MPa・ヤング率 8 GPa
    /// （PA66-GF30 の乾いた値の幅 1300〜1400 kg/m³・150〜250 MPa・7〜10 GPa の中ほど）。
    /// </summary>
    public static VoxelMechanics HumanPolymer { get; } = new(1350f, 120e6f, 0.0005f, Tensile: 200e6f, Stiffness: 8e9f, Friction: WeaponFriction, Ablation: CharAblation);

    /// <summary>七三黄銅（薬莢、2026-12-23。人の値）: 密度 8500 kg/m³、降伏 200 MPa・引張 400 MPa・ヤング率 105 GPa。</summary>
    public static VoxelMechanics HumanBrass { get; } = new(8500f, 200e6f, 0.0003f, Tensile: 400e6f, Stiffness: 105e9f, Friction: WeaponFriction, Ablation: IronAblation);

    /// <summary>
    /// 剣道の胴台（人の値の扱い、2026-12-23）: 竹を並べて革と漆で覆った板。竹刀と同じ竹なので、強さは竹（<see cref="HumanBamboo"/>）と同じ。
    /// 密度は皮膚と同じ 1100 kg/m³（外側の 1 層を替えるだけで、体の重さを変えない近道: docs/DEBT.md「剣道の防具」）。
    /// </summary>
    public static VoxelMechanics HumanArmorShell { get; } = new(1100f, 10e6f, 0.002f, Friction: ClothFriction);

    /// <summary>小手・垂れの布団（刺した木綿を革で包んだ物）: 革と同じ強さで、詰め物と同じだけたわむ。密度は皮膚と同じ（<see cref="HumanArmorShell"/> と同じ近道）。</summary>
    public static VoxelMechanics HumanArmorPad { get; } = new(1100f, 2.0e6f, 0.008f, Friction: ClothFriction);

    /// <summary>
    /// 面（布団と面金を 1 つの材質で）: 強さは竹と同じ、たわみは布団。密度 3200 kg/m³ は、面の重さ（実物 2〜2.5 kg）を頭の外側 7 mm の 1 層（約 1.1 L）に持たせた実効の値
    /// （面の厚みを足していない近道: docs/DEBT.md「剣道の防具」）。頭が重く回りにくくなるぶん、面を打たれても意識が飛びにくい。
    /// </summary>
    public static VoxelMechanics HumanMen { get; } = new(3200f, 10e6f, 0.008f, Friction: ClothFriction);

    /// <summary>手の組織（2026-11-25 までの木の値。近道: <see cref="Hand"/>）。</summary>
    public static VoxelMechanics HumanHand { get; } = new(313f, 8e6f, 0.001f, Tensile: 60e6f, Stiffness: 10e9f);

    // ── 試合で使う値（人の値 × 相似の倍率）。

    /// <summary>皮膚（唇も同じ値）。</summary>
    public static VoxelMechanics Skin { get; } = Doll(HumanSkin);

    /// <summary>関節の皮膚（皮膚 ＋ 関節包・靭帯。<see cref="HumanJointSkin"/>）。</summary>
    public static VoxelMechanics JointSkin { get; } = Doll(HumanJointSkin);

    /// <summary>髪（刃にだけ弱い。<see cref="HumanHair"/>）。</summary>
    public static VoxelMechanics Hair { get; } = Doll(HumanHair);

    /// <summary>骨格筋（動脈の壁も同じ値）。</summary>
    public static VoxelMechanics Muscle { get; } = Doll(HumanMuscle);

    /// <summary>皮質骨。</summary>
    public static VoxelMechanics Bone { get; } = Doll(HumanBone);

    /// <summary>脊髄。</summary>
    public static VoxelMechanics Cord { get; } = Doll(HumanCord);

    /// <summary>臓器。</summary>
    public static VoxelMechanics Organ { get; } = Doll(HumanOrgan);

    /// <summary>脳・目。</summary>
    public static VoxelMechanics Brain { get; } = Doll(HumanBrain);

    /// <summary>布。</summary>
    public static VoxelMechanics Cloth { get; } = Doll(HumanCloth);

    /// <summary>革。</summary>
    public static VoxelMechanics Leather { get; } = Doll(HumanLeather);

    /// <summary>
    /// グローブの革（表と親指・縁取り）: 強さは革のまま、密度 492 kg/m³ は近道（2026-11-27 まで全材料に掛けていた相似の 0.4474 × 1100 と同じ値を明示）。
    /// グローブの格子は革の殻が実物（1〜2 mm）より厚い（セル 1 つぶん）ので、革の密度のままだと 1.1 kg（実物の 16 oz は 0.45 kg）になる（GloveShapeTests）。
    /// 殻の厚みを実物へ直すまで、質量を前のまま保つ（docs/DEBT.md「キャラクター」(1)）。
    /// </summary>
    public static VoxelMechanics GloveLeather { get; } = Doll(HumanGloveLeather);

    /// <summary>グローブの詰め物（発泡材）: 軽く（120 kg/m³）、弱い圧力で潰れ（0.15 MPa）、大きくたわむ（8 mm）。拳の衝撃を広げて和らげる。</summary>
    /// <remarks>密度 54 kg/m³ は 2026-11-27 まで掛けていた相似の 0.4474 × 120 を明示した値（グローブの質量を前のまま保つ近道: <see cref="GloveLeather"/>）。</remarks>
    public static VoxelMechanics Padding { get; } = Doll(HumanPadding);

    /// <summary>
    /// 剣の鋼: 焼き入れした鋼（人で降伏 600MPa、引張 1.5GPa、ヤング率 200GPa。強さ・たわみは人形の相似則で縮める）。密度だけは実物の 7800 kg/m³
    /// （<see cref="WeaponDensity"/>）。
    /// </summary>
    public static VoxelMechanics Iron { get; } = WeaponDensity(WeaponSnap(Doll(HumanIron), HumanIron), 7800f);

    /// <summary>
    /// 武器の材料（鋼・樫）の密度を実物に戻す（2026-11-25、段 3 の一部。docs/plans/FORM_DECAY_STUDY.md）。段 2 の相似の密度の倍率（0.4474、2026-11-27 に体の材料からも外した）を
    /// 掛けたままだと、形は実物大なのに刀 0.61 kg・ロングソード 0.60 kg・六尺棒 0.52 kg と実物の 4〜5 割の重さで、軽い刃が手首の先で暴れた。
    /// 戻すと形を変えずに刀 1.36 kg（実物は拵え込みで 1.0〜1.4 kg）・ロングソード 1.33 kg（1.3〜1.6 kg）・片手剣 1.95 kg（1.0〜1.5 kg: 刃が厚く、重い側に外れる）・
    /// 六尺棒 1.17 kg（1.2〜1.5 kg）・杖 0.54 kg（0.5〜0.7 kg）・盾 4.8 kg（3〜6 kg）になる。<see cref="Doll"/> が密度を変えなくなった（2026-11-27）ので、今は確かめの意味だけ。
    /// </summary>
    private static VoxelMechanics WeaponDensity(VoxelMechanics doll, float realDensity) => doll with { Density = realDensity };

    /// <summary>
    /// 樫（ホワイトオーク、含水率 12 %）: 曲げて折れる強さ（曲げ強さ）105 MPa、ヤング率 12.3 GPa、木目に直角に潰れる強さ 7.4 MPa、比重 0.68
    /// （USDA Forest Products Laboratory『Wood Handbook』FPL-GTR-190 表 5-3a。北米のアカガシワ 99 MPa・12.5 GPa・7.0 MPa・0.63、ホワイトアッシュ 106 MPa・12.0 GPa も同じ程度）。
    /// 潰れる強さ 8 MPa・密度 700 kg/m³ は表の広葉樹（樫・トネリコ: 7.0〜8.0 MPa、706〜762 kg/m³）の幅の中なので前の値のまま（武器の質量・削れ方を変えない）。
    /// 2026-11-25 まで曲げ強さ 60 MPa・ヤング率 10 GPa（針葉樹ほどの値）で、実物の樫の 6 割弱の強さしかなく折れすぎた（docs/VOXEL_WEAPONS.md「木の強さ」）。
    /// 骨（皮質骨 150 MPa・17 GPa）と同じ相似則（<see cref="Doll"/>）で縮める: 木と骨の強さの比は実物どおり。密度だけは実物（<see cref="WeaponDensity"/>）。
    /// </summary>
    public static VoxelMechanics Wood { get; } = WeaponDensity(WeaponSnap(Doll(HumanWood), HumanWood), 700f);

    /// <summary>銃の樹脂（<see cref="HumanPolymer"/>）: 樫・鋼と同じく、強さは相似の値、曲げて折れる強さは人の値。</summary>
    public static VoxelMechanics Polymer { get; } = WeaponDensity(WeaponSnap(Doll(HumanPolymer), HumanPolymer), 1350f);

    /// <summary>真鍮（<see cref="HumanBrass"/>）。</summary>
    public static VoxelMechanics Brass { get; } = WeaponDensity(WeaponSnap(Doll(HumanBrass), HumanBrass), 8500f);

    /// <summary>
    /// 竹（試し斬りの的）: 人の値（<see cref="HumanBamboo"/>）に樫・骨と同じ相似則（<see cref="Doll"/>）を掛け、密度は実物（<see cref="WeaponDensity"/>）。
    /// 樫と同じく、強さ・たわみを縮める倍率は見えない倍率の近道（docs/DEBT.md「実物大の相似の換算」）。刀に対する斬れ方は docs/TAMESHIGIRI.md の測定。
    /// </summary>
    public static VoxelMechanics Bamboo { get; } = WeaponDensity(Doll(HumanBamboo), 700f);

    /// <summary>剣道の胴台（<see cref="HumanArmorShell"/> × 相似）。</summary>
    public static VoxelMechanics ArmorShell { get; } = Doll(HumanArmorShell);

    /// <summary>剣道の小手・垂れ（<see cref="HumanArmorPad"/> × 相似）。</summary>
    public static VoxelMechanics ArmorPad { get; } = Doll(HumanArmorPad);

    /// <summary>剣道の面（<see cref="HumanMen"/> × 相似）。</summary>
    public static VoxelMechanics Men { get; } = Doll(HumanMen);

    /// <summary>
    /// ソーダ石灰ガラス（瓶。2026-12-12、掴みの段 G）: 密度 2500 kg/m³、ヤング率 70 GPa。圧縮には強いが、表の小さな傷から引張で割れるので、実際に割れる応力は
    /// 30〜70 MPa（瓶の設計値の幅）。潰れる強さも引張と同じ 50 MPa にし、たわまない（0.1 mm）。割れた後の破片の鋭さは形（削れて残った格子）から出る。
    /// 強さ・たわみは樫・鋼と同じ相似則（<see cref="Doll"/>）で縮め、密度は実物。値は文献の幅の中ほどで、まだ測った瓶と比べていない（docs/DEBT.md「拾える物」）。
    /// </summary>
    public static VoxelMechanics Glass { get; } = WeaponDensity(Doll(HumanGlass), 2500f);

    /// <summary>
    /// 釉薬をかけた陶器（店の皿・コップ。2026-12-19、段 S4 のレストラン）: 密度 2400 kg/m³（磁器 2300〜2500、炻器 2300〜2400）、ヤング率 80 GPa（磁器 70〜100 GPa）。
    /// 圧縮には強い（数百 MPa）が、ガラスと同じく表の小さな傷から引張で割れる: 食器の磁器・炻器の曲げ強さは 40〜70 MPa なので、潰れる強さも引張と同じ 45 MPa にし、
    /// たわまない（0.1 mm）。割れた後の破片の形は、削れて残った格子から出る（ガラスと同じ扱い）。
    /// 強さ・たわみはガラス・樫と同じ相似則（<see cref="Doll"/>）で縮め、密度は実物。値は文献の幅の中ほどで、まだ測った皿と比べていない（docs/DEBT.md「拾える物」）。
    /// </summary>
    public static VoxelMechanics Ceramic { get; } = WeaponDensity(Doll(HumanCeramic), 2400f);

    /// <summary>
    /// 鉄筋の無いコンクリート（解体現場の壁、2026-12-19、段 S1c）: 密度 2400 kg/m³、ヤング率 30 GPa、圧縮の強さ 20〜40 MPa・引張の強さ 2〜4 MPa（普通コンクリート）。
    /// 打撃で壊れるのは引張の割れ（裏面の剥がれ・ひび）が先なので、ガラス・陶器と同じ考えで潰れる強さも引張の 3 MPa にし、たわまない（0.1 mm）。摩擦 0.6（コンクリートと靴・皮膚 0.5〜0.7）。
    /// 強さは体・武器と同じ相似則（<see cref="Doll"/>）で縮め、密度は実物。値は文献の幅の中ほどで、まだ測った壁と比べていない（docs/DEBT.md「解体現場」）。
    /// 皮膚（1.2 MPa）より強く骨（25 MPa）より弱い: 素手で打てば皮膚が先に潰れ、拳頭の骨が残れば角を欠く。
    /// </summary>
    public static VoxelMechanics Concrete { get; } = WeaponDensity(Doll(HumanConcrete), 2400f);

    /// <summary>
    /// 焼いたれんが（解体現場の壁、段 S1c）: 密度 1900 kg/m³（普通れんが 1800〜2000）、ヤング率 15 GPa、圧縮の強さ 10〜30 MPa・曲げ（引張）の強さ 2〜3 MPa。
    /// コンクリートと同じく引張の 2.5 MPa で潰れる。目地（<see cref="Mortar"/>）より強いので、壁は目地から割れる（形と材質から出る。分岐は無い）。
    /// </summary>
    public static VoxelMechanics Brick { get; } = WeaponDensity(Doll(HumanBrick), 1900f);

    /// <summary>
    /// 目地のセメントモルタル（れんが壁、段 S1c）: 密度 1900 kg/m³、ヤング率 8 GPa、れんがとの付着（引張）の強さ 0.3〜1 MPa。潰れる強さも付着の 0.6 MPa にする:
    /// れんが壁が打撃で壊れるのは、れんがでなく目地の剥がれから。
    /// </summary>
    public static VoxelMechanics Mortar { get; } = WeaponDensity(Doll(HumanMortar), 1900f);

    /// <summary>
    /// 手の組織（<c>HandSkin</c>・<c>HandMuscle</c>・<c>HandBone</c>）の物性: 強さは 2026-11-25 までの木の値（曲げ強さ 60 MPa・ヤング率 10 GPa）のまま。
    /// 人の手の値ではない近道（docs/DEBT.md「手の物性を木の値で代用」）。武器の木を実物の樫へ直したとき、拳の当たり・削れ方を変えないよう分けた。
    /// 密度は拳の質量に使わない（2026-12-08 から <see cref="HandSkin"/>・<see cref="HandMuscle"/>・<see cref="HandBone"/> が組織の密度で上書きする）。ここの 313 kg/m³ は
    /// 前の相似の値が残っているだけで、強さの値（<see cref="HumanHand"/>）の一部。手の格子（0.51 L）は実物の手（0.4 L ほど）より 25 % 大きく、拳が実物より重い近道が残る（docs/DEBT.md）。
    /// </summary>
    public static VoxelMechanics Hand { get; } = Doll(HumanHand);

    // 手の組織の密度（2026-12-08、体の版 120・MaterialVersion 4、physics-layers P4）: 強さ・たわみ（<see cref="Hand"/>）は木の値のまま、密度だけ組織の実物
    // （皮膚 <see cref="HumanSkin"/>・筋肉 <see cref="HumanMuscle"/>・骨 <see cref="HumanBone"/> と同じ値）。素手の拳 0.16 → 0.61 kg（手の格子 0.51 L は実物の手
    // 0.4 L ほどより 25 % 大きいので、実物の手 0.45 kg より重い。残りは格子の形の近道）。グローブの中の拳の骨はもともと骨の密度（<see cref="Weapon"/> のグローブ 0.61 kg）。

    /// <summary>手の皮膚: 強さは <see cref="Hand"/>、密度は皮膚。</summary>
    public static VoxelMechanics HandSkin { get; } = Hand with { Density = HumanSkin.Density };

    /// <summary>手の筋肉: 強さは <see cref="Hand"/>、密度は筋肉。</summary>
    public static VoxelMechanics HandMuscle { get; } = Hand with { Density = HumanMuscle.Density };

    /// <summary>手の骨: 強さは <see cref="Hand"/>、密度は骨。</summary>
    public static VoxelMechanics HandBone { get; } = Hand with { Density = HumanBone.Density };

    // ── 削れにくさ（VoxelMaterial.Toughness: 1 セルを削り取るのに要るダメージ。肉 ≈ 1）。名前の付いた物だけここ。臓器・目などの値は BoxerAnatomy の表の中。

    /// <summary>布と革は皮膚と同じ削れにくさ・同じ組織（肉）にする: 着ても打たれ強さと部位の力は裸のときと変わらない。</summary>
    public const float SkinToughness = 0.7f;

    /// <summary>木の削れにくさ。</summary>
    public const float WoodToughness = 5f;

    /// <summary>竹の削れにくさ: 繊維が通っていて木より割れやすく、肉より硬い（木 5 と肉 1 の間。刀の斬れ方の測定で合わせた値: docs/TAMESHIGIRI.md）。</summary>
    public const float BambooToughness = 2f;

    /// <summary>剣道の防具（面・小手・胴・垂れ）: 竹刀の竹と同じ。</summary>
    public const float ArmorToughness = BambooToughness;

    /// <summary>ガラスの削れにくさ: 割れやすい（1 セルを取り去るのに要るダメージは肉の 2 倍、木の 4 割）。</summary>
    public const float GlassToughness = 2f;

    /// <summary>銃の樹脂の削れにくさ: 繊維で強めた樹脂は木より割れにくい。</summary>
    public const float PolymerToughness = 8f;

    /// <summary>陶器の削れにくさ: ガラスと同じく割れやすい（肉の 2 倍、木の 4 割）。</summary>
    public const float CeramicToughness = 2f;

    /// <summary>コンクリート・れんがの削れにくさ: 割れる物（ガラス・陶器と同じ 2）。</summary>
    public const float MasonryToughness = 2f;

    /// <summary>目地のモルタルの削れにくさ: もろい（肉と同じ 1）。</summary>
    public const float MortarToughness = 1f;

    /// <summary>手の組織の削れにくさ（木の値の代用。<see cref="Hand"/>）。</summary>
    public const float HandToughness = WoodToughness;

    // ── 熱で取り去る（プラズマの刃、2026-12-19。docs/LIGHTSABER.md）: 触れたセルに熱を注ぎ、セル 1 つを取り去るのに要る熱
    // （密度 × 体積 × <see cref="VoxelMechanics.Ablation"/> [J/kg]）を超えた所で消える。水の多い組織は沸かして飛ばす、金属・ガラス・陶器は融かす、
    // 木・布・革は焦がして崩す。押す力の当たり（VoxelContact）とは別の現象で、圧力の式は使わない（強さ・たわみはここに効かない）。
    // 値は文献の比熱・潜熱から出した概算（相似の倍率は掛けない: 熱の量で、応力でない）。

    /// <summary>
    /// 水の多い軟組織（皮膚・筋肉・臓器・脳・脊髄、<see cref="VoxelMechanics.Ablation"/> を持たない材質の既定）: 37 → 100 °C に温める 4.2 kJ/(kg·K) × 63 K ≈ 0.26 MJ/kg と、
    /// 水の蒸発熱 2.26 MJ/kg の和。組織の 7 割ほどが水で、残り（たんぱく質・脂肪）を焦がす熱がほぼ同じ程度なので、水の値をそのまま使う。
    /// </summary>
    public const float WaterTissueAblation = 2.6e6f;

    /// <summary>皮質骨: 水は 1 割ほど（0.27 MJ/kg）。無機質は沸かず、コラーゲンが焦げて（〜600 °C まで 1.3 kJ/(kg·K)）崩れる: 0.75 + 0.27 + 熱分解 ≈ 1.8 MJ/kg。</summary>
    public const float BoneAblation = 1.8e6f;

    /// <summary>鋼を融かす: 20 → 1500 °C に 0.45 kJ/(kg·K) × 1480 K ≈ 0.67 MJ/kg と融解熱 0.27 MJ/kg の和。融けた鉄は刃の熱と流れで飛ぶとみる（蒸発まではさせない）。</summary>
    public const float IronAblation = 0.95e6f;

    /// <summary>ソーダ石灰ガラスを融かす: 〜1000 °C まで 0.84 kJ/(kg·K) と融解の分。</summary>
    public const float GlassAblation = 1.0e6f;

    /// <summary>陶器（磁器）を融かす: 〜1600 °C まで 0.9 kJ/(kg·K) と融解の分。</summary>
    public const float CeramicAblation = 1.7e6f;

    /// <summary>木・布・革・発泡材を焦がして崩す: 乾いた有機物を〜400 °C まで（1.7 kJ/(kg·K)）と含んだ水・熱分解の分。</summary>
    public const float CharAblation = 1.5e6f;

    /// <summary>材質 <paramref name="mechanics"/> の 1 kg を熱で取り去るのに要る熱 [J/kg]（値が無ければ水の多い組織）。</summary>
    public static float AblationOf(VoxelMechanics mechanics)
    {
        ArgumentNullException.ThrowIfNull(mechanics);
        return mechanics.Ablation ?? WaterTissueAblation;
    }

    /// <summary>
    /// 弾が横へ押し広げた体積のうち、千切れて穴として残る割合（2026-12-23、docs/FIREARMS.md）: 筋肉・皮膚は伸びて戻る（1/300: 9 mm の被甲弾の残る穴が直径 1〜1.5 cm、
    /// 一瞬の空洞は 10 cm ほど、という公開の値に合わせた）、肝臓・脳などの伸びない臓器は大きく（1/60）、骨は割れて（1/3）、鋼・木・石は戻らない（1）。
    /// </summary>
    public static float CavityShare(VoxelMaterial material)
    {
        ArgumentNullException.ThrowIfNull(material);
        return material.Tissue switch
        {
            VoxelTissue.Flesh => 1f / 300f,
            VoxelTissue.Organ => 1f / 60f,
            VoxelTissue.Bone => 1f / 3f,
            _ => 1f,
        };
    }

    /// <summary>
    /// プラズマ（ライトセーバーの刃）: 磁場で閉じ込めた高温の電離した気体。質量はほとんど無い（物理の剛体の質量に数えない: 刃の格子は当たりの格子でない）。
    /// 強さ・たわみは押す当たりに使わない（パレットの検査が正の値を求めるので、意味の無い小さな値）。熱で取り去られない（自分が熱源）。
    /// </summary>
    public static VoxelMechanics Plasma { get; } = new(0.001f, 1f, 0.01f);

    /// <summary>
    /// 刃の表面から触れた物へ注ぐ熱の流れ [W/m²]。架空の刃なので、「振った刃は何にも止められずに断つ」（ユーザーの指定: 触れたボクセルは消える）に要る値から決めた:
    /// 10 m/s で振った刃が鋼のセル（3.5 mm、0.34 g、融かす熱 323 J）を通り抜ける間（刃の太さ + セル ≈ 2.5 cm を 2.5 ms）に融かすには 1.1 × 10¹⁰、
    /// 肉のセル（1 cm、1.06 g、沸かす熱 2.8 kJ）を 3.1 ms で飛ばすには 0.9 × 10¹⁰ が要る。その 10 倍の余裕をとって 10¹¹（実物の溶接・切断のアーク
    /// 10⁸〜10¹⁰ W/m² より 1 桁上: 実物には無い強さで、docs/DEBT.md「ライトセーバーの刃」）。動かずに触れたままなら 1 歩（4.2 ms）で、どの材質のセルも消える。
    /// ゆっくり（0.5 m/s 以下）かすめた鋼は融け切らずに傷む（同じ式の連続: 速さの分岐は無い）。
    /// </summary>
    public const float PlasmaHeatFlux = 1e11f;

    /// <summary>プラズマの削れにくさ（刃の格子は当たりで削られない。パレットの検査のための正の値）。</summary>
    public const float PlasmaToughness = 1f;
}

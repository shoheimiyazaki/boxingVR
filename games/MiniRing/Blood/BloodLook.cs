using System.Numerics;

namespace MiniRing;

/// <summary>
/// 血の見た目の調整値（描画だけ。試合に効かない）。色・光沢・乾く速さ・見やすさの倍率はここに集め、<see cref="BloodSpill.Look"/> から差し替えられる。
/// 色は「薄い膜は明るい赤、厚い膜は暗い赤、血だまりの芯は黒に近い赤、乾くと赤褐色で光沢が弱い」（指定の初期値）。
/// </summary>
public sealed record BloodLook
{
    /// <summary>薄い血の膜・空中の筋と滴の色（#780A12。2026-12-19 に 2 度暗く濃くした。元は #C72C3B）。</summary>
    public Vector3 ThinColor { get; init; } = new(0.470f, 0.040f, 0.070f);

    /// <summary>厚い血の膜の色（#240509）。</summary>
    public Vector3 ThickColor { get; init; } = new(0.140f, 0.018f, 0.035f);

    /// <summary>乾いた血の色（#622E24）。</summary>
    public Vector3 DryColor { get; init; } = new(0.384f, 0.180f, 0.141f);

    /// <summary>血だまりの芯の色（黒に近い赤）。</summary>
    public Vector3 CoreColor { get; init; } = new(0.060f, 0.004f, 0.009f);

    /// <summary>金属度（血は誘電体: 0）。</summary>
    public float Metallic { get; init; }

    /// <summary>濡れた血の粗さ（光沢が強い）。</summary>
    public float WetRoughness { get; init; } = 0.2f;

    /// <summary>乾いた血の粗さ（光沢が弱い）。</summary>
    public float DryRoughness { get; init; } = 0.8f;

    /// <summary>薄い色から厚い色まで変わる膜の厚さ [m]（これ以上は全部厚い色）。流れの太さ・血だまりの深さを色に出す。</summary>
    public float ThickFilm { get; init; } = 9e-3f;

    /// <summary>血が乾いて赤褐色・つや消しになるまでの時間 [s]（血だまり・体の血で、濡れから乾きへ連続に変わる。表示の都合で実物の数分より短い）。</summary>
    public float DryingSeconds { get; init; } = 90f;

    /// <summary>
    /// 筋・滴の半径に掛ける見やすさの倍率（体積から出した半径は実物の mm で、人形の大きさ（<see cref="DisplaySpace.WorldScale"/>）の画面では 1〜2 画素になる）。
    /// 近道: 見た目だけを太らせる（DEBT「血の見やすさの倍率」）。
    /// </summary>
    public float RadiusGain { get; init; } = 3.2f;

    /// <summary>滴の半径に掛ける見やすさの倍率（糸より控えめ: 滴は体積の立方根で大きくなるので、同じ倍率だと糸から切れた滴が大きすぎる）。</summary>
    public float DropGain { get; init; } = 1.6f;

    /// <summary>実物の半径 <paramref name="radius"/> [m] の滴に掛ける倍率。小さくて見えない分を補う倍率なので、4 mm より大きな塊では 1 へ近づく。</summary>
    public float DropGainAt(float radius) => 1f + ((DropGain - 1f) * MathF.Min(1f, 4e-3f / MathF.Max(radius, 1e-4f)));

    /// <summary>実物の半径 <paramref name="radius"/> [m] の筋に掛ける倍率（<see cref="DropGainAt"/> と同じ考え。1.2 mm より太い筋では 1 へ近づく）。</summary>
    public float ThreadGainAt(float radius) => 1f + ((RadiusGain - 1f) * MathF.Min(1f, 1.2e-3f / MathF.Max(radius, 1e-5f)));

    /// <summary>描く筋・滴の半径の下限 [m]（これより細い筋は画面で消える）。</summary>
    public float MinRadius { get; init; } = 2.5e-3f;

    /// <summary>飛んでいる滴の、速さに応じた伸び（1 + 速さ × これ。上限は <see cref="MaxStretch"/>）。速く動く滴は進む向きに伸びる（見た目のぶれ）。</summary>
    public float StretchPerSpeed { get; init; } = 0.3f;

    /// <summary>滴の伸びの上限（長さ / 幅）。</summary>
    public float MaxStretch { get; init; } = 3f;

    /// <summary>
    /// 噴き出す勢い（動脈の血圧から出る速さ √(2P/ρ) に掛ける）。<b>描画の初速度</b>だけを決め、出血量・血の減る速さには効かない。
    /// 傷の口で速さが失われる分（口の損失）と、見た目の控えめさをまとめた値。噴流になるかどうかは、この速さに、血圧（血の残りと心臓から）・
    /// 傷の口の太さ・出口の開きが効いて決まる（<see cref="JetOnsetSpeed"/>）。
    /// </summary>
    public float JetSpeedScale { get; init; } = 0.3f;

    /// <summary>
    /// 噴流になる境のウェーバー数（ρ v² R / σ、R = 傷の口の半径）。出る血の速さがこれを超えた分だけが空中へ噴き出し、
    /// 超えない分（粘性・表面張力に負ける）は傷の周りの面を濡らして伝い、滴る。境は 1.6 倍の速さまでなめらかに移る（断続的な ON/OFF にしない）。
    /// 速さ（血圧 = 血の残り × 心臓、出口の開き）と口の太さが決めるので、傷ごと・時刻ごとに噴流になるかが変わる。
    /// </summary>
    public float JetWeber { get; init; } = 60f;

    /// <summary>
    /// 脈の波の深さに掛ける（0 = 脈なし、1 = 心臓の波形のまま）。拍動は噴射のオン・オフでなく、流れのゆるやかな強弱として出る
    /// （心拍が速いほど動脈のしなやかさで波が均される: <see cref="PulseSmoothing"/>）。
    /// </summary>
    public float PulseDepthScale { get; init; } = 0.75f;

    /// <summary>
    /// 傷の口を出たときの筋の表面の乱れ（筋の半径に対する割合）: 乱れが大きいほど、くびれが育ちきるまでが短い（切れる時間 ∝ ln(1 / これ)）。
    /// <see cref="BloodFluid.BreakupFactor"/> の 22 はなめらかな管の口（乱れ 0.05 %）の値で、裂けた傷の縁では 1 割ほど。小さすぎると、着地まで切れない 1 本のひもに見える。
    /// </summary>
    public float JetRoughness { get; init; } = 0.2f;

    /// <summary>
    /// 体の先から垂れる糸の表面の乱れ（<see cref="JetRoughness"/> と同じ意味）。裂けた口でなく、濡れた縁から自分の重さで離れるので、噴流より静か
    /// （同じ太さでも長くつながる）。
    /// </summary>
    public float PourRoughness { get; init; } = 0.02f;

    /// <summary>
    /// 体の先に血が集まる距離 [m]: 濡れた布・皮膚の縁を伝って、この中でいちばん低い所の 1 か所から落ちる
    /// （毛管の長さ √(σ/ρg) = 2.3 mm より広い。布が含んだ血が縁を伝う分をまとめた値。DEBT「血の液膜」）。
    /// </summary>
    public float DripGather { get; init; } = 0.09f;

    /// <summary>
    /// ぶら下がった血が落ち始めてから、流れ出て尽きるまでの時定数 [s]。流れ込む量が多ければ尽きる前に足されて切れ目のない糸になり、
    /// 少なければ、膨らんだ先と細る尾を持つ 1 滴ずつになる。
    /// </summary>
    public float PourSeconds { get; init; } = 0.08f;

    /// <summary>傷の口の乱れによる、噴く速さのむら（平均に対する割合）。速い所が遅い所から離れて筋が引き伸ばされ、そこから切れる。塊ごとに飛ぶ距離も違う。</summary>
    public float JetSpeedScatter { get; init; } = 0.07f;

    /// <summary>傷の口の乱れによる、噴く向きのむら（速さに対する横の速さの割合）。</summary>
    public float JetAngleScatter { get; init; } = 0.045f;

    /// <summary>
    /// 血が肉にぶつかってから出る口（<see cref="WoundMouth.Struck"/> = 1）で、裂けた縁のすき間から同時に出る筋の数。何にもぶつからない口では <see cref="FreeStrands"/>。
    /// 出血の少ない傷では、1 本が <see cref="StrandFlow"/> を下回らない数まで減る（細い流れは表面張力でまとまる）。
    /// </summary>
    public float StruckStrands { get; init; } = 7f;

    /// <summary>何にもぶつからずに出る口の筋の数（裂けた縁が流れを割る分）。</summary>
    public float FreeStrands { get; init; } = 2f;

    /// <summary>1 本の筋が運ぶ流量の下限 [m³/s]。</summary>
    public float StrandFlow { get; init; } = 6e-6f;

    /// <summary>1 本の筋が続く時間の平均 [s]: 傷の中で渦巻く血が、すき間を変えながら出る（膨らんで、細って消え、別の縁から出直す）。</summary>
    public float StrandSeconds { get; init; } = 0.28f;

    /// <summary>噴いている間も、傷の縁に付いて体の表面を伝う血の割合（縁を濡らした血は筋に乗らない。残りが空中へ出る）。</summary>
    public float WoundCling { get; init; } = 0.15f;

    /// <summary>
    /// 噴流の勢いが落ちる時定数 [s]（傷ができた直後が最も強く、血管が縮み・血が固まり始めて口が細り、噴く力が <see cref="JetFadeFloor"/> へ指数的に落ちる）。
    /// 切られた直後の噴流は見せ場、出続ける噴流は目障りなので、時間とともに流れと滴りへ移す。描画の初速度だけに効き、出血量には効かない。
    /// </summary>
    public float JetFadeSeconds { get; init; } = 1.8f;

    /// <summary>噴流の勢いが十分に時間が経ったときに残る割合（0..1。口の損失の見た目の値）。</summary>
    public float JetFadeFloor { get; init; } = 0.45f;

    /// <summary>
    /// 床・体表に溜める血の量の見た目の倍率（失った血の量に対して、見える液体の量）。<b>描画の量だけ</b>に効き、出血量・血の減る速さ・噴流の速さや飛ぶ距離には効かない。
    /// 実物では 1 L の出血が 1 m² 近い血だまりになるが、画面の人形は小さく、滴は細かい点にばらけて見えにくいので、床と体表に溜まる量を増やして損傷の深刻さを伝える。
    /// 近道（DEBT「血の液膜」）。
    /// </summary>
    public float VisualBloodVolumeMultiplier { get; init; } = 1.5f;

    /// <summary>
    /// 床の液膜の広がる速さ [m²/s]（厚さ <see cref="BloodFilm.ReferenceDepth"/> の膜での拡散係数。薄い膜ほど厚さの 3 乗で遅く、縁で止まる）。
    /// 粘い液体が自分の重さで広がる式（薄膜の潤滑近似）の係数を、見た目の速さに合わせた値。
    /// </summary>
    public float PoolSpreadRate { get; init; } = 4e-3f;

    /// <summary>小さな滴が、近くの濡れた膜に引き寄せられて混ざる距離 [m]（縁の毛管力で滴が膜へ引き込まれる）。</summary>
    public float PoolMergeRadius { get; init; } = 0.1f;

    /// <summary>体表の膜が流れずに保つ厚さの倍率（濡れ・付着のしやすさ。大きいほど血が体に残って溜まる）。</summary>
    public float SurfaceAdhesion { get; init; } = 1.6f;

    /// <summary>
    /// 皮膚の凹凸・濡れ方のむら（場所ごとに決まる。0 = なし）: 膜が保つ厚さを 1 ± これ 倍にし、流れる先の下がりに ± これ / 2 を足す。
    /// 流れの縁はむらに引っかかって曲がるので、血はまっすぐな帯でなく、細い筋に分かれて蛇行して落ちる。
    /// </summary>
    public float SkinUnevenness { get; init; } = 0.7f;

    /// <summary>体表を伝う速さの倍率（薄膜が斜面を下る速さ ρ g h² sinθ / 3μ に掛ける）。</summary>
    public float SurfaceFlowSpeed { get; init; } = 1f;

    /// <summary>血の液膜の最大の不透明度（0..1）。薄い膜は厚さに応じて下の色（床・皮膚）が透け、これを上限に濃くなる。</summary>
    public float BloodFilmOpacity { get; init; } = 0.95f;

    /// <summary>
    /// 空中の血の筋の見かけの粘度の倍率（血の粘度 3.5 mPa·s に掛ける）。筋が細かい粒にちぎれず、粘い液体のようにゆっくり括れて、
    /// 長い塊（ひも）に分かれる。粘度が上がると筋が滴に分かれる時間と波長が伸びる（オーネゾルゲ数: <see cref="BloodFluid.Ohnesorge"/>）。描画だけに効く近道（DEBT「血の液膜」）。
    /// </summary>
    public float ThreadViscosityScale { get; init; } = 12f;

    /// <summary>描く滴の体積の下限 [m³]。これより小さい滴（霧・小さな付随滴）は描かず、近くの大きな滴・床の膜に混ぜる。細かい粒の点描にならないための値（2026-12-19: 6e-8 → 2.5e-7。傷の口の 1 滴 &lt;see cref="BloodFluid.DripVolume"/&gt; の約 2.5 倍 = 半径 3.9 mm の球。ジン対エドガーで霧に見えた）。</summary>
    public float MinDropVolume { get; init; } = 2.5e-7f;

    /// <summary>切れた筋の塊が両端の速さをそろえる時間 [s]（粘性で塊の中の速さの差がならされる）。</summary>
    public float SlugSettleSeconds { get; init; } = 0.03f;

    /// <summary>切り離された破片が抱えている、にじみ出る血の割合（破片の肉の体積に対して）。実物では灌流した肉の血は体積の数 %。</summary>
    public float FragmentBloodFraction { get; init; } = 0.03f;

    /// <summary>破片の血が断面からにじみ出て尽きるまでの時定数 [s]（指数で減る）。</summary>
    public float FragmentDrainSeconds { get; init; } = 8f;

    /// <summary>命中の瞬間の飛沫の量に掛ける（持続する出血とは独立）。</summary>
    public float SplashScale { get; init; } = 0.8f;

    /// <summary>命中の瞬間の飛沫の速さに掛ける（持続する出血とは独立）。</summary>
    public float SplashSpeedScale { get; init; } = 0.8f;

    /// <summary>描く血の初期値（控えめ: 噴流は収縮期のピークだけ。普段は傷の周りの溢れ・体表の流れ・滴り）。</summary>
    public static BloodLook Default { get; } = new();

    /// <summary>派手な設定（動脈が常に強く噴き、脈も深い。見せ場の比較・デバッグ用）。</summary>
    public static BloodLook Dramatic { get; } = new() { JetSpeedScale = 0.45f, JetWeber = 8f, PulseDepthScale = 1f, JetFadeFloor = 1f, SplashScale = 1.3f, SplashSpeedScale = 1.2f };

    /// <summary>動脈壁のしなやかさの時定数 [s]（脈の波が、心拍が速いほど均される: 振れ幅 × 1 / √(1 + (2π f τ)²)）。</summary>
    public float PulseSmoothing { get; init; } = 0.07f;

    /// <summary>口の半径 <paramref name="mouthRadius"/> [m] の傷が噴流になり始める速さ [m/s]（<see cref="JetWeber"/> から。太い口ほど低い速さで噴く）。</summary>
    public float JetOnsetSpeed(float mouthRadius) => MathF.Sqrt(JetWeber * BloodFluid.SurfaceTension / (BloodFluid.Density * Math.Clamp(mouthRadius, 5e-4f, 6e-3f)));

    /// <summary>心拍 <paramref name="beatsPerSecond"/> [Hz] での脈の波の残り（0..1）。</summary>
    public float PulseRetention(float beatsPerSecond)
    {
        var x = MathF.Tau * beatsPerSecond * PulseSmoothing;
        return 1f / MathF.Sqrt(1f + (x * x));
    }

    /// <summary>厚さ <paramref name="film"/> [m] の濡れた血の色（薄い色 → 厚い色）。</summary>
    public Vector3 WetColor(float film) => Vector3.Lerp(ThinColor, ThickColor, Math.Clamp(film / ThickFilm, 0f, 1f));

    /// <summary>
    /// 酸素を運ぶ金属が銅の割合 <paramref name="copper"/>（0 = 鉄の赤い血、1 = 銅の青い血、<see cref="MiniRing.Body.Morphology.CopperBlood"/>）の色。
    /// 赤の明るさをそのまま青へ移すので、厚さ・乾きで変わる明暗は人の血と同じ。混ざった血は間の紫になる。
    /// </summary>
    public static Vector3 Metal(Vector3 iron, float copper) => copper <= 0f ? iron
        : Vector3.Lerp(iron, new Vector3((0.08f * iron.X) + (0.3f * iron.Y), (0.50f * iron.X) + (0.5f * iron.Y), (1.15f * iron.X) + iron.Z), copper);

    /// <summary>乾き具合 <paramref name="dry"/>（0 = 濡れ、1 = 乾いた）を混ぜた色。</summary>
    public Vector3 Aged(Vector3 wet, float dry) => Vector3.Lerp(wet, DryColor, Math.Clamp(dry, 0f, 1f));

    /// <summary>乾き具合 <paramref name="dry"/> の粗さ。</summary>
    public float Roughness(float dry) => WetRoughness + ((DryRoughness - WetRoughness) * Math.Clamp(dry, 0f, 1f));
}

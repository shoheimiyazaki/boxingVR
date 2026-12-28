using System.Numerics;
using Aigis.Foundation.Voxels;
using MiniRing.Voxels;

namespace MiniRing;

/// <summary>
/// 出血と脳の酸素（2026-12-16、ユーザーの設計「壊れる物（ボクセル）と止まる物（脳へ届く酸素）を分けて、時間でつなぐ」。docs/VOXEL_DAMAGE.md「出血と脳の酸素」）。
/// <code>
/// 見えている傷（ボクセル）→ 切れた動脈・臓器の残りだけ
/// → 血の量・心臓が押し出す圧・肺（時間で失う）
/// → 脳へ届く酸素 → 足りない分は脳の酸素の蓄えを減らし、尽きたままの時間を「酸素の借り」として積む
/// → 意識 → 体の張り → 腰を上げられる高さ → ダウン → 死（今までの鎖へつなぐ）
/// </code>
/// <list type="bullet">
/// <item>出血の速さ: 管ごとの動脈の開き（<see cref="Vasculature.Openings"/>）× その管の断面 × 圧で決まる噴き出す速さ（オリフィスの式 √(2P/ρ)）× 傷の流量係数
/// （<see cref="FighterTuning.WoundDischarge"/>）。動脈の太さは、その動脈が養う下流の組織の安静の流れから Murray の法則（流れ ∝ 半径³）で出す。
/// 断たれきった動脈は縮んでけいれんするので、途中まで切れた動脈より出血が少ない（<see cref="FighterTuning.ArteryRetraction"/>）。
/// 細い流れほど早く固まって止まる（<see cref="FighterTuning.ClotSeconds"/>）。臓器（心臓・肺・肝臓・腸）は、失った割合だけ血の通り道が開く。</item>
/// <item>圧: 心臓の残り × 血の量で決まる戻り（交感神経の代償で 3 割の喪失までは保ち、そこから崩れる連続の関数 <see cref="PressureOfLoss"/>）。
/// 圧が 0（血が心臓を満たせない）なら心臓が止まって死ぬ。</item>
/// <item>脳: 脳の血の流れは圧が自己調節の下限（<see cref="FighterTuning.AutoregulationFloor"/>）より上なら一定、下では圧に比例。首の動脈が切れた分だけ頭へ入る流れが減る。
/// 脳の組織の酸素（蓄え）は、入る量（流れ × 取り込む割合。組織の酸素が減るほど血から多く取る）と使う量（働いている脳の分 ＋ 働かなくても使う分）の差で
/// 増減する（<see cref="FighterTuning.BrainOxygenSeconds"/>）ので、心臓を突かれても数秒は振れる。蓄えが電気の働きの止まる線（<see cref="FighterTuning.BrainSilentFlow"/>）
/// に近づくほど意識が落ち、その線を下回っている間は、下回った深さ × 時間を借りとして積み、限り（<see cref="FighterTuning.BrainDebtSeconds"/>、人の脳で完全に
/// 止まって 4〜6 分）を超えたら死ぬ。</item>
/// </list>
/// 段で状態を切り替えない（すべて連続の量）。腕を失っただけでは弱らない（切り株の動脈の出血だけが、秒〜分で効く）。
/// </summary>
public sealed partial class Fighter
{
    private Vasculature? _vasculature;

    /// <summary>出血する所（動脈のある部位と、血の通り道を持つ臓器）。作った後の最初の歩で、ボクセルの体から 1 度だけ作る。</summary>
    private readonly List<BleedSource> _bleeds = [];

    /// <summary>
    /// 出血する所: 動脈の部位（<c>Part</c>。<c>Flow</c> はその部位の動脈が養う下流の安静の流れ [m³/s]）か臓器（<c>Organ</c>。<c>Area</c> は通り道の断面 [m²]、Murray の法則）。
    /// <c>PressureShare</c> は体の動脈の圧に対する、そこの圧の割合（肺の循環は低い）。<c>Plug</c> は固まって塞がった断面 [m²]。
    /// </summary>
    private sealed class BleedSource(VoxelPart? part, byte organ, float area, float pressureShare, float flow = 0f, int child = -1, Vector3 anchor = default, Vector3 childAnchor = default, int tube = -1, float elastic = 0f, Vector3 axis = default)
    {
        public VoxelPart? Part { get; } = part;

        /// <summary>
        /// つなぎ目を越える動脈（親の部位 <see cref="Part"/> から子の部位 <c>Child</c> へ渡る管）なら子の部位の剛体、部位の中の動脈・臓器なら −1。
        /// <c>Flow</c> は子の側の下流の流れ（管はその流れを運ぶ: 流れの保存）、<c>Anchor</c> は関節の中心（親の格子の局所、傷の口の場所）。
        /// </summary>
        public int Child { get; } = child;

        public Vector3 Anchor { get; } = anchor;

        /// <summary>部位の中の動脈なら、その部位の何番目の管か（左右の頸動脈は別の口になる）。つなぎ目を越える管・臓器は −1。</summary>
        public int Tube { get; } = tube;

        /// <summary>管の壁の弾性の割合（0 = 筋性の壁、1 = 弾性の壁。<see cref="FighterTuning.ElasticArteryReach"/>）。臓器は 0（押さえられ方を変えない）。</summary>
        public float Elastic { get; } = elastic;

        /// <summary>管の中を血が流れる向き（心臓から遠い側へ、格子の局所の単位ベクトル。描画だけ）: 断たれた管の血は、この向きの勢いを持って傷の口から出る。臓器はゼロ。</summary>
        public Vector3 Axis { get; } = axis;

        /// <summary>縮まない口・外へ開いた傷で、深い筋性の動脈の傷より速く出る倍率（1 以上。<see cref="OpenWoundRelease"/>）。</summary>
        public float Release { get; set; } = 1f;

        /// <summary>死んだ後に、残った圧で出る速さ [m³/s]（描画だけ。<see cref="DrainAfterDeath"/>）。</summary>
        public float Afterflow { get; set; }

        /// <summary>関節の中心の、子の格子の局所（焼いて塞ぐ: 刃が管の通る関節の近くを焼いたか）。</summary>
        public Vector3 ChildAnchor { get; } = childAnchor;

        /// <summary>この口から外れた側（切り落とされた手足・破片）が、持っていた血を重さで流す口（描画だけ。<see cref="PieceDrain"/>）。外れた側が無ければ null。</summary>
        public PieceDrain? Drain { get; set; }

        /// <summary>口が開いてから外れた側を探した時間 [s]（<see cref="DrainSeekSeconds"/> まで探す。物が分かれるのは口が開いた歩の後のことがある）。</summary>
        public float DrainSought { get; set; }

        public float Flow { get; } = flow;
        public byte Organ { get; } = organ;
        public float Area { get; } = area;
        public float PressureShare { get; } = pressureShare;
        public float Plug { get; set; }

        /// <summary>包帯を巻いた時に開いていた断面 [m²]（固まった分も含む。<see cref="Fighter.Bandage"/>）と、包帯が口を押す圧 [Pa]。</summary>
        public float Dressed { get; set; }

        /// <inheritdoc cref="Dressed"/>
        public float Dressing { get; set; }

        public float Rate { get; set; }

        /// <summary>弾が開けた穴の断面の和 [m²]（<see cref="Fighter.Puncture"/>。セル 1 個より細い穴は、失ったセルの割合に出ない）。</summary>
        public float Hole { get; set; }

        /// <summary>次の更新で、今開いている口を全部塞ぐ（熱で焼いて固めた: <see cref="Fighter.Cauterize"/>）。</summary>
        public bool Seal { get; set; }

        // 描画用の傷の場所の覚え（試合に効かない）。
        public Vector3 Wound { get; set; }

        /// <summary>傷の口の向き（格子の局所）: 傷の周りの空いたセルの向きの和。ゼロなら口の向きが読めない。</summary>
        public Vector3 Opening { get; set; }

        /// <summary>描画用の口の形の控え（<see cref="MouthOf"/>）と、数えたときの格子の版・部位。</summary>
        public WoundMouth? Mouth { get; set; }
        public (int, int) MouthVersion { get; set; }
        public Vector3 MouthAt { get; set; }
        public VoxelPart? MouthPart { get; set; }

        /// <summary>傷の口がどれだけ外へ開いているか（0 = 周りが埋まっていて出口が無い、1 = 一方へ大きく開いている。描画用）。</summary>
        public float Openness { get; set; }

        /// <summary>今の開いた（塞がっていない）断面 [m²]（描画用。傷の口の太さ = √(断面/π)）。</summary>
        public float OpenArea { get; set; }

        public (int Part, int Over) WoundVersion { get; set; } = (-1, -1);
        public VoxelPart? WoundPart { get; set; }
    }

    /// <summary>
    /// 外れた側の口（描画だけ、試合に効かない）: 切り落とされた手足・破片は、心臓から切り離されて押し出す圧を持たないが、中に持っていた血
    /// （質量 × <see cref="FighterTuning.BloodVolumePerKg"/>）が、開いた管の口から重さ（静水圧 ρ g L、L は外れた物の長さ）で流れ出る。
    /// 流れは持っている血に比例して減る（管が空になるほど押す血柱が低くなる）。
    /// </summary>
    private sealed class PieceDrain(VoxelPart piece, Vector3 local, float blood, float area, float head)
    {
        public VoxelPart Piece { get; } = piece;
        public Vector3 Local { get; } = local;
        public float Full { get; } = blood;
        public float Blood { get; set; } = blood;
        public float Area { get; } = area;
        public float Head { get; } = head;
        public float Rate { get; set; }
        public Vector3 Opening { get; set; }
        public float Openness { get; set; }
        public int OpeningVersion { get; set; } = -1;
    }

    private bool _circulationReady;

    /// <summary>体の血の量 [m³]（作ったとき: 体重 × <see cref="FighterTuning.BloodVolumePerKg"/>）。</summary>
    public float BloodVolume { get; private set; }

    /// <summary>失った血 [m³]。</summary>
    public float BloodLost { get; private set; }

    /// <summary>血を外から吸い出された [m³]（取り付いた生き物）。傷からの出血と同じ量に足す。</summary>
    internal void Drain(float volume) => BloodLost = MathF.Min(BloodVolume, BloodLost + MathF.Max(0f, volume));

    /// <summary>失った血の割合（0..1）。</summary>
    public float BloodLoss => BloodVolume > 0f ? Math.Clamp(BloodLost / BloodVolume, 0f, 1f) : 0f;

    /// <summary>今の出血の速さ [m³/s]（全部の傷の和）。</summary>
    public float BleedRate { get; private set; }

    /// <summary>体の動脈の圧（平均動脈圧の、無傷のときに対する割合、0..1）: 心臓の残り × 血の量の戻り（<see cref="PressureOfLoss"/>）。</summary>
    public float ArterialPressure { get; private set; } = 1f;

    /// <summary>脳へ届く酸素（無傷を 1 とした割合）: 脳の血の流れ × 血の酸素。</summary>
    public float BrainSupply { get; private set; } = 1f;

    /// <summary>心臓の筋肉の酸素の蓄え（0..1、無傷で 1）: 冠動脈の流れで入り、押し出す仕事で使う。0 で心臓が止まる。</summary>
    public float HeartOxygen { get; private set; } = 1f;

    /// <summary>脳の組織の酸素の蓄え（0..1、無傷で 1）: 入る量と使う量の差で増減する。</summary>
    public float BrainOxygen { get; private set; } = 1f;

    /// <summary>脳の酸素の借り [s]（組織の酸素が電気の働きの止まる線を下回った深さ × 時間の和。<see cref="FighterTuning.BrainDebtSeconds"/> で死ぬ）。</summary>
    public float BrainDebt { get; private set; }

    /// <summary>脳の酸素の蓄えで決まる脳の働き（0..1）: 意識に掛かる（<see cref="Consciousness"/>）。</summary>
    public float BrainPerfusion { get; private set; } = 1f;

    /// <summary>
    /// 見える度合い（左右の目、0..1）: 目の残り（<see cref="BoxerBody.Vision"/>）× 脳の酸素で決まる脳の働き（<see cref="BrainPerfusion"/>）。脳へ届く酸素が減ると、
    /// 気を失う前に見えが暗く狭くなる（失神の前の視野の暗転）。脳が満ちていれば目の残りそのもの（無傷なら <see cref="VisionState.Healthy"/>）。
    /// ボットの読みの遅れ・ぶれ（<see cref="VisionPerception"/>）と、プレイヤーの見えの HUD が読む。
    /// </summary>
    public VisionState Vision
    {
        get
        {
            var eyes = Voxels?.Vision ?? VisionState.Healthy;
            return BrainPerfusion >= 1f ? eyes : new VisionState(eyes.Left * BrainPerfusion, eyes.Right * BrainPerfusion);
        }
    }

    /// <summary>出血・脳の酸素を 1 歩進める（<see cref="TickCondition"/> から、疲れの後に）。</summary>
    private void UpdateCirculation(float dt)
    {
        if (Voxels is not { } body)
        {
            return;
        }

        if (IsDead)
        {
            BleedRate = 0f; // 心臓が止まれば噴き出さない（中継・調べものが死んだ体の出血を読まない）
            foreach (var source in _bleeds)
            {
                source.Rate = 0f;
            }

            DrainAfterDeath(body, dt);
            return;
        }

        _afterPressure = -1f;
        if (!_circulationReady)
        {
            BuildCirculation(body);
        }

        var t = _tuning;
        var pressure = PumpedPressure(body);
        ArterialPressure = pressure;

        // 心臓の筋肉の酸素: 冠動脈の流れ（圧の自己調節の下限より下では圧に比例）で入り、押し出す仕事（圧）に応じて使う。圧が落ちて心臓が自分を
        // 養えなくなると蓄えが尽き、心臓が止まる（血を失った体の心停止・心臓を突かれた体の心停止は、同じ 1 つの量で決まる）。
        var coronary = MathF.Min(1f, pressure / MathF.Max(1e-3f, t.AutoregulationFloor));
        var heartIn = coronary * (1f + (t.BrainExtractionReserve * (1f - HeartOxygen)));
        var heartUse = t.BrainBasalDemand + ((1f - t.BrainBasalDemand) * pressure);
        HeartOxygen = Math.Clamp(HeartOxygen + ((heartIn - heartUse) * dt / MathF.Max(1e-3f, t.HeartOxygenSeconds)), 0f, 1f);
        if (pressure <= 0f || HeartOxygen <= 0f)
        {
            Die(BloodLoss >= t.CompensatedLoss ? "blood" : "heart"); // 心停止: 血を失ってか、心臓そのものが押し出せずに
            return;
        }

        var jet = MathF.Sqrt(2f * t.MeanArterialPressure / t.BloodDensity); // 無傷の圧で噴き出す速さ [m/s]
        var total = 0f;
        foreach (var source in _bleeds)
        {
            var open = OpenMouth(source, body);
            source.Dressed = MathF.Min(source.Dressed, open); // 閉じた傷の分は、もう押さえていない（後からまた開いた傷は押さえない）
            source.Release = OpenWoundRelease(source, body, t.WoundDischarge * jet * open);
            var rate = WoundRate(source, pressure, source.OpenArea, source.Dressed, source.Dressing); // 噴き出す速さ √(2P/ρ) × 断面 × 開いた傷の倍率（包帯の圧を引く）
            // 固まる: 細い流れほど早く塞がる（時定数 = ClotSeconds × (1 + 流れ / ClotFlow)）。
            var clot = 1f - MathF.Exp(-dt / (MathF.Max(1e-3f, t.ClotSeconds) * (1f + (rate / MathF.Max(1e-12f, t.ClotFlow)))));
            source.Plug += (open - source.Plug) * clot;
            source.Rate = rate;
            total += rate;
        }

        BleedRate = total;
        BloodLost = MathF.Min(BloodVolume, BloodLost + (total * dt));
        DrainPieces(body, dt);

        // 脳: 首の動脈が切れた分だけ頭へ入る流れが減り、残った流れは圧の自己調節の下限までは保つ。
        var patency = NeckPatency(body);
        var flow = MathF.Min(1f, pressure * patency / MathF.Max(1e-3f, t.AutoregulationFloor));
        var supply = flow * BrainBloodOxygen;
        BrainSupply = supply;
        // 脳の酸素の蓄え: 入る = 流れ × 取り込む割合（組織の酸素が減るほど血から多く取る: 1 → 1 + ExtractionReserve）、出る = 使う量
        // （電気の働きの分 × 脳の働き ＋ 働かなくても使う分 BrainBasalDemand）。どちらも無傷の脳の使う量を 1 とした割合。
        var inflow = supply * (1f + (t.BrainExtractionReserve * (1f - BrainOxygen)));
        var demand = t.BrainBasalDemand + ((1f - t.BrainBasalDemand) * BrainPerfusion);
        BrainOxygen = Math.Clamp(BrainOxygen + ((inflow - demand) * dt / MathF.Max(1e-3f, t.BrainOxygenSeconds)), 0f, 1f);
        BrainPerfusion = BrainWorkOf(BrainOxygen, t);
        BrainDebt += Math.Clamp((t.BrainSilentFlow - BrainOxygen) / MathF.Max(1e-3f, t.BrainSilentFlow), 0f, 1f) * dt;
        if (BrainDebt >= t.BrainDebtSeconds)
        {
            Die(BloodLoss > 0.1f ? "blood" : "oxygen");
        }
    }

    /// <summary>今の心臓の残りと血の量で出せる動脈の圧（無傷の平均動脈圧に対する割合）。</summary>
    private float PumpedPressure(BoxerBody body) =>
        BoxerBody.BrainFunctionOf(body.OrganLoss(BoxerAnatomy.Heart), _tuning.OrganHalvingLoss) * PressureOfLoss(BloodLoss, _tuning);

    /// <summary>口の今の断面 [m²]（弾の穴を含む、塞がりを引く前）。焼いて塞ぐ印・塞がりの上限・塞がっていない断面（<see cref="BleedSource.OpenArea"/>）を今の傷に合わせる。</summary>
    private float OpenMouth(BleedSource source, BoxerBody body)
    {
        var open = WithHoles(source, OpenAreaOf(source, body));
        if (source.Seal)
        {
            source.Plug = open; // 焼いて固めた口（この後に別の傷で開いた分は塞がっていない）
            source.Seal = false;
        }

        source.Plug = MathF.Min(source.Plug, open);
        source.OpenArea = open - source.Plug;
        return open;
    }

    /// <summary>
    /// 縮まない口・外へ開いた傷で、深い筋性の動脈の傷（<see cref="FighterTuning.WoundDischarge"/>・<see cref="FighterTuning.ArteryRetraction"/> を合わせた所）より速く出る倍率（1 以上）:
    /// 弾性の壁の分だけ、断たれた管の縮みが減り（<see cref="ArteryOpening"/>）、傷が外へ開いている分だけ押さえる物が無くなる（<see cref="FighterTuning.OpenWoundGain"/>）。
    /// 増えた分は心臓が送り出せる速さ（<see cref="CardiacOutput"/>）を越えない: <paramref name="deep"/> はこの口の無傷の圧での元の速さ [m³/s]。
    /// </summary>
    private float OpenWoundRelease(BleedSource source, BoxerBody body, float deep)
    {
        if (source.Elastic <= 0f || deep <= 0f || source.Part is not { } part)
        {
            return 1f;
        }

        WoundCentroid(source, part, body); // 傷の開きを、格子が変わっていれば読み直す
        var cut = source.Child >= 0 ? 1f : _vasculature!.Opening(part, source.Tube).Open;
        return Release(cut, source.Openness, source.Elastic, CardiacOutput / deep, _tuning);
    }

    /// <summary><see cref="OpenWoundRelease"/> の式: 断たれた割合 <paramref name="cut"/>・傷の開き <paramref name="openness"/>・弾性の割合 <paramref name="elastic"/>・心臓が送り出せる速さの、元の速さに対する比 <paramref name="supply"/>。</summary>
    internal static float Release(float cut, float openness, float elastic, float supply, FighterTuning tuning)
    {
        var held = cut > 0f ? ArteryOpening(cut, tuning.ArteryRetraction * (1f - elastic)) / ArteryOpening(cut, tuning.ArteryRetraction) : 1f;
        return MathF.Max(1f, MathF.Min(held * (1f + (tuning.OpenWoundGain * openness * elastic)), supply));
    }

    /// <summary>心臓からの道のり <paramref name="path"/> [m] にある動脈の壁の、弾性の割合（0..1、<see cref="FighterTuning.ElasticArteryReach"/>）。</summary>
    internal static float ElasticShare(float path, FighterTuning tuning) => 1f / (1f + MathF.Pow(MathF.Max(0f, path) / MathF.Max(1e-3f, tuning.ElasticArteryReach), 6f));

    /// <summary>死んだ後の動脈に残った圧（無傷の平均動脈圧に対する割合、描画だけ）。生きている間は負。</summary>
    private float _afterPressure = -1f;

    /// <summary>死んだ後の拍の位相・速さ [拍/秒]（描画だけ。死んだ体の <see cref="HeartRate"/> は 0）。</summary>
    private float _afterPhase;
    private float _afterBeats;

    /// <summary>動脈に残った圧が抜ける時定数 [s]（描画だけ）: 心臓から血が来なくなった動脈は、細い血管へ抜けて数秒で空になる。</summary>
    private const float AfterPressureSeconds = 2.5f;

    /// <summary>この圧の割合より下では、死んだ体の口を進めない（にじみも出ない）。</summary>
    private const float AfterPressureFloor = 0.02f;

    /// <summary>
    /// 死んだ後の出血（描画だけ。血の量・<see cref="BleedRate"/>・試合の結果には効かない）: 首をはねられた体の動脈には圧が残っていて、心臓も自分の拍子で少しの間打つ。
    /// 残った圧（<see cref="AfterPressureSeconds"/> の時定数で抜ける）が、生きている間と同じ口・同じ式で血を押し出し、拍も圧と一緒に弱って止まる。
    /// 心臓・失血で死んだ体は、死んだ時の圧がもう低いので、ほとんど出ない。
    /// </summary>
    private void DrainAfterDeath(BoxerBody body, float dt)
    {
        if (!_circulationReady)
        {
            return;
        }

        if (_afterPressure < 0f)
        {
            _afterPressure = MathF.Min(ArterialPressure, PumpedPressure(body)); // 死んだ歩の傷（心臓を壊した一撃）も数える
            _afterPhase = HeartPhase;
            _afterBeats = (RestPulse + ((MaxPulse - RestPulse) * Math.Clamp(_heartLoad, 0f, 1f))) / 60f;
        }

        _afterPressure *= MathF.Exp(-dt / AfterPressureSeconds);
        _afterPhase += dt * _afterBeats * _afterPressure;
        var pressing = _afterPressure > AfterPressureFloor;
        var jet = MathF.Sqrt(2f * _tuning.MeanArterialPressure / _tuning.BloodDensity);
        foreach (var source in _bleeds)
        {
            source.Afterflow = 0f;
            if (pressing)
            {
                var open = OpenMouth(source, body);
                source.Release = OpenWoundRelease(source, body, _tuning.WoundDischarge * jet * open);
                source.Afterflow = _tuning.WoundDischarge * jet * MathF.Sqrt(_afterPressure * source.PressureShare) * source.OpenArea * source.Release;
            }
        }

        DrainPieces(body, dt);
    }

    /// <summary>
    /// 部位 <paramref name="part"/> のセル <paramref name="index"/>（材質 <paramref name="material"/>）が血の通り道か（弾の穴が出血になる: 動脈と、胴の臓器）。
    /// 首の頸動脈は肉の材質のまま（<see cref="BoxerSpine.CarotidCells"/>）なので、材質でなく管の壁かどうかで見る。
    /// </summary>
    internal bool Bleeds(VoxelPart part, byte material, int index) => PathwayOf(part, material, index) != 0;

    /// <summary>
    /// <see cref="Bleeds"/> の、どの血の通り道か（同じ部位の中で比べる番号）: 臓器は材質、動脈は管ごとに負の番号、通り道でなければ 0。
    /// 弾が同じ通り道の中を進む間は、新しい壁を破っていない（<see cref="BoxingGame"/> の弾の穴）。
    /// </summary>
    internal int PathwayOf(VoxelPart part, byte material, int index)
    {
        if (material is BoxerAnatomy.Heart or BoxerAnatomy.Lung or BoxerAnatomy.Liver or BoxerAnatomy.Gut)
        {
            return material;
        }

        if (Voxels is not { } body || IsDead)
        {
            return 0;
        }

        if (!_circulationReady)
        {
            BuildCirculation(body);
        }

        return VesselAt(part, index) is { } vessel ? -(vessel.Tube + 1) : 0;
    }

    /// <summary>部位 <paramref name="part"/> の作ったときのセル <paramref name="index"/> が壁である管の口（管の壁でなければ null）。</summary>
    private BleedSource? VesselAt(VoxelPart part, int index)
    {
        foreach (var source in _bleeds)
        {
            if (source.Tube >= 0 && ReferenceEquals(source.Part, part) && _vasculature!.CellsOf(part, source.Tube).Contains(index))
            {
                return source;
            }
        }

        return null;
    }

    /// <summary>
    /// 弾が臓器・動脈を通った（2026-12-23、docs/FIREARMS.md §3）。体のセル（14 mm）は弾の穴より太いので、失ったセルの割合だけでは、心臓を撃ち抜いても毎秒数 ml しか出なかった。
    /// 血の詰まった袋と管（心臓・動脈）は、壁に開いた穴 <paramref name="hole"/> [m²] がそのまま口になる。細い血管の詰まった臓器（肺・肝臓・腸）は、一瞬の空洞に巻き込まれて
    /// 血管が切れた体積 <paramref name="stretched"/> [m³] の、臓器に対する割合だけ通り道が開く。どちらも元の通り道の断面を越えない。
    /// </summary>
    internal void Puncture(VoxelPart part, byte material, int cell, float hole, float stretched)
    {
        if (Voxels is not { } body || IsDead)
        {
            return;
        }

        if (!_circulationReady)
        {
            BuildCirculation(body);
        }

        if (VesselAt(part, cell) is { } vessel)
        {
            vessel.Hole += hole;
            vessel.WoundVersion = (-1, -1); // 失ったセルが無くても、口の場所を数え直す
            return;
        }

        foreach (var source in _bleeds)
        {
            if (source.Part is null && source.Organ == material)
            {
                var volume = material is BoxerAnatomy.Heart ? 0f : body.Parts.Sum(p => p.Body.Grid.Initial(material) * p.Body.Grid.CellVolume);
                source.Hole += volume > 0f ? source.Area * MathF.Min(1f, stretched / volume) : hole;
            }
        }
    }

    /// <summary>失ったセルの割合の口 <paramref name="open"/> に、弾の穴を足す（元の通り道の断面まで。体から外れた部位は 0 のまま）。</summary>
    private float WithHoles(BleedSource source, float open)
    {
        if (source.Hole <= 0f || (source.Part is { } part && _detached.Contains(part.Body.BodyId)))
        {
            return open;
        }

        return MathF.Max(open, MathF.Min(source.Part is null ? source.Area : LumenArea(source.Flow), open + source.Hole));
    }

    /// <summary>頭へ入る流れの通り（0..1）: 首の動脈が切れた分（<see cref="Vasculature.OpenFraction"/> × <see cref="FighterTuning.CarotidShare"/>）だけ減る。</summary>
    private float NeckPatency(BoxerBody body)
    {
        var neck = _vasculature is { } vessels && body.PartOf(Parts.Head) is { } headPart ? vessels.OpenFraction(headPart) : 0f;
        return 1f - (_tuning.CarotidShare * neck);
    }

    /// <summary>血の酸素（肺が取り込み、筋肉が使う蓄え）で脳へ運べる酸素の割合（0..1）。飽和の曲線のように、蓄えが大きく減るまでは保つ。</summary>
    private float BrainBloodOxygen => Math.Clamp(_blood / MathF.Max(1e-3f, _tuning.BrainBloodOxygenFloor), 0f, 1f);

    /// <summary>脳の酸素の蓄え <paramref name="oxygen"/> での脳の働き: 電気の働きが止まる線（<see cref="FighterTuning.BrainSilentFlow"/>）で 0、十分な線（<see cref="FighterTuning.BrainFullFlow"/>）で 1、その間はなめらか。</summary>
    internal static float BrainWorkOf(float oxygen, FighterTuning tuning)
    {
        var x = Math.Clamp((oxygen - tuning.BrainSilentFlow) / MathF.Max(1e-3f, tuning.BrainFullFlow - tuning.BrainSilentFlow), 0f, 1f);
        return x * x * (3f - (2f * x));
    }

    /// <summary>
    /// 血を <paramref name="loss"/>（割合）失ったときの動脈の圧の割合（心臓が無傷として）: 交感神経の代償（心拍・血管の締まり）で <see cref="FighterTuning.CompensatedLoss"/>
    /// までは <see cref="FighterTuning.CompensatedDrop"/> しか下がらず、そこから <see cref="FighterTuning.ArrestLoss"/> で 0 へ崩れる（ATLS の出血の分類 I〜IV を
    /// なめらかな 1 本の関数にしたもの）。
    /// </summary>
    internal static float PressureOfLoss(float loss, FighterTuning tuning)
    {
        static float Smooth(float x)
        {
            x = Math.Clamp(x, 0f, 1f);
            return x * x * (3f - (2f * x));
        }

        var held = 1f - (tuning.CompensatedDrop * Smooth(loss / MathF.Max(1e-3f, tuning.CompensatedLoss)));
        var collapse = Smooth((loss - tuning.CompensatedLoss) / MathF.Max(1e-3f, tuning.ArrestLoss - tuning.CompensatedLoss));
        return held * (1f - collapse);
    }

    /// <summary>動脈の開き <paramref name="open"/>（断たれた断面の割合）での出血の開き: <c>c × (1 − retraction × c²)</c>。断たれきると縮んでけいれんし、途中まで切れた動脈より少ない。</summary>
    internal static float ArteryOpening(float open, float retraction) => open * (1f - (retraction * open * open));

    /// <summary>
    /// 出血する所の今の開いた断面 [m²]: 動脈は管ごとに 開き（縮みで減らした <see cref="ArteryOpening"/>）× その管の断面（部位の流れを管の割合で分けた流れから Murray の法則）の和、
    /// 臓器は 失った割合 × 通り道の断面。体から外れた部位の動脈は数えない（血はこの体から出ない）。
    /// </summary>
    private float OpenAreaOf(BleedSource source, BoxerBody body)
    {
        if (source.Part is { } part)
        {
            if (_detached.Contains(part.Body.BodyId))
            {
                return 0f;
            }

            if (source.Child >= 0)
            {
                // つなぎ目を越える管: 子の部位が体から外れた（関節がちぎれた・関節の面が断たれた・その上で断たれた）なら、管は断たれきっている（縮みで減らす）。
                // 親の部位の中で管がもう断たれていれば、その先へ流れは届かない（二重に数えない: 上流の開きの分だけ減らす）。
                if (!ChildSeparated(source))
                {
                    return 0f;
                }

                var upstream = _vasculature!.HasArtery(part) ? _vasculature.OpenFraction(part) : 0f;
                return ArteryOpening(1f, _tuning.ArteryRetraction) * LumenArea(source.Flow) * (1f - upstream);
            }

            return ArteryOpening(_vasculature!.Opening(part, source.Tube).Open, _tuning.ArteryRetraction) * LumenArea(source.Flow);
        }

        return body.OrganOpened(source.Organ) * source.Area;
    }

    /// <summary>
    /// 出血する所を作る（1 度）: 動脈のある部位ごとに、関節の木で下流の部位の組織の流れを足し、Murray の法則で断面にする。臓器は、心臓・肺は心臓の拍出の全部
    /// （肺は肺の循環の低い圧）、肝臓・腸は自分の組織の流れから。
    /// </summary>
    /// <summary>
    /// 熱で焼いて塞ぐ（ライトセーバーの刃、docs/LIGHTSABER.md）: 刃が焼き切ったセル <paramref name="burned"/> に動脈があれば、この部位の動脈の今開いている口を、
    /// 臓器のセルがあればその臓器の通り道の口を、次の更新で塞ぐ。刃の熱が切り口の組織と血を一瞬で固める（熱の凝固）ので、刃で断った管は噴き出さない。
    /// 刃が管に触れていなければ塞がない（刀で開いた傷を、刃が皮膚をかすめただけで塞がない）。塞いだ後に別の傷で開いた分は、ふつうに血が出て固まる。
    /// 臓器を失った働き（心臓が押し出せない等）は塞いでも戻らない。
    /// </summary>
    internal void Cauterize(VoxelPart part, IReadOnlyList<RemovedVoxel> burned)
    {
        ArgumentNullException.ThrowIfNull(part);
        ArgumentNullException.ThrowIfNull(burned);
        foreach (var source in _bleeds)
        {
            if (source.Child >= 0)
            {
                // つなぎ目を越える管は関節の肉の中を通る: 刃が関節の中心の近く（親か子の部位の、管の通る所）を焼いた歩に開いた管は、焼けて固まっている。
                // 関節から離れた所（切り落とされた前腕の皮膚など）を焼いても塞がない。
                var near = ReferenceEquals(source.Part, part) ? source.Anchor : source.Child == part.Body.BodyId ? source.ChildAnchor : (Vector3?)null;
                if (near is { } at && BurnedNear(burned, at, JointSealCells * MaxCell(part.Body.Grid)))
                {
                    source.Seal = true;
                }

                continue;
            }

            if (source.Part is null ? Burned(burned, source.Organ) : ReferenceEquals(source.Part, part) && BurnedWall(burned, part.Body.Grid, _vasculature!.CellsOf(part, source.Tube)))
            {
                source.Seal = true;
            }
        }

        static bool BurnedWall(IReadOnlyList<RemovedVoxel> cells, VoxelGrid grid, IReadOnlyList<int> walls)
        {
            for (var i = 0; i < cells.Count; i++)
            {
                var at = (cells[i].LocalCenter + grid.HalfExtents) / grid.CellSize;
                if (walls.Contains(grid.Index((int)MathF.Floor(at.X), (int)MathF.Floor(at.Y), (int)MathF.Floor(at.Z))))
                {
                    return true;
                }
            }

            return false;
        }

        static bool BurnedNear(IReadOnlyList<RemovedVoxel> cells, Vector3 at, float reach)
        {
            for (var i = 0; i < cells.Count; i++)
            {
                if (Vector3.DistanceSquared(cells[i].LocalCenter, at) <= reach * reach)
                {
                    return true;
                }
            }

            return false;
        }

        static float MaxCell(VoxelGrid grid) => MathF.Max(grid.CellSize.X, MathF.Max(grid.CellSize.Y, grid.CellSize.Z));

        static bool Burned(IReadOnlyList<RemovedVoxel> cells, byte material)
        {
            for (var i = 0; i < cells.Count; i++)
            {
                if (cells[i].Material == material)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>
    /// つなぎ目を越える管の子の部位が、体から離れたか: 体から外れていて（<see cref="_detached"/>）、関節が付いている物（親の部位か、そこから骨が断たれて
    /// 分かれた破片）が、肉か骨で親の部位へつながっていない。骨だけが折れて肉でぶら下がる腕の先（肘から先）は、管も肉の中でつながっているので離れていない。
    /// </summary>
    private bool ChildSeparated(BleedSource source)
    {
        if (!_detached.Contains(source.Child))
        {
            return false;
        }

        var index = _joints.FindIndex(j => j.ChildPart == source.Child);
        if (index < 0 || _joints[index].ParentPart < 0)
        {
            return true; // 関節を受ける物が無い（関節の面ごと断たれた・ちぎれた）
        }

        var holder = _joints[index].ParentPart;
        var parent = source.Part!.Body.BodyId;
        return holder != parent && !FleshJoined(holder, parent);
    }

    /// <summary>剛体 <paramref name="a"/> と <paramref name="b"/> が、折れ目をつなぐ肉（<see cref="_fleshLinks"/>）か、つながった骨（<see cref="_welds"/>）をたどってつながっているか。</summary>
    private bool FleshJoined(int a, int b)
    {
        if (a == b)
        {
            return true;
        }

        if (_fleshLinks.Count == 0 && _welds.Count == 0)
        {
            return false;
        }

        var seen = new HashSet<int> { a };
        var queue = new Queue<int>();
        queue.Enqueue(a);
        while (queue.Count > 0)
        {
            var at = queue.Dequeue();
            foreach (var link in _fleshLinks)
            {
                if (Step(at, link.Stub, link.Fragment) is { } next && seen.Add(next))
                {
                    if (next == b)
                    {
                        return true;
                    }

                    queue.Enqueue(next);
                }
            }

            foreach (var weld in _welds)
            {
                if (Step(at, weld.Stub, weld.Fragment) is { } next && seen.Add(next))
                {
                    if (next == b)
                    {
                        return true;
                    }

                    queue.Enqueue(next);
                }
            }
        }

        return false;

        static int? Step(int at, int x, int y) => at == x ? y : at == y ? x : null;
    }

    /// <summary>つなぎ目を越える管を焼いて塞ぐのは、関節の中心からこのセルの数の内を焼いたとき（管は関節の肉の真ん中を通る。部位の太さの半分ほど）。</summary>
    private const float JointSealCells = 4f;

    private void BuildCirculation(BoxerBody body)
    {
        _circulationReady = true;
        _vasculature = Vasculature.Of(body);
        _vasculature.LooksElsewhere = body.HasBrokenOff;
        _vasculature.HeldElsewhere = (part, index) => body.MovedCellHolder(part, index) is { } piece && FleshJoined(piece.Body.BodyId, part.Body.BodyId);
        BloodVolume = TotalMass * _tuning.BloodVolumePerKg;
        var partFlow = new Dictionary<int, float>();
        var output = 0f;
        foreach (var part in body.Parts)
        {
            var flow = Vasculature.TissueFlow(part.Body.Grid, body.OriginalMaterials(part).Span);
            partFlow[part.Body.BodyId] = flow;
            output += flow;
        }

        CardiacOutput = output;
        foreach (var part in body.Parts)
        {
            if (!_vasculature.HasArtery(part))
            {
                continue;
            }

            var down = 0f;
            foreach (var id in DownstreamOf(part.Body.BodyId))
            {
                down += partFlow.GetValueOrDefault(id);
            }

            // 管ごとに別の口（左右の頸動脈・腸骨動脈）。運ぶ流れは管の割合で分ける。
            var toWorld = part.Body.GridToWorld();
            for (var tube = 0; tube < _vasculature.TubeCount(part); tube++)
            {
                var walls = _vasculature.CellsOf(part, tube);
                var middle = Vector3.Zero;
                foreach (var index in walls)
                {
                    var (x, y, z) = part.Body.Grid.Coordinates(index);
                    middle += part.Body.Grid.CellCenter(x, y, z) / walls.Count;
                }

                var (path, along) = HeartPathTo(part.Body.BodyId, Vector3.Transform(middle, toWorld));
                var elastic = ElasticShare(path, _tuning);
                _bleeds.Add(new BleedSource(part, 0, 0f, 1f, down * _vasculature.Opening(part, tube).Share, tube: tube, elastic: elastic, axis: Matrix4x4.Invert(toWorld, out var toPart) ? Vector3.TransformNormal(along, toPart) : default));
            }
        }

        // つなぎ目を越える動脈: 関節ごとに、子の側の下流を養う管（流れは子の側の下流の組織の流れ、太さは Murray の法則）。関節がちぎれて子が外れれば、
        // ここが断たれる（落ちて肘がちぎれた腕も、刀で関節を断った腕も、同じ口から出る）。
        foreach (var joint in _joints)
        {
            if (joint.ParentPart < 0 || body.PartOf(joint.ParentPart) is not { } parent || StructuralAnchor(joint) is not { } anchor
                || !Matrix4x4.Invert(parent.Body.GridToWorld(), out var toGrid))
            {
                continue;
            }

            var childAnchor = body.PartOf(joint.ChildPart) is { } childPart && Matrix4x4.Invert(childPart.Body.GridToWorld(), out var toChild)
                ? Vector3.Transform(anchor, toChild)
                : new Vector3(float.MaxValue);

            var down = 0f;
            foreach (var id in DownstreamOf(joint.ChildPart))
            {
                down += partFlow.GetValueOrDefault(id);
            }

            // 壁の性質は、この管が続く先（子の部位の動脈）と同じ: 肩で落ちた腕も、上腕の真ん中で断たれた腕も、同じ 1 本の管の口。
            var (_, heading) = HeartPathTo(joint.ParentPart, anchor);
            var wall = _bleeds.Where(s => s.Tube >= 0 && s.Part!.Body.BodyId == joint.ChildPart).Select(s => s.Elastic)
                .DefaultIfEmpty(ElasticShare(HeartPathTo(joint.ChildPart, _world.GetState(joint.ChildPart).Position).Path, _tuning)).Average();
            _bleeds.Add(new BleedSource(parent, 0, 0f, 1f, down, joint.ChildPart, Vector3.Transform(anchor, toGrid), childAnchor,
                elastic: wall, axis: Vector3.TransformNormal(heading, toGrid)));
        }

        foreach (var organ in BoxerBody.TrunkOrgans)
        {
            var (flow, share) = organ switch
            {
                BoxerAnatomy.Heart => (output, 1f),
                BoxerAnatomy.Lung => (output, _tuning.PulmonaryPressureShare),
                _ => (body.Parts.Sum(p => Vasculature.TissueFlow(p.Body.Grid, body.OriginalMaterials(p).Span, organ)), 1f),
            };
            if (flow > 0f && body.Parts.Any(p => p.Body.Grid.Initial(organ) > 0))
            {
                _bleeds.Add(new BleedSource(null, organ, LumenArea(flow), share));
            }
        }

        if (_dressedBefore)
        {
            foreach (var source in _bleeds)
            {
                source.Seal = true; // 持ち越した傷は止血してある（この後に開いた分は、ふつうに血が出る）
            }
        }
    }

    /// <summary>
    /// 心臓（胸の部位の中心）から、部位 <paramref name="part"/> の世界の点 <paramref name="to"/> までの、体の中の道のり [m] と、その点での流れの向き（世界の単位ベクトル。部位の入り口の関節から点へ）: 道のりは関節の中心をつないだ折れ線の長さ
    /// （関節から関節までは同じ剛体の中なので、姿勢によらない）。胸へつながらない部位は無限遠。
    /// </summary>
    private (float Path, Vector3 Along) HeartPathTo(int part, Vector3 to)
    {
        var from = new Dictionary<int, (float Path, Vector3 Entry)> { [Parts.Chest] = (0f, _world.GetState(Parts.Chest).Position) };
        var queue = new Queue<int>([Parts.Chest]);
        while (queue.Count > 0 && !from.ContainsKey(part))
        {
            var at = queue.Dequeue();
            foreach (var joint in _joints)
            {
                var next = joint.ParentPart == at ? joint.ChildPart : joint.ChildPart == at ? joint.ParentPart : -1;
                if (next < 0 || from.ContainsKey(next) || StructuralAnchor(joint) is not { } anchor)
                {
                    continue;
                }

                from[next] = (from[at].Path + Vector3.Distance(from[at].Entry, anchor), anchor);
                queue.Enqueue(next);
            }
        }

        if (!from.TryGetValue(part, out var found))
        {
            return (float.PositiveInfinity, Vector3.Zero);
        }

        var last = to - found.Entry;
        return (found.Path + last.Length(), last.LengthSquared() > 1e-10f ? Vector3.Normalize(last) : Vector3.Zero);
    }

    /// <summary>体の組織の安静の血の流れの和 [m³/s]（作ったときのボクセルから。調べもの・出血の断面の元）。</summary>
    public float CardiacOutput { get; private set; }

    /// <summary>安静の流れ <paramref name="flow"/> [m³/s] を通す動脈の断面 [m²]: Murray の法則（流れ ∝ 半径³）で、大動脈（<see cref="FighterTuning.AortaRadius"/>、
    /// 安静の心拍出 <see cref="FighterTuning.ReferenceCardiacOutput"/>）から縮める。</summary>
    private float LumenArea(float flow)
    {
        var radius = _tuning.AortaRadius * MathF.Cbrt(MathF.Max(0f, flow) / MathF.Max(1e-9f, _tuning.ReferenceCardiacOutput));
        return MathF.PI * radius * radius;
    }

    /// <summary>部位 <paramref name="part"/> とその下流（関節の木で心臓のある胸から遠い側）の部位。作ったときの関節で数える。</summary>
    private List<int> DownstreamOf(int part)
    {
        if (part == Parts.Chest)
        {
            return [.. _all]; // 胸の動脈は大動脈の弓と胸の大動脈: 全身を養う
        }

        var found = new List<int> { part };
        for (var i = 0; i < found.Count; i++)
        {
            foreach (var joint in _joints)
            {
                if (joint.ParentPart == found[i] && !found.Contains(joint.ChildPart))
                {
                    found.Add(joint.ChildPart);
                }
            }
        }

        return found;
    }

    /// <summary>
    /// 描画用（試合に効かない）: 今血が出ている所ごとの、傷の場所（世界の点）・外向き（部位の中心から傷へ）・出る速さ [m³/s]・その部位の速さ。
    /// 傷の場所は、その出血する所の失われたセル（動脈なら管の壁、臓器なら臓器のセル）の重心。格子が変わったときだけ数え直す。
    /// </summary>
    internal void WriteBleedOutlets(List<BleedOutlet> into)
    {
        ArgumentNullException.ThrowIfNull(into);
        if (Voxels is not { } body)
        {
            return;
        }

        // 死んだ体は、動脈に残った圧で数秒だけ出る（DrainAfterDeath）。
        var (pressure, phase, beats) = IsDead ? (MathF.Max(0f, _afterPressure), _afterPhase, _afterBeats * MathF.Max(0f, _afterPressure)) : (ArterialPressure, HeartPhase, HeartRate / 60f);
        foreach (var source in _bleeds)
        {
            var rate = IsDead ? source.Afterflow : source.Rate;
            if (rate <= 0f)
            {
                continue;
            }

            var part = source.Part ?? WoundPartOf(source, body);
            if (part is null || _detached.Contains(part.Body.BodyId))
            {
                continue;
            }

            // 動脈の傷の開きは試合の値（OpenWoundRelease）なので、数え直すのは物理の歩だけ。描画はその控えを読む（いつ描くかで試合が変わらない）。
            var local = source.Elastic > 0f ? source.Wound : WoundCentroid(source, part, body);
            var toWorld = part.Body.GridToWorld();
            var point = Vector3.Transform(local, toWorld);
            var center = Vector3.Transform(Vector3.Zero, toWorld);
            var outward = source.Opening.LengthSquared() > 1e-8f ? Vector3.TransformNormal(source.Opening, toWorld) : point - center;
            outward = outward.LengthSquared() > 1e-8f ? Vector3.Normalize(outward) : Vector3.UnitY;
            outward = Vector3.Normalize(outward + (AxisShare * Vector3.TransformNormal(source.Axis, toWorld)) + new Vector3(0f, 1e-5f, 0f));
            var state = _world.GetState(part.Body.BodyId);
            into.Add(new BleedOutlet(point, outward, rate, pressure, source.Part is not null, state.LinearVelocity, phase, beats, part, local, MathF.Sqrt(MathF.Max(0f, source.OpenArea) / MathF.PI), source.Openness, source.Release, source, MouthOf(source, part, body, local), toWorld));
        }

        foreach (var source in _bleeds)
        {
            if (source.Drain is not { Rate: > 0f } drain)
            {
                continue;
            }

            var grid = drain.Piece.Body.Grid;
            if (drain.OpeningVersion != grid.Version)
            {
                drain.Opening = OpeningDirection(grid, null, [], drain.Local, out var openness);
                drain.Openness = openness;
                drain.OpeningVersion = grid.Version;
            }

            var toWorld = drain.Piece.Body.GridToWorld();
            var point = Vector3.Transform(drain.Local, toWorld);
            var outward = drain.Opening.LengthSquared() > 1e-8f ? Vector3.Normalize(Vector3.TransformNormal(drain.Opening, toWorld)) : -Vector3.UnitY;
            var velocity = _world.GetState(drain.Piece.Body.BodyId).LinearVelocity;
            into.Add(new BleedOutlet(point, outward, drain.Rate, DrainPressure(drain), false, velocity, 0f, 0f, drain.Piece, drain.Local, MathF.Sqrt(drain.Area / MathF.PI), drain.Openness, Key: drain));
        }
    }

    /// <summary>
    /// 噴き出す向きに残る、管の中の流れの向きの割合（傷の口の向きを 1 として、描画だけ）: 断たれた管から出た血は管の向きの勢いを持っていて、傷の壁に当たって口の向きへ曲がる。
    /// 首の傷はあごに塞がれて口が下へ開くが、頸動脈の血は上へ流れているので、下へ落ちずに首の前の外側へ噴く。
    /// </summary>
    private const float AxisShare = 0.8f;

    /// <summary>口が開いてから外れた側を探す時間 [s]（つながりで分かれるのは同じ歩か数歩後。描画だけ）。</summary>
    private const float DrainSeekSeconds = 0.1f;

    /// <summary>重力の加速度 [m/s²]（外れた物の血柱の静水圧。描画だけ）。</summary>
    private const float DrainGravity = 9.81f;

    /// <summary>外れた物の口の圧（体の平均動脈圧に対する割合）: 残った血柱の静水圧 ρ g L × 残り / 初め。</summary>
    private float DrainPressure(PieceDrain drain) =>
        _tuning.BloodDensity * DrainGravity * drain.Head * (drain.Blood / MathF.Max(1e-12f, drain.Full)) / MathF.Max(1f, _tuning.MeanArterialPressure);

    /// <summary>
    /// 外れた側の口を進める（描画だけ。<see cref="PieceDrain"/>）: 口が新しく開いた出血する所の傷に接している、体から外れた物（切り落とされた部位・破片）を探し、
    /// 中の血が開いた管の口（切り株の側と同じ断面）から静水圧で流れ出るとする: 速さ = 傷の流量係数 × 断面 × √(2 g L) × 残り / 初め。
    /// 体の血の量（<see cref="BloodLost"/>）には数えない（外れた物の血は外れた時に体の外にある）。
    /// </summary>
    private void DrainPieces(BoxerBody body, float dt)
    {
        foreach (var source in _bleeds)
        {
            if (source.Part is null)
            {
                continue;
            }

            if (source.Child >= 0 && !ChildSeparated(source))
            {
                source.Drain = null; // 生え直してつながった（Rebud）: 外れた側はもう無い
                source.DrainSought = 0f;
                continue;
            }

            if (source.Drain is null && (source.Rate > 0f || source.Afterflow > 0f) && source.DrainSought < DrainSeekSeconds)
            {
                source.DrainSought += dt;
                source.Drain = FindDrain(source, body);
            }

            if (source.Drain is { } drain)
            {
                drain.Rate = drain.Blood > 1e-3f * drain.Full
                    ? _tuning.WoundDischarge * drain.Area * MathF.Sqrt(2f * DrainGravity * drain.Head) * (drain.Blood / drain.Full)
                    : 0f;
                drain.Blood = MathF.Max(0f, drain.Blood - (drain.Rate * dt));
            }
            else if (source.Rate <= 0f && source.Afterflow <= 0f)
            {
                source.DrainSought = 0f; // 傷が閉じていれば、次に開いた時に探し直す
            }
        }
    }

    /// <summary>出血する所 <paramref name="source"/> の傷の口に、セル 2 つ分より近い外れた物（いちばん近いもの）と、その物の局所の口の場所。</summary>
    private PieceDrain? FindDrain(BleedSource source, BoxerBody body)
    {
        var part = source.Part!;
        var wound = Vector3.Transform(WoundCentroid(source, part, body), part.Body.GridToWorld());
        VoxelPart? best = null;
        var bestLocal = Vector3.Zero;
        var bestGap = float.MaxValue;
        void Consider(VoxelPart piece)
        {
            var grid = piece.Body.Grid;
            if (grid.FilledCount == 0 || !Matrix4x4.Invert(piece.Body.GridToWorld(), out var toGrid))
            {
                return;
            }

            var local = Vector3.Transform(wound, toGrid);
            var h = grid.HalfExtents;
            var outside = Vector3.Max(Vector3.Abs(local) - h, Vector3.Zero).Length();
            var reach = 2f * MathF.Max(grid.CellSize.X, MathF.Max(grid.CellSize.Y, grid.CellSize.Z));
            if (outside <= reach && outside < bestGap)
            {
                best = piece;
                bestGap = outside;
                bestLocal = Vector3.Clamp(local, -h, h);
            }
        }

        foreach (var fragment in body.Fragments)
        {
            Consider(fragment);
        }

        foreach (var layer in body.Parts)
        {
            if (_detached.Contains(layer.Body.BodyId))
            {
                Consider(layer);
            }
        }

        if (best is null)
        {
            return null;
        }

        var g = best.Body.Grid;
        var head = 2f * MathF.Max(g.HalfExtents.X, MathF.Max(g.HalfExtents.Y, g.HalfExtents.Z)); // 血柱の高さ: 外れた物のいちばん長い辺
        var blood = _world.GetMass(best.Body.BodyId) * _tuning.BloodVolumePerKg;
        return new PieceDrain(best, bestLocal, blood, MathF.Max(source.OpenArea, 0f), head);
    }

    /// <summary>部位（剛体の番号）ごとの、今の出血の速さ [m³/s]（番組の記録・調べもの用。読むだけ）。</summary>
    internal Dictionary<int, float> BleedingByPart()
    {
        var rates = new Dictionary<int, float>();
        if (Voxels is { } body)
        {
            foreach (var source in _bleeds)
            {
                if (source.Rate > 0f && (source.Part ?? WoundPartOf(source, body)) is { } part)
                {
                    rates[part.Body.BodyId] = rates.GetValueOrDefault(part.Body.BodyId) + source.Rate;
                }
            }
        }

        return rates;
    }

    /// <summary>臓器の出血が、どの部位の傷から出ているか（その臓器を失った量のいちばん多い部位）。</summary>
    private static VoxelPart? WoundPartOf(BleedSource source, BoxerBody body)
    {
        VoxelPart? best = null;
        var most = 0;
        foreach (var part in body.Parts)
        {
            var grid = part.Body.Grid;
            var lost = grid.Initial(source.Organ) - grid.Remaining(source.Organ);
            if (lost > most)
            {
                most = lost;
                best = part;
            }
        }

        return best;
    }

    private static void CountLost(VoxelGrid grid, ReadOnlySpan<byte> original, int index, ref Vector3 sum, ref int n)
    {
        var dims = grid.Dimensions;
        var x = index % dims.X;
        var y = index / dims.X % dims.Y;
        var z = index / (dims.X * dims.Y);
        if (grid.At(x, y, z) != original[index])
        {
            sum += grid.CellCenter(x, y, z);
            n++;
        }
    }

    /// <summary>出血する所の失われたセルの重心（格子の局所）。格子の版が変わるまでは前の答えを使う。</summary>
    private Vector3 WoundCentroid(BleedSource source, VoxelPart part, BoxerBody body)
    {
        var grid = part.Body.Grid;
        var over = part.Kind == BodyPartKind.Head ? body.Face?.Body.Grid : null; // 頭の外側の肉は顔の層にある
        var version = (grid.Version, over?.Version ?? 0);
        if (source.WoundVersion == version && ReferenceEquals(source.WoundPart, part))
        {
            return source.Wound;
        }

        var original = body.OriginalMaterials(part);
        var sum = Vector3.Zero;
        var n = 0;
        if (source.Child >= 0)
        {
            sum = source.Anchor; // つなぎ目を越える管の口は関節の中心
            n = 1;
        }
        else if (source.Part is not null)
        {
            foreach (var index in _vasculature!.CellsOf(part, source.Tube))
            {
                if (_vasculature.Lost(part, index))
                {
                    CountLost(grid, original.Span, index, ref sum, ref n); // 肉でつながった破片へ移って残っている壁は傷でない
                }
            }
        }
        else
        {
            var span = original.Span;
            for (var i = 0; i < span.Length; i++)
            {
                if (span[i] == source.Organ)
                {
                    CountLost(grid, span, i, ref sum, ref n);
                }
            }
        }

        if (n == 0 && source.Hole > 0f && source.Tube >= 0)
        {
            // 弾の穴だけで、失ったセルが無い: 口は管の壁の真ん中（格子の中心ではない）。
            foreach (var index in _vasculature!.CellsOf(part, source.Tube))
            {
                var (x, y, z) = grid.Coordinates(index);
                sum += grid.CellCenter(x, y, z);
                n++;
            }
        }

        source.Wound = n > 0 ? sum / n : Vector3.Zero;
        var openness = 0f;
        source.Opening = n > 0 ? OpeningDirection(grid, over, NeighboursOf(part, body), source.Wound, out openness) : Vector3.Zero;
        source.Openness = openness;
        source.WoundVersion = version;
        source.WoundPart = part;
        return source.Wound;
    }

    /// <summary>傷を見る範囲（セルの数）。傷の口がこの内側で外へ開いていれば、血はその向きへ出る。</summary>
    private const int OpeningReach = 5;

    /// <summary>
    /// 傷の口の向き（描画用）と開き（弾性の壁の動脈の出血の速さにも効く: <see cref="OpenWoundRelease"/>）: 傷の重心の周り <see cref="OpeningReach"/> セルの中の、空いたセル（格子の外を含む）の重心への向き。
    /// 血は体の中を通らず、傷が外へ開いている側へ出る。周りが埋まっていて読めなければゼロ（呼ぶ側は部位の中心からの向きで代える）。
    /// </summary>
    private static Vector3 OpeningDirection(VoxelGrid grid, VoxelGrid? over, List<(VoxelGrid Grid, Matrix4x4 FromPart)> neighbours, Vector3 center, out float openness)
    {
        var (w, h, d) = grid.Dimensions;
        var size = grid.CellSize;
        var flesh = new Flesh(grid, over, neighbours);
        var cx = (int)MathF.Round(((center.X + grid.HalfExtents.X) / size.X) - 0.5f);
        var cy = (int)MathF.Round(((center.Y + grid.HalfExtents.Y) / size.Y) - 0.5f);
        var cz = (int)MathF.Round(((center.Z + grid.HalfExtents.Z) / size.Z) - 0.5f);
        var sum = Vector3.Zero;
        for (var z = cz - OpeningReach; z <= cz + OpeningReach; z++)
        {
            for (var y = cy - OpeningReach; y <= cy + OpeningReach; y++)
            {
                for (var x = cx - OpeningReach; x <= cx + OpeningReach; x++)
                {
                    var inside = x >= 0 && y >= 0 && z >= 0 && x < w && y < h && z < d;
                    if (inside && flesh.Solid(x, y, z))
                    {
                        continue;
                    }

                    var dx = x - cx;
                    var dy = y - cy;
                    var dz = z - cz;
                    if ((dx * dx) + (dy * dy) + (dz * dz) <= OpeningReach * OpeningReach)
                    {
                        var offset = new Vector3(dx * size.X, dy * size.Y, dz * size.Z);
                        sum += offset;
                    }
                }
            }
        }

        // 出口の開き: 傷の重心から 26 方向へ視線を飛ばし、固いセルに遮られずに外（格子の外か OpeningReach セル先まで空き）へ抜ける方向の割合。
        // 埋まった傷（内側の臓器の穴）は 0、細い通り道は少数の方向だけ、大きく開いた傷は大半の方向が抜ける。抜ける方向の和が口の向き。
        var clear = 0;
        var clearSum = Vector3.Zero;
        for (var dz = -1; dz <= 1; dz++)
        {
            for (var dy = -1; dy <= 1; dy++)
            {
                for (var dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dy == 0 && dz == 0)
                    {
                        continue;
                    }

                    var direction = Vector3.Normalize(new Vector3(dx, dy, dz));
                    var free = true;
                    for (var t = 1; t <= OpeningReach && free; t++)
                    {
                        var x = (int)MathF.Round(cx + (direction.X * t));
                        var y = (int)MathF.Round(cy + (direction.Y * t));
                        var z = (int)MathF.Round(cz + (direction.Z * t));
                        var outside = x < 0 || y < 0 || z < 0 || x >= w || y >= h || z >= d;
                        if (outside && neighbours.Count == 0)
                        {
                            break; // 格子の外へ抜けた
                        }

                        free = !(outside ? flesh.Neighbour(x, y, z) : flesh.Solid(x, y, z) || flesh.Neighbour(x, y, z));
                    }

                    if (free)
                    {
                        clear++;
                        clearSum += new Vector3(dx * size.X, dy * size.Y, dz * size.Z);
                    }
                }
            }
        }

        openness = Math.Clamp(clear / (26f * OpenFullShare), 0f, 1f);
        if (clearSum.LengthSquared() > 1e-10f)
        {
            return Vector3.Normalize(clearSum);
        }

        return sum.LengthSquared() > 1e-10f ? Vector3.Normalize(sum) : Vector3.Zero;
    }

    /// <summary>
    /// 傷の周りの肉: 部位の格子（頭なら重ねた顔の層も）と、関節でつながった隣の部位。格子の外のセルの所を、隣の部位の肉が埋めているか
    /// （首の下は胸・上腕の付け根の先は胸: 格子の端は体の外ではない）まで見る。
    /// </summary>
    private readonly record struct Flesh(VoxelGrid Grid, VoxelGrid? Over, List<(VoxelGrid Grid, Matrix4x4 FromPart)> Neighbours)
    {
        public bool Solid(int x, int y, int z) => Grid.At(x, y, z) != 0 || (Over is not null && Covered(Over, x, y, z));

        public bool Neighbour(int x, int y, int z)
        {
            var local = (new Vector3(x + 0.5f, y + 0.5f, z + 0.5f) * Grid.CellSize) - Grid.HalfExtents;
            foreach (var (other, fromPart) in Neighbours)
            {
                var at = (Vector3.Transform(local, fromPart) + other.HalfExtents) / other.CellSize;
                var (ox, oy, oz) = ((int)MathF.Floor(at.X), (int)MathF.Floor(at.Y), (int)MathF.Floor(at.Z));
                var (ow, oh, od) = other.Dimensions;
                if (ox >= 0 && oy >= 0 && oz >= 0 && ox < ow && oy < oh && oz < od && other.At(ox, oy, oz) != 0)
                {
                    return true;
                }
            }

            return false;
        }

        public bool Filled(int x, int y, int z)
        {
            var (w, h, d) = Grid.Dimensions;
            return (x >= 0 && y >= 0 && z >= 0 && x < w && y < h && z < d && Solid(x, y, z)) || Neighbour(x, y, z);
        }
    }

    /// <summary>描画用の傷の口の形（<see cref="WoundMouth"/>）。格子か管の口の場所が変わったときだけ数え直す。試合の値（<c>Opening</c>・<c>Openness</c>）には触れない。</summary>
    private WoundMouth MouthOf(BleedSource source, VoxelPart part, BoxerBody body, Vector3 local)
    {
        var grid = part.Body.Grid;
        var over = part.Kind == BodyPartKind.Head ? body.Face?.Body.Grid : null;
        var version = (grid.Version, over?.Version ?? 0);
        if (source.Mouth is not { } mouth || source.MouthVersion != version || source.MouthAt != local || !ReferenceEquals(source.MouthPart, part))
        {
            var flesh = new Flesh(grid, over, NeighboursOf(part, body));
            mouth = WoundMouth.Of(((local + grid.HalfExtents) / grid.CellSize) - new Vector3(0.5f), grid.CellSize, OpeningReach, source.Axis, flesh.Filled);
            (source.Mouth, source.MouthVersion, source.MouthAt, source.MouthPart) = (mouth, version, local, part);
        }

        return mouth;
    }

    /// <summary>部位 <paramref name="part"/> に関節でつながっている（体から外れていない）隣の部位・破片の格子と、この部位の局所から隣の局所への変換。</summary>
    private List<(VoxelGrid Grid, Matrix4x4 FromPart)> NeighboursOf(VoxelPart part, BoxerBody body)
    {
        var id = part.Body.BodyId;
        var toWorld = part.Body.GridToWorld();
        var found = new List<(VoxelGrid, Matrix4x4)>();
        foreach (var joint in _joints)
        {
            var other = joint.ParentPart == id ? joint.ChildPart : joint.ChildPart == id ? joint.ParentPart : -1;
            if (other < 0 || _detached.Contains(other))
            {
                continue;
            }

            foreach (var layer in body.Layers.Concat(body.Fragments))
            {
                if (layer.Body.BodyId == other && Matrix4x4.Invert(layer.Body.GridToWorld(), out var toOther))
                {
                    found.Add((layer.Body.Grid, toWorld * toOther));
                }
            }
        }

        return found;
    }

    /// <summary>頭の格子のセルの所を、重ねた顔の層 <paramref name="over"/>（同じ箱を <see cref="FaceLayer.Subdivision"/> 倍に細かく切った格子）の肉が半分以上埋めているか。</summary>
    private static bool Covered(VoxelGrid over, int x, int y, int z)
    {
        const int sub = FaceLayer.Subdivision;
        var (w, h, d) = over.Dimensions;
        var filled = 0;
        for (var i = 0; i < sub * sub * sub; i++)
        {
            var (fx, fy, fz) = ((x * sub) + (i % sub), (y * sub) + (i / sub % sub), (z * sub) + (i / (sub * sub)));
            filled += fx < w && fy < h && fz < d && over.At(fx, fy, fz) != 0 ? 1 : 0;
        }

        return 2 * filled >= sub * sub * sub;
    }

    /// <summary>出口の開きが 1 になる、抜ける方向の割合（26 方向のうちこれだけ抜ければ全開）。</summary>
    private const float OpenFullShare = 0.35f;

    /// <summary>調べもの用: 出血する所ごとの名前・今の速さ [m³/s]・開いた断面 [m²]・塞がった断面 [m²]。</summary>
    internal IEnumerable<(string Name, float Rate, float Open, float Plug, float Elastic, float Release)> BleedSources()
    {
        if (Voxels is not { } body)
        {
            yield break;
        }

        foreach (var s in _bleeds)
        {
            var name = s.Part is { } p ? (s.Child >= 0 ? $"{p.Kind}#{p.Body.BodyId}>{s.Child}" : $"{p.Kind}#{p.Body.BodyId}{(_vasculature!.TubeCount(p) > 1 ? $"/{s.Tube}" : "")}") : BoxerAnatomy.Palette[s.Organ].Name;
            yield return (name, s.Rate, OpenAreaOf(s, body), s.Plug, s.Elastic, s.Release);
        }
    }
}

/// <summary>描画用の、血が出ている 1 か所（<see cref="Fighter.WriteBleedOutlets"/>）。<c>Release</c> は縮まず外へ開いた口の倍率、<c>Key</c> は歩をまたいで同じ口を指す物（他の口が増減しても、筋の続きを取り違えない）、<c>Mouth</c> は裂けた口の形（無ければ丸い 1 つの穴）。</summary>
internal readonly record struct BleedOutlet(Vector3 Point, Vector3 Outward, float Rate, float Pressure, bool Artery, Vector3 PartVelocity, float HeartPhase, float BeatsPerSecond, VoxelPart Part, Vector3 LocalWound, float MouthRadius, float Openness, float Release = 1f, object? Key = null, WoundMouth? Mouth = null, Matrix4x4 ToWorld = default);

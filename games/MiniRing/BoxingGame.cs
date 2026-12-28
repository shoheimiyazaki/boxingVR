using MiniRing.Body;
using System.Globalization;
using System.Numerics;
using Aigis.Physics;
using Aigis.Player;
using Aigis.Render;
using Aigis.Foundation.Voxels;
using Aigis.Physics.Voxels;
using Aigis.Render.Voxels;
using MiniRing.Audio;
using MiniRing.Crowd;
using MiniRing.LowPoly;
using MiniRing.Voxels;

namespace MiniRing;

/// <summary>ホストから毎ステップ渡される入力: プレイヤーの指令と、ラウンドのやり直し要求。</summary>
public readonly record struct BoxingInput(FighterCommand Player, bool ResetRequested = false, FighterCommand? Blue = null);

/// <summary>ラウンドごとに操作元を作る（引数はそのラウンドの乱数の種）。</summary>
public delegate IFighterControl ControlFactory(int roundSeed);

/// <summary>
/// 両コーナーの操作元。<paramref name="Cpu"/> は CPU 側（<see cref="Bots.BotCatalog"/> の名前やスタイルからも作れる）。
/// <paramref name="Player"/> を渡すとプレイヤー側もボットになり、<see cref="BoxingInput.Player"/> は無視される
/// （ボット同士の対戦。どちらもサブステップごとに読むので条件は対等）。
/// <paramref name="CpuStyleJson"/> は CPU のスタイルそのもの（リプレイに書き、後で <c>champion</c> が変わっても同じ相手で再生するため）。
/// </summary>
/// <para><paramref name="CpuWeapon"/> / <paramref name="PlayerWeapon"/> を渡すと、その側はラウンドの初めから右手のグローブを外し、
/// その武器を握って立つ（<see cref="Fighter.Wield"/>）。</para>
/// <para><paramref name="PlayerWear"/>（赤コーナー）/ <paramref name="CpuWear"/>（青コーナー）は、武器を握っていない手にはめる物
/// （<see cref="Weapons.HandWear"/>: グローブ・素手・メリケンサック・カタール・籠手。既定はグローブ）。<paramref name="VoxelGloves"/> が false なら
/// どちらの手にも何もはめず、これまでの拳（前腕の箱の当たりと、運動エネルギーで掘る近道。§8）で打つ（比べもの用）。</para>
/// <para><paramref name="Ring"/> はリングの大きさと始めの立ち位置。null なら、ドリル・調べものの場（両方が武器を握る試合は <see cref="RingLayout.DrillWeapons"/>、
/// それ以外は <see cref="RingLayout.DrillBoxing"/>。中央から）。試合のホストは <see cref="StartingAtCorners"/> で標準のリング（人の大きさで 7.3 m）・コーナーからにする。</para>
/// <para><paramref name="PlayerLook"/> / <paramref name="CpuLook"/> は名簿のキャラクター（<see cref="Characters.FighterCharacter"/>）の顔そのもの（肌・髪・瞳・髪型・眉・ひげ・顔の部位）。
/// null なら従来どおり名前（<see cref="PlayerName"/> / <see cref="CpuName"/>）から決めた顔。<paramref name="PlayerLabel"/> / <paramref name="CpuLabel"/> は
/// 画面（得点・状態・実況）に出す名前（null なら YOU / CPU や RED / BLUE）。</para>
/// <para><paramref name="PlayerStyle"/> は赤（プレイヤー側）のスタイル（名簿のキャラクターなら教育を重ねた解決済みの全体。<see cref="Characters.FighterCharacter.Resolve(string)"/>）。
/// 人が操る赤の意図の解釈（技の選び方・倒れた相手への攻めの好み）に渡す。赤がボットなら <paramref name="RedBotStyle"/> が同じ物を持つ。null ならスタイルを持たない赤（既定の拳か空手）。
/// 名前（<paramref name="PlayerName"/> / <paramref name="CpuName"/>）で <see cref="Bots.BotCatalog"/> を引き直さない: 解決したスタイルをこの値・<paramref name="CpuStyleJson"/> で通す。</para>
/// <para><paramref name="BreakActions"/>（既定 true）は、ラウンドの間の休みに選手が動作（水を飲む・汗を拭く・電話・深呼吸…、<see cref="Break.BreakRoutine"/>）をするか。false なら休みはコーナーで構えを下げて立つだけ。
/// <paramref name="BreakSource"/> は休みの入力元の差し替え（種と選手から作る。null なら <see cref="Break.BreakRoutine"/>。null を返すとその選手は動作をしない）。
/// 試合の始め・終わりの動作（<see cref="MatchRules.IntroSeconds"/>・<see cref="MatchRules.EndSeconds"/>）も同じ <see cref="BreakActions"/> で切り替わるが、<paramref name="BreakSource"/> は休みの間だけに使う。始めと終わりは <paramref name="EmoteSource"/>（場面も渡す。null なら既定の <see cref="Break.BreakRoutine"/>。調べもの・テスト用）で差し替える。
/// <paramref name="SettleSeconds"/>（既定 0）は、世界を作った直後に両者を構えさせて回す助走の長さ [s]（映像の始めで T 字の姿勢を映さないため。試合の時計は進めない）。</para>
/// <para><paramref name="Teams"/> は席ごとのチームの番号（赤・青・追加の席の順。null なら全員が敵）。味方は狙わず、最後に残ったチームの勝ち（当たりは味方にも同じ物理で当たる）。</para>
/// <para><paramref name="Others"/> はバトルロイヤルの追加の席（3 人目から。<see cref="RoyaleEntrant"/>。どれもボット）。null か空なら 2 人の試合（docs/plans/VFC_ROYALE_PLAN.md）。</para>
/// <para><paramref name="Referee"/> はレフェリーがいるか（既定はいる）。いないときもダウンは数える（10 カウントで K.O.）が、数えている間の攻撃も打撃に数え、立ち直った後の一呼吸も無い（ゲームの決まり。2026-11-16、ユーザーの指定）。</para>
/// <para><paramref name="Training"/> は練習の場面（サンドバッグ。docs/plans/BOXER_TRAINING_PLAN.md）。null（既定）なら練習の物は置かず、試合の世界はそのまま。</para>
/// <para><paramref name="Venue"/> は会場（リングの後に置く静的な部品。docs/plans/STAGES_PLAN.md）。null（既定）なら部品の無い今までの部屋とリング（<see cref="Venues.Venue.DefaultId"/> と同じ試合）。</para>
public sealed record BoxingCorners(string CpuName, ControlFactory Cpu, ControlFactory? Player = null, string? CpuStyleJson = null,
    Weapons.WeaponKind? CpuWeapon = null, Weapons.WeaponKind? PlayerWeapon = null, bool CpuTwoHanded = false, bool PlayerTwoHanded = false, bool VoxelGloves = true,
    Weapons.HandWear PlayerWear = Weapons.HandWear.Glove, Weapons.HandWear CpuWear = Weapons.HandWear.Glove,
    string? PlayerName = null, RingLayout? Ring = null, BodyBuild? PlayerBody = null, BodyBuild? CpuBody = null,
    FaceParts? PlayerFace = null, FaceParts? CpuFace = null, bool ExternalBlue = false, Bots.BotStyle? RedBotStyle = null, bool UseWeaponBots = false,
    bool Referee = true, Voxels.FaceLook? PlayerLook = null, Voxels.FaceLook? CpuLook = null, string? PlayerLabel = null, string? CpuLabel = null,
    Bots.BotStyle? PlayerStyle = null, Bots.WeaponStyle? PlayerWeaponStyle = null, Bots.WeaponStyle? CpuWeaponStyle = null,
    bool BreakActions = true, Func<int, Fighter, Break.IBreakSource?>? BreakSource = null, float SettleSeconds = 0f,
    Voxels.FaceSpec? PlayerFaceSpec = null, Voxels.FaceSpec? CpuFaceSpec = null, bool PlayerWeaponFloats = false,
    IReadOnlyList<RoyaleEntrant>? Others = null, IReadOnlyList<int>? Teams = null, Training.TrainingScene? Training = null,
    Func<IFighterControl, bool, IFighterControl>? Mind = null, string? PlayerScript = null, string? CpuScript = null,
    IReadOnlyDictionary<string, double>? PlayerMindParams = null, IReadOnlyDictionary<string, double>? CpuMindParams = null,
    Venues.Venue? Venue = null, Func<int, Fighter, Break.BreakScene, Break.IBreakSource?>? EmoteSource = null)
{
    /// <summary>席の数（赤・青 ＋ バトルロイヤルの追加の席 <see cref="Others"/>）。</summary>
    public int Seats => 2 + (Others?.Count ?? 0);

    /// <summary>
    /// 席ごとのファイターのパッケージの印（名簿のキャラから組んだ試合。リプレイの見出しに残す: <see cref="Characters.FighterPackageRef"/>）。
    /// 試合の計算は読まない（印だけ）。キャラから組んでいない試合は null。
    /// </summary>
    public IReadOnlyList<Characters.FighterPackageRef>? Packages { get; init; }

    /// <summary>
    /// 赤の操作元 <see cref="Player"/> が <see cref="Bots.BotCatalog.Bot"/>（このスタイル）で作るボットのとき、そのスタイル（解決済みの全体）。
    /// 試合の計算は読まない（記録だけが読む: <see cref="RedBotStyle"/> を持たないボット同士の試合 = 名簿のリーグ・ファイターキットを、記録から同じ操作元で作り直すため）。
    /// </summary>
    public Bots.BotStyle? RedControlStyle { get; init; }

    /// <summary>
    /// 青の操作元 <see cref="Cpu"/> が <see cref="Bots.BotCatalog.Bot"/>（このスタイル）で作るボットで、<see cref="CpuStyleJson"/> を持たないときのそのスタイル。
    /// 試合の計算は読まない（<see cref="CpuStyleJson"/> は休みの動作・倒れた相手への攻めの好みに効くので、持たせると試合が変わる。記録だけのために別に持つ）。
    /// </summary>
    public Bots.BotStyle? CpuControlStyle { get; init; }

    /// <summary>両者が着ける防具（剣道: docs/KENDO.md）。体の外側の層の材質を替えるので、試合の形。既定は無し（トランクスと靴）。</summary>
    public Voxels.ArmorKind Armor { get; init; }

    /// <summary>前の試合から持ち越す赤の欠損（勝ち抜きの大会。<see cref="Voxels.BodyWounds"/>）。無ければ無傷の体。試合の記録（.mrrep）はまだ持てない。</summary>
    public Voxels.BodyWounds? PlayerWounds { get; init; }

    /// <summary>前の試合から持ち越す青の欠損。</summary>
    public Voxels.BodyWounds? CpuWounds { get; init; }

    /// <summary>席 <paramref name="seat"/> のチーム（<see cref="Teams"/> が無ければ席ごとに別のチーム = 全員が敵）。</summary>
    public int TeamOf(int seat) => Teams is { } teams && seat >= 0 && seat < teams.Count ? teams[seat] : seat;

    /// <summary>席 <paramref name="seat"/> の服とグローブを赤にするか（チームの番号の偶奇。チームが無ければ席の偶奇: 赤 0・青 1）。</summary>
    public bool RedKit(int seat) => TeamOf(seat) % 2 == 0;

    /// <summary>CPU 側のスタイル（<see cref="CpuStyleJson"/> を読んだもの。解決済みの全体）。スタイルを持たない CPU（legacy・外の入力）は null。</summary>
    public Bots.BotStyle? CpuStyle => CpuStyleJson is { } json ? Bots.BotStyle.FromJson(json) : null;

    /// <summary>ゲームの既定の CPU。</summary>
    public static BoxingCorners Default => Bots.BotCatalog.Corners(Bots.BotCatalog.DefaultCpu);

    /// <summary>
    /// 同じ試合を、両者のコーナーから始める形（2026-11-18、ユーザーの指定「試合の開始はコーナーから」）。試合のホスト（デスクトップ・VR・動画・テレビ中継）が使う。
    /// リングを <see cref="Ring"/> に書くので、記録（<see cref="Replay.ReplayMatchSettings"/>）にも残り、再生は同じ所から始まる。
    /// </summary>
    public BoxingCorners StartingAtCorners() => Ring is { Court: not null } ? this /* 白線の試合場はコーナーが無く、開始線から */ : this with { Ring = (Ring ?? (BothArmed ? RingLayout.Weapons : RingLayout.Boxing)).AtCorners() };

    private bool BothArmed => CpuWeapon is not null && PlayerWeapon is not null;

    /// <summary>この試合のリング。</summary>
    public RingLayout Layout => (Ring ?? (BothArmed ? RingLayout.DrillWeapons : RingLayout.DrillBoxing)).Validated();
}

/// <summary>
/// 試合本体（ホスト非依存）: リング・2 体のファイター・CPU・判定・ラウンド進行・描画データ。
/// デスクトップは Aigis の <see cref="GameHost"/> から、VR は OpenXR ホストから同じ <see cref="Step"/> を呼ぶ。
/// <para>物理は内部で約 240Hz にサブステップする（60cm の小さな体を 60Hz・1 サブステップで回すと
/// サーボが発散しやすい／Aigis 調査メモ）。ホストの dt は 60Hz でも 90Hz でもよい。</para>
/// <para>勝敗: 意識が尽きたら KO、倒れて 10 秒立てなければ KO（脚を壊されて立てない場合も）、リングから落ちたら負け。</para>
/// </summary>
public sealed partial class BoxingGame : IGame<BoxingInput>
{
    /// <summary>調べもの用（スレッドごと）: 試合の決まり（<see cref="MatchRules.LimbBendStrengthScale"/>）が無いとき、腕・脚の骨の曲げ強さに掛ける倍率（0 以下は 1）。骨折の頻度の測定（FractureRateProbe）。</summary>
    [ThreadStatic]
    internal static float LimbBendProbeScale;

    /// <summary>10 カウントの長さ [s]（試合の時間。人形の単位の 10 s を実物大の時間へ ×√L）。数える数は <see cref="CountNumbers"/>、1 つの間は <see cref="CountInterval"/>。</summary>
    public const float CountSeconds = 16.78f;

    /// <summary>ダウンで数える数（10 カウント）。</summary>
    public const int CountNumbers = 10;

    /// <summary>カウントの 1 つの間 [s]（試合の時間。<see cref="CountSeconds"/> / <see cref="CountNumbers"/>）。</summary>
    public const float CountInterval = CountSeconds / CountNumbers;

    /// <summary>
    /// 倒れたまま体がまったく動かない（<see cref="Fighter.StillTime"/>）のがこの秒数続いたら、10 カウントを待たずにその場で K.O.
    /// （審判が試合を止める）。意識が少しでもあれば起き上がろうとする試みで体が動く（試みの間隔 <see cref="FighterTuning.StirPeriodSlow"/> より長い）ので、
    /// 止まるのは死んだ・完全に意識を失ったときだけ。ルールの値（物理量ではない。試合の時間なので実物大の時間: 人形の 4 s × √L）。
    /// </summary>
    public const float StillKoSeconds = 6.714f;
    /// <summary>物理のサブステップの速さ [Hz]。ホストの dt をこの速さの刻みに割る（既定は <see cref="DefaultSubstepRate"/> = 240）。試合ごとに変えられる（簡素化の測定用: 120・180）。ホストの dt がこの刻みの整数倍のときだけ割り切れる。記録の見出しには入らないので、既定以外で撮った記録は既定では再現しない。</summary>
    public float SubstepRate { get; set; } = DefaultSubstepRate;

    /// <summary><see cref="SubstepRate"/> の既定（240 Hz）。簡素化の測定が試合を作る前に変える。
    /// 非同期の流れごとに持つ（<see cref="System.Threading.AsyncLocal{T}"/>）: 変えたコードと、その後に始めたスレッド・タスクだけに効き、並行して走っている別の試合・テストには漏れない。</summary>
    public static float DefaultSubstepRate
    {
        get => _defaultSubstepRate.Value ?? 240f;
        set => _defaultSubstepRate.Value = value;
    }

    private static readonly System.Threading.AsyncLocal<float?> _defaultSubstepRate = new();

    private const float RoundResetDelay = 5.874f;

    /// <summary>
    /// ラウンドの作り直し（<see cref="StartRound"/>。ボクセルの体の生成で 80 ms ほど物理が止まる）を隠す暗転の長さ [s]: 作り直しの前の最後のこれだけの間に画面が暗くなり、
    /// 作り直した後のこれだけの間に明ける。止まっている間は最後の写し（ほぼ真っ暗）が描かれるので、止まりが見えない。描画だけで、試合の計算には入らない（<see cref="RoundFade"/>）。
    /// </summary>
    public const float RoundFadeSeconds = 0.3f;
    private const float RehitCooldown = 0.3021f;
    private const float MinimumDamage = 1f;

    /// <summary>拳に乗った質量のうち、物理の接触では伝わらない体の分を相手へ押し込む割合（反発を含めた運動量の受け渡し）。</summary>
    private const float KnockbackTransfer = 0.6f;

    /// <summary>1 発で相手の全身に与える速度変化の上限 [m/s]（吹き飛ばしすぎない）。</summary>
    private const float MaxKnockbackSpeed = 1.007f;

    private static readonly Hand[] Hands = [Hand.Left, Hand.Right];

    private readonly FighterTuning _tuning;
    private readonly BoxerModel _model;
    private readonly int _seed;
    /// <summary>
    /// 体の形（ローポリのモデル）は不変なので、同じ体格の試合どうしで共有する。ボクセルの「形の内側」の判定もモデルごとに
    /// 1 度で済む（試合を作るたびに作り直すと 1 試合 0.6 秒かかり、対戦場やテストで何百試合も作ると効く）。
    /// </summary>
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<(HumanoidRagdoll.HalfExtents, int), BoxerModel> Models = new();

    private readonly List<HitEvent> _recentHits = [];
    private readonly List<VoxelChip> _chips = [];
    private readonly List<VoxelChunk> _chunks = [];
    private readonly List<VoxelCutFace> _cutFaces = [];
    private readonly WoundGlow _wounds = new();
    private readonly BloodSpill _blood = new(); // 傷口の血と床の染み（描画だけ）
    private readonly VoxelDebris _debris = new(capacity: 9000);
    private readonly ImpactEffects _impacts = new();
    private readonly List<ShatterEvent> _recentShatters = [];
    private readonly List<DebrisLanding> _recentLandings = [];
    private readonly List<SwingEvent> _recentSwings = [];
    private readonly List<GrazeEvent> _recentGrazes = [];
    private readonly List<SeverEvent> _recentSevers = [];
    private readonly Dictionary<(Fighter, Hand), bool> _grazeArmed = [];
    private readonly Dictionary<(Fighter, Hand), (Vector3 Velocity, bool Armed)> _swing = [];
    private readonly Random _fx;
    private readonly Dictionary<(Fighter, Hand), Vector3> _preStepGloveVelocity = [];
    /// <summary>両者の体の部位の、この物理の歩の前の状態（打たれた点の速度から当たる速さを相対速度で出す: <see cref="PunchMechanics.ClosingSpeed"/>）。</summary>
    private readonly Dictionary<int, BodyState> _preStepBodies = [];
    private readonly Dictionary<(Fighter, Hand), float> _hitCooldown = [];

    /// <summary>試合の物理の時計 [s]（サブステップの和。決定的）。</summary>
    private float _time;

    /// <summary>相手に掴まれていた最後の時刻（投げの見出し用）。</summary>
    private readonly Dictionary<Fighter, float> _heldAt = [];

    /// <summary>前の歩で立っていたか（投げの見出し用）。</summary>
    private readonly Dictionary<Fighter, bool> _wasStanding = [];

    /// <summary>離された後、この時間 [s] 以内に倒れたら投げとみなす（見出しと記録だけ。物理は分けない）。</summary>
    public const float ThrowWindow = 1.343f;

    /// <summary>投げが決まった（掴んでいた側, 倒れた側）。見出し・ドリルの記録用。</summary>
    public event Action<Fighter, Fighter>? Thrown;
    /// <summary>蹴りの打ち直しまでの間（脚ごと。拳の <see cref="_hitCooldown"/> と同じ長さ）。</summary>
    private readonly Dictionary<(Fighter, Hand), float> _kickCooldown = [];
    private readonly Dictionary<(Fighter, Hand), float> _elbowCooldown = [];
    private readonly List<PrimitiveInstance> _renderInstances = [];
    private readonly List<DebugLine> _renderLines = [];
    private readonly List<VoxelVolumeDraw> _renderVoxels = [];
    private readonly List<ParticleInstance> _renderParticles = [];
    private float _lookTime;
    private PhysicsWorld _world = null!;
    private Fighter[] _fighters = [];
    private Ring _ring = null!;
    private readonly BoxingCorners _corners;
    private IFighterControl _cpuControl = null!;
    private IFighterControl? _playerControl;
    private float _roundOverTimer;
    private string _roundMessage = "";
    private float _messageTimer;
    private int _round;

    /// <summary>作り直した後の、暗転の明けの残り [s]（<see cref="RoundFade"/>。描画だけの値で、試合の計算にも <see cref="StateChecksum"/> にも入らない）。</summary>
    private float _roundFadeIn;

    /// <summary>
    /// ラウンドの作り直しを隠す暗転の濃さ（0 = 透明、1 = 真っ暗）。ラウンドが終わって作り直すまでの最後の <see cref="RoundFadeSeconds"/> で 0 → 1、作り直した後の
    /// <see cref="RoundFadeSeconds"/> で 1 → 0。最初のラウンドは暗くしない。ホストが画面の上に黒を重ねる（<see cref="FadeHud"/>）。
    /// </summary>
    public float RoundFade
    {
        get
        {
            var fadeOut = RoundOver && _roundOverTimer < RoundFadeSeconds ? 1f - (_roundOverTimer / RoundFadeSeconds) : 0f;
            return MathF.Max(fadeOut, _roundFadeIn / RoundFadeSeconds);
        }
    }

    /// <param name="tuning">体の調整値。</param>
    /// <param name="seed">試合の種。</param>
    /// <param name="corners">両コーナーの操作元。</param>
    /// <param name="rules">テレビ中継の試合の決まり（<see cref="MatchRules"/>）。null なら従来どおり。</param>
    /// <param name="mood">会場の雰囲気（照明と画面の仕上げ。描画だけで試合に響かない）。null なら今の明るい部屋。</param>
    public BoxingGame(FighterTuning? tuning = null, int seed = 1, BoxingCorners? corners = null, MatchRules? rules = null, ArenaMood? mood = null)
    {
        if (rules is not null && (!float.IsFinite(rules.ConcussionSpinScale) || rules.ConcussionSpinScale <= 0f
            || !float.IsFinite(rules.LimbBendStrengthScale) || rules.LimbBendStrengthScale <= 0f))
        {
            throw new ArgumentOutOfRangeException(nameof(rules), "Impact response scales must be finite and positive.");
        }

        Rules = rules;
        Mood = mood ?? ArenaMood.Default;
        _tuning = tuning ?? FighterTuning.Default;
        _corners = corners ?? BoxingCorners.Default;
        if (_corners.Seats > 2 && _corners.Referee)
        {
            // ダウンの数え（レフェリー・10 カウント）は 2 人の決まり。バトルロイヤルは VFC の決まり（レフェリーなし）で回す。
            throw new ArgumentException("バトルロイヤル（3 人以上）はレフェリーなし（Referee = false）で作ってください。", nameof(corners));
        }

        if (_corners.Teams is { } teams && (teams.Count != _corners.Seats || teams.Any(t => t < 0)))
        {
            throw new ArgumentException($"チームの番号は席の数（{_corners.Seats}）だけ、0 以上で書いてください。", nameof(corners));
        }

        Layout = _corners.Layout;
        _blood.Place(Layout.Center, Layout.Size, RingSurfaceHeight);
        _lighting = ArenaLook.Lighting(Display.Point(Layout.Center), Display.Length(Layout.Size), Display.Length(RingSurfaceHeight), mood); // 部屋の照明は表示の空間
        _screenFinish = mood is null || mood == ArenaMood.Default ? ArenaLook.ScreenFinish : ArenaLook.ScreenFinishFor(mood);
        _fx = new Random(seed ^ 0x5eed);
        _model = Models.GetOrAdd((_tuning.HalfExtents, _tuning.ModelSubdivisions), key => BoxerModel.Build(key.Item1, key.Item2));
        _seed = seed;
        StartRound();
        if (_corners.SettleSeconds > 0f)
        {
            Settle(_corners.SettleSeconds);
        }
    }

    /// <summary>会場の雰囲気（描画だけ。窓の外の空の明るさにも使う）。</summary>
    public ArenaMood Mood { get; }

    public PhysicsWorld World => _world;

    /// <summary>CPU の乱数の種（リプレイで同じ試合を作り直すため）。</summary>
    public int Seed => _seed;

    /// <summary>ファイターの調整値（リプレイで同じ試合を作り直すため）。</summary>
    public FighterTuning Tuning => _tuning;

    /// <summary>CPU 側のボットの名前（リプレイで同じ相手を作り直すため）。</summary>
    public string CpuName => _corners.CpuName;

    /// <summary>CPU 側のボットのスタイル（JSON）。legacy や外から渡した操作元なら null。</summary>
    public string? CpuStyleJson => _corners.CpuStyleJson;

    internal BoxingCorners InitialCorners => _corners;

    /// <summary>この試合の会場（null は部品の無い今までの部屋とリング）。</summary>
    public Venues.Venue? Venue => _corners.Venue;

    /// <summary>このラウンドの CPU 側の操作元。</summary>
    public IFighterControl CpuControl => _cpuControl;

    /// <summary>このラウンドのプレイヤー側の操作元（ボット同士のときだけ。人が操作するときは null）。</summary>
    public IFighterControl? PlayerControl => _playerControl;

    /// <summary>今のラウンド番号（1 から）。</summary>
    public int Round => _round;
    public Ring Ring => _ring;

    /// <summary>会場の部品の見た目（物理の空間、<see cref="Venues.Venue.Pieces"/> と同じ順。会場が無ければ空）。ラウンドごとに作り直す。</summary>
    public IReadOnlyList<PrimitiveInstance> VenueVisuals { get; private set; } = [];

    /// <summary>練習の場面（<see cref="BoxingCorners.Training"/>）のサンドバッグ。試合では null（世界に何も足さない）。</summary>
    public Training.HeavyBag? Bag { get; private set; }
    public Fighter Player { get; private set; } = null!;
    public Fighter Cpu { get; private set; } = null!;

    /// <summary>見た目の体（打撃でへこむローポリ）。ファイターと同じくラウンドごとに新品。</summary>
    public BoxerSkin PlayerSkin { get; private set; } = null!;
    public BoxerSkin CpuSkin { get; private set; } = null!;

    /// <summary>この試合で使っている体のメッシュ（部位ごとの変形前の形）。</summary>
    public BoxerModel Model => _model;

    public BoxerSkin SkinOf(Fighter fighter) => fighter == Player ? PlayerSkin
        : fighter == Cpu ? CpuSkin
        : Array.IndexOf(_others, fighter) is var k and >= 0 ? _otherSkins[k]
        : IsBystander(fighter) ? CrowdSkinOf(fighter) // 会場の NPC（選手に打たれる・物に当たる）
        : throw new ArgumentException($"この試合のファイターではありません: {fighter?.Name}", nameof(fighter));
    public int PlayerWins { get; private set; }
    public int CpuWins { get; private set; }
    public bool RoundOver => _roundOverTimer > 0f;
    public string Message => _messageTimer > 0f ? _roundMessage : "";

    /// <summary>直近のヒット（HUD 表示用。次のヒットまで残る）。</summary>
    public HitEvent? LastHit { get; private set; }

    /// <summary>直近の <see cref="Step"/> で発生したヒット（ホストの効果音・ハプティクス用）。</summary>
    public IReadOnlyList<HitEvent> RecentHits => _recentHits;

    /// <summary>直近の <see cref="Step"/> で砕けたボクセルの列（1 発に 1 つ。ホストの砕ける音用）。</summary>
    public IReadOnlyList<ShatterEvent> RecentShatters => _recentShatters;

    /// <summary>直近の <see cref="Step"/> で床に落ちた（跳ねた）破片（ホストの落下音用）。</summary>
    public IReadOnlyList<DebrisLanding> RecentLandings => _recentLandings;

    /// <summary>直前の <see cref="Step"/> で振り抜かれた拳（風切り音）。</summary>
    public IReadOnlyList<SwingEvent> RecentSwings => _recentSwings;

    /// <summary>直近の <see cref="Step"/> で、拳が相手の体をかすめた（皮膚に触れる・ぎりぎりで外れた）瞬間（音のため。試合には響かない）。</summary>
    public IReadOnlyList<GrazeEvent> RecentGrazes => _recentGrazes;

    /// <summary>直近の <see cref="Step"/> で、骨が断たれて部位が切り離された瞬間（音のため）。</summary>
    public IReadOnlyList<SeverEvent> RecentSevers => _recentSevers;

    private bool HasTwoNamedCorners => _corners.ExternalBlue || _corners.RedBotStyle is not null;
    public string RedLabel => _corners.PlayerLabel ?? (HasTwoNamedCorners ? "RED" : "YOU");
    public string BlueLabel => _corners.CpuLabel ?? (HasTwoNamedCorners ? "BLUE" : "CPU");

    public string StatusLine => string.Create(CultureInfo.InvariantCulture,
        $"Round {_round}  {RedLabel} {ScoredAgainst(Cpu):0} - {BlueLabel} {ScoredAgainst(Player):0} damage  ({PlayerWins}-{CpuWins})");

    public bool IsOver => false;

    /// <summary>リングを指定しない拳の試合（ドリルの場 <see cref="RingLayout.DrillBoxing"/>）のリングの中心。この試合のリングは <see cref="Layout"/>。</summary>
    public static Vector3 RingCenter => RingLayout.DrillBoxing.Center;

    /// <summary>リングを指定しない拳の試合（ドリルの場 <see cref="RingLayout.DrillBoxing"/>）のリングの 1 辺 [m]。この試合のリングは <see cref="Layout"/>。</summary>
    public static float RingSize => RingLayout.DrillBoxing.Size;

    public const float RingSurfaceHeight = 2.113f;

    /// <summary>この試合のリング（大きさと始めの間）。</summary>
    public RingLayout Layout { get; }

    private readonly SceneLighting _lighting;
    private readonly PostProcessSettings _screenFinish;

    public void Step(BoxingInput input, float dt)
    {
        if (_settling)
        {
            SettleStep(dt);
            return;
        }

        RecentBell = _startBellPending ? RoundBell.Start : RoundBell.None;
        _startBellPending = false;
        _roundFadeIn = MathF.Max(0f, _roundFadeIn - dt);
        _recentOfficialCalls.Clear();
        _recentHits.Clear();
        _recentCuts.Clear();
        WeaponHits.Clear();
        SelfWeaponHits.Clear();
        SelfTouches.Clear();
        SiteHits.Clear();
        _recentShatters.Clear();
        _structureSounds.Clear();
        _recentLandings.Clear();
        _recentSwings.Clear();
        _recentGrazes.Clear();
        _recentSevers.Clear();
        _plasmaBurns.Clear();
        _plasmaClashes.Clear();
        _shots.Clear();
        _firearmEvents.Clear();
        _bulletHits.Clear();
        RecentSupplies.Clear();
        RecentRegrowths.Clear();
        RecentFirstAid.Clear();
        _recentEliminations.Clear();
        BrokenBones.Clear();
        foreach (var fighter in Fighters)
        {
            fighter.BeginStepObservations();
        }

        _recentContacts.Clear();
        _recentContactBodies.Clear();
        QuietContacts(dt);
        if (input.ResetRequested)
        {
            StartRound();
            return;
        }

        // 1/80 s（0.75 倍速の 1 歩）× 240 が浮動小数で 3.0000002 になり 4 つに割らないよう、わずかに切り下げてから切り上げる。
        var substeps = Math.Max(1, (int)MathF.Ceiling((dt * SubstepRate) - 1e-3f));
        var sub = dt / substeps;
        for (var i = 0; i < substeps; i++)
        {
            Substep(input.Player, input.Blue, sub);
        }

        var postStart = StepProfile.Begin();
        _messageTimer = MathF.Max(0f, _messageTimer - dt);
        var debrisStart = StepProfile.Begin();
        StepGimmickEffects(dt);
        _debris.Step(dt, _recentLandings);
        StepProfile.End(StepProfile.Slot.PostDebris, debrisStart);
        _impacts.Step(dt);
        var woundsStart = StepProfile.Begin();
        var glowStart = StepProfile.Begin();
        _wounds.Step(dt);
        StepAttire(dt);
        StepFlags(dt);
        StepProfile.End(StepProfile.Slot.BloodGlow, glowStart);
        _blood.Step(_fighters, WeaponHits, dt);
        StepProfile.End(StepProfile.Slot.PostWounds, woundsStart);
        _lookTime += dt;
        var swingsStart = StepProfile.Begin();
        DetectSwings();
        StepProfile.End(StepProfile.Slot.PostSwings, swingsStart);
        var roundStart = StepProfile.Begin();
        UpdateRound(dt);
        StepProfile.End(StepProfile.Slot.PostRound, roundStart);
        StepProfile.End(StepProfile.Slot.PostStep, postStart);
    }

    /// <summary>
    /// グローブの速さが <see cref="SwingSound.MinSpeed"/> を超えて、いちばん速くなった（減り始めた）フレームを 1 回の振りとして出す。
    /// 速さがその半分を下回ったら次の振りを待つ。音のためだけで、試合（物理・記録）には響かない。
    /// </summary>
    private void DetectSwings()
    {
        foreach (var fighter in _fighters)
        {
            var opponent = TargetOf(fighter);
            foreach (var hand in Hands)
            {
                var velocity = fighter.GloveVelocity(hand);
                var speed = velocity.Length();
                // 最初は「止まるまで待つ」: 試合開始の構えに入る揺れを振りと数えない。
                var (previous, armed) = _swing.GetValueOrDefault((fighter, hand), (Vector3.Zero, false));
                var previousSpeed = previous.Length();
                var toOpponent = Vector3.Normalize(opponent.HeadPosition - fighter.GloveCenter(hand));
                // 相手へ向かう振りだけ（引き戻しは鳴らさない）。
                if (armed && previousSpeed >= SwingSound.MinSpeed && speed < previousSpeed && Vector3.Dot(previous, toOpponent) > 0.5f * previousSpeed)
                {
                    _recentSwings.Add(new SwingEvent(fighter.GloveCenter(hand), previousSpeed));
                    armed = false;
                }

                _swing[(fighter, hand)] = (velocity, armed || speed < 0.5f * SwingSound.MinSpeed);
            }
        }
    }

    /// <summary>
    /// （サブステップごとに調べる: 拳は 1 歩で数 cm 進むので、歩ごとでは 11 mm のすき間を飛び越えてしまう。）
    /// 拳が相手の頭・胴・腰の表面から <see cref="GrazeGap"/> 以内を速く（<see cref="GrazeMinSpeed"/> 以上）通り、打撃に数えられなかった
    /// （当たらなかった・触れただけ）とき、1 回の振りにつき 1 回、かすった音を出す。拳が速さの半分を下回ったら次を待つ。音のためだけ。
    /// </summary>
    private void DetectGrazes()
    {
        if (Resting || RoundOver || Holding)
        {
            return; // 休み・決着の後・ダウンの後の一呼吸は数えない
        }

        foreach (var fighter in _fighters)
        {
            var opponent = TargetOf(fighter);
            foreach (var hand in Hands)
            {
                if (fighter.ArmSevered(hand))
                {
                    continue;
                }

                var glove = fighter.GloveCenter(hand);
                var speed = fighter.GloveVelocity(hand).Length();
                var armed = _grazeArmed.GetValueOrDefault((fighter, hand), true);
                if (armed && speed >= GrazeMinSpeed && _hitCooldown.GetValueOrDefault((fighter, hand)) <= 0f)
                {
                    var gap = MathF.Min(opponent.DistanceToPart(opponent.Parts.Head, glove),
                        MathF.Min(opponent.DistanceToPart(opponent.Parts.Chest, glove), opponent.DistanceToPart(opponent.Parts.Pelvis, glove))) - fighter.GloveRadius;
                    if (gap < GrazeGap)
                    {
                        _recentGrazes.Add(new GrazeEvent(glove, speed));
                        armed = false;
                    }
                }

                _grazeArmed[(fighter, hand)] = armed || speed < 0.5f * GrazeMinSpeed;
            }
        }
    }

    /// <summary>かすったとみなす、拳の表面と相手の体の表面のすき間 [m]（約 11 mm: 皮膚 1 層ほど）。音のためだけ。</summary>
    private const float GrazeGap = 0.01127f;

    /// <summary>かすった音を出す拳の速さ [m/s]（振りの音 SwingSound.MinSpeed より少し下: 押し合いでは鳴らさない）。</summary>
    private const float GrazeMinSpeed = 1.678f;

    private void Substep(in FighterCommand playerCommand, FighterCommand? blue, float dt)
    {
        _time += dt;
        var controlStart = StepProfile.Begin();
        ChooseRivals(dt); // バトルロイヤル: 誰を狙うか（2 人の試合では何もしない）
        var perceptionStart = StepProfile.Begin();
        UpdatePerception(dt);
        StepProfile.End(StepProfile.Slot.Perception, perceptionStart);
        if (!Counting)
        {
            _neutralCorners.Clear();
        }

        var live = false; // 入力元が試合を動かしている歩（休み・ダウンの数え・一呼吸の間ではない）

        if (_stagePose is { } stage)
        {
            // 試合の前の場面のための影の試合（StepStage）: ボットも入力も読まず、構えて立つ指令だけ。
            Drive(Player, Cpu, StageCommand(Player, Cpu, stage), dt);
            Drive(Cpu, Player, StageCommand(Cpu, Player, stage), dt);
            foreach (var other in _others)
            {
                Drive(other, TargetOf(other), HoldCommand(other, TargetOf(other)), dt); // 追加の席はその場で構える（試合の前の場面は 2 人の作り）
            }
        }
        else if (_settling)
        {
            // 生成直後の姿勢（腕を真横に広げた形）を映さないための助走: 両者その場で構えるだけ。試合の時計・打撃・入力元の読みは進めない。
            Drive(Player, TargetOf(Player), SettleCommand(Player, TargetOf(Player), dt), dt);
            Drive(Cpu, TargetOf(Cpu), SettleCommand(Cpu, TargetOf(Cpu), dt), dt);
            foreach (var other in _others)
            {
                Drive(other, TargetOf(other), SettleCommand(other, TargetOf(other), dt), dt);
            }
        }
        else if (InReset)
        {
            // 一本・反則の後の「やめ」（BoxingGame.Points.cs）: 開始線へ歩いて戻り、構え直す。入力元は読まない。
            Drive(Player, Cpu, ResetCommand(Player, Cpu), dt);
            Drive(Cpu, Player, ResetCommand(Cpu, Player), dt);
            _resumeHold = 0f;
        }
        else if (Resting)
        {
            // ラウンドの間（と試合の後）: 自分のコーナーへ歩いて戻り、ガードを下げて休む。入力元（ボット・プレイヤー）は読まない。
            // 休みの間（試合の後は除く）は、休みの入力元（水を飲む・汗を拭く…の目標の経路）が休みの構えへ重ねる。
            // バトルロイヤルで脱落した体は休みにも歩かない（その場で構える指令。体は物理のまま）。
            Drive(Player, TargetOf(Player), IsRoyale && !InPlay(Player) ? HoldCommand(Player, TargetOf(Player)) : BreakCommand(Player, TargetOf(Player), dt), dt);
            Drive(Cpu, TargetOf(Cpu), IsRoyale && !InPlay(Cpu) ? HoldCommand(Cpu, TargetOf(Cpu)) : BreakCommand(Cpu, TargetOf(Cpu), dt), dt);
            foreach (var other in _others)
            {
                Drive(other, TargetOf(other), InPlay(other) ? BreakCommand(other, TargetOf(other), dt) : HoldCommand(other, TargetOf(other)), dt);
            }

            _resumeHold = 0f; // 休みに入ったら一呼吸は持ち越さない（次のラウンドはゴングで始まる）
        }
        else if (Counting)
        {
            // ダウンを数えている間（レフェリーのいる試合）: 倒れた側はその場で立ち、立っている側はニュートラルコーナーで待つ。入力元は読まない。
            Drive(Player, TargetOf(Player), DownCommand(Player, TargetOf(Player)), dt);
            Drive(Cpu, TargetOf(Cpu), DownCommand(Cpu, TargetOf(Cpu)), dt);
            foreach (var other in _others)
            {
                Drive(other, TargetOf(other), DownCommand(other, TargetOf(other)), dt);
            }
        }
        else if (Holding)
        {
            // ダウンから立ち直った直後の一呼吸（審判が構えを確かめてから試合を戻す）: 両者その場で構えて向き合う。打撃は数えない。
            Drive(Player, TargetOf(Player), HoldCommand(Player, TargetOf(Player)), dt);
            Drive(Cpu, TargetOf(Cpu), HoldCommand(Cpu, TargetOf(Cpu)), dt);
            foreach (var other in _others)
            {
                Drive(other, TargetOf(other), HoldCommand(other, TargetOf(other)), dt);
            }

            _resumeHold = MathF.Max(0f, _resumeHold - dt);
            if (!Holding)
            {
                ShowMessage("BOX!", 0.8f);
            }
        }
        else
        {
            live = true;
            EndBreakActions();
            var readStart = StepProfile.Begin();
            // バトルロイヤルで脱落した人（死んだ体）は入力元を読まず、その場で構える指令（体は物理のまま）。2 人の試合は今までどおり読む。
            var cpuCommand = IsRoyale && !InPlay(Cpu) ? HoldCommand(Cpu, TargetOf(Cpu))
                : _corners.ExternalBlue ? blue.GetValueOrDefault() : Swat(Cpu, _cpuControl.Read(ArmedSense(Cpu, TargetOf(Cpu)), dt), dt);
            var playerRead = IsRoyale && !InPlay(Player) ? HoldCommand(Player, TargetOf(Player))
                : _playerControl?.Read(ArmedSense(Player, TargetOf(Player)), dt) is { } playerBot ? Swat(Player, playerBot, dt) : playerCommand;
            if (_otherCommands.Length != _others.Length)
            {
                _otherCommands = new FighterCommand[_others.Length];
            }

            for (var k = 0; k < _others.Length; k++)
            {
                var other = _others[k];
                _otherCommands[k] = InPlay(other) && _otherControls[k] is { } control
                    ? Swat(other, control.Read(ArmedSense(other, TargetOf(other)), dt), dt)
                    : HoldCommand(other, TargetOf(other));
            }

            StepProfile.End(StepProfile.Slot.BotRead, readStart);
            Drive(Player, TargetOf(Player), playerRead, dt);
            Drive(Cpu, TargetOf(Cpu), cpuCommand, dt);
            for (var k = 0; k < _others.Length; k++)
            {
                Drive(_others[k], TargetOf(_others[k]), _otherCommands[k], dt);
            }
        }

        DriveCrowd(dt); // 会場の NPC（試合の決まりに入らない: 休み・ダウンの間も自分の頭で動く）
        DriveOfficial(dt); // 主審（いなければ何もしない）
        var tailStart = StepProfile.Begin();
        foreach (var fighter in Fighters)
        {
            foreach (var part in fighter.AllParts)
            {
                _preStepBodies[part] = _world.GetState(part);
            }

            foreach (var hand in Hands)
            {
                _preStepGloveVelocity[(fighter, hand)] = fighter.GloveVelocity(hand);
                _hitCooldown[(fighter, hand)] = MathF.Max(0f, _hitCooldown.GetValueOrDefault((fighter, hand)) - dt);
                _kickCooldown[(fighter, hand)] = MathF.Max(0f, _kickCooldown.GetValueOrDefault((fighter, hand)) - dt);
                _elbowCooldown[(fighter, hand)] = MathF.Max(0f, _elbowCooldown.GetValueOrDefault((fighter, hand)) - dt);
            }
        }

        FilterKickPairs();
        FilterElbowPairs();
        StepProfile.End(StepProfile.Slot.ControlTail, tailStart);
        StepProfile.End(StepProfile.Slot.Control, controlStart);
        var preStart = StepProfile.Begin();
        UpdateFloatingWeapons(dt);
        RememberBeforeStep();
        CoolWeapons(dt);
        RememberCanvasVelocities();
        UpdateCarriedLoads();
        AdvanceGimmicks(dt);
        StepProfile.End(StepProfile.Slot.PreBepu, preStart);
        var bepuStart = StepProfile.Begin();
        _world.Step(dt);
        StepProfile.End(StepProfile.Slot.Bepu, bepuStart);
        if (_stagePose is not null)
        {
            return; // 影の試合（StepStage）は打撃を数えない（映像のための立ち姿だけ）
        }

        ResolveBelts(dt);
        foreach (var gimmick in _gimmicks)
        {
            gimmick.AfterStep();
        }

        var canvasStart = StepProfile.Begin();
        DetectCanvasImpacts(dt);
        StepProfile.End(StepProfile.Slot.CanvasImpacts, canvasStart);
        var hitsStart = StepProfile.Begin();
        DetectHits();
        StepProfile.End(StepProfile.Slot.FistHits, hitsStart);
        ResolveWeapons();
        ResolveSiteBlows();
        ResolvePlasma(dt);
        ResolveFirearms(dt);
        SplitDisconnectedWeapons();
        SettleThings(dt);
        ResolveKicks();
        var elbowStart = StepProfile.Begin();
        ResolveElbows();
        StepProfile.End(StepProfile.Slot.LimbContacts, elbowStart);
        foreach (var gimmick in _gimmicks)
        {
            gimmick.AfterContacts(); // 当たりの全部（武器・蹴り・肘）が物を動かした後
        }

        ListenToSite(dt);
        var splitStart = StepProfile.Begin();
        foreach (var fighter in Fighters)
        {
            // 見えている物質のつながりが切れた所で体を分ける（docs/VOXEL_DAMAGE.md「つながりで分かれる体」）。体に残らなかった臓器は失ったものとして数える。
            if (fighter.SplitDisconnected() && !fighter.IsDead && fighter.Voxels?.DeathCause() is { } cause)
            {
                fighter.Die(cause);
            }
        }

        foreach (var fighter in Fighters)
        {
            TearJoints(fighter, dt);
        }

        StepProfile.End(StepProfile.Slot.FighterSplit, splitStart);
        var afterStart = StepProfile.Begin();
        DetectGrazes();
        WatchRecoveries();
        CountMatchClock(live && !RoundOver, dt);
        StepProfile.End(StepProfile.Slot.After, afterStart);
    }

    private readonly List<int> _tornScratch = [];

    /// <summary>
    /// 腕の関節（肩・肘）をつなぐ肉が、関節の拘束が引く力に耐えきれなければちぎれて、先が落ちる
    /// （<see cref="Fighter.FindTornJoints"/>・<see cref="Voxels.BoxerBody.BreakJointTorn"/>。骨の断ち・折れと同じ <see cref="BreakBone"/> の後始末）。
    /// </summary>
    private void TearJoints(Fighter fighter, float dt)
    {
        fighter.FindTornJoints(dt, _tornScratch);
        for (var i = 0; i < _tornScratch.Count; i++)
        {
            var limb = fighter.ChildOf(_tornScratch[i]);
            if (fighter.TearJoint(_tornScratch[i], out var at) is { } torn)
            {
                BreakBone(fighter, torn, 1f, "joint-torn");
            }
            else if (!fighter.Owns(limb))
            {
                _recentSevers.Add(new SeverEvent(at, 1f, fighter, limb)); // 肩: 骨の切れ目は無いが、腕が落ちたことは同じに知らせる
                ShowMessage("ARM OFF!", 1.2f);
            }
        }
    }

    /// <summary>
    /// ダウンから立ち直って構えた後、試合を戻すまでの一呼吸 [s]（審判の判断の値: 2026-11-13、ユーザーの指定「ワンテンポ入れてから再開」）。
    /// 人形の 0.75 倍速の動画で 1.6 秒ほど（人形の単位で 1.2 s、実物大の時間で 2.01 s）: 立ち直った体が構えを取り直し、見ている人が「戻った」と分かる間。
    /// </summary>
    public const float ResumePause = 2.014f;

    /// <summary>ダウンから立ち直った後の一呼吸の残り [s]（<see cref="ResumePause"/>）。</summary>
    private float _resumeHold;

    /// <summary>前の物理の歩で、ダウン（審判が数えていた）だった両者。</summary>
    private readonly HashSet<Fighter> _wasCounted = [];

    /// <summary>このラウンドに取られたダウンの数（<see cref="MatchRules.KnockdownLimit"/> 用。ラウンドの始まりに 0 へ戻す）。</summary>
    private readonly Dictionary<Fighter, int> _roundKnockdowns = [];

    /// <summary>このラウンドに <paramref name="fighter"/> が取られたダウンの数（ダウンを数える団体で、休み・試合の後を除く）。</summary>
    public int RoundKnockdowns(Fighter fighter) => _roundKnockdowns.GetValueOrDefault(fighter);

    /// <summary>
    /// 相手の体への打撃を数えてよいか（ゲームの決まり。物理は同じ）。立っている相手には常に数える。倒れている相手（起き上がり中を含む）は、
    /// 審判が「やめ」をかけている間（<see cref="InReset"/>）は誰にも数えない。
    /// レフェリーがいれば数えない（ダウンはカウントで決着）、いなければ数える（<see cref="BoxingCorners.Referee"/>。技の種類では分けない）。
    /// </summary>
    private bool MayStrike(Fighter victim) => !InReset && (victim.State == FighterState.Standing || !Refereed);

    /// <summary>ダウンを数えるか（<see cref="MatchRules.CountsDowns"/>。<see cref="Rules"/> が無ければ数える）。数えないなら 10 カウント・動かないままの K.O. で決着せず、一呼吸も無い。</summary>
    public bool CountsDowns => VenueCounts && !Lawless && (Rules?.CountsDowns ?? true);

    /// <summary>会場が数えを認めるか（<see cref="Venues.Venue.Count"/>）。偽なら、倒れた体の 10 カウント・動かないままの K.O.・意識を失ったままの K.O. で決着しない。</summary>
    private bool VenueCounts => _corners.Venue?.Count ?? true;

    /// <summary>レフェリーがいるか（いなければ数えている間も攻撃でき、立ち直った後の一呼吸も無い）。</summary>
    public bool Referee => Refereed;

    /// <summary>試合を一呼吸止めているか（ダウンから立ち直った直後）。打撃は数えず、両者その場で構える。</summary>
    public bool Holding => _settling || (_resumeHold > 0f && !Resting && !RoundOver);

    /// <summary>
    /// レフェリーがダウンを数えているか（どちらかが <see cref="Fighter.IsKnockedDown"/>）。数えている間は審判の指示で動く（<see cref="DownCommand"/>）。
    /// レフェリーのいない試合では数えていても入力元のまま（倒れた相手を攻めてよい）。
    /// </summary>
    public bool Counting => Refereed && !Resting && !RoundOver && AnyKnockedDown();

    /// <summary>ダウンの数えから立ち直った（立って構えた）ファイターがいたら、試合を <see cref="ResumePause"/> だけ止める。</summary>
    private void WatchRecoveries()
    {
        foreach (var fighter in _fighters)
        {
            if (Refereed && CountsDowns && _wasCounted.Contains(fighter) && fighter.State == FighterState.Standing && !Resting)
            {
                _resumeHold = ResumePause;
            }

            if (fighter.IsKnockedDown)
            {
                if (_wasCounted.Add(fighter))
                {
                    if (CountsDowns && !Resting)
                    {
                        _roundKnockdowns[fighter] = RoundKnockdowns(fighter) + 1; // 新しいダウン（立っていた → 倒れた）。3 ノックダウン制（KnockdownLimit）が数える
                    }

                    // 取られたダウンを試合を通して数える（戦略の層の点の差 MatchSense.DownLead。読むだけ）。
                    _downs[SeatOf(fighter)]++;
                }
            }
            else
            {
                _wasCounted.Remove(fighter);
            }
        }
    }

    /// <summary>一呼吸の間の構え: その場に立って（歩かない）相手を向き、いつものガードの位置に両手を置く。</summary>
    private static FighterCommand HoldCommand(Fighter self, Fighter opponent) =>
        new(Vector3.Zero, opponent.ChestPosition - self.ChestPosition,
            new HandCommand(AiControl.Guard(Hand.Left, self.ArmReach), false),
            new HandCommand(AiControl.Guard(Hand.Right, self.ArmReach), false));

    private void Drive(Fighter self, Fighter opponent, in FighterCommand command, float dt)
    {
        var driveStart = StepProfile.Begin();
        foreach (var hand in Hands)
        {
            if (command.For(hand).LetGo)
            {
                // もう一方の手も同じ歩に放すなら、2 本とも放す（従来どおり）。そうでなければ、残った手が片手で持つ。
                LetGo(self, hand, command.For(hand == Hand.Left ? Hand.Right : Hand.Left).LetGo);
            }
            else if (command.For(hand).Grip)
            {
                TryGraspWeapon(self, hand);
            }

            self.UpdateGrab(hand, command.For(hand).Grip, opponent);
            if (self.IsHolding(hand) && SeatOf(self) >= 0) // 会場の NPC が掴んで倒しても、選手の投げの見出しにしない
            {
                _heldAt[opponent] = _time;
            }
        }

        // 掴まれている間か離された直後に倒れた: 投げ（見出しだけ。倒れたかどうかは物理と審判の読みで決まる）。
        // 会場の NPC の番では見ない（倒れた瞬間を NPC が先に読むと、選手の投げの見出しが出ない）。
        if (SeatOf(self) >= 0)
        {
            var wasUp = _wasStanding.GetValueOrDefault(opponent, true);
            _wasStanding[opponent] = opponent.State == FighterState.Standing;
            if (wasUp && opponent.State != FighterState.Standing && _heldAt.TryGetValue(opponent, out var held) && _time - held <= ThrowWindow)
            {
                ShowMessage(self == Player ? "THROW!" : "THROWN!", 1f);
                Thrown?.Invoke(self, opponent);
            }
        }

        BareFreeHands(self);
        foreach (var hand in Hands)
        {
            if (!self.ArmSevered(hand)) // 力の抜けた手（切れた腕の先にはめた拳）は指令で指を動かさない
            {
                GloveOf(self, hand)?.SetHandShape(command.For(hand).Shape, dt);
            }
        }

        self.ApplyControl(Brace(self, command), dt);
        NoteFirearmCommand(self, command.Firearm);
        SyncGripHands(self); // 握り・放し・滑らせが決まった後の手の所へ、握る拳の格子を
        StepProfile.End(StepProfile.Slot.DriveFighter, driveStart);
    }

    /// <summary>
    /// 手 <paramref name="hand"/> が握っている武器を放す（<see cref="HandCommand.LetGo"/>）。利き手なら、添えていた手も放す（その手も同じ歩に
    /// 放すとき。そうでなければ添えていた手がそのまま片手で持つ）。添えていた手なら、利き手は片手で持つ。はめた物（グローブ）は外さない。
    /// </summary>
    internal void LetGo(Fighter self, Hand hand, bool otherLetsGoToo)
    {
        if (self.WearsGlove(hand) || !self.Wields(hand))
        {
            return;
        }

        if (self.WieldedBody(hand) is not null)
        {
            if (otherLetsGoToo)
            {
                self.Unwield(hand);
            }
            else
            {
                self.UnwieldKeepingSupport(hand);
                FollowPromotedHand(self, hand == Hand.Left ? Hand.Right : Hand.Left);
            }
        }
        else
        {
            self.LetGoSupport(hand);
        }
    }

    /// <summary>
    /// 利き手が放して、添えていた手 <paramref name="hand"/> が片手で持つことになった武器の「握る手」を、その手に移す。移さないと
    /// その武器を握っている人が分からなくなり（<see cref="HolderOf"/> が元の手を見る）、残った手の放す・自分の武器の見え方が効かない
    /// （2026-11-25、VR で「左手で持っている物を落とせない」）。
    /// </summary>
    private void FollowPromotedHand(Fighter self, Hand hand)
    {
        if (self.WieldedBody(hand) is not { } body)
        {
            return;
        }

        foreach (var (weapon, holder) in _wielders)
        {
            if (holder == self && weapon.Body.BodyId == body)
            {
                _wieldHand[weapon] = hand;
            }
        }
    }

    /// <summary>
    /// 何も握っていない・はめていない手（武器を放した・握っていた武器を失った）に、ボクセルの素手の拳をはめる: 拳の打撃はいつも、はめた物と
    /// 相手の体のボクセル同士の接触（圧力のモデル）で起きる（古い、運動エネルギーで掘る拳に戻さない）。拳の試合では両手ともグローブなので何もしない。
    /// 切れた・折れた腕の手（武器を握っていた手が、腕が切れた後に武器を放した）も同じ素手の拳: 破片の先にぶら下がる力の抜けた手にはめる
    /// （腕が切れる前からはめていた物と同じつなぎ。2026-12-16、切られた腕の先に古い球の拳が残っていた不具合）。
    /// 拳は放したその歩にはめる。放した瞬間の拳の所には柄があるので、重なっている自分の物とは、離れるまで当てない（<see cref="KeepApartUntilClear"/>）。
    /// </summary>
    private void BareFreeHands(Fighter self)
    {
        if (!_corners.VoxelGloves)
        {
            return;
        }

        ReleaseClearedPairs();
        TakeBackLooseWear(self);
        foreach (var hand in Hands)
        {
            if (self.ArmSevered(hand) && !self.FistCovered(hand) && !HandTissueOnItem(self, hand))
            {
                KeepApartUntilClear(self, BareDeadHand(self, hand));
            }
        }

        foreach (var hand in Hands)
        {
            // 生きた手は、持っていた武器の格子の箱から離れてからはめる（master と同じ。2026-12-18 の統合: 枝 claude/severed-fist-b8b3f9 の「放した歩にはめる」は、
            // VR で片手持ちに替えた左手が刀の箱の中にある間に拳ができ、刀が狙いの後に 38° 振れた（VrWeaponHandlingTests。拳と刀の接触を外しても同じで、
            // 原因は未解明）。力の抜けた手（切れた腕の先）は上で、離れるのを待たずにはめる。
            if (!self.ArmSevered(hand) && !self.Wields(hand) && !self.WearsGlove(hand) && !HandTissueOnItem(self, hand) && ClearOfDroppedWeapon(self, hand))
            {
                KeepApartUntilClear(self, WearOn(self, MiniRing.Weapons.WeaponKind.Fist, hand));
            }
        }
    }

    /// <summary>
    /// 今はめた素手の拳 <paramref name="fist"/> と、それに重なっている持ち主の手に持つ物（放したばかりの柄・もう一方の手で持つ物）の組を、離れるまで
    /// ボクセルの接触で当てない（<see cref="_untilApart"/>）。拳が重なったまま始まると、重なった所からの接触で削れる。剛体どうしは、はめる物と
    /// 武器はもともと当たらない（<see cref="Track"/>）。
    /// 2026-12-16 までは、手が物から離れるまで拳をはめずに待っていたが、柄を握った形のまま床で柄の上に止まった切られた手はいつまでも離れず、
    /// その間は手が無い（描画は古い球）ままだった。
    /// </summary>
    private void KeepApartUntilClear(Fighter self, MiniRing.Weapons.Weapon fist)
    {
        var center = fist.Body.GridToWorld().Translation;
        foreach (var (item, holder) in _wielders)
        {
            if (holder == self && !MiniRing.Weapons.Weapon.IsWorn(item.Kind) && Touches(center, item))
            {
                _untilApart.Add((fist, item));
            }
        }
    }

    /// <summary>
    /// 離れた組（<see cref="KeepApartUntilClear"/>）を、また当たるようにする。拳か物が片付けられた組は捨てる。歩に 1 回（選手ごとに呼ばれるので、
    /// 同じ時刻にはもう一度見ない: 柄の上に止まった切られた手の組は試合の終わりまで残ることがあり、毎回セルを調べる）。
    /// </summary>
    private void ReleaseClearedPairs()
    {
        if (_untilApart.Count == 0 || _apartCheckedAt == _time)
        {
            return;
        }

        _apartCheckedAt = _time;
        for (var i = _untilApart.Count - 1; i >= 0; i--)
        {
            var (fist, item) = _untilApart[i];
            if (_weapons.Contains(fist) && _weapons.Contains(item) && Touches(fist.Body.GridToWorld().Translation, item))
            {
                continue;
            }

            _untilApart.RemoveAt(i);
        }
    }

    /// <summary>はめた素手の拳と、それに重なって始まった持ち主の物の組（離れるまでボクセルの接触で当てない）。</summary>
    private readonly List<(MiniRing.Weapons.Weapon Fist, MiniRing.Weapons.Weapon Item)> _untilApart = [];

    /// <summary><see cref="ReleaseClearedPairs"/> が最後に見た試合の時刻。</summary>
    private float _apartCheckedAt = -1f;

    /// <summary>ボクセルの接触で、組 <paramref name="a"/>・<paramref name="b"/> を、離れるまで当てないか（<see cref="KeepApartUntilClear"/>）。</summary>
    private bool KeptApart(MiniRing.Weapons.Weapon a, MiniRing.Weapons.Weapon b)
    {
        foreach (var (fist, item) in _untilApart)
        {
            if ((fist == a && item == b) || (fist == b && item == a))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// 手 <paramref name="hand"/> が、放した武器から離れたか: 素手の拳（それを囲む球）が、武器の格子の箱（向きの付いた箱）から 1 cm 以上離れている
    /// （握る拳の格子は手の物なので見ない）。
    /// </summary>
    private bool ClearOfDroppedWeapon(Fighter self, Hand hand)
    {
        if (WeaponOf(self) is not { } weapon)
        {
            return true;
        }

        var s = _world.GetState(weapon.Body.BodyId);
        var glove = self.GloveCenter(hand);
        var inverse = Quaternion.Conjugate(s.Orientation);
        for (var i = 0; i < weapon.Grids.Count; i++)
        {
            if (weapon.IsHandGrid(i))
            {
                continue;
            }

            var grid = weapon.Grids[i];
            var local = Vector3.Transform(glove - s.Position, inverse) - grid.GridCenterLocal;
            var outside = Vector3.Max(Vector3.Abs(local) - grid.Grid.HalfExtents, Vector3.Zero);
            if (outside.Length() <= BareFistRadius.Value + 0.01f)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// ワールドの点 <paramref name="center"/> を中心とする素手の拳（それを囲む球、1 cm の余裕）が、物 <paramref name="item"/> の詰まったセルに触れるか
    /// （握る拳の格子は手の物なので見ない）。格子の箱で先に絞り、箱に近いときだけセルを見る（<see cref="TouchesFilledCell"/>）。
    /// </summary>
    private static bool Touches(Vector3 center, MiniRing.Weapons.Weapon item)
    {
        var radius = BareFistRadius.Value + 0.01f;
        for (var i = 0; i < item.Grids.Count; i++)
        {
            if (item.IsHandGrid(i))
            {
                continue;
            }

            var grid = item.Grids[i];
            var local = grid.WorldToGrid(center);
            var outside = Vector3.Max(Vector3.Abs(local) - grid.Grid.HalfExtents, Vector3.Zero);
            if (outside.Length() <= radius && TouchesFilledCell(grid.Grid, local, radius))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// 格子のローカルの点 <paramref name="local"/> を中心とする半径 <paramref name="radius"/> の球が、詰まったセル（の立方体）に触れるか。
    /// 格子の箱だけで見ると、床で刃の横に寝た切られた腕（刃から数 cm、箱の中）がいつまでも離れていない扱いになった（2026-12-16、種 6 の jin 対 konrad:
    /// 26 秒、手が空のまま）ので、箱に近いときだけ、球の届く範囲のセルを調べる。
    /// </summary>
    private static bool TouchesFilledCell(Aigis.Foundation.Voxels.VoxelGrid grid, Vector3 local, float radius)
    {
        var size = grid.CellSize;
        var half = 0.5f * size;
        var (nx, ny, nz) = grid.Dimensions;
        var low = Vector3.Max(Vector3.Zero, (local - new Vector3(radius) + grid.HalfExtents) / size);
        var high = Vector3.Min(new Vector3(nx - 1, ny - 1, nz - 1), (local + new Vector3(radius) + grid.HalfExtents) / size);
        for (var z = (int)low.Z; z <= (int)high.Z; z++)
        {
            for (var y = (int)low.Y; y <= (int)high.Y; y++)
            {
                for (var x = (int)low.X; x <= (int)high.X; x++)
                {
                    if (grid.At(x, y, z) == 0)
                    {
                        continue;
                    }

                    var gap = Vector3.Max(Vector3.Abs(grid.CellCenter(x, y, z) - local) - half, Vector3.Zero);
                    if (gap.LengthSquared() <= radius * radius)
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    /// <summary>素手の拳の格子を囲む球の半径 [m]。</summary>
    private static readonly Lazy<float> BareFistRadius = new(() => MiniRing.Weapons.Weapon.Build(MiniRing.Weapons.WeaponKind.Fist).HalfExtents.Length());

    /// <summary>物理の接触一覧から「拳（前腕の先）× 相手の部位」を拾う。</summary>
    private void DetectHits()
    {
        foreach (var contact in _world.Contacts())
        {
            if (contact.StaticA || contact.StaticB)
            {
                continue;
            }

            if (!IsRoyale)
            {
                TryHit(Player, Cpu, contact.A, contact.B);
                TryHit(Player, Cpu, contact.B, contact.A);
                TryHit(Cpu, Player, contact.A, contact.B);
                TryHit(Cpu, Player, contact.B, contact.A);
                continue;
            }

            // 3 人以上: 接触の両側の持ち主を引き、持ち主が違えば両方向を調べる（2 人の試合の 4 つの呼び出しで実際に当たりうる 2 つと同じ、席の順）。
            var ownerA = OwnerOfBody(contact.A);
            var ownerB = OwnerOfBody(contact.B);
            if (ownerA is null || ownerB is null || ownerA == ownerB)
            {
                continue;
            }

            if (SeatOf(ownerA) < SeatOf(ownerB))
            {
                TryHit(ownerA, ownerB, contact.A, contact.B);
                TryHit(ownerB, ownerA, contact.B, contact.A);
            }
            else
            {
                TryHit(ownerB, ownerA, contact.B, contact.A);
                TryHit(ownerA, ownerB, contact.A, contact.B);
            }
        }
    }

    /// <summary>剛体 <paramref name="body"/> を持つ選手（体の部位・つながった破片。無ければ null）。</summary>
    private Fighter? OwnerOfBody(int body)
    {
        foreach (var fighter in _fighters)
        {
            if (fighter.Owns(body))
            {
                return fighter;
            }
        }

        return null;
    }

    /// <summary>
    /// 1 発の判定。衝撃 = 拳に乗った質量（<see cref="Fighter.ImpactMass(Hand, Vector3)"/>: 姿勢と向きだけで決まる）
    /// × 衝突直前に相手へ踏み込む拳の速さ。急所の判定は当たった点の部位ローカル位置から（<see cref="HitZones"/>）。
    /// </summary>
    private void TryHit(Fighter attacker, Fighter victim, int attackerBody, int victimBody)
    {
        // 倒れている相手（起き上がり中を含む）への打撃は数えない: ダウンはカウントで決着させる。
        if (!victim.Owns(victimBody) || !MayStrike(victim))
        {
            return;
        }

        foreach (var hand in Hands)
        {
            // 切り落とされた腕（落ちていく破片）は打撃に数えない。
            // ボクセルのグローブをはめた手の打撃は、グローブのボクセルの接触で数える（BoxingGame.Punch）。
            if (attacker.ArmSevered(hand) || attacker.Wields(hand) || attacker.WearsGlove(hand) || attacker.ForearmId(hand) != attackerBody || _hitCooldown[(attacker, hand)] > 0f)
            {
                continue;
            }

            // 前腕のどこが当たっても接触は出るので、拳（グローブ球）の近くで当たったものだけをパンチとする（肘打ちを除外）。
            var glove = attacker.GloveCenter(hand);
            if (victim.DistanceToPart(victimBody, glove) > _tuning.GloveRadius * 1.6f)
            {
                continue;
            }

            // 当たる速さは拳と打たれた点の相対速度（歩の前）: 下がる相手に付いたまま押す拳は打撃にならず、出てくる相手へ合わせた拳は速く当たる。
            // 向き（velocity: へこみ・押し込み・体の有効質量の向き）は拳の速度のまま。
            var velocity = _preStepGloveVelocity[(attacker, hand)];
            var into = _world.GetState(victimBody).Position - glove;
            var struck = PreStepVelocityAt(victimBody, glove);
            var speed = into.LengthSquared() > 1e-8f ? PunchMechanics.ClosingSpeed(velocity, struck, into) : 0f;
            if (speed <= 0f)
            {
                continue;
            }

            float impactMass;
            float bodyShare;
            if (attacker.UsesArticulatedImpact)
            {
                // 手が覆われていない腕（はめた物が外れた腕・前腕の接触）も、拳と同じ道: 関節で連なった両者の体の有効質量の換算で解く。
                var direction = Vector3.Normalize(into);
                var strikerMass = attacker.ArticulatedMass(attackerBody, glove, direction, speed);
                var struckMass = victim.ArticulatedMass(victimBody, glove, direction, speed);
                impactMass = (1f + VoxelContact.Restitution) / ((1f / MathF.Max(1e-3f, strikerMass)) + (1f / MathF.Max(1e-3f, struckMass)));
                bodyShare = strikerMass > 1e-3f ? Math.Clamp((strikerMass - attacker.ArmMass(hand)) / strikerMass, 0f, 1f) : 0f;
            }
            else
            {
                var drive = BodyFactor(attacker, velocity, glove, attacker.ShoulderPosition(hand), attacker.Parts.Chest, struck, into);
                impactMass = attacker.ImpactMass(hand, velocity, out bodyShare, drive);
            }

            var (kind, normalized, armHand) = victim.Locate(victimBody, glove);
            var zone = HitZones.Classify(kind, normalized, armHand.LocalSide());
            var damage = PunchMechanics.Damage(impactMass * speed) * PunchMechanics.Sharpness(speed) * ZoneDamage.Multiplier(zone);
            if (damage < MinimumDamage)
            {
                continue; // 触れただけ・押し合い
            }

            _hitCooldown[(attacker, hand)] = RehitCooldown;
            ApplyHit(new HitEvent(attacker, hand, victim, zone, glove, speed, impactMass, bodyShare, damage), victimBody, velocity);
        }
    }

    /// <summary>
    /// 部位 <paramref name="body"/> の点 <paramref name="point"/> の、この物理の歩の前の速度（並進 ＋ 回転 × 腕の長さ）。
    /// 体の部位は歩の前に覚えた状態、それ以外（切り落とされた破片など）は武器の接触のために覚えた状態、どちらも無ければ今の状態。
    /// </summary>
    private Vector3 PreStepVelocityAt(int body, Vector3 point)
    {
        var s = _preStepBodies.TryGetValue(body, out var before) ? before
            : _beforeStep.TryGetValue(body, out var remembered) ? remembered : _world.GetState(body);
        return s.LinearVelocity + Vector3.Cross(s.AngularVelocity, point - s.Position);
    }

    /// <summary>
    /// 打った側の体の質量のうち、当たりへ運べる割合 = 押し出し（<see cref="PunchMechanics.LimbDrive"/>）× 体自身の動き（<see cref="PunchMechanics.BodyCarry"/>）。
    /// 打つ点の速度 <paramref name="strikeVelocity"/>、当たる点 <paramref name="contact"/>、手足の付け根 <paramref name="root"/>（腕・肘は肩、脚は股）とそれが乗る胴の部位
    /// <paramref name="torsoBody"/>（胸・骨盤）、打たれた点の速度 <paramref name="struckVelocity"/>（どれも歩の前）。押し出しの根元を肩・股でなく重心にするのは、胴の回転が運ぶ
    /// フック・肘打ちでは肩も一緒に回り、肩に対する伸びが小さいため。体自身の動きは、突っ張り（付け根の速度: クロスで後ろの肩が前へ出る・踏み込み）と、
    /// 梃子（手足と握った武器を胴に固めたとして当たる点が胴と一緒に動く速度: フック・武器の振り）を、連結度と同じ重みで混ぜる（<see cref="PunchMechanics.BodyClosingSpeed"/>）。
    /// 混ぜる重みの手足の線は、連結度と同じ線（付け根から当たる点）。
    /// </summary>
    private float BodyFactor(Fighter striker, Vector3 strikeVelocity, Vector3 contact, Vector3 root, int torsoBody, Vector3 struckVelocity, Vector3 direction)
    {
        var center = PreStepBodyVelocity(striker);
        var closing = PunchMechanics.ClosingSpeed(strikeVelocity, struckVelocity, direction);
        var body = PunchMechanics.BodyClosingSpeed(PreStepVelocityAt(torsoBody, root), PreStepVelocityAt(torsoBody, contact), struckVelocity, contact - root, direction);
        return PunchMechanics.LimbDrive(strikeVelocity, center, struckVelocity, direction) * PunchMechanics.BodyCarry(body, closing);
    }

    /// <summary>ファイターの付いている部位の重心の、この物理の歩の前の速度（運動量 ÷ 質量）。</summary>
    private Vector3 PreStepBodyVelocity(Fighter fighter)
    {
        var momentum = Vector3.Zero;
        var mass = 0f;
        foreach (var part in fighter.AllParts)
        {
            if (fighter.Owns(part) && _preStepBodies.TryGetValue(part, out var s))
            {
                var m = _world.GetMass(part);
                momentum += s.LinearVelocity * m;
                mass += m;
            }
        }

        return mass > 0f ? momentum / mass : Vector3.Zero;
    }

    /// <summary>
    /// 体重の乗った打撃が相手へ運ぶ運動量 <paramref name="carried"/>（腕より先の体の質量 × 速さ × 受け渡しの割合。物理の接触が運ぶ
    /// 拳や武器そのものの分は含まない）を、当たった部位と全身へ配る。拳でも、拳が握った武器でも同じ。
    /// <list type="bullet">
    /// <item>部位に残る分（strike）は当たる速さ <paramref name="contactSpeed"/> とともに増える（非線形: 部位に残る運動量 ∝ m v²）。
    /// 速い打撃ほど接触が短く、その間に首（関節のバネ）が体へ逃がせる運動量は限られるので、頭がそのまま持っていかれる。
    /// ゆっくり押し当てる打撃は、関節を通して全身へ配られる。部位に与える速さには上限を置き、超えた分は全身を押す側へ回す。</item>
    /// <item>部位に残る運動量は、当たった点に掛かる: 部位を押し（頭なら首の上でのけぞる）、中心から外れた分だけ回す（あご・こめかみを
    /// 振り抜くと頭が首の上でねじれる）。頭なら、そのねじれと <paramref name="alsoTwist"/>（物理の接触がすでに頭を回した分）を合わせて
    /// 脳しんとう。</item>
    /// <item>反作用は打った側の全身へ（運動量は湧かない）。</item>
    /// </list>
    /// 全身を押す速度（破片を流す向き）を返す。
    /// </summary>
    private Vector3 CarryBody(Fighter attacker, Fighter victim, int victimBody, Vector3 point, Vector3 carried, float contactSpeed, HeadBlow alsoTwist)
    {
        var victimMass = victim.AttachedMass;
        var partMass = _world.GetMass(victimBody);
        var strike = ClampLength(carried * StrikeShare(contactSpeed), _tuning.MaxStrikeSpeed * partMass);
        var push = ClampLength((carried - strike) / victimMass, MaxKnockbackSpeed);
        var part = _world.GetState(victimBody);
        var struckPoint = victim.ClosestPointOnPart(victimBody, point);
        var twist = Vector3.Cross(struckPoint - part.Position, strike);
        _world.ApplyLinearImpulse(victimBody, strike);
        _world.ApplyAngularImpulse(victimBody, twist);
        if (victimBody == victim.Parts.Head)
        {
            victim.TwistHead(HeadBlow.At(part.Position, struckPoint, strike, contactSpeed) + alsoTwist); // 頭がねじられた分だけ脳しんとう
        }

        victim.Push(push);
        attacker.Push(-((push * victimMass) + strike) / attacker.AttachedMass);
        return push;
    }

    /// <param name="hit">打撃。</param>
    /// <param name="victimBody">打たれた部位の剛体。</param>
    /// <param name="gloveVelocity">拳の速度（歩の前）。</param>
    /// <param name="carve">拳の運動エネルギーで当たった所を掘るか（素手の拳の近道）。ボクセルのグローブの打撃は、接触そのものが壊した分だけなので false。</param>
    /// <param name="alsoTwist">物理の接触が頭を回した分（グローブのボクセルの接触の力積）。</param>
    /// <param name="legacyWornImpact">関節駆動でも、グローブ接触を解いた呼び出しでは従来の運動量を渡す。</param>
    /// <param name="carryBody">体の分の運動量を押し込む近道（CarryBody）を使うか。関節で連なった体の衝突として解いた打撃（ArticulatedPunch）は、力積をもう加えたので false。</param>
    internal void ApplyHit(HitEvent hit, int victimBody, Vector3 gloveVelocity, bool carve = true, HeadBlow alsoTwist = default, bool legacyWornImpact = false, bool carryBody = true)
    {
        if (RoundOver || Resting || Holding)
        {
            return;
        }

        var victim = hit.Victim;
        // ダメージは記録だけ（見た目と得点）。動きは落とさない。
        victim.Condition.ApplyHit(hit.Zone, hit.Damage);

        // 当たった部位の、拳に近いノードを拳の進む向きへへこませる（見た目だけ。当たり判定の箱は変わらない）。
        SkinOf(victim).Dent(victimBody, _world.GetState(victimBody), hit.Point, gloveVelocity, hit.Damage);
        // 体重の乗った拳は相手を押し込む: 物理の接触が運ぶのは腕の質量だけなので、体から来た分の運動量を足す。
        // 一部は当たった部位に残り（strike）、残りは相手の（付いている）全身へ一様な速度変化として配り（上限付き）、
        // 同じ運動量の反作用を打った側の全身へ返す（運動量は湧かない）。
        // 物理の接触が運ぶのは打った四肢そのものの質量（腕、蹴りなら脚）だけ。残りの体の分を足す。
        var extraMass = hit.ImpactMass - (hit.Kick ? hit.Attacker.KickingMass(hit.Hand) : hit.Attacker.ArmMass(hit.Hand));
        var push = carryBody && (!hit.Attacker.UsesJointDrive || legacyWornImpact) && extraMass > 0f && gloveVelocity.LengthSquared() > 1e-8f
            ? CarryBody(hit.Attacker, victim, victimBody, hit.Point, Vector3.Normalize(gloveVelocity) * (extraMass * hit.Speed * KnockbackTransfer), hit.Speed, alsoTwist)
            : Vector3.Zero;
        if (!carve)
        {
            // グローブの打撃: 壊れたボクセルは接触が散らす（Shatter）。ここは当たった光だけ。
            ImpactFlash(hit.Point, gloveVelocity, HitStrength(hit.Damage), hit.Attacker);
        }

        // 削る量は打撃そのものの強さ（部位の倍率を外したダメージ）。得点ではガードの上は 0.25 倍に割り引くが、
        // 受けた腕にかかる衝撃は同じ: ブロックし続けた腕は削れていく。破片は、のけぞる体の動き（push）に乗って流れる。
        // 削る量は拳の運動エネルギー（½ m v²）に比例: 体重の乗った速い 1 発ほど急に深く掘れる（非線形）。
        var energy = hit.Energy;
        if (!hit.Kick && !hit.Elbow)
        {
            _impacts.SpawnPunchCue(hit.Point, gloveVelocity, energy,
                hit.Zone is HitZone.Guard or HitZone.Elbow or HitZone.Shoulder);
        }

        // 皮膚の上からでも、圧力は体の中へ届く（筋肉・臓器の傷みと、神経の反射）。
        // 向きはエネルギーと同じ相対速度（拳 − 打たれた点、歩の前）: 止めた拳へ踏み込んできた体も、同じだけ押される。
        victim.TakePressure(new PressingBlow(victimBody, hit.Point, gloveVelocity - PreStepVelocityAt(victimBody, hit.Point), energy, StrikeRadius(hit)));
        if (!carve && DiesOfOrgans(victim, hit.Point, gloveVelocity)) // 掘る打撃は下の Strike が見る
        {
            _recentShatters.Add(new ShatterEvent(hit.Point, [], true));
        }

        victim.Eyes.Flinch(energy, Vector3.Distance(hit.Point, victim.HeadPosition)); // 打たれた瞬間の反射（見た目だけ）
        if (carve)
        {
            Strike(victim, victimBody, hit.Point, gloveVelocity, hit.Damage / ZoneDamage.Multiplier(hit.Zone), hit.Attacker, push, MathF.Min(_tuning.MaxCarve, energy * _tuning.CarvePerJoule));
        }

        _recentHits.Add(hit);
        LastHit = hit;
        NoteHit(hit.Attacker, victim, hit.Zone, hit.Damage);
        if (!hit.Kick)
        {
            ControlOf(hit.Attacker)?.OnPunchLanded(hit.Hand, hit.Damage);
        }

        ControlOf(victim)?.OnPunchTaken(hit);
    }

    /// <summary>臓器の壊れ方が死の線を越えていれば、その場で死ぬ（いちばん大きな赤い光）。</summary>
    private bool DiesOfOrgans(Fighter victim, Vector3 point, Vector3 direction)
    {
        if (victim.IsDead || victim.Voxels?.DeathCause() is not { } cause)
        {
            return false;
        }

        victim.Die(cause);
        _impacts.Spawn(point, direction, 1f, FatalFlash, Jitter);
        return true;
    }

    /// <summary>打った面を同じ広さの円にした半径 [m]: 拳は拳の半径、肘・蹴りは当たった部位の、細い方の 2 辺が作る面。</summary>
    private static float StrikeRadius(in HitEvent hit)
    {
        if (!hit.Kick && !hit.Elbow)
        {
            return hit.Attacker.GloveRadius;
        }

        var half = hit.Attacker.HalfExtentsOf(hit.Attacker.StrikingPart(hit.Hand, hit.KickerPart, hit.Elbow));
        var longest = MathF.Max(half.X, MathF.Max(half.Y, half.Z));
        return MathF.Sqrt(4f * half.X * half.Y * half.Z / (longest * MathF.PI));
    }

    /// <summary>
    /// 削る量（試合のセル 1 個の肉 = 1）を <paramref name="victim"/> のセルの数へ直す比: セルの体積の比の逆数。同じエネルギーが壊す体積は、体をどの粗さのセルで
    /// 表しても同じ（顔の層の <see cref="FaceLayer.CellVolumeRatio"/> と同じ換算）。選手は試合と同じ粗さなので 1、1 辺 2 倍の会場の NPC は 1/8。
    /// </summary>
    private float CarveCellRatio(Fighter victim)
    {
        var ratio = _tuning.VoxelSize / victim.Tuning.VoxelSize;
        return ratio * ratio * ratio;
    }

    /// <summary>
    /// ボクセルの体を削る: ダメージに比例した量を、拳の進む向きへ掘る。削れたボクセルは破片と血しぶきになって飛ぶ。
    /// 腕・脚の骨が断たれたら、そこから先が落ちる。臓器が半分以上壊れたら死ぬ。
    /// </summary>
    /// <param name="victim">打たれたファイター。</param>
    /// <param name="victimBody">打たれた部位の剛体。</param>
    /// <param name="point">当たった点（ワールド）。</param>
    /// <param name="direction">拳の進む向き（速度でよい）。</param>
    /// <param name="damage">打撃の強さ（ダメージ点）。</param>
    /// <param name="attacker">打った側（火花をその側のグローブの色にする）。分からなければ null。</param>
    /// <param name="recoil">打たれた体がこれから受ける押し込みの速度（破片はこれに乗って、のけぞる向きへ流れる）。</param>
    /// <param name="carve">削る量（肉 1 ボクセル = 1）。null ならダメージ × <see cref="FighterTuning.CarvePerDamage"/>。</param>
    /// <param name="swallowed">削れた肉は飲み込まれる（取り付いた生き物のあご）: 欠片も打撃の光も出さない。</param>
    internal void Strike(Fighter victim, int victimBody, Vector3 point, Vector3 direction, float damage, Fighter? attacker = null, Vector3 recoil = default, float? carve = null, bool swallowed = false)
    {
        if (victim.Voxels is not { } body)
        {
            return;
        }

        // 飛び散り方で打撃を読ませる: 強いほど速く・細く・遠くへ（弱い 1 発は近くにぽろっと落ちる）。
        var strength = HitStrength(damage);
        var chipSpeed = _tuning.ChipSpeed * (0.5f + (1.3f * strength));
        var spread = 0.75f - (0.5f * strength);
        _chips.Clear();
        _chunks.Clear();
        _cutFaces.Clear();
        var budget = (carve ?? (damage * _tuning.CarvePerDamage)) * CarveCellRatio(victim);
        var result = body.Impact(victimBody, point, direction, budget, chipSpeed, Jitter, _chips, spread, _chunks, _cutFaces);
        if (!swallowed && result is { Part: var struck } && _cutFaces.Count > 0)
        {
            _wounds.Add(struck, _cutFaces); // えぐれた穴の断面も、欠片と同じく白から冷めていく
        }

        var from = body.PartOf(victimBody)?.Body;
        if (swallowed)
        {
            // 実際に削れたセルの体積だけを数える（骨が断たれて落ちた先は、食べた肉ではない）。顔の層（7 mm）も同じ数え方。
            _swallowed = _chips.Sum(c => c.Size.X * c.Size.Y * c.Size.Z) + _chunks.Sum(c => c.Cells.Count * c.CellSize.X * c.CellSize.Y * c.CellSize.Z);
        }
        else // 噛み取られた肉は飲み込まれる: 欠片も、打撃の光も出ない
        {
            SpawnDebris(_chips, point, direction, strength, attacker, recoil, from);
        }

        if (!swallowed)
        {
            SpawnChunks(_chunks, recoil, from);
        }

        if (result?.Break is { } broken)
        {
            BreakBone(victim, broken, strength, "carve");
        }

        var fatal = DiesOfOrgans(victim, point, direction);

        if (_chips.Count > 0 || _chunks.Count > 0 || fatal)
        {
            // 音の粒: 砕けた順（当たった所に近い順）に 3.5ms ずつ、少しばらつかせて並べる。塊のボクセルも 1 個 1 粒。
            var materials = _chips.Select(c => c.Material).Concat(_chunks.SelectMany(c => c.Cells.Select(cell => cell.Material))).ToList();
            var grains = new ShatterGrain[materials.Count];
            for (var i = 0; i < grains.Length; i++)
            {
                grains[i] = new ShatterGrain(materials[i], MathF.Min(0.3f, (i * 0.0035f) + (0.002f * (1f + Jitter()))));
            }

            _recentShatters.Add(new ShatterEvent(point, grains, fatal));
        }
    }

    /// <summary>打撃の強さ 0（かすり）〜 1（とても重い 1 発）。尺度（どのダメージで 0・1 か）と測った分布は <see cref="HitLook"/>。</summary>
    internal static float HitStrength(float damage) => HitLook.Strength(damage);

    /// <summary>飛び散ったボクセルの破片（描画用）。</summary>
    public VoxelDebris Debris => _debris;

    /// <summary>当たった瞬間の光（描画用）。</summary>
    public ImpactEffects Impacts => _impacts;

    /// <summary>削られた体の、光っている断面（描画用）。</summary>
    public WoundGlow Wounds => _wounds;

    /// <summary>傷口の血と床の染み（描画・テスト用）。</summary>
    public BloodSpill Spill => _blood;

    private void UpdateRound(float dt)
    {
        if (Rules is { } rules)
        {
            UpdateMatch(rules, dt);
            return;
        }

        if (RoundOver)
        {
            _roundOverTimer -= dt;
            if (_roundOverTimer <= 0f)
            {
                StartRound();
            }

            return;
        }

        CheckFinish();
    }

    /// <summary>選手ごとの、倒れて意識を失ったまま続いている時間 [s]（<see cref="MatchRules.UnconsciousCountSeconds"/>）。立てば・意識が線へ戻れば 0 に戻す。</summary>
    private readonly Dictionary<Fighter, float> _blackout = [];

    /// <summary>倒れて意識を失ったまま続いている時間 [s]（数えない決まりなら 0）。</summary>
    internal float BlackoutSeconds(Fighter fighter) => _blackout.GetValueOrDefault(fighter);

    /// <summary>
    /// 意識を失った時間を進める（ラウンド中の歩ごと）。倒れていて、意識が失った線を下回っている（<see cref="Fighter.FaintTime"/> が進んでいる）間だけ数え、
    /// 立っている体・線へ戻った体は 0 に戻す。死んだ体は数えない（死はその場で決着）。
    /// 次の歩の <see cref="CheckFinish"/> が、決まりの秒数に届いたかを見る。
    /// </summary>
    private void AdvanceBlackout(MatchRules rules, float dt)
    {
        if (OutColdSeconds <= 0f || IsRoyale || !VenueCounts)
        {
            return;
        }

        foreach (var fighter in _fighters)
        {
            _blackout[fighter] = !fighter.IsDead && fighter.State != FighterState.Standing && fighter.FaintTime > 0f ? BlackoutSeconds(fighter) + dt : 0f;
        }
    }

    /// <summary>決着（死・動かない K.O.・リングアウト・10 カウント）を調べ、ついていればラウンドを終える。</summary>
    private void CheckFinish()
    {
        if (IsRoyale)
        {
            CheckRoyaleFinish();
            return;
        }

        if (Player.IsDead || Cpu.IsDead)
        {
            var dead = Player.IsDead ? Player : Cpu;
            EndRound(cpuWon: dead == Player, $"K.O. — {dead.DeathCause!.ToUpperInvariant()} DESTROYED");
        }
        else if (OutColdSeconds is > 0f and var count && _fighters.FirstOrDefault(f => BlackoutSeconds(f) >= count) is { } blackedOut)
        {
            EndRound(cpuWon: blackedOut == Player, "K.O. — OUT COLD"); // 意識を失って倒れたまま 10 カウント（VFC）。数えている間も試合は止まらない
        }
        else if (CountsDowns && _fighters.FirstOrDefault(f => f.StillTime > StillKoSeconds) is { } still)
        {
            EndRound(cpuWon: still == Player, "K.O. — OUT COLD");
        }
        else if (CountsDowns && Rules?.KnockdownLimit is > 0 and var limit && _fighters.FirstOrDefault(f => RoundKnockdowns(f) >= limit) is { } floored)
        {
            EndRound(cpuWon: floored == Player, $"TKO — {limit} KNOCKDOWNS"); // 1 ラウンドに limit 回のダウンで止める（団体の決まり）
        }
        else if (IsOut(Player))
        {
            EndRound(cpuWon: true, OutCall);
        }
        else if (IsOut(Cpu))
        {
            EndRound(cpuWon: false, OutCall);
        }
        else if (CountsDowns && Player.DownTime > CountSeconds)
        {
            EndRound(cpuWon: true, "10 COUNT K.O.");
        }
        else if (CountsDowns && Cpu.DownTime > CountSeconds)
        {
            EndRound(cpuWon: false, "10 COUNT K.O.");
        }
    }

    // ── テレビ中継の試合（Rules があるとき）: 決まった長さのラウンド・ラウンドの間の休み・判定 ──

    /// <summary>テレビ中継の試合の決まり。null なら従来どおり（時間の無いラウンド、K.O. のたびに作り直す）。</summary>
    public MatchRules? Rules { get; }

    /// <summary>今のラウンド（1 始まり）。</summary>
    public int MatchRound { get; private set; } = 1;

    /// <summary>ラウンドの残り時間 [s]（ラウンド中）。</summary>
    public float RoundLeft { get; private set; }

    /// <summary>ラウンドの間の休みの残り時間 [s]（休み中）。</summary>
    public float BreakLeft { get; private set; }

    /// <summary>ラウンドの間の休みか。</summary>
    public bool InBreak { get; private set; }

    /// <summary>試合の始め（入場してから最初のゴングまで。<see cref="MatchRules.IntroSeconds"/>）か。選手は始めのエモートをし、打撃も時計も動かない。</summary>
    public bool InIntro { get; private set; }

    /// <summary>試合の始めの待ち時間の残り [s]。</summary>
    public float IntroLeft { get; private set; }

    /// <summary>試合が終わった（K.O. か、最終ラウンドの終わりの判定）。</summary>
    public bool MatchOver { get; private set; }

    /// <summary>判定の結果（"YOU WIN BY DECISION" など）。K.O. なら null。</summary>
    public string? Decision { get; private set; }

    /// <summary>最後に倒して決まったときの決まり手（"K.O. — OUT COLD"・"TKO — 3 KNOCKDOWNS" など。<see cref="EndRound"/> の言葉。判定・引き分け・まだなら null）。画面の結果に出すだけで、試合の計算には入らない。</summary>
    public string? FinishReason { get; private set; }

    /// <summary>休んでいる（ラウンドの間・試合の後）: 入力元を読まず、コーナーへ戻って休む（K.O. の後も打ち続けない）。</summary>
    public bool Resting => InBreak || MatchOver || InIntro || InReset;

    /// <summary>傷の前線の再生の抽選の乱数（試合の種から作った専用の流れ。ほかの乱数の流れを動かさない: CLAUDE.md §1.6）。</summary>
    private Random? _regrowRandom;

    /// <summary>次の再生の抽選までにたまった時間 [s]。</summary>
    private float _regrowClock;

    /// <summary>ラウンド中に、両者が倒れたまま意識だけでは立てない状態が続いている時間 [s]（<see cref="MatchRules.StuckDoublingSeconds"/>）。</summary>
    private float _stuckTime;

    /// <summary>今、両者が倒れたまま意識だけでは立てないので体を再生させているか（中継・調べもの用）。</summary>
    public bool RegrowingWhileStuck { get; private set; }

    /// <summary>直近の <see cref="Step"/> で、芽から生え直し始めた部位（中継の記録 <c>regrown</c>）。</summary>
    public List<RegrowthEvent> RecentRegrowths { get; } = [];

    /// <summary>直近の <see cref="Step"/> で済んだ休みの応急処置（中継の記録 <c>first_aid</c>）。</summary>
    public List<FirstAidEvent> RecentFirstAid { get; } = [];

    /// <summary>今の再生の倍率（休みは 1、両者ダウンで立てない間は 2^(t / T)。再生していなければ 0）。</summary>
    public float RegrowthRate { get; private set; }

    /// <summary>
    /// 傷の前線の再生（<see cref="Fighter.Regrow"/>）を <paramref name="dt"/> ぶん進める: <see cref="MatchRules.RegrowthTickSeconds"/> ごとに 1 回の抽選で、
    /// 前線を 速さ × 間隔 × <paramref name="rate"/> だけ進める（両者とも）。
    /// </summary>
    private void RegrowBodies(MatchRules rules, float dt, float rate)
    {
        if (rules.RegrowthSpeed <= 0f || rules.RegrowthTickSeconds <= 0f)
        {
            RegrowthRate = 0f;
            return;
        }

        RegrowthRate = rate;
        _regrowRandom ??= new Random(_seed ^ 0x2e9e0);
        _regrowClock += dt;
        while (_regrowClock >= rules.RegrowthTickSeconds)
        {
            _regrowClock -= rules.RegrowthTickSeconds;
            foreach (var fighter in _fighters)
            {
                var report = fighter.Regrow(_regrowRandom, rules.RegrowthSpeed * rules.RegrowthTickSeconds * rate);
                foreach (var piece in report.NewPieces)
                {
                    UntouchedByWeaponBoxes(piece); // 古い中身を写した床の破片も、ほかの破片と同じに武器とは箱で当たらない
                }

                foreach (var part in report.Rebudded)
                {
                    RecentRegrowths.Add(new RegrowthEvent(fighter, part));
                }

                NoteRegrowthMoved(report);
            }
        }
    }

    /// <summary>
    /// 再生で部位を置き直した（<see cref="Fighter.Rebud"/> が剛体を床から切り株の関節へ跳ばす）なら、武器の当たりの区間をやり直す
    /// （区間の始めの姿勢が古い床の上のままだと、区間の最後の歩に、跳んだ分を瞬間移動の掃きとして調べてしまう。<see cref="WeaponContactEvery"/>・<see cref="SelfContactEvery"/> が 1 でないとき）。
    /// </summary>
    private void NoteRegrowthMoved(Fighter.RegrowReport report)
    {
        if (report.Rebudded.Count > 0)
        {
            RestartContactIntervals();
        }
    }

    /// <summary>
    /// ラウンド中の再生: 両者とも倒れていて（立っていない）、どちらも意識だけでは立てない（<see cref="Fighter.BodyLetsStand"/> が偽）間だけ、
    /// 両者の体を再生させる。倍率はその状態が続いた時間 t から 2^(t / <see cref="MatchRules.StuckDoublingSeconds"/>)。
    /// 片方だけ倒れているなら再生しない（相手が攻める場面を消さない）。死んだ体は再生しない（<see cref="Fighter.Regrow"/>）。
    /// </summary>
    private void RegrowWhileStuck(MatchRules rules, float dt)
    {
        if (IsRoyale)
        {
            RegrowUnattended(rules, dt); // 3 人以上: 同じ決まりを 1 人ずつ（BoxingGame.Royale.cs）
            return;
        }

        var stuck = rules.StuckDoublingSeconds > 0f && rules.RegrowthSpeed > 0f && AllStuck();
        if (!stuck)
        {
            if (RegrowingWhileStuck)
            {
                _regrowClock = 0f; // 次に止まったときは、抽選の間隔を 0 から数える
            }

            RegrowingWhileStuck = false;
            RegrowthRate = 0f;
            _stuckTime = 0f;
            return;
        }

        RegrowingWhileStuck = true;
        _stuckTime += dt;
        RegrowBodies(rules, dt, MathF.Pow(2f, _stuckTime / rules.StuckDoublingSeconds));
    }

    /// <summary>テレビ中継の試合を 1 歩進める: 決着（K.O. は時計より先に調べる）・時計・ラウンドの終わり・休み・判定。</summary>
    private void UpdateMatch(MatchRules rules, float dt)
    {
        if (MatchOver)
        {
            return;
        }

        if (InIntro)
        {
            // 試合の始め: 入場の待ち時間（選手は始めのエモートをする）。ラウンドの時計は動かさず、終わったらゴング。
            IntroLeft -= dt;
            if (IntroLeft <= 0f)
            {
                InIntro = false;
                IntroLeft = 0f;
                Call("HAJIME", FlagSignal.Lowered);
                RecentBell = RoundBell.Start;
                ShowMessage("ROUND 1", 1.5f);
            }

            return;
        }

        WatchOfficial();
        CallCount();
        if (InBreak)
        {
            if (IsRoyale)
            {
                CheckRoyaleFinish(); // 休みの間の死（傷が深い体）も脱落に数え、最後の 1 人ならそこで終わる
                if (RoundOver)
                {
                    InBreak = false;
                    MatchOver = true;
                    return;
                }
            }

            BreakLeft -= dt;
            foreach (var fighter in _fighters)
            {
                // 皮膚のあざは休みの間だけ少しずつ引く（見た目だけ）。応急処置は、次のラウンドに失う血と折れた腕・脚を見て 1 つずつ（Fighter.FirstAid.cs）。
                fighter.Voxels?.FadeSkinBruises(dt, rules.BruiseHalfLifeSeconds);
                if (fighter.FirstAid(dt, rules.RoundSeconds, rules.BandageSeconds, rules.SplintSeconds) is { } aid)
                {
                    RecentFirstAid.Add(aid);
                }
            }

            // 傷の前線の再生（休みの間は倍率 1）と、失った武器の支給。
            RegrowBodies(rules, dt, 1f);
            if (rules.ResupplyWeapons)
            {
                ResupplyWeapons();
            }

            if (BreakLeft <= 0f)
            {
                InBreak = false;
                MatchRound++;
                RoundLeft = rules.RoundSeconds;
                RestartMatchClock();
                foreach (var fighter in _fighters)
                {
                    fighter.StopFirstAid();
                    fighter.ResetCount(); // 倒れたまま休みに入っても、次のラウンドで数え直す
                }

                _roundKnockdowns.Clear(); // ダウンの数はラウンドごと

                RecentBell = RoundBell.Start;
                ShowMessage($"ROUND {MatchRound}", 1.5f);
            }

            return;
        }

        if (InReset)
        {
            UpdateReset(rules, rules.PointRules!, dt);
            return;
        }

        if (rules.PointRules is { } pointRules && !IsRoyale && !Lawless)
        {
            CheckPoints(pointRules, dt); // 有効打突・反則
            if (InReset)
            {
                return;
            }
        }

        CheckIppon(rules, dt); // 一本勝負（決まりにあれば）: 有効打・相打ちの判定
        if (MatchOver)
        {
            return; // 相打ち
        }

        if (!RoundOver)
        {
            CheckFinish(); // 時計が切れるのと同じ歩の K.O. を落とさない
        }

        if (RoundOver)
        {
            MatchOver = true; // K.O. で試合が終わる（次のラウンドへ作り直さない）
            return;
        }

        RegrowWhileStuck(rules, dt);
        AdvanceBlackout(rules, dt);
        RoundLeft -= dt;
        if (RoundLeft > 0f)
        {
            return;
        }

        RoundLeft = 0f;
        if (Lawless)
        {
            Decision = "DRAW — BOTH SURVIVE"; // 規則が無いまま時間が尽きた: 決める人がいない
            MatchOver = true;
            ShowMessage(Decision, 1e6f);
            return;
        }

        if (rules.PointRules is not null && !IsRoyale && TimeUpOnPoints(rules))
        {
            return;
        }

        RecentBell = RoundBell.End;
        if (MatchRound >= rules.Rounds && rules.IpponDamage > 0f && !IsRoyale)
        {
            // 一本勝負: 時間内にどちらも有効打を取れなければ引き分け。
            IpponResult = "NO IPPON";
            Decision = "DRAW — NO IPPON";
            MatchOver = true;
            ShowMessage(Decision, 1e6f);
            return;
        }

        if (MatchRound >= rules.Rounds && (!rules.JudgesDecision || IsRoyale))
        {
            // 判定しない団体: 5 ラウンドを終えて両者が生きていれば引き分け（勝ち数は増やさない）。バトルロイヤルは判定を持たず、生き残りの数を出す。
            Decision = IsRoyale ? $"DRAW — {_fighters.Count(InPlay)} SURVIVE" : rules.PointRules is null ? "DRAW — BOTH SURVIVE" : "DRAW";
            Call("HIKIWAKE", FlagSignal.Draw);
            MatchOver = true;
            ShowMessage(Decision, 1e6f);
            return;
        }

        if (MatchRound >= rules.Rounds)
        {
            // 判定: 与えたダメージ（得点）の多い方。差がわずかなら引き分け。
            var player = ScoredAgainst(Cpu);
            var cpu = ScoredAgainst(Player);
            var draw = MathF.Abs(player - cpu) <= MathF.Max(rules.DrawMinimum, rules.DrawShare * (player + cpu) * 0.5f);
            Decision = draw ? "DRAW" : player > cpu ? $"{RedLabel} WIN BY DECISION" : $"{BlueLabel} WINS BY DECISION";
            if (!draw)
            {
                if (player > cpu)
                {
                    PlayerWins++;
                }
                else
                {
                    CpuWins++;
                }
            }

            MatchOver = true;
            ShowMessage(Decision, 1e6f);
            return;
        }

        InBreak = true;
        BreakLeft = rules.BreakSeconds;
        _stuckTime = 0f; // 両者ダウンの倍率はラウンドごとに 1 から
        Array.Clear(_unattended);
        RegrowingWhileStuck = false;
        _regrowClock = 0f;
        ShowMessage($"END OF ROUND {MatchRound}", 2f);
    }

    /// <summary>休むときの指令: 自分のコーナー（赤は手前左、青は奥右）へ歩き、相手の方を向いて、ガードを下げる。</summary>
    private FighterCommand RestCommand(Fighter self, Fighter opponent)
    {
        var rules = Rules ?? MatchRules.Tv;
        return KeepFooting(self, WalkTo(self, opponent, SeatSpot(SeatOf(self), FootprintOf(self)), rules.RestGuardDrop, rules.RestWalk));
    }

    /// <summary>
    /// 審判の指示で歩く指令（休みのコーナー・ダウンの間のニュートラルコーナー）にも、リングの無い会場では、ボットと同じ地形の読み（<see cref="Bots.TerrainRead.Steer"/>）を掛ける
    /// （倒れた相手の脇を回る足し算が足場の縁の外へ向いていた。段 S1）。リングの試合では何もしない（ロープの中を歩く）。
    /// </summary>
    private FighterCommand KeepFooting(Fighter self, FighterCommand command)
    {
        if (HasRing)
        {
            return command;
        }

        var step = command.Step;
        var move = Bots.TerrainRead.Steer(Terrain, self.Frame.Origin, self.CenterOfMassVelocity, command.MoveWorld, ref step, HazardsNow());
        return command with { MoveWorld = move, Step = step };
    }

    /// <summary>
    /// ダウンの間の、審判の指示（ゲームの決まり。2026-11-18、ユーザーの指定）: 倒れた側はその場で立つ（入力元の移動を使わない: 起き上がりながら
    /// よろよろと相手へ詰めていた）、立っている側は倒れた相手からいちばん遠いニュートラルコーナーへ下がって待つ。体は同じ物理で目標を追う。
    /// </summary>
    private FighterCommand DownCommand(Fighter self, Fighter opponent)
    {
        var rules = Rules ?? MatchRules.Tv;
        if (self.IsKnockedDown)
        {
            return HoldCommand(self, opponent);
        }

        // 行き先のコーナーは数え始めに 1 度だけ決める（倒れた体が対角線の上で動くたびに選び直すと、行き先が入れ替わって揺れる）。
        if (!_neutralCorners.TryGetValue(self, out var corner))
        {
            corner = NeutralSpot(opponent.PelvisPosition, FootprintOf(self));
            _neutralCorners[self] = corner;
        }

        var walk = WalkTo(self, opponent, corner, Vector3.Zero, walk: 1f); // 数えている間に着くよう、普段の足で
        // 倒れた相手の体をまたがない: 近いほど相手から離れる向きを足し、体の脇を回ってコーナーへ行く（まっすぐ向かうと足が体に絡んで止まった）。
        var away = self.PelvisPosition - opponent.PelvisPosition;
        away.Y = 0f;
        var gap = away.Length();
        if (gap > 1e-4f && gap < DownClearance)
        {
            // 離れる向きと、コーナーへ向かう向きのうち相手の体の脇を回る成分（体の向こうにコーナーがあるときは決まった側へ回る）。
            var outward = away / gap;
            var around = walk.MoveWorld - (Vector3.Dot(walk.MoveWorld, outward) * outward);
            around = around.LengthSquared() > 1e-4f ? Vector3.Normalize(around) : Vector3.Cross(Vector3.UnitY, outward);
            var near = 1f - (gap / DownClearance);
            var move = walk.MoveWorld + (outward * (2f * near)) + (around * near);
            walk = walk with { MoveWorld = move.LengthSquared() > 1f ? Vector3.Normalize(move) : move };
        }

        return KeepFooting(self, walk);
    }

    /// <summary>ダウンを数えている間に立っている側が向かうニュートラルコーナー（数え始めに決め、数え終わったら捨てる）。</summary>
    private readonly Dictionary<Fighter, Vector3> _neutralCorners = [];

    /// <summary>ダウンを数えている間、立っている側が倒れた相手の体から取る距離 [m]（身長 1.7 m の 2/3: 倒れた体の長さの半分と足の幅）。</summary>
    private const float DownClearance = 1.127f;

    /// <summary>
    /// <paramref name="spot"/>（床の上）へ歩き、相手の方を向いて、拳を構えから <paramref name="guardDrop"/>（腕の長さ単位）だけ下げる指令
    /// （休むコーナーへ戻る・ダウンの間にニュートラルコーナーで待つ）。
    /// </summary>
    private FighterCommand WalkTo(Fighter self, Fighter opponent, Vector3 spot, Vector3 guardDrop, float walk)
    {
        var rules = Rules ?? MatchRules.Tv;
        var toCorner = spot - self.PelvisPosition;
        toCorner.Y = 0f;
        var distance = toCorner.Length();
        var move = distance > rules.CornerArrive ? Vector3.Normalize(toCorner) * MathF.Min(1f, distance / rules.CornerSlowDown) * walk : Vector3.Zero;
        var low = guardDrop * self.ArmReach;
        return new FighterCommand(move, opponent.ChestPosition - self.ChestPosition,
            new HandCommand(AiControl.Guard(Hand.Left, self.ArmReach) + low, false),
            new HandCommand(AiControl.Guard(Hand.Right, self.ArmReach) + low, false));
    }

    private void EndRound(bool cpuWon, string reason)
    {
        if (RoundOver)
        {
            return;
        }

        if (cpuWon)
        {
            CpuWins++;
        }
        else
        {
            PlayerWins++;
        }

        _roundOverTimer = RoundResetDelay;
        FinishReason = reason;
        Call("SHOBUARI", FlagSignal.Award, cpuWon ? Cpu : Player);
        RecentBell = RoundBell.End;
        ShowMessage($"{reason}  {(cpuWon ? $"{BlueLabel} WINS" : $"{RedLabel} WIN")}", RoundResetDelay);
    }

    private bool _settling;

    /// <summary>
    /// 世界を作った直後の助走（映像の始めで、生成直後の T 字の姿勢を映さないため）: <paramref name="seconds"/> だけ、両者をその場で構えさせて世界を回す。
    /// 姿勢は書かない（構えの目標を最初の歩から出し、体がバネでそこへ追いつくまで待つだけ）。試合の時計・打撃・ボットの乱数は進めない。
    /// コンストラクタから呼ぶ（<see cref="BoxingCorners.SettleSeconds"/>）ので、同じ種・同じ角から作り直した試合（リプレイ・影の試合）も同じ助走をして一致する。
    /// </summary>
    private void Settle(float seconds)
    {
        _settling = true;
        try
        {
            var steps = (int)MathF.Ceiling(seconds * 60f);
            for (var i = 0; i < steps; i++)
            {
                Step(default, 1f / 60f);
            }
        }
        finally
        {
            _settling = false;
        }
    }

    private void SettleStep(float dt)
    {
        RecentBell = RoundBell.None;
        var substeps = Math.Max(1, (int)MathF.Ceiling((dt * SubstepRate) - 1e-3f));
        var sub = dt / substeps;
        for (var i = 0; i < substeps; i++)
        {
            Substep(default, null, sub);
        }
    }

    /// <summary>
    /// ラウンドを作り直す。Aigis では剛体の削除がハンドル再利用で危険（architecture.md risk 4）なので、
    /// ワールドごと作り直す（体の状態もラウンドごとに新品）。
    /// </summary>
    private void StartRound()
    {
        // 呼ぶ順は固定（試合の再現がこの順に依る）: 世界（L2）→ 選手 → 体 → 持ち物 → 操作元 → 規則の初期化（L6）。
        var surface = BuildRoundWorld();
        var (playerTuning, cpuTuning, otherTunings) = SpawnRoundFighters(surface);
        BuildRoundBodies(playerTuning, cpuTuning, otherTunings);
        ResetRoundScratch();
        BearWounds();
        ArmRoundFighters();
        Dress();
        BuildRoundControls();
        ResetRoundRules(surface.Y);
    }

    /// <summary>前のラウンドの世界・持ち物の記録を捨て、物理ワールドとリング（と部屋の当たり）を作る。リングの面の中心を返す。</summary>
    private Vector3 BuildRoundWorld()
    {
        var worldStart = StepProfile.Begin();
        _perception.Clear();
        _perceived.Clear();
        _world?.Dispose();
        _weapons.Clear(); // 武器は世界ごと消える
        _plasmaGripped.Clear();
        _bullets.Clear(); // 飛んでいる弾も、銃の指令も世界と一緒に捨てる
        _firearmCommands.Clear();
        _smoke.Clear();
        _tracers.Clear();
        _connectedAt.Clear();
        _holdable.Clear();
        EndBreakActions(); // 休みの小物・入力元も世界と一緒に捨てる
        _recentCuts.Clear();
        _beforeStep.Clear();
        RestartContactIntervals();
        _resumeHold = 0f;
        _wasCounted.Clear();
        _blackout.Clear();
        _neutralCorners.Clear();
        _round++;
        _world = new PhysicsWorld(conserveAngularMomentum: _tuning.JointDrive, totalFriction: _tuning.TotalFriction);
        if (HasRing)
        {
            LivingRoom.AddColliders(_world, Layout);
            _ring = new Ring(_world, Layout, RingSurfaceHeight, LivingRoom.PhysicsStageBase);
        }
        else
        {
            _ring = Ring.Bare(Layout.Center, Layout.Size, RingSurfaceHeight); // 足場だけの会場: 部屋もリングも作らず、部品の位置の基準だけ
        }

        var surface = _ring.SurfaceCenter;
        // 会場の部品（docs/plans/STAGES_PLAN.md）: リングの後に、並びの順で静的な箱を足す。部品の無い会場は何も足さない（今までの試合と同じ）。
        VenueVisuals = _corners.Venue is { } venue ? Venues.VenueBuilder.AddPieces(_world, venue, surface) : [];
        Terrain = Venues.Terrain.For(_corners.Venue, Layout, surface);
        BuildBelts(_corners.Venue, surface); // 動く床（段 S1b）
        BuildGimmicksBeforeFighters(); // 会場の仕掛け（プレス・電車…）
        // 練習の場面だけ: サンドバッグを吊る（docs/plans/BOXER_TRAINING_PLAN.md）。試合（Training が null）の世界には何も足さない。
        Bag = _corners.Training?.Bag is { } bag ? Training.HeavyBag.Build(_world, bag, surface) : null;
        StepProfile.End(StepProfile.Slot.RoundWorld, worldStart);
        return surface;
    }

    /// <summary>
    /// 生む足の位置 <paramref name="feet"/>（床の高さ）を、会場の部品の上なら部品の上面へ上げる（<see cref="Venues.VenueBuilder.SpawnHeight"/>。生成の位置だけ）。
    /// 会場が無ければそのまま返す（今までの試合と同じ値）。
    /// </summary>
    private Vector3 OnVenue(Vector3 feet) =>
        _corners.Venue is not null ? feet with { Y = Terrain.SpawnHeight(feet, feet.Y) } : feet;

    /// <summary>部屋とリングを作る試合か（会場が無いか、会場の <see cref="Venues.Venue.Ring"/> が真）。</summary>
    public bool HasRing => _corners.Venue?.Ring != false;

    /// <summary>足の下の当たりの面（床の衝撃・破片・生成・ボットの地形の読み。<see cref="Venues.Terrain"/>）。ラウンドごとに作り直す。</summary>
    public Venues.Terrain Terrain { get; private set; } = null!;

    /// <summary>
    /// 席 <paramref name="seat"/> の始めの足の位置（会場の <see cref="Venues.Venue.Starts"/>、リングの面の中心から）。無ければ null。
    /// </summary>
    private Vector3? VenueStart(int seat) => _corners.Venue?.StartOf(seat) is { } start ? _ring.SurfaceCenter + start : null;

    /// <summary>
    /// 席 <paramref name="seat"/> の休む所: 会場に始めの立ち位置があればそこ、無ければリングのコーナー（<see cref="RingLayout.SeatCorner"/>）。
    /// </summary>
    private Vector3 SeatSpot(int seat, IReadOnlyList<Vector2> footprint) =>
        VenueStart(seat) ?? Layout.SeatCorner(seat, _fighters.Length, footprint);

    /// <summary>
    /// ダウンを取った側が数えている間に下がる所: 会場に始めの立ち位置があれば、倒れた相手 <paramref name="awayFrom"/> からいちばん遠い立ち位置
    /// （リングのニュートラルコーナーと同じ考え: 倒れた相手からいちばん遠い場の隅）。無ければリングのニュートラルコーナー。
    /// </summary>
    private Vector3 NeutralSpot(Vector3 awayFrom, IReadOnlyList<Vector2> footprint)
    {
        if (_corners.Venue?.Starts is not { } starts)
        {
            return Layout.NeutralCorner(awayFrom, footprint);
        }

        static float Flat(Vector3 p, Vector3 q) => new Vector2(p.X - q.X, p.Z - q.Z).LengthSquared();
        return Enumerable.Range(0, starts.Length).Select(k => VenueStart(k)!.Value).MaxBy(s => Flat(s, awayFrom));
    }

    /// <summary>
    /// 場から出たか: リングの会場はリングの縁（<see cref="Ring.IsOut"/>: 腰がリングの面より下）、会場に <see cref="Venues.Venue.OutBelow"/> があれば、
    /// 腰がその高さより下で、体が落ちきって止まった（重心の速さが <see cref="OutSettledSpeed"/> より遅い）とき。落ちる途中で決めると、床の衝撃（材料の壊れ方）を
    /// 効かせる前にラウンドが終わる（終わった後は衝撃を測らない）。
    /// </summary>
    private bool IsOut(Fighter fighter)
    {
        if (_corners.Venue?.OutBelow is { } below)
        {
            return fighter.PelvisPosition.Y < _ring.SurfaceHeight + below && fighter.CenterOfMassVelocity.Length() < OutSettledSpeed;
        }

        return HasRing && _ring.IsOut(fighter.PelvisPosition);
    }

    /// <summary>落ちきったとみなす重心の速さ [m/s]（転がり・跳ねが収まった: 歩く速さの半分ほど）。</summary>
    private const float OutSettledSpeed = 0.5f;

    /// <summary>場から出たときの決着の名前（リングならリングアウト、足場の会場なら落ちた）。</summary>
    private string OutCall => HasRing ? "RING OUT" : "FELL";

    /// <summary>席ごとの始めの位置・向きを決め、選手（剛体の人形）を生む。体の調整値（赤・青・席ごと）を返す。</summary>
    private (FighterTuning Player, FighterTuning Cpu, FighterTuning[] Others) SpawnRoundFighters(Vector3 surface)
    {
        var spawnStart = StepProfile.Begin();
        // コーナーから始める試合は、赤・青の休むコーナー（四角は手前左・奥右、檻は 240°・60° の頂点の側）の対角線の上で、互いに向き合う（生成の向きは +Z が 0、Y 軸まわり）。
        // ここでは仮に角の近くへ生み、持ち物を持たせてから、体と持ち物の輪郭が縁に触れない所へ移す（PlaceAtCorner）。
        // コーナーから始めない形（ドリル）は、中央で StartGap だけ離れて Z 軸の上で向き合う。
        // バトルロイヤル（3 人以上）は、席ごとの頂点（RingLayout.SeatCorner）から全員が場の中心を向いて始める（コーナーから始めない形は無い）。
        var seats = _corners.Seats;
        var redCorner = Layout.SeatCorner(0, seats, []);
        var blueCorner = Layout.SeatCorner(1, seats, []);
        var (redFeet, blueFeet, redYaw) = VenueStart(0) is { } redStart && VenueStart(1) is { } blueStart
            ? (OnVenue(redStart), OnVenue(blueStart), MathF.Atan2(blueStart.X - redStart.X, blueStart.Z - redStart.Z)) // 会場の始めの立ち位置から向き合う
            : Layout.FromCorners
            ? (OnVenue(redCorner with { Y = surface.Y }), OnVenue(blueCorner with { Y = surface.Y }), MathF.Atan2(blueCorner.X - redCorner.X, blueCorner.Z - redCorner.Z))
            : (OnVenue(surface - new Vector3(0f, 0f, Layout.StartGap * 0.5f)), OnVenue(surface + new Vector3(0f, 0f, Layout.StartGap * 0.5f)), 0f);
        var blueYaw = redYaw + MathF.PI;
        float FacingCenter(Vector3 feet) => MathF.Atan2(surface.X - feet.X, surface.Z - feet.Z);
        if (seats > 2)
        {
            (redFeet, blueFeet) = (OnVenue(redCorner with { Y = surface.Y }), OnVenue(blueCorner with { Y = surface.Y }));
            (redYaw, blueYaw) = (FacingCenter(redFeet), FacingCenter(blueFeet));
        }

        // VR のプレイヤーには、手触りの調整が終わるまでスタミナの疲れを効かせない（FighterTuning.PlayerFatigue）。
        var concussionSpin = _tuning.ConcussionSpin * (Rules?.ConcussionSpinScale ?? 1f);
        var playerTuning = (_tuning.PlayerFatigue ? _tuning : _tuning with { StaminaFatigue = false })
            with { Build = _corners.PlayerBody ?? _tuning.Build, ConcussionSpin = concussionSpin };
        var cpuTuning = _tuning with { Build = _corners.CpuBody ?? _tuning.Build, ConcussionSpin = concussionSpin };
        if (!_corners.Referee)
        {
            // レフェリーなし: 倒れた相手を打ち下ろせるよう、腰を落とせる深さを広げる（レフェリーありの試合の体は変わらない）。
            playerTuning = playerTuning with { MaxCrouch = playerTuning.GroundCrouch };
            cpuTuning = cpuTuning with { MaxCrouch = cpuTuning.GroundCrouch };
        }

        Player = Fighter.Spawn(_world, playerTuning, "player", redFeet, redYaw);
        Cpu = Fighter.Spawn(_world, cpuTuning, "cpu", blueFeet, blueYaw);
        var others = _corners.Others ?? [];
        var otherTunings = new FighterTuning[others.Count];
        _others = new Fighter[others.Count];
        for (var k = 0; k < others.Count; k++)
        {
            var tuning = _tuning with { Build = others[k].Body ?? _tuning.Build, ConcussionSpin = concussionSpin };
            otherTunings[k] = _corners.Referee ? tuning : tuning with { MaxCrouch = tuning.GroundCrouch };
            var feet = OnVenue(VenueStart(k + 2) ?? (Layout.SeatCorner(k + 2, seats, []) with { Y = surface.Y }));
            _others[k] = Fighter.Spawn(_world, otherTunings[k], $"seat{k + 2}", feet, FacingCenter(feet));
        }

        _crowdTunings = SpawnCrowd(surface); // 会場の NPC（段 S4。いなければ何も足さない）
        SpawnOfficial(surface);
        StepProfile.End(StepProfile.Slot.RoundSpawn, spawnStart);
        return (playerTuning, cpuTuning, otherTunings);
    }

    /// <summary>席の身なり（防具を着けるなら、裸の体に防具と道着を着せる: <see cref="Armor"/>）。</summary>
    private Outfit? KitOf(int seat) => _corners.Armor != ArmorKind.None ? null : _corners.RedKit(seat) ? Outfit.RedCorner : Outfit.BlueCorner;

    /// <summary>選手の体（ボクセル・顔・服）と皮を作る。</summary>
    private void BuildRoundBodies(FighterTuning playerTuning, FighterTuning cpuTuning, FighterTuning[] otherTunings)
    {
        var others = _corners.Others ?? [];
        var bodiesStart = StepProfile.Begin();
        var playerModel = Models.GetOrAdd((playerTuning.HalfExtents, _tuning.ModelSubdivisions), key => BoxerModel.Build(key.Item1, key.Item2));
        var cpuModel = Models.GetOrAdd((cpuTuning.HalfExtents, _tuning.ModelSubdivisions), key => BoxerModel.Build(key.Item1, key.Item2));
        PlayerSkin = new BoxerSkin(playerModel, Player, playerTuning);
        // 体の形はローポリのモデル（頭・胸・腕の形）。その内側をボクセルで埋める。トランクスはグローブと同じコーナーの色。
        // 顔はボットのリングネームから（同じボットはいつも同じ顔）。人が操る赤コーナーは名前が無ければ既定の顔。
        var playerLook = _corners.PlayerLook ?? (_corners.PlayerName is { } redName ? FaceLook.For(Bots.BotNames.RingNameOf(redName)) with { Parts = _corners.PlayerFace ?? FaceParts.For(redName) } : null);
        var cpuLook = _corners.CpuLook ?? (FaceLook.For(Bots.BotNames.RingNameOf(_corners.CpuName)) with { Parts = _corners.CpuFace ?? FaceParts.For(_corners.CpuName) });
        // 顔の層の形（部品）: 名簿のキャラは自分の顔（PlayerFaceSpec / CpuFaceSpec）、無ければ見た目の髪型・眉・ひげと名前から（FaceSpec.FromLook）。
        var limbBendStrength = Rules?.LimbBendStrengthScale ?? (LimbBendProbeScale > 0f ? LimbBendProbeScale : 1f);
        Player.Voxels = new BoxerBody(Player, _world, playerTuning, playerModel, KitOf(0), BoxerVoxelOverrides.Shipped, playerLook,
            _corners.PlayerFaceSpec ?? (playerLook is null ? null : FaceSpec.FromLook(playerLook, _corners.PlayerLabel ?? _corners.PlayerName ?? "player")), limbBendStrength, Armor.Of(_corners.Armor, _corners.RedKit(0)));
        Cpu.Voxels = new BoxerBody(Cpu, _world, cpuTuning, cpuModel, KitOf(1), BoxerVoxelOverrides.Shipped, cpuLook,
            _corners.CpuFaceSpec ?? FaceSpec.FromLook(cpuLook, _corners.CpuLabel ?? _corners.CpuName), limbBendStrength, Armor.Of(_corners.Armor, _corners.RedKit(1)));
        Player.RefreshVoxelMass();
        Cpu.RefreshVoxelMass();
        _otherSkins = new BoxerSkin[others.Count];
        for (var k = 0; k < others.Count; k++)
        {
            // 追加の席: 赤・青と同じ作り。トランクス・グローブは席の番号で赤・青の交互（6 色の材質は無い。docs/DEBT.md）。
            var entrant = others[k];
            var model = Models.GetOrAdd((otherTunings[k].HalfExtents, _tuning.ModelSubdivisions), key => BoxerModel.Build(key.Item1, key.Item2));
            var look = entrant.Look ?? (FaceLook.For(Bots.BotNames.RingNameOf(entrant.Name)) with { Parts = FaceParts.For(entrant.Name) });
            _others[k].Voxels = new BoxerBody(_others[k], _world, otherTunings[k], model, _corners.RedKit(k + 2) ? Outfit.RedCorner : Outfit.BlueCorner, BoxerVoxelOverrides.Shipped, look,
                entrant.Face ?? FaceSpec.FromLook(look, entrant.Label), limbBendStrength);
            _others[k].RefreshVoxelMass();
            _otherSkins[k] = new BoxerSkin(model, _others[k], otherTunings[k]);
        }
        BuildCrowdBodies(_crowdTunings, limbBendStrength);
        BuildOfficialBody(limbBendStrength);
        StepProfile.End(StepProfile.Slot.RoundBodies, bodiesStart);
        CpuSkin = new BoxerSkin(cpuModel, Cpu, cpuTuning);
    }

    /// <summary>破片・手の傷・持ち物の記録を、新しい選手に合わせて空にする（`_fighters` を作り直す）。</summary>
    private void ResetRoundScratch()
    {
        // 破片はリングの上ならリングの面、その外は箱庭の台座・ローテーブルの天板、さらに外は床で止まる。
        _debris.Clear();
        _impacts.Clear();
        _wounds.Clear();
        _plasmaFlashes.Clear();
        _blood.ClearDrops();
        var terrain = Terrain;
        _debris.GroundAt = terrain.GroundAt; // 部品の無いリングの会場では LivingRoom.GroundAt と同じ値
        _debris.Gravity = 9.81f * _tuning.DebrisGravityScale;
        _fighters = [Player, Cpu, .. _others];
        _bodies = [.. _fighters, .. Bystanders]; // 物理と当たりを回す並び: 選手の後に会場の NPC と主審
        _wielders.Clear();
        _handLedgers.Clear(); // 選手は作り直した（手の傷も新しい体のもの）
        _deadHands.Clear();
        _untilApart.Clear();
        _apartCheckedAt = -1f;
        _reach.Clear();
        _fullReach.Clear();
        _wieldHand.Clear();
        _weaponCooldown.Clear();
        _selfCooldown.Clear();
        _spawnGrace.Clear();
        _spawnOverlaps.Clear();
        _rest.Clear();
        _envelopes.Clear();
        _disturbed.Clear();
        ClearFloating();
    }

    /// <summary>武器を握らせ（または VR では浮かせ）、はめる物をはめ、コーナーへ置く。</summary>
    private void ArmRoundFighters()
    {
        var others = _corners.Others ?? [];
        var armStart = StepProfile.Begin();
        if (_corners.PlayerWeapon is { } playerWeapon)
        {
            if (FloatsFor(Player, playerWeapon))
            {
                FloatWeapon(Player, playerWeapon); // VR: 手に持たせず、目の前に浮かせて置く（BoxingGame.Floating.cs）
            }
            else
            {
                ArmWounded(Player, playerWeapon, _corners.PlayerTwoHanded, _corners.PlayerWounds);
            }
        }

        if (_corners.CpuWeapon is { } cpuWeapon)
        {
            ArmWounded(Cpu, cpuWeapon, _corners.CpuTwoHanded, _corners.CpuWounds);
        }

        for (var k = 0; k < others.Count; k++)
        {
            if (others[k].Weapon is { } weapon)
            {
                Arm(_others[k], weapon, others[k].TwoHanded);
            }
        }

        if (_corners.VoxelGloves)
        {
            // 浮いた武器を取りに行く手は素手（グローブの手は握れない）。
            Wear(Player, _corners.PlayerWeapon is { } floated && FloatsFor(Player, floated) && _corners.PlayerWear == MiniRing.Weapons.HandWear.Glove ? MiniRing.Weapons.HandWear.None : _corners.PlayerWear);
            Wear(Cpu, _corners.CpuWear);
            for (var k = 0; k < others.Count; k++)
            {
                Wear(_others[k], others[k].Wear);
            }
        }

        _footprints.Clear();
        for (var seat = 0; seat < _fighters.Length; seat++)
        {
            PlaceAtCorner(_fighters[seat], seat);
        }

        // 会場の床の拾える物（docs/GRAB.md）: 選手の持ち物の後に、並びの順で置く。物の無い会場は何も足さない。
        foreach (var prop in _corners.Venue?.Props ?? [])
        {
            AddWeapon(prop.WeaponKind, _ring.SurfaceCenter + prop.CenterVector, prop.Orientation);
        }

        ArmCrowd(); // 会場の NPC の持ち物（店員のトレイ）と素手
        ArmOfficial();
        BuildGimmicksAfterFighters(); // 会場の仕掛け（壁・崩れる物・鉄球…）: 拾える物・NPC の持ち物の後

        StepProfile.End(StepProfile.Slot.RoundArm, armStart);
    }

    /// <summary>赤・青・席ごとの操作元（ボット・外部）を作り、前のラウンドから覚えたことを引き継がせる。</summary>
    private void BuildRoundControls()
    {
        var others = _corners.Others ?? [];
        var controlStart = StepProfile.Begin();
        // 前のラウンドの操作元から、覚えたことを引き継がせる（学ぶボット。IFighterControl.CarryOver）。
        var previousCpu = _round > 1 ? _cpuControl : null;
        var previousPlayer = _playerControl;
        var cpuSeed = _seed + _round;
        _cpuControl = WeaponBot(_corners.CpuWeapon, _corners.CpuWeaponStyle, Cpu, cpuSeed, _corners.CpuWear, _corners.CpuTwoHanded) ?? _corners.Cpu(cpuSeed);
        var playerSeed = (_seed * 7919) + _round;
        _playerControl = _corners.RedBotStyle is { } style ? WeaponBot(_corners.PlayerWeapon, _corners.PlayerWeaponStyle, Player, playerSeed, _corners.PlayerWear, _corners.PlayerTwoHanded) ?? new Bots.BoxerBot(style, playerSeed) : _corners.Player?.Invoke(playerSeed);
        // 主審のいる試合は、主審が倒れると規則が無くなるので、始めから包んでおく（攻めてよいかは FighterSense.MayStrikeDowned が決める）。
        var groundFight = !_corners.Referee || _official is not null;
        if (groundFight)
        {
            // レフェリーなし: ボットは倒れた相手への攻め（GroundStrike）を足す。レフェリーありの試合には何も足さない（振る舞いも記録も今のまま）。
            if (!_corners.ExternalBlue && _cpuControl is not (IntentControl or ExternalControl or Bots.PassiveControl))
            {
                _cpuControl = GroundStriking(_cpuControl, Cpu, WithWeaponGround(GroundStyle(_corners.CpuStyle), _corners.CpuWeaponStyle, _corners.CpuWeapon), _corners.CpuWeapon, _corners.CpuTwoHanded, cpuSeed);
            }

            if (_playerControl is not null and not (IntentControl or ExternalControl or Bots.PassiveControl))
            {
                _playerControl = GroundStriking(_playerControl, Player, WithWeaponGround(GroundStyle(_corners.RedBotStyle ?? _corners.PlayerStyle), _corners.PlayerWeaponStyle, _corners.PlayerWeapon), _corners.PlayerWeapon, _corners.PlayerTwoHanded, playerSeed);
            }
        }

        // キャラの脳（パッケージの mind/*.luau）: 教科書と教育のボットを包む。rand() の種はボットの種から（§1.6）。
        // 外から入れる入力（プレイヤー・ホスト・抵抗しない相手）は脳で包まない: 脳はキャラのボットの判断を差し替える物。
        if (_corners.CpuScript is { } cpuScript && _cpuControl is not (IntentControl or ExternalControl or Bots.PassiveControl or StandGuard))
        {
            _cpuControl = Brains.BrainControl.Wrap(_cpuControl, cpuScript, cpuSeed, _corners.CpuMindParams);
        }

        if (_corners.PlayerScript is { } playerScript && _playerControl is not (null or IntentControl or ExternalControl or Bots.PassiveControl or StandGuard))
        {
            _playerControl = Brains.BrainControl.Wrap(_playerControl, playerScript, playerSeed, _corners.PlayerMindParams);
        }

        // 脳（ファイターのスクリプト、docs/plans/LUAU_BRAIN_PLAN.md）: 作った操作元を包む（赤は true）。包みは CarryOver を中へ渡す。
        if (_corners.Mind is { } mind)
        {
            _cpuControl = mind(_cpuControl, false);
            _playerControl = _playerControl is null ? null : mind(_playerControl, true);
        }

        if (previousCpu is not null)
        {
            _cpuControl.CarryOver(previousCpu);
        }

        if (previousPlayer is not null)
        {
            _playerControl?.CarryOver(previousPlayer);
        }

        // 追加の席の操作元（いつもボット）: 武器を握るならその武器のボット、無ければスタイルの BoxerBot。種は席ごと。
        var previousOthers = _otherControls;
        _otherControls = new IFighterControl?[others.Count];
        for (var k = 0; k < others.Count; k++)
        {
            var entrant = others[k];
            var seed = unchecked((_seed * 104729) + ((k + 2) * 7919) + _round);
            IFighterControl control = WeaponBot(entrant.Weapon, entrant.WeaponStyle, _others[k], seed, entrant.Wear, entrant.TwoHanded) ?? new Bots.BoxerBot(entrant.Style, seed);
            if (groundFight)
            {
                control = GroundStriking(control, _others[k], WithWeaponGround(GroundStyle(entrant.Style), entrant.WeaponStyle, entrant.Weapon), entrant.Weapon, entrant.TwoHanded, seed);
            }

            if (k < previousOthers.Length && previousOthers[k] is { } previous)
            {
                control.CarryOver(previous);
            }

            _otherControls[k] = control;
        }

        StepProfile.End(StepProfile.Slot.RoundControl, controlStart);
    }

    /// <summary>試合の規則の状態（ゴング・メッセージ・ラウンドの残り・決着）を始めに戻す（L6）。</summary>
    private void ResetRoundRules(float surfaceY)
    {
        ResetSeats(surfaceY);
        _roundOverTimer = 0f;
        LastHit = null;
        _preStepGloveVelocity.Clear();
        _preStepBodies.Clear();
        _hitCooldown.Clear();
        _kickCooldown.Clear();
        _elbowCooldown.Clear();
        _elbowFiltered.Clear();
        _kickFiltered.Clear(); // 世界ごと作り直すので、切った組も消える
        // 試合の始め（入場してから最初のゴングまで）の間 IntroSeconds があれば、ゴングはその後（UpdateMatch）。
        InIntro = Rules is { IntroSeconds: > 0f };
        IntroLeft = InIntro ? Rules!.IntroSeconds : 0f;
        ShowMessage(InIntro ? string.Empty : Rules is null ? "FIGHT!" : "ROUND 1", InIntro ? 0f : 1.5f);
        _startBellPending = !InIntro;
        if (!InIntro)
        {
            Call("HAJIME", FlagSignal.Lowered);
        }

        _suppliedAfterRound.Clear();
        _supplies.Clear();
        _regrowClock = 0f;
        _stuckTime = 0f;
        RegrowingWhileStuck = false;
        _grazeArmed.Clear();
        MatchRound = 1;
        RoundLeft = Rules?.RoundSeconds ?? 0f;
        RestartMatchClock();
        InBreak = false;
        MatchOver = false;
        Decision = null;
        FinishReason = null;
        ResetPoints();
        _roundFadeIn = _round > 1 ? RoundFadeSeconds : 0f; // 作り直した後は暗いところから明ける（最初のラウンドは暗くしない）
    }

    /// <summary>
    /// 直近の <see cref="Step"/> で鳴ったゴング（ホストの音用。試合には響かない）。ラウンドの始まりは、そのラウンドの最初の <see cref="Step"/> で
    /// <see cref="RoundBell.Start"/>、終わり（K.O.・リングアウト）は終わった <see cref="Step"/> で <see cref="RoundBell.End"/>。
    /// </summary>
    public RoundBell RecentBell
    {
        get => _official is null ? field : RoundBell.None; // 主審のいる試合はゴングを鳴らさず、声で始めて声で終わる
        private set;
    }

    private bool _startBellPending;

    private void ShowMessage(string text, float seconds)
    {
        _roundMessage = text;
        _messageTimer = seconds;
    }

    /// <summary>
    /// 倒れた相手への好み（<c>Ground*</c>）を持つスタイル: コーナーの解決済みのスタイル（名簿のキャラクターなら教育を重ねたもの）、無ければボクサー。
    /// 武器のボット（BoxerBot ではない）にも、そのスタイルの好み（空手の踏みつけなど）を効かせる。名前では引き直さない。
    /// </summary>
    private static Bots.BotStyle GroundStyle(Bots.BotStyle? resolved) => resolved ?? Bots.BotCatalog.Boxer;

    /// <summary>
    /// 武器を握るなら、とどめの経路は武器の教科書（<see cref="Bots.WeaponStyle.Ground"/>。キャラの教育を重ねた物があればそれ）の値。武器の長さ・重さ・握りで合う経路が違うので、
    /// 武器の側に持つ（2026-11-24、退避していた shelf/ground-weapon-finish から移した）。無ければスタイルの値のまま。
    /// </summary>
    private static Bots.BotStyle WithWeaponGround(Bots.BotStyle style, Bots.WeaponStyle? weaponStyle, MiniRing.Weapons.WeaponKind? weapon)
    {
        var textbook = weaponStyle ?? (Bots.WeaponCatalog.HasBot(weapon) ? Bots.WeaponCatalog.Textbook(weapon!.Value) : null);
        return textbook?.Ground is { } ground ? style with { Ground = ground.Validated() } : style;
    }

    /// <summary>ボットに倒れた相手への攻めを足す（武器を握る側は、その武器の長さ・握りで）。</summary>
    private static IFighterControl GroundStriking(IFighterControl bot, Fighter self, Bots.BotStyle style, MiniRing.Weapons.WeaponKind? weapon, bool twoHanded, int seed)
    {
        if (weapon is { } gun && MiniRing.Weapons.Weapon.IsFirearm(gun))
        {
            return bot; // 銃を持つ者は、倒れた相手にも同じ狙いで撃つ（MayStrikeDowned）。込め直しの途中で銃を振り上げさせない
        }

        var tool = Bots.GroundTool.Fist;
        var club = false;
        if (weapon is { } kind && !MiniRing.Weapons.Weapon.IsWorn(kind))
        {
            var length = MiniRing.Weapons.Weapon.TipOf(kind).X - MiniRing.Weapons.Weapon.GripOf(kind).X;
            var spacing = !twoHanded ? 0f : Bots.FormSwordsman.Handles(kind) ? Bots.FormSwordsman.Spacing(kind) : MiniRing.Weapons.Weapon.HandSpacing / self.ArmReach;
            tool = new Bots.GroundTool(length / self.ArmReach, twoHanded, spacing);
            club = MiniRing.Weapons.Weapon.HandlingOf(kind) is MiniRing.Weapons.WeaponKind.WoodenClub or MiniRing.Weapons.WeaponKind.Bat;
        }

        return new Bots.GroundStriker(bot, bot is Bots.BoxerBot boxer ? boxer.Style : style, tool, seed ^ 0x2a2a, club);
    }

    private IFighterControl? ControlOf(Fighter fighter) => fighter == Cpu ? _cpuControl
        : Array.IndexOf(_others, fighter) is var k and >= 0 ? _otherControls[k]
        : IsBystander(fighter) ? null // 会場の NPC の頭は当たりを聞かない（赤の入力元に NPC の当たりを伝えない）
        : _playerControl;

    /// <summary>入力元に渡す、<paramref name="self"/> から見た状況。</summary>
    public static FighterSense Sense(Fighter self, Fighter opponent)
    {
        ArgumentNullException.ThrowIfNull(self);
        ArgumentNullException.ThrowIfNull(opponent);
        return new FighterSense(self.Frame, self.ArmReach, opponent.HeadPosition, opponent.ChestPosition,
            opponent.State == FighterState.Standing, self.HeadPosition,
            new GloveSense(opponent.GloveCenter(Hand.Left), opponent.GloveVelocity(Hand.Left)),
            new GloveSense(opponent.GloveCenter(Hand.Right), opponent.GloveVelocity(Hand.Right)),
            opponent.ChestVelocity,
            new BodySense(opponent.ShoulderPosition(Hand.Left), opponent.ShoulderPosition(Hand.Right), opponent.PelvisPosition),
            self.Faintness, OpponentTargets: opponent.AsTarget, SelfStamina: self.Stamina,
            SelfVision: self.Vision, OpponentVision: opponent.Vision,
            OpponentArmReach: opponent.ArmReach, OpponentDowned: opponent.State != FighterState.Standing, SelfDowned: self.State != FighterState.Standing,
            SelfBuild: self.SeenBuild, OpponentBuild: opponent.SeenBuild, // 組織の状態は見えない（寸法だけ）
            SelfLegLeft: self.LegBodyOf(Hand.Left), SelfLegRight: self.LegBodyOf(Hand.Right),
            SelfInjury: self.Injury(felt: true), OpponentInjury: opponent.Injury(felt: false), OpponentWinded: opponent.Winded, Grapple: GrappleSenseOf(self, opponent),
            SelfLegOxygenLeft: self.LegOxygen(Hand.Left), SelfLegOxygenRight: self.LegOxygen(Hand.Right),
            SelfBody: new BodySense(self.ShoulderPosition(Hand.Left), self.ShoulderPosition(Hand.Right), self.PelvisPosition),
            SelfChin: self.AsTarget.Point(AimGoal.Chin, 0.5f * (opponent.ShoulderPosition(Hand.Left) + opponent.ShoulderPosition(Hand.Right))) ?? self.HeadPosition);
    }

    // ── 試合の時刻と点（戦略の層の入力 MatchSense。読むだけで、試合の物理には響かない）──

    /// <summary>このラウンドの、試合が動いていた時間 [s]（休み・ダウンの数え・一呼吸の間は進めない）。</summary>
    private float _roundElapsed;

    /// <summary>打ち合いの無い時間 [s]: どちらかの得点（受けたダメージの合計）が最後に動いてから。</summary>
    private float _quiet;

    /// <summary>前の歩の両者の受けたダメージの合計（得点が動いたかを見る）。</summary>
    private float _scoredBefore;

    /// <summary><paramref name="self"/> から見た試合の時刻と点（<see cref="MatchSense"/>。相手は今狙っている相手）。</summary>
    private MatchSense MatchSenseOf(Fighter self, Fighter opponent)
    {
        var mine = _downs[SeatOf(self)];
        var theirs = _downs[SeatOf(opponent)];
        return new MatchSense(
            RoundElapsed: _roundElapsed,
            RoundLength: Rules?.RoundSeconds ?? 0f,
            RoundsLeft: Rules is { } rules ? Math.Max(0, rules.Rounds - MatchRound) : 0,
            DamageLead: ScoredAgainst(opponent) - ScoredAgainst(self),
            DownLead: theirs - mine,
            Quiet: _quiet);
    }

    /// <summary>試合の時計と点の動きを 1 歩ぶん数える（物理の歩の後。試合が動いている歩だけ時計を進める）。</summary>
    private void CountMatchClock(bool live, float dt)
    {
        var scored = ScoredDamage();
        if (scored != _scoredBefore)
        {
            _quiet = 0f;
            _scoredBefore = scored;
        }
        else if (live)
        {
            _quiet += dt;
        }

        if (live)
        {
            _roundElapsed += dt;
        }
    }

    /// <summary>新しいラウンドの始まり: ラウンドの時計と打ち合いの無い時間を 0 から数え直す（ダウンの数は試合を通して残す）。</summary>
    private void RestartMatchClock()
    {
        _roundElapsed = 0f;
        _quiet = 0f;
        _scoredBefore = Player is null || Cpu is null ? 0f : ScoredDamage();
    }

    /// <summary>組み技のための見え方（<see cref="GrappleSense"/>）。</summary>
    public static GrappleSense GrappleSenseOf(Fighter self, Fighter opponent)
    {
        ArgumentNullException.ThrowIfNull(self);
        ArgumentNullException.ThrowIfNull(opponent);
        float Load(Fighter f, Hand h) => f.ElbowLockTorque(h) / MathF.Max(1e-6f, f.ElbowLigamentYield);
        return new GrappleSense(opponent.CenterOfMass, opponent.CenterOfMassVelocity, opponent.SupportMargin,
            opponent.ElbowPosition(Hand.Left), opponent.ElbowPosition(Hand.Right), opponent.WristPosition(Hand.Left), opponent.WristPosition(Hand.Right),
            opponent.AnklePosition(Hand.Left), opponent.AnklePosition(Hand.Right),
            self.IsHolding(Hand.Left), self.IsHolding(Hand.Right), self.IsGrabbed, Load(self, Hand.Left), Load(self, Hand.Right),
            Load(opponent, Hand.Left), Load(opponent, Hand.Right), self.SupportMargin,
            self.GrabGap(Hand.Left, opponent), self.GrabGap(Hand.Right, opponent));
    }

    public FighterSense PlayerSense => ArmedSense(Player, Cpu);

    /// <summary>CPU の入力元が今見ている物（調べもの・テスト用）。</summary>
    /// <remarks>扱いの同じ武器（ライトセーバー → 刀）は、その武器の型・教科書のボットで動かす（<see cref="MiniRing.Weapons.Weapon.HandlingOf(MiniRing.Weapons.WeaponKind)"/>）。</remarks>
    private IFighterControl? WeaponBot(Weapons.WeaponKind? weapon, Bots.WeaponStyle? style, Fighter self, int seed, MiniRing.Weapons.HandWear wear = MiniRing.Weapons.HandWear.Glove, bool twoHanded = false) =>
        // オリジナルの武器は、組み立ては扱いの武器と同じで、長さ・握りはその武器の値（種類をそのまま渡す）。
        weapon is { } kind && MiniRing.Weapons.WeaponDesign.Find(kind) is { } made ? WeaponBotByHandling(made.Handling, kind, FitToLength(style, made), self, seed, wear, twoHanded)
            : WeaponBotByHandling(MiniRing.Weapons.Weapon.HandlingOf(weapon), MiniRing.Weapons.Weapon.HandlingOf(weapon), style, self, seed, wear, twoHanded);

    /// <summary>こん棒の振りのボット（<see cref="Bots.ClubBot"/>）の間合いを、借りたこん棒との長さの差だけずらす。両手で握れない柄なら持ち替えも使わない。</summary>
    private static Bots.WeaponStyle FitToLength(Bots.WeaponStyle? style, MiniRing.Weapons.WeaponDesign made)
    {
        var own = style ?? Bots.WeaponCatalog.Textbook(made.Kind);
        return own with { ClubRange = Math.Clamp(own.ClubRange - Bots.FormSwordsman.LengthShortfall(made.Kind), 0.2817f, 3.380f), GripSwitch = made.TwoHandGrips is null ? null : own.GripSwitch };
    }

    private IFighterControl? WeaponBotByHandling(Weapons.WeaponKind? handling, Weapons.WeaponKind? weapon, Bots.WeaponStyle? style, Fighter self, int seed, MiniRing.Weapons.HandWear wear, bool twoHanded) => !_corners.UseWeaponBots ? null : handling switch
    {
        // 値は武器の教科書（style が null ならその武器の組み込みの教科書。キャラなら教育を重ねた物が corners に入っている）。
        // 刀・ロングソードを片手で握る（twoHanded が false。2026-12-13、ラボの片手持ち W5）なら、右手だけの型で（持たない手は腰）。
        MiniRing.Weapons.WeaponKind.Katana or MiniRing.Weapons.WeaponKind.Longsword when !twoHanded => Bots.FormSwordsman.Bot(weapon!.Value, seed, self.ArmReach, _tuning, style ?? Bots.WeaponCatalog.Textbook(weapon!.Value), oneHanded: true),
        MiniRing.Weapons.WeaponKind.Katana or MiniRing.Weapons.WeaponKind.Longsword or MiniRing.Weapons.WeaponKind.Staff or MiniRing.Weapons.WeaponKind.Jo or MiniRing.Weapons.WeaponKind.Bat => Bots.FormSwordsman.Bot(weapon!.Value, seed, self.ArmReach, _tuning, style ?? Bots.WeaponCatalog.Textbook(weapon!.Value)), // 刀・ロングソード・棒・バットは、その武器の型で
        // 片手剣・こん棒も型で動かす（右手の武器の経路 + 左手の物の経路）。左手の物（盾・グローブ）の見える大きさを、守りの覆う広さとして渡す。
        // 両手で握るこん棒は今までのボット（ClubBot）のまま: 片手の型は左手を守りへ出すので、両手の握りを離してしまう（2026-12-10）。
        // 片手のこん棒の ClubBot（振りの 3 型）は退避（2026-12-10、ラボの流れる型を既定に。ドリル・研究の道具は ClubBot を使い続ける）。
        // 持ち替える（教科書の GripSwitch。素手の戦士だけ）: 両手の ClubBot と片手の型の剣士を持ち、距離から握りの値の大小で持ち替える（GripSwitchBot）。
        MiniRing.Weapons.WeaponKind.WoodenClub when (style ?? Bots.WeaponCatalog.Textbook(weapon!.Value)) is { GripSwitch: { } switching } switchStyle =>
            new Bots.GripSwitchBot(Bots.ClubBot.FromStyle(switchStyle, seed),
                Bots.FormSwordsman.Bot(weapon!.Value, seed, self.ArmReach, _tuning, switchStyle, MiniRing.Weapons.Weapon.CoverRadiusOf(MiniRing.Weapons.HandWears.Kind(wear)) / self.ArmReach),
                switching, switchStyle.ClubRange, twoHanded),
        MiniRing.Weapons.WeaponKind.WoodenClub when twoHanded => Bots.ClubBot.FromStyle(style ?? Bots.WeaponCatalog.Textbook(weapon!.Value), seed),
        MiniRing.Weapons.WeaponKind.IronSword or MiniRing.Weapons.WeaponKind.WoodenClub => Bots.FormSwordsman.Bot(weapon!.Value, seed, self.ArmReach, _tuning, style ?? Bots.WeaponCatalog.Textbook(weapon!.Value), MiniRing.Weapons.Weapon.CoverRadiusOf(MiniRing.Weapons.HandWears.Kind(wear)) / self.ArmReach),
        // 銃: 失えば（落とした・銃身が折れて放した）拳で戦う。
        { } gunKind when MiniRing.Weapons.Weapon.IsFirearm(gunKind) =>
            Gunner(style ?? Bots.WeaponCatalog.Textbook(gunKind), seed),
        _ => null,
    };

    /// <summary>銃のボット。残った長さで捨てるかは教科書の値（銃は長さでなく銃身が無事かで決めるので 0）。</summary>
    private static Bots.DisarmedFallback Gunner(Bots.WeaponStyle style, int seed) =>
        new(new Bots.GunBot(style.Gun ?? new Bots.GunStyle(), seed), Bots.BotCatalog.Create(Bots.DisarmedFallback.FistStyle, seed), style.KeepReach);

    public FighterSense CpuSense => ArmedSense(Cpu, Player);


    /// <summary>
    /// 試合の状態のチェックサム（FNV-1a 64）: 全剛体の位置・姿勢・速度、両者の受けたダメージ、勝敗。
    /// リプレイが記録と同じ動きをしているかを、ビット単位で照合するのに使う。
    /// </summary>
    public ulong StateChecksum()
    {
        var hash = new StateHash();
        VisitState(ref hash);
        return hash.Value;
    }

    /// <summary>
    /// チェックサムに入る値を、順に名前（組・番号・欄）つきで <paramref name="sink"/> へ渡す（<see cref="StateChecksum"/> と statedump が同じ順で読む）。
    /// 組と欄の名前は <see cref="StateFields"/>。体の番号は剛体の id、選手・顔は <c>_fighters</c> の順、手は武器ごとの通し番号。
    /// </summary>
    internal void VisitState<TSink>(ref TSink sink)
        where TSink : struct, IStateSink
    {
        foreach (var body in _world.SnapshotDynamics())
        {
            sink.Add(StateGroup.Body, body.Id, 0, body.Position.X);
            sink.Add(StateGroup.Body, body.Id, 1, body.Position.Y);
            sink.Add(StateGroup.Body, body.Id, 2, body.Position.Z);
            sink.Add(StateGroup.Body, body.Id, 3, body.Orientation.X);
            sink.Add(StateGroup.Body, body.Id, 4, body.Orientation.Y);
            sink.Add(StateGroup.Body, body.Id, 5, body.Orientation.Z);
            sink.Add(StateGroup.Body, body.Id, 6, body.Orientation.W);
            sink.Add(StateGroup.Body, body.Id, 7, body.LinearVelocity.X);
            sink.Add(StateGroup.Body, body.Id, 8, body.LinearVelocity.Y);
            sink.Add(StateGroup.Body, body.Id, 9, body.LinearVelocity.Z);
        }

        for (var f = 0; f < _fighters.Length; f++)
        {
            var fighter = _fighters[f];
            sink.Add(StateGroup.Fighter, f, 0, fighter.Condition.TotalDamage);
            sink.Add(StateGroup.Fighter, f, 1, fighter.Condition.CleanHitsTaken);
            sink.Add(StateGroup.Fighter, f, 2, fighter.IsDead ? 1f : 0f);
            sink.Add(StateGroup.Fighter, f, 3, (float)fighter.State);
        }

        // 頭に重ねた顔の層（削れ・へこみ）。
        for (var f = 0; f < _fighters.Length; f++)
        {
            if (_fighters[f].Voxels?.Face is { } face)
            {
                sink.Add(StateGroup.Face, f, 0, face.Body.Grid.FilledCount);
                sink.Add(StateGroup.Face, f, 1, face.Body.Grid.Version);
            }
        }

        // 武器に重ねた手の格子（物 → 手の固定の順）。手が無ければ何も足さない（手の無い試合のチェックサムは変わらない）。
        var hand = 0;
        foreach (var weapon in _weapons)
        {
            for (var i = 0; i < weapon.Hands.Count; i++)
            {
                sink.Add(StateGroup.WeaponHand, hand, 0, weapon.Hands[i].Body.Grid.FilledCount);
                sink.Add(StateGroup.WeaponHand, hand, 1, weapon.Hands[i].Body.Grid.Version);
                hand++;
            }
        }

        // 銃の仕掛けと飛んでいる弾。銃が無ければ何も足さない（銃の無い試合のチェックサムは変わらない）。
        for (var i = 0; i < _weapons.Count; i++)
        {
            if (_weapons[i].Firearm is { } firearm)
            {
                sink.Add(StateGroup.Firearm, i, 0, firearm.Rounds);
                sink.Add(StateGroup.Firearm, i, 1, firearm.Chambered ? 1f : 0f);
                sink.Add(StateGroup.Firearm, i, 2, firearm.Shots);
                sink.Add(StateGroup.Firearm, i, 3, firearm.Action);
            }
        }

        for (var i = 0; i < _bullets.Count; i++)
        {
            sink.Add(StateGroup.Bullet, i, 0, _bullets[i].Position.X);
            sink.Add(StateGroup.Bullet, i, 1, _bullets[i].Position.Y);
            sink.Add(StateGroup.Bullet, i, 2, _bullets[i].Position.Z);
        }

        // 這う生き物。いなければ何も足さない。
        var crawler = 0;
        foreach (var nest in GimmickStates<IReadOnlyList<Gimmicks.Kinds.CrawlSighting>>())
        {
            foreach (var animal in nest)
            {
                sink.Add(StateGroup.Crawler, crawler, 0, animal.Head.X);
                sink.Add(StateGroup.Crawler, crawler, 1, animal.Head.Y);
                sink.Add(StateGroup.Crawler, crawler, 2, animal.Head.Z);
                sink.Add(StateGroup.Crawler, crawler, 3, animal.Eaten);
                sink.Add(StateGroup.Crawler, crawler, 4, (float)animal.Mood);
                crawler++;
            }
        }

        sink.Add(StateGroup.Match, 0, 0, PlayerWins);
        sink.Add(StateGroup.Match, 0, 1, CpuWins);
        sink.Add(StateGroup.Match, 0, 2, _round);
        if (_official is { } official)
        {
            sink.Add(StateGroup.Match, 0, 3, Lawless ? 1f : 0f);
            sink.Add(StateGroup.Match, 0, 4, (float)official.State);
        }
    }

    public void Dispose() => _world.Dispose();

    /// <summary>
    /// 運ぶ運動量のうち当たった部位に残る割合: 拳の速さに比例して <see cref="FighterTuning.FullStrikeSpeed"/> で
    /// <see cref="FighterTuning.StrikeShare"/> に達する（押し当てるだけの遅い拳は鋭さで 0）。
    /// </summary>
    private float StrikeShare(float speed)
        => _tuning.StrikeShare * PunchMechanics.Sharpness(speed) * Math.Clamp(speed / MathF.Max(1e-3f, _tuning.FullStrikeSpeed), 0f, 1f);

    private static Vector3 ClampLength(Vector3 v, float max)
    {
        var length = v.Length();
        return length > max ? v * (max / length) : v;
    }
}

/// <summary>ラウンドのゴング: 鳴らない・始まり・終わり。</summary>
public enum RoundBell
{
    None,
    Start,
    End,
}

/// <summary>拳が相手の体をかすめた（皮膚に触れる・ぎりぎりで外れた）瞬間。<paramref name="Speed"/> は拳の速さ [m/s]。</summary>
public readonly record struct GrazeEvent(Vector3 Position, float Speed);

/// <summary>
/// 骨が断たれて部位が切り離された瞬間。<paramref name="Strength"/> は打撃の強さ（0..1）。<paramref name="Victim"/> と <paramref name="Body"/>
/// （切り離された部位の剛体 id）は実況の資料用（音や記録の再生では無いこともある）。
/// </summary>
public readonly record struct SeverEvent(Vector3 Position, float Strength, Fighter? Victim = null, int Body = -1);

/// <summary>体から外れていた部位（剛体 <paramref name="Body"/>）が、芽から生え直し始めた（VFC の再生: <see cref="Fighter.Regrow"/>）。</summary>
public readonly record struct RegrowthEvent(Fighter Fighter, int Body);

/// <summary>休みに武器を支給された（<see cref="MatchRules.ResupplyWeapons"/>）: 誰に、どの種類の武器を。</summary>
public readonly record struct WeaponSupplyEvent(Fighter Fighter, Weapons.WeaponKind Kind);

/// <summary>骨が折れて、肉だけでつながった（<paramref name="Bent"/> なら打撃の曲げで、でなければ削られて断たれた）。</summary>
public readonly record struct BoneBreakEvent(Fighter Victim, BodyPartKind Part, Vector3 Position, bool Bent, int Body = -1, string Source = "");

/// <summary>
/// ボクセルの物どうしが、何も壊さずにぶつかった瞬間（2026-11-12）。<paramref name="Pair"/> はぶつかった面の材質の組
/// （金属どうし・グローブと皮膚など）、<paramref name="Strength"/> は近づく速さから決めた強さ（0..1）。
/// </summary>
public readonly record struct ContactSoundEvent(Vector3 Position, Audio.ContactPair Pair, float Strength, Audio.ContactResonance? Resonance = null, float Energy = -1f);

/// <summary>
/// テレビ中継の試合の決まり（2026-11-12。秒は試合の時間 = 実物大の物理の時間）: 1 ラウンド <paramref name="RoundSeconds"/> 秒 × <paramref name="Rounds"/> ラウンド、ラウンドの間
/// <paramref name="BreakSeconds"/> 秒。休みの間、傷は生きている所からゆっくり戻り（<see cref="RegrowthSpeed"/>。どの団体も同じ人の体なので同じ速さ）、応急処置（包帯・添え木）を受ける。
/// K.O. で試合が終わり、最終ラウンドの終わりは判定（与えたダメージ）。団体によってダウンを数えない（<see cref="CountsDowns"/>）・判定しない（<see cref="JudgesDecision"/>）決まりもある。
/// </summary>
/// <param name="RoundSeconds">1 ラウンドの長さ [s]。</param>
/// <param name="Rounds">ラウンドの数。</param>
/// <param name="BreakSeconds">ラウンドの間の休み [s]。</param>
public sealed record MatchRules(float RoundSeconds = 50.35f, int Rounds = 5, float BreakSeconds = 16.78f)
{
    /// <summary>意識を失う頭部角速度の倍率。1 は体の標準値。</summary>
    public float ConcussionSpinScale { get; init; } = 1f;

    /// <summary>腕・脚の骨の曲げ破断応力の倍率。1 は材質の標準値。</summary>
    public float LimbBendStrengthScale { get; init; } = 1f;

    /// <summary>試合の長さの合計 [s]（始めの待ち時間・全ラウンドと休み。決着の後の <see cref="EndSeconds"/> は含まない）。</summary>
    public float TotalSeconds => IntroSeconds + (RoundSeconds * Rounds) + (BreakSeconds * Math.Max(0, Rounds - 1)) + (PointRules?.MaxResetSeconds(Rounds) ?? 0f);

    /// <summary>判定で引き分けとする、与えたダメージの差の割合（両者の平均に対して）。</summary>
    public float DrawShare { get; init; } = 0.05f;

    /// <summary>判定で引き分けとする、与えたダメージの差の下限（どちらもほとんど当てていないとき）。</summary>
    public float DrawMinimum { get; init; } = 1f;

    /// <summary>コーナーに着いたとみなす距離 [m]（それより近ければ歩かない）。</summary>
    public float CornerArrive { get; init; } = 0.08451f;

    /// <summary>コーナーの手前で歩みを緩め始める距離 [m]。</summary>
    public float CornerSlowDown { get; init; } = 0.2817f;

    /// <summary>コーナーへ歩く速さ（移動指令の大きさ 0..1。疲れた足取り）。</summary>
    public float RestWalk { get; init; } = 0.6f;

    /// <summary>休むときに拳を構えから下げる量（腕の長さ単位: 下へ・前へ）。</summary>
    public Vector3 RestGuardDrop { get; init; } = new(0f, -0.12f, 0.15f);

    /// <summary>
    /// 休みの間に皮膚のあざが半分に引く時間 [s]（見た目だけのルール。生理ではない）: 体の治る速さ（<see cref="RegrowthSpeed"/>）と同じ割合で遅くした値（2026-12-25 まで 33.6 秒）。
    /// 0 以下ならあざは引かない。ラウンド中は引かない。臓器の打撲（別の物）には触れない。
    /// </summary>
    public float BruiseHalfLifeSeconds { get; init; } = 420f;

    /// <summary>
    /// ダウンを数えるか。false なら動かないままの K.O.（<see cref="BoxingGame.StillKoSeconds"/>）も 10 カウント K.O. も無い（死とリングアウトは今のまま決着する）。
    /// 倒れた体の状態（<c>DownTime</c> など）そのものは体の状態として残る（数えないだけ）。既定は数える（WVC）。
    /// </summary>
    public bool CountsDowns { get; init; } = true;

    /// <summary>
    /// 最終ラウンドの終わりに判定するか。false なら判定せず、両者生還の引き分け（<c>"DRAW — BOTH SURVIVE"</c>、勝ち数は増やさない）。既定は判定する（WVC）。
    /// </summary>
    public bool JudgesDecision { get; init; } = true;

    /// <summary>
    /// 試合の始め（入場してから最初のゴングまで）の長さ [s]。この間、選手はその場で始めのエモート（観客に手を振る・準備運動…）をし、ラウンドの時計・打撃は動かない。
    /// 0 なら試合は最初の歩からゴング（従来）。ゲームの決まりの値で、物理ではない。
    /// </summary>
    public float IntroSeconds { get; init; }

    /// <summary>
    /// 試合の終わり（決着の後）に、立っている選手が終わりのエモート（勝者は喜ぶ・敗者は悔しがる・相手を称える）をする長さ [s]（計画を立てる長さ。決着の後の撮影の長さと合わせる）。
    /// 0 なら決着の後は今までどおりコーナーへ歩くだけ。倒れている選手は倒れたまま。
    /// </summary>
    public float EndSeconds { get; init; }

    /// <summary>
    /// 傷の前線の再生の速さ [m/s]（<see cref="Voxels.BoxerBody.Regrow"/>: 生きているセルに接する壊れたセルが、確率で元に戻る。1 回の抽選の確率は
    /// 速さ × 間隔 / セルの大きさ = 1 列の前線が進む速さ。実際の前線は横からも届くので、測るとこの約 2.2 倍で進む: <see cref="Vfc"/>）。
    /// 0 なら前線の再生をしない。
    /// 2026-12-25（ユーザーの指定「全団体で治る速度はゆっくりめに」）: 団体ごとに違う 2 つのモデル（予算で内側から治す・前線の再生）を前線の再生 1 つにし、どの団体も 0.1 mm/s
    /// （前の VFC の約 1/12）。治った量の測定は docs/VFC.md「再生」。
    /// </summary>
    public float RegrowthSpeed { get; init; } = 0.0001f;

    /// <summary>
    /// 休みの応急処置で、1 か所に包帯を巻く時間 [s]（0 なら巻かない）: 実物の約 18 秒を、番組の休みの縮め方（60 秒 → 16.78 秒）で縮めた値。番組の値で、物理ではない。
    /// </summary>
    public float BandageSeconds { get; init; } = 5.03f;

    /// <summary>休みの応急処置で、1 本の骨折に添え木を当てる時間 [s]（0 なら当てない）: 実物の約 40 秒を同じ割合で縮めた値。標準の休みで包帯 1 つと添え木 1 本まで。</summary>
    public float SplintSeconds { get; init; } = 11.19f;

    /// <summary>前線の再生の抽選の間隔 [s]（1 回の抽選で前線は 速さ × 間隔 だけ進む。間隔が短いほど滑らかに見え、計算は増える）。</summary>
    public float RegrowthTickSeconds { get; init; } = 0.4196f;

    /// <summary>
    /// ラウンド中に両者が倒れたまま、どちらも意識だけでは立てない（<see cref="Fighter.BodyLetsStand"/> が偽）とき、前線の再生が倍の速さになる時間 [s]
    /// （倍率 2^(続いた時間 / これ)。どちらかが立てる体に戻れば 0 から）。0 ならラウンド中は再生しない。番組として止まった場面を短くする、ゲームの決まり。
    /// </summary>
    public float StuckDoublingSeconds { get; init; }

    /// <summary>
    /// 休みの間に、試合の始めに持っていた武器を失った選手へ、同じ種類の新しい武器を手に支給するか（手が武器を保持できるときだけ。1 回の休みに 1 本まで）。
    /// </summary>
    public bool ResupplyWeapons { get; init; }

    /// <summary>
    /// 1 ラウンドに取られたダウンがこの数に届いたら、その場で TKO（<c>"TKO — 3 KNOCKDOWNS"</c>）。0 なら無い（既定、WVC）。IVF は 3（3 ノックダウン制）。
    /// ダウンを数える団体（<see cref="CountsDowns"/>）でだけ効く。数は審判がダウンを取った回数（<see cref="Fighter.IsKnockedDown"/> になった回数）で、ラウンドの始まりに 0 へ戻る。
    /// </summary>
    public int KnockdownLimit { get; init; }

    /// <summary>
    /// 倒れて意識を失ったまま（意識 <see cref="Fighter.Consciousness"/> が体の「意識を失った線」<see cref="FighterTuning.KnockoutConsciousness"/> を下回ったまま。
    /// 体の側の <see cref="Fighter.FaintTime"/> と同じ線）この秒数続いた選手の負け（0 なら無い、既定）。ダウンを数えない団体
    /// （<see cref="CountsDowns"/> が false）の決着: レフェリーはおらず、数えている間も打てる（止めない）。立てば・意識が線へ戻れば数え直す。
    /// 2026-12-17: 初めは「意識がちょうど 0」で数えたが、意識を失った体は 0 と 1% の間を行き来して数え直しになり、30 秒伏したままでも決着しなかった（中継 b2）。
    /// 意識を失った線は体の側がすでに持つ物理量（立ち直れない・張りが抜ける線）なので、それを使う。
    /// 数えるのはラウンド中だけ（休みの間は止まる。数はラウンドをまたいで持ち越す）。死は数えず、その場で決着。ルールの値（物理量ではない）。
    /// </summary>
    public float UnconsciousCountSeconds { get; init; }

    /// <summary>テレビ中継の標準: 50.35 秒 × 5 ラウンド、休み 16.78 秒（人形の単位の 30 秒・10 秒を実物大の時間へ ×√L）。</summary>
    public static MatchRules Tv { get; } = new();

    /// <summary>
    /// VFC（何でもありの団体、ユーザーの指定 2026-11-18）: 50.35 秒 × 5 ラウンド、休み 41.96 秒（人形の単位の 30 秒・25 秒 × √L）。ダウンは数えず（<see cref="CountsDowns"/> false）、
    /// 判定もしない（<see cref="JudgesDecision"/> false）。決着は死だけで、5 ラウンドを終えて両者が生きていれば両者生還の引き分け。
    /// 傷は休みの間に前線の再生で少しずつ戻る（速さは全団体共通）。
    /// ラウンド中に両者が倒れて意識だけでは立てないときも再生し、続くほど速くなる。休みの間に、失った武器を同じ種類で支給する。
    /// スタミナ・意識・打撲は今の生理の速さで戻る。
    /// 再生の速さの経緯（2026-11-18 に 0.84 mm/s、11-24 に 1.26 mm/s、12-25 に全団体で 0.1 mm/s）は docs/VFC.md「再生」。両者ダウンの倍率は 5.03 s で倍。
    /// </summary>
    public static MatchRules Vfc { get; } = new(50.35f, 5, 41.96f)
    {
        CountsDowns = false,
        JudgesDecision = false,
        StuckDoublingSeconds = 5.035f,
        ResupplyWeapons = true,
        UnconsciousCountSeconds = BoxingGame.CountSeconds, // 2026-12-17、ユーザーの指定: 意識を失って倒れたまま 10 カウント（レフェリー無し・数える間も打てる）で負け
    };

    /// <summary>
    /// 一本勝負の有効打の得点（1 回の当たりの <see cref="HitEvent.Damage"/>・<see cref="WeaponHitEvent.Damage"/>。拳・蹴り・武器で同じ物差し）。0 なら一本勝負でない（既定）。
    /// 値は審判の判定の線（物理量ではない）。<see cref="Ippon"/> の根拠を見よ。
    /// </summary>
    public float IpponDamage { get; init; }

    /// <summary>有効打突で一本を取り合う決まり（剣道の三本勝負。<see cref="BoxingGame.PointCalls"/>）。null なら無い（既定）。1 ラウンド目が本戦、2 ラウンド目からは延長（休みは挟まない）。</summary>
    public PointRules? PointRules { get; init; }

    /// <summary>試合場に立つ主審（物理の体・赤白の旗・声。撲刀）。null ならいない（既定。レフェリーは画面の外の決まりだけ）。</summary>
    public OfficialSpec? Official { get; init; }

    /// <summary>
    /// 相打ちの間 [s]: 先に有効打を取られた側の有効打がこの間に返れば相打ち。既定は人の最も速い反応（<see cref="Bots.BotStyle.MinReactionTime"/>）:
    /// 斬られてからそれより早く届いた太刀は、斬られる前に出ていた（斬られたことに反応して止めようがなかった）ので、同時とみなす。
    /// </summary>
    public float AiuchiSeconds { get; init; } = Bots.BotStyle.MinReactionTime;

    /// <summary>
    /// 一本勝負（剣の練習用の決まり、2026-12-19 ユーザーの指定「自分は有効打を受けず相手への有効打を 1 本取れたら勝ち。同じ間に両方受けたら相打ち」）:
    /// <paramref name="seconds"/> 秒の 1 ラウンド。先に有効打を 1 本取り、相打ちの間に返されなければ一本勝ち。時間内に有効打が無ければ引き分け。
    /// ダウンは数えず（倒れても一本でなければ続く）、判定もしない。
    /// <para>有効打の線 3.0: 刀どうしの試合（jin-b6 対 jin-f1-t2、種 707003、体 146）の当たり 113 回の得点を見ると、刃の触れ・小手の受け・脚への押し当ては 0〜2、
    /// 胴・頭・肩を斬った当たりは 3〜13 に分かれた。その間に線を引いた。</para>
    /// </summary>
    public static MatchRules Ippon(float seconds) => new(seconds, 1, 0f)
    {
        CountsDowns = false,
        JudgesDecision = false,
        IpponDamage = 3f,
    };
}

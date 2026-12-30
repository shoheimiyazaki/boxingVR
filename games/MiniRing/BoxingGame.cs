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
using MiniRing.LowPoly;
using MiniRing.Voxels;

namespace MiniRing;

/// <summary>ホストから毎ステップ渡される入力: プレイヤーの指令と、ラウンドのやり直し要求。</summary>
public readonly record struct BoxingInput(FighterCommand Player, bool ResetRequested = false, FighterCommand? Blue = null);

/// <summary>ラウンドごとに操作元を作る（引数はそのラウンドの乱数の種）。</summary>
public delegate IFighterControl ControlFactory(int roundSeed);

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
    private bool ClearOfDroppedWeapon(Fighter self, Hand hand) =>
        (WeaponOf(self) is not { } main || ClearOf(self, hand, main)) && (OffWeaponOf(self) is not { } off || ClearOf(self, hand, off));

    private bool ClearOf(Fighter self, Hand hand, MiniRing.Weapons.Weapon weapon)
    {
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
    private IFighterControl? WeaponBot(Weapons.WeaponKind? weapon, Bots.WeaponStyle? style, Fighter self, int seed, MiniRing.Weapons.HandWear wear = MiniRing.Weapons.HandWear.Glove, bool twoHanded = false, Weapons.WeaponKind? off = null) =>
        // オリジナルの武器は、組み立ては扱いの武器と同じで、長さ・握りはその武器の値（種類をそのまま渡す）。
        weapon is { } kind && MiniRing.Weapons.WeaponDesign.Find(kind) is { } made ? WeaponBotByHandling(made.Handling, kind, FitToLength(style, made), self, seed, wear, twoHanded, off)
            : WeaponBotByHandling(MiniRing.Weapons.Weapon.HandlingOf(weapon), MiniRing.Weapons.Weapon.HandlingOf(weapon), style, self, seed, wear, twoHanded, off);

    /// <summary>こん棒の振りのボット（<see cref="Bots.ClubBot"/>）の間合いを、借りたこん棒との長さの差だけずらす。両手で握れない柄なら持ち替えも使わない。</summary>
    private static Bots.WeaponStyle FitToLength(Bots.WeaponStyle? style, MiniRing.Weapons.WeaponDesign made)
    {
        var own = style ?? Bots.WeaponCatalog.Textbook(made.Kind);
        return own with { ClubRange = Math.Clamp(own.ClubRange - Bots.FormSwordsman.LengthShortfall(made.Kind), 0.2817f, 3.380f), GripSwitch = made.TwoHandGrips is null ? null : own.GripSwitch };
    }

    private IFighterControl? WeaponBotByHandling(Weapons.WeaponKind? handling, Weapons.WeaponKind? weapon, Bots.WeaponStyle? style, Fighter self, int seed, MiniRing.Weapons.HandWear wear, bool twoHanded, Weapons.WeaponKind? off) => !_corners.UseWeaponBots ? null : handling switch
    {
        // 値は武器の教科書（style が null ならその武器の組み込みの教科書。キャラなら教育を重ねた物が corners に入っている）。
        // 刀・ロングソードを片手で握る（twoHanded が false。2026-12-13、ラボの片手持ち W5）なら、右手だけの型で（持たない手は腰）。
        MiniRing.Weapons.WeaponKind.Katana or MiniRing.Weapons.WeaponKind.Longsword when !twoHanded => Bots.FormSwordsman.Bot(weapon!.Value, seed, self.ArmReach, _tuning, style ?? Bots.WeaponCatalog.Textbook(weapon!.Value), oneHanded: true, offWeapon: off),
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
/// <paramref name="RingOnly"/> は、音のためだけに足した当たり（硬い物どうしが欠けながらぶつかった・鳴ったばかりの所へもっと強くぶつかった）。受けの数え方（<see cref="Highlights.WeaponHighlights"/>）には入れない。
/// </summary>
public readonly record struct ContactSoundEvent(Vector3 Position, Audio.ContactPair Pair, float Strength, Audio.ContactResonance? Resonance = null, float Energy = -1f, bool RingOnly = false);

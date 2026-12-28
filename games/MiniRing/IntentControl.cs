using System.Numerics;
using MiniRing.Bots;

namespace MiniRing;

/// <summary>
/// 方向と行動。<paramref name="Direction"/> は相手基準（X は右、Y は前）。<paramref name="World"/> を指定すると、
/// 方向はワールドの水平面（X = ワールド X、Y = ワールド Z）で与えたものとして扱い、移動はそのまま、技の選択（前後・横）は
/// 体が相手へ向いた座標に直して読む。カメラ基準のキー入力はホストが入力の段階でワールドへ直して渡す（記録は指令に残るので、再生はカメラに依らず同じ）。
/// </summary>
/// <para><paramref name="Step"/>（2026-11-18）はステップ: 押した瞬間の方向へ、構えで縮めた脚のバネを放つ（前なら後ろ足で蹴って一気に詰め、後ろなら前足で蹴って下がる。
/// <see cref="FighterCommand.Step"/>）。方向を入れていなければ何もしない。続けて押しても、脚がバネを縮め直すまでは弱い（クールダウンは体から出る）。</para>
/// <para><paramref name="Grab"/>（2026-12-12、掴みの段 G）は掴む: 押している間、手に取れる物か倒れた相手へ手を伸ばして握る。拾える物を握っていれば、押した瞬間に投げる
/// （<see cref="Grab.GrabIntent"/>。デスクトップの操作が読む。<see cref="IntentControl"/> 自身は読まない）。</para>
/// <para><paramref name="Lean"/>（2026-12-28、マウスの操作）は上半身の座標（右・上が正、長さ 1 まで）。null ならマウスを使わない操作。素手・はめる物では頭の目標（<see cref="LeanAssist"/>）、
/// 握った武器では振りかぶり・受けの向き（<see cref="Motion.BladeGesture"/>）になる。</para>
public readonly record struct FighterIntent(Vector2 Direction, bool Light = false, bool Heavy = false, bool Evade = false, Vector2? World = null, bool Step = false, bool Grab = false, Vector2? Lean = null);

/// <summary>操作の時間・間合いの設定。威力の倍率は持たない。</summary>
public sealed record IntentTuning
{
    /// <summary>バネを引ききる保持時間 [s]。ボットの最大予備動作と揃える。</summary>
    public float FullLoadSeconds { get; init; } = BotStyle.MaxTelegraph;
    /// <summary>短い技をボディへ読み替える胸間距離 [腕の長さ倍]。</summary>
    public float CloseRange { get; init; } = 1.05f;
    /// <summary>
    /// 旧: 先行入力の寿命 [技の時間倍]。先行入力は <see cref="BufferSeconds"/> の秒数で決めるようになったので、検証の互換のためだけに残す（使わない）。
    /// </summary>
    public float BufferDurationShare { get; init; } = 1f;
    /// <summary>先行入力の寿命 [s]。押した順に並べて待つ（ジャブ・ジャブ・ストレートが押した順に出る長さ。ワンツーを続けて打てる程度で、長く居残らせない）。</summary>
    public float BufferSeconds { get; init; } = 0.8392f;
    /// <summary>先行入力を並べておける数。</summary>
    public int BufferCapacity { get; init; } = 4;
    /// <summary>
    /// 溜めなしの短押しの技の時間の倍率（溜めの量 <c>held / FullLoadSeconds</c> に応じて 1 まで連続に戻る）。軽くはたくように速く出て、速く戻る。
    /// 溜めて押し出すほど（バネにエネルギーを貯めるほど）経路はゆっくり重くなる。威力は掛けず、物理（体のバネ）が決める。
    /// </summary>
    public float TapDurationScale { get; init; } = 0.62f;
    /// <summary>反対の手の次の技を始められる、前の技の進み具合 [0..1]。前の拳が出ている間に次の手が動き出す。</summary>
    public float AlternateGap { get; init; } = 0.5f;
    /// <summary>同じ手の次の技を始められる、前の技の進み具合 [0..1]。前の拳が戻り始めたら（<see cref="PunchSpec.OutboundShare"/>）次を打ち出せる。</summary>
    public float SameHandGap { get; init; } = PunchSpec.OutboundShare;
    /// <summary>回避の反発を打ち返しとして選ぶ猶予 [s]。</summary>
    public float CounterSeconds { get; init; } = 0.5035f;
    /// <summary>動き出した拳を読む速さ [腕の長さ/s]。</summary>
    public float ReadSpeed { get; init; } = 0.4767f;
    /// <summary>回避で頭を沈める深さの倍率（守りの表の値に掛ける）。ダッキング・ウィービングを深く落とす。</summary>
    public float DropDepth { get; init; } = 1.45f;
    /// <summary>回避で頭を横へずらす量の倍率。</summary>
    public float SlipReach { get; init; } = 1.3f;
    /// <summary>スリップ・ウィービングで胴を反対の手側へ巻き込む角度 [rad]。解くとき逆の手のフックへ体のバネとして移る。</summary>
    public float CoilRadians { get; init; } = 22f * MathF.PI / 180f;
    /// <summary>巻き込みが満ちるまでの時間 [s]。</summary>
    public float CoilSeconds { get; init; } = 0.2014f;
    /// <summary>回避を押し続けたとき、守りの時間（守りの表の Duration）を過ぎてから頭と胴の目標を元の構えへ戻しきる時間 [s]。深く沈んだ姿勢は体が保てない（上体が前へ倒れてダウンになる）ので、押し続けても構えへ戻る。</summary>
    public float RecoverSeconds { get; init; } = 0.5035f;
    /// <summary>
    /// ステップを押した瞬間から、脚のバネを放つ指令を出し続ける長さ [s]。体はバネを時定数 <see cref="FootworkTuning.StepPushTime"/> で放つので、
    /// その 2 倍ほどあれば貯めた分はほぼ出きる。長く押しても 1 回のステップ（押し直せば次）。
    /// </summary>
    public float StepPulseSeconds { get; init; } = TechniqueExecution.LungePulseSeconds;

    internal IntentTuning Validated()
    {
        if (!float.IsFinite(FullLoadSeconds) || FullLoadSeconds <= 0f || FullLoadSeconds > BotStyle.MaxTelegraph
            || !float.IsFinite(CloseRange) || CloseRange <= 0f
            || !float.IsFinite(BufferDurationShare) || BufferDurationShare <= 0f || BufferDurationShare > 1f
            || !float.IsFinite(BufferSeconds) || BufferSeconds <= 0f || BufferSeconds > 3.357f
            || BufferCapacity is < 1 or > 16
            || !float.IsFinite(TapDurationScale) || TapDurationScale < 0.3f || TapDurationScale > 1f
            || !float.IsFinite(AlternateGap) || AlternateGap <= 0f || AlternateGap > 1f
            || !float.IsFinite(SameHandGap) || SameHandGap <= 0f || SameHandGap > 1f
            || !float.IsFinite(CounterSeconds) || CounterSeconds < 0f
            || !float.IsFinite(ReadSpeed) || ReadSpeed <= 0f
            || !float.IsFinite(DropDepth) || DropDepth < 0.5f || DropDepth > 3f
            || !float.IsFinite(SlipReach) || SlipReach < 0.5f || SlipReach > 3f
            || !float.IsFinite(CoilRadians) || CoilRadians < 0f || CoilRadians > 1f
            || !float.IsFinite(CoilSeconds) || CoilSeconds <= 0f
            || !float.IsFinite(RecoverSeconds) || RecoverSeconds <= 0f
            || !float.IsFinite(StepPulseSeconds) || StepPulseSeconds <= 0f || StepPulseSeconds > 0.8392f)
        {
            throw new ArgumentOutOfRangeException(nameof(IntentTuning), "操作設定の時間・距離・速さが範囲外です。");
        }

        return this;
    }
}

/// <summary>意図の選択だけを担当する。技の経路とバネへの受け渡しはボットと共有する。</summary>
public sealed class IntentControl : IFighterControl
{
    private readonly IntentTuning _tuning;
    private readonly BotStyle _style;
    private readonly OpponentRead _read = new();
    private readonly List<Pending> _queue = [];
    private readonly List<Technique> _started = [];
    private readonly List<Defense> _defended = [];
    private FighterIntent _input;
    private FighterIntent _previous;
    private Vector2 _local;
    private PunchAction _left;
    private PunchAction _right;
    private Hand? _charging;
    private bool _chargeHeavy;
    private Hand _lastHand;
    private float _held;
    private float _clock;
    private float _rhythmPhase; // 構えのリズムの位相 [rad]（ボットと同じ BotStyle.RhythmHz の経路）
    private float _defenseClock;
    private float _counterUntil = float.NegativeInfinity;
    private float _defenseSide = 1f;
    private float? _stanceY;
    private PunchKind _kind;
    private Defense _lastDefense;
    private float _lastStartClock = float.NegativeInfinity;
    private float _lastStartDuration;
    private readonly List<Technique> _chain = [];
    private readonly List<Technique> _planned = []; // 押した順に選んだ連打（待っている先行入力も含む。次に押した拳のつながりを読む）
    private float _plannedAt = float.NegativeInfinity;
    private Vector3 _stepDirection;
    private float _stepUntil = float.NegativeInfinity;
    private bool _stepWaiting; // ステップを押したが、まだ方向が入っていない
    private float _lungeCountedAt = float.NegativeInfinity; // 飛び込みと数えた拳の打ち始めの時刻（1 つの拳を 2 回数えない）

    public IntentControl(IntentTuning? tuning = null, BotStyle? style = null)
    {
        _tuning = (tuning ?? new IntentTuning()).Validated();
        _style = (style ?? BotCatalog.Boxer).Validated();
    }

    public FighterIntent Input
    {
        get => _input;
        set
        {
            if (!float.IsFinite(value.Direction.X) || !float.IsFinite(value.Direction.Y)
                || (value.World is { } w && (!float.IsFinite(w.X) || !float.IsFinite(w.Y)))
                || (value.Lean is { } l && (!float.IsFinite(l.X) || !float.IsFinite(l.Y))))
            {
                throw new ArgumentOutOfRangeException(nameof(value), "方向は有限値で指定してください。");
            }

            static Vector2 Limit(Vector2 v)
            {
                var clamped = Vector2.Clamp(v, -Vector2.One, Vector2.One);
                return clamped.LengthSquared() > 1f ? Vector2.Normalize(clamped) : clamped;
            }

            _input = value with { Direction = Limit(value.Direction), World = value.World is { } world ? Limit(world) : null, Lean = value.Lean is { } lean ? Limit(lean) : null };
        }
    }

    public Technique? CurrentTechnique { get; private set; }
    public Defense CurrentDefense { get; private set; }
    public int AttacksStarted { get; private set; }
    public string? LastCombination { get; private set; }

    /// <summary>打ち出した技を、打ち出した順に。</summary>
    public IReadOnlyList<Technique> StartedTechniques => _started;

    /// <summary>始めた守りを、始めた順に。</summary>
    public IReadOnlyList<Defense> StartedDefenses => _defended;

    /// <summary>最近出した技の覚え。蹴り・肘・武器の型（デスクトップの操作）も同じ覚えを使う。</summary>
    internal ChoiceMemory Memory { get; } = new();

    /// <summary>拳が出ている（まだ戻り始めていない）・待っている間か。戻り始めた拳には、蹴り・肘を重ねられる。</summary>
    internal bool Striking => _queue.Count > 0 || Outbound(_left) || Outbound(_right);

    private static bool Outbound(in PunchAction action) => action.Active && action.Time < action.Duration * PunchSpec.OutboundShare;

    /// <summary>先行入力に今並んでいる数。</summary>
    public int QueuedCount => _queue.Count;

    private float _stamina = 1f;

    public FighterCommand Read(in FighterSense sense, float dt)
    {
        _stamina = float.IsFinite(sense.SelfStamina) ? Math.Clamp(sense.SelfStamina, 0f, 1f) : 1f;
        // A repeated presentation snapshot has no elapsed simulation time, but its
        // press/release edges still need to be observed without advancing a technique.
        if (!float.IsFinite(dt) || dt < 0f || dt > Replay.ReplayFile.MaxDt)
        {
            throw new ArgumentOutOfRangeException(nameof(dt), "操作の時間刻みが範囲外です。");
        }

        _clock += dt;
        Memory.Advance(dt);
        _rhythmPhase = TechniqueExecution.RhythmAdvance(_rhythmPhase, _style.RhythmHz, 1f, dt);
        var reach = sense.ArmReach;
        var self = sense.Self;
        var headLocal = sense.SelfHead == default ? new Vector3(0f, 0.3f * reach, 0f) : self.WorldToLocal(sense.SelfHead);
        _stanceY ??= sense.SelfHead.Y;
        if (dt > 0f) { _read.Observe(sense, dt); }
        var face = sense.OpponentChest - self.Origin;
        var facing = new BodyFrame(self.Origin, BodyFrame.YawOf(face, self.YawRadians));
        // カメラ基準: 移動はワールドの向きのまま。技の選択は相手へ向いた体の座標（前後・左右）へ直して読む。
        _local = WayOf(Input, sense);
        var move = Input.World is { } world ? new Vector3(world.X, 0f, world.Y) : (facing.Right * Input.Direction.X) + (facing.Forward * Input.Direction.Y);

        // ステップ: 押した瞬間の方向へ、短い間だけ脚のバネを放つ指令を出す。方向より先に押したときは、押している間に方向が入った瞬間に出す
        // （2 つのキーを押す順で出たり出なかったりしない。1 回の押しで 1 回だけ）。
        _stepWaiting = Input.Step && (_stepWaiting || !_previous.Step);
        if (_stepWaiting && move.LengthSquared() > 1e-4f)
        {
            _stepWaiting = false;
            _stepDirection = Vector3.Normalize(move with { Y = 0f });
            _stepUntil = _clock + _tuning.StepPulseSeconds;
            if (_left.Active || _right.Active)
            {
                CountLunge(sense); // 打ち始めた拳にステップを重ねた: 飛び込み
            }
        }

        var step = _clock <= _stepUntil ? _stepDirection : Vector3.Zero;
        if (step != Vector3.Zero)
        {
            // ステップを放っている間は歩かせない: 歩く目標があると足の運びが後ろ足を踏み出しに浮かせ、蹴る足が床に無くなる
            // （前＋ステップで 0.14 m しか進まなかった。ボットの飛び込みは歩かずにステップだけを出していて 0.39 m）。体を運ぶのはステップのバネ。
            move = Vector3.Zero;
        }

        if (!sense.OpponentAlive)
        {
            CancelAttack();
            CurrentDefense = Defense.None;
            _previous = Input;
            return new FighterCommand(move, face, new(Guard(Hand.Left, reach, headLocal, sense.SelfFaintness), false), new(Guard(Hand.Right, reach, headLocal, sense.SelfFaintness), false), Step: step);
        }

        _left = Advance(_left, dt);
        _right = Advance(_right, dt);
        if (Input.Evade)
        {
            if (!_previous.Evade)
            {
                CancelAttack();
                StartDefense(sense);
            }

            _defenseClock += dt;
            _counterUntil = _clock + _tuning.CounterSeconds;
        }
        else if (CurrentDefense != Defense.None)
        {
            _defenseClock += dt;
            if (_defenseClock >= _style.Defenses.Of(CurrentDefense).Duration)
            {
                CurrentDefense = Defense.None;
            }
        }

        // 回避を押している間の攻撃は、その回避の姿勢からの打ち返しになる（ダッキングならボディ、スリップなら逆の手のフック）。
        var heavyPressed = Input.Heavy && !_previous.Heavy;
        var lightPressed = Input.Light && !_previous.Light;
        if (lightPressed)
        {
            Press(new Pending(Select(sense, false), false, 0f, false, _clock), sense, dt);
        }

        if (heavyPressed)
        {
            Press(new Pending(Select(sense, true), true, 0f, false, _clock), sense, dt);
        }

        UpdateCharge(dt);
        UpdateQueue(sense, dt);
        step = _clock <= _stepUntil ? _stepDirection : Vector3.Zero; // 打ち始め・回避の間にステップを押したときも、この歩から

        var left = Guard(Hand.Left, reach, headLocal, sense.SelfFaintness);
        var right = Guard(Hand.Right, reach, headLocal, sense.SelfFaintness);
        // 構えのリズム（ボットと同じ経路。守りの間は守りの頭の経路が置き換える）。
        var head = TechniqueExecution.RhythmHead(_rhythmPhase, _style.RhythmSide, _style.RhythmFrontBack, _style.RhythmBob, _style.RhythmLag, reach);
        foreach (var hand in new[] { Hand.Left, Hand.Right })
        {
            var action = Action(hand);
            if (!action.Active)
            {
                continue;
            }

            var target = TechniqueExecution.Punch(TechniqueExecution.BodyFirst(action, TechniqueExecution.BodyLead(action, _style.BodyLead)), hand, _style.Lead, hand == Hand.Left ? left : right,
                self.WorldToLocal(action.AimWorld), reach);
            if (hand == Hand.Left)
            {
                left = target;
            }
            else
            {
                right = target;
            }

            head += TechniqueExecution.HeadShift(action, _style.Lead, reach);
            move += facing.Forward * (action.Spec.StepIn * TechniqueExecution.Envelope(action));
        }

        // 引き手（ボットと同じ: BotStyle.Hikite）。出していない手をあごを守る構えへ。
        foreach (var hand in new[] { Hand.Left, Hand.Right })
        {
            var other = hand == Hand.Left ? Hand.Right : Hand.Left;
            var share = _style.Hikite * TechniqueExecution.HikiteShare(Action(hand), _style.BodyLead);
            if (share > 0f && !Action(other).Active)
            {
                var chin = TechniqueExecution.ChinGuard(other, _style.Lead, reach, headLocal, _style.GuardHeight, _style.GuardWidth, _style.GuardReach, sense.SelfFaintness,
                    _style.TiredGuardDrop * TechniqueExecution.Tiredness(_stamina));
                if (other == Hand.Left)
                {
                    left = TechniqueExecution.Hikite(left, chin, share);
                }
                else
                {
                    right = TechniqueExecution.Hikite(right, chin, share);
                }
            }
        }

        var coil = 0f;
        if (CurrentDefense != Defense.None)
        {
            var defense = _style.Defenses.Of(CurrentDefense);
            var path = TechniqueExecution.DefenseHead(defense, _defenseSide, _defenseClock / defense.Duration) * reach;
            // 頭を深く落とす・大きくずらす（ダッキングは膝を折って腰ごと沈む。脚の力は Fighter が抜く）。
            // 押し続けても、守りの時間を過ぎたら頭を構えへ戻していく（深い姿勢は体が保てず、上体が倒れてダウンになる）。
            var hold = Math.Clamp(1f - ((_defenseClock - defense.Duration) / _tuning.RecoverSeconds), 0f, 1f);
            head = new Vector3(path.X * _tuning.SlipReach, path.Y < 0f ? path.Y * _tuning.DropDepth : path.Y, path.Z) * hold;
            move += (facing.Forward * defense.Move) + (facing.Rotate(Vector3.UnitX) * (defense.Step * _defenseSide));
            var stanceY = _stanceY.Value - self.Origin.Y;
            if (!_left.Active)
            {
                left = TechniqueExecution.DefenseGlove(defense, _kind, _defenseSide, Hand.Left, headLocal, stanceY, reach, left);
            }

            if (!_right.Active)
            {
                right = TechniqueExecution.DefenseGlove(defense, _kind, _defenseSide, Hand.Right, headLocal, stanceY, reach, right);
            }

            coil = _left.Active || _right.Active ? 0f : Coil(); // 打ち出したら巻き込みは解ける（拳のひねりへ移る）
        }

        var leanTwist = 0f;
        if (Input.Lean is { } lean && (CurrentDefense is Defense.None or Defense.Block))
        {
            // マウスの座標: 頭の目標に足す（打ちながらでも動ける）。横へ寄せた分だけ、反対の手を引く向きへ胴を巻き、打つとその分が拳へ移る。
            var retreat = MathF.Max(0f, -_local.Y);
            var offset = LeanAssist.Guide(LeanAssist.Head(lean, retreat, _style.Defenses, _tuning), lean.Length(), sense);
            head += offset * reach;
            if (!_left.Active && !_right.Active)
            {
                var side = LeanAssist.Shares(lean, retreat).Side;
                leanTwist = CoilTwist(side > 0f ? Hand.Left : Hand.Right) * MathF.Abs(side);
            }
        }

        _previous = Input;
        var guardingBody = CurrentDefense != Defense.None && _kind == PunchKind.Body;
        return new FighterCommand(move, face,
            new(left, false, TechniqueExecution.Spring(TechniqueExecution.BodyFirst(_left, TechniqueExecution.BodyLead(_left, _style.BodyLead))), Tuck: TechniqueExecution.Tuck(_left, _style.ElbowTuck, guardingBody)),
            new(right, false, TechniqueExecution.Spring(TechniqueExecution.BodyFirst(_right, TechniqueExecution.BodyLead(_right, _style.BodyLead))), Tuck: TechniqueExecution.Tuck(_right, _style.ElbowTuck, guardingBody)), head,
            TechniqueExecution.Twist(_left, Hand.Left) + TechniqueExecution.Twist(_right, Hand.Right) + (CoilHand() is { } hand0 ? CoilTwist(hand0) * coil : 0f) + leanTwist,
            Step: step + TechniqueExecution.GroundDrive(_left, face, 0f, TechniqueExecution.PunchGroundDrive, _style.PunchDrive)
                + TechniqueExecution.GroundDrive(_right, face, 0f, TechniqueExecution.PunchGroundDrive, _style.PunchDrive));
    }

    private Vector3 Guard(Hand hand, float reach, Vector3 head, float faintness)
        => TechniqueExecution.Guard(hand, _style.Lead, reach, head, _style.GuardHeight, _style.GuardWidth, _style.GuardReach, faintness, _style.TiredGuardDrop * TechniqueExecution.Tiredness(_stamina));

    private PunchAction Action(Hand hand) => hand == Hand.Left ? _left : _right;

    private void Set(Hand hand, PunchAction action)
    {
        if (hand == Hand.Left)
        {
            _left = action;
        }
        else
        {
            _right = action;
        }
    }

    private PunchAction Advance(PunchAction action, float dt)
        => action.Active && _charging != (action.Spec.Lead ? _style.Lead : Opposite(_style.Lead)) ? action with { Time = action.Time + dt } : action;

    private static Hand Opposite(Hand hand) => hand == Hand.Left ? Hand.Right : Hand.Left;

    private Hand HandOf(Technique technique) => _style.Punches.Of(technique).Lead ? _style.Lead : Opposite(_style.Lead);

    /// <summary>回避の巻き込みの満ち具合（0..1）。ダッキングの沈み・スリップのひねりが満ちるほど、打ち返しへ移るバネが大きい。</summary>
    private float Coil()
        => CurrentDefense is Defense.Duck or Defense.Slip or Defense.SlipIn or Defense.Weave
            ? Math.Clamp(_defenseClock / _tuning.CoilSeconds, 0f, 1f) * Math.Clamp(1f - ((_defenseClock - _style.Defenses.Of(CurrentDefense).Duration) / _tuning.RecoverSeconds), 0f, 1f)
            : 0f;

    /// <summary>スリップ・ウィービングの体の巻き込みの手（頭を寄せた側と反対の手のフックへ解く）。巻き込まない回避は null。</summary>
    private Hand? CoilHand()
        => CurrentDefense is Defense.Slip or Defense.SlipIn or Defense.Weave ? (_defenseSide > 0f ? Hand.Right : Hand.Left) : null;

    /// <summary>手を後ろへ引く向きのひねり（打つとき解いて前へ回る）。</summary>
    private float CoilTwist(Hand hand) => (hand == Hand.Right ? -1f : 1f) * _tuning.CoilRadians;

    /// <summary>入力の方向を、相手へ向いた体の座標（X = 右、Y = 前）で読む。</summary>
    internal static Vector2 WayOf(in FighterIntent input, in FighterSense sense)
    {
        if (input.World is not { } world) { return input.Direction; }
        var facing = new BodyFrame(sense.Self.Origin, BodyFrame.YawOf(sense.OpponentChest - sense.Self.Origin, sense.Self.YawRadians));
        var move = new Vector3(world.X, 0f, world.Y);
        return new Vector2(Vector3.Dot(move, facing.Right), Vector3.Dot(move, facing.Forward));
    }

    /// <summary>次の弱・強を選ぶときの方向（蹴りの間に待たせた押下の、押した時の方向）。null なら今の方向。</summary>
    internal Vector2? LightWay { get; set; }

    internal Vector2? HeavyWay { get; set; }

    /// <summary>回避の直後の、返しを打つ間か。</summary>
    internal bool Countering => _clock <= _counterUntil && _lastDefense != Defense.None;

    private Technique Select(in FighterSense sense, bool heavy)
    {
        if (_clock - _plannedAt > _tuning.BufferSeconds)
        {
            _planned.Clear(); // 間が空いたら別の連打
        }

        var technique = Weigh(sense, (heavy ? HeavyWay : LightWay) ?? _local, heavy).Technique;
        if (heavy) { HeavyWay = null; } else { LightWay = null; }
        Memory.Note(technique.ToString());
        _planned.Add(technique);
        _plannedAt = _clock;
        return technique;
    }

    /// <summary>
    /// 押した方向・間合い・直前の守り・連打のつながり・新しさから、いちばん合う拳とその点（覚えには書かない）。弱は前の手、強は後ろの手。
    /// 守りの直後は、その守りの返し（スタイルの表）を狙う形にして選ぶ。スリップの後だけは、外した側で手が決まる。
    /// </summary>
    internal (Technique Technique, float Score) Weigh(in FighterSense sense, Vector2 way, bool heavy)
    {
        var gap = Vector3.Distance(sense.OpponentChest, sense.Self.Origin) / MathF.Max(1e-4f, sense.ArmReach);
        var wanted = IntentChoice.WantedPunch(way, gap, _tuning.CloseRange);
        var lead = !heavy;
        if ((Counter(heavy) ?? Posture(heavy)) is { } counter)
        {
            var spec = _style.Punches.Of(counter);
            wanted = IntentChoice.ShapeOf(spec);
            lead = spec.Lead;
        }

        var best = (Technique: lead ? Technique.Jab : Technique.Cross, Score: 0f);
        foreach (var technique in Enum.GetValues<Technique>())
        {
            var spec = _style.Punches.Of(technique);
            if (technique == Technique.Feint || spec.Lead != lead)
            {
                continue; // フェイントは打たない技なので、打つボタンからは出さない
            }

            var score = IntentChoice.Near(IntentChoice.ShapeOf(spec), wanted) * IntentChoice.Linked(_planned, technique) * Memory.Fresh(technique.ToString());
            if (score > best.Score)
            {
                best = (technique, score);
            }
        }

        return best;
    }

    /// <summary>マウスで傾けた姿勢から打てる拳: 沈んでいればボディ、横へ寄せていればフック（いちばん大きい量で選ぶ）。立っていれば null（足の向きから選ぶ）。</summary>
    private Technique? Posture(bool heavy)
    {
        if (Input.Lean is not { } lean) { return null; }
        var (side, down, _) = LeanAssist.Shares(lean, MathF.Max(0f, -_local.Y));
        if (MathF.Max(MathF.Abs(side), down) <= LeanAssist.PostureShare) { return null; }
        return down >= MathF.Abs(side)
            ? heavy ? Technique.RearBodyHook : Technique.LeadBodyHook
            : heavy ? Technique.RearHook : Technique.LeadHook;
    }

    /// <summary>守りの直後の返しの拳（守りの直後でなければ null）。</summary>
    private Technique? Counter(bool heavy)
    {
        if (_clock > _counterUntil || _lastDefense == Defense.None)
        {
            return null;
        }

        if (_lastDefense == Defense.Duck)
        {
            // 沈んだ姿勢からはボディ（膝のバネを乗せる）。
            return heavy ? Technique.RearBodyHook : Technique.LeadBodyHook;
        }

        if (_lastDefense is Defense.Slip or Defense.SlipIn)
        {
            // 頭を寄せた側と反対の手のフック（外した拳の外から、巻き込んだ胴を解いて打つ）。
            var hand = _defenseSide > 0f ? Hand.Right : Hand.Left;
            return hand == _style.Lead ? Technique.LeadHook : Technique.RearHook;
        }

        var counter = _style.Defenses.Of(_lastDefense).CounterFor(_kind);
        var combo = counter is { } selected ? _style.ComboNamed(selected.Combo)
            : CounterResponse.CounterFor(_lastDefense, _defenseSide, _style.Lead, 0f);
        return combo.Steps.Cast<Technique?>().FirstOrDefault(t => _style.Punches.Of(t!.Value).Lead != heavy);
    }

    /// <summary>押された技を、空いていればすぐ、そうでなければ押した順に並べて待たせる。</summary>
    private void Press(Pending request, in FighterSense sense, float dt)
    {
        if (_queue.Count == 0 && !_left.Active && !_right.Active)
        {
            Start(request, sense, dt);
            return;
        }

        if (_queue.Count >= _tuning.BufferCapacity)
        {
            _queue.RemoveAt(0); // 古い先行入力から捨てる（新しい押下を優先）
        }

        _queue.Add(request);
    }

    /// <summary>技の時間: 溜めのない短押しは速く（軽くはたく）、溜めるほど本来の長さへ連続に戻る。</summary>
    private float DurationFor(in PunchSpec spec, float held)
        => spec.Duration * float.Lerp(_tuning.TapDurationScale, 1f, Math.Clamp(held / _tuning.FullLoadSeconds, 0f, 1f));

    private void Start(Pending request, in FighterSense sense, float dt)
    {
        var spec = _style.Punches.Of(request.Technique);
        var hand = HandOf(request.Technique);
        var held = MathF.Min(request.Held, _tuning.FullLoadSeconds);
        _held = held;
        _charging = request.Released ? null : hand;
        _chargeHeavy = request.Heavy;
        var load = request.Released ? held : TechniqueExecution.FullLoad;
        if (request.Released && CurrentDefense != Defense.None && _clock <= _counterUntil)
        {
            // 回避で巻き込んだ体（沈み・ひねり）のバネを、この拳へ解く。巻き込みが大きいほど大きい（体が貯めた分だけ。物理のバネが実際の量を決める）。
            load = MathF.Max(load, Coil() * TechniqueExecution.FullLoad);
        }

        var time = request.Released ? dt : -load + MathF.Min(held, load - 1e-6f);
        var duration = DurationFor(spec, request.Released ? MathF.Max(held, load) : held);
        Set(hand, new PunchAction(request.Technique, spec, time, duration, _clock <= _counterUntil,
            AimWorld: spec.ToBody ? sense.OpponentChest : sense.OpponentHead, Load: load));
        if (_clock - _lastStartClock > _lastStartDuration + 0.6714f)
        {
            _chain.Clear(); // 間が空いたら別の連打
        }

        _chain.Add(request.Technique);
        LastCombination = NameOfChain();
        _lastHand = hand;
        _lastStartClock = _clock;
        _lastStartDuration = duration;
        CurrentTechnique = request.Technique;
        _started.Add(request.Technique);
        AttacksStarted++;
        CountLunge(sense); // ステップの最中に打ち始めた: 飛び込み
    }

    /// <summary>
    /// 飛び込み（2026-12-12、ユーザーの指定）: 操作では、飛び込みはプレイヤーが決める。移動＋ステップ（左 Shift・L・パッドの B）で脚のバネを放ち、
    /// その最中に拳を打ち始める（または打ち始めた拳にステップを重ねる）と、踏み込みの勢いが拳に乗る飛び込みになる。体の側は普通のステップと拳で、
    /// 飛び込みのための力や経路は足さない（勢いは脚のバネから物理で出る）。ここでは数えるだけ: ステップが相手の方へ向いていて（前へ 60° の内）、
    /// その拳でまだ数えていなければ 1 回。ボットの自動の飛び込み（<see cref="BotStyle.LungeRange"/>・<see cref="BotStyle.LungeCounter"/>）は操作では使わない。
    /// </summary>
    private void CountLunge(in FighterSense sense)
    {
        if (_clock > _stepUntil || _lungeCountedAt == _lastStartClock)
        {
            return;
        }

        var toward = (sense.OpponentChest - sense.Self.Origin) with { Y = 0f };
        if (toward.LengthSquared() < 1e-6f || Vector3.Dot(Vector3.Normalize(toward), _stepDirection) < 0.5f)
        {
            return;
        }

        _lungeCountedAt = _lastStartClock;
        Lunges++;
    }

    /// <summary>飛び込んだ回数（<see cref="CountLunge"/>: ステップの最中に打ち始めた拳・打ち始めた拳に重ねたステップ）。</summary>
    public int Lunges { get; private set; }

    /// <summary>連打の末尾が、名前のある型（<see cref="Combo.All"/>）のどれと一致するか（最も長いもの）。</summary>
    private string? NameOfChain()
    {
        for (var take = Math.Min(_chain.Count, 4); take >= 2; take--)
        {
            var tail = _chain.GetRange(_chain.Count - take, take);
            var match = Combo.All.FirstOrDefault(c => c.Steps.Count == take && c.Steps.SequenceEqual(tail));
            if (match is not null)
            {
                return match.Name;
            }
        }

        return null;
    }

    private void UpdateCharge(float dt)
    {
        if (_charging is not { } hand)
        {
            return;
        }

        var action = Action(hand);
        var down = _chargeHeavy ? Input.Heavy : Input.Light;
        if (down)
        {
            _held = MathF.Min(_tuning.FullLoadSeconds, _held + dt);
            Set(hand, action with { Time = -TechniqueExecution.FullLoad + MathF.Min(_held, TechniqueExecution.FullLoad - 1e-6f) });
        }
        else
        {
            Set(hand, action with { Time = dt, Load = _held, Duration = DurationFor(action.Spec, _held) });
            _charging = null;
        }
    }

    private void UpdateQueue(in FighterSense sense, float dt)
    {
        if (_queue.Count == 0)
        {
            return;
        }

        for (var i = 0; i < _queue.Count; i++)
        {
            var entry = _queue[i];
            var down = entry.Heavy ? Input.Heavy : Input.Light;
            // 後から押された同じボタンの押下は、先の拳の「押し続け」に数えない（先の拳は、離した時点で離したことになっている）。
            _queue[i] = entry with
            {
                Held = entry.Released ? entry.Held : entry.Held + (down ? dt : 0f),
                Released = entry.Released || !down,
            };
        }

        _queue.RemoveAll(entry => _clock - entry.At > _tuning.BufferSeconds);
        if (_queue.Count == 0 || _charging is not null)
        {
            return;
        }

        var next = _queue[0];
        var nextHand = HandOf(next.Technique);
        var busy = Action(nextHand);
        var handFree = !busy.Active || busy.Time >= busy.Duration * PunchSpec.OutboundShare; // 戻り始めた拳は、もう次を打ち出せる
        var recent = Action(_lastHand);
        var gap = nextHand == _lastHand ? _tuning.SameHandGap : _tuning.AlternateGap;
        var chained = !recent.Active || recent.Time >= recent.Duration * gap;
        if (handFree && chained)
        {
            _queue.RemoveAt(0);
            Start(next, sense, dt);
        }
    }

    private void StartDefense(in FighterSense sense)
    {
        var forecast = _read.Predict();
        var glove = sense.OpponentLeft.Velocity.LengthSquared() >= sense.OpponentRight.Velocity.LengthSquared() ? sense.OpponentLeft : sense.OpponentRight;
        _kind = glove.Velocity.Length() >= _tuning.ReadSpeed * sense.ArmReach
            ? BoxerBot.Classify(sense.Self.InverseRotate(glove.Velocity), glove.Position.Y < sense.OpponentChest.Y)
            : forecast.Kind;
        _defenseSide = sense.Self.WorldToLocal(glove.Position).X >= 0f ? -1f : 1f;
        var way = _local;
        CurrentDefense = DefenseBook.Techniques.MaxBy(d => IntentChoice.DefenseFit(d, way)
            * MathF.Max(IntentChoice.LeastEffect, _style.Defenses.Of(d).Against(_kind)) * Memory.Fresh(d.ToString()));
        Memory.Note(CurrentDefense.ToString());
        if (MathF.Abs(way.X) > MathF.Abs(way.Y))
        {
            // 横＋回避: 押した側へ足・頭を運ぶ（体のローカル +X は左なので、右へ押したら側は −1）。
            _defenseSide = way.X > 0f ? -1f : 1f;
        }

        _lastDefense = CurrentDefense;
        _defended.Add(CurrentDefense);
        _defenseClock = 0f;
    }

    private void CancelAttack()
    {
        _left = default;
        _right = default;
        _charging = null;
        _queue.Clear();
        _chain.Clear();
        _planned.Clear();
        CurrentTechnique = null;
    }

    private readonly record struct Pending(Technique Technique, bool Heavy, float Held, bool Released, float At);
}

using System.Numerics;
using Aigis.Foundation.Voxels;

namespace MiniRing.Bots;

/// <summary>
/// ボクシングの技を使うボット。<see cref="BotStyle"/> の値に従って、次のことを毎サブステップ決める。
/// <list type="bullet">
/// <item>攻め: コンビネーション（<see cref="Combo"/>）を選び、パンチ（<see cref="PunchSpec"/>）を順に打つ。打つ間は体重移動・踏み込み・レベルチェンジもする。</item>
/// <item>守り: 相手の拳が自分へ向かってくるのを見て、反応時間ののちに、来る拳の種類に効く防御技
/// （ブロック・ダッキング・ウィービング・スリップ・スウェー・バックステップ・サイドステップ）を選ぶ。動きは <see cref="DefenseBook"/>。</item>
/// <item>カウンター: 守り切ったら、守り方に合った打ち返しをすぐ出す。</item>
/// <item>足（間合い）: 間合いの出入り、打った後に下がる・回り込む（ピボット）、踏み込んでくる相手をジャブで止める、
/// 相手の周りを回る、ロープ際から離れる。続けて打たれたらクリンチ、近距離ではたまに投げ。</item>
/// </list>
/// 決めるのは指令（拳の目標・頭の位置・移動）だけで、当たるか・どれだけ効くかは物理が決める。乱数は種付きで決定的。
/// </summary>
public sealed partial class BoxerBot : IFighterControl, Brains.ITechniqueControl
{
    /// <summary>
    /// 「向かってくる」とみなす拳の速さ [腕の長さ/s]。腕の長さの単位で見る（PDCA サイクル 1、人形の単位のころ: 絶対の速さ 0.7 m/s では
    /// ほとんどの拳を見落とした）。実物大への相似の換算で 2 → 1.19（腕の長さ/s は 1/時間の次元）。
    /// </summary>
    private const float MinThreatSpeed = 1.192f;
    private const float ThreatHorizon = 0.7553f;

    /// <summary>
    /// 動き出しを読み切ったとき（<see cref="BotStyle.Anticipation"/> = 1）の、気づく拳の速さ [腕の長さ/s] と先読みの時間 [s]。
    /// 拳が相手の体に対してこの速さで動き出せば、まだ遠くても「来る」と見る（防御ドリル D1）。
    /// </summary>
    private const float CueThreatSpeed = 0.4767f;
    private const float CueHorizon = 1.175f;

    /// <summary>
    /// 振りかぶりを合図に読むときの拳の速さ [腕の長さ/s]（<see cref="BotStyle.Anticipation"/> = 1 のとき。0 では実質読まない）。
    /// フックは外へ約 0.15 秒振りかぶってから約 0.18 秒で振り込むので、振り込みを見てからでは人並みの反応時間では間に合わない
    /// （防御ドリル D1 の計測を相似で換算）。振りかぶりの拳はおよそ 1.8 腕の長さ/s で動く。
    /// </summary>
    private const float WindupCueSpeed = 1.490f;

    /// <summary>拳の手がかりが途切れても追跡を続ける時間 [s]（振りかぶりから振り込みへの切り返しで一瞬遅くなる）。</summary>
    private const float ThreatGap = 0.1007f;
    private const float LandWindow = 0.2518f;

    /// <summary>
    /// 拳が狙いを追う時間（その拳の時間に対する割合）。打ち始めのこの間だけ相手の頭（胴）の今の位置を追い、あとはその点へ打ち抜く。
    /// 人の拳は打ち出したら行き先を直せない。以前は当たるまで毎回狙い直していたため、頭をどう動かしても拳が付いてきて、
    /// 合図と同時に回避を始めても右ストレートを 1 発もきれいに外せなかった（回避の基本動作 B2）。
    /// </summary>
    /// <summary>クリンチを考えるダメージ（約 1.7 秒の時定数で減っていく直近の被ダメージ。クリーンヒット 1〜2 発ぶん）。</summary>
    private const float ClinchDamage = 14f;
    private const float ClinchDuration = 1.511f;
    private const float ThrowDuration = 2.182f;
    private const float ApproachTimeout = 2.014f;

    /// <summary>1 回の守りを続ける上限 [s]（拳が向かってくる限り守るが、守ったまま固まらない）。</summary>
    private const float MaxDefenseDuration = 1.175f;

    /// <summary>頭がこれ（腕の長さ単位）より下がっていたら「しゃがんでいる」。</summary>
    private const float CrouchDepth = 0.25f;

    /// <summary>しゃがみの疲れ（続けてしゃがんだ時間）が、立っている間に戻る速さ（しゃがんだ時間の何倍の速さで抜けるか）。</summary>
    private const float CrouchRecovery = 0.7f;

    /// <summary>
    /// しゃがみの疲れの上限 [s]。これを超えたら頭を沈める守り（ダッキング・ウィービング・沈むスリップ）を選びにくくし、
    /// 拳が来続けても沈んだまま守り続けない（起き上がる）。ずっとしゃがんだまま戦わない（予測編 P7: インファイターが 30 % しゃがんでいた）。
    /// </summary>
    private const float CrouchBudget = 0.6714f;

    /// <summary>疲れが上限を超えたとき、頭を沈める守りの重みに掛ける倍率。</summary>
    private const float TiredCrouchWeight = 0.15f;

    /// <summary>頭を沈める守りを、拳が来続けても沈んだまま延ばしてよい上限 [s]（沈まない守りは <see cref="MaxDefenseDuration"/>）。</summary>
    private const float MaxCrouchedDefense = 0.7553f;

    /// <summary>予測で守りを始めたあと、次に予測で動くまでの間 [s]（同じ手がかりで何度も守りを出さない）。</summary>
    private const float PredictionCooldown = 0.8392f;

    /// <summary>相手の打ち始めの間合いから外へ置く余裕（腕の長さ倍、<see cref="BotStyle.EdgeRange"/>）。</summary>
    private const float EdgeMargin = 0.097f;

    private static readonly Hand[] Hands = [Hand.Left, Hand.Right];

    private readonly Random _random;
    private readonly (Combo Combo, float Cumulative)[] _comboTable;

    /// <summary>フィニッシュのコンビネーションの表（<see cref="BotStyle.FinishCombos"/>、名前順の累積の重み）。</summary>
    private readonly (Combo Combo, float Cumulative)[] _finishTable;

    /// <summary>今フィニッシュの表から選ぶ割合（開き × <see cref="BotStyle.FinishComboShare"/>）。表が空なら 0。</summary>
    private float FinishShare => _finishTable.Length == 0 ? 0f : Math.Clamp(Style.FinishComboShare * _hurt.Opening, 0f, 1f);
    private readonly PunchAction[] _hands = new PunchAction[2];
    private readonly ThreatTrack[] _threats = new ThreatTrack[2];
    private readonly Defense? _forcedDefense;
    private readonly AimGoal? _forcedAim;
    private readonly OpponentRead _read = new();

    /// <summary>間合いの層（危険度・さらされ）。</summary>
    private readonly RangeSense _range = new();

    /// <summary>弱った相手を詰める層: 相手の構えの下がりと自分の手応えから読む開き（HurtRead）。</summary>
    private readonly HurtRead _hurt = new();

    /// <summary>相手の開き（0..1、<see cref="HurtRead.Opening"/>）。調べもの・テスト用。</summary>
    internal float Opening => _hurt.Opening;

    private float Tuck(Hand hand) => TechniqueExecution.Tuck(_hands[(int)hand], Style.ElbowTuck, _defense != Defense.None && _defenseKind == PunchKind.Body);

    /// <summary>調べもの用: その手でいま出している拳の技（出していなければ null）と、狙った点（ワールド）。</summary>
    internal (Technique? Technique, bool ToBody, Vector3 Aim) PunchOf(Hand hand)
        => _hands[(int)hand] is { Active: true, Time: >= 0f } action ? (action.Technique, action.Spec.ToBody, action.AimWorld) : (null, false, default);

    /// <summary>調べもの用: その手の技の状態そのもの（溜め・打ち出し・戻りの時計を含む。当たった後は Technique が null になる）。</summary>
    internal PunchAction ActionOf(Hand hand) => _hands[(int)hand];

    /// <summary>調べもの用: 今の蹴りの経過時間 [s]（蹴っていなければ 0）。</summary>
    internal float KickTime => _kickTime;

    /// <summary>調べもの用: 足の運びが最後に目指した距離（自分の腕の長さ倍）・休む度合い・守り中か・打ちに行っているか。</summary>
    internal (float Desired, float RestNeed, bool Defending, bool Attacking) ProbeState => (_lastDesired, RestNeed, _defense != Defense.None, _wantAttack || _combo is not null || AnyPunchActive);

    /// <summary>弱った相手を詰める強さ（0..1）: 開き × <see cref="BotStyle.FinishPress"/>。</summary>
    private float Press => MathF.Min(1f, Style.FinishPress * _hurt.Opening);

    /// <summary>戦略の層のこの歩の答え（<see cref="BotStyle.GamePlan"/> が無い・重み 0・表が無ければ null）。</summary>
    private PlanChoice? _plan;

    /// <summary>調べもの・テスト用: 戦略の層のこの歩の答え。</summary>
    internal PlanChoice? Plan => _plan;

    /// <summary>戦略の層の手数の倍率を、重みの割合で 1 から寄せたもの（層が無ければちょうど 1: 掛けてもビット単位で変わらない）。</summary>
    private float PlanTempo => _plan is { } plan ? 1f + ((plan.Tempo - 1f) * Style.GamePlan!.Weight) : 1f;

    private float _lastDesired;

    /// <summary>
    /// 判断の記録の受け口（bottrace、docs/BOT_TRACE.md）。null（既定）なら何もしない。付けても外しても判断・乱数の消費・数値は変わらない:
    /// 記録は、すでに求めた値を写すだけで、乱数は引いた後に写す。
    /// </summary>
    internal IBotTraceSink? Trace { get; set; }

    private int _traceIndex;
    private float _traceTime;

    /// <summary>確率の関門の乱数を引く（引くのは今までと同じ 1 回）。記録があれば、確率と引いた値を渡す（結果は呼ぶ側が <c>draw &lt; p</c> で決める）。</summary>
    private float Draw(string kind, float probability, string context = "")
    {
        var draw = _random.NextSingle();
        if (Trace is { } sink)
        {
            sink.Choice(new BotTraceChoice($"gate:{kind}", _traceTime, context, probability, draw, [], [], draw < probability ? "pass" : "fail"));
        }

        return draw;
    }

    /// <summary>重みつきの選択を記録して、選んだ結果をそのまま返す（記録が無ければ呼ばない。呼ぶ側が <see cref="Trace"/> を確かめる）。</summary>
    private T TraceWeighted<T>(string kind, string context, IEnumerable<(string Name, float Weight)> candidates, float draw, T chosen)
    {
        var list = candidates.ToList();
        Trace?.Choice(new BotTraceChoice(kind, _traceTime, context, float.NaN, draw, [.. list.Select(c => c.Name)], [.. list.Select(c => c.Weight)], chosen?.ToString() ?? "none"));
        return chosen;
    }

    /// <summary>調べもの用: 打ちに行って、打つ間合いに入れないまま諦めた回数。</summary>
    internal int ApproachGiveUps { get; private set; }

    /// <summary>いまの危険度（観戦・調査用）。</summary>
    internal float Danger => _range.Danger;
    private float _predictionCooldown;
    private bool _predicted;
    private bool _predictedPunchCame;
    private Combo? _combo;
    private int _comboIndex;
    private float _comboClock;
    private bool _comboIsCounter;
    private bool _wantAttack;
    /// <summary>攻めに入るとき先に決めた蹴り（<see cref="BotStyle.KickPlan"/>）。その蹴りの始めの間合いまで近づいて蹴る。</summary>
    private (KickTechnique Kick, bool Lead)? _plannedKick;
    private float _approachTime;
    private float _cooldown = 1.678f; // 最初の攻めまでの間 [s]
    private float _exitTimer;
    private Defense _defense;
    private float _defenseTime;
    private float _defenseDuration;

    /// <summary>しゃがみの疲れ [s]: しゃがんでいる間に溜まり、立てば抜ける。</summary>
    private float _crouchTime;
    private bool _crouchTired;
    private bool _defenseHit;
    private float _defenseSide;
    private float _defenseProgress;
    private Combo? _plannedCounter;
    private float _plannedCounterAt;
    private bool _counterLaunched;
    private PunchKind _defenseKind;
    private DefenseMove _defenseMove = new();
    private float _pivotTimer;
    private float _pivotSide;
    private float _stopJabCooldown;
    private float _opponentClosing;
    private float _ropeEscapeSide;

    /// <summary>
    /// 守っていない時の頭の高さ（ワールド）。守りの拳を構えの高さに残すときの基準（<see cref="DefenseMove.GloveAnchor"/>）。
    /// 体フレームの原点は肩なので、体フレームの高さで覚えると、腰から沈んだとき肩と一緒に拳も下がってしまう（レビュー指摘）。
    /// </summary>
    private float? _stanceHeadY;

    private float _clinchTime = -1f;
    private float _throwTime = -1f;
    private Hand _throwHand;
    private float _recentDamage;
    private float _circleDirection = 1f;
    private float _circleTimer;
    private Vector3 _headIdle;
    private float _headIdleTimer;
    private float _rhythmPhase; // 構えのリズムの位相 [rad]（BotStyle.RhythmHz。時計は試合の時間だけ: 決定的）
    private Vector3 _head;
    private bool _opponentHighGuard;
    private float _reach;
    private float _gapSide;

    /// <param name="style">戦い方。</param>
    /// <param name="seed">乱数の種。</param>
    /// <param name="forcedDefense">
    /// 防御ドリル用: 気づいた拳には（効き目の表に関わらず）必ずこの技で守る。守る率は <see cref="BotStyle.DefenseRate"/> のまま。
    /// </param>
    /// <param name="memory">守りの効き目の記憶（<see cref="BotStyle.LearnDefense"/> のとき）。ラウンドをまたいで覚えるなら同じものを渡す。null なら新しく作る。</param>
    /// <param name="forcedAim">ドリル用の固定した狙い。null なら通常の重み抽選。体・威力は変えない。</param>
    public BoxerBot(BotStyle style, int seed, Defense? forcedDefense = null, DefenseMemory? memory = null, AimGoal? forcedAim = null)
    {
        ArgumentNullException.ThrowIfNull(style);
        Style = style.Validated();
        _random = new Random(seed);
        _forcedDefense = forcedDefense is Defense.None ? null : forcedDefense;
        _forcedAim = forcedAim;
        Memory = Style.LearnDefense ? memory ?? new DefenseMemory(Style) : null;
        // 名前順の累積の重み。辞書の並び（JSON の読み書きで変わりうる）に依らず、同じ種なら同じ型を選ぶ。
        var cumulative = 0f;
        _comboTable = Style.ComboWeights.Where(p => p.Value > 0f).OrderBy(p => p.Key, StringComparer.Ordinal)
            .Select(p => (Style.ComboNamed(p.Key), cumulative += p.Value)).ToArray();
        var finishCumulative = 0f;
        _finishTable = Style.FinishCombos.Where(p => p.Value > 0f).OrderBy(p => p.Key, StringComparer.Ordinal)
            .Select(p => (Style.ComboNamed(p.Key), finishCumulative += p.Value)).ToArray();
    }

    /// <summary>
    /// ボットの判断の仕組みの版。スタイルの値が同じでも、仕組みが変われば同じ入力から違う試合になるので、記録はこの版を持ち、違う版の記録は再生しない。
    /// 変えたら 1 増やし、docs/VERSIONS.md の先頭に 1 行足す。
    /// </summary>
    public const int LogicVersion = 142; // 142（枝 claude/bokuto-gonosen）: 左手で武器を受けた選手は、左右を鏡に写して同じ技・守りで戦う（LeftHanded）。141（枝 claude/peaceful-dijkstra-757064、枝の中では 140）: 添える手だけに残った武器は捨てて拳で戦う。140（枝 claude/tv-bokuto）: 動作の腕が自分の体を避け、武器を持つ選手は型の構えで立つ。履歴は docs/VERSIONS.md
    private ClawBot? _claws;
    private readonly HandShape[] _shapes = new HandShape[2];
    private KickTechnique? _kick;
    private Hand _kickSide;
    private ElbowTechnique? _elbow;
    private Hand _elbowSide;
    private float _elbowTime;
    private Vector3 _elbowAimWorld;
    public ElbowTechnique? CurrentElbow => _elbow;
    private float _kickTime;

    /// <summary>今の蹴りの向き・狙いを決めたか（蹴りを選んでから最初の歩で決める）。</summary>
    private bool _kickSet;
    private bool _kickLead; // 前の足で蹴るか（BotStyle.LeadKickWeights から選んだ蹴り）

    /// <summary>今の蹴りの長さ [s]。技が自分の長さを持つなら（人の動きから作った手本 <see cref="KickSpec.Seconds"/>、手作りの蹴りは <see cref="KickSpec.Duration"/>）それ。四足の体だけスタイルの値（P9、判断の版 82: 以前は手作りの蹴りもスタイルの 1.3〜1.6 s で、人の蹴り 0.7〜1.1 s の倍近く遅かった）。</summary>
    private float KickLength(bool fourLegged)
    {
        if (fourLegged || _kick is not { } kind)
        {
            return Style.KickDuration;
        }

        var spec = KickSpec.Of(kind);
        return spec.SecondsFor(_kickSide, Style.Lead) ?? spec.Duration;
    }

    private Vector3 _kickAim;
    private Vector3 _kickAimWorld;
    public KickTechnique? CurrentKick => _kick;

    /// <summary>四足の鎌を振っている最中か（観戦・集計用。四足でなければ偽）。</summary>
    internal bool ClawSwinging => _claws?.Swinging == true;

    public BotStyle Style { get; }

    public BotStats Stats { get; } = new();

    /// <summary>相手の読み（覚えた拳の数・打ち始めの間合い。観戦・調査用）。</summary>
    internal OpponentRead Opponent => _read;

    /// <summary>今の片手の拳の技の状態（読むだけ。ドリル combolab が拳ごとの体の動きの時刻を測るため）。</summary>
    internal PunchAction HandAction(Hand hand) => _hands[(int)hand];

    /// <summary>最後に出した拳が、その連打の何発目か（0 始まり。読むだけ: combolab が拳を型の順に分けるため）。</summary>
    internal int LastComboStep { get; private set; }

    /// <summary>いまの守りの側（体フレームの X の符号、調査用）と、予測で始めた守りか。</summary>
    internal (float Side, bool Predicted) DefenseSide => (_defenseSide, _predicted);

    /// <summary>いま出している守り（観戦・集計用）。</summary>
    public Defense CurrentDefense => _defense;

    /// <summary>その手で出している（または当たり判定の猶予中の）パンチ（観戦・集計用）。</summary>
    public Technique? CurrentTechnique(Hand hand)
    {
        if (_claws is not null)
        {
            return null;
        }

        var action = _hands[(int)hand];
        return action.Time >= 0f && action.Time < action.Duration + LandWindow ? action.Technique : null;
    }

    public FighterCommand Read(in FighterSense sense, float dt)
    {
        if (Trace is not { } sink)
        {
            return ReadCore(sense, dt);
        }

        _traceTime += dt;
        var command = ReadCore(sense, dt);
        var forecast = _read.Predict(); // 読むだけ（状態も乱数も変えない）
        sink.Step(new BotTraceStep(
            _traceIndex++, _traceTime, ReachGap.ToOpponent(sense), sense.ArmReach, _lastDesired, RestNeed, _range.Danger, _hurt.Opening, _plan,
            _defense != Defense.None, _wantAttack || _combo is not null || AnyPunchActive, _defense, _combo?.Name, _comboIndex,
            _kick, _elbow, _wantAttack, _cooldown, _stamina, _faintness, forecast));
        return command;
    }

    /// <summary>倒れた相手を、四足の鎌の振り（<see cref="ClawBot"/>）で攻めるか（<see cref="BotStyle.ClawGround"/>。鎌が 1 本でも残っているとき）。真なら <see cref="GroundStriker"/> は指令を差し替えない。</summary>
    internal bool ClawsGround(in FighterSense sense) => sense.SelfBuild?.FourLegged == true && Style.ClawGround >= 0.5f && GroundStrike.Applies(sense)
        && (sense.BladeGrip(Hand.Left) ?? sense.BladeGrip(Hand.Right)) is not null;

    private FighterCommand ReadCore(in FighterSense sense, float dt)
    {
        var fourLegged = sense.SelfBuild?.FourLegged == true;

        var perceiveStart = StepProfile.Begin();
        var attack = _attackPerception.Update(sense, dt);
        StepProfile.End(StepProfile.Slot.BotPerceive, perceiveStart);
        _faintness = float.IsFinite(sense.SelfFaintness) ? Math.Clamp(sense.SelfFaintness, 0f, 1f) : 0f;
        _stamina = float.IsFinite(sense.SelfStamina) ? Math.Clamp(sense.SelfStamina, 0f, 1f) : 1f;
        var self = sense.Self;
        var reach = sense.ArmReach;
        _reach = reach;
        _build = BuildRead.From(sense);
        var toOpponent = sense.OpponentChest - self.Origin;
        toOpponent.Y = 0f;
        var flat = toOpponent.Length();
        var dir = flat > 1e-3f ? toOpponent / flat : self.Forward;
        // 拳の間合いは両肩から相手のあごまでで測る（ReachGap。スタイルの間合いの値の単位）。
        var distance = ReachGap.ToOpponent(sense);
        _reachPerChest = flat > 1e-3f ? distance / flat : 1f;
        _lungeReach = reach;
        var headLocal = sense.SelfHead == default ? new Vector3(0f, 0.3f * reach, 0f) : self.WorldToLocal(sense.SelfHead);

        _recentDamage *= MathF.Exp(-dt / 1.678f); // 時定数 1.678 s（人形の単位の 1 s を相似で換算）
        if (!sense.OpponentAlive && ClawsGround(sense))
        {
            ResetActions();
            _read.Pause(); // 倒れている間の姿勢の差を、起き上がった歩で速さと読まない
            _crouchTime = MathF.Max(0f, _crouchTime - (CrouchRecovery * dt));
            _claws ??= new ClawBot(Stats);
            return _claws.Read(new FighterCommand(Vector3.Zero, dir, default, default), sense, dt, Style);
        }

        if (!sense.OpponentAlive)
        {
            ResetActions();
            _claws = null;
            _read.Pause();
            _crouchTime = MathF.Max(0f, _crouchTime - (CrouchRecovery * dt)); // 相手が倒れている間に、しゃがみの疲れも抜ける
            var back = Math.Clamp((distance - (Style.NeutralRange + 0.291f) * reach) / reach * 3f, -1f, 0f);
            _head = Vector3.Lerp(_head, Vector3.Zero, 1f - MathF.Exp(-4.767f * dt));
            return new FighterCommand(dir * back, dir,
                new HandCommand(Guard(Hand.Left, reach, headLocal), false), new HandCommand(Guard(Hand.Right, reach, headLocal), false), _head);
        }

        _claws = fourLegged ? _claws ?? new ClawBot(Stats) : null;

        if (_defense == Defense.None)
        {
            _stanceHeadY = self.Origin.Y + headLocal.Y;
        }

        _seenHead = self.LocalToWorld(headLocal);
        _seenBody = self.Origin - new Vector3(0f, 0.3f * reach, 0f);
        if (_defense != Defense.None && Memory is not null)
        {
            // 守りの間、相手の拳が守りを始めた時の頭（胴）の所へどこまで近づいたか（届いた拳だけを覚えるため）。
            foreach (var hand in Hands)
            {
                var glove = sense.Opponent(hand).Position;
                if (glove != default)
                {
                    _defenseClosest = MathF.Min(_defenseClosest, Vector3.Distance(glove, _defenseAnchor));
                }
            }
        }

        var read2Start = StepProfile.Begin();
        _read.Observe(sense, dt);
        // 間合いの層: 危ない所にいるか（危険度）と、そこに居続けた時間を、ほかの判断より先に見る。
        _range.Update(sense, _seenHead, attacking: _combo is not null || _wantAttack || AnyPunchActive, Style, dt);
        UpdateReachRead(sense, reach);
        _hurt.Observe(sense, Style, dt);
        // 戦略の層: 得意な間合いの表・傷み・疲れ・意識・試合の時刻から、普段に立つ距離と手数を決める（層が無ければ何もしない）。
        _plan = Style.GamePlan is { Weight: > 0f } gamePlan
            ? GamePlan.Decide(gamePlan, new PlanInputs(_hurt.Opening, sense.OpponentWinded, sense.OpponentInjury, _stamina, _faintness, sense.SelfInjury, sense.Match))
            : null;
        Stats.InRange(_range.Danger, attacking: _combo is not null || _wantAttack || AnyPunchActive, dt);
        UpdatePrediction(sense, dt);
        UpdateGuess(sense, dt);
        UpdateThreats(sense, dt);
        StepProfile.End(StepProfile.Slot.BotRead2, read2Start);
        var chooseStart = StepProfile.Begin();
        UpdateDefense(distance, reach, dt);
        if (attack is { } observed)
        {
            var seen = observed.Sense with { Self = self, SelfHead = sense.SelfHead, ArmReach = reach, SelfBody = sense.SelfBody };
            var offset = seen.OpponentChest - self.Origin;
            offset.Y = 0f;
            var attackChest = offset.Length();
            var attackDirection = attackChest > 1e-3f ? offset / attackChest : self.Forward;
            var attackDistance = ReachGap.ToOpponent(seen);
            _lungeDistance = attackDistance; // 守りと一緒の飛び込みは、攻めと同じ感覚を通した間合いで決める（次の歩の守りの始めに使う）
            ReadOpponentGuard(seen);
            UpdateStopJab(seen, attackDirection, attackDistance, reach, dt);
            UpdateAttack(attackDistance, attackChest, reach, dt);
            UpdateKick(seen, attackDistance, dt);
            UpdateElbow(seen, dt);
            UpdatePunches(observed, sense.SelfHead, dt);
        }
        else if (_kick is not null && _kickTime < 0f)
        {
            // 体重を軸足へ移す間（KickShift）は相手が見えなくても進める（見えない間に寄せたまま固まらない）。
            _kickTime = MathF.Min(0f, _kickTime + dt);
        }

        StepProfile.End(StepProfile.Slot.BotChoose, chooseStart);
        var executeStart = StepProfile.Begin();
        var grip = (Left: false, Right: false);
        var left = Guard(Hand.Left, reach, headLocal);
        var right = Guard(Hand.Right, reach, headLocal);
        foreach (var hand in Hands)
        {
            var action = _hands[(int)hand];
            if (action.Active)
            {
                var aim = self.WorldToLocal(action.AimWorld) + action.AimOffset;
                var target = TechniqueExecution.Punch(TechniqueExecution.HandPhase(action, Style.BodyLead), hand, Style.Lead, Guard(hand, reach, headLocal), aim, reach);

                Set(hand, ref left, ref right, target);
            }
        }

        // 引き手: 拳を出している間、出していない手をあごを守る構えへ引き寄せる（BotStyle.Hikite。体は手の目標の差から打つ手の側へ先にひねる）。
        foreach (var hand in Hands)
        {
            var other = Opposite(hand);
            var share = Style.Hikite * TechniqueExecution.HikiteShare(_hands[(int)hand], Style.BodyLead);
            if (share > 0f && !_hands[(int)other].Active)
            {
                Set(other, ref left, ref right, TechniqueExecution.Hikite(Guard(other, reach, headLocal), ChinGuard(other, reach, headLocal), share));
            }
        }

        var move = Footwork(self, dir, distance, reach, sense.Arena, sense.Terrain, dt, sense.Hazards);
        if (_defense != Defense.None)
        {
            DefenseGloves(sense, reach, headLocal, self.Origin.Y, ref left, ref right);
        }

        if (_clinchTime >= 0f || _throwTime >= 0f)
        {
            GrappleTargets(sense, reach, dt, ref left, ref right, ref grip, ref move, dir);
        }

        _head = Vector3.Lerp(_head, HeadTarget(reach, dt), 1f - MathF.Exp(-(_defense is Defense.None ? 7.150f : _defenseMove.Rate) * dt));
        var crouched = _head.Y < -CrouchDepth * reach;
        _crouchTime = crouched ? _crouchTime + dt : MathF.Max(0f, _crouchTime - (CrouchRecovery * dt));
        // 一度疲れたら、疲れが抜けきるまで（立ち上がって息を整えるまで）沈む守りを控える。
        _crouchTired = _crouchTime > CrouchBudget || (_crouchTired && _crouchTime > 0f);
        Stats.Tick(dt, crouched, _defense != Defense.None, _hands[0].Active || _hands[1].Active);
        var length = KickLength(fourLegged);
        var rest = new Vector3(_kickSide.LocalSide() * 0.2f * reach, -1.4f * reach, 0f);
        var kickSpec = _kick is { } kickKind ? KickSpec.Of(kickKind) : (KickSpec?)null;
        // 体の向きを回す蹴り: 向きは相手へ向けた向きから回す（FaceDirection の目標）。狙い（体フレーム）は体が回るにつれて動くので毎歩求め直す。
        var kickTwist = 0f;
        var kickFace = dir;
        if (_kickTime < 0f)
        {
            kickSpec = null; // 体重を軸足へ移している間（KickShift）は脚を上げない
        }

        if (kickSpec is { Turns: true } turning && !fourLegged)
        {
            kickTwist = turning.TorsoTwist(_kickSide, _kickTime, length);
            if (turning.Rotates)
            {
                var yaw = turning.FaceYaw(_kickSide, _kickTime, length);
                kickFace = Vector3.Transform(dir, Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw));
                _kickAim = self.WorldToLocal(_kickAimWorld);
            }
        }

        var leg = kickSpec is { } spec
            ? fourLegged
                ? FrontLegStrike.At(sense.SelfLeg(_kickSide), self.WorldToLocal(_kickAimWorld), _kickTime / length, spec.Technique != KickTechnique.Front, _kickSide)
                : spec.Evaluate(_kickSide, _kickTime, length, rest, _kickAim, reach, sense.SelfLeg(_kickSide), Style.Lead)
            : (LegCommand?)null;
        var leftHand = new HandCommand(left, grip.Left, Spring(Hand.Left), Shape: _shapes[0], Tuck: Tuck(Hand.Left));
        var rightHand = new HandCommand(right, grip.Right, Spring(Hand.Right), Shape: _shapes[1], Tuck: Tuck(Hand.Right));
        var head = _head;
        var elbowTwist = 0f;
        if (_elbow is { } elbowKind)
        {
            // 肘打ち: 肘を出す腕の指令（拳の目標 = 耳へ畳む・肘の点の目標）を、その手の指令に差し替える。胴のひねり・踏み込み・前傾も経路から。
            var elbowSpec = ElbowSpec.Of(elbowKind);
            var elbowCommand = TechniqueExecution.Elbow(elbowSpec, _elbowSide, _elbowTime, elbowSpec.Duration, Guard(_elbowSide, reach, headLocal), self.WorldToLocal(_elbowAimWorld), reach);
            if (_elbowSide == Hand.Left)
            {
                leftHand = elbowCommand with { Grip = grip.Left, Shape = _shapes[0] };
            }
            else
            {
                rightHand = elbowCommand with { Grip = grip.Right, Shape = _shapes[1] };
            }

            elbowTwist = elbowSpec.TorsoTwist(_elbowSide, _elbowTime, elbowSpec.Duration);
            head += elbowSpec.HeadShift(_elbowSide, _elbowTime, elbowSpec.Duration, reach);
            move += dir * elbowSpec.StepEnvelope(_elbowTime, elbowSpec.Duration);
        }

        StepProfile.End(StepProfile.Slot.BotExecute, executeStart);
        var command = new FighterCommand(move, kickFace, leftHand, rightHand, head, LoadTwist() + kickTwist + elbowTwist, LeftLeg: _kickSide == Hand.Left ? leg : null, RightLeg: _kickSide == Hand.Right ? leg : null,
            Step: _kick is null && _clinchTime < 0f && _throwTime < 0f ? _step + TechniqueExecution.GroundDrive(_hands[(int)Hand.Left], kickFace, 0f, TechniqueExecution.PunchGroundDrive, Style.PunchDrive)
                + TechniqueExecution.GroundDrive(_hands[(int)Hand.Right], kickFace, 0f, TechniqueExecution.PunchGroundDrive, Style.PunchDrive) : Vector3.Zero);
        // 足場の会場: 足運び・技の踏み込み（拳・肘・掴み）を足した後の歩く指令とステップの全部を、地形の読みで曲げる（どの動きも同じ式を通る。武器のボットも同じ <see cref="TerrainFooting"/>）。
        command = _footing.Apply(sense, command, dt);

        return _claws?.Read(command, sense, dt, Style) ?? command;
    }

    /// <summary>
    /// 体の動きとタメを拳へ移すか（<see cref="HandCommand.Spring"/>）: 拳を出していく間。溜め（引いて縮めた体のバネ）・回避・前の拳で
    /// 動いた体の運動量が拳に乗る。溜めの無い拳・止まった体から出す拳には、渡すものがほとんど無い（場合分けしない）。
    /// </summary>
    private float Spring(Hand hand) => TechniqueExecution.Spring(TechniqueExecution.HandPhase(_hands[(int)hand], Style.BodyLead));

    public void OnPunchLanded(Hand hand, float damage)
    {
        _hurt.Landed(damage); // 打った本人の手応え（溜めの間の接触も、当たった重さは手に伝わる）
        LandedForStats(hand, damage);
    }

    private void LandedForStats(Hand hand, float damage)
    {
        var action = _hands[(int)hand];
        // 溜めの間（拳はまだ構え）の接触は、その拳の命中に数えない（レビュー指摘）。
        if (action.Technique is { } technique && action.Time >= 0f && action.Time < action.Duration + LandWindow)
        {
            Stats.Landed(technique, damage, action.Counter);
            _hands[(int)hand] = action with { Technique = null }; // 1 発で 1 回だけ数える
        }
    }

    public void OnPunchTaken(in HitEvent hit)
    {
        _recentDamage += hit.Damage;
        if (_defense != Defense.None)
        {
            _defenseHit = true;
            _defenseDamage += hit.Damage;
        }
        else
        {
            Stats.TookOpenHit();
        }
    }

    /// <summary>自分の意識が薄れた度合い（<see cref="FighterSense.SelfFaintness"/>）。</summary>
    private float _faintness;

    /// <summary>自分のスタミナ（<see cref="FighterSense.SelfStamina"/>、0..1）。</summary>
    private float _stamina = 1f;

    private float RestNeed
    {
        get
        {
            var t = Math.Clamp(1f - (_stamina / Style.RestBelow), 0f, 1f);
            // 弱った相手を詰める層: 相手が開いているほど休みを後回しにする（FinishSpend。蓄えが無ければ体が動かないのは物理が決める）。
            return t * t * (3f - (2f * t)) * (1f - (Style.FinishSpend * _hurt.Opening));
        }
    }

    /// <summary>
    /// いまの手数（<see cref="BotStyle.Aggression"/> にペース配分を掛けたもの）: スタミナが <see cref="BotStyle.PaceKnee"/> を下回ると、
    /// 0 で <c>1 − PaceDrop</c> 倍までなめらかに落とす。
    /// </summary>
    internal float PacedAggression => Paced(Style, _stamina);

    /// <summary>スタミナ <paramref name="stamina"/> のときの手数（<see cref="PacedAggression"/>）。</summary>
    internal static float Paced(BotStyle style, float stamina)
    {
        var t = Math.Clamp(stamina / style.PaceKnee, 0f, 1f);
        var smooth = t * t * (3f - (2f * t));
        return style.Aggression * (1f - (style.PaceDrop * (1f - smooth)));
    }

    /// <summary>前の手は前へ、後ろの手はあご寄り。危険度で上げた構えを共有の経路へ渡す。</summary>
    public Vector3 Guard(Hand hand, float reach, Vector3 headLocal)
    {
        var height = Style.GuardHeight + ((BotStyle.MaxGuardHeight - Style.GuardHeight) * Style.RangeGuard * _range.Danger);
        return TechniqueExecution.Guard(hand, Style.Lead, reach, headLocal, height, Style.GuardWidth, Style.GuardReach, _faintness, Style.TiredGuardDrop * TechniqueExecution.Tiredness(_stamina));
    }

    /// <summary>引き手の行き先（あごを守る構え）。構えと同じ高さ・疲れの下げを使う。</summary>
    private Vector3 ChinGuard(Hand hand, float reach, Vector3 headLocal)
    {
        var height = Style.GuardHeight + ((BotStyle.MaxGuardHeight - Style.GuardHeight) * Style.RangeGuard * _range.Danger);
        return TechniqueExecution.ChinGuard(hand, Style.Lead, reach, headLocal, height, Style.GuardWidth, Style.GuardReach, _faintness, Style.TiredGuardDrop * TechniqueExecution.Tiredness(_stamina));
    }

    /// <summary>
    /// 相手の届く長さ（<see cref="BotStyle.RangeThreat"/> ＋ 境目の幅）の外へ立つときに足す余白 [腕の長さ]。
    /// 前は「構えで頭が胸より 0.1 腕前へ出る分」として胸と胸へ直す値だったが、前の体で測ると相手の肩（胸の 0.25 腕上）から自分の頭までは胸と胸とほぼ同じで（<c>ReachRangeProbe</c>）、
    /// 実際は余白として働いていた。届く間合い（<see cref="ReachGap"/>）へ移したとき、前の体の立ち位置を保つ値（0.9703 × (1.2 + 0.15 + 0.1) − 0.013 − (1.128 + 0.15)）にした。
    /// </summary>
    private const float RangeHeadLead = 0.116f;

    /// <summary>今の歩の届く間合い ÷ 胸と胸の水平な距離（戦略の表の胸と胸の距離を届く間合いへ直す）。</summary>
    private float _reachPerChest = 1f;

    /// <summary>間合いの層で普段の立ち位置を外へ寄せた分 [腕の長さ]（前の歩の足運びで求めた値）。</summary>
    private float _keepOutShift;

    /// <summary>打ちに入る間合い（胸と胸、腕の長さ倍）: スタイルの値に、立ち位置を外へ寄せた分を足す（寄せた所から打ちに入れるように）。</summary>
    private float EngageRange => (Style.EngageRange * _build.StandOff(Style)) + _keepOutShift;

    /// <summary>体格を読む層（<see cref="BuildRead"/>）: 自分と相手の寸法の比。同じ体格なら全ての倍率が 1。</summary>
    private BuildRead _build;

    /// <summary>先に決めた蹴りの始めの間合い（腕の長さの倍数）。</summary>
    private float StartRangeOf((KickTechnique Kick, bool Lead) plan)
        => KickSpec.Of(plan.Kick).StandoffFor(plan.Lead ? Style.Lead : (Style.Lead == Hand.Left ? Hand.Right : Hand.Left), Style.Lead);

    /// <summary>打ちに入る間合い（胸と胸、腕の長さ倍）: 腕が相手より短いほど相手の腕の内側へ深く入る（<see cref="BotStyle.BuildInside"/>）。</summary>
    private float AttackRangeNow => Style.AttackRange * _build.Inside(Style);

    /// <summary>
    /// 武器の届く距離を読む（<see cref="BotStyle.ReachEntry"/>・<see cref="BotStyle.ReachWait"/>）: 相手の武器の長さ（腕の長さ単位、素手は 0）と、武器の先の速さから出る隙の度合い 1 / (1 + (v / <see cref="BotStyle.ReachSwing"/>)²)。
    /// 隙が大きいほど打ちに入る間合い・飛び込みの幅を広げ（ReachEntry）、隙が小さいほど立ち位置を相手の届く外へ寄せる（ReachWait）。武器の種類は見ない（長さと速さだけ）。
    /// </summary>
    private void UpdateReachRead(in FighterSense sense, float reach)
    {
        var blade = sense.OpponentBlade;
        if (!blade.Present || reach <= 1e-5f || (Style.ReachEntry <= 0f && Style.ReachWait <= 0f))
        {
            _entryExtra = 0f;
            _waitShare = 0f;
            return;
        }

        var longer = MathF.Min(1f, Vector3.Distance(blade.Hilt, blade.Tip) / reach);
        var speed = blade.TipVelocity.Length() / Style.ReachSwing;
        var open = 1f / (1f + (speed * speed));
        _entryExtra = Style.ReachEntry * longer * open;
        _waitShare = Style.ReachWait * longer * (1f - open);
    }

    /// <summary>武器の相手に広げる打ちに入る間合い [腕の長さ]（<see cref="BotStyle.ReachEntry"/>）。</summary>
    private float _entryExtra;

    /// <summary>武器の相手の届く外へ寄せる割合（<see cref="BotStyle.ReachWait"/>）。</summary>
    private float _waitShare;

    /// <summary>飛び込みの幅 [腕の長さ]: 普段の幅に、武器の相手に広げた分を足す（上限は体が詰められる長さ）。</summary>
    private float LungeSpan => MathF.Min(BotStyle.MaxLungeRange, Style.LungeRange + _entryExtra);

    // ── 補助 ──

    private void ResetActions()
    {
        _combo = null;
        _wantAttack = false; _plannedKick = null;
        _lungeTime = 0f;
        _comboLunged = false;
        if (_defense != Defense.None)
        {
            EndDefenseStats(learn: false);
        }

        _defense = Defense.None;
        _clinchTime = -1f;
        _throwTime = -1f;
        foreach (var hand in Hands)
        {
            _hands[(int)hand] = _hands[(int)hand] with { Time = _hands[(int)hand].Duration + LandWindow };
        }
    }

    /// <summary>
    /// 拳に合わせた体の動き（頭の動き・踏み込み）の大きさ。溜めの間（Time が負）は 0（逆へ引く: <see cref="TechniqueExecution.Wound"/>）、
    /// 拳が出てからは拳の振りに合わせて山を描く。
    /// </summary>
    private static float Envelope(in PunchAction action) => TechniqueExecution.Envelope(action);

    /// <summary>
    /// 溜めの胴のひねり [rad]（正で右肩が前）: 溜めの間に打つ手の肩を後ろへ引いて胴のバネを縮め（拳より先に動く、読める手がかり）、
    /// 打ち出したら前へ回してバネの反発を拳に乗せる（<see cref="Spring"/>）。その後は腕の動きからのひねり（<see cref="PunchMechanics.TorsoTwist"/>）へ引き継ぐ。
    /// </summary>
    private float LoadTwist()
    {
        var twist = 0f;
        foreach (var hand in Hands)
        {
            twist += TechniqueExecution.Twist(_hands[(int)hand], hand);
        }

        return twist;
    }

    /// <summary>
    /// 予測の回避: 相手の読み（<see cref="OpponentRead"/>）が「まもなく来る」と見積もったら、拳が出る前に守りを始める。
    /// 確からしさの閾値は <see cref="BotStyle.Prediction"/> が大きいほど低い（早く動くが、釣られやすい）。
    /// <para>
    /// 間合い・リズム・体の手がかりを合わせた見積もりで動くが、体の手がかり（ひねり・前傾）が「打たない」側を示している時は動かない。
    /// 実際のボクサーも状況から来る拳を見込み、体の動き出しと合わせて避ける（Martínez de Quel ほか 2019）。
    /// 体の手がかりを引き金に必須にした版は、手がかりが物理の遅れで溜めの終わりにしか出ず、動き出しが拳の 0.05 秒前まで遅れて外し切れなかった
    /// （予測編 P3: 溜め 0.12 秒で頭 98 %、必須にしなければ 15 %）。
    /// </para>
    /// </summary>
    private void UpdatePrediction(in FighterSense sense, float dt)
    {
        _predictionCooldown = MathF.Max(0f, _predictionCooldown - dt);
        if (Style.Prediction <= 0f || _predictionCooldown > 0f || _defense != Defense.None || Grappling || AnyPunchActive)
        {
            return;
        }

        var head = sense.SelfHead == default ? sense.Self.Origin + new Vector3(0f, 0.3f * sense.ArmReach, 0f) : sense.SelfHead;
        var forecast = _read.Predict();
        if (forecast.Likelihood < PredictionThreshold || forecast.BodyEvidence < Style.BodyCue || OutOfReach(sense, head))
        {
            return;
        }

        _predictionCooldown = PredictionCooldown;
        var defense = _forcedDefense ?? Choose(forecast.Kind);
        StartDefense(defense, forecast.Kind, SideFor(defense, forecast.Kind, forecast.Hand, forecast.Hand.LocalSide()));
        _predicted = _defense != Defense.None;
    }

    /// <summary>
    /// 当てずっぽうの回避（間合いの層）: 危ない所にいる間、来る拳を見る前に「来ると思って」回避を入れる。危険度 × <see cref="BotStyle.RangeGuess"/>
    /// の頻度 [回/s] で起きる（ポアソン過程: 1 歩で 1 − exp(−頻度 × dt) の確率）。守りの技と向きは読みの見込み（来そうな手・種類）から選ぶ。
    /// 予測の守りと同じく、拳が来なければ空振りの守りとして数える。乱数はボットの種の乱数（頻度 0 なら引かない: 以前と同じ試合）。
    /// </summary>
    private void UpdateGuess(in FighterSense sense, float dt)
    {
        var rate = Style.RangeGuess * _range.Danger;
        if (rate <= 0f || _predictionCooldown > 0f || _defense != Defense.None || Grappling || AnyPunchActive || _combo is not null)
        {
            return;
        }

        var guessP = 1f - MathF.Exp(-rate * dt);
        if (Draw("range-guess", guessP) >= guessP)
        {
            return;
        }

        var forecast = _read.Predict();
        var defense = _forcedDefense ?? Choose(forecast.Kind);
        StartDefense(defense, forecast.Kind, SideFor(defense, forecast.Kind, forecast.Hand, forecast.Hand.LocalSide()));
        _predicted = _defense != Defense.None;
        _predictionCooldown = PredictionCooldown;
        if (_predicted)
        {
            Stats.Guessed();
        }
    }

    /// <summary>予測で動き出す確からしさ（<see cref="BotStyle.Prediction"/> = 1 で 0.35、小さいほど確かな時だけ）。</summary>
    private float PredictionThreshold => 0.95f - (0.6f * Style.Prediction);

    /// <param name="learn">守りの結果を覚えるか。相手が倒れて守りを打ち切ったとき（<see cref="ResetActions"/>）は、守りの良し悪しについて何も分からないので覚えない。</param>
    private void EndDefenseStats(bool learn = true)
    {
        Stats.DefenseEnded(_defense, _defenseHit);
        // 守りの結果を覚える（B1）。報酬 = exp(−守りの間に受けたダメージ / LearnDamageScale): 何も受けなければ 1、重い 1 発ほど 0 へ
        // （連続、当たり外れの 0/1 にしない）。覚えるのは、拳が守りを始めた時の頭（胴打ちなら胴）の所まで実際に届いたか、打たれたときだけ:
        // フェイント・届かない拳・予測が外れて来なかった拳に「何も受けなかった」の 1 を与えると、よく選ぶ守りほど根拠なく良く見える（レビュー指摘）。
        // 拳の種類は、予測した種類ではなく実際に来た拳の種類で覚える。
        var arrived = _defenseDamage > 0f || _defenseClosest < PunchArrivedDistance * _reach;
        if (learn && arrived && Memory is { } memory)
        {
            memory.Update(_defenseSeenKind ?? _defenseKind, _defense, MathF.Exp(-_defenseDamage / Style.LearnDamageScale));
        }

        if (_predicted)
        {
            Stats.Predicted(_defenseHit, _predictedPunchCame);
            if (!_predictedPunchCame)
            {
                // 読みが早すぎて拳が来ないまま守りが終わったら、すぐ読み直せるようにする（待たされている間に本当の拳が来ていた。足運び編 F6）。
                _predictionCooldown = 0f;
            }
        }

        _predicted = false;
    }

    private static Hand Opposite(Hand hand) => hand == Hand.Left ? Hand.Right : Hand.Left;

    private static void Set(Hand hand, ref Vector3 left, ref Vector3 right, Vector3 target)
    {
        if (hand == Hand.Left)
        {
            left = target;
        }
        else
        {
            right = target;
        }
    }

    private float Range(float min, float max) => min + ((max - min) * _random.NextSingle());

    private readonly record struct ThreatTrack(float Time, bool Decided, float Gap = 0f);
}

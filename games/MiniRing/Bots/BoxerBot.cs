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
public sealed class BoxerBot : IFighterControl, Brains.ITechniqueControl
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
    public const int LogicVersion = 140; // 140（枝 claude/tv-bokuto）: 動作の腕が自分の体を避け、武器を持つ選手は型の構えで立つ。139（枝 claude/bojutsu-grip）: 長柄の突き 3 つと斬り上げの経路。138: 長柄（鉄棒・薙刀・槍など）の構えと技も左手前へ、刃のある長柄に斬る技（杖だけ右手前のまま）。履歴は docs/VERSIONS.md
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

    // ── 守り ──

    /// <summary>相手の拳それぞれについて、自分の頭か胴へ向かってくるかを見る。反応時間だけ続いたら守りを選ぶ。</summary>
    private void UpdateThreats(in FighterSense sense, float dt)
    {
        var reach = sense.ArmReach;
        var head = sense.SelfHead == default ? sense.Self.Origin + new Vector3(0f, 0.3f * reach, 0f) : sense.SelfHead;
        var body = sense.Self.Origin - new Vector3(0f, 0.3f * reach, 0f);
        var a = Style.Anticipation;
        var minSpeed = (MinThreatSpeed + ((CueThreatSpeed - MinThreatSpeed) * a)) * reach;
        var horizon = ThreatHorizon + ((CueHorizon - ThreatHorizon) * a);
        foreach (var hand in Hands)
        {
            // 拳の速度から相手の体の動き（歩き・踏み込み）を引いた「腕の動き」で見る。
            var seen = sense.Opponent(hand);
            var glove = seen with { Velocity = seen.Velocity - sense.OpponentVelocity };
            var track = _threats[(int)hand];
            var toBody = false;
            var seenComing = seen.Position != default
                && (Approaching(glove, head, body, reach, minSpeed, horizon, out toBody) || WindingUp(glove, head, body, sense.OpponentChest, reach, a, out toBody));
            if (seenComing && _defense != Defense.None && Memory is not null)
            {
                // 守りの間に実際に向かってきた拳の種類（予測した種類で覚えると、外れた予測の結果を別の組に付けてしまう。レビュー指摘）。
                _defenseSeenKind = Classify(sense.Self.InverseRotate(glove.Velocity), toBody);
            }

            if (!seenComing)
            {
                var gap = track.Gap + dt;
                _threats[(int)hand] = track.Time > 0f && gap <= ThreatGap ? track with { Gap = gap } : new ThreatTrack();
                continue;
            }

            track = track with { Time = track.Time + dt, Gap = 0f };
            // 守りの最中・組み付き中は決めずにおく（終わってからまだ来ていれば、そのとき決める）。
            // 届かない拳は避けない（避ける動きで間合いを崩して、かえって打たれる）。ただし決めずにおき、毎回見直す:
            // 振りかぶりの時点では届かなくても、相手が踏み込めば届く（レビュー指摘: 見送った拳を二度と見ていなかった）。
            if (!track.Decided && track.Time >= Style.ReactionTime && _defense == Defense.None && !Grappling && !OutOfReach(sense, head))
            {
                track = track with { Decided = true };
                if (Draw("defense-rate", Style.DefenseRate) < Style.DefenseRate)
                {
                    var kind = Classify(sense.Self.InverseRotate(glove.Velocity), toBody);
                    var gloveLocal = sense.Self.WorldToLocal(glove.Position);
                    var defense = _forcedDefense ?? Choose(kind);
                    StartDefense(defense, kind, SideFor(defense, kind, hand, gloveLocal.X >= 0f ? -1f : 1f));
                }
            }

            _threats[(int)hand] = track;
        }
    }

    /// <summary>
    /// 振りかぶり（読み）: 頭の届く範囲にある拳が、相手の体に対して速く動いた（どの向きでも）。
    /// 読む度合い <paramref name="anticipation"/> が低いほど速い動きでないと合図にしない（0 では実質見ない）。
    /// </summary>
    private static bool WindingUp(GloveSense glove, Vector3 head, Vector3 body, Vector3 ownerChest, float reach, float anticipation, out bool toBody)
    {
        toBody = glove.Position.Y < (head.Y + body.Y) * 0.5f;
        if (anticipation <= 0f)
        {
            return false;
        }

        var cueSpeed = (WindupCueSpeed + (3.575f * (1f - anticipation))) * reach;
        var r = head - glove.Position;
        var speed = glove.Velocity.Length();
        // 引き戻す拳（相手自身の胸へまっすぐ戻る）は合図にしない。振りかぶりは横・下へ開くので残る。頭から離れるかどうかでは
        // 見分けられない: フックの振りかぶりも頭から斜めに離れる（余弦 −0.6 前後。防御ドリル D1 の計測）。
        // レビュー指摘: 引き戻しを合図にすると追跡が切れず、同じ手の 2 発目に守りの判断が入らなかった。
        var home = ownerChest - glove.Position;
        var retracting = Vector3.Dot(glove.Velocity, home) > 0.7f * speed * home.Length();
        return r.Length() < (1f + (0.3f * anticipation)) * reach && speed > cueSpeed && !retracting;
    }

    /// <summary>
    /// 届かない拳か: 相手の肩（胸の少し上）から自分の頭までが、腕の長さ × <see cref="BotStyle.EvadeReach"/> より遠い。
    /// 0 なら見ない（来る拳は全部避ける）。回避編 E2: 拳の届かない間合いで避けると、避けない受け手の 2〜3 倍打たれた。
    /// </summary>
    private bool OutOfReach(in FighterSense sense, Vector3 head)
    {
        if (Style.EvadeReach <= 0f)
        {
            return false;
        }

        // 相手の両肩から自分のあごまで（ReachGap）。頭の位置は見え方を通した値を渡されても、あごは体の目印から取る。
        var reach = sense.OpponentArmReach > 0f ? sense.OpponentArmReach : sense.ArmReach;
        return ReachGap.FromOpponent(sense with { SelfHead = head }) > Style.EvadeReach * reach;
    }

    /// <summary>拳が速く近づいてきていて、まもなく頭か胴の近くを通るか。</summary>
    private static bool Approaching(GloveSense glove, Vector3 head, Vector3 body, float reach, float minSpeed, float horizon, out bool toBody)
    {
        toBody = false;
        var speed = glove.Velocity.Length();
        if (speed < minSpeed)
        {
            return false;
        }

        var heading = glove.Velocity / speed;
        var best = float.MaxValue;
        foreach (var (target, isBody) in new[] { (head, false), (body, true) })
        {
            var r = target - glove.Position;
            var distance = r.Length();
            var closing = Vector3.Dot(glove.Velocity, r) / MathF.Max(distance, 1e-4f);
            if (closing < minSpeed || distance / closing > horizon)
            {
                continue;
            }

            var miss = (r - (heading * Vector3.Dot(r, heading))).Length();
            var score = MathF.Min(miss, distance);
            if (score < 0.45f * reach && score < best)
            {
                best = score;
                toBody = isBody;
            }
        }

        if (best < float.MaxValue)
        {
            return true;
        }

        // 横から回り込む拳（フック）: まっすぐ外挿すると頭を外れるので上の判定では見えない。頭（胴）の届く範囲で、
        // その高さのまま水平に頭の方へ振られていれば「来る」と見る（防御ドリル D1: フックを 1 度も見つけられなかった）。
        foreach (var (target, isBody) in new[] { (head, false), (body, true) })
        {
            var r = target - glove.Position;
            var flatR = r with { Y = 0f };
            var flatV = glove.Velocity with { Y = 0f };
            var lateralSpeed = flatV.Length();
            if (r.Length() > reach || MathF.Abs(r.Y) > 0.45f * reach || lateralSpeed < minSpeed
                || Vector3.Dot(flatV, flatR) < 0.2f * lateralSpeed * flatR.Length())
            {
                continue;
            }

            toBody = isBody;
            return true;
        }

        return false;
    }

    /// <summary>技の拳の種類（打つ側が知っている種類。経路の形から: 胴打ち・横から（フック）・下から（アッパー）・まっすぐ）。</summary>
    internal static PunchKind KindOf(Technique technique)
    {
        // 技の種類は技の番号で決まるもので、スタイルが磨いた値（Style.Punches）で変わってはいけない（守りの選び方・合図・ドリルが使う）ので、
        // 既定の技表（PunchBook.Default）の値で決める。
        var spec = PunchBook.Default.Of(technique);
        return spec.ToBody ? PunchKind.Body : spec.Lateral >= 0.5f ? PunchKind.Hook : spec.Low >= 0.5f ? PunchKind.Uppercut : PunchKind.Straight;
    }

    /// <summary>拳の速度（自分のフレーム）から種類を見分ける: 上向きが強ければアッパー、横向きが強ければフック、ほかはストレート。</summary>
    internal static PunchKind Classify(Vector3 localVelocity, bool toBody)
    {
        if (toBody)
        {
            return PunchKind.Body;
        }

        var v = localVelocity;
        // 振りかぶり（下へ引く・横へ開く）でも見分けられるよう、向きの符号は見ない。
        return MathF.Abs(v.Y) > 0.8f * MathF.Max(MathF.Abs(v.X), MathF.Abs(v.Z)) ? PunchKind.Uppercut
            : MathF.Abs(v.X) > 0.8f * MathF.Abs(v.Z) ? PunchKind.Hook
            : PunchKind.Straight;
    }

    /// <summary>
    /// 守りを選ぶ: 重み = スタイルの好み × その拳への効き目（<see cref="DefenseMove.Against"/>、防御ドリルで測った値）。
    /// 効き目 0 の技（アッパーにダッキング＝自分から当たりに行く、など）は選ばない。
    /// </summary>
    private Defense Choose(PunchKind kind)
    {
        // 重みは 1 回だけ求める（学ぶボットは重みに抜いた値を使うので、2 回求めると合計と選ぶときで食い違う）。
        var techniques = DefenseBook.Techniques;
        Span<float> weights = stackalloc float[techniques.Count];
        var total = 0f;
        for (var i = 0; i < techniques.Count; i++)
        {
            weights[i] = ChoiceWeight(techniques[i], kind);
            total += weights[i];
        }

        if (total <= 0f)
        {
            return TraceDefense(techniques, weights, kind, float.NaN, Defense.None);
        }

        var draw = _random.NextSingle();
        var pick = draw * total;
        var last = Defense.None;
        for (var i = 0; i < techniques.Count; i++)
        {
            if (weights[i] <= 0f)
            {
                continue;
            }

            last = techniques[i];
            pick -= weights[i];
            if (pick <= 0f)
            {
                return TraceDefense(techniques, weights, kind, draw, techniques[i]);
            }
        }

        return TraceDefense(techniques, weights, kind, draw, last);
    }

    /// <summary>守りの選択を記録して、選んだ守りをそのまま返す（記録が無ければ何もしない）。</summary>
    private Defense TraceDefense(IReadOnlyList<Defense> techniques, ReadOnlySpan<float> weights, PunchKind kind, float draw, Defense chosen)
    {
        if (Trace is not null)
        {
            var candidates = new (string, float)[techniques.Count];
            for (var i = 0; i < candidates.Length; i++)
            {
                candidates[i] = (techniques[i].ToString(), weights[i]);
            }

            TraceWeighted("defense", kind.ToString(), candidates, draw, chosen);
        }

        return chosen;
    }

    /// <summary>
    /// 守りを選ぶ重み = スタイルの好み × 効き目。効き目は、学ぶボット（<see cref="Memory"/>）なら経験の分布から抜いた値（トンプソン抽出）、
    /// 学ばないボットなら防御ドリルで測った値。効き目 0 の組（ドリルで使わないと決めた守り）はどちらも選ばない。
    /// しゃがみ疲れが溜まっていたら、頭を沈める守りは選びにくい。
    /// </summary>
    private float ChoiceWeight(Defense defense, PunchKind kind)
    {
        var move = Style.Defenses.Of(defense);
        var against = move.Against(kind);
        if (against <= 0f)
        {
            return 0f;
        }

        var effect = Memory is { } memory ? memory.Sample(kind, defense, _random) : against;
        var w = Style.Weight(defense) * _build.DefenseScale(Style, defense) * effect;
        return _crouchTired && move.HeadY < -CrouchDepth ? w * TiredCrouchWeight : w;
    }

    /// <summary>
    /// 守りの効き目の記憶（<see cref="BotStyle.LearnDefense"/> のときだけ。観戦・調査用にも見せる）。ボットはラウンドごとに作り直されるが、
    /// 試合（<see cref="BoxingGame"/>）が前のラウンドのボットから引き継がせる（<see cref="CarryOver"/>）。
    /// </summary>
    public DefenseMemory? Memory { get; private set; }

    /// <summary>
    /// 前のラウンドの自分（同じコーナーの操作元）から、覚えたことを引き継ぐ。学ぶボット同士のときだけ。
    /// 試合を最初から再生すれば同じ順に引き継がれるので、記録の再生は一致する。
    /// </summary>
    public void CarryOver(IFighterControl previous)
    {
        if (Memory is not null && previous is BoxerBot { Memory: { } learned })
        {
            Memory = learned;
        }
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

    /// <summary>打ちに入る間合い（胸と胸、腕の長さ倍）: 腕が相手より短いほど相手の腕の内側へ深く入る（<see cref="BotStyle.BuildInside"/>）。</summary>
    /// <summary>先に決めた蹴りの始めの間合い（腕の長さの倍数）。</summary>
    private float StartRangeOf((KickTechnique Kick, bool Lead) plan)
        => KickSpec.Of(plan.Kick).StandoffFor(plan.Lead ? Style.Lead : (Style.Lead == Hand.Left ? Hand.Right : Hand.Left), Style.Lead);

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

    /// <summary>拳が守りを始めた時の頭（胴）の所まで「届いた」とみなす、拳の中心からの距離 [腕の長さ]（頭の半径 + 拳の半径 ≈ 19 cm、腕の長さ 0.53 m）。</summary>
    private const float PunchArrivedDistance = 0.35f;

    /// <summary>いまの守りの間に受けたダメージ（守りの報酬に使う）。</summary>
    private float _defenseDamage;

    /// <summary>守りを始めた時の頭（胴打ちなら胴）の位置（ワールド）。拳がここまで届いたら、守らなければ当たっていた。</summary>
    private Vector3 _defenseAnchor;

    /// <summary>守りの間に相手の拳が <see cref="_defenseAnchor"/> へ最も近づいた距離 [m]。</summary>
    private float _defenseClosest = float.PositiveInfinity;

    /// <summary>守りの間に実際に向かってきた拳の種類（予測した種類と違うことがある）。</summary>
    private PunchKind? _defenseSeenKind;

    /// <summary>このステップで見た自分の頭と胴（ワールド）。</summary>
    private Vector3 _seenHead;
    private Vector3 _seenBody;

    /// <summary>
    /// 守りの側（頭・足を動かす向き、体フレームの X の符号）。ふつうは拳から離れる向き（<paramref name="awaySide"/>）。
    /// 外側へ外す技（<see cref="DefenseMove.Outside"/>）は、ストレートには打ってくる腕の肩の側へ（相手の右手なら自分の左）。
    /// </summary>
    private float SideFor(Defense defense, PunchKind kind, Hand opponentHand, float awaySide)
        => defense != Defense.None && kind == PunchKind.Straight && Style.Defenses.Of(defense).Outside ? -opponentHand.LocalSide() : awaySide;

    /// <summary>
    /// 練習の合図: 相手が <paramref name="opponentHand"/> で <paramref name="kind"/> を打ち始めたと知らせ、すぐ守りを始める
    /// （決まった拳を打ってもらう練習で、来る拳とその時を知っている形。反応時間を除いて、回避の動きそのものを磨くため）。
    /// </summary>
    /// <returns>守りを始めたか（守りの最中・組み付き中は始めない）。</returns>
    internal bool Cue(Hand opponentHand, PunchKind kind)
    {
        if (_defense != Defense.None || Grappling)
        {
            return false;
        }

        var defense = _forcedDefense ?? Choose(kind);
        StartDefense(defense, kind, SideFor(defense, kind, opponentHand, opponentHand.LocalSide()));
        return true;
    }

    private void StartDefense(Defense defense, PunchKind kind, float side)
    {
        if (defense == Defense.None)
        {
            return;
        }

        _defense = defense;
        _predicted = false;
        _predictedPunchCame = false;
        _defenseKind = kind;
        _defenseSide = side;
        _defenseTime = 0f;
        _defenseProgress = 0f;
        _defenseHit = false;
        _defenseDamage = 0f;
        _defenseAnchor = kind == PunchKind.Body ? _seenBody : _seenHead;
        _defenseClosest = float.PositiveInfinity;
        _defenseSeenKind = null;
        _defenseMove = Style.Defenses.Of(defense);
        _defenseDuration = _defenseMove.Duration;
        // 前へ外す守り（守りの前後の足が下がらず、頭が拳の通り道から外れる）で、相手が拳の届く外にいれば、守りと一緒に前へ飛び込む（LungeCounter）。打ち返しが届く所まで入る。
        // 両手で覆うだけの守り（頭が動かない）では飛び込まない。予約していた飛び込み（打った後に出る足など）は、守りを始めたら取り消す。
        _lungeTime = 0f;
        var headLeaves = MathF.Abs(_defenseMove.HeadX) + MathF.Abs(_defenseMove.EndX) + MathF.Max(0f, -_defenseMove.HeadY) > LungeHeadClear;
        if (Style.LungeCounter > 0f && Style.LungeRange > 0f && _defenseMove.Move >= 0f && headLeaves && _lungeDistance > AttackRangeNow * 1.15f * _lungeReach
            && Draw("lunge-counter", Style.LungeCounter, defense.ToString()) < Style.LungeCounter)
        {
            Lunge(LungeShare(_lungeDistance, _lungeReach), 0f, evading: true);
        }
        // 打ち返すかは守りを始めたときに決める（回避しながら打つ技は、守り終えるのを待たない）。
        _counterLaunched = false;
        _plannedCounter = null;
        if (Draw("counter-rate", Style.CounterRate, defense.ToString()) < Style.CounterRate)
        {
            var plan = _defenseMove.CounterFor(kind);
            _plannedCounter = plan is { } p ? Style.ComboNamed(p.Combo) : CounterFor(defense);
            // ブロックは両手で覆う守りなので、打ち返すのは守り終えてから（途中で打つと片手の覆いが外れる）。
            _plannedCounterAt = defense == Defense.Block ? 1f : plan?.At ?? 1f;
        }

        _combo = null; // 守るときは連打を打ち切る（出ている拳はそのまま戻す）
        _comboLunged = false;
        _wantAttack = false; _plannedKick = null;
        foreach (var hand in Hands)
        {
            // 溜めの途中の拳（まだ構えにある）は取りやめる。ブロックは両手で覆うので、出ている拳も引く（レビュー指摘: 回避の最中に溜めの拳が出ていた）。
            var action = _hands[(int)hand];
            if (action.Time < 0f || defense is Defense.Block or Defense.Parry)
            {
                _hands[(int)hand] = action with { Time = MathF.Max(action.Time, action.Duration) };
            }
        }
    }

    private void UpdateDefense(float distance, float reach, float dt)
    {
        if (_defense == Defense.None)
        {
            return;
        }

        _defenseTime += dt;
        // 拳がまだ向かってきていれば、守りの最も深い形（U 字の底・守りの途中）で留まって守り続ける（上限あり）。
        // 早く解くと、守りの直後に打たれて「守れた」と数え、カウンターまで出してしまう。
        // 進み具合を時間で割るだけだと、延ばした間に U 字の頭が起き上がってしまっていた（レビュー指摘）。
        var stillComing = _threats[0].Time > 0f || _threats[1].Time > 0f;
        _predictedPunchCame |= stillComing;
        var deep = _defenseMove.HeadY < -CrouchDepth;
        var holding = stillComing && _defenseProgress >= 0.5f && _defenseTime < (deep ? MaxCrouchedDefense : MaxDefenseDuration)
            && !(_crouchTired && _defenseMove.HeadY < -CrouchDepth); // 疲れたら沈んだまま守り続けない
        if (!holding)
        {
            _defenseProgress += dt / MathF.Max(1e-3f, _defenseDuration);
        }

        // 回避しながら打つカウンター: 決めた進み具合まで打たれていなければ、守りの姿勢のまま打ち始める。
        if (_plannedCounter is { } during && !_counterLaunched && _plannedCounterAt < 1f && _defenseProgress >= _plannedCounterAt
            && !_defenseHit && !Grappling && distance < EngageRange * reach)
        {
            _counterLaunched = true;
            StartCombo(during, counter: true);
        }

        if (_defenseProgress < 1f && _defenseTime < MaxDefenseDuration + _defenseDuration)
        {
            return;
        }

        var defended = _defense;
        EndDefenseStats();
        _defense = Defense.None;
        if (_plannedCounter is { } after && !_counterLaunched && !_defenseHit && !Grappling && distance < EngageRange * reach)
        {
            StartCombo(after, counter: true);
        }
    }

    /// <summary>守り方に合った打ち返し。</summary>
    private Combo CounterFor(Defense defense) => CounterResponse.CounterFor(defense, _defenseSide, Style.Lead, defense == Defense.Duck ? _random.NextSingle() : 0f);

    /// <summary>
    /// 守りの間の拳: 顔を覆う位置（頭の中心から）へ <see cref="DefenseMove.HandsUp"/> だけ寄せる。
    /// 胴への拳には肘を締めて脇腹を覆い、フックには来る側の拳でこめかみを覆う。
    /// </summary>
    private void DefenseGloves(in FighterSense sense, float reach, Vector3 headLocal, float originY, ref Vector3 left, ref Vector3 right)
    {
        var m = _defenseMove;
        if (_defense == Defense.Parry)
        {
            var hand = _defenseSide > 0f ? Hand.Left : Hand.Right;
            if (!_hands[(int)hand].Active)
            {
                Set(hand, ref left, ref right, TechniqueExecution.ParryGlove(m, sense, _defenseSide, _defenseProgress));
            }
            return;
        }

        if (m.HandsUp <= 0f)
        {
            return;
        }

        // 拳の基準: 頭と一緒に下げるか、構えの高さに残す（残せば、沈んだ頭は自分のブロックの下に入る）。
        // 残すのは高さだけで、横と前後は頭（肩）と一緒に動かす。構えの位置ごと残すと、拳が「頭のあった所」＝相手の狙った所に
        // 残って、外したはずのストレートを毎回グローブで受けていた（回避の基本動作 B3: きれいに外した 0 %）。
        var stanceY = _stanceHeadY is { } y ? y - originY : headLocal.Y;
        foreach (var hand in Hands)
        {
            if (_hands[(int)hand].Active)
            {
                continue; // 回避しながら打っている手は覆いに使わない
            }

            var current = hand == Hand.Left ? left : right;
            Set(hand, ref left, ref right, TechniqueExecution.DefenseGlove(m, _defenseKind, _defenseSide, hand, headLocal, stanceY, reach, current));
        }
    }

    // ── 攻め ──

    private void UpdateKick(in FighterSense sense, float distance, float dt)
    {
        if (_kick is not { } kind)
        {
            return;
        }

        var fourLegged = sense.SelfBuild?.FourLegged == true;
        var before = _kickTime;
        if (!_kickSet || (before < 0f && before + dt >= 0f))
        {
            // 蹴りを選んだ歩と、体重を移し終えて脚を上げる歩で、狙いを決める（移している間に相手が動く）。
            _kickAimWorld = fourLegged ? FrontLegStrike.Aim(sense) : KickSpec.Of(kind).AimWorld(sense);
            var rear = Style.Lead == Hand.Left ? Hand.Right : Hand.Left;
            var side = fourLegged ? FrontLegStrike.Choose(sense, _kickAimWorld)
                : _kickLead ? Style.Lead : rear;
            if (side is not { } available)
            {
                _kick = null;
                _kickSet = false;
                return;
            }
            _kickSide = available;
            _kickAim = sense.Self.WorldToLocal(_kickAimWorld);
            _kickSet = true;
        }
        _kickTime += dt;
        if (_kickTime >= KickLength(fourLegged))
        {
            _kick = null;
            _kickTime = 0f;
            _kickSet = false;
            _cooldown = KickLength(fourLegged);
        }
    }

    /// <summary>肘打ちの進行: 出し始めに腕（左右は半々）と狙いを決め、当てるまで狙いを相手の動きへ合わせ直し、終わったら次の攻めまでの間を置く。</summary>
    private void UpdateElbow(in FighterSense sense, float dt)
    {
        if (_elbow is not { } kind)
        {
            return;
        }

        var spec = ElbowSpec.Of(kind);
        if (_elbowTime == 0f)
        {
            _elbowSide = _random.NextSingle() < 0.5f ? Hand.Left : Hand.Right;
        }

        if (_elbowTime < spec.Duration * ElbowSpec.ContactShare)
        {
            _elbowAimWorld = spec.AimWorld(sense); // 当たるまでは相手の動きを追う
        }

        _elbowTime += dt;
        if (_elbowTime >= spec.Duration)
        {
            _elbow = null;
            _elbowTime = 0f;
            _cooldown = spec.Duration;
        }
    }

    /// <summary>
    /// 肘を選ぶか決める。選ぶ確率 = <see cref="BotStyle.ElbowRate"/> × 肘の重みの、今の間合いに合う分の割合（<see cref="BotStyle.ElbowRangeFit"/>。
    /// 蹴りの選び方と同じ式で、見える距離だけを使う）。種類は合う重みで選ぶ。選ばなければ null。
    /// </summary>
    private ElbowTechnique? PickElbow(float distance, float reach)
    {
        var ordered = Style.ElbowWeights.OrderBy(p => p.Key).ToList();
        var baseTotal = ordered.Sum(p => p.Value);
        if (Style.ElbowRate <= 0f || baseTotal <= 0f)
        {
            return null;
        }

        float Weight(KeyValuePair<ElbowTechnique, float> pair)
        {
            var gap = ((distance / reach) - ElbowSpec.Of(pair.Key).Standoff) / 0.15f;
            return pair.Value * (Style.ElbowRangeFit <= 0f ? 1f : MathF.Exp(-Style.ElbowRangeFit * gap * gap));
        }

        var total = ordered.Sum(Weight);
        var elbowP = Style.ElbowRate * total / baseTotal;
        if (Draw("elbow-rate", elbowP) >= elbowP)
        {
            return null;
        }

        var draw = _random.NextSingle();
        var value = draw * total;
        foreach (var pair in ordered)
        {
            value -= Weight(pair);
            if (value < 0f)
            {
                return Trace is null ? pair.Key : TraceWeighted("elbow", "", ordered.Select(p => (p.Key.ToString(), Weight(p))), draw, pair.Key);
            }
        }

        return Trace is null ? ordered[^1].Key : TraceWeighted("elbow", "", ordered.Select(p => (p.Key.ToString(), Weight(p))), draw, ordered[^1].Key);
    }

    /// <summary>
    /// 蹴りを重みで選ぶ。<see cref="BotStyle.KickRangeFit"/> が正なら、今の間合い（腕の長さの倍数）がその蹴りの届く間合い（<see cref="KickSpec.Standoff"/>）に
    /// 近いほど重みを連続に大きくする（足は腕より短く、高い所・回る蹴りほど近づく）。0 なら重みだけ（乱数の消費も今までと同じ）。
    /// </summary>
    private (KickTechnique Kick, bool Lead) PickKick(float distance, float reach)
    {
        // 後ろの足の蹴り（KickWeights）と前の足の蹴り（LeadKickWeights、ラボの見本 2026-12-08）を 1 つの重みの表で選ぶ。届く間合いはその脚の値。
        var rear = Style.Lead == Hand.Left ? Hand.Right : Hand.Left;
        float Weight((KickTechnique Kick, bool Lead, float Value) entry)
        {
            if (Style.KickRangeFit <= 0f)
            {
                return entry.Value;
            }

            var gap = ((distance / reach) - KickSpec.Of(entry.Kick).StandoffFor(entry.Lead ? Style.Lead : rear, Style.Lead)) / 0.15f;
            return entry.Value * MathF.Exp(-Style.KickRangeFit * gap * gap);
        }

        // 前の足の蹴りが無ければ、並び・足し順・乱数の消費は今までと同じ（後ろの足の蹴りだけ）。
        var ordered = Style.KickWeights.OrderBy(p => p.Key).Select(p => (Kick: p.Key, Lead: false, p.Value))
            .Concat(Style.LeadKickWeights.OrderBy(p => p.Key).Select(p => (Kick: p.Key, Lead: true, p.Value))).ToList();
        var total = Style.KickRangeFit <= 0f ? Style.KickWeights.Values.Sum() + Style.LeadKickWeights.Values.Sum() : ordered.Sum(Weight); // 0 のときは従来と同じ足し順（乱数の判定を変えない）
        var draw = _random.NextSingle();
        var value = draw * total;
        foreach (var entry in ordered)
        {
            value -= Weight(entry);
            if (value < 0f)
            {
                if (Trace is not null)
                {
                    TraceWeighted("kick", "", ordered.Select(p => ((p.Lead ? "lead " : "") + p.Kick.ToString(), Weight(p))), draw, (entry.Lead ? "lead " : "") + entry.Kick.ToString());
                }

                return (entry.Kick, entry.Lead);
            }
        }
        throw new InvalidOperationException("Kick selection requires positive weights.");
    }

    /// <param name="distance">届く間合い [m]（<see cref="ReachGap.ToOpponent"/>）。</param>
    /// <param name="chest">胸と胸の水平な距離 [m]: 蹴り・肘の届く間合い（<see cref="KickSpec.Standoff"/>・<see cref="ElbowSpec.Standoff"/>）はドリルで胸と胸で測った値なので、それと比べる（docs/DEBT.md「ボットの読み」）。</param>
    /// <param name="reach">腕の長さ [m]。</param>
    /// <param name="dt">歩の時間 [s]。</param>
    private void UpdateAttack(float distance, float chest, float reach, float dt)
    {
        // 間合いの層: 危ない所に何もせず居続けるのが一番危ない。下がるのでなく打って解消する（消極的にならない）:
        // 危険度 × (1 + さらされ) に比例して、次の拳までの間を早く縮める（RangePress）。
        // 弱った相手を詰める層: 相手が開いているほど次の拳までの間を早く縮める（FinishTempo）。
        // 戦略の層: 得と脅威の釣り合い・急ぐ度合いで次の拳までの間を縮める・空ける（PlanTempo。層が無ければ 1 を掛けるだけ）。
        _cooldown -= dt * (1f - ((1f - Style.RestTempo) * RestNeed)) * (1f + (Style.RangePress * _range.Danger * (1f + (_range.Exposure / RangeSense.ExposureScale)))) * _build.Tempo(Style) * (1f + (Style.FinishTempo * _hurt.Opening)) * PlanTempo;
        _exitTimer = MathF.Max(0f, _exitTimer - dt);
        if (_kick is not null || _elbow is not null || _defense != Defense.None || _clinchTime >= 0f || _throwTime >= 0f || _combo is not null)
        {
            return;
        }

        if (_wantAttack)
        {
            _approachTime += dt;
            var planned = _plannedKick;
            if (planned is { } plan && distance <= StartRangeOf(plan) * 1.05f * reach)
            {
                _wantAttack = false;
                _plannedKick = null;
                _kick = plan.Kick;
                _kickLead = plan.Lead;
                _kickTime = -Style.KickShift;
            }
            else if (planned is null && distance <= AttackRangeNow * reach * 1.15f)
            {
                _wantAttack = false; _plannedKick = null;
                if (distance < 0.909f * reach && Draw("throw-rate", Style.ThrowRate) < Style.ThrowRate)
                {
                    StartThrow();
                }
                else if (PickElbow(chest, reach) is { } elbowKind)
                {
                    _elbow = elbowKind;
                }
                else
                {
                    if (Style.KickPlan || Style.KickRate <= 0f || Draw("kick-rate", Style.KickRate) >= Style.KickRate || Style.KickWeights.Values.Sum() + Style.LeadKickWeights.Values.Sum() <= 0f)
                    {
                        StartCombo(PickCombo(), counter: false);
                    }
                    else
                    {
                        (var kick, _kickLead) = PickKick(chest, reach);
                        _kick = kick;
                        _kickTime = -Style.KickShift;
                    }
                }
            }
            else if (LungeSpan > 0f && distance <= (AttackRangeNow * 1.15f + LungeSpan) * reach)
            {
                // 飛び込み: 拳の届く間合いの少し外から、脚のバネを前へ放って詰めながら打ち始める（LungeRange。どれだけ詰まるかは体が決める）。
                _wantAttack = false; _plannedKick = null;
                Lunge(LungeShare(distance, reach), 0f);
                StartCombo(PickCombo(), counter: false);
                _comboLunged = true;
            }
            else if (_approachTime > ApproachTimeout || distance > (EngageRange + _entryExtra) * reach * 1.3f)
            {
                _wantAttack = false; _plannedKick = null;
                _cooldown = 0.5035f;
                ApproachGiveUps++;
            }

            return;
        }

        var holding = _hold;
        _hold = false;
        if (holding || !Style.Attacks || _cooldown > 0f || distance > (EngageRange + _entryExtra) * reach || AnyPunchActive)
        {
            return;
        }

        if (_recentDamage > ClinchDamage && distance < 1.054f * reach)
        {
            _recentDamage = 0f;
            if (Draw("clinch-rate", Style.ClinchRate) < Style.ClinchRate)
            {
                _clinchTime = 0f;
                Stats.Clinched();
                return;
            }
        }

        _wantAttack = true;
        _approachTime = 0f;
        _plannedKick = Style.KickPlan && Style.KickRate > 0f && Style.KickWeights.Values.Sum() + Style.LeadKickWeights.Values.Sum() > 0f && Draw("kick-rate", Style.KickRate) < Style.KickRate
            ? PickKick(distance, reach) : null;
    }

    /// <summary>
    /// ストップジャブ: 攻めていないときに相手が普段の間合いの内側へ踏み込んできたら、前の手のジャブで止める。
    /// 相手の踏み込みは胸と胸の距離の縮む速さで見る（1 回の踏み込みに 1 回まで）。
    /// </summary>
    private void UpdateStopJab(in FighterSense sense, Vector3 dir, float distance, float reach, float dt)
    {
        // 相手の胴がこちらへ向かう速さ（自分の動きと物理の揺れを含めないよう、相手の速度から。0.08 秒でならす）。
        var closing = -Vector3.Dot(sense.OpponentVelocity with { Y = 0f }, dir);
        _opponentClosing += (closing - _opponentClosing) * (1f - MathF.Exp(-dt / 0.08392f));
        _stopJabCooldown = MathF.Max(0f, _stopJabCooldown - dt);
        if (!Style.Attacks || Style.StopJab <= 0f || _stopJabCooldown > 0f || _defense != Defense.None || Grappling
            || _combo is not null || _wantAttack || _hands[(int)Style.Lead].Active)
        {
            return;
        }

        if (_opponentClosing > 0.8937f * reach && distance < Style.NeutralRange * _build.StandOff(Style) * reach && distance > 0.763f * reach)
        {
            _stopJabCooldown = 1.007f;
            if (Draw("stop-jab", Style.StopJab) < Style.StopJab)
            {
                StartCombo(StopJabCombo, counter: false);
            }
        }
    }

    private static readonly Combo StopJabCombo = new("stop-jab", [Technique.Jab]);

    /// <summary>使える技の名前 = 連打の表の名前（脳の <c>techniques</c>、docs/plans/LUAU_BRAIN_PLAN.md）。</summary>
    public IReadOnlyList<string> TechniqueNames => _techniqueNames ??= [.. _comboTable.Concat(_finishTable).Select(c => c.Combo.Name).Distinct()];

    private IReadOnlyList<string>? _techniqueNames;
    private Combo? _requested;
    private bool _hold;

    /// <summary>脳の strike(name): 次に打つ連打をこれにする（間合いへの詰め・打つ拍子・守りはこのボットのまま）。</summary>
    public bool Request(string technique)
    {
        var chosen = _comboTable.Concat(_finishTable).Select(c => c.Combo).FirstOrDefault(c => c.Name == technique);
        _requested = chosen ?? _requested;
        return chosen is not null;
    }

    /// <summary>脳の hold(): このフレームは新しく攻めに出ない（打っている連打と守りは続く）。</summary>
    public void HoldThisFrame() => _hold = true;

    /// <summary>脳の busy: 拳・蹴り・肘・連打・投げ・組みの途中。</summary>
    public bool Busy => AnyPunchActive || _combo is not null || _kick is not null || _elbow is not null || _throwTime >= 0f || _clinchTime >= 0f;

    /// <summary>連打の間合いは表に無い（拳の間合いは体の腕の長さから）: 空。</summary>
    public IReadOnlyDictionary<string, float> TechniqueRanges { get; } = new Dictionary<string, float>();

    private Combo PickCombo()
    {
        if (_requested is { } requested)
        {
            // 脳が選んだ連打（乱数を引かない）。
            _requested = null;
            return requested;
        }

        // フィニッシュの表: 開きに比例した割合でこの表から選ぶ（表が空なら乱数を引かない: 教育の無いキャラの判断は従来のまま）。
        var table = _finishTable.Length > 0 && Draw("finish-table", FinishShare) < FinishShare ? _finishTable : _comboTable;
        if (table.Length == 0)
        {
            return Combo.Named("1");
        }

        var draw = _random.NextSingle();
        var pick = draw * table[^1].Cumulative;
        foreach (var (combo, cumulative) in table)
        {
            if (pick < cumulative)
            {
                return TraceCombo(table, draw, combo);
            }
        }

        return TraceCombo(table, draw, table[^1].Combo);
    }

    /// <summary>連打の選択を記録して、選んだ連打をそのまま返す（累積の表を重みに戻す。記録が無ければ何もしない）。</summary>
    private Combo TraceCombo((Combo Combo, float Cumulative)[] table, float draw, Combo chosen)
    {
        if (Trace is not null)
        {
            var candidates = new (string, float)[table.Length];
            var before = 0f;
            for (var i = 0; i < table.Length; i++)
            {
                candidates[i] = (table[i].Combo.Name, table[i].Cumulative - before);
                before = table[i].Cumulative;
            }

            TraceWeighted("combo", ReferenceEquals(table, _finishTable) ? "finish-table" : "table", candidates, draw, chosen.Name);
        }

        return chosen;
    }

    private void StartCombo(Combo combo, bool counter)
    {
        _pivotTimer = 0f;
        _combo = combo;
        _comboIndex = 0;
        _comboClock = 0f;
        _comboIsCounter = counter;
        _comboLunged = false;
        if (_claws is null)
        {
            Stats.ComboStarted(combo.Name);
        }
    }

    /// <summary>連打を進め（次のパンチの開始時刻が来て手が空いていれば打つ）、出ている拳の時計を進める。</summary>
    private void UpdatePunches(AttackObservation observation, Vector3 selfHead, float dt)
    {
        foreach (var hand in Hands)
        {
            var action = _hands[(int)hand];
            if (action.Time < action.Duration + LandWindow)
            {
                _hands[(int)hand] = action with { Time = action.Time + dt };
            }
        }

        if (_combo is not { } combo || Grappling)
        {
            return;
        }

        _comboClock -= dt;
        if (_comboClock > 0f)
        {
            return;
        }

        var technique = combo.Steps[_comboIndex];
        var spec = Style.Punches.Of(technique);
        var puncher = spec.Lead ? Style.Lead : Opposite(Style.Lead);
        if (_hands[(int)puncher].Active)
        {
            return; // 同じ手が続くときは戻るのを待つ
        }

        (technique, spec, var aimOffset) = AimAtGap(technique, spec);
        // 戦略の狙いどころ: 頭・胴を問わず重みで選び、拳の高さが合わなければ同じ手・同じ形の拳で打ち分ける。
        var goal = _build.WithBody(Style, Style.Aim) is { } aimWeights && technique != Technique.Feint
            ? Targeting.PickAny(aimWeights, observation.Sense.OpponentTargets, _random.NextSingle())
            : AimGoal.Center;
        if (_forcedAim is { } drillAim && technique != Technique.Feint)
        {
            goal = drillAim;
        }
        if ((Targeting.IsBodyGoal(goal) && !spec.ToBody) || (Targeting.IsHeadGoal(goal) && spec.ToBody))
        {
            var retargeted = Targeting.Retarget(technique, Targeting.IsBodyGoal(goal));
            if (Style.Punches.Of(retargeted).ToBody == Targeting.IsBodyGoal(goal))
            {
                technique = retargeted;
                spec = Style.Punches.Of(retargeted);
            }
            else
            {
                goal = AimGoal.Center; // 打ち分けられない拳（アッパー等）は真ん中へ
            }
        }

        if (goal != AimGoal.Center)
        {
            aimOffset = Vector3.Zero; // 狙いどころを打つときは、構えの隙へのずらしは使わない
            Stats.Aimed(goal);
        }

        var duration = spec.Duration / Style.PunchSpeed;
        // 連打の最初の拳だけ、体の溜め（Time が負の間）から始める。2 発目以降は前の拳の流れで出る。
        // 溜めの威力は物理に任せる（溜めの間に回した胴と踏み込みの勢いが拳に乗る）。打ち抜きを深くすると、外したはずの頭まで届いた。
        // カウンターとストップジャブは溜めない（回避の流れ・相手の踏み込みに合わせて、すぐ出す）。
        var load = _comboIndex == 0 && !_comboIsCounter && combo != StopJabCombo ? Style.Telegraph : 0f;
        _shapes[(int)puncher] = KarateHandChoice.Pick(Style.HandShapeWeights, goal, Style.HandShapeWeights.Count > 0 ? _random.NextSingle() : 0f);
        // 拳が届くまでの時間は振り出しの全部（OutboundShare）で数える。目標が打ち抜く先へ着く時間（ArrivalShare）で数える案は、種 4〜7 では
        // エネルギーが 2 割増えたが、使っていない種 8〜15 で比べ直すと増えず、ダウンと打たれずに倒れる数が増えたので採らなかった（2026-11-20、docs/BOT_PDCA.md）。
        var lead = (AttackPerception.DelaySeconds + load + duration * PunchSpec.OutboundShare) * Style.AimLead;
        var aim = observation.Aim(spec, goal, selfHead, _reach, lead);
        _hands[(int)puncher] = new PunchAction(technique, spec, -load, duration, _comboIsCounter, aimOffset, AimWorld: aim, Load: load, Goal: goal);
        Stats.Thrown(technique, _comboIsCounter);
        LastComboStep = _comboIndex;
        _comboIndex++;
        _comboClock = load + (duration * combo.Gap * (1f - (Style.FinishGap * _hurt.Opening))); // 開きに応じて詰める（FinishGap）。 次の拳は、この拳が出てから数える（溜めを含めないと 1-2 がほぼ同時に出た。レビュー指摘）
        if (_comboIndex >= combo.Steps.Count)
        {
            _combo = null;
            _cooldown = ((2.182f + ((0.5035f - 2.182f) * PacedAggression)) * Range(0.7f, 1.3f)) + duration + load;
            if (_random.NextSingle() < Style.ExitAfterCombo * _build.Leave(Style) * (1f - FinishShare))
            {
                _exitTimer = load + duration + 0.8392f;
            }

            // 飛び込んで打った後は、最後の拳を打ち終えてから脚のバネを後ろへ放って出る（LungeExit）。
            if (_comboLunged && Style.LungeExit > 0f && Draw("lunge-exit", Style.LungeExit) < Style.LungeExit)
            {
                Lunge(-1f, load + duration);
                _exitTimer = MathF.Max(_exitTimer, load + duration + 0.8392f);
            }

            _comboLunged = false;

            if (_random.NextSingle() < Style.PivotAfterCombo * (1f - FinishShare))
            {
                // 前の手の側へ回り込む（相手の後ろの手から離れ、相手の正面から外れる）。
                _pivotTimer = load + duration + 0.7553f;
                _pivotSide = Style.Lead.LocalSide();
                Stats.Pivoted();
            }
        }
    }

    private bool AnyPunchActive => _hands[0].Active || _hands[1].Active;

    /// <summary>相手の体の狙いどころ（最後に読んだ知覚）。</summary>
    private readonly AttackPerception _attackPerception = new();

    private bool Grappling => _clinchTime >= 0f || _throwTime >= 0f;

    /// <summary>相手の構え: 両拳が顔の近くにあるか（ハイガード）と、顔の左右どちらが空いているか（自分のフレームの X の符号）。</summary>
    private void ReadOpponentGuard(in FighterSense sense)
    {
        var reach = sense.ArmReach;
        var head = sense.OpponentHead;
        var left = sense.OpponentLeft.Position;
        var right = sense.OpponentRight.Position;
        if (left == default || right == default)
        {
            _opponentHighGuard = false; // 拳が見えないホスト（古い FighterSense）では読まない
            _gapSide = 0f;
            return;
        }

        _opponentHighGuard = Vector3.Distance(left, head) < 0.55f * reach && Vector3.Distance(right, head) < 0.55f * reach;
        var gap = sense.Self.WorldToLocal(head).X - sense.Self.WorldToLocal((left + right) * 0.5f).X;
        _gapSide = MathF.Abs(gap) < 0.05f * reach ? 0f : MathF.Sign(gap);
    }

    /// <summary>
    /// 構えを読んで狙いを変える（<see cref="BotStyle.ReadGuard"/> の確率で）: ハイガードにはストレートを胴へ、
    /// 頭を打つときは拳の無い側へ腕の長さの 0.25 倍ずらす。
    /// </summary>
    private (Technique Technique, PunchSpec Spec, Vector3 AimOffset) AimAtGap(Technique technique, PunchSpec spec)
    {
        if (Style.ReadGuard <= 0f || technique == Technique.Feint || _random.NextSingle() >= Style.ReadGuard)
        {
            return (technique, spec, Vector3.Zero);
        }

        if (_opponentHighGuard && technique is Technique.Jab or Technique.Cross)
        {
            var body = technique == Technique.Jab ? Technique.BodyJab : Technique.BodyCross;
            return (body, Style.Punches.Of(body), Vector3.Zero);
        }

        return spec.ToBody ? (technique, spec, Vector3.Zero) : (technique, spec, new Vector3(_gapSide * 0.25f * _reach, 0f, 0f));
    }

    // ── 組み付き ──

    private void StartThrow()
    {
        _throwTime = 0f;
        _throwHand = _random.NextSingle() < 0.5f ? Hand.Left : Hand.Right;
        Stats.TriedThrow();
    }

    private void GrappleTargets(in FighterSense sense, float reach, float dt, ref Vector3 left, ref Vector3 right,
        ref (bool Left, bool Right) grip, ref Vector3 move, Vector3 dir)
    {
        var chest = sense.Self.WorldToLocal(sense.OpponentChest);
        if (_clinchTime >= 0f)
        {
            // クリンチ: 両手で相手の胴を抱えて動きを止め、ゆっくり離す（投げにならない速さで）。
            var holding = _clinchTime > 0.2014f && _clinchTime < ClinchDuration;
            left = chest + (new Vector3(0.12f, 0.05f, 0f) * reach);
            right = chest + (new Vector3(-0.12f, 0.05f, 0f) * reach);
            grip = (holding, holding);
            move = dir * 0.4f;
            _clinchTime += dt;
            if (_clinchTime > ClinchDuration + 0.1678f)
            {
                _clinchTime = -1f;
                _exitTimer = 1.007f;
            }

            return;
        }

        // 投げ: 片手で胴を掴み、体の反対側へ引き倒して、速く動いているうちに離す。
        var pull = new Vector3(-_throwHand.LocalSide() * 0.6f, 0.4f, -0.6f) * reach;
        var target = _throwTime < 1.511f ? chest : chest + pull;
        Set(_throwHand, ref left, ref right, target);
        var held = _throwTime > 0.4196f && _throwTime < ThrowDuration;
        grip = _throwHand == Hand.Left ? (held, false) : (false, held);
        if (_throwTime > 1.511f)
        {
            move = -dir;
        }

        _throwTime += dt;
        if (_throwTime > ThrowDuration + 0.08392f)
        {
            _throwTime = -1f;
            _cooldown = 1.343f;
        }
    }

    // ── 足と頭 ──

    private Vector3 Footwork(BodyFrame self, Vector3 dir, float distance, float reach, RingLayout ring, Venues.Terrain? terrain, float dt, Venues.HazardField? hazards = null)
    {
        _circleTimer -= dt;
        if (_circleTimer <= 0f)
        {
            _circleTimer = Range(1.343f, 4.196f);
            // 基本は前の手の側へ回る（相手の強い後ろの手から離れる）。
            _circleDirection = (_random.NextSingle() < 0.7f ? 1f : -1f) * Style.Lead.LocalSide();
        }

        // 相手の届く間合いのすぐ外に立つ（覚えた相手の打ち始めの間合い＋余裕へ、普段の間合いを寄せる）。
        var neutral = Style.EdgeRange > 0f && _read.AttackDistance is { } edge
            ? Style.NeutralRange + ((MathF.Max(Style.AttackRange, edge + EdgeMargin) - Style.NeutralRange) * Style.EdgeRange)
            : Style.NeutralRange;
        // 体格を読む層: 立ち位置は、自分の腕だけでなく相手の腕の長さでも測る（BuildStandOff）。長い腕は相手の届かない所の端へ、短い腕は相手だけが届く帯の外へ。
        var standOff = _build.StandOff(Style);
        neutral = MathF.Max(neutral * standOff, AttackRangeNow);
        // 間合いの層: 普段は相手の拳の届かない所（危険度 0）に立つ。届く長さは相手の肩から自分の頭までで測るので、胸と胸では
        // 頭が前へ出る分（RangeHeadLead）を足す。打つときだけ入る（下の desired）。
        var keepOut = (Style.RangeThreat + RangeSense.Width + RangeHeadLead) * standOff;
        _keepOutShift = MathF.Max(0f, keepOut - neutral) * Style.RangeKeepOut;
        neutral += _keepOutShift;
        // 戦略の層: 普段の立ち位置を、得と脅威の見込みで決めた距離（d* / 腕の長さ）へ重みの割合で寄せる（打ちに入る間合い AttackRangeNow は変えない）。
        // ほかの層（詰める・休む・危ない所から出る）はこの上に重なる。
        if (_plan is { } plan)
        {
            // 戦略の表は胸と胸の距離で測った値（GamePlan、MaaiLab）。今の体どうしの「届く間合い ÷ 胸と胸」で届く間合いへ直す。
            neutral += ((plan.Distance * _reachPerChest / reach) - neutral) * Style.GamePlan!.Weight;
        }

        // 弱った相手を詰める層: 相手が開いているほど、普段の立ち位置を打つ間合いへ寄せる（離れて待たず、詰めて打ち続ける。FinishPress）。
        var press = Press;
        neutral += (AttackRangeNow - neutral) * press;
        var desired = _wantAttack && _plannedKick is { } plannedKick ? StartRangeOf(plannedKick) : _wantAttack || _combo is not null ? AttackRangeNow
            : _exitTimer > 0f ? neutral + (0.3f * (1f - press))
            : neutral;
        // 疲れたときは相手の拳・武器の届く範囲の外へ。遠くへ逃げ続けず、届かない所で止まって息を整える。
        // 武器の届く距離を読んで待つ（ReachWait）: 相手の武器の先が速い間は、相手の腕 + 武器の外（keepOut + 武器の長さ）へ寄せる。遅い（隙）ほど寄せない。
        desired += (MathF.Max(desired, keepOut + (_range.WeaponLength / reach)) - desired) * _waitShare;
        var restRange = MathF.Max(desired, keepOut + (_range.WeaponLength / reach));
        desired += (restRange - desired) * RestNeed;
        _lastDesired = desired;
        var approach = Math.Clamp((distance - (desired * reach)) / reach * 3f, -1f, 1f);
        // 間合いの層: 自分から打っていない間は、危ない所から外へ出る（危ない所に居続けるのが一番危ない）。居続けた時間が長いほど強く。
        if (!_wantAttack && _combo is null)
        {
            approach -= Style.RangeExit * _range.Danger * (1f + (_range.Exposure / RangeSense.ExposureScale)) * (1f - press);
        }

        foreach (var action in _hands)
        {
            if (action.Active)
            {
                approach += action.Spec.StepIn * Envelope(action);
            }
        }

        var lateral = Vector3.Cross(Vector3.UnitY, dir); // 自分の左（ローカル +X）
        var side = 0f;
        if (_defense != Defense.None)
        {
            // 守りの足: 下がる技は少なくともその分下がり、横へ出る技は来る拳から離れる側へ出る。
            var m = _defenseMove;
            approach = m.Move < 0f ? MathF.Min(approach, m.Move) : m.Move > 0f ? MathF.Max(approach, m.Move) : approach;
            side = _defenseSide * m.Step;
        }

        // ピボットは最後のパンチを打ち終えてから（打っている間に回ると、その踏み込みを打ち消す。レビュー指摘）。
        _pivotTimer = MathF.Max(0f, _pivotTimer - dt);
        if (_pivotTimer > 0f && _defense == Defense.None && !AnyPunchActive)
        {
            side += _pivotSide;
            approach = MathF.Min(approach, -0.2f * (1f - press));
        }

        // ロープを背負わない: 背中側のロープが近いほど、下がる動きを空いている横への動きに替える（回避の後退でも、間合いを
        // 取り直す後退でも）。下がり続けてロープに詰まると回避が効かず打たれ続けた（回避編 E1: ロープ際にいた時間が
        // 守らない受け手の 0% に対し、バックステップで回避する受け手は 63%、被ダメージは 3.6 倍）。
        // 逃げる側は、ロープを感じた時に決めて、離れるまで変えない（毎回「広い側」を選び直すと、ロープの真ん中で左右が
        // 入れ替わり続けて離れられない）。守りの最中は、来る拳から離れる側へ逃げる（拳の方へ寄らない）。レビュー指摘。
        // ロープの無い足場の会場（terrain がある）では、背中側の「縁」は足場の端の危なさ（地形の読み、docs/plans/STAGES_PLAN.md §1.2）。
        var (behind, roomySide) = terrain is null ? RopeBehind(self.Origin, dir, lateral, reach, ring) : TerrainRead.Behind(terrain, self.Origin, dir, lateral, reach, hazards);
        if (behind <= 0f)
        {
            _ropeEscapeSide = 0f;
        }
        else if (_ropeEscapeSide == 0f)
        {
            _ropeEscapeSide = roomySide;
        }

        if (approach < 0f && Style.RopeEscape > 0f && behind > 0f)
        {
            var escapeSide = _defense != Defense.None ? _defenseSide : _ropeEscapeSide;
            var converted = -approach * behind * Style.RopeEscape;
            approach += converted;
            side += escapeSide * converted;
        }

        // 弱った相手を詰める間は、回り込む足を詰める足に替える（横へ流れる分だけ前へ出る力が薄まった: 調べもの FinishProbe で、詰めたい間の 4〜5 割が横・弱い足）。
        var circling = _combo is null && !_wantAttack && _pivotTimer <= 0f ? Style.Circling * _circleDirection * (1f - press) : 0f;
        var move = (dir * Math.Clamp(approach, -1f, 1f)) + (lateral * Math.Clamp(circling + side, -1f, 1f));
        // ステップ: 詰めたい・離れたい量が足運びの指令を振り切っているほど、その向きへ脚のバネを放つ（どれだけ進むかは体が決める）。
        var push = Math.Clamp((MathF.Abs(approach) - StepFrom) / (1f - StepFrom), 0f, 1f) * Style.StepUse;
        _step = dir * (MathF.Sign(approach) * push);
        _lungeWait -= dt;
        if (_lungeWait <= 0f && _lungeTime > 0f)
        {
            if (_kick is not null || _clinchTime >= 0f || _throwTime >= 0f)
            {
                _lungeTime = 0f; // 蹴り・組み・投げの間は脚のバネを放たない（指令が出ないので、飛び込みは取りやめ）
            }
            else
            {
                // 飛び込み（Lunge）: 決めた向きへ、脚のバネを放つ指令を全部で出す（コントローラのステップと同じ長さ）。数えるのは指令を出し始めた歩。
                if (_lungeTime >= TechniqueExecution.LungePulseSeconds)
                {
                    Stats.Lunged(_lungeSign > 0f, _lungeEvading);
                    // 乱数を引かない出来事（引いた値は NaN）。候補は向きの 2 つ、重みは出た向きだけ 1。
                    Trace?.Choice(new BotTraceChoice("lunge", _traceTime, _lungeEvading ? "with-evasion" : "", float.NaN, float.NaN, ["in", "out"], _lungeSign > 0f ? [1f, 0f] : [0f, 1f], _lungeSign > 0f ? "in" : "out"));
                }

                _step = dir * _lungeSign;
                _lungeTime -= dt;
            }
        }

        // リングは縁から中央へ戻る向きを足す。足場の会場は、危なさの勾配で歩く向きとステップを曲げる（場合分けしない連続のコスト）。
        return terrain is null ? move + StayInside(self.Origin, reach, ring) : move; // 足場の会場では、技の踏み込みも足した最後の指令に地形の読みを掛ける（Read）
    }

    /// <summary>飛び込みで放つ脚のバネの割合: 拳の届く間合いから外へ出ている分を、<see cref="BotStyle.LungeRange"/> の幅で割る（幅いっぱいで全部。少し外なら少しだけ放ち、詰めすぎない）。</summary>
    private float LungeShare(float distance, float reach)
        => TechniqueExecution.LungeShare(distance, AttackRangeNow * 1.15f * reach, LungeSpan * reach);

    /// <summary>飛び込みを予約する: <paramref name="wait"/> 秒後から <see cref="TechniqueExecution.LungePulseSeconds"/> の間、相手の向き × <paramref name="sign"/>（正 = 前、負 = 後ろ。大きさは放つ脚のバネの割合）へ脚のバネを放つ。</summary>
    private void Lunge(float sign, float wait, bool evading = false)
    {
        if (sign == 0f)
        {
            return; // 放つバネが無い（拳の届く所の真上）
        }

        _lungeEvading = evading;
        _lungeSign = sign;
        _lungeWait = wait;
        _lungeTime = TechniqueExecution.LungePulseSeconds;
    }

    /// <summary>守りの頭の経路が拳の通り道から外れたと見る大きさ（腕の長さ、横のずれ・終わりの横のずれ・沈みの和）。ブロック・パリーは 0（頭が動かない）。</summary>
    private const float LungeHeadClear = 0.01f;

    /// <summary>飛び込みの向き（+1 前、−1 後ろ）・始まるまでの残り [s]・放つ指令の残り [s]。</summary>
    private float _lungeSign;
    private float _lungeWait;
    private float _lungeTime;
    private bool _lungeEvading;

    /// <summary>今の連打を飛び込みで始めた（打ち終えたら出る: <see cref="BotStyle.LungeExit"/>）。</summary>
    private bool _comboLunged;

    /// <summary>この歩の届く間合い [m] と腕の長さ [m]（守りを始めるときの飛び込みの判断に使う）。</summary>
    private float _lungeDistance;
    private float _lungeReach;

    /// <summary>ステップを使い始める、足運びの前後の指令の大きさ（行きたい間合いから腕の長さの 1/3 × これ以上ずれている）。</summary>
    internal const float StepFrom = 0.8f;

    /// <summary>この歩のステップの指令（<see cref="FighterCommand.Step"/>）。</summary>
    private Vector3 _step;

    /// <summary>足場の会場の足運びの曲げ（体の流れの見積もりを持つ）。</summary>
    private readonly TerrainFooting _footing = new();

    /// <summary>
    /// 背中側のロープの近さ（0 = 遠い … 1 = すぐ後ろ。腕の長さの 2 倍より近づくと効き始める）と、横のどちらが空いているか
    /// （<paramref name="lateral"/> の向きを +1）。
    /// </summary>
    internal static (float Behind, float EscapeSide) RopeBehind(Vector3 position, Vector3 dir, Vector3 lateral, float reach, RingLayout? ring = null)
    {
        ring ??= RingLayout.DrillBoxing;
        var half = ring.PlayHalf;
        var p = position - ring.Center;
        static float Room(Vector3 p, Vector3 toward, float half)
        {
            var room = float.MaxValue;
            if (MathF.Abs(toward.X) > 1e-4f)
            {
                room = MathF.Min(room, ((MathF.Sign(toward.X) * half) - p.X) / toward.X);
            }

            if (MathF.Abs(toward.Z) > 1e-4f)
            {
                room = MathF.Min(room, ((MathF.Sign(toward.Z) * half) - p.Z) / toward.Z);
            }

            return MathF.Max(0f, room);
        }

        var behind = Math.Clamp(1f - (Room(p, -dir, half) / (2f * reach)), 0f, 1f);
        var escape = Room(p, lateral, half) >= Room(p, -lateral, half) ? 1f : -1f;
        return (behind, escape);
    }

    /// <summary>ロープ際に近づいたら中央へ戻る向きを足す（追い詰められると打たれ続け、落ちれば負け）。</summary>
    internal static Vector3 StayInside(Vector3 position, float reach, RingLayout ring)
    {
        var half = ring.PlayHalf;
        var margin = MathF.Max(0.338f, 0.8f * reach);
        var offset = position - ring.Center;
        static float Push(float o, float half, float margin)
        {
            var over = MathF.Abs(o) - (half - margin);
            return over > 0f ? -MathF.Sign(o) * MathF.Min(1.5f, over / margin * 1.5f) : 0f;
        }

        return new Vector3(Push(offset.X, half, margin), 0f, Push(offset.Z, half, margin));
    }

    private Vector3 HeadTarget(float reach, float dt)
    {
        var lead = Style.Lead.LocalSide();
        // 危ない所にいる間は、頭を大きく・細かく動かす（的を絞らせない。間合いの層）: 動かす度合いを足し、動かす間隔を縮める。リズムも同じ割合で大きく・速く。
        var restless = Style.RangeHeadMove * _range.Danger;
        _rhythmPhase = TechniqueExecution.RhythmAdvance(_rhythmPhase, Style.RhythmHz, 1f + restless, dt);
        if (_defense != Defense.None)
        {
            return DefenseHead(_defenseMove, _defenseSide, _defenseProgress) * reach;
        }

        var shift = Vector3.Zero;
        foreach (var action in _hands)
        {
            if (action.Active)
            {
                shift += TechniqueExecution.AttackShift(action, lead, reach);
                shift += TechniqueExecution.LoadShift(action, lead, reach);
            }
        }

        _headIdleTimer -= dt * (1f + (2f * restless));
        if (_headIdleTimer <= 0f)
        {
            _headIdleTimer = Range(0.5874f, 1.846f);
            var a = MathF.Min(1f, Style.HeadMovement + restless);
            _headIdle = _random.NextSingle() < 1f - (0.7f * a)
                ? Vector3.Zero
                : new Vector3(Range(-0.32f, 0.32f), Range(-0.15f, 0.02f), Range(-0.08f, 0.2f)) * (reach * a); // 上下は浅く（構えたまま沈み込まない）
        }

        var rhythm = TechniqueExecution.RhythmHead(_rhythmPhase, Style.RhythmSide, Style.RhythmFrontBack, Style.RhythmBob, Style.RhythmLag, reach, 1f + restless);
        return _headIdle + rhythm + shift + KickLean(lead, reach);
    }

    /// <summary>
    /// 蹴りの間の頭の寄せ（体重を軸足 = 前足へ乗せる指令、<see cref="BotStyle.KickLeanForward"/>・<see cref="BotStyle.KickLeanSide"/>）。
    /// 体重を移す間（<see cref="BotStyle.KickShift"/>）に 0 から満ちて、蹴り終わるまで保つ。
    /// </summary>
    private Vector3 KickLean(float lead, float reach)
    {
        if (_kick is null)
        {
            return Vector3.Zero;
        }

        var shift = Style.KickShift;
        var share = shift > 0f ? Math.Clamp((_kickTime + shift) / shift, 0f, 1f) : 1f;
        return new Vector3(lead * Style.KickLeanSide, 0f, Style.KickLeanForward) * (reach * share);
    }

    /// <summary>
    /// 守りの間の頭の位置（腕の長さ単位）。横は始め（<see cref="DefenseMove.HeadX"/>）から終わり（<see cref="DefenseMove.EndX"/>）へ動き、
    /// 横へ抜ける技（ウィービング）では沈みが途中で最も深い U 字になる。
    /// </summary>
    internal static Vector3 DefenseHead(DefenseMove m, float side, float progress) => TechniqueExecution.DefenseHead(m, side, progress);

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

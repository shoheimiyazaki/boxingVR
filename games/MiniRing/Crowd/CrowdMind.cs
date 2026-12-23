using System.Numerics;
using MiniRing.Grab;
using MiniRing.Venues;

namespace MiniRing.Crowd;

/// <summary>NPC が今している事（調べもの・テスト・動画の説明用。体の状態ではない）。</summary>
public enum CrowdAct
{
    /// <summary>自分の場所にいる（店員は道を歩く、客は輪を保って囃す）。</summary>
    Station,

    /// <summary>手の届く所に来た選手を両手で突き飛ばしている（客）。</summary>
    Shove,

    /// <summary>選手を掴みに行く・掴んで引きはがしている（店員）。</summary>
    PullApart,

    /// <summary>近くの皿・コップを取りに行っている（客）。</summary>
    Fetch,

    /// <summary>取った物を選手へ投げている（客）。</summary>
    Throw,
}

/// <summary>
/// NPC が見ている状況（<see cref="CrowdMind"/> の入力）: 自分の体と、戦う選手と他の NPC の見える位置・速さ。数値はワールドの物理の空間。
/// 一覧はゲームが持つ使い回しの配列（毎歩の割り当てを出さない）。
/// </summary>
/// <param name="Self">自分の体フレーム（肩の中心・向き）。</param>
/// <param name="SelfCenter">自分の重心。</param>
/// <param name="Standing">立っているか（倒れた・起き上がり中なら偽）。</param>
/// <param name="ArmReach">腕の長さ [m]。</param>
/// <param name="Holding">何かを握っているか（店員のトレイ、客の取った皿）。</param>
/// <param name="Fighters">戦う選手の胸の位置。</param>
/// <param name="FighterVelocities">戦う選手の重心の速さ（<paramref name="Fighters"/> と同じ並び）。</param>
/// <param name="Others">他の NPC の重心（自分を除く）。</param>
/// <param name="Heat">場の熱（0..1）: 選手どうしの打ち合い・ダウンで上がり、間が空くと冷める（見えている戦いの激しさ）。</param>
/// <param name="Hurt">自分が受けたダメージの合計（痛み。増えた分だけを感じる）。</param>
/// <param name="Tables">机の中心（歩くときに避ける物）。</param>
/// <param name="FightersUp">選手が立っているか（<paramref name="Fighters"/> と同じ並び。null なら全員立っている）。倒れた人には手を出さない。</param>
/// <param name="Grapple">掴みの相手（いちばん近い選手。掴んでいる間は掴んだ選手）への手の感覚。</param>
/// <param name="GrappleTarget"><paramref name="Grapple"/> の相手の番号（<paramref name="Fighters"/> の並び。−1 はいちばん近い人）。</param>
/// <param name="Prop">片手で持てる、いちばん近い物か自分が握っている物（<see cref="CrowdMind.WantsProp"/> のときだけ渡る）。</param>
public readonly record struct CrowdSense(BodyFrame Self, Vector3 SelfCenter, bool Standing, float ArmReach, bool Holding,
    IReadOnlyList<Vector3> Fighters, IReadOnlyList<Vector3> FighterVelocities, IReadOnlyList<Vector3> Others,
    float Heat = 0f, float Hurt = 0f, IReadOnlyList<Vector3>? Tables = null, IReadOnlyList<bool>? FightersUp = null,
    GrappleSense? Grapple = null, int GrappleTarget = -1, PropSense? Prop = null);

/// <summary>
/// NPC の頭（docs/plans/STAGES_PLAN.md §5.1・§6.7）: <see cref="FighterCommand"/> だけを出す小さな入力元（ボットと同じ契約、CLAUDE.md §1.1）。
/// 決めるのは「何を目標にするか」だけで、押せるか・引きはがせるか・物が当たって割れるか・転ぶかは体（<see cref="CrowdBody"/>）と物理と材料から出る。
/// <list type="bullet">
/// <item><b>気持ちは 2 つの量</b>: 腹立ち（<see cref="Grudge"/>: 痛み・場の熱・トレイを落とされたことで上がる）と怖さ（<see cref="Fear"/>: 痛みで上がる）。気の強さ
/// （<see cref="VenueExtra.Temper"/>）が痛みをどちらへ振るかを決める。差（<see cref="Boldness"/>）のぶんだけ、自分の場所の目標から選手へ寄る目標へ連続に移る。</item>
/// <item><b>店員</b>（<see cref="VenueExtra.Waiter"/>）: 道の点を往復してトレイを運び、机と人をよけて歩く。トレイを落とされるか、目の前の騒ぎに腹が立つとトレイを放り出し、選手の片方を両手で掴んでもう片方から引きはがす（止めに入る）。</item>
/// <item><b>客</b>（<see cref="VenueExtra.Onlooker"/>）: 戦う 2 人の輪を保ち、熱いほど輪を縮めて腕を振り上げて囃す。手の届く所へ来た選手は両手で突き返し、焦れると近くの皿・コップを投げる。
/// 近づいてくる人からは、近づく速さ ÷ 距離に比例して離れ、足で間に合わない分は脚のバネで跳びのく（閾値で分けない）。</item>
/// </list>
/// 倒れた NPC は起き上がるまで目標を追わず、立ったら続きをする。判断は種も時計も使わない決まった式（§1.6: 時刻は歩の幅の和）。
/// </summary>
public sealed class CrowdMind
{
    /// <summary>道の点に着いたとみなす水平の距離 [m]（1 歩の幅ほど）。</summary>
    private const float ArriveRadius = 0.35f;

    /// <summary>輪の距離のずれを歩く速さへ写す割合 [1/s]（ずれ 0.5 m で 1 m/s）。</summary>
    private const float RingGain = 2f;

    /// <summary>場の熱が最大のときに輪が縮む割合（2.4 m の輪が 1.7 m: 腕と踏み込みの届く所の縁まで寄る）。</summary>
    private const float RingShrink = 0.3f;

    /// <summary>近づいてくる人から離れる速さ = 近づく速さ ÷ 距離 × この値 [m]。2 m/s で 1 m に迫れば 2 m/s で離れる。</summary>
    private const float FleeGain = 1f;

    /// <summary>他の NPC と押し合う距離 [m]（肩幅 2 つ分ほど。これより近いほど強く離れる）。</summary>
    private const float PersonalSpace = 0.9f;

    /// <summary>机をよける横の隙間 [m]（机の半幅 0.4 ＋ 体の半幅 0.25 ＋ 余り）と、よけ始める前方の距離 [m]。</summary>
    private const float TableClearance = 0.75f;
    private const float PersonClearance = 0.55f;

    /// <summary>倒れた人をよける横の隙間 [m]（胸の位置しか見ないので、横たわった体の長さの半分）。</summary>
    private const float FallenClearance = 0.95f;

    /// <summary>
    /// トレイを持つ人が選手をよける横の隙間 [m]（胸からトレイの先まで 0.5 ＋ 打つ選手の肘の振り 0.6 ＋ 余り）。0.55 では、振った肘がトレイの硬い縁に 5〜6 m/s で
    /// 当たり、12 試合中 4 試合で選手の腕が落ちた（NPC のいない同じ 12 試合では 0）。
    /// </summary>
    private const float TrayClearance = 1.2f;
    private const float LookAhead = 1.4f;

    /// <summary>この痛み（ダメージ点）で気持ちが 6 割動く。拳の当たりの中央値が 2 点ほどなので、まともな 1 発で大きく動く。</summary>
    private const float PainScale = 3f;

    /// <summary>腹立ち・怖さが冷める時定数 [s]（怖さの方が早い: 逃げた後また寄ってくる）。</summary>
    private const float GrudgeSeconds = 8f;
    private const float FearSeconds = 3f;

    /// <summary>場の熱が最大のとき、気の強さ 1 の人の腹立ちが上がる速さ [1/s]。</summary>
    private const float HeatToGrudge = 0.35f;

    /// <summary>1 回手を出すと残る腹立ちの割合（気が済む）。</summary>
    private const float AfterAct = 0.4f;

    /// <summary>突き飛ばし: 手を胸に引く・突き出す・戻す時間 [s] と、始める距離・突き抜ける先 [腕の長さ倍]・次までの間 [s]。</summary>
    private const float ShoveCockSeconds = 0.16f;
    private const float ShoveDriveSeconds = 0.2f;
    private const float ShoveRecoverSeconds = 0.3f;
    private const float ShoveReach = 1f; // その場から届く距離。踏み込む体の 1.35 では、踏み込めない今の体の手が 0.3 m 手前で空を切った（CrowdProbe.RestaurantCrowd_ShoveReach）
    private const float ShoveThrough = 0.35f;
    private const float ShoveRest = 0.9f;

    /// <summary>止めに入る: 掴みに行く腹立ちの強さ・掴むまでに諦める時間・掴んで引く時間・次までの間 [s]（間が 2 s だと 2 人の店員で 30 秒に 15 秒掴み続け、選手どうしの当たりが 25 → 18 に減った）。</summary>
    private const float PullBoldness = 0.3f;
    private const float PullReachSeconds = 6f; // 約 0.5 m/s の体で 3 m 先まで
    private const float PullHoldSeconds = 1.2f;
    private const float PullRest = 6f;

    /// <summary>物を投げたくなる速さ [1/s] = 気の強さ × (元の分 ＋ 熱の分 × 熱 ＋ 腹立ちの分 × 腹立ち)。1 まで溜まると取りに行く。</summary>
    private const float ItchBase = 0.08f;
    private const float ItchHeat = 0.35f;
    private const float ItchGrudge = 0.35f;

    /// <summary>物を取りに行く距離の上限 [m]・諦める時間 [s]・飛んでいる物に手を出さない速さ [m/s]。</summary>
    private const float FetchRange = 2.5f;
    private const float FetchSeconds = 6f;
    private const float FetchMaxSpeed = 1f;

    /// <summary>囃す腕の振りの速さ [Hz]（跳ねるように囃す人の拍）。</summary>
    private const float CheerHertz = 2.2f;

    /// <summary>何も持たない人の立ち方: 足をほぼ横に並べる（ボクサーの構えでない）。</summary>
    private static readonly FootStance Upright = new(0.06f, 0.3f, 8f, -8f);

    private readonly VenueExtra _role;
    private readonly Vector2[] _path;
    private readonly float _walkSpeed;
    private readonly GroundGrab _grab = new();
    private readonly PropHandling _props;
    private readonly float _phase;
    private int _next;
    private int _direction = 1;
    private Vector3 _facing;
    private float _time;
    private float _hurt;
    private bool _carrying;
    private float _itch;
    private float _actClock;
    private float _rest;
    private int _target = -1;
    private bool _gripped;

    /// <param name="role">役（会場のファイルの値）。</param>
    /// <param name="origin">会場の位置の基準（リングの面の中心）。</param>
    /// <param name="facing">始めの向き（水平）。</param>
    /// <param name="body">この NPC の体の調整値（歩く指令 1 が何 m/s か・物の扱い）。null なら <see cref="CrowdBody"/> の標準。</param>
    public CrowdMind(VenueExtra role, Vector3 origin, Vector3 facing, FighterTuning? body = null)
    {
        _role = role ?? throw new ArgumentNullException(nameof(role));
        _path = role.PathPoints.Select(p => new Vector2(p.X + origin.X, p.Y + origin.Z)).ToArray();
        _facing = facing;
        var tuning = body ?? CrowdBody.For(FighterTuning.Default);
        _walkSpeed = tuning.WalkSpeed;
        _props = new PropHandling(tuning);
        _phase = (role.Start[0] * 1.7f) + (role.Start[2] * 2.3f); // 隣の人と腕の振りがそろわないように（種は使わない）
    }

    /// <summary>役。</summary>
    public VenueExtra Role => _role;

    /// <summary>今向かっている道の点の番号（店員。道が無ければ −1）。</summary>
    public int NextPoint => _path.Length == 0 ? -1 : _next;

    /// <summary>今している事。</summary>
    public CrowdAct Act { get; private set; }

    /// <summary>腹立ち（0..1）。</summary>
    public float Grudge { get; private set; }

    /// <summary>怖さ（0..1）。</summary>
    public float Fear { get; private set; }

    /// <summary>選手へ寄っていく気持ち（0..1）: 腹立ち − 怖さ。</summary>
    public float Boldness => Math.Clamp(Grudge - Fear, 0f, 1f);

    /// <summary>手を出そうとしている選手の番号（<see cref="CrowdSense.Fighters"/> の並び。−1 はいない）。掴みの手の感覚はこの人への物を渡してもらう。</summary>
    public int Target => _target;

    /// <summary>片手で持てる物の見え方（<see cref="CrowdSense.Prop"/>）が要るか。探すのは物の数に比例して重いので、要るときだけ渡してもらう。</summary>
    public bool WantsProp => Act is CrowdAct.Fetch or CrowdAct.Throw || Itching;

    /// <summary>突き飛ばした回数・掴んだ回数・投げた回数（調べもの・テスト用）。</summary>
    public int Shoves { get; private set; }

    /// <inheritdoc cref="Shoves"/>
    public int Pulls { get; private set; }

    /// <inheritdoc cref="Shoves"/>
    public int Throws { get; private set; }

    private bool IsWaiter => _role.Role == VenueExtra.Waiter;

    private bool Itching => !IsWaiter && _itch >= 1f && _rest <= 0f;

    /// <summary>1 歩の指令。</summary>
    public FighterCommand Read(in CrowdSense sense, float dt)
    {
        _time += dt;
        Feel(sense, dt);
        if (!sense.Standing)
        {
            End(0f);
            return Fallen(sense);
        }

        var near = Nearest(sense);
        if (Act == CrowdAct.Station)
        {
            Choose(sense, near);
        }

        _actClock += dt;
        return Act switch
        {
            CrowdAct.Shove => Shove(sense),
            CrowdAct.PullApart => PullApart(sense, dt),
            CrowdAct.Fetch => Fetch(sense, dt),
            CrowdAct.Throw => Throw(sense, dt),
            _ => Station(sense, near),
        };
    }

    /// <summary>気持ちを 1 歩進める: 痛み・場の熱・トレイを失ったことで上がり、時間で冷める。</summary>
    private void Feel(in CrowdSense sense, float dt)
    {
        var sting = 1f - MathF.Exp(-MathF.Max(0f, sense.Hurt - _hurt) / PainScale);
        _hurt = sense.Hurt;
        var temper = _role.Temper;
        var grudge = (Grudge * MathF.Exp(-dt / GrudgeSeconds)) + (temper * (sting + (sense.Heat * HeatToGrudge * dt)));
        if (IsWaiter)
        {
            // 運んでいたトレイを失った（ぶつかられて落とした・転んで放した）。
            grudge += _carrying && !sense.Holding ? temper : 0f;
            _carrying = sense.Holding;
        }

        Grudge = Math.Clamp(grudge, 0f, 1f);
        Fear = Math.Clamp((Fear * MathF.Exp(-dt / FearSeconds)) + ((1f - temper) * sting), 0f, 1f);
        _itch = MathF.Min(1f, _itch + (temper * (ItchBase + (ItchHeat * sense.Heat) + (ItchGrudge * Grudge)) * dt));
        _rest = MathF.Max(0f, _rest - dt);
    }

    /// <summary>自分の場所にいる間に、手を出すかを決める（手の届く距離・気持ち・手に取れる物）。</summary>
    private void Choose(in CrowdSense sense, int near)
    {
        if (_rest > 0f || near < 0)
        {
            return;
        }

        var distance = Flat(sense.Fighters[near] - sense.Self.Origin).Length();
        var up = Up(sense, near);
        if (IsWaiter)
        {
            if (up && Boldness > PullBoldness)
            {
                Begin(CrowdAct.PullApart, near);
                _grab.Reset();
                _gripped = false;
            }
        }
        else if (up && distance < ShoveReach * sense.ArmReach * MathF.Min(1f, 2f * _role.Temper) * (1f - Fear)) // ふつうの人（0.5）で腕いっぱい。気が弱い・怯えているほど近くまで我慢する
        {
            Begin(CrowdAct.Shove, near);
            Shoves++;
        }
        else if (Itching && sense.Prop is { Held: false } prop && Flat(prop.Grip - sense.Self.Origin).Length() < FetchRange && prop.Velocity.Length() < FetchMaxSpeed)
        {
            Begin(CrowdAct.Fetch, near);
            _props.Reset();
        }
    }

    private void Begin(CrowdAct act, int target)
    {
        Act = act;
        _target = target;
        _actClock = 0f;
    }

    private void End(float rest)
    {
        if (Act != CrowdAct.Station)
        {
            _rest = rest;
        }

        Act = CrowdAct.Station;
        _target = -1;
        _actClock = 0f;
    }

    /// <summary>
    /// 倒れている: 握りを開き、手は床へつく低い所へ。起き上がるまで歩こうとしない（道・輪の続きは立ってから。床で歩き出すと、起きかけの腰が足の外へ流れてまた倒れ、
    /// 立っている時間が 33 → 23 % に減った）。
    /// </summary>
    private FighterCommand Fallen(in CrowdSense sense)
    {
        var low = new Vector3(0.25f, -0.55f, 0.35f) * sense.ArmReach;
        return new FighterCommand(Vector3.Zero, _facing, new HandCommand(low, false, LetGo: sense.Holding), new HandCommand(low with { X = -low.X }, false, LetGo: sense.Holding));
    }

    /// <summary>自分の場所の目標と、選手へ寄る目標を、気持ちの割合で混ぜて歩く。</summary>
    private FighterCommand Station(in CrowdSense sense, int near)
    {
        var carrying = IsWaiter && sense.Holding;
        var bold = carrying || near < 0 || !Up(sense, near) ? 0f : Boldness;
        var place = Around(IsWaiter ? RouteMove(sense) : RingMove(sense), sense, avoidFighters: IsWaiter);
        var toward = near < 0 ? Vector3.Zero : Flat(sense.Fighters[near] - sense.SelfCenter);
        var approach = toward.LengthSquared() > 1e-6f ? Vector3.Normalize(toward) * _role.Pace : Vector3.Zero;
        var walk = ((1f - bold) * place) + (bold * Around(approach, sense, avoidFighters: false));
        var flee = Flee(sense) * (1f - bold);
        var total = (walk + Apart(sense) + flee) / _walkSpeed;
        var face = IsWaiter && bold <= 0f ? walk : TowardFight(sense);
        Face(face);
        // 歩いて間に合わない分は、脚のバネで跳びのく（放てるのは貯まっている分だけ: Fighter.Step.cs）。
        var step = flee.LengthSquared() > 1e-6f ? Vector3.Normalize(flee) * Math.Clamp((flee.Length() / _walkSpeed) - 1f, 0f, 1f) : Vector3.Zero;
        var (left, right, head) = carrying ? CarryTray() : Cheer(sense, 1f - bold);
        return new FighterCommand(Clamp(total), _facing, left, right, HeadOffset: head, Step: step, Stance: Upright);
    }

    /// <summary>
    /// 手の届く所へ来た選手を両手で突き飛ばす: 手を胸へ引き、体のバネを手へ移しながら相手の胸の向こうまで突き出し、踏み込む。相手が動くかは当たる腕の質量と速さから。
    /// </summary>
    private FighterCommand Shove(in CrowdSense sense)
    {
        var reach = sense.ArmReach;
        var target = sense.Fighters[_target];
        var toward = Flat(target - sense.Self.Origin);
        Face(toward);
        var cocked = new Vector3(0.16f, -0.12f, 0.22f) * reach;
        var direction = toward.LengthSquared() > 1e-6f ? Vector3.Normalize(toward) : _facing;
        var spread = new Vector3(0.14f * reach, 0f, 0f); // 体フレームの +X は左
        var through = sense.Self.WorldToLocal(target + (direction * ShoveThrough * reach));
        Vector3 left;
        Vector3 right;
        var spring = 0f;
        var step = Vector3.Zero;
        var lean = 0f;
        if (_actClock < ShoveCockSeconds)
        {
            (left, right) = (cocked, cocked with { X = -cocked.X });
        }
        else if (_actClock < ShoveCockSeconds + ShoveDriveSeconds)
        {
            (left, right) = (through + spread, through - spread);
            spring = 1f;
            step = direction * 0.6f;
            lean = 0.12f * reach; // 体を前へ預ける
        }
        else
        {
            (left, right) = (cocked, cocked with { X = -cocked.X });
            if (_actClock > ShoveCockSeconds + ShoveDriveSeconds + ShoveRecoverSeconds)
            {
                Grudge *= AfterAct;
                End(ShoveRest);
            }
        }

        return new FighterCommand(spring > 0f ? direction : Vector3.Zero, _facing,
            new HandCommand(left, false, spring, Shape: HandShape.PalmHeel), new HandCommand(right, false, spring, Shape: HandShape.PalmHeel),
            HeadOffset: new Vector3(0f, 0f, lean), Step: step);
    }

    /// <summary>
    /// 止めに入る: 選手の片方へ歩いて両手で掴み（倒れた相手を掴むのと同じ実行部 <see cref="GroundGrab"/>）、もう片方から離れる向きへ引く。
    /// 引きはがせるかは、握りの強さと 2 人の質量・足の摩擦から。相手が振りほどけば（握りが切れれば）諦める。
    /// </summary>
    private FighterCommand PullApart(in CrowdSense sense, float dt)
    {
        var target = sense.Fighters[_target];
        if (sense.Holding)
        {
            // 両手がふさがっている: トレイを放り出してから行く（載せた物は物理で飛び、割れる）。
            var drop = new Vector3(0.3f, -0.3f, 0.35f) * sense.ArmReach;
            Face(target - sense.Self.Origin);
            return new FighterCommand(Vector3.Zero, _facing, new HandCommand(drop, false, LetGo: true), new HandCommand(drop with { X = -drop.X }, false, LetGo: true));
        }

        var holding = sense.Grapple is { } g && (g.HoldingLeft || g.HoldingRight);
        if (holding && !_gripped)
        {
            _gripped = true;
            _target = sense.GrappleTarget >= 0 ? sense.GrappleTarget : _target; // 引くのは実際に掴んだ人
            target = sense.Fighters[_target];
            _actClock = 0f;
            Pulls++;
        }

        var over = _gripped ? !holding || _actClock > PullHoldSeconds : _actClock > PullReachSeconds;
        if (over || !Up(sense, _target))
        {
            Grudge *= AfterAct;
            End(PullRest);
            _grab.Reset();
            return Station(sense, Nearest(sense)); // 握りの指令を出さない = 手を放す
        }

        var own = Own(sense);
        if (!_gripped)
        {
            var reach = _grab.Reach(own, target, GrabTouch.Of(sense.Grapple), dt);
            Face(reach.FaceDirection);
            var run = reach.MoveWorld.LengthSquared() > 1e-6f ? Vector3.Normalize(reach.MoveWorld) * _role.Pace : Vector3.Zero;
            return reach with { MoveWorld = Clamp((Around(run, sense, avoidFighters: false) + Apart(sense)) / _walkSpeed) };
        }

        var rival = Center(sense.Fighters, except: _target);
        var away = Flat(target - rival);
        away = away.LengthSquared() > 1e-6f ? Vector3.Normalize(away) : -_facing;
        Face(target - sense.Self.Origin);
        var hold = new Vector3(0.16f, -0.18f, 0.35f) * sense.ArmReach;
        // 自分の歩く速さで引く（全速の指令で引くと、引かれた選手の足が追いつかず、放した後も床を滑り続けて店の外まで流れた）。
        return new FighterCommand(away * (_role.Pace / _walkSpeed), _facing, new HandCommand(hold, true), new HandCommand(hold with { X = -hold.X }, true), HeadOffset: new Vector3(0f, -0.05f, -0.1f) * sense.ArmReach);
    }

    /// <summary>近くの皿・コップを取りに行く（床の物を拾うのと同じ実行部 <see cref="PropHandling.PickUp"/>）。取れたら投げに移る。</summary>
    private FighterCommand Fetch(in CrowdSense sense, float dt)
    {
        if (sense.Prop is { Held: true })
        {
            Begin(CrowdAct.Throw, Math.Max(0, Nearest(sense)));
            _props.Reset();
            return Throw(sense, dt);
        }

        if (sense.Prop is not { } prop || _actClock > FetchSeconds || Flat(prop.Grip - sense.Self.Origin).Length() > FetchRange)
        {
            _itch = 0.5f; // 諦めて、しばらくしてからまた
            End(ShoveRest);
            return Station(sense, Nearest(sense));
        }

        var pick = _props.PickUp(Own(sense), dt);
        Face(pick.FaceDirection);
        var run = pick.MoveWorld.LengthSquared() > 1e-6f ? Vector3.Normalize(pick.MoveWorld) * _role.Pace : Vector3.Zero;
        return pick with { MoveWorld = Clamp((run + Apart(sense)) / _walkSpeed) };
    }

    /// <summary>取った物を選手の胸へ投げる（<see cref="PropHandling.ThrowAt"/>: 放した瞬間の手の速さのまま飛び、当たって割れるかは材料から）。</summary>
    private FighterCommand Throw(in CrowdSense sense, float dt)
    {
        if (_actClock >= _props.ThrowSeconds)
        {
            Throws++;
            _itch = 0f;
            Grudge *= AfterAct;
            End(ShoveRest);
            return Station(sense, Nearest(sense));
        }

        var command = _props.ThrowAt(Own(sense), sense.Fighters[_target], _actClock, dt);
        Face(command.FaceDirection);
        return command;
    }

    /// <summary>掴み・物の実行部へ渡す見え方（的は <see cref="_target"/> の選手。NPC は目の状態を持たず、真の位置を見る: docs/DEBT.md「会場の NPC と店の物」）。</summary>
    private FighterSense Own(in CrowdSense sense)
    {
        var target = sense.Fighters[Math.Max(0, _target)];
        return new FighterSense(sense.Self, sense.ArmReach, target, target, true, Grapple: sense.Grapple, Prop: sense.Prop);
    }

    /// <summary>
    /// 手の目標（トレイを運ぶ）: 胸の前の腰の高さに両手（トレイの縁を持つ。トレイの面は水平・+Z の縁が手前: Y 軸まわりに半回転）。
    /// </summary>
    private static (HandCommand Left, HandCommand Right, Vector3 Head) CarryTray()
    {
        var tray = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI);
        var hold = new Vector3(0.15f, -0.3f, 0.3f);
        return (new HandCommand(hold, true, Orientation: tray), new HandCommand(hold with { X = -hold.X }, true, Orientation: tray), Vector3.Zero);
    }

    /// <summary>
    /// 囃す: 場の熱のぶんだけ、下ろした腕を頭の上へ上げて振る（左右は交互）。冷めた場では腕を下ろして体の前で軽く構える。店員は囃さない。
    /// </summary>
    private (HandCommand Left, HandCommand Right, Vector3 Head) Cheer(in CrowdSense sense, float share)
    {
        var rest = new Vector3(0.18f, -0.45f, 0.2f);
        var lift = IsWaiter ? 0f : Math.Clamp(1.5f * sense.Heat, 0f, 1f) * share;
        var swing = MathF.Sin((MathF.Tau * CheerHertz * _time) + _phase);
        var left = Vector3.Lerp(rest, new Vector3(0.32f, 0.55f + (0.22f * swing), 0.22f), lift) * sense.ArmReach;
        var right = Vector3.Lerp(rest, new Vector3(0.32f, 0.55f - (0.22f * swing), 0.22f), lift) * sense.ArmReach;
        // 腕の振りの倍の拍で膝を沈める（跳ねるように囃す）。
        var dip = -0.05f * lift * (0.5f + (0.5f * MathF.Cos(2f * ((MathF.Tau * CheerHertz * _time) + _phase))));
        // 投げそこねて手に残った物は放す（囃す手に皿を握ったままにしない）。
        return (new HandCommand(left, false, LetGo: sense.Holding), new HandCommand(right with { X = -right.X }, false, LetGo: sense.Holding), new Vector3(0f, dip * sense.ArmReach, 0f));
    }

    /// <summary>店員: 次の道の点へ歩く速さ [m/s]。着いたら次の点へ（端で折り返す）。道が無ければ立っている。</summary>
    private Vector3 RouteMove(in CrowdSense sense)
    {
        if (_path.Length == 0)
        {
            return Vector3.Zero;
        }

        var here = new Vector2(sense.SelfCenter.X, sense.SelfCenter.Z);
        if (Vector2.Distance(here, _path[_next]) < ArriveRadius && _path.Length > 1)
        {
            if (_next + _direction is var step && (step < 0 || step >= _path.Length))
            {
                _direction = -_direction;
            }

            _next += _direction;
        }

        var to = _path[_next] - here;
        var distance = to.Length();
        // 着く手前で緩める（止まるまでの流れ）。
        return distance < 1e-4f ? Vector3.Zero : new Vector3(to.X, 0f, to.Y) / distance * (_role.Pace * MathF.Min(1f, distance / ArriveRadius));
    }

    /// <summary>客: 戦いの中点から輪の距離（場が熱いほど近い）を保つ速さ [m/s]。</summary>
    private Vector3 RingMove(in CrowdSense sense)
    {
        if (sense.Fighters.Count == 0)
        {
            return Vector3.Zero;
        }

        var outward = Flat(sense.SelfCenter - Center(sense.Fighters));
        var distance = outward.Length();
        var radial = distance > 1e-3f ? outward / distance : Vector3.UnitX;
        var ring = _role.Ring * (1f - (RingShrink * sense.Heat));
        return radial * Math.Clamp((ring - distance) * RingGain, -_role.Pace, _role.Pace);
    }

    /// <summary>近づいてくる選手から離れる速さ [m/s]（近づく速さ ÷ 距離に比例。離れていく人からは 0）。</summary>
    private static Vector3 Flee(in CrowdSense sense)
    {
        var self = Flat(sense.SelfCenter);
        var move = Vector3.Zero;
        for (var i = 0; i < sense.Fighters.Count; i++)
        {
            var away = self - Flat(sense.Fighters[i]);
            var distance = MathF.Max(away.Length(), 0.3f);
            var direction = away / distance;
            var closing = Vector3.Dot(Flat(sense.FighterVelocities[i]), direction); // 正 = こちらへ近づく
            move += direction * (MathF.Max(0f, closing) / distance * FleeGain);
        }

        return move;
    }

    /// <summary>他の NPC と近いほど離れる速さ [m/s]。</summary>
    private static Vector3 Apart(in CrowdSense sense)
    {
        var self = Flat(sense.SelfCenter);
        var move = Vector3.Zero;
        for (var i = 0; i < sense.Others.Count; i++)
        {
            var away = self - Flat(sense.Others[i]);
            var distance = away.Length();
            if (distance < PersonalSpace && distance > 1e-3f)
            {
                move += away / distance * ((PersonalSpace - distance) / PersonalSpace);
            }
        }

        return move;
    }

    /// <summary>
    /// 行く手にある物をよける: 進む線から物の中心までの横のずれが隙間より小さいほど、近いほど、ずれている側へ強く曲がる（机・ほかの NPC・倒れた選手と、
    /// <paramref name="avoidFighters"/> なら立っている選手も）。
    /// </summary>
    private static Vector3 Around(Vector3 move, in CrowdSense sense, bool avoidFighters)
    {
        var speed = move.Length();
        if (speed < 1e-4f)
        {
            return move;
        }

        var direction = move / speed;
        var bend = Vector3.Zero;
        var fighterClearance = sense.Holding ? TrayClearance : PersonClearance;
        for (var i = 0; i < (sense.Tables?.Count ?? 0); i++)
        {
            bend += Bend(direction, Flat(sense.Tables![i] - sense.SelfCenter), TableClearance);
        }

        for (var i = 0; i < sense.Others.Count; i++)
        {
            bend += Bend(direction, Flat(sense.Others[i] - sense.SelfCenter), PersonClearance);
        }

        for (var i = 0; i < sense.Fighters.Count; i++)
        {
            var up = Up(sense, i);
            if (avoidFighters || !up)
            {
                bend += Bend(direction, Flat(sense.Fighters[i] - sense.SelfCenter), up ? fighterClearance : MathF.Max(fighterClearance, FallenClearance));
            }
        }

        return Vector3.Normalize(direction + (1.5f * bend)) * speed;
    }

    private static Vector3 Bend(Vector3 direction, Vector3 to, float clearance)
    {
        var along = Vector3.Dot(to, direction);
        var lateral = to - (direction * along);
        var offset = lateral.Length();
        if (along <= 0f || along >= LookAhead || offset >= clearance)
        {
            return Vector3.Zero;
        }

        var side = offset > 1e-3f ? -lateral / offset : new Vector3(-direction.Z, 0f, direction.X);
        return side * ((clearance - offset) / clearance * (1f - (along / LookAhead)));
    }

    /// <summary>いちばん近い選手の番号（いなければ −1）。</summary>
    private static int Nearest(in CrowdSense sense)
    {
        var best = -1;
        var bestDistance = float.MaxValue;
        for (var i = 0; i < sense.Fighters.Count; i++)
        {
            var distance = Flat(sense.Fighters[i] - sense.SelfCenter).LengthSquared();
            if (distance < bestDistance)
            {
                (best, bestDistance) = (i, distance);
            }
        }

        return best;
    }

    private static bool Up(in CrowdSense sense, int fighter) => sense.FightersUp is not { } up || up[fighter];

    private static Vector3 Center(IReadOnlyList<Vector3> points, int except = -1)
    {
        var sum = Vector3.Zero;
        var count = 0;
        for (var i = 0; i < points.Count; i++)
        {
            if (i != except)
            {
                sum += points[i];
                count++;
            }
        }

        return count > 0 ? sum / count : Vector3.Zero;
    }

    /// <summary>戦いの中点への水平の向き（客はそちらを見る）。</summary>
    private static Vector3 TowardFight(in CrowdSense sense) => sense.Fighters.Count == 0 ? Vector3.Zero : Flat(Center(sense.Fighters) - sense.SelfCenter);

    private void Face(Vector3 direction)
    {
        var flat = Flat(direction);
        if (flat.LengthSquared() > 1e-4f)
        {
            _facing = Vector3.Normalize(flat);
        }
    }

    private static Vector3 Flat(Vector3 v) => v with { Y = 0f };

    private static Vector3 Clamp(Vector3 v) => v.LengthSquared() > 1f ? Vector3.Normalize(v) : v;
}

using System.Numerics;
using MiniRing.Bots;
using MiniRing.Grab;
using MiniRing.Venues;
using MiniRing.Weapons;

namespace MiniRing.Crowd;

/// <summary>NPC が今している事（調べもの・テスト・動画の説明用。体の状態ではない）。</summary>
public enum CrowdAct
{
    /// <summary>自分の場所にいる（店員は道を歩いて運ぶ、客は席で食べながら戦いを目で追う）。</summary>
    Station,

    /// <summary>危害を加えた選手を両手で突き飛ばしている（客）。</summary>
    Shove,

    /// <summary>選手を掴みに行く・掴んで引きはがしている（店員）。</summary>
    PullApart,

    /// <summary>近くの皿・コップを取りに行っている（客）。</summary>
    Fetch,

    /// <summary>取った物を選手へ投げている（客）。</summary>
    Throw,

    /// <summary>危害を加えた選手を拳銃で狙って撃っている（銃を持つ客）。</summary>
    Shoot,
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
/// <param name="Hurt">選手から受けたダメージの合計（増えた分だけを感じる。自分で転んだ痛みは入らない）。</param>
/// <param name="HurtBy">最後にダメージを与えた選手の番号（<paramref name="Fighters"/> の並び。−1 はいない）。</param>
/// <param name="Tables">机の中心（歩くときに避ける物）。</param>
/// <param name="Dishes">皿の中心（客は自分の皿が机から払い落とされたかを見る）。</param>
/// <param name="FightersUp">選手が立っているか（<paramref name="Fighters"/> と同じ並び。null なら全員立っている）。倒れた人には手を出さない。</param>
/// <param name="Grapple">掴みの相手（いちばん近い選手。掴んでいる間は掴んだ選手）への手の感覚。</param>
/// <param name="GrappleTarget"><paramref name="Grapple"/> の相手の番号（<paramref name="Fighters"/> の並び。−1 はいちばん近い人）。</param>
/// <param name="Rising">席から立ち上がる途中か（<see cref="Fighter.IsSeated"/>）。</param>
/// <param name="Gun">銃を握っている人の、銃と的（<see cref="CrowdMind.Offender"/>、いなければ近い選手）の見え方。銃を持たない・失った人には null。</param>
/// <param name="SeatLoad">腰の真下の座面が受けている重さの、体重に対する割合（<see cref="Fighter.SeatBearing"/>。腰が座面の外なら 0）。腰が座面から外れたかを知る。</param>
/// <param name="Bump">選手の体にぶつかられて、この短い間に与えられた速さ [m/s]（受けた力積 ÷ 自分の質量）。</param>
/// <param name="BumpBy">ぶつかった選手の番号（<paramref name="Fighters"/> の並び。−1 はいない）。</param>
/// <param name="Prop">片手で持てる、いちばん近い物か自分が握っている物（<see cref="CrowdMind.WantsProp"/> のときだけ渡る）。</param>
public readonly record struct CrowdSense(BodyFrame Self, Vector3 SelfCenter, bool Standing, float ArmReach, bool Holding,
    IReadOnlyList<Vector3> Fighters, IReadOnlyList<Vector3> FighterVelocities, IReadOnlyList<Vector3> Others,
    float Hurt = 0f, int HurtBy = -1, IReadOnlyList<Vector3>? Tables = null, IReadOnlyList<Vector3>? Dishes = null, IReadOnlyList<bool>? FightersUp = null,
    GrappleSense? Grapple = null, int GrappleTarget = -1, PropSense? Prop = null, bool Rising = false, FighterSense? Gun = null,
    float Bump = 0f, int BumpBy = -1, float SeatLoad = 1f);

/// <summary>
/// NPC の頭（docs/plans/STAGES_PLAN.md §5.1・§6.7）: <see cref="FighterCommand"/> だけを出す小さな入力元（ボットと同じ契約、CLAUDE.md §1.1）。
/// 決めるのは「何を目標にするか」だけで、押せるか・引きはがせるか・物が当たって割れるか・転ぶかは体（<see cref="CrowdBody"/>）と物理と材料から出る。
/// <list type="bullet">
/// <item><b>自分からは絡まない</b>（2026-12-23、ユーザーの指定）: 気持ちは 2 つの量、腹立ち（<see cref="Grudge"/>）と怖さ（<see cref="Fear"/>）で、上がるのは<b>選手から危害を受けたとき</b>だけ:
/// 殴られた・体当たりされた・ぶつかられて転んだ・運ぶ物を落とした・自分の皿を払い落とされた。気の強さ（<see cref="VenueExtra.Temper"/>）が危害をどちらへ振るかを決める。目の前の打ち合いの激しさでは動かない。</item>
/// <item><b>店員</b>（<see cref="VenueExtra.Waiter"/>）: 道の点を往復してトレイを運び、机と人をよけて歩く。危害を受けて腹が立つと、その選手を両手で掴んでもう片方から引きはがす。</item>
/// <item><b>客</b>（<see cref="VenueExtra.Diner"/>）: 席に掛けて皿と口の間で手を動かし、顔だけ戦いへ向ける。危害を受けて腹が立つと席を立って、その選手を両手で突き飛ばし、近くの皿・コップを投げる。
/// 怖さが勝てば、席を立って離れる。拳銃を持つ客（<see cref="VenueExtra.Weapon"/>）は、突き飛ばす代わりに立って撃つ（狙いと引き金は銃のボット <see cref="GunBot"/> と同じ道。数発で気が済む）。
/// 同じ組（<see cref="VenueExtra.Party"/>）の人が受けた危害は自分の危害。</item>
/// </list>
/// 倒れた NPC は起き上がるまで目標を追わず、立ったら続きをする。判断は種も時計も使わない決まった式（§1.6: 時刻は歩の幅の和）。
/// </summary>
public sealed class CrowdMind
{
    /// <summary>道の点に着いたとみなす水平の距離 [m]（1 歩の幅ほど）。</summary>
    private const float ArriveRadius = 0.35f;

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

    /// <summary>腹立ち・怖さが冷める時定数 [s]（怖さの方が早い）。転ばされた人が起きて（2〜4 s）相手に詰め寄るまで残る長さ。</summary>
    private const float GrudgeSeconds = 15f;
    private const float FearSeconds = 6f;

    /// <summary>気持ち（<see cref="Boldness"/>・<see cref="Fear"/>）がこれを超えると、手を出す・席を立つ。危害 1 つ（転ばされた）を気の強さ 0.5 の人が受けて超えるくらい。</summary>
    private const float ActBoldness = 0.3f;

    /// <summary>
    /// 選手がこの水平の距離 [m] まで近いと、転んだ・物を落としたのは「ぶつかられた」せい（胸の中心どうし: 0.7 は体が触れる近さ、1.1 で 0）。触れてから転びきるまでの間 [s] は覚えている。
    /// </summary>
    private const float JostleNear = 0.7f;
    private const float JostleFar = 1.1f;
    private const float JostleSeconds = 1.5f;

    /// <summary>
    /// 体当たりの危害の物差し [m/s]: 与えられた速さの 2 乗（自分の体が受けたエネルギー）で上がり、この速さで 6 割。歩く店員が横から押されて転び始める速さ（<c>CrowdGaitProbe</c>: 0.6 で 0/5、1.0 で 2/5）なので、
    /// 肩が触れた（0.2）はほとんど気にならず、転ぶほど突き飛ばされれば席に掛けていて転ばなくても腹が立つ。
    /// </summary>
    private const float BumpScale = 1f;

    /// <summary>自分の皿がこれだけ [m] 動いたら食事の邪魔（ここから <see cref="DishRuin"/> で台無し。0.2 m までは自分の手が当たったくらい）。</summary>
    private const float DishNudge = 0.2f;
    private const float DishRuin = 0.3f;

    /// <summary>座面が受ける重さ（体重に対する割合）をならす時間 [s] と、これより軽ければ腰は座面の外（座っている客は 0.5 より多くを座面に預ける）。</summary>
    private const float SeatLostSeconds = 0.5f;
    private const float SeatLost = 0.1f;

    /// <summary>1 回手を出すと残る腹立ちの割合（気が済む）。</summary>
    private const float AfterAct = 0.4f;

    /// <summary>突き飛ばし: 手を胸に引く・突き出す・戻す時間 [s] と、始める距離・突き抜ける先 [腕の長さ倍]・次までの間 [s]。</summary>
    private const float ShoveCockSeconds = 0.16f;
    private const float ShoveDriveSeconds = 0.2f;
    private const float ShoveRecoverSeconds = 0.3f;
    private const float ShoveReach = 1f; // その場から届く距離。踏み込む体の 1.35 では、踏み込めない今の体の手が 0.3 m 手前で空を切った（CrowdProbe.RestaurantCrowd_ShoveReach）
    private const float ShoveThrough = 0.35f;
    private const float ShoveRest = 0.9f;

    /// <summary>止めに入る: 掴むまでに諦める時間・掴んで引く時間・次までの間 [s]（間が 2 s だと 2 人の店員で 30 秒に 15 秒掴み続け、選手どうしの当たりが 25 → 18 に減った）。</summary>
    private const float PullReachSeconds = 6f; // 約 0.5 m/s の体で 3 m 先まで
    private const float PullHoldSeconds = 1.2f;
    private const float PullRest = 6f;

    /// <summary>物を投げたくなる速さ [1/s] = この値 × 腹立ち。1 まで溜まると取りに行く。</summary>
    private const float ItchGrudge = 0.5f;

    /// <summary>物を取りに行く距離の上限 [m]・諦める時間 [s]・飛んでいる物に手を出さない速さ [m/s]。</summary>
    private const float FetchRange = 2.5f;
    private const float FetchSeconds = 6f;
    private const float FetchMaxSpeed = 1f;

    /// <summary>向き直る速さ [rad/s]（人が歩きながら振り返る速さ: 180° に 1.4 秒ほど）と、歩き出し・止まりの加減速 [m/s²]。一瞬で向き・速さを変える指令は、足で立つ体を転ばせる。</summary>
    private const float TurnRate = 2.3f;
    private const float StrideAccel = 1.2f;

    /// <summary>1 口の間 [s] と、その中で手が皿にいる・口へ運ぶ・口にいる割合（残りで皿へ戻る）。</summary>
    private const float BiteSeconds = 3.4f;
    private const float BiteScoop = 0.42f;
    private const float BiteLift = 0.18f;
    private const float BiteChew = 0.14f;

    /// <summary>すくう拳の、皿からの高さ [m]（拳の半分より高く: 皿を押しのけない）と、自分の皿を探す所の、肩からの前の距離 [腕の長さ倍]。</summary>
    private const float OverDish = 0.1f;
    private const float PlateReach = 0.72f;

    /// <summary>何も持たない人の立ち方: 足をほぼ横に並べる（ボクサーの構えでない）。</summary>
    private static readonly FootStance Upright = new(0.06f, 0.3f, 8f, -8f);

    private readonly VenueExtra _role;
    private readonly Vector2[] _path;
    private readonly float _walkSpeed;
    private readonly GroundGrab _grab = new();
    private readonly PropHandling _props;
    private readonly GunBot? _gunner;
    private readonly float _phase;
    private int _next;
    private int _direction = 1;
    private Vector3 _facing;
    private float _time;
    private float _dt;
    private Vector3 _stride;
    private float _hurt;
    private bool _carrying;
    private float _itch;
    private float _jostle;
    private int _jostler = -1;
    private float _dishJostle;
    private int _dishJostler = -1;
    private int _offender = -1;
    private float _blame;
    private float _bumpFelt;
    private bool _stood = true;
    private Vector3? _dish;
    private Vector3 _dishHome;
    private float _ruined;
    private bool _seated;
    private float _borne = 1f;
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
        _seated = role.Seat is not null;
        var tuning = body ?? CrowdBody.For(FighterTuning.Default);
        _walkSpeed = tuning.WalkSpeed;
        _props = new PropHandling(tuning);
        if (role.Weapon is { } weapon)
        {
            _gunner = new GunBot(WeaponCatalog.Textbook(FirearmCatalog.Find(weapon)!.Kind).Gun ?? new GunStyle(), seed: 0);
        }

        _phase = (role.Start[0] * 1.7f) + (role.Start[2] * 2.3f); // 隣の人と口へ運ぶ手がそろわないように（種は使わない）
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

    /// <summary>席に掛けているか（客。危害を受けて席を立つか、椅子から落ちるまで）。</summary>
    public bool Seated => _seated;

    /// <summary>危害を加えた選手へ寄っていく気持ち（0..1）: 腹立ち − 怖さ。</summary>
    public float Boldness => Math.Clamp(Grudge - Fear, 0f, 1f);

    /// <summary>手を出そうとしている選手の番号（<see cref="CrowdSense.Fighters"/> の並び。−1 はいない）。掴みの手の感覚はこの人への物を渡してもらう。</summary>
    public int Target => _target;

    /// <summary>片手で持てる物の見え方（<see cref="CrowdSense.Prop"/>）が要るか。探すのは物の数に比例して重いので、要るときだけ渡してもらう。</summary>
    public bool WantsProp => Act is CrowdAct.Fetch or CrowdAct.Throw || Itching;

    /// <summary>危害を加えた選手の番号（−1 はいない）。</summary>
    public int Offender => _offender;

    /// <summary>連れが受けた危害を、自分が受けたのと同じに怒る（怖さはうつらない）。</summary>
    internal void Side(CrowdMind partner)
    {
        if (partner._felt > 0f && partner._offender >= 0)
        {
            Blame(partner._felt, partner._offender);
            Grudge = Math.Clamp(Grudge + (_role.Temper * partner._felt), 0f, 1f);
        }
    }

    /// <summary>この歩に受けた危害（0..1）。</summary>
    private float _felt;

    /// <summary>撃った数（調べもの・テスト用）。</summary>
    public int Shots { get; private set; }

    /// <summary>突き飛ばした回数・掴んだ回数・投げた回数（調べもの・テスト用）。</summary>
    public int Shoves { get; private set; }

    /// <inheritdoc cref="Shoves"/>
    public int Pulls { get; private set; }

    /// <inheritdoc cref="Shoves"/>
    public int Throws { get; private set; }

    private bool IsWaiter => _role.Role == VenueExtra.Waiter;

    private bool Itching => !IsWaiter && !_seated && _itch >= 1f && _rest <= 0f && Boldness > ActBoldness;

    /// <summary>1 歩の指令。</summary>
    public FighterCommand Read(in CrowdSense sense, float dt)
    {
        _time += dt;
        _dt = dt;
        Feel(sense, dt);
        var command = Decide(sense, dt);
        _carrying &= !(command.Left.LetGo || command.Right.LetGo); // 自分で放した物は、落とされたのではない
        return command;
    }

    private FighterCommand Decide(in CrowdSense sense, float dt)
    {
        if (!sense.Standing)
        {
            End(0f);
            _seated = false; // 椅子から落ちたら、起きても席には戻らない（椅子は倒れている）
            _stride = Vector3.Zero;
            return Fallen(sense);
        }

        _seated &= Boldness <= ActBoldness && Fear <= ActBoldness;
        if (_seated)
        {
            // 押されて腰が座面から外れたら、そこで食べ続けずに立つ（外れたまま席の目標を出し続けると、床に片膝をついて宙で食べていた）。
            _borne += (sense.SeatLoad - _borne) * (1f - MathF.Exp(-dt / SeatLostSeconds));
            _seated = _borne > SeatLost;
        }

        if (Act == CrowdAct.Station && !_seated && !sense.Rising)
        {
            Choose(sense);
        }

        _actClock += dt;
        if (sense.Rising && !_seated)
        {
            return StandUp(sense);
        }

        return Act switch
        {
            CrowdAct.Shove => Shove(sense),
            CrowdAct.PullApart => PullApart(sense, dt),
            CrowdAct.Fetch => Fetch(sense, dt),
            CrowdAct.Throw => Throw(sense, dt),
            CrowdAct.Shoot => Shoot(sense, dt),
            _ => _seated ? Eat(sense) : Station(sense),
        };
    }

    /// <summary>気持ちを 1 歩進める: 選手から受けた危害で上がり、時間で冷める。危害でないこと（場の騒ぎ・ひとりでに転んだ）では上がらない。</summary>
    private void Feel(in CrowdSense sense, float dt)
    {
        var near = Nearest(sense);
        if (near >= 0)
        {
            var touching = Touching(sense.Fighters[near] - sense.SelfCenter);
            _jostle *= MathF.Exp(-dt / JostleSeconds);
            if (touching >= _jostle)
            {
                (_jostle, _jostler) = (touching, near);
            }
        }

        _blame *= MathF.Exp(-dt / GrudgeSeconds);

        // 殴られた。
        var sting = 1f - MathF.Exp(-MathF.Max(0f, sense.Hurt - _hurt) / PainScale);
        _hurt = sense.Hurt;
        Blame(sting, sense.HurtBy);

        // ぶつかられて転んだ・運ぶ物を落とした（近くに選手がいなければ、自分の不始末）。
        var harm = (_stood && !sense.Standing ? _jostle : 0f) + (_carrying && !sense.Holding ? _jostle : 0f);
        _stood = sense.Standing;
        _carrying = IsWaiter && sense.Holding;
        Blame(harm, _jostler);

        // 体当たりされた（転ばなくても、強ければ。同じ体当たりは 1 度だけ感じる）。
        var bump = 1f - MathF.Exp(-(sense.Bump * sense.Bump) / (BumpScale * BumpScale));
        _bumpFelt *= MathF.Exp(-dt / JostleSeconds);
        var bumped = MathF.Max(0f, bump - _bumpFelt);
        _bumpFelt += bumped;
        Blame(bumped, sense.BumpBy);
        harm += bumped;

        // 自分の皿を払い落とされた（皿のそばにいた選手のせい。ほかの人が動かした・遠くから物が飛んできたのは、誰のせいとも分からない）。
        _dishJostle *= MathF.Exp(-dt / JostleSeconds);
        for (var i = 0; _dish is { } mine && i < sense.Fighters.Count; i++)
        {
            var touching = Touching(sense.Fighters[i] - mine);
            if (touching > 0f && touching >= _dishJostle)
            {
                (_dishJostle, _dishJostler) = (touching, i);
            }
        }

        var ruined = MathF.Max(_ruined, DishMoved(sense));
        var spilt = (ruined - _ruined) * _dishJostle;
        Blame(spilt, _dishJostler);
        harm += spilt;
        _ruined = ruined;

        var felt = Math.Clamp(sting + harm, 0f, 1f);
        _felt = felt;
        var temper = _role.Temper;
        Grudge = Math.Clamp((Grudge * MathF.Exp(-dt / GrudgeSeconds)) + (temper * felt), 0f, 1f);
        Fear = Math.Clamp((Fear * MathF.Exp(-dt / FearSeconds)) + ((1f - temper) * felt), 0f, 1f);
        _itch = MathF.Min(1f, _itch + (ItchGrudge * Boldness * dt));
        _rest = MathF.Max(0f, _rest - dt);
    }

    /// <summary>選手の胸までの水平のずれから、体か手が触れている度合い（1 = 触れる近さ、0 = 届かない）。</summary>
    private static float Touching(Vector3 offset) => Math.Clamp((JostleFar - Flat(offset).Length()) / (JostleFar - JostleNear), 0f, 1f);

    /// <summary>危害を誰のせいにするか: いちばん大きな危害（時間で薄れる）を加えた人。後から別の選手の肩が触れたくらいでは、恨む相手は変わらない。</summary>
    private void Blame(float harm, int by)
    {
        if (harm <= 0f || by < 0)
        {
            return;
        }

        if (by == _offender)
        {
            _blame += harm;
        }
        else if (harm >= _blame)
        {
            (_offender, _blame) = (by, harm);
        }
    }

    /// <summary>掛けている客の皿が動いた度合い（0 = もとの所か、手が当たったくらい・1 = 台無し）。自分の皿は、始めにいちばん近い皿。</summary>
    private float DishMoved(in CrowdSense sense)
    {
        if (!_seated || sense.Dishes is not { Count: > 0 } dishes)
        {
            return 0f;
        }

        // 皿の並びは割れると変わりうるので、番号でなく前の歩の位置にいちばん近い物を追う。
        var last = _dish ?? (sense.SelfCenter + (_facing * sense.ArmReach * PlateReach));
        var now = dishes[0];
        for (var i = 1; i < dishes.Count; i++)
        {
            now = (dishes[i] - last).LengthSquared() < (now - last).LengthSquared() ? dishes[i] : now;
        }

        _dishHome = _dish is null ? now : _dishHome;
        _dish = now;
        return Math.Clamp(((now - _dishHome).Length() - DishNudge) / DishRuin, 0f, 1f);
    }

    /// <summary>危害を加えた選手に手を出すかを決める（気持ち・手の届く距離・手に取れる物）。危害を受けていなければ何もしない。</summary>
    private void Choose(in CrowdSense sense)
    {
        if (_rest > 0f || Boldness <= ActBoldness || _offender < 0 || _offender >= sense.Fighters.Count || !Up(sense, _offender))
        {
            return;
        }

        var distance = Flat(sense.Fighters[_offender] - sense.Self.Origin).Length();
        if (Armed(sense) is not null)
        {
            Begin(CrowdAct.Shoot, _offender);
            _burst = 0;
        }
        else if (IsWaiter)
        {
            Begin(CrowdAct.PullApart, _offender);
            _grab.Reset();
            _gripped = false;
        }
        else if (distance < ShoveReach * sense.ArmReach)
        {
            Begin(CrowdAct.Shove, _offender);
            Shoves++;
        }
        else if (Itching && sense.Prop is { Held: false } prop && Flat(prop.Grip - sense.Self.Origin).Length() < FetchRange && prop.Velocity.Length() < FetchMaxSpeed)
        {
            Begin(CrowdAct.Fetch, _offender);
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
    /// 倒れている: 握りを開き、手は床へつく低い所へ。起き上がるまで歩こうとしない（道の続きは立ってから。床で歩き出すと、起きかけの腰が足の外へ流れてまた倒れ、
    /// 立っている時間が 33 → 23 % に減った）。
    /// </summary>
    private FighterCommand Fallen(in CrowdSense sense)
    {
        var low = new Vector3(0.25f, -0.55f, 0.35f) * sense.ArmReach;
        if (Armed(sense) is not null)
        {
            // 銃は倒れても放さない。
            return new FighterCommand(Vector3.Zero, _facing, new HandCommand(low, false), new HandCommand(low with { X = -low.X }, true));
        }

        return new FighterCommand(Vector3.Zero, _facing, new HandCommand(low, false, LetGo: sense.Holding), new HandCommand(low with { X = -low.X }, false, LetGo: sense.Holding));
    }

    /// <summary>
    /// 席で食べる: 腰は座面へ（<see cref="FighterCommand.Seat"/>）、左手は机の縁、右手は皿と口の間を行き来し、顔は戦いの方へ向ける（何口かに 1 度、すくう間だけ皿を見る）。
    /// 手の目標の経路だけで、食べ物・道具は持たない（docs/DEBT.md「会場の NPC と店の物」）。
    /// </summary>
    private FighterCommand Eat(in CrowdSense sense)
    {
        var bites = (_time / BiteSeconds) + _phase;
        var bite = bites - MathF.Floor(bites);
        var lifted = bite < BiteScoop ? 0f
            : bite < BiteScoop + BiteLift ? Smooth((bite - BiteScoop) / BiteLift)
            : bite < BiteScoop + BiteLift + BiteChew ? 1f
            : 1f - Smooth((bite - BiteScoop - BiteLift - BiteChew) / (1f - BiteScoop - BiteLift - BiteChew));
        var reach = sense.ArmReach;
        // すくう間は、皿の上で手を小さく動かす。
        var stir = lifted > 0f ? 0f : 0.025f * MathF.Sin(MathF.Tau * 3f * bite / BiteScoop);
        var dish = _dish is null ? new Vector3(0f, -0.35f, PlateReach * reach) : sense.Self.WorldToLocal(_dishHome);
        var plate = dish + new Vector3(stir, OverDish, -0.04f);
        var mouth = new Vector3(-0.05f, 0.1f, 0.3f * reach);
        var hand = Vector3.Lerp(plate, mouth, lifted) + new Vector3(-0.04f * MathF.Sin(MathF.PI * lifted), 0f, 0f);
        var rest = new Vector3(0.24f, dish.Y + (0.5f * OverDish), dish.Z - 0.08f);
        var glance = lifted <= 0f && (int)MathF.Floor(bites) % 3 == 0;
        var gaze = glance || sense.Fighters.Count == 0 ? sense.Self.LocalToWorld(dish) : Center(sense.Fighters) + new Vector3(0f, 0.2f, 0f);
        if (Armed(sense) is not null)
        {
            // 拳銃を握った右手は、寝かせて皿の横の卓の上に置いたまま。食べるのは左手。
            var gun = new HandCommand(new Vector3(-0.2f, dish.Y + GunOverTable, dish.Z - 0.1f), true, Orientation: GunHandling.Pointing(Vector3.Normalize(new Vector3(0.25f, 0f, 1f)), default, GunLaid));
            return new FighterCommand(Vector3.Zero, _facing, new HandCommand(hand with { X = -hand.X }, false), gun,
                HeadOffset: new Vector3(0f, 0f, 0.06f + (0.03f * lifted)), Stance: Upright, Seat: _role.Seat, Gaze: gaze);
        }

        // 口へ運ぶ間は、皿の上へ少しかがむ。
        return new FighterCommand(Vector3.Zero, _facing, new HandCommand(rest, false), new HandCommand(hand, false),
            HeadOffset: new Vector3(0f, 0f, 0.06f + (0.03f * lifted)), Stance: Upright, Seat: _role.Seat, Gaze: gaze);
    }

    /// <summary>卓に置いた銃を握る所の、皿からの高さ [m]（銃の厚みの半分と手の甲）と、寝かせる角度 [rad]。</summary>
    private const float GunOverTable = 0.09f;
    private const float GunLaid = 1.2f;

    /// <summary>銃を握っている人の、銃と的の見え方（失えば null: 素手の客と同じことをする）。</summary>
    private FighterSense? Armed(in CrowdSense sense) => _gunner is not null && sense.Gun is { SelfFirearm: not null } gun ? gun : null;

    /// <summary>銃口を下げて持つ（席を立つ間・気が済んだ後）。</summary>
    private FighterCommand Lowered(in FighterSense gun, Vector3 move) =>
        _gunner!.Handling.Drive(gun, gun.SelfFirearm!.Value, new GunIntent(null, false, false), move, _facing, _dt) with { Stance = Upright };

    /// <summary>
    /// 危害を加えた選手を、その場で狙って撃つ: 銃のボットと同じ実行部（<see cref="GunBot"/>: 狙い・引き金・跳ねの戻し・込め直し・近い相手は銃で押し返す）。足は席と卓の間から動かない。
    /// 射線に連れや店の人・もう 1 人の選手がいる間は引き金を引かない。<see cref="ShotsToSettle"/> 発ごとに気が済み、相手が倒れればやめる。
    /// </summary>
    private FighterCommand Shoot(in CrowdSense sense, float dt)
    {
        if (Armed(sense) is not { } gun || Boldness <= ActBoldness || !Up(sense, _target))
        {
            End(0f);
            return Station(sense);
        }

        var firearm = gun.SelfFirearm!.Value;
        var held = firearm.Rounds + (firearm.Chambered && !firearm.Spent ? 1 : 0);
        if (held < _loaded)
        {
            Shots++;
            if (++_burst % ShotsToSettle == 0)
            {
                Grudge *= AfterAct;
            }
        }

        _loaded = held;
        Face(sense.Fighters[_target] - sense.Self.Origin);
        var command = _gunner!.Read(gun, dt);
        var muzzle = firearm.At(firearm.Spec.Muzzle);
        var fire = command.Firearm is { } f && OthersClear(sense, muzzle, _target) ? f : (command.Firearm ?? default) with { Trigger = 0f };
        return command with { MoveWorld = Vector3.Zero, FaceDirection = _facing, Firearm = fire, Stance = Upright, Gaze = sense.Fighters[_target] };
    }

    /// <summary>銃口から的（選手の番号 <paramref name="target"/>）までの線の近く（<see cref="PersonWidth"/>）に、店の人も、ほかの選手もいないか。</summary>
    internal static bool OthersClear(in CrowdSense sense, Vector3 from, int target)
    {
        var way = sense.Fighters[target] - from;
        for (var i = 0; i < sense.Others.Count; i++)
        {
            if (InTheWay(sense.Others[i] - from, way))
            {
                return false;
            }
        }

        for (var i = 0; i < sense.Fighters.Count; i++)
        {
            if (i != target && InTheWay(sense.Fighters[i] - from, way))
            {
                return false;
            }
        }

        return true;
    }

    private static bool InTheWay(Vector3 person, Vector3 way)
    {
        var length = way.Length();
        var along = length > 1e-3f ? Vector3.Dot(person, way) / length : 0f;
        return along > 0f && along < length && Flat(person - (way * (along / length))).Length() < PersonWidth;
    }

    /// <summary>射線から人の中心までの、撃たない近さ [m]（肩幅の半分と、散らばり）。</summary>
    private const float PersonWidth = 0.35f;

    /// <summary>この数だけ撃つと気が済む（腹立ちが <see cref="AfterAct"/> 倍）。</summary>
    private const int ShotsToSettle = 3;

    private int _burst;
    private int _loaded;

    private static float Smooth(float t) => t * t * (3f - (2f * t));

    /// <summary>席を立つ: 足を置いたまま、お辞儀をして重心を足の上へ運ぶ（腰を上げるのは体: <c>Fighter.Seat.cs</c>）。向きは立ってから変える。</summary>
    private FighterCommand StandUp(in CrowdSense sense)
    {
        var watch = _offender >= 0 && _offender < sense.Fighters.Count ? sense.Fighters[_offender] : (Vector3?)null;
        if (Armed(sense) is { } gun)
        {
            return Lowered(gun, Vector3.Zero) with { HeadOffset = new Vector3(0f, -0.05f, Bow), Gaze = watch };
        }

        var (left, right) = ArmsDown(sense);
        return new FighterCommand(Vector3.Zero, _facing, left, right, HeadOffset: new Vector3(0f, -0.05f, Bow), Stance: Upright,
            Gaze: watch);
    }

    /// <summary>立ち上がるときに頭を前へ出す距離 [m]（人は鼻がつま先の上に来るまで前へ倒れてから立つ）。</summary>
    private const float Bow = 0.25f;

    /// <summary>自分の場所の目標（店員は道、立っている客はその場。怖ければ選手から離れる）と、危害を加えた選手へ寄る目標を、気持ちの割合で混ぜて歩く。</summary>
    private FighterCommand Station(in CrowdSense sense)
    {
        var carrying = IsWaiter && sense.Holding;
        var target = _offender >= 0 && _offender < sense.Fighters.Count ? _offender : -1;
        var bold = target < 0 || !Up(sense, target) ? 0f : Boldness;
        var toward = target < 0 ? Vector3.Zero : Flat(sense.Fighters[target] - sense.SelfCenter);
        toward = toward.LengthSquared() > 1e-6f ? Vector3.Normalize(toward) * _role.Pace : Vector3.Zero;
        var place = Around(IsWaiter ? RouteMove(sense) : -toward * Fear, sense, avoidFighters: true);
        var walk = ((1f - bold) * place) + (bold * Around(toward, sense, avoidFighters: false));
        // 近づいてくる人からよけるのは、立っている人だけ（店員は運びながらよける。食べている客は席を動かない）。
        var flee = Flee(sense) * (1f - bold);
        Face(IsWaiter && bold <= 0f ? walk : target >= 0 ? sense.Fighters[target] - sense.SelfCenter : TowardFight(sense));
        if (IsWaiter)
        {
            // 向き直ってから歩く: 行きたい向きと体の向きがそろった分だけ進む。
            walk = walk.LengthSquared() > 1e-8f ? walk * MathF.Max(0f, Vector3.Dot(_facing, Vector3.Normalize(walk))) : walk;
        }

        var change = walk - _stride;
        var most = StrideAccel * _dt;
        _stride += change.Length() > most ? Vector3.Normalize(change) * most : change;
        var total = (_stride + Apart(sense) + flee) / _walkSpeed;
        if (Armed(sense) is { } gun)
        {
            return Lowered(gun, Clamp(total)) with { Gaze = sense.Fighters.Count == 0 ? null : Center(sense.Fighters) };
        }

        var (left, right) = carrying ? CarryTray() : ArmsDown(sense);
        return new FighterCommand(Clamp(total), _facing, left, right, Stance: Upright, Gaze: IsWaiter || sense.Fighters.Count == 0 ? null : Center(sense.Fighters) + new Vector3(0f, 0.2f, 0f));
    }

    /// <summary>
    /// 危害を加えた選手を両手で突き飛ばす: 手を胸へ引き、体のバネを手へ移しながら相手の胸の向こうまで突き出し、踏み込む。相手が動くかは当たる腕の質量と速さから。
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
            return Station(sense); // 握りの指令を出さない = 手を放す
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
            Begin(CrowdAct.Throw, _target);
            _props.Reset();
            return Throw(sense, dt);
        }

        if (sense.Prop is not { } prop || _actClock > FetchSeconds || Flat(prop.Grip - sense.Self.Origin).Length() > FetchRange)
        {
            _itch = 0.5f; // 諦めて、しばらくしてからまた
            End(ShoveRest);
            return Station(sense);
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
            return Station(sense);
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
    private static (HandCommand Left, HandCommand Right) CarryTray()
    {
        var tray = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI);
        var hold = new Vector3(0.15f, -0.3f, 0.3f);
        return (new HandCommand(hold, true, Orientation: tray), new HandCommand(hold with { X = -hold.X }, true, Orientation: tray));
    }

    /// <summary>腕を下ろして体の前で軽く構える。投げそこねて手に残った物は放す。</summary>
    private static (HandCommand Left, HandCommand Right) ArmsDown(in CrowdSense sense)
    {
        var rest = new Vector3(0.18f, -0.45f, 0.2f) * sense.ArmReach;
        return (new HandCommand(rest, false, LetGo: sense.Holding), new HandCommand(rest with { X = -rest.X }, false, LetGo: sense.Holding));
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
            var goal = MathF.Atan2(flat.X, flat.Z);
            var now = MathF.Atan2(_facing.X, _facing.Z);
            var yaw = now + Math.Clamp(MathF.IEEERemainder(goal - now, MathF.Tau), -TurnRate * _dt, TurnRate * _dt);
            _facing = new Vector3(MathF.Sin(yaw), 0f, MathF.Cos(yaw));
        }
    }

    private static Vector3 Flat(Vector3 v) => v with { Y = 0f };

    private static Vector3 Clamp(Vector3 v) => v.LengthSquared() > 1f ? Vector3.Normalize(v) : v;
}

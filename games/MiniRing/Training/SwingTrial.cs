using System.Numerics;
using MiniRing.Bots;
using MiniRing.Motion;
using MiniRing.Weapons;

namespace MiniRing.Training;

/// <summary>試し切りの相手。</summary>
public enum SwingOpponent
{
    /// <summary>同じ武器を中段に構えて動かない（<see cref="GuardHold"/>）。</summary>
    Guard,

    /// <summary>素手で腕を下げて立つ。</summary>
    Bare,

    /// <summary>同じ武器を持ち、打たずに受ける・かわす（武器の教科書の守り）。</summary>
    Defend,

    /// <summary>中段から面を振りかぶって打ってくる。打ち手は待ち、振りかぶりを読んで先に着くなら打つ（出ばな。<see cref="SwordDefense.Preempt"/>）。</summary>
    Raise,

    /// <summary>竹の的 1 本（<see cref="BambooRow"/>。docs/TAMESHIGIRI.md）。</summary>
    Bamboo,
}

/// <summary>
/// 試し切り 1 回: 武器の型（技のファイル）を、試合のボットと同じ実行（<see cref="SwordsmanBot"/>、武器の教科書の値）で、技の間合いに立った相手へ 1 度だけ出す。
/// 同じ型・同じ相手・同じ種なら結果はビット単位で同じなので、型を直した前後の差はそのまま型の差になる。スタジオの技づくりとテストが同じ物を使う。
/// </summary>
public sealed class SwingTrial : IFighterControl
{
    /// <summary>竹のとき、本物の相手を的より後ろへ離す長さ [m]（振り抜いた刃が届かない）。</summary>
    private const float BehindBamboo = 1.6f;

    /// <summary>始めに、離れた所で構えて体が落ち着くのを待つ時間 [s]。</summary>
    private const float SettleSeconds = 0.8f;

    /// <summary>始めの間を、技の間合いよりどれだけ遠くするか [m]。構えた切っ先が振る前に相手を突かない広さ（近いと相手が下がって、技が届かなくなる）。</summary>
    private const float ApproachRoom = 0.8f;

    /// <summary>この時間 [s] たっても振り始めなければ諦める（間合いに立てない型）。</summary>
    private const float GiveUpSeconds = 8f;

    /// <summary>出ばなの余裕 [s]（<see cref="SwordDefense.Preempt"/>）: 読みより遅れて着く分を見込まず、着く時間が並べば出る。</summary>
    private const float PreemptSpare = 0f;

    private readonly SwordsmanBot _bot;
    private readonly IFighterControl _control;
    private readonly WeaponKind _weapon;
    private readonly WeaponStyle _style;
    private readonly MotionTechnique _technique;
    private float _time;
    private bool _struck;
    private volatile bool _done;
    private readonly List<(Vector3 Tip, float Speed)> _trail = [];
    private BoxingGame? _game;

    /// <param name="weapon">握る武器（型で動かす物）。</param>
    /// <param name="move">型（<c>kind: "flow"</c>）。</param>
    /// <param name="armReach">体の腕の長さ [m]。</param>
    /// <param name="opponent">相手。</param>
    /// <param name="standoff">技の間合いへ足す長さ [m]（正で遠くから。<see cref="StandoffOf"/>）。</param>
    public SwingTrial(WeaponKind weapon, MoveFile move, float armReach, SwingOpponent opponent, float standoff = 0f)
    {
        (_weapon, Opponent) = (weapon, opponent);
        _style = WeaponCatalog.Textbook(weapon);
        var motion = new MotionTechnique(move.Id, weapon, FormSwordsman.BuildFlow(weapon, move), 1.408f);
        _technique = motion with { Range = StrikeDrill.ReachOf(motion, armReach) + standoff };
        _bot = new SwordsmanBot([_technique], FormSwordsman.Guard(weapon), 1, SwordStance.Rate, rest: 1000f, exact: opponent != SwingOpponent.Raise, tuning: FighterTuning.Default,
            defense: opponent == SwingOpponent.Raise ? SwordDefense.None with { Preempt = PreemptSpare } : SwordDefense.None, bladeLength: FormSwordsman.BladeLength(weapon, armReach), spacing: FormSwordsman.Spacing(weapon), aim: _style.Aim)
        {
            Clearance = _style.Clearance,
            Pacing = _style.Pacing,
            Feet = _style.Feet,
            RearLength = FormSwordsman.RearLength(weapon, armReach),
            HoldFire = true,
            CounterOnly = opponent == SwingOpponent.Raise, // 自分からは打たず、出ばなだけを待つ
            Lunge = opponent == SwingOpponent.Raise ? _style.Lunge : null, // 出ばなは試合と同じ脚のバネの踏み込みで届かせる
        };
        _control = opponent != SwingOpponent.Bamboo ? _bot : new OpponentShifted(_bot, sense =>
        {
            var toward = sense.OpponentChest - sense.Self.Origin;
            toward.Y = 0f;
            return toward.LengthSquared() > 1e-8f ? -Vector3.Normalize(toward) * BehindBamboo : Vector3.Zero;
        });
    }

    public SwingOpponent Opponent { get; }

    /// <summary>
    /// 型ごとの間合いの直し [m]: 経路の長さだけから出した間合いは体が実際に届かせる距離より遠いので、武器の教科書が測って持つ差分（<c>Forms.&lt;型&gt;.Reach</c>）を足す。
    /// 教科書に無い型は 0。
    /// </summary>
    public static float StandoffOf(WeaponKind weapon, string form) => WeaponCatalog.Textbook(weapon).Forms?.GetValueOrDefault(form)?.Reach ?? 0f;

    /// <summary>この体格の腕の長さ [m]（体を 1 度作って測る。同じ体格は覚えておく）。</summary>
    public static float ArmReachOf(BodyBuild? build) => ArmReaches.GetOrAdd(build ?? BodyBuild.Standard, static b =>
    {
        using var game = new BoxingGame(corners: new BoxingCorners("腕の長さ", _ => new StandGuard(), _ => new StandGuard()) with { PlayerBody = b });
        return game.Player.ArmReach;
    });

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<BodyBuild, float> ArmReaches = new();

    /// <summary>始めの間 [m]。ここから試合と同じ足で技の間合いへ入って打つ。</summary>
    public float Gap => Math.Clamp(_technique.Range + ApproachRoom + (Opponent == SwingOpponent.Bamboo ? BehindBamboo : 0f), SwordTraining.MinGap, SwordTraining.Ring.Size - 1.127f);

    /// <summary>技の最中か。</summary>
    public bool Striking => _bot.Striking;

    /// <summary>振り終えたか（振り始められずに諦めたときも）。</summary>
    public bool Done => _done;

    /// <summary>振り終えてからの時間 [s]。</summary>
    public float SinceDone { get; private set; }

    /// <summary>振っている間に刃先が実際に通った点（物理の座標）と、その速さ [m/s]。</summary>
    public IReadOnlyList<(Vector3 Tip, float Speed)> Trail
    {
        get { lock (_trail) { return [.. _trail]; } }
    }

    /// <summary>測り（<see cref="Bind"/> の後）。</summary>
    public SwingMeter? Meter { get; private set; }

    /// <summary>竹の的（竹が相手のとき、振り始めた歩から）。</summary>
    public BambooRow? Bamboo { get; private set; }

    /// <summary>竹の様子（竹が相手のとき）。</summary>
    public StalkState? Stalk { get; private set; }

    /// <summary>試し切りの試合の設定。赤が <paramref name="player"/>、相手は <paramref name="opponent"/>。体・顔は <paramref name="body"/> のまま。</summary>
    public static BoxingCorners Corners(BoxingCorners body, WeaponKind weapon, float gap, SwingOpponent opponent, IFighterControl player)
    {
        ArgumentNullException.ThrowIfNull(body);
        var armed = opponent is SwingOpponent.Guard or SwingOpponent.Defend or SwingOpponent.Raise;
        return body with
        {
            Player = _ => player,
            PlayerWeapon = weapon,
            PlayerTwoHanded = FormSwordsman.Handles(weapon),
            PlayerWear = HandWear.None,
            Cpu = seed => opponent switch
            {
                SwingOpponent.Guard => new GuardHold(weapon),
                SwingOpponent.Defend => Defender(weapon, seed),
                SwingOpponent.Raise => new RaisingOpponent(weapon),
                _ => new StandGuard(GuardPosture.Defenseless),
            },
            CpuWeapon = armed ? weapon : null,
            CpuTwoHanded = armed && FormSwordsman.Handles(weapon),
            CpuWear = HandWear.None,
            CpuStyleJson = null,
            RedBotStyle = null,
            UseWeaponBots = false,
            Referee = false,
            BreakActions = false,
            Ring = SwordTraining.Ring with { StartGap = gap },
        };
    }

    private static SwordsmanBot Defender(WeaponKind weapon, int seed)
    {
        var style = WeaponCatalog.Textbook(weapon);
        var arm = FlowForms.BaseArmReach;
        return new SwordsmanBot(FormSwordsman.Techniques(weapon, arm), FormSwordsman.Guard(weapon), seed, SwordStance.Rate, tuning: FighterTuning.Default, defense: style.Defense,
            bladeLength: FormSwordsman.BladeLength(weapon, arm), spacing: FormSwordsman.Spacing(weapon), aim: style.Aim)
        {
            Passive = true,
            Stance = style.Stance,
            RaisedStance = style.RaisedStance,
            Feet = style.Feet,
        };
    }

    /// <summary>世界を結ぶ（測りの相手）。<paramref name="rules"/> は一本の線（null なら撲刀）。</summary>
    public void Bind(BoxingGame game, PointRules? rules = null)
    {
        ArgumentNullException.ThrowIfNull(game);
        _game = game;
        Meter = new SwingMeter(game, game.Player, game.Cpu, _weapon, rules ?? PointRules.Bokuto);
    }

    public FighterCommand Read(in FighterSense sense, float dt)
    {
        _time += dt;
        var settling = _time < SettleSeconds;
        _bot.HoldFire = settling;
        if (settling) { _bot.HoldThisFrame(); }
        var command = _control.Read(sense, dt);
        return settling || (Opponent == SwingOpponent.Raise && !Striking) ? command with { MoveWorld = Vector3.Zero } : command;
    }

    /// <summary>世界を 1 歩進めるたびに呼ぶ。</summary>
    public void Observe(float dt)
    {
        if (_game is not { } game)
        {
            return;
        }

        if (Striking && !_struck)
        {
            _struck = true;
            if (Opponent == SwingOpponent.Bamboo)
            {
                // 竹は振り始める歩に立てる（構えへ動く間の刃が触れて折らない。TameshigiriLab と同じ）。
                var facing = game.Cpu.ChestPosition - game.Player.ChestPosition;
                facing.Y = 0f;
                facing = Vector3.Normalize(facing);
                Bamboo = BambooRow.Build(game, TameshigiriSpec.Standard with { Count = 1 }, game.Player.ChestPosition + (facing * _technique.Range), facing);
            }
        }

        if (Striking && game.WeaponOf(game.Player) is { } held)
        {
            var state = game.World.GetState(held.Body.BodyId);
            var arm = Vector3.Transform(Weapon.TipOf(_weapon), state.Orientation);
            lock (_trail)
            {
                _trail.Add((state.Position + arm, (state.LinearVelocity + Vector3.Cross(state.AngularVelocity, arm)).Length()));
            }
        }

        SinceDone = _done ? SinceDone + dt : 0f;
        Meter?.Observe(Striking, dt);
        Stalk = Bamboo?.Observe(_time)[0];
        _done = _done || (_struck && !Striking) || (!_struck && _time > GiveUpSeconds);
    }

    /// <summary>窓を使わずに 1 回出して結果を返す（振れなければ null）。</summary>
    public static (SwingOutcome? Result, StalkState? Bamboo) Run(BoxingCorners body, WeaponKind weapon, MoveFile move, SwingOpponent opponent, float standoff = 0f, int seed = 1)
    {
        const float dt = 1f / 240f;
        var trial = new SwingTrial(weapon, move, ArmReachOf(body.PlayerBody), opponent, standoff);
        using var game = new BoxingGame(seed: seed, corners: Corners(body, weapon, trial.Gap, opponent, trial));
        trial.Bind(game);
        while (!trial.Done)
        {
            game.Step(default, dt);
            trial.Observe(dt);
        }

        for (var i = 0; i < 180 && trial.Bamboo is not null; i++) // 斬られた竹の先が落ちるまで
        {
            game.Step(default, dt);
            trial.Observe(dt);
        }

        return (trial.Meter!.Last, trial.Stalk);
    }
}

using System.Numerics;
using MiniRing.Bots;

namespace MiniRing.Training;

/// <summary>練習で打つ物: サンドバッグか、トレーナーの持つミット。</summary>
public enum DrillTarget
{
    Bag,
    Mitts,
}

/// <summary>袋打ちの 1 区切り: この型（<see cref="Combo.All"/> の名前）だけを <paramref name="Seconds"/> 秒打つ。</summary>
public sealed record BagRound(string Combo, float Seconds)
{
    /// <summary>
    /// ふつうの 1 セット: ジャブ・ストレート・左右のフック・左右のアッパーを順に、最後にワンツー。どの区切りも左右の手が 1 つの技ずつ
    /// （手から技が 1 つに決まるので、袋に入った力積を技へ割り振れる: <see cref="BagWorkControl.TechniqueOf(int, Hand)"/>）。
    /// </summary>
    public static IReadOnlyList<BagRound> Standard(float secondsEach) =>
    [
        new("1", secondsEach), new("2", secondsEach), new("3", secondsEach), new("4", secondsEach),
        new("5", secondsEach), new("6", secondsEach), new("1-2", secondsEach),
    ];

    /// <summary>単発の型の名前（練習の一歩で 1 つの技だけを測る区切り）。</summary>
    public static string ComboOf(Technique technique) => technique switch
    {
        Technique.Jab => "1",
        Technique.Cross => "2",
        Technique.LeadHook => "3",
        Technique.RearHook => "4",
        Technique.LeadUppercut => "5",
        Technique.RearUppercut => "6",
        Technique.BodyJab => "1b",
        Technique.BodyCross => "2b",
        Technique.LeadBodyHook => "3b",
        Technique.RearBodyHook => "4b",
        _ => throw new ArgumentOutOfRangeException(nameof(technique), technique, "袋打ちで単発に打つ技ではありません。"),
    };
}

/// <summary>
/// サンドバッグを打つ入力元（docs/plans/BOXER_TRAINING_PLAN.md §1.2）。中身は試合と同じ <see cref="BoxerBot"/>（技の選び・経路・足の運びは試合と同じ実行部）で、
/// 違いは 2 つだけ: (1) 知覚: 練習の場面の袋（<see cref="FighterSense.Bag"/>）を「打つ相手」として見せる（相手の頭・胸 = 自分の頭・胸の高さの袋の点、相手の拳は袋と一緒に動くだけ = 守らない）。
/// (2) 型: 区切り（<see cref="BagRound"/>）ごとに、コンビネーションの重みをその型だけにしたスタイルのボットへ替える。体の強さ・技の値はスタイルのまま（入力の側だけ）。
/// 袋が無い場面では、そのまま中のボットに渡す。
/// </summary>
public sealed class BagWorkControl : IFighterControl
{
    private readonly BotStyle _style;
    private readonly IReadOnlyList<BagRound> _schedule;
    private readonly int _seed;
    private readonly BoxerBot?[] _bots;
    private float _clock;

    private readonly DrillTarget _target;

    public BagWorkControl(BotStyle style, IReadOnlyList<BagRound> schedule, int seed, DrillTarget target = DrillTarget.Bag)
    {
        _target = target;
        ArgumentNullException.ThrowIfNull(style);
        ArgumentNullException.ThrowIfNull(schedule);
        if (schedule.Count == 0 || schedule.Any(r => r is null || !float.IsFinite(r.Seconds) || r.Seconds <= 0f))
        {
            throw new ArgumentException("区切りは 1 つ以上、どれも正の秒数にしてください。", nameof(schedule));
        }

        foreach (var round in schedule)
        {
            _ = Combo.Named(round.Combo); // 打ち間違いを先に知らせる
        }

        _style = style.Validated();
        _schedule = schedule;
        _seed = seed;
        _bots = new BoxerBot?[schedule.Count];
    }

    /// <summary>今の区切りの番号（予定の終わりを過ぎたら最後の区切り）。</summary>
    public int RoundIndex
    {
        get
        {
            var t = _clock;
            for (var i = 0; i < _schedule.Count; i++)
            {
                if (t < _schedule[i].Seconds)
                {
                    return i;
                }

                t -= _schedule[i].Seconds;
            }

            return _schedule.Count - 1;
        }
    }

    /// <summary>今の区切り。</summary>
    public BagRound Round => _schedule[RoundIndex];

    /// <summary>始めからの時間 [s]。</summary>
    public float Clock => _clock;

    /// <summary>予定の全体の長さ [s]。</summary>
    public float TotalSeconds => _schedule.Sum(r => r.Seconds);

    /// <summary>区切りごとのボット（まだ打っていない区切りは null）。手数を数えるため。</summary>
    public IReadOnlyList<BoxerBot?> Bots => _bots;

    /// <summary>練習するスタイル（区切りの型を入れる前の元）。</summary>
    public BotStyle Style => _style;

    /// <summary>区切り <paramref name="index"/> で手 <paramref name="hand"/> が打つ技（その型でその手が打つ最初の技。打たない手は null）。</summary>
    public Technique? TechniqueOf(int index, Hand hand)
    {
        foreach (var step in Combo.Named(_schedule[index].Combo).Steps)
        {
            if ((_style.Punches.Of(step).Lead ? _style.Lead : Opposite(_style.Lead)) == hand)
            {
                return step;
            }
        }

        return null;
    }

    /// <summary>今の区切りで手 <paramref name="hand"/> が打つ技。</summary>
    public Technique? TechniqueOf(Hand hand) => TechniqueOf(RoundIndex, hand);

    public FighterCommand Read(in FighterSense sense, float dt)
    {
        _clock += dt;
        var index = RoundIndex;
        var bot = _bots[index] ??= new BoxerBot(DrillStyle(_style, _schedule[index].Combo, defend: _target == DrillTarget.Mitts), unchecked(_seed + (index * 7919)));
        return _target switch
        {
            DrillTarget.Mitts => bot.Read(AsMitts(sense), dt),
            _ => sense.Bag is { } bag ? bot.Read(AsTarget(sense, bag), dt) : bot.Read(sense, dt),
        };
    }

    /// <summary>
    /// ミットを「打つ相手」として見せる知覚: 相手の頭 = トレーナーの両拳（ミット）の真ん中。ほかはトレーナーの本当の体（拳の動き出しも見える: 返しを守る）。
    /// ミットのそばの拳を「高い構え」と読む読み（<see cref="BotStyle.ReadGuard"/>）は <see cref="DrillStyle"/> で切る。
    /// </summary>
    public static FighterSense AsMitts(in FighterSense sense)
    {
        var left = sense.OpponentLeft.Position;
        var right = sense.OpponentRight.Position;
        return left == default || right == default ? sense : sense with { OpponentHead = (left + right) * 0.5f, OpponentTargets = null };
    }

    /// <summary>
    /// 袋打ちのスタイル: コンビネーションの重みをこの型だけにし、試合の相手がいて初めて意味のある判断（守る・打ち返す・組む・投げる・回り込む・打ち終えて下がる・弱った相手を詰める・戦略の層）を切る。
    /// 拳の技の値（<see cref="BotStyle.Punches"/>）・溜め・体を先に動かす時間・引き手・後ろ足の蹴り・構え・リズムは、その人の値のまま（練習で鍛えるのはここ）。
    /// </summary>
    /// <param name="style">練習する人のスタイル。</param>
    /// <param name="combo">この区切りの型（<see cref="Combo.All"/> の名前）。</param>
    /// <param name="defend">ミット打ち: 返しの拳を守る判断（その人の守りの率・守りの表）を残す。打ち返し（カウンター）は切る（点はミットに入れた拳と、かわしたかで測る）。</param>
    public static BotStyle DrillStyle(BotStyle style, string combo, bool defend = false)
    {
        ArgumentNullException.ThrowIfNull(style);
        _ = Combo.Named(combo);
        return (style with
        {
            Name = $"{style.Name}-{(defend ? "mitts" : "bag")}-{combo}",
            ComboWeights = new Dictionary<string, float> { [combo] = 1f },
            Attacks = true,
            DefenseRate = defend ? style.DefenseRate : 0f,
            ReadGuard = defend ? 0f : style.ReadGuard, // ミットのそばのトレーナーの拳を「高い構え」と読まない（袋には拳が無いので読みは働かない）
            CounterRate = 0f,
            ClinchRate = 0f,
            ThrowRate = 0f,
            StopJab = 0f,
            Circling = 0f,
            ExitAfterCombo = 0f,
            PivotAfterCombo = 0f,
            FinishTempo = 0f,
            FinishPress = 0f,
            FinishSpend = 0f,
            GamePlan = null,
        }).Validated();
    }

    /// <summary>
    /// 袋を「打つ相手」として見せる知覚: 頭 = 自分のあごの高さで自分の側を向いた袋の表面（試合の間合いは相手のあごの面まで測る: <c>ReachGap</c>）、
    /// 胸 = 自分の胸の高さで表面から <see cref="ChestDepth"/> 奥（胸を袋の軸にすると、袋が人の胴より太い分だけ近くへ詰めて押し込んだ）。
    /// 頭を人の頭の中心の深さ（表面から 0.1 m）へ下げる案は採らなかった: 知覚に頭は 1 点しか無く、間合いも同じ点まで測るので 0.1 m 近くに立ち、
    /// champion のフックは +25 % でもアッパー −35 %・ストレート −10〜15 %、swarmer は全部の技で −75 %（詰まって拳が伸びる前に当たる。計画 §3）。
    /// 袋には拳が無いので相手の拳は見せない（既定の値: 構えの読みは拳が見えないときと同じく読まない。袋の軸に拳を置くと「高い構え」と読み、ジャブ・ストレートを胴打ちへ替えうる: BoxerBot.AimAtGap）。
    /// 相手の体の形（打つ所の表・腕の長さ・体格）は持たない。
    /// </summary>
    public static FighterSense AsTarget(in FighterSense sense, BagSense bag)
    {
        var reach = sense.ArmReach;
        var head = sense.SelfHead != default ? sense.SelfHead : sense.Self.Origin + new Vector3(0f, 0.3f * reach, 0f);
        return sense with
        {
            OpponentHead = bag.SurfacePointAt(head.Y - (0.1f * reach), sense.Self.Origin),
            OpponentChest = Inside(bag, sense.Self.Origin.Y - (0.2f * reach), sense.Self.Origin, ChestDepth),
            OpponentAlive = true,
            OpponentLeft = default,
            OpponentRight = default,
            OpponentVelocity = bag.Velocity,
            OpponentBody = default,
            OpponentBlade = default,
            OpponentTargets = null,
            OpponentVision = null,
            OpponentArmReach = 0f,
            OpponentDowned = false,
            OpponentBuild = null,
            OpponentInjury = 0f,
            OpponentWinded = 0f,
            Grapple = null,
        };
    }

    private static Hand Opposite(Hand hand) => hand == Hand.Left ? Hand.Right : Hand.Left;

    /// <summary>人の胸の前の面から胸の中心までの深さ [m]（胴の奥行き約 24 cm の半分）。袋を相手として見せるとき、胸の点を袋の表面からこれだけ奥に置く。</summary>
    public const float ChestDepth = 0.12f;

    /// <summary>高さ <paramref name="y"/> で <paramref name="from"/> の側を向いた袋の表面から、軸へ向かって <paramref name="depth"/> 奥の点（軸を越えない）。</summary>
    private static Vector3 Inside(BagSense bag, float y, Vector3 from, float depth)
    {
        var front = bag.SurfacePointAt(y, from);
        var axis = bag.AxisPointAt(y);
        return front + ((axis - front) * MathF.Min(1f, depth / MathF.Max(bag.Radius, 1e-3f)));
    }
}

/// <summary>
/// 練習のトレーナー（袋の後ろで見守る）: 動かず、練習生の方を向き、構えを下げて立つ指令だけを出す（体はバネで追う。姿勢は書かない）。
/// </summary>
public sealed class CoachControl : IFighterControl
{
    /// <summary>構えを下げる量 [腕の長さ]（試合の休みの構えと同じくらい: <see cref="MatchRules.RestGuardDrop"/> の既定の向き）。</summary>
    private static readonly Vector3 Lowered = new(0f, -0.25f, -0.15f);

    public FighterCommand Read(in FighterSense sense, float dt)
    {
        var reach = sense.ArmReach;
        return new FighterCommand(Vector3.Zero, sense.OpponentChest - sense.Self.Origin,
            new HandCommand(AiControl.Guard(Hand.Left, reach) + (Lowered * reach), false),
            new HandCommand(AiControl.Guard(Hand.Right, reach) + (Lowered * reach), false));
    }
}

using MiniRing.Bots;

namespace MiniRing.Training;

/// <summary>袋打ちの 1 セットの結果: 袋に入った拳と、技ごとに打った本数（空振りを含む）。</summary>
public sealed record BagSetResult(IReadOnlyList<BagPunch> Punches, IReadOnlyDictionary<Technique, int> Thrown, float Seconds)
{
    /// <summary>技 <paramref name="technique"/> の袋に入った拳。</summary>
    public IEnumerable<BagPunch> Of(Technique technique) => Punches.Where(p => p.Technique == technique);

    /// <summary>打った本数あたりの袋のエネルギー [J]（空振りは 0、1 本が 2 度触れたら両方を足す: 威力と当てる上手さの両方）。打っていなければ 0。</summary>
    public float EnergyPerThrow(Technique technique)
    {
        var thrown = Thrown.GetValueOrDefault(technique);
        return thrown > 0 ? Of(technique).Sum(p => p.Energy) / thrown : 0f; // 1 本が袋に 2 度触れたら（跳ね返って触れ直す）、2 度目も打った 1 本の分に足す
    }

    /// <summary>当たった拳の 1 発の平均エネルギー [J]。</summary>
    public float EnergyPerHit(Technique technique) => Of(technique).Select(p => p.Energy).DefaultIfEmpty(0f).Average();

    /// <summary>当たった割合（袋に入った拳 ÷ 打った本数、1 で止める）。</summary>
    public float HitRate(Technique technique)
    {
        var thrown = Thrown.GetValueOrDefault(technique);
        return thrown > 0 ? MathF.Min(1f, Of(technique).Count() / (float)thrown) : 0f;
    }
}

/// <summary>
/// 袋打ちの場面を組んで回す（ヘッドレス）。練習生（青の席）は <see cref="BagWorkControl"/>、トレーナー（赤の席）は <see cref="CoachControl"/>。
/// 同じスタイル・体・予定・種なら、同じ結果（決定的）。
/// </summary>
public static class BagSession
{
    /// <summary>物理の 1 歩 [s]（試合と同じ 240 Hz）。</summary>
    public const float Dt = 1f / 240f;

    /// <summary>練習のリング: 試合の標準の 1 辺 5.3 m（<see cref="RingLayout.Boxing"/> と同じ大きさ）で、中央から始める。始めの間 3.8 m で、袋（真ん中）から両者が 1.9 m ずつ離れて立つ（揺れた袋がトレーナーに当たらない: 吊りの点から袋の下の端まで 1.55 m）。</summary>
    public static RingLayout Ring { get; } = new(5.3f, 3.8f);

    /// <summary>世界を作った直後に構えて回す助走 [s]（T 字の姿勢を映さない・測らない）。</summary>
    public const float SettleSeconds = 0.5f;

    /// <summary>袋打ちの場面の両コーナー。<paramref name="control"/> は練習生の入力元、<paramref name="body"/> は練習生の体（null なら標準）。</summary>
    public static BoxingCorners Corners(IFighterControl control, BodyBuild? body = null, TrainingScene? scene = null)
    {
        ArgumentNullException.ThrowIfNull(control);
        return new BoxingCorners("trainee", _ => control, Player: _ => new CoachControl(), Ring: Ring, CpuBody: body,
            BreakActions: false, SettleSeconds: SettleSeconds, Training: scene ?? TrainingScene.HeavyBag, PlayerLabel: "COACH", CpuLabel: "TRAINEE");
    }

    /// <summary>
    /// 1 セットを回す。<paramref name="afterStep"/> は物理の 1 歩ごとに呼ぶ（動画・HUD 用。時刻 [s] と測り）。
    /// </summary>
    public static BagSetResult Run(BotStyle style, BodyBuild? body, IReadOnlyList<BagRound> schedule, int seed,
        Action<BoxingGame, BagWorkControl, BagMeter, float>? afterStep = null, float impactWindow = BagMeter.DefaultImpactWindow)
    {
        var control = new BagWorkControl(style, schedule, seed);
        var meter = new BagMeter { ImpactWindow = impactWindow };
        using var game = new BoxingGame(seed: seed, corners: Corners(control, body));
        var total = control.TotalSeconds;
        var time = 0f;
        for (var step = 0; time < total; step++)
        {
            game.Step(default, Dt);
            time = (step + 1) * Dt;
            meter.Observe(game, game.Cpu, control, time);
            afterStep?.Invoke(game, control, meter, time);
        }

        meter.Flush(game.Bag!.Spec.Mass);
        var thrown = new Dictionary<Technique, int>();
        foreach (var bot in control.Bots)
        {
            if (bot is null)
            {
                continue;
            }

            foreach (var (technique, count) in bot.Stats.Techniques)
            {
                thrown[technique] = thrown.GetValueOrDefault(technique) + count.Thrown;
            }
        }

        return new BagSetResult(meter.Punches, thrown, total);
    }
}

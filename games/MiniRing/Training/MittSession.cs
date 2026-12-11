using MiniRing.Bots;

namespace MiniRing.Training;

/// <summary>ミットに入った 1 発: 練習生のグローブがトレーナーのグローブ（ミットの代わり）に入れた、打ち込みの間（0.03 s）のエネルギー ½ J v [J] と、最初の近づく速さ [m/s]。</summary>
public readonly record struct MittHit(float Time, Hand Hand, Technique? Technique, int Round, float Energy, float Speed);

/// <summary>トレーナーの返し 1 本の結果: 頭に入った（かわせなかった）か、ガードに入ったか、どこにも入らなかった（外した）か。</summary>
public readonly record struct ReturnOutcome(int Index, Hand Hand, bool Head, bool Guard)
{
    /// <summary>かわした（頭に入らなかった）。</summary>
    public bool Evaded => !Head;
}

/// <summary>ミット打ちの 1 セットの結果。</summary>
public sealed record MittSetResult(IReadOnlyList<MittHit> Hits, IReadOnlyDictionary<Technique, int> Thrown, IReadOnlyList<ReturnOutcome> Returns,
    IReadOnlyDictionary<Defense, int> Defenses, float Seconds)
{
    public IEnumerable<MittHit> Of(Technique technique) => Hits.Where(h => h.Technique == technique);

    /// <summary>打った本数あたりのミットのエネルギー [J]（空振り・ミットの外は 0）。</summary>
    public float EnergyPerThrow(Technique technique)
    {
        var thrown = Thrown.GetValueOrDefault(technique);
        return thrown > 0 ? Of(technique).Sum(h => h.Energy) / thrown : 0f;
    }

    /// <summary>打った全部の本数あたりのミットのエネルギー [J]。</summary>
    public float EnergyPerThrow() => Thrown.Values.Sum() is var n and > 0 ? Hits.Sum(h => h.Energy) / n : 0f;

    /// <summary>返しをかわした割合（返しが無ければ 1）。</summary>
    public float EvadeRate => Returns.Count > 0 ? Returns.Count(r => r.Evaded) / (float)Returns.Count : 1f;
}

/// <summary>
/// ミット打ちの場面を組んで回す（ヘッドレス、docs/plans/BOXER_TRAINING_PLAN.md T2）。練習生（青の席）は <see cref="BagWorkControl"/>（<see cref="DrillTarget.Mitts"/>）、
/// トレーナー（赤の席）は <see cref="MittTrainerControl"/>。袋は無い（試合と同じ世界・同じ当たり）。点は試合の当たり（<see cref="BoxingGame.RecentHits"/>）から読むだけ。
/// </summary>
public static class MittSession
{
    /// <summary>始めの立ち位置の間 [m]（構えたミットに練習生が歩いて入る距離）。</summary>
    public static RingLayout Ring { get; } = new(5.3f, 2.2f);

    public static BoxingCorners Corners(IFighterControl trainee, MittTrainerControl trainer, BodyBuild? body = null) =>
        new("trainee", _ => trainee, Player: _ => trainer, Ring: Ring, CpuBody: body, BreakActions: false, SettleSeconds: BagSession.SettleSeconds,
            PlayerLabel: "TRAINER", CpuLabel: "TRAINEE");

    public static MittSetResult Run(BotStyle style, BodyBuild? body, IReadOnlyList<BagRound> schedule, int seed, MittSpec? spec = null,
        Action<BoxingGame, BagWorkControl, MittTrainerControl, MittMeter, float>? afterStep = null)
    {
        var control = new BagWorkControl(style, schedule, seed, DrillTarget.Mitts);
        var trainer = new MittTrainerControl(spec);
        var meter = new MittMeter();
        using var game = new BoxingGame(seed: seed, corners: Corners(control, trainer, body));
        var total = control.TotalSeconds;
        var time = 0f;
        for (var step = 0; time < total; step++)
        {
            game.Step(default, BagSession.Dt);
            time = (step + 1) * BagSession.Dt;
            meter.Observe(game, control, trainer, time);
            afterStep?.Invoke(game, control, trainer, meter, time);
        }

        meter.Flush();
        var thrown = new Dictionary<Technique, int>();
        var defenses = new Dictionary<Defense, int>();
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

            foreach (var (defense, count) in bot.Stats.Defenses)
            {
                defenses[defense] = defenses.GetValueOrDefault(defense) + count.Attempts;
            }
        }

        // 終わりに出しかけの返し（まだ頭まで届く前）は数えない: 出す側の半分を過ぎた返しだけ。
        return new MittSetResult(meter.Hits, thrown, meter.Returns(trainer, finished: true), defenses, total);
    }
}

/// <summary>ミット打ちの測り（読むだけ）: 練習生がトレーナーのガードの部位（ミット）へ入れた当たりと、トレーナーの返しが練習生の頭に入ったか。</summary>
public sealed class MittMeter
{
    private readonly List<MittHit> _hits = [];
    private readonly Dictionary<int, (bool Head, bool Guard)> _returns = [];
    private int _lastReturn = -1;

    public IReadOnlyList<MittHit> Hits => _hits;

    public MittHit? Last => _hits.Count > 0 ? _hits[^1] : null;

    public void Observe(BoxingGame game, BagWorkControl control, MittTrainerControl trainer, float time)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(control);
        ArgumentNullException.ThrowIfNull(trainer);
        if (trainer.Returning)
        {
            _lastReturn = trainer.Cycle;
            _returns.TryAdd(_lastReturn, (false, false));
        }

        // ミット（トレーナーのグローブ）に入った拳: グローブどうしのボクセルの接触（試合の当たりの数え方では拳の打撃にならない: 武器どうしの接触）。
        // 1 発の量は、拳がミットに渡した力積 J と最初の近づく速さ v から E = ½ J v（止まるまでに渡した運動エネルギー: J = m v なら ½ m v²）。
        Span<float> energy = [0f, 0f];
        Span<float> speed = [0f, 0f];
        Span<bool> touched = [false, false];
        var mittL = game.GloveOf(game.Player, Hand.Left)?.Body;
        var mittR = game.GloveOf(game.Player, Hand.Right)?.Body;
        foreach (var contact in game.RecentCuts)
        {
            if (!contact.Touched)
            {
                continue;
            }

            for (var h = 0; h < 2; h++)
            {
                var fist = game.GloveOf(game.Cpu, (Hand)h)?.Body;
                if (fist is null)
                {
                    continue;
                }

                var other = contact.A == fist ? contact.B : contact.B == fist ? contact.A : null;
                if (other is not null && (other == mittL || other == mittR))
                {
                    energy[h] += 0.5f * contact.ImpulseOnB.Length() * MathF.Max(0f, contact.ApproachSpeed);
                    speed[h] = MathF.Max(speed[h], contact.ApproachSpeed);
                    touched[h] = true;
                }
            }
        }

        for (var h = 0; h < 2; h++)
        {
            if (touched[h])
            {
                if (_open[h] is { } open && time - open.Last <= BagMeter.Gap)
                {
                    _open[h] = open with { Last = time, Energy = time - open.Start <= BagMeter.DefaultImpactWindow ? open.Energy + energy[h] : open.Energy };
                }
                else
                {
                    Close(h);
                    var round = control.RoundIndex;
                    _open[h] = new Open(time, time, energy[h], speed[h], round, control.TechniqueOf(round, (Hand)h));
                }
            }
            else if (_open[h] is { } open && time - open.Last > BagMeter.Gap)
            {
                Close(h);
            }
        }

        foreach (var hit in game.RecentHits)
        {
            if (hit.Attacker == game.Player && hit.Victim == game.Cpu && trainer.Returning && _returns.TryGetValue(_lastReturn, out var r))
            {
                var head = hit.Zone is HitZone.Chin or HitZone.Temple or HitZone.Head or HitZone.Neck;
                _returns[_lastReturn] = (r.Head || head, r.Guard || !head);
            }
        }
    }

    /// <summary>開いている 1 発を閉じる（測り終わり）。</summary>
    public void Flush()
    {
        Close(0);
        Close(1);
    }

    private void Close(int h)
    {
        if (_open[h] is not { } open)
        {
            return;
        }

        _open[h] = null;
        if (open.Speed >= BagMeter.MinSpeed)
        {
            _hits.Add(new MittHit(open.Start, (Hand)h, open.Technique, open.Round, open.Energy, open.Speed));
        }
    }

    private readonly Open?[] _open = new Open?[2];

    private readonly record struct Open(float Start, float Last, float Energy, float Speed, int Round, Technique? Technique);

    /// <summary>今までの返しの結果（<paramref name="finished"/> なら、終わりに出しかけで頭まで届く前の返しを除く）。</summary>
    public IReadOnlyList<ReturnOutcome> Returns(MittTrainerControl trainer, bool finished = false)
    {
        ArgumentNullException.ThrowIfNull(trainer);
        var list = new List<ReturnOutcome>();
        foreach (var (index, (head, guard)) in _returns.OrderBy(p => p.Key))
        {
            if (finished && index == trainer.Cycle && trainer.Returning && !ReachedOut(trainer))
            {
                continue;
            }

            list.Add(new ReturnOutcome(index, index % 2 == 0 ? Hand.Left : Hand.Right, head, guard));
        }

        return list;
    }

    private static bool ReachedOut(MittTrainerControl trainer)
    {
        var spec = trainer.Spec;
        var phase = trainer.Clock - (trainer.Cycle * spec.CallSeconds) - (spec.CallSeconds - spec.ReturnSeconds);
        return phase >= spec.ReturnShare * spec.ReturnSeconds;
    }
}

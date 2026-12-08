using System.Globalization;
using System.Numerics;
using MiniRing.Bots;

namespace MiniRing.Arena;

/// <summary>
/// 連打のドリル（combolab、2026-12-08、docs/plans/LAB_BOXER_MOVES_PLAN.md）: 攻め手に 1 つの型だけを打たせ、守らない相手へ打ち込む。拳 1 発ごとに、
/// 打ち出し（拳の時計が 0 の時）から見た体の各部のピークの時刻（脚 = 骨盤の前への速さ、腰 = 骨盤の鉛直軸まわりの角速度、胸 = 胸の角速度、拳 = グローブの速さ）と、
/// 当たった拳の運動量（当たりの有効質量 × 速さ）・エネルギーを測る。角速度は打つ手の肩を前へ出す向きを正にとる。
/// 体の動かし方（スタイルの <see cref="BotStyle.BodyLead"/>・<see cref="BotStyle.Hikite"/>・<see cref="BotStyle.PunchDrive"/>）だけを変えた組を同じ種で比べる。
/// </summary>
internal sealed class ComboLab(int bouts, float seconds, int seed, Action<string> log, float telegraph = 0f, float range = 1.05f, BotStyle? textbook = null)
{
    private const float Dt = 1f / 240f;

    /// <summary>ピークを探す時間 [s]（打ち出しから）。拳が着くまで（右ストレートで約 0.1 秒）と、その後の振り抜きを含む。</summary>
    private const float PeakWindow = 0.25f;

    /// <summary>体の動かし方の 1 組。</summary>
    internal readonly record struct Variant(string Name, float BodyLead, float Hikite, float PunchDrive);

    /// <summary>拳 1 発の測り。時刻は打ち出しから [s]。</summary>
    internal readonly record struct Punch(string Combo, int Index, Technique Technique, bool Loaded, float Legs, float Hip, float Chest, float Fist,
        float HipRate, float ChestRate, float FistSpeed, bool Hit, float Momentum, float Energy, float Mass, float HitSpeed);

    /// <summary>1 つの型 × 体の動かし方の、順番ごとの平均。</summary>
    internal readonly record struct Row(string Variant, string Combo, int Index, Technique Technique, int Count, int Hits, float Legs, float Hip, float Chest, float Fist,
        float HipRate, float ChestRate, float FistSpeed, float Momentum, float Energy, float Mass, float HitSpeed);

    public IReadOnlyList<Row> Run(IReadOnlyList<string> combos, IReadOnlyList<Variant> variants)
    {
        foreach (var name in combos)
        {
            _ = Combo.Named(name);
        }

        var jobs = combos.SelectMany(c => variants.Select(v => (Combo: c, Variant: v))).ToArray();
        var results = new IReadOnlyList<Punch>[jobs.Length];
        Parallel.For(0, jobs.Length, i => results[i] = Measure(jobs[i].Combo, jobs[i].Variant));
        var rows = new List<Row>();
        for (var i = 0; i < jobs.Length; i++)
        {
            rows.AddRange(results[i].GroupBy(p => p.Index).OrderBy(g => g.Key).Select(g => Summarize(jobs[i].Variant.Name, jobs[i].Combo, g.Key, g.ToList())));
        }

        foreach (var combo in combos)
        {
            log($"#### {combo}（溜め {telegraph:0.00} 秒・間合い {range:0.00} 腕・{bouts} 本 × {seconds:0} 秒）\n");
            log("| 組 | 順 | 技 | 打った | 当たった | 脚 [ms] | 腰 [ms] | 胸 [ms] | 拳 [ms] | 腰の最大 [rad/s] | 胸の最大 [rad/s] | 拳の最高速 [m/s] | 当たりの運動量 [kg·m/s] | エネルギー [J] | 有効質量 [kg] | 当たりの速さ [m/s] |");
            log("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");
            foreach (var r in rows.Where(r => r.Combo == combo).OrderBy(r => r.Index).ThenBy(r => r.Variant, StringComparer.Ordinal))
            {
                log(string.Create(CultureInfo.InvariantCulture,
                    $"| {r.Variant} | {r.Index + 1} | {r.Technique} | {r.Count} | {r.Hits} | {r.Legs * 1000f:0} | {r.Hip * 1000f:0} | {r.Chest * 1000f:0} | {r.Fist * 1000f:0} | {r.HipRate:0.00} | {r.ChestRate:0.00} | {r.FistSpeed:0.00} | {r.Momentum:0.00} | {r.Energy:0.0} | {r.Mass:0.00} | {r.HitSpeed:0.00} |"));
            }

            log("");
        }

        return rows;
    }

    private static Row Summarize(string variant, string combo, int index, List<Punch> punches)
    {
        var hits = punches.Where(p => p.Hit).ToList();
        float Mean(IEnumerable<float> values) => values.DefaultIfEmpty(float.NaN).Average();
        return new Row(variant, combo, index, punches[0].Technique, punches.Count, hits.Count,
            Mean(punches.Select(p => p.Legs)), Mean(punches.Select(p => p.Hip)), Mean(punches.Select(p => p.Chest)), Mean(punches.Select(p => p.Fist)),
            Mean(punches.Select(p => p.HipRate)), Mean(punches.Select(p => p.ChestRate)), Mean(punches.Select(p => p.FistSpeed)),
            Mean(hits.Select(p => p.Momentum)), Mean(hits.Select(p => p.Energy)), Mean(hits.Select(p => p.Mass)), Mean(hits.Select(p => p.HitSpeed)));
    }

    /// <summary>型 <paramref name="combo"/> を体の動かし方 <paramref name="variant"/> で打たせ、拳ごとの測りを返す。</summary>
    public IReadOnlyList<Punch> Measure(string combo, Variant variant)
    {
        var steps = Combo.Named(combo).Steps;
        var baseStyle = DefenseDrill.Attacker(PunchKind.Straight, range);
        var book = textbook ?? baseStyle; // 拳の技表・速さ・構えの高さだけを教科書から借りる（足・守り・間合いはドリルの値）
        var attacker = (baseStyle with
        {
            Name = $"combo-{combo}",
            Telegraph = telegraph,
            ComboWeights = new Dictionary<string, float> { [combo] = 1f },
            Punches = book.Punches,
            PunchSpeed = book.PunchSpeed,
            GuardHeight = book.GuardHeight,
            BodyLead = variant.BodyLead,
            Hikite = variant.Hikite,
            PunchDrive = variant.PunchDrive,
        }).Validated();
        var target = BotCatalog.Boxer with { Name = "target", GuardHeight = 0.2f, AttackRange = 0.6662f, NeutralRange = 0.6662f, EngageRange = 0.6662f, EdgeRange = 0f, Attacks = false, DefenseRate = 0f, Prediction = 0f, CounterRate = 0f, ClinchRate = 0f, Circling = 0f, HeadMovement = 0f };
        var punches = new List<Punch>();
        for (var b = 0; b < bouts; b++)
        {
            BoxerBot? bot = null;
            var corners = new BoxingCorners(attacker.Name, s => bot = new BoxerBot(attacker, s), s => new BoxerBot(target, s));
            using var game = new BoxingGame(seed: seed + b, corners: corners);
            var tracks = new Track?[2];
            var last = new PunchAction[2];
            var index = new int[2];
            var comboStep = 0;
            for (var t = 0f; t < seconds; t += Dt)
            {
                var fighter = game.Cpu;
                var world = game.World;
                var toward = game.Player.PelvisPosition - fighter.PelvisPosition;
                toward = toward with { Y = 0f };
                toward = toward.LengthSquared() > 1e-8f ? Vector3.Normalize(toward) : fighter.Frame.Forward;
                var legs = Vector3.Dot(world.GetState(fighter.Parts.Pelvis).LinearVelocity, toward);
                var hip = world.GetState(fighter.Parts.Pelvis).AngularVelocity.Y;
                var chest = world.GetState(fighter.Parts.Chest).AngularVelocity.Y;
                foreach (var hand in new[] { Hand.Left, Hand.Right })
                {
                    var h = (int)hand;
                    var action = bot!.HandAction(hand);
                    var started = action.Active && action.Technique is not null && (!last[h].Active || action.Time < last[h].Time - 1e-6f);
                    if (started)
                    {
                        Close(tracks[h], punches, combo);
                        var technique = action.Technique!.Value;
                        var position = Array.IndexOf(steps.ToArray(), technique, comboStep);
                        comboStep = position < 0 ? 0 : (position + 1) % steps.Count;
                        tracks[h] = new Track(position < 0 ? -1 : position, technique, action.Loaded, t - action.Time);
                    }

                    last[h] = action;
                    if (tracks[h] is { } track)
                    {
                        var u = t - track.Start;
                        if (u > PeakWindow)
                        {
                            Close(track, punches, combo);
                            tracks[h] = null;
                        }
                        else if (u >= -0.05f)
                        {
                            var sign = hand == Hand.Right ? 1f : -1f;
                            track.Sample(u, legs, sign * hip, sign * chest, fighter.GloveVelocity(hand).Length());
                        }
                    }
                }

                game.Step(default, Dt);
                foreach (var hit in game.RecentHits.Where(x => x.Attacker == game.Cpu))
                {
                    if (tracks[(int)hit.Hand] is { } track && track.Hit is null)
                    {
                        track.Hit = hit;
                    }
                }
            }

            Close(tracks[0], punches, combo);
            Close(tracks[1], punches, combo);
        }

        return punches.Where(p => p.Index >= 0).ToList();
    }

    private static void Close(Track? track, List<Punch> punches, string combo)
    {
        if (track is null || track.Closed)
        {
            return;
        }

        track.Closed = true;
        var hit = track.Hit;
        punches.Add(new Punch(combo, track.Index, track.Technique, track.Loaded, track.Legs.Time, track.Hip.Time, track.Chest.Time, track.Fist.Time,
            track.Hip.Value, track.Chest.Value, track.Fist.Value, hit is not null, hit?.Momentum ?? 0f, hit?.Energy ?? 0f, hit?.ImpactMass ?? 0f, hit?.Speed ?? 0f));
    }

    private sealed class Track(int index, Technique technique, bool loaded, float start)
    {
        public int Index { get; } = index;

        public Technique Technique { get; } = technique;

        public bool Loaded { get; } = loaded;

        public float Start { get; } = start;

        public bool Closed { get; set; }

        public HitEvent? Hit { get; set; }

        public (float Time, float Value) Legs { get; private set; } = (float.NaN, float.MinValue);

        public (float Time, float Value) Hip { get; private set; } = (float.NaN, float.MinValue);

        public (float Time, float Value) Chest { get; private set; } = (float.NaN, float.MinValue);

        public (float Time, float Value) Fist { get; private set; } = (float.NaN, float.MinValue);

        /// <summary>拳が当たるまで（当たらなければ窓の終わりまで）のピークを更新する。当たった後の跳ね返りは数えない。</summary>
        public void Sample(float u, float legs, float hip, float chest, float fist)
        {
            if (Hit is not null)
            {
                return;
            }

            Legs = legs > Legs.Value ? (u, legs) : Legs;
            Hip = hip > Hip.Value ? (u, hip) : Hip;
            Chest = chest > Chest.Value ? (u, chest) : Chest;
            Fist = fist > Fist.Value ? (u, fist) : Fist;
        }
    }
}

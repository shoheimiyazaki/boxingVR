using System.Globalization;
using MiniRing.Bots;

namespace MiniRing.Arena;

/// <summary>
/// 構えのリズムの測り（rhythmhits、2026-12-08、ラボの見本 rhythm: docs/plans/LAB_BOXER_MOVES_PLAN.md §6）: 守る側の教科書のリズムの値
/// （<see cref="BotStyle.RhythmSide"/>・<see cref="BotStyle.RhythmFrontBack"/>・<see cref="BotStyle.RhythmBob"/>・<see cref="BotStyle.RhythmHz"/>・<see cref="BotStyle.RhythmLag"/>）
/// だけを変えた組を、同じ相手・同じ種・同じコーナーで戦わせ（対の比べ）、相手の拳が頭へきれいに当たった数・胴・ガード・外れた数と、守る側の勝ち・与えた量・
/// 実際の頭の揺れ（骨盤から見た頭の位置の標準偏差、立っている間）を数える。
/// </summary>
internal sealed class RhythmLab(int bouts, float seconds, int seed, Action<string> log, int? parallel = null)
{
    private const float Dt = 1f / 60f;

    /// <summary>リズムの 1 組（腕の長さ単位の振れ幅・沈み、速さ [往復/s]、前後の遅れ [周期]）。</summary>
    internal readonly record struct Variant(string Name, float Side, float FrontBack, float Bob, float Hz, float Lag)
    {
        public BotStyle Apply(BotStyle style) => style with
        {
            Name = $"{style.Name}~{Name}",
            RhythmSide = Side,
            RhythmFrontBack = FrontBack,
            RhythmBob = Bob,
            RhythmHz = Hz,
            RhythmLag = Lag,
        };

        /// <summary>「名前=横/前後/沈み[/速さ[/遅れ]]」を読む（速さの既定 1、遅れの既定 0.25）。</summary>
        public static Variant Parse(string text)
        {
            var parts = text.Split('=', 2);
            if (parts.Length != 2)
            {
                throw new ArgumentException($"リズムの組は 名前=横/前後/沈み[/速さ[/遅れ]]: {text}");
            }

            var v = parts[1].Split('/').Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray();
            if (v.Length < 3)
            {
                throw new ArgumentException($"リズムの組は 名前=横/前後/沈み[/速さ[/遅れ]]: {text}");
            }

            return new Variant(parts[0], v[0], v[1], v[2], v.Length > 3 ? v[3] : 1f, v.Length > 4 ? v[4] : 0.25f);
        }

        public static Variant Of(BotStyle style) => new("style", style.RhythmSide, style.RhythmFrontBack, style.RhythmBob, style.RhythmHz, style.RhythmLag);
    }

    /// <summary>1 試合の数（守る側から見て）。</summary>
    internal readonly record struct Bout(string Variant, string Opponent, int Seed, bool DefenderRed, int Outcome, int Thrown, int HeadClean, int BodyClean, int LimbClean, int Guarded,
        float DamageTaken, float DamageDealt, int Landed, float SwayX, float SwayY, float SwayZ);

    /// <summary>組 × 相手の合計。</summary>
    internal readonly record struct Row(string Variant, string Opponent, int Bouts, int Wins, int Draws, int Thrown, int HeadClean, int BodyClean, int LimbClean, int Guarded,
        float DamageTaken, float DamageDealt, int Landed, float SwayX, float SwayY, float SwayZ)
    {
        public float HeadShare => Thrown > 0 ? (float)HeadClean / Thrown : 0f;

        public float MissShare => Thrown > 0 ? Math.Max(0f, (float)(Thrown - HeadClean - BodyClean - LimbClean - Guarded) / Thrown) : 0f;
    }

    public IReadOnlyList<Row> Run(BotStyle textbook, IReadOnlyList<Variant> variants, IReadOnlyList<string> opponents)
    {
        ArgumentNullException.ThrowIfNull(textbook);
        var jobs = (from v in variants from o in opponents from i in Enumerable.Range(0, bouts) select (Variant: v, Opponent: o, Index: i)).ToArray();
        var results = new Bout[jobs.Length];
        Parallel.For(0, jobs.Length, new ParallelOptions { MaxDegreeOfParallelism = parallel ?? Environment.ProcessorCount },
            i => results[i] = Measure(jobs[i].Variant.Apply(textbook).Validated(), jobs[i].Variant.Name, jobs[i].Opponent, seed + (jobs[i].Index / 2), jobs[i].Index % 2 == 0));

        var rows = results.GroupBy(b => (b.Variant, b.Opponent)).Select(g => Sum(g.Key.Variant, g.Key.Opponent, g.ToList()))
            .Concat(results.GroupBy(b => b.Variant).Select(g => Sum(g.Key, "（計）", g.ToList()))).ToList();

        log($"#### 構えのリズム（{textbook.Name}、相手 {string.Join(", ", opponents)}、各 {bouts} 試合 × {seconds:0} 秒、種 {seed}〜）\n");
        log("組の値: " + string.Join(" / ", variants.Select(v => string.Create(CultureInfo.InvariantCulture, $"{v.Name} = 横 {v.Side:0.###}・前後 {v.FrontBack:0.###}・沈み {v.Bob:0.###} 腕・{v.Hz:0.##} Hz・遅れ {v.Lag:0.##}"))) + "\n");
        log("| 組 | 相手 | 試合 | 勝-分-敗 | 相手の拳/試合 | 頭へきれいに | 頭/試合 | 頭の割合 | 胴 | 腕・脚 | ガード | 外れ | 被ダメージ/試合 | 与ダメージ/試合 | 当てた/試合 | 頭の揺れ 横・上下・前後 [cm] |");
        log("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");
        foreach (var r in rows.OrderBy(r => r.Opponent == "（計）" ? 1 : 0).ThenBy(r => r.Opponent, StringComparer.Ordinal).ThenBy(r => variants.ToList().FindIndex(v => v.Name == r.Variant)))
        {
            var n = Math.Max(1, r.Bouts);
            log(string.Create(CultureInfo.InvariantCulture,
                $"| {r.Variant} | {r.Opponent} | {r.Bouts} | {r.Wins}-{r.Draws}-{r.Bouts - r.Wins - r.Draws} | {(float)r.Thrown / n:0.0} | {r.HeadClean} | {(float)r.HeadClean / n:0.00} | {r.HeadShare:P1} | {r.BodyClean} | {r.LimbClean} | {r.Guarded} | {r.MissShare:P0} | {r.DamageTaken / n:0.0} | {r.DamageDealt / n:0.0} | {(float)r.Landed / n:0.0} | {r.SwayX * 100f:0.0}・{r.SwayY * 100f:0.0}・{r.SwayZ * 100f:0.0} |"));
        }

        log("");
        return rows;
    }

    private static Row Sum(string variant, string opponent, List<Bout> b) => new(variant, opponent, b.Count, b.Count(x => x.Outcome > 0), b.Count(x => x.Outcome == 0),
        b.Sum(x => x.Thrown), b.Sum(x => x.HeadClean), b.Sum(x => x.BodyClean), b.Sum(x => x.LimbClean), b.Sum(x => x.Guarded), b.Sum(x => x.DamageTaken), b.Sum(x => x.DamageDealt), b.Sum(x => x.Landed),
        b.Average(x => x.SwayX), b.Average(x => x.SwayY), b.Average(x => x.SwayZ));

    private static bool IsHead(HitZone zone) => zone is HitZone.Chin or HitZone.Temple or HitZone.Head or HitZone.Neck;

    private static bool IsTorso(HitZone zone) => zone is HitZone.Heart or HitZone.Liver or HitZone.SolarPlexus or HitZone.Body;

    /// <summary>守る側 <paramref name="defender"/> と相手 <paramref name="opponent"/> の 1 試合（<paramref name="defenderRed"/> なら守る側が赤のコーナー）。</summary>
    public Bout Measure(BotStyle defender, string variant, string opponent, int boutSeed, bool defenderRed)
    {
        var opponentStyle = BotCatalog.Style(opponent).Validated();
        var opponentBots = new List<BoxerBot>(); // ラウンドごとに作り直されるので、全ラウンドの拳を足す
        IFighterControl MakeOpponent(int s)
        {
            var bot = BotCatalog.Bot(opponentStyle, s);
            if (bot is BoxerBot boxer)
            {
                opponentBots.Add(boxer);
            }

            return bot;
        }

        var (red, blue) = defenderRed ? (defender, opponentStyle) : (opponentStyle, defender);
        ControlFactory redFactory = defenderRed ? s => BotCatalog.Bot(defender, s) : MakeOpponent;
        ControlFactory blueFactory = defenderRed ? MakeOpponent : s => BotCatalog.Bot(defender, s);
        var corners = new BoxingCorners(blue.Name, blueFactory, redFactory, PlayerName: red.Name, PlayerBody: red.Build, CpuBody: blue.Build, PlayerFace: red.Face, CpuFace: blue.Face);
        using var game = new BoxingGame(null, boutSeed, corners);
        int headClean = 0, bodyClean = 0, limbClean = 0, guarded = 0, landed = 0;
        float taken = 0f, dealt = 0f;
        double sx = 0, sy = 0, sz = 0, sxx = 0, syy = 0, szz = 0;
        var samples = 0;
        var steps = (int)MathF.Ceiling(seconds / Dt);
        for (var i = 0; i < steps; i++)
        {
            game.Step(default, Dt);
            var self = defenderRed ? game.Player : game.Cpu;
            foreach (var hit in game.RecentHits)
            {
                if (hit.Kick || hit.Elbow)
                {
                    continue;
                }

                if (hit.Victim == self)
                {
                    taken += hit.Damage;
                    headClean += hit.Zone != HitZone.Guard && IsHead(hit.Zone) ? 1 : 0;
                    bodyClean += IsTorso(hit.Zone) ? 1 : 0;
                    limbClean += hit.Zone != HitZone.Guard && !IsHead(hit.Zone) && !IsTorso(hit.Zone) ? 1 : 0;
                    guarded += hit.Zone == HitZone.Guard ? 1 : 0;
                }
                else
                {
                    dealt += hit.Damage;
                    landed++;
                }
            }

            if (!self.IsKnockedDown)
            {
                var frame = self.Frame;
                var d = frame.WorldToLocal(self.HeadPosition) - frame.WorldToLocal(self.PelvisPosition);
                sx += d.X;
                sy += d.Y;
                sz += d.Z;
                sxx += d.X * d.X;
                syy += d.Y * d.Y;
                szz += d.Z * d.Z;
                samples++;
            }
        }

        float Std(double s, double ss) => samples > 1 ? (float)Math.Sqrt(Math.Max(0, (ss / samples) - ((s / samples) * (s / samples)))) : 0f;
        var thrown = opponentBots.Sum(b => b.Stats.Techniques.Where(t => t.Key != Technique.Feint).Sum(t => t.Value.Thrown));
        var outcome = Math.Sign(defenderRed ? game.PlayerWins - game.CpuWins : game.CpuWins - game.PlayerWins);
        if (outcome == 0)
        {
            var margin = MathF.Max(1f, 0.05f * (dealt + taken) / 2f);
            outcome = MathF.Abs(dealt - taken) <= margin ? 0 : MathF.Sign(dealt - taken);
        }

        return new Bout(variant, opponent, boutSeed, defenderRed, outcome, thrown, headClean, bodyClean, limbClean, guarded, taken, dealt, landed, Std(sx, sxx), Std(sy, syy), Std(sz, szz));
    }
}

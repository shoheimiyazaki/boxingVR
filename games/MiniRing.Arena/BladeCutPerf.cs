using System.Diagnostics;
using System.Globalization;
using System.Text;
using Aigis.Foundation.Voxels;

namespace MiniRing.Arena;

/// <summary>
/// 胴を 1 本の腕（1 関節の円弧）の剣で斬り抜く 1 振りの、物理 1 フレーム（<c>Step(1/60)</c> = 240 Hz の 4 歩）の時間を測る（docs/PERFORMANCE.md §12.9）。
/// 場面は <see cref="BladeCutLab"/> と同じ（構えて立つ相手の腹を前から横一文字。ボット・自傷・手の押しは無い）ので、時間の増減は
/// 「刃が体を削る量」にだけ結びつく。<see cref="BladeCutLab.Mode.Imposed"/>（腕が無限に強い: 角速度を保つ）なら刃は胴を斬り抜ける。
/// 同じ振りを <c>repeats</c> 回くり返し（先に暖機を数回走らせて捨てる）、フレームごとの中央値を取る（物理は決定的でフレームがそろう）。
/// </summary>
internal static class BladeCutPerf
{
    /// <summary>測る前の暖機の秒数（環境変数 MINIRING_PERF_WARM。JIT の段階が上がりきるまで、同じ振りを時間で区切って走らせる。数回では足りず、最初の場面だけ 2 倍ほど遅く出た）。</summary>
    private static readonly double WarmSeconds = double.TryParse(Environment.GetEnvironmentVariable("MINIRING_PERF_WARM"), CultureInfo.InvariantCulture, out var w) ? w : 6.0;

    /// <summary>1 フレームの時間の標本。</summary>
    private sealed class Frame
    {
        public double Total;
        public double[] Slots = new double[Enum.GetValues<StepProfile.Slot>().Length];
        public long NearSweeps;
        public long Candidates;
        public int Removed;
        public bool InContact;
    }

    private sealed record Swing(List<Frame> Frames, bool BoneCut, bool Fell, int Removed);

    private static Swing RunOnce(BladeCutLab.Case c, int every)
    {
        var stage = BladeCutLab.Prepare(c);
        using var game = stage.Game;
        game.WeaponContactEvery = every;
        var victim = game.Cpu;
        var grids = stage.Weapon.Grids.ToHashSet();
        var slots = Enum.GetValues<StepProfile.Slot>();
        var steps = (int)MathF.Round(BoxingGame.DefaultSubstepRate / 60f);
        var dt = 1f / BoxingGame.DefaultSubstepRate;
        var frames = new List<Frame>();
        bool contacted = false, boneCut = false, fell = false;
        var removedAll = 0;
        var quiet = 0;
        StepProfile.Enabled = true;
        try
        {
            // 当たる前の道のり + 通り抜ける厚さ + 抜けた後 6 フレーム（刃が抜けた後の後始末）まで。角速度を保った刃はその先も回り続けて別の部位を斬るので、そこは測らない。
            var maxFrames = (int)((((stage.RunUpAngle * stage.Radius) + stage.Aim.Thickness + 0.4f) / MathF.Max(c.Speed, 0.5f) * 60f) + 20f);
            for (var i = 0; i < maxFrames && quiet < 6; i++)
            {
                StepProfile.Reset();
                var frame = new Frame();
                var start = Stopwatch.GetTimestamp();
                for (var k = 0; k < steps; k++)
                {
                    if (!contacted || c.Mode == BladeCutLab.Mode.Imposed)
                    {
                        BladeCutLab.Impose(stage);
                    }

                    game.Step(default, dt);
                    foreach (var hit in game.RecentCuts)
                    {
                        if (!hit.Touched || !(grids.Contains(hit.A) || grids.Contains(hit.B)))
                        {
                            continue;
                        }

                        var struck = grids.Contains(hit.A) ? hit.B : hit.A;
                        frame.Removed += hit.RemovedFor(struck).Count;
                        frame.InContact = true;
                    }

                    boneCut |= game.BrokenBones.Any(b => b.Victim == victim && b.Body == stage.Aim.PartBody);
                    fell |= game.RecentSevers.Any(s => s.Victim == victim && s.Body == stage.Aim.PartBody);
                }

                frame.Total = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                foreach (var slot in slots)
                {
                    frame.Slots[(int)slot] = StepProfile.Milliseconds(slot);
                }

                frame.NearSweeps = StepProfile.CountOf(StepProfile.Counter.NearSweeps);
                frame.Candidates = StepProfile.CountOf(StepProfile.Counter.Candidates);
                contacted |= frame.InContact;
                removedAll += frame.Removed;
                quiet = contacted && !frame.InContact ? quiet + 1 : 0;
                frames.Add(frame);
            }
        }
        finally
        {
            StepProfile.Enabled = false;
        }

        return new Swing(frames, boneCut, fell, removedAll);
    }

    private static double Median(IEnumerable<double> values)
    {
        var sorted = values.OrderBy(v => v).ToList();
        return sorted.Count == 0 ? 0 : sorted.Count % 2 == 1 ? sorted[sorted.Count / 2] : (sorted[(sorted.Count / 2) - 1] + sorted[sorted.Count / 2]) / 2;
    }

    /// <summary>1 つの場面を <paramref name="repeats"/> 回走らせ、フレームごとの中央値にまとめる。</summary>
    private static (Swing Swing, List<Frame> Median) Measure(BladeCutLab.Case c, int every, int repeats)
    {
        RunOnce(c, every); // 場面ごとの暖機（その場面のコードの経路）
        var runs = Enumerable.Range(0, repeats).Select(_ => RunOnce(c, every)).ToList();
        var shapes = runs.Select(r => $"{r.Removed}/{r.Frames.Count}").Distinct().ToList();
        if (shapes.Count > 1)
        {
            // 同じ振りなのに結果が違う: 物理が決定的でない（フレームの中央値が別の経過を混ぜる）。警告を残す。
            Console.Error.WriteLine($"警告: {c.Label} 刻み {every}: くり返しで削れたセル数/フレーム数が違う: {string.Join(" ", runs.Select(r => $"{r.Removed}/{r.Frames.Count}"))}");
        }

        var length = runs.Min(r => r.Frames.Count);
        var median = new List<Frame>();
        for (var i = 0; i < length; i++)
        {
            var m = new Frame
            {
                Total = Median(runs.Select(r => r.Frames[i].Total)),
                NearSweeps = runs[0].Frames[i].NearSweeps,
                Candidates = runs[0].Frames[i].Candidates,
                Removed = runs[0].Frames[i].Removed,
                InContact = runs[0].Frames[i].InContact,
            };
            for (var s = 0; s < m.Slots.Length; s++)
            {
                m.Slots[s] = Median(runs.Select(r => r.Frames[i].Slots[s]));
            }

            median.Add(m);
        }

        return (runs[0], median);
    }

    public static string Run(IReadOnlyList<BladeCutLab.Case> cases, IReadOnlyList<int> intervals, int repeats, bool series, TextWriter log)
    {
        var inv = CultureInfo.InvariantCulture;
        // 暖機: 最初の場面を、刻みごとに WarmSeconds 秒ぶん走らせる（JIT の段階が上がりきってから測る）。
        foreach (var every in intervals)
        {
            var warmClock = Stopwatch.StartNew();
            while (warmClock.Elapsed.TotalSeconds < WarmSeconds / intervals.Count)
            {
                RunOnce(cases[0], every);
            }
        }

        var sb = new StringBuilder();
        sb.AppendLine("## 胴を 1 本の腕の剣で斬り抜く 1 振りの、物理 1 フレームの時間（`bladecut --mode perf`）");
        sb.AppendLine();
        sb.AppendLine(inv, $"物理 {Fighter.PhysicsVersion}。1 フレーム = 240 Hz の 4 歩。同じ振りを {repeats} 回（暖機 1 回は捨てる）走らせ、フレームごとの中央値を取った。刃は 1 関節の円弧（腕の長さ 0.62 m）で振る。相手は構えて立つ CPU の腹を前から横一文字。ボット・自傷・手の押しは無い。");
        sb.AppendLine();
        sb.AppendLine("| 場面 | 武器の刻み | 区分 | 削れたセル | 接触フレーム | 接触の平均 ms | 接触の最大 ms | 全体の最大 ms | 武器処理の最大 ms | うち相手の体 | うち掃き直し | うち掃きの走り | うち切断の後始末 | うち 破片 |");
        sb.AppendLine("|---|---:|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|");
        var details = new StringBuilder();
        var breakdown = new StringBuilder();
        double At(Frame f, StepProfile.Slot s) => f.Slots[(int)s];
        foreach (var c in cases)
        {
            foreach (var every in intervals)
            {
                log.WriteLine($"{c.Label} 刻み {every} ...");
                var (swing, frames) = Measure(c, every, repeats);
                var contact = frames.Where(f => f.InContact).ToList();
                var heavy = frames.OrderByDescending(f => f.Total).First();
                var heaviest = frames.OrderByDescending(f => At(f, StepProfile.Slot.Weapons)).First();
                var outcome = swing.Fell ? "落ちる" : swing.BoneCut ? "骨を断つ" : swing.Removed > 0 ? "削る" : "当たらず";
                sb.AppendLine(inv, $"| {c.Label} | {every} | {outcome} | {swing.Removed} | {contact.Count} | {(contact.Count > 0 ? contact.Average(f => f.Total) : 0):0.00} | {(contact.Count > 0 ? contact.Max(f => f.Total) : 0):0.00} | {heavy.Total:0.00} | {At(heaviest, StepProfile.Slot.Weapons):0.00} | {At(heaviest, StepProfile.Slot.ContactOther):0.00} | {At(heaviest, StepProfile.Slot.ContactRepass):0.00} | {At(heaviest, StepProfile.Slot.SweepRun):0.00} | {At(heaviest, StepProfile.Slot.Cut):0.00} | {At(heaviest, StepProfile.Slot.Debris):0.00} |");
                var parts = Enum.GetValues<StepProfile.Slot>().Where(s => At(heaviest, s) >= 0.05).OrderByDescending(s => At(heaviest, s)).Select(s => $"{s} {At(heaviest, s):0.00}");
                breakdown.AppendLine(inv, $"- {c.Label}、刻み {every}、最も重い武器処理のフレーム（全体 {heaviest.Total:0.00} ms、削れ {heaviest.Removed} セル、近い掃き {heaviest.NearSweeps}、候補 {heaviest.Candidates}）: {string.Join("、", parts)}");
                if (series)
                {
                    details.AppendLine();
                    details.AppendLine(inv, $"### {c.Label}、武器の刻み {every}: フレームごと（中央値 ms）");
                    details.AppendLine();
                    details.AppendLine("| # | 接触 | 全体 | Bepu | 武器 | 走り | 切り | 刃の折れ(Snap) | 掃きの組立 | 掃き(近) | 候補 | 削れ |");
                    details.AppendLine("|---:|:---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|");
                    for (var i = 0; i < frames.Count; i++)
                    {
                        var f = frames[i];
                        details.AppendLine(inv, $"| {i} | {(f.InContact ? "●" : "")} | {f.Total:0.00} | {At(f, StepProfile.Slot.Bepu):0.00} | {At(f, StepProfile.Slot.Weapons):0.00} | {At(f, StepProfile.Slot.SweepRun):0.00} | {At(f, StepProfile.Slot.RunCut):0.00} | {At(f, StepProfile.Slot.Snap):0.00} | {At(f, StepProfile.Slot.SweepSetup):0.00} | {f.NearSweeps} | {f.Candidates} | {f.Removed} |");
                    }
                }
            }
        }

        sb.AppendLine();
        sb.AppendLine("### 最も重いフレームの枠ごとの時間 [ms]（入れ子の枠は外側に内側を含む）");
        sb.AppendLine();
        sb.Append(breakdown);
        sb.Append(details);
        return sb.ToString();
    }
}

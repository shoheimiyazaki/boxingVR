using System.Collections.Concurrent;
using System.Globalization;
using System.Numerics;
using MiniRing.Arena;
using MiniRing.Arena.Ranking;
using MiniRing.Characters;
using MiniRing.Crowd;

namespace MiniRing.Tests;

/// <summary>撲刀の主審（docs/BOKUTO.md）を実際の組み合わせで回した測定: 赤が右手・白が左手に見えている割合、選手との近さ、倒れる・死ぬ頻度、規則が無くなった後の決着。試合の数は環境変数 OFFICIAL_BOUTS（既定 96）。</summary>
[TestClass]
[TestCategory("Probe")]
public sealed class OfficialProbe
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void HowTheOfficialFares()
    {
        var bouts = int.TryParse(Environment.GetEnvironmentVariable("OFFICIAL_BOUTS"), out var n) ? n : 96;
        var org = Organizations.Get("vkf");
        var pool = RankedPool.Ids.Select(id => RankedPool.Find(id)!).Where(f => f.Org == "vkf").ToArray();
        var lines = new ConcurrentBag<(int Bout, string Text, bool Down, bool Dead, bool ByHit, float Good, float Length)>();
        Parallel.For(0, bouts, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, k =>
        {
            var (red, blue, division) = OrgBouts.Enter(org, pool[(k * 2) % pool.Length], pool[((k * 2) + 1 + (k / (pool.Length / 2))) % pool.Length]);
            var (seen, good, near, time, lawlessAt) = (0, 0, float.MaxValue, 0f, -1f);
            var (words, end) = (new List<string>(), "");
            var (down, dead, wounded, height) = (false, false, false, 0f);
            _ = TvScout.Run(RosterLeague.ContenderOf(red, blue.Id, null), RosterLeague.ContenderOf(blue, red.Id, null), red.Wear, blue.Wear, red.Weapon, blue.Weapon,
                3, [1000 + k], 1f, 60, red, blue, referee: true, 16.78f, org.In(division), (_, game) => t =>
                {
                    time = t;
                    if (game.Official is not { } official) { return; }
                    words.AddRange(game.RecentOfficialCalls.Where(c => c.Word.Length > 0).Select(c => c.Word));
                    if (!game.Lawless)
                    {
                        var right = -Vector3.Normalize(Vector3.Cross(Vector3.UnitY, official.Frame.Forward));
                        var toRed = game.Player.PelvisPosition - game.Cpu.PelvisPosition;
                        seen++;
                        good += Vector3.Dot(toRed, right) > 0f ? 1 : 0;
                        near = MathF.Min(near, MathF.Min(Vector3.Distance(official.PelvisPosition, game.Player.PelvisPosition), Vector3.Distance(official.PelvisPosition, game.Cpu.PelvisPosition)));
                        height = official.PelvisPosition.Y - game.Player.PelvisPosition.Y;
                    }

                    wounded |= game.WeaponHits.Any(h => h.Victim == official);
                    dead |= official.IsDead;
                    if (game.Lawless && lawlessAt < 0f) { (down, lawlessAt) = (true, t); }
                    end = $"{game.PlayerWins}-{game.CpuWins} {game.Decision ?? game.FinishReason ?? game.Message}";
                });
            var share = seen == 0 ? 0f : (float)good / seen;
            lines.Add((k, string.Create(CultureInfo.InvariantCulture, $"{k,3} {red.Id}-{blue.Id} {time:0.0}s side {share:0.00} near {near:0.00} hit {wounded} lawless {lawlessAt:0.0} dead {dead} {end} | {string.Join(' ', words)}"), down, dead, wounded, share, time));
        });
        foreach (var line in lines.OrderBy(l => l.Bout)) { TestContext.WriteLine(line.Text); }
        TestContext.WriteLine(string.Create(CultureInfo.InvariantCulture, $"bouts {lines.Count} struck {lines.Count(l => l.ByHit)} lawless {lines.Count(l => l.Down)} dead {lines.Count(l => l.Dead)} side {lines.Average(l => l.Good):0.000} length {lines.Average(l => l.Length):0.0}s"));
    }

    /// <summary>まともに巻き込まれたら倒れるか: 主審に自分の立つ所を間違えさせ、打ち合う両者の間へ入らせる（24 試合、25 秒まで）。</summary>
    [TestMethod]
    public void WhenTheOfficialStandsBetweenThem()
    {
        var org = Organizations.Get("vkf");
        var pool = RankedPool.Ids.Select(id => RankedPool.Find(id)!).Where(f => f.Org == "vkf").ToArray();
        var lines = new ConcurrentBag<(bool Down, bool Dead, string Text)>();
        Parallel.For(0, 24, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, k =>
        {
            var (red, blue, division) = OrgBouts.Enter(org, pool[k * 2], pool[(k * 2) + 1]);
            using var game = new BoxingGame(seed: k, corners: TvShowRules.Stage(CharacterBout.For(red, blue, k), org.In(division)), rules: TvShowRules.Rules(3, 10f, org) with { IntroSeconds = 0f });
            game.OfficialSight = () =>
            {
                // 見えている両者を、立つ距離の分だけ自分の向こうへずらす: 行きたい所が両者の真ん中になる。
                var line = Vector3.Normalize((game.Cpu.PelvisPosition - game.Player.PelvisPosition) with { Y = 0f });
                var off = -2f * OfficialMind.SideOf(line);
                return (game.Player.PelvisPosition + off, game.Cpu.PelvisPosition + off);
            };
            var (hits, t) = (0, 0f);
            for (; t < 25f && !game.Lawless && !game.MatchOver; t += 1f / 60f)
            {
                game.Step(default, 1f / 60f);
                hits += game.WeaponHits.Count(h => h.Victim == game.Official);
            }

            for (var i = 0; i < 180 && game.Lawless; i++) { game.Step(default, 1f / 60f); }
            var official = game.Official!;
            lines.Add((game.Lawless, official.IsDead, string.Create(CultureInfo.InvariantCulture, $"{k,2} hits {hits} down {game.Lawless} at {t:0.0} dead {official.IsDead} state {official.State} mind {official.Consciousness:0.00}")));
        });
        foreach (var line in lines.OrderBy(l => l.Text, StringComparer.Ordinal)) { TestContext.WriteLine(line.Text); }
        TestContext.WriteLine($"between: down {lines.Count(l => l.Down)} dead {lines.Count(l => l.Dead)} of {lines.Count}");
    }

    /// <summary>主審 1 人の重さ: 同じ組・同じ種の試合を、主審ありとなしで 15 秒ずつ回した 1 フレーム（1/60 s）の時間 [ms]。</summary>
    [TestMethod]
    public void WhatTheOfficialCosts()
    {
        var org = Organizations.Get("vkf");
        var pool = RankedPool.Ids.Select(id => RankedPool.Find(id)!).Where(f => f.Org == "vkf").ToArray();
        for (var k = 0; k < 4; k++)
        {
            var (red, blue, division) = OrgBouts.Enter(org, pool[k * 2], pool[(k * 2) + 1]);
            var rules = TvShowRules.Rules(3, 10f, org) with { IntroSeconds = 0f };
            foreach (var with in new[] { true, false, true, false })
            {
                using var game = new BoxingGame(seed: 5, corners: TvShowRules.Stage(CharacterBout.For(red, blue, 5), org.In(division)), rules: with ? rules : rules with { Official = null });
                for (var i = 0; i < 60; i++) { game.Step(default, 1f / 60f); }
                var frames = new List<double>();
                for (var i = 0; i < 15 * 60; i++)
                {
                    var start = System.Diagnostics.Stopwatch.GetTimestamp();
                    game.Step(default, 1f / 60f);
                    frames.Add(System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds);
                }

                frames.Sort();
                TestContext.WriteLine(string.Create(CultureInfo.InvariantCulture, $"pair {k} official {with} mean {frames.Average():0.00} p50 {frames[450]:0.00} p99 {frames[891]:0.00} max {frames[^1]:0.0} ms"));
            }
        }
    }

    /// <summary>主審が倒れる直前の 1.2 秒（どこで・何に触れて・どれだけ傾いて倒れたか）。</summary>
    [TestMethod]
    [DataRow(52)]
    [DataRow(9)]
    [DataRow(90)]
    [DataRow(20)]
    public void WhyTheOfficialFalls(int k)
    {
        var org = Organizations.Get("vkf");
        var pool = RankedPool.Ids.Select(id => RankedPool.Find(id)!).Where(f => f.Org == "vkf").ToArray();
        var (red, blue, division) = OrgBouts.Enter(org, pool[(k * 2) % pool.Length], pool[((k * 2) + 1 + (k / (pool.Length / 2))) % pool.Length]);
        var rows = new List<string>();
        try
        {
            _ = TvScout.Run(RosterLeague.ContenderOf(red, blue.Id, null), RosterLeague.ContenderOf(blue, red.Id, null), red.Wear, blue.Wear, red.Weapon, blue.Weapon,
                3, [1000 + k], 1f, 60, red, blue, referee: true, 16.78f, org.In(division), (_, game) => t =>
                {
                    var o = game.Official!;
                    var off = o.PelvisPosition - game.Layout.Center;
                    var lean = o.HeadPosition - o.PelvisPosition;
                    var touch = string.Join(' ', game.RecentContacts.Where(c => Vector3.Distance(c.Position, o.PelvisPosition) < 1.2f).Select(c => $"{c.Pair}:{c.Strength:0.0}"));
                    float Near(Fighter f) => Enumerable.Range(0, 2).Min(h => Vector3.Distance(f.GloveCenter((Hand)h), o.ChestPosition));
                    rows.Add(string.Create(CultureInfo.InvariantCulture, $"{t:0.00} {o.State} off ({off.X:0.00},{off.Z:0.00}) h {o.PelvisPosition.Y - game.Layout.Center.Y:0.00} lean ({lean.X:0.00},{lean.Z:0.00}) con {o.Consciousness:0.00} feet {o.AnklePosition(Hand.Left) - o.PelvisPosition:0.00} {o.AnklePosition(Hand.Right) - o.PelvisPosition:0.00} red {Near(game.Player):0.00} white {Near(game.Cpu):0.00} {game.Player.State}/{game.Cpu.State} dmg {o.Condition.TotalDamage:0.0} hits {game.RecentHits.Count(h => h.Victim == o)} reset {game.InReset} [{touch}]"));
                    if (game.Lawless || t > 60f) { throw new OperationCanceledException(); }
                });
        }
        catch (OperationCanceledException) { }
        foreach (var row in rows.TakeLast(90).Where((_, i) => i % 6 == 0 || i > 84)) { TestContext.WriteLine(row); }
    }
}

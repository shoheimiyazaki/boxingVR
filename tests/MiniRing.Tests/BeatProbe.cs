using System.Collections.Concurrent;
using System.Globalization;
using MiniRing.Bots;
using MiniRing.Characters;
using MiniRing.Motion;

namespace MiniRing.Tests;

/// <summary>調査用: 技を始める瞬間に、相手の本当の段（出している型と時計）と、型の読み（<see cref="FormReader"/>）と、自分の打ちが着くまでの見積もりと実際を突き合わせる。</summary>
[TestClass]
[TestCategory("Probe")]
public sealed class BeatProbe
{
    private static readonly string[] Opponents = ["konrad", "edgar", "sean", "daichi", "hikaru"];

    [TestMethod]
    public void WhatIsKnownWhenATechniqueStarts()
    {
        var rows = new ConcurrentBag<string>();
        var jobs = Opponents.SelectMany(o => Enumerable.Range(1, 5).Select(s => (Opponent: o, Seed: s)));
        Parallel.ForEach(jobs, new ParallelOptions { MaxDegreeOfParallelism = 5 }, job =>
        {
            using var game = new BoxingGame(seed: job.Seed, corners: CharacterBout.For(CharacterRoster.Get("jin"), CharacterRoster.Get(job.Opponent), job.Seed));
            SwordsmanBot? Bot(IFighterControl? c) => (c is DisarmedFallback d ? d.Armed : c) as SwordsmanBot;
            var seen = 0;
            for (var i = 0; i < 25 * 60 && !game.Player.IsDead && !game.Cpu.IsDead; i++)
            {
                game.Step(default, 1f / 60f);
                if (Bot(game.PlayerControl) is not { } me || Bot(game.CpuControl) is not { } foe || me.Used.Count == seen)
                {
                    continue;
                }

                seen = me.Used.Count;
                var truth = "構え";
                var left = float.PositiveInfinity;
                if (foe.CueNow is { } cue)
                {
                    var strikes = MotionAim.Curve(new MotionTechnique(cue.Motion.Name, foe.Pool[0].Weapon, cue.Motion, 1.408f), 0.58f).Strikes.Where(s => s.Time > cue.Time).ToList();
                    truth = strikes.Count > 0 ? "打ちが残る" : "振り終わり";
                    left = strikes.Count > 0 ? (strikes[0].Time - cue.Time) / MathF.Max(0.2f, foe.Rate) : left;
                }

                var read = me.Reader?.Cue is null ? "読めない" : float.IsFinite(me.Reader.NextStrike()) ? "打ちが残る" : "振り終わり";
                rows.Add(string.Create(CultureInfo.InvariantCulture, $"{job.Opponent}\t{truth}\t{read}\t{left:0.00}\t{me.Reader?.NextStrike():0.00}\t{me.UsedLead.LastOrDefault(float.NaN):0.00}\t{me.UsedAt.LastOrDefault(float.NaN):0.00}\t{me.Reader?.Error:0.000}\t{me.UsedLunge.LastOrDefault():0.00}\t{foe.CueNow?.Motion.Name}\t{me.Reader?.Name}\t{foe.CueNow?.Time:0.00}\t{me.Reader?.Cue?.Time:0.00}\t{me.Reader?.Cue?.Rate:0.00}\t{foe.Rate:0.00}\t{foe.CueNow?.Rate:0.00}"));
            }
        });

        Console.WriteLine("ROW\t相手\t本当\t読み\t本当の残り\t読みの残り\t余裕\t間合い\tずれ\t踏み込み");
        foreach (var row in rows.Order())
        {
            Console.WriteLine("ROW\t" + row);
        }
    }

    /// <summary>読めている打ちが実際に来る（相手の型の時計が打ちの時刻を過ぎる）までの時間を、残りの見積もりの式ごとに比べる。0.1 秒おきに見る。</summary>
    [TestMethod]
    public void HowLongUntilTheReadStrikeReallyComes()
    {
        var rows = new ConcurrentBag<string>();
        var jobs = Opponents.SelectMany(o => Enumerable.Range(11, 4).Select(s => (Opponent: o, Seed: s)));
        Parallel.ForEach(jobs, new ParallelOptions { MaxDegreeOfParallelism = 6 }, job =>
        {
            using var game = new BoxingGame(seed: job.Seed, corners: CharacterBout.For(CharacterRoster.Get("jin"), CharacterRoster.Get(job.Opponent), job.Seed));
            SwordsmanBot? Bot(IFighterControl? c) => (c is DisarmedFallback d ? d.Armed : c) as SwordsmanBot;
            var open = new List<(string Motion, float Clock, float Strike, float At, float Left, float Pace, float Next)>();
            for (var i = 0; i < 20 * 60 && !game.Player.IsDead && !game.Cpu.IsDead; i++)
            {
                game.Step(default, 1f / 60f);
                var now = i / 60f;
                if (Bot(game.PlayerControl) is not { Reader: { } reader } || Bot(game.CpuControl) is not { } foe)
                {
                    continue;
                }

                var cue = foe.CueNow;
                foreach (var o in open)
                {
                    if (cue is { } c && c.Motion.Name == o.Motion && c.Time >= o.Clock && c.Time >= o.Strike)
                    {
                        rows.Add(string.Create(CultureInfo.InvariantCulture, $"{job.Opponent}\t{o.Motion}\t{now - o.At:0.000}\t{o.Left:0.000}\t{o.Pace:0.00}\t{o.Next:0.000}"));
                    }
                }

                open.RemoveAll(o => cue is not { } c || c.Motion.Name != o.Motion || c.Time < o.Clock || c.Time >= o.Strike);
                if (i % 6 == 0 && cue is { } at && reader.Cue is { } seen && float.IsFinite(reader.NextStrike()))
                {
                    var strike = MotionAim.Curve(new MotionTechnique(at.Motion.Name, foe.Pool[0].Weapon, at.Motion, 1.408f), 0.58f).Strikes.Select(x => x.Time).Where(x => x > at.Time).DefaultIfEmpty(float.NaN).First();
                    if (float.IsFinite(strike))
                    {
                        open.Add((at.Motion.Name, at.Time, strike, now, reader.NextStrike() * MathF.Max(0.03f, seen.Rate), seen.Rate, reader.NextStrike()));
                    }
                }
            }
        });

        foreach (var row in rows.Order())
        {
            Console.WriteLine("LEFT\t" + row);
        }
    }
}

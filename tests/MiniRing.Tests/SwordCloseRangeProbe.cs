using System.Globalization;
using System.Reflection;
using MiniRing.Arena;
using MiniRing.Bots;
using MiniRing.Characters;
using MiniRing.Motion;

namespace MiniRing.Tests;

/// <summary>
/// 調査用: 剣士同士の試合（maailab と同じ作り）で、区間の毎 0.1 秒に、胸と胸の距離と両者の剣士のボットの状態（出している技・技の時計・
/// 計画の技・守り・下がり）を出す。近い間合いで何をしているかを見る（docs/plans/LAB_WEAPON_MOTIONS_PLAN.md §5 第 4 段）。
/// 環境変数 SWORD_PROBE_SEED（既定 4）・SWORD_PROBE_FROM / SWORD_PROBE_TO（秒）・SWORD_PROBE_CHAR（既定 jin）。
/// </summary>
[TestClass]
[TestCategory("Probe")]
public sealed class SwordCloseRangeProbe
{
    [TestMethod]
    public void PrintTimeline()
    {
        var seed = int.Parse(Environment.GetEnvironmentVariable("SWORD_PROBE_SEED") ?? "4", CultureInfo.InvariantCulture);
        var from = float.Parse(Environment.GetEnvironmentVariable("SWORD_PROBE_FROM") ?? "17", CultureInfo.InvariantCulture);
        var to = float.Parse(Environment.GetEnvironmentVariable("SWORD_PROBE_TO") ?? "24", CultureInfo.InvariantCulture);
        var id = Environment.GetEnvironmentVariable("SWORD_PROBE_CHAR") ?? "jin";
        var who = CharacterRoster.Get(id);
        var plan = typeof(SwordsmanBot).GetField("_plan", BindingFlags.NonPublic | BindingFlags.Instance)!;
        var start = typeof(SwordsmanBot).GetField("_start", BindingFlags.NonPublic | BindingFlags.Instance)!;
        var clock = typeof(SwordsmanBot).GetField("_time", BindingFlags.NonPublic | BindingFlags.Instance)!;
        var next = 0f;
        string State(IFighterControl? control)
        {
            if (Sword(control) is not { } bot)
            {
                return "(fists)";
            }

            var t = (float)clock.GetValue(bot)! - (float)start.GetValue(bot)!;
            var cur = bot.Current is { } c ? $"{c.Name}@{t:0.00}/{c.Motion.Duration:0.00}" : "-";
            var p = plan.GetValue(bot) is MotionTechnique pt ? pt.Name : "-";
            return $"{cur,-34} plan={p,-24} def={(bot.Defending ? 1 : 0)} ret={(bot.Retreating ? 1 : 0)} ab={bot.Abandoned}";
        }

        MaaiLab.RunBout(who, who, seed, to + 0.1f, referee: true, onStep: (game, now) =>
        {
            if (now < from || now < next)
            {
                return;
            }

            next = now + 0.1f;
            var d = game.Player.ChestPosition - game.Cpu.ChestPosition;
            d.Y = 0f;
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{now,6:0.00} d={d.Length():0.00} R {State(game.PlayerControl)} | B {State(game.CpuControl)}"));
        });
    }

    /// <summary>
    /// maailab の jin 同士の 9 試合（種 4・31・32 の 3 試合ずつ。maailab の試合の種は種 + 37（名簿の 2 人目）、左右が同じ体なので、ユニークな試合は種 41・42・68・69・70 の 5 つ）を 1/60 秒ごとに見て、
    /// 胸と胸 &lt; 0.85 m の間に剣の間合いの技（間合い ≥ 0.93 m）・近間の技を振っている時間（2 人分）、振りかぶりを捨てた回数と、
    /// 捨てと出し直しの繰り返し（技を振り終えないまま続けて捨てた数: 続き ≥ 2）・最長の続きを出す（docs/plans/LAB_WEAPON_MOTIONS_PLAN.md §5 第 5 段）。
    /// 環境変数 SWORD_PROBE_CHAR（既定 jin）・SWORD_PROBE_SECONDS（既定 40）。
    /// </summary>
    [TestMethod]
    public void SumCloseRangeAndAbandons()
    {
        var id = Environment.GetEnvironmentVariable("SWORD_PROBE_CHAR") ?? "jin";
        var seconds = float.Parse(Environment.GetEnvironmentVariable("SWORD_PROBE_SECONDS") ?? "40", CultureInfo.InvariantCulture);
        var who = CharacterRoster.Get(id);
        const float Close = 0.85f;
        const float SwordRange = 0.93f;
        const float Dt = MaaiLab.StepDt;
        var (longClose, innerClose, abandons, repeats, longest) = (0f, 0f, 0, 0, 0);
        foreach (var seed in new[] { 41, 42, 68, 69, 70 })
        {
            var (boutLong, boutInner, boutAbandons) = (0f, 0f, 0);
            // コーナーごと: 前の歩のボット・捨てた数・出している技と、今の続き（振り終えないまま続けて捨てた数）。
            var seen = new (SwordsmanBot? Bot, int Abandoned, MotionTechnique? Current, int Chain)[2];
            MaaiLab.RunBout(who, who, seed, seconds, referee: true, onStep: (game, now) =>
            {
                var d = game.Player.ChestPosition - game.Cpu.ChestPosition;
                d.Y = 0f;
                var distance = d.Length();
                IFighterControl?[] controls = [game.PlayerControl, game.CpuControl];
                for (var c = 0; c < 2; c++)
                {
                    if (Sword(controls[c]) is not { } bot)
                    {
                        continue;
                    }

                    var s = ReferenceEquals(bot, seen[c].Bot) ? seen[c] : (bot, bot.Abandoned, null, 0);
                    if (bot.Abandoned > s.Abandoned)
                    {
                        boutAbandons += bot.Abandoned - s.Abandoned;
                        s.Chain += bot.Abandoned - s.Abandoned;
                        repeats += s.Chain >= 2 ? 1 : 0;
                        longest = Math.Max(longest, s.Chain);
                        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"  seed {seed} {(c == 0 ? "R" : "B")} {now,6:0.00}s drop {s.Current?.Name} at d={distance:0.00} (chain {s.Chain}) -> {bot.Current?.Name ?? "-"}"));
                    }
                    else if (s.Current is not null && !ReferenceEquals(bot.Current, s.Current))
                    {
                        s.Chain = 0; // 振り終えた（か守りへ）: 続きは切れる
                    }

                    s.Abandoned = bot.Abandoned;
                    s.Current = bot.Current;
                    seen[c] = s;
                    if (bot.Current is { } technique && distance < Close)
                    {
                        if (technique.Range >= SwordRange)
                        {
                            boutLong += Dt;
                        }
                        else
                        {
                            boutInner += Dt;
                        }
                    }
                }
            });
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"seed {seed}: long cut at chest<{Close} {boutLong:0.0}s, close technique {boutInner:0.0}s, abandons {boutAbandons}"));
            longClose += boutLong;
            innerClose += boutInner;
            abandons += boutAbandons;
        }

        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"total (5 unique bouts): long cut at chest<{Close} {longClose:0.0}s, close technique {innerClose:0.0}s, abandons {abandons}, repeated drops (chain>=2) {repeats}, longest chain {longest}"));
    }

    /// <summary>剣士のボット（剣を持っている間）。倒れた相手への攻めの包みと、武器を落としたときの拳の包みを外す。</summary>
    private static SwordsmanBot? Sword(IFighterControl? control)
    {
        if (control is GroundStriker g)
        {
            control = g.Inner;
        }

        return control is DisarmedFallback df ? (df.Disarmed ? null : df.Armed as SwordsmanBot) : control as SwordsmanBot;
    }
}

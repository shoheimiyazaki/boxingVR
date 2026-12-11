using System.Globalization;
using System.Reflection;
using MiniRing.Arena;
using MiniRing.Bots;
using MiniRing.Characters;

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
            var bot = control is DisarmedFallback df ? (df.Disarmed ? null : df.Armed as SwordsmanBot) : control as SwordsmanBot;
            if (control is GroundStriker g)
            {
                bot = g.Inner is DisarmedFallback d2 && !d2.Disarmed ? d2.Armed as SwordsmanBot : null;
            }

            if (bot is null)
            {
                return "(fists)";
            }

            var t = (float)clock.GetValue(bot)! - (float)start.GetValue(bot)!;
            var cur = bot.Current is { } c ? $"{c.Name}@{t:0.00}/{c.Motion.Duration:0.00}" : "-";
            var p = plan.GetValue(bot) is MiniRing.Motion.MotionTechnique pt ? pt.Name : "-";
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
}

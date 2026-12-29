using MiniRing.Arena;
using MiniRing.Arena.Ranking;
using MiniRing.Bots;
using MiniRing.Characters;

namespace MiniRing.Tests;

/// <summary>調べもの: 撲刀の試合で、投げ渡した木刀を何投目・何秒で受け取るか。ふつうの試合と、右手からわざと落とさせる試合（両方の席）。</summary>
[TestClass]
[TestCategory("Probe")]
public sealed class WeaponTossProbe
{
    [TestMethod]
    [DataRow("ren-kazama", "daichi-domon")]
    [DataRow("toru-nagase", "dongwook-park")]
    [DataRow("tsuyoshi-iwaki", "shun-nikaido")]
    [DataRow("haruki-miyagi", "ryo-nishikawa")]
    [DataRow("shun-nikaido", "toru-nagase")]
    [DataRow("dongwook-park", "tsuyoshi-iwaki")]
    public void HowOftenTheTossIsCaught(string red, string blue)
    {
        const float dt = 1f / 240f;
        var vkf = Organizations.Get("vkf");
        foreach (var (seed, force) in new[] { (1, true), (2, true), (3, false), (4, false), (5, false), (6, false) })
        {
            var (r, b, division) = OrgBouts.Enter(vkf, RankedPool.Find(red)!, RankedPool.Find(blue)!);
            using var game = new BoxingGame(seed: seed, corners: TvShowRules.Stage(CharacterBout.For(r, b, seed), vkf.In(division)), rules: TvShowRules.Rules(1, 60f, vkf));
            var turn = 0;
            var since = 0f;
            var resetAt = 0f;
            var time = 0f;
            var was = false;
            for (var i = 0; i < 240 * 150 && !game.MatchOver; i++)
            {
                var tosses = game.WeaponTosses;
                game.Step(default, dt);
                time += dt;
                if (game.WeaponTosses > tosses)
                {
                    Console.WriteLine($"TOSS {red}/{blue} s{seed} t{time:0.0}");
                }

                foreach (var s in game.RecentSupplies)
                {
                    Console.WriteLine($"CATCH {red}/{blue} s{seed} t{time:0.0} {(s.Fighter == game.Player ? "red" : "blue")} left={game.FightsLeftHanded(s.Fighter)} after {time - resetAt:0.0}s");
                }

                if (game.InReset != was)
                {
                    was = game.InReset;
                    Console.WriteLine(was ? $"YAME s{seed} t{time:0.0} {game.PointCalls[^1].Name}" : $"HAJIME s{seed} t{time:0.0} ({time - resetAt:0.0}s)");
                    resetAt = was ? time : resetAt;
                }

                since = game.InIntro || game.InReset ? 0f : since + dt;
                var f = turn % 2 == 0 ? game.Player : game.Cpu;
                if (force && since > 1.5f && f.State == FighterState.Standing && f.Wields(Hand.Right))
                {
                    game.LetGo(f, Hand.Right, otherLetsGoToo: true);
                    turn++;
                    since = 0f;
                }
            }

            Console.WriteLine($"END {red}/{blue} s{seed} t{time:0.0} {game.Decision} tosses {game.WeaponTosses} severed {game.Player.ArmSevered(Hand.Right)} {game.Cpu.ArmSevered(Hand.Right)}");
        }
    }
}

using MiniRing.Arena;
using MiniRing.Arena.Ranking;
using MiniRing.Characters;

namespace MiniRing.Tests;

/// <summary>調べもの: 撲刀の試合で、投げ渡した木刀を何投目・何秒で受け取るか。ふつうの試合と、右手からわざと落とさせる試合（両方の席）。</summary>
[TestClass]
[TestCategory("Probe")]
public sealed class WeaponTossProbe
{
    /// <summary>1 試合を 1 件にする（並べて回せるように）: 種 1・2 はわざと落とさせ、3〜6 はふつうの試合。</summary>
    public static IEnumerable<object[]> Bouts =>
        from pair in new[] { ("ren-kazama", "daichi-domon"), ("toru-nagase", "dongwook-park"), ("tsuyoshi-iwaki", "shun-nikaido"), ("haruki-miyagi", "ryo-nishikawa"), ("shun-nikaido", "toru-nagase"), ("dongwook-park", "tsuyoshi-iwaki") }
        from seed in Enumerable.Range(1, 6)
        select new object[] { pair.Item1, pair.Item2, seed, seed <= 2 };

    [TestMethod]
    [DynamicData(nameof(Bouts))]
    public void HowOftenTheTossIsCaught(string red, string blue, int seed, bool force)
    {
        const float dt = 1f / 240f;
        var vkf = Organizations.Get("vkf");
        var (r, b, division) = OrgBouts.Enter(vkf, RankedPool.Find(red)!, RankedPool.Find(blue)!);
        using var game = new BoxingGame(seed: seed, corners: TvShowRules.Stage(CharacterBout.For(r, b, seed), vkf.In(division)), rules: TvShowRules.Rules(1, 60f, vkf));
        var official = game.Official?.Voxels!.Parts.Sum(p => p.Body.Grid.FilledCount);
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

        Console.WriteLine($"END {red}/{blue} s{seed} t{time:0.0} {game.Decision} tosses {game.WeaponTosses} severed {game.Player.ArmSevered(Hand.Right)} {game.Cpu.ArmSevered(Hand.Right)} lawless {game.Lawless} official {game.Official?.Voxels!.Parts.Sum(p => p.Body.Grid.FilledCount)} was {official}");
    }
}

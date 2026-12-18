using MiniRing.Bots;
using MiniRing.Characters;
using MiniRing.Highlights;

namespace MiniRing.Tests;

/// <summary>武器戦の面白さの採点（docs/EXCITEMENT.md §7）と、間合いの取り合いが「遠くでの振り」を隙と見ないこと。</summary>
[TestClass]
public sealed class WeaponExcitementTests
{
    private const float Dt = 1f / 60f;

    private static BoxingCorners Duel(int seed) => CharacterBout.For(CharacterRoster.Get("jin"), CharacterRoster.Get("konrad"), seed);

    [TestMethod]
    [TestCategory("slow")] // 試合を 2 回、約 20 秒
    public void WeaponObservation_DoesNotChangeTheMatch_ChecksumsAreBitIdentical()
    {
        // 観測は読むだけ（§1.6）: 武器戦の観測と採点をしながら回した試合と、しない試合のチェックサムが毎歩一致する。
        static List<ulong> Run(bool observe)
        {
            using var game = new BoxingGame(seed: 3, corners: Duel(3));
            var match = observe ? new MatchHighlights(null, 10f) : null;
            var weapons = observe ? new WeaponHighlights() : null;
            var sums = new List<ulong>();
            for (var i = 0; i < 600; i++)
            {
                game.Step(default, Dt);
                match?.Observe(game, (i + 1) * Dt, Dt);
                weapons?.Observe(game, (i + 1) * Dt, Dt);
                sums.Add(game.StateChecksum());
            }

            if (match is not null && weapons is not null)
            {
                match.Finish();
                weapons.Finish();
                _ = WeaponExcitement.From(match, weapons, 10f, false);
            }

            return sums;
        }

        CollectionAssert.AreEqual(Run(false), Run(true));
    }

    [TestMethod]
    public void NoEvents_ScoresZero_AndIsFinite()
    {
        var match = new MatchHighlights(null, 10f);
        var weapons = new WeaponHighlights();
        var score = WeaponExcitement.From(match, weapons, 10f, false);
        Assert.IsTrue(float.IsFinite(score.Score));
        Assert.AreEqual(0f, score.Technique, 1e-3f);
        Assert.AreEqual(0f, score.Score, 1e-3f); // 10 秒（長さの係数は立ち上がり途中）でも、出来事が無ければ技・守りは 0
    }

    [TestMethod]
    public void AOneBlowEnd_ScoresLowerThanTheSameTechniquesOverAFullLength()
    {
        // 同じ見どころの数でも、数秒の一撃決着（長さの係数 0）は、十分な長さの試合より低い。
        var match = new MatchHighlights(null, 60f);
        var weapons = new WeaponHighlights();
        var shortFight = WeaponExcitement.From(match, weapons, 3f, true);
        var longFight = WeaponExcitement.From(match, weapons, 40f, true);
        Assert.AreEqual(0f, shortFight.Length, 1e-3f);
        Assert.AreEqual(1f, longFight.Length, 1e-3f);
        Assert.IsTrue(shortFight.Score <= longFight.Score);
    }

    private static System.Text.Json.Nodes.JsonObject Merged(FighterCharacter c, System.Text.Json.Nodes.JsonObject overlay)
    {
        var merged = c.Education.WeaponBot is { } own ? (System.Text.Json.Nodes.JsonObject)own.DeepClone() : [];
        foreach (var (key, value) in overlay)
        {
            merged[key] = value?.DeepClone();
        }

        return merged;
    }

    [TestMethod]
    [TestCategory("slow")] // 試合を 1 回、約 8 秒
    public void HitAndAway_DoesNotTakeAFarSwingForAnOpening_AtTheStart()
    {
        // 試合の始めに相手の剣が構えへ動く（遠くでの振り）を「隙」と見て、両者が同時に突っ込んでいた（2026-12-12）。
        // 届かない遠さの振りは隙の根拠にしない。
        var jin = CharacterRoster.Get("jin");
        var konrad = CharacterRoster.Get("konrad");
        var overlay = new System.Text.Json.Nodes.JsonObject { ["HitAndAway"] = new System.Text.Json.Nodes.JsonObject() };
        jin = jin with { Education = jin.Education with { WeaponBot = Merged(jin, overlay) } };
        konrad = konrad with { Education = konrad.Education with { WeaponBot = Merged(konrad, overlay) } };
        using var game = new BoxingGame(seed: 1, corners: CharacterBout.For(jin, konrad, 1));
        for (var i = 0; i < 90; i++)
        {
            game.Step(default, Dt); // 1.5 秒: まだ 3 m 以上離れている間に隙を数えない
        }

        foreach (var control in new object?[] { game.PlayerControl, game.CpuControl })
        {
            var bot = (control is DisarmedFallback d ? d.Armed : control) as SwordsmanBot;
            Assert.IsNotNull(bot);
            Assert.AreEqual(0, bot.Openings);
        }
    }
}

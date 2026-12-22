using System.Globalization;
using MiniRing.Bots;
using MiniRing.Characters;

namespace MiniRing.Tests;

/// <summary>調査用: 剣士の技ごとの間合い・最初の打ちの時刻・試合の重み（教育で <c>Forms.*.Reach</c> を動かす前に、間合いの下限 <c>MinReach</c> を割らないか見る）。</summary>
[TestClass]
[TestCategory("Probe")]
public sealed class PoolRangeProbe
{
    [TestMethod]
    [DataRow("jin")]
    public void Ranges(string id)
    {
        using var game = new BoxingGame(seed: 1, corners: CharacterBout.For(CharacterRoster.Get(id), CharacterRoster.Get("konrad"), 1));
        for (var i = 0; i < 30; i++)
        {
            game.Step(default, 1f / 60f);
        }

        var bot = (SwordsmanBot)((game.PlayerControl is DisarmedFallback d ? d.Armed : game.PlayerControl)!);
        foreach (var t in bot.Pool.OrderBy(t => t.Range))
        {
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"RANGE\t{t.Name}\t{t.Range:0.000}\t{t.HeadFollow:0.0}\t{bot.ArrivalFrom(t, t.Range):0.00}"));
        }
    }
}

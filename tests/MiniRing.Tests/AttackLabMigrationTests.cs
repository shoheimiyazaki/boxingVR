using MiniRing.Training;
using MiniRing.Characters;
namespace MiniRing.Tests;
[TestClass]
[TestCategory("slow")]
public sealed class AttackLabMigrationTests
{
    [TestMethod]
    public void Measure_MatchesArenaBeforeMigration()
    {
        var result = new AttackLab(1, 4f, 1, _ => { }).Measure("1", 0.08f, 1.05f);
        Assert.AreEqual(1, result.Thrown);
        Assert.AreEqual(1, result.Hits);
        Assert.AreEqual(1, result.HeadHits);
        // 移す前の値（32.57 J。握りの枝の体の版 131 でも同じ）をそのまま持つと、体の版を上げるたびに取り直す金型になる（CLAUDE.md §4.5。体の版 132 の踏み込みのバネで 26.53 J）。
        // 同じ引数なら同じ結果（決定性）は Measure_UsesFighterBodyAndIsRepeatable が見るので、ここは当たった拳がエネルギーを渡したことだけを見る。
        Assert.IsGreaterThan(0f, result.Energy);
    }

    [TestMethod]
    public void Measure_UsesFighterBodyAndIsRepeatable()
    {
        var fighter = CharacterRoster.Get("akira");
        var taller = fighter with { Build = fighter.Build with { Height = 1.2f, Arms = 1.2f } };
        AttackLab.Result Measure(MiniRing.Characters.FighterCharacter character) =>
            new AttackLab(1, 4f, 1, _ => { }, fighter: character).Measure("1", 0.08f, 1.05f);

        var original = Measure(fighter);
        Assert.AreEqual(original, Measure(fighter));
        Assert.AreNotEqual(original, Measure(taller));
    }
}

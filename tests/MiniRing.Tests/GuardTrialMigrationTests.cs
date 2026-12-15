using MiniRing.Arena;
using MiniRing.Training;

namespace MiniRing.Tests;

[TestClass]
public sealed class GuardTrialMigrationTests
{
    [TestMethod]
    public void GuardTrial_MatchesArenaBeforeMigration()
    {
        var root = OrganizationTests.RepoRoot();
        var library = SwordLibraryLab.Load(Path.Combine(root, "docs", "arena", "sword_library.json"));
        var aim = AimLab.Load(Path.Combine(root, "docs", "arena", "aim_tuning.json"));
        var trials = new[] { BodyPartKind.Chest, BodyPartKind.Head }.Select(target =>
        {
            var attack = GuardTrial.KatanaAttack("kesa", target, aim);
            return GuardLab.Run(attack, library, GuardLab.Variants[0], 1, 4f);
        }).ToArray();

        Assert.AreEqual(2, trials.Count(t => t.Struck));
        Assert.AreEqual(8, trials.Sum(t => t.Hits));
        Assert.AreEqual(140, trials.Sum(t => t.Cells));
        Assert.AreEqual(93, trials.Sum(t => t.TorsoCells));
        Assert.AreEqual(47, trials.Sum(t => t.ArmCells));
        Assert.AreEqual(0, trials.Sum(t => t.ClashEpisodes));
    }
}

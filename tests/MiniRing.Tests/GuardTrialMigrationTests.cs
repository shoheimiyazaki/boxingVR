using MiniRing.Arena;
using MiniRing.Bots;
using MiniRing.Motion;
using MiniRing.Training;
using MiniRing.Weapons;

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
        var motion = SwordForms.Katana().Single(m => m.Name == "kesa");
        var technique = new MotionTechnique(motion.Name, WeaponKind.Katana, motion, 0f);
        technique = technique with { Range = StrikeDrill.ReachOf(technique, SwordLibraryLab.ArmReachValue) };
        var trials = new[] { BodyPartKind.Chest, BodyPartKind.Head }.Select(target =>
        {
            var attack = new GuardTrial.Attack("kesa", false, WeaponKind.Katana, true,
                seed => new SwordsmanBot([technique], motion.Frames[0], seed, SwordStance.Rate, rest: 1000f, exact: true,
                    tuning: SwordStance.Tuning, aim: aim) { Aim = target });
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

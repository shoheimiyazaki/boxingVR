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

        // 移す前に測った数（当たり 8・140 セル）は体の版ごとに変わる金型だったので、版に依らない関係で見る（体の版 131 で刀の握りが変わり 68 セルに。
        // CLAUDE.md §4.5「金型を持たない」）: 2 つの的とも斬れる・切ったセルは胴と腕の分を含む・守らない受け手は受けも外しも出さない。構えた刀に相手の刃が
        // 触れるかどうかは構えの形しだいの物理の結果なので数えない（体の版 135 で肘が胸の前へ入らなくなり、刀が体の正面に構わって袈裟の通り道に入った: 刃の触れ合い 0 → 37 回）。
        Assert.AreEqual(2, trials.Count(t => t.Struck));
        Assert.IsTrue(trials.All(t => t.Hits > 0 && t.Cells > 0), "both targets are cut");
        Assert.IsTrue(trials.Sum(t => t.Cells) >= trials.Sum(t => t.TorsoCells) + trials.Sum(t => t.ArmCells), "the torso and arm cells are part of all cut cells");
        Assert.AreEqual(0, trials.Sum(t => t.Blocks + t.Evasions), "the undefended receiver neither blocks nor evades");
    }
}

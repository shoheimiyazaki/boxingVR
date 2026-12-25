using MiniRing.Arena;
using MiniRing.Voxels;

namespace MiniRing.Tests;

/// <summary>
/// 短い棒も届く間合いで打つ（docs/BOJUTSU.md「長柄の振り」）: 間合いは柄から先まで 8 割の所が届く距離なので、腕が型に遅れる分を呑む余りは武器の長さに比例する。
/// 90 cm のステッキは余りが足りず、7 技のうち 4 技が立っている相手の胸の手前を通っていた。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class PolearmReachTests
{
    [TestMethod]
    public void MostCaneMoves_ReachAStandingTarget()
    {
        var jobs = WeaponMoveDrill.Jobs(["cane"], only: null);
        var trials = jobs.AsParallel().AsOrdered().WithDegreeOfParallelism(4).Select(j => WeaponMoveDrill.One(j.Weapon, j.Move, seed: 1)).ToList();
        foreach (var t in trials)
        {
            Console.WriteLine($"{t.Move}: 当たり {t.Hits}・先と胸の隙間 {t.Gap:0.00} m");
        }

        Assert.IsTrue(trials.All(t => t.Started > 0), "出なかった技がある");
        var hit = trials.Count(t => t.Hits > 0);
        Assert.IsTrue(hit * 4 >= trials.Count * 3, $"届いた技が {hit}/{trials.Count}");
    }

    /// <summary>
    /// 刃のある長柄の斬りは、最初の当たりが柄より先（刃の側）で、平でなく刃から入る。手で書いた薙ぎは相手の頭の上を通り過ぎ、構えへ戻る途中の平で触れて「当たり」に
    /// なっていた（刃筋の角 87〜114°。docs/BOJUTSU.md「長柄も左手前」）。
    /// </summary>
    [TestMethod]
    [DataRow("naginata", "glaive-nagi")]
    [DataRow("naginata", "glaive-kubi")]
    [DataRow("naginata", "glaive-oufuku")]
    [DataRow("su-yari", "spear-kiri")]
    [DataRow("halberd", "polehook-ono")]
    public void PolearmCuts_LandWithTheBladeEdgeFirst(string weapon, string move)
    {
        // 踏み込みの止まる間合いは足の拍子で 2 通りに分かれ、拍子は頭の重さのわずかな違いで変わる。打つ人の顔を替えた 12 回の割合で見る（2026-12-25。薙ぎが刃から入るのは、
        // 顔 96 通りで体の版 171 が 58 回・172 が 61 回）。
        const int Faces = 12;
        var trials = Enumerable.Range(0, Faces).AsParallel().AsOrdered().WithDegreeOfParallelism(4).Select(i => WeaponMoveDrill.One(weapon, move, seed: 1, strikerFace: FaceSpec.For($"red{i}"))).ToList();
        Console.WriteLine($"{weapon} {move}: {string.Join(" / ", trials.Select(t => t.Where.Split(' ')[0]))}");
        var design = MiniRing.Weapons.WeaponDesign.Find(MiniRing.Weapons.WeaponLibrary.Get(weapon).Kind)!;
        var neck = (design.Handle.Max - design.Grip.X) / (design.Tip.X - design.Grip.X); // 柄の終わり（握り 0・先 1）
        var edge = trials.Count(t => t.Hits > 0 && First(t.Where) is var (at, angle) && at > neck && angle < 45f); // 柄でなくその先で、平でなく刃から（0 = 刃、90 = 平）
        Assert.IsGreaterThanOrEqualTo(Faces / 3, edge, "最初の当たりが刃の側で、刃から入った回");
    }

    /// <summary>最初の当たりの、武器の上の位置（握り 0・先 1）と刃筋の角 [°]。</summary>
    private static (float At, float Angle) First(string where)
    {
        var first = where.Split(' ')[0].Split('×', '@');
        return (float.Parse(first[0], System.Globalization.CultureInfo.InvariantCulture), float.Parse(first[2], System.Globalization.CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// 突きは先から胴に刺さる。前は触れた最初の 1 歩で壊れたセルだけを数えて「刺さらない」に見え、狙いは頭（頭蓋骨で止まる）へ行っていた（docs/BOJUTSU.md「突きは刺さっていた」）。
    /// </summary>
    [TestMethod]
    [DataRow("su-yari", "spear-nidan")]
    [DataRow("trident", "fork-nidan")]
    public void PolearmThrusts_PierceTheTrunk(string weapon, string move)
    {
        var trial = WeaponMoveDrill.One(weapon, move, seed: 1);
        Console.WriteLine($"{weapon} {move}: {trial.Zones} {trial.Cells} セル {trial.Where}");
        var first = trial.Where.Split(' ')[0].Split('×', '@');
        Assert.IsGreaterThan(0.9f, float.Parse(first[0], System.Globalization.CultureInfo.InvariantCulture), "先から当たる");
        Assert.IsTrue(trial.Zones.StartsWith("Chest", StringComparison.Ordinal) || trial.Zones.StartsWith("Abdomen", StringComparison.Ordinal), trial.Zones);
        Assert.IsGreaterThan(50f, trial.Cells, "刺さる");
    }
}

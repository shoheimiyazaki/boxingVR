using MiniRing.Materials;
using MiniRing.Replay;
using MiniRing.Venues;

namespace MiniRing.Tests;

/// <summary>
/// プレス工場（docs/plans/STAGES_PLAN.md 段 S1b）: 動く床（ベルト）が体を運ぶこと、プレスの板が体を挟んで、<b>応力（板の力 ÷ 押している面積）と材質の強さの比べ</b>だけで
/// 潰れること（潰れたセルの強さは応力以下・届かなければ板が止まる・力の上限を上げれば骨まで）、記録 → 再生で試合が再現すること。
/// 数値の「金型」は持たない: 同じビルドの中の比較と、物理の不変量（応力 ≥ 潰れた材質の強さ）で書く。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class PressFactoryTests
{
    private const float Dt = 1f / 240f;

    private static BoxingCorners Standing(Venue venue) =>
        new BoxingCorners("bout", s => new StationaryControl(Bots.BotCatalog.Create("swarmer", s)), s => new StationaryControl(Bots.BotCatalog.Create("champion", s)), VoxelGloves: true) with { Venue = venue };

    /// <summary>赤をプレスの真下に、青を離れた所に立たせる（どちらも足を動かさない）。</summary>
    private static Venue UnderPress(float pistonArea, bool belt = true) =>
        VenueCatalog.Get("press-factory") with
        {
            Starts = [[0f, 0f, 0f], [-3.5f, 0f, 0f]],
            Presses = [VenueCatalog.Get("press-factory").Presses![0] with { PistonArea = pistonArea }],
            Pieces = [.. VenueCatalog.Get("press-factory").Pieces.Select(p => belt ? p : p with { Belt = null })],
        };

    private sealed record Outcome(List<PressCrush> Crushes, bool StalledSeen, float StalledStress, float MinPlateHeight, float TopStallStrength);

    private static Outcome Run(Venue venue, float seconds)
    {
        using var game = new BoxingGame(seed: 1, corners: Standing(venue));
        var crushes = new List<PressCrush>();
        var stalled = false;
        var stalledStress = float.PositiveInfinity;
        var minPlate = float.PositiveInfinity;
        for (var i = 0; i < (int)(seconds / Dt); i++)
        {
            game.Step(default, Dt);
            crushes.AddRange(game.PressCrushes);
            if (game.Presses.Count > 0)
            {
                var view = game.Presses[0];
                minPlate = MathF.Min(minPlate, view.Center.Y - view.Half.Y);
                if (view.Stalled && view.Area > 0f)
                {
                    stalled = true;
                    stalledStress = MathF.Min(stalledStress, view.Stress);
                }
            }
        }

        return new Outcome(crushes, stalled, stalledStress, minPlate, MaterialTable.Bone.Strength);
    }

    /// <summary>
    /// 潰れる条件そのもの: 潰れたセルの材質の強さは、そのときの応力以下（強さに届かない材質は潰れない）。種類で分けず、どの部位・どの歩でも成り立つ。
    /// 胴を広く押した応力は骨の強さに届かず、板は押し返されて止まる（stalled）。
    /// </summary>
    [TestMethod]
    public void Press_CrushesOnlyWhatItsStressReaches_AndStallsOnBone()
    {
        var outcome = Run(UnderPress(0.012f), 4.5f);
        Assert.IsNotEmpty(outcome.Crushes, "the plate comes down on the standing fighter and crushes something");
        foreach (var crush in outcome.Crushes)
        {
            Assert.IsLessThanOrEqualTo(crush.Stress, crush.MaxStrength, $"{crush.Part}: a cell is crushed only if the stress reaches its strength");
        }

        Assert.IsTrue(outcome.StalledSeen, "pressing a broad area, the stress falls short of bone and the hydraulics are pushed back");
        Assert.IsLessThan(outcome.TopStallStrength, outcome.StalledStress, "while stalled, the stress is below the bone strength");
    }

    /// <summary>会場のファイルの油圧のまま（実物の MN 級）、立っている選手は板に潰されて骨まで壊れる（板が押し返されて止まり、ほとんど壊れない値ではない）。</summary>
    [TestMethod]
    public void FactoryPress_AsShipped_CrushesBoneOfAStandingFighter()
    {
        var shipped = VenueCatalog.Get("press-factory").Presses![0];
        var crushes = Run(UnderPress(shipped.PistonArea), 4.5f).Crushes;
        Assert.IsTrue(crushes.Any(c => c.MaxStrength >= MaterialTable.Bone.Strength), "the shipped press reaches bone");
        Assert.IsGreaterThan(200, crushes.Sum(c => c.Cells), "a lot of the body is crushed, not a few cells");
    }

    /// <summary>力の上限を材質の強さと比べる: 力が小さいほど潰れるセルは少なく、骨まで届く力は大きい力だけ。</summary>
    [TestMethod]
    public void ForceLimit_DecidesHowFarTheCrushGoes()
    {
        var weak = Run(UnderPress(0.0004f), 4.5f).Crushes;
        var normal = Run(UnderPress(0.012f), 4.5f).Crushes;
        var strong = Run(UnderPress(0.6f), 4.5f).Crushes;
        var bone = MaterialTable.Bone.Strength;
        Assert.IsLessThanOrEqualTo(normal.Sum(c => c.Cells), weak.Sum(c => c.Cells), "a weaker press crushes no more");
        Assert.IsLessThan(strong.Sum(c => c.Cells), normal.Sum(c => c.Cells), "a stronger press crushes more");
        Assert.IsTrue(weak.All(c => c.MaxStrength < bone), "a feeble press never crushes bone");
        Assert.IsTrue(strong.Any(c => c.MaxStrength >= bone), "a very strong press crushes bone as well");
    }

    /// <summary>ベルトは足の摩擦で立つ体を運ぶ（ベルトを止めた同じ会場より、赤が東へ進む）。</summary>
    [TestMethod]
    public void Belt_CarriesAStandingFighter()
    {
        static float EndX(bool belt)
        {
            var venue = VenueCatalog.Get("press-factory") with
            {
                Presses = null,
                Starts = [[-1.5f, 0f, 0f], [-3.5f, 0f, 0f]],
                Pieces = [.. VenueCatalog.Get("press-factory").Pieces.Select(p => belt ? p : p with { Belt = null })],
            };
            using var game = new BoxingGame(seed: 1, corners: Standing(venue));
            for (var i = 0; i < 240 * 3; i++)
            {
                game.Step(default, Dt);
            }

            return game.Player.PelvisPosition.X;
        }

        var carried = EndX(true);
        var still = EndX(false);
        Assert.IsGreaterThan(still + 0.2f, carried, $"belt {carried:0.00} vs still floor {still:0.00}");
    }

    /// <summary>プレス工場の試合も、記録 → 再生で全チェックサムがビット単位で一致する（板の動きも決定的）。</summary>
    [TestMethod]
    public void FactoryMatch_Replays()
    {
        var venue = UnderPress(0.012f);
        using var game = new BoxingGame(corners: Bots.BotCatalog.Corners("boxer") with { RedBotStyle = Bots.BotCatalog.Swarmer, Venue = venue });
        using var stream = new MemoryStream();
        using (var recorder = new ReplayRecorder(stream, game, "test"))
        {
            for (var i = 0; i < ReplayRecorder.ChecksumInterval * 5; i++)
            {
                recorder.Step(game, default, 1f / 60f);
            }
        }

        var data = ReplayFile.Read(new MemoryStream(stream.ToArray()));
        Assert.AreEqual(venue, data.Header.Corners.Venue);
        var result = ReplayPlayer.Verify(data);
        Assert.IsTrue(result.Reproduced, $"first divergence: {result.FirstDivergence}");
    }
}

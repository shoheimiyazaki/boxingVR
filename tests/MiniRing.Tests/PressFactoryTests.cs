using MiniRing.Materials;
using MiniRing.Replay;
using MiniRing.Venues;

namespace MiniRing.Tests;

/// <summary>
/// プレス工場（docs/plans/STAGES_PLAN.md 段 S1b）: 動く床（ベルト）が体を意識の薄さに応じて運び、気を失った体をプレスまで運ぶこと、プレスの板が体を挟んで、<b>応力（板の力 ÷ 押している面積）と材質の強さの比べ</b>だけで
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

    /// <summary>力の上限を材質の強さと比べる: 力が小さいほど潰れるセルは少なく、広く押して骨まで届く力は大きい力だけ。</summary>
    [TestMethod]
    public void ForceLimit_DecidesHowFarTheCrushGoes()
    {
        var weak = Run(UnderPress(0.0004f), 4.5f).Crushes;
        var normal = Run(UnderPress(0.012f), 4.5f).Crushes;
        var strong = Run(UnderPress(0.6f), 4.5f).Crushes;
        var bone = MaterialTable.Bone.Strength;
        Assert.IsLessThanOrEqualTo(normal.Sum(c => c.Cells), weak.Sum(c => c.Cells), "a weaker press crushes no more");
        Assert.IsLessThan(strong.Sum(c => c.Cells), normal.Sum(c => c.Cells), "a stronger press crushes more");
        // 弱い板（10 kN）も、触れた所が狭ければ（骨の強さなら 10 cm² 未満: 頭頂に触れた瞬間の 8 cm² で 12 MPa）骨に届く。広く押した所では届かないので、強い板よりずっと少ない。
        int BoneCells(IEnumerable<PressCrush> crushes) => crushes.Where(c => c.MaxStrength >= bone).Sum(c => c.Cells);
        Assert.IsLessThan(0.05f * BoneCells(strong), BoneCells(weak), "a feeble press reaches bone only where it touches a tiny area");
        Assert.IsTrue(strong.Any(c => c.MaxStrength >= bone), "a very strong press crushes bone as well");
    }

    /// <summary>プレスの無い長いベルト（速さは会場のファイルのまま）の上で、意識を保った 3 秒間に、足を動かさない赤が流される速さ [m/s]。</summary>
    private static float Drift(float consciousness)
    {
        var factory = VenueCatalog.Get("press-factory");
        var belt = factory.Pieces.First(p => p.Belt is not null);
        var venue = factory with
        {
            Presses = null,
            Starts = [[0f, 0f, 0f], [-6f, 0f, 0f]],
            Pieces = [belt with { Center = [0f, belt.Center[1], 0f], Half = [12f, belt.Half[1], 3f] }],
        };
        using var game = new BoxingGame(seed: 1, corners: Standing(venue));
        var from = 0f;
        for (var i = 0; i < 240 * 5; i++)
        {
            game.Player.Concussion = 1f - consciousness;
            game.Step(default, Dt);
            if (i == (240 * 2) - 1)
            {
                from = game.Player.CenterOfMass.X;
            }
        }

        return (game.Player.CenterOfMass.X - from) / 3f;
    }

    private static readonly float[] FadingConsciousness = [1f, 0.6f, 0.4f, 0f];

    /// <summary>意識のはっきりした選手はベルトの上で立ち位置を保ち、意識が薄れるほど速く流され、気を失って倒れた体はほぼベルトの速さで運ばれる（種類の分岐なしに連続）。</summary>
    [TestMethod]
    public void Belt_CarriesMore_AsConsciousnessFades()
    {
        var speed = VenueCatalog.Get("press-factory").Pieces.First(p => p.Belt is not null).BeltVelocity.X;
        var drifts = FadingConsciousness.Select(Drift).ToArray();
        for (var i = 1; i < drifts.Length; i++)
        {
            Assert.IsGreaterThan(drifts[i - 1], drifts[i], $"less conscious, carried faster: {string.Join(", ", drifts)}");
        }

        // 意識のはっきりした選手はベルトに運ばれず、逆らって歩きすぎてもベルトより遅い。2026-12-25 に顔を 12 通りに替えて測ると、体の版 171・172 とも −0.11〜−0.19 m/s
        //（上流へ歩きすぎる。前の「速さの大きさが 0.4 倍未満」は、171 でも 1 つの顔だけで通っていた）。
        Assert.IsLessThan(0.1f * speed, drifts[0], $"a clear-headed fighter is not carried: {drifts[0]:0.00} m/s on a {speed:0.00} m/s belt");
        Assert.IsGreaterThan(-speed, drifts[0], $"nor does he run up the belt: {drifts[0]:0.00} m/s on a {speed:0.00} m/s belt");
        Assert.IsGreaterThan(0.7f * speed, drifts[^1], $"a knocked-out body rides the belt: {drifts[^1]:0.00} m/s on a {speed:0.00} m/s belt");
    }

    /// <summary>会場のファイルのまま、気を失い続ける選手は、ベルトのどこで倒れても（横へこぼれず、数えて終わらず）プレスまで運ばれて潰される。</summary>
    [TestMethod]
    [DataRow(-6f, -0.9f)]
    [DataRow(-4.4f, 0f)]
    [DataRow(-3f, 0.9f)]
    public void AKnockedOutFighter_RidesIntoThePress(float x, float z)
    {
        var venue = VenueCatalog.Get("press-factory") with { Starts = [[x, 0f, z], [-7.2f, 0f, -z]] };
        using var game = new BoxingGame(seed: 2, corners: Standing(venue));
        var crushed = false;
        for (var i = 0; i < 240 * 40 && !game.RoundOver; i++)
        {
            game.Player.Concussion = MathF.Max(game.Player.Concussion, 1f);
            game.Step(default, Dt);
            crushed |= game.PressCrushes.Any(c => c.Victim == game.Player);
        }

        Assert.IsTrue(crushed, $"the plate reaches the body (ended at x {game.Player.PelvisPosition.X:0.00}, {game.Message})");
        Assert.IsTrue(game.Player.IsDead, $"and it decides the bout: {game.Message}");
    }

    /// <summary>数えない会場（<see cref="Venue.Count"/> が偽）では、倒れたまま動かない体を 10 カウント・静止の K.O. で終わらせない。同じ会場で数えれば終わる。</summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void OnlyACountingVenue_EndsTheBoutOnACount(bool count)
    {
        var factory = VenueCatalog.Get("press-factory");
        Assert.IsFalse(factory.Count, "the factory does not count: the press decides");
        var venue = factory with { Count = count, Presses = null, Pieces = [.. factory.Pieces.Select(p => p with { Belt = null })] };
        using var game = new BoxingGame(seed: 1, corners: Standing(venue));
        for (var i = 0; i < 240 * 22 && !game.RoundOver; i++)
        {
            game.Player.Concussion = MathF.Max(game.Player.Concussion, 1f);
            game.Step(default, Dt);
        }

        Assert.AreEqual(count, game.RoundOver, game.Message);
        Assert.IsFalse(game.Player.IsDead);
    }

    /// <summary>ボットどうしの試合: 立っていて意識のはっきりした選手は、平均ではベルトに運ばれない（ベルトの速さの 1/3 未満）。</summary>
    [TestMethod]
    public void ClearHeadedFighters_HoldTheirGroundInABout()
    {
        var venue = VenueCatalog.Get("press-factory");
        var (travel, time) = (0f, 0f);
        for (var seed = 1; seed <= 3; seed++)
        {
            using var game = new BoxingGame(null, seed, Bots.BotCatalog.Corners("swarmer") with { Player = s => Bots.BotCatalog.Create("champion", s), PlayerName = "champion", Venue = venue });
            for (var i = 0; i < 240 * 30 && !game.RoundOver; i++)
            {
                var before = (Red: game.Player.CenterOfMass.X, Blue: game.Cpu.CenterOfMass.X);
                game.Step(default, Dt);
                foreach (var (fighter, x) in new[] { (game.Player, before.Red), (game.Cpu, before.Blue) })
                {
                    if (fighter.State == FighterState.Standing && fighter.Faintness < 0.1f)
                    {
                        travel += fighter.CenterOfMass.X - x;
                        time += Dt;
                    }
                }
            }
        }

        var belt = venue.Pieces.First(p => p.Belt is not null).BeltVelocity.X;
        Assert.IsGreaterThan(20f, time, "enough clear-headed fighting to judge");
        Assert.IsLessThan(belt / 3f, MathF.Abs(travel / time), $"mean drift {travel / time:+0.00;-0.00} m/s over {time:0} s on a {belt:0.00} m/s belt");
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

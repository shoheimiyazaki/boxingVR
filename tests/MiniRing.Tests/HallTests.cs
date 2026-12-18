using MiniRing.Arena.Hall;
using MiniRing.Characters;

namespace MiniRing.Tests;

/// <summary>
/// 殿堂のランキング（docs/plans/LADDER_PLAN.md の L1）: レーティングは記録の順に依らず強さの順を保ち、関門は上位の全員を上回ったときだけ通し、
/// 凍結は id を替えて育ちの記録を足し、名簿の id は断る。試合は回さない（速い）。
/// </summary>
[TestClass]
public sealed class HallTests
{
    private static readonly double[] ExpectedMine = [25d, 5d];
    private static readonly double[] ExpectedTheirs = [7.5d, 25d];
    private static readonly double[] ExpectedWin = [1d, 0.25d];

    private static List<HallRating.Result> Games(string a, string b, int aWins, int bWins, int draws)
        => [.. Enumerable.Repeat(new HallRating.Result(a, b, 1d), aWins),
            .. Enumerable.Repeat(new HallRating.Result(a, b, 0d), bWins),
            .. Enumerable.Repeat(new HallRating.Result(a, b, 0.5d), draws)];

    [TestMethod]
    public void Rating_OrdersByStrength_AndDoesNotDependOnTheOrderOfBouts()
    {
        var games = Games("a", "b", 7, 1, 0).Concat(Games("b", "c", 6, 2, 0)).Concat(Games("a", "c", 8, 0, 0)).ToList();
        var r = HallRating.Fit(["a", "b", "c"], games);
        Assert.IsTrue(r["a"] > r["b"] && r["b"] > r["c"], $"a {r["a"]:0} b {r["b"]:0} c {r["c"]:0}");
        var reversed = HallRating.Fit(["c", "b", "a"], Enumerable.Reverse(games).ToList());
        foreach (var n in new[] { "a", "b", "c" })
        {
            Assert.AreEqual(r[n], reversed[n], 1e-9, n);
        }
    }

    [TestMethod]
    public void Rating_IsSymmetric_ForEvenResults_AndFiniteForAPlayerWhoNeverWins()
    {
        var even = HallRating.Fit(["a", "b"], Games("a", "b", 3, 3, 2));
        Assert.AreEqual(even["a"], even["b"], 1e-9);
        Assert.AreEqual(HallRating.AnchorElo, even["a"], 1e-6, "even players with the anchor prior sit at the anchor");
        var lopsided = HallRating.Fit(["a", "b", "idle"], Games("a", "b", 10, 0, 0));
        Assert.IsTrue(double.IsFinite(lopsided["b"]) && lopsided["b"] < HallRating.AnchorElo);
        Assert.AreEqual(HallRating.AnchorElo, lopsided["idle"], 1e-6, "a member without bouts stays at the anchor");
        Assert.IsTrue(HallRating.Expected(lopsided["a"], lopsided["b"]) > 0.8);
    }

    [TestMethod]
    public void Gate_Passes_OnlyWhenEveryTopOpponentIsBeaten()
    {
        double[] Noise(double baseValue) => [.. Enumerable.Range(0, 20).Select(i => baseValue + ((i % 5) - 2))];
        var clear = HallGate.Judge([("x", Noise(30), Noise(10), Noise(0.8)), ("y", Noise(25), Noise(12), Noise(0.7))]);
        Assert.IsTrue(clear.Passed);
        Assert.AreEqual(0.025, clear.Alpha, 1e-12, "Bonferroni over two opponents");
        var oneMissed = HallGate.Judge([("x", Noise(30), Noise(10), Noise(0.8)), ("y", Noise(12), Noise(12), Noise(0.5))]);
        Assert.IsFalse(oneMissed.Passed, "an even match against one of the top members keeps the hall as it is");
    }

    [TestMethod]
    public void GateSample_PairsBothCornersOfEachSeed()
    {
        HallStore.Bout B(string red, string blue, int seed, int winner, double rs, double bs) => new("gate", red, blue, seed, 45f, winner, rs, bs, 0, 0, 0);
        var results = new[] { B("c", "o", 7, 1, 30, 10), B("o", "c", 7, -1, 5, 20), B("c", "o", 8, 0, 10, 10), B("o", "c", 8, 1, 40, 0) };
        var (_, mine, theirs, win) = HallCommand.GateSample("c", "o", [7, 8], results);
        CollectionAssert.AreEqual(ExpectedMine, mine);
        CollectionAssert.AreEqual(ExpectedTheirs, theirs);
        CollectionAssert.AreEqual(ExpectedWin, win);
    }

    [TestMethod]
    public void Admit_FreezesACopyWithTheNewId_RecordsTheGrowth_AndRefusesRosterIds()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"hall-{Guid.NewGuid():N}");
        try
        {
            var source = Path.Combine(dir, "jin-src.json");
            Directory.CreateDirectory(dir);
            File.WriteAllText(source, CharacterFile.Write(CharacterRoster.Get("jin") with { Id = "jin-src" }));
            var store = HallStore.Create(Path.Combine(dir, "hall"), "katana", 45f);
            var frozen = store.Admit(source, "jin-k0", 0, null, "founder", new System.Text.Json.Nodes.JsonObject { ["kind"] = "hall" });
            Assert.AreEqual("jin-k0", frozen.Id);
            Assert.AreEqual(CharacterRoster.Get("jin").Build, frozen.Build, "the body is not touched");
            Assert.IsTrue(frozen.Record.Any(r => r["kind"]?.GetValue<string>() == "hall"));
            var reopened = HallStore.Open(Path.Combine(dir, "hall"));
            Assert.AreEqual("jin-k0", reopened.Hall.Members.Single().Id);
            Assert.ThrowsExactly<ArgumentException>(() => reopened.Admit(source, "jin", 1, null, "", []));
            Assert.ThrowsExactly<InvalidOperationException>(() => reopened.Admit(source, "jin-k0", 1, null, "", []));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [TestMethod]
    public void CurrentBouts_DropBoutsFromOtherVersions()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"hall-{Guid.NewGuid():N}");
        try
        {
            var store = HallStore.Create(dir, "katana", 45f);
            store.Append([
                new HallStore.Bout("fill", "a", "b", 1, 45f, 1, 1, 0, Fighter.BodyVersion, Materials.MaterialTable.Version, Bots.BoxerBot.LogicVersion),
                new HallStore.Bout("fill", "a", "b", 1, 45f, 1, 1, 0, Fighter.BodyVersion - 1, Materials.MaterialTable.Version, Bots.BoxerBot.LogicVersion),
            ]);
            Assert.AreEqual(1, store.CurrentBouts().Count, "a bout from an older body is another match and is not mixed into the ratings");
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [TestMethod]
    public void GateSeeds_NeverRepeat_AcrossGates_AndStayAwayFromTheRoundRobinSeeds()
    {
        var first = HallCommand.GateSeeds(1, 40);
        var second = HallCommand.GateSeeds(2, 40);
        Assert.AreEqual(0, first.Intersect(second).Count(), "a failed gate does not hand its seeds to the next challenger");
        Assert.IsTrue(first.Min() > 1000, "round-robin seeds start at 1");
    }

    [TestMethod]
    public void NewIds_AreChecked_BeforeAnyBoutIsRun()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"hall-{Guid.NewGuid():N}");
        try
        {
            var store = HallStore.Create(dir, "katana", 45f);
            store.Append([new HallStore.Bout("gate", "failed-one", "x", 701000, 45f, -1, 0, 1, 0, 0, 0)]);
            Assert.ThrowsExactly<ArgumentException>(() => store.ValidateNewId("jin"));
            Assert.ThrowsExactly<InvalidOperationException>(() => store.ValidateNewId("failed-one"), "a failed challenger's id is not reused: its old bouts would join the new fighter's rating");
            store.ValidateNewId("fresh-one");
            Assert.AreEqual(1, store.TakeGate());
            Assert.AreEqual(2, HallStore.Open(dir).TakeGate(), "the gate counter is saved before the bouts run");
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [TestMethod]
    public void Admit_RefusesALeftoverMemberFolder()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"hall-{Guid.NewGuid():N}");
        try
        {
            Directory.CreateDirectory(dir);
            var source = Path.Combine(dir, "jin-src.json");
            File.WriteAllText(source, CharacterFile.Write(CharacterRoster.Get("jin") with { Id = "jin-src" }));
            var store = HallStore.Create(Path.Combine(dir, "hall"), "katana", 45f);
            Directory.CreateDirectory(Path.GetDirectoryName(store.MemberPath("jin-k9"))!);
            File.WriteAllText(store.MemberPath("jin-k9"), "left over");
            Assert.ThrowsExactly<InvalidOperationException>(() => store.Admit(source, "jin-k9", 1, null, "", []));
            Assert.AreEqual("left over", File.ReadAllText(store.MemberPath("jin-k9")), "the leftover is neither overwritten nor deleted");
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}

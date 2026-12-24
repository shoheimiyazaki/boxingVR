using System.Numerics;
using MiniRing.Bots;
using MiniRing.Characters;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>多足（ガルヴァ・オルグド）の虫の足の運び（2026-12-24、docs/CHARACTERS.md §14）: 人より大幅に速く走り、着いた足は床に留まり、腰は沈まず、止まれば足踏みも止まる。</summary>
[TestClass]
[TestCategory("slow")]
public sealed class InsectGaitTests
{
    private const float Dt = 1f / 240f;

    [TestMethod]
    [DataRow("galva")]
    [DataRow("orgud")]
    public void Runs_MuchFasterThanAHuman_WithThePlantedFeetHeldAndTheBodyUp(string id)
    {
        var human = Dash("marcus");
        var beast = Dash(id);
        Console.WriteLine($"{id}: {beast}, marcus: {human}");
        Assert.IsGreaterThan(2f * human.Distance, beast.Distance, "0.9 秒の走りで人の 2 倍より遠くへ");
        Assert.AreEqual(FighterState.Standing, beast.State);
        Assert.IsGreaterThan(0.75f, beast.LowestShare, "走る間も腰が立つ高さから沈まない（脚が裏返って引きずられない）");
        Assert.IsLessThan(0.08f, beast.Drift, "1 歩の間に着いた足がずれる距離の中央値（脚の長さに対する割合）");
    }

    [TestMethod]
    [DataRow("galva")]
    [DataRow("orgud")]
    public void AfterTheRun_TheFeetStopStepping(string id)
    {
        using var game = CreateGame(id);
        var f = game.Player;
        Run(game, Vector3.Zero, 1f);
        Run(game, Vector3.UnitZ, 0.6f);
        Run(game, Vector3.Zero, 4f);
        var steps = f.Cpg!.Steps;
        Run(game, Vector3.Zero, 1f);
        Assert.AreEqual(steps, f.Cpg.Steps, "定位置にある足を持ち上げ続けない");
        Assert.IsFalse(f.Cpg.Active);
    }

    /// <summary>全力で走っては止まり、逆へ向き直るのを繰り返しても、転ばず、着地を「床に落ちた衝撃」と数えて脚が切れることも無い（2026-12-24 の 2 つの不具合）。</summary>
    [TestMethod]
    [DataRow("galva")]
    [DataRow("orgud")]
    public void RunningBackAndForth_NeitherFallsNorBreaksItsOwnLegs(string id)
    {
        using var game = CreateGame(id);
        var f = game.Player;
        Run(game, Vector3.Zero, 1f);
        for (var lap = 0; lap < 6; lap++)
        {
            var way = Vector3.Normalize(new Vector3(lap % 2 == 0 ? 1f : -1f, 0f, lap % 2 == 0 ? 0.3f : -0.3f));
            for (var i = 0; i < 240 * 1.2f; i++)
            {
                game.Step(new BoxingInput(Guard(f, i < 120 ? way : Vector3.Zero, way), Blue: Guard(game.Cpu, Vector3.Zero, -Vector3.UnitZ)), Dt);
                Assert.AreEqual(FighterState.Standing, f.State, $"{lap} 回目の走り、{i * Dt:0.00} 秒: {f.LastFallCause}");
                Assert.IsEmpty(game.RecentSevers, "走るだけで体は切れない");
            }
        }
    }

    /// <summary>脚を全部失っても、移動の速さは 0 にならず（ベルトの踏ん張りが 0 で割らない）、体の状態は有限のまま。</summary>
    [TestMethod]
    public void WithoutLegs_TheSpeedStaysPositiveAndTheBodyFinite()
    {
        using var game = CreateGame("galva");
        var f = game.Player;
        Run(game, Vector3.Zero, 0.5f);
        for (var i = 0; i < f.LegCount; i++)
        {
            GameWarmup.Sever(game, f, f.GetLegChain(i).Thigh, boneOnly: false);
        }

        Run(game, Vector3.UnitZ, 2f);
        Assert.IsGreaterThan(0f, f.WalkSpeed);
        Assert.IsTrue(float.IsFinite(f.PelvisPosition.LengthSquared()));
    }

    [TestMethod]
    [DataRow("galva")]
    [DataRow("orgud")]
    public void KnockedOver_ItGetsUpAgain(string id)
    {
        using var game = CreateGame(id);
        var f = game.Player;
        Run(game, Vector3.Zero, 1f);
        game.World.ApplyAngularImpulse(f.Parts.Pelvis, Vector3.UnitZ * (f.TotalMass * f.LegLength * f.LegLength * 6f)); // 4 では、脚の間隔の広い体（体 167）は踏みとどまる
        var fell = false;
        var up = -1f;
        for (var i = 0; i < 240 * 12 && up < 0f; i++)
        {
            Step(game, Vector3.Zero);
            fell |= f.State != FighterState.Standing;
            up = fell && f.State == FighterState.Standing ? i * Dt : up;
        }

        Console.WriteLine($"{id}: fell {fell}, up at {up:0.00} s");
        Assert.IsTrue(fell, "倒れるほど強く回した");
        Assert.IsGreaterThan(0f, up, "起き上がる");
    }

    [TestMethod]
    public void ClawAboveTheFloor_KeepsItsLengthAndHeading()
    {
        var blade = new ClawSegment(new Vector3(0.2f, -0.3f, 0.4f), new Vector3(0.3f, -1.1f, 0.7f), Vector3.UnitX);
        var lifted = blade.Above(-0.6f);
        Assert.AreEqual(-0.6f, lifted.Tip.Y, 1e-4f);
        Assert.AreEqual((blade.Tip - blade.Root).Length(), (lifted.Tip - lifted.Root).Length(), 1e-4f);
        Assert.AreEqual(0.1f / 0.3f, (lifted.Tip.X - lifted.Root.X) / (lifted.Tip.Z - lifted.Root.Z), 1e-4f, "水平の向き");
        Assert.AreEqual(blade, blade.Above(-2f), "床より上の刃は変えない");
        Assert.IsGreaterThanOrEqualTo(-0.1f, blade.Above(-0.1f).Root.Y, "刃元が低ければ刃元も上げる");
    }

    private readonly record struct DashResult(float Distance, float LowestShare, float Drift, FighterState State);

    private static DashResult Dash(string id)
    {
        using var game = CreateGame(id);
        var f = game.Player;
        Run(game, Vector3.Zero, 1.5f);
        var from = f.PelvisPosition;
        var stand = from.Y - BoxingGame.RingSurfaceHeight;
        var lowest = stand;
        var legs = f.Cpg?.Count ?? 0;
        var planted = new Vector3?[legs];
        var last = new Vector3[legs];
        var drifts = new List<float>();
        for (var i = 0; i < (int)(0.9f / Dt); i++)
        {
            Step(game, Vector3.UnitZ);
            lowest = MathF.Min(lowest, f.PelvisPosition.Y - BoxingGame.RingSurfaceHeight);
            for (var l = 0; l < legs; l++)
            {
                var toe = game.World.GetState(f.LegToeBody(l)).Position with { Y = 0f };
                if (!f.Cpg!.IsSwinging(l))
                {
                    planted[l] ??= toe;
                }
                else if (planted[l] is { } start)
                {
                    drifts.Add(Vector3.Distance(start, last[l]));
                    planted[l] = null;
                }

                last[l] = toe;
            }
        }

        var moved = (f.PelvisPosition - from) with { Y = 0f };
        drifts.Sort();
        return new DashResult(moved.Length(), lowest / stand, drifts.Count == 0 ? 0f : drifts[drifts.Count / 2] / f.LegLength, f.State);
    }

    private static BoxingGame CreateGame(string id)
    {
        var c = CharacterRoster.Get(id);
        return new BoxingGame(seed: 1, corners: BotCatalog.Corners("boxer") with
        {
            PlayerBody = c.Build, PlayerWear = c.Wear, PlayerLook = c.Look, PlayerFaceSpec = c.Face,
            Ring = new RingLayout(10f, 6f), ExternalBlue = true, Referee = false,
        });
    }

    private static void Run(BoxingGame game, Vector3 move, float seconds)
    {
        for (var i = 0; i < (int)(seconds / Dt); i++)
        {
            Step(game, move);
        }
    }

    private static void Step(BoxingGame game, Vector3 move) =>
        game.Step(new BoxingInput(Guard(game.Player, move, Vector3.UnitZ), Blue: Guard(game.Cpu, Vector3.Zero, -Vector3.UnitZ)), Dt);

    private static FighterCommand Guard(Fighter f, Vector3 move, Vector3 face) => new(move, face,
        new HandCommand(AiControl.Guard(Hand.Left, f.ArmReach), false), new HandCommand(AiControl.Guard(Hand.Right, f.ArmReach), false));
}

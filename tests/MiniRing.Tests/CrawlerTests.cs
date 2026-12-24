using System.Numerics;
using MiniRing.Bots;
using MiniRing.Gimmicks.Kinds;
using MiniRing.Replay;
using MiniRing.Venues;

namespace MiniRing.Tests;

/// <summary>這う小さな生き物（ジュルグ、docs/XENOBIOLOGY.md §7）: 大きさ・人への害・身の守り方・決定性。</summary>
[TestClass]
public sealed class CrawlerTests
{
    private const float Dt = 1f / 60f;

    private static CrawlAnimal Julgu => ((CrawlSpec)VenueCatalog.Get("hatchery").Gimmicks![0].Spec).Animal;

    private static BoxingCorners Corners(CrawlAnimal? animal = null, bool stand = true)
    {
        var venue = VenueCatalog.Get("hatchery");
        if (animal is not null)
        {
            venue = venue with { Gimmicks = [.. venue.Gimmicks!.Select(g => g with { Spec = (CrawlSpec)g.Spec with { Animal = animal } })] };
        }

        var corners = BotCatalog.Corners("swarmer") with { Venue = venue, Referee = false };
        return stand ? corners with { Player = _ => new StandGuard(), Cpu = _ => new StandGuard() } : corners with { Player = s => BotCatalog.Create("boxer", s), PlayerName = "boxer" };
    }

    private static CrawlSighting[] Animals(BoxingGame game) => [.. game.GimmickStates<IReadOnlyList<CrawlSighting>>().SelectMany(s => s)];

    private static float Flesh(Fighter f) => f.Voxels!.Parts.Sum(p => p.Body.Grid.FilledCount * p.Body.Grid.CellVolume) + (f.Voxels.Face is { } face ? face.Body.Grid.FilledCount * face.Body.Grid.CellVolume : 0f);

    [TestMethod]
    public void Values_AreAThirtyCentimetreAnimal_AndBadOnesAreRefused()
    {
        Assert.AreEqual(0.3f, Julgu.Length, 0.03f);
        Assert.IsLessThan(0.5f, Julgu.Volume * CrawlAnimal.Density, "腹が空なら 0.5 kg 未満");
        Assert.ThrowsExactly<ArgumentException>(() => (Julgu with { Length = 3f }).Validate("x"));
        Assert.ThrowsExactly<ArgumentException>(() => (Julgu with { Grip = float.NaN }).Validate("x"));
    }

    /// <summary>立っている人に登り、肉を食い、血を失わせる。食べた肉は、減った体の肉を超えない（どこからも湧かない）。体の長さは這っても跳んでも保つ。</summary>
    [TestMethod]
    [TestCategory("slow")]
    public void Climbs_Eats_AndBleedsAHuman()
    {
        using var game = new BoxingGame(null, 1, Corners());
        for (var i = 0; i < 30; i++)
        {
            game.Step(default, Dt);
        }

        var before = Flesh(game.Player) + Flesh(game.Cpu);
        var rode = false;
        var longest = new Dictionary<CrawlMood, float>();
        for (var i = 0; i < 60 * 20; i++)
        {
            game.Step(default, Dt);
            foreach (var a in Animals(game).Where(a => a.Mood is not (CrawlMood.Egg or CrawlMood.Dead or CrawlMood.Coil)))
            {
                rode |= a.Ridden;
                Assert.IsTrue(float.IsFinite(a.Head.LengthSquared()));
                longest[a.Mood] = MathF.Max(longest.GetValueOrDefault(a.Mood), a.Reach);
            }
        }

        var eaten = Animals(game).Sum(a => a.Eaten);
        Console.WriteLine($"eaten {eaten * 1e6f:0} cm3, lost flesh {(before - Flesh(game.Player) - Flesh(game.Cpu)) * 1e6f:0} cm3, blood {game.Player.BloodLoss:P1} / {game.Cpu.BloodLoss:P1}");
        Console.WriteLine($"longest {string.Join(", ", longest.Select(l => $"{l.Key} {l.Value:0.00}"))} m");
        Assert.IsLessThan(Julgu.Length * 1.6f, longest.Values.Max(), "振り回されても、ちぎれるほどは伸びない");
        Assert.IsTrue(rode, "体に取り付いた");
        Assert.IsGreaterThan(2e-5f, eaten, "20 cm³ より多く食べた");
        Assert.IsLessThanOrEqualTo((before - Flesh(game.Player) - Flesh(game.Cpu)) * 1.001f, eaten);
        Assert.IsGreaterThan(0.005f, game.Player.BloodLoss + game.Cpu.BloodLoss);
    }

    private static float BiteOnce(BoxingGame game, Fighter victim, Voxels.VoxelPart part, Vector3 from, Vector3 way)
    {
        // 外から向きに沿って、最初に肉のある所を噛む。
        var state = game.World.GetState(part.Body.BodyId);
        for (var t = 0f; t < 0.5f; t += 0.003f)
        {
            var at = from + (way * t);
            var local = Vector3.Transform(at - state.Position, Quaternion.Conjugate(state.Orientation)) - part.Body.GridCenterLocal;
            if (part.Body.Grid.FilledCellAt(local) >= 0)
            {
                return game.GimmickHostForTests.Bite(victim, part, at, way, 5e-6f);
            }
        }

        return 0f;
    }

    /// <summary>腿を噛み切っても、食べた量・飲んだ血は 1 噛みの分だけ（落ちた先の脚を数えない）。</summary>
    [TestMethod]
    public void BitingThroughABone_CountsOnlyTheBite()
    {
        using var game = new BoxingGame(null, 1, Corners());
        game.Step(default, Dt);
        var f = game.Player;
        var thigh = f.Voxels!.Parts.First(p => p.Kind == BodyPartKind.Thigh);
        var most = 0f;
        for (var i = 0; i < 400 && f.Owns(f.ToeId(0)) && f.Owns(f.ToeId(1)); i++)
        {
            var (at, way) = (game.World.GetState(thigh.Body.BodyId).Position, new Vector3(1f, 0f, 0f));
            var side = i % 7 * 0.02f - 0.06f;
            most = MathF.Max(most, BiteOnce(game, f, thigh, at - (way * 0.2f) + new Vector3(0f, 0f, side), way));
        }

        Assert.IsFalse(f.Owns(f.ToeId(0)) && f.Owns(f.ToeId(1)), "脚が落ちるまで噛んだ");
        Assert.IsGreaterThan(1e-6f, most);
        Assert.IsLessThan(2e-5f, most, "1 噛みは 20 cm³ 未満");
    }

    /// <summary>顔（頭蓋骨の外の細かい格子）も食べた肉に数え、血を失う。</summary>
    [TestMethod]
    public void EatingAFace_CountsAsFlesh()
    {
        using var game = new BoxingGame(null, 1, Corners());
        game.Step(default, Dt);
        var f = game.Player;
        var face = f.Voxels!.Face!;
        var before = Flesh(f);
        var way = -f.Frame.Forward;
        var took = 0f;
        for (var i = 0; i < 8; i++)
        {
            took += BiteOnce(game, f, face, f.HeadPosition - (way * 0.3f), way);
        }

        Assert.IsGreaterThan(1e-5f, took);
        Assert.AreEqual(before - Flesh(f), took, 1e-6f);
        Assert.IsGreaterThan(0f, f.BloodLoss);
    }

    /// <summary>刃で切れば 2 つに分かれ、頭のある側は生きている。</summary>
    [TestMethod]
    [TestCategory("slow")]
    public void ABladeCutsItInTwo()
    {
        using var game = new BoxingGame(null, 1, Corners());
        var surface = new CrawlSurface(game.GimmickHostForTests);
        var animal = new Crawler(Julgu, surface, game.GimmickHostForTests, 5, game.Ring.SurfaceCenter, 0f);
        for (var i = 0; i < 240; i++)
        {
            surface.Refresh();
            animal.Step(1f / 240f);
        }

        var rear = animal.Struck(9, Julgu.Crush * 0.5f, true, Vector3.UnitX);
        Assert.IsNotNull(rear);
        Assert.AreEqual(CrawlMood.Dead, rear.Mood);
        Assert.AreNotEqual(CrawlMood.Dead, animal.Mood);
        Assert.AreEqual(animal.Last + 1, rear.First);
    }

    /// <summary>あごの削る量が 0 なら害は無い（害はあごから出て、触れるだけでは減らない）。</summary>
    [TestMethod]
    [TestCategory("slow")]
    public void WithoutJaws_ItDoesNoHarm()
    {
        using var game = new BoxingGame(null, 1, Corners(Julgu with { Bite = 0f }));
        for (var i = 0; i < 60 * 15; i++)
        {
            game.Step(default, Dt);
        }

        Assert.AreEqual(0f, Animals(game).Sum(a => a.Eaten));
        Assert.AreEqual(0f, game.Player.BloodLoss + game.Cpu.BloodLoss, 1e-4f);
    }

    /// <summary>人は身を守れる: 潰れにくい体（耐える仕事が大きい）より、もろい体のほうが多く死ぬ。</summary>
    [TestMethod]
    [TestCategory("slow")]
    public void Humans_CrushThem_MoreWhenTheyAreSofter()
    {
        int Dead(float crush)
        {
            using var game = new BoxingGame(null, 3, Corners(Julgu with { Crush = crush }, stand: false));
            for (var i = 0; i < 60 * 15; i++)
            {
                game.Step(default, Dt);
            }

            return Animals(game).Count(a => a.Mood == CrawlMood.Dead);
        }

        var (soft, tough) = (Dead(1f), Dead(100f));
        Console.WriteLine($"dead: soft {soft}, tough {tough}");
        Assert.IsGreaterThan(tough, soft);
    }

    /// <summary>生き物のいる試合も、記録 → 再生でビット単位に同じ（生き物の位置もチェックサムに入る）。</summary>
    [TestMethod]
    [TestCategory("slow")]
    public void Match_Replays()
    {
        var corners = BotCatalog.Corners("boxer") with { RedBotStyle = BotCatalog.Swarmer, Venue = VenueCatalog.Get("hatchery") };
        using var game = new BoxingGame(corners: corners);
        using var stream = new MemoryStream();
        using (var recorder = new ReplayRecorder(stream, game, "test"))
        {
            for (var i = 0; i < 60 * 12; i++)
            {
                recorder.Step(game, default, Dt);
            }
        }

        var data = ReplayFile.Read(new MemoryStream(stream.ToArray()));
        Assert.AreEqual(corners.Venue, data.Header.Corners.Venue);
        Assert.IsTrue(Animals(game).Any(a => a.Mood != CrawlMood.Egg));
        var result = ReplayPlayer.Verify(data);
        Assert.IsTrue(result.Reproduced, $"first divergence: {result.FirstDivergence}");
    }

    /// <summary>リングの下に産まれた虫は、台の側面をよじ登って選手の所へ上がる。</summary>
    [TestMethod]
    [TestCategory("slow")]
    public void FromTheRoomFloor_ItClimbsTheRing()
    {
        var venue = VenueCatalog.Get("hatchery");
        var below = (CrawlSpec)venue.Gimmicks![0].Spec with { At = [3.5f, -BoxingGame.RingSurfaceHeight, 0f] };
        using var game = new BoxingGame(null, 1, Corners() with { Venue = venue with { Gimmicks = [venue.Gimmicks[0] with { Spec = below }] } });
        var surface = game.Ring.SurfaceCenter.Y;
        var highest = float.NegativeInfinity;
        for (var i = 0; i < 60 * 12 && highest < surface; i++)
        {
            game.Step(default, Dt);
            highest = Animals(game).Where(a => a.Mood == CrawlMood.Prowl && !a.Ridden).Select(a => a.Head.Y).DefaultIfEmpty(highest).Max();
        }

        Assert.IsGreaterThanOrEqualTo(surface, highest);
    }
}

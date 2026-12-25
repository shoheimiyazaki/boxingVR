using System.Globalization;
using MiniRing.Bots;

namespace MiniRing.Tests;

/// <summary>
/// 倒れた相手への踏みつけ・蹴りの突っ張りの下限（<see cref="FighterTuning.KickStrutShare"/>、docs/DEBT.md「踏みつけ・蹴りの体重」）。
/// 同じビルド・同じ種で下限あり ↔ なしを比べる: 足の乗る質量と渡したエネルギーが増え、体の分は 0..1 に収まり、乗る質量は体全体を超えない（運動量は湧かない）。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class GroundStompWeightTests
{
    private const float Dt = 1f / 240f;

    private readonly record struct Result(int Hits, float Mass, float Energy, float Share, float BodyMass);

    private static Result Drill(bool kick, float strutShare, int seed, float? drop = null, float floorSupport = 0f)
    {
        var ground = GroundTuning.Default;
        var attacker = (BotCatalog.Boxer with { GroundDrive = 1f, GroundStomp = 1f, GroundHeel = 0f, GroundKick = kick ? 1f : 0f,
            Ground = drop is { } d ? ground with { Stomp = ground.Stomp with { Drop = d } } : null }).Validated();
        using var game = new BoxingGame(FighterTuning.Default with { KickStrutShare = strutShare, FloorSupportShare = floorSupport }, seed: seed, corners: new BoxingCorners("attacker", s => new BoxerBot(attacker, s),
            s => new BoxerBot(BotCatalog.Boxer with { Attacks = false, DefenseRate = 0f, Prediction = 0f, Aggression = 0f, FinishTempo = 0f, FinishPress = 0f, FinishSpend = 0f }, s),
            CpuStyleJson: attacker.ToJson(), Referee: false));
        var victim = game.Player;
        float mass = 0f, energy = 0f, share = 0f;
        var hits = 0;
        for (var t = 0f; t < 16f; t += Dt)
        {
            if (t > 2.518f)
            {
                victim.Concussion = 0.97f;
            }

            game.Step(default, Dt);
            foreach (var hit in game.RecentHits.Where(h => h.Attacker == game.Cpu && h.Victim == victim && h.Kick))
            {
                hits++;
                mass += hit.ImpactMass;
                energy += hit.Energy;
                share += hit.BodyShare;
            }
        }

        return hits == 0 ? new Result(0, 0, 0, 0, game.Cpu.TotalMass) : new Result(hits, mass / hits, energy / hits, share / hits, game.Cpu.TotalMass);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void StrutFloor_RaisesTheMassAndEnergyOnTheFootOfAGroundAttack(bool kick)
    {
        var without = Drill(kick, 0f, seed: 1);
        var with = Drill(kick, 1f, seed: 1);
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"{(kick ? "kick" : "stomp")}: without hits {without.Hits} mass {without.Mass:0.0} kg {without.Energy:0.0} J share {without.Share:0.00} | with hits {with.Hits} mass {with.Mass:0.0} kg {with.Energy:0.0} J share {with.Share:0.00} | body {with.BodyMass:0.0} kg"));
        Assert.IsGreaterThan(0, without.Hits, "the drill produced foot hits");
        Assert.IsGreaterThan(0, with.Hits, "the drill produced foot hits with the floor");
        Assert.IsGreaterThanOrEqualTo(without.Mass, with.Mass, "the leg strut never puts less mass on the foot");
        Assert.IsGreaterThan(without.Hits * without.Energy, with.Hits * with.Energy, "and passes more energy into the target over the same time");
        Assert.IsGreaterThanOrEqualTo(0f, with.Share);
        Assert.IsLessThanOrEqualTo(1f, with.Share, "the body's share cannot exceed the whole");
        Assert.IsLessThanOrEqualTo(with.BodyMass, with.Mass, "the mass riding on a foot never exceeds the whole body");
    }

    /// <summary>
    /// 倒れた相手を踏む・蹴るとき床が相手を支える近道（<see cref="FighterTuning.FloorSupportShare"/>）: 同じ種で床を数えない ↔ 数えるを比べ、渡すエネルギーが増える。
    /// 乗る質量が体全体を超えないのは変わらない。
    /// </summary>
    [TestMethod]
    [DataRow(false)] // 真上からの踏みつけだけ（横から当たる蹴りは床が支えない）
    public void FloorSupport_RaisesTheEnergyOfAGroundStrike(bool kick)
    {
        float Energy(float floor)
        {
            float total = 0f;
            foreach (var seed in new[] { 101, 102, 103 })
            {
                var r = Drill(kick, 1f, seed, floorSupport: floor);
                total += r.Hits * r.Energy;
                Assert.IsLessThanOrEqualTo(r.BodyMass, r.Mass, "the mass riding on the foot never exceeds the whole body");
            }

            return total;
        }

        var without = Energy(0f);
        var with = Energy(0.9f);
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{(kick ? "kick" : "stomp")} total energy: no floor {without:0} J -> floor {with:0} J"));
        Assert.IsGreaterThan(0f, without);
        Assert.IsGreaterThan(without * 1.2f, with, "a floor-backed target takes a heavier blow from the same foot");
    }

    /// <summary>
    /// 軸足を折って体を落とす踏みつけ（<see cref="GroundMove.Drop"/>）: 同じ種で落とさない ↔ 落とすを比べ、体の分（体から足へ乗る質量の割合）が増える。
    /// 体の分は 0..1 で、乗る質量は体全体を超えない（運動量は湧かない）。姿勢は書いていない（腰の目標を下げ、体が落ちて踏む足を通って当たる）。
    /// </summary>
    [TestMethod]
    public void StompDrop_PutsMoreOfTheBodyOnTheFoot()
    {
        float Share(float drop)
        {
            float shares = 0f;
            var hits = 0;
            // 4 つの種では、同じ体でも 24 組のうち 2〜5 組で 1.3 倍を割る（体の版 171・172 とも。全体では 1.8・1.6 倍、2026-12-25）。16 の種なら割らない。
            var results = new Result[16];
            Parallel.For(0, results.Length, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i => results[i] = Drill(kick: false, strutShare: 1f, 101 + i, drop));
            foreach (var r in results)
            {
                shares += r.Share * r.Hits;
                hits += r.Hits;
                Assert.IsLessThanOrEqualTo(r.BodyMass, r.Mass, "the mass riding on the foot never exceeds the whole body");
            }

            Assert.IsGreaterThan(0, hits, "the drill produced stomps");
            return shares / hits;
        }

        var still = Share(0f);
        var dropping = Share(GroundTuning.Default.Stomp.Drop);
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"stomp body share: still {still:0.00} -> dropping {dropping:0.00}"));
        Assert.IsGreaterThan(still * 1.3f, dropping, "dropping the body onto the stance leg puts clearly more of it on the stomping foot");
        Assert.IsLessThanOrEqualTo(1f, dropping);
    }
}

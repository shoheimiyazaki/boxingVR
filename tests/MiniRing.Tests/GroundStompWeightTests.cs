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

    private static Result Drill(bool kick, float strutShare, int seed)
    {
        var attacker = (BotCatalog.Boxer with { GroundDrive = 1f, GroundStomp = 1f, GroundHeel = 0f, GroundKick = kick ? 1f : 0f }).Validated();
        using var game = new BoxingGame(FighterTuning.Default with { KickStrutShare = strutShare }, seed: seed, corners: new BoxingCorners("attacker", s => new BoxerBot(attacker, s),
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
}

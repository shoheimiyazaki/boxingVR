using System.Globalization;
using MiniRing.Bots;

namespace MiniRing.Tests;

/// <summary>調査用: 踏みつけの軸足を折る量（Drop）と股・腹の引き（DropPullDrive）の組ごとに、倒れた相手への踏みつけの当たり（乗る質量・体の分・渡すエネルギー）を数える。</summary>
[TestClass]
[TestCategory("Probe")]
public sealed class GroundStompDropProbe
{
    private const float Dt = 1f / 240f;

    [TestMethod]
    [DataRow(0f, 0f)]
    [DataRow(0.6f, 0f)]
    [DataRow(0f, 1f)]
    [DataRow(0.6f, 1f)]
    [DataRow(0.8f, 1f)]
    [DataRow(0.8f, 0.5f)]
    public void Sweep(float drop, float drive)
    {
        var d = GroundTuning.Default;
        int hits = 0, fast = 0;
        float mass = 0f, share = 0f, energy = 0f, fastMass = 0f, fastShare = 0f, pelvisV = 0f;
        foreach (var seed in new[] { 101, 102, 103, 104 })
        {
            var attacker = (BotCatalog.Boxer with { GroundDrive = 1f, GroundStomp = 1f, GroundHeel = 0f, GroundKick = 0f, Ground = d with { Stomp = d.Stomp with { Drop = drop } } }).Validated();
            using var game = new BoxingGame(FighterTuning.Default with { DropPullDrive = drive }, seed: seed, corners: new BoxingCorners("attacker", s => new BoxerBot(attacker, s),
                s => new BoxerBot(BotCatalog.Boxer with { Attacks = false, DefenseRate = 0f, Prediction = 0f, Aggression = 0f, FinishTempo = 0f, FinishPress = 0f, FinishSpend = 0f }, s),
                CpuStyleJson: attacker.ToJson(), Referee: false));
            var victim = game.Player;
            for (var t = 0f; t < 16f; t += Dt)
            {
                if (t > 2.518f)
                {
                    victim.Concussion = 0.97f;
                }

                game.Step(default, Dt);
                foreach (var h in game.RecentHits.Where(h => h.Attacker == game.Cpu && h.Victim == victim && h.Kick))
                {
                    hits++;
                    mass += h.ImpactMass;
                    share += h.BodyShare;
                    energy += h.Energy;
                    if (h.Speed >= 2f)
                    {
                        fast++;
                        fastMass += h.ImpactMass;
                        fastShare += h.BodyShare;
                        pelvisV += -game.Cpu.PelvisVelocity.Y;
                    }
                }
            }
        }

        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"SWEEP drop={drop} drive={drive}: hits {hits} mass {mass / Math.Max(1, hits):0.0} share {share / Math.Max(1, hits):0.00} energy {energy / Math.Max(1, hits):0.0} J | fast(>=2m/s) {fast} mass {fastMass / Math.Max(1, fast):0.0} share {fastShare / Math.Max(1, fast):0.00} pelvisDownV {pelvisV / Math.Max(1, fast):0.00}"));
    }
}

using System.Globalization;
using MiniRing.Bots;

namespace MiniRing.Tests;

/// <summary>調査用: 踏みつけの当たりの前後で、骨盤の高さ・速さと踏む足の速さを時系列で出す（Drop の効き方を見る）。</summary>
[TestClass]
[TestCategory("Probe")]
public sealed class GroundStompDropProbe
{
    private const float Dt = 1f / 240f;

    [TestMethod]
    [DataRow(0f, 0.15f)]
    [DataRow(0.6f, 0.15f)]
    [DataRow(0.8f, 0.15f)]
    [DataRow(0.8f, 0.3f)]
    public void Trace(float drop, float lead)
    {
        var d = GroundTuning.Default;
        var attacker = (BotCatalog.Boxer with { GroundDrive = 1f, GroundStomp = 1f, GroundHeel = 0f, GroundKick = 0f, Ground = d with { DropLead = lead, Stomp = d.Stomp with { Drop = drop } } }).Validated();
        using var game = new BoxingGame(FighterTuning.Default, seed: 101, corners: new BoxingCorners("attacker", s => new BoxerBot(attacker, s),
            s => new BoxerBot(BotCatalog.Boxer with { Attacks = false, DefenseRate = 0f, Prediction = 0f, Aggression = 0f, FinishTempo = 0f, FinishPress = 0f, FinishSpend = 0f }, s),
            CpuStyleJson: attacker.ToJson(), Referee: false));
        var victim = game.Player;
        var hitTimes = new List<float>();
        var rows = new List<(float T, float Y, float Vy, float FootVy)>();
        var n = 0;
        for (var t = 0f; t < 16f; t += Dt, n++)
        {
            if (t > 2.518f)
            {
                victim.Concussion = 0.97f;
            }

            game.Step(default, Dt);
            var cpu = game.Cpu;
            rows.Add((t, cpu.PelvisPosition.Y, cpu.PelvisVelocity.Y, MathF.Min(cpu.HeelVelocity(Hand.Left).Y, cpu.HeelVelocity(Hand.Right).Y)));
            foreach (var h in game.RecentHits.Where(h => h.Attacker == game.Cpu && h.Victim == victim && h.Kick))
            {
                Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"HIT t={t:0.000} mass={h.ImpactMass:0.0} share={h.BodyShare:0.00} speed={h.Speed:0.0}"));
                hitTimes.Add(t);
            }
        }

        foreach (var ht in hitTimes.Take(2))
        {
            foreach (var r in rows.Where(r => r.T > ht - 0.5f && r.T <= ht + 0.05f && Math.Round(r.T / Dt) % 12 == 0))
            {
                Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"  drop={drop} lead={lead} t={r.T - ht:0.000} pelvisY={r.Y:0.000} vy={r.Vy:0.00} footVy={r.FootVy:0.00}"));
            }
        }
    }
}

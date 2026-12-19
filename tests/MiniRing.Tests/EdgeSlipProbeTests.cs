using System.Globalization;
using System.Numerics;
using MiniRing.Venues;

namespace MiniRing.Tests;

/// <summary>体が流れて縁から落ちる場面（venuebout building swarmer 対 champion 種 5、青、約 40 s）の足の運び: 骨盤の速さと、足ごとの骨盤からの前後・振り足の有無を 0.05 s ごとに出す（通常の実行から外す）。</summary>
[TestClass]
[TestCategory("Probe")]
public sealed class EdgeSlipProbeTests
{
    private FighterCommand _last;

    private sealed class Recorder(IFighterControl inner, Action<FighterCommand> sink) : IFighterControl
    {
        public FighterCommand Read(in FighterSense sense, float dt)
        {
            var c = inner.Read(sense, dt);
            sink(c);
            return c;
        }

        public void OnPunchLanded(Hand hand, float damage) => inner.OnPunchLanded(hand, damage);

        public void CarryOver(IFighterControl previous) => inner.CarryOver(previous is Recorder r ? r.Inner : previous);

        public void OnPunchTaken(in HitEvent hit) => inner.OnPunchTaken(in hit);

        private IFighterControl Inner => inner;
    }

    [TestMethod]
    public void Probe_SlipSeed5()
    {
        var cpu = Bots.BotCatalog.Corners("champion");
        var corners = cpu with
        {
            Cpu = s => new Recorder(cpu.Cpu(s), c => _last = c),
            Player = s => Bots.BotCatalog.Create("swarmer", s),
            PlayerName = "swarmer",
            Venue = VenueCatalog.Get("building"),
        };
        using var game = new BoxingGame(null, 5, corners);
        const float dt = 1f / 240f;
        var f = game.Cpu;
        for (var i = 0; i * dt < 41.5f; i++)
        {
            game.Step(default, dt);
            if (i * dt < 38.8f || i % 12 != 0)
            {
                continue;
            }

            var p = f.PelvisPosition;
            var v = f.ChestVelocity;
            var dir = new Vector3(v.X, 0f, v.Z);
            var speed = dir.Length();
            dir = speed > 0.05f ? dir / speed : Vector3.Zero;
            string Foot(int k)
            {
                var pose = f.Footwork.Pose(k);
                var ahead = ((pose.Ball.X - p.X) * dir.X) + ((pose.Ball.Z - p.Z) * dir.Z);
                return string.Create(CultureInfo.InvariantCulture, $"{(pose.Swinging ? "S" : "-")}{ahead:+0.00;-0.00}");
            }

            var danger = game.Terrain is { } t ? t.Danger(p, p.Y) : 0f;
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"t {i * dt:0.00} pelvis ({p.X:0.00},{p.Z:0.00}) h {p.Y:0.00} v {speed:0.00} lead {Foot(0)} rear {Foot(1)} danger {danger:0.00} move ({_last.MoveWorld.X:0.00},{_last.MoveWorld.Z:0.00}) step ({_last.Step.X:0.00},{_last.Step.Z:0.00}) state {f.State}"));
        }
    }
}

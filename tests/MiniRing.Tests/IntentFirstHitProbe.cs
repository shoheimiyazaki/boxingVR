using System.Numerics;

namespace MiniRing.Tests;

/// <summary>
/// 意図操作（キーボード）の最初の拳: 前へ歩いて寄り、強（右ストレート）か弱（ジャブ）を 1 発。最初に当たった速さ・部位・エネルギーと、
/// 受け手の意識の落ち方（当たる直前・0.5 秒後・2 秒後の最小）を種ごとに出す。体の版 107 と 108 の比べ用。
/// </summary>
[TestClass]
[TestCategory("Probe")]
public sealed class IntentFirstHitProbe
{
    private static Vector3 HeadSpin(Fighter f) => f.World.GetState(f.Parts.Head).AngularVelocity - f.World.GetState(f.Parts.Chest).AngularVelocity;

    [TestMethod]
    public void HeadInertia()
    {
        using var game = new BoxingGame(seed: 1);
        var f = game.Cpu;
        var w = f.World;
        Console.WriteLine($"HEAD mass {w.GetMass(f.Parts.Head):0.00} kg inertia {w.GetLocalInertiaDiagonal(f.Parts.Head)} head {w.GetState(f.Parts.Head).Position} chest {w.GetState(f.Parts.Chest).Position} attached {f.AttachedMass:0.0}");
    }

    [TestMethod]
    public void FirstHit()
    {
        const float dt = 1f / 60f;
        foreach (var heavy in new[] { true, false })
        {
            for (var seed = 1; seed <= 6; seed++)
            {
                using var game = new BoxingGame(seed: seed);
                var control = new IntentControl();
                var line = "none";
                var hitStep = -1;
                var before = 1f;
                var minAfter = 1f;
                var at05 = 1f;
                var spinBefore = Vector3.Zero;
                var actual = 0f;
                var maxTwist = 0f;
                for (var i = 0; i < 600 && (hitStep < 0 || i < hitStep + 120); i++)
                {
                    var gap = Vector3.Distance(game.Player.HeadPosition with { Y = 0f }, game.Cpu.HeadPosition with { Y = 0f });
                    var near = gap < 1.25f * game.Player.ArmReach;
                    var phase = i % 60; // 寄ったら 1 秒ごとに 1 発（押して 12 歩溜め、離して打つ）
                    var press = near && hitStep < 0 && phase < 12;
                    control.Input = new FighterIntent(near ? Vector2.Zero : Vector2.UnitY, Light: press && !heavy, Heavy: press && heavy);
                    if (hitStep < 0)
                    {
                        before = game.Cpu.Consciousness;
                    }

                    var relBefore = HeadSpin(game.Cpu);
                    game.Step(new BoxingInput(control.Read(game.PlayerSense, dt)), dt);
                    if (hitStep < 0)
                    {
                        spinBefore = relBefore;
                    }
                    else if (i <= hitStep + 6)
                    {
                        actual = MathF.Max(actual, Vector3.Distance(HeadSpin(game.Cpu), spinBefore));
                        maxTwist = MathF.Max(maxTwist, game.Cpu.LastHeadTwist);
                    }

                    foreach (var h in game.RecentHits)
                    {
                        if (hitStep < 0 && h.Attacker == game.Player && h.Victim == game.Cpu && !h.Kick)
                        {
                            hitStep = i;
                            line = $"{h.Hand} {h.Zone} {h.Speed:0.0} m/s {h.Energy:0} J mass {h.ImpactMass:0.00} twist {game.Cpu.LastHeadTwist:0.0} rad/s conc {game.Cpu.Concussion:0.00}";
                        }
                    }

                    if (hitStep >= 0)
                    {
                        minAfter = MathF.Min(minAfter, game.Cpu.Consciousness);
                        if (i == hitStep + 30)
                        {
                            at05 = game.Cpu.Consciousness;
                        }
                    }
                }

                Console.WriteLine($"FIRST|{(heavy ? "heavy" : "light")}|seed {seed}|t {hitStep * dt:0.00}|{line}|sim head spin change {actual:0.0} est max {maxTwist:0.0}|cons before {before:0.00} 0.5s {at05:0.00} min2s {minAfter:0.00}");
            }
        }
    }
}

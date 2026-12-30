
namespace MiniRing.Tests;

/// <summary>調査用: 腕の関節をつなぐ肉のセルの材質・骨と皮膚からの近さ・保持力の内訳（靭帯をどのセルに持たせるかの測り）。通常の実行から外す。</summary>
[TestClass]
[TestCategory("Probe")]
public sealed class JointLigamentProbe
{
    [TestMethod]
    public void Probe_WhatHoldsTheArmJoints()
    {
        using var game = new BoxingGame(seed: 1, corners: new BoxingCorners("g", _ => new StandGuard(), _ => new StandGuard()));
        var body = game.Cpu.Voxels!;
        foreach (var hand in new[] { Hand.Left, Hand.Right })
        {
            var (upper, fore) = (game.Cpu.UpperArmId(hand), game.Cpu.ForearmId(hand));
            foreach (var (name, a, b) in new[] { ("shoulder", game.Cpu.Parts.Chest, upper), ("elbow", upper, fore) })
            {
                Console.WriteLine($"== {hand} {name}: hold {body.JointHold(a, b):0} N, masses {game.World.GetMass(a):0.00}/{game.World.GetMass(b):0.00}");
                foreach (var line in body.DescribeJoint(a, b))
                {
                    Console.WriteLine("   " + line);
                }
            }
        }
    }
}

using System.Numerics;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>肘→手首（拳の点）・肘→はめた物の先・はめた物の質量を測る（物理の憲法 段 1、手首と手）。</summary>
[TestClass]
[TestCategory("Probe")]
public sealed class ArmLengthProbe
{
    [TestMethod]
    [DataRow(HandWear.Glove)]
    [DataRow(HandWear.None)]
    public void Measure(HandWear wear)
    {
        using var game = new BoxingGame(seed: 1, corners: MiniRing.Bots.BotCatalog.Corners("boxer") with { PlayerWear = wear, CpuWear = wear, Referee = false });
        var f = game.Player;
        foreach (var hand in new[] { Hand.Left, Hand.Right })
        {
            var elbow = f.ElbowPosition(hand);
            var wrist = f.GloveCenter(hand);
            var shoulder = f.ShoulderPosition(hand);
            var axis = Vector3.Normalize(wrist - elbow);
            var glove = game.GloveOf(f, hand)!;
            var grid = glove.Body.Grid;
            var m = glove.Body.GridToWorld();
            var front = float.NegativeInfinity;
            var back = float.PositiveInfinity;
            var sum = Vector3.Zero;
            var n = 0;
            for (var i = 0; i < grid.CellCount; i++)
            {
                if (grid.MaterialAt(i) == 0)
                {
                    continue;
                }

                var (x, y, z) = grid.Coordinates(i);
                var c = Vector3.Transform(grid.CellCenter(x, y, z), m);
                var d = Vector3.Dot(c - elbow, axis);
                front = MathF.Max(front, d);
                back = MathF.Min(back, d);
                sum += c;
                n++;
            }

            var centroid = Vector3.Dot((sum / n) - elbow, axis);
            Console.WriteLine($"ARM|{wear}|{hand}|shoulder-elbow {Vector3.Distance(shoulder, elbow):0.000}|elbow-wrist {Vector3.Distance(elbow, wrist):0.000}|glove back {back:0.000} centroid {centroid:0.000} front {front:0.000}|mass {game.World.GetMass(glove.Body.BodyId):0.000}|forearm {game.World.GetMass(f.ForearmId(hand)):0.000}");
        }
    }

    [TestMethod]
    public void IdleSpeeds()
    {
        using var game = new BoxingGame(seed: 1, corners: new BoxingCorners("guard", _ => new StandGuard(), _ => new StandGuard()));
        for (var i = 0; i < 160; i++)
        {
            game.Step(default, 1f / 60f);
            foreach (var f in new[] { game.Player, game.Cpu })
            {
                foreach (var hand in new[] { Hand.Left, Hand.Right })
                {
                    var fs = game.World.GetState(f.GloveBody(hand));
                    var wristV = fs.LinearVelocity + Vector3.Cross(fs.AngularVelocity, f.WristPosition(hand) - fs.Position);
                    var v = f.GloveVelocity(hand).Length();
                    if (v > 1f || wristV.Length() > 1f)
                    {
                        var o = f == game.Player ? game.Cpu : game.Player; var dir = Vector3.Normalize(o.HeadPosition - f.GloveCenter(hand)); var cv = game.World.GetState(f.Parts.Chest).LinearVelocity;
                        Console.WriteLine($"V|{i}|{(f == game.Player ? "P" : "C")}{hand}|fistdrive {Vector3.Dot(f.GloveVelocity(hand) - cv, dir):0.00}|wristdrive {Vector3.Dot(wristV - cv, dir):0.00}|scale {f.Build.Height}");
                    }
                }
            }
        }
    }

    [TestMethod]
    public void Counters()
    {
        var style = MiniRing.Bots.DefenseDrill.Defender(MiniRing.Bots.BotCatalog.Champion.Defenses, defend: true, MiniRing.Bots.DefenseDrill.DefaultRange, true);
        foreach (var seed in new[] { 2, 6 })
        {
            var n = 0;
            var r = MiniRing.Bots.DefenseDrill.Punch("2", MiniRing.Bots.Defense.Slip, style, seed: seed, seconds: 23.5f, cue: 0.06714f, observe: (game, _) =>
            {
                foreach (var h in game.RecentHits) { if (seed == 2) { Console.WriteLine($"H|{n}|{h}|cons {game.Player.Consciousness:0.00}"); } }
                if (seed == 2 && n++ % 30 == 0 && n < 200)
                {
                    Console.WriteLine($"S|{n}|{game.Player.State} {game.Cpu.State}|chest {Vector3.Distance(game.World.GetState(game.Player.Parts.Chest).Position, game.World.GetState(game.Cpu.Parts.Chest).Position):0.00}|P cons {game.Player.Consciousness:0.00} tone {game.Player.Tone:0.00} stam {game.Player.Stamina:0.00} hits {string.Join(",", game.RecentHits.Select(h => h.Zone + ":" + h.Speed.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)))}");
                }
            });
            Console.WriteLine($"CTR|{seed}|{r}");
        }
    }

    [TestMethod]
    public void OpenStraight()
    {
        var book = MiniRing.Bots.DefenseBook.Default;
        for (var seed = 1; seed <= 3; seed++)
        {
            var step = 0;
            var r = MiniRing.Bots.DefenseDrill.Punch("2", MiniRing.Bots.Defense.Duck, MiniRing.Bots.DefenseDrill.Defender(book, defend: false, counters: false), seed: seed, seconds: 3.6f, telegraph: 0.1343f,
                observe: (game, _) =>
                {
                    foreach (var hit in game.RecentHits)
                    {
                        Console.WriteLine($"HIT|{seed}|{step}|{hit}");
                    }

                    var c = game.Cpu; var p = game.Player; var gv = c.GloveVelocity(Hand.Right).Length();
                    if (seed == 1 && step % 4 == 0 && step < 200) { Console.WriteLine($"Q|{step}|tgt {c.LastCommand.Right.TargetLocal}|head {c.Frame.WorldToLocal(p.HeadPosition)}|fist {c.Frame.WorldToLocal(c.GloveCenter(Hand.Right))}"); }
                    if (seed == 1 && gv > 2f && step < 0) { Console.WriteLine($"P|{step}|v {gv:0.0}|fist-head {c.GloveCenter(Hand.Right) - p.HeadPosition}|wristTarget-head {c.HandTargetWorld(Hand.Right) - p.HeadPosition}|off {Vector3.Transform(new Vector3(0.05f, 0f, 0f), game.World.GetState(game.GloveOf(c, Hand.Right)!.Body.BodyId).Orientation)}|fore {Vector3.Normalize(c.WristPosition(Hand.Right) - c.ElbowPosition(Hand.Right))}|tgtLocal {c.LastCommand.Right.TargetLocal}"); }
                    if (seed == 1 && step++ % 24 == 0 && false)
                    {
                        // 赤 = 打つ側（Player）と仮定し、両方の向きを出す
                        var a = game.Player;
                        var d = game.Cpu;
                        Console.WriteLine($"T|{step / 240f:0.00}|R wrist-head {Vector3.Distance(a.GloveCenter(Hand.Right), d.HeadPosition):0.000} v {a.GloveVelocity(Hand.Right).Length():0.0}|chest-chest {Vector3.Distance(game.World.GetState(a.Parts.Chest).Position, game.World.GetState(d.Parts.Chest).Position):0.000}|reach {a.ArmReach:0.000}|cpuR wrist-head {Vector3.Distance(d.GloveCenter(Hand.Right), a.HeadPosition):0.000}");
                    }
                });
            Console.WriteLine($"OPEN|{seed}|{r}");
        }
    }
}

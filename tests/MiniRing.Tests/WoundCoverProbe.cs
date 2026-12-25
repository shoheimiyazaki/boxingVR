using System.Globalization;
using System.Numerics;
using MiniRing.Voxels;

namespace MiniRing.Tests;

/// <summary>調査用（2026-12-24、傷の流量係数を傷の形から出す）: 動脈の管ごとの、体の外までのいちばん短い肉の厚さと、26 方向の厚さの分布。</summary>
[TestClass]
[TestCategory("Probe")]
public sealed class WoundCoverProbe
{
    /// <summary>名簿の体（人・四足・六足）ごとの、頸動脈の管の数・場所（真ん中からの列）・表面までの深さ。</summary>
    [TestMethod]
    [DataRow("jin")]
    [DataRow("dmitri")]
    [DataRow("albert")]
    [DataRow("galva")]
    [DataRow("orgud")]
    public void CarotidsOfTheRoster(string id)
    {
        var c = Characters.CharacterRoster.Get(id);
        using var game = new BoxingGame(seed: 1, corners: new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard())
        {
            PlayerBody = c.Build, PlayerWear = c.Wear, PlayerLook = c.Look, PlayerFaceSpec = c.Face, Referee = false,
        });
        for (var f = 0; f < 30; f++)
        {
            game.Step(default, 1f / 60f);
        }

        Console.WriteLine($"== {id}");
        Cover(game.Player, headOnly: true);
        var body = game.Player.Voxels!;
        var head = body.PartOf(game.Player.Parts.Head)!;
        var map = Vasculature.Of(body);
        for (var t = 0; t < map.TubeCount(head); t++)
        {
            Console.WriteLine($"   tube {t}: {string.Join(" ", map.CellsOf(head, t).Select(i => head.Body.Grid.Coordinates(i)))}");
        }
    }

    [TestMethod]
    public void CoverTable()
    {
        using var game = BleedWound.Match();
        Cover(game.Cpu, headOnly: false);
    }

    private static void Cover(Fighter fighter, bool headOnly)
    {
        var body = fighter.Voxels!;
        var map = Vasculature.Of(body);
        foreach (var part in body.Parts)
        {
            var cells = map.CellsOf(part).ToList();
            if (cells.Count == 0 || (headOnly && part.Kind != BodyPartKind.Head))
            {
                continue;
            }

            var layers = body.Layers.Where(l => l.Body.BodyId == part.Body.BodyId).ToList();
            var inverse = layers.Select(l => { Matrix4x4.Invert(l.Body.GridToWorld(), out var m); return m; }).ToList();
            bool Filled(Vector3 w)
            {
                for (var k = 0; k < layers.Count; k++)
                {
                    var g = layers[k].Body.Grid;
                    var p = (Vector3.Transform(w, inverse[k]) + g.HalfExtents) / g.CellSize;
                    var (x, y, z) = ((int)MathF.Floor(p.X), (int)MathF.Floor(p.Y), (int)MathF.Floor(p.Z));
                    if (x >= 0 && y >= 0 && z >= 0 && x < g.Dimensions.X && y < g.Dimensions.Y && z < g.Dimensions.Z && g.At(x, y, z) != 0)
                    {
                        return true;
                    }
                }

                return false;
            }

            var toWorld = part.Body.GridToWorld();
            var mins = new List<float>();
            var medians = new List<float>();
            foreach (var i in cells)
            {
                var (x, y, z) = part.Body.Grid.Coordinates(i);
                var c = Vector3.Transform(part.Body.Grid.CellCenter(x, y, z), toWorld);
                var depths = new List<float>();
                for (var a = 0; a < 26; a++)
                {
                    var n = a < 13 ? a : a + 1;
                    var d = Vector3.Normalize(new Vector3((n % 3) - 1, (n / 3 % 3) - 1, (n / 9) - 1));
                    var last = 0f;
                    for (var s = 0.0025f; s < 0.25f; s += 0.0025f)
                    {
                        last = Filled(c + (d * s)) ? s : last;
                    }

                    depths.Add(last);
                }

                depths.Sort();
                mins.Add(depths[0]);
                medians.Add(depths[13]);
            }

            Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"{part.Kind,-10}#{part.Body.BodyId,-3} dims={part.Body.Grid.Dimensions} cell={part.Body.Grid.CellSize.X * 1000f:F1}mm cells={cells.Count} cover min {mins.Min() * 1000f:F0} mean {mins.Average() * 1000f:F0} max {mins.Max() * 1000f:F0} mm / median26 {medians.Average() * 1000f:F0} mm"));
        }
    }

    [TestMethod]
    public void ElasticTable()
    {
        using var game = BleedWound.Match();
        foreach (var s in game.Cpu.BleedSources())
        {
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{s.Name,-18} elastic={s.Elastic:F3}"));
        }
    }

    [TestMethod]
    [DataRow("carotid-one")]
    [DataRow("carotid-both")]
    [DataRow("brachial")]
    [DataRow("femoral")]
    [DataRow("aorta")]
    [DataRow("aorta-quarter")]
    [DataRow("heart44")]
    [DataRow("sever-upper")]
    [DataRow("sever-forearm")]
    [DataRow("sever-thigh")]
    public void Openness(string wound)
    {
        using var game = BleedWound.Match();
        var cpu = game.Cpu;
        var p = cpu.Parts;
        if (wound.StartsWith("sever", StringComparison.Ordinal))
        {
            var id = wound.EndsWith("upper", StringComparison.Ordinal) ? p.LeftUpperArm : wound.EndsWith("forearm", StringComparison.Ordinal) ? p.LeftForearm : p.LeftThigh;
            BleedWound.Sever(cpu.Voxels!.PartOf(id)!, id == p.LeftThigh ? 1 : 0);
        }
        else
        {
            BleedWound.Apply(game, cpu, wound);
        }

        for (var f = 0; f < 20; f++)
        {
            game.Step(default, 1f / 60f);
        }

        var outlets = new List<BleedOutlet>();
        cpu.WriteBleedOutlets(outlets);
        foreach (var o in outlets)
        {
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{wound,-14} {o.Part.Kind,-9} artery={o.Artery} rate={o.Rate * 6e7f:F0} ml/min mouth={o.MouthRadius * 1000f:F1}mm open={o.Openness:F2} release={o.Release:F2} out={o.Outward:F2}"));
        }
    }
}

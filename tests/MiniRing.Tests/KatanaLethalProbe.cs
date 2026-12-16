using System.Globalization;
using System.Numerics;
using MiniRing.Weapons;
using MiniRing.Characters;
using MiniRing.Voxels;

namespace MiniRing.Tests;

/// <summary>
/// 調査用（2026-12-16、「刀で何度も斬っているのに素手の相手が死なない」）: 名簿のキャラの体の、致命的な材質（臓器）ごとの最初のセルの数と、
/// 死ぬまでに壊さなければならない数（<see cref="FighterTuning.OrganDeathFraction"/>）を部位ごとに出す。
/// </summary>
[TestClass]
[TestCategory("Probe")]
public sealed class KatanaLethalProbe
{
    [TestMethod]
    [DataRow("jin", "albert")]
    public void VitalCells_PerPart(string redId, string blueId)
    {
        var red = CharacterRoster.Get(redId);
        var blue = CharacterRoster.Get(blueId);
        using var game = new BoxingGame(seed: 1, corners: CharacterBout.For(red, blue, 1));
        var palette = BoxerAnatomy.Palette;
        foreach (var (name, f) in new[] { (redId, game.Player), (blueId, game.Cpu) })
        {
            Console.WriteLine($"== {name}");
            for (var m = 1; m < palette.Count; m++)
            {
                var material = palette[(byte)m];
                var total = 0;
                var parts = new List<string>();
                foreach (var part in f.Voxels!.Parts)
                {
                    var n = part.Body.Grid.Initial((byte)m);
                    if (n > 0)
                    {
                        total += n;
                        parts.Add(string.Create(CultureInfo.InvariantCulture, $"{part.Kind}:{n}"));
                    }
                }

                if (total > 0 && (material.Vital || material.Name is "artery" or "cord" or "bone"))
                {
                    Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"  {material.Name,-8} vital={material.Vital} total={total} toKill={(material.Vital ? (int)MathF.Ceiling(total * (1f - FighterTuning.Default.OrganDeathFraction)) : 0)} [{string.Join(' ', parts)}]"));
                }
            }
        }
    }

    /// <summary>
    /// 突きだけを切り出す: 構えて立つ CPU の胸（みぞおちの少し上）へ、誰も握らない刀を切っ先から真っすぐ <paramref name="speed"/> で投げ、
    /// 歩ごとの接触（打ち込みの速さ・止まったか・削れたセル）と、切っ先が胸の表から入った深さを出す。
    /// </summary>
    [TestMethod]
    [DataRow(3f)]
    [DataRow(6f)]
    [DataRow(9f)]
    [DataRow(12f)]
    public void FreeKatanaThrust_IntoTheChest(float speed)
    {
        using var game = WeaponDrills.StillMatch();
        var chest = game.World.GetState(game.Cpu.Parts.Chest).Position;
        var into = -game.Cpu.Frame.Forward;
        var tip = Weapon.TipOf(WeaponKind.Katana);
        var orientation = WeaponDrills.Point(into);
        var katana = WeaponDrills.Launch(game, WeaponKind.Katana, orientation, tip, chest, into, speed);
        var lost = new Dictionary<string, int>();
        var firstTouch = float.NaN;
        var deepest = 0f;
        var surface = float.NaN;
        for (var f = 0; f < 60; f++)
        {
            game.Step(default, 1f / 240f);
            var state = game.World.GetState(katana.Body.BodyId);
            var tipWorld = Vector3.Transform(tip, state.Orientation) + state.Position;
            var depthAlong = Vector3.Dot(tipWorld - chest, into); // 胸の重心の面から切っ先までの、突く向きの距離
            foreach (var c in game.RecentCuts)
            {
                if (!c.Touched || (c.A != katana.Body && c.B != katana.Body))
                {
                    continue;
                }

                var other = c.A == katana.Body ? c.B : c.A;
                if (float.IsNaN(firstTouch))
                {
                    firstTouch = f;
                    surface = depthAlong;
                }

                var removed = c.RemovedFor(other);
                foreach (var r in removed)
                {
                    var name = BoxerAnatomy.Palette[r.Material].Name;
                    lost[name] = lost.GetValueOrDefault(name) + 1;
                }

                var axis = Vector3.Transform(Vector3.UnitX, state.Orientation);
                var dir = c.A == katana.Body ? c.Direction : -c.Direction;
                var nrm = c.A == katana.Body ? -c.Normal : c.Normal; // 刀へ向かう相手の面の法線を、刀から相手へ（打ち込む向き）にそろえる
                var partName = game.Cpu.Voxels!.Layers.Concat(game.Cpu.Voxels.Fragments).FirstOrDefault(p => p.Body == other)?.Kind.ToString() ?? "?";
                var mats = string.Join(',', removed.GroupBy(r => BoxerAnatomy.Palette[r.Material].Name).Select(g => $"{g.Key}:{g.Count()}"));
                Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                    $"  f={f,2} {partName,-8} [{mats}] face={BoxerAnatomy.Palette[c.A == katana.Body ? c.FaceB : c.FaceA].Name} v={Vector3.Dot(state.LinearVelocity, into),5:0.00} approach={c.ApproachSpeed,5:0.00} stop={(c.Stopped ? 1 : 0)} p={c.Pressure / 1e6f,7:0.0}MPa F={c.Force,6:0} spent={c.EnergySpent,5:0.00} removed={removed.Count,3} normal·axis={Vector3.Dot(Vector3.Normalize(nrm), axis),5:0.00} dir·axis={Vector3.Dot(dir, axis),5:0.00} tip={depthAlong * 100f,5:0.0}cm"));
            }

            if (!float.IsNaN(surface))
            {
                deepest = MathF.Max(deepest, depthAlong - surface);
            }
        }

        var after = Vector3.Dot(game.World.GetState(katana.Body.BodyId).LinearVelocity, into);
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"== thrust {speed} m/s: first touch f={firstTouch}, deepest past the surface {deepest * 100f:0.0} cm, speed left {after:0.00} m/s, lost [{string.Join(' ', lost.Select(kv => $"{kv.Key}:{kv.Value}"))}]"));
    }

    /// <summary>首の段（頭の格子の下の段）の材質の断面を字で出す（頸動脈を置く所を見る）。</summary>
    [TestMethod]
    public void NeckRows_Map()
    {
        var red = CharacterRoster.Get("albert");
        using var game = new BoxingGame(seed: 1, corners: CharacterBout.For(red, red, 1));
        var head = game.Cpu.Voxels!.PartOf(game.Cpu.Parts.Head)!;
        var grid = head.Body.Grid;
        var (nx, ny, nz) = grid.Dimensions;
        Console.WriteLine($"head dims {nx}x{ny}x{nz} cell {grid.CellSize}");
        for (var y = 0; y < 7; y++)
        {
            Console.WriteLine($"-- y={y}");
            for (var z = nz - 1; z >= 0; z--)
            {
                var row = new System.Text.StringBuilder();
                for (var x = 0; x < nx; x++)
                {
                    var m = grid.At(x, y, z);
                    row.Append(m switch { 0 => '.', BoxerAnatomy.Skin => 's', BoxerAnatomy.Muscle => 'm', BoxerAnatomy.Bone => 'B', BoxerAnatomy.Cord => 'C', BoxerAnatomy.Artery => 'A', BoxerAnatomy.Brain => 'b', _ => '?' });
                }

                Console.WriteLine($"z{z,2} {row}");
            }
        }
    }
}

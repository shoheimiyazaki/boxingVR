using System.Globalization;
using System.Numerics;
using System.Text;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>調査（P4、2026-12-08）: 部位ごとに、剛体の質量・慣性（箱の中心まわりの対角だけ）と、ボクセルの実測（重心のずれ・非対角）を並べる。環境変数 MC_OUT に書く。</summary>
[TestClass]
[TestCategory("Probe")]
public sealed class MassCentroidProbe
{
    [TestMethod]
    public void Dump()
    {
        var path = Environment.GetEnvironmentVariable("MC_OUT");
        if (string.IsNullOrEmpty(path)) { return; }
        var sb = new StringBuilder();
        var inv = CultureInfo.InvariantCulture;
        using var game = new BoxingGame(seed: 1);
        var f = game.Player;
        sb.AppendLine("part | kind | mass kg | centroid offset from box centre [mm] (x,y,z) | |offset|/halfdiag % | off-diag / min diag inertia % (max of xy,xz,yz) | cells");
        foreach (var part in f.Voxels!.Parts)
        {
            var body = part.Body;
            var grid = body.Grid;
            var cell = grid.CellSize;
            var vol = cell.X * cell.Y * cell.Z;
            double mass = 0, sx = 0, sy = 0, sz = 0;
            double ixx = 0, iyy = 0, izz = 0, ixy = 0, ixz = 0, iyz = 0;
            var n = 0;
            for (var i = 0; i < grid.CellCount; i++)
            {
                var m = grid.MaterialAt(i);
                if (m == 0) { continue; }
                var (x, y, z) = grid.Coordinates(i);
                var p = body.GridCenterLocal + ((new Vector3(x + 0.5f, y + 0.5f, z + 0.5f) * cell) - grid.HalfExtents);
                var w = grid.Palette[m].MechanicsOrDefault.Density * vol;
                mass += w; sx += w * p.X; sy += w * p.Y; sz += w * p.Z; n++;
                ixx += w * (p.Y * p.Y + p.Z * p.Z); iyy += w * (p.X * p.X + p.Z * p.Z); izz += w * (p.X * p.X + p.Y * p.Y);
                ixy -= w * p.X * p.Y; ixz -= w * p.X * p.Z; iyz -= w * p.Y * p.Z;
            }

            if (mass <= 0) { continue; }
            var c = new Vector3((float)(sx / mass), (float)(sy / mass), (float)(sz / mass));
            var halfDiag = grid.HalfExtents.Length();
            // 重心まわりの慣性へ（平行軸の定理の逆）
            var cc = new Vector3(c.X, c.Y, c.Z);
            double cxx = ixx - mass * (cc.Y * cc.Y + cc.Z * cc.Z), cyy = iyy - mass * (cc.X * cc.X + cc.Z * cc.Z), czz = izz - mass * (cc.X * cc.X + cc.Y * cc.Y);
            double cxy = ixy + mass * cc.X * cc.Y, cxz = ixz + mass * cc.X * cc.Z, cyz = iyz + mass * cc.Y * cc.Z;
            var minDiag = Math.Min(cxx, Math.Min(cyy, czz));
            var maxOff = Math.Max(Math.Abs(cxy), Math.Max(Math.Abs(cxz), Math.Abs(cyz)));
            sb.AppendLine(inv, $"{part.Kind,-9} mass {mass:0.000} kg  centroid ({c.X * 1000:0.0},{c.Y * 1000:0.0},{c.Z * 1000:0.0}) mm  {c.Length() / halfDiag * 100:0.0}% of half-diagonal  off-diag {maxOff / minDiag * 100:0.0}% of min diag  rigid mass {game.World.GetMass(body.BodyId):0.000}  cells {n}");
        }

        foreach (var kind in new[] { WeaponKind.Fist, WeaponKind.Glove })
        {
            var g = Weapon.Build(kind);
            var byMat = new Dictionary<string, (int Cells, double Kg)>();
            for (var i = 0; i < g.CellCount; i++)
            {
                var m = g.MaterialAt(i);
                if (m == 0) { continue; }
                var name = g.Palette[m].Name;
                var w = g.Palette[m].MechanicsOrDefault.Density * g.CellVolume;
                byMat[name] = byMat.TryGetValue(name, out var v) ? (v.Cells + 1, v.Kg + w) : (1, w);
            }

            sb.AppendLine(inv, $"weapon {kind}: mass {Weapon.MassOf(kind):0.000} kg, cell {g.CellSize.X * 1000:0.0} mm, filled volume {g.FilledCount * g.CellVolume * 1000:0.00} L, by material: {string.Join("; ", byMat.Select(kv => $"{kv.Key} {kv.Value.Cells} cells {kv.Value.Kg:0.000} kg"))}");
        }

        File.WriteAllText(path, sb.ToString());
    }
}

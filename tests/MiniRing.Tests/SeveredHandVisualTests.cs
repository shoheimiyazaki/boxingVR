using System.Numerics;
using Aigis.Foundation;
using Aigis.Render;
using MiniRing.Motion;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>
/// 刀を握ったまま前腕を断たれ、力の抜けた手が刀を放した後の、切り落とされた手を近くから撮る（2026-12-16、「切られた腕の先が古い球体の拳になる」）。
/// 古い球（肌色の小さな拳）ではなく、素手と同じボクセルの拳が破片の先に付いていることを目で見る（<c>.visualcheck/severed_hand_*.png</c>）。
/// 場面は <see cref="GripHandMatchTests.ACutOffHand_ThatLetsGoOfTheKatana_IsTheVoxelFist_NotTheOldSphere"/> と同じ。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class SeveredHandVisualTests
{
    private const uint Width = 800;
    private const uint Height = 600;
    private const float Dt = 1f / 240f;

    [TestMethod]
    [TestCategory("visual")]
    public void ACutOffHand_ThatLetGoOfTheKatana_FromCloseUp()
    {
        var output = Path.Combine(RepoRoot(), ".visualcheck");
        Directory.CreateDirectory(output);
        using var renderer = new HeadlessRenderer(Width, Height);
        using var game = new BoxingGame(seed: 1, corners: SwordTraining.Corners(WeaponKind.Katana, 2.535f));
        Play(game, 1.7f);
        var f = game.Cpu;
        var forearm = f.ForearmId(Hand.Right);
        var part = f.Voxels!.PartOf(forearm)!;
        var cells = part.Body.Grid;
        var n = cells.Dimensions.X;
        var cutAt = part.DistalHigh ? (int)(n * 0.3f) : n - 1 - (int)(n * 0.3f);
        var axis = part.SeverAxis ?? 0;
        var removed = new List<Aigis.Foundation.Voxels.RemovedVoxel>();
        for (var i = 0; i < cells.CellCount; i++)
        {
            var c = cells.Coordinates(i);
            if ((axis == 0 ? c.X : axis == 1 ? c.Y : c.Z) == cutAt && cells.MaterialAt(i) != 0)
            {
                cells.Break(i, removed);
            }
        }

        game.BreakBone(f, f.Voxels.BreakIfSevered(forearm)!, 1f);
        Play(game, 5.5f); // 力の抜けた手が刀を放す（GripHandMatchTests と同じ）

        var hand = f.GloveCenter(Hand.Right);
        var toward = game.Player.ChestPosition - f.ChestPosition;
        toward.Y = 0f;
        toward = Vector3.Normalize(toward);
        var side = Vector3.Normalize(Vector3.Cross(toward, Vector3.UnitY));
        foreach (var (name, offset) in new[]
        {
            ("side", (side * 0.35f) + new Vector3(0f, 0.15f, 0f)),
            ("above", new Vector3(0f, 0.4f, 0f) + (toward * 0.1f)),
        })
        {
            var (vp, displayEye) = game.Display.Camera(hand + offset, hand, name == "above" ? toward : Vector3.UnitY, 50f * MathF.PI / 180f, (float)Width / Height, 0.02f, 30f);
            var (instances, lines) = (new List<PrimitiveInstance>(), new List<DebugLine>());
            BoxingRenderer.Fill(game, showTargetGhosts: false, instances, lines);
            var voxels = f.Voxels.Layers.Concat(f.Voxels.Fragments).Select(p => p.Draw()).ToList();
            foreach (var weapon in game.Weapons.Where(w => game.WielderOf(w) == f))
            {
                weapon.AddDraws(voxels, f.Voxels.SkinColor);
            }

            game.Display.Voxels(voxels);
            var rgba = renderer.RenderPrimitiveScene(ArenaLook.Background, vp, instances, lines, [],
                lighting: game.BuildLighting(), cameraPosition: displayEye, voxels: voxels);
            PngWriter.WriteRgba(Path.Combine(output, $"severed_hand_{name}.png"), (int)Width, (int)Height, rgba);
        }
    }

    private static void Play(BoxingGame game, float seconds)
    {
        for (var i = 0; i < (int)(seconds * 240f); i++)
        {
            game.Step(default, Dt);
        }
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "MiniRing.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? AppContext.BaseDirectory;
    }
}

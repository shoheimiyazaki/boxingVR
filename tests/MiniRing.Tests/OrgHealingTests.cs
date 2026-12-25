using Aigis.Foundation.Voxels;
using MiniRing.Arena;

namespace MiniRing.Tests;

/// <summary>
/// ラウンドの間の再生はどの団体でもゆっくり（2026-12-25、ユーザーの指定「全団体で治る速度はゆっくりめに」）: 同じ顔の削れを、その団体の休み 1 回にかけて、試合の道
/// （<see cref="BoxingGame"/> の休み）で戻った割合を見る。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class OrgHealingTests
{
    private const float Dt = 1f / 240f;

    /// <summary>撮影の既定の休み（<see cref="MatchRules.Tv"/>）。</summary>
    private static float BreakSeconds => MatchRules.Tv.BreakSeconds;

    /// <summary>
    /// 顔の層の外側 <paramref name="depth"/> 層を削る（顔じゅうを殴られて表面が削れた状態の代わり）。削ったセルの数を返す。
    /// 1 層ずつ「今の空きに接するセル」を集めてから壊す（その層の中で連鎖させない）。
    /// </summary>
    private static int CarveFace(Fighter f, int depth)
    {
        var grid = f.Voxels!.Face!.Body.Grid;
        var before = grid.FilledCount;
        var (nx, ny, nz) = grid.Dimensions;
        var removed = new List<RemovedVoxel>();
        for (var layer = 0; layer < depth; layer++)
        {
            var shell = new List<int>();
            for (var i = 0; i < grid.CellCount; i++)
            {
                if (grid.MaterialAt(i) == 0)
                {
                    continue;
                }

                var (x, y, z) = grid.Coordinates(i);
                if (Open(x - 1, y, z) || Open(x + 1, y, z) || Open(x, y - 1, z) || Open(x, y + 1, z) || Open(x, y, z - 1) || Open(x, y, z + 1))
                {
                    shell.Add(i);
                }
            }

            foreach (var i in shell)
            {
                grid.Break(i, removed);
            }
        }

        return before - grid.FilledCount;

        bool Open(int x, int y, int z) => x < 0 || y < 0 || z < 0 || x >= nx || y >= ny || z >= nz || grid.At(x, y, z) == 0;
    }

    /// <summary>
    /// 決まり <paramref name="rules"/> の試合で、1 ラウンド目の途中に CPU の顔を削り、休みを 1 回終えた所（2 ラウンド目の始め）で、削った分の何割が戻ったか。
    /// </summary>
    private static (int Carved, float Back) HealedOverOneBreak(MatchRules rules)
    {
        var timed = rules with { RoundSeconds = 1.678f, Rounds = 2, IntroSeconds = 0f, EndSeconds = 0f };
        using var game = new BoxingGame(seed: 1, corners: new BoxingCorners("still", _ => new StandGuard(), _ => new StandGuard()), rules: timed);
        for (var t = 0f; t < 0.8392f; t += Dt)
        {
            game.Step(default, Dt);
        }

        var grid = game.Cpu.Voxels!.Face!.Body.Grid;
        var carved = CarveFace(game.Cpu, depth: 3);
        var wounded = grid.FilledCount;
        var sawBreak = false;
        while (game.MatchRound < 2 && !game.MatchOver)
        {
            game.Step(default, Dt);
            sawBreak |= game.InBreak;
        }

        Assert.IsTrue(sawBreak, "the match went through one break");
        return (carved, (float)(grid.FilledCount - wounded) / carved);
    }

    [TestMethod]
    public void ACarvedFace_IsStillCarvedAfterOneBreak_InEveryOrganization()
    {
        foreach (var id in new[] { "wvc", "ivf", "vfc" })
        {
            var (carved, back) = HealedOverOneBreak(TvShowRules.Rules(2, id == "vfc" ? MatchRules.Vfc.BreakSeconds : BreakSeconds, Organizations.Get(id)));
            Console.WriteLine($"{id}: face carved {carved} cells, {back:P1} back after one break");
            Assert.IsGreaterThan(0f, back, $"{id}: it heals a little");
            Assert.IsLessThan(id == "vfc" ? 0.15f : 0.05f, back, $"{id}: most of the wound is still there (vfc rests 2.5 times longer)");
        }
    }
}

using System.Numerics;
using Aigis.Foundation.Voxels;
using MiniRing.Voxels;

namespace MiniRing.Tests;

/// <summary>
/// 目（2026-11-18、指示書 D）: 黒目が注目している方へ動く・まぶたでまばたき。どちらも描くだけ（見た目）で、材質のセル・試合の計算は変えない。
/// </summary>
[TestClass]
[TestCategory("L3c")]
public sealed class EyeLookTests
{
    /// <summary>
    /// 白目が 2 段ある目（部品 eyes.5）の顔。F3 の目の部品はほかは白目が 1 段で、黒目の上下・まばたきの途中が見分けられない。
    /// </summary>
    internal static FaceSpec RoundEyes(string name)
    {
        var spec = FaceSpec.For(name);
        var parts = spec.Parts.ToDictionary(p => p.Key, p => p.Value);
        parts["eyes"] = new Dictionary<string, float> { ["eyes.5"] = 1f };
        return spec with { Parts = parts };
    }

    private static (BoxingGame Game, VoxelPart Head) Make()
    {
        var game = new BoxingGame(seed: 1, corners: new BoxingCorners("guard", _ => new StandGuard(), _ => new StandGuard()) with { CpuFaceSpec = RoundEyes("guard") });
        for (var i = 0; i < 50; i++)
        {
            game.Step(default, 1f / 60f);
        }

        // 目は顔の層（頭の剛体に重ねた 7 mm の格子: FaceLayer）にある。
        return (game, game.Cpu.Voxels!.Face!);
    }

    private static EyeScan ScanAt(VoxelPart head, Vector3 localTarget, float closure = 0f)
    {
        var toWorld = head.Body.GridToWorld();
        Assert.IsTrue(Matrix4x4.Invert(toWorld, out var inv));
        return EyeGaze.Scan(head.Body.Grid, inv, Vector3.Transform(localTarget, toWorld), closure);
    }

    /// <summary>視線・まばたきは目のセルだけを塗り直す（頭全体を書き直すと、細かい顔では 1 フレームに数 ms かかる）。結果は、全部を書き直したときと同じ。</summary>
    [TestMethod]
    public void MovingTheEyes_RepaintsOnlyTheEyes_AndLooksTheSameAsAFullRewrite()
    {
        var (game, head) = Make();
        using var _ = game;
        var toWorld = head.Body.GridToWorld();
        EyePose Looking(float x, float closure) => new(closure, Vector3.Transform(new Vector3(x, 0f, 2.817f), toWorld));
        head.Draw(0f, Looking(5.634f, 0f));
        foreach (var pose in new[] { Looking(-5.634f, 0f), Looking(-5.634f, 0.5f), Looking(0f, 1f), Looking(5.634f, 0f) })
        {
            var before = head.Volume.Revision;
            head.Draw(0f, pose);
            Assert.AreEqual(before + 1, head.Volume.Revision, "the look changed once");
            var changed = head.Volume.GetUploadBounds(before);
            Assert.IsLessThan(head.Volume.Depth / 2, changed.Depth, "only the front of the face is uploaded");
            var moved = head.Volume.Rgba.ToArray();
            head.Volume.Paint(head.Body.Grid, Vector4.One, Vector4.One); // 次の描画で全部を書き直させる
            head.Draw(0f, pose);
            CollectionAssert.AreEqual(head.Volume.Rgba, moved);
        }
    }

    [TestMethod]
    public void ThePupilStaysInsideWhatIsLeftOfTheWhite()
    {
        var (game, head) = Make();
        using var _ = game;
        var grid = head.Body.Grid;
        var before = ScanAt(head, new Vector3(5.634f, 0f, 2.817f));
        // +X 側の目の白目を全部削る: その目は塗らない（-1）。もう一方の目はそのまま動く。
        var cells = Enumerable.Range(0, grid.CellCount).Where(i => grid.MaterialAt(i) is BoxerAnatomy.Eye or BoxerAnatomy.Pupil && grid.Coordinates(i).X >= grid.Dimensions.X / 2).ToList();
        Assert.IsTrue(cells.Count > 0);
        foreach (var i in cells)
        {
            grid.Break(i, new List<RemovedVoxel>());
        }

        var after = ScanAt(head, new Vector3(5.634f, 0f, 2.817f));
        Assert.AreEqual(-1, after.Pupil0);
        Assert.AreEqual(before.Pupil1, after.Pupil1);
        Assert.AreNotEqual(-1, after.Pupil1);
    }

    /// <summary>
    /// 回帰: 顔の層では、もとの瞳のセルが顔の色の表の瞳の色のまま残り、視線で動かした黒目と合わせて 1 つの目に黒目が 2 つ見えた
    /// （2026-11-23、ユーザー）。どこを見ていても、目ごとに黒目はひとかたまり（虹彩の円の中）。
    /// </summary>
    [TestMethod]
    public void EachEyeShowsExactlyOneIrisWhereverItLooks()
    {
        var (game, head) = Make();
        using var _ = game;
        var grid = head.Body.Grid;
        var half = grid.Dimensions.X / 2;
        foreach (var target in new[] { new Vector3(0f, 0f, 5.634f), new Vector3(5.634f, 0f, 2.817f), new Vector3(-5.634f, 2.817f, 2.817f), new Vector3(2.817f, -2.817f, 5.634f) })
        {
            var toWorld = head.Body.GridToWorld();
            var draw = head.Draw(0f, new EyePose(0f, Vector3.Transform(target, toWorld)));
            var rgba = draw.Volume.Rgba;
            var (w, h, _d) = grid.Dimensions;
            var dark = new List<(int X, int Y)>[] { [], [] };
            for (var i = 0; i < grid.CellCount; i++)
            {
                if (grid.MaterialAt(i) is not (BoxerAnatomy.Eye or BoxerAnatomy.Pupil))
                {
                    continue;
                }

                var (x, y, z) = grid.Coordinates(i);
                var t = 4 * (x + (w * (y + (h * z))));
                if (((rgba[t] + rgba[t + 1] + rgba[t + 2]) / (3f * 255f)) < 0.5f) // 白目は明るく、瞳は暗い（既定の色）
                {
                    dark[x >= half ? 0 : 1].Add((x, y));
                }
            }

            foreach (var eye in dark)
            {
                Assert.IsNotEmpty(eye, $"an eye looking at {target} shows its iris");
                var across = eye.Max(a => eye.Max(b => new Vector2((a.X - b.X) * grid.CellSize.X, (a.Y - b.Y) * grid.CellSize.Y).Length()));
                Assert.IsLessThanOrEqualTo(2f * FaceDesign.IrisRadius * 0.01f + 1e-4f, across, $"one iris, not two, looking at {target}");
            }
        }
    }

    [TestMethod]
    public void EyeAnimationDoesNotChangeTheMaterialsOrThePhysics()
    {
        var (game, head) = Make();
        using var _ = game;
        var grid = head.Body.Grid;
        var before = string.Join(',', Enumerable.Range(0, grid.CellCount).Select(i => grid.MaterialAt(i)));
        var version = grid.Version;
        head.Draw(0f, new EyePose(1f, new Vector3(1f, 1f, 1f)));
        Assert.AreEqual(before, string.Join(',', Enumerable.Range(0, grid.CellCount).Select(i => grid.MaterialAt(i))));
        Assert.AreEqual(version, grid.Version);
    }

    [TestMethod]
    public void BlinkRateAndStateFollowTheCondition()
    {
        static (int Blinks, float MaxClosure) Run(float winded, float awareness, bool dead, int seed = 7, float seconds = 100.7f)
        {
            var eyes = new EyeBlink();
            var blinks = 0;
            var wasShut = false;
            var max = 0f;
            for (var t = 0f; t < seconds; t += 1f / 120f)
            {
                eyes.Advance(1f / 120f, seed, winded, awareness, dead);
                var shut = eyes.Closure > 0.8f;
                blinks += shut && !wasShut ? 1 : 0;
                wasShut = shut;
                max = MathF.Max(max, eyes.Closure);
            }

            return (blinks, max);
        }

        var calm = Run(0f, 1f, false);
        var tired = Run(1f, 1f, false);
        Assert.IsTrue(calm.Blinks is >= 8 and <= 30, $"calm: about one blink per 2-6 s ({calm.Blinks}/min)");
        Assert.IsTrue(tired.Blinks > calm.Blinks * 1.5f, $"tired blinks more ({tired.Blinks} vs {calm.Blinks})");
        Assert.AreEqual(Run(0.3f, 1f, false, 7), Run(0.3f, 1f, false, 7), "deterministic for the same seed");

        var dead = new EyeBlink();
        dead.Advance(0.1678f, 1, 0f, 0f, true);
        Assert.AreEqual(1f, dead.Closure, 1e-4f);
        var unconscious = new EyeBlink();
        unconscious.Advance(0.1678f, 1, 0f, 0f, false);
        Assert.IsTrue(unconscious.Closure > 0.85f, "no awareness: the lids hang almost shut");
        var half = new EyeBlink();
        half.Advance(0.02685f, 1, 0f, 0.5f, false);
        Assert.IsTrue(half.Closure is > 0.1f and < 0.6f, $"dim awareness: half-lidded ({half.Closure:0.00})");
    }

    [TestMethod]
    public void BeingHitCloseToTheEyesMakesAReflexBlinkThatScalesWithTheBlow()
    {
        static float Hold(float energy, float distance)
        {
            var eyes = new EyeBlink();
            eyes.Advance(0.02685f, 3, 0f, 1f, false);
            eyes.Flinch(energy, distance);
            eyes.Advance(0.02685f, 3, 0f, 1f, false);
            Assert.IsTrue(eyes.Closure > 0.9f, "closes immediately");
            var t = 0f;
            while (eyes.Closure > 0.5f && t < 3.357f)
            {
                eyes.Advance(0.01f, 3, 0f, 1f, false);
                t += 0.01f;
            }

            return t;
        }

        var hard = Hold(1690f, 0.1408f);
        var soft = Hold(140.8f, 0.1408f);
        var far = Hold(1690f, 1.69f);
        Assert.IsTrue(hard > soft, $"harder blow, longer shut ({hard:0.00} vs {soft:0.00})");
        Assert.IsTrue(hard > far, $"blow nearer the eyes, longer shut ({hard:0.00} vs {far:0.00})");
    }

    [TestMethod]
    public void TheFighterLooksAtTheOpponentsHead()
    {
        var (game, _) = Make();
        using var _ = game;
        var target = EyeGaze.TargetOf(game.Player, game.Cpu);
        Assert.IsNotNull(target);
        Assert.IsTrue(Vector3.Distance(target.Value, game.Cpu.HeadPosition) < 0.1408f, "no glove coming: the opponent's head");
    }
}

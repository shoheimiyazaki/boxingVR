using System.Numerics;
using MiniRing.Arena;

namespace MiniRing.Tests;

/// <summary>
/// 釣り合いの撮影用の舞台（<see cref="RingLayout.BalanceStage"/>、<c>--stage balance</c>）: 面の高さは今までのリングと同じで、ロープ・ポスト・金網が無く、
/// 立つ体はドリルのリングと同じに立つ。今までの場（既定・檻）は変わらない（チェックサムの一致は statedump の前後比べで確かめた。ここでは形の違いだけ）。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class BalanceStageTests
{
    private const float Dt = 1f / 240f;

    private static BoxingGame Stand(RingLayout? layout)
    {
        var corners = new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard());
        return new BoxingGame(seed: 1, corners: layout is null ? corners : corners with { Ring = layout });
    }

    /// <summary>中心から水平に、リングの縁の外まで飛ばした光線が、静的な物（ロープ・ポスト・金網・壁）に当たるか。腰から胸の高さ（ロープの高さ）の 3 本 × 8 方向。</summary>
    private static bool HitsAnythingAroundTheEdge(BoxingGame game)
    {
        var center = game.Layout.Center;
        var reach = game.Layout.Circumradius + 0.5f;
        foreach (var rise in new[] { 0.34f, 0.56f, 0.79f })
        {
            for (var k = 0; k < 8; k++)
            {
                var angle = k * MathF.PI / 4f;
                var direction = new Vector3(MathF.Cos(angle), 0f, MathF.Sin(angle));
                var origin = new Vector3(center.X, BoxingGame.RingSurfaceHeight + rise, center.Z);
                if (game.World.Raycast(origin, direction, reach, includeStatics: true, includeDynamics: false) is not null)
                {
                    return true;
                }
            }
        }

        return false;
    }

    [TestMethod]
    public void BalanceStage_HasNoRopesPostsOrWalls_AndTheSameFloorHeight()
    {
        using var open = Stand(RingLayout.BalanceStage);
        using var roped = Stand(RingLayout.DrillBoxing);
        using var cage = Stand(RingLayout.Cage);

        // 対照: ロープ・金網のある場は同じ光線が当たる（光線の測り方が効いている）。
        Assert.IsTrue(HitsAnythingAroundTheEdge(roped), "the roped ring stops a horizontal ray at rope height");
        Assert.IsTrue(HitsAnythingAroundTheEdge(cage), "the cage stops a horizontal ray at wall height");
        Assert.IsFalse(HitsAnythingAroundTheEdge(open), "the balance stage has no rope, post or wall to hit");

        // 床の面の高さはリングと同じ（体の釣り合いの道具が RingSurfaceHeight を読む）。
        foreach (var game in new[] { open, roped })
        {
            var down = game.World.Raycast(game.Layout.Center + new Vector3(0f, BoxingGame.RingSurfaceHeight + 1f, 0f), -Vector3.UnitY, 3f, includeStatics: true, includeDynamics: false);
            Assert.IsNotNull(down);
            Assert.AreEqual(BoxingGame.RingSurfaceHeight, down.Value.Point.Y, 0.003f, "the canvas top is at the ring surface height");
        }

        Assert.AreEqual(BoxingGame.RingSurfaceHeight, open.Ring.SurfaceHeight, 1e-6f);
        // 面の縁（ロープの無い所）も床の高さのまま: 縁の 20 cm 内側の真下に床がある。
        var edge = open.Layout.Center + new Vector3(open.Layout.Half - 0.2f, BoxingGame.RingSurfaceHeight + 1f, 0f);
        var atEdge = open.World.Raycast(edge, -Vector3.UnitY, 3f, includeStatics: true, includeDynamics: false);
        Assert.IsNotNull(atEdge);
        Assert.AreEqual(BoxingGame.RingSurfaceHeight, atEdge.Value.Point.Y, 0.003f);
    }

    [TestMethod]
    public void BalanceStage_IsBigAndStartsApartInTheMiddle()
    {
        var layout = RingLayout.BalanceStage;
        Assert.AreEqual(layout, layout.Validated());
        Assert.IsTrue(layout.IsOpenFloor);
        Assert.IsFalse(layout.IsCage);
        Assert.IsFalse(layout.FromCorners);
        Assert.IsGreaterThan(RingLayout.StandardSize, layout.Size, "bigger than the match ring so a stepping or pushed body keeps its floor");
        Assert.IsGreaterThan(1.5f, layout.StartGap, "the opponent starts outside punching reach");
        Assert.AreEqual(0f, layout.BoundaryInset, "no rope collider eats into the floor");
        // 始めの位置から縁まで十分ある。
        Assert.IsGreaterThan(2f, layout.EdgeDistance(layout.Center + new Vector3(0f, 0f, layout.StartGap * 0.5f)));
    }

    [TestMethod]
    public void Fighter_StandsOnTheBalanceStage_LikeInTheDrillRing()
    {
        using var open = Stand(RingLayout.BalanceStage);
        using var drill = Stand(null);
        var steps = (int)(3f / Dt);
        for (var i = 0; i < steps; i++)
        {
            open.Step(default, Dt);
            drill.Step(default, Dt);
        }

        foreach (var (stage, drillFighter) in new[] { (open.Player, drill.Player), (open.Cpu, drill.Cpu) })
        {
            var height = stage.PelvisPosition.Y - BoxingGame.RingSurfaceHeight;
            var drillHeight = drillFighter.PelvisPosition.Y - BoxingGame.RingSurfaceHeight;
            Assert.IsGreaterThan(0.6f, height, "still on its feet");
            Assert.AreEqual(drillHeight, height, 0.03f, "stands as high as in the drill ring (same floor, same body)");
        }
    }

    [TestMethod]
    public void StageOption_IsParsedInOnePlace()
    {
        Assert.IsNull(BalanceStage.Layout(Options.Parse([], BalanceStage.OptionName)));
        Assert.AreEqual(RingLayout.BalanceStage, BalanceStage.Layout(Options.Parse(["--stage", "balance"], BalanceStage.OptionName)));
        Assert.ThrowsExactly<ArgumentException>(() => BalanceStage.Layout(Options.Parse(["--stage", "moon"], BalanceStage.OptionName)));

        var corners = new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard()).StartingAtCorners();
        Assert.IsTrue(corners.Ring!.FromCorners);
        var staged = BalanceStage.Apply(corners, Options.Parse(["--stage", "balance"], BalanceStage.OptionName));
        Assert.AreEqual(RingLayout.BalanceStage, staged.Ring, "the stage replaces the corner start (the subject stands in the middle)");
        Assert.AreSame(corners, BalanceStage.Apply(corners, Options.Parse([], BalanceStage.OptionName)), "without --stage nothing changes");
    }

    [TestMethod]
    public void BalanceCamera_StaysSideOnAndLevel_AndFollowsTheSubject()
    {
        using var game = Stand(RingLayout.BalanceStage);
        var camera = new BalanceStageCamera(16f / 9f);
        for (var i = 0; i < 240; i++)
        {
            game.Step(default, Dt);
        }

        // 返す目は表示の空間（部屋の内側へ寄せたあと）。比べる値も表示の空間へ直す。
        var display = DisplaySpace.Standard;
        var (_, eye) = camera.View(game.Cpu, game.Ring.SurfaceHeight, 1f / 30f);
        var pelvis = display.Point(game.Cpu.PelvisPosition);
        Assert.IsLessThan(pelvis.X - display.Length(1.5f), eye.X, "looks along +X from the -X side");
        Assert.AreEqual(pelvis.Z, eye.Z, 1e-3f, "side-on: the eye is level with the subject across the floor");
        var surface = display.Length(game.Ring.SurfaceHeight);
        Assert.IsInRange(surface + display.Length(0.5f), surface + display.Length(1.2f), eye.Y, "the eye is at about mid body height (horizon level, feet and head in view)");

        // 被写体が動いたら追う（水平だけ。高さは追わない）。
        var later = eye;
        for (var i = 0; i < 90; i++)
        {
            (_, later) = camera.View(game.Cpu, game.Ring.SurfaceHeight, 1f / 30f);
        }

        Assert.AreEqual(eye.Y, later.Y, display.Length(0.05f), "standing still: the height does not wander");
    }
}

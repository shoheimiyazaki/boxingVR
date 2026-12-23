using System.Numerics;
using MiniRing.Bots;
using MiniRing.Replay;
using MiniRing.Venues;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>
/// 段 S1c（解体現場、docs/plans/STAGES_PLAN.md §8）の物理を回す部分: 吊った鉄球の振り（周期・クレーンが保つエネルギー・速さの跳ね）、
/// 鉄球が壁を崩す量の順（重い球ほど・弱い材料ほど多く崩れる）、崩れた塊が床に残ること、記録の再生。
/// 測った値の写しは持たず、物理の式（振り子の周期・振れ幅のエネルギー）と同じビルドの中の比べで確かめる（CLAUDE.md §4.5）。速い部分は <see cref="StageDemolitionTerrainTests"/>。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class StageDemolitionTests
{
    private const float Dt = 1f / 240f;

    /// <summary>選手を鉄球と壁から離れた所に立たせたまま（動かない操作）にした解体現場。</summary>
    private static BoxingCorners Still(Venue venue) =>
        new BoxingCorners("bout", s => new StationaryControl(BotCatalog.Create("swarmer", s)), s => new StationaryControl(BotCatalog.Create("champion", s)), VoxelGloves: true)
            with { Venue = venue with { Starts = [[-4.5f, 0f, -1.2f], [-2.5f, 0f, -1.2f]] } };

    /// <summary>
    /// 壁の無い所で振る鉄球: 周期は吊り具の長さの振り子の周期 2π√(L/g)（球の回りの慣性の分だけわずかに長い）。クレーンは振りのエネルギーを
    /// 振れ幅の位置エネルギー m g L (1 − cos A) の近くに保ち、球はその振れ幅の底の速さを超えて跳ねない（当たりの押し戻しが吊り具と戦わない）。
    /// </summary>
    [TestMethod]
    public void WreckingBall_SwingsWithThePendulumPeriod_AndTheCraneHoldsItsEnergy()
    {
        // 動かない吊り点の振り子の式と比べるので、旋回と、球の通り道へ落ちる物は外す。
        var full = VenueCatalog.Get("demolition");
        var venue = full with { Walls = [], Collapse = null, Swings = [.. full.Swings!.Select(s => s with { Slew = null })] };
        using var game = new BoxingGame(seed: 1, corners: Still(venue));
        var swing = venue.Swings![0];
        var g = MathF.Abs(game.World.Gravity.Y);
        var period = 2f * MathF.PI * MathF.Sqrt(swing.Length / g);
        var amplitude = swing.Amplitude * MathF.PI / 180f;
        var target = game.Swings[0].Mass * g * swing.Length * (1f - MathF.Cos(amplitude));
        var bottomSpeed = MathF.Sqrt(2f * g * swing.Length * (1f - MathF.Cos(amplitude)));

        var along = swing.DirectionVector;
        var previous = Vector3.Dot(game.Swings[0].Velocity, along);
        var turns = new List<float>();
        var maxSpeed = 0f;
        var energies = new List<float>();
        for (var i = 0; i < (int)(30f / Dt); i++)
        {
            game.Step(default, Dt);
            var s = game.Swings[0];
            var u = Vector3.Dot(s.Velocity, along);
            if (previous > 0f != u > 0f)
            {
                turns.Add(i * Dt); // 振りの端（向きの速さの符号が変わる）
            }

            previous = u;
            maxSpeed = MathF.Max(maxSpeed, s.Velocity.Length());
            if (i * Dt > 15f)
            {
                energies.Add(s.Energy);
            }
        }

        Assert.IsGreaterThan(8, turns.Count, "30 秒の間に振れ続ける");
        var measured = 2f * (turns[^1] - turns[2]) / (turns.Count - 3); // 端から端は半周期
        Assert.AreEqual(period, measured, 0.05f * period, "周期は吊り具の長さの振り子の周期");
        Assert.AreEqual(target, energies.Average(), 0.15f * target, "クレーンは振れ幅のエネルギーの近くに保つ");
        Assert.IsLessThan(1.1f * bottomSpeed, maxSpeed, "振れ幅の底の速さを超えて跳ねない");
    }

    /// <summary>
    /// クレーンの旋回: 吊り点が種ごとに違う角へ回り、球の通り道が動く。回っている間も、球は振れ幅の底の速さと吊り点の速さの和を超えて跳ねない（旋回が余分なエネルギーを足さない）。
    /// </summary>
    [TestMethod]
    public void SlewingCrane_MovesTheBallsPath_WithoutThrowingTheBall()
    {
        var full = VenueCatalog.Get("demolition");
        var venue = full with { Walls = [], Collapse = null };
        var swing = venue.Swings!.First(s => s.Slew is not null);
        var index = venue.Swings!.ToList().IndexOf(swing);
        var ends = new List<Vector3>();
        foreach (var seed in (int[])[1, 2])
        {
            using var game = new BoxingGame(seed: seed, corners: Still(venue));
            var bottomSpeed = MathF.Sqrt(2f * MathF.Abs(game.World.Gravity.Y) * swing.Length * (1f - MathF.Cos(swing.Amplitude * MathF.PI / 180f)));
            var start = game.Swings[index].Pivot;
            var travelled = 0f;
            for (var i = 0; i < (int)(20f / Dt); i++)
            {
                game.Step(default, Dt);
                var s = game.Swings[index];
                travelled = MathF.Max(travelled, (s.Pivot - start).Length());
                Assert.IsLessThan(1.15f * (bottomSpeed + s.PivotVelocity.Length()), s.Velocity.Length(), $"種 {seed} の {i * Dt:0.0} s: 旋回が球を跳ばさない");
            }

            Assert.IsGreaterThan(swing.Radius, travelled, "吊り点は球の半径より大きく動く（通り道が変わる）");
            ends.Add(game.Swings[index].Pivot);
        }

        Assert.AreNotEqual(ends[0], ends[1], "種ごとに違う所へ回る");
    }

    /// <summary>
    /// 壁の崩れ方の順: 同じ壁に同じ振りで当てると、重い（大きい）球ほど多く崩し、同じ球なら弱い材料（れんが）の壁がコンクリートより多く崩れる。
    /// 崩れて離れた塊は床（解体中の階の版か下の地面）に残る（落ち続けない）。
    /// </summary>
    [TestMethod]
    public void HeavierBalls_AndWeakerWalls_BreakMore_AndRubbleStaysOnTheFloor()
    {
        var bigBrick = Broken(radius: 0.35f, material: "brick", out var rubbleBottom, out var rubble);
        var smallBrick = Broken(radius: 0.2f, material: "brick", out _, out _);
        var bigConcrete = Broken(radius: 0.35f, material: "concrete", out _, out _);
        Assert.IsGreaterThan(0, bigBrick, "鉄球はれんがの壁を崩す");
        Assert.IsLessThan(bigBrick, smallBrick, "軽い球は重い球より崩さない");
        Assert.IsLessThan(bigBrick, bigConcrete, "コンクリートの壁はれんがの壁より崩れない");
        Assert.IsGreaterThan(0, rubble, "崩れて離れた塊がある");
        Assert.IsGreaterThan(-4f, rubbleBottom, "崩れた塊は床に残る（下の地面 −3.5 m より下へ落ち続けない）");
    }

    /// <summary>鉄球の通り道に立てた 1 枚の壁を 20 秒打たせ、元の壁から減ったセルの数（崩れて離れた分を含む）と、離れた塊のいちばん低い高さ（床からの相対）を返す。</summary>
    private static int Broken(float radius, string material, out float rubbleBottom, out int rubble)
    {
        var baseVenue = VenueCatalog.Get("demolition");
        var swing = baseVenue.Swings![0] with { Radius = radius, Slew = null }; // どの球も同じ所で壁に当てる（旋回で通り道をずらさない）
        var wall = baseVenue.Walls!.First(w => w.Name == "brick-back") with { Material = material };
        var venue = baseVenue with { Walls = [wall], Swings = [swing], Collapse = null };
        using var game = new BoxingGame(seed: 1, corners: Still(venue));
        var before = game.Walls[0].Body.Grid.FilledCount;
        for (var i = 0; i < (int)(20f / Dt); i++)
        {
            game.Step(default, Dt);
        }

        var surface = game.Ring.SurfaceCenter.Y;
        var pieces = game.Weapons.Where(w => w.Kind == WeaponKind.Wall && w.IsPiece).ToList();
        rubble = pieces.Count;
        rubbleBottom = pieces.Count == 0 ? 0f : pieces.Min(p => game.World.GetState(p.Body.BodyId).Position.Y) - surface;
        return before - game.Walls[0].Body.Grid.FilledCount;
    }

    /// <summary>床の板（<c>floor-*</c>）の中心の、リングの面からの水平の位置。</summary>
    private static Vector3 TileCenter(VenueWall wall) => new(wall.Center[0], 0f, wall.Center[2]);

    /// <summary>
    /// 床抜け（段 S1c の残り）: 床の板は壁と同じボクセルの板で、足元の留めは目地のモルタルの強さ（× 支えに載る面積）で切れる。鉄球の打撃で板が支えを離れると、
    /// その板の面は足の下の面（<see cref="Terrain"/>）から無くなり（下の階の床の高さが読める）、留めが切れない同じ板（<c>Bond: rigid</c>）はいつまでも床のまま。
    /// 同じビルドの中の比べ（金型なし）。
    /// </summary>
    [TestMethod]
    public void FloorTiles_BreakOffUnderTheBall_AndTheirSurfaceGoesAway_UnlessTheyAreRigid()
    {
        var venue = VenueCatalog.Get("demolition");
        var tiles = venue.Walls!.Select((w, i) => (w, i)).Where(t => t.w.Name.StartsWith("floor", StringComparison.Ordinal)).ToArray();
        Assert.IsGreaterThan(0, tiles.Length, "解体現場に床の板がある");

        int Gaps(VenueWall[] walls)
        {
            using var game = new BoxingGame(seed: 1, corners: Still(venue with { Walls = walls }));
            for (var i = 0; i < (int)(25f / Dt); i++)
            {
                game.Step(default, Dt);
            }

            var surface = game.Ring.SurfaceCenter;
            return tiles.Count(t => game.Terrain.Below(TileCenter(t.w) + surface, 0.25f).Y - surface.Y < -1f);
        }

        var broken = Gaps([.. venue.Walls!]);
        var rigid = Gaps([.. venue.Walls!.Select(w => w.Name.StartsWith("floor", StringComparison.Ordinal) ? w with { Bond = "rigid" } : w)]);
        Assert.IsGreaterThan(0, broken, "鉄球に打たれた板は支えを離れ、そこの床の面が無くなって下の階の床が読める");
        Assert.AreEqual(0, rigid, "留めが切れない板（rigid）はいつまでも床のまま");
        Assert.IsLessThan(tiles.Length, broken, "床の全部が抜けるわけではない（打たれた所だけ）");
    }

    /// <summary>
    /// 床が抜けると体が下の階へ落ちる: 床の板の上に立たせた 2 人の足元の留めを切ると（板が支えを離れる）、床の高さに立っていた体が下の階まで落ち、
    /// 板のあった所の面は無くなる（体を支えるのは足の下の当たりの箱だけで、場合分けは無い）。
    /// </summary>
    [TestMethod]
    public void BodiesFall_WhenTheFloorTileUnderThemLetsGo()
    {
        var venue = VenueCatalog.Get("demolition");
        var tiles = venue.Walls!.Where(w => w.Name.StartsWith("floor", StringComparison.Ordinal)).ToArray();
        var standOn = tiles.First(t => t.Name == "floor-x0-z1"); // x 4.5、z −0.55 の板（1 m × 1.1 m）
        var corners = new BoxingCorners("bout", s => new StationaryControl(BotCatalog.Create("swarmer", s)), s => new StationaryControl(BotCatalog.Create("champion", s)), VoxelGloves: true)
            with { Venue = venue with { Swings = [], Starts = [[standOn.Center[0] - 0.2f, 0f, standOn.Center[2]], [standOn.Center[0] + 0.2f, 0f, standOn.Center[2]]] } };
        using var game = new BoxingGame(seed: 1, corners: corners);
        for (var i = 0; i < (int)(1.5f / Dt); i++)
        {
            game.Step(default, Dt);
        }

        var surface = game.Ring.SurfaceCenter;
        Assert.IsGreaterThan(-0.5f, game.Player.ChestPosition.Y - surface.Y, "板の上に立っている");
        Assert.IsGreaterThan(-0.5f, game.Terrain.Below(TileCenter(standOn) + surface, 0.25f).Y - surface.Y, "板の面がある");

        var index = venue.Walls!.ToList().IndexOf(standOn);
        game.World.RemoveConstraint(game.WallWelds[index]);
        for (var i = 0; i < (int)(2f / Dt); i++)
        {
            game.Step(default, Dt);
        }

        Assert.IsLessThan(-1.5f, game.Player.ChestPosition.Y - surface.Y, "足元の板が離れると体は下の階へ落ちる");
        Assert.IsLessThan(-1f, game.Terrain.Below(TileCenter(standOn) + surface, 0.25f).Y - surface.Y, "板のあった所の面は無くなり、下の階の床が読める");
    }

    /// <summary>解体現場の試合: 壁・鉄球ごと、記録 → 再生で全チェックサムがビット単位で一致する（クレーンの運転は決まった式、§1.6）。</summary>
    [TestMethod]
    public void DemolitionMatch_Replays()
    {
        var venue = VenueCatalog.Get("demolition");
        using var game = new BoxingGame(corners: BotCatalog.Corners("champion") with { RedBotStyle = BotCatalog.Swarmer, Venue = venue });
        Assert.HasCount(venue.Walls!.Count, game.Walls);
        using var stream = new MemoryStream();
        using (var recorder = new ReplayRecorder(stream, game, "test"))
        {
            for (var i = 0; i < ReplayRecorder.ChecksumInterval * 4; i++)
            {
                recorder.Step(game, default, 1f / 60f);
            }
        }

        var data = ReplayFile.Read(new MemoryStream(stream.ToArray()));
        Assert.AreEqual(venue, data.Header.Corners.Venue);
        var result = ReplayPlayer.Verify(data);
        Assert.IsTrue(result.Reproduced, $"first divergence: {result.FirstDivergence}");
        Assert.IsGreaterThan(2, result.ChecksumsMatched);
    }
}

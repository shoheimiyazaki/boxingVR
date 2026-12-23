using System.Numerics;
using Aigis.Foundation.Voxels;
using Aigis.Physics.Voxels;
using MiniRing.Venues;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>
/// 静止した物を眠らせる（<c>BoxingGame.SettleThings</c>、体の版 161）: 眠っても、支えを失えば落ち、当てられれば動く。
/// 眠らせない設定（<see cref="BoxingGame.RestingThingsSleep"/>）と同じビルドの中で比べる。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class SleepingPropTests
{
    private const float Dt = 1f / 240f;
    private const float SettleSeconds = 3f;

    [TestMethod]
    public void ThingsOnATable_FallAsleepAndStayWhereTheyWere()
    {
        using var game = TableWith(sleep: true, out _, out var plate, out var cup);
        Run(game, SettleSeconds);
        Assert.AreEqual(3, game.SleepingThings, "机・皿・コップは静止して眠る");
        var (plateAt, cupAt) = (At(game, plate), At(game, cup));
        Run(game, 3f);
        Assert.AreEqual(3, game.SleepingThings, "何も起きなければ眠ったまま");
        Assert.AreEqual(plateAt, At(game, plate));
        Assert.AreEqual(cupAt, At(game, cup));
    }

    /// <summary>支えの連なり（机 → 皿・コップ）: 机が横へ飛べば、載っていた物は眠らせない場合と同じ頃に落ちる。</summary>
    [TestMethod]
    public void WhenTheTableIsKnockedAway_SleepingThingsFallAsTheyWouldAwake()
    {
        float FallTime(bool sleep)
        {
            using var game = TableWith(sleep, out var table, out var plate, out _);
            Run(game, SettleSeconds);
            var height = At(game, plate).Y;
            game.World.SetLinearVelocity(table.Body.BodyId, new Vector3(0f, 0f, 8f));
            return TimeUntil(game, 2f, () => At(game, plate).Y < height - 0.3f);
        }

        var (asleep, awake) = (FallTime(true), FallTime(false));
        Assert.IsLessThan(1f, awake, "眠らせない皿は落ちる（場面の確かめ）");
        Assert.AreEqual(awake, asleep, 0.1f, "眠っていた皿も同じ頃に落ちる（宙に残らない）");
    }

    /// <summary>支えの形が変わる: 皿の下の天板が砕けて無くなれば、眠っていた皿は起きて、その穴へ落ちるか、残った縁に載り直す（元の姿勢のまま宙に残らない）。</summary>
    [TestMethod]
    public void WhenTheTableTopIsBrokenUnderIt_ASleepingThingWakes()
    {
        using var game = TableWith(sleep: true, out var table, out var plate, out _);
        Run(game, SettleSeconds);
        Assert.IsFalse(game.World.GetState(plate.Body.BodyId).Awake, "皿は眠っている（場面の確かめ）");
        var shape = table.Body.Grid.GeometryVersion;
        table.Body.Impact(At(game, plate), -Vector3.UnitY, 5000f, 0f, () => 0f, new List<VoxelChip>());
        Assert.AreNotEqual(shape, table.Body.Grid.GeometryVersion, "天板が砕けた（場面の確かめ）");
        Run(game, 4 * Dt);
        Assert.IsTrue(game.World.GetState(plate.Body.BodyId).Awake, "支えの形が変われば起きる");
    }

    /// <summary>自分の形だけが変わる: 押さずに削られても（熱の刃が焼く）、載っていた面が無くなったかもしれないので起きる。</summary>
    [TestMethod]
    public void WhenItsOwnCellsAreRemovedWithoutAPush_ASleepingThingWakes()
    {
        using var game = TableWith(sleep: true, out _, out var plate, out _);
        Run(game, SettleSeconds);
        Assert.IsFalse(game.World.GetState(plate.Body.BodyId).Awake, "皿は眠っている（場面の確かめ）");
        var grid = plate.Body.Grid;
        var cell = Enumerable.Range(0, grid.CellCount).First(i => grid.MaterialAt(i) != 0);
        Assert.IsTrue(grid.Break(cell, new List<RemovedVoxel>()), "1 セルを取り除いた（場面の確かめ）");
        Run(game, 4 * Dt);
        Assert.IsTrue(game.World.GetState(plate.Body.BodyId).Awake, "自分の形が変われば起きる");
    }

    /// <summary>眠っている物も、投げた物が当たれば動く（眠らせない設定でも動くことを、同じ場面で確かめる）。</summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void AThrownThing_MovesASleepingOne(bool sleep)
    {
        using var game = TableWith(sleep, out _, out var plate, out var cup);
        Run(game, SettleSeconds);
        var before = At(game, cup);
        var pipe = game.AddWeapon(WeaponKind.IronPipe, before + new Vector3(-0.8f, 0.02f, 0f), Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2f));
        game.World.SetLinearVelocity(pipe.Body.BodyId, new Vector3(8f, 0f, 0f));
        Run(game, 0.3f);
        Assert.IsGreaterThan(0.05f, Vector3.Distance(before, At(game, cup)), "投げた鉄パイプが当たったコップは動く");
    }

    private static BoxingGame TableWith(bool sleep, out Weapon table, out Weapon plate, out Weapon cup)
    {
        var restaurant = VenueCatalog.Get("restaurant");
        var venue = restaurant with
        {
            Pieces = [.. restaurant.Pieces.Where(p => !p.Name.StartsWith("booth", StringComparison.Ordinal))], // 備え付けの客席は、この机を置く所にある
            Props = [new VenueProp("table", [0f, 0.38f, 2.6f]), new VenueProp("plate", [-0.18f, 0.762f, 2.6f]), new VenueProp("cup", [0.2f, 0.8f, 2.6f])],
            Crowd = [],
            Starts = [[-4f, 0f, -1f], [-2f, 0f, -1f]],
        };
        var corners = new BoxingCorners("bout", s => new StationaryControl(Bots.BotCatalog.Create("swarmer", s)), s => new StationaryControl(Bots.BotCatalog.Create("champion", s)), VoxelGloves: true)
            with { Venue = venue };
        var game = new BoxingGame(seed: 1, corners: corners) { RestingThingsSleep = sleep };
        table = game.Weapons.First(w => w.Kind == WeaponKind.Table);
        plate = game.Weapons.First(w => w.Kind == WeaponKind.Plate);
        cup = game.Weapons.First(w => w.Kind == WeaponKind.Cup);
        return game;
    }

    private static Vector3 At(BoxingGame game, Weapon weapon) => game.World.GetState(weapon.Body.BodyId).Position;

    private static void Run(BoxingGame game, float seconds)
    {
        for (var i = 0; i < (int)MathF.Round(seconds / Dt); i++)
        {
            game.Step(default, Dt);
        }
    }

    private static float TimeUntil(BoxingGame game, float limit, Func<bool> done)
    {
        for (var i = 1; i <= (int)MathF.Round(limit / Dt); i++)
        {
            game.Step(default, Dt);
            if (done())
            {
                return i * Dt;
            }
        }

        return float.PositiveInfinity;
    }
}

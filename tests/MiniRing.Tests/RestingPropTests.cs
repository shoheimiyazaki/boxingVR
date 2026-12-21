using System.Numerics;
using MiniRing.Venues;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>
/// 床・机に載った物が止まる（2026-12-19、ユーザーの報告「床にある物理オブジェクトが浮いてくるくる回る。折れた剣とかレストランの皿など」）。
/// 物どうしはボクセルの接触だけで支え合う。重なりを押し離すとき、傾いた物を平行に持ち上げると、沈んだ端の深さの分だけ重心が上がり、
/// 毎歩 m g h のエネルギーが入って揺れが育った。押し離しを、当たった点を動かす移動と回転（質量と慣性の割合）に分けて直した（<c>VoxelContact.MoveApart</c>）。摩擦が無く机の上を歩いたのは、関節でつながっていない物どうしに摩擦を入れて止めた。
/// エネルギーの保存（置いた物は勝手に揺れを育てない）で確かめ、測った値の写しは持たない。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class RestingPropTests
{
    private const float Dt = 1f / 240f;

    /// <summary>
    /// 机に立てて置いたコップ: 10 秒置いても机の上を滑っていかない。ボクセルの体どうしの接触には摩擦が無く、押す力の揺らぎで毎秒数 mm ずつ歩いて
    /// 20〜40 秒で机から落ちていた。摩擦（2 つの体の面の材質の低い方 × 押す力まで）を入れて止めた（<c>VoxelContact.FrictionImpulse</c>）。
    /// </summary>
    [TestMethod]
    public void CupStandingOnATable_DoesNotCreepAcrossIt()
    {
        using var game = GameWith(new VenueProp("cup", [0.05f, 0.8f, 2.62f]));
        var cup = game.Weapons.First(w => w.Kind == WeaponKind.Cup);
        var start = Vector3.Zero;
        var farthest = 0f;
        for (var i = 0; i < (int)(10f / Dt); i++)
        {
            game.Step(default, Dt);
            var at = game.World.GetState(cup.Body.BodyId).Position;
            if (i == (int)(0.5f / Dt))
            {
                start = at;
            }
            else if (i > (int)(0.5f / Dt))
            {
                farthest = MathF.Max(farthest, new Vector2(at.X - start.X, at.Z - start.Z).Length());
            }
        }

        Assert.IsLessThan(0.01f, farthest, "置いたコップは机の上を 1 cm も滑らない");
    }

    /// <summary>
    /// 机に横倒しで置いたコップ（転がれる向きの円柱）: 4 秒置いても、傾きと回りは育たない（直す前は 0.3 秒で回りが 0.01 → 7 rad/s に育ち、端が浮いた）。
    /// </summary>
    [TestMethod]
    public void CupLyingOnATable_SettlesInsteadOfRockingHigher()
    {
        using var game = GameWith(new VenueProp("cup", [0.05f, 0.8f, 2.62f], 0f, 90f));
        var cup = game.Weapons.First(w => w.Kind == WeaponKind.Cup);
        var surface = game.Ring.SurfaceCenter.Y;
        var settledY = float.NaN;
        var worstTilt = 0f;
        var worstSpin = 0f;
        var highest = float.MinValue;
        for (var i = 0; i < (int)(4f / Dt); i++)
        {
            game.Step(default, Dt);
            var state = game.World.GetState(cup.Body.BodyId);
            if (i == (int)(0.5f / Dt))
            {
                settledY = state.Position.Y;
            }

            if (i > (int)(0.5f / Dt))
            {
                worstTilt = MathF.Max(worstTilt, MathF.Abs(Vector3.Transform(Vector3.UnitY, state.Orientation).Y));
                worstSpin = MathF.Max(worstSpin, state.AngularVelocity.Length());
                highest = MathF.Max(highest, state.Position.Y);
            }
        }

        Assert.IsGreaterThan(surface + 0.6f, settledY, "コップは机の上に載っている");
        Assert.IsLessThan(0.05f, worstTilt, "横倒しのコップの軸は水平のまま（端が持ち上がって揺れが育たない）");
        Assert.IsLessThan(3f, worstSpin, "置いたコップは回り出さない");
        Assert.IsLessThan(0.003f, highest - settledY, "押し離しでコップが浮き上がらない（重心は落ち着いた高さから 3 mm 以内）");
    }

    /// <summary>レストランの机 1 つと、その上の物 1 つ（客も店員もいない。2 人は離れた所で動かずに立つ）。</summary>
    private static BoxingGame GameWith(VenueProp onTable)
    {
        var venue = VenueCatalog.Get("restaurant") with
        {
            Props = [new VenueProp("table", [0f, 0.38f, 2.6f]), onTable],
            Crowd = [],
            Starts = [[-4f, 0f, -1f], [-2f, 0f, -1f]],
        };
        var corners = new BoxingCorners("bout", s => new StationaryControl(Bots.BotCatalog.Create("swarmer", s)), s => new StationaryControl(Bots.BotCatalog.Create("champion", s)), VoxelGloves: true)
            with { Venue = venue };
        return new BoxingGame(seed: 1, corners: corners);
    }
}

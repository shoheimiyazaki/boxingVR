using System.Numerics;
using MiniRing.Arena;
using MiniRing.Bots;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>棍棒の振り（<see cref="WeaponSwing"/>）と、それで戦うボット（<see cref="ClubBot"/>）。</summary>
[TestClass]
[TestCategory("slow")]
public sealed class ClubSwingTests
{
    [TestMethod]
    public void TheAngles_PointTheClub_ForwardLeftAndUp()
    {
        static Vector3 Axis(float az, float el) => Vector3.Transform(Vector3.UnitX, WeaponSwing.Orientation(az, el));
        Assert.AreEqual(1f, Vector3.Dot(Axis(0f, 0f), Vector3.UnitZ), 1e-4f, "0/0 is straight ahead (+Z)");
        Assert.AreEqual(1f, Vector3.Dot(Axis(MathF.PI / 2f, 0f), Vector3.UnitX), 1e-4f, "positive azimuth turns to the left (+X)");
        Assert.AreEqual(1f, Vector3.Dot(Axis(0f, MathF.PI / 2f), Vector3.UnitY), 1e-4f, "positive elevation points up");
    }

    [TestMethod]
    public void ASwing_GoesFromGuard_ToTheWindup_ToTheStrike_AndBack()
    {
        var swing = WeaponSwing.Default(SwingFamily.Chop) with { WristDelay = 0.5f, Twist = 0.3f, Step = 0.5f };
        const float reach = 1f;
        Assert.AreEqual(WeaponSwing.GuardCommand(reach).TargetLocal, swing.At(0f, reach).Hand.TargetLocal);
        Assert.AreEqual(swing.WindupFist, swing.At(swing.StrikeStart, reach).Hand.TargetLocal);
        Assert.AreEqual(swing.StrikeFist.Z, swing.At(swing.StrikeEnd - 1e-4f, reach).Hand.TargetLocal.Z, 0.01f);
        Assert.AreEqual(WeaponSwing.GuardCommand(reach).TargetLocal, swing.At(swing.Duration, reach).Hand.TargetLocal);

        // 手首のタメ: 打ちの前半は棍棒の向きを振りかぶりのまま残す。
        var held = swing.At(swing.StrikeStart + (0.4f * swing.StrikeTime), reach).Hand.Orientation!.Value;
        var windup = WeaponSwing.Orientation(swing.WindupAzimuth, swing.WindupElevation);
        Assert.IsGreaterThan(0.999f, MathF.Abs(Quaternion.Dot(held, windup)));

        var during = swing.At(swing.StrikeStart + (0.5f * swing.StrikeTime), reach);
        Assert.AreEqual(0.3f, during.Twist);
        Assert.AreEqual(0.5f, during.Step);
    }

    /// <summary>
    /// 棍棒が相手を壊すのは、材質どうしの接触が壊した分だけ（体の版 173。前は、接触とは別に打撃のエネルギーで掘る近道があり、木が真剣より体を壊していた）:
    /// 1 振りで相手の体から減ったセルは、接触が削った・潰したセルと、それで体から離れたセルに限る。当たりの数えたセルも、接触が削った数を超えない。
    /// </summary>
    [TestMethod]
    public void AClubBlow_BreaksTheBody_OnlyWhereTheContactBreaksIt()
    {
        var (before, after, byContact, counted) = (0, 0, 0, 0);
        var r = SwingTest.Run(WeaponSwing.Default(SwingFamily.Chop), 0.9577f, (game, _, _) =>
        {
            game.Player.Stamina = 1f;
            game.Cpu.Stamina = 1f;
            var body = game.Cpu.Voxels!; // 部位・外の層（顔）・落ちた破片のすべて
            var parts = body.Layers.Concat(body.Fragments).ToDictionary(p => p.Body);
            after = parts.Keys.Sum(b => b.Grid.FilledCount);
            before = Math.Max(before, after);
            foreach (var cut in game.RecentCuts)
            {
                foreach (var side in new[] { cut.A, cut.B }.Where(parts.ContainsKey))
                {
                    byContact += (side == cut.A ? cut.RemovedA : cut.RemovedB).Count + cut.CrushedFor(side).Count;
                }
            }

            counted += game.WeaponHits.Where(h => h.Victim == game.Cpu).Sum(h => h.Cells);
        }, gloves: false);
        Console.WriteLine($"lost {before - after}, by the contact {byContact}, came off with them {before - after - byContact}, counted {counted}");
        Assert.IsTrue(r.Landed);
        Assert.IsGreaterThan(0, byContact, "a hard club still crushes the flesh it strikes");
        Assert.IsLessThanOrEqualTo(byContact, counted, "the blow counts no cells the contact did not remove");
        Assert.IsLessThanOrEqualTo(byContact, before - after, "the body loses nothing the contact did not break");
    }

    /// <summary>
    /// 同じ部位を同じ速さで打てば、材質と形の順に壊れる: 鋼の刃は、木の刀・こん棒より多くの体を削る（種類の分岐でなく接触の式から出る。
    /// 持ち手のいない計測台なので、試合の側の近道は上のテストが見る）。
    /// </summary>
    [TestMethod]
    [DataRow("UpperArm")]
    [DataRow("Thigh")]
    [DataRow("Crown")]
    public void AtTheSameSpeed_SteelEdgesRemoveMoreOfTheBody_ThanWood(string part)
    {
        var target = Enum.Parse<BladeCutLab.Target>(part);
        int Removed(WeaponKind kind)
        {
            var row = BladeCutLab.Run(new BladeCutLab.Case(kind, target, 12f, Drive: 50f, Behind: 0.1f));
            Assert.IsTrue(row.Touched, $"{kind} touches the {target}");
            return row.Skin + row.Muscle + row.Bone + row.Organ;
        }

        var steel = Removed(WeaponKind.Katana);
        foreach (var wood in new[] { WeaponKind.WoodenClub, BladeCutLab.ParseBlade("catalog:bokken") })
        {
            Assert.IsGreaterThan(Removed(wood), steel, $"{target}: the katana against {wood}");
        }
    }

    [TestMethod]
    public void TheBatStance_PutsBothHandsOnTheClub_AboveTheRightShoulder()
    {
        var bat = WeaponSwing.Default(SwingFamily.Bat);
        Assert.IsTrue(bat.TwoHanded);
        Assert.IsFalse(WeaponSwing.Default(SwingFamily.Side).TwoHanded);
        Assert.AreEqual(WeaponSwing.BatGuard.Fist, bat.At(0f, 1f).Hand.TargetLocal);
        // 振り抜いた所（左前）から構え（右肩の後ろ）へは、体の前を通って棍棒を立てながら戻る。
        var back = bat.At(bat.StrikeEnd + (0.5f * bat.RecoverTime), 1f).Hand.Orientation!.Value;
        var axis = Vector3.Transform(Vector3.UnitX, back);
        Assert.IsGreaterThan(0f, axis.Y, "the club comes back up, not around the back");
    }

    [TestMethod]
    public void TheClubBot_ClosesIn_AndLandsBlows()
    {
        using var game = new BoxingGame(seed: 3, corners: new BoxingCorners("stand", _ => new StandGuard(), s => ClubBot.Basic(s), PlayerWeapon: WeaponKind.WoodenClub));
        var blows = 0;
        for (var f = 0; f < 806; f++)
        {
            game.Step(default, 1f / 60f);
            blows += game.WeaponHits.Count(h => h.Attacker == game.Player);
        }

        Assert.IsTrue(game.Player.Wields(BoxingGame.WeaponHand));
        Assert.IsGreaterThan(0, blows, "the club lands on the opponent");
        Assert.AreEqual(0, game.RecentHits.Count(h => h.Attacker == game.Player && h.Hand == BoxingGame.WeaponHand), "the club hand does not count as a punch");
    }

    [TestMethod]
    [DataRow(2)]
    [DataRow(4)]
    public void TheClub_StillLandsOnTheOpponent_WhenWeaponContactIsCheckedEveryNSteps(int every)
    {
        // 武器の当たりを N 歩に 1 度にしても（区間の始めの姿勢から今の姿勢まで続けて掃くので）、縦振りの棍棒は相手の体に当たる（素通りしない）。
        // 当たりの時刻は、毎歩のときの当たり以降で、1 フレーム（60 Hz。物理の歩 4 つ）以内の遅れ。2 回回して同じ結果（決定的）。
        // 「以降」は、最初の打撃までは道筋が同じという前提（この場面では棍棒の前に当たる物が無い。場面を変えて前の当たりの時刻がずれるなら、この下限は緩める）。
        static (float FirstHit, SwingResult Result) Run(int contactEvery)
        {
            var previous = BoxingGame.DefaultWeaponContactEvery;
            BoxingGame.DefaultWeaponContactEvery = contactEvery;
            try
            {
                var first = float.MaxValue;
                var result = SwingTest.Run(WeaponSwing.Default(SwingFamily.Chop), 0.9577f, (game, t, _) =>
                {
                    if (first == float.MaxValue && game.WeaponHits.Any(h => h.Attacker == game.Player))
                    {
                        first = t;
                    }

                    game.Player.Stamina = 1f;
                    game.Cpu.Stamina = 1f;
                }, gloves: false);
                return (first, result);
            }
            finally
            {
                BoxingGame.DefaultWeaponContactEvery = previous;
            }
        }

        var every1 = Run(1);
        Assert.IsTrue(every1.Result.Landed, "every step: the club lands (the existing scenario)");
        var everyN = Run(every);
        Assert.IsTrue(everyN.Result.Landed, $"every {every} steps: the club still lands");
        Assert.IsGreaterThanOrEqualTo(every1.FirstHit - 1e-4f, everyN.FirstHit, "the hit never comes before the every-step hit (the paths are the same until the first hit)");
        Assert.IsLessThanOrEqualTo(every1.FirstHit + (1f / 60f) + 1e-4f, everyN.FirstHit, "and the hit is delayed by at most one frame");
        // 2026-12-04（体の版 117、材質の摩擦）: 絶対の床（MaxCarve の 0.35 = 42 セル）は、立ち姿の数 cm の違いで 2 歩ごと 43・4 歩ごと 39 になって割れた（毎歩 53）。
        // 防ぎたいのは「N 歩ごとにすると当たりが素通りに近づく」ことなので、同じ試合の毎歩の値との比で見る（旧: 2 歩 43・4 歩 39 は毎歩の 0.74〜0.81）。
        Assert.IsGreaterThan(every1.Result.Cells * 0.6f, everyN.Result.Cells, "and it still crushes the flesh it strikes (most of what the every-step sweep does)");
        Assert.AreEqual(everyN.Result.Cells, Run(every).Result.Cells, "deterministic");
    }
}

using System.Numerics;
using MiniRing.Bots;
using MiniRing.Motion;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>
/// ラボの流れる型（<see cref="FlowForms"/>・<see cref="SwordForms.KatanaFlow"/>）: 端だけ止まるエルミート、ラボの枠から本体の体フレームへの写し方、
/// 流れる型が今の（退避した）型より握りの道のりが長いこと、物打ちの届き。金型（固定の値の写し）は持たない。
/// </summary>
[TestClass]
public sealed class FlowFormsTests
{
    private static float GripPath(SwordMotion m) => m.Frames.Zip(m.Frames.Skip(1)).Sum(p => Vector3.Distance(p.First.Right, p.Second.Right));

    [TestMethod]
    public void Hermite_StopsAtTheEnds_AndPassesTheMiddleKeysWithoutStopping()
    {
        float[] times = [0f, 1f, 2f, 3f];
        var values = times.Select(t => new[] { t * 2f }).ToArray(); // 一定の速さ 2 の 4 つの鍵
        Assert.AreEqual(0f, FlowForms.Slope(times, values, 0, 0), "最初の鍵は止まる");
        Assert.AreEqual(0f, FlowForms.Slope(times, values, 3, 0), "最後の鍵は止まる");
        Assert.AreEqual(2f, FlowForms.Slope(times, values, 1, 0), 1e-5f, "途中の鍵は前後の差で通る");
        for (var i = 0; i < times.Length; i++)
        {
            Assert.AreEqual(values[i][0], FlowForms.Sample(times, values, times[i])[0], 1e-5f, "鍵を通る");
        }

        const float h = 0.001f;
        var speedAtKey = (FlowForms.Sample(times, values, 1f + h)[0] - FlowForms.Sample(times, values, 1f - h)[0]) / (2f * h);
        Assert.AreEqual(2f, speedAtKey, 0.01f, "途中の鍵で止まらない");
        var speedAtStart = (FlowForms.Sample(times, values, h)[0] - FlowForms.Sample(times, values, 0f)[0]) / h;
        Assert.IsLessThan(0.1f, speedAtStart, "端は止まった所から出る");
        Assert.AreEqual(values[0][0], FlowForms.Sample(times, values, -1f)[0], "範囲の外は端");
        Assert.AreEqual(values[3][0], FlowForms.Sample(times, values, 9f)[0], "範囲の外は端");
    }

    [TestMethod]
    public void ToFrame_TurnsByTheHip_DividesByTheArmLength_AndMovesTheOriginToTheShoulderCentre()
    {
        float[] hand = [0f, FlowForms.LabShoulderHeight, FlowForms.BaseArmReach, 0f, 0f, 1f, 0f, -1f, 0f]; // 肩の高さ・腕の長さだけ前、刃は前、刃の向きは下
        var straight = FlowForms.ToFrame(hand, FlowForms.LabGuardLean, FlowForms.LabGuardTwist, 0f, 0f, 0f, 0.4f);
        Assert.AreEqual(1f, straight.Right.Z, 1e-4f, "腕の長さで割る: 肩から腕の長さだけ前 = 1");
        Assert.AreEqual(0f, straight.Right.Y, 1e-4f, "原点は肩の中心（質点から肩の高さ分下げる）");
        Assert.AreEqual(0f, straight.Twist, 1e-5f, "構えでねじれ 0");

        var turned = FlowForms.ToFrame(hand, FlowForms.LabGuardLean, FlowForms.LabGuardTwist, MathF.PI / 2f, 0f, 0f, 0.4f);
        Assert.AreEqual(1f, turned.Right.X, 1e-4f, "腰を左へ 90° 回すと、前の握りは左（+X）へ");
        Assert.AreEqual(0f, turned.Right.Z, 1e-4f);
        Assert.AreEqual(1f, turned.Blade.X, 1e-4f, "軸も同じ回し");
        Assert.AreEqual(MathF.PI / 2f, turned.Twist, 1e-5f, "胸の向き = 腰の回り + ねじれ − 構え");
        Assert.AreEqual(0f, Vector3.Dot(turned.Blade, turned.Edge), 1e-4f, "刃の向きは軸に垂直");
        Assert.AreEqual(0.4f, Vector3.Distance(straight.Left, straight.Right), 1e-4f, "左手は軸に沿って間隔だけ後ろ");
    }

    [TestMethod]
    public void ToFrame_LeanTiltsTheHandsDown_AndLeansTheHead()
    {
        float[] hand = [0f, FlowForms.LabShoulderHeight, 0.5f, 0f, 0f, 1f, 0f, -1f, 0f];
        var upright = FlowForms.ToFrame(hand, FlowForms.LabGuardLean, FlowForms.LabGuardTwist, 0f, 0f, 0f, 0.4f);
        var leaning = FlowForms.ToFrame(hand, FlowForms.LabGuardLean + 0.4f, FlowForms.LabGuardTwist, 0f, 0f, 0f, 0.4f);
        Assert.IsLessThan(upright.Right.Y, leaning.Right.Y, "前傾すると、胸の枠の前の握りは体フレームでは低い");
        Assert.IsGreaterThan(0f, leaning.Head.Z, "前傾は頭を前へ");
        var untilted = FlowForms.ToFrame(hand, FlowForms.LabGuardLean + 0.4f, FlowForms.LabGuardTwist, 0f, 0f, 0f, 0.4f, leanTilt: false);
        Assert.AreEqual(upright.Right.Y, untilted.Right.Y, 1e-5f, "前傾の回りを入れない近似では握りは動かない");
        var dropped = FlowForms.ToFrame(hand, FlowForms.LabGuardLean, FlowForms.LabGuardTwist, 0f, 0.1f, 0f, 0.4f);
        Assert.IsLessThan(0f, dropped.Head.Y, "沈みは頭を下へ");
    }

    [TestMethod]
    public void KatanaFlow_StartsAndEndsAtTheGuard_AndHasEveryForm()
    {
        var forms = SwordForms.KatanaFlow();
        Assert.HasCount(17, forms, "斬り 9 + つないだ 8");
        Assert.AreEqual(forms.Count, forms.Select(f => f.Name).Distinct().Count());
        Assert.IsTrue(forms.All(f => f.Name.StartsWith(SwordForms.FlowPrefix, StringComparison.Ordinal)), "今の型と名前が重ならない");
        var guard = SwordForms.KatanaFlowGuard;
        foreach (var form in forms)
        {
            Assert.AreEqual(0f, Vector3.Distance(guard.Right, form.Frames[0].Right), 1e-4f, form.Name); Assert.IsLessThan(0.1f, MathF.Abs(form.Frames[0].Velocity.Z), form.Name + ": 構えから静かに出る");
            Assert.IsLessThan(0.05f, Vector3.Distance(guard.Right, form.Frames[^1].Right), form.Name + " は構えへ戻る");
            Assert.IsTrue(form.Frames.All(f => float.IsFinite(f.Right.X + f.Right.Y + f.Right.Z + f.Blade.X + f.Edge.X + f.Twist)), form.Name);
            Assert.IsTrue(form.Frames.All(f => MathF.Abs(Vector3.Dot(f.Blade, f.Edge)) < 1e-3f && MathF.Abs(f.Blade.Length() - 1f) < 1e-3f), form.Name + ": 刃の向きは軸に垂直");
        }
    }

    [TestMethod]
    public void KatanaFlow_TheDefaultKatanaFormsAreTheFlowForms()
    {
        Assert.AreEqual(SwordForms.KatanaFlow().Count, FormSwordsman.Forms(WeaponKind.Katana).Count);
        Assert.AreEqual(SwordForms.KatanaFlowGuard, FormSwordsman.Guard(WeaponKind.Katana));
        Assert.IsTrue(FormSwordsman.LegacyKatanaForms.Any(f => f.Name == "shomen"), "退避した今までの型が残っている");
    }

    [TestMethod]
    public void FlowMen_TheGripTravelsFartherThanTheRetiredMen()
    {
        var flow = SwordForms.KatanaFlow().First(f => f.Name == "flow-men");
        var shomen = FormSwordsman.LegacyKatanaForms.First(f => f.Name == "shomen");
        Assert.IsGreaterThan(GripPath(shomen), GripPath(flow), "手を大きな弧で動かす（手首だけで振らない）");
        // 同じ時間あたりの握りの最高の速さも上
        float Peak(SwordMotion m) => m.Frames.Zip(m.Frames.Skip(1)).Max(p => Vector3.Distance(p.First.Right, p.Second.Right)) / m.FrameTime;
        Assert.IsGreaterThan(Peak(shomen), Peak(flow));
    }

    [TestMethod]
    public void BaseConstants_MatchTheStandardBody()
    {
        using var game = new BoxingGame(seed: 1);
        var p = game.Player;
        Assert.AreEqual(FlowForms.BaseArmReach, p.ArmReach, 0.002f, "腕の長さ: 基準の体が変わったら割り直す");
        Assert.AreEqual(FlowForms.TorsoPerArmReach, (p.HeadPosition.Y - p.PelvisPosition.Y) / p.ArmReach, 0.02f, "胴の長さ / 腕の長さ（前傾 → 頭のずれ）");
    }

    [TestMethod]
    [TestCategory("slow")]
    public void FlowTechniques_ReachAtLeastMinReach_AndExcludeTheShortOnes()
    {
        float arm;
        using (var game = new BoxingGame(SwordStance.Tuning, seed: 1))
        {
            arm = game.Player.ArmReach;
        }

        var techniques = FormSwordsman.Techniques(WeaponKind.Katana, arm);
        Assert.IsNotEmpty(techniques);
        Assert.IsTrue(techniques.All(t => t.Range >= FormSwordsman.MinReach), "物打ちの届きは MinReach 以上だけが技になる");
        Assert.IsTrue(techniques.Any(t => t.Name == "flow-men"));
        Assert.IsTrue(techniques.Any(t => t.Name == "flow-kesa"));
        Assert.IsTrue(techniques.Any(t => t.Name == "flow-do"));
    }

    private static int Cells(Voxels.BoxerBody body) => body.Layers.Sum(p => p.Body.Grid.FilledCount);

    /// <summary>刀どうしの短い試合 1 本: 流れる型が既定の剣士が技を出し（斬れる）、試合が止まらず進む（倒れて動かなくならない）。</summary>
    [TestMethod]
    [TestCategory("slow")]
    public void TwoKatanaFightersWithTheFlowForms_SwingAndCut_AndTheBoutKeepsGoing()
    {
        float arm;
        using (var probe = new BoxingGame(SwordStance.Tuning, seed: 1))
        {
            arm = probe.Player.ArmReach;
        }

        var red = FormSwordsman.Bot(WeaponKind.Katana, 3, arm, SwordStance.Tuning);
        var blue = FormSwordsman.Bot(WeaponKind.Katana, 4, arm, SwordStance.Tuning);
        using var game = new BoxingGame(SwordStance.Tuning, seed: 3, corners: new BoxingCorners("flow-bout", _ => red, _ => blue,
            PlayerWeapon: WeaponKind.Katana, CpuWeapon: WeaponKind.Katana, PlayerTwoHanded: true, CpuTwoHanded: true, Referee: true));
        var (redBefore, blueBefore) = (Cells(game.Player.Voxels!), Cells(game.Cpu.Voxels!));
        var moved = 0f;
        var last = game.Player.ShoulderCenter;
        for (var i = 0; i < 1800 && !game.Player.IsDead && !game.Cpu.IsDead; i++)
        {
            game.Step(default, 1f / 60f);
            if (i >= 900)
            {
                moved += Vector3.Distance(last, game.Player.ShoulderCenter);
            }

            last = game.Player.ShoulderCenter;
        }

        var lost = (redBefore - Cells(game.Player.Voxels!)) + (blueBefore - Cells(game.Cpu.Voxels!));
        Console.WriteLine($"flow bout: cells lost {lost}, red dead {game.Player.IsDead}, blue dead {game.Cpu.IsDead}, red moved in the last 15 s {moved:F2} m");
        Assert.IsGreaterThan(0, lost, "流れる型の斬りが当たって削れる");
        Assert.IsTrue(game.Player.IsDead || game.Cpu.IsDead || moved > 0.5f, "どちらも生きているなら、最後の 15 秒も動いている（倒れて止まったままではない）");
    }
}

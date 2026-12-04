using System.Numerics;
using MiniRing.Locomotion.Walker;

namespace MiniRing.Tests;

/// <summary>
/// 簡略の二足の上半身の質点（<see cref="UpperBody"/>、docs/plans/WALKING_CONTROLLER_PLAN.md §10）: 下半身は体全体の重心を制御し、上半身は頼まれたモーメントを
/// 腰の筋の強さと可動域の内で引き受けて自分の重心を骨盤の外へ動かす。どの値も同じビルドの中の比べ（腰の戦略あり / なし）か、物理の不変量で見る。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class WalkerUpperBodyTests
{
    private const float PushAt = 1.5f;

    private static bool Fell(WalkerSim sim, float standY) => sim.Frames.Any(f => f.Com.Y < 0.8f * standY || f.PelvisTilt > MathF.PI / 4f);

    /// <summary>上半身の重心の、腰の点からの骨盤のローカルでの水平のずれ [m]（骨盤ごと傾いただけでは増えない）。</summary>
    private static float UpperOffset(WalkerSim sim)
    {
        var pelvis = sim.Body.World.GetState(sim.Body.Pelvis);
        var arm = Vector3.Transform(sim.Upper.State.Arm, Quaternion.Conjugate(pelvis.Orientation));
        return new Vector2(arm.X, arm.Z).Length();
    }

    private sealed record PushRun(bool Fell, WalkState State, float MaxOffset, float MaxLean, float MaxGranted, float TorqueLimit, float LeanLimit, float MaxGrantedAtLimit, float MaxTorque);

    private static PushRun PushForward(WalkerTuning tuning, float level)
    {
        var (seconds, forward) = WalkerScenes.Push(WalkerScenes.PushDirections["forward"] * level, PushAt);
        using var sim = new WalkerSim(tuning);
        var standY = sim.Support.Report.Com.Y;
        var maxOffset = 0f;
        var maxLean = 0f;
        var maxGranted = 0f;
        var maxGrantedAtLimit = 0f;
        var maxTorque = 0f;
        var wasAtLimit = false;
        sim.Run(seconds, forward, _ =>
        {
            maxOffset = MathF.Max(maxOffset, UpperOffset(sim));
            var lean = sim.Upper.LeanTarget;
            maxLean = MathF.Max(maxLean, lean.Length());
            maxGranted = MathF.Max(maxGranted, sim.Upper.Last.Granted.Length());
            maxTorque = MathF.Max(maxTorque, sim.Upper.Last.Torque.Length());
            var atLimit = lean.Length() >= tuning.UpperMaxLean - 1e-6f; // 端に止めた目標は上限の角に浮動小数の精度で一致する（1e-4 rad 内側でも 1 歩の残りで約 10 N·m 回せる）
            if (atLimit && wasAtLimit)
            {
                // 歩の始めから端に張り付いていた目標の、さらに外へ向けて引き受けた分（骨盤のローカルへ戻して、傾きの向きに沿って測る。端へ着く歩は、そこまで
                // 実際に外へ回したので引き受けてよい）。
                var pelvis = sim.Body.World.GetState(sim.Body.Pelvis);
                var granted = Vector3.Transform(sim.Upper.Last.Granted, Quaternion.Conjugate(pelvis.Orientation));
                maxGrantedAtLimit = MathF.Max(maxGrantedAtLimit, Vector3.Dot(granted, Vector3.Normalize(lean)));
            }

            wasAtLimit = atLimit;
        });
        return new PushRun(Fell(sim, standY), sim.Controller.State, maxOffset, maxLean, maxGranted, sim.Body.UpperTorque, tuning.UpperMaxLean, maxGrantedAtLimit, maxTorque);
    }

    /// <summary>
    /// 生成の形は体全体の重心を足裏の押せる範囲の中心の真上に置く（股を足裏の中心の真上に置くと、曲げた膝・足の前の質量で重心が 2 cm 前に出て、
    /// 生成の直後の揺れで一歩が出た）。
    /// </summary>
    [TestMethod]
    public void SpawnPutsTheWholeCenterOfMassOverTheSoleCenters()
    {
        using var sim = new WalkerSim();
        var com = sim.Body.Com();
        var sole = 0.5f * (sim.Body.SoleCenter(0) + sim.Body.SoleCenter(1));
        Console.WriteLine($"重心 Z {com.Z:0.0000} m、足裏の中心 Z {sole.Z:0.0000} m");
        Assert.AreEqual(sole.Z, com.Z, 0.002f, "体全体の重心が足裏の押せる範囲の中心の真上にない");
    }

    /// <summary>
    /// 前へ 1 m/s の押しは、腰の戦略（上半身が頼まれたモーメントを引き受けて前へ振れ、床の水平の力を足の外の CMP から出す）があれば倒れずに止まり、
    /// 腰の戦略を切った同じ体は倒れるか止まれない。上半身の重心は押しの間に腰の点から水平に外へ出る（質点が骨盤の上に固まっていない）。
    /// </summary>
    [TestMethod]
    public void HipStrategyCatchesAForwardPushTheLegsAloneCannot()
    {
        var with = PushForward(new WalkerTuning(), 1f);
        var without = PushForward(new WalkerTuning { HipStrategyShare = 0f }, 1f);
        Console.WriteLine($"腰の戦略あり: 倒れた {with.Fell}、終わり {with.State}、上半身の重心の水平のずれの最大 {with.MaxOffset:0.000} m、傾きの目標の最大 {with.MaxLean:0.00} rad");
        Console.WriteLine($"腰の戦略なし: 倒れた {without.Fell}、終わり {without.State}、上半身の重心の水平のずれの最大 {without.MaxOffset:0.000} m");
        Assert.IsFalse(with.Fell, "腰の戦略があっても前へ 1 m/s の押しで倒れた");
        Assert.AreEqual(WalkState.Stopped, with.State, "腰の戦略があっても止まらない");
        Assert.IsTrue(without.Fell || without.State != WalkState.Stopped, "腰の戦略を切っても前へ 1 m/s の押しに耐えた（腰の戦略が効いていない）");
        Assert.IsTrue(with.MaxLean > 0.05f, $"腰の戦略で上半身が振れていない: 傾きの目標の最大 {with.MaxLean:0.000} rad");
        Assert.IsTrue(with.MaxOffset > 0.03f, $"上半身の重心が腰の点の外へ出ていない: {with.MaxOffset:0.000} m");
    }

    /// <summary>
    /// 上半身が引き受けるのは、腰の筋の強さ（重さを支える分の残り）と可動域の内だけ: 引き受けたモーメントと腰のトルクの見積もりは腰のトルクの上限を超えず、
    /// 傾きの目標は上限の角を超えず、端に張り付いている間はさらに外へは何も引き受けない（上半身がもう回らないのに引き受けたと返すと、下半身はその分の
    /// 床のモーメントを当てにして骨盤ごと回される）。
    /// </summary>
    [TestMethod]
    public void UpperBodyGrantsOnlyWithinLumbarStrengthAndRange()
    {
        var run = PushForward(new WalkerTuning { HipStrategyShare = 1f }, 2f);
        Console.WriteLine($"引き受けたモーメントの最大 {run.MaxGranted:0.0} N·m（上限 {run.TorqueLimit:0.0}）、傾きの目標の最大 {run.MaxLean:0.000} rad（上限 {run.LeanLimit:0.000}）、端で外へ引き受けた最大 {run.MaxGrantedAtLimit:0.000} N·m");
        Assert.IsTrue(run.MaxGranted > 0f, "強い押しで上半身が何も引き受けていない");
        Assert.IsTrue(run.MaxGranted <= run.TorqueLimit * 1.001f, "引き受けたモーメントが腰のトルクの上限を超えた");
        Assert.IsTrue(run.MaxTorque <= run.TorqueLimit * 1.001f, $"腰のトルクの見積もりが上限を超えた: {run.MaxTorque:0.0} N·m");
        Assert.IsTrue(run.MaxLean <= run.LeanLimit + 1e-4f, "傾きの目標が上限の角を超えた");
        Assert.IsTrue(run.MaxGrantedAtLimit < 1e-3f * run.TorqueLimit, $"可動域の端でさらに外へ引き受けた: {run.MaxGrantedAtLimit:0.000} N·m");
    }
}

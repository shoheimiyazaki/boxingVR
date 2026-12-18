using System.Numerics;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>
/// 血の描画の設計（描画だけ。試合に効かない）: 噴流は収縮期のピークだけ・普段は表面を伝う・床の血は途中で消えず乾いて同じ形で焼き付く・
/// 描画の設定を変えても試合の状態は同じ。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class BloodLookTests
{
    private static BleedOutlet Outlet(float pressure, float phase, float mouth = 3e-3f, float openness = 1f) =>
        new(Vector3.Zero, Vector3.UnitX, 5e-6f, pressure, true, Vector3.Zero, phase, 1.2f, null!, Vector3.Zero, mouth, openness);

    /// <summary>1 拍の 100 の位相のうち、空中へ噴く（塊が出る）位相の数。</summary>
    private static int Jets(BloodLook look, float pressure, float mouth = 3e-3f, float openness = 1f)
    {
        var rng = new BloodNoise();
        var jets = 0;
        for (var i = 0; i < 100; i++)
        {
            var streams = new BloodStreams(rng);
            var surface = streams.Emit("k", Outlet(pressure, i / 100f, mouth, openness), i / 100f, 1f / 240f, look);
            jets += streams.Count > 0 ? 1 : 0;
            Assert.IsTrue(surface >= 0f);
        }

        return jets;
    }

    [TestMethod]
    public void TheJet_DependsOnPressureMouthAndOpening()
    {
        var look = BloodLook.Default;
        var healthy = Jets(look, 1f);
        Assert.IsTrue(healthy > 50, $"血圧が保たれ、口が開いていれば、拍の大半で噴く（{healthy} / 100）");
        Assert.IsTrue(Jets(look, 0.5f) < healthy, "血を失って圧が下がれば噴流は減る");
        Assert.AreEqual(0, Jets(look, 0.15f), "低い圧では傷の周りを伝うだけ");
        Assert.AreEqual(0, Jets(look, 1f, openness: 0.05f), "出口が埋まった傷は噴かない");
        Assert.IsTrue(Jets(look, 0.5f, mouth: 6e-3f) > Jets(look, 0.5f, mouth: 1e-3f), "口が太いほど低い圧でも噴く");
    }

    [TestMethod]
    public void DramaticLook_JetsMoreThanRestrained()
    {
        Assert.IsTrue(Jets(BloodLook.Dramatic, 0.5f) > Jets(BloodLook.Default, 0.5f), "派手な設定は同じ血圧でも噴きやすい");
    }

    [TestMethod]
    public void AFasterHeart_FlattensThePulse()
    {
        var look = BloodLook.Default;
        Assert.IsTrue(look.PulseRetention(3f) < look.PulseRetention(1f), "心拍が速いほど波は均される");
        Assert.IsTrue(look.PulseRetention(0f) > 0.99f, "止まった心拍には均す相手がない");
    }

    [TestMethod]
    public void TheSurfaceShareIsTheRestOfTheFlow_NothingIsLost()
    {
        // 出た血は、空中の塊と体表の血に分かれるだけ（描画の設定で総量は変わらない）。
        var streams = new BloodStreams(new BloodNoise());
        var flow = 5e-6f * (1f / 240f);
        var surface = streams.Emit("k", Outlet(0.3f, 0.7f), 0.7f, 1f / 240f, BloodLook.Default);
        Assert.IsTrue(surface > 0f && surface <= flow * 3f, "低い圧・拍の谷では、ほぼ全部が表面を伝う");
    }

    [TestMethod]
    public void ALandedDrop_StaysAsAWetMarkInsteadOfVanishing()
    {
        var pools = new BloodPools();
        pools.Add(new Vector2(1f, 1f), 3e-7f, 0f, new Vector2(6f, 0f), 1.5f);
        var stamps = new List<BloodPools.Stamp>();
        pools.Step(0.1f, 0.1f, BloodLook.Default, stamps);
        Assert.AreEqual(1, pools.Drawn, "1 滴でも濡れた跡として描く");
        var look = BloodLook.Default with { DryingSeconds = 10f };
        pools.Step(BloodPools.DryDelay + 11f, 1f, look, stamps);
        Assert.AreEqual(0, pools.Drawn, "乾いたら円盤を消す");
        Assert.IsTrue(stamps.Count > 0, "同時に同じ形を布へ焼き付ける");
        Assert.IsTrue(stamps.Any(s => s.From != s.To), "横へ速く着いた滴は進む向きに細長い");
    }

    [TestMethod]
    public void TinyDrops_JoinANearbyPool_AndStillLeaveAMarkWhenAlone()
    {
        var pools = new BloodPools();
        pools.Add(new Vector2(1f, 1f), 4e-8f, 0f, Vector2.Zero, 3f);
        Assert.AreEqual(1, pools.Drawn, "単独の滴も消えずに小さな跡になる（空中の血と床の血が対応する）");
        for (var i = 0; i < 6; i++)
        {
            pools.Add(new Vector2(1f + (0.01f * i), 1f), 4e-8f, i * 0.2f, Vector2.Zero, 3f);
        }

        Assert.AreEqual(1, pools.Drawn, "同じ所へ落ち続ければ、1 つの血だまり（帯）にまとまる");
    }

    [TestMethod]
    public void TheLook_DoesNotChangeTheBout()
    {
        using var restrained = WeaponDrills.StillMatch();
        using var dramatic = WeaponDrills.StillMatch();
        dramatic.Spill.Look = BloodLook.Dramatic;
        BleedWound.CutArtery(restrained.Cpu, restrained.Cpu.Parts.LeftUpperArm, 1f);
        BleedWound.CutArtery(dramatic.Cpu, dramatic.Cpu.Parts.LeftUpperArm, 1f);
        for (var t = 0f; t < 4f; t += 1f / 60f)
        {
            restrained.Step(default, 1f / 60f);
            dramatic.Step(default, 1f / 60f);
        }

        Assert.AreEqual(restrained.StateChecksum(), dramatic.StateChecksum(), "描画の設定は残りの血・出血ダメージを変えない");
        Assert.AreEqual(restrained.Cpu.BloodLoss, dramatic.Cpu.BloodLoss);
    }
}

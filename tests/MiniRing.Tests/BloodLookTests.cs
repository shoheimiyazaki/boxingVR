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

    /// <summary>縮まない口（頸動脈）は噴く力が落ちずに噴き続け、縮む口（手足）は同じ太さ・同じ圧でも数秒で流れと滴りになる。</summary>
    [TestMethod]
    public void AMouthThatStaysOpen_KeepsJetting_WhileAShrinkingOneTurnsToADrip()
    {
        (float Early, float Late) Airborne(float release)
        {
            var streams = new BloodStreams(new BloodNoise());
            const float h = 1f / 240f;
            var early = 0f;
            var late = 0f;
            var flow = 0f;
            for (var i = 0; i < 240 * 8; i++)
            {
                var phase = i * h * 1.2f;
                var before = streams.AirborneVolume();
                streams.Emit("k", Outlet(1f, phase) with { Release = release }, phase, h, BloodLook.Default);
                var added = streams.AirborneVolume() - before;
                early += i < 240 ? added : 0f;
                late += i >= 240 * 7 ? added : 0f;
                streams.Step(h, -50f, [], null, BloodLook.Default);
                flow += 5e-6f * h;
            }

            return (early / (flow / 8f), late / (flow / 8f));
        }

        var neck = Airborne(2.5f);
        var limb = Airborne(1f);
        Assert.IsTrue(neck.Late > 0.8f, $"縮まない口は 7 秒後も大半が空中へ噴く（{neck.Late:P0}）");
        Assert.IsTrue(limb.Early > 0.5f && limb.Late < 0.3f, $"縮む口は初めだけ噴く（{limb.Early:P0} → {limb.Late:P0}）");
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
    public void AJet_BreaksIntoFewBigBlobs_NotAFineSpray_AndKeepsItsVolume()
    {
        // 粘い（見かけの粘度が大きい）筋は、塊ごとに切れて少数の滴になる。細かい粒にばらけず、体積は保たれる。
        var look = BloodLook.Default with { JetFadeFloor = 1f };
        var streams = new BloodStreams(new BloodNoise());
        var landed = new List<BloodStreams.Parcel>();
        const float h = 1f / 240f;
        var emitted = 0f;
        var parcels = 0;
        for (var i = 0; i < 240; i++)
        {
            var before = streams.Count;
            var volumeBefore = streams.AirborneVolume();
            streams.Emit("k", Outlet(1f, i / 240f * 1.2f), i / 240f * 1.2f, h, look);
            emitted += streams.AirborneVolume() - volumeBefore; // 空中へ出た分（残りは体表を伝う）
            parcels += streams.Count - before;
            streams.Step(h, -50f, landed, null, look);
        }

        for (var i = 0; i < 480; i++)
        {
            streams.Step(h, -50f, landed, null, look); // 出血が止まった後、残りの区間も塊になる
        }

        Assert.IsTrue(parcels > 80, $"筋は細かい塊の列として出る（{parcels}）");
        Assert.IsTrue(streams.Count > 0 && streams.Count < parcels / 3, $"切れた筋は少数の塊になる（出た {parcels} → 空中 {streams.Count}）");
        Assert.AreEqual(emitted, streams.AirborneVolume(), emitted * 0.02f, "ひもが塊になっても体積は保たれる");
    }

    [TestMethod]
    public void TheFilm_TakeMovesBloodOffTheFloor_AndTheTotalIsKept()
    {
        var film = new BloodFilm(256);
        film.Place(new Vector2(0f, 0f), 2f);
        film.Deposit(Vector2.Zero, 2e-6f, 0f, Vector2.Zero, 2f, BloodLook.Default);
        var before = film.Volume();
        var taken = film.Take(Vector2.Zero, 0.05f, 0.5f, 0f);
        Assert.IsTrue(taken > 0f, "足の下の血を取れる");
        Assert.AreEqual(before, film.Volume() + taken, before * 0.001f, "取った分だけ床から減る（消えない）");
        film.Deposit(new Vector2(0.3f, 0f), taken, 0f, new Vector2(0.1f, 0f), 2f, BloodLook.Default);
        Assert.AreEqual(before, film.Volume(), before * 0.001f, "運んで塗れば元の総量に戻る");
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

    /// <summary>
    /// 体から滴る血の 1 滴は、ぶら下がる接触の面が広いほど大きい（タテの法則 V ∝ r）。セル 1 つ分の接触（14 mm）の滴は傷の口（3 mm）の滴より大きく、
    /// 描く下限（MinDropVolume）以上になる。細かい点の霧にならず、同じ量の血が少ない数の滴になる。
    /// </summary>
    [TestMethod]
    public void DripGrowsWithContactAndStaysAboveMinimumDrawnDrop()
    {
        var cell = new FighterTuning().VoxelSize;
        var wide = BloodFluid.DripVolumeAt(cell);
        Assert.IsTrue(wide > 2f * BloodFluid.DripVolume, "セルの面で支えた滴は傷の口の滴より十分大きい");
        Assert.AreEqual(2f, BloodFluid.DripVolumeAt(2f * cell) / wide, 1e-4f, "滴の体積は接触の半径に比例する");
        Assert.IsTrue(wide >= BloodLook.Default.MinDropVolume, "体の滴は描く下限より小さくならない");
    }
}

using MiniRing.Materials;
using MiniRing.Training;
using MiniRing.Voxels;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>
/// 試し斬りの的（竹、docs/TAMESHIGIRI.md）: 竹の材料が実物の範囲と異方性を持つこと、台に立てた竹が 1 つの塊であること、
/// 刃の速さ・刃の向きで斬れる / 斬れないが連続に分かれること（同じビルドの中の比較）、同じ入力で同じ結果になること。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class TameshigiriTests
{
    private const float Dt = 1f / 240f;

    [TestMethod]
    public void Bamboo_IsWithinTheRealRange_AndStrongerAlongTheFibreThanAcrossIt()
    {
        var human = MaterialTable.HumanBamboo;
        Assert.IsGreaterThanOrEqualTo(600f, human.Density);
        Assert.IsLessThanOrEqualTo(800f, human.Density); // 孟宗竹の気乾の密度
        Assert.IsGreaterThanOrEqualTo(10e9f, human.Stiffness!.Value);
        Assert.IsLessThanOrEqualTo(20e9f, human.Stiffness!.Value);
        Assert.IsGreaterThanOrEqualTo(80e6f, human.Tensile!.Value); // 曲げ強さ（繊維の向き）
        Assert.IsLessThanOrEqualTo(150e6f, human.Tensile!.Value);

        // 異方性: 繊維に直角の強さ（接触が使う Strength）は繊維の向きの強さ（Tensile）の 1/10 以下。
        Assert.IsLessThanOrEqualTo(human.Tensile!.Value / 10f, human.Strength);

        // 試合の値も同じ比（相似の倍率は全材料に同じ）。竹は樫より繊維の向きに強く、肉より直角にも硬い。
        // （樫の引張だけは武器の折れのために人の値のまま（MaterialVersion 6）なので、樫は人の値の同じ倍率の側で比べる）
        Assert.IsGreaterThan(MaterialTable.HumanWood.Tensile!.Value, human.Tensile!.Value);
        Assert.AreEqual(human.Tensile!.Value * MaterialTable.StressSimilitude, MaterialTable.Bamboo.Tensile!.Value, 1e-3f * human.Tensile!.Value);
        Assert.IsGreaterThan(MaterialTable.Muscle.Strength, MaterialTable.Bamboo.Strength);
        Assert.IsLessThan(MaterialTable.Iron.Strength, MaterialTable.Bamboo.Strength);
        Assert.AreEqual(human.Tensile!.Value / human.Strength, MaterialTable.Bamboo.Tensile!.Value / MaterialTable.Bamboo.Strength, 1e-3f);
    }

    [TestMethod]
    public void Stalk_IsOneConnectedPiece_OfBambooOnAWoodenStand()
    {
        var grid = BambooRow.BambooGrid(TameshigiriSpec.Standard);
        Assert.AreEqual(1, grid.ConnectedComponents().Count, "台と竹（節の隔壁も）は 1 つの塊");
        Assert.IsGreaterThan(0, grid.Remaining(BoxerAnatomy.Bamboo));
        Assert.IsGreaterThan(grid.Remaining(BoxerAnatomy.Bamboo), grid.Remaining(BoxerAnatomy.Wood), "台は竹より重い（切り落とされても台が元の剛体に残る）");
        var mass = Weapon.MassOf(grid);
        Assert.IsGreaterThan(1f, mass);
        Assert.IsLessThan(15f, mass);

        // 太さ・高さは設定値: 径 2 倍で竹のセルが増え、高さ 2 倍で長くなる。
        var thick = BambooRow.BambooGrid(TameshigiriSpec.Standard with { Diameter = 0.06f });
        Assert.IsGreaterThan(grid.Remaining(BoxerAnatomy.Bamboo), thick.Remaining(BoxerAnatomy.Bamboo));
        var tall = BambooRow.BambooGrid(TameshigiriSpec.Standard with { Height = 2f });
        Assert.IsGreaterThan(grid.HalfExtents.X, tall.HalfExtents.X);
    }

    [TestMethod]
    public void Spec_RejectsNonsense()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new TameshigiriSpec(Count: 0).Validated());
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new TameshigiriSpec(Spacing: 0f).Validated());
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new TameshigiriSpec(Diameter: float.NaN).Validated());
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new TameshigiriSpec(Count: 17).Validated());
    }

    private static readonly TameshigiriSpec Row = TameshigiriSpec.Standard with { Count = 3 };

    [TestMethod]
    public void FastAlignedBlade_CutsMidStalk_SlowBladeDoesNot()
    {
        var fast = TameshigiriProbe.FreeSlash(16f, edgeLeading: true, tiltDegrees: 0f, Row);
        var slow = TameshigiriProbe.FreeSlash(2f, edgeLeading: true, tiltDegrees: 0f, Row);
        Assert.IsGreaterThanOrEqualTo(1, fast.CutMidway, "速く刃筋の通った刃は竹を途中で断つ");
        Assert.AreEqual(0, slow.Cut, "遅い刃は断てない（同じ刀・同じ竹で、速さだけが違う）");
    }

    [TestMethod]
    public void CutCount_DoesNotDecreaseWithSpeed()
    {
        var previous = 0;
        foreach (var speed in new[] { 4f, 8f, 22f })
        {
            var cut = TameshigiriProbe.FreeSlash(speed, edgeLeading: true, tiltDegrees: 0f, Row).Cut;
            Assert.IsGreaterThanOrEqualTo(previous, cut, $"{speed} m/s");
            previous = cut;
        }
    }

    [TestMethod]
    public void MisalignedBlade_CutsFewerMidStalk_NearTheThreshold()
    {
        // 刃筋が通らない（刃の面が進む向きから 45° ずれる）と、竹は途中で断たれない（余る力のある 16 m/s 以上では差が消えるので、境目に近い 12 m/s で比べる）。
        var aligned = TameshigiriProbe.FreeSlash(12f, edgeLeading: true, tiltDegrees: 0f, Row);
        var tilted = TameshigiriProbe.FreeSlash(12f, edgeLeading: true, tiltDegrees: 45f, Row);
        Assert.IsGreaterThan(tilted.CutMidway, aligned.CutMidway, "刃筋が通ると途中で断つ本数が増える");
    }

    [TestMethod]
    public void SameInput_GivesTheSameStalks()
    {
        var a = TameshigiriProbe.FreeSlash(12f, edgeLeading: true, tiltDegrees: 10f, Row, seconds: 0.4f);
        var b = TameshigiriProbe.FreeSlash(12f, edgeLeading: true, tiltDegrees: 10f, Row, seconds: 0.4f);
        CollectionAssert.AreEqual(a.Stalks.Select(x => (x.Cut, x.CellsLost, x.Top)).ToList(), b.Stalks.Select(x => (x.Cut, x.CellsLost, x.Top)).ToList());
    }
}

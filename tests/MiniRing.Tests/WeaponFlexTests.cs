using System.Numerics;
using Aigis.Foundation.Voxels;
using Aigis.Physics;
using Aigis.Physics.Voxels;
using MiniRing.Voxels;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>
/// 武器のしなりと刃の欠け（材料の版 8、2026-12-24、「剣が折れやすい」）: 打撃のエネルギーでしなり切るまでの力を、折れの判定と同じ断面のモーメントから出す
/// （<see cref="VoxelBending.Compliance"/>）。刃が自分のセルを失う仕事は、丸ごとのセルの分を払う。docs/VOXEL_WEAPONS.md §3.4。
/// </summary>
[TestClass]
public sealed class WeaponFlexTests
{
    private const float Cell = 0.0025f;

    /// <summary>長さ 60 cm・1 cm 角の鋼の棒。<paramref name="handle"/> なら、−X の側の 1/4 を 3 cm 角の太い柄にする。</summary>
    private static VoxelGrid Bar(bool handle) => new(BoxerAnatomy.Palette, new Vector3(0.3f, 0.015f, 0.015f), Cell, (p, _) =>
        (handle && p.X < -0.15f) || (MathF.Abs(p.Y) < 0.005f && MathF.Abs(p.Z) < 0.005f) ? BoxerAnatomy.Iron : (byte)0);

    private static float Modulus => BoxerAnatomy.Palette[BoxerAnatomy.Iron].MechanicsOrDefault.Stiffness!.Value;

    [TestMethod]
    public void AUniformFreeBar_FlexesAsTheBeamFormulaSays()
    {
        // 自由に飛ぶ一様な棒を力 F で押すと、慣性が荷重を返す。曲げモーメントは、端を押すと F x (1 − x/L)²、真ん中を押すと F x² / 2L（端から x）。
        // ∫ M² / EI dx = F² L³ / (105 EI)・F² L³ / (320 EI)。
        var bar = Bar(handle: false);
        const float length = 0.6f;
        var flexural = Modulus * MathF.Pow(0.01f, 4) / 12f;
        var end = VoxelBending.Compliance(bar, new Vector3(0.299f, 0f, 0f), Vector3.UnitZ, out _)!.Value;
        var middle = VoxelBending.Compliance(bar, Vector3.Zero, Vector3.UnitZ, out _)!.Value;
        Assert.AreEqual(1f, end / (MathF.Pow(length, 3) / (105f * flexural)), 0.05f, "端を押す");
        Assert.AreEqual(1f, middle / (MathF.Pow(length, 3) / (320f * flexural)), 0.05f, "真ん中を押す");
    }

    [TestMethod]
    public void AThickHandle_DoesNotStiffenTheThinBlade()
    {
        // 細い棒の片側を太い柄にしても、先を押したときにしなるのは細い所だけ（直列のばね）。平均の断面で出す式は、柄の太さを刃に配って何倍も硬く数える。
        var plain = VoxelBending.Compliance(Bar(handle: false), new Vector3(0.299f, 0f, 0f), Vector3.UnitZ, out _)!.Value;
        var handled = VoxelBending.Compliance(Bar(handle: true), new Vector3(0.299f, 0f, 0f), Vector3.UnitZ, out _)!.Value;
        Assert.IsTrue(handled > plain, $"重い柄は刃の根元を押さえるので、先はむしろよくしなる（{plain:0.0000000} → {handled:0.0000000} m/N）");
        var mean = 1f / VoxelBending.BeamStiffness(Bar(handle: true), Vector3.UnitZ)!.Value;
        Assert.IsTrue(handled > 5f * mean, $"平均の断面の式（{mean:0.0000000} m/N）は刃をずっと硬く数える");
    }

    [TestMethod]
    [DataRow(WeaponKind.Longsword)]
    [DataRow(WeaponKind.IronSword)]
    [DataRow(WeaponKind.Katana)]
    public void AFlatBlowNearTheTip_IsTakenUpByTheBladesFlex(WeaponKind kind)
    {
        // 平たい面を切っ先の近くで打たれた刃は、大きくしなって受ける。折れるまでに貯めるエネルギーは、試合の打ち合い（刀の振り下ろしで約 60 J）より大きい。
        var grid = Weapon.Build(kind);
        var compliance = VoxelBending.Compliance(grid, new Vector3(0.9f * grid.HalfExtents.X, 0f, 0f), Vector3.UnitZ, out var worst)!.Value;
        var breaking = 1f / worst!.Value.Ratio;
        var energy = 0.5f * breaking * breaking * compliance;
        Assert.IsTrue(energy > 60f, $"{kind}: 折れるまでに {energy:0} J（力 {breaking:0} N）");
    }

    [TestMethod]
    public void TheUnitForcePath_FindsTheSameBreakAsFindBreak()
    {
        // 断面の応力は力に比例するので、単位の力で 1 回数えた最も厳しい断面に力を掛ければ、折れの判定と同じ。
        foreach (var kind in new[] { WeaponKind.Longsword, WeaponKind.Katana, WeaponKind.Staff })
        {
            var grid = Weapon.Build(kind);
            var at = new Vector3(0.4f * grid.HalfExtents.X, 0f, 0f);
            Assert.IsNotNull(VoxelBending.Compliance(grid, at, Vector3.UnitZ, out var unit));
            var breaking = 1f / unit!.Value.Ratio;
            Assert.IsNull(VoxelBending.FindBreak(grid, at, Vector3.UnitZ * breaking * 0.99f), $"{kind}: 少し弱ければ持つ");
            Assert.AreEqual(unit.Value.Slice, VoxelBending.FindBreak(grid, at, Vector3.UnitZ * breaking * 1.01f)!.Value.Slice, $"{kind}: 少し強ければ同じ断面で折れる");
        }
    }

    private static VoxelBody Place(PhysicsWorld world, VoxelGrid grid, Vector3 at)
    {
        var mass = Enumerable.Range(0, grid.CellCount).Sum(i => grid.MaterialAt(i) is var m && m != 0 ? grid.Palette[m].MechanicsOrDefault.Density * grid.CellVolume : 0f);
        return new VoxelBody(world, world.AddDynamicBox(at, Quaternion.Identity, grid.HalfExtents, mass), grid);
    }

    /// <summary>刀を、浮かべた厚い鉄の塊へ刃から打ち下ろす。</summary>
    /// <param name="speed">刀の速さ [m/s]。</param>
    /// <param name="observe">折れの調べ（<see cref="VoxelContact.SnapObserved"/>、静的）を聞くか。ほかのクラスから呼ぶときは聞かない。</param>
    /// <param name="after">歩ごとの、当たった後の刀と塊の速度。</param>
    internal static (VoxelBody Blade, List<VoxelContactResult> Results, List<VoxelContact.SnapSample> Samples) StrikeIron(
        float speed, bool observe = true, Action<Vector3, Vector3>? after = null)
    {
        using var world = new PhysicsWorld(gravity: Vector3.Zero);
        var grid = Weapon.Build(WeaponKind.Katana);
        // 刃（−Y の縁）を下へ。塊は刃の中ほどの下。
        var blade = Place(world, grid, new Vector3(0f, 0.06f, 0f));
        blade.Edge = Weapon.EdgeOf(WeaponKind.Katana);
        var slab = Place(world, new VoxelGrid(BoxerAnatomy.Palette, new Vector3(0.05f, 0.02f, 0.05f), 0.005f, (_, _) => BoxerAnatomy.Iron), Vector3.Zero);
        world.SetPairCollisionEnabled(blade.BodyId, slab.BodyId, false);
        world.SetLinearVelocity(blade.BodyId, new Vector3(0f, -speed, 0f));
        var results = new List<VoxelContactResult>();
        var samples = new List<VoxelContact.SnapSample>();
        var gate = new Lock();
        if (observe)
        {
            VoxelContact.SnapObserved = s => { if (ReferenceEquals(s.Body.World, world)) { lock (gate) { samples.Add(s); } } };
        }

        try
        {
            for (var i = 0; i < 40; i++)
            {
                var (sb, ss) = (world.GetState(blade.BodyId), world.GetState(slab.BodyId));
                world.Step(1f / 240f);
                results.Add(VoxelContact.Resolve(blade, sb, slab, ss));
                after?.Invoke(world.GetState(blade.BodyId).LinearVelocity, world.GetState(slab.BodyId).LinearVelocity);
            }
        }
        finally
        {
            if (observe)
            {
                VoxelContact.SnapObserved = null;
            }
        }

        return (blade, results, samples);
    }

    [TestMethod]
    public void ABladeThatStrikesIron_PaysForTheWholeCellsItLoses()
    {
        // 刃先の楔は、相手を切り分ける仕事を小さくする。自分の失うセルは丸ごとなので、体積 × 強さの仕事が要る（材料の版 7 までは、楔の割合だけで欠けていた）。
        var steel = BoxerAnatomy.Palette[BoxerAnatomy.Iron].MechanicsOrDefault;
        var speeds = new[] { 8f, 12f, 16f, 24f };
        foreach (var speed in speeds)
        {
            var (blade, results, _) = StrikeIron(speed);
            var lost = results.Sum(r => r.RemovedA.Count);
            var spent = results.Sum(r => r.EnergySpent);
            var work = lost * steel.Strength * blade.Grid.CellVolume;
            Assert.IsTrue(spent >= 0.6f * work, $"{speed} m/s: 欠けた {lost} セルの仕事 {work:0.0} J に対して、使ったのは {spent:0.0} J");
            if (speed == speeds[^1])
            {
                Assert.IsGreaterThan(0, lost, $"{speed} m/s では刃が欠ける（欠けなければ、上の比べは何も言っていない）");
            }
        }
    }

    [TestMethod]
    public void BothSidesOfAClash_CarryTheSameForce()
    {
        var samples = StrikeIron(12f).Samples;
        Assert.IsTrue(samples.Count >= 2, "刃と塊の両方を梁として調べる");
        foreach (var pair in samples.Chunk(2).Where(p => p.Length == 2))
        {
            Assert.AreEqual(pair[0].BeamForce, pair[1].BeamForce, "作用と反作用");
            Assert.IsTrue(pair[0].BeamForce <= pair[0].ContactForce, "接触の力より大きくはならない");
        }
    }
}

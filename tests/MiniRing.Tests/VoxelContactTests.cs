using System.Numerics;
using Aigis.Foundation.Voxels;
using Aigis.Physics;
using Aigis.Physics.Voxels;

namespace MiniRing.Tests;

/// <summary>
/// ボクセル同士の衝突（エンジン <see cref="VoxelContact"/>）: 壊れるかどうかは、触れている面積（形）と材質の強さだけで決まる。
/// 刃は切り、平らな面は押すだけ、切っ先は深く刺さり、柔らかい方だけが壊れ、細い木は折れる。
/// </summary>
[TestClass]
[TestCategory("L1")]
public sealed class VoxelContactTests
{
    private const byte Steel = 1;
    private const byte Wood = 2;
    private const byte Gel = 3;
    private const byte Strands = 4; // ゲルと同じで、刃にだけ弱い（髪）

    private static readonly VoxelPalette Palette = new(
    [
        new VoxelMaterial("empty", VoxelTissue.Empty, 1f, false, Vector4.Zero, Vector4.Zero),
        new VoxelMaterial("steel", VoxelTissue.Solid, 50f, false, Vector4.One, Vector4.One, Mechanics: new VoxelMechanics(7800f, 600e6f, 0.0002f, Tensile: 1.5e9f, Stiffness: 200e9f)),
        new VoxelMaterial("wood", VoxelTissue.Solid, 5f, false, Vector4.One, Vector4.One, Mechanics: new VoxelMechanics(650f, 8e6f, 0.001f, Tensile: 60e6f, Stiffness: 10e9f)),
        new VoxelMaterial("gel", VoxelTissue.Flesh, 1f, false, Vector4.One, Vector4.One, Mechanics: new VoxelMechanics(1000f, 0.3e6f, 0.004f)),
        new VoxelMaterial("strands", VoxelTissue.Flesh, 1f, false, Vector4.One, Vector4.One, Mechanics: new VoxelMechanics(1000f, 0.3e6f, 0.004f, Cut: 0.03e6f)),
    ]);

    private const float Dt = 1f / 60f;

    /// <summary>無重力の世界に、材質 <paramref name="material"/> で埋まった箱の剛体（質量は密度 × 体積）。</summary>
    private static VoxelBody Box(PhysicsWorld world, byte material, Vector3 half, float cell, Vector3 position, Quaternion? orientation = null)
    {
        var grid = new VoxelGrid(Palette, half, cell, (_, _) => material);
        var mass = grid.FilledCount * grid.CellVolume * Palette[material].Mechanics!.Density;
        var id = world.AddDynamicBox(position, orientation ?? Quaternion.Identity, half, mass);
        return new VoxelBody(world, id, grid);
    }

    /// <summary>
    /// 1 歩ずつ進め、毎歩の後で 2 つの間の接触を解く。<paramref name="steps"/> 歩ぶん。壊れたセルの合計（a・b）と、最後の接触の結果。
    /// </summary>
    private static (int RemovedA, int RemovedB, List<VoxelContactResult> Results) Run(PhysicsWorld world, VoxelBody a, VoxelBody b, int steps = 30)
    {
        world.SetPairCollisionEnabled(a.BodyId, b.BodyId, false);
        int ra = 0, rb = 0;
        var results = new List<VoxelContactResult>();
        for (var i = 0; i < steps; i++)
        {
            var sa = world.GetState(a.BodyId);
            var sb = world.GetState(b.BodyId);
            world.Step(Dt);
            var r = VoxelContact.Resolve(a, sa, b, sb);
            ra += r.RemovedA.Count;
            rb += r.RemovedB.Count;
            if (r.Touched)
            {
                results.Add(r);
            }
        }

        return (ra, rb, results);
    }

    private static PhysicsWorld World() => new(gravity: Vector3.Zero);

    /// <summary>ゲルの塊（6cm 角、5mm のセル）を原点に。</summary>
    private static VoxelBody GelBlock(PhysicsWorld world) => Box(world, Gel, new Vector3(0.03f), 0.005f, Vector3.Zero);

    /// <summary>
    /// 鋼の板（長さ 8cm × 幅 3cm × 厚さ 2.5mm、1.25mm のセル）を、ゲルの上 5cm から −Y へ <paramref name="speed"/> で落とす。
    /// <paramref name="edgeOn"/> なら薄い縁から、そうでなければ平らな面から当たる。
    /// </summary>
    private static VoxelBody Plate(PhysicsWorld world, bool edgeOn, float speed, byte material = Steel)
    {
        // 板は X に長く、Y に幅、Z に厚さ。縁から当てるなら幅が上下（Y）、面から当てるなら厚さが上下になるよう X まわりに回す。
        var orientation = edgeOn ? Quaternion.Identity : Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI / 2f);
        var plate = Box(world, material, new Vector3(0.04f, 0.015f, 0.00125f), 0.00125f, new Vector3(0f, 0.05f, 0f), orientation);
        world.SetLinearVelocity(plate.BodyId, new Vector3(0f, -speed, 0f));
        return plate;
    }

    [TestMethod]
    public void AnEdge_Cuts_ButTheFlatOfTheSameBlade_OnlyPushes()
    {
        using var edgeWorld = World();
        var edgeBlock = GelBlock(edgeWorld);
        var edge = Run(edgeWorld, Plate(edgeWorld, edgeOn: true, speed: 6f), edgeBlock);

        using var flatWorld = World();
        var flatBlock = GelBlock(flatWorld);
        var flat = Run(flatWorld, Plate(flatWorld, edgeOn: false, speed: 6f), flatBlock);

        Assert.IsGreaterThan(20, edge.RemovedB, "the edge cuts into the gel");
        Assert.AreEqual(0, flat.RemovedB, "the flat does not break the gel");
        Assert.IsLessThan(-0.3f, flatWorld.GetState(flatBlock.BodyId).LinearVelocity.Y, "the flat knocks the block away instead");
        Assert.AreEqual(0, edge.RemovedA + flat.RemovedA, "steel is not hurt by gel");
    }

    [TestMethod]
    public void APoint_PiercesDeeperThanAnEdge_EvenWithLessEnergy()
    {
        // 同じ鋼・同じ速さで、切っ先（2.5mm 角の棒の先、軽い）と縁（3cm 幅の板の縁、約 12 倍重い）。
        using var spikeWorld = World();
        var spikeBlock = GelBlock(spikeWorld);
        var spike = Box(spikeWorld, Steel, new Vector3(0.00125f, 0.04f, 0.00125f), 0.00125f, new Vector3(0f, 0.08f, 0f));
        spikeWorld.SetLinearVelocity(spike.BodyId, new Vector3(0f, -6f, 0f));
        var pierce = Run(spikeWorld, spike, spikeBlock);

        using var edgeWorld = World();
        var edgeBlock = GelBlock(edgeWorld);
        var edge = Run(edgeWorld, Plate(edgeWorld, edgeOn: true, speed: 6f), edgeBlock);

        Assert.IsGreaterThan(Depth(edge.Results, edgeBlock), Depth(pierce.Results, spikeBlock), "the point goes deeper");
    }

    [TestMethod]
    public void OnlyTheSofterSide_Breaks()
    {
        // 鋼の縁で木を打つ: 木が切れ（斬り進んだ分だけ木のセルの丈夫さが減る。奥まで斬り抜けたセルは消える）、鋼は無傷。
        // 2026-11-24（PhysicsVersion 93）: セルは刃がその奥行きを斬り抜けたときに断たれ、途中で止まれば刻み目が残る。だから「食い込んだ」は
        // 消えたセルの数でなく、丈夫さの減りで見る。
        using var w1 = World();
        var woodBlock = Box(w1, Wood, new Vector3(0.03f), 0.005f, Vector3.Zero);
        var plate1 = Plate(w1, edgeOn: true, speed: 14f);
        var (woodBefore, steelBefore) = (woodBlock.Grid.TotalHealth, plate1.Grid.TotalHealth);
        var steelOnWood = Run(w1, plate1, woodBlock);
        Assert.IsLessThan(woodBefore, woodBlock.Grid.TotalHealth, "steel bites into wood");
        Assert.AreEqual(steelBefore, plate1.Grid.TotalHealth, "and stays whole");
        Assert.AreEqual(0, steelOnWood.RemovedA);

        // 木の板の縁を、上向きに立てた鋼の板の縁へ十字に打ち下ろす: 触れるのは縁と縁の交わり（2.5mm 角）だけ。木の縁が潰れ、鋼は無傷。
        using var w2 = World();
        var steelEdge = Box(w2, Steel, new Vector3(0.00125f, 0.015f, 0.04f), 0.00125f, Vector3.Zero);
        var plate2 = Plate(w2, edgeOn: true, speed: 10f, material: Wood);
        var (woodEdgeBefore, steelEdgeBefore) = (plate2.Grid.TotalHealth, steelEdge.Grid.TotalHealth);
        var woodOnSteel = Run(w2, plate2, steelEdge);
        Assert.IsLessThan(woodEdgeBefore, plate2.Grid.TotalHealth, "the wooden edge is crushed");
        Assert.AreEqual(steelEdgeBefore, steelEdge.Grid.TotalHealth, "the steel is not");
        Assert.AreEqual(0, woodOnSteel.RemovedB);
    }

    [TestMethod]
    public void TheOutcome_DoesNotDependOnWhichBodyIsPassedFirst()
    {
        using var w1 = World();
        var block1 = GelBlock(w1);
        var plate1 = Plate(w1, edgeOn: true, speed: 6f);
        var forward = Run(w1, plate1, block1);

        using var w2 = World();
        var block2 = GelBlock(w2);
        var plate2 = Plate(w2, edgeOn: true, speed: 6f);
        var backward = Run(w2, block2, plate2);

        Assert.AreEqual(forward.RemovedB, backward.RemovedA);
        Assert.AreEqual(forward.RemovedA, backward.RemovedB);
    }

    [TestMethod]
    public void TheBlow_KeepsItsMomentum_SharedBetweenTheTwo()
    {
        using var world = World();
        var block = GelBlock(world);
        var plate = Plate(world, edgeOn: false, speed: 6f);
        float Momentum() => (world.GetMass(block.BodyId) * world.GetState(block.BodyId).LinearVelocity.Y) + (world.GetMass(plate.BodyId) * world.GetState(plate.BodyId).LinearVelocity.Y);
        var before = Momentum();

        Run(world, plate, block);

        Assert.AreEqual(before, Momentum(), MathF.Abs(before) * 0.03f);
    }

    [TestMethod]
    public void AFasterBlade_CutsMore()
    {
        int Cut(float speed)
        {
            using var world = World();
            var block = GelBlock(world);
            return Run(world, Plate(world, edgeOn: true, speed: speed), block).RemovedB;
        }

        var slow = Cut(2.5f);
        var fast = Cut(6f);
        Assert.IsGreaterThan(slow, fast);
    }

    [TestMethod]
    public void AThinWoodenStick_Snaps_WhereASteelOneHolds()
    {
        static VoxelContactResult? Strike(byte material)
        {
            using var world = World();
            // 細い棒（長さ 20cm × 5mm 角、1.25mm のセル）を X に寝かせ、真ん中を上から重い鋼の塊の平らな面で 10 m/s で叩く。
            // 真ん中を打たれた自由な棒が折れるまでに貯めるエネルギーは σ² h² L / 30E（h は厚さ）: 鋼は 10 m/s の打撃を貯めきれ、木は貯めきれない。25 m/s では鋼の棒も越える。
            var stick = Box(world, material, new Vector3(0.1f, 0.0025f, 0.0025f), 0.00125f, Vector3.Zero);
            var hammer = Box(world, Steel, new Vector3(0.01f), 0.0025f, new Vector3(0f, 0.03f, 0f));
            world.SetLinearVelocity(hammer.BodyId, new Vector3(0f, -10f, 0f));
            return Run(world, hammer, stick, steps: 20).Results.FirstOrDefault(r => r.SnappedB is not null);
        }

        var wood = Strike(Wood);
        Assert.IsNotNull(wood, "the wooden stick snaps");
        Assert.IsGreaterThan(0, wood.SnappedB!.Grid.FilledCount);
        Assert.IsNull(Strike(Steel), "the steel one holds");
    }

    [TestMethod]
    public void AStickStruckInTheMiddle_SnapsAtItsNotch_WhereTheSectionIsThin()
    {
        // 長さ 20cm × 5mm 角の木の棒（1.25mm のセル）。中心から +5cm に、高さの 3/4 を削った切り欠き（残りは下の 1 セル）。
        const float cell = 0.00125f;
        var grid = new VoxelGrid(Palette, new Vector3(0.1f, 0.0025f, 0.0025f), cell, (p, _) =>
            MathF.Abs(p.X - 0.05f) < cell * 0.5f && p.Y > -0.00125f ? (byte)0 : Wood);
        var notch = (int)((0.05f + 0.1f) / cell);

        // 自由な棒の真ん中を上から押す: 曲げモーメントは真ん中で最大（切り欠きの所の 4 倍）でも、断面の曲げにくさは切り欠きで 1/16。
        var cut = VoxelBending.FindBreak(grid, new Vector3(0f, 0.0025f, 0f), new Vector3(0f, -200f, 0f));

        Assert.IsNotNull(cut);
        Assert.AreEqual(0, cut.Value.Axis);
        Assert.AreEqual(notch, cut.Value.Slice, 1);
        Assert.IsTrue(cut.Value.TakeHigh, "the shorter piece beyond the notch breaks off");
        Assert.IsNull(VoxelBending.FindBreak(grid, new Vector3(0f, 0.0025f, 0f), new Vector3(0f, -2f, 0f)), "a light push does not snap it");
    }

    [TestMethod]
    public void ABeam_IsStifferWhenBentAcrossItsDepth()
    {
        // 幅 2cm × 厚さ 2.5mm の板: 厚さの向き（Z）に押すより、幅の向き（Y）に押す方が (2cm / 2.5mm)² = 64 倍ほど曲げにくい。
        var plate = new VoxelGrid(Palette, new Vector3(0.1f, 0.01f, 0.00125f), 0.00125f, (_, _) => Steel);
        var flat = VoxelBending.BeamStiffness(plate, Vector3.UnitZ)!.Value;
        var edge = VoxelBending.BeamStiffness(plate, Vector3.UnitY)!.Value;
        Assert.AreEqual(64f, edge / flat, 64f * 0.1f);
        Assert.IsNull(VoxelBending.BeamStiffness(plate, Vector3.UnitX), "pushing along the length does not bend it");
    }

    [TestMethod]
    public void BodiesApart_DoNotTouch()
    {
        using var world = World();
        var block = GelBlock(world);
        var plate = Box(world, Steel, new Vector3(0.04f, 0.015f, 0.00125f), 0.00125f, new Vector3(0f, 0.3f, 0f));
        var (a, b, results) = Run(world, plate, block, steps: 5);
        Assert.AreEqual(0, a + b);
        Assert.IsEmpty(results);
    }

    /// <summary>ゲルの上面（Y = +3cm）から、壊れたセルのいちばん深い所までの深さ [m]。</summary>
    private static float Depth(IEnumerable<VoxelContactResult> results, VoxelBody block)
    {
        var deepest = 0f;
        foreach (var r in results)
        {
            foreach (var v in r.RemovedFor(block))
            {
                deepest = MathF.Max(deepest, block.Grid.HalfExtents.Y - v.LocalCenter.Y);
            }
        }

        return deepest;
    }

    /// <summary>
    /// 鋼の板の縁を、ゲルへ手で押すように一定のゆっくりした速さ <paramref name="speed"/> で <paramref name="steps"/> 歩押し続け、ゲルから
    /// 斬り取ったセルの数を返す。<paramref name="drive"/> は手が押し込む力（<see cref="VoxelContact.Resolve"/> の drive）。
    /// </summary>
    private static int Pressed(float speed, float drive, int steps = 30)
    {
        using var world = World();
        var gel = GelBlock(world);
        var plate = Plate(world, edgeOn: true, speed);
        world.SetPairCollisionEnabled(plate.BodyId, gel.BodyId, false);
        var removed = 0;
        for (var i = 0; i < steps; i++)
        {
            world.SetLinearVelocity(plate.BodyId, new Vector3(0f, -speed, 0f)); // 手が同じ速さで押し続ける
            var sp = world.GetState(plate.BodyId);
            var sg = world.GetState(gel.BodyId);
            world.Step(Dt);
            removed += VoxelContact.Resolve(plate, sp, gel, sg, new Vector3(0f, -drive, 0f)).RemovedB.Count;
        }

        return removed;
    }

    [TestMethod]
    public void AHeldEdge_PressedSlowly_SlicesWithTheHandsForce_ButNotWithoutIt()
    {
        var free = Pressed(speed: 0.5f, drive: 0f);
        var held = Pressed(speed: 0.5f, drive: 100f); // 縁 8 cm × 2.5 mm をゲル（0.3 MPa）へ押し込むには約 60 N
        Assert.IsGreaterThan(free + 10, held, $"a hand pressing the edge on slices the gel (free {free}, held {held})");
    }

    [TestMethod]
    public void AHandPullingAway_DoesNotDriveTheEdgeIn()
    {
        // 押す向きが当たる向きと逆（手は引いている）なら、押し込みは効かない。
        var free = Pressed(speed: 0.5f, drive: 0f);
        var pulling = Pressed(speed: 0.5f, drive: -100f);
        Assert.AreEqual(free, pulling);
    }

    [TestMethod]
    public void TheHandsForce_DoesNotPushAFlatFaceThroughFlesh()
    {
        // 平らな面は触れる面積が広いので、同じ手の力では押し切れない（形が効く）。
        using var world = World();
        var gel = GelBlock(world);
        var plate = Plate(world, edgeOn: false, 0.5f);
        world.SetPairCollisionEnabled(plate.BodyId, gel.BodyId, false);
        var removed = 0;
        for (var i = 0; i < 30; i++)
        {
            world.SetLinearVelocity(plate.BodyId, new Vector3(0f, -0.5f, 0f));
            var sp = world.GetState(plate.BodyId);
            var sg = world.GetState(gel.BodyId);
            world.Step(Dt);
            removed += VoxelContact.Resolve(plate, sp, gel, sg, new Vector3(0f, -100f, 0f)).RemovedB.Count; // 面 8 cm × 3 cm は約 720 N 要る
        }

        Assert.AreEqual(0, removed);
    }

    [TestMethod]
    public void AnOverlapThatCannotCut_IsPushedOutWithinAFewSteps_NotLeftEmbedded()
    {
        // 再発防止: 腕が押し込んで、斬れないまま体にめり込んだ刃が、そのまま残っていた（試合で刃の 1〜2 割の歩がめり込んでいた）。
        // 歩の始めからめり込んでいる重なりは、サンプル半分ずつではなく、めり込んだ深さだけ押し戻す（深ければ数歩に分けて）。
        using var world = World();
        var gel = GelBlock(world);
        // 平らな面を下に、ゲルの上面から 1 cm 沈めて止めて置く（平らな面は押し切れない）。
        var flat = Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI / 2f);
        var plate = Box(world, Steel, new Vector3(0.04f, 0.015f, 0.00125f), 0.00125f, new Vector3(0f, 0.03f + 0.00125f - 0.01f, 0f), flat);
        world.SetPairCollisionEnabled(plate.BodyId, gel.BodyId, false);
        var removed = 0;
        for (var i = 0; i < 3; i++)
        {
            var sp = world.GetState(plate.BodyId);
            var sg = world.GetState(gel.BodyId);
            world.Step(Dt);
            var r = VoxelContact.Resolve(plate, sp, gel, sg);
            removed += r.RemovedB.Count;
            Assert.IsTrue(i > 0 || r.Touched);
        }

        Assert.AreEqual(0, removed, "a flat face at rest cuts nothing");
        var bottom = world.GetState(plate.BodyId).Position.Y - 0.00125f;
        Assert.IsGreaterThan(0.03f - 0.005f, bottom, $"the plate is out of the gel, but for less than one gel cell (bottom at {bottom * 1000f:0.0} mm, top of the gel at 30 mm)");
        Assert.IsLessThan(0.03f + 0.005f, bottom, "and not thrown clear of it");
    }

    [TestMethod]
    [DataRow(5f, true)]
    [DataRow(20f, true)]
    [DataRow(50f, true)]
    [DataRow(5f, false)]
    [DataRow(50f, false)]
    public void AFineBlade_StillTouchesAOneCellPlate_WhenTheSamplesFollowTheFieldsCoarseCell(float speed, bool edgeOn)
    {
        // 案 2（docs/plans/WEAPON_FRAME_BUDGET_PLAN.md）: 標本の間隔を掃かれる側（field）のセルで決めても、薄い 1 セルの板（16 mm）を、細かい刃（1.25 mm のセル）が
        // 1 歩で 5〜50 m/s で通るとき、すり抜けない（probe のセルの中心が 1 標本で動く量が field のセルより小さい）。標本の間隔の基準（Min と Field）のどちらでも触れる。
        foreach (var basis in new[] { VoxelContact.SampleBasis.Min, VoxelContact.SampleBasis.Field })
        {
            var saved = VoxelContact.SampleSpacingBase;
            VoxelContact.SampleSpacingBase = basis;
            try
            {
                using var world = World();
                // 水平な 1 セル厚の板（厚さ = 16 mm の 1 セル）。細かい刃は 5 cm 上から、1 歩の間に板を通り抜ける速さで落ちる。
                var slab = Box(world, Gel, new Vector3(0.03f, 0.008f, 0.03f), 0.016f, Vector3.Zero);
                var blade = Plate(world, edgeOn, speed);
                var (_, _, results) = Run(world, blade, slab, steps: 2);
                Assert.IsNotEmpty(results, $"{basis}: the blade ({speed} m/s, edge-on {edgeOn}) touches the one-cell slab instead of stepping over it");
            }
            finally
            {
                VoxelContact.SampleSpacingBase = saved;
            }
        }
    }

    [TestMethod]
    public void ACoarseBlock_StillTouchesAFineFaceLayer_ThatPrefersToBeTheField()
    {
        // 顔の層（PreferField）は、セルが細かくても field になる。粗い方（probe）が 16 mm のセルで、field が 3.5 mm のセルなら、Field の基準でも標本は field の細かいセルの半分のまま
        // （粗い方で決めると細かい層を飛び越す）。1 歩で 20 m/s で通り抜ける粗い塊が、細かい 1 セル厚の層に触れる。
        var saved = VoxelContact.SampleSpacingBase;
        VoxelContact.SampleSpacingBase = VoxelContact.SampleBasis.Field;
        try
        {
            using var world = World();
            var face = Box(world, Gel, new Vector3(0.03f, 0.00175f, 0.03f), 0.0035f, Vector3.Zero);
            face.PreferField = true;
            var block = Box(world, Wood, new Vector3(0.016f), 0.016f, new Vector3(0f, 0.04f, 0f));
            world.SetLinearVelocity(block.BodyId, new Vector3(0f, -20f, 0f));
            var (_, _, results) = Run(world, block, face, steps: 2);
            Assert.IsNotEmpty(results, "the coarse block touches the thin fine layer instead of stepping over it");
        }
        finally
        {
            VoxelContact.SampleSpacingBase = saved;
        }
    }

    /// <summary>板の縁（厚さ 2.5 mm の板の薄い縁）から当てて、ゲルから斬り取ったセルの数と、使ったエネルギーの合計。<paramref name="edge"/> は縁の楔（無ければ whole cell の縁）。</summary>
    private static (int Removed, float Spent) Struck(float speed, bool edgeOn, EdgeSection? edge, float behind = 0f, float blowBehind = 0f, int steps = 30, byte block = Gel, float slant = 0f)
    {
        using var world = World();
        // slant: 塊を板の長さの向き（X）のまわりに回し、打つ向きに対して面を傾ける（角でなく面に当たるよう、横へずらす）。
        var gel = Box(world, block, new Vector3(0.03f), 0.005f, new Vector3(0f, 0f, slant == 0f ? 0f : -0.012f), Quaternion.CreateFromAxisAngle(Vector3.UnitX, slant));
        var plate = Plate(world, edgeOn, speed);
        plate.Edge = edge;
        world.SetPairCollisionEnabled(plate.BodyId, gel.BodyId, false);
        var removed = 0;
        var spent = 0f;
        for (var i = 0; i < steps; i++)
        {
            var sp = world.GetState(plate.BodyId);
            var sg = world.GetState(gel.BodyId);
            world.Step(Dt);
            var r = VoxelContact.Resolve(plate, sp, gel, sg, massBehindA: behind, blowBehindA: blowBehind);
            removed += r.RemovedB.Count;
            spent += r.EnergySpent;
        }

        return (removed, spent);
    }

    /// <summary>厚さの向き（板の Z）に 2.5 mm の板の縁の楔: 半厚 1.25 mm が縁から 1 cm で付く（半角の正接 0.125）。</summary>
    private static readonly EdgeSection Wedge = new(2, 0.125f, 5e-5f, 0.0025f);

    [TestMethod]
    public void AnEdgeFinerThanItsCells_CutsWhereTheWholeCellEdgeStops()
    {
        // 縁の細さは形（楔の角と刃先の半径）から出る: 板の縁が 1 セル分の幅でなく楔の幅で触れれば、同じ速さでも圧力が高く、斬り進める。
        var gained = 0;
        foreach (var speed in new[] { 0.5f, 1f, 2f, 4f })
        {
            var whole = Struck(speed, edgeOn: true, edge: null);
            var wedge = Struck(speed, edgeOn: true, edge: Wedge);
            Assert.IsGreaterThanOrEqualTo(whole.Removed, wedge.Removed, $"a sharper edge never cuts less (speed {speed}: whole {whole.Removed}, wedge {wedge.Removed})");
            gained += wedge.Removed - whole.Removed;
        }

        Assert.IsGreaterThan(0, gained, "somewhere in the range the wedge cuts what the whole cell could not");
    }

    [TestMethod]
    public void TheFlatOfABladeWithAnEdge_IsTheSameAsWithout()
    {
        // 刃の腹（厚さの向きに当たる）は縁の楔と関係ない: 面積は whole cell のまま。結果はビット単位で同じ。
        foreach (var speed in new[] { 1f, 4f, 8f })
        {
            var without = Struck(speed, edgeOn: false, edge: null);
            var with = Struck(speed, edgeOn: false, edge: Wedge);
            Assert.AreEqual(without.Removed, with.Removed);
            Assert.AreEqual(without.Spent, with.Spent);
        }
    }

    [TestMethod]
    public void TheEdgeScale_IsOneAcrossTheThinAxis_AndShrinksAlongTheEdge_AndGrowsWithDepth()
    {
        var w = Wedge;
        Assert.AreEqual(1f, EdgeSection.Scale(1f, 0f, 0.001f, w.TanHalfAngle, w.Radius, w.Cell), "the flat of the blade shows the whole cell");
        var shallow = EdgeSection.Scale(0f, 1f, 0.0005f, w.TanHalfAngle, w.Radius, w.Cell);
        var deep = EdgeSection.Scale(0f, 1f, 0.005f, w.TanHalfAngle, w.Radius, w.Cell);
        Assert.IsLessThan(1f, shallow);
        Assert.IsGreaterThan(shallow, deep, "the wedge widens the deeper the blow has gone");
        Assert.AreEqual(1f, EdgeSection.Scale(0f, 1f, 1f, w.TanHalfAngle, w.Radius, w.Cell), "past the full thickness the cell's face is all there is");
        var tilted = EdgeSection.Scale(MathF.Sin(0.1f), MathF.Cos(0.1f), 0.001f, w.TanHalfAngle, w.Radius, w.Cell);
        var square = EdgeSection.Scale(0f, 1f, 0.001f, w.TanHalfAngle, w.Radius, w.Cell);
        Assert.IsGreaterThan(square, tilted, "an edge that is a little off the blow's line shows more of its face");
    }

    [TestMethod]
    public void AnEdgeWedge_GivesTheSameAnswerOnTheKernelAndTheReferencePath()
    {
        // 2 つの道（カーネルと近道のない参照）が同じ式（楔の面積）で同じ答え。ビット単位。
        (int, float) Once(bool reference)
        {
            var saved = VoxelContact.ReferencePath;
            VoxelContact.ReferencePath = reference;
            try
            {
                return Struck(2f, edgeOn: true, edge: Wedge);
            }
            finally
            {
                VoxelContact.ReferencePath = saved;
            }
        }

        Assert.AreEqual(Once(reference: true), Once(reference: false));
    }

    [TestMethod]
    public void TheMassBehindABlade_AddsToTheEnergyItCutsWith_OnlyWhenAsked_AndNeverBeyondTheStruckSide()
    {
        var alone = Struck(1.5f, edgeOn: true, edge: null);
        var pressedOnly = Struck(1.5f, edgeOn: true, edge: null, behind: 3f);
        var carried = Struck(1.5f, edgeOn: true, edge: null, blowBehind: 3f);
        var carriedNothing = Struck(1.5f, edgeOn: true, edge: null, blowBehind: 0f);
        var carriedMore = Struck(1.5f, edgeOn: true, edge: null, blowBehind: 30f);
        Assert.AreEqual(alone.Spent, pressedOnly.Spent, "a mass that only presses beneath a held face does not change what the blow cuts");
        Assert.AreEqual(alone.Spent, carriedNothing.Spent, "no mass behind adds nothing");
        Assert.IsGreaterThan(alone.Spent, carried.Spent, "the arm behind the blade cuts more than the blade alone");
        Assert.IsGreaterThanOrEqualTo(carried.Spent, carriedMore.Spent);
    }

    [TestMethod]
    public void NearMissesAndGrazes_AreTheSameOnTheKernelAndTheReferencePath()
    {
        // 箱どうしは重なるが、埋まったセルどうしは触れない組が多い形（中のえぐれた塊と、曲がった棒）を、いろいろな向き・速さ・回りで通す。
        // 触れない組を先に落とす近道（VoxelContact の NeverTouches）が、触れる組を落とさず、触れない組の答えも変えないこと。
        var (touched, missed) = (0, 0);
        for (var seed = 0; seed < 120; seed++)
        {
            var expected = Passing(seed, reference: true);
            Assert.AreEqual(expected, Passing(seed, reference: false), $"seed {seed}");
            _ = expected.Touches > 0 ? touched++ : missed++;
        }

        Assert.IsGreaterThan(20, touched, "some of the passes touch");
        Assert.IsGreaterThan(20, missed, "some of them only come near");
    }

    /// <summary>曲がった棒が、中のえぐれた塊のそばを（または中を）回りながら通る 12 歩。触れた歩数・壊れた数・使ったエネルギーと、2 つの位置・速度。</summary>
    private static (int Touches, int Removed, float Spent, Vector3, Vector3, Vector3, Vector3) Passing(int seed, bool reference)
    {
        var saved = VoxelContact.ReferencePath;
        VoxelContact.ReferencePath = reference;
        try
        {
            var random = new Random(seed);
            float Next(float reach) => ((float)random.NextDouble() - 0.5f) * 2f * reach;
            using var world = World();
            var bowl = new VoxelGrid(Palette, new Vector3(0.05f), 0.005f, (p, _) => (p - new Vector3(0f, 0.05f, 0f)).Length() < 0.055f ? (byte)0 : Gel);
            var hook = new VoxelGrid(Palette, new Vector3(0.05f, 0.05f, 0.006f), 0.003f, (p, _) => p.X < -0.04f || p.Y < -0.04f ? Steel : (byte)0);
            var turn = Quaternion.Normalize(new Quaternion(Next(1f), Next(1f), Next(1f), 0.1f + (float)random.NextDouble()));
            var from = new Vector3(Next(0.08f), 0.1f + Next(0.03f), Next(0.08f));
            var a = new VoxelBody(world, world.AddDynamicBox(from, turn, new Vector3(0.05f, 0.05f, 0.006f), 0.4f), hook);
            var b = new VoxelBody(world, world.AddDynamicBox(Vector3.Zero, Quaternion.Identity, new Vector3(0.05f), 1f), bowl);
            world.SetPairCollisionEnabled(a.BodyId, b.BodyId, false);
            world.SetLinearVelocity(a.BodyId, new Vector3(Next(1f), -0.5f + Next(1f), Next(1f)));
            world.SetAngularVelocity(a.BodyId, new Vector3(Next(8f), Next(8f), Next(8f)));
            var (touches, removed, spent) = (0, 0, 0f);
            for (var i = 0; i < 12; i++)
            {
                var (sa, sb) = (world.GetState(a.BodyId), world.GetState(b.BodyId));
                world.Step(1f / 240f);
                var r = VoxelContact.Resolve(a, sa, b, sb);
                touches += r.Touched ? 1 : 0;
                removed += r.RemovedA.Count + r.RemovedB.Count;
                spent += r.EnergySpent;
            }

            var (ea, eb) = (world.GetState(a.BodyId), world.GetState(b.BodyId));
            return (touches, removed, spent, ea.Position, ea.LinearVelocity, eb.Position, eb.LinearVelocity);
        }
        finally
        {
            VoxelContact.ReferencePath = saved;
        }
    }

    /// <summary>回転の運動エネルギー [J]。</summary>
    private static float Spin(PhysicsWorld world, VoxelBody body)
    {
        var s = world.GetState(body.BodyId);
        var w = Vector3.Transform(s.AngularVelocity, Quaternion.Conjugate(s.Orientation));
        return 0.5f * Vector3.Dot(w * w, world.GetLocalInertiaDiagonal(body.BodyId));
    }

    /// <summary>板がゲルを打った後の、壊れた数・使ったエネルギーと、2 つの位置・速度（力積の違いまで見る）。</summary>
    private static (int, float, Vector3, Vector3, Vector3, Vector3) After(EdgeSection? edge, float speed, float slant, float tilt, byte block, float behind, bool reference)
    {
        var saved = VoxelContact.ReferencePath;
        VoxelContact.ReferencePath = reference;
        try
        {
            using var world = World();
            var gel = Box(world, block, new Vector3(0.03f), 0.005f, new Vector3(0f, 0f, slant == 0f ? 0f : -0.012f * MathF.Sign(slant)), Quaternion.CreateFromAxisAngle(Vector3.UnitX, slant));
            var plate = Box(world, Steel, new Vector3(0.04f, 0.015f, 0.00125f), 0.00125f, new Vector3(0f, 0.05f, 0f), Quaternion.CreateFromAxisAngle(Vector3.UnitX, tilt));
            world.SetLinearVelocity(plate.BodyId, new Vector3(0f, -speed, 0f));
            plate.Edge = edge;
            world.SetPairCollisionEnabled(plate.BodyId, gel.BodyId, false);
            var (removed, spent) = (0, 0f);
            for (var i = 0; i < 20; i++)
            {
                var (sp, sg) = (world.GetState(plate.BodyId), world.GetState(gel.BodyId));
                world.Step(Dt);
                var r = VoxelContact.Resolve(plate, sp, gel, sg, blowBehindA: behind);
                (removed, spent) = (removed + r.RemovedB.Count, spent + r.EnergySpent);
            }

            var (a, b) = (world.GetState(plate.BodyId), world.GetState(gel.BodyId));
            return (removed, spent, a.Position, a.LinearVelocity, b.LinearVelocity, b.AngularVelocity);
        }
        finally
        {
            VoxelContact.ReferencePath = saved;
        }
    }

    /// <summary>向きの分かっている刃: 板の幅（Y）の、打つ側（−Y）だけが刃。</summary>
    private static readonly EdgeSection Facing = Wedge with { CutAxis = 1, CutSign = -1 };

    private const float Slant = MathF.PI / 5f;

    [TestMethod]
    public void AMaterialWeakOnlyToAnEdge_IsCutMoreByTheEdge_AndIsTheSameToAFaceWithoutOne()
    {
        // 髪: 毛の束の間を刃は分けて入るが、拳や棒には皮膚と同じに支える。
        var (skin, hair) = (Struck(1f, edgeOn: true, edge: Facing), Struck(1f, edgeOn: true, edge: Facing, block: Strands));
        Assert.IsGreaterThan(skin.Removed, hair.Removed, "the edge parts the strands");
        foreach (var edgeOn in new[] { true, false })
        {
            Assert.AreEqual(Struck(4f, edgeOn, edge: null), Struck(4f, edgeOn, edge: null, block: Strands), "a body without an edge feels no difference");
        }
    }

    [TestMethod]
    public void AnEdgeLedIntoASlantedFace_CutsMoreThanTheFaceWouldLetItIn_ButItsBackAndItsFlatDoNot()
    {
        var plain = Struck(4f, edgeOn: true, edge: Wedge, slant: Slant);
        var led = Struck(4f, edgeOn: true, edge: Facing, slant: Slant);
        var back = Struck(4f, edgeOn: true, edge: Wedge with { CutAxis = 1, CutSign = 1 }, slant: Slant);
        Assert.IsGreaterThan(plain.Removed, led.Removed, "the slant of the face does not turn a true edge aside");
        Assert.AreEqual(plain, back, "the back of the blade is a face like any other");
        foreach (var speed in new[] { 8f, 20f })
        {
            Assert.AreEqual(After(Wedge, speed, Slant, MathF.PI / 2f, Gel, 0f, reference: false), After(Facing with { CutSign = 1 }, speed, Slant, MathF.PI / 2f, Gel, 0f, reference: false), "nor does the flat cut");
        }
    }

    [TestMethod]
    public void ACut_NeverSpendsOrLeavesMoreEnergyThanTheBladeBrought()
    {
        foreach (var (speed, slant) in new[] { (4f, 0f), (4f, Slant), (8f, Slant), (12f, -Slant) })
        {
            using var world = World();
            var gel = Box(world, Gel, new Vector3(0.03f), 0.005f, new Vector3(0f, 0f, slant == 0f ? 0f : -0.012f * MathF.Sign(slant)), Quaternion.CreateFromAxisAngle(Vector3.UnitX, slant));
            var plate = Plate(world, edgeOn: true, speed);
            plate.Edge = Facing;
            var brought = 0.5f * world.GetState(plate.BodyId).LinearVelocity.LengthSquared() * world.GetMass(plate.BodyId);
            var (_, removed, results) = Run(world, plate, gel);
            Assert.IsGreaterThan(0, removed);
            var left = Spin(world, plate) + Spin(world, gel) + (0.5f * ((world.GetState(plate.BodyId).LinearVelocity.LengthSquared() * world.GetMass(plate.BodyId)) + (world.GetState(gel.BodyId).LinearVelocity.LengthSquared() * world.GetMass(gel.BodyId))));
            Assert.IsLessThanOrEqualTo(brought * 1.02f, left + results.Sum(r => r.EnergySpent), $"{speed} m/s, slant {slant}: brought {brought} J, left {left} J");
        }

    }

    [TestMethod]
    public void ALedEdge_GivesTheSameAnswerOnTheKernelAndTheReferencePath()
    {
        // 正しい刃筋・斜めの面・傾いた刃（平に近い物まで）、片刃と両刃、薄い所だけの刃、後ろの質量つき。
        foreach (var edge in new[] { Facing, Wedge with { CutAxis = 1 }, Facing with { ThinPartsOnly = true } })
        {
            foreach (var (slant, tilt, behind) in new[] { (0f, 0f, 0f), (Slant, 0f, 0f), (-Slant, 0.35f, 3f), (Slant, 1.4f, 0f), (0f, 1.5f, 3f) })
            {
                foreach (var block in new[] { Gel, Strands })
                {
                    Assert.AreEqual(After(edge, 6f, slant, tilt, block, behind, reference: true), After(edge, 6f, slant, tilt, block, behind, reference: false), $"slant {slant}, tilt {tilt}, behind {behind}, block {block}");
                }
            }
        }
    }

    [TestMethod]
    public void WhatAnEdgeLeads_IsOneWhenItComesInTrue_AndNothingForTheFlatOrTheBack()
    {
        Assert.AreEqual(1f, EdgeSection.Lead(-1f, -1));
        Assert.AreEqual(0f, EdgeSection.Lead(1f, -1), "the back of a single-edged blade");
        Assert.AreEqual(1f, EdgeSection.Lead(1f, 0), "either side of a double-edged one");
        Assert.AreEqual(0f, EdgeSection.Lead(0f, 0), "across the flat, or along the blade");
        var (into, face, way) = EdgeSection.Resisted(1f, approach: 5f, edgeSpeed: 10f, alignment: 0.5f);
        Assert.AreEqual((10f, 0f, 1f), (into, face, way), "a true edge meets the whole speed, however the face slants");
        (into, face, way) = EdgeSection.Resisted(0f, approach: 5f, edgeSpeed: 0f, alignment: 0.5f);
        Assert.AreEqual((5f, 1f, 0f), (into, face, way), "the flat meets the ordinary face");
    }
}

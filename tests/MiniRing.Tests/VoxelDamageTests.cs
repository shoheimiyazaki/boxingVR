using System.Numerics;
using Aigis.Foundation.Voxels;
using Aigis.Physics;
using Aigis.Physics.Voxels;
using Aigis.Render;
using Aigis.Render.Voxels;
using MiniRing.Audio;
using MiniRing.Voxels;

namespace MiniRing.Tests;

/// <summary>
/// ボクセルの体: エンジン（格子・削る・骨の断裂・切り離し・剛体の形の変更・破片）と、
/// ゲーム（肉が削れると弱る・骨が断たれると落ちる・臓器が壊れると死ぬ）。
/// </summary>
[TestClass]
[TestCategory("L1")]
[TestCategory("slow")]
public sealed class VoxelDamageTests
{
    private const byte Flesh = 1;
    private const byte Bone = 2;

    private static readonly VoxelPalette Palette = new(
    [
        new VoxelMaterial("empty", VoxelTissue.Empty, 1f, false, Vector4.Zero, Vector4.Zero),
        new VoxelMaterial("flesh", VoxelTissue.Flesh, 1f, false, Vector4.One, Vector4.One),
        new VoxelMaterial("bone", VoxelTissue.Bone, 8f, false, Vector4.One, Vector4.One),
    ]);

    /// <summary>X に沿った 10 × 4 × 4 の棒（1cm 角）。芯の 2 × 2 が骨、<paramref name="gapAt"/> の断面だけ骨が無い。</summary>
    private static VoxelGrid Rod(int gapAt = -1) => new(Palette, new Vector3(0.05f, 0.02f, 0.02f), (10, 4, 4), (p, n) =>
    {
        var x = (int)MathF.Floor((p.X + 0.05f) / 0.01f);
        return MathF.Abs(n.Y) < 0.5f && MathF.Abs(n.Z) < 0.5f && x != gapAt ? Bone : Flesh;
    });

    // ── エンジン: 格子 ──

    [TestMethod]
    public void Grid_FillsItsBoxExactly_AndCountsEachMaterial()
    {
        var grid = Rod();

        Assert.AreEqual(new Vector3(0.01f), grid.CellSize);
        Assert.AreEqual(40, grid.Initial(Bone), "a 2 x 2 core along 10 cells");
        Assert.AreEqual(120, grid.Initial(Flesh));
        Assert.AreEqual(160, grid.FilledCount);
        Assert.AreEqual(1f, grid.Fraction(VoxelTissue.Flesh));
        Assert.IsTrue(grid.IsOriginalSurface(0, 0, 0));
        Assert.IsFalse(grid.IsOriginalSurface(4, 1, 1), "the core is not skin");
    }

    [TestMethod]
    public void Carve_DigsFromTheSurfaceIn_AndBoneStopsAWeakBlow()
    {
        var grid = Rod();
        var removed = new List<RemovedVoxel>();

        // 上から下へ（−Y）の弱い 1 発: 表面の肉だけが削れ、骨の手前で止まる。
        grid.Carve(new Vector3(0f, 0.02f, 0f), -Vector3.UnitY, 4f, removed);

        Assert.HasCount(4, removed);
        Assert.IsTrue(removed.All(r => r.Material == Flesh), "a light blow does not reach the bone");
        Assert.IsTrue(removed[0].WasSurface, "the skin goes first");
        Assert.AreEqual(40, grid.Remaining(Bone));
        Assert.AreEqual(116, grid.Remaining(Flesh));
    }

    [TestMethod]
    public void Carve_BoneGivesWayOnlyAfterEnoughBlows_AndTheWoundIsStained()
    {
        var grid = Rod();
        var removed = new List<RemovedVoxel>();
        for (var i = 0; i < 6; i++)
        {
            grid.Carve(new Vector3(0.005f, 0.02f, 0f), -Vector3.UnitY, 6f, removed);
        }

        Assert.IsGreaterThan(0, removed.Count(r => r.Material == Bone), "repeated blows break into the bone");
        Assert.IsGreaterThan(0f, grid.Stain(8, 3, 2), "the skin next to the wound is bloodied");
        Assert.IsLessThan(grid.Stain(8, 3, 2), grid.Stain(0, 0, 3), "the stain fades with distance from the wound");
    }

    [TestMethod]
    public void BoneBreak_IsFound_AndTheFarSideSplitsOff()
    {
        var grid = Rod(gapAt: 4);

        Assert.AreEqual(4, grid.FindBoneBreak(axis: 0, fromHigh: false));
        Assert.IsNull(Rod().FindBoneBreak(axis: 0, fromHigh: false), "a whole bone has no break");

        var split = grid.Split(axis: 0, slice: 4, takeHigh: true);

        Assert.IsNotNull(split);
        var (piece, offset) = split.Value;
        Assert.AreEqual((5, 4, 4), piece.Dimensions, "slices 5..9 move");
        Assert.AreEqual(0.025f, offset.X, 1e-6f, "the piece's centre sits halfway along the moved slices");
        Assert.AreEqual(80, piece.FilledCount);
        Assert.AreEqual(80, grid.FilledCount, "slices 0..4 stay");
        var bounds = grid.OccupiedBounds()!.Value;
        Assert.AreEqual(-0.025f, bounds.Center.X, 1e-6f, "what is left is the near half");
    }

    // ── エンジン: 剛体 ──

    [TestMethod]
    public void Reshape_KeepsTheBodyAndItsJoint_WithANewColliderAndMass()
    {
        using var world = new PhysicsWorld(gravity: Vector3.Zero);
        var a = world.AddDynamicBox(Vector3.Zero, new Vector3(0.05f, 0.02f, 0.02f), 1f);
        var b = world.AddDynamicBox(new Vector3(0.1f, 0f, 0f), new Vector3(0.05f, 0.02f, 0.02f), 1f);
        var joint = world.AddBallSocket(a, b, new Vector3(0.05f, 0f, 0f), new Vector3(-0.05f, 0f, 0f));

        world.ReshapeDynamicBox(a, new Vector3(-0.025f, 0f, 0f), new Vector3(0.025f, 0.02f, 0.02f), 0.5f);
        world.ApplyLinearImpulse(b, new Vector3(0f, 0.2f, 0f));
        world.Step(120, 1f / 120f);

        Assert.AreEqual(0.5f, world.GetMass(a));
        Assert.IsTrue(world.HasConstraint(joint));
        var anchors = world.GetJointAnchors(joint)!.Value;
        Assert.IsLessThan(0.005f, Vector3.Distance(anchors.AnchorA, anchors.AnchorB), "the joint still holds after the reshape");
        Assert.IsTrue(float.IsFinite(world.GetState(a).Position.X));
    }

    [TestMethod]
    public void Chips_SplashOutOfTheStruckFace_NeverThroughTheBody_SweptAlongAGlancingBlow()
    {
        List<VoxelChip> Hit(Vector3 point, Vector3 blow, float energy = 12f)
        {
            using var world = new PhysicsWorld(gravity: Vector3.Zero);
            var id = world.AddDynamicBox(Vector3.Zero, new Vector3(0.05f, 0.02f, 0.02f), 1.6f);
            var body = new VoxelBody(world, id, Rod());
            var random = new Random(1);
            var chips = new List<VoxelChip>();
            body.Impact(point, blow, energy, chipSpeed: 2f, () => (2f * random.NextSingle()) - 1f, chips, spread: 0.3f);
            return chips;
        }

        // 上の面を真上から（拳の中心は面の 1cm 上）: 拳の周りに開いて上へ跳ね、下（体の向こう側）へは抜けない。
        var straight = Hit(new Vector3(0f, 0.03f, 0f), -Vector3.UnitY, energy: 30f);
        Assert.IsGreaterThan(5, straight.Count);
        Assert.IsTrue(straight.All(c => c.Velocity.Y > 0.2f), "out of the struck face, back toward the puncher");
        Assert.IsTrue(straight.Any(c => c.Velocity.X > 0.3f) && straight.Any(c => c.Velocity.X < -0.3f), "fanned around the fist");
        Assert.IsTrue(straight.All(c => c.Velocity.Length() is > 1.4f and < 2.6f), "at about the chip speed");

        // 上から斜めに打ち下ろす（+X へかすめる）: やはり上へ跳ね、しぶきは拳の向き（+X）へ流される。
        var glancing = Hit(new Vector3(-0.02f, 0.02f, 0f), new Vector3(1f, -1f, 0f));
        Assert.IsGreaterThan(5, glancing.Count);
        Assert.IsTrue(glancing.All(c => c.Velocity.Y > 0f), "never through the body");
        Assert.IsGreaterThan(0.4f, glancing.Average(c => c.Velocity.X), "swept along the glancing blow");
        Assert.IsLessThan(0.3f, Math.Abs(straight.Average(c => c.Velocity.X)), "a straight blow sweeps no way in particular");
    }

    /// <summary>
    /// 削れたセルは、面で接した同じ組織どうしの塊で剥がれる（<see cref="VoxelClumps"/>、2026-11-25「なるべく塊で」）。一様な肉のくぼみは 1 つの塊、
    /// 骨の層をまたぐくぼみは肉の塊と骨の塊に分かれる（組織の境で切れる）。どのセルも 1 度だけ飛ぶ。
    /// </summary>
    [TestMethod]
    public void ACarve_LeavesInClumpsOfOneTissue_SplitWhereTheTissueChanges()
    {
        (List<VoxelChip> Chips, List<VoxelChunk> Chunks, int Carved) Hit(float energy, Func<Vector3, Vector3, byte> fill)
        {
            using var world = new PhysicsWorld(gravity: Vector3.Zero);
            var id = world.AddDynamicBox(Vector3.Zero, new Vector3(0.05f), 2f);
            var body = new VoxelBody(world, id, new VoxelGrid(Palette, new Vector3(0.05f), (10, 10, 10), fill));
            var random = new Random(4);
            var chips = new List<VoxelChip>();
            var chunks = new List<VoxelChunk>();
            var carved = body.Impact(new Vector3(0f, 0.08f, 0f), -Vector3.UnitY, energy, chipSpeed: 2f, () => (2f * random.NextSingle()) - 1f, chips, chunks: chunks);
            return (chips, chunks, carved);
        }

        var flesh = Hit(120f, (_, _) => Flesh);
        Assert.AreEqual(flesh.Carved, flesh.Chips.Count + flesh.Chunks.Sum(c => c.Cells.Count), "every carved cell leaves once");
        Assert.HasCount(1, flesh.Chunks, "one crater of flesh is one clump");
        Assert.IsGreaterThan(0.8f * flesh.Carved, flesh.Chunks[0].Cells.Count, "most of it whole");

        // 上から 3 層目より下が骨: くぼみが骨まで届くと、肉の塊と骨の塊は別々に剥がれる。
        var layered = Hit(400f, (_, n) => n.Y < 0.4f ? Bone : Flesh);
        Assert.AreEqual(layered.Carved, layered.Chips.Count + layered.Chunks.Sum(c => c.Cells.Count));
        Assert.IsTrue(layered.Chunks.Any(c => c.Cells.All(x => x.Material == Bone)) || layered.Chips.Any(c => c.Material == Bone), "the blow reached the bone");
        Assert.IsTrue(layered.Chunks.All(c => c.Cells.All(x => x.Material == c.Cells[0].Material)), "no clump mixes flesh and bone");
    }

    [TestMethod]
    public void AHeavyBlow_TearsOffChunksWhole_WithTheirTornFacesMarked()
    {
        (List<VoxelChip> Chips, List<VoxelChunk> Chunks, int Carved) Hit(float energy)
        {
            using var world = new PhysicsWorld(gravity: Vector3.Zero);
            var id = world.AddDynamicBox(Vector3.Zero, new Vector3(0.05f), 2f);
            var block = new VoxelGrid(Palette, new Vector3(0.05f), (10, 10, 10), (_, _) => Flesh);
            var body = new VoxelBody(world, id, block);
            var random = new Random(4);
            var chips = new List<VoxelChip>();
            var chunks = new List<VoxelChunk>();
            var carved = body.Impact(new Vector3(0f, 0.08f, 0f), -Vector3.UnitY, energy, chipSpeed: 2f, () => (2f * random.NextSingle()) - 1f, chips, chunks: chunks);
            return (chips, chunks, carved);
        }

        var heavy = Hit(120f);
        Assert.IsNotEmpty(heavy.Chunks);
        Assert.AreEqual(heavy.Carved, heavy.Chips.Count + heavy.Chunks.Sum(c => c.Cells.Count), "every carved cell leaves once");
        foreach (var chunk in heavy.Chunks)
        {
            Assert.IsGreaterThanOrEqualTo(2, chunk.Cells.Count);
            // 1 つにつながった塊（隣り合う面でたどれる）。
            var cells = chunk.Cells.Select(c => Vector3.Round(c.Offset / 0.01f * 2f)).ToList();
            var reached = new HashSet<Vector3> { cells[0] };
            var frontier = new Queue<Vector3>(reached);
            while (frontier.Count > 0)
            {
                var at = frontier.Dequeue();
                foreach (var next in cells.Where(c => Vector3.DistanceSquared(c, at) is > 3.9f and < 4.1f && reached.Add(c)))
                {
                    frontier.Enqueue(next);
                }
            }

            Assert.HasCount(cells.Count, reached, "one connected clump");
            Assert.IsTrue(chunk.Cells.Any(c => c.TornFaces != 0), "it was torn off something: those faces glow");
            Assert.IsTrue(chunk.Cells.Any(c => c.WasSurface && (c.TornFaces & 0b100) == 0), "its outer skin (+Y, the struck face) is not a torn face");
            Assert.IsGreaterThan(0f, chunk.Velocity.Y, "it splashes out of the struck face too");
        }
    }

    [TestMethod]
    public void Impact_ReportsTheFacesItLaidBare_OnWhatIsLeftOfTheBody()
    {
        using var world = new PhysicsWorld(gravity: Vector3.Zero);
        var id = world.AddDynamicBox(Vector3.Zero, new Vector3(0.05f), 2f);
        var block = new VoxelGrid(Palette, new Vector3(0.05f), (10, 10, 10), (_, _) => Flesh);
        var body = new VoxelBody(world, id, block);
        var random = new Random(4);
        var cut = new List<VoxelCutFace>();
        body.Impact(new Vector3(0f, 0.08f, 0f), -Vector3.UnitY, 60f, chipSpeed: 2f, () => (2f * random.NextSingle()) - 1f, [], cutFaces: cut);

        Assert.IsNotEmpty(cut);
        (int X, int Y, int Z)[] steps = [(1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1)];
        foreach (var face in cut)
        {
            Assert.AreNotEqual(0, block.At(face.X, face.Y, face.Z), "on a cell still on the body");
            var (dx, dy, dz) = steps[face.Face];
            Assert.AreEqual(0, block.At(face.X + dx, face.Y + dy, face.Z + dz), "looking into the crater");
        }

        Assert.AreEqual(cut.Count, cut.Distinct().Count(), "each face once");
        Assert.IsTrue(cut.Any(f => f.Face == 2), "the crater's floor looks up, back out of the struck face");
    }

    [TestMethod]
    public void TheCrater_GlowsWhiteHotOnTheBody_ThenCoolsAway()
    {
        using var game = new BoxingGame(seed: 3);
        for (var i = 0; i < 50; i++)
        {
            game.Step(default, 1f / 60f);
        }

        var cpu = game.Cpu;
        var chest = game.World.GetState(cpu.Parts.Chest);
        var forward = Vector3.Normalize(Vector3.Transform(Vector3.UnitZ, chest.Orientation) with { Y = 0f });
        var fist = chest.Position + (forward * (cpu.HalfExtentsOf(cpu.Parts.Chest).Z + 0.05634f));
        game.Strike(cpu, cpu.Parts.Chest, fist, -forward * 6.714f, 28f, game.Player);
        Assert.IsGreaterThan(0, game.Wounds.Count, "the crater's faces glow");

        game.Step(default, 1f / 60f);
        var glowing = new List<PrimitiveInstance>();
        game.Wounds.WriteInstances(glowing);
        Assert.IsNotEmpty(glowing);
        Assert.IsTrue(glowing.All(g => g.Material == MaterialKind.Emissive && g.Color.X > 1f && g.Color.Z > 0.7f * g.Color.X), "white hot at first");

        var halos = new List<ParticleInstance>();
        game.Wounds.WriteHalos(halos);
        Assert.IsNotEmpty(halos, "a halo of light around the crater while hot");

        for (var i = 0; i < 50; i++)
        {
            game.Step(default, 1f / 60f);
        }

        Assert.IsGreaterThan(0, game.Wounds.Count, "still glowing after 0.84 s");

        game.Wounds.Step(WoundGlow.HeatSeconds); // 1.5 秒も試合を回すと次の打撃で新しい穴ができるので、傷の時計だけ進める

        Assert.AreEqual(0, game.Wounds.Count, $"cooled after {WoundGlow.HeatSeconds} s");
    }

    [TestMethod]
    public void AHotChunk_GlowsOnlyOnItsTornFaces_TumblesAsOne_AndRestsOnItsLowestCube()
    {
        var debris = new VoxelDebris(capacity: 1, groundY: 0f);
        var skin = new Vector4(0.8f, 0.6f, 0.5f, 1f);
        DebrisCell[] cells = [new(new Vector3(-0.005f, 0f, 0f), skin, 0b000010), new(new Vector3(0.005f, 0f, 0f), skin, 0)];
        debris.SpawnChunk(new Vector3(0f, 0.3f, 0f), Vector3.Zero, Quaternion.Identity, new Vector3(0.01f), cells, new Vector3(0f, 0f, 3f), heat: 0.3f, hotColor: Vector4.One);
        debris.Step(1f / 60f);

        var instances = new List<PrimitiveInstance>();
        debris.WriteInstances(instances);
        Assert.AreEqual(2, instances.Count(i => i.Material == MaterialKind.Standard), "its cubes keep their own colours");
        Assert.AreEqual(1, instances.Count(i => i.Material == MaterialKind.Emissive), "one torn face, one glowing plate");
        var trails = new List<ParticleInstance>();
        debris.WriteTrails(trails);
        Assert.IsEmpty(trails, "a chunk draws no streak");

        for (var i = 0; i < 150; i++)
        {
            debris.Step(1f / 60f);
        }

        instances.Clear();
        debris.WriteInstances(instances);
        Assert.IsTrue(instances.All(i => i.Material == MaterialKind.Standard), "cooled: nothing glows");
        Assert.IsGreaterThanOrEqualTo(-1e-4f, instances.Min(i => i.Model.Translation.Y - (0.5f * new Vector3(i.Model.M11, i.Model.M12, i.Model.M13).Length())), "no cube sinks into the floor (it shrinks as it fades)");
        Assert.AreEqual(1, debris.Count, "one piece of the capacity");
    }

    [TestMethod]
    public void HotChips_GlowAndDrawAShortStreakBehindThem_ThenCoolToTheirOwnColor()
    {
        var debris = new VoxelDebris(capacity: 2) { Gravity = 0f };
        var skin = new Vector4(0.8f, 0.6f, 0.5f, 1f);
        var hot = new Vector4(1f, 0.8f, 0.6f, 1f);
        debris.Spawn(new Vector3(0f, 1f, 0f), new Vector3(1f, 0f, 0f), Quaternion.Identity, new Vector3(0.01f), Vector3.Zero, skin, heat: 0.25f, hotColor: hot);
        debris.Spawn(new Vector3(0f, 1f, 1f), new Vector3(1f, 0f, 0f), Quaternion.Identity, new Vector3(0.01f), Vector3.Zero, skin);
        debris.Step(1f / 60f);

        var cubes = new List<PrimitiveInstance>();
        var trails = new List<ParticleInstance>();
        debris.WriteInstances(cubes);
        debris.WriteTrails(trails);
        Assert.AreEqual(MaterialKind.Emissive, cubes[0].Material, "just broken off: it glows");
        Assert.IsGreaterThan(skin.X, cubes[0].Color.X, "brighter than its own colour");
        Assert.AreEqual(MaterialKind.Standard, cubes[1].Material, "a piece without heat never glows");
        Assert.IsNotEmpty(trails);
        Assert.IsTrue(trails.All(t => t.Blend == ParticleBlend.Additive && t.Position.Z < 0.5f), "only the hot piece streaks");
        Assert.IsTrue(trails.All(t => t.Position.X <= cubes[0].Model.Translation.X + 1e-4f), "behind it, back along its flight");
        var length = cubes[0].Model.Translation.X - trails.Min(t => t.Position.X);
        Assert.IsTrue(length is > 0.14f and < 0.2f, $"about 10 frames of its flight at 1 m/s ({length} m)");

        for (var i = 0; i < 16; i++)
        {
            debris.Step(1f / 60f);
        }

        cubes.Clear();
        trails.Clear();
        debris.WriteInstances(cubes);
        debris.WriteTrails(trails);
        Assert.AreEqual(MaterialKind.Standard, cubes[0].Material, "cooled");
        Assert.AreEqual(skin, cubes[0].Color);
        Assert.IsEmpty(trails);
    }

    [TestMethod]
    public void TheImpactGlow_IsSeeThroughSoftLight_NeverSolidShapes_AndAHeavyBlowAddsARing()
    {
        var random = new Random(2);
        float Jitter() => (2f * random.NextSingle()) - 1f;
        var light = new ImpactEffects();
        light.Spawn(Vector3.Zero, Vector3.UnitZ, 0.1f, Vector4.One, Jitter);
        var heavy = new ImpactEffects();
        heavy.Spawn(Vector3.Zero, Vector3.UnitZ, 0.9f, Vector4.One, Jitter);
        light.Step(0.05035f);
        heavy.Step(0.05035f);
        var lightShapes = new List<ParticleInstance>();
        var heavyShapes = new List<ParticleInstance>();
        light.WriteParticles(lightShapes);
        heavy.WriteParticles(heavyShapes);

        // 不透明な立方体（飛び散るボクセル）と見間違えない: どれも柔らかい半透明の粒で、後ろが透ける。
        Assert.IsTrue(lightShapes.Concat(heavyShapes).All(p => p.Color.W is > 0f and <= ImpactEffects.MaxAlpha), "see-through");
        Assert.IsTrue(heavyShapes.Any(p => p.Blend == ParticleBlend.Additive), "light adds to what is behind it");
        Assert.IsTrue(heavyShapes.Any(p => p.Blend == ParticleBlend.Alpha), "a heavy blow pushes out a puff of air");
        Assert.IsGreaterThan(lightShapes.Count + 20, heavyShapes.Count, "the heavy blow's ring");

        for (var i = 0; i < 76; i++)
        {
            heavy.Step(1f / 60f);
        }

        Assert.AreEqual(0, heavy.Count, "gone in under 1.3 s");
    }

    [TestMethod]
    public void AHarderBlow_ReadsStronger()
    {
        Assert.AreEqual(0f, BoxingGame.HitStrength(2f));
        Assert.IsLessThan(BoxingGame.HitStrength(15f), BoxingGame.HitStrength(6f));
        Assert.IsLessThan(BoxingGame.HitStrength(30f), BoxingGame.HitStrength(15f));
        Assert.AreEqual(1f, BoxingGame.HitStrength(60f));
    }

    [TestMethod]
    public void Sever_BreaksOffTheFarPiece_AsANewBody_WithItsShareOfTheMass()
    {
        using var world = new PhysicsWorld(gravity: Vector3.Zero);
        var id = world.AddDynamicBox(Vector3.Zero, new Vector3(0.05f, 0.02f, 0.02f), 1.6f);
        world.SetLinearVelocity(id, new Vector3(0f, 0f, 1f));
        var body = new VoxelBody(world, id, Rod(gapAt: 4));

        var fragment = body.Sever(axis: 0, distalHigh: true);

        Assert.IsNotNull(fragment);
        Assert.AreNotEqual(id, fragment.BodyId);
        Assert.AreEqual(0.025f, world.GetState(fragment.BodyId).Position.X, 1e-5f, "the piece stays where its cells were");
        Assert.AreEqual(0.8f, world.GetMass(fragment.BodyId), 1e-4f, "half the cells, half the mass");
        Assert.AreEqual(0.8f, world.GetMass(id), 1e-4f);
        Assert.AreEqual(1f, world.GetState(fragment.BodyId).LinearVelocity.Z, 1e-5f, "it flies on with the body");
        Assert.IsNull(body.Sever(axis: 0, distalHigh: true), "nothing more to break");
    }

    [TestMethod]
    public void AHotChip_CoolsLikeHotMetal_WhiteThenYellowThenRedThenItsOwnColor()
    {
        var skin = new Vector4(0.8f, 0.6f, 0.5f, 1f);
        Vector4 At(float cooling) => VoxelDebris.HeatColor(Vector4.One, skin, cooling);

        var white = At(0.02f);
        Assert.IsTrue(white.Y > 0.9f * white.X && white.Z > 0.8f * white.X && white.X > 1f, $"white hot, brighter than white ({white})");
        var yellow = At(0.2f);
        Assert.IsTrue(yellow.Y > 0.6f * yellow.X && yellow.Z < 0.25f * yellow.X, $"yellow ({yellow})");
        var red = At(0.5f);
        Assert.IsTrue(red.Y < 0.2f * red.X && red.Z < 0.1f * red.X, $"red ({red})");
        var cold = At(1f);
        Assert.AreEqual(skin.Y / skin.X, cold.Y / cold.X, 1e-4f, "its own colour at the end");
        Assert.IsLessThan(skin.X, cold.X, "and no longer brighter than it");

        // 飛んでいる間に変わる: 0.5 秒で冷める欠片は、離れて 0.25 秒後には赤い。
        var debris = new VoxelDebris(capacity: 1) { Gravity = 0f };
        debris.Spawn(new Vector3(0f, 1f, 0f), new Vector3(1f, 0f, 0f), Quaternion.Identity, new Vector3(0.01f), Vector3.Zero, skin, heat: 0.5f);
        for (var i = 0; i < 15; i++)
        {
            debris.Step(1f / 60f);
        }

        var cubes = new List<PrimitiveInstance>();
        debris.WriteInstances(cubes);
        Assert.IsTrue(cubes[0].Color.Y < 0.5f * cubes[0].Color.X, $"orange-red in flight ({cubes[0].Color})");
    }

    [TestMethod]
    public void Debris_FallsBouncesAndRests_ThenFadesAway()
    {
        var debris = new VoxelDebris(capacity: 4, groundY: 0f) { LifeSeconds = 2f };
        debris.Spawn(new Vector3(0f, 0.5f, 0f), new Vector3(0.3f, 1f, 0f), Quaternion.Identity, new Vector3(0.01f), new Vector3(0f, 0f, 10f), Vector4.One);
        for (var i = 0; i < 90; i++)
        {
            debris.Step(1f / 60f);
        }

        var instances = new List<PrimitiveInstance>();
        debris.WriteInstances(instances);
        Assert.HasCount(1, instances);
        Assert.AreEqual(0.005f * 0.75f, instances[0].Model.Translation.Y, 5e-4f, "resting on the floor (shrinking away: 3/4 size at 1.5 s of 2)");

        for (var i = 0; i < 40; i++)
        {
            debris.Step(1f / 60f);
        }

        Assert.AreEqual(0, debris.Count, "gone after its life");
    }

    [TestMethod]
    public void Volume_IsTheGridAsA3DTexture_FilledOpaqueAndEmptyClear_AndFollowsChanges()
    {
        var grid = Rod();
        var volume = VoxelVolume.For(grid);
        int Opaque() => Enumerable.Range(0, volume.CellCount).Count(i => volume.Rgba[(4 * i) + 3] == 255);

        Assert.AreEqual((10, 4, 4), (volume.Width, volume.Height, volume.Depth));
        Assert.AreEqual(160, Opaque());
        var revision = volume.Revision;
        volume.Sync(grid);
        Assert.AreEqual(revision, volume.Revision, "an unchanged grid is not copied again");

        grid.Carve(new Vector3(0f, 0.02f, 0f), -Vector3.UnitY, 4f, []);
        volume.Sync(grid);

        Assert.AreEqual(revision + 1, volume.Revision, "a carved grid is a new revision to upload");
        Assert.AreEqual(156, Opaque(), "carved cells are clear: the GPU puts a face where they meet filled ones");
        var corner = Vector3.Transform(Vector3.Zero, VoxelVolume.CellToWorld(grid, Matrix4x4.CreateTranslation(1f, 2f, 3f)));
        Assert.AreEqual(new Vector3(0.95f, 1.98f, 2.98f), corner, "cell (0,0,0)'s corner is the box's corner");
    }

    // ── ゲーム ──

    [TestMethod]
    public void BlowsToTheForearm_CutItOff_AndTheGloveFallsWithIt()
    {
        // 2 人とも打たない（構えて立つだけ）: 確かめるのは台本で打った左の前腕が切れることで、ボットどうしの打ち合いではない（2026-11-26 まで既定のボットが
        // 打ち合っていて、足の運びを変えた版では最後の 1.7 秒の打ち合いで右の前腕まで切れた: docs/arena/foot_snag.md）。
        using var game = new BoxingGame(seed: 2, corners: new BoxingCorners("still", _ => new StandGuard(), _ => new StandGuard()));
        var cpu = game.Cpu;
        var forearm = cpu.ForearmId(Hand.Left);
        StrikeUntil(game, cpu, forearm, () => cpu.ArmSevered(Hand.Left), damage: 20f);

        Assert.IsTrue(cpu.ArmSevered(Hand.Left));
        Assert.AreNotEqual(forearm, cpu.GloveBody(Hand.Left), "the glove is on the piece that came off");
        Assert.HasCount(1, cpu.Voxels!.Fragments);
        Assert.AreEqual(0f, cpu.ArmStrength(Hand.Left));
        var glove = cpu.GloveCenter(Hand.Left).Y;
        for (var i = 0; i < 101; i++)
        {
            game.Step(default, 1f / 60f);
        }

        Assert.IsLessThan(glove - 0.1408f, cpu.GloveCenter(Hand.Left).Y, "the cut-off hand drops");
        Assert.IsFalse(cpu.ArmSevered(Hand.Right));
    }

    [TestMethod]
    public void TheCutOffPiece_IsTheFarSide_WithTheGlove()
    {
        using var game = new BoxingGame(seed: 2);
        var cpu = game.Cpu;
        var forearm = cpu.ForearmId(Hand.Right);
        StrikeUntil(game, cpu, forearm, () => cpu.ArmSevered(Hand.Right), damage: 20f);

        var glove = cpu.GloveCenter(Hand.Right);
        var piece = game.World.GetState(cpu.GloveBody(Hand.Right)).Position;
        var stub = game.World.GetState(forearm).Position;
        Assert.IsLessThan(Vector3.Distance(stub, glove), Vector3.Distance(piece, glove), "the piece that fell is the hand end");
    }

    [TestMethod]
    public void ACutOffArm_CannotGrab_AndItsLooseForearmIsNoLongerPartOfTheBody()
    {
        using var game = new BoxingGame(seed: 2);
        var player = game.Player;
        StrikeUntil(game, player, player.Parts.RightUpperArm, () => player.ArmSevered(Hand.Left), damage: 20f);

        Assert.IsFalse(player.Owns(player.ForearmId(Hand.Left)), "the forearm hangs from the cut-off piece now");
        Assert.IsTrue(player.Owns(player.Parts.RightUpperArm), "the stub stays on the body");
        var reach = player.ArmReach;
        for (var i = 0; i < 151; i++)
        {
            game.Step(new BoxingInput(new FighterCommand(Vector3.Zero, Vector3.UnitZ,
                new HandCommand(new Vector3(0f, 0f, reach), Grip: true), new HandCommand(new Vector3(0f, 0f, 0.5f * reach), false))), 1f / 60f);
        }

        Assert.IsFalse(player.IsHolding(Hand.Left));
    }

    [TestMethod]
    public void PartialFleshLoss_WeakensTheArm_ButDoesNotDisableIt()
    {
        using var game = new BoxingGame(seed: 2);
        var cpu = game.Cpu;
        var upper = cpu.Parts.RightUpperArm; // Hand.Left の上腕（Aigis の Right 側）
        var grid = cpu.Voxels!.PartOf(upper)!.Body.Grid;
        var intactStrength = cpu.ArmStrength(Hand.Left);
        var flesh = Enumerable.Range(0, grid.CellCount)
            .Where(i => grid.Palette[grid.MaterialAt(i)].Tissue == VoxelTissue.Flesh).ToArray();
        Assert.IsNotEmpty(flesh);
        foreach (var i in flesh.Where((_, index) => index % 2 == 0))
        {
            grid.SetCellState(i, (0, 0f, false, 0f));
        }

        Assert.IsTrue(cpu.Owns(upper));
        Assert.IsFalse(cpu.ArmSevered(Hand.Left));
        Assert.IsLessThan(intactStrength, cpu.ArmStrength(Hand.Left));
        Assert.IsGreaterThan(FighterTuning.Default.MinMuscleStrength, cpu.ArmStrength(Hand.Left));
        Assert.AreEqual(1f, cpu.ArmStrength(Hand.Right));
    }

    [TestMethod]
    public void DestroyingTheBrain_Kills_AndEndsTheRound()
    {
        using var game = new BoxingGame(seed: 2);
        var cpu = game.Cpu;
        // 前・後ろ・上から（下からの打撃は首を通る: 顔の層（F2）のあごは首の上に重なり、首の脊髄が先に断たれる）。
        StrikeUntil(game, cpu, cpu.Parts.Head, () => cpu.IsDead, damage: 30f, [Vector3.UnitZ, -Vector3.UnitZ, Vector3.UnitY]);

        Assert.AreEqual("brain", cpu.DeathCause);
        game.Step(default, 1f / 60f);
        Assert.IsTrue(game.RoundOver);
        Assert.AreEqual(1, game.PlayerWins);
        Assert.Contains("BRAIN", game.Message);
    }

    [TestMethod]
    public void ALegCutOff_LeavesTheFighterUp_OnWhatIsLeft()
    {
        // 2026-11-17（PhysicsVersion 39、ユーザーの指定）: 以前は「脚が切れたら立てずに倒れたまま」だった。今は残った脚の長さの高さで
        // 立って（ここでは腿の付け根近くで切れたので骨盤で座って）戦い続ける。くわしくは LegLossTests。
        // 2026-11-17: 既定は近道なし（脚を失った体も支えのモデルを通り、倒れる: LegLossTests.WithoutTheShortcut_*）。これは近道ありの比べもの。
        using var game = new BoxingGame(FighterTuning.Default with { LegLossSupportShortcut = true }, seed: 2);
        var cpu = game.Cpu;
        StrikeUntil(game, cpu, cpu.Parts.LeftThigh, () => cpu.LegSevered, damage: 25f);

        Assert.IsTrue(cpu.CanStand);
        for (var i = 0; i < 806; i++)
        {
            game.Step(default, 1f / 60f);
        }

        Assert.AreEqual(FighterState.Standing, cpu.State, "up again on the stump, not counted out");
        Assert.IsGreaterThan(0f, cpu.LegShortfall);
    }

    [TestMethod]
    public void EveryOrganIsInsideItsPart_AndBonesRunAlongTheLimbs()
    {
        var tuning = FighterTuning.Default;
        var half = tuning.HalfExtents;
        var head = BoxerAnatomy.Build(BodyPartKind.Head, half.Head, tuning.VoxelSize);
        var chest = BoxerAnatomy.Build(BodyPartKind.Chest, half.Chest, tuning.VoxelSize);
        var forearm = BoxerAnatomy.Build(BodyPartKind.Forearm, half.Forearm, tuning.VoxelSize);

        Assert.IsGreaterThan(30, head.Initial(BoxerAnatomy.Brain));
        Assert.IsGreaterThan(10, chest.Initial(BoxerAnatomy.Heart));
        Assert.IsGreaterThan(10, chest.Initial(BoxerAnatomy.Liver));
        Assert.IsNull(forearm.FindBoneBreak(axis: 0, fromHigh: false), "the forearm bone runs its whole length");
        foreach (var grid in new[] { head, chest })
        {
            for (var i = 0; i < grid.CellCount; i++)
            {
                var (x, y, z) = grid.Coordinates(i);
                var material = grid.Palette[grid.At(x, y, z)];
                if (material.Tissue == VoxelTissue.Organ && grid.At(x, y, z) is not (BoxerAnatomy.Eye or BoxerAnatomy.Pupil))
                {
                    Assert.IsFalse(grid.IsOriginalSurface(x, y, z), $"{material.Name} is never on the skin");
                }
            }
        }
    }

    [TestMethod]
    public void Remap_MovesCellsToAnotherMaterial_WithCountsAndToughness()
    {
        var grid = Rod();

        grid.Remap((_, m, surface) => surface ? Bone : m);
        var removed = new List<RemovedVoxel>();
        grid.Carve(new Vector3(0f, 0.02f, 0f), -Vector3.UnitY, 4f, removed);

        // 4 x 4 の断面では外周の 12 個が全部表面（肉はすべて表面にあった）。
        Assert.AreEqual(160, grid.Initial(Bone), "the whole outer layer is bone now, on top of the core");
        Assert.AreEqual(0, grid.Initial(Flesh));
        Assert.IsEmpty(removed, "4 units do not break one bone cell (toughness 8)");
    }

    [TestMethod]
    public void TheBody_IsCoveredInSkin_AndTheEyesAreOrgansThatDoNotKill()
    {
        var tuning = FighterTuning.Default;
        var head = BoxerAnatomy.Build(BodyPartKind.Head, tuning.HalfExtents.Head, tuning.VoxelSize,
            LowPoly.BoxerModel.Build(tuning.HalfExtents, tuning.ModelSubdivisions).Mesh(BodyPartKind.Head));
        var eye = BoxerAnatomy.Palette[BoxerAnatomy.Eye];

        Assert.AreEqual(VoxelTissue.Organ, eye.Tissue);
        Assert.IsFalse(eye.Vital);
        Assert.IsGreaterThan(0, head.Initial(BoxerAnatomy.Eye), "the face has eyes");
        Assert.AreEqual(2, head.Initial(BoxerAnatomy.Pupil), "one black voxel in the white of each eye");
        Assert.IsGreaterThan(0, head.Initial(BoxerAnatomy.Hair), "and hair on top");
        Assert.IsGreaterThan(0, head.Initial(BoxerAnatomy.Skin));
        for (var i = 0; i < head.CellCount; i++)
        {
            var (x, y, z) = head.Coordinates(i);
            if (head.IsOriginalSurface(x, y, z))
            {
                Assert.IsTrue(head.At(x, y, z) is BoxerAnatomy.Skin or BoxerAnatomy.Eye or BoxerAnatomy.Pupil or BoxerAnatomy.Hair, "only skin, hair and eyes show before any damage");
            }
        }
    }

    [TestMethod]
    public void EachVoxelBreaksWithItsOwnGrain_AndTheGrainsFollowEachOther()
    {
        var skin = VoxelBreakSound.Grain(GrainKind.Skin, 1);
        var bone = VoxelBreakSound.Grain(GrainKind.Bone, 1);
        var brain = VoxelBreakSound.Grain(GrainKind.Brain, 1);
        Assert.IsLessThan(bone.Length, skin.Length, "a skin tick is shorter than a bone crack");
        Assert.IsLessThan(brain.Length, bone.Length, "and an organ breaks longest");
        Assert.AreEqual(GrainKind.Organ, VoxelBreakSound.KindOf(BoxerAnatomy.Heart));
        Assert.AreEqual(GrainKind.Eye, VoxelBreakSound.KindOf(BoxerAnatomy.Eye));

        // 3 粒を 0・50・100ms に: それぞれの粒の頭で音が立ち上がる。
        var mix = VoxelBreakSound.Mix([new ShatterGrain(BoxerAnatomy.Bone, 0f), new ShatterGrain(BoxerAnatomy.Bone, 0.05f), new ShatterGrain(BoxerAnatomy.Bone, 0.1f)], seed: 3);
        float Energy(float from, float to) => mix.Skip((int)(from * 44100)).Take((int)((to - from) * 44100)).Sum(v => v * v);
        Assert.IsGreaterThan(Energy(0.035f, 0.049f) * 2f, Energy(0.05f, 0.064f), "the second grain starts at 50 ms");

        var fatal = VoxelBreakSound.Fatal(seed: 7);
        Assert.AreEqual((int)(1.8f * 44100) * 2, fatal.Length);
    }

    [TestMethod]
    public void BreakingVoxels_IsHeard_AndTheKillingBlowIsFatal()
    {
        using var game = new BoxingGame(seed: 2);
        var cpu = game.Cpu;
        var heard = new List<ShatterEvent>();
        var directions = new[] { Vector3.UnitZ, -Vector3.UnitZ, Vector3.UnitY };
        for (var i = 0; i < 200 && !cpu.IsDead; i++)
        {
            game.Step(default, 1f / 60f); // 前の 1 発の事象を消す
            Strike(game, cpu, cpu.Parts.Head, 30f, directions[i % 3]);
            heard.AddRange(game.RecentShatters);
        }

        Assert.IsTrue(cpu.IsDead);
        Assert.IsTrue(heard.Any(e => e.Grains.Any(g => g.Material == BoxerAnatomy.Skin)), "skin breaks first");
        Assert.IsTrue(heard.Any(e => e.Grains.Any(g => g.Material == BoxerAnatomy.Brain)));
        Assert.IsTrue(heard[^1].Fatal, "the blow that killed is the fatal one");
        Assert.AreEqual(1, heard.Count(e => e.Fatal));
        Assert.IsTrue(heard[^1].Grains.Zip(heard[^1].Grains.Skip(1)).All(p => p.Second.Delay >= p.First.Delay - 0.005f), "grains follow one after another");
    }

    [TestMethod]
    public void Debris_ReportsEachHardLanding_WithItsTag_AndNotTheRestingPieces()
    {
        var debris = new VoxelDebris(capacity: 4, groundY: 0f);
        debris.Spawn(new Vector3(0f, 0.5f, 0f), Vector3.Zero, Quaternion.Identity, new Vector3(0.01f), Vector3.Zero, Vector4.One, tag: 7);
        debris.Spawn(new Vector3(0.2f, 0.006f, 0f), Vector3.Zero, Quaternion.Identity, new Vector3(0.01f), Vector3.Zero, Vector4.One, tag: 8);
        var landed = new List<DebrisLanding>();
        for (var i = 0; i < 120; i++)
        {
            debris.Step(1f / 60f, landed);
        }

        Assert.IsNotEmpty(landed, "the falling piece hits the floor");
        Assert.IsTrue(landed.All(l => l.Tag == 7), "the piece that starts at rest on the floor is never heard");
        Assert.IsGreaterThan(2.5f, landed[0].Speed, "a 0.5 m drop lands at about 3 m/s");
        Assert.AreEqual(0.01f, landed[0].Size, 1e-4f);
    }

    [TestMethod]
    public void EveryBreakStyle_SoundsEveryVoxel_AndEveryLanding_ButSparksAreSilent()
    {
        foreach (var style in Enum.GetValues<BreakStyle>())
        {
            foreach (var kind in Enum.GetValues<GrainKind>())
            {
                var grain = VoxelBreakSound.Grain(kind, 1, style);
                Assert.IsGreaterThan(0.01f, grain.Max(MathF.Abs), $"{style} {kind} is audible");
            }

            foreach (var tag in new[] { BoxerAnatomy.Skin, BoxerAnatomy.Bone, VoxelBreakSound.BloodTag, VoxelBreakSound.DustTag })
            {
                Assert.IsNotNull(VoxelBreakSound.Landings([new DebrisLanding(default, 3.357f, 0.01408f, tag)], 1, style), $"{style} landing {tag}");
            }

            Assert.IsNull(VoxelBreakSound.Landings([new DebrisLanding(default, 3.357f, 0.01408f, VoxelBreakSound.SparkTag)], 1, style));
            Assert.AreEqual((int)(1.8f * 44100) * 2, VoxelBreakSound.Fatal(7, style).Length, $"{style} fatal");
        }

        // 既定のガラスでも、臓器と脳は金属の粒。皮膚と骨はガラスのまま。
        CollectionAssert.AreEqual(VoxelBreakSound.Grain(GrainKind.Brain, 3, BreakStyle.Metal), VoxelBreakSound.Grain(GrainKind.Brain, 3, BreakStyle.Glass));
        CollectionAssert.AreEqual(VoxelBreakSound.Grain(GrainKind.Organ, 3, BreakStyle.Metal), VoxelBreakSound.Grain(GrainKind.Organ, 3, BreakStyle.Glass));
        CollectionAssert.AreNotEqual(VoxelBreakSound.Grain(GrainKind.Bone, 3, BreakStyle.Metal), VoxelBreakSound.Grain(GrainKind.Bone, 3, BreakStyle.Glass));

        // 床に落ちる音は小さい: 24 個が一度に強く落ちても、ピークは砕ける音の 1 割ほど。既定のガラスでは肉・骨の落ちる粒は鳴らさない
        // （ユーザー 2026-12-20「木琴のように聞こえる」、BreakGrainSynth.Landing）ので、鳴る砕け方（Crumble）で大きさの順を見る。
        static float Peak(byte[] pcm) => Enumerable.Range(0, pcm.Length / 2).Max(i => Math.Abs((int)BitConverter.ToInt16(pcm, 2 * i))) / 32768f;
        Assert.AreEqual(0f, Peak(VoxelBreakSound.Landings([new DebrisLanding(default, 5.035f, 0.0169f, BoxerAnatomy.Bone)], 1)!), "the default glass style keeps flesh and bone landings silent");
        var rain = VoxelBreakSound.Landings([.. Enumerable.Repeat(new DebrisLanding(default, 5.035f, 0.0169f, BoxerAnatomy.Bone), 24)], 1, BreakStyle.Crumble)!;
        var gentle = VoxelBreakSound.Landings([new DebrisLanding(default, 0.6714f, 0.00845f, BoxerAnatomy.Skin)], 1, BreakStyle.Crumble)!;
        Assert.IsLessThanOrEqualTo(VoxelBreakSound.LandingLoudness + 0.01f, Peak(rain));
        Assert.IsLessThan(Peak(rain), Peak(gentle), "a gentle landing is quieter still");

        Assert.AreEqual(LandingKind.Hard, VoxelBreakSound.LandingKindOf(BoxerAnatomy.Bone));
        Assert.AreEqual(LandingKind.Chunk, VoxelBreakSound.LandingKindOf(BoxerAnatomy.Heart));
    }

    [TestMethod]
    public void BreakSoundOption_PicksTheStyle_DefaultsToGlass_AndRejectsUnknownNames()
    {
        Assert.IsTrue(BreakSoundOption.TryParse([], out var style, out _));
        Assert.AreEqual(BreakStyle.Glass, style);
        Assert.IsTrue(BreakSoundOption.TryParse(["--replay", "x", "--break-sound", "Crunch"], out style, out _));
        Assert.AreEqual(BreakStyle.Crunch, style);
        Assert.IsFalse(BreakSoundOption.TryParse(["--break-sound", "bell"], out _, out var error));
        StringAssert.Contains(error, "glass|crumble|crunch|circuit|metal");
        Assert.IsFalse(BreakSoundOption.TryParse(["--break-sound"], out _, out _));
        Assert.IsFalse(BreakSoundOption.TryParse(["--break-sound", "7"], out _, out _), "numbers are not names");
        Assert.IsFalse(BreakSoundOption.TryParse(["--break-sound", "0"], out _, out _), "not even a defined one");
        Assert.IsFalse(BreakSoundOption.TryParse(["--break-sound", "glass,crunch"], out _, out _), "one style at a time");

        Assert.IsTrue(HitSoundOption.TryParse([], out var hits, out _));
        Assert.IsTrue(hits, "damage cues are audible by default");
        Assert.IsTrue(HitSoundOption.TryParse(["--hit-sound", "ON"], out hits, out _));
        Assert.IsTrue(hits);
        Assert.IsFalse(HitSoundOption.TryParse(["--hit-sound", "quiet"], out hits, out _));
        Assert.IsFalse(hits);
    }

    [TestMethod]
    public void AFasterSwing_WhooshesLouder_AndASlowOneIsSilent()
    {
        static float Peak(byte[] pcm) => Enumerable.Range(0, pcm.Length / 2).Max(i => Math.Abs((int)BitConverter.ToInt16(pcm, 2 * i))) / 32768f;
        Assert.IsNull(SwingSound.Synthesize(SwingSound.MinSpeed - 0.1678f, 1));
        var gentle = SwingSound.Synthesize(2.35f, 1)!;
        var hard = SwingSound.Synthesize(5.371f, 1)!;
        Assert.IsLessThan(Peak(hard), Peak(gentle));
        Assert.IsLessThanOrEqualTo(SwingSound.Loudness + 0.01f, Peak(hard), "a whoosh stays quiet");
        Assert.IsLessThan(gentle.Length, hard.Length, "a fast swing is short and sharp");
    }

    [TestMethod]
    public void TheCpusPunches_AreHeardAsSwings_OncePerPunch()
    {
        // 音の発火回数を測る。疲労による攻撃停止は別の回帰テストで検証する。
        // 2026-11-26（PhysicsVersion 103）: 1 つの試合の振りの数は、相手（入力なし）が早く倒れると少ない（種 1〜6 で 4〜46 回。前のつま先でも 5〜29 回。
        // ToeRegressionProbe.CpuSwings）。種 4 の 1 試合で「6 回以上」を見ていたのを、6 つの種の合計で見る。1 試合あたりの上限（1 振り 1 回）は種ごとに見る。
        var total = 0;
        foreach (var seed in new[] { 1, 2, 3, 4, 5, 6 })
        {
            using var game = new BoxingGame(FighterTuning.Default with { OxygenStorePerKg = 304_225f }, seed: seed);
            var swings = new List<SwingEvent>();
            for (var i = 0; i < 2014; i++)
            {
                game.Step(default, 1f / 60f);
                swings.AddRange(game.RecentSwings);
            }

            // 上限は「1 振り 1 回」（毎フレーム鳴れば 1 手で 2014 回）。2026-12-16（体の版 130、SwingCountProbe で種 1〜6 を同じ場面で比べた）: 49121a62 は 27〜41 回・
            // 相手が立っていた 13.8〜22.7 秒あたり 1.72〜2.08 回/秒、00e68760 は 30〜86 回・15.1〜31.9 秒・1.71〜2.70 回/秒。種 6 は 27 → 86 回で、主に相手が立っている時間が
            // 13.8 → 31.9 秒に延びたため（立っている 1 秒あたりは 1.96 → 2.70 回で、ほかの種の幅 1.71〜2.22 の上）。80 → 120（毎フレームの鳴りとは 2 桁違う）。
            Assert.IsLessThan(120, swings.Count, $"one whoosh per punch, not one per frame (seed {seed})");
            Assert.IsTrue(swings.All(s => s.Speed >= SwingSound.MinSpeed));
            total += swings.Count;
        }

        Assert.IsGreaterThan(30, total, "the CPU threw punches");
    }

    [TestMethod]
    public void Debris_FallsAtAThirdOfGravity()
    {
        Assert.AreEqual(0.35f, FighterTuning.Default.DebrisGravityScale);
        var debris = new VoxelDebris(capacity: 1, groundY: -10f) { Gravity = 9.81f * FighterTuning.Default.DebrisGravityScale };
        debris.Spawn(Vector3.Zero, Vector3.Zero, Quaternion.Identity, new Vector3(0.01f), Vector3.Zero, Vector4.One);
        for (var i = 0; i < 60; i++)
        {
            debris.Step(1f / 60f);
        }

        var instances = new List<PrimitiveInstance>();
        debris.WriteInstances(instances);
        Assert.AreEqual(-0.5f * 9.81f * 0.35f, instances[0].Model.Translation.Y, 0.05f, "0.35 g over one second");
    }

    [TestMethod]
    public void Stains_TintTheSkin_ButLeaveBoneAndOrgansTheirOwnColor()
    {
        var palette = BoxerAnatomy.Palette;
        Assert.AreEqual(1f, palette[BoxerAnatomy.Skin].Stainable);
        Assert.AreEqual(0f, palette[BoxerAnatomy.Bone].Stainable);
        Assert.AreEqual(0f, palette[BoxerAnatomy.Brain].Stainable);

        // 隣り合う組織の色がはっきり違う（RGB の距離）。
        var tissues = new[] { BoxerAnatomy.Skin, BoxerAnatomy.Muscle, BoxerAnatomy.Bone, BoxerAnatomy.Brain, BoxerAnatomy.Heart, BoxerAnatomy.Lung, BoxerAnatomy.Liver, BoxerAnatomy.Gut };
        foreach (var a in tissues)
        {
            foreach (var b in tissues.Where(b => b > a))
            {
                var d = Vector3.Distance(new Vector3(palette[a].Color.X, palette[a].Color.Y, palette[a].Color.Z), new Vector3(palette[b].Color.X, palette[b].Color.Y, palette[b].Color.Z));
                Assert.IsGreaterThan(0.2f, d, $"{palette[a].Name} vs {palette[b].Name}");
            }
        }
    }

    private static void StrikeUntil(BoxingGame game, Fighter victim, int part, Func<bool> done, float damage, Vector3[]? from = null)
    {
        var directions = from ?? [Vector3.UnitZ, -Vector3.UnitZ, Vector3.UnitY, -Vector3.UnitY];
        for (var i = 0; i < 200 && !done(); i++)
        {
            Strike(game, victim, part, damage, directions[i % directions.Length]);
        }

        Assert.IsTrue(done(), "the blows got through");
    }

    /// <summary>部位の中心へ、<paramref name="from"/> の側の外から 1 発。</summary>
    private static void Strike(BoxingGame game, Fighter victim, int part, float damage, Vector3 from)
    {
        var s = game.World.GetState(part);
        var point = s.Position + (Vector3.Transform(from, s.Orientation) * 0.2254f);
        game.Strike(victim, part, point, s.Position - point, damage);
    }
}

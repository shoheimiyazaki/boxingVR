using System.Numerics;
using MiniRing.Voxels;

namespace MiniRing.Tests;

/// <summary>
/// 皮膚の上からの圧力（<see cref="BoxerBody.Press"/>、docs/VOXEL_DAMAGE.md「体の中へ届く圧力」）: 力が保たれること・近い臓器ほど効くこと・
/// 数秒で抜ける効きと残る効き・ガードの上・休みの戻り・体を丸める反射。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class BodyPressureTests
{
    private const float Dt = 1f / 240f;

    private static readonly int Heart = Slot(BoxerAnatomy.Heart), Liver = Slot(BoxerAnatomy.Liver), Gut = Slot(BoxerAnatomy.Gut), Plexus = BoxerBody.TrunkOrgans.Count;

    private static int Slot(byte organ) => BoxerBody.TrunkOrgans.ToList().IndexOf(organ);

    private static Vector3 LiverFront(Fighter f) => f.Voxels!.OrganCenter(BoxerAnatomy.Liver)!.Value + (f.Frame.Forward * 0.11f);

    private static PressingBlow At(Fighter f, Vector3 point, float energy, int? body = null)
        => new(body ?? f.Parts.Chest, point, -f.Frame.Forward, energy, f.GloveRadius);

    [TestMethod]
    public void ThePressureAddsUpToTheForce_AtEveryDepth()
    {
        foreach (var z in new[] { 0.02f, 0.08f, 0.2f })
        {
            var sum = 0.0;
            const float Step = 0.0005f;
            for (var r = Step / 2; r < z * 60f; r += Step)
            {
                sum += BoxerBody.PressurePerNewton(z, r) * 2.0 * Math.PI * r * Step;
            }

            Assert.AreEqual(1.0, sum, 0.01, $"depth {z}");
        }
    }

    [TestMethod]
    public void TheOrganBehindTheFist_IsStrainedMost_AndMoreByAHarderBlow()
    {
        var (game, f) = DamageModelTests.NewGame();
        using (game)
        {
            var soft = f.Voxels!.Press(At(f, LiverFront(f), 20f), f.Owns, wear: false)!.Value;
            var hard = f.Voxels.Press(At(f, LiverFront(f), 80f), f.Owns, wear: false)!.Value;
            Console.WriteLine($"liver {hard.Strain[Liver]:0.000}, heart {hard.Strain[Heart]:0.000}, gut {hard.Strain[Gut]:0.000}");
            Assert.IsGreaterThan(hard.Strain[Heart], hard.Strain[Liver], "肝臓の前を打てば心臓より肝臓");
            Assert.IsGreaterThan(hard.Strain[Gut], hard.Strain[Liver], "腸より肝臓");
            Assert.IsGreaterThan(soft.Strain[Liver], hard.Strain[Liver], "強い 1 発ほど伸びる");
            Assert.AreEqual(1f, f.Voxels.OrganVigor(BoxerAnatomy.Liver), "測るだけなら傷まない");
        }
    }

    [TestMethod]
    public void TheReflexFades_TheBruiseStays_AndARestGivesBackOnlyAPart()
    {
        var (game, f) = DamageModelTests.NewGame();
        using (game)
        {
            var body = f.Voxels!;
            for (var i = 0; i < 4; i++)
            {
                f.TakePressure(At(f, LiverFront(f), 60f));
            }

            var (coreHit, vigor) = (f.Core, body.OrganVigor(BoxerAnatomy.Liver));
            for (var k = 0; k < 40 * 240; k++)
            {
                body.CalmReflexes(Dt, FighterTuning.Default.ReflexFadeSeconds);
            }

            var random = new Random(1);
            body.Regrow(random, 0.002f, f.Owns);
            var rested = body.OrganVigor(BoxerAnatomy.Liver);
            Console.WriteLine($"core right after {coreHit:0.00}, liver tissue {vigor:0.000}, after a rest {rested:0.000}");
            Assert.IsLessThan(0.05f, body.BellyReflex, "反射は抜ける");
            Assert.IsLessThan(0.95f, vigor, "組織の傷みは残る");
            Assert.IsLessThan(vigor, coreHit, "打たれた直後は、反射の分だけもっと落ちる");
            Assert.IsGreaterThan(vigor, rested, "休みで戻る");
            Assert.IsLessThan(1f, rested, "が、全部は戻らない");
        }
    }

    [TestMethod]
    public void AForearmInTheWay_KeepsMostOfItOut_AndPaysForIt()
    {
        var (game, f) = DamageModelTests.NewGame();
        using (game)
        {
            var body = f.Voxels!;
            var forearm = f.ForearmId(Hand.Left);
            var at = game.World.GetState(forearm).Position;
            var behind = new Vector3(at.X, at.Y, at.Z) - (f.Frame.Forward * Vector3.Dot(at - f.ChestPosition, f.Frame.Forward)) + (f.Frame.Forward * f.HalfExtents.Chest.Z);
            var bare = body.Press(At(f, behind, 60f), f.Owns, wear: false)!.Value;
            var strength = body.Muscle(forearm);
            var guarded = body.Press(At(f, at + (f.Frame.Forward * 0.05f), 60f, forearm), f.Owns)!.Value;
            Console.WriteLine($"strain bare {bare.Strain.Sum():0.000}, behind the forearm {guarded.Strain.Sum():0.000}; forearm {strength:0.000} -> {body.Muscle(forearm):0.000}");
            Assert.IsLessThan(0.5f * bare.Strain.Sum(), guarded.Strain.Sum(), "腕の上からは半分も届かない");
            Assert.IsLessThan(strength, body.Muscle(forearm), "受けた腕の筋肉が傷む");
            Assert.IsGreaterThan(0.9f * strength, body.Muscle(forearm), "が、1 発で腕が利かなくなるほどではない");
        }
    }

    [TestMethod]
    public void CrushedTissueStillFillsTheBody_ButCountsAsLost()
    {
        var (game, f) = DamageModelTests.NewGame();
        using (game)
        {
            var body = f.Voxels!;
            int Cells() => body.Parts.Sum(p => p.Body.Grid.Remaining(BoxerAnatomy.Liver));
            var before = Cells();
            for (var i = 0; i < 6; i++)
            {
                body.Press(At(f, LiverFront(f), 400f), f.Owns);
            }

            Assert.AreEqual(before, Cells(), "セルは消えない");
            Assert.IsGreaterThan(0f, body.OrganLoss(BoxerAnatomy.Liver), "潰れたセルは失った分に数える");
        }
    }

    [TestMethod]
    public void BodyPunches_DoNotOpenABleed_ButCrushingALiverKills_AtOnce()
    {
        var (game, f) = DamageModelTests.NewGame();
        using (game)
        {
            void Punch(float energy)
            {
                const float Mass = 12f;
                var speed = MathF.Sqrt(2f * energy / Mass);
                game.ApplyHit(new HitEvent(game.Player, Hand.Right, f, HitZone.Liver, LiverFront(f), speed, Mass, 0.7f, 5f), f.Parts.Chest, -f.Frame.Forward * speed, carve: false);
            }

            for (var i = 0; i < 4; i++)
            {
                Punch(80f);
            }

            game.Step(default, Dt);
            Assert.IsFalse(f.IsDead);
            Assert.AreEqual(0f, f.BleedRate, "皮膚の下で潰れただけでは、血の出口は開かない");
            Assert.AreEqual(0f, f.Voxels!.OrganOpened(BoxerAnatomy.Liver));
            for (var i = 0; i < 60 && f.Voxels.DeathCause() is null; i++)
            {
                Punch(400f);
            }

            Assert.IsNotNull(f.Voxels.DeathCause());
            Assert.IsTrue(f.IsDead, "圧力で臓器が死の線を越えたら、その 1 発で死ぬ");
        }
    }

    /// <summary>圧力の向きはエネルギーと同じ相対速度: 止めた拳へ踏み込んだ体も、同じ速さで打たれた体と同じだけ効く。</summary>
    [TestMethod]
    public void RunningOntoAStillFist_HurtsLikeBeingHitByIt()
    {
        static float Reflex(float fist, float body)
        {
            var (game, f) = DamageModelTests.NewGame();
            using (game)
            {
                var into = -f.Frame.Forward;
                foreach (var part in f.Voxels!.Parts)
                {
                    game.World.SetLinearVelocity(part.Body.BodyId, into * -body);
                }

                game.Step(default, Dt); // 歩の前の速度を覚えさせる
                game.ApplyHit(new HitEvent(game.Player, Hand.Right, f, HitZone.Liver, LiverFront(f), 3f, 12f, 0.7f, 5f), f.Parts.Chest, into * fist, carve: false);
                return f.Voxels!.BellyReflex;
            }
        }

        var hit = Reflex(3f, 0f);
        var ranOnto = Reflex(0f, 3f);
        Console.WriteLine($"hit {hit:0.000}, ran onto {ranOnto:0.000}");
        Assert.IsGreaterThan(0.1f, hit);
        Assert.AreEqual(hit, ranOnto, 0.35f * hit);
    }

    /// <summary>傷みの集計は、何が HP を下げたかを問わず、今の格子から出る（履歴で変わらない）。</summary>
    [TestMethod]
    public void WornMuscleIsWeaker_WhateverWoreIt()
    {
        var (game, f) = DamageModelTests.NewGame();
        using (game)
        {
            var grid = f.Voxels!.PartOf(f.Parts.Chest)!.Body.Grid;
            var before = f.Voxels.Muscle(f.Parts.Chest);
            var removed = new List<Aigis.Foundation.Voxels.RemovedVoxel>();
            for (var i = 0; i < grid.CellCount; i++)
            {
                if (grid.AtIndex(i) == BoxerAnatomy.Muscle)
                {
                    grid.Wear(i, 0.5f, removed);
                }
            }

            Assert.IsEmpty(removed);
            Assert.AreEqual(0.5f * before, f.Voxels.Muscle(f.Parts.Chest), 0.02f);
        }
    }

    [TestMethod]
    public void ABulletNearTheLiver_StartsTheReflex_WithoutBruisingIt()
    {
        var (game, f) = DamageModelTests.NewGame();
        using (game)
        {
            var liver = f.Voxels!.OrganCenter(BoxerAnatomy.Liver)!.Value;
            var near = f.Voxels.BurstStrain([(liver, 100f)], f.Owns);
            var far = f.Voxels.BurstStrain([(liver + (Vector3.UnitY * 0.3f), 100f)], f.Owns);
            Assert.IsGreaterThan(5f * far[Liver], near[Liver]);
            f.TakeBurst([(liver, 100f)]);
            Assert.IsGreaterThan(0.05f, f.Voxels.BellyReflex);
            Assert.AreEqual(1f, f.Voxels.OrganVigor(BoxerAnatomy.Liver));
        }
    }

    /// <summary>押さずに神経の反射だけを起こした体は、同じ種の打たれない体より前へ丸まる（姿勢は書き込まない: 腹筋のトルクの結果）。</summary>
    [TestMethod]
    [TestCategory("slow")]
    public void AStruckBelly_CurlsTheBodyForward()
    {
        var (game, f) = DamageModelTests.NewGame();
        var (calm, twin) = DamageModelTests.NewGame();
        using (game)
        using (calm)
        {
            var strain = new float[Plexus + 1];
            strain[Liver] = 0.12f;
            f.Voxels!.Feel(strain, FighterTuning.Default.ReflexPressureShare);
            static float Lean(Fighter x) => Vector3.Dot(x.HeadPosition - x.PelvisPosition, x.Frame.Forward);
            var most = 0f;
            for (var t = 0f; t < 1.5f; t += Dt)
            {
                game.Step(default, Dt);
                calm.Step(default, Dt);
                most = MathF.Max(most, Lean(f) - Lean(twin));
            }

            Console.WriteLine($"head further forward of the hips by {most * 100f:0.0} cm");
            Assert.IsGreaterThan(0.01f, most);
        }
    }
}

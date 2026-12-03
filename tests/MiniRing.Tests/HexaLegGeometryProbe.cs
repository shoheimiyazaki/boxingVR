using System.Numerics;
using Aigis.Physics;
using MiniRing.Characters;

namespace MiniRing.Tests;

/// <summary>調査用: 生成直後の六足の、脚ごとの鎖の寸法（腰・膝・足首・母指球の高さと、足の箱の大きさ・向き）。docs/plans/GAIT_SPIKE.md §11.3 の 1。</summary>
[TestClass]
[TestCategory("Probe")]
public sealed class HexaLegGeometryProbe
{
    [TestMethod]
    public void Legs()
    {
        using var world = new PhysicsWorld();
        world.AddStaticBox(new Vector3(0f, -0.5f, 0f), new Vector3(5f, 0.5f, 5f));
        var galva = CharacterRoster.Get("galva");
        var f = Fighter.Spawn(world, FighterTuning.LocomotionStand with { Build = galva.Build with { ExtraLegPairs = 1 } }, "p", Vector3.Zero, 0f);
        var pelvis = world.GetState(f.Parts.Pelvis);
        Console.WriteLine($"pelvis y={pelvis.Position.Y:0.000} mass={f.TotalMass:0.0} footHalf={f.HalfExtents.Foot} toeHalf={FootGeometry.ToeHalf(f.HalfExtents.Foot, true)} thighHalf={f.HalfExtents.Thigh} shinHalf={f.HalfExtents.Shin}");
        for (var l = 0; l < f.LegCount; l++)
        {
            var c = f.GetLegChain(l);
            var heel = world.GetState(c.Heel);
            var toe = world.GetState(c.Toe);
            string Local(Vector3 p) => FormattableString.Invariant($"({p.X - pelvis.Position.X:0.000},{p.Y - pelvis.Position.Y:0.000},{p.Z - pelvis.Position.Z:0.000})");
            Console.WriteLine(FormattableString.Invariant(
                $"leg {l}: hip {Local(c.Hip)} knee {Local(c.Knee)} ankle {Local(c.Ankle)} ball {Local(c.Ball)} heelC {Local(heel.Position)} toeC {Local(toe.Position)} | thigh {(c.Knee - c.Hip).Length():0.000} shin {(c.Ankle - c.Knee).Length():0.000} reach {(c.Hip.Y - c.Ankle.Y):0.000} | masses thigh {world.GetMass(c.Thigh):0.00} shin {world.GetMass(c.Shin):0.00} heel {world.GetMass(c.Heel):0.00} toe {world.GetMass(c.Toe):0.00} coxa {world.GetMass(c.Pelvis):0.00}"));
        }
    }
}

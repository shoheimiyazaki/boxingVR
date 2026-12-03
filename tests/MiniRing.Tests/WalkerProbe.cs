using MiniRing.Locomotion.Walker;

namespace MiniRing.Tests;

/// <summary>簡略の二足の歩行（docs/plans/WALKING_CONTROLLER_PLAN.md）の調査用。通常の実行から外す。</summary>
[TestClass]
[TestCategory("Probe")]
public sealed class WalkerProbe
{
    private static void Print(WalkFrame f, WalkerSim sim) => Console.WriteLine(
        $"t={f.Time:0.000} {f.State,-13} next={f.NextSwing} load=({f.LeftLoad / sim.Body.Weight:0.00},{f.RightLoad / sim.Body.Weight:0.00}) " +
        $"com=({f.Com.X:+0.000;-0.000},{f.Com.Y:0.000},{f.Com.Z:+0.000;-0.000}) v=({f.ComVelocity.X:+0.00;-0.00},{f.ComVelocity.Z:+0.00;-0.00}) " +
        $"dcm=({f.Dcm.X:+0.000;-0.000},{f.Dcm.Y:+0.000;-0.000}) cop=({f.CopCommand.X:+0.000;-0.000},{f.CopCommand.Y:+0.000;-0.000}) tilt={f.PelvisTilt * 57.3f:0.0} sat={f.Saturated} " +
        $"L=({f.LeftSole.X:+0.000;-0.000},{f.LeftSole.Y:0.000},{f.LeftSole.Z:+0.000;-0.000}) R=({f.RightSole.X:+0.000;-0.000},{f.RightSole.Y:0.000},{f.RightSole.Z:+0.000;-0.000}) {f.Event}");

    [TestMethod]
    public void Body()
    {
        using var sim = new WalkerSim();
        var b = sim.Body;
        Console.WriteLine($"mass={b.TotalMass:0.00} upper={b.UpperMass:0.00} upperOnPelvis={b.UpperOnPelvis} legLength={b.LegLength:0.000} limits={b.Limits} stand={sim.Support.StandHeight:0.000}");
        foreach (var id in b.AllBodies)
        {
            Console.WriteLine($"{sim.World.TryGetName(id)} m={sim.World.GetMass(id):0.00} p={sim.World.GetState(id).Position} I={sim.World.GetLocalInertiaDiagonal(id)}");
        }
    }

    [TestMethod]
    public void Stand()
    {
        using var sim = new WalkerSim();
        sim.Run(4f, _ => false, f =>
        {
            if (MathF.Abs(f.Time % 0.25f) < WalkerSim.Dt * 0.5f || f.Event is not null)
            {
                Print(f, sim);
            }
        });
    }

    [TestMethod]
    public void Walk()
    {
        using var sim = new WalkerSim();
        sim.Run(8f, s => s.Time > 1.5f && s.Time < 6.5f, f =>
        {
            if (MathF.Abs(f.Time % 0.1f) < WalkerSim.Dt * 0.5f || f.Event is not null)
            {
                Print(f, sim);
            }
        });
        Console.WriteLine($"steps={sim.Controller.Steps} state={sim.Controller.State}");
    }
}

[TestClass]
[TestCategory("Probe")]
public sealed class WalkerWindowProbe
{
    [TestMethod]
    public void Window()
    {
        var from = float.Parse(Environment.GetEnvironmentVariable("WALKER_FROM") ?? "1.6", System.Globalization.CultureInfo.InvariantCulture);
        var to = float.Parse(Environment.GetEnvironmentVariable("WALKER_TO") ?? "2.3", System.Globalization.CultureInfo.InvariantCulture);
        var scene = Environment.GetEnvironmentVariable("WALKER_SCENE") ?? "walk";
        var every = int.Parse(Environment.GetEnvironmentVariable("WALKER_EVERY") ?? "4", System.Globalization.CultureInfo.InvariantCulture);
        var (seconds, forward) = WalkerScenes.Get(scene);
        using var sim = new WalkerSim();
        var i = 0;
        sim.Run(MathF.Min(seconds, to), forward, f =>
        {
            if (f.Time >= from && (i++ % every == 0 || f.Event is not null))
            {
                var r = sim.LastRun!;
                for (var leg = 0; leg < 2; leg++)
                {
                    var hs = sim.World.GetState(sim.Body.Legs[leg].Heel);
                    var ts = sim.World.GetState(sim.Body.Legs[leg].Toe);
                    var goal = sim.LastCommand.Foot(leg);
                    Console.WriteLine($"     leg{leg} {goal.Role} heel=({hs.Position.X:+0.000;-0.000},{hs.Position.Y:0.000},{hs.Position.Z:+0.000;-0.000}) w=({hs.AngularVelocity.X:+0.0;-0.0},{hs.AngularVelocity.Y:+0.0;-0.0},{hs.AngularVelocity.Z:+0.0;-0.0}) toeY={ts.Position.Y:0.000} toeW=({ts.AngularVelocity.X:+0.0;-0.0},{ts.AngularVelocity.Y:+0.0;-0.0},{ts.AngularVelocity.Z:+0.0;-0.0}) hx={System.Numerics.Vector3.Transform(System.Numerics.Vector3.UnitX, hs.Orientation):0.00} shinX={System.Numerics.Vector3.Transform(System.Numerics.Vector3.UnitX, sim.World.GetState(sim.Body.Legs[leg].Shin).Orientation):0.00} thighX={System.Numerics.Vector3.Transform(System.Numerics.Vector3.UnitX, sim.World.GetState(sim.Body.Legs[leg].Thigh).Orientation):0.00} tan={sim.Support.Report.Tangential[leg]:0.00} err={r.SwingError[leg]:0.000} ank={r.AnkleTorque[leg]:0.0} hipT={r.HipTorque[leg]:0.0} goal=({goal.Sole.X:+0.000;-0.000},{goal.Sole.Y:0.000},{goal.Sole.Z:+0.000;-0.000}) knee={r.KneeTorque[leg]:0.0}");
                }

                var cmd = sim.LastCommand;
                var pq = sim.World.GetState(sim.Body.Pelvis).Orientation;
                var pf = System.Numerics.Vector3.Transform(System.Numerics.Vector3.UnitZ, pq);
                var pu = System.Numerics.Vector3.Transform(System.Numerics.Vector3.UnitY, pq);
                var rf = System.Numerics.Vector3.Transform(System.Numerics.Vector3.UnitZ, sim.World.GetState(sim.Body.Legs[1].Heel).Orientation);
                var lf = System.Numerics.Vector3.Transform(System.Numerics.Vector3.UnitZ, sim.World.GetState(sim.Body.Legs[0].Heel).Orientation);
                Console.WriteLine($"   pelvisYaw={MathF.Atan2(pf.X, pf.Z) * 57.3f:0.0} up=({pu.X:+0.00;-0.00},{pu.Z:+0.00;-0.00}) Lyaw={MathF.Atan2(lf.X, lf.Z) * 57.3f:0.0} Ryaw={MathF.Atan2(rf.X, rf.Z) * 57.3f:0.0} ankleL={r.AnkleTorque[0]} ankleR={r.AnkleTorque[1]} hipL={r.HipTorque[0]} hipR={r.HipTorque[1]} share=({r.CommandShare[0]:0.00},{r.CommandShare[1]:0.00}) cap=({r.LoadCap[0]:0.00},{r.LoadCap[1]:0.00}) F={r.Force}");
                Console.WriteLine($"t={f.Time:0.000} {f.State,-13} load=({r.Load[0] / sim.Body.Weight:0.00},{r.Load[1] / sim.Body.Weight:0.00}) gp=({r.GroundedPoints[0]},{r.GroundedPoints[1]}) " +
                    $"com=({f.Com.X:+0.000;-0.000},{f.Com.Y:0.000},{f.Com.Z:+0.000;-0.000}) v=({f.ComVelocity.X:+0.00;-0.00},{f.ComVelocity.Z:+0.00;-0.00}) dcm=({f.Dcm.X:+0.000;-0.000},{f.Dcm.Y:+0.000;-0.000}) " +
                    $"cop=({f.CopCommand.X:+0.000;-0.000},{f.CopCommand.Y:+0.000;-0.000}) spd={cmd.ForwardSpeed:0.0} plan={(cmd.Plan is { } p ? $"{p.SwingLeg}@({p.Landing.X:+0.00;-0.00},{p.Landing.Z:+0.00;-0.00}) left={p.TimeLeft}" : "-")} " +
                    $"L=({f.LeftSole.X:+0.000;-0.000},{f.LeftSole.Z:+0.000;-0.000}) R=({f.RightSole.X:+0.000;-0.000},{f.RightSole.Z:+0.000;-0.000}) tilt={f.PelvisTilt * 57.3f:0.0} {f.Event}");
            }
        });
    }
}

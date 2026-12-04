using System.Globalization;
using System.Numerics;
using System.Text;
using MiniRing.Locomotion.Walker;

namespace MiniRing.Tests;

/// <summary>
/// 調査用: 押されたときに体の中で何が起きているか（部位ごとの質量・慣性、重心まわりの角運動量の配分、腰の筋の実際のトルクと見積もり、骨盤・腿の振れ、
/// 圧力中心）を毎歩の表に書く。表は WALKER_DYN_OUT（既定は一時フォルダ）へ。押しの強さ WALKER_DYN_PUSH、腰の戦略の割合 WALKER_DYN_HS。
/// </summary>
[TestClass]
[TestCategory("Probe")]
public sealed class WalkerDynamicsProbe
{
    private static float Env(string name, float fallback) =>
        float.TryParse(Environment.GetEnvironmentVariable(name), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : fallback;

    /// <summary>前後の傾き（世界の X 軸まわり、+ = 上が +Z へ倒れる）[deg]。</summary>
    private static float Pitch(Quaternion q)
    {
        var up = Vector3.Transform(Vector3.UnitY, q);
        return MathF.Atan2(up.Z, up.Y) * 180f / MathF.PI;
    }

    [TestMethod]
    public void PushDynamicsTable()
    {
        var push = Env("WALKER_DYN_PUSH", 1f);
        var hs = Env("WALKER_DYN_HS", 0.5f);
        var at = Env("WALKER_DYN_AT", 1.5f);
        var outPath = Environment.GetEnvironmentVariable("WALKER_DYN_OUT") ?? Path.Combine(Path.GetTempPath(), "walker_dyn.tsv");
        var tuning = new WalkerTuning { HipStrategyShare = hs };
        var (seconds, forward) = WalkerScenes.Push(WalkerScenes.PushDirections["forward"] * push, at, 2.5f);
        using var sim = new WalkerSim(tuning);
        var body = sim.Body;
        var world = body.World;
        var dt = WalkerSim.Dt;

        // 部位の表（質量・自分の重心まわりの慣性の主値・股の点からの高さ）。
        var head = new StringBuilder();
        head.AppendLine(CultureInfo.InvariantCulture, $"# total {body.TotalMass:0.0} kg, upper {body.UpperMass:0.0} kg, arm {body.UpperArm:0.000} m, lumbar cap {body.UpperTorque:0.0} N·m");
        var fm = FighterTuning.LocomotionStand.Masses;
        var fh = FighterTuning.LocomotionStand.HalfExtents;
        head.AppendLine(CultureInfo.InvariantCulture, $"# chest {fm.Chest:0.00} head {fm.Head:0.00} upperArm {fm.UpperArm:0.00} (half {fh.UpperArm}) forearm {fm.Forearm:0.00} (half {fh.Forearm}) kg");
        var press = body.PressPoints(0);
        head.AppendLine(CultureInfo.InvariantCulture, $"# sole press Z range {press.Min(p => p.Z):0.000}..{press.Max(p => p.Z):0.000} m, X {press.Min(p => p.X):0.000}..{press.Max(p => p.X):0.000}");
        var com0 = body.Com();
        string Name(int id) => id == body.Pelvis ? "pelvis" : id == body.Upper ? "upper" : body.Legs.Select((l, i) => (l, i)).Where(x => x.l.Thigh == id || x.l.Shin == id || x.l.Heel == id || x.l.Toe == id)
            .Select(x => (x.l.Thigh == id ? "thigh" : x.l.Shin == id ? "shin" : x.l.Heel == id ? "heel" : "toe") + x.i).FirstOrDefault() ?? $"b{id}";
        foreach (var id in body.AllBodies)
        {
            var s = world.GetState(id);
            var d = world.GetLocalInertiaDiagonal(id);
            var r = s.Position - com0;
            var m = world.GetMass(id);
            head.AppendLine(CultureInfo.InvariantCulture, $"# {Name(id),-7} m {m,6:0.00} kg  I_own(x,y,z) {d.X:0.000} {d.Y:0.000} {d.Z:0.000}  y {s.Position.Y:0.000} m  I_about_com_pitch {d.X + (m * ((r.Y * r.Y) + (r.Z * r.Z))):0.000}");
        }

        var rows = new StringBuilder();
        rows.AppendLine("t\tpelvisPitch\tupperPitch\tupperRel\tleanTarget\tservoT\testT\tgrantedX\taskX\tLupper\tLpelvis\tLlegs\tLtotal\tLswing\tcomZ\tcomVz\tcopZ\tfootZ\thipT0\thipT1\tthigh0\tthigh1\tpelvisWx\tsat\tstate\tcmdFz\tcmdFy\tcopCmdZ\tdcmZ\tpelvisVz\tupperVz\tcomY\tL0\tL1\tload0\tload1\tidLumbar\tcopCmd2\tidMomPlan\tidMomMeas\tpPelAz\taPelAz\tpPelAy\taPelAy\tpUpAz\taUpAz\tpTh1Wx\taTh1Wx\tpTh0Wx\taTh0Wx\tmPel\tmUp\tmL0\tmL1\tpPel\tpUp\tpL0\tpL1\tpUpAy\tpUpWx\tpPelWx\tupRelZ\tupRelY");
        var last = body.AllBodies.ToDictionary(id => id, id => (world.GetState(id).LinearVelocity, world.GetState(id).AngularVelocity));
        sim.Run(seconds, forward, _ =>
        {
            var com = body.Com();
            var v = body.ComVelocity();
            float L(int id)
            {
                var s = world.GetState(id);
                return world.GetAngularMomentum(id).X + Vector3.Cross(s.Position - com, (s.LinearVelocity - v) * world.GetMass(id)).X;
            }

            var pelvis = world.GetState(body.Pelvis);
            var dyn = sim.Support.Dynamics;
            var now = body.AllBodies.ToDictionary(id => id, id => (world.GetState(id).LinearVelocity, world.GetState(id).AngularVelocity));
            float Part(bool measured, int id) => dyn.BodyMomentRate(id, measured ? Acc(id) : dyn.Planned(id)).X;
            float Leg(bool measured, int leg) => Part(measured, body.Legs[leg].Thigh) + Part(measured, body.Legs[leg].Shin) + Part(measured, body.Legs[leg].Heel) + Part(measured, body.Legs[leg].Toe);
            BodyAcceleration Acc(int id) => new((now[id].LinearVelocity - last[id].LinearVelocity) / dt, (now[id].AngularVelocity - last[id].AngularVelocity) / dt);
            var upper = world.GetState(body.Upper);
            var servo = world.GetAngularServoImpulse(body.UpperServo, pelvis.Orientation, upper.Orientation) / dt;
            var legs = body.Legs.Sum(l => L(l.Thigh) + L(l.Shin) + L(l.Heel) + L(l.Toe));
            var lu = L(body.Upper);
            var lp = L(body.Pelvis);
            var report = sim.Support.Report;
            var load = report.Load[0] + report.Load[1];
            var copZ = load > 1f ? ((report.Cop[0]?.Y ?? 0f) * report.Load[0] + (report.Cop[1]?.Y ?? 0f) * report.Load[1]) / load : float.NaN;
            var footZ = 0.5f * (body.SoleCenter(0).Z + body.SoleCenter(1).Z);
            var run = sim.LastRun;
            rows.AppendLine(string.Join('\t', new object[]
            {
                sim.Time, Pitch(pelvis.Orientation), Pitch(upper.Orientation), Pitch(Quaternion.Concatenate(upper.Orientation, Quaternion.Conjugate(pelvis.Orientation))),
                sim.Upper.LeanTarget.X * 180f / MathF.PI, servo.X, sim.Upper.Last.Torque.X, sim.Upper.Last.Granted.X, sim.Upper.LastRequest.Moment.X,
                lu, lp, legs, lu + lp + legs, body.Legs.Sum(l => L(l.Thigh) + L(l.Shin)), com.Z, v.Z, copZ, footZ,
                run?.HipTorque[0].X ?? 0f, run?.HipTorque[1].X ?? 0f, Pitch(world.GetState(body.Legs[0].Thigh).Orientation), Pitch(world.GetState(body.Legs[1].Thigh).Orientation),
                pelvis.AngularVelocity.X, run?.Saturated ?? 0, sim.Controller.State,
                report.Force.Z, report.Force.Y, report.CopCommand.Y, report.Dcm.Y, pelvis.LinearVelocity.Z, upper.LinearVelocity.Z, com.Y,
                L(body.Legs[0].Thigh) + L(body.Legs[0].Shin) + L(body.Legs[0].Heel) + L(body.Legs[0].Toe),
                L(body.Legs[1].Thigh) + L(body.Legs[1].Shin) + L(body.Legs[1].Heel) + L(body.Legs[1].Toe),
                report.Load[0], report.Load[1], sim.Support.Dynamics.LumbarTorque().X, report.CopCommand.Y,
                sim.Support.Dynamics.MomentRate().X, sim.Support.Dynamics.MeasuredMomentRate().X,
                dyn.Planned(body.Pelvis).Linear.Z, Acc(body.Pelvis).Linear.Z, dyn.Planned(body.Pelvis).Linear.Y, Acc(body.Pelvis).Linear.Y,
                dyn.Planned(body.Upper).Linear.Z, Acc(body.Upper).Linear.Z, dyn.Planned(body.Legs[1].Thigh).Angular.X, Acc(body.Legs[1].Thigh).Angular.X,
                dyn.Planned(body.Legs[0].Thigh).Angular.X, Acc(body.Legs[0].Thigh).Angular.X,
                Part(true, body.Pelvis), Part(true, body.Upper), Leg(true, 0), Leg(true, 1),
                Part(false, body.Pelvis), Part(false, body.Upper), Leg(false, 0), Leg(false, 1),
                dyn.Planned(body.Upper).Linear.Y, dyn.Planned(body.Upper).Angular.X, dyn.Planned(body.Pelvis).Angular.X,
                upper.Position.Z - dyn.Com.Z, upper.Position.Y - dyn.Com.Y,
            }.Select(o => o is float f ? f.ToString("0.###", CultureInfo.InvariantCulture) : Convert.ToString(o, CultureInfo.InvariantCulture))));
            last = now;
        });

        File.WriteAllText(outPath, head.ToString() + rows);
        Console.WriteLine(head);
        Console.WriteLine($"table → {outPath}");
    }
}

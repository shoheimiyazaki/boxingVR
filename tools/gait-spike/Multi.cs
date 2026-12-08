using MiniRing.Body;
using System.Numerics;
using Aigis.Physics;

namespace GaitSpike;

internal sealed class MultiConfig
{
    public int Legs = 4;
    public string Gait = "alt"; // alt（斜め交互: 四足のトロット・六足の三点）/ wave（後ろから前へ波: 四足の歩き）/ pace / bound
    public float Freq = 1.2f;   // Hz
    public float Amp = 0.40f;   // 股の振り [rad]
    public float Lift = 0.9f;   // 膝の持ち上げ [rad]
    public float KneeBase = 0.45f;
    public float HipBase = 0f;
    public float Swing = -1f;   // 遊脚の割合（-1 = 歩容の既定）
    public float Coupling = 6f; // 結合の強さ [1/s]
    public int Seed = 1;
    public bool RandomStart = true;
    public bool Uncoupled;      // 結合なし（各脚が勝手に回る）の比較
    public float HipSign = 1f;
    public float HipForce = 300f;
    public float KneeForce = 300f;
    public float ServoHz = 20f;
    public float ServoSpeed = 30f;
    public float AnchorHz = 60f;
    public float Seconds = 20f;
    public float Spacing = 0.34f;
    public float TorsoMass = 15f;
    public float FootMass = 1.2f;
    public float Push; // 途中（10 s）で胴を横から蹴る力積 [N·s]（乱れからの復帰の確認）
    public bool Debug;
    public bool UseIk = true;
    public float PostureGain = 0f; // 胴の傾き 1 rad あたり、脚の長さを 1 m 補正する割合（0 = 反射なし）
    public float ContactHeight = 0.02f;
    public float Height = 0.42f; // 股から足先までの高さ [m]（IK）
    public string Dump = "";
}

internal static class Multi
{
    private const float Dt = 1f / 240f;

    public static int Run(Dictionary<string, string> opts)
    {
        var c = new MultiConfig();
        Program.Apply(c, opts);
        var r = Simulate(c, c.Dump.Length > 0, verbose: true);
        return r.Fell ? 2 : 0;
    }

    public sealed record Result(bool Fell, float FellAt, float Distance, float Speed, float MinHeight, float MaxPitch, float MaxRoll, float[] Duty, double[] TargetPhase, double[] MeasuredPhase, double[] Concentration, double SyncAt, double FinalSync, string Summary);

    /// <summary>歩容の位相差（周期に対する割合）。脚 l = 2*i + j（i = 前から数えた対, j = 0 左 / 1 右）。式は脚の本数によらない。</summary>
    public static double[] PhaseOffsets(int legs, string gait)
    {
        var pairs = legs / 2;
        var o = new double[legs];
        for (var i = 0; i < pairs; i++)
        {
            for (var j = 0; j < 2; j++)
            {
                o[(2 * i) + j] = gait switch
                {
                    "alt" => ((i + j) % 2) * 0.5,
                    "wave" => (j * 0.5) + ((double)(pairs - 1 - i) / (2 * pairs)),
                    "pace" => j * 0.5,
                    "bound" => (i % 2) * 0.5,
                    _ => throw new ArgumentException("gait"),
                };
            }
        }

        return o;
    }

    private static float DefaultSwing(string gait, int legs) => gait switch
    {
        "wave" => legs <= 4 ? 0.25f : 0.2f,
        "bound" => 0.4f,
        _ => 0.45f,
    };

    public static Result Simulate(MultiConfig c, bool record, bool verbose)
    {
        var pairs = c.Legs / 2;
        using var world = new PhysicsWorld();
        world.AddStaticBox(new Vector3(0f, -1f, 0f), new Vector3(300f, 1f, 300f));
        var torsoHalf = new Vector3(0.20f, 0.07f, (0.15f + (c.Spacing * (pairs - 1) * 0.5f)));
        var thighHalf = new Vector3(0.03f, 0.12f, 0.03f);
        var shinHalf = new Vector3(0.025f, 0.13f, 0.025f);
        var y0 = 0.50f + 0.07f + 0.03f;
        var torso = world.AddDynamicBox(new Vector3(0f, y0, 0f), torsoHalf, c.TorsoMass, null, 0);
        world.SetName(torso, "torso");
        var group = world.NewCollisionGroup();
        var rec = new Recorder(world);
        rec.Track(torso, "torso", torsoHalf);
        var thighs = new int[c.Legs];
        var shins = new int[c.Legs];
        var hips = new int[c.Legs];
        var knees = new int[c.Legs];
        var legZ = new float[c.Legs];
        var legX = new float[c.Legs];
        var basis = HumanoidRagdoll.XAxisTwistBasis;
        for (var i = 0; i < pairs; i++)
        {
            var z = ((pairs - 1) * 0.5f * c.Spacing) - (i * c.Spacing);
            for (var j = 0; j < 2; j++)
            {
                var l = (2 * i) + j;
                var side = j == 0 ? -1f : 1f;
                var pivot = new Vector3(side * (torsoHalf.X + thighHalf.X), y0 - torsoHalf.Y, z);
                legZ[l] = z;
                legX[l] = pivot.X;
                var thigh = world.AddDynamicBox(pivot + new Vector3(0f, -thighHalf.Y, 0f), thighHalf, c.FootMass);
                var shin = world.AddDynamicBox(pivot + new Vector3(0f, -(2f * thighHalf.Y) - shinHalf.Y, 0f), shinHalf, c.FootMass);
                var label = (j == 0 ? "l" : "r") + i;
                world.SetName(thigh, label + "_thigh");
                world.SetName(shin, label + "_shin");
                world.DisableSelfCollision(torso, thigh);
                world.DisableSelfCollision(torso, shin);
                world.DisableSelfCollision(thigh, shin);
                var hipHinge = world.AddHinge(torso, thigh, pivot - new Vector3(0f, y0, 0f), new Vector3(0f, thighHalf.Y, 0f), Vector3.UnitX, Vector3.UnitX, c.AnchorHz);
                world.AddTwistLimit(torso, thigh, basis, basis, -1.5f, 1.5f, c.AnchorHz);
                hips[l] = world.AddTwistServo(torso, thigh, basis, basis, 0f, c.ServoHz, 1f, c.ServoSpeed, 0f, c.HipForce);
                var kneeHinge = world.AddHinge(thigh, shin, new Vector3(0f, -thighHalf.Y, 0f), new Vector3(0f, shinHalf.Y, 0f), Vector3.UnitX, Vector3.UnitX, c.AnchorHz);
                world.AddTwistLimit(thigh, shin, basis, basis, 0f, 2.4f, c.AnchorHz);
                knees[l] = world.AddTwistServo(thigh, shin, basis, basis, c.KneeBase, c.ServoHz, 1f, c.ServoSpeed, 0f, c.KneeForce);
                _ = hipHinge;
                _ = kneeHinge;
                thighs[l] = thigh;
                shins[l] = shin;
                rec.Track(thigh, label + "_thigh", thighHalf);
                rec.Track(shin, label + "_shin", shinHalf);
            }
        }

        var offsets = PhaseOffsets(c.Legs, c.Gait);
        var swingFraction = c.Swing > 0f ? c.Swing : DefaultSwing(c.Gait, c.Legs);
        var rng = new Random(c.Seed);
        var psi = new double[c.Legs];
        for (var l = 0; l < c.Legs; l++)
        {
            psi[l] = c.RandomStart ? rng.NextDouble() : offsets[l];
        }

        var total = (int)(c.Seconds * 240f);
        var contact = new bool[c.Legs];
        var touchdowns = new List<double>[c.Legs];
        var lows = new List<(float T, float Low)>[c.Legs];
        for (var l = 0; l < c.Legs; l++)
        {
            lows[l] = [];
        }

        var inContact = new int[c.Legs];
        var samples = 0;
        for (var l = 0; l < c.Legs; l++)
        {
            touchdowns[l] = [];
        }

        var fellAt = -1f;
        var minHeight = float.PositiveInfinity;
        var maxPitch = 0f;
        var maxRoll = 0f;
        double syncAt = double.NaN;
        var syncSeries = new List<(double T, double R)>();
        var fx = c.Freq;
        for (var step = 0; step < total; step++)
        {
            var time = step * Dt;
            // CPG: 位相振動子の結合（式は脚の本数・歩容によらない。違うのは位相差の表だけ）
            var next = new double[c.Legs];
            for (var l = 0; l < c.Legs; l++)
            {
                double d = fx;
                if (!c.Uncoupled)
                {
                    var sum = 0.0;
                    for (var m = 0; m < c.Legs; m++)
                    {
                        if (m != l)
                        {
                            sum += Math.Sin(2.0 * Math.PI * (psi[m] - psi[l] - (offsets[m] - offsets[l])));
                        }
                    }

                    d += c.Coupling * sum / ((c.Legs - 1) * 2.0 * Math.PI);
                }

                next[l] = psi[l] + (d * Dt);
            }

            Array.Copy(next, psi, c.Legs);
            for (var l = 0; l < c.Legs; l++)
            {
                var u = (float)(psi[l] - Math.Floor(psi[l]));
                float flex;
                float knee;
                if (c.UseIk)
                {
                    // 足先の軌道（股から見た前後 x [m]、後ろが正 / 下向きの距離 y）を 2 関節の逆運動学で関節角へ。
                    // 接地中は高さ一定で後ろへ直線、遊脚は持ち上げながら前へ（位相 u だけの関数）。
                    float footX;
                    float footDrop;
                    // 姿勢の反射: 胴の前傾（pitch）・横傾き（roll）に応じて脚ごとに高さを補正する（接地中の脚が胴を水平に押し戻す）。
                    var torsoNow = world.GetState(torso);
                    var posture = c.PostureGain * ((U.PitchX(torsoNow.Orientation) * legZ[l]) - (U.RollZ(torsoNow.Orientation) * legX[l]));
                    if (u < swingFraction)
                    {
                        var s = u / swingFraction;
                        footX = c.Amp - (2f * c.Amp * U.Smooth(s));
                        footDrop = c.Height + posture - (c.Lift * MathF.Sin(MathF.PI * s));
                    }
                    else
                    {
                        var s = (u - swingFraction) / (1f - swingFraction);
                        footX = -c.Amp + (2f * c.Amp * s);
                        footDrop = c.Height + posture;
                    }

                    const float L1 = 0.24f;
                    const float L2 = 0.26f;
                    var dist = MathF.Min(MathF.Sqrt((footX * footX) + (footDrop * footDrop)), L1 + L2 - 0.005f);
                    var cosK = U.Clamp(((dist * dist) - (L1 * L1) - (L2 * L2)) / (2f * L1 * L2), -1f, 1f);
                    knee = MathF.Acos(cosK);
                    var beta = MathF.Atan2(footX, footDrop);
                    var alpha = beta - MathF.Atan2(L2 * MathF.Sin(knee), L1 + (L2 * MathF.Cos(knee)));
                    flex = -alpha; // 以下の符号規約（股の目標 = −flex）に合わせる
                }
                else if (u < swingFraction)
                {
                    var s = u / swingFraction;
                    flex = -c.Amp + (2f * c.Amp * U.Smooth(s));
                    knee = c.KneeBase + (c.Lift * MathF.Sin(MathF.PI * s));
                }
                else
                {
                    var s = (u - swingFraction) / (1f - swingFraction);
                    flex = c.Amp - (2f * c.Amp * s);
                    knee = c.KneeBase;
                }

                world.SetTwistServoTarget(hips[l], c.HipSign * (-flex + c.HipBase));
                world.SetTwistServoTarget(knees[l], knee);
            }

            if (c.Push != 0f && step == (int)(10f * 240f))
            {
                world.ApplyLinearImpulse(torso, new Vector3(c.Push, 0f, 0f));
            }

            world.Step(Dt);

            // 観測
            var ts = world.GetState(torso);
            minHeight = MathF.Min(minHeight, ts.Position.Y);
            maxPitch = MathF.Max(maxPitch, MathF.Abs(U.PitchX(ts.Orientation)));
            maxRoll = MathF.Max(maxRoll, MathF.Abs(U.RollZ(ts.Orientation)));
            if (fellAt < 0f && (ts.Position.Y < 0.22f || MathF.Abs(U.PitchX(ts.Orientation)) > 1.0f || MathF.Abs(U.RollZ(ts.Orientation)) > 1.0f))
            {
                fellAt = time;
            }

            for (var l = 0; l < c.Legs; l++)
            {
                if (time > 5f)
                {
                    // 足先（すねの下端の中心）の高さ。箱の最も低い角は、膝を曲げると足先でなくなる。
                    var shinState = world.GetState(shins[l]);
                    lows[l].Add((time, (shinState.Position + Vector3.Transform(new Vector3(0f, -shinHalf.Y, 0f), shinState.Orientation)).Y));
                }
            }

            if (step % 24 == 0)
            {
                var re = 0.0;
                var im = 0.0;
                for (var l = 0; l < c.Legs; l++)
                {
                    var e = 2.0 * Math.PI * (psi[l] - offsets[l]);
                    re += Math.Cos(e);
                    im += Math.Sin(e);
                }

                var r = Math.Sqrt((re * re) + (im * im)) / c.Legs;
                syncSeries.Add((time, r));
                if (double.IsNaN(syncAt) && r > 0.95)
                {
                    syncAt = time;
                }
            }

            if (c.Debug && step % 48 == 0)
            {
                var line = $"t={time:0.00} h={ts.Position.Y:0.00} pitch={U.PitchX(ts.Orientation):+0.00;-0.00} |";
                for (var l = 0; l < Math.Min(c.Legs, 6); l++)
                {
                    var th = world.GetState(thighs[l]);
                    var sh = world.GetState(shins[l]);
                    var u = (float)(psi[l] - Math.Floor(psi[l]));
                    line += $" L{l}[u={u:0.00} hip={U.PitchX(th.Orientation) - U.PitchX(ts.Orientation):+0.00;-0.00} knee={U.PitchX(sh.Orientation) - U.PitchX(th.Orientation):+0.00;-0.00}]";
                }

                Console.WriteLine(line);
            }

            if (record && step % 8 == 0)
            {
                rec.Capture(time);
            }

            if (fellAt >= 0f && time > fellAt + 1f)
            {
                break;
            }
        }

        // 接地の判定: 脚ごとに「自分の最低の高さ + ContactHeight」より低ければ着いている（胴が傾いて脚ごとに床までの距離が違っても測れる）。
        for (var l = 0; l < c.Legs; l++)
        {
            if (lows[l].Count == 0)
            {
                continue;
            }

            var threshold = lows[l].Min(x => x.Low) + c.ContactHeight;
            var previous = false;
            foreach (var (t, low) in lows[l])
            {
                var now = low < threshold;
                if (now && !previous)
                {
                    touchdowns[l].Add(t);
                }

                if (now)
                {
                    inContact[l]++;
                }

                previous = now;
            }
        }

        samples = lows[0].Count;
        var pos = world.GetState(torso).Position;
        var end = fellAt >= 0f ? fellAt : total * Dt;
        // 接地の位相: 脚 0 の接地時刻を基準にした各脚の接地の位相（周期に対する割合）と、その集中度（1 = 毎回同じ）。
        var duty = inContact.Select(n => samples > 0 ? (float)n / samples : 0f).ToArray();
        var measured = new double[c.Legs];
        var concentration = new double[c.Legs];
        var ref0 = touchdowns[0];
        double period = ref0.Count >= 3 ? (ref0[^1] - ref0[0]) / (ref0.Count - 1) : double.NaN;
        for (var l = 0; l < c.Legs; l++)
        {
            double re = 0.0;
            double im = 0.0;
            var n = 0;
            if (!double.IsNaN(period) && ref0.Count > 0)
            {
                foreach (var t in touchdowns[l])
                {
                    // 位相が進んでいる脚は接地が早い: 時間の遅れの符号を反転して、目標の位相差（進み）と同じ向きにする。
                    var ph = (-(t - ref0[0]) / period) % 1.0;
                    re += Math.Cos(2.0 * Math.PI * ph);
                    im += Math.Sin(2.0 * Math.PI * ph);
                    n++;
                }
            }

            measured[l] = n > 0 ? ((Math.Atan2(im, re) / (2.0 * Math.PI)) + 1.0) % 1.0 : double.NaN;
            concentration[l] = n > 0 ? Math.Sqrt((re * re) + (im * im)) / n : double.NaN;
        }

        // 脚 0 の接地の平均の位相を 0 にそろえる（基準にした最初の接地は平均からずれるので）。
        var shift = measured[0];
        if (!double.IsNaN(shift))
        {
            for (var l = 0; l < c.Legs; l++)
            {
                measured[l] = (measured[l] - shift + 1.0) % 1.0;
            }
        }

        var target = offsets.Select(o => (o - offsets[0] + 1.0) % 1.0).ToArray();
        var speed = pos.Z / Math.Max(0.1f, end);
        var summary = $"legs={c.Legs} gait={c.Gait} fell={(fellAt < 0 ? "no" : $"{fellAt:0.0}s")} distance={pos.Z:0.00} m speed={speed:0.00} m/s lateral={pos.X:0.00} minHeight={minHeight:0.00} pitch={maxPitch:0.00} roll={maxRoll:0.00} sync(r>0.95 at)={(double.IsNaN(syncAt) ? "never" : $"{syncAt:0.0}s")} finalR={(syncSeries.Count > 0 ? syncSeries[^1].R : 0):0.00}";
        if (verbose)
        {
            Console.WriteLine(summary);
            Console.WriteLine("  leg  target  measured  concentration  duty  lowRange(cm)");
            for (var l = 0; l < c.Legs; l++)
            {
                Console.WriteLine($"  {(l % 2 == 0 ? "L" : "R")}{l / 2}   {target[l],5:0.00}   {measured[l],7:0.00}   {concentration[l],9:0.00}   {duty[l],6:0.00}  {(lows[l].Count > 0 ? (lows[l].Max(x => x.Low) - lows[l].Min(x => x.Low)) * 100f : 0f),6:0.0}");
            }
        }

        if (record)
        {
            rec.Save(c.Dump, $"CPG {c.Legs} legs {c.Gait}");
            Console.WriteLine($"dumped {c.Dump}");
        }

        return new Result(fellAt >= 0f, fellAt, pos.Z, (float)speed, minHeight, maxPitch, maxRoll, duty, target, measured, concentration, syncAt, syncSeries.Count > 0 ? syncSeries[^1].R : 0, summary);
    }
}

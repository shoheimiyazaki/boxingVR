using System.Globalization;
using System.Numerics;
using MiniRing.Arena;

namespace MiniRing.Tests;

/// <summary>
/// 段 2a（物理の土台、PHYSICS_FOUNDATION_PLAN §9）: 別の部位の慣性が関節を通ってつながった部位へ乗る体。腰（骨盤）の回りは、腹・胸の関節の筋と
/// 背骨・肩の関節の拘束を通って胸・腕へ届く。立っている標準の体の胴の駆動は関節の対の内力で、外からのねじりは根（骨盤）の立てる補助だけ。
/// 比べるのは同じビルドの中の、腰の筋（骨盤の回旋と脚の股）の強い体と弱い体（金型を持たない）。
/// </summary>
[TestClass]
[TestCategory("L2")]
[TestCategory("slow")]
public sealed class HipMomentumTests
{
    private static readonly float[] Telegraphs = [.. Enumerable.Range(0, 10).Select(i => 0.03f + (0.015f * i))];

    /// <summary>右ストレート 1 本（守らない相手・あごの間合い）の当たりの瞬間の、胴（骨盤＋腹＋胸）の鉛直軸まわりの角運動量 [kg·m²/s] と、相手へ渡った運動量 [kg·m/s]、外からのねじり。</summary>
    internal readonly record struct Blow(float TrunkMomentum, float Given, float OutsideAboveRoot, float OutsideOnRoot);

    internal static Blow RightStraight(FighterTuning tuning, float telegraph, int seed = 1)
    {
        using var bout = new PunchLab.Bout(new(PunchLabPath.Standard, "still", "chin", 0f, false), seed, telegraph, tuning);
        while (bout.PunchTime is null)
        {
            bout.Step();
        }

        var f = bout.Game.Player;
        var v = bout.Game.Cpu;
        var world = bout.Game.World;
        Vector3 Momentum() => v.AllParts.Aggregate(Vector3.Zero, (sum, id) => sum + (world.GetMass(id) * world.GetState(id).LinearVelocity));
        var trunkIds = new[] { f.Parts.Pelvis, f.Parts.Abdomen ?? f.Parts.Pelvis, f.Parts.Chest }.Distinct().ToArray();
        float? trunk = null;
        var direction = Vector3.Zero;
        var before = Vector3.Zero;
        var after = Vector3.Zero;
        var (above, root) = (0f, 0f);
        var since = 0;
        var previous = Momentum();
        while (bout.PunchTime is { } t && t < 0.5f && since < 12)
        {
            bout.Step();
            if (trunk is null)
            {
                above += f.OutsideTorqueAboveRoot.Length();
                root += MathF.Abs(f.OutsideTorqueOnRoot.Y);
                if (bout.Game.RecentHits.Any(h => h.Attacker == f && h.Hand == Hand.Right && !h.Kick && !h.Elbow))
                {
                    trunk = trunkIds.Sum(id => YawMomentum(world, id));
                    direction = Vector3.Normalize((v.HeadPosition - f.GloveCenter(Hand.Right)) with { Y = 0f });
                    before = previous;
                    after = previous; // 当たりの後の 50 ms が取れなかったら差は 0（記録だけの量）
                }
            }
            else
            {
                since++;
                after = Momentum();
            }

            previous = Momentum();
        }

        Assert.IsNotNull(trunk, "右ストレートが当たらなかった");
        return new Blow(trunk.Value, Vector3.Dot(after - before, direction), above, root);
    }

    /// <summary>部位の鉛直軸まわりの自転の角運動量 [kg·m²/s]（ワールドで I ω を数える）。</summary>
    internal static float YawMomentum(Aigis.Physics.PhysicsWorld world, int id)
    {
        var state = world.GetState(id);
        var local = Vector3.Transform(state.AngularVelocity, Quaternion.Conjugate(state.Orientation));
        return Vector3.Transform(local * world.GetLocalInertiaDiagonal(id), state.Orientation).Y;
    }

    private static float Variance(IEnumerable<float> values)
    {
        var list = values.ToList();
        var mean = list.Average();
        return list.Sum(x => (x - mean) * (x - mean)) / (list.Count - 1);
    }

    /// <summary>
    /// 腰の筋が k 倍の体: 骨盤を回す筋は、骨盤の根の回旋（<see cref="FighterTuning.PelvisRotatorTorque"/>、段 3 までは外からのねじりの近道）と、床に着いた脚の股の関節の筋
    /// （<see cref="FighterTuning.HipMaxTorque"/>、骨盤と腿の関節）の両方。2026-12-20（体の版 157 仮、歩く脚のサーボの最大の速さ 5.958 → 17.87 rad/s）までは脚のサーボが遅くて
    /// 打つ間の骨盤の回りに追い付けず、根の回旋だけを変えて比べられた。速い脚では、股の関節の筋が骨盤を目標のひねりへ回すので、根の回旋だけを変えると
    /// 弱い 0.4 倍 3.22・強い 1.6 倍 3.02 kg·m²/s と逆になった（脚の股だけを変えると 2.93 → 3.18、相手へ渡る運動量 28.2 → 34.5 kg·m/s。両方を変えると 2.54 → 3.02）。
    /// 腰の強さは体の筋の量なので、両方を同じ倍率で変える。
    /// </summary>
    private static FighterTuning Hip(float k) => FighterTuning.Default with
    {
        PelvisRotatorTorque = FighterTuning.Default.PelvisRotatorTorque * k,
        HipMaxTorque = FighterTuning.Default.HipMaxTorque * k,
    };

    [TestMethod]
    public void AStrongerHip_PutsMoreTrunkSpinIntoTheBlow()
    {
        var weak = Telegraphs.Select(t => RightStraight(Hip(0.4f), t)).ToList();
        var strong = Telegraphs.Select(t => RightStraight(Hip(1.6f), t)).ToList();
        var (lw, ls) = (weak.Average(b => b.TrunkMomentum), strong.Average(b => b.TrunkMomentum));
        var (gw, gs) = (weak.Average(b => b.Given), strong.Average(b => b.Given));
        var spread = 2f * MathF.Sqrt((Variance(weak.Select(b => b.Given)) + Variance(strong.Select(b => b.Given))) / Telegraphs.Length);
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"胴の角運動量（当たりの瞬間）: 弱い腰 {lw:0.00} → 強い腰 {ls:0.00} kg·m²/s、相手へ渡った運動量: {gw:0.00} → {gs:0.00} kg·m/s（差の 2 標準誤差 {spread:0.00}）"));
        Assert.IsGreaterThan(lw, ls, "腰の筋（骨盤の回旋と脚の股）が強い体ほど、当たりの瞬間の胴の回りが大きい（腰の回りが関節を通って胸へ届く）");
        // 相手へ渡った運動量は確かめない（記録だけ）: 拳は世界の目標へ引く PD と、関節で連なった体の有効質量の式で当たる（段 5 の近道、DEBT「腰の回りが拳に乗らない」）ので、
        // 胴の回りは拳の速さと当たる線を通してしか届かず、強い腰が同じ経路を目標どおりに回り切ると当たる線が横へずれて減る（HipVariantProbe の溜め 30 通りで 24.1 → 21.0、体の版 109 も 23.5 → 19.6。このテストは溜め 10 通り）。
    }

    [TestMethod]
    public void TheSpineAndShoulders_StayJoined_WhileTheTrunkTurnsIntoAPunch()
    {
        // 段 2a（体の版 110）: 背骨・肩の関節の 2 点は、物理エンジンの既定の柔らかさ（8.94 Hz）では右ストレートの間に 66・50 mm（背骨）・32〜89 mm（肩）離れ、
        // 腰の回りがバネの伸びに呑まれた。背骨 20 Hz・肩 45 Hz で 22・16 mm・2〜8 mm。上限は今の値の 1.5 倍ほどの緩い物差し（金型にしない）。
        using var bout = new PunchLab.Bout(new(PunchLabPath.Standard, "still", "chin", 0f, false), 1, 0.09f, FighterTuning.Default);
        while (bout.PunchTime is null)
        {
            bout.Step();
        }

        var f = bout.Game.Player;
        var (spine, shoulder) = (0f, 0f);
        while (bout.PunchTime is { } t && t < 0.5f)
        {
            bout.Step();
            spine = MathF.Max(spine, MathF.Max(f.JointGap(MiniRing.Body.HumanoidRagdoll.RagdollJoint.Spine) ?? 0f, f.JointGap(MiniRing.Body.HumanoidRagdoll.RagdollJoint.Thoracolumbar) ?? 0f));
            shoulder = MathF.Max(shoulder, MathF.Max(f.JointGap(MiniRing.Body.HumanoidRagdoll.RagdollJoint.RightShoulder) ?? 0f, f.JointGap(MiniRing.Body.HumanoidRagdoll.RagdollJoint.LeftShoulder) ?? 0f));
        }

        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"関節の 2 点の最大の開き: 背骨 {spine * 1000f:0.0} mm、肩 {shoulder * 1000f:0.0} mm"));
        Assert.IsLessThan(0.035f, spine, "背骨の関節が開かない（腰の回りが胸へ届く）");
        Assert.IsLessThan(0.012f, shoulder, "肩の関節が開かない（胸の回りが腕へ届く）");
    }

    [TestMethod]
    public void TheStandingTrunk_IsTurnedByItsJoints_OnlyThePelvisGetsAnOutsideTwist()
    {
        // 物理の憲法 P4・§2.3: 胴の駆動は関節の対の内力（腹・胸は親に対する相対の目標を、隣の 2 部位へ等しく逆向きのトルクで追う）。
        // 外から世界の向きへ引くのは、段 3 まで残す根（骨盤）の立てる補助だけ。
        var blow = RightStraight(FighterTuning.Default, 0.09f);
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"打ち出しから当たりまでの外からのねじりの力積の和: 骨盤以外 {blow.OutsideAboveRoot:0.0000} N·m·s、骨盤の鉛直軸まわり {blow.OutsideOnRoot:0.000} N·m·s"));
        Assert.AreEqual(0f, blow.OutsideAboveRoot, "立っている標準の体の腹・胸・頭・腕へ外からねじりを掛けない");
        Assert.IsGreaterThan(0f, blow.OutsideOnRoot, "骨盤の立てる補助（段 3 まで）はまだある（記録の確かめ）");
    }
}

using System.Numerics;
using MiniRing.Bots;
using MiniRing.Characters;

namespace MiniRing.Tests;

/// <summary>
/// 多足（六足・八足）の体: 前の対と同じ寸法の脚の対を足した体（<see cref="BodyBuild.ExtraLegPairs"/>）が、体として組み上がり、
/// 結合した位相振動子（<see cref="CpgGait"/>）の足の運びで立って歩く。docs/plans/GAIT_SPIKE.md §7。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class MultiLegBodyTests
{
    private const float Dt = 1f / 240f;

    [TestMethod]
    [DataRow(1, 6)]
    [DataRow(2, 8)]
    public void ExtraPairs_BuildAJointedBodyWithOneVoxelBodyPerPart(int extra, int legs)
    {
        using var game = CreateGame(extra);
        var f = game.Player;
        foreach (var kind in new[] { BodyPartKind.Thigh, BodyPartKind.Shin, BodyPartKind.Foot, BodyPartKind.Toe, BodyPartKind.Coxa })
        {
            Assert.AreEqual(legs, f.AllParts.Count(id => f.KindOf(id) == kind), kind.ToString());
            Assert.AreEqual(legs, f.Voxels!.Parts.Count(part => part.Kind == kind), kind.ToString());
        }

        Assert.AreEqual(legs, f.CpgLegCount);
        // 体の質量は、物理の体の式（BodySizing）と同じ（脚の対の数・基節の数だけ重い）。
        Assert.AreEqual(BodySizing.PhysicalMassKg(game.Player.Build), f.TotalMass, 0.05f * f.TotalMass);

        // 足した脚の付け根は、前の対と後ろの対のあいだにある（骨盤のローカルの前後）。
        var pelvis = game.World.GetState(f.Parts.Pelvis);
        var z = f.AllParts.Where(id => f.KindOf(id) == BodyPartKind.Thigh)
            .Select(id => Vector3.Transform(game.World.GetState(id).Position - pelvis.Position, Quaternion.Conjugate(pelvis.Orientation)).Z)
            .OrderBy(v => v).ToArray();
        Assert.AreEqual(legs, z.Length);
        for (var i = 1; i < z.Length - 1; i += 2)
        {
            // 同じ対の左右は同じ前後の位置。対どうしは重ならない間隔で並ぶ。
            Assert.AreEqual(z[i - 1], z[i], 0.01f);
        }

        // 足した対の関節も、生成した直後はつながっている（隙間が小さい）。
        foreach (var joint in game.World.JointStates().Where(j => j.Type is Aigis.Physics.JointType.Hinge or Aigis.Physics.JointType.BallSocket))
        {
            var anchors = game.World.GetJointAnchors(joint.Id)!.Value;
            Assert.IsLessThan(0.03f, Vector3.Distance(anchors.AnchorA, anchors.AnchorB), $"joint {joint.Id}");
        }
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    public void StandingStill_StaysUpAndDoesNotDrift(int extra)
    {
        using var game = CreateGame(extra);
        var f = game.Player;
        for (var i = 0; i < 240 * 2; i++)
        {
            Step(game, Guard(f));
        }

        var start = f.PelvisPosition;
        var minHeight = float.PositiveInfinity;
        for (var i = 0; i < 240 * 4; i++)
        {
            Step(game, Guard(f));
            minHeight = MathF.Min(minHeight, f.PelvisPosition.Y);
        }

        Console.WriteLine($"extra={extra} start={start} end={f.PelvisPosition} minY={minHeight:0.000} steps={f.Cpg!.Steps} active={f.Cpg.Active} sync={f.Cpg.SyncOrder:0.00}");
        Assert.AreEqual(FighterState.Standing, f.State);
        Assert.IsLessThan(0.15f, Vector2.Distance(new(start.X, start.Z), new(f.PelvisPosition.X, f.PelvisPosition.Z)));
        Assert.IsGreaterThan(start.Y - 0.05f, minHeight);
    }

    [TestMethod]
    [DataRow(1, CpgGaitKind.Alternating)]
    [DataRow(1, CpgGaitKind.Wave)]
    [DataRow(2, CpgGaitKind.Alternating)]
    [DataRow(2, CpgGaitKind.Wave)]
    public void Walking_TravelsInEveryDirectionWithoutFalling(int extra, CpgGaitKind kind)
    {
        var tuning = FighterTuning.Default with { Cpg = new CpgGaitTuning { Kind = kind } };
        using var game = CreateGame(extra, tuning);
        var f = game.Player;
        for (var i = 0; i < 240; i++)
        {
            Step(game, Guard(f));
        }

        var minHeight = float.PositiveInfinity;
        var minPlanted = int.MaxValue;
        var maxSwinging = 0;
        var legs = f.Cpg!.Count;
        var plantedSamples = 0;
        var onTheFloor = 0;
        // 前へ・後ろへ（体の向きは変えない）・横へ・戻る。各 2 秒の進みと、その間いつも何本が着いているか。
        foreach (var (name, direction) in new[] { ("forward", Vector3.UnitZ), ("backward", -Vector3.UnitZ), ("right", Vector3.UnitX), ("left", -Vector3.UnitX) })
        {
            var start = f.PelvisPosition;
            for (var i = 0; i < 240 * 2; i++)
            {
                Step(game, Guard(f) with { MoveWorld = direction });
                minHeight = MathF.Min(minHeight, f.PelvisPosition.Y);
                var swinging = Enumerable.Range(0, legs).Count(l => f.Cpg.IsSwinging(l));
                maxSwinging = Math.Max(maxSwinging, swinging);
                minPlanted = Math.Min(minPlanted, legs - swinging);
                if (i >= 120 && i % 12 == 0)
                {
                    // 着地中の足は、実際に床に着いている（足が浮いたまま歩いていない）。
                    for (var l = 0; l < legs; l++)
                    {
                        if (!f.Cpg.IsSwinging(l))
                        {
                            plantedSamples++;
                            onTheFloor += game.World.GetState(f.LegToeBody(l)).Position.Y - BoxingGame.RingSurfaceHeight < 0.09f ? 1 : 0;
                        }
                    }
                }
            }

            var moved = Vector3.Dot(f.PelvisPosition - start, direction);
            Console.WriteLine($"extra={extra} kind={kind} {name}: moved {moved:0.00} m, steps {f.Cpg.Steps}, sync {f.Cpg.SyncOrder:0.00}, state {f.State}");
            Assert.AreEqual(FighterState.Standing, f.State, name);
            Assert.IsGreaterThan(0.7f, moved, name);
        }

        var contact = onTheFloor / (float)plantedSamples;
        Console.WriteLine($"extra={extra} kind={kind} minY={minHeight:0.000} minPlanted={minPlanted} maxSwinging={maxSwinging} planted-on-floor={contact:0.00}");
        Assert.IsGreaterThanOrEqualTo(legs / 2, minPlanted, "半分以上の脚がいつも床に着いている");
        Assert.IsGreaterThan(0.8f, contact, "着地中の足が床に着いている割合");
        Assert.IsGreaterThan(0.9f,f.Cpg.SyncOrder);
    }

    [TestMethod]
    [DataRow(1, 0.8f)]
    [DataRow(2, 0.8f)]
    [DataRow(1, 3f)]
    [DataRow(2, 3f)]
    public void AShove_IsAbsorbed_AndAStrongOneReplantsTheFeet(int extra, float shove)
    {
        using var game = CreateGame(extra);
        var f = game.Player;
        for (var i = 0; i < 240 * 2; i++)
        {
            Step(game, Guard(f));
        }

        var stepsBefore = f.Cpg!.Steps;
        var before = f.PelvisPosition;
        // 体重の shove [m/s] 分の力積で骨盤を横から押す。広く張り出した脚は弱い押し（0.8）を踏み直さずに受け止め、強い押し（3）では踏み直して受ける。
        game.World.ApplyLinearImpulse(f.Parts.Pelvis, new Vector3(shove * f.TotalMass, 0f, 0f));
        var maxSpeed = 0f;
        for (var i = 0; i < 240 * 4; i++)
        {
            Step(game, Guard(f));
            maxSpeed = MathF.Max(maxSpeed, game.World.GetState(f.Parts.Pelvis).LinearVelocity.X);
        }

        Console.WriteLine($"extra={extra} shoved {shove}: speed {maxSpeed:0.00} m/s, moved {f.PelvisPosition.X - before.X:0.00} m, steps {f.Cpg.Steps - stepsBefore}, state {f.State}");
        Assert.AreEqual(FighterState.Standing, f.State);
        Assert.IsGreaterThan(0.5f * shove, maxSpeed, "押しが体に届いている");
        Assert.IsLessThan(shove > 2f ? 1.5f : 0.3f, MathF.Abs(f.PelvisPosition.X - before.X), "流されずに受け止める");
        if (shove > 2f)
        {
            Assert.IsGreaterThan(stepsBefore + 2, f.Cpg.Steps, "強く押されたら踏み直す");
        }

        Assert.IsFalse(f.Cpg.Active, "落ち着いたら止まる");
    }

    /// <summary>
    /// 外のホバーの重力の打ち消しを 0 にしたとき、脚が高さを持つ（<see cref="CpgGaitTuning.LegHeightShare"/>）なら、基節の脚（多足）も
    /// 骨盤の目標の高さを基準に曲がり、腰が高く保たれて、外から持ち上げる力が減る。基節の脚の股は基節の実際の位置から出るので、
    /// 骨盤の目標のずれを足さないと、この調整値が多足に効かなかった。
    /// </summary>
    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    public void LegHeightTarget_RaisesTheBodyAndUnloadsTheHoverOnCoxaLegs(int extra)
    {
        var (heightWithout, liftWithout) = StandWithoutGravityHover(extra, legHeightTarget: 0f);
        var (heightWith, liftWith) = StandWithoutGravityHover(extra, legHeightTarget: 1f);
        Console.WriteLine($"extra={extra} height {heightWithout:0.000} -> {heightWith:0.000} m, external lift {liftWithout:0.00} -> {liftWith:0.00} W");
        Assert.IsGreaterThan(heightWithout + 0.05f, heightWith, "脚が高さを持てば腰が高い");
        Assert.IsLessThan(liftWithout - 0.2f, liftWith, "外から持ち上げる力（体重比）が減る");
    }

    private static (float Height, float Lift) StandWithoutGravityHover(int extra, float legHeightTarget)
    {
        using var game = CreateGame(extra, FighterTuning.Default with { HoverGravityShare = 0f, Cpg = FighterTuning.Default.Cpg with { LegHeightShare = legHeightTarget } });
        var f = game.Player;
        for (var i = 0; i < 240 * 2; i++)
        {
            Step(game, Guard(f));
        }

        var weightImpulse = f.TotalMass * 9.81f * Dt;
        var lift = 0f;
        for (var i = 0; i < 240; i++)
        {
            Step(game, Guard(f));
            lift += f.SupportLift / weightImpulse;
        }

        return (f.PelvisPosition.Y - BoxingGame.RingSurfaceHeight, lift / 240f);
    }

    private static BoxingGame CreateGame(int extra, FighterTuning? tuning = null)
    {
        var c = CharacterRoster.Get("galva");
        var build = c.Build with { ExtraLegPairs = extra };
        return new BoxingGame(tuning, seed: 1, corners: BotCatalog.Corners("boxer") with
        {
            PlayerBody = build, PlayerWear = c.Wear, PlayerLook = c.Look, PlayerFaceSpec = c.Face,
            Ring = RingLayout.Boxing with { StartGap = 3f, FromCorners = false }, ExternalBlue = true, Referee = false,
        });
    }

    private static FighterCommand Guard(Fighter f) => new(Vector3.Zero, Vector3.UnitZ,
        new HandCommand(AiControl.Guard(Hand.Left, f.ArmReach), false),
        new HandCommand(AiControl.Guard(Hand.Right, f.ArmReach), false));

    private static void Step(BoxingGame game, FighterCommand command)
    {
        game.Step(new BoxingInput(command, Blue: Guard(game.Cpu) with { FaceDirection = -Vector3.UnitZ }), Dt);
    }
}

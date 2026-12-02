using System.Numerics;
using MiniRing.Diagnostics;

namespace MiniRing.Tests;

/// <summary>
/// 足の荷重を感じて運ぶ低い層（<see cref="FighterTuning.LoadGait"/>、docs/plans/PHYSICS_FOUNDATION_PLAN.md §11）の調査。
/// 決まった入力（相手の方へ歩く）を、同じ体・同じ場面で設定ごとに回し、進む速さ・外から足す水平の力・足の荷重・踏み出しの順を数にする。
/// </summary>
[TestClass]
[TestCategory("Probe")]
public sealed class LoadGaitProbe
{
    private const float Dt = 1f / 240f;

    /// <summary>環境変数 LOADGAIT_TIMELINE=1 で、荷重・踏み出し・足の位置の時系列（0.1 秒ごと）を出す。</summary>
    private static readonly bool ShowTimeline = Environment.GetEnvironmentVariable("LOADGAIT_TIMELINE") == "1";

    /// <summary>From 秒から To 秒の間、相手の方へ Speed m/s で歩く指令（構えは守り）。</summary>
    private sealed class Approach : IFighterControl
    {
        public float Time { get; set; }

        public float Speed { get; init; } = 0.6f;

        public float From { get; init; } = 1f;

        public float To { get; init; } = 7f;

        public FighterCommand Read(in FighterSense s, float dt)
        {
            var face = s.OpponentChest - s.Self.Origin;
            face.Y = 0f;
            face = face.LengthSquared() > 1e-6f ? Vector3.Normalize(face) : Vector3.UnitZ;
            var left = new HandCommand(AiControl.Guard(Hand.Left, s.ArmReach), false);
            var right = new HandCommand(AiControl.Guard(Hand.Right, s.ArmReach), false);
            return new FighterCommand(Time >= From && Time < To ? face * Speed : Vector3.Zero, face, left, right);
        }
    }

    private static FighterTuning Base => FighterTuning.HybridPunch with { HoverLegHeightTarget = 1f };

    private static FighterTuning S1 => Base with { HoverGravityShare = 0f, JointGravityTorqueShare = 1f };

    private static (string Name, FighterTuning Tuning)[] Configs() =>
    [
        ("標準", FighterTuning.HybridPunch),
        ("s=1", S1),
        ("s=1 + LoadGait", S1 with { LoadGait = true }),
        ("s=1 + LoadGait + 測った荷重で配る", S1 with { LoadGait = true, LoadGaitMeasuredWeights = true }),
        ("s=0.5 + LoadGait", Base with { HoverGravityShare = 0.5f, JointGravityTorqueShare = 0.5f, LoadGait = true }),
        ("s=0 + LoadGait", Base with { LoadGait = true }),
    ];

    [TestMethod]
    public void Walk_Configs()
    {
        // 歩く指令に体が付いていくか（骨盤の指令の向きの速さ ÷ 指令）、外から足す水平の力（帳簿の ApplyBodyOverFeet の水平）、足ごとの床の力。
        foreach (var (name, tuning) in Configs())
        {
            var script = new Approach();
            var corners = new BoxingCorners("stand", _ => script, _ => new StandGuard()).StartingAtCorners();
            using var game = new BoxingGame(tuning, 1, corners);
            using var ledger = new BalanceLedger(game, g => g.Cpu);
            var frames = new List<BalanceFrame>();
            var start = game.Cpu.PelvisPosition;
            var follow = 0.0;
            var followTicks = 0;
            var down = float.NaN;
            var minHeight = float.MaxValue;
            var timeline = new System.Text.StringBuilder();
            var steps0 = game.Cpu.FootworkSteps;
            for (var i = 0; i < 240 * 8; i++)
            {
                var t = (i + 1) * Dt;
                script.Time = t;
                game.Step(default, Dt);
                if (ledger.Record(t, Dt) is { } frame)
                {
                    frames.Add(frame);
                }

                var cpu = game.Cpu;
                if (i % 24 == 0 && t is > 1.5f and < 4.5f)
                {
                    var loads = cpu.FootLoadShares;
                    var speed = game.World.GetState(cpu.Parts.Pelvis).LinearVelocity;
                    var axis = game.Player.PelvisPosition - cpu.PelvisPosition;
                    axis.Y = 0f;
                    axis = axis.LengthSquared() > 1e-6f ? Vector3.Normalize(axis) : Vector3.UnitZ;
                    float Along(Vector3 p) => Vector3.Dot(p - start, axis) * 100f;
                    timeline.AppendLine(FormattableString.Invariant(
                        $"    前後の位置 骨盤 {Along(cpu.PelvisPosition):0} 重心 {Along(cpu.CenterOfMass):0} 前足 {Along(cpu.DiagHeelPosition(0)):0} 後足 {Along(cpu.DiagHeelPosition(1)):0} cm"));
                    timeline.AppendLine(FormattableString.Invariant(
                        $"    t {t:0.0}  荷重 前 {(loads is { } l ? l.Lead * 100f : float.NaN):0}% 後 {(loads is { } r ? r.Rear * 100f : float.NaN):0}%  踏み出し {cpu.DiagSwingingFoot}  待ち {cpu.DiagWaitingFoot}  かかと高 前 {(cpu.DiagHeelHeight(0) - BoxingGame.RingSurfaceHeight) * 100f:0.0} 後 {(cpu.DiagHeelHeight(1) - BoxingGame.RingSurfaceHeight) * 100f:0.0} cm  骨盤の速さ {new Vector2(speed.X, speed.Z).Length():0.00}"));
                }

                if (float.IsNaN(down) && cpu.State != FighterState.Standing)
                {
                    down = t;
                }

                if (t is > 2.5f and < 6.5f)
                {
                    var face = game.Player.PelvisPosition - cpu.PelvisPosition;
                    face.Y = 0f;
                    face = face.LengthSquared() > 1e-6f ? Vector3.Normalize(face) : Vector3.UnitZ;
                    var v = game.World.GetState(cpu.Parts.Pelvis).LinearVelocity;
                    follow += Vector3.Dot(new Vector3(v.X, 0f, v.Z), face) / script.Speed;
                    followTicks++;
                    minHeight = MathF.Min(minHeight, cpu.PelvisPosition.Y - BoxingGame.RingSurfaceHeight);
                }
            }

            var moved = game.Cpu.PelvisPosition - start;
            var window = frames.Where(f => f.Time is > 2.5f and < 6.5f).ToList();
            double Mean(Func<BalanceFrame, float> x) => window.Count == 0 ? double.NaN : window.Average(f => x(f));
            var bodyOverFeet = window.Count == 0 ? double.NaN : window.Average(f => f.Sources.Where(s => s.Source.Contains("ApplyBodyOverFeet", StringComparison.Ordinal)).Sum(s => new Vector2(s.Force.X, s.Force.Z).Length()) / f.Weight);
            Console.WriteLine(FormattableString.Invariant(
                $"{name,-24} | 進んだ {new Vector2(moved.X, moved.Z).Length() * 100f:0} cm  追従 {follow / Math.Max(1, followTicks):0.00}  最小の骨盤 {minHeight:0.00} m  {(float.IsNaN(down) ? "倒れず" : $"倒れ {down:0.0}s")}  外の水平(ApplyBodyOverFeet) {bodyOverFeet * 100:0}%W  床の水平 {Mean(f => new Vector2(f.Ground.X, f.Ground.Z).Length() / f.Weight) * 100:0}%W  床の上 {Mean(f => f.Ground.Y / f.Weight) * 100:0}%W  外の上 {Mean(f => (f.GhostForce.Y) / f.Weight) * 100:0}%W  帳簿の回りの残り {Mean(f => f.ResidualMoment.Length() / f.Weight):0.0}cm  歩数 {(game.Cpu.FootworkSteps - steps0) / 8f:0.0}/秒"));
            if (ShowTimeline)
            {
                Console.Write(timeline.ToString());
            }
        }
    }
}

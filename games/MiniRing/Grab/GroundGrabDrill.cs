using System.Numerics;

namespace MiniRing.Grab;

/// <summary>
/// 倒れた相手を掴んで持ち上げ、引きずるドリル（docs/GRAB.md。テスト・Probe・Arena の <c>grablab</c> が同じ物を使う）。
/// 赤（掴む側、標準の体）が、体重の比を変えた青を倒し（意識を失わせたまま床に置く）、近づいて両手で胸を掴み、持ち上げ、引きずる。
/// 掴む側の指令は <see cref="GroundGrab"/>（意図の操作と同じ実行部）だけで、相手の重さで分けない。
/// </summary>
public static class GroundGrabDrill
{
    /// <summary>1 歩の時間 [s]（ホストの 60 Hz。物理は中で 240 Hz に刻む）。</summary>
    public const float Dt = 1f / 60f;

    /// <summary>ドリルの結果。</summary>
    /// <param name="Held">片手でも掴めたか。</param>
    /// <param name="LiftRise">持ち上げた間の相手の重心の上がりの最大 [m]。</param>
    /// <param name="Dragged">引きずった間の相手の重心の水平の動き [m]。</param>
    /// <param name="GrabberStood">掴む側が引きずる間ずっと立っていたか。</param>
    /// <param name="SecondsToHold">近づいて掴むまでの時間 [s]。</param>
    /// <param name="Carried">持ち上げた最後の 1 秒に、掴んだ手が担った相手の体重の割合（<see cref="Fighter.HandLoad"/> ÷ 相手の重さ、平均。1 で全部を手で持った）。</param>
    public readonly record struct Result(bool Held, float LiftRise, float Dragged, bool GrabberStood, float SecondsToHold, float Carried = 0f);

    /// <summary>ドリルの区切り（動画の見出し）。</summary>
    public enum Phase
    {
        Settle,
        Reach,
        Lift,
        Drag,
    }

    /// <summary>
    /// 体重の比 <paramref name="massRatio"/>（身長の 3 乗で変える。<see cref="BodyBuild.MassRatio"/>）の相手で回す。持ち上げは <paramref name="liftSeconds"/> 秒、
    /// 引きずりは胸を少し上げたまま（<paramref name="dragLift"/>）<paramref name="dragSeconds"/> 秒。<paramref name="afterStep"/> は 1 歩ごと（動画）。
    /// <paramref name="grabberFace"/>・<paramref name="downFace"/> は 2 人の顔（null なら名前から）: 倒れ方と足の拍子は頭の重さのわずかな違いで変わるので、替えて独立な標本を取る。
    /// </summary>
    public static Result Run(float massRatio, int seed, float liftSeconds = 3f, float dragSeconds = 8f, float dragLift = 0.8f,
        Action<BoxingGame, Phase, float>? afterStep = null, Action<string>? log = null, GrabTuning? tuning = null, Voxels.FaceSpec? grabberFace = null, Voxels.FaceSpec? downFace = null)
    {
        var script = new ScriptControl();
        var corners = new BoxingCorners("still", _ => new StandGuard(), _ => script, Referee: false, Ring: RingLayout.BalanceStage,
            CpuBody: new BodyBuild(Height: MathF.Cbrt(massRatio)), BreakActions: false, PlayerFaceSpec: grabberFace, CpuFaceSpec: downFace);
        // 足の突っ張りの下限（体の版 146）は切る: このドリルのしきい値は、バックグラウンドの踏みつけが入る 145 までの強さで決めた（掴みの強さを測るドリルで、踏みつけの強さは測らない）。
        using var game = new BoxingGame(FighterTuning.Default with { KickStrutShare = 0f, FloorSupportShare = 0f }, seed: seed, corners: corners);
        var me = game.Player;
        var down = game.Cpu;
        var grab = new GroundGrab(tuning);
        var clock = 0f;
        void Step(Phase phase)
        {
            game.Step(default, Dt);
            clock += Dt;
            afterStep?.Invoke(game, phase, clock);
        }

        script.Next = (s, _) => Idle(s);
        for (var t = 0f; t < 2.5f; t += Dt)
        {
            Step(Phase.Settle);
        }

        down.Knockdown(Vector3.Normalize(me.ChestPosition - down.ChestPosition), permanent: true); // こちらへ倒れる（頭が手前: 脇の下から胸を掴む）
        for (var t = 0f; t < 2.5f; t += Dt)
        {
            Step(Phase.Settle);
        }

        log?.Invoke($"mass me {me.TotalMass:F1} down {down.TotalMass:F1}");
        var any = false;
        var both = false;
        script.Next = (s, dt) =>
        {
            var g = s.Grapple ?? default;
            any = g.HoldingLeft || g.HoldingRight;
            both = g.HoldingLeft && g.HoldingRight;
            return grab.Reach(s, s.OpponentChest, GrabTouch.Of(s.Grapple), dt);
        };
        // 両手が掴むまで（片手が掴んでから 1.5 秒で打ち切り。8 秒で掴めなければ失敗）。
        var since = float.NegativeInfinity;
        var reachTime = 0f;
        for (; reachTime < 8f && !both && (float.IsNegativeInfinity(since) || reachTime - since < 1.5f); reachTime += Dt)
        {
            Step(Phase.Reach);
            if (any && float.IsNegativeInfinity(since))
            {
                since = reachTime;
            }
        }

        log?.Invoke($"held L {me.GrabbedKind(Hand.Left)} R {me.GrabbedKind(Hand.Right)} after {reachTime:F2}s");
        if (!any)
        {
            return new Result(false, 0f, 0f, me.State == FighterState.Standing, reachTime);
        }

        var away = (me.ChestPosition - down.ChestPosition) with { Y = 0f }; // 掴んだ所から自分へ: 後ろへ下がって引く
        away = away.LengthSquared() > 1e-8f ? Vector3.Normalize(away) : me.Frame.Forward * -1f;
        var com0 = down.CenterOfMass.Y;
        var rise = 0f;
        var carried = 0f;
        var carriedSteps = 0;
        var weight = down.TotalMass * -game.World.Gravity.Y;
        script.Next = (s, _) => grab.Hold(s, -away, lift: 1f, move: Vector3.Zero);
        for (var t = 0f; t < liftSeconds; t += Dt)
        {
            Step(Phase.Lift);
            rise = MathF.Max(rise, down.CenterOfMass.Y - com0);
            if (t >= liftSeconds - 1f)
            {
                carried += me.HandLoad / weight;
                carriedSteps++;
            }
        }

        carried /= Math.Max(1, carriedSteps);

        log?.Invoke($"lift {rise:F3} grip {me.GripForce(Hand.Left):F0}/{me.GripForce(Hand.Right):F0} handLoad {me.HandLoad:F0}");
        var start = down.CenterOfMass;
        var stood = me.State == FighterState.Standing;
        script.Next = (s, _) => grab.Hold(s, -away, lift: dragLift, move: away);
        for (var t = 0f; t < dragSeconds; t += Dt)
        {
            Step(Phase.Drag);
            stood &= me.State == FighterState.Standing;
        }

        var moved = down.CenterOfMass - start;
        var dragged = new Vector2(moved.X, moved.Z).Length();
        log?.Invoke($"drag {dragged:F3} grip {me.GripForce(Hand.Left):F0}/{me.GripForce(Hand.Right):F0} holding {me.IsHolding(Hand.Left)}/{me.IsHolding(Hand.Right)}");
        return new Result(true, rise, dragged, stood, reachTime, carried);
    }

    private static FighterCommand Idle(in FighterSense s) => new(Vector3.Zero, s.OpponentChest - s.Self.Origin,
        new HandCommand(AiControl.Guard(Hand.Left, s.ArmReach), false),
        new HandCommand(AiControl.Guard(Hand.Right, s.ArmReach), false));

    /// <summary>ドリルの台本の入力元（1 歩ごとに差し替える関数）。</summary>
    internal sealed class ScriptControl : IFighterControl
    {
        public Func<FighterSense, float, FighterCommand> Next { get; set; } = (_, _) => default;

        public FighterCommand Read(in FighterSense sense, float dt) => Next(sense, dt);
    }
}

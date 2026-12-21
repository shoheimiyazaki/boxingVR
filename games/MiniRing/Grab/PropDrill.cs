using System.Numerics;
using MiniRing.Weapons;

namespace MiniRing.Grab;

/// <summary>
/// 床の物を拾って振り、投げるドリル（docs/GRAB.md。テスト・Arena の <c>grablab --scene props</c> が同じ物を使う）。
/// 赤（素手）の足元の前に物を 1 つ置き、<see cref="PropHandling"/>（意図の操作と同じ実行部）で拾い、強・弱の技で立っている青へ振り、
/// 握ったまま青の胸を狙って投げる（<see cref="PropHandling.ThrowAt"/>）。どの技で振るかは物の形から選ぶ（<see cref="NearestWeapon"/>）。
/// </summary>
public static class PropDrill
{
    /// <summary>1 歩の時間 [s]（ホストの 60 Hz）。</summary>
    public const float Dt = GroundGrabDrill.Dt;


    /// <summary>ドリルの区切り（動画の見出し）。</summary>
    public enum Phase
    {
        Settle,
        PickUp,
        Swing,
        Throw,
    }

    /// <summary>ドリルの結果。</summary>
    /// <param name="Held">拾えたか。</param>
    /// <param name="SecondsToHold">拾うまでの時間 [s]。</param>
    /// <param name="Heavy">強の技（形から選んだ武器の型）。</param>
    /// <param name="SwingTipSpeed">強・弱の振りの間の、物の打つ端の速さの最大 [m/s]。</param>
    /// <param name="Rethrown">握ったまま投げに移り、手を離れたか。</param>
    /// <param name="ReleaseSpeed">放した直後の物の中心の速さ [m/s]（ワールド）。</param>
    /// <param name="ReleaseHandSpeed">放した歩の、握っていた手（右の拳）の速さ [m/s]。</param>
    /// <param name="ThrowDistance">放した所から、物が止まった所までの水平の距離 [m]。</param>
    /// <param name="Mass">物の質量 [kg]。</param>
    public readonly record struct Result(bool Held, float SecondsToHold, PropTechnique Heavy, float SwingTipSpeed, bool Rethrown, float ReleaseSpeed,
        float ReleaseHandSpeed, float ThrowDistance, float Mass);

    /// <summary>
    /// 物 <paramref name="kind"/> で回す。<paramref name="afterStep"/> は 1 歩ごと（動画: 区切りと、今の技の名前）。
    /// </summary>
    public static Result Run(WeaponKind kind, int seed, Action<BoxingGame, Phase, float, string?>? afterStep = null, Action<string>? log = null)
    {
        if (!Weapon.IsProp(kind) && !NearestWeapon.Candidates.Contains(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "拾える物か、型を持つ武器だけ。");
        }

        var script = new GroundGrabDrill.ScriptControl();
        var corners = new BoxingCorners("still", _ => new StandGuard(), _ => script, Referee: false, Ring: RingLayout.BalanceStage,
            PlayerWear: HandWear.None, CpuWear: HandWear.None, BreakActions: false);
        using var game = new BoxingGame(seed: seed, corners: corners);
        var me = game.Player;
        var tuning = game.Tuning;
        var handling = new PropHandling(tuning);
        var clock = 0f;
        string? label = null;
        void Step(Phase phase)
        {
            game.Step(default, Dt);
            clock += Dt;
            afterStep?.Invoke(game, phase, clock, label);
        }

        script.Next = (s, _) => Idle(s);
        for (var t = 0f; t < 0.5f; t += Dt)
        {
            Step(Phase.Settle);
        }

        var prop = Place(game, kind);
        for (var t = 0f; t < 1.5f; t += Dt)
        {
            Step(Phase.Settle);
        }

        var heavy = handling.Technique(kind, heavy: true);
        var light = handling.Technique(kind, heavy: false);
        log?.Invoke($"{kind}: mass {Weapon.MassOf(kind):F2} kg heavy {heavy.Name} light {light.Name} scale {heavy.Scale:F2}");

        var (held, toHold) = PickUp(handling, script, Step, () => label = $"拾う: {kind}", s => s.Prop is { Held: true });
        if (!held)
        {
            return new Result(false, toHold, heavy, 0f, false, 0f, 0f, 0f, Weapon.MassOf(kind));
        }

        var tipSpeed = 0f;
        foreach (var technique in new[] { heavy, light })
        {
            label = $"詰める: {kind}";
            Approach(handling, script, Step, kind);
            label = technique.Name;
            tipSpeed = MathF.Max(tipSpeed, SwingOnce(game, handling, script, Step, technique, prop));
        }

        // 投げ: 握ったまま、技が届く距離から相手の胸を狙って投げる（PropHandling.ThrowAt、離れた所からの練習は ThrowDrill）。
        label = $"詰める: {kind}";
        Approach(handling, script, Step, kind);
        label = $"投げる: {kind}";
        var release = default(Vector3);
        var releaseSpeed = 0f;
        var releaseHand = 0f;
        var time = 0f;
        var released = false;
        handling.Reset();
        script.Next = (s, dt) => handling.ThrowAt(s, s.OpponentChest, time, dt);
        var rethrown = Holds(me, prop);
        for (; time < handling.ThrowSeconds + 2.5f; time += Dt)
        {
            var before = Holds(me, prop);
            var hand = me.GloveVelocity(Hand.Right).Length();
            Step(Phase.Throw);
            if (before && !Holds(me, prop) && !released)
            {
                released = true;
                var state = game.World.GetState(prop.Body.BodyId);
                release = state.Position;
                releaseSpeed = state.LinearVelocity.Length();
                releaseHand = hand;
            }
        }

        var rest = game.World.GetState(prop.Body.BodyId).Position;
        var distance = released ? new Vector2(rest.X - release.X, rest.Z - release.Z).Length() : 0f;
        log?.Invoke($"{kind}: held after {toHold:F2}s tip {tipSpeed:F2} m/s release {releaseSpeed:F2} m/s (hand {releaseHand:F2}) flew {distance:F2} m");
        return new Result(true, toHold, heavy, tipSpeed, rethrown && released, releaseSpeed, releaseHand, distance, Weapon.MassOf(kind));
    }

    /// <summary>赤の前（体の向きに 0.62 m、右へ 0.12 m）の床に、長い向きを前へ向けて物を置く（握る端が手前）。椅子は立てて置く。</summary>
    internal static Weapon Place(BoxingGame game, WeaponKind kind)
    {
        var me = game.Player.Frame;
        var forward = me.Forward with { Y = 0f };
        forward = Vector3.Normalize(forward);
        var yaw = MathF.Atan2(-forward.Z, forward.X); // ローカル X を前へ
        var upright = kind == WeaponKind.Chair;
        var orientation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw) * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, upright ? -MathF.PI / 2f : 0f);
        var half = Weapon.Build(kind).HalfExtents;
        var lift = upright ? half.X : MathF.Min(half.Y, half.Z);
        var right = Vector3.Cross(forward, Vector3.UnitY);
        var at = (me.Origin with { Y = BoxingGame.RingSurfaceHeight + lift + 0.005f }) + (forward * 0.62f) + (right * 0.12f);
        return game.AddWeapon(kind, at, orientation);
    }

    internal static (bool Held, float Seconds) PickUp(PropHandling handling, GroundGrabDrill.ScriptControl script, Action<Phase> step, Action setLabel,
        Func<FighterSense, bool> held)
    {
        setLabel();
        handling.Reset();
        var done = false;
        script.Next = (s, dt) =>
        {
            done = held(s);
            return handling.PickUp(s, dt);
        };
        var t = 0f;
        for (; t < 6f && !done; t += Dt)
        {
            step(Phase.PickUp);
        }

        // 握ったら構えて立つ（借りた武器の構え）。
        for (var settle = 0f; done && settle < 1.2f; settle += Dt)
        {
            step(Phase.PickUp);
        }

        return (done, t);
    }

    /// <summary>技が届く距離まで、構えたまま詰める（4 秒まで）。</summary>
    private static void Approach(PropHandling handling, GroundGrabDrill.ScriptControl script, Action<Phase> step, WeaponKind kind)
    {
        var near = false;
        script.Next = (s, _) =>
        {
            near = Vector2.Distance(new(s.OpponentChest.X, s.OpponentChest.Z), new(s.Self.Origin.X, s.Self.Origin.Z)) <= PropHandling.Range(s, kind);
            return handling.Approach(s, kind);
        };
        for (var t = 0f; t < 4f && !near; t += Dt)
        {
            step(Phase.Swing);
        }
    }

    private static float SwingOnce(BoxingGame game, PropHandling handling, GroundGrabDrill.ScriptControl script, Action<Phase> step, PropTechnique technique, Weapon prop)
    {
        var time = 0f;
        var tip = 0f;
        script.Next = (s, _) => handling.Swing(s, technique, time, s.OpponentChest - s.Self.Origin);
        for (; time < technique.Motion.Duration; time += Dt)
        {
            step(Phase.Swing);
            var state = game.World.GetState(prop.Body.BodyId);
            var arm = Vector3.Transform(Weapon.TipOf(prop.Kind), state.Orientation);
            tip = MathF.Max(tip, (state.LinearVelocity + Vector3.Cross(state.AngularVelocity, arm)).Length());
        }

        script.Next = (s, _) => handling.Guard(s, technique.Prop, s.OpponentChest - s.Self.Origin);
        for (var t = 0f; t < 0.8f; t += Dt)
        {
            step(Phase.Swing);
        }

        return tip;
    }

    /// <summary>赤のどちらかの手が物を握っているか。</summary>
    internal static bool Holds(Fighter me, Weapon prop) =>
        me.WieldedBody(Hand.Right) == prop.Body.BodyId || me.WieldedBody(Hand.Left) == prop.Body.BodyId;

    internal static FighterCommand Idle(in FighterSense s) => new(Vector3.Zero, s.OpponentChest - s.Self.Origin,
        new HandCommand(AiControl.Guard(Hand.Left, s.ArmReach), false),
        new HandCommand(AiControl.Guard(Hand.Right, s.ArmReach), false));
}

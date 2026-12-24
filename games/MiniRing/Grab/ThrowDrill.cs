using System.Numerics;
using MiniRing.Weapons;

namespace MiniRing.Grab;

/// <summary>
/// 離れた所から物を投げて相手に当てる練習（docs/GRAB.md §3.4。テスト・Arena の <c>grablab --scene throw</c> が同じ物を使う）。
/// 赤（素手）が足元の物を拾い（<see cref="PropHandling.PickUp"/>）、立っている青から決めた距離まで構えたまま下がる・詰め、
/// 青の胸を狙って投げる（<see cref="PropHandling.ThrowAt"/>、意図の操作と同じ実行部）。当たったかは物理の接触で見る
/// （物が床に着く前に、青の体のどこかに触れたか）。
/// </summary>
public static class ThrowDrill
{
    /// <summary>1 歩の時間 [s]（ホストの 60 Hz）。</summary>
    public const float Dt = GroundGrabDrill.Dt;

    /// <summary>ドリルの区切り（動画の見出し）。</summary>
    public enum Phase
    {
        Settle,
        PickUp,
        Position,
        Throw,
    }

    /// <summary>1 投の結果。</summary>
    /// <param name="Held">拾えたか。</param>
    /// <param name="Thrown">放したか。</param>
    /// <param name="Hit">物が床に着く前に青の体に触れたか。</param>
    /// <param name="Part">最初に触れた青の部位の体の id（当たらなければ -1）。</param>
    /// <param name="Distance">投げ始めの、赤の肩の中心（体の向きの枠の原点 <c>Fighter.Frame.Origin</c>）から青の胸までの水平の距離 [m]。</param>
    /// <param name="ReleaseSpeed">放した直後の物の中心の速さ [m/s]。</param>
    /// <param name="ImpactSpeed">当たった歩の物の中心の速さ [m/s]（当たらなければ 0）。</param>
    /// <param name="HeightError">物が青の胸の位置（投げた線の上）を過ぎたときの、胸からの高さのずれ [m]（届かずに落ちたら NaN）。</param>
    /// <param name="SideError">同じ所の、投げた線からの横のずれ [m]（右が正。届かなければ NaN）。</param>
    /// <param name="Closest">放した後、物の中心が青の胸にいちばん近づいた距離 [m]。</param>
    public readonly record struct Result(bool Held, bool Thrown, bool Hit, int Part, float Distance, float ReleaseSpeed, float ImpactSpeed, float HeightError,
        float SideError, float Closest);

    /// <summary>
    /// 物 <paramref name="kind"/> を、青から水平に <paramref name="distance"/> [m] 離れた所から投げる。<paramref name="grab"/> は投げの調整値（練習で比べる）。
    /// 種 <paramref name="seed"/> から（種付きの乱数で）、距離のずれ（±0.2 m）・間合いを取る間の横への回り込み・投げる前に構える長さを決める。
    /// 同じ種なら同じ投げ、違う種なら違う投げになる（立っているだけの相手の場面は物理に乱数が無く、場面を種で変えないと練習の種と比べ直しの種が
    /// 同じ投げになったため）。
    /// </summary>
    public static Result Run(WeaponKind kind, float distance, int seed, GrabTuning? grab = null, Action<BoxingGame, Phase, float, string?>? afterStep = null,
        Voxels.FaceSpec? throwerFace = null, Voxels.FaceSpec? targetFace = null)
    {
        var script = new GroundGrabDrill.ScriptControl();
        var corners = new BoxingCorners("still", _ => new StandGuard(), _ => script, Referee: false, Ring: RingLayout.BalanceStage,
            PlayerWear: HandWear.None, CpuWear: HandWear.None, BreakActions: false, PlayerFaceSpec: throwerFace, CpuFaceSpec: targetFace);
        using var game = new BoxingGame(seed: seed, corners: corners);
        var me = game.Player;
        var foe = game.Cpu;
        var handling = new PropHandling(game.Tuning, grab);
        var random = new Random(seed);
        distance += (random.NextSingle() - 0.5f) * 0.4f;
        var circle = (random.NextSingle() - 0.5f) * 1.2f; // 下がる・詰める向きに足す横の向きの割合（正で左へ回る）
        var steady = 0.4f + (random.NextSingle() * 0.5f);
        var clock = 0f;
        string? label = null;
        void Step(Phase phase)
        {
            game.Step(default, Dt);
            clock += Dt;
            afterStep?.Invoke(game, phase, clock, label);
        }

        script.Next = (s, _) => PropDrill.Idle(s);
        for (var t = 0f; t < 0.5f; t += Dt)
        {
            Step(Phase.Settle);
        }

        var prop = PropDrill.Place(game, kind);
        for (var t = 0f; t < 1f; t += Dt)
        {
            Step(Phase.Settle);
        }

        var (held, _) = PropDrill.PickUp(handling, script, _ => Step(Phase.PickUp), () => label = $"拾う: {kind}", s => s.Prop is { Held: true });
        if (!held)
        {
            return new Result(false, false, false, -1, 0f, 0f, 0f, float.NaN, float.NaN, float.PositiveInfinity);
        }

        // 決めた距離まで、構えたまま下がる・詰める（8 秒まで）。着いたら 0.6 秒構えて立つ。
        label = FormattableString.Invariant($"{distance:0.0} m へ");
        var there = false;
        script.Next = (s, _) =>
        {
            var toward = (s.OpponentChest - s.Self.Origin) with { Y = 0f };
            var gap = toward.Length() - distance;
            there = MathF.Abs(gap) < 0.08f;
            var command = handling.Guard(s, kind, toward);
            var radial = Vector3.Normalize(toward) * MathF.Sign(gap);
            var around = Vector3.Cross(Vector3.UnitY, Vector3.Normalize(toward)) * circle;
            return there ? command : command with { MoveWorld = Vector3.Normalize(radial + around) * GrabTuning.Default.CarrySpeed };
        };
        for (var t = 0f; t < 8f && !there; t += Dt)
        {
            Step(Phase.Position);
        }

        script.Next = (s, _) => handling.Guard(s, kind, s.OpponentChest - s.Self.Origin);
        for (var t = 0f; t < steady; t += Dt)
        {
            Step(Phase.Position);
        }

        var start = Flat(foe.ChestPosition - me.Frame.Origin).Length();
        label = FormattableString.Invariant($"投げる: {kind}  {start:0.0} m");
        handling.Reset();
        var time = 0f;
        script.Next = (s, dt) => handling.ThrowAt(s, s.OpponentChest, time, dt);
        var foeParts = new HashSet<int>(foe.AllParts);
        var id = prop.Body.BodyId;
        var thrown = false;
        var landed = false;
        var hitPart = -1;
        var releaseSpeed = 0f;
        var impactSpeed = 0f;
        var closest = float.PositiveInfinity;
        var heightError = float.NaN;
        var sideError = float.NaN;
        var origin = Vector3.Zero;
        var line = Vector3.UnitZ;
        for (; time < handling.ThrowSeconds + 2.5f && hitPart < 0 && !landed; time += Dt)
        {
            var before = PropDrill.Holds(me, prop);
            Step(Phase.Throw);
            var state = game.World.GetState(id);
            if (before && !PropDrill.Holds(me, prop) && !thrown)
            {
                thrown = true;
                releaseSpeed = state.LinearVelocity.Length();
                origin = state.Position;
                line = Vector3.Normalize(Flat(foe.ChestPosition - origin));
                continue;
            }

            if (!thrown)
            {
                continue;
            }

            var chest = foe.ChestPosition;
            closest = MathF.Min(closest, Vector3.Distance(state.Position, chest));
            if (float.IsNaN(heightError) && Vector3.Dot(Flat(state.Position - origin), line) >= Vector3.Dot(Flat(chest - origin), line))
            {
                heightError = state.Position.Y - chest.Y;
                sideError = Vector3.Dot(Flat(state.Position - origin), Vector3.Cross(line, Vector3.UnitY));
            }

            foreach (var c in game.World.Contacts())
            {
                var other = c.A == id ? c.B : c.B == id ? c.A : -1;
                if (other < 0)
                {
                    continue;
                }

                if ((c.A == id && c.StaticB) || (c.B == id && c.StaticA))
                {
                    landed = true;
                }
                else if (foeParts.Contains(other))
                {
                    hitPart = other;
                }
            }

            foreach (var cut in game.RecentCuts)
            {
                var other = cut.A.BodyId == id ? cut.B.BodyId : cut.B.BodyId == id ? cut.A.BodyId : -1;
                if (other >= 0 && foeParts.Contains(other))
                {
                    hitPart = other;
                }
            }

            if (hitPart >= 0)
            {
                impactSpeed = state.LinearVelocity.Length();
            }
        }

        // 当たり・床の後も少し撮る（動画で飛んだ先が見える）。
        if (afterStep is not null)
        {
            label += hitPart >= 0 ? "  当たり" : "  外れ";
            script.Next = (s, _) => PropDrill.Idle(s);
            for (var t = 0f; t < 1.2f; t += Dt)
            {
                Step(Phase.Throw);
            }
        }

        return new Result(true, thrown, hitPart >= 0, hitPart, start, releaseSpeed, impactSpeed, heightError, sideError, closest);
    }

    private static Vector3 Flat(Vector3 v) => v with { Y = 0f };
}

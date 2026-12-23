using System.Numerics;
using MiniRing.Weapons;

namespace MiniRing.Bots;

/// <summary>
/// 銃のボットの判断の値（docs/FIREARMS.md §6。武器の教科書 <see cref="WeaponStyle.Gun"/>、キャラの教育が重なる）。どれも入力の側（間合い・撃ち方・見てから動くまで）で、
/// 弾の速さ・重さ・威力は持たない（CLAUDE.md §1.8）。
/// </summary>
public sealed record GunStyle
{
    /// <summary>保ちたい間合い [m]（胸と胸の水平の距離）。</summary>
    public float Range { get; init; } = 3f;

    /// <summary>この距離より近い相手には、銃を盾にして打つ [m]（撃てる弾があって狙えていれば撃つ）。</summary>
    public float StrikeRange { get; init; } = 1f;

    /// <summary>狙う高さ: 0 = 胸、1 = 頭（間は続いて変わる）。</summary>
    public float AimHigh { get; init; }

    /// <summary>撃ってよいとみる照準のずれ [m]。</summary>
    public float Tolerance { get; init; } = 0.12f;

    /// <summary>1 度に続けて撃つ弾の数と、その後に照準を戻す間 [s]。</summary>
    public int Burst { get; init; } = 3;

    public float BurstRest { get; init; } = 0.3f;

    /// <summary>跳ねを抑える上手さ（0..1、<see cref="GunHandling"/>）。</summary>
    public float RecoilControl { get; init; } = 0.5f;

    /// <summary>相手の動きが目に入ってから狙いに出るまでの遅れ [s]。</summary>
    public float Reaction { get; init; } = 0.15f;

    /// <summary>遅れの間の相手の動きを見越す割合（0 = 見えた所を狙う、1 = 同じ速さで動き続けるとみて狙う）。</summary>
    public float Lead { get; init; } = 0.8f;

    /// <summary>残りがこの割合を下回り、相手が保ちたい間合いより遠ければ、空でなくても込める。</summary>
    public float ReloadBelow { get; init; } = 0.25f;

    public GunStyle Validated()
    {
        WeaponStyle.InRange(Range, 0.5f, 12f, "Gun.Range");
        WeaponStyle.InRange(StrikeRange, 0f, 2f, "Gun.StrikeRange");
        WeaponStyle.InRange(AimHigh, 0f, 1f, "Gun.AimHigh");
        WeaponStyle.InRange(Tolerance, 0.01f, 1f, "Gun.Tolerance");
        WeaponStyle.InRange(Burst, 1, 60, "Gun.Burst");
        WeaponStyle.InRange(BurstRest, 0f, 3f, "Gun.BurstRest");
        WeaponStyle.InRange(RecoilControl, 0f, 1f, "Gun.RecoilControl");
        WeaponStyle.InRange(Reaction, 0f, 1f, "Gun.Reaction");
        WeaponStyle.InRange(Lead, 0f, 1.5f, "Gun.Lead");
        WeaponStyle.InRange(ReloadBelow, 0f, 1f, "Gun.ReloadBelow");
        return this;
    }
}

/// <summary>
/// 銃で戦うボット: 間合いを保ち、遅れて見えた相手を狙って撃ち、空になれば離れながら込め、近づかれたら銃で受けて打つ。狙いのぶれに乱数は使わない
/// （体の揺れ・跳ね・見るまでの遅れから出る）。手順は <see cref="GunHandling"/>（意図操作と同じ）。
/// </summary>
public sealed class GunBot(GunStyle style, int seed) : IFighterControl
{
    /// <summary>歩く速さの指令が 1 になる、間合いのずれ [m]。</summary>
    private const float RangeGain = 0.6f;

    /// <summary>場の縁にこれより近い後ろへは下がらず、横へ回る [m]。</summary>
    private const float EdgeRoom = 0.9f;

    /// <summary>近い相手に、撃てるのに照準が合わない（銃口が押さえられている）のがこれだけ続いたら、1 回打って離す [s]。打つのは 1 往復ぶん。</summary>
    private const float BlockedSeconds = 0.45f;
    private const float ShoveSeconds = 0.75f;

    private readonly GunHandling _handling = new(style.RecoilControl);
    private readonly Queue<(float At, Vector3 Chest, Vector3 Head, Vector3 Velocity)> _seen = [];
    private (Vector3 Chest, Vector3 Head, Vector3 Velocity) _view;
    private float _side = (seed & 1) == 0 ? 1f : -1f;
    private float _time;
    private float _rest;
    private int _burst;
    private int _held = -1;
    private float _blocked;
    private float _shove;

    public GunStyle Style { get; } = style.Validated();

    public GunHandling Handling => _handling;

    public FighterCommand Read(in FighterSense sense, float dt)
    {
        _time += dt;
        Look(sense);
        if (sense.SelfFirearm is not { } gun)
        {
            return new StandGuard().Read(sense, dt); // 握りが戻るまでの間（失えば DisarmedFallback が拳へ代える）
        }

        var self = sense.Self.Origin;
        var to = (_view.Chest - self) with { Y = 0f };
        var distance = to.Length();
        var face = distance > 1e-3f ? to / distance : sense.Self.Rotate(Vector3.UnitZ);
        var standing = sense.OpponentAlive;
        var target = standing || sense.MayStrikeDowned;

        if (!gun.BarrelIntact)
        {
            // 銃身が曲がった・折れた銃は撃てない: 放して拳で戦う。
            var dropped = _handling.Drive(sense, gun, new GunIntent(null, false, false), Vector3.Zero, face, dt);
            return dropped with { Left = dropped.Left with { LetGo = true }, Right = dropped.Right with { LetGo = true } };
        }

        CountBurst(gun, dt);
        var low = gun.Rounds <= Style.ReloadBelow * gun.Spec.Capacity && distance > Style.Range;
        var topUp = gun.Spec.Feed != FeedKind.Chambers && (low || (!standing && !gun.Full && !target)); // 開くと残りの弾も落ちる銃は、撃ち尽くしてから開く
        var reload = GunHandling.Empty(gun) || topUp
            || (_handling.Reloading != GunHandling.Stage.None && !gun.Full && !((gun.Chambered || GunHandling.PartLoaded(gun)) && distance < Style.StrikeRange * 1.5f));
        var ready = GunHandling.Loaded(gun) && _handling.Reloading is (GunHandling.Stage.None or GunHandling.Stage.Regrip);
        var move = Move(sense, face, distance, gun.LineClear, ready);
        var near = standing && distance < Style.StrikeRange;
        _blocked = near && ready && _handling.AimError > Style.Tolerance ? _blocked + dt : 0f;
        _shove = _blocked > BlockedSeconds ? ShoveSeconds : _shove - dt;
        if (near && (!ready || _shove > 0f))
        {
            return _handling.Strike(sense, gun, Vector3.Lerp(_view.Chest, _view.Head, 0.8f), Threat(sense), move, face, dt);
        }

        var speed = _view.Velocity * (Style.Reaction * Style.Lead);
        var aim = Vector3.Lerp(_view.Chest, _view.Head, Style.AimHigh) + speed;
        var fire = target && gun.LineClear && _rest <= 0f;
        return _handling.Drive(sense, gun, new GunIntent(target ? aim : null, fire, reload, Style.Tolerance), move, face, dt);
    }

    public void CarryOver(IFighterControl previous)
    {
    }

    /// <summary>見えた相手を、遅れて使う（<see cref="GunStyle.Reaction"/>）。</summary>
    private void Look(in FighterSense sense)
    {
        _seen.Enqueue((_time, sense.OpponentChest, sense.OpponentHead, sense.OpponentVelocity));
        while (_seen.Count > 1 && _seen.Peek().At <= _time - Style.Reaction)
        {
            var s = _seen.Dequeue();
            _view = (s.Chest, s.Head, s.Velocity);
        }

        if (_view.Chest == default)
        {
            _view = (sense.OpponentChest, sense.OpponentHead, sense.OpponentVelocity);
        }
    }

    /// <summary>続けて撃った数を、弾の減りから数える。</summary>
    private void CountBurst(in FirearmSense gun, float dt)
    {
        _rest -= dt;
        var held = gun.Rounds + (gun.Chambered && !gun.Spent ? 1 : 0);
        if (held < _held && ++_burst >= Style.Burst)
        {
            (_burst, _rest) = (0, Style.BurstRest);
        }

        _held = held;
    }

    /// <summary>相手の両拳（と握った物）のうち、速く近づいてくるほうの所。銃をかざす所を決める。</summary>
    private static Vector3 Threat(in FighterSense sense)
    {
        var chest = sense.SelfHead;
        float Closing(GloveSense g) => Vector3.Dot(g.Velocity, Vector3.Normalize(chest - g.Position + new Vector3(0f, 1e-4f, 0f))) - Vector3.Distance(chest, g.Position);
        return Closing(sense.OpponentLeft) > Closing(sense.OpponentRight) ? sense.OpponentLeft.Position : sense.OpponentRight.Position;
    }

    /// <summary>足: 間合いを保つ。後ろが場の縁なら横へ回り、間に物があれば見える所まで横へ。</summary>
    private Vector3 Move(in FighterSense sense, Vector3 face, float distance, bool clear, bool ready)
    {
        // 撃てない間（込めている）は、いつもより 1 m 遠くへ。
        var error = distance - Style.Range - (ready ? 0f : 1f);
        var pace = Math.Clamp(error / RangeGain, -1f, 1f);
        if (MathF.Abs(error) < 0.25f)
        {
            pace = 0f; // 足を止めて撃つ
        }

        var side = Vector3.Cross(Vector3.UnitY, face);
        var strafe = clear ? 0f : 0.8f;
        if (pace < 0f && sense.Terrain is null)
        {
            var from = (sense.Self.Origin - sense.Arena.Center) with { Y = 0f };
            var room = sense.Arena.Half - MathF.Max(MathF.Abs(from.X), MathF.Abs(from.Z));
            var outward = MathF.Max(0f, Vector3.Dot(-face, from) / MathF.Max(0.3f, from.Length()));
            var pinned = outward * Math.Clamp(1f - (room / EdgeRoom), 0f, 1f);
            if (pinned > 0.05f)
            {
                // 縁に着いた時の回る向き: 場の中心がある側。
                var inward = Vector3.Dot(-from, side);
                if (MathF.Abs(inward) > 0.3f)
                {
                    _side = MathF.Sign(inward);
                }

                strafe = MathF.Max(strafe, pinned);
                pace *= 1f - pinned;
            }
        }

        return (face * pace) + (side * (_side * strafe));
    }
}

using System.Numerics;
using MiniRing.Bots;
using MiniRing.Motion;
using MiniRing.Weapons;

namespace MiniRing.Training;

/// <summary>
/// 頭へ振り下ろす打ち手（決まった経路。<c>stancelab</c> と Studio の「打ち込み」で、構えの守りを測る標的）。
/// 相手の頭の位置に合わせて間合いと握りの高さを取り、刃を立てて中段で待ち → 頭の上へ振りかぶり → 頭へ振り下ろす。
/// 目標（握りの位置・刃の向き）を渡すだけで、体はバネで追う（姿勢は書き込まない）。打つ速さは、振り下ろしの目標を動かす時間
/// （<see cref="Downswing"/>）と、頭への奥行き（<see cref="Through"/>）で決まる。実際に当たった速さは打撃の記録（<c>WeaponHits.Speed</c>）で見る。
/// <para>始めの打ちは fireAt（時刻）か <see cref="Fire"/>（呼ぶたび 1 回）で出す。打ったあとは構えに戻り、次の合図を待つ。</para>
/// </summary>
public sealed class ChopAttacker(WeaponKind weapon, float downswing, float lateral = 0f, float through = ChopAttacker.DefaultThrough, float fireAt = -1f) : IFighterControl
{
    /// <summary>頭の中心から奥へ打ち抜く量 [腕の長さ]。</summary>
    public const float DefaultThrough = 0.45f;

    /// <summary>始めの打ちを出す時刻の既定 [s]（それまでに間合いを詰める）。</summary>
    public const float DefaultFireAt = 3.6f;

    private const float RaiseSeconds = 0.45f;
    private const float HoldSeconds = 0.15f;
    private const float RecoverSeconds = 0.8f;
    private const float ApproachSeconds = 3.6f;  // 始めに間合いを詰める時間。詰め終わると足を止めて待つ（合図はそのあと）
    private const float ReapproachSeconds = 1.5f; // 打ったあとに構えへ戻ってから、間合いを取り直す時間
    private const float StrikeHoldSeconds = 0.5f; // 振り下ろしの目標へ着いたあと、当たり・受けを見て待つ時間
    private const float StrikeElevation = -0.3f; // 打つときの刃の向き（水平から下へ [rad]）
    private const float AimDown = -0.1f;        // 狙いの高さ（頭の中心から [腕の長さ]）
    private const float StrikeForward = 0.5f;    // 打つときの握りの前（腕の長さ）

    /// <summary>1 回の打ちの結果（頭に当たった / 頭以外に当たった / 構えの刀で受けた / 外れ）。</summary>
    public enum Outcome { None, HeadHit, BodyHit, Blocked, Miss }

    private enum Phase { Ready, Raise, Hold, Strike, Recover }

    private readonly float _spacing = FormSwordsman.Spacing(weapon);
    private float _t;
    private float _phaseT;
    private float _approachLeft = ApproachSeconds;
    private Phase _phase = Phase.Ready;
    private int _fireRequests;
    private bool _fired;
    private BoxingGame? _game;
    private Fighter? _self;
    private Fighter? _victim;
    private float _peak;
    private float _headSpeed;
    private BodyPartKind? _bodyPart;
    private bool _clash;
    private HashSet<object>? _mine;

    /// <summary>振り下ろしの目標を動かす時間 [s]。</summary>
    public float Downswing { get; set; } = downswing;

    /// <summary>頭の中心から奥へ打ち抜く量 [腕の長さ]。</summary>
    public float Through { get; set; } = through;

    /// <summary>間合いの取り方 [m]。正で遠く、負で近く立つ（0 は、握りが体の前 0.5 腕のところで刃先が頭に届く間合い）。</summary>
    public float Standoff { get; set; }

    /// <summary>振り下ろしの間、体のバネ（脚の沈み・胴のひねり）のエネルギーを手へ移す割合（0..1、<see cref="HandCommand.Spring"/>）。体が持っている分までで、移した分だけ体は止まる。</summary>
    public float Spring { get; set; }

    /// <summary>振り下ろしの間、相手へ踏み込む強さ（歩く指令 0..1）。体の動きが刃先の速さに足される。</summary>
    public float Lunge { get; set; }

    /// <summary>打つ刃先の速さの目標 [m/s]。0 なら <see cref="Downswing"/> のまま。0 より大きいと、1 回打つごとに実測の最大の速さとの比で <see cref="Downswing"/> を直す
    /// （目標が武器の出せる上限を越えていれば、<see cref="Downswing"/> が下限に張り付いて上限のまま）。</summary>
    public float TargetTipSpeed { get; set; }

    /// <summary>直近の打ちの、刃先の最大の速さ [m/s]（打っている間の実測）。</summary>
    public float LastPeakTip { get; private set; }

    /// <summary>直近の打ちが頭に当たった速さ [m/s]（当たらなければ 0）。</summary>
    public float LastHeadSpeed { get; private set; }

    /// <summary>直近の打ちで最初に当たった部位（頭以外に当たったときの腕・胴など。当たらなければ null）。</summary>
    public BodyPartKind? LastBodyPart { get; private set; }

    /// <summary>直近の打ちの結果。</summary>
    public Outcome Last { get; private set; }

    /// <summary>打った回数と、頭に当たった・受けられた・外れた回数。</summary>
    public (int Shots, int HeadHits, int Blocked, int Misses, int BodyHits) Tally { get; private set; }

    /// <summary>世界・自分・標的（構えを取る側）を結ぶ。実測（刃先の速さ・当たり・受け）に要る。</summary>
    public void Bind(BoxingGame game, Fighter self, Fighter victim) => (_game, _self, _victim) = (game, self, victim);

    /// <summary>振りかぶり始めた時刻 [s]（まだなら -1）。</summary>
    public float WindupAt { get; private set; } = -1f;

    /// <summary>振り下ろしの目標を動かし始めた時刻 [s]（まだなら -1）。</summary>
    public float StrikeAt { get; private set; } = -1f;

    /// <summary>振りかぶり始めの時点の、あるべき間合いとのずれ [m]。</summary>
    public float ReachMiss { get; private set; }

    /// <summary>今、振りかぶり〜振り下ろしの最中か。</summary>
    public bool Attacking => _phase is not Phase.Ready and not Phase.Recover;

    /// <summary>構えで待っていて、次の合図を受けられる。</summary>
    public bool Idle => _phase == Phase.Ready && Volatile.Read(ref _fireRequests) == 0;

    /// <summary>1 回打つ（構えで待っているときだけ効く。別スレッドから呼んでよい）。</summary>
    public void Fire() => Interlocked.Increment(ref _fireRequests);

    public FighterCommand Read(in FighterSense sense, float dt)
    {
        _t += dt;
        _phaseT += dt;
        var reach = sense.ArmReach;
        var head = sense.Self.WorldToLocal(sense.OpponentHead) / reach;
        var tip = (Weapon.TipOf(weapon).X - Weapon.GripOf(weapon).X) / reach;
        var bladeStrike = SwordForms.Direction(0f, StrikeElevation);
        var aim = head + new Vector3(0f, AimDown, Through); // 頭の中心より少し下・奥を狙い、振りの途中で頭の上から当たるようにする
        var strikeHand = new Vector3(aim.X + (lateral / reach), aim.Y - (bladeStrike.Y * tip), aim.Z - (bladeStrike.Z * tip));

        if (_phase == Phase.Ready && ((fireAt >= 0f && !_fired && _t >= fireAt) || (_fireRequests > 0 && _approachLeft <= 0f)))
        {
            if (_fireRequests > 0)
            {
                Interlocked.Decrement(ref _fireRequests);
            }

            _fired = true;
            Enter(Phase.Raise);
            WindupAt = _t;
            StrikeAt = -1f;
            ReachMiss = (strikeHand.Z - StrikeForward) * reach;
        }

        // 間合い: 構えで待っている間だけ詰める（振りかぶり〜打ちの最中は足を止める）。
        var move = Vector3.Zero;
        _approachLeft = _phase is Phase.Ready or Phase.Recover ? _approachLeft - dt : _approachLeft;
        if ((_phase is Phase.Ready or Phase.Recover) && (_approachLeft > 0f || fireAt >= 0f))
        {
            var dz = ((strikeHand.Z - StrikeForward) * reach) - Standoff; // 正 = 遠すぎる（前へ詰める）
            var toward = sense.OpponentChest - sense.Self.Origin;
            toward.Y = 0f;
            move = toward.LengthSquared() > 1e-6f ? Vector3.Normalize(toward) * Math.Clamp(dz * 3f, -1f, 1f) : Vector3.Zero;
        }

        if (_phase is Phase.Strike or Phase.Hold && Lunge > 0f)
        {
            var ahead = sense.OpponentChest - sense.Self.Origin;
            ahead.Y = 0f;
            move = ahead.LengthSquared() > 1e-6f ? Vector3.Normalize(ahead) * Lunge : Vector3.Zero;
        }

        var readyBlade = SwordForms.Direction(0f, 1.2f); // 構えは刃を立てて持つ（振りかぶりへ上げる間に、相手の頭を掃かない）
        var ready = SwordForms.Block(new Vector3(0.1f, 0.25f, 0.35f), readyBlade, SwordForms.EdgeFor(readyBlade, 0f), _spacing);
        var windupHand = new Vector3(0f, strikeHand.Y + 0.55f, 0.1f);
        var windupBlade = SwordForms.Direction(MathF.PI, 0.8f);
        var windup = SwordForms.Block(windupHand, windupBlade, SwordForms.EdgeFor(windupBlade, 0f), _spacing);
        var strike = SwordForms.Block(new Vector3(strikeHand.X, strikeHand.Y, StrikeForward), bladeStrike, SwordForms.EdgeFor(bladeStrike, 0f), _spacing);

        var frame = ready;
        switch (_phase)
        {
            case Phase.Raise:
                frame = Mix(ready, windup, Smooth(_phaseT / RaiseSeconds));
                if (_phaseT >= RaiseSeconds) { Enter(Phase.Hold); }
                break;
            case Phase.Hold:
                frame = windup;
                if (_phaseT >= HoldSeconds)
                {
                    Enter(Phase.Strike);
                    StrikeAt = _t;
                }

                break;
            case Phase.Strike:
                frame = Mix(windup, strike, Math.Clamp(_phaseT / Downswing, 0f, 1f));
                if (_phaseT >= Downswing + StrikeHoldSeconds) { Finish(); Enter(Phase.Recover); }
                break;
            case Phase.Recover:
                frame = Mix(strike, ready, Smooth(_phaseT / RecoverSeconds));
                if (_phaseT >= RecoverSeconds) { Enter(Phase.Ready); _approachLeft = ReapproachSeconds; }
                break;
            default:
                break;
        }

        var face = sense.OpponentChest - sense.Self.Origin;
        face.Y = 0f;
        face = face.LengthSquared() > 1e-6f ? Vector3.Normalize(face) : sense.Self.Forward;
        var command = MotionImitation.ToCommand(frame, sense, face, 0f, 1f, 0.5f, move) with { Stance = SwordForms.KatanaFeet };
        return _phase == Phase.Strike && Spring > 0f ? command with { Right = command.Right with { Spring = Spring } } : command;
    }

    /// <summary>打っている間の実測: 刃先の最大の速さ・頭への当たり・構えの刀への触れ。世界を 1 歩進めるたびに呼ぶ（当たりの記録はその歩の間しかない）。</summary>
    public void Observe()
    {
        if (_game is not { } game || _self is not { } self || _victim is not { } victim || _phase != Phase.Strike)
        {
            return;
        }

        if (game.WeaponOf(self) is { } mine)
        {
            var state = game.World.GetState(mine.Body.BodyId);
            var tip = Vector3.Transform(Weapon.TipOf(weapon), state.Orientation);
            _peak = MathF.Max(_peak, (state.LinearVelocity + Vector3.Cross(state.AngularVelocity, tip)).Length());
            _mine ??= [mine.Body];
            if (game.WeaponOf(victim) is { } theirs)
            {
                foreach (var cut in game.RecentCuts)
                {
                    if (cut.SnappedFor(mine.Body) is { } piece)
                    {
                        _mine.Add(piece);
                    }
                }

                _clash |= game.RecentCuts.Any(c => (_mine.Contains(c.A) && c.B == theirs.Body) || (_mine.Contains(c.B) && c.A == theirs.Body));
            }
        }

        foreach (var hit in game.WeaponHits)
        {
            if (!ReferenceEquals(hit.Attacker, self) || !ReferenceEquals(hit.Victim, victim))
            {
                continue;
            }

            if (hit.Part == BodyPartKind.Head && _headSpeed <= 0f)
            {
                _headSpeed = hit.Speed;
            }
            else if (hit.Part != BodyPartKind.Head)
            {
                _bodyPart ??= hit.Part;
            }
        }
    }

    /// <summary>1 回の打ちを締める: 結果を記録し、目標の速さがあれば <see cref="Downswing"/> を直す。</summary>
    private void Finish()
    {
        LastPeakTip = _peak;
        LastHeadSpeed = _headSpeed;
        LastBodyPart = _bodyPart;
        Last = _headSpeed > 0f ? Outcome.HeadHit : _bodyPart is not null ? Outcome.BodyHit : _clash ? Outcome.Blocked : Outcome.Miss;
        var (shots, heads, blocks, misses, bodies) = Tally;
        Tally = (shots + 1, heads + (Last == Outcome.HeadHit ? 1 : 0), blocks + (Last == Outcome.Blocked ? 1 : 0), misses + (Last == Outcome.Miss ? 1 : 0), bodies + (Last == Outcome.BodyHit ? 1 : 0));
        if (TargetTipSpeed > 0f && _peak > 0.5f)
        {
            // 速すぎれば長く、遅すぎれば短く。目標を動かす時間を、速さの比の 0.7 乗だけ変える（1 回で大きく振れないように）。
            Downswing = Math.Clamp(Downswing * MathF.Pow(_peak / TargetTipSpeed, 0.7f), MinDownswing, MaxDownswing);
        }

        (_peak, _headSpeed, _clash, _bodyPart) = (0f, 0f, false, null);
        _mine = null;
    }

    private const float MinDownswing = 0.03f;
    private const float MaxDownswing = 0.6f;

    private void Enter(Phase phase)
    {
        _phase = phase;
        _phaseT = 0f;
    }

    private static float Smooth(float u) => u <= 0f ? 0f : u >= 1f ? 1f : u * u * (3f - (2f * u));

    private static MotionFrame Mix(MotionFrame a, MotionFrame b, float u)
    {
        var blade = SwordForms.Slerp(a.Blade, b.Blade, u);
        var edge = SwordForms.Slerp(a.Edge, b.Edge, u);
        return new MotionFrame(Vector3.Lerp(a.Right, b.Right, u), Vector3.Lerp(a.Left, b.Left, u), blade, SwordMotion.Perpendicular(edge, blade), Vector3.Zero, 0f, Vector3.Zero);
    }
}

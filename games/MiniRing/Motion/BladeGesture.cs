using System.Numerics;
using MiniRing.Bots;
using MiniRing.Weapons;

namespace MiniRing.Motion;

/// <summary>
/// 向きで振る・受ける武器の操作（2026-12-28）: 攻めを押している間は <c>aim</c>（画面の右・上が正、長さ 1 まで）の側へ振りかぶり、離すと反対側へ斬り抜く。
/// 守りを押している間は <c>aim</c> の側から来る打ちの道に、刃を置いておく（<see cref="Ward"/>。向きが無ければ、相手の刃の先がある側）。
/// 向きの種類（面・胴・袈裟…）では分けず、振りかぶり・斬り・受けとも向きの連続の式。出すのは目標だけで、体と武器は物理で追う。
/// </summary>
public sealed class BladeGesture(WeaponKind weapon)
{
    /// <summary>振りかぶり・受け・構えへ、目標を動かす速さ: 手 [腕の長さ/s] と刃の向き [rad/s]。教科書の守り（HandSpeed 7.15・TurnSpeed 11.9）の内。</summary>
    private const float HandSpeed = 5f;
    private const float TurnSpeed = 9f;

    /// <summary>これより短い向きで離すと、振らずに突く（向きを選んでいない）。</summary>
    public const float ThrustBelow = 0.3f;

    /// <summary>斬りの時間 [s]（型の時計。実際は <see cref="SwordStance.Rate"/> 倍で進む）: 振りかぶり → 振り抜き → 止め → 構え。袈裟の型（0.25 + 0.2 s）と同じ長さ。</summary>
    private const float CutSeconds = 0.45f;
    private const float HoldSeconds = 0.25f; // 体は目標より 0.1 s ほど遅れて抜けるので、抜ききるまで待つ
    private const float ReturnSeconds = 0.5f;
    private const float FrameTime = 1f / 60f;

    /// <summary>振りかぶりの形が取れたとみなす、手の残り [腕の長さ]と刃の残り [rad]（取れるまで斬り始めない: 短く押しても振りかぶってから斬る）。</summary>
    private const float ReadyHand = 0.12f;
    private const float ReadyTurn = 0.3f;

    private readonly MotionFrame _guard = FormSwordsman.Guard(weapon);
    private readonly float _spacing = FormSwordsman.Spacing(weapon);
    private MotionFrame _now = FormSwordsman.Guard(weapon);
    private SwordMotion? _strike;
    private float _time;
    private Vector2? _pending;
    private Vector2? _queued;
    private bool _attackHeld;
    private Vector2 _aim;

    /// <summary>今出している斬り・突き（無ければ null）。</summary>
    public SwordMotion? Strike => _strike;

    /// <summary>今の目標の構え（体フレーム、腕の長さ = 1）。</summary>
    public MotionFrame Pose => _now;

    /// <summary>ほかの経路（型）が動かした姿勢から続ける。</summary>
    public void Adopt(MotionFrame frame)
    {
        Cancel();
        _now = frame;
    }

    /// <summary>斬り・振りかぶりをやめる（今の姿勢から、次の目標へ動く）。</summary>
    public void Cancel()
    {
        _strike = null;
        _pending = null;
        _queued = null;
        _attackHeld = false;
    }

    /// <summary>1 歩ぶん進めた指令。移動・頭・ステップは <paramref name="basis"/> のまま、武器の手（と斬りの間の踏み込み・前傾）を重ねる。</summary>
    public FighterCommand Read(in FighterSense sense, in FighterCommand basis, bool attack, bool guard, Vector2 aim, float dt)
    {
        var limited = aim.LengthSquared() > 1f ? Vector2.Normalize(aim) : aim;
        if (guard)
        {
            Cancel();
            Toward(Ward(InBody(limited.Length() >= ThrustBelow ? Vector2.Normalize(limited) : Watch(sense))), dt);
        }
        else
        {
            Attack(attack, limited, dt);
        }

        var tuning = FighterTuning.Default;
        var held = MotionImitation.ToCommand(_now, sense, basis.FaceDirection, _strike is null ? 0f : SwordStance.Rate, tuning.WalkSpeed, tuning.MaxTorsoTwistRadians, basis.MoveWorld);
        return basis with
        {
            Left = held.Left,
            Right = held.Right,
            TwistBias = held.TwistBias,
            HeadOffset = _strike is null ? basis.HeadOffset : held.HeadOffset + basis.HeadOffset,
            MoveWorld = held.MoveWorld.LengthSquared() > 1f ? Vector3.Normalize(held.MoveWorld) : held.MoveWorld,
        };
    }

    private void Attack(bool attack, Vector2 aim, float dt)
    {
        // 振り抜いた後（構えへ戻る間）は、次の振りかぶりへ移れる。
        var free = _strike is null || _time >= CutSeconds;
        if (attack && (free || _attackHeld))
        {
            _strike = null;
            _pending = null;
            _queued = null;
            _attackHeld = true;
            _aim = aim;
            Toward(Windup(aim), dt);
            return;
        }

        if (_attackHeld)
        {
            _attackHeld = false;
            _pending = _aim;
        }

        // 斬っている間に押して離した次の一振りは、振り抜いた後に出す（素手の先行入力と同じ）。
        if (attack) { _queued = aim; }
        else if (free && _queued is { } next)
        {
            _queued = null;
            _strike = null;
            _pending = next;
        }

        if (_pending is { } ready)
        {
            var goal = Windup(ready);
            Toward(goal, dt);
            if (ready.Length() < ThrustBelow || (Vector3.Distance(_now.Right, goal.Right) < ReadyHand && Angle(_now.Blade, goal.Blade) < ReadyTurn))
            {
                _pending = null;
                _time = 0f;
                _strike = ready.Length() < ThrustBelow ? FormSwordsman.PlayerForms(weapon).Light : Cut(_now, ready);
            }

            return;
        }

        if (_strike is { } strike)
        {
            _time += dt * SwordStance.Rate;
            _now = strike.Sample(_time);
            if (_time >= strike.Duration) { _strike = null; }
            return;
        }

        Toward(_guard, dt);
    }

    /// <summary>画面の向き（右・上）→ 体フレームの向き（+X は左）。</summary>
    private static Vector3 InBody(Vector2 aim) => new(-aim.X, aim.Y, 0f);

    /// <summary>
    /// 振りかぶり: 刃の先を <paramref name="aim"/> の側の後ろへ、手もその側へ。真下の側では後ろへ倒さず前下へ（真下に向けると先が床を突く）、斜め上は袈裟の型と同じだけ立て、真上ではほぼ立てる（面の型の仰角 1.45 rad。倒しすぎると腕が支えきれず背中へ落ち、振り出しが遅れた）。向きが短いほど構えに近い。
    /// 係数は、面・袈裟・逆袈裟・斬り上げの型（<see cref="SwordForms"/>）の振りかぶりの手と刃の向きを 1 つの式で通るように決めた。
    /// </summary>
    public MotionFrame Windup(Vector2 aim)
    {
        var length = MathF.Min(1f, aim.Length());
        if (length < 1e-3f) { return _guard; }
        var d = InBody(aim / aim.Length());
        var (up, down) = (MathF.Max(0f, d.Y), MathF.Max(0f, -d.Y));
        var blade = Vector3.Normalize(new Vector3(d.X * (1f - (0.85f * up)), d.Y, (-0.3f * (1f - (0.6f * up * up) - (down * down))) + (0.9f * down * down)));
        var hand = new Vector3(-0.1f + (d.X * 0.25f), -0.1f + (d.Y * 0.5f), 0.35f + (0.1f * MathF.Max(0f, -d.Y)));
        var raised = Posed(hand, blade, -d) with { Twist = 0.3f * d.X };
        return Between(_guard, raised, Smooth(length));
    }

    /// <summary>斬り: 今の姿勢から、<paramref name="aim"/> の反対側へ、刃の先が正面を通って抜ける。手は途中で前へ伸びる。</summary>
    private SwordMotion Cut(MotionFrame start, Vector2 aim)
    {
        var d = InBody(Vector2.Normalize(aim));
        var end = Posed(new Vector3(-0.08f - (d.X * 0.25f), -0.2f - (d.Y * 0.3f), 0.7f), Vector3.Normalize(Vector3.UnitZ - (d * 0.75f)), -d) with { Twist = -0.3f * d.X };
        var (cut, hold, back) = ((int)MathF.Round(CutSeconds / FrameTime), (int)MathF.Round(HoldSeconds / FrameTime), (int)MathF.Round(ReturnSeconds / FrameTime));
        var frames = new MotionFrame[cut + hold + back + 1];
        for (var i = 0; i < frames.Length; i++)
        {
            if (i <= cut)
            {
                var s = MathF.Pow(i / (float)cut, 1.5f); // 振り抜きまで加速し続ける（止めは構えへ戻る間が受け持つ）
                var bulge = MathF.Sin(MathF.PI * s);
                var hand = Vector3.Lerp(start.Right, end.Right, s) + new Vector3(0f, 0f, 0.35f * bulge);
                frames[i] = Posed(hand, SwordForms.Slerp(start.Blade, end.Blade, s), end.Edge) with
                {
                    Twist = float.Lerp(start.Twist, end.Twist, s),
                    Head = new Vector3(0f, 0f, 0.12f * s),
                    Velocity = new Vector3(0f, 0f, 1.6f * bulge),
                };
            }
            else
            {
                var s = Smooth((i - cut - hold) / (float)back);
                var frame = Between(end, _guard, s);
                frames[i] = frame with { Head = new Vector3(0f, 0f, 0.12f * (1f - s)) };
            }
        }

        AlignEdges(frames, start.Edge, cut);
        return new SwordMotion("gesture-cut", FrameTime, frames);
    }

    /// <summary>斬る間の刃筋を、刃の先の動きの面へ合わせる（型と同じ <see cref="SwordMotion.FollowCut"/>）。</summary>
    private static void AlignEdges(MotionFrame[] frames, Vector3 edge, int cut)
    {
        var blades = frames.Take(cut + 1).Select(f => f.Blade).ToArray();
        var tips = new Vector3[blades.Length];
        for (var i = 0; i < tips.Length; i++)
        {
            var (p, q) = (Math.Max(0, i - 1), Math.Min(tips.Length - 1, i + 1));
            tips[i] = (frames[q].Right + (blades[q] * 1.7f) - frames[p].Right - (blades[p] * 1.7f)) / ((q - p) * FrameTime);
        }

        var edges = new Vector3[blades.Length];
        edges[0] = edge;
        SwordMotion.FollowCut(blades, tips, edges, moving: 2f, follow: 0.3f);
        for (var i = 0; i < edges.Length; i++) { frames[i] = frames[i] with { Edge = edges[i] }; }
    }

    /// <summary>
    /// 向きを選んでいないときに見る側（画面の向き）: 相手の刃の先が、自分の頭の高さの前から見てどちら側にあるか（振りかぶった側から来る）。
    /// 先が真ん中の近くにあるうちは、いちばん多い上。
    /// </summary>
    private static Vector2 Watch(in FighterSense sense)
    {
        var tip = sense.OpponentBlade.Present ? sense.OpponentBlade.Point ?? sense.OpponentBlade.Tip : sense.OpponentHead;
        var local = sense.Self.WorldToLocal(tip) / sense.ArmReach;
        var side = new Vector2(-local.X, MathF.Max(0f, local.Y) + 0.6f);
        return Vector2.Normalize(side);
    }

    /// <summary>
    /// 置く受け: <paramref name="d"/>（体フレーム）の側から来る打ちの道を、刃で横切る。刃は来る向きに直角、手は狙われる線の外側の端。
    /// 上なら握りを額の前へ上げて刃を横たえ、左右なら手をその側へ寄せて刃を立てる。
    /// 相手の振りを読んでから置くボットの解（<see cref="WeaponDefense.Parry"/>）は、読み始めが当たる 0.07 s 前（docs/WEAPON_DEFENSE.md §23）で間に合わず、
    /// 5 つの向きから斬る相手のドリルで被弾が減らなかった（立つだけ 33、解 42、置く受け 20）。だから押している間ずっと置いておく。
    /// </summary>
    private MotionFrame Ward(Vector3 d)
    {
        var across = new Vector3(-d.Y, d.X, 0f);
        across *= Ease(across) >= Ease(-across) ? 1f : -1f;
        var blade = Vector3.Normalize(across + (Vector3.UnitZ * 0.35f));
        var center = new Vector3(d.X * 0.3f, 0.1f + (d.Y * 0.45f), 0.75f); // 刃の中ほどを置く所
        var hand = center - (blade * 0.4f);
        return Posed(hand, blade, Vector3.Normalize(d + Vector3.UnitZ));

        // 横切る刃の 2 つの向きのうち、体が支えやすい方: 切っ先が上（手より先が重いので、下げた側は腕が負ける）、真上の受けでは柄が左手の側（左手が柄の端）、同じくらいなら今の刃に近い方。
        float Ease(Vector3 v) => v.Y - (0.15f * v.X) + (0.3f * Vector3.Dot(v, _now.Blade));
    }

    /// <summary>右手・刃の向き・刃の側から 1 つの姿勢（左手は柄の上、片手の武器なら構えの左手のまま。刃は体に触れない所へ傾ける）。</summary>
    private MotionFrame Posed(Vector3 right, Vector3 blade, Vector3 edge)
        => SelfClearance.Adopted.Keep(WithLead(SwordForms.Block(right, blade, edge, _spacing)), 1.7f);

    private MotionFrame WithLead(MotionFrame frame) => _spacing == 0f ? frame with { Left = _guard.Left, LeftFacing = _guard.LeftFacing } : frame;

    /// <summary>目標の姿勢を <paramref name="goal"/> へ、手と刃の速さの上限の内で動かす（一度に跳ばさない）。</summary>
    private void Toward(MotionFrame goal, float dt)
    {
        var hand = Vector3.Distance(_now.Right, goal.Right) / HandSpeed;
        var turn = Angle(_now.Blade, goal.Blade) / TurnSpeed;
        var needed = MathF.Max(hand, turn);
        _now = needed <= dt ? goal : Between(_now, goal, dt / needed);
    }

    private MotionFrame Between(MotionFrame a, MotionFrame b, float s)
    {
        var blade = SwordForms.Slerp(a.Blade, b.Blade, s);
        var right = Vector3.Lerp(a.Right, b.Right, s);
        return new MotionFrame(right, _spacing == 0f ? Vector3.Lerp(a.Left, b.Left, s) : right - (blade * _spacing), blade,
            SwordMotion.Perpendicular(Vector3.Lerp(a.Edge, b.Edge, s), blade), Vector3.Lerp(a.Head, b.Head, s), float.Lerp(a.Twist, b.Twist, s), Vector3.Zero,
            _guard.LeftFacing);
    }

    private static float Angle(Vector3 a, Vector3 b) => MathF.Acos(Math.Clamp(Vector3.Dot(a, b), -1f, 1f));

    private static float Smooth(float x)
    {
        var u = Math.Clamp(x, 0f, 1f);
        return u * u * (3f - (2f * u));
    }
}

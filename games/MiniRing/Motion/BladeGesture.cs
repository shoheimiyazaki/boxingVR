using System.Numerics;
using MiniRing.Bots;
using MiniRing.Weapons;

namespace MiniRing.Motion;

/// <summary>
/// 向きで振る・受ける武器の操作（2026-12-28）: 攻めを押している間は <c>aim</c>（画面の右・上が正、長さ 1 まで）の側へ振りかぶり、離すと反対側へ斬り抜く。
/// 守りを押している間は <c>aim</c> の側（向きが無ければ上）へ刃を出し、刃の交わる間合いでは相手の刃の先が外れた側へ追って道を塞ぐ（<see cref="Cover"/>・<see cref="Ward"/>）。
/// 向きの種類（面・胴・袈裟…）では分けず、振りかぶり・斬り・受けとも向きの連続の式。出すのは目標だけで、体と武器は物理で追う。
/// </summary>
public sealed class BladeGesture(WeaponKind weapon)
{
    /// <summary>振りかぶり・受け・構えへ、目標を動かす速さ: 手 [腕の長さ/s] と刃の向き [rad/s]。教科書の守り（HandSpeed 7.15・TurnSpeed 11.9）の内。</summary>
    private const float HandSpeed = 5f;
    private const float TurnSpeed = 9f;

    /// <summary>これより短い向きで離すと、振らずに突く（向きを選んでいない）。</summary>
    public const float ThrustBelow = 0.3f;

    /// <summary>混ぜる型（面・袈裟・胴・逆袈裟）に共通の時刻 [s]: 振りかぶって刃が立ってきた所 <see cref="Raised"/> から斬り（いちばん後ろへ倒れた 0.31 秒で止めると、保持の間に刃が自分の背中を削った。速さは同じ）、<see cref="Passed"/> には体が抜けきっていて次の振りかぶりへ移れる。</summary>
    private const float Raised = 0.36f;
    private const float Passed = 0.64f;
    private const float ReturnSeconds = 0.45f; // 抜けた所から構えへ戻る間
    private const float JoinSeconds = 0.06f; // 今の姿勢から型の経路へ移る間
    private const float FrameTime = 1f / 60f;

    /// <summary>振りかぶりの形が取れたとみなす、手の残り [腕の長さ]と刃の残り [rad]（取れるまで斬り始めない: 短く押しても振りかぶってから斬る）。</summary>
    private const float ReadyHand = 0.12f;
    private const float ReadyTurn = 0.3f;

    /// <summary>
    /// 刃の交わる間合いで、選んだ側へ先に寄せておく割合。1 = 選んだ側に置いたまま、0 = 相手の刃を追うだけ。
    /// 大きいほど正面が空き、相手の刃が胸・前腕に触れる: 5 つの向きから斬られる 12 秒 × 6 つの間合いの当たりの合計は、
    /// 0.7 で 135、0.5 で 110、0.3 で 90、0.2 で 82、0 で 81、立つだけ 105（2026-12-28、試験 <c>WardingProbe</c> と同じ相手）。
    /// </summary>
    private const float ChosenShare = 0.2f;

    /// <summary>刃どうしが届き始めてから、相手の刃を追う受けへ移りきるまでの間合い [腕の長さ]。</summary>
    private const float EngageDepth = 0.5f;

    /// <summary>
    /// 向きを選んでいない受け（Space）が、相手の切っ先の少し前までの側へ寄せておく割合と、その側を覚えている時定数 [s]（振りかぶって斬り出すまでの長さ）。
    /// 今の切っ先だけを追うと、斬りが前を横切った瞬間に刃も反対へ移って道を空け、袈裟が胸へ通った。
    /// 選ぶのに使っていない 26 の間合い × 5 つの向き（各 12 秒）で、立つだけに対する当たりは 0.84 → 0.74 倍、5 m/s を超える打ちは 0.58 → 0.47 倍（2026-12-28）。
    /// </summary>
    private const float MemoryShare = 0.5f;
    private const float MemorySeconds = 0.5f;

    private readonly MotionFrame _guard = FormSwordsman.Guard(weapon);
    private readonly float _spacing = FormSwordsman.Spacing(weapon);
    private readonly SwordMotion[] _paths = Paths(weapon);
    /// <summary>この武器の型の長さ ÷ 刀の型の長さ（重い武器の型はゆっくり進む）。</summary>
    private readonly float _pace = Paths(weapon)[0].Duration / Paths(WeaponKind.Katana)[0].Duration;
    private MotionFrame _now = FormSwordsman.Guard(weapon);
    private SwordMotion? _strike;
    private float _time;
    private Vector2? _pending;
    private Vector2? _queued;
    private bool _attackHeld;
    private Vector2 _aim;
    private Vector2 _seen; // 相手の切っ先が線から外れた側と量（画面の向き、腕の長さ）
    private Vector2 _recent; // その少し前までの平均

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
        Watch(sense, dt);
        var limited = aim.LengthSquared() > 1f ? Vector2.Normalize(aim) : aim;
        if (guard)
        {
            Cancel();
            Toward(Ward(InBody(Cover(sense, limited.Length() >= ThrustBelow ? Vector2.Normalize(limited) : null))), dt);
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
            HeadOffset = held.HeadOffset + basis.HeadOffset,
            MoveWorld = held.MoveWorld.LengthSquared() > 1f ? Vector3.Normalize(held.MoveWorld) : held.MoveWorld,
        };
    }

    private void Attack(bool attack, Vector2 aim, float dt)
    {
        // 振り抜いた後（構えへ戻る間）は、次の振りかぶりへ移れる。
        var free = _strike is null || _time >= (Passed - Raised) * _pace;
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

    /// <summary>振りかぶり: <paramref name="aim"/> の側の経路（<see cref="Path"/>）の、振りかぶりきった姿勢。向きが短いほど構えに近い。</summary>
    public MotionFrame Windup(Vector2 aim)
    {
        var length = MathF.Min(1f, aim.Length());
        return length < 1e-3f ? _guard : Between(_guard, Path(aim, Raised), Smooth(length)) with { Velocity = Vector3.Zero };
    }

    /// <summary>斬り: 今の姿勢から、<paramref name="aim"/> の側の経路（<see cref="Path"/>）へ移って振り抜き、構えへ戻る。</summary>
    private SwordMotion Cut(MotionFrame start, Vector2 aim)
    {
        var end = Path(aim, Passed);
        var frames = new MotionFrame[(int)((((Passed - Raised) * _pace) + ReturnSeconds) / FrameTime) + 2];
        for (var i = 0; i < frames.Length; i++)
        {
            var t = Raised + (i * FrameTime / _pace);
            frames[i] = t < Passed ? Between(start, Path(aim, t), Smooth((t - Raised) / JoinSeconds)) : Between(end, _guard, Smooth((t - Passed) * _pace / ReturnSeconds));
        }

        return new SwordMotion("gesture-cut", FrameTime, frames);
    }

    /// <summary>
    /// 向き <paramref name="aim"/> の側から斬る経路の、時刻 <paramref name="time"/> の姿勢: 上 = 面、斜め上 = 袈裟、横 = 胴、斜め下 = 逆袈裟（左右は鏡、真下は左右の逆袈裟の真ん中）を、角度で連続に混ぜる。
    /// 2026-12-28 に、角度の式で書いた経路から替えた: 刃を後ろへ倒さず手と胴の動きも小さかったので、刃先は 8 m/s しか出ず、時間を半分にしても 13 m/s で頭打ちだった。
    /// 型は振りかぶりで止めてから振っても 14〜27 m/s 出る（docs/INTENT_CONTROL.md の「振りの速さ」）。
    /// </summary>
    private MotionFrame Path(Vector2 aim, float time)
    {
        time *= _pace;
        var turn = MathF.Atan2(MathF.Abs(aim.X), aim.Y) / (MathF.PI / 4f); // 0 = 上、2 = 横、4 = 下
        var at = Math.Min(3, (int)turn);
        var frame = Between(Key(at, aim.X >= 0f), Key(at + 1, aim.X >= 0f), Math.Clamp(turn - at, 0f, 1f));
        return SelfClearance.Adopted.Keep(WithLead(frame), 1.7f);

        MotionFrame Key(int index, bool right)
        {
            if (index is 0) { return Middle(_paths[0].Sample(time)); }
            if (index is 4) { return Middle(_paths[3].Sample(time)); }
            var sample = _paths[index].Sample(time);
            // 面 0・袈裟 1・胴 2 は右から、逆袈裟 3 は左から斬る型。反対の側は鏡。
            return (index == 3) == right ? Mirror(sample) : sample;
        }

        // 左右の真ん中: 横の成分だけを消す（左右の刃がほぼ逆を向く間に向きどうしを回して混ぜると、回る側が入れ替わって目標が跳ぶ）。
        MotionFrame Middle(MotionFrame frame)
        {
            var blade = Vector3.Normalize(frame.Blade with { X = 0f });
            var right = frame.Right with { X = Center };
            return frame with
            {
                Right = right,
                Left = right - (blade * _spacing),
                Blade = blade,
                Edge = SwordMotion.Perpendicular(frame.Edge with { X = 0f }, blade),
                Head = frame.Head with { X = 0f },
                Velocity = frame.Velocity with { X = 0f },
                Twist = 0f,
            };
        }
    }

    /// <summary>左右の鏡（右手が左手の前にある分 <see cref="Center"/> だけ、手の真ん中は右へ寄る）。</summary>
    private static MotionFrame Mirror(MotionFrame frame) => frame with
    {
        Right = Flip(frame.Right) + new Vector3(2f * Center, 0f, 0f),
        Left = Flip(frame.Left) + new Vector3(2f * Center, 0f, 0f),
        Blade = Flip(frame.Blade),
        Edge = Flip(frame.Edge),
        Head = Flip(frame.Head),
        Velocity = Flip(frame.Velocity),
        Twist = -frame.Twist,
    };

    private static Vector3 Flip(Vector3 v) => v with { X = -v.X };

    private const float Center = -0.05f; // 刀の構えの右手の横の位置 [腕の長さ]

    private static readonly string[] PathNames = ["flow-men", "flow-kesa", "flow-do", "flow-gyaku-kesa"];

    /// <summary>その武器の 4 つの型。持たない武器（棒・バットなど）は刀の型。</summary>
    private static SwordMotion[] Paths(WeaponKind weapon)
    {
        var own = FormSwordsman.Forms(weapon);
        var forms = PathNames.All(n => own.Any(f => f.Name == n)) ? own : SwordForms.KatanaFlow();
        return [.. PathNames.Select(n => forms.First(f => f.Name == n))];
    }

    /// <summary>
    /// 受ける側（画面の向き、長さ 1 まで。0 = 構えのまま正面を保つ）: 刃の届かない間合いでは選んだ側 <paramref name="chosen"/>（無ければ上）、
    /// 届く間合いでは、相手の刃の先が「相手の握り → 自分の胸」の線から外れた向きと量に、選んだ側を <see cref="ChosenShare"/> だけ
    /// （選んでいなければ、少し前まで切っ先がいた側を <see cref="MemoryShare"/> だけ）足したもの。
    /// 振りかぶれば先が外れた側へ、斬りが体の前を横切れば反対の側へ、連続に移る。先が線の上にある（構えて向き合っている）間は、構えの刃が正面を塞ぐ。
    /// 2026-12-28 までは選んだ側に置いたままだった。型の経路の斬りは振りかぶった側から反対の側へ速く抜けるので、置いた刃の外を通り、
    /// 刃の触れた振りは 30 本中 21 本（立つだけで構えていれば 28 本）だった。
    /// </summary>
    private Vector2 Cover(in FighterSense sense, Vector2? chosen)
    {
        var ready = chosen ?? Vector2.UnitY; // 選んでいなければ、いちばん多い上に備える
        if (!sense.OpponentBlade.Present) { return ready; }
        var hilt = sense.Self.WorldToLocal(sense.OpponentBlade.Hilt) / sense.ArmReach;
        var blade = Vector3.Distance(sense.OpponentBlade.Point ?? sense.OpponentBlade.Tip, sense.OpponentBlade.Hilt) / sense.ArmReach;
        var touch = _guard.Right.Z + (sense.SelfWeapon.Reach / sense.ArmReach) + blade; // 両方の刃が届き始める間合い
        var engaged = Smooth((touch - hilt.Length()) / EngageDepth);
        var early = chosen is { } side ? side * ChosenShare : _recent * MemoryShare;
        var sum = Vector2.Lerp(ready, early + _seen, engaged);
        return sum.LengthSquared() > 1f ? Vector2.Normalize(sum) : sum;
    }

    /// <summary>相手の切っ先が「相手の握り → 自分の胸」の線から外れた側と量を見て、少し前までの平均も進める（受けを押していない間も見ている）。</summary>
    private void Watch(in FighterSense sense, float dt)
    {
        _seen = Vector2.Zero;
        if (sense.OpponentBlade.Present)
        {
            var hilt = sense.Self.WorldToLocal(sense.OpponentBlade.Hilt) / sense.ArmReach;
            var blade = (sense.Self.WorldToLocal(sense.OpponentBlade.Point ?? sense.OpponentBlade.Tip) / sense.ArmReach) - hilt;
            var off = hilt.LengthSquared() > 1e-6f ? blade - (hilt * (Vector3.Dot(blade, hilt) / hilt.LengthSquared())) : Vector3.Zero;
            _seen = new Vector2(-off.X, off.Y);
        }

        _recent = Vector2.Lerp(_recent, _seen, 1f - MathF.Exp(-dt / MemorySeconds));
    }

    /// <summary>
    /// 受けの姿勢: <paramref name="side"/>（体フレーム、長さ 1 まで）の側から来る打ちの道を、刃で横切る。刃は来る向きに直角、手は狙われる線の外側の端。
    /// 上なら握りを額の前へ上げて刃を横たえ、左右なら手をその側へ寄せて刃を立てる。短いほど構えに近い（0 = 構え）。
    /// </summary>
    private MotionFrame Ward(Vector3 side)
    {
        var amount = side.Length();
        if (amount < 1e-3f) { return _guard; }
        var d = side / amount;
        var across = new Vector3(-d.Y, d.X, 0f);
        across *= Ease(across) >= Ease(-across) ? 1f : -1f;
        var blade = Vector3.Normalize(across + (Vector3.UnitZ * 0.35f));
        var center = new Vector3(d.X * 0.3f, 0.1f + (d.Y * 0.45f), 0.75f); // 刃の中ほどを置く所
        var hand = center - (blade * 0.4f);
        return Between(_guard, Posed(hand, blade, Vector3.Normalize(d + Vector3.UnitZ)), MathF.Min(1f, amount)) with { Velocity = Vector3.Zero };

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
            SwordMotion.Perpendicular(Vector3.Lerp(a.Edge, b.Edge, s), blade), Vector3.Lerp(a.Head, b.Head, s), float.Lerp(a.Twist, b.Twist, s), Vector3.Lerp(a.Velocity, b.Velocity, s),
            _guard.LeftFacing);
    }

    private static float Angle(Vector3 a, Vector3 b) => MathF.Acos(Math.Clamp(Vector3.Dot(a, b), -1f, 1f));

    private static float Smooth(float x)
    {
        var u = Math.Clamp(x, 0f, 1f);
        return u * u * (3f - (2f * u));
    }
}

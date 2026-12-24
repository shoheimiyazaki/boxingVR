using System.Numerics;
using MiniRing.Bots;
using MiniRing.Motion;
using MiniRing.Weapons;

namespace MiniRing.Grab;

/// <summary>
/// 拾った物で出す技: 物にいちばん近い武器の型（<see cref="NearestWeapon"/>）を、物の大きさに合わせて伸び縮みさせた経路。
/// </summary>
/// <param name="Name">画面・記録に出す名前（「物 → 武器 の型の名前」）。</param>
/// <param name="Prop">振る物。</param>
/// <param name="Weapon">型を借りた武器。</param>
/// <param name="Motion">伸び縮みさせた型。</param>
/// <param name="Scale">伸び縮みの比（<see cref="NearestWeapon.ScaleOf"/>）。</param>
/// <param name="TwoHanded">両手で握って振るか（物が両手で握れて、借りた型が両手の型のとき）。</param>
public sealed record PropTechnique(string Name, WeaponKind Prop, WeaponKind Weapon, SwordMotion Motion, float Scale, bool TwoHanded);

/// <summary>
/// 床の物を拾う・振る・投げる実行部（掴みの段 G の段 2〜5、docs/GRAB.md）。拾うのは倒れた相手を掴むのと同じ実行部（<see cref="GroundGrab.Reach(in FighterSense, Vector3, GrabTouch, float, GrabHands, float)"/>:
/// 近づいて腰を落とし、手が着いたら握る）、握れば武器と同じ関節で手に付く（<see cref="BoxingGame"/> の武器の拾い方）。振るのは借りた武器の型の経路、
/// 投げるのはその経路の途中で握りを開くだけで、物は放した瞬間の手の速さと回転のまま飛ぶ（飛び方の式は持たない）。出すのは <see cref="FighterCommand"/> だけ。
/// 意図の操作（<see cref="IntentControl"/>）とドリルが同じ物を使う（CLAUDE.md §1.5）。ボクサーのボットは拾わない（段 G の範囲）。
/// </summary>
public sealed class PropHandling(FighterTuning tuning, GrabTuning? grab = null)
{
    private readonly FighterTuning _tuning = tuning ?? throw new ArgumentNullException(nameof(tuning));
    private readonly GrabTuning _grab = grab ?? GrabTuning.Default;
    private readonly GroundGrab _reach = new(grab);
    private float _peak;
    private bool _released;
    private Vector3? _lastVelocity;

    /// <summary>拾いにいくところからやり直す。</summary>
    public void Reset()
    {
        _reach.Reset();
        _peak = 0f;
        _released = false;
        _lastVelocity = null;
    }

    /// <summary>
    /// 手に取れる物（<see cref="FighterSense.Prop"/>）を右手で拾いにいく 1 歩の指令。握れたら、借りた武器の構えで立つ。物が見えなければ構えて立つ。
    /// </summary>
    public FighterCommand PickUp(in FighterSense sense, float dt)
    {
        if (sense.Prop is not { } prop)
        {
            return Stand(sense, sense.Self.Forward);
        }

        if (prop.Held)
        {
            return Guard(sense, prop.Kind, sense.OpponentChest - sense.Self.Origin);
        }

        return _reach.Reach(sense, prop.Grip, prop.Touch, dt, GrabHands.One, touchGap: 0f);
    }

    /// <summary>物 <paramref name="prop"/> の弱（<paramref name="heavy"/> が偽）・強の技。</summary>
    public PropTechnique Technique(WeaponKind prop, bool heavy)
    {
        var (weapon, _) = NearestWeapon.Of(prop);
        var scale = NearestWeapon.ScaleOf(prop, weapon, _grab);
        var (light, strong) = FormSwordsman.PlayerForms(weapon);
        var form = heavy ? strong : light;
        var motion = NearestWeapon.Scaled(form, scale);
        var twoHanded = Weapon.CanTwoHand(prop) && FormSwordsman.Spacing(weapon) != 0f;
        return new PropTechnique($"{prop} → {weapon} {form.Name}", prop, weapon, motion, scale, twoHanded);
    }

    /// <summary>狙って投げる経路の長さ [s]（振りかぶり ＋ 振り出し ＋ 振り抜き: <see cref="ThrowAt"/>）。</summary>
    public float ThrowSeconds => _grab.ThrowWindupSeconds + _grab.ThrowDriveSeconds + _grab.ThrowFollowSeconds;

    /// <summary>狙って投げる途中で、もう握りを開いたか（<see cref="ThrowAt"/>）。</summary>
    public bool Released => _released;

    /// <summary>
    /// 的 <paramref name="target"/>（ワールド。ふつうは相手の胸）へ、握っている物を狙って投げる時刻 <paramref name="time"/>（1 歩 <paramref name="dt"/>）の指令（投げ始めの前に <see cref="Reset"/>）。
    /// 経路は 1 つ（物の種類で分けない）: 右手を右肩の後ろ上へ引き胴を右肩が後ろへひねる（振りかぶり）→ 右肩から的へ向けて仰角
    /// （<see cref="GrabTuning.ThrowLaunchDegrees"/> ＋ 距離ぶん）の道を腕の長さの先まで抜け、胴を逆へ回し、的へ踏み出す（振り出し）→ 振り抜き。
    /// 放すのは振り出しの間で、今の物の位置と速さのまま放したら的までの水平の距離を飛んだとき的の高さ（＋ <see cref="GrabTuning.ThrowAimLift"/>）に
    /// 届く、と見積もれた最初の歩（速さが足りた瞬間）。最後まで届かなければ振り出しの終わりに放す。物は放した瞬間の速さと回転のまま飛ぶ
    /// （飛び方の式は持たない。見積もりは入力の側の判断で、当たるかは物理から出る）。
    /// </summary>
    public FighterCommand ThrowAt(in FighterSense sense, Vector3 target, float time, float dt)
    {
        var g = _grab;
        var reach = sense.ArmReach;
        var self = sense.Self;
        // 両手で握れる物（柄の長い物・椅子）は両手で頭の上から（体の中心の、頭より高い所を通す。頭の高さを通すと立てたパイプが自分の頭を
        // 打った）、握れない物は右手の上手投げ（右肩の上を通す）。振る技の両手・片手（Swing）と同じ、物の形の量だけで決まる。
        var twoHanded = sense.Prop is { } carried && Weapon.CanTwoHand(carried.Kind);
        var shoulder = twoHanded ? Vector3.Zero : new Vector3(Hand.Right.LocalSide() * g.ThrowShoulder * reach, 0f, 0f);
        var local = self.WorldToLocal(target);
        var flat = (local - shoulder) with { Y = 0f };
        var distance = flat.Length();
        var dir = distance > 1e-4f ? flat / distance : Vector3.UnitZ;
        var face = self.Rotate(dir); // 体は的へ向ける（投げる向きだけを右へずらす。体ごと回すと、次の歩でまた右へずらして回り続けた）
        // 右へ ThrowAimYaw だけ向けて投げる（右肩からの上手投げは、振り抜く手が体の前を左へ流れ、物が左へずれる。そのぶんを練習で覚える）。
        // 両手で頭の上から投げるときは流れない（左右の手が対で振る）。
        var yaw = twoHanded ? 0f : g.ThrowAimYaw;
        dir = Vector3.Transform(dir, Quaternion.CreateFromAxisAngle(Vector3.UnitY, Hand.Right.LocalSide() * yaw * MathF.PI / 180f));
        var launch = (g.ThrowLaunchDegrees + (g.ThrowLaunchPerMetre * distance)) * MathF.PI / 180f;
        var line = (dir * MathF.Cos(launch)) + (Vector3.UnitY * MathF.Sin(launch));
        // 振り出しの道は、肩の上 ThrowWindupHeight の点を通る仰角 launch の直線: 振りかぶりはその線の後ろ、抜ける所は前。
        var above = shoulder + (Vector3.UnitY * (twoHanded ? g.ThrowOverheadHeight : g.ThrowWindupHeight) * reach);
        var windup = above - (line * g.ThrowWindupDepth * reach);
        var through = above + (line * g.ThrowReach * reach);
        var follow = shoulder + (dir * 0.7f * reach) - (Vector3.UnitY * 0.4f * reach);
        var guard = AiControl.Guard(Hand.Right, reach);
        // 肘は上から（オーバーハンド）: 振りかぶりで肩の外・やや上・後ろ、振り出しで狙う向きの前上へ先に出す。肘が下にあると前腕が肘の周りに
        // 横へ回り、物を横へ振った。
        var side = new Vector3(Hand.Right.LocalSide(), 0f, 0f);
        var elbowBack = shoulder + (side * 0.3f * reach) + (Vector3.UnitY * 0.12f * reach) - (dir * 0.15f * reach);
        var elbowFront = shoulder + (dir * 0.55f * reach) + (Vector3.UnitY * 0.25f * reach);

        var driveStart = g.ThrowWindupSeconds;
        var driveEnd = driveStart + g.ThrowDriveSeconds;
        Vector3 hand;
        float twist;
        var move = Vector3.Zero;
        var spring = 0f;
        Vector3 head;
        Vector3? elbow = null;
        // 物の先の向き: 振りかぶりで肩の後ろ上へ立て（長い物の重さが手の後ろに来る）、振り出しで投げる道の向きまで前へ倒す（先が頭の上を回って前へ）。
        var back = Vector3.Normalize(Vector3.UnitY - (line * g.ThrowTipBack));
        var tip = line;
        if (time < driveStart)
        {
            // 構えから振りかぶりへは、頭の前上を回って運ぶ（2 次のベジェ）: まっすぐ結ぶと手が頭を通り、両手で持った物が自分の頭を打った。
            var s = Smooth(time / driveStart);
            var over = above + (dir * g.ThrowLiftForward * reach) + (Vector3.UnitY * g.ThrowLiftAbove * reach);
            hand = ((1f - s) * (1f - s) * guard) + (2f * s * (1f - s) * over) + (s * s * windup);
            elbow = elbowBack;
            tip = back;
            twist = -g.ThrowTwist * s;
            head = new Vector3(0f, 0f, -0.04f * s);
        }
        else if (time < driveEnd)
        {
            var s = Smooth((time - driveStart) / g.ThrowDriveSeconds);
            hand = Vector3.Lerp(windup, through, s);
            elbow = Vector3.Lerp(elbowBack, elbowFront, MathF.Min(1f, 1.5f * s));
            tip = Vector3.Normalize(Vector3.Lerp(back, line, g.ThrowTipTurn * s));
            // 胴は腕より先に回しきる（腰・胴 → 腕の順）: 放す頃に胴がまだ回っていると、肩ごと手が横へ流れ、物が横へずれた。
            twist = g.ThrowTwist * ((2f * MathF.Min(1f, 2f * s)) - 1f);
            move = face;
            spring = 1f;
            head = new Vector3(0f, -0.04f * s, 0.12f * s);
        }
        else
        {
            var s = Smooth(MathF.Min(1f, (time - driveEnd) / g.ThrowFollowSeconds));
            hand = Vector3.Lerp(through, follow, s);
            twist = g.ThrowTwist * (1f - s);
            head = new Vector3(0f, -0.04f, 0.12f);
        }

        if (!_released && time >= driveStart && sense.Prop is { Held: true } held)
        {
            // 振りの速さ（的へ近づく水平の速さ）の山を越えるまでは握っている: 手が加速している間に放すと、後ろから来る手が放した物に追いつき、
            // 物を叩いた（瓶が届かなかった）。振り出しの前半の揺れ（振りかぶりの跳ね返り）は山と見なさない。山を越えたら物の向きは下へ回って
            // いくので、見積もった高さが的まで下りる歩で放す（強すぎる振りは遅く放して低く、届かない振りは山ですぐ放す）。指令は次の歩で効くので、
            // 速さの変わり方から次の歩・その次の歩の速さを見込み、的の高さに近い方の歩で放す（60 Hz の 1 歩で狙いが 0.3 m ずれた）。
            var aimAt = target + (Vector3.UnitY * g.ThrowAimLift);
            // 物が的の真上にあると水平の向きが決まらない（0 で割ると NaN で、山が NaN のまま放せなくなる）: そのときは体の前の向きで測る。
            var level = (aimAt - held.Center) with { Y = 0f };
            var forward = self.Rotate(Vector3.UnitZ) with { Y = 0f };
            var toward = level.LengthSquared() > 1e-6f ? Vector3.Normalize(level)
                : forward.LengthSquared() > 1e-6f ? Vector3.Normalize(forward) : Vector3.UnitZ;
            var closing = Vector3.Dot(held.Velocity with { Y = 0f }, toward);
            var late = time >= driveStart + (g.ThrowPeakAfter * g.ThrowDriveSeconds);
            var pastPeak = late && _peak > g.ThrowMinSpeed && closing < _peak;
            _peak = late ? MathF.Max(_peak, closing) : 0f;
            var change = _lastVelocity is { } last ? held.Velocity - last : Vector3.Zero;
            _lastVelocity = held.Velocity;
            var next = Overshoot(held.Center + (held.Velocity * dt), held.Velocity + change, aimAt);
            var after = Overshoot(held.Center + (held.Velocity * 2f * dt), held.Velocity + (2f * change), aimAt);
            _released = time >= driveEnd + (0.5f * g.ThrowFollowSeconds)
                || (pastPeak && (next <= 0f || (after < 0f && MathF.Abs(next) < MathF.Abs(after))));
        }

        // 片手の上手投げの左手は的へ伸ばして放しておく。両手の投げは、右手から物の先の側へ 1 拳ぶんの所を握って一緒に振り、一緒に放す。
        var left = twoHanded
            ? new HandCommand(hand + (tip * Weapon.HandSpacing), !_released, spring, LetGo: _released)
            : new HandCommand(new Vector3(-Hand.Right.LocalSide() * g.ThrowShoulder * reach, 0f, 0f) + (dir * 0.55f * reach) + (Vector3.UnitY * 0.1f * reach), false, LetGo: true);
        // 物の向きを持つ（手首の筋肉がこの向きへ回す）。前腕に沿わせたままだと、肘の周りに回る前腕が物の中心を横へ振り、放した物が狙いから
        // 横へ 25° ずれた（瓶、3 m）。振りかぶりから先を前へ向けると、長い物（パイプ・板）は中心が頭より前に出て、振り出しで中心が動かなかった。
        var aim = Quaternion.Normalize(FromTo(Vector3.UnitX, tip));
        var right = new HandCommand(hand, !_released, spring, Orientation: aim, LetGo: _released, ElbowTarget: twoHanded ? null : elbow);
        return new FighterCommand(move, face, left, right, HeadOffset: head * reach, TwistBias: twist);
    }

    /// <summary>
    /// 位置 <paramref name="at"/>・速さ <paramref name="velocity"/> で放した物が、的 <paramref name="target"/> までの水平の距離を飛んだときの、的の高さとの差 [m]
    /// （正なら高い）。的へ向かう水平の速さが無ければ −∞（届かない）。
    /// </summary>
    private float Overshoot(Vector3 at, Vector3 velocity, Vector3 target)
    {
        var toward = (target - at) with { Y = 0f };
        var horizontal = toward.Length();
        if (horizontal < 1e-3f)
        {
            return at.Y - target.Y;
        }

        var closing = Vector3.Dot(velocity with { Y = 0f }, toward / horizontal);
        if (closing <= 0.5f)
        {
            return float.NegativeInfinity;
        }

        var t = horizontal / closing;
        return at.Y + (velocity.Y * t) - (0.5f * _grab.ThrowGravity * t * t) - target.Y;
    }

    /// <summary>単位ベクトル <paramref name="from"/> を <paramref name="to"/> へ回す最短の回転。</summary>
    private static Quaternion FromTo(Vector3 from, Vector3 to)
    {
        var axis = Vector3.Cross(from, to);
        var w = 1f + Vector3.Dot(from, to);
        return w < 1e-5f ? Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI) : new Quaternion(axis, w);
    }

    private static float Smooth(float x)
    {
        x = Math.Clamp(x, 0f, 1f);
        return x * x * (3f - (2f * x));
    }

    /// <summary>
    /// 技 <paramref name="technique"/> の時刻 <paramref name="time"/> の指令（<paramref name="face"/> を向いて）。両手で振る技は、左手を右手から柄に沿って
    /// 1 拳ぶん端の側へ置き、握らせる。
    /// </summary>
    public FighterCommand Swing(in FighterSense sense, PropTechnique technique, float time, Vector3 face)
    {
        ArgumentNullException.ThrowIfNull(technique);
        var command = FormSwordsman.Command(technique.Motion, time, sense, face, _tuning.WalkSpeed, _tuning.MaxTorsoTwistRadians);
        var frame = technique.Motion.Sample(time);
        var right = command.Right;
        var left = technique.TwoHanded
            ? command.Left with { TargetLocal = right.TargetLocal - (frame.Blade * Weapon.HandSpacing), Grip = true }
            : command.Left;
        return command with { Left = left, Right = right };
    }

    /// <summary>借りた武器の構えで立つ（物を握ったまま、<paramref name="face"/> を向く）。</summary>
    public FighterCommand Guard(in FighterSense sense, WeaponKind prop, Vector3 face)
    {
        var weapon = NearestWeapon.Of(prop).Weapon;
        var command = FormSwordsman.GuardCommand(weapon, sense, face, _tuning.WalkSpeed, _tuning.MaxTorsoTwistRadians);
        if (!Weapon.CanTwoHand(prop) || FormSwordsman.Spacing(weapon) <= 0f)
        {
            return command;
        }

        var blade = FormSwordsman.Guard(weapon).Blade;
        return command with { Left = command.Left with { TargetLocal = command.Right.TargetLocal - (blade * Weapon.HandSpacing), Grip = true } };
    }

    /// <summary>
    /// 物を構えたまま、相手の胸まで技が届く距離（腕の長さ ＋ 握りから打つ端まで: <see cref="Range"/>）へ歩いて詰める 1 歩の指令。
    /// 届く距離にいれば歩かない（構えて立つ）。
    /// </summary>
    public FighterCommand Approach(in FighterSense sense, WeaponKind prop)
    {
        var toward = (sense.OpponentChest - sense.Self.Origin) with { Y = 0f };
        var command = Guard(sense, prop, toward);
        return toward.Length() > Range(sense, prop) ? command with { MoveWorld = Vector3.Normalize(toward) * _grab.CarrySpeed } : command;
    }

    /// <summary>物 <paramref name="prop"/> で相手の胸を打てる、肩の中心から相手の胸までの水平の距離 [m]: 腕の長さ ＋ 握りから打つ端まで。</summary>
    public static float Range(in FighterSense sense, WeaponKind prop) => sense.ArmReach + NearestWeapon.FeaturesOf(prop).Length;

    private static FighterCommand Stand(in FighterSense sense, Vector3 face) =>
        new(Vector3.Zero, face, new HandCommand(AiControl.Guard(Hand.Left, sense.ArmReach), false), new HandCommand(AiControl.Guard(Hand.Right, sense.ArmReach), false));
}

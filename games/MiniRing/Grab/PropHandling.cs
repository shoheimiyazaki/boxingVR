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
/// <param name="ReleaseAt">投げるとき、これより前には放さない時刻 [型の秒]（振りかぶりの途中で放さない）。</param>
/// <param name="TwoHanded">両手で握って振るか（物が両手で握れて、借りた型が両手の型のとき）。</param>
public sealed record PropTechnique(string Name, WeaponKind Prop, WeaponKind Weapon, SwordMotion Motion, float Scale, float ReleaseAt, bool TwoHanded);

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

    /// <summary>拾いにいくところからやり直す。</summary>
    public void Reset()
    {
        _reach.Reset();
        _peak = 0f;
        _released = false;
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
        var strike = motion.Strikes is { Count: > 0 } strikes ? strikes[0] : motion.StrikeUntil ?? motion.Duration;
        var twoHanded = Weapon.CanTwoHand(prop) && FormSwordsman.Spacing(weapon) > 0f;
        return new PropTechnique($"{prop} → {weapon} {form.Name}", prop, weapon, motion, scale, _grab.ThrowEarliest * strike, twoHanded);
    }

    /// <summary>
    /// 技 <paramref name="technique"/> で投げる 1 歩の指令: 型の経路で振り、<see cref="PropTechnique.ReleaseAt"/> より後で、手の中の物の速さ
    /// （<see cref="PropSense.Velocity"/>）が振りの中の最大から落ち始めたら（<see cref="GrabTuning.ReleaseDrop"/>）両手の握りを開く。物は放した瞬間の
    /// 速さと回転のまま飛ぶ。投げ始めの前に <see cref="Reset"/> を呼ぶ。
    /// </summary>
    public FighterCommand Throw(in FighterSense sense, PropTechnique technique, float time, Vector3 face)
    {
        var speed = sense.Prop is { Held: true } prop ? prop.Velocity.Length() : 0f;
        if (time >= technique.ReleaseAt && !_released)
        {
            _peak = MathF.Max(_peak, speed);
            _released = speed < _grab.ReleaseDrop * _peak;
        }

        return Swing(sense, technique, time, face, release: _released);
    }

    /// <summary>
    /// 技 <paramref name="technique"/> の時刻 <paramref name="time"/> の指令（<paramref name="face"/> を向いて）。<paramref name="release"/> なら
    /// 両手の握りを開く（投げ: <see cref="Throw"/>）。両手で振る技は、左手を右手から柄に沿って 1 拳ぶん端の側へ置き、握らせる。
    /// </summary>
    public FighterCommand Swing(in FighterSense sense, PropTechnique technique, float time, Vector3 face, bool release = false)
    {
        ArgumentNullException.ThrowIfNull(technique);
        var command = FormSwordsman.Command(technique.Motion, time, sense, face, _tuning.WalkSpeed, _tuning.MaxTorsoTwistRadians);
        var frame = technique.Motion.Sample(time);
        var right = command.Right;
        var left = technique.TwoHanded
            ? command.Left with { TargetLocal = right.TargetLocal - (frame.Blade * Weapon.HandSpacing), Grip = true }
            : command.Left;
        if (release)
        {
            right = right with { LetGo = true, Grip = false };
            left = left with { LetGo = true, Grip = false };
        }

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

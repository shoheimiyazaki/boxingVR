using System.Numerics;
using MiniRing.Weapons;

namespace MiniRing.Bots;

/// <summary>
/// 持ち替えの判断（2026-12-13、ラボの W6）。握りごとの「その間合いでの打ち込める度合い」を連続の量で比べ、今の握りより十分よければ持ち替える。
/// 打ち込める度合い v(握り) = 力の割合 × 間合いの合い具合。力の割合は片手が <see cref="OneHandPower"/>（腕の本数の比: 筋肉の断面は 2 本の腕のうち 1 本）、両手が 1。
/// 間合いの合い具合 = max(0, 1 − |距離 − その握りの届き| / <see cref="FitWidth"/>)。片手は握りを端へ送る分だけ届きが長い（両手の握りの間隔 <see cref="Weapon.HandSpacing"/>）。
/// 「片手なら」「相手が遠いなら」のような分岐は無く、同じ式の値の大小だけで決まる。
/// </summary>
/// <param name="OneHandPower">片手で打つときの力の割合（両手 = 1）。</param>
/// <param name="FitWidth">間合いが届きから外れて、合い具合が 0 になるまでの幅 [m]。</param>
/// <param name="Margin">持ち替えるのに、今の握りの値より何割多く要るか（持ち替えの間は打てない手間賃）。</param>
/// <param name="Hold">持ち替えてから次に持ち替えるまでの最短の間 [s]（握りの物理が落ち着く時間）。</param>
/// <param name="ReachTime">両手へ持ち替えるとき、左手を握りの所へ出して握り続ける時間 [s]（手が着くまでの腕の動き）。</param>
public sealed record GripSwitch(float OneHandPower = 0.5f, float FitWidth = 0.35f, float Margin = 0.25f, float Hold = 0.8f, float ReachTime = 2f)
{
    /// <summary>範囲の検査をして自分を返す。</summary>
    public GripSwitch Validated()
    {
        WeaponStyle.InRange(OneHandPower, 0.05f, 1f, "GripSwitch.OneHandPower");
        WeaponStyle.InRange(FitWidth, 0.05f, 2f, "GripSwitch.FitWidth");
        WeaponStyle.InRange(Margin, 0f, 2f, "GripSwitch.Margin");
        WeaponStyle.InRange(Hold, 0f, 10f, "GripSwitch.Hold");
        WeaponStyle.InRange(ReachTime, 0f, 10f, "GripSwitch.ReachTime");
        return this;
    }

    /// <summary>握りの値 v: 距離 <paramref name="distance"/> で、届き <paramref name="reach"/>・力の割合 <paramref name="power"/> の握りの打ち込める度合い。</summary>
    public float Value(float distance, float reach, float power) => power * MathF.Max(0f, 1f - (MathF.Abs(distance - reach) / FitWidth));
}

/// <summary>
/// 持ち替えるボット: 両手の握りのボットと片手の握りのボットを持ち、今の握り（<see cref="TwoHanded"/>）の方へ任せる。毎歩、相手との距離で
/// 2 つの握りの値（<see cref="GripSwitch.Value"/>）を比べ、もう一方が <see cref="GripSwitch.Margin"/> 割以上よければ持ち替える。
/// 持ち替えは入力の契約の中で行う: 片手へは左手の <see cref="HandCommand.LetGo"/>、両手へは左手を握りの所へ出して <see cref="HandCommand.Grip"/>
/// （握りの物理が玉継手で添える。素手でない手（グローブ）は握れないので、持ち替えは素手の戦士だけ）。ゲームの持ち替えの口（<see cref="BoxingGame.Regrip"/>）は呼ばない。
/// </summary>
public sealed class GripSwitchBot : IFighterControl
{
    private readonly IFighterControl _two;
    private readonly IFighterControl _one;
    private readonly GripSwitch _tuning;
    private readonly float _reachTwo;
    private float _time;
    private float _lastSwitch = float.NegativeInfinity;
    private float _gripUntil = float.NegativeInfinity;
    private bool _letGo;

    /// <param name="two">両手の握りのボット。</param>
    /// <param name="one">片手の握りのボット。</param>
    /// <param name="tuning">持ち替えの判断の値。</param>
    /// <param name="reachTwo">両手の握りで打ち込める間合い [m]（胸と胸の水平の距離）。片手は <see cref="Weapon.HandSpacing"/> だけ長い。</param>
    /// <param name="startTwoHanded">始めの握り。</param>
    public GripSwitchBot(IFighterControl two, IFighterControl one, GripSwitch tuning, float reachTwo, bool startTwoHanded)
    {
        _two = two ?? throw new ArgumentNullException(nameof(two));
        _one = one ?? throw new ArgumentNullException(nameof(one));
        _tuning = (tuning ?? throw new ArgumentNullException(nameof(tuning))).Validated();
        _reachTwo = reachTwo;
        TwoHanded = startTwoHanded;
    }

    /// <summary>今、両手で握っているつもりか（任せているボット）。</summary>
    public bool TwoHanded { get; private set; }

    /// <summary>持ち替えた回数。</summary>
    public int Switches { get; private set; }

    public FighterCommand Read(in FighterSense sense, float dt)
    {
        _time += dt;
        var toOpponent = sense.OpponentChest - sense.Self.Origin;
        toOpponent.Y = 0f;
        var distance = toOpponent.Length() + sense.SelfWeapon.Lost;
        var spacing = Weapon.HandSpacing;
        var twoValue = _tuning.Value(distance, _reachTwo, 1f);
        var oneValue = _tuning.Value(distance, _reachTwo + spacing, _tuning.OneHandPower);
        var (current, other) = TwoHanded ? (twoValue, oneValue) : (oneValue, twoValue);
        if (sense.SelfWeapon.Held && sense.OpponentAlive && _time - _lastSwitch >= _tuning.Hold && other > current * (1f + _tuning.Margin) + 1e-4f)
        {
            TwoHanded = !TwoHanded;
            _lastSwitch = _time;
            Switches++;
            _letGo = !TwoHanded;
            _gripUntil = TwoHanded ? _time + _tuning.ReachTime : float.NegativeInfinity;
        }

        var command = (TwoHanded ? _two : _one).Read(sense, dt);
        if (_letGo)
        {
            _letGo = false;
            return command with { Left = command.Left with { LetGo = true } };
        }

        if (TwoHanded && _time <= _gripUntil && sense.SelfWeapon.Held && sense.SelfWeapon.Blade != default)
        {
            // 左手を握りの所へ出して握る（握りの上の手: 右手の握りから刃の向きへ両手の間隔だけ先）。
            var handle = sense.SelfWeapon.Grip + (Vector3.Normalize(sense.SelfWeapon.Blade) * spacing);
            return command with { Left = command.Left with { TargetLocal = sense.Self.WorldToLocal(handle), Grip = true } };
        }

        return command;
    }

    public void OnPunchLanded(Hand hand, float damage)
    {
        _two.OnPunchLanded(hand, damage);
        _one.OnPunchLanded(hand, damage);
    }
}

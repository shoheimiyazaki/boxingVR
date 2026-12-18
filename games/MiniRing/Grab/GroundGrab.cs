using System.Numerics;

namespace MiniRing.Grab;

/// <summary>
/// 掴みの実行部の調整値（入力の側: 目標の経路と、握るまでの待ち。力・質量・握る強さは体から出るので持たない。docs/GRAB.md）。
/// </summary>
public sealed record GrabTuning
{
    /// <summary>目標の点と肩の中心の水平の距離を、これ（腕の長さ倍）まで詰める。腕を伸ばしきる手前（肘に余裕を残して引ける）。</summary>
    public float ApproachReach { get; init; } = 0.75f;

    /// <summary>肩から目標の点までが、これ（腕の長さ倍）より遠ければ、腰を落とす・前へ折る（頭を下げる）。</summary>
    public float ReachShare { get; init; } = 0.8f;

    /// <summary>
    /// 頭を下げる量の、届かない高さに対する倍率。頭の指令の下げは膝（<see cref="FighterTuning.HipHingeShare"/> の残り）と腰から前へ折る分に分かれ、
    /// 肩はその一部しか下がらない（Probe: 床の胸へ 0.9 m の下げで手が胸から 0.15 m に届いた）。
    /// </summary>
    public float CrouchGain { get; init; } = 1.6f;

    /// <summary>頭を下げる量の上限 [腕の長さ倍]（体の側の上限 <see cref="FighterTuning.MaxCrouch"/> がさらに抑える）。</summary>
    public float MaxCrouch { get; init; } = 1.6f;

    /// <summary>
    /// 手が触れたと感じる隙間 [m]（拳から掴む物のいちばん近い所まで、感覚の <see cref="GrappleSense.Gap"/>）。これより近づいたら握る。握りは立ち上がりで
    /// 1 回だけ掴みにいき、体の側は <see cref="FighterTuning.GrabRadius"/>（0.113 m）より近ければ掴むので、その 8 割ほど（着いてから握る）。
    /// </summary>
    public float TouchGap { get; init; } = 0.09f;

    /// <summary>握っても掴めなかったとき、手を開いて握り直すまでの間 [s]。</summary>
    public float RetrySeconds { get; init; } = 0.25f;

    /// <summary>引く・持ち上げるときの両手の間の幅 [腕の長さ倍]。</summary>
    public float HandSpread { get; init; } = 0.17f;

    /// <summary>引くときの手の目標（体フレーム、腕の長さ倍）: 腰の前の低い所。lift = 0。</summary>
    public Vector3 LowHold { get; init; } = new(0f, -0.9f, 0.35f);

    /// <summary>
    /// 持ち上げるときの手の目標（体フレーム、腕の長さ倍）: 腰の高さの前（腕を下へ垂らしたまま脚で立ち上がる。デッドリフトの形）。lift = 1。
    /// 肩の高さの前へ上げる形（0, 0, 0.45）では、腕が前へ伸びて体の質量を借りられず、標準の相手で重心が 0.04〜0.27 m とばらついた（Probe）。
    /// </summary>
    public Vector3 HighHold { get; init; } = new(0f, -0.75f, 0.25f);

    /// <summary>持ち上げる間、握った所の真上へ肩を寄せる水平の距離 [腕の長さ倍]（これより離れていれば寄る）。</summary>
    public float OverReach { get; init; } = 0.35f;

    /// <summary>持ち上げていない（lift = 0）ときに頭を下げる量 [腕の長さ倍]（腰を落として低い所を握ったまま）。</summary>
    public float HoldCrouch { get; init; } = 1.55f;

    /// <summary>掴んだまま歩く速さの割合（0..1、歩く指令の大きさ）。</summary>
    public float CarrySpeed { get; init; } = 0.6f;

    /// <summary>近づくとき、手が届く距離（<see cref="ApproachReach"/>）のこれだけ手前（腕の長さ倍）から腰を落とし始める。深くかがんだまま歩くと足が運べず、床の物へ近づけなかった。</summary>
    public float CrouchLead { get; init; } = 1f;

    /// <summary>
    /// 拾った物を振る型の伸び縮みの比の幅（<see cref="NearestWeapon.ScaleOf"/>）。物の長さ ÷ 選んだ武器の長さをこの幅に止める: 両手の通り道が
    /// 腕の届く所（構えから半分〜1.5 倍の弧）に収まる幅。
    /// </summary>
    public (float Min, float Max) FormScaleRange { get; init; } = (0.5f, 1.5f);

    /// <summary>
    /// 投げるとき、借りた型の的を通る時刻のこの割合より前には放さない（<see cref="PropTechnique.ReleaseAt"/>。振りかぶりの途中の速さで放さない）。
    /// </summary>
    public float ThrowEarliest { get; init; } = 0.5f;

    /// <summary>
    /// 投げるとき、手の中の物の速さが振りの中の最大のこの割合まで落ちたら放す（<see cref="PropHandling.Throw"/>）。いちばん速い瞬間の直後で、
    /// 手首が返って物が前へ向かう速さのまま飛ぶ（入力の側の判断の値。飛び方は物理から出る）。
    /// </summary>
    public float ReleaseDrop { get; init; } = 0.9f;

    public static GrabTuning Default { get; } = new();
}

/// <summary>
/// 掴みの実行部（docs/GRAB.md）: 掴む点へ近づき、腰を落として両手（か片手）を点へ伸ばし、手が着いたら握る。握った後は、手の目標を
/// 低い所（引きずる）から肩の高さ（持ち上げる）まで <c>lift</c> で動かし、歩く指令で運ぶ。出すのは <see cref="FighterCommand"/> だけで、
/// 引けるか・持ち上がるかは、相手の質量・床の摩擦と、自分の腕の筋（<see cref="FighterTuning.MaxHandForce"/>・疲れ・削れた筋）・体を借りる割合
/// （<see cref="PunchMechanics.ForceMultiplier"/>）・握り（<see cref="Fighter.GripForce"/>・<see cref="FighterTuning.GrabBreakForce"/>）だけで決まる
/// （相手の重さで分けない、CLAUDE.md §1.3）。意図の操作（<see cref="IntentControl"/>）とドリルが同じ物を使う（§1.5）。
/// </summary>
public sealed class GroundGrab(GrabTuning? tuning = null)
{
    private readonly GrabTuning _tuning = tuning ?? GrabTuning.Default;
    private readonly float[] _retry = new float[2];
    private readonly bool[] _gripped = new bool[2];

    /// <summary>手 <paramref name="hand"/> の握りの指令を出しているか（掴めたかは <see cref="GrappleSense.Holding"/>・<see cref="Fighter.IsHolding"/>）。</summary>
    public bool Gripping(Hand hand) => _gripped[(int)hand];

    /// <summary>握りを解いて、近づくところからやり直す。</summary>
    public void Reset()
    {
        Array.Clear(_retry);
        Array.Clear(_gripped);
    }

    /// <summary>
    /// 点 <paramref name="target"/>（ワールド）を掴みにいく 1 歩の指令。<paramref name="touch"/> は今の手の感覚（掴めているか・触れているか）。触れた手から握る
    /// （握りは立ち上がりの 1 回だけ掴みにいくので、掴めなかった手は開いてから握り直す）。<paramref name="hands"/> が
    /// <see cref="GrabHands.One"/> なら右手だけ（左は構え）。掴めた手は握り続ける（<see cref="Hold"/> へ移る合図）。
    /// </summary>
    public FighterCommand Reach(in FighterSense sense, Vector3 target, GrabTouch touch, float dt, GrabHands hands = GrabHands.Both) =>
        Reach(sense, target, touch, dt, hands, _tuning.TouchGap);

    /// <summary>
    /// <see cref="Reach(in FighterSense, Vector3, GrabTouch, float, GrabHands)"/> の、握り始める隙間 <paramref name="touchGap"/> [m] を選べる版
    /// （物を拾うときは、隙間が「握れる距離を超えた分」なので 0: <see cref="PropHandling"/>）。
    /// </summary>
    public FighterCommand Reach(in FighterSense sense, Vector3 target, GrabTouch touch, float dt, GrabHands hands, float touchGap)
    {
        var reach = sense.ArmReach;
        var self = sense.Self;
        var flat = target - self.Origin;
        flat.Y = 0f;
        var horizontal = flat.Length();
        var face = horizontal > 1e-4f ? flat / horizontal : self.Forward;
        // 手が届く水平の距離まで詰める（近すぎても下がらない: 足元の物は腰から折って取る）。掴む手が触れていれば
        // （体が邪魔で肩をそれ以上寄せられないときも）止まる。
        var touching = touch.Touching(Hand.Right, touchGap) && (hands == GrabHands.One || touch.Touching(Hand.Left, touchGap));
        var move = horizontal > _tuning.ApproachReach * reach && !touching ? face : Vector3.Zero;
        // 遠い間は立って歩き、届く距離の手前 CrouchLead から腰を落とし始める（深くかがんだままでは足が運べない）。
        var near = Math.Clamp(((_tuning.ApproachReach + _tuning.CrouchLead) * reach - horizontal) / (_tuning.CrouchLead * reach), 0f, 1f);
        var crouch = Crouch(self.Origin, target, reach) * near;
        Advance(Hand.Right, touch.HoldingRight, touch.GapRight, touchGap, dt);
        if (hands == GrabHands.Both)
        {
            Advance(Hand.Left, touch.HoldingLeft, touch.GapLeft, touchGap, dt);
        }

        var side = self.Right * (0.5f * _tuning.HandSpread * reach);
        var right = new HandCommand(self.WorldToLocal(hands == GrabHands.One ? target : target + side), _gripped[(int)Hand.Right]);
        var left = hands == GrabHands.One
            ? new HandCommand(AiControl.Guard(Hand.Left, reach), false)
            : new HandCommand(self.WorldToLocal(target - side), _gripped[(int)Hand.Left]);
        return new FighterCommand(move * _tuning.CarrySpeed, face, left, right, HeadOffset: new Vector3(0f, -crouch, 0.17f * crouch));
    }

    private void Advance(Hand hand, bool holding, float gap, float touchGap, float dt)
    {
        var i = (int)hand;
        if (holding)
        {
            _gripped[i] = true;
        }
        else if (_gripped[i])
        {
            // 握ったのに掴めていない（届かなかった・滑った）: 手を開いて少し待ってから握り直す。
            _gripped[i] = false;
            _retry[i] = _tuning.RetrySeconds;
        }
        else if (_retry[i] > 0f)
        {
            _retry[i] -= dt;
        }
        else if (gap <= touchGap)
        {
            _gripped[i] = true;
        }
    }

    /// <summary>
    /// 掴んだまま、手の目標を低い所（<paramref name="lift"/> = 0: 引きずる）から肩の高さ（1: 持ち上げる）へ置き、<paramref name="move"/>（ワールドの水平、大きさ 0..1）へ歩く。
    /// <paramref name="face"/> は向く向き（ワールド）。<paramref name="over"/>（握った所、ワールド）があれば、歩く指令が無い間はその真上へ肩を寄せる
    /// （腕を下へ垂らして引けば、腕が体の質量を借りて強く引ける: <see cref="PunchMechanics.Coupling"/>。前へ伸ばした腕は腕の筋だけになる）。
    /// </summary>
    public FighterCommand Hold(in FighterSense sense, Vector3 face, float lift, Vector3 move, GrabHands hands = GrabHands.Both, Vector3? over = null)
    {
        var reach = sense.ArmReach;
        if (over is { } point && move.LengthSquared() < 1e-6f)
        {
            var toward = (point - sense.Self.Origin) with { Y = 0f };
            move = toward.Length() > _tuning.OverReach * reach ? Vector3.Normalize(toward) : Vector3.Zero;
        }

        lift = Math.Clamp(lift, 0f, 1f);
        var hand = Vector3.Lerp(_tuning.LowHold, _tuning.HighHold, lift) * reach;
        var spread = new Vector3(0.5f * _tuning.HandSpread * reach, 0f, 0f); // 体フレームの +X は左
        var right = new HandCommand(hands == GrabHands.One ? hand : hand - spread, true);
        var left = hands == GrabHands.One
            ? new HandCommand(AiControl.Guard(Hand.Left, reach), false)
            : new HandCommand(hand + spread, true);
        var crouch = _tuning.HoldCrouch * reach * (1f - lift);
        return new FighterCommand(move * _tuning.CarrySpeed, face, left, right, HeadOffset: new Vector3(0f, -crouch, 0.15f * crouch));
    }

    /// <summary>肩の中心 <paramref name="shoulders"/> から点 <paramref name="target"/> へ手が届くまでに、頭を下げる量 [m]（0 以上）。</summary>
    public float Crouch(Vector3 shoulders, Vector3 target, float reach)
    {
        var flat = target - shoulders;
        flat.Y = 0f;
        var horizontal = MathF.Min(flat.Length(), _tuning.ApproachReach * reach);
        var allowed = _tuning.ReachShare * reach;
        // 届く球の中で許される縦の距離（水平に離れているほど浅い）。
        var vertical = MathF.Sqrt(MathF.Max(0f, (allowed * allowed) - (horizontal * horizontal)));
        var below = shoulders.Y - target.Y - vertical;
        return Math.Clamp(below * _tuning.CrouchGain, 0f, _tuning.MaxCrouch * reach);
    }
}

/// <summary>掴む手の感覚: 左右の手が掴めているか、掴む物までの隙間 [m]（触れているか）。</summary>
public readonly record struct GrabTouch(bool HoldingLeft, bool HoldingRight, float GapLeft, float GapRight)
{
    /// <summary>相手の体を掴む感覚（<see cref="GrappleSense"/> から）。</summary>
    public static GrabTouch Of(GrappleSense? grapple) =>
        grapple is { } g ? new GrabTouch(g.HoldingLeft, g.HoldingRight, g.GapLeft, g.GapRight) : new GrabTouch(false, false, float.PositiveInfinity, float.PositiveInfinity);

    /// <summary>手 <paramref name="hand"/> が掴んでいるか、隙間 <paramref name="gap"/> より近く触れているか。</summary>
    public bool Touching(Hand hand, float gap) => hand == Hand.Left ? HoldingLeft || GapLeft <= gap : HoldingRight || GapRight <= gap;
}

/// <summary>掴む手: 両手か右手だけか。</summary>
public enum GrabHands
{
    Both,
    One,
}

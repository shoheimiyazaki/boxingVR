using System.Numerics;
using MiniRing.Voxels;

namespace MiniRing;

/// <summary>折れた骨をつなぐ肉・死んだ握り・衝突の整理・共有の力積（L2、体の構造。Fighter.cs から移しただけで挙動は変えない）。</summary>
public sealed partial class Fighter
{
    /// <summary>折れた骨の両側をつないでいる肉（<see cref="Break"/>）: 体に近い側の部位、破片、玉継手、向きのバネ。<c>Straight</c> は折れた瞬間（折れる前の骨）の相対の向き。</summary>
    private readonly record struct FleshLink(int Stub, int Fragment, int Socket, int Spring, float TearForce, float BendTorque, FleshBridge? Bridge, float FullHz, Quaternion Straight);

    private readonly List<FleshLink> _fleshLinks = [];

    /// <summary>骨が折れて、肉だけでつながっている所の数（調べもの・表示用）。</summary>
    public int Fractures => _fleshLinks.Count;

    /// <summary>折れた所の破片がまだ肉でつながっているか。</summary>
    public bool HangsByFlesh(int fragment) => _fleshLinks.Exists(l => l.Fragment == fragment);

    /// <summary>
    /// 折れた骨の両側を、切れ目をまたいで残った肉でつなぐ: やわらかい玉継手（裂ける力を超えたら千切れる）と、駆動の無い弱い向きのバネ
    /// （目標は今のまっすぐな向き。肉の断面が曲げで持ちこたえるトルクまでしか出さない）。
    /// </summary>
    private void JoinByFlesh(int stub, int fragment, BoneBreak broken) => Link(stub, fragment, broken.Point, broken.TearForce, broken.BendTorque, broken.Bridge);

    private void Link(int stub, int fragment, Vector3 point, float tear, float bend, FleshBridge? bridge, Quaternion? straight = null)
    {
        var section = bridge?.Measure();
        if (section is { Count: 0 })
        {
            return;
        }
        var a = _world.GetState(stub);
        var b = _world.GetState(fragment);
        var socket = _world.AddBallSocket(stub, fragment,
            Vector3.Transform(point - a.Position, Quaternion.Conjugate(a.Orientation)),
            Vector3.Transform(point - b.Position, Quaternion.Conjugate(b.Orientation)),
            frequency: _tuning.FractureLinkHz, dampingRatio: 1f);
        _world.MakeBreakable(socket, section?.Tear ?? tear);
        var relative = Quaternion.Concatenate(b.Orientation, Quaternion.Conjugate(a.Orientation));
        var fullHz = FractureSpringHz(fragment, point);
        // 肉の柱を並列のせん断ばねとして扱う: k は断面積に比例、Hz は sqrt(k) に比例。
        var spring = _world.AddAngularServo(stub, fragment, relative, fullHz * MathF.Sqrt(section?.Fraction ?? 1f), 1f, _tuning.ArmServoMaxSpeed, 0f, section?.Bend ?? bend);
        _fleshLinks.Add(new FleshLink(stub, fragment, socket, spring, tear, bend, bridge, fullHz, straight ?? relative));
    }

    /// <summary>
    /// 折れた骨をつなぐ向きのバネの固有振動数 [Hz]: 折れた先（<paramref name="fragment"/> と、関節でそこにぶら下がる部位）を、折れ目
    /// <paramref name="point"/> を支点に重心へ集めた振り子として見て、水平に突き出したとき自分の重さで <see cref="FighterTuning.FractureSagRadians"/>
    /// だけたわむバネ: k = m g d / θ。
    /// </summary>
    private float FractureSpringHz(int fragment, Vector3 point)
    {
        const float Gravity = 9.81f;
        var mass = 0f;
        var moment = Vector3.Zero;
        var hanging = HangingFrom(fragment);
        // 折れた先の手にはめている物（グローブ）も、折れた先の重さ（握った武器はやがて抜けるので数えない）。
        foreach (var id in hanging.Concat(_deadGrips.Where(g => g.Worn && hanging.Contains(g.Hand)).Select(g => g.Held)).ToList())
        {
            var m = _world.GetMass(id);
            mass += m;
            moment += _world.GetState(id).Position * m;
        }

        var lever = mass > 0f ? Vector3.Distance(moment / mass, point) : 0f;
        // 欲しいバネ定数 k = m g d / θ。向きのバネ（角度のサーボ）の固さは、つないだ剛体の重心まわりの慣性で数える（k = I ω²）ので、
        // 折れた先の剛体の、骨の軸に直角な向きの慣性モーメントで振動数へ直す。
        var stiffness = mass * Gravity * lever / MathF.Max(1e-3f, _tuning.FractureSagRadians);
        var inertia = _world.GetLocalInertiaDiagonal(fragment);
        var across = MathF.Max(1e-7f, MathF.Max(inertia.Y, inertia.Z));
        return MathF.Sqrt(stiffness / across) / (2f * MathF.PI);
    }

    /// <summary>剛体 <paramref name="root"/> と、関節でそこから先にぶら下がる部位（体の関節の親子をたどる）。</summary>
    private List<int> HangingFrom(int root)
    {
        var parts = new List<int> { root };
        for (var i = 0; i < parts.Count; i++)
        {
            foreach (var joint in _joints)
            {
                if (joint.ParentPart == parts[i] && !parts.Contains(joint.ChildPart))
                {
                    parts.Add(joint.ChildPart);
                }
            }
        }

        return parts;
    }

    /// <summary>
    /// 部位 <paramref name="part"/> が（もう一度）切れた: 前の骨折でそこにぶら下がっていた肉のつなぎは、切れ目より先（前の切れ目は今の切れ目より
    /// 遠い）なので、新しい破片 <paramref name="fragment"/> へ付け替える。破片が無ければ外す（ぶら下がっていた先は落ちる）。
    /// </summary>
    private void MoveFleshLinks(int part, int? fragment)
    {
        for (var i = _fleshLinks.Count - 1; i >= 0; i--)
        {
            var link = _fleshLinks[i];
            if (link.Stub != part)
            {
                continue;
            }

            var point = _world.GetJointAnchors(link.Socket)?.AnchorA;
            foreach (var id in new[] { link.Socket, link.Spring })
            {
                if (_world.HasConstraint(id))
                {
                    _world.RemoveConstraint(id, forget: true);
                }
            }

            _fleshLinks.RemoveAt(i);
            if (fragment is { } to && point is { } at)
            {
                var next = Voxels?.Fragments.FirstOrDefault(p => p.Body.BodyId == to)?.Body;
                Link(to, link.Fragment, at, link.TearForce, link.BendTorque, next is null ? link.Bridge : link.Bridge?.MoveStub(next), link.Straight);
            }
        }
    }

    /// <summary>
    /// 力の抜けた手（<paramref name="arm"/>）がまだ握っている物・はめた物で、部位 <paramref name="part"/> に付いているものを、手の今の剛体
    /// （<see cref="Arm.GloveBody"/>）へ付け替える。<paramref name="handGone"/> なら手が無いので放す。
    /// </summary>
    private void MoveHeldBy(int part, Arm arm, bool handGone)
    {
        for (var i = _deadGrips.Count - 1; i >= 0; i--)
        {
            var grip = _deadGrips[i];
            if (grip.Hand != part || arm.GloveBody == part && !handGone)
            {
                continue;
            }

            if (_world.HasConstraint(grip.Socket))
            {
                _world.RemoveConstraint(grip.Socket, forget: true);
            }

            if (handGone)
            {
                _deadGrips.RemoveAt(i);
                continue;
            }

            var link = _world.AddBallSocket(arm.GloveBody, grip.Held, arm.GloveLocal, grip.HeldLocal, frequency: 17.87f, dampingRatio: 1f);
            _deadGrips[i] = grip with { Socket = link, Hand = arm.GloveBody };
        }
    }

    /// <summary>
    /// 力の抜けた手が、まだ握っている・はめている物 <paramref name="itemBody"/> の、手の剛体（無ければ null）と、はめた物か。握った人として
    /// 数えない（その手は駆動しない）が、本人の手に付いているので、はめた物は本人を打たず、握った物は手の剛体を打たない。
    /// </summary>
    public (int Hand, bool Worn)? DeadHandOn(int itemBody)
    {
        foreach (var grip in _deadGrips)
        {
            if (grip.Held == itemBody && _world.HasConstraint(grip.Socket))
            {
                return (grip.Hand, grip.Worn);
            }
        }

        return null;
    }

    /// <summary>肉が千切れた所（玉継手が裂ける力を超えて外れた）は、向きのバネも外す（遠い側は落ちる）。</summary>
    private void WatchFleshLinks()
    {
        for (var i = _fleshLinks.Count - 1; i >= 0; i--)
        {
            var link = _fleshLinks[i];
            var section = link.Bridge?.Measure();
            if (_world.HasConstraint(link.Socket) && section is not { Count: 0 })
            {
                if (section is { } left)
                {
                    _world.MakeBreakable(link.Socket, left.Tear);
                    _world.SetAngularServoSettings(link.Spring, link.FullHz * MathF.Sqrt(left.Fraction), left.Bend);
                }
                continue;
            }

            if (_world.HasConstraint(link.Socket))
            {
                _world.RemoveConstraint(link.Socket, forget: true);
            }

            if (_world.HasConstraint(link.Spring))
            {
                _world.RemoveConstraint(link.Spring, forget: true);
            }

            _fleshLinks.RemoveAt(i);
            if (link.Fragment == Parts.Head)
            {
                // 首をつないでいた肉が千切れた（裂ける力を超えた・肉が削られきった）: 頭が離れた。
                _detached.Add(Parts.Head);
                Die("neck");
            }
        }
    }

    /// <summary>力の抜けていく手が、まだ握っている物: つないでいる玉継手、握っている物の剛体、握りが抜け始めてからの時間。</summary>
    /// <param name="Socket">手と物をつなぐ玉継手。</param>
    /// <param name="Held">握っている（はめている）物の剛体。</param>
    /// <param name="Hand">手が付いている剛体（前腕、前腕が切れたらその先の破片）。</param>
    /// <param name="HeldLocal">握る所（物のローカル）。手が別の剛体へ移ったら、つなぎ直すのに使う。</param>
    /// <param name="Since">握りが抜け始めてからの時間 [s]。</param>
    /// <param name="Worn">はめた物（握っているのではないので、抜けない）。</param>
    /// <param name="Side">どちらの腕の手か（腕が生え直して手の剛体が変わっても、握っている元の手を見分ける）。</param>
    private readonly record struct DeadGrip(int Socket, int Held, int Hand, Vector3 HeldLocal, float Since, bool Worn, Hand Side);

    private readonly List<DeadGrip> _deadGrips = [];

    /// <summary>使えなくなった腕の手が、まだ握っている武器の数（はめた物は数えない。調べもの用）。</summary>
    public int DeadGrips => _deadGrips.Count(g => !g.Worn);

    /// <summary>
    /// 腕 <paramref name="arm"/> が駆動しなくなった: 手首の筋肉は外す。握っていた武器（添えていた武器）は、手が付いている剛体（前腕、
    /// 前腕が切れたらその先の破片）につないだまま、力の抜けていく握りとして残す（<see cref="RelaxDeadGrips"/>）。はめた物は手に付いたまま
    /// （握っているのではない）。<paramref name="handGone"/> なら、握る手そのものが無い（すぐ放す）。両手で持っていれば、もう一方の手は:
    /// こちらが利き手なら添えるのをやめ（利き手の指令が無くなる）、こちらが添えた手なら片手で持つ。
    /// </summary>
    private void LoosenGrip(Arm arm, bool handGone)
    {
        var other = _arms[1 - (int)arm.Hand];
        if (other.Support is { } otherSupport && otherSupport.Main == arm.Hand)
        {
            other.ReleaseSupport(_world); // 利き手が使えなくなった: 添えていた手も放す
        }

        int body, socket;
        Vector3 grip;
        int? wrist;
        var worn = arm.Glove;
        if (arm.Held is { Socket: { } heldSocket } held)
        {
            (body, socket, grip, wrist) = (held.Body, heldSocket, arm.SocketOn(held.GripLocal, !worn), held.Wrist);
        }
        else if (arm.Support is { Socket: { } supportSocket } support)
        {
            (body, socket, grip, wrist) = (support.Body, supportSocket, arm.SocketOn(support.GripLocal, handle: true), support.Wrist);
            var main = _arms[(int)support.Main];
            if (main.Held is not null && !main.Severed)
            {
                // 添えていた手が使えなくなった: 利き手は片手で持つ（手首のバネが 1/3）。
                main.WristShare = _tuning.OneHandWristShare;
                main.SetWristStrength(_world, _tuning, main.LastWristScale);
            }
        }
        else
        {
            arm.Unwield(_world);
            arm.ReleaseSupport(_world); // 握る前に添えに行っていた手
            return;
        }

        if (wrist is { } w && _world.HasConstraint(w))
        {
            _world.RemoveConstraint(w, forget: true);
        }

        if (_world.HasConstraint(socket))
        {
            _world.RemoveConstraint(socket, forget: true);
        }

        arm.RemoveWristStops(_world); // 力の抜けた手首は止めも無い（握りは玉継手だけ）
        arm.Abandon();
        if (handGone)
        {
            return;
        }

        arm.WornLoose |= worn;

        // 手が付いている剛体（前腕、前腕が切れたら破片）と握る所を、つなぎ直す（切れた前腕の切り株の側に残った玉継手は、空を握っている）。
        var link = _world.AddBallSocket(arm.GloveBody, body, arm.GloveLocal, grip, frequency: 17.87f, dampingRatio: 1f);
        _deadGrips.Add(new DeadGrip(link, body, arm.GloveBody, grip, 0f, worn, arm.Hand));
    }

    /// <summary>
    /// 力の抜けていく手の握り: 持ちこたえる力は掴みの強さから exp(−t / <see cref="FighterTuning.DeadGripRelaxSeconds"/>) で落ちる。
    /// その力を超えて引かれたら（振られる武器・ぶら下がる腕の重さ）抜ける。手と武器の軽い方の重さも支えられなくなったら、止まっていても抜ける。
    /// </summary>
    private void RelaxDeadGrips(float dt)
    {
        for (var i = _deadGrips.Count - 1; i >= 0; i--)
        {
            if (_deadGrips[i].Worn)
            {
                continue; // はめた物は手に付いたまま
            }

            var grip = _deadGrips[i] with { Since = _deadGrips[i].Since + dt };
            var hold = _tuning.GrabBreakForce * MathF.Exp(-grip.Since / MathF.Max(1e-3f, _tuning.DeadGripRelaxSeconds));
            if (!_world.HasConstraint(grip.Socket) || !GripHolds(hold, _world.GetMass(grip.Held), _world.GetMass(grip.Hand)))
            {
                if (_world.HasConstraint(grip.Socket))
                {
                    _world.RemoveConstraint(grip.Socket, forget: true);
                }

                _deadGrips.RemoveAt(i);
                continue;
            }

            _world.MakeBreakable(grip.Socket, hold);
            _deadGrips[i] = grip;
        }
    }

    /// <summary>力の抜けた手 <paramref name="hand"/> が、握っていた物 <paramref name="body"/> に継手でつながっている点（物のローカル）。無ければ null。</summary>
    internal Vector3? DeadGripPoint(Hand hand, int body)
    {
        foreach (var grip in _deadGrips)
        {
            if (!grip.Worn && grip.Side == hand && grip.Held == body)
            {
                return grip.HeldLocal;
            }
        }

        return null;
    }

    /// <summary>力の抜けた手 <paramref name="hand"/> の中に、握っていた物 <paramref name="body"/> のセルが残っていない: 握りの継手を外す（物は落ちる）。はめた物は外さない。</summary>
    internal void ReleaseDeadGrip(Hand hand, int body)
    {
        for (var i = _deadGrips.Count - 1; i >= 0; i--)
        {
            if (_deadGrips[i].Worn || _deadGrips[i].Side != hand || _deadGrips[i].Held != body)
            {
                continue;
            }

            if (_world.HasConstraint(_deadGrips[i].Socket))
            {
                _world.RemoveConstraint(_deadGrips[i].Socket, forget: true);
            }

            _deadGrips.RemoveAt(i);
        }
    }

    /// <summary>
    /// 握りが物を保持できるか: 握りが持ちこたえる力 <paramref name="hold"/> [N] が、手と物の軽い方の重さ以上（力の抜けていく手が武器を落とす式。
    /// <see cref="RelaxDeadGrips"/> と、休みに武器を支給するかの判断 <see cref="CanHoldWeapon"/> が同じ式を通る: CLAUDE.md §1.5）。
    /// </summary>
    private static bool GripHolds(float hold, float heldMass, float handMass)
    {
        const float Gravity = 9.81f;
        return hold >= MathF.Min(heldMass, handMass) * Gravity;
    }

    /// <summary>
    /// 手 <paramref name="hand"/> が、質量 <paramref name="mass"/> [kg] の武器を保持できるか（休みの武器の支給: <see cref="BoxingGame"/>）。
    /// 腕が駆動していて（切り落とされていない・手がある・前腕が体に付いている）、握りが持ちこたえる力（掴みの強さ
    /// <see cref="FighterTuning.GrabBreakForce"/> × 前腕の筋肉の残り。神経の働きも掛ける）が、手と武器の軽い方の重さを支えられる
    /// （力の抜けていく手が武器を落とすのと同じ式 <see cref="GripHolds"/>）。
    /// </summary>
    public bool CanHoldWeapon(Hand hand, float mass)
    {
        var arm = _arms[(int)hand];
        if (IsDead || arm.Severed || arm.HandGone || _detached.Contains(arm.Forearm))
        {
            return false;
        }

        return GripHolds(_tuning.GrabBreakForce * Remaining(arm.Forearm, felt: true), mass, _world.GetMass(arm.GloveBody));
    }

    /// <summary>
    /// 切り落とされた破片と、それにぶら下がって外れた部位は、体の自己衝突の除外から出す: 体（と相手と床）にぶつかるようにし、
    /// 互いの間と、破片と体に残った切り株の間だけはぶつけない（つながっている・切り口で接している）。
    /// </summary>
    private void SeparateCollisions(int stub, int? fragment)
    {
        var loose = fragment is { } piece ? _detached.Append(piece).ToList() : [.. _detached];
        foreach (var id in loose)
        {
            _world.SetCollisionGroup(id, null);
        }

        for (var a = 0; a < loose.Count; a++)
        {
            for (var b = a + 1; b < loose.Count; b++)
            {
                _world.SetPairCollisionEnabled(loose[a], loose[b], false);
            }
        }

        if (fragment is { } cut)
        {
            _world.SetPairCollisionEnabled(cut, stub, false);
        }
    }

    /// <summary>2 つの部位をつなぐ筋肉（腕・脚のサーボ）を外す。</summary>
    private void RemoveServosBetween(int a, int b)
    {
        int[] servos = [_legs.LeftHip, _legs.RightHip, _legs.LeftKnee, _legs.RightKnee, _legs.LeftAnkle, _legs.RightAnkle,
            _arms[0].ShoulderServo, _arms[0].ElbowServo, _arms[1].ShoulderServo, _arms[1].ElbowServo,
            .. _rearLegs.SelectMany(l => new[] { l.HipServo, l.KneeServo, l.AnkleServo })];
        foreach (var servo in servos)
        {
            if (_world.GetConstraintBodies(servo) is { } bodies && ((bodies.BodyA == a && bodies.BodyB == b) || (bodies.BodyA == b && bodies.BodyB == a)))
            {
                _world.RemoveConstraint(servo);
            }
        }
    }

    private bool Changed(int slot, float value)
    {
        if (MathF.Abs(_servoSettings[slot] - value) <= 0.005f * MathF.Max(1e-3f, MathF.Abs(value)))
        {
            return false;
        }

        _servoSettings[slot] = value;
        return true;
    }

    // P-002: 骨盤 1 点に掛けると質量比で発散しやすいので、骨盤と胸へ質量比で配分する。
    private void ApplySharedImpulse(Vector3 impulse)
    {
        if (UsesHipDrive && Parts.Abdomen is { } abdomen && !_detached.Contains(abdomen) && !_detached.Contains(Parts.Chest))
        {
            // 腰から打つ体: 水平の力（脚と床が腰を運ぶ）は骨盤だけへ。上体は背骨の関節で付いてくる（遅れ・慣性は物理で出る）。
            // 縦の支え（立つ近道のホバー）は胴の 3 つへ質量の比で分ける（上体の重さを背骨の関節に吊らせない）。
            var p = _world.GetMass(Parts.Pelvis);
            var a = _world.GetMass(abdomen);
            var c = _world.GetMass(Parts.Chest);
            var sum = p + a + c;
            var lift = new Vector3(0f, impulse.Y, 0f);
            BodyImpulse(Parts.Pelvis, (impulse - lift) + (lift * (p / sum)));
            BodyImpulse(abdomen, lift * (a / sum));
            BodyImpulse(Parts.Chest, lift * (c / sum));
            return;
        }

        var pelvisMass = _world.GetMass(Parts.Pelvis);
        var chestMass = _world.GetMass(Parts.Chest);
        var total = pelvisMass + chestMass;
        BodyImpulse(Parts.Pelvis, impulse * (pelvisMass / total));
        BodyImpulse(Parts.Chest, impulse * (chestMass / total));
    }
}

using MiniRing.Body;
using System.Numerics;
using Aigis.Physics;

namespace MiniRing;

/// <summary>
/// 当たりの有効質量（2026-11-22、ユーザーの指定: 拳に乗る体重を式の近道でなく物理から）。
/// <para>
/// 体は関節でつながった剛体の木（骨盤・腹・胸・頭・腕・脚）。当たった点に向き n の撃力を受けたとき、その点の速度がどれだけ変わるかを、
/// 関節で連なった体全体の慣性から出す（Featherstone の articulated-body inertia。当たった部位を根にして、木の葉から根へ慣性を畳み込む）。
/// 玉継手（肩・股・背骨・首）は力を伝え、回りは自由。蝶番（肘・膝・足首）は軸のまわりだけ自由で、軸に直交するモーメントは伝える。
/// 打撃の接触は数ミリ秒〜十数ミリ秒で、関節の筋（サーボ）がその間に出せる力積は小さいので、関節は受け身（自由）として扱う。
/// </para>
/// <para>
/// だから「体重が乗る」のは物理の結果になる: 肩 → 肘 → 拳がまっすぐ並んで当たる向きへ揃えば、骨（関節の拘束）を通して胴の質量まで伝わり重く、
/// 肘が曲がって当たる向きと外れれば前腕が肘で回って逃げて軽い。胴がひねられて肩が前へ出ていれば、腕は胴に対して揃う。
/// 床・脚の支えはこの短い間では効かないとみなす（体は宙の木）。
/// </para>
/// </summary>
public sealed partial class Fighter
{
    /// <summary>当たりを関節で連なった体の衝突として解くか（体の版 121 から、関節駆動でない体は全部これ。関節駆動の体は自前の接触の力積を使う）。</summary>
    internal bool UsesArticulatedImpact => !_tuning.JointDrive;

    /// <summary>
    /// 部位 <paramref name="body"/>（体の部位、または手にはめた物・握った物の剛体）の点 <paramref name="point"/> に向き <paramref name="direction"/> の撃力を受けたときの、
    /// 関節で連なった体全体の有効質量 [kg]（その点のその向きの速度の変化 = 撃力 ÷ この値）。手にはめた物はその手の前腕に固く付いているとみなし、
    /// 柄を握った武器は手首の関節（<see cref="HeldInertia"/>）で前腕につながる。
    /// 体の部位でも手の物でもなければ、その剛体の質量。
    /// </summary>
    public float ArticulatedMass(int body, Vector3 point, Vector3 direction, float closingSpeed = 0f)
    {
        if (direction.LengthSquared() < 1e-12f)
        {
            return _world.GetMass(body);
        }

        var n = Vector3.Normalize(direction);
        if (RootPartOf(body) is not { } start)
        {
            return _world.GetMass(body);
        }

        // 根は自由な体: 点に [0; n] の撃力（点まわりのモーメント 0）。速度の変化の並進の分が点の速度の変化。
        var rootInertia = HandleArmOf(body) is { } arm ? HeldInertia(arm, point, n, closingSpeed) : FoldedInertia(start, point, closingSpeed);
        Span<double> dv = stackalloc double[6];
        rootInertia.Solve([0, 0, 0, n.X, n.Y, n.Z], dv);
        var along = (dv[3] * n.X) + (dv[4] * n.Y) + (dv[5] * n.Z);
        return along > 1e-9 ? (float)(1.0 / along) : _world.GetMass(body);
    }

    /// <summary>
    /// 撃力 <paramref name="impulse"/> を点 <paramref name="point"/> に受けた（または与えた）ときの動きを、部位 <paramref name="body"/> と、それがつながっている体の木へ配る（P9-3）。
    /// 連なった体の有効質量 <paramref name="effectiveMass"/>（<see cref="ArticulatedMass"/>）で解いた、点の速度の変化 J / M_eff を当たった部位が受け（部位の質量 × J / M_eff の力積）、
    /// 残りの運動量（J − その分）は木のほかの部位が同じ速度の変化で受ける。運動量は撃力のとおりに保存する。以前は撃力を当たった部位 1 つへそのまま作用させていて、
    /// 軽い部位（上腕・肩・前腕、2〜3 kg）が 1 歩で 10 m/s を超えて弾かれ、関節の拘束が受けきれずに体が飛ぶことがあった（蹴りの試し、種 115）。
    /// 当たった部位が体の部位でなければ（手にはめた物・握った物）、その剛体も 1 つの部位として数える。木につながっていない剛体は、その 1 つだけが受ける。
    /// </summary>
    public void SpreadImpulse(int body, Vector3 point, Vector3 impulse, float effectiveMass)
    {
        // 角力積は掛けない（2026-12-09）: 有効質量は関節でつながった木の慣性（回りの拘束を含む）で測った当たる点の質量なので、点の動きは
        // その質量の線の力積で決まり、軽い部位 1 つへ r × J の角力積まで掛けると同じ回転を二重に数える。足（慣性が小さい）は
        // 1 歩で 2500 rad/s まで回され、当たる速さ（線速度 + 角速度 × r）が 40 m/s と出て撃力がさらに増えた（boutstat --speedlog）。
        var own = _world.GetMass(body);
        var local = effectiveMass > own ? impulse * (own / effectiveMass) : impulse; // 当たった部位の分: 質量 × (J / M_eff)（有効質量が部位より軽いことは無い）
        _world.ApplyLinearImpulse(body, local);
        var rest = impulse - local;
        if (rest.LengthSquared() < 1e-12f || RootPartOf(body) is not { } start)
        {
            return;
        }

        FoldedInertia(start, point, 0f); // 木の部位を _impactOrder に並べる
        var bodies = _spreadBodies;
        bodies.Clear();
        foreach (var (part, _, _) in _impactOrder)
        {
            bodies.Add(part);
        }

        foreach (var arm in _arms)
        {
            // 前腕に付いた手の物（グローブ・握った武器）も腕と一緒に動く（置き去りにすると手との拘束が伸びて、武器が自分の体へ入る）。
            if (!arm.Severed && arm.Held is { } held && bodies.Contains(arm.Forearm) && !bodies.Contains(held.Body))
            {
                bodies.Add(held.Body);
            }
        }

        var others = 0.0;
        foreach (var id in bodies)
        {
            if (id != body)
            {
                others += _world.GetMass(id);
            }
        }

        if (others < 1e-6)
        {
            return;
        }

        var dv = rest / (float)others;
        foreach (var id in bodies)
        {
            if (id != body)
            {
                _world.ApplyLinearImpulse(id, dv * _world.GetMass(id));
            }
        }
    }

    private readonly List<int> _spreadBodies = [];

    /// <summary>
    /// 頭が撃力 <paramref name="blow"/> を受けたときの、頭の回転の速さの変化 [rad/s]（ワールド）。拳の有効質量（<see cref="ArticulatedMass"/>）と同じ
    /// 関節で連なった体の慣性（頭を根に畳む）で解く: 頭は首の関節で胴とつながり、打撃の接触の間（<see cref="FighterTuning.ImpactContactSeconds"/>）に
    /// 首の筋が固めた分（<see cref="Bracing"/>）も胴へ逃げる。首が断たれた頭は自由な剛体として回る（前の式 ω = I⁻¹ (r × J) と同じ）。
    /// 体の版 108 までは頭を自由な剛体として回していた（首の関節と首の筋が受け止める分を数えず、あご・こめかみへの 1 発で頭の回りを 2 倍ほどに見積もっていた）。
    /// </summary>
    internal Vector3 HeadSpinOf(in HeadBlow blow)
    {
        var head = Parts.Head;
        var state = _world.GetState(head);
        if (RootPartOf(head) is not { } start)
        {
            var local = Vector3.Transform(blow.Twist, Quaternion.Conjugate(state.Orientation)) / _world.GetLocalInertiaDiagonal(head);
            return Vector3.Transform(local, state.Orientation);
        }

        // 撃力の点まわりの空間の力積 [M; J]（M は頭の重心まわりの回し + 重心から点までのずれの分）。
        var point = blow.Point;
        var moment = blow.Twist + Vector3.Cross(state.Position - point, blow.Impulse);
        var inertia = FoldedInertia(start, point, blow.Speed);
        Span<double> dv = stackalloc double[6];
        inertia.Solve([moment.X, moment.Y, moment.Z, blow.Impulse.X, blow.Impulse.Y, blow.Impulse.Z], dv);
        return new Vector3((float)dv[0], (float)dv[1], (float)dv[2]);
    }

    /// <summary>拳と柄をつなぐ玉継手のばね [Hz] と減衰比（臨界）。握るときの拘束と、有効質量の式（<see cref="HeldInertia"/>）が同じ値を読む。</summary>
    private const float GripSocketHz = 17.87f;
    private const float GripSocketDamping = 1f;

    /// <summary>その武器の柄を握っている腕（はめた物・力の抜けた手なら null）。</summary>
    private Arm? HandleArmOf(int body)
    {
        foreach (var arm in _arms)
        {
            if (!arm.Severed && !arm.Glove && arm.Held?.Body == body)
            {
                return arm;
            }
        }

        return null;
    }

    /// <summary>剛体 1 つの、点 <paramref name="point"/> をその向きに動かすときの有効質量 [kg]（回りも含む）。武器が自分だけで動くときの重さ。</summary>
    public float PointMass(int body, Vector3 point, Vector3 direction)
    {
        var s = _world.GetState(body);
        var turn = Vector3.Transform(Vector3.Cross(point - s.Position, direction), Quaternion.Conjugate(s.Orientation));
        return 1f / ((1f / _world.GetMass(body)) + Vector3.Dot(turn, turn / Vector3.Max(_world.GetLocalInertiaDiagonal(body), new Vector3(1e-12f))));
    }

    /// <summary>握った武器の点に、武器自身の有効質量（<see cref="PointMass"/>）のほかに乗る腕と体の質量 [kg]。</summary>
    public float MassBehindHeld(int weapon, Vector3 point, Vector3 direction, float closingSpeed = 0f) =>
        MathF.Max(0f, ArticulatedMass(weapon, point, direction, closingSpeed) - PointMass(weapon, point, Vector3.Normalize(direction)));

    /// <summary>
    /// 柄を握った武器を根にして、握った腕と体を手首の関節でつないだ空間の慣性（体の版 160）。手首は握りの点のばね（<see cref="GripSocketHz"/>）の玉継手で、回りは手首の筋（体が使うのと同じサーボ:
    /// <see cref="Arm.WristHz"/>・<see cref="Arm.WristDamping"/>・<see cref="Arm.WristTorqueBudget"/>）が出せる力積までしか受け止めない（<see cref="Braced"/>）。
    /// だから腕の重さは握りの近くでは丸ごと乗り、刃の先ほど手首で折れて乗らなくなる。前腕に固く付いているとみなすと、物打ちに乗る腕を 2 倍以上に数えた（docs/BLADE_CUT_STUDY.md §11）。
    /// 添えた手の腕も同じ手首でつなぐ。両腕と胸は輪になるので、添えた腕は肩で切って別の枝にする（体の重さは握った腕の側だけを通る）。
    /// </summary>
    private Spatial HeldInertia(Arm arm, Vector3 point, Vector3 direction, float closingSpeed)
    {
        var body = arm.Held!.Value.Body;
        Arm? support = null;
        foreach (var other in _arms)
        {
            support = other != arm && !other.Severed && other.Support is { Socket: not null } s && s.Body == body ? other : support;
        }

        var sum = Spatial.Of(_world.GetMass(body), _world.GetState(body), _world.GetLocalInertiaDiagonal(body), point);
        sum = sum.Add(Behind(arm, FoldedInertia(arm.Forearm, point, closingSpeed, without: support?.UpperArm, bareHand: body)));
        return support is null ? sum : sum.Add(Behind(support, FoldedInertia(support.Forearm, point, closingSpeed, without: Parts.Chest, bareHand: body)));

        Spatial Behind(Arm holding, in Spatial chain)
        {
            var wrist = new ImpactJoint(holding.GlovePosition(_world), null, default, false);
            var d = _world.GetState(body).Position - wrist.Anchor;
            var local = _world.GetLocalInertiaDiagonal(body);
            var inertia = MathF.Max(local.X, MathF.Max(local.Y, local.Z)) + (_world.GetMass(body) * d.LengthSquared());
            var hz = holding.WristHz(_tuning) * MathF.Sqrt(holding.WristTorqueBudget(_tuning) / MathF.Max(1e-6f, holding.WristTorque(_tuning) * _tuning.TorqueScale));
            var torque = holding.WristTorqueBudget(_tuning) * holding.LastWristScale;
            // 握りのばねの質量は、握りの点でそれぞれの剛体を当たる向きに動かすときの質量の直列（接触ソルバーの柔らかい拘束と同じ取り方）。
            var pair = 1f / ((1f / PointMass(body, wrist.Anchor, direction)) + (1f / PointMass(holding.GloveBody, wrist.Anchor, direction)));
            return Transmit(chain, wrist, point, Braced(inertia * MathF.Pow(2f * MathF.PI * hz, 2f), holding.WristDamping(_tuning), inertia, torque, Vector3.Distance(point, wrist.Anchor), closingSpeed),
                give: Braced(pair * MathF.Pow(2f * MathF.PI * GripSocketHz, 2f), GripSocketDamping, pair, 0f, 0f, 0f));
        }
    }

    /// <summary>
    /// 部位 <paramref name="start"/> を根にして、いまつながっている関節で結んだ体の木の慣性を、点 <paramref name="point"/> まわりへ葉から根へ畳んだ空間の慣性
    /// （Featherstone の articulated-body inertia。関節の筋の構えは <see cref="Bracing"/>）。<paramref name="without"/> の部位とその先は木に入れず、
    /// 手の物 <paramref name="bareHand"/> の質量は前腕に足さない。
    /// </summary>
    private Spatial FoldedInertia(int start, Vector3 point, float closingSpeed, int? without = null, int? bareHand = null)
    {
        // 木: 付いている部位どうしを、いまもつながっている関節で結ぶ（折れた・外れた所はつながっていない）。
        // 木の一時置き場は使い回す（呼ぶたびに作ると、武器どうしの接触のたびに割り当てが出る）。並びは前と同じ（挿入の順）。
        var edges = _impactEdges;
        foreach (var list in edges.Values)
        {
            list.Clear();
            _impactListPool.Push(list);
        }

        edges.Clear();
        foreach (var joint in _joints)
        {
            if (_detached.Contains(joint.ParentPart) || _detached.Contains(joint.ChildPart))
            {
                continue;
            }

            var rigid = Build.Plan.RigidThorax && joint.Joint == HumanoidRagdoll.RagdollJoint.Spine
                && joint.ParentPart == Parts.Chest && joint.ChildPart == Parts.Pelvis
                && _world.HasConstraint(joint.PrimaryConstraintId);
            var anchor = _world.GetJointAnchors(joint.PrimaryConstraintId)?.AnchorA;
            if (!rigid && anchor is null)
            {
                continue;
            }

            var axis = KindOf(joint.ChildPart) == BodyPartKind.Coxa
                ? Vector3.Transform(Vector3.UnitZ, _world.GetState(joint.ParentPart).Orientation)
                : HingeAxis(joint.Joint, joint.ParentPart);
            var j = new ImpactJoint(anchor.GetValueOrDefault(), axis, joint.Joint, rigid);
            Add(joint.ParentPart, joint.ChildPart, j);
            Add(joint.ChildPart, joint.ParentPart, j);
        }

        // 根から幅優先で並べ、葉から根へ畳む。
        var order = _impactOrder;
        order.Clear();
        order.Add((start, -1, default));
        var seen = _impactSeen;
        seen.Clear();
        seen.Add(start);
        if (without is { } cut)
        {
            seen.Add(cut);
        }

        for (var i = 0; i < order.Count; i++)
        {
            if (!edges.TryGetValue(order[i].Part, out var next))
            {
                continue;
            }

            foreach (var (other, joint) in next)
            {
                if (seen.Add(other))
                {
                    order.Add((other, order[i].Part, joint));
                }
            }
        }

        var inertia = _impactInertia;
        inertia.Clear();
        foreach (var (part, _, _) in order)
        {
            inertia[part] = SpatialInertia(part, point, bareHand);
        }

        for (var i = order.Count - 1; i > 0; i--)
        {
            var (part, parent, joint) = order[i];
            inertia[parent] = inertia[parent].Add(joint.Rigid
                ? inertia[part]
                : Transmit(inertia[part], joint, point, Bracing(joint, part, point, closingSpeed)));
        }

        return inertia[start];

        void Add(int a, int b, ImpactJoint j)
        {
            if (!edges.TryGetValue(a, out var list))
            {
                edges[a] = list = _impactListPool.Count > 0 ? _impactListPool.Pop() : [];
            }

            list.Add((b, j));
        }
    }

    private readonly Dictionary<int, List<(int Other, ImpactJoint Joint)>> _impactEdges = [];
    private readonly Stack<List<(int Other, ImpactJoint Joint)>> _impactListPool = new();
    private readonly List<(int Part, int Parent, ImpactJoint Joint)> _impactOrder = [];
    private readonly HashSet<int> _impactSeen = [];
    private readonly Dictionary<int, Spatial> _impactInertia = [];

    /// <summary>
    /// 関節の筋の構え: 打撃の接触の間（<see cref="FighterTuning.ImpactContactSeconds"/> = T）に、関節の筋（体が使うのと同じサーボのばね k・減衰 b）が
    /// 関節の回りを受け止める分を、関節の回りに足す慣性 D [kg·m²] とみなす: D = k T²/π² + b T（半周期の正弦の接触の間のばねと減衰の力積）。
    /// k は筋のばねの振動数 f と、関節より先の部位の関節まわりの慣性 I から k = I (2πf)²、b は臨界減衰 2√(k I)。
    /// 筋の力には上限がある: 接触の間に関節が出せる角の力積は τ_max T で、打撃が関節を回そうとする速さ v / r（r は関節から当たった点まで）を止めるには
    /// D (v / r) だけ要るので、D ≤ τ_max T r / v（打撃が速いほど、筋は関節を固めきれずに曲がる）。v が 0（速さを渡さない）なら上限を掛けない。
    /// 疲れによる筋の弱り（2026-11-22、スタミナの仕様）: ばね k も出せるトルクも、その関節を動かす部位の駆動の割合 <see cref="VigorOf"/> に比例して落ちる
    /// （酸素の切れた腕は当たりの瞬間に関節を固められない）。意識による弱りは入れない（反射の固さ）。
    /// </summary>
    private double Bracing(ImpactJoint joint, int child, Vector3 point, float closingSpeed)
    {
        var t = _tuning;
        var scale = t.TorqueScale;
        var (hz, maxTorque) = joint.Kind switch
        {
            HumanoidRagdoll.RagdollJoint.LeftShoulder or HumanoidRagdoll.RagdollJoint.RightShoulder => (t.ArmServoHz, 40f * scale),
            HumanoidRagdoll.RagdollJoint.LeftElbow or HumanoidRagdoll.RagdollJoint.RightElbow => (t.ArmServoHz, 30f * scale),
            HumanoidRagdoll.RagdollJoint.Neck => (t.NeckServoHz, t.NeckMaxTorque * scale),
            HumanoidRagdoll.RagdollJoint.LeftHip or HumanoidRagdoll.RagdollJoint.RightHip => (HipServoFrequency, t.HipMaxTorque * scale),
            HumanoidRagdoll.RagdollJoint.LeftKnee or HumanoidRagdoll.RagdollJoint.RightKnee => (LegServoFrequency, t.KneeMaxTorque * scale),
            HumanoidRagdoll.RagdollJoint.LeftAnkle or HumanoidRagdoll.RagdollJoint.RightAnkle => (LegServoFrequency, t.AnkleMaxTorque * scale),
            _ => (0f, t.TrunkRotatorTorque * scale), // 背骨（胴の関節の筋: ばねは DriveRelativeTorso と同じ τ / 可動域）
        };

        var vigor = joint.Kind switch
        {
            HumanoidRagdoll.RagdollJoint.LeftShoulder or HumanoidRagdoll.RagdollJoint.LeftElbow => VigorOf(MuscleRegion.LeftArm),
            HumanoidRagdoll.RagdollJoint.RightShoulder or HumanoidRagdoll.RagdollJoint.RightElbow => VigorOf(MuscleRegion.RightArm),
            HumanoidRagdoll.RagdollJoint.Neck => 1f,
            // 脚の Aigis の左は本人の右（_legParts の並び: aigisLeft の脚が Footwork.Rear = 本人の右）。
            HumanoidRagdoll.RagdollJoint.LeftHip or HumanoidRagdoll.RagdollJoint.LeftKnee or HumanoidRagdoll.RagdollJoint.LeftAnkle => VigorOf(MuscleRegion.RightLeg),
            HumanoidRagdoll.RagdollJoint.RightHip or HumanoidRagdoll.RagdollJoint.RightKnee or HumanoidRagdoll.RagdollJoint.RightAnkle => VigorOf(MuscleRegion.LeftLeg),
            _ => VigorOf(MuscleRegion.Trunk),
        };
        maxTorque *= vigor;
        var s = _world.GetState(child);
        var d = s.Position - joint.Anchor;
        var local = _world.GetLocalInertiaDiagonal(child);
        var inertia = MathF.Max(local.X, MathF.Max(local.Y, local.Z)) + (_world.GetMass(child) * d.LengthSquared());
        var stiffness = (hz > 0f ? inertia * MathF.Pow(2f * MathF.PI * hz, 2f) * vigor : maxTorque / MathF.Max(0.1f, PunchTwistLimit));
        return Braced(stiffness, 1f, inertia, maxTorque, Vector3.Distance(point, joint.Anchor), closingSpeed);
    }

    /// <summary><see cref="Bracing"/> の式: ばね k・減衰比 ζ・先の慣性 I・トルクの上限 τ・関節から当たった点までの r・速さ v → 関節の回りに足す慣性 D。</summary>
    private double Braced(float stiffness, float dampingRatio, float inertia, float maxTorque, float lever, float closingSpeed)
    {
        var damping = 2f * dampingRatio * MathF.Sqrt(stiffness * inertia);
        var contact = _tuning.ImpactContactSeconds;
        double bracing = (stiffness * contact * contact / (MathF.PI * MathF.PI)) + (damping * contact);
        return closingSpeed > 1e-3f ? Math.Min(bracing, maxTorque * contact * MathF.Max(0.02f, lever) / closingSpeed) : bracing;
    }

    /// <summary>関節: 中心（ワールド）と、蝶番なら軸（ワールド。玉継手は null）。</summary>
    private readonly record struct ImpactJoint(Vector3 Anchor, Vector3? Axis, HumanoidRagdoll.RagdollJoint Kind, bool Rigid);

    /// <summary>撃力を受けた剛体の、体の中での根の部位: 付いている部位ならそれ、手にはめた物・握った物ならその手の前腕。</summary>
    private int? RootPartOf(int body)
    {
        if (_all.Contains(body))
        {
            return _detached.Contains(body) ? null : body;
        }

        foreach (var arm in _arms)
        {
            if (!arm.Severed && arm.Held?.Body == body)
            {
                return arm.Forearm;
            }
        }

        return null;
    }

    /// <summary>蝶番の関節の軸（ワールド）: 肘は上腕の Y、膝・足首は親（腿・すね）の X（HumanoidRagdoll が立てた形で作った軸）。それ以外は玉継手（null）。</summary>
    private Vector3? HingeAxis(HumanoidRagdoll.RagdollJoint joint, int parent) => joint switch
    {
        HumanoidRagdoll.RagdollJoint.LeftElbow or HumanoidRagdoll.RagdollJoint.RightElbow
            => Vector3.Transform(Vector3.UnitY, _world.GetState(parent).Orientation),
        HumanoidRagdoll.RagdollJoint.LeftKnee or HumanoidRagdoll.RagdollJoint.RightKnee or HumanoidRagdoll.RagdollJoint.LeftAnkle or HumanoidRagdoll.RagdollJoint.RightAnkle
            => Vector3.Transform(Vector3.UnitX, _world.GetState(parent).Orientation),
        _ => null,
    };

    /// <summary>部位（と、その前腕に付いた手の物）の、点 <paramref name="origin"/> まわりの空間の慣性。</summary>
    private Spatial SpatialInertia(int part, Vector3 origin, int? bareHand = null)
    {
        var sum = Spatial.Of(_world.GetMass(part), _world.GetState(part), _world.GetLocalInertiaDiagonal(part), origin);
        foreach (var arm in _arms)
        {
            if (!arm.Severed && arm.Forearm == part && arm.Held is { } held && held.Body != bareHand)
            {
                sum = sum.Add(Spatial.Of(_world.GetMass(held.Body), _world.GetState(held.Body), _world.GetLocalInertiaDiagonal(held.Body), origin));
            }
        }

        return sum;
    }

    /// <summary>
    /// 子の articulated inertia を、受け身の関節を通して親へ伝わる分にする: I − I S (Sᵀ I S)⁻¹ Sᵀ I（S は関節が許す動きの基底:
    /// 玉継手は中心まわりの 3 つの回り、蝶番は軸まわりの 1 つ）。
    /// <paramref name="give"/> &gt; 0 なら関節の中心もばねでずれる（3 つの並進も許し、その動きに足す質量が give）。
    /// 一時の行列はスタックに置く（2026-11-25: 武器どうしの接触のたびに 6×6 の配列を何十も作り、6 人の試合で 1 フレーム 1 MB を確保していた。
    /// 足し算・掛け算の順は前の配列の版と同じ: 結果はビット単位で同じ）。
    /// </summary>
    private static Spatial Transmit(in Spatial child, ImpactJoint joint, Vector3 origin, double bracing, double give = 0)
    {
        Span<Vector3> axes = stackalloc Vector3[3];
        var k = 3;
        if (joint.Axis is { } axis)
        {
            axes[0] = Vector3.Normalize(axis);
            k = 1;
        }
        else
        {
            axes[0] = Vector3.UnitX;
            axes[1] = Vector3.UnitY;
            axes[2] = Vector3.UnitZ;
        }

        var turns = k;
        k += give > 0 ? 3 : 0;
        Span<double> s = stackalloc double[6 * 6]; // s[m, c] = s[(m * k) + c]
        for (var c = turns; c < k; c++)
        {
            s[((3 + c - turns) * k) + c] = 1;
        }

        for (var c = 0; c < turns; c++)
        {
            var e = axes[c];
            var v = Vector3.Cross(e, origin - joint.Anchor); // 関節の中心まわりの回りの、点 origin での速さ
            s[(0 * k) + c] = e.X;
            s[(1 * k) + c] = e.Y;
            s[(2 * k) + c] = e.Z;
            s[(3 * k) + c] = v.X;
            s[(4 * k) + c] = v.Y;
            s[(5 * k) + c] = v.Z;
        }

        Span<double> u = stackalloc double[6 * 6]; // I S
        for (var r = 0; r < 6; r++)
        {
            for (var c = 0; c < k; c++)
            {
                double acc = 0;
                for (var m = 0; m < 6; m++)
                {
                    acc += child[r, m] * s[(m * k) + c];
                }

                u[(r * k) + c] = acc;
            }
        }

        Span<double> d = stackalloc double[6 * 6]; // Sᵀ I S
        for (var a = 0; a < k; a++)
        {
            for (var b = 0; b < k; b++)
            {
                double acc = 0;
                for (var m = 0; m < 6; m++)
                {
                    acc += s[(m * k) + a] * u[(m * k) + b];
                }

                d[(a * k) + b] = acc + (a != b ? 0 : a < turns ? bracing : give); // 関節の筋の構え: 関節の回りに足す慣性（Bracing）
            }
        }

        Span<double> dInv = stackalloc double[6 * 6];
        Invert(d[..(k * k)], k, dInv[..(k * k)]);
        var result = default(Spatial);
        for (var r = 0; r < 6; r++)
        {
            for (var c = 0; c < 6; c++)
            {
                double acc = 0;
                for (var a = 0; a < k; a++)
                {
                    for (var b = 0; b < k; b++)
                    {
                        acc += u[(r * k) + a] * dInv[(a * k) + b] * u[(c * k) + b];
                    }
                }

                result[r, c] = child[r, c] - acc;
            }
        }

        return result;
    }

    /// <summary>k×k の行列 <paramref name="m"/>（行の順）の逆を <paramref name="inv"/> へ（部分ピボットの消去法）。動きの無い関節（慣性 0）は 0 の行列。</summary>
    private static void Invert(ReadOnlySpan<double> m, int k, Span<double> inv)
    {
        Span<double> a = stackalloc double[6 * 6];
        a = a[..(k * k)];
        m.CopyTo(a);
        inv.Clear();
        for (var i = 0; i < k; i++)
        {
            inv[(i * k) + i] = 1;
        }

        for (var col = 0; col < k; col++)
        {
            var pivot = col;
            for (var r = col + 1; r < k; r++)
            {
                if (Math.Abs(a[(r * k) + col]) > Math.Abs(a[(pivot * k) + col]))
                {
                    pivot = r;
                }
            }

            if (Math.Abs(a[(pivot * k) + col]) < 1e-12)
            {
                inv.Clear(); // 動きの無い関節（慣性 0）: 伝える分を引かない
                return;
            }

            for (var c = 0; c < k; c++)
            {
                (a[(col * k) + c], a[(pivot * k) + c]) = (a[(pivot * k) + c], a[(col * k) + c]);
                (inv[(col * k) + c], inv[(pivot * k) + c]) = (inv[(pivot * k) + c], inv[(col * k) + c]);
            }

            var p = a[(col * k) + col];
            for (var c = 0; c < k; c++)
            {
                a[(col * k) + c] /= p;
                inv[(col * k) + c] /= p;
            }

            for (var r = 0; r < k; r++)
            {
                if (r == col)
                {
                    continue;
                }

                var f = a[(r * k) + col];
                for (var c = 0; c < k; c++)
                {
                    a[(r * k) + c] -= f * a[(col * k) + c];
                    inv[(r * k) + c] -= f * inv[(col * k) + c];
                }
            }
        }
    }

    /// <summary>6×6 の行列の要素（行の順）。</summary>
    [System.Runtime.CompilerServices.InlineArray(36)]
    private struct Six
    {
        private double _element;
    }

    /// <summary>
    /// 空間の慣性（6×6、ある点 O まわり。速度は [ω; v_O]、運動量は [O まわりの角運動量; 運動量]）:
    /// [[I_c − m[c]×[c]×, m[c]×], [−m[c]×, m·1]]（c は重心 − O）。値の型（ヒープに置かない）。
    /// </summary>
    private struct Spatial
    {
        private Six _m;

        public double this[int r, int c]
        {
            readonly get => _m[(r * 6) + c];
            set => _m[(r * 6) + c] = value;
        }

        public static Spatial Of(float mass, BodyState state, Vector3 localInertia, Vector3 origin)
        {
            var r = Matrix4x4.CreateFromQuaternion(state.Orientation);
            // ワールドの慣性テンソル R diag Rᵀ。
            Span<Vector3> col = [new Vector3(r.M11, r.M12, r.M13), new Vector3(r.M21, r.M22, r.M23), new Vector3(r.M31, r.M32, r.M33)];
            Span<double> ic = stackalloc double[9];
            for (var i = 0; i < 3; i++)
            {
                for (var j = 0; j < 3; j++)
                {
                    ic[(i * 3) + j] = (localInertia.X * Get(col[0], i) * Get(col[0], j)) + (localInertia.Y * Get(col[1], i) * Get(col[1], j)) + (localInertia.Z * Get(col[2], i) * Get(col[2], j));
                }
            }

            var c = state.Position - origin;
            Span<double> cx = [0, -c.Z, c.Y, c.Z, 0, -c.X, -c.Y, c.X, 0];
            var m = default(Spatial);
            for (var i = 0; i < 3; i++)
            {
                for (var j = 0; j < 3; j++)
                {
                    double cxcx = 0;
                    for (var t = 0; t < 3; t++)
                    {
                        cxcx += cx[(i * 3) + t] * cx[(t * 3) + j];
                    }

                    m[i, j] = ic[(i * 3) + j] - (mass * cxcx);
                    m[i, j + 3] = mass * cx[(i * 3) + j];
                    m[i + 3, j] = -mass * cx[(i * 3) + j];
                    m[i + 3, j + 3] = i == j ? mass : 0;
                }
            }

            return m;

            static double Get(Vector3 v, int i) => i == 0 ? v.X : i == 1 ? v.Y : v.Z;
        }

        public readonly Spatial Add(in Spatial other)
        {
            var m = default(Spatial);
            for (var i = 0; i < 6; i++)
            {
                for (var j = 0; j < 6; j++)
                {
                    m[i, j] = this[i, j] + other[i, j];
                }
            }

            return m;
        }

        /// <summary>M x = b を解いて <paramref name="x"/> へ（6×6、部分ピボットの消去法）。</summary>
        public readonly void Solve(ReadOnlySpan<double> b, Span<double> x)
        {
            Span<double> inv = stackalloc double[36];
            Invert(_m, 6, inv);
            for (var i = 0; i < 6; i++)
            {
                double acc = 0;
                for (var j = 0; j < 6; j++)
                {
                    acc += inv[(i * 6) + j] * b[j];
                }

                x[i] = acc;
            }
        }
    }
}

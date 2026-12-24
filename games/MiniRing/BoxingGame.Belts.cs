using System.Numerics;
using MiniRing.Venues;

namespace MiniRing;

/// <summary>
/// 会場の動く床（ベルトコンベア、docs/plans/STAGES_PLAN.md 段 S1b）。会場のファイルの値（<see cref="VenuePiece.Belt"/>）だけで決まる床の性質で、仕掛け（<see cref="Gimmicks.IGimmick"/>）ではない。
/// <para>
/// <b>ベルト</b>: 床の面が動く速さ vb。上に乗った足（部位の箱）は、動かない床の摩擦（物理が解く）の代わりに、ベルトとの相対速度で決まる摩擦を受ける:
/// 物理が解いた摩擦の力積のうちベルトに沿う分を取り消し、クーロンの法則（上限 μ × 垂直抗力の力積）でベルトの速さへ引く。
/// 意識のはっきりした体は運ばれた分を踏み返して立ち位置を保ち（<see cref="Brace"/>）、意識が薄れるほど踏み返せずに運ばれる。気を失って倒れた体は、ベルトの速さで運ばれる。
/// </para>
/// </summary>
public sealed partial class BoxingGame
{
    private readonly record struct BeltPiece(string Name, Vector3 Center, Vector3 Half, Quaternion Inverse, Vector2 Velocity, float Top);

    private readonly List<BeltPiece> _belts = [];

    /// <summary>動く床を覚える（ラウンドごとの世界づくりの後。部品の位置はリングの面の中心 <paramref name="surface"/> から）。</summary>
    private void BuildBelts(Venue? venue, Vector3 surface)
    {
        _belts.Clear();
        BeltSeconds = 0f;
        if (venue is null)
        {
            return;
        }

        foreach (var piece in venue.Pieces.Where(p => p.Solid && p.Belt is not null))
        {
            var center = surface + piece.CenterVector;
            _belts.Add(new BeltPiece(piece.Name, center, piece.HalfVector, Quaternion.Conjugate(piece.Orientation),
                piece.BeltVelocity, center.Y + piece.HalfVector.Y));
        }
    }

    private BeltPiece? BeltAt(Vector3 point)
    {
        foreach (var belt in _belts)
        {
            var local = Vector3.Transform(point - belt.Center, belt.Inverse);
            if (MathF.Abs(local.X) <= belt.Half.X + _tuning.SupportContactGap && MathF.Abs(local.Z) <= belt.Half.Z + _tuning.SupportContactGap
                && point.Y <= belt.Top + _tuning.SupportContactGap + GroundReach && point.Y >= belt.Top - GroundReach)
            {
                return belt;
            }
        }

        return null;
    }

    /// <summary>会場の動く床と仕掛けが動いているか: ラウンドの間と決着の後。始めの挨拶・ラウンドの間の休み・生成直後の助走では止まり、ゴングで動き出す。</summary>
    public bool MachinesRunning => !_settling && !InIntro && !InBreak;

    /// <summary>ベルトが動いていた時間 [s]（描画で、ベルトの桟を速さ × この時間だけ進める。試合の計算には使わない）。</summary>
    public float BeltSeconds { get; private set; }

    /// <summary>ベルトの今の様子（描画用。会場にベルトが無ければ空）。</summary>
    public IReadOnlyList<BeltView> Belts => _belts.ConvertAll(b => new BeltView(b.Name, b.Center, b.Half, Quaternion.Conjugate(b.Inverse), new Vector3(b.Velocity.X, 0f, b.Velocity.Y), BeltSeconds));

    /// <summary>足元 <paramref name="p"/> の床の面が動く速さ [m/s]（水平。動かない床・止まったベルトは 0）。</summary>
    private Vector3 FloorVelocity(Vector3 p)
    {
        if (_belts.Count == 0 || !MachinesRunning)
        {
            return Vector3.Zero;
        }

        return BeltAt(p with { Y = Terrain.StandHeight(p) }) is { } belt ? new Vector3(belt.Velocity.X, 0f, belt.Velocity.Y) : Vector3.Zero;
    }

    /// <summary>
    /// 動く床の上で立ち位置を保つ踏み返し: 立っている体は、足の下の床が動く速さのうち <see cref="FighterTuning.BeltBraceShare"/> だけ、歩く目標を逆へ足す（動く歩道の上で同じ所に立とうとする人の歩き）。
    /// 自分が運ばれていると感じて踏み返すのは平衡の感覚なので、意識が薄れた分（<see cref="Fighter.Faintness"/>）だけ連続に弱まり、薄れきると踏み返さずに運ばれる。
    /// どの入力元（ボット・コントローラ・VR・審判の指示）の指令にも同じ 1 つが掛かる。動く床が無ければ指令はそのまま。
    /// </summary>
    private FighterCommand Brace(Fighter fighter, FighterCommand command)
    {
        if (_belts.Count == 0 || fighter.State != FighterState.Standing || fighter.IsDead)
        {
            return command;
        }

        var flow = FloorVelocity(fighter.PelvisPosition);
        return flow == Vector3.Zero ? command : command with { MoveWorld = command.MoveWorld - (flow * (_tuning.BeltBraceShare * (1f - fighter.Faintness) / fighter.WalkSpeed)) };
    }

    private readonly List<int> _beltParts = [];
    private readonly List<Aigis.Physics.ContactForce> _beltContacts = [];

    /// <summary>
    /// ベルトの上の物を運ぶ: 体につながった部位は 1 人分をまとめて、ちぎれた部位と床に落ちた武器・物は 1 つずつ（<see cref="CarryOnBelt"/>）。
    /// </summary>
    private void ResolveBelts(float dt)
    {
        if (_belts.Count == 0 || !MachinesRunning)
        {
            return;
        }

        BeltSeconds += dt;
        foreach (var fighter in Fighters)
        {
            _beltParts.Clear();
            foreach (var id in fighter.AllParts)
            {
                if (!fighter.IsDetachedPart(id))
                {
                    _beltParts.Add(id);
                }
            }

            CarryOnBelt(fighter.TotalMass, dt);
            foreach (var id in fighter.AllParts)
            {
                if (fighter.IsDetachedPart(id))
                {
                    CarryAlone(id, dt);
                }
            }
        }

        foreach (var weapon in _weapons)
        {
            if (HolderOf(weapon) is null)
            {
                CarryAlone(weapon.Body.BodyId, dt);
            }
        }
    }

    private void CarryAlone(int body, float dt)
    {
        _beltParts.Clear();
        _beltParts.Add(body);
        CarryOnBelt(_world.GetMass(body), dt);
    }

    /// <summary>
    /// <see cref="_beltParts"/>（合わせて質量 <paramref name="mass"/>）に、ベルトとの相対速度で決まる摩擦を与える: 物理の解いた床の摩擦の力積のうちベルトに沿う分を取り消し、
    /// 垂直抗力の力積 × <see cref="FighterTuning.BeltFriction"/>（クーロンの上限）を、ベルトの速さとの差で飽和させた向きに加える。
    /// </summary>
    private void CarryOnBelt(float mass, float dt)
    {
        // ベルトに触れている接触（足・膝・手…）を集める。体は床からの支え（ホバー: docs/DEBT.md「体を支える力」）で浮いていて足の垂直抗力が体重より小さいので、
        // 摩擦の荷重は、読んだ垂直抗力の力積と、体重の力積 M g dt を接触の数で分けた分の大きいほうにする（床に立つ体は体重を床に預ける）。
        _beltContacts.Clear();
        foreach (var contact in _world.ContactForcesOn(_beltParts))
        {
            if (contact.StaticB && contact.Normal.Y >= 0.5f && _beltParts.Contains(contact.A) && BeltAt(contact.Point) is not null)
            {
                _beltContacts.Add(contact);
            }
        }

        var weightShare = _beltContacts.Count == 0 ? 0f : mass * MathF.Abs(_world.Gravity.Y) * dt / _beltContacts.Count;
        foreach (var contact in _beltContacts)
        {
            var belt = BeltAt(contact.Point)!.Value;
            var speed = belt.Velocity.Length();
            if (speed < 1e-6f)
            {
                continue;
            }

            var along = new Vector3(belt.Velocity.X, 0f, belt.Velocity.Y) / speed;
            var readNormal = MathF.Max(0f, Vector3.Dot(contact.Impulse, contact.Normal));
            var normalImpulse = MathF.Max(weightShare, readNormal);
            var friction = contact.Impulse - (readNormal * contact.Normal);
            var v = _world.GetState(contact.A).LinearVelocity;
            var slip = speed - Vector3.Dot(v, along); // ベルトの速さに対する、足の遅れ（正ならベルトのほうが速い）
            var drag = _tuning.BeltFriction * normalImpulse * Math.Clamp(slip / _tuning.BeltSlipSpeed, -1f, 1f);
            _world.ApplyLinearImpulse(contact.A, along * (drag - Vector3.Dot(friction, along)));
        }
    }
}

/// <summary>ベルト 1 本の今の様子（描画用）: 部品の名前・箱（中心・半分の大きさ・向き）・上面の速さ [m/s]・動いていた時間 [s]。</summary>
public readonly record struct BeltView(string Name, Vector3 Center, Vector3 Half, Quaternion Orientation, Vector3 Velocity, float Seconds);
